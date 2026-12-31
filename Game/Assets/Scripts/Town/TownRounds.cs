using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Fly;
using UnityEngine;

namespace Together.Town
{
    /// <summary>What goes round the island by itself: trams, canal boats, the lagoon's ferry, cable cars, the big wheel;
    /// and what waits for somebody: balloons on their field, rowing boats at the quays. The rails, ropes, pylons and
    /// stations they need, and the lighthouse's beam.</summary>
    public class TownRounds : MonoBehaviour
    {
        public readonly Dictionary<string, TownRoute> routes = new Dictionary<string, TownRoute>();
        readonly List<(Renderer r, Vector3 at)> _small = new List<(Renderer, Vector3)>(); float _next;
        public BigWheel wheel;

        public void Begin(Town t)
        {
            for (int i = 0; i < 3; i++) { var p = t.Plan.field + new Vector2((i - 1) * 26f, i == 1 ? 6 : -2); Balloon.Make("town:balloon" + (i + 1), t.Land.On(p, 0.15f), i * 40, i + 1, transform); }
            foreach (var l in t.Plan.lines)
            {
                var r = routes[l.id] = TownRoute.Make(t.Plan, t.Land, l);
                int n = l.id == "tram" ? 3 : l.id == "boat" ? 3 : l.id == "ferry" ? 2 : l.id == "cable" ? 4 : 7;
                for (int i = 0; i < n; i++) Round.Make(r, i, n, transform);
                if (l.kind == "tram") Rails(r);
                if (l.kind != "cable") continue;
                Rope(r); Vector2 a = l.pts[0], b = l.pts[1], d = (b - a).normalized;
                Stand("city_cable_station", t.Land.On(a), d); Stand("city_cable_station", t.Land.On(b), -d);
            }
            foreach (var (p, d, _) in t.Plan.pylons) Stand("city_pylon", t.Land.On(p), d);
            int k = 0; foreach (var (p, rot) in t.Plan.rowboats) RowBoat.Make("town:row" + ++k, p, rot, transform);
            wheel = new GameObject("Big wheel").AddComponent<BigWheel>(); wheel.transform.SetParent(transform, false);
            new GameObject("Lighthouse beam").AddComponent<LampTurn>().transform.SetParent(transform, false);
        }

        // a model whose x runs along the line (its near and far shapes, solid)
        GameObject Stand(string id, Vector3 at, Vector2 along)
        {
            var p = StreetBuilder.Prefab(id); if (p == null) { Debug.LogWarning("[Town] no " + id); return null; }
            var go = new GameObject(id); go.transform.SetParent(transform, false); go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(new Vector3(-along.x, 0, -along.y)) * Quaternion.Euler(0, 90, 0));
            Dress(go, id, 0.07f, 0.002f, true);
            return go;
        }

        /// <summary>A catalogue model under something that moves or stands by itself: near and far, one set of colliders.</summary>
        public static Transform Dress(GameObject go, string id, float nearTo, float gone, bool mesh, float turn = 0)
        {
            Transform Part(string what, bool keep)
            {
                var p = StreetBuilder.Prefab(what); if (p == null) return null; var t = Instantiate(p, go.transform).transform; t.localPosition = Vector3.zero; t.localRotation = Quaternion.Euler(0, turn, 0);
                foreach (var c in t.GetComponentsInChildren<Collider>()) if (!keep || mesh) { c.enabled = false; Destroy(c); }
                if (keep && mesh) foreach (var f in t.GetComponentsInChildren<MeshFilter>()) f.gameObject.AddComponent<MeshCollider>();
                // (a tram's livery band on its body panel, a boat's planks on its hull: paints laid in one plane flicker; once
                // for each model the one that covers less is raised a millimetre, as for the things in the house)
                if (keep) foreach (var f in t.GetComponentsInChildren<MeshFilter>()) if (f.sharedMesh != null) Together.Build.Flush.Layers(f.sharedMesh, f.transform.lossyScale);
                return t;
            }
            var near = Part(id, true); var far = Resources.Load<GameObject>("Catalogue/" + id + "_far") != null ? Part(id + "_far", false) : Together.World.Standing.Has(id + "_mid") ? Part(id + "_mid", false) : null; if (near == null) return null;
            var lod = go.AddComponent<LODGroup>(); var a = near.GetComponentsInChildren<Renderer>();
            lod.SetLODs(far != null ? new[] { new LOD(nearTo, a), new LOD(gone, far.GetComponentsInChildren<Renderer>()) } : new[] { new LOD(gone * 3, a) }); lod.RecalculateBounds();
            return near;
        }
        static Material Metal(string from, string name) { var p = StreetBuilder.Prefab(from); if (p != null) foreach (var r in p.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials) if (m != null && m.name.StartsWith(name)) return m; return null; }

        void Strip(string name, Mesh m, Material mat, bool small)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false); go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (small) _small.Add((r, m.bounds.center));
        }
        void Rails(TownRoute r)
        {
            var mat = Metal("city_tram", "metal_city_steel"); const float G = 0.81f, W = 0.035f; int n = Mathf.RoundToInt(r.length / 1.5f), per = 60;
            for (int s = 0; s < n; s += per)
            {
                var v = new List<Vector3>(); var nn = new List<Vector3>(); var t = new List<int>(); int c = Mathf.Min(per, n - s);
                foreach (float g in new[] { -G, G })
                {
                    int b = v.Count;
                    for (int i = 0; i <= c; i++) { float at = (s + i) * r.length / n; var p = r.At(at); var f = r.At(at + 0.6f) - r.At(at - 0.6f); f.y = 0; var o = Vector3.Cross(Vector3.up, f.normalized); p += o * g; v.Add(p - o * W * 1.6f + Vector3.down * 0.12f); v.Add(p - o * W); v.Add(p + o * W); v.Add(p + o * W * 1.6f + Vector3.down * 0.12f); nn.Add((-o + Vector3.up * 0.3f).normalized); nn.Add(Vector3.up); nn.Add(Vector3.up); nn.Add((o + Vector3.up * 0.3f).normalized); }
                    for (int i = 0; i < c; i++) for (int k = 0; k < 3; k++) { int q = b + i * 4 + k; t.AddRange(new[] { q, q + 4, q + 1, q + 1, q + 4, q + 5 }); }
                }
                var m = new Mesh { name = "rails" }; m.SetVertices(v); m.SetNormals(nn); m.SetTriangles(t, 0); m.RecalculateBounds(); Strip("Rails", m, mat, true);
            }
        }
        void Rope(TownRoute r)
        {
            var mat = Metal("city_pylon", "metal_city_steel"); int n = Mathf.RoundToInt(r.length / 2f); const float R = 0.032f; var v = new List<Vector3>(); var nn = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= n; i++) { float at = i * r.length / n; var p = r.At(at); var f = (r.At(at + 0.4f) - r.At(at - 0.4f)).normalized; var o = Vector3.Cross(Vector3.up, f).normalized; var u = Vector3.Cross(f, o); for (int k = 0; k < 5; k++) { float a = k * Mathf.PI * 2 / 5; var d = o * Mathf.Cos(a) + u * Mathf.Sin(a); v.Add(p + d * R); nn.Add(d); } }
            for (int i = 0; i < n; i++) for (int k = 0; k < 5; k++) { int a = i * 5 + k, b = i * 5 + (k + 1) % 5; t.AddRange(new[] { a, b, a + 5, b, b + 5, a + 5 }); }
            var m = new Mesh { name = "rope", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.SetVertices(v); m.SetNormals(nn); m.SetTriangles(t, 0); m.RecalculateBounds(); Strip("Rope", m, mat, false);
        }

        void Update() { using (Hitches.Took("trams and ships")) Every(); }
        void Every()
        {
            if (Time.unscaledTime < _next) return; _next = Time.unscaledTime + 0.5f; var eye = Drone.Eye;
            foreach (var (r, at) in _small) { bool on = (at - eye).sqrMagnitude < 260f * 260f; if (r.enabled != on) r.enabled = on; }
        }

        // ------------------------------------------------------------------ sounds

        static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();
        public static AudioClip Clip(string what)
        {
            if (Clips.TryGetValue(what, out var c) && c != null) return c;
            const int R = 22050; bool loop = what != "tram bell" && what != "boat bell" && what != "ship horn" && what != "deep horn" && what != "steam whistle"; int n = loop ? R * 2 : (int)(R * 2.4f); var d = new float[n]; var rnd = new System.Random(what.Length * 7 + 3); float lp = 0, lp2 = 0; const float P = Mathf.PI * 2;
            float Bell(float t, float f) => t < 0 ? 0 : (Mathf.Sin(P * f * t) * Mathf.Exp(-t * 3.2f) + 0.55f * Mathf.Sin(P * f * 2.01f * t) * Mathf.Exp(-t * 5f) + 0.4f * Mathf.Sin(P * f * 2.76f * t) * Mathf.Exp(-t * 7f) + 0.25f * Mathf.Sin(P * f * 5.4f * t) * Mathf.Exp(-t * 14f)) * 0.3f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)R, w = (float)(rnd.NextDouble() * 2 - 1); lp += (w - lp) * 0.06f; lp2 += (w - lp2) * 0.25f;
                d[i] = what switch      // (whole turns in two seconds, so the loops join)
                {
                    "tram" => lp * 1.1f + Mathf.Sin(P * 88 * t) * 0.10f + Mathf.Sin(P * 176 * t) * 0.05f + Mathf.Sin(P * 264.5f * t) * 0.025f + lp2 * 0.10f * (0.5f + 0.5f * Mathf.Cos(P * 3 * t)),
                    "boat" => lp * 1.6f * Mathf.Pow(0.5f + 0.5f * Mathf.Cos(P * 3 * t), 3) + Mathf.Sin(P * 55 * t) * 0.16f * (0.5f + 0.5f * Mathf.Cos(P * 3 * t)) + lp2 * 0.05f,
                    "cable" => Mathf.Sin(P * 62 * t) * 0.08f + Mathf.Sin(P * 124.5f * t) * 0.03f + lp2 * 0.10f + lp * 0.4f,
                    "ship horn" => (Mathf.Sin(P * 147 * t) + 0.6f * Mathf.Sin(P * 220.5f * t + 0.4f) + 0.45f * Mathf.Sin(P * 294 * t) + 0.25f * Mathf.Sin(P * 441 * t) + 0.12f * Mathf.Sin(P * 588 * t) + lp2 * 0.25f) * 0.22f * Mathf.SmoothStep(0, 1, t / 0.16f) * Mathf.SmoothStep(1, 0, (t - 1.25f) / 0.9f),
                    // (steel wheels in a tunnel: a low roar with the motors' note in it, and the joints of the rails)
                    "deep" => lp * 1.5f + lp2 * 0.20f + Mathf.Sin(P * 58 * t) * 0.10f + Mathf.Sin(P * 116.5f * t) * 0.05f + Mathf.Sin(P * 233 * t) * 0.028f + lp2 * 0.35f * (Mathf.Exp(-Mathf.Repeat(t * 2f, 1f) * 26f) + 0.8f * Mathf.Exp(-Mathf.Repeat(t * 2f - 0.16f, 1f) * 26f)),
                    "deep horn" => (Mathf.Sin(P * 311 * t) + 0.7f * Mathf.Sin(P * 415.5f * t) + 0.3f * Mathf.Sin(P * 622 * t)) * 0.2f * Mathf.SmoothStep(0, 1, t / 0.05f) * Mathf.SmoothStep(1, 0, (t - 0.45f) / 0.5f),
                    // (a steam engine: four beats of exhaust to a turn of her wheels over the low roll of the train, and her whistle of three notes with breath in it)
                    "steam" => lp2 * 0.55f * Mathf.Exp(-Mathf.Repeat(t * 4f, 1f) * 5.5f) * (Mathf.Repeat(t * 4f, 4f) < 1f ? 1.25f : 1f) + lp * 1.1f + Mathf.Sin(P * 46 * t) * 0.05f + lp2 * 0.12f * Mathf.Exp(-Mathf.Repeat(t * 2f - 0.3f, 1f) * 22f),
                    "steam whistle" => (Mathf.Sin(P * 523 * t + Mathf.Sin(P * 5.5f * t) * 0.6f) + 0.8f * Mathf.Sin(P * 659 * t) + 0.6f * Mathf.Sin(P * 784 * t) + 0.25f * Mathf.Sin(P * 1568 * t) + lp2 * 1.4f) * 0.15f * Mathf.SmoothStep(0, 1, t / 0.09f) * Mathf.SmoothStep(1, 0, (t - 1.5f) / 0.7f),
                    "tram bell" => Bell(t, 1180) + Bell(t - 0.22f, 1180),
                    _ => Bell(t, 640)
                };
            }
            if (loop) for (int i = 0; i < 1500; i++) { float k = i / 1500f; d[i] = d[i] * k + d[n - 1500 + i] * (1 - k); }      // (and the noise in them)
            Clips[what] = c = AudioClip.Create(what, loop ? n - 1500 : n, 1, R, false); c.SetData(loop ? d.Take(n - 1500).ToArray() : d, 0); return c;
        }
    }

    /// <summary>The lighthouse's two beams, turning at night.</summary>
    public class LampTurn : MonoBehaviour
    {
        Material _m; Renderer _r; float _k;
        void Start()
        {
            if (Town.Blind) { enabled = false; return; }
            var sh = Resources.Load<Shader>("Shaders/Beam"); if (sh == null) { enabled = false; return; }
            _m = new Material(sh); var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>(); const int K = 20, J = 12;
            foreach (int s in new[] { 1, -1 })
            {
                int b = v.Count;
                for (int j = 0; j <= J; j++) for (int k = 0; k <= K; k++) { float u = j / (float)J, l = u * u * 620f, r = 0.5f + l * 0.035f, a = k * Mathf.PI * 2 / K; var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); v.Add(new Vector3(d.x * r, d.y * r, s * (1.2f + l))); n.Add(d); uv.Add(new Vector2(Mathf.Sqrt(u * u), 0)); }
                for (int j = 0; j < J; j++) for (int k = 0; k < K; k++) { int q = b + j * (K + 1) + k; if (s > 0) t.AddRange(new[] { q, q + 1, q + K + 1, q + 1, q + K + 2, q + K + 1 }); else t.AddRange(new[] { q, q + K + 1, q + 1, q + 1, q + K + 1, q + K + 2 }); }
            }
            var m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 1300);
            gameObject.AddComponent<MeshFilter>().sharedMesh = m; _r = gameObject.AddComponent<MeshRenderer>(); _r.sharedMaterial = _m; _r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        void Update()
        {
            var p = Town.One != null ? Town.One.Plan.props.Find(x => x.kind == "city_lighthouse") : null; float want = p != null && Shader.GetGlobalFloat("_TgTownLit") > 0.05f ? 0.5f : 0;
            _k = Mathf.MoveTowards(_k, want, Time.deltaTime * 0.3f); if (_r.enabled != _k > 0.001f) _r.enabled = _k > 0.001f; if (_k <= 0.001f || p == null) return;
            transform.SetPositionAndRotation(Town.One.Land.On(p.P, p.up) + TownThings.Turn(p) * new Vector3(0.45f, 22.23f, 0), Quaternion.Euler(0, (float)(Craft.Now * 24 % 360), 0)); _m.SetFloat("_Strength", _k);
        }
    }
}
