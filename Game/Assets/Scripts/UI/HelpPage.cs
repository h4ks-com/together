using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Together.UI
{
    /// <summary>The menu's Help page: a search box on top, the topics down the left, the chosen page on the right
    /// (the shape she said yes to on 2026-12-22). The pages themselves are HelpBook's. Everything is on a plum panel:
    /// no writing stands bare over the game.</summary>
    public class HelpPage
    {
        const float Left = 84, Top = -182, ListW = 600, SearchH = 60, ListH = 618, RowH = 46, RowGap = 4, HeadH = 40;
        const float PageX = 716, PageW = 1120, PageH = 764, Pad = 34;

        readonly RectTransform _root, _listView, _list, _pageView, _page, _also;
        readonly InputField _search;
        readonly Text _title, _body, _none, _crumb;
        readonly Image _backPlate, _listThumb, _pageThumb;
        readonly Action _back;
        class Row { public HelpBook.Topic t; public Image plate; public Text text; public float y; }
        readonly List<Row> _rows = new List<Row>();
        readonly List<GameObject> _made = new List<GameObject>();
        float _listScroll, _listTall, _pageScroll, _pageTall;
        string _chosen = "start", _hover;
        bool _backHot;

        public bool Shown => _root.gameObject.activeSelf;
        public bool Typing => _search.isFocused;
        /// <summary>For checking: the page that is up, and how many topics the list shows.</summary>
        public string Chosen => _chosen;
        public int Listed => _rows.Count;

        public HelpPage(Transform canvas, Action back)
        {
            _back = back;
            _root = new GameObject("Help", typeof(RectTransform)).GetComponent<RectTransform>();
            _root.SetParent(canvas, false);
            _root.anchorMin = Vector2.zero; _root.anchorMax = Vector2.one; _root.offsetMin = _root.offsetMax = Vector2.zero;

            // ---- the search box
            var box = Look.Panel(_root, "Search", Look.Solid, true);
            var boxRt = Place((RectTransform)box.transform.parent, Left, Top, ListW, SearchH);
            var hint = Look.Words(boxRt, "Hint", 28, Look.Faint, TextAnchor.MiddleLeft);
            hint.text = "Search the guide: fish, lift, paint…"; hint.fontStyle = FontStyle.Italic; hint.horizontalOverflow = HorizontalWrapMode.Overflow;
            Fill(hint.rectTransform, 24, 20);
            var typed = Look.Words(boxRt, "Typed", 30, Look.Bright, TextAnchor.MiddleLeft);
            typed.fontStyle = FontStyle.Bold; typed.horizontalOverflow = HorizontalWrapMode.Overflow; typed.supportRichText = false;
            Fill(typed.rectTransform, 24, 20);
            box.raycastTarget = true;
            _search = boxRt.gameObject.AddComponent<InputField>();
            _search.textComponent = typed; _search.placeholder = hint; _search.targetGraphic = box;
            _search.transition = Selectable.Transition.None; _search.lineType = InputField.LineType.SingleLine; _search.characterLimit = 40;
            _search.customCaretColor = true; _search.caretColor = Look.Bright; _search.selectionColor = new Color(Look.Hot.r, Look.Hot.g, Look.Hot.b, 0.6f);
            _search.onValueChanged.AddListener(_ => { _listScroll = 0; FillList(true); });

            // ---- the topics
            var listPanel = Look.Panel(_root, "Topics", Look.Deep);
            listPanel.raycastTarget = true;      // (the wheel over it scrolls it, and a click between rows goes nowhere else)
            _listView = Place(listPanel.rectTransform, Left, Top - SearchH - 12, ListW, ListH);
            var mask = new GameObject("View", typeof(RectTransform)).GetComponent<RectTransform>();
            mask.SetParent(_listView, false); mask.anchorMin = Vector2.zero; mask.anchorMax = Vector2.one; mask.offsetMin = new Vector2(10, 10); mask.offsetMax = new Vector2(-10, -10);
            mask.gameObject.AddComponent<RectMask2D>();
            _list = new GameObject("List", typeof(RectTransform)).GetComponent<RectTransform>();
            _list.SetParent(mask, false); _list.anchorMin = new Vector2(0, 1); _list.anchorMax = new Vector2(1, 1); _list.pivot = new Vector2(0, 1); _list.sizeDelta = new Vector2(0, 100);
            _none = Look.Words(_listView, "None", 26, Look.Ink, TextAnchor.UpperLeft);
            Fill(_none.rectTransform, 26, 26); _none.rectTransform.offsetMax = new Vector2(-26, -22);
            _listThumb = Thumb(_listView);

            // ---- back
            _backPlate = Look.Panel(_root, "Back", Look.Row);
            _backPlate.raycastTarget = true;
            var backRt = Place(_backPlate.rectTransform, Left, Top - SearchH - 12 - ListH - 12, ListW, 60);
            var backWords = Look.Words(backRt, "Words", 34, Look.Ink, TextAnchor.MiddleLeft);
            backWords.text = "BACK"; backWords.fontStyle = FontStyle.Bold; Fill(backWords.rectTransform, 22, 22);
            var bt = backRt.gameObject.AddComponent<EventTrigger>();
            Hook(bt, EventTriggerType.PointerClick, () => _back?.Invoke());
            Hook(bt, EventTriggerType.PointerEnter, () => { _backHot = true; Paint(); });
            Hook(bt, EventTriggerType.PointerExit, () => { _backHot = false; Paint(); });

            // ---- the page
            var pagePanel = Look.Panel(_root, "Page", Look.Solid, true);
            pagePanel.raycastTarget = true;
            var pageRt = Place((RectTransform)pagePanel.transform.parent, PageX, Top, PageW, PageH);
            _crumb = Look.Words(pageRt, "Group", 22, Look.Edge, TextAnchor.UpperLeft);
            _crumb.fontStyle = FontStyle.Bold; Top2(_crumb.rectTransform, Pad, 22, PageW - Pad * 2, 30);
            _title = Look.Words(pageRt, "Title", 44, Look.Bright, TextAnchor.UpperLeft);
            _title.fontStyle = FontStyle.Bold; _title.horizontalOverflow = HorizontalWrapMode.Overflow; Top2(_title.rectTransform, Pad, 50, PageW - Pad * 2, 60);
            _pageView = new GameObject("View", typeof(RectTransform)).GetComponent<RectTransform>();
            _pageView.SetParent(pageRt, false); Top2(_pageView, Pad, 122, PageW - Pad * 2 - 6, PageH - 122 - 86);
            _pageView.gameObject.AddComponent<RectMask2D>();
            _page = new GameObject("Words", typeof(RectTransform)).GetComponent<RectTransform>();
            _page.SetParent(_pageView, false); _page.anchorMin = new Vector2(0, 1); _page.anchorMax = new Vector2(1, 1); _page.pivot = new Vector2(0, 1); _page.sizeDelta = new Vector2(0, 100);
            _body = Look.Words(_page, "Body", 27, Look.Ink, TextAnchor.UpperLeft);
            _body.supportRichText = true; _body.lineSpacing = 1.14f;
            _body.rectTransform.anchorMin = new Vector2(0, 1); _body.rectTransform.anchorMax = new Vector2(1, 1); _body.rectTransform.pivot = new Vector2(0, 1);
            _body.rectTransform.offsetMin = new Vector2(0, -100); _body.rectTransform.offsetMax = new Vector2(-14, 0);
            _pageThumb = Thumb(pageRt, 122, 86);
            // "see also": the pages that go with this one, along the bottom
            _also = new GameObject("Also", typeof(RectTransform)).GetComponent<RectTransform>();
            _also.SetParent(pageRt, false); _also.anchorMin = _also.anchorMax = new Vector2(0, 0); _also.pivot = new Vector2(0, 0);
            _also.anchoredPosition = new Vector2(Pad, 22); _also.sizeDelta = new Vector2(PageW - Pad * 2, 48);

            _root.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ showing

        public void Show(bool on, string topic = null)
        {
            if (on && topic != null && HelpBook.Get(topic) != null) { _chosen = topic; if (_search.text.Length > 0) _search.SetTextWithoutNotify(""); }
            _root.gameObject.SetActive(on);
            if (!on) return;
            FillList(false);
            ShowPage(true);
        }

        /// <summary>For checking: type in the search box as a hand would.</summary>
        public void TestSearch(string words) { _search.text = words ?? ""; }
        public void TestChoose(string id) { Choose(id); }

        void FillList(bool chooseFirst)
        {
            foreach (var g in _made) UnityEngine.Object.Destroy(g);
            _made.Clear(); _rows.Clear();
            string q = _search.text.Trim();
            var found = HelpBook.Find(q);
            _none.text = found.Count == 0 ? "No page has that word. Try another one, or a shorter one: 'fish', 'door', 'money'." : "";
            float y = 0;
            string group = null;
            foreach (var t in found)
            {
                if (q.Length == 0 && t.group != group)
                {
                    group = t.group;
                    var h = Look.Words(_list, "Group " + group, 22, Look.Edge, TextAnchor.LowerLeft);
                    h.text = group.ToUpperInvariant(); h.fontStyle = FontStyle.Bold; h.horizontalOverflow = HorizontalWrapMode.Overflow;
                    Row2(h.rectTransform, y, HeadH); h.rectTransform.offsetMin += new Vector2(12, 6);
                    _made.Add(h.gameObject); y -= HeadH;
                }
                var plate = Look.Panel(_list, t.title, Look.Row);
                plate.raycastTarget = true;
                Row2(plate.rectTransform, y, RowH);
                var words = Look.Words(plate.transform, "Words", 27, Look.Ink, TextAnchor.MiddleLeft);
                words.text = t.title; words.fontStyle = FontStyle.Bold; words.horizontalOverflow = HorizontalWrapMode.Overflow;
                Fill(words.rectTransform, 18, 12);
                var trig = plate.gameObject.AddComponent<EventTrigger>();
                string id = t.id;
                Hook(trig, EventTriggerType.PointerClick, () => Choose(id));
                Hook(trig, EventTriggerType.PointerEnter, () => { _hover = id; Paint(); });
                Hook(trig, EventTriggerType.PointerExit, () => { if (_hover == id) _hover = null; Paint(); });
                _rows.Add(new Row { t = t, plate = plate, text = words, y = -y });
                _made.Add(plate.gameObject);
                y -= RowH + RowGap;
            }
            _listTall = -y;
            _list.sizeDelta = new Vector2(0, _listTall);
            if (chooseFirst && found.Count > 0 && q.Length > 0) { _chosen = found[0].id; ShowPage(true); }
            ScrollList(0, q.Length == 0);
            Paint();
        }

        void Choose(string id)
        {
            if (HelpBook.Get(id) == null) return;
            bool listed = _rows.Any(r => r.t.id == id);
            _chosen = id;
            if (!listed) { _search.SetTextWithoutNotify(""); FillList(false); }      // (a "see also" page the search had left out)
            ShowPage(true);
            ScrollList(0, true);
            Paint();
        }

        void ShowPage(bool fromTop)
        {
            var t = HelpBook.Get(_chosen) ?? HelpBook.All[0];
            _chosen = t.id;
            _crumb.text = t.group.ToUpperInvariant();
            _title.text = t.title;
            _body.text = HelpBook.Rich(t);
            float wide = _pageView.rect.width - 14;
            if (wide < 50) wide = PageW - Pad * 2 - 20;
            var set = _body.GetGenerationSettings(new Vector2(wide, 0));
            _pageTall = _body.cachedTextGeneratorForLayout.GetPreferredHeight(_body.text, set) / _body.pixelsPerUnit + 12;
            _body.rectTransform.offsetMin = new Vector2(0, -_pageTall);
            _page.sizeDelta = new Vector2(0, _pageTall);
            if (fromTop) _pageScroll = 0;
            ScrollPage(0);

            foreach (Transform c in _also) UnityEngine.Object.Destroy(c.gameObject);
            float x = 0;
            if (t.also.Length > 0)
            {
                var lead = Look.Words(_also, "See also", 24, Look.Ink, TextAnchor.MiddleLeft);
                lead.text = "See also"; lead.horizontalOverflow = HorizontalWrapMode.Overflow;
                float lw = lead.preferredWidth + 16; Pill(lead.rectTransform, x, lw); x += lw;
                foreach (var id in t.also)
                {
                    var o = HelpBook.Get(id); if (o == null) continue;
                    var pill = Look.Panel(_also, o.title, Look.Tile); pill.raycastTarget = true;
                    var w = Look.Words(pill.transform, "Words", 23, Look.Bright, TextAnchor.MiddleCenter);
                    w.text = o.title; w.fontStyle = FontStyle.Bold; w.horizontalOverflow = HorizontalWrapMode.Overflow; Fill(w.rectTransform, 0, 0);
                    float pw = w.preferredWidth + 36;
                    if (x + pw > PageW - Pad * 2) break;      // (no room for another: the list on the left has it)
                    Pill(pill.rectTransform, x, pw); x += pw + 10;
                    var trig = pill.gameObject.AddComponent<EventTrigger>();
                    string to = id; var img = pill;
                    Hook(trig, EventTriggerType.PointerClick, () => Choose(to));
                    Hook(trig, EventTriggerType.PointerEnter, () => img.color = Look.Hot);
                    Hook(trig, EventTriggerType.PointerExit, () => img.color = Look.Tile);
                }
            }
        }

        void Paint()
        {
            foreach (var r in _rows)
            {
                bool on = r.t.id == _chosen, hot = r.t.id == _hover;
                r.plate.color = on ? Look.Hot : hot ? Look.Tile : Look.Row;
                r.text.color = on || hot ? Look.Bright : Look.Ink;
            }
            _backPlate.color = _backHot ? Look.Hot : Look.Row;
        }

        // ------------------------------------------------------------------ scrolling and keys

        void ScrollList(float by, bool reveal = false)
        {
            float view = ListH - 20, most = Mathf.Max(0, _listTall - view);
            _listScroll += by;
            if (reveal)
            {
                var r = _rows.FirstOrDefault(x => x.t.id == _chosen);
                if (r != null)
                {
                    if (r.y - HeadH < _listScroll) _listScroll = r.y - HeadH;
                    if (r.y + RowH > _listScroll + view) _listScroll = r.y + RowH - view;
                }
            }
            _listScroll = Mathf.Clamp(_listScroll, 0, most);
            _list.anchoredPosition = new Vector2(0, _listScroll);
            Bar(_listThumb, _listScroll, _listTall, view, ListH - 20, 10);
        }

        void ScrollPage(float by)
        {
            float view = PageH - 122 - 86, most = Mathf.Max(0, _pageTall - view);
            _pageScroll = Mathf.Clamp(_pageScroll + by, 0, most);
            _page.anchoredPosition = new Vector2(0, _pageScroll);
            Bar(_pageThumb, _pageScroll, _pageTall, view, view, 122);
        }

        static void Bar(Image thumb, float at, float tall, float view, float track, float top)
        {
            bool need = tall > view + 1;
            thumb.gameObject.SetActive(need);
            if (!need) return;
            float h = Mathf.Max(40, track * view / tall), room = track - h;
            thumb.rectTransform.sizeDelta = new Vector2(6, h);
            thumb.rectTransform.anchoredPosition = new Vector2(-8, -top - room * at / (tall - view));
        }

        /// <summary>Each frame the page is up: the wheel, and the keys that move through the topics and the page.</summary>
        public void Tick()
        {
            if (!Shown) return;
            var mouse = Mouse.current; var kb = Keyboard.current;
            float wheel = mouse != null ? mouse.scroll.ReadValue().y : 0f;
            if (Mathf.Abs(wheel) > 0.1f && mouse != null)
            {
                Vector2 p = mouse.position.ReadValue();
                if (RectTransformUtility.RectangleContainsScreenPoint(_listView, p, null)) ScrollList(-Mathf.Sign(wheel) * (RowH + RowGap) * 2);
                else ScrollPage(-Mathf.Sign(wheel) * 90);
            }
            if (kb == null) return;
            if (kb.downArrowKey.wasPressedThisFrame) Step(1);
            if (kb.upArrowKey.wasPressedThisFrame) Step(-1);
            if (kb.pageDownKey.wasPressedThisFrame) ScrollPage(420);
            if (kb.pageUpKey.wasPressedThisFrame) ScrollPage(-420);
            if (!Typing && kb.slashKey.wasPressedThisFrame) { _search.Select(); _search.ActivateInputField(); }
        }

        void Step(int dir)
        {
            if (_rows.Count == 0) return;
            int at = _rows.FindIndex(r => r.t.id == _chosen);
            at = at < 0 ? 0 : Mathf.Clamp(at + dir, 0, _rows.Count - 1);
            _chosen = _rows[at].t.id;
            ShowPage(true); ScrollList(0, true); Paint();
        }

        // ------------------------------------------------------------------ small things

        static RectTransform Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(w, h);
            return rt;
        }
        static void Top2(RectTransform rt, float x, float down, float w, float h) => Place(rt, x, -down, w, h);
        static void Fill(RectTransform rt, float left, float right)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(left, 0); rt.offsetMax = new Vector2(-right, 0);
        }
        static void Row2(RectTransform rt, float y, float h)
        {
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0, 1);
            rt.offsetMin = new Vector2(0, y - h); rt.offsetMax = new Vector2(-12, y);
        }
        static void Pill(RectTransform rt, float x, float w)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 0.5f); rt.pivot = new Vector2(0, 0.5f);
            rt.anchoredPosition = new Vector2(x, 0); rt.sizeDelta = new Vector2(w, 42);
        }
        static Image Thumb(RectTransform panel, float top = 10, float bottom = 10)
        {
            var img = new GameObject("Thumb", typeof(RectTransform)).AddComponent<Image>();
            img.transform.SetParent(panel, false); img.color = Look.Edge; img.raycastTarget = false;
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(1, 1); img.rectTransform.pivot = new Vector2(1, 1);
            return img;
        }
        static void Hook(EventTrigger trig, EventTriggerType type, Action act)
        {
            var e = new EventTrigger.Entry { eventID = type };
            e.callback.AddListener(_ => act());
            trig.triggers.Add(e);
        }
    }
}
