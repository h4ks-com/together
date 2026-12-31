using System.Collections.Generic;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// The air in the house: dust floating in every room (kept sparse), and light coming in at the windows. Wherever
    /// the sun or moon really shines on a window, a soft shaft slants in from it with dust glinting inside, and lands
    /// as a pool of light in the window's shape. By day it's pale and steep; at dusk long and deep gold; at night
    /// faint silver-blue moonbeams; none in the eerie mood. A smoke machine's haze makes the shafts stronger.
    /// </summary>
    public class Air : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void AheadOfBoot() => Together.GameScene.WhenIn(Boot);
        static void Boot()
        {
            if (NetGame.Headless) return;
            var go = new GameObject("Air");
            DontDestroyOnLoad(go);
            go.AddComponent<Air>();
        }

        MoodController _moods;
        string _mood;                 // the mood the shafts are built for
        float _strength, _target;     // fades out, rebuilds for the new light, fades in
        Color _colour = Color.white;
        Mesh _sheets, _pools, _motes;
        Material _sheetMat, _poolMat, _moteMat;
        bool _tidied;

        void Update()
        {
            using var tookHere = Hitches.Took("air and rays");
            if (_moods == null) { _moods = FindFirstObjectByType<MoodController>(); if (_moods == null) return; }
            if (!_tidied) Tidy();
            if (!_hooked) { _hooked = true; Together.Build.HouseBuilder.Changed += () => { if (this != null && _sheets != null) Build(); }; }
            if (_sheetMat == null && !Materials()) return;
            string now = _moods.Current;
            if (now != _mood)
            {
                // the light has changed: the old shafts fade away, then the new ones come up
                _target = 0f;
                if (_strength <= 0.001f) { _mood = now; Build(); }
            }
            // the day turning: the shafts are laid again each time the light has moved a degree and a half
            else if (_moods.Cycling && Vector3.Angle(_moods.LightDir, _builtFor) > 1.5f) Build();
            // (and there are none while neither the sun nor the moon is up)
            float want = _moods.Cycling ? _target * Mathf.Clamp01(_moods.LightPower * 1.5f) : _target;
            _strength = Mathf.MoveTowards(_strength, want, Time.deltaTime * 0.6f);
            var cam = Camera.main;
            if (cam != null) Dust(cam.transform.position);
            float haze = cam != null ? Together.Games.SmokeMachine.HazeAt(cam.transform.position) : 0f;
            Shader.SetGlobalColor("_TgRay", new Color(_colour.r, _colour.g, _colour.b, _strength));
            Shader.SetGlobalFloat("_TgRayBoost", 1f + 2.2f * haze);
            if (_strength <= 0.001f || _sheets == null) return;
            var big = new Bounds(Vector3.zero, Vector3.one * 400f);
            if (_sheets.vertexCount > 0) Graphics.RenderMesh(new RenderParams(_sheetMat) { worldBounds = big }, _sheets, 0, Matrix4x4.identity);
            if (_pools.vertexCount > 0) Graphics.RenderMesh(new RenderParams(_poolMat) { worldBounds = big }, _pools, 0, Matrix4x4.identity);
            if (_motes.vertexCount > 0) Graphics.RenderMesh(new RenderParams(_moteMat) { worldBounds = big }, _motes, 0, Matrix4x4.identity);
        }

        bool Materials()
        {
            var sh = Resources.Load<Shader>("Shaders/SunRay") ?? Shader.Find("Together/SunRay");
            if (sh == null) return false;
            _sheetMat = new Material(sh) { name = "Sun shafts" }; _sheetMat.SetFloat("_Kind", 0);
            _poolMat = new Material(sh) { name = "Sun pools" }; _poolMat.SetFloat("_Kind", 1);
            _moteMat = new Material(sh) { name = "Sun motes" }; _moteMat.SetFloat("_Kind", 2);
            return true;
        }

        // Every room of the house has its dust, and all of it was reckoned and sent to the graphics card on every frame, from the street and the
        // hills too. A mote is a dot of the picture at nine metres: rooms further off than that rest. Their dust comes back as it always comes, each mote fading in.
        readonly List<(ParticleSystem ps, Bounds room, bool on)> _dust = new List<(ParticleSystem, Bounds, bool)>(); float _dustAt;
        void Dust(Vector3 eye)
        {
            if (Time.unscaledTime < _dustAt) return; _dustAt = Time.unscaledTime + 0.2f;
            for (int i = _dust.Count - 1; i >= 0; i--)
            {
                var (ps, room, on) = _dust[i]; if (ps == null) { _dust.RemoveAt(i); continue; } float d = room.SqrDistance(eye); bool want = d < (on ? 12f * 12f : 9f * 9f); if (want == on) continue; _dust[i] = (ps, room, want);
                if (!want) { ps.Stop(true, d > 30f * 30f ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting); continue; }
                if (d < 4f * 4f) ps.Simulate(6f, true, true);      // (somebody is there all at once: it has always hung here)
                ps.Play();
            }
        }

        /// <summary>The scene's own air, put right once: half the dust it was built with, and the old sprite shafts
        /// (these replace them) taken away.</summary>
        void Tidy()
        {
            var root = GameObject.Find("Atmosphere");
            if (root == null) { _tidied = Time.timeSinceLevelLoad > 10f; return; }
            _tidied = true;
            var gone = new List<GameObject>();
            foreach (Transform t in root.transform)
            {
                if (t.name.StartsWith("DayOnly_Shaft")) { gone.Add(t.gameObject); continue; }
                if (!t.name.StartsWith("Dust_")) continue;
                var ps = t.GetComponent<ParticleSystem>();
                if (ps == null) continue;
                var shape = ps.shape; _dust.Add((ps, new Bounds(t.position, shape.scale), true));
                { var fine = ps.main; fine.startSize = 0.011f; fine.startColor = new Color(1f, 0.93f, 0.80f, 0.16f); if (ps.TryGetComponent<ParticleSystemRenderer>(out var pr)) pr.maxParticleSize = 0.0045f; }      // (motes, not snow: none ever looms before the eyes)
                float area = (shape.scale.x / 0.95f) * (shape.scale.z / 0.95f);
                float rate = Mathf.Clamp(50f * area / 60f, 10f, 150f);      // (half of what it was; TogetherAtmosphere builds the same)
                var em = ps.emission;
                if (em.rateOverTime.constant <= rate + 0.5f) continue;
                em.rateOverTime = rate;
                var main = ps.main;
                main.maxParticles = Mathf.CeilToInt(rate * 6.5f);
                ps.Clear();
                ps.Simulate(6f, true, true);
                ps.Play();
            }
            foreach (var g in gone) Destroy(g);
            Debug.Log($"[Air] dust thinned to half; {gone.Count} old window shafts replaced");
        }

        // ------------------------------------------------------------------ building the shafts for a mood

        bool _hooked;
        Vector3 _builtFor;

        void Build()
        {
            _builtFor = _moods.LightDir;
            if (_sheets == null)
            {
                _sheets = new Mesh { name = "Sun shafts", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                _pools = new Mesh { name = "Sun pools" };
                _motes = new Mesh { name = "Sun motes", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            }
            _sheets.Clear(); _pools.Clear(); _motes.Clear();
            var mood = _moods.library != null ? _moods.library.Find(_mood) : null;
            float amount;
            switch (_mood)
            {
                case "day": _colour = new Color(1f, 0.90f, 0.70f); amount = 0.7f; break;
                case "dusk": _colour = new Color(1f, 0.56f, 0.30f); amount = 0.5f; break;      // (peach, and thin: a stronger yellow one hung before the walls like an olive fog)
                case "night": _colour = new Color(0.55f, 0.68f, 1f); amount = 0.3f; break;
                default: amount = 0f; break;      // eerie: none
            }
            _target = amount;
            if (amount <= 0f || mood == null) { _target = 0f; return; }
            Vector3 travel = -(_moods.LightDir.sqrMagnitude > 0.01f ? _moods.LightDir : mood.sunDir).normalized;      // the way the light goes
            if (travel.y > -0.08f) travel = new Vector3(travel.x, -0.08f, travel.z).normalized;

            var sv = new List<Vector3>(); var sn = new List<Vector3>(); var suv = new List<Vector2>(); var suv1 = new List<Vector2>(); var si = new List<int>();
            var pv = new List<Vector3>(); var puv = new List<Vector2>(); var puv1 = new List<Vector2>(); var pi = new List<int>();
            var mv = new List<Vector3>(); var muv = new List<Vector2>(); var muv1 = new List<Vector2>(); var mi = new List<int>();
            var rng = new System.Random(11);
            float Rnd() => (float)rng.NextDouble();
            int lit = 0;

            foreach (var w in HousePlan.Windows)
            {
                if (w.room == null) continue;
                float facing = Vector3.Dot(travel, w.inward);
                if (facing < 0.12f) continue;      // the light doesn't come in on this side
                lit++;
                var box = w.room.box;
                float floor = w.room.Floor + 0.012f;
                // how far along the light a point of the glass gets before the floor or the room's far side
                float Reach(Vector3 p, out bool onFloor)
                {
                    float tFloor = (p.y - floor) / -travel.y;
                    float t = tFloor;
                    if (travel.x > 1e-4f) t = Mathf.Min(t, (box.max.x - p.x) / travel.x); else if (travel.x < -1e-4f) t = Mathf.Min(t, (box.min.x - p.x) / travel.x);
                    if (travel.z > 1e-4f) t = Mathf.Min(t, (box.max.z - p.z) / travel.z); else if (travel.z < -1e-4f) t = Mathf.Min(t, (box.min.z - p.z) / travel.z);
                    t = Mathf.Clamp(t, 0.2f, 12f);
                    onFloor = t >= tFloor - 0.01f;
                    return t;
                }
                var c = w.centre + w.inward * 0.06f;
                Vector3 P(float u, float v) => c + w.right * ((u - 0.5f) * w.w * 0.94f) + w.up * ((v - 0.5f) * w.h * 0.94f);

                void Sheet(Vector3 a, Vector3 b, float seed)
                {
                    float ta = Reach(a, out _), tb = Reach(b, out _);
                    var a2 = a + travel * ta; var b2 = b + travel * tb;
                    var n = Vector3.Cross(b - a, travel).normalized;
                    int k = sv.Count;
                    sv.Add(a); sv.Add(b); sv.Add(b2); sv.Add(a2);
                    sn.Add(n); sn.Add(n); sn.Add(n); sn.Add(n);
                    suv.Add(new Vector2(0, 0)); suv.Add(new Vector2(1, 0)); suv.Add(new Vector2(1, 1)); suv.Add(new Vector2(0, 1));
                    var info = new Vector2((ta + tb) * 0.5f, seed);
                    suv1.Add(info); suv1.Add(info); suv1.Add(info); suv1.Add(info);
                    si.Add(k); si.Add(k + 1); si.Add(k + 2); si.Add(k); si.Add(k + 2); si.Add(k + 3);
                }
                // crossed sheets: some standing up across the window's width, some lying across its height
                int across = Mathf.Clamp(Mathf.RoundToInt(w.w / 0.28f), 4, 9), upDown = Mathf.Clamp(Mathf.RoundToInt(w.h / 0.3f), 3, 7);
                for (int i = 0; i < across; i++) { float u = (i + 0.5f) / across; Sheet(P(u, 0f), P(u, 1f), Rnd()); }
                for (int j = 0; j < upDown; j++) { float v = (j + 0.5f) / upDown; Sheet(P(0f, v), P(1f, v), Rnd()); }

                // where it lands on the floor (if it reaches the floor inside the room)
                var corners = new[] { P(0, 0), P(1, 0), P(1, 1), P(0, 1) };
                bool all = true;
                var landed = new Vector3[4];
                for (int q = 0; q < 4; q++) { float t = Reach(corners[q], out bool onFloor); all &= onFloor; landed[q] = corners[q] + travel * t; }
                if (all)
                {
                    int k = pv.Count;
                    pv.AddRange(landed);
                    puv.Add(new Vector2(0, 0)); puv.Add(new Vector2(1, 0)); puv.Add(new Vector2(1, 1)); puv.Add(new Vector2(0, 1));
                    var info = new Vector2(w.panes, 0);
                    puv1.Add(info); puv1.Add(info); puv1.Add(info); puv1.Add(info);
                    pi.Add(k); pi.Add(k + 1); pi.Add(k + 2); pi.Add(k); pi.Add(k + 2); pi.Add(k + 3);
                }

                // dust glinting inside the shaft
                int motes = Mathf.Clamp(Mathf.RoundToInt(w.w * w.h * 14f), 10, 40);
                for (int m = 0; m < motes; m++)
                {
                    var from = P(Rnd(), Rnd());
                    float t = Reach(from, out _) * Mathf.Lerp(0.08f, 0.85f, Rnd());
                    var p = from + travel * t;
                    float size = Mathf.Lerp(0.006f, 0.014f, Rnd()), seed = Rnd() * 3f;
                    int k = mv.Count;
                    for (int q = 0; q < 4; q++) { mv.Add(p); muv1.Add(new Vector2(size, seed)); }
                    muv.Add(new Vector2(-1, -1)); muv.Add(new Vector2(1, -1)); muv.Add(new Vector2(1, 1)); muv.Add(new Vector2(-1, 1));
                    mi.Add(k); mi.Add(k + 1); mi.Add(k + 2); mi.Add(k); mi.Add(k + 2); mi.Add(k + 3);
                }
            }

            _sheets.SetVertices(sv); _sheets.SetNormals(sn); _sheets.SetUVs(0, suv); _sheets.SetUVs(1, suv1); _sheets.SetTriangles(si, 0, false);
            _pools.SetVertices(pv); _pools.SetUVs(0, puv); _pools.SetUVs(1, puv1); _pools.SetTriangles(pi, 0, false);
            _motes.SetVertices(mv); _motes.SetUVs(0, muv); _motes.SetUVs(1, muv1); _motes.SetTriangles(mi, 0, false);
            Debug.Log($"[Air] {_mood}: light comes in at {lit} of {HousePlan.Windows.Count} windows ({si.Count / 6} sheets, {pi.Count / 6} pools on the floor, {mi.Count / 6} motes); it travels {travel}");
        }
    }
}
