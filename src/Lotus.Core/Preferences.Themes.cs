using Lotus.Core.Themes;

namespace Lotus.Core;

// One theme of the gallery. Mode = a built-in mode (it follows the button color), Mine = the code of a saved theme.
// Edited: the one in use has a button color other than its own.
public sealed record ThemeItem(string Id, string Name, ThemeSpec Spec, string? Mode, string? Mine, bool InUse, bool Edited);

// The button colors offered for every theme. White text reads well on all of them.
public sealed record ButtonColor(string Id, string NameKey, string Hex);

// Themes: one gallery with the built-in modes, the ready-made themes and "Meus temas".
public sealed partial class PreferencesViewModel
{
    public static readonly IReadOnlyList<ButtonColor> ButtonColors =
    [
        new("rose", "AccentRose", "#AD245E"), new("violet", "AccentViolet", "#6D43B5"), new("blue", "AccentBlue", "#245CC1"), new("green", "AccentGreen", "#28715A"),
        new("crimson", "AccentCrimson", "#B02236"), new("gold", "AccentGold", "#8F5E16"), new("dark", "AccentDark", "#3E3239"),
    ];
    // These two ready-made themes are the built-in modes with the same look: shown twice, they only confuse.
    private static readonly string[] SameAsMode = ["lotus", "porcelain"];

    public bool IsCustom => service.Current.Theme == "Custom";
    public string? CustomCode => IsCustom ? service.Current.CustomTheme : null;
    public ThemeSpec? ActiveCustom => CustomCode is { } c && ThemeEngine.TryFromCode(c, out var s) ? s : null;
    public IReadOnlyList<string> MyThemes => service.Current.MyThemes;

    // ---- The gallery ----
    public ThemeItem ThemeInUse => Gallery("all").First(i => i.InUse);
    // filter: all | dark | light | mine
    public IReadOnlyList<ThemeItem> Gallery(string filter)
    {
        var active = ActiveCustom;
        var mine = MyThemes.Select(c => (Code: c, Spec: ThemeEngine.TryFromCode(c, out var s) ? s : null)).Where(m => m.Spec is not null).ToList();
        var ownBase = active is null ? null : mine.Where(m => SameTheme(m.Spec!, active)).Select(m => m.Code).FirstOrDefault();
        var preset = active is null || ownBase is not null ? null : ThemeGallery.All.FirstOrDefault(p => SameTheme(p.Spec, active));
        var list = new List<ThemeItem>();
        foreach (var mode in InterfacePreferences.Themes)
            list.Add(new("mode-" + mode, text["ThMode" + mode], ModeSpec(mode, service.Current.Accent), mode, null, service.Current.Theme == mode, false));
        // In use but saved nowhere (edited in the studio and never kept, or from an older version): it has its own card.
        if (active is not null && ownBase is null && preset is null) list.Add(new("current", active.Name, active, null, null, true, false));
        foreach (var (code, spec) in mine)
            list.Add(new("mine", spec!.Name, spec, null, code, code == ownBase, code == ownBase && spec.Accent != active!.Accent));
        foreach (var p in ThemeGallery.All.Where(p => !SameAsMode.Contains(p.Id) || p == preset))
            list.Add(new("preset-" + p.Id, text["ThPreset" + p.Id], p.Spec, null, null, p == preset, p == preset && p.Spec.Accent != active!.Accent));
        return [.. list.Where(i => filter switch
        {
            "dark" => i.Mode == "System" || !i.Spec.Light, "light" => i.Mode == "System" || i.Spec.Light,
            "mine" => i.Mine is not null || i.Id == "current", _ => true,
        })];
    }
    // Only the button color may differ: it is the one thing changed outside the studio.
    private static bool SameTheme(ThemeSpec a, ThemeSpec b) => ThemeEngine.ToCode(a with { Accent = "#000000" }) == ThemeEngine.ToCode(b with { Accent = "#000000" });
    // A drawing of a built-in mode (its real colors live in ThemePalette).
    public static ThemeSpec ModeSpec(string mode, string accent)
    {
        var hex = ButtonColors.FirstOrDefault(b => b.Id == accent)?.Hex ?? ButtonColors[0].Hex;
        var spec = ThemeGallery.Find(mode == "Light" ? "porcelain" : "lotus")!.Spec with { Name = mode, Accent = hex };
        return mode == "Graphite" ? spec with { Canvas = "#131316", Surface = "#222228", Text = "#F5F5F7", Backdrop = spec.Backdrop with { Colors = ["#3A3A42", "#26262C", "#1A1A1F"] } } : spec;
    }

    // ---- Choosing ----
    public bool Use(ThemeItem item)
    {
        if (item.InUse) return true;
        if (item.Mode is not { } mode) return UseTheme(item.Spec);
        ThemeIndex = Array.IndexOf(InterfacePreferences.Themes, mode);
        return service.Current.Theme == mode;
    }
    // Uses a custom theme now (gallery, studio, pasted code).
    public bool UseTheme(ThemeSpec spec)
    {
        var code = ThemeEngine.ToCode(spec);
        if (IsCustom && CustomCode == code) return true;
        return Store(LeavingTheme(spec) with { Theme = "Custom", CustomTheme = code });
    }
    private bool Store(InterfacePreferences value)
    {
        if (!service.Update(value)) { Message = text["SaveFailed"]; return false; }
        themeIndex = Array.IndexOf(InterfacePreferences.Themes, service.Current.Theme);
        foreach (var n in new[] { nameof(ThemeIndex), nameof(IsCustom), nameof(CustomCode), nameof(ActiveCustom), nameof(MyThemes), nameof(Accent) }) OnPropertyChanged(n);
        return true;
    }
    // Before another theme comes in: remembers this one, and keeps it in "Meus temas" when it is saved nowhere, so a
    // theme the player made is never lost by clicking on another card.
    private InterfacePreferences LeavingTheme(ThemeSpec? next = null)
    {
        var now = service.Current;
        if (next is not null && ActiveCustom is { } same && SameTheme(same, next)) return now; // only the button color changes
        var kept = now.MyThemes;
        if (ActiveCustom is { } active && CustomCode is { } code && !ThemeGallery.All.Any(p => SameTheme(p.Spec, active))
            && !kept.Any(c => ThemeEngine.TryFromCode(c, out var s) && SameTheme(s, active)))
            kept = [ThemeEngine.ToCode(active with { Name = FreeName(active.Name, null) }), .. kept.Take(InterfacePreferences.MyThemesLimit - 1)];
        return now with { PreviousTheme = now.Theme, PreviousCustomTheme = now.Theme == "Custom" ? now.CustomTheme : null, SavedThemes = InterfacePreferences.JoinThemes(kept) };
    }

    // ---- "Voltar ao anterior" ----
    public string? PreviousName => service.Current.PreviousTheme switch
    {
        null => null,
        "Custom" => ThemeEngine.TryFromCode(service.Current.PreviousCustomTheme, out var s) ? DisplayName(s) : null,
        var mode => text["ThMode" + mode],
    };
    public string DisplayName(ThemeSpec spec) => ThemeGallery.All.FirstOrDefault(p => SameTheme(p.Spec, spec)) is { } p ? text["ThPreset" + p.Id] : spec.Name;
    public bool UsePrevious()
    {
        var now = service.Current;
        if (now.PreviousTheme is not { } back) return false;
        return Store(LeavingTheme() with { Theme = back, CustomTheme = back == "Custom" ? now.PreviousCustomTheme : now.CustomTheme });
    }

    // ---- Button color: one row of dots for every theme ----
    // "own" = the color the theme came with (custom themes only).
    public string ButtonColorId => ActiveCustom is not { } s ? service.Current.Accent : OwnAccent is { } own && own == s.Accent ? "own" : ButtonColors.FirstOrDefault(b => b.Hex == s.Accent)?.Id ?? "own";
    public string? OwnAccent => ActiveCustom is not { } s ? null
        : MyThemes.Select(c => ThemeEngine.TryFromCode(c, out var m) ? m : null).Concat(ThemeGallery.All.Select(p => p.Spec)).FirstOrDefault(m => m is not null && SameTheme(m, s))?.Accent
            ?? (ButtonColors.Any(b => b.Hex == s.Accent) ? null : s.Accent);
    public bool UseButtonColor(string id)
    {
        if (ActiveCustom is not { } s) { Accent = id; return service.Current.Accent == id; }
        var hex = id == "own" ? OwnAccent : ButtonColors.FirstOrDefault(b => b.Id == id)?.Hex;
        return hex is not null && UseTheme(s with { Accent = hex });
    }

    // ---- "Meus temas" ----
    // Saves the theme; `replacing` is the saved theme being edited. Any other theme with the same name stays: the new one
    // gets a name of its own ("Vampiro (meu)"). Returns the spec as saved, or null when it could not be saved.
    public ThemeSpec? SaveMyTheme(ThemeSpec spec, string? replacing = null)
    {
        var clean = ThemeEngine.Normalize(spec);
        if (replacing is null && MyThemes.Contains(ThemeEngine.ToCode(clean))) return clean; // the same theme pasted again
        clean = clean with { Name = FreeName(clean.Name, replacing) };
        var others = MyThemes.Where(c => c != replacing);
        if (!service.Update(service.Current with { SavedThemes = InterfacePreferences.JoinThemes([ThemeEngine.ToCode(clean), .. others.Take(InterfacePreferences.MyThemesLimit - 1)]) })) { Message = text["SaveFailed"]; return null; }
        OnPropertyChanged(nameof(MyThemes));
        return clean;
    }
    private string FreeName(string name, string? except)
    {
        var taken = MyThemes.Where(c => c != except).Select(c => ThemeEngine.TryFromCode(c, out var s) ? s.Name : "")
            .ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        var ready = ThemeGallery.All.Any(p => name.Equals(p.Spec.Name, StringComparison.CurrentCultureIgnoreCase) || name.Equals(text["ThPreset" + p.Id], StringComparison.CurrentCultureIgnoreCase));
        if (!ready && !taken.Contains(name)) return name;
        for (var n = 1; ; n++)
        {
            var tail = !ready ? $" {n + 1}" : n == 1 ? $" ({text["ThMineTag"]})" : $" ({text["ThMineTag"]} {n})";
            var made = (name.Length + tail.Length > ThemeSpec.NameLimit ? name[..(ThemeSpec.NameLimit - tail.Length)].TrimEnd() : name) + tail;
            if (!taken.Contains(made)) return made;
        }
    }
    public void DeleteMyTheme(string code)
    {
        if (service.Update(service.Current with { SavedThemes = InterfacePreferences.JoinThemes(MyThemes.Where(c => c != code)) })) OnPropertyChanged(nameof(MyThemes));
    }
}
