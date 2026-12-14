using System.Security.Cryptography;
using System.Text;
using Lotus.Infrastructure.Integrations;
using Lotus.LatencyConsole;
using Xunit;

namespace Lotus.Tests;

// PC Latency on the Neon card (28/11/2026): PresentMon 2.6.0 behind RivaTuner's own provider.
public sealed class LatencyColumnsTests
{
    private const string Header = "Application,ProcessID,MsBetweenSimulationStart,MsPCLatency,MsCPUBusy";

    [Fact]
    public void Value_is_pc_latency_plus_one_game_frame_under_the_name_RivaTuner_shows()
    {
        var c = new LatencyColumns();
        Assert.Equal("Application,ProcessID,MsBetweenSimulationStart,MsClickToPhotonLatency,MsCPUBusy", c.Convert(Header, 0));
        Assert.Equal("g.exe,1,13.34,56.6400,2.0", c.Convert("g.exe,1,13.34,43.3,2.0", 10));
    }

    // Measured pairs, Wukong, 28/11/2026: PresentMon's value (Neon), frame time, what the NVIDIA App showed (means of the captures).
    [Theory]
    [InlineData(44.3, 13.34, 57.8)] [InlineData(45.7, 16.67, 62.4)] [InlineData(53.7, 20.0, 73.6)] [InlineData(60.7, 25.0, 85.2)] [InlineData(74.3, 33.33, 108.1)] [InlineData(54.0, 22.22, 76.9)]
    public void Matches_the_NVIDIA_App_at_every_frame_rate_measured(double pc, double frame, double nvidia)
    {
        var c = new LatencyColumns(); c.Convert(Header, 0);
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var shown = double.Parse(Cell(c.Convert($"g,1,{frame.ToString(inv)},{pc.ToString(inv)},2", 1)), inv);
        Assert.InRange(Math.Abs(shown - nvidia), 0, 1.5);
    }

    // DLSS frame generation, Wukong, 28/11/2026: the NVIDIA App showed PresentMon's own value (91.1 against 91.5), without the extra frame.
    [Fact]
    public void With_frame_generation_the_value_is_PresentMons_own()
    {
        var c = new LatencyColumns(); c.Convert(Header, 0); var last = "";
        for (var i = 1; i <= 300; i++) last = c.Convert(i % 2 == 0 ? "g,1,26.68,84.86,2" : "g,1,NA,98.2,2", i * 13.34);
        Assert.InRange(double.Parse(Cell(last), System.Globalization.CultureInfo.InvariantCulture), 91, 92);
    }

    [Fact]
    public void A_stray_present_without_a_frame_start_is_not_frame_generation()
    {
        var c = new LatencyColumns(); c.Convert(Header, 0); var last = "";
        for (var i = 1; i <= 300; i++) last = c.Convert(i % 60 == 0 ? "g,1,NA,44.3,2" : "g,1,13.34,44.3,2", i * 13.34);
        Assert.InRange(double.Parse(Cell(last), System.Globalization.CultureInfo.InvariantCulture), 57, 58);
    }

    [Fact]
    public void Turning_generation_off_brings_the_extra_frame_back()
    {
        var c = new LatencyColumns(); c.Convert(Header, 0); var last = "";
        for (var i = 1; i <= 300; i++) c.Convert(i % 2 == 0 ? "g,1,26.68,84.86,2" : "g,1,NA,98.2,2", i * 13.34);
        for (var i = 301; i <= 700; i++) last = c.Convert("g,1,13.34,44.3,2", i * 13.34);
        Assert.InRange(double.Parse(Cell(last), System.Globalization.CultureInfo.InvariantCulture), 57, 58);
    }

    [Fact]
    public void The_real_click_column_does_not_compete()
    {
        var c = new LatencyColumns();
        Assert.Equal("Application,MsBetweenSimulationStart,MsClickToPhotonLatency,MsMouseClickToPhoton", c.Convert("Application,MsBetweenSimulationStart,MsPCLatency,MsClickToPhotonLatency", 0));
        Assert.Equal("g.exe,10,50.0000,9", c.Convert("g.exe,10,40,9", 1));
    }

    [Fact]
    public void The_value_is_the_mean_of_the_last_three_seconds_and_dropped_frames_do_not_pull_it_down()
    {
        var c = new LatencyColumns(); c.Convert(Header, 0);
        Assert.Equal("50.0000", Cell(c.Convert("g,1,10,40,2", 100)));
        Assert.Equal("55.0000", Cell(c.Convert("g,1,10,50,2", 200)));
        Assert.Equal("55.0000", Cell(c.Convert("g,1,10,NA,2", 300)));  // not displayed: held, not zero
        Assert.Equal("60.0000", Cell(c.Convert("g,1,10,NA,2", 3150))); // the first left the window
        Assert.Equal("NA", Cell(c.Convert("g,1,10,NA,2", 3300)));      // three seconds without readings: nothing to show
    }

    [Fact]
    public void Nothing_is_made_up()
    {
        var c = new LatencyColumns();
        Assert.Equal("warning: 5 ETW events were lost.", c.Convert("warning: 5 ETW events were lost.", 0));
        c.Convert(Header, 0);
        Assert.Equal("NA", Cell(c.Convert("g,1,10,NA,2", 1))); Assert.Equal("NA", Cell(c.Convert("g,1,10,0,2", 2)));
        Assert.Equal("NA", Cell(c.Convert("g,1,10,-5,2", 3))); Assert.Equal("NA", Cell(c.Convert("g,1,10,99999,2", 4)));
        var noFrame = new LatencyColumns(); noFrame.Convert(Header, 0);
        Assert.Equal("NA", Cell(noFrame.Convert("g,1,NA,40,2", 1)));   // frame time unknown: the NVIDIA App's count cannot be given
        var older = new LatencyColumns(); older.Convert("Application,ProcessID,X,MsPCLatency,Y", 0);
        Assert.Equal("NA", Cell(older.Convert("g,1,1,40,2", 1)));
        var none = new LatencyColumns();
        Assert.Equal("Application,A", none.Convert("Application,A", 5)); Assert.Equal("g,1", none.Convert("g,1", 6)); // no such column: untouched
    }
    private static string Cell(string line) => line.Split(',')[3];
}
public sealed class RtssLatencyConsoleTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "lotus-pcl-" + Guid.NewGuid().ToString("N"));
    private string Plugin => Path.Combine(root, "plugin");
    private string Backups => Path.Combine(root, "backups");
    private string Cfg => Path.Combine(Plugin, "PresentMonDataProvider.cfg");
    private const string Original = "[Settings]\r\nConsoleMode \t= 1\r\nConsolePath \t= PresentMon-2.3.1-x64-DLSS4.exe\r\nConsoleCmd  \t= \r\nSleepPeriod\t= 16\r\n";
    private static readonly byte[] Tool = Encoding.ASCII.GetBytes("presentmon");
    private static readonly string Digest = Convert.ToHexString(SHA256.HashData(Tool));
    public RtssLatencyConsoleTests() { Directory.CreateDirectory(Plugin); File.WriteAllText(Cfg, Original); }
    public void Dispose() => Directory.Delete(root, true);

    [Fact]
    public void On_changes_one_line_and_off_gives_the_file_back()
    {
        RtssLatencyConsole.Install(Plugin, Backups, Tool, Digest);
        Assert.True(RtssLatencyConsole.Installed(Plugin));
        Assert.Equal(Original.Replace("PresentMon-2.3.1-x64-DLSS4.exe", "PresentMon-2.6.0-Lotus.exe"), File.ReadAllText(Cfg));
        Assert.Equal(Tool, File.ReadAllBytes(Path.Combine(Plugin, RtssLatencyConsole.CoreName)));
        RtssLatencyConsole.Install(Plugin, Backups, Tool, Digest); // twice: the backup is still the player's
        Assert.True(RtssLatencyConsole.Remove(Plugin, Backups));
        Assert.Equal(Original, File.ReadAllText(Cfg));
        Assert.Equal(["PresentMonDataProvider.cfg"], Directory.GetFiles(Plugin).Select(Path.GetFileName));
    }

    [Fact]
    public void Off_keeps_other_lines_changed_meanwhile()
    {
        RtssLatencyConsole.Install(Plugin, Backups, Tool, Digest);
        File.WriteAllText(Cfg, File.ReadAllText(Cfg).Replace("= 16", "= 100"));
        Assert.True(RtssLatencyConsole.Remove(Plugin, Backups));
        Assert.Equal(Original.Replace("= 16", "= 100"), File.ReadAllText(Cfg));
    }

    [Fact]
    public void A_wrong_PresentMon_or_an_unknown_RivaTuner_changes_nothing()
    {
        Assert.Throws<InvalidDataException>(() => RtssLatencyConsole.Install(Plugin, Backups, [1, 2], Digest));
        File.WriteAllText(Cfg, "[Settings]\r\n");
        Assert.Throws<InvalidDataException>(() => RtssLatencyConsole.Install(Plugin, Backups, Tool, Digest));
        Assert.Equal(["PresentMonDataProvider.cfg"], Directory.GetFiles(Plugin).Select(Path.GetFileName));
    }

    [Fact]
    public void Files_still_in_use_are_deleted_when_they_are_let_go_and_never_while_active()
    {
        RtssLatencyConsole.Install(Plugin, Backups, Tool, Digest);
        Assert.False(RtssLatencyConsole.DeleteFiles(Plugin, 1)); // RivaTuner still points at them
        var held = File.Open(Path.Combine(Plugin, RtssLatencyConsole.CoreName), FileMode.Open, FileAccess.Read, FileShare.Read);
        _ = Task.Run(async () => { await Task.Delay(500); held.Dispose(); });
        Assert.True(RtssLatencyConsole.Remove(Plugin, Backups));
        Assert.Equal(["PresentMonDataProvider.cfg"], Directory.GetFiles(Plugin).Select(Path.GetFileName));
    }

    [Fact]
    public void Off_without_the_backup_does_not_guess()
    {
        RtssLatencyConsole.Install(Plugin, Backups, Tool, Digest);
        File.Delete(Path.Combine(Backups, RtssLatencyConsole.BackupName));
        Assert.False(RtssLatencyConsole.Remove(Plugin, Backups)); Assert.True(RtssLatencyConsole.Installed(Plugin));
    }

    [Fact]
    public async Task PresentMon_is_downloaded_once_and_only_accepted_with_the_right_hash()
    {
        var path = Path.Combine(root, "tool", "pm.exe"); var calls = 0;
        Assert.False(await RtssLatencyConsole.EnsurePresentMonAsync(path, () => Task.FromResult(new byte[] { 9 }), Digest)); Assert.False(File.Exists(path));
        Task<byte[]> Get() { calls++; return Task.FromResult(Tool); }
        Assert.True(await RtssLatencyConsole.EnsurePresentMonAsync(path, Get, Digest)); Assert.True(await RtssLatencyConsole.EnsurePresentMonAsync(path, Get, Digest));
        Assert.Equal(1, calls);
        Assert.False(await RtssLatencyConsole.EnsurePresentMonAsync(Path.Combine(root, "x", "pm.exe"), () => throw new HttpRequestException(), Digest));
    }

    [Fact]
    public void The_console_ships_inside_Lotus() => Assert.Equal((byte)'M', RtssLatencyConsole.ConsoleBytes()[0]);
}