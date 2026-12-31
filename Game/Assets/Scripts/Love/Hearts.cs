using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using UnityEngine;

namespace Together.Love
{
    /// <summary>
    /// Who is close to whom, who is engaged and who is married. The host's game keeps the book (by name, like the
    /// bank) and tells each player how things stand for them. Closeness between two grows by being together: time
    /// near each other, talking, a hug given back, a gift of money; each has its most for a day (a day is an hour by
    /// the clock, as the sky has it). Anybody may ask anybody, face to face: a player answers for themselves; a
    /// companion or one of the street's people is only asked once the two are close, and then it is their own mind
    /// that says yes or no. Yes makes two people engaged; the ceremony (Wedding.cs) makes them married; either may
    /// end it. One at a time.
    /// </summary>
    public static class Hearts
    {
        /// <summary>How close two must be before a companion or one of the street's people can be asked at all.</summary>
        public const float CloseEnough = 60f;
        public const float Near = 5f, AskReach = 4.5f, AskFor = 120f, Earshot = 9f;
        // the most a day adds, by what it came from; and what a minute side by side is worth
        const float DayTime = 8f, DayTalk = 6f, DayHug = 4f, DayGift = 6f, PerMinute = 1f / 3f;
        const string Envelope = "hearts";

        [Serializable] public class Pair { public string a = "", b = ""; public float close; public string day = ""; public float time, talk, hug, gift; public string first = ""; }
        [Serializable] public class Plan { public bool set; public string place = ""; public float x, y, z; public long at; public string officiant = ""; public List<string> guests = new List<string>(); [JsonIgnore] public Vector3 Spot => new Vector3(x, y, z); }
        [Serializable] public class Couple
        {
            public string a = "", b = "", state = "engaged", since = "", asked = "";
            /// <summary>Each one's own switch: money and home are shared only when both have said so.</summary>
            public bool moneyA, moneyB, homeA, homeB;
            /// <summary>What each is to the other, in their own word (wife, husband, spouse).</summary>
            public string callA = "spouse", callB = "spouse";
            /// <summary>Where one of the street's people lived before they moved in (to go back to).</summary>
            public string homeWas = "";
            /// <summary>Their wedding socks (Socks.cs): the pattern, and each one's own color. Each WEARS the other's
            /// color, with their own in the cuff, heel, toe and pattern (her answer of 2026-12-24).</summary>
            public string sock = "", sockA = "", sockB = "";
            /// <summary>How each wears theirs with pants: "" tucked into the sock, "over" the pant legs hang over it.</summary>
            public string legsA = "", legsB = "";
            /// <summary>During the wedding: this one's second sock has been put on them (by the other, kneeling). Married, both have the pair anyway.</summary>
            public bool secondA, secondB;
            [JsonIgnore] public string ColorA => SockLook.Tidy(sockA) ?? SockLook.Default(a);
            [JsonIgnore] public string ColorB => SockLook.Tidy(sockB) ?? SockLook.DefaultBeside(b, ColorA);
            public Plan wedding = new Plan();
            public bool Has(string n) => Same(a, n) || Same(b, n);
            public string Other(string n) => Same(a, n) ? b : a;
            [JsonIgnore] public bool Married => state == "married";
            [JsonIgnore] public bool Money => Married && moneyA && moneyB;
            [JsonIgnore] public bool Home => Married && homeA && homeB;
            /// <summary>What this one is to the other.</summary>
            public string Call(string n) => Same(a, n) ? callA : callB;
        }
        [Serializable] public class Past { public string a = "", b = "", from = "", to = "", how = ""; }
        /// <summary>The color somebody chose for the sock they give (kept whether or not they are engaged: they ask with it).</summary>
        [Serializable] public class Tint { public string name = "", color = ""; }
        [Serializable] class Saved { public List<Pair> pairs = new List<Pair>(); public List<Couple> couples = new List<Couple>(); public List<Past> past = new List<Past>(); public List<Tint> tints = new List<Tint>(); }
        public class Known { public string name; public float close; public string kind; public bool here; }

        /// <summary>A test run: nothing of hers is read or written.</summary>
        public static readonly bool Testing = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-autotest") >= 0;
        /// <summary>Tests: no most-for-a-day.</summary>
        public static bool TestQuick;

        /// <summary>Goes up whenever who is engaged or married to whom may have changed (name labels look at it).</summary>
        public static int Stamp { get; private set; }
        static Hearts() { Changed += () => Stamp++; }

        static Saved _book;
        static string FilePath => Path.Combine(Application.persistentDataPath, "hearts.json");
        static Saved Book
        {
            get
            {
                if (_book != null) return _book;
                _book = new Saved();
                try { if (HouseLayout.SaveEnabled && !Testing && File.Exists(FilePath)) _book = JsonUtility.FromJson<Saved>(File.ReadAllText(FilePath)) ?? new Saved(); }
                catch (Exception e) { Debug.LogWarning("[Hearts] couldn't read the book: " + e.Message); }
                foreach (var c in _book.couples) c.secondA = c.secondB = false;      // (no wedding is going on in a game that has just started)
                return _book;
            }
        }
        static bool _unsaved; static float _saveAt;
        internal static void Save(bool now = true)
        {
            if (!now) { _unsaved = true; return; }
            _unsaved = false;
            if (!HouseLayout.SaveEnabled || Testing) return;
            using var savingHere = Hitches.Took("saving", "the hearts"); try { File.WriteAllText(FilePath, JsonUtility.ToJson(Book, true)); }
            catch (Exception e) { Debug.LogWarning("[Hearts] couldn't save the book: " + e.Message); }
        }
        /// <summary>For tests: an empty book.</summary>
        /// <summary>(for a test) Two are married at once, with no wedding.</summary>
        public static Couple TestMarry(string a, string b)
        {
            var c = new Couple { a = a, b = b, asked = a, since = Today };
            Book.couples.Add(c);
            SetClose(a, b, 90f);
            Marry(c);
            Share();
            return c;
        }
        /// <summary>(for a test) Nobody moves into the big house: one of the street's people keeps their own.</summary>
        public static bool TestNoBig;
        public static void TestWipe() { _book = new Saved(); _asked.Clear(); _couples = new List<Couple>(); _mine = new List<Known>(); _askedBy = null; _asks.Clear(); _myColor = null; }

        // ------------------------------------------------------------------ how things stand, in any game

        static List<Couple> _couples = new List<Couple>(); static List<Known> _mine = new List<Known>(); static string _askedBy; static float _askedUntil;
        static NetGame _net;
        public static string Me => NetGame.Instance != null ? NetGame.Instance.playerName : "Player";
        public static bool Same(string a, string b) => string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
        /// <summary>Everybody who is engaged or married.</summary>
        public static IReadOnlyList<Couple> Couples => Kitchen.Decides ? Book.couples : _couples;
        public static Couple Of(string name) => string.IsNullOrWhiteSpace(name) ? null : Couples.FirstOrDefault(c => c.Has(name));
        public static Couple Mine => Of(Me);
        /// <summary>Who this one is married to (null: nobody).</summary>
        public static string SpouseOf(string name) { var c = Of(name); return c != null && c.Married ? c.Other(name) : null; }
        /// <summary>Who has asked me and waits for my answer (null: nobody).</summary>
        public static string AskedBy
        {
            get
            {
                if (!Kitchen.Decides) return _askedBy != null && Time.time < _askedUntil ? _askedBy : null;
                return _asked.TryGetValue(Me, out var a) && Time.time - a.at < AskFor ? a.from : null;
            }
        }
        // ---- the socks' colors (in any game)
        static readonly List<(string from, string color, float until)> _asks = new List<(string, string, float)>(); static string _myColor;
        static string TintOf(string name) { if (string.IsNullOrWhiteSpace(name)) return null; var t = Book.tints.Find(x => Same(x.name, name)); return t != null ? SockLook.Tidy(t.color) : null; }
        /// <summary>Somebody's own color: the color of the sock they give, which the one they are with wears.</summary>
        public static string ColorOf(string name)
        {
            var c = Of(name);
            if (c != null) return Same(c.a, name) ? c.ColorA : c.ColorB;
            if (Kitchen.Decides) return TintOf(name) ?? SockLook.Default(name);
            if (Same(name, Me) && _myColor != null) return _myColor;
            foreach (var a in _asks) if (Same(a.from, name)) return a.color;
            return SockLook.Default(name);
        }
        static void SetColor(string name, string tidy)
        {
            var t = Book.tints.Find(x => Same(x.name, name));
            if (t == null) Book.tints.Add(new Tint { name = name.Trim(), color = tidy }); else t.color = tidy;
        }
        /// <summary>Is this one asking somebody just now? The color of the sock they hold out; null if they aren't.</summary>
        public static string AskingWith(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            if (Kitchen.Decides) { foreach (var a in _asked) if (Same(a.Value.from, name) && Time.time - a.Value.at < AskFor) return ColorOf(name); return null; }
            foreach (var a in _asks) if (Same(a.from, name) && Time.time < a.until) return a.color;
            return null;
        }

        /// <summary>The people I know, the closest first; whoever is here is in it even at nothing.</summary>
        public static List<Known> People => Kitchen.Decides ? KnownTo(Me) : _mine;
        /// <summary>(what: "asked", "refused", "engaged", "married", "off", "divorced", "wedding", "invited", "vow", "read", "card", "news", "home", "said"; who it is about; more; the words shown for it)
        /// Only what concerns me, in my own game: companions listen here.</summary>
        public static event Action<string, string, string, string> Happened;
        /// <summary>Something changed that the phone's page shows.</summary>
        public static event Action Changed;

        public static string Tier(float close) => close < 15f ? "only just acquainted" : close < 35f ? "friendly" : close < CloseEnough ? "friends" : close < 85f ? "close" : "very dear to each other";

        // ------------------------------------------------------------------ the book (the host's game)

        static string Hour => DateTime.Now.ToString("yyyy-MM-dd HH", CultureInfo.InvariantCulture);
        static string Today => DateTime.Now.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

        static Pair PairOf(string a, string b, bool make)
        {
            if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b) || Same(a, b)) return null;
            var p = Book.pairs.Find(x => (Same(x.a, a) && Same(x.b, b)) || (Same(x.a, b) && Same(x.b, a)));
            if (p == null && make) { p = new Pair { a = a.Trim(), b = b.Trim(), first = Today, close = Seed(a, b) }; Book.pairs.Add(p); }
            return p;
        }

        /// <summary>Two who have met on other days don't start from nothing: a companion or one of the street's people
        /// has kept count of the days they saw each person.</summary>
        static float Seed(string a, string b)
        {
            if (Testing) return 0f;
            try
            {
                int visits = Mathf.Max(Visits(a, b), Visits(b, a));
                return Mathf.Min(70f, visits * 4f);
            }
            catch (Exception) { return 0f; }
        }
        static int Visits(string who, string of)
        {
            string file = null; var n = Npc.Named(who);
            if (n != null) file = Path.Combine(AI.AiSpawner.Folder, (n.who.was == "shopkeeper" || n.who.was == "shopmate" ? n.who.was : "person-" + n.who.id) + "-memory.json");
            else if (IsCompanion(who)) file = Path.Combine(AI.AiSpawner.Folder, who.Trim() + "-memory.json");
            if (file == null || !File.Exists(file)) return 0;
            var people = JObject.Parse(File.ReadAllText(file))["people"] as JObject;
            if (people == null) return 0;
            foreach (var p in people) if (Same(p.Key, of)) return (int?)p.Value?["visits"] ?? 0;
            return 0;
        }

        /// <summary>How close two are, 0 to 100 (the host's game knows; a guest knows only their own).</summary>
        public static float Close(string a, string b)
        {
            if (Kitchen.Decides) return PairOf(a, b, false)?.close ?? 0f;
            string other = Same(a, Me) ? b : Same(b, Me) ? a : null;
            return other == null ? 0f : _mine.FirstOrDefault(k => Same(k.name, other))?.close ?? 0f;
        }

        /// <summary>Closer by this much, for this reason ("time", "talk", "hug", "gift"), up to the day's most.</summary>
        public static void Add(string a, string b, string kind, float amount)
        {
            if (!Kitchen.Decides || amount <= 0f) return;
            var p = PairOf(a, b, true);
            if (p == null) return;
            string hour = Hour;
            if (p.day != hour) { p.day = hour; p.time = p.talk = p.hug = p.gift = 0f; }
            float most = kind == "time" ? DayTime : kind == "talk" ? DayTalk : kind == "hug" ? DayHug : DayGift;
            float had = kind == "time" ? p.time : kind == "talk" ? p.talk : kind == "hug" ? p.hug : p.gift;
            float add = TestQuick ? amount : Mathf.Min(amount, most - had);
            if (add <= 0f || p.close >= 100f) return;
            if (kind == "time") p.time += add; else if (kind == "talk") p.talk += add; else if (kind == "hug") p.hug += add; else p.gift += add;
            int before = Mathf.FloorToInt(p.close);
            p.close = Mathf.Min(100f, p.close + add);
            Save(false);
            if (Mathf.FloorToInt(p.close) != before) { _tell = true; if (before < CloseEnough && p.close >= CloseEnough) Debug.Log($"[Hearts] {p.a} and {p.b} are close now"); }
        }
        /// <summary>For tests and for what a ceremony or a parting does to it.</summary>
        public static void SetClose(string a, string b, float close) { if (!Kitchen.Decides) return; var p = PairOf(a, b, true); if (p == null) return; p.close = Mathf.Clamp(close, 0f, 100f); Save(false); _tell = true; }

        /// <summary>(for a test with a companion started by hand: names that count as companions)</summary>
        public static readonly HashSet<string> TestCompanions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static bool IsCompanion(string n)
        {
            if (TestCompanions.Count > 0 && n != null && TestCompanions.Contains(n.Trim())) return true;
            try { if (AI.AiSpawner.Names().Any(x => Same(x, n))) return true; } catch (Exception) { }
            try { var p = Net.People.Owner(n); return p != null && p.ai; } catch (Exception) { return false; }
        }
        /// <summary>The same, in any game: a guest's game goes by what the host told it.</summary>
        public static string KindSeen(string name) => Kitchen.Decides ? Kind(name) : People.FirstOrDefault(k => Same(k.name, name))?.kind ?? Kind(name);
        /// <summary>"person" (one of the street's people), "companion" or "player".</summary>
        public static string Kind(string name) => Npc.Named(name) != null ? "person" : IsCompanion(name) ? "companion" : "player";

        struct Body { public string name, kind; public Vector3 at; }
        static readonly List<Body> _here = new List<Body>();
        static void Everybody()
        {
            _here.Clear();
            var net = NetGame.Instance; var me = Media.Radio.LocalPlayer();
            if (net == null) return;
            if (me != null) _here.Add(new Body { name = net.playerName, kind = me.aiDriven ? "companion" : "player", at = me.transform.position });
            foreach (var o in net.Others) if (o != null && !string.IsNullOrEmpty(o.playerName)) _here.Add(new Body { name = o.playerName, kind = IsCompanion(o.playerName) ? "companion" : "player", at = o.transform.position });
            foreach (var n in Npc.All) if (n != null && n.who != null && n.Present) _here.Add(new Body { name = n.Name, kind = "person", at = n.Position });
        }
        /// <summary>Where somebody is just now (the host's game), if they are anywhere.</summary>
        public static Vector3? At(string name)
        {
            var net = NetGame.Instance;
            if (net == null || string.IsNullOrWhiteSpace(name)) return null;
            if (Same(name, net.playerName)) { var me = Media.Radio.LocalPlayer(); return me != null ? me.transform.position : (Vector3?)null; }
            foreach (var o in net.Others) if (o != null && Same(o.playerName, name)) return o.transform.position;
            var n = Npc.Named(name);
            return n != null && n.Present ? n.Position : (Vector3?)null;
        }
        static string Resolve(string name)
        {
            Everybody();
            string want = (name ?? "").Trim();
            if (want.Length == 0) return null;
            foreach (var b in _here) if (Same(b.name, want)) return b.name;
            foreach (var b in _here) if (b.name.StartsWith(want, StringComparison.OrdinalIgnoreCase)) return b.name;
            return null;
        }

        static List<Known> KnownTo(string name)
        {
            var list = new List<Known>();
            if (string.IsNullOrWhiteSpace(name)) return list;
            Everybody();
            foreach (var p in Book.pairs)
            {
                if (!Same(p.a, name) && !Same(p.b, name)) continue;
                string other = Same(p.a, name) ? p.b : p.a;
                if (p.close < 0.5f && !_here.Any(b => Same(b.name, other))) continue;
                list.Add(new Known { name = other, close = p.close, kind = Kind(other), here = _here.Any(b => Same(b.name, other)) });
            }
            foreach (var b in _here) if (!Same(b.name, name) && !list.Any(k => Same(k.name, b.name))) list.Add(new Known { name = b.name, close = 0f, kind = b.kind, here = true });
            return list.OrderByDescending(k => k.close).ThenBy(k => k.name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        // ------------------------------------------------------------------ what makes two closer

        static float _tickAt, _tellAt; static bool _tell, _hooked;

        /// <summary>Called every frame by the kitchen.</summary>
        public static void Tick()
        {
            var net = NetGame.Instance;
            if (net == null) return;
            if (net != _net)
            {
                _net = net;
                net.EnvelopeReceived += Heard;
                net.PlayerJoined += (id, _) => { if (net.IsHost) TellOne(id); };
            }
            if (!_hooked)
            {
                _hooked = true;
                NetGame.Spoke += (id, text, typed) => { if (Kitchen.Decides && NetGame.Instance != null) Spoke(NetGame.Instance.NameOf(id) ?? (id == NetGame.Instance.MyId ? NetGame.Instance.playerName : null), text); };
                Wallet.Sent += (from, to) => Add(from, to, "gift", 3f);
            }
            Socks.Tick();
            WeddingLine.Tick();
            if (!Kitchen.Decides) return;
            if (Time.unscaledTime >= _tickAt)
            {
                float dt = _tickAt <= 0f ? 0f : 4f;
                _tickAt = Time.unscaledTime + 4f;
                Everybody();
                for (int i = 0; i < _here.Count; i++)
                    for (int k = i + 1; k < _here.Count; k++)
                    {
                        var a = _here[i]; var b = _here[k];
                        if (a.kind == "person" && b.kind == "person") continue;
                        if (Mathf.Abs(a.at.y - b.at.y) > 2.2f || (a.at - b.at).sqrMagnitude > Near * Near) continue;
                        Add(a.name, b.name, "time", PerMinute * dt / 60f);
                    }
            }
            Wedding.Tick();
            if (_unsaved && Time.unscaledTime >= _saveAt) { _saveAt = Time.unscaledTime + 60f; Save(); }
            if (_tell && Time.unscaledTime >= _tellAt) { _tellAt = Time.unscaledTime + 5f; Share(); }
        }

        /// <summary>Somebody said something aloud: whoever was near enough to hear it is a little closer to them
        /// (the street's people call this for their own words).</summary>
        public static void Spoke(string who, string text)
        {
            if (!Kitchen.Decides || string.IsNullOrWhiteSpace(who) || string.IsNullOrWhiteSpace(text)) return;
            Wedding.Said(who, text);
            Everybody();
            int me = _here.FindIndex(b => Same(b.name, who));
            if (me < 0) return;
            foreach (var b in _here)
            {
                if (Same(b.name, who) || (b.kind == "person" && _here[me].kind == "person")) continue;
                if (Mathf.Abs(b.at.y - _here[me].at.y) > 2.2f || (b.at - _here[me].at).sqrMagnitude > Earshot * Earshot) continue;
                Add(who, b.name, "talk", 0.4f);
            }
        }
        /// <summary>Two have their arms round each other (the second pair closing).</summary>
        public static void Hugged(string a, string b) => Add(a, b, "hug", 2f);
        /// <summary>One cooked for the other, and it was eaten.</summary>
        public static void Fed(string cook, string eater) => Add(cook, eater, "gift", 3f);

        // ------------------------------------------------------------------ asking and answering (the host's game)

        static readonly Dictionary<string, (string from, float at)> _asked = new Dictionary<string, (string, float)>(StringComparer.OrdinalIgnoreCase);

        /// <summary>One asks another to marry them. What the one who asked is told.</summary>
        public static string Ask(string from, string to, string color = null)
        {
            if (!Kitchen.Decides) return "Only the host's game keeps this.";
            if (SockLook.Tidy(color) != null && Of(from) == null) SetColor(from, SockLook.Tidy(color));
            string who = Resolve(to);
            if (who == null) return $"{(string.IsNullOrWhiteSpace(to) ? "They aren't" : to.Trim() + " isn't")} here.";
            if (Same(from, who)) return "You can't marry yourself.";
            var mine = Of(from);
            if (mine != null) return Same(mine.Other(from), who) ? $"You and {who} are {(mine.Married ? "married" : "engaged")} already." : $"You are {(mine.Married ? "married" : "engaged")} to {mine.Other(from)}. One at a time.";
            var theirs = Of(who);
            if (theirs != null) return $"{who} is {(theirs.Married ? "married" : "engaged")} to {theirs.Other(who)}.";
            // (they had asked me, and I ask them: that is my yes)
            if (_asked.TryGetValue(from, out var back) && Same(back.from, who) && Time.time - back.at < AskFor) return Answer(from, true, "", color);
            string kind = Kind(who); float close = Close(from, who);
            if (kind != "player" && close < CloseEnough && !Same(Kind(from), "person"))
                return $"It is too soon to ask {who}: you two are {Tier(close)} ({close:0}%). Spend time together, talk, share a hug or a meal; ask once you are close ({CloseEnough:0}%).";
            Vector3? A = At(from), B = At(who);
            if (A == null || B == null || Vector3.Distance(A.Value, B.Value) > AskReach) return $"Go up to {who} first: this is asked face to face.";
            _asked[who] = (from, Time.time);
            Debug.Log($"[Hearts] {from} asks {who} to marry them ({kind}, {close:0}% close)");
            Tell(from, "kneel", who, "", null);
            if (kind == "person") Npc.Named(who)?.Proposed(from);
            else Tell(who, "asked", from, "", $"{from} is down on one knee, holding out a {SockLook.Word(ColorOf(from))} sock: asking you to marry them.");
            _tell = true; _tellAt = 0f;
            return $"You asked {who} to marry you, one {SockLook.Word(ColorOf(from))} sock held out. It is up to them now.";
        }

        /// <summary>The one who was asked answers. What they are told.</summary>
        public static string Answer(string me, bool yes, string words, string color = null)
        {
            if (!Kitchen.Decides) return "Only the host's game keeps this.";
            if (!_asked.TryGetValue(me, out var ask) || Time.time - ask.at > AskFor) return "Nobody is waiting for your answer.";
            _asked.Remove(me);
            string from = ask.from; words = (words ?? "").Trim();
            _tell = true; _tellAt = 0f;
            if (Of(me) != null || Of(from) != null) return "It is too late for that.";
            if (!yes)
            {
                Debug.Log($"[Hearts] {me} says no to {from}{(words.Length > 0 ? ": " + words : "")}");
                Tell(from, "refused", me, words, $"{me} said no{(words.Length > 0 ? ": \"" + words + "\"" : ".")}");
                return $"You said no to {from}.";
            }
            // the socks: each gives the other one of their own color, and wears the one they were given
            if (SockLook.Tidy(color) != null) SetColor(me, SockLook.Tidy(color));
            string mine = TintOf(from) ?? SockLook.Default(from);
            var c = new Couple { a = from, b = me, asked = from, since = Today, sock = SockLook.First, sockA = mine, sockB = TintOf(me) ?? SockLook.DefaultBeside(me, mine) };
            Book.couples.Add(c);
            Add(from, me, "gift", 5f);
            Save();
            Debug.Log($"[Hearts] {from} and {me} are engaged");
            // (who sets the wedding: a player from their phone; with no player in it, it sets itself)
            string Plans(string n) { string o = c.Other(n); return Kind(n) == "player" ? "Plan the wedding in Hearts on your phone." : Kind(o) == "player" ? $"{o} sets the place and the time of the wedding." : "The wedding is being set for you both: you will be told where and when."; }
            Tell(from, "engaged", me, words, $"{me} said yes{(words.Length > 0 ? ": \"" + words + "\"" : "!")} You two are engaged: {me} wears your {SockLook.Word(c.ColorA)} sock, and you wear {me}'s {SockLook.Word(c.ColorB)} one. {Plans(from)}");
            Tell(me, "engaged", from, "", null);
            TellOthers(c, "engaged", $"{from} and {me} are engaged to be married.");
            Socks.Changed();
            Share();
            if (Kind(from) != "player" && Kind(me) != "player")
                try
                {
                    Everybody();
                    var guests = new JArray(_here.Where(b => !c.Has(b.name)).Select(b => b.name).Distinct().Take(24));
                    Debug.Log($"[Hearts] nobody with a phone in it: {Wedding.PlanIt(from, new JObject { ["place"] = "here", ["minutes"] = 10, ["guests"] = guests })}");
                }
                catch (Exception e) { Debug.LogWarning("[Hearts] " + e.Message); }
            return $"You said yes. You and {from} are engaged: you wear {from}'s {SockLook.Word(c.ColorA)} sock, and {from} wears your {SockLook.Word(c.ColorB)} one. {Plans(me)}";
        }

        /// <summary>Either one ends it: an engagement is called off, a marriage is ended. What they are told.</summary>
        public static string End(string me, string why)
        {
            if (!Kitchen.Decides) return "Only the host's game keeps this.";
            var c = Of(me);
            if (c == null) return "You aren't engaged or married.";
            string other = c.Other(me); bool was = c.Married; why = (why ?? "").Trim();
            if (c.Money) Wallet.Unshare(c.a, c.b);
            HomeOff(c);
            Wedding.Stop(c, null);
            Book.couples.Remove(c);
            Book.past.Add(new Past { a = c.a, b = c.b, from = c.since, to = Today, how = was ? "divorced" : "called off" });
            var p = PairOf(me, other, true);
            if (p != null) p.close = Mathf.Min(p.close, was ? 40f : 50f);
            Save();
            Debug.Log($"[Hearts] {me} {(was ? "has ended the marriage with" : "has called off the engagement to")} {other}{(why.Length > 0 ? ": " + why : "")}");
            Tell(other, was ? "divorced" : "off", me, why, was ? $"{me} has ended your marriage{(why.Length > 0 ? ": \"" + why + "\"" : ".")}" : $"{me} has called off the engagement{(why.Length > 0 ? ": \"" + why + "\"" : ".")}");
            Tell(me, was ? "divorced" : "off", other, "", null);
            Socks.Changed();
            Share();
            return was ? $"You and {other} are no longer married." : $"The engagement to {other} is off.";
        }

        /// <summary>The ceremony is done (Wedding.cs): the two are married.</summary>
        public static void Marry(Couple c)
        {
            if (!Kitchen.Decides || c == null || c.Married) return;
            c.state = "married"; c.since = Today; c.wedding = new Plan(); c.secondA = c.secondB = false;
            // (a companion or one of the street's people leaves the money and the home to the one they married)
            if (Kind(c.a) != "player") c.moneyA = c.homeA = true;
            if (Kind(c.b) != "player") c.moneyB = c.homeB = true;
            var p = PairOf(c.a, c.b, true);
            if (p != null) p.close = Mathf.Max(p.close, 85f);
            Save();
            Debug.Log($"[Hearts] {c.a} and {c.b} are married");
            Tell(c.a, "married", c.b, "", $"You and {c.b} are married.");
            Tell(c.b, "married", c.a, "", $"You and {c.a} are married.");
            TellOthers(c, "married", $"{c.a} and {c.b} are married.");
            Socks.Changed();
            Share();
        }

        /// <summary>The wedding: this one's second sock is put on them. (And off again, both: the wedding stopped.)</summary>
        public static void SecondOn(Couple c, string name)
        {
            if (!Kitchen.Decides || c == null || !c.Has(name)) return;
            if (Same(c.a, name)) c.secondA = true; else c.secondB = true;
            Socks.Changed(); Share();
        }
        public static void SecondsOff(Couple c)
        {
            if (!Kitchen.Decides || c == null || !(c.secondA || c.secondB)) return;
            c.secondA = c.secondB = false;
            Socks.Changed(); Share();
        }

        /// <summary>My own switch for sharing our money, or our home. Both must have theirs on.</summary>
        public static string Switch(string me, string what, bool on)
        {
            if (!Kitchen.Decides) return "Only the host's game keeps this.";
            var c = Of(me);
            if (c == null || !c.Married) return "That is for when you are married.";
            string other = c.Other(me); bool first = Same(c.a, me);
            if (what == "money")
            {
                bool was = c.Money;
                if (first) c.moneyA = on; else c.moneyB = on;
                if (c.Money && !was) { Wallet.Share(c.a, c.b); Tell(other, "said", me, "", $"You and {me} share your money now: one account between you."); }
                if (!c.Money && was) { Wallet.Unshare(c.a, c.b); Tell(other, "said", me, "", $"You and {me} keep your money apart again: it was split evenly."); }
                Save(); Share();
                return c.Money ? $"You and {other} share your money now: one account between you." : on ? $"Your switch is on. The money is shared once {other} turns theirs on too." : was ? "Your money is apart again: it was split evenly." : "Your money stays your own.";
            }
            if (what == "home")
            {
                bool was = c.Home;
                if (first) c.homeA = on; else c.homeB = on;
                if (c.Home && !was) { HomeOn(c); Tell(other, "home", me, "on", $"You and {me} live together now."); }
                if (!c.Home && was) { HomeOff(c); Tell(other, "home", me, "off", $"You and {me} live apart again."); }
                Save(); Share();
                return c.Home ? $"You and {other} live together now." : on ? $"Your switch is on. You live together once {other} turns theirs on too." : was ? $"You and {other} live apart again." : "You each keep your own home.";
            }
            return "No such switch.";
        }

        /// <summary>What I am to the one I married, in my own word.</summary>
        public static string Call(string me, string word)
        {
            if (!Kitchen.Decides) return "Only the host's game keeps this.";
            var c = Of(me);
            if (c == null) return "That is for when you are engaged or married.";
            word = (word ?? "").Trim().ToLowerInvariant();
            if (word != "wife" && word != "husband" && word != "spouse") return "Wife, husband or spouse.";
            if (Same(c.a, me)) c.callA = word; else c.callB = word;
            Save(); Share();
            return $"You are {c.Other(me)}'s {word}.";
        }

        /// <summary>Do two live together (their homes are each other's)? The host's game.</summary>
        public static bool LiveTogether(string a, string b) { var c = Of(a); return c != null && c.Home && c.Has(b); }

        static void HomeOn(Couple c)
        {
            // one of the street's people moves to where the one they married lives, if that is a house on the street
            foreach (string n in new[] { c.a, c.b })
            {
                var person = Npc.Named(n);
                if (person == null) continue;
                string place = HomePlaceOf(c.Other(n));
                if (place == null || place == person.who.home) continue;
                c.homeWas = person.who.home ?? "";
                person.MoveHome(place);
            }
        }
        static void HomeOff(Couple c)
        {
            if (c == null) return;
            foreach (string n in new[] { c.a, c.b })
            {
                var person = Npc.Named(n);
                if (person == null || c.homeWas == null) continue;
                if (c.homeWas.Length > 0 || person.who.home == HomePlaceOf(c.Other(n))) person.MoveHome(c.homeWas);
            }
            c.homeWas = "";
        }
        /// <summary>For the rooms and houses people own (Build.Property): the computer whose places are this computer's
        /// too, because the two are married and live together. host: that one is the host, who has everything nobody
        /// else was given. Null: nobody.</summary>
        public static string HomePartner(string print, out bool host)
        {
            host = false;
            var net = NetGame.Instance;
            if (print == null || net == null) return null;
            string name = print == Identity.Print ? net.playerName : null;
            if (name == null) foreach (var p in net.Players) if (net.PrintOfPlayer(p.Key) == print) { name = p.Value; break; }
            if (name == null) name = Property.Of(print)?.name;
            if (name == null && Kitchen.Decides) try { name = Net.People.ByPrint(print)?.name; } catch (Exception) { }
            var c = Of(name);
            if (c == null || !c.Home) return null;
            string other = c.Other(name), theirs = null;
            if (Same(other, net.playerName)) theirs = Identity.Print;
            else foreach (var p in net.Players) if (Same(p.Value, other)) { theirs = net.PrintOfPlayer(p.Key); if (p.Key == RelayProtocol.HostId) host = true; break; }
            if (theirs == null && Kitchen.Decides) try { theirs = Net.People.Owner(other)?.print; } catch (Exception) { }
            if (Same(other, net.playerName) && (!net.InRoom || net.IsHost)) host = true;
            return theirs;
        }

        /// <summary>Where a player lives, as the street's people have it ("plot:…"): the first plot that is theirs. Null: the big house, or nowhere of their own.</summary>
        static string HomePlaceOf(string name)
        {
            try
            {
                var net = NetGame.Instance; if (net == null) return null;
                byte id = Same(name, net.playerName) ? (byte)net.MyId : net.IdOf(name);
                string print = Same(name, net.playerName) ? Identity.Print : id != 0xFE ? net.PrintOfPlayer(id) : Net.People.Owner(name)?.print;
                var o = print != null ? Property.Of(print) : null;
                if (o != null && o.plots != null && o.plots.Count > 0) return "plot:" + o.plots[0];
                // (no house on the street: the big house itself, for the host and for anyone given a room of it)
                if (TestNoBig) return null;
                if (Same(name, net.playerName)) return NpcDoc.Big;      // (this is the game that keeps the book: the host's, or mine alone)
                return o != null && o.rooms != null && o.rooms.Count > 0 ? NpcDoc.Big : null;
            }
            catch (Exception) { return null; }
        }

        /// <summary>Somebody is known by a new name (the host's book of who is who): what they had follows them.</summary>
        public static void Rename(string from, string to)
        {
            if (!Kitchen.Decides || string.IsNullOrWhiteSpace(from) || string.IsNullOrWhiteSpace(to) || Same(from, to)) return;
            foreach (var p in Book.pairs) { if (Same(p.a, from)) p.a = to; if (Same(p.b, from)) p.b = to; }
            foreach (var t in Book.tints) if (Same(t.name, from)) t.name = to;
            foreach (var c in Book.couples)
            {
                if (Same(c.a, from)) c.a = to; if (Same(c.b, from)) c.b = to; if (Same(c.asked, from)) c.asked = to;
                if (Same(c.wedding.officiant, from)) c.wedding.officiant = to;
                for (int i = 0; i < c.wedding.guests.Count; i++) if (Same(c.wedding.guests[i], from)) c.wedding.guests[i] = to;
            }
            Save(); _tell = true;
        }

        // ------------------------------------------------------------------ one door for the phone, the minds and the guests

        /// <summary>The host's game does what somebody asked. What they are told.</summary>
        public static string Do(string me, JObject r)
        {
            string a = (string)r["a"] ?? "";
            switch (a)
            {
                case "ask": return Ask(me, (string)r["to"], (string)r["color"]);
                case "yes": return Answer(me, true, (string)r["words"], (string)r["color"]);
                case "sock": return Sock(me, r);
                case "no": return Answer(me, false, (string)r["words"]);
                case "end": return End(me, (string)r["why"]);
                case "money": return Switch(me, "money", (bool?)r["on"] ?? false);
                case "home": return Switch(me, "home", (bool?)r["on"] ?? false);
                case "call": return Call(me, (string)r["word"]);
                case "plan": return Wedding.PlanIt(me, r);
                case "unplan": return Wedding.Unplan(me);
                case "ido": return Wedding.Vow(me, (bool?)r["yes"] ?? true);
            }
            return "No such thing to ask.";
        }

        /// <summary>The socks: either of the two picks the pattern; each picks their own color, which is the one the other
        /// wears. (Somebody not engaged picks the color of the sock they will ask with.) What they are told.</summary>
        public static string Sock(string me, JObject r)
        {
            if (!Kitchen.Decides) return "Only the host's game keeps this.";
            string color = (string)r["color"], pattern = ((string)r["pattern"] ?? "").Trim().ToLowerInvariant(), legs = ((string)r["legs"] ?? "").Trim().ToLowerInvariant(), said = null;
            var c = Of(me);
            if (!string.IsNullOrWhiteSpace(color))
            {
                string tidy = SockLook.Tidy(color);
                if (tidy == null) return "That isn't a color.";
                SetColor(me, tidy);
                if (c == null) said = $"The sock you ask with is {SockLook.Word(tidy)}.";
                else
                {
                    if (Same(c.a, me)) c.sockA = tidy; else c.sockB = tidy;
                    said = $"Your color is {SockLook.Word(tidy)}: {c.Other(me)} wears it.";
                    Tell(c.Other(me), "said", me, "", $"{me} changed their color: your wedding sock{(c.Married ? "s are" : " is")} {SockLook.Word(tidy)} now.");
                }
            }
            if (pattern.Length > 0)
            {
                if (c == null) return said ?? "The pattern is chosen once you are engaged.";
                if (!SockLook.Known(pattern)) return "There is no such pattern.";
                if (c.sock != pattern)
                {
                    c.sock = pattern;
                    Tell(c.Other(me), "said", me, "", $"{me} chose the pattern of your wedding socks: {SockLook.NameOf(pattern)}.");
                }
                said = (said != null ? said + " " : "") + $"Your wedding socks: {SockLook.NameOf(pattern)}.";
            }
            if (legs.Length > 0)
            {
                // (how I wear mine is my own: nobody else is told)
                if (c == null) return said ?? "That is for when you wear one.";
                if (legs != "in" && legs != "over") return "Tucked in, or over the socks.";
                if (Same(c.a, me)) c.legsA = legs == "over" ? "over" : ""; else c.legsB = legs == "over" ? "over" : "";
                string mySocks = c.Married ? "wedding socks" : "wedding sock";
                said = (said != null ? said + " " : "") + (legs == "over" ? $"Your pant legs hang over your {mySocks}." : $"Your pant legs are tucked into your {mySocks}.");
            }
            if (said == null) return "A pattern or a color.";
            Save(); Socks.Changed(); Share();
            return said;
        }

        static readonly Dictionary<string, TaskCompletionSource<string>> _waiting = new Dictionary<string, TaskCompletionSource<string>>();

        /// <summary>I ask for something: at once in the game that keeps the book, from a guest's game by asking the host.</summary>
        public static Task<string> Request(JObject r)
        {
            if (Kitchen.Decides) return Task.FromResult(Do(Me, r));
            var net = NetGame.Instance;
            if (net == null || !net.InRoom) return Task.FromResult("The host's game isn't answering.");
            string rid = Guid.NewGuid().ToString("N").Substring(0, 12);
            var wait = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            _waiting[rid] = wait;
            r["rid"] = rid; r["k"] = "do";
            net.SendEnvelope(RelayProtocol.HostId, Envelope, r.ToString(Formatting.None));
            Task.Delay(8000).ContinueWith(_ => { if (wait.TrySetResult("The host's game didn't answer.")) Together.Phone.MainThread.Run(() => _waiting.Remove(rid)); });
            return wait.Task;
        }
        public static Task<string> Request(string a, string key = null, JToken value = null) { var r = new JObject { ["a"] = a }; if (key != null) r[key] = value; return Request(r); }

        // ------------------------------------------------------------------ between the games

        /// <summary>Tells one person something that happened (their own game shows it; a companion's mind hears it).</summary>
        public static void Tell(string name, string what, string who, string more, string said)
        {
            var net = NetGame.Instance;
            if (net == null || string.IsNullOrWhiteSpace(name)) return;
            if (Same(name, net.playerName)) { Local(what, who, more, said); return; }
            var person = Npc.Named(name);
            if (person != null) { person.HeartNews(what, who, more, said); return; }
            if (!net.InRoom || !net.IsHost) return;
            byte id = net.IdOf(name);
            if (id == 0xFE || id == net.MyId) return;
            net.SendEnvelope(id, Envelope, new JObject { ["k"] = "event", ["what"] = what, ["who"] = who ?? "", ["more"] = more ?? "", ["said"] = said }.ToString(Formatting.None));
        }
        /// <summary>Everybody else who is here hears of it.</summary>
        static void TellOthers(Couple c, string what, string said)
        {
            Everybody();
            foreach (var b in _here.ToList()) if (!c.Has(b.name)) Tell(b.name, "news", c.a, c.b + "|" + what, said);
        }

        /// <summary>How often I was told to kneel and to get up in a wedding (tests read these).</summary>
        public static int RiteKneels, RiteRises, RiteTurns;
        static void Local(string what, string who, string more, string said)
        {
            var me = Media.Radio.LocalPlayer(); var net = NetGame.Instance;
            if (what == "kneel") { if (net != null && me != null && !me.aiDriven) try { net.Emote("kneel"); } catch (Exception) { } return; }
            // (in the wedding everybody kneels and gets up when it is their turn, whoever moves them)
            if (what == "ritekneel" || what == "riterise")
            {
                if (what == "ritekneel") RiteKneels++; else RiteRises++;
                // (kneeling to the one whose sock it is: my body turns to them, my view stays mine; a companion looks down at their foot, and up at them when it is on)
                var them = At(who);
                if (me != null && them != null) try
                {
                    if (me.aiDriven) AI.AiAgent.Instance?.RiteLook(them.Value + Vector3.up * (what == "ritekneel" ? 0.1f : 1.4f));
                    else if (what == "ritekneel" && me.TurnBodyTo(them.Value)) RiteTurns++;
                } catch (Exception) { }
                if (net != null && me != null) try { net.Emote(what == "ritekneel" ? "kneel" : "stand"); } catch (Exception) { }
                return;
            }
            if (said != null) Debug.Log($"[Hearts] to me ({what}): {said}");
            Wedding.Event(what, who, more);
            Happened?.Invoke(what, who, more, said);
            Changed?.Invoke();
            if (said == null || (me != null && me.aiDriven)) return;
            bool waits = what == "asked" || what == "vow";
            UI.Toasts.Show(new UI.Toasts.Toast
            {
                icon = "heart", title = what == "asked" ? "A proposal" : what == "vow" || what == "card" ? "The wedding" : what == "read" ? "Say the words" : what == "invited" ? "A wedding" : "Hearts", body = said, group = what == "card" || what == "read" ? null : "hearts:" + what, seconds = waits ? 20f : 9f,
                phone = what != "news" && what != "card" && what != "read", phoneAt = new JObject { ["screen"] = "hearts" },
                stay = what == "asked" ? (Func<bool>)(() => AskedBy != null) : what == "vow" ? (Func<bool>)(() => Wedding.AskedOfMe) : null,
            });
        }

        static JObject About(string name)
        {
            _asked.TryGetValue(name, out var ask);
            bool asked = ask.from != null && Time.time - ask.at < AskFor;
            return new JObject
            {
                ["k"] = "state",
                ["couples"] = JArray.Parse(JsonConvert.SerializeObject(Book.couples)),
                ["mine"] = new JArray(KnownTo(name).Select(k => new JObject { ["name"] = k.name, ["close"] = Mathf.Round(k.close * 10f) / 10f, ["kind"] = k.kind, ["here"] = k.here })),
                ["asked"] = asked ? ask.from : null, ["left"] = asked ? AskFor - (Time.time - ask.at) : 0f,
                ["asks"] = new JArray(_asked.Where(a => Time.time - a.Value.at < AskFor).Select(a => new JObject { ["from"] = a.Value.from, ["color"] = ColorOf(a.Value.from), ["left"] = AskFor - (Time.time - a.Value.at) })),
                ["color"] = ColorOf(name),
                ["rite"] = Wedding.ToJson(),
            };
        }
        static void TellOne(byte id)
        {
            var net = NetGame.Instance;
            if (net == null || !net.InRoom || !net.IsHost || id == net.MyId) return;
            string name = net.NameOf(id);
            if (name != null) net.SendEnvelope(id, Envelope, About(name).ToString(Formatting.None));
        }
        /// <summary>The host tells everybody how things stand (each their own).</summary>
        public static void Share()
        {
            _tell = false;
            Changed?.Invoke();
            var hub = Together.Phone.PhoneHub.Instance; if (hub != null) hub.Changed();
            var net = NetGame.Instance;
            if (net == null || !net.InRoom || !net.IsHost) return;
            foreach (var p in net.Players.ToList()) if (p.Key != net.MyId && !NpcDoc.IsPerson(p.Key)) TellOne(p.Key);
        }

        static void Heard(byte from, string kind, string text, byte[] _)
        {
            if (kind != Envelope) return;
            JObject j; try { j = JObject.Parse(text); } catch (Exception) { return; }
            var net = NetGame.Instance; if (net == null) return;
            switch ((string)j["k"])
            {
                case "do":
                {
                    if (!net.IsHost) return;
                    string name = net.NameOf(from); if (name == null) return;
                    string said; try { said = Do(name, j); } catch (Exception e) { said = "That didn't work."; Debug.LogWarning("[Hearts] " + e); }
                    net.SendEnvelope(from, Envelope, new JObject { ["k"] = "said", ["rid"] = (string)j["rid"], ["said"] = said }.ToString(Formatting.None));
                    return;
                }
                case "said": { string rid = (string)j["rid"] ?? ""; if (_waiting.TryGetValue(rid, out var w)) { _waiting.Remove(rid); w.TrySetResult((string)j["said"]); } return; }
                case "event": if (from == RelayProtocol.HostId) Local((string)j["what"], (string)j["who"], (string)j["more"], (string)j["said"]); return;
                case "state":
                {
                    if (from != RelayProtocol.HostId || net.IsHost) return;
                    try { _couples = JsonConvert.DeserializeObject<List<Couple>>(j["couples"].ToString()) ?? new List<Couple>(); } catch (Exception) { }
                    _mine = (j["mine"] as JArray ?? new JArray()).Select(k => new Known { name = (string)k["name"], close = (float?)k["close"] ?? 0f, kind = (string)k["kind"], here = (bool?)k["here"] ?? false }).ToList();
                    _askedBy = (string)j["asked"]; _askedUntil = Time.time + ((float?)j["left"] ?? 0f);
                    _asks.Clear();
                    foreach (var a in j["asks"] as JArray ?? new JArray()) _asks.Add(((string)a["from"], SockLook.Tidy((string)a["color"]) ?? SockLook.Default((string)a["from"]), Time.time + ((float?)a["left"] ?? 0f)));
                    _myColor = SockLook.Tidy((string)j["color"]);
                    Wedding.FromJson(j["rite"] as JObject);
                    Socks.Changed();
                    Changed?.Invoke();
                    var hub = Together.Phone.PhoneHub.Instance; if (hub != null) hub.Changed();
                    return;
                }
            }
        }
    }
}
