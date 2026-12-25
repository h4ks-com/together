using System;
using System.Collections.Generic;
using System.Linq;
using Together.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Together.Build
{
    /// <summary>
    /// Build mode's pools, seen from straight above one floor at a time: put down a ready-made one, or click round any
    /// outline you like, in the garden or a room with ground under it. A chosen pool can be moved, turned, its corners
    /// dragged, and its depths, tiles, edging, steps, lights and water level changed. Every change can be undone.
    /// </summary>
    public partial class BuildMode
    {
        string _oTool = "choose", _oSel, _oDrag, _oShow = "tools", _oProblem; int _oPt = -1;
        float _oOrtho = 14f, _oYaw, _oCheckAt, _oRim;
        List<Vector2> _oDraw;                  // (in the world's x and z)
        PoolSpec _oSpec; Vector3 _oAt, _oFrom; Vector3 _oBase; List<Vector2> _oPts0;
        PoolSpec _oNext = new PoolSpec();      // how the next drawn one will be

        static readonly (string id, string name, string about)[] PoolTools =
        {
            ("choose", "Choose and change", "Click a pool to choose it. Drag it to move it, drag a corner to reshape it, R turns it, Delete fills it in."),
            ("draw", "Draw your own", "Click around the edge, corner by corner; press Enter or click the first corner to finish. Backspace takes the last corner back."),
        };

        Placed OSel => _oSel != null && Placed.All.TryGetValue(_oSel, out var p) && p != null && p.gameObject.activeInHierarchy ? p : null;
        Pool OPool => OSel != null ? OSel.GetComponent<Pool>() : null;

        void PoolsEnter()
        {
            _oDrag = null; _oDraw = null; _oSel = null; _oShow = "tools"; _oTool = "choose";
            if (_cam != null) _wasOrtho = _cam.orthographic;
            EnsureOverlay();
            _planCanvas.gameObject.SetActive(true);
            Cutaway();
        }

        void PoolsLeave()
        {
            _oDrag = null; _oDraw = null;
            if (_planCanvas != null) _planCanvas.gameObject.SetActive(false);
            if (_cam != null) _cam.orthographic = _wasOrtho;
        }

        bool PoolsBusy => _oDrag != null || _oDraw != null || _oTool != "choose";

        Vector2 OMap(Vector2 xz) => PlanDoc.Plan(new Vector3(xz.x, 0, xz.y));
        static Vector2 XZ(Vector3 w) => new Vector2(w.x, w.z);
        Vector2 OWorld(PoolSpec s, Vector3 at, float yaw, Vector2 p) => XZ(at + Quaternion.Euler(0, yaw, 0) * new Vector3(p.x, 0, p.y));

        void PoolsUpdate(Keyboard kb, Mouse mouse, bool overPanel, bool ctrl)
        {
            var delta = mouse.delta.ReadValue();
            _cam.orthographic = true;
            _cam.orthographicSize = _oOrtho;
            if (mouse.middleButton.isPressed || mouse.rightButton.isPressed) _pivot += new Vector3(delta.x, 0, delta.y) * MetresPerPixel;
            float speed = (kb.leftShiftKey.isPressed ? 60f : 28f) * (_oOrtho / 38f) * Time.unscaledDeltaTime;
            if (!ctrl)
            {
                if (kb.wKey.isPressed) _pivot.z -= speed;
                if (kb.sKey.isPressed) _pivot.z += speed;
                if (kb.aKey.isPressed) _pivot.x += speed;
                if (kb.dKey.isPressed) _pivot.x -= speed;
            }
            float wheel = mouse.scroll.ReadValue().y;
            if (!overPanel && Mathf.Abs(wheel) > 0.1f) _oOrtho = Mathf.Clamp(_oOrtho * (wheel > 0 ? 0.88f : 1.13f), 4f, 80f);
            _cam.transform.SetPositionAndRotation(new Vector3(_pivot.x, 160f, _pivot.z), Quaternion.LookRotation(Vector3.down, Vector3.back));
            if (kb.gKey.wasPressedThisFrame) { _grid = !_grid; Say(_grid ? "Snapping to the grid." : "Free placing."); }
            if (kb.pageUpKey.wasPressedThisFrame && _storey < _storeys.Count - 1) { _storey++; Cutaway(); Say(_storeys[_storey].name); }
            if (kb.pageDownKey.wasPressedThisFrame && _storey > 0) { _storey--; Cutaway(); Say(_storeys[_storey].name); }
            if (ctrl && _oDrag == null && _oDraw == null)
            {
                if (kb.zKey.wasPressedThisFrame && !kb.leftShiftKey.isPressed) { Say(HouseLayout.Undo() ? "Undone." : "Nothing to undo."); FillTabs(); }
                else if (kb.yKey.wasPressedThisFrame || (kb.zKey.wasPressedThisFrame && kb.leftShiftKey.isPressed)) { Say(HouseLayout.Redo() ? "Redone." : "Nothing to redo."); FillTabs(); }
            }
            if (_oSel != null && OSel == null) { _oSel = null; FillTabs(); }

            var plan = PMouse(mouse);
            var m = XZ(PlanDoc.World(plan.x, plan.y, 0));
            float z = _storeys[_storey].z;
            bool press = mouse.leftButton.wasPressedThisFrame && !overPanel;
            float grab = Mathf.Max(0.16f, 9 * MetresPerPixel);
            _pUsed = 0; _tUsed = 0;

            // every pool there is
            Pool hover = null;
            foreach (var pool in Pool.All)
            {
                var placed = pool.GetComponent<Placed>(); if (placed == null) continue;
                bool sel = placed.key == _oSel;
                if (_oTool == "choose" && pool.spec.Inside(pool.Local(new Vector3(m.x, pool.transform.position.y, m.y)))) hover = pool;
                if (sel && _oDrag != null) continue;
                ODraw(pool.spec, pool.transform.position, pool.transform.eulerAngles.y, sel ? PHot : hover == pool ? new Color(1f, 0.6f, 0.85f) : PInk, sel);
            }

            string tip = "";
            if (_oTool == "choose") tip = PoolsChoose(kb, mouse, m, press, grab, hover);
            else if (_oTool == "draw") tip = PoolsDraw(kb, mouse, m, press, grab, z);
            else
            {
                // a ready-made one, under the mouse
                if (kb.escapeKey.wasPressedThisFrame || _oSpec == null) { PoolTool("choose"); return; }
                if (kb.rKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame) _oYaw += kb.leftShiftKey.isPressed ? 15 : 45;
                if (kb.qKey.wasPressedThisFrame) _oYaw -= kb.leftShiftKey.isPressed ? 15 : 45;
                _oAt = new Vector3(OSnap(m.x), z, OSnap(m.y));
                OCheck(null);
                ODraw(_oSpec, _oAt, _oYaw, _oProblem == null ? PGood : PBad, false);
                tip = _oProblem ?? "Click to dig it here. R turns it. Esc: back.";
                if (press) OPut(NewKeyFor(), "The pool is in. Change its depth, tiles and edging on the left.");
            }
            if (tip != "") PLabel(OMap(m).x, OMap(m).y + 34 * MetresPerPixel, tip, 16, _oProblem != null && (_oDrag != null || _oTool.StartsWith("ready")) ? PBad : PInk);
            if (_info != null) _info.text = $"{_storeys[_storey].name}   (Page Up / Page Down: other floors)   ·   {Pool.All.Count} pool{(Pool.All.Count == 1 ? "" : "s")}\n" + (_oTool.StartsWith("ready") ? "Click where it should go. R turns it, G snaps or not, Esc: back." : PoolTools.First(x => x.id == _oTool).about) + (Time.unscaledTime < _sayUntil ? "\n" + _said : "");
            PEnd();
        }

        float OSnap(float v) => _grid ? Mathf.Round(v * 4f) / 4f : v;
        static string NewKeyFor() => HouseLayout.NewKey();

        /// <summary>For tests: opens the page, fills its cards, chooses the pool there is, and changes it with the buttons.</summary>
        public bool TestPools(out string told)
        {
            told = "couldn't open build mode";
            if (!_active) Toggle();
            if (!_active) return false;
            SetMode("pools");
            int cards = FillPoolTiles();
            int had = Pool.All.Count; _oSel = had > 0 ? Pool.All[had - 1].GetComponent<Placed>()?.key : null;      // (the one dug last)
            FillTabs();
            float before = OPool != null ? OPool.spec.deep : 0;
            OChange("", s => s.deep += 0.2f);
            float after = OPool != null ? OPool.spec.deep : 0;
            _oShow = "tiles"; int tiles = FillPoolTiles(); _oShow = "tools";
            OTurn();
            string saidTurning = _said;
            bool turned = OPool != null && Mathf.Abs(Mathf.DeltaAngle(OPool.transform.eulerAngles.y, 15)) < 0.1f;
            OFillIn();
            told = $"{cards} cards, {tiles} tiles, deep end {before:0.0} then {after:0.0} m, {(turned ? "turned" : "not turned: " + saidTurning)}, {Pool.All.Count} left after filling in";
            bool ok = cards == 10 && tiles == PoolSpec.Tiles.Length && after > before && turned && Pool.All.Count == had - 1;
            Toggle();
            return ok;
        }

        void ODraw(PoolSpec s, Vector3 at, float yaw, Color c, bool corners)
        {
            var o = s.Outline;
            for (int i = 0; i < o.Count; i++) PSeg(OMap(OWorld(s, at, yaw, o[i])), OMap(OWorld(s, at, yaw, o[(i + 1) % o.Count])), corners ? 4 : 3, c);
            if (corners) foreach (var p in s.points) PDot(OMap(OWorld(s, at, yaw, p)), 11, c);
            if (s.pond)
            {
                var mid = (o.Aggregate(Vector2.zero, (a, b) => a + b)) / o.Count;
                var q = OMap(OWorld(s, at, yaw, mid));
                PLabel(q.x, q.y, $"pond, {s.deep:0.0#} m", 14, c);
            }
            else if (Mathf.Abs(s.shallow - s.deep) > 0.05f)
            {
                var mid = (o.Aggregate(Vector2.zero, (a, b) => a + b)) / o.Count; float half = Vector2.Dot(mid, s.Along);
                foreach (var (t, d) in new[] { (0.12f, s.shallow), (0.88f, s.deep) })
                {
                    var q = OMap(OWorld(s, at, yaw, mid + s.Along * (s.Reach(t) - half)));
                    PLabel(q.x, q.y, $"{d:0.0#} m", 14, c);
                }
            }
        }

        void OCheck(string key)
        {
            if (Time.unscaledTime < _oCheckAt) return;
            _oCheckAt = Time.unscaledTime + 0.08f;
            _oProblem = PoolDigger.Problem(_oSpec, _oAt, _oYaw, key, out _oRim);
            if (_oProblem != null) return;
            var there = PoolDigger.InTheWay(_oSpec, _oAt, _oYaw, _oRim);
            if (there.Count > 0) _oProblem = $"The {there[0].label} is in the way{(there.Count > 1 ? $" (and {there.Count - 1} more)" : "")}: move it first.";
        }

        /// <summary>Digs (or digs over) the pool being held, if it can go there.</summary>
        bool OPut(string key, string said)
        {
            _oCheckAt = 0; OCheck(Placed.All.ContainsKey(key) ? key : null);
            if (_oProblem != null) { Say(_oProblem); _oProblem = null; return false; }
            HouseLayout.Do(new HouseLayout.State { key = key, id = _oSpec.Id, present = true, pos = new Vector3(_oAt.x, _oRim, _oAt.z), rot = Quaternion.Euler(0, _oYaw, 0) });
            _oSel = key; _oTool = "choose"; _oDraw = null; _oShow = "tools";
            Say(said);
            FillTabs(); FillTiles();
            return true;
        }

        string PoolsChoose(Keyboard kb, Mouse mouse, Vector2 m, bool press, float grab, Pool hover)
        {
            var pool = OPool;
            if (_oDrag != null)
            {
                var by = new Vector3(OSnap(m.x - _oFrom.x), 0, OSnap(m.y - _oFrom.z));
                if (_oDrag == "move") _oAt = _oBase + by;
                else
                {
                    var l = Quaternion.Inverse(Quaternion.Euler(0, _oYaw, 0)) * by;
                    _oSpec = _oSpec.Copy();
                    _oSpec.points[_oPt] = _oPts0[_oPt] + new Vector2(l.x, l.z);
                    _oSpec = _oSpec.Copy();
                }
                _oAt.y = _storeys[_storey].z;
                OCheck(_oSel);
                ODraw(_oSpec, _oAt, _oYaw, _oProblem == null ? PGood : PBad, true);
                string t = _oProblem ?? "";
                if (kb.escapeKey.wasPressedThisFrame) { _oDrag = null; _oProblem = null; return ""; }
                if (mouse.leftButton.isPressed) return t;
                bool moved = by.sqrMagnitude > 0.001f;
                _oDrag = null;
                if (moved) OPut(_oSel, "Done."); else _oProblem = null;
                return "";
            }
            if (press)
            {
                if (pool != null)      // a corner of the chosen one?
                {
                    float yaw = pool.transform.eulerAngles.y;
                    for (int i = 0; i < pool.spec.points.Count; i++)
                        if (Vector2.Distance(OWorld(pool.spec, pool.transform.position, yaw, pool.spec.points[i]), m) < grab * 1.4f) { OHold(pool); _oDrag = "point"; _oPt = i; _oPts0 = new List<Vector2>(_oSpec.points); _oFrom = new Vector3(m.x, 0, m.y); return ""; }
                }
                var was = _oSel;
                _oSel = hover != null ? hover.GetComponent<Placed>().key : null;
                if (hover != null) { OHold(hover); _oDrag = "move"; _oFrom = new Vector3(m.x, 0, m.y); }
                if (was != _oSel) { _oShow = "tools"; FillTabs(); FillTiles(); }
                return "";
            }
            if (pool != null && (kb.rKey.wasPressedThisFrame)) OTurn();
            if (pool != null && (kb.deleteKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)) OFillIn();
            return hover != null && pool != hover ? "Click to choose this pool" : Pool.All.Count == 0 ? "No pools yet: choose a ready-made one, or Draw your own." : "";
        }

        void OHold(Pool p) { _oSpec = p.spec.Copy(); _oAt = _oBase = p.transform.position; _oYaw = p.transform.eulerAngles.y; _oCheckAt = 0; _oProblem = null; }

        void OTurn()
        {
            if (OPool == null) return;
            OHold(OPool); _oYaw += 15f;
            OPut(_oSel, "Turned.");
        }

        void OFillIn()
        {
            if (OSel == null) return;
            var s = HouseLayout.Current(_oSel); s.present = false;
            HouseLayout.Do(s);
            _oSel = null;
            Say("Filled in. Ctrl+Z digs it again.");
            FillTabs(); FillTiles();
        }

        string PoolsDraw(Keyboard kb, Mouse mouse, Vector2 m, bool press, float grab, float z)
        {
            if (kb.escapeKey.wasPressedThisFrame) { if (_oDraw != null && _oDraw.Count > 0) { _oDraw = null; return ""; } PoolTool("choose"); return ""; }
            _oDraw ??= new List<Vector2>();
            var at = new Vector2(OSnap(m.x), OSnap(m.y));
            bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            if (shift && _oDraw.Count > 0) { var d = at - _oDraw[_oDraw.Count - 1]; at = Mathf.Abs(d.x) > Mathf.Abs(d.y) ? new Vector2(at.x, _oDraw[_oDraw.Count - 1].y) : new Vector2(_oDraw[_oDraw.Count - 1].x, at.y); }
            for (int i = 1; i < _oDraw.Count; i++) PSeg(OMap(_oDraw[i - 1]), OMap(_oDraw[i]), 4, PHot);
            foreach (var p in _oDraw) PDot(OMap(p), 11, PHot);
            if (_oDraw.Count > 0) { PSeg(OMap(_oDraw[_oDraw.Count - 1]), OMap(at), 3, new Color(1f, 0.35f, 0.75f, 0.6f)); PLabel(OMap((at + _oDraw[_oDraw.Count - 1]) / 2).x, OMap((at + _oDraw[_oDraw.Count - 1]) / 2).y, $"{Vector2.Distance(at, _oDraw[_oDraw.Count - 1]):0.0#} m", 14, PHot); }
            PDot(OMap(at), 8, PHot);
            if (kb.backspaceKey.wasPressedThisFrame && _oDraw.Count > 0) _oDraw.RemoveAt(_oDraw.Count - 1);
            bool close = _oDraw.Count > 2 && Vector2.Distance(m, _oDraw[0]) < grab * 1.5f;
            bool done = _oDraw.Count > 2 && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || (press && close));
            if (done)
            {
                var mid = _oDraw.Aggregate(Vector2.zero, (a, b) => a + b) / _oDraw.Count;
                _oSpec = _oNext.Copy() ?? new PoolSpec();
                _oSpec.points = _oDraw.Select(p => p - mid).ToList();
                _oSpec = _oSpec.Copy();
                _oAt = new Vector3(mid.x, z, mid.y); _oYaw = 0;
                OPut(NewKeyFor(), "The pool is in. Drag its corners, or change it on the left.");
                return "";
            }
            if (press && _oDraw.Count < 60 && (_oDraw.Count == 0 || Vector2.Distance(at, _oDraw[_oDraw.Count - 1]) > 0.15f)) _oDraw.Add(at);
            return _oDraw.Count == 0 ? "Click where the edge begins" : _oDraw.Count < 3 ? "Click the next corner (Shift: straight)" : close ? "Click to finish" : "Next corner, or Enter to finish";
        }

        void PoolTool(string id)
        {
            _oTool = id; _oDraw = null; _oDrag = null; _oProblem = null; _oShow = "tools";
            var ready = PoolSpec.Ready.FirstOrDefault(r => r.id == id);
            if (ready.spec != null) { _oSpec = ready.spec.Copy(); _oYaw = 0; _oCheckAt = 0; }
            if (id != "choose") _oSel = null;
            FillTabs(); FillTiles();
        }

        // ------------------------------------------------------------------ the drawer

        /// <summary>Changes the chosen pool (or how the next drawn one will be).</summary>
        void OChange(string said, Action<PoolSpec> change)
        {
            var pool = OPool;
            if (pool == null)
            {
                if (_oNext.points.Count == 0) _oNext.points = new List<Vector2> { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
                change(_oNext); Say(said + " (for the next one you draw)"); FillTabs(); if (_oShow != "tools") FillTiles();
                return;
            }
            var keep = _oShow;
            OHold(pool); change(_oSpec); _oSpec = _oSpec.Copy();
            OPut(_oSel, said);
            if (keep != "tools") { _oShow = keep; FillTiles(); }
        }

        void FillPoolTabs()
        {
            var s = OPool != null ? OPool.spec : _oTool == "draw" ? _oNext : null;
            if (s == null) return;
            void B(string label, Action click) => Button(_tabs, label, click);
            void Depth(bool deepEnd, float by) => OChange(deepEnd ? "Deep end changed." : "Shallow end changed.", x => { if (deepEnd) x.deep = Mathf.Clamp(x.deep + by, 0.3f, 4f); else x.shallow = Mathf.Clamp(x.shallow + by, 0.3f, 4f); });
            // a pool or a pond: the same hole in the ground, made two ways
            B(s.pond ? "Kind: garden pond" : "Kind: swimming pool", () => OChange(s.pond ? "A swimming pool now: tiles, an edge, steps." : "A garden pond now: an earth bed, stones, bulrushes, irises and lilies. Fish come to live in it.", x =>
            {
                x.pond = !x.pond;
                if (x.pond) { x.shallow = 0.3f; x.deep = Mathf.Clamp(x.deep, 0.5f, 1.3f); x.round = true; }
                else { x.shallow = Mathf.Max(x.shallow, 1.0f); x.deep = Mathf.Max(x.deep, 1.6f); }
            }));
            if (s.pond)
            {
                void PondDepth(bool middle, float by) => OChange(middle ? "The middle changed." : "The shallows changed.", x => { if (middle) x.deep = Mathf.Clamp(x.deep + by, x.shallow, 3f); else { x.shallow = Mathf.Clamp(x.shallow + by, 0.3f, 1f); x.deep = Mathf.Max(x.deep, x.shallow); } });
                B($"Shallows deeper ({s.shallow:0.0#} m)", () => PondDepth(false, 0.1f));
                B("Shallows shallower", () => PondDepth(false, -0.1f));
                B($"Middle deeper ({s.deep:0.0#} m)", () => PondDepth(true, 0.1f));
                B("Middle shallower", () => PondDepth(true, -0.1f));
                B(s.round ? "Edge: curved" : "Edge: straight", () => OChange("Changed.", x => x.round = !x.round));
                if (OPool != null) { B("Turn it (R)", OTurn); B("Fill it in", OFillIn); }
                return;
            }
            B($"Shallow end deeper ({s.shallow:0.0#} m)", () => Depth(false, 0.1f));
            B("Shallow end shallower", () => Depth(false, -0.1f));
            B($"Deep end deeper ({s.deep:0.0#} m)", () => Depth(true, 0.2f));
            B("Deep end shallower", () => Depth(true, -0.2f));
            B("Swap the ends", () => OChange("The deep end is at the other end.", x => x.turned = !x.turned));
            B(_oShow == "tiles" ? "Back to the tools" : "Tiles…", () => { _oShow = _oShow == "tiles" ? "tools" : "tiles"; FillTabs(); FillTiles(); });
            B("Edging: " + PoolSpec.Edgings.FirstOrDefault(e => e.id == s.edging).name, () => OChange("Edging changed.", x => x.edging = PoolSpec.Edgings[(Array.FindIndex(PoolSpec.Edgings, e => e.id == x.edging) + 1) % PoolSpec.Edgings.Length].id));
            B(s.steps ? "Steps: yes" : "Steps: none", () => OChange("Changed.", x => x.steps = !x.steps));
            B(s.lights ? "Lights: yes" : "Lights: none", () => OChange("Changed.", x => x.lights = !x.lights));
            B(s.round ? "Edge: curved" : "Edge: straight", () => OChange("Changed.", x => x.round = !x.round));
            B(s.brim ? "Water: to the brim" : "Water: a hand below", () => OChange("Changed.", x => x.brim = !x.brim));
            if (OPool != null) { B("Turn it (R)", OTurn); B("Fill it in", OFillIn); }
        }

        int FillPoolTiles()
        {
            int n = 0;
            if (_oShow == "tiles")
            {
                string on = OPool != null ? OPool.spec.tiles : _oNext.tiles;
                foreach (var (id, name) in PoolSpec.Tiles)
                {
                    if (!Coverings.Split(id, out var c, out var w) || !Found(name, "tiles", id)) continue;
                    n++;
                    OCard(id, char.ToUpper(name[0]) + name.Substring(1), null, on == id, () => OChange("Tiled.", x => x.tiles = id), Coverings.Thumb(c, w));
                }
                return n;
            }
            foreach (var (id, name, about) in PoolTools) if (Found(name, about, id)) { n++; OCard(id, name, about, _oTool == id, () => PoolTool(id), null); }
            foreach (var r in PoolSpec.Ready) if (Found(r.name, r.about, r.id)) { n++; OCard(r.id, r.name, r.about, _oTool == r.id, () => PoolTool(r.id), PoolPicture(r.spec)); }
            return n;
        }

        static readonly Dictionary<string, Texture2D> _poolPics = new Dictionary<string, Texture2D>();
        /// <summary>A little plan of a pool: its edging, its tiles, deeper colour at the deep end.</summary>
        static Texture2D PoolPicture(PoolSpec s)
        {
            string id = s.Id;
            if (_poolPics.TryGetValue(id, out var t) && t != null) return t;
            const int W = 200, H = 110;
            t = new Texture2D(W, H, TextureFormat.RGBA32, false);
            var o = s.Outline; var rim = PoolSpec.Grow(o, PoolBuilder.EdgeWidth(s));
            float k = Mathf.Max((rim.Max(p => p.x) - rim.Min(p => p.x)) / (W - 12), (rim.Max(p => p.y) - rim.Min(p => p.y)) / (H - 12));
            Coverings.Split(s.tiles, out _, out var way);
            var paper = way != null ? way.paper : Color.white;
            var edge = s.pond ? new Color(0.50f, 0.43f, 0.32f) : s.edging == "boards" ? new Color(0.78f, 0.63f, 0.47f) : s.edging == "tiles" ? new Color(0.95f, 0.94f, 0.92f) : new Color(0.85f, 0.79f, 0.7f);
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    Color sum = Color.clear;
                    for (int q = 0; q < 4; q++)
                    {
                        var p = new Vector2((x + (q % 2) * 0.5f + 0.25f - W / 2f) * k, (y + (q / 2) * 0.5f + 0.25f - H / 2f) * k);
                        var c = PoolSpec.Inside(o, p) ? (s.pond ? Color.Lerp(new Color(0.50f, 0.43f, 0.32f), new Color(0.22f, 0.42f, 0.32f), Mathf.InverseLerp(0.02f, 0.5f, s.Depth(p))) : Color.Lerp(Color.Lerp(paper, new Color(0.6f, 0.92f, 0.95f), 0.55f), new Color(0.15f, 0.5f, 0.66f), Mathf.InverseLerp(0.3f, 2.4f, s.Depth(p)) * 0.8f)) : PoolSpec.Inside(rim, p) ? edge : new Color(edge.r, edge.g, edge.b, 0);
                        sum += new Color(c.r, c.g, c.b, c.a) / 4f;
                    }
                    px[y * W + x] = sum;
                }
            t.SetPixels(px); t.Apply(false, true);
            _poolPics[id] = t;
            return t;
        }

        void OCard(string id, string name, string about, bool on, Action click, Texture pic)
        {
            var tile = new GameObject("Pool_" + id).AddComponent<Image>();
            tile.transform.SetParent(_tiles, false);
            tile.rectTransform.sizeDelta = new Vector2(190, 176);
            var size = tile.gameObject.AddComponent<LayoutElement>();
            size.preferredWidth = 190; size.preferredHeight = 176;
            tile.color = on ? Together.UI.Look.Hot : Together.UI.Look.Tile;
            Text T(string n, string text, int px, Color c, TextAnchor a, Vector2 lo, Vector2 hi)
            {
                var t = MakeText(tile.transform, n, px, c, a); t.text = text; t.raycastTarget = false;
                t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
                t.rectTransform.offsetMin = lo; t.rectTransform.offsetMax = hi;
                return t;
            }
            T("Name", name, pic != null ? 18 : 21, Together.UI.Look.Bright, TextAnchor.UpperCenter, new Vector2(7, 100), new Vector2(-7, -8));
            if (pic != null)
            {
                var raw = new GameObject("Picture").AddComponent<RawImage>();
                raw.transform.SetParent(tile.transform, false);
                raw.texture = pic; raw.raycastTarget = false;
                var rt = raw.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0); rt.pivot = new Vector2(0.5f, 0);
                float h = about != null ? 84 : 124; rt.sizeDelta = new Vector2(Mathf.Min(182, h * pic.width / pic.height), h); rt.anchoredPosition = new Vector2(0, about != null ? 54 : 10);
                if (about != null) T("About", about, 13, Together.UI.Look.Ink, TextAnchor.LowerCenter, new Vector2(7, 6), new Vector2(-7, -124));
            }
            else if (about != null) T("About", about, 14, Together.UI.Look.Ink, TextAnchor.LowerCenter, new Vector2(7, 8), new Vector2(-7, -68));
            tile.gameObject.AddComponent<UnityEngine.UI.Button>().onClick.AddListener(() => click());
        }
    }
}
