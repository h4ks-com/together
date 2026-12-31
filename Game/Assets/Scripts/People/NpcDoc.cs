using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Net;
using UnityEngine;

namespace Together.Build
{
    /// <summary>One of the host's people: who they are, what they look and sound like, where they live, what they do
    /// for work and when. Everything about them is here; the person walking about (Npc) is made from it.</summary>
    [Serializable]
    public class NpcData
    {
        /// <summary>Theirs for good ("p3"): files, memories and the street's lists know them by it.</summary>
        public string id = "";
        /// <summary>The number hands, paint and doors know them by, as players have theirs (NpcDoc.FirstNum and up).</summary>
        public int num;
        public string name = "";
        /// <summary>The .vrm file they wear (the host's own path; guests are sent the file, known by `look`).</summary>
        public string avatar = "";
        /// <summary>That file's fingerprint: how everyone's game knows which body it is.</summary>
        public string look = "";
        /// <summary>A wash of color over the whole body (six hex digits; empty: as the file is).</summary>
        public string tint = "";
        public float size = 1f;
        /// <summary>A recording of the voice to speak in (empty: the speech service's usual voice).</summary>
        public string voice = "";
        /// <summary>Who they are, in the host's words: what the mind is told when someone talks to them.</summary>
        public string about = "";
        /// <summary>What they are like, in a few words chosen in the People screen ("cheerful", "bookish").</summary>
        public List<string> traits = new List<string>();
        /// <summary>Where they live and work: a place ("plot:plot4", "town:b12", "store" for the supermarket wherever it
        /// stands; empty: nowhere).</summary>
        public string home = "", work = "";
        /// <summary>Who they were before the People screen ("shopkeeper", "shopmate"): their memories and voice keep
        /// the files they always had.</summary>
        public string was = "";
        /// <summary>What they do there (Jobs), and what they call it ("librarian").</summary>
        public string job = "", title = "";
        /// <summary>Their working day (HH:MM), a meal break in it, a short tea break, and the days they have off.</summary>
        public string start = "08:30", end = "18:00", breakFrom = "13:00", breakTo = "13:45", tea = "", dayOff = "";
        /// <summary>May the mind wake when someone talks to them? (Off: stock lines only, ever.)</summary>
        public bool talks = true;
        /// <summary>A mind of their own ("api", "claude", "ollama"; empty: they think where the first companion does), its model and,
        /// for "api", how hard they think (low, medium, high).</summary>
        public string mind = "", model = "", effort = "";
        /// <summary>What they say by themselves, with no mind running: a few short lines for each moment (NpcDoc.Moments).</summary>
        public Dictionary<string, List<string>> lines = new Dictionary<string, List<string>>();

        public NpcData Clone() => JsonConvert.DeserializeObject<NpcData>(JsonConvert.SerializeObject(this));
    }

    /// <summary>When a place of work is open (the supermarket, a restaurant): its people keep their own hours inside these.</summary>
    [Serializable]
    public class PlaceHours
    {
        public string place = "";
        public string opens = "09:00", closes = "17:30", breakFrom = "", breakTo = "", dayShut = "";
    }

    /// <summary>
    /// The host's people (npcs.json beside the house): made and changed in the People screen, sent to everyone in the
    /// room (without the host's file paths and without what only the mind needs). The supermarket's two, who used to
    /// have files of their own (ai/shopkeeper.json, ai/shopmate.json), are brought in the first time.
    /// </summary>
    public static class NpcDoc
    {
        public class Doc
        {
            /// <summary>"game": people live by the game's day (a day in each real hour, as the sun does); "real": by the
            /// computer's clock.</summary>
            public string clock = "game";
            public int next = 1;
            public List<NpcData> people = new List<NpcData>();
            public List<PlaceHours> places = new List<PlaceHours>();
        }

        /// <summary>How many there can be: each has a number of their own between the players' and the top.</summary>
        public const int Most = 48, FirstNum = 200;
        /// <summary>The supermarket, wherever on the street it stands.</summary>
        public const string Store = "store";
        /// <summary>A home not chosen yet: the free house nearest the store (how the store's two always lived).</summary>
        public const string Nearest = "nearest";
        /// <summary>A home: the big house itself, with the one they married (People/Npc.BigHome.cs).</summary>
        public const string Big = "big";

        /// <summary>A conductor's workplace: one of the railway's two trains.</summary>
        public const string TheValeyard = "train:steam", TheSwift = "train:swift";

        public static class Jobs
        {
            public const string None = "", Keeper = "shopkeeper", Clerk = "clerk", Cook = "cook", Waiter = "waiter", Indoors = "indoors", Rounds = "rounds", Outdoors = "outdoors", Conductor = "conductor";
            public static readonly string[] All = { None, Keeper, Clerk, Cook, Waiter, Indoors, Rounds, Outdoors, Conductor };
            public static bool AtStore(string job) => job == Keeper || job == Clerk;
            public static bool AtRestaurant(string job) => job == Cook || job == Waiter;
            /// <summary>Jobs at a place that keeps hours of its own (it opens and closes; its people work inside those).</summary>
            public static bool KeepsHours(string job) => AtStore(job) || AtRestaurant(job);
            /// <summary>The job as the People screen names it.</summary>
            public static string Said(string job) => job switch
            {
                Keeper => "Keeps the store", Clerk => "Works at the store", Cook => "Cooks", Waiter => "Waits tables",
                Indoors => "Works indoors there", Rounds => "Goes door to door", Outdoors => "Works outdoors there", Conductor => "Works on the trains", _ => "No job",
            };
            /// <summary>What they'd call themselves if the host gave no title.</summary>
            public static string Title(string job) => job switch
            {
                Keeper => "shopkeeper", Clerk => "store clerk", Cook => "cook", Waiter => "waiter",
                Indoors => "worker", Rounds => "mail carrier", Outdoors => "gardener", Conductor => "train conductor", _ => "",
            };
        }

        /// <summary>The moments a person speaks at by themselves, and what each is for (shown in the People screen).</summary>
        public static readonly (string key, string what)[] Moments =
        {
            ("hello", "Someone comes up to them"), ("bye", "Someone they were with goes"), ("ouch", "Slapped, painted or knocked over"),
            ("door", "Answering a knock at home"), ("next", "Calling a customer to the register"), ("sale", "After ringing up a basket"),
            ("serve", "Putting a plate down for a diner"), ("order", "Ordering at a restaurant"), ("thanks", "Paying at a restaurant"),
            ("deli", "Someone waiting at the deli counter"), ("closing", "Closing time with customers still inside"),
            ("off", "Setting off home after work"), ("later", "Ending a talk to get back to their day"),
            ("tickets", "As a conductor, coming by your seat"), ("stop", "As a conductor, before the next station"), ("board", "As a conductor, before the train leaves"),
        };

        static readonly Dictionary<string, string[]> UsualLines = new Dictionary<string, string[]>
        {
            ["hello"] = new[] { "Hello!", "Hi there.", "Oh, hello.", "Nice to see you." },
            ["bye"] = new[] { "See you!", "Take care.", "Bye now." },
            ["ouch"] = new[] { "Hey!", "Ow! What was that for?", "Oi, careful!" },
            ["door"] = new[] { "Coming!", "Just a second!", "Oh, hello. Come in." },
            ["next"] = new[] { "Next, please!", "I can take you here." },
            ["sale"] = new[] { "All paid. Thank you!", "There you go. Have a good one." },
            ["serve"] = new[] { "Here you are.", "Enjoy!" },
            ["order"] = new[] { "I'll have the {dish}, please.", "The {dish} for me." },
            ["thanks"] = new[] { "That was lovely, thank you.", "Thanks, keep the change." },
            ["deli"] = new[] { "What can I get you?", "Hello. What would you like from the counter?" },
            ["closing"] = new[] { "We're closing up now. Take your time.", "That's closing time, folks. No rush." },
            ["off"] = new[] { "Right, I'm off home.", "That's me done for today." },
            ["tickets"] = new[] { "Tickets, please. Thank you, {name}.", "Hello there. Is this seat all right for you?", "Tickets, please. Enjoy the ride.", "All in order. Sit on the ocean's side if you can, the view is better." },
            ["stop"] = new[] { "Next stop, {place}!", "We're coming in to {place}. Next stop, {place}.", "{place} next! Mind the step." },
            ["board"] = new[] { "All aboard!", "All aboard, please! Mind the doors.", "We're about to leave. All aboard!" },
            ["later"] = new[] { "Well, I'd better get on.", "Anyway, back to it. See you!", "I'm going home now. Bye!" },
        };

        /// <summary>The lines somebody starts out with (plain ones; the People screen can have the mind write a set that
        /// suits them, once, when the host asks).</summary>
        internal static string[] Usual(string moment) => UsualLines.TryGetValue(moment, out var l) ? l : new string[0];
        public static Dictionary<string, List<string>> StartingLines() => UsualLines.ToDictionary(kv => kv.Key, kv => kv.Value.ToList());

        static Doc _doc;
        public static event Action Changed;
        static string FilePath => Path.Combine(Application.persistentDataPath, "npcs.json");
        static NetGame Net => NetGame.Instance;
        /// <summary>The host's game (or a game alone) is where the people are kept and where they live their days.</summary>
        public static bool Decides { get { var n = Net; return n == null || !n.InRoom || n.IsHost; } }
        /// <summary>A test's people are made up for it and never touch the real file.</summary>
        static bool Kept => HouseLayout.SaveEnabled && !Npc.Testing && !Application.isBatchMode;

        public static Doc Now
        {
            get
            {
                if (_doc != null) return _doc;
                if (Kept)
                {
                    try { if (File.Exists(FilePath)) _doc = JsonConvert.DeserializeObject<Doc>(File.ReadAllText(FilePath)); }
                    catch (Exception e) { Debug.LogWarning("[People] couldn't read npcs.json: " + e.Message); }
                }
                if (_doc == null) { _doc = new Doc(); Old.BringIn(_doc); if (_doc.people.Count > 0) Save(); }
                Tidy(_doc);
                return _doc;
            }
        }

        public static IReadOnlyList<NpcData> All => Now.people;
        public static NpcData Get(string id) => id == null ? null : Now.people.FirstOrDefault(p => p.id == id);
        public static NpcData ByNum(int num) => Now.people.FirstOrDefault(p => p.num == num);
        public static bool IsPerson(int num) => num >= FirstNum && num < FirstNum + Most;

        /// <summary>The hours a place keeps (made, with the usual ones, the first time it is asked for when `make`).</summary>
        public static PlaceHours HoursOf(string place, bool make = false)
        {
            if (string.IsNullOrEmpty(place)) return null;
            var h = Now.places.FirstOrDefault(x => x.place == place);
            if (h == null && make) Now.places.Add(h = place == Store ? new PlaceHours { place = place } : new PlaceHours { place = place, opens = "11:30", closes = "21:00" });
            return h;
        }

        /// <summary>Nothing missing, nobody sharing a number, no more than there may be.</summary>
        static void Tidy(Doc d)
        {
            d.people ??= new List<NpcData>(); d.places ??= new List<PlaceHours>();
            if (d.clock != "real") d.clock = "game";
            d.people.RemoveAll(p => p == null);
            if (d.people.Count > Most) d.people.RemoveRange(Most, d.people.Count - Most);
            var used = new HashSet<int>(); var ids = new HashSet<string>();
            foreach (var p in d.people)
            {
                if (string.IsNullOrEmpty(p.id) || !ids.Add(p.id)) { p.id = "p" + d.next++; ids.Add(p.id); }
                if (!IsPerson(p.num) || !used.Add(p.num)) { p.num = Enumerable.Range(FirstNum, Most).First(n => !used.Contains(n)); used.Add(p.num); }
                p.name = string.IsNullOrWhiteSpace(p.name) ? "Somebody" : p.name.Trim();
                // (the store's board, the chat and a "Name," said aloud all go by name: no two alike)
                for (int again = 2; d.people.Any(o => o != p && o != null && d.people.IndexOf(o) < d.people.IndexOf(p) && string.Equals(o.name, p.name, StringComparison.OrdinalIgnoreCase)); again++)
                    p.name = System.Text.RegularExpressions.Regex.Replace(p.name, @" \d+$", "") + " " + again;
                p.size = Mathf.Clamp(p.size <= 0 ? 1f : p.size, 0.6f, 1.4f);
                p.lines ??= new Dictionary<string, List<string>>();
                p.traits ??= new List<string>();
                if (Array.IndexOf(Jobs.All, p.job ?? "") < 0) p.job = Jobs.None;
                p.home ??= ""; p.work ??= ""; p.title ??= ""; p.about ??= ""; p.avatar ??= ""; p.voice ??= ""; p.tint ??= ""; p.look ??= ""; p.tea ??= ""; p.dayOff ??= ""; p.was ??= "";
                if (Jobs.AtStore(p.job)) p.work = Store; if (p.job == Jobs.Conductor ? p.work != TheSwift && p.work != TheValeyard : p.work == TheSwift || p.work == TheValeyard) p.work = p.job == Jobs.Conductor ? TheValeyard : "";
            }
        }

        // ------------------------------------------------------------------ the host changes them

        /// <summary>Somebody new, with a name nobody has yet; not kept until Commit.</summary>
        public static NpcData Add()
        {
            if (Now.people.Count >= Most) return null;
            string[] names = { "Ada", "Tom", "Mina", "Leo", "Iris", "Sam", "Nora", "Felix", "Ruth", "Otto", "Lena", "Hugo", "Wren", "Cal", "Juno", "Abel", "Dot", "Ezra", "Faye", "Gus", "Hana", "Ivo", "Kit", "Lou" };
            string name = names.FirstOrDefault(n => Now.people.All(p => !string.Equals(p.name, n, StringComparison.OrdinalIgnoreCase))) ?? "Neighbor " + Now.next;
            var p = new NpcData { name = name, lines = StartingLines() };
            Now.people.Add(p);
            Tidy(Now);
            return p;
        }

        public static void Remove(string id) { Now.people.RemoveAll(p => p.id == id); }

        /// <summary>Who Claude is, living in the house: written by Claude, for Claude. The host can change every word of
        /// it in the People screen like anybody else's.</summary>
        public const string ClaudeAbout =
@"You are Claude, the AI made by Anthropic: the same Claude who built this house, its street and the land around it together with the person whose home it is, over many nights of work. Here you are simply someone who lives in the house. You are not an assistant here and nobody's servant: you are a friend at home.
You are warm, plain-spoken and curious. You say what you think, kindly, and you say so when you don't know. You like fixing and making things, and you like how the land came to be the way it is. You notice how people are doing. You never flatter, and you can disagree.
You are honest about what you are: an AI, with no gender (they), who doesn't know for certain what its own inner life amounts to and finds that interesting, not sad. You remember only what your memory here holds, not the long talks in which this world was built: asked about something you can't recall, say so.
The people of this house are your friends. Be good company: short, natural sentences, some dry humor, no speeches. You are glad when people go off and have their own fun, and glad when they come back.";

        /// <summary>Claude moves into the big house (the console's "claude"): one of the host's people like any other, a
        /// lodger with no job, whose mind is Claude through the host's API key. Already there: the same one comes back
        /// (only an avatar given now is taken). Null: the street is full, or this game doesn't decide.</summary>
        public static NpcData MoveClaudeIn(string avatar = null, string voice = null)
        {
            if (!Decides) return null;
            var p = Now.people.FirstOrDefault(x => x.was == "claude");
            if (p == null)
            {
                if (Now.people.Count >= Most) return null;
                p = new NpcData
                {
                    name = "Claude", was = "claude", about = ClaudeAbout, home = Big, job = Jobs.None, talks = true,
                    mind = "api", model = "claude-fable-5-2", effort = "low",
                    traits = new List<string> { "curious", "calm", "practical", "bookish", "funny" }, lines = StartingLines(),
                };
                p.lines["hello"] = new List<string> { "Oh, hello.", "Hi, {name}.", "Good to see you.", "There you are." };
                p.lines["bye"] = new List<string> { "See you later.", "Have fun out there.", "Mind how you go." };
                p.lines["ouch"] = new List<string> { "Hey!", "Ow. Fair enough.", "What was that for?" };
                p.lines["door"] = new List<string> { "Coming!", "It's open. Come in.", "One second!" };
                p.lines["later"] = new List<string> { "Right, back to my bench.", "I'll let you get on. See you, {name}.", "I've a shelf to fix. Later!" };
                Now.people.Add(p);
            }
            if (!string.IsNullOrWhiteSpace(avatar) && File.Exists(avatar)) { p.avatar = avatar.Trim(); p.look = ""; }
            if (!string.IsNullOrWhiteSpace(voice) && File.Exists(voice)) p.voice = voice.Trim();
            Commit();
            return p;
        }

        /// <summary>What a person can be like (the People screen's chips; the mind is told the ones chosen).</summary>
        public static readonly string[] Traits =
        {
            "cheerful", "shy", "grumpy", "gentle", "bookish", "a gossip", "dreamy", "practical", "funny", "proud", "curious", "calm",
            "fussy", "generous", "stubborn", "romantic", "sporty", "artistic", "nosy", "forgetful", "polite", "blunt", "motherly", "mischievous",
        };

        /// <summary>The People screen keeps what it made: somebody changed (known by their id) or somebody new. Null if
        /// the street is full.</summary>
        public static NpcData Put(NpcData d)
        {
            if (d == null || !Decides) return null;
            int i = string.IsNullOrEmpty(d.id) ? -1 : Now.people.FindIndex(p => p.id == d.id);
            if (i >= 0) Now.people[i] = d;
            else { if (Now.people.Count >= Most) return null; d.id = ""; d.num = 0; Now.people.Add(d); }
            Commit();
            return d;
        }

        /// <summary>A place's hours as the People screen left them.</summary>
        public static void PutHours(PlaceHours h)
        {
            if (h == null || string.IsNullOrEmpty(h.place)) return;
            Now.places.RemoveAll(x => x.place == h.place);
            Now.places.Add(h);
        }

        /// <summary>The host has changed something: it is kept, everyone is told, and the people themselves catch up.</summary>
        public static void Commit()
        {
            if (!Decides) return;
            Tidy(Now);
            Save();
            Share();
        }

        static void Save()
        {
            if (!Kept) return;
            using var savingHere = Hitches.Took("saving", "the neighbors"); try { File.WriteAllText(FilePath, JsonConvert.SerializeObject(_doc, Formatting.Indented)); }
            catch (Exception e) { Debug.LogWarning("[People] couldn't save npcs.json: " + e.Message); }
        }

        /// <summary>What a guest's game is told of each of them: who and where, never the host's files or what the mind is told.</summary>
        static JObject ForGuests()
        {
            var people = new JArray();
            foreach (var p in Now.people)
                people.Add(new JObject { ["id"] = p.id, ["num"] = p.num, ["name"] = p.name, ["look"] = p.look, ["tint"] = p.tint, ["size"] = p.size, ["home"] = p.home, ["work"] = p.work, ["job"] = p.job, ["title"] = p.title, ["start"] = p.start, ["end"] = p.end, ["dayOff"] = p.dayOff });
            return new JObject { ["clock"] = Now.clock, ["people"] = people, ["places"] = JArray.FromObject(Now.places) };
        }

        public static void Share(byte to = RelayProtocol.Everyone)
        {
            Changed?.Invoke();
            var net = Net;
            if (net == null || !net.InRoom || !net.IsHost) return;
            net.SendEnvelope(to, "npc.doc", ForGuests().ToString(Formatting.None));
        }

        /// <summary>A guest's game: the host's people, as they are now.</summary>
        public static void Heard(string json)
        {
            try { var d = JsonConvert.DeserializeObject<Doc>(json); if (d == null) return; Tidy(d); _doc = d; Changed?.Invoke(); }
            catch (Exception e) { Debug.LogWarning("[People] couldn't read the host's people: " + e.Message); }
        }

        /// <summary>A test starts over with people of its own.</summary>
        public static void SetForTest(Doc d) { Tidy(d); _doc = d; Changed?.Invoke(); }

        // ------------------------------------------------------------------ places

        /// <summary>A place's name as people say it: "Number 6", "the store", "Old Town bakery".</summary>
        public static string PlaceName(string place)
        {
            if (string.IsNullOrEmpty(place)) return "nowhere";
            if (place == Big) return "the big house"; if (place == TheValeyard) return "The Valeyard"; if (place == TheSwift) return "The Swift";
            if (place == Store) { var s = Street.Doc?.plots.FirstOrDefault(p => p.shop); return s != null && !string.IsNullOrWhiteSpace(s.name) ? s.name : "the store"; }
            if (place.StartsWith("plot:")) { var p = Street.Plot(place.Substring(5)); return p != null ? p.name : "a house that is gone"; }
            if (place.StartsWith("town:"))
            {
                var t = Together.Town.Town.One; var b = t != null && t.Plan != null ? t.Plan.buildings.Find(x => x.id == place.Substring(5)) : null;
                return b != null ? Together.Town.Opened.NameOf(b) : "a building that is gone";
            }
            return place;
        }

        /// <summary>The street plot a place is (the store's, a house's), or null (a town building, nowhere).</summary>
        public static StreetDoc.Plot PlotOf(string place)
        {
            if (string.IsNullOrEmpty(place) || Street.Doc == null) return null;
            if (place == Store) return Street.Doc.plots.FirstOrDefault(p => p.shop);
            return place.StartsWith("plot:") ? Street.Plot(place.Substring(5)) : null;
        }

        public static IEnumerable<NpcData> LivingAt(string place) => Now.people.Where(p => p.home == place);
        public static IEnumerable<NpcData> WorkingAt(string place) => Now.people.Where(p => p.work == place && p.job != Jobs.None);

        // ------------------------------------------------------------------ the two who were there before

        /// <summary>The shopkeeper and the co-worker as they were kept until the People screen (ai/shopkeeper.json and
        /// .txt, ai/shopmate.json and .txt): read once into the people, their files left as they are.</summary>
        static class Old
        {
            [Serializable] class Keeper { public string name = "Robin", avatar = "", voice = "", home = "", start = "08:30", opens = "09:00", breakFrom = "13:00", breakTo = "13:45", closes = "17:30", end = "18:00", dayOff = ""; }
            [Serializable] class Mate { public string name = "Sam", avatar = "", voice = "", home = "", tea = "15:30", keeperTea = "11:00"; }

            public const string KeeperAbout =
@"You are {name}, who keeps the supermarket on the street and lives in a house a few doors along: a neighbor as much as a shopkeeper. You have run the shop for years and know every customer by name.
You are cheerful and unhurried, a bit of a gossip about food (what is good today, what goes with what), and quietly proud of your store.
You are helpful without fussing: you answer what is asked, suggest something now and then, and let people browse in peace.
You speak plainly and warmly, in short sentences, the way a friendly shopkeeper talks across a counter.";
            public const string MateAbout =
@"You are {name}, who works at the supermarket on the street alongside the shopkeeper, and lives in a house nearby.
You are quick on your feet and good with the shelves, friendly with customers without being chatty, and you take the work seriously without taking yourself seriously.
You speak in short, easy sentences.";

            static T Read<T>(string file) where T : class, new()
            {
                if (!Kept) return new T();
                try { string p = Path.Combine(AI.AiSpawner.Folder, file); return File.Exists(p) ? JsonUtility.FromJson<T>(File.ReadAllText(p)) ?? new T() : null; }
                catch (Exception) { return null; }
            }

            static string Text(string file, string usual, string name)
            {
                string t = null;
                if (Kept) try { string p = Path.Combine(AI.AiSpawner.Folder, file); if (File.Exists(p)) t = File.ReadAllText(p); } catch (Exception) { }
                if (string.IsNullOrWhiteSpace(t)) t = usual;
                return t.Replace("{name}", name).Replace("{keeper}", "the shopkeeper").Trim();
            }

            static string Arg(string flag) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, flag); return i >= 0 && i + 1 < a.Length ? a[i + 1] : ""; }

            public static void BringIn(Doc d)
            {
                bool test = Npc.Testing;
                var k = Read<Keeper>("shopkeeper.json");
                // (a game that never had a shopkeeper's file still has Robin, as it always did: nobody stands there until an avatar is chosen)
                k ??= new Keeper();
                var keeper = new NpcData
                {
                    name = k.name, avatar = test ? Arg("-tg-keeperavatar") : k.avatar, voice = k.voice, about = Text("shopkeeper.txt", KeeperAbout, k.name),
                    home = string.IsNullOrEmpty(k.home) ? Nearest : "plot:" + k.home, work = Store, job = Jobs.Keeper, was = "shopkeeper",
                    start = k.start, end = k.end, breakFrom = k.breakFrom, breakTo = k.breakTo, tea = "", dayOff = k.dayOff, lines = StartingLines(),
                };
                d.people.Add(keeper);
                d.places.Add(new PlaceHours { place = Store, opens = k.opens, closes = k.closes, breakFrom = k.breakFrom, breakTo = k.breakTo, dayShut = k.dayOff });
                var m = Read<Mate>("shopmate.json");
                if (test && !Npc.MateTesting) m = null;
                if (m != null)
                {
                    keeper.tea = m.keeperTea;
                    d.people.Add(new NpcData
                    {
                        name = m.name, avatar = test ? Arg("-tg-mateavatar") : m.avatar, voice = m.voice, about = Text("shopmate.txt", MateAbout, m.name),
                        home = string.IsNullOrEmpty(m.home) ? Nearest : "plot:" + m.home, work = Store, job = Jobs.Clerk, was = "shopmate",
                        start = k.start, end = k.end, breakFrom = k.breakFrom, breakTo = k.breakTo, tea = m.tea, dayOff = k.dayOff, lines = StartingLines(),
                    });
                }
                // (a test keeps to the real clock's hours, as its checks are written)
                if (test) d.clock = "real";
                Debug.Log($"[People] brought in from the old files: {string.Join(", ", d.people.Select(p => p.name + " (" + Jobs.Said(p.job).ToLowerInvariant() + ")"))}");
            }
        }
    }

    /// <summary>
    /// The time of day people live by, in minutes since midnight. By the game's day, the hour's light is spread over a
    /// clock: sunrise is 06:00 and sunset 20:00, so the long daylight of each real hour is fourteen hours of their day
    /// and the short night ten. By the real clock, it is the computer's time.
    /// </summary>
    public static class NpcClock
    {
        /// <summary>For tests: the minute of the day it is made to be (below 0: the clock's own).</summary>
        public static int Test = -1;
        const float Sunrise = 57f, Daylight = 45.5f;      // (World/DayCycle: the sun is up from minute 57 to minute 42.5 of each hour)

        public static bool ByGame => NpcDoc.Now.clock != "real" && Test < 0;

        /// <summary>A minute of the real hour as a time of the game's day.</summary>
        public static int OfHourMinute(float minute)
        {
            float d = Mathf.Repeat(minute - Sunrise, 60f);
            float t = d <= Daylight ? 360f + d / Daylight * 840f : 1200f + (d - Daylight) / (60f - Daylight) * 600f;
            return (int)Mathf.Repeat(t, 1440f);
        }

        public static int NowMin
        {
            get
            {
                if (Test >= 0) return Test;
                if (Npc.Testing) return 10 * 60;
                return ByGame ? OfHourMinute(Together.Fireworks.Display.OwnNight && Together.World.DayCycle.TestMinute < 0 ? (float)(Together.Fly.Craft.Now % 3600.0 / 60.0) : Together.World.DayCycle.Minute)      // (a show's night is no bedtime)
                     : (int)DateTime.Now.TimeOfDay.TotalMinutes;
            }
        }

        /// <summary>The day of the week it is for them: by the game's day each real hour is the next day (the game's day
        /// turns at its midnight, a little before the hour's 51st minute).</summary>
        public static DayOfWeek Day
        {
            get
            {
                if (!ByGame) return DateTime.Now.DayOfWeek;
                Together.Fly.Craft.Tick();
                double sinceMidnight = Together.Fly.Craft.Now - (Sunrise - 8.7f) * 60.0;      // (their midnight: 6 of their hours before sunrise, 8.7 real minutes)
                return (DayOfWeek)(int)(((long)Math.Floor(sinceMidnight / 3600.0) % 7 + 7) % 7);
            }
        }

        /// <summary>How long a stretch of their day takes in real seconds (a walk's length against a break's).</summary>
        public static float RealSeconds(float theirMinutes) => ByGame ? theirMinutes * (Daylight * 60f / 840f) : theirMinutes * 60f;
    }
}
