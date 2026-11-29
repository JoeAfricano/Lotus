using System.IO.MemoryMappedFiles;
using Lotus.Infrastructure.Games;
using Xunit;

namespace Lotus.Tests;

// PC latency for the Lotus window overlay, read from RivaTuner's PresentMon provider memory (SDK PMDPSharedMemory.h).
public sealed class RtssPresentMonMemoryTests
{
    private readonly string name = "LotusTestPmdp" + Guid.NewGuid().ToString("N");
    private MemoryMappedFile Map(uint entry = 488, int pid = 7, double ms = 57.6, long qpc = 1000, uint count = 5, uint pos = 1, uint version = 0x00020000)
    {
        var map = MemoryMappedFile.CreateNew(name, 32 + 4 * 488); using var v = map.CreateViewAccessor();
        v.Write(0, 0x504D4450u); v.Write(4, version); v.Write(8, entry); v.Write(12, 32u); v.Write(16, 4u); v.Write(20, count); v.Write(24, pos);
        long at = 32 + ((pos - 1) & 3) * 488L; v.Write(at + 260, pid); v.Write(at + 352, qpc); v.Write(at + 480, ms);
        return map;
    }
    private double? Read(int pid = 7, long now = 1000) => RtssPresentMonMemory.PcLatencyMs(pid, name, now);

    [Fact] public void Reads_the_newest_frame() { using var m = Map(); Assert.Equal(57.6, Read()); }
    [Fact] public void The_newest_frame_can_be_the_last_of_the_ring() { using var m = Map(pos: 0); Assert.Equal(57.6, Read()); }
    [Fact] public void Another_game_has_no_reading() { using var m = Map(); Assert.Null(Read(pid: 8)); }
    [Fact] public void Zero_is_no_reading() { using var m = Map(ms: 0); Assert.Null(Read()); }
    [Fact] public void An_old_frame_is_no_reading() { using var m = Map(); Assert.Null(Read(now: 1000 + 6 * System.Diagnostics.Stopwatch.Frequency)); }
    [Fact] public void Another_layout_or_version_is_not_read() { using (var m = Map(entry: 496)) Assert.Null(Read()); using (var m = Map(version: 0x00030000)) Assert.Null(Read()); }
    [Fact] public void RivaTuners_usual_two_second_delay_still_counts() { using var m = Map(); Assert.Equal(57.6, Read(now: 1000 + 2 * System.Diagnostics.Stopwatch.Frequency)); }
    [Fact] public void An_empty_ring_or_no_provider_has_no_reading() { Assert.Null(Read()); using var m = Map(count: 0); Assert.Null(Read()); }
}