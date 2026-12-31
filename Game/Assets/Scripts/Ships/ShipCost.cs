using System;
using System.Diagnostics;

namespace Together.Ships
{
    /// <summary>What the fights cost a frame, for the test: the time taken by each piece of them (nothing is measured unless a test asks).</summary>
    public static class ShipCost
    {
        public enum Of { Guns, Folk, Harm, Sea, Draw } public static bool On; static readonly double[] _now = new double[5], _sum = new double[5], _worst = new double[5]; static long _bytes, _allocated; static int _frames; static readonly double Ms = 1000.0 / Stopwatch.Frequency;
        static bool _no; static long Had() { if (_no) return 0; try { return GC.GetAllocatedBytesForCurrentThread(); } catch (Exception) { _no = true; return 0; } }      // (not every build can say)
        public readonly struct Span : IDisposable
        {
            readonly int _what; readonly long _from, _had; public Span(Of what) { _what = On ? (int)what : -1; _from = On ? Stopwatch.GetTimestamp() : 0; _had = On ? Had() : 0; }
            public void Dispose() { if (_what < 0) return; double ms = (Stopwatch.GetTimestamp() - _from) * Ms; _now[_what] += ms; if (_what == (int)Of.Folk) _now[(int)Of.Guns] -= ms; else _bytes += Had() - _had; }      // (the crew is seen to inside the guns' turn: theirs is counted apart)
        }
        public static Span Took(Of what) => new Span(what);
        public static void Begin() { On = true; _frames = 0; _bytes = _allocated = 0; Array.Clear(_now, 0, 5); Array.Clear(_sum, 0, 5); Array.Clear(_worst, 0, 5); }
        /// <summary>Once a frame, by whoever measures.</summary>
        public static void Frame() { _frames++; _allocated += _bytes; _bytes = 0; for (int i = 0; i < 5; i++) { _sum[i] += _now[i]; _worst[i] = Math.Max(_worst[i], _now[i]); _now[i] = 0; } }
        public static double Total { get { double t = 0; foreach (double s in _sum) t += s; return _frames > 0 ? t / _frames : 0; } }
        public static string End() { On = false; string s = ""; for (int i = 0; i < 5; i++) s += $"{((Of)i).ToString().ToLowerInvariant()} {(_frames > 0 ? _sum[i] / _frames : 0):0.000} (worst {_worst[i]:0.00}), "; return $"{s}all {Total:0.000} ms a frame, {(_frames > 0 ? _allocated / _frames : 0)} bytes a frame"; }
    }
}
