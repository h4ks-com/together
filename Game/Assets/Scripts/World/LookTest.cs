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
                Check(Looks.Now.id == "stylised", $"the look chosen in the last run is remembered: {Looks.Now.name}");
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
                bool dials = Shader.GetGlobalVector("_TgLook") == Vector4.zero && Shader.GetGlobalVector("_TgLook2") == Vector4.zero;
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
            Check(PlayerPrefs.GetString("tg.look.test", "") == "stylised", $"the choice is kept, in the test's own key: {PlayerPrefs.GetString("tg.look.test", "")}");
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
                    var R = Looks.Realistic; float re = R.exposure, rf = R.fill, rc = R.contrast, rs = R.saturation; var rsun = new Dictionary<string, float>(R.sun);
                    Looks.Set("realistic");
                    foreach (var e in new[] { -0.6f, -0.3f, 0f }) foreach (var f in new[] { 0.35f, 0.5f }) foreach (var s in new[] { 1.6f, 2.4f })
                    {
                        R.exposure = e; R.fill = f; R.sun["day"] = s; R.sun["dusk"] = s * 0.75f; R.contrast = 12; R.saturation = 18; rig.Refresh(); yield return null; yield return null; yield return null;
                        Log($"sweep {mood}, {name}, Realistic exposure {e:+0.0;-0.0}, fill {f:0.00}, sun {s:0.0}: {Shot(eye, look)}");
                    }
                    R.exposure = re; R.fill = rf; R.contrast = rc; R.saturation = rs; R.sun = rsun;
                    var Y = Looks.Stylised; float ye = Y.exposure, yf = Y.fill, yc = Y.contrast, ys = Y.saturation;
                    Looks.Set("stylised");
                    foreach (var e in new[] { -0.4f, -0.1f }) foreach (var f in new[] { 0.75f, 0.95f }) foreach (var c in new[] { 20f, 32f }) foreach (var s in new[] { 55f, 75f })
                    {
                        Y.exposure = e; Y.fill = f; Y.contrast = c; Y.saturation = s; rig.Refresh(); yield return null; yield return null; yield return null;
                        Log($"sweep {mood}, {name}, Stylised exposure {e:+0.0;-0.0}, fill {f:0.00}, contrast {c:0}, saturation {s:0}: {Shot(eye, look)}");
                    }
                    Y.exposure = ye; Y.fill = yf; Y.contrast = yc; Y.saturation = ys; rig.Refresh();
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
            public float lum, sat, sd, blue, dark, white, ms;
            public override string ToString() => $"brightness {lum:0.000}, colour {sat:0.000}, contrast {sd:0.000}, distance blue {blue:+0.000;-0.000}, {dark:0%} near black, {white:0%} near white, {ms:0.0} ms a frame";
        }

        /// <summary>What the player's own camera shows (its grade and all), held still, as numbers.</summary>
        static Stat Shot(Vector3 eye, Quaternion look)
        {
            const int PW = 320, PH = 180;
            var cam = Camera.main; var was = cam.targetTexture; var rt = new RenderTexture(PW, PH, 24);
            float ts = Time.timeScale; Time.timeScale = 0;
            cam.transform.SetPositionAndRotation(eye, look); cam.targetTexture = rt; cam.Render(); cam.targetTexture = was;
            Time.timeScale = ts;
            RenderTexture.active = rt; var tx = new Texture2D(PW, PH, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, PW, PH), 0, 0); tx.Apply(); RenderTexture.active = null;
            var px = tx.GetPixels(); Destroy(rt); Destroy(tx);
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
            return s;
        }
    }
}
