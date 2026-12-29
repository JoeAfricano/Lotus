using System.Diagnostics;
using System.Text.Json;
using Lotus.Core;
using Lotus.Core.Games;
using Lotus.Core.Saves;
using Lotus.Infrastructure.Backup;
using Lotus.Infrastructure.Games;
using Xunit;

namespace Lotus.Tests;

// Save protection, only with temporary folders and fake files — never real saves of this PC.
public sealed class SaveProtectionTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "lotus-saves-" + Guid.NewGuid().ToString("N"));
    private string Src => Path.Combine(dir, "Save");
    private string VaultDir => Path.Combine(dir, "Vault");
    public SaveProtectionTests() { Directory.CreateDirectory(Src); Directory.CreateDirectory(VaultDir); }
    public void Dispose()
    {
        foreach (var j in Directory.Exists(dir) ? Directory.EnumerateDirectories(dir, "*", SearchOption.AllDirectories).Where(d => new DirectoryInfo(d).LinkTarget is not null).ToList() : [])
            try { Directory.Delete(j); } catch (IOException) { }
        try { Directory.Delete(dir, true); } catch (IOException) { }
    }
    private void Put(string rel, string text) { var p = Path.Combine(Src, rel.Replace('/', Path.DirectorySeparatorChar)); Directory.CreateDirectory(Path.GetDirectoryName(p)!); File.WriteAllText(p, text); }
    private string Read(string rel) => File.ReadAllText(Path.Combine(Src, rel.Replace('/', Path.DirectorySeparatorChar)));
    private SaveVault Vault() => new(VaultDir) { MaxAttempts = 1, RetryDelay = TimeSpan.Zero };
    private const string Key = "Steam:413150";

    private sealed class Folders(string root) : IKnownFolders
    {
        public string? Get(string token) => token switch { "APPDATA" => Path.Combine(root, "AppData"), "DOCUMENTS" => Path.Combine(root, "Docs"), _ => null };
        public string? SteamPath() => Path.Combine(root, "Steam");
    }
    private sealed class SettingsMemory : ISaveSettingsStore { public SaveProtectionData Data = new(); public SaveProtectionData Load() => Data; public void Save(SaveProtectionData d) => Data = d; }

    // ---------- Discovery ----------
    [Fact] public void FindsKnownFolderByStoreIdOnlyAndReportsLimits()
    {
        var root = Path.Combine(dir, "Profile");
        var stardew = Path.Combine(root, "AppData", "StardewValley", "Saves", "Farm_1"); Directory.CreateDirectory(stardew);
        File.WriteAllText(Path.Combine(stardew, "Farm_1"), "save");
        var discovery = new SaveDiscovery(new Folders(root));
        var found = discovery.Find(new GameEntry(GameStores.Steam, "413150", "Stardew Valley"));
        Assert.Equal(SaveFindStatus.Found, found.Status);
        Assert.Equal(Path.Combine(root, "AppData", "StardewValley", "Saves"), found.Candidates[0].Root); Assert.Equal(1, found.Candidates[0].Files);
        // Same name from another store: no guess by name.
        Assert.Equal(SaveFindStatus.NotFound, discovery.Find(new GameEntry(GameStores.Gog, "1453375253", "Stardew Valley")).Status);
        // A rule whose folder does not exist (or is empty) finds nothing.
        Assert.Equal(SaveFindStatus.NotFound, discovery.Find(new GameEntry(GameStores.Steam, "292030", "The Witcher 3")).Status);
        Directory.CreateDirectory(Path.Combine(root, "Docs", "The Witcher 3", "gamesaves"));
        Assert.Equal(SaveFindStatus.NotFound, discovery.Find(new GameEntry(GameStores.Steam, "292030", "The Witcher 3")).Status);
        Assert.Equal(SaveFindStatus.NotFound, discovery.Find(new GameEntry(GameStores.Xbox, "x", "Halo")).Status); // no Xbox save folder on this "PC"
        // Steam Cloud folder of the game (by app id), marked as synced.
        var remote = Path.Combine(root, "Steam", "userdata", "12345", "620", "remote"); Directory.CreateDirectory(remote); File.WriteAllText(Path.Combine(remote, "save.dat"), "x");
        var cloud = discovery.Find(new GameEntry(GameStores.Steam, "620", "Portal 2"));
        Assert.Equal("steamcloud", cloud.Candidates.Single().Source); Assert.True(cloud.Candidates[0].CloudSynced);
        Assert.Null(discovery.Manual(Path.Combine(dir, "nope")));
    }

    // ---------- Snapshots ----------
    [Fact] public async Task SnapshotCopiesSubfoldersWithHashesAndSkipsDuplicates()
    {
        Put("slot1/save.sav", "progress 1"); Put("slot2/deep/save.sav", "progress 2"); Put("config.ini", "x=1");
        var vault = Vault();
        var r = await vault.CreateAsync(Key, "Stardew", Src, SnapshotManifest.Manual, 5);
        Assert.Equal(SnapshotStatus.Created, r.Status);
        Assert.Equal(["config.ini", "slot1/save.sav", "slot2/deep/save.sav"], r.Manifest!.Files.Select(f => f.Path));
        Assert.All(r.Manifest.Files, f => Assert.Equal(64, f.Sha256.Length));
        Assert.True(vault.Verify(Key, r.Manifest.Id));
        var again = await vault.CreateAsync(Key, "Stardew", Src, SnapshotManifest.Auto, 5);
        Assert.Equal(SnapshotStatus.Unchanged, again.Status); Assert.Single(vault.List(Key)); // nothing changed: no duplicate
        Put("slot1/save.sav", "progress 1b");
        Assert.Equal(SnapshotStatus.Created, (await vault.CreateAsync(Key, "Stardew", Src, SnapshotManifest.Auto, 5)).Status);
        Assert.Equal(2, vault.List(Key).Count);
    }

    [Fact] public async Task LargeFilesAreCopiedAndVerified()
    {
        var big = new byte[24 * 1024 * 1024]; new Random(1).NextBytes(big);
        File.WriteAllBytes(Path.Combine(Src, "world.bin"), big);
        var vault = Vault();
        var r = await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Manual, 5);
        Assert.Equal(SnapshotStatus.Created, r.Status); Assert.Equal(big.Length, r.Manifest!.TotalBytes); Assert.True(vault.Verify(Key, r.Manifest.Id));
    }

    [Fact] public async Task LockedFileFailsAndLeavesNoPartialSnapshot()
    {
        Put("a.sav", "a");
        using (new FileStream(Path.Combine(Src, "a.sav"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var r = await Vault().CreateAsync(Key, "G", Src, SnapshotManifest.Auto, 5);
            Assert.Equal(SnapshotStatus.Failed, r.Status); Assert.Equal(SaveFailure.Locked, r.Failure);
        }
        Assert.Empty(Vault().List(Key));
        Assert.Empty(Directory.EnumerateDirectories(VaultDir, "*.partial", SearchOption.AllDirectories));
    }

    [Fact] public async Task FileChangingDuringCopyIsNotSavedAsComplete()
    {
        Put("a.sav", "a"); Put("b.sav", "b");
        var vault = Vault();
        vault.BeforeCopyFile = rel => { if (rel == "b.sav") File.WriteAllText(Path.Combine(Src, "b.sav"), "the game is still writing"); };
        var r = await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Auto, 5);
        Assert.Equal(SaveFailure.Changing, r.Failure); Assert.Empty(vault.List(Key));
        // With retries, the next attempt (files now still) succeeds.
        var patient = new SaveVault(VaultDir) { MaxAttempts = 3, RetryDelay = TimeSpan.FromMilliseconds(10) };
        var once = true; patient.BeforeCopyFile = rel => { if (rel == "b.sav" && once) { once = false; File.AppendAllText(Path.Combine(Src, "b.sav"), "!"); } };
        Assert.Equal(SnapshotStatus.Created, (await patient.CreateAsync(Key, "G", Src, SnapshotManifest.Auto, 5)).Status);
    }

    [Fact] public async Task NoSpaceAndWriteFailuresNeverLeaveAHalfSnapshot()
    {
        Put("a.sav", "a"); Put("b.sav", "b");
        var full = Vault(); full.FreeSpace = _ => 1024;
        Assert.Equal(SaveFailure.NoSpace, (await full.CreateAsync(Key, "G", Src, SnapshotManifest.Auto, 5)).Failure);
        var broken = Vault(); broken.BeforeCopyFile = rel => { if (rel == "b.sav") throw new UnauthorizedAccessException("write failed"); };
        var r = await broken.CreateAsync(Key, "G", Src, SnapshotManifest.Auto, 5);
        Assert.Equal(SnapshotStatus.Failed, r.Status);
        Assert.Empty(Vault().List(Key));
        Assert.Empty(Directory.EnumerateDirectories(VaultDir, "*.partial", SearchOption.AllDirectories));
    }

    [Fact] public async Task InterruptedOrCorruptedSnapshotsAreNeverTrusted()
    {
        Put("a.sav", "a");
        var vault = Vault();
        var r = await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Manual, 5);
        var gameDir = Path.Combine(VaultDir, SaveVault.FolderFor(Key));
        Directory.CreateDirectory(Path.Combine(gameDir, "20260101-000000-000-abc123-auto.partial")); // Lotus closed mid-snapshot
        Assert.Single(vault.List(Key));
        // Hash no longer matches: invalid, never restored.
        File.WriteAllText(Path.Combine(gameDir, r.Manifest!.Id, "files", "a.sav"), "tampered");
        Assert.False(vault.Verify(Key, r.Manifest.Id));
        Assert.Equal(SaveFailure.InvalidSnapshot, (await vault.RestoreAsync(Key, "G", r.Manifest.Id, Src, () => false, 3)).Failure);
        Assert.Equal("a", Read("a.sav"));
        // Broken manifest: not listed at all.
        File.WriteAllText(Path.Combine(gameDir, r.Manifest.Id, "manifest.json"), "{ broken");
        Assert.Empty(vault.List(Key));
    }

    [Fact] public async Task MaliciousPathsInAManifestAreRefused()
    {
        Put("a.sav", "a");
        var vault = Vault();
        var r = await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Manual, 5);
        var snap = Path.Combine(VaultDir, SaveVault.FolderFor(Key), r.Manifest!.Id);
        var evil = r.Manifest with { Files = [r.Manifest.Files[0] with { Path = "../../evil.txt" }] };
        File.WriteAllText(Path.Combine(snap, "manifest.json"), JsonSerializer.Serialize(evil));
        Assert.Null(vault.Plan(Key, r.Manifest.Id, Src));
        Assert.False((await vault.RestoreAsync(Key, "G", r.Manifest.Id, Src, () => false, 3)).Restored);
        Assert.False(File.Exists(Path.Combine(dir, "evil.txt")));
        foreach (var bad in new[] { "../x", "a/../../x", "C:/x", "/x", "a\\b", "CON", "a/NUL.txt", "a/ ", "a/.", "x:y" }) Assert.False(SaveVault.IsSafeRelative(bad), bad);
        Assert.True(SaveVault.IsSafeRelative("slot 1/save.dat"));
        Assert.Null(SaveVault.Inside(Src, "../outside"));
    }

    [Fact] public async Task LinksAndJunctionsAreNotFollowed()
    {
        var outside = Path.Combine(dir, "Outside"); Directory.CreateDirectory(outside); File.WriteAllText(Path.Combine(outside, "private.txt"), "secret");
        Put("save.sav", "s");
        var junction = Path.Combine(Src, "linked");
        var mk = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{junction}\" \"{outside}\"") { CreateNoWindow = true, UseShellExecute = false })!;
        mk.WaitForExit();
        Assert.True(Directory.Exists(junction)); Assert.NotNull(new DirectoryInfo(junction).LinkTarget);
        var scan = SaveVault.Scan(Src);
        Assert.Equal(["save.sav"], scan.Files.Select(f => f.Rel)); Assert.Equal(1, scan.SkippedLinks);
        var r = await Vault().CreateAsync(Key, "G", Src, SnapshotManifest.Manual, 5);
        Assert.DoesNotContain(r.Manifest!.Files, f => f.Path.Contains("private"));
    }

    [Fact] public async Task SameNameDifferentGamesNeverShareBackups()
    {
        Put("a.sav", "steam");
        var vault = Vault();
        await vault.CreateAsync("Steam:1091500", "Cyberpunk 2077", Src, SnapshotManifest.Manual, 5);
        Put("a.sav", "gog");
        await vault.CreateAsync("GOG:1423049311", "Cyberpunk 2077", Src, SnapshotManifest.Manual, 5);
        Assert.NotEqual(SaveVault.FolderFor("Steam:1091500"), SaveVault.FolderFor("GOG:1423049311"));
        Assert.Single(vault.List("Steam:1091500")); Assert.Single(vault.List("GOG:1423049311"));
    }

    [Fact] public async Task RetentionKeepsTheNewestAndNeverDropsBeforeTheNewOneIsValid()
    {
        var vault = Vault();
        for (var i = 0; i < 7; i++) { Put("a.sav", "v" + i); Assert.Equal(SnapshotStatus.Created, (await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Auto, 5)).Status); }
        Put("a.sav", "manual"); await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Manual, 5);
        var list = vault.List(Key);
        Assert.Equal(5, list.Count(m => m.Origin == SnapshotManifest.Auto)); Assert.Single(list, m => m.Origin == SnapshotManifest.Manual);
        // A failing new backup leaves the 5 valid ones alone.
        vault.BeforeCopyFile = _ => throw new UnauthorizedAccessException();
        Put("a.sav", "v8"); await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Auto, 5);
        Assert.Equal(5, vault.List(Key).Count(m => m.Origin == SnapshotManifest.Auto));
    }

    // The game lost the save (or started over) and the player kept playing: the good copy must not be rotated away.
    [Fact] public async Task StartingOverNeverPushesTheGoodProgressOut()
    {
        var lotus = Path.Combine(dir, "Lotus"); var vault = new SaveVault(Path.Combine(lotus, "SaveBackups")) { MaxAttempts = 1, RetryDelay = TimeSpan.Zero };
        Put("options.sav", "o"); Put("slot0.sav", new string('x', 4000));
        var good = (await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Auto, 5)).Manifest!;
        File.Delete(Path.Combine(Src, "slot0.sav"));
        for (var i = 0; i < 9; i++) { Put("options.sav", "new game " + i); await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Auto, 5); }
        Assert.Contains(vault.List(Key), m => m.Id == good.Id); Assert.True(vault.Verify(Key, good.Id));
        Assert.Equal(6, vault.List(Key).Count); // the 5 newest and the good one, nothing else
        // The Lotus backup (the one that survives formatting) takes both: the newest and the one with the progress.
        using var data = new MemoryStream(); var files = new LotusBackupArchive(lotus).Write(data).Files;
        Assert.Contains(files, f => f.Contains(good.Id)); Assert.Contains(files, f => f.Contains(vault.List(Key)[0].Id));
        Assert.Equal(2, files.Where(f => f.StartsWith("SaveBackups/")).Select(f => f.Split('/')[2]).Distinct().Count());
    }

    [Fact] public async Task ExtraCopiesAreFewAndTheShrinkIsNoticedOnce()
    {
        SnapshotManifest At(int daysAgo, long bytes = 100, int files = 2) => new(1, Key, "G", $"d{daysAgo}", new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero).AddDays(-daysAgo), SnapshotManifest.Auto, "", bytes,
            [.. Enumerable.Range(0, files).Select(i => new SaveFile("f" + i, 1, DateTime.UnixEpoch, ""))], "valid");
        // Same size all along (nothing to notice by size): one copy from each of the two previous weeks.
        Assert.Equal(["d7", "d14"], SaveRetention.Extras([At(0), At(1)], [At(7), At(8), At(14), At(21), At(28)]).Select(m => m.Id));
        // Shrank within the same week: the last full one stays; not the older full ones.
        Assert.Equal(["d1"], SaveRetention.Extras([At(0, 10)], [At(1), At(2)]).Select(m => m.Id));
        Assert.False(SaveRetention.LooksRestarted(At(0, 60), At(1))); Assert.True(SaveRetention.LooksRestarted(At(0, 100, 2), At(1, 100, 5)));

        var vault = Vault(); var protection = new SaveProtection(new SettingsMemory(), vault, new SaveDiscovery(new Folders(dir)), ex => throw ex);
        Put("a.sav", new string('x', 900)); var full = (await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Auto, 5)).Manifest!;
        Assert.Null(protection.Shrunk(Key, full));
        Put("a.sav", "new"); var small = (await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Auto, 5)).Manifest!;
        Assert.Equal(full.Id, protection.Shrunk(Key, small)!.Id);
        Put("a.sav", "new2"); Assert.Null(protection.Shrunk(Key, (await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Auto, 5)).Manifest!)); // said once
    }

    // ---------- Restore ----------
    [Fact] public async Task RestoreReplacesKeepsACopyOfBeforeAndVerifies()
    {
        Put("slot1/save.sav", "old progress"); Put("keep.cfg", "mine");
        var vault = Vault();
        var good = await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Manual, 5);
        Put("slot1/save.sav", "CORRUPTED"); File.Delete(Path.Combine(Src, "keep.cfg")); Put("newer.cfg", "n");
        var plan = vault.Plan(Key, good.Manifest!.Id, Src)!;
        Assert.Equal(["slot1/save.sav"], plan.Replace); Assert.Equal(["keep.cfg"], plan.Create); Assert.Equal(["newer.cfg"], plan.KeepUntouched);
        var r = await vault.RestoreAsync(Key, "G", good.Manifest.Id, Src, () => false, 3);
        Assert.True(r.Restored);
        Assert.Equal("old progress", Read("slot1/save.sav")); Assert.Equal("mine", Read("keep.cfg")); Assert.Equal("n", Read("newer.cfg"));
        var safety = vault.List(Key).Single(m => m.Id == r.SafetySnapshotId);
        Assert.Equal(SnapshotManifest.BeforeRestore, safety.Origin); Assert.True(vault.Verify(Key, safety.Id)); // the corrupted state can still come back
        Assert.Empty(Directory.EnumerateFiles(Src, "*.lotus-restore", SearchOption.AllDirectories));
    }

    // ---------- Saves made after the backup ----------
    private void Ahead(string rel) => File.SetLastWriteTimeUtc(Path.Combine(Src, rel.Replace('/', Path.DirectorySeparatorChar)), DateTime.UtcNow.AddMinutes(5));

    [Fact] public async Task NewerSavesAreTakenOutOnlyWhenAskedAndComeBackFromTheSafetyCopy()
    {
        Put("slots/auto1.sav", "good"); var vault = Vault();
        var backup = (await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Manual, 5)).Manifest!;
        Put("slots/auto1.sav", "bad"); Put("slots/auto2.sav", "worse"); Ahead("slots/auto2.sav");
        Put("slots/settings.ini", "x"); Ahead("slots/settings.ini"); Put("slots/older.sav", "y"); Age("slots/older.sav", 3);
        var plan = vault.Plan(Key, backup.Id, Src)!;
        Assert.Equal(["slots/auto2.sav"], plan.Newer.Files); Assert.False(plan.Newer.NewFolders);
        // Not asked: it stays, as before.
        Assert.True((await vault.RestoreAsync(Key, "G", backup.Id, Src, () => false, 3)).Restored);
        Assert.Equal("worse", Read("slots/auto2.sav"));
        // Asked: only what is newer goes, whatever else the list says.
        var r = await vault.RestoreAsync(Key, "G", backup.Id, Src, () => false, 3, remove: [.. plan.Newer.Files, "slots/older.sav", "../x"]);
        Assert.True(r.Restored); Assert.Equal("good", Read("slots/auto1.sav"));
        Assert.False(File.Exists(Path.Combine(Src, "slots", "auto2.sav"))); Assert.Equal("y", Read("slots/older.sav")); Assert.Equal("x", Read("slots/settings.ini"));
        Assert.True((await vault.RestoreAsync(Key, "G", r.SafetySnapshotId!, Src, () => false, 3)).Restored);
        Assert.Equal("worse", Read("slots/auto2.sav"));
    }

    [Fact] public async Task NewFoldersAreFlaggedAndBackupsOrOtherPeopleAreNeverOffered()
    {
        Put("World1/level.sav", "1"); Put($"{OldId}/a.sav", "a"); var vault = Vault();
        var backup = (await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Manual, 5)).Manifest!;
        foreach (var f in new[] { "World2/sub/level.sav", "World1/backup/local/2026/level.sav", $"{NewId}/a.sav" }) { Put(f, "n"); Ahead(f); }
        var plan = vault.Plan(Key, backup.Id, Src)!;
        Assert.Equal(["World2/sub/level.sav"], plan.Newer.Files); Assert.True(plan.Newer.NewFolders);
        Assert.True((await vault.RestoreAsync(Key, "G", backup.Id, Src, () => false, 3, remove: plan.Newer.Files)).Restored);
        Assert.False(Directory.Exists(Path.Combine(Src, "World2"))); Assert.True(Directory.Exists(Path.Combine(Src, "World1", "backup")));
        Assert.Equal("n", Read($"{NewId}/a.sav"));
    }

    [Fact] public async Task FailureWhileTakingNewerSavesOutPutsThemBack()
    {
        Put("a.sav", "good"); var vault = Vault(); var backup = (await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Manual, 5)).Manifest!;
        Put("a.sav", "bad"); Put("b.sav", "b"); Put("c.sav", "c"); Ahead("b.sav"); Ahead("c.sav");
        vault.BeforeReplaceFile = rel => { if (rel == "c.sav") throw new IOException("locked"); };
        var r = await vault.RestoreAsync(Key, "G", backup.Id, Src, () => false, 3, remove: ["b.sav", "c.sav"]);
        Assert.Equal(SaveFailure.RolledBack, r.Failure);
        Assert.Equal("bad", Read("a.sav")); Assert.Equal("b", Read("b.sav")); Assert.Equal("c", Read("c.sav")); Assert.False(vault.RestoreInterrupted(Key));
    }

    // ---------- The game changed to another Steam id ----------
    private const string OldId = "76561190000000001", NewId = "76561190000000002";
    private void Age(string rel, int days) => File.SetLastWriteTimeUtc(Path.Combine(Src, rel.Replace('/', Path.DirectorySeparatorChar)), DateTime.UtcNow.AddDays(-days));

    [Fact] public async Task RestoreReachesTheFolderOfTheIdInUse()
    {
        // Same shape as the real case: saves under the old id; the new id only has options; Steam's marker is newer than all.
        Put($"{OldId}/GameSaveData0.sav", "progress"); Age($"{OldId}/GameSaveData0.sav", 20);
        Put($"{OldId}/Option.sav", "old options"); Age($"{OldId}/Option.sav", 20);
        var vault = Vault(); var game = new GameEntry(GameStores.Steam, "413150", "G");
        var store = new SettingsMemory(); store.Data.Games[Key] = new() { Enabled = true, Root = Src };
        var protection = new SaveProtection(store, vault, new SaveDiscovery(new Folders(dir)), ex => throw ex);
        var backup = (await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Manual, 5)).Manifest!;
        Assert.Null(protection.FindMove(game, protection.PlanRestore(game, backup.Id)!)); // same id: a normal restore

        Put($"{NewId}/Option.sav", "new options"); Age($"{NewId}/Option.sav", 1);
        Put("76561190000000003/steam_autocloud.vdf", "marker");
        var move = protection.FindMove(game, protection.PlanRestore(game, backup.Id)!)!;
        Assert.Equal((OldId, NewId, true), (move.FromId, move.ToId, move.Suggested));
        var plan = protection.PlanRestore(game, backup.Id, move)!;
        Assert.Contains($"{NewId}/GameSaveData0.sav", plan.Create); Assert.Contains($"{NewId}/Option.sav", plan.Replace);

        var r = await protection.RestoreAsync(game, backup.Id, () => false, move: move);
        Assert.True(r.Restored);
        Assert.Equal("progress", Read($"{NewId}/GameSaveData0.sav")); Assert.Equal("progress", Read($"{OldId}/GameSaveData0.sav"));
        Assert.False(Directory.EnumerateFiles(Src, "*.lotus-restore", SearchOption.AllDirectories).Any());
        Assert.NotNull(protection.FindMove(game, plan)); // asking again still finds the folder in use
        // What was in the new folder can come back.
        Assert.True((await vault.RestoreAsync(Key, "G", r.SafetySnapshotId!, Src, () => false, 3)).Restored);
        Assert.Equal("new options", Read($"{NewId}/Option.sav"));
    }

    [Fact] public async Task FailureWhileMovingToTheNewIdPutsEverythingBack()
    {
        Put($"{OldId}/a.sav", "a"); Put($"{OldId}/b.sav", "b"); Age($"{OldId}/a.sav", 9); Age($"{OldId}/b.sav", 9);
        var vault = Vault(); var backup = (await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Manual, 5)).Manifest!;
        Put($"{NewId}/a.sav", "mine");
        var move = SaveIdMove.Find(backup, Src)!;
        vault.BeforeReplaceFile = rel => { if (rel == $"{NewId}/b.sav") throw new IOException("disk"); };
        var r = await vault.RestoreAsync(Key, "G", backup.Id, Src, () => false, 3, move: move);
        Assert.Equal(SaveFailure.RolledBack, r.Failure);
        Assert.Equal("mine", Read($"{NewId}/a.sav")); Assert.False(File.Exists(Path.Combine(Src, NewId, "b.sav")));
        Assert.False(Directory.EnumerateFiles(Src, "*.lotus-restore", SearchOption.AllDirectories).Any());
        Assert.False(vault.RestoreInterrupted(Key));
    }

    [Fact] public async Task TwoPeopleOnTheSamePcAreNeverMixedByDefault()
    {
        Put($"{OldId}/slot0.sav", "A0"); Put($"{OldId}/slot1.sav", "A1"); Put($"{NewId}/slot0.sav", "B0");
        Age($"{OldId}/slot0.sav", 5); Age($"{OldId}/slot1.sav", 5);
        var backup = (await Vault().CreateAsync(Key, "G", Src, SnapshotManifest.Manual, 5)).Manifest!;
        Assert.False(SaveIdMove.Find(backup, Src)!.Suggested);
        Put($"{NewId}/slot1.sav", "B1"); // the backup has everything of the one playing now: nothing to offer
        var full = (await Vault().CreateAsync(Key, "G", Src, SnapshotManifest.Manual, 5)).Manifest!;
        Assert.Null(SaveIdMove.Find(full, Src));
        Assert.False(SaveIdMove.IsUserId("20261212203829193")); Assert.False(SaveIdMove.IsUserId("slot0"));
    }

    [Fact] public async Task WhenTheRootIsTheIdFolderTheRestoreAndNextBackupsFollowTheNewOne()
    {
        Put($"{OldId}/World/Level.sav", "world"); Age($"{OldId}/World/Level.sav", 9);
        string old = Path.Combine(Src, OldId), now = Path.Combine(Src, NewId);
        var game = new GameEntry(GameStores.Steam, "413150", "G"); var vault = Vault();
        var store = new SettingsMemory(); store.Data.Games[Key] = new() { Enabled = true, Root = old };
        var protection = new SaveProtection(store, vault, new SaveDiscovery(new Folders(dir)), ex => throw ex);
        var backup = (await vault.CreateAsync(Key, "G", old, SnapshotManifest.Manual, 5)).Manifest!;
        Put($"{NewId}/Local.sav", "x");
        var move = protection.FindMove(game, protection.PlanRestore(game, backup.Id)!)!;
        Assert.Equal(now, move.NewRoot);
        Assert.True((await protection.RestoreAsync(game, backup.Id, () => false, move: move)).Restored);
        Assert.Equal("world", Read($"{NewId}/World/Level.sav")); Assert.Equal("x", Read($"{NewId}/Local.sav"));
        Assert.Equal(now, protection.Get(Key).Root);
    }

    // Same shape as Crimson Desert: "save\1226666724\slot0\save.save"; after a restart the game made "767624071", empty,
    // and only offered "New game". "842103657" holds only Steam's marker: the game never reads it.
    private const string ShortOld = "1226666724", ShortNew = "767624071", ShortMarker = "842103657";

    [Fact] public async Task ShortAccountIdWithAnEmptyNewFolderGetsTheSave()
    {
        foreach (var slot in new[] { "slot0", "slot1", "slot2" })
            foreach (var f in new[] { "lobby.save", "save.save" }) { Put($"{ShortOld}/{slot}/{f}", slot + f); Age($"{ShortOld}/{slot}/{f}", 1); }
        Put($"{ShortMarker}/steam_autocloud.vdf", "marker");
        var vault = Vault(); var game = new GameEntry(GameStores.Steam, "413150", "G");
        var store = new SettingsMemory(); store.Data.Games[Key] = new() { Enabled = true, Root = Src };
        var protection = new SaveProtection(store, vault, new SaveDiscovery(new Folders(dir)), ex => throw ex);
        var backup = (await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Auto, 5)).Manifest!;
        Assert.Null(protection.FindMove(game, protection.PlanRestore(game, backup.Id)!)); // the marker folder is never the one in use

        Directory.CreateDirectory(Path.Combine(Src, ShortNew)); // the game's new, empty folder
        var move = protection.FindMove(game, protection.PlanRestore(game, backup.Id)!)!;
        Assert.Equal((ShortOld, ShortNew, true), (move.FromId, move.ToId, move.Suggested));
        var plan = protection.PlanRestore(game, backup.Id, move)!;
        Assert.Equal(6, plan.Create.Count(c => c.StartsWith(ShortNew + "/")));
        Assert.Empty(plan.Newer.Files);
        Assert.True((await protection.RestoreAsync(game, backup.Id, () => false, move: move)).Restored);
        Assert.Equal("slot2save.save", Read($"{ShortNew}/slot2/save.save")); Assert.Equal("slot2save.save", Read($"{ShortOld}/slot2/save.save"));
        Assert.Equal("marker", Read($"{ShortMarker}/steam_autocloud.vdf"));
        Assert.False(Directory.Exists(Path.Combine(Src, ShortMarker, "slot0")));
    }

    [Fact] public async Task ShortNumbersThatAreWorldsOrDatesAreNotTakenForAccounts()
    {
        Assert.True(SaveIdMove.IsShortId(ShortOld)); Assert.True(SaveIdMove.IsShortId(ShortNew));
        foreach (var name in new[] { "20261224", "241224", "slot0", "1", "12345", "99999999999", "76561190000000001" }) Assert.False(SaveIdMove.IsShortId(name));
        Assert.False(SaveIdMove.SameKind(ShortOld, "76561190000000001"));

        // Folders named by date: a newer day is not another player.
        Put("20261201/save.sav", "old day"); Age("20261201/save.sav", 20);
        var vault = Vault(); var backup = (await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Manual, 5)).Manifest!;
        Put("20261224/save.sav", "new day");
        Assert.Null(SaveIdMove.Find(backup, Src));

        // A short number that already has saves may be another world or person: offered, never pre-selected.
        Put($"Worlds/{ShortOld}/level.sav", "w1"); Age($"Worlds/{ShortOld}/level.sav", 9);
        var worlds = (await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Manual, 5)).Manifest!;
        Put($"Worlds/{ShortNew}/level.sav", "w2");
        var move = SaveIdMove.Find(worlds, Src)!;
        Assert.Equal((ShortOld, ShortNew, false), (move.FromId, move.ToId, move.Suggested));
        // A Steam id folder beside a short number is a different kind of thing: never mixed.
        Directory.Delete(Path.Combine(Src, "Worlds", ShortNew), true);
        Put("Worlds/76561190000000002/level.sav", "s");
        Assert.Null(SaveIdMove.Find(worlds, Src));
    }

    [Fact] public async Task SavesOfTheNewAccountAreNotOfferedAsNewerSavesToTakeOut()
    {
        Put($"{ShortOld}/slot0/save.save", "old"); Age($"{ShortOld}/slot0/save.save", 3);
        var vault = Vault(); var backup = (await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Manual, 5)).Manifest!;
        Put($"{ShortNew}/slot0/save.save", "new account"); Ahead($"{ShortNew}/slot0/save.save");
        Put("1234567/x.sav", "lone number, no account beside it in the backup"); Ahead("1234567/x.sav");
        var plan = vault.Plan(Key, backup.Id, Src)!;
        Assert.DoesNotContain($"{ShortNew}/slot0/save.save", plan.Newer.Files);
        Assert.False(SaveIdMove.IsPlayerFolder("Other/1234567", [$"{ShortOld}/slot0/save.save"]));
        Assert.True(SaveIdMove.IsPlayerFolder(ShortNew, [$"{ShortOld}/slot0/save.save"]));
    }

    [Fact] public async Task RestoreRefusedWhileTheGameIsOpenAndCancellableBeforeChanges()
    {
        Put("a.sav", "old");
        var vault = Vault();
        var s = await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Manual, 5);
        Put("a.sav", "new");
        Assert.Equal(SaveFailure.GameRunning, (await vault.RestoreAsync(Key, "G", s.Manifest!.Id, Src, () => true, 3)).Failure);
        Assert.Equal("new", Read("a.sav"));
        using var cts = new CancellationTokenSource(); cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => vault.RestoreAsync(Key, "G", s.Manifest.Id, Src, () => false, 3, cts.Token));
        Assert.Equal("new", Read("a.sav"));
    }

    [Fact] public async Task FailureInTheMiddleRollsBackToTheExactPreviousState()
    {
        Put("a.sav", "A-old"); Put("b.sav", "B-old");
        var vault = Vault();
        var s = await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Manual, 5);
        Put("a.sav", "A-now"); Put("b.sav", "B-now"); File.Delete(Path.Combine(Src, "b.sav"));
        Put("c.sav", "C-now");
        vault.BeforeReplaceFile = rel => { if (rel == "b.sav") throw new IOException("disk removed"); };
        var r = await vault.RestoreAsync(Key, "G", s.Manifest!.Id, Src, () => false, 3);
        Assert.False(r.Restored); Assert.Equal(SaveFailure.RolledBack, r.Failure);
        Assert.Equal("A-now", Read("a.sav")); Assert.Equal("C-now", Read("c.sav"));
        Assert.False(File.Exists(Path.Combine(Src, "b.sav")));                     // created by the failed restore: removed
        Assert.Empty(Directory.EnumerateFiles(Src, "*.lotus-restore", SearchOption.AllDirectories));
        Assert.False(vault.RestoreInterrupted(Key));
    }

    [Fact] public async Task RestoreInterruptedByAClosedLotusIsRecoveredAfterwards()
    {
        Put("a.sav", "A-old"); Put("b.sav", "B-old");
        var vault = Vault();
        var s = await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Manual, 5);
        Put("a.sav", "A-now"); Put("b.sav", "B-now");
        vault.BeforeReplaceFile = rel => { if (rel == "b.sav") throw new ThreadInterruptedException("Lotus closed"); }; // not handled: like a crash
        await Assert.ThrowsAsync<ThreadInterruptedException>(() => vault.RestoreAsync(Key, "G", s.Manifest!.Id, Src, () => false, 3));
        Assert.Equal("A-old", Read("a.sav"));                                   // half restored…
        var later = Vault();
        Assert.True(later.RestoreInterrupted(Key));                              // …and noticed at the next start
        Assert.True(later.RecoverInterrupted(Key));
        Assert.Equal("A-now", Read("a.sav")); Assert.Equal("B-now", Read("b.sav"));
        Assert.False(later.RestoreInterrupted(Key));
    }

    // ---------- Service ----------
    [Fact] public async Task ProtectionTurnsOnOnlyAfterAVerifiedFirstBackupAndRunsAfterSessions()
    {
        Put("a.sav", "a");
        var settings = new SettingsMemory();
        var protection = new SaveProtection(settings, Vault(), new SaveDiscovery(new Folders(dir)), ex => throw ex);
        var game = new GameEntry(GameStores.Steam, "413150", "Stardew Valley");
        var place = protection.Discovery.Manual(Src)!;
        using (new FileStream(Path.Combine(Src, "a.sav"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Assert.Equal(SnapshotStatus.Failed, (await protection.EnableAsync(game, place, auto: true, keep: 5)).Status);
        Assert.False(protection.Get(game.Key).Enabled);                         // never "on" without a good first copy
        Assert.Equal(SnapshotStatus.Created, (await protection.EnableAsync(game, place, auto: true, keep: 5)).Status);
        Assert.Equal(ProtectionState.Active, protection.State(game));
        Assert.Null(await protection.AfterSessionAsync(game, () => true, TimeSpan.Zero));          // still running: wait for later
        Put("a.sav", "after the session");
        Assert.Equal(SnapshotStatus.Created, (await protection.AfterSessionAsync(game, () => false, TimeSpan.Zero))!.Status);
        Assert.Equal(SnapshotStatus.Unchanged, (await protection.AfterSessionAsync(game, () => false, TimeSpan.Zero))!.Status);
        // A failed automatic backup becomes "attention" and a short note for "Preparar e Jogar", never a blocker.
        using (new FileStream(Path.Combine(Src, "a.sav"), FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { Put2(); await protection.AfterSessionAsync(game, () => false, TimeSpan.Zero); }
        Assert.Equal(ProtectionState.Attention, protection.State(game)); Assert.NotNull(protection.Warning(game, new TextCatalog()));
        protection.Disable(game);
        Assert.NotEmpty(protection.Vault.List(game.Key));                        // turning off never deletes backups
        void Put2() { }
    }

    [Fact] public void SettingsSurviveBrokenFilesAndOnlySettingsTravelInTheLotusBackup()
    {
        var path = Path.Combine(dir, "save-protection.json");
        var store = new JsonSaveSettingsStore(path);
        var data = new SaveProtectionData(); data.Games["Steam:1"] = new GameSaveSettings { Enabled = true, Root = Src, Keep = 10 };
        store.Save(data); store.Save(data);
        File.WriteAllText(path, "{ broken");
        Assert.True(new JsonSaveSettingsStore(path).Load().Games["Steam:1"].Enabled);    // from the .bak
        // An older settings file without the newer fields still loads with safe defaults.
        File.WriteAllText(path, """{"Version":1,"Games":{"Steam:2":{"Enabled":true,"Root":"C:\\x"}}}""");
        var old = new JsonSaveSettingsStore(path).Load().Games["Steam:2"];
        Assert.True(old.Auto); Assert.Equal(5, old.Keep);
        Assert.True(LotusBackupArchive.Allowed("save-protection.json"));
        Assert.False(LotusBackupArchive.Allowed("SaveBackups/x/manifest.json")); // the save files never go into a .lotusbackup
    }

    [Fact] public async Task NewerSnapshotFormatsAreLeftAlone()
    {
        Put("a.sav", "a");
        var vault = Vault();
        var r = await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Manual, 5);
        var file = Path.Combine(VaultDir, SaveVault.FolderFor(Key), r.Manifest!.Id, "manifest.json");
        File.WriteAllText(file, JsonSerializer.Serialize(r.Manifest with { Format = SnapshotManifest.CurrentFormat + 1 }));
        Assert.Empty(vault.List(Key)); // a format this version does not know is never restored blindly
    }

    // ---------- "Backup de saves" page ----------
    [Fact] public async Task SavesPageListsFiltersAndKeepsUninstalledProtectedGames()
    {
        var root = Path.Combine(dir, "Profile");
        var stardew = Path.Combine(root, "AppData", "StardewValley", "Saves"); Directory.CreateDirectory(stardew); File.WriteAllText(Path.Combine(stardew, "Farm"), "save");
        Put("old.sav", "x");
        var protection = new SaveProtection(new SettingsMemory(), Vault(), new SaveDiscovery(new Folders(root)), ex => throw ex);
        var gone = new GameEntry(GameStores.Steam, "999", "Old Game");
        await protection.EnableAsync(gone, protection.Discovery.Manual(Src)!, auto: true, keep: 5);
        GameEntry[] installed = [new(GameStores.Steam, "413150", "Stardew Valley"), new(GameStores.Steam, "292030", "The Witcher 3"), new(GameStores.Xbox, "x", "Halo")];
        var page = new SaveLibraryViewModel(protection, () => installed, new TextCatalog(), _ => false);
        await page.LoadAsync();
        Assert.Equal(4, page.Items.Count);
        Assert.Equal("Steam:999", page.Items[0].Game.Key);                       // protected first, even though uninstalled
        Assert.True(page.Items[0].IsProtected); Assert.False(page.Items[0].Installed); Assert.Equal(1, page.BackupCount);
        Assert.Equal(SaveTileKind.Found, page.Items.Single(t => t.Game.Id == "413150").Kind);
        Assert.Equal(SaveTileKind.None, page.Items.Single(t => t.Game.Store == GameStores.Xbox).Kind);
        page.Filter = "protected"; Assert.Single(page.Items);
        page.Filter = "none"; Assert.Equal(2, page.Items.Count); Assert.Equal(2, page.CountFor("none"));
        page.Filter = "all"; page.Search = "star"; Assert.Equal("Stardew Valley", Assert.Single(page.Items).Name);
        // Opening a game shows its own saves; after a backup there, the list is updated on the way back.
        page.Search = "";
        await page.OpenAsync(page.Items.Single(t => t.Game.Id == "413150"));
        Assert.True(page.HasSelection); Assert.Equal(stardew, page.Selected!.FolderPath);
        await page.Selected.EnableAsync();
        await page.CloseAsync();
        Assert.False(page.HasSelection);
        Assert.Equal(2, page.ProtectedCount); Assert.Equal(2, page.BackupCount);
        // A game's page can ask for one game to open directly.
        page.PendingOpen = "steam:413150";
        await page.LoadAsync();
        Assert.Equal("Stardew Valley", page.SelectedTile!.Name); Assert.Null(page.PendingOpen);
    }

    // The newest verified copy of each game travels in the .lotusbackup and comes back among the game's copies.
    [Fact] public async Task LotusBackupCarriesTheLatestSaveOfEachGame()
    {
        var lotus = Path.Combine(dir, "Lotus"); var vault = new SaveVault(Path.Combine(lotus, "SaveBackups")) { MaxAttempts = 1, RetryDelay = TimeSpan.Zero };
        Put("a.sav", "old"); await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Auto, 5);
        Put("a.sav", "newest"); Put("slot/b.sav", "b"); var newest = (await vault.CreateAsync(Key, "G", Src, SnapshotManifest.Auto, 5)).Manifest!;
        Directory.CreateDirectory(Path.Combine(lotus, "SaveBackups", SaveVault.FolderFor(Key), "20990101-000000-000-abcdef-auto.partial")); // unfinished: never included
        File.WriteAllText(Path.Combine(lotus, "preferences.json"), "{}");
        var archive = new LotusBackupArchive(lotus);
        using var data = new MemoryStream();
        var manifest = archive.Write(data);
        var saves = manifest.Files.Where(f => f.StartsWith("SaveBackups/")).ToList();
        Assert.Equal(1, manifest.Summary.Saves);
        Assert.All(saves, f => Assert.Contains(newest.Id, f));
        Assert.Contains(saves, f => f.EndsWith("files/slot/b.sav"));
        // Restored on another PC: the copy is back and verifies; a copy already there is left alone.
        var other = Path.Combine(dir, "Other"); var target = new LotusBackupArchive(other);
        data.Position = 0; target.Stage(data); target.ApplyPending();
        var otherVault = new SaveVault(Path.Combine(other, "SaveBackups"));
        Assert.Equal(newest.Id, Assert.Single(otherVault.List(Key)).Id);
        Assert.True(otherVault.Verify(Key, newest.Id));
        Assert.Empty(Directory.EnumerateDirectories(Path.Combine(other, "SaveBackups"), "*.partial", SearchOption.AllDirectories));
        Assert.False(LotusBackupArchive.Allowed("SaveBackups/g/id/../../x"));
        Assert.False(LotusBackupArchive.Allowed("SaveBackups/g/id.partial/manifest.json"));
        Assert.False(LotusBackupArchive.Allowed("SaveBackups/g/id/other.txt"));
    }
}