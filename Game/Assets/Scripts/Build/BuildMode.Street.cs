using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Together.Player;

namespace Together.Build
{
    /// <summary>
    /// Build mode's street map: the neighbourhood seen from straight above, like the floor plan. Draw roads point by
    /// point (a dead end gets a turning circle), drag out plots of land beside them, stand trees, bushes, flower beds,
    /// benches and extra lamps, choose the lamps along the roads, and for each plot its edging, colours, and whether a
    /// house stands on it; "Design this house" takes the floor plan tools to that plot. The street is rebuilt each
    /// time you let go; kerbs, sidewalks, lawns, gates, paths and postboxes follow by themselves.
    /// </summary>
    public partial class BuildMode
    {
        StreetDoc _street;
        string _sTool = "move";
        float _sOrtho = 38f;
        string _sKind, _sSel; int _sPt = -1;            // what is chosen: "plot", "road" (and which point), "prop"
        string _sDrag, _sBase; Vector2 _sFrom; char _sSide; bool _sMoved; string _sProblem;
        List<Vector2> _sDraw;                            // the road being drawn
        string _sExtend; bool _sExtendStart;             // ... onto the end of this road
        float _sLastClick;

        class StreetStep { public string json; public List<(string key, Vector3 by)> moved; public List<(HouseLayout.State was, HouseLayout.State now)> things; public string starter; public Together.Town.TownEdits.Doc town; public List<string> carried; public Matrix4x4 cFrom, cTo; }      // (carried: the things in an opened building that was moved, and from where to where)      // (starter: the plot this step put a furnished restaurant on)
        readonly List<StreetStep> _sUndo = new List<StreetStep>();
        readonly List<StreetStep> _sRedo = new List<StreetStep>();

        static readonly (string id, string name, string about)[] StreetTools =
        {
            ("move", "Choose and move", "Click a plot, a road or a thing to choose it; drag it to move it. Drag a plot's edge to resize it, a road's points to bend it. Delete removes what is chosen."),
            ("road", "Road", "Click along where the road should run, then press Enter (or double-click) to finish. Start on the end of a road to carry it on, or on a road to branch off it. A dead end gets a turning circle."),
            ("plot", "Plot of land", "Drag out a plot beside a road. It gets a fence, a gate towards the road and a mailbox; choose it to put a house on it."),
            ("hedge", "Hedges", "Drag along the grid to lay hedge; take it away, put in arches and gates, choose its height (panel)."),
            ("maze", "Hedge maze", "Drag out a rectangle of free land and it fills with a hedge maze you can always walk through."),
            ("street_tree_maple", "Maple", "Click to plant a maple."),
            ("street_tree_cherry", "Cherry tree", "Click to plant a cherry in blossom."),
            ("street_tree_birch", "Birch", "Click to plant a birch."),
            ("street_bush_hydrangea", "Hydrangea", "Click to plant a hydrangea bush."),
            ("street_bush_box", "Box bush", "Click to plant a clipped box bush."),
            ("street_flowerbed", "Flower bed", "Click to lay a flower bed."),
            ("street_bench", "Bench", "Click to stand a bench. R turns it."),
            ("street_lamp_lantern", "Lantern", "Click to stand one more lantern, wherever you like."),
            ("street_lamp_crook", "Crook lamp", "Click to stand one more crook lamp."),
            ("street_lamp_globe", "Globe lamp", "Click to stand one more globe lamp."),
            ("street_postbox", "Mailbox", "Click to stand one more mailbox."),
        };
        static readonly (string id, string name)[] LampStyles = { ("street_lamp_lantern", "lanterns"), ("street_lamp_crook", "crook lamps"), ("street_lamp_globe", "globe lamps") };
        // (painted brick in the pale colors; after them bare brick: red, orange, buff, dark red, brown, blue-grey)
        static readonly string[] WallColours = { "F6E3C4", "E8D5E4", "D9E6EE", "F3D9CF", "E2ECD6", "F7EBD0", "E9DCCB", "DDE3F0", "F4C9C0", "CFE3DA", "FFFFFF", "D8C3A5",
                                                 "B5573F", "C97B4E", "D2A56F", "8E4A3A", "9C7358", "767C88" };
        static readonly string[] RoofColours = { "9A5B4E", "6F7F8F", "8A5A66", "7A6A52", "5F7A6A", "4E5560", "B0705A", "6A4E7A" };

        static float Half(float v) => Mathf.Round(v * 2f) / 2f;
        static Vector2 Half(Vector2 v) => new Vector2(Half(v.x), Half(v.y));

        // ------------------------------------------------------------------ in and out

        void StreetEnter()
        {
            _street = Street.Editable();
            _sDrag = null; _sDraw = null; _sKind = null; _sSel = null; _sPt = -1;
            if (_cam != null) _wasOrtho = _cam.orthographic;
            EnsureOverlay();
            _planCanvas.gameObject.SetActive(true);
            RestoreCutaway();          // (the street is seen with its roofs on)
        }

        void StreetLeave()
        {
            if (_street == null) return;
            _street = null; _sDrag = null; _sDraw = null; _tDrag = null; Together.Town.Town.Map = false;
            AskClose(false);
            if (_planCanvas != null) _planCanvas.gameObject.SetActive(false);
            if (_cam != null) _cam.orthographic = _wasOrtho;
            if (_active) Cutaway();
        }

        void EnsureOverlay()
        {
            if (_planCanvas != null) return;
            _planCanvas = new GameObject("Plan overlay").AddComponent<Canvas>();
            _planCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _planCanvas.sortingOrder = 85;
        }

        /// <summary>Takes the floor plan tools to the house on a plot.</summary>
        void PlanSite(string plotId)
        {
            var p = Street.Plot(plotId);
            if (p == null) return;
            YourHouse.Work(plotId);
            _pivot = PlanDoc.World(p.Centre.x, p.Centre.y, 0);
            _ortho = Mathf.Clamp(Mathf.Max(p.W, p.D) * 0.62f, 8f, 22f);
            _storey = 0;
            SetMode("plan");
            Say(p.Doc == null ? $"{p.name}: no house yet. Choose New room and draw its first room on the plot." : $"{p.name}: its floor plan. Everything here works as for your own house.");
        }

        void SiteStoreys() { if (_plan != null) _storeys = _plan.storeys.Select(s => (s.name, s.z, s.h)).ToList(); }

        // ------------------------------------------------------------------ drawing over the view

        void PSeg(Vector2 a, Vector2 b, float px, Color c)
        {
            var img = PRect(0, 0, 0, 0, c);
            Vector2 sa = PScreen(a.x, a.y), sb = PScreen(b.x, b.y);
            var rt = img.rectTransform;
            rt.pivot = new Vector2(0, 0.5f);
            rt.anchoredPosition = sa;
            rt.sizeDelta = new Vector2((sb - sa).magnitude, px);
            rt.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(sb.y - sa.y, sb.x - sa.x) * Mathf.Rad2Deg);
        }

        void PDot(Vector2 p, float px, Color c) { float m = px * MetresPerPixel / 2; PRect(p.x - m, p.y - m, p.x + m, p.y + m, c); }

        void PRing(Vector2 c, float r, float px, Color col)
        {
            const int N = 28;
            for (int i = 0; i < N; i++)
            {
                float a0 = i * Mathf.PI * 2 / N, a1 = (i + 1) * Mathf.PI * 2 / N;
                PSeg(c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r, px, col);
            }
        }

        void PRoad(StreetDoc.Road r, List<Vector2> pts, Color band, Color line, bool handles)
        {
            float wide = r.w / MetresPerPixel;
            for (int i = 1; i < pts.Count; i++) PSeg(pts[i - 1], pts[i], wide, band);
            for (int i = 1; i < pts.Count; i++) PSeg(pts[i - 1], pts[i], 2, line);
            if (pts.Count > 0 && r.bulbA) PRing(pts[0], r.Half + StreetDoc.BulbExtra, 2, line);
            if (pts.Count > 1 && r.bulbB) PRing(pts[pts.Count - 1], r.Half + StreetDoc.BulbExtra, 2, line);
            if (handles) for (int i = 0; i < pts.Count; i++) PDot(pts[i], _sKind == "road" && _sSel == r.id && _sPt == i ? 16 : 11, _sKind == "road" && _sSel == r.id && _sPt == i ? PHot : line);
        }

        // ------------------------------------------------------------------ committing, undo

        void StreetCommit(string before, string said, List<(string key, Vector3 by)> moved = null, List<Placed> gone = null)
        {
            var things = gone != null && gone.Count > 0 ? YourHouse.TakeOut(gone) : null;
            _sUndo.Add(new StreetStep { json = before, moved = moved, things = things }); if (_sUndo.Count > 100) _sUndo.RemoveAt(0);
            _sRedo.Clear();
            if (moved != null) foreach (var (key, by) in moved) MoveThing(key, by);
            if (!Street.Commit(StreetDoc.FromJson(_street.ToJson()))) { Say("Only the host can change the street."); _street = Street.Editable(); return; }
            RestoreCutaway();
            Say(said);
            FillTabs();
        }

        bool StreetUndo(bool redo)
        {
            var from = redo ? _sRedo : _sUndo; var to = redo ? _sUndo : _sRedo;
            if (from.Count == 0) return false;
            var step = from[from.Count - 1]; from.RemoveAt(from.Count - 1);
            var back = step.moved?.Select(h => (h.key, -h.by)).ToList();
            var things = step.things;
            bool starter = step.starter != null;
            if (step.town != null)
            {
                to.Add(new StreetStep { json = step.json, town = Together.Town.TownEdits.Now, things = step.things, carried = step.carried, cFrom = step.cTo, cTo = step.cFrom });
                if (redo && step.things != null) foreach (var (_, now) in step.things) HouseLayout.Apply(now, true);
                Together.Town.TownEdits.Commit(step.town);
                if (!redo && step.things != null) foreach (var (was, _) in step.things) HouseLayout.Apply(was, true);
                if (step.carried != null) Together.Town.Opened.Carry(step.carried.Where(k => Placed.All.ContainsKey(k)).Select(k => Placed.All[k]).ToList(), step.cTo, step.cFrom);
                if (_sKind == "tb" && TB == null || _sKind == "tp" && TP == null) { _sKind = null; _sSel = null; } FillTabs(); return true;
            }
            if (starter && !redo)      // its furniture goes with it, as it stands now
            {
                var sp = _street.plots.FirstOrDefault(p => p.id == step.starter);
                things = sp != null ? YourHouse.TakeOut(ThingsIn(sp)) : null;
            }
            to.Add(new StreetStep { json = _street.ToJson(), moved = back, things = things, starter = step.starter });
            if (redo && !starter && step.things != null) foreach (var (_, now) in step.things) HouseLayout.Apply(now, true);
            _street = StreetDoc.FromJson(step.json);
            if (back != null) foreach (var (key, by) in back) MoveThing(key, by);
            Street.Commit(StreetDoc.FromJson(step.json));
            if (redo == starter && step.things != null) foreach (var (was, _) in step.things) HouseLayout.Apply(was, true);
            RestoreCutaway();
            if (_sKind == "plot" && _street.plots.All(p => p.id != _sSel) || _sKind == "road" && _street.roads.All(r => r.id != _sSel) || _sKind == "prop" && _street.props.All(p => p.id != _sSel)) { _sKind = null; _sSel = null; }
            FillTabs();
            return true;
        }

        /// <summary>The things standing in the house on a plot.</summary>
        static List<Placed> ThingsIn(StreetDoc.Plot p)
        {
            if (p.Doc == null) return new List<Placed>();
            var l = YourHouse.ThingsLost(p.Doc, new PlanDoc());
            // a restaurant's things outside its rooms go with it: the name board over the door, the menu board by it
            foreach (var t in Placed.All.Values)
                if (t != null && t.key != null && t.gameObject.activeInHierarchy && ((t.catalogueId ?? "").StartsWith("rest_") || Together.Restaurant.Starter.Things.Contains(t.key)) && p.Contains(PlanDoc.Plan(t.transform.position)) && !l.Contains(t)) l.Add(t);
            return l;
        }

        void StarterHere(string id)
        {
            string no = Together.Restaurant.Starter.Fits(_street.plots.FirstOrDefault(p => p.id == id));
            if (no != null) { Say(no); return; }
            StreetChange("A starter restaurant, furnished and ready: turn its Open sign to Rush or Relaxed. Change anything in build mode.", d => Together.Restaurant.Starter.Plan(d.plots.First(p => p.id == id), d));
            if (Street.Doc?.plots.FirstOrDefault(p => p.id == id)?.house == null) return;      // (refused: only the host can)
            _sUndo[_sUndo.Count - 1].starter = id;
            Together.Restaurant.Starter.Furnish(id);
        }

        /// <summary>For tests: the street editor, and its own ways of putting a restaurant on a plot and taking a house away.</summary>
        public void TestStarter(string id) { if (!_active) Toggle(); SetMode("street"); StarterHere(id); }
        public void TestHouseOut(string id)
        {
            if (!_active) Toggle();
            SetMode("street");
            string before = _street.ToJson();
            var p = _street.plots.First(x => x.id == id);
            var gone = ThingsIn(p);
            p.house = null;
            StreetCommit(before, "", null, gone);
        }
        public bool TestStreetUndo(bool redo) => StreetUndo(redo);

        // ------------------------------------------------------------------ every frame

        void StreetUpdate(Keyboard kb, Mouse mouse, bool overPanel, bool ctrl)
        {
            if (_street == null) StreetEnter();
            bool asking = _ask != null;
            var delta = asking ? Vector2.zero : mouse.delta.ReadValue();
            _cam.orthographic = true;
            _cam.orthographicSize = _sOrtho;
            if (mouse.middleButton.isPressed || (mouse.rightButton.isPressed && _sDrag == null)) _pivot += new Vector3(delta.x, 0, delta.y) * MetresPerPixel;
            float speed = (kb.leftShiftKey.isPressed ? 60f : 28f) * (_sOrtho / 38f) * Time.unscaledDeltaTime;
            if (!ctrl && !asking)
            {
                if (kb.wKey.isPressed) _pivot.z -= speed;
                if (kb.sKey.isPressed) _pivot.z += speed;
                if (kb.aKey.isPressed) _pivot.x += speed;
                if (kb.dKey.isPressed) _pivot.x -= speed;
            }
            float wheel = mouse.scroll.ReadValue().y;
            if (!overPanel && !asking && Mathf.Abs(wheel) > 0.1f) _sOrtho = Mathf.Clamp(_sOrtho * (wheel > 0 ? 0.88f : 1.13f), 6f, Together.Town.Town.Ready ? 1700f : 110f);
            _cam.transform.SetPositionAndRotation(new Vector3(_pivot.x, 160f, _pivot.z), Quaternion.LookRotation(Vector3.down, Vector3.back));

            if (_sDrag == null && _sDraw == null && !asking)
            {
                if (ctrl && kb.zKey.wasPressedThisFrame && !kb.leftShiftKey.isPressed) Say(StreetUndo(false) ? "Undone." : "Nothing to undo.");
                if (ctrl && (kb.yKey.wasPressedThisFrame || (kb.zKey.wasPressedThisFrame && kb.leftShiftKey.isPressed))) Say(StreetUndo(true) ? "Redone." : "Nothing to redo.");
            }

            var m = PMouse(mouse);
            bool press = mouse.leftButton.wasPressedThisFrame && !overPanel && !asking;
            bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            float grab = Mathf.Max(0.5f, 9 * MetresPerPixel);
            _pUsed = 0; _tUsed = 0; Together.Town.Town.Map = true;

            // ---- what the mouse is over
            StreetDoc.Prop hProp = null; StreetDoc.Road hRoad = null; int hPt = -1; StreetDoc.Plot hPlot = null; char hSide = '\0';
            foreach (var p in _street.props) if (Vector2.Distance(m, new Vector2(p.x, p.y)) < Mathf.Max(0.9f, grab)) hProp = p;
            if (hProp == null)
                foreach (var r in _street.roads)
                    for (int i = 0; i < r.pts.Count; i++) if (Vector2.Distance(m, r.pts[i]) < grab * 1.3f) { hRoad = r; hPt = i; }
            if (hProp == null && hRoad == null)
                foreach (var p in _street.plots)
                {
                    if (!p.Contains(m, grab)) continue;
                    hPlot = p;
                    if (Mathf.Abs(m.y - p.y1) < grab) hSide = 'N'; else if (Mathf.Abs(m.y - p.y0) < grab) hSide = 'S'; else if (Mathf.Abs(m.x - p.x1) < grab) hSide = 'E'; else if (Mathf.Abs(m.x - p.x0) < grab) hSide = 'W';
                }
            if (hProp == null && hRoad == null && hPlot == null)
            {
                var (r, _, _, d) = _street.Nearest(m);
                if (r != null && d < r.Half) hRoad = r;
            }

            // ---- the map, drawn
            var h = StreetDoc.Home;
            POutline(h, 2, new Color(0.35f, 0.75f, 0.45f, 0.8f));
            PLabel((h.x0 + h.x1) / 2, h.y1 + 1.2f * _sOrtho / 38f, "your house and its yard", 14, new Color(0.2f, 0.45f, 0.28f));
            foreach (var r in _street.roads)
            {
                bool sel = _sKind == "road" && _sSel == r.id;
                bool bad = sel && _sProblem != null && _sDrag != null;
                PRoad(r, r.pts, bad ? new Color(1f, 0.25f, 0.3f, 0.3f) : sel ? new Color(1f, 0.35f, 0.75f, 0.22f) : new Color(1, 1, 1, 0.0f), bad ? PBad : sel ? PHot : hRoad == r && _sTool == "move" ? new Color(1f, 0.6f, 0.85f) : new Color(1f, 1f, 1f, 0.75f), _sTool == "move" || _sTool == "road");
            }
            foreach (var p in _street.plots)
            {
                bool sel = _sKind == "plot" && _sSel == p.id;
                bool bad = sel && _sProblem != null && _sDrag != null;
                if (bad) PRect(p.x0, p.y0, p.x1, p.y1, new Color(1f, 0.25f, 0.3f, 0.25f));
                POutline(p.Rect, sel ? 4 : 2, bad ? PBad : sel ? PHot : hPlot == p && _sTool == "move" ? new Color(1f, 0.6f, 0.85f) : PInk);
                PDot(p.Gate, 10, sel ? PHot : PInk);
                if (p.W / MetresPerPixel > 70) PLabel((p.x0 + p.x1) / 2, (p.y0 + p.y1) / 2, $"{p.name}\n{p.W:0.#} × {p.D:0.#} m{(p.shop ? "" : p.house == null ? "\nno house yet" : "")}", 15, PInk);
            }
            foreach (var p in _street.props)
            {
                bool sel = _sKind == "prop" && _sSel == p.id;
                PDot(new Vector2(p.x, p.y), sel ? 14 : 8, sel ? PHot : hProp == p && _sTool == "move" ? new Color(1f, 0.6f, 0.85f) : new Color(0.2f, 0.5f, 0.3f));
            }

            string tip = (AllTools.FirstOrDefault(t => t.id == _sTool).about ?? "");
            if (asking) { tip = ""; if (kb.escapeKey.wasPressedThisFrame) AskClose(false); }
            else if (TownUpdate(kb, mouse, m, press, shift, grab, ref tip)) { }
            else if (_sDrag != null) StreetDrag(kb, mouse, m, ref tip);
            else if (_sTool == "move")
            {
                if (hSide != '\0') tip = $"Drag this edge of {hPlot.name} to resize it.";
                else if (hPlot != null) tip = $"{hPlot.name}: click to choose it, drag to move it{(hPlot.house != null ? " (its house and what is in it come too)" : "")}.";
                else if (hPt >= 0) tip = "Drag this point to bend or stretch the road.";
                if (press)
                {
                    _sBase = _street.ToJson(); _sFrom = m; _sMoved = false; _sProblem = null;
                    if (hProp != null) { _sKind = "prop"; _sSel = hProp.id; _sDrag = "prop"; }
                    else if (hRoad != null) { _sKind = "road"; _sSel = hRoad.id; _sPt = hPt; _sDrag = hPt >= 0 ? "point" : "pick"; }
                    else if (hPlot != null) { _sKind = "plot"; _sSel = hPlot.id; _sSide = hSide; _sDrag = hSide != '\0' ? "edge" : "plot"; }
                    else { _sKind = null; _sSel = null; _sPt = -1; }
                    FillTabs();
                }
                if ((kb.deleteKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) && _sSel != null) StreetRemoveChosen();
                if (kb.rKey.wasPressedThisFrame && _sKind == "prop") StreetTurnProp();
            }
            else if (_sTool == "road") StreetRoadTool(kb, mouse, m, press, shift, hRoad, hPt, ref tip);
            else if (_sTool == "plot")
            {
                if (press) { _sBase = _street.ToJson(); _sFrom = Half(m); _sDrag = "newplot"; _sMoved = false; _sProblem = null; }
            }
            else if (_sTool == "hedge" || _sTool == "maze") HedgeTool(kb, mouse, m, press, shift, ref tip);
            else if (press)
            {
                // a thing to stand
                if (_street.Field(m) < StreetDoc.Kerb) Say("Not on the road.");
                else if (StreetDoc.Home.x0 < m.x && m.x < StreetDoc.Home.x1 && StreetDoc.Home.y0 < m.y && m.y < StreetDoc.Home.y1) Say("That is your own yard: things go there in Furnish.");
                else
                {
                    string before = _street.ToJson();
                    bool plant = _sTool.Contains("tree") || _sTool.Contains("bush");
                    var prop = new StreetDoc.Prop { id = _street.NewId("prop"), kind = _sTool, x = Mathf.Round(m.x * 4) / 4, y = Mathf.Round(m.y * 4) / 4, rot = plant ? UnityEngine.Random.Range(0, 360) : 0 };
                    _street.props.Add(prop);
                    _sKind = "prop"; _sSel = prop.id;
                    StreetCommit(before, StreetTools.First(t => t.id == _sTool).name + " placed. Click again for another; Choose and move to shift it.");
                }
            }
            PEnd();

            if (_info != null)
                _info.text = $"The street   ·   {_street.roads.Count} road{(_street.roads.Count == 1 ? "" : "s")}, {_street.plots.Count} plots, {_street.plots.Count(p => p.house != null)} houses\n{tip}" +
                             "\nMiddle-drag, right-drag or W A S D moves the view · wheel zooms · Ctrl+Z undo · Ctrl+Y redo" +
                             $" · {Controls.Describe(Controls.Get("build")[0])} or Esc leaves build mode" +
                             (Time.unscaledTime < _sayUntil ? "\n" + _said : "");
        }

        // ------------------------------------------------------------------ the road tool

        void StreetRoadTool(Keyboard kb, Mouse mouse, Vector2 m, bool press, bool shift, StreetDoc.Road hRoad, int hPt, ref string tip)
        {
            var at = Half(m);
            // on another road: its end (to carry on), or its middle line (to branch off)
            bool onEnd = hRoad != null && hPt >= 0 && (hPt == 0 || hPt == hRoad.pts.Count - 1);
            if (hRoad != null && hPt >= 0) at = hRoad.pts[hPt];
            else if (hRoad != null)
            {
                var (r, seg, t, _) = _street.Nearest(m);
                if (r != null) at = Vector2.Lerp(r.pts[seg], r.pts[seg + 1], t);
            }
            if (_sDraw != null && shift && _sDraw.Count > 0)
            {
                // straight, or at half a right angle, from the last point
                var d = m - _sDraw[_sDraw.Count - 1];
                float ang = Mathf.Round(Mathf.Atan2(d.y, d.x) / (Mathf.PI / 4)) * (Mathf.PI / 4);
                at = Half(_sDraw[_sDraw.Count - 1] + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * d.magnitude);
            }
            if (_sDraw == null)
            {
                PDot(at, 12, PHot);
                tip = onEnd ? "Click to carry this road on from its end." : hRoad != null ? "Click to branch a road off here." : "Click where the road starts.";
                if (press)
                {
                    _sDraw = new List<Vector2> { at };
                    _sExtend = onEnd ? hRoad.id : null; _sExtendStart = onEnd && hPt == 0;
                    _sLastClick = Time.unscaledTime;
                }
                return;
            }
            var ghost = new StreetDoc.Road { w = 5f };
            var pts = new List<Vector2>(_sDraw) { at };
            PRoad(ghost, pts, new Color(1f, 0.35f, 0.75f, 0.25f), PHot, true);
            float len = Vector2.Distance(_sDraw[_sDraw.Count - 1], at);
            PLabel(at.x, at.y + 2.2f * _sOrtho / 38f, $"{len:0.#} m", 15, PInk);
            tip = "Click for the next point · Enter or double-click finishes · Shift keeps it straight or at half a right angle · Esc gives up.";
            bool finish = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
            if (press)
            {
                bool twice = Time.unscaledTime - _sLastClick < 0.35f || len < 0.3f;
                _sLastClick = Time.unscaledTime;
                if (twice) finish = true; else _sDraw.Add(at);
            }
            if (kb.escapeKey.wasPressedThisFrame) { _sDraw = null; Say("Road given up."); return; }
            if (!finish) return;
            if (_sDraw.Count < 2) { Say("A road needs at least two points."); return; }
            string before = _street.ToJson();
            StreetDoc.Road road;
            if (_sExtend != null && (road = _street.roads.FirstOrDefault(r => r.id == _sExtend)) != null)
            {
                var more = _sDraw.Skip(1).ToList();
                if (_sExtendStart) { more.Reverse(); road.pts.InsertRange(0, more); }
                else road.pts.AddRange(more);
            }
            else
            {
                road = new StreetDoc.Road { id = _street.NewId("road"), w = 5f, pts = new List<Vector2>(_sDraw) };
                _street.roads.Add(road);
            }
            // a dead end gets a turning circle; an end that meets another road doesn't
            bool Meets(Vector2 p) { var others = new StreetDoc { roads = _street.roads.Where(r => r != road).ToList() }; return others.roads.Count > 0 && others.Field(p) < 0.5f; }
            road.bulbA = !Meets(road.pts[0]);
            road.bulbB = !Meets(road.pts[road.pts.Count - 1]);
            string no = _street.Problem(road);
            _sDraw = null;
            if (no != null) { _street = StreetDoc.FromJson(before); Say(no); return; }
            _sKind = "road"; _sSel = road.id; _sPt = -1;
            StreetCommit(before, $"Road built, {road.Length:0} m{(road.bulbA || road.bulbB ? ", with a turning circle at its dead end" : "")}. Its curbs, sidewalks, lamps and drains are in.");
        }

        // ------------------------------------------------------------------ dragging

        void StreetDrag(Keyboard kb, Mouse mouse, Vector2 m, ref string tip)
        {
            var d = Half(m - _sFrom);
            if (d.sqrMagnitude > 0.01f) _sMoved = true;
            if (kb.escapeKey.wasPressedThisFrame) { _street = StreetDoc.FromJson(_sBase); _sDrag = null; _sProblem = null; return; }
            var was = StreetDoc.FromJson(_sBase);
            List<(string key, Vector3 by)> moved = null;
            string said = null;
            if (_sDrag == "plot" || _sDrag == "edge")
            {
                var p0 = was.plots.First(x => x.id == _sSel);
                _street = was;
                var p = _street.plots.First(x => x.id == _sSel);
                if (_sDrag == "plot")
                {
                    p.x0 += d.x; p.x1 += d.x; p.y0 += d.y; p.y1 += d.y;
                    if (p.house != null && _sMoved) { var plan = PlanDoc.FromJson(p.house); plan.Shift(d.x, d.y); p.house = plan.ToJson(); }
                    said = $"{p.name} moved.";
                }
                else
                {
                    if (_sSide == 'N') p.y1 = Mathf.Max(p.y0 + 6, p0.y1 + d.y); else if (_sSide == 'S') p.y0 = Mathf.Min(p.y1 - 6, p0.y0 + d.y);
                    else if (_sSide == 'E') p.x1 = Mathf.Max(p.x0 + 6, p0.x1 + d.x); else p.x0 = Mathf.Min(p.x1 - 6, p0.x0 + d.x);
                    said = $"{p.name} is now {p.W:0.#} × {p.D:0.#} m.";
                }
                _street.FaceRoad(p);
                _sProblem = _sMoved ? _street.Problem(p) : null;
                var doc = p.Doc;
                if (_sProblem == null && doc != null && doc.rooms.Any(r => r.x0 < p.x0 + 0.7f || r.y0 < p.y0 + 0.7f || r.x1 > p.x1 - 0.7f || r.y1 > p.y1 - 0.7f)) _sProblem = "The house wouldn't fit on the plot any more.";
                tip = _sProblem ?? $"{p.name}: {p.W:0.#} × {p.D:0.#} m. Let go to set it; Esc puts it back.";
                if (mouse.leftButton.isPressed) return;
                if (_sDrag == "plot" && p0.house != null && _sMoved && _sProblem == null)
                    moved = ThingsIn(p0).Where(t => t.key != null).Select(t => (t.key, new Vector3(-d.x, 0, -d.y))).ToList();
            }
            else if (_sDrag == "point" || _sDrag == "pick")
            {
                _street = was;
                var r = _street.roads.First(x => x.id == _sSel);
                if (_sDrag == "point" && _sPt >= 0 && _sPt < r.pts.Count) r.pts[_sPt] = Half(r.pts[_sPt] + d);
                else if (_sMoved) for (int i = 0; i < r.pts.Count; i++) r.pts[i] += d;
                _sProblem = _sMoved ? _street.Problem(r) : null;
                tip = _sProblem ?? "Let go to set the road; Esc puts it back.";
                said = "Road moved.";
                if (mouse.leftButton.isPressed) return;
            }
            else if (_sDrag == "prop")
            {
                _street = was;
                var p = _street.props.First(x => x.id == _sSel);
                var free = m - _sFrom;
                if (_sMoved) { p.x = Mathf.Round((p.x + free.x) * 4) / 4; p.y = Mathf.Round((p.y + free.y) * 4) / 4; }
                _sProblem = _sMoved && _street.Field(new Vector2(p.x, p.y)) < StreetDoc.Kerb ? "Not on the road." : null;
                tip = _sProblem ?? "Let go to set it down; R turns it once it is chosen.";
                said = "Moved.";
                if (mouse.leftButton.isPressed) return;
            }
            else if (_sDrag == "newplot")
            {
                _street = was;
                var b = Half(m);
                var p = new StreetDoc.Plot { id = "new", x0 = Mathf.Min(_sFrom.x, b.x), y0 = Mathf.Min(_sFrom.y, b.y), x1 = Mathf.Max(_sFrom.x, b.x), y1 = Mathf.Max(_sFrom.y, b.y) };
                _sProblem = _street.Problem(p);
                PRect(p.x0, p.y0, p.x1, p.y1, _sProblem != null ? new Color(1f, 0.25f, 0.3f, 0.25f) : new Color(1f, 0.35f, 0.75f, 0.22f));
                POutline(p.Rect, 3, _sProblem != null ? PBad : PHot);
                PLabel((p.x0 + p.x1) / 2, (p.y0 + p.y1) / 2, $"{p.W:0.#} × {p.D:0.#} m", 16, PInk);
                tip = _sProblem ?? "Let go to mark out the plot.";
                if (mouse.leftButton.isPressed) return;
                if (_sProblem == null)
                {
                    int n = 1; while (_street.plots.Any(x => x.name == "Number " + n)) n++;
                    p.id = _street.NewId("plot"); p.name = "Number " + n;
                    p.wall = WallColours[(n - 1) % WallColours.Length]; p.roof = RoofColours[(n - 1) % RoofColours.Length];
                    _street.FaceRoad(p);
                    _street.plots.Add(p);
                    _sKind = "plot"; _sSel = p.id; _sMoved = true;
                    said = $"{p.name} marked out, with a fence, a gate and a mailbox. Choose \"Put a cottage here\" or \"Design a house\" above.";
                }
            }
            // let go
            _sDrag = null;
            if (!_sMoved) { _street = StreetDoc.FromJson(_sBase); _sProblem = null; return; }
            if (_sProblem != null) { Say(_sProblem); _street = StreetDoc.FromJson(_sBase); _sProblem = null; return; }
            StreetCommit(_sBase, said, moved);
        }

        // ------------------------------------------------------------------ what is chosen

        StreetDoc.Plot SPlot => _sKind == "plot" ? _street.plots.FirstOrDefault(p => p.id == _sSel) : null;
        StreetDoc.Road SRoad => _sKind == "road" ? _street.roads.FirstOrDefault(r => r.id == _sSel) : null;
        StreetDoc.Prop SProp => _sKind == "prop" ? _street.props.FirstOrDefault(p => p.id == _sSel) : null;

        void StreetTurnProp()
        {
            var p = SProp; if (p == null) return;
            string before = _street.ToJson();
            p.rot = (p.rot + 45f) % 360f;
            StreetCommit(before, "Turned.");
        }

        void StreetRemoveChosen()
        {
            string before = _street.ToJson();
            if (SProp != null) { _street.props.Remove(SProp); _sKind = null; _sSel = null; StreetCommit(before, "Taken away. Ctrl+Z brings it back."); return; }
            var road = SRoad;
            if (road != null)
            {
                if (_sPt >= 0 && road.pts.Count > 2)
                {
                    road.pts.RemoveAt(_sPt); _sPt = -1;
                    string no = _street.Problem(road);
                    if (no != null) { _street = StreetDoc.FromJson(before); Say(no); return; }
                    StreetCommit(before, "Point taken out of the road.");
                    return;
                }
                _street.roads.Remove(road); _sKind = null; _sSel = null;
                StreetCommit(before, "Road taken up. Ctrl+Z brings it back.");
                return;
            }
            var plot = SPlot;
            if (plot != null) StreetAskHouseOut(plot, true);
        }

        /// <summary>Takes a plot's house away (or the whole plot), asking first when there are things in the house.</summary>
        void StreetAskHouseOut(StreetDoc.Plot plot, bool wholePlot)
        {
            var things = ThingsIn(plot);
            string id = plot.id;
            void Go()
            {
                string before = _street.ToJson();
                var p = _street.plots.FirstOrDefault(x => x.id == id);
                if (p == null) return;
                var gone = ThingsIn(p);
                if (wholePlot) { _street.plots.Remove(p); _sKind = null; _sSel = null; } else p.house = null;
                StreetCommit(before, (wholePlot ? $"{p.name} is gone" : $"The house on {p.name} is gone") + (gone.Count > 0 ? $", and {Plural(Whole(gone), "thing", "things")} with it" : "") + ". Ctrl+Z brings it back.", null, gone);
            }
            if (Whole(things) == 0) { Go(); return; }
            AskOpen(new Ask
            {
                title = wholePlot ? $"Remove {plot.name}?" : $"Take the house on {plot.name} away?",
                detail = "Its house goes, and what stands in it.", lead = "in the house", undo = "Ctrl+Z brings the house and everything in it back.",
                keep = "Keep it", go = wholePlot ? "Remove the plot" : "Take the house away", things = things, red = new List<PlanDoc.Rect4> { plot.Rect }, storey = _storey, yes = Go,
            });
        }

        // ------------------------------------------------------------------ the panel in street mode

        void StreetChange(string said, Action<StreetDoc> change)
        {
            string before = _street.ToJson();
            change(_street);
            StreetCommit(before, said);
        }

        bool _peopleUp;

        /// <summary>What a place's People button says: who lives or works there.</summary>
        static string PeopleHere(string place)
        {
            var names = NpcDoc.All.Where(p => p.home == place || (p.work == place && p.job != NpcDoc.Jobs.None)).Select(p => p.name).ToList();
            return names.Count == 0 ? "People: nobody here yet" : "People: " + (names.Count <= 3 ? string.Join(", ", names) : names.Count + " of them");
        }

        void FillStreetTabs()
        {
            if (_street == null) return;
            var plot = SPlot; var road = SRoad; var prop = SProp;
            if (FillTownTabs()) { }
            else if (_sTool == "hedge" || _sTool == "maze") FillHedgeTabs();
            else if (plot != null)
            {
                string id = plot.id;
                StreetDoc.Plot P(StreetDoc d) => d.plots.First(x => x.id == id);
                if (!plot.shop)
                {
                    if (plot.house == null) Button(_tabs, "Put a cottage here", () => StreetChange("A cottage, empty and yours to furnish. \"Design this house\" changes its rooms.", d => { var p = P(d); p.house = StreetDoc.Cottage(p, d.plots.IndexOf(p) % 2 == 1).ToJson(); })).name = "Tab_cottage";
                    if (plot.house == null) Button(_tabs, "Put a starter restaurant here", () => StarterHere(id)).name = "Tab_restaurant";
                    Button(_tabs, plot.house == null ? "Design a house" : "Design this house", () => PlanSite(id)).name = "Tab_design";
                    if (plot.house != null) Button(_tabs, "Take the house away", () => StreetAskHouseOut(SPlot, false)).name = "Tab_nohouse";
                }
                if (plot.shop || plot.house != null) { string place = plot.shop ? NpcDoc.Store : "plot:" + id; Button(_tabs, PeopleHere(place), () => UI.PeopleScreen.Open(place)).name = "Tab_people"; }
                Button(_tabs, "Edging: " + (plot.edge == "picket" ? "picket fence" : plot.edge == "hedge" ? "hedge" : "none"), () => StreetChange("Edging changed.", d => { var p = P(d); p.edge = p.edge == "picket" ? "hedge" : p.edge == "hedge" ? "none" : "picket"; })).name = "Tab_edge";
                if (!plot.shop && plot.house != null)
                {
                    Button(_tabs, "Walls: next color", () => StreetChange("Walls painted.", d => { var p = P(d); p.wall = WallColours[(Array.IndexOf(WallColours, p.wall) + 1) % WallColours.Length]; })).name = "Tab_wall";
                    Button(_tabs, "Roof: next color", () => StreetChange("Roof changed.", d => { var p = P(d); p.roof = RoofColours[(Array.IndexOf(RoofColours, p.roof) + 1) % RoofColours.Length]; })).name = "Tab_roof";
                    Button(_tabs, "Front door: next color", () => StreetChange("Front door painted.", d =>
                    {
                        var p = P(d); string now = string.IsNullOrEmpty(p.door) ? HouseBuilder.DoorPaintFor(p.id, p.wall) : p.door;
                        p.door = HouseBuilder.DoorPaints[(Array.IndexOf(HouseBuilder.DoorPaints, now) + 1) % HouseBuilder.DoorPaints.Length];
                    })).name = "Tab_door";
                }
                if (plot.shop || plot.house == null)
                    Button(_tabs, plot.shop ? "Not the store any more" : "Make it the supermarket", () =>
                    {
                        if (!SPlot.shop && _street.plots.Any(x => x.shop)) { Say("There is a supermarket already: one is enough for a street."); return; }
                        StreetChange(SPlot.shop ? "The store is gone; the plot is empty." : "The supermarket stands here now.", d => { var p = P(d); p.shop = !p.shop; p.name = p.shop ? "The supermarket" : "Number " + (d.plots.IndexOf(p) + 1); });
                    }).name = "Tab_shop";
                Button(_tabs, "Remove the plot", () => StreetAskHouseOut(SPlot, true)).name = "Tab_remove";
            }
            else if (road != null)
            {
                string id = road.id;
                StreetDoc.Road R(StreetDoc d) => d.roads.First(x => x.id == id);
                Button(_tabs, $"Wider ({road.w:0.#} m)", () => StreetWidth(id, 0.5f)).name = "Tab_wider";
                Button(_tabs, "Narrower", () => StreetWidth(id, -0.5f)).name = "Tab_narrower";
                Button(_tabs, road.bulbA ? "First end: turning circle" : "First end: plain", () => StreetChange("Changed.", d => R(d).bulbA = !R(d).bulbA)).name = "Tab_bulbA";
                Button(_tabs, road.bulbB ? "Last end: turning circle" : "Last end: plain", () => StreetChange("Changed.", d => R(d).bulbB = !R(d).bulbB)).name = "Tab_bulbB";
                Button(_tabs, _sPt >= 0 && road.pts.Count > 2 ? "Take this point out" : "Take the road up", StreetRemoveChosen).name = "Tab_remove";
            }
            else if (prop != null)
            {
                Button(_tabs, "Turn it (R)", StreetTurnProp).name = "Tab_turn";
                Button(_tabs, "Take it away", StreetRemoveChosen).name = "Tab_remove";
            }
            else
            {
                int li = Mathf.Max(0, Array.FindIndex(LampStyles, l => l.id == _street.lamp));
                Button(_tabs, "Street lamps: " + LampStyles[li].name, () => StreetChange("The lamps along every road are " + LampStyles[(li + 1) % LampStyles.Length].name + " now.", d => d.lamp = LampStyles[(li + 1) % LampStyles.Length].id)).name = "Tab_lamps";
                Button(_tabs, $"Lamps closer ({_street.lampGap:0} m apart)", () => StreetChange("Lamps set closer.", d => d.lampGap = Mathf.Max(8f, d.lampGap - 3f))).name = "Tab_closer";
                Button(_tabs, "Lamps further apart", () => StreetChange("Lamps set further apart.", d => d.lampGap = Mathf.Min(40f, d.lampGap + 3f))).name = "Tab_further";
                Button(_tabs, _street.drains ? "Drains: in the gutters" : "Drains: none", () => StreetChange("Changed.", d => d.drains = !d.drains)).name = "Tab_drains";
            }
            foreach (Transform t in _tabs)
            {
                var label = t.GetComponentInChildren<Text>();
                if (label == null) continue;
                label.resizeTextForBestFit = true; label.resizeTextMinSize = 13; label.resizeTextMaxSize = 22;
                label.rectTransform.offsetMin = new Vector2(8, 0); label.rectTransform.offsetMax = new Vector2(-8, 0);
            }
        }

        void StreetWidth(string id, float by)
        {
            string before = _street.ToJson();
            var r = _street.roads.First(x => x.id == id);
            r.w = Mathf.Clamp(r.w + by, 3.5f, 9f);
            string no = _street.Problem(r);
            if (no != null) { _street = StreetDoc.FromJson(before); Say(no); return; }
            StreetCommit(before, $"The road is {r.w:0.#} m wide.");
        }

        int FillStreetTiles()
        {
            int n = 0;
            foreach (var tool in AllTools)
            {
                if (!Found(tool.name, tool.about, tool.id.Replace("_", " "))) continue;
                n++;
                var id = tool.id;
                var tile = new GameObject("Tool_" + id).AddComponent<Image>();
                tile.transform.SetParent(_tiles, false);
                tile.rectTransform.sizeDelta = new Vector2(190, 176);
                var size = tile.gameObject.AddComponent<LayoutElement>();
                size.preferredWidth = 190; size.preferredHeight = 176;
                tile.color = _sTool == id ? Together.UI.Look.Hot : Together.UI.Look.Tile;
                var label = new GameObject("Name").AddComponent<Text>();
                label.transform.SetParent(tile.transform, false);
                label.font = _font; label.fontSize = 21; label.color = Together.UI.Look.Bright; label.alignment = TextAnchor.UpperCenter;
                label.text = tool.name; label.raycastTarget = false;
                var lrt = label.rectTransform;
                lrt.anchorMin = new Vector2(0, 1); lrt.anchorMax = new Vector2(1, 1); lrt.pivot = new Vector2(0.5f, 1);
                lrt.sizeDelta = new Vector2(-14, 62); lrt.anchoredPosition = new Vector2(0, -10);
                var about = new GameObject("About").AddComponent<Text>();
                about.transform.SetParent(tile.transform, false);
                about.font = _font; about.fontSize = 14; about.color = Together.UI.Look.Ink; about.alignment = TextAnchor.LowerCenter;
                about.text = tool.about; about.raycastTarget = false;
                var art = about.rectTransform;
                art.anchorMin = new Vector2(0, 0); art.anchorMax = new Vector2(1, 0); art.pivot = new Vector2(0.5f, 0);
                art.sizeDelta = new Vector2(-14, 100); art.anchoredPosition = new Vector2(0, 8);
                tile.gameObject.AddComponent<UnityEngine.UI.Button>().onClick.AddListener(() =>
                {
                    _sTool = id; _sDraw = null; _tTurned = false; _tDrag = null; if (id != "move") { _sKind = null; _sSel = null; } _hDown = false; _hRect = false;
                    FillTabs();
                    float keep = _tiles.anchoredPosition.x;
                    FillTiles();
                    _tiles.anchoredPosition = new Vector2(keep, _tiles.anchoredPosition.y);
                });
            }
            return n;
        }
    }
}
