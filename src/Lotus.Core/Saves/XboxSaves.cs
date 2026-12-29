using System.Text;
using System.Text.RegularExpressions;

namespace Lotus.Core.Saves;

// Xbox app / Game Pass games on PC keep saves in "connected storage":
//   %LOCALAPPDATA%\Packages\<package>\SystemAppData\wgs\<XUID>_<title id>\
//     containers.index            every save of the game (a "container"): its name, its folder and its generation
//     <FOLDER GUID>\container.N   the files of generation N of that container, each one a <FILE GUID> next to it
// The game writes a new generation (container.N+1, new file GUIDs) every time it saves; the Xbox app syncs it with the
// cloud. Lotus reads this layout and, to restore, writes a new generation the same way the game would: nothing of the
// game's own files is changed except containers.index, which is copied before and put back on any failure.
public sealed record WgsEntry(string Name, string Name2, string ETag, byte Number, uint State, Guid Folder, ulong Modified, ulong Extra, ulong Size)
{
    public string FolderName => Folder.ToString("N").ToUpperInvariant();
    public string ContainerFile => "container." + Number;
}

public sealed record WgsIndex(uint Version, uint Unknown, string Package, ulong Modified, uint Flags, string Id, ulong Tail, IReadOnlyList<WgsEntry> Entries)
{
    public const uint KnownVersion = 14;

    public static WgsIndex Read(byte[] data)
    {
        var r = new WgsReader(data);
        var version = r.U32();
        if (version != KnownVersion) throw new InvalidDataException("containers.index version " + version);
        var count = r.U32();
        if (count > 100_000) throw new InvalidDataException("containers.index count");
        var unknown = r.U32();
        var package = r.Str(); var modified = r.U64(); var flags = r.U32(); var id = r.Str(); var tail = r.U64();
        var entries = new List<WgsEntry>((int)count);
        for (var i = 0; i < count; i++)
            entries.Add(new(r.Str(), r.Str(), r.Str(), r.Byte(), r.U32(), r.Guid(), r.U64(), r.U64(), r.U64()));
        if (!r.AtEnd) throw new InvalidDataException("containers.index has extra data");
        return new(version, unknown, package, modified, flags, id, tail, entries);
    }

    public byte[] Write()
    {
        var w = new WgsWriter();
        w.U32(Version); w.U32((uint)Entries.Count); w.U32(Unknown); w.Str(Package); w.U64(Modified); w.U32(Flags); w.Str(Id); w.U64(Tail);
        foreach (var e in Entries)
        {
            w.Str(e.Name); w.Str(e.Name2); w.Str(e.ETag); w.Byte(e.Number); w.U32(e.State); w.Guid(e.Folder); w.U64(e.Modified); w.U64(e.Extra); w.U64(e.Size);
        }
        return w.ToArray();
    }
}

// container.N: the files of one generation of a container (name up to 64 UTF-16 characters, then its GUID twice).
public sealed record WgsFile(string Name, Guid Id)
{
    public string FileName => Id.ToString("N").ToUpperInvariant();
}

public static class WgsContainer
{
    public const uint KnownVersion = 4;
    private const int NameBytes = 128, EntryBytes = NameBytes + 32;

    public static IReadOnlyList<WgsFile> Read(byte[] data)
    {
        if (data.Length < 8) throw new InvalidDataException("container file too short");
        var version = BitConverter.ToUInt32(data, 0); var count = BitConverter.ToUInt32(data, 4);
        if (version != KnownVersion || data.Length != 8 + (long)count * EntryBytes) throw new InvalidDataException("container file layout");
        var files = new List<WgsFile>((int)count);
        for (var i = 0; i < count; i++)
        {
            var at = 8 + i * EntryBytes;
            var name = Encoding.Unicode.GetString(data, at, NameBytes).TrimEnd('\0');
            files.Add(new(name, new Guid(data.AsSpan(at + NameBytes, 16))));
        }
        return files;
    }

    public static byte[] Write(IReadOnlyList<WgsFile> files)
    {
        var data = new byte[8 + files.Count * EntryBytes];
        BitConverter.TryWriteBytes(data.AsSpan(0), KnownVersion);
        BitConverter.TryWriteBytes(data.AsSpan(4), (uint)files.Count);
        for (var i = 0; i < files.Count; i++)
        {
            var at = 8 + i * EntryBytes;
            var name = Encoding.Unicode.GetBytes(files[i].Name);
            if (name.Length > NameBytes) throw new InvalidDataException("file name too long");
            name.CopyTo(data, at);
            files[i].Id.TryWriteBytes(data.AsSpan(at + NameBytes, 16));
            files[i].Id.TryWriteBytes(data.AsSpan(at + NameBytes + 16, 16));
        }
        return data;
    }
}

// Where an Xbox game keeps its saves on this PC. The folder of the Xbox account that played last is the one in use,
// whatever account made the backup.
public static partial class XboxSaveFolders
{
    [GeneratedRegex("^[0-9A-Fa-f]{16}_[0-9A-Fa-f]{32}$")]
    private static partial Regex UserFolder();
    public static bool IsUserFolder(string name) => UserFolder().IsMatch(name);

    // identity = the game's package name ("WarnerBros.Interactive.PHX"); the folder is "<identity>_<publisher hash>".
    public static string? Find(string? localAppData, string identity)
    {
        if (string.IsNullOrEmpty(localAppData) || identity.Length == 0 || identity.IndexOfAny(['\\', '/', '*', '?']) >= 0) return null;
        try
        {
            var packages = Path.Combine(localAppData, "Packages");
            if (!Directory.Exists(packages)) return null;
            var best = (Path: (string?)null, When: DateTime.MinValue);
            foreach (var package in Directory.EnumerateDirectories(packages, identity + "_*"))
            {
                var wgs = Path.Combine(package, "SystemAppData", "wgs");
                if (!Directory.Exists(wgs)) continue;
                foreach (var user in Directory.EnumerateDirectories(wgs).Where(d => IsUserFolder(Path.GetFileName(d))))
                {
                    var index = Path.Combine(user, "containers.index");
                    if (File.Exists(index) && File.GetLastWriteTimeUtc(index) > best.When) best = (user, File.GetLastWriteTimeUtc(index));
                }
            }
            return best.Path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
    }
}

// One save of a game, independent of the store: its name ("HL-00-00") and its files (name inside the save, path on disk).
public sealed record SaveSlot(string Name, IReadOnlyList<(string Name, string Path)> Files);

// Reads the saves out of an Xbox save folder (or a backup of one) and writes saves into one.
public static class XboxSaveWriter
{
    // Every container that has files in its current generation. Empty ones (deleted saves) are left out.
    public static IReadOnlyList<SaveSlot> ReadSlots(string userFolder)
    {
        var index = WgsIndex.Read(File.ReadAllBytes(Path.Combine(userFolder, "containers.index")));
        var slots = new List<SaveSlot>();
        foreach (var e in index.Entries)
        {
            var container = SaveVault.Inside(userFolder, e.FolderName + "/" + e.ContainerFile);
            if (container is null || !File.Exists(container)) continue;
            var files = WgsContainer.Read(File.ReadAllBytes(container));
            var list = new List<(string, string)>();
            foreach (var f in files)
                if (SaveVault.Inside(userFolder, e.FolderName + "/" + f.FileName) is { } p && File.Exists(p)) list.Add((f.Name, p));
                else { list.Clear(); break; } // a generation with a file missing is not a whole save
            if (list.Count > 0) slots.Add(new(e.Name, list));
        }
        return slots;
    }

    public static string IndexHash(string userFolder) => SaveVault.HashFile(Path.Combine(userFolder, "containers.index"));

    // Writes, into `staging`, the files that make `slots` the newest generation of the saves in `userFolder` (the folder in
    // use on this PC): containers.index (rewritten) and, per save, <FOLDER>\container.N and its files. Saves the game has
    // and the backup does not are left as they are.
    public static void Write(IReadOnlyList<SaveSlot> slots, string userFolder, string staging, DateTime nowUtc)
    {
        var index = WgsIndex.Read(File.ReadAllBytes(Path.Combine(userFolder, "containers.index")));
        var entries = index.Entries.ToList();
        var time = (ulong)nowUtc.ToFileTimeUtc();
        foreach (var slot in slots)
        {
            if (slot.Name.Length is 0 or > 64 || slot.Files.Count == 0) continue;
            var at = entries.FindIndex(e => string.Equals(e.Name, slot.Name, StringComparison.Ordinal));
            WgsEntry entry;
            if (at >= 0) entry = entries[at];
            else
            {
                var etag = "\"0x" + nowUtc.Ticks.ToString("X", System.Globalization.CultureInfo.InvariantCulture) + "\"";
                entry = new(slot.Name, slot.Name, etag, 0, entries.FirstOrDefault()?.State ?? 1, Guid.NewGuid(), time, 0, 0);
            }
            var number = NextNumber(entry, userFolder);
            var files = new List<WgsFile>();
            long size = 0;
            foreach (var (name, path) in slot.Files)
            {
                var file = new WgsFile(name, Guid.NewGuid());
                var target = Path.Combine(staging, entry.FolderName, file.FileName);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(path, target);
                size += new FileInfo(target).Length;
                files.Add(file);
            }
            File.WriteAllBytes(Path.Combine(staging, entry.FolderName, "container." + number), WgsContainer.Write(files));
            entry = entry with { Number = number, Modified = time, Extra = 0, Size = (ulong)size };
            if (at >= 0) entries[at] = entry; else entries.Add(entry);
        }
        Directory.CreateDirectory(staging);
        File.WriteAllBytes(Path.Combine(staging, "containers.index"), (index with { Modified = time, Entries = entries }).Write());
    }

    // The next generation number (1–255, like the game), never one whose file is already in the folder.
    private static byte NextNumber(WgsEntry entry, string userFolder)
    {
        var n = (int)entry.Number;
        for (var i = 0; i < 255; i++)
        {
            n = n % 255 + 1;
            if (!File.Exists(Path.Combine(userFolder, entry.FolderName, "container." + n))) return (byte)n;
        }
        throw new InvalidDataException("no free container number");
    }
}

internal sealed class WgsReader(byte[] data)
{
    private int at;
    public bool AtEnd => at == data.Length;
    private ReadOnlySpan<byte> Take(int n)
    {
        if (n < 0 || at + n > data.Length) throw new InvalidDataException("containers.index is cut short");
        var s = data.AsSpan(at, n); at += n; return s;
    }
    public byte Byte() => Take(1)[0];
    public uint U32() => BitConverter.ToUInt32(Take(4));
    public ulong U64() => BitConverter.ToUInt64(Take(8));
    public Guid Guid() => new(Take(16));
    public string Str()
    {
        var n = U32();
        if (n > 4096) throw new InvalidDataException("containers.index string");
        return Encoding.Unicode.GetString(Take((int)n * 2));
    }
}

internal sealed class WgsWriter
{
    private readonly MemoryStream s = new();
    public void Byte(byte v) => s.WriteByte(v);
    public void U32(uint v) => s.Write(BitConverter.GetBytes(v));
    public void U64(ulong v) => s.Write(BitConverter.GetBytes(v));
    public void Guid(Guid v) => s.Write(v.ToByteArray());
    public void Str(string v) { U32((uint)v.Length); s.Write(Encoding.Unicode.GetBytes(v)); }
    public byte[] ToArray() => s.ToArray();
}
