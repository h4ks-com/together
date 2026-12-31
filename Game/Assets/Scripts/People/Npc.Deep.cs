using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Together.Fly;
using Together.Town;
using Together.World;
using UnityEngine;
using TownHub = Together.Town.Town;

namespace Together.Build
{
    /// <summary>
    /// A ride on the underground, for people with the time their own: down the stairs of the station nearest the street, a
    /// train to another station, a look around up there, and home the same way. They walk every step of it from the
    /// street before the way down (how they get from here to there is the town's own journey, out of sight) and are
    /// in the train as anybody is: the train goes by the room's clock, so they are told of to the other games by where in
    /// it they are. The game that decides does the thinking.
    /// </summary>
    public partial class Npc
    {
        enum Trek { Leaving, Away, Walk, Wait, In, Ride, Out, Look }
        sealed class Outing
        {
            public Deep.Station from, to; public Deep.Trip trip; public Trek step; public int leg, i; public bool back, up; public string via; public List<Vector3> way; public Round train; public Vector3 seat, on; public float yaw, until, since; public int spot = -1;
            public Task<List<Vector2>> asked; public bool home, far, jump;
            public Deep.Ride Now => trip != null && leg < trip.rides.Count ? trip.rides[leg] : null;
        }
        Outing _outing;
        // the train they are in, by its name, where in it, and which way they look there
        string _in; Vector3 _inAt; float _inYaw;

        /// <summary>Out for a ride on the underground.</summary>
        public bool OnOuting => _outing != null;
        /// <summary>The train they are in, or null.</summary>
        public string Train => _in;
        /// <summary>Does one of the people of the street sit there?</summary>
        internal static bool Sits(Craft c, int spot) { foreach (var n in All) if (n != null && n._in != null && n._seated && n._in == c.key && (n._inAt - c.spots[spot].at).sqrMagnitude < 0.12f) return true; return false; }

        static Deep.Station _nearStreet;
        static Deep.Station StreetStation => _nearStreet ??= Deep.Stations.Length == 0 ? null : Deep.Nearest(StreetEnd(Vector3.zero) ?? Vector3.zero, out _);

        /// <summary>Is there time for a ride before the day wants them somewhere (or it is night)?</summary>
        bool RideDue(int t, Hours h, out Deep.Trip trip)
        {
            trip = null; if (!Deep.There || DeepRoad.One == null || _outing != null || StreetStation == null || who.job != NpcDoc.Jobs.None && WorkNow(h, t, out _)) return false;
            var a = StreetStation; var all = Deep.Stations.Where(s => s != a).Select(s => Deep.Between(a, s)).Where(x => x != null && x.rides.Count == 1 && x.takes < 420f).ToList(); if (all.Count == 0) return false; trip = all[UnityEngine.Random.Range(0, all.Count)];
            float real = 2 * (40f + trip.takes + (Deep.StairsLong(trip.On) + Deep.StairsLong(trip.Off)) / WalkSpeed) + 180f; int all2 = Mathf.CeilToInt(TheirMinutes(real)); if (all2 > 700) return false;
            for (int k = 0; k <= all2; k += 10) { int m = t + k; if (m >= 1440 || Night(m, h) || WorkNow(h, m, out _)) return false; } return true;
        }

        /// <summary>Off for a ride on the underground.</summary>
        internal void RideOut(Deep.Trip trip)
        {
            _outing = new Outing { from = trip.On, to = trip.Off, trip = trip, step = Trek.Leaving, since = Time.time }; _strollUntil = 0; Note($"[You are off for a ride: {trip.Words}, a look around there, and home again.]"); Debug.Log($"[People] {Name} is off by {trip.Words}");
            if (_town != null) TownLeave(); else LeaveStreet();
        }

        /// <summary>The ride is off, wherever they were: they are away, on their way back.</summary>
        void RideOff() { if (_outing == null) return; bool below = _outing.up; _outing = null; _in = null; _seated = false; _route = null; if (below) { _offStreet = true; _townDueAt = Time.time + 20f / Hurry; } }

        /// <summary>For a test: off they go, whatever the day says; and which part of the ride they are at.</summary>
        bool _rideTest;
        internal bool RideForTest(Deep.Trip t) { _rideTest = true; if (t == null) return false; if (!Here) who.look = "nobody"; if (!_placed) { _placed = true; _offStreet = true; } RideOut(t); return true; }
        internal string RideStep => _outing == null ? "" : _outing.step.ToString();

        // from the platform, the stairs and the train nobody walks off by the street's map
        bool OutThere => _outing != null && _outing.up;

        /// <summary>A step of their ride, each frame. False: not on one, or still walking off the street.</summary>
        bool Riding(float dt)
        {
            var o = _outing; if (o == null) return false; float speed = 0;
            switch (o.step)
            {
                case Trek.Leaving:
                    if (!_offStreet) { if (Time.time - o.since > 400f) _outing = null; return false; } o.step = Trek.Away; o.until = 0; o.far = o.jump = false; _town = null; return true;
                case Trek.Away:
                {
                    var s = o.trip.On;
                    // on foot over the land to the way down, all the way, in plain sight (only with no way over the land
                    // are they there a journey later, unseen, as it used to be)
                    if (!o.far && !o.jump) { o.far = true; if (FlatDistance(_pos, s.Front) < 3f) o.jump = true; else if (FarBegin(s.Front, "the way down to " + s.name + " station")) o.up = true; else { o.jump = true; o.until = Time.time + TownJourney; } }
                    if (_far != null) { int f = FarStep(dt, out speed); if (f == 0) break; if (f < 0) { o.jump = true; o.up = false; _offStreet = true; o.until = Time.time + TownJourney; return true; } }
                    else if (Time.time < o.until) return true;
                    o.leg = 0; _pos = s.Front; _offStreet = false; o.up = true; _route = null; _leaving = _townLeaving = false; _station = null; _following = null; o.way = Within(s, _pos, WaitAt(o.Now)); o.i = 0; o.step = Trek.Walk; return true;
                }
                case Trek.Walk:
                {
                    if (Engaged || _thinking) { Face(dt); break; }
                    if (o.i < o.way.Count) { speed = StepTo(o.way[o.i], dt, false, out bool there); if (there) o.i++; break; }
                    if (o.Now != null) { o.step = Trek.Wait; o.since = Time.time; break; }
                    // (up in the street: home, or a look around)
                    if (o.back) { if (o.via != null) Debug.Log($"[People] {Name} has come by train to {o.trip.Off.name}, for {o.via}"); else { Debug.Log($"[People] {Name} is back from {o.trip.On.name}"); Note("[You are back from your ride.]"); } _outing = null; _offStreet = true; _townDueAt = 0; FarHold(); return true; }      // (and home on foot from here: the day sees to it)
                    o.step = Trek.Look; o.until = Time.time + UnityEngine.Random.Range(150f, 260f) / Hurry; o.way = null; Note($"[You have come up into the street at {o.trip.Off.name} and take a look around.]"); Debug.Log($"[People] {Name} is at {o.trip.Off.name}"); break;
                }
                case Trek.Wait:
                {
                    Face(dt); var r = o.Now; var way = DeepRoad.One?.routes.FirstOrDefault(q => q.id == "deep-" + r.line.id); if (way == null || Time.time - o.since > 1500f) { RideOff(); return true; } if (Engaged || _thinking) break;
                    o.train = Round.All.FirstOrDefault(q => q != null && q.route == way && q.AtStop == r.onStop && q.Doors > 0.8f && q.LeavesIn > 4.5f); if (o.train == null) { if (!Near(6f)) { var to = Flat(way.At(way.stops[r.onStop].s) - _pos); if (to.sqrMagnitude > 0.1f) _yaw = Mathf.MoveTowardsAngle(_yaw, Quaternion.LookRotation(to).eulerAngles.y, 90f * dt); } break; }
                    var d = o.train.ToLocal(o.train.DoorOut(o.train.ToLocal(_pos))); float sd = Mathf.Sign(d.x), best = 9f; o.spot = -1; for (int i = 0; i < o.train.spots.Count; i++) { var p = o.train.spots[i]; if (!p.seat || o.train.Taken(i)) continue; float f = Mathf.Abs(p.at.z - d.z); if (f < best) { best = f; o.spot = i; } }
                    float z = o.spot >= 0 ? o.train.spots[o.spot].at.z : d.z + (d.z > 0 ? -1 : 1) * 1.3f; o.way = new List<Vector3> { new Vector3(2.3f * sd, d.y, d.z), new Vector3(0, d.y, d.z), new Vector3(0, d.y, z) }; o.i = 0; o.on = o.train.ToLocal(_pos); o.step = Trek.In; break;
                }
                case Trek.In: case Trek.Out:
                {
                    if (o.train == null) { RideOff(); return true; } if (o.step == Trek.In && o.i < 2 && Mathf.Abs(o.on.x) > 1.4f && o.train.Doors < 0.6f) { _in = null; o.way = Within(o.Now.on, _pos, WaitAt(o.Now)); o.i = 0; o.step = Trek.Walk; break; }
                    if (o.step == Trek.Out && o.i == 1 && Mathf.Abs(o.on.x) < 1f && o.train.Doors < 0.5f) { if (o.train.AtStop < 0) { RideOff(); return true; } break; }      // (shut in: they come home another way)
                    speed = StepIn(o, dt); if (o.i < o.way.Count) break;
                    if (o.step == Trek.In) { o.step = Trek.Ride; _seated = o.spot >= 0 && !o.train.Taken(o.spot); if (_seated) { _inAt = o.on = o.train.spots[o.spot].at; _inYaw = o.train.spots[o.spot].yaw; } Debug.Log($"[People] {Name} is in the train at {o.Now.on.name}"); break; }
                    Debug.Log($"[People] {Name} is out of the train at {o.Now.off.name}"); var s = o.Now.off; o.leg++; _in = null; o.way = Within(s, _pos, o.Now != null ? WaitAt(o.Now) : s.Front); o.i = 0; o.step = Trek.Walk; break;
                }
                case Trek.Ride:
                    if (o.train == null) { RideOff(); return true; }
                    if (o.train.AtStop == o.Now.offStop && o.train.Doors > 0.7f) { _seated = false; float sd = o.Now.off.open ? Mathf.Sign(o.train.ToLocal(WaitAt(o.Now, true)).x) : -1f; var d = o.train.ToLocal(o.train.DoorOut(new Vector3(sd * 0.5f, 0, o.on.z))); o.on = new Vector3(0, d.y, o.on.z); o.way = new List<Vector3> { new Vector3(0, d.y, d.z), new Vector3(2.4f * sd, d.y, d.z) }; o.i = 0; o.step = Trek.Out; }
                    break;
                case Trek.Look:
                {
                    if (_shouldWork && !_rideTest) o.until = 0; if (Engaged || _thinking) { Face(dt); break; }
                    if (o.way != null && o.i < o.way.Count) { speed = StepTo(o.way[o.i], dt, true, out bool there); if (there && ++o.i >= o.way.Count) o.since = Time.time + UnityEngine.Random.Range(12f, 35f) / Hurry; break; }
                    if (o.back) { o.trip = Deep.Between(o.to, o.from); if (o.trip == null) { RideOff(); return true; } o.step = Trek.Away; o.until = 0; o.far = o.jump = false; break; }
                    if (o.asked != null) { if (!o.asked.IsCompleted) break; var got = o.asked.IsFaulted ? null : o.asked.Result; o.asked = null; if (got == null || got.Count < 2) { o.since = Time.time + 3f; if (o.home) { o.way = new List<Vector3> { o.to.Front }; o.i = 0; o.back = true; } break; } o.way = got.Skip(1).Select(p => PlanDoc.World(p.x, p.y, 0)).ToList(); o.i = 0; o.back = o.home; break; }
                    Face(dt); if (Time.time < o.since && Time.time < o.until) break; var land = TownHub.One?.Land; if (land == null) break;
                    // (somewhere else near by; and when it is time, back to the way down)
                    var a = PlanDoc.Plan(_pos); var home = PlanDoc.Plan(o.to.Front); var goal = home; o.home = Time.time >= o.until; if (!o.home) { float w = UnityEngine.Random.value * Mathf.PI * 2, f = UnityEngine.Random.Range(10f, 34f); goal = home + new Vector2(Mathf.Cos(w), Mathf.Sin(w)) * f; if (!FarWays.Plain(land, goal)) break; } o.asked = Task.Run(() => land.Route(a, goal, null)); break;
                }
            }
            if (_in != null || o.step == Trek.Ride || (o.step == Trek.In || o.step == Trek.Out) && o.train != null)
            {
                if (o.train != null) { _in = o.train.key; _inAt = o.on; if (!_seated && speed < 0.05f && o.step == Trek.Ride) _inYaw = Mathf.MoveTowardsAngle(_inYaw, -90f, 120f * dt); _pos = o.train.ToWorld(_inAt); _yaw = o.train.TurnAt(_inAt) + _inYaw; } else _in = null;
            }
            _speedNow = Mathf.Lerp(_speedNow, speed, 1f - Mathf.Exp(-12f * dt)); return true;
        }

        // Valeyard Cross is a station like no other of the line, in the open: in by the main hall, onto platform 1, where the underground stops
        Vector3 WaitAt(Deep.Ride r, bool off = false) { var s = off ? r.off : r.on; if (!s.open) return r.Wait(who.num); var (at, rot, _) = StationOf(s.name); return at + rot * new Vector3(16.9f, Rail.Platform, -13f + who.num % 7 * 3.4f); }
        static List<Vector3> Within(Deep.Station s, Vector3 a, Vector3 b)
        {
            if (!s.open) return Deep.Inside(s, a, b); var (at, rot, _) = StationOf(s.name); var back = Quaternion.Inverse(rot); Vector3 p = back * (a - at), q = back * (b - at); const float F = Rail.Platform; const float lane = 18.6f; var l = new List<Vector3>();
            if (p.x > 30) { l.Add(new Vector3(47, F, 0)); l.Add(new Vector3(29, F, 0)); l.Add(new Vector3(lane, F, 0)); } else l.Add(new Vector3(lane, F, p.z)); if (q.x > 30) { l.Add(new Vector3(lane, F, 0)); l.Add(new Vector3(29, F, 0)); l.Add(new Vector3(47, F, 0)); } else l.Add(new Vector3(lane, F, q.z)); l.Add(q); return l.Select(v => at + rot * v).ToList();
        }
        /// <summary>A step toward a spot (over open ground at the ground's own height). What it answers is how fast.</summary>
        float StepTo(Vector3 to, float dt, bool ground, out bool there, float quick = 1f)
        {
            var d = Flat(to - _pos); there = d.magnitude < 0.12f; if (there) { if (!ground) _pos.y = to.y; return WalkSpeed; } if (ground && RailCross.Waits(_pos, d)) return 0; float step = Mathf.Min(Pace * quick * dt, d.magnitude), was = d.magnitude; _pos += d / was * step;
            if (ground) { var land = TownHub.One?.Land; if (land != null) _pos.y = land.At(PlanDoc.Plan(_pos)); } else _pos.y += (to.y - _pos.y) * step / was;
            _yaw = Mathf.LerpAngle(_yaw, Quaternion.LookRotation(d).eulerAngles.y, 1f - Mathf.Exp(-8f * dt)); return WalkSpeed;
        }
        /// <summary>The same in a train, in its own space.</summary>
        float StepIn(Outing o, float dt)
        {
            var e = o.way[o.i] - o.on; e.y = 0; float f = e.magnitude; if (f < 0.08f) { o.i++; return WalkSpeed; } o.on += e / f * Mathf.Min(f, Mathf.Max(Pace, 1.8f) * dt); o.on.y = Mathf.MoveTowards(o.on.y, o.way[o.i].y, dt); _inYaw = Mathf.LerpAngle(_inYaw, Mathf.Atan2(e.x, e.z) * Mathf.Rad2Deg, 1f - Mathf.Exp(-10f * dt)); return WalkSpeed;
        }

        /// <summary>Where they are on their ride, as they would say it.</summary>
        string RideWhere()
        {
            var o = _outing; var r = o.Now;
            switch (o.step) { case Trek.In: case Trek.Ride: case Trek.Out: return r == null ? "in the underground" : $"in the underground, on the way from {r.on.name} to {r.off.name}"; case Trek.Wait: return $"on the platform of {r.on.name} station, waiting for the train to {r.off.name}"; case Trek.Look: return $"out at {o.to.name}, having a look around near the station"; default: var s = Deep.StationAt(_pos); return s != null ? $"in {s.name} station" : $"by the way down to {o.trip.On.name} station"; }
        }
    }
}
