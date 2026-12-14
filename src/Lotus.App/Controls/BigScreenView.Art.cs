using Lotus.Core.Catalog;
using Lotus.Core.Games;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Lotus.Infrastructure.Games;

namespace Lotus.App.Controls;

// Where the big screen's pictures come from. Steam keeps newer games' art under hashed paths the guessed URLs miss, so
// the exact paths come from the store API (cached on disk by the catalog). Every picture has a chain of candidates:
// the first that loads wins, and a game without art keeps its drawn card.
public sealed partial class BigScreenView
{
    private sealed record ArtSet(IReadOnlyList<string> Hero, IReadOnlyList<string> Wide);
    private readonly Dictionary<string, ArtSet> artSets = new(StringComparer.OrdinalIgnoreCase);

    private static string? SteamIdOf(GameEntry game) => game.Store == GameStores.Steam && game.Id.All(char.IsAsciiDigit) ? game.Id : null;

    // Hero (sharp 2x first) for the background and wide art (Steam's own header kept on this PC first, then the store's
    // 616x353 capsule) for the Home tiles.
    private async Task<ArtSet> ArtOf(string key, string? steamId, string? cover)
    {
        if (artSets.TryGetValue(key, out var known)) return known;
        var hero = new List<string>(); var wide = new List<string>();
        try
        {
            if (steamId is { Length: > 0 })
            {
                var assets = await H.Assets(steamId);
                var local = await Task.Run(() => (Hero: StoreArt.LocalSteamArt(steamId, "library_hero"), Header: StoreArt.LocalSteamArt(steamId, "header")));
                Add(hero, assets?.Hero, local.Hero, assets?.HeroSmall, CatalogText.Hero(steamId));
                Add(wide, local.Header, assets?.Wide, CatalogText.Header(steamId));
            }
            else
            {
                var banners = await StoreArt.BannerAsync(key, null);
                Add(hero, [.. banners]);
                Add(wide, [.. banners]);
            }
        }
        catch (Exception ex) { Serilog.Log.Debug(ex, "Big screen art"); }
        Add(hero, cover);
        Add(wide, cover);
        return artSets[key] = new ArtSet(hero, wide);
    }

    private static void Add(List<string> list, params string?[] items)
    {
        foreach (var i in items)
            if (i is { Length: > 0 } && !list.Contains(i, StringComparer.OrdinalIgnoreCase)) list.Add(i);
    }

    private Task<ArtSet> ArtOf(GameEntry game) => ArtOf(game.Key, SteamIdOf(game), game.CoverPath);

    // The background follows what is in focus; a newer request wins over one still resolving.
    private int artToken;
    private async void ShowHero(string key, string? steamId, string? cover)
    {
        var token = ++artToken;
        var set = await ArtOf(key, steamId, cover);
        if (token != artToken || !IsOpen) return;
        Stage.FadeMs = 520;
        Stage.Show(set.Hero.FirstOrDefault(), Moving, [.. set.Hero.Skip(1)]);
    }
    private void ShowArt(GameEntry game)
    {
        if (page is Page.Home or Page.Game && slideKey is { } k && Same(k, game.Key)) return; // the same game: its slideshow goes on
        ShowHero(game.Key, SteamIdOf(game), game.CoverPath);
        if (page is Page.Home or Page.Game) StartSlides(game.Key, SteamIdOf(game));
        else StopSlides();
    }
    private void ShowCatalogArt(string appId, string? wide) => ShowHero("steam:" + appId, appId, wide);

    // An image that walks its candidates when one fails to load; collapsed when none loads.
    private static void Chain(Image image, IReadOnlyList<string> candidates, int width)
    {
        var i = 0;
        void Next()
        {
            while (i < candidates.Count)
                if (Source(candidates[i++], width) is { } s) { image.Source = s; image.Visibility = Visibility.Visible; return; }
            image.Visibility = Visibility.Collapsed;
        }
        image.ImageFailed += (_, _) => Next();
        Next();
    }

    private async Task SetWideAsync(Image image, GameEntry game) => Chain(image, (await ArtOf(game)).Wide, Px(368));

    // The exact portrait from the store, when it differs from the path already tried and (if asked) only while that one
    // has not loaded.
    private async void ExactCover(Image image, string appId, string? tried, int width, Func<bool>? stillWanted = null)
    {
        SteamAssets? assets = null;
        try { assets = await H.Assets(appId); } catch (Exception ex) { Serilog.Log.Debug(ex, "Big screen cover"); }
        if (assets?.Portrait is { } exact && !string.Equals(exact, tried, StringComparison.OrdinalIgnoreCase) && (stillWanted?.Invoke() ?? true) && Source(exact, width) is { } s)
        {
            image.Source = s;
            image.Visibility = Visibility.Visible;
        }
    }
}
