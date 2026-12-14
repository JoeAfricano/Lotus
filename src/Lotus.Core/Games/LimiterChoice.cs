namespace Lotus.Core.Games;

// One "Ligar" button: Lotus picks the RivaTuner mode for this game and this monitor. Returns the mode ("fluid",
// "responsive", "scanline" or null when RivaTuner's limiter should stay off) and the text key that says why.
//  - Frame generation (when the player keeps it on, or on VRR monitors of 120 Hz+, see FrameGenFits): only Reflex gets along with it (NVIDIA, Direct3D 11/12); elsewhere the game's own limit.
//  - Otherwise front edge sync for everyone (José, 29/11/2026), below the refresh rate with FreeSync/G-Sync and with V-Sync
//    (console-like) on fixed refresh. Reflex without frame generation is the player's choice in Personalizado.
public static class LimiterChoice
{
    public const double MaxGpuBusyForScanline = 75, HeadroomWithoutGpuData = 1.2;
    public const int MinRefreshForFrameGen = 120; // half of a VRR cap near 120 Hz keeps ~60 real frames

    // Frame generation makes sense only when its real half still answers fast: VRR and a monitor of 120 Hz or more.
    // Elsewhere Lotus advises turning it off and picks the limiter as for any game.
    public static bool FrameGenFits(bool adaptiveSync, int refreshHz) => adaptiveSync && refreshHz >= MinRefreshForFrameGen;

    public static (string? Mode, string Why) Pick(GamesViewModel.LowLatencyInfo info, bool adaptiveSync, int refreshHz, double? lastAverageFps, double? lastGpuBusy)
    {
        var reflex = info.Nvidia && info.ReflexFits;
        // Fixed refresh with the player's frame generation on NVIDIA: the driver's V-Sync plus RivaTuner's Reflex limiter
        // ("fgvsync"). Gothic 1 Remake, 75 Hz (22/11/2026), walking: no tearing, frametime p99 13.6 ms, 59 ms; Reflex without
        // V-Sync showed frames in pairs with tearing; scanline sync was smooth but at 105 ms. With VRR, Reflex as before.
        if (info.FrameGen && info.UsesFrameGen && reflex && !adaptiveSync) return ("fgvsync", "LlWhyFrameGenVsync");
        if (info.FrameGen && (info.UsesFrameGen || FrameGenFits(adaptiveSync, refreshHz)))
            return reflex ? ("responsive", info.UsesFrameGen && !FrameGenFits(adaptiveSync, refreshHz) ? "LlWhyFrameGenChosen" : "LlWhyFrameGen") : (null, "LlFrameGenOther");
        // Without frame generation the front edge is the default for everyone (José, 29/11/2026): Reflex stays a choice
        // NVIDIA players can make in Personalizado.
        if (adaptiveSync) return ("fluid", "LlWhyVrrFluid");
        // Fixed refresh: front edge sync (scanline sync only by hand). A measured choice per game (LimiterTrial) can offer Reflex.
        return ("fluid", lastAverageFps is null ? "LlWhyFluidMeasure" : "LlWhyFluid");
    }
}
