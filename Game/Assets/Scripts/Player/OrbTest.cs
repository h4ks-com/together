using System.Collections;
using System.Linq;
using Together.Build;
using Together.Fly;
using Together.Net;
using UnityEngine;

namespace Together.Player
{
    /// <summary>-tg-orbtest host|guest: the inventory, the comet gloves and the ball of light, silent. The host puts things away and
    /// takes them out, wears the gloves, gathers and throws; the guest is thrown, then has shoes on and flies on.</summary>
    public class OrbTest : MonoBehaviour
    {
        public static string Role() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-orbtest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        int _bad; string _role; void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[OrbTest] {_role} {(ok ? "ok" : "WRONG")}: {s}"); }
        static string Make(string id, Vector3 at) { string key = HouseLayout.NewKey(); NetGame.Instance.SendHandPlace(new HouseLayout.State { key = key, id = id, present = true, pos = at, rot = Quaternion.identity }); return key; }
        static int Find(string id) => Inventory.All.FindIndex(e => e.id == id);

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; _role = Role(); while (Inventory.Count > 0) Inventory.Remove(0); yield return new WaitForSeconds(9f);
            var me = Media.Radio.LocalPlayer(); var net = NetGame.Instance; NetGame.AutoWalkPaused = true; me.GetComponent<CharacterController>().enabled = true; me.aiDriven = true;
            var h = StreetDoc.Home; var spot = PlanDoc.World((h.x0 + h.x1) / 2, Mathf.Min(h.y0, h.y1) - 9f, 0.4f);
            if (_role == "guest") { yield return Guest(me, net, spot); Debug.Log($"[OrbTest] guest finished: {_bad} wrong"); yield break; }
            for (int i = 0; i < 40 && !net.Others.Any(); i++) yield return new WaitForSeconds(1f); me.Warp(spot); me.SetLook(0, 0); yield return new WaitForSeconds(3f);

            // ---- things in and out
            var right = me.transform.right; string k1 = Make("food_apple", me.transform.position + right), k2 = Make("shoes_comet", me.transform.position + right * 1.5f), k3 = Make("gloves_comet", me.transform.position + right * 2f), k4 = Make("sofa_02", me.transform.position - right * 3f); yield return new WaitForSeconds(1f);
            Placed P(string k) => Placed.All.TryGetValue(k, out var p) ? p : null; string no = Inventory.PutIn(P(k1)); Say(no == null && P(k1) == null && Inventory.Count == 1, $"an apple in: {no ?? "gone from the world"}, {Inventory.Count} in it");
            if (P(k4) != null) { no = Inventory.PutIn(P(k4)); Say(no != null && P(k4) != null, $"a sofa isn't: \"{no}\""); }
            Say(P(k3) != null, "there are gloves: " + (P(k3) != null ? $"{P(k3).Bounds.size}, {P(k3).label}, \"{P(k3).GetComponent<Gloves>()?.Word(me)}\"" : "none")); Inventory.PutIn(P(k2)); Inventory.PutIn(P(k3));
            for (int i = 0; i < 9; i++) { string k = Make("food_lemon", me.transform.position + right); no = Inventory.PutIn(P(k)); if (no != null) break; } Say(Inventory.Count == 10 && no != null, $"ten at most: {Inventory.Count}, then \"{no}\""); while (Find("food_lemon") >= 0) Inventory.Remove(Find("food_lemon"));
            var outOf = Inventory.TakeOut(Find("food_apple"), me); yield return null; Say(outOf != null && outOf.catalogueId == "food_apple" && Inventory.Count == 2 && (outOf.transform.position - me.transform.position).magnitude < 1.6f, $"the apple out again, {(outOf != null ? (outOf.transform.position - me.transform.position).magnitude : -1):0.0} m off"); string apple = outOf?.key; yield return new WaitForSeconds(1f);
            if (outOf != null) { Inventory.PutIn(outOf); Say(Inventory.Eat(Find("food_apple"), me) == null, "eating it from there"); yield return new WaitForSeconds(4.5f); Say(Find("food_apple") < 0 && !Placed.All.Values.Any(p => p != null && p.catalogueId == "food_apple" && (p.transform.position - me.transform.position).magnitude < 2f), "it is eaten"); }
            me.aiDriven = false; UI.InventoryMenu.Open(); yield return null; yield return null; var menu = UI.InventoryMenu.Now; Say(menu != null && menu.Rows == 2 && menu.HasModel, "the menu: " + (menu != null ? menu.Report() : "did not open")); if (menu != null) { menu.Choose(1); Say(menu.HasModel, menu.Report()); } UI.InventoryMenu.Shut(); yield return null; Say(!me.inputCaptured, "shut again"); me.aiDriven = true;
            no = Inventory.Wear(Find("gloves_comet"), me); yield return new WaitForSeconds(0.5f); Say(no == null && me.Gloved != null && me.Gloved.Unseen, $"gloves on from there ({no ?? "fine"}), nobody sees them"); no = Inventory.Wear(Find("shoes_comet"), me); yield return new WaitForSeconds(0.5f); Say(no == null && me.Feet != null && me.Gloved != null, "and the shoes with them");
            no = Inventory.TakeOff(me.Feet?.placed, me); Say(no == null && me.Feet == null && Find("shoes_comet") >= 0, $"shoes off, into the inventory ({no ?? "fine"})");

            // ---- the ball of light
            var o = net.Others.FirstOrDefault(); if (o == null) { Say(false, "nobody to throw at"); yield break; }
            foreach (float secs in new[] { 1f, 5f, 10f, 6f })
            {
                float rest = me.OrbRest; while (me.OrbRest > 0) yield return null; if (secs == 5f) Say(rest > 0.5f && rest <= Orb.Rest, $"it rests after a throw: {rest:0.0} s left");
                net.SendEnvelope(NetGame.Everyone, "orbtest", secs.ToString("0", System.Globalization.CultureInfo.InvariantCulture)); yield return new WaitForSeconds(secs == 6f ? 5f : 3f); me.Warp(spot);
                var d = o.transform.position - me.transform.position; me.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0); me.aiOrbAt = o.transform.position + Vector3.up; yield return new WaitForSeconds(0.5f); float told = Time.time; me.aiCharge = true;
                // gathering: how fast either forearm turns from one frame to the next (a flapping arm leaps about), and how far the
                // hands are from where the ball is held (for any size of body)
                float flapL = 0, flapR = 0, miss = 0, wentL = 0, wentR = 0, spent = 0; int frames = 0; Vector3? wasL = null, wasR = null, firstL = null, firstR = null; var mb = net.MyBody;
                for (float q = 0; q < secs * 0.7f; q += Time.deltaTime)
                {
                    yield return new WaitForEndOfFrame();
                    if (mb == null || mb.Animator == null || q < 0.4f) continue;
                    Vector3 Fore(bool right) { var e = mb.Animator.GetBoneTransform(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm); var h = mb.Animator.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand); return (h.position - e.position).normalized; }
                    var fl = Fore(false); var fr = Fore(true); float dt = Mathf.Max(Time.deltaTime, 1e-3f);
                    if (wasL.HasValue) { flapL = Mathf.Max(flapL, Vector3.Angle(wasL.Value, fl) / dt); wentL += Vector3.Angle(wasL.Value, fl); } if (wasR.HasValue) { flapR = Mathf.Max(flapR, Vector3.Angle(wasR.Value, fr) / dt); wentR += Vector3.Angle(wasR.Value, fr); spent += dt; frames++; } wasL = fl; wasR = fr; firstL ??= fl; firstR ??= fr;
                    var mid = (mb.Animator.GetBoneTransform(HumanBodyBones.LeftHand).position + mb.Animator.GetBoneTransform(HumanBodyBones.RightHand).position) / 2; miss = Mathf.Max(miss, (mid - Orb.Palms(me.transform, me.Size, me.eyeHeight)).magnitude);
                }
                // (a flapping arm goes back and forth: far more turning in all than where it ends up from where it began)
                float netL = firstL.HasValue && wasL.HasValue ? Vector3.Angle(firstL.Value, wasL.Value) : 0, netR = firstR.HasValue && wasR.HasValue ? Vector3.Angle(firstR.Value, wasR.Value) : 0;
                if (mb != null) Debug.Log($"[OrbTest]   forearms over {spent:0.0} s, {frames} frames: left turned {wentL:0}° in all ({netL:0}° from where it began), right {wentR:0}° ({netR:0}°)");
                if (mb != null) Say(flapL < 900f && flapR < 900f && wentL < netL + 25f * spent + 20f && wentR < netR + 25f * spent + 20f && miss < 0.25f * Mathf.Max(0.3f, me.eyeHeight / 1.5f), $"gathering {secs:0} s (eyes {me.eyeHeight:0.00} m up): forearms turn at most {flapL:0}°/s (left) and {flapR:0}°/s (right); hands {miss:0.00} m at most from where the ball is held");
                var b = net.MyBody; var l = me.Gloved?.Light; string pose = b != null && b.Animator != null ? $"hands {Vector3.Distance(b.Animator.GetBoneTransform(HumanBodyBones.LeftHand).position, b.Animator.GetBoneTransform(HumanBodyBones.RightHand).position):0.00} m apart, {b.Animator.GetBoneTransform(HumanBodyBones.RightHand).position.y - me.transform.position.y:0.00} m up" : "no body"; bool lit = l != null; int arcs = l != null ? l.Arcs : 0, sparks = l != null ? l.Sparks : 0;
                while (me.Charge < secs - 0.02f && Time.time - told < 14f) yield return null; float wide = Orb.Across(me.Charge, true); var at = o.transform.position; me.aiOrbAt = o.transform.position + Vector3.up; me.aiCharge = false; yield return null; yield return null;
                Say(lit && arcs > 3 && sparks > 5 && Orb.All.Count == 1, $"{secs:0} s gathers {wide:0.00} m across; {arcs} arcs, {sparks} sparks; {pose}; thrown: {Orb.All.Count}");
                float t0 = Time.time, far = 0, low = 0; bool limp = false; while (Time.time - t0 < (secs > 4f ? 14f : 6f)) { yield return null; if (o == null) break; var body = o.body; var p = body != null ? body.FlopPlace : o.transform.position; if (body != null && body.Flopped) { limp = true; far = Mathf.Max(far, Vector3.ProjectOnPlane(p - at, Vector3.up).magnitude); low = Mathf.Max(low, p.y - at.y); } }
                Say(Orb.ToldAt > told && (limp || o.body == null), $"it hit ({Orb.LastTold}); here they fly {far:0} m off and {low:0} m up, limp {limp}");
            }
            me.GlovesOff(); while (Inventory.Count > 0) Inventory.Remove(0);
            Debug.Log("[OrbTest] done: " + (_bad == 0 ? "everything right" : _bad + " wrong"));
        }

        IEnumerator Guest(FirstPersonController me, NetGame net, Vector3 spot)
        {
            float secs = -1; net.EnvelopeReceived += (f, k, t, _) => { if (k == "orbtest") float.TryParse(t, out secs); }; float until = Time.time + 260f; int rounds = 0; var mine = spot + Vector3.forward * 0; var away = Vector3.right * 14f;
            Vector3 Stand() { var p = spot + away; if (Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out var h, 60f, ~0, QueryTriggerInteraction.Ignore)) p = h.point + Vector3.up * 0.05f; return p; }
            float saw = 0; while (Time.time < until && rounds < 4)
            {
                yield return null; var o = net.Others.FirstOrDefault(); if (o != null) saw = Mathf.Max(saw, o.charge); if (secs < 0) continue; float now = secs; secs = -1; rounds++; saw = 0; me.Warp(Stand()); me.SetLook(-90, 0);
                if (now == 6f) { string k = Make("shoes_comet", me.transform.position + Vector3.forward); yield return new WaitForSeconds(0.5f); Shoes.ByKey(k)?.Use(me); }
                float t0 = Time.time; while (!me.Hurled && Time.time - t0 < 30f) { if (o != null) saw = Mathf.Max(saw, o.charge); yield return null; } if (!me.Hurled) { Say(false, $"{now:0} s: never hit (saw them gather {saw:0.0} s)"); continue; }
                var at = me.transform.position; t0 = Time.time; float up = 0; while (me.Hurled && Time.time - t0 < 25f) { up = Mathf.Max(up, me.transform.position.y - at.y); yield return null; } float took = Time.time - t0, far = Vector3.ProjectOnPlane(me.transform.position - at, Vector3.up).magnitude; bool flies = me.Airborne || me.Soaring; yield return null; yield return null;
                if (now == 6f) { Say(me.Soaring, $"6 s with the shoes on: limp {took:0.0} s, {far:0} m, then flying again: {me.Soaring}"); yield return new WaitForSeconds(1f); Say(me.Soaring && !me.Down && net.MyBody != null && !net.MyBody.Flopped && net.MyBody.transform.parent == me.transform, $"in hand: {me.SoarSpeed:0.0} m/s"); me.aiClimb = -20f; yield return new WaitForSeconds(6f); continue; }
                float t1 = Time.time; while (me.Down && Time.time - t1 < 8f) yield return null; var body = net.MyBody; Say(saw > now * 0.6f && far > 4f * now && took < 20f && !me.Down && me.transform.position.y > -10f && (body == null || !body.Flopped && body.transform.parent == me.transform && body.transform.localPosition.magnitude < 0.6f), $"{now:0} s gathered (seen: {saw:0.0}): {far:0} m off, {up:0} m up, {took:0.0} s in the air, on my feet after {Time.time - t1:0.0} more; body {(body != null ? body.transform.localPosition.magnitude : 0):0.00} m from me");
            }
        }
    }
}
