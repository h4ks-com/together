using System.Collections;
using System.Linq;
using Together.Avatars;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.Player
{
    /// <summary>-tg-growtest host|guest: moonring mushrooms, silent. The host eats one after another, walks, jumps, goes to a
    /// door, eats one too many, and lets one wear off; a guest says what size it sees.</summary>
    public class GrowTest : MonoBehaviour
    {
        public static string Role() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-growtest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        int _bad; string _role;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[Grow] {_role} {(ok ? "ok" : "WRONG")}: {s}"); }
        static float Tall(AvatarBody b) => b != null && b.Animator != null && b.Animator.isHuman ? b.Animator.GetBoneTransform(HumanBodyBones.Head).position.y - Mathf.Min(b.Animator.GetBoneTransform(HumanBodyBones.LeftFoot).position.y, b.Animator.GetBoneTransform(HumanBodyBones.RightFoot).position.y) : -1f;

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; _role = Role(); yield return new WaitForSeconds(9f);
            var me = Media.Radio.LocalPlayer(); var net = NetGame.Instance; NetGame.AutoWalkPaused = true; var cc = me.GetComponent<CharacterController>(); cc.enabled = true; me.aiDriven = true;
            if (_role == "guest")
            {
                float until = Time.time + 170f, most = 0, tall0 = 0, tallMost = 0; bool small = false, down = false;
                while (Time.time < until && !(most > 60f && small && down))
                {
                    yield return null; var o = net.Others.FirstOrDefault(); if (o == null) continue;
                    float s = o.transform.localScale.x, t = Tall(o.body); if (s < 1.01f && most < 2f && t > 0) tall0 = t;
                    if (s > most) { most = s; tallMost = t; } if (most > 60f && s < 1.01f) small = true; if (most > 60f && o.body != null && o.body.Flopped) down = true;
                }
                Say(most > 60f, $"sees them {most:0.0} times their size{(tall0 > 0 ? $" (head over feet {tall0:0.00} m, then {tallMost:0.0} m)" : "")}"); Say(small, "and small again"); if (tall0 > 0) Say(down, "and in a faint");
                yield break;
            }
            for (int i = 0; i < 40 && !net.Others.Any(); i++) yield return new WaitForSeconds(1f); yield return new WaitForSeconds(6f);
            // eaten as anybody would eat it: three bites of a real one
            var h = StreetDoc.Home; var spot = PlanDoc.World((h.x0 + h.x1) / 2, Mathf.Min(h.y0, h.y1) - 9f, 0.4f); me.Warp(spot); yield return new WaitForSeconds(1.5f);
            Say(Ride.Outside(me.transform.position), $"out of doors at {me.transform.position}"); float walk0 = 0; yield return Walk(me, 0, 2f, v => walk0 = v);
            for (int m = 1; m <= 5; m++)
            {
                string key = HouseLayout.NewKey(); HouseLayout.Apply(new HouseLayout.State { key = key, id = "food_moonring", present = true, pos = me.transform.position + me.transform.right, rot = Quaternion.identity }, true); yield return new WaitForSeconds(0.4f);
                if (m == 1) { var ing = Cooking.Food.Get("food_moonring"); Say(ing != null && Placed.All.ContainsKey(key), $"there is one: {ing?.name}, {Cooking.Food.Money(ing?.price ?? 0)}"); }
                for (int b = 0; b < 3; b++) { Cooking.Kitchen.Do("eatraw", new Newtonsoft.Json.Linq.JObject { ["f"] = key }); yield return new WaitForSeconds(0.1f); }
                float t0 = Time.time; float want = FirstPersonController.SizeFor(m); while (me.Size != want && Time.time - t0 < 8f) yield return null;
                float took = Time.time - t0, y0 = me.transform.position.y, v = 0, top = 0; yield return Walk(me, m * 90f, 2f, x => v = x); yield return new WaitForSeconds(0.5f); y0 = me.transform.position.y;
                me.JumpNow(); float j0 = Time.time; while (Time.time - j0 < 5f) { top = Mathf.Max(top, me.transform.position.y - y0); yield return null; if (Time.time - j0 > 0.6f && !me.Airborne) break; }
                Say(me.Size == want && me.Mushrooms == m, $"{m} eaten: {me.Size:0.0} times the size after {took:0.0} s, {Tall(net.MyBody):0.0} m to the head, eyes at {me.EyePoint.y - me.transform.position.y:0.0} m; walks {v:0.0} m/s ({walk0:0.0} before), jumps {top:0.0} m, steps up {cc.stepOffset:0.0} m, {cc.radius * me.Size:0.00} m round; {(cc.isGrounded ? "on the ground" : "in the air")} at {me.transform.position}; legs {net.MyBody?.speed:0.00}");
            }
            // what a giant steps over: a wall under half a leg, and not one twice as high
            foreach (var (high, over) in new[] { (12f, true), (40f, false) })
            {
                me.Warp(spot + Vector3.up * 200f); var block = GameObject.CreatePrimitive(PrimitiveType.Cube); var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.transform.position = spot + Vector3.up * 190f; floor.transform.localScale = new Vector3(400, 2, 400); block.transform.localScale = new Vector3(60, high, 60); block.transform.position = spot + new Vector3(0, 191f + high / 2, 45); Physics.SyncTransforms();
                yield return new WaitForSeconds(4f); me.SetLook(0, 0); me.aiMove = new Vector3(0, 0, me.walkSpeed); yield return new WaitForSeconds(5.5f); me.aiMove = Vector3.zero; float stood = me.transform.position.y - spot.y - 191f;
                Say(stood > high - 1f == over, $"at {me.Size:0} times: {(stood > high - 1f ? "steps on to" : "is stopped by")} something {high:0} m high ({stood:0.0} m up, {me.transform.position.z - spot.z:0} m on, {me.GrowLeft:0} s left)"); Destroy(block); Destroy(floor);
            }
            me.Warp(spot); yield return new WaitForSeconds(0.5f); while (me.Mushrooms < FirstPersonController.MostMushrooms) me.AteMushroom();
            // one too many
            me.AteMushroom(); Say(me.Fainting, "a sixth: fainting"); float f0 = Time.time; while (!me.Down && Time.time - f0 < 12f) yield return null;
            Say(me.Size == 1f && me.Mushrooms == 0 && (me.Down || net.MyBody == null), $"own size again and in a faint after {Time.time - f0:0.0} s"); while (me.Down && Time.time - f0 < 25f) yield return null; Say(!me.Down, $"up again after {Time.time - f0:0.0} s; steps up {cc.stepOffset:0.00} m, {cc.radius:0.00} m round, scale {me.transform.localScale.x}");
            // at the door, and wearing off
            me.Warp(spot); yield return new WaitForSeconds(1f); me.AteMushroom(); yield return new WaitForSeconds(3f); Say(me.Size == 4f, $"big once more: {me.Size:0.0}");
            var door = World.Door.All.Where(d => d != null && !d.secret).OrderBy(d => (d.transform.position - me.transform.position).sqrMagnitude).First(); float left = me.GrowLeft;
            me.Warp(door.transform.position + (me.transform.position - door.transform.position).normalized * 1.2f + Vector3.up * 0.2f); yield return new WaitForSeconds(1.5f); float at = me.GrowLeft; yield return new WaitForSeconds(2f);
            Say(me.Size == 1f && Mathf.Abs(me.GrowLeft - at) < 0.01f, $"small at a door ({door.name}), and the time waits: {left:0.0}, then {at:0.0} and {me.GrowLeft:0.0} s"); me.Warp(spot); yield return new WaitForSeconds(2.5f); Say(me.Size == 4f, $"big again away from it: {me.Size:0.0}");
            float w0 = Time.time; while (me.Size > 1f && Time.time - w0 < 40f) yield return null; Say(me.Size == 1f && me.Mushrooms == 0, $"worn off {Time.time - w0:0.0} s later");
            // in a meal
            Debug.Log("[Grow] done: " + (_bad == 0 ? "everything right" : _bad + " wrong"));
        }
        IEnumerator Walk(FirstPersonController me, float yaw, float secs, System.Action<float> say)
        {
            me.SetLook(yaw, 0); me.aiMove = new Vector3(0, 0, me.walkSpeed); yield return new WaitForSeconds(0.7f); var a = me.transform.position; float t = Time.time; yield return new WaitForSeconds(secs); var d = me.transform.position - a; d.y = 0; say(d.magnitude / (Time.time - t)); me.aiMove = Vector3.zero;
        }
    }
}
