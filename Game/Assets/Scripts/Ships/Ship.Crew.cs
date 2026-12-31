using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Together.Fly;
using Together.Player;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>Orders from the wheel, the pilot who keeps her going by himself (holds a heading, or sails her to a harbor: round the land, tacking against the wind, clear of
    /// other ships, in to a berth), and the jobs that are done by hand: the capstan, the halyards, the braces, the plank, the bell.</summary>
    public partial class Ship
    {
        // ------------------------------------------------------------------ orders

        partial void GunsOrder(string what, string arg, ref string answer); partial void TradeOrder(string what, string arg, ref string answer);

        /// <summary>An order, wherever this game stands: "sails" full|half|furled (or one mast: "full fore"), "trim", "yards" degrees, "anchor" up|down, "heading" degrees or a point of the compass, "hold",
        /// "harbor" id or name, "waypoint", "stop" autopilot, "tie up", "cast off", "gate" open|shut, "plank" out|in, "bell", and the gunner's and the trader's own. What is answered.</summary>
        public string Order(string what, string arg = "")
        {
            what = (what ?? "").Trim().ToLowerInvariant(); arg = (arg ?? "").Trim(); int sp = what.IndexOf(' '); if (sp > 0) { arg = (what.Substring(sp + 1) + " " + arg).Trim(); what = what.Substring(0, sp); }
            if (Sinking) return "She is going down."; if (what == "harbour") what = "harbor"; if (what == "autopilot") what = arg.StartsWith("off") || arg.StartsWith("stop") ? "stop" : "hold"; bool mine = OfSailing(what, arg);
            if (!mine) { string said = null; GunsOrder(what, arg.ToLowerInvariant(), ref said); if (said == null) TradeOrder(what, arg, ref said); return said ?? $"Nobody aboard knows what \"{what}{(arg.Length > 0 ? " " + arg : "")}\" means."; }
            if (what == "waypoint" && _spotFor(out var p)) arg = p.x.ToString("0.0", Inv) + "," + p.z.ToString("0.0", Inv);
            if (Mine) return DoHere(what, arg, false); Say(NDo, key, w => { w.Put(what); w.Put(arg); }); return "";
        }
        static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;
        public void Do(string what, string arg = "") => Order(what, arg);
        bool OfSailing(string what, string arg) => what == "sails" || what == "sail" || what == "trim" || what == "yards" || what == "anchor" || what == "heading" || what == "hold" && !arg.StartsWith("fire") || what == "harbor" || what == "waypoint" || what == "stop" || what == "tie" || what == "cast" && !arg.Contains("hooks") && (Tied || _warping || Grappled == null) || what == "gate" || what == "plank" || what == "bell" || what == "hand";
        /// <summary>The waypoint nearest to the front of the list, as a place to sail to (set by the orders' screen).</summary>
        public static Func<Vector3?> WaypointNow; static bool _spotFor(out Vector3 p) { var w = WaypointNow?.Invoke(); p = w ?? default; return w.HasValue; }

        internal string DoHere(string what, string arg, bool aloud = true)
        {
            string low = arg.ToLowerInvariant(), said = Carry(what, arg, low); if (aloud && !string.IsNullOrEmpty(said)) SayHere(said); _moving = Time.time + 1.5f; return said;
        }
        string Carry(string what, string arg, string low)
        {
            switch (what)
            {
                case "sail": case "sails":
                {
                    float to = low.Contains("furl") || low.Contains("in") && !low.Contains("main") || low.Contains("off") || low.StartsWith("no") ? 0 : low.Contains("half") ? 0.5f : 1; var one = One(low); SetSails(to, one); string w = to == 0 ? "are rolled up" : to < 1 ? "are half open" : "are open"; if (one != null) return $"The {MastName(one)}'s sails {w}."; if (to > 0 && Tied) return "The sails are open, but she is still tied to the pier. Untie her first (in the orders)."; return to == 0 ? "The sails are rolled up." : to < 1 ? "The sails are half open." : "The sails are fully open.";
                }
                case "trim": AutoTrim = true; return "The sails are turned to the wind for you.";
                case "yards": if (!float.TryParse(low, System.Globalization.NumberStyles.Float, Inv, out float b)) return "Turn the sails how far?"; AutoTrim = false; foreach (var r in rigs) r.braceWant = Mathf.Clamp(b, -58, 58); return "";
                case "anchor":
                    if (Tied) return "She is still tied to the pier. Untie her first (in the orders)."; if (low.Contains("up") || low.Contains("weigh")) { if (!state.anchored) return "The anchor is up."; Raise(true); return Hands > 0 ? "Up comes the anchor." : "The anchor is coming up. It goes quicker with somebody turning the anchor winch."; }
                    if (Flying) return "The anchor doesn't reach the sea from up here."; if (state.anchored) return "The anchor is down."; float deep = ShipChart.Depth(_sea.x, _sea.z); if (deep > 75) return "It is too deep here: the anchor finds no bottom."; if (Mathf.Abs(Air.vF) > 4.5f) SetSails(0); if (PilotOn) PilotOff(); Raise(false); return "Down goes the anchor.";
                case "heading": { float? h = Compass(low); if (h == null) return "Which heading? A number of degrees, or north, southeast..."; return Hold(h.Value); }
                case "hold": return Hold(Yaw);
                case "stop": if (!PilotOn) return "The autopilot is off."; PilotOff(); return "Autopilot off.";
                case "harbor":
                {
                    var h = ShipHarbor.Of(arg) ?? ShipHarbor.All.FirstOrDefault(q => low.Length > 2 && (q.name.ToLowerInvariant().Contains(low) || low.Contains(q.name.ToLowerInvariant()))); if (h == null) return $"There's no harbor called {arg}."; if (Tied && state.harbor == h.id) return $"She lies at {h.name} already."; var b0 = h.Free(plan.length, key); return Go("harbor:" + h.id, Outside(h, b0.at, b0.yaw), $"Course set for {h.name}");
                }
                case "waypoint": { var xz = arg.Split(','); if (xz.Length < 2 || !float.TryParse(xz[0], System.Globalization.NumberStyles.Float, Inv, out float x) || !float.TryParse(xz[1], System.Globalization.NumberStyles.Float, Inv, out float z)) return "There's no waypoint on the map."; return Go("spot", new Vector3(x, 0, z), "Course set for the waypoint"); }
                case "tie": return TieUp();
                case "cast": return CastOff() ?? "She isn't tied to a pier.";
                case "gate": { bool open = !(low.Contains("shut") || low.Contains("close")); return Gate(open); }
                case "plank": PlankOut = !(low.Contains("in") || low.Contains("back")); return PlankOut ? "The plank is out." : "The plank is in.";
                case "bell": ShowAll("bell", ""); return "";
                case "hand": { var a = low.Split(':'); Hand(a[0], a.Length > 1 ? a[1] : "", a.Length > 2 ? a[2] : ""); return ""; }
            }
            return null;
        }
        Rigged One(string low) { if (rigs.Count < 2) return null; foreach (var r in rigs) if (r.m?.id != null && low.Contains(r.m.id.ToLowerInvariant())) return r; if (low.Contains("fore")) return rigs.OrderByDescending(r => Z(r)).First(); if (low.Contains("mizzen")) return rigs.OrderBy(r => Z(r)).First(); if (low.Contains("main")) return rigs.Count > 2 ? rigs.OrderBy(r => Z(r)).ElementAt(1) : rigs.OrderBy(r => Z(r)).First(); return null; }
        static float Z(Rigged r) => r.m?.foot != null ? r.m.foot[2] : 0;
        internal string MastName(Rigged r) { var l = rigs.OrderByDescending(Z).ToList(); int i = l.IndexOf(r); return l.Count < 2 ? "mast" : i == 0 ? "front mast" : i == l.Count - 1 ? "back mast" : "middle mast"; }
        static float? Compass(string s)
        {
            s = s.Replace("degrees", "").Replace("-", "").Replace(" ", ""); if (float.TryParse(s, System.Globalization.NumberStyles.Float, Inv, out float v)) return Mathf.Repeat(v, 360); string[] n = { "northeast", "southeast", "southwest", "northwest", "north", "east", "south", "west" }; float[] d = { 45, 135, 225, 315, 0, 90, 180, 270 }; for (int i = 0; i < n.Length; i++) if (s.Contains(n[i])) return d[i]; return null;
        }

        // ------------------------------------------------------------------ the pilot

        /// <summary>null: off. "hold": a heading (and a height, in the air). "harbor:id" and "spot": a way over the sea to there.</summary>
        string _pilot; float _heading; Vector3 _goal; List<Vector3> _way; Task<ShipChart.Course> _wayJob; readonly PilotModel _pm = new PilotModel(); float _steer, _steerAt, _saidLand, _saidTow, _found, _windThen, _pmSails; readonly List<Vector3> _leave = new List<Vector3>();
        public bool PilotOn => _pilot != null;
        /// <summary>What it is doing, in words (null: off).</summary>
        public string PilotWords
        {
            get
            {
                if (_pilot == null) return null; if (_pilot == "hold") return $"holding {Mathf.RoundToInt(_heading):000}° ({FirstPersonController.Heading(Quaternion.Euler(0, _heading, 0) * Vector3.forward)})"; string to = _pilot.StartsWith("harbor:") ? ShipHarbor.Of(_pilot.Substring(7))?.name ?? "the harbor" : "the waypoint"; float l = (_goal - _sea).magnitude; return $"sailing to {to}, {(l < 950 ? $"{l:0} m" : $"{l / 1000:0.0} km")} away";
            }
        }
        public string PilotGoal => _pilot; public IReadOnlyList<Vector3> PilotWay => _way;
        bool _let;      // (the keys that were down when the autopilot was given the wheel have been let go since)
        /// <summary>Does whoever stands at the wheel take it back from the autopilot? Only with a key pressed after it was switched on: one still held from before doesn't count.</summary>
        bool TakesOver(bool wheel, bool keys) { if (!PilotOn || !wheel) { _let = false; return false; } if (!keys) _let = true; return keys && _let; }
        public void PilotOff(string say = null) { if (_pilot == null) return; _pilot = null; _way = null; _wayJob = null; _pm.Fresh(); _leave.Clear(); if (say != null) SayMe(say); }
        string Hold(float heading)
        {
            if (Tied) return "She is still tied to the pier. Untie her first (in the orders)."; if (state.anchored) Raise(true); _pilot = "hold"; _let = false; _heading = Mathf.Repeat(heading, 360); _way = null; _wayJob = null; _leave.Clear(); _pm.Fresh(); _pm.line = _sea; _pmSails = 1; _holdHigh = High; AutoTrim = true; if (!Flying && SailWant < 0.2f) SetSails(1); return Flying ? $"Autopilot on: heading {_heading:0}°, {High:0} m up." : $"Autopilot on: heading {_heading:0}°.";
        }
        string Go(string pilot, Vector3 to, string said)
        {
            ShipChart.Draw(); bool out_ = false; if (Tied) { CastOff(); out_ = true; } else if (_warping) _warping = false; if (state.anchored) Raise(true); _pilot = pilot; _let = false; _goal = new Vector3(to.x, 0, to.z); _heading = Mathf.Atan2(to.x - _sea.x, to.z - _sea.z) * Mathf.Rad2Deg; _way = null; _wayJob = null; _pm.Fresh(); Leaves(); _pmSails = _leave.Count > 0 ? 0 : 1; _holdHigh = High; AutoTrim = true; if (!Flying) SetSails(_pmSails); return $"{(out_ ? "Untied. " : "")}{said}, {(_goal - _sea).magnitude / 1000f:0.0} km as the gull flies.";
        }
        /// <summary>A spot of open water before a berth, to bring her to under sail.</summary>
        static Vector3 Outside(ShipHarbor h, Vector3 berth, float yaw)
        {
            Vector3 best = berth; float score = 1e9f; for (int k = 0; k < 24; k++) for (int r = 60; r <= 140; r += 40) { var p = berth + Quaternion.Euler(0, k * 15, 0) * Vector3.forward * r; if (!ShipChart.Open(p.x, p.z, 7f)) continue; float s = r - 0.4f * (p - h.At).magnitude + (ShipChart.Clear(p, p + (p - h.At).normalized * 90, 6) ? 0 : 60); if (s < score) { score = s; best = p; } } return best;
        }

        void PilotStep(float dt, ref float turnTo)
        {
            if (_pilot == null || Flying) return; if (Tied && !_warping) { PilotOff(); return; } if (_warping || _leave.Count > 0) return; if (_kedge) { _way = null; return; } float need = plan.draft + 1.5f, now = Time.time;
            var p = _pm; p.length = plan.length; p.need = need; p.now = now; p.at = _sea; p.yaw = Yaw; p.vF = Air.vF; p.vL = Air.vL; p.rate = Air.turn; p.wind = Wind; p.hold = _pilot == "hold"; float blows = Mathf.Atan2(-Wind.x, -Wind.z) * Mathf.Rad2Deg;
            if (p.hold) p.heading = _heading;
            else
            {
                // the way there: a new one when the wind has gone round, or when she has been carried off the old one
                if (_wayJob != null && _wayJob.IsCompleted)
                {
                    var c = _wayJob.IsFaulted ? new ShipChart.Course() : _wayJob.Result; if (_wayJob.IsFaulted) Debug.LogError("[Ships] a way over the sea: " + _wayJob.Exception.InnerException); _wayJob = null; _found = now; p.lost = false;
                    if (c.at.Count > 1) { _way = c.at; if (ShipChart.Open(_goal.x, _goal.z, need)) _way[_way.Count - 1] = _goal; p.way = _way; p.tows = c.tow; bool wears = p.wearing; int side = p.side; p.Begin(); p.side = side; p.wearing = wears; if (!Merchant) Debug.Log($"[Ships] {key} pilot: a way of {_way.Count - 1} legs, {c.tow.Count(q => q)} in tow, wind {Mathf.Repeat(blows, 360):000}"); }
                    else if (_way == null) { SetSails(0); PilotOff(); SayHere("There's no way there over deep water."); return; }
                }
                if (_wayJob == null && (_way == null || (p.lost || Mathf.Abs(Mathf.DeltaAngle(_windThen, blows)) > 15) && now - _found > (p.towed ? 4 : 20)))
                {
                    if (_way != null && p.Rest <= 300) p.lost = false; else if (ShipChart.Draw()) { _windThen = blows; _wayJob = ShipChart.Sail(_sea, _goal, need, Wind, Yaw, Air.vF, p.fear); }
                }
                if (_way == null) { turnTo = Mathf.Clamp(-Air.turn * 0.3f, -1, 1); return; }
            }
            if (now > _steerAt)
            {
                _steerAt = now + 0.4f; bool tow = p.towed; p.Look(); if (!p.hold) _heading = p.heading; _steer = p.towed || p.arriving ? p.steer : Clear(p.steer, blows); if (!Merchant && p.Tells() is string t) Debug.Log($"[Ships] {key} pilot: {t}");
                if (p.hold && p.shy && now > _saidLand) { _saidLand = now + 60; SayHere("Land ahead: she is steered clear of it."); } if (!p.hold && p.towed && !tow && now > _saidTow) { _saidTow = now + 240; SayHere("It is too narrow to sail here: her rowboats pull her through."); }
                if (!p.hold && p.sails != _pmSails) { _pmSails = p.sails; SetSails(p.sails); }
                // there: hauled in to the berth, or the anchor
                if (!p.hold && p.done) { bool harbor = _pilot.StartsWith("harbor:"); SetSails(0); if (harbor) { string s = TieUp(); if (_warping) { SayHere(s); return; } } PilotOff(); if (ShipChart.Depth(_sea.x, _sea.z) < 75) { Raise(false); SayHere("Here we are. The anchor is down."); } else SayHere("Here we are."); return; }
            }
            turnTo = p.towed ? 0 : p.wearing ? Air.vF < -0.4f ? -p.turn : p.turn : Toward(_steer);
        }
        /// <summary>In tow of her own boats, through a place too narrow to sail (holding a heading: turned away from land where she lies).</summary>
        public bool InTow => _pilot != null && _pm.towed && !Flying && !_warping && !_kedge && _leave.Count == 0;
        void Towing(float dt) { _pm.at = _sea; _pm.yaw = Yaw; _pm.Haul(dt, ref Air.vF, ref Air.vL, ref Air.turn); Air.lean *= Mathf.Exp(-0.5f * dt); Move(dt); }

        // away from a pier: hauled out sideways (or straight off its head) till she is clear of it, as she lies; then sail is set
        void Leaves()
        {
            _leave.Clear(); if (Flying || Mathf.Abs(Air.vF) > 1.5f) return; Vector2 me = new Vector2(_sea.x, _sea.z), foot = default, head = default; float bd = plan.length * 0.5f + 14; foreach (var (f, h, _, _) in IslesHarbor.Ways()) { var d = h - f; float t = Mathf.Clamp01(Vector2.Dot(me - f, d) / d.sqrMagnitude), l = (f + d * t - me).magnitude; if (l < bd) { bd = l; foot = f; head = h; } } if (foot == head) return;
            Vector2 o = (head - foot).normalized, r = new Vector2(o.y, -o.x), off = me - head; float u = Vector2.Dot(off, o), v = Vector2.Dot(off, r), free = plan.length * 0.5f + 12f; Vector3 P(float a, float b) { var q = head + o * a + r * b; return new Vector3(q.x, 0, q.y); }
            if (u >= 0) { if (u < free) _leave.Add(P(free, v)); } else { float wide = (v < 0 ? -1 : 1) * Mathf.Max(Mathf.Abs(v), Mathf.Min(Mathf.Abs(v) + plan.beam, 22)); _leave.Add(P(u, wide)); _leave.Add(P(free, wide)); }
        }
        void Leaving(float dt)
        {
            Aside(dt); var d = _leave[0] - _sea; d.y = 0; float l = d.magnitude; if (l < 2.5f) { _leave.RemoveAt(0); return; } float k = Mathf.Exp(-0.5f * dt); Air.vF *= k; Air.vL *= k; Air.turn *= Mathf.Exp(-2 * dt); Air.lean *= k; _leavePace = Mathf.MoveTowards(_leavePace, Mathf.Clamp(l * 0.2f, 0.5f, _leave.Count > 1 ? 1.4f : 2.4f), 0.4f * dt); _sea += d / l * Mathf.Min(l, _leavePace * dt);
        }
        float _leavePace;

        /// <summary>How near the wind she can be sailed (degrees off it).</summary>
        public float Close => PilotModel.Close;
        /// <summary>Clear of whoever comes too close: a turn to starboard, in good time (to port if there is no wind for it that way).</summary>
        float Clear(float want, float from)
        {
            var v = Flow; bool Meets(Vector3 at, Vector3 going, float length)
            {
                var d = at - _sea; d.y = 0; if (d.magnitude > 380 || d.magnitude < 1) return false; var w = going - Quaternion.Euler(0, want, 0) * Vector3.forward * Mathf.Max(2, Air.vF); float t = w.sqrMagnitude < 0.05f ? 0 : Mathf.Clamp(-Vector3.Dot(d, w) / w.sqrMagnitude, 0, 50); return (d + w * t).magnitude < (length + plan.length) * 0.5f + 12 && Vector3.Dot(d, Forward) > -plan.length;
            }
            bool near = false; foreach (var o in All) if (o != this && !o.Flying && o.High < 5 && Grappled != o && Meets(o._sea, o.Flow, o.plan.length)) { near = true; break; } if (!near) foreach (var r in Town.Round.All) if (r != null && r.Ship && Meets(new Vector3(r.transform.position.x, 0, r.transform.position.z), r.Velocity, 18)) { near = true; break; }
            if (!near) return want; float h = want + 32; return Mathf.Abs(Mathf.DeltaAngle(from, h)) < Close - 6 ? want - 32 : h;
        }

        // ------------------------------------------------------------------ places one can do something at

        /// <summary>What Use does at a kind of place of the marks (true: done), and what the pointer says there (null: nothing just now). Each part of the ship puts in its own kinds.</summary>
        public static readonly Dictionary<string, Func<Ship, ShipPlan.Place, FirstPersonController, bool>> Uses = new Dictionary<string, Func<Ship, ShipPlan.Place, FirstPersonController, bool>>();
        public static readonly Dictionary<string, Func<Ship, ShipPlan.Place, FirstPersonController, string>> UseWords = new Dictionary<string, Func<Ship, ShipPlan.Place, FirstPersonController, string>>();
        ShipPlan.Place _job; float _jobTold, _jobTurn; readonly List<(string kind, string mast, string who, float until)> _hands = new List<(string, string, string, float)>(); public ShipPlan.Place Job => _job;

        static void JobKinds()
        {
            if (Uses.ContainsKey("capstan")) return; void K(string kind, Func<Ship, ShipPlan.Place, FirstPersonController, bool> use, Func<Ship, ShipPlan.Place, FirstPersonController, string> word) { Uses[kind] = use; UseWords[kind] = word; }
            K("capstan", (s, p, me) => { if (s._job == p) { s._job = null; return true; } if (s.Tied) { Tell(me, "She is tied to the pier, so the anchor isn't needed."); return true; } if (!s.state.anchored && s.Cable <= 0.01f) { s.Tells(me, s.Order("anchor", "down")); return true; } s.Tells(me, s.Order("anchor", "up")); s._job = p; s._jobTurn = 0; return true; }, (s, p, me) => s._job == p ? "stop turning the winch" : s.state.anchored ? "pull up the anchor" : s.Cable > 0.01f ? "help pull up the anchor" : "drop the anchor");
            K("halyard", (s, p, me) => { var r = s.MastOf(p); float to = r.want > 0.75f ? 0 : r.want > 0.25f ? 1 : 0.5f; s.Order("sails", (to == 0 ? "furled " : to < 1 ? "half " : "full ") + (r.m?.id ?? "")); s._job = p; Tell(me, $"The {s.MastName(r)}'s sails are being {(to == 0 ? "rolled up" : to < 1 ? "half opened" : "fully opened")}. It goes faster while you stay at these ropes."); return true; }, (s, p, me) => { var r = s.MastOf(p); return (r.want > 0.75f ? "roll up the sails on the " : r.want > 0.25f ? "fully open the sails on the " : "half open the sails on the ") + s.MastName(r); });
            K("brace", (s, p, me) => { if (s._job == p) { s._job = null; if (!s.AutoTrim) Tell(me, ByHand); return true; } s._job = p; Tell(me, $"{Key("left")} and {Key("right")} turn the sails left and right, to catch the wind. You never have to: the ship does it by herself unless you do."); return true; }, (s, p, me) => s._job == p ? "stop turning the sails" : "turn the sails by hand");
            K("ladder", (s, p, me) => s.TakeLadder(p, me), (s, p, me) => "climb to the crow's nest"); K("nest", (s, p, me) => s.TakeLadder(p, me), (s, p, me) => s.InNest(me.AboardAt) ? "climb down" : null);
            K("plank", (s, p, me) => { s.Tells(me, s.Order("plank", s.PlankOut ? "in" : "out")); return true; }, (s, p, me) => s.PlankOut ? "pull in the plank" : "push out the plank");
            K("gate_lever", (s, p, me) => { s.Tells(me, s.Order("gate", s.GateOpen ? "shut" : "open")); return true; }, (s, p, me) => s.GateOpen ? "shut the pool's gate" : "open the pool's gate");
            K("bell", (s, p, me) => { s.ShowAll("bell", ""); return true; }, (s, p, me) => "ring the bell");
        }
        /// <summary>Said when the sails have been turned by hand: they stay so, and how to give that back.</summary>
        static string ByHand => $"The sails now stay the way you turned them. To have it done for you again: at the wheel, {Key("power")}, then \"Turn the sails for me\".";
        void JobsMade() { JobKinds(); }
        void Tells(FirstPersonController me, string s) { if (string.IsNullOrEmpty(s)) return; me.LastUseSaid = s; Tell(me, s); }
        Rigged MastOf(ShipPlan.Place p) => rigs.FirstOrDefault(r => r.m != null && r.m.id == p.mast) ?? rigs.OrderBy(r => Mathf.Abs(Z(r) - p.At.z)).First();

        /// <summary>How far off my look goes by an upright thing (0: right at it, 1: its edge), from the camera, wherever it is.</summary>
        static float Miss(Transform eye, Vector3 foot, float low, float high, float wide)
        {
            float best = 99; for (int k = 0; k <= 6; k++) { var v = foot + Vector3.up * Mathf.Lerp(low, high, k / 6f) - eye.position; float along = Vector3.Dot(v, eye.forward); if (along > 0.05f) best = Mathf.Min(best, (v - eye.forward * along).magnitude / wide); } return best;
        }
        string RoomOf(Vector3 at) { foreach (var r in plan.rooms) if (r.min != null && at.x > r.min[0] && at.x < r.max[0] && at.z > r.min[2] && at.z < r.max[2] && at.y > r.min[1] - 0.6f && at.y < r.max[1]) return r.id; return null; }

        /// <summary>What Use is for aboard: a place of the ship with a use of its own, or a seat or the wheel (spot). It goes by the thing itself, not by the spot one stands on to use it: looking anywhere
        /// at it will do, and right beside it, turned toward it, one needn't look at it at all. Only what is on my own deck, and not in the room behind the wall.</summary>
        void Aimed(FirstPersonController me, out ShipPlan.Place place, out int spot)
        {
            place = null; spot = -1; if (_ladder != null || me.head == null) return; if (_job != null) { place = _job; return; } if (InNest(me.AboardAt)) { place = Near("nest", me.AboardAt); return; } if (me.AboardSpot >= 0) return;
            var here = me.AboardAt; string room = RoomOf(here); bool Elsewhere(Vector3 at) { string r = room == null ? null : RoomOf(at); return r != null && r != room; } float most = 9; var face = me.head.forward; face.y = 0; face.Normalize();
            float Score(Vector3 thing, Vector3 stand, float low, float high, float wide, float reach)
            {
                var flat = thing - here; flat.y = 0; float d = Mathf.Min(flat.magnitude - wide * 0.5f, new Vector2(stand.x - here.x, stand.z - here.z).magnitude); if (d > reach) return 9; float m = Miss(me.head, ToWorld(thing), low, high, wide); if (m < 1.2f) return m + Mathf.Max(0, d) * 0.12f;
                if (d > 1.2f) return 9; var to = transform.TransformDirection(flat); to.y = 0; float a = flat.magnitude < 0.15f ? 0 : Vector3.Angle(to, face); return a < 42 ? 1.5f + a / 100 : 9;
            }
            foreach (var p in plan.places)
            {
                if (p.kind == "nest" || !UseWords.ContainsKey(p.kind) || Mathf.Abs(p.At.y - here.y) > 1.3f || Elsewhere(p.At)) continue; bool winch = p.kind == "capstan"; float off = winch ? Mathf.Abs(p.At.x) : p.kind == "plank" ? 0.8f : 0.45f; var thing = p.At + Quaternion.Euler(0, p.yaw, 0) * Vector3.forward * off;
                float q = Score(thing, p.At, p.kind == "plank" ? 0 : 0.2f, winch ? 1.4f : p.kind == "plank" ? 0.8f : 2f, winch ? 1f : 0.55f, 1.9f); if (q < most && UseWords[p.kind](this, p, me) != null) { most = q; place = p; }
            }
            for (int i = 0; i < spots.Count; i++)
            {
                var t = spots[i]; float up = t.at.y - here.y; if (up < -0.6f || up > 1.2f || Taken(i) || Elsewhere(t.at)) continue; var thing = t.helm ? t.at + Quaternion.Euler(0, t.yaw, 0) * Vector3.forward * 0.5f : t.at; float q = Score(thing, t.at, t.helm ? 0.3f : -0.3f, t.helm ? 2f : 0.6f, t.helm ? 0.8f : 0.5f, 1.8f); if (q < most) { most = q; place = null; spot = i; }
            }
            // (a cannon, a pump, a socket I look straight at comes before what I only stand beside)
            if (most > 0.6f && most < 9 && me.LookingToUse(out var hit) && hit.collider != null && hit.collider.transform.IsChildOf(transform) && hit.collider.GetComponentInParent<IUsable>() is IUsable own && !(own is Craft)) { place = null; spot = -1; }
        }
        public ShipPlan.Place Pointed(FirstPersonController me) { Aimed(me, out var p, out _); return p; }
        ShipPlan.Place Near(string kind, Vector3 at) { ShipPlan.Place b = null; float bd = 1e9f; foreach (var p in plan.places) if (p.kind == kind) { float d = (p.At - at).sqrMagnitude; if (d < bd) { bd = d; b = p; } } return b; }
        /// <summary>Use, aboard (FirstPersonController.UseAboard asks here first). True: it was for one of these.</summary>
        public override bool UseIn(FirstPersonController me) { if (_ladder != null) { _ladWay = -_ladWay; return true; } if (BoatHere(me)) { var b = Boat; me.StepOver(b, b.spots[0].at); if (!b.Steered) me.TakeSpot(b.HelmSpot); else { int i = b.First(me.transform.position); if (i >= 0) me.TakeSpot(i); } return true; } Aimed(me, out var p, out int spot); if (spot >= 0) { me.TakeSpot(spot); return true; } return p != null && Uses.TryGetValue(p.kind, out var u) && u(this, p, me); }
        /// <summary>What the pointer says aboard (null: nothing of hers).</summary>
        public string WordAboard(FirstPersonController me)
        {
            if (_ladder != null) return null; if (me.AtHelm) return null; if (BoatHere(me)) return "get in the " + Boat.label; Aimed(me, out var p, out int spot); if (p != null) return UseWords[p.kind](this, p, me); return spot < 0 ? null : spots[spot].helm ? "take the wheel" : "sit down";
        }

        /// <summary>At work: held at the ropes, or walking round with a bar of the capstan. Stepping away lets go.</summary>
        bool Working(FirstPersonController me, Vector3 d, out Vector3 at)
        {
            at = me.AboardAt; if (_job == null) return false; float dt = Time.deltaTime; bool ai = me.aiDriven && !me.scripted; var p = _job.At; if (_job.kind == "capstan") p += Quaternion.Euler(0, _job.yaw, 0) * Vector3.forward * Mathf.Abs(p.x);      // (its middle stands on the ship's middle line)
            if (_job.kind == "capstan")
            {
                if (d.magnitude > 0.6f * dt && _jobTurn > 0.4f || Cable <= 0.005f && !state.anchored) { _job = null; return false; } _jobTurn += dt; var o = at - p; o.y = 0; float r = 1.35f; o = o.sqrMagnitude < 0.01f ? Vector3.right * r : o.normalized * Mathf.MoveTowards(o.magnitude, r, dt); o = Quaternion.Euler(0, 38f * dt * Mathf.Clamp01(_jobTurn), 0) * o; var to = p + o; if (FloorAt(new Vector3(to.x, at.y, to.z), out float y, out _)) at = new Vector3(to.x, y, to.z); return true;
            }
            if (_job.kind == "brace" && !ai) { float x = (Controls.Held("right") ? 1 : 0) - (Controls.Held("left") ? 1 : 0); if (x != 0) { var r = MastOf(_job); _hauled = Mathf.Clamp((_hauled ?? r.brace) + x * 24 * dt, -58, 58); if (Time.time > _haulTold) { _haulTold = Time.time + 0.3f; Order("yards", _hauled.Value.ToString("0", Inv)); } } else _hauled = null; if (Controls.Held("forward") || Controls.Held("back")) { _job = null; if (!AutoTrim) SayMe(ByHand); return false; } return true; }
            if (d.magnitude > 0.6f * dt) { _job = null; return false; } return true;
        }
        float? _hauled; float _haulTold;
        void JobsTick(float dt)
        {
            var me = Media.Radio.LocalPlayer(); if (_job != null && (me == null || me.Aboard != this || me.AboardSpot >= 0)) _job = null; if (_job != null && Time.time > _jobTold) { _jobTold = Time.time + 0.6f; Order("hand", _job.kind + ":" + (_job.mast ?? "") + ":" + (Net.NetGame.Instance != null ? Net.NetGame.Instance.playerName : "me")); }
            for (int i = _hands.Count - 1; i >= 0; i--) if (Time.time > _hands[i].until) _hands.RemoveAt(i);
        }
        void Hand(string kind, string mast, string who) { _hands.RemoveAll(h => h.who == who); _hands.Add((kind, mast, who, Time.time + 1.6f)); }
        int HandsOn(string kind) { int n = 0; foreach (var h in _hands) if (h.kind == kind) n++; return n; }
        bool HandsAt(string kind, Rigged r) { foreach (var h in _hands) if (h.kind == kind && (h.mast == "" || r.m == null || string.Equals(h.mast, r.m.id, StringComparison.OrdinalIgnoreCase))) return true; return false; }
    }
}
