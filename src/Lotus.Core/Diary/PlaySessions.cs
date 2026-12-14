using Lotus.Core.Catalog;
using Lotus.Core.Games;

namespace Lotus.Core.Diary;

// How a session ended: the game closed (normal), another game took its place, Lotus stopped seeing it for a while
// (sleep, hang), Lotus itself closed or the game crashed (only its crash reporter left). Only a normal close counts as "the player just stopped playing".
public enum SessionEnd { Closed, Switched, Gap, LotusClosing, Crashed }
public sealed record FinishedSession(GameEntry Game, DateTimeOffset Start, int Minutes, SessionEnd End = SessionEnd.Closed)
{
    public bool EndedNormally => End == SessionEnd.Closed;
}

// Turns "which library game is open now" (checked every few seconds) into play sessions. A session ends when the game
// closes, another game takes its place, or Lotus stops seeing it for a while (sleep, Lotus closed); the end is the last
// time it was seen, so a sleeping PC never counts as play time. Very short sessions (crash, quick launch) are ignored.
public sealed class PlaySessionTracker
{
    public static readonly TimeSpan Gap = TimeSpan.FromMinutes(3);
    public const int MinMinutes = 2;
    private GameEntry? game;
    private DateTimeOffset start, seen;
    // Pausa rápida: time the game spent frozen is not play time.
    private TimeSpan pausedTotal;
    private DateTimeOffset? pausedAt;
    public GameEntry? Current => game;
    public bool IsPaused => pausedAt is not null;

    public void Pause(DateTimeOffset now) { if (game is not null && pausedAt is null) pausedAt = now; }
    public void Resume(DateTimeOffset now)
    {
        if (pausedAt is not { } at) return;
        if (now > at) pausedTotal += now - at;
        pausedAt = null;
        if (game is not null && now > seen) seen = now; // it is there right now: a late next check is not a gap
    }
    public DateTimeOffset? StartedAt => game is null ? null : start;

    public FinishedSession? Update(GameEntry? running, DateTimeOffset now)
    {
        FinishedSession? done = null;
        if (game is not null)
        {
            if (pausedAt is not null && running is not null && string.Equals(running.Key, game.Key, StringComparison.OrdinalIgnoreCase)) { seen = now; return null; } // frozen, still there
            if (now - seen > Gap) done = Finish(SessionEnd.Gap);
            else if (running is null) done = Finish(SessionEnd.Closed);
            else if (!string.Equals(running.Key, game.Key, StringComparison.OrdinalIgnoreCase)) done = Finish(SessionEnd.Switched);
        }
        if (running is not null) { if (game is null) { game = running; start = now; pausedTotal = TimeSpan.Zero; pausedAt = null; } seen = now; }
        return done;
    }

    // Lotus is closing: the session so far still counts.
    public FinishedSession? Flush() => game is null ? null : Finish(SessionEnd.LotusClosing);

    private FinishedSession? Finish(SessionEnd end)
    {
        var g = game!; game = null;
        var paused = pausedTotal + (pausedAt is { } at && seen > at ? seen - at : TimeSpan.Zero);
        pausedTotal = TimeSpan.Zero; pausedAt = null;
        var minutes = (int)Math.Round(Math.Max(0, (seen - start - paused).TotalMinutes));
        return minutes >= MinMinutes ? new(g, start, minutes, end) : null;
    }
}

public static class DiaryGames
{
    // The diary key for an installed game: Steam games use their app id (same entry as the Game list), others the
    // launcher key ("Epic Games:<name>", "GOG:<id>"...).
    public static string KeyFor(GameEntry g) => g.Store == GameStores.Steam ? DiaryEntry.SteamKey(g.Id) : g.Key;
    // Same rule from a library key ("Steam:<appid>", "Epic Games:<name>"...), for data kept by library key (player panel).
    public static string KeyFor(string libraryKey) =>
        libraryKey.StartsWith(GameStores.Steam + ":", StringComparison.OrdinalIgnoreCase) ? DiaryEntry.SteamKey(libraryKey[(GameStores.Steam.Length + 1)..]) : libraryKey;

    public static DiaryEntry FromGame(GameEntry g)
    {
        var steam = g.Store == GameStores.Steam ? g.Id : null;
        return new()
        {
            Key = KeyFor(g), Name = g.Name, AppId = steam,
            Cover = steam is not null ? CatalogText.Portrait(steam) : g.CoverPath,
            Wide = steam is not null ? CatalogText.Header(steam) : null,
        };
    }
}
