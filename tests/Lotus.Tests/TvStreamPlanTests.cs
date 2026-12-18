using System.Text.Json.Nodes;
using Lotus.Core.TvStream;
using Xunit;

namespace Lotus.Tests;

public sealed class TvStreamPlanTests
{
    [Fact]
    public void Stage_follows_install_login_and_service()
    {
        Assert.Equal(TvStage.NotInstalled, TvStreamPlan.Stage(new(false, null, false, false, false, true, null)));
        Assert.Equal(TvStage.NotConfigured, TvStreamPlan.Stage(new(true, "1", true, false, false, true, null)));
        Assert.Equal(TvStage.Stopped, TvStreamPlan.Stage(new(true, "1", false, true, true, true, null)));
        Assert.Equal(TvStage.Ready, TvStreamPlan.Stage(new(true, "1", true, true, true, true, null)));
    }

    [Fact]
    public void Merge_keeps_player_settings_drops_status_and_sets_lotus_keys()
    {
        var current = new JsonObject { ["status"] = true, ["platform"] = "windows", ["version"] = "2026.914", ["sunshine_name"] = "Sala", ["dd_configuration_option"] = "disabled" };
        var next = TvStreamPlan.MergeSettings(current);
        Assert.False(next.ContainsKey("status")); Assert.False(next.ContainsKey("platform")); Assert.False(next.ContainsKey("version"));
        Assert.Equal("Sala", next["sunshine_name"]!.GetValue<string>());
        Assert.Equal("ensure_active", next["dd_configuration_option"]!.GetValue<string>());
        Assert.Equal("auto", next["dd_refresh_rate_option"]!.GetValue<string>());
        Assert.Equal("disabled", next["dd_resolution_option"]!.GetValue<string>());
        Assert.True(TvStreamPlan.HasSettings(next)); Assert.False(TvStreamPlan.HasSettings(current));
        Assert.Equal("pc", next["origin_web_ui_allowed"]!.GetValue<string>());
        Assert.Equal("x360", next["gamepad"]!.GetValue<string>());
        Assert.Equal("disabled", current["dd_configuration_option"]!.GetValue<string>()); // the backup copy is untouched
    }

    [Fact]
    public void Global_prep_tells_lotus_about_any_stream_and_keeps_player_commands()
    {
        var exe = @"C:\P\Lotus.App.exe";
        var mine = new JsonArray(new JsonObject { ["do"] = "notepad.exe", ["undo"] = "", ["elevated"] = false }).ToJsonString();
        var current = new JsonObject { ["global_prep_cmd"] = mine };
        var next = TvStreamPlan.MergeSettings(current, exe);
        var list = (JsonArray)JsonNode.Parse(next["global_prep_cmd"]!.GetValue<string>())!;
        Assert.Equal(2, list.Count);
        Assert.Equal("notepad.exe", list[0]!["do"]!.GetValue<string>());
        Assert.Equal("\"C:\\P\\Lotus.App.exe\" --tv-stream-begin", list[1]!["do"]!.GetValue<string>());
        Assert.Equal("\"C:\\P\\Lotus.App.exe\" --tv-stream-end", list[1]!["undo"]!.GetValue<string>());
        Assert.True(TvStreamPlan.HasSettings(next, exe));
        Assert.False(TvStreamPlan.HasSettings(next, @"C:\Other\Lotus.App.exe")); // Lotus moved: written again
        // Applying twice never duplicates Lotus's entry; a dev build gets its own argument.
        var again = (JsonArray)JsonNode.Parse(TvStreamPlan.GlobalPrep(next["global_prep_cmd"]!.GetValue<string>(), exe, "--dev-instance"))!;
        Assert.Equal(2, again.Count);
        Assert.EndsWith("--tv-stream-begin --dev-instance", again[1]!["do"]!.GetValue<string>());
        Assert.Single((JsonArray)JsonNode.Parse(TvStreamPlan.GlobalPrep("not json", exe))!);
    }

    [Fact]
    public void Lotus_app_carries_its_cover()
    {
        Assert.Equal(@"C:\P\Assets\Tv\lotus-cover.png".Replace('\\', Path.DirectorySeparatorChar), TvStreamPlan.CoverPath(@"C:\P\Lotus.App.exe".Replace('\\', Path.DirectorySeparatorChar)));
        Assert.Equal("c.png", TvStreamPlan.LotusApp("x.exe", 0, cover: "c.png")["image-path"]!.GetValue<string>());
        Assert.Equal("", TvStreamPlan.LotusApp("x.exe", 0)["image-path"]!.GetValue<string>());
    }

    [Fact]
    public void Lotus_app_opens_lotus_mode_and_is_found_again()
    {
        var app = TvStreamPlan.LotusApp(@"C:\Users\x\AppData\Local\Programs\Lotus\app\Lotus.App.exe", -1);
        Assert.Equal("\"C:\\Users\\x\\AppData\\Local\\Programs\\Lotus\\app\\Lotus.App.exe\" --modo-lotus", app["cmd"]!.GetValue<string>());
        Assert.Equal(-1, app["index"]!.GetValue<int>());
        Assert.Equal("\"C:\\Users\\x\\AppData\\Local\\Programs\\Lotus\\app\\Lotus.App.exe\" --tv-stream-end", app["prep-cmd"]![0]!["undo"]!.GetValue<string>());
        var dev = TvStreamPlan.LotusApp(@"C:\b\Lotus.App.exe", 2, "--dev-instance");
        Assert.EndsWith("--modo-lotus --dev-instance", dev["cmd"]!.GetValue<string>());
        Assert.EndsWith("--tv-stream-end --dev-instance", dev["prep-cmd"]![0]!["undo"]!.GetValue<string>());
        Assert.EndsWith("--modo-lotus", TvStreamPlan.LotusApp("x.exe", 0, "--anything")["cmd"]!.GetValue<string>());
        var apps = new JsonArray(new JsonObject { ["name"] = "Desktop" }, new JsonObject { ["name"] = "Lotus" });
        Assert.Equal(1, TvStreamPlan.IndexOfLotusApp(apps));
        Assert.Equal(-1, TvStreamPlan.IndexOfLotusApp(new JsonArray(new JsonObject { ["name"] = "Steam Big Picture" })));
    }

    [Theory]
    [InlineData("1234", true)]
    [InlineData("0000", true)]
    [InlineData("123", false)]
    [InlineData("12345", false)]
    [InlineData("12a4", false)]
    [InlineData(null, false)]
    public void Pin_is_four_digits(string? pin, bool ok) => Assert.Equal(ok, TvStreamPlan.ValidPin(pin));

    [Fact]
    public void Password_is_long_and_plain()
    {
        var a = TvStreamPlan.NewPassword(); var b = TvStreamPlan.NewPassword();
        Assert.Equal(24, a.Length); Assert.NotEqual(a, b);
        Assert.True(TvStreamPlan.SafeCredential(a));
        Assert.False(TvStreamPlan.SafeCredential("a b\"c"));
    }

    private const string Hash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    [Fact]
    public void Installer_is_the_official_msi_with_github_hash()
    {
        var json = $$"""
        {"tag_name":"v2026.914.233613","draft":false,"assets":[
          {"name":"Sunshine-Windows-AMD64-portable.zip","browser_download_url":"https://github.com/LizardByte/Sunshine/releases/download/v2026.914.233613/Sunshine-Windows-AMD64-portable.zip","digest":"sha256:{{Hash}}","size":1},
          {"name":"Sunshine-Windows-AMD64-installer.msi","browser_download_url":"https://github.com/LizardByte/Sunshine/releases/download/v2026.914.233613/Sunshine-Windows-AMD64-installer.msi","digest":"sha256:{{Hash}}","size":42}]}
        """;
        var i = TvStreamPlan.PickInstaller(json);
        Assert.NotNull(i);
        Assert.Equal("2026.914.233613", i!.Version);
        Assert.Equal(Hash.ToUpperInvariant(), i.Sha256);
        Assert.Equal(42, i.Size);
        Assert.EndsWith("installer.msi", i.Url);
    }

    [Fact]
    public void Installer_from_the_new_official_owner_is_accepted()
    {
        var json = $"{{\"tag_name\":\"v2\",\"assets\":[{{\"name\":\"Sunshine-Windows-AMD64-installer.msi\",\"browser_download_url\":\"https://github.com/SunshineStream/Sunshine/releases/download/v2/Sunshine-Windows-AMD64-installer.msi\",\"digest\":\"sha256:{Hash}\",\"size\":5}}]}}";
        Assert.NotNull(TvStreamPlan.PickInstaller(json));
    }

    [Theory]
    [InlineData("https://example.com/Sunshine-Windows-AMD64-installer.msi", "sha256:" + Hash)]
    [InlineData("https://github.com/Someone/Sunshine/releases/download/v1/Sunshine-Windows-AMD64-installer.msi", "sha256:" + Hash)]
    [InlineData("https://github.com/LizardByte/Sunshine/releases/download/v1/Sunshine-Windows-AMD64-installer.msi", null)]
    [InlineData("https://github.com/LizardByte/Sunshine/releases/download/v1/Sunshine-Windows-AMD64-installer.msi", "md5:abc")]
    public void Installer_is_refused_without_official_address_or_hash(string url, string? digest)
    {
        var d = digest is null ? "" : $",\"digest\":\"{digest}\"";
        var json = $"{{\"tag_name\":\"v1\",\"assets\":[{{\"name\":\"Sunshine-Windows-AMD64-installer.msi\",\"browser_download_url\":\"{url}\"{d}}}]}}";
        Assert.Null(TvStreamPlan.PickInstaller(json));
    }

    [Fact]
    public void Devices_are_read_from_named_certs()
    {
        var list = TvStreamPlan.ParseDevices("""{"named_certs":[{"name":"Sala","uuid":"A1"},{"name":"Quarto","uuid":"B2"}],"status":true}""");
        Assert.Equal(["Sala", "Quarto"], list.Select(d => d.Name));
        Assert.Empty(TvStreamPlan.ParseDevices("""{"status":true}"""));
    }

    [Theory]
    [InlineData(true, null, TvStreamPlan.NetAdvice.Wired)]
    [InlineData(false, "5", TvStreamPlan.NetAdvice.Wifi5)]
    [InlineData(false, "6", TvStreamPlan.NetAdvice.Wifi5)]
    [InlineData(false, "2.4", TvStreamPlan.NetAdvice.Wifi24)]
    [InlineData(false, null, TvStreamPlan.NetAdvice.WifiUnknown)]
    public void Network_advice(bool wired, string? band, TvStreamPlan.NetAdvice expected) => Assert.Equal(expected, TvStreamPlan.Network(wired, band));

    [Theory]
    [InlineData(true, 100L, null, true, 40)]
    [InlineData(true, 1000L, null, true, 50)]
    [InlineData(false, 0L, "5", true, 40)]
    [InlineData(true, 100L, null, false, 20)]
    [InlineData(false, 0L, "5", false, 20)]
    [InlineData(false, 0L, "2.4", false, 15)]
    public void Bitrate_fits_the_link(bool wired, long mbps, string? band, bool tvWired, int expected) => Assert.Equal(expected, TvStreamPlan.SuggestedBitrate(wired, mbps, band, tvWired));
}
