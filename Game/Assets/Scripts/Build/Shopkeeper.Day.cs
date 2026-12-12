using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Net;
using Together.World;
using UnityEngine;
using UnityEngine.AI;

namespace Together.Build
{
    /// <summary>
    /// The shopkeeper's day. They have hours of their own (when they start and finish work) and the shop has its hours
    /// (when it opens and closes, and a break in the middle when it is shut for a while), by the real clock. They walk
    /// to work, unlock and open up, lock up for the break and at the end of the day, and go home. Their own doors (the
    /// shop's, and the outside doors of their house) are locked whenever the place is shut and empty; only they have
    /// the key. Anyone can knock: if they are in, they hear it and may come to the door.
    /// </summary>
    public partial class Shopkeeper
    {
        // ------------------------------------------------------------------ the hours

        public static int Minutes(string hhmm, int fallback)
        {
            var m = System.Text.RegularExpressions.Regex.Match(hhmm ?? "", @"^\s*(\d{1,2})\s*[:.h ]\s*(\d{2})\s*$");
            if (!m.Success) { m = System.Text.RegularExpressions.Regex.Match(hhmm ?? "", @"^\s*(\d{1,2})\s*$"); if (!m.Success) return fallback; return Mathf.Clamp(int.Parse(m.Groups[1].Value), 0, 23) * 60; }
            return Mathf.Clamp(int.Parse(m.Groups[1].Value), 0, 23) * 60 + Mathf.Clamp(int.Parse(m.Groups[2].Value), 0, 59);
        }

        public static string Clock(int minutes) { minutes = ((minutes % 1440) + 1440) % 1440; return $"{minutes / 60:00}:{minutes % 60:00}"; }

        /// <summary>What was typed for a time, as a time (or what it was before, if it can't be read as one).</summary>
        public static string TidyTime(string typed, string before) { int m = Minutes(typed, -1); return m < 0 ? before : Clock(m); }

        public static readonly string[] DaysOff = { "", "Sunday", "Saturday,Sunday", "Monday", "Wednesday", "Sunday,Monday" };
        public static string DayOffSaid(string v)
        {
            if (string.IsNullOrEmpty(v)) return "Open every day";
            var d = v.Split(',');
            return "Shut on " + (d.Length == 1 ? d[0] + "s" : string.Join(" and ", d.Select(x => x + "s")));
        }

        struct Hours { public int start, opens, breakFrom, breakTo, closes, end; public bool hasBreak, dayOff; }

        static Hours HoursOn(DateTime day)
        {
            var s = ShopkeeperSettings.Current;
            var h = new Hours { opens = Minutes(s.opens, 540), closes = Minutes(s.closes, 1050) };
            if (h.closes <= h.opens) h.closes = Mathf.Min(1439, h.opens + 60);
            h.start = Mathf.Min(Minutes(s.start, h.opens - 30), h.opens);
            h.end = Mathf.Max(Minutes(s.end, h.closes + 30), h.closes);
            h.breakFrom = Minutes(s.breakFrom, -1); h.breakTo = Minutes(s.breakTo, -1);
            h.hasBreak = h.breakFrom > h.opens && h.breakTo > h.breakFrom && h.breakTo < h.closes;
            h.dayOff = (s.dayOff ?? "").Split(',').Any(d => string.Equals(d.Trim(), day.DayOfWeek.ToString(), StringComparison.OrdinalIgnoreCase));
            return h;
        }

        // (a test sets the clock itself)
        static int _testClock = -1;
        static DateTime Today => DateTime.Now;
        static int NowMin => _testClock >= 0 ? _testClock : Testing ? 10 * 60 : (int)DateTime.Now.TimeOfDay.TotalMinutes;

        enum Part { Off, BeforeOpen, Open, Break, AfterClose }
        /// <summary>The part of the shop's day (the same as Part, for the co-worker and the work).</summary>
        public enum DayPart { Off, BeforeOpen, Open, Break, AfterClose }
        public static DayPart PartNow => (DayPart)PartAt(NowMin, HoursOn(Today));
        /// <summary>The time of day the shop goes by, in minutes (a test's own clock in a test).</summary>
        public static int NowMinute => NowMin;
        public static bool Night(int t) => Night(t, HoursOn(Today));

        /// <summary>The shop's break: is it spent at work (too short to get home and back)? From the walk home, in seconds.</summary>
        internal static bool BreakAtWork(float commute, bool hasHome)
        {
            var h = HoursOn(Today); int t = NowMin;
            int lead = Mathf.CeilToInt(commute / 60f) + 1;
            bool longEnough = hasHome && (h.breakTo - h.breakFrom) * 60f > 2f * commute + 240f;
            return !longEnough || t >= h.breakTo - lead;
        }

        static Part PartAt(int t, Hours h)
        {
            if (h.dayOff || t < h.start || t >= h.end) return Part.Off;
            if (t < h.opens) return Part.BeforeOpen;
            if (h.hasBreak && t >= h.breakFrom && t < h.breakTo) return Part.Break;
            if (t < h.closes) return Part.Open;
            return Part.AfterClose;
        }

        static bool Night(int t, Hours h) => t >= 23 * 60 || t < Mathf.Max(0, (h.dayOff ? 8 * 60 : h.start) - 75);

        /// <summary>When the shop next opens, as a sign on the door would put it.</summary>
        static string NextOpening()
        {
            var h = HoursOn(Today); int t = NowMin;
            if (!h.dayOff)
            {
                if (t < h.opens) return "opens at " + Clock(h.opens);
                if (h.hasBreak && t < h.breakTo && t >= h.breakFrom) return "back at " + Clock(h.breakTo);
                if (t < h.closes) return "back soon";
            }
            for (int i = 1; i <= 7; i++)
            {
                var day = Today.AddDays(i);
                var n = HoursOn(day);
                if (n.dayOff) continue;
                return (i == 1 ? "opens tomorrow at " : "opens on " + day.DayOfWeek + " at ") + Clock(n.opens);
            }
            return "shut";
        }

        static string HoursSaid()
        {
            var h = HoursOn(Today);
            var s = ShopkeeperSettings.Current;
            return $"The shop is open {Clock(h.opens)} to {Clock(h.closes)}" + (h.hasBreak ? $", shut for your break {Clock(h.breakFrom)} to {Clock(h.breakTo)}" : ", with no break")
                + $". Your own working day is {Clock(h.start)} to {Clock(h.end)} (you get in before opening and finish up after closing). " + (string.IsNullOrEmpty(s.dayOff) ? "The shop is open every day." : DayOffSaid(s.dayOff) + ".")
                + (h.dayOff ? " Today is your day off." : "");
        }

        // ------------------------------------------------------------------ their doors

        static readonly List<Door> _homeDoors = new List<Door>(), _shopDoors = new List<Door>();
        static readonly HashSet<int> _homeIds = new HashSet<int>(), _shopIds = new HashSet<int>();      // (a guest's game is told which they are)
        static bool _shopOpen; static string _shopLine = "";
        static string _stateSent;
        float _doorsAt, _locksAt;

        public static bool IsShopDoor(Door d) => d != null && (Decides ? _shopDoors.Contains(d) : _shopIds.Contains(d.Id));
        public static bool IsHomeDoor(Door d) => d != null && (Decides ? _homeDoors.Contains(d) : _homeIds.Contains(d.Id));
        /// <summary>A door only the people who work at the shop have the key to: the shop's, the outside doors of the
        /// shopkeeper's house, and the co-worker's. (Locked, they are knocked on.)</summary>
        public static bool IsHers(Door d) => IsShopDoor(d) || IsHomeDoor(d) || ShopMate.IsHomeDoor(d);
        public static bool ShopOpen => _shopOpen;

        /// <summary>What the pointer says on one of their doors when it is locked.</summary>
        public static string DoorWord(Door d) => IsShopDoor(d) ? "closed · " + _shopLine + " · knock" : "knock";

        /// <summary>What someone is told who walks into the shop's locked door.</summary>
        public static string ClosedLine()
        {
            var plot = Street.Doc?.plots.FirstOrDefault(p => p.shop);
            return $"{(plot != null ? plot.name : "The shop")} is closed: {_shopLine}.";
        }

        internal static void DoorsOf(StreetDoc.Plot plot, PlanDoc doc, List<Door> into)
        {
            into.Clear();
            if (plot == null || doc == null || doc.storeys.Count == 0) return;
            var ground = doc.storeys.OrderBy(s => Mathf.Abs(s.z)).First();
            foreach (var o in doc.openings)
            {
                if (o.storey != ground.id || o.kind != "door") continue;
                var at = o.axis == 'y' ? new Vector2(o.at, o.pos) : new Vector2(o.pos, o.at);
                var n = o.axis == 'y' ? Vector2.up : Vector2.right;
                bool In(Vector2 p) => doc.RoomsOn(ground.id).Any(r => !r.Outdoor && r.Contains(p.x, p.y));
                if (In(at + n * 0.35f) && In(at - n * 0.35f)) continue;      // (a door between two rooms is not an outside door)
                var world = PlanDoc.World(at.x, at.y, ground.z + 1f);
                Door best = null; float bd = 0.7f;
                foreach (var d in Door.All)
                {
                    if (d == null || d.secret || d.Width < 0.3f) continue;
                    float dist = FlatDistance(d.Doorway, world);
                    if (dist < bd && Mathf.Abs(d.Doorway.y - world.y) < 1.5f) { bd = dist; best = d.Target; }
                }
                if (best != null && !into.Contains(best)) into.Add(best);
            }
        }

        void FindDoors()
        {
            var doc = Street.Doc;
            if (doc == null) return;
            int before = _homeDoors.Count * 100 + _shopDoors.Count;
            var home = HomePlot();
            DoorsOf(home, home?.Doc, _homeDoors);
            var shop = doc.plots.FirstOrDefault(p => p.shop);
            DoorsOf(shop, shop != null ? CornerShop.Plan(shop) : null, _shopDoors);
            if (before != _homeDoors.Count * 100 + _shopDoors.Count) Debug.Log($"[Shop] the shopkeeper's doors: {_shopDoors.Count} at the shop, {_homeDoors.Count} at home ({HomeName()})");
        }

        string DoorName(Door d)
        {
            if (IsShopDoor(d)) return "the shop door";
            var home = HomePlot();
            var fd = home?.Front();
            return fd.HasValue && FlatDistance(d.Doorway, OnGround(fd.Value)) < 0.8f ? "your front door" : "your back door";
        }

        bool InHomeAt(Vector3 world)
        {
            var home = HomePlot();
            return home != null && Mathf.Abs(world.y - 0.5f) < 3f && RoomOf(home, PlanDoc.Plan(world)) != null;
        }

        bool AmHome => _placed && InHomeAt(_pos);
        bool AmInShop => _placed && InShopAt(_pos);

        // (the door they have come to and opened: it stays as it is until they shut it or walk away)
        Door _held;
        bool _welcome;          // people have been asked into the house: the doors are on the latch
        float _welcomeQuietSince = -1f;
        readonly Dictionary<string, bool> _inHome = new Dictionary<string, bool>();

        /// <summary>The game that decides keeps their doors: locked when the place is shut and nobody else is inside,
        /// never on someone standing in the doorway, never while they are on their own way through.</summary>
        void Locks()
        {
            if (Time.time < _locksAt) return;
            _locksAt = Time.time + 0.4f;
            if (Time.time > _doorsAt) { _doorsAt = Time.time + 3f; FindDoors(); }
            var people = Everybody().Where(b => b.at != null).ToList();

            bool othersInShop = people.Any(b => InShop(b.at));
            bool othersHome = false;
            foreach (var b in people)
            {
                bool inside = InHomeAt(b.at.position);
                othersHome |= inside;
                _inHome.TryGetValue(b.name, out bool was);
                if (inside != was)
                {
                    _inHome[b.name] = inside;
                    if (inside) Notice(AmHome ? $"{b.name} has come into your house{(_welcome ? "" : " without being asked in")}." : $"(You don't know it, being out: {b.name} has gone into your house.)", AmHome);
                    else if (AmHome) Notice($"{b.name} has left your house.", false);
                }
            }
            // (once the visitors have gone and nobody has been by for a while, the house is shut up again)
            if (_welcome)
            {
                if (othersHome || !AmHome) _welcomeQuietSince = -1f;
                else if (_welcomeQuietSince < 0) _welcomeQuietSince = Time.time;
                else if (Time.time - _welcomeQuietSince > 90f) { _welcome = false; _held = null; }
                if (!AmHome && !othersHome) _welcome = false;
            }
            if (_held != null && (FlatDistance(_pos, _held.Doorway) > 3.5f && !_welcome)) _held = null;

            Apply(_shopDoors, !_shopOpen && !othersInShop, people);
            Apply(_homeDoors, !_welcome && !othersHome, people);

            // what everyone else's game needs to know of it
            string line = _shopOpen ? "open until " + Clock(ClosingNext()) : NextOpening();
            _shopLine = line;
            if (Net != null && Net.InRoom)
            {
                var state = new JObject { ["open"] = _shopOpen, ["line"] = line, ["shop"] = new JArray(_shopDoors.Select(d => d.Id)), ["home"] = new JArray(_homeDoors.Select(d => d.Id)) }.ToString(Formatting.None);
                if (state != _stateSent) { _stateSent = state; Net.SendEnvelope(NetGame.Everyone, "shop.state", state); }
            }
        }

        static int ClosingNext()
        {
            var h = HoursOn(Today); int t = NowMin;
            return h.hasBreak && t < h.breakFrom ? h.breakFrom : h.closes;
        }

        void Apply(List<Door> doors, bool locked, List<Body> people)
        {
            foreach (var d in doors)
            {
                if (d == null) continue;
                bool want = locked && d != _held;
                if (d.locked == want) continue;
                if (want)
                {
                    if (Walking && FlatDistance(_pos, d.Doorway) < 2.4f) continue;                     // on their own way through it
                    if (ShopMate.Through(d)) continue;                                                  // (or the co-worker on theirs)
                    if (d.SomeoneAt(_pos) && Walking) continue;
                    if (people.Any(b => d.SomeoneAt(b.at.position)) && d.State != 0) continue;         // never shut on someone
                }
                Net.SetDoorLock(d, want);
            }
        }

        static void HeardState(string header)
        {
            try
            {
                var h = JObject.Parse(header);
                _shopOpen = (bool?)h["open"] ?? false;
                _shopLine = (string)h["line"] ?? "";
                _shopIds.Clear(); _homeIds.Clear();
                foreach (var i in h["shop"] as JArray ?? new JArray()) _shopIds.Add((int)i);
                foreach (var i in h["home"] as JArray ?? new JArray()) _homeIds.Add((int)i);
            }
            catch (Exception) { }
        }

        // ------------------------------------------------------------------ knocking

        static float _knockedAt = -9f;
        Door _knockDoor; float _knockAt = -999f; string _knockBy;

        /// <summary>The local player knocks on one of their doors (Use on it while it is locked). Everyone near hears it.</summary>
        public static void Knock(Door door)
        {
            if (door == null || Net == null || Time.time - _knockedAt < 1.2f) return;
            _knockedAt = Time.time;
            Knocked((byte)Net.MyId, door.Id);
            if (Net.InRoom) Net.SendEnvelope(NetGame.Everyone, "shop.knock", door.Id.ToString());
        }

        static void Knocked(byte by, int id)
        {
            if (id < 0 || id >= Door.All.Count) return;
            var door = Door.All[id];
            var k = Instance;
            if (door == null || k == null) return;
            k.StartCoroutine(k.KnockSound(door.Doorway));
            if (Decides) k.HeardKnock(by == Net.MyId ? Net.playerName : Net.NameOf(by) ?? "Someone", door);
        }

        System.Collections.IEnumerator KnockSound(Vector3 at)
        {
            for (int i = 0; i < 3; i++)
            {
                Games.Sounds.Play("knock", at, 0.8f, 1.05f + i * 0.04f);
                yield return new WaitForSeconds(0.17f);
            }
        }

        void HeardKnock(string who, Door door)
        {
            if (ShopMate.IsHomeDoor(door)) { ShopMate.Instance?.HeardKnock(who, door); return; }      // (the co-worker's house)
            if (!Present || !_placed || !IsHers(door)) return;
            bool shop = IsShopDoor(door);
            bool inside = shop ? AmInShop : AmHome;
            float d = FlatDistance(_pos, door.Doorway);
            Debug.Log($"[Shop] {who} knocked at {DoorName(door)}; the shopkeeper is {WhereAmI()}");
            if (!inside && d > 10f) return;                 // not in, and not near enough to hear: nobody answers
            if (Time.time - _knockAt < 4f && _knockDoor == door) return;
            _knockDoor = door; _knockAt = Time.time; _knockBy = who;
            var h = HoursOn(Today);
            if (!inside) Notice($"{who} is knocking at {DoorName(door)}, and you are outside it, {WhereAmI()}: you can see them.", true);
            else if (!shop && Night(NowMin, h)) Notice($"Knocking at {DoorName(door)} has woken you (it is {Clock(NowMin)}, the middle of your night). You can't see who it is from here. answer_door goes and opens it; or you can call out, or leave it.", true);
            else Notice($"Someone is knocking at {DoorName(door)}{(shop && !_shopOpen ? " (the shop is shut: " + NextOpening() + ")" : "")}. You can't see who it is from here. answer_door goes and opens it; or you can call out, or leave it.", true);
        }

        /// <summary>Goes to the door that was knocked at and opens it.</summary>
        async System.Threading.Tasks.Task<string> AnswerDoor()
        {
            var door = _knockDoor;
            if (door == null || Time.time - _knockAt > 180f) return "nobody has knocked lately";
            bool shop = IsShopDoor(door);
            if (!(shop ? AmInShop : AmHome)) return "you aren't inside to answer it; you can simply walk up to them";
            // a step inside the doorway
            Vector3 n = Vector3.Cross(Vector3.up, door.Along);
            Vector3 foot = door.Doorway; foot.y = _pos.y;
            Vector3 inner = Vector3.Dot(Flat(_pos - foot), n) >= 0 ? n : -n;
            _following = null; _station = null;
            if (FlatDistance(_pos, foot + inner * 1.0f) > 0.5f)
            {
                if (!Route(foot + inner * 1.0f, false, out _, out _)) return "you can't get to that door";
                _goingTo = null; _lookAfter = foot - inner * 2f;
                float until = Time.time + 40f;
                while (Walking && Time.time < until) await System.Threading.Tasks.Task.Delay(100);
                if (this == null) return "";
            }
            _held = door;
            Net.SetDoorLock(door, false);
            Net.RequestDoor(door, door.StateWanted(_pos), true);
            _knockDoor = null;
            _ownUntil = Time.time + 240f;
            var there = Everybody().Where(b => b.at != null && FlatDistance(b.at.position, foot) < 4f).Select(b => b.name).ToList();
            string who = there.Count == 0 ? "nobody is there now" : "it is " + string.Join(" and ", there);
            return $"you have gone to {DoorName(door)} and opened it: {who}. The door stands open while you are at it. " + (shop ? "close_shop shuts and locks it again; open_shop lets them in to shop." : "invite_in asks them inside; shut_door closes and locks it again.");
        }

        string InviteIn()
        {
            if (!AmHome) return "you aren't at home";
            _welcome = true; _welcomeQuietSince = -1f;
            foreach (var d in _homeDoors) if (d != null && d.locked) Net.SetDoorLock(d, false);
            return "your doors are on the latch: they can come in (they walk through as through any door). Say so, and step back to let them by if you are in the doorway. The house locks up again when they have gone, or with shut_door.";
        }

        string ShutDoor()
        {
            var people = Everybody().Where(b => b.at != null).ToList();
            bool someone = people.Any(b => InHomeAt(b.at.position));
            _held = null; _welcome = false;
            foreach (var d in _homeDoors.Concat(_shopOpen ? Enumerable.Empty<Door>() : _shopDoors))
                if (d != null && d.State != 0 && !people.Any(b => d.SomeoneAt(b.at.position))) Net.RequestDoor(d, 0);
            _locksAt = 0;
            return someone ? "the door is shut, but someone is still inside your house: it will lock once they have gone (you would have to see them out)" : "shut and locked";
        }

        string OpenShop()
        {
            if (!AmInShop) return "you have to be at the shop to open it";
            if (_shopOpen) return "the shop is already open";
            _shopOpen = true; _openedByHand = true; _held = null; _locksAt = 0;
            return $"you have unlocked the door: the shop is open (out of its usual hours: {HoursSaid()}). It stays open until you close it or leave.";
        }

        string CloseShop()
        {
            if (!_shopOpen) { _held = null; foreach (var d in _shopDoors) if (d != null && d.State != 0) Net.RequestDoor(d, 0); _locksAt = 0; return "the shop is shut; the door is closed and locks"; }
            _shopOpen = false; _closedByHand = true; _held = null; _locksAt = 0;
            bool someone = Everybody().Any(b => InShop(b.at));
            return someone ? "the shop is closed to new customers; someone is still inside, so the door locks once they have gone" : "you have closed the shop and locked the door";
        }

        // ------------------------------------------------------------------ the day itself

        Part _part = (Part)(-1);
        bool _openedByHand, _closedByHand, _toldClosing, _bedDone;
        float _routineAt, _ownUntil, _closingSince = -1f, _potterAt, _commute = 60f, _commuteAt = -999f;
        bool _quietArrival;

        /// <summary>How long the walk between home and the shop takes, in seconds (measured on the map).</summary>
        void MeasureCommute()
        {
            if (!_mapReady || floor == null || Time.time - _commuteAt < 60f) return;
            _commuteAt = Time.time;
            var home = Places().FirstOrDefault(x => x.also.StartsWith("home", StringComparison.Ordinal));
            if (home == null) return;
            if (!NavMesh.SamplePosition(home.at, out var a, 3f, NavMesh.AllAreas) || !NavMesh.SamplePosition(floor.keeperAt, out var b, 3f, NavMesh.AllAreas)) return;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return;
            float len = 0; for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            _commute = len / WalkSpeed + 6f;
        }

        /// <summary>Where the day says they should be: at work, or at home (in the shop, for someone with no house).</summary>
        bool WorkNow(Hours h, int t, out Part part)
        {
            part = PartAt(t, h);
            bool hasHome = HomePlot() != null;
            if (part == Part.Off) return !hasHome;
            if (part != Part.Break) return true;
            // a break long enough to get home and back is spent at home; a short one behind the counter
            int lead = Mathf.CeilToInt(_commute / 60f) + 1;
            bool longEnough = hasHome && (h.breakTo - h.breakFrom) * 60f > 2f * _commute + 240f;
            if (!longEnough) return true;
            return t >= h.breakTo - lead;
        }

        string HomeRoom(bool bed)
        {
            var places = Places().Where(p => p.name.EndsWith(" at home", StringComparison.Ordinal)).ToList();
            if (places.Count == 0) return null;
            var p = bed ? places.FirstOrDefault(x => x.name.Contains("bedroom")) : null;
            return (p ?? places[0]).name;
        }

        bool Busy => _thinking || Time.time < _ownUntil || Time.time - _spokeAt < 45f || (Time.time < _talkingUntil && Time.time - _lastHeardAt < 45f) || _knockDoor != null && Time.time - _knockAt < 60f || _held != null;

        void SetOff(string place, string why, bool think)
        {
            if (place == null) return;
            string said = GoToPlace(place);
            if (!said.StartsWith("you set off", StringComparison.Ordinal)) return;
            _quietArrival = !think;
            if (why != null) Notice(why, think);
        }

        void Routine()
        {
            if (Time.time < _routineAt || !_placed || !_mapReady || floor == null) return;
            _routineAt = Time.time + 1f;
            MeasureCommute();
            var h = HoursOn(Today); int t = NowMin;
            bool work = WorkNow(h, t, out var part);
            var people = Everybody().Where(b => b.at != null).ToList();
            var customers = people.Where(b => InShop(b.at)).Select(b => b.name).ToList();

            if (part != _part)
            {
                bool first = (int)_part < 0;
                _part = part;
                _openedByHand = _closedByHand = false; _toldClosing = false; _closingSince = -1f; _ownUntil = 0f;
                if (part != Part.Off) _bedDone = false;
                if (!first)
                {
                    switch (part)
                    {
                        case Part.BeforeOpen: Notice($"It is {Clock(t)}: your working day begins. The shop opens at {Clock(h.opens)}.", false); break;
                        case Part.Open: if (AmInShop) Notice($"It is {Clock(t)}: opening time. You unlock the shop door; the shop is open.", customers.Count > 0); break;
                        case Part.Break: Notice($"It is {Clock(t)}: your break, until {Clock(h.breakTo)}. The shop shuts for it.", false); break;
                        case Part.AfterClose: Notice($"It is {Clock(t)}: closing time. The shop is shut; you finish up until {Clock(h.end)}.", false); break;
                        case Part.Off: if (!h.dayOff) Notice($"It is {Clock(t)}: your working day is over.", false); break;
                    }
                }
            }

            // open when it is opening hours and they are there to keep it (or they opened it themselves; never if they closed it themselves)
            bool open = part == Part.Open && !_closedByHand && (AmInShop || _shopOpen) || _openedByHand && AmInShop;
            if (open != _shopOpen)
            {
                _shopOpen = open; _locksAt = 0;
                Debug.Log($"[Shop] the shop is {(open ? "open" : "closed")} ({Clock(t)}, {part})");
            }

            // people still inside when the shop has shut: asked once to finish, then left to it after a few minutes
            bool leaving = !work && AmInShop;
            if (!_shopOpen && part != Part.Open && customers.Count > 0 && AmInShop)
            {
                if (!_toldClosing)
                {
                    _toldClosing = true; _closingSince = Time.time;
                    Notice($"The shop is shut now ({(part == Part.Break ? "your break: back at " + Clock(h.breakTo) : NextOpening())}) and {string.Join(" and ", customers)} {(customers.Count == 1 ? "is" : "are")} still inside: let them know, kindly, and let them finish. The door locks once they have gone.", true);
                }
                if (leaving && Time.time - _closingSince < 240f) return;       // waits for them before going
            }

            // at work (for the jobs board): in the shop in working hours (or out of it on its business, a trolley), not on a break
            bool tea = work && TeaNow(t);
            bool atWork = AmInShop || Work.Out;
            _working = work && atWork && !tea && (part == Part.BeforeOpen || part == Part.Open || part == Part.AfterClose);
            _away = !work ? (part == Part.Break ? "is on the shop's break" : "has gone home") : tea ? "is on a tea break" : part == Part.Break ? "is on the shop's break" : !atWork ? "is on the way in" : null;

            if (Walking || _following != null && Time.time < _ownUntil) return;

            // a tea break in the stock room, while the co-worker keeps the shop
            if (tea)
            {
                bool inStock = floor != null && Vector3.Dot(_pos - floor.door, floor.inward) > CornerShop.Sales + 0.3f;
                if (!inStock && !Busy) SetOff("the stock room", $"It is {Clock(t)}: your tea break, a quarter of an hour in the stock room. {ShopMate.NameNow} keeps the shop.", false);
                return;
            }

            if (work && !atWork)
            {
                if (Busy && part != Part.Open && part != Part.BeforeOpen) return;
                if (Time.time < _ownUntil) return;
                _following = null;
                SetOff(WorkPlace(), part == Part.Break ? $"It is {Clock(t)}: your break is nearly over. You set off back to the shop." : $"It is {Clock(t)}: you lock up behind you and set off for the shop.", false);
                return;
            }
            if (!work && !AmHome)
            {
                if (Time.time < _ownUntil || (Busy && !AmInShop)) return;
                _following = null;
                SetOff(HomeRoom(false), part == Part.Break ? $"You lock the shop for your break and set off home. Back at {Clock(h.breakTo)}." : $"You lock the shop and set off home for the day.", false);
                return;
            }
            if (Busy) { _potterAt = Mathf.Max(_potterAt, Time.time + 40f); return; }

            // at home at night: to bed
            if (!work && AmHome && Night(t, h))
            {
                if (!_bedDone && !_welcome)
                {
                    _bedDone = true;
                    string bed = HomeRoom(true);
                    if (bed != null && !WhereAmI().Contains("bedroom")) SetOff(bed, $"It is {Clock(t)}: you go to bed.", false);
                }
                return;
            }

            // at work in the shop: their jobs on the board (ShopWork), done without a thought
            if (AmInShop && work) return;
            // otherwise, pottering: nobody stands on one spot all day
            if (Testing) return;
            if (_potterAt <= 0) _potterAt = Time.time + UnityEngine.Random.Range(40f, 90f);
            if (Time.time < _potterAt) return;
            if (AmHome && !work)
            {
                _potterAt = Time.time + UnityEngine.Random.Range(150f, 320f);
                var rooms = Places().Where(p => p.name.EndsWith(" at home", StringComparison.Ordinal) && FlatDistance(p.at, _pos) > 1.5f).ToList();
                if (rooms.Count > 0) { var r = rooms[UnityEngine.Random.Range(0, rooms.Count)]; SetOff(r.name, $"You go through to {r.name.Replace(" at home", "")}.", false); }
            }
        }

        /// <summary>Where the day puts them when the world starts.</summary>
        string StartPlace()
        {
            var h = HoursOn(Today);
            bool work = WorkNow(h, NowMin, out _);
            return work ? null : HomeRoom(Night(NowMin, h));
        }
    }
}
