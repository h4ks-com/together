using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Fly;
using Together.Net;
using UnityEngine;

namespace Together.AI
{
    /// <summary>Balloons, trams, boats: getting in (with somebody she follows, or by herself), getting out, and flying
    /// the balloon to a height and towards something.</summary>
    public partial class AiAgent
    {
        static IEnumerable<JObject> CraftTools() => new[]
        {
            Fn("get_aboard", "Get into something that carries people and is standing near you: a hot air balloon, a tram, a boat, a cable car. The first one into a balloon or a rowing boat steers it.", ("what", "which (balloon, tram, boat, cable car), or the name of a person who is already in one")),
            Fn("get_out", "Get out of the balloon, tram, boat or cable car you are in. A tram, boat or cable car that is going: say at which stop and you get off there by yourself.", ("at", "the stop to get off at, or 'next'; empty: right now")),
            Fn("steer", "Take the controls of the tram, canal boat, ferry or cable car you are in, or row the rowing boat.", ("do", "go, back, stop, ring the bell, or let go"), ("towards", "rowing only: a place, a person, or north / south / east / west"), ("seconds", "how long to keep going, 3 to 90")),
            Fn("fly_balloon", "When you are the one at the balloon's burner: go up, down, along. Say how high to go and which way.", ("height", "meters above the ground to rise or sink to; 0 lands"), ("towards", "a person, a place, or north / south / east / west; empty stays over the same spot"), ("seconds", "how long to keep going that way, 5 to 60")),
        };
        static readonly HashSet<string> CraftToolNames = new HashSet<string> { "get_aboard", "get_out", "fly_balloon", "steer" };

        float _helmHigh = -1; Vector3 _helmWay; float _helmUntil;

        static float FlatTo(Craft c, Vector3 p) => HullTo(c, p);

        async Task<string> DoCraft(string name, JObject a)
        {
            if (name == "steer") return await DoSteer(a);
            if (name == "get_out")
            {
                TubeOff("getting out"); SailOff("getting out");
                if (_me.Aboard == null) return "you aren't in anything";
                if (((string)a["at"] ?? "").Trim().Length > 0 && _me.Aboard is Together.Town.Round) return GetOffAt((string)a["at"]);
                if (_me.Aboard is Together.Town.Round && _me.Aboard.NotOff() != null) return GetOffAt("next");
                _offAt = -1;
                if (_me.Aboard is Together.Ships.Ship offShip) await ShipToGangway(offShip); if (_me.Aboard == null) return "you are off her";
                string was = _me.Aboard.label;
                if (!_me.Disembark(out var why)) return why;
                _yaw = _me.Yaw; _helmHigh = -1;
                if (_follow != null && _follow.transform != null && _follow.transform.GetComponent<RemotePlayer>()?.aboard != null) _follow = null;
                return $"you got out of the {was}";
            }
            if (name == "fly_balloon")
            {
                if (!(_me.Aboard is Balloon b)) return "you aren't in a balloon (get_aboard first)";
                if (!_me.AtHelm) { if (b.Steered) return "somebody else is at the burner"; _me.TakeSpot(b.HelmSpot); }
                float Num(string k, float or) => float.TryParse(((string)a[k] ?? "").Trim().TrimEnd('m'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : or;
                _helmHigh = Mathf.Clamp(Num("height", 40), 0, 900);
                string to = ((string)a["towards"] ?? "").Trim().ToLowerInvariant();
                _helmWay = to.StartsWith("north") ? Vector3.back : to.StartsWith("south") ? Vector3.forward : to.StartsWith("east") ? Vector3.left : to.StartsWith("west") ? Vector3.right : Vector3.zero;
                if (_helmWay == Vector3.zero && to.Length > 0) { var t = Find(to); if (t != null) _helmWay = Flat(t.point - b.transform.position).normalized; else return $"you don't know where {to} is"; }
                float sec = Mathf.Clamp(Num("seconds", 20), 5, 60); _helmUntil = Time.time + sec;
                await Wait(Mathf.Min(sec, 20), true);
                float h = b.Height();
                return b.Landed ? "you have landed" : _helmHigh < 1 ? $"you are coming down, {h:0} m to go" : $"you are {h:0} m up, {(b.Velocity.magnitude > 1 ? $"going {b.Velocity.magnitude:0} meters a second" : "hanging in the air")}";
            }
            if (_me.Aboard != null) return $"you are in the {_me.Aboard.label} already";
            string want = ((string)a["what"] ?? "").Trim().ToLowerInvariant();
            var me = _me.transform.position;
            var who = People().FirstOrDefault(p => want.Length > 0 && (p.name.ToLowerInvariant().Contains(want) || want.Contains(p.name.ToLowerInvariant())));
            var rp = who?.transform != null ? who.transform.GetComponent<RemotePlayer>() : null;
            Craft c = rp != null ? Craft.Find(rp.aboard) : null;
            if (rp != null && c == null) return $"{who.name} isn't in anything";
            if (c == null)
            {
                var near = Craft.ByKey.Values.Where(x => x != null && FlatTo(x, me) < 120f && Mathf.Abs(x.transform.position.y - me.y) < 12f).OrderBy(x => FlatTo(x, me)).ToList();
                c = near.FirstOrDefault(x => want.Length > 0 && (want.Contains(x.label) || x.label.Contains(want) || x.label.Split(' ').Any(w => w.Length > 3 && want.Contains(w)))) ?? (want.Length == 0 ? near.FirstOrDefault() : null);
                if (c == null && want.Length > 0) c = Craft.ByKey.Values.Where(x => x is Together.Town.Round || x is Together.Town.WheelCabin).FirstOrDefault(x => want.Contains(x.label) || x.label.Contains(want) || x.label.Split(' ').Any(w => w.Length > 3 && want.Contains(w)));      // (not here now, but one will come by its stop)
                if (c == null) return $"there is no {(want.Length > 0 ? want : "balloon, tram or boat")} near you";
            }
            return await GetAboard(c);
        }

        async Task<string> GetAboard(Craft c)
        {
            if (c is Together.Ships.Ship toShip) return await ShipAboard(toShip);
            var keep = _follow;
            var (one, none) = await WaitForOne(c); if (one == null) return none; c = one;
            if (!(c is Together.Town.WheelCabin) && FlatTo(c, _me.transform.position) > 3.2f)
            {
                var went = await WalkTo(new Target { name = "the " + c.label, kind = "thing", transform = c.transform, point = Grounded(c.transform.position), col = c.GetComponentInChildren<Collider>() }, 2.2f);
                if (!went.StartsWith("you are")) return went;
            }
            string no = c.Wait(); if (no != null) return no;
            if (_me.Seated) _me.StandUp();
            if (!_me.Board(c, c.helmFirst && !c.Steered ? c.HelmSpot : c.First(_me.transform.position))) return $"you couldn't get into the {c.label}";
            _follow = keep; _helmHigh = -1;
            return _me.AtHelm ? $"you are in the {c.label}, at the {(c is Balloon ? "burner: fly_balloon takes it up and along" : "oars: steer rows it")}" : $"you are in the {c.label}" + (c.Whereabouts() != null ? ", " + c.Whereabouts() : "") + (c is Together.Town.Round ? ". get_out says where to get off" : "");
        }

        /// <summary>Each frame: at the burner, what it takes to get where she said. True while she is aboard.</summary>
        bool CraftSteer()
        {
            var c = _me.Aboard; if (c == null) return false; if (c is Together.Ships.Ship outShip && ShipOut(outShip)) return true;
            if (_corners != null)      // (told to walk somewhere: out first, if that can be)
            {
                if (!_me.Disembark(out var why)) { Finish(why + " You are still in the " + c.label); return true; }
                return false;
            }
            _me.aiMove = Vector3.zero; _me.aiHelm = Vector3.zero;
            if (c is Together.Ships.Ship helmShip) ShipHelm(helmShip); if (c is Together.Town.Round rd) RoundTick(rd); if (_me.aiMove != Vector3.zero) return true;
            if (c is Together.Ships.Ship gunShip && GunnerSteps(gunShip)) return true;
            if (!_me.AtHelm || _me.Aboard == null) return true;
            if (!(c is Balloon) && !(c is Together.Ships.Ship)) SteerTick(c);
            if (c is Balloon b)
            {
                if (_helmHigh < 0) return true;
                float h = b.Height(), off = _helmHigh - h;
                float v = b.Velocity.y, want = Mathf.Clamp(off * 0.25f, -4f, 5f);
                _me.aiHelm.y = _helmHigh < 1 ? -1 : want > v + 0.3f ? 1 : want < v - 0.8f && off < -2 ? -1 : 0;
                if (Time.time < _helmUntil && h > 2) { _me.aiHelm.x = _helmWay.x; _me.aiHelm.z = _helmWay.z; }
                if (b.Landed && _helmHigh < 1) _helmHigh = -1;
            }
            return true;
        }

        /// <summary>Whoever she follows is in something: in with them; out of it: out too. True: nothing else to do.</summary>
        bool FollowAboard()
        {
            var rp = _follow.transform.GetComponent<RemotePlayer>(); if (rp == null) return false;
            var theirs = Craft.Find(rp.aboard); if (ShipFollow(rp, theirs) || DeepFollow(rp, theirs) || SailFollow(rp, theirs)) return true;
            if (_me.Aboard != null)
            {
                _lookAt = _follow.transform;
                if (theirs != _me.Aboard && Vector3.Distance(_follow.transform.position, _me.transform.position) < 60f) { _followPlanAt = Time.time + 1f; if (_me.Disembark(out _)) _yaw = _me.Yaw; }
                return true;
            }
            if (theirs == null) return false;
            if (theirs.Wait() != null && theirs.Velocity.magnitude > 1.2f) { _lookAt = _follow.transform; return true; }      // (gone without her: she waits where she is till they get off)
            if (FlatTo(theirs, _me.transform.position) > 5f) return false;      // (walk there first)
            _followPlanAt = Time.time + 0.8f;
            if (theirs.Wait() != null) return true;
            if (_me.Seated) _me.StandUp();
            if (_me.Board(theirs, theirs.First(_me.transform.position))) Observe($"You got into the {theirs.label} with {_follow.name}", 1);
            return true;
        }

        string AboardWords()
        {
            var c = _me.Aboard;
            string s = $"in the {c.label}" + (_me.AtHelm ? (c is Balloon ? ", at the burner, flying it" : ", steering it") : "");
            if (c is Balloon b) { float h = b.Height(), y = b.transform.position.y; s += b.Landed ? ", on the ground" : y > World.Clouds.Top ? $", {h:0} m up, above the clouds" : World.Clouds.Thick(b.transform.position) > 0 ? ", inside a cloud, everything white" : $", {h:0} m up in the air"; }
            else if (c.Whereabouts() is string at) s += ", " + at;
            else if (c.Velocity.magnitude > 0.5f) s += ", going along";
            var with = c.Aboard().Where(x => x.name != null).Select(x => x.name).ToList();
            return with.Count > 0 ? s + ", with " + string.Join(" and ", with) : s;
        }

        static string CraftWords(RemotePlayer rp)
        {
            var c = Craft.Find(rp.aboard); if (c == null) return null;
            bool helm = rp.aboardSpot >= 0 && rp.aboardSpot < c.spots.Count && c.spots[rp.aboardSpot].helm;
            string s = (helm ? c is Balloon ? "flying the " : "steering the " : "in the ") + c.label;
            if (c is Balloon b && !b.Landed) return s + $", {b.Height():0} m up";
            return s + (c.Wait() == null ? " (you could get in too: get_aboard)" : "");
        }

        static IEnumerable<Target> CraftTargets(Vector3 me) => Craft.ByKey.Values.Where(c => c != null && c.GetComponent<Build.Placed>() == null && FlatTo(c, me) < 150f && Mathf.Abs(c.transform.position.y - me.y) < 12f)
            .GroupBy(c => c.label).Select(g => g.OrderBy(c => FlatTo(c, me)).First())
            .Select(c => new Target { name = "the " + c.label, kind = "thing", transform = c.transform, point = c.transform.position, dist = FlatTo(c, me), col = c.GetComponentInChildren<Collider>() });
    }
}
