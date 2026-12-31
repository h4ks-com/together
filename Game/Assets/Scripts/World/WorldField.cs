using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// The whole land, every half metre: 20,480 by 20,480 squares, far too many to write down, so each height is worked
    /// out where it is asked for (BigLand), and always comes out the same. Inside the island's own rectangle the heights
    /// are the island's (DenseField, where the town's level ground, the canals' banks and the street are laid in, and the
    /// big land has already been joined to it: TownLand); it is one field, with one height at every spot.
    /// What has been worked out is kept for a while, only so as not to do it twice: a page is 128 m square, made by
    /// whichever thread needs it first; and every height that falls on the 8 m grid is kept from the start (those are all
    /// the far pieces of ground are made of).
    /// </summary>
    public sealed class WorldField : GroundField
    {
        public const int Page = 256, Edge = 4, Coarse = 16;      // squares in a page; heights kept beyond its edges (for which way is up there); squares in 8 m
        public const int Pages = (int)(BigLand.Size / S) / Page, CN = BigLand.N;
        public readonly DenseField Isle; public readonly int Di, Dj;      // the island's field, and where its first height is in this one
        readonly int _i1, _j1;
        readonly float[] _c = new float[CN * CN];

        public WorldField(DenseField isle) : base(BigLand.X0, BigLand.Z0, Pages * Page + 1, Pages * Page + 1)
        {
            Isle = isle; Di = Mathf.RoundToInt((isle.X0 - X0) / S); Dj = Mathf.RoundToInt((isle.Z0 - Z0) / S); _i1 = Di + isle.W - 1; _j1 = Dj + isle.H - 1;
            if (Di % Page != 0 || Dj % Page != 0 || (isle.W - 1) % (Page / 2) != 0 || (isle.H - 1) % (Page / 2) != 0) Debug.LogError("[Ground] the island does not lie on the big land's pages");
            BigLand.Warm();
            Parallel.For(0, CN, j => { var r = new BigLand.Reader(); for (int i = 0; i < CN; i++) if (!InIsle(i * Coarse, j * Coarse)) _c[j * CN + i] = r.At(X(i * Coarse), Z(j * Coarse)); });
            Nodes(new RectInt(Di, Dj, isle.W - 1, isle.H - 1));
        }

        public bool InIsle(int i, int j) => i >= Di && i <= _i1 && j >= Dj && j <= _j1;
        /// <summary>The island's rectangle in this field's samples.</summary>
        public RectInt IsleRect => new RectInt(Di, Dj, Isle.W - 1, Isle.H - 1);
        /// <summary>The part of some samples of this field that is the island's, in the island's own samples.</summary>
        public RectInt ToIsle(RectInt r) { int a = Mathf.Max(r.xMin, Di), b = Mathf.Min(r.xMax, _i1), c = Mathf.Max(r.yMin, Dj), d = Mathf.Min(r.yMax, _j1); return new RectInt(a - Di, c - Dj, b - a, d - c); }

        void Nodes(RectInt r)
        {
            int a0 = Mathf.CeilToInt(Mathf.Max(r.xMin, Di) / (float)Coarse), a1 = Mathf.Min(r.xMax, _i1) / Coarse, b0 = Mathf.CeilToInt(Mathf.Max(r.yMin, Dj) / (float)Coarse), b1 = Mathf.Min(r.yMax, _j1) / Coarse;
            for (int b = b0; b <= b1; b++) for (int a = a0; a <= a1; a++) _c[b * CN + a] = Isle.Get(a * Coarse - Di, b * Coarse - Dj);
        }
        /// <summary>The island's heights changed over these samples (of this field): what was kept of them read again.</summary>
        public void IsleChanged(RectInt r)
        {
            Nodes(r); Drop(r);
        }

        /// <summary>The big land's ground changed over these samples (a house of one of its towns was put up, moved or taken away).</summary>
        public void LandChanged(RectInt r)
        {
            int a0 = Mathf.CeilToInt(r.xMin / (float)Coarse), a1 = r.xMax / Coarse, b0 = Mathf.CeilToInt(r.yMin / (float)Coarse), b1 = r.yMax / Coarse; for (int b = b0; b <= b1; b++) for (int a = a0; a <= a1; a++) if (!InIsle(a * Coarse, b * Coarse)) _c[b * CN + a] = BigLand.At(X(a * Coarse), Z(b * Coarse)); Drop(r);
        }
        void Drop(RectInt r) { foreach (var kv in _pages) { int i0 = (kv.Key % Pages) * Page, j0 = (kv.Key / Pages) * Page; if (i0 - Edge <= r.xMax && i0 + Page + Edge >= r.xMin && j0 - Edge <= r.yMax && j0 + Page + Edge >= r.yMin) _pages.TryRemove(kv.Key, out _); } }

        public override float Get(int i, int j)
        {
            if (i >= Di && i <= _i1 && j >= Dj && j <= _j1) return Isle.Get(i - Di, j - Dj);
            i = i < 0 ? 0 : i >= W ? W - 1 : i; j = j < 0 ? 0 : j >= H ? H - 1 : j;
            if (((i | j) & (Coarse - 1)) == 0) return _c[(j / Coarse) * CN + i / Coarse];
            if (_pages.TryGetValue(Mathf.Min(j / Page, Pages - 1) * Pages + Mathf.Min(i / Page, Pages - 1), out var p) && p.IsValueCreated) return p.Value.Get(i, j);
            return BigLand.At(X(i), Z(j));
        }

        // ------------------------------------------------------------------ pages

        /// <summary>A page: its heights and a few beyond its edges; anywhere else, the whole field's.</summary>
        public sealed class Sheet : GroundField
        {
            public const int Side = Page + 1 + 2 * Edge;
            readonly WorldField _all; public readonly int i0, j0; readonly float[] _y; internal int used;
            internal Sheet(WorldField all, int a, int b) : base(all.X0, all.Z0, all.W, all.H)
            {
                _all = all; i0 = a * Page; j0 = b * Page; _y = new float[Side * Side]; var r = new BigLand.Reader();
                for (int l = 0; l < Side; l++)
                {
                    int j = Mathf.Clamp(j0 - Edge + l, 0, H - 1); float z = Z(j);
                    for (int k = 0; k < Side; k++) { int i = Mathf.Clamp(i0 - Edge + k, 0, W - 1); _y[l * Side + k] = all.InIsle(i, j) ? all.Isle.Get(i - all.Di, j - all.Dj) : r.At(X(i), z); }
                }
            }
            public override float Get(int i, int j)
            {
                int k = i - i0 + Edge, l = j - j0 + Edge;
                return k >= 0 && l >= 0 && k < Side && l < Side ? _y[l * Side + k] : _all.Get(i, j);
            }
        }
        readonly ConcurrentDictionary<int, Lazy<Sheet>> _pages = new ConcurrentDictionary<int, Lazy<Sheet>>();
        static int _tick;
        /// <summary>The page these squares are on (all of them on one page), made if it isn't yet: for any thread but the
        /// main one, which should ask Has first. Where the island is, the field itself (its heights are all written down).</summary>
        public GroundField Around(int i, int j)
        {
            int a = Mathf.Clamp(i / Page, 0, Pages - 1), b = Mathf.Clamp(j / Page, 0, Pages - 1);
            if (InIsle(a * Page, b * Page) && InIsle(a * Page + Page, b * Page + Page)) return this;
            var s = _pages.GetOrAdd(b * Pages + a, _ => new Lazy<Sheet>(() => new Sheet(this, a, b), LazyThreadSafetyMode.ExecutionAndPublication)).Value;
            s.used = Interlocked.Increment(ref _tick); return s;
        }
        /// <summary>A page by its number, made for the one who asks and not kept (for going over the whole land).</summary>
        public GroundField Loose(int a, int b) => InIsle(a * Page, b * Page) && InIsle(a * Page + Page, b * Page + Page) ? (GroundField)this : new Sheet(this, a, b);
        public bool Has(int i, int j)
        {
            int a = Mathf.Clamp(i / Page, 0, Pages - 1), b = Mathf.Clamp(j / Page, 0, Pages - 1);
            return InIsle(a * Page, b * Page) && InIsle(a * Page + Page, b * Page + Page) || _pages.TryGetValue(b * Pages + a, out var s) && s.IsValueCreated;
        }
        public int Kept => _pages.Count;
        /// <summary>The pages longest not asked for let go (each is a quarter of a megabyte).</summary>
        public void Trim(int most = 420)
        {
            if (_pages.Count <= most) return;
            foreach (var kv in _pages.Where(q => q.Value.IsValueCreated).OrderBy(q => q.Value.Value.used).Take(_pages.Count - most * 3 / 4).ToList()) _pages.TryRemove(kv.Key, out _);
        }
    }
}
