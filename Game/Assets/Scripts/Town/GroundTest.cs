using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.World;
using UnityEngine;

namespace Together.Town
{
    /// <summary>-tg-groundtest: is the ground one ground, with no light through it anywhere? (World/Ground.cs.)
    /// 1. What is stood on is what is drawn: the solid ground against the half-metre heights, all over the island and the street.
    /// 2. No gaps: views from a person's eye, low along the street's old edge, across the canals, from the air and from far
    ///    up, drawn against a background of one plain colour; every pixel whose line of sight meets something solid must
    ///    show something, never the background.
    /// 3. No grass through the paving: where a line of sight meets a road, a gutter, a kerb or a pavement (well inside it),
    ///    the pixel must not be the grass's colour.
    /// 4. How it is drawn from each place (pieces at each level, triangles) and how long that takes a frame.
    /// Silent, nothing saved.</summary>
    public class GroundTest : MonoBehaviour
    {
        public static string Role() => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-groundtest") >= 0 ? "on" : null;
        static int _bad;
        static void Log(string s) => Debug.Log("[GroundTest] " + s);
        static void Say(bool ok, string s) { if (!ok) _bad++; Log((ok ? "RIGHT: " : "WRONG: ") + s); }
        const int PW = 480, PH = 270;

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; float t0 = Time.realtimeSinceStartup;
            while (!Town.Ready && Time.realtimeSinceStartup - t0 < 180) yield return null;
            if (!Town.Ready) { Log("done: the island never stood"); yield break; }
            yield return new WaitForSeconds(6f);
            var me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true; me.aiDriven = true;
            var cc = me.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false; me.enabled = false;
            foreach (var r in me.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            var moods = FindFirstObjectByType<MoodController>(); if (moods != null) { moods.Set("day"); yield return new WaitForSeconds(2.5f); }
            Log($"look {Looks.Now.name}; {Ground.Shown()}");

            // ---- 1. stood on = drawn
            var F = Ground.Field; var rnd = new System.Random(7); float worst = 0; int n = 0, none = 0; Vector3 worstAt = default;
            for (int k = 0; k < 6000; k++)
            {
                var isle = UI.MapPaint.Island; float x = Mathf.Lerp(isle.xMin + 1, isle.xMax - 1, (float)rnd.NextDouble()), z = Mathf.Lerp(isle.yMin + 1, isle.yMax - 1, (float)rnd.NextDouble());      // (the big land: BigLandTest)
                if (k < 1500) { var e = StreetBuilder.LastLand.ext; x = -Mathf.Lerp(e.x0 - 30, e.x1 + 30, (float)rnd.NextDouble()); z = -Mathf.Lerp(e.y0 - 30, e.y1 + 30, (float)rnd.NextDouble()); }
                float want = F.At(x, z);
                if (want < TownPlan.Sea - 6f) continue;
                var hits = Physics.RaycastAll(new Vector3(x, want + 40, z), Vector3.down, 80, ~0, QueryTriggerInteraction.Ignore).Where(h => Ground.Is(h.collider)).OrderBy(h => h.distance).ToList();
                if (hits.Count == 0) { none++; continue; }      // (a hole: a house, a pool, a canal)
                if (!hits[0].collider.name.StartsWith("Ground solid")) continue;
                n++; float off = Mathf.Abs(hits[0].point.y - want); if (off > worst) { worst = off; worstAt = hits[0].point; }
            }
            Say(n > 3000 && worst < 0.006f, $"what is stood on is the ground as drawn: {n} places, furthest apart {worst * 1000:0.0} mm (at {worstAt}); {none} in holes");
            // the street's lawn where the street says it is
            var land = StreetBuilder.LastLand; float lw = 0; int ln = 0;
            for (int k = 0; k < 1500; k++)
            {
                var p = new Vector2(Mathf.Lerp(land.ext.x0 + 10, land.ext.x1 - 10, (float)rnd.NextDouble()), Mathf.Lerp(land.ext.y0 + 10, land.ext.y1 - 10, (float)rnd.NextDouble()));
                if (land.doc.Field(p) < StreetDoc.Walk + 0.1f || Street.PlotAt(p) != null) continue;
                float h = Ground.Height(p); if (float.IsNaN(h)) continue; ln++; lw = Mathf.Max(lw, Mathf.Abs(h - land.Z(p)));
            }
            Say(ln > 200 && lw < 0.003f, $"the street's lawns are where the street has them: {ln} places, out by {lw * 1000:0.0} mm at most");

            // ---- 2 and 3. pictures
            var ext = land.ext; var mid = new Vector2((ext.x0 + ext.x1) / 2, (ext.y0 + ext.y1) / 2);
            var road = land.doc.roads[0]; var (rp, rd) = road.Along(road.Length * 0.4f); var side = new Vector2(-rd.y, rd.x);
            var walkAt = rp + side * (road.Half + 1.2f);
            Vector3 W(Vector2 p, float up) { var g = Ground.Height(p); return PlanDoc.World(p.x, p.y, (float.IsNaN(g) ? 0 : g) + up); }
            var canal = Town.One.Land; Vector2 quay = default; bool haveQuay = false;
            for (int j = 0; j < canal.ny && !haveQuay; j++) for (int i = 1; i < canal.nx && !haveQuay; i++) if (canal.cut[j * canal.nx + i] && !canal.cut[j * canal.nx + i - 1]) { quay = new Vector2(TownPlan.X0 + i * TownLand.C - 3, TownPlan.Y0 + j * TownLand.C + 2); haveQuay = true; }
            var views = new List<(string name, Vector3 eye, Vector3 at)>
            {
                ("standing on the sidewalk, along the road", W(walkAt, 1.6f), W(walkAt + rd * 40, 0.3f)),
                ("standing on the sidewalk, across the road", W(walkAt, 1.6f), W(walkAt - side * 12 + rd * 6, 0)),
                ("crouched on the lawn by the street's old edge (x0)", W(new Vector2(ext.x0 + 2, mid.y), 0.4f), W(new Vector2(ext.x0 - 30, mid.y + 20), 0)),
                ("low along the street's old edge (y0)", W(new Vector2(ext.x0 + 6, ext.y0 + 1), 1.2f), W(new Vector2(ext.x1, ext.y0 - 3), 0)),
                ("low along the street's old edge (y1)", W(new Vector2(ext.x1 - 6, ext.y1 - 1), 1.2f), W(new Vector2(ext.x0, ext.y1 + 3), 0)),
                ("from 30 m over the street", W(mid + new Vector2(-60, -40), 30), W(mid, 0)),
                ("from 120 m over the street", W(mid + new Vector2(-200, -150), 120), W(mid, 0)),
                ("from 400 m, the street and the island", W(mid + new Vector2(-500, -500), 400), W(mid + new Vector2(200, 600), 0)),
                ("from far up over the island", new Vector3(300, 1400, -900), new Vector3(400, 0, -1100)),
            };
            if (haveQuay) { views.Add(("on a quay, along the canal", W(quay, 1.6f), W(quay + new Vector2(2, 40), -1.5f))); views.Add(("over a canal from 50 m", W(quay + new Vector2(-30, -40), 50), W(quay, 0))); }
            var cam = Camera.main; int leaks = 0, through = 0;
            foreach (var (name, eye, at) in views)
            {
                for (int f = 0; f < 3; f++) { cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye)); yield return null; }
                Ground.SettleNow();
                var (l, g, hit, paved, shown) = Look(cam, eye, Quaternion.LookRotation(at - eye));
                leaks += l; through += g;
                Say(l == 0, $"{name}: {l} of {hit} pixels on solid things show the background; {shown}");
                Say(g == 0, $"{name}: {g} of {paved} pixels on paving show grass");
            }
            // ---- 4. what it costs
            var sw = new System.Diagnostics.Stopwatch(); var g0 = Ground.One;
            cam.transform.SetPositionAndRotation(W(walkAt, 1.6f), Quaternion.LookRotation(rd.x == 0 ? Vector3.forward : new Vector3(-rd.x, 0, -rd.y)));
            foreach (var (step, frames, how) in new[] { (0.1f, 300, "running 30 m (6 m a second)"), (0.8f, 120, "flying 96 m (48 m a second)") })
            {
                float worstMs = 0, sumMs = 0; var ms = new List<float>();
                for (int f = 0; f < frames; f++) { var e = cam.transform.position; cam.transform.position = e + cam.transform.forward * step; sw.Restart(); g0.SendMessage("Update"); float t = (float)sw.Elapsed.TotalMilliseconds; ms.Add(t); sumMs += t; worstMs = Mathf.Max(worstMs, t); yield return null; }
                ms.Sort();
                Log($"{how}: the ground's own work {sumMs / frames:0.00} ms a frame on average, {ms[(int)(frames * 0.95f)]:0.00} ms in 95 of 100 frames, at most {worstMs:0.00} ms; {Ground.Shown()}");
            }
            Log("done: " + (_bad == 0 ? "everything as it should be" : _bad + " wrong"));
        }

        static readonly Color Back = new Color(1f, 0f, 1f);
        /// <summary>One view drawn against a plain background: how many pixels whose line of sight meets something solid (with
        /// solid things all round them too) show the background, and how many on paving (well inside it) show grass when only the
        /// ground and the paving are drawn.</summary>
        static (int leak, int grass, int hit, int paved, string shown) Look(Camera cam, Vector3 eye, Quaternion look)
        {
            var was = cam.targetTexture; var flags = cam.clearFlags; var bg = cam.backgroundColor;
            cam.transform.SetPositionAndRotation(eye, look); cam.aspect = PW / (float)PH;
            Color[] Draw()
            {
                var rt = new RenderTexture(PW, PH, 24); float ts = Time.timeScale; Time.timeScale = 0; cam.aspect = PW / (float)PH;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Back;
                cam.targetTexture = rt; cam.Render(); cam.targetTexture = was; cam.clearFlags = flags; cam.backgroundColor = bg; Time.timeScale = ts;
                RenderTexture.active = rt; var tx = new Texture2D(PW, PH, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, PW, PH), 0, 0); tx.Apply(); RenderTexture.active = null;
                var got = tx.GetPixels(); Object.Destroy(rt); Object.Destroy(tx); return got;
            }
            var px = Draw();
            // what each pixel's line of sight meets
            var kind = new byte[PW * PH];      // 0 nothing, 1 solid, 2 paving well inside
            var doc = Street.Doc;
            for (int y = 0; y < PH; y++)
                for (int x = 0; x < PW; x++)
                {
                    var ray = cam.ViewportPointToRay(new Vector3((x + 0.5f) / PW, (y + 0.5f) / PH, 0));
                    if (!Physics.Raycast(ray, out var h, 4000, ~0, QueryTriggerInteraction.Ignore)) continue;
                    // (only the ground and the paving: other things are solid as boxes round them, and a box shows its gaps)
                    bool paving = h.collider.name.StartsWith("Land_") && Street.Root != null && h.collider.transform.IsChildOf(Street.Root.transform);
                    kind[y * PW + x] = Ground.Is(h.collider) || paving ? (byte)1 : (byte)3;
                    if (h.collider.name.StartsWith("Land_") && Street.Root != null && h.collider.transform.IsChildOf(Street.Root.transform))
                    {
                        var p = PlanDoc.Plan(h.point); if (doc.Field(p) < StreetDoc.Walk - 0.35f && h.distance < 150) kind[y * PW + x] = 2;
                    }
                }
            // the background as it came out (the look's grading changes it): the mean where nothing was met
            Color b = Color.clear; int nb = 0; for (int i = 0; i < kind.Length; i++) if (kind[i] == 0) { b += px[i]; nb++; }
            b = nb > 0 ? b / nb : Back;
            int leak = 0, grass = 0, hit = 0, paved = 0; var said = new Dictionary<string, int>(); var green = new List<int>();
            void What(string why, int x, int y)
            {
                var ray = cam.ViewportPointToRay(new Vector3((x + 0.5f) / PW, (y + 0.5f) / PH, 0)); Physics.Raycast(ray, out var h, 4000, ~0, QueryTriggerInteraction.Ignore);
                var c = h.collider; string k = $"{why} on {(c != null ? c.name + " (" + c.GetType().Name + (c.transform.parent != null ? " in " + c.transform.parent.name : "") + ")" : "?")}";
                var pl = PlanDoc.Plan(h.point); string near = "";
                if (doc != null)
                {
                    var props = doc.props.Select(q => (q.kind, d: Vector2.Distance(new Vector2(q.x, q.y), pl))).OrderBy(q => q.d).FirstOrDefault();
                    near = $"; {doc.Field(pl):0.00} m from the road's edge, the ground there {Ground.Height(pl):0.000}" + (props.kind != null ? $", the nearest street thing {props.kind} {props.d:0.0} m off" : "") + $"; shown: {Ground.ShownAt(h.point)}";
                }
                said.TryGetValue(k, out int nn); said[k] = nn + 1; if (nn == 0) Log($"   {k}: first at pixel {x},{y}, {h.distance:0.0} m away, at {h.point}{near}");
            }
            // grass through the paving: counted on the view drawn with nothing but the ground and the paving, so nothing standing
            // in front (a fence, a hedge, a leaf) can be taken for it
            var rest = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled && !Ground.Is(r) && !(r.name.StartsWith("Land_") && Street.Root != null && r.transform.IsChildOf(Street.Root.transform))).ToList();
            foreach (var r in rest) r.enabled = false;
            var pg = Draw(); foreach (var r in rest) r.enabled = true;
            bool Green(Color q) => q.g > q.r * 1.08f && q.g > q.b * 1.25f;
            string C(Color q) => $"({q.r:0.00} {q.g:0.00} {q.b:0.00})";
            for (int y = 1; y < PH - 1; y++)
                for (int x = 1; x < PW - 1; x++)
                {
                    int i = y * PW + x; if (kind[i] == 0 || kind[i] == 3 || kind[i - 1] == 0 || kind[i + 1] == 0 || kind[i - PW] == 0 || kind[i + PW] == 0) continue;
                    hit++; var c = px[i];
                    if (Mathf.Abs(c.r - b.r) + Mathf.Abs(c.g - b.g) + Mathf.Abs(c.b - b.b) < 0.12f && c.g < 0.35f && c.r > 0.5f && c.b > 0.5f) { leak++; What("background", x, y); }
                    if (kind[i] == 2) { paved++; if (Green(pg[i])) { grass++; green.Add(i); What("grass", x, y); } }
                }
            if (green.Count > 0)
            {
                // (and is it the ground? the same again with the ground not drawn either)
                var rs = Ground.One.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToList(); foreach (var r in rest.Concat(rs)) r.enabled = false;
                var bare = Draw(); foreach (var r in rest.Concat(rs)) r.enabled = true;
                foreach (var i in green.Take(6)) Log($"   pixel {i % PW},{i / PW}: {C(pg[i])} with only the ground and the paving drawn, {C(bare[i])} with only the paving");
            }
            foreach (var kv in said.OrderByDescending(q => q.Value)) Log($"   {kv.Value} x {kv.Key}");
            cam.ResetAspect();
            return (leak, grass, hit, paved, Ground.Shown());
        }
    }
}
