using System.Collections.Generic;
using Together.Talk;
using UnityEngine;

namespace Together.Net
{
    /// <summary>Drawing the chat with emoji in it: the feed's lines and the box being typed in.</summary>
    public partial class NetGame
    {
        static readonly Dictionary<(string, int), float> _runWidth = new Dictionary<(string, int), float>();

        // the width of a run of plain letters, spaces at its ends counted
        static float RunWidth(string run, GUIStyle style)
        {
            if (run.Length == 0) return 0;
            var key = (run, style.fontSize);
            if (_runWidth.TryGetValue(key, out float w)) return w;
            if (_runWidth.Count > 2000) _runWidth.Clear();
            bool wrap = style.wordWrap;
            style.wordWrap = false;
            w = style.CalcSize(new GUIContent("|" + run + "|")).x - style.CalcSize(new GUIContent("||")).x;
            style.wordWrap = wrap;
            return _runWidth[key] = w;
        }

        static float EmojiSize(GUIStyle style) => (style.fontSize > 0 ? style.fontSize : 13) * 1.35f;

        static IEnumerable<string> Runs(string packed)
        {
            int from = 0;
            for (int i = 0; i < packed.Length; i++)
                if (Emoji.Is(packed[i]))
                {
                    if (i > from) yield return packed.Substring(from, i - from);
                    yield return packed[i].ToString();
                    from = i + 1;
                }
            if (from < packed.Length) yield return packed.Substring(from);
        }

        static float ChatWidth(string packed, GUIStyle style)
        {
            float w = 0;
            foreach (var r in Runs(packed)) w += Emoji.Is(r[0]) ? EmojiSize(style) + 2f : RunWidth(r, style);
            return w + style.padding.horizontal;
        }

        static void DrawChat(Rect at, string packed, GUIStyle style, Color ink, bool shadow)
        {
            bool wrap = style.wordWrap;
            style.wordWrap = false;
            float x = at.x;
            var was = GUI.color;
            foreach (var r in Runs(packed))
            {
                if (Emoji.Is(r[0]))
                {
                    float s = EmojiSize(style);
                    if (Emoji.Sheet != null && !shadow)
                    {
                        GUI.color = new Color(1, 1, 1, ink.a);
                        float mid = at.y + style.padding.top + style.lineHeight * 0.5f;
                        GUI.DrawTextureWithTexCoords(new Rect(x + style.padding.left + 1f, mid - s * 0.5f, s, s), Emoji.Sheet, Emoji.Uv(r[0]));
                    }
                    x += s + 2f;
                }
                else
                {
                    float w = RunWidth(r, style);
                    GUI.color = ink;
                    GUI.Label(new Rect(x, at.y, w + style.padding.horizontal + 4f, at.height), r, style);
                    x += w;
                }
            }
            GUI.color = was;
            style.wordWrap = wrap;
        }

        static readonly Dictionary<(string, bool), List<string>> _rowsOf = new Dictionary<(string, bool), List<string>>();

        /// <summary>A line of the feed as rows that fit the panel, broken between words.</summary>
        static List<string> ChatRows(string line, bool faint, GUIStyle style)
        {
            if (_rowsOf.TryGetValue((line, faint), out var rows)) return rows;
            if (_rowsOf.Count > 200) _rowsOf.Clear();
            rows = new List<string>();
            const float widest = 660f;
            string row = "";
            foreach (var word in Emoji.ForShowing((line ?? "").Replace('\n', ' ')).Split(' '))
            {
                string w = word;
                string tried = row.Length == 0 ? w : row + " " + w;
                if (ChatWidth(tried, style) <= widest) { row = tried; continue; }
                if (row.Length > 0) rows.Add(row);
                while (w.Length > 1 && ChatWidth(w, style) > widest)      // one word longer than the panel
                {
                    int n = w.Length - 1;
                    while (n > 1 && ChatWidth(w.Substring(0, n), style) > widest) n--;
                    rows.Add(w.Substring(0, n));
                    w = w.Substring(n);
                }
                row = w;
            }
            if (row.Length > 0 || rows.Count == 0) rows.Add(row);
            return _rowsOf[(line, faint)] = rows;
        }

        GUIStyle _typeStyle, _typeInk;

        /// <summary>The box being typed in. The field itself does the typing, caret and selection with its letters unseen,
        /// each emoji being one character of it; the words and the emoji are drawn at the places the field gives them.</summary>
        void ChatField(Rect at)
        {
            if (_typeStyle == null)
            {
                _typeStyle = new GUIStyle(GUI.skin.textField);
                foreach (var st in new[] { _typeStyle.normal, _typeStyle.hover, _typeStyle.active, _typeStyle.focused, _typeStyle.onNormal, _typeStyle.onHover, _typeStyle.onActive, _typeStyle.onFocused })
                    { st.textColor = Color.clear; st.background = null; }      // (the panel behind it is the box: no grey field of the engine's)
                _typeInk = new GUIStyle(GUI.skin.label) { font = _typeStyle.font, fontSize = _typeStyle.fontSize, padding = new RectOffset(), margin = new RectOffset(), wordWrap = false, clipping = TextClipping.Overflow };
                _typeInk.normal.textColor = _typeInk.hover.textColor = Together.UI.Look.Bright;
            }
            // Unity's field throws away every character its font hasn't got, which is every emoji: those are put in by
            // PictureTyped, straight from the keyboard, and kept from the field. (Blanked, not used up: a used event has no
            // control ids, so the field would lose its place and then take the whole line as selected)
            if (Event.current.type == EventType.KeyDown && Emoji.PieceOf(Event.current.character)) Event.current.character = '\0';
            if (_setCaret >= 0 && GUIUtility.keyboardControl != 0 && GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl) is TextEditor was)
            {
                was.text = _chatLine;
                was.cursorIndex = was.selectIndex = Mathf.Min(_setCaret, _chatLine.Length);
                _setCaret = -1;
            }
            GUI.SetNextControlName("chat");
            var caretInk = GUI.skin.settings.cursorColor;
            if (_searching) GUI.skin.settings.cursorColor = Color.clear;      // (the keys are the picker's search's for now)
            string now = GUI.TextField(at, _chatLine, 300, _typeStyle);
            GUI.skin.settings.cursorColor = caretInk;
            GUI.FocusControl("chat");
            var ed = GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl) as TextEditor;
            // Unity's field selects all of its line as it gets the keys, and the next letter would wipe a line kept from before
            if (_caretHold > 0 && ed != null)
            {
                if (now != _chatLine) _caretHold = 0;
                else
                {
                    ed.cursorIndex = ed.selectIndex = now.Length;
                    if (Event.current.type == EventType.Repaint) _caretHold--;
                }
            }
            string packed = Repack(now);
            if (packed != now && ed != null)
            {
                // what was typed made an emoji: the caret stays behind it
                int caret = Repack(now.Substring(0, Mathf.Clamp(ed.cursorIndex, 0, now.Length))).Length;
                ed.text = packed;
                ed.cursorIndex = ed.selectIndex = Mathf.Min(caret, packed.Length);
            }
            _chatLine = packed;
            if (ed != null && _setCaret < 0) { _caretAt = ed.cursorIndex; _caretFrom = ed.selectIndex; }
            if (Event.current.type != EventType.Repaint) return;
            var content = new GUIContent(packed);
            var pad = _typeStyle.padding;
            var inner = new Rect(at.x + pad.left, at.y, at.width - pad.horizontal, at.height);
            float scroll = ed != null ? ed.scrollOffset.x : 0f;
            GUI.BeginClip(inner);
            float X(int i) => _typeStyle.GetCursorPixelPosition(at, content, i).x - inner.x - scroll;
            float mid = at.height * 0.5f;
            int c = 0;
            foreach (var r in Runs(packed))
            {
                float x = X(c);
                if (Emoji.Is(r[0]))
                {
                    float wide = Mathf.Max(4f, X(c + 1) - x), s = Mathf.Clamp(wide, 14f, 20f);
                    if (Emoji.Sheet != null) GUI.DrawTextureWithTexCoords(new Rect(x + (wide - s) * 0.5f, mid - s * 0.5f, s, s), Emoji.Sheet, Emoji.Uv(r[0]));
                }
                else
                    GUI.Label(new Rect(x, mid - _typeInk.lineHeight * 0.5f, 600, _typeInk.lineHeight + 4), Emoji.ForShowing(r), _typeInk);
                c += r.Length;
            }
            GUI.EndClip();
        }

        int _caretAt, _caretFrom, _setCaret = -1, _caretHold;
        char _half;      // the first half of a character that comes in two
        UnityEngine.InputSystem.Keyboard _hearing;

        /// <summary>Listens to what is typed on this keyboard (Windows key and full stop, an on-screen keyboard, a phone's).</summary>
        void ListenForPictures(UnityEngine.InputSystem.Keyboard kb)
        {
            if (kb == _hearing) return;
            if (_hearing != null) _hearing.onTextInput -= PictureTyped;
            _hearing = kb;
            if (kb != null) kb.onTextInput += PictureTyped;
        }

        void PictureTyped(char c)
        {
            if (!_typing || !Emoji.PieceOf(c)) return;
            string add = c.ToString();
            if (char.IsHighSurrogate(c)) { _half = c; return; }
            if (char.IsLowSurrogate(c)) { if (_half == 0) return; add = _half.ToString() + c; }
            _half = '\0';
            // in place of what is selected, at the caret
            int at = _setCaret >= 0 ? _setCaret : _caretAt, from = _setCaret >= 0 ? _setCaret : _caretFrom;
            int a = Mathf.Clamp(Mathf.Min(at, from), 0, _chatLine.Length), b = Mathf.Clamp(Mathf.Max(at, from), 0, _chatLine.Length);
            string before = Repack(_chatLine.Substring(0, a) + add);
            if (before.Length + _chatLine.Length - b > 300) return;
            _chatLine = before + _chatLine.Substring(b);
            _setCaret = before.Length;
        }

        /// <summary>Test (-tg-emojitype): opens the box and says what gets into it. Typed here as a keyboard types it, or
        /// (with a window) by whoever sends the window characters.</summary>
        System.Collections.IEnumerator EmojiTypeTest()
        {
            yield return new WaitForSeconds(8f);
            var kb = UnityEngine.InputSystem.Keyboard.current ?? UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
            yield return null;
            OpenChat();
            string want = "\U0001F602\u2764\uFE0F\U0001F469\u200D\U0001F4BB";      // a laugh, a heart, a woman at a computer (two pictures joined)
            foreach (char c in want) UnityEngine.InputSystem.InputSystem.QueueTextEvent(kb, c);
            yield return null; yield return null; yield return null;
            Debug.Log($"[EmojiType] {(Emoji.Unpack(_chatLine) == want && _chatLine.Length == 3 ? "ok" : "WRONG")}: typed \"{want}\", the box has \"{Emoji.Unpack(_chatLine)}\" ({_chatLine.Length} emoji)");
            int before = EmojiBurst.Began.Count;
            SendTyped(Emoji.Unpack(_chatLine));      // (the box holds each emoji as one private character: sent as ordinary writing)
            _chatLine = ""; _setCaret = 0;
            yield return new WaitForSeconds(2f);
            Debug.Log($"[EmojiType] {(EmojiBurst.Began.Count - before == 3 ? "ok" : "WRONG")}: {EmojiBurst.Began.Count - before} of 3 burst out of me");
            Debug.Log("[EmojiType] box open");
            string had = "";
            for (float t = 0; t < 40f; t += Time.deltaTime)
            {
                if (_chatLine != had) { had = _chatLine; Debug.Log($"[EmojiType] the box has \"{Emoji.Unpack(had)}\" ({had.Length}), caret {_caretAt}"); }
                yield return null;
            }
        }

        // what is already an emoji is opened up first: the next piece typed may belong to it (a skin tone, a joined picture)
        static string Repack(string s) => Emoji.Pack(Emoji.Unpack(s));

    }
}
