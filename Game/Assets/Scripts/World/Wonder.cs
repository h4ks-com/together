using System.Collections.Generic;
using System.Threading.Tasks;
using Together.Net;
using Together.Town;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Together.World
{
    /// <summary>
    /// The hours of what makes the land a little more than a land. Before the sun is up mist lies in the valleys and over the water, blue;
    /// the first sun comes over the hills and turns it gold, and by breakfast it is burned off. Through the day soft shafts of light stand
    /// between trees and houses, long and warm again at the end of the afternoon. As it grows dark each lamp has its own round glow in the
    /// damp air, then the old woods begin to shine, moss first, and the sea lights up where it is stirred. On some clear nights there is a
    /// low northern light, and when a shower has gone by, a rainbow over against the sun.
    /// This says how much of each there is at a moment, and keeps the map of how the land lies that all of them go by; Wonder.Pass.cs draws
    /// what is in the air, SkyWonder.hlsl what is in the sky, WonderGlow.hlsl what glows on the ground and in the water.
    /// Nothing in it may flash: every number here moves by itself over seconds, none quicker than two, however the hour, the weather or the place jump.
    /// </summary>
    [DefaultExecutionOrder(60)]
    public sealed partial class Wonder : MonoBehaviour
    {
        // ---- everything there is to turn
        /// <summary>How thick the mist is at its thickest; the shafts at a low sun, at a high one, by the moon; the lamps' glow; the sun's gold in the mist.</summary>
        const float MistMost = 1f, ShaftLow = 0.85f, ShaftHigh = 0.30f, ShaftMoon = 0.30f, Glow = 0.030f, Gold = 0.95f;
        /// <summary>The share of nights with a northern light.</summary>
        const float Nights = 0.4f;
        /// <summary>How long they take from nothing to all (seconds).</summary>
        const float MistOver = 14f, ShaftOver = 3f, WoodOver = 9f, SkyOver = 12f, LampOver = 2.4f;

        /// <summary>For tests and pictures: held at this much of everything the hour could have (below 0: their own); each by itself: mist, northern light, rainbow.</summary>
        public static float Hold = -1f, HoldMist = -1f, HoldNorth = -1f, HoldBow = -1f;
        /// <summary>How much of each there is now, for whoever goes by them.</summary>
        public static float Mist { get; private set; } public static float Shafts { get; private set; } public static float Woods { get; private set; } public static float SeaLight { get; private set; }
        public static float North { get; private set; } public static float Bow { get; private set; } public static float Damp { get; private set; }
        /// <summary>How much of an old wood it is where the player's eyes are (0 to 1).</summary>
        public static float OldHere { get; private set; }

        public static Wonder One { get; private set; }
        MoodController _moods; float _slow; float _bowTo, _northTo, _frost; double _nightOf = double.NaN; float _northWay = 0.3f, _shape; Vector2 _cold; bool _coldKnown;

        static readonly int SkyId = Shader.PropertyToID("_TgWonderSky"), WayId = Shader.PropertyToID("_TgWonderWay"), NightId = Shader.PropertyToID("_TgWonderNight"), SunDirId = Shader.PropertyToID("_TgSkySunDir");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void AheadOfBoot() => Together.GameScene.WhenIn(Boot);
        static void Boot() { if (NetGame.Headless || Town.Town.Blind || One != null) return; var g = new GameObject("Wonder"); DontDestroyOnLoad(g); One = g.AddComponent<Wonder>(); }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Begin;
        void OnDisable() { RenderPipelineManager.beginCameraRendering -= Begin; Shader.SetGlobalVector(SkyId, default); Shader.SetGlobalVector(NightId, default); }
        void OnDestroy() { if (_mat != null) Destroy(_mat); if (_land.tex != null) Destroy(_land.tex); if (_near.tex != null) Destroy(_near.tex); if (_puffs != null) Destroy(_puffs); Shader.SetGlobalVector(LieAt, default); Shader.SetGlobalVector(NearAt, default); }

        static float S(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));
        static float Own(double day, int what) { uint h = unchecked((uint)(long)day * 374761393u + (uint)what * 668265263u); unchecked { h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16; } return (h & 0xffffff) / 16777216f; }
        static float Go(float now, float to, float over, float dt) => Mathf.MoveTowards(now, to, dt / over);

        void LateUpdate() { using (Hitches.Took("air and rays")) After(); }
        void After()
        {
            var cam = Camera.main; if (cam == null) return; if (_moods == null) { _moods = LookRig.Instance != null ? LookRig.Instance.Moods : null; if (_moods == null) return; }
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f); var eye = Fly.Drone.Eye; double now = Fly.Craft.Now; bool open = !(Down.Shut || WaterEyes.Under || WaterEyes.InDry || Town.Town.Map);
            Lies(eye); if (Time.unscaledTime >= _slow) { _slow = Time.unscaledTime + 0.5f; Slowly(eye, now); }

            float dusk = _moods.Share("dusk"), night = _moods.Share("night"), eerie = _moods.Share("eerie"), minute = DayCycle.Minute; bool turns = _moods.Cycling; var h = Weather.Here;
            Vector4 sd = Shader.GetGlobalVector(SunDirId); var sun = new Vector3(sd.x, sd.y, sd.z).normalized; float up = _moods.SunInSky, blow = Mathf.Clamp01(h.rain * 0.6f + h.snow * 0.8f + h.sand);

            // ---- mist: by the hour and the day, less of it when it blows, more where the weather has some of its own; from high up there is none to be in
            float mist = turns ? DayCycle.Mist(minute) * (0.55f + 0.45f * Own(System.Math.Floor((now - 1200.0) / 3600.0), 5)) : dusk * 0.30f + night * 0.28f + eerie * 0.8f;
            mist = Mathf.Max(mist * (1 - 0.6f * blow), 0.45f * h.mist * (1 - 0.5f * h.rain)) * (1 - S(300f, 650f, eye.y - _ground)); if (Hold >= 0) mist = Hold; if (HoldMist >= 0) mist = HoldMist;
            Mist = Go(Mist, Mathf.Clamp01(mist), MistOver, dt); if (Hold >= 0 || HoldMist >= 0) Mist = mist;

            // ---- shafts: most by a low sun, a little at noon, and by the moon faint and silver
            float low = 1 - S(0.22f, 0.80f, sun.y), day = _moods.MoonLit ? ShaftMoon * night : Mathf.Lerp(ShaftHigh, ShaftLow, low) * up; day *= (1 - 0.75f * SunRays.Quiet) * (1 - 0.7f * h.rain) * (1 + 0.5f * Mist);
            Shafts = Go(Shafts, day, ShaftOver, dt);

            // ---- what glows of itself: from an hour after sunset (two minutes of ours) till the first light
            float dark = turns ? S(44f, 48f, minute) * (1 - S(53f, 56f, minute)) : Mathf.Clamp01(night + eerie * 0.8f + dusk * 0.25f);
            Woods = Go(Woods, dark, WoodOver, dt); SeaLight = Go(SeaLight, dark * (1 - 0.5f * h.rain), WoodOver, dt); Damp = Go(Damp, Mathf.Clamp01(0.4f + 0.6f * Mist + 0.5f * h.rain + 0.5f * h.snow + 0.3f * h.mist), WoodOver, dt);
            Wakes(dt);

            // ---- the sky's
            North = Go(North, open ? _northTo * dark : 0, SkyOver, dt); Bow = Go(Bow, open ? _bowTo * up * S(0.02f, 0.10f, sun.y) * (1 - S(0.55f, 0.68f, sun.y)) : 0, SkyOver, dt); if (HoldNorth >= 0) North = HoldNorth; if (HoldBow >= 0) Bow = HoldBow;
            Shader.SetGlobalVector(SkyId, new Vector4(Mathf.SmoothStep(0, 1, North), Mathf.SmoothStep(0, 1, Bow), _shape, 0)); Shader.SetGlobalVector(WayId, new Vector4(sun.x, sun.y, sun.z, _northWay));
            float lamps = Mathf.Clamp01(HomeLights.Now * 1.2f) * (1 - _moods.Share("day")); _warm = Go(_warm, lamps * (0.45f + 0.35f * Damp + 0.5f * h.snow + 0.4f * _white), WoodOver, dt);
            Shader.SetGlobalVector(NightId, new Vector4(Mathf.SmoothStep(0, 1, Woods), Mathf.SmoothStep(0, 1, SeaLight), _warm, Damp));
            Halos(dt, eye, Mathf.Clamp01(night + dusk * 0.9f + eerie)); _open = open;
        }
        float _warm, _white, _ground; bool _open;

        /// <summary>What needs no hurry: whether there is a northern light tonight and where, whether a shower has just gone by, and how white and how wooded it is here.</summary>
        void Slowly(Vector3 eye, double now)
        {
            _ground = Ground.Field != null ? Ground.Field.At(eye.x, eye.z) : eye.y; OldHere = 0; if (!BigLand.There) { _northTo = _bowTo = 0; return; }
            var w = _w; BigLand.Shares(eye.x, eye.z, w); var c = BigLand.CoverAt(eye.x, eye.z); _white = c.x; _frost = w[(int)BigLand.Kind.frost]; OldHere = OldOf(w, c.y); var h = Weather.Here;
            // (its own shape, strength and way each night, settled while it is not to be seen)
            double nightOf = System.Math.Floor((now - 1200.0) / 3600.0);
            if (nightOf != _nightOf && North < 0.001f)
            {
                _nightOf = nightOf; _shape = Own(nightOf, 21) * 9f; if (!_coldKnown) Coldest(); var to = _cold - new Vector2(eye.x, eye.z); _northWay = to.magnitude > 1800f ? Mathf.Atan2(to.x, to.y) : 0.3f;
            }
            float tonight = Own(_nightOf, 22), many = Nights + 0.35f * _frost; _northTo = (tonight < many ? 0.6f + 0.4f * Own(_nightOf, 23) : 0) * Mathf.Clamp01(1 - 1.6f * (h.rain + h.snow + h.sand + h.ash) - 0.7f * h.mist);
            // a rainbow stands in rain that has the sun on it: some way off over against the sun, or just gone by here, with none here now
            Vector4 sd = Shader.GetGlobalVector(SunDirId); var away = -new Vector3(sd.x, 0, sd.z).normalized; float dark = Weather.NightNow, there = 0;
            for (int k = 1; k <= 2; k++) there = Mathf.Max(there, Weather.At(eye + away * (900f * k), dark, now).rain); float gone = Weather.At(eye, dark, now - 110.0).rain; _bowTo = Mathf.Clamp01(Mathf.Max(there * 1.3f, gone * 1.6f)) * (1 - S(0.08f, 0.4f, h.rain)) * (1 - 0.6f * h.mist);
        }
        static readonly float[] _w = new float[BigLand.Kinds];
        static float OldOf(float[] w, float trees) => S(0.35f, 0.85f, w[(int)BigLand.Kind.wood] + 0.5f * w[(int)BigLand.Kind.marsh]) * S(0.15f, 0.55f, trees + 0.2f * w[(int)BigLand.Kind.wood]);
        void Coldest() { _coldKnown = true; float x = 0, z = 0, n = 0; const float step = BigLand.Size / 48f; for (int j = 1; j < 48; j++) for (int i = 1; i < 48; i++) { float a = BigLand.X0 + i * step, b = BigLand.Z0 + j * step; if (BigLand.KindOf(a, b) == BigLand.Kind.frost) { x += a; z += b; n++; } } _cold = n > 0 ? new Vector2(x / n, z / n) : new Vector2(0, 1e5f); }

        // ------------------------------------------------------------------ where the sea is stirred

        const int WakeN = 24; static readonly int WakesId = Shader.PropertyToID("_TgWakes"), RipId = Shader.PropertyToID("_TgRip"); readonly Vector4[] _wakes = new Vector4[WakeN]; readonly float[] _want = new float[WakeN]; readonly List<Vector4> _rips = new List<Vector4>(); float _ripNext, _ripLast; bool _lit;
        /// <summary>Something moved in the sea here: it lights up there over a couple of seconds, and goes dark over many. (Rings on the water do this by themselves.)</summary>
        public static void Stir(float x, float z, float wide, float much) { if (One != null && SeaLight > 0.02f) One.StirAt(x, z, wide, much); }
        void StirAt(float x, float z, float wide, float much)
        {
            if (Ground.Field == null || Ground.Field.At(x, z) > BigLand.Sea - 0.15f) return; int free = -1;      // (the sea's own: no pool or brook has it)
            for (int i = 0; i < WakeN; i++)
            {
                var k = _wakes[i]; if (k.w <= 0.001f && _want[i] <= 0.001f) { if (free < 0) free = i; continue; }
                float dx = k.x - x, dz = k.y - z, r = k.z * 0.4f; if (dx * dx + dz * dz < r * r) { _want[i] = Mathf.Min(1f, Mathf.Max(_want[i], much)); return; }
            }
            if (free >= 0) { _wakes[free] = new Vector4(x, z, wide, 0); _want[free] = Mathf.Min(1f, much); }      // (a place still shining is never taken from where it is)
        }
        void Wakes(float dt)
        {
            if (SeaLight > 0.02f && Time.unscaledTime >= _ripNext)
            {
                _ripNext = Time.unscaledTime + 0.12f; Shader.GetGlobalVectorArray(RipId, _rips); float last = _ripLast;
                foreach (var r in _rips) if (r.w > 0 && r.z > _ripLast) { StirAt(r.x, r.y, 1.7f + 2.2f * Mathf.Clamp01(r.w), 0.35f + 0.65f * Mathf.Clamp01(r.w)); last = Mathf.Max(last, r.z); } _ripLast = last;
            }
            bool any = false; for (int i = 0; i < WakeN; i++) { if (_wakes[i].w <= 0 && _want[i] <= 0) continue; _want[i] = Mathf.Max(0, _want[i] - dt / 7f); float to = Mathf.SmoothStep(0, 1, _want[i]); _wakes[i].w = Mathf.MoveTowards(_wakes[i].w, to, dt / (to > _wakes[i].w ? 2.2f : 5f)); any = true; }
            if (any || _lit) Shader.SetGlobalVectorArray(WakesId, _wakes); _lit = any;
        }

        // ------------------------------------------------------------------ how the land lies

        /// <summary>One square map round the player, worked out on another thread and swapped whole: the same spot always has the same numbers, so nobody sees it change.</summary>
        sealed class Lie { public int n; public float step, moves; public int slots; public ushort[] px; public Texture2D tex; public Task task; public Vector2 mid = new Vector2(1e9f, 0), at, nextMid, nextAt; public float over, nextOver; public bool has; }
        readonly Lie _land = new Lie { n = 256, step = 8, moves = 150, slots = 4 }, _near = new Lie { n = 64, step = 2, moves = 14, slots = 1 };
        static readonly int LieTex = Shader.PropertyToID("_TgLie"), LieAt = Shader.PropertyToID("_TgLieAt"), NearTex = Shader.PropertyToID("_TgNear"), NearAt = Shader.PropertyToID("_TgNearAt"), LieHow = Shader.PropertyToID("_TgLieHow"); uint _stamp;

        void Lies(Vector3 eye)
        {
            var f = Ground.Field; if (f == null) return; if (_stamp != BigLand.Stamp) { _stamp = BigLand.Stamp; _land.mid = _near.mid = new Vector2(1e9f, 0); }
            Turn(_land, f, eye); Turn(_near, f, eye);
        }
        void Turn(Lie m, GroundField f, Vector3 eye)
        {
            var here = new Vector2(eye.x, eye.z);
            if (m.task != null)
            {
                if (!m.task.IsCompleted) return; bool good = !m.task.IsFaulted; if (!good) Debug.LogWarning("[Wonder] how the land lies: " + m.task.Exception?.GetBaseException().Message); m.task = null; m.mid = m.nextMid; if (!good) return;
                if (m.tex == null) m.tex = new Texture2D(m.n, m.n, m.slots == 4 ? TextureFormat.RGBAHalf : TextureFormat.RHalf, false, true) { name = "how the land lies", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
                m.tex.SetPixelData(m.px, 0); m.tex.Apply(false); m.at = m.nextAt; m.over = m.nextOver; m.has = true;
                var at = new Vector4(m.at.x - m.step * 0.5f, m.at.y - m.step * 0.5f, 1f / (m.n * m.step), 1); if (m == _land) { Shader.SetGlobalTexture(LieTex, m.tex); Shader.SetGlobalVector(LieAt, at); } else { Shader.SetGlobalTexture(NearTex, m.tex); Shader.SetGlobalVector(NearAt, at); }
                Shader.SetGlobalVector(LieHow, new Vector4(_land.over, _near.over, 0, 0)); return;
            }
            if ((here - m.mid).sqrMagnitude < m.moves * m.moves) return;
            m.nextMid = here; m.nextAt = new Vector2(f.X0 + m.step * Mathf.Floor((here.x - m.n * m.step * 0.5f - f.X0) / m.step), f.Z0 + m.step * Mathf.Floor((here.y - m.n * m.step * 0.5f - f.Z0) / m.step));
            m.nextOver = Mathf.Round(f.At(eye.x, eye.z)); if (m.px == null) m.px = new ushort[m.n * m.n * m.slots]; var plan = m == _land && Town.Town.One != null ? Town.Town.One.Plan : null; m.task = Task.Run(() => { if (m.slots == 1) Close(m, f); else Wide(m, f, plan); });
        }
        /// <summary>The ground, or the water that stands over it.</summary>
        static float Top(GroundField f, int i, int j, float x, float z, out bool wet)
        {
            float g = f.Get(i, j), w = float.MinValue; if (BigLand.There) { w = BigLand.Sea; if (BigLand.Lined(x, z) && BigLand.RiverAt(x, z, out float s, out _, out _)) w = Mathf.Max(w, s); var l = BigLand.LakeAt(x, z); if (l != null) w = Mathf.Max(w, l.y); }
            wet = w > g; return wet ? w : g;
        }
        static void Close(Lie m, GroundField f)
        {
            int per = Mathf.RoundToInt(m.step / GroundField.S), i0 = Mathf.RoundToInt((m.nextAt.x - f.X0) / GroundField.S), j0 = Mathf.RoundToInt((m.nextAt.y - f.Z0) / GroundField.S);
            for (int b = 0; b < m.n; b++) for (int a = 0; a < m.n; a++) m.px[b * m.n + a] = Mathf.FloatToHalf(Top(f, i0 + a * per, j0 + b * per, m.nextAt.x + a * m.step, m.nextAt.y + b * m.step, out _) - m.nextOver);
        }
        //                                      city  farm  moor  frost canyon dunes savanna jungle wood marsh fire isle
        static readonly float[] Gathers = { 0.45f, 0.85f, 0.80f, 0.55f, 0.15f, 0.04f, 0.40f, 0.85f, 0.80f, 1f, 0f, 0.55f };
        static void Wide(Lie m, GroundField f, TownPlan plan)
        {
            int n = m.n, per = Mathf.RoundToInt(m.step / GroundField.S), i0 = Mathf.RoundToInt((m.nextAt.x - f.X0) / GroundField.S), j0 = Mathf.RoundToInt((m.nextAt.y - f.Z0) / GroundField.S); var top = new float[n * n]; var wet = new float[n * n]; var warm = new float[n * n]; var w = new float[BigLand.Kinds];
            for (int b = 0; b < n; b++) for (int a = 0; a < n; a++) { top[b * n + a] = Top(f, i0 + a * per, j0 + b * per, m.nextAt.x + a * m.step, m.nextAt.y + b * m.step, out bool v); wet[b * n + a] = v ? 1 : 0; }
            if (plan != null) for (int k = 0; k < plan.buildings.Count; k++) { var q = plan.buildings[k]; if (q.cold) continue; int a = Mathf.RoundToInt((-q.x - m.nextAt.x) / m.step), b = Mathf.RoundToInt((-q.y - m.nextAt.y) / m.step); if (a >= 0 && b >= 0 && a < n && b < n) warm[b * n + a] = Mathf.Min(1.5f, warm[b * n + a] + 1); }
            var mean = (float[])top.Clone(); var spare = new float[n * n]; Even(mean, spare, n, 9); Even(mean, spare, n, 7); Even(wet, spare, n, 3); Even(wet, spare, n, 2); Even(warm, spare, n, 1); Even(warm, spare, n, 1);
            for (int b = 0; b < n; b++) for (int a = 0; a < n; a++)
            {
                int k = b * n + a; float x = m.nextAt.x + a * m.step, z = m.nextAt.y + b * m.step, t = top[k], valley = S(0.5f, 11f, mean[k] - t), much = 0.5f, old = 0;
                if (BigLand.There) { BigLand.Shares(x, z, w); much = 0; for (int q = 0; q < w.Length; q++) much += w[q] * Gathers[q]; var c = BigLand.CoverAt(x, z); old = OldOf(w, c.y); }
                float near = Mathf.Clamp01(wet[k] * 1.6f), high = Mathf.Min(mean[k] + 1.4f + 2.6f * near, t + 24f), has = Mathf.Clamp01(much * (0.42f + 0.58f * valley) + near * 0.35f * Mathf.Clamp01(much * 2f)); float glow = Mathf.Min(1, warm[k] * 3f); if (glow < 0.05f) glow = -old;
                m.px[k * 4] = Mathf.FloatToHalf(t - m.nextOver); m.px[k * 4 + 1] = Mathf.FloatToHalf(high - m.nextOver); m.px[k * 4 + 2] = Mathf.FloatToHalf(has); m.px[k * 4 + 3] = Mathf.FloatToHalf(glow);
            }
        }
        /// <summary>Evened out over a square, r cells to each side.</summary>
        static void Even(float[] a, float[] s, int n, int r)
        {
            float d = 1f / (2 * r + 1);
            for (int j = 0; j < n; j++) { float q = 0; for (int k = -r; k <= r; k++) q += a[j * n + Mathf.Clamp(k, 0, n - 1)]; for (int i = 0; i < n; i++) { s[j * n + i] = q * d; q += a[j * n + Mathf.Min(n - 1, i + r + 1)] - a[j * n + Mathf.Max(0, i - r)]; } }
            for (int i = 0; i < n; i++) { float q = 0; for (int k = -r; k <= r; k++) q += s[Mathf.Clamp(k, 0, n - 1) * n + i]; for (int j = 0; j < n; j++) { a[j * n + i] = q * d; q += s[Mathf.Min(n - 1, j + r + 1) * n + i] - s[Mathf.Max(0, j - r) * n + i]; } }
        }
    }
}
