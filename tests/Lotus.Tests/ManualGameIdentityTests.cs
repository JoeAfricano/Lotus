using Lotus.Core;
using Lotus.Core.Games;
using Lotus.Infrastructure.Games;
using Xunit;

namespace Lotus.Tests;

// A manual game stays the same game when its folder moves. Only temporary folders and fake files.
public sealed class ManualGameIdentityTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "lotus-identity-" + Guid.NewGuid().ToString("N"));
    public ManualGameIdentityTests() => Directory.CreateDirectory(dir);
    public void Dispose() { try { Directory.Delete(dir, true); } catch (IOException) { } }

    private sealed class Library : IGameLibrary { public LibraryScan Scan(IReadOnlyList<GameEntry> manual) => new([.. manual.Where(m => m.ExePath is null || File.Exists(m.ExePath))], []); }
    private sealed class NoLauncher : IGameLauncher { public void Launch(GameEntry game) { } }
    private string StoreFile => Path.Combine(dir, "Lotus", "games.json");
    private async Task<GamesViewModel> Open(params string[] remembered)
    {
        var vm = new GamesViewModel(new Library(), new JsonManualGameStore(StoreFile), new NoLauncher(), new TextCatalog(), ex => throw ex) { RememberedKeys = () => remembered };
        await vm.EnsureLoadedAsync(); return vm;
    }
    private string Game(string folder, string exe, string content, params string[] files)
    {
        var root = Path.Combine(dir, folder); Directory.CreateDirectory(root);
        foreach (var f in files) { var p = Path.Combine(root, f); Directory.CreateDirectory(Path.GetDirectoryName(p)!); File.WriteAllText(p, f); }
        var path = Path.Combine(root, exe); File.WriteAllText(path, content); return path;
    }
    private static readonly string[] Blade = ["engine.dll", "physics.dll", @"Content\a.pak", @"Content\b.pak"];

    [Fact] public async Task AMovedGameKeepsItsKeyNameAndSurvivesARestart()
    {
        var old = Game(@"Jogos\Blade", "SB.exe", "v1", Blade);
        var first = await (await Open()).AddCustomAsync("Stellar Blade", old, null, null);
        Assert.Equal(old.ToLowerInvariant(), first!.Id);
        Directory.Move(Path.Combine(dir, @"Jogos\Blade"), Path.Combine(dir, "Outro nome"));
        File.WriteAllText(Path.Combine(dir, "Outro nome", "SB.exe"), "v2 updated");            // updated too
        File.WriteAllText(Path.Combine(dir, "Outro nome", "crash.log"), "x");                  // noise
        var vm = await Open(); Assert.Empty(vm.InstalledGames());
        var now = Path.Combine(dir, "Outro nome", "SB.exe");
        var back = await vm.AddCustomAsync("SB", now, null, null);                              // the name the dialog fills in by itself
        Assert.Equal(first.Key, back!.Key); Assert.Equal("Stellar Blade", back.Name); Assert.Equal(now, back.ExePath);
        Assert.Equal(vm.Text.Format("GamesRecognized", "Stellar Blade"), vm.Status);
        var again = Assert.Single((await Open()).InstalledGames());
        Assert.Equal(first.Key, again.Key); Assert.Equal(now, again.ExePath);
        Assert.True(await vm.AddManualAsync(now)); Assert.Single(vm.InstalledGames());           // adding it again changes nothing
        Assert.Equal(first.Key, vm.InstalledGames()[0].Key);
    }

    [Fact] public async Task ASecondCopyOrADifferentGameIsNeverTakenForTheFirst()
    {
        var one = Game("A", "SB.exe", "v1", Blade); var copy = Game("B", "SB.exe", "v1", Blade);
        var vm = await Open(); await vm.AddManualAsync(one); await vm.AddManualAsync(copy);
        Assert.Equal(2, vm.InstalledGames().Select(g => g.Key).Distinct().Count());              // both still on disk
        File.Delete(one); File.Delete(copy);
        Assert.True(await vm.AddManualAsync(Game("C", "SB.exe", "v1", Blade)));                  // two candidates: no guess
        Assert.Equal(3, new JsonManualGameStore(StoreFile).Load().Count);
        Assert.True(await vm.AddManualAsync(Game("D", "SB.exe", "other", "x.dll", "y.dll", "z.dll", "w.dll")));
        Assert.Equal(4, new JsonManualGameStore(StoreFile).Load().Count);
        // Same engine, same generic .exe name: the folder's name has to match too.
        string[] engine = ["UnityPlayer.dll", @"Game_Data\level0", @"Game_Data\globalgamemanagers", "MonoBleedingEdge.dll"];
        var a = GameFingerprint.Read(Game("Hollow", "Game.exe", "stub", engine))!; var b = GameFingerprint.Read(Game("Other", "Game.exe", "stub", engine))!;
        Assert.False(a.Matches(b)); Assert.True(a.Matches(GameFingerprint.Read(Game(@"Moved\Hollow", "Game.exe", "stub", engine))!));
    }

    [Fact] public async Task ANewGameAtTheOldPathOfAMovedOneGetsItsOwnKey()
    {
        var old = Game("Slot", "SB.exe", "v1", Blade);
        var vm = await Open(); await vm.AddManualAsync(old);
        Directory.Move(Path.Combine(dir, "Slot"), Path.Combine(dir, "New")); await vm.AddManualAsync(Path.Combine(dir, "New", "SB.exe"));
        await vm.AddManualAsync(Game("Slot", "SB.exe", "zzz", "q.dll", "r.dll", "s.dll"));
        Assert.Equal(2, vm.InstalledGames().Select(g => g.Key).Distinct().Count());
        Assert.Equal(2, (await Open()).InstalledGames().Select(g => g.Key).Distinct().Count());
    }

    [Fact] public async Task AfterFormattingTheKeysInTheDiaryAndSaveBackupsAreEnough()
    {
        // games.json was lost: only the old path, as a key, is left in the restored data.
        var key = @"Manual:d:\antigo\jogos\stellar blade\binaries\win64\sb.exe";
        var now = Game(@"Novo\Stellar Blade\Binaries\Win64", "SB.exe", "v3", Blade);
        var vm = await Open(key, "Steam:1", @"Manual:d:\x\outro\sb.exe");
        Assert.Equal(key, (await vm.AddCustomAsync("Stellar Blade", now, null, null))!.Key);
        Assert.Equal("", GameFingerprint.FolderName(@"c:\games\bin\game.exe"));
        Assert.Equal("Stellar Blade", GameFingerprint.FolderName(@"c:\a\Stellar Blade\Binaries\Win64\SB.exe"));
    }

    [Fact] public async Task GamesAddedBeforeFingerprintsGetOneWithoutChangingTheirKey()
    {
        var exe = Game("Blade", "SB.exe", "v1", Blade);
        Directory.CreateDirectory(Path.GetDirectoryName(StoreFile)!);
        File.WriteAllText(StoreFile, System.Text.Json.JsonSerializer.Serialize(new[] { new { ExePath = exe, Name = "Blade", Args = "-dx12" } }));
        await Open();
        var kept = Assert.Single(new JsonManualGameStore(StoreFile).Load());
        Assert.Equal("Manual:" + exe.ToLowerInvariant(), kept.Key); Assert.Equal("-dx12", kept.Args); Assert.NotNull(kept.Fingerprint);
    }
}
