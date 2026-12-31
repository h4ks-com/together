using System;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// What lives about a Maker's Seat: the falls of Rain's Bowl run, thunder softly and lift a mist off the pool; the sea
    /// breathes through Tide's pipes, one after the other, each with its own low note and a burst of spray; the Lamp's round
    /// window throws its colors on the ground wherever the sun stands; the arch of the Kiln flickers and lets sparks go;
    /// bees round the Root's hollow and its lamps at night; fine snow off the lip before Hoar's chair; the crack in the Deep's
    /// stone breathes light, candles flicker before it, something hums and somewhere water drips. Only while somebody
    /// is near; the sounds go with the slider for the weather and are heard from where one's own ears are.
    /// </summary>
    public sealed class SeatLife : MonoBehaviour
    {
        Shrines.Shrine _s; float _next, _seed; bool _near, _night; readonly List<Voice> _voices = new List<Voice>(); readonly List<(Light l, float day, float night, bool flicker)> _lights = new List<(Light, float, float, bool)>(); readonly List<Puffs> _puffs = new List<Puffs>(); Transform _bees; Vector3 _beesAt; Quaternion _beesWas;
        /// <summary>For the test: how many of each there are, and what the last blow was.</summary>
        public int Mists => _puffs.Count; public int Lights => _lights.Count; public int Voices => _voices.Count; public bool Bees => _bees != null; public bool Colors => _glass != null; public int Blown { get; private set; }

        public static void Begin(GameObject model, Shrines.Shrine s)
        {
            if (Net.NetGame.Headless || Application.isBatchMode && !ShrineLife.TestOn) return; var q = model.AddComponent<SeatLife>(); q._s = s; q._seed = s.id * 3.7f; q.Find();
        }

        sealed class Voice { public string what; public Vector3 at; public float loud, near, far, pitch = 1; public AudioSource a; public Func<AudioClip> clip; }
        Transform[] Marks(string begins) => GetComponentsInChildren<Transform>(true).Where(t => t.name.Contains("at_" + begins) && !t.name.Contains("_mid")).GroupBy(t => t.name).Select(g => g.First()).OrderBy(t => t.name, StringComparer.Ordinal).ToArray();
        Vector3 At(float u, float v, float z) => SeatLand.Out(_s, u, v, z);

        void Find()
        {
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true)) if (r.sharedMaterials.Any(m => m != null && (m.name.Contains("_mkwater") || m.name.Contains("_mkfoam")))) r.sharedMaterials = r.sharedMaterials.Select(ShrineLife.Flows).ToArray();
            switch (_s.maker.id)
            {
                case "deep":
                    foreach (var m in Marks("lamp")) Lamp(m.position + Vector3.down * DeepDoor.LampLow, DeepRoad.Glow("tockhollow"), 15, DeepDoor.LampLight, DeepDoor.LampLight, false);
                    foreach (float u in new[] { -4.6f, 4.6f }) Lamp(At(u, 4.0f, 1.15f), new Color(1f, 0.66f, 0.34f), 13, 6.5f, 6.5f, true);
                    foreach (var (u, v) in new[] { (-7.8f, 0.8f), (7.9f, 1.6f) }) Lamp(At(u, v, 2.3f), new Color(0.60f, 0.50f, 1f), 18, 11f, 11f, false);
                    Lamp(At(0, -3.4f, 7.0f), new Color(0.86f, 0.79f, 1f), 26, 26f, 26f, false); _breath = _lights.Count; Lamp(At(0, 2.9f, 3.6f), new Color(0.74f, 0.64f, 1f), 18, 9f, 9f, false); Lamp(At(0, 3.6f, 9.0f), new Color(0.74f, 0.64f, 1f), 18, 12f, 12f, false);
                    foreach (var r in GetComponentsInChildren<MeshRenderer>(true)) { var ms = r.sharedMaterials; bool any = false; for (int i = 0; i < ms.Length; i++) if (ms[i] != null && (ms[i].name.Contains("windowviolet") || ms[i].name.Contains("windowhand")) && ms[i].HasProperty("_EmissionColor")) { if (!_glows.TryGetValue(ms[i], out var g)) { g = new Material(ms[i]) { name = ms[i].name + " breathing" }; _glows[ms[i]] = g; _glow.Add((g, g.GetColor("_EmissionColor"))); } ms[i] = g; any = true; } if (any) r.sharedMaterials = ms; }
                    _puffs.Add(Puffs.Make(transform, At(0, 2.2f, 0.4f), new Puffs.Kind { n = 34, life = 11f, from = 0.012f, to = 0.022f, rise = 6.5f, wide = 6.5f, thick = 1, color = new Color(0.62f, 0.48f, 1.3f), glows = true, sway = 0.9f }));
                    _voices.Add(new Voice { what = "the deep", at = At(0, 5f, 3f), loud = 0.20f, near = 3f, far = 38, clip = () => ShrineLife.Made("deep") }); _voices.Add(new Voice { what = "drops", at = At(-6.5f, -4f, 0.3f), loud = 0.16f, near = 2f, far = 26, clip = () => ShrineLife.Made("drops") });
                    _all = GetComponentsInChildren<Renderer>(true); break;
                case "rain":
                    foreach (var m in Marks("mist")) { _puffs.Add(Puffs.Make(transform, m.position, new Puffs.Kind { n = 16, life = 5.2f, from = 0.5f, to = 2.1f, rise = 2.6f, wide = 1.5f, thick = 0.24f, color = new Color(0.93f, 0.97f, 1f) })); _voices.Add(new Voice { what = "fall", at = m.position + Vector3.up * 0.6f, loud = 0.34f, near = 3.5f, far = 60, pitch = 1.12f + 0.06f * _voices.Count, clip = () => LandSounds.Clip("fall") }); }
                    break;
                case "tide":
                    foreach (var m in Marks("blow")) _blows.Add((m.position, Puffs.Make(transform, m.position, new Puffs.Kind { n = 14, life = 1.9f, from = 0.35f, to = 1.5f, rise = 4.6f, wide = 0.9f, fall = 3.4f, thick = 0.55f, color = new Color(0.97f, 0.99f, 1f), once = true })));
                    _puffs.AddRange(_blows.Select(b => b.p)); _nextBlow = Time.time + 2; break;
                case "lamp": _glass = Glass(); break;
                case "kiln":
                    Lamp(At(0, 1.4f, 3.2f), new Color(1f, 0.52f, 0.22f), 17, 1.1f, 2.6f, true); Lamp(At(0, -3.2f, 1.6f), new Color(1f, 0.60f, 0.30f), 9, 0.3f, 1.2f, true);
                    _puffs.Add(Puffs.Make(transform, At(0, 4.4f, 0.2f), new Puffs.Kind { n = 26, life = 4.6f, from = 0.05f, to = 0.02f, rise = 7.5f, wide = 3.6f, thick = 1, color = new Color(2.6f, 0.95f, 0.22f), glows = true })); break;
                case "root":
                    _bees = GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.EndsWith("__bees")); if (_bees != null) { _beesAt = _bees.localPosition; _beesWas = _bees.localRotation; }
                    _voices.Add(new Voice { what = "bees", at = At(0.12f, 2.6f, 5.6f), loud = 0.10f, near = 1.5f, far = 13, clip = () => ShrineLife.Made("bees") }); foreach (var (u, v) in new[] { (-5.5f, 1.5f), (5.0f, 0.5f), (0.5f, -3.5f) }) Lamp(At(u, v, 6.6f), new Color(1f, 0.80f, 0.48f), 12, 0, 1.5f, false); break;
                case "hoar":
                    Lamp(At(0, 4.2f, 6.2f), new Color(0.52f, 0.78f, 1f), 15, 0, 1.5f, false); Lamp(At(0, -3f, 3f), new Color(0.62f, 0.80f, 1f), 9, 0, 0.7f, false);
                    _puffs.Add(Puffs.Make(transform, At(0, -4.2f, 0.3f), new Puffs.Kind { n = 40, life = 9f, from = 0.035f, to = 0.03f, rise = -12.5f, wide = 9f, thick = 1, color = new Color(0.50f, 0.58f, 0.70f), glows = true, sway = 1.4f })); break;
            }
        }
        int _breath = -1; readonly Dictionary<Material, Material> _glows = new Dictionary<Material, Material>(); readonly List<(Material m, Color c)> _glow = new List<(Material, Color)>(); Renderer[] _all; bool _seen = true;
        /// <summary>For the test: how strongly the crack shines just now (1: as it was made).</summary>
        public float Breath { get; private set; } = 1; public int Glows => _glow.Count;
        void Lamp(Vector3 at, Color c, float range, float day, float night, bool flicker) { var l = new GameObject("light").AddComponent<Light>(); l.transform.SetParent(transform, false); l.transform.position = at; l.type = LightType.Point; l.shadows = LightShadows.None; l.range = range; l.color = c; l.intensity = 0; l.enabled = false; _lights.Add((l, day, night, flicker)); }

        void Update() { using (Hitches.Took("Seats")) Every(); }
        void Every()
        {
            float t = Time.time + _seed; var ear = Fly.Drone.Eye;
            if (Time.unscaledTime >= _next)
            {
                _next = Time.unscaledTime + 0.3f; _near = (_s.at - ear).sqrMagnitude < 130f * 130f; _night = Weather.One != null && Weather.One.Night > 0.3f || Landmarks.LowSun; foreach (var p in _puffs) p.on = _near; foreach (var (l, day, night, _) in _lights) l.enabled = _near && (day > 0 || _night || l.intensity > 0.01f); if (_glass != null) Shine();
                // (what is under the ground is not drawn for anybody who stands on top of it)
                if (_all != null) { bool see = Down.EyeUnder && _near; if (see != _seen) { _seen = see; foreach (var r in _all) if (r != null) r.enabled = see; } if (!see) { foreach (var (l, _, _, _) in _lights) l.enabled = false; foreach (var p in _puffs) p.on = false; } }
                foreach (var v in _voices) if (v.a == null && (v.at - ear).sqrMagnitude < v.far * v.far && UI.Settings.WeatherVolume > 0) Speak(v);
            }
            foreach (var v in _voices) if (v.a != null) { bool hear = (v.at - ear).sqrMagnitude < v.far * v.far * 0.95f; v.a.volume = Mathf.MoveTowards(v.a.volume, hear ? v.loud * UI.Settings.WeatherVolume : 0, Time.deltaTime * 0.25f); if (hear && !v.a.isPlaying) v.a.Play(); else if (!hear && v.a.isPlaying && v.a.volume < 0.002f) v.a.Stop(); }
            if (_blows.Count > 0 && Time.time > _nextBlow) Blow(ear);
            if (!_near) return;
            // (the crack's light swells and sinks as slowly as somebody asleep breathes)
            if (_breath >= 0) { float a = Mathf.Sin(t * 0.78f), b = 0.5f + 0.5f * a; Breath = Mathf.Lerp(0.62f, 1.25f, b * b * (3 - 2 * b)); foreach (var (m, c) in _glow) m.SetColor("_EmissionColor", new Color(c.r * Breath, c.g * Breath, c.b * Breath, c.a)); }
            for (int i = 0; i < _lights.Count; i++) { var (l, day, night, flicker) = _lights[i]; float want = _night ? night : day; if (_breath >= 0 && i >= _breath) want *= Breath; if (flicker) want *= 0.96f + 0.08f * Mathf.PerlinNoise(t * 0.35f, i * 7.7f); l.intensity = Mathf.MoveTowards(l.intensity, want, Time.deltaTime * 0.8f); }
            if (_bees != null) { var up = transform.InverseTransformDirection(Vector3.up); var side = transform.InverseTransformDirection(transform.right); _bees.localPosition = _beesAt + up * (Mathf.Sin(t * 1.9f) * 0.10f + Mathf.Sin(t * 5.3f) * 0.04f) + side * (Mathf.Sin(t * 1.3f) * 0.13f + Mathf.Sin(t * 4.1f) * 0.03f); }
        }
        void Speak(Voice v)
        {
            var c = v.clip(); if (c == null) return; var g = new GameObject("sound: " + v.what); g.transform.SetParent(transform, false); g.transform.position = v.at; var a = v.a = g.AddComponent<AudioSource>(); a.clip = c; a.loop = true; a.playOnAwake = false; a.spatialBlend = 1; a.spread = 40; a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = v.near; a.maxDistance = v.far; a.dopplerLevel = 0; a.volume = 0; a.pitch = v.pitch; a.priority = 200; a.mute = Application.isBatchMode; a.time = Mathf.Repeat(_seed + v.at.x, c.length * 0.9f);
        }

        // ------------------------------------------------------------------ the sea in Tide's pipes

        readonly List<(Vector3 at, Puffs p)> _blows = new List<(Vector3, Puffs)>(); float _nextBlow; int _which;
        static readonly float[] Notes = { 220f, 164.8f, 146.8f, 110f };      // (the longer the pipe the lower)
        void Blow(Vector3 ear)
        {
            // (a swell comes in every eight seconds or so and runs along the pipes: one or two of them speak)
            int k = _which = (_which + (UnityEngine.Random.value < 0.75f ? 1 : 2)) % _blows.Count; _nextBlow = Time.time + UnityEngine.Random.Range(4.5f, 9.5f); Blown++; float d = (_blows[k].at - ear).magnitude; if (d < 160) _blows[k].p.Burst(); if (d > 110 || UI.Settings.WeatherVolume <= 0 || Application.isBatchMode) return;
            var g = new GameObject("a pipe"); g.transform.position = _blows[k].at; var a = g.AddComponent<AudioSource>(); a.clip = Pipe(k); a.spatialBlend = 1; a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = 5; a.maxDistance = 110; a.dopplerLevel = 0; a.priority = 190; a.volume = 0.34f * UI.Settings.WeatherVolume; a.Play(); Destroy(g, a.clip.length + 0.2f);
        }
        static readonly AudioClip[] _pipes = new AudioClip[4];
        /// <summary>One pipe's voice: breath first, then the note swelling out of it and sinking away with the water.</summary>
        static AudioClip Pipe(int k)
        {
            k %= Notes.Length; if (_pipes[k] != null) return _pipes[k]; const int Rate = 32000; const float Tau = 6.2831853f; int n = (int)(Rate * 4.6f); var d = new float[n]; var rnd = new System.Random(k * 31 + 5); float a = 0, b = 0, f = Notes[k];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, w = (float)rnd.NextDouble() * 2 - 1; a += (w - a) * 0.10f; b += (a - b) * 0.10f; float breath = Mathf.SmoothStep(0, 1, t / 0.35f) * Mathf.Exp(-Mathf.Max(0, t - 0.5f) * 1.1f), tone = Mathf.SmoothStep(0, 1, (t - 0.18f) / 0.75f) * Mathf.Exp(-Mathf.Max(0, t - 1.2f) * 0.95f) * Mathf.SmoothStep(1, 0, (t - 3.8f) / 0.8f);
                float bend = f * (1 + 0.004f * Mathf.Sin(t * 5.1f)) * (1 - 0.012f * Mathf.Exp(-t * 4)), ph = bend * t * Tau; d[i] = (a - b) * 0.55f * breath + tone * (Mathf.Sin(ph) * 0.42f + Mathf.Sin(ph * 2) * 0.09f + Mathf.Sin(ph * 3) * 0.13f + Mathf.Sin(ph * 5) * 0.03f);
            }
            var c = AudioClip.Create("pipe " + k, n, 1, Rate, false); c.SetData(d, 0); return _pipes[k] = c;
        }

        // ------------------------------------------------------------------ the Lamp's window on the ground

        Mesh _glass; MeshRenderer _glassR; Material _glassM; Vector3[] _gv; static readonly Color[] Panes = { new Color(1f, 0.66f, 0.22f), new Color(0.24f, 0.62f, 1f), new Color(0.18f, 0.86f, 0.68f), new Color(1f, 0.38f, 0.56f) };
        const int Wedges = 11, Along = 3, Rings = 5;
        static MoodController _moods;
        Mesh Glass()
        {
            var sh = Resources.Load<Shader>("Shaders/Glint"); if (sh == null) return null; var c = new List<Color>(); var t = new List<int>(); for (int w = 0; w < Wedges; w++) for (int r = 0; r <= Rings; r++) for (int k = 0; k <= Along; k++) { var q = r < 2 ? new Color(1f, 0.80f, 0.42f) : Panes[(w * 3) % 4]; if (r == Rings) q = Color.black; c.Add(q); }
            for (int w = 0; w < Wedges; w++) for (int r = 0; r < Rings; r++) for (int k = 0; k < Along; k++) { int a = (w * (Rings + 1) + r) * (Along + 1) + k, b = a + Along + 1; t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); }
            _gv = new Vector3[c.Count]; var m = new Mesh { name = "the window's colors" }; m.MarkDynamic(); m.vertices = _gv; m.SetColors(c); m.uv = new Vector2[c.Count]; m.triangles = t.ToArray(); var g = new GameObject("the window's colors"); g.transform.SetParent(transform, false); g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); g.AddComponent<MeshFilter>().sharedMesh = m; _glassR = g.AddComponent<MeshRenderer>(); _glassR.sharedMaterial = _glassM = new Material(sh) { name = "window's colors" }; _glassR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; _glassR.enabled = false; return m;
        }
        /// <summary>Where the sun throws them: every pane's corner from the window down to the ground.</summary>
        void Shine()
        {
            var sun = RenderSettings.sun; var to = sun != null ? -sun.transform.forward : Vector3.up; if (_moods == null) _moods = FindFirstObjectByType<MoodController>(); float up = _moods != null ? _moods.SunInSky : 1, much = _near && sun != null && sun.enabled ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.10f, 0.30f, to.y)) * Mathf.Clamp01(up) * Mathf.Clamp01(sun.intensity) * (Weather.One != null ? 1 - 0.9f * Weather.One.Covered : 1) : 0;
            if (much < 0.02f) { _glassR.enabled = false; return; } _glassR.enabled = true; _glassM.SetFloat("_Bright", 0.30f * much); int i = 0; var b = new Bounds(); float floor = _s.at.y + 0.085f;
            for (int w = 0; w < Wedges; w++) for (int r = 0; r <= Rings; r++) for (int k = 0; k <= Along; k++)
            {
                float a = (w + Mathf.Lerp(0.05f, 0.95f, k / (float)Along)) / Wedges * Mathf.PI * 2, q = r == 0 ? 0 : r == 1 ? 0.36f : r == 2 ? 0.44f : r == 3 ? 0.9f : r == 4 ? 1.18f : 1.30f; var p = At(Mathf.Cos(a) * q, 3.1f, 14.9f + Mathf.Sin(a) * q * 1.45f); float y = floor; Vector3 g = p;
                for (int go = 0; go < 3; go++) { g = p - to * ((p.y - y) / to.y); if (new Vector2(g.x - _mid.x, g.z - _mid.y).sqrMagnitude < 11.2f * 11.2f) y = floor; else { float h = Ground.Height(Build.PlanDoc.Plan(g)); if (float.IsNaN(h)) break; y = h + 0.06f; } }
                _gv[i++] = g; if (i == 1) b = new Bounds(g, Vector3.one); else b.Encapsulate(g);
            }
            _glass.vertices = _gv; _glass.bounds = b;
        }
        Vector2 _mid { get { var m = At(0, 3.2f, 0); return new Vector2(m.x, m.z); } }

        void OnDestroy() { foreach (var (m, _) in _glow) if (m != null) Destroy(m); if (_glass != null) Destroy(_glass); if (_glassM != null) Destroy(_glassM); }
    }

    /// <summary>Soft puffs that come out of one place again and again (mist, spray, sparks, fine snow), or once when told to (Burst).</summary>
    public sealed class Puffs : MonoBehaviour
    {
        public struct Kind { public int n; public float life, from, to, rise, wide, fall, thick, sway; public Color color; public bool once, glows; }
        public bool on; Kind _k; Mesh _m; MeshRenderer _r; Vector3[] _v; Vector2[] _u, _i; Color[] _c; float _t, _burst = -99; static Material _glow;

        public static Puffs Make(Transform under, Vector3 at, Kind k)
        {
            Material mat; if (k.glows) { if (_glow == null) { var sh = Resources.Load<Shader>("Shaders/Glint"); if (sh != null) _glow = new Material(sh) { name = "Glint" }; } mat = _glow; } else mat = Games.SmokeMachine.SmokeMaterial();
            var g = new GameObject(k.once ? "spray" : "mist"); g.transform.SetParent(under, true); g.transform.SetPositionAndRotation(at, Quaternion.identity); var p = g.AddComponent<Puffs>(); p._k = k; int n = k.n; p._v = new Vector3[n * 4]; p._u = new Vector2[n * 4]; p._i = new Vector2[n * 4]; p._c = new Color[n * 4]; p._m = new Mesh { name = "puffs" }; p._m.MarkDynamic(); g.AddComponent<MeshFilter>().sharedMesh = p._m; p._r = g.AddComponent<MeshRenderer>(); p._r.sharedMaterial = mat; p._r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; p._r.receiveShadows = false; p._r.enabled = false;
            var t = new int[n * 6]; for (int q = 0; q < n; q++) { int a = q * 4, b = q * 6; t[b] = a; t[b + 1] = a + 1; t[b + 2] = a + 2; t[b + 3] = a; t[b + 4] = a + 2; t[b + 5] = a + 3; } p._m.vertices = p._v; p._m.triangles = t; return p;
        }
        public void Burst() => _burst = Time.time;
        static float R(float q) => Mathf.Repeat(Mathf.Sin(q * 78.233f) * 43758.547f, 1f);
        void Update()
        {
            using var tookHere = Hitches.Took("cloth and cushions");
            bool now = on && _r.sharedMaterial != null && (!_k.once || Time.time - _burst < _k.life * 1.5f); if (_r.enabled != now) _r.enabled = now; if (!now) return; var cam = Camera.main; if (cam == null) return; _t += Time.deltaTime; var right = cam.transform.right; var up = cam.transform.up; float sky = 1; if (!_k.glows) { var s = RenderSettings.ambientProbe; sky = Mathf.Clamp01((s[0, 0] + s[1, 0] + s[2, 0]) / 3f * 1.4f + 0.12f); }
            for (int k = 0; k < _k.n; k++)
            {
                float a; int round = 0; if (_k.once) a = (Time.time - _burst - k * 0.035f) / (_k.life * Mathf.Lerp(0.7f, 1, R(k * 3.1f))); else { float q = _t / _k.life + k / (float)_k.n; a = Mathf.Repeat(q, 1f); round = Mathf.FloorToInt(q); }
                bool gone = a <= 0 || a >= 1; float seed = k * 1.7f + round * 0.37f, w = R(seed + 0.3f) * Mathf.PI * 2, far = _k.wide * Mathf.Sqrt(R(seed + 0.7f)); float open = _k.once ? 0.18f + 0.82f * a : 1; var at = new Vector3(Mathf.Cos(w) * far * open, _k.rise * (_k.once ? Mathf.Lerp(0.7f, 1.15f, R(seed)) : 1) * a - _k.fall * a * a, Mathf.Sin(w) * far * open); if (_k.rise < 0) at.y -= _k.rise; if (_k.sway > 0) at += new Vector3(Mathf.Sin(_t * 0.7f + k * 2.1f), 0, Mathf.Cos(_t * 0.53f + k * 1.3f)) * (_k.sway * a);
                float size = gone ? 0 : Mathf.Lerp(_k.from, _k.to, a); var c = _k.color * sky; c.a = gone ? 0 : _k.thick * Mathf.Sin(Mathf.Clamp01(a * 1.04f) * Mathf.PI); for (int q = 0; q < 4; q++) { float x = q == 0 || q == 3 ? -1 : 1, y = q < 2 ? -1 : 1; _v[k * 4 + q] = at + (right * x + up * y) * size; _u[k * 4 + q] = new Vector2(x, y); _i[k * 4 + q] = new Vector2(seed, size); _c[k * 4 + q] = c; }
            }
            _m.vertices = _v; _m.uv = _u; _m.uv2 = _i; _m.colors = _c; float h = Mathf.Abs(_k.rise) + 3, e = (_k.wide + _k.sway) * 2 + 3; _m.bounds = new Bounds(Vector3.up * (h * 0.5f - 1), new Vector3(e, h + 2, e));
        }
        void OnDestroy() { if (_m != null) Destroy(_m); }
    }
}
