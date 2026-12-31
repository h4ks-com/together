using System.Collections;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Tricks
{
    /// <summary>-tg-toytest host|guest|alone: the pogo stick, the unicycle and handstands, with the keys and (for balance) a
    /// steady hand standing in for the mouse. Silent, nothing saved. The guest says what it saw and joins the handstand
    /// contest.</summary>
    public class ToyTest : MonoBehaviour
    {
        public static string Role() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-toytest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        int _bad; string _role; FirstPersonController _me;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[ToyTest] {_role} {(ok ? "ok" : "WRONG")}: {s}"); }
        IEnumerator Hold(float seconds, params string[] keys) { float until = Time.time + seconds; while (Time.time < until) { foreach (var k in keys) Controls.Press(k); yield return null; } }

        // a steady hand on the mouse: against the lean and against how fast it is growing, no faster than a hand moves
        float _pp, _pr;
        void Steady(float pitch, float roll, float aimPitch = 0f)
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-3f), dp = (pitch - _pp) / dt, dr = (roll - _pr) / dt; _pp = pitch; _pr = roll;
            _me.testBalance = new Vector2(Mathf.Clamp(-(roll * 9f + dr * 1.6f), -160f, 160f), Mathf.Clamp(-((pitch - aimPitch) * 9f + dp * 1.6f), -160f, 160f));
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; _role = Role(); yield return new WaitForSeconds(_role == "guest" ? 6f : 10f);
            _me = Media.Radio.LocalPlayer(); var me = _me; var net = NetGame.Instance; NetGame.AutoWalkPaused = true;
            if (Mouse.current == null) InputSystem.AddDevice<Mouse>();
            me.scripted = true; me.SetThirdPerson(false);
            var big = StreetDoc.Home; var spot = PlanDoc.World((big.x0 + big.x1) / 2, Mathf.Min(big.y0, big.y1) - 4f, 0.05f);
            if (Physics.Raycast(spot + Vector3.up * 4, Vector3.down, out var gh, 9f, ~0, QueryTriggerInteraction.Ignore)) spot = gh.point;
            if (_role == "guest") { float tg = Time.time + 150f; while (!Together.Town.Town.Ready && Time.time < tg) yield return null; yield return Guest(spot); yield break; }
            // (the one who watches has to be there, on their spot and with my body to look at, or they see none of it)
            if (_role == "host") { float wait = Time.time + 240f; while (!net.Others.Any(o => Vector3.Distance(o.transform.position, spot + new Vector3(3f, 0, 2f)) < 1.5f) && Time.time < wait) yield return null; yield return new WaitForSeconds(4f); }
            // (not before the island stands: its ground comes up under the street as it finishes, and a bounce measured across that moment reads a metre high)
            { float tw = Time.time + 150f; while (!Together.Town.Town.Ready && Time.time < tw) yield return null; yield return new WaitForSeconds(2f); }
            me.Warp(spot + Vector3.up * 0.05f); me.SetLook(90, 0); yield return new WaitForSeconds(0.5f);
            var body = net.MyBody; float tall = body != null ? body.HipHeight / 0.88f : 1f; var cc = me.GetComponent<CharacterController>();

            // ================================================================= the pogo stick
            string key = HouseLayout.NewKey(); var ware = Cooking.Wares.Get(Cooking.Wares.Home + "pogo_stick");
            net.SendHandPlace(new HouseLayout.State { key = key, id = "pogo_stick", present = true, pos = spot + Vector3.back * 1.2f, rot = Quaternion.identity }); yield return new WaitForSeconds(0.8f);
            var pogo = Toy.ByKey(key);
            if (pogo == null || pogo.kind == null) Say(false, "pogo_stick can't be got on (no model, or a piece or mark missing)");
            else
            {
                string word = pogo.Word(me); float h0 = cc.height; pogo.Use(me); yield return new WaitForSeconds(0.3f);
                float ground = me.transform.position.y, low = ground, top = ground, slid = 0, feet = 0; int b0 = me.PogoBounces; float t0 = Time.time;
                while (Time.time - t0 < 2.4f) { yield return new WaitForEndOfFrame(); float y = me.transform.position.y; top = Mathf.Max(top, y); low = Mathf.Min(low, y); slid = Mathf.Max(slid, pogo.FrameDown); feet = Mathf.Max(feet, Mathf.Max(pogo.FeetOff.x, pogo.FeetOff.y)); }
                top -= low;
                Say(me.OnPogo && word == "get on" && me.PogoBounces - b0 >= 3 && top > 0.2f && top < 0.45f && cc.height > h0 && slid > 0.04f && slid <= Toy.PogoTravel + 0.005f && (body == null || feet < 0.06f * tall), $"{ware?.name} at {Cooking.Food.Money(ware?.price ?? 0)}, \"{word}\": on it, it bounces by itself: {me.PogoBounces - b0} bounces in 2.4 s, {top:0.00} m high; the frame slides up to {slid * 100:0.0} cm down the shaft on its spring (it has {Toy.PogoTravel * 100:0} cm); {(body != null ? $"my feet never more than {feet * 100:0.0} cm off the pegs" : "no avatar for the pegs")}; my body for bumping is {cc.height * me.transform.lossyScale.y:0.00} m tall (off it {h0 * me.transform.lossyScale.y:0.00})");

                // a press just after each landing: one bounce higher each time
                IEnumerator Bounces(int n, float after, bool calm = false)
                {
                    for (int i = 0; i < n; i++)
                    {
                        while (me.OnPogo && !me.Airborne) { if (calm) Controls.Press("dive"); yield return null; }
                        while (me.OnPogo && me.Airborne) { if (calm) Controls.Press("dive"); yield return null; }
                        if (after >= 0) { if (after > 0) yield return new WaitForSeconds(after); Controls.Press("jump"); }
                    }
                    while (me.OnPogo && !me.Airborne) { if (calm) Controls.Press("dive"); yield return null; }
                }
                yield return Bounces(1, -1, true); int l0 = me.PogoLevel;
                yield return Bounces(2, 0.12f); int l1 = me.PogoLevel; string how1 = me.LastPogo;
                yield return Bounces(3, -1); int l2 = me.PogoLevel; string how2 = me.LastPogo;
                Say(l0 == 0 && l1 == 2 && l2 == 0, $"Swim down held over a landing: bounce {l0 + 1}; Jump pressed a moment after each of two landings (\"{how1}\"): bounce {l1 + 1}; three landings with no press (\"{how2}\"): bounce {l2 + 1} again");
                yield return Bounces(3, 0f); int l3 = me.PogoLevel; string how3 = me.LastPogo; top = 0;
                while (me.OnPogo && me.Airborne) { top = Mathf.Max(top, me.transform.position.y); yield return null; }
                float peak = top - me.transform.position.y;
                Say(l3 == 6 && Mathf.Abs(peak - 4f) < 0.5f, $"Jump pressed right on three landings (\"{how3}\"): bounce {l3 + 1} of 7, {peak:0.0} m high (a standing jump is under a meter)");

                // a front flip at that height, steered round to land on the stick
                float began = 0, turned = 0;
                IEnumerator Flip(float want)
                {
                    Controls.Press("jump"); while (me.OnPogo && !me.Airborne) yield return null;
                    float air = 2f * Mathf.Sqrt(2f * 9.81f * FirstPersonController.PogoHeights[me.PogoLevel]) / 9.81f, last = 0; began = Time.time; turned = 0;
                    while (me.OnPogo && me.Airborne)
                    {
                        float a = Vector3.SignedAngle(Vector3.up, me.Tumble * Vector3.up, Vector3.right); turned += Mathf.DeltaAngle(last, a); last = a;
                        float left = Mathf.Max(0.02f, air - (Time.time - began)), coming = me.Spin.x * 0.72f * (1f - Mathf.Exp(-0.25f * left)) / 0.25f, miss = want - (turned + coming);
                        // Jump stays held all the way down (letting go straightens me out); the mouse only while there is turning to do
                        if (Time.time - began > 0.08f) me.JumpNow(Time.deltaTime * 1.5f, left > 0.25f && Mathf.Abs(miss) > 12f ? new Vector2(0, Mathf.Clamp(miss * 14f, -1500f, 1500f)) : Vector2.zero);
                        yield return null;
                    }
                }
                yield return Flip(360f); yield return new WaitForSeconds(0.1f);
                Say(me.OnPogo && Mathf.Abs(turned - 360f) < 45f && me.LastPogo.Contains("flip"), $"at that height, Jump held and the mouse pushed: turned over {turned:0} degrees in {Time.time - began - 0.1f:0.0} s in the air and came down on the stick still bouncing (\"{me.LastPogo}\")");

                // and half a turn: off it, in a heap, the stick lying where it fell
                yield return Bounces(2, 0f);
                yield return Flip(180f); yield return new WaitForSeconds(0.6f);
                Say(!me.OnPogo && me.LastPogo.Contains("off it") && Vector3.Angle(pogo.transform.up, Vector3.up) > 60f, $"half a turn and no more ({turned:0} degrees): {me.LastPogo}; {(me.Down ? "in a heap" : body == null ? "(no avatar to fall in a heap)" : "on my feet")}, the stick lying on the ground ({Vector3.Angle(pogo.transform.up, Vector3.up):0} degrees over)");
                t0 = Time.time; while (me.Down && Time.time - t0 < 12f) yield return null; yield return new WaitForSeconds(0.8f);

                // indoors: the head meets the ceiling
                Vector3? room = null; float cx = (big.x0 + big.x1) / 2, cy = (big.y0 + big.y1) / 2;
                for (int i = 0; i < 80 && room == null; i++)
                {
                    var c = PlanDoc.World(cx + ((i * 7) % 9 - 4) * 1.1f, cy + ((i * 5) % 9 - 4) * 1.1f, 0.3f);
                    if (Ride.Outside(c) || !Physics.Raycast(c + Vector3.up * 0.5f, Vector3.down, out var fl, 1.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (Physics.CheckSphere(fl.point + Vector3.up * 1.0f, 0.55f, ~0, QueryTriggerInteraction.Ignore) || !Physics.Raycast(fl.point + Vector3.up * 0.3f, Vector3.up, out var ce, 6f, ~0, QueryTriggerInteraction.Ignore) || ce.distance < 1.8f) continue;
                    room = fl.point;
                }
                if (room == null) Say(false, "found no clear spot indoors to try the pogo stick");
                else
                {
                    if (me.OnPogo) me.ToyOff(false);
                    me.Warp(room.Value + Vector3.up * 0.05f); yield return new WaitForSeconds(0.6f); float floor = me.transform.position.y;
                    Physics.Raycast(room.Value + Vector3.up * 0.3f, Vector3.up, out var ceil, 8f, ~0, QueryTriggerInteraction.Ignore);
                    pogo.Use(me); yield return new WaitForSeconds(0.3f); int bumps = me.BumpCount; float high = 0;
                    yield return Bounces(3, 0f);
                    while (me.OnPogo && me.Airborne) { high = Mathf.Max(high, me.transform.position.y - floor + cc.height * me.transform.lossyScale.y); yield return null; }
                    float room_ = ceil.point.y - floor;
                    Say(me.OnPogo && (room_ > 4.3f + cc.height * me.transform.lossyScale.y || me.BumpCount > bumps && high < room_ + 0.1f), $"indoors, the ceiling {room_:0.00} m over the floor: bounce {me.PogoLevel + 1}, the top of me reached {high:0.00} m, my head met the ceiling {me.BumpCount - bumps} time(s)");
                    Controls.Press("use"); yield return new WaitForSeconds(0.6f);
                    Say(!me.OnPogo && !me.Down && Vector3.Angle(pogo.transform.up, Vector3.up) < 2f && Mathf.Abs(cc.height - h0) < 0.001f, $"Use: off it, the stick standing beside me, my body {cc.height * me.transform.lossyScale.y:0.00} m tall again");
                }
                net.SendHandPlace(new HouseLayout.State { key = key, id = "pogo_stick", present = false }); yield return null;
            }

            // ================================================================= the unicycle
            me.Warp(spot + Vector3.up * 0.05f); me.SetLook(90, 0); yield return new WaitForSeconds(0.5f);
            key = HouseLayout.NewKey(); ware = Cooking.Wares.Get(Cooking.Wares.Home + "unicycle");
            net.SendHandPlace(new HouseLayout.State { key = key, id = "unicycle", present = true, pos = spot + Vector3.back * 1.2f, rot = Quaternion.identity }); yield return new WaitForSeconds(0.8f);
            var uni = Toy.ByKey(key);
            if (uni == null || uni.kind == null) Say(false, "unicycle can't be got on (no model, or a piece or mark missing)");
            else
            {
                string word = uni.Word(me); uni.Use(me); yield return new WaitForSeconds(0.5f); yield return new WaitForEndOfFrame(); string sat = uni.Report();
                float t0 = Time.time; while (me.OnUni && Time.time - t0 < 40f) yield return null; float alone = Time.time - t0; yield return new WaitForSeconds(0.5f);
                Say(word == "get on" && !me.OnUni && alone > 2.5f && alone < 39f && Vector3.Angle(uni.transform.up, Vector3.up) > 60f, $"{ware?.name} at {Cooking.Food.Money(ware?.price ?? 0)}, \"{word}\": {sat}. Nobody balancing: {me.LastUni}; the unicycle lying on the ground");
                t0 = Time.time; while ((me.Down || me.Airborne) && Time.time - t0 < 12f) yield return null; yield return new WaitForSeconds(0.8f);

                me.Warp(spot + Vector3.up * 0.05f); me.SetLook(90, 0); yield return new WaitForSeconds(0.3f);
                uni.Use(me); yield return new WaitForSeconds(0.2f); float worst = 0; t0 = Time.time; _pp = _pr = 0;
                while (me.OnUni && Time.time - t0 < 10f) { Steady(me.UniPitch, me.UniRoll); worst = Mathf.Max(worst, Mathf.Max(Mathf.Abs(me.UniPitch), Mathf.Abs(me.UniRoll))); yield return null; }
                Say(me.OnUni && worst < 15f, $"a steady hand on the mouse, standing still for 10 s: still up, never more than {worst:0.0} degrees over (off at {FirstPersonController.UniOverPitch:0} and {FirstPersonController.UniOverRoll:0})");
                var p0 = me.transform.position; float w0 = uni.WheelTurned, turnedBy = 0, lastW = w0, feet = 0; t0 = Time.time;
                while (me.OnUni && Time.time - t0 < 5f) { Steady(me.UniPitch, me.UniRoll, 2.5f); Controls.Press("forward"); yield return new WaitForEndOfFrame(); turnedBy += Mathf.DeltaAngle(lastW, uni.WheelTurned); lastW = uni.WheelTurned; if (Time.time - t0 > 1f) feet = Mathf.Max(feet, Mathf.Max(uni.FeetOff.x, uni.FeetOff.y)); }
                float went = Vector3.Distance(p0, me.transform.position), should = went / (Toy.WheelRadius * uni.Scale) * Mathf.Rad2Deg;
                Say(me.OnUni && went > 8f && Mathf.Abs(turnedBy - should) < should * 0.08f + 20f && (body == null || feet < 0.06f * tall), $"Forward for 5 s, leaning into it: {went:0.0} m at up to {me.UniSpeed:0.0} m/s; the wheel turned {turnedBy:0} degrees (rolling that far without slipping: {should:0}); {(body != null ? $"my feet never more than {feet * 100:0.0} cm off the pedals" : "no avatar for the pedals")}");
                float y0 = me.transform.eulerAngles.y; t0 = Time.time;
                while (me.OnUni && Time.time - t0 < 1.5f) { Steady(me.UniPitch, me.UniRoll); Controls.Press("right"); yield return null; }
                float round = Mathf.DeltaAngle(y0, me.transform.eulerAngles.y);
                t0 = Time.time; while (me.OnUni && Time.time - t0 < 2.5f) { Steady(me.UniPitch, me.UniRoll); yield return null; }
                Say(me.OnUni && round > 50f, $"Right held for a second and a half: turned {round:0} degrees to the right, still up");
                me.testBalance = Vector2.zero; Controls.Press("use"); yield return new WaitForSeconds(0.6f);
                Say(!me.OnUni && !me.Down && Vector3.Angle(uni.transform.up, Vector3.up) < 2f, $"Use: off it on my feet after {me.UniTime:0.0} s and {me.UniFar:0} m, the unicycle standing beside me");
                net.SendHandPlace(new HouseLayout.State { key = key, id = "unicycle", present = false }); yield return null;
            }

            // ================================================================= on my hands
            me.Warp(spot + Vector3.up * 0.05f); me.SetLook(90, 0); me.testBalance = Vector2.zero; yield return new WaitForSeconds(0.8f);
            {
                Controls.Press("handstand"); yield return new WaitForSeconds(1.0f); yield return new WaitForEndOfFrame();
                bool up = me.HandUp; float feetUp = body != null ? body.FeetUp : 0;
                float t0 = Time.time; while (me.Handstanding && Time.time - t0 < 40f) yield return null; float alone = Time.time - t0 + 0.45f; yield return new WaitForSeconds(1.2f);
                Say(up && (body == null || feetUp > 1.2f * body.HipHeight) && alone > 1.5f && alone < 39f && me.LastHand.StartsWith("fell"), $"the handstand key: up on my hands{(body != null ? $", feet {feetUp:0.00} m over the ground (hips stand at {body.HipHeight:0.00})" : " (no avatar to see)")}. Nobody balancing: {me.LastHand}{(me.Down ? ", in a heap" : "")}; told: \"{HandstandBoard.Last}\"");
                t0 = Time.time; while ((me.Down || me.Airborne || me.GettingUp) && Time.time - t0 < 14f) yield return null; yield return new WaitForSeconds(1f);

                me.Warp(spot + Vector3.up * 0.05f); me.SetLook(90, 0); yield return new WaitForSeconds(0.4f);
                Controls.Press("handstand"); yield return new WaitForSeconds(0.8f); float worst = 0; t0 = Time.time; _pp = _pr = 0;
                while (me.HandUp && Time.time - t0 < 9f) { Steady(me.HandPitch, me.HandRoll); worst = Mathf.Max(worst, Mathf.Max(Mathf.Abs(me.HandPitch), Mathf.Abs(me.HandRoll))); yield return null; }
                float myLow = 9, myEnd = -1; var myHips = body != null && body.Animator != null && body.Animator.isHuman ? body.Animator.GetBoneTransform(HumanBodyBones.Hips) : null;
                IEnumerator Watch() { for (float tw = Time.time + 9f; Time.time < tw && myHips != null;) { yield return new WaitForEndOfFrame(); myEnd = myHips.position.y - me.transform.position.y; myLow = Mathf.Min(myLow, myEnd); } }
                StartCoroutine(Watch());
                bool held = me.HandUp; var p0 = me.transform.position; t0 = Time.time; float worstW = 0;
                while (me.HandUp && Time.time - t0 < 3f) { Steady(me.HandPitch, me.HandRoll); Controls.Press("forward"); worstW = Mathf.Max(worstW, Mathf.Max(Mathf.Abs(me.HandPitch), Mathf.Abs(me.HandRoll))); yield return null; }
                float walked = Vector3.Distance(p0, me.transform.position); bool still = me.HandUp;
                me.testBalance = Vector2.zero; Controls.Press("handstand"); yield return new WaitForSeconds(0.9f);
                Say(held && worst < 13f && still && walked > 1.5f && !me.Handstanding && !me.Down && me.LastHand.StartsWith("came down on my feet"), $"a steady hand on the mouse: up for 9 s, never more than {worst:0.0} degrees over (down at {FirstPersonController.HandOverPitch:0} and {FirstPersonController.HandOverRoll:0}); then walked {walked:0.0} m on my hands in 3 s (up to {worstW:0.0} degrees over); the key again: {me.LastHand}");
                yield return new WaitForSeconds(_role == "host" ? 7f : 0.5f);
                if (myHips != null) Debug.Log($"[ToyTest] {_role}: to myself, my hips stand {myEnd:0.00} m over the ground after it, and were never lower than {myLow:0.00} on the way");
                Say(_role != "host" || HandstandBoard.Last.StartsWith("Handstand contest") && HandstandBoard.Last.Contains("You win"), $"told to everyone: \"{HandstandBoard.Last}\"");
            }
            Debug.Log(_bad == 0 ? "[ToyTest] done: 0 wrong" : $"[ToyTest] done: {_bad} wrong");
        }

        IEnumerator Guest(Vector3 spot)
        {
            var me = _me; var net = NetGame.Instance; me.Warp(spot + new Vector3(3f, 0.05f, 2f)); me.SetLook(270, 0);
            float until = Time.time + 300f, squash = 0, over = 0, lean = 0, wheel = 0, lastW = 0, feetUp = 0; int saw = 0, hands = 0; bool pogoTold = false, uniTold = false, handTold = false, mine = false; Toy toy = null; float stood = 0;
            float hipIdle = -1, hipLow = 9, busy = Time.time;      // (how high their hips are over the ground they stand on: between two handstands, and the lowest on their hands and coming down)
            float Hips(RemotePlayer p) { var an = p.body != null ? p.body.Animator : null; var h = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.Hips) : null; return h != null ? h.position.y - p.transform.position.y : -1f; }
            while (Time.time < until && !handTold)
            {
                yield return new WaitForEndOfFrame(); var o = net.Others.FirstOrDefault(); if (o == null) continue;
                float hip = Hips(o); if (hip > -0.99f || o.body != null)
                {
                    if (o.trick != 0 || o.airborne || o.swimming || o.body == null || o.body.Flopped) busy = Time.time;
                    if (Time.time - busy > 0.6f) hipIdle = hip;
                    if (hands == 2 && o.body != null && !o.body.Flopped) hipLow = Mathf.Min(hipLow, hip);
                }
                if (o.trick == 1)
                {
                    toy = Toy.ByKey(o.trickKey); saw |= 1; squash = Mathf.Max(squash, o.trickA); if (o.body != null) over = Mathf.Max(over, Quaternion.Angle(o.body.tumble, Quaternion.identity));
                }
                else if ((saw & 1) != 0 && !pogoTold && o.trick == 2) { pogoTold = true; Say(squash > 0.5f && over > 150f, $"saw them on the pogo stick: its spring squeezed up to {squash:0.00}, and them turned over {over:0} degrees in the air with it"); }
                if (o.trick == 2)
                {
                    var u = Toy.ByKey(o.trickKey); saw |= 2; lean = Mathf.Max(lean, Mathf.Max(Mathf.Abs(o.trickA), Mathf.Abs(o.trickB)));
                    if (u != null) { if (toy != u) { toy = u; lastW = u.WheelTurned; } wheel += Mathf.Abs(Mathf.DeltaAngle(lastW, u.WheelTurned)); lastW = u.WheelTurned; }
                }
                else if ((saw & 2) != 0 && !uniTold && o.trick == 3) { uniTold = true; Say(lean > 10f && wheel > 1500f, $"saw them on the unicycle: leaning up to {lean:0} degrees, its wheel turned {wheel:0} degrees in all"); }
                if (o.trick == Toy.Handstand)
                {
                    if (o.trickA > 0.5f && o.body != null) feetUp = Mathf.Max(feetUp, o.body.FeetUp);
                    if (o.trickA > 0.5f && stood <= 0) { stood = Time.time; hands++; if (hands == 2) Say(Mathf.Abs(hipIdle - o.body.HipHeight) < 0.04f + 0.05f * o.body.HipHeight, $"they fell off their hands and got up: their hips stand {hipIdle:0.00} m over the ground here (standing straight: {o.body.HipHeight:0.00})"); }
                    // their second handstand: I go up too, for four seconds, and come down: a contest
                    if (hands == 2 && !mine && Time.time - stood > 1f) { mine = true; StartCoroutine(MyHandstand()); }
                }
                else { if (stood > 0 && hands == 2 && !handTold && !me.Handstanding) { yield return new WaitForSeconds(1.5f); yield return new WaitForEndOfFrame(); handTold = true; float hipNow = Hips(o); Say(Mathf.Abs(hipNow - o.body.HipHeight) < 0.04f + 0.05f * o.body.HipHeight && hipLow > 0.15f * o.body.HipHeight, $"they came down off their hands onto their feet: their hips stand {hipNow:0.00} m over the ground, (standing straight: {o.body.HipHeight:0.00}), and were never lower than {hipLow:0.00} on the way"); Say(feetUp > 0.1f && HandstandBoard.Last.StartsWith("Handstand contest") && HandstandBoard.Last.Contains(" wins"), $"saw them on their hands, feet {feetUp:0.00} m up; I went up beside them for four seconds; told: \"{HandstandBoard.Last}\""); } stood = 0; }
            }
            Debug.Log(_bad == 0 ? "[ToyTest] guest done: 0 wrong" : $"[ToyTest] guest done: {_bad} wrong");
        }

        IEnumerator MyHandstand()
        {
            var me = _me; Controls.Press("handstand"); yield return new WaitForSeconds(0.8f); float t0 = Time.time; _pp = _pr = 0;
            while (me.HandUp && Time.time - t0 < 4f) { Steady(me.HandPitch, me.HandRoll); yield return null; }
            me.testBalance = Vector2.zero; Controls.Press("handstand");
        }
    }
}
