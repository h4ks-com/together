using System;
using System.Collections.Generic;
using System.Linq;
using Together.Player;
using UnityEngine;

namespace Together.UI
{
    /// <summary>First-time hints (her answer of 2026-12-22: "yes, first time"): the first time a situation comes up,
    /// one card says what to do there and which keys do it, and where the whole page is. Each is shown once ever.
    /// They are cards (toasts) in the game's look, never writing loose on the screen. Game settings turns them off
    /// and can show them all again. A game with no window (tests, a companion's own copy) shows none and keeps nothing.</summary>
    public static class Hints
    {
        const string PrefOn = "tg.hints.on", PrefSeen = "tg.hints.seen";
        /// <summary>A test that wants hints: they show, and nothing is kept on this computer.</summary>
        public static bool Testing;
        static bool Kept => !Application.isBatchMode && !Testing;
        static HashSet<string> _seen;
        static float _last = -99f;
        /// <summary>For checking: the hints given in this game, in order.</summary>
        public static readonly List<string> Given = new List<string>();

        public static bool On
        {
            get => Testing || (!Application.isBatchMode && PlayerPrefs.GetInt(PrefOn, 1) == 1);
            set { if (Kept) { PlayerPrefs.SetInt(PrefOn, value ? 1 : 0); PlayerPrefs.Save(); } }
        }

        static HashSet<string> Seen
        {
            get
            {
                if (_seen == null) _seen = new HashSet<string>(Kept ? PlayerPrefs.GetString(PrefSeen, "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries) : new string[0]);
                return _seen;
            }
        }

        /// <summary>How many of the hints have been shown on this computer.</summary>
        public static int SeenCount => Seen.Count;

        /// <summary>Every hint may be shown once more.</summary>
        public static void Again()
        {
            Seen.Clear(); _last = -99f;
            if (Kept) { PlayerPrefs.DeleteKey(PrefSeen); PlayerPrefs.Save(); }
        }

        public static string K(string action) => Controls.Name(action);

        /// <summary>Shows a hint if it has never been shown (and no other hint came up in the last while: they
        /// don't pile up; one not shown now is tried again while its situation lasts). True when it was shown.</summary>
        public static bool Once(string id, string title, string body, string topic = null, float gap = 18f)
        {
            if (!On || Seen.Contains(id)) return false;
            if (Time.unscaledTime - _last < gap) return false;
            _last = Time.unscaledTime;
            Seen.Add(id); Given.Add(id);
            if (Kept) { PlayerPrefs.SetString(PrefSeen, string.Join("|", Seen)); PlayerPrefs.Save(); }
            var page = topic != null ? HelpBook.Get(topic) : null;
            Toasts.Show(new Toasts.Toast
            {
                icon = "sparkle", title = title, body = body, group = "hint:" + id, seconds = 9f,
                open = page != null ? () => MainMenu.Instance?.OpenHelp(page.id) : (Action)null,
                openWords = page != null ? $"More: {K("menu")}, then Help, '{page.title}'. (Hints can be turned off in Game settings.)" : null,
            });
            return true;
        }

        /// <summary>Looks, twice a second, for the situations that have a hint.</summary>
        public class Watcher : MonoBehaviour
        {
            FirstPersonController _me;
            float _next, _playing;

            void Update()
            {
                using var tookHere = Hitches.Took("screens on top");
                if (!On || Time.unscaledTime < _next) return;
                _next = Time.unscaledTime + 0.5f;
                var menu = MainMenu.Instance;
                if (LoadingScreen.Up || (menu != null && menu.IsOpen)) return;
                if (_me == null) _me = FindFirstObjectByType<FirstPersonController>();
                if (_me == null || _me.aiDriven) return;
                _playing += 0.5f;
                if (_playing < 4f) return;
                Vector3 at = _me.transform.position;

                if (Once("welcome", "New here?", $"Press {K("menu")} and choose Help: there is a page for everything in the game, and a search box. The same pages are the Guide app on your phone ({K("phone")}).", "start", 0f)) return;

                if (Together.Build.BuildMode.Active)
                {
                    Once("build", "Build mode", $"Pick a thing from the drawer below and click where it goes, or click anything in the house to move it. The tabs on top are Things, Decorate, Floor plan, Street and Pools. {K("build")} leaves.", "building");
                    return;
                }
                var phone = Together.Phone.PhoneDevice.Local;
                if (phone != null && phone.Up)
                {
                    Once("phone", "Your phone", $"The mouse works its screen. Its apps are the stores, the bank, your pets and the lights; the Guide app explains everything in the game. {K("phone")} puts it away.", "phone");
                    return;
                }
                if (_me.Swimming) { Once("swim", "Swimming", $"{K("jump")} rises and {K("dive")} sinks. Walk out at a shallow edge or the steps.", "moving"); return; }

                // what is in my hand
                var tool = Together.Games.Holder.Current;
                var held = Hands.Instance != null ? Hands.Instance.Held : null;
                if (tool != null && tool.rod) Once("rod", "A fishing rod", $"Look at water and press {K("fire")} to cast. When the float goes right under, press {K("fire")} at once to hook the fish, then hold it to reel. Ease off while the fish runs.", "fishing");
                else if (tool != null && tool.wand) Once("sparkler", "A sparkler", $"{K("use")} lights it. Then look about: its tip draws in the air, and the line stays for some four seconds. Write a name, or a heart.", "fireworks");
                else if (tool != null && tool.IsCue) Once("cue", "A pool cue", $"At the table, hold {K("fire")}, pull the mouse back, then push it forward: the faster the push, the harder the shot. {K("use")} on the rack hangs the cue back.", "pool");
                else if (tool != null && tool.gun != null) Once("gun", "A " + tool.gun.name, $"{K("fire")} shoots; with a paint gun {K("paint_colour")} changes the color. Nobody is hurt. When it is empty, hang it back on the gun rack to fill it.", "paintguns");
                else if (held != null && held.GetComponent<Together.Cooking.FoodItem>() != null)
                    Once("food", "Food in your hand", $"{K("use")} on a pan adds it, on the chopping board chops it. What can be eaten as it is, {K("use")} eats. Put down outdoors with {K("take")}, it may bring a wild animal.", "cooking");
                else if (held != null) Once("carry", "Carrying", $"{K("take")} again sets it down where you look. Hold {K("turn_held")} and move the mouse to turn it. {K("grab")} throws it, and {K("stow")} puts it in your inventory.", "hands");

                // what is near me
                Together.Animals.Creature wild = null; float best = 10f * 10f;
                foreach (var c in Together.Animals.Creature.All)
                {
                    if (c == null || !c.gameObject.activeInHierarchy || c.petName != null || c.species == null) continue;
                    float d = (c.transform.position - at).sqrMagnitude;
                    if (d < best) { best = d; wild = c; }
                }
                if (wild != null && wild.species.Fed && Once("wild", "A wild " + wild.species.name, $"Don't walk up to it: it will be off. Put food it likes ({wild.species.Eats}) on the ground with {K("take")} and step well back. Fed often enough, it becomes your pet.", "wild")) return;

                var shop = Together.Build.ShopFloor.Current;
                if (shop != null && shop.Inside(at)) { Once("shop", "The supermarket", $"Take a basket or a cart by the door. {K("use")} on something on a shelf puts it in. Pay at a self-checkout, or at a register when someone is serving.", "supermarket"); return; }

                if (tool == null && Near(Together.Games.PoolTable.All, at, 3f)) Once("pooltable", "A pool table", $"Take a cue from the cue rack with {K("use")}. {K("use")} on the table, then again, racks the balls for a new game.", "pool");
                else if (Near(Together.Fireworks.FireBox.All, at, 3.5f)) Once("fireworks", "A box of fireworks", $"{K("use")} opens it: draw pictures or pick them, and they go up as stars. {K("fire")} lights it, and it plays the show it was last in. It needs open sky.", "fireworks");
                else if (Near(Together.Games.MahjongTable.All, at, 2.5f)) Once("mahjong", "A mahjong table", $"{K("use")} at a free side of the table sits you in. The table plays any empty side.", "mahjong");
                else if (Near(Together.Games.ChessBoard.All, at, 5f)) Once("chess", "Giant chess", $"Push a piece by walking into it. {K("use")} on the board, then again, sets every piece back.", "chess");
                else if (Near(Together.Build.LiftCar.All, at, 3.5f)) Once("lift", "An elevator", $"Look at the button by its door and press {K("use")} to call it. Inside, {K("use")} on the button for your floor.", "lifts");
            }

            static bool Near<T>(List<T> all, Vector3 at, float within) where T : Component
            {
                foreach (var x in all) if (x != null && x.gameObject.activeInHierarchy && (x.transform.position - at).sqrMagnitude < within * within) return true;
                return false;
            }
        }
    }
}
