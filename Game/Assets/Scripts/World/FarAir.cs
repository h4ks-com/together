using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// The air out of doors (Resources/Shaders/Air.hlsl): how thick, how high, and what color at this moment. All its numbers are here.
    /// Town.Air sets it every frame from the sky as it is; the weather thickens it and grays it, and on the map and under the ground there is none.
    /// </summary>
    public static class FarAir
    {
        // ---- everything there is to turn
        /// <summary>How thick it is over the sea, per meter, times the look's own (0.6), and how much thicker the low layer makes it there.</summary>
        const float Thick = 0.00036f, LowDay = 0.9f, LowDusk = 2.3f, LowDawn = 2.3f, LowNight = 0.8f;
        /// <summary>How high the two layers reach before they are a third as thick (meters).</summary>
        const float High = 400f, Low = 70f, LowEve = 42f;      // (LowEve: by dusk it lies closer to the ground)
        /// <summary>How far the near air's blue is from the horizon's color toward the zenith's, and how far off the horizon's color takes over (meters).</summary>
        const float Blue = 0.42f, Turns = 5200f;
        /// <summary>Of the sun's color in it, and how much thicker it is toward a low sun.</summary>
        const float Gold = 0.85f, Toward = 1.6f;

        static readonly int NearId = Shader.PropertyToID("_TgAirNear"), FarId = Shader.PropertyToID("_TgAirFar"), SunId = Shader.PropertyToID("_TgAirSun"), DirId = Shader.PropertyToID("_TgAirDir"), LayId = Shader.PropertyToID("_TgAirLay"), DeepId = Shader.PropertyToID("_TgAirDeep"), ClearId = Shader.PropertyToID("_TgAirClear");
        static readonly int Horizon = Shader.PropertyToID("_Horizon"), Zenith = Shader.PropertyToID("_Zenith"), SunColor = Shader.PropertyToID("_SunColor"), SunDir = Shader.PropertyToID("_SunDir");

        /// <summary>From the sky's own material (it has the moment's colors), the weather's veil, and whether there is any at all.</summary>
        public static void Set(Material sky, Color veil, float veiled, float weather, bool none)
        {
            var L = Looks.Now; Color h = sky.GetColor(Horizon), z = sky.GetColor(Zenith); Vector4 d = sky.GetVector(SunDir); var sun = new Vector3(d.x, d.y, d.z).normalized;
            var near = Color.Lerp(h, z, Blue); float hm = h.maxColorComponent, nm = Mathf.Max(1e-3f, near.maxColorComponent); near *= Mathf.Lerp(1f, hm / nm, 0.5f);      // (light, only bluer)
            // (by dusk what is near goes into lilac, not into the orange low in the sky: that is kept for the way to the sun)
            float eve = LookRig.Instance != null && LookRig.Instance.Moods != null ? LookRig.Instance.Moods.Share("dusk") * L.sky : 0f; near = Color.Lerp(near, new Color(0.66f, 0.60f, 0.80f) * Mathf.Max(0.3f, hm), 0.7f * eve);
            if (veiled > 0.001f) { var v = veil * Mathf.Max(0.05f, hm); near = Color.Lerp(near, v, veiled); h = Color.Lerp(h, v, veiled); }
            Color far = h.linear; far = Color.Lerp(far, Color.white * Mathf.Max(0.02f, Mathf.Min(1f, hm * hm)), 0.12f * L.skyAnime);      // (as the sky has it: SkyCommon.hlsl)
            // the sun's gold is in it while the sun is low, and not through rain or mist
            float low = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.12f, 0.45f, sun.y)), clear = 1f - veiled; Color s = sky.GetColor(SunColor); float gold = Gold * Mathf.Lerp(0.25f, 1f, low) * clear;
            Shader.SetGlobalVector(NearId, Lin(near.linear, Mathf.GammaToLinearSpace(Mathf.Clamp(hm, 0.05f, 1f)))); Shader.SetGlobalVector(FarId, Lin(far, Mathf.Clamp01(0.9f + L.shade.w)));
            Shader.SetGlobalVector(SunId, new Vector4(s.r * gold, s.g * gold, s.b * gold, Toward * low * clear)); Shader.SetGlobalVector(DirId, new Vector4(sun.x, sun.y, sun.z, none ? 0 : Thick * L.haze * Mathf.InverseLerp(0.4f, 1f, Down.Fill)));
            Shader.SetGlobalVector(LayId, new Vector4(BigLand.Sea, 1f / High, 1f / Mathf.Lerp(Low, LowEve, eve), LowNow())); Shader.SetGlobalFloat(DeepId, 1f / Turns); Shader.SetGlobalFloat(ClearId, 1f - veiled); FarWeather.Tick(weather - 1f); Dome(sky.GetFloat("_WindowLit") * clear * L.sky);
        }

        // ---- the big town's light in the night air over it (SkyCommon.hlsl): a wide warm dome low in the sky, seen from all over the land
        const float DomeWide = 620f, DomeStrong = 0.28f; static readonly int DomeId = Shader.PropertyToID("_TgTownDome"); static Vector2 _town; static bool _townKnown;
        static void Dome(float lit)
        {
            var town = Town.Town.One; if (!_townKnown && Town.Town.Ready && town != null && town.Plan != null)
            {
                _townKnown = true; Vector2 sum = default; int n = 0; foreach (var b in town.Plan.buildings) if (!Town.TownPlan.Abroad(b.Centre)) { sum += b.Centre; n++; }
                if (n > 0) _town = sum / n; else _townKnown = false;
            }
            Shader.SetGlobalVector(DomeId, new Vector4(_town.x, DomeWide, _town.y, _townKnown ? DomeStrong * Mathf.Clamp01(lit) : 0f));
        }
        static Vector4 Lin(Color c, float w) => new Vector4(c.r, c.g, c.b, w);

        /// <summary>The low layer: mist lies in the valleys as the sun comes up, less of it in the evening, little by day.</summary>
        static float LowNow()
        {
            var moods = LookRig.Instance != null ? LookRig.Instance.Moods : null; if (moods == null) return LowDay;
            float dusk = moods.Share("dusk"), night = moods.Share("night"), dawn = moods.Cycling ? DayCycle.Dawn(DayCycle.Minute) : 0f;
            return Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(LowDay, LowDusk, dusk), LowNight, night), LowDawn, dawn);
        }
    }
}
