using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Lotus.LatencyConsole
{
    // RivaTuner's PresentMon provider starts this console (ConsolePath of PresentMonDataProvider.cfg) in place of its PresentMon 2.3.1,
    // which always writes MsPCLatency as "NA". It runs the official PresentMon 2.6.0 next to it with the same arguments plus PC latency
    // tracking, and passes the CSV on through LatencyColumns. One PresentMon, one session, no second prompt: RivaTuner is already elevated.
    internal static class Program
    {
        public const string Core = "PresentMon-2.6.0-LotusCore.exe";
        private static int Main()
        {
            var core = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Core); // the plugin folder, under Program Files: never a user folder
            if (!File.Exists(core)) return 2;
            var raw = Environment.CommandLine;
            var arguments = Arguments(raw);
            var stop = arguments.IndexOf("terminate_existing", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!stop) arguments += " --track_pc_latency --no_track_input";
            var info = new ProcessStartInfo(core, arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = !stop };
            using (var job = new KillWithParent())
            using (var child = Process.Start(info))
            {
                if (child == null) return 3;
                job.Add(child);
                if (!stop) Pump(child.StandardOutput, Console.OpenStandardOutput());
                child.WaitForExit();
                return child.ExitCode;
            }
        }

        private static void Pump(StreamReader from, Stream to)
        {
            var columns = new LatencyColumns(); var clock = Stopwatch.StartNew();
            string line;
            try
            {
                while ((line = from.ReadLine()) != null)
                {
                    var bytes = Encoding.ASCII.GetBytes(columns.Convert(line, clock.Elapsed.TotalMilliseconds) + "\r\n");
                    to.Write(bytes, 0, bytes.Length); to.Flush();
                }
            }
            catch (IOException) { Environment.Exit(4); } // RivaTuner closed its end: the job closes PresentMon with us
        }

        // Everything after the program name, untouched (quotes included).
        internal static string Arguments(string commandLine)
        {
            var c = commandLine.TrimStart();
            var end = c.StartsWith("\"", StringComparison.Ordinal) ? c.IndexOf('"', 1) + 1 : c.IndexOf(' ');
            return end <= 0 || end >= c.Length ? "" : c.Substring(end).Trim();
        }

        // PresentMon must not outlive this console when RivaTuner's plugins are killed.
        private sealed class KillWithParent : IDisposable
        {
            private readonly IntPtr handle = CreateJobObject(IntPtr.Zero, null);
            public KillWithParent()
            {
                var limits = new byte[144]; // JOBOBJECT_EXTENDED_LIMIT_INFORMATION (x64); LimitFlags at offset 16
                BitConverter.GetBytes(0x2000u).CopyTo(limits, 16); // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
                SetInformationJobObject(handle, 9, limits, (uint)limits.Length);
            }
            public void Add(Process p) { AssignProcessToJobObject(handle, p.Handle); }
            public void Dispose() { CloseHandle(handle); }
            [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateJobObject(IntPtr security, string? name);
            [DllImport("kernel32.dll")] private static extern bool SetInformationJobObject(IntPtr job, int kind, byte[] info, uint size);
            [DllImport("kernel32.dll")] private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
            [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        }
    }
}