using System;
using System.Collections;
using System.Linq;
using Together.Build;
using Together.Player;
using UnityEngine;

namespace Together.Park
{
    /// <summary>
    /// Checking the skate park's riding (-tg-skatetest), silently and with nothing saved: a slab is hung high over the
    /// street, the park's pieces are stood on it (their riding surfaces only: no models are needed), and a skateboard, a
    /// BMX and the unicycle are ridden at them: how high a speed carries up a quarter pipe, out over its lip and back in,
    /// off a kicker, an ollie, flips, spins, falls, rails, a lip stall, a manual, the half pipe, the loop.
    /// </summary>
    public class SkateTest : MonoBehaviour
    {
        public static bool Asked() => Environment.GetCommandLineArgs().Contains("-tg-skatetest");

        int _bad;
        FirstPersonController _me; Transform _park; Vector3 _o; string _key; Ride _ride; string _id;
        void Say(bool ok, string what) { if (!ok) _bad++; Debug.Log("[SkateTest] " + (ok ? "ok: " : "WRONG: ") + what); }

        ParkPiece Piece(string id, float x, float z, float turn = 0f, float y = 0f) => ParkPiece.Bare("park_" + id, _park, _o + new Vector3(x, y, z), Quaternion.Euler(0, turn, 0));

        /// <summary>On this ride, here, facing this way, standing still.</summary>
        IEnumerator Put(string id, float x, float z, float heading = 0f, float y = 0f)
        {
            if (_me.Riding != null) _me.GetOff();
            if (_me.OnToy != null) _me.ToyOff();
            yield return null;
            var at = _o + new Vector3(x, y + 0.02f, z);
            // a new one every time: the last one lies wherever it was left, and a thing already set down keeps its own place
            if (_key != null) { HouseLayout.Apply(new HouseLayout.State { key = _key, id = _id, present = false }, true); _key = null; yield return null; }
            _key = HouseLayout.NewKey(); _id = id;
            HouseLayout.Apply(new HouseLayout.State { key = _key, id = id, present = true, pos = at, rot = Quaternion.Euler(0, heading, 0) }, true);
            yield return null;
            _me.Warp(at + Quaternion.Euler(0, heading, 0) * Vector3.left * 0.8f); _me.SetLook(heading, 0);
            _me.aiMove = Vector3.zero; _me.skBalance = false; _me.skLean = 0; _me.skHop = -1f; _me.skTrick = null; _me.skSpin = 0;
            yield return new WaitForSeconds(0.25f);
            _ride = Ride.ByKey(_key);
            if (id == "unicycle") { var toy = Placed.All.TryGetValue(_key, out var p) && p != null ? p.GetComponent<Together.Tricks.Toy>() : null; if (toy != null) _me.ToyOn(toy); }
            else if (_ride != null)
            {
                // (a board set down squarely points its nose to one side: turn it until its own heading is the one asked for)
                _ride.transform.rotation = Quaternion.Euler(0, Mathf.DeltaAngle(_ride.HeadingNow, heading), 0) * _ride.transform.rotation;
                _ride.transform.position = at;
                _me.GetOn(_ride, Ride.Rider);
                if (Mathf.Abs(Mathf.DeltaAngle(_ride.HeadingNow, heading)) > 1f) Debug.Log($"[SkateTest] WRONG (the test's own): the {id} points {_ride.HeadingNow:0} and not {heading:0}");
            }
            _me.SetLook(heading, 0);
            yield return null; yield return null;
        }

        /// <summary>Roll at this speed (set at once), then leave the keys alone.</summary>
        void Go(float speed) { _me.SkateSpeedForTest(speed); _me.aiMove = Vector3.zero; }

        IEnumerator Until(Func<bool> done, float most) { for (float t = 0; t < most && !done(); t += Time.deltaTime) yield return null; }

        Vector3 Here => _me.transform.position - _o;

        static string Role() { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-tg-skatetest"); return i >= 0 && i + 1 < a.Length && (a[i + 1] == "host" || a[i + 1] == "guest") ? a[i + 1] : "alone"; }

        /// <summary>Two games (-tg-skatetest host, -tg-skatetest guest): the host rides the park by the street (down its
        /// middle and up the quarter pipe at the end, then a kickflip on its floor), twice; the guest stands at the way in
        /// and says what it saw of that: the park itself, and the host on a ramp, in the air, the board turning.</summary>
        IEnumerator Pair(string role)
        {
            var net = Net.NetGame.Instance; bool guest = role == "guest";
            void Done() => Debug.Log(guest ? $"[SkateTest] guest done: {_bad} wrong" : $"[SkateTest] done: {_bad} wrong");
            float w0 = Time.realtimeSinceStartup; while (!Town.Town.Ready && Time.realtimeSinceStartup - w0 < 120f) yield return null;
            var town = Town.Town.One; var pad = Town.Town.Ready && town != null ? town.Plan.pads.FirstOrDefault(q => q.name == "the skate park") : null;
            if (pad == null) { Say(false, "no park by the street in this game"); Done(); yield break; }
            Vector3 W(float lx, float lz, float up) { var q = pad.At(lx, lz); return PlanDoc.World(q.x, q.y, pad.z + up); }
            float Yaw(float lx, float lz) { var d = pad.R * lx + pad.F * lz; return Mathf.Atan2(-d.x, -d.y) * Mathf.Rad2Deg; }
            Vector3 L(Vector3 world) { var l = pad.Local(PlanDoc.Plan(world)); return new Vector3(l.x, world.y - pad.z, l.y); }
            float until = Time.time + 70f; while (net.Others.Count() < 1 && Time.time < until) yield return null;
            if (net.Others.Count() < 1) { Say(false, "nobody else in the room"); Done(); yield break; }

            if (guest)
            {
                _me.Warp(W(0, -13.2f, 0.3f)); _me.SetLook(Yaw(0, 1), 0); yield return new WaitForSeconds(1.5f);
                int pieces = ParkPiece.All.Count(p => p != null && p.GetComponentInParent<Town.TownThing>() != null && pad.Out(PlanDoc.Plan(p.transform.position)) < 0.01f);
                int planned = town.Plan.props.Count(p => pad.Out(p.P) < 0.01f && ParkPiece.Is(p.kind));
                Say(pieces == planned && planned > 40, $"the guest's own park by the street: {pieces} pieces standing of {planned} in its plan");
                bool on = false, air = false, leant = false, grabbed = false; float flip = 0, high = 0, far = -99, seenAll = -1; float end = Time.time + 110f;
                while (Time.time < end && (seenAll < 0 || Time.time < seenAll + 4f))
                {
                    var o = net.Others.FirstOrDefault();
                    if (o != null && o.skate.on)
                    {
                        var sk = o.skate; var l = L(o.transform.position);
                        on = true; if (sk.air) air = true; else if (sk.up.y < 0.8f) leant = true;
                        flip = Mathf.Max(flip, Mathf.Abs(sk.flip)); high = Mathf.Max(high, l.y); far = Mathf.Max(far, l.x); if (sk.grab != 0) grabbed = true;
                    }
                    if (seenAll < 0 && on && air && leant && flip > 200f && high > 1.2f) seenAll = Time.time;
                    yield return null;
                }
                Say(on && leant && air && flip > 200f && high > 1.2f && far > 11f, $"what the guest saw of the host: on the park ({on}), leaning with a ramp's curve ({leant}), in the air ({air}), the board turned {flip:0} degrees under them, {high:0.00} m up at the highest, {far:0.0} m along the park at the furthest");
                Done(); yield return new WaitForSeconds(0.5f); Application.Quit(); yield break;
            }

            yield return new WaitForSeconds(9f);      // (the guest walks over to watch)
            for (int round = 0; round < 2; round++)
            {
                var w = W(-6f, 0f, Town.TownPlan.FloorTop); yield return Put("skateboard", w.x - _o.x, w.z - _o.z, Yaw(1, 0), w.y - _o.y);
                Go(6.5f); float hi = 0, farX = -99;
                for (float t = 0; t < 8f && _me.Riding != null; t += Time.deltaTime) { var l = L(_me.transform.position); hi = Mathf.Max(hi, l.y); farX = Mathf.Max(farX, l.x); if (farX > 11.6f && l.x < 6f) break; yield return null; }
                if (round == 0) Say(_me.Riding != null && hi > 1.3f, $"the host, down the middle of the park by the street: {hi:0.00} m up the quarter pipe at the far end, still on: {_me.Riding != null}");
                w = W(-8f, 3.2f, Town.TownPlan.FloorTop); yield return Put("skateboard", w.x - _o.x, w.z - _o.z, Yaw(1, 0), w.y - _o.y);
                Go(5f); yield return new WaitForSeconds(0.4f);
                int had = _me.SkateScore; _me.skHop = 0.6f; yield return Until(() => _me.SkateAir, 1f); _me.skTrick = "kickflip";
                yield return Until(() => !_me.SkateAir, 3f); yield return new WaitForSeconds(1.2f);
                if (round == 0) Say(_me.Riding != null && _me.SkateLast.StartsWith("Ollie + Kickflip"), $"the host, a kickflip on the park's floor: '{_me.SkateLast}', still on: {_me.Riding != null}");
                _me.SkateSpeedForTest(0);
            }
            if (_me.Riding != null) _me.GetOff();
            yield return new WaitForSeconds(6f);
            Done(); yield return new WaitForSeconds(0.5f); Application.Quit();
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            FirstPersonController.SkateOn = true; FirstPersonController.SkateTrace = true;
            yield return new WaitForSeconds(9f);
            _me = Media.Radio.LocalPlayer();
            Net.NetGame.AutoWalkPaused = true;
            _me.GetComponent<CharacterController>().enabled = true;
            _me.aiDriven = true;
            _o = new Vector3(60f, 140f, -60f);
            if (Role() != "alone") { yield return Pair(Role()); yield break; }
            Say(ParkPiece.Defs.Count >= 38, $"{ParkPiece.Defs.Count} pieces described");

            // a slab in the sky, out over the street, and the pieces on it (x across, z along: every run goes towards +z)
            _o = new Vector3(60f, 140f, -60f);
            _park = new GameObject("SkateTestPark").transform;
            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube); slab.name = "SkateTestSlab"; slab.transform.SetParent(_park);
            slab.transform.position = _o + new Vector3(0, -0.5f, 20f); slab.transform.localScale = new Vector3(160f, 1f, 120f);
            var rend = slab.GetComponent<Renderer>(); if (rend != null) rend.enabled = false;
            Say(Ride.Outside(_o), "the slab is out of doors");

            var qMid = Piece("quarter_mid", -60, 10);
            var qDeck = Piece("quarter_mid", -50, 10);
            Piece("kicker_big", -40, 6);
            Piece("rail_flat", -20, 6);
            var qStall = Piece("quarter_mid", -10, 10);
            Piece("halfpipe", 0, 12);
            Piece("rollin", 14f - 0.95f, -2.35f, 180); Piece("loop", 14, 2); Piece("loop", 76, 2);
            Piece("floor", 26, 4);
            Piece("bank_low", 36, 6);
            Piece("quarter_low", 46, 10);
            Piece("funbox", 56, 8);
            Piece("spine", 66, 8);
            Piece("quarter_tall", -70, 10);
            yield return new WaitForFixedUpdate(); yield return null;
            Physics.SyncTransforms();

            // ---------------- a board on the plain slab: the ground's own way; onto a ramp: mine
            yield return Put("skateboard", -60, -6);
            Say(_me.Riding != null && _me.SkateKind == FirstPersonController.SkateSet.Board && !_me.Skating, $"on the board on the plain slab: riding {_me.Riding != null}, as a {_me.SkateKind}, the ground's way of moving ({!_me.Skating})");

            // up a quarter pipe at 5 m/s: 1.27 m of height in that speed, the lip is at 1.75: up, round, and back out
            Go(5f); _me.aiMove = new Vector3(0, 0, 5f);
            yield return Until(() => _me.OnRamp, 4f); _me.aiMove = Vector3.zero;
            {
                // what is really there: straight down onto the middle of the curve, and along the slab into its foot
                var mid = qMid.transform.position;
                string seen = "";
                foreach (var h in Physics.RaycastAll(mid + new Vector3(0, 5f, -0.8f), Vector3.down, 6f)) seen += $" down: {h.collider.name} tri {h.triangleIndex} at y {h.point.y - _o.y:0.00} ridden {ParkPiece.Ridden(h, out _, out var sn)} n {sn};";
                foreach (var h in Physics.RaycastAll(mid + new Vector3(0, 0.1f, -4f), Vector3.forward, 6f)) seen += $" along: {h.collider.name} tri {h.triangleIndex} at z {h.point.z - mid.z:0.00} ridden {ParkPiece.Ridden(h, out _, out var sn2)} n {sn2};";
                Debug.Log($"[SkateTest] probe: on the ramp {_me.OnRamp}, skating {_me.Skating}, I am at {Here}, the ramp at {mid - _o}, speed {_me.RideSpeed:0.0}, cc grounded {_me.GetComponent<CharacterController>().isGrounded}, enabled {_me.GetComponent<CharacterController>().enabled};{seen}");
            }
            bool onIt = _me.OnRamp; float top = 0, upDot = 1f, hipsOut = 0; var body = Net.NetGame.Instance != null ? Net.NetGame.Instance.MyBody : null;
            float outS = 0;
            for (float t = 0; t < 4f && (_me.Skating || t < 0.3f); t += Time.deltaTime)
            {
                if (_me.Skating) outS = -_me.SkateVelocity.z;
                if (Here.y > top)
                {
                    top = Here.y; upDot = Vector3.Dot(_ride.transform.up, _me.Skate.up);
                    if (body != null && body.Animator != null && body.Animator.isHuman) hipsOut = Vector3.Dot(body.Animator.GetBoneTransform(HumanBodyBones.Hips).position - _me.transform.position, _me.Skate.up);
                }
                yield return null;
            }
            yield return new WaitForSeconds(0.3f);
            float back = outS;
            Say(onIt && top > 0.95f && top < 1.35f && back > 3.6f && _me.Riding != null && !_me.Skating, $"up a quarter pipe at 5 m/s: {top:0.00} m up its curve (1.27 m is all that speed holds), round, and back out at {back:0.0} m/s the other way; on the slab again the ground's way ({!_me.Skating})");
            Say(upDot > 0.97f, $"at the top the board lies on the curve (its up and the surface's agree to {Mathf.Acos(Mathf.Clamp01(upDot)) * Mathf.Rad2Deg:0} degrees){(body != null ? $", my hips {hipsOut:0.00} m out from it" : "")}");

            // at 7.6 m/s: out over the lip, straight up, and back down into the ramp
            yield return Put("skateboard", -60, -6);
            Go(7.6f); _me.aiMove = new Vector3(0, 0, 7.6f);
            yield return Until(() => _me.OnRamp, 4f); _me.aiMove = Vector3.zero;
            yield return Until(() => _me.SkateAir, 3f); bool flew = _me.SkateAir; float airTop = 0;
            for (float t = 0; t < 4f && _me.SkateAir; t += Time.deltaTime) { airTop = Mathf.Max(airTop, Here.y); yield return null; }
            bool backIn = _me.OnRamp && Here.z < 10.6f; string landed = _me.LastSkate;
            yield return Until(() => { if (_me.Skating) outS = -_me.SkateVelocity.z; return !_me.Skating; }, 4f); yield return new WaitForSeconds(0.2f);
            back = outS;
            Say(flew && airTop > 2.15f && airTop < 3.0f && backIn && _me.Riding != null && back > 4.5f, $"at 7.6 m/s: out over the lip to {airTop:0.00} m (the lip is at 1.75), back down into the ramp ({backIn}), out at {back:0.0} m/s; {landed}");

            // the same with the brake at the lip: over it and onto the deck
            yield return Put("skateboard", -50, -6);
            Go(7.6f); _me.aiMove = new Vector3(0, 0, 9f);
            yield return Until(() => _me.OnRamp, 4f); _me.aiMove = Vector3.zero;
            yield return Until(() => Here.y > 1.55f, 3f); _me.aiMove = new Vector3(0, 0, -1f);
            yield return Until(() => _me.SkateAir, 3f);
            yield return Until(() => !_me.SkateAir && _me.Skate.up.y > 0.9f, 4f); _me.aiMove = new Vector3(0, 0, -1f);
            Say(_me.Riding != null && Here.y > 1.7f && Here.z > 10.5f && _me.LastAirFor > 0.1f, $"the brake at the lip: over it and onto the deck ({Here.y:0.00} m up, {Here.z - 10f + 1.5f - 1.984f:0.00} m past the lip); {_me.LastSkate}");
            _me.SkateSpeedForTest(0);

            // off a kicker at 7 m/s
            yield return Put("skateboard", -40, -6);
            Go(7f); _me.aiMove = new Vector3(0, 0, 7f);
            yield return Until(() => _me.OnRamp, 4f); _me.aiMove = Vector3.zero; float into = Mathf.Abs(_me.SkateSpeed);
            yield return Until(() => _me.SkateAir, 4f); var from = Here; var v0 = _me.SkateVelocity;
            yield return Until(() => !_me.SkateAir, 4f); float flown = Here.z - from.z;
            {
                float g = FirstPersonController.SkateGravity, tick = (v0.y + Mathf.Sqrt(v0.y * v0.y + 2f * g * from.y)) / g, reach = v0.z * tick;
                float angle = Mathf.Atan2(v0.y, v0.z) * Mathf.Rad2Deg, should = Mathf.Sqrt(Mathf.Max(0f, into * into - 2f * g * 0.9f));
                Say(_me.Riding != null && Mathf.Abs(flown - reach) < 0.1f * reach + 0.15f && Mathf.Abs(_me.LastAirFor - tick) < 0.1f * tick && Mathf.Abs(angle - 43.6f) < 5f && Mathf.Abs(v0.magnitude - should) < 0.45f && flown > 2.5f,
                    $"off the big kicker, onto it at {into:0.0} m/s: left its lip at {v0.magnitude:0.0} m/s ({should:0.0} is what the climb leaves), {angle:0} degrees up (it is built at 43.6), {flown:0.0} m through the air in {_me.LastAirFor:0.00} s, {_me.LastAirHigh:0.00} m above the lip (that throw works out at {reach:0.0} m, {tick:0.00} s); still on the board: {_me.Riding != null}");
            }

            // ---------------- an ollie, flips, spins, falls
            yield return Put("skateboard", -30, -8);
            Go(4f); _me.aiMove = new Vector3(0, 0, 4f); yield return new WaitForSeconds(0.3f);
            _me.skHop = 0.6f; yield return Until(() => _me.SkateAir, 1f); yield return Until(() => !_me.SkateAir, 3f);
            float high = _me.LastAirHigh;
            _me.skHop = 0f; yield return Until(() => _me.SkateAir, 1f); yield return Until(() => !_me.SkateAir, 3f);
            Say(high > 1.35f && high < 1.7f && _me.LastAirHigh > 0.45f && _me.LastAirHigh < 0.7f && _me.Riding != null, $"an ollie held: {high:0.00} m up; tapped: {_me.LastAirHigh:0.00} m");
            yield return new WaitForSeconds(1f);

            int had = _me.SkateScore;
            _me.skHop = 0.6f; yield return Until(() => _me.SkateAir, 1f); _me.skTrick = "kickflip"; float flip = 0;
            for (float t = 0; t < 3f && _me.SkateAir; t += Time.deltaTime) { flip = Mathf.Max(flip, Mathf.Abs(_me.Skate.flip)); yield return null; }
            yield return new WaitForSeconds(1.1f);
            Say(_me.Riding != null && flip > 300f && _me.SkateLast.StartsWith("Ollie + Kickflip") && _me.SkateScore - had == 250, $"a kickflip: the board turned {flip:0} degrees under me, landed, and the run was '{_me.SkateLast}' ({_me.SkateScore - had} points: 125 for two tricks, doubled)");

            yield return Put("skateboard", -30, -8);
            Go(4f); _me.aiMove = new Vector3(0, 0, 4f); yield return new WaitForSeconds(0.3f);
            had = _me.SkateScore; _me.skHop = 0.6f; yield return Until(() => _me.SkateAir, 1f); _me.skSpin = 360f; _me.skTrick = "treflip";
            yield return Until(() => !_me.SkateAir, 3f); yield return new WaitForSeconds(1.1f);
            Say(_me.Riding != null && _me.SkateLast.Contains("360 Flip") && _me.SkateLast.Contains("+ 360") && _me.SkateScore > had, $"a 360 flip while turning right round: '{_me.SkateLast}'");

            // half done on landing: off it
            yield return Put("skateboard", -30, -8);
            Go(4f); _me.aiMove = new Vector3(0, 0, 4f); yield return new WaitForSeconds(0.3f);
            int falls = _me.SkateBails; _me.skHop = 0f; yield return Until(() => _me.SkateAir, 1f); yield return new WaitForSeconds(0.38f); _me.DoTrick("kickflip");
            yield return new WaitForSeconds(1.2f); _me.aiMove = Vector3.zero;
            Say(_me.Riding == null && _me.SkateBails == falls + 1 && _me.GetComponent<CharacterController>().enabled, $"a kickflip begun too late: {_me.LastSkate}; off the board ({_me.Riding == null}), which lies {(_ride.transform.position - _me.transform.position).magnitude:0.0} m from me, {(_ride.transform.position.y - _o.y):0.00} m above the slab");
            yield return Until(() => !_me.Down && !_me.Airborne, 8f);

            // a quarter turn in the air: across the way I am going: off it
            yield return Put("skateboard", -30, -8);
            Go(4f); _me.aiMove = new Vector3(0, 0, 4f); yield return new WaitForSeconds(0.3f);
            falls = _me.SkateBails; _me.skHop = 0.6f; yield return Until(() => _me.SkateAir, 1f); _me.skSpin = 90f;
            yield return new WaitForSeconds(1.6f); _me.aiMove = Vector3.zero;
            Say(_me.Riding == null && _me.SkateBails == falls + 1, $"a quarter turn in the air: {_me.LastSkate}");
            yield return Until(() => !_me.Down && !_me.Airborne, 8f);

            // half a turn: landed rolling backwards, still on
            yield return Put("skateboard", -30, -8);
            Go(4f); _me.aiMove = new Vector3(0, 0, 4f); yield return new WaitForSeconds(0.3f); _me.aiMove = Vector3.zero;
            _me.skHop = 0.6f; yield return Until(() => _me.SkateAir, 1f); _me.skSpin = 180f;
            yield return Until(() => !_me.SkateAir, 3f); yield return null;
            Say(_me.Riding != null && _me.LastSkate.Contains("backwards"), $"half a turn: {_me.LastSkate}; still on: {_me.Riding != null}");

            // ---------------- a rail: on with the balance key, along it, off its end
            yield return Put("skateboard", -20, -3);
            Go(5f); _me.aiMove = new Vector3(0, 0, 5f); yield return Until(() => Here.z > 3.4f, 3f);
            _me.skBalance = true; _me.skHop = 0.25f;
            yield return Until(() => _me.Grinding, 2f); bool ground = _me.Grinding; float railY = Here.y, onAt = Here.z; string how = _me.LastSkate;
            yield return Until(() => !_me.Grinding, 4f); float offAt = Here.z; string left = _me.LastSkate;
            yield return Until(() => !_me.SkateAir, 3f); _me.skBalance = false; yield return new WaitForSeconds(1.2f);
            Say(ground && Mathf.Abs(railY - 0.4f) < 0.03f && offAt > 7.3f && _me.Riding != null && _me.SkateLast.Contains("50-50 Grind"), $"the flat rail: {how}; rode it from {onAt - 4.5f:0.0} m to its end ({offAt - 4.5f:0.0} m of 3) at {railY:0.00} m up; {left}; the run: '{_me.SkateLast}'");

            // ---------------- a stall on a quarter pipe's lip, and dropping back in
            yield return Put("skateboard", -10, -6);
            Go(6.35f); _me.aiMove = new Vector3(0, 0, 6.35f);
            yield return Until(() => _me.OnRamp, 4f); _me.aiMove = Vector3.zero; _me.skBalance = true;
            yield return Until(() => _me.Grinding, 3f); bool stalled = _me.Grinding; string st = _me.LastSkate; float lipY = Here.y;
            yield return new WaitForSeconds(0.8f); _me.skBalance = false;
            yield return Until(() => _me.OnRamp, 2f); bool droppedIn = _me.OnRamp;
            yield return Until(() => { if (_me.Skating) outS = -_me.SkateVelocity.z; return !_me.Skating; }, 4f); yield return new WaitForSeconds(0.2f);
            back = outS;
            Say(stalled && Mathf.Abs(lipY - 1.75f) < 0.05f && droppedIn && back > 3.5f && _me.Riding != null, $"the lip: {st} ({lipY:0.00} m up); let go: back into the ramp ({droppedIn}) and out at {back:0.0} m/s");
            yield return Put("skateboard", -10, -6);
            Go(6.35f); _me.aiMove = new Vector3(0, 0, 6.35f);
            yield return Until(() => _me.OnRamp, 4f); _me.aiMove = Vector3.zero; _me.skBalance = true;
            yield return Until(() => _me.Grinding, 3f); stalled = _me.Grinding; yield return new WaitForSeconds(0.5f);
            _me.aiMove = new Vector3(0, 0, 9f); yield return Until(() => !_me.Grinding, 1f); _me.skBalance = false; _me.aiMove = new Vector3(0, 0, -1f);
            yield return Until(() => !_me.SkateAir, 2f); yield return new WaitForSeconds(0.4f);
            Say(stalled && _me.Riding != null && Here.y > 1.7f && Here.z > 10.5f && Here.z < 11.5f, $"from the lip, Forward: onto the deck ({Here.y:0.00} m up, {Here.z - 10.484f:0.00} m past the lip), still on the board: {_me.Riding != null}; {_me.LastSkate}");
            _me.aiMove = Vector3.zero;
            yield return new WaitForSeconds(1f);

            // ---------------- a manual on the smooth floor
            yield return Put("skateboard", 26, 2);
            Go(4f); _me.aiMove = new Vector3(0, 0, 4f); _me.skBalance = true; yield return Until(() => _me.Manualing, 1f); bool man = _me.Manualing, onFloor = _me.OnRamp; float nose = 0;
            for (float t = 0; t < 0.9f; t += Time.deltaTime) { nose = Mathf.Max(nose, _me.Skate.nose); yield return null; }
            _me.skBalance = false; _me.aiMove = Vector3.zero; yield return new WaitForSeconds(1.2f);
            Say(man && nose > 10f && _me.SkateLast.StartsWith("Manual") && onFloor, $"on the smooth floor with the balance key: a manual, the nose {nose:0} degrees up; the run: '{_me.SkateLast}'; the floor is ridden my way ({onFloor})");

            // ---------------- the half pipe: pumping, higher each time
            yield return Put("skateboard", 0, 10.5f);
            Go(4f); _me.aiMove = new Vector3(0, 0, 99f); float first = 0, best = 0; int airs = 0; bool wasAir = false;
            for (float t = 0; t < 22f && _me.Riding != null; t += Time.deltaTime)
            {
                if (t < 2.5f) first = Mathf.Max(first, Here.y); best = Mathf.Max(best, Here.y);
                if (_me.SkateAir && !wasAir) airs++; wasAir = _me.SkateAir;
                if (_me.Skating && !_me.SkateAir && Mathf.Abs(_me.SkateSpeed) > 0.5f) _me.SetLook(Mathf.Atan2(_me.SkateVelocity.x, _me.SkateVelocity.z) * Mathf.Rad2Deg, 0);      // (looking the way I roll: no steering; in the air, no turning)
                _me.aiMove = new Vector3(0, 0, _me.Skating && !_me.SkateAir && _me.Skate.up.y > 0.75f ? 99f : 0f);
                yield return null;
            }
            _me.aiMove = Vector3.zero;
            Say(_me.Riding != null && best > 1.5f && best > first + 0.5f && airs >= 1, $"the half pipe, pumping for 22 s: {first:0.00} m up at first, {best:0.00} m at best (its lips are at 1.5), out over a lip {airs} times, still on: {_me.Riding != null}");

            // ---------------- the loop: from the roll-in, all the way round; too slowly, off it
            yield return Put("skateboard", 14f - 0.95f, -4.7f, 0f, 2.75f);
            Go(2f); float fastest = 0, loopTop = 0; bool upside = false;
            for (float t = 0; t < 9f && _me.Riding != null && Here.z < 5.5f; t += Time.deltaTime)
            {
                fastest = Mathf.Max(fastest, Mathf.Abs(_me.SkateSpeed)); loopTop = Mathf.Max(loopTop, Here.y); if (_me.Skating && _me.Skate.up.y < -0.8f) upside = true;
                yield return null;
            }
            Say(_me.Riding != null && upside && loopTop > 3.0f && Here.z > 5.4f && Mathf.Abs(Here.x - (14f + 0.95f)) < 0.5f, $"down the roll-in ({fastest:0.0} m/s at the bottom) and round the loop: upside down at the top ({upside}, {loopTop:0.00} m up), out the far side {Here.x - 14f:0.00} m across (its line ends 0.95 m across) at {_me.SkateSpeed:0.0} m/s");
            yield return Put("skateboard", 76f - 0.95f, -3);
            Go(5f); _me.aiMove = new Vector3(0, 0, 5f); yield return Until(() => _me.OnRamp, 3f); _me.aiMove = Vector3.zero; _me.SkateSpeedForTest(5f);
            yield return Until(() => _me.SkateAir || Here.z > 5f, 5f); bool fell = _me.SkateAir; loopTop = Here.y;
            yield return new WaitForSeconds(2f);
            Say(fell && loopTop < 3.1f, $"into the loop at 5 m/s: not enough to stay on, came away from it {loopTop:0.00} m up ({_me.LastSkate})");
            yield return Until(() => !_me.Down && !_me.Airborne, 8f);

            // ---------------- other shapes: each ridden over at 6 m/s without coming off
            foreach (var (name, x, z0, z1) in new[] { ("low bank", 36f, 0f, 6.2f), ("fun box", 56f, 0f, 13f), ("spine", 66f, 0f, 12f) })
            {
                yield return Put("skateboard", x, z0);
                Go(name == "spine" ? 7.5f : 6f); _me.aiMove = new Vector3(0, 0, 9f); float hi = 0; string spineHow = "";
                if (name == "spine")
                {
                    // Forward all the way: up out of it and back down the side I came up; the brake at the lip: over to the far side
                    yield return Until(() => _me.OnRamp, 3f); _me.aiMove = Vector3.zero;
                    yield return Until(() => _me.SkateAir, 3f); float lipZ = Here.z;
                    yield return Until(() => !_me.SkateAir, 4f); bool same = _me.Riding != null && Here.z < lipZ + 0.05f; float t0 = _me.LastAirHigh;
                    yield return Until(() => !_me.Skating, 4f);
                    Say(same && Here.z < lipZ - 1f, $"the spine, nothing held at its lip: {t0:0.00} m up and back down the side I came up ({same}), still on: {_me.Riding != null}");
                    yield return Put("skateboard", x, z0);
                    Go(7.5f); _me.aiMove = new Vector3(0, 0, 9f);
                    yield return Until(() => _me.OnRamp, 3f); _me.aiMove = Vector3.zero;
                    yield return Until(() => Here.y > 0.9f || _me.SkateAir, 3f); _me.aiMove = new Vector3(0, 0, -1f);
                    yield return Until(() => _me.SkateAir, 3f); lipZ = Here.z;
                    yield return Until(() => { hi = Mathf.Max(hi, Here.y); return !_me.SkateAir; }, 4f);
                    spineHow = $"with the brake at its lip: down the far side {Here.z - lipZ:0.00} m past the lip and {hi - Here.y:0.00} m below the top of the air; {_me.LastSkate}; ";
                    _me.aiMove = new Vector3(0, 0, 9f);
                }
                yield return Until(() => { hi = Mathf.Max(hi, Here.y); return Here.z > z1 || _me.Riding == null; }, 6f);
                _me.aiMove = Vector3.zero;
                Say(_me.Riding != null && Here.z > z1 && hi > 0.5f && (name != "spine" || _me.LastSkate.Contains("forwards")), $"the {name}: over it, {hi:0.00} m up at most, still on ({_me.Riding != null}); {spineHow}{_me.LastSkate}");
                _me.SkateSpeedForTest(0); yield return new WaitForSeconds(0.3f);
            }

            // ---------------- a BMX: up a quarter pipe and back, a hop, a barspin, a tailwhip
            yield return Put("bike_bmx", 46, -6);
            if (_ride == null) Say(false, "no BMX in this build");
            else
            {
                Go(4f); _me.aiMove = new Vector3(0, 0, 4f); yield return Until(() => _me.OnRamp, 4f); _me.aiMove = Vector3.zero; top = 0;
                for (float t = 0; t < 4f && _me.Skating; t += Time.deltaTime) { top = Mathf.Max(top, Here.y); outS = -_me.SkateVelocity.z; yield return null; }
                yield return new WaitForSeconds(0.3f);
                back = outS;
                Say(_me.Riding != null && top > 0.55f && top < 0.95f && back > 2.5f, $"a BMX up the low quarter pipe at 4 m/s: {top:0.00} m up, round and back at {back:0.0} m/s");
                yield return Put("bike_bmx", 46, -8);
                Go(5f); _me.aiMove = new Vector3(0, 0, 5f); yield return new WaitForSeconds(0.3f);
                had = _me.SkateScore; _me.skHop = 0.6f; yield return Until(() => _me.SkateAir, 1f); _me.skTrick = "barspin"; float bar = 0;
                for (float t = 0; t < 3f && _me.SkateAir; t += Time.deltaTime) { bar = Mathf.Max(bar, Mathf.Abs(_me.Skate.bar)); yield return null; }
                yield return new WaitForSeconds(1.1f);
                Say(_me.Riding != null && bar > 300f && _me.SkateLast.StartsWith("Bunny Hop + Barspin"), $"a hop {_me.LastAirHigh:0.00} m up with a barspin (the bars went round {bar:0} degrees): '{_me.SkateLast}'");
                Say(!_me.DoTrick("kickflip"), "a BMX cannot kickflip");
            }

            // ---------------- the unicycle: up a bank, a hop
            yield return Put("unicycle", 36, 1);
            if (!_me.OnUni) Say(false, "no unicycle in this build");
            else
            {
                Say(_me.SkateKind == FirstPersonController.SkateSet.Uni, "on the unicycle");
                // at a companion's pace (2.6 m/s) the bank is too steep to pedal up: some way up it, back down, still on
                _me.aiMove = new Vector3(0, 0, 3f); top = 0; bool ramp = false;
                for (float t = 0; t < 4.5f && _me.OnUni; t += Time.deltaTime) { top = Mathf.Max(top, Here.y); ramp |= _me.OnRamp; yield return null; }
                Say(_me.OnUni && ramp && top > 0.3f && top < 0.74f, $"the unicycle at a companion's pace up the low bank: on the ramp my way ({ramp}), {top:0.00} m up it (its deck is at 0.75) and back down, still on: {_me.OnUni}");
                // as a person pedals it (4.2 m/s): up and onto the deck
                yield return Put("unicycle", 36, 1);
                _me.uniWantForTest = 4.2f; Go(4.2f); top = 0; bool onDeck = false;
                for (float t = 0; t < 5f && _me.OnUni && !onDeck; t += Time.deltaTime) { top = Mathf.Max(top, Here.y); onDeck = Here.y > 0.74f && Here.z > 6.3f; yield return null; }
                _me.uniWantForTest = -1f; _me.aiMove = Vector3.zero;
                Say(_me.OnUni && onDeck, $"the unicycle as a person pedals it (4.2 m/s): up the low bank and onto its deck ({onDeck}, {top:0.00} m up), still on: {_me.OnUni}; leaning {_me.UniPitch:0} forward, {_me.UniRoll:0} to the side");
                yield return Put("unicycle", 26, 2);
                _me.skHop = 0.5f; yield return Until(() => _me.SkateAir, 1f); bool hopped = _me.SkateAir; yield return Until(() => !_me.SkateAir, 2f);
                Say(hopped && _me.LastAirHigh > 0.3f && _me.OnUni, $"a hop on the unicycle: {_me.LastAirHigh:0.00} m up, still on: {_me.OnUni}");
                _me.ToyOff();
            }

            // ---------------- the real things from the catalog: each set down, standing the right way round on what is ridden
            if (_me.Riding != null) _me.GetOff();
            if (_me.OnToy != null) _me.ToyOff();
            int right = 0; string notRight = ""; float worst = 0; string worstId = "";
            foreach (var d in ParkPiece.Defs.Values)
            {
                string key = HouseLayout.NewKey(); var at = _o + new Vector3(-40, 0, 60);
                HouseLayout.Apply(new HouseLayout.State { key = key, id = d.id, present = true, pos = at, rot = Quaternion.identity }, true);
                yield return null; yield return null;
                string no = null;
                if (!Placed.All.TryGetValue(key, out var thing) || thing == null) no = "not in the catalog";
                else
                {
                    var piece = thing.GetComponent<ParkPiece>();
                    Transform px = null, pz = null;
                    foreach (var t in thing.GetComponentsInChildren<Transform>(true)) { if (t.name.EndsWith("__at_px")) px = t; else if (t.name.EndsWith("__at_pz")) pz = t; }
                    int own = thing.GetComponentsInChildren<Collider>().Count(c => c.enabled && c.name != "ParkSurface");
                    var b = thing.Bounds; Vector3 lo = b.min - at, hi = b.max - at, dlo = d.min, dhi = d.min + d.size;
                    // (how far the model reaches past what is ridden: feet, fence posts, the loop's frame; and never short of it)
                    float over = Mathf.Max(Mathf.Max(dlo.x - lo.x, hi.x - dhi.x), Mathf.Max(dlo.z - lo.z, hi.z - dhi.z)), under = Mathf.Max(Mathf.Max(lo.x - dlo.x, dhi.x - hi.x), Mathf.Max(lo.z - dlo.z, dhi.z - hi.z));
                    float allow = d.id == "park_loop" ? 0.55f : 0.06f;
                    if (over > worst) { worst = over; worstId = d.id; }
                    if (piece == null) no = "no riding surface on it";
                    else if (px == null || pz == null) no = "no marks in its model";
                    else if ((thing.transform.InverseTransformPoint(px.position) - Vector3.right).magnitude > 0.02f || (thing.transform.InverseTransformPoint(pz.position) - Vector3.forward).magnitude > 0.02f)
                        no = $"its model is turned: its +x mark is at {thing.transform.InverseTransformPoint(px.position)}, its +z mark at {thing.transform.InverseTransformPoint(pz.position)}";
                    else if (own > 0) no = $"{own} of its model's own colliders still there";
                    else if (over > allow || under > 0.03f) no = $"its model reaches {over:0.00} m past what is ridden and stops {under:0.00} m short of it";
                    else if (Mathf.Abs(Together.Cooking.Wares.PriceOf(d.id) - d.price) > 0.01f) no = $"priced {Together.Cooking.Wares.PriceOf(d.id)} in the store, not {d.price}";
                }
                if (no == null) right++; else notRight += $" {d.id}: {no};";
                HouseLayout.Apply(new HouseLayout.State { key = key, id = d.id, present = false }, true);
                yield return null;
            }
            Say(right == ParkPiece.Defs.Count, $"{right} of {ParkPiece.Defs.Count} catalog pieces set down: a riding surface, the model the right way round on it (its +x and +z marks), no collider of the model's own, the store's price; the furthest a model reaches past what is ridden: {worst:0.00} m ({worstId}){notRight}");

            // ---------------- every piece: a collider, its lines to grind, nothing under the ground
            int solid = 0, lines = 0;
            foreach (var d in ParkPiece.Defs.Values) { if (d.Mesh.triangles.Length >= 6 && d.ridden + d.rails.Length > 0) solid++; lines += d.rails.Length; }
            Say(solid == ParkPiece.Defs.Count, $"{solid} of {ParkPiece.Defs.Count} pieces have something to ride or grind; {lines} lines to grind in all");

            // ---------------- the ready-made parks on the island: level, everything in them real, and ridden
            if (_me.Riding != null) _me.GetOff();
            if (_me.OnToy != null) _me.ToyOff();
            float w0 = Time.realtimeSinceStartup; while (!Town.Town.Ready && Time.realtimeSinceStartup - w0 < 90f) yield return null;
            var town = Town.Town.One;
            if (!Town.Town.Ready || town == null) Say(false, "the island does not stand: its skate parks not looked at");
            else
            {
                var pads = town.Plan.pads;
                Say(pads.Count == 2, $"{pads.Count} ready-made parks on the island: {string.Join(", ", pads.Select(q => $"{q.name} at {q.c.x:0},{q.c.y:0} on the map"))}");
                foreach (var pad in pads)
                {
                    float hx = pad.hw - Town.TownPlan.PadEdge, hz = pad.hd - Town.TownPlan.PadEdge;
                    // the ground: level under it and its edge, dry, nothing else standing on it
                    float off = 0, shore = 1e9f;
                    for (float lx = -pad.hw; lx <= pad.hw + 0.01f; lx += 1f) for (float lz = -pad.hd; lz <= pad.hd + 0.01f; lz += 1f) { var q = pad.At(lx, lz); off = Mathf.Max(off, Mathf.Abs(town.Land.At(q) - pad.z)); shore = Mathf.Min(shore, Town.TownPlan.Shore(q)); }
                    int houses = town.Plan.buildings.Count(b => pad.Out(b.Centre) < b.Reach), others = town.Plan.props.Count(p => pad.Out(p.P) < 0.01f && !ParkPiece.Is(p.kind) && p.kind != "city_bench_prom" && p.kind != "city_lamp_prom");
                    Say(off < 0.03f && shore > 8f && houses == 0 && others == 0, $"{pad.name}: its ground within {off * 100:0.0} cm of level over {pad.hw * 2:0} by {pad.hd * 2:0} m, {shore:0} m from the water at the nearest, {houses} buildings and {others} other things on it");
                    // its things: each a real one, where the plan put it, the right way round
                    var mine = town.Plan.props.Where(p => pad.Out(p.P) < 0.01f && ParkPiece.Is(p.kind)).ToList();
                    var real = ParkPiece.All.Where(p => p != null && p.GetComponentInParent<Town.TownThing>() != null && pad.Out(PlanDoc.Plan(p.transform.position)) < 0.01f).ToList();
                    int placed = 0;
                    foreach (var p in mine)
                    {
                        var want = PlanDoc.World(p.x, p.y, p.up); var front = PlanDoc.World(Mathf.Cos(p.rot * Mathf.Deg2Rad), Mathf.Sin(p.rot * Mathf.Deg2Rad), 0);
                        if (real.Any(r => r.def.id == p.kind && (r.transform.position - want).magnitude < 0.02f && Vector3.Angle(r.transform.forward, front) < 0.5f)) placed++;
                    }
                    int tiles = mine.Count(p => p.kind == "park_floor");
                    Say(placed == mine.Count && real.Count == mine.Count && tiles == Mathf.RoundToInt(hx * hz / 9f), $"{pad.name}: {mine.Count - tiles} pieces on {tiles} floor tiles in the plan, {real.Count} standing, {placed} where and as the plan says");
                    // the floor: from above, every spot of it is something to ride (a tile, or a piece on it); the ground shows nowhere
                    int spots = 0, bare = 0; float low = 1e9f;
                    for (float lx = -hx + 0.25f; lx < hx; lx += 0.5f) for (float lz = -hz + 0.25f; lz < hz; lz += 0.5f)
                    {
                        var q = pad.At(lx, lz); spots++;
                        if (!Physics.Raycast(PlanDoc.World(q.x, q.y, pad.z + 9f), Vector3.down, out var hit, 12f, ~0, QueryTriggerInteraction.Ignore) || ParkPiece.Of(hit.collider) == null) bare++;
                        else low = Mathf.Min(low, hit.point.y - pad.z);
                    }
                    Say(bare == 0 && low > 0.04f, $"{pad.name}: of {spots} spots over its floor {bare} are bare ground; the lowest thing to ride is {low * 100:0} cm over the ground");
                }
                var sp = pads.FirstOrDefault(q => q.name == "the skate park"); var bp = pads.FirstOrDefault(q => q.name == "the beach skate park");
                Vector3 W(Town.TownPlan.Pad pad, float lx, float lz, float up) { var q = pad.At(lx, lz); return PlanDoc.World(q.x, q.y, pad.z + up); }
                float Yaw(Town.TownPlan.Pad pad, float lx, float lz) { var d = pad.R * lx + pad.F * lz; return Mathf.Atan2(-d.x, -d.y) * Mathf.Rad2Deg; }
                Vector3 L(Town.TownPlan.Pad pad) { var l = pad.Local(PlanDoc.Plan(_me.transform.position)); return new Vector3(l.x, _me.transform.position.y - pad.z, l.y); }
                if (sp == null) Say(false, "no park by the street");
                else
                {
                    // down its middle: over the fun box, up the tall quarter pipe at the far end, and back
                    var w = W(sp, -6f, 0f, Town.TownPlan.FloorTop); yield return Put("skateboard", w.x - _o.x, w.z - _o.z, Yaw(sp, 1, 0), w.y - _o.y);
                    Go(6.5f); float hi2 = 0, farX = -99; bool rode = false;
                    for (float t = 0; t < 8f && _me.Riding != null; t += Time.deltaTime) { var l = L(sp); hi2 = Mathf.Max(hi2, l.y); farX = Mathf.Max(farX, l.x); rode |= _me.OnRamp; if (farX > 11.6f && l.x < 6f) break; yield return null; }
                    var e = L(sp);
                    Say(_me.Riding != null && rode && hi2 > 1.3f && farX > 11.6f && e.x < 6.1f && Mathf.Abs(e.z) < 1.2f, $"the street's park, down its middle at 6.5 m/s: over the fun box, {hi2:0.00} m up the tall quarter pipe at the far end and back to {e.x:0.0} m along, {e.z:0.00} m off the line, still on: {_me.Riding != null}; {_me.LastSkate}");
                }
                if (bp == null) Say(false, "no park by the beach");
                else
                {
                    // from the roll-in's deck: down it, round the loop, and on up the tall quarter pipe at the end
                    var w = W(bp, -3.35f, 8f, Town.TownPlan.FloorTop + 2.75f); yield return Put("skateboard", w.x - _o.x, w.z - _o.z, Yaw(bp, 1, 0), w.y - _o.y);
                    Go(2f); bool up2 = false; float top2 = 0, fast = 0;
                    for (float t = 0; t < 9f && _me.Riding != null && L(bp).x < 6.5f; t += Time.deltaTime) { var l = L(bp); top2 = Mathf.Max(top2, l.y); fast = Mathf.Max(fast, Mathf.Abs(_me.SkateSpeed)); if (_me.Skating && _me.Skate.up.y < -0.8f) up2 = true; yield return null; }
                    var e = L(bp); float wall = 0;
                    for (float t = 0; t < 6f && _me.Riding != null; t += Time.deltaTime) { var l = L(bp); if (l.x > 14.5f) wall = Mathf.Max(wall, l.y); if (wall > 0.5f && l.x < 12f) break; yield return null; }
                    Say(_me.Riding != null && up2 && top2 > 3.0f && e.x >= 6.5f && Mathf.Abs(e.z - 6.1f) < 0.5f && wall > 0.8f, $"the beach park: down the roll-in ({fast:0.0} m/s) and round the loop (upside down: {up2}, {top2:0.00} m up), out {e.z:0.00} m across (its line ends at 6.10), on up the tall quarter pipe at the end ({wall:0.00} m up it), still on: {_me.Riding != null}; {_me.LastSkate}");
                }
                if (_me.Riding != null) _me.GetOff();
            }

            Debug.Log($"[SkateTest] done: {_bad} wrong");
            yield return new WaitForSeconds(0.5f);
            Application.Quit();
        }
    }
}
