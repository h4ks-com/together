using System.Collections.Generic;
using System.Linq;
using Together.Talk;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Together.Net
{
    /// <summary>
    /// Emoji in the chat box: a row of the ones used most sits over the box while typing; the arrow at its end (or Tab)
    /// grows it into the whole set, with a search and categories; and a colon with two letters (":ca") lists what
    /// matches, for the arrow keys and Tab. While the box is open the mouse is free to point.
    /// </summary>
    public partial class NetGame
    {
        const float BoxX = 14f, BoxW = 532f, RowH = 38f, FullH = 318f, Cell = 41f, SideW = 42f, SearchH = 34f, FootH = 34f, HeadH = 26f, MatchH = 28f;
        const int RowCount = 12, MostMatches = 6;

        static readonly Color PickPlate = Together.UI.Look.Solid, PickLine = new Color(1f, 0.47f, 0.74f, 0.35f), PickHot = Together.UI.Look.Hot,
                              PickSoft = new Color(1f, 1f, 1f, 0.09f), PickInk = Together.UI.Look.Bright, PickFaint = Together.UI.Look.Faint;

        bool _full, _searching, _mouseWasLocked, _capturedBefore;
        string _query = "";
        List<EmojiList.One> _row = new List<EmojiList.One>();
        readonly List<(string title, int category, List<EmojiList.One> them)> _parts = new List<(string, int, List<EmojiList.One>)>();
        string _partsFor;
        int _chosen;                                     // which of the found ones Enter takes
        float _scroll, _scrollTo;
        bool _dragBar;

        List<EmojiList.One> _matches = new List<EmojiList.One>();
        string _matchFor; int _matchFrom = -1, _matchAt, _matchShut = -1;

        Vector2 _mouse;      // where it is, in the chat's own measure (read once: inside a clip it would be counted from the clip's corner)
        EmojiList.One _pressed, _hover, _tonesOf; Rect _pressedAt, _tonesAt; float _pressedWhen;

        static int _keysFrame = -1;
        /// <summary>The chat box has the keyboard (or had it this very frame: the Esc that shut it isn't the menu's).</summary>
        public static bool ChatHasKeys => Together.Console.HasKeys || Instance != null && (Instance._typing || _keysFrame == Time.frameCount);

        // ---------------------------------------------------------------- opening and closing the box

        void OpenChat()
        {
            if (_typing) return;
            _typing = true;
            _full = _searching = false; _query = ""; _matchShut = -1; _pressed = _tonesOf = null;
            _row = EmojiList.MostUsed(RowCount);
            _setCaret = _chatLine.Length; _caretHold = 4;      // (a line put away unsent is still there, the caret at its end)
            _capturedBefore = _me != null && _me.inputCaptured;
            if (_me != null) _me.inputCaptured = true;
            _mouseWasLocked = Cursor.lockState == CursorLockMode.Locked;
            if (!Headless) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        }

        void CloseChat()
        {
            if (!_typing) return;
            _typing = false;
            _keysFrame = Time.frameCount;
            _full = _searching = false; _tonesOf = _pressed = null; _matches.Clear(); _matchFor = null;
            if (_me != null) _me.inputCaptured = _menu || _capturedBefore;
            if (_mouseWasLocked && !Headless && !_menu && !Together.Player.FirstPersonController.PointerMode && !Together.Build.BuildMode.Active) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            Shield(0);
        }

        /// <summary>Esc while typing: closes what is open, the newest first, and the box last (its line is kept).</summary>
        void ChatEsc()
        {
            _keysFrame = Time.frameCount;
            if (_tonesOf != null) _tonesOf = null;
            else if (_matches.Count > 0) { _matchShut = _matchFrom; _matches.Clear(); _matchFor = null; }
            else if (_searching && _query != "") SetQuery("");
            else if (_full) { _full = _searching = false; }
            else CloseChat();
        }

        /// <summary>Enter while searching takes the chosen one rather than sending. True if it did.</summary>
        bool ChatEnterTakes()
        {
            if (!_full || !_searching || _query == "") return false;
            var them = Found();
            if (them.Count > 0) Take(them[Mathf.Clamp(_chosen, 0, them.Count - 1)]);
            SetQuery("");
            return true;
        }

        // ---------------------------------------------------------------- putting one in

        void Take(EmojiList.One o) => PutIn(EmojiList.Toned(o).ToString());

        /// <summary>At the caret, in place of whatever is selected. The keys go back to the line.</summary>
        void PutIn(string packed)
        {
            int at = _setCaret >= 0 ? _setCaret : _caretAt, from = _setCaret >= 0 ? _setCaret : _caretFrom;
            PutIn(packed, Mathf.Min(at, from), Mathf.Max(at, from));
        }

        void PutIn(string packed, int a, int b)
        {
            a = Mathf.Clamp(a, 0, _chatLine.Length); b = Mathf.Clamp(b, a, _chatLine.Length);
            _searching = false;
            if (_chatLine.Length - (b - a) + packed.Length > 300) return;
            _chatLine = _chatLine.Substring(0, a) + packed + _chatLine.Substring(b);
            _setCaret = a + packed.Length;
        }

        // ---------------------------------------------------------------- ":ca" lists what matches

        void LookForMatches()
        {
            int caret = Mathf.Clamp(_setCaret >= 0 ? _setCaret : _caretAt, 0, _chatLine.Length), i = caret - 1;
            while (i >= 0 && caret - i < 32 && (char.IsLetterOrDigit(_chatLine[i]) || _chatLine[i] == '_' || _chatLine[i] == '-' || _chatLine[i] == '+')) i--;
            bool is_ = i >= 0 && _chatLine[i] == ':' && caret - i > 2 && !Emoji.Is(_chatLine[i + 1]) && (i == 0 || _chatLine[i - 1] == ' ' || Emoji.Is(_chatLine[i - 1]));
            if (!is_) { _matches.Clear(); _matchFor = null; _matchFrom = -1; _matchShut = -1; return; }
            if (i == _matchShut) { _matchFrom = i; return; }
            _matchShut = -1;
            string q = _chatLine.Substring(i + 1, caret - i - 1);
            if (q == _matchFor && i == _matchFrom) return;
            _matchFor = q; _matchFrom = i; _matchAt = 0;
            _matches = EmojiList.Find(q, MostMatches);
        }

        void TakeMatch(int n)
        {
            if (n < 0 || n >= _matches.Count) return;
            string c = EmojiList.Toned(_matches[n]).ToString();
            PutIn(c, _matchFrom, _matchFrom + 1 + _matchFor.Length);
            _matches.Clear(); _matchFor = null; _matchFrom = -1;
        }

        // ---------------------------------------------------------------- keys

        /// <summary>Before the box sees an event: the keys that are the picker's. True if it took it (the event is used up,
        /// so nothing else may be drawn for it: a used event has no control ids).</summary>
        bool PickerKeys()
        {
            var e = Event.current;
            if (_searching && (e.type == EventType.ValidateCommand || e.type == EventType.ExecuteCommand)) { e.Use(); return true; }
            if (e.type != EventType.KeyDown) return false;
            if (e.keyCode == KeyCode.Tab || e.character == '\t')
            {
                if (e.keyCode == KeyCode.Tab)
                {
                    if (_matches.Count > 0) TakeMatch(_matchAt);
                    else { _full = !_full; _searching = _full; }
                }
                e.Use();
                return true;
            }
            if (_matches.Count > 0 && !_searching && (e.keyCode == KeyCode.DownArrow || e.keyCode == KeyCode.UpArrow))
            {
                _matchAt = (_matchAt + (e.keyCode == KeyCode.DownArrow ? 1 : _matches.Count - 1)) % _matches.Count;
                e.Use();
                return true;
            }
            if (!_full || !_searching) return false;
            int across = Across;
            switch (e.keyCode)
            {
                case KeyCode.Backspace: SetQuery(e.control || _query.Length < 2 ? "" : _query.Substring(0, _query.Length - 1)); break;
                case KeyCode.DownArrow: Choose(across); break;
                case KeyCode.UpArrow: Choose(-across); break;
                case KeyCode.RightArrow: Choose(1); break;
                case KeyCode.LeftArrow: Choose(-1); break;
                case KeyCode.V when e.control: Type(GUIUtility.systemCopyBuffer); break;
                default:
                    if (e.character >= ' ' && e.character != 127 && !e.control) Type(e.character.ToString());
                    break;
            }
            e.Use();
            return true;
        }

        void Type(string s)
        {
            s = new string((s ?? "").Where(c => c >= ' ' && !char.IsSurrogate(c) && !Emoji.PieceOf(c)).ToArray());
            if (s != "") SetQuery((_query + s).Length > 40 ? (_query + s).Substring(0, 40) : _query + s);
        }

        void SetQuery(string q) { _query = q; _chosen = 0; _scroll = _scrollTo = 0; }

        void Choose(int by)
        {
            var them = Found();
            if (them.Count == 0) return;
            _chosen = Mathf.Clamp(_chosen + by, 0, them.Count - 1);
            float y = HeadH + _chosen / Across * Cell, h = GridAt.height;
            if (y < _scrollTo) _scrollTo = y; else if (y + Cell > _scrollTo + h) _scrollTo = y + Cell - h;
        }

        // ---------------------------------------------------------------- where things are

        float RowY => 720 - 48 - 4 - RowH;
        float MatchesH => _matches.Count * MatchH + 10f;
        /// <summary>How far up the chat's lines go to leave room.</summary>
        float PickerHeight => !_typing ? 0f : RowH + 4f + Mathf.Max(_full ? FullH + 4f : 0f, _matches.Count > 0 ? MatchesH + 4f : 0f);
        Rect FullAt => new Rect(BoxX, RowY - 4f - FullH, BoxW, FullH);
        Rect SearchAt => new Rect(FullAt.x + 8, FullAt.y + 7, BoxW - 16, SearchH - 6);
        Rect GridAt => new Rect(FullAt.x + SideW, FullAt.y + SearchH + 6, BoxW - SideW - 8, FullH - SearchH - FootH - 8);
        int Across => Mathf.FloorToInt((GridAt.width - 10f) / Cell);

        List<EmojiList.One> Found() { Parts(); return _query != "" && _parts.Count > 0 ? _parts[0].them : new List<EmojiList.One>(); }

        void Parts()
        {
            if (_partsFor == _query && _parts.Count > 0) return;
            _partsFor = _query;
            _parts.Clear();
            if (_query != "") { var f = EmojiList.Find(_query); _parts.Add((f.Count == 0 ? "Nothing found" : f.Count == 1 ? "1 found" : f.Count + " found", -1, f)); return; }
            for (int c = 0; c < EmojiList.Categories.Length; c++) { int k = c; _parts.Add((EmojiList.Categories[c], c, EmojiList.All.Where(o => o.category == k).ToList())); }
        }

        float PartHeight(int i) => HeadH + Mathf.CeilToInt(_parts[i].them.Count / (float)Across) * Cell;

        // ---------------------------------------------------------------- drawing it, and the mouse

        static GUIStyle _round; GUIStyle _pickText, _pickSmall;

        /// <summary>A soft-cornered patch of a colour.</summary>
        static void Patch(Rect r, Color c)
        {
            if (_round == null || _round.normal.background == null)
            {
                const int n = 32, rad = 9;
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                for (int py = 0; py < n; py++)
                    for (int px = 0; px < n; px++)
                    {
                        float dx = Mathf.Max(0, Mathf.Max(rad - px - 0.5f, px + 0.5f - (n - rad))), dy = Mathf.Max(0, Mathf.Max(rad - py - 0.5f, py + 0.5f - (n - rad)));
                        t.SetPixel(px, py, new Color(1, 1, 1, Mathf.Clamp01(rad - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f)));
                    }
                t.Apply();
                _round = new GUIStyle { normal = { background = t }, border = new RectOffset(rad, rad, rad, rad) };
            }
            if (Event.current.type != EventType.Repaint) return;
            var was = GUI.color;
            GUI.color = c;
            _round.Draw(r, false, false, false, false);
            GUI.color = was;
        }

        static void Plate(Rect r) { Patch(new Rect(r.x - 1, r.y - 1, r.width + 2, r.height + 2), PickLine); Patch(r, PickPlate); }

        void Words(Rect r, string s, GUIStyle style, Color c, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            if (Event.current.type != EventType.Repaint) return;
            style.alignment = anchor;
            style.normal.textColor = c;
            style.Draw(r, s, false, false, false, false);
        }

        static void Picture(Rect cell, char c, float size)
        {
            if (Event.current.type != EventType.Repaint || Emoji.Sheet == null) return;
            GUI.DrawTextureWithTexCoords(new Rect(cell.center.x - size / 2, cell.center.y - size / 2, size, size), Emoji.Sheet, Emoji.Uv(c));
        }

        /// <summary>A chevron: up to grow, down to shrink.</summary>
        static void Arrow(Rect r, bool up, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            var was = GUI.color; GUI.color = c;
            for (int i = 0; i < 12; i++)
            {
                float t = i / 11f, x = Mathf.Lerp(-6f, 6f, t), y = (Mathf.Abs(x) - 3f) * (up ? 1 : -1);
                GUI.DrawTexture(new Rect(r.center.x + x - 1.2f, r.center.y + y * 0.8f - 1.2f, 2.4f, 2.4f), Texture2D.whiteTexture);
            }
            GUI.color = was;
        }

        /// <summary>One emoji to press: lit under the mouse; let go to put it in, held (or right-clicked) for its tones.</summary>
        void EmojiCell(Rect r, EmojiList.One o, bool chosen, Vector2 offset, float size)
        {
            var e = Event.current;
            var place = new Rect(r.position + offset, r.size);
            bool over = place.Contains(_mouse) && _tonesOf == null && (offset == Vector2.zero || GridAt.Contains(_mouse));      // (a row half behind the grid's edge can't be pressed there)
            if (e.type == EventType.Repaint)
            {
                if (over) _hover = o;
                if (over || chosen) Patch(new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2), chosen ? PickHot : new Color(1, 1, 1, 0.17f));
                Picture(r, EmojiList.Toned(o), over ? size * 1.12f : size);
                if (o.tones != null && over) { var was = GUI.color; GUI.color = PickFaint; GUI.DrawTexture(new Rect(r.xMax - 8, r.yMax - 8, 3, 3), Texture2D.whiteTexture); GUI.color = was; }
            }
            if (!over) return;
            if (e.type == EventType.MouseDown)
            {
                if (e.button == 1 && o.tones != null) { _tonesOf = o; _tonesAt = place; _pressed = null; }
                else if (e.button == 0) { _pressed = o; _pressedAt = place; _pressedWhen = Time.unscaledTime; }
                e.Use();
            }
            else if (e.type == EventType.MouseUp && e.button == 0 && _pressed == o) { _pressed = null; Take(o); e.Use(); }
        }

        /// <summary>The row, the whole set and the matches, over the box.</summary>
        void DrawPicker()
        {
            if (Event.current.type == EventType.Used) return;
            _pickText ??= new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = false, clipping = TextClipping.Clip, padding = new RectOffset() };
            _pickSmall ??= new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = false, clipping = TextClipping.Clip, padding = new RectOffset() };
            var e = Event.current;
            _mouse = e.mousePosition;
            // a click on the line gives it the keys again
            if (e.type == EventType.MouseDown && new Rect(BoxX, 720 - 48, BoxW, 34).Contains(_mouse)) _searching = false;
            if (e.type == EventType.Repaint)
            {
                _hover = null;
                if (_pressed != null && _pressed.tones != null && Time.unscaledTime - _pressedWhen > 0.35f) { _tonesOf = _pressed; _tonesAt = _pressedAt; _pressed = null; }
                _scroll = Mathf.Abs(_scrollTo - _scroll) < 0.5f ? _scrollTo : Mathf.Lerp(_scroll, _scrollTo, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
            }
            if (_tonesOf != null) TonesMouse();      // (over everything, so asked first; drawn last)

            // the row
            var row = new Rect(BoxX, RowY, BoxW, RowH);
            Plate(row);
            float w = (BoxW - 48f) / RowCount;
            for (int i = 0; i < _row.Count && i < RowCount; i++) EmojiCell(new Rect(row.x + 5 + i * w, row.y + 1, w, RowH - 2), _row[i], false, Vector2.zero, 25f);
            var more = new Rect(row.xMax - 40, row.y + 4, 35, RowH - 8);
            bool overMore = more.Contains(_mouse) && _tonesOf == null;
            Patch(more, overMore ? PickHot : PickSoft);
            Arrow(more, !_full, PickInk);
            if (overMore && e.type == EventType.MouseDown && e.button == 0) { _full = !_full; _searching = _full; e.Use(); }

            if (_full) DrawFull();
            if (_matches.Count > 0) DrawMatches();
            if (_tonesOf != null) DrawTones();
            if (e.type == EventType.MouseUp) { _pressed = null; _dragBar = false; }
            Shield(PickerHeight);
        }

        void DrawFull()
        {
            var e = Event.current;
            var at = FullAt;
            Parts();
            Plate(at);

            // the search
            var s = SearchAt;
            Patch(s, _searching ? new Color(1, 1, 1, 0.16f) : PickSoft);
            if (_query == "") Words(new Rect(s.x + 10, s.y, s.width - 20, s.height), _searching ? "Type to search" : "Search", _pickText, PickFaint);
            else Words(new Rect(s.x + 10, s.y, s.width - 20, s.height), _query, _pickText, PickInk);
            if (_searching && e.type == EventType.Repaint && Time.unscaledTime % 1f < 0.55f)
            {
                var was = GUI.color; GUI.color = PickHot;
                GUI.DrawTexture(new Rect(s.x + 10 + (_query == "" ? -3f : RunWidth(_query, _pickText) + 1f), s.y + 6, 2, s.height - 12), Texture2D.whiteTexture);
                GUI.color = was;
            }
            if (_query != "")
            {
                var x = new Rect(s.xMax - 64, s.y + 3, 60, s.height - 6);
                bool over = x.Contains(_mouse);
                Patch(x, over ? PickHot : PickSoft);
                Words(x, "Clear", _pickSmall, PickInk, TextAnchor.MiddleCenter);
                if (over && e.type == EventType.MouseDown) { SetQuery(""); _searching = true; e.Use(); return; }
            }
            if (e.type == EventType.MouseDown && s.Contains(_mouse)) { _searching = true; e.Use(); return; }

            // the grid, only the rows in sight
            var g = GridAt;
            int across = Across;
            float all = 0;
            for (int i = 0; i < _parts.Count; i++) all += PartHeight(i);
            float most = Mathf.Max(0, all - g.height);
            _scrollTo = Mathf.Clamp(_scrollTo, 0, most);
            if (e.type == EventType.ScrollWheel && at.Contains(_mouse)) { _scrollTo = Mathf.Clamp(_scrollTo + e.delta.y * 26f, 0, most); _tonesOf = null; e.Use(); return; }
            int now = 0;
            bool inside = g.Contains(_mouse);
            bool paint = e.type == EventType.Repaint;      // (only painting is clipped: a clip has its own idea of which presses are inside it)
            if (paint) GUI.BeginClip(g);
            float y = -_scroll;
            for (int i = 0, n = 0; i < _parts.Count; i++)
            {
                var (title, cat, them) = _parts[i];
                float h = PartHeight(i);
                if (y <= 4f) now = i;
                if (y + HeadH > 0 && y < g.height) Words(new Rect(4, y, g.width, HeadH), title, _pickSmall, PickFaint);
                int first = Mathf.Max(0, Mathf.FloorToInt((-y - HeadH) / Cell)), last = Mathf.FloorToInt((g.height - y - HeadH) / Cell);
                for (int k = first * across; k < them.Count && k < (last + 1) * across; k++)
                {
                    if (!inside && e.isMouse) break;
                    EmojiCell(new Rect(2 + k % across * Cell, y + HeadH + k / across * Cell, Cell, Cell), them[k], _query != "" && n + k == _chosen, g.position, 29f);
                    if (e.type == EventType.Used) break;
                }
                y += h; n += them.Count;
                if (e.type == EventType.Used) break;
            }
            if (paint) GUI.EndClip();
            if (e.type == EventType.Used) return;

            // how far down it is, and dragging it
            if (most > 0)
            {
                float tall = Mathf.Max(28f, g.height * g.height / all);
                var lane = new Rect(g.xMax - 4, g.y, 12, g.height);
                var thumb = new Rect(g.xMax - 2, g.y + (g.height - tall) * (_scroll / most), 6, tall);
                bool over = lane.Contains(_mouse);
                Patch(thumb, _dragBar || over ? PickHot : new Color(1, 1, 1, 0.25f));
                if (over && e.type == EventType.MouseDown) { _dragBar = true; }
                if (_dragBar && (e.type == EventType.MouseDown || e.type == EventType.MouseDrag))
                {
                    _scroll = _scrollTo = Mathf.Clamp01((_mouse.y - g.y - tall / 2) / (g.height - tall)) * most;
                    e.Use();
                    return;
                }
            }

            // the categories
            float ch = Mathf.Min(29f, (g.height) / EmojiList.Categories.Length);
            float from = 0;
            for (int c = 0; c < EmojiList.Categories.Length; c++)
            {
                var r = new Rect(at.x + 5, g.y + c * ch, SideW - 10, ch - 1);
                bool over = r.Contains(_mouse) && _tonesOf == null;
                bool lit = _query == "" && now == c;
                if (over || lit) Patch(r, lit ? PickHot : new Color(1, 1, 1, 0.17f));
                var of = Of(c);
                if (of != null) Picture(r, of.c, 20f);
                if (over && e.type == EventType.Repaint) { _hover = null; _footSays = EmojiList.Categories[c]; _footAt = Time.frameCount; }
                if (over && e.type == EventType.MouseDown)
                {
                    SetQuery(""); Parts();
                    from = 0; for (int i = 0; i < c; i++) from += PartHeight(i);
                    _scrollTo = from;
                    e.Use();
                    return;
                }
            }

            // what the one under the mouse (or the chosen one) is called
            var f = new Rect(at.x + 8, at.yMax - FootH, BoxW - 16, FootH - 2);
            var found = _query != "" ? Found() : null;
            var show = _hover ?? (found != null && found.Count > 0 ? found[Mathf.Clamp(_chosen, 0, found.Count - 1)] : null);
            if (_footAt == Time.frameCount) Words(new Rect(f.x + 4, f.y, f.width, f.height), _footSays, _pickText, PickInk);
            else if (show != null)
            {
                Picture(new Rect(f.x, f.y, 30, f.height), EmojiList.Toned(show), 24f);
                Words(new Rect(f.x + 36, f.y, f.width - 40 - (show.tones != null ? 150 : 0), f.height), show.name + "   :" + show.shorts[0] + ":", _pickText, PickInk);
                if (show.tones != null) Words(new Rect(f.x, f.y, f.width - 4, f.height), "Hold for skin tones", _pickSmall, PickFaint, TextAnchor.MiddleRight);
            }
            else Words(new Rect(f.x + 4, f.y, f.width, f.height), "Click to put one in. Type :ca in the line to find one without the mouse.", _pickSmall, PickFaint);

            // anywhere else on the panel: the click stays here
            if (e.type == EventType.MouseDown && at.Contains(_mouse)) e.Use();
        }

        string _footSays; int _footAt = -1;

        /// <summary>The picture a category is known by: its first emoji.</summary>
        static EmojiList.One Of(int category)
        {
            if (_signs == null)
            {
                _signs = new EmojiList.One[EmojiList.Categories.Length];
                for (int c = 0; c < _signs.Length; c++) { int k = c; _signs[c] = EmojiList.All.FirstOrDefault(o => o.category == k); }
            }
            return _signs[category];
        }
        static EmojiList.One[] _signs;

        void DrawMatches()
        {
            var e = Event.current;
            var at = new Rect(BoxX, RowY - 4f - MatchesH, BoxW, MatchesH);
            Plate(at);
            for (int i = 0; i < _matches.Count; i++)
            {
                var r = new Rect(at.x + 5, at.y + 5 + i * MatchH, at.width - 10, MatchH - 1);
                bool over = r.Contains(_mouse);
                if (i == _matchAt || over) Patch(r, i == _matchAt ? PickHot : new Color(1, 1, 1, 0.14f));
                Picture(new Rect(r.x + 4, r.y, 28, r.height), EmojiList.Toned(_matches[i]), 22f);
                Words(new Rect(r.x + 40, r.y, r.width - 100, r.height), _matches[i].name, _pickText, PickInk);
                if (i == _matchAt) Words(new Rect(r.x, r.y, r.width - 10, r.height), "Tab", _pickSmall, PickInk, TextAnchor.MiddleRight);
                if (over && e.type == EventType.MouseDown) { TakeMatch(i); e.Use(); return; }
            }
        }

        Rect TonesBox
        {
            get
            {
                float w = 6 * 40f + 10f;
                return new Rect(Mathf.Clamp(_tonesAt.center.x - w / 2, BoxX, BoxX + BoxW - w), _tonesAt.y - 50f, w, 46f);
            }
        }

        /// <summary>The tones' little bar: let go of the mouse over one, or click it. It becomes the tone for every hand and person.</summary>
        void TonesMouse()
        {
            var e = Event.current;
            if (e.type != EventType.MouseUp && e.type != EventType.MouseDown) return;
            var b = TonesBox;
            for (int i = 0; i < 6; i++)
                if (new Rect(b.x + 5 + i * 40f, b.y + 3, 40, 40).Contains(_mouse))
                {
                    if (e.type == EventType.MouseUp) { EmojiList.Tone = i - 1; var o = _tonesOf; _tonesOf = null; Take(o); }
                    e.Use();
                    return;
                }
            if (e.type == EventType.MouseDown) { _tonesOf = null; e.Use(); }      // (a click anywhere else puts it away)
        }

        void DrawTones()
        {
            var b = TonesBox;
            Plate(b);
            for (int i = 0; i < 6; i++)
            {
                var r = new Rect(b.x + 5 + i * 40f, b.y + 3, 40, 40);
                bool over = r.Contains(_mouse);
                if (over || EmojiList.Tone == i - 1) Patch(new Rect(r.x + 1, r.y + 1, 38, 38), over ? PickHot : PickSoft);
                Picture(r, EmojiList.Toned(_tonesOf, i - 1), 28f);
            }
        }

        // ---------------------------------------------------------------- what is behind it stays unpressed

        RectTransform _shield;

        /// <summary>An unseen plate under the picker and the box, so a click on them isn't also one on a button behind.</summary>
        void Shield(float height)
        {
            if (_shield == null)
            {
                if (height <= 0 || Headless) return;
                var c = new GameObject("Chat shield").AddComponent<Canvas>();
                c.transform.SetParent(transform, false);
                c.renderMode = RenderMode.ScreenSpaceOverlay;
                c.sortingOrder = 32000;
                c.gameObject.AddComponent<GraphicRaycaster>();
                var i = new GameObject("Plate").AddComponent<Image>();
                i.transform.SetParent(c.transform, false);
                i.color = Color.clear;
                _shield = i.rectTransform;
                _shield.anchorMin = _shield.anchorMax = _shield.pivot = Vector2.zero;
            }
            if (_shield.gameObject.activeSelf != height > 0) _shield.gameObject.SetActive(height > 0);
            if (height <= 0) return;
            float s = Screen.height / 720f;
            _shield.anchoredPosition = new Vector2(BoxX, 10f + Together.UI.MiniMap.ChatLift) * s;
            _shield.sizeDelta = new Vector2(BoxW, 38f + height) * s;
        }
    }
}
