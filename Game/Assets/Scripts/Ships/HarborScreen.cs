using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Cooking;
using Together.Player;
using Together.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Together.Ships
{
    /// <summary>The harbor's screen: what is traded and for how much, one's own things in the hold, the shipyard with the ship turning before one's eyes, the tavern.</summary>
    public class HarborScreen : ShipScreen
    {
        ShipHarbor _h; string _page; RectTransform _body, _tabs; Text _money, _note; List<ShipState> _here = new List<ShipState>(); int _at; bool _again; float _next, _noteTill;
        ShipState Mine => _here.Count == 0 ? null : _here[_at % _here.Count];

        public static void Open(ShipHarbor h, string page)
        {
            var s = Begin<HarborScreen>(1640, 960); if (s == null) return; s._h = h; s._page = page; s.Make(); ShipBook.Told += s.Heard; Wallet.Changed += s.Again;
        }
        void Heard(ShipState _) => _again = true; void Again() => _again = true;
        protected override void OnDestroy() { ShipBook.Told -= Heard; Wallet.Changed -= Again; Away(); base.OnDestroy(); }

        void Make()
        {
            Txt(panel, _h.name, 42, 44, 22, 620, 60, TextAnchor.MiddleLeft, Look.Bright); _money = Txt(panel, "", 28, 1140, 28, 270, 50, TextAnchor.MiddleRight, Look.Bright); Btn(panel, "Close", Look.Tile, Close, 1446, 28, 150, 50);
            _tabs = new GameObject("Tabs", typeof(RectTransform)).GetComponent<RectTransform>(); _tabs.SetParent(panel, false); Place(_tabs, 44, 92, 1552, 54); _body = new GameObject("Body", typeof(RectTransform)).GetComponent<RectTransform>(); _body.SetParent(panel, false); Place(_body, 44, 160, 1552, 726); _note = Txt(panel, "", 24, 44, 894, 1552, 50, TextAnchor.MiddleLeft, Look.Bright); Turn(_page);
        }
        void Say(string s) { if (_note == null || string.IsNullOrEmpty(s)) return; _note.text = Units.Text(s); _noteTill = Time.unscaledTime + 14f; }
        void Ask(string what, JObject a, Action<bool> then = null) { a["harbor"] = _h.id; if (a["ship"] == null && Mine != null) a["ship"] = Mine.key; ShipAsk.Send(what, a, (ok, said) => { if (this == null) return; Say(said); if (ok) Games.Sounds.Play("clink", me.transform.position, 0.35f); then?.Invoke(ok); _again = true; }); }

        void Turn(string page)
        {
            if (page != "yard") Away(); _page = page; _here = ShipBook.Mine(ShipBook.Me).Concat(ShipBook.All.Where(s => !ShipBook.Same(s.owner, ShipBook.Me) && ShipBook.May(s, ShipBook.Me))).Where(s => !s.sunk && ShipHarbor.Flat(ShipTrade.PlaceOf(s), _h.At) < _h.Round + 40f).ToList();
            Empty(_tabs); float x = 0; void Tab(string id, string name) { Btn(_tabs, name, _page == id ? Look.Hot : Look.Tile, () => { _note.text = ""; Turn(id); }, x, 0, 210, 52, 24); x += 222; }
            Tab("board", "Trade"); if (Mine != null) Tab("hold", "My things"); if (_h.shipyard) Tab("yard", "Shipyard"); if (_h.tavern != null) Tab("tavern", "Tavern");
            if (_page != "yard" && Mine != null) { var s = Mine; Btn(_tabs, ShipTrade.Called(s) + (_here.Count > 1 ? "  (next)" : ""), Look.Solid, () => { _at++; Turn(_page); }, 1100, 0, 452, 52, 24); }
            Empty(_body); _live = null; _money.text = Food.Money(Wallet.Mine); if (_page == "yard") Yard(); else if (_page == "tavern") Tavern(); else if (_page == "hold") Hold(); else Board();
        }
        protected override void Update()
        {
            using var tookHere = Hitches.Took("ship screens");
            base.Update(); if (this == null || _body == null) return; if (_note.text.Length > 0 && Time.unscaledTime > _noteTill) _note.text = "";
            if (_again && Time.unscaledTime > _next) { _next = Time.unscaledTime + 0.25f; _again = false; if (_draw == null && !_typing) { float was = Scrolled; Turn(_page); Scrolled = was; } else { _again = true; _money.text = Food.Money(Wallet.Mine); } }
            Look3D();
        }
        RectTransform _scroll; float Scrolled { get => _scroll != null ? _scroll.anchoredPosition.y : 0; set { if (_scroll != null) _scroll.anchoredPosition = new Vector2(_scroll.anchoredPosition.x, value); } }
        protected override void Esc() { if (_draw != null) { EndDraw(); return; } Close(); }

        // ------------------------------------------------------------------ trade

        void Board()
        {
            var s = Mine; bool hand = s == null; string top = s != null ? $"In the hold: {ShipTrade.Used(s)} of {ShipTrade.Most(s)}.  {(s.crew > 0 ? "Your crew loads and unloads." : $"Loading by the harbor's hands: {Food.Money(ShipTrade.Hands)} a crate.")}{(s.owed > 0 ? $"  Still owed on her: {Food.Money(s.owed)} (a quarter of each sale)." : "")}" : "No ship of yours lies here. You can still buy up to six crates at a time, carry them by hand, and sell what you set down by the board.";
            Txt(_body, top, 23, 4, 0, 1540, 40);
            float[] c = { 20, 400, 560, 760, 960, 1100 }; string[] n = { "A crate of", "You pay", "They pay", "Best elsewhere", hand ? "By the board" : "Aboard", "" }; for (int i = 0; i < 5; i++) Txt(_body, n[i], 20, c[i], 44, 200, 32, TextAnchor.MiddleLeft, Look.Faint);
            var list = _scroll = Scroller(_body, 0, 80, 1552, 646); float y = 0; int Have(string g) => hand ? ShipTrade.OnQuay(_h, g).Count : ShipTrade.Count(s, g);
            foreach (var g in ShipTrade.Goods.OrderByDescending(g => Have(g.id) > 0).ThenByDescending(g => _h.makes.Contains(g.id)).ThenByDescending(g => ShipTrade.Sells(_h, g)).ThenByDescending(g => _h.wants.Contains(g.id)).ThenBy(g => g.name))
            {
                bool sells = ShipTrade.Sells(_h, g); int have = Have(g.id); if (!sells && have == 0 && !_h.wants.Contains(g.id)) continue; string id = g.id; var row = Card(list, 0, y, 1536, 62, Look.Row); y += 68; string mark = _h.makes.Contains(g.id) ? "made here" : _h.wants.Contains(g.id) ? "wanted here" : g.Loot ? "rare" : "";
                Txt(row.transform, g.name, 25, 20, 0, 240, 62, TextAnchor.MiddleLeft, Look.Bright); Txt(row.transform, mark + (g.size > 1 ? (mark.Length > 0 ? ", " : "") + $"takes {g.size} places" : ""), 17, 226, 0, 166, 62, TextAnchor.MiddleLeft, Look.Faint); Txt(row.transform, sells ? Food.Money(ShipTrade.Buys(_h, g)) : "-", 25, 400, 0, 150, 62); Txt(row.transform, Food.Money(ShipTrade.Pays(_h, g)), 25, 560, 0, 180, 62, TextAnchor.MiddleLeft, _h.wants.Contains(g.id) ? Look.Bright : Look.Ink);
                string best = "not seen yet"; float bp = 0; foreach (var l in ShipTrade.Last) if (l.Key != _h.id && l.Value.pays.TryGetValue(g.id, out float p) && p > bp) { bp = p; best = $"{Food.Money(p)} in {ShipHarbor.Of(l.Key)?.name}"; } Txt(row.transform, best, 19, 760, 0, 196, 62, TextAnchor.MiddleLeft, bp > 0 ? Look.Ink : Look.Faint); Txt(row.transform, have.ToString(), 25, 980, 0, 90, 62, TextAnchor.MiddleLeft, have > 0 ? Look.Bright : Look.Faint);
                void Do(string what, int k) { var a = new JObject { ["good"] = id, ["n"] = k, ["hand"] = hand }; Ask(what, a); } if (sells) { Btn(row.transform, "Buy 1", Look.Tile, () => Do("buy", 1), 1090, 8, 100, 46, 20); if (g.id != "fairy_dust") Btn(row.transform, hand ? "Buy 6" : "Buy 10", Look.Tile, () => Do("buy", hand ? 6 : 10), 1198, 8, 100, 46, 20); } if (have > 0) { Btn(row.transform, "Sell 1", Look.Hot, () => Do("sell", 1), 1312, 8, 100, 46, 20); Btn(row.transform, "Sell all", Look.Hot, () => Do("sell", 500), 1420, 8, 104, 46, 20); }
            }
            Tall(list, y);
        }

        // ------------------------------------------------------------------ one's own things in the hold

        void Hold()
        {
            var s = Mine; if (s == null) { Turn("board"); return; } Txt(_body, $"In the hold: {ShipTrade.Used(s)} of {ShipTrade.Most(s)}. Each thing of your own takes two places.", 23, 4, 0, 1540, 40);
            Txt(_body, "Near you on the quay", 24, 4, 50, 740, 40, TextAnchor.MiddleLeft, Look.Bright); Txt(_body, "Stowed aboard", 24, 796, 50, 740, 40, TextAnchor.MiddleLeft, Look.Bright);
            var l = _scroll = Scroller(_body, 0, 96, 748, 630); var r = Scroller(_body, 792, 96, 748, 630); float y = 0; var p0 = me.transform.position;
            foreach (var p in Placed.All.Values.Where(q => q != null && q.key != null && q.gameObject.activeInHierarchy && !q.IsHouseFurniture && !ShipRooms.Aboard(q) && !string.IsNullOrEmpty(q.catalogueId) && !q.catalogueId.StartsWith("clone:") && (q.transform.position - p0).sqrMagnitude < 14 * 14).OrderBy(q => (q.transform.position - p0).sqrMagnitude).Take(60)) { string key = p.key; var row = Card(l, 0, y, 736, 58, Look.Row); y += 64; Txt(row.transform, Cap(ShipSmall.NameOf(p.catalogueId)), 24, 18, 0, 540, 58); Btn(row.transform, "Stow", Look.Hot, () => Ask("load", new JObject { ["key"] = key }), 590, 7, 130, 44, 21); }
            if (y == 0) Txt(l, "Nothing of yours stands here. Bring a chair, a lamp, a whole kitchen: whatever is set down by the harbor's board can go into the hold.", 22, 8, 6, 700, 100, TextAnchor.UpperLeft, Look.Faint); Tall(l, y); y = 0;
            for (int i = 0; i < s.stowed.Count; i++) { int k = i; var row = Card(r, 0, y, 736, 58, Look.Row); y += 64; Txt(row.transform, Cap(ShipSmall.NameOf(s.stowed[i])), 24, 18, 0, 540, 58); Btn(row.transform, "Unload", Look.Tile, () => Ask("unload", new JObject { ["i"] = k }), 590, 7, 130, 44, 21); } if (y == 0) Txt(r, "Nothing yet.", 22, 8, 6, 700, 40, TextAnchor.UpperLeft, Look.Faint); Tall(r, y);
        }
        static string Cap(string s) => Inventory.Cap(s);

        // ------------------------------------------------------------------ the tavern

        string _rumor;
        void Tavern()
        {
            var words = Card(_body, 0, 0, 1552, 150); if (_rumor == null) _rumor = "\"Sit down, sit down. Something warm? What will it be?\""; Txt(words.transform, _rumor, 28, 34, 10, 1480, 130, TextAnchor.MiddleLeft, Look.Bright); float y = 172;
            void Row(string head, string text, string button, Action go, bool on = true) { var c = Card(_body, 0, y, 1552, 84, Look.Row); Txt(c.transform, head, 26, 26, 6, 1080, 40, TextAnchor.MiddleLeft, Look.Bright); Txt(c.transform, text, 20, 26, 42, 1140, 36); var b = Btn(c.transform, button, Look.Hot, go, 1230, 15, 296, 54, 23); b.interactable = on; y += 96; }
            Row("What have you heard?", "Where something is dear, and where it is cheap. It is true today.", "Ask", () => { ShipAsk.Send("rumor", new JObject { ["harbor"] = _h.id }, (ok, said) => { if (this == null) return; _rumor = said; Turn("tavern"); }); });
            Row("An old map", "Drawn by hand, with a cross on it and a riddle beside it. Somebody buried something.", "Buy, " + Food.Money(ShipTreasure.MapPrice(_h)), () => Ask("map", new JObject()));
            Row("A shovel", "What a map is worth without one: nothing. Hold it and press Use to dig.", "Buy, " + Food.Money(ShipTreasure.ShovelPrice), () => Ask("shovel", new JObject()));
            var s = Mine; if (s == null) { Row("Hands for a crew", "They sail with you once a ship of yours lies in this harbor.", "No ship here", () => { }, false); return; }
            int most = ShipTrade.CrewMost(s.plan), free = most - s.crew; Row($"Hands for {ShipTrade.Called(s)}", $"{s.crew} of {most} aboard. They set sails, load cargo, man the guns and patch holes.", free > 0 ? $"Hire one, {Food.Money(ShipTrade.HandPrice)}" : "No room for more", () => Ask("crew", new JObject { ["n"] = 1 }), free > 0);
            if (free > 1) Row("A full crew", $"{free} more, all at once.", $"Hire {free}, {Food.Money(ShipTrade.HandPrice * free)}", () => Ask("crew", new JObject { ["n"] = free })); if (s.crew > 0) Row("Leave", "One of them stays ashore, with your thanks.", "Let one go", () => Ask("crew", new JObject { ["n"] = -1 }));
        }

        // ------------------------------------------------------------------ the shipyard

        string _key, _plan, _name, _part = "Hull"; ShipLook _was, _look; ShipStudio _studio; Camera _cam; RenderTexture _rt; RawImage _live; float _turn = 35, _tilt = 9, _far = 1.25f; bool _held; GameObject _draw; readonly List<GameObject> _guns = new List<GameObject>(); static readonly string[] PartTabs = { "Hull", "Sails", "Flag", "Carvings", "Cannons", "Name", "Stores" };

        void Pick(ShipState s, string plan) { _key = s?.key; _plan = s?.plan ?? plan; _was = s != null ? Shipyard.Copy(s.look) : new ShipLook(); _look = Shipyard.Copy(_was); _name = s?.name ?? ""; Fresh(); }
        void Fresh()
        {
            if (_studio != null) { _studio.Clear(); Destroy(_studio.gameObject); _studio = null; } var plan = ShipPlan.Get(_plan); if (plan == null || Town.Town.Blind) return; _studio = ShipStudio.Make(plan, Draft(), false);
            if (_cam == null) { _rt = new RenderTexture(1040, 760, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "ship in the yard" }; _own.Add(_rt); _cam = new GameObject("shipyard camera").AddComponent<Camera>(); _cam.fieldOfView = 32; _cam.nearClipPlane = 0.5f; _cam.farClipPlane = 400; _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0.42f, 0.22f, 0.42f); _cam.targetTexture = _rt; } Arm();
        }
        ShipState Draft() { var real = ShipBook.Of(_key); return new ShipState { key = "yard", plan = _plan, name = _name, look = _look }; }
        void Redress() { if (_studio != null) { _studio.Dress(Draft()); Arm(); } }
        void Arm()
        {
            foreach (var g in _guns) if (g != null) Destroy(g); _guns.Clear(); foreach (var c in _studio.plan.cannons) { string k = Shipyard.GunAt(_look, c.id); if (string.IsNullOrEmpty(k)) continue; var g = new GameObject("cannon " + c.id); g.transform.SetParent(_studio.transform, false); g.transform.localPosition = ShipPlan.V(c.at); g.transform.localRotation = Quaternion.Euler(0, c.yaw, 0); { var pre = Resources.Load<GameObject>("Ships/parts/cannon_" + k) ?? Resources.Load<GameObject>("Ships/cannon_" + k); if (pre != null) { var m = Instantiate(pre, g.transform); m.transform.localScale *= _plan == "brig" ? 0.8f : 1f; foreach (var r in m.GetComponentsInChildren<Renderer>()) r.sharedMaterials = r.sharedMaterials.Select(q => ShipDress.Mat(q == null ? "iron" : _studio.plan.materials.TryGetValue(q.name, out var role) ? role : q.name, _look)).ToArray(); } } _guns.Add(g); }
        }
        void Away() { if (_draw != null) EndDraw(); _guns.Clear(); if (_studio != null) { _studio.Clear(); Destroy(_studio.gameObject); _studio = null; } if (_cam != null) { _cam.targetTexture = null; Destroy(_cam.gameObject); _cam = null; } _plan = null; }
        void Look3D()
        {
            if (_cam == null || _studio == null || _live == null) return; if (!_held) _turn += Time.unscaledDeltaTime * 7f; var p = _studio.plan; float size = Mathf.Max(p.length, p.height * 1.15f), far = size * _far / Mathf.Tan(16f * Mathf.Deg2Rad) * 0.5f; var mid = _studio.transform.position + Vector3.up * p.height * 0.36f; var q = Quaternion.Euler(_tilt, _turn, 0); _cam.transform.SetPositionAndRotation(mid - q * Vector3.forward * far, q); _cam.farClipPlane = far + size * 1.5f;
        }
        class Drag3 : MonoBehaviour, IDragHandler, IPointerDownHandler, IPointerUpHandler, IScrollHandler { public HarborScreen s; public void OnPointerDown(PointerEventData e) => s._held = true; public void OnPointerUp(PointerEventData e) => s._held = false; public void OnDrag(PointerEventData e) { s._turn += e.delta.x * 0.25f; s._tilt = Mathf.Clamp(s._tilt - e.delta.y * 0.15f, -4f, 60f); } public void OnScroll(PointerEventData e) => s._far = Mathf.Clamp(s._far * (1 - e.scrollDelta.y * 0.08f), 0.3f, 1.6f); }

        void Yard()
        {
            if (_plan == null || (_key != null && ShipBook.Of(_key) == null)) Pick(Mine, "brig"); var real = _key != null ? ShipBook.Of(_key) : null; if (real != null && Changed(real.look, _was)) { _was = Shipyard.Copy(real.look); }
            // which ship
            float x = 0; foreach (var s in _here) { var one = s; Btn(_body, ShipTrade.Called(s), _key == s.key ? Look.Hot : Look.Tile, () => { Pick(one, null); Turn("yard"); }, x, 0, 220, 46, 21); x += 230; if (x > 700) break; } foreach (var h in Shipyard.Hulls) { if (ShipPlan.Get(h.id) == null || !_h.Takes(h.id)) continue; string id = h.id; Btn(_body, "New " + h.name.ToLowerInvariant(), _key == null && _plan == id ? Look.Hot : Look.Tile, () => { Pick(null, id); Turn("yard"); }, x, 0, 180, 46, 21); x += 190; }
            _live = Pic(_body, _rt, 0, 58, 820, 600); _live.raycastTarget = true; var d = _live.gameObject.AddComponent<Drag3>(); d.s = this; Txt(_body, "Drag to turn her, scroll to come closer.", 17, 8, 628, 500, 26, TextAnchor.MiddleLeft, Look.Ink);
            // what to change
            x = 840; float ty = 0; foreach (var t in PartTabs) { if (t == "Stores" && real == null) continue; string tab = t; Btn(_body, t, _part == t ? Look.Hot : Look.Tile, () => { _part = tab; Turn("yard"); }, x, ty, 170, 46, 20); x += 178; if (x > 1400) { x = 840; ty += 52; } } if (_part == "Stores" && real == null) _part = "Hull";
            var l = _scroll = Scroller(_body, 840, 116, 712, 542); float y = 0; void Head(string s) { Txt(l, s, 22, 4, y, 690, 34, TextAnchor.MiddleLeft, Look.Bright); y += 38; } void Note(string s, float h = 30) { Txt(l, s, 18, 4, y, 690, h, TextAnchor.UpperLeft, Look.Ink); y += h + 6; }
            if (_part == "Hull") { Colors(l, ref y, "wood", "Wood of the hull"); Colors(l, ref y, "paint", "Paint"); Colors(l, ref y, "trim", "Trim and carving"); Colors(l, ref y, "deck", "Deck"); Head("Years at sea"); Slide(l, _look.wear, v => { _look.wear = Mathf.Round(v * 10) / 10; Soon(); }, 8, y + 6, 560); y += 40; Note("Brand new on the left, old and weathered on the right. Costs nothing."); }
            else if (_part == "Sails")
            {
                Colors(l, ref y, "sails", "Sailcloth"); Head("Pattern"); Grid(l, ref y, ShipPictures.Patterns.Where(p => p.id != "own" || _look.sailPicture != null).Select(p => (p.id, p.name, (Texture)ShipPictures.Sail(p.id, ShipDress.Of("sails", _look.sails).c, ShipDress.Of("sails", Second).c, _look.sailPicture))), _look.pattern, id => { _look.pattern = id; Re(); }, 104, 92); Colors(l, ref y, "sails2", "Color of the pattern");
                Head("A picture of your own"); Btn(l, "Draw it by hand", Look.Hot, () => StartDraw(false), 4, y, 230, 48, 21); Btn(l, "A picture from this computer", Look.Tile, () => PickFile("Choose a picture for the sails", b => Own(b, false)), 246, y, 320, 48, 21); y += 60; Head("Tatters"); Slide(l, _look.tatters, v => { _look.tatters = Mathf.Round(v * 10) / 10; Soon(); }, 8, y + 6, 560); y += 40; Note("Whole on the left, in rags on the right. Only looks: she sails the same.");
            }
            else if (_part == "Flag") { Head("The flag at the top"); Grid(l, ref y, ShipPictures.Flags.Select(f => (f.id, f.name + (ShipTreasure.IsUnique("flag", f.id) && !ShipTreasure.Has(ShipBook.Me, "flag", f.id) ? " (in a chest)" : ""), (Texture)ShipPictures.Flag(f.id, null))).Concat(_look.flagPicture != null ? new[] { ("own", "My own", (Texture)ShipPictures.Flag("own", _look.flagPicture)) } : new (string, string, Texture)[0]), _look.flag, id => { _look.flag = id; Re(); }, 158, 105); Btn(l, "Draw a flag by hand", Look.Hot, () => StartDraw(true), 4, y, 230, 48, 21); Btn(l, "A picture from this computer", Look.Tile, () => PickFile("Choose a picture for the flag", b => Own(b, true)), 246, y, 320, 48, 21); y += 60; }
            else if (_part == "Carvings") { foreach (var (w, name) in new[] { ("figurehead", "Figurehead"), ("stern", "Stern"), ("lantern", "Stern lanterns"), ("wheel", "Wheel"), ("nest", "Crow's nest") }) Words(l, ref y, w, name); }
            else if (_part == "Cannons") Cannons(l, ref y);
            else if (_part == "Name") { Head("The name on the back of the ship"); var f = Field(l, _name, "Name her", 24, 4, y, 560, 60); f.onValueChanged.AddListener(v => { _name = v; Soon(); }); y += 76; Note(real != null ? $"Painting a new name on costs {Food.Money(Shipyard.NamePrice)}." : "With a new ship the name is free."); }
            else Stores(l, ref y, real); Tall(l, y + 8); Bill(real);
        }
        string Second => _look.more.GetValueOrDefault("sails2") ?? (_look.sails == "black" ? "cream" : "red");
        static bool Changed(ShipLook a, ShipLook b) => JObject.FromObject(a).ToString() != JObject.FromObject(b).ToString();
        void Re() { Redress(); float was = Scrolled; Turn("yard"); Scrolled = was; }
        void Soon() { CancelInvoke(nameof(Later)); Invoke(nameof(Later), 0.25f); } void Later() { Redress(); if (_page == "yard" && _foot != null) Bill(_key != null ? ShipBook.Of(_key) : null); }

        RectTransform _foot;
        /// <summary>At the bottom: what it comes to, and the button.</summary>
        void Bill(ShipState real)
        {
            if (_foot != null) { _foot.gameObject.SetActive(false); Destroy(_foot.gameObject); } _foot = Card(_body, 0, 666, 1552, 60, Look.Solid).rectTransform; float extra = Shipyard.Cost(_plan, _was, _look, ShipBook.Me, out string no);
            if (real != null)
            {
                bool named = _name.Trim() != (real.name ?? ""); if (named) extra += Shipyard.NamePrice; bool any = named || Changed(_look, _was); Txt(_foot, no ?? (any ? extra < 0 ? $"The yard gives {Food.Money(-extra)} for the old cannons{(real.owed > 0 ? ", off what you owe" : "")}." : extra == 0 ? "This costs nothing." : $"The work comes to {Food.Money(extra)}." : $"{ShipTrade.Called(real)}, as she lies at the pier."), 23, 24, 0, 1000, 60, TextAnchor.MiddleLeft, no != null ? Look.Warn : Look.Bright); if (!any) return;
                Btn(_foot, "As she was", Look.Tile, () => { _look = Shipyard.Copy(_was); _name = real.name ?? ""; Re(); }, 1090, 7, 190, 46, 21); Btn(_foot, "Have it done", Look.Hot, () => Ask("look", new JObject { ["ship"] = real.key, ["look"] = JObject.FromObject(_look), ["name"] = _name }, ok => { if (ok) { var r = ShipBook.Of(_key); if (r != null) { _was = Shipyard.Copy(r.look); _look = Shipyard.Copy(r.look); _name = r.name; } } }), 1294, 7, 240, 46, 22).interactable = no == null; return;
            }
            var h = Shipyard.Of(_plan); extra = Mathf.Max(0, extra); Txt(_foot, no ?? $"{h.name}: {Food.Money(h.price + extra)}{(extra > 0 ? $" ({Food.Money(extra)} of it for how she looks)" : "")}. Or {Food.Money(Shipyard.Down(h) + extra)} now, the rest out of what her cargo brings.", 21, 24, 0, 880, 60, TextAnchor.MiddleLeft, no != null ? Look.Warn : Look.Bright);
            void Buy(bool loan) => Ask("newship", new JObject { ["plan"] = _plan, ["loan"] = loan, ["look"] = JObject.FromObject(_look), ["name"] = _name }, ok => { string k = (string)ShipAsk.Got?["ship"]; if (ok) { _plan = null; _key = k; var s = ShipBook.Of(k); if (s != null) { Turn("yard"); Pick(s, null); } } }); Btn(_foot, "Pay a part now, " + Food.Money(Shipyard.Down(h) + extra), Look.Tile, () => Buy(true), 916, 7, 330, 46, 20).interactable = no == null; Btn(_foot, "Buy her, " + Food.Money(h.price + extra), Look.Hot, () => Buy(false), 1256, 7, 280, 46, 21).interactable = no == null;
        }

        string Price(string what, ShipDress.Pick p) { if (what == "sails2") return ""; if (ShipTreasure.IsUnique(what, p.id)) return ShipTreasure.Has(ShipBook.Me, what, p.id) ? "found" : "in a chest"; return p.price <= 0 ? "" : Food.Money(p.price * (_plan == "galleon" ? 2 : 1)); }
        void Colors(RectTransform l, ref float y, string what, string head)
        {
            Txt(l, head, 22, 4, y, 690, 34, TextAnchor.MiddleLeft, Look.Bright); y += 38; float x = 4; string now = what == "sails2" ? Second : Shipyard.Get(_look, what); foreach (var p in ShipDress.Picks[what == "sails2" ? "sails" : what])
            {
                string id = p.id; if (x > 600) { x = 4; y += 98; } bool on = now == id; var b = Img(l, p.name, on ? Look.Edge : Look.Tile, true); Place(b.rectTransform, x, y, 92, 58); var c = Img(b.transform, "Color", id == "none" || id == "wood" ? ShipDress.Of("wood", _look.wood).c : p.c, true); Stretch(c.rectTransform, 5, 5, 5, 5); c.raycastTarget = false; b.gameObject.AddComponent<Button>().onClick.AddListener(() => { Shipyard.Set(_look, what, id); Re(); });
                Txt(l, p.name + (Price(what, p) is string q && q.Length > 0 ? "\n" + q : ""), 14, x - 3, y + 59, 98, 36, TextAnchor.UpperCenter); x += 100;
            }
            y += 106;
        }
        void Words(RectTransform l, ref float y, string what, string head)
        {
            Txt(l, head, 22, 4, y, 690, 34, TextAnchor.MiddleLeft, Look.Bright); y += 38; float x = 4; foreach (var p in ShipDress.Picks[what]) { if (!ShipDress.Have(what, p.id)) continue; string id = p.id, q = Price(what, p); if (x > 500) { x = 4; y += 56; } Btn(l, p.name + (q.Length > 0 ? ", " + q : ""), Shipyard.Get(_look, what) == id ? Look.Hot : Look.Tile, () => { Shipyard.Set(_look, what, id); Re(); }, x, y, 222, 48, 19); x += 230; } y += 66;
        }
        void Grid(RectTransform l, ref float y, IEnumerable<(string id, string name, Texture pic)> all, string now, Action<string> pick, float w, float h)
        {
            float x = 4; foreach (var (id, name, pic) in all) { string k = id; if (x + w > 700) { x = 4; y += h + 34; } var b = Img(l, name, now == id ? Look.Edge : Look.Tile, false); Place(b.rectTransform, x, y, w, h); Pic(b.transform, pic, 5, 5, w - 10, h - 10); b.gameObject.AddComponent<Button>().onClick.AddListener(() => pick(k)); Txt(l, name, 15, x - 4, y + h + 1, w + 8, 26, TextAnchor.MiddleCenter); x += w + 12; } y += h + 42;
        }
        string _gun = "iron";
        void Cannons(RectTransform l, ref float y)
        {
            Txt(l, "Choose a cannon, then the places it goes to.", 20, 4, y, 690, 30); y += 38; foreach (var k in ShipGuns.Kinds) { string id = k.id; var c = Card(l, 0, y, 696, 74, _gun == id ? Look.Hot : Look.Tile); c.gameObject.AddComponent<Button>().onClick.AddListener(() => { _gun = id; float was = Scrolled; Turn("yard"); Scrolled = was; }); Txt(c.transform, k.name, 23, 18, 4, 460, 34, TextAnchor.MiddleLeft, Look.Bright); Txt(c.transform, k.words, 17, 18, 36, 660, 32, TextAnchor.MiddleLeft, Look.Bright); Txt(c.transform, Food.Money(k.price) + " each", 21, 480, 4, 200, 34, TextAnchor.MiddleRight, Look.Bright); y += 82; }
            { var c = Card(l, 0, y, 696, 46, _gun == "" ? Look.Hot : Look.Tile); c.gameObject.AddComponent<Button>().onClick.AddListener(() => { _gun = ""; float was = Scrolled; Turn("yard"); Scrolled = was; }); Txt(c.transform, "No cannon: an empty place, and less weight", 20, 18, 0, 660, 46, TextAnchor.MiddleLeft, Look.Bright); y += 58; }
            var plan = ShipPlan.Get(_plan); void All() { foreach (var c in plan.cannons) _look.guns[c.id] = _gun; Re(); } Btn(l, "Everywhere", Look.Tile, All, 0, y, 200, 46, 20); Txt(l, "The yard takes old ones back for half.", 17, 214, y, 480, 46); y += 58;
            foreach (var side in plan.cannons.GroupBy(c => c.side)) { Txt(l, side.Key == "port" ? "Left side" : side.Key == "starboard" ? "Right side" : Cap(side.Key ?? "Elsewhere"), 20, 4, y, 690, 30, TextAnchor.MiddleLeft, Look.Bright); y += 34; float x = 0; int n = 0; foreach (var c in side.OrderByDescending(q => ShipPlan.V(q.at).z)) { n++; string id = c.id, has = Shipyard.GunAt(_look, id); if (x > 560) { x = 0; y += 50; } Btn(l, $"{n}: " + (string.IsNullOrEmpty(has) ? "empty" : ShipGuns.Of(has).name.Split(' ')[0]), Shipyard.GunAt(_was, id) != has ? Look.Hot : Look.Solid, () => { _look.guns[id] = _gun; Re(); }, x, y, 134, 42, 17); x += 140; } y += 56; }
        }
        void Stores(RectTransform l, ref float y, ShipState s)
        {
            var ship = Ship.Of(s.key); int mend = ship != null ? ship.MendPrice : 0; Txt(l, "Damage", 22, 4, y, 690, 34, TextAnchor.MiddleLeft, Look.Bright); y += 38; string how = mend <= 0 ? "Nothing is broken." : $"{s.holes.Count + s.patched.Count} holes, {s.torn.Count} torn sails, {s.fallen.Count} masts down."; Txt(l, how, 21, 4, y, 420, 48); if (mend > 0) Btn(l, "Mend all, " + Food.Money(mend), Look.Hot, () => Ask("mend", new JObject { ["ship"] = s.key }), 440, y, 250, 48, 21); y += 66;
            Txt(l, "Spares to keep aboard", 22, 4, y, 690, 34, TextAnchor.MiddleLeft, Look.Bright); y += 40; foreach (var p in Shipyard.Spares) { string id = p.id; var c = Card(l, 0, y, 696, 56, Look.Row); Txt(c.transform, $"{p.name}, {Food.Money(p.price)}", 22, 18, 0, 300, 56); Txt(c.transform, $"{s.spares.GetValueOrDefault(id)} aboard", 20, 320, 0, 150, 56); Btn(c.transform, "1 more", Look.Tile, () => Ask("spares", new JObject { ["ship"] = s.key, ["what"] = id, ["n"] = 1 }), 476, 7, 100, 42, 19); Btn(c.transform, "5 more", Look.Tile, () => Ask("spares", new JObject { ["ship"] = s.key, ["what"] = id, ["n"] = 5 }), 584, 7, 100, 42, 19); y += 62; }
            if (s.owed > 0) { y += 8; Txt(l, $"Still owed on her: {Food.Money(s.owed)}. A quarter of each sale goes to it.", 20, 4, y, 690, 34, TextAnchor.MiddleLeft, Look.Bright); y += 40; Btn(l, "Pay ¢25", Look.Tile, () => Ask("payoff", new JObject { ["ship"] = s.key, ["n"] = 25 }), 0, y, 180, 46, 20); Btn(l, "Pay it all", Look.Hot, () => Ask("payoff", new JObject { ["ship"] = s.key, ["n"] = s.owed }), 192, y, 180, 46, 20); y += 60; }
        }

        // ------------------------------------------------------------------ own pictures

        void Own(byte[] b, bool flag) { string h = ShipPictures.Keep(b); if (h == null) { Say("That isn't a picture the yard can work with (jpg or png)."); return; } if (flag) { _look.flagPicture = h; _look.flag = "own"; } else { _look.sailPicture = h; _look.pattern = "own"; } Re(); }
        DrawPad _pad;
        void StartDraw(bool flag)
        {
            if (_draw != null) return; var over = Img(panel, "Drawing", Look.Solid, true); Place(over.rectTransform, 200, 60, 1240, 850); _draw = over.gameObject; Txt(over.transform, flag ? "Draw your flag" : "Draw your sail", 34, 36, 18, 600, 50, TextAnchor.MiddleLeft, Look.Bright); float w = flag ? 930 : 780, h = flag ? 620 : 660; var r = Pic(over.transform, null, 270, 80, w, h); r.raycastTarget = true; _pad = r.gameObject.AddComponent<DrawPad>(); _pad.Set(Mathf.RoundToInt(DrawPad.PW * h / w), null);
            Color[] cs = { Hex("1b181c"), Hex("f3efe6"), Hex("9c2f2c"), Hex("d2632f"), Hex("d9a441"), Hex("5d8a4c"), Hex("2a7471"), Hex("7fb0cc"), Hex("24365c"), Hex("693262"), Hex("d98bad"), Hex("7a5230"), Hex("8d8d92"), Hex("e9ddc0") }; var chosen = Img(over.transform, "Chosen", cs[0], true); Place(chosen.rectTransform, 36, 84, 210, 44); _pad.color = cs[0];
            for (int i = 0; i < cs.Length; i++) { var c = cs[i]; var b = Img(over.transform, "Color", c, true); Place(b.rectTransform, 36 + i % 4 * 54, 142 + i / 4 * 54, 48, 48); b.gameObject.AddComponent<Button>().onClick.AddListener(() => { _pad.color = c; chosen.color = c; }); }
            int k = 0; foreach (var (name, size) in new[] { ("Fine", 3f), ("Middle", 7f), ("Broad", 18f) }) { float s = size; Btn(over.transform, name, Look.Tile, () => { _pad.brush = s; _pad.fill = false; }, 36, 372 + k++ * 52, 210, 46, 21); } Btn(over.transform, "Fill", Look.Tile, () => _pad.fill = true, 36, 528, 210, 46, 21); Btn(over.transform, "Undo", Look.Tile, () => _pad.Undo(), 36, 598, 210, 46, 21); Btn(over.transform, "One color all over", Look.Tile, () => _pad.Clear(), 36, 650, 210, 46, 19);
            Btn(over.transform, "Leave it", Look.Tile, EndDraw, 760, 780, 200, 52, 22); Btn(over.transform, flag ? "Sew it" : "Sew it on", Look.Hot, () => { var b = _pad.sheet.EncodeToPNG(); EndDraw(); Own(b, flag); }, 976, 780, 226, 52, 22);
        }
        static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }
        void EndDraw() { if (_draw != null) Destroy(_draw); _draw = null; _pad = null; }
    }
}
