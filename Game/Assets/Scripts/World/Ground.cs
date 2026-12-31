using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Together.Build;
using Together.Town;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>
    /// The ground: one surface for all of it, the street, its lawns and the whole island alike, the way games lay their
    /// land. One height every half metre (GroundField) is the only thing it comes from: the street's heights where the
    /// street is (its lawns rolling, the ground lowered a little under its roads and pavements, which lie on top of it as
    /// their own pieces), the island's everywhere else, run into each other over the street's last eight metres, and round
    /// the island the big land it is part of (WorldField.cs), joined to it in the heights themselves (TownLand.Fill).
    ///
    /// Drawn: in pieces of 32 by 32 squares, from half a metre a square (16 m pieces) up to 32 m a square (1 km pieces);
    /// each piece knows how far, at most, it strays from the half-metre ground (worked out exactly, from every height
    /// under it), and a piece is split into its four finer ones whenever that would show as more than three quarters of
    /// a pixel from where the eye is. So near is fine, far is coarse, and wherever the shape changes (a kerb, a quay, a
    /// building's level ground) stays fine for longer. Each piece hangs a short skirt from its edges, so where a finer piece
    /// meets a coarser one no light can ever show between them. Holes (houses, pools, canals) are cut exactly, at every
    /// level; the canals' quay walls and beds are part of each piece, so they always meet its edge.
    ///
    /// Stood on: TerrainColliders at the full half metre (the same heights, the same triangles): all over the island, and
    /// in the big land round everyone and everything that stands or lies there (Ground.Solid.cs), with coarse ones, 8 m a
    /// square, everywhere else, so a line of sight always meets the hills. There are
    /// holes where houses, pools and canals are; the cells only partly in a house or pool are made exactly, as a mesh, and
    /// the quay walls and canal beds are solid too.
    /// </summary>
    public partial class Ground : MonoBehaviour
    {
        public const int Cells = 32, Lmax = 6;
        public const float Leaf = Cells * GroundField.S;
        /// <summary>The most a piece may stray from the true ground, in pixels on the screen, before it is split.</summary>
        public static float Tau = 0.75f;
        public static Ground One { get; private set; }
        public static GroundField Field => _w?.F;
        /// <summary>The ground stands (its pieces made and solid).</summary>
        public static bool Ready => _w != null && _w.solid;
        public static bool HasIsland => _w != null && _w.isle != null;
        /// <summary>The big land round the island is there.</summary>
        public static bool HasBig => _w != null && _w.Big != null;
        public static event Action Changed;
        static bool Blind => SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;

        // ------------------------------------------------------------------ the state of one ground

        sealed class Hole { public Vector2[] p; public Vector2 lo, hi; public bool canal; }

        sealed class Lev { public int na, nb, span; public float[] err, lo, hi; /* pieces over more than one block: how far each block of them strays */ public float[] part; }

        sealed class W
        {
            /// <summary>The ground (F); the part of it whose heights are written down (D: the island or the street; the same field when there is no big land); the big land (or null).</summary>
            public GroundField F; public DenseField D; public WorldField Big; public TownLand isle; public Lev[] lev; public Material ground, quay;
            public Hole[] holes = new Hole[0];
            public bool solid;
            public GameObject root; public readonly List<Tile> tiles = new List<Tile>();
            public GameObject extra;
        }
        static W _w;

        static StreetBuilder.Land _street; static List<PlanDoc.Rect4> _houses = new List<PlanDoc.Rect4>();
        static List<(Vector2[][] tris, float top, float under)> _pools = new List<(Vector2[][], float, float)>();

        static void Ensure()
        {
            if (One != null || !Application.isPlaying) return;
            var go = new GameObject("Ground"); DontDestroyOnLoad(go); One = go.AddComponent<Ground>();
        }

        /// <summary>A collider or renderer that is the ground's own.</summary>
        public static bool Is(Component c) => c != null && One != null && c.transform.IsChildOf(One.transform);

        /// <summary>The height of the ground at a point on the map (NaN where there is none).</summary>
        public static float Height(Vector2 plan) { var w = _w; if (SeatLand.Hollow(-plan.x, -plan.y, out float low)) return low; return w == null || !w.F.Covers(-plan.x, -plan.y) ? float.NaN : w.F.At(-plan.x, -plan.y); }

        // ------------------------------------------------------------------ what it is made from

        /// <summary>The street's own heights at a point on the map: its lawns as the street has them, and under its roads
        /// and pavements a little lower than they are (they lie on top as their own pieces). Under a pavement the ground is
        /// level with it wherever it is more than 0.8 m from the road's edge (the pavement is drawn over it), and 2 cm under
        /// the road everywhere nearer: no square of half a metre can then reach up through a road or a kerb, and along the
        /// pavement's outer edge the lawn meets it exactly.</summary>
        static float StreetZ(StreetBuilder.Land land, Vector2 p)
        {
            var e = land.ext;
            if (p.x < e.x0 || p.x > e.x1 || p.y < e.y0 || p.y > e.y1) return StreetDoc.GroundZ + land.Hills(p);
            float s = land.doc.Field(p);
            if (s < StreetDoc.Walk) return s > 0.8f ? StreetDoc.GroundZ : StreetDoc.RoadZ - 0.02f;
            return land.Z(p, s);
        }

        static float Smooth(float t) => t <= 0 ? 0 : t >= 1 ? 1 : t * t * (3 - 2 * t);

        /// <summary>The street laid into a field (the island's heights already in it): pure street from eight metres in from
        /// the edge of its land, run into the island over those eight metres (where the street's lawn is level anyway).</summary>
        static void LayStreet(DenseField F, StreetBuilder.Land land, RectInt only)
        {
            if (land == null) return;
            var e = land.ext;
            int i0 = Mathf.Max(F.I(-e.x1), only.xMin), i1 = Mathf.Min(F.I(-e.x0) + 1, only.xMax), j0 = Mathf.Max(F.J(-e.y1), only.yMin), j1 = Mathf.Min(F.J(-e.y0) + 1, only.yMax);
            if (i0 > i1 || j0 > j1) return;
            Parallel.For(j0, j1 + 1, j =>
            {
                for (int i = i0; i <= i1; i++)
                {
                    var p = new Vector2(-F.X(i), -F.Z(j));
                    if (p.x < e.x0 || p.x > e.x1 || p.y < e.y0 || p.y > e.y1) continue;
                    float inside = Mathf.Min(Mathf.Min(p.x - e.x0, e.x1 - p.x), Mathf.Min(p.y - e.y0, e.y1 - p.y)), k = Smooth(inside / 8f);
                    float z = StreetZ(land, p);
                    if (k < 1) z = Mathf.Lerp(F.Get(i, j), z, k);
                    F.Set(i, j, z);
                }
            });
        }

        static float Snap(float v, float to, bool up) => (up ? Mathf.Ceil(v / to) : Mathf.Floor(v / to)) * to;

        /// <summary>The street and its hills, with no island (it isn't there yet, or the game was started without one).</summary>
        static DenseField StreetField(StreetBuilder.Land land)
        {
            // (the hills only when there will be no island: until it stands, under the loading screen, the street and a margin)
            var e = land.ext; float Reach = Together.Town.Town.Off ? 420f : 32f;
            float x0 = Snap(-e.x1 - Reach, 32, false), x1 = Snap(-e.x0 + Reach, 32, true), z0 = Snap(-e.y1 - Reach, 32, false), z1 = Snap(-e.y0 + Reach, 32, true);
            var F = new DenseField(x0, z0, Mathf.RoundToInt((x1 - x0) / GroundField.S) + 1, Mathf.RoundToInt((z1 - z0) / GroundField.S) + 1);
            Parallel.For(0, F.H, j => { for (int i = 0; i < F.W; i++) F.Set(i, j, StreetZ(land, new Vector2(-F.X(i), -F.Z(j)))); });
            return F;
        }

        // ------------------------------------------------------------------ the street, the island, pools: in

        /// <summary>The street was built (or rebuilt in the editor); null when there is none.</summary>
        public static void StreetBuilt(StreetBuilder.Land land, List<PlanDoc.Rect4> houses)
        {
            Ensure(); if (One == null) return;
            var was = _street; _street = land; _houses = houses != null ? new List<PlanDoc.Rect4>(houses) : new List<PlanDoc.Rect4>();
            var t0 = Time.realtimeSinceStartup;
            if (_w != null && _w.isle != null)
            {
                // the island stays; the street's land (where it was and where it is now) is laid again
                var r = Union(was != null ? was.ext : (PlanDoc.Rect4?)null, land != null ? land.ext : (PlanDoc.Rect4?)null);
                if (r != null) One.Relay(r.Value, true);
                else One.HolesChanged();
                Debug.Log($"[Ground] the street laid into the island in {(Time.realtimeSinceStartup - t0) * 1000:0} ms");
            }
            else if (land != null)
            {
                var D = StreetField(land); var w = new W { F = D, D = D, ground = StreetBuilder.Grass };
                Debug.Log($"[Ground] the street's heights worked out in {(Time.realtimeSinceStartup - t0) * 1000:0} ms");
                One.Take(w);
                Debug.Log($"[Ground] the street and its hills: {w.F.W - 1} by {w.F.H - 1} half meters, laid in {(Time.realtimeSinceStartup - t0) * 1000:0} ms");
            }
            HomeLand();
        }

        static PlanDoc.Rect4? Union(PlanDoc.Rect4? a, PlanDoc.Rect4? b)
        {
            if (a == null) return b; if (b == null) return a;
            return new PlanDoc.Rect4(Mathf.Min(a.Value.x0, b.Value.x0), Mathf.Min(a.Value.y0, b.Value.y0), Mathf.Max(a.Value.x1, b.Value.x1), Mathf.Max(a.Value.y1, b.Value.y1));
        }

        /// <summary>Where the street's own land is (TownGround.shader: next to it the island's grass is its very grass).</summary>
        static void HomeLand()
        {
            var e = _street != null ? _street.ext : new PlanDoc.Rect4(-72, -96, 120, 72);
            Shader.SetGlobalVector("_TgHomeLand", new Vector4(e.x0, e.y0, e.x1, e.y1));
        }

        /// <summary>The island takes over: its field (the island's heights, from TownLand) with the street laid into it.
        /// Worked out off the main thread; what is solid is put up a tile a frame. The street's own ground stays until the
        /// island's stands.</summary>
        public static System.Collections.IEnumerator TakeIsland(TownLand isle, Material ground, Material quay, Action<float> progress)
        {
            Ensure(); if (One == null) yield break;
            var w = new W { F = isle.F, D = isle.F, isle = isle, ground = ground, quay = quay };
            var land = _street;
            var job = Task.Run(() => { LayStreet(w.D, land, new RectInt(0, 0, w.D.W - 1, w.D.H - 1)); isle.Resample(); if (BigLand.There) w.F = w.Big = new WorldField(w.D); });
            while (!job.IsCompleted) yield return null;
            if (job.IsFaulted) Debug.LogError("[Ground] the street couldn't be laid into the island: " + job.Exception.InnerException);
            progress?.Invoke(0.3f);
            foreach (var step in One.Build(w, progress)) yield return step;
            HomeLand();
        }

        /// <summary>The pools in the ground (PoolDigger): each one's triangles (the world's x and z) and how high and deep it is.</summary>
        public static void SetPools(List<(Vector2[][] tris, float top, float under)> pools)
        {
            var was = _pools; _pools = pools ?? new List<(Vector2[][], float, float)>();
            if (One == null || _w == null) return;
            if (was.Count == 0 && _pools.Count == 0) return;
            One.HolesChanged();
        }

        /// <summary>A town building was opened up, changed inside or closed again: the holes under their floors again.</summary>
        public static void OpenedChanged() { if (One != null && _w != null) One.HolesChanged(); }

        /// <summary>The island's heights changed under part of the map (a building put up, moved or taken down).</summary>
        public static void Relevel(PlanDoc.Rect4 plan) { if (One != null && _w != null && _w.isle != null) One.Relay(plan, false); }

        // ------------------------------------------------------------------ putting one up

        void Take(W w) { foreach (var _ in Build(w, null)) { } }

        IEnumerable<object> Build(W w, Action<float> progress)
        {
            var t0 = Time.realtimeSinceStartup; var took = new System.Text.StringBuilder(); float last = t0;
            void Took(string what) { float now = Time.realtimeSinceStartup; took.Append($"{what} {(now - last) * 1000:0} ms, "); last = now; }
            w.holes = Holes(w); Took("holes");
            var levels = Task.Run(() => Levels(w)); var extra = Task.Run(() => ExtraShape(w));      // (alongside what is stood on, below)
            // what is stood on: a tile at a time
            w.root = new GameObject(w.isle != null ? "Island ground" : "Street ground"); w.root.transform.SetParent(transform, false); w.root.SetActive(false);
            int tx = Mathf.CeilToInt((w.D.W - 1) / (float)TileN), tz = Mathf.CeilToInt((w.D.H - 1) / (float)TileN), done = 0, di = w.Big != null ? w.Big.Di : 0, dj = w.Big != null ? w.Big.Dj : 0;
            var frame = System.Diagnostics.Stopwatch.StartNew(); int yields = 0;
            for (int b = 0; b < tz; b++)
                for (int a = 0; a < tx; a++)
                {
                    w.tiles.Add(Stand(w, di + a * TileN, dj + b * TileN, TileN));
                    progress?.Invoke(0.4f + 0.4f * (++done) / (tx * tz));
                    if (progress != null && frame.ElapsedMilliseconds > 40) { yields++; yield return null; frame.Restart(); }      // (several a frame while loading)
                }
            Took($"solid tiles (made {TileMs[3]:0} ms, heights {TileMs[0]:0} ms, holes {TileMs[1]:0} ms, made solid {TileMs[2]:0} ms, {yields} frames shown between)"); TileMs[0] = TileMs[1] = TileMs[2] = TileMs[3] = 0;
            while (!levels.IsCompleted) yield return null;
            if (levels.IsFaulted) { Debug.LogError("[Ground] " + levels.Exception.InnerException); yield break; }
            w.lev = levels.Result; Took("then waiting for how far each piece strays");
            while (!extra.IsCompleted) yield return null;
            if (extra.IsFaulted) Debug.LogError("[Ground] " + extra.Exception.InnerException); else Extra(w, extra.Result);
            Took("exact solids");
            foreach (var step in Hills(w)) if (progress != null && frame.ElapsedMilliseconds > 40) { yield return null; frame.Restart(); }
            if (w.Big != null) Took("the big land's hills, solid");
            // swap: the old ground goes, this one stands
            var old = _w;
            _w = w; w.root.SetActive(true); w.solid = true;
            Forget();
            if (old != null && old.root != null) Destroy(old.root);
            Physics.SyncTransforms();
            // and what is seen, for where the eye is now
            if (!Blind) Settle(); Took("pieces in view");
            progress?.Invoke(1f);
            Debug.Log($"[Ground] {(w.isle != null ? "the island's" : "the street's")} ground stands: {w.F.W - 1} by {w.F.H - 1} half meters ({w.D.W * (long)w.D.H / 1000000f:0.0} million heights written down), {tx * tz} solid tiles, {w.holes.Length} holes, {_shown.Count} pieces in view, in {(Time.realtimeSinceStartup - t0) * 1000:0} ms ({took})");
            Changed?.Invoke();
        }

        // ------------------------------------------------------------------ holes

        static Hole Poly(params Vector2[] p)
        {
            // anticlockwise in (x, z)
            float a = 0; for (int i = 0; i < p.Length; i++) { var u = p[i]; var v = p[(i + 1) % p.Length]; a += u.x * v.y - v.x * u.y; }
            if (a < 0) Array.Reverse(p);
            Vector2 lo = p[0], hi = p[0]; foreach (var q in p) { lo = Vector2.Min(lo, q); hi = Vector2.Max(hi, q); }
            return new Hole { p = p, lo = lo, hi = hi };
        }
        static Hole Rect(PlanDoc.Rect4 r) => Poly(new Vector2(-r.x1, -r.y1), new Vector2(-r.x0, -r.y1), new Vector2(-r.x0, -r.y0), new Vector2(-r.x1, -r.y0));

        static Hole[] Holes(W w)
        {
            var l = new List<Hole>();
            if (_street != null)
            {
                l.Add(Rect(StreetDoc.Home));
                foreach (var r in _houses) l.Add(Rect(r));
            }
            // under the town's buildings that have been opened up: their ground floors (Town/Opened.cs)
            foreach (var p in Together.Town.Opened.GroundHoles()) l.Add(Poly((Vector2[])p.Clone()));
            // where the stairs and lifts of the underground line come up
            foreach (var p in Deep.GroundHoles()) l.Add(Poly(p));
            // and the cuttings by which it comes up into the open
            foreach (var p in DeepCross.GroundHoles()) l.Add(Poly(p));
            // and where two of the Makers' Seats stand in it
            if (w.Big != null) foreach (var p in SeatLand.GroundHoles()) l.Add(Poly(p));
            foreach (var (tris, top, under) in _pools)
            {
                if (tris.Length == 0) continue;
                var c = Vector2.zero; int n = 0; foreach (var t in tris) foreach (var q in t) { c += q; n++; }
                c /= n;
                if (!w.F.Covers(c.x, c.y)) continue;
                float g = w.F.At(c.x, c.y); if (g > top + 0.3f || g < under) continue;      // (a pool on a roof or an upper floor is no hole in the ground)
                foreach (var t in tris) l.Add(Poly((Vector2[])t.Clone()));
            }
            if (w.isle != null)
            {
                // the canals: runs of cut cells, joined where one row's run is the next row's
                var isle = w.isle; var open = new Dictionary<(int, int), (int j0, int j1)>(); var rects = new List<(int i0, int i1, int j0, int j1)>();
                for (int j = 0; j < isle.ny; j++)
                {
                    var now = new Dictionary<(int, int), (int, int)>();
                    for (int i = 0; i < isle.nx; i++)
                    {
                        if (!isle.cut[j * isle.nx + i]) continue;
                        int s = i; while (i + 1 < isle.nx && isle.cut[j * isle.nx + i + 1]) i++;
                        now[(s, i + 1)] = open.TryGetValue((s, i + 1), out var o) ? (o.j0, j + 1) : (j, j + 1);
                    }
                    foreach (var kv in open) if (!now.ContainsKey(kv.Key)) rects.Add((kv.Key.Item1, kv.Key.Item2, kv.Value.j0, kv.Value.j1));
                    open = now;
                }
                foreach (var kv in open) rects.Add((kv.Key.Item1, kv.Key.Item2, kv.Value.j0, kv.Value.j1));
                foreach (var (i0, i1, j0, j1) in rects)
                {
                    var h = Rect(new PlanDoc.Rect4(TownPlan.X0 + i0 * TownLand.C, TownPlan.Y0 + j0 * TownLand.C, TownPlan.X0 + i1 * TownLand.C, TownPlan.Y0 + j1 * TownLand.C));
                    h.canal = true; l.Add(h);
                }
            }
            return l.ToArray();
        }

        /// <summary>A house, a pool or the street moved: the holes again, and everything they touch made again.</summary>
        void HolesChanged()
        {
            var w = _w; if (w == null) return;
            var was = w.holes; var now = Holes(w);
            // what changed: the boxes round holes that are in one list and not the other, each patch of them by itself
            // (ponds a kilometre apart are two small patches, not one box over everything between them)
            var boxes = new List<(Vector2 lo, Vector2 hi)>();
            bool Same(Hole a, Hole b) { if (a.p.Length != b.p.Length || a.canal != b.canal) return false; for (int i = 0; i < a.p.Length; i++) if ((a.p[i] - b.p[i]).sqrMagnitude > 1e-8f) return false; return true; }
            void Changed1(Hole h)
            {
                Vector2 lo = h.lo, hi = h.hi;
                for (int i = boxes.Count - 1; i >= 0; i--)
                {
                    var b = boxes[i];
                    if (b.lo.x > hi.x + 3 || b.hi.x < lo.x - 3 || b.lo.y > hi.y + 3 || b.hi.y < lo.y - 3) continue;
                    lo = Vector2.Min(lo, b.lo); hi = Vector2.Max(hi, b.hi); boxes.RemoveAt(i); i = boxes.Count;      // (grown: look again at the ones passed by)
                }
                boxes.Add((lo, hi));
            }
            foreach (var h in was) if (!now.Any(x => Same(x, h))) Changed1(h);
            foreach (var h in now) if (!was.Any(x => Same(x, h))) Changed1(h);
            w.holes = now;
            if (boxes.Count == 0) return;
            foreach (var (lo, hi) in boxes)
            {
                var r = Samples(w.F, lo.x - 1, lo.y - 1, hi.x + 1, hi.y + 1);
                foreach (var t in Standing(w)) Solid(w, t, r);
                Invalidate(w, r);
            }
            Extra(w);
            Physics.SyncTransforms();
            Changed?.Invoke();
        }

        static RectInt Samples(GroundField F, float x0, float z0, float x1, float z1)
        {
            int i0 = Mathf.Clamp(F.I(x0), 0, F.W - 1), i1 = Mathf.Clamp(F.I(x1) + 1, 0, F.W - 1), j0 = Mathf.Clamp(F.J(z0), 0, F.H - 1), j1 = Mathf.Clamp(F.J(z1) + 1, 0, F.H - 1);
            return new RectInt(i0, j0, i1 - i0, j1 - j0);
        }

        /// <summary>Part of the map laid again: the island's heights (and the street's, where it is) worked out afresh there,
        /// and everything standing on them made again.</summary>
        void Relay(PlanDoc.Rect4 plan, bool street)
        {
            var w = _w; var t0 = Time.realtimeSinceStartup;
            var lay = w.Big == null ? null : TownLays.At(-(plan.x0 + plan.x1) / 2, -(plan.y0 + plan.y1) / 2);
            if (lay != null)
            {
                // (in one of the big land's towns)
                lay.Again(Town.Town.One.Plan.buildings, UnityEngine.Rect.MinMaxRect(-plan.x1, -plan.y1, -plan.x0, -plan.y0)); var q = Samples(w.Big, -plan.x1 - 1, -plan.y1 - 1, -plan.x0 + 1, -plan.y0 + 1); w.Big.LandChanged(q); Levels(w, q); foreach (var t in Standing(w)) Solid(w, t, q); Invalidate(w, q); Physics.SyncTransforms();
                Debug.Log($"[Ground] laid again over {q.width / 2} by {q.height / 2} m ({lay.name}) in {(Time.realtimeSinceStartup - t0) * 1000:0} ms"); Changed?.Invoke(); return;
            }
            // (d: the same samples counted in the island's own field)
            var d = Samples(w.D, -plan.x1 - 14, -plan.y1 - 14, -plan.x0 + 14, -plan.y0 + 14); if (d.width <= 0 || d.height <= 0) return;
            var r = w.Big != null ? new RectInt(d.xMin + w.Big.Di, d.yMin + w.Big.Dj, d.width, d.height) : d;
            const int Band = 32;
            Parallel.For(0, (d.height + Band) / Band, s => { int y0 = d.yMin + s * Band, y1 = Mathf.Min(d.yMax, y0 + Band - 1); if (y0 <= y1) w.isle.Fill(new RectInt(d.xMin, y0, d.width, y1 - y0)); });
            LayStreet(w.D, _street, d);
            w.isle.Resample(d);
            w.Big?.IsleChanged(r);
            Levels(w, r);
            w.holes = Holes(w);
            foreach (var t in Standing(w)) Solid(w, t, r);
            Extra(w);
            Invalidate(w, r);
            Physics.SyncTransforms();
            Debug.Log($"[Ground] laid again over {r.width / 2} by {r.height / 2} m ({(street ? "the street" : "the island")}) in {(Time.realtimeSinceStartup - t0) * 1000:0} ms");
            Changed?.Invoke();
        }

        // ------------------------------------------------------------------ canals: which 4 m cells are cut

        /// <summary>The island's 4 m cell (TownLand.cut) a world point is in.</summary>
        static (int, int) CellOf(float x, float z) => (Mathf.FloorToInt((-x - TownPlan.X0) / TownLand.C), Mathf.FloorToInt((-z - TownPlan.Y0) / TownLand.C));
        static bool Cut(TownLand isle, int ci, int cj) => ci >= 0 && cj >= 0 && ci < isle.nx && cj < isle.ny && isle.cut[cj * isle.nx + ci];
        static bool CanalIn(W w, int i0, int j0, int ni, int nj)
        {
            var F = w.F; float x0 = F.X(i0), x1 = F.X(i0 + ni), z0 = F.Z(j0), z1 = F.Z(j0 + nj);
            foreach (var h in w.holes) if (h.canal && h.hi.x > x0 && h.lo.x < x1 && h.hi.y > z0 && h.lo.y < z1) return true;
            return false;
        }

        // ------------------------------------------------------------------ cutting shapes out

        struct P { public float x, z, y; public Vector3 n; }
        static P Mix(P a, P b, float t) => new P { x = a.x + (b.x - a.x) * t, z = a.z + (b.z - a.z) * t, y = a.y + (b.y - a.y) * t, n = Vector3.Lerp(a.n, b.n, t) };

        /// <summary>The part of a shape on the inside (left, as the hole goes round) or the outside of one of a hole's sides.</summary>
        static List<P> Half(List<P> poly, Vector2 a, Vector2 b, bool inside)
        {
            var o = new List<P>(poly.Count + 2); float ex = b.x - a.x, ez = b.y - a.y;
            for (int i = 0; i < poly.Count; i++)
            {
                P p = poly[i], q = poly[(i + 1) % poly.Count];
                float dp = ex * (p.z - a.y) - ez * (p.x - a.x), dq = ex * (q.z - a.y) - ez * (q.x - a.x);
                if (!inside) { dp = -dp; dq = -dq; }
                if (dp >= 0) o.Add(p);
                if ((dp > 0 && dq < 0) || (dp < 0 && dq > 0)) o.Add(Mix(p, q, dp / (dp - dq)));
            }
            return o;
        }
        static float Area(List<P> p)
        {
            if (p.Count < 3) return 0; float a = 0;
            for (int i = 0; i < p.Count; i++) { var u = p[i]; var v = p[(i + 1) % p.Count]; a += u.x * v.z - v.x * u.z; }
            return Mathf.Abs(a) * 0.5f;
        }
        /// <summary>A shape with every hole that reaches into it cut out: what is left, in convex pieces.</summary>
        static List<List<P>> Without(List<P> poly, List<Hole> holes)
        {
            var left = new List<List<P>> { poly };
            foreach (var h in holes)
            {
                var next = new List<List<P>>();
                foreach (var piece in left)
                {
                    var within = piece;
                    for (int e = 0; e < h.p.Length && within.Count > 2; e++) within = Half(within, h.p[e], h.p[(e + 1) % h.p.Length], true);
                    if (Area(within) < 1e-6f) { next.Add(piece); continue; }
                    within = piece;
                    for (int e = 0; e < h.p.Length; e++)
                    {
                        var off = Half(within, h.p[e], h.p[(e + 1) % h.p.Length], false);
                        if (Area(off) > 1e-5f) next.Add(off);
                        within = Half(within, h.p[e], h.p[(e + 1) % h.p.Length], true);
                        if (within.Count < 3) break;
                    }
                }
                left = next;
                if (left.Count == 0) break;
            }
            return left;
        }
        /// <summary>The parts of a line (0 to 1 along it) outside every hole.</summary>
        static List<(float, float)> Outside(Vector2 p, Vector2 q, List<Hole> holes)
        {
            var keep = new List<(float, float)> { (0f, 1f) };
            foreach (var h in holes)
            {
                // where the line is inside this hole (it is convex: one stretch at most)
                float t0 = 0, t1 = 1; var d = q - p;
                for (int e = 0; e < h.p.Length && t0 < t1; e++)
                {
                    Vector2 a = h.p[e], b = h.p[(e + 1) % h.p.Length]; float ex = b.x - a.x, ez = b.y - a.y;
                    float f0 = ex * (p.y - a.y) - ez * (p.x - a.x), fd = ex * d.y - ez * d.x;      // inside where f0 + t fd >= 0
                    if (Mathf.Abs(fd) < 1e-9f) { if (f0 < 0) t1 = -1; continue; }
                    float t = -f0 / fd; if (fd > 0) t0 = Mathf.Max(t0, t); else t1 = Mathf.Min(t1, t);
                }
                if (t1 - t0 < 1e-5f) continue;
                var next = new List<(float, float)>();
                foreach (var (a0, a1) in keep)
                {
                    if (t1 <= a0 || t0 >= a1) { next.Add((a0, a1)); continue; }
                    if (t0 > a0) next.Add((a0, t0));
                    if (t1 < a1) next.Add((t1, a1));
                }
                keep = next;
            }
            return keep;
        }

        // ------------------------------------------------------------------ one piece, as a mesh (off the main thread)

        sealed class Made { public long key; public int gen; public W w; public Vector3[] v, n; public int[] t0, t1; public Vector3 lo, hi; public bool empty; }

        static long Key(int L, int a, int b) => ((long)L << 48) | ((long)a << 24) | (uint)b;
        static (int L, int a, int b) Unkey(long k) => ((int)(k >> 48), (int)((k >> 24) & 0xFFFFFF), (int)(k & 0xFFFFFF));

        /// <summary>The ground over a stretch of samples (i0, j0, `step` samples a square, cx by cz squares), its holes cut
        /// out, with skirts (for a piece) and the canals' walls and beds.</summary>
        static Made Mesh(W w, GroundField F, int i0, int j0, int step, int cx, int cz, float skirt, bool walls, bool ground = true)
        {
            float h = GroundField.S * step, x0 = F.X(i0), z0 = F.Z(j0), x1 = x0 + cx * h, z1 = z0 + cz * h;
            var mine = w.holes.Where(q => q.hi.x > x0 && q.lo.x < x1 && q.hi.y > z0 && q.lo.y < z1).ToList();
            int gw = cx + 1, nv = gw * (cz + 1);
            // (which way is up: from half a square either side, so that what is seen from far is the lie of the land and not one
            // pebble in every sixteen; for the big land's far pieces, from the 8 m heights they are made of)
            int up = step <= 2 ? 1 : step < WorldField.Coarse || w.Big == null ? step / 2 : Math.Max(WorldField.Coarse, step / 2);
            var v = new List<Vector3>(nv + 64); var n = new List<Vector3>(nv + 64); var t = new List<int>(cx * cz * 6); var tq = new List<int>();
            for (int l = 0; l <= cz; l++)
                for (int k = 0; k <= cx; k++)
                {
                    int i = i0 + k * step, j = j0 + l * step;
                    v.Add(new Vector3(F.X(i), F.Get(i, j), F.Z(j))); n.Add(F.Normal(i, j, up));
                }
            P Pt(int k, int l) { var q = v[l * gw + k]; return new P { x = q.x, z = q.z, y = q.y, n = n[l * gw + k] }; }
            var near = new List<Hole>();
            for (int l = 0; l < cz && ground; l++)
                for (int k = 0; k < cx; k++)
                {
                    float cx0 = x0 + k * h, cz0 = z0 + l * h;
                    near.Clear();
                    foreach (var q in mine) if (q.hi.x > cx0 && q.lo.x < cx0 + h && q.hi.y > cz0 && q.lo.y < cz0 + h) near.Add(q);
                    int A = l * gw + k, B = A + 1, C = A + gw + 1, D = A + gw;
                    if (near.Count == 0) { t.Add(A); t.Add(C); t.Add(B); t.Add(A); t.Add(D); t.Add(C); continue; }
                    if (near.Any(q => Within(q, cx0, cz0, h))) continue;      // (all of it in one hole: nothing)
                    foreach (var tri in new[] { new List<P> { Pt(k, l), Pt(k + 1, l), Pt(k + 1, l + 1) }, new List<P> { Pt(k, l), Pt(k + 1, l + 1), Pt(k, l + 1) } })
                        foreach (var piece in Without(tri, near)) Fan(v, n, t, piece);
                }
            // skirts: down from every edge of the piece (both ways round), so nothing shows between it and a coarser one
            if (skirt > 0 && ground)
            {
                void Edge(int ka, int la, int dk, int dl, int count)
                {
                    for (int s = 0; s < count; s++)
                    {
                        P p = Pt(ka + dk * s, la + dl * s), q = Pt(ka + dk * (s + 1), la + dl * (s + 1));
                        foreach (var (u0, u1) in Outside(new Vector2(p.x, p.z), new Vector2(q.x, q.z), mine))
                        {
                            P a = Mix(p, q, u0), b = Mix(p, q, u1); int at = v.Count;
                            v.Add(new Vector3(a.x, a.y, a.z)); v.Add(new Vector3(b.x, b.y, b.z)); v.Add(new Vector3(b.x, b.y - skirt, b.z)); v.Add(new Vector3(a.x, a.y - skirt, a.z));
                            n.Add(a.n); n.Add(b.n); n.Add(b.n); n.Add(a.n);
                            t.Add(at); t.Add(at + 1); t.Add(at + 2); t.Add(at); t.Add(at + 2); t.Add(at + 3);
                            t.Add(at); t.Add(at + 2); t.Add(at + 1); t.Add(at); t.Add(at + 3); t.Add(at + 2);
                        }
                    }
                }
                Edge(0, 0, 1, 0, cx); Edge(0, cz, 1, 0, cx); Edge(0, 0, 0, 1, cz); Edge(cx, 0, 0, 1, cz);
            }
            // the canals: their beds, and a wall wherever a cut cell meets land that is in this stretch
            if (walls && w.isle != null && mine.Any(q => q.canal))
            {
                var isle = w.isle;
                float Surf(float x, float z)
                {
                    float u = (x - x0) / h, s = (z - z0) / h; int k = Mathf.Clamp(Mathf.FloorToInt(u), 0, cx - 1), l = Mathf.Clamp(Mathf.FloorToInt(s), 0, cz - 1);
                    float fu = Mathf.Clamp01(u - k), fv = Mathf.Clamp01(s - l); int A = l * gw + k;
                    float a = v[A].y, b = v[A + 1].y, c = v[A + gw + 1].y, d = v[A + gw].y;
                    return fu >= fv ? a + (b - a) * fu + (c - b) * fv : a + (c - d) * fu + (d - a) * fv;
                }
                void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nn)
                {
                    int at = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d); for (int q = 0; q < 4; q++) n.Add(nn);
                    if (Vector3.Dot(Vector3.Cross(b - a, c - a), nn) < 0) tq.AddRange(new[] { at, at + 2, at + 1, at, at + 3, at + 2 }); else tq.AddRange(new[] { at, at + 1, at + 2, at, at + 2, at + 3 });
                }
                var (ca, cb) = CellOf(x1 - 0.01f, z1 - 0.01f); var (cc, cd) = CellOf(x0 + 0.01f, z0 + 0.01f);      // (the map runs the other way)
                int ci0 = Mathf.Min(ca, cc), ci1 = Mathf.Max(ca, cc), cj0 = Mathf.Min(cb, cd), cj1 = Mathf.Max(cb, cd);
                float By = TownPlan.BedCut;
                for (int cj = cj0; cj <= cj1; cj++)
                    for (int ci = ci0; ci <= ci1; ci++)
                    {
                        if (!Cut(isle, ci, cj)) continue;
                        // this cell in the world
                        float wx1 = -(TownPlan.X0 + ci * TownLand.C), wx0 = wx1 - TownLand.C, wz1 = -(TownPlan.Y0 + cj * TownLand.C), wz0 = wz1 - TownLand.C;
                        Quad(new Vector3(wx0, By, wz0), new Vector3(wx1, By, wz0), new Vector3(wx1, By, wz1), new Vector3(wx0, By, wz1), Vector3.up);
                        foreach (var (di, dj) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
                        {
                            if (Cut(isle, ci + di, cj + dj)) continue;
                            // the land beside it, and the line between them, in the world
                            float lx = (wx0 + wx1) / 2 - di * TownLand.C, lz = (wz0 + wz1) / 2 - dj * TownLand.C;
                            if (lx < x0 || lx > x1 || lz < z0 || lz > z1) continue;      // (the piece that has the land has the wall)
                            Vector3 into = new Vector3(di, 0, dj);      // from the land towards the water, in the world (map and world run opposite ways)
                            Vector2 e0, e1;
                            if (di != 0) { float ex = di < 0 ? wx1 : wx0; e0 = new Vector2(ex, wz0); e1 = new Vector2(ex, wz1); }
                            else { float ez = dj < 0 ? wz1 : wz0; e0 = new Vector2(wx0, ez); e1 = new Vector2(wx1, ez); }
                            // where the piece's surface bends along the line: its squares' sides and their diagonals
                            var at = new List<float> { 0, 1 }; bool alongX = di == 0; float fa = alongX ? e0.x : e0.y, fb = alongX ? e1.x : e1.y, o = alongX ? x0 : z0, fixedF = alongX ? (e0.y - z0) / h : (e0.x - x0) / h;
                            float frac = fixedF - Mathf.Floor(fixedF);
                            for (int mm = Mathf.CeilToInt((fa - o) / h - 1); mm <= Mathf.FloorToInt((fb - o) / h) + 1; mm++)
                                foreach (float g in new[] { o + mm * h, o + (mm + frac) * h })
                                { float tt = (g - fa) / (fb - fa); if (tt > 1e-5f && tt < 1 - 1e-5f) at.Add(tt); }
                            at.Sort();
                            for (int s = 0; s + 1 < at.Count; s++)
                            {
                                if (at[s + 1] - at[s] < 1e-5f) continue;
                                var pa = Vector2.Lerp(e0, e1, at[s]); var pb = Vector2.Lerp(e0, e1, at[s + 1]);
                                Quad(new Vector3(pa.x, Surf(pa.x, pa.y), pa.y), new Vector3(pb.x, Surf(pb.x, pb.y), pb.y), new Vector3(pb.x, By, pb.y), new Vector3(pa.x, By, pa.y), into);
                            }
                        }
                    }
            }
            var m = new Made { v = v.ToArray(), n = n.ToArray(), t0 = t.ToArray(), t1 = tq.ToArray() };
            m.empty = m.t0.Length == 0 && m.t1.Length == 0;
            if (!m.empty) { Vector3 lo = m.v[0], hi = m.v[0]; foreach (var q in m.v) { lo = Vector3.Min(lo, q); hi = Vector3.Max(hi, q); } m.lo = lo; m.hi = hi; }
            return m;
        }

        /// <summary>A convex piece as triangles, facing up.</summary>
        static void Fan(List<Vector3> v, List<Vector3> n, List<int> t, List<P> piece)
        {
            if (piece.Count < 3) return;
            int at = v.Count;
            foreach (var p in piece) { v.Add(new Vector3(p.x, p.y, p.z)); n.Add(p.n.normalized); }
            for (int k = 1; k + 1 < piece.Count; k++)
            {
                var cr = Vector3.Cross(v[at + k] - v[at], v[at + k + 1] - v[at]);
                if (cr.sqrMagnitude < 1e-14f) continue;
                if (cr.y >= 0) { t.Add(at); t.Add(at + k); t.Add(at + k + 1); } else { t.Add(at); t.Add(at + k + 1); t.Add(at + k); }
            }
        }

        static Made Piece(W w, int L, int a, int b)
        {
            var l = w.lev[L]; int step = 1 << L, i0 = a * l.span, j0 = b * l.span;
            int cx = Math.Min(Cells, (w.F.W - 1 - i0) / step), cz = Math.Min(Cells, (w.F.H - 1 - j0) / step);
            if (cx <= 0 || cz <= 0) return new Made { empty = true };
            int k = a + b * l.na;
            // (all of it deep under the sea, nothing standing in it: the water hides it)
            if (w.isle != null && l.hi[k] < TownPlan.Sea - 5.9f && !CanalIn(w, i0, j0, cx * step, cz * step)) return new Made { empty = true };
            float up = L < Lmax ? w.lev[L + 1].err[(a / 2) + (b / 2) * w.lev[L + 1].na] : l.err[k];
            var F = w.Big != null && L <= 3 ? w.Big.Around(i0, j0) : w.F;      // (near: the page it is on, made here if nobody has yet)
            return Mesh(w, F, i0, j0, step, cx, cz, 0.15f + 2f * (l.err[k] + up), true);
        }

        // ------------------------------------------------------------------ what is stood on (its tiles: Ground.Solid.cs)

        /// <summary>A point is inside a hole (or on its edge).</summary>
        static bool Inside(Hole h, float x, float z)
        {
            if (x < h.lo.x || x > h.hi.x || z < h.lo.y || z > h.hi.y) return false;
            for (int e = 0; e < h.p.Length; e++) { Vector2 a = h.p[e], b = h.p[(e + 1) % h.p.Length]; if ((b.x - a.x) * (z - a.y) - (b.y - a.y) * (x - a.x) < -1e-6f) return false; }
            return true;
        }
        /// <summary>A square wholly inside one hole (it is convex: its four corners are enough).</summary>
        static bool Within(Hole h, float x, float z, float s) => Inside(h, x, z) && Inside(h, x + s, z) && Inside(h, x + s, z + s) && Inside(h, x, z + s);

        /// <summary>A hole reaches into this square (more than a sliver of it).</summary>
        static bool Touches(Hole h, float x, float z, float s)
        {
            if (h.hi.x <= x || h.lo.x >= x + s || h.hi.y <= z || h.lo.y >= z + s) return false;
            if (Within(h, x, z, s)) return true;
            var sq = new List<P> { new P { x = x, z = z }, new P { x = x + s, z = z }, new P { x = x + s, z = z + s }, new P { x = x, z = z + s } };
            for (int e = 0; e < h.p.Length && sq.Count > 2; e++) sq = Half(sq, h.p[e], h.p[(e + 1) % h.p.Length], true);
            return Area(sq) > 1e-6f;
        }

        /// <summary>What else is solid: the exact ground in the squares a house or a pool only partly takes, and the canals'
        /// walls and beds (at the full half metre).</summary>
        static void Extra(W w, (List<Vector3> v, List<Vector3> n, List<int> t)? made = null)
        {
            if (w.extra != null) { var mf = w.extra.GetComponent<MeshCollider>(); if (mf != null && mf.sharedMesh != null) Destroy(mf.sharedMesh); Destroy(w.extra); w.extra = null; }
            var (v, n, t) = made ?? ExtraShape(w);
            if (t.Count == 0) return;
            var me = new UnityEngine.Mesh { name = "Ground exact", indexFormat = IndexFormat.UInt32 };
            me.SetVertices(v); me.SetNormals(n); me.SetTriangles(t, 0); me.RecalculateBounds();
            w.extra = new GameObject("Ground exact"); w.extra.transform.SetParent(w.root.transform, false);
            w.extra.AddComponent<MeshCollider>().sharedMesh = me;
        }
        /// <summary>Extra's shape (safe away from the main thread).</summary>
        static (List<Vector3>, List<Vector3>, List<int>) ExtraShape(W w)
        {
            var F = w.F; var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            var exact = w.holes.Where(h => !h.canal).ToList();
            var done = new HashSet<(int, int)>();
            foreach (var h in exact)
            {
                int i0 = Mathf.Max(0, F.I(h.lo.x)), i1 = Mathf.Min(F.W - 2, F.I(h.hi.x)), j0 = Mathf.Max(0, F.J(h.lo.y)), j1 = Mathf.Min(F.H - 2, F.J(h.hi.y));
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        if (done.Contains((i, j))) continue;
                        float x = F.X(i), z = F.Z(j);
                        var near = exact.Where(q => Touches(q, x, z, GroundField.S)).ToList();
                        if (near.Count == 0) continue;
                        done.Add((i, j));
                        if (near.Any(q => Within(q, x, z, GroundField.S))) continue;
                        // (and not if a canal has it)
                        if (w.holes.Any(q => q.canal && x + 0.25f > q.lo.x && x + 0.25f < q.hi.x && z + 0.25f > q.lo.y && z + 0.25f < q.hi.y)) continue;
                        P At(int di, int dj) => new P { x = F.X(i + di), z = F.Z(j + dj), y = F.Get(i + di, j + dj), n = Vector3.up };
                        foreach (var tri in new[] { new List<P> { At(0, 0), At(1, 0), At(1, 1) }, new List<P> { At(0, 0), At(1, 1), At(0, 1) } })
                            foreach (var piece in Without(tri, near)) Fan(v, n, t, piece);
                    }
            }
            if (w.isle != null)
            {
                // the canal walls and beds, as finely as the ground is
                foreach (var h in w.holes.Where(q => q.canal))
                {
                    var r = Samples(F, h.lo.x - 4.5f, h.lo.y - 4.5f, h.hi.x + 4.5f, h.hi.y + 4.5f);
                    if (r.width <= 0 || r.height <= 0) continue;
                    var c = Mesh(w, F, r.xMin, r.yMin, 1, r.width, r.height, 0, true, false);
                    // only the walls and beds of it
                    var map = new Dictionary<int, int>();
                    foreach (var k in c.t1) { if (!map.TryGetValue(k, out var to)) { to = v.Count; map[k] = to; v.Add(c.v[k]); n.Add(c.n[k]); } t.Add(to); }
                }
            }
            return (v, n, t);
        }

        // ------------------------------------------------------------------ what is seen

        sealed class Entry { public UnityEngine.Mesh mesh; public bool empty, ready, building; public int gen = 1, built; public float used; public Vector3 lo, hi; }
        static readonly Dictionary<long, Entry> _cache = new Dictionary<long, Entry>();
        static readonly Dictionary<long, GameObject> _shown = new Dictionary<long, GameObject>();
        static readonly Stack<GameObject> _spare = new Stack<GameObject>();
        static readonly Queue<Made> _done = new Queue<Made>(); static readonly object _gate = new object();
        static readonly List<(float d, long k)> _want = new List<(float, long)>();
        static int _jobs; static Vector3 _eye = new Vector3(1e9f, 0, 0); static float _k; static bool _again = true;

        /// <summary>Everything about the pieces made so far forgotten (a new ground).</summary>
        void Forget()
        {
            foreach (var e in _cache.Values) if (e.mesh != null) Destroy(e.mesh);
            _cache.Clear();
            foreach (var go in _shown.Values) { go.SetActive(false); _spare.Push(go); }
            _shown.Clear(); lock (_gate) _done.Clear(); _again = true;
        }

        void Invalidate(W w, RectInt r)
        {
            foreach (var kv in _cache)
            {
                var (L, a, b) = Unkey(kv.Key); var l = w.lev[L];
                int i0 = a * l.span, j0 = b * l.span;
                if (i0 > r.xMax + 1 || i0 + l.span < r.xMin - 1 || j0 > r.yMax + 1 || j0 + l.span < r.yMin - 1) continue;
                kv.Value.gen++;
            }
            _again = true;
        }

        Entry E(long k) { if (!_cache.TryGetValue(k, out var e)) _cache[k] = e = new Entry(); return e; }
        bool Has(long k) => _cache.TryGetValue(k, out var e) && e.ready;
        bool Exists(W w, int L, int a, int b) { var l = w.lev[L]; return a >= 0 && b >= 0 && a < l.na && b < l.nb && a * l.span < w.F.W - 1 && b * l.span < w.F.H - 1; }

        float Dist(W w, int L, int a, int b)
        {
            var l = w.lev[L]; int k = a + b * l.na; float s = l.span * GroundField.S, x0 = w.F.X0 + a * s, z0 = w.F.Z0 + b * s;
            float dx = Mathf.Max(Mathf.Max(x0 - _eye.x, 0), _eye.x - (x0 + s)), dz = Mathf.Max(Mathf.Max(z0 - _eye.z, 0), _eye.z - (z0 + s)), dy = Mathf.Max(Mathf.Max(l.lo[k] - _eye.y, 0), _eye.y - l.hi[k]);      // (not Max(a, b, c): an array every call)
            return Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
        }
        /// <summary>(On the big land, what is far off may stray a little more: up to two and a half times as much from a mile on.
        /// Its air is between, and it is rough ground, not walls and paving.)</summary>
        bool Split(W w, int L, int a, int b)
        {
            if (L == 0) return false; float d = Mathf.Max(Dist(w, L, a, b), 0.05f), far = w.Big != null && d > 250f ? 1f + Mathf.Min(1.5f, (d - 250f) / 900f) : 1f;
            return w.lev[L].err[a + b * w.lev[L].na] * _k > Tau * far * d;
        }

        readonly HashSet<long> _now = new HashSet<long>(); readonly HashSet<long> _keep = new HashSet<long>();

        /// <summary>Which pieces to show from where the eye is: split while a piece would stray too far on the screen, but
        /// only into pieces that are ready (the rest are asked for, nearest first); never anything missing.</summary>
        void Select(W w)
        {
            _now.Clear(); _keep.Clear(); _want.Clear();
            var top = w.lev[Lmax];
            for (int b = 0; b < top.nb; b++) for (int a = 0; a < top.na; a++) if (Exists(w, Lmax, a, b)) Visit(w, Lmax, a, b);
            _want.Sort((x, y) => x.d.CompareTo(y.d));
        }
        void Ask(W w, int L, int a, int b) { long k = Key(L, a, b); var e = E(k); e.used = Time.unscaledTime;      // (asked for: not let go again before whoever asked can show it)
            if ((!e.ready || e.built != e.gen) && !e.building) _want.Add((Dist(w, L, a, b) - L * 8, k)); }
        void Visit(W w, int L, int a, int b)
        {
            long k = Key(L, a, b); _keep.Add(k);
            var e = E(k); e.used = Time.unscaledTime;
            if (e.ready && e.built != e.gen) Ask(w, L, a, b);
            if (Split(w, L, a, b))
            {
                bool all = true;
                for (int q = 0; q < 4; q++) { int ca = a * 2 + (q & 1), cb = b * 2 + (q >> 1); if (Exists(w, L - 1, ca, cb) && !Has(Key(L - 1, ca, cb))) { all = false; Ask(w, L - 1, ca, cb); } }
                if (all || !e.ready) { for (int q = 0; q < 4; q++) { int ca = a * 2 + (q & 1), cb = b * 2 + (q >> 1); if (Exists(w, L - 1, ca, cb)) Visit(w, L - 1, ca, cb); } return; }
                _now.Add(k); return;
            }
            if (e.ready) { _now.Add(k); return; }
            // not ready (coming back together from finer pieces): ask for it, and show what was there until it is
            Ask(w, L, a, b);
            if (L == 0) return;
            for (int q = 0; q < 4; q++) { int ca = a * 2 + (q & 1), cb = b * 2 + (q >> 1); if (Exists(w, L - 1, ca, cb)) Shown(w, L - 1, ca, cb); }
        }
        /// <summary>The ready pieces covering this one, finest last shown.</summary>
        void Shown(W w, int L, int a, int b)
        {
            long k = Key(L, a, b); _keep.Add(k);
            if (Has(k)) { _now.Add(k); return; }
            if (L == 0) return;
            for (int q = 0; q < 4; q++) { int ca = a * 2 + (q & 1), cb = b * 2 + (q >> 1); if (Exists(w, L - 1, ca, cb)) Shown(w, L - 1, ca, cb); }
        }

        void Show(W w)
        {
            var gone = _shown.Keys.Where(k => !_now.Contains(k)).ToList();
            foreach (var k in gone) { var go = _shown[k]; go.SetActive(false); _spare.Push(go); _shown.Remove(k); }
            foreach (var k in _now)
            {
                var e = _cache[k];
                if (e.empty) continue;
                if (!_shown.TryGetValue(k, out var go))
                {
                    go = _spare.Count > 0 ? _spare.Pop() : New();
                    _shown[k] = go;
                }
                var mf = go.GetComponent<MeshFilter>();
                if (mf.sharedMesh != e.mesh)
                {
                    mf.sharedMesh = e.mesh;
                    var mr = go.GetComponent<MeshRenderer>();
                    mr.sharedMaterials = e.mesh.subMeshCount > 1 ? new[] { w.ground, w.quay } : new[] { w.ground };
                }
                if (!go.activeSelf) go.SetActive(true);
            }
        }
        GameObject New()
        {
            var go = new GameObject("Ground piece"); go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>(); var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = true; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        void Start1(W w, long k)
        {
            var e = E(k); e.building = true; int gen = e.gen; var (L, a, b) = Unkey(k);
            Interlocked();
            Task.Run(() =>
            {
                Made m;
                try { m = Piece(w, L, a, b); } catch (Exception ex) { Debug.LogWarning("[Ground] piece " + L + " " + a + " " + b + ": " + ex.Message); m = new Made { empty = true }; }
                m.key = k; m.gen = gen; m.w = w;
                lock (_gate) { _done.Enqueue(m); _jobs--; }
            });
        }
        static void Interlocked() { lock (_gate) _jobs++; }

        void Take(Made m)
        {
            if (m.w != _w || !_cache.TryGetValue(m.key, out var e)) return;
            e.building = false;
            if (m.gen != e.gen) return;      // (made from heights since changed: it will be asked for again)
            if (e.mesh != null) { Destroy(e.mesh); e.mesh = null; }
            e.empty = m.empty; e.built = m.gen; e.ready = true;
            if (!m.empty)
            {
                var me = new UnityEngine.Mesh { name = "Ground " + Unkey(m.key), indexFormat = m.v.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                me.SetVertices(m.v); me.SetNormals(m.n);
                me.subMeshCount = m.t1.Length > 0 ? 2 : 1;
                me.SetTriangles(m.t0, 0, false); if (m.t1.Length > 0) me.SetTriangles(m.t1, 1, false);
                var bb = new Bounds(); bb.SetMinMax(m.lo, m.hi); me.bounds = bb;
                me.UploadMeshData(true);
                e.mesh = me;
            }
            _again = true;
        }

        /// <summary>Everything wanted from where the eye is now made at once (while loading, and when a new ground stands).</summary>
        void Settle()
        {
            var w = _w; if (w == null) return;
            if (!Eye()) return;
            for (int round = 0; round < 14; round++)
            {
                Select(w);
                if (_want.Count == 0) break;
                var keys = _want.Select(x => x.k).Distinct().ToList();
                var made = new Made[keys.Count];
                foreach (var k in keys) { var e = E(k); e.building = true; }
                var gens = keys.Select(k => _cache[k].gen).ToArray();
                Parallel.For(0, keys.Count, i => { var (L, a, b) = Unkey(keys[i]); var m = Piece(w, L, a, b); m.key = keys[i]; m.gen = gens[i]; m.w = w; made[i] = m; });
                foreach (var m in made) Take(m);
            }
            Select(w); Show(w);
        }

        bool Eye()
        {
            var cam = Camera.main; if (cam == null) return false;
            _eye = cam.transform.position;
            _k = cam.orthographic ? Screen.height / (2f * Mathf.Max(0.01f, cam.orthographicSize)) * 1f : Screen.height / (2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
            if (cam.orthographic) _eye = cam.transform.position;      // (seen from straight above: distance doesn't shrink it, but a map is coarse anyway)
            return true;
        }

        Vector3 _lastEye = new Vector3(1e9f, 0, 0); float _lastK, _lastLook;
        void Update() { using (Hitches.Took("ground")) Every(); }
        void Every()
        {
            var w = _w; if (w == null || w.lev == null) return;
            Underfoot(w);
            if (Blind) return;
            // what the workers have made
            var t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 0.003f) { Made m; lock (_gate) { if (_done.Count == 0) break; m = _done.Dequeue(); } Take(m); }
            if (!Eye()) return;
            // (looked through again at most thirty times a second, unless the eye has jumped: how far off everything is hardly changes sooner)
            float went = (_eye - _lastEye).sqrMagnitude;
            if (went > 100f || Mathf.Abs(_k - _lastK) > 1f || (_again || went > 0.04f) && Time.unscaledTime - _lastLook > 0.033f)
            {
                _again = false; _lastEye = _eye; _lastK = _k; _lastLook = Time.unscaledTime;
                Select(w); Show(w);
                Trim();
            }
            // more made, nearest first
            int busy; lock (_gate) busy = _jobs;
            foreach (var (d, k) in _want)
            {
                if (busy >= 8) break;
                var e = E(k); if (e.building || (e.ready && e.built == e.gen)) continue;
                Start1(w, k); busy++;
            }
        }

        /// <summary>Pieces not seen for a while, and not over or under one that is, let go.</summary>
        void Trim()
        {
            _w.Big?.Trim();
            int most = _keep.Count + 1400; if (_cache.Count < most + 600) return;      // (what is in use, and some of what was just now)
            var old = _cache.Where(kv => !_keep.Contains(kv.Key) && !kv.Value.building && Time.unscaledTime - kv.Value.used > 4f).OrderBy(kv => kv.Value.used).Take(_cache.Count - most).Select(kv => kv.Key).ToList();
            foreach (var k in old) { var e = _cache[k]; if (e.mesh != null) Destroy(e.mesh); _cache.Remove(k); }
        }

        /// <summary>For the tests: how many pieces are shown at each level, and how many are still being made.</summary>
        public static string Shown()
        {
            var by = new int[Lmax + 1]; long tris = 0;
            foreach (var k in _shown.Keys) { by[Unkey(k).L]++; var e = _cache[k]; if (e.mesh != null) tris += e.mesh.GetIndexCount(0) / 3; }
            int busy; lock (_gate) busy = _jobs;
            return $"{_shown.Count} pieces ({string.Join(", ", Enumerable.Range(0, Lmax + 1).Where(L => by[L] > 0).Select(L => $"{by[L]} at {GroundField.S * (1 << L)} m"))}), {tris / 1000}k triangles, {busy} being made, {_want.Count} wanted, {_cache.Count} kept";
        }
        /// <summary>For the tests: the piece shown over a point, how far it may stray and what that comes to on the screen.</summary>
        public static string ShownAt(Vector3 p)
        {
            var w = _w; if (w == null || One == null) return "no ground";
            foreach (var k in _shown.Keys)
            {
                var (L, a, b) = Unkey(k); var l = w.lev[L]; float s = l.span * GroundField.S, x0 = w.F.X0 + a * s, z0 = w.F.Z0 + b * s;
                if (p.x < x0 || p.x > x0 + s || p.z < z0 || p.z > z0 + s) continue;
                float err = l.err[a + b * l.na], d = One.Dist(w, L, a, b);
                return $"shown by a piece of {GroundField.S * (1 << L)} m squares straying up to {err * 100:0.0} cm, {d:0} m from the eye: {err * _k / Mathf.Max(d, 0.05f):0.00} px on a screen {Screen.height} high";
            }
            return "no piece shown there";
        }
        /// <summary>For the tests: everything wanted made now.</summary>
        public static void SettleNow() { if (One != null) One.Settle(); }

        // ------------------------------------------------------------------ for others

        static Material _sand, _flag, _cob, _snow, _grit;
        /// <summary>What a foot comes down on, at a spot on the ground (for footsteps): grass, sand, flagstones or cobbles.</summary>
        public static Material MaterialAt(Vector3 world)
        {
            var w = _w; var grass = StreetBuilder.Grass;
            if (w == null || w.isle == null) return grass;
            if (_flag == null) { _flag = StreetBuilder.Flagstones; _cob = StreetBuilder.Cobbles; _sand = new Material(StreetBuilder.Flagstones) { name = "sand" }; }
            var p = PlanDoc.Plan(world); var s = TownLand.MapScale;
            if (_street != null && p.x > _street.ext.x0 && p.x < _street.ext.x1 && p.y > _street.ext.y0 && p.y < _street.ext.y1) return grass;
            int x = Mathf.FloorToInt((p.x - TownPlan.X0) / s.x), y = Mathf.FloorToInt((p.y - TownPlan.Y0) / s.y);
            if (w.Big != null && BigLand.Own(world.x, world.z) < 0.5f) return Wild(world);
            if (x < 0 || y < 0 || x >= TownLand.MW || y >= TownLand.MH) return _sand;
            var c = w.isle.map[y * TownLand.MW + x];
            if (c.a > 127) return grass;
            if (c.r > 127) return _flag;
            if (c.g > 127) return _cob;
            if (c.b > 127 || world.y < TownPlan.Sea + 0.1f) return _sand;
            return grass;
        }

        /// <summary>What a foot comes down on in the big land: sand on its beaches and dunes and under water, snow where it lies,
        /// grit on a road and on the black land, stone where it is bare rock, and otherwise what grows there.</summary>
        static Material Wild(Vector3 at)
        {
            if (at.y < TownPlan.Sea + 0.1f) return _sand;
            if (_snow == null) { _snow = new Material(StreetBuilder.Flagstones) { name = "snow" }; _grit = new Material(StreetBuilder.Flagstones) { name = "gravel" }; }
            var c = BigLand.CoverAt(at.x, at.z); if (c.x > 0.45f) return _snow;
            if (BigLand.RoadOut(at.x, at.z) < 0f || BigLand.TrailOut(at.x, at.z) < -0.3f) return _grit;
            if (TownLays.At(at.x, at.z) is TownLay lay) { var use = lay.UseAt(at.x, at.z); if (use == TownLay.Use.Paved) return _cob; if (lay.LaneOut(at.x, at.z) < 0f || use == TownLay.Use.Yard || use == TownLay.Use.Kitchen || use == TownLay.Use.Allotments || use == TownLay.Use.Cabbages) return _grit; }      // (a town's squares, its lanes, and dug earth)
            if (c.z > 0.5f) return _sand; var k = BigLand.KindOf(at.x, at.z);
            if (k == BigLand.Kind.dunes || k == BigLand.Kind.canyon && c.y < 0.2f) return _sand;
            if (k == BigLand.Kind.fire) return _grit; if (c.w > 0.5f) return _cob;
            return StreetBuilder.Grass;
        }

        // (the shape is kept until the ground changes: making it is the long part of gathering a map's shapes, tens of
        // milliseconds, and several maps are drawn from the same one: the street's people's, a companion's, the one the
        // way to a waypoint is read off. Whoever can wait asks NavReady first, and it is worked out on another thread.)
        static readonly Dictionary<Bounds, UnityEngine.Mesh> _navKept = new Dictionary<Bounds, UnityEngine.Mesh>();
        static readonly Dictionary<Bounds, Task<Made>> _navMaking = new Dictionary<Bounds, Task<Made>>();
        static readonly List<(UnityEngine.Mesh shape, float at)> _navOld = new List<(UnityEngine.Mesh, float)>();
        static bool _navHooked;
        /// <summary>For checking: how many times the ground's shape for a map has been made.</summary>
        public static int NavMade { get; private set; }
        static void NavForget()
        {
            foreach (var m in _navKept.Values) if (m != null) _navOld.Add((m, Time.realtimeSinceStartup));
            _navKept.Clear(); _navMaking.Clear();      // (what is being worked out is of the ground as it was: let go)
        }
        static void NavHouseKeep()
        {
            if (!_navHooked) { _navHooked = true; Changed += NavForget; }
            // (a shape the ground has outgrown may still be being read by a map that is being drawn: thrown away a minute later)
            for (int i = _navOld.Count - 1; i >= 0; i--)
                if (Time.realtimeSinceStartup - _navOld[i].at > 60f) { if (_navOld[i].shape != null) Destroy(_navOld[i].shape); _navOld.RemoveAt(i); }
        }
        static Made NavShape(W w, Bounds b)
        {
            var r = Samples(w.F, b.min.x, b.min.z, b.max.x, b.max.z);
            if (r.width <= 0 || r.height <= 0) return null;
            var m = Mesh(w, w.F, r.xMin, r.yMin, 1, r.width, r.height, 0, true);
            if (m.empty) return null;
            m.t0 = m.t0.Concat(m.t1).ToArray(); m.t1 = null;
            return m;
        }
        static UnityEngine.Mesh NavKeep(Bounds b, Made m)
        {
            if (m == null) return null;
            var me = new UnityEngine.Mesh { name = "Ground for a map", indexFormat = IndexFormat.UInt32 };
            me.SetVertices(m.v); me.SetNormals(m.n); me.subMeshCount = 1;
            me.SetTriangles(m.t0, 0); me.RecalculateBounds();
            _navKept[b] = me; NavMade++;
            return me;
        }

        /// <summary>Is the ground's shape for a map over this box made, so that NavSources hands it out without holding
        /// the game up? If not, it is being worked out on another thread from now: ask again next frame.</summary>
        public static bool NavReady(Bounds b)
        {
            var w = _w; if (w == null) return true;      // (no ground: nothing to wait for)
            NavHouseKeep();
            if (_navKept.TryGetValue(b, out var me) && me != null) return true;
            if (!_navMaking.TryGetValue(b, out var job)) { _navMaking[b] = Task.Run(() => NavShape(w, b)); return false; }
            if (!job.IsCompleted) return false;
            _navMaking.Remove(b);
            if (job.IsFaulted) { Debug.LogError("[Ground] the shape for a map: " + job.Exception.InnerException); return true; }      // (NavSources makes it itself, and says what is wrong)
            NavKeep(b, job.Result);
            return true;
        }

        /// <summary>The ground over a box, as the companions' and shopkeepers' maps want it: its own half-metre squares, holes
        /// cut out, canal walls standing. The same shape is handed out until the ground changes.</summary>
        public static void NavSources(List<NavMeshBuildSource> into, Bounds b)
        {
            var w = _w; if (w == null) return;
            NavHouseKeep();
            if (!_navKept.TryGetValue(b, out var me) || me == null) me = NavKeep(b, NavShape(w, b));      // (not asked for ahead: made here and now)
            if (me == null) return;
            into.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Mesh, sourceObject = me, transform = Matrix4x4.identity, area = 0 });
        }
    }
}
