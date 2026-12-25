using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using Together.World;
using UnityEngine;

namespace Together.Town
{
    /// <summary>-tg-viewtest: what is seen from the street, from the air and from far off. For each view: how every
    /// building and street thing is drawn at each distance, where anything stops being drawn (pop-in), what else is
    /// left out by distance, frame time, and the picture's colour (saturation, brightness, contrast) as numbers. First a
    /// count of everything the world holds, so nothing goes missing. Silent; nothing saved; no window needed.</summary>
    [DefaultExecutionOrder(10000)]
    public class ViewTest : MonoBehaviour
    {
        public static string Role() => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-viewtest") >= 0 ? "on" : null;
        static void Log(string s) => Debug.Log("[View] " + s);
        Vector3? _hold; Quaternion _look;

        void LateUpdate()      // keeps the eye where the view wants it (after everything else has moved it)
        {
            if (_hold == null) return; var me = Media.Radio.LocalPlayer(); var cam = Camera.main; if (me == null || cam == null) return;
            me.transform.position = _hold.Value - (cam.transform.position - me.transform.position); cam.transform.rotation = _look;
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; float t0 = Time.realtimeSinceStartup;
            while (!Town.Ready && Time.realtimeSinceStartup - t0 < 180) yield return null;
            var t = Town.One; if (!Town.Ready || t == null) { Log("done: the island never stood"); yield break; }
            Log($"the island stood {Time.realtimeSinceStartup:0.0} s after the game started");
            Log("far-off pictures, the test T: " + Impostor.SelfTest());
            yield return new WaitForSeconds(6f);
            float ti = Time.realtimeSinceStartup; while (Items.UserItems.Loading > 0 && Time.realtimeSinceStartup - ti < 30f) yield return null;      // (things made from files are counted once they are in)
            var me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true; me.aiDriven = true;
            var cc = me.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false; me.enabled = false;

            // ---- what the world holds (must never shrink)
            Log("holds: " + t.Holds());
            Log($"holds: {Placed.All.Count} placed things, {Door.All.Count} doors, {FindObjectsByType<Renderer>(FindObjectsSortMode.None).Length} renderers, {FindObjectsByType<Light>(FindObjectsSortMode.None).Length} lights, {FindObjectsByType<LODGroup>(FindObjectsSortMode.None).Length} LOD groups");
            Log("holds kinds: " + string.Join(", ", t.Plan.props.GroupBy(p => p.kind).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")));
            // (whose the renderers are, by the top of what they hang from and the next thing down, numbers left off: when the
            // count above changes, this says where)
            static string Owner(Transform x) { var path = new List<string>(); for (; x != null; x = x.parent) path.Add(x.name); path.Reverse(); return path[0] + (path.Count > 2 ? "/" + System.Text.RegularExpressions.Regex.Replace(path[1], @"[\s\d\-_(),.]+$", "") : ""); }
            Log("renderers by owner: " + string.Join(", ", FindObjectsByType<Renderer>(FindObjectsSortMode.None).GroupBy(r => Owner(r.transform)).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}")));

            // ---- the views
            Vector3 W(float x, float y, float z) => PlanDoc.World(x, y, z);
            var centre = W(-600, 1050, 30);
            var views = new List<(string name, Vector3 eye, Vector3 at)>
            {
                ("standing in her street, facing the city", W(13, 30, 1.7f), W(-600, 1050, 40)),
                ("60 m over her street", W(13, 11, 60), centre),
                ("from a balloon over the lagoon", new Vector3(560, 260, -900), new Vector3(900, 0, -1300)),
                ("from above the clouds", new Vector3(0, 520, 200), new Vector3(700, 0, -1200)),
            };
            var bridge = t.Plan.props.FirstOrDefault(p => p.kind == "city_bridge_arch") ?? t.Plan.props.FirstOrDefault(p => p.kind.Contains("bridge"));
            if (bridge != null) { var b = W(bridge.x, bridge.y, 2); var away = (b - centre); away.y = 0; away = away.sqrMagnitude < 1 ? Vector3.right : away.normalized; views.Add(($"a {bridge.kind} from 350 m, 40 m up", b + away * 350 + Vector3.up * 40, b)); }
            var trees = t.Plan.props.Where(p => p.kind.Contains("tree") || p.kind.Contains("palm") || p.kind.Contains("pine") || p.kind.Contains("cypress")).ToList();
            if (trees.Count > 0)
            {
                var best = trees.OrderByDescending(a => trees.Count(c => (a.P - c.P).sqrMagnitude < 3600)).First(); var at = W(best.x, best.y, 5); var away = at - centre; away.y = 0; away = away.sqrMagnitude < 1 ? Vector3.forward : away.normalized;
                views.Add(("the thickest trees from 450 m, 30 m up", at + away * 450 + Vector3.up * 30, at));
            }
            var tall = t.Plan.buildings.Where(b => b.style == TownPlan.Style.tall).ToList();
            if (tall.Count > 0) { var c = W(tall.Average(b => b.x), tall.Average(b => b.y), 40); views.Add(("the towers from 700 m, 150 m up", c + (W(13, 11, 0) - c).normalized.Flat() * 700 + Vector3.up * 150, c)); }

            foreach (var (name, eye, at) in views)
            {
                _hold = eye; _look = Quaternion.LookRotation(at - eye); yield return new WaitForSeconds(2f);
                string was = null, now = t.Census(eye); float s0 = Time.realtimeSinceStartup;
                while (now != was && Time.realtimeSinceStartup - s0 < 14f) { was = now; yield return new WaitForSeconds(2f); now = t.Census(eye); }
                int f0 = Time.frameCount; float f1 = Time.realtimeSinceStartup; yield return new WaitForSeconds(1.5f); float ms = (Time.realtimeSinceStartup - f1) * 1000f / Mathf.Max(1, Time.frameCount - f0);
                var cam = Camera.main; float reach = cam != null ? cam.farClipPlane : 0;
                Log($"== {name}: eye {eye.x:0},{eye.y:0},{eye.z:0}; far clip {reach:0} m; {ms:0.0} ms a frame; {Colour(eye, at)}");
                Log("buildings: " + now); Log("drawn: " + t.Shown());
                float pxPerRad = 1080f / ((cam != null ? cam.fieldOfView : 60) * Mathf.Deg2Rad);      // (on a 1080-line screen)
                foreach (var l in t.things.Census(eye, me.transform.position, reach, pxPerRad).Split('\n')) if (l.Length > 0) Log("things: " + l);
                foreach (var l in Others(eye, reach, t.transform)) Log("other: " + l);
                int px = 0; yield return Pictures(eye, at, n => px = n); Log($"far-off pictures on screen: {px} pixels of {PW * PH}");
            }
            // one of each kind that is often far off, alone: how many pixels its picture covers (it must show)
            foreach (var (kind, away) in new[] { ("street_tree_maple", 55f), ("city_footbridge_span", 50f), ("city_footbridge_span", 90f), ("city_footbridge_span", 250f), ("street_tree_maple", 150f), ("street_tree_maple", 400f), ("city_cypress", 300f), ("city_lamp_prom", 120f), ("city_bridge_arch", 600f) })
            {
                var p = t.Plan.props.Where(q => q.kind == kind).OrderBy(q => (W(q.x, q.y, 0) - me.transform.position).sqrMagnitude).FirstOrDefault(); if (p == null) continue;
                var at = W(p.x, p.y, p.afloat ? p.up : t.Land.At(p.P) + p.up) + Vector3.up * 2; var eye = at + (W(13, 11, 0) - at).Flat() * away + Vector3.up * Mathf.Max(6, away * 0.05f);
                _hold = eye; _look = Quaternion.LookRotation(at - eye); yield return new WaitForSeconds(1.5f);
                var k = t.things.KindOf(kind); bool close = k != null && away < k.Value.nearTo; int px = 0; yield return Pictures(eye, at, n => px = n, true, close);
                Log($"one {kind} from {away:0} m: its {(close ? "close copy" : "picture")} covers {px} pixels{(px < 4 ? " - NOT SHOWING" : "")}");
            }
            _hold = null; Log("done");
        }

        /// <summary>Everything not of the island that its own LOD group leaves out at this distance, by name.</summary>
        static IEnumerable<string> Others(Vector3 eye, float reach, Transform town)
        {
            var cam = Camera.main; float tan = Mathf.Tan((cam != null ? cam.fieldOfView : 60) * 0.5f * Mathf.Deg2Rad);
            var gone = new Dictionary<string, (int n, float near)>();
            foreach (var g in FindObjectsByType<LODGroup>(FindObjectsSortMode.None))
            {
                if (g.transform.IsChildOf(town) || !g.enabled) continue; var lods = g.GetLODs(); if (lods.Length == 0) continue;
                var c = g.transform.TransformPoint(g.localReferencePoint); float d = (c - eye).magnitude; if (d > reach) continue;
                var s = g.transform.lossyScale; float size = g.size * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
                float rel = size / (2f * Mathf.Max(0.01f, d) * tan) * QualitySettings.lodBias;
                if (rel >= lods[lods.Length - 1].screenRelativeTransitionHeight) continue;
                string n = System.Text.RegularExpressions.Regex.Replace(g.name, @"[\s_]*(\(\d+\)|\d+)$", "");
                var was = gone.TryGetValue(n, out var v) ? v : (0, 1e9f); gone[n] = (was.Item1 + 1, Mathf.Min(was.Item2, d));
            }
            return gone.OrderBy(x => x.Value.near).Take(25).Select(x => $"{x.Key}: {x.Value.n} not drawn, nearest {x.Value.near:0} m");
        }

        /// <summary>The picture as numbers: how colourful, how bright, how much contrast (whole, and the lower two thirds).</summary>
        const int PW = 640, PH = 360;
        /// <summary>How many pixels the far-off pictures cover in this view: drawn with them and without (time held still
        /// between, so water and clouds do not count). middle: only the middle fifth of the view.</summary>
        static IEnumerator Pictures(Vector3 eye, Vector3 at, System.Action<int> got, bool middle = false, bool copies = false)
        {
            float was = Time.timeScale; Time.timeScale = 0; yield return null;
            Color32[] Shot()
            {
                var main = Camera.main; var go = new GameObject("picture probe"); var c = go.AddComponent<Camera>(); c.CopyFrom(main);
                var rt = new RenderTexture(PW, PH, 24); c.targetTexture = rt; c.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye)); c.Render();
                RenderTexture.active = rt; var tx = new Texture2D(PW, PH, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, PW, PH), 0, 0); tx.Apply(); RenderTexture.active = null;
                var p = tx.GetPixels32(); Destroy(rt); Destroy(tx); Destroy(go); return p;
            }
            var with = Shot(); if (copies) TownThings.NoCopies = true; else TownThings.NoPictures = true; yield return null; yield return null; var without = Shot(); TownThings.NoPictures = TownThings.NoCopies = false; Time.timeScale = was;
            int n = 0; for (int y = 0; y < PH; y++) for (int x = 0; x < PW; x++)
            {
                if (middle && (x < PW * 0.4f || x > PW * 0.6f || y < PH * 0.3f || y > PH * 0.7f)) continue;
                var a = with[y * PW + x]; var b = without[y * PW + x]; if (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) > 24) n++;
            }
            got(n);
        }
        static string Colour(Vector3 eye, Vector3 at)
        {
            var main = Camera.main; if (main == null) return "no camera"; var go = new GameObject("view probe"); var c = go.AddComponent<Camera>(); c.CopyFrom(main);
            var rt = new RenderTexture(320, 180, 24); c.targetTexture = rt; c.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye)); c.Render();
            RenderTexture.active = rt; var tx = new Texture2D(320, 180, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, 320, 180), 0, 0); tx.Apply(); RenderTexture.active = null;
            var px = tx.GetPixels(); Destroy(rt); Destroy(tx); Destroy(go);
            string Of(IEnumerable<Color> set)
            {
                var a = set.ToArray(); float sat = 0, lum = 0; foreach (var p in a) { Color.RGBToHSV(p, out _, out float s, out float v); sat += s; lum += p.grayscale; }
                sat /= a.Length; lum /= a.Length; float sd = Mathf.Sqrt(a.Average(p => (p.grayscale - lum) * (p.grayscale - lum)));
                return $"color {sat:0.00}, brightness {lum:0.00}, contrast {sd:0.00}";
            }
            return "whole: " + Of(px) + "; lower two thirds: " + Of(px.Take(320 * 120));
        }
    }

    static class V3 { public static Vector3 Flat(this Vector3 v) { v.y = 0; return v.sqrMagnitude < 1e-6f ? Vector3.forward : v.normalized; } }
}
