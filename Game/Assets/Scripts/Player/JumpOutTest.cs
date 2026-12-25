using System.Collections;
using System.Linq;
using Together.Build;
using Together.Fly;
using Together.Net;
using Together.Town;
using UnityEngine;

namespace Together.Player
{
    /// <summary>-tg-jumpouttest: Space gets you out of whatever you are in while it goes: off a bicycle at speed, off the
    /// flying bicycle up in the air, out of a balloon well up, off a tram between stops. Each time: out of it, going
    /// its way at its speed, clear of it, and down on the ground in the end. Silent, nothing saved.</summary>
    public class JumpOutTest : MonoBehaviour
    {
        public static string Role() => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-jumpouttest") >= 0 ? "on" : null;
        int _bad; void Say(bool ok, string what) { if (!ok) _bad++; Debug.Log("[JumpOut] " + (ok ? "ok: " : "WRONG: ") + what); }

        /// <summary>After leaving: the first speed across the ground, how high it went, and where it came down.</summary>
        IEnumerator Watch(FirstPersonController me, string what, Vector3 was, System.Func<Vector3, bool> inside)
        {
            var p0 = me.transform.position; float pop = 0; var last = p0; for (int i = 0; i < 3; i++) { yield return null; pop = Mathf.Max(pop, (me.transform.position - last).magnitude / Mathf.Max(Time.deltaTime, 1e-4f)); last = me.transform.position; }
            float w0 = Time.time; yield return new WaitForSeconds(0.2f); var v0 = (me.transform.position - last) / Mathf.Max(Time.time - w0, 1e-4f); v0.y = 0;
            float t = 0, top = p0.y; bool air = me.Airborne, wasIn = false;
            while (t < 40f && (t < 0.3f || me.Airborne || me.Down && t < 8f)) { t += Time.deltaTime; top = Mathf.Max(top, me.transform.position.y); if (t > 0.25f && inside(me.transform.position)) wasIn = true; yield return null; }
            yield return new WaitForSeconds(0.5f);
            var g = Physics.Raycast(me.transform.position + Vector3.up * 0.5f, Vector3.down, out var gh, 3f, ~0, QueryTriggerInteraction.Ignore);
            Say(air && !wasIn && g && v0.magnitude > was.magnitude * 0.6f - 0.3f && v0.magnitude < was.magnitude + 4f && pop < was.magnitude + 12f && me.transform.position.y > FirstPersonController.FallBelow,
                $"{what}: out going {v0.magnitude:0.0} m/s (it went {was.magnitude:0.0}; fastest in a frame at first {pop:0.0}), {top - p0.y:0.0} m up the hop, down {t:0.0} s later on {(g ? gh.collider.name : "nothing")} {(me.LastLanding)}{(wasIn ? ", BACK INSIDE IT" : "")}");
        }

        static void Jump(double by) => Craft.ClockHeard(Craft.Now + by - 0.04);
        static void To(Round r, int stop, double into) { double T = r.route.Period, want = r.route.Arrives(stop) + into, d = (want - r.Clock) % T; if (d < 2) d += T; Jump(d); }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; float t0 = Time.realtimeSinceStartup;
            while ((!Town.Town.Ready || Media.Radio.LocalPlayer() == null) && Time.realtimeSinceStartup - t0 < 180 || Time.realtimeSinceStartup - t0 < 14) yield return null;
            var me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true; me.GetComponent<CharacterController>().enabled = true; me.aiDriven = true;
            var big = StreetDoc.Home;
            var spot = PlanDoc.World((big.x0 + big.x1) / 2, Mathf.Min(big.y0, big.y1) - 4f, 0.05f);
            if (Physics.Raycast(spot + Vector3.up * 4, Vector3.down, out var gh, 9f, ~0, QueryTriggerInteraction.Ignore)) spot = gh.point;
            float heading = 0, far = 0;
            for (int d = 0; d < 360; d += 5) { var dir = Quaternion.Euler(0, d, 0) * Vector3.forward; float run = Physics.SphereCast(spot + Vector3.up * 0.8f, 0.5f, dir, out var rh, 80f, ~0, QueryTriggerInteraction.Ignore) ? rh.distance : 80f; if (run > far) { far = run; heading = d; } }

            // ---- bicycles
            foreach (var id in new[] { "bicycle", "bike_swallow" })
            {
                string key = HouseLayout.NewKey();
                HouseLayout.Apply(new HouseLayout.State { key = key, id = id, present = true, pos = spot, rot = Quaternion.identity }, true); yield return null;
                var ride = Ride.ByKey(key); if (ride == null) { Say(false, id + ": none"); continue; }
                ride.transform.rotation = Quaternion.Euler(0, heading - ride.HeadingNow, 0);
                HouseLayout.Apply(new HouseLayout.State { key = key, id = id, present = true, pos = spot, rot = ride.transform.rotation }, true);
                me.Warp(spot + Quaternion.Euler(0, heading, 0) * Vector3.left); yield return null;
                ride.Use(me); me.SetLook(heading, 0); me.aiMove = new Vector3(0, 0, 99f);
                for (float t = 0; t < 3f; t += Time.deltaTime) { me.SetLook(heading, 0); yield return null; }
                if (ride.kind.fly) { me.aiFly = true; me.aiClimb = 3f; me.aiMove = new Vector3(0, 0, 6f); for (float t = 0; t < 7f; t += Time.deltaTime) { me.SetLook(me.transform.eulerAngles.y + 12f, 0); yield return null; } }
                var was = me.transform.forward * me.RideSpeed; float up = ride.Gap; bool flying = me.Flying;
                me.JumpOffForTest(); me.aiMove = Vector3.zero; me.aiClimb = 0; me.aiFly = false;
                Say(me.Riding == null, $"{id}{(flying ? $" {up:0} m up" : "")}: off it");
                var rb = ride.transform;
                yield return Watch(me, id + (flying ? " in the air" : " going along"), was, p => (p - rb.position).sqrMagnitude < 0.3f * 0.3f);
                if (me.Down) yield return new WaitForSeconds(5f);
            }

            // ---- a balloon, well up
            {
                var bs = PlanDoc.World(big.x0 - 30f, Mathf.Min(big.y0, big.y1) - 30f, 0.2f);
                if (Physics.Raycast(bs + Vector3.up * 30, Vector3.down, out var bh, 60f)) bs = bh.point;
                var b = Balloon.Make("test:balloon", bs + Vector3.up * 0.02f, 30, 1, null);
                me.Warp(bs + new Vector3(2.2f, 0.3f, 0)); yield return new WaitForSeconds(1f);
                b.Use(me); me.aiHelm = Vector3.up; yield return new WaitForSeconds(7f);
                me.aiHelm = new Vector3(1, 0, 0); yield return new WaitForSeconds(4f);
                me.LeaveSpot(); float h = b.Height(); var was = b.Velocity;
                bool out_ = me.JumpOut();
                Say(out_ && me.Aboard == null, $"out of the balloon {h:0} m up");
                var bt = b.transform; float half = Mathf.Max(b.deck.width, b.deck.height) / 2;
                yield return Watch(me, $"balloon {h:0} m up", was, p => { var l = bt.InverseTransformPoint(p); return Mathf.Abs(l.x - b.deck.center.x) < b.deck.width / 2 && Mathf.Abs(l.z - b.deck.center.y) < b.deck.height / 2 && Mathf.Abs(l.y - b.floor) < 1.2f; });
                if (me.Down) yield return new WaitForSeconds(5f);
                Destroy(b.gameObject);
            }

            // ---- a tram between stops
            {
                var tram = Craft.ByKey.Values.OfType<Round>().FirstOrDefault(x => x.Tram);
                if (tram == null) Say(false, "no tram");
                else
                {
                    To(tram, 0, 12); yield return null; yield return null; me.Warp(tram.transform.position + Vector3.up); me.Board(tram, -1);
                    float t1 = Time.time; while ((tram.AtStop >= 0 || tram.Velocity.magnitude < 4f) && Time.time - t1 < 25) yield return null;
                    yield return new WaitForSeconds(1f);
                    var was = tram.Velocity; string no = tram.NotOff();
                    bool out_ = me.JumpOut();
                    Say(out_ && me.Aboard == null, $"off the tram going {was.magnitude:0.0} m/s (getting off the usual way: \"{no}\")");
                    var tt = tram.transform;
                    yield return Watch(me, "tram", was, p => { var l = tt.InverseTransformPoint(p); return Mathf.Abs(l.x - tram.deck.center.x) < tram.deck.width / 2 && Mathf.Abs(l.z - tram.deck.center.y) < tram.deck.height / 2 && Mathf.Abs(l.y - tram.floor) < 1.5f; });
                    var gap = me.transform.position - tt.position; Debug.Log($"[JumpOut] the tram is {new Vector2(gap.x, gap.z).magnitude:0.0} m off by then");
                }
            }
            Debug.Log($"[JumpOut] done: {_bad} wrong");
        }
    }
}
