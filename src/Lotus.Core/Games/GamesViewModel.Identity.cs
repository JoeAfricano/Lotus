namespace Lotus.Core.Games;

// A manual game keeps its key for life. The key is where it was first added; when the same game shows up elsewhere
// (moved, reinstalled, PC formatted), it takes the old key back, and with it the diary, preferences and save backups.
public sealed partial class GamesViewModel
{
    // Manual games other parts of Lotus still remember (diary, save backups), even if they left the list.
    public Func<IEnumerable<string>>? RememberedKeys { get; set; }
    private const string ManualPrefix = GameStores.Manual + ":";

    // The entry for an .exe: the same game as before when there is one (Known), or a new game.
    private (GameEntry Entry, bool Moved) Identify(string full, IReadOnlyList<GameEntry> current, IReadOnlyList<string> remembered)
    {
        var print = GameFingerprint.Read(full);
        GameEntry At(GameEntry g) => g with { InstallDir = Path.GetDirectoryName(full), ExePath = full, Fingerprint = print ?? g.Fingerprint };
        if (current.FirstOrDefault(g => string.Equals(g.ExePath, full, StringComparison.OrdinalIgnoreCase)) is { } same) return (At(same), false);

        var id = full.ToLowerInvariant();
        if (print is not null)
        {
            // Only games whose .exe is gone: while the old one is still there, this is a second copy with its own life.
            var gone = current.Where(g => g.ExePath is { } old && !File.Exists(old)
                && (g.Fingerprint is { } f ? f.Matches(print) : print.MatchesPath(old))).Take(2).ToList();
            if (gone.Count == 1) return (At(gone[0]), true); // two candidates: never guess
            if (gone.Count == 0)
            {
                var old = remembered.Where(k => k.StartsWith(ManualPrefix, StringComparison.OrdinalIgnoreCase)).Select(k => k[ManualPrefix.Length..])
                    .Where(p => p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !p.Equals(id, StringComparison.OrdinalIgnoreCase)
                        && current.All(g => !g.Id.Equals(p, StringComparison.OrdinalIgnoreCase)) && print.MatchesPath(p) && !File.Exists(p))
                    .Distinct(StringComparer.OrdinalIgnoreCase).Take(2).ToList();
                if (old.Count == 1) return (At(new GameEntry(GameStores.Manual, old[0], "")), true);
            }
        }
        // Another game was first added at this very path and moved away since: its key is taken.
        if (current.Any(g => g.Id.Equals(id, StringComparison.OrdinalIgnoreCase))) id = "custom-" + Guid.NewGuid().ToString("N")[..12];
        return (At(new GameEntry(GameStores.Manual, id, "")), false);
    }
    private Task<(GameEntry Entry, bool Moved)> IdentifyAsync(string full)
    {
        var current = manual.ToList(); List<string> remembered = [];
        try { remembered = RememberedKeys?.Invoke().ToList() ?? []; } catch (Exception ex) { log(ex); }
        return Task.Run(() => Identify(full, current, remembered));
    }

    // Games added before fingerprints existed, or updated since, get theirs while their files are still here.
    private List<GameEntry> KeepFingerprints(List<GameEntry> games)
    {
        var changed = false;
        for (var i = 0; i < games.Count; i++)
        {
            if (games[i] is not { ExePath: { } exe } g) continue;
            try { var file = new FileInfo(exe); if (!file.Exists || g.Fingerprint?.Size == file.Length) continue; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { continue; }
            if (GameFingerprint.Read(exe) is not { } print) continue;
            games[i] = g with { Fingerprint = print }; changed = true;
        }
        if (changed) try { manualStore.Save(games); } catch (Exception ex) { log(ex); }
        return games;
    }
}
