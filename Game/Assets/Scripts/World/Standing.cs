using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Together.Build;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// Things that stand in the land where they stand (shrines, Seats, border stones, towers, signposts): the model near by,
    /// a plainer one (its id with _mid) from further off, and solid in the shape of the plainer one, without its leaves,
    /// cloth and water: nobody bumps into a tuft of grass. The models are fetched one after the other once the town
    /// stands, so that nothing halts when the first of a kind comes in sight.
    /// </summary>
    public sealed class Standing : MonoBehaviour
    {
        /// <summary>Is there a model of it in this build? (Looked up without fetching it.)</summary>
        public static bool Has(string id)
        {
            if (_ids == null) { _ids = new HashSet<string>(); var t = Resources.Load<TextAsset>("catalogue"); if (t != null) foreach (var it in (Newtonsoft.Json.Linq.JArray)Newtonsoft.Json.Linq.JObject.Parse(t.text)["items"]) if ((string)it["cat"] == "landmarks") _ids.Add((string)it["id"]); }
            return _ids.Contains(id);
        }
        static HashSet<string> _ids;
        public static IEnumerable<string> Ids { get { Has(""); return _ids; } }

        static readonly Dictionary<string, Mesh> _solid = new Dictionary<string, Mesh>();
        static readonly string[] Soft = { "plant_", "fabric_", "glass_", "lamp_", "film_" }, Runs = { "mkwater", "mkfoam", "mkfire", "mkmist" };
        // (of the Seats: ice one can stand on, turf that is the ground there, weed that is only the color of the rock under it)
        static readonly Dictionary<string, string[]> Hard = new Dictionary<string, string[]> { ["seat_hoar"] = new[] { "mkice", "mkchair" }, ["seat_lamp"] = new[] { "mkbead" }, ["seat_rain"] = new[] { "_moss" }, ["seat_tide"] = new[] { "_moss", "mkweed" }, ["seat_root"] = new[] { "_moss" } };
        static bool Firm(Material m, string id) => m != null && !Runs.Any(m.name.Contains) && (!Soft.Any(m.name.StartsWith) || Hard.TryGetValue(id, out var h) && h.Any(m.name.Contains));
        /// <summary>What one bumps into: the plainer model's stone and wood, in one piece.</summary>
        static Mesh Solid(string id)
        {
            if (_solid.TryGetValue(id, out var was)) return was; var p = Has(id + "_mid") ? StreetBuilder.Prefab(id + "_mid") : StreetBuilder.Prefab(id); if (p == null) return _solid[id] = null;
            var v = new List<Vector3>(); var t = new List<int>(); var at = new Dictionary<int, int>(); var root = p.transform.worldToLocalMatrix;
            foreach (var f in p.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = f.sharedMesh; var r = f.GetComponent<MeshRenderer>(); if (m == null || r == null || !m.isReadable) continue; var mats = r.sharedMaterials; var to = root * f.transform.localToWorldMatrix; var points = m.vertices; at.Clear();
                for (int s = 0; s < m.subMeshCount; s++) { if (s < mats.Length && !Firm(mats[s], id)) continue; foreach (int i in m.GetTriangles(s)) { if (!at.TryGetValue(i, out int k)) { at[i] = k = v.Count; v.Add(to.MultiplyPoint3x4(points[i])); } t.Add(k); } }
            }
            if (t.Count == 0) return _solid[id] = null; var o = new Mesh { name = id + " solid", indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 }; o.SetVertices(v); o.SetTriangles(t, 0); return _solid[id] = o;
        }

        /// <summary>One of it, under something. near: how much of the picture's height it fills when the plainer one takes over; gone: when it is not drawn any more. Null: no model of it here.</summary>
        public static GameObject Put(string id, Transform under, float near = 0.10f, float gone = 0.004f, bool solid = true)
        {
            var p = Has(id) ? StreetBuilder.Prefab(id) : null; if (p == null) return null; var go = Part(id, p, under); var far = Has(id + "_mid") ? StreetBuilder.Prefab(id + "_mid") : null;
            var a = go.GetComponentsInChildren<Renderer>(); var lod = go.AddComponent<LODGroup>();
            if (far != null) { var q = Part("from further off", far, go.transform); lod.SetLODs(new[] { new LOD(near, a), new LOD(gone, q.GetComponentsInChildren<Renderer>()) }); } else lod.SetLODs(new[] { new LOD(gone, a) }); lod.RecalculateBounds();
            if (solid && Solid(id) is Mesh m) { Solids.Now(m); go.AddComponent<MeshCollider>().sharedMesh = m; } return go;
        }
        static GameObject Part(string name, GameObject p, Transform under)
        {
            var g = Instantiate(p, under); g.name = name; g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.identity; foreach (var c in g.GetComponentsInChildren<Collider>()) { c.enabled = false; Destroy(c); } return g;
        }

        // ------------------------------------------------------------------ fetched beforehand

        public static void Begin(Transform under) { if (_one != null || !BigLand.There) return; var g = new GameObject("Models of the land"); g.transform.SetParent(under, false); _one = g.AddComponent<Standing>(); }
        static Standing _one;
        System.Collections.IEnumerator Start()
        {
            while (!Town.Town.Ready) yield return null; yield return new WaitForSeconds(3f); Has("");
            foreach (var id in _ids.OrderBy(i => i).ToList())
            {
                if (StreetBuilder.Known(id)) continue; var q = Resources.LoadAsync<GameObject>("Catalogue/" + id); while (!q.isDone) yield return null; if (!StreetBuilder.Known(id)) StreetBuilder.Keep(id, q.asset as GameObject); yield return null;
            }
            foreach (var id in _ids.Where(i => !i.EndsWith("_mid")).ToList()) { var m = Solid(id); if (m == null) continue; var t = Solids.Ready(m); while (!t.IsCompleted) yield return null; }
        }
    }

    /// <summary>What lives about a shrine: water that runs, a fire that never quite goes out, bees, a sock in the wind, a light
    /// at night, and the small sound of it. Only while somebody is near.</summary>
    public sealed class ShrineLife : MonoBehaviour
    {
        Transform _fire, _bees, _sock; Quaternion _beesWas, _sockWas; Vector3 _fireWas, _beesAt, _upFire; Light _light; AudioSource _a; float _seed, _next, _bright, _loud; bool _near, _night; string _maker;
        static readonly Dictionary<Material, Material> _flows = new Dictionary<Material, Material>(); static Shader _flow; Smoulder _smoke;

        public static void Begin(GameObject model, string maker)
        {
            if (Net.NetGame.Headless || Application.isBatchMode && !TestOn) return; var q = model.AddComponent<ShrineLife>(); q._maker = maker; q._seed = (model.transform.position.x * 7.3f + model.transform.position.z * 3.1f) % 50f; q.Find();
        }
        /// <summary>For the test: it lives in a game without a picture too (and makes no sound).</summary>
        public static bool TestOn;
        public bool Burns => _fire != null; public bool Near => _near;

        void Find()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name.EndsWith("__fire")) { _fire = t; _fireWas = t.localScale; _upFire = Axis(t.InverseTransformDirection(Vector3.up)); } else if (t.name.EndsWith("__bees")) { _bees = t; _beesWas = t.localRotation; _beesAt = t.localPosition; } else if (t.name.EndsWith("__sock")) { _sock = t; _sockWas = t.localRotation; }
                var r = t.GetComponent<MeshRenderer>(); if (r != null && r.sharedMaterials.Any(m => m != null && (m.name.Contains("_mkwater") || m.name.Contains("_mkfoam")))) r.sharedMaterials = r.sharedMaterials.Select(Flows).ToArray();
            }
            if (_fire != null || _maker == "lamp") { _light = new GameObject("light").AddComponent<Light>(); _light.transform.SetParent(transform, false); _light.transform.position = _fire != null ? _fire.position + Vector3.up * 0.16f + transform.forward * 0.12f : transform.position + Vector3.up * 1.5f + transform.forward * 0.6f; _light.type = LightType.Point; _light.shadows = LightShadows.None; _light.range = _fire != null ? 5.5f : 7f; _light.color = _fire != null ? new Color(1f, 0.62f, 0.30f) : new Color(1f, 0.86f, 0.56f); _light.intensity = 0; _light.enabled = false; }
            if (_fire != null) _smoke = Smoulder.At(transform, _fire.position + Vector3.up * 0.55f);
        }
        static Vector3 Axis(Vector3 v) { v = new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z)); return v.x > v.y && v.x > v.z ? Vector3.right : v.y > v.z ? Vector3.up : Vector3.forward; }
        internal static Material Flows(Material m)
        {
            if (m == null || !(m.name.Contains("_mkwater") || m.name.Contains("_mkfoam"))) return m; if (_flows.TryGetValue(m, out var f) && f != null) return f; if (_flow == null) _flow = Resources.Load<Shader>("Shaders/Flow"); if (_flow == null) return m;
            f = new Material(_flow) { name = m.name + " running" }; f.SetColor("_BaseColor", m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white); f.SetFloat("_Foam", m.name.Contains("_mkfoam") ? 1 : 0); return _flows[m] = f;
        }

        void Update() { using (Hitches.Took("shrines")) Every(); }
        void Every()
        {
            if (Time.unscaledTime >= _next)
            {
                _next = Time.unscaledTime + 0.3f; float d = (transform.position - Fly.Drone.Eye).sqrMagnitude; _near = d < 45f * 45f; _night = Weather.One != null && Weather.One.Night > 0.3f || Landmarks.LowSun; if (_smoke != null) _smoke.on = _near; if (_light != null) _light.enabled = _near && (_fire != null || _night);
                bool hear = d < 14f * 14f && UI.Settings.WeatherVolume > 0; if (hear && _a == null) Voice(); if (_a != null && !hear && _a.isPlaying && _a.volume < 0.002f) _a.Stop();
            }
            if (!_near) return; float t = Time.time + _seed;
            if (_a != null) { bool hear = (transform.position - Fly.Drone.Eye).sqrMagnitude < 13f * 13f; _a.volume = Mathf.MoveTowards(_a.volume, hear ? _loud * UI.Settings.WeatherVolume : 0, Time.deltaTime * 0.2f); if (hear && !_a.isPlaying) _a.Play(); }
            if (_fire != null) { float f = 0.55f * Mathf.PerlinNoise(t * 5.1f, 3.3f) + 0.45f * Mathf.PerlinNoise(t * 11.7f, 9.1f); _fire.localScale = _fireWas + Vector3.Scale(_fireWas, _upFire) * ((f - 0.42f) * 0.75f) + Vector3.Scale(_fireWas, Vector3.one - _upFire) * ((0.5f - f) * 0.12f); _bright = Mathf.Lerp(_bright, (0.8f + f * 1.1f) * (_night ? 1.5f : 0.7f), 0.35f); _light.intensity = _bright; }
            else if (_light != null) _light.intensity = Mathf.MoveTowards(_light.intensity, _night ? 1.3f : 0, Time.deltaTime);
            if (_bees != null) { var up = transform.InverseTransformDirection(Vector3.up); _bees.localRotation = Quaternion.AngleAxis(Mathf.Sin(t * 0.7f) * 38f + Mathf.Sin(t * 2.3f) * 9f, up) * _beesWas; _bees.localPosition = _beesAt + up * (Mathf.Sin(t * 3.1f) * 0.022f + Mathf.Sin(t * 7.9f) * 0.008f) + Vector3.Cross(up, Vector3.right) * (Mathf.Sin(t * 5.3f) * 0.014f); }
            if (_sock != null) { var up = transform.InverseTransformDirection(Vector3.up); float gust = 0.5f + 0.5f * Mathf.PerlinNoise(t * 0.4f, 1.7f); _sock.localRotation = Quaternion.AngleAxis((Mathf.Sin(t * 2.1f) * 9f + Mathf.Sin(t * 5.7f) * 4f) * gust, up) * Quaternion.AngleAxis((Mathf.Sin(t * 3.3f + 1) * 5f - 4f * (1 - gust)), Vector3.Cross(up, Vector3.forward)) * _sockWas; }
        }

        // ---- the small sound of it
        void Voice()
        {
            AudioClip c = null; float far = 11f; switch (_maker) { case "rain": c = LandSounds.Clip("brook"); _loud = 0.42f; break; case "kiln": c = Made("fire"); _loud = 0.55f; break; case "root": c = Made("bees"); _loud = 0.10f; far = 4.5f; break; case "tide": c = Made("pipes"); _loud = 0.20f; break; } if (c == null) return;
            var g = new GameObject("sound"); g.transform.SetParent(transform, false); g.transform.position = transform.position + Vector3.up * 1.2f; _a = g.AddComponent<AudioSource>(); _a.clip = c; _a.loop = true; _a.playOnAwake = false; _a.spatialBlend = 1; _a.rolloffMode = AudioRolloffMode.Linear; _a.minDistance = 0.8f; _a.maxDistance = far; _a.dopplerLevel = 0; _a.volume = 0; _a.priority = 200; _a.mute = Application.isBatchMode; _a.time = Mathf.Repeat(_seed, c.length * 0.9f); if (_maker == "rain") _a.pitch = 1.25f;
        }
        static readonly Dictionary<string, AudioClip> _made = new Dictionary<string, AudioClip>();
        internal static AudioClip Made(string what)
        {
            if (_made.TryGetValue(what, out var had) && had != null) return had; const int Rate = 32000; int n = Rate * (what == "pipes" ? 12 : what == "deep" ? 16 : what == "drops" ? 23 : 6); var d = new float[n]; var rnd = new System.Random(what.Length * 77); float a = 0, b = 0, ph = 0; const float Tau = 6.2831853f;
            for (int i = 0; i < n; i++)
            {
                float w = (float)rnd.NextDouble() * 2 - 1, t = i / (float)Rate, u = t / (n / (float)Rate) * Tau;
                if (what == "fire") { a += (w - a) * 0.03f; b += (w - b) * 0.25f; d[i] += a * 1.1f * (0.8f + 0.2f * Mathf.Sin(u * 5)) + b * 0.03f; }
                else if (what == "deep") { a += (w - a) * 0.012f; float slow = 0.6f + 0.4f * Mathf.Sin(u * 2 - 1.57f); d[i] = Mathf.Sin(55f * t * Tau) * 0.30f * slow + Mathf.Sin(82.5f * t * Tau) * 0.20f * (0.55f + 0.45f * Mathf.Sin(u * 3)) + Mathf.Sin(110.25f * t * Tau) * 0.10f * (0.5f + 0.5f * Mathf.Sin(u * 5 + 1)) + Mathf.Sin(164.8f * t * Tau) * 0.035f * Mathf.Max(0, Mathf.Sin(u * 2 + 2)) + a * 1.4f * slow; }
                else if (what == "drops") { }
                else if (what == "bees") { ph += (176f + 14f * Mathf.Sin(u * 3) + 9f * Mathf.Sin(u * 7)) / Rate; float s = Mathf.Repeat(ph, 1f) * 2 - 1; a += (s - a) * 0.22f; d[i] = a * (0.55f + 0.45f * Mathf.Sin(u * 4) * Mathf.Sin(u * 9 + 1)); }
                else { a += (w - a) * 0.06f; b += (a - b) * 0.06f; float s = (a - b) * 0.5f; int k = 0; foreach (float tone in new[] { 146.8f, 196f, 220f, 293.7f }) { float e = Mathf.Pow(Mathf.Max(0, Mathf.Sin(u * (1 + k % 2) + k * 1.57f)), 3); s += e * (Mathf.Sin(Mathf.Round(tone * 12) / 12 * t * Tau) * 0.22f + Mathf.Sin(Mathf.Round(tone * 12) / 12 * 2 * t * Tau) * 0.05f); k++; } d[i] = s; }
            }
            if (what == "fire") for (int k = 0; k < 46; k++) { int at = rnd.Next(n - 4000); float loud = 0.15f + 0.6f * (float)(rnd.NextDouble() * rnd.NextDouble()), life = 40 + rnd.Next(260); for (int i = 0; i < 3000; i++) d[at + i] += ((float)rnd.NextDouble() * 2 - 1) * Mathf.Exp(-i / life) * loud; }
            if (what == "drops") foreach (var (when, hz, loud) in new[] { (1.3f, 1150f, 1f), (4.9f, 1420f, 0.6f), (9.2f, 1010f, 0.85f), (12.1f, 1420f, 0.4f), (16.6f, 1180f, 0.9f), (20.4f, 1310f, 0.5f) }) { int at = (int)(when * Rate); float turn = 0; for (int i = 0; i < Rate * 0.9f && at + i < n; i++) { float s = i / (float)Rate; turn += hz * (1 + 0.55f * (1 - Mathf.Exp(-s * 60f))) / Rate; float drop = Mathf.Sin(turn * Tau) * Mathf.Exp(-s * 34f) * Mathf.Clamp01(s * 900f); d[at + i] += drop * loud; for (int k = 1; k < 5; k++) { int late = at + i + (int)(Rate * 0.093f * k * (1 + 0.13f * k)); if (late < n) d[late] += drop * loud * Mathf.Pow(0.42f, k); } } }
            int over = Rate / 5; for (int i = 0; i < over; i++) { float f = i / (float)over; d[i] = d[i] * f + d[n - over + i] * (1 - f); } var o = new float[n - over]; Array.Copy(d, o, n - over); float peak = 1e-4f; foreach (float q in o) peak = Mathf.Max(peak, Mathf.Abs(q)); for (int i = 0; i < o.Length; i++) o[i] *= 0.7f / peak;
            var c = AudioClip.Create("shrine " + what, o.Length, 1, Rate, false); c.SetData(o, 0); return _made[what] = c;
        }
        void OnDestroy() { if (_smoke != null) Destroy(_smoke.gameObject); }
    }

    /// <summary>A thin smoke from a small fire: a few soft puffs that rise, grow and are gone.</summary>
    public sealed class Smoulder : MonoBehaviour
    {
        public bool on; const int N = 9; Mesh _m; MeshRenderer _r; readonly Vector3[] _v = new Vector3[N * 4]; readonly Vector2[] _u = new Vector2[N * 4], _i = new Vector2[N * 4]; readonly Color[] _c = new Color[N * 4]; float _t;
        public static Smoulder At(Transform under, Vector3 at)
        {
            var mat = Games.SmokeMachine.SmokeMaterial(); if (mat == null) return null; var g = new GameObject("smoke"); g.transform.SetParent(under, true); g.transform.SetPositionAndRotation(at, Quaternion.identity); var s = g.AddComponent<Smoulder>(); s._m = new Mesh { name = "smoke" }; s._m.MarkDynamic(); g.AddComponent<MeshFilter>().sharedMesh = s._m; s._r = g.AddComponent<MeshRenderer>(); s._r.sharedMaterial = mat; s._r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; s._r.receiveShadows = false;
            var t = new int[N * 6]; for (int k = 0; k < N; k++) { int a = k * 4, b = k * 6; t[b] = a; t[b + 1] = a + 1; t[b + 2] = a + 2; t[b + 3] = a; t[b + 4] = a + 2; t[b + 5] = a + 3; } s._m.vertices = s._v; s._m.triangles = t; return s;
        }
        void Update()
        {
            using var tookHere = Hitches.Took("places");
            if (_r.enabled != on) _r.enabled = on; if (!on) return; var cam = Camera.main; if (cam == null) return; _t += Time.deltaTime; var right = cam.transform.right; var up = cam.transform.up; var s = RenderSettings.ambientProbe; float sky = Mathf.Clamp01((s[0, 0] + s[1, 0] + s[2, 0]) / 3f * 1.4f + 0.12f);
            var wind = new Vector3(0.16f, 0, 0.09f); for (int k = 0; k < N; k++)
            {
                float life = 3.6f, a = Mathf.Repeat(_t / life + k / (float)N, 1f); int round = Mathf.FloorToInt(_t / life + k / (float)N); float size = Mathf.Lerp(0.05f, 0.30f, a), side = Mathf.Sin(round * 12.9f + k * 78.2f); var at = Vector3.up * (a * 1.35f) + wind * (a * a * 2.6f) + new Vector3(side, 0, Mathf.Cos(k * 5.1f + round)) * (0.05f + a * 0.07f);
                float thick = Mathf.Sin(Mathf.Clamp01(a * 1.05f) * Mathf.PI) * 0.30f; var c = new Color(0.86f * sky, 0.84f * sky, 0.86f * sky, thick);
                for (int q = 0; q < 4; q++) { float x = q == 0 || q == 3 ? -1 : 1, y = q < 2 ? -1 : 1; _v[k * 4 + q] = at + (right * x + up * y) * size; _u[k * 4 + q] = new Vector2(x, y); _i[k * 4 + q] = new Vector2(k * 1.7f + round * 0.37f, size); _c[k * 4 + q] = c; }
            }
            _m.vertices = _v; _m.uv = _u; _m.uv2 = _i; _m.colors = _c; _m.bounds = new Bounds(Vector3.up * 0.9f, new Vector3(3, 3, 3));
        }
        void OnDestroy() { if (_m != null) Destroy(_m); }
    }
}
