using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Together.Build
{
    /// <summary>
    /// Build mode's drawer down the left of the screen (the room stays in view beside it), the same for all four modes:
    /// the mode buttons over it, a search box that filters as you type, a list down its left edge, and a grid that
    /// scrolls up and down. Furnish: the categories, and pictures of the furniture. Decorate: the groups of paints,
    /// papers, panels, floors and ceilings, and pictures of each. Floor plan: what can be done to the house (add or take
    /// off a storey, start again), and the tools. Street: what can be done to whatever is chosen (a plot, a road, a
    /// tree) or to the whole street, and the tools. Pointing at a picture shows it big beside the drawer.
    /// </summary>
    public partial class BuildMode
    {
        RectTransform _drawer, _drawerCats, _drawerGrid, _preview;
        ScrollRect _drawerScroll;
        GridLayoutGroup _drawerLayout;
        InputField _search;
        Text _drawerCount, _previewName, _previewAbout;
        RawImage _previewPic;

        class Meta { public string set, about; public Vector3 size; }
        readonly Dictionary<string, Meta> _meta = new Dictionary<string, Meta>();

        static readonly (string id, string label)[] Sets = { ("china", "China"), ("brazil", "Brazil"), ("russia", "Russia") };
        const float DrawerW = 640f, CatW = 168f;

        /// <summary>Is the search box being typed in (then keys are letters, not build mode's keys)?</summary>
        bool Typing => _search != null && _search.isFocused || _named != null && _named.isFocused;
        InputField _named;

        void ReadMeta(JToken it)
        {
            string id = (string)it["id"];
            var m = new Meta { about = (string)it["name"] ?? id, set = (string)it["set"] };
            if (m.set == null && id.StartsWith("chinese_")) m.set = "china";
            if (it["size"] is JArray s && s.Count == 3) m.size = new Vector3((float)s[0], (float)s[1], (float)s[2]);
            _meta[id] = m;
        }

        /// <summary>A short name for a tile: what comes before the description ("Mahjong table: square, ..." is a
        /// Mahjong table).</summary>
        static string ShortName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            int cut = name.IndexOf(':');
            if (cut < 0) cut = name.IndexOf(',');
            var s = (cut > 0 ? name.Substring(0, cut) : name).Trim();
            return char.ToUpper(s[0]) + s.Substring(1);
        }

        string CatLabel(string c) => c == null ? "" : c == "park" ? "Skate park" : c == "wild" ? "Wild trees" : c == "wildplants" ? "Wild plants and rocks" : RestCat(c) is string rest ? rest : char.ToUpper(c[0]) + c.Substring(1);

        void BuildDrawer()
        {
            var d = new GameObject("Catalog drawer").AddComponent<Image>();
            d.transform.SetParent(_canvas.transform, false);
            d.color = Plate;
            _drawer = d.rectTransform;
            _drawer.anchorMin = new Vector2(0, 0); _drawer.anchorMax = new Vector2(0, 1); _drawer.pivot = new Vector2(0, 0.5f);
            _drawer.offsetMin = new Vector2(10, 10); _drawer.offsetMax = new Vector2(10 + DrawerW, -72);

            // the search box across the top
            var box = new GameObject("Search").AddComponent<Image>();
            box.transform.SetParent(_drawer, false);
            box.color = Together.UI.Look.Tile;
            var brt = box.rectTransform;
            brt.anchorMin = new Vector2(0, 1); brt.anchorMax = new Vector2(1, 1); brt.pivot = new Vector2(0.5f, 1);
            brt.offsetMin = new Vector2(12, -60); brt.offsetMax = new Vector2(-12, -12);
            var text = MakeText(box.transform, "Text", 24, Together.UI.Look.Bright, TextAnchor.MiddleLeft);
            text.supportRichText = false;
            var hint = MakeText(box.transform, "Placeholder", 24, Together.UI.Look.Faint, TextAnchor.MiddleLeft);
            hint.text = "Search everything…";
            hint.fontStyle = FontStyle.Italic;
            foreach (var t in new[] { text, hint }) { t.rectTransform.offsetMin = new Vector2(16, 0); t.rectTransform.offsetMax = new Vector2(-56, 0); }
            _search = box.gameObject.AddComponent<InputField>();
            _search.textComponent = text;
            _search.placeholder = hint;
            _search.lineType = InputField.LineType.SingleLine;
            _search.onValueChanged.AddListener(_ => FillTiles());
            // a cross to clear it
            var clear = Button(box.transform, "✕", () => { _search.text = ""; FillTiles(); });
            var crt = clear.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(1, 0.5f); crt.anchorMax = new Vector2(1, 0.5f); crt.pivot = new Vector2(1, 0.5f);
            crt.sizeDelta = new Vector2(40, 40); crt.anchoredPosition = new Vector2(-4, 0);

            // categories down the left edge (they scroll if there are more than fit)
            var catsGo = new GameObject("Categories");
            var cart = catsGo.AddComponent<RectTransform>();
            cart.SetParent(_drawer, false);
            cart.anchorMin = new Vector2(0, 0); cart.anchorMax = new Vector2(0, 1); cart.pivot = new Vector2(0, 1);
            cart.offsetMin = new Vector2(12, 12); cart.offsetMax = new Vector2(12 + CatW, -70);
            catsGo.AddComponent<RectMask2D>();
            var cscroll = catsGo.AddComponent<ScrollRect>();
            cscroll.horizontal = false; cscroll.scrollSensitivity = 30; cscroll.movementType = ScrollRect.MovementType.Clamped;
            _drawerCats = new GameObject("List").AddComponent<RectTransform>();
            _drawerCats.SetParent(cart, false);
            _drawerCats.anchorMin = new Vector2(0, 1); _drawerCats.anchorMax = new Vector2(1, 1); _drawerCats.pivot = new Vector2(0.5f, 1);
            _drawerCats.sizeDelta = Vector2.zero;      // exactly the frame's width (a new one is 100 wider, and its left edge was cut off)
            var cl = _drawerCats.gameObject.AddComponent<VerticalLayoutGroup>();
            cl.spacing = 5; cl.childControlWidth = true; cl.childForceExpandWidth = true; cl.childControlHeight = true; cl.childForceExpandHeight = false;
            _drawerCats.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            cscroll.content = _drawerCats;

            // how many are shown, over the grid
            _drawerCount = MakeText(_drawer, "Count", 18, Ink, TextAnchor.MiddleLeft);
            var nrt = _drawerCount.rectTransform;
            nrt.anchorMin = new Vector2(0, 1); nrt.anchorMax = new Vector2(1, 1); nrt.pivot = new Vector2(0, 1);
            nrt.offsetMin = new Vector2(CatW + 26, -96); nrt.offsetMax = new Vector2(-12, -68);

            // the grid of pictures
            var gridGo = new GameObject("Grid");
            var grt = gridGo.AddComponent<RectTransform>();
            grt.SetParent(_drawer, false);
            grt.anchorMin = new Vector2(0, 0); grt.anchorMax = new Vector2(1, 1);
            grt.offsetMin = new Vector2(CatW + 24, 12); grt.offsetMax = new Vector2(-10, -100);
            gridGo.AddComponent<RectMask2D>();
            _drawerScroll = gridGo.AddComponent<ScrollRect>();
            _drawerScroll.horizontal = false; _drawerScroll.scrollSensitivity = 45; _drawerScroll.movementType = ScrollRect.MovementType.Clamped;
            _drawerGrid = new GameObject("Content").AddComponent<RectTransform>();
            _drawerGrid.SetParent(grt, false);
            _drawerGrid.anchorMin = new Vector2(0, 1); _drawerGrid.anchorMax = new Vector2(1, 1); _drawerGrid.pivot = new Vector2(0.5f, 1);
            _drawerGrid.sizeDelta = Vector2.zero;
            var g = _drawerGrid.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(138, 166); g.spacing = new Vector2(8, 8);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount; g.constraintCount = 3;
            _drawerGrid.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _drawerScroll.content = _drawerGrid;
            _drawerLayout = g;

            // the big picture of whatever is pointed at, beside the drawer
            var pv = new GameObject("Preview").AddComponent<Image>();
            pv.transform.SetParent(_canvas.transform, false);
            pv.color = Plate;
            pv.raycastTarget = false;
            _preview = pv.rectTransform;
            _preview.anchorMin = _preview.anchorMax = new Vector2(0, 0); _preview.pivot = new Vector2(0, 0);
            _preview.sizeDelta = new Vector2(400, 500); _preview.anchoredPosition = new Vector2(DrawerW + 22, 10);
            var bg = new GameObject("Back").AddComponent<Image>();
            bg.transform.SetParent(_preview, false);
            bg.color = Together.UI.Look.Tile;
            bg.raycastTarget = false;
            var bgr = bg.rectTransform;
            bgr.anchorMin = new Vector2(0, 1); bgr.anchorMax = new Vector2(1, 1); bgr.pivot = new Vector2(0.5f, 1);
            bgr.sizeDelta = new Vector2(-20, 376); bgr.anchoredPosition = new Vector2(0, -10);
            _previewPic = new GameObject("Picture").AddComponent<RawImage>();
            _previewPic.transform.SetParent(bg.transform, false);
            _previewPic.raycastTarget = false;
            var ppr = _previewPic.rectTransform;
            ppr.anchorMin = Vector2.zero; ppr.anchorMax = Vector2.one; ppr.offsetMin = new Vector2(8, 8); ppr.offsetMax = new Vector2(-8, -8);
            _previewName = MakeText(_preview, "Name", 24, Ink, TextAnchor.UpperLeft);
            _previewName.fontStyle = FontStyle.Bold;
            var pnr = _previewName.rectTransform;
            pnr.anchorMin = new Vector2(0, 0); pnr.anchorMax = new Vector2(1, 0); pnr.pivot = new Vector2(0, 0);
            pnr.sizeDelta = new Vector2(-24, 34); pnr.anchoredPosition = new Vector2(12, 80);
            _previewAbout = MakeText(_preview, "About", 17, Ink, TextAnchor.UpperLeft);
            var par = _previewAbout.rectTransform;
            par.anchorMin = new Vector2(0, 0); par.anchorMax = new Vector2(1, 0); par.pivot = new Vector2(0, 0);
            par.sizeDelta = new Vector2(-24, 74); par.anchoredPosition = new Vector2(12, 6);
            _preview.gameObject.SetActive(false);
        }

        Text MakeText(Transform parent, string name, int size, Color colour, TextAnchor align)
        {
            var t = new GameObject(name).AddComponent<Text>();
            t.transform.SetParent(parent, false);
            t.font = _font; t.fontSize = size; t.color = colour; t.alignment = align; t.raycastTarget = false;
            t.gameObject.AddComponent<Together.UI.UnitsFollow>();      // (measurements as this player reads them)
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            var rt = t.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            return t;
        }

        /// <summary>The drawer, set for the mode build mode is in (every mode has it).</summary>
        void ShowDrawer()
        {
            if (_drawer == null) return;
            bool on = true;
            if (_search != null)
                _search.placeholder.GetComponent<Text>().text = _mode == "paint" ? "Search paints, papers, floors…" : _mode == "plan" ? "Search the tools…" : _mode == "street" ? "Search the tools and trees…" : "Search everything…";
            _drawer.gameObject.SetActive(on);
            if (!on) { _preview.gameObject.SetActive(false); if (Typing) _search.DeactivateInputField(); }
            // the mode buttons sit over the drawer at the top; what to do is said beside it
            if (_modes != null)
            {
                _modes.anchorMin = _modes.anchorMax = on ? new Vector2(0, 1) : new Vector2(0, 0);
                _modes.pivot = on ? new Vector2(0, 1) : new Vector2(0, 0);
                _modes.anchoredPosition = on ? new Vector2(0, -6) : new Vector2(0, 262);
            }
            if (_info != null)
            {
                // beside the drawer, as wide as the screen leaves (it wraps rather than running off the edge)
                var irt = _info.rectTransform;
                irt.anchorMin = new Vector2(0, 1); irt.anchorMax = new Vector2(1, 1); irt.pivot = new Vector2(0, 1);
                irt.offsetMin = new Vector2(DrawerW + 30, -84 - 240); irt.offsetMax = new Vector2(-30, -84);
                _info.horizontalOverflow = HorizontalWrapMode.Wrap; _info.verticalOverflow = VerticalWrapMode.Overflow;
            }
            if (_swatches != null) _swatches.anchoredPosition = new Vector2(on ? DrawerW / 2 : 0, on ? 20 : 272);
        }

        string Query => _search != null ? _search.text.Trim() : "";

        /// <summary>Test (-tg-drawertest): each mode in turn, its list, how many its grid shows, and a search, to the log.</summary>
        public System.Collections.IEnumerator TestDrawer()
        {
            if (!_active) Toggle();
            foreach (var (mode, find) in new[] { ("things", "chair"), ("paint", "wood"), ("plan", "door"), ("street", "tree"), ("things", "russian") })
            {
                SetMode(mode);
                yield return null; yield return null;
                var side = string.Join(" | ", _tabs.Cast<Transform>().Select(t => { var x = t.GetComponentInChildren<Text>(); return x != null ? x.text : t.name; }));
                Debug.Log($"[Drawer] {mode}: list [{side}]; {_drawerCount.text}; {_drawerGrid.childCount} in the grid; drawer showing {_drawer.gameObject.activeInHierarchy}, list width {((RectTransform)_drawerCats.parent).rect.width:0}/{_drawerCats.rect.width:0}, grid width {((RectTransform)_drawerGrid.parent).rect.width:0}/{_drawerGrid.rect.width:0}");
                _search.text = find;
                yield return null; yield return null;
                Debug.Log($"[Drawer] {mode}: search \"{find}\": {_drawerCount.text}");
                _search.text = "";
                yield return null;
            }
            Debug.Log("[Drawer] done");
        }

        /// <summary>Does the search find this (every word typed somewhere in these)? Everything, when nothing is typed.</summary>
        bool Found(params string[] text)
        {
            string q = Query;
            if (q == "") return true;
            string hay = string.Join(" ", text).ToLowerInvariant();
            return q.ToLowerInvariant().Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries).All(w => hay.Contains(w));
        }

        /// <summary>The grid's cells for the mode: pictures three across, or the tools' cards two across.</summary>
        void SetGrid()
        {
            if (_drawerLayout == null) return;
            bool cards = _mode == "plan" || _mode == "street" || _mode == "pools";
            _drawerLayout.constraintCount = cards ? 2 : 3;
            _drawerLayout.cellSize = cards ? new Vector2(211, 176) : _mode == "paint" ? new Vector2(138, 176) : new Vector2(138, 166);
        }

        /// <summary>A list button down the drawer's edge (a category, a group, or something to do).</summary>
        GameObject SideButton(string label, string name, System.Action click)
        {
            var b = Button(_tabs, label, click);
            b.name = name;
            b.AddComponent<LayoutElement>().preferredHeight = label.Length > 16 ? 52 : 40;
            var t = b.GetComponentInChildren<Text>();
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 13; t.resizeTextMaxSize = 20;
            t.rectTransform.offsetMin = new Vector2(8, 0); t.rectTransform.offsetMax = new Vector2(-8, 0);
            return b;
        }

        /// <summary>A small heading in the list down the drawer's edge.</summary>
        void SideHeading(string text)
        {
            var head = MakeText(_tabs, "Heading", 17, Ink, TextAnchor.MiddleLeft);
            head.text = text;
            head.gameObject.AddComponent<LayoutElement>().preferredHeight = 30;
        }

        /// <summary>The list down the edge: the chosen one lit (not while searching, when the search decides).</summary>
        void LightTabs()
        {
            if (_tabs == null) return;
            string on = "Tab_" + (_mode == "paint" ? _paintGroup : _mode == "things" ? _category : "");
            foreach (Transform t in _tabs)
            {
                var img = t.GetComponent<Image>();
                if (img == null || !t.name.StartsWith("Tab_")) continue;
                bool chosen = (_mode == "things" || _mode == "paint") && Query == "" && t.name == on;
                img.color = chosen ? Hot : Together.UI.Look.Deep;
            }
        }

        int FillDrawer()
        {
            if (_drawer == null) return 0;
            string q = Query;

            // what to show: what the search finds (every word somewhere in its name, what it is, its category or the
            // country it comes from), or the chosen category
            IEnumerable<(string id, string cat, string name)> items;
            string what;
            if (q != "")
            {
                var words = q.ToLowerInvariant().Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
                items = _catalogue.Where(it =>
                {
                    _meta.TryGetValue(it.id, out var m);
                    string hay = (it.name + " " + it.id.Replace('_', ' ') + " " + it.cat + " " + (m?.set == "china" ? "china chinese" : m?.set == "brazil" ? "brazil brazilian" : m?.set == "russia" ? "russia russian" : "")).ToLowerInvariant();
                    return words.All(w => hay.Contains(w));
                })
                // names that start with the search first
                .OrderBy(it => ShortName(it.name).ToLowerInvariant().StartsWith(words[0]) ? 0 : 1).ThenBy(it => ShortName(it.name));
                what = "found";
            }
            else
            {
                items = _catalogue.Where(it => it.cat == _category || (_category == Together.Items.UserItems.OwnCategory && Together.Items.UserItems.Is(it.id)));
                what = "in " + CatLabel(_category);
            }
            var list = items.ToList();
            _drawerCount.text = list.Count == 0 ? (q != "" ? $"Nothing called \"{q}\"" : "Nothing here yet") : $"{list.Count} {what}";

            foreach (var it in list)
            {
                var id = it.id;
                var tile = new GameObject(id).AddComponent<Image>();
                tile.transform.SetParent(_drawerGrid, false);
                tile.color = Together.UI.Look.Tile;
                var pic = new GameObject("Picture").AddComponent<RawImage>();
                pic.transform.SetParent(tile.transform, false);
                pic.texture = Thumb(id);
                pic.raycastTarget = false;
                var prt = pic.rectTransform;
                prt.anchorMin = new Vector2(0, 1); prt.anchorMax = new Vector2(1, 1); prt.pivot = new Vector2(0.5f, 1);
                prt.sizeDelta = new Vector2(-8, 124); prt.anchoredPosition = new Vector2(0, -4);
                var label = MakeText(tile.transform, "Name", 15, Together.UI.Look.Bright, TextAnchor.MiddleCenter);
                label.text = ShortName(it.name);
                var lrt = label.rectTransform;
                lrt.anchorMin = new Vector2(0, 0); lrt.anchorMax = new Vector2(1, 0); lrt.pivot = new Vector2(0.5f, 0);
                lrt.sizeDelta = new Vector2(-6, 36); lrt.anchoredPosition = new Vector2(0, 2);
                tile.gameObject.AddComponent<Button>().onClick.AddListener(() => { if (Typing) _search.DeactivateInputField(); StartPlacing(id); });
                var trig = tile.gameObject.AddComponent<EventTrigger>();
                var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                var name = it.name;
                enter.callback.AddListener(_ => ShowPreview(id, name, pic.texture));
                trig.triggers.Add(enter);
                var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
                exit.callback.AddListener(_ => _preview.gameObject.SetActive(false));
                trig.triggers.Add(exit);
                // the scroll wheel over a tile still scrolls the grid
                var scroll = new EventTrigger.Entry { eventID = EventTriggerType.Scroll };
                scroll.callback.AddListener(e => _drawerScroll.OnScroll((PointerEventData)e));
                trig.triggers.Add(scroll);
            }
            return list.Count;
        }

        /// <summary>Pointing at a tile shows this big beside the drawer; the wheel over it still scrolls the grid.</summary>
        void PreviewOnHover(GameObject tile, System.Action show)
        {
            var trig = tile.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => show());
            trig.triggers.Add(enter);
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => _preview.gameObject.SetActive(false));
            trig.triggers.Add(exit);
            var scroll = new EventTrigger.Entry { eventID = EventTriggerType.Scroll };
            scroll.callback.AddListener(e => _drawerScroll.OnScroll((PointerEventData)e));
            trig.triggers.Add(scroll);
        }

        void ShowPreviewOf(Texture pic, string name, string about)
        {
            _preview.gameObject.SetActive(true);
            _previewPic.texture = pic;
            _previewName.text = name;
            _previewAbout.text = about;
        }

        void ShowPreview(string id, string name, Texture pic)
        {
            _preview.gameObject.SetActive(true);
            _previewPic.texture = pic;
            _previewName.text = ShortName(name);
            _meta.TryGetValue(id, out var m);
            var it = _catalogue.FirstOrDefault(c => c.id == id);
            var bits = new List<string>();
            if (m != null && m.size != Vector3.zero)
            {
                // width x depth x height, in the units people use for furniture
                string U(float v) => Together.UI.Units.Length(v);
                bits.Add($"{U(m.size.x)} wide, {U(m.size.y)} deep, {U(m.size.z)} high");
            }
            bits.Add(CatLabel(it.cat) + (m?.set != null ? " · " + Sets.FirstOrDefault(s => s.id == m.set).label : ""));
            string about = name.Contains(":") ? name.Substring(name.IndexOf(':') + 1).Trim() : "";
            if (about != "") bits.Add(char.ToUpper(about[0]) + about.Substring(1));
            _previewAbout.text = string.Join("\n", bits);
        }
    }
}
