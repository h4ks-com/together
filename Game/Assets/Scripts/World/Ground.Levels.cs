using System;
using System.IO;
using System.Threading.Tasks;
using Together.Town;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// How far each piece of ground strays from the true half-metre one, and how low and high it reaches: what decides which
    /// pieces are shown (Ground.Split). Worked out exactly, from every height under a piece (the two are flat between them),
    /// in blocks of 256 by 256 squares: a piece of up to a block's size from its own squares, a larger one as the worst of
    /// its blocks. For the big land that is 420 million heights, so it is worked out once, when the land is made
    /// (-tg-landbake: Art/world/bake_levels.sh), and kept beside it (Resources/World/levels); the island's blocks are worked out when
    /// the game starts, and again wherever something is built. Kept ones that are of another land than this are not used.
    /// </summary>
    public partial class Ground
    {
        const int BlockN = 256, Low = 3;      // (a block is one piece at level 3)
        const int KeptPer = 64 * 2 + 16 + 4 + 1 + 3, KeptHead = 16;      // numbers kept for a block: its 64 smallest pieces' lows and highs, then how far the 16, 4 and 1 larger ones stray, then its part of the three largest levels'

        static Lev[] Shapes(GroundField F)
        {
            var lev = new Lev[Lmax + 1]; int blocks = BlocksOf(F.W) * BlocksOf(F.H);
            for (int L = 0; L <= Lmax; L++)
            {
                int span = Cells << L;
                var l = lev[L] = new Lev { span = span, na = Mathf.Max(1, Mathf.CeilToInt((F.W - 1) / (float)span)), nb = Mathf.Max(1, Mathf.CeilToInt((F.H - 1) / (float)span)) };
                l.err = new float[l.na * l.nb]; l.lo = new float[l.na * l.nb]; l.hi = new float[l.na * l.nb]; if (L > Low) l.part = new float[blocks];
            }
            return lev;
        }
        static int BlocksOf(int samples) => Mathf.Max(1, Mathf.CeilToInt((samples - 1) / (float)BlockN));

        static Lev[] Levels(W w)
        {
            var lev = Shapes(w.F); int na = BlocksOf(w.F.W), nb = BlocksOf(w.F.H);
            if (w.Big == null) { Parallel.For(0, na * nb, k => Block(w, w.F, lev, k % na, k / na)); Gather(lev); return lev; }
            var kept = _kept; bool good = kept != null && kept.Length == KeptHead + na * nb * KeptPer * 2 && BitConverter.ToUInt32(kept, 0) == KeptMark && BitConverter.ToUInt32(kept, 4) == BigLand.Stamp;
            if (!good) Debug.LogWarning($"[Ground] how far the big land's pieces stray is {(kept == null ? "not kept" : "kept for another land")} ({(kept == null ? 0 : BitConverter.ToUInt32(kept, 4)):x8}, this one is {BigLand.Stamp:x8}): worked out now, which takes a while");
            var sw = System.Diagnostics.Stopwatch.StartNew(); var isle = w.Big.IsleRect; int mine = 0;
            Parallel.For(0, na * nb, k =>
            {
                int a = k % na, b = k / na; bool island = a * BlockN < isle.xMax && (a + 1) * BlockN > isle.xMin && b * BlockN < isle.yMax && (b + 1) * BlockN > isle.yMin;
                if (good && !island) Unpack(lev, a, b, kept, KeptHead + k * KeptPer * 2);
                else { Block(w, w.Big.Loose(a, b), lev, a, b); System.Threading.Interlocked.Increment(ref mine); }
            });
            Gather(lev); _kept = null;
            Debug.Log($"[Ground] how far the pieces stray: {mine} of {na * nb} blocks worked out, the rest as kept, in {sw.ElapsedMilliseconds} ms");
            return lev;
        }
        /// <summary>Again, over these samples.</summary>
        static void Levels(W w, RectInt r)
        {
            int na = BlocksOf(w.F.W), nb = BlocksOf(w.F.H), a0 = Mathf.Clamp(r.xMin / BlockN - (r.xMin % BlockN == 0 ? 1 : 0), 0, na - 1), a1 = Mathf.Clamp(r.xMax / BlockN, 0, na - 1), b0 = Mathf.Clamp(r.yMin / BlockN - (r.yMin % BlockN == 0 ? 1 : 0), 0, nb - 1), b1 = Mathf.Clamp(r.yMax / BlockN, 0, nb - 1), n = a1 - a0 + 1;
            Parallel.For(0, n * (b1 - b0 + 1), k => Block(w, w.F, w.lev, a0 + k % n, b0 + k / n));
            Gather(w.lev);
        }

        /// <summary>One block: everything about the pieces inside it, and its part of the larger ones over it.</summary>
        static void Block(W w, GroundField F, Lev[] lev, int ba, int bb)
        {
            int i0 = ba * BlockN, j0 = bb * BlockN, n = Math.Min(BlockN, F.W - 1 - i0), m = Math.Min(BlockN, F.H - 1 - j0); if (n <= 0 || m <= 0) return;
            var y = _block ??= new float[(BlockN + 1) * (BlockN + 1)]; const int R = BlockN + 1;
            for (int j = 0; j <= m; j++) for (int i = 0; i <= n; i++) y[j * R + i] = F.Get(i0 + i, j0 + j);
            // the smallest pieces: how low and high
            var l0 = lev[0];
            for (int b = 0; b * Cells < m; b++) for (int a = 0; a * Cells < n; a++)
            {
                float lo = float.MaxValue, hi = float.MinValue; int je = Math.Min(m, (b + 1) * Cells), ie = Math.Min(n, (a + 1) * Cells);
                for (int j = b * Cells; j <= je; j++) for (int i = a * Cells; i <= ie; i++) { float z = y[j * R + i]; if (z < lo) lo = z; if (z > hi) hi = z; }
                if (w.isle != null && CanalIn(w, i0 + a * Cells, j0 + b * Cells, Cells, Cells)) lo = Mathf.Min(lo, TownPlan.BedCut);
                int k = i0 / Cells + a + (j0 / Cells + b) * l0.na; l0.lo[k] = lo; l0.hi[k] = hi; l0.err[k] = 0;
            }
            // each larger square against the heights in it
            for (int L = 1; L <= Lmax; L++)
            {
                var l = lev[L]; int s = 1 << L; float worst = 0; int per = Cells;
                if (L <= Low) for (int b = 0; b * l.span < m; b++) for (int a = 0; a * l.span < n; a++) l.err[i0 / l.span + a + (j0 / l.span + b) * l.na] = 0;
                for (int cj = 0; cj + s <= m; cj += s) for (int ci = 0; ci + s <= n; ci += s)
                {
                    float A = y[cj * R + ci], B = y[cj * R + ci + s], C = y[(cj + s) * R + ci + s], D = y[(cj + s) * R + ci], err = 0, one = 1f / s;
                    for (int j = 0; j <= s; j++)
                    {
                        float fv = j * one; int row = (cj + j) * R + ci;
                        for (int i = 0; i <= s; i++)
                        {
                            float fu = i * one, z = fu >= fv ? A + (B - A) * fu + (C - B) * fv : A + (C - D) * fu + (D - A) * fv, d = z - y[row + i]; if (d < 0) d = -d; if (d > err) err = d;
                        }
                    }
                    if (L > Low) { if (err > worst) worst = err; }
                    else { int k = i0 / l.span + ci / s / per + (j0 / l.span + cj / s / per) * l.na; if (err > l.err[k]) l.err[k] = err; }
                }
                if (L > Low) l.part[ba + bb * BlocksOf(F.W)] = worst;
            }
        }
        [ThreadStatic] static float[] _block;

        /// <summary>The larger pieces from the smaller: how low and high each reaches, and the worst of the blocks under it.</summary>
        static void Gather(Lev[] lev)
        {
            for (int L = 1; L <= Lmax; L++)
            {
                var l = lev[L]; var f = lev[L - 1]; int nba = lev[Low].na, nbb = lev[Low].nb, many = 1 << Math.Max(0, L - Low);
                for (int b = 0; b < l.nb; b++) for (int a = 0; a < l.na; a++)
                {
                    float lo = float.MaxValue, hi = float.MinValue; for (int q = 0; q < 4; q++) { int ca = a * 2 + (q & 1), cb = b * 2 + (q >> 1); if (ca >= f.na || cb >= f.nb) continue; int c = ca + cb * f.na; if (f.lo[c] < lo) lo = f.lo[c]; if (f.hi[c] > hi) hi = f.hi[c]; }
                    int k = a + b * l.na; l.lo[k] = lo; l.hi[k] = hi; if (L <= Low) continue;
                    float e = 0; for (int q = b * many; q < Math.Min(nbb, (b + 1) * many); q++) for (int p = a * many; p < Math.Min(nba, (a + 1) * many); p++) if (l.part[p + q * nba] > e) e = l.part[p + q * nba];
                    l.err[k] = e;
                }
            }
        }

        // ------------------------------------------------------------------ kept beside the land

        const uint KeptMark = 0x32564c54;      // "TLV2"
        static byte[] _kept;
        /// <summary>The kept ones read (on the main thread, before the island's ground is taken).</summary>
        public static void LoadKept() { if (!BigLand.There) return; var t = Resources.Load<TextAsset>("World/levels"); if (t != null) { _kept = t.bytes; Resources.UnloadAsset(t); } }

        /// <summary>For the build: which land the kept ones are of (0: there are none). If it isn't BigLand.Stamp every game works
        /// them all out again each time it starts: twenty seconds and more on every core, with the game standing still.</summary>
        public static uint KeptLand { get { var t = Resources.Load<TextAsset>("World/levels"); var b = t != null ? t.bytes : null; return b == null || b.Length < KeptHead || BitConverter.ToUInt32(b, 0) != KeptMark ? 0 : BitConverter.ToUInt32(b, 4); } }

        // (lows rounded down and highs up to 2 cm, errors up to a millimetre: never less than they are)
        static ushort Down(float y) => (ushort)Mathf.Clamp(Mathf.FloorToInt((y + 80f) / 0.02f), 0, 65535);
        static ushort Up(float y) => (ushort)Mathf.Clamp(Mathf.CeilToInt((y + 80f) / 0.02f), 0, 65535);
        static ushort Mm(float e) => (ushort)Mathf.Clamp(Mathf.CeilToInt(e * 1000f), 0, 65535);
        static void Unpack(Lev[] lev, int ba, int bb, byte[] from, int at)
        {
            ushort Next() { var v = (ushort)(from[at] | from[at + 1] << 8); at += 2; return v; }
            var l0 = lev[0]; for (int b = 0; b < 8; b++) for (int a = 0; a < 8; a++) { int k = ba * 8 + a + (bb * 8 + b) * l0.na; l0.lo[k] = Next() * 0.02f - 80f; l0.hi[k] = Next() * 0.02f - 80f; }
            for (int L = 1; L <= Low; L++) { var l = lev[L]; int n = 8 >> L; for (int b = 0; b < n; b++) for (int a = 0; a < n; a++) l.err[ba * n + a + (bb * n + b) * l.na] = Next() * 0.001f; }
            for (int L = Low + 1; L <= Lmax; L++) lev[L].part[ba + bb * lev[Low].na] = Next() * 0.001f;
        }
        /// <summary>The whole land's worked out and written to a file, for the build after this one (Town/LandBake.cs).</summary>
        public static string Keep(string file)
        {
            var w = _w; if (w == null || w.Big == null) return "no big land"; int na = BlocksOf(w.F.W), nb = BlocksOf(w.F.H); var lev = Shapes(w.F); var sw = System.Diagnostics.Stopwatch.StartNew();
            Parallel.For(0, na * nb, k => Block(w, w.Big.Loose(k % na, k / na), lev, k % na, k / na)); Gather(lev);
            var o = new byte[KeptHead + na * nb * KeptPer * 2]; BitConverter.GetBytes(KeptMark).CopyTo(o, 0); BitConverter.GetBytes(BigLand.Stamp).CopyTo(o, 4); BitConverter.GetBytes(na).CopyTo(o, 8); BitConverter.GetBytes(nb).CopyTo(o, 12);
            for (int k = 0; k < na * nb; k++)
            {
                int ba = k % na, bb = k / na, at = KeptHead + k * KeptPer * 2; void Put(ushort v) { o[at++] = (byte)v; o[at++] = (byte)(v >> 8); }
                var l0 = lev[0]; for (int b = 0; b < 8; b++) for (int a = 0; a < 8; a++) { int q = ba * 8 + a + (bb * 8 + b) * l0.na; Put(Down(l0.lo[q])); Put(Up(l0.hi[q])); }
                for (int L = 1; L <= Low; L++) { var l = lev[L]; int n = 8 >> L; for (int b = 0; b < n; b++) for (int a = 0; a < n; a++) Put(Mm(l.err[ba * n + a + (bb * n + b) * l.na])); }
                for (int L = Low + 1; L <= Lmax; L++) Put(Mm(lev[L].part[ba + bb * lev[Low].na]));
            }
            File.WriteAllBytes(file, o);
            float Worst(int L) { float e = 0; foreach (var q in lev[L].err) e = Mathf.Max(e, q); return e; } float Mean(int L) { double e = 0; foreach (var q in lev[L].err) e += q; return (float)(e / lev[L].err.Length); }
            var said = new System.Text.StringBuilder(); for (int L = 1; L <= Lmax; L++) said.Append($"{(L > 1 ? ", " : "")}{GroundField.S * (1 << L)} m squares {Mean(L):0.00} m on average and {Worst(L):0.0} m at most");
            return $"{na * nb} blocks worked out in {sw.ElapsedMilliseconds / 1000f:0.0} s and written ({o.Length / 1024} KB, for land {BigLand.Stamp:x8}); pieces stray: {said}";
        }
        /// <summary>For the tests: what is kept about one block against what comes of working it out now (the most any number is short by, in metres).</summary>
        public static float KeptShort(int ba, int bb)
        {
            var w = _w; if (w == null || w.Big == null) return float.NaN; var lev = Shapes(w.F); Block(w, w.Big.Loose(ba, bb), lev, ba, bb); float bad = 0;
            for (int b = 0; b < 8; b++) for (int a = 0; a < 8; a++) { int q = ba * 8 + a + (bb * 8 + b) * lev[0].na; bad = Mathf.Max(bad, Mathf.Max(w.lev[0].lo[q] - lev[0].lo[q], lev[0].hi[q] - w.lev[0].hi[q])); }
            for (int L = 1; L <= Low; L++) { int n = 8 >> L; for (int b = 0; b < n; b++) for (int a = 0; a < n; a++) { int q = ba * n + a + (bb * n + b) * lev[L].na; bad = Mathf.Max(bad, lev[L].err[q] - w.lev[L].err[q]); } }
            for (int L = Low + 1; L <= Lmax; L++) { int q = ba + bb * lev[Low].na; bad = Mathf.Max(bad, lev[L].part[q] - w.lev[L].part[q]); }
            return bad;
        }
    }
}
