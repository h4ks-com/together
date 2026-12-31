using System.Collections;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Avatars
{
    /// <summary>-tg-movetest: jumping, flips, going down in a heap and getting up, kicks, slaps and hugs, silent, measured.</summary>
    public class MovesTest : MonoBehaviour
    {
        int _bad;
        void Say(bool ok, string what) { if (!ok) _bad++; Debug.Log("[MovesTest] " + (ok ? "ok: " : "WRONG: ") + what); }
        static void Note(string what) => Debug.Log("[MovesTest]   " + what);
        FirstPersonController me; NetGame net; Vector3 spot;

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            Application.targetFrameRate = 90;
            yield return new WaitForSeconds(9f);
            me = Media.Radio.LocalPlayer();
            net = NetGame.Instance;
            NetGame.AutoWalkPaused = true;
            me.GetComponent<CharacterController>().enabled = true;
            me.aiDriven = true;
            var big = StreetDoc.Home;
            spot = PlanDoc.World((big.x0 + big.x1) / 2, Mathf.Min(big.y0, big.y1) - 4f, 0.05f);
            if (Physics.Raycast(spot + Vector3.up * 4, Vector3.down, out var gh, 9f, ~0, QueryTriggerInteraction.Ignore)) spot = gh.point;
            for (float t = 0; t < 30f && net.MyBody == null; t += Time.deltaTime) yield return null;
            var body = net.MyBody;
            Say(body != null, "I have a body");
            if (body == null) { Debug.Log("[MovesTest] done: no body"); yield break; }
            float size = body.HipHeight / 0.85f;

            // ---- jumping
            foreach (var (hold, low, high) in new[] { (0.06f, 0.4f, 0.85f), (0.4f, 0.8f, 1.4f) })
            {
                yield return Reset();
                float top = 0, air = 0;
                me.JumpNow(hold);
                yield return null;
                for (float t = 0; t < 2f; t += Time.deltaTime) { top = Mathf.Max(top, me.transform.position.y - spot.y); if (me.Airborne) air += Time.deltaTime; yield return null; }
                Say(top > low && top < high && !me.Down && Upright(body) < 1f, $"Space held {hold:0.00} s: {top:0.00} m up, {air:0.00} s in the air, standing again");
            }

            // ---- flips: from too little to too much
            int landed = 0, heaps = 0; string marks = "";
            for (int way = 0; way < 3; way++)
                for (float push = 300; push <= 1500; push += 150)
                {
                    yield return Reset();
                    me.JumpNow(0.75f, way == 0 ? new Vector2(0, -push) : way == 1 ? new Vector2(0, push) : new Vector2(push, 0));
                    float most = 0; float until = Time.time + 2.5f;
                    yield return null; yield return null;
                    while (me.Airborne && Time.time < until) { most = Mathf.Max(most, Upright(body)); yield return new WaitForEndOfFrame(); }
                    bool heap = me.Down;
                    if (heap) heaps++; else landed++;
                    marks += heap ? "x" : "o";
                    Note($"{(way == 0 ? "back" : way == 1 ? "forward" : "sideways")} {push:0} a second: {me.LastLanding}");
                    if (heap && push == 900)
                    {
                        Say(body.Flopped, "limp");
                        yield return new WaitForSeconds(1.2f);
                        Limbs(body, size, "lying there");
                        float lay = body.FlopPlace.y - spot.y;
                        Say(lay < 0.5f * size && lay > -0.05f, $"hips {lay:0.00} m off the ground");
                    }
                    float up0 = Time.time;
                    while (me.Down && Time.time - up0 < 8f) yield return null;
                    yield return new WaitForSeconds(0.6f);
                    if (heap) { Note($"up again after {Time.time - up0 - 0.6f:0.0} s, {(me.transform.position - spot).magnitude:0.0} m from where I jumped"); }
                    if (me.Down || body.Flopped || Upright(body) > 2f) Say(false, $"didn't get up right: down {me.Down}, limp {body.Flopped}, {Upright(body):0} degrees off upright");
                    // (the feet stand on the floor itself, and the player's own capsule floats 3 cm over it: that much is allowed besides)
                    if (heap && Mathf.Abs(body.FlopPlace.y - me.transform.position.y - body.HipHeight) > 0.16f * size + 0.035f) Say(false, $"hips are {body.FlopPlace.y - me.transform.position.y:0.00} m up after getting up, not {body.HipHeight:0.00}");
                }
            Say(landed >= 3 && heaps >= 6, $"{landed} landed, {heaps} in a heap: {marks}");

            // ---- off something high
            yield return Reset();
            me.Warp(spot + Vector3.up * 6f);
            for (float t = 0; t < 1.6f; t += Time.deltaTime) yield return null;
            Say(me.Down, "a six meter drop ends in a heap: " + me.LastLanding);
            for (float t = 0; t < 8f && me.Down; t += Time.deltaTime) yield return null;

            // ---- kicks
            foreach (var id in new[] { "mug", "plush_bear", "books_stack", "plush_big_shark" })
            {
                if (Resources.Load<GameObject>("Catalogue/" + id) == null) continue;
                yield return Reset();
                string key = HouseLayout.NewKey();
                HouseLayout.Apply(new HouseLayout.State { key = key, id = id, present = true, pos = me.transform.position + me.transform.forward * (0.62f * size) + me.transform.right * 0.08f, rot = Quaternion.identity }, true);
                yield return null; yield return null;
                var p = Placed.All[key];
                var from = p.transform.position;
                Hands.Instance.Kick(true, 40f);
                float fast = 0; Vector3 was = body.FootPosition(true) ?? default;
                for (float t = 0; t < 0.5f; t += Time.deltaTime) { yield return new WaitForEndOfFrame(); var f = body.FootPosition(true) ?? was; fast = Mathf.Max(fast, (f - was).magnitude / Mathf.Max(Time.deltaTime, 1e-4f)); was = f; }
                for (float t = 0; t < 6.5f && p.GetComponent<Rigidbody>() != null; t += Time.deltaTime) yield return null;
                var went = p.transform.position - from; went.y = 0;
                Say(went.magnitude > 0.5f && Vector3.Angle(went, me.transform.forward) < 50f, $"kicked the {id}: foot at {fast:0.0} m/s, it went {went.magnitude:0.0} m, {Vector3.Angle(went, me.transform.forward):0} degrees off straight");
                HouseLayout.Apply(new HouseLayout.State { key = key, id = id, present = false }, true);
            }
            // ---- a hand swept across something on the ground in front
            yield return Reset();
            me.aiDriven = false;      // (companions do not swat: a person waving)
            yield return Hands.Instance.SwatTest(Say);
            me.aiDriven = true;

            // ---- hugs
            yield return Reset();
            var other = net.TestPerson("Tester");
            other.transform.position = spot + Quaternion.Euler(0, 20, 0) * Vector3.forward * 1.3f;
            var bytes = net.MyAvatarBytes;
            var load = AvatarBody.LoadAsync(bytes, "tester");
            while (!load.IsCompleted) yield return null;
            if (load.Result != null) other.SetAvatar(load.Result);
            other.SetTarget(spot + Quaternion.Euler(0, 20, 0) * Vector3.forward * 1.3f, 200, 0, false);
            me.SetLook(20, 6);
            yield return null; yield return null;
            Say(me.PersonAhead() == other, "the pointer is on them");
            Say(me.HugSomeone(other), "arms out");
            for (float t = 0; t < 1.8f; t += Time.deltaTime) yield return null;
            yield return new WaitForEndOfFrame();
            var gap = other.transform.position - me.transform.position; gap.y = 0;
            Say(me.Hugging == other && gap.magnitude < 0.36f * size, $"{gap.magnitude:0.00} m apart, palms {body.HugMiss.x:0.00} and {body.HugMiss.y:0.00} m from their back");
            Say(body.HugMiss.x < 0.1f && body.HugMiss.y < 0.1f, "both arms reach round");
            for (float t = 0; t < 3.5f; t += Time.deltaTime) yield return null;
            Say(me.Hugging == null && !body.rightHand.on, "let go by itself, arms down");
            Say(net.TestMoves(out string note), note);
            // their body does it all too (as it is told over the network)
            Say(other.body != null && other.body.Flop(Vector3.up * 2f, Vector3.right * 8f), "somebody else goes limp here too");
            yield return new WaitForSeconds(1.5f);
            if (other.body != null) { Limbs(other.body, size, "they lie"); other.body.GetUp(); yield return new WaitForSeconds(1.2f); Say(!other.body.Flopped && Upright(other.body) < 2f, "and get up"); }
            if (other.body != null)
            {
                // several falls arriving in one go (a game that stood still a moment), and the news of getting up lost
                var b = other.body;
                bool one = b.Flop(Vector3.up, Vector3.right * 4f); b.GetUp();
                bool two = b.Flop(Vector3.up, Vector3.right * 4f); b.GetUp();
                Say(one && two && !b.Flopped, "falls twice in the same moment and is up again");
                yield return new WaitForSeconds(1.2f);
                b.Flop(Vector3.up, Vector3.right * 4f);
                other.down = true;
                var gone = other.transform.position + new Vector3(0, 0, 15f);
                other.SetTarget(gone, 0, 0, false);
                yield return new WaitForSeconds(2f);
                Say(b.Flopped, "stays down as long as they say they are down");
                other.down = false;
                yield return new WaitForSeconds(2.5f);
                Say(!b.Flopped && (other.transform.position - gone).magnitude < 0.3f, $"up again by itself, where they really are ({(other.transform.position - gone).magnitude:0.00} m off)");
            }
            Debug.Log(_bad == 0 ? "[MovesTest] done: everything right" : $"[MovesTest] done: {_bad} wrong");
        }

        IEnumerator Reset()
        {
            for (float t = 0; t < 8f && me.Down; t += Time.deltaTime) yield return null;
            me.aiMove = Vector3.zero;
            me.Warp(spot + Vector3.up * 0.05f);
            me.SetLook(0, 10);
            for (float t = 0; t < 0.6f; t += Time.deltaTime) yield return null;
        }

        static float Upright(AvatarBody b)
        {
            var hips = b.Animator.GetBoneTransform(HumanBodyBones.Hips); var head = b.Animator.GetBoneTransform(HumanBodyBones.Head);
            return b.airborne || b.Flopped ? Vector3.Angle(Vector3.up, head.position - hips.position) : Quaternion.Angle(b.transform.localRotation, Quaternion.identity);
        }

        // no limb come off, and knees and elbows bent the way they bend
        void Limbs(AvatarBody b, float size, string when)
        {
            Transform B(HumanBodyBones x) => b.Animator.GetBoneTransform(x);
            string s = ""; bool ok = true;
            foreach (var (u, l, e, knee, name) in new[] { (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, true, "left knee"), (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, true, "right knee"),
                (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, false, "left elbow"), (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, false, "right elbow") })
            {
                var bend = b.BendOf(u, l, knee);
                s += $"{name} {bend:0}, ";
                if (bend < -14f || bend > 150f) ok = false;
            }
            float far = new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.Head, HumanBodyBones.LeftHand, HumanBodyBones.RightHand }.Max(x => (B(x).position - B(HumanBodyBones.Hips).position).magnitude);
            if (far > 1.25f * size) ok = false;
            Say(ok, $"{when}: bends {s}furthest limb {far:0.00} m from the hips, speed {b.FlopSpeed:0.0}");
        }
    }
}
