using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Together.Build;
using Together.Net;
using Together.World;

namespace Together.Town
{
    /// <summary>The trees, bushes, rocks and meadows of the big land, checked (-tg-floratest): nothing stands in water, on a
    /// road, in a town, on the island's own ground, in the air or over a cliff; each kind keeps to its own country; trunks and
    /// rocks are solid where somebody walks; and what it costs. Silent, nothing saved.</summary>
    public class FloraTest : MonoBehaviour
    {
        public static string Role() => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-floratest") >= 0 ? "on" : null;
        static int _bad; static void Log(string s) => Debug.Log("[FloraTest] " + s);
        static void Say(bool ok, string s) { if (!ok) _bad++; Log((ok ? "RIGHT: " : "WRONG: ") + s); }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; float t0 = Time.realtimeSinceStartup; while (!Town.Ready && Time.realtimeSinceStartup - t0 < 300) yield return null;
            if (!Town.Ready || !Ground.HasBig) { Log("done: WRONG: no big land"); yield break; } while ((!Flora.Ready || Forest.One == null || !Forest.One.Baked) && Time.realtimeSinceStartup - t0 < 300) yield return null;
            Say(Flora.Ready, $"{Flora.Count} stand on the land, placed in {Flora.Took:0} ms; {(Forest.One != null ? Forest.One.Shown() : "")}"); if (!Flora.Ready) { Log("done: WRONG"); yield break; }
            var me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true; me.aiDriven = true; var F = Ground.Field; var rnd = new System.Random(3);
            var by = new Dictionary<int, int>(); int wet = 0, road = 0, town = 0, planted = 0, astray = 0, own = 0, air = 0, cliff = 0, abroad = 0, all = 0; float offMost = 0; var said = new List<string>(); var by2 = new Dictionary<string, int>();
            for (int j = 0; j < Flora.Cells; j++) for (int i = 0; i < Flora.Cells; i++) foreach (var it in Flora.In(i, j))
            {
                by.TryGetValue(it.kind, out int c); by[it.kind] = c + 1; if (rnd.Next(12) != 0) continue; all++; var sp = Flora.All[it.kind]; float x = it.at.x, z = it.at.z, y = BigLand.At(x, z); var k = BigLand.KindOf(x, z); string key = k + ""; by2.TryGetValue(key, out int c2); by2[key] = c2 + 1;
                if (y < TownPlan.Sea + 0.5f || BigLand.RiverAt(x, z, out _, out _, out _) || BigLand.LakeAt(x, z) != null && BigLand.LakeAt(x, z).y > y) wet++; if (it.own > 0) { planted++; var its = TownLays.At(x, z); if (its == null || its.LaneOut(x, z) < 0.05f) { if (++astray < 9) Log($"{sp.id} in the way at {(its != null ? $"{its.name} {x - its.at.x:0.0} {z - its.at.y:0.0}, {its.LaneOut(x, z):0.0} m off its lane" : $"{x:0} {z:0}, no town")}, {BigLand.RoadOut(x, z):0.0} m off the road"); } } else { if (BigLand.RoadOut(x, z) < 0.5f) road++; if (BigLand.TownAt(x, z) != null) town++; } if (BigLand.Own(x, z) > 0.5f) own++;
                float off = Mathf.Abs(y - sp.sink - (it.own > 0 ? 0.05f : 0f) - it.at.y); if (off > 0.05f) air++; offMost = Mathf.Max(offMost, off); if (F.Normal(F.I(x), F.J(z), 3).y < 0.42f) cliff++; if (sp.open[(int)k] <= 0 && sp.thick[(int)k] <= 0) abroad++;
            }
            Say(all > 2000 && wet == 0, $"none stands in water: {wet} of {all}"); Say(astray == 0, $"what the towns planted keeps off lanes and roads: {astray} of {planted} do not"); Say(road == 0, $"none on a road: {road}"); Say(town == 0, $"none in a town: {town}"); Say(own == 0, $"none on the island's own ground: {own}"); Say(air == 0, $"every foot is in the ground: {air} off it, {offMost * 100:0.0} cm at most"); Say(cliff < all / 200, $"none hang on a cliff: {cliff}"); Say(abroad < all / 12, $"each kind keeps to its own country: {abroad} of {all} just over a border");
            Log("by kind: " + string.Join(", ", by.OrderByDescending(q => q.Value).Select(q => $"{q.Value} {Flora.All[q.Key].id.Substring(5)}"))); Log("by country (one in twelve): " + string.Join(", ", by2.OrderByDescending(q => q.Value).Select(q => $"{q.Value} {q.Key}")));
            // ---- the same every time
            // ---- a trunk is solid
            int stopped = 0, tried = 0;
            for (int n = 0; n < 400 && tried < 8; n++)
            {
                var cell = Flora.In(rnd.Next(Flora.Cells), rnd.Next(Flora.Cells)); if (cell.Length == 0) continue; var it = cell[rnd.Next(cell.Length)]; var sp = Flora.All[it.kind]; if (sp.rock || sp.trunk <= 0.1f) continue; tried++;
                var side = Quaternion.Euler(0, rnd.Next(360), 0) * Vector3.forward; var from = it.at + side * 3f; from.y = BigLand.At(from.x, from.z) + 0.2f; me.Warp(from); Ground.FirmNow(from); yield return new WaitForSeconds(0.7f);
                var bite = it.at + Vector3.up * 1.1f; if (Physics.Raycast(bite + side * 2.6f, -side, out var hit, 2.6f, ~0, QueryTriggerInteraction.Ignore) && hit.collider.name == "Wild tree") stopped++; else said.Add($"{sp.id} at {it.at}: {(hit.collider != null ? hit.collider.name : "nothing")}");
            }
            Say(tried >= 6 && stopped >= tried - 1, $"trunks stop you: {stopped} of {tried}{(said.Count > 0 ? "; not: " + string.Join("; ", said.Take(4)) : "")}");
            if (!Town.Blind) yield return AlwaysThere();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-there") >= 0) { Log(_bad == 0 ? "done: everything as it should be" : $"done: {_bad} wrong"); yield break; }
            // ---- what it costs, walking through each kind of wood
            if (!Town.Blind)
            {
                var cc = me.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false; me.enabled = false;
                foreach (var (name, kind) in new[] { ("the Great Wood", BigLand.Kind.wood), ("the jungle", BigLand.Kind.jungle), ("the snow woods", BigLand.Kind.frost), ("the Downs", BigLand.Kind.farm) })
                {
                    Vector3 at = default; int most = -1; for (int n = 0; n < 900; n++) { int i = rnd.Next(Flora.Cells), j = rnd.Next(Flora.Cells); var c = Flora.In(i, j); if (c.Length == 0 || c.Length <= most || BigLand.KindOf(c[0].at.x, c[0].at.z) != kind) continue; most = c.Length; at = c[c.Length / 2].at; } if (most < 0) continue;
                    var cam = Camera.main.transform; cam.SetParent(null, true); float ms = 0; int frames = 0; yield return null; var go = at; for (float s = 0; s < 6f; s += Time.unscaledDeltaTime) { go += Vector3.forward * (Time.unscaledDeltaTime * 5f); var e = new Vector3(go.x, F.At(go.x, go.z) + 1.7f, go.z); me.transform.position = e; cam.SetPositionAndRotation(e, Quaternion.Euler(4, 20, 0)); if (s > 3f) { ms += Time.unscaledDeltaTime * 1000; frames++; } yield return null; }
                    // (drawn for certain, and waited for: a picture as large as a screen, one pixel of it read back)
                    var real = Camera.main; var rt = new RenderTexture(2560, 1440, 24) { antiAliasing = 4 }; var one = new Texture2D(1, 1, TextureFormat.RGB24, false); var drawn = new List<float>(); var clock = new System.Diagnostics.Stopwatch(); var parts = "";
                    // (each part put away in turn)
                    foreach (var (what, off) in new[] { ("all", 0), ("no meadow", 1), ("no woods", 2), ("neither", 3), ("neither, no shadows", 4) })
                    {
                        Meadow.One.enabled = (off & 1) == 0 && off < 4; foreach (Transform c in Meadow.One.transform) if (c.name == "meadow") foreach (var mr in c.GetComponents<MeshRenderer>()) mr.enabled = Meadow.One.enabled;
                        Forest.One.enabled = (off & 2) == 0 && off < 4; foreach (var mr in Forest.One.GetComponentsInChildren<MeshRenderer>(true)) mr.enabled = Forest.One.enabled; var sunny = RenderSettings.sun; var had = sunny != null ? sunny.shadows : LightShadows.None; if (sunny != null && off == 4) sunny.shadows = LightShadows.None; yield return null; yield return null; var l = new List<float>();
                        for (int f = 0; f < 12; f++) { yield return new WaitForEndOfFrame(); clock.Restart(); real.targetTexture = rt; real.Render(); RenderTexture.active = rt; one.ReadPixels(new Rect(9, 9, 1, 1), 0, 0); one.Apply(); RenderTexture.active = null; real.targetTexture = null; if (f > 3) l.Add((float)clock.Elapsed.TotalMilliseconds); }
                        l.Sort(); parts += $"{what} {l[l.Count / 2]:0.0}; "; if (sunny != null) sunny.shadows = had;
                    }
                    // (what else is in the picture: every other group of things put away in turn, and how much of the time is the computer's own)
                    if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-costs") >= 0)
                    {
                        float Draw(int n, out float cpu) { var l = new List<float>(); var o = new List<float>(); for (int f = 0; f < n; f++) { clock.Restart(); real.targetTexture = rt; real.Render(); float a = (float)clock.Elapsed.TotalMilliseconds; RenderTexture.active = rt; one.ReadPixels(new Rect(9, 9, 1, 1), 0, 0); one.Apply(); RenderTexture.active = null; real.targetTexture = null; if (f > 1) { l.Add((float)clock.Elapsed.TotalMilliseconds); o.Add(a); } } l.Sort(); o.Sort(); cpu = o[o.Count / 2]; return l[l.Count / 2]; }
                        foreach (var dir in new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left }) { real.transform.rotation = Quaternion.LookRotation(dir); yield return new WaitForSeconds(1.5f); yield return new WaitForEndOfFrame(); float whole = Draw(8, out float mine); Log($"{name}, looking {dir}: {whole:0.0} ms, {mine:0.0} of them the computer's own; {(FarOff.One != null ? FarOff.One.Shown() : "")}"); }
                        real.transform.rotation = Quaternion.LookRotation(Vector3.forward); yield return new WaitForSeconds(1.5f); yield return new WaitForEndOfFrame(); var groups = new Dictionary<string, List<Renderer>>(); foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) { if (!r.enabled || r.forceRenderingOff) continue; var tr = r.transform; var names = new List<string>(); while (tr != null) { names.Add(tr.name); tr = tr.parent; } names.Reverse(); string key = string.Join("/", names.Take(2)); if (!groups.TryGetValue(key, out var g)) groups[key] = g = new List<Renderer>(); g.Add(r); } if (FarOff.One != null) FarOff.One.enabled = true; float full = Draw(10, out _); var says = new List<(float, string)>();
                        foreach (var g in groups.OrderByDescending(q => q.Value.Count).Take(26)) { foreach (var r in g.Value) if (r != null) r.forceRenderingOff = true; float left = Draw(8, out _); foreach (var r in g.Value) if (r != null) r.forceRenderingOff = false; says.Add((full - left, $"{g.Key} ({g.Value.Count}) {full - left:0.0}")); }
                        Log($"{name}, {full:0.0} ms of which: " + string.Join("; ", says.OrderByDescending(q => q.Item1).Take(10).Select(q => q.Item2)));
                        foreach (var r in groups.SelectMany(q => q.Value)) if (r != null) r.forceRenderingOff = true; Log($"{name}: with no renderer at all {Draw(8, out _):0.0} ms"); foreach (var r in groups.SelectMany(q => q.Value)) if (r != null) r.forceRenderingOff = false;
                        float mask = real.farClipPlane; real.farClipPlane = 600; Log($"{name}: seeing only 600 m {Draw(8, out _):0.0} ms"); real.farClipPlane = mask;
                    }
                    Meadow.One.enabled = Forest.One.enabled = true; foreach (Transform c in Meadow.One.transform) foreach (var mr in c.GetComponents<MeshRenderer>()) mr.enabled = true; foreach (var mr in Forest.One.GetComponentsInChildren<MeshRenderer>(true)) mr.enabled = true; Log($"{name}, in ms: {parts}"); yield return null;
                    for (int f = 0; f < 24; f++) { yield return new WaitForEndOfFrame(); clock.Restart(); real.targetTexture = rt; real.Render(); RenderTexture.active = rt; one.ReadPixels(new Rect(9, 9, 1, 1), 0, 0); one.Apply(); RenderTexture.active = null; real.targetTexture = null; if (f > 5) drawn.Add((float)clock.Elapsed.TotalMilliseconds); }
                    drawn.Sort(); Destroy(rt); Destroy(one); Log($"{name}: a picture of 2560 by 1440 drawn in {drawn[drawn.Count / 2]:0.0} ms (the slowest of 18: {drawn[drawn.Count - 1]:0.0} ms)");
                    Log($"{name}, walking: {ms / Mathf.Max(1, frames):0.0} ms a frame; {Forest.One.Shown()}; {(Meadow.One != null ? Meadow.One.Shown() : "")}");
                }
            }
            Log(_bad == 0 ? "done: everything as it should be" : $"done: {_bad} wrong");
        }

        /// <summary>Flying over the land, the trees and the small things far off are all there at every moment. From each place the same
        /// picture is taken four times: with neither, with only the trees, with only the bushes and rocks, and with both; what
        /// either shows by itself it must show beside the other as well (bushes only where no thick wood stands before them). (The wish of 2026-12-25: "the trees randomly disappear
        /// and reappear": the two shared one table on the graphics card, and whichever was drawn first won.)</summary>
        IEnumerator AlwaysThere()
        {
            var me = Media.Radio.LocalPlayer(); var cc = me.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false; me.enabled = false; var cam = Camera.main; cam.transform.SetParent(null, true);
            var trees = Forest.One.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name == "far trees").ToList(); var small = Forest.One.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name == "far rocks and bushes").ToList();
            const int w = 960, h = 540; var rt = new RenderTexture(w, h, 24); var tx = new Texture2D(w, h, TextureFormat.RGB24, false);
            Color32[] Take(bool a, bool b) { foreach (var r in trees) r.forceRenderingOff = !a; foreach (var r in small) r.forceRenderingOff = !b; cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; tx.ReadPixels(new Rect(0, 0, w, h), 0, 0); RenderTexture.active = null; cam.targetTexture = null; return tx.GetPixels32(); }
            int Apart(Color32[] a, Color32[] b) { int n = 0; for (int i = 0; i < a.Length; i++) if (Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b) > 18) n++; return n; }
            var rnd = new System.Random(12); int places = 0, noTrees = 0, noSmall = 0, flips = 0, still = 0; bool? was = null; var said = new List<string>(); float least = 9, leastSmall = 9;
            for (int leg = 0; leg < 6; leg++)
            {
                Vector3 from = default; for (int n = 0; n < 400; n++) { var c = Flora.In(rnd.Next(Flora.Cells), rnd.Next(Flora.Cells)); if (c.Length > 4) { from = c[0].at; break; } }
                var to = Vector3.zero - from; to.y = 0; to = to.sqrMagnitude < 1 ? Vector3.forward : to.normalized; float up = 35 + leg * 22;      // (toward the middle of the land, lower and higher)
                for (int step = 0; step < 16; step++)
                {
                    var q = from + to * (step * 26f); q.y = Mathf.Max(Ground.Field.At(q.x, q.z), TownPlan.Sea) + up; me.transform.position = q; cam.transform.SetPositionAndRotation(q, Quaternion.LookRotation(to + Vector3.down * 0.22f)); yield return null; yield return null; yield return new WaitForEndOfFrame();
                    var none = Take(false, false); var t = Take(true, false); var b = Take(false, true); var both = Take(true, true); int et = Apart(t, none), eb = Apart(b, none), ht = Apart(both, b), hb = Apart(both, t); if (et < 400) continue; places++;
                    float st = ht / (float)et, sb = eb < 150 || et > w * h / 8 ? 1 : hb / (float)eb; least = Mathf.Min(least, st); leastSmall = Mathf.Min(leastSmall, sb); bool gone = st < 0.6f; if (gone) noTrees++; if (sb < 0.35f) noSmall++; if (was != null && was != gone) flips++; was = gone;
                    if ((gone || sb < 0.35f) && said.Count < 5) said.Add($"({q.x:0}, {q.y:0}, {q.z:0}): trees {ht} of {et} dots, small things {hb} of {eb}");
                    if (!gone) { yield return null; yield return new WaitForEndOfFrame(); if (Apart(Take(true, true), Take(false, true)) < 0.6f * et) still++; }
                }
            }
            foreach (var r in trees) r.forceRenderingOff = false; foreach (var r in small) r.forceRenderingOff = false; Destroy(rt); Destroy(tx);
            Say(places > 30 && noTrees == 0 && noSmall == 0 && still == 0, $"flying over the land, trees and small things are always there: of {places} places the trees were gone at {noTrees}, bushes and rocks at {noSmall}, came or went {flips} times; at the least {least * 100:0}% of the trees' dots and {leastSmall * 100:0}% of the others' were there{(said.Count > 0 ? "; " + string.Join("; ", said) : "")}");
        }
    }
}
