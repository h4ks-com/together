using System;
using System.Collections.Generic;
using System.Linq;
using Together.Town;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Build
{
    /// <summary>
    /// The street map carried on over the whole island: choose, drag, turn, restyle, copy and take away any building or
    /// thing in the town, put up new ones, lay paving. Undo is the same Ctrl+Z as for the street.
    /// </summary>
    public partial class BuildMode
    {
        static readonly (string id, string name, string about)[] TownTools =
        {
            ("tb:old", "Old town house", "Click to build a steep-roofed old town house. R turns it; choose it for its size, storeys and colours."),
            ("tb:canal", "Canal house", "Click to build a tall, narrow canal house with a stepped gable."),
            ("tb:deco", "Beach hotel", "Click to build a pastel hotel like those on the beach."),
            ("tb:port", "Warehouse", "Click to build a harbour warehouse."),
            ("tb:church", "Church", "Click to build a church with a clock tower and bells. It needs a lot of room; R turns it."),
            ("tb:tall", "Tower", "Click to build a tower; choose it to make it taller."),
            ("pave:Flag", "Flagstones", "Drag to lay a path or a square of flagstones. The panel sets how wide."),
            ("pave:Cobble", "Cobbles", "Drag to lay cobbles."),
            ("pave:Sand", "Sand", "Drag to lay sand."),
            ("pave:Grass", "Back to grass", "Drag to take paving up: grass grows there."),
            ("city_palm_a", "Coconut palm", "Click to plant a tall palm."), ("city_palm_b", "Fan palm", "Click to plant a fan palm."), ("city_pine", "Umbrella pine", "Click to plant an umbrella pine."), ("city_cypress", "Cypress", "Click to plant a cypress."),
            ("city_lamp_prom", "Promenade lamp", "Click to stand a two-armed promenade lamp."), ("city_lamp_old", "Old town lantern", "Click to stand an old lantern."),
            ("city_bench_prom", "Promenade bench", "Click to stand a bench. R turns it."), ("city_planter", "Stone planter", "Click to stand a planter of flowers."), ("city_railing", "Balustrade", "Click to stand three metres of balustrade. R turns it."),
            ("city_fountain", "Fountain", "Click to stand a tiered fountain."), ("city_statue", "Statue", "Click to stand the lantern bearer."), ("city_kiosk", "Kiosk", "Click to stand a round kiosk."), ("city_stall", "Market stall", "Click to stand a market stall."),
            ("city_cafe_set", "Café table", "Click to stand a café table with a parasol."), ("city_parasol_beach", "Beach parasol", "Click to stand a parasol with two loungers."), ("city_lifeguard", "Lifeguard hut", "Click to stand a lifeguard's hut."),
            ("city_crates", "Harbour crates", "Click to stand a stack of crates."), ("city_bollard", "Bollard", "Click to stand a mooring bollard."), ("city_crane", "Harbour crane", "Click to stand a crane."), ("city_tram_stop", "Shelter", "Click to stand a shelter with seats."),
            ("city_landing", "Boat landing", "Click on the water to stand a wooden landing."), ("city_footbridge_span", "Footbridge", "Click on the water to lay six metres of footbridge; lay them end to end."), ("city_bridge_arch", "Stone bridge", "Click on a canal to build a stone arch over it. R turns it."),
        };
        static (string id, string name, string about)[] _allTools;
        static (string id, string name, string about)[] AllTools => _allTools ??= StreetTools.Concat(TownTools).ToArray();
        static string ThingName(string kind) { foreach (var t in AllTools) if (t.id == kind) return t.name; return kind == "city_ferris" ? "Big wheel" : kind == "city_lighthouse" ? "Lighthouse" : kind.Replace("city_", "").Replace("street_", "").Replace("_", " "); }
        static readonly string[] StyleNames = { "old town house", "hotel", "canal house", "warehouse", "tower", "church" };
        static readonly (string name, Vector2 at, float ortho)[] Sights = { ("The whole island", new Vector2(-600, 1030), 1650), ("My street", new Vector2(13, -10), 38), ("The canals", new Vector2(-120, 1036), 120), ("The beach", new Vector2(150, 1640), 160), ("The towers", new Vector2(-1060, 1200), 170), ("The old town", new Vector2(-1150, 1850), 150), ("The harbour", new Vector2(-860, 250), 170) };

        string _tDrag; TownPlan.Building _tb, _tWas; TownPlan.Prop _tp, _tpWas; Vector2 _tGrab, _tAt; bool _tMoved; string _tNo; float _tAng, _tWide = 6; bool _tTurned; TownPlan.Building _tCopy;

        static TownPlan TPlan => Town.Town.Ready ? Town.Town.One.Plan : null;
        TownPlan.Building TB => _sKind == "tb" ? TPlan?.buildings.Find(b => b.id == _sSel) : null;
        TownPlan.Prop TP => _sKind == "tp" ? TPlan?.props.Find(p => p.id == _sSel) : null;

        bool TownCommit(TownEdits.Doc to, string said)
        {
            var before = TownEdits.Now; if (!TownEdits.MayI) { Say("Only the host can change the island."); return false; }
            _sUndo.Add(new StreetStep { json = _street.ToJson(), town = before }); if (_sUndo.Count > 100) _sUndo.RemoveAt(0); _sRedo.Clear();
            if (!TownEdits.Commit(to)) { _sUndo.RemoveAt(_sUndo.Count - 1); Say("The island isn't up yet."); return false; }
            Say(said); FillTabs(); return true;
        }

        void TBox(TownPlan.Building b, float px, Color c, bool fill = false)
        {
            Vector2 s = b.Side * b.W / 2, o = b.Out * b.D / 2, m = b.Centre; var q = new[] { m + s + o, m - s + o, m - s - o, m + s - o };
            if (fill) PSeg(m - s, m + s, b.D / MetresPerPixel, new Color(c.r, c.g, c.b, 0.25f));
            for (int i = 0; i < 4; i++) PSeg(q[i], q[(i + 1) % 4], px, c); PSeg(m + o, m + o * 1.35f, px + 1, c); PDot(m + o * 1.35f, 8, c);      // (a knob on its front)
        }
        static float Paved(Vector2 p) { var l = Town.Town.One.Land; var s = TownLand.MapScale; int x = Mathf.FloorToInt((p.x - TownPlan.X0) / s.x), y = Mathf.FloorToInt((p.y - TownPlan.Y0) / s.y); if (x < 0 || y < 0 || x >= TownLand.MW || y >= TownLand.MH) return 0; var c = l.map[y * TownLand.MW + x]; return Mathf.Max(c.r, Mathf.Max(c.g, c.b)) / 255f; }
        // its front to the paving, until it is turned by hand
        void TFace(TownPlan.Building b) { if (_tTurned) return; float best = 0.5f; int at = -1; for (int k = 0; k < 4; k++) { b.ang = k * 90; float v = Paved(b.Centre + b.Out * (b.D / 2 + 2.5f)); if (v > best + 0.05f) { best = v; at = k; } } b.ang = at >= 0 ? at * 90 : _tAng; _tAng = b.ang; }

        /// <summary>The mouse over the town (or a town tool in hand). True: it was ours to deal with.</summary>
        bool TownUpdate(Keyboard kb, Mouse mouse, Vector2 m, bool press, bool shift, float grab, ref string tip)
        {
            var plan = TPlan; if (plan == null || _sDrag != null || _sDraw != null) return false;
            if (_sOrtho > 60) foreach (var pl in plan.places) if (!pl.name.StartsWith("the long") || _sOrtho < 700) PLabel(pl.at.x, pl.at.y, pl.name, _sOrtho > 500 ? 13 : 15, PInk);
            bool thing = _sTool.StartsWith("city_") || (_sTool.StartsWith("street_") && !TownPlan.Ours(m)), build = _sTool.StartsWith("tb:") || _sTool == "tcopy", pave = _sTool.StartsWith("pave:");
            var sb = TB; var sp = TP; if (sb != null && _tDrag == null) TBox(sb, 4, PHot); if (sp != null && _tDrag == null) { PDot(sp.P, 16, PHot); }
            float turn = shift ? 15 : 90;
            if (_tDrag != null) { TownDrag(kb, mouse, m, turn, ref tip); return true; }
            if (kb.escapeKey.wasPressedThisFrame && (build || thing || pave)) { _sTool = "move"; _tTurned = false; FillTabs(); FillTiles(); return true; }
            if (build)
            {
                var g = _sTool == "tcopy" && _tCopy != null ? _tCopy.Copy() : Fresh((TownPlan.Style)Enum.Parse(typeof(TownPlan.Style), _sTool == "tcopy" ? "old" : _sTool.Substring(3))); g.id = "ghost"; g.x = Half(m.x); g.y = Half(m.y); if (kb.rKey.wasPressedThisFrame) { _tAng = (_tAng + turn) % 360; _tTurned = true; } g.ang = _tAng; TFace(g);
                string no = TownPlan.Ours(m) ? "That belongs to the street: use a plot of land there." : plan.Problem(g); TBox(g, 3, no != null ? PBad : PHot, true); tip = no ?? AllTools.FirstOrDefault(t => t.id == _sTool).about ?? "Click to build a copy here. R turns it; Esc stops.";
                if (press) { if (no != null) { Say(no); return true; } g.id = TownEdits.NewId(); g.seed = UnityEngine.Random.Range(0, 10000); if (_sTool != "tcopy") { g.wall = UnityEngine.Random.Range(0, 64); g.accent = UnityEngine.Random.Range(0, 64); } if (TownCommit(TownEdits.With(g.id, g), "Built. Click again for another; Choose and move to change it.")) { _sKind = "tb"; _sSel = g.id; FillTabs(); } }
                return true;
            }
            if (pave)
            {
                PRing(m, _tWide / 2, 2, PHot); tip = AllTools.First(t => t.id == _sTool).about + $" It is {_tWide:0} m wide."; if (TownPlan.Ours(m)) { tip = "The street has its own paving."; return true; }
                if (press) { _tDrag = "pave"; _tGrab = m; _tMoved = false; } return true;
            }
            if (thing)
            {
                if (kb.rKey.wasPressedThisFrame) { _tAng = (_tAng + (shift ? 15 : 45)) % 360; _tTurned = true; } var q = Thing(_sTool, m); string no = plan.Problem(q); PDot(q.P, 12, no != null ? PBad : PHot); PSeg(q.P, q.P + new Vector2(Mathf.Cos(q.rot * Mathf.Deg2Rad), Mathf.Sin(q.rot * Mathf.Deg2Rad)) * 2.2f, 3, no != null ? PBad : PHot); if (no != null) tip = no;
                if (press) { if (no != null) { Say(no); return true; } if (TownCommit(TownEdits.With(q.id, q), ThingName(q.kind) + " placed. Click again for another; Choose and move to shift it.")) { _sKind = "tp"; _sSel = q.id; FillTabs(); } }
                return true;
            }
            if (_sTool != "move") return false;
            if (_sKind == "tb" || _sKind == "tp")
            {
                if (kb.deleteKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) { TownRemove(); return true; }
                if (kb.rKey.wasPressedThisFrame) { TownTurn(sb != null ? turn : shift ? 15 : 45); return true; }
            }
            if (TownPlan.Ours(m)) return false;
            TownPlan.Prop hp = null; float bd = Mathf.Max(0.9f, grab); foreach (var p in plan.props) { float d = Mathf.Abs(p.x - m.x) + Mathf.Abs(p.y - m.y); if (d < bd * 1.5f && (p.P - m).magnitude < bd) { bd = (p.P - m).magnitude; hp = p; } }
            var hb = hp == null ? plan.At(m) : null;
            if (hb != null) { if (hb.id != _sSel) TBox(hb, 3, new Color(1f, 0.6f, 0.85f)); tip = $"A {StyleNames[(int)hb.style]}, {hb.floors} {(hb.floors == 1 ? "storey" : "storeys")}: click to choose it, drag to move it."; }
            else if (hp != null) { if (hp.id != _sSel) PDot(hp.P, 12, new Color(1f, 0.6f, 0.85f)); tip = ThingName(hp.kind) + ": click to choose it, drag to move it."; }
            if (!press) return true;
            _sPt = -1; _tMoved = false; _tNo = null; _tTurned = false; _tGrab = m;
            if (hp != null) { _sKind = "tp"; _sSel = hp.id; _tpWas = hp; _tp = hp.Copy(); _tDrag = "thing"; } else if (hb != null) { _sKind = "tb"; _sSel = hb.id; _tWas = hb; _tb = hb.Copy(); _tDrag = "house"; } else { _sKind = null; _sSel = null; }
            FillTabs(); return true;
        }

        TownPlan.Prop Thing(string kind, Vector2 at) { bool w = TownPlan.OnWater(kind); float g = kind == "city_footbridge_span" ? 2 : 4; return new TownPlan.Prop { id = TownEdits.NewId(), kind = kind, x = Mathf.Round(at.x * g) / g, y = Mathf.Round(at.y * g) / g, rot = !_tTurned && (kind.Contains("tree") || kind.Contains("palm") || kind.Contains("bush")) ? UnityEngine.Random.Range(0, 360) : _tAng, afloat = w, up = kind == "city_landing" || kind == "city_footbridge_span" ? TownPlan.Street - TownPlan.Sunk : w ? TownPlan.Street : 0 }; }
        static TownPlan.Building Fresh(TownPlan.Style s) { var b = new TownPlan.Building { style = s }; (b.w, b.d, b.floors) = s switch { TownPlan.Style.deco => (6, 4, 4), TownPlan.Style.canal => (2, 4, 4), TownPlan.Style.port => (6, 4, 2), TownPlan.Style.tall => (7, 6, 14), TownPlan.Style.church => (4, 10, 4), _ => (3, 3, 3) }; b.shop = s == TownPlan.Style.tall; return b; }

        void TownDrag(Keyboard kb, Mouse mouse, Vector2 m, float turn, ref string tip)
        {
            var plan = TPlan; var d = m - _tGrab; if (d.magnitude > Mathf.Max(0.3f, 4 * MetresPerPixel)) _tMoved = true; bool down = mouse.leftButton.isPressed;
            if (kb.escapeKey.wasPressedThisFrame) { _tDrag = null; return; }
            if (_tDrag == "pave")
            {
                var to = m; if (kb.leftShiftKey.isPressed) { if (Mathf.Abs(d.x) > Mathf.Abs(d.y)) to.y = _tGrab.y; else to.x = _tGrab.x; } PSeg(_tGrab, to, _tWide / MetresPerPixel, new Color(1f, 0.35f, 0.75f, 0.28f)); tip = $"{(to - _tGrab).magnitude:0} m. Let go to lay it; Shift keeps it straight; Esc gives up."; if (down) return;
                _tDrag = null; if (TownPlan.Ours(to)) { Say("The street has its own paving."); return; } var s = new TownPlan.Strip { a = Half(_tGrab), b = Half(to), w = _tWide, cover = (TownPlan.Cover)Enum.Parse(typeof(TownPlan.Cover), _sTool.Substring(5)), top = true }; if ((s.b - s.a).magnitude < 0.1f) s.b = s.a + Vector2.right * 0.1f;
                TownCommit(TownEdits.With(s), "Laid. Ctrl+Z takes it up again."); return;
            }
            if (_tDrag == "house")
            {
                if (_tMoved) { _tb.x = Half(_tWas.x + d.x); _tb.y = Half(_tWas.y + d.y); } if (kb.rKey.wasPressedThisFrame) { _tb.ang = (_tb.ang + turn) % 360; _tMoved = true; }
                _tNo = _tMoved ? TownPlan.Ours(_tb.Centre) ? "That belongs to the street." : plan.Problem(_tb, _tWas) : null; TBox(_tb, 4, _tNo != null ? PBad : PHot, true); tip = _tNo ?? "Let go to set it down; R turns it; Esc puts it back."; if (down) return;
                _tDrag = null; if (!_tMoved) return; if (_tNo != null) { Say(_tNo); return; } TownCommit(TownEdits.With(_tb.id, _tb), "Moved."); return;
            }
            if (_tMoved) { _tp.x = Mathf.Round((_tpWas.x + d.x) * 4) / 4; _tp.y = Mathf.Round((_tpWas.y + d.y) * 4) / 4; } if (kb.rKey.wasPressedThisFrame) { _tp.rot = (_tp.rot + 45) % 360; _tMoved = true; }
            _tNo = _tMoved ? plan.Problem(_tp) : null; PDot(_tp.P, 16, _tNo != null ? PBad : PHot); tip = _tNo ?? "Let go to set it down; Esc puts it back."; if (down) return;
            _tDrag = null; if (!_tMoved) return; if (_tNo != null) { Say(_tNo); return; } TownCommit(TownEdits.With(_tp.id, _tp), "Moved.");
        }

        void TownRemove()
        {
            var b = TB; var p = TP; if (b == null && p == null) return; string id = _sSel; _sKind = null; _sSel = null;
            TownCommit(b != null ? TownEdits.With(id, (TownPlan.Building)null) : TownEdits.With(id, (TownPlan.Prop)null), (b != null ? "Building taken down." : ThingName(p.kind) + " taken away.") + " Ctrl+Z brings it back.");
        }
        void TownTurn(float by)
        {
            if (TP != null) { var q = TP.Copy(); q.rot = (q.rot + by) % 360; TownCommit(TownEdits.With(q.id, q), "Turned."); return; }
            TownBuild("Turned.", b => b.ang = (b.ang + by) % 360);
        }
        void TownBuild(string said, Action<TownPlan.Building> change)
        {
            var was = TB; if (was == null) return; var b = was.Copy(); change(b); b.w = Mathf.Clamp(b.w, 2, 14); b.d = Mathf.Clamp(b.d, 2, 10); b.floors = Mathf.Clamp(b.floors, 1, b.style == TownPlan.Style.tall ? 34 : 9);
            string no = TPlan.Problem(b, was); if (no != null) { Say("No room: " + char.ToLower(no[0]) + no.Substring(1)); return; } TownCommit(TownEdits.With(b.id, b), said);
        }

        /// <summary>The panel for what is chosen in the town, the paving's width, or where to look. True: filled.</summary>
        bool FillTownTabs()
        {
            if (TPlan == null) return false; var b = TB; var p = TP;
            if (_sTool.StartsWith("pave:"))
            {
                Button(_tabs, $"Wider ({_tWide:0} m)", () => { _tWide = Mathf.Min(40, _tWide + (_tWide < 10 ? 1 : 4)); FillTabs(); }).name = "Tab_wider"; Button(_tabs, "Narrower", () => { _tWide = Mathf.Max(1, _tWide - (_tWide <= 10 ? 1 : 4)); FillTabs(); }).name = "Tab_narrower"; return true;
            }
            if (b != null)
            {
                if (b.style != TownPlan.Style.church) Button(_tabs, "Style: " + StyleNames[(int)b.style], () => TownBuild("Rebuilt.", x => x.style = (TownPlan.Style)(((int)x.style + 1) % 5))).name = "Tab_style";
                Button(_tabs, $"Taller ({b.floors})", () => TownBuild("A storey more.", x => x.floors++)).name = "Tab_taller"; Button(_tabs, "Lower", () => TownBuild("A storey less.", x => x.floors--)).name = "Tab_lower";
                Button(_tabs, $"Wider ({b.W:0} m)", () => TownBuild("Wider.", x => x.w++)).name = "Tab_wider"; Button(_tabs, "Narrower", () => TownBuild("Narrower.", x => x.w--)).name = "Tab_narrower";
                Button(_tabs, $"Deeper ({b.D:0} m)", () => TownBuild("Deeper.", x => x.d++)).name = "Tab_deeper"; Button(_tabs, "Shallower", () => TownBuild("Shallower.", x => x.d--)).name = "Tab_shallower";
                Button(_tabs, "Walls: next colour", () => TownBuild("Walls painted.", x => x.wall = (x.wall + 1) % 64)).name = "Tab_wall"; Button(_tabs, "Trimmings: next colour", () => TownBuild("Painted.", x => x.accent = (x.accent + 1) % 64)).name = "Tab_accent";
                Button(_tabs, b.shop ? "Downstairs: shop front" : "Downstairs: front door", () => TownBuild("Changed.", x => x.shop = !x.shop)).name = "Tab_shopfront"; Button(_tabs, "Turn it (R)", () => TownTurn(90)).name = "Tab_turn";
                Button(_tabs, "Build copies of it", () => { _tCopy = TB.Copy(); _tTurned = false; _sTool = "tcopy"; _sKind = null; _sSel = null; FillTabs(); FillTiles(); Say("Click where a copy should stand. Esc stops."); }).name = "Tab_copy"; Button(_tabs, "Take it down", TownRemove).name = "Tab_remove"; return true;
            }
            if (p != null) { Button(_tabs, "Turn it (R)", () => TownTurn(45)).name = "Tab_turn"; Button(_tabs, "Take it away", TownRemove).name = "Tab_remove"; return true; }
            if (_sKind != null || _sTool == "hedge" || _sTool == "maze") return false;
            foreach (var (name, at, ortho) in Sights) Button(_tabs, name, () => { _pivot = PlanDoc.World(at.x, at.y, 0); _sOrtho = ortho; }).name = "Tab_see";
            return false;
        }

        // ------------------------------------------------------------------ for tests
        public string TestTown(string what, string id, Action<TownPlan.Building> change = null)
        {
            if (!_active) Toggle(); SetMode("street"); _sTool = "move"; _sKind = what; _sSel = id; FillTabs(); if (change != null) TownBuild("changed", change); else TownRemove(); return _said;
        }
        public void TestLook(Vector2 at, float ortho) { if (!_active) Toggle(); SetMode("street"); _pivot = PlanDoc.World(at.x, at.y, 0); _sOrtho = ortho; }
    }
}
