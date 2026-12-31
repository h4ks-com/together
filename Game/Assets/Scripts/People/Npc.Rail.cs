using System.Collections.Generic;
using System.Linq;
using Together.Fly;
using Together.Media;
using Together.Town;
using Together.World;
using UnityEngine;
using TownHub = Together.Town.Town;

namespace Together.Build
{
    /// <summary>
    /// People on the railway: the conductors of The Valeyard and The Swift, at work on their train (through the cars and back, a look at the tickets, at a
    /// door when it stops, the next stop called out), and anybody with the day free who goes round the coast on The Swift for the pleasure of it. They come to
    /// Valeyard Cross as they come to anything, on foot or by the underground, go in by the main hall and over the bridges to their platform, and walk in
    /// at a door when the train stands there. A conductor whose train is far round the coast joins it at the next station it calls at. The game that decides does the
    /// thinking; the others are told where in which train they are (as on the underground, Npc.Deep.cs).
    /// </summary>
    public partial class Npc
    {
        enum Turn { Join, Walk, Wait, In, Aboard, Out, Leave }
        sealed class Railing
        {
            public Round train; public Turn step; public bool guest, over, first; public int stop = -1, i, spot = -1, home; public List<Vector3> way; public Vector3 on; public float until, since, target, pause; public bool has; public string called; public readonly Dictionary<string, float> seen = new Dictionary<string, float>();
        }
        Railing _rail; bool _railFirst = true; float _railNext;

        /// <summary>At work on a train, or out for a ride on one along the coast.</summary>
        public bool OnRailway => _rail != null;
        /// <summary>For a test: what they are at there.</summary>
        internal string RailStep => _rail == null ? "" : _rail.step + (_in != null ? " in " + _in : "");
        bool _railTest;
        /// <summary>For a test: to work on that train (or for a ride on it), from the street before Valeyard Cross; and their day there over.</summary>
        internal bool RailForTest(Round r, bool guest) { if (r == null || !Rail.Go) return false; if (!Here) who.look = "nobody"; _placed = true; _railTest = true; _outing = null; _far = null; _town = null; _pos = CrossFront; Come(r, guest); return true; }
        /// <summary>For a test: the long way to work, from the street's end to a spot of the land. What it says is how far they are: "train", "foot", or "there".</summary>
        internal string WayForTest(Vector3 to, bool begin)
        {
            if (begin) { if (!Here) who.look = "nobody"; _placed = true; _railTest = _rideTest = true; _outing = null; _far = null; _town = null; _rail = null; _pos = StreetEnd(Vector3.zero) ?? Vector3.zero; _offStreet = true; }
            if (_outing != null) return "train " + _outing.step; if (_far != null) return "foot"; if (FlatDistance(_pos, to) < 4f) return "there"; return FarBegin(to, "work", () => { _offStreet = true; }) ? "foot" : "lost";
        }
        internal void RailOver() { if (_rail != null) _rail.over = true; }
        bool Conductor => who.job == NpcDoc.Jobs.Conductor;
        /// <summary>The train they take: of those on the line, one where nobody else is at work yet (a guest: any), and of these the first to call at Valeyard Cross once they are there.</summary>
        Round MyTrain(bool guest, float away = 0)
        {
            var rt = RailTrack.One; if (rt == null) return null; bool steam = !guest && who.work != NpcDoc.TheSwift; var l = rt.trains.Where(r => r != null && r.Steam == steam).ToList(); if (l.Count == 0) l = rt.trains.Where(r => r != null).ToList();
            int Crew(Round r) => guest ? 0 : All.Count(n => n != null && n != this && n._rail != null && !n._rail.guest && n._rail.train == r);
            return l.OrderBy(Crew).ThenBy(r => Due(r, away + 80f)).FirstOrDefault();      // (from the street to the platform is a minute and more)
        }
        static float Due(Round r, float secs) { int stop = r.route.stops.FindIndex(s => s.name == CrossName); float due = r.Until(stop); while (due < secs) due += (float)r.route.Period; return due; }

        // ------------------------------------------------------------------ the stations on foot (each in its own frame: x across the tracks, z along them)

        static (Vector3 at, Quaternion rot, bool great) StationOf(string name) { var l = Rail.Loops[0]; var s = l.stops.First(q => q.name == name); return (l.At(s.s), RailStations.Frame(l, s), s.great); }
        /// <summary>From the street before a station to where one waits for a train, or (back) the other way round.</summary>
        static List<Vector3> StationWay(string name, bool steam, int who, bool back)
        {
            var (at, rot, great) = StationOf(name); const float F = Rail.Platform; float z = -14f + who % 7 * 4.2f; var l = new List<Vector3>();
            if (great)
            {
                l.Add(new Vector3(60, -0.4f, 0)); l.Add(new Vector3(47, F, 0)); l.Add(new Vector3(29, F, 0)); l.Add(new Vector3(17.2f, F, 0)); l.Add(new Vector3(17.2f, F, 44)); l.Add(new Vector3(19.37f, F, 44)); l.Add(new Vector3(19.37f, 6.6f, 32)); l.Add(new Vector3(19.37f, 6.6f, 30)); l.Add(new Vector3(7.83f, 6.6f, 30)); l.Add(new Vector3(7.83f, 6.6f, 32)); l.Add(new Vector3(7.83f, F, 44));
                if (!steam) { l.Add(new Vector3(5.6f, F, 42)); l.Add(new Vector3(5.6f, F, z)); }
                else { l.Add(new Vector3(7.3f, F, 47)); l.Add(new Vector3(7.3f, 6.6f, 58.5f)); l.Add(new Vector3(7.3f, 6.6f, 60)); l.Add(new Vector3(-7.3f, 6.6f, 60)); l.Add(new Vector3(-7.3f, 6.6f, 58.5f)); l.Add(new Vector3(-7.3f, F, 46.5f)); l.Add(new Vector3(-5.6f, F, 44)); l.Add(new Vector3(-5.6f, F, z)); }
            }
            else
            {
                float g = -RailTrack.Podium; l.Add(new Vector3(27, g, 5)); l.Add(new Vector3(18.8f, g, 5)); l.Add(new Vector3(14.2f, F, 5)); l.Add(new Vector3(6.2f, F, 5)); if (!steam) l.Add(new Vector3(6.0f, F, z)); else { l.Clear(); l.Add(new Vector3(-6.0f, F, z + 9f)); l.Add(new Vector3(-6.0f, F, z)); }      // (the far platform: they come from along it)
            }
            var o = l.Select(p => at + rot * p).ToList(); if (back) o.Reverse(); return o;
        }
        /// <summary>The street before Valeyard Cross.</summary>
        static Vector3 CrossFront => StationWay(Rail.Loops[0].stops.First(s => s.great).name, false, 0, false)[0];
        static string CrossName => Rail.Loops[0].stops.First(s => s.great).name;

        // ------------------------------------------------------------------ the day

        /// <summary>A conductor's working day. True: it is seen to here.</summary>
        bool RailDay(bool work)
        {
            if (_rail != null) { if (!_rail.guest && !_railTest) _rail.over = !work; return true; }
            if (!Conductor || !work || !Rail.Go || RailTrack.One == null || !TownHub.Ready) return false; if (Busy) return true; var r = MyTrain(false); if (r == null) return false;
            if (_town != null) { TownLeave(); return true; }
            if (!_offStreet) { if (_railFirst && !_leaving) { } if (!_leaving) { Note($"[It is {Clock(NpcClock.NowMin)}: you set off for the station, to work on {r.route.name}.]"); LeaveStreet(); } return true; }
            if (Time.time < _townDueAt) return true;
            bool first = _railFirst; _railFirst = false; if (first) { _rail = new Railing { train = r, step = Turn.Join, first = true }; return true; }      // (the world has just started and they are at work already)
            var front = CrossFront; if (FlatDistance(front, _pos) < 4f) { Come(r, false); return true; }
            float walk = FlatDistance(front, _pos) * 1.3f; if (Deep.Quicker(_pos, front, walk, WalkSpeed, out float secs, true) == null) secs = walk / (WalkSpeed * (Unseen ? 7f : 1f)); secs = secs / Hurry + 90f; r = MyTrain(false, secs - 90f); float due = Due(r, secs);
            if (!FarFailed && due < secs + 420f && FarBegin(front, "Valeyard Cross", () => { _offStreet = true; FarHold(); })) return true;
            _rail = new Railing { train = r, step = Turn.Join, until = Time.time + TownJourney }; return true;      // (it is far round the coast: they join it where it calls next)
        }
        void Come(Round r, bool guest)
        {
            _rail = new Railing { train = r, guest = guest, step = Turn.Walk, stop = r.route.stops.FindIndex(s => s.name == CrossName), way = StationWay(CrossName, r.Steam, who.num, false), since = Time.time }; _rail.home = _rail.stop;
            _offStreet = false; _route = null; _leaving = _townLeaving = false; _station = null; _following = null; _goingTo = null; Debug.Log($"[People] {Name} goes in at Valeyard Cross for {r.route.name}");
        }

        /// <summary>Is there time for a round of the coast on The Swift (somebody whose day is their own)?</summary>
        bool CoastDue(int t, Hours h)
        {
            if (!Rail.Go || RailTrack.One == null || _rail != null || Conductor) return false; var r = MyTrain(true); if (r == null || r.Steam) return false; float real = (float)r.route.Period * 1.6f + 2 * Mathf.Min(900f, FlatDistance(_pos, CrossFront) * 1.3f / WalkSpeed); int all = Mathf.CeilToInt(TheirMinutes(real)); if (all > 900) return false;
            for (int k = 0; k <= all; k += 10) { int m = t + k; if (m >= 1440 || Night(m, h) || WorkNow(h, m, out _)) return false; } return true;
        }
        bool _coast;      // (on the way to Valeyard Cross for a ride)
        /// <summary>Off for a round of the coast. The day calls this until they are in the station.</summary>
        bool CoastDay(bool work)
        {
            if (!_coast) return false; if (work || !Rail.Go) { _coast = false; return false; } if (_rail != null) return true; if (Busy) return true; if (_town != null) { TownLeave(); return true; } if (!_offStreet) { if (!_leaving) LeaveStreet(); return true; }
            if (Time.time < _townDueAt) return true; var front = CrossFront; if (FlatDistance(front, _pos) < 4f) { _coast = false; Come(MyTrain(true), true); return true; }
            if (FarFailed || !FarBegin(front, "Valeyard Cross", () => { _offStreet = true; FarHold(); })) { _coast = false; return false; } return true;
        }
        void CoastOut() { _coast = true; _strollUntil = 0; Note("[You are off to Valeyard Cross, for a round of the coast on The Swift.]"); Debug.Log($"[People] {Name} is off for a round of the coast"); }

        float _lead, _leadAt = -100f;
        /// <summary>How long the way to work takes somebody whose work is off the street, in seconds: they set out that much before their day begins.</summary>
        float Lead()
        {
            if (StoreStaff || WorksOnStreet || who.job == NpcDoc.Jobs.None) return 0; if (Time.time - _leadAt < 45f || _shouldWork || _far != null || _outing != null || _rail != null || !_placed) return _lead; _leadAt = Time.time;
            Vector3 to; if (Conductor) { if (!Rail.Go) return _lead = 0; to = CrossFront; } else { var b = TownOf(who.work); if (b == null) return _lead = 0; to = PlanDoc.World(b.x, b.y, b.z); }
            float walk = FlatDistance(_pos, to) * 1.25f; if (walk < 60f) return _lead; var t = Deep.Quicker(_pos, to, walk, WalkSpeed, out _, true);
            _lead = t == null ? walk / (WalkSpeed * 5f) + 20f : t.takes + 60f + (Deep.StairsLong(t.On) + Deep.StairsLong(t.Off)) / WalkSpeed + (FlatDistance(_pos, t.On.Front) + FlatDistance(t.Off.Front, to)) * 1.3f / (WalkSpeed * 5f); return _lead;
        }

        // ------------------------------------------------------------------ every frame

        /// <summary>A step of it. False: not on the railway.</summary>
        bool Railed(float dt)
        {
            var o = _rail; if (o == null) return false; float speed = 0; var r = o.train; if (r == null || RailTrack.One == null) { RailOff(true); return true; }
            switch (o.step)
            {
                case Turn.Join:
                {
                    _in = null; _offStreet = true; _speedNow = 0; if (o.over && !o.first) { RailOff(false); return true; } if (Time.time < o.until) return true;
                    if (o.first) { o.first = false; o.on = new Vector3(0, r.floor, r.DoorZ(who.num)); o.step = Turn.Aboard; _offStreet = false; Debug.Log($"[People] {Name} is at work in {r.route.name}"); break; }
                    int n = -1; float u = 1e9f; for (int i = 0; i < r.route.stops.Count; i++) { float k = r.Until(i); if (k > 6f && k < u) { u = k; n = i; } } if (n < 0 || u > 14f) return true;
                    var way = StationWay(r.route.stops[n].name, r.Steam, who.num, false); var me = Radio.LocalPlayer(); var spot = way[way.Count - 1]; if (me != null && FlatDistance(me.transform.position, spot) < 14f) return true;      // (nobody comes out of nowhere beside somebody)
                    o.stop = n; o.way = way; o.i = way.Count - 1; _pos = way[way.Count - 2]; _offStreet = false; o.step = Turn.Walk; o.since = Time.time; return true;
                }
                case Turn.Walk:
                    if (Engaged || _thinking) { Face(dt); break; } if (o.guest && _shouldWork && !_railTest) { RailOff(true); return true; }
                    if (o.i < o.way.Count) { speed = StepTo(o.way[o.i], dt, false, out bool there); if (there) o.i++; break; } o.step = Turn.Wait; o.since = Time.time; break;
                case Turn.Wait:
                {
                    if (o.over || Time.time - o.since > (float)r.route.Period + 120f) { Leave(o); break; } Face(dt); if (Engaged || _thinking) break;
                    if (r.AtStop != o.stop || r.Doors < 0.85f || r.LeavesIn < 6f) { if (!Near(6f)) { var to = Flat(r.route.At(r.route.stops[o.stop].s) - _pos); if (to.sqrMagnitude > 0.1f) _yaw = Mathf.MoveTowardsAngle(_yaw, Quaternion.LookRotation(to).eulerAngles.y, 90f * dt); } break; }
                    var d = r.ToLocal(r.DoorOutRail(r.ToLocal(_pos))); o.on = r.ToLocal(_pos); o.way = new List<Vector3> { new Vector3(-2.4f, d.y, d.z), new Vector3(-0.85f, r.floor, d.z), new Vector3(0, r.floor, d.z) }; o.i = 0; o.step = Turn.In; break;
                }
                case Turn.In: case Turn.Out:
                {
                    if (o.step == Turn.In && o.on.x < -1.6f && r.Doors < 0.6f) { _in = null; o.way = new List<Vector3> { _pos }; o.i = 1; o.step = Turn.Wait; break; }
                    if (o.step == Turn.Out && o.on.x > -1.1f && r.Doors < 0.6f) { if (r.AtStop < 0) { o.step = Turn.Aboard; o.has = false; } break; }
                    var e = o.way[o.i] - o.on; e.y = 0; float f = e.magnitude; if (f < 0.07f) { o.on.y = o.way[o.i].y; if (++o.i < o.way.Count) break; }
                    else { o.on += e / f * Mathf.Min(f, Mathf.Max(Pace, 1.6f) * dt); _inYaw = Mathf.LerpAngle(_inYaw, Mathf.Atan2(e.x, e.z) * Mathf.Rad2Deg, 1f - Mathf.Exp(-10f * dt)); speed = WalkSpeed; break; }
                    if (o.step == Turn.In) { o.step = Turn.Aboard; o.has = false; o.since = Time.time; Debug.Log($"[People] {Name} is in {r.route.name} at {r.route.stops[o.stop].name}"); break; }
                    _in = null; Debug.Log($"[People] {Name} is out of {r.route.name} at {r.route.stops[Mathf.Max(0, o.stop)].name}"); Leave(o); break;
                }
                case Turn.Aboard: speed = Aboard(o, r, dt); break;
                case Turn.Leave:
                    if (Engaged || _thinking) { Face(dt); break; } if (o.i < o.way.Count) { speed = StepTo(o.way[o.i], dt, false, out bool on); if (on) o.i++; break; } RailOff(false); return true;
            }
            if (o.step == Turn.Aboard || o.step == Turn.In || o.step == Turn.Out) { _in = r.key; _inAt = o.on; _pos = r.ToWorld(_inAt); _yaw = r.TurnAt(_inAt) + _inYaw; } else _in = null;
            _speedNow = Mathf.Lerp(_speedNow, speed, 1f - Mathf.Exp(-12f * dt)); return true;
        }

        // off the platform and out of the station by the way one comes in
        void Leave(Railing o)
        {
            string name = o.train.route.stops[Mathf.Clamp(o.stop, 0, o.train.route.stops.Count - 1)].name; o.way = StationWay(name, o.train.Steam, who.num, true); o.i = 0; o.step = Turn.Leave; _seated = false; _in = null;
            if (!StationOf(name).great) { o.way.RemoveAll(p => FlatDistance(p, _pos) > 60f); if (o.way.Count == 0) o.way.Add(_pos); }
        }
        /// <summary>Done with the railway: on foot from the street before Valeyard Cross, or, from anywhere else round the coast, home a journey later.</summary>
        void RailOff(bool gone)
        {
            var o = _rail; _rail = null; _in = null; _seated = false; _route = null; _offStreet = true; if (o == null) return; bool guest = o.guest; Debug.Log($"[People] {Name} is done with {o.train?.route.name}");
            if (!gone && FlatDistance(_pos, CrossFront) < 6f) { _townDueAt = 0; FarHold(); } else { var end = StreetEnd(Vector3.zero); if (end.HasValue) _pos = end.Value; _townDueAt = Time.time + TownJourney; }
            Note(guest ? "[You are back from your ride round the coast.]" : "[Your turn on the train is over.]");
        }

        /// <summary>In the train: at work, or in a seat by a window.</summary>
        float Aboard(Railing o, Round r, float dt)
        {
            int here = r.AtStop; if (here >= 0) o.stop = here; string next = r.route.stops[r.NextStop].name;
            if (Engaged || _thinking) { FaceIn(r, dt); return 0; }
            // off: a guest where they got in (once round), a conductor whose day is over at the first stop there is, on The Swift at Valeyard Cross
            bool off = here >= 0 && r.Doors > 0.8f && r.LeavesIn > 7f && (o.guest ? (here == o.home && Time.time - o.since > 90f) || _shouldWork && !_railTest && r.route.stops[here].name == CrossName : o.over && (r.Steam || r.route.stops[here].name == CrossName));
            if (off)
            {
                _seated = false; var d = r.ToLocal(r.DoorOutRail(o.on)); if (Mathf.Abs(d.z - o.on.z) > 0.15f) { if (o.on.y != r.floor) o.on = new Vector3(r.AisleAt(o.on.z), r.floor, o.on.z); return Along(o, r, d.z, dt); }
                o.way = new List<Vector3> { new Vector3(-0.85f, r.floor, d.z), new Vector3(-2.4f, d.y, d.z), new Vector3(-3.4f, d.y, d.z) }; o.i = 0; o.step = Turn.Out; if (!o.guest) Line("off"); return 0;
            }
            if (o.guest)
            {
                if (_seated) return 0; if (!o.has) { o.has = true; float best = 1e9f; for (int i = 0; i < r.spots.Count; i++) { var p = r.spots[i]; if (!p.seat || r.Taken(i)) continue; float f = Mathf.Abs(p.at.z - o.on.z) + (i * 7 + who.num) % 5; if (f < best) { best = f; o.spot = i; } } }
                if (o.spot < 0) return 0; var s = r.spots[o.spot]; if (Mathf.Abs(s.at.z - o.on.z) > 0.12f) return Along(o, r, s.at.z, dt); if (r.Taken(o.spot)) { o.has = false; o.spot = -1; return 0; } o.on = _inAt = s.at; _inYaw = s.yaw; _seated = true; return 0;
            }
            // ---- at work: at a door while it stands, else from one end to the other, a stop at everybody who sits there
            if (here >= 0)
            {
                float dz = r.ToLocal(r.DoorOutRail(o.on)).z; o.called = null; if (Mathf.Abs(dz - o.on.z) > 0.12f) return Along(o, r, dz, dt); float side = -0.55f; o.on.x = Mathf.MoveTowards(o.on.x, side, dt); _inYaw = Mathf.MoveTowardsAngle(_inYaw, -90f, 160f * dt);
                if (r.LeavesIn < 9f && r.LeavesIn > 1f && Time.time > _railNext) { _railNext = Time.time + 40f; if (Somebody(r, o.on, 25f) != null) Line("board"); } o.has = false; return 0;
            }
            if (o.called != next && r.Until(r.NextStop) < 26f) { o.called = next; if (Somebody(r, o.on, 25f) != null) Line("stop", 0, null, next); }
            var w = Somebody(r, o.on, 2.6f); if (w.HasValue && (!o.seen.TryGetValue(w.Value.name, out float when) || Time.time - when > 420f)) { o.seen[w.Value.name] = Time.time; o.pause = Time.time + 6f; Line("tickets", 0, w.Value.name); }
            if (Time.time < o.pause) { FaceIn(r, dt); return 0; }
            if (!o.has || Mathf.Abs(o.target - o.on.z) < 0.15f) { if (o.has) o.pause = Time.time + UnityEngine.Random.Range(5f, 16f) / Hurry; o.has = true; o.target = r.DoorZ(UnityEngine.Random.Range(0, 64)); return 0; }
            return Along(o, r, o.target, dt);
        }
        // the nearest player or companion in that train within so many meters of a spot in it
        (string name, Vector3 at)? Somebody(Round r, Vector3 on, float within)
        {
            (string, Vector3)? best = null; foreach (var b in Everybody()) { if (b.at == null || (b.at.position - _pos).sqrMagnitude > 1600f) continue; var l = r.ToLocal(b.at.position); if (Mathf.Abs(l.x) > 1.6f || Mathf.Abs(l.y - on.y) > 1.6f) continue; float d = Mathf.Abs(l.z - on.z); if (d < within) { within = d; best = (b.name, l); } } return best;
        }
        void FaceIn(Round r, float dt) { _yaw = r.TurnAt(_rail.on) + _inYaw; Face(dt); _inYaw = Mathf.DeltaAngle(r.TurnAt(_rail.on), _yaw); }
        /// <summary>A step along the train toward a spot of its length, by the aisle of each car (at one side, where a car has compartments).</summary>
        float Along(Railing o, Round r, float z, float dt)
        {
            float go = Mathf.Sign(z - o.on.z), want = r.AisleAt(o.on.z + go * 0.3f), step = Mathf.Max(Pace, 1.1f) * dt; o.on.y = r.floor;
            if (Mathf.Abs(want - o.on.x) > 0.04f) { o.on.x = Mathf.MoveTowards(o.on.x, want, step); _inYaw = Mathf.LerpAngle(_inYaw, want > o.on.x ? 90 : -90, 1f - Mathf.Exp(-6f * dt)); return WalkSpeed; }
            o.on.z = Mathf.MoveTowards(o.on.z, z, step); _inYaw = Mathf.LerpAngle(_inYaw, go > 0 ? 0 : 180, 1f - Mathf.Exp(-10f * dt)); return WalkSpeed;
        }

        /// <summary>Where they are, as they would say it.</summary>
        string RailWhere()
        {
            var o = _rail; var r = o.train; string at = r.AtStop >= 0 ? "standing at " + r.route.stops[r.AtStop].name : "on the way to " + r.route.stops[r.NextStop].name;
            return o.step switch { Turn.Aboard or Turn.In or Turn.Out => $"in the train {r.route.name}, {at}" + (o.guest ? ", for a ride round the coast" : ", at work as its conductor"), Turn.Wait => $"on the platform of {r.route.stops[Mathf.Max(0, o.stop)].name}, waiting for {r.route.name}", _ => $"in the station {r.route.stops[Mathf.Max(0, o.stop)].name}" };
        }
    }
}
