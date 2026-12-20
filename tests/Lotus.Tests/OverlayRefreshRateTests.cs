using System.Text;
using Lotus.Infrastructure.Games;
using Lotus.Infrastructure.Integrations;
using Xunit;

namespace Lotus.Tests;

// 20/12/2026: the monitor's refresh rate set in Windows, in small type above the FPS of the Premium Neon card.
// RivaTuner's own "Display refresh rate" is measured live and jumped (74/75/77): the player wanted the fixed rate.
[Collection(OverlayLayoutStatics.Name)]
public sealed class OverlayRefreshRateTests
{
    // Only the Premium Neon card for now (the player's choice); the other styles stay as they were.
    [Theory]
    [InlineData(LotusOverlayLayout.PremiumTop)] [InlineData(LotusOverlayLayout.PremiumPulse)] [InlineData(LotusOverlayLayout.Main)]
    [InlineData(LotusOverlayLayout.Neon)] [InlineData(LotusOverlayLayout.Lateral)] [InlineData(LotusOverlayLayout.Pulse)]
    public void Other_styles_have_no_refresh_rate(string variant)
    {
        LotusOverlayLayout.MonitorHz = () => 75;
        Assert.DoesNotContain("Monitor refresh rate", LotusOverlayLayout.Text(variant));
    }

    [Fact]
    public void The_neon_card_shows_the_rate_set_in_Windows_as_fixed_text()
    {
        LotusOverlayLayout.MonitorHz = () => 75;
        var text = LotusOverlayLayout.Text(LotusOverlayLayout.PremiumNeon);
        var ini = new IniText(text);
        int layers = int.Parse(ini.Get("General", "Layers")!);
        Assert.Equal("16", ini.Get("General", "Sources"));                       // no RivaTuner source: nothing measured, nothing jumping
        Assert.Contains("[Layer" + (layers - 1) + "]\r\nName=Monitor refresh rate\r\nText=75 Hz\r\n", text);
        Assert.DoesNotContain("[Layer" + layers + "]", text);
        Assert.DoesNotContain("refresh rate\r\nProvider", text);
    }

    [Theory]
    [InlineData(null)] [InlineData(0)] [InlineData(5000)]
    public void No_sensible_reading_means_no_text(int? hz)
    {
        LotusOverlayLayout.MonitorHz = () => hz;
        Assert.DoesNotContain("Monitor refresh rate", LotusOverlayLayout.Text(LotusOverlayLayout.PremiumNeon));
    }

    [Fact]
    public void A_new_rate_rewrites_the_export_and_a_hand_edited_copy_is_left_alone()
    {
        var dir = Path.Combine(Path.GetTempPath(), "lotus-hz-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            LotusOverlayLayout.MonitorHz = () => 60;
            var neon = LotusOverlayLayout.Export(dir, LotusOverlayLayout.PremiumNeon);
            Assert.Contains("Text=60 Hz", File.ReadAllText(neon, Encoding.Latin1));
            Assert.False(LotusOverlayLayout.RefreshGenerated(dir));               // same rate: nothing to write

            LotusOverlayLayout.MonitorHz = () => 75;                              // the player changed the monitor's rate
            Assert.True(LotusOverlayLayout.RefreshGenerated(dir));
            Assert.Equal(LotusOverlayLayout.Text(LotusOverlayLayout.PremiumNeon), File.ReadAllText(neon, Encoding.Latin1));

            // An export from before the rate existed, with an older latency line (Lotus's own addition), also gets it.
            var older = LotusOverlayLayout.Text(LotusOverlayLayout.PremiumNeon);
            older = older[..older.IndexOf("[Layer16]", StringComparison.Ordinal)].Replace("Layers=17", "Layers=16")
                + "[Source16]\r\nName=Lotus Latency\r\nUnits=\r\nFormat=%.0f\r\nFormula=reflexlatency(1,12)\r\nProvider=HAL\r\nID=Stub\r\n";
            File.WriteAllText(neon, older.Replace("Sources=16", "Sources=17"), Encoding.Latin1);
            Assert.True(LotusOverlayLayout.RefreshGenerated(dir));
            Assert.Contains("Text=75 Hz", File.ReadAllText(neon, Encoding.Latin1));

            var edited = File.ReadAllText(neon, Encoding.Latin1).Replace("PositionX=1627", "PositionX=1600"); // the player moved the FPS
            File.WriteAllText(neon, edited.Replace("Text=75 Hz", "Text=60 Hz"), Encoding.Latin1);
            Assert.False(LotusOverlayLayout.RefreshGenerated(dir));
            Assert.Contains("PositionX=1600", File.ReadAllText(neon, Encoding.Latin1));
        }
        finally { Directory.Delete(dir, true); }
    }
}
