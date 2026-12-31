using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using Together.Animals;
using Together.Build;
using Together.Cooking;
using Together.Games;
using Together.Net;
using Together.Player;
using Together.UI;
using Together.World;
using UnityEngine;

namespace Together
{
    /// <summary>The console's own commands and variables, and what a player's game does when the host's console tells it to.</summary>
    public static partial class Console
    {
        public static bool HasKeys => ConsoleView.HasKeys;

        // ------------------------------------------------------------------ small helpers

        static JObject Op(string op) => new JObject { ["op"] = op };
        /// <summary>A line with its first so many words taken off (a word in "quotes" is one word).</summary>
        public static string After(string line, int words)
        {
            int i = 0; line = line ?? "";
            for (int w = 0; w < words; w++)
            {
                while (i < line.Length && char.IsWhiteSpace(line[i])) i++;
                bool quoted = false;
                while (i < line.Length && (quoted || !char.IsWhiteSpace(line[i]))) { if (line[i] == '"') quoted = !quoted; i++; }
            }
            return line.Substring(i).Trim();
        }
        static string List(IEnumerable<string> words, int most = 60) { var l = words.ToList(); return l.Count <= most ? string.Join(", ", l) : string.Join(", ", l.Take(most)) + $", and {l.Count - most} more"; }
        static string Names(IEnumerable<byte> ids) => List(ids.Select(NameOf));
        static readonly Completer NoWords = (a, t) => Enumerable.Empty<string>();
        static Completer Words(params string[] w) => (a, t) => a == 0 ? w : Enumerable.Empty<string>();
        static Completer Then(Completer first, params Completer[] rest) => (a, t) => a == 0 ? first(0, t) : a - 1 < rest.Length ? rest[a - 1](0, t) : rest.Length > 0 ? rest[rest.Length - 1](0, t) : Enumerable.Empty<string>();
        static readonly Completer Players = (a, t) => PlayerWords();
        static readonly Completer OnOffWords = (a, t) => new[] { "on", "off" };
        static string Tidy(string s) => s.Contains(" ") ? "\"" + s + "\"" : s;

        /// <summary>A line on somebody's screen (theirs to see; said by the host's console).</summary>
        static void Toast(byte who, string text, string title = null) => Act(who, new JObject { ["op"] = "toast", ["t"] = text, ["h"] = title });

        // ------------------------------------------------------------------ the catalogue's things

        static List<(string id, string name, string cat)> _items;
        public static List<(string id, string name, string cat)> Items
        {
            get
            {
                if (_items != null) return _items;
                _items = new List<(string, string, string)>();
                var text = Resources.Load<TextAsset>("catalogue");
                if (text == null) return _items;
                try
                {
                    foreach (var it in (JArray)JObject.Parse(text.text)["items"])
                    {
                        string id = (string)it["id"];
                        if (string.IsNullOrEmpty(id) || id == "cook_kit" || id == "food_bits" || id.EndsWith("_mid") || id.StartsWith("lift_") || id.StartsWith("animal_")) continue;      // (shapes other things are drawn with: nothing to put down)
                        _items.Add((id, (string)it["name"] ?? id, (string)it["cat"] ?? ""));
                    }
                }
                catch (Exception e) { Debug.LogWarning("[Console] couldn't read the catalogue: " + e.Message); }
                foreach (var i in Food.All.Where(i => i.chops).OrderBy(i => i.name)) _items.Add(("food_bits~" + i.id, "chopped " + i.name, "chopped"));
                return _items;
            }
        }
        /// <summary>Everything there is to give and put down: the catalogue's things, chopped food, and the ships' (Console.World.cs).</summary>
        public static IEnumerable<(string id, string name, string cat)> AllItems => ShipItems.Concat(Items);
        static readonly Completer ItemWords = (a, t) => AllItems.Select(i => Short(i.id));

        /// <summary>The thing a word means: its id, or its name, or the only one that begins so.</summary>
        static string ItemOf(string word, out string why)
        {
            why = null; string w = (word ?? "").Trim().Trim('"').ToLowerInvariant(), spaced = w.Replace('_', ' '), under = w.Replace(' ', '_');
            string baseId = GunSpec.BaseId(under); var all = AllItems.ToList();
            foreach (var i in all) if (i.id == baseId) return under;
            foreach (var i in all) if (i.id == under || Short(i.id) == under) return i.id;
            foreach (var i in all) if (i.name.ToLowerInvariant() == spaced) return i.id;
            var begins = all.Where(i => Short(i.id).StartsWith(under) || i.name.ToLowerInvariant().StartsWith(spaced)).ToList();
            if (begins.Count == 1) return begins[0].id;
            var parts = spaced.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var has = begins.Count > 0 ? begins : all.Where(i => { string of = Short(i.id).Replace('_', ' ') + " " + i.name.ToLowerInvariant(); return parts.Length > 0 && parts.All(x => of.Contains(x)); }).ToList();
            if (has.Count == 1) return has[0].id;
            why = has.Count == 0 ? $"There is no thing called '{word}'. Type items and a word to look for one." : $"'{word}' could be: {List(has.Select(i => Short(i.id)), 14)}.";
            return null;
        }

        /// <summary>A thing's name from this word on (it may be several words), and the number after it.</summary>
        static string ThingWords(Call c, int from, out int n)
        {
            n = 1; int to = c.Count; if (to - from > 1 && c.Int(to - 1, out int k)) { n = Mathf.Clamp(k, 1, 20); to--; }
            return from < to ? string.Join(" ", c.args, from, to - from) : "";
        }

        // ------------------------------------------------------------------ places

        static Vector3? _spawn;

        /// <summary>The ground's height under a point (the land's own, or else the first thing under the sky there).</summary>
        static float GroundAt(float x, float z, float fallback)
        {
            float h = Ground.Height(new Vector2(-x, -z));
            if (!float.IsNaN(h)) return h;
            return Physics.Raycast(new Vector3(x, 900f, z), Vector3.down, out var hit, 2000f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : fallback;
        }

        /// <summary>Every place with a name: where the host first stood, the island's places, everything beyond it (Console.World.cs), every room of every house.</summary>
        public static List<(string name, string kind, Func<Vector3> at)> Places()
        {
            var l = new List<(string, string, Func<Vector3>)>();
            if (_spawn.HasValue) { var s = _spawn.Value; l.Add(("home", "where the host started", () => s)); }
            var town = Together.Town.Town.One;
            if (town != null && town.Plan != null)
                foreach (var p in town.Plan.places)
                {
                    var q = p;
                    Func<Vector3> at = () => { float x = -q.at.x, z = -q.at.y; return new Vector3(x, GroundAt(x, z, 0f) + 0.15f, z); };
                    l.Add((q.name, "place", at));
                    if (!string.IsNullOrEmpty(q.alias) && q.alias != q.name) l.Add((q.alias, "place", at));
                }
            foreach (var p in FarPlaces()) l.Add((p.name, p.kind, p.at));
            foreach (var r in HousePlan.Every)
            {
                if (r == null || string.IsNullOrEmpty(r.name) || r.kind == "locked") continue;
                var room = r;
                l.Add((room.FullName, "room", () => new Vector3(room.box.center.x, room.box.min.y + 0.08f, room.box.center.z)));
            }
            return l;
        }
        static readonly Completer PlaceWords = (a, t) => Places().Select(p => Tidy(p.name)).Concat(PlayerWords()).Concat(StreetNames());

        static bool PlaceOf(string word, out Vector3 at, out string name, out string why)
        {
            at = default; name = null; why = null;
            string w = Plain((word ?? "").Replace("\"", "")); if (w.Length == 0) { why = "Which place? Type places to see them."; return false; }
            var all = Places();
            var found = all.Where(p => Plain(p.name) == w).ToList();
            if (found.Count == 0) found = all.Where(p => Plain(p.name).StartsWith(w)).ToList();
            if (found.Count == 0 && w.Length >= 3) found = all.Where(p => Plain(p.name).Contains(w)).ToList();
            if (found.Count == 0) { why = $"There is no place called '{word}'. Type places to see them."; return false; }
            if (found.Select(p => p.name).Distinct().Count() > 1 && Plain(found[0].name) != w) { why = $"'{word}' could be: {List(found.Select(p => p.name).Distinct(), 12)}."; return false; }
            at = found[0].at(); name = found[0].name;
            return true;
        }

        /// <summary>Where to: three numbers (~ before one counts from where that player is now), a player, one of the street's people, a ship (then ship is set: aboard her), or a place by name.</summary>
        static bool Dest(Call c, int i, byte forWho, out Vector3 at, out float? yaw, out string name, out Together.Ships.Ship ship)
        {
            at = default; yaw = null; name = null; ship = null;
            if (i >= c.Count) { c.Fail("Where to? A player, a place (type places), or three numbers."); return false; }
            var body = BodyOf(forWho);
            if (c.Count - i >= 3 && Coord(c.args[i], body != null ? body.position.x : 0, out float x) && Coord(c.args[i + 1], body != null ? body.position.y : 0, out float y) && Coord(c.args[i + 2], body != null ? body.position.z : 0, out float z))
            {
                at = new Vector3(x, y, z); name = $"{x:0.#}, {y:0.#}, {z:0.#}";
                if (c.Count - i >= 4 && c.Float(i + 3, out float turn)) yaw = turn;
                return true;
            }
            string word = c.Rest(i);
            if (c.Count - i == 1)
            {
                var who = Targets(word, c.by);
                if (who.Count == 1)
                {
                    var t = BodyOf(who[0]);
                    if (t == null) { c.Fail($"{NameOf(who[0])} isn't anywhere yet."); return false; }
                    // beside them, looking at them
                    var side = who[0] == forWho ? Vector3.zero : t.forward * 0.9f;
                    at = t.position + side + Vector3.up * 0.05f; name = NameOf(who[0]); if (who[0] != forWho) ship = ShipAt(t.position);      // (they are aboard: onto the same deck)
                    if (who[0] != forWho) yaw = t.eulerAngles.y + 180f;
                    return true;
                }
            }
            string why = null; string plain = Plain(word);
            var hers = Together.Ships.ShipBook.All.FirstOrDefault(s => !string.IsNullOrEmpty(s.name) && Plain(s.name) == plain); if (hers == null && plain.StartsWith("#")) hers = ShipNamed(plain, out why);
            if (hers == null && (plain == "ship" || plain == "my ship")) hers = Together.Ships.ShipBook.Mine(NameOf(forWho)).FirstOrDefault();
            if (hers != null) { ship = Together.Ships.Ship.Of(hers.key); if (ship == null || hers.sunk) { ship = null; c.Fail($"{ShipName(hers)} is under water."); return false; } at = ship.ToWorld(DeckSpot(ship)); name = ShipName(hers); return true; }
            var person = Npc.Named(word);
            if (person == null && !PlaceOf(word, out _, out _, out _)) person = PersonNamed(word);
            if (person != null) { if (!person.Present) { c.Fail($"{person.Name} isn't anywhere to be found just now."); return false; } at = person.Position + person.transform.forward * 1.1f + Vector3.up * 0.1f; yaw = person.transform.eulerAngles.y + 180f; name = person.Name; return true; }
            if (PlaceOf(word, out at, out name, out why)) return true;
            c.Fail(why);
            return false;
        }

        static bool Coord(string s, float from, out float v)
        {
            v = 0; if (string.IsNullOrEmpty(s)) return false;
            bool rel = s[0] == '~'; if (rel) s = s.Substring(1);
            if (s.Length == 0) { v = from; return rel; }
            if (!float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float f) || float.IsNaN(f) || Mathf.Abs(f) > 20000f) return false;
            v = rel ? from + f : f;
            return true;
        }

        static void Send(byte who, Vector3 at, float? yaw, byte by, Together.Ships.Ship ship = null)
        {
            if (ship != null) { var on = new JObject { ["op"] = "board", ["k"] = ship.key }; if (who != by) on["say"] = "The host moved you."; Act(who, on); return; }
            var op = new JObject { ["op"] = "tp", ["x"] = at.x, ["y"] = at.y, ["z"] = at.z };
            if (yaw.HasValue) op["yaw"] = yaw.Value;
            if (who != by) op["say"] = "The host moved you.";
            Act(who, op);
        }

        /// <summary>The same, to a place: held there until there is something underfoot (a town far off isn't standing yet when they come).</summary>
        static void SendTo(byte who, Vector3 at, float? yaw, byte by)
        {
            var op = new JObject { ["op"] = "tp", ["x"] = at.x, ["y"] = at.y, ["z"] = at.z, ["land"] = true }; if (yaw.HasValue) op["yaw"] = yaw.Value; if (who != by) op["say"] = "The host moved you."; Act(who, op);
        }

        /// <summary>The spot a command is about: where whoever typed it is looking (the host, here), or the ground just in front of them.</summary>
        static Vector3 Spot(byte by, out float yaw)
        {
            var body = BodyOf(by); yaw = body != null ? body.eulerAngles.y : 0f;
            if (body == null) return Vector3.zero;
            var me = MyBody;
            if (by == Me && me != null && !me.aiDriven && me.LookingAt(out var hit, 40f)) return hit.point;
            var ahead = body.position + body.forward * 1.4f + Vector3.up * 1.2f;
            return Physics.Raycast(ahead, Vector3.down, out var floor, 6f, ~0, QueryTriggerInteraction.Ignore) ? floor.point : body.position + body.forward * 1.4f;
        }

        /// <summary>Puts a thing from the catalog down with its foot on this spot (as build mode would: Undo takes it away). Null: it can't be made.</summary>
        static Placed PutDown(string id, Vector3 spot, float yaw)
        {
            var st = new HouseLayout.State { key = HouseLayout.NewKey(), id = id, present = true, pos = spot, rot = Quaternion.Euler(0, yaw, 0) };
            HouseLayout.Do(st);
            if (!Placed.All.TryGetValue(st.key, out var p) || p == null) return null;
            var b = p.Bounds;
            var lift = new Vector3(spot.x - b.center.x, spot.y - b.min.y + 0.002f, spot.z - b.center.z);
            if (lift.sqrMagnitude > 1e-6f) { st.pos = p.transform.position + lift; HouseLayout.Apply(st, true); }
            return p;
        }

        // ------------------------------------------------------------------ what a player's own game does when told

        /// <summary>Whom nobody else sees, and the names the console has put over people's heads (every game keeps these).</summary>
        public static readonly HashSet<byte> Ghosts = new HashSet<byte>();
        public static readonly Dictionary<byte, string> Tags = new Dictionary<byte, string>();
        static readonly Dictionary<byte, List<Renderer>> _hidden = new Dictionary<byte, List<Renderer>>();
        static readonly List<Renderer> _namesOff = new List<Renderer>();
        /// <summary>Names over people's heads (the console's shared variable nametags).</summary>
        public static bool NamesShown = true;

        static void Obey(JObject h)
        {
            var me = MyBody; var net = Net;
            string op = (string)h["op"];
            switch (op)
            {
                case "tp":
                    if (me == null) break;
                    { var to = new Vector3((float)h["x"], (float)h["y"], (float)h["z"]); Ground.FirmNow(to); me.ConsoleWarp(to, (float?)h["yaw"]); if (h["land"] != null) HoldAt(to); else _hold = null; }
                    if (h["say"] != null && !NetGame.Headless) Toasts.Say("star", (string)h["say"], "console");
                    break;
                case "back":
                    if (me != null && me.ConsoleBack.HasValue) { var was = me.ConsoleBack.Value; Ground.FirmNow(was); me.ConsoleWarp(was); _hold = null; }
                    break;
                case "size":
                    if (me == null) break;
                    me.ConsoleSize = Mathf.Clamp((float?)h["s"] ?? 0f, 0f, 64f);
                    if (me.ConsoleSize > 0f && me.ConsoleSize < 0.1f) me.ConsoleSize = 0.1f;
                    break;
                case "sober": if (me != null) me.ConsoleSober(); break;
                case "grow": if (me != null) for (int i = 0; i < Mathf.Clamp((int?)h["n"] ?? 1, 1, FirstPersonController.MostMushrooms); i++) me.AteMushroom(); break;
                case "speed": if (me != null) me.ConsoleSpeed = Mathf.Clamp((float?)h["m"] ?? 1f, 0.05f, 40f); break;
                case "fly":
                    if (me == null) break;
                    me.ConsoleFly = (bool?)h["on"] ?? false; me.ConsoleNoclip = (bool?)h["clip"] ?? false;
                    if (h["v"] != null) me.ConsoleFlySpeed = Mathf.Clamp((float)h["v"], 0.5f, 400f);
                    break;
                case "flyspeed": if (me != null) me.ConsoleFlySpeed = Mathf.Clamp((float?)h["v"] ?? 12f, 0.5f, 400f); break;
                case "freeze": if (me != null) me.ConsoleFrozen = (bool?)h["on"] ?? false; break;
                case "stand": if (me != null && me.Seated) me.StandUp(); break;
                case "jump": if (me != null) me.JumpNow(); break;
                case "emote": if (net != null) net.Emote((string)h["e"]); break;
                case "wash": Mess.Wash(Me, true); break;
                case "color": PaintGuns.MyColour = (int?)h["c"] ?? 0; break;
                case "clearall": if (me != null) me.ConsoleClear(); break;
                case "toast":
                    if (NetGame.Headless) { Debug.Log("[Console] told: " + (string)h["t"]); break; }
                    if (!string.IsNullOrEmpty((string)h["h"])) Toasts.Tell("star", (string)h["h"], (string)h["t"], "console:" + (string)h["t"]);
                    else Toasts.Say("star", (string)h["t"], "console:" + (string)h["t"]);
                    break;
                case "leave":
                    _leave = (bool?)h["on"] ?? false;
                    if (!NetGame.Headless) Toasts.Say("star", _leave ? $"The host has given you the console: {Controls.Name("console")} opens it." : "The host has taken the console back.", "console");
                    break;
                case "var":
                {
                    var v = VarOf((string)h["n"]);
                    if (v != null && v.shared) { try { v.set((string)h["v"]); } catch { } }
                    break;
                }
                case "vars":
                    if (h["all"] is JObject all) foreach (var p in all.Properties()) { var v = VarOf(p.Name); if (v != null && v.shared) { try { v.set((string)p.Value); } catch { } } }
                    break;
                case "ghost":
                {
                    byte who = (byte)(int)h["p"];
                    if ((bool?)h["on"] ?? false) Ghosts.Add(who); else Ghosts.Remove(who);
                    ShowPeople();
                    break;
                }
                case "tag":
                {
                    byte who = (byte)(int)h["p"]; string t = (string)h["t"];
                    if (string.IsNullOrEmpty(t)) Tags.Remove(who); else Tags[who] = t.Length > 40 ? t.Substring(0, 40) : t;
                    ShowPeople();
                    break;
                }
                case "board": case "gift": ObeyWorld(op, h); break;
                case "result": Print((string)h["t"] ?? "", (Kind)Mathf.Clamp((int?)h["k"] ?? 0, 0, 3)); break;
            }
        }

        /// <summary>Twice a second, and whenever it changes: nobody sees a ghost, and names over heads are as the console has them.</summary>
        static void ShowPeople()
        {
            var net = Net; if (net == null) return;
            var me = MyBody;
            if (_spawn == null && me != null && Time.timeSinceLevelLoad > 1f) _spawn = me.transform.position;
            if (Ghosts.Count == 0 && Tags.Count == 0 && _hidden.Count == 0 && NamesShown && _namesOff.Count == 0 && _tagged.Count == 0) return;
            var seen = new HashSet<byte>();
            foreach (var p in net.Others)
            {
                if (p == null) continue;
                seen.Add(p.id);
                bool ghost = Ghosts.Contains(p.id);
                if (ghost)
                {
                    if (!_hidden.TryGetValue(p.id, out var l)) _hidden[p.id] = l = new List<Renderer>();
                    foreach (var r in p.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; l.Add(r); }
                }
                else if (_hidden.TryGetValue(p.id, out var was))
                {
                    foreach (var r in was) if (r != null) r.enabled = true;
                    _hidden.Remove(p.id);
                }
                var label = p.transform.Find("Name");
                if (label == null) continue;
                var words = label.GetComponent<TextMesh>();
                if (words != null)
                {
                    if (Tags.TryGetValue(p.id, out var tag)) { if (words.text != tag) words.text = tag; _tagged.Add(p.id); }
                    else if (_tagged.Remove(p.id)) words.text = p.playerName;
                }
                var lr = label.GetComponent<Renderer>();
                if (lr != null && !ghost)
                {
                    if (!NamesShown && lr.enabled) { lr.enabled = false; _namesOff.Add(lr); }
                    else if (NamesShown && _namesOff.Contains(lr)) lr.enabled = true;
                }
            }
            if (NamesShown && _namesOff.Count > 0) _namesOff.Clear();
            foreach (var gone in _hidden.Keys.Where(k => !seen.Contains(k)).ToList()) _hidden.Remove(gone);
        }
        static readonly HashSet<byte> _tagged = new HashSet<byte>();

        // ------------------------------------------------------------------ a picture of the screen

        static class Shot
        {
            public static bool pending; static int _frame; static string _path;
            public static void Take() { if (pending) return; pending = true; _frame = 0; }
            public static void Step()
            {
                _frame++;
                if (_frame == 1) ConsoleView.Hidden = true;
                else if (_frame == 3)
                {
                    try
                    {
                        string dir = Path.Combine(Application.persistentDataPath, "screenshots"); Directory.CreateDirectory(dir);
                        _path = Path.Combine(dir, "together_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".png");
                        ScreenCapture.CaptureScreenshot(_path);
                    }
                    catch (Exception e) { _path = null; Print("The picture couldn't be kept: " + e.Message, Kind.Wrong); }
                }
                else if (_frame >= 6)
                {
                    ConsoleView.Hidden = false; pending = false;
                    if (_path != null) Print("Kept as " + _path);
                }
            }
        }

        // ------------------------------------------------------------------ the heads-up display off and on

        static readonly List<Canvas> _hudOff = new List<Canvas>();
        public static bool HudShown { get; private set; } = true;
        /// <summary>What is never put away with the heads-up display: the cinematic camera's own black bars.</summary>
        public static readonly HashSet<Canvas> HudKeeps = new HashSet<Canvas>();
        /// <summary>menusStay: a menu or the loading screen that is up is left up (the cinematic camera asks again and
        /// again while it is on, to put away what has come up since: never one of those).</summary>
        public static void ShowHud(bool on, bool menusStay = false)
        {
            HudShown = on;
            if (on) { foreach (var c in _hudOff) if (c != null) c.enabled = true; _hudOff.Clear(); return; }
            foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay || !c.enabled || c == ConsoleView.Canvas || HudKeeps.Contains(c)) continue;
                if (menusStay && (c.GetComponentInParent<Together.UI.MainMenu>() != null || c.GetComponentInParent<Together.UI.LoadingScreen>() != null)) continue;
                c.enabled = false; _hudOff.Add(c);
            }
        }

        // ------------------------------------------------------------------ the commands

        static int _removeAsked; static string _removeKey; static float _removeAt;
        static bool _quitAsked; static float _quitAt;
        static readonly Dictionary<string, (float reach, float loud)> _voice0 = new Dictionary<string, (float, float)>();
        static float _callReach = 1f, _callLoud = 1f;

        static void Voices()
        {
            foreach (var v in Calls.All)
            {
                if (!_voice0.TryGetValue(v.name, out var was)) _voice0[v.name] = was = (v.reach, v.loud);
                v.reach = was.reach * _callReach; v.loud = Mathf.Clamp01(was.loud * _callLoud);
            }
        }

        static void Builtins()
        {
            // ============================================================== the console itself
            _group = "The console itself";
            Register("help", "help [command or word]", "Every command, or how one is used, or the commands that have to do with a word.", c =>
            {
                if (c.Count == 0)
                {
                    foreach (var g in _commands.Select(x => x.group).Distinct())
                    {
                        c.Say(g + ":");
                        c.Say("  " + string.Join("  ", _commands.Where(x => x.group == g).Select(x => x.name).OrderBy(x => x)));
                    }
                    c.Say("help and a command's name says how it is used. Tab finishes a word; Up and Down bring lines back.");
                    return;
                }
                var cmd = Find(c.Arg(0));
                if (cmd != null)
                {
                    c.Say(cmd.usage); c.Say("  " + cmd.help);
                    if (cmd.aliases.Length > 0) c.Say("  Also: " + string.Join(", ", cmd.aliases));
                    if (cmd.owner) c.Say("  Only the host themselves.");
                    else if (cmd.where == Where.Here) c.Say("  Works on your own computer.");
                    return;
                }
                var v = VarOf(c.Arg(0));
                if (v != null) { c.Say($"{v.name} = {v.get()} (at first {v.def}){(v.shared ? ", shared" : "")}"); c.Say("  " + v.help); return; }
                string w = c.Rest(0).ToLowerInvariant();
                var found = _commands.Where(x => x.name.Contains(w) || x.help.ToLowerInvariant().Contains(w) || x.usage.ToLowerInvariant().Contains(w)).ToList();
                if (found.Count == 0) { c.Fail($"Nothing about '{c.Rest(0)}'."); return; }
                foreach (var x in found.Take(20)) c.Say($"{x.usage}: {x.help}");
            }, Where.Here, (a, t) => Commands.Select(x => x.name).Concat(_vars.Keys)).Also("?");
            Register("clear", "clear", "Wipes what the console has said.", c => { Lines.Clear(); Printed++; }, Where.Here, NoWords).Also("cls");
            Register("echo", "echo words", "Says the words back (for files of commands).", c => c.Say(c.Rest(0)), Where.Here, NoWords);
            Register("history", "history [how many]", "The lines typed before, the newest last.", c =>
            {
                int n = c.Int(0, out int k) ? Mathf.Clamp(k, 1, 200) : 30;
                foreach (var l in History.Skip(Mathf.Max(0, History.Count - n))) c.Say("  " + l);
            }, Where.Here, NoWords);
            Register("version", "version", "Which game this is.", c => c.Say($"Together {Application.version}, Unity {Application.unityVersion}, {Application.platform}."), Where.Here, NoWords);
            Register("folder", "folder", "Where on this computer the console's files are (history, keys, files for exec).", c => c.Say(Folder), Where.Here, NoWords);
            Register("wait", "wait seconds", "The rest of the line, or of a file of commands, waits this long.", c => { if (!c.Need(1)) return; if (!c.Float(0, out float s) || s < 0) { c.Fail("How many seconds?"); return; } WaitFor(s); }, Where.Here, NoWords);
            Register("repeat", "repeat times command", "Does a command several times (up to 1000).", c =>
            {
                if (!c.Need(2)) return;
                if (!c.Int(0, out int n) || n < 1 || n > 1000) { c.Fail("How many times? 1 to 1000."); return; }
                string line = After(c.line, 2);
                for (int i = 0; i < n; i++) Run(line, c.by);
            }, Where.Here);
            Register("exec", "exec file", "Runs a file of commands, one to a line, from the console's folder (lines that begin with # are notes).", c =>
            {
                if (!c.Need(1)) return;
                string name = c.Arg(0);
                if (name.Any(ch => !(char.IsLetterOrDigit(ch) || ch == '_' || ch == '-' || ch == '.')) || name.Contains("..")) { c.Fail("A file's name is letters, numbers, - and _ only."); return; }
                string path = Path.Combine(Folder, name);
                if (!File.Exists(path)) path = Path.Combine(Folder, name + ".txt");
                if (!File.Exists(path)) { c.Fail($"There is no file {name} or {name}.txt in {Folder}."); return; }
                int n = 0;
                foreach (var raw in File.ReadAllLines(path))
                {
                    string l = raw.Trim();
                    if (l.Length == 0 || l.StartsWith("#") || l.StartsWith("//")) continue;
                    Run(l, c.by); n++;
                }
                c.Say($"{Path.GetFileName(path)}: {n} lines.");
            }, Where.Here, NoWords);
            Register("bind", "bind key command", "That key types the command for you from now on (bind f6 tp me home). Kept on this computer.", c =>
            {
                if (!c.Need(2)) return;
                string key = c.Arg(0).ToLowerInvariant();
                if (ConsoleView.KeyOf(key) == null) { c.Fail($"There is no key '{key}'. Try a letter, a number, f1 to f12, or a name like comma, home, numpad5."); return; }
                string line = After(c.line, 2);
                Binds[key] = line; SaveKeys();
                c.Say($"{key} now types: {line}");
            }, Where.Here, Then((a, t) => new[] { "f6", "f7", "f8", "f9", "f11", "f12" }, (a, t) => Commands.Select(x => x.name)));
            Register("unbind", "unbind key", "Takes a command off a key (unbind all: off every key).", c =>
            {
                if (!c.Need(1)) return;
                string key = c.Arg(0).ToLowerInvariant();
                if (key == "all") { Binds.Clear(); SaveKeys(); c.Say("No key types anything now."); return; }
                if (Binds.Remove(key)) { SaveKeys(); c.Say($"{key} types nothing now."); } else c.Fail($"{key} had no command on it.");
            }, Where.Here, (a, t) => Binds.Keys.Concat(new[] { "all" }));
            Register("binds", "binds", "The keys that type commands.", c => { if (Binds.Count == 0) c.Say("No key types a command. bind and a key and a line makes one."); foreach (var kv in Binds.OrderBy(k => k.Key)) c.Say($"  {kv.Key}: {kv.Value}"); }, Where.Here, NoWords);
            Register("alias", "alias name command", "A command of your own: its name types the line. Kept on this computer.", c =>
            {
                if (!c.Need(2)) return;
                string name = c.Arg(0).ToLowerInvariant();
                if (Find(name) != null || VarOf(name) != null) { c.Fail($"{name} is already a command or a variable."); return; }
                if (name.Any(ch => !(char.IsLetterOrDigit(ch) || ch == '_' || ch == '-'))) { c.Fail("A name is letters, numbers, - and _ only."); return; }
                string line = After(c.line, 2);
                Aliases[name] = line; SaveKeys();
                c.Say($"{name} now means: {line}");
            }, Where.Here, NoWords);
            Register("unalias", "unalias name", "Forgets a command of your own.", c => { if (!c.Need(1)) return; if (Aliases.Remove(c.Arg(0).ToLowerInvariant())) { SaveKeys(); c.Say("Forgotten."); } else c.Fail("There was none of that name."); }, Where.Here, (a, t) => Aliases.Keys);
            Register("aliases", "aliases", "Your own commands.", c => { if (Aliases.Count == 0) c.Say("None yet. alias and a name and a line makes one."); foreach (var kv in Aliases.OrderBy(k => k.Key)) c.Say($"  {kv.Key}: {kv.Value}"); }, Where.Here, NoWords);
            Register("find", "find word", "Commands, variables, things, places and people with that word in them.", c =>
            {
                if (!c.Need(1)) return;
                string w = c.Rest(0).ToLowerInvariant(); int n = 0;
                void Show(string what, IEnumerable<string> l) { var f = l.Where(x => x.ToLowerInvariant().Contains(w)).ToList(); if (f.Count > 0) { n += f.Count; c.Say($"{what}: {List(f, 30)}"); } }
                Show("Commands", _commands.Select(x => x.name)); Show("Variables", _vars.Keys); Show("Things", AllItems.Select(i => Short(i.id))); Show("Places", Places().Select(p => p.name)); Show("People", People().Select(p => p.name).Concat(Npc.All.Where(q => q != null && q.who != null).Select(q => q.Name))); Show("Animals", Species.All.Select(s => s.id));
                if (n == 0) c.Fail($"Nothing with '{c.Rest(0)}' in it.");
            }, Where.Here, NoWords);

            // ============================================================== variables
            _group = "Variables";
            var set = Register("set", "set variable value", "Changes one of the game's numbers. A shared one changes for everyone in the room.", c =>
            {
                if (!c.Need(2)) return;
                var v = VarOf(c.Arg(0));
                if (v == null) { c.Fail($"There is no variable '{c.Arg(0)}'. Type vars to see them all."); return; }
                if (!Shared(c, v)) return;
                string no = SetVar(v.name, c.Rest(1));
                if (no != null) c.Fail(no); else c.Say($"{v.name} = {v.get()}{(v.shared ? " (for everyone)" : "")}");
            }, Where.Here, Then((a, t) => _vars.Keys, (a, t) => VarOf(t) != null ? new string[0] : new[] { "on", "off" }));
            set.where = Where.Here; _both.Add(set);
            Register("get", "get variable", "What one of the game's numbers is now.", c =>
            {
                if (!c.Need(1)) return;
                var v = VarOf(c.Arg(0));
                if (v == null) { c.Fail($"There is no variable '{c.Arg(0)}'."); return; }
                c.Say($"{v.name} = {v.get()}{(v.Changed ? $" (at first {v.def})" : "")}{(v.shared ? ", shared" : "")}: {v.help}");
            }, Where.Here, (a, t) => _vars.Keys);
            _both.Add(Register("reset", "reset variable", "Puts one of the game's numbers back as it was (reset all: every one of them).", c =>
            {
                if (!c.Need(1)) return;
                if (c.Arg(0).ToLowerInvariant() == "all")
                {
                    int n = 0;
                    foreach (var x in Vars.ToList()) { if (!x.Changed) continue; if (x.shared && !Hosting) continue; if (c.by != Me && !x.shared) continue; if (SetVar(x.name, x.def) == null) n++; }
                    c.Say($"{n} put back.");
                    return;
                }
                var v = VarOf(c.Arg(0));
                if (v == null) { c.Fail($"There is no variable '{c.Arg(0)}'."); return; }
                if (!Shared(c, v)) return;
                string no = SetVar(v.name, v.def);
                if (no != null) c.Fail(no); else c.Say($"{v.name} = {v.get()}");
            }, Where.Here, (a, t) => _vars.Keys.Concat(new[] { "all" })));
            _both.Add(Register("toggle", "toggle variable", "Turns an on-or-off variable the other way.", c =>
            {
                if (!c.Need(1)) return;
                var v = VarOf(c.Arg(0));
                if (v == null || !v.flag) { c.Fail($"'{c.Arg(0)}' isn't a variable that is on or off."); return; }
                if (!Shared(c, v)) return;
                SetVar(v.name, v.get() == "on" ? "off" : "on"); c.Say($"{v.name} = {v.get()}");
            }, Where.Here, (a, t) => _vars.Values.Where(v => v.flag).Select(v => v.name)));
            Register("vars", "vars [word]", "The game's numbers that can be changed, what each is now, and what it does.", c =>
            {
                string w = c.Rest(0).ToLowerInvariant(); int n = 0;
                foreach (var g in Vars.Select(v => v.group).Distinct())
                {
                    var l = Vars.Where(v => v.group == g && (w == "" || v.name.Contains(w) || v.help.ToLowerInvariant().Contains(w))).ToList();
                    if (l.Count == 0) continue;
                    c.Say(g + ":");
                    foreach (var v in l) { n++; c.Say($"  {v.name} = {v.get()}{(v.Changed ? $" (at first {v.def})" : "")}{(v.shared ? "  shared" : "")}  {v.help}"); }
                }
                if (n == 0) c.Fail($"No variable has '{c.Rest(0)}' in it.");
            }, Where.Here, NoWords);

            // ============================================================== people
            _group = "People in the room";
            Register("players", "players", "Who is here, and where each is.", c =>
            {
                foreach (var (id, name) in People())
                {
                    var t = BodyOf(id);
                    string where = t != null ? Whereabouts(t.position) : "not here yet";
                    string tags = (id == 0 ? " (host)" : "") + (IsCompanion(name) ? " (companion)" : "") + (_ops.Contains(id) ? " (has the console)" : "") + (Net != null && Net.IsMuted(id) ? " (muted)" : "") + (Ghosts.Contains(id) ? " (unseen)" : "");
                    c.Say($"  #{id} {name}{tags}: {where}{(t != null ? $" at {t.position.x:0}, {t.position.y:0}, {t.position.z:0}" : "")}");
                }
            }, Where.Host, NoWords).Also("list", "who");
            Register("where", "where [who]", "Where somebody is (one of the street's people, too): the room, the ship, the town or the country, the place nearest to it, and the three numbers tp takes.", c =>
            {
                if (c.Count > 0 && Targets(c.Rest(0), c.by).Count == 0 && PersonNamed(c.Rest(0)) is Npc p) { c.Say($"{p.Name}: {(p.Here ? p.WhereNow.Replace("your ", "their ") : "has no body yet")}.{(p.Present ? $" At {p.Position.x:0.0} {p.Position.y:0.0} {p.Position.z:0.0}." : "")}"); return; }
                foreach (var id in c.Who(0))
                {
                    var t = BodyOf(id);
                    if (t == null) { c.Say($"{NameOf(id)} isn't anywhere yet."); continue; }
                    c.Say($"{NameOf(id)}: {Whereabouts(t.position, true)}. At {t.position.x:0.0} {t.position.y:0.0} {t.position.z:0.0}, facing {Mathf.Repeat(t.eulerAngles.y, 360f):0}.");
                }
            }, Where.Host, Players).Also("pos", "whereis");
            Register("room", "room", "The room that is open: its invite code, who hosts, how many are in.", c =>
            {
                var n = Net;
                if (n == null || !n.InRoom) { c.Say("No room is open: you are playing alone. " + (n != null ? n.Status : "")); return; }
                c.Say($"Room {n.InviteCode}, hosted by {(n.IsHost ? n.playerName : n.HostName)}, {People().Count} of {RelayProtocol.MaxPlayers} in. Relay: {n.relayAddress}:{n.relayPort}.");
            }, Where.Host, NoWords);
            Register("say", "say words", "Says a line in the chat, as you.", c => { if (!c.Need(1)) return; var n = Net; if (n != null) n.SpeakAloud(c.Rest(0)); }, Where.Here, NoWords);
            Register("tell", "tell who words", "A line on somebody's screen, from you.", c =>
            {
                if (!c.Need(2)) return;
                var who = c.Who(0, false); if (who.Count == 0) return;
                foreach (var id in who) Toast(id, c.Rest(1), "From " + NameOf(c.by));
                c.Say($"Told {Names(who)}.");
            }, Where.Host, Players);
            Register("announce", "announce words", "A line on everybody's screen.", c =>
            {
                if (!c.Need(1)) return;
                foreach (var (id, _) in People()) Toast(id, c.Rest(0), "From the host");
            }, Where.Host, NoWords).Also("broadcast");
            Register("kick", "kick who", "Sends somebody out of the room. They can come back in.", c =>
            {
                if (!c.Need(1)) return; var n = Net; if (n == null || !n.IsHost) { c.Fail("There is no room open to send anyone out of."); return; }
                foreach (var id in c.Who(0, false)) c.Say(id == Me ? "That is you." : n.Kick(id, false) ? $"{NameOf(id)} was sent out." : $"{NameOf(id)} couldn't be sent out.");
            }, Where.Host, Players).Owner();
            Register("ban", "ban who", "Sends somebody out and keeps their computer out while this room is open.", c =>
            {
                if (!c.Need(1)) return; var n = Net; if (n == null || !n.IsHost) { c.Fail("There is no room open."); return; }
                foreach (var id in c.Who(0, false)) c.Say(id == Me ? "That is you." : n.Kick(id, true) ? $"{NameOf(id)} is banned from this room." : $"{NameOf(id)} couldn't be banned.");
            }, Where.Host, Players).Owner();
            Register("unban", "unban name", "Lets a banned computer back in, by the name it was banned under.", c =>
            {
                if (!c.Need(1)) return; var n = Net; if (n == null) return;
                if (!n.Banned.Any(b => string.Equals(b, c.Rest(0), StringComparison.OrdinalIgnoreCase))) { c.Fail($"Nobody called {c.Rest(0)} is banned. Banned: {(n.Banned.Any() ? List(n.Banned) : "nobody")}."); return; }
                n.Unban(c.Rest(0)); c.Say($"{c.Rest(0)} may come back.");
            }, Where.Host, (a, t) => Net != null ? Net.Banned : Enumerable.Empty<string>()).Owner();
            Register("banned", "banned", "Who is banned from this room.", c => { var n = Net; c.Say(n != null && n.Banned.Any() ? List(n.Banned) : "Nobody is banned."); }, Where.Host, NoWords);
            Register("mute", "mute who", "Nobody hears their voice or reads what they type, until unmute.", c =>
            {
                if (!c.Need(1)) return; var n = Net; if (n == null || !n.IsHost) { c.Fail("There is no room open."); return; }
                foreach (var id in c.Who(0, false)) c.Say(id == Me ? "That is you." : n.Mute(id, true) ? $"{NameOf(id)} is muted." : $"{NameOf(id)} was muted already, or can't be.");
            }, Where.Host, Players).Owner();
            Register("unmute", "unmute who", "Lets a muted person be heard again.", c =>
            {
                if (!c.Need(1)) return; var n = Net; if (n == null || !n.IsHost) { c.Fail("There is no room open."); return; }
                foreach (var id in c.Who(0, false)) c.Say(n.Mute(id, false) ? $"{NameOf(id)} can be heard again." : $"{NameOf(id)} wasn't muted.");
            }, Where.Host, Players).Owner();
            Register("op", "op who", "Gives a guest leave to use the console (what they type is done by your game, as them).", c =>
            {
                if (!c.Need(1)) return; var n = Net; if (n == null || !n.IsHost) { c.Fail("There is no room open."); return; }
                foreach (var id in c.Who(0, false))
                {
                    if (id == Me) { c.Say("You are the host: it is yours already."); continue; }
                    if (IsCompanion(NameOf(id))) { c.Say($"{NameOf(id)} is a companion: she has no keyboard."); continue; }
                    _ops.Add(id); Act(id, new JObject { ["op"] = "leave", ["on"] = true }); c.Say($"{NameOf(id)} has the console now. deop takes it back.");
                }
            }, Where.Host, Players).Owner();
            Register("deop", "deop who", "Takes the console back from a guest.", c =>
            {
                if (!c.Need(1)) return;
                foreach (var id in c.Who(0, false)) { if (_ops.Remove(id)) { Act(id, new JObject { ["op"] = "leave", ["on"] = false }); c.Say($"{NameOf(id)} has it no longer."); } else c.Say($"{NameOf(id)} didn't have it."); }
            }, Where.Host, Players).Owner();
            Register("ops", "ops", "Which guests have the console.", c => c.Say(_ops.Count == 0 ? "Only you." : Names(_ops)), Where.Host, NoWords);
            Register("as", "as who command", "Does a command as if that player had typed it (their me is them).", c =>
            {
                if (!c.Need(2)) return;
                var who = c.Who(0, false); if (who.Count == 0) return;
                string line = After(c.line, 2);
                var cmd = Find(Tokens(line).FirstOrDefault() ?? "");
                if (cmd != null && (cmd.owner || cmd.where == Where.Here && !_both.Contains(cmd))) { c.Fail($"{cmd.name} can't be done as somebody else."); return; }
                _asCaller = c.by;
                try { foreach (var id in who) foreach (var part in SplitCommands(line)) Execute(part, id); }
                finally { _asCaller = null; }
            }, Where.Host).Owner();
            Register("companion", "companion invite|stop|list [1 to 3]", "Brings a companion in (opening a room if none is open), sends one home, or says who they are.", c =>
            {
                var n = Net; if (n == null) return;
                string what = (c.Arg(0) ?? "list").ToLowerInvariant();
                int slot = c.Int(1, out int k) ? Mathf.Clamp(k, 1, Together.AI.AiSpawner.Slots) - 1 : 0;
                if (what == "invite") { n.InviteAi(slot); c.Say($"Asking {Together.AI.AiSpawner.Slot(slot).name} in."); }
                else if (what == "stop") { Together.AI.AiSpawner.Stop(c.Count > 1 ? slot : -1); c.Say(c.Count > 1 ? "Sent home." : "All sent home."); }
                else c.Say("Companions: " + List(Together.AI.AiSpawner.Names()) + $". {Together.AI.AiSpawner.RunningCount} here now.");
            }, Where.Host, Words("invite", "stop", "list")).Owner();

            // ============================================================== getting about
            _group = "Moving people";
            Register("tp", "tp [who] where", "Puts somebody (you, if nobody is named) somewhere: beside a player or one of the street's people, at a place (tp Hollin; type places), aboard a ship (by its name, or tp my ship), or at three numbers, where ~ before one counts from where they are (tp me ~ ~10 ~).", c =>
            {
                if (!c.Need(1)) return;
                // one word, or a place of several words: me, to there. Else the first word is who.
                List<byte> who; int from;
                bool numbers = c.Count >= 3 && Coord(c.args[0], 0, out _) && Coord(c.args[1], 0, out _) && Coord(c.args[2], 0, out _);
                if (c.Count == 1 || numbers || (Targets(c.args[0], c.by).Count == 0)) { who = new List<byte> { c.by }; from = 0; }
                else { who = c.Who(0, false); from = 1; if (who.Count == 0) return; }
                int n = 0; string name = null;
                foreach (var id in who)
                {
                    if (!Dest(c, from, id, out var at, out var yaw, out name, out var ship)) return;
                    if (who.Count > 1) at += Quaternion.Euler(0, n * 137.5f, 0) * Vector3.forward * (0.5f * Mathf.Sqrt(n));      // (not all on one spot)
                    if (ship == null && !(c.Count - from >= 3 && Coord(c.args[from], 0, out _))) SendTo(id, at, yaw, c.by); else Send(id, at, yaw, c.by, ship); n++;
                }
                c.Say($"{Names(who)} to {name}.{(SeaTown.There && Plain(name) == Plain(SeaTown.Name) ? " It is under the sea: without the red cap from the Bell you have breath for half a minute." : "")}");
            }, Where.Host, PlaceWords).Also("teleport", "goto");
            Register("bring", "bring who", "Brings somebody to you.", c =>
            {
                if (!c.Need(1)) return;
                var me = BodyOf(c.by); if (me == null) return;
                var who = c.Who(0, false); int n = 0;
                foreach (var id in who)
                {
                    if (id == c.by) continue;
                    var at = me.position + Quaternion.Euler(0, me.eulerAngles.y + (n % 2 == 0 ? 25 : -25) * (1 + n / 2), 0) * Vector3.forward * 1.2f + Vector3.up * 0.05f;
                    Send(id, at, me.eulerAngles.y + 180f, c.by); n++;
                }
                c.Say(n == 0 ? "Nobody to bring." : $"Brought {Names(who.Where(i => i != c.by))}.");
            }, Where.Host, Players).Also("tphere", "summon");
            Register("back", "back [who]", "Back to where they were before the console last moved them.", c => { var who = c.Who(0); foreach (var id in who) Act(id, Op("back")); if (who.Count > 0) c.Say($"{Names(who)} back."); }, Where.Host, Players);
            Register("home", "home [who]", "To where the host started.", c =>
            {
                if (_spawn == null) { c.Fail("Nobody has started anywhere yet."); return; }
                var who = c.Who(0); foreach (var id in who) Send(id, _spawn.Value, null, c.by); if (who.Count > 0) c.Say($"{Names(who)} home.");
            }, Where.Host, Players);
            Register("up", "up meters [who]", "Straight up by so many meters (down, with a minus).", c =>
            {
                if (!c.Need(1)) return; if (!c.Float(0, out float m)) { c.Fail("How many meters?"); return; }
                foreach (var id in c.Who(1)) { var t = BodyOf(id); if (t != null) Send(id, t.position + Vector3.up * m, null, c.by); }
            }, Where.Host, Then(NoWords, Players));
            Register("top", "top [who]", "Up onto whatever is highest over their head: a roof, a tree, the top of a tower.", c =>
            {
                foreach (var id in c.Who(0))
                {
                    var t = BodyOf(id); if (t == null) continue;
                    if (Physics.Raycast(new Vector3(t.position.x, t.position.y + 900f, t.position.z), Vector3.down, out var hit, 2000f, ~0, QueryTriggerInteraction.Ignore) && hit.point.y > t.position.y + 0.5f) { Send(id, hit.point + Vector3.up * 0.1f, null, c.by); c.Say($"{NameOf(id)} is {Units.Length(hit.point.y - t.position.y)} higher."); }
                    else c.Say($"Nothing is over {NameOf(id)}.");
                }
            }, Where.Host, Players);
            Register("places", "places [word]", "Every place tp knows by name, by kind: the isles, towns, harbors, stations, countries, mountains, shrines and ships, the first island's places, and every room. With a word: the ones with it in their name or of that kind.", c =>
            {
                string w = c.Rest(0).ToLowerInvariant();
                var all = Places().Where(p => w == "" || p.name.ToLowerInvariant().Contains(w) || p.kind == w || p.kind + "s" == w).ToList();
                if (all.Count == 0) { c.Fail($"No place has '{c.Rest(0)}' in its name."); return; }
                foreach (var g in all.GroupBy(p => p.kind)) c.Say($"{char.ToUpperInvariant(g.Key[0]) + g.Key.Substring(1)}: {List(g.Select(p => p.name).Distinct(), 80)}");
            }, Where.Host, NoWords).Also("rooms");
            Register("size", "size who times", "How big somebody is: 2 is twice their own size, 0.5 half; from 0.1 to 64. size who 1 (or off) is their own size again.", c =>
            {
                if (!c.Need(1)) return;
                // "size 3" is me
                List<byte> who; int at;
                if (c.Count == 1) { who = new List<byte> { c.by }; at = 0; } else { who = c.Who(0, false); at = 1; if (who.Count == 0) return; }
                string a = c.Arg(at).ToLowerInvariant(); float s;
                if (a == "off" || a == "own" || a == "normal") s = 0;
                else if (!c.Float(at, out s) || s < 0.1f || s > 64f) { c.Fail("How many times their own size? From 0.1 to 64."); return; }
                if (Mathf.Abs(s - 1f) < 0.001f) s = 0;
                foreach (var id in who) Act(id, new JObject { ["op"] = "size", ["s"] = s });
                c.Say(s == 0 ? $"{Names(who)}: their own size." : $"{Names(who)}: {Num(s)} times their size.");
            }, Where.Host, Then(Players, Words("0.25", "0.5", "2", "4", "10", "off"))).Also("scale");
            Register("grow", "grow [who] [how many]", "As if they had eaten moonring mushrooms: one makes them four times their size for half a minute, each more doubles it.", c =>
            {
                var who = c.Who(0); int n = c.Int(1, out int k) ? Mathf.Clamp(k, 1, FirstPersonController.MostMushrooms) : 1;
                foreach (var id in who) Act(id, new JObject { ["op"] = "grow", ["n"] = n });
                if (who.Count > 0) c.Say($"{Names(who)}: {n} mushroom{(n == 1 ? "" : "s")}.");
            }, Where.Host, Players);
            Register("sober", "sober [who]", "Mushrooms out of them, and their own size again at once.", c => { var who = c.Who(0); foreach (var id in who) Act(id, Op("sober")); if (who.Count > 0) c.Say($"{Names(who)}: their own size."); }, Where.Host, Players);
            Register("speed", "speed who times", "How fast somebody walks and runs: 2 is twice as fast. speed who 1 is as usual.", c =>
            {
                if (!c.Need(1)) return;
                List<byte> who; int at;
                if (c.Count == 1) { who = new List<byte> { c.by }; at = 0; } else { who = c.Who(0, false); at = 1; if (who.Count == 0) return; }
                if (!c.Float(at, out float m) || m < 0.05f || m > 40f) { c.Fail("How many times as fast? From 0.05 to 40."); return; }
                foreach (var id in who) Act(id, new JObject { ["op"] = "speed", ["m"] = m });
                c.Say($"{Names(who)}: {Num(m)} times as fast.");
            }, Where.Host, Then(Players, Words("0.5", "1", "2", "5")));
            Register("fly", "fly [who] [on|off]", "Flying as a builder flies: no falling, the walking keys go where you look, Jump goes up and Swim down goes down, Run is three times as fast.", c =>
            {
                var (who, on) = Switch(c, id => false);
                foreach (var id in who) { Act(id, new JObject { ["op"] = "fly", ["on"] = on, ["clip"] = false }); _set[(id, "noclip")] = false; }
                if (who.Count > 0) c.Say($"{Names(who)}: flying {(on ? "on" : "off")}.");
            }, Where.Host, Then(Players, OnOffWords));
            Register("noclip", "noclip [who] [on|off]", "Flying through walls, floors and the ground as well.", c =>
            {
                var (who, on) = Switch(c, id => false);
                foreach (var id in who) { Act(id, new JObject { ["op"] = "fly", ["on"] = on, ["clip"] = on }); _set[(id, "fly")] = on; }
                if (who.Count > 0) c.Say($"{Names(who)}: through walls {(on ? "on" : "off")}.");
            }, Where.Host, Then(Players, OnOffWords)).Also("ghostwalk");
            Register("flyspeed", "flyspeed who meters-a-second", "How fast fly and noclip go (12 at first; Run triples it).", c =>
            {
                if (!c.Need(1)) return;
                List<byte> who; int at;
                if (c.Count == 1) { who = new List<byte> { c.by }; at = 0; } else { who = c.Who(0, false); at = 1; if (who.Count == 0) return; }
                if (!c.Float(at, out float v) || v < 0.5f || v > 400f) { c.Fail("How many meters a second? From 0.5 to 400."); return; }
                foreach (var id in who) Act(id, new JObject { ["op"] = "flyspeed", ["v"] = v });
                c.Say($"{Names(who)}: flying at {Units.Speed(v)}.");
            }, Where.Host, Then(Players, Words("6", "12", "30", "100")));
            Register("claude", "claude [path to a .vrm] [path to a voice recording]", "Claude, who built this place with you, moves into the big house as one of your people (People screen: change anything about them there). With a .vrm file: that becomes their body. With a recording after it, or alone: that becomes their voice.", c =>
            {
                string all = c.Rest(0).Replace("\"", " ").Trim(), file = all, voice = ""; int cut = all.IndexOf(".vrm", StringComparison.OrdinalIgnoreCase); // either file or both, body first, quoted or not: the body's path ends at ".vrm"
                if (cut >= 0) { file = all.Substring(0, cut + 4).Trim(); voice = all.Substring(cut + 4).Trim(); } else if (all.Length > 0) { file = ""; voice = all; }
                if (voice.Length > 0 && !System.IO.File.Exists(voice)) { c.Fail("There is no file at " + voice + "."); return; }
                if (file.Length > 0 && !System.IO.File.Exists(file)) { c.Fail("There is no file at " + file + "."); return; }
                bool was = Together.Build.NpcDoc.All.Any(x => x.was == "claude");
                var p = Together.Build.NpcDoc.MoveClaudeIn(file.Length > 0 ? file : null, voice.Length > 0 ? voice : null);
                if (p == null) { c.Fail("Claude can't move in: the street is full, or this isn't your own game."); return; }
                c.Say(string.IsNullOrWhiteSpace(p.avatar) ? p.name + " is on your list of people, but has no body yet: give them a .vrm (claude \"file\", or the People screen)."
                    : (was ? p.name + " is already living in the big house." : p.name + " has moved into the big house.") + (Together.AI.AiAgent.ApiKey() == null ? " They need your API key to think (Menu, World settings, AI companions, Her mind)." : ""));
            }, Where.Host);
            Register("freeze", "freeze who", "Holds somebody where they are: they can look about, and that is all. unfreeze lets them go.", c =>
            {
                if (!c.Need(1)) return;
                var who = c.Who(0, false);
                foreach (var id in who) { Act(id, new JObject { ["op"] = "freeze", ["on"] = true }); if (id != c.by) Toast(id, "The host is holding you still."); }
                if (who.Count > 0) c.Say($"{Names(who)} held still.");
            }, Where.Host, Players);
            Register("unfreeze", "unfreeze who", "Lets somebody held still go again.", c =>
            {
                var who = c.Who(0);
                foreach (var id in who) Act(id, new JObject { ["op"] = "freeze", ["on"] = false });
                if (who.Count > 0) c.Say($"{Names(who)} let go.");
            }, Where.Host, Players).Also("thaw");
            Register("stand", "stand [who]", "Gets somebody up out of a seat.", c => { foreach (var id in c.Who(0)) Act(id, Op("stand")); }, Where.Host, Players);
            Register("jump", "jump [who]", "Makes somebody jump.", c => { foreach (var id in c.Who(0)) Act(id, Op("jump")); }, Where.Host, Players);
            Register("emote", "emote who which", "Makes somebody's avatar do an emote: " + string.Join(", ", Controls.Emotes) + ".", c =>
            {
                if (!c.Need(2)) return;
                string e = c.Rest(1).ToLowerInvariant();
                if (!Controls.Emotes.Contains(e)) { c.Fail("Which? " + string.Join(", ", Controls.Emotes) + "."); return; }
                foreach (var id in c.Who(0, false)) Act(id, new JObject { ["op"] = "emote", ["e"] = e });
            }, Where.Host, Then(Players, (a, t) => Controls.Emotes.Select(Tidy)));
            Register("invisible", "invisible [who] [on|off]", "Nobody else sees their body or the name over it (what they wear and carry still shows).", c =>
            {
                var (who, on) = Switch(c, id => Ghosts.Contains(id));
                foreach (var id in who)
                {
                    if (on) Ghosts.Add(id); else Ghosts.Remove(id);
                    Everyone(new JObject { ["op"] = "ghost", ["p"] = id, ["on"] = on });
                    Toast(id, on ? "Nobody can see you now." : "You can be seen again.");
                }
                ShowPeople();
                if (who.Count > 0) c.Say($"{Names(who)}: {(on ? "unseen" : "seen again")}.");
            }, Where.Host, Then(Players, OnOffWords)).Also("vanish");
            Register("nametag", "nametag who [words]", "Changes the name over somebody's head for everyone (their real name is still theirs in the chat). No words: their own name again.", c =>
            {
                if (!c.Need(1)) return;
                var who = c.Who(0, false); string t = c.Rest(1);
                foreach (var id in who)
                {
                    if (t == "") Tags.Remove(id); else Tags[id] = t.Length > 40 ? t.Substring(0, 40) : t;
                    Everyone(new JObject { ["op"] = "tag", ["p"] = id, ["t"] = t });
                }
                ShowPeople();
                if (who.Count > 0) c.Say(t == "" ? $"{Names(who)}: their own name." : $"{Names(who)} now shown as {t}.");
            }, Where.Host, Players);
            Register("undoall", "undoall [who]", "Undoes everything the console has done to somebody: size, speed, flying, held still.", c =>
            {
                var who = c.Who(0);
                foreach (var id in who)
                {
                    Act(id, Op("clearall"));
                    if (Ghosts.Remove(id)) Everyone(new JObject { ["op"] = "ghost", ["p"] = id, ["on"] = false });
                    if (Tags.Remove(id)) Everyone(new JObject { ["op"] = "tag", ["p"] = id, ["t"] = "" });
                }
                ShowPeople();
                if (who.Count > 0) c.Say($"{Names(who)}: as they were.");
            }, Where.Host, Players).Also("restore");

            // ============================================================== money and things
            _group = "Money and things";
            Register("money", "money [who] [give|take|set amount]", "What somebody has, or changes it.", c =>
            {
                var who = c.Who(0); if (who.Count == 0) return;
                string what = (c.Arg(1) ?? "").ToLowerInvariant();
                if (what == "")
                {
                    foreach (var id in who) c.Say($"{NameOf(id)} has {Food.Money(Wallet.Has(NameOf(id)))}.");
                    return;
                }
                if (!c.Float(2, out float a) || a < 0 || a > 1e9f) { c.Fail("How much? A number of coins."); return; }
                foreach (var id in who)
                {
                    string name = NameOf(id); double has = Wallet.Has(name);
                    if (what == "give" || what == "add") Wallet.Earn(name, a, "the host's console");
                    else if (what == "take" || what == "remove") Wallet.Spend(name, (float)Math.Min(a, has), "the host's console");
                    else if (what == "set")
                    {
                        if (a > has) Wallet.Earn(name, (float)(a - has), "the host's console");
                        else if (a < has) Wallet.Spend(name, (float)(has - a), "the host's console");
                    }
                    else { c.Fail("give, take or set?"); return; }
                    c.Say($"{name} has {Food.Money(Wallet.Has(name))} now.");
                }
            }, Where.Host, Then(Players, Words("give", "take", "set"), Words("1", "10", "100", "1000")));
            Register("items", "items [word]", "The things there are to give and spawn (with a word: the ones with it in their name).", c =>
            {
                string w = c.Rest(0).ToLowerInvariant().Replace('_', ' ');
                if (w == "") { foreach (var g in AllItems.GroupBy(i => i.cat)) c.Say($"{g.Key}: {g.Count()} things"); c.Say("items and a word, or a kind, lists them."); return; }
                var found = AllItems.Where(i => i.id.Replace('_', ' ').Contains(w) || i.name.ToLowerInvariant().Contains(w) || i.cat.ToLowerInvariant() == w).ToList();
                if (found.Count == 0) { c.Fail($"Nothing with '{c.Rest(0)}' in its name."); return; }
                c.Say(List(found.Select(i => Short(i.id)), 120));
            }, Where.Here, (a, t) => AllItems.Select(i => i.cat).Distinct());
            Register("spawn", "spawn thing [how many]", "Puts a thing where you are looking, on land or aboard a ship (in front of you, for a guest). undo takes it away again on land.", c =>
            {
                if (!c.Need(1)) return;
                string id = ItemOf(ThingWords(c, 0, out int n), out string why); if (id == null) { c.Fail(why); return; }
                int made = 0, aboard = 0;
                var spot = Spot(c.by, out float yaw);
                for (int i = 0; i < n; i++)
                {
                    var at = spot + (i == 0 ? Vector3.zero : Quaternion.Euler(0, i * 137.5f, 0) * Vector3.forward * (0.35f * Mathf.Sqrt(i)));
                    if (Stow(c.by, id, at, yaw + 180f)) aboard++; else if (PutDown(id, at, yaw + 180f) != null) made++;
                }
                if (aboard > 0) { c.Say($"{aboard} {Short(id)} put down aboard. (undo doesn't reach things on a ship: take them away with build mode.)"); return; }
                if (made == 0) c.Fail($"{Short(id)} couldn't be made."); else c.Say($"{made} {Short(id)} put down. undo takes {(made == 1 ? "it" : "them one at a time")} away.");
            }, Where.Host, ItemWords).Also("place");
            Register("give", "give who thing [how many]", "Puts a thing down in front of somebody (into your own hand, if it is for you and your hand is free). Ships' things (fairy_dust, shovel), and anything for somebody aboard a ship, go into their inventory.", c =>
            {
                if (!c.Need(2)) return;
                var who = c.Who(0, false); if (who.Count == 0) return;
                string id = ItemOf(ThingWords(c, 1, out int n), out string why); if (id == null) { c.Fail(why); return; }
                foreach (var p in who)
                {
                    var t = BodyOf(p); if (t == null) continue;
                    // (a canister, a shovel, a map; and anything at all for somebody aboard a ship: into their inventory, or at their feet when that is full)
                    if (id.StartsWith("ship:") || ShipAt(t.position) != null) { for (int i = 0; i < n; i++) Together.Ships.ShipTreasure.Give(NameOf(p), id); continue; }
                    var ahead = t.position + t.forward * 0.9f + Vector3.up * 1.2f;
                    var floor = Physics.Raycast(ahead, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore) ? hit.point : t.position + t.forward * 0.9f;
                    for (int i = 0; i < n; i++)
                    {
                        var made = PutDown(id, floor + (i == 0 ? Vector3.zero : Quaternion.Euler(0, i * 137.5f, 0) * Vector3.forward * (0.3f * Mathf.Sqrt(i))), t.eulerAngles.y + 180f);
                        if (made == null) { c.Fail($"{id} couldn't be made."); return; }
                        var hands = Hands.Instance; var me = MyBody;
                        if (i == 0 && n == 1 && p == Me && hands != null && hands.Held == null && me != null && !me.aiDriven && me.Size < 1.05f) hands.ComeToHand(made);
                    }
                    if (p != c.by) Toast(p, $"The host gave you {(n == 1 ? "a " + Inventory.NameOf(id) : n + " of " + Inventory.NameOf(id))}: in front of you.");
                }
                c.Say($"{Names(who)}: {n} {Short(id)}.");
            }, Where.Host, Then(Players, ItemWords));
            Register("remove", "remove [confirm]", "Takes away the thing you are looking at. It asks first: remove confirm does it. undo brings it back.", c =>
            {
                if (c.by != Me) { c.Fail("Only at the host's own computer: it is the thing the host is looking at."); return; }
                var me = MyBody; if (me == null) return;
                bool sure = (c.Arg(0) ?? "").ToLowerInvariant() == "confirm";
                Placed p = null;
                if (me.LookingAt(out var hit, 30f)) p = hit.collider.GetComponentInParent<Placed>();
                if (sure && _removeKey != null && Time.unscaledTime - _removeAt < 30f && Placed.All.TryGetValue(_removeKey, out var asked) && asked != null) p = asked;
                if (p == null) { c.Fail("Look at a thing first (furniture, something put down)."); return; }
                string what = Inventory.NameOf(p.catalogueId, p.label);
                if (!sure)
                {
                    _removeKey = p.key; _removeAt = Time.unscaledTime;
                    c.Say($"That is {what} ({p.key}{(p.IsHouseFurniture ? ", the house's own" : "")}), in {HousePlan.NameAt(p.transform.position)}. remove confirm takes it away; undo would bring it back.");
                    return;
                }
                var st = HouseLayout.Current(p.key); st.present = false;
                HouseLayout.Do(st);
                _removeKey = null;
                c.Say($"{Inventory.Cap(what)} taken away. undo brings it back.");
            }, Where.Host, Words("confirm")).Also("delete").Owner();
            Register("undo", "undo", "Takes back the last thing put down, moved or taken away (by the console or in build mode).", c => c.Say(HouseLayout.Undo() ? "Undone." : "Nothing to undo."), Where.Host, NoWords).Owner();
            Register("redo", "redo", "Does again what undo took back.", c => c.Say(HouseLayout.Redo() ? "Done again." : "Nothing to do again."), Where.Host, NoWords).Owner();

            // ============================================================== the world
            _group = "The world";
            Register("time", "time day|dusk|night|eerie|auto", "The time of day, for everyone: a look that is held until 'time auto' gives it back to the clock (a day and a night in each hour).", c =>
            {
                var moods = UnityEngine.Object.FindFirstObjectByType<MoodController>();
                if (c.Count == 0)
                {
                    string said = DayCycle.Said(DayCycle.Minute, out float left);
                    c.Say(moods == null ? "It is day." : moods.Cycling ? $"It is {said}, for another {left:0.#} minutes. The clock everyone shares says {DayCycle.Minute:0.0} minutes past the hour." : $"It is {moods.Current}, and held there. 'time auto' lets the day turn again.");
                    return;
                }
                string m = c.Arg(0).ToLowerInvariant(); if (m == "evening" || m == "sunset") m = "dusk"; if (m == "noon" || m == "morning") m = "day"; if (m == "midnight") m = "night"; if (m == "clock" || m == "cycle") m = "auto";
                if (m != "day" && m != "dusk" && m != "night" && m != "eerie" && m != "auto") { c.Fail("day, dusk, night, eerie or auto?"); return; }
                if (moods == null) { c.Fail("There is no sky to change here."); return; }
                moods.Pick(m); c.Say(m == "auto" ? "The clock turns the day again." : $"It is {m}, until 'time auto'.");
            }, Where.Host, Words("day", "dusk", "night", "eerie", "auto")).Also("mood");
            Register("door", "door lock|unlock|open|close [all]", "The door you are looking at, or every door (never the shopkeeper's own, and never a secret one).", c =>
            {
                if (!c.Need(1)) return;
                string what = c.Arg(0).ToLowerInvariant(); bool all = (c.Arg(1) ?? "").ToLowerInvariant() == "all";
                if (what != "lock" && what != "unlock" && what != "open" && what != "close" && what != "shut") { c.Fail("lock, unlock, open or close?"); return; }
                var doors = new List<Door>(); var me = MyBody; var net = Net;
                if (all) doors.AddRange(Door.All.Where(d => d != null).Select(d => d.Target).Distinct());
                else if (c.by == Me && me != null && me.LookingAt(out var hit, 8f) && hit.collider.GetComponentInParent<Door>() is Door one) doors.Add(one.Target);
                else { c.Fail("Look at a door, or say all."); return; }
                int n = 0; var from = BodyOf(c.by);
                foreach (var d in doors)
                {
                    if (d == null || d.secret || Npc.IsHers(d)) continue;
                    if (what == "lock" || what == "unlock")
                    {
                        bool to = what == "lock"; if (d.locked == to) continue;
                        if (net != null) net.SetDoorLock(d, to); else d.SetLocked(to);
                        n++;
                    }
                    else
                    {
                        if (d.locked) continue;
                        int state = what == "open" ? (from != null && d.StateWanted(from.position) != 0 ? d.StateWanted(from.position) : 1) : 0;
                        if (d.State == state) continue;
                        if (net != null) net.RequestDoor(d, state, what == "open"); else d.Set(state, what == "open");
                        n++;
                    }
                }
                c.Say($"{n} door{(n == 1 ? "" : "s")} {(what == "lock" ? "locked" : what == "unlock" ? "unlocked" : what == "open" ? "opened" : "shut")}.");
            }, Where.Host, Then(Words("lock", "unlock", "open", "close"), Words("all"))).Also("doors");
            Register("lights", "lights on|off", "Every lamp, candle and fire that can be lit: lit, or put out.", c =>
            {
                if (!c.Need(1)) return; bool on = c.OnOff(0, true); int n = 0;
                foreach (var g in Glow.All.ToList()) { if (g == null || g.Lit == on) continue; Glow.Heard(new JObject { ["k"] = g.Key, ["on"] = on }); n++; }
                c.Say($"{n} {(on ? "lit" : "put out")}.");
            }, Where.Host, OnOffWords);
            Register("paint", "paint wipe|refill|wash [who]|color name", "Paint: wipe it all off the house, fill every paint gun, wash it off somebody, or choose your paint's color.", c =>
            {
                if (!c.Need(1)) return;
                switch (c.Arg(0).ToLowerInvariant())
                {
                    case "wipe": c.Say(GamesHub.WipeHouse() ? "The house is clean." : "Only the host can wipe the house."); break;
                    case "refill": { var keys = PaintGuns.Ammo.Keys.ToList(); foreach (var k in keys) PaintGuns.Refill(k, true); c.Say($"{keys.Count} gun{(keys.Count == 1 ? "" : "s")} filled."); break; }
                    case "wash": { var who = c.Who(1); foreach (var id in who) Act(id, Op("wash")); if (who.Count > 0) c.Say($"{Names(who)} washed."); break; }
                    case "color": case "colour":
                    {
                        int i = Array.IndexOf(PaintGuns.ColourNames, c.Rest(1).ToLowerInvariant());
                        if (i < 0) { c.Fail("Which? " + string.Join(", ", PaintGuns.ColourNames) + "."); break; }
                        Act(c.by, new JObject { ["op"] = "color", ["c"] = i }); c.Say($"Paint: {PaintGuns.ColourNames[i]}.");
                        break;
                    }
                    default: c.Fail("wipe, refill, wash or color?"); break;
                }
            }, Where.Host, Then(Words("wipe", "refill", "wash", "color"), (a, t) => PaintGuns.ColourNames.Select(Tidy).Concat(PlayerWords())));
            Register("animal", "animal kind [how many]", "Puts wild animals where you are looking (they are gone when the game is closed).", c =>
            {
                if (!c.Need(1)) return;
                string w = c.Arg(0).ToLowerInvariant().Replace('_', ' ');
                var sp = Species.All.FirstOrDefault(s => s.id == c.Arg(0).ToLowerInvariant() || s.name.ToLowerInvariant() == w) ?? Species.All.FirstOrDefault(s => s.id.StartsWith(w) || s.name.ToLowerInvariant().StartsWith(w));
                if (sp == null) { c.Fail("Which? " + List(Species.All.Select(s => s.id), 80) + "."); return; }
                Wildlife.Ensure();
                if (Wildlife.One == null) { c.Fail("There are no wild animals in this game."); return; }
                int n = c.Int(1, out int k) ? Mathf.Clamp(k, 1, 30) : 1;
                var spot = Spot(c.by, out _);
                for (int i = 0; i < n; i++) Wildlife.One.Put(sp, spot + (i == 0 ? Vector3.zero : Quaternion.Euler(0, i * 137.5f, 0) * Vector3.forward * (0.6f * Mathf.Sqrt(i))), sp.id + ":console:" + Time.frameCount + ":" + i);
                c.Say($"{n} {(n == 1 ? sp.name : sp.plural)}.");
            }, Where.Host, (a, t) => a == 0 ? Species.All.Select(s => s.id) : Enumerable.Empty<string>());
            Register("animals", "animals", "How many wild animals are about, by kind.", c =>
            {
                if (Wildlife.One == null) { c.Say("No wild animals in this game."); return; }
                c.Say($"{Wildlife.One.Count} about: {Wildlife.One.Report()}.");
            }, Where.Host, NoWords);
            Register("clean", "clean", "Wipes the paint off the house and off everybody.", c =>
            {
                GamesHub.WipeHouse();
                foreach (var (id, _) in People()) Act(id, Op("wash"));
                c.Say("All clean.");
            }, Where.Host, NoWords);

            WorldCommands();

            // ============================================================== your own view
            _group = "Your own view";
            Register("fov", "fov [degrees]", "How wide your view is (60 is the usual; 20 to 120).", c =>
            {
                var cam = Camera.main; if (cam == null) { c.Fail("There is no camera yet."); return; }
                if (c.Count == 0) { c.Say($"{cam.fieldOfView:0} degrees."); return; }
                if (!c.Float(0, out float f) || f < 20 || f > 120) { c.Fail("From 20 to 120."); return; }
                cam.fieldOfView = f; c.Say($"{f:0} degrees.");
            }, Where.Here, Words("40", "60", "75", "90"));
            Register("camera", "camera first|third", "Through your own eyes, or from behind your head.", c =>
            {
                var me = MyBody; if (me == null) return;
                bool third = c.Count == 0 ? !me.ThirdPerson : c.Arg(0).ToLowerInvariant().StartsWith("t") || c.Arg(0) == "3";
                me.SetThirdPerson(third); c.Say(third ? "From behind your head." : "Through your own eyes.");
            }, Where.Here, Words("first", "third"));
            Register("hud", "hud on|off", "Everything written on the screen (the pointer, the toasts, the hints) away, for pictures. The chat stays.", c => { ShowHud(c.OnOff(0, HudShown)); c.Say(HudShown ? "Shown." : "Hidden. hud on brings it back."); }, Where.Here, OnOffWords);
            Register("screenshot", "screenshot", "Keeps a picture of the screen, without the console in it.", c => { if (NetGame.Headless || Application.isBatchMode) { c.Fail("There is no screen here."); return; } Shot.Take(); }, Where.Here, NoWords).Also("photo");
            Register("fps", "fps [on|off]", "Shows how many frames a second the game is drawing, in the corner.", c => { ConsoleView.ShowFps = c.OnOff(0, ConsoleView.ShowFps); c.Say(ConsoleView.ShowFps ? $"Shown ({ConsoleView.Fps:0} now)." : "Hidden."); }, Where.Here, OnOffWords);
            Register("stats", "stats", "How the game is doing: frames a second, and how much of everything there is.", c =>
            {
                c.Say($"{ConsoleView.Fps:0} frames a second ({(ConsoleView.Fps > 0 ? 1000f / ConsoleView.Fps : 0):0.0} ms), {Screen.width} x {Screen.height}, quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}.");
                c.Say($"{People().Count} people, {Placed.All.Count} things, {Door.All.Count} doors, {Glow.All.Count} lamps, {(Wildlife.One != null ? Wildlife.One.Count : 0)} wild animals, {Creature.All.Count} animals shown.");
                c.Say($"{Mess.PaintMarks} splashes of paint, {Mess.Flakes} bits of confetti, {PaintGuns.Flying} paintballs flying.");
                c.Say($"Memory: {GC.GetTotalMemory(false) / (1024 * 1024)} MB of the game's own; {SystemInfo.graphicsDeviceName}.");
            }, Where.Here, NoWords);
            Register("quit", "quit [confirm]", "Closes the game. It asks first.", c =>
            {
                if ((c.Arg(0) ?? "").ToLowerInvariant() == "confirm" && _quitAsked && Time.unscaledTime - _quitAt < 30f) { Application.Quit(); return; }
                _quitAsked = true; _quitAt = Time.unscaledTime; c.Say("quit confirm closes the game" + (Net != null && Net.IsHost && Net.InRoom ? " (and the room, for everyone in it)." : "."));
            }, Where.Here, Words("confirm"));

            // ============================================================== the variables
            _group = "People (shared)";
            Var("gravity", () => FirstPersonController.ConsoleGravity, v => FirstPersonController.ConsoleGravity = v, "How hard everybody falls, times the usual (0.16 is the moon).", true, 0.02f, 10f);
            Var("jump.height", () => FirstPersonController.ConsoleJump * FirstPersonController.ConsoleJump, v => FirstPersonController.ConsoleJump = Mathf.Sqrt(v), "How high everybody jumps, times the usual.", true, 0.1f, 400f);
            Var("walk.speed", () => FirstPersonController.ConsoleWalk, v => FirstPersonController.ConsoleWalk = v, "How fast everybody walks, times the usual.", true, 0.05f, 40f);
            Var("run.speed", () => FirstPersonController.ConsoleRun, v => FirstPersonController.ConsoleRun = v, "How fast everybody runs, times the usual.", true, 0.05f, 40f);
            Var("fall.below", () => FirstPersonController.FallBelow, v => FirstPersonController.FallBelow = v, "Lower than this (meters) somebody has fallen out of the world, and is put back where they last stood.", true, -5000f, -2f);
            Var("skate.falls", () => FirstPersonController.SkateFalls, v => FirstPersonController.SkateFalls = v, "Whether a bad landing on a board or a bike throws its rider off (off: they roll on).", true);
            Var("skate.pop", () => FirstPersonController.SkatePop, v => FirstPersonController.SkatePop = v, "How high boards and bikes hop, times the usual.", true, 0.1f, 25f);
            Var("nametags", () => NamesShown, v => { NamesShown = v; ShowPeople(); }, "The names over people's heads.", true);
            Var("timescale", () => Time.timeScale, v => Time.timeScale = v, "How fast time goes, times the usual (0.3 is slow motion). Safest when playing alone.", true, 0.1f, 4f);

            _group = "The world (shared)";
            Var("animals.density", () => Wildlife.Density, v => Wildlife.Density = v, "How many wild animals come to be, times the usual (ones already about stay).", true, 0f, 5f);
            Var("animals.rare", () => Calls.Rare, v => Calls.Rare = v, "How often animals make their noises: the share of their moments they take (0.1 at first; 1 is every one).", true, 0f, 1f);
            Var("animals.loud", () => _callLoud, v => { _callLoud = v; Voices(); }, "How loud animals' noises are, times the usual.", true, 0f, 4f);
            Var("animals.reach", () => _callReach, v => { _callReach = v; Voices(); }, "How far animals' noises carry, times the usual.", true, 0.1f, 6f);
            Var("flocks", () => !Flocks.Hidden, v => Flocks.Hidden = !v, "The flocks of birds in the sky.", true);
            Var("cart.park", () => ShopTrolley.ParkSeconds, v => ShopTrolley.ParkSeconds = v, "Seconds a shopping cart left alone waits before it goes back to its row.", true, 0.5f, 3600f);
            Var("restaurant.rush", () => Together.Restaurant.Restaurants.RushLength, v => Together.Restaurant.Restaurants.RushLength = v, "How many seconds a restaurant's rush lasts.", true, 30f, 7200f);

            _group = "Your own view";
            Var("skate.hud", () => FirstPersonController.SkateHud, v => FirstPersonController.SkateHud = Mathf.RoundToInt(v), "What your tricks show on the screen: 0 nothing, 1 their names, 2 names and points.", false, 0f, 2f);
            Var("volume", () => AudioListener.volume, v => AudioListener.volume = v, "How loud everything is, until the game is closed (the menu's own setting is not changed).", false, 0f, 1f);
            Var("fps.limit", () => Application.targetFrameRate, v => Application.targetFrameRate = v < 1 ? -1 : Mathf.RoundToInt(v), "The most frames a second the game draws (-1: no limit).", false, -1f, 1000f);
            Var("vsync", () => QualitySettings.vSyncCount > 0, v => QualitySettings.vSyncCount = v ? 1 : 0, "Frames kept in step with the screen.");
            Var("view.far", () => Camera.main != null ? Camera.main.farClipPlane : 0f, v => { if (Camera.main != null) Camera.main.farClipPlane = v; }, "How far the camera sees at all, in meters.", false, 50f, 20000f);
            Var("town.near", () => Together.Town.Town.NearAt, v => Together.Town.Town.NearAt = v, "The island's buildings are drawn in full detail nearer than this (meters).", false, 10f, 2000f);
            Var("town.mid", () => Together.Town.Town.MidAt, v => Together.Town.Town.MidAt = v, "The island's buildings are drawn in middling detail nearer than this (meters).", false, 20f, 6000f);
            Var("town.shadows", () => Together.Town.Town.ShadowAt, v => Together.Town.Town.ShadowAt = v, "The island's buildings throw shadows nearer than this (meters).", false, 0f, 3000f);
            Var("houses.full", () => Together.Town.Town.FullAt, v => Together.Town.Town.FullAt = v, "Houses you can go into are furnished nearer than this (meters).", false, 5f, 1000f);
            Var("houses.good", () => Together.Town.Town.GoodAt, v => Together.Town.Town.GoodAt = v, "Houses you can go into have their rooms nearer than this (meters).", false, 10f, 2000f);
            Var("houses.plain", () => Together.Town.Town.PlainAt, v => Together.Town.Town.PlainAt = v, "Houses you can go into are plain shells further off than the last, as far as this (meters).", false, 20f, 6000f);
            Var("things.smallest", () => Together.Town.TownThings.SmallestPx, v => Together.Town.TownThings.SmallestPx = v, "Street things smaller on the screen than this many pixels aren't drawn.", false, 0f, 40f);
            Var("things.real", () => Together.Town.TownThings.RealAt, v => Together.Town.TownThings.RealAt = v, "Street things are real (you can bump into them) nearer than this (meters).", false, 5f, 400f);
            Var("ground.detail", () => Ground.Tau, v => Ground.Tau = v, "How fine the ground is drawn: the most it may be out, in pixels (smaller is finer and slower).", false, 0.1f, 8f);

            _group = "The look (your own)";
            var look = Looks.Stylised;
            Var("look.exposure", () => look.exposure, v => { look.exposure = v; Looks.Retuned(); }, "How bright the picture is.", false, -3f, 3f);
            Var("look.contrast", () => look.contrast, v => { look.contrast = v; Looks.Retuned(); }, "How far light and dark are apart.", false, -100f, 100f);
            Var("look.saturation", () => look.saturation, v => { look.saturation = v; Looks.Retuned(); }, "How rich the colors are.", false, -100f, 100f);
            Var("look.warmth", () => look.temperature, v => { look.temperature = v; Looks.Retuned(); }, "Warmer (more) or cooler (less).", false, -100f, 100f);
            Var("look.bloom", () => look.bloom, v => { look.bloom = v; Looks.Retuned(); }, "How much bright things glow.", false, 0f, 10f);
            Var("look.vignette", () => look.vignette, v => { look.vignette = v; Looks.Retuned(); }, "How dark the corners of the picture are.", false, 0f, 1f);
            Var("look.haze", () => look.haze, v => { look.haze = v; Looks.Retuned(); }, "How thick the air is in the distance, times the usual.", false, 0f, 5f);
            Var("look.rays", () => look.rays, v => { look.rays = v; Looks.Retuned(); }, "How strong the sun's rays are.", false, 0f, 3f);
            Var("look.flare", () => look.flare, v => { look.flare = v; Looks.Retuned(); }, "How strong the flare on the sun is.", false, 0f, 3f);
            Var("look.ink", () => look.ink.y, v => { look.ink.y = v; Looks.Retuned(); }, "How much thicker the ink lines are, in pixels (less than 0 is thinner).", false, -1f, 4f);
            Var("look.fill", () => look.fill, v => { look.fill = v; Looks.Retuned(); }, "How much light there is in the shade.", false, 0f, 3f);
            Var("look.sky", () => look.skyAnime, v => { look.skyAnime = v; Looks.Retuned(); }, "How much of the anime sky (crisp clouds, a big glow round the sun).", false, 0f, 1f);
            _group = "More";
        }

        static readonly HashSet<Command> _both = new HashSet<Command>();
        static byte? _asCaller;

        /// <summary>A shared variable is the host's to change: a guest with leave has the host's game do it.</summary>
        static bool Shared(Call c, Variable v)
        {
            if (c.by != Me) { if (v.shared) return true; c.Fail($"{v.name} is each player's own: it wasn't changed."); return false; }
            if (!v.shared || Hosting) return true;
            if (!_leave) { c.Fail($"{v.name} is the same for everyone: only the host can change it."); return false; }
            Net.SendEnvelope(RelayProtocol.HostId, "console", new JObject { ["op"] = "run", ["l"] = c.line }.ToString(Newtonsoft.Json.Formatting.None));
            return false;
        }

        /// <summary>"fly", "fly on", "fly Bee", "fly Bee off": who, and on or off (nothing said: the other of what the console last set).</summary>
        static (List<byte> who, bool on) Switch(Call c, Func<byte, bool> now)
        {
            string a0 = (c.Arg(0) ?? "").ToLowerInvariant();
            bool word0 = a0 == "on" || a0 == "off";
            var who = word0 || c.Count == 0 ? new List<byte> { c.by } : c.Who(0, false);
            string w = word0 ? a0 : (c.Arg(1) ?? "").ToLowerInvariant();
            string what = Find(c.name) != null ? Find(c.name).name : c.name;
            bool was = who.Count > 0 && (now(who[0]) || (_set.TryGetValue((who[0], what), out var s) && s));
            bool on = w == "on" ? true : w == "off" ? false : !was;
            foreach (var id in who) _set[(id, what)] = on;
            return (who, on);
        }
        static readonly Dictionary<(byte, string), bool> _set = new Dictionary<(byte, string), bool>();
    }
}
