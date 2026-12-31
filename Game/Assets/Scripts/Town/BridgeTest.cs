using System.Collections;
using System.Linq;
using Together.Build;
using Together.Player;
using UnityEngine;

namespace Together.Town
{
    /// <summary>Silent test (-tg-bridgetest): walks and rides onto the island's bridges from the path and off again at the
    /// other end, without ever jumping.</summary>
    public class BridgeTest : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void AheadOfBegin() => Together.GameScene.WhenIn(Begin);
        static void Begin() { if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-bridgetest") >= 0) new GameObject("Bridge test").AddComponent<BridgeTest>(); }
        int _bad;
        void Say(bool ok, string what) { if (!ok) _bad++; Debug.Log("[BridgeTest] " + (ok ? "ok: " : "WRONG: ") + what); }

        static Color Down(Vector2 at, out float spread)
        {
            float z = Physics.Raycast(PlanDoc.World(at.x, at.y, 30), Vector3.down, out var g, 60, ~0, QueryTriggerInteraction.Ignore) ? g.point.y : 0; var go = new GameObject("probe"); var c = go.AddComponent<Camera>(); c.CopyFrom(Camera.main); var rt = new RenderTexture(24, 24, 24); c.targetTexture = rt; c.transform.position = PlanDoc.World(at.x, at.y, z + 2.2f); c.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward); c.fieldOfView = 34;
            c.Render(); RenderTexture.active = rt; var t = new Texture2D(24, 24, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 24, 24), 0, 0); t.Apply(); RenderTexture.active = null; var px = t.GetPixels(); Destroy(rt); Destroy(t); Destroy(go); var m = Color.black; foreach (var p in px) m += p; m /= px.Length; float mg = m.grayscale; spread = Mathf.Sqrt(px.Average(p => (p.grayscale - mg) * (p.grayscale - mg))); return m;
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            while (!Town.Ready) yield return null; yield return new WaitForSeconds(4);
            var me = Media.Radio.LocalPlayer(); Net.NetGame.AutoWalkPaused = true; me.GetComponent<CharacterController>().enabled = true; me.aiDriven = true; var plan = Town.One.Plan;
            var hump = plan.bridges.First(b => b.arch && Mathf.Abs((b.a.y + b.b.y) / 2 - 748) < 2 && Mathf.Abs((b.a.x + b.b.x) / 2 + 312) < 2); var hump2 = plan.bridges.First(b => b.arch && Mathf.Abs(b.a.y - b.b.y) < 1 && Mathf.Abs(b.a.y - 890) < 2);
            var ways = new (string name, Vector2 a, Vector2 b)[] { ("a canal bridge", hump.a - (hump.b - hump.a).normalized * 3, hump.b + (hump.b - hump.a).normalized * 3), ("another, across the water", hump2.a - (hump2.b - hump2.a).normalized * 1.6f, hump2.b + (hump2.b - hump2.a).normalized * 1.2f),
                ("onto the long bridge and over its arch", new Vector2(-364, 1190), new Vector2(-490, 1190)), ("off the long bridge into town", new Vector2(-700, 1190), new Vector2(-762, 1190)), ("onto the south bridge", new Vector2(-382, 700), new Vector2(-420, 700)), ("off the south bridge", new Vector2(-700, 700), new Vector2(-736, 700)), ("the channel bridge, on", new Vector2(-497, -18), new Vector2(-530, -18)), ("the channel bridge, off", new Vector2(-606, -18), new Vector2(-641, -18)) };
            foreach (var q in Placed.All.Values) if (q != null && ways.Any(w => { var m = PlanDoc.Plan(q.transform.position); var d = (w.b - w.a).normalized; float l = Vector2.Dot(m - w.a, d); return l > -3 && l < (w.b - w.a).magnitude + 3 && Mathf.Abs(Vector2.Dot(m - w.a, new Vector2(-d.y, d.x))) < 2; })) { Debug.Log($"[BridgeTest] left standing on a bridge: {q.catalogueId} at {PlanDoc.Plan(q.transform.position)}; stepped aside for the test"); foreach (var c in q.GetComponentsInChildren<Collider>()) c.enabled = false; }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-quick") < 0) foreach (var how in new[] { "on foot", "bicycle", "bike_kids", "skateboard" })
                foreach (var (name, a, b) in ways)
                {
                    float za = Town.One.Land.At(a); me.Warp(PlanDoc.World(a.x, a.y, Mathf.Max(za, TownPlan.Street) + 0.12f)); yield return new WaitForSeconds(0.7f);
                    var d = PlanDoc.World(b.x, b.y, 0) - PlanDoc.World(a.x, a.y, 0); float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, len = d.magnitude; me.SetLook(yaw, 0); Ride ride = null;
                    if (how != "on foot")
                    {
                        string key = HouseLayout.NewKey(); var at = me.transform.position; HouseLayout.Apply(new HouseLayout.State { key = key, id = how, present = true, pos = at, rot = Quaternion.identity }, true); yield return null; ride = Ride.ByKey(key);
                        ride.transform.rotation = Quaternion.Euler(0, yaw - ride.HeadingNow, 0); HouseLayout.Apply(new HouseLayout.State { key = key, id = how, present = true, pos = at, rot = ride.transform.rotation }, true); me.Warp(at + Quaternion.Euler(0, yaw, 0) * Vector3.left * 0.8f + Vector3.up * 0.05f); yield return null; ride.Use(me); me.SetLook(yaw, 0); if (!me.Steering) { Say(false, $"{how}: couldn't get on"); continue; }
                    }
                    var from = me.transform.position; float t0 = Time.time, gone = 0, still = 0, high = -9, last = 0, jolt = 0, y = from.y; string where = "";
                    while (Time.time - t0 < len / 1.2f + 6 && gone < len)
                    {
                        // (kept on the middle line, as a person would)
                        var off = Vector3.Cross(Vector3.up, d.normalized); float side = Vector3.Dot(me.transform.position - PlanDoc.World(a.x, a.y, 0), off); me.SetLook(yaw - Mathf.Clamp(side * 14f, -18, 18), 0); me.aiMove = new Vector3(0, 0, how == "on foot" ? 3.4f : 99f); yield return null;
                        gone = Vector3.Dot(me.transform.position - PlanDoc.World(a.x, a.y, 0), d.normalized); high = Mathf.Max(high, me.transform.position.y); jolt = Mathf.Max(jolt, Mathf.Abs(me.transform.position.y - y)); y = me.transform.position.y;
                        if (gone > last + 0.05f) { last = gone; still = 0; } else still += Time.deltaTime; if (still > 2.5f) { var p = PlanDoc.Plan(me.transform.position); Physics.Raycast(me.transform.position + Vector3.up * 0.1f, d.normalized, out var ah, 1.5f, ~0, QueryTriggerInteraction.Ignore); where = $", stopped at {p.x:0.0},{p.y:0.0} height {me.transform.position.y:0.00} by {ah.collider?.name} {ah.distance:0.00} m ahead"; break; }
                    }
                    me.aiMove = Vector3.zero; Say(gone >= len - 0.3f, $"{how}, {name}: {gone:0.0} of {len:0.0} m in {Time.time - t0:0.0} s, up to {high - TownPlan.Street:0.00} m{where}"); if (ride != null) { string key = ride.placed.key; me.GetOff(); yield return null; HouseLayout.Apply(new HouseLayout.State { key = key, id = how, present = false }, true); }
                    yield return new WaitForSeconds(0.2f);
                }
            if (!Town.Blind)
            {
                // the grass on both sides of the street's edge: the same colour, measured straight down
                var h = StreetBuilder.LastLand.ext; float worst = 0; int pairs = 0; string said = "";
                for (int i = 0; i < 40; i++)
                {
                    float u = (i % 10 + 0.5f) / 10; int e = i / 10; var edge = e == 0 ? new Vector2(Mathf.Lerp(h.x0, h.x1, u), h.y0) : e == 1 ? new Vector2(Mathf.Lerp(h.x0, h.x1, u), h.y1) : e == 2 ? new Vector2(h.x0, Mathf.Lerp(h.y0, h.y1, u)) : new Vector2(h.x1, Mathf.Lerp(h.y0, h.y1, u)); var outw = e == 0 ? Vector2.down : e == 1 ? Vector2.up : e == 2 ? Vector2.left : Vector2.right;
                    Color a = Down(edge - outw * 1.6f, out float va), b = Down(edge + outw * 1.6f, out float vb); bool Green(Color c) => c.g > c.r * 1.02f && c.g > c.b * 1.3f; if (i % 7 == 0) Debug.Log($"[BridgeTest] at {edge}: {ColorUtility.ToHtmlStringRGB(a)} spread {va:0.000} inside, {ColorUtility.ToHtmlStringRGB(b)} spread {vb:0.000} outside"); if (!Green(a) || !Green(b) || va > 0.08f || vb > 0.08f) continue; pairs++; float off = Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b)); if (off > worst) { worst = off; said = $"{ColorUtility.ToHtmlStringRGB(a)} inside, {ColorUtility.ToHtmlStringRGB(b)} outside at {edge}"; }
                }
                Say(pairs > 3 && worst < 0.045f, $"the lawn is one lawn across the street's edge: {pairs} places measured, furthest apart {worst * 255:0} of 255 ({said})");
            }
            Debug.Log("[BridgeTest] done: " + (_bad == 0 ? "everything as it should be" : _bad + " wrong"));
        }
    }
}
