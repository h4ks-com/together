using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Together.Build;
using Together.Net;
using Together.World;

namespace Together.Town
{
    /// <summary>Pictures of the big land for somebody to look at (-tg-landshots "folder"): for each part of it, from a place
    /// that shows it well (tried by the lie of the land: near ground, far ground, the most skyline). Silent, nothing saved
    /// but the pictures.</summary>
    [DefaultExecutionOrder(10000)]
    public class LandShots : MonoBehaviour
    {
        public static string Role() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-landshots"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        Vector3? _hold; Quaternion _look;
        void LateUpdate()
        {
            if (_hold == null) return; var me = Media.Radio.LocalPlayer(); var cam = Camera.main; if (me == null || cam == null) return;
            me.transform.position = _hold.Value - (cam.transform.position - me.transform.position); cam.transform.SetPositionAndRotation(_hold.Value, _look);
        }
        static float Top(float x, float z) => Mathf.Max(BigLand.At(x, z), TownPlan.Sea);

        /// <summary>The best of many places within some way of a spot, a little over the ground, to see the land from.</summary>
        static (Vector3 eye, Vector3 at) Best(Vector3 near, float reach, float lift, System.Random rnd)
        {
            float best = -1e9f; Vector3 eye = near, to = near + Vector3.forward;
            for (int k = 0; k < 70; k++)
            {
                float a = (float)rnd.NextDouble() * 6.2832f, r = Mathf.Sqrt((float)rnd.NextDouble()) * reach; float x = near.x + Mathf.Cos(a) * r, z = near.z + Mathf.Sin(a) * r; var e = new Vector3(x, Top(x, z) + lift, z);
                for (int d = 0; d < 12; d++)
                {
                    float dir = d * Mathf.PI / 6f, score = 0, low = 1e9f, high = -1e9f;
                    for (int f = -2; f <= 2; f++)
                    {
                        float b = dir + f * 0.22f, cx = Mathf.Cos(b), cz = Mathf.Sin(b), up = -9f, seen = 0; int steps = 0;
                        for (float s = 20; s < 5200; s *= 1.16f) { float t = (Top(x + cx * s, z + cz * s) - e.y) / s; if (t > up) { up = t; seen = s; steps++; } }
                        low = Mathf.Min(low, up); high = Mathf.Max(high, up); score += Mathf.Min(up, 0.3f) * 5f + Mathf.Log(seen / 200f) * 0.35f + steps * 0.05f - (up > 0.42f ? 4f : 0f);
                    }
                    score += (high - low) * 6f; if (score > best) { best = score; eye = e; to = e + new Vector3(Mathf.Cos(dir), Mathf.Clamp((high + low) * 0.25f - 0.05f, -0.25f, 0.12f), Mathf.Sin(dir)) * 100f; }
                }
            }
            return (eye, to);
        }

        /// <summary>Where somebody walks along the fronts of houses, near a spot: the place with the most houses down the lane ahead (0: the best, 1: the next one well away from it ...).</summary>
        static bool Street(Vector3 near, float reach, int which, out Vector3 eye, out Vector3 at)
        {
            eye = at = default; Vector2 p = PlanDoc.Plan(near); var all = Town.One.Plan.buildings.Where(b => (b.Centre - p).sqrMagnitude < (reach + 80) * (reach + 80)).ToList(); var found = new List<(float score, Vector2 e, Vector2 a)>();
            float Away(Vector2 q) { float least = 99; foreach (var b in all) { var d = q - b.Centre; float x = Mathf.Abs(Vector2.Dot(d, b.Side)) - b.W / 2, y = Mathf.Abs(Vector2.Dot(d, b.Out)) - b.D / 2; least = Mathf.Min(least, Mathf.Max(x, y)); } return least; }
            foreach (var b in all) if ((b.Centre - p).magnitude < reach) foreach (int side in new[] { -1, 1 }) foreach (float off in new[] { 3.5f, 5.5f })
            {
                var foot = b.Centre + b.Out * (b.D / 2); var e = foot + b.Out * off - b.Side * side * (b.W / 2 + 4); var dir = (b.Side * side - b.Out * 0.12f).normalized; if (Away(e) < 2f) continue; bool clear = true; for (float s = 1; s < 16 && clear; s += 1.5f) if (Away(e + (Vector2)(b.Side * side) * s) < 1.2f) clear = false; if (!clear) continue;
                float score = 0; foreach (var o in all) { var d = o.Centre - e; float m = d.magnitude; if (m > 5 && m < 75 && Vector2.Dot(d / m, dir) > 0.8f) score += 1f / (1 + m / 40f); } found.Add((score, e, e + dir * 24));
            }
            var picked = new List<(float score, Vector2 e, Vector2 a)>(); foreach (var f in found.OrderByDescending(f => f.score)) { if (picked.Any(q => (q.e - f.e).magnitude < 45)) continue; picked.Add(f); if (picked.Count > which) break; } if (picked.Count <= which) return false;
            var g = picked[which]; eye = PlanDoc.World(g.e.x, g.e.y, 0); at = PlanDoc.World(g.a.x, g.a.y, 0); eye.y = Top(eye.x, eye.z) + 1.65f; at.y = Top(at.x, at.z) + 2.6f; return true;
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; string folder = Role(); float t0 = Time.realtimeSinceStartup;
            while (!Town.Ready && Time.realtimeSinceStartup - t0 < 300) yield return null;
            if (!Town.Ready || !Ground.HasBig) { Debug.Log("[LandShots] done: no land"); yield break; }
            System.IO.Directory.CreateDirectory(folder); yield return new WaitForSeconds(5f);
            var me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true; me.aiDriven = true; var cc = me.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false; me.enabled = false;
            Camera.main.transform.SetParent(null, true); DayCycle.TestMinute = Minute(); if (Minute() >= 0) { DayCycle.On = true; FindFirstObjectByType<MoodController>()?.Set("auto"); }      /* (the sky goes by it too) */ { var av = System.Environment.GetCommandLineArgs(); int wi = System.Array.IndexOf(av, "-tg-weather"); if (wi >= 0 && wi + 1 < av.Length && float.TryParse(av[wi + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float wh)) Weather.Hold = wh; } Camera.main.fieldOfView = 60; yield return new WaitForSeconds(3f);
            var rnd = new System.Random(5); var views = new List<(string, Vector3, Vector3)>();
            void See(string name, float u, float v, float reach, float lift) { var (e, a) = Best(new Vector3(u * 1000, 0, -v * 1000), reach, lift, rnd); views.Add((name, e, a)); }
            views.Add(("01_over_your_street_to_the_mountains", new Vector3(-250, 210, -420), new Vector3(4230, 420, 200)));
            views.Add(("02_the_whole_land_from_the_sky", new Vector3(-1700, 3000, 1900), new Vector3(3000, 0, -2600)));
            See("03_the_Downs", 2.21f, 0.76f, 700, 14); See("04_the_Teeth", 4.23f, -0.45f, 1300, 18); See("05_the_High_Moor", 3.17f, 1.6f, 700, 12); See("06_the_Red_Land", 4.59f, 2.18f, 800, 16);
            See("07_the_Singing_Sands", 5.33f, 2.97f, 600, 9); See("08_the_Fen", 2.68f, 3.51f, 600, 9); See("09_the_Great_Wood", 0.83f, 4.41f, 800, 22); See("10_the_Steam", 3.08f, 4.77f, 800, 22); See("11_the_Kiln", 5.22f, 5.0f, 1000, 18); See("12_the_Out_Isles", -1.82f, 1.71f, 700, 26);
            // ---- and from where somebody stands in each kind of country
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-stand") >= 0)
            {
                views.Clear();
                foreach (var (name, kind) in new[] { ("a_farm", BigLand.Kind.farm), ("b_moor", BigLand.Kind.moor), ("c_frost", BigLand.Kind.frost), ("d_canyon", BigLand.Kind.canyon), ("e_dunes", BigLand.Kind.dunes), ("f_savanna", BigLand.Kind.savanna), ("g_jungle", BigLand.Kind.jungle), ("h_wood", BigLand.Kind.wood), ("i_marsh", BigLand.Kind.marsh), ("j_fire", BigLand.Kind.fire) })
                {
                    float best = -1e9f; Vector3 eye = default, to = default; var w = new float[BigLand.Kinds];
                    for (int n = 0; n < 60000; n++)
                    {
                        float x = BigLand.X0 + (float)rnd.NextDouble() * BigLand.Size, z = BigLand.Z0 + (float)rnd.NextDouble() * BigLand.Size; if (BigLand.KindOf(x, z) != kind) continue; BigLand.Shares(x, z, w); if (w[(int)kind] < 0.9f || BigLand.At(x, z) < TownPlan.Sea + 0.4f || BigLand.RiverOut(x, z) < 1f) continue;
                        float score = 0; int many = 0; var e = new Vector3(x, BigLand.At(x, z) + 1.65f, z); Vector3 sum = Vector3.zero; bool close = false; foreach (var (it, sp) in Flora.Near(e, 45f)) { var d = it.at - e; d.y = 0; float m = d.magnitude; if (m < 3.5f) close = true; if (m > 5f) { many++; sum += d.normalized; } } if (close) continue;
                        score = Mathf.Min(many, 26) + sum.magnitude * 0.6f; if (score > best) { best = score; eye = e; var dir = sum.sqrMagnitude > 0.1f ? sum.normalized : Vector3.forward; to = e + dir * 20f; to.y = Mathf.Lerp(e.y, BigLand.At(to.x, to.z) + 2.4f, 0.8f); }
                    }
                    if (best > -1e8f) views.Add((name, eye, to));
                }
                var done = new HashSet<string>(); if (Crossings.One != null) foreach (var c in Crossings.One.All) if (done.Add(c.kind)) { var d = (c.b - c.a).normalized; var side = Vector3.Cross(d, Vector3.up); var mid = (c.a + c.b) / 2; float far = Mathf.Max(7f, (c.b - c.a).magnitude * 0.7f); var e = c.a - d * far * 0.5f + side * far * 0.7f; e.y = Mathf.Max(Top(e.x, e.z) + 1.7f, mid.y + 1.4f); views.Add(("k_bridge_" + c.kind, e, mid)); }
            }
            // ---- or from places asked for: -tg-views "name x h z x h z; ..." (h: over the ground; from where, and what to look at),
            //      "name @near x z reach lift" (the best place to see the land from within reach of there),
            //      or in a house: "name @house x y h x y h" (in the house's own measures, h over its ground floor)
            { var av = System.Environment.GetCommandLineArgs(); int wi = System.Array.IndexOf(av, "-tg-views"); if (wi >= 0 && wi + 1 < av.Length) { views.Clear(); foreach (var line in av[wi + 1].Split(';')) { var w = line.Trim().Split(' '); if (w.Length < 5) continue; if (w.Length > 7 && w[1] == "@at") { float S(int i) => float.Parse(w[i], System.Globalization.CultureInfo.InvariantCulture); views.Add((w[0], new Vector3(S(2), S(3), S(4)), new Vector3(S(5), S(6), S(7)))); continue; } if (w.Length > 7 && w[1] == "@sea") { float S(int i) => float.Parse(w[i], System.Globalization.CultureInfo.InvariantCulture); while (!SeaTown.There) yield return null; views.Add((w[0], SeaTown.At + new Vector3(S(2), S(3), S(4)), SeaTown.At + new Vector3(S(5), S(6), S(7)))); continue; } if (w.Length > 7 && w[1] == "@sky") { float S(int i) => float.Parse(w[i], System.Globalization.CultureInfo.InvariantCulture); while (!SkyTown.There) yield return null; views.Add((w[0], SkyTown.At + new Vector3(S(2), S(3), S(4)), SkyTown.At + new Vector3(S(5), S(6), S(7)))); continue; } if (w.Length > 4 && w[1] == "@street") { float S(int i) => float.Parse(w[i], System.Globalization.CultureInfo.InvariantCulture); while (Town.One == null || Town.One.Plan == null) yield return null; if (Street(new Vector3(S(2), 0, S(3)), S(4), w.Length > 5 ? (int)S(5) : 0, out var se, out var sa)) views.Add((w[0], se, sa)); else Debug.Log("[LandShots] no street there: " + w[0]); continue; } if (w.Length > 5 && w[1] == "@near") { float S(int i) => float.Parse(w[i], System.Globalization.CultureInfo.InvariantCulture); var (be, ba) = Best(new Vector3(S(2), 0, S(3)), S(4), S(5), rnd); views.Add((w[0], be, ba)); continue; } if (w.Length > 7 && w[1][0] == '@') { var hb = Town.One.Building(w[1].Substring(1)); if (hb == null) { Debug.Log("[LandShots] no house " + w[1]); continue; } float M(int i) => float.Parse(w[i], System.Globalization.CultureInfo.InvariantCulture); Vector3 In(int i) => Opened.Frame(hb).MultiplyPoint3x4(PlanDoc.World(M(i), M(i + 1), M(i + 2))); views.Add((w[0], In(2), In(5))); continue; } float N(int i) => float.Parse(w[i], System.Globalization.CultureInfo.InvariantCulture); Vector3 A(int i) => new Vector3(N(i), Top(N(i), N(i + 2)) + N(i + 1), N(i + 2)); views.Add((w[0], A(1), A(4))); } } }
            foreach (var (name, eye, at) in views)
            {
                // (a name with ~44 in it: at that minute of the hour; with ^ in it: in the light before the richer one)
                int mi = name.IndexOf('~'); if (mi >= 0 && float.TryParse(new string(name.Substring(mi + 1).TakeWhile(c => char.IsDigit(c) || c == '.').ToArray()), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float minute)) { DayCycle.TestMinute = minute; DayCycle.On = true; FindFirstObjectByType<MoodController>()?.Set("auto"); }
                float share = name.Contains('^') ? 0f : 1f; if (Looks.Rich != share) { Looks.SetRich(share); LookRig.Instance?.Refresh(); }
                _hold = eye; _look = Quaternion.LookRotation(at - eye); yield return new WaitForSeconds(3f); float s0 = Time.realtimeSinceStartup; int calm = 0; string was = null;
                while (calm < 3 && Time.realtimeSinceStartup - s0 < 25f) { yield return new WaitForSeconds(0.7f); string now = Ground.Shown() + (Forest.One != null ? "; " + Forest.One.Shown() : "") + (Meadow.One != null ? "; " + Meadow.One.Shown() : ""); calm = now == was ? calm + 1 : 0; was = now; }
                if (SeaTown.There && SeaTown.Away(eye) < 400f) { float s1 = Time.realtimeSinceStartup; while (!SeaTown.Up && Time.realtimeSinceStartup - s1 < 60f) yield return null; yield return new WaitForSeconds(2f); Debug.Log($"[LandShots] the sea town: {SeaTown.Drawn} drawn in {SeaTown.Goes} goes, {SeaTown.Corners / 1000000f:0.0} million triangles; its water {SeaTown.Shown:0.00}"); }
                if (SkyTown.There && Vector3.Distance(eye, SkyTown.Middle) < 1500f) { float s1 = Time.realtimeSinceStartup; while (!SkyTown.Up && Time.realtimeSinceStartup - s1 < 60f) yield return null; yield return new WaitForSeconds(1f); }      // (the sky town comes when somebody is near)
                var cam = Camera.main; var rt = new RenderTexture(1920, 1080, 24) { antiAliasing = 4 }; yield return new WaitForEndOfFrame(); cam.targetTexture = rt; cam.Render();
                if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-frames") >= 0)
                {
                    // (how long a frame takes to draw from here, the picture card's share with it; then the same without this and that)
                    var one = new Texture2D(1, 1, TextureFormat.RGB24, false); float Cost() { var l = new List<float>(); for (int i = 0; i < 24; i++) { var c = System.Diagnostics.Stopwatch.StartNew(); cam.Render(); RenderTexture.active = rt; one.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); RenderTexture.active = null; l.Add((float)c.Elapsed.TotalMilliseconds); } l.Sort(); return l[l.Count / 2]; }
                    float Without(System.Func<Renderer, bool> which, out int n) { var off = FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled && !r.forceRenderingOff && which(r)).ToList(); n = off.Count; foreach (var r in off) r.forceRenderingOff = true; float ms = Cost(); foreach (var r in off) r.forceRenderingOff = false; return ms; }
                    Cost(); float all = Cost(); bool Thing(Renderer r) => r.GetComponentInParent<Build.Placed>() is Build.Placed p && p.key != null && p.key.StartsWith(Town.Fitted); bool Inside(Renderer r) { for (var t = r.transform; t != null; t = t.parent) if (t.name == "Opened up") return true; return false; }
                    float a1 = Without(Thing, out int n1), a2 = Without(Inside, out int n2), a3 = Without(r => Thing(r) || Inside(r), out _); var sun = FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional && l.enabled); float a4 = 0; if (sun != null) { var was2 = sun.shadows; sun.shadows = LightShadows.None; a4 = Cost(); sun.shadows = was2; }
                    var lamps = FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.type != LightType.Directional).ToList(); foreach (var l in lamps) l.enabled = false; float a5 = Cost(); foreach (var l in lamps) l.enabled = true;
                    Debug.Log($"[LandShots] frames at {name}: {all:0.0} ms; without the {n1} parts of furniture {a1:0.0}; without the {n2} parts of rooms {a2:0.0}; without both {a3:0.0}; without the sun's shadows {a4:0.0}; without the {lamps.Count} lamps {a5:0.0}; rooms of {Town.One.RoomsUp.up} houses, {Town.One.ThingsUp} things");
                    // (by what hangs together in the scene, and by what each is painted with)
                    var by = FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled && !r.forceRenderingOff).GroupBy(r => r.transform.root.name + (Thing(r) ? "/things" : Inside(r) ? "/rooms" : "")).Select(g => (g.Key, l: g.ToList())).ToList(); var told = new List<(float, string)>(); foreach (var g in by.OrderByDescending(g => g.l.Count).Take(26)) { var set = new HashSet<Renderer>(g.l); float ms = Without(r => set.Contains(r), out int n); told.Add((all - ms, $"{g.Key} ({n}) {all - ms:0.0}")); }
                    float none = Without(r => true, out int nAll); Debug.Log($"[LandShots] frames at {name}: with nothing at all {none:0.0} ({nAll} parts); saved by leaving out: {string.Join(", ", told.OrderByDescending(x => x.Item1).Take(9).Select(x => x.Item2))}"); Destroy(one);
                }
                // (and the same with other numbers in the look: -tg-tries "name|contrast=20,sun.dusk=1.1;name|...")
                var tries = System.Environment.GetCommandLineArgs().SkipWhile(a => a != "-tg-tries").Skip(1).Take(1).SelectMany(a => a.Split(';')).Where(a => a.Contains('|')).Select(a => a.Split('|')).ToList(); if (tries.Count == 0) tries.Add(new[] { "", "" });
                foreach (var tr in tries)
                {
                    if (tr[0] != "") { Looks.Try(tr[1]); LookRig.Instance?.Refresh(); yield return new WaitForSeconds(0.6f); yield return new WaitForEndOfFrame(); cam.targetTexture = rt; cam.Render(); }
                    RenderTexture.active = rt; var tx = new Texture2D(1920, 1080, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tx.Apply(); RenderTexture.active = null; cam.targetTexture = null;
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name.Replace('~', '_').Replace('^', '_') + (tr[0] != "" ? "__" + tr[0] : "") + ".jpg"), tx.EncodeToJPG(90)); Destroy(tx);
                }
                Destroy(rt); if (tries[0][0] != "") { Looks.Try(null); LookRig.Instance?.Refresh(); }
                Debug.Log($"[LandShots] {name}: from {eye}; {Lie.Words(PlanDoc.Plan(eye)) ?? "on the island"}; {was}");
            }
            Debug.Log("[LandShots] done");
        }
        static float Minute() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-minute"); return i >= 0 && i + 1 < a.Length && float.TryParse(a[i + 1], out float m) ? m : 24f; }
    }
}
