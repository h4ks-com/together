using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Together.World;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// Swimming pools: any outline, dug into the garden or a floor with ground under it, with a depth at each end, tiles,
    /// an edging, round steps at the shallow end, and lights. A pool is a placed thing like any other, its whole design
    /// written in its id ("pool#...", see PoolSpec), so saving, sharing, undo and removing are the house's own.
    /// </summary>
    public class PoolSpec
    {
        public List<Vector2> points = new List<Vector2>();      // in metres about the pool's middle: x, and z (the game's, not the map's)
        public bool round;                                      // corners drawn out into curves
        public float shallow = 1.0f, deep = 2.0f;
        public string tiles = "mosaic@sky", edging = "flags";
        public bool steps = true, lights = true, brim;          // brim: the water stands level with the edge
        public bool turned;                                     // the deep end is at the other end
        public bool pond;                                       // a garden pond: an earth bed shelving in from the bank, stones, reeds and lilies, fish

        public static readonly (string id, string name)[] Edgings = { ("flags", "flagstones"), ("stone", "smooth stone"), ("boards", "wooden boards"), ("tiles", "tiles"), ("slim", "a slim lip") };
        public static readonly (string id, string name)[] Tiles =
        {
            ("mosaic@sky", "sky mosaic"), ("mosaic@sea", "sea mosaic"), ("mosaic@midnight", "midnight mosaic"), ("mosaic@pearl", "pearl mosaic"), ("mosaic@blush", "blush mosaic"), ("mosaic@mint", "mint mosaic"), ("mosaic@lilac", "lilac mosaic"),
            ("penny@white", "white penny rounds"), ("penny@mint", "mint penny rounds"), ("penny@black", "black penny rounds"), ("hex@white_and_mint", "honeycomb, white and mint"), ("hex@navy_and_gold", "honeycomb, navy and gold"),
            ("marble@white", "white marble"), ("marble@blue", "blue marble"), ("marble@pink", "pink marble"),
        };

        public static bool Is(string id) => id != null && id.StartsWith("pool#");

        public string Id
        {
            get
            {
                string pts = string.Join(";", points.Select(p => Mathf.RoundToInt(p.x * 100) + "," + Mathf.RoundToInt(p.y * 100)));
                return $"pool#{pts}|d={Mathf.RoundToInt(shallow * 100)},{Mathf.RoundToInt(deep * 100)}|t={tiles}|e={edging}|o={(round ? "r" : "")}{(steps ? "s" : "")}{(lights ? "l" : "")}{(brim ? "b" : "")}{(turned ? "t" : "")}{(pond ? "p" : "")}";
            }
        }

        public static PoolSpec Read(string id)
        {
            if (!Is(id)) return null;
            var s = new PoolSpec { steps = false, lights = false };
            try
            {
                var parts = id.Substring(5).Split('|');
                foreach (var p in parts[0].Split(';')) { var xy = p.Split(','); s.points.Add(new Vector2(int.Parse(xy[0], CultureInfo.InvariantCulture), int.Parse(xy[1], CultureInfo.InvariantCulture)) / 100f); }
                foreach (var p in parts.Skip(1))
                {
                    string v = p.Substring(2);
                    switch (p[0])
                    {
                        case 'd': var d = v.Split(','); s.shallow = Mathf.Clamp(int.Parse(d[0]) / 100f, 0.3f, 4f); s.deep = Mathf.Clamp(int.Parse(d[1]) / 100f, 0.3f, 4f); break;
                        case 't': s.tiles = v; break;
                        case 'e': s.edging = v; break;
                        case 'o': s.round = v.Contains('r'); s.steps = v.Contains('s'); s.lights = v.Contains('l'); s.brim = v.Contains('b'); s.turned = v.Contains('t'); s.pond = v.Contains('p'); break;
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("[Pool] couldn't read " + id + ": " + e.Message); return null; }
            return s.points.Count >= 3 && s.points.Count <= 64 ? s : null;
        }

        public PoolSpec Copy() => Read(Id);

        // ------------------------------------------------------------------ its shape

        List<Vector2> _outline; Vector2 _along; float _t0, _t1;

        /// <summary>The edge as it is built: corners rounded if so chosen, always anticlockwise seen with z up the page.</summary>
        public List<Vector2> Outline
        {
            get
            {
                if (_outline != null) return _outline;
                var o = new List<Vector2>(points);
                if (Area(o) < 0) o.Reverse();
                if (round)
                    for (int k = 0; k < (o.Count > 20 ? 1 : o.Count > 10 ? 2 : 3); k++)
                    {
                        var n = new List<Vector2>();
                        for (int i = 0; i < o.Count; i++) { var a = o[i]; var b = o[(i + 1) % o.Count]; n.Add(Vector2.Lerp(a, b, 0.25f)); n.Add(Vector2.Lerp(a, b, 0.75f)); }
                        o = n;
                    }
                _outline = o;
                // the way it deepens: along its longest reach
                float best = 0; _along = Vector2.right;
                for (int d = 0; d < 180; d += 5)
                {
                    var dir = new Vector2(Mathf.Cos(d * Mathf.Deg2Rad), Mathf.Sin(d * Mathf.Deg2Rad));
                    float lo = o.Min(p => Vector2.Dot(p, dir)), hi = o.Max(p => Vector2.Dot(p, dir));
                    if (hi - lo > best + 0.05f) { best = hi - lo; _along = dir; }
                }
                // (a straight-sided pool deepens square to its sides, not corner to corner)
                if (!round)
                {
                    var longest = Enumerable.Range(0, o.Count).Select(i => o[(i + 1) % o.Count] - o[i]).OrderByDescending(e => e.sqrMagnitude).First().normalized;
                    if (Mathf.Abs(Vector2.Dot(longest, _along)) > 0.7f) _along = longest * Mathf.Sign(Vector2.Dot(longest, _along));
                }
                if (turned) _along = -_along;
                _t0 = o.Min(p => Vector2.Dot(p, _along)); _t1 = o.Max(p => Vector2.Dot(p, _along));
                return o;
            }
        }
        public Vector2 Along { get { var _ = Outline; return _along; } }
        /// <summary>Where along it (0 the shallow end, 1 the deep) a spot is.</summary>
        public float T(Vector2 p) { var _ = Outline; return Mathf.InverseLerp(_t0, _t1, Vector2.Dot(p, _along)); }
        /// <summary>Along the pool in metres, where it is this far from shallow to deep.</summary>
        public float Reach(float t) { var _ = Outline; return Mathf.Lerp(_t0, _t1, t); }
        public const float SlopeFrom = 0.3f, SlopeTo = 0.7f;
        public float Depth(Vector2 p) => pond ? DepthIn(EdgeDistance(p)) : Mathf.Lerp(shallow, deep, Mathf.InverseLerp(SlopeFrom, SlopeTo, T(p)));
        public float Level => pond ? -0.08f : brim ? 0.012f : -0.12f;

        /// <summary>How far inside the edge a spot is (negative: that far outside it).</summary>
        public float EdgeDistance(Vector2 p)
        {
            var o = Outline; float best = float.MaxValue;
            for (int i = 0; i < o.Count; i++)
            {
                Vector2 a = o[i], e = o[(i + 1) % o.Count] - a; float k = Mathf.Clamp01(Vector2.Dot(p - a, e) / Mathf.Max(1e-8f, e.sqrMagnitude));
                best = Mathf.Min(best, (a + e * k - p).sqrMagnitude);
            }
            best = Mathf.Sqrt(best);
            return Inside(o, p) ? best : -best;
        }
        float _inradius = -1; Vector2 _inmost;
        /// <summary>The spot in it furthest from its edge.</summary>
        public Vector2 Inmost { get { var _ = Inradius; return _inmost; } }
        /// <summary>How far from the edge its middle is (the furthest any spot in it is from the edge).</summary>
        public float Inradius
        {
            get
            {
                if (_inradius >= 0) return _inradius;
                var o = Outline; float x0 = o.Min(p => p.x), x1 = o.Max(p => p.x), y0 = o.Min(p => p.y), y1 = o.Max(p => p.y); float best = 0;
                for (int i = 0; i <= 24; i++) for (int j = 0; j <= 24; j++) { var q = new Vector2(Mathf.Lerp(x0, x1, i / 24f), Mathf.Lerp(y0, y1, j / 24f)); float d = EdgeDistance(q); if (d > best) { best = d; _inmost = q; } }
                return _inradius = best;
            }
        }
        /// <summary>A pond's shallows are reached this far in from its edge.</summary>
        public const float PondShelf = 0.5f;
        /// <summary>A pond's depth this far in from its edge: nothing at the bank, the shallows ("shallow") half a metre
        /// in, shelving on down to the middle ("deep").</summary>
        public float DepthIn(float d)
        {
            if (d <= 0) return 0;
            float S(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }
            float reach = Mathf.Clamp(Inradius - PondShelf, 0.3f, 2.2f);
            return d < PondShelf ? shallow * S(d / PondShelf) : shallow + (deep - shallow) * S((d - PondShelf) / reach);
        }

        public bool Inside(Vector2 p) => Inside(Outline, p);
        public static bool Inside(List<Vector2> o, Vector2 p)
        {
            bool c = false;
            for (int i = 0, j = o.Count - 1; i < o.Count; j = i++)
                if ((o[i].y > p.y) != (o[j].y > p.y) && p.x < (o[j].x - o[i].x) * (p.y - o[i].y) / (o[j].y - o[i].y) + o[i].x) c = !c;
            return c;
        }
        public static float Area(List<Vector2> o)
        {
            float a = 0;
            for (int i = 0; i < o.Count; i++) { var p = o[i]; var q = o[(i + 1) % o.Count]; a += p.x * q.y - q.x * p.y; }
            return a / 2;
        }

        /// <summary>The outline pushed outwards by so much.</summary>
        public static List<Vector2> Grow(List<Vector2> o, float by)
        {
            var r = new List<Vector2>(o.Count);
            for (int i = 0; i < o.Count; i++)
            {
                var a = o[(i + o.Count - 1) % o.Count]; var b = o[i]; var c = o[(i + 1) % o.Count];
                Vector2 e0 = (b - a).normalized, e1 = (c - b).normalized, n0 = new Vector2(e0.y, -e0.x), n1 = new Vector2(e1.y, -e1.x);
                var m = n0 + n1; float k = m.sqrMagnitude < 0.05f ? 1 : 2f / m.sqrMagnitude;
                r.Add(b + m * Mathf.Min(k, 1.6f) * by);
            }
            return r;
        }

        /// <summary>Does the outline cross itself?</summary>
        public static bool Crosses(List<Vector2> o)
        {
            float C(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            for (int i = 0; i < o.Count; i++)
                for (int j = i + 2; j < o.Count; j++)
                {
                    if (i == 0 && j == o.Count - 1) continue;
                    var a = o[i]; var b = o[(i + 1) % o.Count]; var c = o[j]; var d = o[(j + 1) % o.Count];
                    if (C(a, b, c) * C(a, b, d) < 0 && C(c, d, a) * C(c, d, b) < 0) return true;
                }
            return false;
        }

        /// <summary>The outline cut into triangles (its corners' numbers, three by three).</summary>
        public static List<int> Triangles(List<Vector2> o)
        {
            var left = Enumerable.Range(0, o.Count).ToList(); var t = new List<int>();
            float C(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            int guard = 0;
            while (left.Count > 3 && guard++ < 2000)
            {
                bool cut = false;
                for (int i = 0; i < left.Count; i++)
                {
                    int a = left[(i + left.Count - 1) % left.Count], b = left[i], c = left[(i + 1) % left.Count];
                    if (C(o[a], o[b], o[c]) <= 1e-7f) continue;
                    if (left.Any(k => k != a && k != b && k != c && C(o[a], o[b], o[k]) >= 0 && C(o[b], o[c], o[k]) >= 0 && C(o[c], o[a], o[k]) >= 0)) continue;
                    t.Add(a); t.Add(b); t.Add(c); left.RemoveAt(i); cut = true; break;
                }
                if (!cut) { left.RemoveAt(0); }      // (three in a line)
            }
            if (left.Count == 3) t.AddRange(left);
            return t;
        }

        // ------------------------------------------------------------------ ready-made

        /// <summary>Pond shapes (their corners, before they are rounded): a bean, a long kidney, a near-round.</summary>
        public static readonly (float, float)[][] PondShapes =
        {
            new[] { (-2.6f, -0.5f), (-2.0f, -1.6f), (-0.6f, -1.8f), (0.5f, -1.3f), (1.7f, -1.7f), (2.7f, -0.9f), (2.6f, 0.5f), (1.5f, 1.6f), (0.0f, 1.3f), (-1.4f, 1.8f), (-2.4f, 0.9f) },
            new[] { (-3.1f, -0.2f), (-2.5f, -1.5f), (-1.0f, -2.0f), (0.6f, -1.6f), (2.0f, -2.1f), (3.1f, -1.2f), (3.2f, 0.4f), (2.2f, 1.7f), (0.7f, 2.0f), (-0.6f, 1.4f), (-2.0f, 1.9f), (-3.0f, 1.1f) },
            new[] { (-2.5f, 0.1f), (-2.0f, -1.6f), (-0.4f, -2.5f), (1.5f, -2.1f), (2.6f, -0.5f), (2.2f, 1.4f), (0.7f, 2.5f), (-1.2f, 2.2f) },
        };
        /// <summary>A pond of one of the shapes, so many times its drawn size.</summary>
        public static PoolSpec Pond((float, float)[] shape, float size, float shallow, float deep) =>
            new PoolSpec { points = shape.Select(p => new Vector2(Mathf.Round(p.Item1 * size * 100) / 100, Mathf.Round(p.Item2 * size * 100) / 100)).ToList(), round = true, pond = true, shallow = shallow, deep = deep, steps = false, lights = false, edging = "slim" };

        public static List<(string id, string name, string about, PoolSpec spec)> Ready
        {
            get
            {
                List<Vector2> Box(float w, float d) => new List<Vector2> { new Vector2(-w / 2, -d / 2), new Vector2(w / 2, -d / 2), new Vector2(w / 2, d / 2), new Vector2(-w / 2, d / 2) };
                List<Vector2> Ring(float rx, float ry, int n) => Enumerable.Range(0, n).Select(i => new Vector2(Mathf.Cos(i * Mathf.PI * 2 / n) * rx, Mathf.Sin(i * Mathf.PI * 2 / n) * ry)).ToList();
                var kidney = new[] { (-4f, -1.2f), (-3.2f, -2.6f), (-1.2f, -2.8f), (0.4f, -1.9f), (2f, -2.2f), (3.7f, -2.2f), (4.4f, -0.4f), (3.8f, 1.6f), (1.8f, 2.5f), (-0.8f, 2.4f), (-3.2f, 1.6f) }.Select(p => new Vector2(p.Item1, p.Item2)).ToList();
                var ell = new[] { (-4f, -3f), (4f, -3f), (4f, 0f), (0f, 0f), (0f, 3f), (-4f, 3f) }.Select(p => new Vector2(p.Item1, p.Item2)).ToList();
                return new List<(string, string, string, PoolSpec)>
                {
                    ("ready_family", "Family pool", "8 by 4 meters, shallow at one end and deep at the other, with steps.", new PoolSpec { points = Box(8, 4) }),
                    ("ready_kidney", "Kidney pool", "The curved one, about 8 by 5 meters.", new PoolSpec { points = kidney, round = true, tiles = "mosaic@sea", edging = "stone" }),
                    ("ready_round", "Round pool", "5 meters across, the same depth all over.", new PoolSpec { points = Ring(2.5f, 2.5f, 20), shallow = 1.2f, deep = 1.2f, edging = "boards" }),
                    ("ready_lane", "Lane pool", "Long and narrow for swimming lengths: 12 by 2.5 meters.", new PoolSpec { points = Box(12, 2.5f), shallow = 1.2f, deep = 1.6f, edging = "stone", tiles = "mosaic@midnight" }),
                    ("ready_brim", "Brimming pool", "The water stands level with a slim edge, like a mirror.", new PoolSpec { points = Box(7, 3.5f), brim = true, edging = "slim", tiles = "marble@white", steps = false }),
                    ("ready_ell", "L-shaped pool", "A wide part to play in and an arm to swim along.", new PoolSpec { points = ell }),
                    ("ready_plunge", "Plunge pool", "Small and deep: 2.5 meters square.", new PoolSpec { points = Box(2.5f, 2.5f), shallow = 1.7f, deep = 1.7f, steps = false, edging = "boards", tiles = "mosaic@midnight" }),
                    ("ready_paddling", "Paddling pool", "Ankle to knee deep, for sitting in.", new PoolSpec { points = Ring(1.8f, 1.4f, 18), shallow = 0.45f, deep = 0.45f, steps = false, tiles = "mosaic@blush", edging = "tiles" }),
                    ("ready_pond", "Garden pond", "An earth pond about 5 by 3.5 meters: stones on its bank, bulrushes, irises and water lilies, and fish come to live in it.", Pond(PondShapes[0], 1f, 0.3f, 0.9f)),
                    ("ready_pond_small", "Little pond", "A small round pond, 2.5 meters across, knee deep in the middle.", Pond(PondShapes[2], 0.5f, 0.3f, 0.55f)),
                    ("ready_pond_koi", "Koi pond", "A big pond, 9 by 6 meters and deep enough for koi and carp.", Pond(PondShapes[1], 1.45f, 0.35f, 1.3f)),
                };
            }
        }
    }

    /// <summary>One pool as it stands: its basin, edge, steps, water and lights.</summary>
    public class Pool : MonoBehaviour, Water.IBody
    {
        public static readonly List<Pool> All = new List<Pool>();
        public PoolSpec spec;
        Color _tint;
        Material _water;

        public static GameObject Make(string id)
        {
            var spec = PoolSpec.Read(id);
            if (spec == null) return null;
            var go = new GameObject("Pool");
            go.AddComponent<Pool>().Set(spec);
            return go;
        }

        /// <summary>Another design for this same pool.</summary>
        public void Set(PoolSpec s)
        {
            spec = s;
            foreach (Transform t in transform) { t.gameObject.SetActive(false); Destroy(t.gameObject); }
            var life = GetComponent<PondLife>(); if (life != null) Destroy(life);
            PoolBuilder.Fill(transform, s, transform.position.y);
            if (s.pond)
            {
                // pond water: green and soft, not seen far into
                var green = new Color(0.20f, 0.36f, 0.27f);
                _tint = green * 0.8f; _tint.a = 1;
                _water = Water.Make(new Color(0.56f, 0.72f, 0.56f), green, 1.1f, 0.13f);
                _water.SetFloat("_Max", 0.93f);
                Glow = Color.black; _water.SetColor("_Glow", Glow);
                transform.Find("Water").GetComponent<MeshRenderer>().sharedMaterial = _water;
                PoolDigger.Dirty();
                return;
            }
            Coverings.Split(s.tiles, out _, out var way);
            var paper = way != null ? way.paper : new Color(0.77f, 0.87f, 0.95f);
            // the tiles colour the water: dark tiles make a dark pool
            var aqua = new Color(0.30f, 0.74f, 0.80f);
            var deep = Color.Lerp(aqua, new Color(paper.r * 0.55f, paper.g * 0.8f, paper.b * 0.9f), 0.55f);
            _tint = deep * 0.8f; _tint.a = 1;
            _water = Water.Make(Color.Lerp(new Color(0.72f, 0.95f, 0.95f), paper, 0.35f), deep, 3.2f, 0.28f);
            _water.SetFloat("_Max", 0.72f);
            Glow = s.lights ? new Color(0.10f, 0.34f, 0.38f) * (0.5f + paper.maxColorComponent * 0.5f) : Color.black;
            _water.SetColor("_Glow", Glow);
            transform.Find("Water").GetComponent<MeshRenderer>().sharedMaterial = _water;
            PoolDigger.Dirty();
        }

        public Color Tint => _tint;
        public Color Glow { get; private set; }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); if (!Water.Bodies.Contains(this)) Water.Bodies.Add(this); PoolDigger.Dirty(); }
        void OnDisable() { All.Remove(this); Water.Bodies.Remove(this); PoolDigger.Dirty(); }

        public Vector2 Local(Vector3 world) { var l = transform.InverseTransformPoint(world); return new Vector2(l.x, l.z); }
        public Vector3 World(Vector2 local, float up = 0) => transform.TransformPoint(new Vector3(local.x, up, local.y));

        public bool At(Vector3 p, out float surface, out float bed)
        {
            surface = bed = 0;
            if (spec == null) return false;
            var l = Local(p);
            if (!spec.Inside(l)) return false;
            surface = transform.position.y + spec.Level;
            bed = transform.position.y - spec.Depth(l);
            if (spec.pond && bed > surface - 0.01f) { surface = bed = 0; return false; }      // (a pond's bank, above its water)
            return true;
        }
    }

    /// <summary>Makes a pool's pieces from its design.</summary>
    public static partial class PoolBuilder
    {
        public const float Edge = 0.36f;
        public static float EdgeWidth(PoolSpec s) => s.pond ? PondLip : s.edging == "slim" ? 0.09f : s.edging == "boards" ? 0.6f : Edge;

        class Sheet
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public readonly List<int> t = new List<int>();
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd)
            {
                int i = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d); n.Add(na); n.Add(nb); n.Add(nc); n.Add(nd);
                // (wound so that it faces the way its normals do)
                bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), na + nc) < 0;
                if (flip) t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 }); else t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            public void Fan(List<Vector3> p, Vector3 up)
            {
                int i = v.Count;
                foreach (var q in p) { v.Add(q); n.Add(up); }
                for (int k = 2; k < p.Count; k++)
                {
                    bool flip = Vector3.Dot(Vector3.Cross(p[k - 1] - p[0], p[k] - p[0]), up) < 0;
                    t.Add(i); t.Add(i + (flip ? k : k - 1)); t.Add(i + (flip ? k - 1 : k));
                }
            }
            public Mesh Mesh(string name)
            {
                var m = new Mesh { name = name, indexFormat = v.Count > 60000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0);
                m.SetUVs(0, v.Select(p => new Vector2(p.x + p.y, p.z)).ToList());
                m.RecalculateTangents(); m.RecalculateBounds();
                return m;
            }
        }

        static Vector3 P(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        static GameObject Piece(Transform on, string name, Mesh m, Material mat, bool solid)
        {
            var go = new GameObject(name);
            go.transform.SetParent(on, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            if (!solid) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
            else go.AddComponent<MeshCollider>().sharedMesh = m;
            return go;
        }

        static List<Vector3> Clip(List<Vector3> poly, Vector2 along, float at, bool keepBelow)
        {
            var o = new List<Vector3>();
            for (int i = 0; i < poly.Count; i++)
            {
                var a = poly[i]; var b = poly[(i + 1) % poly.Count];
                float da = a.x * along.x + a.z * along.y - at, db = b.x * along.x + b.z * along.y - at;
                if (keepBelow) { da = -da; db = -db; }
                if (da >= 0) o.Add(a);
                if ((da >= 0) != (db >= 0)) o.Add(Vector3.Lerp(a, b, da / (da - db)));
            }
            return o;
        }

        public static void Fill(Transform on, PoolSpec s, float rimY)
        {
            if (s.pond) { FillPond(on, s, rimY); return; }
            var o = s.Outline; var along = s.Along; int N = o.Count;
            float a = s.Reach(PoolSpec.SlopeFrom), b = s.Reach(PoolSpec.SlopeTo);
            var tiles = Coverings.MaterialFor(s.tiles, rimY) ?? Coverings.MaterialFor("mosaic@sky", rimY);

            // ---- the bottom, creased where the slope begins and ends
            var floor = new Sheet();
            var tri = PoolSpec.Triangles(o);
            for (int i = 0; i < tri.Count; i += 3)
            {
                var whole = new List<Vector3> { P(o[tri[i]], 0), P(o[tri[i + 1]], 0), P(o[tri[i + 2]], 0) };
                foreach (var piece in new[] { Clip(whole, along, a, true), Clip(Clip(whole, along, a, false), along, b, true), Clip(whole, along, b, false) })
                {
                    if (piece.Count < 3) continue;
                    var down = piece.Select(p => new Vector3(p.x, -s.Depth(new Vector2(p.x, p.z)), p.z)).ToList();
                    var up = Vector3.zero;
                    for (int k = 2; k < down.Count; k++) { var c = Vector3.Cross(down[k - 1] - down[0], down[k] - down[0]); up += c.y < 0 ? -c : c; }
                    if (up.sqrMagnitude < 1e-12f) continue;
                    floor.Fan(down, up.normalized);
                }
            }
            Piece(on, "Pool floor", floor.Mesh("pool floor"), tiles, true);

            // ---- the sides, with a band of darker tiles at the waterline
            var inward = new Vector2[N]; var smooth = new Vector2[N, 2];      // normals at the start and the end of each edge
            for (int i = 0; i < N; i++) { var e = (o[(i + 1) % N] - o[i]).normalized; inward[i] = new Vector2(-e.y, e.x); }
            for (int i = 0; i < N; i++)
            {
                int j = (i + 1) % N, h = (i + N - 1) % N;
                smooth[i, 0] = Vector2.Dot(inward[i], inward[h]) > 0.75f ? (inward[i] + inward[h]).normalized : inward[i];
                smooth[i, 1] = Vector2.Dot(inward[i], inward[j]) > 0.75f ? (inward[i] + inward[j]).normalized : inward[i];
            }
            var sides = new Sheet(); var band = new Sheet();
            const float BandAt = -0.26f;
            for (int i = 0; i < N; i++)
            {
                Vector2 p = o[i], q = o[(i + 1) % N];
                var cuts = new List<float> { 0, 1 };
                float dp = Vector2.Dot(p, along), dq = Vector2.Dot(q, along);
                foreach (float at in new[] { a, b }) if (Mathf.Abs(dq - dp) > 1e-4f) { float k = (at - dp) / (dq - dp); if (k > 0.001f && k < 0.999f) cuts.Add(k); }
                cuts.Sort();
                for (int k = 1; k < cuts.Count; k++)
                {
                    Vector2 u = Vector2.Lerp(p, q, cuts[k - 1]), w = Vector2.Lerp(p, q, cuts[k]);
                    Vector3 nu = P(Vector2.Lerp(smooth[i, 0], smooth[i, 1], cuts[k - 1]).normalized, 0), nw = P(Vector2.Lerp(smooth[i, 0], smooth[i, 1], cuts[k]).normalized, 0);
                    band.Quad(P(u, 0.01f), P(w, 0.01f), P(w, BandAt), P(u, BandAt), nu, nw, nw, nu);
                    sides.Quad(P(u, BandAt), P(w, BandAt), P(w, -s.Depth(w)), P(u, -s.Depth(u)), nu, nw, nw, nu);
                }
            }
            Piece(on, "Pool sides", sides.Mesh("pool sides"), tiles, true);
            string accent = s.tiles.StartsWith("mosaic@midnight") || s.tiles.Contains("black") || s.tiles.Contains("navy") ? "mosaic@sea" : "mosaic@midnight";
            Piece(on, "Pool band", band.Mesh("pool band"), Coverings.MaterialFor(accent, rimY) ?? tiles, true);

            // ---- the edging: a rounded nose over the water, flat on top, down into the ground outside
            float wide = EdgeWidth(s), high = s.edging == "slim" ? 0.014f : 0.035f;
            var profile = new[] { (-0.025f, -0.05f), (-0.032f, -0.005f), (-0.018f, high * 0.8f), (0.012f, high), (wide - 0.02f, high), (wide, high - 0.014f), (wide, -0.45f) };
            var edge = new Sheet();
            var rings = profile.Select(x => PoolSpec.Grow(o, x.Item1)).ToArray();
            for (int r = 1; r < profile.Length; r++)
            {
                var (o0, y0) = profile[r - 1]; var (o1, y1) = profile[r];
                var across = new Vector2(o1 - o0, y1 - y0).normalized;      // out, up
                float nOut = -across.y, nUp = across.x;
                for (int i = 0; i < N; i++)
                {
                    int j = (i + 1) % N;
                    Vector3 na = P(-smooth[i, 0] * nOut, nUp), nb = P(-smooth[i, 1] * nOut, nUp);
                    edge.Quad(P(rings[r - 1][i], y0), P(rings[r - 1][j], y0), P(rings[r][j], y1), P(rings[r][i], y1), na, nb, nb, na);
                }
            }
            Material top = s.edging == "stone" || s.edging == "slim" ? StreetBuilder.Stone : s.edging == "boards" ? Coverings.MaterialFor("boards_wide@oak", rimY) : s.edging == "tiles" ? Coverings.MaterialFor("penny@white", rimY) : StreetBuilder.Flagstones;
            Piece(on, "Pool edge", edge.Mesh("pool edge"), top ?? StreetBuilder.Stone, true);

            // ---- round steps spreading from the middle of the shallow end
            if (s.steps && s.shallow > 0.45f)
            {
                float t0 = s.Reach(0);
                var end = o.Where(p => Vector2.Dot(p, along) < t0 + 0.06f).ToList();
                var mid = end.Aggregate(Vector2.zero, (x, y) => x + y) / end.Count;
                int n = Mathf.CeilToInt(s.shallow / 0.2f) - 1;
                var step = new Sheet();
                const int Round = 28;
                for (int k = 0; k < n; k++)
                {
                    float y = -s.shallow / (n + 1) * (k + 1), r1 = 0.55f + 0.33f * k, r0 = k == 0 ? 0 : r1 - 0.33f;
                    for (int i = 0; i < Round; i++)
                    {
                        // (only the half that is in the water: the rest would be in the ground)
                        float c0 = (i / (float)Round - 0.5f) * Mathf.PI * 1.1f, c1 = ((i + 1) / (float)Round - 0.5f) * Mathf.PI * 1.1f;
                        Vector2 R(float c) => along * Mathf.Cos(c) + new Vector2(-along.y, along.x) * Mathf.Sin(c);
                        Vector2 d0 = R(c0), d1 = R(c1);
                        if (k == 0) step.Fan(new List<Vector3> { P(mid, y), P(mid + d0 * r1, y), P(mid + d1 * r1, y) }, Vector3.up);
                        else step.Quad(P(mid + d0 * r0, y), P(mid + d1 * r0, y), P(mid + d1 * r1, y), P(mid + d0 * r1, y), Vector3.up, Vector3.up, Vector3.up, Vector3.up);
                        step.Quad(P(mid + d0 * r1, y), P(mid + d1 * r1, y), P(mid + d1 * r1, -s.shallow - 0.02f), P(mid + d0 * r1, -s.shallow - 0.02f), P(d0, 0), P(d1, 0), P(d1, 0), P(d0, 0));
                    }
                }
                Piece(on, "Pool steps", step.Mesh("pool steps"), tiles, true);
            }

            // ---- the water
            var water = new Sheet();
            var lip = PoolSpec.Grow(o, s.brim ? 0.02f : 0.004f);
            for (int i = 0; i < tri.Count; i += 3) water.Fan(new List<Vector3> { P(lip[tri[i]], s.Level), P(lip[tri[i + 1]], s.Level), P(lip[tri[i + 2]], s.Level) }, Vector3.up);
            Piece(on, "Water", water.Mesh("pool water"), null, false);

            // ---- lights along the sides, under the surface
            if (s.lights) Lights(on, s, o, smooth);
        }

        static void Lights(Transform on, PoolSpec s, List<Vector2> o, Vector2[,] inward)
        {
            float round = 0; for (int i = 0; i < o.Count; i++) round += (o[(i + 1) % o.Count] - o[i]).magnitude;
            int many = Mathf.Clamp(Mathf.RoundToInt(round / 6f), 2, 6);
            var model = Resources.Load<GameObject>("Catalogue/pool_light");
            float gap = round / many, next = gap / 2, gone = 0; int lamps = 0;
            for (int i = 0; i < o.Count; i++)
            {
                Vector2 p = o[i], q = o[(i + 1) % o.Count]; float len = (q - p).magnitude;
                while (next < gone + len)
                {
                    float k = (next - gone) / len;
                    var at = Vector2.Lerp(p, q, k); var n = Vector2.Lerp(inward[i, 0], inward[i, 1], k).normalized;
                    float y = -Mathf.Min(0.65f, s.Depth(at) * 0.55f);
                    if (model != null)
                    {
                        var lens = UnityEngine.Object.Instantiate(model, on);
                        lens.name = "Pool lamp";
                        lens.transform.localPosition = P(at, y); lens.transform.localRotation = Quaternion.LookRotation(P(n, 0));
                        foreach (var c in lens.GetComponentsInChildren<Collider>()) UnityEngine.Object.Destroy(c);
                    }
                    if (lamps < 3 && many > 0 && (lamps * many / 3) <= Mathf.FloorToInt((next - gap / 2) / gap + 0.01f))
                    {
                        var l = new GameObject("Pool glow").AddComponent<Light>();
                        l.transform.SetParent(on, false);
                        l.transform.localPosition = P(at + n * 0.7f, y);
                        l.type = LightType.Point; l.range = 6f; l.intensity = 1.6f; l.color = new Color(0.62f, 0.95f, 1f); l.shadows = LightShadows.None;
                        lamps++;
                    }
                    next += gap;
                }
                gone += len;
            }
        }
    }

    /// <summary>
    /// Digs the holes: cuts each pool's outline out of the lawn, the street's ground or the floor it lies in (what is
    /// seen and what is stood on alike), and fills them in again when the pool moves or goes.
    /// </summary>
    public class PoolDigger : MonoBehaviour
    {
        static PoolDigger _me;
        static bool _dirty;
        class Was { public MeshRenderer hid; public GameObject stand; public MeshFilter f; public Mesh mesh; public MeshCollider c; public Mesh solid; }
        static readonly List<Was> Cut = new List<Was>();
        static readonly List<Mesh> Made = new List<Mesh>();
        public static string LastDig { get; private set; } = "";

        public static void Dirty()
        {
            _dirty = true;
            if (_me != null || !Application.isPlaying) return;
            _me = new GameObject("Pool digger").AddComponent<PoolDigger>();
            DontDestroyOnLoad(_me.gameObject);
            HouseBuilder.Changed += () => _dirty = true;
            Street.Changed += () => _dirty = true;
        }

        void LateUpdate() { using var tookHere = Hitches.Took("gardens and pools"); if (_dirty) { _dirty = false; Dig(); } }

        /// <summary>The ground as it is without any pools, then every pool's hole in it.</summary>
        public static void Dig()
        {
            _dirty = false;
            foreach (var w in Cut)
            {
                if (w.f != null && w.mesh != null) w.f.sharedMesh = w.mesh;
                if (w.stand != null) { w.stand.SetActive(false); Destroy(w.stand); if (w.hid != null) w.hid.enabled = true; }
                if (w.c != null && w.solid != null) w.c.sharedMesh = w.solid;
            }
            Cut.Clear();
            foreach (var m in Made) if (m != null) Destroy(m);
            Made.Clear();
            var holes = Pool.All.Where(p => p.spec != null).Select(p => new Hole(p)).ToList();
            // the ground cuts its own (exactly, at every level it is drawn at, and in what is stood on)
            Together.World.Ground.SetPools(holes.Select(h => (h.parts.ToArray(), h.top, h.under)).ToList());
            // (the island's own ponds lie in open ground and nothing else: there are no lawns, floors or pavings of
            // the house and the street to cut for them, and with them the search below would be over the whole island)
            holes.RemoveAll(h => h.wild);
            if (holes.Count == 0) return;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            int seen = 0, solid = 0;
            var all = new Bounds(holes[0].box.center, holes[0].box.size); foreach (var h in holes) all.Encapsulate(h.box);
            foreach (var f in FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var r = f.GetComponent<MeshRenderer>();
                if (r == null || f.sharedMesh == null || !r.bounds.Intersects(all) || !Ground(f.transform) || Together.World.Ground.Is(f)) continue;
                var mine = holes.Where(h => h.box.Intersects(r.bounds)).ToList();
                if (mine.Count == 0) continue;
                if (r.isPartOfStaticBatch || !f.sharedMesh.isReadable)
                {
                    // baked together with the rest of the house: its own shape is still there in what is stood on, so a cut
                    // copy of that stands in for it, in the same light
                    var own = f.GetComponent<MeshCollider>()?.sharedMesh;
                    if (!r.enabled) continue;
                    if (own == null || !own.isReadable) { Debug.LogWarning("[Pool] can't cut " + f.name); continue; }
                    var copy = Without(own, f.transform.localToWorldMatrix, mine);
                    if (copy == null) continue;
                    var stand = new GameObject(f.name + " (dug)") { layer = f.gameObject.layer };
                    stand.transform.SetParent(f.transform, false);
                    stand.AddComponent<MeshFilter>().sharedMesh = copy;
                    var sr = stand.AddComponent<MeshRenderer>();
                    sr.sharedMaterials = r.sharedMaterials; sr.shadowCastingMode = r.shadowCastingMode; sr.receiveShadows = r.receiveShadows;
                    sr.lightProbeUsage = r.lightProbeUsage; sr.reflectionProbeUsage = r.reflectionProbeUsage;
                    sr.lightmapIndex = r.lightmapIndex; sr.lightmapScaleOffset = r.lightmapScaleOffset;
                    r.enabled = false;
                    Cut.Add(new Was { stand = stand, hid = r }); Made.Add(copy); seen++;
                    continue;
                }
                var made = Without(f.sharedMesh, f.transform.localToWorldMatrix, mine);
                if (made == null) continue;
                Cut.Add(new Was { f = f, mesh = f.sharedMesh });
                Made.Add(made); f.sharedMesh = made; seen++;
            }
            foreach (var c in FindObjectsByType<MeshCollider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (c.sharedMesh == null || !c.enabled || !c.bounds.Intersects(all) || !Ground(c.transform) || Together.World.Ground.Is(c)) continue;
                var mine = holes.Where(h => h.box.Intersects(c.bounds)).ToList();
                if (mine.Count == 0) continue;
                if (!c.sharedMesh.isReadable) { Debug.LogWarning("[Pool] can't dig " + c.name); continue; }
                var made = Without(c.sharedMesh, c.transform.localToWorldMatrix, mine);
                if (made == null) continue;
                Cut.Add(new Was { c = c, solid = c.sharedMesh });
                Made.Add(made); c.sharedMesh = made; solid++;
            }
            LastDig = $"{holes.Count} pools: cut {seen} meshes and {solid} solids in {watch.ElapsedMilliseconds} ms";
            Debug.Log("[Pool] " + LastDig);
        }

        static bool Ground(Transform t) => t.GetComponentInParent<Pool>() == null && t.GetComponentInParent<Placed>() == null && t.GetComponentInParent<CharacterController>() == null && t.GetComponentInParent<Door>() == null;

        class Hole
        {
            public Bounds box; public float top, under; public bool wild;
            public readonly List<Vector2[]> parts = new List<Vector2[]>();      // in the world's x and z, anticlockwise
            public Hole(Pool p)
            {
                wild = WildPonds.Is(p);
                // (a little wider than the water, so the ground's cut edge is hidden under the edging)
                var o = PoolSpec.Grow(p.spec.Outline, Mathf.Min(0.1f, PoolBuilder.EdgeWidth(p.spec) * 0.5f));
                var w = o.Select(q => { var v = p.World(q); return new Vector2(v.x, v.z); }).ToList();
                var t = PoolSpec.Triangles(w);
                for (int i = 0; i < t.Count; i += 3) parts.Add(new[] { w[t[i]], w[t[i + 1]], w[t[i + 2]] });
                top = p.transform.position.y + 0.12f;
                under = p.transform.position.y - Mathf.Max(p.spec.shallow, p.spec.deep) - 0.15f;
                Vector2 lo = w[0], hi = w[0]; foreach (var q in w) { lo = Vector2.Min(lo, q); hi = Vector2.Max(hi, q); }
                box = new Bounds(); box.SetMinMax(new Vector3(lo.x, under, lo.y), new Vector3(hi.x, top, hi.y));
            }
        }

        struct Pt { public Vector3 w, b; }      // where it is in the world; and how much of each corner of the triangle it came from

        static List<Pt> Side(List<Pt> poly, Vector2 a, Vector2 b, bool inside)
        {
            var o = new List<Pt>(poly.Count + 1);
            Vector2 e = b - a;
            float D(Pt p) { float d = e.x * (p.w.z - a.y) - e.y * (p.w.x - a.x); return inside ? d : -d; }
            for (int i = 0; i < poly.Count; i++)
            {
                var p = poly[i]; var q = poly[(i + 1) % poly.Count]; float dp = D(p), dq = D(q);
                if (dp >= 0) o.Add(p);
                if ((dp > 0 && dq < 0) || (dp < 0 && dq > 0)) { float k = dp / (dp - dq); o.Add(new Pt { w = Vector3.Lerp(p.w, q.w, k), b = Vector3.Lerp(p.b, q.b, k) }); }
            }
            return o;
        }
        static float Size(List<Pt> p)
        {
            if (p.Count < 3) return 0; var s = Vector3.zero;
            for (int i = 2; i < p.Count; i++) s += Vector3.Cross(p[i - 1].w - p[0].w, p[i].w - p[0].w);
            // (a sliver thinner than 3 mm is what two cuts leave between them, not ground: nothing, or a swimmer would slide along it)
            float longest = 0; for (int i = 0; i < p.Count; i++) longest = Mathf.Max(longest, (p[(i + 1) % p.Count].w - p[i].w).sqrMagnitude);
            return s.sqrMagnitude < longest * 9e-6f ? 0 : s.magnitude;
        }

        /// <summary>This mesh with the holes cut out, or null if none of them touch it.</summary>
        static Mesh Without(Mesh m, Matrix4x4 at, List<Hole> holes)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<Vector4>(); var c = new List<Color>();
            m.GetVertices(v); m.GetNormals(n); m.GetTangents(t); m.GetColors(c);
            var uv = new List<Vector4>[4]; for (int k = 0; k < 4; k++) { uv[k] = new List<Vector4>(); m.GetUVs(k, uv[k]); }
            int had = v.Count;
            var w = v.Select(p => at.MultiplyPoint3x4(p)).ToArray();
            var subs = new List<int>[m.subMeshCount]; bool changed = false;
            for (int s = 0; s < subs.Length; s++)
            {
                subs[s] = new List<int>();
                if (m.GetTopology(s) != MeshTopology.Triangles) { m.GetIndices(subs[s], s); continue; }
                var tri = m.GetTriangles(s);
                for (int i = 0; i < tri.Length; i += 3)
                {
                    int ia = tri[i], ib = tri[i + 1], ic = tri[i + 2];
                    Vector3 a = w[ia], b = w[ib], d = w[ic];
                    var lo = Vector3.Min(a, Vector3.Min(b, d)); var hi = Vector3.Max(a, Vector3.Max(b, d));
                    List<List<Pt>> left = null; bool cut = false;
                    foreach (var h in holes)
                    {
                        if (lo.y > h.top || hi.y < h.under || hi.x < h.box.min.x || lo.x > h.box.max.x || hi.z < h.box.min.z || lo.z > h.box.max.z) continue;
                        left ??= new List<List<Pt>> { new List<Pt> { new Pt { w = a, b = Vector3.right }, new Pt { w = b, b = Vector3.up }, new Pt { w = d, b = Vector3.forward } } };
                        foreach (var part in h.parts)
                        {
                            var next = new List<List<Pt>>();
                            foreach (var piece in left)
                            {
                                var within = piece;
                                for (int e = 0; e < 3 && within.Count > 2; e++) within = Side(within, part[e], part[(e + 1) % 3], true);
                                if (Size(within) < 1e-6f) { next.Add(piece); continue; }
                                cut = true;
                                within = piece;
                                for (int e = 0; e < 3; e++)
                                {
                                    var off = Side(within, part[e], part[(e + 1) % 3], false);
                                    if (Size(off) > 1e-6f) next.Add(off);
                                    within = Side(within, part[e], part[(e + 1) % 3], true);
                                    if (within.Count < 3) break;
                                }
                            }
                            left = next;
                        }
                    }
                    if (!cut) { subs[s].Add(ia); subs[s].Add(ib); subs[s].Add(ic); continue; }
                    changed = true;
                    foreach (var piece in left)
                    {
                        int first = v.Count;
                        foreach (var p in piece)
                        {
                            v.Add(v[ia] * p.b.x + v[ib] * p.b.y + v[ic] * p.b.z);
                            if (n.Count >= had) n.Add((n[ia] * p.b.x + n[ib] * p.b.y + n[ic] * p.b.z).normalized);
                            if (t.Count >= had) { var q = t[ia] * p.b.x + t[ib] * p.b.y + t[ic] * p.b.z; q.w = t[ia].w; t.Add(q); }
                            if (c.Count >= had) c.Add(c[ia] * p.b.x + c[ib] * p.b.y + c[ic] * p.b.z);
                            for (int k = 0; k < 4; k++) if (uv[k].Count >= had) uv[k].Add(uv[k][ia] * p.b.x + uv[k][ib] * p.b.y + uv[k][ic] * p.b.z);
                        }
                        for (int k = 2; k < piece.Count; k++) { subs[s].Add(first); subs[s].Add(first + k - 1); subs[s].Add(first + k); }
                    }
                }
            }
            if (!changed) return null;
            var o = new Mesh { name = m.name + " (dug)", indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : m.indexFormat };
            o.SetVertices(v);
            if (n.Count == v.Count) o.SetNormals(n);
            if (t.Count == v.Count) o.SetTangents(t);
            if (c.Count == v.Count) o.SetColors(c);
            for (int k = 0; k < 4; k++) if (uv[k].Count == v.Count) o.SetUVs(k, uv[k]);
            o.subMeshCount = subs.Length;
            for (int s = 0; s < subs.Length; s++)
                if (m.GetTopology(s) == MeshTopology.Triangles) o.SetTriangles(subs[s], s, false); else o.SetIndices(subs[s], m.GetTopology(s), s, false);
            o.RecalculateBounds();
            return o;
        }

        // ------------------------------------------------------------------ may it go here?

        /// <summary>Why a pool can't be dug here, or null; rim: the height of the ground it goes into.</summary>
        public static string Problem(PoolSpec s, Vector3 at, float yaw, string itsKey, out float rim)
        {
            rim = at.y;
            if (PoolSpec.Crosses(s.points)) return "Its edge crosses itself.";
            float area = Mathf.Abs(PoolSpec.Area(s.Outline));
            if (area < 2f) return "Too small to get into.";
            if (area > 1200f) return "That is more of a lake than a pool.";
            var turn = Quaternion.Euler(0, yaw, 0);
            Vector3 W(Vector2 p) => at + turn * new Vector3(p.x, 0, p.y);
            var spots = new List<Vector2>(PoolSpec.Grow(s.Outline, PoolBuilder.EdgeWidth(s)));
            float x0 = s.Outline.Min(p => p.x), x1 = s.Outline.Max(p => p.x), y0 = s.Outline.Min(p => p.y), y1 = s.Outline.Max(p => p.y);
            float gap = Mathf.Max(0.6f, Mathf.Max(x1 - x0, y1 - y0) / 14f);
            for (float x = x0; x <= x1; x += gap) for (float y = y0; y <= y1; y += gap) if (s.Inside(new Vector2(x, y))) spots.Add(new Vector2(x, y));
            foreach (var pool in Pool.All)
            {
                var placed = pool.GetComponent<Placed>();
                if (placed != null && placed.key == itsKey) continue;
                if (spots.Any(q => pool.spec.Inside(pool.Local(W(q)))) || pool.spec.Outline.Any(q => { var l = Quaternion.Inverse(turn) * (pool.World(q) - at); return s.Inside(new Vector2(l.x, l.z)); })) return "There is a pool here already.";
            }
            float lo = float.MaxValue, hi = float.MinValue;
            var mine = itsKey != null && Placed.All.TryGetValue(itsKey, out var old) ? old.GetComponent<Pool>() : null;
            var dug = mine != null ? PoolSpec.Grow(mine.spec.Outline, PoolBuilder.EdgeWidth(mine.spec) + 0.03f) : null;      // (under its own edging there is no ground either)
            foreach (var q in spots)
            {
                var w = W(q);
                if (mine != null && PoolSpec.Inside(dug, mine.Local(w))) { lo = Mathf.Min(lo, mine.transform.position.y); hi = Mathf.Max(hi, mine.transform.position.y); continue; }
                if (!Under(w + Vector3.up * 0.9f, 2.4f, out var ground)) return "Part of it hangs over nothing.";
                lo = Mathf.Min(lo, ground.point.y); hi = Mathf.Max(hi, ground.point.y);
                if (ground.collider.sharedMaterial == null && MaterialName(ground).Contains("asphalt")) return "Not on the road.";
            }
            if (hi - lo > 0.3f) return "The ground isn't level enough here (or a wall is in the way).";
            rim = hi;
            // walls between one spot and the next
            foreach (var q in spots)
            {
                var w = W(q); w.y = rim + 0.7f;
                var mid = W(Vector2.zero); mid.y = w.y;
                foreach (var c in Physics.OverlapSphere(w, 0.12f, ~0, QueryTriggerInteraction.Ignore))
                    if (Ground(c.transform)) return "A wall is in the way.";
            }
            for (int i = 0; i < s.Outline.Count; i++)
            {
                Vector3 a = W(s.Outline[i]), b = W(s.Outline[(i + 1) % s.Outline.Count]); a.y = b.y = rim + 0.7f;
                foreach (var h in Physics.RaycastAll(a, b - a, (b - a).magnitude, ~0, QueryTriggerInteraction.Ignore)) if (Ground(h.collider.transform)) return "A wall is in the way.";
            }
            // a room under this floor
            float deep = Mathf.Max(s.shallow, s.deep);
            foreach (var r in HousePlan.Every)
                if (r.box.min.y < rim - 0.6f && r.box.max.y > rim - deep - 0.3f && spots.Any(q => { var w = W(q); return w.x > r.box.min.x && w.x < r.box.max.x && w.z > r.box.min.z && w.z < r.box.max.z; })) return "There is a room underneath: a pool needs ground under it.";
            return null;
        }

        static string MaterialName(RaycastHit h) => Together.Media.Footsteps.MaterialAt(h)?.name ?? "";

        static bool Under(Vector3 from, float far, out RaycastHit hit)
        {
            hit = default; float best = float.MaxValue;
            foreach (var h in Physics.RaycastAll(from, Vector3.down, far, ~0, QueryTriggerInteraction.Ignore))
                if (h.distance < best && (Ground(h.collider.transform))) { best = h.distance; hit = h; }
            return best < float.MaxValue;
        }

        /// <summary>Furniture standing where the pool goes: it has to move first.</summary>
        public static List<Placed> InTheWay(PoolSpec s, Vector3 at, float yaw, float rim)
        {
            var turn = Quaternion.Inverse(Quaternion.Euler(0, yaw, 0));
            var l = new List<Placed>();
            foreach (var p in Placed.All.Values)
            {
                if (p == null || !p.gameObject.activeInHierarchy || PoolSpec.Is(p.catalogueId) || (p.catalogueId ?? "").StartsWith("pool_")) continue;
                if (Mathf.Abs(p.transform.position.y - rim) > 0.4f) continue;
                var q = turn * (p.transform.position - at);
                if (s.Inside(new Vector2(q.x, q.z))) l.Add(p);
            }
            return l;
        }
    }
}
