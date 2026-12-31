using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Together.Build
{
    /// <summary>
    /// Build mode, for the host (or anyone playing alone), in the spirit of The Sims: the camera lifts out of your
    /// eyes to look down on the house, one floor at a time with everything above it out of the way; a catalogue runs
    /// along the bottom; pick a thing to carry it on the mouse, turn it, and click to set it down. Click anything
    /// already there to pick it up and move it; Delete removes it; C copies it. Ctrl+Z / Ctrl+Y undo and redo.
    /// Every change is sent to everyone and saved on the host's computer.
    /// </summary>
    public partial class BuildMode : MonoBehaviour
    {
        public static BuildMode Instance { get; private set; }
        public static bool Active => Instance != null && Instance._active;

        bool _active;
        FirstPersonController _me;
        Camera _cam;
        Transform _camParentBefore;
        Vector3 _camLocalPos;
        Quaternion _camLocalRot;

        // camera
        Vector3 _pivot;
        float _yaw = 30f, _pitch = 55f, _dist = 14f;
        int _storey;
        List<(string name, float z, float h)> _storeys;
        readonly List<Renderer> _hiddenRenderers = new List<Renderer>();
        readonly List<Collider> _hiddenColliders = new List<Collider>();

        // what is being carried
        Placed _carrying;              // the thing on the mouse (a new one from the catalogue, or one picked up)
        bool _carryingIsNew;
        HouseLayout.State _before;      // how a picked-up thing was, for cancelling
        string _catalogueId;            // keep placing more of this after setting one down
        float _turn;
        bool _grid = true;
        bool _valid;
        string _blocker;

        static string Nice(Collider c)
        {
            var p = c.GetComponentInParent<Placed>();
            string n = p != null ? p.label : c.name;
            if (n.Contains("_wall_")) return "a wall";
            if (n.EndsWith("_ceiling")) return "the ceiling";
            return n.Replace('_', ' ');
        }
        Placed _hover;
        LineRenderer _box;

        // the panel
        Canvas _canvas;
        RectTransform _tiles;
        Text _info;
        Font _font;
        string _category;
        List<(string id, string cat, string name)> _catalogue;
        readonly HashSet<string> _recolourable = new HashSet<string>();
        RectTransform _swatches;
        static Sprite _dot;

        // decorating: walls, floors and ceilings
        string _mode = "things";               // "things": furniture from the catalogue; "paint": coverings
        string _paintGroup = "Paints";
        Coverings.Covering _cover;
        Coverings.Way _way;
        Coverings.Surface _surface;
        RectTransform _tabs, _modes;

        public static void Ensure()
        {
            if (Instance != null) return;
            Instance = new GameObject("Build mode").AddComponent<BuildMode>();
        }

        void Awake()
        {
            Instance = this;
            _font = Resources.Load<Font>("Fredoka") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            LoadData();
            _box = new GameObject("Build box").AddComponent<LineRenderer>();
            _box.transform.SetParent(transform, false);
            _box.useWorldSpace = true;
            _box.widthMultiplier = 0.025f;
            _box.material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            _box.positionCount = 0;
        }

        void LoadData()
        {
            _storeys = HousePlan.Storeys;
            // the house was rebuilt (or the built one came back): its storeys may have changed, and the view is cut again
            HouseBuilder.Changed += () =>
            {
                if (this == null) return;
                _storeys = HousePlan.Storeys;
                _storey = Mathf.Clamp(_storey, 0, _storeys.Count - 1);
                if (_active) Cutaway();
            };
            _catalogue = new List<(string, string, string)>();
            var cat = Resources.Load<TextAsset>("catalogue");
            if (cat != null)
                foreach (var it in (JArray)JObject.Parse(cat.text)["items"])
                {
                    string cid = (string)it["id"];
                    if ((string)it["cat"] == "landmarks" || cid == "cook_kit" || cid == "food_bits" || cid.StartsWith("trade_") || cid.StartsWith("lift_") || cid.StartsWith("animal_") || cid.StartsWith("pond_lily") || (cid.StartsWith("wild_") && (cid.EndsWith("_mid") || cid.StartsWith("wild_bridge") || cid == "wild_vines"))) continue;      // the shapes cooked food is drawn with, a pile of chopped nothing, the parts lifts are built from, water lilies (a pond puts its own out): not things to place
                    _catalogue.Add(((string)it["id"], (string)it["cat"], (string)it["name"]));
                    ReadMeta(it);
                    if ((bool?)it["recolour"] == true) _recolourable.Add((string)it["id"]);
                }
            _category = _catalogue.Select(c => c.cat).FirstOrDefault();
        }

        // ------------------------------------------------------------------ entering and leaving

        public void Toggle()
        {
            if (_active) { Leave(); return; }
            var net = Net.NetGame.Instance;
            if (net != null && net.InRoom && !net.IsHost && !Together.Ships.ShipRooms.MayHere(FindFirstObjectByType<FirstPersonController>()))
            {
                // a friend the host has given rooms to: build mode in those (the host checks every change)
                if (!Property.Mine) { net.Notice("Only the host can change the house."); return; }
                net.Notice("Your own rooms: move, add and paint what is in them. New things are paid from your bank.");
            }
            Enter();
        }

        void Enter()
        {
            _me = FindFirstObjectByType<FirstPersonController>();
            _cam = _me != null && _me.head != null ? _me.head.GetComponent<Camera>() : Camera.main;
            if (_cam == null) return;
            _active = true;
            if (_me != null) _me.inputCaptured = true;
            _camParentBefore = _cam.transform.parent;
            _camLocalPos = _cam.transform.localPosition;
            _camLocalRot = _cam.transform.localRotation;
            _cam.transform.SetParent(null, true);
            var at = _me != null ? _me.transform.position : Vector3.zero;
            _pivot = at; ArriveElsewhere();
            _yaw = _me != null ? _me.transform.eulerAngles.y : 30f;
            _storey = 0;
            for (int i = 0; i < _storeys.Count; i++) if (at.y >= _storeys[i].z - 0.5f) _storey = i;
            Cutaway();
            BuildPanel();
            if (_mode == "plan") PlanEnter();
            if (_mode == "street") StreetEnter();
            if (_mode == "pools") PoolsEnter();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Debug.Log("[Build] build mode on");
        }

        void Leave()
        {
            CancelCarry();
            PlanLeave();
            StreetLeave();
            if (_mode == "pools") PoolsLeave();
            if (YourHouse.Site != null) { YourHouse.Work(null); _plan = null; _storeys = HousePlan.Storeys; _storey = Mathf.Clamp(_storey, 0, _storeys.Count - 1); }
            _plan = null;
            _active = false; OpenUp(); Together.Ships.ShipRooms.Shut();
            RestoreCutaway();
            if (_canvas != null) Destroy(_canvas.gameObject);
            _box.positionCount = 0;
            if (_cam != null)
            {
                _cam.transform.SetParent(_camParentBefore, false);
                _cam.transform.localPosition = _camLocalPos;
                _cam.transform.localRotation = _camLocalRot;
            }
            if (_me != null) _me.inputCaptured = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            HouseLayout.Save();
            Debug.Log("[Build] build mode off");
        }

        // ------------------------------------------------------------------ one floor at a time

        void Cutaway()
        {
            RestoreCutaway(); if (Elsewhere) return;      // (BuildMode.Open.cs)
            // (a town building's plan is in its own frame, standing where the building stands; its outside is the town's)
            var tb = YourHouse.TownSite ? Together.Town.Opened.SiteBuilding(YourHouse.Site) : null; string shell = tb != null ? "Building " + tb.id : null;
            float cut = (tb != null ? YourHouse.Frame.m13 : 0f) + _storeys[_storey].z + _storeys[_storey].h - 0.05f;
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r is ParticleSystemRenderer || r.GetComponentInParent<Canvas>() != null) continue;
                bool above = r.bounds.min.y > cut;
                bool outside = r.name.StartsWith("Facade") || r.name.StartsWith("Roof") || r.name.StartsWith("Porch") || shell != null && r.name == shell;
                if (!above && !outside) continue;
                r.enabled = false;
                _hiddenRenderers.Add(r);
                foreach (var c in r.GetComponents<Collider>()) if (c.enabled) { c.enabled = false; _hiddenColliders.Add(c); }
            }
            // (what stands upstairs is often solid as a whole, apart from its pictures: unseen, it mustn't catch the pointer either)
            foreach (var p in Placed.All.Values) if (p != null && p.Bounds.min.y > cut) foreach (var c in p.GetComponentsInChildren<Collider>()) if (c.enabled) { c.enabled = false; _hiddenColliders.Add(c); }
        }

        /// <summary>Test: what is above the ground floor hidden, and shown again.</summary>
        public void TestCutaway(bool on) { if (on) { _storey = 0; Cutaway(); } else RestoreCutaway(); }

        void RestoreCutaway()
        {
            foreach (var r in _hiddenRenderers) if (r != null) r.enabled = true;
            foreach (var c in _hiddenColliders) if (c != null) c.enabled = true;
            _hiddenRenderers.Clear();
            _hiddenColliders.Clear();
        }

        // ------------------------------------------------------------------ every frame

        void Update()
        {
            using var tookHere = Hitches.Took("build mode");
            HouseLayout.Tick();
            if (!_active)
            {
                bool menu = UI.MainMenu.Instance != null && UI.MainMenu.Instance.IsOpen;
                if (!menu && Controls.Down("build")) Toggle();
                return;
            }
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) return;
            if (Net.NetGame.ChatHasKeys) return;      // (typing a line to say: the keys and the mouse are the chat box's)
            if (UI.PeopleScreen.IsOpen) { _peopleUp = true; return; }      // (the People screen, opened from a place here, has them)
            if (_peopleUp) { _peopleUp = false; FillTabs(); }
            // typing in the catalogue's search box: the keys are letters (Esc leaves the box, clearing it first)
            if (Typing)
            {
                if (kb.escapeKey.wasPressedThisFrame) { if (_search.text != "") _search.text = ""; else _search.DeactivateInputField(); }
                return;
            }
            if (Controls.DownAlways("build")) { Leave(); return; }
            bool overPanel = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            bool ctrl = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
            if (_mode == "plan" && (_drag != null || _ask != null || !kb.escapeKey.wasPressedThisFrame)) {
                // (timed: a frame of the plan tools that takes a tenth of a second is said in the log, with what was being done)
                var clock = System.Diagnostics.Stopwatch.StartNew(); string tool = _tool, drag = _drag;
                PlanUpdate(kb, mouse, overPanel, ctrl);
                PlanMs = clock.Elapsed.TotalMilliseconds;
                if (PlanMs > 100 && Time.unscaledTime > _slowSaid + 5f) { _slowSaid = Time.unscaledTime; Debug.Log($"[Build] a slow frame in the floor plan tools: {PlanMs:0} ms (tool {tool}, dragging {drag ?? "nothing"}, {(_plan != null ? _plan.storeys.Count : 0)} stories, {Placed.All.Count} things)"); }
                return;
            }
            if (_mode == "street" && (_sDrag != null || _sDraw != null || _ask != null || !kb.escapeKey.wasPressedThisFrame)) { StreetUpdate(kb, mouse, overPanel, ctrl); return; }
            if (_mode == "pools" && (PoolsBusy || !kb.escapeKey.wasPressedThisFrame)) { PoolsUpdate(kb, mouse, overPanel, ctrl); return; }
            if (kb.escapeKey.wasPressedThisFrame) { if (_carrying != null) CancelCarry(); else Leave(); return; }

            MoveCamera(kb, mouse);
            if (_mode == "paint") { PaintUpdate(kb, mouse, overPanel, ctrl); return; }
            if (ctrl && kb.zKey.wasPressedThisFrame && !kb.leftShiftKey.isPressed) { CancelCarry(); Say(HouseLayout.Undo() ? "Undone." : "Nothing to undo."); }
            if (ctrl && (kb.yKey.wasPressedThisFrame || (kb.zKey.wasPressedThisFrame && kb.leftShiftKey.isPressed))) { CancelCarry(); Say(HouseLayout.Redo() ? "Redone." : "Nothing to redo."); }
            if (kb.gKey.wasPressedThisFrame) { _grid = !_grid; Say(_grid ? "Snapping to the grid." : "Free placing."); }
            StoreyKeys(kb);
            float step = kb.leftShiftKey.isPressed ? 15f : 45f;
            if (kb.qKey.wasPressedThisFrame) _turn -= step;
            if (kb.eKey.wasPressedThisFrame) _turn += step;

            var ray = _cam.ScreenPointToRay(mouse.position.ReadValue());
            if (_carrying != null)
            {
                Carry(ray);
                if (!overPanel && mouse.leftButton.wasPressedThisFrame) SetDown();
                if (mouse.rightButton.wasPressedThisFrame) CancelCarry();
            }
            else
            {
                _hover = overPanel ? null : Pick(ray);
                DrawBox(_hover != null ? _hover.Bounds : (Bounds?)null, new Color(1f, 0.75f, 0.95f));
                if (_hover != null && !overPanel)
                {
                    if (mouse.leftButton.wasPressedThisFrame) PickUp(_hover);
                    else if (kb.deleteKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) Remove(_hover);
                    else if (kb.cKey.wasPressedThisFrame) Copy(_hover);
                }
            }
            if (_info != null)
                _info.text = $"{_storeys[_storey].name}   (Page Up / Page Down: other floors)\n" +
                             (_carrying != null
                                 ? $"Carrying {_carrying.label}.  Click to set it down · Q / E turn (Shift: finer) · G grid {(_grid ? "on" : "off")} · right-click or Esc: put it back"
                                 : "Pick something below to place it, or click anything in the house to move it · Delete removes · C copies · Ctrl+Z undo · Ctrl+Y redo") +
                             $"\nRight-drag turns the view · middle-drag or W A S D moves it · wheel zooms · {Controls.Describe(Controls.Get("build")[0])} or Esc leaves build mode" +
                             (Time.unscaledTime < _sayUntil ? "\n" + _said : "");
        }

        // ------------------------------------------------------------------ decorating

        void PaintUpdate(Keyboard kb, Mouse mouse, bool overPanel, bool ctrl)
        {
            if (ctrl && kb.zKey.wasPressedThisFrame && !kb.leftShiftKey.isPressed) Say(Coverings.Undo() ? "Undone." : "Nothing to undo.");
            if (ctrl && (kb.yKey.wasPressedThisFrame || (kb.zKey.wasPressedThisFrame && kb.leftShiftKey.isPressed))) Say(Coverings.Redo() ? "Redone." : "Nothing to redo.");
            StoreyKeys(kb);
            var kind = _paintGroup == "Floors" ? Coverings.Kind.Floor : _paintGroup == "Ceilings" ? Coverings.Kind.Ceiling : Coverings.Kind.Wall;
            _surface = overPanel ? null : PickSurface(_cam.ScreenPointToRay(mouse.position.ReadValue()), kind);
            DrawBox(_surface != null ? _surface.Bounds : (Bounds?)null, new Color(1f, 0.75f, 0.95f));
            bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            if (_surface != null)
            {
                var all = shift ? Coverings.RoomOf(_surface) : new List<Coverings.Surface> { _surface };
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    if (_cover == null) Say("Pick a covering below first.");
                    else if (Coverings.Paint(all, _cover.id + "@" + _way.id)) Say($"{_cover.name}, {_way.name.ToLowerInvariant()}{(all.Count > 1 ? ": the whole room" : "")}. Ctrl+Z undoes it.");
                }
                else if (kb.deleteKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)
                {
                    if (Coverings.Paint(all, "")) Say("Back to how it was built. Ctrl+Z undoes it.");
                }
            }
            string what = kind == Coverings.Kind.Floor ? "a floor" : kind == Coverings.Kind.Ceiling ? "a room (its ceiling is painted)" : "a wall";
            if (_info != null)
                _info.text = $"{_storeys[_storey].name}   (Page Up / Page Down: other floors)\n" +
                             (_cover != null ? $"{_cover.name}, {_way.name.ToLowerInvariant()}.  Click {what} to cover it" + (kind == Coverings.Kind.Wall ? " · Shift+click: every wall of the room" : "") + " · Delete: as it was built"
                                             : "Pick a covering below, then its colors, then click " + what) +
                             " · Ctrl+Z undo · Ctrl+Y redo" +
                             $"\nRight-drag turns the view · middle-drag or W A S D moves it · wheel zooms · {Controls.Describe(Controls.Get("build")[0])} or Esc leaves build mode" +
                             (Time.unscaledTime < _sayUntil ? "\n" + _said : "");
        }

        /// <summary>The wall, floor or ceiling under the pointer. Furniture is looked through, and so is the back of a
        /// wall (you paint the side of a wall that faces into its room, so the near walls don't get in the way of the
        /// room behind them). For ceilings, point at the room: its ceiling is hidden so you can see in.</summary>
        Coverings.Surface PickSurface(Ray ray, Coverings.Kind kind)
        {
            foreach (var h in Along(ray))
            {
                if (h.collider.GetComponentInParent<Placed>() != null || h.collider.GetComponent<CharacterController>() != null || Gone(h)) continue;
                var s = Coverings.SurfaceOf(h.collider);
                if (s == null) continue;
                if (s.kind == Coverings.Kind.Wall)
                {
                    if (h.normal.y > 0.5f) continue;                                   // the top of a wall
                    int at = s.name.IndexOf("_wall_", StringComparison.Ordinal);
                    if (at > 0)
                    {
                        var into = HousePlan.At(h.point + h.normal * 0.3f + Vector3.up * 0.05f);
                        if (into == null || into.id != s.name.Substring(0, at)) continue;      // its back, seen from the next room or outside
                    }
                    if (kind == Coverings.Kind.Wall) return s;
                    continue;
                }
                if (s.kind == Coverings.Kind.Floor)
                {
                    if (kind == Coverings.Kind.Floor) return s;
                    if (kind == Coverings.Kind.Ceiling) return Coverings.CeilingAbove(h.point);
                    return null;      // pointing at the floor: no wall there
                }
            }
            return null;
        }

        void SetMode(string mode)
        {
            if (_mode == mode) return;
            var nm = Net.NetGame.Instance;
            if ((mode == "plan" || mode == "street" || mode == "pools") && nm != null && nm.InRoom && !nm.IsHost) { nm.Notice("Only the host can change the size and shape of the house, the street and the pools."); return; }
            CancelCarry();
            if (_mode == "plan")
            {
                PlanLeave(); _plan = null;
                if (YourHouse.Site != null) { YourHouse.Work(null); _storeys = HousePlan.Storeys; _storey = Mathf.Clamp(_storey, 0, _storeys.Count - 1); Cutaway(); }
            }
            if (_mode == "street") StreetLeave();
            if (_mode == "pools") PoolsLeave();
            _mode = mode;
            if (_mode == "plan") PlanEnter();
            if (_mode == "street") StreetEnter();
            if (_mode == "pools") PoolsEnter();
            _box.positionCount = 0;
            ShowSwatches(null);
            if (_search != null && _search.text != "") _search.text = "";
            if (_preview != null) _preview.gameObject.SetActive(false);
            FillTabs();
            FillTiles();
            ShowDrawer();
        }

        void FillTabs()
        {
            foreach (Transform t in _tabs) Destroy(t.gameObject);
            bool side = _drawerCats != null && _tabs == _drawerCats;
            if (_mode == "plan")
            {
                if (side) SideHeading(YourHouse.Site != null ? "This house" : "The house");
                FillPlanTabs();
            }
            else if (_mode == "street")
            {
                if (side) SideHeading(_street == null ? "The street" : SPlot != null ? SPlot.name : SRoad != null ? "This road" : SProp != null ? "This one" : "The whole street");
                FillStreetTabs();
            }
            else if (_mode == "pools")
            {
                if (side) SideHeading(OPool != null ? "This pool" : _oTool == "draw" ? "The next pool" : "Pools");
                FillPoolTabs();
            }
            else if (_mode == "paint")
                foreach (var g in Coverings.Groups)
                {
                    var group = g;
                    System.Action pick = () => { _paintGroup = group; _cover = null; ShowSwatches(null); if (_search.text != "") _search.text = ""; FillTiles(); _drawerScroll.verticalNormalizedPosition = 1; };
                    if (side) SideButton(g, "Tab_" + g, pick); else Button(_tabs, g, pick).name = "Tab_" + g;
                }
            else
            {
                MergeUserItems();      // things people made in Blender (Items/BuildMode.Items.cs)
                foreach (var c in _catalogue.Select(x => x.cat).Distinct())
                {
                    if (side && c == Together.Items.UserItems.OwnCategory) continue;      // (its button is with the others of your own, below)
                    var cat = c;
                    System.Action pick = () => { _category = cat; if (_search.text != "") _search.text = ""; FillTiles(); _drawerScroll.verticalNormalizedPosition = 1; };
                    if (side) SideButton(CatLabel(c), "Tab_" + c, pick); else Button(_tabs, CatLabel(c), pick).name = "Tab_" + c;
                }
                if (side) UserItemsButton();
            }
            // what plan and street put in the list gets a height there (and its words fit the drawer's width)
            if (side)
                foreach (Transform t in _tabs)
                {
                    if (t.GetComponent<LayoutElement>() != null) continue;
                    var label = t.GetComponentInChildren<Text>();
                    t.gameObject.AddComponent<LayoutElement>().preferredHeight = label != null && label.text.Length > 16 ? 52 : 40;
                    if (label == null) continue;
                    label.resizeTextForBestFit = true; label.resizeTextMinSize = 13; label.resizeTextMaxSize = 20;
                    label.rectTransform.offsetMin = new Vector2(8, 0); label.rectTransform.offsetMax = new Vector2(-8, 0);
                }
            if (side) LightTabs();
            if (_modes != null)
                foreach (Transform t in _modes)
                {
                    var img = t.GetComponent<Image>();
                    if (img != null) img.color = t.name == "Mode_" + _mode ? Hot : Together.UI.Look.Deep;
                }
        }

        /// <summary>The coverings of the chosen group, each shown in the colours last picked for it (or its first).</summary>
        int FillCoverTiles()
        {
            int n = 0;
            foreach (var c in Coverings.All.Where(x => Query == "" ? x.group == _paintGroup : Found(x.name, x.group, x.id.Replace('_', ' '))))
            {
                n++;
                var cover = c;
                var way = _cover == c && _way != null ? _way : c.ways[0];
                var tile = new GameObject(c.id).AddComponent<Image>();
                tile.transform.SetParent(_tiles, false);
                tile.rectTransform.sizeDelta = new Vector2(150, 176);
                var size = tile.gameObject.AddComponent<LayoutElement>();
                size.preferredWidth = 150; size.preferredHeight = 176;
                tile.color = _cover == c ? Together.UI.Look.Hot : Together.UI.Look.Tile;
                var pic = new GameObject("Picture").AddComponent<RawImage>();
                pic.transform.SetParent(tile.transform, false);
                pic.texture = Coverings.Thumb(c, way, 128);
                pic.raycastTarget = false;
                var prt = pic.rectTransform;
                prt.anchorMin = new Vector2(0, 1); prt.anchorMax = new Vector2(1, 1); prt.pivot = new Vector2(0.5f, 1);
                prt.sizeDelta = new Vector2(-8, 130); prt.anchoredPosition = new Vector2(0, -4);
                var label = new GameObject("Name").AddComponent<Text>();
                label.transform.SetParent(tile.transform, false);
                label.font = _font; label.fontSize = 15; label.color = Together.UI.Look.Bright; label.alignment = TextAnchor.MiddleCenter;
                label.text = c.name;
                label.raycastTarget = false;
                var lrt = label.rectTransform;
                lrt.anchorMin = new Vector2(0, 0); lrt.anchorMax = new Vector2(1, 0); lrt.pivot = new Vector2(0.5f, 0);
                lrt.sizeDelta = new Vector2(-6, 38); lrt.anchoredPosition = new Vector2(0, 2);
                var shown = way;
                PreviewOnHover(tile.gameObject, () => ShowPreviewOf(Coverings.Thumb(cover, shown, 256), cover.name,
                    $"{cover.group}  ·  {shown.name}\n{(cover.ways.Count > 1 ? $"{cover.ways.Count} colorways: click it, then choose one" : "One colorway")}\nThen click a {(cover.group == "Floors" ? "floor" : cover.group == "Ceilings" ? "ceiling" : "wall")} to cover it"));
                tile.gameObject.AddComponent<UnityEngine.UI.Button>().onClick.AddListener(() =>
                {
                    if (_cover != cover) { _cover = cover; _way = cover.ways[0]; }
                    float keep = _tiles.anchoredPosition.x;
                    FillTiles();
                    _tiles.anchoredPosition = new Vector2(keep, _tiles.anchoredPosition.y);
                    ShowWays();
                });
            }
            return n;
        }

        /// <summary>The chosen covering's colourways, as a row of little pictures above the list.</summary>
        void ShowWays()
        {
            if (_swatches == null) return;
            foreach (Transform t in _swatches) Destroy(t.gameObject);
            _swatches.gameObject.SetActive(_cover != null);
            if (_cover == null) return;
            foreach (var w in _cover.ways)
            {
                var way = w;
                var ring = new GameObject(w.name).AddComponent<Image>();
                ring.transform.SetParent(_swatches, false);
                ring.color = w == _way ? Color.white : Together.UI.Look.Deep;
                var size = ring.gameObject.AddComponent<LayoutElement>();
                size.preferredWidth = size.preferredHeight = 64;
                var pic = new GameObject("Picture").AddComponent<RawImage>();
                pic.transform.SetParent(ring.transform, false);
                pic.texture = Coverings.Thumb(_cover, w, 64);
                pic.raycastTarget = false;
                var prt = pic.rectTransform;
                prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one;
                prt.offsetMin = Vector2.one * (w == _way ? 5 : 3); prt.offsetMax = -Vector2.one * (w == _way ? 5 : 3);
                ring.gameObject.AddComponent<UnityEngine.UI.Button>().onClick.AddListener(() =>
                {
                    _way = way;
                    float keep = _tiles.anchoredPosition.x;
                    FillTiles();
                    _tiles.anchoredPosition = new Vector2(keep, _tiles.anchoredPosition.y);
                    ShowWays();
                    Say(way.name + ".");
                });
            }
        }

        string _said;
        float _sayUntil;
        void Say(string s) { _said = Together.UI.Units.Text(s); _sayUntil = Time.unscaledTime + 4f; }

        void MoveCamera(Keyboard kb, Mouse mouse)
        {
            var delta = mouse.delta.ReadValue();
            if (mouse.rightButton.isPressed && _carrying == null)
            {
                _yaw += delta.x * 0.25f;
                _pitch = Mathf.Clamp(_pitch - delta.y * 0.25f, 20f, 88f);
            }
            var flatRot = Quaternion.Euler(0, _yaw, 0);
            if (mouse.middleButton.isPressed) _pivot += flatRot * new Vector3(-delta.x, 0, -delta.y) * (0.0018f * _dist);
            float speed = (kb.leftShiftKey.isPressed ? 14f : 7f) * Time.unscaledDeltaTime;
            Vector3 pan = Vector3.zero;
            if (kb.wKey.isPressed) pan += Vector3.forward;
            if (kb.sKey.isPressed) pan += Vector3.back;
            if (kb.aKey.isPressed) pan += Vector3.left;
            if (kb.dKey.isPressed) pan += Vector3.right;
            _pivot += flatRot * pan * speed;
            bool overPanel = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            float wheel = mouse.scroll.ReadValue().y;
            if (!overPanel && Mathf.Abs(wheel) > 0.1f) _dist = Mathf.Clamp(_dist * (wheel > 0 ? 0.88f : 1.13f), 2.5f, 45f);
            Stand();
        }

        // ------------------------------------------------------------------ picking things

        Placed Pick(Ray ray)
        {
            foreach (var h in Along(ray))
            {
                var p = h.collider.GetComponentInParent<Placed>();
                if (p != null && PoolSpec.Is(p.catalogueId)) return null;      // (pools are changed with the Pools tools)
                if (p != null && p != _carrying) return p;
                if (h.collider.GetComponent<CharacterController>() != null || Gone(h)) continue;
                return null;        // a wall or floor is in front
            }
            return null;
        }

        readonly List<Placed> _riders = new List<Placed>();
        readonly List<(Placed p, Transform parent)> _riderParents = new List<(Placed, Transform)>();

        /// <summary>Things resting on top of this one (a radio on the bookcase, a lamp on a table): they go with it.</summary>
        void TakeRiders(Placed p)
        {
            _riders.Clear();
            _riderParents.Clear();
            var b = p.Bounds;
            foreach (var other in Placed.All.Values)
            {
                if (other == p || !other.gameObject.activeInHierarchy) continue;
                var ob = other.Bounds;
                var c = ob.center;
                bool above = ob.min.y >= b.min.y + 0.05f && ob.min.y <= b.max.y + 0.06f;
                bool over = c.x > b.min.x && c.x < b.max.x && c.z > b.min.z && c.z < b.max.z;
                if (!above || !over || ob.size.y > b.size.y * 1.5f) continue;
                _riders.Add(other);
                _riderParents.Add((other, other.transform.parent));
                other.transform.SetParent(p.transform, true);
                SetCollidersOn(other, false);
            }
        }

        /// <summary>Lets riders go where they now are, and records each as moved (so everyone sees it, and undo works).</summary>
        void DropRiders(bool record)
        {
            foreach (var (r, parent) in _riderParents)
            {
                if (r == null) continue;
                r.transform.SetParent(parent, true);
                SetCollidersOn(r, true);
                if (record) HouseLayout.Do(new HouseLayout.State { key = r.key, id = r.catalogueId, present = true, pos = r.transform.position, rot = r.transform.rotation });
            }
            _riders.Clear();
            _riderParents.Clear();
        }

        void PickUp(Placed p)
        {
            TakeRiders(p);
            _carrying = p;
            _carryingIsNew = false;
            _before = HouseLayout.Current(p.key);
            _catalogueId = null;
            ShowSwatches(null);
            _turn = p.transform.eulerAngles.y;
            SetCollidersOn(p, false);
        }

        void StartPlacing(string id)
        {
            CancelCarry();
            var p = HouseLayout.Spawn(id, HouseLayout.NewKey());
            if (p == null) return;
            _carrying = p;
            _carryingIsNew = true;
            _catalogueId = id;
            SetCollidersOn(p, false);
            ShowSwatches(id);
        }

        // ------------------------------------------------------------------ colours for the thing being placed

        /// <summary>A soft-edged round dot, drawn once (the swatches are made of it).</summary>
        static Sprite Dot()
        {
            if (_dot != null) return _dot;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f));
                    px[y * n + x] = new Color(1, 1, 1, Mathf.Clamp01(n / 2f - 0.5f - d));
                }
            tex.SetPixels32(px);
            tex.Apply();
            _dot = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            return _dot;
        }

        /// <summary>The row of colours above the catalogue, for a thing that can be had in other colours.</summary>
        void ShowSwatches(string id)
        {
            if (_swatches == null) return;
            foreach (Transform t in _swatches) Destroy(t.gameObject);
            int at = id == null ? -1 : id.IndexOf('@');
            string model = id == null ? null : at < 0 ? id : id.Substring(0, at);
            string chosen = at < 0 ? "" : id.Substring(at + 1);
            bool show = model != null && _recolourable.Contains(model);
            _swatches.gameObject.SetActive(show);
            if (!show) return;
            Swatch(model, "", "Its own colors", new Color(0.97f, 0.93f, 0.95f), chosen == "", true);
            foreach (var c in Colours.All) Swatch(model, c.id, c.name, c.colour, chosen == c.id, false);
        }

        void Swatch(string model, string colourId, string colourName, Color colour, bool chosen, bool own)
        {
            var ring = new GameObject(colourName).AddComponent<Image>();
            ring.transform.SetParent(_swatches, false);
            ring.sprite = Dot();
            ring.color = chosen ? Color.white : Together.UI.Look.Deep;
            var size = ring.gameObject.AddComponent<LayoutElement>();
            size.preferredWidth = size.preferredHeight = 52;
            var fill = new GameObject("Colour").AddComponent<Image>();
            fill.transform.SetParent(ring.transform, false);
            fill.sprite = Dot();
            fill.color = colour;
            fill.raycastTarget = false;
            var frt = fill.rectTransform;
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
            frt.offsetMin = Vector2.one * (chosen ? 6 : 4); frt.offsetMax = -Vector2.one * (chosen ? 6 : 4);
            if (own)
            {
                // "as it comes": the thing's own little picture inside the dot
                var pic = new GameObject("Picture").AddComponent<RawImage>();
                pic.transform.SetParent(fill.transform, false);
                pic.texture = Thumb(model);
                pic.raycastTarget = false;
                var prt = pic.rectTransform;
                prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one;
                prt.offsetMin = Vector2.one * 5; prt.offsetMax = -Vector2.one * 5;
            }
            string id = colourId == "" ? model : model + "@" + colourId;
            ring.gameObject.AddComponent<UnityEngine.UI.Button>().onClick.AddListener(() =>
            {
                float turn = _turn;
                StartPlacing(id);
                _turn = turn;
                Say(colourId == "" ? "In its own colors." : colourName + ".");
            });
        }

        void Copy(Placed p)
        {
            string id = p.IsHouseFurniture ? "clone:" + p.key : p.catalogueId;
            if (string.IsNullOrEmpty(id)) return;
            float turn = p.transform.eulerAngles.y;
            StartPlacing(id);
            _turn = turn;
        }

        void Remove(Placed p)
        {
            var s = HouseLayout.Current(p.key);
            s.present = false;
            HouseLayout.Do(s);
            Say($"Removed {p.label}. Ctrl+Z brings it back.");
            _hover = null;
        }

        static void SetCollidersOn(Placed p, bool on)
        {
            foreach (var c in p.GetComponentsInChildren<Collider>(true)) c.enabled = on;
        }

        void CancelCarry()
        {
            if (_carrying == null) return;
            if (_carryingIsNew) Destroy(_carrying.gameObject);
            else
            {
                _carrying.transform.SetPositionAndRotation(_before.pos, _before.rot);
                SetCollidersOn(_carrying, true);
                DropRiders(false);
            }
            _carrying = null;
            _catalogueId = null;
            _box.positionCount = 0;
            ShowSwatches(null);
        }

        static readonly string[] WallThings = { "barber_pole", "frame_wall", "clock_wall", "mirror_sunburst", "wall_tapestry", "dreamcatcher", "corkboard", "wall_shelf", "lamp_neon", "frame_polaroid",
            "hanging_picture_frame", "fancy_picture_frame", "ornate_mirror", "dartboard", "wall_clock", "vintage_telephone_wall_clock", "lifebuoy", "garden_hose_wall", "industrial_wall",
            "curtains", "monitor_ultrawide_wall", "monitor_wall_arm", "cinema_screen", "tv_wall", "wall_light", "phone_wall", "phone_corded",
            // the China, Brazil and Russia collections' things that hang on a wall
            "kovyor", "scroll_landscape", "spring_couplets", "azulejo_panel", "rushnyk", "khodiki_clock", "nalichnik", "krasny_ugol", "fitas_bonfim" };

        readonly Dictionary<string, Vector3> _fronts = new Dictionary<string, Vector3>();

        /// <summary>Which way a thing's front faces, in its own space. Catalogue things are all made facing the same way (+z);
        /// the house's own frames and mirrors face whichever way they were built, so that is worked out from the piece:
        /// across its thin side, on the side its picture (or glass) is on, or away from the wall it hangs on now.</summary>
        Vector3 FrontOf(Placed p)
        {
            string id = p.catalogueId ?? "";
            if (id != "" && !id.StartsWith("clone:")) return Vector3.forward;      // measured: catalogue models come into the game with their front on +z
            if (_fronts.TryGetValue(p.key, out var known)) return known;
            var t = p.transform;
            var rs = p.GetComponentsInChildren<Renderer>();
            Vector3 lo = Vector3.one * float.MaxValue, hi = Vector3.one * float.MinValue;
            Vector3 Centre(Renderer r) => t.InverseTransformPoint(r.bounds.center);
            foreach (var r in rs)
            {
                var b = r.localBounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var q = t.InverseTransformPoint(r.transform.TransformPoint(corner));
                    lo = Vector3.Min(lo, q); hi = Vector3.Max(hi, q);
                }
            }
            var mid = (lo + hi) / 2;
            var axis = (hi.x - lo.x) < (hi.z - lo.z) ? Vector3.right : Vector3.forward;
            float sign = 0;
            foreach (var r in rs)
            {
                string n = r.name;
                if (!(n.StartsWith("Art") || n.Contains("Glass") || n.Contains("Photo") || n.Contains("Picture") || n.Contains("Screen"))) continue;
                float d = Vector3.Dot(Centre(r) - mid, axis);
                if (Mathf.Abs(d) > 0.0005f) { sign = Mathf.Sign(d); break; }
            }
            if (sign == 0)
            {
                // no picture to go by: the wall it hangs on now is behind it
                var world = t.TransformDirection(axis);
                var from = t.TransformPoint(mid);
                bool wallAhead = Physics.Raycast(from, world, 0.4f, ~0, QueryTriggerInteraction.Ignore);
                bool wallBehind = Physics.Raycast(from, -world, 0.4f, ~0, QueryTriggerInteraction.Ignore);
                sign = wallAhead && !wallBehind ? -1 : 1;
            }
            var front = axis * sign;
            _fronts[p.key] = front;
            Debug.Log($"[Build] {p.label}: its front faces {front} in its own space");
            return front;
        }

        static readonly string[] CeilingThings = { "disco_ball", "lantern_red_silk", "lantern_palace", "samambaia", "zybka", "bandeirinhas" };

        bool HangsFromCeiling(Placed p) => HangsFromCeilingId(p.catalogueId);

        public static bool HangsOnWallId(string id) => WallThings.Any((id ?? "").StartsWith) || (Together.Items.UserItems.Is(id) && Together.Items.UserItems.Placement(id) == "wall");
        public static bool HangsFromCeilingId(string id) => CeilingThings.Any((id ?? "").StartsWith) || (Together.Items.UserItems.Is(id) && Together.Items.UserItems.Placement(id) == "ceiling");

        bool HangsOnWalls(Placed p)
        {
            string id = p.catalogueId ?? "";
            if (Together.Items.UserItems.Is(id)) return HangsOnWallId(id);
            return WallThings.Any(id.StartsWith) || (p.label ?? "").StartsWith("Frame") || (p.label ?? "").StartsWith("Art");
        }

        void Carry(Ray ray)
        {
            RaycastHit hit = default;
            bool got = false;
            foreach (var h in Along(ray))
            {
                if (h.collider.transform.IsChildOf(_carrying.transform) || h.collider.GetComponent<CharacterController>() != null || Gone(h)) continue;
                hit = h;
                got = true;
                break;
            }
            if (!got) { _valid = false; return; }
            var t = _carrying.transform;
            bool onWall = HangsOnWalls(_carrying) && Mathf.Abs(hit.normal.y) < 0.3f;
            bool onCeiling = false;
            if (onWall)
            {
                // flat against the wall, facing out of it, centred on the pointer
                var n = new Vector3(hit.normal.x, 0, hit.normal.z).normalized;
                t.rotation = Quaternion.LookRotation(n, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(FrontOf(_carrying), Vector3.up));
                var b = _carrying.Bounds;
                var offset = b.center - t.position;      // where its middle is, from its origin
                float depth = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(n.x), 0, Mathf.Abs(n.z))));
                // Pointing into a window (or any recess) must not hang it inside the recess: feel for the wall all
                // round where the thing will be, and rest it on whatever part of the wall stands furthest into the room.
                var side = Vector3.Cross(Vector3.up, n);
                float halfW = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(side.x), 0, Mathf.Abs(side.z)))), halfH = b.extents.y;
                float proud = 0;
                for (int ix = -1; ix <= 1; ix++)
                    for (int iy = -1; iy <= 1; iy++)
                    {
                        var from = hit.point + side * (ix * halfW) + Vector3.up * (iy * halfH) + n * 1f;
                        foreach (var h in Physics.RaycastAll(from, -n, 1.6f, ~0, QueryTriggerInteraction.Ignore))
                        {
                            if (h.collider.transform.IsChildOf(t) || h.collider.GetComponentInParent<Placed>() != null || h.collider.GetComponent<CharacterController>() != null) continue;
                            if (Vector3.Dot(h.normal, n) < 0.7f) continue;      // only faces of the wall itself
                            proud = Mathf.Max(proud, 1f - h.distance);
                        }
                    }
                proud = Mathf.Clamp(proud, 0f, 0.6f);
                t.position = hit.point + n * (proud + depth + 0.005f) - offset;      // its middle at the pointer, its back on the wall
            }
            else if (HangsFromCeiling(_carrying))
            {
                // hung from the ceiling above wherever the pointer is (a mirror ball): its top against the ceiling
                var p = hit.point;
                if (hit.normal.y < -0.5f) p -= Vector3.up * 0.3f;      // pointing at the ceiling itself: this room's, not the one above
                if (_grid) { p.x = Mathf.Round(p.x * 4f) / 4f; p.z = Mathf.Round(p.z * 4f) / 4f; }
                t.SetPositionAndRotation(p, Quaternion.Euler(0, _turn, 0));
                float tall = _carrying.Bounds.size.y;
                onCeiling = true;
                // (the house's own ceiling, seen from below, or the plan's if the ray finds nothing: never left where the pointer is)
                t.position = new Vector3(p.x, Together.Games.DiscoBall.CeilingAbove(p, t) - tall, p.z);
            }
            else
            {
                var p = hit.point;
                if (_grid) { p.x = Mathf.Round(p.x * 4f) / 4f; p.z = Mathf.Round(p.z * 4f) / 4f; }
                if (_grid && IsPark(_carrying)) p = ParkSnap(p, _turn, _carrying);      // (a ramp closes up to the ramp beside it: BuildMode.Park.cs)
                t.SetPositionAndRotation(p, Quaternion.Euler(0, _turn, 0));
                // stand on whatever is under it at the snapped spot
                if (Physics.Raycast(new Vector3(p.x, hit.point.y + 0.6f, p.z), Vector3.down, out var under, 2f, ~0, QueryTriggerInteraction.Ignore)
                    && !under.collider.transform.IsChildOf(t))
                    t.position = new Vector3(p.x, under.point.y, p.z);
            }
            // does it fit? (nothing else inside it, apart from what it stands on or hangs from)
            var bounds = _carrying.Bounds;
            bool park = IsPark(_carrying);
            var inner = bounds.extents * 0.9f;
            var centre = bounds.center + Vector3.up * 0.02f;
            var inTheWay = Physics.OverlapBox(centre, inner, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                .Where(c => !c.transform.IsChildOf(t) && c.GetComponent<CharacterController>() == null)
                .Where(c => c.bounds.max.y > bounds.min.y + 0.06f)                         // what it stands on (floor, rug, table top) is support
                .Where(c => !(onWall && (c == hit.collider || c.GetComponentInParent<Placed>() == null)))   // and the wall it hangs on (with its window, sill and trim)
                .Where(c => !(onCeiling && c.GetComponentInParent<Placed>() == null))                       // and the ceiling it hangs from
                .Where(c => !(park && Together.Park.ParkPiece.Of(c) != null))                               // and a ramp may run into a ramp (a rail on a box, two banks sharing a corner)
                .Where(c => !OnlyFeet(c, bounds))                                          // and a shell's floor is a bowl
                .FirstOrDefault();
            _valid = inTheWay == null;
            _blocker = inTheWay != null ? Nice(inTheWay) : null;
            DrawBox(bounds, _valid ? new Color(0.5f, 1f, 0.6f) : new Color(1f, 0.35f, 0.4f));
        }

        void SetDown()
        {
            if (!_valid) { Say($"It doesn't fit there: it would go into {_blocker}."); return; }
            var t = _carrying.transform;
            var s = new HouseLayout.State { key = _carrying.key, id = _carrying.catalogueId, present = true, pos = t.position, rot = t.rotation };
            if (_carryingIsNew)
            {
                // the thing on the mouse becomes the real one where it is set down (and everyone is told)
                var id = _catalogueId;
                SetCollidersOn(_carrying, true);
                _carrying = null;
                HouseLayout.Do(s);
                if (id != null) { var turn = _turn; StartPlacing(id); _turn = turn; }      // keep placing more, like The Sims
            }
            else
            {
                SetCollidersOn(_carrying, true);
                _carrying = null;
                HouseLayout.Do(s);
                DropRiders(true);
            }
        }

        void DrawBox(Bounds? b, Color c)
        {
            if (b == null) { _box.positionCount = 0; return; }
            var lo = b.Value.min;
            var hi = b.Value.max;
            Vector3 P(int x, int y, int z) => new Vector3(x == 0 ? lo.x : hi.x, y == 0 ? lo.y : hi.y, z == 0 ? lo.z : hi.z);
            var pts = new[] { P(0,0,0), P(1,0,0), P(1,0,1), P(0,0,1), P(0,0,0), P(0,1,0), P(1,1,0), P(1,0,0), P(1,1,0), P(1,1,1), P(1,0,1), P(1,1,1), P(0,1,1), P(0,0,1), P(0,1,1), P(0,1,0) };
            _box.positionCount = pts.Length;
            _box.SetPositions(pts);
            _box.startColor = _box.endColor = c;
            _box.material.color = c;
        }

        // ------------------------------------------------------------------ the catalogue panel

        static readonly Color Plate = Together.UI.Look.Plate;
        static readonly Color Hot = Together.UI.Look.Hot;
        static readonly Color Ink = Together.UI.Look.Ink;

        void BuildPanel()
        {
            _canvas = new GameObject("Build panel").AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 90;
            var scaler = _canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.6f;
            _canvas.gameObject.AddComponent<GraphicRaycaster>();
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            }

            var panel = Box(_canvas.transform, "Panel", new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 262), Plate);
            // the categories
            var tabs = new GameObject("Tabs").AddComponent<RectTransform>();
            tabs.SetParent(panel, false);
            tabs.anchorMin = new Vector2(0, 1); tabs.anchorMax = new Vector2(1, 1);
            tabs.pivot = new Vector2(0, 1);
            tabs.offsetMin = new Vector2(16, -52); tabs.offsetMax = new Vector2(-16, -8);
            var hl = tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 6; hl.childControlWidth = true; hl.childForceExpandWidth = true; hl.childControlHeight = true;
            _tabs = tabs;
            // what build mode is doing: furnishing, or decorating the walls, floors and ceilings
            var modes = new GameObject("Modes").AddComponent<Image>();
            modes.transform.SetParent(_canvas.transform, false);
            modes.color = Plate;
            _modes = modes.rectTransform;
            _modes.anchorMin = _modes.anchorMax = new Vector2(0, 0); _modes.pivot = new Vector2(0, 0);
            _modes.anchoredPosition = new Vector2(0, 262);
            var mrow = modes.gameObject.AddComponent<HorizontalLayoutGroup>();
            mrow.spacing = 6; mrow.padding = new RectOffset(16, 16, 8, 6);
            mrow.childControlWidth = true; mrow.childControlHeight = true; mrow.childForceExpandWidth = false; mrow.childForceExpandHeight = false;
            var mfit = modes.gameObject.AddComponent<ContentSizeFitter>();
            mfit.horizontalFit = mfit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            foreach (var (id, label) in new[] { ("things", "Furnish"), ("paint", "Decorate"), ("plan", "Floor plan"), ("street", "Street"), ("pools", "Pools") })
            {
                var mode = id;
                var b = Button(_modes, label, () => SetMode(mode));
                b.name = "Mode_" + id;
                var le = b.AddComponent<LayoutElement>();
                le.preferredWidth = 170; le.preferredHeight = 44;
            }
            FillTabs();
            // the things in the chosen category
            var scrollGo = new GameObject("Tiles");
            var srt = scrollGo.AddComponent<RectTransform>();
            srt.SetParent(panel, false);
            srt.anchorMin = new Vector2(0, 0); srt.anchorMax = new Vector2(1, 1);
            srt.offsetMin = new Vector2(16, 10); srt.offsetMax = new Vector2(-16, -60);
            scrollGo.AddComponent<RectMask2D>();
            var scroll = scrollGo.AddComponent<ScrollRect>();
            scroll.vertical = false;
            scroll.scrollSensitivity = 40;
            _tiles = new GameObject("Content").AddComponent<RectTransform>();
            _tiles.SetParent(srt, false);
            _tiles.anchorMin = new Vector2(0, 0); _tiles.anchorMax = new Vector2(0, 1);
            _tiles.pivot = new Vector2(0, 0.5f);
            var row = _tiles.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 10; row.childControlWidth = false; row.childControlHeight = false; row.childAlignment = TextAnchor.MiddleLeft;
            _tiles.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = _tiles;
            // colours for the thing being placed: a row of round swatches sitting just above the catalogue
            var sw = new GameObject("Swatches").AddComponent<Image>();
            sw.transform.SetParent(_canvas.transform, false);
            sw.color = Plate;
            _swatches = sw.rectTransform;
            _swatches.anchorMin = _swatches.anchorMax = new Vector2(0.5f, 0); _swatches.pivot = new Vector2(0.5f, 0);
            _swatches.anchoredPosition = new Vector2(0, 272);
            var swRow = sw.gameObject.AddComponent<HorizontalLayoutGroup>();
            swRow.spacing = 8; swRow.padding = new RectOffset(14, 14, 8, 8);
            swRow.childControlWidth = true; swRow.childControlHeight = true; swRow.childForceExpandWidth = false; swRow.childForceExpandHeight = false;
            var swFit = sw.gameObject.AddComponent<ContentSizeFitter>();
            swFit.horizontalFit = swFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sw.gameObject.SetActive(false);
            // what to do, top left
            _info = new GameObject("Info").AddComponent<Text>(); _info.gameObject.AddComponent<Together.UI.UnitsFollow>();
            _info.transform.SetParent(_canvas.transform, false);
            _info.font = _font; _info.fontSize = 24; _info.color = Ink; _info.raycastTarget = false;
            var irt = _info.rectTransform;
            irt.anchorMin = irt.anchorMax = new Vector2(0, 1); irt.pivot = new Vector2(0, 1);
            irt.anchoredPosition = new Vector2(30, -24); irt.sizeDelta = new Vector2(1500, 160);
            _info.gameObject.AddComponent<Shadow>().effectColor = Together.UI.Look.Shade;
            Together.UI.Look.Back(_info);      // (never bare writing over the world)
            BuildDrawer();
            // every mode works in the drawer now: its list and grid take the place of the strip along the bottom
            panel.gameObject.SetActive(false);
            _tabs = _drawerCats;
            _tiles = _drawerGrid;
            FillTabs();
            FillTiles();
            ShowDrawer();
        }

        void FillTiles()
        {
            foreach (Transform t in _tiles) Destroy(t.gameObject);
            _tiles.anchoredPosition = new Vector2(0, _tiles.anchoredPosition.y);
            if (_drawer != null)
            {
                SetGrid();
                int n; string what;
                if (_mode == "plan") { n = FillPlanTiles(); what = n == 1 ? "tool for the floor plan" : "tools for the floor plan"; }
                else if (_mode == "street") { n = FillStreetTiles(); what = n == 1 ? "tool for the street" : "tools for the street"; }
                else if (_mode == "pools") { n = FillPoolTiles(); what = _oShow == "tiles" ? "tiles to choose from" : "ways to make a pool"; }
                else if (_mode == "paint") { n = FillCoverTiles(); what = Query != "" ? "found" : "in " + _paintGroup; }
                else { FillDrawer(); LightTabs(); return; }
                if (Query != "" && what != "found") what += " found";
                _drawerCount.text = n == 0 ? (Query != "" ? $"Nothing called \"{Query}\"" : "Nothing here yet") : $"{n} {what}";
                LightTabs();
                return;
            }
            if (_mode == "plan") FillPlanTiles();
            else if (_mode == "street") FillStreetTiles();
            else if (_mode == "pools") FillPoolTiles();
            else if (_mode == "paint") FillCoverTiles();
            else foreach (var it in _catalogue.Where(c => c.cat == _category))
            {
                var id = it.id;
                var tile = new GameObject(id).AddComponent<Image>();
                tile.transform.SetParent(_tiles, false);
                tile.rectTransform.sizeDelta = new Vector2(150, 176);
                // the row's width is worked out from these; without them the row measured almost nothing wide, so the
                // list thought it had nowhere to scroll and sprang back to the start
                var size = tile.gameObject.AddComponent<LayoutElement>();
                size.preferredWidth = 150; size.preferredHeight = 176;
                tile.color = Together.UI.Look.Tile;
                var pic = new GameObject("Picture").AddComponent<RawImage>();
                pic.transform.SetParent(tile.transform, false);
                pic.texture = Thumb(id);
                pic.raycastTarget = false;
                var prt = pic.rectTransform;
                prt.anchorMin = new Vector2(0, 1); prt.anchorMax = new Vector2(1, 1); prt.pivot = new Vector2(0.5f, 1);
                prt.sizeDelta = new Vector2(-8, 142); prt.anchoredPosition = new Vector2(0, -4);
                var label = new GameObject("Name").AddComponent<Text>();
                label.transform.SetParent(tile.transform, false);
                label.font = _font; label.fontSize = 15; label.color = Together.UI.Look.Bright; label.alignment = TextAnchor.MiddleCenter;
                label.text = it.name.Length > 30 ? it.name.Substring(0, 29) + "…" : it.name;
                if (Net.NetGame.Instance != null && Net.NetGame.Instance.InRoom && !Net.NetGame.Instance.IsHost) label.text += "\n" + Cooking.Food.Money(Cooking.Wares.PriceOf(id));      // owners pay; the host builds free
                label.raycastTarget = false;
                var lrt = label.rectTransform;
                lrt.anchorMin = new Vector2(0, 0); lrt.anchorMax = new Vector2(1, 0); lrt.pivot = new Vector2(0.5f, 0);
                lrt.sizeDelta = new Vector2(-6, 30); lrt.anchoredPosition = new Vector2(0, 2);
                var btn = tile.gameObject.AddComponent<UnityEngine.UI.Button>();
                btn.onClick.AddListener(() => StartPlacing(id));
            }
            foreach (Transform t in _tabs)
            {
                var img = t.GetComponent<Image>();
                if (img != null) img.color = t.name == "Tab_" + (_mode == "paint" ? _paintGroup : _category) ? Hot : Together.UI.Look.Deep;
            }
        }

        RectTransform Box(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color c)
        {
            var img = new GameObject(name).AddComponent<Image>();
            img.transform.SetParent(parent, false);
            img.color = c;
            var rt = img.rectTransform;
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = new Vector2(0.5f, 0);
            rt.offsetMin = oMin; rt.offsetMax = oMax;
            return rt;
        }

        GameObject Button(Transform parent, string text, Action click)
        {
            text = Together.UI.Units.Text(text);
            var img = new GameObject(text).AddComponent<Image>();
            img.transform.SetParent(parent, false);
            img.color = Together.UI.Look.Deep;
            var t = new GameObject("Text").AddComponent<Text>();
            t.transform.SetParent(img.transform, false);
            t.font = _font; t.fontSize = 22; t.color = Ink; t.alignment = TextAnchor.MiddleCenter; t.text = text; t.raycastTarget = false;
            var rt = t.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            img.gameObject.AddComponent<UnityEngine.UI.Button>().onClick.AddListener(() => click());
            return img.gameObject;
        }
    }
}
