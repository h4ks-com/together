using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>
    /// -tg-looktest: the three looks (Painted, Realistic, Stylised), each in the day and at night, in her house, standing in
    /// the street and from above, measured as numbers (brightness, colour, contrast, how blue the distance is) and timed;
    /// Painted is checked to be exactly the game as it always was (nothing of the looks left on), and to come back the same
    /// after the others; the NEXT LOOK key, the LOOK row in Game Settings, and the choice being remembered (in a key of its
    /// own, so the game's real look on this computer is never touched). "-tg-looktest remember": only that it was remembered.
    /// Silent; nothing saved but the test's own key.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public class LookTest : MonoBehaviour
    {
        public static string Role() { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-tg-looktest"); return i < 0 ? null : i + 1 < a.Length && !a[i + 1].StartsWith("-") ? a[i + 1] : "all"; }
        static void Log(string s) => Debug.Log("[LookTest] " + s);
        int _wrong;
        void Check(bool ok, string what) { if (!ok) _wrong++; Log((ok ? "ok: " : "WRONG: ") + what); }
        Vector3? _hold; Quaternion _look;

        void LateUpdate()
        {
            if (_hold == null) return; var me = Media.Radio.LocalPlayer(); var cam = Camera.main; if (me == null || cam == null) return;
            me.transform.position = _hold.Value - (cam.transform.position - me.transform.position); cam.transform.rotation = _look;
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            if (Role() == "remember")
            {
                // The last run chose Painted, which is not the default, so this cannot pass by falling back to the default.
                Check(Looks.Now.id == "painted", $"the look chosen in the last run is remembered: {Looks.Now.name}");
                PlayerPrefs.DeleteKey("tg.look.test"); PlayerPrefs.Save();
                Check(Looks.Default == "stylised" && Looks.All[Looks.Chosen()].id == "stylised",
                    $"a computer that has never chosen a look starts in Stylised: {Looks.All[Looks.Chosen()].name}");
                PlayerPrefs.SetString("tg.look.test", "no-such-look"); PlayerPrefs.Save();
                Check(Looks.All[Looks.Chosen()].id == "stylised", $"and so does one whose saved look is unknown: {Looks.All[Looks.Chosen()].name}");
                PlayerPrefs.DeleteKey("tg.look.test"); PlayerPrefs.Save();
                Log($"done: {(_wrong == 0 ? "everything right" : _wrong + " wrong")}"); yield break;
            }
            Looks.Set("painted");
            float t0 = Time.realtimeSinceStartup;
            while ((!Town.Town.Ready || Together.UI.LoadingScreen.Up) && Time.realtimeSinceStartup - t0 < 180) yield return null;
            var rig = LookRig.Instance; var moods = FindFirstObjectByType<MoodController>();
            if (!Town.Town.Ready || rig == null || moods == null) { Log($"done: nothing to test (island {Town.Town.Ready}, rig {rig != null}, moods {moods != null})"); yield break; }
            yield return new WaitForSeconds(4f);
            var me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true; me.aiDriven = true;
            var cc = me.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false; me.enabled = false;
            var cam = Camera.main;
            var home = (cam.transform.position, cam.transform.rotation);

            // ---- Painted is the game as it always was
            var sun = rig.Sun; var scene = rig.SceneSun;
            void PaintedIsAsBefore(string when)
            {
                var m = moods.library.Find(moods.Current);
                bool grade = rig.Grade != null && !rig.Grade.enabled;
                bool dials = Shader.GetGlobalVector("_TgLook") == Vector4.zero && Shader.GetGlobalVector("_TgLook2") == Vector4.zero
                    && Shader.GetGlobalVector("_TgCel") == Vector4.zero && Shader.GetGlobalVector("_TgInk") == Vector4.zero && Shader.GetGlobalFloat("_TgSkyAnime") == 0f;
                var flareOn = sun != null ? sun.GetComponent<LensFlareComponentSRP>() : null;
                bool noSunEffects = SunRays.RaysNow == 0f && SunRays.FlareNow == 0f && (flareOn == null || !flareOn.enabled);
                Check(noSunEffects, $"Painted {when} has no sun rays or lens flare (rays {SunRays.RaysNow:0.00}, flare {SunRays.FlareNow:0.00}, flare on the sun {(flareOn != null && flareOn.enabled)})");
                bool sunAsWas = sun != null && sun.intensity == scene.intensity && sun.color == scene.colour && sun.transform.rotation == scene.turn && sun.shadowStrength == scene.strength;
                bool probes = LightmapSettings.lightProbes == null || m.probes == null || m.probes.Length != LightmapSettings.lightProbes.count || Same(LightmapSettings.lightProbes.bakedProbes, m.probes);
                bool fill = RenderSettings.ambientLight == m.ambient && Near(Shader.GetGlobalColor("_TgAmbient"), m.flatLight);
                bool sky = RenderSettings.defaultReflectionMode == DefaultReflectionMode.Skybox;
                bool air = Near(Shader.GetGlobalColor("_TgTownFar"), RenderSettings.skybox.GetColor("_Horizon")) && Mathf.Approximately(Shader.GetGlobalFloat("_TgTownHaze"), 0.00033f);
                if (!fill || !air) Log($"(fill {RenderSettings.ambientLight} / {m.ambient}, {Shader.GetGlobalColor("_TgAmbient")} / {m.flatLight}; air {Shader.GetGlobalColor("_TgTownFar")} / {RenderSettings.skybox.GetColor("_Horizon")}, {Shader.GetGlobalFloat("_TgTownHaze")})");
                Check(grade && dials && sunAsWas && probes && fill && sky && air, $"Painted {when} is the game as before: grade off {grade}, shader dials nought {dials}, the scene's sun {sunAsWas} ({sun?.intensity:0.00}), the mood's baked light {probes}, its fill {fill}, the baked sky in glass {sky}, the horizon's air {air}");
            }
            PaintedIsAsBefore("at the start");

            // ---- the views, each look, day and night
            Vector3 W(float x, float y, float z) => PlanDoc.World(x, y, z);
            var views = new List<(string name, Vector3 eye, Quaternion look)>
            {
                ("in her house", home.position, home.rotation),
                ("standing in her street", W(13, 30, 1.7f), Quaternion.LookRotation(W(-600, 1050, 40) - W(13, 30, 1.7f))),
                ("60 m over her street", W(13, 11, 60), Quaternion.LookRotation(W(-600, 1050, 30) - W(13, 11, 60))),
            };
            if (Role() == "sweep") { yield return Sweep(views, rig, moods); yield break; }
            var stats = new Dictionary<string, Stat>();
            foreach (var mood in new[] { "day", "night" })
            {
                moods.Set(mood); yield return new WaitForSeconds(moods.fadeSeconds * 2 + 1.5f);
                foreach (var (name, eye, look) in views)
                {
                    _hold = eye; _look = look; yield return new WaitForSeconds(2.5f);
                    foreach (var id in new[] { "painted", "realistic", "stylised", "painted" })
                    {
                        Looks.Set(id); yield return null; yield return null;
                        if (id != "painted") { float w0 = Time.realtimeSinceStartup; while (!rig.SkyLive && Time.realtimeSinceStartup - w0 < 3f) yield return null; }
                        int f0 = Time.frameCount; float s0 = Time.realtimeSinceStartup; yield return new WaitForSeconds(1.6f);      // (the eyes have adjusted)
                        float ms = (Time.realtimeSinceStartup - s0) * 1000f / Mathf.Max(1, Time.frameCount - f0);
                        var s = Shot(eye, look); s.ms = ms;
                        string key = $"{mood}|{name}|{id}"; bool again = stats.ContainsKey(key);
                        Log($"{mood}, {name}, {Looks.Now.name}{(again ? " again" : "")}: {s}");
                        if (again)
                        {
                            var a = stats[key]; float d = Mathf.Max(Mathf.Abs(a.lum - s.lum), Mathf.Abs(a.sat - s.sat), Mathf.Abs(a.sd - s.sd));
                            Check(d < 0.012f, $"{mood}, {name}: Painted after the other looks is the same picture as before them (differs by {d:0.000})");
                            PaintedIsAsBefore($"after the others ({mood}, {name})");
                        }
                        else stats[key] = s;
                        if (id == "realistic") Check(rig.SkyLive, $"{mood}, {name}: Realistic's glass and water reflect the live sky");
                        if (id == "stylised")
                            Check(Shader.GetGlobalVector("_TgCel") == (Vector4)Looks.Stylised.cel && Shader.GetGlobalVector("_TgInk") == (Vector4)Looks.Stylised.ink && Shader.GetGlobalFloat("_TgSkyAnime") == 1f,
                                $"{mood}, {name}: Stylised has the anime look on: cel shading {Shader.GetGlobalVector("_TgCel")}, ink {Shader.GetGlobalVector("_TgInk")}, anime sky {Shader.GetGlobalFloat("_TgSkyAnime")}");
                    }
                    if (mood == "day")
                    {
                        // the anime ink: bolder lines, reaching much further than Painted's (the same picture with Painted's ink, against the look's own)
                        Looks.Set("stylised"); yield return null; yield return null; yield return new WaitForSeconds(0.3f);
                        var Y = Looks.Stylised; var ink = Y.ink;
                        var bold = Pixels(eye, look);
                        Y.ink = Vector4.zero; rig.Refresh(); yield return null; yield return null;
                        var plain = Pixels(eye, look);
                        Y.ink = ink; rig.Refresh(); yield return null;
                        float lines = Darker(plain, bold, 0.06f);
                        // how wide the lines are: the picture with no lines at all, against Stylised's and Painted's own
                        Shader.SetGlobalVector("_TgInk", new Vector4(0, 0, -10f, 0)); yield return null;
                        var none = Pixels(eye, look);
                        rig.Refresh(); yield return null; yield return null;
                        Looks.Set("painted"); yield return null; yield return null;
                        var paintedLines = Pixels(eye, look);
                        Shader.SetGlobalVector("_TgInk", new Vector4(0, 0, -10f, 0)); yield return null;
                        var paintedNone = Pixels(eye, look);
                        Shader.SetGlobalVector("_TgInk", Vector4.zero); yield return null;
                        var (wy, ny) = LineWidth(none, bold); var (wp, np) = LineWidth(paintedNone, paintedLines);
                        var sky = Stripes(bold); var skyP = Stripes(paintedLines);
                        if (name != "in her house")
                        {
                            // the fly-through clouds the old way (one look per sheet), the same moment: the measure checked against what she saw
                            var deckM = FindFirstObjectByType<Clouds>()?.GetComponent<MeshRenderer>()?.sharedMaterial;
                            if (deckM != null)
                            {
                                deckM.SetFloat("_Gather", 0); var old = Pixels(eye, look); deckM.SetFloat("_Gather", 1);
                                Log($"{mood}, {name}: the fly-through clouds the old way (one look per sheet): thin flat slivers {Stripes(old):0.000}%, now {skyP:0.000}%");
                                Check(Stripes(old) > skyP + 0.1f, $"{mood}, {name}: the measure sees the old stripes and their going ({Stripes(old):0.000}% the old way, {skyP:0.000}% now)");
                            }
                        }
                        Log($"{mood}, {name}: lines {wp:0.00} px wide in Painted ({np:0.00%} of the picture), {wy:0.00} px in Stylised ({ny:0.00%}), at {PW}x{PH}; thin flat slivers in the top of the picture: Painted {skyP:0.000}%, Stylised {sky:0.000}%");
                        if (np > 0.0005f && ny > 0.0005f) Check(wy < wp * 0.8f, $"{mood}, {name}: Stylised's lines are thinner than Painted's ({wp:0.00} -> {wy:0.00} px)");
                        if (name != "in her house") Check(sky < skyP + 0.15f, $"{mood}, {name}: Stylised's sky has no flat stripes (thin flat slivers: Painted {skyP:0.000}% of the top of the picture, Stylised {sky:0.000}%)");
                        // (when she saw the fly-through clouds as stripes, 2026-12-18, these views had 0.60-0.70% in Painted)
                        if (name != "in her house") Check(skyP < 0.3f && sky < 0.3f, $"{mood}, {name}: the fly-through clouds are not stripy (thin flat slivers: Painted {skyP:0.000}%, Stylised {sky:0.000}%, against 0.60-0.70% when they were)");
                        // (from 60 m up the town in view is mostly over 130 m off, where the lines have faded out: far off is painted, not drawn)
                        if (name == "60 m over her street") Log($"{mood}, {name}: Stylised's ink lines alone ink {lines:0.00%} of the picture (most of it is beyond their reach)");
                        else Check(lines > 0.001f, $"{mood}, {name}: Stylised's ink lines are bolder and reach further than Painted's ({lines:0.00%} of the picture inked by them alone)");
                        Looks.Set("painted"); yield return null; yield return null;
                    }
                    var p = stats[$"{mood}|{name}|painted"]; var r = stats[$"{mood}|{name}|realistic"]; var y = stats[$"{mood}|{name}|stylised"];
                    if (mood == "day")
                    {
                        Check(y.sat > p.sat * 1.15f, $"{mood}, {name}: Stylised is more colourful than Painted ({p.sat:0.00} -> {y.sat:0.00})");
                        Check(r.sd > p.sd, $"{mood}, {name}: Realistic has more contrast than Painted ({p.sd:0.000} -> {r.sd:0.000})");
                        if (name != "in her house") Check(r.blue > p.blue, $"{mood}, {name}: Realistic's distance is bluer than Painted's ({p.blue:+0.000;-0.000} -> {r.blue:+0.000;-0.000})");
                    }
                    foreach (var (n, s) in new[] { ("Realistic", r), ("Stylised", y) })
                    {
                        Check(s.lum > p.lum * 0.55f && s.lum < Mathf.Max(p.lum * 1.6f, p.lum + 0.12f), $"{mood}, {name}: {n} is neither black nor blown out against Painted (brightness {p.lum:0.00} -> {s.lum:0.00}; {s.dark:0%} near black, {s.white:0%} near white)");
                        Check(s.ms < p.ms * 1.35f + 2f, $"{mood}, {name}: {n} costs about what Painted does ({p.ms:0.0} -> {s.ms:0.0} ms a frame)");
                    }
                }
            }
            // ---- the fly-through clouds: on the picture at all, and what they cost (shown, then hidden)
            {
                moods.Set("day"); yield return new WaitForSeconds(moods.fadeSeconds * 2 + 1.5f);
                Looks.Set("painted"); yield return null; yield return null;
                var deck = FindFirstObjectByType<Clouds>(); var deckR = deck != null ? deck.GetComponent<MeshRenderer>() : null;
                var eye = W(13, 30, 1.7f); var look = Quaternion.LookRotation(Vector3.Lerp((W(-600, 1050, 40) - W(13, 30, 1.7f)).normalized, Vector3.up, 0.12f));
                _hold = eye; _look = look; yield return new WaitForSeconds(2f);
                var shown = Pixels(eye, look);
                int f0 = Time.frameCount; float s0 = Time.realtimeSinceStartup; yield return new WaitForSeconds(1.5f);
                float msShown = (Time.realtimeSinceStartup - s0) * 1000f / Mathf.Max(1, Time.frameCount - f0);
                if (deckR != null) deckR.enabled = false; yield return null;
                var hidden = Pixels(eye, look);
                f0 = Time.frameCount; s0 = Time.realtimeSinceStartup; yield return new WaitForSeconds(1.5f);
                float msHidden = (Time.realtimeSinceStartup - s0) * 1000f / Mathf.Max(1, Time.frameCount - f0);
                if (deckR != null) deckR.enabled = true; yield return null;
                int changed = 0; for (int i = 0; i < shown.Length; i++) if (Mathf.Abs(shown[i].grayscale - hidden[i].grayscale) > 0.02f) changed++;
                float cover = changed / (float)shown.Length;
                Log($"the fly-through clouds from her street, looking a little up: they change {cover:0.0%} of the picture; thin flat slivers {Stripes(shown):0.000}% with them, {Stripes(hidden):0.000}% without; {msShown:0.00} ms a frame with them, {msHidden:0.00} without");
                Check(deck != null && cover > 0.01f, $"the fly-through clouds are on the picture ({cover:0.0%} of it)");
                Check(Stripes(shown) < Stripes(hidden) + 0.1f, $"they add no flat stripes ({Stripes(hidden):0.000}% -> {Stripes(shown):0.000}%)");
            }

            // ---- looking toward the sun from her street: Stylised's rays come from where the sun is, its flare shows, Painted has neither
            foreach (var mood in new[] { "day", "dusk" })
            {
                moods.Set(mood); yield return new WaitForSeconds(moods.fadeSeconds * 2 + 1.5f);
                var sd = moods.library.Find(mood).sunDir.normalized;
                var eye = W(13, 30, 1.7f); var look = Quaternion.LookRotation(new Vector3(sd.x, sd.y * 0.45f, sd.z));
                _hold = eye; _look = look; yield return new WaitForSeconds(2.5f);
                Looks.Set("painted"); yield return null; yield return null; yield return new WaitForSeconds(1.6f);
                var painted = Pixels(eye, look);
                Check(SunRays.RaysNow == 0f && SunRays.FlareNow == 0f, $"{mood}, toward the sun: Painted has no rays and no flare ({SunRays.RaysNow:0.00}, {SunRays.FlareNow:0.00})");
                Looks.Set("stylised"); yield return null; yield return null;
                { float w0 = Time.realtimeSinceStartup; while (!rig.SkyLive && Time.realtimeSinceStartup - w0 < 3f) yield return null; }
                yield return new WaitForSeconds(1.6f);
                var Y = Looks.Stylised; float rays = Y.rays, flare = Y.flare;
                Y.rays = 0; Y.flare = 0; rig.Refresh(); yield return null; yield return null; yield return null;
                var none = Pixels(eye, look);
                Y.rays = rays; rig.Refresh(); yield return null; yield return null; yield return null;
                var withRays = Pixels(eye, look); float raysNow = SunRays.RaysNow;
                Y.rays = 0; Y.flare = flare; rig.Refresh(); yield return null; yield return null; yield return null;
                var withFlare = Pixels(eye, look); float flareNow = SunRays.FlareNow;
                Y.rays = rays; Y.flare = flare; rig.Refresh(); yield return null; yield return null;
                var cam2 = Camera.main; cam2.transform.SetPositionAndRotation(eye, look);
                Vector4 skySun = Shader.GetGlobalVector("_TgSkySunDir");
                var vp = cam2.WorldToViewportPoint(eye + new Vector3(skySun.x, skySun.y, skySun.z).normalized * 100f);
                var (raysAdd, raysAt) = Added(none, withRays); var (flareAdd, _) = Added(none, withFlare);
                Log($"{mood}, toward the sun: Painted {Measure(painted)}; Stylised without rays or flare {Measure(none)}; the sun on the picture at ({vp.x:0.00}, {vp.y:0.00}); rays add {raysAdd:0.0000} brightness (strength {raysNow:0.00}) round ({raysAt.x:0.00}, {raysAt.y:0.00}); the flare adds {flareAdd:0.0000} (strength {flareNow:0.00})");
                Check(raysNow > 0 && raysAdd > 0.004f, $"{mood}, toward the sun: Stylised draws sun rays ({raysAdd:0.0000} brighter, strength {raysNow:0.00})");
                Check(Vector2.Distance(raysAt, new Vector2(vp.x, vp.y)) < 0.25f, $"{mood}, toward the sun: the rays stream from where the sun is (rays round ({raysAt.x:0.00}, {raysAt.y:0.00}), the sun at ({vp.x:0.00}, {vp.y:0.00}))");
                Check(flareNow > 0 && flareAdd > 0.002f, $"{mood}, toward the sun: Stylised has a lens flare on the sun ({flareAdd:0.0000} brighter, strength {flareNow:0.00})");
            }
            {
                moods.Set("night"); yield return new WaitForSeconds(moods.fadeSeconds * 2 + 1.5f);
                Looks.Set("stylised"); for (int i = 0; i < 5; i++) yield return null;
                var sd = moods.library.Find("night").sunDir.normalized; var eye = W(13, 30, 1.7f); var look = Quaternion.LookRotation(new Vector3(sd.x, sd.y * 0.45f, sd.z));
                _hold = eye; _look = look; yield return new WaitForSeconds(1f); Pixels(eye, look);
                Check(SunRays.RaysNow == 0f && SunRays.FlareNow == 0f, $"night, toward the moon: no sun rays and no flare ({SunRays.RaysNow:0.00}, {SunRays.FlareNow:0.00})");
                Looks.Set("painted"); yield return null; yield return null;
            }
            _hold = null; moods.Set("day");

            // ---- the key, the settings row, remembering
            Looks.Set("painted"); yield return null;
            Together.Player.Controls.Press("look_next"); yield return null; yield return null;
            Check(Looks.Now.id == "realistic", $"the NEXT LOOK key ({Together.Player.Controls.Name("look_next")}) goes on to the next look: {Looks.Now.name}");
            rig.Next(); yield return null;
            Check(Looks.Now.id == "stylised", $"and the next: {Looks.Now.name}");
            var menu = Together.UI.MainMenu.Instance;
            var rows = menu != null ? menu.RowsOf("settings") : new string[0];
            var row = rows.FirstOrDefault(x => x.StartsWith("LOOK ="));
            Check(row != null && row.Contains("Stylised"), $"Game Settings has the LOOK row, saying the look: {row ?? "none"} (rows: {string.Join("; ", rows.Take(12))})");
            var controls = menu != null ? menu.RowsOf("controls") : new string[0];
            var bound = controls.FirstOrDefault(x => x.StartsWith("NEXT LOOK ="));
            Check(bound != null, $"Controls lists the key, to be changed there: {bound ?? "none"}");
            rig.Next(); yield return null;
            Check(Looks.Now.id == "painted", $"and round again to the first: {Looks.Now.name}");
            // Ends on Painted, not the default, so the "remember" run shows it was really kept.
            Check(PlayerPrefs.GetString("tg.look.test", "") == "painted", $"the choice is kept, in the test's own key: {PlayerPrefs.GetString("tg.look.test", "")}");
            Log($"done: {(_wrong == 0 ? "everything right" : _wrong + " wrong")}");
        }

        /// <summary>"-tg-looktest sweep": for tuning, the same views measured with a spread of numbers for the two new looks.</summary>
        IEnumerator Sweep(List<(string name, Vector3 eye, Quaternion look)> views, LookRig rig, MoodController moods)
        {
            foreach (var mood in new[] { "day", "night" })
            {
                moods.Set(mood); yield return new WaitForSeconds(moods.fadeSeconds * 2 + 1.5f);
                foreach (var (name, eye, look) in views)
                {
                    _hold = eye; _look = look; yield return new WaitForSeconds(2.5f);
                    Looks.Set("painted"); yield return null; yield return null; Log($"sweep {mood}, {name}, Painted: {Shot(eye, look)}");
                    Looks.Set("realistic"); yield return null; yield return null; Log($"sweep {mood}, {name}, Realistic: {Shot(eye, look)}");
                    // Stylised (anime): each part taken away in turn, to see what each does to the picture
                    var Y = Looks.Stylised;
                    var keep = (Y.bloom, Y.bloomThreshold, Y.skyAnime, Y.cel, Y.ink, Y.sun["day"], Y.fill, Y.exposure, Y.rays, Y.flare);
                    void Put() { (Y.bloom, Y.bloomThreshold, Y.skyAnime, Y.cel, Y.ink, Y.sun["day"], Y.fill, Y.exposure, Y.rays, Y.flare) = keep; }
                    var tries = new (string what, Action set)[]
                    {
                        ("as it is", () => { }),
                        ("bloom 1.1 from 1.05", () => { Y.bloom = 1.1f; Y.bloomThreshold = 1.05f; }),
                        ("no bloom", () => { Y.bloom = 0f; }),
                        ("the old sky", () => { Y.skyAnime = 0f; }),
                        ("no cel shading", () => { Y.cel = Vector4.zero; }),
                        ("cel steps only", () => { Y.cel = new Vector4(1, 0, 0, 0); }),
                        ("no ink", () => { Y.ink = Vector4.zero; }),
                        ("sun 0.85, fill 0.75", () => { Y.sun["day"] = 0.85f; Y.fill = 0.75f; }),
                        ("no rays or flare", () => { Y.rays = 0; Y.flare = 0; }),
                        ("exposure -0.4", () => { Y.exposure = -0.4f; }),
                    };
                    Looks.Set("stylised");
                    foreach (var (what, set) in tries)
                    {
                        Put(); set(); rig.Refresh(); yield return null; yield return null; yield return null;
                        Log($"sweep {mood}, {name}, Stylised {what}: {Shot(eye, look)}");
                    }
                    Put(); rig.Refresh();
                }
            }
            _hold = null; Looks.Set("painted"); Log("done: sweep");
        }

        static bool Near(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 2e-3f;

        static bool Same(SphericalHarmonicsL2[] a, SphericalHarmonicsL2[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        public class Stat
        {
            public float lum, sat, sd, blue, dark, white, edges, ms;
            public override string ToString() => $"brightness {lum:0.000}, colour {sat:0.000}, contrast {sd:0.000}, distance blue {blue:+0.000;-0.000}, {dark:0%} near black, {white:0%} near white, {edges:0.0%} on an edge, {ms:0.0} ms a frame";
        }

        const int PW = 1280, PH = 720;      // (large enough for the ink lines, which are drawn a pixel or two wide at 1080 lines, to show)

        /// <summary>What the player's own camera shows (its grade and all), held still, as numbers.</summary>
        static Stat Shot(Vector3 eye, Quaternion look) => Measure(Pixels(eye, look));

        /// <summary>What the player's own camera shows, held still (row 0 at the bottom, as on the screen's own coordinates).</summary>
        static Color[] Pixels(Vector3 eye, Quaternion look)
        {
            var cam = Camera.main; var was = cam.targetTexture; var rt = new RenderTexture(PW, PH, 24);
            float ts = Time.timeScale; Time.timeScale = 0;
            cam.transform.SetPositionAndRotation(eye, look); cam.targetTexture = rt; cam.Render(); cam.targetTexture = was;
            Time.timeScale = ts;
            RenderTexture.active = rt; var tx = new Texture2D(PW, PH, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, PW, PH), 0, 0); tx.Apply(); RenderTexture.active = null;
            var px = tx.GetPixels(); Destroy(rt); Destroy(tx);
            return px;
        }

        static Stat Measure(Color[] px)
        {
            var s = new Stat(); int n = px.Length, far = 0;
            foreach (var p in px)
            {
                Color.RGBToHSV(p, out _, out float sat, out _); float g = p.grayscale; s.sat += sat; s.lum += g;
                if (g < 0.03f) s.dark++; if (p.r > 0.97f && p.g > 0.97f && p.b > 0.97f) s.white++;
            }
            s.sat /= n; s.lum /= n; s.dark /= n; s.white /= n;
            s.sd = Mathf.Sqrt(px.Average(p => (p.grayscale - s.lum) * (p.grayscale - s.lum)));
            // the distance: a band just under the middle of the picture (where the far houses and hills are), how blue against red
            for (int y = PH * 45 / 100; y < PH * 55 / 100; y++) for (int x = 0; x < PW; x++) { var p = px[y * PW + x]; s.blue += p.b - p.r; far++; }
            s.blue /= Mathf.Max(1, far);
            // drawn lines and hard steps of light: pixels whose brightness jumps against the next one along or up
            int e = 0;
            for (int y = 0; y < PH - 1; y++) for (int x = 0; x < PW - 1; x++)
            {
                float g = px[y * PW + x].grayscale;
                if (Mathf.Max(Mathf.Abs(g - px[y * PW + x + 1].grayscale), Mathf.Abs(g - px[(y + 1) * PW + x].grayscale)) > 0.1f) e++;
            }
            s.edges = e / (float)((PW - 1) * (PH - 1));
            return s;
        }

        /// <summary>How wide the lines are (pixels): where b is darker than a (the same picture without lines), the shorter of the
        /// run across and the run down through each line pixel, averaged; and the share of the picture that is line.</summary>
        static (float width, float share) LineWidth(Color[] a, Color[] b)
        {
            var line = new bool[a.Length]; int n = 0;
            for (int i = 0; i < a.Length; i++) if (a[i].grayscale - b[i].grayscale > 0.06f) { line[i] = true; n++; }
            if (n == 0) return (0, 0);
            var across = new int[a.Length]; var down = new int[a.Length];
            for (int y = 0; y < PH; y++) for (int x = 0; x < PW; )
            {
                if (!line[y * PW + x]) { x++; continue; }
                int s = x; while (x < PW && line[y * PW + x]) x++;
                for (int i = s; i < x; i++) across[y * PW + i] = x - s;
            }
            for (int x = 0; x < PW; x++) for (int y = 0; y < PH; )
            {
                if (!line[y * PW + x]) { y++; continue; }
                int s = y; while (y < PH && line[y * PW + x]) y++;
                for (int i = s; i < y; i++) down[i * PW + x] = y - s;
            }
            double sum = 0; for (int i = 0; i < a.Length; i++) if (line[i]) sum += Mathf.Min(across[i], down[i]);
            return ((float)(sum / n), n / (float)a.Length);
        }

        /// <summary>In the sky (pixels at the far plane are not known here, so: the top 45% of the picture), sharp changes from
        /// one row to the next against sharp changes along a row. Flat horizontal stripes make the first far outnumber the second.</summary>
        static float Stripes(Color[] p)
        {
            // a sliver: a pixel brighter (or darker) than both the row above and the row below, but like its neighbours along
            // its own row; flat stripes are made of them, round cloud edges and the horizon (a step, not a sliver) are not
            int slivers = 0, n = 0;
            for (int y = PH * 55 / 100 + 1; y < PH - 1; y++) for (int x = 1; x < PW - 1; x++)
            {
                float g = p[y * PW + x].grayscale, up = p[(y + 1) * PW + x].grayscale, dn = p[(y - 1) * PW + x].grayscale;
                float l = p[y * PW + x - 1].grayscale, r = p[y * PW + x + 1].grayscale;
                bool thin = ((g - up > 0.025f && g - dn > 0.025f) || (up - g > 0.025f && dn - g > 0.025f)) && Mathf.Abs(g - l) < 0.012f && Mathf.Abs(g - r) < 0.012f;
                if (thin) slivers++; n++;
            }
            return slivers * 100f / Mathf.Max(1, n);      // (per cent of the sky)
        }

        /// <summary>The share of the picture at least by this much darker in b than in a.</summary>
        static float Darker(Color[] a, Color[] b, float by)
        {
            int n = 0; for (int i = 0; i < a.Length; i++) if (a[i].grayscale - b[i].grayscale > by) n++;
            return n / (float)a.Length;
        }

        /// <summary>How much brighter b is than a on average, and round where on the picture (0..1, bottom left 0,0) it is brighter.</summary>
        static (float add, Vector2 at) Added(Color[] a, Color[] b)
        {
            double sum = 0, sx = 0, sy = 0;
            for (int y = 0; y < PH; y++) for (int x = 0; x < PW; x++)
            {
                float d = Mathf.Max(0f, b[y * PW + x].grayscale - a[y * PW + x].grayscale);
                sum += d; sx += d * (x + 0.5f) / PW; sy += d * (y + 0.5f) / PH;
            }
            return ((float)(sum / (PW * PH)), sum > 1e-6 ? new Vector2((float)(sx / sum), (float)(sy / sum)) : new Vector2(-1, -1));
        }
    }
}
