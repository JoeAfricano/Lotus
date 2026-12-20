using System.Text;
using Lotus.Infrastructure.Games;
using Lotus.Infrastructure.Integrations;
using Xunit;

namespace Lotus.Tests;

// 20/12/2026: the monitor's refresh rate in small type beside the FPS, in every RivaTuner style.
[Collection(OverlayLayoutStatics.Name)]
public sealed class OverlayRefreshRateTests
{
    // Only the Premium Neon card for now (the player's choice, 20/12/2026); the other styles stay as they were.
    [Theory]
    [InlineData(LotusOverlayLayout.PremiumTop)] [InlineData(LotusOverlayLayout.PremiumPulse)] [InlineData(LotusOverlayLayout.Main)]
    [InlineData(LotusOverlayLayout.Neon)] [InlineData(LotusOverlayLayout.Lateral)] [InlineData(LotusOverlayLayout.Pulse)]
    public void Other_styles_have_no_refresh_rate(string variant) => Assert.DoesNotContain("LotusHz", LotusOverlayLayout.Text(variant));

    [Fact]
    public void The_neon_card_shows_the_refresh_rate_from_RivaTuner_and_hides_it_without_a_reading()
    {
        var text = LotusOverlayLayout.Text(LotusOverlayLayout.PremiumNeon);
        var ini = new IniText(text);
        int sources = int.Parse(ini.Get("General", "Sources")!), layers = int.Parse(ini.Get("General", "Layers")!);
        Assert.Contains("[Source" + (sources - 1) + "]", text); Assert.DoesNotContain("[Source" + sources + "]", text); // counters match the sections
        Assert.Contains("[Layer" + (layers - 1) + "]", text); Assert.DoesNotContain("[Layer" + layers + "]", text);
        Assert.Contains("Provider=HAL\r\nID=Display1 refresh rate", text);                 // RivaTuner's own reading: follows a mode change live
        Assert.Contains("Formula=if(validate(LotusDisplay1),int(LotusDisplay1+0.99),int(LotusDisplay0+0.99))", text); // rounded up: 74.97 -> 75
        Assert.Contains("Formula=if(validate(LotusHz),LotusHz > 0,0)", text);              // no reading = hidden, never "0 Hz"
        Assert.Contains("VisibilitySource=Lotus Hz Ok\r\nText=%LotusHz% Hz", text);
    }

    [Fact]
    public void An_older_export_gets_the_refresh_rate_once_and_a_hand_edited_copy_is_left_alone()
    {
        var dir = Path.Combine(Path.GetTempPath(), "lotus-hz-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var current = LotusOverlayLayout.Text(LotusOverlayLayout.PremiumNeon);
            var older = LotusOverlayLayout.Text(LotusOverlayLayout.PremiumNeon);
            // The refresh rate is appended after the player's layers: cutting it off gives the previous export.
            older = older[..older.IndexOf("[Source16]", StringComparison.Ordinal)].Replace("Sources=20", "Sources=16").Replace("Layers=17", "Layers=16");
            // An export of 28/11/2026 also carried an older latency line after the layout (Lotus's own addition, renewed with it).
            var oldLatency = "[Source16]\r\nName=Lotus Latency\r\nUnits=\r\nFormat=%.0f\r\nFormula=reflexlatency(1,12)\r\nProvider=HAL\r\nID=Stub\r\n";
            var neon = Path.Combine(dir, LotusOverlayLayout.FileFor(LotusOverlayLayout.PremiumNeon));
            File.WriteAllBytes(neon, Encoding.Latin1.GetBytes(older.TrimEnd('\r', '\n').Replace("Sources=16", "Sources=17") + "\r\n" + oldLatency));

            Assert.True(LotusOverlayLayout.RefreshGenerated(dir));
            Assert.Equal(current, File.ReadAllText(neon, Encoding.Latin1));
            Assert.False(LotusOverlayLayout.RefreshGenerated(dir)); // already current: nothing to write

            var edited = older.Replace("PositionX=1627", "PositionX=1600"); // the player moved the FPS by hand
            File.WriteAllText(neon, edited, Encoding.Latin1);
            Assert.False(LotusOverlayLayout.RefreshGenerated(dir));
            Assert.Equal(edited, File.ReadAllText(neon, Encoding.Latin1));
        }
        finally { Directory.Delete(dir, true); }
    }
}
