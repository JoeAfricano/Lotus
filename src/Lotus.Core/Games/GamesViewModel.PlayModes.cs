namespace Lotus.Core.Games;

// "Escolha seu tipo de jogo" (José, 28/11/2026): three cards on the game's Otimizar screen.
// Modo PC = the screen's highest rate with RivaTuner just under it; Modo Console = 60 Hz with 59.99 (the existing Modo
// Console); Personalizado = the detailed Modo Console settings. "Desejo usar FrameGen neste jogo" changes what the cards
// describe (driver V-Sync + RivaTuner Reflex on NVIDIA). Choosing a card prepares the same per-game plan as before: the
// RivaTuner profile now (Windows asks for permission), the screen rate only while the game is in front.
public static class PlayModes
{
    public const string Pc = "pc", Console = "console", Custom = "custom";

    // The card in use: the one the player chose last (PlayMode), or for plans saved before 1.0.11 the card the plan matches;
    // null when none is set. Saving Personalizado records "custom", so the badge leaves Modo Console (José, 29/11/2026).
    public static string? Current(GamePlayPrefs prefs) => prefs.PlayMode == Custom && prefs.Presentation.Enabled ? Custom
        : prefs.Prefer60 ? Console
        : prefs.Presentation is { Enabled: true } p ? (p.Hz == 0 && p.Limiter == "auto" && p.RequestedCap == 0 && prefs.PacingPreset == PacingPresets.Straight ? Pc : Custom)
        : null;

    // What a card will set: screen rate, RivaTuner cap and how frames are paced.
    public sealed record Plan(string Mode, int Hz, double Rate, double Cap, string Pacing);
    public static Plan For(string mode, int maxHz, double maxRate, bool frameGen, bool nvidia, bool vrr)
    {
        // Front edge sync by default for everyone (José, 29/11/2026); Reflex only with frame generation on NVIDIA, where it is the
        // limiter that works with it. NVIDIA players can still pick Reflex in Personalizado.
        var pacing = !nvidia || !frameGen ? "front-edge" : vrr ? "reflex" : "vsync-reflex";
        if (mode == Console)
        {
            var hz = vrr ? maxHz : 60; var rate = vrr ? maxRate : 60;
            return new(mode, hz, rate, vrr ? GamesViewModel.ConsoleCap : FramePacing.FixedCap(60), pacing);
        }
        return new(mode, maxHz, maxRate, vrr ? Math.Max(20, maxRate - 3) : FramePacing.FixedCap(maxRate), pacing);
    }
}

public sealed partial class GamesViewModel
{
    // Modo PC: the highest rate of the screen the game runs on, RivaTuner just under it (automatic limiter).
    public async Task<bool> UsePcModeAsync(GameEntry game, LowLatencyInfo? info, bool adaptiveSync)
    {
        if (PlayPrefs is null || DisplayControl is null || profileSource is null) return false;
        if (PrefsFor(game).Prefer60 && !await SetConsole60Async(game, false, info, adaptiveSync)) return false;
        var pc = await Task.Run(profileSource.Read);
        var modes = await DisplayModesAsync();
        GameDisplayMode? output = null;
        foreach (var device in modes.Select(m => m.Device).Distinct())
            if (await Task.Run(() => DisplayControl.Current(device)) is { } c && c.Width == pc.Width && c.Height == pc.Height) { output = c; break; }
        if (output is null) { PresentationStatus = Text["GpUnsupported"]; return false; }
        if (PlayPrefs.Set(game.Key, PrefsFor(game) with { PacingPreset = PacingPresets.Straight, PlayMode = PlayModes.Pc }) is false) return false;
        return await SavePresentationAsync(game, new(true, output.Device, output.Width, output.Height, 0, "auto", 0), info, adaptiveSync);
    }

    public async Task<bool> UseConsoleModeAsync(GameEntry game, LowLatencyInfo? info, bool adaptiveSync)
    {
        if (PlayPrefs is null || !PlayPrefs.Set(game.Key, PrefsFor(game) with { PlayMode = PlayModes.Console, PacingPreset = PacingPresets.Straight })) return false;
        return await SetConsole60Async(game, true, info, adaptiveSync);
    }

    // "Aplicar preset" in Personalizado (José, 29/11/2026): keeps the preset and applies it, so the cards come back with
    // Personalizado in use and "Usar este modo" ready to bring it back later. With the switch off it only clears the kept
    // preset, unless Personalizado is in use (then its plan is turned off).
    public async Task<bool> SaveCustomAsync(GameEntry game, GamePresentationPrefs prefs, LowLatencyInfo? info, bool adaptiveSync)
    {
        if (PlayPrefs is null) return false;
        if (prefs.Enabled || PlayModes.Current(PrefsFor(game)) == PlayModes.Custom) return await ApplyCustomAsync(game, prefs, info, adaptiveSync);
        if (processCheck?.FirstRunning([game]) is not null) { PresentationStatus = Text["GpCloseFirst"]; return false; }
        var ok = PlayPrefs.Set(game.Key, PrefsFor(game) with { CustomPlan = prefs.Enabled ? prefs : null, CustomFrameGen = prefs.Enabled ? info?.UsesFrameGen : null });
        PresentationStatus = Text[ok ? prefs.Enabled ? "PmCustomStored" : "PmCustomCleared" : "GpSaveFailed"];
        return ok;
    }

    // Personalizado applied: the player's own plan replaces Modo Console (its 60 FPS graphics included) and the badge moves
    // to Personalizado. Turning the plan off leaves no card in use.
    public async Task<bool> ApplyCustomAsync(GameEntry game, GamePresentationPrefs prefs, LowLatencyInfo? info, bool adaptiveSync)
    {
        var before = PrefsFor(game);
        if (!await SavePresentationAsync(game, prefs, info, adaptiveSync)) return false;
        var now = PrefsFor(game);
        var pacing = before.CustomPacing; // the kept "Menor latência" comes back with its preset
        if (PlayPrefs is not { } book || !book.Set(game.Key, now with { PlayMode = PlayModes.Custom, Prefer60 = false, Before60 = null, PacingPreset = PacingPresets.Straight,
            CustomPlan = prefs.Enabled ? prefs : now.CustomPlan, CustomFrameGen = prefs.Enabled ? info?.UsesFrameGen : now.CustomFrameGen, CustomPacing = pacing })) return false;
        return pacing != PacingPresets.LowLatency || await UseLimiterAsync(game, PacingPresets.GameLimiter);
    }

    // The Personalizado plan to bring back with "Usar este modo" (José, 29/11/2026): the last one saved there, or for a plan
    // saved before 1.0.11 the one in use when Personalizado holds the badge. Null when nothing was saved in Personalizado.
    public static GamePresentationPrefs? SavedCustom(GamePlayPrefs prefs) => prefs.CustomPlan
        ?? (PlayModes.Current(prefs) == PlayModes.Custom ? prefs.Presentation with { Cap = prefs.Presentation.RequestedCap } : null);

    // "Usar este modo" on the Personalizado card: applies the saved preset (RivaTuner profile, Windows asks for permission).
    public Task<bool> UseCustomModeAsync(GameEntry game, LowLatencyInfo? info, bool adaptiveSync) =>
        SavedCustom(PrefsFor(game)) is { } plan
            ? ApplyCustomAsync(game, plan, PrefsFor(game).CustomFrameGen is { } fg && info is not null ? info with { UsesFrameGen = fg } : info, adaptiveSync)
            : Task.FromResult(false);

    // Highest rate of the output at the game's resolution (for the card texts); (0, 0) when unknown.
    public async Task<(int Hz, double Rate)> MaxRateAsync()
    {
        if (DisplayControl is null || profileSource is null) return (0, 0);
        var pc = await Task.Run(profileSource.Read);
        var modes = await DisplayModesAsync();
        var best = modes.Where(m => m.Width == pc.Width && m.Height == pc.Height).OrderByDescending(m => m.Hz).ThenByDescending(m => m.Rate).FirstOrDefault();
        return best is null ? (0, 0) : (best.Hz, best.Rate);
    }
}
