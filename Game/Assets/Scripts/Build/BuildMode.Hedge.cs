using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Together.Build
{
    /// <summary>
    /// The street editor's hedge tools. Hedges: drag along the half-metre grid to lay hedge (corners and junctions join by
    /// themselves), take it away by dragging over it, put an arch or a gate in a length of it, and choose its height.
    /// Hedge maze: mark a rectangle of free land and it fills with a maze that always has a way through; choose the path
    /// width, how twisty it is, where the way in and out are and whether there is a clearing in the middle; press again
    /// for a different one; every hedge of it can then be changed by hand, and the editor says when a change has closed
    /// the only way through.
    /// </summary>
    public partial class BuildMode
    {
        string _hMode = "draw";                          // draw, erase, arch, gate
        int _hHeight = 1;
        string _hBase; bool _hDown; Vector2Int _hCur; int _hAxis;
        readonly List<(int axis, int i, int j)> _hEdges = new List<(int, int, int)>();
        string _hMazeId, _hWarn;
        bool _hRect; Vector2 _hFrom; bool _hErased;
        HedgeDoc.Maze _mSet = new HedgeDoc.Maze { h = 2 };

        static readonly Color HedgeLow = new Color(0.55f, 0.82f, 0.45f, 0.95f), HedgeMid = new Color(0.3f, 0.66f, 0.35f, 0.95f), HedgeTall = new Color(0.1f, 0.42f, 0.25f, 0.95f);
        static readonly Color HedgeArch = new Color(1f, 0.7f, 0.2f, 0.95f), HedgeGate = new Color(0.62f, 0.4f, 0.22f, 0.95f);

        HedgeDoc.Maze SMaze => _street?.hedges.mazes.FirstOrDefault(x => x.id == _hMazeId);

        static string HeightLabel(int h) => $"{HedgeDoc.HeightNames[h]} ({HedgeDoc.Heights[h]:0.##} m)";

        // ------------------------------------------------------------------ the maps the editor checks

        /// <summary>Words about every maze whose way through is closed (null: all open).</summary>
        string HedgeWarning() => _street?.hedges.Warning();

        void HedgeCommit(string before, string said)
        {
            _hWarn = HedgeWarning();
            StreetCommit(before, _hWarn == null ? said : said + " Careful: " + _hWarn);
        }

        // ------------------------------------------------------------------ finding hedges under the pointer

        bool EdgeNear(Vector2 q, float reach, out int axis, out int ei, out int ej)
        {
            axis = 0; ei = ej = 0; float best = reach; bool found = false;
            var n = HedgeDoc.Node(q);
            for (int di = -1; di <= 1; di++)
                for (int dj = -1; dj <= 1; dj++)
                    for (int ax = 0; ax < 2; ax++)
                    {
                        int i = n.x + di, j = n.y + dj;
                        if (!_street.hedges.Has(ax, i, j)) continue;
                        var a = HedgeDoc.Pos(i, j); var b = HedgeDoc.Pos(ax == 0 ? i + 1 : i, ax == 1 ? j + 1 : j);
                        var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude);
                        float d = Vector2.Distance(q, a + ab * t);
                        if (d < best) { best = d; axis = ax; ei = i; ej = j; found = true; }
                    }
            return found;
        }

        bool Junction(int i, int j, int axis)
        {
            var h = _street.hedges;
            return axis == 0 ? (h.Leaving(i, j, 1, out _) || h.Leaving(i, j, 3, out _)) : (h.Leaving(i, j, 0, out _) || h.Leaving(i, j, 2, out _));
        }

        /// <summary>The length of one kind of hedge round an edge, between junctions: first and last+1 unit along its axis.</summary>
        (int s0, int s1, int at, int line) SpanAt(int axis, int i, int j)
        {
            var h = _street.hedges;
            h.TryGet(axis, i, j, out var e);
            int at = axis == 0 ? i : j, line = axis == 0 ? j : i;
            bool Same(int k) => axis == 0 ? h.TryGet(0, k, line, out var f) && f.kind == e.kind : h.TryGet(1, line, k, out var f2) && f2.kind == e.kind;
            bool Stop(int k) => axis == 0 ? Junction(k, line, 0) : Junction(line, k, 1);
            int s0 = at, s1 = at + 1;
            while (Same(s0 - 1) && !Stop(s0)) s0--;
            while (Same(s1) && !Stop(s1)) s1++;
            return (s0, s1, at, line);
        }

        /// <summary>The units an arch or gate would take (or give back): the whole stretch if short, four units about the pointer if long.</summary>
        bool OpeningAt(Vector2 m, out int axis, out int line, out int a0, out int a1, out byte kind)
        {
            axis = line = a0 = a1 = 0; kind = 0;
            if (!EdgeNear(m, 0.5f, out axis, out int i, out int j)) return false;
            var (s0, s1, at, ln) = SpanAt(axis, i, j);
            _street.hedges.TryGet(axis, i, j, out var e);
            kind = e.kind; line = ln;
            if (e.kind != HedgeDoc.KHedge || s1 - s0 <= 6) { a0 = s0; a1 = s1; return true; }
            a0 = Mathf.Clamp(at - 2, s0, s1 - 4); a1 = a0 + 4;
            return true;
        }

        // ------------------------------------------------------------------ every frame, in the hedge tools

        void HedgeTool(Keyboard kb, Mouse mouse, Vector2 m, bool press, bool shift, ref string tip)
        {
            var h = _street.hedges;
            if (_sTool == "maze") { MazeTool(kb, mouse, m, press, ref tip); HedgeOverlay(m); return; }
            var node = HedgeDoc.Node(m);
            bool down = mouse.leftButton.isPressed;
            if (_hDown && kb.escapeKey.wasPressedThisFrame) { _street = StreetDoc.FromJson(_hBase); _hDown = false; _hEdges.Clear(); Say("Given up."); }
            if (_hMode == "draw")
            {
                if (press) { _hDown = true; _hBase = _street.ToJson(); _hCur = node; _hStart = node; _hEdges.Clear(); _hAxis = -1; }
                if (_hDown && down) HedgeWalk(node, shift);
                tip = "Drag along the grid to lay hedge; corners and junctions join by themselves. Shift keeps it straight. Draw over hedge to change its height. Esc gives up.";
                if (!_hDown) PDot(HedgeDoc.Pos(node.x, node.y), 12, PHot);
                if (_hDown && !down) HedgeLay();
            }
            else if (_hMode == "erase")
            {
                if (press) { _hDown = true; _hBase = _street.ToJson(); _hErased = false; _hFrom = m; }
                tip = "Drag over hedge to take it away. Ctrl+Z brings it back.";
                if (_hDown && down) { HedgeBrush(_hFrom, m); _hFrom = m; }
                PDot(m, 14, PBad);
                if (_hDown && !down)
                {
                    _hDown = false;
                    if (_hErased) HedgeCommit(_hBase, "Hedge taken away.");
                    else _street = StreetDoc.FromJson(_hBase);
                }
            }
            else
            {
                bool gate = _hMode == "gate";
                tip = gate ? "Click a length of hedge to put a gate in it (click it again to close the gap). It needs 1.5 m of hedge between junctions." : "Click a length of hedge to cut an arch through it (click it again to close it). It needs 1.5 m of hedge between junctions.";
                if (OpeningAt(m, out int axis, out int line, out int a0, out int a1, out byte kind))
                {
                    var pa = axis == 0 ? HedgeDoc.Pos(a0, line) : HedgeDoc.Pos(line, a0); var pb = axis == 0 ? HedgeDoc.Pos(a1, line) : HedgeDoc.Pos(line, a1);
                    bool ok = a1 - a0 >= 3;
                    PSeg(pa, pb, 9, ok ? PHot : PBad);
                    if (!ok) tip = "Too short for an opening: it needs 1.5 m of hedge between junctions.";
                    if (press)
                    {
                        if (!ok) Say("That length of hedge is too short for an opening.");
                        else
                        {
                            byte want = (byte)(gate ? HedgeDoc.KGate : HedgeDoc.KArch);
                            byte now = kind == want ? (byte)HedgeDoc.KHedge : want;
                            string before = _street.ToJson();
                            for (int k = a0; k < a1; k++)
                            {
                                int i = axis == 0 ? k : line, j = axis == 0 ? line : k;
                                if (h.TryGet(axis, i, j, out var e)) { e.kind = now; h.Set(axis, i, j, e); }
                            }
                            HedgeCommit(before, now == HedgeDoc.KHedge ? "Closed up again." : gate ? "A gate put in. Walk through it." : "An arch cut through the hedge. Walk through it.");
                        }
                    }
                }
            }
            HedgeOverlay(m);
            if (_hWarn != null) tip += "\n" + _hWarn;
        }

        /// <summary>Follows the pointer along the grid lines from the stroke's last node, laying a unit edge at a time.</summary>
        void HedgeWalk(Vector2Int target, bool straight)
        {
            // (a straight stroke goes along whichever way the pointer has gone further from where it began)
            if (straight) target = Mathf.Abs(target.x - _hStart.x) >= Mathf.Abs(target.y - _hStart.y) ? new Vector2Int(target.x, _hStart.y) : new Vector2Int(_hStart.x, target.y);
            int guard = 0;
            while (_hCur != target && guard++ < 600)
            {
                int dx = target.x - _hCur.x, dy = target.y - _hCur.y;
                bool horiz = Mathf.Abs(dx) > Mathf.Abs(dy) || (Mathf.Abs(dx) == Mathf.Abs(dy) && _hAxis != 0);
                if (dx == 0) horiz = false; else if (dy == 0) horiz = true;
                var next = _hCur + (horiz ? new Vector2Int(dx > 0 ? 1 : -1, 0) : new Vector2Int(0, dy > 0 ? 1 : -1));
                var e = (axis: horiz ? 0 : 1, i: Mathf.Min(_hCur.x, next.x), j: Mathf.Min(_hCur.y, next.y));
                if (_hEdges.Count > 0 && _hEdges[_hEdges.Count - 1] == e) _hEdges.RemoveAt(_hEdges.Count - 1);      // (back over the last piece: take it back)
                else if (!_hEdges.Contains(e)) _hEdges.Add(e);
                _hCur = next; _hAxis = horiz ? 0 : 1;
            }
            // the stroke, as it will be
            foreach (var e in _hEdges)
            {
                var a = HedgeDoc.Pos(e.i, e.j); var b = HedgeDoc.Pos(e.axis == 0 ? e.i + 1 : e.i, e.axis == 1 ? e.j + 1 : e.j);
                bool bad = HedgeDoc.ProblemEdge(_street, e.axis, e.i, e.j) != null;
                PSeg(a, b, 8, bad ? PBad : HeightColour(_hHeight));
            }
            if (_hEdges.Count > 0) PLabel(HedgeDoc.Pos(_hCur.x, _hCur.y).x, HedgeDoc.Pos(_hCur.x, _hCur.y).y + 1.5f * _sOrtho / 38f, $"{_hEdges.Count * HedgeDoc.Unit:0.#} m", 15, PInk);
        }
        Vector2Int _hStart;

        static Color HeightColour(int h) => h == 0 ? HedgeLow : h == 1 ? HedgeMid : HedgeTall;

        void HedgeLay()
        {
            _hDown = false;
            if (_hEdges.Count == 0) return;
            var h = _street.hedges; int laid = 0; string why = null;
            foreach (var e in _hEdges)
            {
                string no = HedgeDoc.ProblemEdge(_street, e.axis, e.i, e.j);
                if (no != null) { why = no; continue; }
                var edge = new HedgeDoc.Edge { h = (byte)_hHeight, kind = HedgeDoc.KHedge };
                if (!h.TryGet(e.axis, e.i, e.j, out var was) || was.h != edge.h || was.kind != edge.kind) laid++;
                h.Set(e.axis, e.i, e.j, edge);
            }
            _hEdges.Clear();
            if (laid == 0) { _street = StreetDoc.FromJson(_hBase); if (why != null) Say(why); return; }
            HedgeCommit(_hBase, $"{HedgeDoc.HeightNames[_hHeight]} hedge laid, {laid * HedgeDoc.Unit:0.#} m" + (why != null ? $" (some of it refused: {why})" : "") + ". Drag again for more.");
        }

        /// <summary>Takes away every length of hedge the pointer passes close to, from one place to the next.</summary>
        void HedgeBrush(Vector2 from, Vector2 to)
        {
            var h = _street.hedges;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) / 0.15f));
            for (int s = 0; s <= steps; s++)
            {
                var q = Vector2.Lerp(from, to, s / (float)steps);
                var n = HedgeDoc.Node(q);
                for (int di = -1; di <= 1; di++)
                    for (int dj = -1; dj <= 1; dj++)
                        for (int ax = 0; ax < 2; ax++)
                        {
                            int i = n.x + di, j = n.y + dj;
                            if (!h.Has(ax, i, j)) continue;
                            var a = HedgeDoc.Pos(i, j); var b = HedgeDoc.Pos(ax == 0 ? i + 1 : i, ax == 1 ? j + 1 : j);
                            var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude);
                            if (Vector2.Distance(q, a + ab * t) < 0.32f) { h.Remove(ax, i, j); _hErased = true; }
                        }
            }
        }

        // ------------------------------------------------------------------ the picture over the map

        bool OnScreen(Vector2 p)
        {
            var s = PScreen(p.x, p.y);
            return s.x > -60 && s.x < Screen.width + 60 && s.y > -60 && s.y < Screen.height + 60;
        }

        void HedgeOverlay(Vector2 m)
        {
            var h = _street.hedges;
            var runs = h.Runs();
            bool all = runs.Count <= 160;
            foreach (var r in runs)
            {
                var a = HedgeDoc.Pos(r.i, r.j); var b = HedgeDoc.Pos(r.EndI, r.EndJ);
                if (r.kind != HedgeDoc.KHedge) { PSeg(a, b, 7, r.kind == HedgeDoc.KArch ? HedgeArch : HedgeGate); continue; }
                if (!all && Vector2.Distance(m, (a + b) / 2) > 14f + (b - a).magnitude / 2) continue;
                if (!OnScreen(a) && !OnScreen(b)) continue;
                PSeg(a, b, 3, HeightColour(r.h));
            }
            foreach (var mz in h.mazes)
            {
                bool sel = mz.id == _hMazeId, shut = !h.Solvable(mz);
                POutline(mz.Rect, sel ? 4 : 2, shut ? PBad : sel ? PHot : new Color(0.2f, 0.5f, 0.3f, 0.8f));
                if (shut) PLabel((mz.Rect.x0 + mz.Rect.x1) / 2, (mz.Rect.y0 + mz.Rect.y1) / 2, mz.name + ": no way through", 18, PBad);
                else if (sel || mz.Contains(m))
                {
                    var (ea, eb) = HedgeMaze.Gap(mz, mz.entSide, mz.entAt); var (xa, xb) = HedgeMaze.Gap(mz, mz.exitSide, mz.exitAt);
                    var e = (HedgeDoc.Pos(ea.x, ea.y) + HedgeDoc.Pos(eb.x, eb.y)) / 2; var x = (HedgeDoc.Pos(xa.x, xa.y) + HedgeDoc.Pos(xb.x, xb.y)) / 2;
                    PLabel(e.x, e.y, "in", 16, PInk); PLabel(x.x, x.y, "out", 16, PInk);
                    PLabel((mz.Rect.x0 + mz.Rect.x1) / 2, mz.Rect.y1 + 1.3f * _sOrtho / 38f, $"{mz.name}: {mz.nx} × {mz.ny} cells, paths {mz.PathWidth:0.#} m", 14, PInk);
                }
            }
        }

        // ------------------------------------------------------------------ the maze tool

        void MazeTool(Keyboard kb, Mouse mouse, Vector2 m, bool press, ref string tip)
        {
            tip = "Drag out a rectangle of free land: it fills with a maze. Click a maze to choose it, then change how it is made in the panel (or \"Another maze\" for a different one). Hedges can be changed by hand with the Hedges tool.";
            bool down = mouse.leftButton.isPressed;
            if (_hRect && kb.escapeKey.wasPressedThisFrame) { _hRect = false; Say("Given up."); return; }
            if (press)
            {
                var hit = _street.hedges.mazes.FirstOrDefault(x => x.Contains(m));
                if (hit != null) { _hMazeId = hit.id; _hWarn = HedgeWarning(); FillTabs(); }
                else { _hRect = true; _hFrom = Half(m); _hMazeId = null; FillTabs(); }
            }
            if (!_hRect) return;
            var b = Half(m);
            var r = new PlanDoc.Rect4(Mathf.Min(_hFrom.x, b.x), Mathf.Min(_hFrom.y, b.y), Mathf.Max(_hFrom.x, b.x), Mathf.Max(_hFrom.y, b.y));
            var fit = HedgeMaze.Fit(r, _mSet.pitch, _mSet);
            string no = HedgeMaze.Problem(_street, fit);
            var shown = new PlanDoc.Rect4(r.x0, r.y0, Mathf.Max(r.x1, fit.Rect.x1), Mathf.Max(r.y1, fit.Rect.y1));
            PRect(fit.Rect.x0, fit.Rect.y0, fit.Rect.x1, fit.Rect.y1, no != null ? new Color(1f, 0.25f, 0.3f, 0.2f) : new Color(0.3f, 0.7f, 0.4f, 0.22f));
            POutline(shown, 3, no != null ? PBad : PHot);
            PLabel((r.x0 + r.x1) / 2, (r.y0 + r.y1) / 2, $"{fit.nx} × {fit.ny} cells\n{fit.Rect.x1 - fit.Rect.x0:0.#} × {fit.Rect.y1 - fit.Rect.y0:0.#} m", 16, PInk);
            tip = no ?? "Let go to fill it with a maze.";
            if (down) return;
            _hRect = false;
            if (no != null) { Say(no); return; }
            MazeCreate(fit);
        }

        void MazeCreate(HedgeDoc.Maze fit)
        {
            string before = _street.ToJson();
            fit.id = "maze" + _street.hedges.nextMaze; fit.name = "Maze " + _street.hedges.nextMaze; _street.hedges.nextMaze++;
            fit.seed = UnityEngine.Random.Range(1, 1000000);
            _street.hedges.mazes.Add(fit);
            HedgeMaze.Make(_street, fit);
            _hMazeId = fit.id;
            float way = HedgeMaze.WayLength(_street.hedges, fit);
            HedgeCommit(before, $"{fit.name}: {fit.nx} × {fit.ny} cells with paths {fit.PathWidth:0.#} m wide; the way through is about {way:0} m. Choose \"Another maze\" for a different one.");
        }

        void MazeChange(string said, Action<HedgeDoc.Maze> change, bool reseed = false)
        {
            var mz = SMaze;
            if (mz == null) { change(_mSet); _hWarn = null; FillTabs(); return; }
            string before = _street.ToJson();
            var old = mz.Copy();
            change(mz);
            if (reseed) mz.seed = UnityEngine.Random.Range(1, 1000000);
            var fit = HedgeMaze.Fit(old.Rect, mz.pitch, mz);
            mz.nx = fit.nx; mz.ny = fit.ny; mz.pitch = fit.pitch;
            HedgeMaze.Wipe(_street.hedges, old);
            string no = HedgeMaze.Problem(_street, mz);
            if (no != null) { _street = StreetDoc.FromJson(before); Say(no); FillTabs(); return; }
            HedgeMaze.Make(_street, mz);
            HedgeCommit(before, said + " (Changes you made to its hedges by hand are gone: Ctrl+Z brings them back.)");
        }

        void MazeTakeAway()
        {
            var mz = SMaze; if (mz == null) return;
            string before = _street.ToJson();
            HedgeMaze.Wipe(_street.hedges, mz);
            if (mz.prop != null) _street.props.RemoveAll(p => p.id == mz.prop);
            _street.hedges.mazes.Remove(mz);
            string name = mz.name; _hMazeId = null;
            HedgeCommit(before, name + " is gone. Ctrl+Z brings it back.");
        }

        // ------------------------------------------------------------------ for tests (the mouse can't be used): the tool, through its own methods

        /// <summary>For tests: build mode on, in the street map, with a hedge tool chosen. False if build mode would not start.</summary>
        public bool TestHedgeStart(string tool, string mode = "draw", int height = 1)
        {
            if (!_active) Toggle();
            if (!_active) return false;
            SetMode("street");
            _sTool = tool; _hMode = mode; _hHeight = height; _hDown = false; _hRect = false; _hMazeId = null;
            FillTabs(); FillTiles();
            return true;
        }

        public StreetDoc TestStreet => _street;
        public int TestUndoCount => _sUndo.Count;
        public string TestWarning => _hWarn;
        public int TestTabCount => _tabs != null ? _tabs.childCount : 0;
        public string TestHedgeMode { set { _hMode = value; } }
        public string TestMazeId => _hMazeId;
        public HedgeDoc.Maze TestMazeTemplate => _mSet;

        /// <summary>For tests: press at a place (lattice node nearest to it) to start a stroke.</summary>
        public void TestDragStart(Vector2 at)
        {
            var node = HedgeDoc.Node(at);
            _hDown = true; _hBase = _street.ToJson(); _hCur = node; _hStart = node; _hEdges.Clear(); _hAxis = -1;
        }
        public void TestDragMove(Vector2 at) { _pUsed = 0; _tUsed = 0; HedgeWalk(HedgeDoc.Node(at), false); PEnd(); }
        public int TestStrokeLength => _hEdges.Count;
        public void TestDragEnd() { HedgeLay(); }

        /// <summary>For tests: drag the erasing brush from one place to another and let go.</summary>
        public void TestErase(Vector2 from, Vector2 to)
        {
            _hBase = _street.ToJson(); _hErased = false;
            HedgeBrush(from, to);
            if (_hErased) HedgeCommit(_hBase, "Hedge taken away."); else _street = StreetDoc.FromJson(_hBase);
        }

        /// <summary>For tests: click with the arch or gate tool.</summary>
        public bool TestOpening(Vector2 at, string mode)
        {
            _hMode = mode;
            if (!OpeningAt(at, out int axis, out int line, out int a0, out int a1, out byte kind) || a1 - a0 < 3) return false;
            byte want = (byte)(mode == "gate" ? HedgeDoc.KGate : HedgeDoc.KArch);
            byte now = kind == want ? (byte)HedgeDoc.KHedge : want;
            string before = _street.ToJson();
            for (int k = a0; k < a1; k++)
            {
                int i = axis == 0 ? k : line, j = axis == 0 ? line : k;
                if (_street.hedges.TryGet(axis, i, j, out var e)) { e.kind = now; _street.hedges.Set(axis, i, j, e); }
            }
            HedgeCommit(before, "Opening.");
            return true;
        }

        /// <summary>For tests: drag out a maze rectangle and let go (what MazeTool does). Returns the maze or null.</summary>
        public HedgeDoc.Maze TestMazeRect(Vector2 a, Vector2 b)
        {
            var fa = Half(a); var fb = Half(b);
            var r = new PlanDoc.Rect4(Mathf.Min(fa.x, fb.x), Mathf.Min(fa.y, fb.y), Mathf.Max(fa.x, fb.x), Mathf.Max(fa.y, fb.y));
            var fit = HedgeMaze.Fit(r, _mSet.pitch, _mSet);
            string no = HedgeMaze.Problem(_street, fit);
            if (no != null) { Say(no); return null; }
            MazeCreate(fit);
            return SMaze;
        }

        public void TestMazeChange(string what)
        {
            switch (what)
            {
                case "again": MazeChange("A different maze.", x => { }, true); break;
                case "width": MazeChange("Paths changed.", x => x.pitch = HedgeMaze.Pitches[(Array.IndexOf(HedgeMaze.Pitches, x.pitch) + 1) % 3]); break;
                case "twist": MazeChange("Turns changed.", x => x.twist = (x.twist + 1) % 3, true); break;
                case "in": MazeChange("The way in has moved.", x => { int k = (x.entSide * 3 + x.entAt + 1) % 12; x.entSide = k / 3; x.entAt = k % 3; }); break;
                case "clearing": MazeChange("Clearing.", x => x.clearing = !x.clearing); break;
                case "remove": MazeTakeAway(); break;
            }
        }

        public bool TestUndo(bool redo) => StreetUndo(redo);
        public void TestLeave() { if (_active) Toggle(); }

        // ------------------------------------------------------------------ the panel

        void FillHedgeTabs()
        {
            _hWarn = HedgeWarning();
            if (_sTool == "hedge")
            {
                void Mode(string id, string label)
                {
                    var b = Button(_tabs, (_hMode == id ? "● " : "") + label, () => { _hMode = id; _hDown = false; FillTabs(); });
                    b.name = "Tab_hedge_" + id;
                    if (_hMode == id) b.GetComponent<Image>().color = new Color(0.62f, 0.18f, 0.5f, 0.95f);
                }
                Mode("draw", "Lay hedge"); Mode("erase", "Take hedge away"); Mode("arch", "Arch"); Mode("gate", "Gate");
                Button(_tabs, "Height: " + HeightLabel(_hHeight), () => { _hHeight = (_hHeight + 1) % 3; FillTabs(); }).name = "Tab_hedge_height";
                return;
            }
            var mz = SMaze;
            var t = mz ?? _mSet;
            Button(_tabs, $"Paths: {t.pitch * HedgeDoc.Unit - HedgeDoc.Thick:0.#} m wide", () => MazeChange("Paths changed.", x => x.pitch = HedgeMaze.Pitches[(Array.IndexOf(HedgeMaze.Pitches, x.pitch) + 1) % 3])).name = "Tab_maze_width";
            Button(_tabs, "Turns: " + HedgeMaze.TwistNames[t.twist], () => MazeChange("Made " + HedgeMaze.TwistNames[(t.twist + 1) % 3] + ".", x => x.twist = (x.twist + 1) % 3, true)).name = "Tab_maze_twist";
            Button(_tabs, $"Way in: {HedgeMaze.SideNames[t.entSide]}, {HedgeMaze.AtName(t.entSide, t.entAt)}", () => MazeChange("The way in has moved.", x => { int k = (x.entSide * 3 + x.entAt + 1) % 12; x.entSide = k / 3; x.entAt = k % 3; })).name = "Tab_maze_in";
            Button(_tabs, $"Way out: {HedgeMaze.SideNames[t.exitSide]}, {HedgeMaze.AtName(t.exitSide, t.exitAt)}", () => MazeChange("The way out has moved.", x => { int k = (x.exitSide * 3 + x.exitAt + 1) % 12; x.exitSide = k / 3; x.exitAt = k % 3; })).name = "Tab_maze_out";
            Button(_tabs, "Clearing in the middle: " + (t.clearing ? "yes" : "no"), () => MazeChange(t.clearing ? "No clearing." : "A clearing with a bench in the middle.", x => x.clearing = !x.clearing)).name = "Tab_maze_clearing";
            Button(_tabs, "Height: " + HeightLabel(t.h), () => MazeChange("Hedges re-trimmed.", x => x.h = (x.h + 1) % 3)).name = "Tab_maze_height";
            if (mz != null)
            {
                Button(_tabs, "Another maze", () => MazeChange("A different maze.", x => { }, true)).name = "Tab_maze_again";
                Button(_tabs, "Take the maze away", MazeTakeAway).name = "Tab_maze_remove";
            }
        }
    }
}
