using System.Collections;
using System.Linq;
using Together.Cooking;
using Together.Player;
using UnityEngine;

namespace Together.Build
{
    /// <summary>-tg-ridetest: bicycles, boards and the scooter, silent. Each is put on the street, got on, ridden, steered
    /// and got off again; what its pieces do and where the rider's hands and feet end up is measured.</summary>
    public class RideTest : MonoBehaviour
    {
        int _bad;
        void Say(bool ok, string what) { if (!ok) _bad++; Debug.Log("[RideTest] " + (ok ? "ok: " : "WRONG: ") + what); }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            yield return new WaitForSeconds(9f);
            yield return Together.Talk.EmojiFrameTest.Run();
            _bad += Together.Talk.EmojiFrameTest.Wrong;
            var me = Media.Radio.LocalPlayer();
            var net = Net.NetGame.Instance;
            Net.NetGame.AutoWalkPaused = true;
            me.GetComponent<CharacterController>().enabled = true;
            bool hasGate = Kitchen.FrontGate(out var gate);
            var big = StreetDoc.Home;
            var spot = PlanDoc.World((big.x0 + big.x1) / 2, Mathf.Min(big.y0, big.y1) - 4f, 0.05f);
            if (Physics.Raycast(spot + Vector3.up * 4, Vector3.down, out var gh, 9f, ~0, QueryTriggerInteraction.Ignore)) spot = gh.point;
            Say(hasGate, $"the street is at {spot}, gate at {gate}");
            Say(Ride.Outside(spot), "the street is outside");
            me.aiDriven = true;      // (steered by the test)
            yield return null;
            Say(net.MyBody != null, "I have a body: " + (net.MyBody != null ? $"hips {net.MyBody.HipHeight:0.00} m, eyes {net.MyBody.EyeHeight:0.00} m" : "none"));
            // the clearest way along the street
            float heading = 0, far = 0;
            for (int d = 0; d < 360; d += 5)
            {
                var dir = Quaternion.Euler(0, d, 0) * Vector3.forward;
                float run = Physics.SphereCast(spot + Vector3.up * 0.8f, 0.5f, dir, out var rh, 80f, ~0, QueryTriggerInteraction.Ignore) ? rh.distance : 80f;
                if (run > far) { far = run; heading = d; }
            }
            Debug.Log($"[RideTest] the way along is {heading:0}, clear for {far:0} m");

            foreach (var id in new[] { "bicycle", "bike_road", "bike_mountain", "bike_bmx", "bike_kids", "bike_tandem", "bike_cargo", "bike_swallow", "skateboard", "longboard", "penny_board", "hoverboard", "scooter_kick" })
            {
                var ware = Wares.Get(Wares.Home + id);
                Flatpack.BoxSize(id, out var how);
                string key = HouseLayout.NewKey();
                HouseLayout.Apply(new HouseLayout.State { key = key, id = id, present = true, pos = spot, rot = Quaternion.identity }, true);
                yield return null;
                var ride = Ride.ByKey(key);
                if (ride == null || ride.kind == null) { Say(false, id + " can't be ridden"); continue; }
                // point it along the street
                ride.transform.rotation = Quaternion.Euler(0, heading - ride.HeadingNow, 0);
                HouseLayout.Apply(new HouseLayout.State { key = key, id = id, present = true, pos = spot, rot = ride.transform.rotation }, true);
                var b = ride.placed.Bounds;
                Say(ware != null && Mathf.Abs(b.min.y - spot.y) < 0.03f, $"{id}: sold as \"{ware?.name}\" at {Food.Money(ware?.price ?? 0)}, comes to {Flatpack.Word(id)}; stands {b.size.y:0.00} m high on the road");
                me.Warp(spot + Quaternion.Euler(0, heading, 0) * Vector3.left);
                yield return null;
                Say(ride.Word(me) == "ride", $"the word on it is \"{ride.Word(me)}\"");
                ride.Use(me);
                me.SetLook(heading, 0);
                Say(me.Steering, "got on");
                me.aiMove = new Vector3(0, 0, 99f);
                var from = me.transform.position;
                float worst = 0, worstHand = 0, worstWheel = 0; string mid = "";
                for (float t = 0; t < 3.2f; t += Time.deltaTime)
                {
                    me.SetLook(heading, 0);
                    yield return new WaitForEndOfFrame();
                    if (t < 1f || net.MyBody == null) continue;
                    worst = Mathf.Max(worst, net.MyBody.RideMiss.x, net.MyBody.RideMiss.y);
                    worstHand = Mathf.Max(worstHand, net.MyBody.leftHand.miss, net.MyBody.rightHand.miss);
                    worstWheel = Mathf.Max(worstWheel, ride.WheelOff);
                    if (mid == "" && t > 2f) mid = ride.Report();
                }
                Debug.Log("[RideTest]   " + mid);
                float went = (me.transform.position - from).magnitude;
                Say(went > 6f, $"rode {went:0.0} m in 3.2 s, going {me.RideSpeed:0.0} m/s");
                Say(worst < 0.04f, $"feet fall short by {worst:0.000} m at most");
                Say(worstHand < (ride.kind.board ? 0.2f : 0.07f), $"hands miss by {worstHand:0.000} m at most");
                Say(worstWheel < 0.05f, $"its wheels are within {worstWheel:0.000} m of the road");
                // a bend
                float y0 = me.transform.eulerAngles.y; float roll = 0;
                for (float t = 0; t < 0.8f; t += Time.deltaTime) { me.SetLook(me.transform.eulerAngles.y + 60f, 0); yield return null; roll = Mathf.Max(roll, Vector3.Angle(ride.transform.up, Vector3.up)); }
                float turned = Mathf.DeltaAngle(y0, me.transform.eulerAngles.y);
                Say(turned > 15f, $"turned {turned:0} degrees right in 0.8 s, leaning {roll:0}");
                if (ride.kind.fly)
                {
                    Debug.Log("[RideTest]   folded: " + ride.WingReport());
                    Say(ride.RoomFor(ride.transform.position) > 0 && ride.HasSecond && ride.HasThird, "room behind and in the basket");
                    float y1 = me.transform.position.y;
                    me.aiFly = true; me.aiClimb = 3f; me.aiMove = new Vector3(0, 0, 6f);
                    float w1 = 0, w2 = 0, hi = 0, lo = 99; float slow = 0; var sw = new System.Diagnostics.Stopwatch();
                    for (float t = 0; t < 9f; t += Time.deltaTime)
                    {
                        me.SetLook(me.transform.eulerAngles.y + 12f, 0);      // (round and round over the street)
                        yield return new WaitForEndOfFrame();
                        if (t < 2f) continue;
                        if (net.MyBody != null) { w1 = Mathf.Max(w1, net.MyBody.RideMiss.x, net.MyBody.RideMiss.y); w2 = Mathf.Max(w2, net.MyBody.leftHand.miss, net.MyBody.rightHand.miss); }
                        if (((int)(t * 10)) % 2 == 0) { var m = System.Text.RegularExpressions.Regex.Match(ride.WingReport(), @"up (-?[\d.]+), low (-?[\d.]+)"); if (m.Success) { hi = Mathf.Max(hi, float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)); lo = Mathf.Min(lo, float.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture)); } }
                        slow = Mathf.Max(slow, Time.deltaTime);
                    }
                    float up = me.transform.position.y - y1;
                    Debug.Log("[RideTest]   flying: " + ride.WingReport() + $"; wingtips between {lo:0.00} and {hi:0.00} m");
                    Say(me.Flying && up > 14f, $"climbed {up:0.0} m in 9 s");
                    Say(Mathf.Abs(ride.NeedleAt - ride.Gap) < 2f, $"the needle says {ride.NeedleAt:0.0} m, it is {ride.Gap:0.0} m up");
                    Say(w1 < 0.05f && w2 < 0.08f, $"in the air feet miss by {w1:0.000}, hands by {w2:0.000} m");
                    me.ToggleRideForTest(); yield return null;
                    Say(me.Riding == ride, "can't get off up there");
                    me.aiMove = Vector3.zero; me.aiClimb = 0; float sink = 0, t2 = 0, yb = me.transform.position.y;
                    me.aiClimb = -1.15f;
                    for (; t2 < 60f && me.Flying; t2 += Time.deltaTime) { sink = Mathf.Max(sink, me.Riding != null ? (yb - me.transform.position.y) / Mathf.Max(Time.deltaTime, 0.001f) : 0); yb = me.transform.position.y; yield return null; }
                    Say(!me.Flying && Mathf.Abs(me.transform.position.y - y1) < 1.5f, $"glided down in {t2:0} s, never faster than {sink:0.0} m/s");
                    yield return new WaitForSeconds(1.4f);
                    Debug.Log("[RideTest]   landed: " + ride.WingReport());
                    Say(ride.WingsOut == 0 && ride.WheelOff < 0.06f, $"wings folded, wheels within {ride.WheelOff:0.000} m of the ground (the wheel {ride.WheelLoose:0.000} m from its place on the frame; the frame at {ride.transform.position.y:0.000}, the ground under its two wheels at {ride.WheelGround:0.000}, under its middle at {ride.MiddleGround:0.000})");
                }
                me.aiMove = Vector3.zero;
                yield return new WaitForSeconds(1.2f);
                Say(Mathf.Abs(me.RideSpeed) < 0.1f, "stopped");
                yield return new WaitForEndOfFrame();
                Debug.Log("[RideTest]   standing: " + ride.Report());
                if (ride.kind.hover) Say(ride.Lift > 0.1f && ride.transform.position.y - ride.MiddleGround > 0.08f, $"hangs {ride.transform.position.y - ride.MiddleGround:0.000} m over the road");
                me.GetOff();
                if (ride.kind.hover) { yield return new WaitForSeconds(1.2f); Say(ride.Lift < 0.001f && Mathf.Abs(ride.transform.position.y - ride.MiddleGround) < 0.02f, $"let go of, it settles: {ride.transform.position.y - ride.MiddleGround:0.000} m over the road"); }
                yield return null;
                Say(me.Riding == null && me.GetComponent<CharacterController>().enabled && (HouseLayout.Current(key).pos - ride.transform.position).magnitude < 0.02f && Vector3.Angle(ride.transform.up, Vector3.up) < 0.5f, "off it again; it stands upright where it was left, and that is kept");
                HouseLayout.Apply(new HouseLayout.State { key = key, id = id, present = false }, true);
                yield return null;
            }
            // the hoverboard over water: ridden across the sea it stays on top of it
            {
                Vector3? sea = null; for (float r = 260; r < 5200 && sea == null; r += 60) for (int a = 0; a < 36 && sea == null; a++) { var p = Quaternion.Euler(0, a * 10, 0) * Vector3.forward * r; bool all = true; for (int k = 0; k < 6 && all; k++) { var q = p + Vector3.forward * 12f * k; q.y = World.BigLand.Sea; all = World.Water.Over(q, out float s0, out float b0) && s0 - b0 > 2.5f; } if (all) sea = p; }
                Say(sea != null, $"deep water to try it on: {sea}"); if (sea != null)
                {
                    var at = sea.Value; at.y = World.BigLand.Sea; World.Water.Over(at, out float top, out _); at.y = top + 0.02f; string key = HouseLayout.NewKey(); me.Warp(at + Vector3.up * 0.3f); HouseLayout.Apply(new HouseLayout.State { key = key, id = "hoverboard", present = true, pos = at, rot = Quaternion.identity }, true); yield return null; var ride = Ride.ByKey(key); ride.transform.rotation = Quaternion.Euler(0, -ride.HeadingNow, 0); ride.Use(me); me.SetLook(0, 0); Say(me.Steering, "got on over the water"); me.aiMove = new Vector3(0, 0, 99f); float lo = 9, hi = -9; var from = me.transform.position;
                    for (float t = 0; t < 7f; t += Time.deltaTime) { me.SetLook(0, 0); yield return null; if (t < 1.5f) continue; World.Water.Over(me.transform.position, out float s, out _); lo = Mathf.Min(lo, me.transform.position.y - s); hi = Mathf.Max(hi, me.transform.position.y - s); }
                    float went = (me.transform.position - from).magnitude; Say(went > 25f && lo > -0.12f && hi < 0.3f, $"rode {went:0} m over the sea, {lo:0.00} to {hi:0.00} m over it, {me.RideSpeed:0.0} m/s"); me.aiMove = Vector3.zero; me.GetOff(); yield return null; var gone = HouseLayout.Current(key); gone.present = false; HouseLayout.Apply(gone, true);
                }
            }

            // indoors: wheeled, not ridden
            var room = HousePlan.Rooms.Where(r => r.kind != "outdoor" && r.storey == HousePlan.Rooms[0].storey).OrderByDescending(r => r.box.size.x * r.box.size.z).First();
            var inside = new Vector3(room.box.center.x, room.Floor + 0.02f, room.box.center.z);
            string k2 = HouseLayout.NewKey();
            HouseLayout.Apply(new HouseLayout.State { key = k2, id = "bicycle", present = true, pos = inside, rot = Quaternion.identity }, true);
            me.Warp(inside + Vector3.right * 1f);
            yield return null;
            var bike = Ride.ByKey(k2);
            Say(bike.Word(me) == "wheel", $"in the {room.name} the word is \"{bike.Word(me)}\"");
            bike.Use(me);
            Say(me.Riding == bike && me.RideSeat == Ride.Wheeled && !me.OnRide, "wheeling it");
            me.aiMove = new Vector3(0, 0, 1.5f);
            var w0 = bike.transform.position;
            yield return new WaitForSeconds(0.8f);
            Say((bike.transform.position - me.transform.position).magnitude < 1f, $"it comes along ({(bike.transform.position - w0).magnitude:0.0} m)");
            me.aiMove = Vector3.zero;
            me.GetOff();
            yield return null;
            Say(me.Riding == null, "let go of it");
            Debug.Log(_bad == 0 ? "[RideTest] done: everything right" : $"[RideTest] done: {_bad} wrong");
        }
    }
}
