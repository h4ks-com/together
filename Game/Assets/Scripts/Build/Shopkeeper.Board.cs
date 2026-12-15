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
        void HandLook(Vector3 at);
    }

    /// <summary>The jobs in the shop that two people share out.</summary>
    public static class ShopJobs
    {
        public const string Till1 = "till1", Till2 = "till2", Deli = "deli", Restock = "restock", Trolleys = "trolleys", Stockroom = "stockroom";
        public static readonly string[] All = { Till1, Till2, Deli, Restock, Trolleys, Stockroom };

        public static string Said(string job) => job switch
        {
            Till1 => "till 1", Till2 => "till 2", Deli => "the deli counter", Restock => "restocking the shelves",
            Trolleys => "fetching trolleys", Stockroom => "the stock room", _ => job,
        };

        public static string Short(string job) => job switch { Till1 => "till 1", Till2 => "till 2", Stockroom => "stock room", _ => job };

        /// <summary>A job as a mind might write it ("Till 1", "till_2", "the deli", "restocking"), or null.</summary>
        public static string Parse(string s)
        {
            s = new string((s ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
            if (s.Length == 0) return null;
            if (s.Contains("till1") || s == "till" || s == "1") return Till1;
            if (s.Contains("till2") || s == "2") return Till2;
            if (s.Contains("deli") || s.Contains("counter")) return Deli;
            if (s.Contains("restock") || s.Contains("shel") || s.Contains("gap")) return Restock;
            if (s.Contains("trolley")) return Trolleys;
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
    /// Who does what in the shop. The shopkeeper and the co-worker work it out between them, in a word or two (the
    /// shopkeeper proposes, the co-worker agrees or says otherwise: two short calls to the mind, with little more in
    /// them than the board and the choices), only when the picture changes: the start of a shift, one of them going on
    /// a break or coming back, a queue at the tills, someone wanting the deli counter, a lot of gaps on the shelves,
    /// trolleys left out. Not more often than every few minutes unless it matters. What they settle on is a plain
    /// board (till 1, till 2, the deli counter, restocking, trolleys, the stock room), and each of them then works
    /// their jobs without another thought (ShopWork). With only one of them at work, everything is theirs.
    /// </summary>
    public static class ShopBoard
    {
        static readonly Dictionary<string, string> _jobs = new Dictionary<string, string>();
        public static int Negotiations { get; private set; }
        public static string LastLine { get; private set; } = "";
        public static int LastCalls { get; private set; }
        public static bool Busy => _busy;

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
            if (Shopkeeper.Instance != null && Shopkeeper.Instance.Present) yield return Shopkeeper.Instance;
            if (ShopMate.Instance != null && ShopMate.Instance.Present) yield return ShopMate.Instance;
        }

        // ------------------------------------------------------------------ what bears on it

        static float _deliAskedAt = -999f, _watchAt, _lastAt = -999f;
        static string _deliAskedBy, _want, _onKey = "", _staffedSent;
        static bool _wantBig, _busy, _shiftTalked;
        static readonly HashSet<string> _cameIn = new HashSet<string>();
        static readonly Dictionary<string, float> _raised = new Dictionary<string, float>();
        // (when each stopped work last, and why; and the board the two of them last settled on)
        static readonly Dictionary<string, (float at, string why)> _left = new Dictionary<string, (float, string)>();
        static Dictionary<string, string> _pairJobs;
        static string _pairKey;
        static Shopkeeper.DayPart _partWas = (Shopkeeper.DayPart)(-1);
        static bool _restockedEarly;
        /// <summary>(a test can stand customers at the tills without bodies)</summary>
        public static int TestQueue = -1;

        /// <summary>A customer asked for the deli counter (or is standing at it).</summary>
        public static void DeliAsked(string by)
        {
            if (Time.time - _deliAskedAt > 20f) Debug.Log($"[Shop] {by} wants the deli counter");
            _deliAskedAt = Time.time; _deliAskedBy = by;
        }
        public static bool DeliWanted => Time.time - _deliAskedAt < 90f / Shopkeeper.Hurry;

        /// <summary>How many customers with shopping are standing by the tills.</summary>
        public static int Queue()
        {
            if (TestQueue >= 0) return TestQueue;
            var floor = ShopFloor.Current;
            if (floor == null) return 0;
            var tills = floor.tills.Where(t => t != null && !t.self).ToList();
            return Shopkeeper.Customers().Count(c => c.basket > 0 && c.at.HasValue && tills.Any(t => Flat(c.at.Value - t.customer) < 3.5f));
        }

        static float Flat(Vector3 d) { d.y = 0; return d.magnitude; }

        /// <summary>Something has changed that may want the jobs shared out again. big: it can't wait for the next
        /// quiet few minutes (it still waits its turn behind a talk already under way).</summary>
        static void Want(string key, string why, bool big)
        {
            // (the same thing raised again is left a few minutes: they have already talked it over)
            if (key != null && _raised.TryGetValue(key, out float at) && Time.time - at < 240f / Shopkeeper.Hurry) return;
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
            var part = Shopkeeper.PartNow;
            if (part != _partWas)
            {
                if (part == Shopkeeper.DayPart.BeforeOpen) _restockedEarly = false;
                if (part == Shopkeeper.DayPart.Open && _partWas == Shopkeeper.DayPart.BeforeOpen && on.Count > 0 && floor.GapCount > 0)
                {
                    int n = floor.Restock();
                    Shopkeeper.FilledAll();
                    Debug.Log($"[Shop] opening time: the last {n} gaps were filled as the doors opened");
                }
                _partWas = part;
            }
            if (part == Shopkeeper.DayPart.BeforeOpen && on.Count > 0 && floor.GapCount == 0 && !_restockedEarly) { _restockedEarly = true; Debug.Log("[Shop] before opening: every shelf is full"); }

            // who is at work has changed: someone came in, went on a break, came back, went home
            string key = string.Join("+", on.Select(h => h.HandName));
            if (part == Shopkeeper.DayPart.Off) { _cameIn.Clear(); _shiftTalked = false; _pairJobs = null; }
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
                        stepped &= !first && _left.TryGetValue(h.HandName, out var l) && (l.why == null || l.why == "is on the way in") && Time.time - l.at < 120f / Shopkeeper.Hurry;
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
                    _want = null; _wantBig = false; LastCalls = 0; LastLine = Said();
                    Debug.Log($"[Shop] roles: {LastLine} (no calls: as before; {reason})");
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
                if (Queue() >= 2 && (Who(ShopJobs.Till1) == null || Who(ShopJobs.Till2) == null)) Want("queue", "a queue is forming at the tills", true);
                if (DeliWanted && Who(ShopJobs.Deli) == null) Want("deli", (_deliAskedBy ?? "a customer") + " wants the deli counter", true);
                if (floor.GapCount >= 10 && Who(ShopJobs.Restock) == null) Want("gaps", floor.GapCount + " gaps on the shelves", false);
                if (ShopWork.TrolleysOut().Count >= 2 && Who(ShopJobs.Trolleys) == null) Want("trolleys", "trolleys left out", false);
                float wait = (_wantBig ? 20f : 240f) / Shopkeeper.Hurry;
                if (_want != null && !_busy && Time.time - _lastAt >= wait) Negotiate(on);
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
            LastCalls = 0;
            LastLine = h != null ? $"{h.HandName} everything" : "nobody at work";
            Debug.Log($"[Shop] roles: {LastLine} (no calls: {why})");
        }

        // ------------------------------------------------------------------ talking it over

        /// <summary>The shop as the two of them see it just now, in a few lines.</summary>
        static string State(string why)
        {
            var floor = ShopFloor.Current;
            var sb = new StringBuilder();
            var part = Shopkeeper.PartNow;
            sb.Append($"{Shopkeeper.Clock(Shopkeeper.NowMinute)}, the shop is {(Shopkeeper.ShopOpen ? "open" : part == Shopkeeper.DayPart.BeforeOpen ? "not open yet" : "shut")}.\n");
            var cs = Shopkeeper.Customers();
            int baskets = cs.Count(c => c.basket > 0), queue = Queue();
            sb.Append($"Customers in: {cs.Count}{(baskets > 0 ? $", {baskets} with shopping" : "")}{(queue > 0 ? $", {queue} waiting at the tills" : "")}.\n");
            if (floor != null)
            {
                var gaps = floor.Gaps().OrderByDescending(g => g.Value).ToList();
                sb.Append($"Gaps on the shelves: {floor.GapCount}{(gaps.Count > 0 ? " (" + string.Join(", ", gaps.Take(3).Select(g => g.Key + " " + g.Value)) + ")" : "")}.\n");
            }
            sb.Append($"Trolleys left out: {ShopWork.TrolleysOut().Count}.\n");
            if (DeliWanted) sb.Append($"{_deliAskedBy ?? "A customer"} wants the deli counter.\n");
            sb.Append($"Now: {Said()}.\nWhy now: {why}.");
            return sb.ToString();
        }

        static async void Negotiate(List<IShopHand> on)
        {
            _busy = true;
            string why = _want; _want = null; _wantBig = false;
            _lastAt = Time.time;
            Negotiations++;
            var keeper = on.FirstOrDefault(h => h is Shopkeeper) ?? on[0];
            var mate = on.First(h => h != keeper);
            string state = State(why);
            int calls = 0, tokens = 0; bool about = false;
            float began = Time.realtimeSinceStartup;
            List<string> keeperJobs = null, mateJobs = null;
            string how = "";
            try
            {
                var p = await ShopMind.Split(keeper.HandName, mate.HandName, state, null);
                calls++; tokens += p.tokens; about |= p.about;
                if (p.ok)
                {
                    Speak(keeper, p.say);
                    var a = await ShopMind.Split(mate.HandName, keeper.HandName, state, p);
                    calls++; tokens += a.tokens; about |= a.about;
                    if (a.ok && !a.agree) { keeperJobs = a.theirs; mateJobs = a.mine; how = $"{mate.HandName} said otherwise"; }
                    else { keeperJobs = p.mine; mateJobs = p.theirs; how = a.ok ? $"{mate.HandName} agreed" : $"{mate.HandName} didn't answer: {keeper.HandName}'s way"; }
                    if (a.ok) Speak(mate, a.say);
                }
            }
            catch (Exception e) { Debug.LogWarning("[Shop] the two of them couldn't talk the jobs over: " + e.Message); }
            if (keeperJobs == null)
            {
                Rule(keeper, mate, out keeperJobs, out mateJobs);
                how = "by rule: the mind isn't answering";
            }
            // (they may have changed while it was talked over: whoever is still at work)
            Settle(keeper, keeperJobs, mate, mateJobs);
            LastCalls = calls;
            LastLine = Said();
            _pairJobs = new Dictionary<string, string>(_jobs); _pairKey = _onKey;
            Debug.Log($"[Shop] roles: {LastLine} ({calls} call{(calls == 1 ? "" : "s")}, {(about ? "about " : "")}{tokens} tokens, {Time.realtimeSinceStartup - began:0.0} s; {how}; why: {why})");
            if (Shopkeeper.Instance != null && Shopkeeper.Instance.Present) Shopkeeper.Instance.Told($"You and {mate.HandName} have shared out the jobs: {SaidFor(keeper.HandName)}.");
            if (ShopMate.Instance != null && ShopMate.Instance.Present) ShopMate.Instance.Told($"You and {keeper.HandName} have shared out the jobs: {SaidFor(mate.HandName)}.");
            _busy = false;
        }

        /// <summary>What they say to each other as they sort it out: aloud, if anyone is near enough to hear.</summary>
        static void Speak(IShopHand who, string say)
        {
            say = (say ?? "").Trim().Trim('"');
            if (say.Length == 0) return;
            if (say.Length > 120) say = say.Substring(0, 120);
            if (who is Shopkeeper k) k.SayAside(say);
            else if (who is ShopMate m) m.SayAside(say);
        }

        /// <summary>The board from what they settled on, kept sensible: no job twice, nothing for someone who isn't at
        /// work, a till open while there are customers, the deli open when someone wants it.</summary>
        static void Settle(IShopHand a, List<string> aJobs, IShopHand b, List<string> bJobs)
        {
            _jobs.Clear();
            bool aOn = a.HandHere && a.HandWorking, bOn = b.HandHere && b.HandWorking;
            if (aOn) foreach (var j in aJobs ?? new List<string>()) if (!_jobs.ContainsKey(j)) _jobs[j] = a.HandName;
            if (bOn) foreach (var j in bJobs ?? new List<string>()) if (!_jobs.ContainsKey(j)) _jobs[j] = b.HandName;
            var both = new[] { a, b }.Where(h => h.HandHere && h.HandWorking).ToList();
            if (both.Count == 0) return;
            IShopHand Fewer() => both.OrderBy(h => JobsOf(h.HandName).Count).ThenBy(h => h is Shopkeeper ? 0 : 1).First();
            if (Shopkeeper.Customers().Count > 0 && Who(ShopJobs.Till1) == null && Who(ShopJobs.Till2) == null) _jobs[ShopJobs.Till1] = (both.FirstOrDefault(h => h is Shopkeeper) ?? both[0]).HandName;
            if (DeliWanted && Who(ShopJobs.Deli) == null) _jobs[ShopJobs.Deli] = Fewer().HandName;
            var floor = ShopFloor.Current;
            if (floor != null && floor.GapCount > 0 && Who(ShopJobs.Restock) == null) _jobs[ShopJobs.Restock] = Fewer().HandName;
        }

        /// <summary>The split when the mind can't be asked: the keeper on till 1 (and the deli), the co-worker on the
        /// shelves, the trolleys and the stock room, and on till 2 as well when there is a queue.</summary>
        public static void Rule(IShopHand keeper, IShopHand mate, out List<string> keeperJobs, out List<string> mateJobs)
        {
            keeperJobs = new List<string> { ShopJobs.Till1 };
            mateJobs = new List<string>();
            if (Queue() >= 2) mateJobs.Add(ShopJobs.Till2);
            if (DeliWanted) (mateJobs.Count == 0 ? keeperJobs : mateJobs).Add(ShopJobs.Deli);
            else keeperJobs.Add(ShopJobs.Deli);
            mateJobs.AddRange(new[] { ShopJobs.Restock, ShopJobs.Trolleys, ShopJobs.Stockroom });
        }

        /// <summary>Back to nothing (the shop was built again, or a test starts over).</summary>
        public static void Reset() { _jobs.Clear(); _onKey = ""; _want = null; _raised.Clear(); _lastAt = -999f; _cameIn.Clear(); _shiftTalked = false; _left.Clear(); _pairJobs = null; _pairKey = null; }
    }

    /// <summary>
    /// The mind, asked as briefly as can be. Through Ollama: a small request (the board and the choices), an answer held
    /// to a JSON shape and a few dozen tokens, and the tokens counted. Through Claude Code: the same few lines, the
    /// cheapest model for the jobs talk (it is a small decision), the tokens estimated from the length.
    /// </summary>
    public static class ShopMind
    {
        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(90) };
        /// <summary>A test may ask the real mind (-tg-realmind); otherwise a test answers for it.</summary>
        public static readonly bool Real = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-realmind") >= 0;
        static bool Fake => Shopkeeper.Testing && !Real;

        public class Reply { public bool ok, agree, about; public List<string> mine = new List<string>(), theirs = new List<string>(); public string say = ""; public int tokens; }

        static JObject JobsArray() => new JObject { ["type"] = "array", ["items"] = new JObject { ["type"] = "string", ["enum"] = new JArray(ShopJobs.All) } };

        /// <summary>One side of the talk over the jobs. proposal null: `me` (the keeper) proposes a split; otherwise `me`
        /// (the co-worker) answers it.</summary>
        public static async Task<Reply> Split(string me, string other, string state, Reply proposal)
        {
            bool answering = proposal != null;
            string keeper = answering ? other : me, mate = answering ? me : other;
            string jobs = "till1, till2, deli, restock, trolleys, stockroom";
            // (the answer names the jobs by person, keeper and coworker, the same way round in both calls: "mine" and
            // "theirs" got turned about by a small model answering as the co-worker)
            string fields = $"keeper ({keeper}'s jobs), coworker ({mate}'s jobs)";
            string system = !answering
                ? $"You are {me}, who keeps the shop, sharing the work with your co-worker {other}. Split these jobs between you: {jobs}. " +
                  "A till needs someone while customers have shopping; the deli while someone wants it; restock fills gaps on the shelves; trolleys brings back trolleys left out; stockroom is unpacking deliveries. Not every job needs someone. " +
                  $"Reply as JSON on one line: {fields}, say (one short line to {other}, under 15 words)."
                : $"You are {me}, who works at the shop with {other}, the shopkeeper. {other} has proposed how to split the jobs ({jobs}). Agree unless you have a good reason to change it. " +
                  $"Reply as JSON on one line: agree (true or false), {fields}, say (one short reply to {other}, under 12 words).";
            string user = state + (answering ? $"\n{other} proposes: {other} {ShopJobs.Joined(proposal.mine)}; {me} {ShopJobs.Joined(proposal.theirs)}. {other} says: \"{proposal.say}\"" : "");
            if (Fake) return TestSplit(me, other, state, proposal);

            var ai = AI.AiSpawner.Current;
            var r = new Reply();
            if (ai.mind == "claude" && AI.AiAgent.ClaudeExe() != null)
            {
                // (Claude Code: one action, its arguments the answer; the smallest model will do for this)
                var props = new List<(string, string)> { ("keeper", keeper + "'s jobs, a list"), ("coworker", mate + "'s jobs, a list"), ("say", "one short line") };
                if (answering) props.Insert(0, ("agree", "true or false"));
                var tools = new JArray { Fn("split", "Say how the jobs are split.", props.ToArray()) };
                var messages = new JArray { new JObject { ["role"] = "system", ["content"] = system }, new JObject { ["role"] = "user", ["content"] = user } };
                var msg = await AI.AiAgent.AskAs("claude", "haiku", ai.ollama, messages, tools, 0.3, "shop-jobs.txt", think: false);
                var call = (msg["tool_calls"] as JArray)?.FirstOrDefault();
                var args = call?["function"]?["arguments"] as JObject;
                if (msg["usage"] is JObject u)
                {
                    // Claude's own count: what it read (fresh and from its cache) and what it wrote
                    r.tokens = (int?)u["input_tokens"] ?? 0;
                    r.tokens += ((int?)u["cache_read_input_tokens"] ?? 0) + ((int?)u["cache_creation_input_tokens"] ?? 0) + ((int?)u["output_tokens"] ?? 0);
                }
                else
                {
                    r.about = true;
                    r.tokens = (system.Length + user.Length + 600) / 4 + (args != null ? args.ToString(Formatting.None).Length / 4 : 10);
                }
                if (args == null) return r;
                Read(r, args, answering);
                return r;
            }
            var schema = new JObject
            {
                ["type"] = "object",
                ["properties"] = new JObject { ["keeper"] = JobsArray(), ["coworker"] = JobsArray(), ["say"] = new JObject { ["type"] = "string" } },
                ["required"] = new JArray("keeper", "coworker", "say"),
            };
            if (answering) { ((JObject)schema["properties"])["agree"] = new JObject { ["type"] = "boolean" }; ((JArray)schema["required"]).Insert(0, "agree"); }
            // (a few dozen tokens: the answer is two short lists and a line; the room is for the JSON's own spacing)
            var (m, tokens) = await Ollama(new JArray { new JObject { ["role"] = "system", ["content"] = system }, new JObject { ["role"] = "user", ["content"] = user } }, null, schema, 140, 0.3);
            r.tokens = tokens;
            try { Read(r, JObject.Parse((string)m["content"] ?? "{}"), answering); }
            catch (Exception) { Debug.LogWarning("[Shop] the jobs answer wasn't JSON: " + (string)m["content"]); }
            return r;
        }

        /// <summary>The answer, as the one asked: mine and theirs (the keeper proposes, the co-worker answers).</summary>
        static void Read(Reply r, JObject j, bool answering)
        {
            r.mine = ShopJobs.List(answering ? j["coworker"] : j["keeper"]);
            r.theirs = ShopJobs.List(answering ? j["keeper"] : j["coworker"]);
            r.say = (string)j["say"] ?? "";
            var ag = j["agree"];
            r.agree = !answering || ag == null || (ag.Type == JTokenType.Boolean ? (bool)ag : !((string)ag ?? "").Trim().StartsWith("f", StringComparison.OrdinalIgnoreCase));
            r.ok = r.mine.Count + r.theirs.Count > 0 || (answering && r.agree);
        }

        static JObject Fn(string name, string what, params (string name, string what)[] args)
        {
            var props = new JObject();
            foreach (var a in args) props[a.name] = new JObject { ["type"] = "string", ["description"] = a.what };
            return new JObject
            {
                ["type"] = "function",
                ["function"] = new JObject { ["name"] = name, ["description"] = what, ["parameters"] = new JObject { ["type"] = "object", ["properties"] = props, ["required"] = new JArray(args.Select(a => a.name)) } },
            };
        }

        /// <summary>One turn of talk for the co-worker: Claude Code as the shopkeeper thinks, or Ollama held to a few
        /// sentences. Returns the answer in Ollama's shape and the tokens it took (0 when not known).</summary>
        public static async Task<(JObject msg, int tokens)> Talk(JArray messages, JArray tools, int maxTokens, string promptFile)
        {
            var ai = AI.AiSpawner.Current;
            if (ai.mind == "claude" && AI.AiAgent.ClaudeExe() != null) return (await AI.AiAgent.AskAs(ai.mind, ai.model, ai.ollama, messages, tools, 0.8, promptFile), 0);
            return await Ollama(messages, tools, null, maxTokens, 0.8);
        }

        static async Task<(JObject msg, int tokens)> Ollama(JArray messages, JArray tools, JObject format, int maxTokens, double temperature)
        {
            var ai = AI.AiSpawner.Current;
            string url = (ai.ollama ?? "").TrimEnd('/');
            var body = new JObject
            {
                ["model"] = ai.model, ["stream"] = false, ["think"] = false, ["keep_alive"] = "30m",
                ["messages"] = messages,
                // (the same context size as every other mind here: a different one would make Ollama load the model again)
                ["options"] = new JObject { ["temperature"] = temperature, ["num_ctx"] = 8192, ["num_predict"] = maxTokens },
            };
            if (tools != null) body["tools"] = tools;
            if (format != null) body["format"] = format;
            var resp = await Http.PostAsync(url + "/api/chat", new StringContent(body.ToString(Formatting.None), Encoding.UTF8, "application/json"));
            var text = await resp.Content.ReadAsStringAsync();
            if (!resp.IsSuccessStatusCode) throw new Exception($"Ollama said {(int)resp.StatusCode}: {(text.Length > 200 ? text.Substring(0, 200) : text)}");
            var j = JObject.Parse(text);
            int tokens = ((int?)j["prompt_eval_count"] ?? 0) + ((int?)j["eval_count"] ?? 0);
            return (j["message"] as JObject ?? new JObject { ["content"] = "" }, tokens);
        }

        /// <summary>A test's stand-in for both of them: the keeper keeps the till and gives the co-worker the rest at the
        /// start of a shift (and the co-worker says otherwise once, to try that path); with a queue, the co-worker takes
        /// till 2.</summary>
        static Reply TestSplit(string me, string other, string state, Reply proposal)
        {
            var r = new Reply { ok = true, tokens = 0 };
            bool queue = state.Contains("queue"), deli = state.Contains("wants the deli");
            if (proposal == null)
            {
                r.mine = new List<string> { ShopJobs.Till1 };
                if (deli || !queue) r.mine.Add(ShopJobs.Deli);
                if (!queue) r.mine.Add(ShopJobs.Trolleys);
                r.theirs = new List<string> { ShopJobs.Till2, ShopJobs.Restock };
                r.say = queue ? $"{other}, can you open till 2?" : $"{other}, take till 2 and the shelves, would you?";
                return r;
            }
            if (state.Contains("start of the shift"))
            {
                // (says otherwise: till 2 isn't wanted yet; the shelves, the trolleys and the stock room are)
                r.agree = false;
                r.mine = new List<string> { ShopJobs.Restock, ShopJobs.Trolleys, ShopJobs.Stockroom };
                r.theirs = new List<string> { ShopJobs.Till1, ShopJobs.Deli };
                r.say = "Nobody needs till 2 yet. I'll do shelves and trolleys.";
                return r;
            }
            r.agree = true; r.mine = proposal.theirs; r.theirs = proposal.mine; r.say = "On it.";
            return r;
        }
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
        float After(float seconds) => Time.time + seconds / Shopkeeper.Hurry;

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
                Debug.Log($"[Shop] {_me.HandName} put a trolley back in the row");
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
                else { var back = floor.door + floor.inward * 2f; Doing = "going back into the shop"; if (!Go(back, back + floor.inward, false, "back into the shop")) _wasOut = false; return; }
            }

            bool open = Shopkeeper.ShopOpen, before = Shopkeeper.PartNow == Shopkeeper.DayPart.BeforeOpen;
            var customers = Shopkeeper.Customers();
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
            if (Time.time - _idleFrom < 25f / Shopkeeper.Hurry) return;
            _idleFrom = -1f;
            if (home.HasValue) { if (myTills.Count > 0) AtTill(myTills[0]); else AtDeli(floor); return; }
            if (Shopkeeper.Testing) return;
            Potter(floor);
        }

        void AtTill(ShopTill t)
        {
            _idleFrom = -1f;
            if (_till != null && _till != t) Release();
            if (!There(t.cashier)) { Doing = "going to till " + t.number; Go(t.cashier, t.cashier + t.faces * 2f, true, "till " + t.number); return; }
            _me.HandLook(t.cashier + t.faces * 2f);
            if (t.staffed != _me.HandName) { t.staffed = _me.HandName; Debug.Log($"[Shop] {_me.HandName} is on till {t.number}"); }
            _till = t;
            Doing = "on till " + t.number;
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
                    gap.PutBack(); _carrying--; Filled++; Shopkeeper.FilledOne(gap);
                }
                return;
            }
            _me.HandLook(gap.transform.position);
            gap.PutBack();
            _carrying--; Filled++;
            Shopkeeper.FilledOne(gap);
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
            var people = Shopkeeper.Customers();
            foreach (var t in ShopTrolley.All)
            {
                if (t == null || !t.gameObject.activeInHierarchy || t == ShopTrolley.Mine) continue;
                var at = t.transform.position;
                if (!_still.TryGetValue(t, out var s) || (s.at - at).sqrMagnitude > 0.01f) { _still[t] = (at, Time.time); continue; }
                if (Time.time - s.since < 20f / Shopkeeper.Hurry) continue;
                if (floor.ByTrolleys(at)) continue;      // (left by a row of them: it goes back by itself)
                if (Flat(at - floor.door) > 45f || Shopkeeper.InSomeonesHouse(at)) continue;
                if (people.Any(c => c.at.HasValue && Flat(c.at.Value - at) < 2.5f)) continue;
                if (ShopWork.Riding(t)) continue;
                bool Theirs(ShopWork w) => w != null && (w._trolley == t || (w != me && w._goingFor == t));
                if (Shopkeeper.Instance != null && Theirs(Shopkeeper.Instance.Work)) continue;
                if (ShopMate.Instance != null && Theirs(ShopMate.Instance.Work)) continue;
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
                Doing = "fetching a trolley left out";
                if (!Go(handle, t.transform.position, false, "a trolley left out")) { _goingFor = null; _until = After(20f); }
                return true;
            }
            // hold of it: back to the bay, the trolley in front
            _goingFor = null;
            _trolley = t; _trolleyYaw = own;
            var across = Vector3.Cross(Vector3.up, floor.inward).normalized;
            var to = floor.trolleyBay - floor.inward * 1.6f;
            Doing = "pushing a trolley back to the bay";
            Debug.Log($"[Shop] {_me.HandName} is pushing a trolley back from {Flat(t.transform.position - floor.trolleyBay):0} m away");
            if (!_me.HandGo(to, to + floor.inward * 2f + across * 0.01f, false, "the trolley bay")) { Shop.TrolleyBack(t.GetComponent<Placed>()?.key); _trolley = null; Fetched++; }
            _went = to;
            return true;
        }

        // ------------------------------------------------------------------ the stock room, and a look round

        void Stockroom(ShopFloor floor)
        {
            _idleFrom = -1f;
            Release();
            var spot = StockSpot(floor, UnityEngine.Random.Range(-1.8f, 1.8f));
            bool inThere = Vector3.Dot(_me.HandPos - floor.door, floor.inward) > CornerShop.Sales + 0.3f;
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
