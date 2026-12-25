using System.Collections;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Fly
{
    /// <summary>-tg-helitest host|guest|alone: the helicopter hat, flown with the keys as a person flies it. Silent, nothing
    /// saved. It sits on the head; Jump again in the air starts it; with nothing held it hovers; Jump is straight up;
    /// Forward goes along level whatever I look at, leaning; let go and it stops; Swim down sets me on my feet; indoors
    /// it flies and the ceiling stops it. A guest says what it saw.</summary>
    public class HeliTest : MonoBehaviour
    {
        public static string Role() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-helitest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        int _bad; string _role; FirstPersonController _me;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[HeliTest] {_role} {(ok ? "ok" : "WRONG")}: {s}"); }
        IEnumerator Hold(float seconds, params string[] keys) { float until = Time.time + seconds; while (Time.time < until) { foreach (var k in keys) Controls.Press(k); yield return null; } }
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        IEnumerator Up()
        {
            Controls.Press("jump"); yield return new WaitForSeconds(0.25f); Controls.Press("jump"); yield return null; yield return null;
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; _role = Role(); yield return new WaitForSeconds(_role == "guest" ? 6f : 10f);
            _me = Media.Radio.LocalPlayer(); var me = _me; var net = NetGame.Instance; NetGame.AutoWalkPaused = true;
            if (_role == "guest")
            {
                float until = Time.time + 150f, fastest = 0, near = 9; bool flew = false, told = false;
                while (Time.time < until && !told)
                {
                    yield return new WaitForEndOfFrame(); var o = net.Others.FirstOrDefault(); if (o == null) continue;
                    var w = Wings.ByKey(o.wingKey);
                    if (w == null) { if (flew) { told = true; Say(fastest > 9f && near < 0.6f, $"saw them fly in the helicopter hat: rotor up to {fastest:0.0} turns a second, the hat never more than {near:0.00} of their height from the top of their head bone"); } continue; }
                    if (o.winging && w.Out >= 1f && w.kind.heli)
                    {
                        fastest = Mathf.Max(fastest, w.RotorSpin);
                        var hb = o.body != null ? o.body.HeadBone : null; if (hb != null) near = Mathf.Min(near, Vector3.Distance(w.Seat, hb.position) / Mathf.Max(0.01f, o.body.HipHeight / 0.88f));
                        if (!flew) { flew = true; Say(w.Flat == 0f, "first sight of them flying: " + w.Report() + (o.body != null ? $"; body tipped {o.body.FlyTilt:0} degrees forward" : "; no body")); }
                    }
                }
                Debug.Log(_bad == 0 ? "[HeliTest] guest done: 0 wrong" : $"[HeliTest] guest done: {_bad} wrong");
                yield break;
            }
            if (_role == "host") { float wait = Time.time + 45f; while (net.Others.Count() < 1 && Time.time < wait) yield return null; yield return new WaitForSeconds(2f); }
            if (Mouse.current == null) InputSystem.AddDevice<Mouse>();
            me.scripted = true; me.SetThirdPerson(false);
            var big = StreetDoc.Home; var spot = PlanDoc.World((big.x0 + big.x1) / 2, Mathf.Min(big.y0, big.y1) - 4f, 0.05f);
            if (Physics.Raycast(spot + Vector3.up * 4, Vector3.down, out var gh, 9f, ~0, QueryTriggerInteraction.Ignore)) spot = gh.point;
            me.Warp(spot + Vector3.up * 0.05f); me.SetLook(90, 0); yield return new WaitForSeconds(0.5f);

            // ---- on
            string key = HouseLayout.NewKey(); var ware = Cooking.Wares.Get(Cooking.Wares.Home + "hat_heli");
            net.SendHandPlace(new HouseLayout.State { key = key, id = "hat_heli", present = true, pos = spot + Vector3.back * 1.5f, rot = Quaternion.identity }); yield return new WaitForSeconds(0.8f);
            var wg = Wings.ByKey(key); if (wg == null || wg.kind == null) { Say(false, "hat_heli can't be worn (no model, or a mark missing)"); Debug.Log($"[HeliTest] done: {_bad} wrong"); yield break; }
            var b0 = wg.placed.Bounds; string word = wg.Word(me); wg.Use(me); yield return new WaitForSeconds(1.2f); yield return new WaitForEndOfFrame();
            var body = net.MyBody; var hb0 = body != null ? body.HeadBone : null; float tall = body != null ? body.HipHeight / 0.88f : 1f;
            float above = hb0 != null ? (wg.Seat.y - hb0.position.y) / tall : 0;
            Say(me.Worn == wg && wg.OnHead && word == "put on" && wg.RotorSpin < 3.1f && (hb0 == null || above > 0.08f && above < 0.5f), $"{ware?.name} at {Cooking.Food.Money(ware?.price ?? 0)}, {b0.size.y:0.00} m high on its stand, \"{word}\"; {(hb0 != null ? $"the inside of its crown is {above * tall:0.000} m above my head bone ({above:0.00} of a grown-up's meter at my size)" : "no avatar: it sits where a head would be")}; {wg.Report()}");

            // ---- up, and a hover
            yield return Up(); bool started = me.Winging; yield return new WaitForSeconds(1.5f);
            var p0 = me.transform.position; yield return new WaitForSeconds(2f); var p1 = me.transform.position;
            Say(started && me.Winging && Mathf.Abs(p1.y - p0.y) < 0.15f && Flat(p1 - p0).magnitude < 0.25f && wg.RotorSpin > 10f, $"jump and jump again: it started; nothing held for two seconds: {wg.Gap:0.0} m up, moved {Flat(p1 - p0).magnitude:0.00} m along and {p1.y - p0.y:0.00} m up or down; rotor {wg.RotorSpin:0.0} turns a second");

            // ---- straight up
            p0 = me.transform.position; me.SetLook(90, 30); yield return Hold(2.5f, "jump"); p1 = me.transform.position;
            Say(p1.y - p0.y > 7f && Flat(p1 - p0).magnitude < 0.3f, $"Jump held for 2.5 s: up {p1.y - p0.y:0.0} m, {Flat(p1 - p0).magnitude:0.00} m off the straight line up");

            // ---- along, level, whatever I look at; leaning
            yield return new WaitForSeconds(0.8f); p0 = me.transform.position; me.SetLook(90, 35); float tilt = 0; float t0 = Time.time;
            while (Time.time - t0 < 3f) { me.SetLook(90, 35); Controls.Press("forward"); yield return new WaitForEndOfFrame(); if (body != null) tilt = Mathf.Max(tilt, body.FlyTilt); }
            p1 = me.transform.position;
            Say(Flat(p1 - p0).magnitude > 12f && Mathf.Abs(p1.y - p0.y) < 0.5f && (body == null || tilt > 5f && tilt < 30f), $"Forward for 3 s, looking 35 degrees down: {Flat(p1 - p0).magnitude:0.0} m along, {p1.y - p0.y:0.00} m up or down{(body != null ? $"; my body tipped up to {tilt:0} degrees forward" : "")}");
            float lean = 0; t0 = Time.time; while (Time.time - t0 < 1.5f) { Controls.Press("right"); yield return new WaitForEndOfFrame(); lean = Mathf.Max(lean, wg.Bank); }
            yield return new WaitForSeconds(3f); p0 = me.transform.position; yield return new WaitForSeconds(0.5f); p1 = me.transform.position;
            Say(lean > 5f && (p1 - p0).magnitude < 0.3f && me.Winging, $"sideways to the right: leaning {lean:0} degrees that way; three seconds after letting go it is still again ({(p1 - p0).magnitude / 0.5f:0.00} m/s)");

            // ---- down
            t0 = Time.time; while (me.Winging && Time.time - t0 < 20f) { Controls.Press("dive"); yield return null; }
            yield return new WaitForSeconds(1.5f);
            Say(!me.Winging && !me.Down && wg.RotorSpin < 4f, $"Swim down held: on my feet in {Time.time - t0 - 1.5f:0.0} s, the rotor running down ({wg.RotorSpin:0.0} turns a second)");

            // ---- indoors: it flies, and the ceiling stops it
            Vector3? room = null; float cx = (big.x0 + big.x1) / 2, cy = (big.y0 + big.y1) / 2;
            for (int i = 0; i < 80 && room == null; i++)
            {
                var c = PlanDoc.World(cx + ((i * 7) % 9 - 4) * 1.1f, cy + ((i * 5) % 9 - 4) * 1.1f, 0.3f);
                if (Ride.Outside(c) || !Physics.Raycast(c + Vector3.up * 0.5f, Vector3.down, out var fl, 1.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.CheckSphere(fl.point + Vector3.up * 1.0f, 0.55f, ~0, QueryTriggerInteraction.Ignore) || !Physics.Raycast(fl.point + Vector3.up * 0.3f, Vector3.up, out var ce, 6f, ~0, QueryTriggerInteraction.Ignore) || ce.distance < 1.8f) continue;
                room = fl.point;
            }
            if (room == null) Say(false, "found no clear spot indoors to try it");
            else
            {
                me.Warp(room.Value + Vector3.up * 0.05f); yield return new WaitForSeconds(0.6f); float floor = me.transform.position.y;
                Physics.Raycast(room.Value + Vector3.up * 0.3f, Vector3.up, out var ceil, 8f, ~0, QueryTriggerInteraction.Ignore);
                yield return Up(); bool inside = me.Winging; yield return Hold(3f, "jump"); float high = me.transform.position.y - floor; bool still = me.Winging;
                var cc = me.GetComponent<CharacterController>(); float headAt = high + cc.height * me.transform.lossyScale.y;
                t0 = Time.time; while (me.Winging && Time.time - t0 < 10f) { Controls.Press("dive"); yield return null; } yield return new WaitForSeconds(0.5f);
                Say(inside && still && high > 0.4f && headAt < ceil.point.y - floor + 0.1f && !me.Winging, $"indoors (ceiling {ceil.point.y - floor:0.00} m over the floor): it started, Jump held for 3 s took my feet {high:0.00} m up (the top of me at {headAt:0.00} m) and no further; Swim down set me on the floor again");
            }

            // ---- off
            me.WingsOff(); yield return new WaitForSeconds(1.2f);
            Say(me.Worn == null && !wg.Taken && Vector3.Angle(wg.transform.up, Vector3.up) < 1f, "off again, on its stand");
            net.SendHandPlace(new HouseLayout.State { key = key, id = "hat_heli", present = false }); yield return new WaitForSeconds(_role == "host" ? 3f : 0.2f);
            Debug.Log(_bad == 0 ? "[HeliTest] done: 0 wrong" : $"[HeliTest] done: {_bad} wrong");
        }
    }
}
