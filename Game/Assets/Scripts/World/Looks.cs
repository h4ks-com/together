using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Together.World
{
    /// <summary>
    /// The look of the game: anime. Very rich colour, light in hard steps (cel shading), ink lines round shapes, crisp
    /// clouds, sun rays and a lens flare. It is the only look (her choice, 2026-12-21: "we landed on the anime styled
    /// one"; the Painted and Realistic looks that could once be switched to are gone). The numbers live here; LookRig
    /// applies them, the shaders read them.
    /// </summary>
    public static class Looks
    {
        public sealed class Look
        {
            public string id, name, words;
            // ---- the grade over the picture
            public TonemappingMode tonemap = TonemappingMode.None;
            public float exposure, contrast, saturation, temperature, tint, bloom = 1.6f, bloomThreshold = 1.2f, bloomScatter = 0.7f, vignette;
            public Color bloomTint = new Color(1f, 0.9137255f, 0.8627451f);
            public Vector4 lift = new Vector4(1, 1, 1, 0), gamma = new Vector4(1, 1, 1, 0), gain = new Vector4(1, 1, 1, 0);
            public Vector4 shadows = new Vector4(1, 1, 1, 0), midtones = new Vector4(1, 1, 1, 0), highlights = new Vector4(1, 1, 1, 0);
            // ---- the sun: how strong in each mood (none: the scene's own sun, as it always was), how white, how soft its shadows
            public Dictionary<string, float> sun;
            public float sunWhite, shadowStrength = 1f;
            // ---- the eyes: more exposure in some moods (night: eyes open up in the dark), and indoors, eased into as you
            // step in and out (as eyes and cameras do; 0: none)
            public Dictionary<string, float> moodExposure;
            public float indoors;
            /// <summary>The picture in a room: softer than out of doors, warmer, its windows glowing. Eased into as one steps in (LookRig).</summary>
            public float roomContrast = 32f, roomSaturation = 75f, roomWarmth, roomBloom = 1.25f, roomThreshold = 1f, roomScatter = 0.75f;
            /// <summary>The light painted on the edges of things, and the shade painted low down and underneath them.</summary>
            public float paintedEdge, paintedLow;
            /// <summary>In a room, how much richer a color is made by how rich it is already (at 0, 0.2, 0.45, 0.75 and 1; half: as asked): a strong one is pushed less,
            /// or the light and shade painted in it would be lost at the end of the scale (null: all alike).</summary>
            public float[] roomRich; public static readonly float[] RichAt = { 0f, 0.2f, 0.45f, 0.75f, 1f };
            public SoftShadowQuality soft = SoftShadowQuality.UsePipelineSettings;
            // ---- the fill light (the baked light in every room and street, and the flat fill on top): how much, what colour
            public float fill = 1f; public Color fillTint = Color.white;
            // ---- the air: how thick (times the usual), and how much of the sky's own blue the distance takes
            public float haze = 1f, airBlue;
            // ---- the shaders:
            // x: added to how far light wraps round a shape (less is a harder line between lit and shaded)
            // y: added to the violet in the shade (-1: none)
            // z: added to the ceiling on how bright light may be (the painted look keeps whites a warm cream)
            // w: added to how much the far air may hide
            public Vector4 shade;
            // x: the painted violet in creases and contact shadows turned grey (0..1); y: glass and wet stone mirror the real sky;
            // z: the real sky lies on the water
            public Vector4 surface;
            /// <summary>The sky of the moment is handed to glass and water (SkyCommon.hlsl), for them to mirror.</summary>
            public bool liveSky;
            // ---- x light in hard steps (cel shading), y the shade painted blue-violet,
            // z the fill light flattened into one shade, w the brushwork flattened into flat colour fields (→ _TgCel)
            public Vector4 cel;
            // ink lines round shapes: x how much further they reach (times), y how much thicker (px), z stronger, w darker (→ _TgInk)
            public Vector4 ink;
            /// <summary>Each edge inked on one side only: one clean line, never a pair (→ _TgInk2.x).</summary>
            public bool inkOneSide;
            /// <summary>The anime sky: crisp clouds overhead, a deeper sky, a big glow round the sun (0..1). (No tall clouds
            /// along the horizon: her choice after two tries read as mountains, then icebergs.)</summary>
            public float skyAnime;
            /// <summary>Sun rays: shafts of light from the sun through gaps (0: none), and how strong at dusk, times.</summary>
            public float rays, raysDusk = 1f;
            /// <summary>A lens flare on the sun: how strong (0: none). Never at night or in the eerie mood.</summary>
            public float flare;
            // ---- the richer light (2026-12-31; all nought: the light before it)
            /// <summary>x: the shade colored by the sky above and the lit ground below; y: a warm line where light turns to shade; z: light along
            /// the edges of things; w: rooms lit by their own windows and sunlit floors (RoomLight) (→ _TgDaz).</summary>
            public Vector4 rich;
            /// <summary>How much of the fill light is left out of doors, and how much in a room that has windows of its own by day, with the richer light.</summary>
            public float fillOut = 1f, fillRoom = 1f;
            /// <summary>How much of the painted sky (→ _TgSkyRich), and how much smooth things mirror what stands round them (→ Reflections).</summary>
            public float sky, gloss;
            /// <summary>The soft shade in corners and under things: how far it reaches (meters), how strong it is.</summary>
            public float cornerReach = 0.07f, corners = 0.3f;
            /// <summary>How much of the sky's light comes in at a room's windows, and how much is thrown up from where the sun lies on its floor.</summary>
            public float windowSky = 1.7f, windowSun = 1.15f;
            // ---- the rooms of houses, in the richer light (LookCommon.hlsl; the numbers here: as it was before)
            /// <summary>How much of the flat fill is left in a room by day, and by night; how much darker a ceiling is than a wall; how deep the shade in
            /// corners and along edges; how dark it is under and behind furniture; the color shade leans to.</summary>
            public float roomFill = 1f, roomFillNight = 1f, roomCeiling, roomCorners, roomFoot; public Vector4 roomShade = new Vector4(1, 1, 1, 0), roomShadeNight = new Vector4(1, 1, 1, 0);
            /// <summary>The flat fill by day in a room without any window (a hall, a cellar).</summary>
            public float roomFillBlind = 1f;
            /// <summary>The sun that falls in at a window, times; the moon, times; how soft their edge grows on the way (1: a little more than the real sun's); the sheen of windows on a floor.</summary>
            public float roomSun = 1f, roomMoon = 1f, roomSoft = 1f, roomSheen;
            /// <summary>Lamps of an evening: how strong and how far, times; how gently they are held close by (0: not); and the light without a lamp that every room has, by day and by night.</summary>
            public float lampPower = 1f, lampReach = 1f, lampHold, roomLampDay = 1f, roomLampNight = 1f;
            /// <summary>Added to the richness of color by dusk (the sky is all color then), and by night.</summary>
            public float duskRich, nightRich;
            /// <summary>By dusk: how far the low sun goes to gold, and how far the shade goes to blue, so that the two stand apart and it is not all one rose.</summary>
            public float duskGold, duskBlue;
            public float SunIn(string mood) => sun != null && mood != null && sun.TryGetValue(mood, out var s) ? s : sun != null && sun.TryGetValue("day", out var d) ? d : 1f;
        }

        /// <summary>The look as it was until the end of 2026: flat shade, no shine, dark or light and little between. Only for a look at what has changed (F5).</summary>
        static Look Before() => new Look
        {
            id = "stylised", name = "Anime", words = "Very rich color, cel shading and ink lines, crisp clouds, sun rays and lens flares",
            tonemap = TonemappingMode.Neutral, exposure = -0.1f, contrast = 32f, saturation = 75f, temperature = 4f, tint = 3f,
            bloom = 1.25f, bloomThreshold = 1f, bloomScatter = 0.75f, bloomTint = new Color(1f, 0.93f, 0.95f), vignette = 0.12f,
            lift = new Vector4(0.98f, 0.96f, 1.04f, 0.01f), gain = new Vector4(1.02f, 1f, 0.98f, 0.02f),
            shadows = new Vector4(0.94f, 0.92f, 1.1f, 0), highlights = new Vector4(1.04f, 1.01f, 0.96f, 0),
            sun = new Dictionary<string, float> { ["day"] = 1.1f, ["dusk"] = 0.95f, ["night"] = 0.32f, ["eerie"] = 0.2f },
            sunWhite = 0.25f, shadowStrength = 0.85f, soft = SoftShadowQuality.Low,
            fill = 0.8f, fillTint = new Color(1.02f, 0.98f, 1.05f),
            roomContrast = 14f, roomSaturation = 58f, roomWarmth = 6f, roomBloom = 0.7f, roomThreshold = 1.1f, roomScatter = 0.8f,
            roomRich = new[] { 0.5f, 0.5f, 0.45f, 0.38f, 0.35f },
            paintedEdge = 0.4f, paintedLow = 0.65f,
            haze = 0.6f, airBlue = 0.3f,
            shade = new Vector4(-0.3f, 0f, 0.35f, -0.1f),
            surface = new Vector4(0, 0, 1f, 0),
            liveSky = true,
            cel = new Vector4(1f, 0.5f, 0.6f, 0.75f),
            // (her look 2026-12-18: the first lines, +0.6 px and inked on both sides of every edge, were far too thick and
            // doubled on rails, stair edges and wall ends: now a single line a pixel wide at 1080 lines)
            ink = new Vector4(3.5f, -0.25f, 0.1f, 1f), inkOneSide = true,
            skyAnime = 1f,
            rays = 0.55f, raysDusk = 1.5f,
            flare = 0.6f,
        };

        /// <summary>The same look in a richer light.</summary>
        static Look Richer()
        {
            var L = Before();
            L.exposure = -0.12f; L.contrast = 22f; L.saturation = 48f; L.temperature = 3f; L.tint = 0.5f; L.duskRich = -20f; L.duskGold = 0.6f; L.duskBlue = 0.6f; L.nightRich = -8f;
            L.shadows = new Vector4(0.98f, 0.97f, 1.05f, 0); L.lift = new Vector4(1f, 0.995f, 1.015f, 0.005f); L.bloom = 1.45f; L.bloomThreshold = 0.95f; L.bloomScatter = 0.78f; L.vignette = 0.18f;
            L.sun = new Dictionary<string, float> { ["day"] = 1.55f, ["dusk"] = 1.4f, ["night"] = 0.42f, ["eerie"] = 0.2f }; L.sunWhite = 0.12f;
            L.indoors = 0.55f; L.windowSky = 5.6f; L.windowSun = 2.1f; L.roomContrast = 13f; L.roomSaturation = 38f; L.roomWarmth = 7f; L.roomBloom = 1f; L.roomThreshold = 1f;
            L.roomFill = 0.66f; L.roomFillNight = 0.95f; L.roomCeiling = 0.16f; L.roomCorners = 0.5f; L.roomFoot = 0.82f; L.roomShade = new Vector4(1.08f, 0.97f, 0.94f, 0); L.roomShadeNight = new Vector4(0.98f, 0.92f, 1.10f, 0); L.roomFillBlind = 0.9f;
            L.roomSun = 1.5f; L.roomMoon = 1.6f; L.roomSoft = 1.5f; L.roomSheen = 0.6f; L.lampPower = 2.7f; L.lampReach = 1.15f; L.lampHold = 0.5f; L.roomLampDay = 0.2f; L.roomLampNight = 0.14f;
            L.paintedEdge = 0.55f; L.paintedLow = 0.85f; L.shade = new Vector4(-0.3f, -0.85f, 0.6f, -0.1f);
            L.cel = new Vector4(1f, 0.22f, 0.35f, 0.3f); L.rays = 0.75f;
            L.rich = Vector4.one; L.fillOut = 0.78f; L.fillRoom = 1f; L.sky = 1f; L.gloss = 0.7f; L.cornerReach = 0.32f; L.corners = 0.85f;
            return L;
        }

        static readonly Look _before = Before(), _rich = Richer();
        /// <summary>The look in use: the richer one, or on its way to or from the one before it (Rich).</summary>
        public static readonly Look Stylised = Richer();
        /// <summary>1: the richer light; 0: the light before it. LookRig goes slowly from one to the other.</summary>
        public static float Rich { get; private set; } = 1f;
        public static void SetRich(float k)
        {
            Rich = k = Mathf.Clamp01(k);
            foreach (var f in typeof(Look).GetFields())
            {
                object a = f.GetValue(_before), b = f.GetValue(_rich);
                if (a is float x) f.SetValue(Stylised, Mathf.Lerp(x, (float)b, k)); else if (a is Vector4 v) f.SetValue(Stylised, Vector4.Lerp(v, (Vector4)b, k)); else if (a is Color c) f.SetValue(Stylised, Color.Lerp(c, (Color)b, k));
                else if (a is Dictionary<string, float> d) { var to = (Dictionary<string, float>)b; var now = (Dictionary<string, float>)f.GetValue(Stylised); foreach (var e in d) now[e.Key] = Mathf.Lerp(e.Value, to[e.Key], k); }
            }
        }

        public static Look Now => Stylised;
        /// <summary>How far the eyes are in a room (LookRig; 0 out of doors), and what that leaves of the light without a lamp that every room has.</summary>
        public static float InRoom; public static float RoomLamp = 1f;
        /// <summary>How much of the evening there is in the moment (the moods set it before they ask for the fill light).</summary>
        public static float Dusk;
        /// <summary>For the picture tests: the richer look with some of its numbers changed ("contrast=20,sun.dusk=1.1,cel.z=0.5"; nothing: as it is).</summary>
        public static void Try(string what)
        {
            var fresh = Richer(); foreach (var f in typeof(Look).GetFields()) if (!f.IsStatic) f.SetValue(_rich, f.GetValue(fresh));
            foreach (var one in (what ?? "").Split(','))
            {
                var kv = one.Split('='); if (kv.Length != 2 || !float.TryParse(kv[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v)) continue;
                var at = kv[0].Trim().Split('.'); var f = typeof(Look).GetField(at[0]); if (f == null) { Debug.LogWarning("[Look] no number called " + kv[0]); continue; }
                object now = f.GetValue(_rich);
                if (now is float) f.SetValue(_rich, v);
                else if (now is Vector4 w && at.Length > 1) { w["xyzw".IndexOf(at[1])] = v; f.SetValue(_rich, w); }
                else if (now is Color c && at.Length > 1) { c["rgba".IndexOf(at[1])] = v; f.SetValue(_rich, c); }
                else if (now is Dictionary<string, float> d && at.Length > 1) d[at[1]] = v;
                else if (now is float[] a && at.Length > 1) a[int.Parse(at[1])] = v;
            }
            foreach (var f in typeof(Look).GetFields()) if (!f.IsStatic && !(f.GetValue(_rich) is float || f.GetValue(_rich) is Vector4 || f.GetValue(_rich) is Color || f.GetValue(_rich) is Dictionary<string, float>)) f.SetValue(Stylised, f.GetValue(_rich));
            SetRich(Rich); Forget();
        }
        /// <summary>Raised when the look's numbers change (tuning).</summary>
        public static event Action Changed;
        public static void Retuned() { Forget(); Changed?.Invoke(); }

        // ------------------------------------------------------------------ what the moods use

        /// <summary>How far the eyes have adjusted to being indoors (LookRig eases it; 0 out of doors).</summary>
        public static float Adapt;

        /// <summary>The exposure the look adds to a mood's own.</summary>
        public static float ExposureFor(string mood)
        {
            var L = Now;
            float e = L.exposure + Adapt;
            if (L.moodExposure != null && mood != null && L.moodExposure.TryGetValue(mood, out var x)) e += x;
            return e;
        }

        /// <summary>The fill light of a mood in the look.</summary>
        public static Color Fill(Color c)
        {
            var L = Now; float k = L.fill * Down.Fill;      // (less of it under the ground)
            if (Dusk > 0.001f && L.duskBlue > 0) { float g = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b; c = Color.Lerp(c, new Color(g * 0.94f, g * 0.98f, g * 1.22f, c.a), Dusk * L.duskBlue); }      // (the evening's shade is slate blue, not rose)
            return new Color(c.r * k * L.fillTint.r, c.g * k * L.fillTint.g, c.b * k * L.fillTint.b, c.a);
        }

        /// <summary>The colour the far distance goes, from the sky of the moment .</summary>
        public static Color Far(Color horizon, Color zenith)
        {
            var L = Now; if (L.airBlue <= 0) return horizon;
            var c = Color.Lerp(horizon, zenith, L.airBlue);
            // as bright as the horizon (distance in daylight is light, only bluer)
            float h = horizon.maxColorComponent, m = Mathf.Max(1e-3f, c.maxColorComponent); c *= Mathf.Lerp(1f, h / m, 0.7f); c.a = 1; return c;
        }

        static readonly Dictionary<(SphericalHarmonicsL2[], string), SphericalHarmonicsL2[]> _probes = new Dictionary<(SphericalHarmonicsL2[], string), SphericalHarmonicsL2[]>();
        /// <summary>A look's numbers changed (tuning): its baked light is worked out again.</summary>
        public static void Forget() => _probes.Clear();
        /// <summary>A mood's baked light in this look: the same light, scaled and tinted.</summary>
        public static SphericalHarmonicsL2[] Probes(SphericalHarmonicsL2[] baked)
        {
            var L = Now; if (baked == null || (L.fill == 1f && L.fillTint == Color.white)) return baked;
            if (_probes.TryGetValue((baked, L.id), out var made)) return made;
            made = new SphericalHarmonicsL2[baked.Length];
            var k = new[] { L.fill * L.fillTint.r, L.fill * L.fillTint.g, L.fill * L.fillTint.b };
            for (int i = 0; i < baked.Length; i++)
            {
                var sh = baked[i];
                for (int c = 0; c < 3; c++) for (int j = 0; j < 9; j++) sh[c, j] *= k[c];
                made[i] = sh;
            }
            _probes[(baked, L.id)] = made; return made;
        }
    }
}
