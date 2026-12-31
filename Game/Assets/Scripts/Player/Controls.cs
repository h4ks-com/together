using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Together.Player
{
    /// <summary>
    /// Every control in the game, rebindable. Each action has two bindings (a main one and a second), and a binding can
    /// be any keyboard key, any of the mouse's buttons (left, right, middle, back, forward) or a turn of the wheel.
    /// Players can also make their own actions: a named list of steps (say a line, do an emote, press one of the
    /// game's own actions, wait) run from one button. Everything is saved on this computer.
    /// </summary>
    public static class Controls
    {
        public enum Kind { None, Key, Mouse, WheelUp, WheelDown }

        [Serializable]
        public struct Bind
        {
            public Kind kind;
            public int code;      // Key number, or mouse button 0 left, 1 right, 2 middle, 3 back, 4 forward
            public bool alt;      // a key pressed with Alt held (Alt+1): a different binding from the key alone
            public static Bind K(Key k) => new Bind { kind = Kind.Key, code = (int)k };
            public static Bind Alt(Key k) => new Bind { kind = Kind.Key, code = (int)k, alt = true };
            public static Bind M(int b) => new Bind { kind = Kind.Mouse, code = b };
            public static readonly Bind None = new Bind();
            public bool IsSet => kind != Kind.None;
            public bool Same(Bind o) => kind == o.kind && code == o.code && alt == o.alt;
        }

        public class Action
        {
            public string id, label, help;
            public Bind[] defaults;
            public bool hostOnly, hold;
        }

        /// <summary>The game's own actions, in the order the Controls page lists them.</summary>
        // (before All: what stands first here is made first)
        static readonly string[] EmoteNames = { "wave", "nod", "shake head", "dance", "chat away", "crouch", "kneel", "faint", "bonk", "jump", "roll", "playful punch", "magic", "pick up" };
        public static readonly Action[] All =
        {
            A("forward", "WALK FORWARD", "", Bind.K(Key.W), Bind.K(Key.UpArrow)),
            A("back", "WALK BACK", "", Bind.K(Key.S), Bind.K(Key.DownArrow)),
            A("left", "STEP LEFT", "", Bind.K(Key.A), Bind.K(Key.LeftArrow)),
            A("right", "STEP RIGHT", "", Bind.K(Key.D), Bind.K(Key.RightArrow)),
            A("run", "RUN (HOLD)", "", Bind.K(Key.LeftShift), Bind.K(Key.RightShift)),
            A("jump", "JUMP (HOLD TO FLIP)", "Hold it and the mouse turns you over in the air: forwards, backwards, sideways; step left or right twists. Land near your feet or go down in a heap", Bind.K(Key.Space)),
            A("dive", "SWIM DOWN (HOLD)", "In the water: sink. Jump rises; looking down and swimming dives too", Bind.K(Key.LeftCtrl)),
            A("foot_left", "LEFT FOOT (HOLD)", "Tap to kick where you look; hold, and the mouse swings the foot", Bind.K(Key.Z)),
            A("foot_right", "RIGHT FOOT (HOLD)", "Tap to kick where you look; hold, and the mouse swings the foot", Bind.K(Key.X)),
            A("use", "USE", "Sit, hug someone, stand up, open or shut a door, put on a jacket, switch a radio's station", Bind.K(Key.E)),
            A("take", "PICK UP / PUT DOWN", "Look at a thing and press: your hand takes it and it follows where you look. Press again to set it down where you are looking (or hold the key, and let go to put it down)", Bind.K(Key.R)),
            A("turn_held", "TURN WHAT YOU CARRY (HOLD)", "While carrying: the mouse turns the thing in your hand", Bind.K(Key.T)),
            A("hang", "HANG JACKET UP / WINGS OFF", "Wings come off first, then shoes, then gloves, then the jacket", Bind.K(Key.G)),
            A("inventory", "INVENTORY", "What you have with you, up to ten things: look at them, take them out, eat them, put them on", Bind.K(Key.I)),
            A("stow", "PUT IN INVENTORY", "What you are holding, or what you look at close by, goes into your inventory", Bind.K(Key.K)),
            A("trade", "TRADE", "Look at somebody near you to ask them, or agree when they ask you; while the cloth is down, roll it up", Bind.K(Key.N)),
            A("orb", "GATHER LIGHT (HOLD)", "With the comet gloves on: hold to gather a ball of light, bigger the longer you hold; let go to throw it where you look", Bind.K(Key.F)),
            A("power", "USE A POWER", "At the wheel of a ship: the list of orders. With one of the twenty things to wear on: uses the chosen one's power; some are held (the goggles), some pressed", Bind.K(Key.Q)),      // Together.Wear.Wearables
            A("next_power", "NEXT POWER", "Chooses which worn thing the power key uses, when you wear more than one", Bind.K(Key.O)),
            A("hands", "USE YOUR HANDS (HOLD)", "The mouse moves your hand, the wheel reaches, the grab button closes it", Bind.M(1)),
            A("grab", "CLOSE HAND (HOLD)", "While using your hands: grab, carry, throw on release. While carrying something you picked up: throw it", Bind.M(0)),
            A("mahjong", "PLAY A MAHJONG TILE", "Sitting in at a mahjong table: throw the tile you point at, or choose a token over your tiles (E does too)", Bind.M(0)),
            A("fire", "SHOOT / CUE STROKE (HOLD)", "With a paint or confetti gun: shoot. With a cue at a pool table: hold, pull the mouse back, push it forward. At a box of fireworks: light it", Bind.M(0)),
            A("paint_colour", "NEXT PAINT COLOR / SCOPE NEARER, FURTHER", "With a paint gun in your hand. Looking through a scope, the wheel sets how far in it looks", new Bind { kind = Kind.WheelUp }, new Bind { kind = Kind.WheelDown }),
            A("aim", "AIM / SCOPE (HOLD)", "With a paint gun in your hand: it comes up to your eye and shoots truer. A rifle's scope fills the view; Run holds your breath", Bind.M(1)),
            A("reload", "LOAD THE GUN AGAIN", "With a paint gun in your hand: loads it from the pouch of paint you carry", Bind.K(Key.R)),
            A("fight", "PAINT FIGHT: OPEN OR JOIN", "Opens a paint fight for everyone to join, or joins the one that is open. Again to leave it", Bind.K(Key.J)),
            A("scores", "PAINT FIGHT: SCORES (HOLD)", "", Bind.K(Key.Tab)),
            A("hand_left", "LEFT HAND", "While using your hands; with the right hand's key held, both", Bind.K(Key.Q)),
            A("hand_right", "RIGHT HAND", "While using your hands; with the left hand's key held, both", Bind.K(Key.E)),
            A("phone", "PHONE", "Raise or lower your phone; while it's up, the mouse uses its screen. Tab puts it away even while you type on it. In a paint fight Tab is the scores", Bind.K(Key.P), Bind.K(Key.Tab)),
            A("autopilot", "FLYING: AUTOPILOT", "At the wheel of a ship: she holds her course by herself. In the air (shoes, wings, plane wings, the helicopter hat, the flying bicycle): holds the speed and direction you have, so your hands are free for the phone. Again, or any flying key, takes it back", Bind.K(Key.U)),
            A("map", "MAP", "The whole island, with everybody you may see on it. Click a spot, a person or a place for a waypoint; drag and the wheel move it. Again, or Esc, closes it", Bind.K(Key.M)),
            A("waypoint", "WAYPOINT ON WHAT YOU LOOK AT", "A waypoint on the person, animal or thing in the middle of your view (it follows them), or on that spot of the ground. On something already marked: takes its waypoint away", Bind.K(Key.Period)),
            A("waypoint_clear", "CLEAR ALL WAYPOINTS", "", Bind.K(Key.Comma)),
            A("drone_view", "DRONE: FILL THE SCREEN", "While your camera drone is up: its picture over the whole screen, and back to the phone", Bind.K(Key.Y)),
            A("lock", "LOCK / UNLOCK DOOR", "Host only", Bind.K(Key.L)),
            A("camera", "CAMERA VIEW", "First person, or behind your head. The mouse wheel does it too: the camera nearer and further, all the way in to your own eyes", Bind.K(Key.C)),
            A("cine", "CINEMATIC CAMERA", "You are filmed like a race: each camera stands still at its own spot and turns to follow you, then the next one ahead takes over. Black bars, and everything else on the screen is put away. You go on walking, riding and flying. This key again, the mouse, or any key that is not for moving, talking or typing gives your own camera back", Bind.K(Key.F6)),
            A("look", "LOOK AROUND (HOLD)", "Look over your shoulder while your body stays as it is and walks on the way it faces; let go and the view comes back. (Behind your head, the camera always goes all around you while you stand)", Bind.M(2)),
            A("handstand", "HANDSTAND", "Kick up onto your hands and keep your balance with the mouse; the walking keys walk you on your hands; again to come down", Bind.K(Key.H)),
            A("build", "BUILD MODE", "Host only: rearrange the house, add furniture", Bind.K(Key.B)),
            A("talk", "TALK (HOLD)", "Hold to talk when the microphone is set to Hold", Bind.K(Key.V)),
            A("mic", "MICROPHONE OPEN / HOLD", "Switch between an open microphone and hold to talk"),
            A("chat", "TYPE A LINE", "Type, then this again to send", Bind.K(Key.Enter), Bind.K(Key.NumpadEnter)),
            A("mood_day", "DAY", "Host only", Bind.K(Key.F1)),
            A("mood_dusk", "DUSK", "Host only", Bind.K(Key.F2)),
            A("mood_night", "NIGHT", "Host only", Bind.K(Key.F3)),
            A("mood_eerie", "EERIE", "Host only", Bind.K(Key.F4)),
            A("light_before", "OLD LIGHT / NEW LIGHT", "Shows the light as it was before, to compare; again brings the new light back", Bind.K(Key.F5)),
            A("console", "CONSOLE", "Host only: a line to type commands on (teleport, sizes, the game's own numbers). help in it lists them all", Bind.K(Key.Backquote), Bind.K(Key.F10)),
            A("menu", "MENU", "Esc always opens the menu as well", Bind.K(Key.Escape)),
            // the emotes, each on a key of its own: the number row, then Alt with the number row
            E(0, Bind.K(Key.Digit1)), E(1, Bind.K(Key.Digit2)), E(2, Bind.K(Key.Digit3)), E(3, Bind.K(Key.Digit4)), E(4, Bind.K(Key.Digit5)),
            E(5, Bind.K(Key.Digit6)), E(6, Bind.K(Key.Digit7)), E(7, Bind.K(Key.Digit8)), E(8, Bind.K(Key.Digit9)), E(9, Bind.K(Key.Digit0)),
            E(10, Bind.Alt(Key.Digit1)), E(11, Bind.Alt(Key.Digit2)), E(12, Bind.Alt(Key.Digit3)), E(13, Bind.Alt(Key.Digit4)),
        };
        static Action E(int i, Bind key) => A("emote_" + i, "EMOTE: " + EmoteNames[i].ToUpperInvariant(), "", key);
        /// <summary>The emote an action id stands for ("emote_3"), or null.</summary>
        public static string EmoteOf(string id) => id != null && id.StartsWith("emote_") && int.TryParse(id.Substring(6), out int i) && i >= 0 && i < EmoteNames.Length ? EmoteNames[i] : null;

        static Action A(string id, string label, string help, params Bind[] d)
        {
            var b = new Bind[2];
            for (int i = 0; i < d.Length && i < 2; i++) b[i] = d[i];
            return new Action { id = id, label = label, help = help, defaults = b, hostOnly = help.StartsWith("Host"), hold = label.Contains("HOLD") };
        }

        /// <summary>Things a custom action can make your avatar do.</summary>
        public static string[] Emotes => EmoteNames;

        // ------------------------------------------------------------------ custom actions

        [Serializable]
        public class Step
        {
            public string kind = "say";     // say, emote, do, wait
            public string text = "";        // say: the line; emote: which; do: an action id
            public float seconds = 1f;      // wait
        }

        [Serializable]
        public class Custom
        {
            public string name = "My action";
            public Bind[] binds = new Bind[2];
            public List<Step> steps = new List<Step>();
        }

        [Serializable]
        class Saved
        {
            public List<string> ids = new List<string>();
            public List<Bind> first = new List<Bind>();
            public List<Bind> second = new List<Bind>();
            public List<Custom> custom = new List<Custom>();
            public int version;     // 1: the phone has Tab as its second key
        }
        const int Version = 1;

        static Dictionary<string, Bind[]> _map;
        public static List<Custom> CustomActions { get; private set; } = new List<Custom>();
        const string Pref = "tg.controls";

        static void Ensure()
        {
            if (_map != null) return;
            _map = All.ToDictionary(a => a.id, a => (Bind[])a.defaults.Clone());
            var json = PlayerPrefs.GetString(Pref, "");
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                var s = JsonUtility.FromJson<Saved>(json);
                for (int i = 0; i < s.ids.Count; i++)
                    if (_map.ContainsKey(s.ids[i])) _map[s.ids[i]] = new[] { s.first[i], s.second[i] };
                CustomActions = s.custom ?? new List<Custom>();
                foreach (var c in CustomActions) if (c.binds == null || c.binds.Length != 2) c.binds = new Bind[2];
                string told = Newer(s.version);
                // (a test copy reads the player's own saved controls: it changes them in its head only)
                if (told != null && !TestRun) { Save(); if (told.Length > 0) News = told; }
            }
            catch (Exception e) { Debug.LogWarning("[Controls] could not read saved controls: " + e.Message); }
        }

        /// <summary>Controls saved by an older game get the keys added since. Tab is the phone's second key (asked for on
        /// 2026-12-24): it comes off any action of the player's own making that had it, and they are told so once. A
        /// second key they chose for the phone, or Tab on one of the game's own actions by their choice, is left as it is
        /// (the paint fight's scores share Tab). Gives what to tell the player ("" for nothing), or null when nothing changed.</summary>
        static string Newer(int saved)
        {
            if (saved >= 1) return null;
            var tab = Bind.K(Key.Tab);
            var phone = _map["phone"];
            if (phone[1].IsSet || phone[0].Same(tab)) return null;
            foreach (var a in All) if (a.id != "phone" && a.id != "scores" && _map[a.id].Any(x => x.Same(tab))) return null;
            var lost = new List<string>();
            foreach (var c in CustomActions)
                for (int i = 0; i < c.binds.Length; i++)
                    if (c.binds[i].Same(tab)) { c.binds[i] = Bind.None; if (!lost.Contains(c.name)) lost.Add(c.name); }
            phone[1] = tab;
            if (lost.Count == 0) return "";
            string names = string.Join(", ", lost.Select(n => "\"" + n + "\""));
            return $"Tab was the key of your own action {names}. That action is still there, with no key now: give it one under Menu, Settings, Controls.";
        }

        /// <summary>Something about the controls the player should be told once they are in the game (then it is null).</summary>
        public static string News;
        static readonly bool TestRun = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-autotest") >= 0;

        /// <summary>For the tests: what controls saved by an older game come out as (nothing is written). One action's keys
        /// can be set first, and one action of the player's own making added; says what the player would be told.</summary>
        public static Bind[] OlderForTest(string id, Bind first, Bind second, string askFor, Custom own, out string told)
        {
            var keep = _map; var keepCustom = CustomActions;
            try
            {
                _map = All.ToDictionary(a => a.id, a => (Bind[])a.defaults.Clone());
                _map["phone"] = new[] { Bind.K(Key.P), Bind.None };
                if (id != null) _map[id] = new[] { first, second };
                CustomActions = new List<Custom>(); if (own != null) CustomActions.Add(own);
                told = Newer(0);
                return (Bind[])_map[askFor].Clone();
            }
            finally { _map = keep; CustomActions = keepCustom; }
        }

        public static void Save()
        {
            Ensure();
            var s = new Saved { custom = CustomActions, version = Version };
            foreach (var kv in _map) { s.ids.Add(kv.Key); s.first.Add(kv.Value[0]); s.second.Add(kv.Value[1]); }
            PlayerPrefs.SetString(Pref, JsonUtility.ToJson(s));
            PlayerPrefs.Save();
        }

        public static Bind[] Get(string id) { Ensure(); return _map.TryGetValue(id, out var b) ? b : new Bind[2]; }

        public static void Set(string id, int slot, Bind b)
        {
            Ensure();
            if (!_map.ContainsKey(id)) return;
            _map[id][slot] = b;
            Save();
        }

        public static void ResetAll()
        {
            _map = All.ToDictionary(a => a.id, a => (Bind[])a.defaults.Clone());
            Save();
        }

        /// <summary>Which other actions (the game's or custom) also use this binding, for a warning.</summary>
        public static string ClashWith(Bind b, string exceptId, Custom exceptCustom = null)
        {
            if (!b.IsSet) return null;
            Ensure();
            foreach (var a in All)
                if (a.id != exceptId && _map[a.id].Any(x => x.Same(b))) return a.label;
            foreach (var c in CustomActions)
                if (c != exceptCustom && c.binds.Any(x => x.Same(b))) return c.name;
            return null;
        }

        // ------------------------------------------------------------------ reading the controls

        /// <summary>Set by text boxes and the menu: while true, the game's actions read as not pressed.</summary>
        public static bool Suspended;
        static readonly Dictionary<string, int> _virtual = new Dictionary<string, int>();

        /// <summary>Presses an action as if its button had been pressed (custom actions use this).</summary>
        public static void Press(string id) => _virtual[id] = Time.frameCount + 1;

        static bool Virtual(string id) => _virtual.TryGetValue(id, out var f) && f == Time.frameCount;

        public static bool Down(string id) => !Suspended && !Stilled(id) && (Virtual(id) || Get(id).Any(BindDown));
        public static bool Held(string id) => !Suspended && !Stilled(id) && (Virtual(id) || Get(id).Any(BindHeld));
        /// <summary>Pressed this frame by a custom action (not by a button of its own).</summary>
        public static bool PressedByAction(string id) => Virtual(id);
        /// <summary>A button that types nothing (Tab, the F keys, the mouse's wheel and side buttons): the way out of
        /// something you are typing in.</summary>
        public static bool Wordless(Bind b)
        {
            if (b.kind == Kind.Mouse) return b.code >= 2;
            if (b.kind != Kind.Key || b.alt) return false;
            var k = (Key)b.code;
            return k == Key.Tab || (k >= Key.F1 && k <= Key.F12) || k == Key.Insert || k == Key.Pause || k == Key.ScrollLock || k == Key.PrintScreen || k == Key.ContextMenu;
        }
        /// <summary>The drone has the keys: everything but talking, the chat and the menu keeps still.</summary>
        public static bool DroneHasThem;
        static bool Stilled(string id) => DroneHasThem && id != "talk" && id != "mic" && id != "chat" && id != "menu" && id != "phone";
        public static bool HeldFlying(string id) => !Suspended && (Virtual(id) || Get(id).Any(BindHeld));
        public static string Name(string id) => Describe(Get(id).FirstOrDefault(b => b.kind != Kind.None)) is var n && !string.IsNullOrEmpty(n) ? n : "(no key)";
        public static bool HeldEvenInMenu(string id) => Get(id).Any(BindHeld);
        /// <summary>Pressed, even while typing or in the menu (for the controls that open and close those).</summary>
        public static bool DownAlways(string id) => Virtual(id) || Get(id).Any(BindDown);

        public static bool BindDown(Bind b)
        {
            switch (b.kind)
            {
                case Kind.Key: var k = KeyOf(b); return k != null && k.wasPressedThisFrame && AltFits(b);
                case Kind.Mouse: var m = MouseOf(b.code); return m != null && m.wasPressedThisFrame;
                case Kind.WheelUp: return Mouse.current != null && Mouse.current.scroll.ReadValue().y > 0.1f;
                case Kind.WheelDown: return Mouse.current != null && Mouse.current.scroll.ReadValue().y < -0.1f;
            }
            return false;
        }

        public static bool BindHeld(Bind b)
        {
            switch (b.kind)
            {
                case Kind.Key: var k = KeyOf(b); return k != null && k.isPressed && AltFits(b);
                case Kind.Mouse: var m = MouseOf(b.code); return m != null && m.isPressed;
                default: return BindDown(b);
            }
        }

        /// <summary>A binding with Alt wants Alt held. One without it, on a key some binding uses with Alt, wants it not held
        /// (1 and Alt+1 are two things); any other key doesn't care, so nothing that worked with Alt down stops working.</summary>
        static bool AltFits(Bind b)
        {
            var kb = Keyboard.current; bool held = kb != null && (kb.leftAltKey.isPressed || kb.rightAltKey.isPressed);
            if (b.alt) return held;
            if (!held) return true;
            Ensure();
            foreach (var v in _map.Values) foreach (var x in v) if (x.kind == Kind.Key && x.alt && x.code == b.code) return false;
            foreach (var c in CustomActions) foreach (var x in c.binds) if (x.kind == Kind.Key && x.alt && x.code == b.code) return false;
            return true;
        }

        static KeyControl KeyOf(Bind b)
        {
            var kb = Keyboard.current;
            if (kb == null || b.code <= 0 || b.code >= (int)Key.IMESelected) return null;
            try { return kb[(Key)b.code]; } catch { return null; }
        }

        static ButtonControl MouseOf(int b)
        {
            var m = Mouse.current;
            if (m == null) return null;
            switch (b)
            {
                case 0: return m.leftButton;
                case 1: return m.rightButton;
                case 2: return m.middleButton;
                case 3: return m.backButton;
                case 4: return m.forwardButton;
            }
            return null;
        }

        static readonly string[] MouseNames = { "Left click", "Right click", "Middle click", "Mouse back", "Mouse forward" };

        public static string Describe(Bind b)
        {
            switch (b.kind)
            {
                case Kind.Key:
                    var k = KeyOf(b);
                    string name = k != null ? k.displayName : ((Key)b.code).ToString();
                    if (string.IsNullOrEmpty(name)) name = ((Key)b.code).ToString();
                    return (b.alt ? "Alt+" : "") + (name.Length == 1 ? name.ToUpperInvariant() : name);
                case Kind.Mouse: return b.code >= 0 && b.code < MouseNames.Length ? MouseNames[b.code] : "Mouse " + (b.code + 1);
                case Kind.WheelUp: return "Wheel up";
                case Kind.WheelDown: return "Wheel down";
            }
            return "—";
        }

        public static string Describe(Bind[] bs)
        {
            var parts = bs.Where(x => x.IsSet).Select(Describe).ToList();
            return parts.Count == 0 ? "Not set" : string.Join("  ·  ", parts);
        }

        /// <summary>Whatever key, mouse button or wheel turn was pressed this frame (for rebinding). Esc is not offered:
        /// it cancels.</summary>
        public static bool TryCapture(out Bind b)
        {
            b = Bind.None;
            var kb = Keyboard.current;
            if (kb != null)
                foreach (var k in kb.allKeys)
                    if (k != null && k.wasPressedThisFrame && k.keyCode != Key.Escape)
                    {
                        // (Alt by itself is a key like any other; Alt held with another key is that key with Alt)
                        bool isAlt = k.keyCode == Key.LeftAlt || k.keyCode == Key.RightAlt, held = kb.leftAltKey.isPressed || kb.rightAltKey.isPressed;
                        if (isAlt) continue;
                        b = held ? Bind.Alt(k.keyCode) : Bind.K(k.keyCode); return true;
                    }
            var m = Mouse.current;
            if (m != null)
            {
                for (int i = 0; i < 5; i++)
                {
                    var c = MouseOf(i);
                    if (c != null && c.wasPressedThisFrame) { b = Bind.M(i); return true; }
                }
                float y = m.scroll.ReadValue().y;
                if (y > 0.1f) { b = new Bind { kind = Kind.WheelUp }; return true; }
                if (y < -0.1f) { b = new Bind { kind = Kind.WheelDown }; return true; }
            }
            return false;
        }

        // ------------------------------------------------------------------ the mouse

        [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);

        /// <summary>How many buttons Windows says the mouse has (0 if it can't tell).</summary>
        public static int MouseButtonCount
        {
            get
            {
                try { return GetSystemMetrics(43); }      // SM_CMOUSEBUTTONS
                catch { return 0; }
            }
        }

        /// <summary>The mouse's buttons, with the ones being held right now in brackets: "L [R] M Back Fwd".</summary>
        public static string MouseLive()
        {
            string[] short_ = { "L", "R", "M", "Back", "Fwd" };
            int n = Mathf.Clamp(MouseButtonCount, 1, 5);
            var parts = new List<string>();
            for (int i = 0; i < Mathf.Max(n, 3); i++)
            {
                var c = MouseOf(i);
                bool held = c != null && c.isPressed;
                parts.Add(held ? "[" + short_[i] + "]" : short_[i]);
            }
            var m = Mouse.current;
            if (m != null)
            {
                float y = m.scroll.ReadValue().y;
                if (y > 0.1f) parts.Add("[Wheel up]");
                else if (y < -0.1f) parts.Add("[Wheel down]");
            }
            return $"{(MouseButtonCount > 0 ? MouseButtonCount + " buttons" : "Mouse")}:  " + string.Join(" ", parts);
        }

        /// <summary>Labels of the game's own actions a custom action can press (not movement or the menu).</summary>
        public static IEnumerable<Action> Pressable => All.Where(a => a.id != "forward" && a.id != "back" && a.id != "left" && a.id != "right" && a.id != "run" && a.id != "talk" && a.id != "menu");

        public static string LabelOf(string id) => All.FirstOrDefault(a => a.id == id)?.label ?? id;
    }
}
