using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together
{
    /// <summary>
    /// The host's console: a line of typing that does what the menus can't. Whoever opened the room has it (and anyone
    /// playing alone); a guest has it only while the host gives them leave ("op"), and then what they type is run by
    /// the host's game, as them. Commands and variables are kept in one list that any part of the game can add to
    /// (Register, Var), so the list in "help", the Tab key and the guide's page are always the real ones.
    ///
    /// What acts on a player (moving them, their size, flying, a line on their screen) is done by that player's own
    /// game: the host's game sends it as a "console" message, and a game obeys those only from the host. Variables
    /// marked shared are the same for everyone in the room: the host's game sends each change, and all of them to
    /// whoever comes in later; a guest who leaves gets their own back.
    /// (The class is in the game's root namespace so anything can write Console.Register without a using line.)
    /// </summary>
    public static partial class Console
    {
        // ------------------------------------------------------------------ the list of commands

        /// <summary>Where a command is run: by the host's game (the usual: it changes the world or other people), or on
        /// the computer of whoever typed it (what is only theirs: their view, their keys, the console itself).</summary>
        public enum Where { Host, Here }

        public delegate void Handler(Call c);
        /// <summary>Tab: (which argument, counted from 0 after the command's name; what is typed of it so far) gives what it could be.</summary>
        public delegate IEnumerable<string> Completer(int arg, string typed);

        public class Command
        {
            public string name, usage, help, group = "More";
            public Handler run; public Where where; public Completer complete;
            /// <summary>Only the host themselves, never somebody given leave (who may use the console, who is sent out).</summary>
            public bool owner;
            public string[] aliases = new string[0];
            public Command Also(params string[] names) { aliases = names; foreach (var n in names) _byName[n.ToLowerInvariant()] = this; return this; }
            public Command In(string g) { group = g; return this; }
            public Command Owner() { owner = true; return this; }
        }

        /// <summary>One go of a command: what was typed after its name, and who typed it.</summary>
        public class Call
        {
            public string name, line; public string[] args; public byte by; public bool failed;
            public int Count => args.Length;
            public string Arg(int i, string or = null) => i >= 0 && i < args.Length ? args[i] : or;
            public string Rest(int from) => from < args.Length ? string.Join(" ", args, from, args.Length - from) : "";
            public bool Float(int i, out float v) { v = 0; return i < args.Length && float.TryParse(args[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) && !float.IsNaN(v) && !float.IsInfinity(v); }
            public bool Int(int i, out int v) { v = 0; return i < args.Length && int.TryParse(args[i], out v); }
            /// <summary>"on", "off", or nothing (the other of what it is now).</summary>
            public bool OnOff(int i, bool now) { string a = (Arg(i) ?? "").ToLowerInvariant(); return a == "on" || a == "1" || a == "yes" || a == "true" ? true : a == "off" || a == "0" || a == "no" || a == "false" ? false : !now; }
            public void Say(string text) => Reply(by, text, Kind.Out);
            public void Fail(string text) { failed = true; Reply(by, text, Kind.Wrong); }
            public bool Need(int n) { if (args.Length >= n) return true; var c = Find(name); Fail("Usage: " + (c != null ? c.usage : name)); return false; }
            /// <summary>The players an argument names (see Console.Targets). Nobody: says so and gives an empty list.</summary>
            public List<byte> Who(int i, bool orMe = true)
            {
                if (i >= args.Length) { if (orMe) return new List<byte> { by }; Fail("Who? A name, me, all, others, companions, @a @s @p @r."); return new List<byte>(); }
                var l = Targets(args[i], by);
                if (l.Count == 0) Fail($"Nobody here is called '{args[i]}'. {Roll()}");
                return l;
            }
        }

        static readonly Dictionary<string, Command> _byName = new Dictionary<string, Command>();
        static readonly List<Command> _commands = new List<Command>();
        public static IReadOnlyList<Command> Commands { get { Boot(); return _commands; } }

        /// <summary>Adds a command (or replaces one of the same name). usage: "tp who where"; help: one or two plain sentences.</summary>
        public static Command Register(string name, string usage, string help, Handler handler, Where where = Where.Host, Completer complete = null)
        {
            Boot();
            string key = name.ToLowerInvariant();
            var c = new Command { name = key, usage = usage, help = help, run = handler, where = where, complete = complete, group = _group };
            if (_byName.TryGetValue(key, out var old)) _commands.Remove(old);
            _byName[key] = c; _commands.Add(c);
            if (_pageMade) { var page = Together.UI.HelpBook.Get("console"); if (page != null) page.body = HelpPage(); }      // (a command added after the guide was made is on its page too)
            return c;
        }
        static string _group = "More"; static bool _pageMade;

        public static Command Find(string name) { Boot(); return name != null && _byName.TryGetValue(name.ToLowerInvariant(), out var c) ? c : null; }

        // ------------------------------------------------------------------ variables

        public class Variable
        {
            public string name, help, def, group = "More"; public bool shared, number, flag; public float min = float.NegativeInfinity, max = float.PositiveInfinity;
            public Func<string> get; public Action<string> set;
            public bool Changed => get() != def;
        }
        static readonly Dictionary<string, Variable> _vars = new Dictionary<string, Variable>();
        public static IEnumerable<Variable> Vars { get { Boot(); return _vars.Values.OrderBy(v => v.name); } }
        public static Variable VarOf(string name) { Boot(); return name != null && _vars.TryGetValue(name.ToLowerInvariant(), out var v) ? v : null; }

        /// <summary>Adds a variable that "set", "get", "reset" and "vars" know. What it is when it is added is what
        /// "reset" puts back. shared: the same for everyone in the room (the host's game sends it).</summary>
        public static Variable Var(string name, Func<string> get, Action<string> set, string help, bool shared = false)
        {
            Boot();
            var v = new Variable { name = name.ToLowerInvariant(), help = help, shared = shared, get = get, set = set, group = _group };
            try { v.def = get(); } catch { v.def = ""; }
            _vars[v.name] = v;
            return v;
        }
        /// <summary>A number, kept between min and max.</summary>
        public static Variable Var(string name, Func<float> get, Action<float> set, string help, bool shared = false, float min = float.NegativeInfinity, float max = float.PositiveInfinity)
        {
            var v = Var(name, () => Num(get()), s => { if (!float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float f) || float.IsNaN(f)) throw new ArgumentException("a number is wanted"); set(Mathf.Clamp(f, min, max)); }, help, shared);
            v.number = true; v.min = min; v.max = max;
            return v;
        }
        /// <summary>On or off.</summary>
        public static Variable Var(string name, Func<bool> get, Action<bool> set, string help, bool shared = false)
        {
            var v = Var(name, () => get() ? "on" : "off", s => { string a = (s ?? "").ToLowerInvariant(); if (a == "on" || a == "1" || a == "true" || a == "yes") set(true); else if (a == "off" || a == "0" || a == "false" || a == "no") set(false); else throw new ArgumentException("on or off is wanted"); }, help, shared);
            v.flag = true;
            return v;
        }
        public static string Num(float f) => Mathf.Abs(f - Mathf.Round(f)) < 0.0005f ? Mathf.RoundToInt(f).ToString() : f.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Sets a variable as the console would (the host's game tells everyone a shared one). Null if done, else why not.</summary>
        public static string SetVar(string name, string value, bool tell = true)
        {
            var v = VarOf(name);
            if (v == null) return $"There is no variable '{name}'. Type vars to see them all.";
            try { v.set(value); } catch (Exception e) { return $"{v.name}: {e.Message}."; }
            if (tell && v.shared) Everyone(new JObject { ["op"] = "var", ["n"] = v.name, ["v"] = v.get() });
            return null;
        }

        // ------------------------------------------------------------------ who may use it

        static readonly HashSet<byte> _ops = new HashSet<byte>();      // (host's game: who has leave)
        static bool _leave;                                           // (a guest's game: I have leave)
        static NetGame Net => NetGame.Instance;
        public static bool Hosting { get { var n = Net; return n == null || !n.InRoom || n.IsHost; } }
        /// <summary>May the person at this computer use the console at all?</summary>
        public static bool Allowed => Hosting || _leave;
        public static byte Me { get { var n = Net; return (byte)(n != null && n.InRoom ? n.MyId : 0); } }
        public static FirstPersonController MyBody => Together.Media.Radio.LocalPlayer();
        static readonly bool Testing = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-autotest") >= 0;
        /// <summary>Nothing of the console's is written to this computer from a test's or a companion's copy of the game.</summary>
        public static bool Keeps => !NetGame.Headless && !Testing && HouseLayout.SaveEnabled;

        // ------------------------------------------------------------------ what it has said

        public enum Kind { Out, Typed, Wrong, Head }
        public static readonly List<(string text, Kind kind)> Lines = new List<(string, Kind)>();
        /// <summary>Goes up by one for every line (the window looks at it to know there is more to show).</summary>
        public static int Printed { get; private set; }
        public static string LastLine => Lines.Count > 0 ? Lines[Lines.Count - 1].text : "";

        public static void Print(string text, Kind kind = Kind.Out)
        {
            foreach (var l in (text ?? "").Replace("\r", "").Split('\n'))
            {
                Lines.Add((l, kind)); Printed++;
                if (NetGame.Headless || Application.isBatchMode) Debug.Log("[Console] " + (kind == Kind.Typed ? "> " : kind == Kind.Wrong ? "! " : "") + l);
            }
            if (Lines.Count > 600) Lines.RemoveRange(0, Lines.Count - 500);
        }

        /// <summary>A line for whoever typed the command: here, or sent to the guest who has leave.</summary>
        public static void Reply(byte to, string text, Kind kind = Kind.Out)
        {
            var n = Net;
            if (_asCaller.HasValue) to = _asCaller.Value;      // ("as somebody ...": what it says comes back to whoever typed "as")
            if (to == Me || n == null || !n.InRoom) { Print(text, kind); return; }
            n.SendEnvelope(to, "console", new JObject { ["op"] = "result", ["t"] = text, ["k"] = (int)kind }.ToString(Newtonsoft.Json.Formatting.None));
        }

        // ------------------------------------------------------------------ running what is typed

        static readonly Queue<(string line, byte by)> _queue = new Queue<(string, byte)>();
        static float _waitUntil = -1f;
        static int _depth;
        public static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>();
        /// <summary>A key (by its name, "f6") and what it types.</summary>
        public static readonly Dictionary<string, string> Binds = new Dictionary<string, string>();
        public static readonly List<string> History = new List<string>();

        static bool Waiting => _waitUntil > 0 && Time.unscaledTime < _waitUntil;
        /// <summary>The rest of the line (and of a script) waits this long.</summary>
        public static void WaitFor(float seconds) => _waitUntil = Time.unscaledTime + Mathf.Clamp(seconds, 0f, 600f);

        /// <summary>Runs a line as if it were typed here: several commands with ; between them. Each is done at once,
        /// unless one before it said "wait": then the rest are done when the wait is over.</summary>
        public static void Run(string line) => Run(line, Me);

        public static void Run(string line, byte by)
        {
            Boot();
            foreach (var part in SplitCommands(line))
            {
                if (_queue.Count > 0 || Waiting) { if (_queue.Count < 5000) _queue.Enqueue((part, by)); }
                else Execute(part, by);
            }
        }

        /// <summary>Typed at the console: shown, remembered, run.</summary>
        public static void Submit(string line)
        {
            line = (line ?? "").Trim();
            if (line.Length == 0) return;
            Print(line, Kind.Typed);
            if (History.Count == 0 || History[History.Count - 1] != line) { History.Add(line); if (History.Count > 200) History.RemoveAt(0); SaveHistory(); }
            Run(line);
        }

        static void Execute(string line, byte by)
        {
            var words = Tokens(line);
            if (words.Count == 0) return;
            string name = words[0].ToLowerInvariant();
            // a name somebody made up for a line of their own
            if (Aliases.TryGetValue(name, out var meant) && _depth < 8)
            {
                _depth++;
                try { Run(words.Count > 1 ? meant + " " + string.Join(" ", words.Skip(1).Select(Quote)) : meant, by); }
                finally { _depth--; }
                return;
            }
            var cmd = Find(name);
            var call = new Call { name = name, line = line, args = words.Skip(1).ToArray(), by = by };
            if (cmd == null)
            {
                // a variable by itself shows it; with something after it, sets it
                if (VarOf(name) != null) { Execute((words.Count > 1 ? "set " : "get ") + line, by); return; }
                var near = Commands.Select(c => c.name).Where(n => n.StartsWith(name) || (name.Length > 2 && n.Contains(name))).Take(6).ToList();
                call.Fail($"There is no command '{name}'." + (near.Count > 0 ? " Did you mean: " + string.Join(", ", near) + "?" : " Type help to see them all."));
                return;
            }
            var net = Net;
            bool mine = by == Me;
            if (cmd.where == Where.Host && !Hosting)
            {
                // a guest with leave: the host's game does it, as me
                if (!mine) return;
                if (!_leave) { call.Fail("Only the host has the console."); return; }
                if (cmd.owner) { call.Fail($"Only the host can use {cmd.name}."); return; }
                net.SendEnvelope(RelayProtocol.HostId, "console", new JObject { ["op"] = "run", ["l"] = line }.ToString(Newtonsoft.Json.Formatting.None));
                return;
            }
            if (!mine)
            {
                if (cmd.where == Where.Here && !_both.Contains(cmd)) { call.Fail($"{cmd.name} works on your own computer: it wasn't sent to the host."); return; }
                if (cmd.owner) { call.Fail($"Only the host can use {cmd.name}."); return; }
            }
            try { cmd.run(call); }
            catch (Exception e) { call.Fail($"{cmd.name} went wrong: {e.Message}"); Debug.LogWarning($"[Console] '{line}' threw: {e}"); }
        }

        static string Quote(string s) => s.IndexOf(' ') >= 0 || s.Length == 0 ? "\"" + s + "\"" : s;

        /// <summary>A line into words: spaces part them, "quotes keep words together".</summary>
        public static List<string> Tokens(string line)
        {
            var l = new List<string>(); var sb = new StringBuilder(); bool quoted = false, any = false;
            foreach (char ch in line ?? "")
            {
                if (ch == '"') { quoted = !quoted; any = true; continue; }
                if (char.IsWhiteSpace(ch) && !quoted) { if (sb.Length > 0 || any) l.Add(sb.ToString()); sb.Clear(); any = false; continue; }
                sb.Append(ch);
            }
            if (sb.Length > 0 || any) l.Add(sb.ToString());
            return l;
        }

        /// <summary>A line into its commands: ; parts them, except inside quotes. What follows bind, alias or repeat's
        /// own words stays whole (it is the line they keep).</summary>
        public static List<string> SplitCommands(string line)
        {
            var l = new List<string>(); var sb = new StringBuilder(); bool quoted = false;
            foreach (char ch in line ?? "")
            {
                if (ch == '"') quoted = !quoted;
                if (ch == ';' && !quoted)
                {
                    string head = sb.ToString().TrimStart().ToLowerInvariant();
                    if (!(head.StartsWith("bind ") || head.StartsWith("alias ") || head.StartsWith("repeat ") || head.StartsWith("as "))) { if (sb.ToString().Trim().Length > 0) l.Add(sb.ToString().Trim()); sb.Clear(); continue; }
                }
                sb.Append(ch);
            }
            if (sb.ToString().Trim().Length > 0) l.Add(sb.ToString().Trim());
            return l;
        }

        // ------------------------------------------------------------------ who is meant

        /// <summary>Everybody in the room (me alone when there is no room): id and name.</summary>
        public static List<(byte id, string name)> People()
        {
            var n = Net; var l = new List<(byte, string)>();
            if (n == null) { l.Add((0, "Player")); return l; }
            if (!n.InRoom) { l.Add((0, n.playerName)); return l; }
            foreach (var kv in n.Players) l.Add((kv.Key, kv.Value));
            return l;
        }
        public static string NameOf(byte id) { foreach (var (i, name) in People()) if (i == id) return name; return "someone"; }
        public static bool IsCompanion(string name) => Together.AI.AiSpawner.Names().Any(x => string.Equals((x ?? "").Trim(), name, StringComparison.OrdinalIgnoreCase));
        static string Roll() => "Here: " + string.Join(", ", People().Select(p => p.name)) + ".";

        public static Transform BodyOf(byte id)
        {
            var n = Net;
            if (n == null || !n.InRoom || id == Me) { var me = MyBody; return me != null ? me.transform : null; }
            return n.TransformOfPlayer(id);
        }

        /// <summary>The players a word names: a name (or its beginning, or a piece of it), me, all, others, companions,
        /// people (everyone who isn't a companion), @s me, @a all, @p whoever is nearest to me, @r anyone at random.</summary>
        public static List<byte> Targets(string word, byte by)
        {
            var all = People(); var l = new List<byte>();
            string w = (word ?? "").Trim().ToLowerInvariant();
            switch (w)
            {
                case "me": case "@s": case "self": l.Add(by); return l;
                case "all": case "@a": case "everyone": case "*": return all.Select(p => p.id).ToList();
                case "others": case "@o": return all.Where(p => p.id != by).Select(p => p.id).ToList();
                case "companions": case "@c": return all.Where(p => IsCompanion(p.name)).Select(p => p.id).ToList();
                case "people": case "@h": return all.Where(p => !IsCompanion(p.name)).Select(p => p.id).ToList();
                case "host": l.Add(0); return l;
                case "@r": if (all.Count > 0) l.Add(all[UnityEngine.Random.Range(0, all.Count)].id); return l;
                case "@p":
                {
                    var mine = BodyOf(by); float best = float.MaxValue; int pick = -1;
                    foreach (var p in all)
                    {
                        if (p.id == by) continue;
                        var t = BodyOf(p.id); if (t == null || mine == null) continue;
                        float d = (t.position - mine.position).sqrMagnitude; if (d < best) { best = d; pick = p.id; }
                    }
                    if (pick >= 0) l.Add((byte)pick);
                    return l;
                }
            }
            if (w.StartsWith("#") && byte.TryParse(w.Substring(1), out byte id) && all.Any(p => p.id == id)) { l.Add(id); return l; }
            var exact = all.Where(p => p.name.ToLowerInvariant() == w).ToList();
            if (exact.Count == 0) exact = all.Where(p => p.name.ToLowerInvariant().StartsWith(w)).ToList();
            if (exact.Count == 0 && w.Length >= 2) exact = all.Where(p => p.name.ToLowerInvariant().Contains(w)).ToList();
            if (exact.Count == 1) l.Add(exact[0].id);      // (a beginning two people share names neither)
            return l;
        }

        /// <summary>The words Tab offers where a player is wanted.</summary>
        public static IEnumerable<string> PlayerWords() => People().Select(p => p.name.Contains(" ") ? "\"" + p.name + "\"" : p.name).Concat(new[] { "me", "all", "others", "companions", "people", "@a", "@s", "@p", "@r" });

        // ------------------------------------------------------------------ doing it on a player's own game

        /// <summary>Has this player's own game do something (their own body is theirs to move): at once if it is me.</summary>
        public static void Act(byte who, JObject op)
        {
            var n = Net;
            if (n == null || !n.InRoom || who == Me) { Obey(op); return; }
            n.SendEnvelope(who, "console", op.ToString(Newtonsoft.Json.Formatting.None));
        }

        /// <summary>Has every game do something (mine too).</summary>
        public static void Everyone(JObject op)
        {
            var n = Net;
            if (n != null && n.InRoom && n.IsHost) n.SendEnvelope(NetGame.Everyone, "console", op.ToString(Newtonsoft.Json.Formatting.None));
        }

        static NetGame _heard; static bool _wasGuest;

        static void OnEnvelope(byte from, string kind, string header, byte[] data)
        {
            if (kind != "console") return;
            var n = Net; if (n == null || from == n.MyId) return;
            try
            {
                var h = JObject.Parse(header);
                string op = (string)h["op"];
                if (op == "run")
                {
                    // somebody with leave typed a line: this game (the host's) does it, as them
                    if (!n.IsHost) return;
                    if (!_ops.Contains(from)) { Reply(from, "Only the host has the console.", Kind.Wrong); return; }
                    string line = (string)h["l"] ?? "";
                    if (line.Length > 600) return;
                    Print($"({NameOf(from)}) {line}", Kind.Typed);
                    Run(line, from);
                    return;
                }
                if (from != RelayProtocol.HostId) return;      // every other word of the console's is the host's alone
                Obey(h);
            }
            catch (Exception e) { Debug.LogWarning($"[Console] bad message from {from}: {e.Message}"); }
        }

        static void OnJoined(byte id, string name)
        {
            var n = Net; if (n == null || !n.IsHost) return;
            // how the host has set things, for whoever comes in later
            var vars = new JObject();
            foreach (var v in Vars) if (v.shared && v.Changed) vars[v.name] = v.get();
            if (vars.Count > 0) n.SendEnvelope(id, "console", new JObject { ["op"] = "vars", ["all"] = vars }.ToString(Newtonsoft.Json.Formatting.None));
            foreach (var g in Ghosts) n.SendEnvelope(id, "console", new JObject { ["op"] = "ghost", ["p"] = g, ["on"] = true }.ToString(Newtonsoft.Json.Formatting.None));
            foreach (var kv in Tags) n.SendEnvelope(id, "console", new JObject { ["op"] = "tag", ["p"] = kv.Key, ["t"] = kv.Value }.ToString(Newtonsoft.Json.Formatting.None));
        }

        static void OnLeft(byte id, string name) { _ops.Remove(id); Ghosts.Remove(id); Tags.Remove(id); }

        // ------------------------------------------------------------------ every frame

        static bool _booted, _autoexec, _settled;
        static float _tagsAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void AheadOfStart() => Together.GameScene.WhenIn(Start);
        static void Start()
        {
            Boot();
            var go = new GameObject("Console");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<Together.UI.ConsoleView>();
        }

        static void Boot()
        {
            if (_booted) return;
            _booted = true;
            Builtins();
            LoadKept();
        }

        /// <summary>Called by the console's window every frame (and in a game with no window).</summary>
        public static void Tick()
        {
            var n = Net;
            if (n != null && _heard != n)
            {
                _heard = n;
                n.EnvelopeReceived += OnEnvelope;
                n.PlayerJoined += OnJoined;
                n.PlayerLeft += OnLeft;
            }
            bool guest = n != null && n.InRoom && !n.IsHost;
            if (_wasGuest && !guest) LeftRoom();
            if (!_wasGuest && guest) { _leave = false; _ops.Clear(); }
            _wasGuest = guest;
            if (n != null && !n.InRoom && (_ops.Count > 0 || Ghosts.Count > 0 || Tags.Count > 0)) { _ops.Clear(); Ghosts.Clear(); Tags.Clear(); }

            for (int i = 0; i < 200 && _queue.Count > 0 && !Waiting; i++) { var (line, by) = _queue.Dequeue(); Execute(line, by); }

            if (!_settled && MyBody != null && Camera.main != null && Time.timeSinceLevelLoad > 2f)
            {
                // what each of this computer's own numbers really is, now the game has set itself up: that is what "reset" puts back
                _settled = true;
                foreach (var v in _vars.Values) if (!v.shared) { try { v.def = v.get(); } catch { } }
            }
            if (!_autoexec && _settled && Time.unscaledTime > 6f && MyBody != null)
            {
                _autoexec = true;
                if (Keeps && Hosting && File.Exists(Path.Combine(Folder, "autoexec.txt"))) { Print("Running autoexec.txt", Kind.Head); Run("exec autoexec"); }
            }
            if (Time.unscaledTime > _tagsAt) { _tagsAt = Time.unscaledTime + 0.5f; ShowPeople(); }
            if (Shot.pending) Shot.Step();
            HoldStep();
        }

        /// <summary>Out of somebody's room: everything their console did to me and to the game's numbers is undone.</summary>
        static void LeftRoom()
        {
            _leave = false;
            foreach (var v in Vars) if (v.shared && v.Changed) { try { v.set(v.def); } catch { } }
            Ghosts.Clear(); Tags.Clear();
            var me = MyBody; if (me != null) me.ConsoleClear();
        }

        // ------------------------------------------------------------------ what is kept on this computer

        public static string Folder => Path.Combine(Application.persistentDataPath, "console");

        static void LoadKept()
        {
            if (!Keeps) return;
            try
            {
                string h = Path.Combine(Folder, "history.txt");
                if (File.Exists(h)) History.AddRange(File.ReadAllLines(h).Where(l => l.Trim().Length > 0).Reverse().Take(200).Reverse());
                string k = Path.Combine(Folder, "keys.json");
                if (File.Exists(k))
                {
                    var j = JObject.Parse(File.ReadAllText(k));
                    if (j["binds"] is JObject b) foreach (var p in b.Properties()) Binds[p.Name] = (string)p.Value;
                    if (j["aliases"] is JObject a) foreach (var p in a.Properties()) Aliases[p.Name] = (string)p.Value;
                }
            }
            catch (Exception e) { Debug.LogWarning("[Console] couldn't read what was kept: " + e.Message); }
        }

        static void SaveHistory()
        {
            if (!Keeps) return;
            try { Directory.CreateDirectory(Folder); File.WriteAllLines(Path.Combine(Folder, "history.txt"), History); }
            catch (Exception e) { Debug.LogWarning("[Console] couldn't keep the history: " + e.Message); }
        }

        static void SaveKeys()
        {
            if (!Keeps) return;
            try
            {
                Directory.CreateDirectory(Folder);
                var b = new JObject(); foreach (var kv in Binds) b[kv.Key] = kv.Value;
                var a = new JObject(); foreach (var kv in Aliases) a[kv.Key] = kv.Value;
                File.WriteAllText(Path.Combine(Folder, "keys.json"), new JObject { ["binds"] = b, ["aliases"] = a }.ToString());
            }
            catch (Exception e) { Debug.LogWarning("[Console] couldn't keep the keys: " + e.Message); }
        }

        // ------------------------------------------------------------------ Tab

        /// <summary>What the word being typed could be: (where that word starts in the line, the words it could be).</summary>
        public static (int from, List<string> words) Complete(string line, int caret)
        {
            Boot();
            caret = Mathf.Clamp(caret, 0, (line ?? "").Length);
            string upTo = (line ?? "").Substring(0, caret);
            // only the last command of the line
            int cut = 0; bool q = false;
            for (int i = 0; i < upTo.Length; i++) { if (upTo[i] == '"') q = !q; if (upTo[i] == ';' && !q) cut = i + 1; }
            string cmdText = upTo.Substring(cut);
            int start = caret; while (start > cut && !char.IsWhiteSpace(upTo[start - 1])) start--;
            string typed = upTo.Substring(start);
            var before = Tokens(upTo.Substring(cut, start - cut));
            IEnumerable<string> pool;
            if (before.Count == 0) pool = Commands.Select(c => c.name).Concat(Aliases.Keys).Concat(_vars.Keys);
            else
            {
                var cmd = Find(before[0]);
                int arg = before.Count - 1;
                // "as somebody tp ..." and "repeat 3 tp ...": the words after belong to the command inside
                if (cmd != null && (cmd.name == "as" || cmd.name == "repeat") && before.Count >= 2)
                {
                    if (before.Count == 2) pool = Commands.Select(c => c.name);
                    else { cmd = Find(before[2]); arg = before.Count - 3; pool = cmd != null && cmd.complete != null ? cmd.complete(arg, typed) ?? Enumerable.Empty<string>() : PlayerWords(); }
                }
                else pool = cmd != null && cmd.complete != null ? cmd.complete(arg, typed) ?? Enumerable.Empty<string>() : cmd != null ? PlayerWords() : Enumerable.Empty<string>();
            }
            string t = typed.TrimStart('"').ToLowerInvariant();
            var all = pool.Where(w => !string.IsNullOrEmpty(w)).Distinct().ToList();
            var found = all.Where(w => w.TrimStart('"').ToLowerInvariant().StartsWith(t)).OrderBy(w => w).ToList();
            if (found.Count == 0 && t.Length >= 2) found = all.Where(w => w.ToLowerInvariant().Contains(t)).OrderBy(w => w).ToList();
            return (start, found);
        }

        // ------------------------------------------------------------------ the guide's page

        /// <summary>The page of the guide (UI/HelpBook): how the console is used, and every command there is, from the list itself.</summary>
        public static string HelpPage()
        {
            Boot();
            var sb = new StringBuilder();
            sb.Append("The console is a line you type commands on: it does what the menus can't. Whoever opened the room has it, and anyone playing alone.\n");
            sb.Append("- {k:console} opens it and puts it away. Esc puts it away too.\n");
            sb.Append("- Type a command and press Enter. help lists them all; help and a command's name says how that one is used.\n");
            sb.Append("- Tab finishes the word you are typing: a command, somebody's name, a thing, a place, a variable. Tab again goes to the next it could be.\n");
            sb.Append("- Up and Down bring back lines you typed before. Page Up and Page Down go back through what it has said.\n");
            sb.Append("- Several commands on one line: put ; between them.\n");
            sb.Append("\n# Who a command is for\n");
            sb.Append("Where a command wants a player, give a name (or just its beginning), or one of: me, all, others, companions, people (everyone who isn't a companion), @p (whoever is nearest to you), @r (anyone, at random).\n");
            sb.Append("\n# Guests\n");
            sb.Append("A guest who presses {k:console} is told only the host has it. The host can give one guest leave with op and their name, and take it back with deop. What they type is then done by the host's game, as them. They can never send anyone out, or give leave themselves.\n");
            sb.Append("\n# Variables\n");
            sb.Append("The game's own numbers: how strong gravity is, how fast people walk, how far off the town is drawn in full. vars lists them, set changes one, reset puts it back (reset all: every one). Ones marked shared are the same for everyone in the room; the rest are your own. Nothing set here is kept when the game is closed, unless you put it in autoexec.\n");
            sb.Append("\n# Lines of your own\n");
            sb.Append("- bind and a key and a line: that key types the line for you (bind f6 tp me home).\n");
            sb.Append("- alias and a name and a line: a command of your own.\n");
            sb.Append("- exec and a name runs a file of commands, one to a line, from the console folder in the game's own folder of saved things (the folder command says where). A file there called autoexec is run every time you start the game.\n");
            foreach (var g in _commands.Select(c => c.group).Distinct())
            {
                sb.Append("\n# ").Append(g).Append('\n');
                foreach (var c in _commands.Where(c => c.group == g))
                    sb.Append("- ").Append(c.usage).Append(": ").Append(c.help).Append('\n');
            }
            _pageMade = true;
            return sb.ToString().TrimEnd('\n');
        }
    }
}
