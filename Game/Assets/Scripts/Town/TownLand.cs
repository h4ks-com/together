using System.Collections.Generic;
using Together.Build;
using UnityEngine;

namespace Together.Town
{
    /// <summary>The island's ground as a grid of heights, four metres apart: what is drawn, walked on, floated over and
    /// built on all come from it, so they agree. Buildings stand on levelled ground; canals and basins are whole cells
    /// cut down to their beds. And the picture that says where the paving, cobbles, sand and grass are.</summary>
    public class TownLand
    {
        public const float C = 4f;
        public readonly int nx, ny; public readonly float[] z; public readonly bool[] cut;
        public readonly TownPlan plan;
        public const int MW = 2048, MH = 2048;
        public readonly Color32[] map = new Color32[MW * MH];

        /// <summary>The island's heights every half metre (Together.World.GroundField: the one ground, drawn and stood on, the
        /// street laid into it by Ground). z (every 4 m) is read from it, for the ways on foot and the sea.</summary>
        public readonly Together.World.DenseField F;

        public TownLand(TownPlan p)
        {
            plan = p; nx = Mathf.RoundToInt((TownPlan.X1 - TownPlan.X0) / C); ny = Mathf.RoundToInt((TownPlan.Y1 - TownPlan.Y0) / C);
            z = new float[(nx + 1) * (ny + 1)]; cut = new bool[nx * ny];
            foreach (var b in p.buildings) Level(b);
            foreach (var q in p.cuts)
            {
                int i0 = Mathf.RoundToInt((q.x0 - TownPlan.X0) / C), i1 = Mathf.RoundToInt((q.x1 - TownPlan.X0) / C), j0 = Mathf.RoundToInt((q.y0 - TownPlan.Y0) / C), j1 = Mathf.RoundToInt((q.y1 - TownPlan.Y0) / C);
                for (int j = j0; j < j1; j++) for (int i = i0; i < i1; i++) if (In(i, j)) cut[j * nx + i] = true;
            }
            // laid out the world's way round (x and z), which is the map's turned about: world x = -map x, world z = -map y
            float S = Together.World.GroundField.S;
            F = new Together.World.DenseField(-TownPlan.X1, -TownPlan.Y1, Mathf.RoundToInt((TownPlan.X1 - TownPlan.X0) / S) + 1, Mathf.RoundToInt((TownPlan.Y1 - TownPlan.Y0) / S) + 1);
            System.Threading.ThreadPool.GetMinThreads(out int minW, out int minIo);      // (every core at once, not a few more each half second)
            if (minW < System.Environment.ProcessorCount) System.Threading.ThreadPool.SetMinThreads(System.Environment.ProcessorCount, minIo);
            const int Band = 64; var sw = System.Diagnostics.Stopwatch.StartNew();
            System.Threading.Tasks.Parallel.For(0, (F.H + Band - 1) / Band, s => Fill(new RectInt(0, s * Band, F.W - 1, Mathf.Min(F.H - 1, s * Band + Band - 1) - s * Band)));
            Debug.Log($"[Ground] the island's heights every half meter ({F.W * (long)F.H / 1000000f:0.0} million) worked out in {sw.ElapsedMilliseconds} ms on {System.Environment.ProcessorCount} threads");
            Resample();
            Paint();
        }

        Vector2 P(int i, int j) => new Vector2(TownPlan.X0 + i * C, TownPlan.Y0 + j * C);
        bool In(int i, int j) => i >= 0 && j >= 0 && i < nx && j < ny;

        /// <summary>How high a building stands: at its doorstep.</summary>
        public void Level(TownPlan.Building b)
        {
            if (Together.World.TownLays.Level(b)) return;      // (in a town of the big land: World/TownLays.cs)
            var step = b.Centre + b.Out * (b.D / 2 + 1.2f);
            b.z = Mathf.Max(TownPlan.Street, Bare(step));
        }

        const float Blend = 4f;      // (how far a building's level ground runs back into the land round it)
        /// <summary>How far outside a building's level ground a point is (0 inside it).</summary>
        static float PadOut(TownPlan.Building b, Vector2 p)
        {
            var l = b.Local(p);
            float dx = Mathf.Max(Mathf.Abs(l.x) - (b.W / 2 + 2.4f), 0), dy = Mathf.Max(Mathf.Max(l.y - (b.D / 2 + 3.4f), -b.D / 2 - 0.5f - l.y), 0);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>The island's heights worked out over some samples of F (inclusive): the wild land; each building's
        /// ground made level at its doorstep's height (to just beyond its front step) and run smoothly back into the land
        /// round it over four metres (never into another's level ground); the flat places; the ground brought up to the
        /// footbridges' feet; the canals' banks at street height, easing back into the land beyond them. Every point from
        /// where it is and the plan alone, so any part can be worked out again and come out the same.</summary>
        public void Fill(RectInt r)
        {
            int w = r.width + 1, h = r.height + 1; var zz = new float[w * h]; var pad = new bool[w * h];
            float S = Together.World.GroundField.S;
            Vector2 Pl(int k) => new Vector2(-F.X(r.xMin + k % w), -F.Z(r.yMin + k / w));
            // the land itself: the island's own where it is that, the big land's where it is that, and run into each other
            // between (Together.World.BigLand: `own` says how much), with the rivers and roads that come in from outside
            var big = Together.World.BigLand.There ? Together.World.BigLand.ReaderHere() : null;
            for (int k = 0; k < zz.Length; k++) zz[k] = Bare(big, Pl(k));
            // the map's own box round these samples
            float mx0 = -F.X(r.xMax), mx1 = -F.X(r.xMin), my0 = -F.Z(r.yMax), my1 = -F.Z(r.yMin);
            // (the samples within a reach of a point on the map)
            void Near(Vector2 c, float reach, System.Action<int, Vector2> each)
            {
                if (c.x + reach < mx0 || c.x - reach > mx1 || c.y + reach < my0 || c.y - reach > my1) return;
                int i0 = Mathf.Max(r.xMin, F.I(-c.x - reach)), i1 = Mathf.Min(r.xMax, F.I(-c.x + reach) + 1), j0 = Mathf.Max(r.yMin, F.J(-c.y - reach)), j1 = Mathf.Min(r.yMax, F.J(-c.y + reach) + 1);
                for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) { int k = (j - r.yMin) * w + (i - r.xMin); each(k, Pl(k)); }
            }
            var bs = plan.buildings;
            foreach (var b in bs) Near(b.Centre, b.Reach + 6, (k, p) => { if (PadOut(b, p) <= 0) pad[k] = true; });
            foreach (var b in bs) Near(b.Centre, b.Reach + 6 + Blend, (k, p) => { if (pad[k]) return; float d = PadOut(b, p); if (d < Blend) zz[k] = Mathf.Lerp(b.z, zz[k], Mathf.SmoothStep(0, 1, d / Blend)); });
            foreach (var b in bs) Near(b.Centre, b.Reach + 6, (k, p) => { if (PadOut(b, p) <= 0) zz[k] = b.z; });
            foreach (var f in plan.flats) Near(f.p, f.r + 12, (k, p) => { float d = (p - f.p).magnitude; if (d <= f.r + 12) zz[k] = Mathf.Lerp(f.z, zz[k], Mathf.SmoothStep(0, 1, (d - f.r) / 12f)); });
            // a skate park's floor: level to its edge, and eased back into the land round it
            foreach (var q in plan.pads) Near(q.c, q.Reach + TownPlan.PadBlend, (k, p) => { float d = q.Out(p); if (d < TownPlan.PadBlend) zz[k] = Mathf.Lerp(q.z, zz[k], Mathf.SmoothStep(0, 1, d / TownPlan.PadBlend)); });
            // at a footbridge's feet the ground comes up to the path, so the planks start level with it
            foreach (var (at, rr) in plan.level) Near(at, rr + 5, (k, p) => { float d = (p - at).magnitude; if (d <= rr + 5) zz[k] = Mathf.Lerp(TownPlan.Street, zz[k], Mathf.SmoothStep(0, 1, (d - rr) / 5f)); });
            // the banks stand at street height, even where the land would have sloped into the lagoon
            foreach (var q in plan.cuts)
            {
                var c = new Vector2((q.x0 + q.x1) / 2, (q.y0 + q.y1) / 2); float reach = Mathf.Max(q.x1 - q.x0, q.y1 - q.y0) / 2 + 12;
                Near(c, reach, (k, p) =>
                {
                    float d = Mathf.Max(Mathf.Max(q.x0 - p.x, p.x - q.x1), Mathf.Max(q.y0 - p.y, p.y - q.y1)); if (d > 12 || TownPlan.Shore(p) <= 6) return;
                    zz[k] = Mathf.Max(zz[k], d <= 8 ? TownPlan.Street : Mathf.Lerp(TownPlan.Street, zz[k], Mathf.SmoothStep(0, 1, (d - 8) / 4f)));
                });
            }
            for (int k = 0; k < zz.Length; k++) F.Set(r.xMin + k % w, r.yMin + k / w, zz[k]);
        }

        /// <summary>The land at a spot of the map before anything is built on it: the island and the big land as one.</summary>
        public static float Bare(Vector2 p) => Bare(Together.World.BigLand.There ? Together.World.BigLand.ReaderHere() : null, p);
        static float Bare(Together.World.BigLand.Reader big, Vector2 p)
        {
            if (big == null) return TownPlan.Wild(p);
            float x = -p.x, z = -p.y, own = Together.World.BigLand.Own(x, z), y = own > 0f ? TownPlan.Wild(p) : 0f;
            if (own < 1f) { float o = big.Natural(x, z); y = own > 0f ? o + (y - o) * own : o; }
            return Together.World.BigLand.Cut(x, z, y);
        }

        /// <summary>z (every 4 m) read again from F, everywhere or over some of its samples.</summary>
        public void Resample() => Resample(new RectInt(0, 0, F.W - 1, F.H - 1));
        public void Resample(RectInt r)
        {
            for (int j = 0; j <= ny; j++)
                for (int i = 0; i <= nx; i++)
                {
                    var p = P(i, j); int fi = F.I(-p.x), fj = F.J(-p.y);
                    if (fi < r.xMin - 8 || fi > r.xMax + 8 || fj < r.yMin - 8 || fj > r.yMax + 8) continue;
                    z[j * (nx + 1) + i] = F.Get(fi, fj);
                }
        }

        /// <summary>The height of the ground (or the bed, in the water) at a spot on the map: the very triangles drawn and stood on.</summary>
        public float At(Vector2 p)
        {
            int i = Mathf.FloorToInt((p.x - TownPlan.X0) / C), j = Mathf.FloorToInt((p.y - TownPlan.Y0) / C);
            if (!In(i, j)) return Together.World.BigLand.At(-p.x, -p.y);      // (the big land; with none, the bottom of the sea)
            if (cut[j * nx + i]) return TownPlan.BedCut;
            return F.At(-p.x, -p.y);
        }
        public Vector3 On(Vector2 p, float up = 0) => PlanDoc.World(p.x, p.y, At(p) + up);

        // ------------------------------------------------------------------ the picture of what covers it

        const float Range = 8f;
        static byte Enc(float inside) => (byte)Mathf.Clamp(Mathf.RoundToInt((0.5f + inside / (2 * Range)) * 255), 0, 255);
        public static Vector2 MapScale => new Vector2((TownPlan.X1 - TownPlan.X0) / MW, (TownPlan.Y1 - TownPlan.Y0) / MH);
        public void Paint()
        {
            float sx = MapScale.x, sy = MapScale.y;
            var row = new Color32[0];
            for (int y = 0; y < MH; y++) for (int x = 0; x < MW; x++)
            {
                var p = new Vector2(TownPlan.X0 + (x + 0.5f) * sx, TownPlan.Y0 + (y + 0.5f) * sy);
                float s = TownPlan.Shore(p), wide = TownPlan.Beach(p) > 0.5f ? 44f : 11f;
                map[y * MW + x] = new Color32(0, 0, Enc(wide - s), 0);
            }
            foreach (var q in plan.strips) Lay(q);
        }
        /// <summary>One strip of paving put into the picture.</summary>
        public void Lay(TownPlan.Strip q)
        {
            float sx = MapScale.x, sy = MapScale.y;
            {
                float h = q.w / 2, m = h + Range; int x0 = Mathf.Max(0, (int)((Mathf.Min(q.a.x, q.b.x) - m - TownPlan.X0) / sx)), x1 = Mathf.Min(MW - 1, (int)((Mathf.Max(q.a.x, q.b.x) + m - TownPlan.X0) / sx)), y0 = Mathf.Max(0, (int)((Mathf.Min(q.a.y, q.b.y) - m - TownPlan.Y0) / sy)), y1 = Mathf.Min(MH - 1, (int)((Mathf.Max(q.a.y, q.b.y) + m - TownPlan.Y0) / sy));
                var ab = q.b - q.a; float l2 = Mathf.Max(1e-6f, ab.sqrMagnitude); bool square = q.w > 30;      // (a whole court: square ends)
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector2(TownPlan.X0 + (x + 0.5f) * sx, TownPlan.Y0 + (y + 0.5f) * sy); float t = Vector2.Dot(p - q.a, ab) / l2, d;
                    if (square && l2 > 1) { float len = Mathf.Sqrt(l2); d = Mathf.Min(h - (p - q.a - ab * t).magnitude, Mathf.Min(t, 1 - t) * len); } else d = h - (p - q.a - ab * Mathf.Clamp01(t)).magnitude;
                    if (d < -Range) continue;
                    byte e = Enc(d); ref var c = ref map[y * MW + x];
                    if (q.top) { byte n = (byte)(255 - e); if (q.cover != TownPlan.Cover.Flag && c.r > n) c.r = n; if (q.cover != TownPlan.Cover.Cobble && c.g > n) c.g = n; if (q.cover != TownPlan.Cover.Sand && c.b > n) c.b = n; if (c.a > n) c.a = n; if (q.cover == TownPlan.Cover.None || q.cover == TownPlan.Cover.Grass) continue; }      // (grass is what lies under everything)
                    switch (q.cover) { case TownPlan.Cover.Flag: if (e > c.r) c.r = e; break; case TownPlan.Cover.Cobble: if (e > c.g) c.g = e; break; case TownPlan.Cover.Sand: if (e > c.b) c.b = e; break; default: if (e > c.a) c.a = e; break; }
                }
            }
        }

        // ------------------------------------------------------------------ the way on foot

        byte[] _walk;      // 0 no, 1 yes, 2 a bridge (and the ground at each end of it)
        ushort[] _span;      // the bridge whose own length a square is part of (its number + 1; 0: none). A bridge has sides: it is walked along, not across
        List<TownPlan.Bridge> _over = new List<TownPlan.Bridge>();      // (what is walked along and not across: the bridges, and the crossings over the rails)
        void Rails(byte[] w)
        {
            if (!Together.World.Rail.Go) return; void Off(Vector3 p, float r) { float x = -p.x, y = -p.z; int i0 = Mathf.FloorToInt((x - r - TownPlan.X0) / C), i1 = Mathf.FloorToInt((x + r - TownPlan.X0) / C), j0 = Mathf.FloorToInt((y - r - TownPlan.Y0) / C), j1 = Mathf.FloorToInt((y + r - TownPlan.Y0) / C); for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) if (In(i, j) && (P(i, j) + new Vector2(C / 2, C / 2) - new Vector2(x, y)).sqrMagnitude < r * r) w[j * nx + i] = 0; }
            foreach (var l in Together.World.Rail.Loops) for (int k = 0; k < l.p.Length; k++) { Vector3 a = l.p[k], b = l.p[(k + 1) % l.p.Length]; if (!In(Mathf.FloorToInt((-a.x - TownPlan.X0) / C), Mathf.FloorToInt((-a.z - TownPlan.Y0) / C)) || a.y - l.ground[k] > 3.2f) continue; for (int m = 0; m < 5; m++) Off(Vector3.Lerp(a, b, m / 5f), 6.2f); }
            foreach (var s in Together.World.Deep.OpenStations) for (float z = -Mathf.Max(s.mouthA, s.mouthB); z <= Mathf.Max(s.mouthA, s.mouthB); z += 2f) Off(s.at + s.x * z, 5.5f);
            foreach (var (name, at) in Together.World.Rail.Crossings) { var l = Together.World.Rail.Loops[0]; var c = l.At(at); var d = l.Dir(at); var n = new Vector2(-d.z, d.x).normalized; var m = new Vector2(-c.x, -c.z); _over.Add(new TownPlan.Bridge { a = m - n * 9f, b = m + n * 9f, w = 2.6f, deck = c.y }); }
        }
        public void Walks()
        {
            var w = new byte[nx * ny];
            for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++)
            {
                int k = j * (nx + 1) + i; float a = z[k], b = z[k + 1], c = z[k + nx + 2], d = z[k + nx + 1], lo = Mathf.Min(Mathf.Min(a, b), Mathf.Min(c, d)), hi = Mathf.Max(Mathf.Max(a, b), Mathf.Max(c, d));
                if (!cut[j * nx + i] && lo > TownPlan.Sea - 0.25f && hi - lo < C * 0.8f) w[j * nx + i] = 1;
            }
            foreach (var b in plan.buildings)
            {
                float r = b.Reach + 3; int i0 = Mathf.FloorToInt((b.x - r - TownPlan.X0) / C), i1 = Mathf.CeilToInt((b.x + r - TownPlan.X0) / C), j0 = Mathf.FloorToInt((b.y - r - TownPlan.Y0) / C), j1 = Mathf.CeilToInt((b.y + r - TownPlan.Y0) / C);
                for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) if (In(i, j) && b.Contains(P(i, j) + new Vector2(C / 2, C / 2), 0.9f)) w[j * nx + i] = 0;
            }
            // the railway where it lies along the ground: nobody walks over its rails, or into the cutting of the underground beside it, but at the crossings
            _over = new List<TownPlan.Bridge>(plan.bridges); Rails(w);
            // (every square its middle line goes through, and where that line passes from one to the next by a corner one of the two beside it: a step over a corner needs both)
            foreach (var b in _over)
            {
                float all = (b.b - b.a).magnitude; var d = (b.b - b.a).normalized; int i0 = -1, j0 = -1; for (float t = -2f; t < all + 3f; t += 0.5f)
                {
                    var p = b.a + d * t; int i = Mathf.FloorToInt((p.x - TownPlan.X0) / C), j = Mathf.FloorToInt((p.y - TownPlan.Y0) / C); if (!In(i, j)) continue; w[j * nx + i] = 2;
                    if (i0 >= 0 && i != i0 && j != j0 && t > 0 && t < all && In(i0, j) && w[j * nx + i0] == 0 && w[j0 * nx + i] == 0) w[j * nx + i0] = 2; i0 = i; j0 = j;
                }
            }
            var sp = new ushort[nx * ny];
            for (int bi = 0; bi < _over.Count && bi < ushort.MaxValue - 1; bi++)
            {
                var b = _over[bi]; float l = (b.b - b.a).magnitude; if (l < 2f) continue; var d = (b.b - b.a) / l;
                var side = new Vector2(-d.y, d.x) * (b.w / 2 + 0.4f);      // (out to its sides: the walls or rails stand a little beyond the deck)
                for (float t = 1f; t <= l - 0.99f; t += 1f) for (int e = -1; e <= 1; e++) { var p = b.a + d * t + side * e; int i = Mathf.FloorToInt((p.x - TownPlan.X0) / C), j = Mathf.FloorToInt((p.y - TownPlan.Y0) / C); if (In(i, j) && w[j * nx + i] != 0 && sp[j * nx + i] == 0) sp[j * nx + i] = (ushort)(bi + 1); }
            }
            _span = sp; _walk = w;
        }
        /// <summary>What stands about in each square (the city's gardens: World/Vistas.City.cs), in tenths of a square's length that going through it counts for more: a wall, a shed or
        /// a haycock 40, a tree 8. Nothing is shut by it: a way keeps to the lanes and the open grass where it can. Null: nothing stands anywhere.</summary>
        public volatile byte[] rough;
        bool Clear(Vector2 p) { var r = rough; int i = Mathf.FloorToInt((p.x - TownPlan.X0) / C), j = Mathf.FloorToInt((p.y - TownPlan.Y0) / C); return r == null || !In(i, j) || r[j * nx + i] < 24; }
        /// <summary>Not inside a building, nor right up against one (for a corner of a way put down close to something).</summary>
        bool Roomy(Vector2 p) { foreach (var b in plan.buildings) { float r = b.Reach + 1f; if ((p.x - b.x) * (p.x - b.x) + (p.y - b.y) * (p.y - b.y) < r * r && b.Contains(p, 0.3f)) return false; } return true; }
        /// <summary>Ground to walk on that is no part of a bridge's length (a straight line over such ground meets no bridge's side).</summary>
        public bool Plain(Vector2 p) { int i = Mathf.FloorToInt((p.x - TownPlan.X0) / C), j = Mathf.FloorToInt((p.y - TownPlan.Y0) / C); return _walk != null && In(i, j) && _walk[j * nx + i] != 0 && _span[j * nx + i] == 0; }
        public bool Walkable(Vector2 p) { int i = Mathf.FloorToInt((p.x - TownPlan.X0) / C), j = Mathf.FloorToInt((p.y - TownPlan.Y0) / C); return _walk != null && In(i, j) && _walk[j * nx + i] != 0; }

        int Near(Vector2 p)
        {
            int i = Mathf.FloorToInt((p.x - TownPlan.X0) / C), j = Mathf.FloorToInt((p.y - TownPlan.Y0) / C);
            for (int r = 0; r < 12; r++) { int best = -1; float bd = 1e9f; for (int a = -r; a <= r; a++) for (int b = -r; b <= r; b++) { if (Mathf.Max(Mathf.Abs(a), Mathf.Abs(b)) != r || !In(i + a, j + b) || _walk[(j + b) * nx + i + a] == 0) continue; float d = a * a + b * b; if (d < bd) { bd = d; best = (j + b) * nx + i + a; } } if (best >= 0) return best; }
            return -1;
        }

        /// <summary>The way on foot from one spot of the map to another: corners, or null if there is none. around: land
        /// the way keeps out of and goes round (the street's own, for a way that is shown: it has a map of its own,
        /// Town/FootWays.cs).</summary>
        public List<Vector2> Route(Vector2 from, Vector2 to, PlanDoc.Rect4? around = null)
            => Together.World.Lie.Wild(from) || Together.World.Lie.Wild(to) ? Together.World.FarWays.Route(this, from, to, around) : RouteHere(from, to, around);
        /// <summary>The same with both ends on the island: by the town's own map alone.</summary>
        public List<Vector2> RouteHere(Vector2 from, Vector2 to, PlanDoc.Rect4? around = null)
        {
            if (_walk == null) return null;
            bool keepOut = around.HasValue; var shut = around ?? default;
            bool Shut(Vector2 p) => keepOut && p.x > shut.x0 && p.x < shut.x1 && p.y > shut.y0 && p.y < shut.y1;
            Vector2 Mid(int k) => new Vector2(TownPlan.X0 + (k % nx + 0.5f) * C, TownPlan.Y0 + (k / nx + 0.5f) * C);
            bool Open(int k) => _walk[k] != 0 && !(keepOut && Shut(Mid(k)));
            int NearOpen(Vector2 p)
            {
                if (!keepOut) return Near(p);
                int i = Mathf.FloorToInt((p.x - TownPlan.X0) / C), j = Mathf.FloorToInt((p.y - TownPlan.Y0) / C);
                for (int r = 0; r < 12; r++) { int best = -1; float bd = 1e9f; for (int a = -r; a <= r; a++) for (int b = -r; b <= r; b++) { if (Mathf.Max(Mathf.Abs(a), Mathf.Abs(b)) != r || !In(i + a, j + b) || !Open((j + b) * nx + i + a)) continue; float d = a * a + b * b; if (d < bd) { bd = d; best = (j + b) * nx + i + a; } } if (best >= 0) return best; }
                return -1;
            }
            // a bridge has a wall or a rail down each side: onto it and off it at its ends. A step across its length sideways
            // counts as sixteen meters more: where its foot lies across a narrow quay that is still the way (round the end of
            // the foot, see the corners below), and where there is room to pass in front of it the way goes there instead
            const float Sideways = 4f;
            bool InLine(int cell, int other) { int n = _span[cell]; if (n == 0) return true; var b = _over[n - 1]; var d = (b.b - b.a).normalized; var m = Mid(other) - b.a; var step = (Mid(other) - Mid(cell)).normalized; return Mathf.Abs(Vector2.Dot(step, d)) > 0.6f && Mathf.Abs(m.x * d.y - m.y * d.x) <= C * 0.75f; }
            // (only by its foot: farther along there is the rail, also where the bridge goes on over dry land for a good way)
            float Off(int cell) { var b = _over[_span[cell] - 1]; float l = (b.b - b.a).magnitude, t = Vector2.Dot(Mid(cell) - b.a, (b.b - b.a) / Mathf.Max(0.1f, l)); return t > 5f && t < l - 5f ? 500f : Sideways; }
            float Side(int k, int q) => Mathf.Max(InLine(k, q) ? 0f : Off(k), InLine(q, k) ? 0f : Off(q));
            bool Beside(int corner, int k, int q) => _span[corner] != 0 && _span[corner] != _span[k] && _span[corner] != _span[q];      // (cutting the corner of a bridge's end)
            int s = NearOpen(from), g = NearOpen(to); if (s < 0 || g < 0) return null;
            int N = nx * ny; var rough = this.rough; var cost = new float[N]; var came = new int[N]; for (int k = 0; k < N; k++) cost[k] = float.MaxValue;
            var heap = new List<(float f, int k)>();
            void Push(float f, int k) { heap.Add((f, k)); int c = heap.Count - 1; while (c > 0) { int q = (c - 1) / 2; if (heap[q].f <= heap[c].f) break; (heap[q], heap[c]) = (heap[c], heap[q]); c = q; } }
            int Pop() { int r = heap[0].k; heap[0] = heap[heap.Count - 1]; heap.RemoveAt(heap.Count - 1); int c = 0; while (true) { int l = c * 2 + 1; if (l >= heap.Count) break; if (l + 1 < heap.Count && heap[l + 1].f < heap[l].f) l++; if (heap[c].f <= heap[l].f) break; (heap[c], heap[l]) = (heap[l], heap[c]); c = l; } return r; }
            int gi = g % nx, gj = g / nx; float H(int k) { int a = Mathf.Abs(k % nx - gi), b = Mathf.Abs(k / nx - gj); return Mathf.Max(a, b) + 0.414f * Mathf.Min(a, b); }
            cost[s] = 0; came[s] = s; Push(H(s), s); var done = new bool[N];
            while (heap.Count > 0)
            {
                int k = Pop(); if (k == g) break; if (done[k]) continue; done[k] = true; int i = k % nx, j = k / nx;
                for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
                {
                    if ((a == 0 && b == 0) || !In(i + a, j + b)) continue; int q = k + b * nx + a; if (done[q] || !Open(q)) continue;
                    if (a != 0 && b != 0 && (!Open(k + a) || !Open(k + b * nx) || Beside(k + a, k, q) || Beside(k + b * nx, k, q))) continue;
                    float c = cost[k] + (a != 0 && b != 0 ? 1.414f : 1f) + Side(k, q) + (rough != null ? rough[q] * 0.1f : 0f); if (c < cost[q]) { cost[q] = c; came[q] = k; Push(c + H(q), q); }
                }
            }
            if (cost[g] == float.MaxValue) return null;
            var path = new List<int>(); for (int k = g; k != s; k = came[k]) path.Add(k); path.Add(s); path.Reverse();
            // straight on as long as the line between is all good ground
            var outp = new List<Vector2> { from }; int at = 0;
            while (at < path.Count - 1)
            {
                int far = at + 1; bool bridge = _walk[path[at]] == 2;
                for (int k = at + 2; k < path.Count && k < at + 30; k++)
                {
                    if (bridge || _walk[path[k]] == 2) break;
                    Vector2 p = Mid(path[at]), q = Mid(path[k]); int n = Mathf.CeilToInt((q - p).magnitude / 1.3f); bool ok = true;
                    var side = new Vector2(-(q - p).y, (q - p).x).normalized * 0.8f;
                    for (int m = 0; m <= n && ok; m++) { var c = Vector2.Lerp(p, q, m / (float)n); ok = Plain(c + side) && Plain(c - side) && Clear(c + side) && Clear(c - side) && !Shut(c + side) && !Shut(c - side); }
                    if (ok) far = k; else break;
                }
                at = far; var c2 = Mid(path[at]);
                if (_walk[path[at]] == 2)
                {      // (along the middle of the bridge; at its foot, a couple of steps out from its end and in line with it, to walk onto it between its sides)
                    float near = C * 0.73f; Vector2 on = c2;
                    foreach (var b in _over) { float l = (b.b - b.a).magnitude; if (l < 0.5f) continue; var d = (b.b - b.a) / l; float t = Vector2.Dot(c2 - b.a, d), off = Mathf.Abs((c2 - b.a).x * d.y - (c2 - b.a).y * d.x); if (t > -4 && t < l + 4 && off < near) { near = off; on = b.a + d * Mathf.Clamp(t, -2.2f, l + 2.2f); } }
                    // (its foot lying across the way, with no way in front of it: round the end of the foot, close by its two
                    // corners, as near as the houses there leave room for. With no room at all: its end, and over its sides)
                    int n = _span[path[at]];
                    if (n != 0 && at > 0 && at < path.Count - 1 && (!InLine(path[at], path[at - 1]) || !InLine(path[at], path[at + 1])))
                    {
                        var b = _over[n - 1]; float l = (b.b - b.a).magnitude; var d = (b.b - b.a) / l; bool first = Vector2.Dot(c2 - b.a, d) < l / 2; var end = first ? b.a : b.b; var beyond = first ? -d : d; var across = new Vector2(-d.y, d.x);
                        float half = b.w / 2 + 1.15f; if (Vector2.Dot(Mid(path[at - 1]) - end, across) < 0) across = -across; on = end + beyond * 0.9f;
                        foreach (float e in new[] { 0.8f, 0.55f, 0.35f }) { Vector2 p1 = end + beyond * e + across * half, p2 = end + beyond * e - across * half; if (Roomy(p1) && Roomy(p2)) { outp.Add(p1); on = p2; break; } }
                    }
                    c2 = on;
                }
                outp.Add(c2);
            }
            if ((outp[outp.Count - 1] - to).magnitude < 7) outp.Add(to);
            return outp;
        }
    }
}
