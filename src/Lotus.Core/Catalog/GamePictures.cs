using System.Text.RegularExpressions;
using Lotus.Core.Diary;
using Lotus.Core.Games;

namespace Lotus.Core.Catalog;

// The big pictures behind a game on Home: its wide key art first, then the store screenshots the Game list shows
// (1920 px). A game that is not from Steam is looked up by name and used only when it really is the same game.
public static partial class GamePictures
{
    // "banners": wide art the store or the PC already has for this game (sharpest first).
    public static async Task<IReadOnlyList<string>> FindAsync(IGameCatalog catalog, GameEntry game, IReadOnlyList<string> banners, CancellationToken token = default)
    {
        var steamId = game.Store == GameStores.Steam && game.Id.Length > 0 && game.Id.All(char.IsAsciiDigit) ? game.Id : null;
        var own = steamId is null ? null : await catalog.SteamDetailsAsync(steamId, token).ConfigureAwait(false);
        var shots = own?.Screenshots ?? [];
        var hero = steamId is null ? null : (await catalog.AssetsAsync(steamId, token).ConfigureAwait(false))?.Hero;
        // Not on Steam, or its store page is gone: the same game by name, also without "Legacy Edition" and the like.
        if (shots.Count == 0)
            foreach (var name in new[] { game.Name, ShortName(game.Name) }.Distinct())
            {
                var found = await catalog.DetailsAsync(steamId is null ? game.Store : "", steamId is null ? game.Id : "", name, token).ConfigureAwait(false);
                if (found is null || found.Screenshots.Count == 0 || !SameGame(found.Name, game.Name)) continue;
                shots = found.Screenshots;
                if (hero is null && banners.Count == 0 && found.SteamAppId is { } id) hero = (await catalog.AssetsAsync(id, token).ConfigureAwait(false))?.Hero;
                break;
            }
        return [.. new[] { hero ?? banners.FirstOrDefault() }.OfType<string>().Concat(shots).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    public static bool SameGame(string a, string b) => DiaryArt.Normalize(ShortName(a)) is { Length: > 0 } x && x == DiaryArt.Normalize(ShortName(b));

    // "War in the North™ - Legacy Edition" = "War in the North". A remaster or a remake is another game: it keeps its name.
    public static string ShortName(string name)
    {
        var plain = name.Replace("™", "").Replace("®", "").Replace("©", "").Trim();
        var cut = Edition().Replace(plain, "").Trim();
        return cut.Length > 1 ? cut : plain;
    }

    [GeneratedRegex(@"[\s\-–—:(]+(?:(?:(?:game of the year|goty|legacy|definitive|complete|digital|deluxe|gold|ultimate|enhanced|standard|premium|special|anniversary|collector'?s)\s+)+edition|goty)\)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Edition();
}
