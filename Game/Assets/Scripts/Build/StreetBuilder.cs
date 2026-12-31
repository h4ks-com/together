using System;
using System.Collections.Generic;
using System.Linq;
using Together.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.Build
{
    /// <summary>
    /// Builds the street from its map while the game runs. The ground is one surface worked out from how far each
    /// spot is from the nearest road: asphalt, a cobbled gutter, a stone kerb with its face, a flagstone sidewalk, then
    /// grass, so junctions, bends and turning circles join by themselves with nothing bolted on. Past the street the
    /// grass rolls away into hills. Round each plot goes its fence or hedge with a gate, a path to the front door and
    /// a postbox; lamps stand along the roads and drains sit in the gutters. All of it is cut into pieces of land so
    /// what is out of sight is not drawn.
    /// </summary>
    public static class StreetBuilder
    {
        public const float Cell = 0.5f, Chunk = 24f;

        // ------------------------------------------------------------------ what the ground is made of

        static Material _asphalt, _cobble, _stone, _flag, _grass; static readonly Material[] _paved = new Material[4];      // (_paved: the same four as they lie on the street, drawn by the land's own painter)
        static readonly Dictionary<string, GameObject> _prefabs = new Dictionary<string, GameObject>();
        static readonly HashSet<string> _missing = new HashSet<string>();

        /// <summary>Its model was read already (or is known not to be there).</summary>
        public static bool Known(string id) => _prefabs.ContainsKey(id);
        /// <summary>A model that was read in the background: from here on it is at hand.</summary>
        public static void Keep(string id, GameObject p) { _prefabs[id] = p; if (p == null && _missing.Add(id)) Debug.LogWarning("[Street] no model called " + id); }
        static readonly Dictionary<string, ResourceRequest> _coming = new Dictionary<string, ResourceRequest>();
        /// <summary>Is this model at hand? The first time it is asked for it begins to be read in the background; true once it is there (or known not to be).</summary>
        public static bool Here(string id)
        {
            if (Known(id)) return true; if (!_coming.TryGetValue(id, out var q)) _coming[id] = q = Resources.LoadAsync<GameObject>("Catalogue/" + id); if (!q.isDone) return false; Keep(id, q.asset as GameObject); _coming.Remove(id); return true;
        }
        public static GameObject Prefab(string id)
        {
            if (_prefabs.TryGetValue(id, out var p)) return p;
            using (Hitches.Took("a model from the disk", id)) p = Resources.Load<GameObject>("Catalogue/" + id);
            if (p == null && _missing.Add(id)) Debug.LogWarning("[Street] no model called " + id);
            _prefabs[id] = p;
            return p;
        }

        static Color Hex(string hex, float a = 1) { ColorUtility.TryParseHtmlString("#" + hex, out var c); c.a = a; return c; }

        static Material Covered(string name, string baseHex, Texture2D map, float size, string inkHex, float ink, string ink2Hex, float ink2, float paint, float paintScale)
        {
            var m = new Material(Shader.Find("Together/Painted")) { name = name };
            m.SetColor("_BaseColor", Hex(baseHex));
            m.SetFloat("_Paint", paint);
            m.SetFloat("_PaintScale", paintScale);
            m.SetFloat("_Cover", 1f);
            m.SetTexture("_CoverMap", map);
            m.SetVector("_CoverSize", new Vector4(size, size, 0, 0));
            m.SetColor("_Ink", Hex(inkHex, ink));
            m.SetColor("_Ink2", Hex(ink2Hex, ink2));
            return m;
        }

        /// <summary>Stones fitted together (flagstones, cobbles), as a tile that repeats: red where the joints are, green
        /// a different amount on every stone, blue the light and shade (each stone a little domed).</summary>
        static Texture2D Stones(int size, int cells, float joint, float jitter, int seed)
        {
            var rnd = new System.Random(seed);
            var px = new Vector2[cells, cells]; var tint = new float[cells, cells];
            for (int i = 0; i < cells; i++) for (int j = 0; j < cells; j++) { px[i, j] = new Vector2(i + 0.5f + ((float)rnd.NextDouble() - 0.5f) * jitter, j + 0.5f + ((float)rnd.NextDouble() - 0.5f) * jitter); tint[i, j] = (float)rnd.NextDouble(); }
            var cols = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2((x + 0.5f) / size * cells, (y + 0.5f) / size * cells);
                    int ci = Mathf.FloorToInt(p.x), cj = Mathf.FloorToInt(p.y);
                    float f1 = 1e9f, f2 = 1e9f, t = 0; Vector2 n1 = default, n2 = default;
                    for (int di = -1; di <= 1; di++)
                        for (int dj = -1; dj <= 1; dj++)
                        {
                            int a = ci + di, b = cj + dj;
                            var q = px[(a + cells) % cells, (b + cells) % cells] + new Vector2(a - (a + cells) % cells, b - (b + cells) % cells);
                            float dd = (q - p).sqrMagnitude;
                            if (dd < f1) { f2 = f1; n2 = n1; f1 = dd; n1 = q; t = tint[(a + cells) % cells, (b + cells) % cells]; }
                            else if (dd < f2) { f2 = dd; n2 = q; }
                        }
                    // how far from the line between this stone and the next
                    float edge = Vector2.Dot((n1 + n2) * 0.5f - p, (n2 - n1).normalized);
                    float j0 = Mathf.SmoothStep(joint * 1.6f, joint * 0.5f, edge);
                    float dome = Mathf.SmoothStep(0f, joint * 5f, edge);
                    float grit = Mathf.PerlinNoise(x * 0.31f + seed, y * 0.31f) * 0.5f + Mathf.PerlinNoise(x * 0.09f, y * 0.09f + seed) * 0.5f;
                    float shade = 0.5f * (0.86f + 0.14f * dome) * (0.93f + 0.14f * grit) * (1f - 0.22f * j0);
                    cols[y * size + x] = new Color(j0, t, shade, 1);
                }
            return Tex(size, cols);
        }

        /// <summary>Asphalt: red the pale grit in it, green slow worn patches, blue a fine grain.</summary>
        static Texture2D Tarmac(int size, int seed)
        {
            var rnd = new System.Random(seed);
            var speck = new float[size * size];
            for (int k = 0; k < size * size / 14; k++) speck[rnd.Next(size * size)] = 0.35f + (float)rnd.NextDouble() * 0.65f;
            var cols = new Color32[size * size];
            float P(float x, float y, float f) => Tiled(x / size, y / size, f, seed);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float patch = Mathf.SmoothStep(0.42f, 0.68f, P(x, y, 3));
                    float grain = P(x, y, 48) * 0.6f + P(x, y, 96) * 0.4f;
                    cols[y * size + x] = new Color(speck[y * size + x], patch, 0.5f * (0.9f + 0.2f * grain), 1);
                }
            return Tex(size, cols);
        }

        /// <summary>Noise that repeats over 0..1 each way (four corners of ordinary noise, folded together).</summary>
        static float Tiled(float u, float v, float f, int seed)
        {
            float a = Mathf.PerlinNoise(u * f + seed, v * f + seed * 0.37f), b = Mathf.PerlinNoise((u - 1) * f + seed, v * f + seed * 0.37f);
            float c = Mathf.PerlinNoise(u * f + seed, (v - 1) * f + seed * 0.37f), d = Mathf.PerlinNoise((u - 1) * f + seed, (v - 1) * f + seed * 0.37f);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        static Texture2D Tex(int size, Color32[] cols)
        {
            var t = new Texture2D(size, size, TextureFormat.RGB24, true, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            t.SetPixels32(cols); t.Apply(true, true);
            return t;
        }

        static void Materials()
        {
            if (_asphalt != null) return;
            _asphalt = Covered("street_asphalt", "6A6870", Tarmac(256, 5), 3.2f, "B9B4B0", 0.55f, "5A5962", 0.5f, 0.05f, 0.5f);
            _cobble = Covered("street_cobbles", "9C948F", Stones(256, 14, 0.06f, 0.75f, 11), 1.5f, "5E5A5C", 0.85f, "B7ADA2", 0.45f, 0.04f, 0.8f);
            _stone = Covered("street_kerb", "CFC6BA", Tarmac(128, 9), 1.1f, "E6DFD4", 0.4f, "B9B0A6", 0.5f, 0.05f, 1.2f);
            _flag = Covered("street_flagstones", "DCCDB6", Stones(512, 6, 0.035f, 0.95f, 3), 3.0f, "8F8474", 0.8f, "C9B79E", 0.5f, 0.05f, 0.6f);
            // the paving lies on the ground, which is level with a pavement away from the kerb: the paving wins where they meet
            foreach (var m in new[] { _asphalt, _cobble, _stone, _flag }) { m.SetFloat("_OffsetF", -1f); m.SetFloat("_OffsetU", -1f); }
            var painter = Resources.Load<Shader>("Shaders/TownGround"); var plain = new[] { _asphalt, _cobble, _stone, _flag };
            for (int i = 0; i < 4; i++)
            {
                if (painter == null) { _paved[i] = plain[i]; continue; }
                _paved[i] = new Material(painter) { name = plain[i].name }; _paved[i].SetFloat("_Wall", 2 + i); _paved[i].SetFloat("_OffsetF", -1f); _paved[i].SetFloat("_OffsetU", -1f);      // (the names: footsteps know them by those)
            }
            // the street's grass is the island's grass, drawn by the island's own ground painter (TownGround.shader: with
            // nothing marked on its map it is grass all over), so the two meet without a line seen from any height; it was
            // painted like the house, which had the same colour but none of the island's air, so from above or far off the
            // street showed as a square (named ground_lawn still: footsteps know grass by the name)
            var ground = Resources.Load<Shader>("Shaders/TownGround");
            _grass = ground != null ? new Material(ground) { name = "ground_lawn" } : HouseBuilder.Material("ground_lawn", "9FC17C");
        }

        public static Material Flagstones { get { Materials(); return _flag; } }
        /// <summary>The street's grass (TownGround with nothing marked: grass all over), for the ground when there is no island.</summary>
        public static Material Grass { get { Materials(); return _grass; } }
        public static Material Cobbles { get { Materials(); return _cobble; } }
        public static Material Stone { get { Materials(); return _stone; } }

        // ------------------------------------------------------------------ the lie of the land

        /// <summary>Where the ground is, for one map: flat along the roads and on every plot, rolling beyond.</summary>
        public class Land
        {
            public readonly StreetDoc doc;
            public readonly PlanDoc.Rect4 ext;
            public Land(StreetDoc d)
            {
                doc = d;
                var e = d.Extent(18);
                ext = new PlanDoc.Rect4(Mathf.Floor(e.x0 / Chunk) * Chunk, Mathf.Floor(e.y0 / Chunk) * Chunk, Mathf.Ceil(e.x1 / Chunk) * Chunk, Mathf.Ceil(e.y1 / Chunk) * Chunk);
            }

            static float Outside(PlanDoc.Rect4 r, Vector2 p)
            {
                float dx = Mathf.Max(r.x0 - p.x, 0, p.x - r.x1), dy = Mathf.Max(r.y0 - p.y, 0, p.y - r.y1);
                return Mathf.Sqrt(dx * dx + dy * dy);
            }

            /// <summary>How much the ground may roll here (0 by roads, plots and the edge of the mapped land).</summary>
            float Loose(Vector2 p, float s)
            {
                float m = Mathf.SmoothStep(0, 1, (s - StreetDoc.Walk - 1f) / 9f);
                if (m <= 0) return 0;
                m *= Mathf.SmoothStep(0, 1, (Outside(StreetDoc.Home, p) - 1.5f) / 7f);
                foreach (var pl in doc.plots) { if (m <= 0) break; m *= Mathf.SmoothStep(0, 1, (Outside(pl.Rect, p) - 1.5f) / 7f); }
                float inside = Mathf.Min(Mathf.Min(p.x - ext.x0, ext.x1 - p.x), Mathf.Min(p.y - ext.y0, ext.y1 - p.y));
                return m * Mathf.SmoothStep(0, 1, inside / 8f);
            }

            static float Roll(Vector2 p) => (Mathf.PerlinNoise(p.x * 0.034f + 31.7f, p.y * 0.034f + 12.3f) - 0.5f) * 1.7f + (Mathf.PerlinNoise(p.x * 0.11f + 7.1f, p.y * 0.11f + 3.3f) - 0.5f) * 0.4f;

            /// <summary>Hills past the mapped land: nothing near, rising with distance.</summary>
            public float Hills(Vector2 p)
            {
                float d = Outside(ext, p);
                if (d <= 0) return 0;
                float rise = Mathf.SmoothStep(0, 1, (d - 2f) / 190f);
                float n = Mathf.PerlinNoise(p.x * 0.0085f + 5.5f, p.y * 0.0085f + 9.1f) * 0.75f + Mathf.PerlinNoise(p.x * 0.027f + 1.5f, p.y * 0.027f + 4.4f) * 0.25f;
                return rise * (4f + n * 46f) * Mathf.Pow(rise, 0.6f) + Roll(p) * Mathf.SmoothStep(0, 1, d / 12f);
            }

            /// <summary>The height (up, in the world) of the ground at a map point, given how far it is from the road's edge.</summary>
            public float Z(Vector2 p, float s)
            {
                if (s <= 0) return StreetDoc.RoadZ;
                if (s < StreetDoc.KerbFace) return Mathf.Lerp(StreetDoc.RoadZ, StreetDoc.GroundZ, s / StreetDoc.KerbFace);
                if (s <= StreetDoc.Walk + 1f) return StreetDoc.GroundZ;
                if (p.x < ext.x0 || p.x > ext.x1 || p.y < ext.y0 || p.y > ext.y1) return StreetDoc.GroundZ + Hills(p);
                return StreetDoc.GroundZ + Roll(p) * Loose(p, s);
            }

            public float Z(Vector2 p) => Z(p, doc.Field(p));
            public Vector3 On(Vector2 p, float up = 0) => PlanDoc.World(p.x, p.y, Z(p) + up);
        }

        // ------------------------------------------------------------------ a mesh being gathered

        class Soup
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            public readonly List<Color32> c = new List<Color32>();
            public readonly List<int>[] t;
            public Soup(int subs) { t = new List<int>[subs]; for (int i = 0; i < subs; i++) t[i] = new List<int>(); }

            public void Poly(int sub, List<Vector3> pts, List<Vector3> normals, List<byte> shade, Vector2 outward = default)
            {
                int b = v.Count;
                for (int i = 0; i < pts.Count; i++) { v.Add(pts[i]); n.Add(normals[i]); c.Add(new Color32(shade[i], (byte)Mathf.RoundToInt(127.5f + 127.5f * outward.x), (byte)Mathf.RoundToInt(127.5f + 127.5f * outward.y), 255)); }
                for (int i = 1; i + 1 < pts.Count; i++)
                {
                    var cr = Vector3.Cross(pts[i] - pts[0], pts[i + 1] - pts[0]);
                    if (cr.sqrMagnitude < 1e-12f) continue;
                    if (cr.y >= 0) { t[sub].Add(b); t[sub].Add(b + i); t[sub].Add(b + i + 1); }
                    else { t[sub].Add(b); t[sub].Add(b + i + 1); t[sub].Add(b + i); }
                }
            }

            public GameObject Make(string name, Transform parent, Material[] mats, bool solid)
            {
                if (v.Count == 0) return null;
                var used = new List<Material>(); var mesh = new Mesh { name = name };
                if (v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetColors(c);
                var lists = new List<List<int>>();
                for (int i = 0; i < t.Length; i++) if (t[i].Count > 0) { lists.Add(t[i]); used.Add(mats[i]); }
                mesh.subMeshCount = lists.Count;
                for (int i = 0; i < lists.Count; i++) mesh.SetTriangles(lists[i], i);
                mesh.RecalculateBounds();
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = used.ToArray();
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = true;
                if (solid) go.AddComponent<MeshCollider>().sharedMesh = mesh;
                return go;
            }
        }

        // ------------------------------------------------------------------ the ground

        static readonly float[] BandLo = { -1e6f, -StreetDoc.Gutter, 0, StreetDoc.KerbFace, StreetDoc.Kerb, StreetDoc.Walk };
        static readonly float[] BandHi = { -StreetDoc.Gutter, 0, StreetDoc.KerbFace, StreetDoc.Kerb, StreetDoc.Walk, 1e6f };
        static readonly int[] BandMat = { 0, 1, 2, 2, 3, 4 };

        static int BandOf(float s) { for (int b = 0; b < 6; b++) if (s <= BandHi[b]) return b; return 5; }

        struct V { public Vector2 p; public float s, z; public Vector3 n; }

        static void Clip(List<V> poly, List<V> into, float level, bool keepAbove)
        {
            into.Clear();
            for (int i = 0; i < poly.Count; i++)
            {
                V a = poly[i], b = poly[(i + 1) % poly.Count];
                bool ina = keepAbove ? a.s >= level : a.s <= level, inb = keepAbove ? b.s >= level : b.s <= level;
                if (ina) into.Add(a);
                if (ina != inb)
                {
                    float t = (level - a.s) / (b.s - a.s);
                    into.Add(new V { p = Vector2.Lerp(a.p, b.p, t), s = level, z = float.NaN, n = Vector3.up });
                }
            }
        }

        /// <summary>The street's paving: its roads, gutters, kerbs and pavements, as pieces lying on the ground (World/Ground.cs:
        /// one ground for the street, its lawns and the island, lowered a little under these, which are drawn over it where
        /// the two meet, Painted.shader's _OffsetF/_OffsetU). Up to the pavement's outer edge, where the lawn takes over.</summary>
        static void Ground(Land land, Transform parent)
        {
            var d = land.doc; var e = land.ext;
            int nx = Mathf.RoundToInt((e.x1 - e.x0) / Cell), ny = Mathf.RoundToInt((e.y1 - e.y0) / Cell);
            var s = new float[nx + 1, ny + 1]; var z = new float[nx + 1, ny + 1];
            for (int i = 0; i <= nx; i++)
                for (int j = 0; j <= ny; j++)
                {
                    var p = new Vector2(e.x0 + i * Cell, e.y0 + j * Cell);
                    s[i, j] = d.Field(p);
                    z[i, j] = land.Z(p, s[i, j]);
                }
            Vector3 Normal(int i, int j)
            {
                if (s[i, j] <= StreetDoc.Walk + 1f) return Vector3.up;
                float hx = (z[Mathf.Min(i + 1, nx), j] - z[Mathf.Max(i - 1, 0), j]) / (2 * Cell), hy = (z[i, Mathf.Min(j + 1, ny)] - z[i, Mathf.Max(j - 1, 0)]) / (2 * Cell);
                return new Vector3(hx, 1, hy).normalized;
            }
            int per = Mathf.RoundToInt(Chunk / Cell);
            var soups = new Dictionary<(int, int), Soup>();
            var poly = new List<V>(8); var a1 = new List<V>(8); var a2 = new List<V>(8);
            var pts = new List<Vector3>(8); var nrm = new List<Vector3>(8); var shade = new List<byte>(8); Vector2 outward = default;      // (outward: away from the road, for the joints of the curb)
            void Emit(Soup soup, int band, List<V> pl, Vector3 faceNormal)
            {
                if (pl.Count < 3) return;
                pts.Clear(); nrm.Clear(); shade.Clear();
                foreach (var q in pl)
                {
                    float zz = band == 5 && !float.IsNaN(q.z) ? q.z : band <= 1 ? StreetDoc.RoadZ : band == 2 ? Mathf.Lerp(StreetDoc.RoadZ, StreetDoc.GroundZ, Mathf.Clamp01(q.s / StreetDoc.KerbFace)) : StreetDoc.GroundZ;
                    pts.Add(PlanDoc.World(q.p.x, q.p.y, zz));
                    nrm.Add(band == 5 ? q.n : band == 2 ? faceNormal : Vector3.up);
                    // (a little shadow gathers where the gutter meets the kerb, and where the sidewalk meets it)
                    float sh = band == 1 ? Mathf.Lerp(0.8f, 1f, Mathf.Clamp01(-q.s / StreetDoc.Gutter)) : band == 2 ? 0.86f : band == 4 ? Mathf.Lerp(0.93f, 1f, Mathf.Clamp01((q.s - StreetDoc.Kerb) / 0.35f)) : 1f;
                    shade.Add((byte)(sh * 255));
                }
                soup.Poly(BandMat[band], pts, nrm, shade, outward);
            }
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < ny; j++)
                {
                    var key = (i / per, j / per);
                    if (!soups.TryGetValue(key, out var soup)) soups[key] = soup = new Soup(5);
                    float s00 = s[i, j], s10 = s[i + 1, j], s01 = s[i, j + 1], s11 = s[i + 1, j + 1];
                    V At(int a, int b) => new V { p = new Vector2(e.x0 + a * Cell, e.y0 + b * Cell), s = s[a, b], z = z[a, b], n = Normal(a, b) };
                    int b0 = BandOf(s00);
                    if (b0 == BandOf(s10) && b0 == BandOf(s01) && b0 == BandOf(s11))
                    {
                        if (b0 == 5) continue;      // (grass: the ground's own, World/Ground.cs)
                        poly.Clear(); poly.Add(At(i, j)); poly.Add(At(i + 1, j)); poly.Add(At(i + 1, j + 1)); poly.Add(At(i, j + 1));
                        outward = default; Emit(soup, b0, poly, Vector3.up);
                        continue;
                    }
                    for (int tri = 0; tri < 2; tri++)
                    {
                        V va = At(i, j), vb = tri == 0 ? At(i + 1, j) : At(i + 1, j + 1), vc = tri == 0 ? At(i + 1, j + 1) : At(i, j + 1);
                        // which way the kerb faces here: down the slope of "how far from the road"
                        Vector2 ab = vb.p - va.p, ac = vc.p - va.p;
                        float det = ab.x * ac.y - ab.y * ac.x;
                        var grad = new Vector2(((vb.s - va.s) * ac.y - (vc.s - va.s) * ab.y) / det, ((vc.s - va.s) * ab.x - (vb.s - va.s) * ac.x) / det);
                        float rise = (StreetDoc.GroundZ - StreetDoc.RoadZ) / StreetDoc.KerbFace;
                        var face = new Vector3(grad.x * rise, 1, grad.y * rise).normalized; outward = grad.normalized;
                        float lo = Mathf.Min(va.s, Mathf.Min(vb.s, vc.s)), hi = Mathf.Max(va.s, Mathf.Max(vb.s, vc.s));
                        for (int band = 0; band < 6; band++)
                        {
                            if (hi < BandLo[band] || lo > BandHi[band]) continue;
                            if (band == 5) continue;
                            poly.Clear(); poly.Add(va); poly.Add(vb); poly.Add(vc);
                            Clip(poly, a1, BandLo[band], true);
                            Clip(a1, a2, BandHi[band], false);
                            Emit(soup, band, a2, face);
                        }
                    }
                }
            Materials();
            var mats = new[] { _paved[0], _paved[1], _paved[2], _paved[3], _grass };
            var ground = new GameObject("Ground").transform;
            ground.SetParent(parent, false);
            foreach (var kv in soups) kv.Value.Make($"Land_{kv.Key.Item1}_{kv.Key.Item2}", ground, mats, true);
        }


        // ------------------------------------------------------------------ many copies of a model as one mesh

        class Stamp
        {
            readonly Dictionary<Material, List<CombineInstance>> _by = new Dictionary<Material, List<CombineInstance>>();
            public int Count;

            public bool Add(string id, Vector3 pos, float yaw, Vector3 scale)
            {
                var prefab = Prefab(id);
                if (prefab == null) return false;
                var m = Matrix4x4.TRS(pos, Quaternion.Euler(0, yaw, 0), scale) * prefab.transform.worldToLocalMatrix;
                foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>())
                {
                    var r = mf.GetComponent<MeshRenderer>();
                    if (r == null || mf.sharedMesh == null || mf.name.Contains("__at_")) continue;
                    for (int sub = 0; sub < mf.sharedMesh.subMeshCount && sub < r.sharedMaterials.Length; sub++)
                    {
                        var mat = r.sharedMaterials[sub];
                        if (mat == null) continue;
                        if (!_by.TryGetValue(mat, out var list)) _by[mat] = list = new List<CombineInstance>();
                        list.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = sub, transform = m * mf.transform.localToWorldMatrix });
                    }
                }
                Count++;
                return true;
            }

            public GameObject Make(string name, Transform parent, bool shadows = true)
            {
                if (_by.Count == 0) return null;
                var parts = new List<CombineInstance>(); var mats = new List<Material>();
                foreach (var kv in _by)
                {
                    var one = new Mesh { indexFormat = IndexFormat.UInt32 };
                    one.CombineMeshes(kv.Value.ToArray(), true, true);
                    parts.Add(new CombineInstance { mesh = one, transform = Matrix4x4.identity });
                    mats.Add(kv.Key);
                }
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(parts.ToArray(), false, false);
                foreach (var p in parts) UnityEngine.Object.Destroy(p.mesh);
                mesh.RecalculateBounds();
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = mats.ToArray();
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                return go;
            }
        }

        /// <summary>Which way a model's front faces, as a turn about the upright (its "front" mark says; else forward).</summary>
        static float FrontYaw(GameObject prefab)
        {
            foreach (var t in prefab.GetComponentsInChildren<Transform>(true))
                if (t.name.EndsWith("__at_front"))
                {
                    var l = prefab.transform.InverseTransformPoint(t.position); l.y = 0;
                    if (l.sqrMagnitude > 1e-6f) return Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg;
                }
            return 0;
        }

        /// <summary>The turn that points a model's front along a direction on the map.</summary>
        static float YawTo(string id, Vector2 mapDir)
        {
            var w = new Vector3(-mapDir.x, 0, -mapDir.y);
            var prefab = Prefab(id);
            return Mathf.Atan2(w.x, w.z) * Mathf.Rad2Deg - (prefab != null ? FrontYaw(prefab) : 0);
        }

        static float YawAlong(Vector2 mapDir) => Mathf.Atan2(mapDir.y, -mapDir.x) * Mathf.Rad2Deg;      // a model's long side (its x) along a line on the map

        // ------------------------------------------------------------------ fences, hedges, gates, paths

        public const float GateW = 1.3f, EdgeIn = 0.3f;

        static void Run(Stamp stamp, Transform colliders, string kind, Vector2 a, Vector2 b, float zUp)
        {
            float len = Vector2.Distance(a, b);
            if (len < 0.3f) return;
            var dir = (b - a) / len;
            bool hedge = kind == "hedge";
            string id = hedge ? "street_hedge" : "street_picket";
            float unit = 2f;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / unit));
            float each = len / n, yaw = YawAlong(dir);
            // (a hedge is of real leaves: World/Hedges.cs)
            bool leafy = hedge && Together.World.Hedges.Along(colliders, a, b, 0.62f, zUp, 1.16f);
            for (int i = 0; i < n && !leafy; i++)
            {
                var c = a + dir * ((i + 0.5f) * each);
                // (every other length of hedge is turned about, so the same bumps don't march along it)
                stamp.Add(id, PlanDoc.World(c.x, c.y, zUp), yaw + (hedge && i % 2 == 1 ? 180 : 0), new Vector3(each / unit, 1, 1));
            }
            if (!hedge) for (int i = 0; i <= n; i++) { var c = a + dir * (i * each); stamp.Add("street_picket_post", PlanDoc.World(c.x, c.y, zUp), yaw, Vector3.one); }
            var box = new GameObject("edge").AddComponent<BoxCollider>();
            box.transform.SetParent(colliders, false);
            var mid = (a + b) / 2; float h = hedge ? 1.15f : 1.0f;
            box.transform.position = PlanDoc.World(mid.x, mid.y, zUp + h / 2);
            box.transform.rotation = Quaternion.Euler(0, yaw, 0);
            box.size = new Vector3(len + (hedge ? 0.3f : 0.08f), h, hedge ? 0.55f : 0.1f);
        }

        /// <summary>A flat strip of paving from one point to another, a finger above the grass.</summary>
        static void Strip(Transform parent, string name, Vector2 a, Vector2 b, float width, Material mat, float z = StreetDoc.GroundZ + 0.018f)
        {
            if (Vector2.Distance(a, b) < 0.05f) return;
            var dir = (b - a).normalized; var side = new Vector2(-dir.y, dir.x) * (width / 2);
            var soup = new Soup(1);
            var pts = new List<Vector3> { PlanDoc.World(a.x - side.x, a.y - side.y, z), PlanDoc.World(a.x + side.x, a.y + side.y, z), PlanDoc.World(b.x + side.x, b.y + side.y, z), PlanDoc.World(b.x - side.x, b.y - side.y, z) };
            soup.Poly(0, pts, new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up }, new List<byte> { 255, 255, 255, 255 });
            soup.Make(name, parent, new[] { mat }, false);
        }

        static void Block(Transform parent, string name, Vector2 c, Vector2 dir, float along, float across, float z0, float z1, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = PlanDoc.World(c.x, c.y, (z0 + z1) / 2);
            go.transform.rotation = Quaternion.Euler(0, YawAlong(dir), 0);
            go.transform.localScale = new Vector3(along, z1 - z0, across);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        /// <summary>From a gate out to the sidewalk: how far it is (0 when the sidewalk runs along the plot).</summary>
        static float ToSidewalk(StreetDoc d, Vector2 gate, Vector2 outward)
        {
            for (float t = 0; t <= 8f; t += 0.1f) if (d.Field(gate + outward * t) <= StreetDoc.Walk + 0.02f) return t;
            return -1;
        }

        static void Things(Transform parent, string id, Vector2 at, float yaw, float z, string name)
        {
            var prefab = Prefab(id);
            if (prefab == null) return;
            var go = UnityEngine.Object.Instantiate(prefab, PlanDoc.World(at.x, at.y, z), Quaternion.Euler(0, yaw, 0), parent);
            go.name = name;
        }

        static void Edging(Land land, StreetDoc.Plot p, Transform parent)
        {
            var d = land.doc;
            float z = StreetDoc.GroundZ;
            var gate = p.Gate; var outward = p.Out; var along = new Vector2(-outward.y, outward.x);
            // keep the gate clear of the corners
            float half = (p.face == 'N' || p.face == 'S' ? p.W : p.D) / 2 - 1.4f;
            var mid = p.face == 'N' ? new Vector2((p.x0 + p.x1) / 2, p.y1) : p.face == 'S' ? new Vector2((p.x0 + p.x1) / 2, p.y0) : p.face == 'E' ? new Vector2(p.x1, (p.y0 + p.y1) / 2) : new Vector2(p.x0, (p.y0 + p.y1) / 2);
            gate = mid + along * Mathf.Clamp(Vector2.Dot(gate - mid, along), -half, half);
            var gin = gate - outward * EdgeIn;
            var holder = new GameObject("Plot " + p.name).transform;
            holder.SetParent(parent, false);
            if (p.edge != "none")
            {
                var stamp = new Stamp();
                float i = EdgeIn;
                var c = new[] { new Vector2(p.x0 + i, p.y0 + i), new Vector2(p.x1 - i, p.y0 + i), new Vector2(p.x1 - i, p.y1 - i), new Vector2(p.x0 + i, p.y1 - i) };
                for (int k = 0; k < 4; k++)
                {
                    Vector2 a = c[k], b = c[(k + 1) % 4];
                    var dir = (b - a).normalized;
                    bool gateSide = Mathf.Abs(Vector2.Dot(gin - a, new Vector2(-dir.y, dir.x))) < 0.05f && Vector2.Dot(gin - a, dir) > 0 && Vector2.Dot(gin - a, dir) < Vector2.Distance(a, b);
                    if (!gateSide) { Run(stamp, holder, p.edge, a, b, z); continue; }
                    float g = Vector2.Dot(gin - a, dir);
                    Run(stamp, holder, p.edge, a, a + dir * (g - GateW / 2), z);
                    Run(stamp, holder, p.edge, a + dir * (g + GateW / 2), b, z);
                }
                stamp.Add("street_gate", PlanDoc.World(gin.x, gin.y, z), YawTo("street_gate", outward), Vector3.one);
                stamp.Make("Edging_" + p.id, holder);
            }
            // the way in: from the sidewalk to the gate, and on to the front door with a step up to it
            Materials();
            float reach = ToSidewalk(d, gate, outward);
            if (reach > 0.05f) Strip(holder, "Path_out_" + p.id, gate + outward * reach, gate, 1.25f, _paved[3]);
            var door = p.Front();
            if (door.HasValue)
            {
                var foot = door.Value + outward * (HouseBuilder.FT + 0.5f);
                var inGate = new Vector2(p.face == 'N' || p.face == 'S' ? door.Value.x : gate.x, p.face == 'N' || p.face == 'S' ? gate.y : door.Value.y);
                Strip(holder, "Path_" + p.id, gate, foot, 1.25f, _paved[3]);
                Block(holder, "Step_" + p.id, door.Value + outward * (HouseBuilder.FT + 0.28f), along, 1.5f, 0.56f, StreetDoc.GroundZ - 0.05f, -0.015f, _stone);
            }
            else Strip(holder, "Path_" + p.id, gate, gate - outward * 1.2f, 1.25f, _paved[3]);
            // the postbox by the gate, facing the road
            var box = gate + along * (GateW / 2 + 0.75f) + outward * 0.28f;
            Things(holder, "street_postbox", box, YawTo("street_postbox", outward), land.Z(box), "Postbox_" + p.id);
        }

        // ------------------------------------------------------------------ lamps and drains along the roads

        static void Along(Land land, Transform parent)
        {
            var d = land.doc;
            var lamps = new GameObject("Lamps").transform; lamps.SetParent(parent, false);
            var drains = new Stamp();
            var gates = d.plots.Select(p => p.Gate).ToList();
            gates.Add(HomeGate);
            int count = 0;
            void Lamp(Vector2 at, Vector2 toRoad)
            {
                if (Mathf.Abs(d.Field(at) - (StreetDoc.Kerb + 0.32f)) > 0.2f) return;
                var prefab = Prefab(d.lamp);
                if (prefab == null) return;
                var go = UnityEngine.Object.Instantiate(prefab, PlanDoc.World(at.x, at.y, StreetDoc.GroundZ), Quaternion.Euler(0, YawTo(d.lamp, toRoad), 0), lamps);
                go.name = "Lamp_" + (count++);
                Slim(go, 0.13f, 3.2f);
                go.AddComponent<StreetLamp>();
            }
            foreach (var r in d.roads)
            {
                float len = r.Length;
                int n = Mathf.Max(1, Mathf.RoundToInt(len / Mathf.Max(6f, d.lampGap)));
                for (int i = 0; i < n; i++)
                {
                    float s = (i + 0.5f) * len / n;
                    int side = i % 2 == 0 ? 1 : -1;
                    for (int tries = 0; tries < 4; tries++)
                    {
                        var (p, dir) = r.Along(s);
                        var nrm = new Vector2(-dir.y, dir.x) * side;
                        var at = p + nrm * (r.Half + StreetDoc.Kerb + 0.32f);
                        if (gates.Any(g => Vector2.Distance(g, at + nrm * (StreetDoc.Walk - StreetDoc.Kerb - 0.32f)) < 2.6f)) { s += 2.8f; continue; }
                        Lamp(at, -nrm);
                        break;
                    }
                }
                // one at the far side of each turning circle
                if (r.bulbA && r.pts.Count > 1) { var o = (r.pts[0] - r.pts[1]).normalized; Lamp(r.pts[0] + o * (r.Half + StreetDoc.BulbExtra + StreetDoc.Kerb + 0.32f), -o); }
                if (r.bulbB && r.pts.Count > 1) { var o = (r.pts[r.pts.Count - 1] - r.pts[r.pts.Count - 2]).normalized; Lamp(r.pts[r.pts.Count - 1] + o * (r.Half + StreetDoc.BulbExtra + StreetDoc.Kerb + 0.32f), -o); }
                if (!d.drains) continue;
                int dn = Mathf.Max(1, Mathf.RoundToInt(len / 22f));
                for (int i = 0; i < dn; i++)
                    foreach (int side in new[] { 1, -1 })
                    {
                        float s = (i + (side > 0 ? 0.3f : 0.72f)) * len / dn;
                        var (p, dir) = r.Along(s);
                        var at = p + new Vector2(-dir.y, dir.x) * side * (r.Half - 0.2f);
                        if (Mathf.Abs(d.Field(at) + 0.2f) > 0.06f) continue;
                        drains.Add("street_drain", PlanDoc.World(at.x, at.y, StreetDoc.RoadZ + 0.002f), YawAlong(dir), Vector3.one);
                    }
            }
            drains.Make("Drains", parent, false);
            Debug.Log($"[Street] {count} lamps, {drains.Count} drains along {d.roads.Count} road{(d.roads.Count == 1 ? "" : "s")}");
        }

        /// <summary>A standing thing is solid only as far as its post or trunk, not the whole box round its top.</summary>
        public static void Slim(GameObject go, float radius, float height)
        {
            foreach (var c in go.GetComponents<Collider>()) UnityEngine.Object.Destroy(c);
            var cap = go.AddComponent<CapsuleCollider>();
            cap.radius = radius; cap.height = height; cap.center = new Vector3(0, height / 2, 0);
        }

        // ------------------------------------------------------------------ the first house's gate

        static float _homeGateX = float.NaN;
        /// <summary>The first house's front gate: the gap in its hedge, in line with the garden path.</summary>
        public static Vector2 HomeGate
        {
            get
            {
                if (float.IsNaN(_homeGateX))
                {
                    var path = GameObject.Find("Garden_Path");
                    var r = path != null ? path.GetComponent<Renderer>() : null;
                    _homeGateX = r != null ? -r.bounds.center.x : 13f;
                }
                return new Vector2(_homeGateX, StreetDoc.Home.y0);
            }
        }

        // ------------------------------------------------------------------ all of it

        public static Land LastLand { get; private set; }

        /// <summary>Builds the street (not the houses on its plots: Street does those). houses: the ground-floor rooms
        /// standing on plots, where no grass is laid.</summary>
        public static GameObject Build(StreetDoc d, List<PlanDoc.Rect4> houses)
        {
            var t0 = Time.realtimeSinceStartup;
            var root = new GameObject("Street");
            var land = new Land(d);
            LastLand = land;
            Ground(land, root.transform);
            // the ground itself: the street's lawns and hills, or laid into the island (holes where the houses stand)
            Together.World.Ground.StreetBuilt(land, houses);
            foreach (var p in d.plots)
            {
                try { Edging(land, p, root.transform); }
                catch (Exception e) { Debug.LogError("[Street] plot " + p.name + ": " + e); }
            }
            // the first house: its gate opens onto the sidewalk, with a postbox of its own
            var home = new GameObject("Plot home").transform; home.SetParent(root.transform, false);
            var hg = HomeGate;
            float reach = ToSidewalk(d, hg, Vector2.down);
            Materials();
            Strip(home, "Path_home", hg + Vector2.down * Mathf.Max(reach, 0), hg + Vector2.up * 0.85f, 1.6f, _paved[3]);
            var hb = hg + Vector2.right * 1.9f + Vector2.down * 0.3f;
            if (reach >= 0) Things(home, "street_postbox", hb, YawTo("street_postbox", Vector2.down), land.Z(hb), "Postbox_home");
            Along(land, root.transform);
            var props = new GameObject("Things").transform; props.SetParent(root.transform, false);
            foreach (var p in d.props)
            {
                var prefab = Prefab(p.kind);
                if (prefab == null) continue;
                var at = new Vector2(p.x, p.y);
                var go = UnityEngine.Object.Instantiate(prefab, PlanDoc.World(p.x, p.y, land.Z(at)), Quaternion.Euler(0, p.rot, 0), props);
                go.name = "Prop_" + p.id;
                if (p.kind.StartsWith("street_tree")) { Slim(go, 0.22f, 2.4f); Together.World.StreetTrees.Dress(go, p.kind); }
                else if (p.kind.StartsWith("street_lamp")) { Slim(go, 0.13f, 3.2f); go.AddComponent<StreetLamp>(); }
            }
            try { HedgeBuilder.Build(d, land, root.transform); }
            catch (Exception e) { Debug.LogError("[Street] hedges: " + e); }
            try { StreetWalk.Lay(d, land, root.transform); }
            catch (Exception e) { Debug.LogError("[Street] the walk to the station: " + e); }
            Debug.Log($"[Street] built in {(Time.realtimeSinceStartup - t0) * 1000:0} ms: {d.roads.Count} roads ({d.roads.Sum(r => r.Length):0} m), {d.plots.Count} plots, {d.props.Count} things; land {land.ext.x1 - land.ext.x0:0} x {land.ext.y1 - land.ext.y0:0} m");
            Together.UI.StartupClock.Mark("the street is built");
            return root;
        }
    }

    /// <summary>A street lamp: lit from dusk, its light only reckoned while someone is near enough to see by it.</summary>
    public class StreetLamp : MonoBehaviour
    {
        /// <summary>How strong beside a street lamp (a lantern by a door is a good deal softer).</summary>
        public float power = 1f;
        /// <summary>How far off its light has faded out altogether.</summary>
        public float reach = 54f;
        float _heat, _goal, _strong, _tall = 1f;      // (how far it has come on, 0 to 1; where that is going; how strong it is when wholly on)
        Light _light; MoodController _moods; string _mood = "?"; float _next; bool _on;
        readonly List<Material> _glow = new List<Material>(); readonly List<Color> _own = new List<Color>();      // (its glass, and the color of its light)

        void Start()
        {
            var at = transform.position + Vector3.up * 2.9f;
            foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name.EndsWith("__at_light")) at = t.position;
            _light = new GameObject("Light").AddComponent<Light>();
            _light.transform.SetParent(transform, true);
            // (one on a wall lights from a step before it, or it burns the wall white and nothing else; a tall one has further to the ground, and is as much the stronger)
            if (power < 1f) { var o = at - transform.position; o.y = 0; if (o.sqrMagnitude > 1e-6f) { World.Wonder.Hung[_light] = at; at += o.normalized * 0.75f; } } else _tall = Mathf.Clamp((at.y - transform.position.y) / 2.9f, 1f, 2.2f);
            _light.transform.position = at;
            _light.type = LightType.Point; _light.range = Mathf.Lerp(4.5f, 13f, Mathf.Clamp01(power)) * _tall; _light.enabled = false; _light.color = new Color(1f, 0.8f, 0.55f); _light.shadows = LightShadows.None; _light.intensity = 0;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                var shared = r.sharedMaterials;
                if (!shared.Any(m => m != null && m.name.StartsWith("lamp_street"))) continue;
                var mine = r.materials;
                foreach (var m in mine) if (m.name.StartsWith("lamp_street")) { _glow.Add(m); _own.Add(m.GetColor(Glass)); }
            }
        }

        Color _shine = Color.clear, _from, _to; float _turn = 1f;
        static readonly int Glass = Shader.PropertyToID("_BaseColor");
        /// <summary>Put out, its glass is gray and a little see-through to look at, with only a breath of its light's color: in that color by day too, an orange lamp seemed to burn at noon.</summary>
        void Shine(Color c)
        {
            _shine = new Color(c.r, c.g, c.b, 1f); float lit = Mathf.InverseLerp(0.16f, 1.2f, c.maxColorComponent);
            for (int i = 0; i < _glow.Count; i++) { _glow[i].SetColor("_EmissionColor", _shine); _glow[i].SetColor(Glass, Color.Lerp(Color.Lerp(new Color(0.58f, 0.60f, 0.61f), _own[i], 0.16f), _own[i], lit)); }
        }
        void Update()
        {
            using (Hitches.Took("street lamps")) Every(); if (_light == null) return; if (_turn < 1f) { _turn = Mathf.Min(1f, _turn + Time.deltaTime * 0.4f); Shine(Color.Lerp(_from, _to, Mathf.SmoothStep(0, 1, _turn))); }
            float on = Mathf.MoveTowards(_heat, _goal, Time.deltaTime * 0.45f), much = on * _strong; if (on == _heat && Mathf.Abs(much - _light.intensity) < 0.002f) return;
            _heat = on; much = Mathf.MoveTowards(_light.intensity, much, Time.deltaTime * 0.6f * Mathf.Max(3f, _strong)); _light.intensity = much; bool lit = much > 0.001f; if (_light.enabled != lit) _light.enabled = lit;
        }
        void Every()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.5f + (GetInstanceID() & 7) * 0.02f;
            if (_moods == null) _moods = FindFirstObjectByType<MoodController>();
            string mood = (_moods != null ? _moods.Current : null) ?? "";
            if (mood != _mood)
            {
                _mood = mood;
                string m = mood.ToLowerInvariant();
                _on = m.Contains("night") || m.Contains("dusk") || m.Contains("eerie") || m.Contains("evening");
                var glow = _on ? (m.Contains("eerie") ? new Color(0.7f, 0.9f, 1f) * 2.2f : new Color(1f, 0.78f, 0.45f) * 2.6f) : new Color(0.16f, 0.14f, 0.1f);
                _from = _shine; _to = glow; _turn = _shine.a < 0.5f ? 1f : 0f; if (_turn >= 1f) Shine(glow);      // (as found; from then on it warms up and cools down over seconds)
                _light.color = m.Contains("eerie") ? new Color(0.62f, 0.82f, 0.95f) : new Color(1f, 0.8f, 0.55f);
                if (_on) _strong = (m.Contains("dusk") ? 6f : 6.5f) * _tall * _tall * Mathf.Lerp(-0.35f, 1f, Mathf.Clamp01(power));
            }
            var cam = Camera.main;
            // (nearer than two thirds of its reach wholly on, from there less and less)
            _goal = _on && cam != null ? 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(reach * 0.66f, reach, (cam.transform.position - transform.position).magnitude)) : 0f;
        }

        void OnDestroy() { if (!ReferenceEquals(_light, null)) World.Wonder.Hung.Remove(_light); foreach (var g in _glow) if (g != null) Destroy(g); }
    }
}
