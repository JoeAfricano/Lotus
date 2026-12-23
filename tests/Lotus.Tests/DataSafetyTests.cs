using System.Security.Cryptography;
using Lotus.Core; using Lotus.Core.Games; using Lotus.Core.Updates; using Lotus.Infrastructure; using Lotus.Infrastructure.Games;
using Serilog; using Xunit;
namespace Lotus.Tests;
public sealed class DataSafetyTests
{
    private readonly string dir = Directory.CreateTempSubdirectory("LotusSafety").FullName;
    [Fact] public void Prefs_DamagedFileKeepsGoodBackup()
    {
        var f = Path.Combine(dir, "p.json"); var s = new JsonPreferencesStore(f, new LoggerConfiguration().CreateLogger());
        s.TrySave(new() { DisplayName = "Player" }); s.TrySave(new() { DisplayName = "Player", Language = "en-US" });
        File.WriteAllText(f, "{ cut");
        var l = s.Load(); s.TrySave(l.Value with { Language = "pt-BR" });
        var bak = File.ReadAllText(f + ".bak");
        Assert.True(l.Value.DisplayName == "Player" || bak.Contains("Player"), "loaded='" + l.Value.DisplayName + "' bak=" + bak);
    }
    [Fact] public void Journal_DamagedFileKeepsFavorites()
    {
        var f = Path.Combine(dir, "player.json"); File.WriteAllText(f, "{ \"Favorites\": [\"a\",\"b\"], cut");
        var j = new PlayerJournal(new JsonPlayerJournalStore(f), _ => { }); j.SetFavorite("c", true);
        Assert.True(Directory.GetFiles(dir).Any(x => File.ReadAllText(x).Contains("\"a\"")), File.ReadAllText(f));
    }
    private sealed class J : IBoostJournal { public List<BoostRecord> S = []; public IReadOnlyList<BoostRecord> Load() => [.. S]; public void Save(IReadOnlyList<BoostRecord> r) => S = [.. r]; public void Clear() => S = []; }
    private sealed class Step : IBoostStep { public bool Fail; public string Id => BoostSteps.Power; public string? Apply(RunningGame g) => "old"; public bool Revert(string s) => Fail ? throw new InvalidOperationException() : true; }
    [Fact] public void Boost_FailedUndoIsRetried()
    {
        var j = new J(); var st = new Step(); var b = new GameBoost([st], j);
        b.Start(null!, new()); st.Fail = true; b.Stop(); st.Fail = false;
        Assert.Contains(BoostSteps.Power, new GameBoost([st], j).Recover());
    }
    private sealed class Src : IUpdateSource { public UpdateRelease? R; public byte[] P = []; public Task<UpdateRelease?> LatestAsync(CancellationToken t) => Task.FromResult(R); public async Task DownloadAsync(UpdateRelease r, Stream s, IProgress<long> p, CancellationToken t) => await s.WriteAsync(P, t); }
    private sealed class Ins : IUpdateInstaller { public byte[]? B; public void Install(string p) => B = File.ReadAllBytes(p); }
    [Fact] public async Task Update_NewerReleaseReplacesOldDownload()
    {
        UpdateRelease R(string v, byte[] b) => new(UpdateVersions.Parse(v)!, v, "Lotus " + v, "", DateTimeOffset.Now, "https://x/Lotus-" + v + ".exe", "Lotus-" + v + ".exe", b.Length, Convert.ToHexString(SHA256.HashData(b)), "https://x");
        var s = new Src { P = [1], R = R("v2.2.0", [1]) }; var i = new Ins();
        var vm = new UpdateViewModel(s, i, new(2, 1, 8), new TextCatalog(), _ => { }, dir);
        await vm.CheckAsync(); Assert.True(await vm.DownloadAsync());
        s.P = [2]; s.R = R("v2.3.0", [2]);
        await vm.CheckAsync(); await vm.DownloadAsync(); vm.Install();
        Assert.Equal<byte>([2], i.B!);
    }

    [Fact] public void Boost_StepLeftToUndoIsNotAppliedAgain()
    {
        var j = new J(); var st = new Step(); var b = new GameBoost([st], j);
        b.Start(null!, new()); st.Fail = true; b.Stop();
        Assert.False(b.IsActive); Assert.Single(j.S);
        Assert.Empty(b.Start(null!, new()).Applied); // still cannot be undone: the first original stays the one to go back to
        Assert.Equal("old", Assert.Single(j.S).Saved);
        st.Fail = false; Assert.Contains(BoostSteps.Power, b.Stop()); Assert.Empty(j.S);
    }

    private const string Cable = "{11111111-1111-1111-1111-111111111111}", Wifi = "{22222222-2222-2222-2222-222222222222}";
    [Fact] public void Dns_EachAdapterKeepsItsOwnOriginal()
    {
        var f = Path.Combine(dir, "DnsBackup.json");
        File.WriteAllText(f, System.Text.Json.JsonSerializer.Serialize(new Lotus.Infrastructure.Tools.DnsBackup(Cable, ["10.0.0.1"]))); // written by an older version
        var all = Lotus.Infrastructure.Tools.DnsBackup.WithOriginal(Lotus.Infrastructure.Tools.DnsBackup.Read(f), Wifi, null);
        all = Lotus.Infrastructure.Tools.DnsBackup.WithOriginal(all, Cable, ["1.1.1.1"]); // Lotus's own value never replaces the original
        Lotus.Infrastructure.Tools.DnsBackup.Write(f, all);
        var set = new Dictionary<string, string[]?>();
#pragma warning disable CA1416 // only the file logic runs here
        Assert.Equal(0, Lotus.Infrastructure.Tools.DnsElevatedHelper.RestoreAll(f, (id, s) => { if (id == Wifi) return false; set[id] = s; return true; }));
        Assert.Equal("10.0.0.1", Assert.Single(set[Cable]!));
        Assert.Equal(Wifi, Assert.Single(Lotus.Infrastructure.Tools.DnsBackup.Read(f)).AdapterId); // not connected: kept for later
        Assert.Equal(0, Lotus.Infrastructure.Tools.DnsElevatedHelper.RestoreAll(f, (_, _) => true)); Assert.False(File.Exists(f));
    }

    [Fact] public async Task Uninstall_OneFailedStepNeverStopsTheOthers()
    {
        var ran = new List<string>();
        var failed = await Lotus.Infrastructure.Setup.UninstallCleanup.RunAsync([("a", () => { ran.Add("a"); return Task.CompletedTask; }), ("b", () => throw new IOException()), ("c", () => { ran.Add("c"); return Task.CompletedTask; })]);
        Assert.Equal(["b"], failed); Assert.Equal(["a", "c"], ran);
    }
    [Fact] public void Uninstall_FindsOnlyWhatLotusChanged()
    {
        Assert.False(Lotus.Infrastructure.Setup.UninstallCleanup.HasSystemChanges(dir));
        var b = Directory.CreateDirectory(Path.Combine(dir, "RtssBackups")).FullName;
        foreach (var n in new[] { "Global.original", "Game.exe.original", "HotkeyHandler.cfg.original", "Game.exe.nvvsync.json" }) File.WriteAllText(Path.Combine(b, n), "");
        Assert.Equal(["Game.exe", "Global"], Lotus.Infrastructure.Setup.UninstallCleanup.RtssProfileBackups(dir).Order());
        Assert.Equal(["Game.exe"], Lotus.Infrastructure.Setup.UninstallCleanup.VsyncBackups(dir));
        Assert.True(Lotus.Infrastructure.Setup.UninstallCleanup.HasSystemChanges(dir));
    }
#pragma warning restore CA1416

    [Fact] public void Uninstaller_FoldersWithSavesAreNeverTicked()
    {
        Assert.False(new Lotus.Core.Tools.LeftoverRow(new(@"C:\Users\x\AppData\Roaming\Game", 1, true, false, Personal: true), "1 MB").Selected);
        Assert.True(new Lotus.Core.Tools.LeftoverRow(new(@"C:\Games\Game", 1, true, false), "1 MB").Selected);
        if (!OperatingSystem.IsWindows()) return;
        var game = Directory.CreateDirectory(Path.Combine(dir, "OldGame", "SaveGames")).Parent!.FullName;
        var app = new Lotus.Core.Tools.InstalledApp("k", "OldGame", null, null, null, null, game, "x.exe", true);
        Assert.True(Assert.Single(new Lotus.Infrastructure.Tools.WindowsUninstaller().FindLeftovers(app, []), l => l.Path == game).Personal);
        foreach (var broad in new[] { Environment.SpecialFolder.UserProfile, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.DesktopDirectory })
            Assert.True(Lotus.Infrastructure.Tools.WindowsUninstaller.IsBroad(Environment.GetFolderPath(broad)));
        Assert.False(Lotus.Infrastructure.Tools.WindowsUninstaller.IsBroad(game));
    }

    [Fact] public void Backup_FileInUseIsReported()
    {
        if (!OperatingSystem.IsWindows()) return; // other systems do not lock open files
        File.WriteAllText(Path.Combine(dir, "player.json"), "{}"); File.WriteAllText(Path.Combine(dir, "diary.json"), "{}");
        using var locked = new FileStream(Path.Combine(dir, "diary.json"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var vm = new Lotus.Core.Backup.BackupViewModel(new Lotus.Infrastructure.Backup.LotusBackupArchive(dir), null!, new TextCatalog(), _ => { });
        var m = vm.Save(new MemoryStream())!;
        Assert.Equal(["diary.json"], m.Skipped); Assert.Contains("player.json", m.Files);
    }
}
