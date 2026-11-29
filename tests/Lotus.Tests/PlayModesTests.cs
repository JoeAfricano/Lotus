using Lotus.Core.Games;
using Xunit;

namespace Lotus.Tests;

// "Escolha seu tipo de jogo" (28/11/2026): Modo PC, Modo Console and Personalizado cards on the Otimizar screen.
public sealed class PlayModesTests
{
    [Fact]
    public void The_card_in_use_follows_the_saved_plan()
    {
        Assert.Null(PlayModes.Current(new GamePlayPrefs()));
        Assert.Equal(PlayModes.Console, PlayModes.Current(new GamePlayPrefs { Prefer60 = true, Presentation = new(true, "d", 1920, 1080, 60, "fluid") }));
        Assert.Equal(PlayModes.Pc, PlayModes.Current(new GamePlayPrefs { Presentation = new(true, "d", 1920, 1080, 0, "auto") }));
        Assert.Equal(PlayModes.Custom, PlayModes.Current(new GamePlayPrefs { Presentation = new(true, "d", 1920, 1080, 75, "responsive") }));
        Assert.Equal(PlayModes.Custom, PlayModes.Current(new GamePlayPrefs { Presentation = new(true, "d", 1920, 1080, 0, "auto"), PacingPreset = PacingPresets.LowLatency }));
    }

    [Fact]
    public void Saving_Personalizado_moves_the_badge_off_Modo_Console()
    {
        // José, 29/11/2026: after Personalizado the badge still said Modo Console (Prefer60 won). The last card chosen wins.
        var custom = new GamePlayPrefs { PlayMode = PlayModes.Custom, Prefer60 = true, Presentation = new(true, "d", 1920, 1080, 0, "auto") };
        Assert.Equal(PlayModes.Custom, PlayModes.Current(custom));
        Assert.Null(PlayModes.Current(custom with { Presentation = custom.Presentation with { Enabled = false }, Prefer60 = false })); // plan turned off
        Assert.Equal(PlayModes.Console, PlayModes.Current(custom with { PlayMode = PlayModes.Console }));
        Assert.Equal(PlayModes.Pc, PlayModes.Current(custom with { PlayMode = PlayModes.Pc, Prefer60 = false }));
        // "Usar este modo" on Personalizado: the plan saved there, or the custom plan in use from before 1.0.11.
        Assert.Null(GamesViewModel.SavedCustom(new GamePlayPrefs { Prefer60 = true, Presentation = new(true, "d", 1920, 1080, 60, "auto") }));
        Assert.Equal("responsive", GamesViewModel.SavedCustom(new GamePlayPrefs { Presentation = new(true, "d", 1920, 1080, 75, "responsive", 74.97, RequestedCap: 0) })!.Limiter);
        Assert.Equal(0, GamesViewModel.SavedCustom(new GamePlayPrefs { Presentation = new(true, "d", 1920, 1080, 75, "responsive", 74.97, RequestedCap: 0) })!.Cap);
        var kept = new GamePresentationPrefs(true, "d", 1920, 1080, 75, "back");
        Assert.Equal(kept, GamesViewModel.SavedCustom(new GamePlayPrefs { Prefer60 = true, CustomPlan = kept }));
    }

    [Fact]
    public void Cards_say_what_each_mode_sets_on_this_monitor()
    {
        var pc = PlayModes.For(PlayModes.Pc, 75, 74.973, frameGen: false, nvidia: true, vrr: false);
        Assert.Equal((75, 74.97, "front-edge"), (pc.Hz, pc.Cap, pc.Pacing)); // front edge by default, NVIDIA too (29/11/2026)
        Assert.Equal("front-edge", PlayModes.For(PlayModes.Console, 75, 74.973, false, nvidia: true, vrr: false).Pacing);
        Assert.Equal("front-edge", PlayModes.For(PlayModes.Pc, 144, 143.9, false, nvidia: true, vrr: true).Pacing);
        Assert.Equal("reflex", PlayModes.For(PlayModes.Pc, 144, 143.9, frameGen: true, nvidia: true, vrr: true).Pacing); // frame generation needs Reflex
        Assert.Equal("front-edge", PlayModes.For(PlayModes.Pc, 75, 74.973, false, nvidia: false, vrr: false).Pacing);
        var console = PlayModes.For(PlayModes.Console, 75, 74.973, false, true, false);
        Assert.Equal((60, 59.99), (console.Hz, console.Cap));
        Assert.Equal("vsync-reflex", PlayModes.For(PlayModes.Console, 75, 74.973, frameGen: true, nvidia: true, vrr: false).Pacing); // Gothic's preset
        Assert.Equal("front-edge", PlayModes.For(PlayModes.Pc, 75, 74.973, frameGen: true, nvidia: false, vrr: false).Pacing);   // no Reflex off NVIDIA
        var vrr = PlayModes.For(PlayModes.Console, 144, 143.9, false, true, vrr: true);
        Assert.Equal((144, 60.0), (vrr.Hz, vrr.Cap)); // with G-Sync/FreeSync the rate stays and RivaTuner caps 60
    }
}