using System.Diagnostics;
using System.Security.Cryptography;

namespace Lotus.Core.Games;

// What a manually added game looks like on disk, so it is still the same game after being moved, reinstalled or brought
// back on a formatted PC. Only names, sizes and the .exe's own description are read; nothing is ever changed.
//   Files = names inside the .exe's folder (two levels, sorted, joined with '|'); a string, so GameEntry keeps comparing by value
public sealed record GameFingerprint(string Exe, long Size, string Head, string Product, string Folder, string Files)
{
    private const int MaxNames = 300;
    // Written while playing, different on every PC.
    private static readonly string[] Volatile = [".log", ".tmp", ".dmp", ".sav", ".bak", ".old", ".lnk", ".url", ".ini", ".cfg", ".vdf"];
    // Names that many different games share: alone they say nothing.
    private static readonly HashSet<string> CommonFolders = new(StringComparer.OrdinalIgnoreCase)
        { "bin", "bin32", "bin64", "binaries", "win32", "win64", "wingdk", "x64", "x86", "x86_64", "windows", "release", "shipping", "retail", "game", "games", "app", "build", "dist", "system", "program", "jogo", "jogos", "downloads", "desktop", "documents" };
    private static readonly HashSet<string> CommonExes = new(StringComparer.OrdinalIgnoreCase)
        { "game.exe", "start.exe", "play.exe", "launch.exe", "launcher.exe", "main.exe", "app.exe", "run.exe", "nw.exe", "jogo.exe", "client.exe", "application.exe", "win64.exe", "x64.exe" };

    public static GameFingerprint? Read(string exePath)
    {
        try
        {
            var exe = new FileInfo(exePath);
            if (!exe.Exists || exe.Directory is not { } dir) return null;
            string head;
            using (var s = new FileStream(exe.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                var buffer = new byte[Math.Min(exe.Length, 1 << 20)]; // the first MB is enough next to the size
                s.ReadExactly(buffer);
                head = Convert.ToHexString(SHA256.HashData(buffer))[..16];
            }
            var info = FileVersionInfo.GetVersionInfo(exe.FullName);
            return new(exe.Name, exe.Length, head, $"{info.CompanyName?.Trim()}/{info.ProductName?.Trim()}".Trim('/'), FolderName(exe.FullName), string.Join('|', Names(dir, exe.Name)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException) { return null; }
    }

    private static IEnumerable<string> Names(DirectoryInfo dir, string exe)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 1, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        return dir.EnumerateFileSystemInfos("*", options)
            .Where(e => !Volatile.Contains(e.Extension, StringComparer.OrdinalIgnoreCase) && !e.Name.Equals(exe, StringComparison.OrdinalIgnoreCase))
            .Take(5000).Select(e => Path.GetRelativePath(dir.FullName, e.FullName).Replace('\\', '/').ToLowerInvariant())
            .OrderBy(n => n.Count(c => c == '/')).ThenBy(n => n, StringComparer.Ordinal).Take(MaxNames).ToList();
    }

    // The folder that names the game: "…\Stellar Blade\Binaries\Win64\SB.exe" → "Stellar Blade"; "" when none does.
    public static string FolderName(string exePath)
    {
        var parts = exePath.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);
        for (var i = parts.Length - 2; i > 0; i--) if (!CommonFolders.Contains(parts[i])) return parts[i];
        return "";
    }

    // The same game in another place. The .exe's name must match; then either it is the very same file, or the files
    // around it are mostly the same (a game update changes the .exe, not the whole folder).
    public bool Matches(GameFingerprint other)
    {
        if (!Exe.Equals(other.Exe, StringComparison.OrdinalIgnoreCase)) return false;
        if (Product.Length > 0 && other.Product.Length > 0 && Product != other.Product) return false;
        // "Game.exe" of two games made with the same engine can be identical, folder and all: the folder's name decides.
        if (CommonExes.Contains(Exe) && (Folder.Length == 0 || !Folder.Equals(other.Folder, StringComparison.OrdinalIgnoreCase))) return false;
        var mine = Files.Split('|', StringSplitOptions.RemoveEmptyEntries).ToHashSet(); var theirs = other.Files.Split('|', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        var all = mine.Union(theirs).Count();
        var alike = all == 0 ? 0 : mine.Intersect(theirs).Count() / (double)all;
        if (Size == other.Size && Head == other.Head) return alike >= 0.3 || mine.Count < 3 || theirs.Count < 3;
        return all >= 3 && alike >= (Product.Length > 0 && Product == other.Product ? 0.3 : 0.6);
    }

    // For games added before fingerprints existed: only the old path is known. Same .exe inside a folder of the same name.
    public bool MatchesPath(string oldPath) =>
        Exe.Equals(oldPath.Split('\\', '/')[^1], StringComparison.OrdinalIgnoreCase) && Folder.Length > 0
        && Folder.Equals(FolderName(oldPath), StringComparison.OrdinalIgnoreCase);
}
