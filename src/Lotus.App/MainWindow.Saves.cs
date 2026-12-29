using Lotus.Core.Games;
using Lotus.Core.Saves;

namespace Lotus.App;

// "Proteção de progresso": an automatic copy after each session of a protected game (off the UI thread, only when the
// game is really closed), a short notice only when it fails, and a check at start for restores that did not finish.
public sealed partial class MainWindow
{
    private SaveProtection saves = null!;
    public SaveProtection Saves => saves;
    private SaveLibraryViewModel? saveLibrary;
    public SaveLibraryViewModel? SaveLibrary => saveLibrary;

    // Save folders of thousands of games (Ludusavi manifest): the local index right away, a weekly check for a new one
    // a minute after start. Never blocks anything: without it, saves are found as before.
    private void LoadSaveManifest(SaveDiscovery discovery)
    {
        var store = new Lotus.Infrastructure.Games.SaveManifestStore();
        _ = Task.Run(async () =>
        {
            try { if (store.Load() is { } cached) discovery.Manifest = cached; }
            catch (Exception ex) { Serilog.Log.Warning(ex, "Save manifest"); }
            await Task.Delay(TimeSpan.FromMinutes(1));
            try
            {
                if (await store.RefreshAsync() is { } fresh)
                {
                    discovery.Manifest = fresh;
                    Serilog.Log.Information("Save manifest updated: {Games} games", fresh.Games.Count);
                }
            }
            catch (Exception ex) { Serilog.Log.Warning(ex, "Save manifest refresh"); }
        });
    }

    // Unsure counts as running: a restore is never done over an open game.
    public bool IsGameRunning(GameEntry game) =>
        games.GameProcess(game) is not null || string.Equals(games.RunningGame()?.Key, game.Key, StringComparison.OrdinalIgnoreCase);

    private void SetUpSaves()
    {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lotus", "SaveBackups");
        // Development only: another folder for copies and settings, so the restore window can be tried without real saves.
        string? settingsFile = null;
        if (Environment.GetCommandLineArgs().Contains("--dev-instance") && Environment.GetEnvironmentVariable("LOTUS_DEV_SAVES") is { Length: > 0 } dev) { root = Path.Combine(dev, "SaveBackups"); settingsFile = Path.Combine(dev, "save-protection.json"); }
        var discovery = new SaveDiscovery(new Lotus.Infrastructure.Games.WindowsKnownFolders());
        saves = new SaveProtection(new Lotus.Infrastructure.Games.JsonSaveSettingsStore(settingsFile), new SaveVault(root),
            discovery, ex => Serilog.Log.Warning(ex, "Save protection"));
        LoadSaveManifest(discovery);
        games.RememberedKeys = () => [.. saves.Keys, .. diary.Entries.Select(e => e.Key)];
        saveLibrary = new SaveLibraryViewModel(saves, games.InstalledGames, text, IsGameRunning) { CoverLookup = id => catalog.PortraitAsync(id, CancellationToken.None) };
        if (games.Preparation is { } preparation) preparation.SaveWarning = game => saves.Warning(game, text);
        sessionHub.Stopped += (_, e) => _ = AutoBackupAsync(e.Game);
        var timer = DispatcherQueue.CreateTimer(); timer.Interval = TimeSpan.FromSeconds(20); timer.IsRepeating = false;
        timer.Tick += async (_, _) =>
        {
            try
            {
                var keys = await Task.Run(() => saves.InterruptedGames().ToList());
                foreach (var key in keys)
                {
                    var name = saves.Get(key).GameName is { Length: > 0 } n ? n : key;
                    Serilog.Log.Warning("Save restore left unfinished for {Game}", name);
                    Notice.Show(new(text["SpTitle"], text["SpInterruptedTitle"], text.Format("SpInterruptedBody", name), "", null,
                        [new(text["GsClose"], () => Notice.Hide())], Seconds: 15));
                }
            }
            catch (Exception ex) { Serilog.Log.Warning(ex, "Save restore check"); }
            // Xbox games with saves are protected on their own (a copy in Lotus's folder), so they can go to Steam later.
            try
            {
                var installed = games.InstalledGames();
                var protectedNow = await Task.Run(() => saves.AutoProtectXboxAsync(installed, IsGameRunning));
                if (protectedNow > 0) Serilog.Log.Information("Xbox saves protected on their own: {Games} games", protectedNow);
            }
            catch (Exception ex) { Serilog.Log.Warning(ex, "Xbox saves auto protection"); }
        };
        timer.Start();
    }

    private async Task AutoBackupAsync(GameEntry game)
    {
        try
        {
            var started = DateTimeOffset.Now;
            var result = await Task.Run(() => saves.AfterSessionAsync(game, () => IsGameRunning(game), TimeSpan.FromSeconds(20)));
            if (result is null) return;
            Serilog.Log.Information("Save backup {Game}: {Status} {Failure} in {Ms} ms", game.Name, result.Status, result.Failure, (int)(DateTimeOffset.Now - started).TotalMilliseconds - 20000);
            if (result is { Status: SnapshotStatus.Created, Manifest: { } now } && await Task.Run(() => saves.Shrunk(game.Key, now)) is { } before)
            {
                Serilog.Log.Warning("Saves of {Game} shrank: {Now} bytes, {Before} before", game.Name, now.TotalBytes, before.TotalBytes);
                var when = before.Created.ToLocalTime().ToString("g", System.Globalization.CultureInfo.GetCultureInfo(text.Language));
                DispatcherQueue.TryEnqueueSafe(() => Notice.Show(new(text["SpTitle"], text.Format("SpShrankTitle", game.Name), text.Format("SpShrankBody", when), "", null,
                    [new(text["SpShrankOpen"], () => { Notice.Hide(); if (saveLibrary is { } l) l.PendingOpen = game.Key; ViewModel.NavigateCommand.Execute("saves"); }), new(text["GsClose"], () => Notice.Hide())], Seconds: 20)));
                return;
            }
            if (result.Status != SnapshotStatus.Failed) return;
            var why = new GameSavesViewModel(saves, game, text, IsGameRunning).FailureText(result.Failure);
            DispatcherQueue.TryEnqueueSafe(() => Notice.Show(new(text["SpTitle"], text.Format("SpAutoFailTitle", game.Name), why, "", null,
                [new(text["GsClose"], () => Notice.Hide())], Seconds: 10)));
        }
        catch (Exception ex) { Serilog.Log.Warning(ex, "Save backup after session"); }
    }
}
