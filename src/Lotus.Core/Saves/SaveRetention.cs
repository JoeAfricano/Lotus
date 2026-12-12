namespace Lotus.Core.Saves;

// Which older copies stay besides the newest ones. Counting alone is not safe: when a game loses its save and the
// player keeps playing, every new copy is of the empty game and the good one would be rotated away.
//   - the last copy of each of the two previous weeks with copies (covers saves that always have the same size)
//   - the last copy that is much fuller than everything kept, when the saves shrank
public static class SaveRetention
{
    public const int Weeks = 2;

    // Less than half of the data or of the files. File names are not compared: many games rename their autosaves.
    public static bool LooksRestarted(SnapshotManifest now, SnapshotManifest before) =>
        now.TotalBytes * 2 < before.TotalBytes || now.Files.Count * 2 < before.Files.Count;

    // Newest first in both lists; the result is taken from `older`.
    public static IReadOnlyList<SnapshotManifest> Extras(IReadOnlyList<SnapshotManifest> kept, IReadOnlyList<SnapshotManifest> older)
    {
        var recent = kept.Select(Week).ToHashSet();
        var extras = older.Where(m => !recent.Contains(Week(m))).GroupBy(Week).OrderByDescending(g => g.Key).Take(Weeks).Select(g => g.MaxBy(m => m.Created)!).ToList();
        if (older.Where(m => kept.Concat(extras).All(k => LooksRestarted(k, m))).MaxBy(m => m.Created) is { } fuller) extras.Add(fuller);
        return extras;
    }

    private static int Week(SnapshotManifest m) => (DateOnly.FromDateTime(m.Created.LocalDateTime).DayNumber) / 7; // day 0 is a Monday
}
