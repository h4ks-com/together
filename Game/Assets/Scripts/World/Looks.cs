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
            public float SunIn(string mood) => sun != null && mood != null && sun.TryGetValue(mood, out var s) ? s : sun != null && sun.TryGetValue("day", out var d) ? d : 1f;
        }

        public static readonly Look Stylised = new Look
        {
            id = "stylised", name = "Anime", words = "Very rich color, cel shading and ink lines, crisp clouds, sun rays and lens flares",
            tonemap = TonemappingMode.Neutral, exposure = -0.1f, contrast = 32f, saturation = 75f, temperature = 4f, tint = 3f,
            bloom = 1.25f, bloomThreshold = 1f, bloomScatter = 0.75f, bloomTint = new Color(1f, 0.93f, 0.95f), vignette = 0.12f,
            lift = new Vector4(0.98f, 0.96f, 1.04f, 0.01f), gain = new Vector4(1.02f, 1f, 0.98f, 0.02f),
            shadows = new Vector4(0.94f, 0.92f, 1.1f, 0), highlights = new Vector4(1.04f, 1.01f, 0.96f, 0),
            sun = new Dictionary<string, float> { ["day"] = 1.1f, ["dusk"] = 0.95f, ["night"] = 0.32f, ["eerie"] = 0.2f },
            sunWhite = 0.25f, shadowStrength = 0.85f, soft = SoftShadowQuality.Low,
            fill = 0.8f, fillTint = new Color(1.02f, 0.98f, 1.05f),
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

        public static Look Now => Stylised;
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
