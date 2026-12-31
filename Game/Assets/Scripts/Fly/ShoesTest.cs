using System.Collections;
using System.Linq;
using Together.Avatars;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.Fly
{
    /// <summary>-tg-shoetest host|guest: the flying and the running shoes, silent. The host wears each, flies, bursts, stops, lands hard,
    /// runs; a guest says what it sees.</summary>
    public class ShoesTest : MonoBehaviour
    {
        public static string Role() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-shoetest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        /// <summary>On the ground in front of the house, where it is tried.</summary>
        public static Vector3 Spot()
        {
            var big = StreetDoc.Home; var spot = PlanDoc.World((big.x0 + big.x1) / 2, Mathf.Min(big.y0, big.y1) - 4f, 0.05f);
            if (Physics.Raycast(spot + Vector3.up * 4, Vector3.down, out var gh, 9f, ~0, QueryTriggerInteraction.Ignore)) spot = gh.point; return spot;
        }
        int _bad; string _role;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[Shoes] {_role} {(ok ? "ok" : "WRONG")}: {s}"); }
        static string Body(AvatarBody b)
        {
            if (b == null || b.Animator == null || !b.Animator.isHuman) return "no body"; Vector3 P(HumanBodyBones x) => b.Animator.GetBoneTransform(x).position;
            var spine = P(HumanBodyBones.Head) - P(HumanBodyBones.Hips); float Ahead(HumanBodyBones h) => Vector3.Dot(P(h) - P(HumanBodyBones.Head), spine.normalized);
            return $"back {Vector3.Angle(spine, Vector3.up):0} degrees from upright, right hand {Ahead(HumanBodyBones.RightHand):0.00} and left {Ahead(HumanBodyBones.LeftHand):0.00} m ahead of the head";
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; _role = Role(); yield return new WaitForSeconds(9f);
            var me = Media.Radio.LocalPlayer(); var net = NetGame.Instance; NetGame.AutoWalkPaused = true; me.GetComponent<CharacterController>().enabled = true; me.aiDriven = true; const string look = "ff8fb8,ffffff|side|❤️⭐|0.7|2.5|1.2";
            if (_role == "guest")
            {
                float until = Time.time + 150f, jerk = 0, best = 0; float foot = 0, uneven = 0, first = Time.time; var pauses = new System.Text.StringBuilder(); bool told = false, off = false, worn = false, ran = false; Vector3 was = Vector3.zero;
                while (Time.time < until)
                {
                    yield return new WaitForEndOfFrame(); var o = net.Others.FirstOrDefault(); if (o == null) continue; var s = Shoes.ByKey(o.shoeKey);
                    if (s == null) { if (worn && !off) { off = true; Say(Shoes.All.All(x => !x.Taken && x.GetComponentInChildren<Renderer>().enabled), "they took them off: the shoes are there to see again"); } continue; }
                    worn = true; float v = (o.transform.position - was).magnitude / Mathf.Max(Time.deltaTime, 1e-4f); was = o.transform.position;
                    if (o.soaring && s.Speed > 45f && s.Speed < 70f) { best = Mathf.Max(best, s.Speed); if (v < s.Speed * 0.4f) { jerk += Time.deltaTime; pauses.Append($" {Time.time - first:0.00}s:{v:0}of{s.Speed:0}"); } }
                    // on foot: how unevenly they come along, frame by frame
                    if (!s.kind.flies && s.Speed > 6f) { foot += Time.deltaTime; if (v < s.Speed * 0.5f || v > s.Speed * 1.8f) uneven += Time.deltaTime; }
                    if (o.soaring && s.Speed > 45f && s.Trail != null && s.Trail.Long > 60f && !told) { told = true; Say(s.Unseen && s.Trail.Look.code == StreakLook.Read(look).code && s.Trail.Stickers > 3, "sees " + s.Report() + "; " + Body(o.body)); }
                    if (!s.kind.flies && s.Speed > 7.5f && !ran) { ran = true; Say(s.Unseen && (o.body == null || o.body.Animator.speed > 1.6f), $"sees them run at {s.Speed:0.0} m/s, legs at {o.body?.Animator.speed:0.0} times"); }
                    if (ran && told && off && foot > 3f) { Say(uneven < foot * 0.08f, $"on foot they come along evenly: {uneven:0.00} s uneven of {foot:0.0} s"); Debug.Log("[Shoes] pauses:" + (pauses.Length > 900 ? pauses.ToString(0, 900) : pauses.ToString())); Say(jerk < 0.35f, $"no jerks in it: {jerk:0.00} s stood still of the fast flight (up to {best:0} m/s)"); yield break; }
                }
                Say(told && ran, $"saw the flight: {told}, the run: {ran}, the taking off: {off}"); yield break;
            }
            float wait = Time.time + 45f; while (net.Others.Count() < 1 && Time.time < wait) yield return null; yield return new WaitForSeconds(2f);
            string had = StreakLook.Mine; StreakLook.Mine = look; var spot = Spot();
            Shoes Stand(string id, out string key)
            {
                me.Warp(spot + Vector3.up * 0.05f); me.SetLook(90, 0); key = HouseLayout.NewKey(); net.SendHandPlace(new HouseLayout.State { key = key, id = id, present = true, pos = spot + Vector3.right * 1.2f, rot = Quaternion.identity }); return null;
            }
            if (_role == "lead")
            {      // a companion (-tg-ai-shoeprobe) puts on a pair and follows: up, hanging still, off fast with turns, a burst, hanging again, and down
                wait = Time.time + 200f; while (!Town.Town.Ready && Time.time < wait) yield return null; spot = Spot(); me.Warp(spot + Vector3.up * 0.05f);
                while (!net.Others.Any(o => o.shoeKey != null) && Time.time < wait) yield return null;
                Say(net.Others.Any(o => o.shoeKey != null), "the companion has her shoes on"); yield return new WaitForSeconds(4f);
                Stand("shoes_comet", out var kl); yield return new WaitForSeconds(1f); var ls = Shoes.ByKey(kl); if (ls == null) { Say(false, "no shoes for the lead"); yield break; }
                ls.Use(me); yield return new WaitForSeconds(3f); Debug.Log("[Shoes] lead: up");
                me.aiFly = true; me.aiClimb = 14f; me.aiMove = Vector3.zero; yield return new WaitForSeconds(5f); me.aiClimb = 0; Debug.Log($"[Shoes] lead: hanging {ls.Gap:0} m up"); yield return new WaitForSeconds(8f);
                foreach (var (v, secs, turn) in new[] { (Shoes.Cruise, 9f, 0f), (Shoes.Cruise, 6f, 90f), (Shoes.Dash, 4f, 0f) })
                {
                    float t0 = Time.time, yaw0 = me.transform.eulerAngles.y; me.aiMove = new Vector3(0, 0, v); Debug.Log($"[Shoes] lead: off at {v:0} m/s");
                    while (Time.time - t0 < secs) { me.SetLook(Mathf.LerpAngle(yaw0, yaw0 + turn, (Time.time - t0) / 1.5f), 0); yield return null; }
                }
                me.aiMove = Vector3.zero; Debug.Log($"[Shoes] lead: hanging again at {me.transform.position}"); yield return new WaitForSeconds(10f);
                Debug.Log("[Shoes] lead: down"); me.aiClimb = -6f; float td = Time.time; while (me.Soaring && Time.time - td < 40f) yield return null; me.aiClimb = 0;
                Debug.Log($"[Shoes] lead: landed at {me.transform.position} after {Time.time - td:0} s"); yield return new WaitForSeconds(20f);
                Debug.Log(_bad == 0 ? "[Shoes] lead done" : $"[Shoes] lead done: {_bad} wrong"); yield break;
            }
            Stand("shoes_comet", out var k1); yield return new WaitForSeconds(1f); var c = Shoes.ByKey(k1);
            if (c == null) { Say(false, "no flying shoes"); yield break; }
            var w1 = Cooking.Wares.Get(Cooking.Wares.Home + "shoes_comet"); var bx = c.placed.Bounds; string word = c.Word(me); c.Use(me); yield return new WaitForSeconds(0.6f);
            Say(me.Feet == c && word == "put on" && c.Unseen && bx.size.y > 0.12f && bx.size.y < 0.25f, $"{w1?.name} at {Cooking.Food.Money(w1?.price ?? 0)}, {bx.size.x:0.00} x {bx.size.z:0.00} m, {bx.size.y:0.00} high; \"{word}\"; {c.Report()}");
            // up, and hanging still
            me.aiFly = true; me.aiClimb = 12f; me.aiMove = Vector3.zero; float y0 = me.transform.position.y; yield return new WaitForSeconds(5f); me.aiClimb = 0; yield return new WaitForSeconds(1.5f);
            var p0 = me.transform.position; yield return new WaitForSeconds(2f); yield return new WaitForEndOfFrame(); Say(me.Soaring && p0.y - y0 > 35f && (me.transform.position - p0).magnitude < 0.15f, $"up {p0.y - y0:0} m in 5 s, then hangs still ({(me.transform.position - p0).magnitude * 100:0} cm in 2 s); {Body(net.MyBody)}");
            // cruising, then bursting away, round in a wide ring
            foreach (float v in new[] { Shoes.Cruise, Shoes.Dash })
            {
                me.aiMove = new Vector3(0, 0, v); float t0 = Time.time, top = 0; while (Time.time - t0 < 6f) { me.SetLook(me.transform.eulerAngles.y + 28f * Time.deltaTime, 0); yield return new WaitForEndOfFrame(); top = Mathf.Max(top, c.Speed); }
                Say(top > v * 0.95f && c.Trail != null && c.Trail.Long > v * 1.6f && c.Trail.Stickers > 3 && c.Unseen, $"asked for {v:0}: {top:0.0} m/s; {c.Report()}; {Body(net.MyBody)}; tipped {net.MyBody?.FlyTilt:0}");
            }
            me.aiMove = Vector3.zero; var s0 = me.transform.position; yield return new WaitForSeconds(2f); Say((me.transform.position - s0).magnitude < 17f && c.Speed < 0.6f, $"lets go at {Shoes.Dash:0} m/s: stops in {(me.transform.position - s0).magnitude:0.0} m");
            // ---- the autopilot (asked for on 2026-12-24): my own flight, hands off the keys, held as it was; and the phone out
            // in flight, level, climbing and diving: the body does not fold up to reach it (her report of the same day)
            {
                string Arm(string when)
                {
                    var b = net.MyBody; if (b == null || b.Animator == null || !b.Animator.isHuman) return null;
                    Vector3 P(HumanBodyBones x) => b.Animator.GetBoneTransform(x).position;
                    var hand = b.HandPosition(true) ?? P(HumanBodyBones.RightHand); Vector3 hips = P(HumanBodyBones.Hips), head = P(HumanBodyBones.Head);
                    var ax = head - hips; float k = Mathf.Clamp01(Vector3.Dot(hand - hips, ax) / ax.sqrMagnitude); float off = (hand - (hips + ax * k)).magnitude, fromHead = (hand - head).magnitude;
                    bool ok = b.rightHand.on && b.BendNow < 2f && b.CrouchNow < 0.02f && off > 0.12f && b.rightHand.miss < 0.1f && fromHead < 0.45f;
                    Say(ok, $"the phone out {when}: in the hand {b.rightHand.on}, bent {b.BendNow:0.0} degrees at the waist, crouched {b.CrouchNow:0.00} m, the hand {off:0.00} m out from the line of the body, {fromHead:0.00} m from the head, {b.rightHand.miss:0.00} m off where it is held; tipped {b.FlyTilt:0}");
                    return when;
                }
                foreach (var (name, climb) in new[] { ("flying level", 0f), ("climbing", 13f), ("diving", -13f) })
                {
                    me.aiFly = true; me.SetLook(90f, 0); me.aiMove = new Vector3(0, 0, 30f); me.aiClimb = climb; yield return new WaitForSeconds(3f);
                    var v0 = (me.transform.position); yield return new WaitForSeconds(0.5f); var vel = (me.transform.position - v0) / 0.5f;
                    bool on = me.AutopilotForTest(true); me.aiMove = Vector3.zero; me.aiClimb = 0;      // (still flown by script: a game with no screen has no mouse, and without one nobody's own keys are read)
                    Together.Player.Hands.PhonePose = Avatars.AvatarBody.PhoneLocal;
                    var a0 = me.transform.position; float ta = Time.time; yield return new WaitForSeconds(3f); yield return new WaitForEndOfFrame();
                    var went = (me.transform.position - a0) / (Time.time - ta);
                    Say(on && me.Autopilot && me.Soaring && Mathf.Abs(went.magnitude - vel.magnitude) < vel.magnitude * 0.12f && Vector3.Angle(went, vel) < (climb == 0 ? 6f : 14f),
                        $"autopilot, {name}: nothing held for 3 s and it goes on at {went.magnitude:0.0} m/s (it had {vel.magnitude:0.0}), {Vector3.Angle(went, vel):0.0} degrees off its way; heading {Together.Player.FirstPersonController.Heading(went)}");
                    if (Arm(name) == null) Debug.Log("[Shoes] (no body here: the arm with the phone is not looked at)");
                    Together.Player.Hands.PhonePose = null;
                    me.AutopilotForTest(false);
                    Say(!me.Autopilot, "the key again: it is mine again");
                }
                me.aiMove = Vector3.zero; me.aiClimb = 0; yield return new WaitForSeconds(2f);
            }
            // into the ground at speed: back over the garden first
            me.Warp(spot + Vector3.up * 45f); me.aiFly = true; yield return null; me.aiDriven = true; float t1 = Time.time; int rings = c.Rings; me.aiClimb = -5f; while (me.Soaring && Time.time - t1 < 40f) yield return null;
            yield return new WaitForSeconds(1f); Say(!me.Soaring && me.transform.position.y - y0 < 3f, $"comes down on their feet in {Time.time - t1 - 1:0} s at {me.transform.position}; {Body(net.MyBody)}");
            // and hard, out of the sky
            me.Warp(spot + Vector3.up * 45f); me.aiFly = true; me.aiClimb = -40f; t1 = Time.time; while (me.Soaring == false && Time.time - t1 < 2f) yield return null; while (me.Soaring && Time.time - t1 < 20f) yield return null; me.aiClimb = 0;
            yield return new WaitForSeconds(0.4f); yield return new WaitForEndOfFrame(); var an = net.MyBody?.Animator; float hand = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.RightHand).position.y - me.transform.position.y : 0, hips = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.Hips).position.y - me.transform.position.y : 0;
            Say(!me.Soaring && !me.Down && me.transform.position.y - y0 < 1f && (an == null || hand < 0.35f), $"hard out of the sky: hand {hand:0.00} m off the ground, hips {hips:0.00}; {Body(net.MyBody)}"); yield return new WaitForSeconds(1f); Say(!me.Down, "and up again: " + Body(net.MyBody));
            yield return new WaitForSeconds(2f); me.ShoesOff(); yield return new WaitForSeconds(1.5f);
            Say(me.Feet == null && !c.Taken && c.GetComponentInChildren<Renderer>().enabled && (HouseLayout.Current(k1).pos - c.transform.position).magnitude < 0.02f, "off again, side by side on the ground");
            // running
            float Plain() => me.RunNow; float before = Plain(); Stand("shoes_swift", out var k2); yield return new WaitForSeconds(1f); var r = Shoes.ByKey(k2); r.Use(me); yield return new WaitForSeconds(0.5f);
            me.Warp(spot + Vector3.up * 0.05f); me.aiMove = new Vector3(0, 0, 99f); float quick = 0, t2 = Time.time; int yaw = 0; while (Time.time - t2 < 7f) { if ((Time.time - t2) % 2.4f < Time.deltaTime) me.SetLook(90 + 180 * (++yaw % 2), 0); yield return new WaitForEndOfFrame(); quick = Mathf.Max(quick, r.Speed); }
            Say(me.Feet == r && Mathf.Abs(quick - before * 2) < 0.5f && r.Unseen, $"runs at {quick:0.0} m/s (without them {before:0.0}); {(net.MyBody != null ? "legs at " + net.MyBody.Animator.speed.ToString("0.0") + " times" : "no body")}; {r.Report()}");
            me.aiMove = Vector3.zero; yield return new WaitForSeconds(1f); me.ShoesOff(); yield return new WaitForSeconds(1f); Say(Mathf.Abs(me.RunNow - before) < 0.01f, "off: back to running as before"); StreakLook.Mine = had;
            Debug.Log(_bad == 0 ? "[Shoes] done: everything right" : $"[Shoes] done: {_bad} wrong"); yield return new WaitForSeconds(6f);
        }
    }
}
