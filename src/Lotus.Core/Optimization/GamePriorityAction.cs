namespace Lotus.Core.Optimization;

// Windows multimedia scheduler (MMCSS), HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile:
// SystemResponsiveness 10 (share kept for background work, Windows default 20) and Tasks\Games "Scheduling Category" High
// (default Medium). Only threads a game registers in the MMCSS "Games" task are affected, so no FPS gain is promised.
// Machine-wide: reading needs nothing, writing needs administrator (one UAC). Undo restores the exact previous values.
public sealed record GamePriorityValues(int? Responsiveness, string? Category); // null = value absent (Windows default)
public interface IGamePriorityRegistry
{
    GamePriorityValues Read();
    bool Write(GamePriorityValues values); // false when the administrator prompt was declined or the write failed
}

public sealed class GamePriorityAction(IGamePriorityRegistry registry) : IOptimizationAction
{
    public const string ActionId = "windows.mmcss.games-priority.v1";
    public const string FeatureId = "game-priority";
    public const int DefaultResponsiveness = 20, GameResponsiveness = 10;
    public const string DefaultCategory = "Medium", GameCategory = "High";
    private const string Absent = "-";
    public static readonly string[] Categories = ["High", "Medium", "Low"];

    public ActionDefinition Definition => new(ActionId, "FeatAdvice" + FeatureId, ActionRisk.Low, @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", true);
    public Eligibility Eligibility => Eligibility.Eligible;
    public bool CanAttributeRecovery => false; // the registry has no writer token
    public ConfigurationState Detect() => new(Encode(registry.Read()), 0, null);
    // Already at (or beyond) the game values: nothing to write.
    public ConfigurationState Plan(ConfigurationState before, Guid operation) =>
        IsGame(before.Value) ? before : new(Encode(new(GameResponsiveness, GameCategory)), 0, null);
    // "game" or "default" (Windows' own 20 · Medium, used to turn it off when Lotus did not make the change itself).
    public ConfigurationState Plan(ConfigurationState before, Guid operation, string? desired) => desired switch
    {
        null or "game" => Plan(before, operation),
        "default" => IsDefault(before.Value) ? before : new(Encode(new(DefaultResponsiveness, DefaultCategory)), 0, null),
        _ => throw new NotSupportedException("Unknown desired state."),
    };
    public ConfigurationState Restore(ConfigurationState before, ConfigurationState applied, Guid operation) => before;
    public bool Exchange(ConfigurationState expected, ConfigurationState target)
    {
        if (Detect() != expected || Decode(target.Value) is not { } values) return false;
        return registry.Write(values);
    }

    public static string Encode(GamePriorityValues v) => $"{v.Responsiveness?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? Absent};{v.Category ?? Absent}";
    public static GamePriorityValues? Decode(string? raw)
    {
        var parts = raw?.Split(';');
        if (parts is not { Length: 2 }) return null;
        int? r = parts[0] == Absent ? null : int.TryParse(parts[0], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n) && n is >= 0 and <= 100 ? n : -1;
        string? c = parts[1] == Absent ? null : Categories.FirstOrDefault(x => x.Equals(parts[1], StringComparison.OrdinalIgnoreCase)) ?? "";
        return r == -1 || c == "" ? null : new(r, c);
    }
    public static bool IsGame(string? raw) => Decode(raw) is { } v
        && (v.Responsiveness ?? DefaultResponsiveness) <= GameResponsiveness && GameCategory.Equals(v.Category, StringComparison.OrdinalIgnoreCase);
    public static bool IsDefault(string? raw) => Decode(raw) is { } v
        && (v.Responsiveness ?? DefaultResponsiveness) == DefaultResponsiveness && (v.Category ?? DefaultCategory).Equals(DefaultCategory, StringComparison.OrdinalIgnoreCase);
}

// The switch in "Ajustar o perfil Jogo". Unlike the other steps it stays on (it only matters while a game runs, and
// applying it at every game would ask for administrator twice per session). On = game values; off = exact undo of
// Lotus' own change, or Windows' default when the values were set some other way. Each change asks for administrator once.
public sealed partial class GamePrioritySwitch(OptimizationEngine engine, GamePriorityAction action, Action<Exception> log) : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    private bool busy;
    public bool IsOn
    {
        get { try { return GamePriorityAction.IsGame(action.Detect().Value); } catch (Exception ex) { log(ex); return false; } }
        set { if (!busy && value != IsOn) _ = SetAsync(value); }
    }
    public event Action<bool>? Changed; // true = the requested state is in place
    public async Task<bool> SetAsync(bool on)
    {
        if (busy) return false;
        busy = true;
        try
        {
            var plans = await engine.RecoverAsync();
            OptimizationPlan plan;
            if (!on && plans.Where(p => p.Stage == OperationStage.Applied).MaxBy(p => p.CreatedUtc) is { } mine && action.Detect() == mine.Desired)
                plan = await engine.RevertAsync(mine.Id, confirmed: true);
            else
            {
                plan = await engine.AnalyzeAsync(on ? "game" : "default", "game");
                if (plan.Stage == OperationStage.Planned) plan = await engine.ApplyAsync(plan.Id, confirmed: true);
            }
            return plan.Stage is OperationStage.Applied or OperationStage.Reverted or OperationStage.NoChange && IsOn == on;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or UnauthorizedAccessException or IOException) { log(ex); return false; }
        finally { busy = false; OnPropertyChanged(nameof(IsOn)); Changed?.Invoke(IsOn == on); }
    }
}
