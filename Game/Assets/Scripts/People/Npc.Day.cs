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
    /// A person's day, lived with no mind running. They have hours of their own (when they start and finish work), and
    /// a place that opens and closes (the store, a restaurant) has its hours too; both go by the people's clock
    /// (NpcClock: the game's day, or the real one). They walk to work, do what the job is, come home, potter about the
    /// house, take a walk now and then, and go to bed. The store's people unlock and open up, lock up for the break and
    /// at the end of the day. Doors that are theirs (the store's, the outside doors of their houses) are locked
    /// whenever the place is shut and empty; only they have the keys. Anyone can knock: if they are in and awake, they
    /// come to the door.
    /// </summary>
    public partial class Npc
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
        /// <summary>Days off as a button says them: a place's ("Shut on Sundays") or a person's ("Off on Sundays").</summary>
        public static string DayOffSaid(string v, bool place = true)
        {
            if (string.IsNullOrEmpty(v)) return place ? "Open every day" : "Works every day";
            var d = v.Split(',');
            return (place ? "Shut on " : "Off on ") + (d.Length == 1 ? d[0] + "s" : string.Join(" and ", d.Select(x => x + "s")));
        }

        internal struct Hours { public int start, opens, breakFrom, breakTo, closes, end; public bool hasBreak, dayOff, place; }

        static bool OnDay(string days, DayOfWeek day) => (days ?? "").Split(',').Any(d => string.Equals(d.Trim(), day.ToString(), StringComparison.OrdinalIgnoreCase));

        /// <summary>Somebody's working hours on a day. At a place that keeps hours (the store, a restaurant) it opens,
        /// closes and breaks by the place's, and they are there from their own start to their own end; anywhere else
        /// the day and its break are their own.</summary>
        internal static Hours HoursOf(NpcData p, DayOfWeek day)
        {
            var h = new Hours { start = 510, opens = 540, closes = 1050, end = 1080 };
            if (p == null || p.job == NpcDoc.Jobs.None) { h.dayOff = true; return h; }
            h.start = Minutes(p.start, 510);
            h.end = Minutes(p.end, 1080);
            if (h.end <= h.start) h.end = Mathf.Min(1439, h.start + 60);
            var place = NpcDoc.Jobs.KeepsHours(p.job) ? NpcDoc.HoursOf(p.work, true) : null;
            if (place != null)
            {
                h.place = true;
                h.opens = Minutes(place.opens, 540); h.closes = Minutes(place.closes, 1050);
                if (h.closes <= h.opens) h.closes = Mathf.Min(1439, h.opens + 60);
                h.breakFrom = Minutes(place.breakFrom, -1); h.breakTo = Minutes(place.breakTo, -1);
                h.hasBreak = h.breakFrom > h.opens && h.breakTo > h.breakFrom && h.breakTo < h.closes;
                h.dayOff = OnDay(p.dayOff, day) || OnDay(place.dayShut, day);
            }
            else
            {
                h.opens = h.start; h.closes = h.end;
                h.breakFrom = Minutes(p.breakFrom, -1); h.breakTo = Minutes(p.breakTo, -1);
                h.hasBreak = h.breakFrom > h.start && h.breakTo > h.breakFrom && h.breakTo < h.end;
                h.dayOff = OnDay(p.dayOff, day);
            }
            return h;
        }

        /// <summary>The store's own day: open by its hours, with somebody about from when the first of its people
        /// starts until the last of them finishes.</summary>
        static Hours StoreHours(DayOfWeek day)
        {
            var place = NpcDoc.HoursOf(NpcDoc.Store, true);
            var h = new Hours { place = true, opens = Minutes(place.opens, 540), closes = Minutes(place.closes, 1050) };
            if (h.closes <= h.opens) h.closes = Mathf.Min(1439, h.opens + 60);
            h.breakFrom = Minutes(place.breakFrom, -1); h.breakTo = Minutes(place.breakTo, -1);
            h.hasBreak = h.breakFrom > h.opens && h.breakTo > h.breakFrom && h.breakTo < h.closes;
            h.start = h.opens; h.end = h.closes;
            bool anyone = false;
            foreach (var p in NpcDoc.All)
            {
                if (!NpcDoc.Jobs.AtStore(p.job) || OnDay(p.dayOff, day)) continue;
                anyone = true;
                h.start = Mathf.Min(h.start, Minutes(p.start, h.opens));
                h.end = Mathf.Max(h.end, Minutes(p.end, h.closes));
            }
            h.dayOff = OnDay(place.dayShut, day) || !anyone;
            return h;
        }

        static DayOfWeek DayAfter(int days) => (DayOfWeek)(((int)NpcClock.Day + days) % 7);

        enum Part { Off, BeforeOpen, Open, Break, AfterClose }
        /// <summary>The part of the store's day (the same as Part, for the board and the work).</summary>
        public enum DayPart { Off, BeforeOpen, Open, Break, AfterClose }
        public static DayPart PartNow => (DayPart)PartAt(NpcClock.NowMin, StoreHours(NpcClock.Day));
        /// <summary>The time of day people go by, in minutes (a test's own clock in a test).</summary>
        public static int NowMinute => NpcClock.NowMin;

        static Part PartAt(int t, Hours h)
        {
            if (h.dayOff || t < h.start || t >= h.end) return Part.Off;
            if (t < h.opens) return Part.BeforeOpen;
            if (h.hasBreak && t >= h.breakFrom && t < h.breakTo) return Part.Break;
            if (t < h.closes) return Part.Open;
            return Part.AfterClose;
        }

        static bool Night(int t, Hours h) => t >= 23 * 60 || t < Mathf.Max(0, (h.dayOff ? 8 * 60 : h.start) - 75);

        /// <summary>In bed (or would be): at home, or away, with the day's work done and the night come.</summary>
        public bool Asleep => _placed && !_shouldWork && (_offStreet || AmHome || TownHome) && Night(NpcClock.NowMin, MyHours());

        /// <summary>When the shop next opens, as a sign on the door would put it.</summary>
        static string NextOpening()
        {
            var h = StoreHours(NpcClock.Day); int t = NpcClock.NowMin;
            if (!h.dayOff)
            {
                if (t < h.opens) return "opens at " + Clock(h.opens);
                if (h.hasBreak && t < h.breakTo && t >= h.breakFrom) return "back at " + Clock(h.breakTo);
                if (t < h.closes) return "back soon";
            }
            for (int i = 1; i <= 7; i++)
            {
                var n = StoreHours(DayAfter(i));
                if (n.dayOff) continue;
                return (i == 1 ? "opens tomorrow at " : "opens on " + DayAfter(i) + " at ") + Clock(n.opens);
            }
            return "shut";
        }

        /// <summary>Their hours, as they are told them.</summary>
        string HoursSaid()
        {
            var h = MyHours();
            if (who.job == NpcDoc.Jobs.None) return "You have no job: your days are your own.";
            string days = string.IsNullOrEmpty(who.dayOff) ? "You work every day." : "You are " + DayOffSaid(who.dayOff, false).ToLowerInvariant() + ".";
            if (h.place)
            {
                string where = StoreStaff ? "The store" : NpcDoc.PlaceName(who.work);
                return $"{where} is open {Clock(h.opens)} to {Clock(h.closes)}" + (h.hasBreak ? $", shut for a break {Clock(h.breakFrom)} to {Clock(h.breakTo)}" : ", with no break")
                    + $". Your own working day is {Clock(h.start)} to {Clock(h.end)}. " + days + (h.dayOff ? " Today is your day off." : "");
            }
            return $"Your working day is {Clock(h.start)} to {Clock(h.end)}" + (h.hasBreak ? $", with a break {Clock(h.breakFrom)} to {Clock(h.breakTo)}" : "") + ". " + days + (h.dayOff ? " Today is your day off." : "");
        }

        // ------------------------------------------------------------------ their doors

        static readonly List<Door> _shopDoors = new List<Door>();
        static readonly Dictionary<string, List<Door>> _plotDoors = new Dictionary<string, List<Door>>();
        static readonly HashSet<Door> _homeDoorSet = new HashSet<Door>();
        static readonly HashSet<int> _homeIds = new HashSet<int>(), _shopIds = new HashSet<int>();      // (a guest's game is told which they are)
        static readonly List<Door> NoDoors = new List<Door>();
        static bool _shopOpen, _openedByHand, _closedByHand; static string _shopLine = "";
        static string _stateSent;
        static float _shopDoorsAt, _tickAt;
        static Part _storePart = (Part)(-1);

        public static bool IsShopDoor(Door d) => d != null && (Decides ? _shopDoors.Contains(d) : _shopIds.Contains(d.Id));
        public static bool IsHomeDoor(Door d) => d != null && (Decides ? _homeDoorSet.Contains(d) : _homeIds.Contains(d.Id));
        /// <summary>A door only its own people have the key to: the store's, and the outside doors of a house one of
        /// them lives in. (Locked, they are knocked on.)</summary>
        public static bool IsHers(Door d) => IsShopDoor(d) || IsHomeDoor(d);
        public static bool ShopOpen => _shopOpen;

        /// <summary>What the pointer says on one of their doors when it is locked.</summary>
        public static string DoorWord(Door d) => IsShopDoor(d) ? "closed · " + _shopLine + " · knock" : "knock";

        /// <summary>What someone is told who walks into the shop's locked door.</summary>
        public static string ClosedLine()
        {
            var plot = Street.Doc?.plots.FirstOrDefault(p => p.shop);
            return $"{(plot != null ? plot.name : "The store")} is closed: {_shopLine}.";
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

        /// <summary>The outside doors of a house on the street (found afresh every few seconds: houses are rebuilt).</summary>
        static List<Door> DoorsOfPlot(StreetDoc.Plot plot) => plot != null && _plotDoors.TryGetValue(plot.id, out var l) ? l : NoDoors;

        static void FindDoors()
        {
            var doc = Street.Doc;
            if (doc == null) return;
            int before = _homeDoorSet.Count * 100 + _shopDoors.Count;
            var shop = doc.plots.FirstOrDefault(p => p.shop);
            DoorsOf(shop, shop != null ? Supermarket.Plan(shop) : null, _shopDoors);
            _homeDoorSet.Clear();
            var wanted = new HashSet<string>();
            foreach (var n in All)
            {
                if (n == null || !n.Here) continue;
                var home = n.HomePlot(); var work = n.WorkPlot();
                foreach (var plot in new[] { home, work })
                {
                    if (plot == null || plot.shop || !wanted.Add(plot.id)) continue;
                    if (!_plotDoors.TryGetValue(plot.id, out var list)) _plotDoors[plot.id] = list = new List<Door>();
                    DoorsOf(plot, plot.Doc, list);
                }
                if (home != null && !IsBig(home)) foreach (var d in DoorsOfPlot(home)) _homeDoorSet.Add(d);      // (the big house's doors stay the players' own)
            }
            foreach (var gone in _plotDoors.Keys.Where(k => !wanted.Contains(k)).ToList()) _plotDoors.Remove(gone);
            if (before != _homeDoorSet.Count * 100 + _shopDoors.Count) Debug.Log($"[People] their doors: {_shopDoors.Count} at the store, {_homeDoorSet.Count} at {_plotDoors.Count} houses");
        }

        List<Door> HomeDoors => DoorsOfPlot(HomePlot());

        /// <summary>Their own doors open for them: their house's, the store's if they work there, and where they work.</summary>
        bool HasKey(Door d)
        {
            if (d == null) return false;
            if (HomeDoors.Contains(d)) return true;
            if (TownPerson && TownKey(d)) return true;
            if (StoreStaff && _shopDoors.Contains(d)) return true;
            var work = WorkPlot();
            return work != null && !work.shop && DoorsOfPlot(work).Contains(d);
        }

        string DoorName(Door d)
        {
            if (IsShopDoor(d)) return "the store door";
            var home = HomePlot();
            var fd = home?.Front();
            return fd.HasValue && FlatDistance(d.Doorway, OnGround(fd.Value)) < 0.8f ? "your front door" : "your back door";
        }

        static bool InHouseOf(StreetDoc.Plot plot, Vector3 world) => IsBig(plot) ? BigRoomAt(world) != null : plot != null && Mathf.Abs(world.y - 0.5f) < 3f && RoomOf(plot, PlanDoc.Plan(world)) != null;
        bool InHomeAt(Vector3 world) => InHouseOf(HomePlot(), world);

        bool AmHome => _placed && !_offStreet && InHomeAt(_pos);
        bool AmInShop => _placed && !_offStreet && InShopAt(_pos);
        /// <summary>For a test: are they indoors at home?</summary>
        public bool AtHome => AmHome;

        /// <summary>Is their work somewhere on the street (the store, a house or restaurant on a plot, a round of the
        /// gates, the street itself)? Otherwise they go off along the street to it.</summary>
        bool WorksOnStreet
        {
            get
            {
                if (who.job == NpcDoc.Jobs.None) return false;
                if (StoreStaff || who.job == NpcDoc.Jobs.Rounds) return true;
                if (WorkPlot() != null) return true;
                return who.job == NpcDoc.Jobs.Outdoors && string.IsNullOrEmpty(who.work);
            }
        }

        bool AmAtWork
        {
            get
            {
                if (!_placed) return false;
                if (Conductor) return _rail != null && _in != null;
                if (StoreStaff) return !_offStreet && (AmInShop || Work.Out);
                // (work in a town building: at it; work nowhere the game knows: away is at work)
                if (!WorksOnStreet) return TownOf(who.work) != null ? _town != null && TownWorkIs(_town) : _offStreet;
                if (_offStreet || _town != null) return false;
                var plot = WorkPlot();
                if (who.job == NpcDoc.Jobs.Rounds || plot == null) return !AmHome;      // (out on the street is at work)
                if (plot.shop) return who.job == NpcDoc.Jobs.Indoors ? AmInShop : plot.Contains(PlanDoc.Plan(_pos), 4f);
                return plot.Contains(PlanDoc.Plan(_pos), 1.5f);
            }
        }

        // (the door they have come to and opened: it stays as it is until they shut it or walk away)
        Door _held; float _heldAt;
        bool _welcome;          // people have been asked into the house: the doors are on the latch
        float _welcomeQuietSince = -1f, _locksAt;
        readonly Dictionary<string, bool> _inHome = new Dictionary<string, bool>();

        /// <summary>Their own share of keeping their doors: who has come into their house, how long the house stays on
        /// the latch, and letting go of a door they came to and opened.</summary>
        void Locks()
        {
            if (Time.time < _locksAt) return;
            _locksAt = Time.time + 0.4f;
            var people = Everybody().Where(b => b.at != null).ToList();
            var home = HomePlot();
            if (IsBig(home)) home = null;      // (the players' house: nobody is a visitor there, and its doors are theirs to keep)
            bool othersHome = false;
            if (home != null)
                foreach (var b in people)
                {
                    bool inside = InHomeAt(b.at.position);
                    othersHome |= inside;
                    _inHome.TryGetValue(b.name, out bool was);
                    if (inside == was) continue;
                    _inHome[b.name] = inside;
                    // (the one they married and live with: it is their house too, Npc.Hearts.cs)
                    if (Together.Love.Hearts.Same(b.name, HouseMate)) { if (AmHome) Notice(inside ? $"{b.name} has come home." : $"{b.name} has gone out.", false); continue; }
                    if (inside) Notice(AmHome ? $"{b.name} has come into your house{(_welcome ? "" : " without being asked in")}." : $"(You don't know it, being out: {b.name} has gone into your house.)", AmHome);
                    else if (AmHome) Notice($"{b.name} has left your house.", false);
                }
            // (once the visitors have gone and nobody has been by for a while, the house is shut up again)
            if (_welcome)
            {
                if (othersHome || !AmHome) _welcomeQuietSince = -1f;
                else if (_welcomeQuietSince < 0) _welcomeQuietSince = Time.time;
                else if (Time.time - _welcomeQuietSince > 90f) { _welcome = false; _held = null; }
                if (!AmHome && !othersHome) _welcome = false;
            }
            if (_held == null) return;
            if (FlatDistance(_pos, _held.Doorway) > 3.5f && !_welcome) { _held = null; return; }
            // (a door answered by themselves: shut again once whoever knocked has gone, or come in, or said nothing for a good while)
            if (Engaged || _thinking) return;
            bool near = people.Any(b => FlatDistance(b.at.position, _held.Doorway) < 4f);
            if (Time.time - _heldAt > (near ? 150f : 40f) / Hurry && !people.Any(b => _held.SomeoneAt(b.at.position)))
            {
                if (_held.State != 0) Net.RequestDoor(_held, 0);
                _held = null;
            }
        }

        /// <summary>The game that decides keeps everyone's doors, a couple of times a second: the store is open or shut
        /// by its hours and its people; its doors and every house's are locked when the place is shut and nobody else
        /// is inside, never on someone standing in the doorway, never on one of them on their own way through.</summary>
        static void StoreTick()
        {
            if (Time.time < _tickAt) return;
            _tickAt = Time.time + 0.4f;
            if (Time.time > _shopDoorsAt) { _shopDoorsAt = Time.time + 3f; FindDoors(); }
            var people = Everybody().Where(b => b.at != null).ToList();
            int t = NpcClock.NowMin;

            // open in opening hours once one of its people is there to keep it (or they opened it by hand; never if they closed it by hand)
            var part = ShopFloor.Current != null ? PartAt(t, StoreHours(NpcClock.Day)) : Part.Off;
            if (part != _storePart) { _storePart = part; _openedByHand = _closedByHand = false; }
            bool staffIn = false, staffDue = false;
            foreach (var n in All)
            {
                if (n == null || !n.Here || !n._placed || !n.StoreStaff) continue;
                staffIn |= n.AmInShop;
                staffDue |= n._shouldWork;
            }
            bool open = part == Part.Open && !_closedByHand && staffDue && (staffIn || _shopOpen) || _openedByHand && staffIn;
            if (open != _shopOpen)
            {
                _shopOpen = open;
                Debug.Log($"[Shop] the store is {(open ? "open" : "closed")} ({Clock(t)}, {part})");
            }

            Apply(_shopDoors, !_shopOpen && !people.Any(b => InShop(b.at)), people);
            // each house with somebody living in it
            _homesSeen.Clear();
            foreach (var n in All)
            {
                if (n == null || !n.Here || !n._placed) continue;
                var home = n.HomePlot();
                if (home == null || IsBig(home) || !_homesSeen.Add(home.id)) continue;
                bool latch = false, worked = false;
                foreach (var o in All)
                {
                    if (o == null || !o.Here) continue;
                    if (o._welcome && o.HomePlot() == home) latch = true;
                    if (!latch && o.HomePlot() == home && o.MateAtDoor(people)) latch = true;      // (it opens for the one who lives there with them)
                    if (o._working && o.WorkPlot() == home) worked = true;       // (somebody's house is somebody's workplace: open while they work)
                }
                Apply(DoorsOfPlot(home), !latch && !worked && !people.Any(b => InHouseOf(home, b.at.position)), people);
            }

            // what everyone else's game needs to know of it
            _shopLine = _shopOpen ? "open until " + Clock(ClosingNext()) : NextOpening();
            if (Net != null && Net.InRoom)
            {
                var state = new JObject { ["open"] = _shopOpen, ["line"] = _shopLine, ["shop"] = new JArray(_shopDoors.Where(d => d != null).Select(d => d.Id)), ["home"] = new JArray(_homeDoorSet.Where(d => d != null).Select(d => d.Id)) }.ToString(Formatting.None);
                if (state != _stateSent) { _stateSent = state; Net.SendEnvelope(NetGame.Everyone, "npc.state", state); }
            }
        }

        static readonly HashSet<string> _homesSeen = new HashSet<string>();

        static int ClosingNext()
        {
            var h = StoreHours(NpcClock.Day); int t = NpcClock.NowMin;
            return h.hasBreak && t < h.breakFrom ? h.breakFrom : h.closes;
        }

        static void Apply(List<Door> doors, bool locked, List<Body> people)
        {
            foreach (var d in doors)
            {
                if (d == null) continue;
                bool want = locked;
                if (want) foreach (var n in All) if (n != null && n._held == d) { want = false; break; }
                if (d.locked == want) continue;
                if (want)
                {
                    bool through = false;
                    foreach (var n in All) if (n != null && n._placed && !n._offStreet && n.Walking && FlatDistance(n._pos, d.Doorway) < 2.4f) { through = true; break; }
                    if (through) continue;                                                              // one of them on their own way through it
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
            if (door == null || Town.One == null) return;
            Town.One.StartCoroutine(KnockSound(door.Doorway));
            if (!Decides) return;
            string w = By(by);
            bool shop = _shopDoors.Contains(door);
            // whoever is in, of the people whose door it is: the nearest one awake
            var inside = All.Where(n => n != null && n.Present && (shop ? n.StoreStaff && n.AmInShop : n.AmHome && n.HomeDoors.Contains(door)))
                .OrderBy(n => n.Asleep ? 1 : 0).ThenBy(n => FlatDistance(n._pos, door.Doorway)).ToList();
            Debug.Log($"[People] {w} knocked at {(shop ? "the store door" : "a house door")}: {(inside.Count == 0 ? "nobody is in" : string.Join(", ", inside.Select(n => n.Name + " is " + n.WhereAmI())))}");
            if (inside.Count > 0) inside[0].HeardKnock(w, door, shop);
        }

        static System.Collections.IEnumerator KnockSound(Vector3 at)
        {
            for (int i = 0; i < 3; i++)
            {
                Games.Sounds.Play("knock", at, 0.8f, 1.05f + i * 0.04f);
                yield return new WaitForSeconds(0.17f);
            }
        }

        /// <summary>A knock at a door of theirs while they are in. By themselves they come to the door and open it
        /// (not in the night); in the middle of a talk their mind hears of it and decides.</summary>
        void HeardKnock(string w, Door door, bool shop)
        {
            if (Time.time - _knockAt < 4f && _knockDoor == door) return;
            if (!shop && Asleep) { Note("[Knocking at your door in the night: you don't get up for it.]"); return; }
            if (_held == door) return;
            _knockDoor = door; _knockAt = Time.time; _knockBy = w;
            if (Engaged)
            {
                Notice($"Someone is knocking at {DoorName(door)}{(shop && !_shopOpen ? " (the store is shut: " + NextOpening() + ")" : "")}. You can't see who it is from here. answer_door goes and opens it; or you can call out, or leave it.", true);
                return;
            }
            AnswerKnock(w);
        }

        async void AnswerKnock(string w)
        {
            try
            {
                string came = await AnswerDoor();
                if (this == null || _held == null) return;
                Note($"[{w} knocked; {came}]");
                if (!Engaged) Line("door", 0.3f, w);
            }
            catch (Exception e) { Debug.LogWarning("[People] " + Name + " couldn't answer the door: " + e.Message); }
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
                if (!Route(foot + inner * 1.0f, false, out _, out _)) { _knockDoor = null; return "you can't get to that door"; }
                _goingTo = null; _errand = "the door"; _lookAfter = foot - inner * 2f;
                float until = Time.time + 40f;
                while (Walking && Time.time < until) await System.Threading.Tasks.Task.Delay(100);
                if (this == null) return "";
            }
            _held = door; _heldAt = Time.time;
            Net.SetDoorLock(door, false);
            Net.RequestDoor(door, door.StateWanted(_pos), true);
            _knockDoor = null;
            _ownUntil = Time.time + (Engaged ? 240f : 20f);
            var there = Everybody().Where(b => b.at != null && FlatDistance(b.at.position, foot) < 4f).Select(b => b.name).ToList();
            string seen = there.Count == 0 ? "nobody is there now" : "it is " + string.Join(" and ", there);
            return $"you have gone to {DoorName(door)} and opened it: {seen}. The door stands open while you are at it. " + (shop ? "close_store shuts and locks it again; open_store lets them in to shop." : "invite_in asks them inside; shut_door closes and locks it again.");
        }

        string InviteIn()
        {
            if (!AmHome) return "you aren't at home";
            _welcome = true; _welcomeQuietSince = -1f;
            foreach (var d in HomeDoors) if (d != null && d.locked) Net.SetDoorLock(d, false);
            return "your doors are on the latch: they can come in (they walk through as through any door). Say so, and step back to let them by if you are in the doorway. The house locks up again when they have gone, or with shut_door.";
        }

        string ShutDoor()
        {
            var people = Everybody().Where(b => b.at != null).ToList();
            bool someone = people.Any(b => InHomeAt(b.at.position));
            _held = null; _welcome = false;
            foreach (var d in HomeDoors.Concat(_shopOpen || !StoreStaff ? Enumerable.Empty<Door>() : _shopDoors))
                if (d != null && d.State != 0 && !people.Any(b => d.SomeoneAt(b.at.position))) Net.RequestDoor(d, 0);
            _tickAt = 0;
            return someone ? "the door is shut, but someone is still inside your house: it will lock once they have gone (you would have to see them out)" : "shut and locked";
        }

        string OpenShop()
        {
            if (!StoreStaff) return "the store isn't yours to open";
            if (!AmInShop) return "you have to be at the store to open it";
            if (_shopOpen) return "the store is already open";
            _shopOpen = true; _openedByHand = true; _closedByHand = false; _held = null; _tickAt = 0;
            return $"you have unlocked the door: the store is open (out of its usual hours: {HoursSaid()}). It stays open until you close it or everyone who works here leaves.";
        }

        string CloseShop()
        {
            if (!StoreStaff) return "the store isn't yours to close";
            if (!_shopOpen) { _held = null; foreach (var d in _shopDoors) if (d != null && d.State != 0) Net.RequestDoor(d, 0); _tickAt = 0; return "the store is shut; the door is closed and locks"; }
            _shopOpen = false; _closedByHand = true; _openedByHand = false; _held = null; _tickAt = 0;
            bool someone = Everybody().Any(b => InShop(b.at));
            return someone ? "the store is closed to new customers; someone is still inside, so the door locks once they have gone" : "you have closed the store and locked the door";
        }

        // ------------------------------------------------------------------ the day itself

        Part _part = (Part)(-1);
        bool _toldClosing, _bedDone, _shouldWork, _wasAtWork;
        float _routineAt, _ownUntil, _closingSince = -1f, _potterAt, _strollUntil, _commute = 60f, _commuteAt = -999f;
        bool _quietArrival;
        int _roundAt = -1;
        string _arriveEmote;

        /// <summary>Their minutes for a stretch of real seconds (a walk's length against the clock they live by).</summary>
        static float TheirMinutes(float realSeconds) => realSeconds / Mathf.Max(0.01f, NpcClock.RealSeconds(1f));

        /// <summary>How long the walk between home and work takes, in seconds (measured on the map).</summary>
        void MeasureCommute()
        {
            if (!_mapReady || Time.time - _commuteAt < 60f) return;
            _commuteAt = Time.time + UnityEngine.Random.Range(0f, 10f);
            var home = HomePlaces().FirstOrDefault();
            Vector3? from = home != null ? home.at : (Vector3?)null;
            Vector3? to = StoreStaff ? (floor != null ? floor.keeperAt : (Vector3?)null) : WorksOnStreet ? WorkSpot() : null;
            if (!from.HasValue && !to.HasValue) return;
            from ??= StreetEnd(to.Value);
            to ??= StreetEnd(from.Value);
            if (!from.HasValue || !to.HasValue) return;
            if (!NavMesh.SamplePosition(from.Value, out var a, 3f, NavMesh.AllAreas) || !NavMesh.SamplePosition(to.Value, out var b, 3f, NavMesh.AllAreas)) return;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return;
            float len = 0; for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            _commute = len / WalkSpeed + 6f;
        }

        /// <summary>Should they be at work just now? (A break long enough to get home and back is spent at home; a
        /// short one where they work.)</summary>
        bool WorkNow(Hours h, int t, out Part part)
        {
            part = PartAt(t, h);
            if (part == Part.Off) return !h.dayOff && t < h.start && t >= h.start - Mathf.Min(240, Mathf.CeilToInt(TheirMinutes(Lead())));      // (on the way there)
            if (part != Part.Break) return true;
            bool longEnough = HomePlot() != null && NpcClock.RealSeconds(h.breakTo - h.breakFrom) > 2f * Mathf.Max(_commute, Lead()) + (NpcClock.ByGame ? 40f : 240f);
            if (!longEnough) return true;
            return t >= h.breakTo - (Mathf.CeilToInt(TheirMinutes(_commute)) + 1);
        }

        string HomeRoom(bool bed)
        {
            var places = HomePlaces().Where(p => p.name.EndsWith(" at home", StringComparison.Ordinal)).ToList();
            if (places.Count == 0) return null;
            var p = bed ? places.FirstOrDefault(x => x.name.Contains("bedroom")) : null;
            return (p ?? places[0]).name;
        }

        /// <summary>Where the day puts them when the world starts (null: away, off the street).</summary>
        Vector3? StartSpot(out string station, out float yaw)
        {
            station = null; yaw = 0;
            var h = MyHours(); int t = NpcClock.NowMin;
            if (WorkNow(h, t, out _))
            {
                if (who.job == NpcDoc.Jobs.Keeper && floor != null) { station = "counter"; yaw = Quaternion.LookRotation(floor.keeperFaces, Vector3.up).eulerAngles.y; return floor.keeperAt; }
                if (StoreStaff && floor != null) return StockSpot(floor, 0.8f);
                return WorksOnStreet ? WorkSpot() : null;
            }
            var home = HomePlaces().Where(p => p.name.EndsWith(" at home", StringComparison.Ordinal)).ToList();
            if (home.Count == 0) return null;
            station = "home";
            var bed = Night(t, h) ? home.FirstOrDefault(x => x.name.Contains("bedroom")) : null;
            return (bed ?? home[0]).at;
        }

        /// <summary>A spot out of doors at a plot: somewhere in its yard that isn't the house.</summary>
        static Vector3? YardSpot(StreetDoc.Plot plot)
        {
            for (int i = 0; i < 10; i++)
            {
                var m = new Vector2(UnityEngine.Random.Range(plot.x0 + 0.8f, plot.x1 - 0.8f), UnityEngine.Random.Range(plot.y0 + 0.8f, plot.y1 - 0.8f));
                if (RoomOf(plot, m) != null) continue;
                if (NavMesh.SamplePosition(OnGround(m), out var hit, 1.2f, NavMesh.AllAreas) && RoomOf(plot, PlanDoc.Plan(hit.position)) == null) return hit.position;
            }
            return NavMesh.SamplePosition(OnGround(plot.Gate - plot.Out * 1.5f), out var gate, 2f, NavMesh.AllAreas) ? gate.position : (Vector3?)null;
        }

        /// <summary>Where their work is, on the street: the next spot the job takes them to (null: nowhere on it).</summary>
        Vector3? WorkSpot()
        {
            var plot = WorkPlot();
            var f = floor;
            switch (who.job)
            {
                case NpcDoc.Jobs.Rounds:
                {
                    var gates = Gates(HomePlot());
                    if (gates.Count == 0) return null;
                    _roundAt = (_roundAt + 1) % gates.Count;
                    _lookAfter = gates[_roundAt].look;
                    return gates[_roundAt].at;
                }
                case NpcDoc.Jobs.Outdoors:
                {
                    if (plot != null && !plot.shop) return YardSpot(plot);
                    var spots = plot != null && f != null ? ShopPlaces(false).Where(p => p.name == "outside the store" || p.name == "the cart bay").ToList() : Gates();
                    if (spots.Count == 0) return null;
                    var s = spots[UnityEngine.Random.Range(0, spots.Count)];
                    var off = UnityEngine.Random.insideUnitCircle * 2.5f;
                    return NavMesh.SamplePosition(s.at + new Vector3(off.x, 0, off.y), out var hit, 2f, NavMesh.AllAreas) ? hit.position : s.at;
                }
                default:
                {
                    if (plot == null) return null;
                    if (plot.shop)
                    {
                        var aisles = f != null ? ShopPlaces(false).Where(p => p.name.StartsWith("aisle", StringComparison.Ordinal) || p.name == "the store floor").ToList() : new List<Place>();
                        return aisles.Count > 0 ? aisles[UnityEngine.Random.Range(0, aisles.Count)].at : (Vector3?)null;
                    }
                    var rooms = RoomsOf(plot).Where(r => FlatDistance(r.at, _pos) > 1.5f).ToList();
                    if (rooms.Count > 0) return rooms[UnityEngine.Random.Range(0, rooms.Count)].at;
                    return RoomsOf(plot).Any() ? (Vector3?)null : YardSpot(plot);
                }
            }
        }

        bool Busy => _thinking || Engaged || Time.time < _ownUntil || Time.time - _mindSpokeAt < 45f || (Time.time < _talkingUntil && Time.time - _lastHeardAt < 45f) || _knockDoor != null && Time.time - _knockAt < 60f || _held != null;

        void SetOff(string place, string why, bool think)
        {
            if (place == null) return;
            string said = GoToPlace(place);
            if (!said.StartsWith("you set off", StringComparison.Ordinal)) return;
            _quietArrival = !think;
            if (why != null) Notice(why, think);
        }

        /// <summary>A gesture everyone sees (their body here, and in everyone else's game).</summary>
        void Emote(string which)
        {
            if (_body != null) _body.PlayEmote(which);
            if (Net.InRoom) Net.SendEnvelope(NetGame.Everyone, "npc.emote", who.num + "|" + which);
        }

        void Routine()
        {
            if (Time.time < _routineAt || !_placed || !_mapReady) return;
            _routineAt = Time.time + 1f;
            // (out to eat: the day waits until they are back on the street)
            if (_atTable) return;
            if (_goingToEat) { if (Time.time > _eatBy || !Walking) EatOff(); else return; }
            if (StoreStaff && floor == null) return;
            MeasureCommute();
            var h = MyHours(); int t = NpcClock.NowMin;
            bool work = WorkNow(h, t, out var part);
            _shouldWork = work;

            if (part != _part)
            {
                bool first = (int)_part < 0;
                _part = part;
                _toldClosing = false; _closingSince = -1f; _ownUntil = 0f;
                if (part != Part.Off) _bedDone = false;
                if (!first)
                {
                    string place = h.place ? (StoreStaff ? "The store" : NpcDoc.PlaceName(who.work)) : null;
                    switch (part)
                    {
                        case Part.BeforeOpen: Note($"[It is {Clock(t)}: your working day begins. {place} opens at {Clock(h.opens)}.]"); break;
                        case Part.Open: Note(place != null ? $"[It is {Clock(t)}: opening time. {place} is open.]" : $"[It is {Clock(t)}: your working day begins.]"); break;
                        case Part.Break: Note($"[It is {Clock(t)}: your break, until {Clock(h.breakTo)}.{(place != null ? " " + place + " shuts for it." : "")}]"); break;
                        case Part.AfterClose: Note($"[It is {Clock(t)}: closing time. {place} is shut; you finish up until {Clock(h.end)}.]"); break;
                        case Part.Off: if (!h.dayOff) Note($"[It is {Clock(t)}: your working day is over.]"); break;
                    }
                }
            }

            // at work (for the store's board, and for doors): where the job is, in working hours, not on a break
            bool tea = work && TeaNow(t, part);
            bool atWork = AmAtWork;
            _working = work && atWork && !tea && part != Part.Break && part != Part.Off;
            if (_working) _wasAtWork = true;
            _away = !work ? (part == Part.Break ? "is on a break" : "has gone home") : tea ? "is on a tea break" : part == Part.Break ? "is on a break" : !atWork ? "is on the way in" : null;

            if (Walking || _following != null && Time.time < _ownUntil) return;
            if (Engaged || _thinking) return;       // in a talk: the day waits for it
            if (_outing != null) return;      // out for a ride on the underground (Npc.Deep.cs)
            if (_far != null) return;         // on foot over the land, between the street and the town (Npc.Walk.cs)
            if (_riteAt != null && Time.time >= _riteUntil) _riteAt = null;
            if (ShowHolds()) return;      // out to see the fireworks (Npc.Show.cs)
            if (RiteHolds) return;      // at a wedding, or on the way to one (Npc.Hearts.cs)

            // on the railway, or due there (Npc.Rail.cs)
            if (RailDay(work) || CoastDay(work)) return;

            // in the town, or due there (Npc.Town.cs)
            if (TownDay(work, t, h)) return;

            // away, off the street: back onto it when the day wants them there
            if (_offStreet)
            {
                if (Time.time < _townDueAt) return;      // (on the way back from the town)
                bool stroll = !work && HomePlot() == null && StrollDue(t, h); if (stroll && UnityEngine.Random.value < 0.4f && RideDue(t, h, out var ride)) { RideOut(ride); return; }
                if (!(work ? WorksOnStreet : HomePlot() != null || stroll)) return;
                if (!ComeOn()) return;
                if (stroll) Stroll();
                return;
            }

            // the store shut with people still inside: they are told once, kindly, and given a few minutes
            if (StoreStaff && AmInShop && !_shopOpen && _storePart != Part.Open)
            {
                var customers = Everybody().Where(b => b.at != null && InShop(b.at)).Select(b => b.name).ToList();
                if (customers.Count > 0)
                {
                    if (!_toldClosing)
                    {
                        _toldClosing = true; _closingSince = Time.time;
                        Note($"[The store is shut now ({NextOpening()}) and {string.Join(" and ", customers)} {(customers.Count == 1 ? "is" : "are")} still inside. The door locks once they have gone.]");
                        if (StaffIn.OrderBy(n => n.who.num).FirstOrDefault() == this) Line("closing", 0.5f);
                    }
                    if (!work && Time.time - _closingSince < 240f) return;       // waits for them before going
                }
            }

            // a tea break in the stock room, while someone else keeps the store
            if (tea)
            {
                bool inStock = floor != null && Vector3.Dot(_pos - floor.door, floor.inward) > Supermarket.Sales + 0.3f;
                if (!inStock && !Busy) SetOff("the stock room", $"It is {Clock(t)}: your tea break, a quarter of an hour in the stock room.", false);
                return;
            }

            if (work && !atWork)
            {
                if (Busy && part != Part.Open && part != Part.BeforeOpen) return;
                if (Time.time < _ownUntil) return;
                _following = null; _strollUntil = 0;
                if (!WorksOnStreet) { Note($"[It is {Clock(t)}: you set off for work, away along the street.]"); LeaveStreet(); return; }
                if (StoreStaff) SetOff(WorkPlace(), part == Part.Break ? $"It is {Clock(t)}: your break is nearly over. You set off back to the store." : $"It is {Clock(t)}: you lock up behind you and set off for the store.", false);
                else
                {
                    var at = WorkSpot();
                    if (at.HasValue && HandGo(at.Value, _lookAfter, false, "work")) Note($"[It is {Clock(t)}: you set off for work.]");
                }
                return;
            }
            bool home = HomePlot() != null && AmHome;
            if (!work && !home)
            {
                if (Time.time < _strollUntil) return;        // out for a walk
                if (Time.time < _ownUntil || (Busy && !AmInShop)) return;
                _following = null;
                bool fromWork = _wasAtWork;
                _wasAtWork = false;
                if (fromWork && part == Part.Off) Line("off");
                if (HomePlot() == null) { LeaveStreet(); return; }
                SetOff(HomeRoom(false), part == Part.Break ? $"It is {Clock(t)}: you go home for your break. Back at {Clock(h.breakTo)}." : fromWork ? "You set off home." : null, false);
                return;
            }
            if (Busy) { _potterAt = Mathf.Max(_potterAt, Time.time + 20f); return; }

            // at home at night: to bed
            if (!work && Night(t, h))
            {
                if (!_bedDone && !_welcome)
                {
                    _bedDone = true;
                    string bed = HomeRoom(true);
                    if (bed != null && !WhereAmI().Contains("bedroom")) SetOff(bed, $"It is {Clock(t)}: you go to bed.", false);
                }
                return;
            }

            // at work: the store's people have their jobs on the board (ShopWork); anyone else does what their job is
            if (work) { if (!StoreStaff) WorkAbout(); return; }

            // at home with the time their own: nobody stands on one spot all day
            if (Testing && !PeopleTesting) return;
            if (_potterAt <= 0) _potterAt = Time.time + UnityEngine.Random.Range(40f, 120f) / Hurry;
            if (Time.time < _potterAt) return;
            _potterAt = Time.time + UnityEngine.Random.Range(150f, 320f) / Hurry;
            if (UnityEngine.Random.value < 0.05f && CoastDue(t, h)) { CoastOut(); return; }
            if (UnityEngine.Random.value < 0.14f && RideDue(t, h, out var trip)) { RideOut(trip); return; }
            if (StrollDue(t, h) && UnityEngine.Random.value < 0.35f) { Stroll(); return; }
            var rooms = HomePlaces().Where(p => p.name.EndsWith(" at home", StringComparison.Ordinal) && FlatDistance(p.at, _pos) > 1.5f).ToList();
            if (rooms.Count > 0) { var r = rooms[UnityEngine.Random.Range(0, rooms.Count)]; SetOff(r.name, null, false); }
        }

        /// <summary>The work of a job that is being somewhere: from room to room indoors, about the yard out of doors
        /// (down on their knees at a bed now and then), gate to gate on a round.</summary>
        void WorkAbout()
        {
            if (Time.time < _potterAt) return;
            var at = WorkSpot();
            float stay = who.job == NpcDoc.Jobs.Rounds ? UnityEngine.Random.Range(6f, 14f) : who.job == NpcDoc.Jobs.Outdoors ? UnityEngine.Random.Range(25f, 70f) : UnityEngine.Random.Range(40f, 120f);
            if (!at.HasValue || !Route(at.Value, false, out float len, out _)) { _potterAt = Time.time + 20f; return; }
            _goingTo = null; _errand = Title; _station = null; _following = null;
            if (who.job != NpcDoc.Jobs.Rounds) _lookAfter = null;
            _arriveEmote = who.job == NpcDoc.Jobs.Outdoors && UnityEngine.Random.value < 0.6f ? "kneel" : null;
            _potterAt = Time.time + len / Pace + stay / Hurry;
        }

        /// <summary>What they call their work.</summary>
        public string Title => !string.IsNullOrWhiteSpace(who.title) ? who.title.Trim() : NpcDoc.Jobs.Title(who.job);

        /// <summary>Is it a time of day for a walk (not at night, not when work is about to start)?</summary>
        bool StrollDue(int t, Hours h)
        {
            if (t < 7 * 60 + 30 || t > 21 * 60 || Night(t, h)) return false;
            if (HomePlot() != null) return true;
            // (someone with no house here comes by now and then)
            if (_potterAt <= 0) _potterAt = Time.time + UnityEngine.Random.Range(60f, 400f) / Hurry;
            if (Time.time < _potterAt) return false;
            _potterAt = Time.time + UnityEngine.Random.Range(500f, 1100f) / Hurry;
            return true;
        }

        /// <summary>A walk along the street: to somebody's gate, the front of the store, round its aisles when it is
        /// open; a little while there, then home again (the day sees to that).</summary>
        void Stroll()
        {
            var spots = Gates(HomePlot());
            if (floor != null) spots.AddRange(ShopPlaces(false).Where(p => p.name == "outside the store" || _shopOpen && (p.name == "the store floor" || p.name.StartsWith("aisle", StringComparison.Ordinal))));
            if (spots.Count == 0) return;
            var s = spots[UnityEngine.Random.Range(0, spots.Count)];
            if (!Route(s.at, false, out float len, out _)) return;
            _goingTo = null; _errand = "a walk to " + s.name; _lookAfter = s.look; _station = null; _following = null;
            _strollUntil = Time.time + len / Pace + UnityEngine.Random.Range(20f, 70f) / Hurry;
        }
    }
}
