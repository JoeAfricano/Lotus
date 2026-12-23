using Lotus.Core.Catalog;
using Lotus.Core.Games;
using Xunit;

namespace Lotus.Tests;

public sealed class GamePicturesTests
{
    private sealed class Fake : IGameCatalog
    {
        public Dictionary<string, GameInfo> ByName = []; public Dictionary<string, GameInfo> BySteam = []; public string? Hero;
        public Task<GameInfo?> DetailsAsync(string store, string id, string name, CancellationToken token) => Task.FromResult(ByName.GetValueOrDefault(name));
        public Task<GameInfo?> SteamDetailsAsync(string appId, CancellationToken token) => Task.FromResult(BySteam.GetValueOrDefault(appId));
        public Task<SteamAssets?> AssetsAsync(string appId, CancellationToken token) => Task.FromResult<SteamAssets?>(Hero is null ? null : new(null, null, Hero, null));
        public Task<CatalogChart?> ChartAsync(string id, TimeSpan maxAge, CancellationToken token) => Task.FromResult<CatalogChart?>(null);
        public Task<IReadOnlyList<CatalogItem>> SearchAsync(string query, CancellationToken token) => Task.FromResult<IReadOnlyList<CatalogItem>>([]);
        public Task<IReadOnlyList<CatalogItem>> DiscoverAsync(string? genre, string? difficulty, bool freeOnly, CancellationToken token) => Task.FromResult<IReadOnlyList<CatalogItem>>([]);
        public Task<string?> ArtAsync(string appId, CancellationToken token) => Task.FromResult<string?>(null);
    }
    private static GameInfo Info(string name, string id, params string[] shots) => new(name, id, "", [], null, null, null, null, null, null, null, [], Difficulty.Unknown, null, null, shots, null, false, "Steam");

    [Theory]
    [InlineData("The Lord of the Rings: War in the North™ - Legacy Edition", "The Lord of the Rings: War in the North", true)]
    [InlineData("The Witcher 3: Wild Hunt - Game of the Year Edition", "The Witcher® 3: Wild Hunt", true)]
    [InlineData("Batman Arkham City GOTY", "Batman: Arkham City", true)]
    [InlineData("Horizon Zero Dawn™ Remastered", "Horizon Zero Dawn", false)]
    [InlineData("Hollow Knight", "Hollow Knight: Silksong", false)]
    public void SameGameIgnoresOnlyTheEdition(string a, string b, bool same) => Assert.Equal(same, GamePictures.SameGame(a, b));

    [Fact] public async Task SteamGameShowsKeyArtThenScreenshots()
    {
        var fake = new Fake { Hero = "hero2x", BySteam = { ["10"] = Info("Doom", "10", "s1", "s2") } };
        Assert.Equal(["hero2x", "s1", "s2"], await GamePictures.FindAsync(fake, new GameEntry(GameStores.Steam, "10", "Doom"), ["local"]));
    }

    [Fact] public async Task OtherGamesUseTheSameGameFoundByNameAndNeverAnotherOne()
    {
        var fake = new Fake { ByName = { ["War in the North"] = Info("War in the North", "20", "s1"), ["Hollow"] = Info("Hollow Knight", "30", "x") } };
        Assert.Equal(["s1"], await GamePictures.FindAsync(fake, new GameEntry(GameStores.Manual, "a", "War in the North - Legacy Edition"), []));
        Assert.Empty(await GamePictures.FindAsync(fake, new GameEntry(GameStores.Manual, "b", "Hollow"), []));
    }
}
