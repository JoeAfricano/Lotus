using System.Runtime.InteropServices;

namespace Lotus.Infrastructure.Games;

// The game's own volume (its audio sessions in the Windows mixer), so going into and out of the game does not cut the
// sound at once: it fades. Only the level Windows keeps for those processes is touched, never the PC's volume, and every
// path puts the level the player had back (Restore). Nothing stays running: a ramp is a few steps and ends.
public sealed class GameAudio
{
    private readonly List<(ISimpleAudioVolume Volume, float Original)> sessions = [];

    private GameAudio() { }

    // The sessions of these processes on every active output, with the level each one has now. Empty when the game has
    // no sound open (or Windows refuses): then every call does nothing.
    public static GameAudio Of(IEnumerable<int> pids)
    {
        var audio = new GameAudio();
        var wanted = pids.Where(p => p > 0).ToHashSet();
        if (wanted.Count == 0) return audio;
        try
        {
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            if (enumerator.EnumAudioEndpoints(0 /* render */, 1 /* active */, out var devices) != 0) return audio;
            devices.GetCount(out var count);
            for (uint d = 0; d < count; d++)
            {
                if (devices.Item(d, out var device) != 0) continue;
                var iid = typeof(IAudioSessionManager2).GUID;
                if (device.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out var managerObject) != 0) continue;
                var manager = (IAudioSessionManager2)managerObject;
                if (manager.GetSessionEnumerator(out var list) != 0) continue;
                list.GetCount(out var n);
                for (var i = 0; i < n; i++)
                {
                    if (list.GetSession(i, out var control) != 0) continue;
                    if (control.GetProcessId(out var pid) != 0 || !wanted.Contains((int)pid)) continue;
                    if (control is ISimpleAudioVolume volume && volume.GetMasterVolume(out var level) == 0)
                        audio.sessions.Add((volume, level));
                }
            }
        }
        catch (Exception ex) { Serilog.Log.Debug(ex, "Game audio: sessions"); }
        return audio;
    }

    public bool Any => sessions.Count > 0;

    // A share (0 to 1) of the level each session had.
    public void Set(float share)
    {
        var context = Guid.Empty;
        foreach (var (volume, original) in sessions)
            try { volume.SetMasterVolume(Math.Clamp(original * share, 0f, 1f), ref context); }
            catch (Exception ex) { Serilog.Log.Debug(ex, "Game audio: set"); }
    }

    public void Restore() => Set(1f);

    // From one share to another over a time, in small steps (eased).
    public async Task RampAsync(float from, float to, int milliseconds)
    {
        if (!Any) return;
        const int steps = 16;
        for (var i = 1; i <= steps; i++)
        {
            var t = i / (float)steps;
            var eased = 1 - (1 - t) * (1 - t);
            Set(from + (to - from) * eased);
            await Task.Delay(Math.Max(1, milliseconds / steps)).ConfigureAwait(false);
        }
    }

    // ---------------- Core Audio ----------------
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorComObject;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
        // (the other methods are never called)
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int Item(uint index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionManager2
    {
        [PreserveSig] int GetAudioSessionControl(IntPtr sessionGuid, int flags, out IntPtr control);
        [PreserveSig] int GetSimpleAudioVolume(IntPtr sessionGuid, int flags, out IntPtr volume);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetSession(int index, out IAudioSessionControl2 session);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionControl2
    {
        // IAudioSessionControl
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName(out IntPtr name);
        [PreserveSig] int SetDisplayName(IntPtr name, IntPtr context);
        [PreserveSig] int GetIconPath(out IntPtr path);
        [PreserveSig] int SetIconPath(IntPtr path, IntPtr context);
        [PreserveSig] int GetGroupingParam(out Guid grouping);
        [PreserveSig] int SetGroupingParam(IntPtr grouping, IntPtr context);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr client);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr client);
        // IAudioSessionControl2
        [PreserveSig] int GetSessionIdentifier(out IntPtr id);
        [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr id);
        [PreserveSig] int GetProcessId(out uint pid);
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISimpleAudioVolume
    {
        [PreserveSig] int SetMasterVolume(float level, ref Guid context);
        [PreserveSig] int GetMasterVolume(out float level);
    }
}
