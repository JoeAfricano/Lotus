using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text.Json;
using Lotus.Core.Games;
using Lotus.Infrastructure.Games;
using Lotus.Infrastructure.Integrations;
using Lotus.Infrastructure.Tools;

namespace Lotus.Infrastructure.Setup;

// What has to happen before the program folder goes away, so nothing stays half changed without Lotus around to undo it:
// a kept game runs again, an unfinished Perfil Jogo is put back, the PC monitor is no longer dimmed, Sunshine stops
// calling an exe that will not exist (it refuses to stream when a start command fails) and "start with Windows" leaves.
// The DNS, RivaTuner and NVIDIA settings the player applied go back only if they say so (needs administrator once).
[SupportedOSPlatform("windows")]
public static class UninstallCleanup
{
    public const string Argument = "--uninstall-cleanup", SilentArgument = "--silent", ElevatedArgument = "--lotus-undo-all";

    // Each step stands alone: one that fails never stops the next. Returns the names of the ones that failed.
    public static async Task<IReadOnlyList<string>> RunAsync(IEnumerable<(string Name, Func<Task> Work)> steps)
    {
        var failed = new List<string>();
        foreach (var (name, work) in steps)
            try { await work(); }
            catch (Exception ex) when (ex is not OutOfMemoryException) { failed.Add(name); }
        return failed;
    }

    public static IReadOnlyList<(string Name, Func<Task> Work)> Steps(string data, Backup.ITokenVault sunshineVault) =>
    [
        ("game", () => { new QuickResume(new WindowsGameFreezer(), new JsonQuickResumeStore()).Continue(focus: false); return Task.CompletedTask; }),
        ("boost", () => { new GameBoost([new PowerBoostStep(new Optimization.WindowsPowerSchemes()), new NotificationsBoostStep(), new RecordingBoostStep()], new FileBoostJournal(Path.Combine(data, "game-boost.json"))).Recover(); return Task.CompletedTask; }),
        ("monitor", () => { new TvStream.TvDimmer(new Display.WindowsDisplayCalibration()).Restore(); return Task.CompletedTask; }),
        ("startup", () => { WindowsStartup.Set(false, ""); return Task.CompletedTask; }),
        ("sunshine", async () =>
        {
            if (!File.Exists(Path.Combine(data, "TvStream", "sunshine-config.original.json")) || !File.Exists(TvStream.SunshineHost.Exe)) return;
            using var host = new TvStream.SunshineHost(sunshineVault, Serilog.Core.Logger.None);
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            if (!await host.UndoAsync(limit.Token)) throw new InvalidOperationException("Sunshine did not answer");
        }),
    ];

    // Settings of other programs that Lotus changed with administrator and still has the original of.
    public static bool HasSystemChanges(string data) => File.Exists(Path.Combine(data, "DnsBackup.json")) || RtssProfileBackups(data).Count > 0 || VsyncBackups(data).Count > 0
        || File.Exists(Path.Combine(data, "RtssBackups", "OverlayEditor.cfg.original"));

    public static bool UndoSystemChanges(string data)
    {
        var info = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" };
        foreach (var a in new[] { ElevatedArgument, "--lotus-data", data }) info.ArgumentList.Add(a);
        try { using var p = Process.Start(info); if (p is null) return false; p.WaitForExit(); return p.ExitCode == 0; }
        catch (System.ComponentModel.Win32Exception) { return false; } // UAC declined
    }

    // RivaTuner profiles only ("Global" or a game's exe); its other backed up files have their own restore.
    public static IReadOnlyList<string> RtssProfileBackups(string data) => Names(Path.Combine(data, "RtssBackups"), ".original")
        .Where(n => n.Equals("Global", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)).ToList();
    public static IReadOnlyList<string> VsyncBackups(string data) => Names(Path.Combine(data, "RtssBackups"), ".nvvsync.json");
    private static List<string> Names(string dir, string suffix) =>
        Directory.Exists(dir) ? [.. Directory.EnumerateFiles(dir, "*" + suffix).Select(f => Path.GetFileName(f)[..^suffix.Length])] : [];

    // Elevated side: everything in one approved step. 0 when all of it went back.
    public static int? TryRunElevated(string[] args)
    {
        if (!args.Contains(ElevatedArgument)) return null;
        var data = RtssElevatedHelper.DataRoot(args);
        var backups = Path.Combine(data, "RtssBackups");
        var ok = true;
        void Do(Func<bool> work)
        {
            try { ok &= work(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or JsonException or InvalidDataException or COMException or System.Management.ManagementException) { ok = false; }
        }
        if (File.Exists(Path.Combine(data, "DnsBackup.json"))) Do(() => DnsElevatedHelper.TryRun(["--dns-restore", "--lotus-data", data]) == 0);
        if (File.Exists(Path.Combine(backups, "OverlayEditor.cfg.original"))) Do(() => RtssElevatedHelper.TryRun(["--rtss-layout-restore", "--lotus-data", data]) == 0);
        foreach (var profile in RtssProfileBackups(data)) Do(() => RtssProfiles.Restore(profile, RtssProfiles.DefaultProfilesDir, backups));
        foreach (var exe in VsyncBackups(data)) Do(() => NvidiaDriverVsync.Restore(exe, backups));
        Do(() => { RtssReload.TryUpdate(); return true; });
        return ok ? 0 : 2;
    }
}
