using System.Diagnostics;
using System.Runtime.Versioning;
using Lotus.Core.Optimization;
using Microsoft.Win32;

namespace Lotus.Infrastructure.Optimization;

// Reads the MMCSS values without administrator; writes them through Lotus itself started elevated with fixed arguments
// ("--game-priority-set <0..100|-> <High|Medium|Low|->"), so only these two values can ever be written.
[SupportedOSPlatform("windows")]
public sealed class WindowsGamePriorityRegistry(Func<string[], int>? elevatedRunner = null) : IGamePriorityRegistry
{
    public const string ProfileKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile";
    public const string GamesKey = ProfileKey + @"\Tasks\Games";

    public GamePriorityValues Read()
    {
        using var profile = Registry.LocalMachine.OpenSubKey(ProfileKey, writable: false);
        using var games = Registry.LocalMachine.OpenSubKey(GamesKey, writable: false);
        return new(profile?.GetValue("SystemResponsiveness") is int r ? r : null, games?.GetValue("Scheduling Category") as string);
    }

    public bool Write(GamePriorityValues values)
    {
        string[] args = ["--game-priority-set", values.Responsiveness?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "-", values.Category ?? "-"];
        return (elevatedRunner ?? RunElevated)(args) == 0;
    }

    private static int RunElevated(string[] args)
    {
        var info = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" };
        foreach (var a in args) info.ArgumentList.Add(a);
        try { using var p = Process.Start(info)!; p.WaitForExit(); return p.ExitCode; }
        catch (System.ComponentModel.Win32Exception) { return 1223; } // administrator prompt declined
    }
}

// Elevated side. Validates the arguments against the same rules as the action; anything else exits without writing.
[SupportedOSPlatform("windows")]
public static class GamePriorityElevatedHelper
{
    public static int? TryRun(string[] args)
    {
        var i = Array.IndexOf(args, "--game-priority-set");
        if (i < 0) return null;
        if (i + 2 >= args.Length || GamePriorityAction.Decode(args[i + 1] + ";" + args[i + 2]) is not { } v) return 3;
        try
        {
            using var profile = Registry.LocalMachine.CreateSubKey(WindowsGamePriorityRegistry.ProfileKey, writable: true);
            using var games = Registry.LocalMachine.CreateSubKey(WindowsGamePriorityRegistry.GamesKey, writable: true);
            if (v.Responsiveness is { } r) profile.SetValue("SystemResponsiveness", r, RegistryValueKind.DWord);
            else profile.DeleteValue("SystemResponsiveness", throwOnMissingValue: false);
            if (v.Category is { } c) games.SetValue("Scheduling Category", c, RegistryValueKind.String);
            else games.DeleteValue("Scheduling Category", throwOnMissingValue: false);
            return 0;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException) { return 5; }
    }
}
