using System;
using System.Collections.Generic;
using System.Globalization;

namespace Lotus.LatencyConsole
{
    // Rewrites PresentMon's CSV so RivaTuner can show the PC Latency the way the NVIDIA App counts it. RivaTuner 7.3.7 parses
    // "MsPCLatency" and throws it away ("reserved for future" in its SDK), but shows "MsClickToPhotonLatency": the value travels under that name.
    // The NVIDIA App reads one game frame more than PresentMon's PC latency. Measured side by side in Wukong on 28/11/2026, two limiters:
    // +13.5 ms at 75 FPS, +16.6 at 60, +20.0 at 50, +22.9 at 45, +24.5 at 40, +33.8 at 30. So the value is the mean PC latency plus the mean time
    // between frame starts, both over the last three seconds (of 1, 2 and 3 s, the window closest to the NVIDIA App in 55 readings). With frame generation it reads PresentMon's value as it is (same game and day, DLSS frame
    // generation: 98.4 against 97.8 ms at first, 91.1 against 91.5 at 74.97 FPS): then some presents have no frame start of their own, seen over
    // three seconds. No reading, or no frame time without generation = "NA", never a made-up number.
    public sealed class LatencyColumns
    {
        public const string Source = "MsPCLatency", Frame = "MsBetweenSimulationStart", Target = "MsClickToPhotonLatency", Parked = "MsMouseClickToPhoton";
        public const double WindowMs = 3000, GeneratedWindowMs = 3000, GeneratedShare = 0.05;
        private readonly Window latency = new Window(), frame = new Window();
        private readonly Queue<KeyValuePair<double, bool>> presents = new Queue<KeyValuePair<double, bool>>();
        private int generated;
        private int at = -1, frameAt = -1;

        public string Convert(string line, double nowMs)
        {
            if (line.StartsWith("Application,", StringComparison.OrdinalIgnoreCase)) return Header(line);
            if (at < 0) return line;
            var cells = line.Split(',');
            if (cells.Length <= Math.Max(at, frameAt)) return line; // a warning, not a frame
            latency.Add(cells[at], nowMs); if (frameAt >= 0) { frame.Add(cells[frameAt], nowMs); Count(cells[frameAt], nowMs); }
            var fg = Generating;
            cells[at] = latency.Empty || (!fg && frame.Empty) ? "NA" : (latency.Mean + (fg ? 0 : frame.Mean)).ToString("0.0000", CultureInfo.InvariantCulture);
            return string.Join(",", cells);
        }

        private bool Generating { get { return presents.Count > 0 && generated >= GeneratedShare * presents.Count && presents.Count >= 20; } }
        private void Count(string cell, double nowMs)
        {
            double ms; var none = !double.TryParse(cell, NumberStyles.Float, CultureInfo.InvariantCulture, out ms); // a present without a frame start of its own
            presents.Enqueue(new KeyValuePair<double, bool>(nowMs, none)); if (none) generated++;
            while (presents.Count > 0 && nowMs - presents.Peek().Key > GeneratedWindowMs) if (presents.Dequeue().Value) generated--;
        }

        private string Header(string line)
        {
            latency.Clear(); frame.Clear(); presents.Clear(); generated = 0;
            var names = line.Split(',');
            at = Array.FindIndex(names, n => n.Trim().Equals(Source, StringComparison.OrdinalIgnoreCase));
            frameAt = Array.FindIndex(names, n => n.Trim().Equals(Frame, StringComparison.OrdinalIgnoreCase));
            if (at < 0) return line;
            for (var i = 0; i < names.Length; i++)
                if (names[i].Trim().Equals(Target, StringComparison.OrdinalIgnoreCase)) names[i] = Parked; // the real click column, if any, must not compete
            names[at] = Target;
            return string.Join(",", names);
        }

        private sealed class Window
        {
            private readonly Queue<KeyValuePair<double, double>> items = new Queue<KeyValuePair<double, double>>();
            private double sum;
            public bool Empty { get { return items.Count == 0; } }
            public double Mean { get { return sum / items.Count; } }
            public void Clear() { items.Clear(); sum = 0; }
            public void Add(string cell, double nowMs)
            {
                double ms;
                if (double.TryParse(cell, NumberStyles.Float, CultureInfo.InvariantCulture, out ms) && ms > 0 && ms < 1000) { items.Enqueue(new KeyValuePair<double, double>(nowMs, ms)); sum += ms; }
                while (items.Count > 0 && nowMs - items.Peek().Key > WindowMs) sum -= items.Dequeue().Value;
                if (items.Count == 0) sum = 0;
            }
        }
    }
}