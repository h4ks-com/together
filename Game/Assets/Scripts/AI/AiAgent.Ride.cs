using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.AI
{
    /// <summary>Bicycles, boards and scooters: she gets on one out of doors, rides where she would have walked (walking
    /// to a place, following someone), hops on behind someone, and gets off at a door or when she has arrived.</summary>
    public partial class AiAgent
    {
        static IEnumerable<JObject> RideTools() => new[]
        {
            Fn("ride", "Get on a bicycle, skateboard or scooter that is out of doors, or hop on with someone who is riding a tandem, a cargo bike or the flying bicycle (a seat behind and a basket in front). The flying bicycle you can ride yourself too: to anywhere far off it takes you through the air. Then walk_to and follow ride there instead of walking, much quicker.", ("thing", "which one (its name), or the person to hop on with; empty for the nearest")),
            Fn("get_off", "Get off what you are riding; it stays where you stop."),
        };
        static readonly HashSet<string> RideToolNames = new HashSet<string> { "ride", "get_off" };

        async Task<string> DoRide(string name, JObject a)
        {
            if (name == "get_off")
            {
                if (_me.Riding == null) return "you aren't riding anything";
                string was = _me.Riding.kind.name;
                for (float w = 0; w < 70f && _me.Riding != null && _me.Riding.InAir && _me.Steering; w += 0.2f) { _me.aiMove = Vector3.zero; _me.aiClimb = -1.8f; await Task.Delay(200); }      // (lands first)
                StopRiding();
                if (_me.Riding != null) return $"the {was} is {_me.Riding.Gap:0} metres up in the air: you can get off when it has landed";
                return $"you got off the {was}";
            }
            string want = ((string)a["thing"] ?? "").Trim().ToLowerInvariant();
            if (_me.OnRide) return $"you are already on the {_me.Riding.kind.name}: walk_to somewhere, or follow someone, and you ride there";
            // someone riding with room for one more
            var with = People().FirstOrDefault(p => want.Length > 0 && (p.name.ToLowerInvariant().Contains(want) || want.Contains(p.name.ToLowerInvariant())));
            Ride ride = null; int seat = Ride.Rider;
            if (with != null)
            {
                var rp = with.transform.GetComponent<RemotePlayer>();
                ride = rp != null ? Ride.ByKey(rp.rideKey) : null;
                if (ride == null) return $"{with.name} isn't riding anything";
                seat = ride.RoomFor(_me.transform.position);
                if (ride.Gap > 0.6f) return $"{with.name} is up in the air on the {ride.kind.name}: you can get on when they land";
                if (seat == 0) return $"there is no room for you on {with.name}'s {ride.kind.name}";
            }
            else
            {
                var me = _me.transform.position;
                var free = Ride.All.Where(r => r != null && r.kind != null && r.placed != null && !r.Taken(Ride.Rider) && !r.Taken(Ride.Wheeled) && Ride.Outside(r.transform.position) && !_net.HeldByOther(r.placed.key)).ToList();
                if (free.Count == 0) return Ride.All.Count > 0 ? "the ones there are are indoors or taken: they can only be ridden outside" : "there is no bicycle, board or scooter about";
                ride = free.Where(r => want.Length > 0 && (r.kind.name.Contains(want) || want.Contains(r.kind.name) || r.kind.id.Contains(want.Replace(' ', '_')) || (want.Contains("bike") || want.Contains("bicycle")) && !r.kind.Foot))
                    .OrderBy(r => (r.transform.position - me).sqrMagnitude).FirstOrDefault() ?? free.OrderBy(r => (r.transform.position - me).sqrMagnitude).First();
            }
            var t = new Target { name = "the " + ride.kind.name, kind = "thing", transform = ride.transform, point = ride.transform.position, placed = ride.placed, col = ride.GetComponentInChildren<Collider>() };
            var keep = _follow;
            if (Vector3.Distance(Flat(t.point), Flat(_me.transform.position)) > 2.2f)
            {
                var went = await WalkTo(t, 1.2f);
                if (!went.StartsWith("you are")) return went;
            }
            if (Vector3.Distance(Flat(ride.transform.position), Flat(_me.transform.position)) > 3f) return $"the {ride.kind.name} has gone off without you";
            if (ride.Taken(seat)) return $"someone got on the {ride.kind.name} before you";
            if (_me.Seated) _me.StandUp();
            _me.GetOn(ride, seat);
            if (!_me.OnRide) return $"you couldn't get on the {ride.kind.name}";
            _yaw = _me.Yaw; _follow = keep;
            return Ride.Carried(seat) ? $"you are {(seat == Ride.Third ? "in the basket in front" : "on the seat behind")} on the {ride.kind.name} with {with.name}, who is steering: you go where they go, until you get_off"
                : $"you are on the {ride.kind.name}: walk_to somewhere out of doors, or follow someone, and you ride there. get_off when you have had enough";
        }

        void StopRiding()
        {
            if (_me.Riding == null) return;
            _me.aiMove = Vector3.zero;
            if (_me.Riding.InAir && _me.Riding.Gap > 0.9f)
            {
                if (_me.Steering) _me.aiClimb = -1.6f;      // (down first: the next try gets off)
                return;
            }
            _me.GetOff();
            _yaw = _me.Yaw;
            _navDirtyAt = Mathf.Max(_navDirtyAt, Time.time + 2f);
        }

        /// <summary>Steering along the way on wheels: as fast as the bend ahead allows, off at a doorway.</summary>
        bool RideSteer(Vector3 pos)
        {
            if (!_me.Steering) { if (_me.OnRide) { StopRiding(); } return false; }      // (a passenger who wants to go somewhere gets off)
            var ride = _me.Riding;
            if (ride.kind.fly && FlySteer(pos, ride)) return true;
            while (_corner < _corners.Length - 1 && Vector3.Distance(Flat(_corners[_corner]), Flat(pos)) < 1.3f) _corner++;
            var to = Flat(_corners[Mathf.Min(_corner, _corners.Length - 1)] - pos);
            float rest = to.magnitude;
            for (int i = _corner + 1; i < _corners.Length; i++) rest += Vector3.Distance(_corners[i - 1], _corners[i]);
            float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            _yaw = Mathf.MoveTowardsAngle(_yaw, want, 260f * Time.deltaTime);
            float off = Mathf.Abs(Mathf.DeltaAngle(_me.transform.eulerAngles.y, want));
            float bend = 0;
            if (_corner < _corners.Length - 1) bend = Vector3.Angle(to, Flat(_corners[_corner + 1] - _corners[_corner]));
            float v = ride.kind.top * 0.85f;
            v = Mathf.Min(v, Mathf.Lerp(v, 1.5f, off / 60f));
            v = Mathf.Min(v, Mathf.Lerp(8f, 1.8f, bend / 80f) + to.magnitude * 0.6f);      // slower into a sharp corner
            v = Mathf.Min(v, 1.1f + rest * 0.7f);
            _me.aiMove = new Vector3(0, 0, v);
            _pitch = Mathf.MoveTowards(_pitch, 6f, 60f * Time.deltaTime);
            var fwd = Quaternion.Euler(0, _me.transform.eulerAngles.y, 0) * Vector3.forward;
            if (!Ride.Outside(pos + fwd * (ride.Front + 0.8f)) && off < 60f) { Debug.Log("[AI] gets off at the door"); StopRiding(); return false; }
            if ((pos - _lastPos).magnitude > 0.25f) { _lastPos = pos; _stuckFor = 0; }
            else _stuckFor += Time.deltaTime;
            if (_stuckFor > 2f) { Debug.Log("[AI] the bike is stuck: on foot from here"); StopRiding(); _stuckFor = 0; return false; }
            if (Time.time - _walkStarted > 75f) Finish("it was taking too long, so you stopped");
            return true;
        }

        /// <summary>On the flying bicycle, to anywhere more than a few streets off: up over the roofs, straight there, and
        /// down beside it. False: ride along the ground as any bicycle.</summary>
        bool FlySteer(Vector3 pos, Ride ride)
        {
            if (_corners == null || _corners.Length == 0) return false;
            var goal = _goal;
            for (int i = _corners.Length - 1; i >= 0 && !Ride.Outside(goal); i--) goal = _corners[i];
            var to = Flat(goal - pos); float d = to.magnitude;
            if (!_me.Flying)
            {
                if (d < 70f || !Ride.Outside(goal) || Physics.SphereCast(pos + Vector3.up * 1.5f, 1.2f, Vector3.up, out _, 24f, ~0, QueryTriggerInteraction.Ignore)) return false;
                _me.aiFly = true;
            }
            float gap = ride.Gap, above = pos.y - goal.y;
            _yaw = d > 1.5f ? Mathf.MoveTowardsAngle(_yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 120f * Time.deltaTime) : _yaw;
            var fwd = Quaternion.Euler(0, _me.transform.eulerAngles.y, 0) * Vector3.forward;
            bool wall = Physics.SphereCast(pos + Vector3.up * 0.9f + fwd * 1.6f, 1.2f, fwd, out _, 22f, ~0, QueryTriggerInteraction.Ignore);
            float v, up;
            if (d > 8f + above * 1.1f || above < -1f)                  // on the way
            {
                up = wall ? 3f : Mathf.Clamp((26f - gap) * 0.5f, -1.2f, 3f);
                v = wall ? 0.5f : gap < 9f ? 2.5f : 9.5f;
            }
            else { up = -Mathf.Clamp(gap * 0.4f, 0.6f, 2.4f); v = Mathf.Clamp(d * 0.45f, 0f, wall ? 0.5f : 4.5f); }
            _me.aiMove = new Vector3(0, 0, v); _me.aiClimb = up;
            _pitch = Mathf.MoveTowards(_pitch, 10f, 60f * Time.deltaTime);
            if ((pos - _lastPos).magnitude > 0.25f) { _lastPos = pos; _stuckFor = 0; }
            else _stuckFor += Time.deltaTime;
            if (Time.time - _walkStarted > 160f) { _me.aiMove = Vector3.zero; _me.aiClimb = -1.8f; if (gap < 1f) Finish("it was taking too long, so you landed"); }
            return true;
        }

        /// <summary>What they are riding, in words, or null.</summary>
        static string RidingWords(RemotePlayer rp)
        {
            var ride = rp != null ? Ride.ByKey(rp.rideKey) : null;
            if (ride == null || ride.kind == null) return null;
            string n = (ride.kind.id == "bike_bmx" ? "a BMX" : "a " + ride.kind.name);
            if (rp.rideSeat == Ride.Wheeled) return "wheeling " + n;
            if (Ride.Carried(rp.rideSeat)) return (rp.rideSeat == Ride.Third ? "sitting in the basket of " : "a passenger on ") + n + (ride.InAir ? $", {ride.Gap:0} metres up in the air" : "");
            if (ride.InAir) return $"flying {n}, {ride.Gap:0} metres up in the air";
            return "riding " + n + (ride.RoomFor(rp.transform.position) > 0 ? " (with room for you: ride, with their name)" : "");
        }

        string RideIdea(List<Target> people)
        {
            if (_me.OnRide) return $"you are on the {_me.Riding.kind.name}: ride somewhere, or get_off";
            if (people.Select(p => p.transform != null ? p.transform.GetComponent<RemotePlayer>() : null).Any(rp => rp != null && rp.rideKey != null && rp.rideSeat == Ride.Rider))
                return Ride.All.Any(r => r != null && r.placed != null && !r.Taken(Ride.Rider) && Ride.Outside(r.transform.position)) ? "someone is out riding: get on something yourself (ride) and go along with them" : null;
            if (UnityEngine.Random.value > 0.35f) return null;
            var near = Ride.All.FirstOrDefault(r => r != null && r.kind != null && r.placed != null && !r.Taken(Ride.Rider) && Ride.Outside(r.transform.position));
            return near != null ? $"go for a ride on the {near.kind.name} that is outside (ride, then walk_to the street or a place on it)" : null;
        }
    }
}
