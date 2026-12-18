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
            public static Bind K(Key k) => new Bind { kind = Kind.Key, code = (int)k };
            public static Bind M(int b) => new Bind { kind = Kind.Mouse, code = b };
            public static readonly Bind None = new Bind();
            public bool IsSet => kind != Kind.None;
            public bool Same(Bind o) => kind == o.kind && code == o.code;
        }

        public class Action
        {
            public string id, label, help;
            public Bind[] defaults;
            public bool hostOnly, hold;
        }

        /// <summary>The game's own actions, in the order the Controls page lists them.</summary>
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
            A("hands", "USE YOUR HANDS (HOLD)", "The mouse moves your hand, the wheel reaches, the grab button closes it", Bind.M(1)),
            A("grab", "CLOSE HAND (HOLD)", "While using your hands: grab, carry, throw on release. While carrying something you picked up: throw it", Bind.M(0)),
            A("mahjong", "PLAY A MAHJONG TILE", "Sitting in at a mahjong table: throw the tile you point at, or choose a token over your tiles (E does too)", Bind.M(0)),
            A("fire", "SHOOT / CUE STROKE (HOLD)", "With a paint or confetti gun: shoot. With a cue at a pool table: hold, pull the mouse back, push it forward", Bind.M(0)),
            A("paint_colour", "NEXT PAINT COLOUR", "With a paint gun in your hand", new Bind { kind = Kind.WheelUp }, new Bind { kind = Kind.WheelDown }),
            A("hand_left", "LEFT HAND", "While using your hands; with the right hand's key held, both", Bind.K(Key.Q)),
            A("hand_right", "RIGHT HAND", "While using your hands; with the left hand's key held, both", Bind.K(Key.E)),
            A("phone", "PHONE", "Raise or lower your phone; while it's up, the mouse uses its screen", Bind.K(Key.P)),
            A("drone_view", "DRONE: FILL THE SCREEN", "While your camera drone is up: its picture over the whole screen, and back to the phone", Bind.K(Key.Y)),
            A("lock", "LOCK / UNLOCK DOOR", "Host only", Bind.K(Key.L)),
            A("camera", "CAMERA VIEW", "First person, or behind your head", Bind.K(Key.C)),
            A("build", "BUILD MODE", "Host only: rearrange the house, add furniture", Bind.K(Key.B)),
            A("talk", "TALK (HOLD)", "Hold to talk when the microphone is set to Hold", Bind.K(Key.V)),
            A("mic", "MICROPHONE OPEN / HOLD", "Switch between an open microphone and hold to talk"),
            A("chat", "TYPE A LINE", "Type, then this again to send", Bind.K(Key.Enter), Bind.K(Key.NumpadEnter)),
            A("mood_day", "DAY", "Host only", Bind.K(Key.F1)),
            A("mood_dusk", "DUSK", "Host only", Bind.K(Key.F2)),
            A("mood_night", "NIGHT", "Host only", Bind.K(Key.F3)),
            A("mood_eerie", "EERIE", "Host only", Bind.K(Key.F4)),
            A("look_next", "NEXT LOOK", "Painted, Realistic or Stylised: the light, air and colour on this computer (Game Settings, LOOK)", Bind.K(Key.F5)),
            A("menu", "MENU", "Esc always opens the menu as well", Bind.K(Key.Escape)),
        };

        static Action A(string id, string label, string help, params Bind[] d)
        {
            var b = new Bind[2];
            for (int i = 0; i < d.Length && i < 2; i++) b[i] = d[i];
            return new Action { id = id, label = label, help = help, defaults = b, hostOnly = help.StartsWith("Host"), hold = label.Contains("HOLD") };
        }

        /// <summary>Things a custom action can make your avatar do.</summary>
        public static readonly string[] Emotes = { "wave", "nod", "shake head", "dance", "chat away", "crouch", "kneel", "faint", "bonk", "jump", "roll", "playful punch", "magic", "pick up" };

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
        }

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
            }
            catch (Exception e) { Debug.LogWarning("[Controls] could not read saved controls: " + e.Message); }
        }

        public static void Save()
        {
            Ensure();
            var s = new Saved { custom = CustomActions };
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
                case Kind.Key: var k = KeyOf(b); return k != null && k.wasPressedThisFrame;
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
                case Kind.Key: var k = KeyOf(b); return k != null && k.isPressed;
                case Kind.Mouse: var m = MouseOf(b.code); return m != null && m.isPressed;
                default: return BindDown(b);
            }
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
                    return name.Length == 1 ? name.ToUpperInvariant() : name;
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
                    if (k != null && k.wasPressedThisFrame && k.keyCode != Key.Escape) { b = Bind.K(k.keyCode); return true; }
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
