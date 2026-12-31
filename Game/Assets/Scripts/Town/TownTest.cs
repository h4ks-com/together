using System.Collections;
using System.Linq;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.Town
{
    /// <summary>-tg-towntest: the island, silent: it stands up, the ground holds at every place in it, what is drawn and how
    /// long a frame takes, the colours of a small picture as numbers, the sea to swim in and the quay to climb out on.</summary>
    public class TownTest : MonoBehaviour
    {
        int _bad;
        void Say(bool ok, string what) { if (!ok) _bad++; Debug.Log("[TownTest] " + (ok ? "ok: " : "WRONG: ") + what); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void AheadOfBegin() => Together.GameScene.WhenIn(Begin);
        static void Begin() { if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-towntest") >= 0) new GameObject("Town test").AddComponent<TownTest>(); }

        // a small picture's average colours: the top third, the middle, the bottom; and how much is the pink of a broken shader
        static string Look(Vector3 from, Vector3 at, out float pink, out float spread)
        {
            var main = Camera.main; var go = new GameObject("probe"); var c = go.AddComponent<Camera>(); c.CopyFrom(main); var rt = new RenderTexture(160, 90, 24); c.targetTexture = rt; c.transform.position = from; c.transform.LookAt(at); c.farClipPlane = 5000; c.fieldOfView = 65;
            c.Render(); RenderTexture.active = rt; var t = new Texture2D(160, 90, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 160, 90), 0, 0); t.Apply(); RenderTexture.active = null; var px = t.GetPixels(); pink = px.Count(p => p.r > 0.8f && p.b > 0.8f && p.g < 0.25f) / (float)px.Length;
            string s = ""; for (int b = 2; b >= 0; b--) { var m = Color.black; for (int y = b * 30; y < b * 30 + 30; y++) for (int x = 0; x < 160; x++) m += px[y * 160 + x]; m /= 4800f; s += ColorUtility.ToHtmlStringRGB(m) + " "; }
            float mean = px.Average(p => p.grayscale); spread = Mathf.Sqrt(px.Average(p => (p.grayscale - mean) * (p.grayscale - mean))); Destroy(rt); Destroy(t); Destroy(go); return s.Trim();
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; float t0 = Time.realtimeSinceStartup;
            while (!Town.Ready && Time.realtimeSinceStartup - t0 < 120) yield return null;
            Say(Town.Ready, $"the island stands {Time.realtimeSinceStartup - t0:0.0} s after the game's scene is there"); if (!Town.Ready) { Debug.Log("[TownTest] done: wrong"); yield break; }
            var t = Town.One; while (Media.Radio.LocalPlayer() == null || Time.realtimeSinceStartup - t0 < 14) yield return null;
            var me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true; me.GetComponent<CharacterController>().enabled = true; me.aiDriven = true;
            Say(Street.Root.transform.Find("Hills") == null, "the old ring of hills is gone");
            int fell = 0; string worst = ""; foreach (var b in t.Plan.buildings) { float g = t.Land.At(b.Centre + b.Out * (b.D / 2 + 1f)); if (Mathf.Abs(g - b.z) > 0.5f) { fell++; worst = $"{b.id} {b.style} {g - b.z:0.0}"; } }
            Say(fell < t.Plan.buildings.Count / 25, $"doorsteps level with the ground outside, but {fell} of {t.Plan.buildings.Count} ({worst})");
            foreach (var p in t.Plan.places)
            {
                var at = t.Land.On(p.at, 0.4f); bool bridge = p.name.EndsWith("bridge"); if (bridge) at.y = 0.6f;
                me.Warp(at); me.SetLook(30, 0); yield return new WaitForSeconds(0.9f); float fall = me.transform.position.y - at.y; float side = new Vector2(me.transform.position.x - at.x, me.transform.position.z - at.z).magnitude;
                bool ok = fall > (p.name.Contains("pond") ? -2.2f : -1f) && fall < 0.6f && side < 1f; float t1 = Time.realtimeSinceStartup; int f = Time.frameCount; yield return new WaitForSeconds(1.6f); float ms = (Time.realtimeSinceStartup - t1) * 1000 / Mathf.Max(1, Time.frameCount - f);
                string look = ""; float pink = 0, spread = 1; if (!Town.Blind) { var e = me.transform.position + Vector3.up * 2.2f; look = "; " + Look(e, e + new Vector3(0.6f, -0.1f, 0.8f) * 20, out pink, out spread); }
                Say(ok && pink < 0.02f && spread > 0.02f, $"{p.name}: stood {fall:0.00} m, {ms:0.0} ms a frame; {t.Shown()}; {t.things.Shown()}{look}");
            }
            if (!Town.Blind) { foreach (var (n, a, b) in new[] { ("from a balloon over the lagoon", new Vector3(560, 260, -900), new Vector3(900, 0, -1300)), ("from above the clouds", new Vector3(0, 520, 200), new Vector3(700, 0, -1200)), ("from the beach out to sea", t.Land.On(new Vector2(380, 1640), 2), t.Land.On(new Vector2(380, 1640), 1) + new Vector3(-50, 0, 0)) }) { string l = Look(a, b, out float pink, out float spread); Say(pink < 0.01f, $"{n}: {l} (spread {spread:0.00})"); } }
            // the sea
            var shore = new Vector2(600, 1640); while (TownPlan.Shore(shore) < -40) shore.x -= 2; me.Warp(t.Land.On(shore, 2.2f)); yield return new WaitForSeconds(2.5f); Say(me.Swimming, $"swimming in the sea, {-1 - t.Land.At(shore):0.0} m deep"); 
            me.SetLook(90, 0); me.aiMove = new Vector3(0, 0, 3.5f); t0 = Time.time; while (me.Swimming && Time.time - t0 < 40) yield return null; float swam = Time.time - t0; var left = me.transform.position; t0 = Time.time; while (me.transform.position.y < -0.8f && Time.time - t0 < 40) yield return null; me.aiMove = Vector3.zero; { var q = me.transform.position; string up = ""; for (int i = 0; i <= 30; i += 5) up += $" {t.Land.At(PlanDoc.Plan(q + me.transform.forward * i)):0.0}"; Say(!me.Swimming && q.y > -0.9f, $"swam {swam:0.0} s, then walked {Vector3.Distance(left, q):0.0} m in {Time.time - t0:0.0} s up the beach to {q.y:0.0}; ground ahead every 5 m:{up}"); }
            me.Warp(PlanDoc.World(-300, 820, -0.6f)); yield return new WaitForSeconds(2f); bool wet = me.Swimming; me.SetLook(-90, 0); me.aiMove = new Vector3(0, 0, 3); me.aiRise = 1; t0 = Time.time; while ((me.Swimming || me.ClimbingOut) && Time.time - t0 < 12) yield return null; me.aiMove = Vector3.zero; me.aiRise = 0; yield return new WaitForSeconds(0.5f); Say(wet && !me.Swimming && me.transform.position.y > -0.4f, $"into a canal and out over its quay ({me.transform.position.y:0.0})");
            var bench = t.Plan.props.First(p => p.kind == "city_bench_prom" && p.y > 1000); me.Warp(t.Land.On(bench.P + new Vector2(1.2f, 1.2f), 0.3f)); yield return new WaitForSeconds(1.2f);
            var bc = FindObjectsByType<TownThing>(FindObjectsSortMode.None).FirstOrDefault(x => x.p == bench); var col = bc != null ? bc.GetComponentInChildren<Collider>() : null; bool sat = false; if (col != null && Physics.Raycast(bc.transform.position + Vector3.up * 3, Vector3.down, out var hit, 5) && hit.collider.transform.IsChildOf(bc.transform)) sat = me.UseHit(hit); Say(sat && me.Seated, "sat down on a bench in town"); me.StandUp();
            me.Warp(new Vector3(-13, 0.3f, 18)); yield return null; Say(!Water.At(new Vector3(-13, -2.2f, -10), out _, out _), "no sea in our cellar");
            // changing it from the map
            {
                var bm = BuildMode.Instance; string Sum() { double h = 0; foreach (var b in t.Plan.buildings) h += b.x * 1.3 + b.y * 0.7 + b.floors * 11 + b.w * 5 + b.d * 3 + b.wall + b.accent * 2 + b.ang; foreach (var p in t.Plan.props) h += p.x * 0.9 + p.y * 1.1 + p.rot; long m = 0; for (int i = 0; i < t.Land.map.Length; i += 7) m += t.Land.map[i].r + t.Land.map[i].g * 3 + t.Land.map[i].b * 5; return $"{t.Plan.buildings.Count} {t.Plan.props.Count} {h:0.0} {m} {t.Plan.bridges.Count}"; }
                string first = Sum(); var one = t.Plan.buildings.First(b => b.style == TownPlan.Style.canal && b.floors < 6); int fl = one.floors; var sw = System.Diagnostics.Stopwatch.StartNew(); bm.TestTown("tb", one.id, b => b.floors++); long took = sw.ElapsedMilliseconds; yield return null;
                Say(t.Building(one.id).floors == fl + 1, $"a canal house made a story taller, in {took} ms"); var two = t.Plan.buildings.First(b => b.style == TownPlan.Style.old); bm.TestTown("tb", two.id); Say(t.Building(two.id) == null, "a house taken down"); var pr = t.Plan.props.First(p => p.kind == "city_bridge_arch"); bm.TestTown("tp", pr.id); var fn = new TownPlan.Prop { id = TownEdits.NewId(), kind = "city_fountain", x = 300, y = 500 }; TownEdits.Commit(TownEdits.With(fn.id, fn));
                var mid = new Vector2(300, 520); int px = (int)((mid.y - TownPlan.Y0) / TownLand.MapScale.y) * TownLand.MW + (int)((mid.x - TownPlan.X0) / TownLand.MapScale.x); byte r0 = t.Land.map[px].r; TownEdits.Commit(TownEdits.With(new TownPlan.Strip { a = mid - Vector2.right * 8, b = mid + Vector2.right * 8, w = 6, cover = TownPlan.Cover.Flag, top = true })); Say(t.Land.map[px].r > 150 && r0 < 100, $"flagstones laid ({r0} to {t.Land.map[px].r})");
                string changed = Sum(), json = TownEdits.ToJson(TownEdits.Now); var bytes = System.Text.Encoding.UTF8.GetBytes(json); TownEdits.Show(new TownEdits.Doc()); yield return new WaitForSeconds(6); string back = Sum(); Say(back == first, $"all of it put back: {back}" + (back == first ? "" : $" but it was {first}")); if (BuildMode.Active) bm.Toggle(); TownEdits.Heard(bytes); yield return new WaitForSeconds(6); string there = Sum(); Say(there == changed, $"and read from what is sent or saved ({bytes.Length} bytes): {there}" + (there == changed ? "" : $" but it was {changed}"));
                bm.TestTown("tb", one.id, b => b.w++); string was = Sum(); bm.TestStreetUndo(false); bm.TestStreetUndo(false); bm.TestStreetUndo(true); bm.TestStreetUndo(true); yield return new WaitForSeconds(12); string again = Sum(); Say(again == was, $"undone twice and done again twice: {again}" + (again == was ? "" : $" but it was {was}"));
                bm.TestLook(new Vector2(-600, 1030), 1650); yield return new WaitForSeconds(3); int f = Time.frameCount; float t1 = Time.realtimeSinceStartup; yield return new WaitForSeconds(2); Say(BuildMode.Active, $"the whole island on the map: {(Time.realtimeSinceStartup - t1) * 1000 / (Time.frameCount - f):0.0} ms a frame"); bm.Toggle(); TownEdits.Show(new TownEdits.Doc()); yield return new WaitForSeconds(5);
            }
            Debug.Log(_bad == 0 ? "[TownTest] done: everything as it should be" : $"[TownTest] done: {_bad} wrong");
        }
        static class Water { public static bool At(Vector3 p, out float a, out float b) => World.Water.At(p, out a, out b); }
    }
}
