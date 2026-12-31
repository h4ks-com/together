using System;
using System.Collections.Generic;
using System.Linq;
using Together.Net;
using Together.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Together.UI
{
    /// <summary>
    /// The console's window: a plum panel over the top half of the screen, in the game's own hand. What it has said
    /// scrolls up it; the bottom row is the line being typed. Enter runs the line, Tab finishes the word (again: the
    /// next it could be), Up and Down bring back earlier lines, Page Up and Page Down go back through what was said,
    /// Esc or the console's own key puts it away (the line is kept). While it is open the keyboard is its alone.
    /// It also runs the console every frame (in a game with no window too), and the keys that "bind" has given lines to.
    /// </summary>
    public class ConsoleView : MonoBehaviour
    {
        public static ConsoleView One { get; private set; }
        public static bool Open { get; private set; }
        static int _keysFrame = -1;
        /// <summary>The console has the keyboard (or had it this very frame: the Esc that shut it isn't the menu's).</summary>
        public static bool HasKeys => Open || _keysFrame == Time.frameCount;
        public static Canvas Canvas { get; private set; }
        /// <summary>Put out of sight for a moment (a picture of the screen is being taken).</summary>
        public static bool Hidden;
        public static bool ShowFps;
        public static float Fps { get; private set; }
        /// <summary>The line being typed, and where the caret is in it (tests read them).</summary>
        public static string Line { get; private set; } = "";
        public static int Caret { get; private set; }

        const int Rows = 15; const float RowH = 27f, Wide = 1760f;
        GameObject _panel; Text[] _rows; Text _typed, _prompt, _hint, _title, _more, _fpsText; Image _caret; GameObject _fpsPanel;
        readonly List<(string text, Together.Console.Kind kind)> _wrapped = new List<(string, Together.Console.Kind)>();
        int _seen = -1, _scroll, _hist = -1; string _histKeep = "";
        bool _capturedBefore; FirstPersonController _me;
        Keyboard _hearing; int _openedFrame = -1;
        List<string> _found = new List<string>(); int _foundAt = -1, _foundFrom; string _foundFor;
        float _repeatAt; Key _repeatKey = Key.None;
        float _fpsT; int _fpsN;

        void Awake() { One = this; }

        // ------------------------------------------------------------------ opening and closing

        public static void Show(bool on)
        {
            if (One == null || on == Open) return;
            if (on) One.OpenNow(); else One.CloseNow();
        }

        void OpenNow()
        {
            if (NetGame.Headless) return;
            Build();
            Open = true; _openedFrame = Time.frameCount; _keysFrame = Time.frameCount;
            _scroll = 0; _hist = -1; _found.Clear(); _foundAt = -1;
            _me = Together.Console.MyBody;
            _capturedBefore = _me != null && _me.inputCaptured;
            if (_me != null) _me.inputCaptured = true;
            Hear(Keyboard.current);
            if (Together.Console.Lines.Count == 0) Together.Console.Print("The console. help lists what it can do; Tab finishes a word.", Together.Console.Kind.Head);
            Refresh();
        }

        void CloseNow()
        {
            Open = false; _keysFrame = Time.frameCount;
            // (the keys go back to whatever had them, but only if it is still there: the big map may have been shut meanwhile, and then nobody would ever let go of them)
            if (_me != null) { bool still = _capturedBefore && ScreenUp; if (_capturedBefore && !still && !FirstPersonController.PointerMode) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; } _me.inputCaptured = still; }
            Hear(null);
            if (_panel != null) _panel.SetActive(false);
        }

        /// <summary>Something else is open that has the keys and the mouse.</summary>
        static bool ScreenUp => Together.Build.BuildMode.Active || BigMap.Now != null || FramePicker.IsOpen || PeopleScreen.IsOpen || LoadingScreen.Up || Together.Games.Fight.Mine.Blind || Together.Phone.PhoneHub.KeyboardTaken || MainMenu.Instance != null && MainMenu.Instance.IsOpen;

        void Hear(Keyboard kb)
        {
            if (_hearing != null) _hearing.onTextInput -= Typed;
            _hearing = kb;
            if (kb != null) kb.onTextInput += Typed;
        }

        void OnDestroy() { Hear(null); if (One == this) One = null; }

        // ------------------------------------------------------------------ typing

        void Typed(char ch)
        {
            if (!Open || Time.frameCount == _openedFrame) return;
            if (ch < 32 || ch == 127 || ch == '`' || ch == '¬') return;      // (the console's own key types nothing)
            var kb = Keyboard.current;
            if (kb != null && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed) && !(kb.leftAltKey.isPressed || kb.rightAltKey.isPressed)) return;
            Insert(ch.ToString());
        }

        void Insert(string s)
        {
            if (Line.Length + s.Length > 500) return;
            Line = Line.Substring(0, Caret) + s + Line.Substring(Caret); Caret += s.Length;
            _found.Clear(); _foundAt = -1; _hist = -1;
        }

        /// <summary>Tests: as if these letters were typed.</summary>
        public static void TypeForTest(string s) { if (One != null && Open) { One.Insert(s); One.Refresh(); } }
        /// <summary>Tests: as if this key were pressed (Enter, Tab, Up, Down, Escape, Backspace).</summary>
        public static void KeyForTest(Key k) { if (One != null && Open) { One.Press(k, false); if (Open) One.Refresh(); } }

        bool Repeats(Keyboard kb, Key k)
        {
            var c = kb[k];
            if (c.wasPressedThisFrame) { _repeatKey = k; _repeatAt = Time.unscaledTime + 0.38f; return true; }
            if (c.isPressed && _repeatKey == k && Time.unscaledTime >= _repeatAt) { _repeatAt = Time.unscaledTime + 0.035f; return true; }
            return false;
        }

        void Keys(Keyboard kb)
        {
            bool ctrl = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
            if (kb.escapeKey.wasPressedThisFrame) { Press(Key.Escape, ctrl); return; }
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) { Press(Key.Enter, ctrl); return; }
            if (kb.tabKey.wasPressedThisFrame) Press(Key.Tab, kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            foreach (var k in new[] { Key.UpArrow, Key.DownArrow, Key.LeftArrow, Key.RightArrow, Key.Backspace, Key.Delete, Key.PageUp, Key.PageDown })
                if (Repeats(kb, k)) Press(k, ctrl);
            if (kb.homeKey.wasPressedThisFrame) Press(Key.Home, ctrl);
            if (kb.endKey.wasPressedThisFrame) Press(Key.End, ctrl);
            if (ctrl && kb.vKey.wasPressedThisFrame) { string clip = (GUIUtility.systemCopyBuffer ?? "").Replace("\r", "").Replace('\n', ' ').Replace("\t", " "); if (clip.Length > 0) Insert(clip.Length > 400 ? clip.Substring(0, 400) : clip); }
            if (ctrl && kb.cKey.wasPressedThisFrame) GUIUtility.systemCopyBuffer = Line.Length > 0 ? Line : Together.Console.LastLine;
            if (ctrl && kb.uKey.wasPressedThisFrame) { Line = ""; Caret = 0; }
            if (ctrl && kb.lKey.wasPressedThisFrame) { Together.Console.Lines.Clear(); _seen = -1; }
        }

        void Press(Key k, bool mod)
        {
            switch (k)
            {
                case Key.Escape: CloseNow(); return;
                case Key.Enter:
                {
                    string line = Line; Line = ""; Caret = 0; _hist = -1; _scroll = 0; _found.Clear(); _foundAt = -1;
                    Together.Console.Submit(line);
                    return;
                }
                case Key.Tab: Complete(mod); return;
                case Key.UpArrow:
                {
                    var h = Together.Console.History; if (h.Count == 0) return;
                    if (_hist < 0) { _histKeep = Line; _hist = h.Count; }
                    _hist = Mathf.Max(0, _hist - 1); Line = h[_hist]; Caret = Line.Length;
                    return;
                }
                case Key.DownArrow:
                {
                    var h = Together.Console.History; if (_hist < 0) return;
                    _hist++;
                    if (_hist >= h.Count) { _hist = -1; Line = _histKeep; } else Line = h[_hist];
                    Caret = Line.Length;
                    return;
                }
                case Key.LeftArrow: if (mod) { while (Caret > 0 && Line[Caret - 1] == ' ') Caret--; while (Caret > 0 && Line[Caret - 1] != ' ') Caret--; } else Caret = Mathf.Max(0, Caret - 1); return;
                case Key.RightArrow: if (mod) { while (Caret < Line.Length && Line[Caret] != ' ') Caret++; while (Caret < Line.Length && Line[Caret] == ' ') Caret++; } else Caret = Mathf.Min(Line.Length, Caret + 1); return;
                case Key.Home: Caret = 0; return;
                case Key.End: Caret = Line.Length; return;
                case Key.Backspace:
                {
                    if (Caret == 0) return;
                    int to = Caret - 1;
                    if (mod) { to = Caret; while (to > 0 && Line[to - 1] == ' ') to--; while (to > 0 && Line[to - 1] != ' ') to--; }
                    Line = Line.Substring(0, to) + Line.Substring(Caret); Caret = to; _found.Clear(); _foundAt = -1;
                    return;
                }
                case Key.Delete: if (Caret < Line.Length) { Line = Line.Substring(0, Caret) + Line.Substring(Caret + 1); _found.Clear(); _foundAt = -1; } return;
                case Key.PageUp: _scroll = Mathf.Clamp(_scroll + Rows - 2, 0, Mathf.Max(0, _wrapped.Count - Rows)); return;
                case Key.PageDown: _scroll = Mathf.Max(0, _scroll - (Rows - 2)); return;
            }
        }

        /// <summary>Tab: the word being typed becomes the one it could be (or as much as all of them share); again, the next.</summary>
        void Complete(bool backwards)
        {
            if (_foundAt >= 0 && _found.Count > 1 && _foundFor == Line)
            {
                _foundAt = (_foundAt + (backwards ? _found.Count - 1 : 1)) % _found.Count;
                Put(_found[_foundAt], true);
                return;
            }
            var (from, words) = Together.Console.Complete(Line, Caret);
            _found = words; _foundFrom = from; _foundAt = -1;
            if (words.Count == 0) return;
            if (words.Count == 1) { Put(words[0], true); _found = new List<string>(); return; }
            // as much as they all begin with; the next Tab starts going through them
            string common = words[0];
            foreach (var w in words) { int n = 0; while (n < common.Length && n < w.Length && char.ToLowerInvariant(common[n]) == char.ToLowerInvariant(w[n])) n++; common = common.Substring(0, n); }
            if (common.Length > Caret - from) { Put(common, false); _foundFor = Line; _foundAt = -1; var keep = words; _found = keep; _foundAt = words.Count - 1; }
            else { _foundAt = 0; Put(words[0], true); }
        }

        void Put(string word, bool whole)
        {
            string rest = Line.Substring(Caret);
            Line = Line.Substring(0, _foundFrom) + word + (whole && rest.Length == 0 && _found.Count <= 1 ? " " : "") + rest;
            Caret = _foundFrom + word.Length + (whole && rest.Length == 0 && _found.Count <= 1 ? 1 : 0);
            _foundFor = Line;
        }

        // ------------------------------------------------------------------ keys that type lines ("bind")

        /// <summary>The key a name means ("f6", "k", "5", "comma", "numpad3"), or null.</summary>
        public static Key? KeyOf(string name)
        {
            name = (name ?? "").Trim().ToLowerInvariant();
            if (name.Length == 0) return null;
            if (name.Length == 1 && name[0] >= 'a' && name[0] <= 'z') return (Key)((int)Key.A + (name[0] - 'a'));
            if (name.Length == 1 && name[0] >= '0' && name[0] <= '9') return name[0] == '0' ? Key.Digit0 : (Key)((int)Key.Digit1 + (name[0] - '1'));
            if (Enum.TryParse<Key>(name, true, out var k) && k != Key.None && k != Key.Escape && k != Key.Enter && k != Key.Backquote && !int.TryParse(name, out _)) return k;
            return null;
        }

        void BoundKeys(Keyboard kb)
        {
            if (Together.Console.Binds.Count == 0 || !Together.Console.Allowed || NetGame.ChatHasKeys || Together.Phone.PhoneHub.KeyboardTaken) return;
            if (MainMenu.Instance != null && MainMenu.Instance.IsOpen) return;
            if (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed || kb.leftAltKey.isPressed || kb.rightAltKey.isPressed) return;
            foreach (var kv in Together.Console.Binds.ToList())
            {
                var k = KeyOf(kv.Key);
                if (k == null || !kb[k.Value].wasPressedThisFrame) continue;
                Together.Console.Print(kv.Value, Together.Console.Kind.Typed);
                Together.Console.Run(kv.Value);
            }
        }

        // ------------------------------------------------------------------ every frame

        void Update()
        {
            using var tookHere = Hitches.Took("screens on top");
            Together.Console.Tick();
            _fpsN++; _fpsT += Time.unscaledDeltaTime;
            if (_fpsT >= 0.5f) { Fps = _fpsN / _fpsT; _fpsN = 0; _fpsT = 0; }
            if (NetGame.Headless) return;
            var kb = Keyboard.current;
            if (kb != null)
            {
                bool key = Controls.DownAlways("console");
                if (Open)
                {
                    // (with Shift it is ~ on many keyboards, which tp's numbers use: typed, not the way out)
                    if (key && Time.frameCount != _openedFrame && !(kb.backquoteKey.isPressed && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed))) CloseNow();
                    else { if (_hearing != kb) Hear(kb); Keys(kb); }
                }
                else if (key && Time.frameCount != _keysFrame && !NetGame.ChatHasKeys && !Together.Phone.PhoneHub.KeyboardTaken && !FramePicker.IsOpen && !PeopleScreen.IsOpen && !(MainMenu.Instance != null && MainMenu.Instance.IsOpen))
                {
                    if (Together.Console.Allowed) OpenNow();
                    else Toasts.Say("star", "Only the host has the console.", "console");
                }
                else BoundKeys(kb);
            }
            if (Open && !Together.Console.Allowed) CloseNow();      // (the host took it back, or I left the room)
            if (Open && _me != null && !_me.inputCaptured) _me.inputCaptured = true;
            if (Open) Refresh();
            if (_panel != null) _panel.SetActive(Open && !Hidden);
            FpsCorner();
        }

        // ------------------------------------------------------------------ drawing it

        void Build()
        {
            if (_panel != null) return;
            var canvasGo = new GameObject("Console window", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            Canvas = canvasGo.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay; Canvas.sortingOrder = 97;      /* (over the big map: one can read a place's name there and type it) */
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1f;

            var fill = Look.Panel(canvasGo.transform, "Console", Look.Solid, true);
            _panel = fill.transform.parent.gameObject;
            var rt = (RectTransform)_panel.transform;
            rt.anchorMin = new Vector2(0.5f, 1f); rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 1f);
            float high = 54 + Rows * RowH + 34 + 58;
            rt.sizeDelta = new Vector2(Wide + 60, high); rt.anchoredPosition = new Vector2(0, -26);

            Text Words(string name, int size, Color colour, TextAnchor anchor, float x, float y, float w, float h)
            {
                var t = Look.Words(_panel.transform, name, size, colour, anchor);
                t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.supportRichText = false;
                var r = t.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1);
                r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h);
                return t;
            }
            _title = Words("Title", 24, Look.Bright, TextAnchor.MiddleLeft, 30, -12, 300, 34);
            _title.text = "CONSOLE";
            _more = Words("More", 19, Look.Warn, TextAnchor.MiddleRight, 30 + Wide - 700, -12, 700, 34);
            _rows = new Text[Rows];
            for (int i = 0; i < Rows; i++) _rows[i] = Words("Row " + i, 21, Look.Ink, TextAnchor.MiddleLeft, 30, -50 - i * RowH, Wide, RowH);
            _hint = Words("Could be", 19, Look.Faint, TextAnchor.MiddleLeft, 30, -52 - Rows * RowH, Wide, 30);

            var box = Look.Panel(_panel.transform, "Typing", Look.Deep);
            var br = box.rectTransform; br.anchorMin = br.anchorMax = new Vector2(0, 1); br.pivot = new Vector2(0, 1);
            br.anchoredPosition = new Vector2(20, -(high - 58)); br.sizeDelta = new Vector2(Wide + 20, 46);
            _prompt = Look.Words(box.transform, "Prompt", 24, Look.Warn, TextAnchor.MiddleLeft);
            _prompt.text = ">"; _prompt.supportRichText = false;
            var pr = _prompt.rectTransform; pr.anchorMin = pr.anchorMax = new Vector2(0, 0.5f); pr.pivot = new Vector2(0, 0.5f); pr.anchoredPosition = new Vector2(14, 0); pr.sizeDelta = new Vector2(24, 40);
            // (a line longer than the box slides left under its own edge, not out over the window)
            var clip = new GameObject("Clip", typeof(RectTransform)); clip.transform.SetParent(box.transform, false);
            var cl = (RectTransform)clip.transform; cl.anchorMin = Vector2.zero; cl.anchorMax = Vector2.one; cl.offsetMin = new Vector2(36, 0); cl.offsetMax = new Vector2(-10, 0);
            clip.AddComponent<RectMask2D>();
            _typed = Look.Words(clip.transform, "Line", 24, Look.Bright, TextAnchor.MiddleLeft);
            _typed.horizontalOverflow = HorizontalWrapMode.Overflow; _typed.supportRichText = false;
            var tr = _typed.rectTransform; tr.anchorMin = tr.anchorMax = new Vector2(0, 0.5f); tr.pivot = new Vector2(0, 0.5f); tr.anchoredPosition = new Vector2(4, 0); tr.sizeDelta = new Vector2(Wide - 40, 40);
            var caretGo = new GameObject("Caret", typeof(RectTransform)); caretGo.transform.SetParent(clip.transform, false);
            _caret = caretGo.AddComponent<Image>(); _caret.color = Look.Edge; _caret.raycastTarget = false;
            var cr = _caret.rectTransform; cr.anchorMin = cr.anchorMax = new Vector2(0, 0.5f); cr.pivot = new Vector2(0, 0.5f); cr.sizeDelta = new Vector2(2.5f, 28);
            _panel.SetActive(false);
        }

        float WidthOf(Text t, string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            var set = t.GetGenerationSettings(Vector2.zero); set.horizontalOverflow = HorizontalWrapMode.Overflow; set.generateOutOfBounds = true;
            // (spaces at the end count: measured with a bar after them, and the bar taken off)
            return (t.cachedTextGeneratorForLayout.GetPreferredWidth(s + "|", set) - t.cachedTextGeneratorForLayout.GetPreferredWidth("|", set)) / t.pixelsPerUnit;
        }

        /// <summary>What the console has said, cut into rows that fit the window (between words where it can).</summary>
        void Wrap()
        {
            _wrapped.Clear();
            var probe = _rows[0];
            foreach (var (text, kind) in Together.Console.Lines)
            {
                string left = text ?? "";
                int guard = 0;
                while (left.Length > 0 && guard++ < 40)
                {
                    if (left.Length < 90 || WidthOf(probe, left) <= Wide) break;
                    int cut = Mathf.Min(left.Length, 220);
                    while (cut > 20 && WidthOf(probe, left.Substring(0, cut)) > Wide) cut -= 8;
                    int space = left.LastIndexOf(' ', cut - 1, Mathf.Min(cut - 1, 40));
                    if (space > 10) cut = space;
                    _wrapped.Add((left.Substring(0, cut), kind));
                    left = "    " + left.Substring(cut).TrimStart();
                }
                _wrapped.Add((left, kind));
            }
        }

        void Refresh()
        {
            if (_panel == null) return;
            if (_seen != Together.Console.Printed) { _seen = Together.Console.Printed; Wrap(); if (_scroll > 0) _scroll = Mathf.Clamp(_scroll, 0, Mathf.Max(0, _wrapped.Count - Rows)); }
            int last = _wrapped.Count - 1 - _scroll;
            for (int i = 0; i < Rows; i++)
            {
                int at = last - (Rows - 1 - i);
                var row = _rows[i];
                if (at < 0 || at >= _wrapped.Count) { if (row.text.Length > 0) row.text = ""; continue; }
                var (text, kind) = _wrapped[at];
                string show = kind == Together.Console.Kind.Typed ? "> " + text : text;
                if (row.text != show) row.text = show;
                row.color = kind == Together.Console.Kind.Wrong ? Look.Warn : kind == Together.Console.Kind.Typed ? Look.Bright : kind == Together.Console.Kind.Head ? Look.Edge : Look.Ink;
            }
            _more.text = _scroll > 0 ? $"{_scroll} lines below: Page Down" : Together.Console.Hosting ? "" : "with the host's leave";
            if (_typed.text != Line) _typed.text = Line;
            Caret = Mathf.Clamp(Caret, 0, Line.Length);
            // a long line slides left so the caret stays in sight
            float x = WidthOf(_typed, Line.Substring(0, Caret)), slide = Mathf.Max(0, x - (Wide - 60));
            _typed.rectTransform.anchoredPosition = new Vector2(4 - slide, 0);
            _caret.rectTransform.anchoredPosition = new Vector2(4 + x - slide + 1, 0);
            _caret.enabled = Mathf.Repeat(Time.unscaledTime, 1f) < 0.6f;
            string hint = "";
            if (_found.Count > 1)
            {
                int from = Mathf.Max(0, Mathf.Min(_foundAt < 0 ? 0 : _foundAt, _found.Count - 1) - 3);
                hint = string.Join("   ", _found.Skip(from).Take(14)) + (_found.Count > from + 14 ? $"   and {_found.Count - from - 14} more" : "");
            }
            else if (Line.Length == 0) hint = "Enter runs the line.  Tab finishes a word.  Up and Down: earlier lines.  Page Up, Page Down: back through what was said.  Esc puts the console away.";
            else
            {
                var first = Together.Console.Tokens(Line).FirstOrDefault(); var cmd = first != null ? Together.Console.Find(first) : null;
                if (cmd != null) hint = cmd.usage + ":  " + cmd.help;
            }
            if (hint.Length > 170) hint = hint.Substring(0, 168) + "…";
            if (_hint.text != hint) _hint.text = hint;
        }

        void FpsCorner()
        {
            if (!ShowFps || Hidden) { if (_fpsPanel != null) _fpsPanel.SetActive(false); return; }
            if (_fpsPanel == null)
            {
                Build();
                var p = Look.Panel(Canvas.transform, "Frames a second");
                _fpsPanel = p.gameObject;
                var r = p.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(1, 1); r.anchoredPosition = new Vector2(-18, -18); r.sizeDelta = new Vector2(150, 40);
                _fpsText = Look.Words(p.transform, "Words", 21, Look.Bright);
                var tr = _fpsText.rectTransform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
                _fpsPanel.transform.SetAsFirstSibling();
            }
            _fpsPanel.SetActive(!Open);
            string s = $"{Fps:0} a second";
            if (_fpsText.text != s) _fpsText.text = s;
        }
    }
}
