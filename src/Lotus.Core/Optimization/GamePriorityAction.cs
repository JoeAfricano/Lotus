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
