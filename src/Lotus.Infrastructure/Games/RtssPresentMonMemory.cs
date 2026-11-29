using System.IO.MemoryMappedFiles;
using System.Runtime.Versioning;

namespace Lotus.Infrastructure.Games;

// PC latency for the "Janela Lotus" style, read (never written) from RivaTuner's PresentMon provider (SDK PMDPSharedMemory.h).
// The Lotus console puts it in the click-to-photon field (RtssLatencyConsole). Any layout other than the SDK's = no reading.
[SupportedOSPlatform("windows")]
public static class RtssPresentMonMemory
{
    private const uint Signature = 0x504D4450; // 'PMDP'
    private const uint EntrySize = 488; private const int ProcessAt = 260, QpcAt = 352, ClickAt = 480; // PMDP_FRAME_DATA, MSVC default packing
    // RivaTuner 7.3.7 writes version 2.0 with this same entry size, and its newest frame was 1.6 to 2.2 s old (overlay test, 28/11/2026).
    public const double FreshMs = 5000;
    public static double? PcLatencyMs(int pid, string mapName = "PMDPSharedMemory", long? nowQpc = null)
    {
        try
        {
            using var map = MemoryMappedFile.OpenExisting(mapName, MemoryMappedFileRights.Read);
            using var view = map.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
            if (view.ReadUInt32(0) != Signature || view.ReadUInt32(4) >> 16 is not (1 or 2) || view.ReadUInt32(8) != EntrySize) return null;
            uint offset = view.ReadUInt32(12), size = view.ReadUInt32(16), count = view.ReadUInt32(20), pos = view.ReadUInt32(24);
            if (size is 0 or > 65536 || (size & (size - 1)) != 0 || count == 0 || offset + (long)size * EntrySize > view.Capacity) return null;
            long at = offset + ((pos - 1) & (size - 1)) * (long)EntrySize; // the newest frame
            if (view.ReadInt32(at + ProcessAt) != pid) return null;
            var age = ((nowQpc ?? System.Diagnostics.Stopwatch.GetTimestamp()) - view.ReadInt64(at + QpcAt)) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            var ms = view.ReadDouble(at + ClickAt);
            return age <= FreshMs && ms is > 0 and < 1000 ? ms : null;
        }
        catch (Exception ex) when (ex is FileNotFoundException or UnauthorizedAccessException or IOException or ArgumentException) { return null; }
    }
}