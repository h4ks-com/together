using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.Animals
{
    /// <summary>-tg-flocktest: the birds in the sky. That every kind has flocks and shapes; that no bird ever comes lower
    /// than the height its flock keeps clear of roofs and trees, or into anything solid near the house; how fast they go;
    /// that the shared clock can wrap without a bird jumping; that they part round a body; who is about by day, at dusk
    /// and by night; and a sum of where every bird is at two set moments (the same in every game). Silent; nothing saved.</summary>
    public class FlockTest : MonoBehaviour
    {
        public static bool Asked() => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-flocktest") >= 0;
        int _bad;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[FlockTest] {(ok ? "ok" : "WRONG")}: {s}"); }
        static float Ground(Vector3 w) { var m = PlanDoc.Plan(w); return Mathf.Max(Together.Town.TownLand.Bare(m), Together.Town.TownPlan.Sea); }

        IEnumerator Start()
        {
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 240f && (Flocks.One == null || !Flocks.One.Laid)) yield return null;
            var fl = Flocks.One;
            if (fl == null || !fl.Laid) { Say(false, "the flocks were never laid out"); Debug.Log("[FlockTest] done: 1 wrong"); yield break; }
            yield return new WaitForSeconds(2f);
            var me = Media.Radio.LocalPlayer(); var home = me != null ? me.transform.position : Vector3.zero;

            // ---- every kind has flocks
            var by = Flocks.Kinds.ToDictionary(k => k.id, k => fl.All.Count(f => f.kind == k));
            Say(by.Values.All(n => n > 0), "flocks of every kind: " + string.Join(", ", by.Select(kv => kv.Value + " " + kv.Key)) + $" ({fl.All.Sum(f => f.count)} birds in all)");

            // ---- every kind has its shapes
            var shapes = new List<string>(); bool shaped = true;
            foreach (var k in Flocks.Kinds)
            {
                for (int i = 0; i < 40 && !k.Made; i++) { fl.MakeNext(k); yield return null; }
                var near = fl.ShapeOf(k, 4, false); var far = fl.ShapeOf(k, 4, true); var glide = fl.ShapeOf(k, 0, false); var up = fl.ShapeOf(k, 4, false); var down = fl.ShapeOf(k, 10, false);
                bool ok = k.Made && near != null && far != null && near.vertexCount > 200 && far.triangles.Length / 3 >= 16 && near.colors.Length == near.vertexCount && glide != null
                    && up.bounds.max.y - glide.bounds.max.y > 0.1f * glide.bounds.size.x && down.bounds.size.x > glide.bounds.size.x * 0.75f && up.bounds.size.x < glide.bounds.size.x * 0.75f
                    && glide.bounds.size.y < glide.bounds.size.z * 1.1f;      // (wings up are narrower across and taller; and nobody flies standing up: a goose's neck is out in front)
                if (!ok) shaped = false;
                shapes.Add($"{k.id} {(near != null ? near.vertexCount : 0)} points, {(glide != null ? glide.bounds.size.x : 0):0.00} m across, {(glide != null ? glide.bounds.size.z : 0):0.00} long, {(glide != null ? glide.bounds.size.y : 0):0.00} high{(ok ? "" : $" (WRONG: made {k.Made}, far {(far != null ? far.triangles.Length / 3 : 0)} faces, colors {(near != null ? near.colors.Length : 0)}, top gliding {glide?.bounds.max.y:0.00} up {up?.bounds.max.y:0.00}, bottom gliding {glide?.bounds.min.y:0.00} down {down?.bounds.min.y:0.00})")}");
            }
            Say(shaped, "the shape of each, flying (wings up, wings down and gliding all different): " + string.Join("; ", shapes));

            // ---- never lower than the height it keeps clear; never in anything solid near the house; how fast
            var rnd = new System.Random(5); float worst = 99f, worstDart = 99f, lowGoose = 999f; string worstOf = "", inside = ""; int solid = 0, looked = 0;
            var speeds = new Dictionary<string, List<float>>();
            foreach (var f in fl.All)
            {
                if (!speeds.TryGetValue(f.kind.id, out var sp)) speeds[f.kind.id] = sp = new List<float>();
                bool nearHome = (f.at - new Vector3(home.x, 0, home.z)).magnitude < 420f;
                for (int n = 0; n < 40; n++)
                {
                    float t = (float)rnd.NextDouble() * 2048f;
                    for (int i = 0; i < f.count; i += Mathf.Max(1, f.count / 25))
                    {
                        var p = Flocks.Where(f, i, t);
                        if (f.kind.shape == "dart") worstDart = Mathf.Min(worstDart, p.y - Ground(p));
                        else if (f.kind.shape == "vee") { if (p.y - Ground(p) < lowGoose) lowGoose = p.y - Ground(p); }
                        else if (p.y - f.y < worst) { worst = p.y - f.y; worstOf = f.kind.id + " " + f.where; }
                        if (n < 6) sp.Add((Flocks.Where(f, i, t + 0.05f) - p).magnitude / 0.05f);
                        if (nearHome) { looked++; if (Physics.CheckSphere(p, 0.25f, ~0, QueryTriggerInteraction.Ignore)) { solid++; if (inside.Length < 200) { var c = Physics.OverlapSphere(p, 0.25f, ~0, QueryTriggerInteraction.Ignore); inside += $" {f.kind.id} in {(c.Length > 0 ? c[0].name : "?")};"; } } }
                    }
                }
            }
            Say(worst >= 0f && worstDart >= 0.4f && lowGoose > 40f && solid == 0, $"over 40 moments of each flock: the lowest any bird came was {worst:0.0} m above the height its flock keeps clear of roofs and trees ({worstOf}); the lowest swallow {worstDart:0.0} m over the ground; the lowest goose {lowGoose:0} m over it; of {looked} places birds were near the house, {solid} were inside something solid{(solid > 0 ? ":" + inside : "")}");
            var fast = new List<string>(); bool paced = true;
            foreach (var k in Flocks.Kinds)
            {
                var sp = speeds[k.id]; sp.Sort(); float mid = sp[sp.Count / 2], top = sp[sp.Count - 1];
                bool ok = mid > k.speed * 0.45f && mid < k.speed * 1.7f && top < k.speed * 3.2f; if (!ok) paced = false;
                fast.Add($"{k.id} {mid:0} m/s (fastest {top:0}){(ok ? "" : " (WRONG: meant " + k.speed.ToString("0") + ")")}");
            }
            Say(paced, "how fast they go, the middle one of each kind: " + string.Join("; ", fast));

            // ---- the clock wraps: nobody jumps
            float jump = 0;
            foreach (var f in fl.All) for (int i = 0; i < f.count; i++) jump = Mathf.Max(jump, (Flocks.Where(f, i, 2048f - 0.002f) - Flocks.Where(f, i, 0.002f)).magnitude);
            Say(jump < 0.25f, $"as the shared clock comes around to nought again, the furthest any bird jumps: {jump:0.00} m");

            // ---- geese keep their V
            {
                var g = fl.All.First(f => f.kind.id == "geese"); float closest = 99f, behind = 99f; float t = 300f;
                Vector3 lead = Flocks.Where(g, 0, t), fwd = (Flocks.Where(g, 0, t + 0.2f) - lead).normalized;
                for (int i = 0; i < g.count; i++) for (int j = i + 1; j < g.count; j++) closest = Mathf.Min(closest, (Flocks.Where(g, i, t) - Flocks.Where(g, j, t)).magnitude);
                for (int i = 1; i < g.count; i++) behind = Mathf.Min(behind, Vector3.Dot(lead - Flocks.Where(g, i, t), fwd));
                Say(closest > 1.5f && behind > 1.5f, $"{g.count} geese: the nearest two are {closest:0.0} m apart, and every one is at least {behind:0.0} m behind the one that leads, {lead.y - Ground(lead):0} m up");
            }

            // ---- they part round a body
            {
                var m = fl.All.First(f => f.kind.id == "murmuration"); float t = 500f, room = Flocks.RoomOf(m.kind), before = 99f, after = 99f;
                var body = Flocks.Where(m, 0, t);
                for (int i = 1; i < m.count; i++) { before = Mathf.Min(before, (Flocks.Where(m, i, t) - body).magnitude); after = Mathf.Min(after, (fl.PartedBy(m, i, t, body) - body).magnitude); }
                Say(after >= room * 0.8f && before < room, $"somebody in the middle of {m.count} starlings: the nearest was {before:0.0} m from them, and goes around at {after:0.0} m (they are given {room:0.0} m)");
            }

            // ---- who is about in which light
            var moods = FindFirstObjectByType<World.MoodController>();
            if (moods == null) Say(false, "no time of day to change");
            else
            {
                Debug.Log($"[FlockTest] the game's time runs at {Time.timeScale:0.00} of real time, {1f / Mathf.Max(1e-4f, Time.smoothDeltaTime):0} frames a second");
                // (the light itself takes a moment to change; then the birds take four seconds to come and go)
                IEnumerator Light(string m) { moods.Set(m); float w = Time.time; while (moods.Current != m && Time.time - w < 12f) { yield return null; if (moods.Current != m) moods.Set(m); } yield return new WaitForSeconds(4.6f); }
                string Who() => string.Join(", ", Flocks.Kinds.Where(k => fl.All.Any(f => f.kind == k && f.Shown)).Select(k => k.id));
                yield return Light("day"); string day = Who(); int nearDay = fl.Near(home + Vector3.up * 30f, 500f).Count; var first = fl.Near(home + Vector3.up * 30f, 2000f).FirstOrDefault();
                yield return Light("dusk"); string dusk = Who(); int nearDusk = fl.Near(home + Vector3.up * 30f, 500f).Count;
                yield return Light("night"); string night = Who();
                moods.Set("day"); yield return new WaitForSeconds(1f);
                Say(day.Contains("starlings") && day.Contains("geese") && !day.Contains("murmuration") && dusk.Contains("murmuration") && dusk.Contains("roost") && !dusk.Contains("pigeons") && night == "",
                    $"by day: {day}; at dusk: {dusk}; by night: {(night == "" ? "nobody" : night)}");
                Say(nearDay > 0 && nearDusk > 0, $"from 30 m over the house: {nearDay} flocks within 500 m by day (the nearest: {(first.flock != null ? first.flock.kind.id + " " + first.flock.where + ", " + first.metres.ToString("0") + " m" : "none")}), {nearDusk} at dusk");
            }

            // ---- drawn: only in a game with a graphics card (-tg-flockdraw, without -nographics)
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-flockdraw") >= 0)
            {
                if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null || Camera.main == null) Say(false, "asked to draw, but this game has no graphics card or no camera");
                else yield return Drawing(fl, me, home);
            }

            // ---- the same in every game: where every bird is at two set moments
            foreach (float t in new[] { 100.25f, 1777.5f })
            {
                double sx = 0, sy = 0, sz = 0;
                foreach (var f in fl.All) for (int i = 0; i < f.count; i++) { var p = Flocks.Where(f, i, t); sx += System.Math.Round(p.x, 1); sy += System.Math.Round(p.y, 1); sz += System.Math.Round(p.z, 1); }
                Debug.Log($"[FlockTest] sum at {t}: {sx:0.0} {sy:0.0} {sz:0.0}");
            }
            Debug.Log($"[FlockTest] done: {_bad} wrong");
        }

        const int PW = 256, PH = 192;
        /// <summary>A picture from this eye, looking this way.</summary>
        static Color[] Shot(Vector3 eye, Quaternion look)
        {
            var cam = Camera.main; var was = cam.targetTexture; var rt = new RenderTexture(PW, PH, 24);
            Vector3 wp = cam.transform.position; Quaternion wr = cam.transform.rotation;
            cam.transform.SetPositionAndRotation(eye, look); cam.targetTexture = rt; cam.Render(); cam.targetTexture = was;
            cam.transform.SetPositionAndRotation(wp, wr);
            RenderTexture.active = rt; var tx = new Texture2D(PW, PH, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, PW, PH), 0, 0); tx.Apply(); RenderTexture.active = null;
            var px = tx.GetPixels(); Destroy(tx); rt.Release(); Destroy(rt);
            return px;
        }
        static int Differ(Color[] a, Color[] b) { int n = 0; for (int i = 0; i < a.Length; i++) if (Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b) > 0.05f) n++; return n; }

        IEnumerator Drawing(Flocks fl, Player.FirstPersonController me, Vector3 home)
        {
            Flocks.DrawAnyway = true; yield return new WaitForSeconds(1f);
            var seen = new List<string>(); bool ok = true; int drawn = 0;
            foreach (string id in new[] { "pigeons", "starlings", "gulls", "geese", "crows", "swallows", "buzzard" })
            {
                var f = fl.All.Where(x => x.kind.id == id && x.Shown).OrderBy(x => (x.at - new Vector3(home.x, 0, home.z)).magnitude).FirstOrDefault();
                if (f == null) { seen.Add(id + ": none about"); ok = false; continue; }
                float back = Mathf.Max(1.2f, f.kind.span * 2.6f); var words = new List<string>();
                foreach (bool real in new[] { true, false })
                {
                    // the same picture twice from one spot just above a bird: with the birds, and with none drawn
                    int birds = 0, none = 0, still = 0;
                    for (int go = 0; go < 5 && (birds < 40 || birds > PW * PH / 2); go++)
                    {
                        fl.Bird(f, go, Flocks.Clock, out var p0, out _, out _);
                        // (its real shape when the eye is taken to be beside it; its far-off shape when the eye is a long way off)
                        Flocks.EyeForTest = real ? p0 + Vector3.down * 2f : p0 + new Vector3(0, -Flocks.NearTo(f.kind) - 60f, 0);
                        float t0 = Time.realtimeSinceStartup; yield return null; while (!f.kind.Made && Time.realtimeSinceStartup - t0 < 10f) yield return null;
                        yield return null;      // (this frame's birds are handed over; a picture taken now has them in it)
                        fl.Bird(f, go, Flocks.Clock, out var pos, out var rot, out _); if (real) drawn = Mathf.Max(drawn, fl.Drawn);
                        var eye = pos + Vector3.up * back; var look = Quaternion.LookRotation(Vector3.down, rot * Vector3.forward);      // (from straight above: all of its wings)
                        var with = Shot(eye, look);
                        Flocks.Hidden = true; yield return null; var without = Shot(eye, look); yield return null; var again = Shot(eye, look); Flocks.Hidden = false;
                        birds = Differ(with, without); none = Differ(without, again); still = none;
                    }
                    bool there = birds > 40 && birds < PW * PH / 2 && still < birds / 4; if (!there) ok = false;
                    words.Add($"{(real ? "real shape" : "far-off shape")} {birds} dots{(there ? "" : $" (WRONG: {still} dots change with no birds at all)")}");
                }
                seen.Add(id + ": " + string.Join(", ", words));
            }
            Flocks.EyeForTest = null;
            Say(ok && drawn > 0, $"drawn ({drawn} birds at once at the most): a picture from just above one bird of each kind (256 by 192 dots), with the birds and with none drawn, differs by: " + string.Join("; ", seen));
            // what they cost, from over the house
            me.Warp(home); yield return new WaitForSeconds(2f); float on = Time.smoothDeltaTime * 1000f; int n = fl.Drawn; Flocks.Hidden = true; yield return new WaitForSeconds(2f); float off = Time.smoothDeltaTime * 1000f; Flocks.Hidden = false;
            Debug.Log($"[FlockTest] at the house a frame takes {on:0.00} ms with {n} birds drawn and {off:0.00} ms with none (a game with no window: a guide only)");
        }
    }
}
