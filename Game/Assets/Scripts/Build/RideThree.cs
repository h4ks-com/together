using System.Collections;
using System.Linq;
using Together.Net;
using UnityEngine;

namespace Together.Build
{
    /// <summary>-tg-ridethree host|guest: three games on one flying bicycle, silent. The host rides it, two guests hop on
    /// (behind, and into the basket), they fly, and each game says what it sees.</summary>
    public class RideThree : MonoBehaviour
    {
        public static string Role()
        {
            var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-ridethree");
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            string role = Role();
            void Say(bool ok, string s) => Debug.Log($"[RideThree] {role} {(ok ? "ok" : "WRONG")}: {s}");
            yield return new WaitForSeconds(9f);
            var me = Media.Radio.LocalPlayer(); var net = NetGame.Instance;
            NetGame.AutoWalkPaused = true; me.GetComponent<CharacterController>().enabled = true; me.aiDriven = true;
            var big = StreetDoc.Home;
            var spot = PlanDoc.World((big.x0 + big.x1) / 2, Mathf.Min(big.y0, big.y1) - 4f, 0.05f);
            if (Physics.Raycast(spot + Vector3.up * 4, Vector3.down, out var gh, 9f, ~0, QueryTriggerInteraction.Ignore)) spot = gh.point;
            float t0 = Time.time; Ride ride = null;
            if (role == "host")
            {
                while (net.Others.Count() < 2 && Time.time - t0 < 90) yield return null;
                yield return new WaitForSeconds(3f);
                string key = HouseLayout.NewKey();
                net.SendHandPlace(new HouseLayout.State { key = key, id = "bike_swallow", present = true, pos = spot, rot = Quaternion.identity });
                yield return new WaitForSeconds(1f);
                ride = Ride.ByKey(key);
                if (ride == null) { Say(false, "no flying bicycle there"); yield break; }
                me.Warp(spot + Vector3.left * 1.2f); yield return null;
                ride.Use(me); Say(me.Steering, "riding it");
                t0 = Time.time; while (!(ride.Taken(Ride.Passenger) && ride.Taken(Ride.Third)) && Time.time - t0 < 40) yield return null;
                Say(ride.Taken(Ride.Passenger) && ride.Taken(Ride.Third), "one behind me and one in the basket");
                yield return new WaitForSeconds(1.5f);
                me.aiFly = true; me.aiClimb = 2.5f; me.aiMove = new Vector3(0, 0, 6f);
                for (float t = 0; t < 10f; t += Time.deltaTime) { me.SetLook(me.transform.eulerAngles.y + 10f, 0); yield return null; }
                Debug.Log("[RideThree] host " + ride.WingReport());
                Say(me.Flying && ride.Gap > 8f, $"{ride.Gap:0.0} m up with three on it");
                me.aiMove = Vector3.zero; me.aiClimb = -1.5f;
                t0 = Time.time; while (me.Flying && Time.time - t0 < 60) yield return null;
                yield return new WaitForSeconds(5f);
                Say(!me.Flying && !ride.Taken(Ride.Passenger) && !ride.Taken(Ride.Third), "landed, and both got off");
                me.GetOff();
                Debug.Log("[RideThree] done");
                yield break;
            }
            while (ride == null && Time.time - t0 < 150)
            {
                foreach (var o in net.Others) if (o != null && !string.IsNullOrEmpty(o.rideKey)) ride = Ride.ByKey(o.rideKey);
                yield return null;
            }
            if (ride == null) { Say(false, "saw nobody riding"); yield break; }
            yield return new WaitForSeconds(role == "guest2" ? 3f : 0.5f);
            me.Warp(ride.transform.position + Vector3.right * 1.3f); yield return null;
            string word = ride.Word(me); ride.Use(me); yield return null;
            Say(me.Riding == ride && Ride.Carried(me.RideSeat), $"\"{word}\": on it, seat {me.RideSeat}");
            float far = 0, foot = 0, hand = 0, up = 0; bool tried = false, held = true;
            t0 = Time.time;
            while (me.Riding != null && Time.time - t0 < 90)
            {
                yield return new WaitForEndOfFrame();
                if (Time.time - t0 < 1f) continue;
                far = Mathf.Max(far, Vector3.Distance(me.transform.position, ride.transform.position)); up = Mathf.Max(up, ride.Gap);
                if (net.MyBody != null && me.RideSeat == Ride.Passenger) { foot = Mathf.Max(foot, net.MyBody.RideMiss.x, net.MyBody.RideMiss.y); hand = Mathf.Max(hand, net.MyBody.leftHand.miss, net.MyBody.rightHand.miss); }
                if (!tried && ride.Gap > 6f) { tried = true; Debug.Log($"[RideThree] {role} sees: {ride.WingReport()}"); me.ToggleRideForTest(); held = me.Riding == ride; }
                if (tried && !ride.InAir && ride.Gap < 0.2f) { yield return new WaitForSeconds(1.5f); me.GetOff(); }
            }
            Say(tried && held && up > 8f && far < 0.05f, $"carried {up:0.0} m up, never more than {far:0.00} m from it; getting off up there refused: {held}");
            Say(foot < 0.06f && hand < 0.08f, $"feet miss by {foot:0.000}, hands by {hand:0.000} m");
            yield return new WaitForSeconds(0.5f);
            Say(me.transform.position.y - spot.y < 2.5f && me.Riding == null, $"on the ground again at {me.transform.position}");
        }
    }
}
