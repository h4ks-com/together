using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Together.Build;
using Together.Town;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>
    /// The water of the big land. The sea: one surface round all of it (the island's shore, lagoon and canals too), in
    /// squares of 16 m wherever there is ground low enough for it, its swell dying away towards every shore. The lakes, each
    /// at its own height. The rivers: ribbons along their courses, running the way they fall, breaking white where they fall
    /// steeply. All of it can be swum in, splashed in and floated on (Water.IBody), and goes by the true ground under it.
    /// </summary>
    public sealed class BigWater : MonoBehaviour, Water.IBody
    {
        public static BigWater One { get; private set; }
        const int G = 1024, Per = 32; const float C = 16f;      // squares a side in all, and in one chunk; metres a square
        float[] _calm; bool[] _wet; Material _sea, _lake, _river;

        // ------------------------------------------------------------------ how much of the swell reaches a spot

        /// <summary>Worked out for the whole sea (whether or not it is drawn: a game with no picture still has swimmers and boats).</summary>
        public static Task Think(TownLand isle)
        {
            var go = new GameObject("Water of the big land"); DontDestroyOnLoad(go); One = go.AddComponent<BigWater>(); var me = One; var F = Ground.Field;
            return Task.Run(() =>
            {
                // The swell dies away towards the shore, as it does in shallows: where the land comes up to the sea's height it lies
                // nearly level, and a swell of two hand's breadths there slid the water's edge metres up the land and back (her
                // "puddle that rises up and goes back down"). Each corner of the sea's squares takes the shallowest water within
                // a square of it: none of the swell at 25 cm deep or less, all of it from 2 m. What rides the water asks the same (Calm).
                const int N = BigLand.N; var h = new float[N * N]; Parallel.For(0, N, j => { for (int i = 0; i < N; i++) h[j * N + i] = F.Get(i * WorldField.Coarse, j * WorldField.Coarse); });
                var calm = new float[(G + 1) * (G + 1)]; var wet = new bool[G * G];
                Parallel.For(0, G + 1, j =>
                {
                    for (int i = 0; i <= G; i++)
                    {
                        float top = float.MinValue; for (int b = Mathf.Max(0, j * 2 - 2); b <= Mathf.Min(N - 1, j * 2 + 2); b++) for (int a = Mathf.Max(0, i * 2 - 2); a <= Mathf.Min(N - 1, i * 2 + 2); a++) if (h[b * N + a] > top) top = h[b * N + a];
                        calm[j * (G + 1) + i] = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.25f, 2f, TownPlan.Sea - top));
                        if (i == G || j == G) continue;
                        bool w = false; for (int b = 0; b <= 2 && !w; b++) for (int a = 0; a <= 2 && !w; a++) w = h[(j * 2 + b) * N + i * 2 + a] < TownPlan.Sea + 0.6f && !TownPlan.Inland(new Vector2(-BigLand.X0 - (i + a * 0.5f) * C, -BigLand.Z0 - (j + b * 0.5f) * C), -16f);      // (no sea under the street's lawns)
                        if (!w) w = Canal(isle, BigLand.X0 + i * C, BigLand.Z0 + j * C); wet[j * G + i] = w;
                    }
                });
                me._calm = calm; me._wet = wet;
            });
        }
        static bool Canal(TownLand isle, float x, float z)
        {
            int i0 = Mathf.RoundToInt((-x - C - TownPlan.X0) / TownLand.C), j0 = Mathf.RoundToInt((-z - C - TownPlan.Y0) / TownLand.C);
            for (int j = j0; j < j0 + 4; j++) for (int i = i0; i < i0 + 4; i++) if (i >= 0 && j >= 0 && i < isle.nx && j < isle.ny && isle.cut[j * isle.nx + i]) return true;
            return false;
        }
        /// <summary>How much of the swell reaches this spot (0 by the shore to 1 in open water): the same as is drawn.</summary>
        public float Calm(float x, float z)
        {
            if (_calm == null) return 1f; float u = (x - BigLand.X0) / C, v = (z - BigLand.Z0) / C; if (u < 0 || v < 0 || u >= G || v >= G) return 1f;
            int i = (int)u, j = (int)v; float fu = u - i, fv = v - j, a = _calm[j * (G + 1) + i], b = _calm[j * (G + 1) + i + 1], c = _calm[(j + 1) * (G + 1) + i + 1], d = _calm[(j + 1) * (G + 1) + i];
            return fu >= fv ? a + (b - a) * fu + (c - b) * fv : a + (c - d) * fu + (d - a) * fv;      // (as the square is drawn)
        }

        // ------------------------------------------------------------------ what is seen

        sealed class Shape { public List<Vector3> v = new List<Vector3>(); public List<int> t = new List<int>(); public List<Color> c = new List<Color>(); }
        GameObject Put(string name, Shape s, Material m)
        {
            if (s.t.Count == 0) return null; var me = new Mesh { name = name, indexFormat = s.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; me.SetVertices(s.v); me.SetTriangles(s.t, 0); me.SetColors(s.c); me.RecalculateBounds(); var b = me.bounds; b.Expand(2); me.bounds = b; me.UploadMeshData(true);
            var go = new GameObject(name); go.transform.SetParent(transform, false); go.AddComponent<MeshFilter>().sharedMesh = me; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; return go;
        }
        sealed class Chunk { public GameObject fine, plain; public Vector2 mid; }
        readonly List<Chunk> _chunks = new List<Chunk>();

        public IEnumerator Draw(Material sea)
        {
            _sea = sea; int n = G / Per;
            var jobs = new Task<(Shape fine, Shape plain)>[n * n]; for (int k = 0; k < n * n; k++) { int a = k % n, b = k / n; jobs[k] = Task.Run(() => (SeaChunk(a, b, 1), Deep(a, b) ? SeaChunk(a, b, 8) : null)); }
            for (int k = 0; k < n * n; k++)
            {
                while (!jobs[k].IsCompleted) yield return null; var (f, p) = jobs[k].Result; if (f.t.Count == 0) continue;
                var c = new Chunk { fine = p != null ? Open(f, k, false) : Put("Sea", f, _sea), mid = new Vector2(BigLand.X0 + (k % n + 0.5f) * Per * C, BigLand.Z0 + (k / n + 0.5f) * Per * C) }; if (p != null) { c.plain = Open(p, k, true); c.plain.SetActive(false); } _chunks.Add(c);
                if (k % 24 == 23) yield return null;
            }
            // the open sea beyond, in big squares, out to where the eye's reach ends
            var o = new Shape(); float x0 = BigLand.X0, x1 = x0 + BigLand.Size, z0 = BigLand.Z0, z1 = z0 + BigLand.Size; const float R = 16000f; float[] xs = { x0 - R, x0 - 5000, x0, x0 + 2560, x0 + 5120, x0 + 7680, x1, x1 + 5000, x1 + R }, zs = { z0 - R, z0 - 5000, z0, z0 + 2560, z0 + 5120, z0 + 7680, z1, z1 + 5000, z1 + R };
            for (int j = 0; j + 1 < zs.Length; j++) for (int i = 0; i + 1 < xs.Length; i++)
            {
                if (i >= 2 && i < 6 && j >= 2 && j < 6) continue; int k = o.v.Count; foreach (var (a, b) in new[] { (i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1) }) { o.v.Add(new Vector3(xs[a], TownPlan.Sea, zs[b])); o.c.Add(Color.white); } o.t.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
            }
            Put("Open sea", o, _sea);
            _lake = Water.Make(new Color(0.42f, 0.74f, 0.76f), new Color(0.05f, 0.25f, 0.37f), 4.2f, 0.32f); _lake.SetFloat("_Foam", 0.07f); _lake.SetFloat("_Net", 0.5f); _lake.SetFloat("_Max", 0.94f);
            _river = Water.Make(new Color(0.52f, 0.80f, 0.79f), new Color(0.10f, 0.35f, 0.42f), 1.9f, 0.55f); _river.SetFloat("_Foam", 0.05f); _river.SetFloat("_Net", 0.4f); _river.SetFloat("_Max", 0.88f); _river.SetFloat("_Flow", 1);
            foreach (var l in BigLand.Lakes) { var s = LakeShape(l); Put("Lake " + l.name, s, _lake); yield return null; }
            var rj = Task.Run(() => { var all = new List<(string, Shape)>(); foreach (var r in BigLand.Rivers) Ribbon(r, all); return all; }); while (!rj.IsCompleted) yield return null;
            if (rj.IsFaulted) Debug.LogError("[Water] the rivers: " + rj.Exception.InnerException); else foreach (var (name, s) in rj.Result) Put(name, s, _river);
        }
        // (every piece of open sea is the same square of water: one shape for all of them, only put elsewhere)
        readonly Mesh[] _open = new Mesh[2];
        GameObject Open(Shape s, int k, bool far)
        {
            const float W = Per * C; int n = G / Per, i = far ? 1 : 0; var at = new Vector3(BigLand.X0 + k % n * W, 0, BigLand.Z0 + k / n * W); if (_open[i] == null) { for (int q = 0; q < s.v.Count; q++) s.v[q] -= at; var first = Put(far ? "Sea, far off" : "Sea", s, _sea); first.transform.position = at; _open[i] = first.GetComponent<MeshFilter>().sharedMesh; return first; }
            var go = new GameObject(far ? "Sea, far off" : "Sea"); go.transform.SetParent(transform, false); go.transform.position = at; go.AddComponent<MeshFilter>().sharedMesh = _open[i]; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = _sea; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; return go;
        }
        bool Deep(int a, int b) { for (int j = b * Per; j <= (b + 1) * Per; j++) for (int i = a * Per; i <= (a + 1) * Per; i++) if (_calm[j * (G + 1) + i] < 1f) return false; return true; }
        Shape SeaChunk(int a, int b, int step)
        {
            var s = new Shape(); var ids = new Dictionary<(int, int), int>();
            int At(int i, int j) { if (!ids.TryGetValue((i, j), out int k)) { ids[(i, j)] = k = s.v.Count; s.v.Add(new Vector3(BigLand.X0 + i * C, TownPlan.Sea, BigLand.Z0 + j * C)); float f = _calm[j * (G + 1) + i]; s.c.Add(new Color(f, f, f, 1)); } return k; }
            for (int j = b * Per; j < (b + 1) * Per; j += step) for (int i = a * Per; i < (a + 1) * Per; i += step) { if (step == 1 && !_wet[j * G + i]) continue; int A = At(i, j), B = At(i + step, j), D = At(i, j + step), E = At(i + step, j + step); s.t.Add(A); s.t.Add(E); s.t.Add(B); s.t.Add(A); s.t.Add(D); s.t.Add(E); }
            return s;
        }
        static Shape LakeShape(BigLand.Lake l)
        {
            var s = new Shape(); var ids = new Dictionary<(int, int), int>(); const int N = BigLand.N; var b = BigLand.LakeBytes; bool Mine(int i, int j) => i >= 0 && j >= 0 && i < N && j < N && b[j * N + i] == l.id;
            int At(int i, int j) { if (!ids.TryGetValue((i, j), out int k)) { ids[(i, j)] = k = s.v.Count; s.v.Add(new Vector3(BigLand.X0 + i * BigLand.Cell, l.y, BigLand.Z0 + j * BigLand.Cell)); s.c.Add(new Color(0, 0.5f, 0.5f, 0)); } return k; }
            // (a square further than its drawn shore, so the water always reaches the ground that holds it)
            var box = BigLand.LakeBox(l.id); for (int j = box.yMin; j < box.yMax; j++) for (int i = box.xMin; i < box.xMax; i++)
            {
                bool near = false; for (int q = -1; q <= 2 && !near; q++) for (int p = -1; p <= 2 && !near; p++) near = Mine(i + p, j + q); if (!near) continue;
                int A = At(i, j), B = At(i + 1, j), D = At(i, j + 1), E = At(i + 1, j + 1); s.t.Add(A); s.t.Add(E); s.t.Add(B); s.t.Add(A); s.t.Add(D); s.t.Add(E);
            }
            return s;
        }
        static void Ribbon(BigLand.River r, List<(string, Shape)> all)
        {
            var s = new Shape(); int n = r.x.Length, held = 0;
            for (int k = 0; k < n; k++)
            {
                int a = Mathf.Max(0, k - 1), b = Mathf.Min(n - 1, k + 1); float dx = r.x[b] - r.x[a], dz = r.z[b] - r.z[a], l = Mathf.Max(0.01f, Mathf.Sqrt(dx * dx + dz * dz)), fall = Mathf.Max(0, (r.y[a] - r.y[b]) / l), run = Mathf.Min(3f, 0.35f + 5f * Mathf.Sqrt(fall)); dx /= l; dz /= l;
                // (its edges a little way into its banks; white where it falls steeply)
                float wide = r.half[k] + 0.55f, foam = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.07f, 0.45f, fall));
                for (int q = -2; q <= 2; q++) { float o = q * 0.5f * wide; s.v.Add(new Vector3(r.x[k] - dz * o, r.y[k], r.z[k] + dx * o)); s.c.Add(new Color(0, 0.5f + 0.5f * dx * run / 3f, 0.5f + 0.5f * dz * run / 3f, foam)); }
                int m = s.v.Count; if (held > 0) for (int q = 0; q < 4; q++) { int A = m - 10 + q, B = A + 1, D = A + 5, E = D + 1; s.t.Add(A); s.t.Add(B); s.t.Add(E); s.t.Add(A); s.t.Add(E); s.t.Add(D); }
                held++; if (held > 60 && k < n - 1) { all.Add(("River " + r.name, s)); s = new Shape(); held = 0; k--; }
            }
            all.Add(("River " + r.name, s));
        }

        float _next;
        void Update() { using (Hitches.Took("sea")) Every(); }
        void Every()
        {
            if (_chunks.Count == 0 || Time.unscaledTime < _next) return; _next = Time.unscaledTime + 0.4f; var cam = Camera.main; if (cam == null) return; var e = cam.transform.position;
            foreach (var c in _chunks) { if (c.plain == null) continue; bool far = (new Vector2(e.x, e.z) - c.mid).sqrMagnitude > 1500f * 1500f; if (c.plain.activeSelf != far) { c.plain.SetActive(far); c.fine.SetActive(!far); } }
        }

        // ------------------------------------------------------------------ to be in: lakes and rivers (the sea is Town's)

        Color Water.IBody.Tint => new Color(0.16f, 0.44f, 0.46f);
        Color Water.IBody.Glow => Color.black;
        bool Water.IBody.At(Vector3 p, out float surface, out float bed)
        {
            surface = bed = 0; var l = BigLand.LakeAt(p.x, p.z); bool got = false;
            if (l != null) { surface = l.y; got = true; }
            if (BigLand.RiverAt(p.x, p.z, out float s, out _, out _) && (!got || s > surface)) { surface = s; got = true; }
            if (!got) return false; bed = Ground.Height(PlanDoc.Plan(p)); return !float.IsNaN(bed) && surface > bed + 0.02f;
        }
        /// <summary>Which way and how fast the water runs at a spot (metres a second along x and z; none in a lake or the sea).</summary>
        public static Vector2 FlowAt(Vector3 p) => BigLand.There && BigLand.RiverAt(p.x, p.z, out float s, out var f, out _) && Mathf.Abs(p.y - s) < 3f ? f : Vector2.zero;
        void OnDestroy() { Water.Bodies.Remove(this); if (One == this) One = null; }
        /// <summary>The pictures the ground is painted from (TownGround.shader): the kinds of country, what covers them, the
        /// roads and rivers, and how much of a spot is the island's own.</summary>
        public static IEnumerator Pictures(Material ground)
        {
            const int K = BigLand.K, N = BigLand.N, L = 4096; var kinds = BigLand.KindBytes; var tex = new List<Texture2D>();
            Texture2D T(int w, TextureFormat f, bool mips, string name) { var t = new Texture2D(w, w, f, mips, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = name }; tex.Add(t); return t; }
            var part = Task.Run(() => { var o = new byte[3][]; for (int q = 0; q < 3; q++) { var b = o[q] = new byte[K * K * 4]; for (int k = 0; k < K * K; k++) for (int c = 0; c < 4; c++) b[k * 4 + c] = kinds[k * 12 + q * 4 + c]; } return o; });
            var lines = Task.Run(() => Lines(L));
            while (!part.IsCompleted) yield return null;
            for (int q = 0; q < 3; q++) { var t = T(K, TextureFormat.RGBA32, true, "kinds of country " + q); t.SetPixelData(part.Result[q], 0); t.Apply(true, true); ground.SetTexture(new[] { "_KindA", "_KindB", "_KindC" }[q], t); }
            yield return null;
            { var t = T(N, TextureFormat.RGBA32, true, "what covers the land"); t.SetPixelData(BigLand.CoverBytes, 0); t.Apply(true, true); ground.SetTexture("_Cover", t); }
            { var t = T(N, TextureFormat.R8, true, "the island's own"); t.SetPixelData(BigLand.OwnBytes, 0); t.Apply(true, true); ground.SetTexture("_Own", t); }
            yield return null; while (!lines.IsCompleted) yield return null;
            if (lines.IsFaulted) Debug.LogError("[Land] the roads' picture: " + lines.Exception.InnerException);
            else { var t = T(L, TextureFormat.RG16, true, "roads and rivers"); t.anisoLevel = 8; t.SetPixelData(lines.Result, 0); t.Apply(true, true); ground.SetTexture("_Lines", t); }
            var isles = BigLand.IslePictures(); while (isles.MoveNext()) yield return isles.Current;
            ground.SetVector("_Big", new Vector4(BigLand.X0, BigLand.Z0, BigLand.Size, 1)); _pictured = ground;
        }
        static Material _pictured;
        /// <summary>The ground's pictures of the big land for something else that is painted by them (false: not there yet).</summary>
        public static bool Lend(Material to)
        {
            if (_pictured == null) return false; foreach (var n in new[] { "_KindA", "_KindB", "_KindC", "_Cover", "_Own", "_Lines" }) to.SetTexture(n, _pictured.GetTexture(n)); to.SetVector("_Big", _pictured.GetVector("_Big")); return true;
        }
        /// <summary>How far inside a road's edge and a river's edge every spot is (16 m either way), 2.5 m apart.</summary>
        static byte[] Lines(int n)
        {
            var o = new byte[n * n * 2]; float cell = BigLand.OldSize / n; const int Box = 13;      // (boxes of about 32 m with nothing near them: left at the far end of the scale)
            Parallel.For(0, (n + Box - 1) / Box, bj =>
            {
                for (int bi = 0; bi * Box < n; bi++)
                {
                    bool any = false; for (int q = 0; q < 9 && !any; q++) { float x = BigLand.OldX + (bi * Box + q % 3 * (Box - 1) / 2f + 0.5f) * cell, z = BigLand.OldZ + (bj * Box + q / 3 * (Box - 1) / 2f + 0.5f) * cell; any = BigLand.Lined(x, z); }
                    if (!any) continue;
                    for (int j = bj * Box; j < Mathf.Min(n, (bj + 1) * Box); j++) for (int i = bi * Box; i < Mathf.Min(n, (bi + 1) * Box); i++)
                    {
                        float x = BigLand.OldX + (i + 0.5f) * cell, z = BigLand.OldZ + (j + 0.5f) * cell; int k = (j * n + i) * 2;
                        o[k] = Enc(-Mathf.Min(BigLand.RoadOut(x, z), BigLand.TrailOut(x, z) - 0.15f)); o[k + 1] = Enc(-BigLand.RiverOut(x, z));
                    }
                }
            });
            return o;
        }
        static byte Enc(float inside) => (byte)Mathf.Clamp(Mathf.RoundToInt((0.5f + inside / 32f) * 255), 0, 255);
    }
}
