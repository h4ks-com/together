using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Together.Avatars;
using Together.World;
using UnityEngine;

namespace Together.Wear
{
    /// <summary>
    /// The tails they sell in Undertow. Who wears one has a fish's tail in the water instead of legs, and swims some three times as fast; on dry
    /// ground they have their own legs again. The tail is made for its wearer: its upper edge goes round their own hips (read from the model), and from
    /// there it runs on, trailing after every turn, with a beat that goes down it as they swim. Seen on everybody, in every game.
    /// </summary>
    public static class Tails
    {
        public sealed class Look { public string id, dark, mid, light, other, line; }
        public static readonly Look[] All =
        {
            new Look { id = Wearables.TailTeal, dark = "#12505F", mid = "#35A9AB", light = "#B2F2E0", other = "#9A86F0", line = "#7DFBFF" }, new Look { id = Wearables.TailCoral, dark = "#9C3550", mid = "#F0807C", light = "#FFD6C2", other = "#FFC24E", line = "#FFB8D4" },
            new Look { id = Wearables.TailViolet, dark = "#3E3088", mid = "#8A6EDC", light = "#DCCBFF", other = "#5CC8E8", line = "#CDB6FF" }, new Look { id = Wearables.TailGold, dark = "#94611F", mid = "#E6B55C", light = "#FFF1C6", other = "#F08A6A", line = "#FFE7A6" },
        };
        public static Look Of(string id) => All.FirstOrDefault(k => k.id == id);

        // ------------------------------------------------------------------ what it is painted with (worked out once for each kind, on another thread)

        sealed class Paints { public Task<(Color32[] scales, Color32[] veil)> coming; public Material[] mats; }
        static readonly Dictionary<string, Paints> _paints = new Dictionary<string, Paints>(); const int W = 512, H = 1024, F = 256;
        static Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }
        static Color Three(Color a, Color b, Color c, float q) => q < 0.5f ? Color.Lerp(a, b, q * 2) : Color.Lerp(b, c, q * 2 - 1);
        static float Some(int a, int b) { uint h = (uint)(a * 374761393 + b * 668265263); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; }

        /// <summary>The three things it is made of: scales, the veil of its fins, its lines of light. Null while they are being painted.</summary>
        public static Material[] Paint(Look k)
        {
            if (!_paints.TryGetValue(k.id, out var p)) { Color a = C(k.dark), b = C(k.mid), c = C(k.light), o = C(k.other); _paints[k.id] = p = new Paints { coming = Task.Run(() => (Scales(a, b, c, o), Veil(a, b, c, o))) }; }
            if (p.mats != null) return p.mats; if (!p.coming.IsCompleted) return null; if (p.coming.IsFaulted) { Debug.LogException(p.coming.Exception); return null; }
            var shader = Shader.Find("Together/Painted"); Material Of(string name, Color32[] px, int w, int h) { var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = name, wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, anisoLevel = 8 }; t.SetPixels32(px); t.Apply(true, true); var m = new Material(shader) { name = name }; m.SetColor("_BaseColor", Color.white); m.SetTexture("_BaseMap", t); m.SetFloat("_Paint", 0); m.SetFloat("_SelfLight", 0.22f); return m; }
            var line = new Material(shader) { name = "tail, light" }; line.SetColor("_BaseColor", C(k.line)); line.SetFloat("_Paint", 0); line.SetColor("_EmissionColor", C(k.line).linear * 1.2f); p.mats = new[] { Of("tail, scales", p.coming.Result.scales, W, H), Of("tail, fins", p.coming.Result.veil, F, F), line }; return p.mats;
        }
        /// <summary>Its lines shine by night and in the deep, and are quiet by day.</summary>
        public static void Shine(Look k, float dark) { if (_paints.TryGetValue(k.id, out var p) && p.mats != null) p.mats[2].SetColor("_EmissionColor", C(k.line).linear * Mathf.Lerp(0.35f, 2.6f, dark)); }

        static Color32[] Scales(Color dark, Color mid, Color light, Color other)
        {
            var px = new Color32[W * H]; const int across = 26, rows = 46; const float pitch = 1f / rows, len = 1.75f * pitch;
            Parallel.For(0, H, iy =>
            {
                float v = (iy + 0.5f) / H; for (int ix = 0; ix < W; ix++)
                {
                    float u = (ix + 0.5f) / W; int r = Mathf.FloorToInt(v / pitch) - 1; float under = 1, x = 0, t = 0; int col = 0;
                    for (int go = 0; go < 2; go++, r++)      // (the one nearer the hips lies over the next)
                    {
                        float at = u * across - ((r & 1) == 0 ? 0 : 0.5f); col = Mathf.FloorToInt(at); x = (at - col - 0.5f) * 2; float y = (v - r * pitch) / len, end = 0.56f + 0.44f * Mathf.Sqrt(Mathf.Max(0, 1 - x * x)); t = y / end; if (t < 1) break; under = Mathf.Lerp(0.55f, 1f, Mathf.Clamp01((y - end) / 0.16f)); t = Mathf.Min(t, 0.99f);
                    }
                    float belly = Mathf.Clamp01(Mathf.Sin(u * Mathf.PI * 2)), rim = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - 0.72f) / 0.22f)), edge = Mathf.Clamp01((t - 0.94f) / 0.06f), mine = Some(col + 64 * (r + 3), r);
                    float q = Mathf.Clamp01(0.16f + 0.38f * v + 0.34f * belly + 0.20f * (t - 0.5f) + 0.20f * rim + 0.14f * (mine - 0.5f)); var c = Three(dark, mid, light, q); c = Color.Lerp(c, other, 0.30f * rim * (0.4f + 0.6f * Some(r, col)) + 0.10f * Mathf.Abs(x) * (1 - belly)); c = Color.Lerp(c, dark, 0.55f * edge); float shade = under * (0.92f + 0.10f * (1 - Mathf.Abs(x)));
                    px[iy * W + ix] = new Color(Mathf.Clamp01(c.r * shade), Mathf.Clamp01(c.g * shade), Mathf.Clamp01(c.b * shade), 1);
                }
            });
            return px;
        }
        static Color32[] Veil(Color dark, Color mid, Color light, Color other)
        {
            var px = new Color32[F * F]; for (int iy = 0; iy < F; iy++) for (int ix = 0; ix < F; ix++)
            {
                float u = (ix + 0.5f) / F, v = (iy + 0.5f) / F, ray = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 11 + 0.35f * Mathf.Sin(v * 5))), fine = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 33 + v * 1.5f)); float bone = Mathf.SmoothStep(0, 1, Mathf.Clamp01((0.30f - ray) / 0.24f)), rim = Mathf.SmoothStep(0, 1, Mathf.Clamp01((v - 0.80f) / 0.2f));
                var c = Three(dark, mid, light, Mathf.Clamp01(0.24f + 0.56f * v + 0.10f * (ray - 0.5f) + 0.06f * (fine - 0.5f) + 0.20f * rim)); c = Color.Lerp(c, other, 0.34f * Mathf.Clamp01(v * 1.4f - 0.35f) * ray); c = Color.Lerp(c, Color.Lerp(dark, mid, 0.35f), bone * (0.55f - 0.35f * v)); px[iy * F + ix] = new Color(c.r, c.g, c.b, 1);
            }
            return px;
        }

        // ------------------------------------------------------------------ its shape

        public const int Bones = 13;
        sealed class Build
        {
            public readonly List<Vector3> v = new List<Vector3>(); public readonly List<Vector2> uv = new List<Vector2>(); public readonly List<float> along = new List<float>(); public readonly List<int>[] faces = { new List<int>(), new List<int>(), new List<int>() };
            public void Sheet(int n, int m, bool round, int part, System.Func<int, int, (Vector3 p, float s, Vector2 uv)> at, bool flip = false)
            {
                int o = v.Count; for (int i = 0; i < n; i++) for (int j = 0; j < m; j++) { var q = at(i, j); v.Add(q.p); along.Add(q.s); uv.Add(q.uv); }
                for (int i = 0; i < n - 1; i++) for (int j = 0; j < m - 1; j++) { int a = o + i * m + j, b = a + 1, c = a + m, d = c + 1; if (flip) faces[part].AddRange(new[] { a, c, b, b, c, d }); else faces[part].AddRange(new[] { a, b, c, b, d, c }); }
            }
            /// <summary>Soft all over: corners that lie on the same spot and are of the same part share their way.</summary>
            public Vector3[] Ways()
            {
                var n = new Vector3[v.Count]; foreach (var f in faces) { var one = new Dictionary<Vector3Int, Vector3>(); Vector3Int K(int i) => Vector3Int.RoundToInt(v[i] * 20000f); for (int q = 0; q < f.Count; q += 3) { var w = Vector3.Cross(v[f[q + 1]] - v[f[q]], v[f[q + 2]] - v[f[q]]); for (int e = 0; e < 3; e++) { var k = K(f[q + e]); one.TryGetValue(k, out var was); one[k] = was + w; } } foreach (int i in f) n[i] = one[K(i)].normalized; }
                return n;
            }
        }
        static float Bent(float x, params float[] k) { for (int i = 2; i < k.Length; i += 2) if (x <= k[i]) return Mathf.Lerp(k[i - 1], k[i + 1], Mathf.InverseLerp(k[i - 2], k[i], x)); return k[k.Length - 1]; }

        public sealed class Fit { public float k, top, middle, length, whole; public float[,] round; public int read; }
        const int Rows = 10, Turns = 28; const float RowStep = 0.036f;
        /// <summary>How somebody is at the hips: the outline in so many directions, from the waistband down to where the legs part.</summary>
        public static Fit Measure(AvatarBody body)
        {
            float k = Mathf.Clamp(body.HipHeight / 0.88f, 0.03f, 30f); var f = new Fit { k = k, top = 0.045f * k, length = 1.24f * k, round = new float[Rows, Turns] }; f.whole = f.length + 0.50f * k; var a = body.Animator; var hips = body.HipBone; if (a == null || hips == null) return f; Transform l = a.GetBoneTransform(HumanBodyBones.LeftUpperLeg), r = a.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            var p = body.PointsOn(hips, b => b == hips || l != null && b.IsChildOf(l) || r != null && b.IsChildOf(r), 0.6f); f.read = p.Count; var belt = p.Where(q => Mathf.Abs(q.y) < 0.06f * k && Mathf.Abs(q.z) < 0.24f * k).ToList(); if (belt.Count > 8) { var z = belt.Select(q => q.z).OrderBy(q => q).ToList(); f.middle = (z[(int)(z.Count * 0.02f)] + z[(int)(z.Count * 0.98f)]) / 2; }
            foreach (var q in p) { int row = Mathf.RoundToInt((f.top - q.y) / (RowStep * k)); if (row < 0 || row >= Rows) continue; float x = q.x, z = q.z - f.middle, d = Mathf.Sqrt(x * x + z * z); if (d > 0.30f * k) continue; int turn = (Mathf.RoundToInt(Mathf.Atan2(z, x) / (Mathf.PI * 2) * Turns) + Turns) % Turns; f.round[row, turn] = Mathf.Max(f.round[row, turn], d); }
            // what nobody told: from the neighbors; what sticks out alone (a pouch, a bow): not
            for (int row = 0; row < Rows; row++)
            {
                var was = Enumerable.Range(0, Turns).Select(t => f.round[row, t]).ToArray(); for (int t = 0; t < Turns; t++) { var near = new List<float>(); for (int e = -3; e <= 3; e++) { float d = was[(t + e + Turns) % Turns]; if (d > 0.02f * k) near.Add(d); } near.Sort(); float mid = near.Count > 0 ? near[near.Count / 2] : 0; f.round[row, t] = was[t] < 0.02f * k ? mid : Mathf.Min(was[t], mid * 1.22f); }
                was = Enumerable.Range(0, Turns).Select(t => f.round[row, t]).ToArray(); for (int t = 0; t < Turns; t++) f.round[row, t] = Mathf.Max(was[t] * 0.985f, 0.5f * was[t] + 0.25f * (was[(t + 1) % Turns] + was[(t + Turns - 1) % Turns]));
            }
            return f;
        }

        public static Mesh Make(Fit f)
        {
            float k = f.k; var b = new Build(); const int n = 52, m = 37; Vector3 P(float x, float s, float z) => new Vector3(x, f.top - s, f.middle + z);
            float Wide(float s) => k * Bent(s / f.length, 0, 0.165f, 0.10f, 0.172f, 0.22f, 0.160f, 0.45f, 0.112f, 0.70f, 0.064f, 0.90f, 0.036f, 1, 0.030f);
            float Out(float a, float s)      // (how far from its middle line, that way round and that far down)
            {
                float w = Wide(s), x = Mathf.Cos(a) / w, z = Mathf.Sin(a) / (w * 0.86f), plain = 1 / Mathf.Sqrt(x * x + z * z), row = Mathf.Clamp(s / (RowStep * k), 0, Rows - 1.001f), turn = (a / (Mathf.PI * 2) * Turns % Turns + Turns) % Turns; int r0 = (int)row, t0 = (int)turn % Turns, t1 = (t0 + 1) % Turns; float ft = turn - (int)turn, d = Mathf.Lerp(Mathf.Lerp(f.round[r0, t0], f.round[r0, t1], ft), Mathf.Lerp(f.round[r0 + 1, t0], f.round[r0 + 1, t1], ft), row - r0);
                if (d < 0.05f * k) d = plain; float own = Mathf.Max(d + 0.006f * k, plain * 0.86f), to = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.12f * k, 0.36f * k, s)); return Mathf.Lerp(own, plain, to);
            }
            // the body of it; its upper edge is a row of scales, a little lower in front
            b.Sheet(n, m, true, 0, (i, j) => { float a = j / (float)(m - 1) * Mathf.PI * 2, t = i / (float)(n - 1), s = f.length * Mathf.Pow(t, 1.08f); float edge = (0.010f * Mathf.Abs(Mathf.Cos(a * 13)) + 0.028f * Mathf.Clamp01(Mathf.Sin(a)) * Mathf.Clamp01(Mathf.Sin(a))) * k; s += edge * Mathf.Clamp01(1 - t * 14); float d = Out(a, s) * (i == 0 ? 0.985f : 1) + (i == 0 ? 0 : 0.0025f * k * Mathf.Clamp01(1 - Mathf.Abs(t * (n - 1) - 1))); return (P(Mathf.Cos(a) * d, s, Mathf.Sin(a) * d), s, new Vector2(j / (float)(m - 1), s / f.length)); });
            b.Sheet(2, m, true, 0, (i, j) => { float a = j / (float)(m - 1) * Mathf.PI * 2, d = i == 0 ? Out(a, f.length) : 0.002f * k; return (P(Mathf.Cos(a) * d, f.length + i * 0.03f * k, Mathf.Sin(a) * d), f.length, new Vector2(j / (float)(m - 1), 0.995f)); });
            // the fins, thin as cloth, with a face to either side
            void Fin(int nu, int nv, System.Func<float, float, Vector3> at, System.Func<float, float, float> s, bool rim)
            {
                foreach (int face in new[] { 1, -1 }) { b.Sheet(nu, nv, false, 1, (i, j) => { float u = i / (nu - 1f), v = j / (nv - 1f); var p = at(u, v); var w = Vector3.Cross(at(u + 0.01f, v) - at(u - 0.01f, v), at(u, v + 0.01f) - at(u, v - 0.01f)).normalized; return (p + w * (face * 0.0022f * k * (1.1f - v)), s(u, v), new Vector2(u, v)); }, face < 0); }
                if (rim) Line(Enumerable.Range(0, nu).Select(i => (at(i / (nu - 1f), 1), s(i / (nu - 1f), 1))).ToList(), 0.0038f * k);
            }
            void Line(List<(Vector3 p, float s)> c, float thick) { if (c.Count < 2) return; b.Sheet(c.Count, 6, true, 2, (i, j) => { var way = (c[Mathf.Min(i + 1, c.Count - 1)].p - c[Mathf.Max(i - 1, 0)].p).normalized; var x = Vector3.Cross(way, Mathf.Abs(way.z) < 0.9f ? Vector3.forward : Vector3.right).normalized; var y = Vector3.Cross(way, x); float a = j / 5f * Mathf.PI * 2, r = thick * (i == 0 || i == c.Count - 1 ? 0.15f : 1); return (c[i].p + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * r, c[i].s, Vector2.zero); }); }
            foreach (int side in new[] { 1, -1 })
            {
                Vector3 Lobe(float u, float v) { float g = Mathf.Lerp(-0.12f, 1.28f, u), big = 0.70f * k * Bent(g, -0.12f, 0.30f, 0.1f, 0.37f, 0.45f, 0.66f, 0.85f, 0.88f, 1.10f, 0.76f, 1.28f, 0.42f) * (1 + 0.025f * Mathf.Cos(g * 41)) * v; return P(side * Mathf.Sin(g) * big, f.length - 0.02f * k + Mathf.Cos(g) * big * (1 - 0.20f * v * Mathf.Max(0, g)), 0.022f * k * Mathf.Sin(g * 9) * v * v); }
                Fin(26, 12, Lobe, (u, v) => f.top - Lobe(u, v).y, true);
                float at0 = 0.24f * k, w0 = Out(side > 0 ? 0 : Mathf.PI, at0); Vector3 Hip(float u, float v) { float e = u * v; return P(side * (w0 * 0.93f + 0.15f * k * v * (0.45f + 0.55f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(0.15f + u * 0.8f)))), at0 + (0.17f * u + 0.13f * v * (0.4f + u)) * k, (0.05f * v - 0.03f * e) * k + 0.008f * k * Mathf.Cos(u * 20) * v); }
                Fin(12, 7, Hip, (u, v) => f.top - Hip(u, v).y, true);
                // the line of light down each side, with a bead here and there
                float a = side > 0 ? 0 : Mathf.PI; Line(Enumerable.Range(0, 40).Select(i => { float s = Mathf.Lerp(0.13f * k, f.length * 0.985f, i / 39f); return (P(Mathf.Cos(a) * (Out(a, s) + 0.001f * k), s, 0), s); }).ToList(), 0.0046f * k);
                for (int i = 0; i < 9; i++) { float s = Mathf.Lerp(0.20f * k, f.length * 0.92f, i / 8f), a1 = side > 0 ? 0.42f : Mathf.PI - 0.42f, d = Out(a1, s), size = k * Mathf.Lerp(0.0105f, 0.0055f, i / 8f); var c = P(Mathf.Cos(a1) * d, s, Mathf.Sin(a1) * d); b.Sheet(6, 9, true, 2, (e, j) => { float la = Mathf.PI * e / 5f, lo = j / 8f * Mathf.PI * 2; return (c + new Vector3(Mathf.Sin(la) * Mathf.Cos(lo), Mathf.Cos(la), Mathf.Sin(la) * Mathf.Sin(lo)) * size, s, Vector2.zero); }, true); }
            }
            var mesh = new Mesh { name = "a tail" }; mesh.SetVertices(b.v); mesh.SetNormals(b.Ways()); mesh.SetUVs(0, b.uv); mesh.subMeshCount = 3; for (int i = 0; i < 3; i++) mesh.SetTriangles(b.faces[i], i, false);
            float step = f.whole / (Bones - 1); mesh.boneWeights = b.along.Select(s => { float q = Mathf.Clamp(s / step, 0, Bones - 1.001f); int i = (int)q; return new BoneWeight { boneIndex0 = i, weight0 = 1 - (q - i), boneIndex1 = i + 1, weight1 = q - i }; }).ToArray();
            mesh.bindposes = Enumerable.Range(0, Bones).Select(i => Matrix4x4.Translate(-new Vector3(0, f.top - i * step, f.middle))).ToArray(); mesh.RecalculateBounds(); return mesh;
        }
    }

    /// <summary>Marks a tail's own renderer (so nothing takes it for part of the body).</summary>
    public sealed class TailPart : MonoBehaviour { }

    /// <summary>On a body that wears a tail: in the water its legs are gone and the tail is there; out of it all is as it was.</summary>
    [DefaultExecutionOrder(10400)]      // (after the body has been posed, before what hangs on it moves)
    public sealed class TailBody : MonoBehaviour
    {
        AvatarBody _body; Transform _left, _right; Tails.Look _look; Tails.Fit _fit; Mesh _mesh; SkinnedMeshRenderer _r, _like; readonly Transform[] _b = new Transform[Tails.Bones]; readonly Vector3[] _way = new Vector3[Tails.Bones]; float _grown, _phase, _beat, _stirAt; bool _thin;
        /// <summary>How much of the tail is there: 0 legs, 1 a tail.</summary>
        public float Grown => _grown;
        public Vector3 Fluke => _b[Tails.Bones - 2] != null ? _b[Tails.Bones - 2].position : transform.position;
        public Tails.Fit Fit => _fit;
        public SkinnedMeshRenderer Seen => _r;

        /// <summary>This tail is worn now (null: none). Everything that takes a moment is done here, before anybody gets wet.</summary>
        public void Wear(Tails.Look look)
        {
            if (_body == null) { _body = GetComponent<AvatarBody>(); var a = _body != null ? _body.Animator : null; if (a != null && a.isHuman) { _left = a.GetBoneTransform(HumanBodyBones.LeftUpperLeg); _right = a.GetBoneTransform(HumanBodyBones.RightUpperLeg); } } if (look == null) { _look = null; return; } if (_body == null || _body.HipBone == null) return;
            if (_fit == null) { _fit = Tails.Measure(_body); _mesh = Tails.Make(_fit); Debug.Log($"[Tail] {name}: made to measure from {_fit.read} points, {_mesh.vertexCount} corners, {_fit.length + 0.5f * _fit.k:0.00} m"); }
            if (Tails.Paint(look) == null) return; _look = look; if (_r != null) _r.sharedMaterials = Tails.Paint(look);
        }
        void OnDestroy() { if (_mesh != null) Destroy(_mesh); if (_r != null) Destroy(_r.gameObject); foreach (var b in _b) if (b != null) Destroy(b.gameObject); }

        void Put()
        {
            _like = GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => !r.name.StartsWith("_headless_") && r.sharedMesh != null && r.bones.Contains(_body.HipBone)).OrderByDescending(r => r.sharedMesh.vertexCount).FirstOrDefault(); for (int i = 0; i < _b.Length; i++) { var t = new GameObject("tail " + i).transform; t.SetParent(transform, false); _b[i] = t; }
            var g = new GameObject("tail"); g.layer = gameObject.layer;      // (seen by its own wearer too, looking down)
            g.transform.SetParent(transform, false); g.AddComponent<TailPart>(); _r = g.AddComponent<SkinnedMeshRenderer>(); _r.sharedMesh = _mesh; _r.bones = _b; _r.rootBone = _b[0]; _r.localBounds = new Bounds(new Vector3(0, -_fit.whole * 0.5f, 0), Vector3.one * _fit.whole * 2.2f); _r.quality = SkinQuality.Bone2; _r.sharedMaterials = Tails.Paint(_look); if (_like != null) { _r.shadowCastingMode = _like.shadowCastingMode; _r.receiveShadows = _like.receiveShadows; }
        }
        void Legs(float size) { if (_left != null) _left.localScale = Vector3.one * size; if (_right != null) _right.localScale = Vector3.one * size; }
        // (whole legs for whoever reads them before the body is posed again)
        void Update() { using var tookHere = Hitches.Took("worn things"); if (_thin) { _thin = false; Legs(1); } }

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("worn things");
            float dt = Time.deltaTime; bool on = _look != null && _body != null && _body.swimming; _grown = Mathf.MoveTowards(_grown, on ? 1 : 0, dt / 0.45f); if (_grown <= 0 || _body == null) { if (_r != null && _r.enabled) _r.enabled = false; return; } bool fresh = _r == null || !_r.enabled; if (_r == null) { if (_look == null) return; Put(); }
            float g = Mathf.SmoothStep(0, 1, _grown); _thin = true; Legs(Mathf.Max(0.0005f, 1 - g)); if (_like != null) { bool see = _like.enabled; if (_r.enabled != see) _r.enabled = see; if (_r.forceRenderingOff != _like.forceRenderingOff) _r.forceRenderingOff = _like.forceRenderingOff; if (!see) return; } else _r.enabled = true;
            // it hangs from the hips; each piece follows the one before a little later; and the beat runs down it
            var frame = _body.HipFrame; float size = transform.lossyScale.x, go = Mathf.Clamp01(_body.swimSpeed / 5.5f); var right = frame * Vector3.right; _beat = Mathf.Lerp(_beat, Mathf.Lerp(0.11f, 0.44f, Mathf.Sqrt(go)), 1 - Mathf.Exp(-3 * dt)); _phase = (_phase + dt * Mathf.Lerp(1.7f, 9f, go)) % (Mathf.PI * 200);
            _way[0] = frame * Vector3.down; for (int i = 1; i < _way.Length; i++) _way[i] = fresh ? _way[0] : Vector3.Slerp(_way[i], _way[i - 1], 1 - Mathf.Exp(-Mathf.Lerp(10f, 17f, go) * dt)).normalized;
            var p = _body.HipBone.position + frame * new Vector3(0, _fit.top, _fit.middle) * size; var turn = frame; float step = _fit.whole / (Tails.Bones - 1) * size * g;
            for (int i = 0; i < _b.Length; i++) { float along = i / (Tails.Bones - 1f), a = _beat * (0.08f + 0.92f * Mathf.Pow(along, 1.15f)) * Mathf.Sin(_phase - i * 0.50f) * Mathf.Rad2Deg; if (i == 0) a = 0; var d = Quaternion.AngleAxis(a, right) * _way[i]; turn = Quaternion.FromToRotation(turn * Vector3.down, d) * turn; _b[i].SetPositionAndRotation(p, turn); _b[i].localScale = Vector3.one * Mathf.Lerp(g, 1, i == 0 ? 0.6f : 0); p += d * step; }
            float deep = Mathf.Max(SeaTown.Shown, SeaTown.Night); if (_look != null) Tails.Shine(_look, deep); if (Time.time > _stirAt && deep > 0.3f && go > 0.1f) { _stirAt = Time.time + 0.09f; SeaTown.Stirred(Fluke, frame * Vector3.down * (0.3f * _body.swimSpeed), 0.35f + 0.5f * go); }
        }
    }
}
