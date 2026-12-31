using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.UI
{
    /// <summary>-tg-uitest: the game's one look. The look's own colours read on each other; cards show every word they
    /// are given however long (a sent message aside, which is its beginning); and on each screen there is no bare
    /// writing, no black or pale panel, nothing hard to read and nothing in another hand. Silent, no window; nothing
    /// of hers read or saved.</summary>
    public class LookTest : MonoBehaviour
    {
        public static string Role() => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-uitest") >= 0 ? "on" : null;
        int _bad;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[UiTest] {(ok ? "ok" : "WRONG")}: {s}"); }

        // Tab raises and lowers the phone as well as P (asked for on 2026-12-24); in a paint fight Tab is the scores
        void PhoneKeys()
        {
            var tab = Together.Player.Controls.Bind.K(UnityEngine.InputSystem.Key.Tab);
            var p = Together.Player.Controls.Bind.K(UnityEngine.InputSystem.Key.P);
            var f = Together.Player.Controls.Bind.K(UnityEngine.InputSystem.Key.F);
            var none = Together.Player.Controls.Bind.None;
            var def = System.Array.Find(Together.Player.Controls.All, a => a.id == "phone").defaults;
            Say(def[0].Same(p) && def[1].Same(tab), $"the phone's keys are P and Tab ({Together.Player.Controls.Describe(def)})");
            Say(System.Array.Find(Together.Player.Controls.All, a => a.id == "scores").defaults[0].Same(tab), "the paint fight's scores are still on Tab");
            bool Counts(Together.Player.Controls.Bind b, bool typing, bool taken, bool fight) => Together.Phone.PhoneDevice.Counts(b, typing, taken, fight);
            Say(Counts(tab, false, false, false) && Counts(p, false, false, false), "walking about, Tab and P both work the phone");
            Say(!Counts(tab, false, false, true) && Counts(p, false, false, true), "in a paint fight Tab is left to the scores and P still works the phone");
            Say(Counts(tab, true, true, false) && !Counts(p, true, true, false), "typing on the phone, P is a letter and Tab puts the phone away");
            Say(!Counts(tab, false, true, false) && !Counts(p, false, true, false), "typing at a computer, neither touches the phone");
            var old = Together.Player.Controls.OlderForTest(null, none, none, "phone", null, out string told);
            Say(old[0].Same(p) && old[1].Same(tab) && told == "", $"controls saved before today get Tab as the phone's second key, with nothing to tell (told: '{told}')");
            old = Together.Player.Controls.OlderForTest("phone", p, f, "phone", null, out told);
            Say(old[1].Same(f) && told == null, "a second key somebody chose for the phone is left alone");
            old = Together.Player.Controls.OlderForTest("inventory", tab, none, "phone", null, out told);
            Say(!old[1].IsSet && told == null, "somebody who put Tab on one of the game's own actions keeps it there");
            old = Together.Player.Controls.OlderForTest("phone", tab, none, "phone", null, out told);
            Say(!old[1].IsSet && told == null, "a phone already on Tab is not given it twice");
            // her own case: Tab on an action of her own making (her click of 2026-12-24 takes it off)
            var own = new Together.Player.Controls.Custom { name = "My action 1" };
            own.binds[0] = tab; own.binds[1] = f;
            own.steps.Add(new Together.Player.Controls.Step { kind = "emote", text = "dance" });
            old = Together.Player.Controls.OlderForTest(null, none, none, "phone", own, out told);
            Say(old[1].Same(tab) && !own.binds[0].IsSet && own.binds[1].Same(f) && own.steps.Count == 1 && told != null && told.Contains("My action 1"),
                $"Tab on an action of the player's own goes to the phone; the action keeps its steps and its other key, and they are told: '{told}'");
        }

        IEnumerator Scan(string where)
        {
            yield return null; yield return null; Canvas.ForceUpdateCanvases(); yield return null;
            var wrong = new List<string>(); int seen = Look.Faults(wrong.Add);
            foreach (var w in wrong.Distinct().Take(40)) Debug.Log($"[UiTest] WRONG: {where}: {w}");
            _bad += wrong.Distinct().Count();
            Say(wrong.Count == 0, $"{where}: {seen} pieces of writing looked at, {wrong.Distinct().Count()} not of the game's look");
        }

        /// <summary>The guide: every page whole and true to the game (each key it names is a real control, each
        /// "see also" a real page), search finds the page a person means, and the menu's Help page shows them.</summary>
        IEnumerator HelpChecks(MainMenu menu)
        {
            var all = HelpBook.All;
            var ids = new System.Collections.Generic.HashSet<string>(Together.Player.Controls.All.Select(a => a.id)) { "looks" };
            int badKey = 0, badAlso = 0, left = 0, empty = 0; string which = "";
            foreach (var t in all)
            {
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(t.body, @"\{k:([a-z_0-9]+)\}")) if (!ids.Contains(m.Groups[1].Value)) { badKey++; which += " " + t.id + ":" + m.Groups[1].Value; }
                foreach (var a in t.also) if (HelpBook.Get(a) == null) { badAlso++; which += " " + t.id + "->" + a; }
                string plain = HelpBook.Plain(t);
                if (plain.Contains("{") || plain.Contains("}") || plain.Contains("(no key)")) { left++; which += " " + t.id + ":unfilled"; }
                if (plain.Length < 150 || !HelpBook.Groups.Contains(t.group)) { empty++; which += " " + t.id + ":thin"; }
            }
            Say(all.Count >= 45 && all.Select(t => t.id).Distinct().Count() == all.Count, $"the guide has {all.Count} pages, each with its own name");
            Say(badKey == 0 && badAlso == 0 && left == 0 && empty == 0, $"every key a page names is a real control, every 'see also' a real page, nothing left unfilled, no page thin ({badKey}, {badAlso}, {left}, {empty}){which}");
            var asks = new (string q, string want)[] { ("befriend", "wild"), ("how do I make friends with an animal", "wild"), ("lift", "lifts"), ("fishing", "fishing"), ("fish tank", "fishkeeping"), ("pet name", "pets"), ("paint walls", "decorate"),
                ("money", "money"), ("buy food", "supermarket"), ("secret door", "doors"), ("invite code", "multiplayer"), ("unicycle", "toys"), ("chop", "cooking"), ("tea", "drinks"), ("trade", "trading"), ("drone", "drone"), ("pond", "pools"), ("keys", "settings"), ("bin", "rubbish"), ("trash", "rubbish"), ("elevator", "lifts"), ("mahjong", "mahjong") };
            int missed = 0; string how = "";
            foreach (var (q, want) in asks) { var f = HelpBook.Find(q); int at = f.FindIndex(t => t.id == want); if (at < 0 || at > 1) { missed++; how += $" '{q}' gave {(f.Count > 0 ? f[0].id : "nothing")} (wanted {want}, at {at})"; } }
            Say(missed == 0, $"search finds the page meant, first or second, for {asks.Length} things a person might type{how}");
            Say(HelpBook.Find("zzzqqq").Count == 0, "a word on no page finds nothing");
            // measurements: metric as written, or the US way, by the player's setting
            Units.ForTest = false;
            string asWritten = Units.Text("at least 6 m each way, 500 g, 30 km/h");
            Units.ForTest = true;
            string us = string.Join(" | ", new[] { "at least 6 m each way", "2 to 4 m wide", "40 cm deep", "500 g of flour", "2 kg", "330 ml", "2 l of milk", "oven at 180°C", "30 km/h     120 m up", "3 meters off", "1 meter", "1500 m away", "¢1.49 for 1 m", "bounce 4 of 7", "in 14 s", "v2026.12.18" }.Select(Units.Text));
            string usWant = "at least 20 ft each way | 6.6 to 13 ft wide | 16 in deep | 1.1 lb of flour | 4.4 lb | 11 fl oz | 2.1 qt of milk | oven at 356°F | 19 mph     394 ft up | 9.8 feet off | 3.3 feet | 0.93 mi away | ¢1.49 for 3.3 ft | bounce 4 of 7 | in 14 s | v2026.12.18";
            Say(asWritten == "at least 6 m each way, 500 g, 30 km/h" && us == usWant, $"measurements: metric stays as written; the US way: {us}" + (us == usWant ? "" : $" (MEANT: {usWant})"));
            string amounts = $"{Units.Length(2.5f)}, {Units.Length(0.4f)}, {Units.Distance(1400f)}, {Units.Speed(10f)}, {Units.Temperature(20f)}, {Units.Weight(250f)}, {Units.Volume(500f)}";
            Units.ForTest = false; string metric = $"{Units.Length(2.5f)}, {Units.Length(0.4f)}, {Units.Distance(1400f)}, {Units.Speed(10f)}, {Units.Temperature(20f)}, {Units.Weight(250f)}, {Units.Volume(500f)}";
            Say(amounts == "8.2 ft, 16 in, 0.87 mi, 22 mph, 68°F, 8.8 oz, 17 fl oz" && metric == "2.5 m, 40 cm, 1.4 km, 36 km/h, 20°C, 250 g, 500 ml", $"single amounts: {metric}; the US way: {amounts}");
            Units.ForTest = true; var page = HelpBook.Find("plan").FirstOrDefault(); string body = page != null ? HelpBook.Plain(page) : "";
            Units.ForTest = null;
            Say(body.Length > 0 && !System.Text.RegularExpressions.Regex.IsMatch(body, @"\d ?(m|cm|km)\b") && body.Contains(" ft"), $"a Help page read the US way has feet and no meters left ({(body.Length > 0 ? body.Substring(0, Mathf.Min(90, body.Length)).Replace("\n", " ") : "no page")}...)");
            Say(Units.Region.Length == 0 || Units.Region.Length == 2, $"this computer's region: {(Units.Region.Length > 0 ? Units.Region : "not known")}, so measurements start {(Units.RegionUS ? "US" : "metric")}; the setting reads \"{Units.ChoiceName}\"");
            string ans = HelpBook.Answer("how to befriend an animal");
            Say(ans.Contains("step well back") && ans.Contains("Pigeons"), "a companion asked how to befriend an animal gets the page, with what each animal eats (" + ans.Length + " letters)");
            Say(HelpBook.ForPhone().Count == all.Count, "the phone's Guide gets every page");

            var help = menu.Help;
            menu.OpenHelp("wild"); yield return null; yield return null;
            Say(help.Shown && help.Chosen == "wild" && help.Listed == all.Count, $"Help opens at a named page with every page listed ({help.Chosen}, {help.Listed})");
            yield return Scan("Help at 'Wild animals'");
            help.TestSearch("elevator"); yield return null; yield return null;
            Say(help.Chosen == "lifts" && help.Listed > 0 && help.Listed < all.Count, $"typing 'elevator' in the search box lists {help.Listed} pages and shows '{help.Chosen}'");
            yield return Scan("Help after a search");
            help.TestSearch("zzzqqq"); yield return null;
            Say(help.Listed == 0, "a word on no page lists none, and says so");
            yield return Scan("Help with nothing found");
            help.TestSearch(""); yield return null;
            foreach (var t in all) { help.TestChoose(t.id); yield return null; Look.Faults(w => Say(false, "Help page '" + t.id + "': " + w)); }
            Say(true, "every Help page shown in turn and looked at");
            menu.TestShow("main");
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; Look.Testing = true; yield return new WaitForSeconds(10f);
            var me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true;

            // ---- the look's own colours
            var pairs = new (string what, Color ink, Color on, float least)[]
            {
                ("writing on a panel", Look.Ink, Look.Plate, 4.5f), ("bright writing on a panel", Look.Bright, Look.Plate, 4.5f), ("writing on a card", Look.Ink, Look.Solid, 4.5f),
                ("writing on a row", Look.Ink, Look.Row, 4.5f), ("writing on a picture card", Look.Bright, Look.Tile, 4.5f), ("writing on a page", Look.Ink, Look.Deep, 4.5f),
                ("bright writing on what is chosen", Look.Bright, Look.Hot, 3f), ("a warning on a panel", Look.Warn, Look.Plate, 4.5f), ("the pink line on a card", Look.Edge, Look.Solid, 3f),
            };
            foreach (var p in pairs) Say(Look.Contrast(p.ink, p.on) >= p.least, $"{p.what}: {Look.Contrast(p.ink, p.on):0.0} to 1 (at least {p.least:0.0})");
            foreach (var (name, c) in new[] { ("panel", Look.Plate), ("card", Look.Solid), ("row", Look.Row), ("page", Look.Deep), ("picture card", Look.Tile) })
                Say(Mathf.Max(c.r, Mathf.Max(c.g, c.b)) > 0.25f && c.r > c.g + 0.1f && c.b > c.g + 0.1f, $"the {name} is plum, not black or gray ({c.r:0.00}, {c.g:0.00}, {c.b:0.00})");

            // ---- cards: every word
            Toasts.Quiet = false;
            string one = "Hold something, or look at it close by, to put it in your inventory.";
            string two = "The fox doesn't know you yet. Leave it something it likes to eat (plain meat, fish, egg, berries, apple or pear) on the ground and step well back.";
            string sent = string.Join(" ", Enumerable.Repeat("this is a long message somebody sent from their phone,", 8)) + " the end.";
            Toasts.Say("hand", one, "t1");
            Toasts.Tell("sparkle", "A heading long enough that it needs a second line of its own to be read", two, "t2", 30f);
            Toasts.Show(new Toasts.Toast { icon = "chat", title = "Bee", body = sent, phone = true, group = "t3", seconds = 30f });
            yield return null; yield return null; yield return null;
            var cards = Toasts.TestCards().ToList();
            Say(cards.Count == 3, $"{cards.Count} cards up");
            foreach (var c in cards)
            {
                bool message = c.given == sent;
                if (message) Say(c.shown.Length < c.given.Length && c.shown.EndsWith("…") && !c.shown.EndsWith(" …") && c.given.StartsWith(c.shown.TrimEnd('…')) && c.whole && c.inside, $"a sent message is shown as its beginning, cut between words ({c.shown.Length} of {c.given.Length} letters, ending \"{c.shown.Substring(c.shown.Length - 14)}\"), all of that drawn, inside its card ({c.height:0} high)");
                else Say(c.shown == c.given && c.whole && c.inside, $"what the game says is shown whole: {c.given.Length} letters, every one drawn ({c.whole}), inside its card ({c.inside}), the card {c.height:0} high");
            }

            // ---- in play: the line at the top, a game's hint, the cards
            for (int i = 0; i < 4; i++) { Readout.Say("Line strain ▮▮▮▮▮▮▯▯▯▯  It is running: ease off!", "Hold the shoot button to reel, let go to give line"); Games.GamesHub.Hint("Put a mug, a teapot, a bowl or a pot beside it to pour into.", 6f); yield return null; }
            Readout.Say("Line strain ▮▮▮▮▮▮▯▯▯▯  It is running: ease off!", "Hold the shoot button to reel, let go to give line");
            yield return Scan("in play (cards, the top line, a hint)");
            Games.GamesHub.Hint("", 0f);      // (gone at once: half faded, a later look reads its words without their panel)
            Toasts.Drop("t1"); Toasts.Drop("t2"); Toasts.Drop("t3"); yield return new WaitForSecondsRealtime(0.6f);      // (gone, not half faded, before the next look)

            // ---- the menu over the game, page by page
            var menu = MainMenu.Instance;
            if (menu != null)
            {
                menu.Open(true); yield return Scan("the menu in play");
                foreach (string page in menu.TestPages()) { menu.TestShow(page); yield return Scan("the menu's page '" + page + "'"); }
                yield return HelpChecks(menu);
                menu.Close();
            }
            else Say(false, "no menu");

            // ---- a first-time hint is a card, shown once
            Hints.Testing = true; Hints.Again();
            bool first = Hints.Once("uitest", "A wild pigeon", "Put food it likes on the ground and step well back.", "wild", 0f), second = Hints.Once("uitest", "A wild pigeon", "Again.", "wild", 0f);
            yield return new WaitForSecondsRealtime(0.8f);
            Say(first && !second, $"a hint is shown the first time and never again (first {first}, second {second})");
            yield return Scan("a first-time hint's card");
            Toasts.Drop("hint:uitest"); Hints.Testing = false; yield return new WaitForSecondsRealtime(0.6f);

            // ---- the inventory
            InventoryMenu.Open(); yield return Scan("the inventory"); InventoryMenu.Shut(); yield return null;

            // ---- build mode, each of its ways
            var build = BuildMode.Instance;
            if (build != null)
            {
                build.Toggle(); yield return new WaitForSeconds(0.5f);
                if (BuildMode.Active) { foreach (string mode in build.TestModes()) { build.TestMode(mode); yield return new WaitForSeconds(0.3f); yield return Scan("build mode: " + mode); } build.Toggle(); }
                else Say(false, "build mode did not open");
            }
            else Say(false, "no build mode");

            PhoneKeys();
            Debug.Log($"[UiTest] done: {_bad} wrong");
        }
    }
}
