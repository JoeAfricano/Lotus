using Lotus.Infrastructure.Games;
using Lotus.Infrastructure.Integrations;
using Xunit;

namespace Lotus.Tests;

// Item 9 (28/11/2026): the latency line on the player's Neon card, smallest change possible, off by default.
[Collection(OverlayLayoutStatics.Name)]
public sealed class OverlayLatencyTests
{
    [Fact]
    public void Latency_line_only_adds_to_the_neon_layout()
    {
        LotusOverlayLayout.MonitorHz = () => 75;
        var original = LotusOverlayLayout.Text(LotusOverlayLayout.PremiumNeon);
        var added = LotusOverlayLayout.WithLatency(original);
        var head = original[..original.IndexOf("[Source0]", StringComparison.Ordinal)];
        Assert.Contains("Sources=19", added); Assert.Contains("Layers=19", added);           // 16 + 3 sources, 16 + 1 (monitor Hz) + 2 layers
        var expectedHead = head.Replace("Sources=16", "Sources=19").Replace("Layers=17", "Layers=19");
        Assert.StartsWith(expectedHead, added);                                                // nothing else in the header moved
        Assert.StartsWith(original[original.IndexOf("[Source0]", StringComparison.Ordinal)..].TrimEnd(), added[expectedHead.Length..]); // every original line kept, in order
        Assert.Contains("Provider=PresentMon\r\nID=ClickToPhotonLatency", added); // the column the console fills with the PC latency
        Assert.Contains("Formula=if(validate(LotusLatency),LotusLatency > 0,0)", added); Assert.Contains("Formula=if(validate(LotusLatency),LotusLatency <= 0,1)", added); // 0 = no reading, never "0 ms"
        Assert.Contains("VisibilitySource=Lotus Latency Missing\r\nText=LAT --", added);        // "--" while there is no reading (the em dash did not render)
        Assert.Contains("[Layer18]", added); Assert.Contains("[Source18]", added);
    }

    [Fact]
    public void Off_exports_the_layout_byte_for_byte_and_on_adds_the_line()
    {
        var dir = Path.Combine(Path.GetTempPath(), "lotus-ovl-" + Guid.NewGuid().ToString("N"));
        try
        {
            LotusOverlayLayout.LatencyLine = false;
            var off = File.ReadAllBytes(LotusOverlayLayout.Export(dir, LotusOverlayLayout.PremiumNeon));
            Assert.Equal(System.Text.Encoding.Latin1.GetBytes(LotusOverlayLayout.Text(LotusOverlayLayout.PremiumNeon)), off);
            LotusOverlayLayout.LatencyLine = true;
            var on = System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(LotusOverlayLayout.Export(dir, LotusOverlayLayout.PremiumNeon)));
            Assert.Contains("LAT %LotusLatency% ms", on); Assert.Contains("Text=<FR>", on); Assert.DoesNotContain("FramerateDisplayed", on); // FPS stays RivaTuner's own
            Assert.DoesNotContain("Provider=PresentMon", System.Text.Encoding.Latin1.GetString(off));
            var preview = RtssLayoutPreview.Render(LotusOverlayLayout.PremiumNeon);
            Assert.True(preview.Png.Length > 1000);
            if (Environment.GetEnvironmentVariable("LOTUS_DUMP_OVL") is { Length: > 0 } ovl) File.Copy(Path.Combine(dir, "Lotus-Premium-neon.ovl"), ovl, true);
            if (Environment.GetEnvironmentVariable("LOTUS_DUMP_PREVIEW") is { Length: > 0 } dump) File.WriteAllBytes(dump, preview.Png);
        }
        finally { LotusOverlayLayout.LatencyLine = false; Directory.Delete(dir, true); }
    }

    public static TheoryData<string> Styles() => [.. LotusOverlayLayout.Variants];

    [Theory, MemberData(nameof(Styles))]
    public void Every_style_has_the_line_when_on_and_is_untouched_when_off(string variant)
    {
        try
        {
            LotusOverlayLayout.LatencyLine = false;
            var off = LotusOverlayLayout.Text(variant);
            Assert.DoesNotContain("LotusLatency", off);
            LotusOverlayLayout.LatencyLine = true;
            var on = LotusOverlayLayout.Text(variant); var ini = new IniText(on); var before = new IniText(off);
            int N(IniText i, string k) => int.Parse(i.Get("General", k)!, System.Globalization.CultureInfo.InvariantCulture);
            Assert.Equal(N(before, "Sources") + 3, N(ini, "Sources"));
            Assert.Equal("PresentMon", ini.Get("Source" + N(before, "Sources"), "Provider"));
            var window = variant == LotusOverlayLayout.Window;
            var added = N(ini, "Layers") - N(before, "Layers");
            Assert.True(window ? added == 0 : added is 2 or 3); // the window draws its own
            for (var i = 0; i < N(ini, "Layers"); i++) Assert.NotNull(ini.Get("Layer" + i, "Text")); // numbered without holes
            if (!window)
            {
                Assert.Contains("%LotusLatency% ms", on); Assert.Matches(@"VisibilitySource=Lotus Latency Missing\r?\nText=(LAT )?--", on);
                Assert.True(RtssLayoutPreview.Render(variant).Png.Length > 1000);
            }
            foreach (var line in off.Split('\n').Where(l => !l.StartsWith("Sources=") && !l.StartsWith("Layers=")).Select(l => l.TrimEnd()).Where(l => l.Length > 0)) Assert.Contains(line, on); // nothing of the design is lost
        }
        finally { LotusOverlayLayout.LatencyLine = false; }
    }
}

// A PresentMon data provider left running by a killed RTSS kept every PresentMon source of the overlay empty (28/11/2026).
public sealed class RtssPluginCleanupTests
{
    [Theory]
    [InlineData(@"C:\Program Files (x86)\RivaTuner Statistics Server\Plugins\Client\PresentMonDataProvider\PresentMonDataProvider.exe", true)]
    [InlineData(@"C:\Program Files (x86)\RivaTuner Statistics Server\Plugins\Client\PresentMonDataProvider\PresentMon-2.3.1-x64-DLSS4.exe", true)]
    [InlineData(@"C:\Program Files (x86)\RivaTuner Statistics Server\RTSS.exe", false)]
    [InlineData(@"C:\Users\a\AppData\Local\Lotus\Tools\PresentMon\2.6.0\PresentMon-2.6.0-x64.exe", false)] // Lotus's own recorder stays
    [InlineData(null, false)]
    public void Only_RivaTuners_plugin_processes_are_stopped_on_restart(string? path, bool expected) =>
        Assert.Equal(expected, RtssRestart.IsPluginProcess(path, @"C:\Program Files (x86)\RivaTuner Statistics Server"));
}
// LotusOverlayLayout.LatencyLine is static: these tests switch it, so nothing else may export a layout at the same time.
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class OverlayLayoutStatics { public const string Name = "OverlayLayoutStatics"; }
