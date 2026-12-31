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
    /// -tg-looktest: the game's look (anime: there is no other), in the day and at night, in her house, standing in the
    /// street and from above, measured as numbers and timed: its cel shading, ink and sky are on, its ink lines are on
    /// the picture, the fly-through clouds too, its rays stream from the sun and its flare shows (never at night), and
    /// there is no look to choose any more (no row in Game Settings, no key). Silent; nothing saved.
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
            float t0 = Time.realtimeSinceStartup;
            while ((!Town.Town.Ready || Together.UI.LoadingScreen.Up) && Time.realtimeSinceStartup - t0 < 180) yield return null;
            var rig = LookRig.Instance; var moods = FindFirstObjectByType<MoodController>();
            if (!Town.Town.Ready || rig == null || moods == null) { Log($"done: nothing to test (island {Town.Town.Ready}, rig {rig != null}, moods {moods != null})"); yield break; }
            yield return new WaitForSeconds(4f);
            var me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true; me.aiDriven = true;
            var cc = me.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false; me.enabled = false;
            var cam = Camera.main;
            var home = (cam.transform.position, cam.transform.rotation);
            var Y = Looks.Now;
            if (Role() == "facade") { yield return Facades(rig, moods); Log($"done: {(_wrong == 0 ? "everything right" : _wrong + " wrong")}"); yield break; }
            Check(Y == Looks.Stylised && Y.cel != Vector4.zero && Y.ink != Vector4.zero && Y.skyAnime > 0 && Y.rays > 0 && Y.flare > 0, $"the game's look is the anime one: {Y.name}");

            Vector3 W(float x, float y, float z) => PlanDoc.World(x, y, z);
            var views = new List<(string name, Vector3 eye, Quaternion look)>
            {
                ("in her house", home.position, home.rotation),
                ("standing in her street", W(13, 30, 1.7f), Quaternion.LookRotation(W(-600, 1050, 40) - W(13, 30, 1.7f))),
                ("60 m over her street", W(13, 11, 60), Quaternion.LookRotation(W(-600, 1050, 30) - W(13, 11, 60))),
            };
            foreach (var mood in new[] { "day", "night" })
            {
                moods.Set(mood); yield return new WaitForSeconds(moods.fadeSeconds * 2 + 1.5f);
                foreach (var (name, eye, look) in views)
                {
                    _hold = eye; _look = look; yield return new WaitForSeconds(2f);
                    { float w0 = Time.realtimeSinceStartup; while (!rig.SkyLive && Time.realtimeSinceStartup - w0 < 3f) yield return null; }
                    int f0 = Time.frameCount; float s0 = Time.realtimeSinceStartup; yield return new WaitForSeconds(1.2f);
                    float ms = (Time.realtimeSinceStartup - s0) * 1000f / Mathf.Max(1, Time.frameCount - f0);
                    var s = Shot(eye, look); s.ms = ms;
                    Log($"{mood}, {name}: {s}");
                    Check(rig.Grade != null && rig.Grade.enabled && Shader.GetGlobalVector("_TgCel") == Y.cel && Shader.GetGlobalVector("_TgInk") == Y.ink && Shader.GetGlobalFloat("_TgSkyAnime") == Y.skyAnime && rig.SkyLive,
                        $"{mood}, {name}: the anime look is on: grade {rig.Grade != null && rig.Grade.enabled}, cel shading {Shader.GetGlobalVector("_TgCel")}, ink {Shader.GetGlobalVector("_TgInk")}, sky {Shader.GetGlobalFloat("_TgSkyAnime"):0.0}, the live sky in glass and water {rig.SkyLive}");
                    Check(s.lum > (mood == "day" ? 0.08f : 0.004f) && s.lum < 0.92f, $"{mood}, {name}: neither black nor blown out (brightness {s.lum:0.00})");
                    if (mood != "day") continue;
                    // its ink: the same picture without the lines, against the look's own
                    var ink = Y.ink; var bold = Pixels(eye, look);
                    Y.ink = Vector4.zero; rig.Refresh(); yield return null; yield return null;
                    var plain = Pixels(eye, look);
                    Y.ink = ink; rig.Refresh(); yield return null; yield return null;
                    float lines = Darker(plain, bold, 0.06f); float sky = Stripes(bold);
                    // (from 60 m up the town in view is mostly over 130 m off, where the lines have faded out: far off is painted, not drawn)
                    if (name == "60 m over her street") Log($"{mood}, {name}: the ink lines ink {lines:0.00%} of the picture (most of it is beyond their reach)");
                    else Check(lines > 0.001f, $"{mood}, {name}: ink lines are on the picture ({lines:0.00%} of it inked by them)");
                    // (when she saw the fly-through clouds as stripes, 2026-12-18, these views had 0.60-0.70%)
                    if (name != "in her house") Check(sky < 0.3f, $"{mood}, {name}: the sky has no flat stripes (thin flat slivers: {sky:0.000}% of the top of the picture)");
                }
            }
            // ---- the fly-through clouds: on the picture at all (shown, then hidden)
            {
                moods.Set("day"); yield return new WaitForSeconds(moods.fadeSeconds * 2 + 1.5f);
                var deck = FindFirstObjectByType<Clouds>(); var deckR = deck != null ? deck.GetComponent<MeshRenderer>() : null;
                var eye = W(13, 30, 1.7f); var look = Quaternion.LookRotation(Vector3.Lerp((W(-600, 1050, 40) - W(13, 30, 1.7f)).normalized, Vector3.up, 0.12f));
                _hold = eye; _look = look; yield return new WaitForSeconds(2f);
                var shown = Pixels(eye, look);
                if (deckR != null) deckR.enabled = false; yield return null;
                var hidden = Pixels(eye, look);
                if (deckR != null) deckR.enabled = true; yield return null;
                int changed = 0; for (int k = 0; k < shown.Length; k++) if (Mathf.Abs(shown[k].grayscale - hidden[k].grayscale) > 0.02f) changed++;
                float cover = changed / (float)shown.Length;
                Check(deck != null && cover > 0.01f, $"the fly-through clouds are on the picture ({cover:0.0%} of it)");
                Check(Stripes(shown) < Stripes(hidden) + 0.1f, $"they add no flat stripes ({Stripes(hidden):0.000}% -> {Stripes(shown):0.000}%)");
            }

            // ---- looking toward the sun from her street: the rays come from where the sun is, the flare shows
            foreach (var mood in new[] { "day", "dusk" })
            {
                moods.Set(mood); yield return new WaitForSeconds(moods.fadeSeconds * 2 + 1.5f);
                var sd = moods.library.Find(mood).sunDir.normalized;
                var eye = W(13, 30, 1.7f); var look = Quaternion.LookRotation(new Vector3(sd.x, sd.y * 0.45f, sd.z));
                _hold = eye; _look = look; yield return new WaitForSeconds(2.5f);
                float rays = Y.rays, flare = Y.flare;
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
                Check(raysNow > 0 && raysAdd > 0.004f, $"{mood}, toward the sun: sun rays are drawn ({raysAdd:0.0000} brighter, strength {raysNow:0.00})");
                Check(Vector2.Distance(raysAt, new Vector2(vp.x, vp.y)) < 0.25f, $"{mood}, toward the sun: the rays stream from where the sun is (rays round ({raysAt.x:0.00}, {raysAt.y:0.00}), the sun at ({vp.x:0.00}, {vp.y:0.00}))");
                Check(flareNow > 0 && flareAdd > 0.002f, $"{mood}, toward the sun: a lens flare on the sun ({flareAdd:0.0000} brighter, strength {flareNow:0.00})");
            }
            {
                moods.Set("night"); yield return new WaitForSeconds(moods.fadeSeconds * 2 + 1.5f);
                var sd = moods.library.Find("night").sunDir.normalized; var eye = W(13, 30, 1.7f); var look = Quaternion.LookRotation(new Vector3(sd.x, sd.y * 0.45f, sd.z));
                _hold = eye; _look = look; yield return new WaitForSeconds(1f); Pixels(eye, look);
                Check(SunRays.RaysNow == 0f && SunRays.FlareNow == 0f, $"night, toward the moon: no sun rays and no flare ({SunRays.RaysNow:0.00}, {SunRays.FlareNow:0.00})");
            }
            _hold = null; moods.Set("day");

            // ---- no look to choose any more
            var menu = Together.UI.MainMenu.Instance;
            var rows = menu != null ? menu.RowsOf("settings") : new string[0];
            Check(menu != null && !rows.Any(x => x.StartsWith("LOOK")), $"Game Settings has no LOOK row (rows: {string.Join("; ", rows.Take(12))})");
            var controls = menu != null ? menu.RowsOf("controls") : new string[0];
            Check(!controls.Any(x => x.StartsWith("NEXT LOOK")), "Controls has no NEXT LOOK key");
            Check(controls.Count(x => x.StartsWith("EMOTE:")) == Together.Player.Controls.Emotes.Length, $"and every emote has a key of its own there: {string.Join("; ", controls.Where(x => x.StartsWith("EMOTE:")))}");
            Log($"done: {(_wrong == 0 ? "everything right" : _wrong + " wrong")}");
        }

        // ------------------------------------------------------------------ -tg-looktest facade

        /// <summary>The ink lines on the fronts of town buildings, floor by floor and from a few distances: how much of each
        /// floor's wall the lines ink (the same picture with and without them, as large as her screen). Lines that are
        /// drawn on the ground floor and missing higher up (what she saw, 2026-12-24) show here as numbers.</summary>
        IEnumerator Facades(LookRig rig, MoodController moods)
        {
            const int W = 1920, H = 1080; var Y = Looks.Now; var town = Town.Town.One; var plan = town.Plan; var cam = Camera.main;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = 20;      // (she may be playing while this runs: it takes next to nothing of the graphics card)
            moods.Set("day"); yield return new WaitForSeconds(moods.fadeSeconds * 2 + 1.5f);
            bool Free(Town.TownPlan.Building b, float far) { for (float t = 1.5f; t <= far; t += 1.5f) for (int k = -1; k <= 1; k++) if (plan.At(b.Centre + b.Out * (b.D / 2 + t) + b.Side * (k * 2.5f)) != null) return false; return true; }
            var picks = new List<Town.TownPlan.Building>();
            foreach (Town.TownPlan.Style st in Enum.GetValues(typeof(Town.TownPlan.Style)))
            {
                if (st == Town.TownPlan.Style.church || st == Town.TownPlan.Style.shore) continue; bool built = st == Town.TownPlan.Style.canal;
                picks.AddRange(plan.buildings.Where(b => b.style == st && b.floors >= (built ? 3 : 5) && b.floors <= 10 && b.w >= 3 && !b.Open && Free(b, 26.5f)).OrderBy(b => b.Centre.sqrMagnitude).Take(st == Town.TownPlan.Style.canal ? 2 : 1));
            }
            // (the tall ones: their walls above the tenth floor are the plain versions of the pieces, even close by)
            picks.AddRange(plan.buildings.Where(b => b.style != Town.TownPlan.Style.canal && b.style != Town.TownPlan.Style.church && b.style != Town.TownPlan.Style.shore && b.floors >= 14 && b.w >= 3 && !b.Open && Free(b, 26.5f)).OrderBy(b => b.Centre.sqrMagnitude).Take(3));
            Log($"facades: of {plan.buildings.Count} buildings, {plan.buildings.Count(b => b.floors > 10)} have more than ten floors ({string.Join(", ", plan.buildings.Where(b => b.floors > 10).GroupBy(b => b.style).Select(g => g.Count() + " " + g.Key))}; the tallest {plan.buildings.Max(b => b.floors)} floors)");
            Log($"facades: {picks.Count} buildings to look at ({string.Join(", ", picks.Select(b => b.id + " " + b.style + " " + b.floors + " floors"))}); the picture is {W} x {H}, the view {cam.fieldOfView:0} degrees high; ink {Y.ink}, one side {Y.inkOneSide}");
            cam.aspect = W / (float)H; var rnd = new System.Random(7);
            var all = new Dictionary<(float dist, bool marks), (double ground, double upper, int n)>(); var high = new Dictionary<(float dist, bool marks), (double low, double high, int n)>();
            // (each twice: first as it was, without the marks on the plain wall pieces' windows and bands, then as it is)
            foreach (bool marks in new[] { false, true })
            foreach (var b in picks)
            {
                bool tall = b.floors >= 14, built = b.style == Town.TownPlan.Style.canal; if (built && !marks) continue;      // (the canal houses are made another way: no marks on them)
                Town.Town.WallMarks = marks; yield return null; yield return null;
                Vector2 fp = b.Centre + b.Out * (b.D / 2); int nf = Mathf.Min(b.floors, tall ? 16 : 7); bool first = true;
                foreach (float dist in tall ? new[] { 12f, 25f, 50f } : new[] { 6f, 12f, 25f, 50f })
                {
                    if (!Free(b, dist + 1.5f)) { Log($"facade {b.id} from {dist:0} m: something stands there"); continue; }
                    var ep = fp + b.Out * dist; var eye = PlanDoc.World(ep.x, ep.y, b.z + 1.6f);
                    var ink = new float[nf]; var got = new int[nf];
                    foreach (float aimAt in tall ? new[] { 2f, 8f, 15f, 24f, 34f, 45f } : new[] { 2f, 8f, 15f })
                    {
                        var look = Quaternion.LookRotation(PlanDoc.World(fp.x, fp.y, b.z + aimAt) - eye);
                        _hold = eye; _look = look; yield return new WaitForSeconds(first ? 9f : 0.6f); first = false;
                        var bold = Pixels(eye, look, W, H);
                        var keep = Y.ink; Y.ink = Vector4.zero; rig.Refresh(); yield return null; yield return null;
                        var plain = Pixels(eye, look, W, H);
                        Y.ink = keep; rig.Refresh(); yield return null; yield return null;
                        cam.transform.SetPositionAndRotation(eye, look);
                        for (int f = 0; f < nf; f++)
                        {
                            float y0 = f == 0 ? 0 : 4f + (f - 1) * 3.2f, y1 = y0 + (f == 0 ? 4f : 3.2f); int seen = 0, dark = 0;
                            for (int k = 0; k < 60000; k++)
                            {
                                var q = fp + b.Side * Mathf.Lerp(-b.W / 2 + 0.4f, b.W / 2 - 0.4f, (float)rnd.NextDouble());
                                var vp = cam.WorldToViewportPoint(PlanDoc.World(q.x, q.y, b.z + Mathf.Lerp(y0 + 0.04f, y1 - 0.04f, (float)rnd.NextDouble())));
                                if (vp.z <= 0 || vp.x < 0 || vp.x >= 1 || vp.y < 0 || vp.y >= 1) continue;
                                int i = Mathf.Min(H - 1, (int)(vp.y * H)) * W + Mathf.Min(W - 1, (int)(vp.x * W)); seen++; if (plain[i].grayscale - bold[i].grayscale > 0.06f) dark++;
                            }
                            if (seen <= got[f]) continue;      // (the shot that shows the most of this floor is the one that counts)
                            got[f] = seen; ink[f] = dark / (float)Mathf.Max(1, seen);
                        }
                    }
                    var parts = new List<string>(); double up = 0; int ups = 0;
                    for (int f = 0; f < nf; f++) { if (got[f] < 6000) { parts.Add($"floor {f}: not in view"); continue; } parts.Add($"floor {f}: {ink[f]:0.0%}"); if (f > 0) { up += ink[f]; ups++; } }
                    Log($"facade {b.id} ({b.style}, {b.floors} floors, {b.W:0} m wide{(built ? "" : marks ? ", marked" : ", not marked (as it was)")}) from {dist:0} m: {string.Join(", ", parts)}");
                    if (!tall && !built && got[0] >= 6000 && ups > 0) { all.TryGetValue((dist, marks), out var a); all[(dist, marks)] = (a.ground + ink[0], a.upper + up / ups, a.n + 1); }
                    if (tall)
                    {
                        double lo = 0, hi = 0; int los = 0, his = 0;
                        for (int f = 5; f < nf; f++) { if (got[f] < 6000) continue; if (f < 10) { lo += ink[f]; los++; } else { hi += ink[f]; his++; } }
                        if (los > 0 && his > 0) { high.TryGetValue((dist, marks), out var a); high[(dist, marks)] = (a.low + lo / los, a.high + hi / his, a.n + 1); }
                    }
                }
            }
            cam.ResetAspect(); _hold = null;
            foreach (var kv in all.OrderBy(k => k.Key.dist).ThenBy(k => k.Key.marks))
            {
                double g = kv.Value.ground / kv.Value.n, u = kv.Value.upper / kv.Value.n;
                // (the upper floors' walls are as much window, frame and ledge as the ground floor's: lines there too, in fair measure)
                if (!kv.Key.marks) Log($"buildings of up to ten floors from {kv.Key.dist:0} m, over {kv.Value.n}, as it was: the ground floors' walls are {g:0.0%} ink lines, the floors above {u:0.0%}");
                else
                {
                    Check(u > 0.4 * g && u > 0.004, $"buildings of up to ten floors from {kv.Key.dist:0} m, over {kv.Value.n}: the ground floors' walls are {g:0.0%} ink lines, the floors above {u:0.0%}");
                    // (they are all whole pieces: the marks must leave them as they were)
                    if (all.TryGetValue((kv.Key.dist, false), out var was)) { double g0 = was.ground / was.n, u0 = was.upper / was.n; Check(Math.Abs(g - g0) < 0.01 && Math.Abs(u - u0) < 0.01, $"and they are as they were ({g0:0.0%} and {u0:0.0%}): the marks are only on the plain pieces"); }
                }
            }
            Town.Town.WallMarks = true;
            foreach (var kv in high.OrderBy(k => k.Key.dist).ThenBy(k => k.Key.marks))
            {
                double lo = kv.Value.low / kv.Value.n, hi = kv.Value.high / kv.Value.n;
                // (what she saw, 2026-12-24: lines only at the bottoms of the tall buildings)
                if (!kv.Key.marks) Log($"tall buildings from {kv.Key.dist:0} m, over {kv.Value.n}, as it was: floors six to ten are {lo:0.0%} ink lines, the floors above the tenth {hi:0.0%}");
                else Check(hi > 0.6 * lo && hi < 1.8 * lo, $"tall buildings from {kv.Key.dist:0} m, over {kv.Value.n}: floors six to ten are {lo:0.0%} ink lines, the floors above the tenth {hi:0.0%} (much the same, not far fewer and not far more)");
            }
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
            public override string ToString() => $"brightness {lum:0.000}, color {sat:0.000}, contrast {sd:0.000}, distance blue {blue:+0.000;-0.000}, {dark:0%} near black, {white:0%} near white, {edges:0.0%} on an edge, {ms:0.0} ms a frame";
        }

        const int PW = 1280, PH = 720;      // (large enough for the ink lines, which are drawn a pixel or two wide at 1080 lines, to show)

        /// <summary>What the player's own camera shows (its grade and all), held still, as numbers.</summary>
        static Stat Shot(Vector3 eye, Quaternion look) => Measure(Pixels(eye, look));

        /// <summary>What the player's own camera shows, held still (row 0 at the bottom, as on the screen's own coordinates).</summary>
        static Color[] Pixels(Vector3 eye, Quaternion look, int PW = LookTest.PW, int PH = LookTest.PH)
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
