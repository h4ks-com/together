using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.UI
{
    /// <summary>-tg-consoletest [alone|host|guest]: the host's console. Alone: the list of commands is whole, lines are
    /// read as they should be, and the commands do what they say to the one player there is (moved, sized, flying,
    /// held still, the game's numbers, money, things put down and undone, lines of one's own), the guide has its
    /// page, and the window opens, types, finishes a word and is all in the game's look. Host and guest (two games
    /// through a relay): what the host types reaches the guest's own game, a guest has no console until given leave,
    /// and with leave what they type is done by the host's game as them. Silent; nothing of hers read or saved.</summary>
    public class ConsoleTest : MonoBehaviour
    {
        public static string Role()
        {
            var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-consoletest");
            if (i < 0) return null;
            string next = i + 1 < a.Length ? a[i + 1] : "";
            return next == "host" || next == "guest" ? next : "alone";
        }

        int _bad;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[ConsoleTest] {(ok ? "ok" : "WRONG")}: {s}"); }
        static FirstPersonController Me => Together.Console.MyBody;
        static string Last => Together.Console.LastLine;
        int _mark;
        void Mark() => _mark = Together.Console.Lines.Count;
        string Since() => string.Join(" | ", Together.Console.Lines.Skip(_mark).Select(l => l.text));
        static void Do(string line) => Together.Console.Run(line);

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; NetGame.AutoWalkPaused = true;
            string role = Role();
            yield return new WaitForSeconds(12f);
            for (float t = 0; t < 30f && Me == null; t += Time.deltaTime) yield return null;
            if (Me == null) { Say(false, "there is no player to try it on"); Debug.Log($"[ConsoleTest] done: {_bad} wrong"); yield break; }
            // a game with no window has no mouse, and a player with no mouse does nothing at all: give it one, and its body
            if (Mouse.current == null) InputSystem.AddDevice<Mouse>();
            Me.scripted = true; Me.GetComponent<CharacterController>().enabled = true;
            yield return new WaitForSeconds(2f);
            if (role == "host") yield return Host();
            else if (role == "guest") yield return Guest();
            else yield return Alone();
            Debug.Log($"[ConsoleTest] {(role == "guest" ? "finished" : "done")}: {(_bad == 0 ? "everything right" : _bad + " wrong")}");
        }

        IEnumerator Alone()
        {
            var me = Me;
            // ---- the list itself
            var cmds = Together.Console.Commands; var vars = Together.Console.Vars.ToList();
            Say(cmds.Count >= 60 && cmds.Select(c => c.name).Distinct().Count() == cmds.Count, $"{cmds.Count} commands, each with its own name");
            var thin = cmds.Where(c => string.IsNullOrWhiteSpace(c.usage) || !c.usage.StartsWith(c.name) || (c.help ?? "").Length < 12 || c.usage.Contains("{") || c.help.Contains("{") || c.run == null).Select(c => c.name).ToList();
            Say(thin.Count == 0, $"every command says how it is used and what it does{(thin.Count > 0 ? ": not " + string.Join(", ", thin) : "")}");
            Say(vars.Count >= 30 && vars.All(v => (v.help ?? "").Length > 8), $"{vars.Count} variables, each explained; {vars.Count(v => v.shared)} of them the same for everyone");
            foreach (var want in new[] { "tp", "bring", "back", "size", "speed", "fly", "noclip", "freeze", "money", "give", "spawn", "remove", "undo", "time", "door", "lights", "paint", "animal", "kick", "ban", "mute", "op", "deop", "say", "tell", "players", "where", "fov", "hud", "screenshot", "stats", "set", "get", "reset", "vars", "bind", "alias", "exec", "wait", "repeat", "echo", "clear", "history", "version", "help" })
                if (Together.Console.Find(want) == null) Say(false, $"there is no command '{want}'");
            Say(!Together.Console.Keeps, "a test's console keeps nothing on this computer");
            Say(Together.Console.Allowed && Together.Console.Hosting, "playing alone, the console is mine");

            // ---- reading a line
            var tk = Together.Console.Tokens("tell \"Ann Lee\"  hello there"); var sp = Together.Console.SplitCommands("echo a; echo \"b;c\" ;; bind f6 tp me home; say hi");
            Say(Together.Console.After("alias a echo \"x y\"", 2) == "echo \"x y\"" && tk.Count == 4 && tk[1] == "Ann Lee" && sp.Count == 3 && sp[1] == "echo \"b;c\"" && sp[2].StartsWith("bind f6 tp me home; say hi"), $"a line is cut into words and commands as it should be ({tk.Count} words; {sp.Count} commands)");
            Mark(); Do("flibble 3");
            Say(Since().Contains("There is no command 'flibble'"), $"a word that is no command says so: {Since()}");
            Mark(); Do("tp");
            Say(Since().Contains("Usage: tp"), $"a command with too little says how it is used: {Since()}");
            Mark(); Do("size Zebedee 2");
            Say(Since().Contains("Nobody here is called 'Zebedee'"), $"a name nobody has says so: {Since()}");

            // ---- moving
            var from = me.transform.position;
            Do("tp me ~ ~ ~4"); yield return null; yield return null;
            var d = me.transform.position - from;
            Say(Mathf.Abs(d.z - 4f) < 0.6f && Mathf.Abs(d.x) < 0.6f, $"tp me ~ ~ ~4 moved me {d.z:0.0} m along z ({d.x:0.0}, {d.y:0.0} the other ways)");
            Do("back"); yield return null; yield return null;
            Say((me.transform.position - from).magnitude < 0.8f, $"back put me {(me.transform.position - from).magnitude:0.00} m from where I was");
            Do("tp 3 40 5"); yield return null;
            Say((me.transform.position - new Vector3(3, 40, 5)).magnitude < 1.5f, $"tp 3 40 5 put me at {me.transform.position.x:0.0}, {me.transform.position.y:0.0}, {me.transform.position.z:0.0}");
            Do("fly on"); yield return new WaitForSeconds(1.2f);
            float held = me.transform.position.y;
            Say(me.ConsoleFly && held > 38f, $"flying: after 1.2 s in the air I am at {held:0.0} m, not fallen");
            Do("noclip on"); yield return null; yield return null;
            Say(me.ConsoleNoclip && !me.GetComponent<CharacterController>().enabled, "noclip: nothing stops my body");
            Do("noclip off"); yield return null; yield return null;
            Say(!me.ConsoleFly && !me.ConsoleNoclip && me.GetComponent<CharacterController>().enabled, "noclip off: on my feet again, and solid");
            var places = Together.Console.Places();
            var home = places.FirstOrDefault(p => p.name == "home");
            Mark(); Do("home"); yield return null; yield return null;
            Say(home.name != null && (me.transform.position - home.at()).magnitude < 1.5f, $"home put me {(home.name != null ? (me.transform.position - home.at()).magnitude : -1):0.0} m from where I started ({Since()})");
            Say(places.Count >= 3, $"{places.Count} places have names ({string.Join(", ", places.Take(6).Select(p => p.name))}...)");
            var room = places.FirstOrDefault(p => p.kind == "room");
            if (room.name != null)
            {
                Mark(); Do("tp me " + room.name); yield return null; yield return null;
                var want = room.at();
                Say((me.transform.position - want).magnitude < 1.5f, $"tp me {room.name}: {(me.transform.position - want).magnitude:0.0} m from the middle of it ({Since()})");
                Do("back"); yield return null;
            }

            // ---- size, speed, held still
            float walk = me.walkSpeed;
            Do("size me 2"); yield return new WaitForSeconds(2.5f);
            Say(Mathf.Abs(me.Size - 2f) < 0.05f, $"size me 2: {me.Size:0.00} times my size after 2.5 s");
            Do("size 0.5"); yield return new WaitForSeconds(3f);
            Say(Mathf.Abs(me.Size - 0.5f) < 0.03f, $"size 0.5: {me.Size:0.00}");
            Do("size me off"); yield return new WaitForSeconds(3f);
            Say(Mathf.Abs(me.Size - 1f) < 0.03f, $"size me off: {me.Size:0.00}");
            Do("speed me 2"); yield return null; yield return null;
            Say(Mathf.Abs(me.walkSpeed - walk * 2f) < 0.01f, $"speed me 2: walking at {me.walkSpeed:0.0} where it was {walk:0.0}");
            Do("freeze me"); yield return null;
            var stuck = me.transform.position; me.aiMove = Vector3.zero; Controls.Press("forward");
            yield return new WaitForSeconds(0.5f);
            Say(me.ConsoleFrozen && (me.transform.position - stuck).magnitude < 0.05f, "freeze: held where I am");
            Do("undoall me"); yield return null; yield return null;
            Say(!me.ConsoleFrozen && Mathf.Abs(me.walkSpeed - walk) < 0.01f && me.ConsoleSize == 0, "undoall: let go, my own speed and size");

            // ---- the game's numbers
            Do("set gravity 0.5");
            Say(Mathf.Abs(FirstPersonController.ConsoleGravity - 0.5f) < 0.001f, "set gravity 0.5");
            Do("gravity 2");
            Say(Mathf.Abs(FirstPersonController.ConsoleGravity - 2f) < 0.001f, "a variable's name with a number after it sets it");
            Mark(); Do("set gravity banana");
            Say(Since().Contains("a number is wanted") && Mathf.Abs(FirstPersonController.ConsoleGravity - 2f) < 0.001f, $"a word where a number is wanted changes nothing: {Since()}");
            Do("set gravity 9999");
            Say(Mathf.Abs(FirstPersonController.ConsoleGravity - 10f) < 0.001f, "a number too big is brought to the most allowed (10)");
            Do("reset gravity");
            Say(Mathf.Abs(FirstPersonController.ConsoleGravity - 1f) < 0.001f, "reset gravity puts it back");
            Do("set jump.height 4; set animals.rare 1; set nametags off");
            Say(Mathf.Abs(FirstPersonController.ConsoleJump - 2f) < 0.001f && Together.Animals.Calls.Rare == 1f && !Together.Console.NamesShown, "three set on one line (a jump four times as high is twice the push)");
            Mark(); Do("reset all");
            Say(Together.Console.Vars.All(v => !v.Changed), $"reset all: every variable as it was ({Since()})" + string.Join(", ", Together.Console.Vars.Where(v => v.Changed).Select(v => $" {v.name}={v.get()} not {v.def}")));

            // ---- money and things
            string name = Together.Console.NameOf(Together.Console.Me); double had = Wallet.Has(name);
            Mark(); Do("money me give 5");
            Say(System.Math.Abs(Wallet.Has(name) - had - 5) < 0.001 && Since().Contains("¢"), $"money me give 5: {Since()}");
            Do("money me set 12.5");
            Say(System.Math.Abs(Wallet.Has(name) - 12.5) < 0.001, $"money me set 12.5: has {Food.Money(Wallet.Has(name))}");
            Do($"money me set {had.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
            var items = Together.Console.Items;
            Say(items.Count > 100, $"{items.Count} things to give and put down");
            string thing = items.Any(i => i.id == "pool_cue") ? "pool_cue" : items.Count > 0 ? items[0].id : null;
            if (thing != null)
            {
                int n = Placed.All.Count;
                Mark(); Do("spawn " + thing); yield return null;
                Say(Placed.All.Count == n + 1, $"spawn {thing}: {Placed.All.Count - n} more thing in the world ({Since()})");
                Do("undo"); yield return null;
                Say(Placed.All.Values.Count(p => p != null && p.gameObject.activeInHierarchy) <= n, "undo takes it away again");
                Mark(); Do("give me " + thing + " 2"); yield return null;
                Say(Placed.All.Count >= n + 2, $"give me {thing} 2: {Since()}");
                Do("undo; undo"); yield return null;
            }
            // ---- the wide world: every isle, town and harbor is a place, and dry to stand on; the ships' things are things
            if (Together.World.BigLand.There)
            {
                var far = Together.Console.Places(); var names = Together.World.BigLand.Isles.Select(i => i.name).Concat(Together.World.BigLand.Towns.Select(t => t.name)).Concat(Together.Ships.ShipHarbor.All.Select(h => h.name)).ToList();
                var none = names.Where(q => !far.Any(p => p.name == q)).ToList(); Say(names.Count > 20 && none.Count == 0, $"{names.Count} isles, towns and harbors have their place{(none.Count > 0 ? ": not " + string.Join(", ", none) : "")}");
                var wet = new List<string>(); foreach (var p in far.Where(p => p.kind == "isle" || p.kind == "harbor" || p.kind == "country" || p.kind == "railway station")) if (p.at().y < Together.Town.TownPlan.Sea + 0.3f) wet.Add(p.name); Say(wet.Count == 0, $"every one of them is dry to stand on{(wet.Count > 0 ? ": not " + string.Join(", ", wet) : "")}");
                Mark(); Do("tp Hollin"); yield return new WaitForSeconds(3f); string there = Together.Console.Whereabouts(me.transform.position); Say(there.Contains("Hollin") && me.transform.position.y > Together.Town.TownPlan.Sea, $"tp Hollin: {there}, at {me.transform.position} ({Since()})"); Do("back"); yield return new WaitForSeconds(1f);
                Mark(); Do("wind northeast 12"); Say(Mathf.Abs(Together.Ships.ShipWind.Fixed.GetValueOrDefault().magnitude - 12f) < 0.01f, $"wind northeast 12: {Since()}"); Do("wind auto"); Say(!Together.Ships.ShipWind.Fixed.HasValue, "wind auto: its own way again");
            }
            Say(Together.Console.AllItems.Any(i => i.id == "ship:fairy_dust") && Together.Console.AllItems.Any(i => i.id == "ship:shovel"), "Fairy Dust and the shovel are things to give");
            foreach (var w in new[] { "ships", "ship", "shipgive", "merchant", "harbors", "prices", "treasure", "map", "wind", "weather", "maker", "gift", "trains", "waypoint", "finds", "drone", "pets", "pet", "adopt", "people", "close", "couples", "homes", "restaurant" }) if (Together.Console.Find(w) == null) Say(false, $"there is no command '{w}'");
            Mark(); Do("spawn zzzqqq");
            Say(Since().Contains("no thing called"), $"a thing there isn't: {Since()}");
            Mark(); Do("remove");
            Say(Together.Console.Lines.Count > _mark, $"remove asks or says what to look at, and takes nothing: {Since()}");

            // ---- lines of one's own
            Do("alias hop echo hopped"); Mark(); Do("hop");
            Say(Since().Contains("hopped"), "alias: a command of my own");
            Mark(); Do("repeat 3 echo again");
            Say(Together.Console.Lines.Skip(_mark).Count(l => l.text == "again") == 3, "repeat 3: three times");
            Mark(); Do("echo first; wait 0.6; echo second");
            bool early = Since().Contains("second");
            yield return new WaitForSecondsRealtime(1.2f);
            Say(!early && Since().Contains("second"), "wait holds the rest of the line back, then it is done");
            Do("bind f7 echo pressed"); Do("unalias hop");
            Say(Together.Console.Binds.ContainsKey("f7") && ConsoleView.KeyOf("f7") == Key.F7 && ConsoleView.KeyOf("q") == Key.Q && ConsoleView.KeyOf("5") == Key.Digit5 && ConsoleView.KeyOf("escape") == null && ConsoleView.KeyOf("nosuchkey") == null, "bind: f7 has a line; keys are known by name, and Esc can't be taken");
            Do("unbind all");

            // ---- Tab
            var c1 = Together.Console.Complete("tp", 2).words; var c2 = Together.Console.Complete("size m", 6).words; var c3 = Together.Console.Complete("set grav", 8).words; var c4 = Together.Console.Complete("spawn pool_c", 12).words; var c5 = Together.Console.Complete("echo a; fre", 11).words;
            Say(c1.Contains("tp") && c2.Contains("me") && c3.SequenceEqual(new[] { "gravity" }) && (thing != "pool_cue" || c4.Contains("pool_cue")) && c5.Contains("freeze"), $"Tab finds commands, people, variables and things ({c1.Count}, {c2.Count}, {c3.Count}, {c4.Count}, {c5.Count})");

            // ---- the time of day
            var moods = Object.FindFirstObjectByType<Together.World.MoodController>();
            if (moods != null)
            {
                Do("time night"); yield return new WaitForSeconds(4f);
                Say(moods.Current == "night", $"time night: it is {moods.Current}");
                Do("time day"); yield return new WaitForSeconds(4f);
            }
            else Say(true, "(no sky in this scene to change)");

            // ---- the guide
            var page = HelpBook.Get("console");
            string plain = page != null ? HelpBook.Plain(page) : "";
            Say(page != null && plain.Contains("tp [who] where") && plain.Contains("gravity") && !plain.Contains("{") && HelpBook.Find("console").Take(2).Any(t => t.id == "console"), $"the guide has the console's page, with every command on it ({plain.Length} letters), and search finds it");

            // ---- the window
            ConsoleView.Show(true); yield return null; yield return null;
            Say(ConsoleView.Open && ConsoleView.HasKeys && NetGame.ChatHasKeys && me.inputCaptured, "the window opens, and the keyboard is its alone");
            ConsoleView.TypeForTest("hel"); ConsoleView.KeyForTest(Key.Tab);
            Say(ConsoleView.Line == "help ", $"hel and Tab: \"{ConsoleView.Line}\"");
            int before = Together.Console.Lines.Count;
            ConsoleView.KeyForTest(Key.Enter); yield return null;
            Say(Together.Console.Lines.Count > before + 5 && ConsoleView.Line == "", $"Enter runs it: {Together.Console.Lines.Count - before} lines said");
            ConsoleView.KeyForTest(Key.UpArrow);
            Say(ConsoleView.Line == "help", $"Up brings the line back: \"{ConsoleView.Line}\"");
            ConsoleView.KeyForTest(Key.Backspace); ConsoleView.KeyForTest(Key.Home); ConsoleView.TypeForTest("x"); ConsoleView.KeyForTest(Key.End);
            Say(ConsoleView.Line == "xhel" && ConsoleView.Caret == 4, $"Backspace, Home, a letter, End: \"{ConsoleView.Line}\"");
            for (int i = 0; i < 4; i++) ConsoleView.KeyForTest(Key.Backspace);
            ConsoleView.TypeForTest("fl"); ConsoleView.KeyForTest(Key.Tab); string first = ConsoleView.Line; ConsoleView.KeyForTest(Key.Tab);
            Say(first.StartsWith("fl") && ConsoleView.Line.StartsWith("fl") && ConsoleView.Line != first, $"fl and Tab twice goes through what it could be: \"{first}\", then \"{ConsoleView.Line}\"");
            yield return null; yield return null; Canvas.ForceUpdateCanvases(); yield return null;
            Look.Testing = true;
            var wrong = new List<string>(); int seen = Look.Faults(wrong.Add);
            foreach (var w in wrong.Distinct().Take(20)) Debug.Log("[ConsoleTest] WRONG: the window: " + w);
            Say(wrong.Count == 0 && seen >= 5, $"the window: {seen} pieces of writing looked at, {wrong.Distinct().Count()} not of the game's look");
            ConsoleView.KeyForTest(Key.Escape); yield return null;
            Say(!ConsoleView.Open && !me.inputCaptured, "Esc puts it away and gives the keys back");
            // (her report of 2026-12-31: moved somewhere with it while the big map was open, and no key worked any more)
            BigMap.Open(me); yield return null; yield return null; yield return null; ConsoleView.Show(true); yield return null; yield return null; BigMap.Shut(); yield return null; ConsoleView.Show(false); yield return null; yield return null; yield return null;
            Say(BigMap.Now == null && !ConsoleView.Open && !me.inputCaptured, "the big map shut while the console was open: the keys are given back");
            BigMap.Open(me); yield return null; yield return null; yield return null; ConsoleView.Show(true); yield return null; yield return null; ConsoleView.Show(false); yield return null;
            Say(BigMap.Now != null && me.inputCaptured, "the console opened and shut over the big map: the map still has them"); BigMap.Shut(); yield return null; yield return null; yield return null; Say(!me.inputCaptured, "and gives them back when it is shut");
            yield return null; yield return null;
            Say(!NetGame.ChatHasKeys, "two frames on, the keyboard is the game's again");
        }

        // ------------------------------------------------------------------ two games

        IEnumerator WaitFor(System.Func<bool> ok, float most) { for (float t = 0; t < most && !ok(); t += Time.unscaledDeltaTime) yield return null; }

        IEnumerator Host()
        {
            var net = NetGame.Instance;
            yield return WaitFor(() => net != null && net.InRoom && Together.Console.People().Count >= 2, 120f);
            Say(Together.Console.People().Count >= 2, $"a guest came in: {string.Join(", ", Together.Console.People().Select(p => p.name))}");
            if (Together.Console.People().Count < 2) yield break;
            yield return new WaitForSeconds(30f);      // (the guest's own test starts some seconds after it is in: it must be watching before anything is done to it)
            var me = Me; var bee = Together.Console.People().First(p => p.id != Together.Console.Me);
            var body = Together.Console.BodyOf(bee.id);
            // the guest's log says what reached it; here: what this game saw of it
            Do("set gravity 0.5");
            Do($"tp {bee.name} 2 30 2"); Do($"fly {bee.name} on");
            yield return new WaitForSeconds(4f);
            Say(body != null && (body.position - new Vector3(2, 30, 2)).magnitude < 3f, $"tp {bee.name} 2 30 2, flying: this game sees them at {(body != null ? body.position.ToString("0.0") : "nowhere")}");
            Do($"size {bee.name} 3");
            yield return new WaitForSeconds(4f);
            Say(body != null && Mathf.Abs(body.localScale.y - 3f) < 0.3f, $"size {bee.name} 3: this game sees them {(body != null ? body.localScale.y : 0):0.0} times their size");
            Do($"bring {bee.name}"); Do($"fly {bee.name} off");
            yield return new WaitForSeconds(4f);
            Say(body != null && (body.position - me.transform.position).magnitude < 4f, $"bring: they are {(body != null ? (body.position - me.transform.position).magnitude : -1):0.0} m from me");
            Do($"freeze {bee.name}"); Do($"tell {bee.name} hello from the console"); Do($"invisible {bee.name} on");
            yield return new WaitForSeconds(3f);
            Say(body != null && body.GetComponentsInChildren<Renderer>().All(r => !r.enabled), "invisible: none of them is drawn here");
            Do($"invisible {bee.name} off"); Do($"unfreeze {bee.name}"); Do($"size {bee.name} off");
            yield return new WaitForSeconds(3f);
            Debug.Log("[ConsoleTest] host: before leave");      // (the guest tries the console about now, and is refused)
            yield return new WaitForSeconds(6f);
            Mark(); Do($"op {bee.name}");
            yield return new WaitForSeconds(10f);      // (the guest types: size me 2, kick, set gravity 0.25)
            Say(body != null && Mathf.Abs(body.localScale.y - 2f) < 0.25f, $"with leave, the guest's 'size me 2' was done as them: {(body != null ? body.localScale.y : 0):0.0} times their size");
            Say(Mathf.Abs(FirstPersonController.ConsoleGravity - 0.25f) < 0.001f, $"with leave, the guest's 'set gravity 0.25' changed it here: {FirstPersonController.ConsoleGravity:0.00}");
            Say(Together.Console.People().Count >= 2, "the guest's 'kick' sent nobody out");
            Do($"deop {bee.name}"); Do("reset all"); Do($"undoall {bee.name}");
            yield return new WaitForSeconds(4f);
        }

        IEnumerator Guest()
        {
            var net = NetGame.Instance; var me = Me;
            yield return WaitFor(() => net != null && net.InRoom && !net.IsHost, 60f);
            Say(net != null && net.InRoom && !net.IsHost, "in the host's room");
            Say(!Together.Console.Allowed, "a guest has no console");
            yield return WaitFor(() => (me.transform.position - new Vector3(2, 30, 2)).magnitude < 3f && me.ConsoleFly, 40f);
            Say((me.transform.position - new Vector3(2, 30, 2)).magnitude < 3f && me.ConsoleFly, $"the host's tp and fly reached me: at {me.transform.position.ToString("0.0")}, flying {me.ConsoleFly}");
            Say(Mathf.Abs(FirstPersonController.ConsoleGravity - 0.5f) < 0.001f, $"the host's gravity reached me: {FirstPersonController.ConsoleGravity:0.00}");
            yield return WaitFor(() => Mathf.Abs(me.Size - 3f) < 0.1f, 12f);
            Say(Mathf.Abs(me.Size - 3f) < 0.1f, $"the host's size 3: I am {me.Size:0.0}");
            yield return WaitFor(() => me.ConsoleFrozen, 15f);
            Say(me.ConsoleFrozen && !me.ConsoleFly, "brought, set down and held still");
            yield return WaitFor(() => !me.ConsoleFrozen && me.ConsoleSize == 0, 15f);
            Say(!me.ConsoleFrozen && me.ConsoleSize == 0, "let go, my own size");
            // no leave yet: nothing I type is done
            Mark(); Do("size me 5"); yield return new WaitForSeconds(2f);
            Say(Since().Contains("Only the host has the console") && me.ConsoleSize == 0, $"without leave: {Since()}");
            yield return WaitFor(() => Together.Console.Allowed, 30f);
            Say(Together.Console.Allowed, "the host gave me leave");
            Mark(); Do("size me 2"); Do("kick Ann"); Do("set gravity 0.25");
            yield return WaitFor(() => Mathf.Abs(me.Size - 2f) < 0.1f && Mathf.Abs(FirstPersonController.ConsoleGravity - 0.25f) < 0.001f, 8f);
            Say(Mathf.Abs(me.Size - 2f) < 0.1f, $"with leave, 'size me 2' is done by the host's game, as me: {me.Size:0.0}");
            Say(Mathf.Abs(FirstPersonController.ConsoleGravity - 0.25f) < 0.001f, $"with leave, 'set gravity 0.25': {FirstPersonController.ConsoleGravity:0.00}");
            Say(Since().Contains("Only the host can use kick"), $"but never 'kick': {Since()}");
            yield return WaitFor(() => !Together.Console.Allowed && me.ConsoleSize == 0 && Mathf.Abs(FirstPersonController.ConsoleGravity - 1f) < 0.001f, 20f);
            Say(!Together.Console.Allowed && me.ConsoleSize == 0 && Mathf.Abs(FirstPersonController.ConsoleGravity - 1f) < 0.001f, "leave taken back, and everything as it was");
        }
    }
}
