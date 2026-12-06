using Lotus.Core;
using Lotus.Core.Optimization;
using Lotus.Infrastructure.Optimization;
using Xunit;

namespace Lotus.Tests;

// In-memory fake only: the real HKLM values are never written by automated tests.
public sealed class GamePriorityTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "LotusPriorityTests-" + Guid.NewGuid());
    private SqliteOptimizationJournal Journal => new(Path.Combine(directory, "journal.db"));
    public void Dispose() { try { Directory.Delete(directory, true); } catch (IOException) { } }

    private sealed class FakeRegistry(int? responsiveness = 20, string? category = "Medium") : IGamePriorityRegistry
    {
        public GamePriorityValues Values = new(responsiveness, category);
        public bool Accept = true; public int Writes;
        public GamePriorityValues Read() => Values;
        public bool Write(GamePriorityValues values) { if (!Accept) return false; Values = values; Writes++; return true; }
    }

    [Fact] public async Task AppliesGameValuesAndRestoresTheExactPreviousOnes()
    {
        var reg = new FakeRegistry(responsiveness: null, category: "Medium"); // SystemResponsiveness absent = Windows default 20
        var engine = new OptimizationEngine(Journal, new GamePriorityAction(reg));
        var applied = await engine.ApplyAsync((await engine.AnalyzeAsync(null, "game")).Id, true);
        Assert.Equal(OperationStage.Applied, applied.Stage);
        Assert.Equal(new GamePriorityValues(10, "High"), reg.Values);
        Assert.Equal(OperationStage.NoChange, (await engine.AnalyzeAsync(null, "game")).Stage);
        Assert.Equal(OperationStage.Reverted, (await engine.RevertAsync(applied.Id, true)).Stage);
        Assert.Equal(new GamePriorityValues(null, "Medium"), reg.Values); // absent again, not "20"
    }

    [Fact] public async Task DeclinedAdministratorPromptAndLaterChangesAreConflicts()
    {
        var reg = new FakeRegistry { Accept = false };
        var engine = new OptimizationEngine(Journal, new GamePriorityAction(reg));
        Assert.Equal(OperationStage.Conflict, (await engine.ApplyAsync((await engine.AnalyzeAsync(null, "game")).Id, true)).Stage);
        Assert.Equal(new GamePriorityValues(20, "Medium"), reg.Values);
        reg.Accept = true;
        var applied = await engine.ApplyAsync((await engine.AnalyzeAsync(null, "game")).Id, true);
        reg.Values = new(14, "High"); // changed by someone else afterwards
        Assert.Equal(OperationStage.Conflict, (await engine.RevertAsync(applied.Id, true)).Stage);
        Assert.Equal(new GamePriorityValues(14, "High"), reg.Values);
    }

    [Fact] public void OnlyValidValuesAreAccepted()
    {
        Assert.True(GamePriorityAction.IsGame("10;High"));
        Assert.True(GamePriorityAction.IsGame("0;high"));
        Assert.False(GamePriorityAction.IsGame("-;High")); // absent = 20
        Assert.True(GamePriorityAction.IsDefault("-;-"));
        Assert.Null(GamePriorityAction.Decode("101;High"));
        Assert.Null(GamePriorityAction.Decode("10;Realtime"));
        Assert.Null(GamePriorityAction.Decode("10 ;High"));
        Assert.Null(GamePriorityAction.Decode("10"));
        Assert.Equal(3, GamePriorityElevatedHelper.TryRun(["Lotus.App.exe", "--game-priority-set", "10", "Realtime"])); // refused before any write
        Assert.Null(GamePriorityElevatedHelper.TryRun(["Lotus.App.exe"]));
    }

    [Fact] public void OnlyTheGameProfileRecommendsIt()
    {
        Assert.Equal(FeatureState.On, GameFeatureRules.Desired(GamePriorityAction.FeatureId, "game"));
        Assert.Null(GameFeatureRules.Desired(GamePriorityAction.FeatureId, "daily"));
        var text = new TextCatalog();
        Assert.NotEqual("FeatNamegame-priority", text["FeatNamegame-priority"]);
    }
}
