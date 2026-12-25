using System.Collections;
using System.Linq;
using Together.Avatars;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Fly
{
    /// <summary>-tg-planetest host|guest|alone: the plane wings, flown with the keys as a person flies them. Silent, nothing
    /// saved. Standing and jumping twice does not fly; a run-up does; they never beat; level on Forward they hold about
    /// 50 km/h; they bank into a bend; a steep climb costs speed until they stall, drop the nose and fly again; hands off
    /// they glide; a gentle touch-down is on the feet; a drop swings them out by themselves; a dive into the ground is a
    /// hard landing. A guest says what it saw of it.</summary>
    public class PlaneTest : MonoBehaviour
    {
        public static string Role() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-planetest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        int _bad; string _role; FirstPersonController _me;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[PlaneTest] {_role} {(ok ? "ok" : "WRONG")}: {s}"); }

        IEnumerator Hold(float seconds, params string[] keys)
        {
            float until = Time.time + seconds;
            while (Time.time < until) { foreach (var k in keys) Controls.Press(k); yield return null; }
        }
        /// <summary>Holds the keys, turning the view to a heading and a pitch, until `done` or the time is up.</summary>
        IEnumerator Fly(float seconds, float yaw, float pitch, System.Func<bool> done, params string[] keys)
        {
            float until = Time.time + seconds;
            while (Time.time < until && _me.Winging && (done == null || !done())) { _me.SetLook(yaw, pitch); foreach (var k in keys) Controls.Press(k); yield return null; }
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; _role = Role(); yield return new WaitForSeconds(_role == "guest" ? 6f : 10f);
            _me = Media.Radio.LocalPlayer(); var me = _me; var net = NetGame.Instance; NetGame.AutoWalkPaused = true;
            if (_role == "guest")
            {
                float until = Time.time + 200f, lean = 0, widest = 0; bool flew = false, told = false; string seen = "";
                while (Time.time < until && !told)
                {
                    yield return new WaitForEndOfFrame(); var o = net.Others.FirstOrDefault(); if (o == null) continue;
                    var w = Wings.ByKey(o.wingKey);
                    if (w == null) { if (flew) { told = true; Say(lean > 25f && widest > 1.8f, $"saw them fly on the {seen}: wings out {widest:0.00} m tip to tip for their size, banked up to {lean:0} degrees in the bends"); } continue; }
                    seen = w.kind.name;
                    if (o.winging && w.Out >= 1f) { lean = Mathf.Max(lean, Mathf.Abs(w.Bank)); widest = Mathf.Max(widest, w.TipOut / Mathf.Max(w.BodyScale, 0.01f)); if (!flew) { flew = true; Say(w.kind.plane && w.Effort == 0f && w.Flat > 0.5f, "first sight of them flying: " + w.Report() + (o.body != null ? $"; body tipped {o.body.FlyTilt:0} degrees forward" : "; no body")); } }
                }
                Debug.Log(_bad == 0 ? "[PlaneTest] guest done: 0 wrong" : $"[PlaneTest] guest done: {_bad} wrong");
                yield break;
            }
            if (_role == "host") { float wait = Time.time + 45f; while (net.Others.Count() < 1 && Time.time < wait) yield return null; yield return new WaitForSeconds(2f); }
            if (Mouse.current == null) InputSystem.AddDevice<Mouse>();
            me.scripted = true; me.SetThirdPerson(false);
            var big = StreetDoc.Home; var spot = PlanDoc.World((big.x0 + big.x1) / 2, Mathf.Min(big.y0, big.y1) - 4f, 0.05f);
            if (Physics.Raycast(spot + Vector3.up * 4, Vector3.down, out var gh, 9f, ~0, QueryTriggerInteraction.Ignore)) spot = gh.point;
            me.Warp(spot + Vector3.up * 0.05f); me.SetLook(90, 0); yield return new WaitForSeconds(0.5f);

            // ---- on
            string key = HouseLayout.NewKey(); var ware = Cooking.Wares.Get(Cooking.Wares.Home + "wings_plane");
            net.SendHandPlace(new HouseLayout.State { key = key, id = "wings_plane", present = true, pos = spot + Vector3.back * 1.5f, rot = Quaternion.identity }); yield return new WaitForSeconds(0.8f);
            var w0 = Wings.ByKey(key); if (w0 == null || w0.kind == null) { Say(false, "wings_plane can't be worn (no model, or a mark missing)"); Debug.Log($"[PlaneTest] done: {_bad} wrong"); yield break; }
            var wg = w0; var b0 = wg.placed.Bounds; string word = wg.Word(me); wg.Use(me); yield return new WaitForSeconds(1f); yield return new WaitForEndOfFrame();
            float folded = wg.TipOut / Mathf.Max(wg.BodyScale, 0.01f);
            Say(me.Worn == wg && wg.kind.plane && word == "put on" && folded < 0.9f, $"{ware?.name} at {Cooking.Food.Money(ware?.price ?? 0)}, {b0.size.y:0.00} m high on their stand, \"{word}\"; worn and swung down: tips {folded:0.00} m apart for my size; {wg.Report()}");
            float vs = me.PlaneStallNow;

            // ---- standing, jump and jump again: no speed, no flight
            Controls.Press("jump"); yield return new WaitForSeconds(0.25f); Controls.Press("jump"); float t0 = Time.time; bool spread = false; float up = 0;
            while (Time.time - t0 < 2.5f) { if (me.Winging) { spread = true; up = Mathf.Max(up, wg.Gap); } yield return null; }
            Say(spread && !me.Winging && !me.Down && up < 2.5f, $"standing, jump and jump again: they swung out, stalled ({(me.Stalled ? "yes" : "no")}) and I was down again on my feet ({me.LastPlaneLanding}), never more than {up:0.0} m up");

            // ---- a run-up
            me.SetLook(90, 0); yield return Hold(1.3f, "forward", "run"); Controls.Press("jump"); Controls.Press("forward"); Controls.Press("run"); yield return null;
            yield return Hold(0.3f, "forward", "run"); Controls.Press("jump"); Controls.Press("forward"); Controls.Press("run"); yield return null; yield return Hold(0.1f, "forward", "run");
            float v0 = me.PlaneSpeed; bool off = me.Winging;
            yield return Fly(5f, 90, -18, null, "forward", "run");
            float tipMin = 99, tipMax = 0; t0 = Time.time;
            while (Time.time - t0 < 1f && me.Winging) { me.SetLook(90, -18); Controls.Press("forward"); Controls.Press("run"); yield return new WaitForEndOfFrame(); float tp = wg.TipOut; tipMin = Mathf.Min(tipMin, tp); tipMax = Mathf.Max(tipMax, tp); }
            var body = net.MyBody;
            Say(off && me.Winging && !me.Stalled && wg.Gap > 8f && me.PlaneSpeed > vs, $"a run-up, jump and jump again: off at {v0:0.0} m/s (they stall under {vs:0.0}); six seconds of full power, nose up: {wg.Gap:0} m up at {me.PlaneSpeed:0.0} m/s, climbing {me.PlaneClimb:0} degrees");
            Say(wg.Effort == 0f && tipMax - tipMin < 0.002f && tipMin / Mathf.Max(wg.BodyScale, 0.01f) > 2f && (body == null || body.FlyTilt > 55f), $"they never beat: tips {tipMin / Mathf.Max(wg.BodyScale, 0.01f):0.00} m apart for my size and still to {(tipMax - tipMin) * 1000:0.0} mm over a second; {(body != null ? $"my body lies {body.FlyTilt:0} degrees forward" : "no avatar to lay flat")}; {wg.Report()}");

            // ---- level on Forward
            yield return Fly(7f, 90, 0, null, "forward"); float cruise = me.PlaneSpeed, h1 = me.transform.position.y;
            yield return Fly(1.5f, 90, 0, null, "forward");
            Say(me.Winging && Mathf.Abs(me.PlaneSpeed - FirstPersonController.PlaneCruise * me.Pace) < 2.5f && Mathf.Abs(me.transform.position.y - h1) < 1.5f, $"level on Forward: {me.PlaneSpeed:0.0} m/s ({me.PlaneSpeed * 3.6f:0} km/h; a second and a half before, {cruise:0.0}), height changing {me.transform.position.y - h1:0.0} m in that time; the screen says \"{UI.Readout.Last}\" and \"{UI.Readout.LastUnder}\"");

            // ---- a bend
            float most = 0, shown = 0; t0 = Time.time; float yaw0 = me.transform.eulerAngles.y;
            while (Time.time - t0 < 5f && me.Winging) { me.SetLook(180, 0); Controls.Press("forward"); yield return new WaitForEndOfFrame(); most = Mathf.Max(most, me.PlaneBank); shown = Mathf.Max(shown, wg.Bank); }
            float left = Mathf.Abs(Mathf.DeltaAngle(me.transform.eulerAngles.y, 180));
            Say(me.Winging && most > 35f && shown > 30f && left < 12f && Mathf.Abs(me.PlaneBank) < 15f, $"looking 90 degrees to the right: banked up to {most:0} degrees (the wings showed {shown:0}), round in under 5 s to within {left:0} degrees, and level again ({me.PlaneBank:0})");

            // ---- the autopilot holds the heading while the view turns (her report of 2026-12-24: only the camera may turn)
            yield return Fly(1.5f, 180, 0, null, "forward");
            {
                float h0 = me.transform.eulerAngles.y; Controls.Press("autopilot"); yield return null; yield return null;
                bool held = me.Autopilot; me.SetThirdPerson(true); float drift = 0, ta = Time.time;
                while (Time.time - ta < 2f && me.Winging) { me.SetLook(h0 + 180f, 0); yield return new WaitForEndOfFrame(); drift = Mathf.Max(drift, Mathf.Abs(Mathf.DeltaAngle(h0, me.transform.eulerAngles.y))); }
                float camRound = me.head != null ? Mathf.Abs(Mathf.DeltaAngle(h0, me.head.eulerAngles.y)) : 0;
                Say(held && me.Autopilot && me.Winging && drift < 4f && camRound > 170f, $"the autopilot on, the camera behind my head swung right round for 2 s: my heading stays (within {drift:0.0} degrees); the camera looks {camRound:0} degrees from it");
                me.SetThirdPerson(false); ta = Time.time;
                while (Time.time - ta < 1f && me.Winging) { me.SetLook(h0 + 170f, 0); yield return new WaitForEndOfFrame(); drift = Mathf.Max(drift, Mathf.Abs(Mathf.DeltaAngle(h0, me.transform.eulerAngles.y))); }
                Say(me.Autopilot && drift < 4f && Mathf.Abs(me.LookTurn - 115f) < 1.5f, $"through my own eyes, the view thrown 170 degrees round: I look {me.LookTurn:0} degrees over my shoulder, my heading still within {drift:0.0} degrees");
                me.SetLook(h0, 0); yield return null; Controls.Press("autopilot"); yield return null; yield return null;
                Say(!me.Autopilot && me.Winging, "the key again: it is mine again");
            }
            yield return Fly(2f, 180, 0, null, "forward");

            // ---- a steep climb costs speed; then too steep, a stall
            float vBefore = me.PlaneSpeed, hBefore = me.transform.position.y, vAfter = -1, rose = 0;
            bool stalled = false, again = false; float nose = 0, top = me.transform.position.y, low = top, stallAt = 0; t0 = Time.time;
            while (Time.time - t0 < 14f && me.Winging && !again)
            {
                me.SetLook(180, stalled ? 10 : -45); if (!stalled) Controls.Press("forward");
                yield return null; float y = me.transform.position.y;
                if (vAfter < 0 && (Time.time - t0 > 1f || me.Stalled)) { vAfter = me.PlaneSpeed; rose = y - hBefore; }
                if (!stalled) { top = Mathf.Max(top, y); if (me.Stalled) { stalled = true; low = y; stallAt = Time.time; } }
                else { nose = Mathf.Min(nose, me.PlaneClimb); low = Mathf.Min(low, y); if (!me.Stalled) again = true; }
            }
            Say(vAfter < vBefore - 1.5f && rose > 3f, $"nose up 45 degrees on Forward: after a second up {rose:0.0} m, and from {vBefore:0.0} to {vAfter:0.0} m/s");
            Say(stalled && again && nose < -25f && top - low > 1.5f && me.Winging, $"held up too steeply: stalled {(stalled ? "yes" : "no")}, the nose dropped to {nose:0} degrees, flying again {(again ? "yes" : "no")} {Time.time - stallAt:0.0} s later with nothing held, {top - low:0.0} m below the top of the climb");

            // ---- hands off: a glide
            yield return Fly(3f, 180, 0, null); float gy = me.transform.position.y; Vector3 gp = me.transform.position; bool gst = false; t0 = Time.time;
            while (Time.time - t0 < 4f && me.Winging) { me.SetLook(180, 0); gst |= me.Stalled; yield return null; }
            float fell = gy - me.transform.position.y, went = Vector3.ProjectOnPlane(me.transform.position - gp, Vector3.up).magnitude, ratio = went / Mathf.Max(fell, 0.01f);
            Say(me.Winging && !gst && fell > 0.5f && ratio > 3.5f && ratio < 12f && me.PlaneSpeed > vs * 1.05f, $"hands off, looking level: a glide at {me.PlaneSpeed:0.0} m/s, {went:0} m along for {fell:0.0} m down (1 in {ratio:0.0}), never stalled");

            // ---- down: the air brake and the nose down, then hands off to the ground
            t0 = Time.time; yield return Fly(40f, 180, 35, () => wg.Gap < 9f, "back");
            yield return Fly(40f, 180, 0, null);
            yield return new WaitForSeconds(1.2f); yield return new WaitForEndOfFrame();
            bool wet = me.Swimming;
            Say(!me.Winging && (wet || me.LastPlaneLanding.StartsWith("on my feet") && !me.Down) && wg.TipOut / Mathf.Max(wg.BodyScale, 0.01f) < 0.9f, wet ? $"down in {Time.time - t0:0} s, into water (swimming), the wings swung down again" : $"down in {Time.time - t0:0} s: {me.LastPlaneLanding}; standing, the wings swung down again ({wg.TipOut / Mathf.Max(wg.BodyScale, 0.01f):0.00} m)");

            // ---- a drop: they swing out by themselves and pull out of it
            me.Warp(spot + Vector3.up * 60f); me.SetLook(90, 0); float hTop = me.transform.position.y; t0 = Time.time; float outAt = -1, lowest = hTop; bool levelled = false;
            while (Time.time - t0 < 9f && !levelled)
            {
                me.SetLook(90, 0); yield return null; lowest = Mathf.Min(lowest, me.transform.position.y);
                if (me.Winging && outAt < 0) outAt = hTop - me.transform.position.y;
                if (me.Winging && outAt >= 0 && !me.Stalled && me.PlaneClimb > -12f) levelled = true;
            }
            Say(outAt >= 0 && levelled && hTop - lowest < 40f, $"dropped from 60 m: they swung out by themselves {outAt:0.0} m down and I was flying level {hTop - lowest:0.0} m below where I started, at {me.PlaneSpeed:0.0} m/s");

            // ---- a dive into the ground
            yield return Fly(20f, 90, 65, null, "forward", "run"); yield return new WaitForSeconds(0.4f);
            Say(!me.Winging && (me.Swimming || me.LastPlaneLanding.StartsWith("hard")), me.Swimming ? "dived into water" : $"dived at the ground on full power: {me.LastPlaneLanding}{(me.Down ? "; in a heap" : body == null ? "; (no avatar to fall in a heap)" : "; on my feet all the same")}");
            t0 = Time.time; while (me.Down && Time.time - t0 < 12f) yield return null; yield return new WaitForSeconds(0.5f);

            // ---- off
            me.WingsOff(); yield return new WaitForSeconds(1.2f);
            Say(me.Worn == null && !wg.Taken && Vector3.Angle(wg.transform.up, Vector3.up) < 1f, "off again, on their stand");
            net.SendHandPlace(new HouseLayout.State { key = key, id = "wings_plane", present = false }); yield return new WaitForSeconds(_role == "host" ? 3f : 0.2f);
            Debug.Log(_bad == 0 ? "[PlaneTest] done: 0 wrong" : $"[PlaneTest] done: {_bad} wrong");
        }
    }
}
