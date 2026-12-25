using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Cooking;
using Together.Net;
using UnityEngine;

namespace Together.Build
{
    /// <summary>Someone who works at the shop, as the jobs board and the work see them (the shopkeeper, the co-worker).</summary>
    public interface IShopHand
    {
        string HandName { get; }
        /// <summary>Has a body and is somewhere (in the game that decides).</summary>
        bool HandHere { get; }
        Vector3 HandPos { get; }
        float HandYaw { get; }
        bool HandWalking { get; }
        /// <summary>At work just now: in the shop, in their working hours, not on a break.</summary>
        bool HandWorking { get; }
        /// <summary>Not talking with someone, thinking, or off on an errand of their own.</summary>
        bool HandFree { get; }
        /// <summary>Why they are not working just now (on a tea break, the shop's break, gone home), or null.</summary>
        string HandAway { get; }
        /// <summary>Sets off for a spot, quietly (the work's own errand: nothing to tell them when they get there).</summary>
        bool HandGo(Vector3 at, Vector3? look, bool exact, string what);
        /// <summary>Has the first say in who does what (whoever keeps the store).</summary>
        bool HandLeads { get; }
        void HandLook(Vector3 at);
    }

    /// <summary>The jobs in the shop that the people who work there share out.</summary>
    public static class ShopJobs
    {
        public const string Till1 = "till1", Till2 = "till2", Deli = "deli", Restock = "restock", Trolleys = "trolleys", Stockroom = "stockroom";
        public static readonly string[] All = { Till1, Till2, Deli, Restock, Trolleys, Stockroom };

        public static string Said(string job) => job switch
        {
            Till1 => "register 1", Till2 => "register 2", Deli => "the deli counter", Restock => "restocking the shelves",
            Trolleys => "fetching carts", Stockroom => "the stock room", _ => job,
        };

        public static string Short(string job) => job switch { Till1 => "register 1", Till2 => "register 2", Stockroom => "stock room", _ => job };

        /// <summary>A job as a mind might write it ("Till 1", "till_2", "the deli", "restocking"), or null.</summary>
        public static string Parse(string s)
        {
            s = new string((s ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
            if (s.Length == 0) return null;
            if (s.Contains("till1") || s.Contains("register1") || s == "till" || s == "register" || s == "1") return Till1;
            if (s.Contains("till2") || s.Contains("register2") || s == "2") return Till2;
            if (s.Contains("deli") || s.Contains("counter")) return Deli;
            if (s.Contains("restock") || s.Contains("shel") || s.Contains("gap")) return Restock;
            if (s.Contains("trolley") || s.Contains("cart")) return Trolleys;
            if (s.Contains("stock")) return Stockroom;
            return null;
        }

        public static List<string> List(JToken t)
        {
            var list = new List<string>();
            if (t is JArray a) foreach (var x in a) list.Add(Parse((string)x));
            else if (t != null && t.Type == JTokenType.String) foreach (var x in ((string)t).Split(',', '+', ';', '&', '/')) list.Add(Parse(x.Replace(" and ", ",")));
            return list.Where(x => x != null).Distinct().ToList();
        }

        public static string Joined(IEnumerable<string> jobs, bool shortly = true)
        {
            var l = jobs.Select(j => shortly ? Short(j) : Said(j)).ToList();
            if (l.Count == 0) return shortly ? "nothing" : "nothing in particular";
            if (shortly) return string.Join(" + ", l);
            return l.Count == 1 ? l[0] : string.Join(", ", l.Take(l.Count - 1)) + " and " + l.Last();
        }
    }

    /// <summary>
    /// Who does what in the store. The people at work share the jobs out between them by plain rule (nobody's mind is
    /// asked: it costs nothing), only when the picture changes: the start of a shift, one of them going on a break or
    /// coming back, a line at the registers, someone wanting the deli counter, a lot of gaps on the shelves, carts left
    /// out. Not more often than every few minutes unless it matters. What comes of it is a plain board (register 1,
    /// register 2, the deli counter, restocking, carts, the stock room), and each of them then works their jobs
    /// without a thought (ShopWork). With only one of them at work, everything is theirs.
    /// </summary>
    public static class ShopBoard
    {
        static readonly Dictionary<string, string> _jobs = new Dictionary<string, string>();
        /// <summary>How many times the jobs have been shared out between two or more of them.</summary>
        public static int Shares { get; private set; }
        public static string LastLine { get; private set; } = "";

        public static string Who(string job) => _jobs.TryGetValue(job, out var w) ? w : null;
        public static bool Has(string who, string job) => who != null && Who(job) == who;
        public static List<string> JobsOf(string who) => ShopJobs.All.Where(j => Has(who, j)).ToList();

        /// <summary>The board in a few words: "Robin till 1 + deli, Sam restock + trolleys".</summary>
        public static string Said()
        {
            var people = _jobs.Values.Distinct().ToList();
            if (people.Count == 0) return "nobody on anything";
            return string.Join(", ", people.Select(p => p + " " + ShopJobs.Joined(JobsOf(p))));
        }

        /// <summary>The board as one of them is told it.</summary>
        public static string SaidFor(string me)
        {
            var mine = JobsOf(me);
            var others = _jobs.Values.Distinct().Where(p => p != me).ToList();
            string s = "you have " + ShopJobs.Joined(mine, false);
            foreach (var o in others) s += "; " + o + " has " + ShopJobs.Joined(JobsOf(o), false);
            return s;
        }

        static IEnumerable<IShopHand> Hands()
        {
            foreach (var n in Npc.All) if (n != null && n.StoreStaff && n.Present) yield return n;
        }

        // ------------------------------------------------------------------ what bears on it

        static float _deliAskedAt = -999f, _watchAt, _lastAt = -999f;
        static string _deliAskedBy, _want, _onKey = "", _staffedSent;
        static bool _wantBig, _shiftTalked;
        static readonly HashSet<string> _cameIn = new HashSet<string>();
        static readonly Dictionary<string, float> _raised = new Dictionary<string, float>();
        // (when each stopped work last, and why; and the board the two of them last settled on)
        static readonly Dictionary<string, (float at, string why)> _left = new Dictionary<string, (float, string)>();
        static Dictionary<string, string> _pairJobs;
        static string _pairKey;
        static Npc.DayPart _partWas = (Npc.DayPart)(-1);
        static bool _restockedEarly;
        /// <summary>(a test can stand customers at the tills without bodies)</summary>
        public static int TestQueue = -1;

        /// <summary>A customer asked for the deli counter (or is standing at it).</summary>
        public static void DeliAsked(string by)
        {
            if (Time.time - _deliAskedAt > 20f) Debug.Log($"[Shop] {by} wants the deli counter");
            _deliAskedAt = Time.time; _deliAskedBy = by;
        }
        public static bool DeliWanted => Time.time - _deliAskedAt < 90f / Npc.Hurry;

        /// <summary>How many customers with shopping are standing by the tills.</summary>
        public static int Queue()
        {
            if (TestQueue >= 0) return TestQueue;
            var floor = ShopFloor.Current;
            if (floor == null) return 0;
            var tills = floor.tills.Where(t => t != null && !t.self).ToList();
            return Npc.Customers().Count(c => c.basket > 0 && c.at.HasValue && tills.Any(t => Flat(c.at.Value - t.customer) < 3.5f));
        }

        static float Flat(Vector3 d) { d.y = 0; return d.magnitude; }

        /// <summary>Something has changed that may want the jobs shared out again. big: it can't wait for the next
        /// quiet few minutes (it still waits its turn behind a talk already under way).</summary>
        static void Want(string key, string why, bool big)
        {
            // (the same thing raised again is left a few minutes: they have already talked it over)
            if (key != null && _raised.TryGetValue(key, out float at) && Time.time - at < 240f / Npc.Hurry) return;
            if (key != null) _raised[key] = Time.time;
            _want = _want == null ? why : _want.Contains(why) ? _want : _want + "; " + why;
            _wantBig |= big;
        }

        /// <summary>Every frame, in the game that decides.</summary>
        public static void Watch()
        {
            if (!Kitchen.Decides || Time.time < _watchAt) return;
            _watchAt = Time.time + 0.5f;
            var floor = ShopFloor.Current;
            if (floor == null) return;
            var hands = Hands().ToList();
            var on = hands.Where(h => h.HandHere && h.HandWorking).ToList();

            // before opening every gap is filled (both of them see to it); the last few as the doors open
            var part = Npc.PartNow;
            if (part != _partWas)
            {
                if (part == Npc.DayPart.BeforeOpen) _restockedEarly = false;
                if (part == Npc.DayPart.Open && _partWas == Npc.DayPart.BeforeOpen && on.Count > 0 && floor.GapCount > 0)
                {
                    int n = floor.Restock();
                    Npc.FilledAll();
                    Debug.Log($"[Shop] opening time: the last {n} gaps were filled as the doors opened");
                }
                _partWas = part;
            }
            if (part == Npc.DayPart.BeforeOpen && on.Count > 0 && floor.GapCount == 0 && !_restockedEarly) { _restockedEarly = true; Debug.Log("[Shop] before opening: every shelf is full"); }

            // who is at work has changed: someone came in, went on a break, came back, went home
            string key = string.Join("+", on.Select(h => h.HandName));
            if (part == Npc.DayPart.Off) { _cameIn.Clear(); _shiftTalked = false; _pairJobs = null; }
            if (key != _onKey)
            {
                var was = _onKey.Length == 0 ? new List<string>() : _onKey.Split('+').ToList();
                var now = on.Select(h => h.HandName).ToList();
                var why = new List<string>();
                bool stepped = true;        // (everyone back has only stepped out a moment: not a break, not home)
                foreach (var h in hands)
                {
                    bool w = was.Contains(h.HandName), n = now.Contains(h.HandName);
                    if (!w && n)
                    {
                        bool first = _cameIn.Add(h.HandName);
                        why.Add(h.HandName + (first ? " has come in to work" : " is back on the floor"));
                        stepped &= !first && _left.TryGetValue(h.HandName, out var l) && (l.why == null || l.why == "is on the way in") && Time.time - l.at < 120f / Npc.Hurry;
                    }
                    else if (w && !n)
                    {
                        why.Add(h.HandName + " " + (h.HandAway ?? "has stopped work"));
                        _left[h.HandName] = (Time.time, h.HandAway);
                        if (h.HandAway == null || h.HandAway == "is on the way in")
                            Debug.Log($"[Shop] {h.HandName} is off the floor during working hours: {(floor.Inside(h.HandPos) ? "inside" : $"outside, {Flat(h.HandPos - floor.door):0.0} m from the door")}{(h.HandWalking ? ", walking" : "")}");
                    }
                }
                _onKey = key;
                string reason = why.Count > 0 ? string.Join(", ", why.Distinct()) : "who is at work has changed";
                if (on.Count <= 1) Alone(on.FirstOrDefault(), reason);
                else if (stepped && _pairJobs != null && _pairKey == key)
                {
                    // back from a moment out of the door: the jobs as they were, nothing to talk over
                    _jobs.Clear();
                    foreach (var kv in _pairJobs) _jobs[kv.Key] = kv.Value;
                    _want = null; _wantBig = false; LastLine = Said();
                    Debug.Log($"[Shop] roles: {LastLine} (as before; {reason})");
                }
                else
                {
                    // (both at work for the first time today: the start of a shift)
                    if (!_shiftTalked) { _shiftTalked = true; reason = "the start of the shift (" + reason + ")"; }
                    Want(null, reason, true);
                }
            }
            if (on.Count >= 2)
            {
                if (Queue() >= 2 && (Who(ShopJobs.Till1) == null || Who(ShopJobs.Till2) == null)) Want("queue", "a line is forming at the registers", true);
                // (the deli wanted while whoever has it is tied to a register: somebody else takes it)
                if (DeliWanted && (Who(ShopJobs.Deli) == null || Who(ShopJobs.Deli) == Who(ShopJobs.Till1))) Want("deli", (_deliAskedBy ?? "a customer") + " wants the deli counter", true);
                if (floor.GapCount >= 10 && Who(ShopJobs.Restock) == null) Want("gaps", floor.GapCount + " gaps on the shelves", false);
                if (ShopWork.TrolleysOut().Count >= 2 && Who(ShopJobs.Trolleys) == null) Want("trolleys", "carts left out", false);
                float wait = (_wantBig ? 6f : 240f) / Npc.Hurry;
                if (_want != null && Time.time - _lastAt >= wait) Share(on, _want);
            }
            else { _want = null; _wantBig = false; }

            // who is on which till, for everyone's game
            string staffed = string.Join(",", floor.tills.Where(t => t != null && !t.self).Select(t => t.number + ":" + (t.staffed ?? "")));
            if (staffed != _staffedSent)
            {
                _staffedSent = staffed;
                var net = NetGame.Instance;
                if (net != null && net.InRoom) net.SendEnvelope(NetGame.Everyone, "shop.board", new JObject { ["board"] = Said(), ["staffed"] = staffed }.ToString(Formatting.None));
            }
        }

        /// <summary>A guest's game: who is on which till, as the host's game says.</summary>
        public static void Heard(string header)
        {
            try
            {
                var h = JObject.Parse(header);
                var floor = ShopFloor.Current;
                if (floor == null) return;
                foreach (var part in ((string)h["staffed"] ?? "").Split(','))
                {
                    var bits = part.Split(':');
                    if (bits.Length < 2 || !int.TryParse(bits[0], out int n)) continue;
                    var till = floor.tills.FirstOrDefault(t => t != null && t.number == n);
                    if (till != null) till.staffed = bits[1].Length > 0 ? bits[1] : null;
                }
            }
            catch (Exception) { }
        }

        /// <summary>One of them at work (or none): everything is theirs, no talk needed.</summary>
        static void Alone(IShopHand h, string why)
        {
            _jobs.Clear();
            if (h != null) foreach (var j in ShopJobs.All) _jobs[j] = h.HandName;
            _want = null; _wantBig = false;
            LastLine = h != null ? $"{h.HandName} everything" : "nobody at work";
            Debug.Log($"[Shop] roles: {LastLine} ({why})");
        }

        // ------------------------------------------------------------------ sharing them out

        /// <summary>The jobs shared out among whoever is at work, by plain rule (nobody's mind is asked): whoever keeps
        /// the store has register 1, and the deli counter while nobody is asking for it; the next has the shelves, and
        /// register 2 when a line forms; carts and the stock room go to whoever has least. A word or two passes
        /// between them as it changes, if anyone is near enough to hear.</summary>
        static void Share(List<IShopHand> on, string why)
        {
            _want = null; _wantBig = false;
            _lastAt = Time.time;
            Shares++;
            var hands = on.OrderBy(h => h.HandLeads ? 0 : 1).ThenBy(h => h.HandName, StringComparer.OrdinalIgnoreCase).ToList();
            IShopHand lead = hands[0], second = hands[1], third = hands.Count > 2 ? hands[2] : null, last = hands[hands.Count - 1];
            bool queue = Queue() >= 2, deliWanted = DeliWanted;
            _jobs.Clear();
            _jobs[ShopJobs.Till1] = lead.HandName;
            if (queue) _jobs[ShopJobs.Till2] = second.HandName;
            var deli = !deliWanted ? lead : third ?? (queue ? lead : second);
            _jobs[ShopJobs.Deli] = deli.HandName;
            _jobs[ShopJobs.Restock] = (queue && third != null ? third : second).HandName;
            _jobs[ShopJobs.Trolleys] = (third ?? second).HandName;
            _jobs[ShopJobs.Stockroom] = last.HandName;
            LastLine = Said();
            _pairJobs = new Dictionary<string, string>(_jobs); _pairKey = _onKey;
            Debug.Log($"[Shop] roles: {LastLine} (by rule, no calls; why: {why})");
            foreach (var h in on) (h as Npc)?.Told($"The jobs at the store have been shared out: {SaidFor(h.HandName)}.");
            // a word between them
            var a = lead as Npc; var b = second as Npc;
            if (a == null || b == null) return;
            if (queue) { a.SayAside($"{b.Name}, can you open register 2?"); b.SayAside("On it.", 2.5f); }
            else if (deliWanted && deli != lead) { a.SayAside($"{deli.HandName}, the deli counter, please."); (deli as Npc)?.SayAside("Coming.", 2.5f); }
            else if (why != null && why.Contains("start of the shift")) { a.SayAside($"Morning, {b.Name}. I'll take the register."); b.SayAside("I'll do the shelves.", 2.5f); }
        }

        /// <summary>Back to nothing (the shop was built again, or a test starts over).</summary>
        public static void Reset() { _jobs.Clear(); _onKey = ""; _want = null; _raised.Clear(); _lastAt = -999f; _cameIn.Clear(); _shiftTalked = false; _left.Clear(); _pairJobs = null; _pairKey = null; }
    }

    /// <summary>
    /// One person's share of the work, done without a thought: from the board, where they are wanted most just now (a
    /// till with someone waiting, the deli with someone at it, gaps on the shelves, a trolley left out, the stock room)
    /// and then the plain doing of it: walking there and standing at the till, fetching a case from the stock room and
    /// filling the gaps a few at a time, pushing a trolley back to the bay.
    /// </summary>
    public class ShopWork
    {
        readonly IShopHand _me;
        public ShopWork(IShopHand me) { _me = me; }

        float _until, _idleFrom = -1f, _sendAt, _trolleyYaw;
        ShopTill _till;
        int _carrying;
        bool _taking;
        Vector3? _went;           // the last spot they set off for (they are there once the walk ends, as near as the map lets them)
        ShopTrolley _trolley, _goingFor;
        string _where = "";
        /// <summary>What they are doing, in words, for their mind.</summary>
        public string Doing { get; private set; } = "";
        public int Filled { get; private set; }
        public int Fetched { get; private set; }
        public ShopTill Till => _till;
        public bool Pushing => _trolley != null;
        /// <summary>Out of the shop on its business (going for a trolley left out, pushing it back, walking back in from
        /// the bay): still at work.</summary>
        public bool Out => _goingFor != null || _trolley != null || _wasOut;
        bool _wasOut;

        static float Flat(Vector3 d) { d.y = 0; return d.magnitude; }
        float After(float seconds) => Time.time + seconds / Npc.Hurry;

        bool There(Vector3 p) => Flat(_me.HandPos - p) < 0.45f || (!_me.HandWalking && _went.HasValue && Flat(_went.Value - p) < 0.05f && Flat(_me.HandPos - p) < 1.6f);

        bool Go(Vector3 at, Vector3? look, bool exact, string what)
        {
            if (There(at)) { if (look.HasValue) _me.HandLook(look.Value); return true; }
            _went = at;
            return _me.HandGo(at, look, exact, what);
        }

        /// <summary>Off the floor (home, a break): whatever was in hand is left as it is.</summary>
        public void Stop()
        {
            Release();
            if (_trolley != null) { _trolley = null; Doing = ""; }
            _goingFor = null; _taking = false; _idleFrom = -1f; _wasOut = false;
        }

        void Release()
        {
            if (_till != null && _till.staffed == _me.HandName) _till.staffed = null;
            _till = null;
        }

        /// <summary>Every frame (after they have moved): a trolley they push rolls in front of them.</summary>
        public void Carry()
        {
            if (_trolley == null) return;
            if (_trolley == null || !_trolley.gameObject.activeInHierarchy || ShopTrolley.Mine == _trolley) { _trolley = null; return; }
            var fwd = Quaternion.Euler(0, _me.HandYaw, 0) * Vector3.forward;
            var want = _me.HandPos + fwd * 1.0f;
            var rot = Quaternion.Euler(0, _me.HandYaw - _trolleyYaw, 0);
            var t = _trolley.transform;
            t.SetPositionAndRotation(Vector3.Lerp(t.position, want, 1f - Mathf.Exp(-14f * Time.deltaTime)), Quaternion.Slerp(t.rotation, rot, 1f - Mathf.Exp(-10f * Time.deltaTime)));
            if (Time.time > _sendAt) { _sendAt = Time.time + 0.3f; Send(_trolley); }
        }

        static void Send(ShopTrolley tr)
        {
            var p = tr.GetComponent<Placed>();
            if (p == null) return;
            var s = new HouseLayout.State { key = p.key, id = p.catalogueId, present = true, pos = tr.transform.position, rot = tr.transform.rotation };
            var net = NetGame.Instance;
            if (net != null) net.SendHandPlace(s, false); else HouseLayout.Apply(s, true);
        }

        /// <summary>The work, a step at a time (several times a second, in the game that decides).</summary>
        public void Tick()
        {
            var floor = ShopFloor.Current;
            if (floor == null || !_me.HandHere || !_me.HandWorking) { Stop(); return; }
            // standing at a till is being on it (as near as the map lets them: There() allows the same)
            if (_till != null && !There(_till.cashier)) Release();
            if (_trolley != null)
            {
                // pushing one back: at the bay it goes back in the row
                if (_me.HandWalking) return;
                var p = _trolley.GetComponent<Placed>();
                if (p != null) Shop.TrolleyBack(p.key);
                Debug.Log($"[Shop] {_me.HandName} put a cart back in the row");
                _trolley = null; Fetched++; Doing = "";
                _until = After(1.5f);
                return;
            }
            if (!_me.HandFree || _me.HandWalking || Time.time < _until) return;
            var jobs = ShopBoard.JobsOf(_me.HandName);
            // a trolley they were going for that is no longer theirs to fetch (the board changed, someone else took it)
            if (_goingFor != null && (!jobs.Contains(ShopJobs.Trolleys) || !TrolleysOut(this).Contains(_goingFor))) _goingFor = null;
            // out of the door on the shop's business and done with it: back inside first
            if (_wasOut && _goingFor == null)
            {
                if (floor.Inside(_me.HandPos)) _wasOut = false;
                else { var back = floor.door + floor.inward * 2f; Doing = "going back into the store"; if (!Go(back, back + floor.inward, false, "back into the store")) _wasOut = false; return; }
            }

            bool open = Npc.ShopOpen, before = Npc.PartNow == Npc.DayPart.BeforeOpen;
            var customers = Npc.Customers();
            int gaps = floor.GapCount;
            ShopTill TillOf(string job) => floor.tills.FirstOrDefault(t => t != null && !t.self && t.number == (job == ShopJobs.Till1 ? 1 : 2));
            var myTills = jobs.Where(j => j == ShopJobs.Till1 || j == ShopJobs.Till2).Select(TillOf).Where(t => t != null).ToList();
            bool deli = jobs.Contains(ShopJobs.Deli);

            // 1. before opening, every gap is filled first (both of them)
            if (before && gaps > 0) { Restock(floor, true); return; }
            // 2. a till of theirs with someone waiting at it, or shopping in a basket somewhere in the shop
            if (open)
            {
                var waiting = myTills.FirstOrDefault(t => customers.Any(c => c.at.HasValue && Flat(c.at.Value - t.customer) < 2.5f))
                    ?? (customers.Any(c => c.basket > 0) ? myTills.FirstOrDefault() : null);
                if (waiting != null) { AtTill(waiting); return; }
                // 3. the deli, when someone is at it or has asked for it
                if (deli && (ShopBoard.DeliWanted || customers.Any(c => c.at.HasValue && Flat(c.at.Value - floor.counterCustomer) < 2.2f))) { AtDeli(floor); return; }
            }
            // 4. the gaps, a few at a time
            if (jobs.Contains(ShopJobs.Restock) && gaps > 0) { Restock(floor, false); return; }
            // 5. a trolley left out
            if (jobs.Contains(ShopJobs.Trolleys) && Fetch(floor)) return;
            // 6. someone in the shop: be ready at the till, or the deli
            if (open && customers.Count > 0 && myTills.Count > 0) { AtTill(myTills[0]); return; }
            // 7. the stock room
            if (jobs.Contains(ShopJobs.Stockroom)) { Stockroom(floor); return; }
            // 8. nothing pressing: back to their place after a while, or a look round the shelves
            Vector3? home = myTills.Count > 0 ? myTills[0].cashier : deli ? floor.counter : (Vector3?)null;
            if (home.HasValue && There(home.Value)) { if (myTills.Count > 0) AtTill(myTills[0]); else AtDeli(floor); return; }
            Release();
            if (_idleFrom < 0) { _idleFrom = Time.time; return; }
            if (Time.time - _idleFrom < 25f / Npc.Hurry) return;
            _idleFrom = -1f;
            if (home.HasValue) { if (myTills.Count > 0) AtTill(myTills[0]); else AtDeli(floor); return; }
            if (Npc.Testing) return;
            Potter(floor);
        }

        void AtTill(ShopTill t)
        {
            _idleFrom = -1f;
            if (_till != null && _till != t) Release();
            if (!There(t.cashier)) { Doing = "going to register " + t.number; Go(t.cashier, t.cashier + t.faces * 2f, true, "till " + t.number); return; }
            _me.HandLook(t.cashier + t.faces * 2f);
            if (t.staffed != _me.HandName) { t.staffed = _me.HandName; Debug.Log($"[Shop] {_me.HandName} is on register {t.number}"); }
            _till = t;
            Doing = "on register " + t.number;
            _until = After(1f);
        }

        void AtDeli(ShopFloor floor)
        {
            _idleFrom = -1f;
            Release();
            if (!There(floor.counter)) { Doing = "going to the deli counter"; Go(floor.counter, floor.counter + floor.counterFaces * 2f, true, "the deli counter"); return; }
            _me.HandLook(floor.counter + floor.counterFaces * 2f);
            Doing = "serving at the deli counter";
            _until = After(1f);
        }

        Vector3 StockSpot(ShopFloor floor, float along = 0f)
        {
            var across = Vector3.Cross(Vector3.up, floor.inward).normalized;
            return floor.stockroom + across * along;
        }

        /// <summary>A case from the stock room, then the gaps nearest them, one thing at a time.</summary>
        void Restock(ShopFloor floor, bool before)
        {
            _idleFrom = -1f;
            Release();
            if (_carrying <= 0)
            {
                var spot = StockSpot(floor, (_me.HandName.Length % 2 == 0 ? 1f : -1f) * 0.8f);
                if (!There(spot)) { Doing = "going to the stock room for a case of stock"; _taking = false; if (!Go(spot, spot + floor.inward, false, "the stock room")) _carrying = 8; return; }
                if (!_taking) { _taking = true; Doing = "taking a case of stock in the stock room"; _until = After(2.5f); return; }
                _taking = false;
                _carrying = before ? 16 : 8;
                return;
            }
            var gap = floor.All.Where(g => g.gone).OrderBy(g => Flat(g.stand - _me.HandPos)).FirstOrDefault();
            if (gap == null) return;
            if (!There(gap.stand))
            {
                _where = floor.Describe(gap.where) ?? gap.where;
                Doing = "restocking " + _where;
                if (!Go(gap.stand, gap.transform.position, false, "the gaps " + _where))
                {
                    // (somewhere the map can't take them: filled from as near as they can get, and said)
                    Debug.LogWarning($"[Shop] {_me.HandName} can't walk to the gap at {gap.where} ({gap.id}); filled it from where they stand");
                    gap.PutBack(); _carrying--; Filled++; Npc.FilledOne(gap);
                }
                return;
            }
            _me.HandLook(gap.transform.position);
            gap.PutBack();
            _carrying--; Filled++;
            Npc.FilledOne(gap);
            Doing = "restocking " + _where;
            _until = After(before ? 0.6f : 1.3f);
        }

        // ------------------------------------------------------------------ trolleys

        static readonly Dictionary<ShopTrolley, (Vector3 at, float since)> _still = new Dictionary<ShopTrolley, (Vector3, float)>();
        static float _stillAt;

        /// <summary>Trolleys left out: not in the row, not being pushed, nobody by them, not moved for a while, not
        /// at somebody's house, and not holding anyone's shopping. me: one of the workers asking (the trolley they are
        /// going for themselves still counts; one the other is going for doesn't).</summary>
        public static List<ShopTrolley> TrolleysOut(ShopWork me = null)
        {
            var floor = ShopFloor.Current;
            var list = new List<ShopTrolley>();
            if (floor == null) return list;
            bool look = Time.time > _stillAt;
            if (look) _stillAt = Time.time + 1f;
            var people = Npc.Customers();
            foreach (var t in ShopTrolley.All)
            {
                if (t == null || !t.gameObject.activeInHierarchy || t == ShopTrolley.Mine) continue;
                var at = t.transform.position;
                if (!_still.TryGetValue(t, out var s) || (s.at - at).sqrMagnitude > 0.01f) { _still[t] = (at, Time.time); continue; }
                if (Time.time - s.since < 20f / Npc.Hurry) continue;
                if (floor.ByTrolleys(at)) continue;      // (left by a row of them: it goes back by itself)
                if (Flat(at - floor.door) > 45f || Npc.InSomeonesHouse(at)) continue;
                if (people.Any(c => c.at.HasValue && Flat(c.at.Value - at) < 2.5f)) continue;
                if (ShopWork.Riding(t)) continue;
                bool Theirs(ShopWork w) => w != null && (w._trolley == t || (w != me && w._goingFor == t));
                bool taken = false;
                foreach (var n in Npc.All) if (n != null && n.StoreStaff && Theirs(n.Work)) { taken = true; break; }
                if (taken) continue;
                list.Add(t);
            }
            if (look) foreach (var gone in _still.Keys.Where(k => k == null).ToList()) _still.Remove(gone);
            return list;
        }

        /// <summary>Is someone's shopping in it (bags, food)?</summary>
        public static bool Riding(ShopTrolley t)
        {
            var spot = t.BagSpot;
            foreach (var p in Placed.All.Values)
                if (p != null && p.catalogueId != "sm_trolley" && p.gameObject.activeInHierarchy && Flat(p.transform.position - spot) < 0.45f && Mathf.Abs(p.transform.position.y - spot.y) < 0.6f) return true;
            return false;
        }

        static float OwnYaw(ShopTrolley t)
        {
            foreach (var x in t.GetComponentsInChildren<Transform>(true))
                if (x.name.EndsWith("__at_front")) { var l = t.transform.InverseTransformPoint(x.position); l.y = 0; if (l.sqrMagnitude > 1e-6f) return Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg; }
            return 0f;
        }

        bool Fetch(ShopFloor floor)
        {
            var t = _goingFor ?? TrolleysOut(this).OrderBy(x => Flat(x.transform.position - _me.HandPos)).FirstOrDefault();
            if (t == null) return false;
            _idleFrom = -1f;
            _wasOut = true;
            Release();
            float own = OwnYaw(t);
            var front = Quaternion.Euler(0, t.transform.eulerAngles.y + own, 0) * Vector3.forward;
            var handle = t.transform.position - front * 1.0f;
            if (_goingFor != t || !There(handle))
            {
                _goingFor = t;
                Doing = "fetching a cart left out";
                if (!Go(handle, t.transform.position, false, "a cart left out")) { _goingFor = null; _until = After(20f); }
                return true;
            }
            // hold of it: back to the bay, the trolley in front
            _goingFor = null;
            _trolley = t; _trolleyYaw = own;
            var across = Vector3.Cross(Vector3.up, floor.inward).normalized;
            var to = floor.trolleyBay - floor.inward * 1.6f;
            Doing = "pushing a cart back to the bay";
            Debug.Log($"[Shop] {_me.HandName} is pushing a cart back from {Flat(t.transform.position - floor.trolleyBay):0} m away");
            if (!_me.HandGo(to, to + floor.inward * 2f + across * 0.01f, false, "the cart bay")) { Shop.TrolleyBack(t.GetComponent<Placed>()?.key); _trolley = null; Fetched++; }
            _went = to;
            return true;
        }

        // ------------------------------------------------------------------ the stock room, and a look round

        void Stockroom(ShopFloor floor)
        {
            _idleFrom = -1f;
            Release();
            var spot = StockSpot(floor, UnityEngine.Random.Range(-1.8f, 1.8f));
            bool inThere = Vector3.Dot(_me.HandPos - floor.door, floor.inward) > Supermarket.Sales + 0.3f;
            if (!inThere) { Doing = "going to the stock room"; Go(spot, spot + floor.inward, false, "the stock room"); return; }
            Doing = "unpacking deliveries in the stock room";
            // (from one roll cage to another now and then)
            if (UnityEngine.Random.value < 0.4f) Go(spot, spot + floor.inward, false, "the stock room");
            _until = After(UnityEngine.Random.Range(20f, 40f));
        }

        void Potter(ShopFloor floor)
        {
            var goods = floor.All.Where(g => !g.gone).ToList();
            if (goods.Count == 0) return;
            var g = goods[UnityEngine.Random.Range(0, goods.Count)];
            Doing = "straightening the shelves";
            Go(g.stand, g.transform.position, false, "the shelves");
            _until = After(UnityEngine.Random.Range(30f, 70f));
        }
    }
}
