using System.Text;
using Lotus.Core.Games;
using Lotus.Core.Saves;
using Xunit;

namespace Lotus.Tests;

// Xbox app saves and Steam ↔ Xbox restores, only with temporary folders laid out like the real ones — never real saves.
public sealed class XboxSaveTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "lotus-xbox-" + Guid.NewGuid().ToString("N"));
    private string Local => Path.Combine(dir, "Local");
    private const string Identity = "WarnerBros.Interactive.PHX";
    private string Wgs => Path.Combine(Local, "Packages", Identity + "_ktmk1xygcecda", "SystemAppData", "wgs");
    private string SteamSaves => Path.Combine(Local, "Hogwarts Legacy", "Saved", "SaveGames");
    private const string SteamUser = "76561198000000001";
    private static readonly GameEntry XboxGame = new(GameStores.Xbox, Identity, "Hogwarts Legacy");
    private static readonly GameEntry SteamGame = new(GameStores.Steam, "990080", "Hogwarts Legacy");

    public XboxSaveTests() => Directory.CreateDirectory(Local);
    public void Dispose() { try { Directory.Delete(dir, true); } catch (IOException) { } }

    private sealed class Folders(string local, string steam) : IKnownFolders
    {
        public string? Get(string token) => token == "LOCALAPPDATA" ? local : null;
        public string? SteamPath() => steam;
    }
    private sealed class SettingsMemory : ISaveSettingsStore { public SaveProtectionData Data = new(); public SaveProtectionData Load() => Data; public void Save(SaveProtectionData d) => Data = d; }
    private SaveProtection Protection() => new(new SettingsMemory(), new SaveVault(Path.Combine(dir, "Vault")) { MaxAttempts = 1, RetryDelay = TimeSpan.Zero },
        new SaveDiscovery(new Folders(Local, Path.Combine(dir, "Steam"))), ex => throw ex);

    // A connected-storage folder like the game's: one container per save, one "Data" file each; null = a deleted save.
    private string MakeWgs(string user, params (string Name, string? Data)[] saves)
    {
        var folder = Path.Combine(Wgs, user);
        Directory.CreateDirectory(folder);
        var entries = new List<WgsEntry>();
        foreach (var (name, data) in saves)
        {
            var id = Guid.NewGuid();
            var path = Path.Combine(folder, id.ToString("N").ToUpperInvariant());
            Directory.CreateDirectory(path);
            var files = new List<WgsFile>();
            if (data is not null)
            {
                var f = new WgsFile("Data", Guid.NewGuid());
                File.WriteAllText(Path.Combine(path, f.FileName), data);
                files.Add(f);
            }
            File.WriteAllBytes(Path.Combine(path, "container.1"), WgsContainer.Write(files));
            entries.Add(new(name, name, "\"0x8DE3045593E5F55\"", 1, 1, id, 133000000000000000, 1, (ulong)(data?.Length ?? 0)));
        }
        File.WriteAllBytes(Path.Combine(folder, "containers.index"),
            new WgsIndex(14, 0, Identity + "_ktmk1xygcecda!AppPhoenixShipping", 133000000000000000, 3, "4e5d17bb-25e7-4e16-86b2-1642d4ca7322", 0x10000000, entries).Write());
        return folder;
    }
    private static Dictionary<string, string> Saves(string userFolder) =>
        XboxSaveWriter.ReadSlots(userFolder).ToDictionary(s => s.Name, s => File.ReadAllText(s.Files.Single().Path));

    [Fact] public void IndexAndContainerFilesRoundTrip()
    {
        var folder = MakeWgs("0009000000000001_000000000000000000000000ABCD1234", ("HL-00-00", "save zero"), ("HL-00-10", null), ("SaveGameList", "list"));
        var bytes = File.ReadAllBytes(Path.Combine(folder, "containers.index"));
        var index = WgsIndex.Read(bytes);
        Assert.Equal(["HL-00-00", "HL-00-10", "SaveGameList"], index.Entries.Select(e => e.Name));
        Assert.Equal(bytes, index.Write());                                  // nothing lost when written back
        var first = index.Entries[0];
        var files = WgsContainer.Read(File.ReadAllBytes(Path.Combine(folder, first.FolderName, first.ContainerFile)));
        Assert.Equal("Data", Assert.Single(files).Name);
        Assert.Equal(168, WgsContainer.Write(files).Length);                 // the size the game's own files have
        Assert.Throws<InvalidDataException>(() => WgsIndex.Read(bytes[..^3])); // cut short: never half read
        // Deleted saves (no files) are not saves.
        Assert.Equal(new Dictionary<string, string> { ["HL-00-00"] = "save zero", ["SaveGameList"] = "list" }, Saves(folder));
    }

    [Fact] public void FindsTheFolderOfTheAccountThatPlayedLast()
    {
        Assert.Null(XboxSaveFolders.Find(Local, Identity));
        var a = MakeWgs("0009000000000001_000000000000000000000000ABCD1234", ("HL-00-00", "a"));
        var b = MakeWgs("0009000000000002_000000000000000000000000ABCD1234", ("HL-00-00", "b"));
        File.SetLastWriteTimeUtc(Path.Combine(a, "containers.index"), DateTime.UtcNow.AddDays(-2));
        Directory.CreateDirectory(Path.Combine(Wgs, "t"));                   // the Xbox app's own folder: never a player's
        Assert.Equal(b, XboxSaveFolders.Find(Local, Identity));
        var found = new SaveDiscovery(new Folders(Local, "")).Find(XboxGame);
        Assert.Equal(SaveFindStatus.Found, found.Status);
        Assert.Equal(b, found.Candidates.Single().Root); Assert.True(found.Candidates[0].CloudSynced);
        Assert.Null(XboxSaveFolders.Find(Local, "..\\x"));
    }

    [Fact] public void SteamUserFromLoginUsers()
    {
        string[] vdf = ["\"users\"", "{", "\t\"76561198000000001\"", "\t{", "\t\t\"AccountName\"\t\t\"a\"", "\t\t\"MostRecent\"\t\t\"0\"", "\t}",
            "\t\"76561198000000002\"", "\t{", "\t\t\"MostRecent\"\t\t\"1\"", "\t}", "}"];
        Assert.Equal("76561198000000002", CrossSaves.MostRecentUser(vdf));
        Assert.Equal("76561198000000001", CrossSaves.MostRecentUser(vdf[..7].Append("}")));
        Assert.Null(CrossSaves.MostRecentUser([]));
    }

    // Game Pass first, then bought on Steam: the Xbox backup goes into the Steam id in use, whatever account made it.
    [Fact] public async Task XboxBackupRestoresIntoSteam()
    {
        MakeWgs("0009000000000001_000000000000000000000000ABCD1234", ("HL-00-00", "xbox zero"), ("HL-00-01", "xbox one"), ("HL-00-10", null), ("SaveGameList", "xbox list"), ("SavedUserOptions", "xbox options"));
        var protection = Protection();
        Assert.Equal(ProtectionState.Available, protection.State(XboxGame));
        var on = await protection.EnableAsync(XboxGame, protection.Discovery.Find(XboxGame).Candidates[0], auto: true, keep: 5);
        Assert.NotEqual(SnapshotStatus.Failed, on.Status);
        // Steam never opened on this PC: nowhere to put them yet, said plainly.
        var steam = protection.Targets(XboxGame).Single(t => t.Store == GameStores.Steam);
        Assert.False(steam.Available); Assert.Equal("SpTargetNoSteam", steam.Reason);
        // The game made its folder for this Steam account (another account's old folder is left alone).
        var mine = Path.Combine(SteamSaves, SteamUser); Directory.CreateDirectory(mine); File.WriteAllText(Path.Combine(mine, "HL-00-00.sav"), "steam new game");
        var other = Path.Combine(SteamSaves, "76561198000000099"); Directory.CreateDirectory(other); File.WriteAllText(Path.Combine(other, "HL-00-00.sav"), "someone else");
        File.SetLastWriteTimeUtc(Path.Combine(other, "HL-00-00.sav"), DateTime.UtcNow.AddDays(-30));
        steam = protection.Targets(XboxGame).Single(t => t.Store == GameStores.Steam);
        Assert.Equal(SteamUser, steam.UserId); Assert.True(SaveProtection.NeedsConversion(XboxGame, steam));

        var plan = await protection.PlanCrossAsync(XboxGame, on.Manifest!.Id, steam);
        Assert.NotNull(plan);
        Assert.Equal([SteamUser + "/HL-00-00.sav", SteamUser + "/HL-00-01.sav", SteamUser + "/SaveGameList.sav"], plan!.Saves);
        Assert.Equal("steam new game", File.ReadAllText(Path.Combine(mine, "HL-00-00.sav"))); // planning changes nothing
        var result = await protection.RestoreCrossAsync(XboxGame, plan, () => false);
        Assert.True(result.Restored);
        Assert.Equal("xbox zero", File.ReadAllText(Path.Combine(mine, "HL-00-00.sav")));
        Assert.Equal("xbox one", File.ReadAllText(Path.Combine(mine, "HL-00-01.sav")));
        Assert.Equal("xbox list", File.ReadAllText(Path.Combine(mine, "SaveGameList.sav")));
        Assert.Equal("someone else", File.ReadAllText(Path.Combine(other, "HL-00-00.sav")));
        Assert.False(File.Exists(Path.Combine(mine, "SavedUserOptions.sav")));  // the Xbox options stay with the Xbox
        // The Steam version now knows its folder; the copy from before is its own, and the converted copy is gone.
        var steamKey = CrossSaves.SteamKey(CrossSaves.Find(XboxGame)!);
        Assert.Equal(SteamSaves, protection.Get(steamKey).Root);
        var copies = protection.Vault.List(steamKey);
        Assert.Equal(SnapshotManifest.BeforeRestore, Assert.Single(copies).Origin);
        Assert.Contains(copies[0].Files, f => f.Path == SteamUser + "/HL-00-00.sav");
        Assert.Single(protection.Vault.List(XboxGame.Key));                 // the Xbox backup itself is untouched
    }

    // Steam first, then the Xbox app: the saves become the newest generation in the Xbox account, like the game writes them.
    [Fact] public async Task SteamBackupRestoresIntoXboxAsANewGeneration()
    {
        var mine = Path.Combine(SteamSaves, SteamUser); Directory.CreateDirectory(mine);
        File.WriteAllText(Path.Combine(mine, "HL-00-00.sav"), "steam zero"); File.WriteAllText(Path.Combine(mine, "HL-00-02.sav"), "steam two");
        File.WriteAllText(Path.Combine(mine, "SaveGameList.sav"), "steam list"); File.WriteAllText(Path.Combine(mine, "notes.txt"), "not a save"); File.WriteAllText(Path.Combine(mine, "SavedUserOptions.sav"), "steam options");
        var user = MakeWgs("0009000000000001_000000000000000000000000ABCD1234", ("HL-00-00", "xbox zero"), ("HL-00-01", "xbox one"), ("SaveGameList", "xbox list"), ("SavedUserOptions", "xbox options"));
        var protection = Protection();
        var on = await protection.EnableAsync(SteamGame, protection.Discovery.Find(SteamGame).Candidates[0], auto: true, keep: 5);
        var xbox = protection.Targets(SteamGame).Single(t => t.Store == GameStores.Xbox);
        Assert.Equal(user, xbox.Root);
        var steamOwn = protection.Targets(SteamGame).Single(t => t.Store == GameStores.Steam);
        Assert.False(SaveProtection.NeedsConversion(SteamGame, steamOwn)); // its own folder: the usual restore

        var before = File.ReadAllBytes(Path.Combine(user, "containers.index"));
        var plan = await protection.PlanCrossAsync(SteamGame, on.Manifest!.Id, xbox);
        Assert.Equal(["HL-00-00", "HL-00-02", "SaveGameList"], plan!.Saves);
        Assert.Equal(before, File.ReadAllBytes(Path.Combine(user, "containers.index"))); // planning changes nothing
        var result = await protection.RestoreCrossAsync(SteamGame, plan, () => false);
        Assert.True(result.Restored);

        var saves = Saves(user);
        Assert.Equal("steam zero", saves["HL-00-00"]); Assert.Equal("steam two", saves["HL-00-02"]); Assert.Equal("steam list", saves["SaveGameList"]);
        Assert.Equal("xbox one", saves["HL-00-01"]); Assert.Equal("xbox options", saves["SavedUserOptions"]);                         // a save only the Xbox has stays
        var index = WgsIndex.Read(File.ReadAllBytes(Path.Combine(user, "containers.index")));
        var zero = index.Entries.Single(e => e.Name == "HL-00-00");
        Assert.Equal(2, zero.Number); Assert.Equal("\"0x8DE3045593E5F55\"", zero.ETag); Assert.Equal((ulong)"steam zero".Length, zero.Size);
        Assert.True(File.Exists(Path.Combine(user, zero.FolderName, "container.1"))); // the old generation is still there
        Assert.Equal(1, index.Entries.Single(e => e.Name == "HL-00-02").Number);     // a new save gets its own container
        Assert.Equal(5, index.Entries.Count);
        var xboxKey = CrossSaves.XboxKey(CrossSaves.Find(SteamGame)!);
        Assert.Equal(SnapshotManifest.BeforeRestore, Assert.Single(protection.Vault.List(xboxKey)).Origin);
    }

    [Fact] public async Task XboxRestoreStopsWhenTheGameSavedInBetween()
    {
        var user = MakeWgs("0009000000000001_000000000000000000000000ABCD1234", ("HL-00-00", "first"));
        var protection = Protection();
        var on = await protection.EnableAsync(XboxGame, protection.Discovery.Find(XboxGame).Candidates[0], auto: true, keep: 5);
        var xbox = protection.Targets(XboxGame).Single(t => t.Store == GameStores.Xbox);
        Assert.True(SaveProtection.NeedsConversion(XboxGame, xbox));        // Xbox always writes a new generation
        var plan = await protection.PlanCrossAsync(XboxGame, on.Manifest!.Id, xbox);
        MakeWgs("0009000000000001_000000000000000000000000ABCD1234", ("HL-00-00", "played again"));
        var result = await protection.RestoreCrossAsync(XboxGame, plan!, () => false);
        Assert.False(result.Restored); Assert.Equal(SaveFailure.Changing, result.Failure);
        Assert.Equal("played again", Saves(user)["HL-00-00"]);
        Assert.DoesNotContain(protection.Vault.List(XboxGame.Key), m => m.Origin == SaveProtection.Converted);
        // The game open: nothing is written either.
        plan = await protection.PlanCrossAsync(XboxGame, on.Manifest.Id, xbox);
        Assert.Equal(SaveFailure.GameRunning, (await protection.RestoreCrossAsync(XboxGame, plan!, () => true)).Failure);
        Assert.Equal("played again", Saves(user)["HL-00-00"]);
    }

    // Another Xbox account plays now: the backup goes into its folder, not back into the old account's.
    [Fact] public async Task XboxBackupFollowsTheAccountInUse()
    {
        var old = MakeWgs("0009000000000003_000000000000000000000000ABCD1234", ("HL-00-00", "old account"));
        var protection = Protection();
        var on = await protection.EnableAsync(XboxGame, protection.Discovery.Find(XboxGame).Candidates[0], auto: true, keep: 5);
        File.SetLastWriteTimeUtc(Path.Combine(old, "containers.index"), DateTime.UtcNow.AddDays(-1));
        var now = MakeWgs("0009000000000002_000000000000000000000000ABCD1234", ("HL-00-01", "new account"));
        var xbox = protection.Targets(XboxGame).Single(t => t.Store == GameStores.Xbox);
        Assert.Equal(now, xbox.Root);
        var plan = await protection.PlanCrossAsync(XboxGame, on.Manifest!.Id, xbox);
        Assert.True((await protection.RestoreCrossAsync(XboxGame, plan!, () => false)).Restored);
        Assert.Equal(new Dictionary<string, string> { ["HL-00-00"] = "old account", ["HL-00-01"] = "new account" }, Saves(now));
        // The next automatic copy reads the folder in use.
        await protection.BackupAsync(XboxGame, SnapshotManifest.Auto);
        Assert.Equal(now, protection.Get(XboxGame.Key).Root);
    }
    // Played on the Xbox app: protected on its own after the session (and at start), never again once the player turns it off.
    [Fact] public async Task XboxGamesAreProtectedOnTheirOwn()
    {
        var protection = Protection();
        Assert.Null(await protection.AfterSessionAsync(XboxGame, () => false, TimeSpan.Zero)); // no saves yet: nothing to do
        MakeWgs("0009000000000001_000000000000000000000000ABCD1234", ("HL-00-00", "first"));
        Assert.Null(await protection.AfterSessionAsync(XboxGame, () => true, TimeSpan.Zero));  // still open: waits
        var first = await protection.AfterSessionAsync(XboxGame, () => false, TimeSpan.Zero);
        Assert.Equal(SnapshotStatus.Created, first!.Status);
        Assert.True(protection.Get(XboxGame.Key).Enabled); Assert.True(protection.Get(XboxGame.Key).Auto);
        protection.Disable(XboxGame);
        Assert.Null(await protection.AfterSessionAsync(XboxGame, () => false, TimeSpan.Zero));
        Assert.Equal(0, await protection.AutoProtectXboxAsync([XboxGame], _ => false));
        Assert.False(protection.Get(XboxGame.Key).Enabled);
        // Steam games keep asking the player first; at start only Xbox games never decided about are protected.
        var other = Protection();
        Assert.Equal(1, await other.AutoProtectXboxAsync([XboxGame, SteamGame], _ => false));
        Assert.True(other.Get(XboxGame.Key).Enabled); Assert.Equal("", other.Get(SteamGame.Key).Root);
        Assert.Equal(0, await Protection().AutoProtectXboxAsync([XboxGame], _ => true)); // an open game is left for later
    }
}
