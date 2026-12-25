using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Build
{
    /// <summary>
    /// Build mode's lifts, on the floor plan. The Lift tool puts a shaft where you click, from the storey you are looking
    /// at up to the next (+ and - before clicking: more or fewer storeys; R turns its door, K picks the kind). Pointing at
    /// a lift (with the Lift tool or Move and change): drag it, R turns the door on this storey, K another kind, M other
    /// music, + one storey more (up, or down once it reaches the top), - one less (this storey if it is the bottom, else
    /// the top); on a storey it doesn't reach, + brings it there; Delete takes it out (it asks). A glass lift pointed
    /// outside the house goes against the nearest outside wall, its door through the wall.
    /// </summary>
    public partial class BuildMode
    {
        static readonly Color LiftSteel = new Color(0.62f, 0.67f, 0.74f), LiftCage = new Color(0.32f, 0.27f, 0.24f), LiftGlass = new Color(0.55f, 0.86f, 0.96f), LiftHome = new Color(0.86f, 0.74f, 0.58f);

        static Color LiftColour(string kind) => kind == "cage" ? LiftCage : kind == "glass" ? LiftGlass : kind == "home" ? LiftHome : LiftSteel;
        static char NextSide(char c) => c == 'N' ? 'E' : c == 'E' ? 'S' : c == 'S' ? 'W' : 'N';
        static string Facing(char c) => c == 'N' ? "north" : c == 'E' ? "east" : c == 'S' ? "south" : "west";
        static string NextKind(string k) => PlanDoc.Lift.Kinds[(Array.IndexOf(PlanDoc.Lift.Kinds, k) + 1) % PlanDoc.Lift.Kinds.Length];
        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        /// <summary>What a lift plays, in words.</summary>
        public static string MusicName(PlanDoc.Lift l)
        {
            if (l.music == "off") return "none";
            if (l.music == "lift") return "elevator music";
            if (l.music.StartsWith("radio:")) return l.music.Substring(6) + " (radio)";
            if (l.music == "playlist") return string.IsNullOrEmpty(l.songs) ? "your music (no folder chosen)" : $"your music from {Path.GetFileName(l.songs.TrimEnd('/', '\\'))}";
            return l.music;
        }

        /// <summary>The next music for a lift: none, lift music, each radio station, your own music. Your own music asks
        /// for a song from the folder to play (it plays them all, in turn); choosing none skips it.</summary>
        static void NextMusic(PlanDoc.Lift l)
        {
            var list = new List<string> { "off", "lift" };
            var net = Net.NetGame.Instance;
            if (net != null) list.AddRange(net.Stations.Where(s => !string.IsNullOrWhiteSpace(s.name)).Select(s => "radio:" + s.name));
            list.Add("playlist");
            int at = list.IndexOf(l.music);
            l.music = list[(at + 1) % list.Count];
            if (l.music != "playlist") return;
            string start = !string.IsNullOrEmpty(l.songs) && Directory.Exists(l.songs) ? l.songs : Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
            var f = Together.Platform.PickFile("Choose a song: the elevator plays every song in its folder, in turn", "Music\0*.mp3;*.m4a;*.flac;*.ogg;*.wav;*.opus;*.aac\0Everything\0*.*\0\0", "public.audio", start);
            if (string.IsNullOrEmpty(f) || !File.Exists(f)) { l.music = "off"; return; }
            l.songs = Path.GetDirectoryName(f);
        }

        /// <summary>The things (anything placed, hung or lying) that stand where a lift's shaft would be, on the storeys it
        /// passes, or in its doorways.</summary>
        IEnumerable<Placed> InShaft(PlanDoc d, PlanDoc.Lift l, Placed except)
        {
            foreach (var t in Things()) if (t.p != null && t.p != except && t.p.key != null && InShaft(d, l, t)) yield return t.p;
        }
        /// <summary>The same, measuring everything there and then (for tests, away from the plan tools).</summary>
        public static IEnumerable<Placed> InShaft(PlanDoc d, PlanDoc.Lift l)
        {
            var inv = d.frame.inverse;
            foreach (var p in Placed.All.Values)
            {
                if (p == null || !p.gameObject.activeInHierarchy || p.key == null) continue;
                var b = p.Bounds; float cy = inv.MultiplyPoint3x4(b.center).y;
                if (InShaft(d, l, new Measured { p = p, box = PlanBox(b, inv), cy = cy, y0 = cy - b.extents.y, y1 = cy + b.extents.y })) yield return p;
            }
        }
        /// <summary>Is this thing (a box in the plan's own frame: a town building's plan stands turned) in the lift's shaft or doorways?</summary>
        static bool InShaft(PlanDoc d, PlanDoc.Lift l, Measured t)
        {
            float reach = l.S + 1f;      // (its shaft and its doorways: nothing further off than this is looked at)
            if (t.box.x0 > l.x + reach || t.box.x1 < l.x - reach || t.box.y0 > l.y + reach || t.box.y1 < l.y - reach) return false;
            var f = PlanDoc.Footprint(l);
            const float m = 0.04f;
            float x0 = t.box.x0 + m, x1 = t.box.x1 - m, y0 = t.box.y0 + m, y1 = t.box.y1 - m;
            if (x1 <= x0 || y1 <= y0) { x0 = (t.box.x0 + t.box.x1) / 2 - 0.01f; x1 = x0 + 0.02f; y0 = (t.box.y0 + t.box.y1) / 2 - 0.01f; y1 = y0 + 0.02f; }
            foreach (var st in d.storeys)
            {
                if (t.cy < st.z - 0.25f || t.cy > st.z + st.h + 0.1f || !d.LiftPasses(l, st)) continue;
                bool inIt = x0 < f.x1 && x1 > f.x0 && y0 < f.y1 && y1 > f.y0;
                if (!inIt && d.Serves(l, st.id))
                {
                    // (or in the doorway, on the landing side of it)
                    var front = PlanDoc.Front(l, l.DoorOn(st.id), 0.12f);
                    inIt = t.y0 < st.z + PlanDoc.Lift.DoorH(l.kind) && x0 < front.x1 && x1 > front.x0 && y0 < front.y1 && y1 > front.y0;
                }
                if (inIt) return true;
            }
            return false;
        }

        /// <summary>A glass lift pointed at outside the house goes against the nearest outside wall within a metre and a
        /// half, its door facing through it (into the house) on every storey.</summary>
        public static void SnapToWall(PlanDoc d, PlanDoc.Lift l, string storey)
        {
            var f = PlanDoc.Footprint(l);
            if (d.RoomsOn(storey).Any(r => !r.Outdoor && PlanDoc.RectOf(r).Overlaps(f))) return;      // in a room: it stands inside
            float best = 1.6f; char pick = ' '; float pickFacade = 0;
            foreach (var r in d.RoomsOn(storey))
            {
                if (r.Outdoor) continue;
                foreach (char side in "NSEW")
                {
                    bool ns = side == 'N' || side == 'S';
                    float line = r.Side(side), along = ns ? l.x : l.y;
                    bool beyond = side == 'N' ? l.y > line : side == 'S' ? l.y < line : side == 'E' ? l.x > line : l.x < line;
                    if (!beyond) continue;
                    float facade = line + (side == 'N' || side == 'E' ? PlanDoc.OutWall : -PlanDoc.OutWall);
                    float edge = side == 'N' ? f.y0 : side == 'S' ? f.y1 : side == 'E' ? f.x0 : f.x1;
                    float dist = Mathf.Abs(edge - facade);
                    if (dist >= best || !d.OutsideStretches(r, side).Any(s => along >= s.a + 0.65f && along <= s.b - 0.65f)) continue;
                    best = dist; pick = side; pickFacade = facade;
                }
            }
            if (pick == ' ') return;
            float h = l.S / 2;
            switch (pick) { case 'N': l.y = pickFacade + h; break; case 'S': l.y = pickFacade - h; break; case 'E': l.x = pickFacade + h; break; default: l.x = pickFacade - h; break; }
            char door = pick == 'N' ? 'S' : pick == 'S' ? 'N' : pick == 'E' ? 'W' : 'E';
            foreach (var s in d.Served(l)) l.doors[s.id] = door;
        }

        /// <summary>A lift on the plan: solid on the storeys it stops at (its door a thick bar on its side), faint where
        /// only its tower passes, dotted on the others (so it can be pointed at and brought to them).</summary>
        void DrawLift(PlanDoc.Lift l, PlanDoc.Storey st, bool hot, bool bad)
        {
            var f = PlanDoc.Footprint(l);
            var c = LiftColour(l.kind);
            bool stops = _plan.Serves(l, st.id), passes = _plan.LiftPasses(l, st);
            if (bad) c = PBad;
            var served = _plan.Served(l);
            string range = served.Count >= 2 ? $"{ShortName(served[0])}–{ShortName(served[served.Count - 1])}" : "";
            if (stops)
            {
                PRect(f.x0, f.y0, f.x1, f.y1, new Color(c.r, c.g, c.b, hot ? 0.85f : 0.6f));
                POutline(f, 3, hot ? PHot : PInk);
                // the door: a thick bar across its side
                char side = l.DoorOn(st.id);
                float hw = PlanDoc.Lift.DoorW(l.kind) / 2, t = 0.09f;
                if (side == 'N') PRect(l.x - hw, f.y1 - t, l.x + hw, f.y1 + t, hot ? PHot : new Color(0.95f, 0.95f, 0.98f));
                else if (side == 'S') PRect(l.x - hw, f.y0 - t, l.x + hw, f.y0 + t, hot ? PHot : new Color(0.95f, 0.95f, 0.98f));
                else if (side == 'E') PRect(f.x1 - t, l.y - hw, f.x1 + t, l.y + hw, hot ? PHot : new Color(0.95f, 0.95f, 0.98f));
                else PRect(f.x0 - t, l.y - hw, f.x0 + t, l.y + hw, hot ? PHot : new Color(0.95f, 0.95f, 0.98f));
                PLabel(l.x, l.y, $"Elevator\n{range}", 14, PInk);
            }
            else if (passes)
            {
                PRect(f.x0, f.y0, f.x1, f.y1, new Color(c.r, c.g, c.b, hot ? 0.5f : 0.3f));
                POutline(f, 2, hot ? PHot : PInk);
                PLabel(l.x, l.y, $"Elevator's tower\n(stops {range})", 12, PInk);
            }
            else
            {
                // dotted: on another floor
                float step = 0.25f;
                var dot = new Color(c.r * 0.6f, c.g * 0.6f, c.b * 0.6f, hot ? 0.9f : 0.5f);
                for (float x = f.x0; x < f.x1 - 0.01f; x += step * 2) { PRect(x, f.y0, Mathf.Min(x + step, f.x1), f.y0, dot, 1); PRect(x, f.y1, Mathf.Min(x + step, f.x1), f.y1, dot, 1); }
                for (float y = f.y0; y < f.y1 - 0.01f; y += step * 2) { PRect(f.x0, y, f.x0, Mathf.Min(y + step, f.y1), dot, 1); PRect(f.x1, y, f.x1, Mathf.Min(y + step, f.y1), dot, 1); }
                if (hot) PLabel(l.x, l.y, $"Elevator\n({range})", 12, PInk);
            }
        }

        /// <summary>A storey's short name for the plan: 1, 2, 3..., B (Floors.Short).</summary>
        static string ShortName(PlanDoc.Storey s) => Floors.Short(s);

        /// <summary>Changes a lift (already done to the working plan): kept if the house can still be built, else undone.</summary>
        void LiftTry(string before, string said)
        {
            _inWallsBefore = InWalls(PlanDoc.FromJson(before));
            string no = PlanProblem();
            _dragBlockers.Clear();
            if (no != null) { _plan = PlanDoc.FromJson(before); Say(no); }
            else PlanCommit(before, said);
        }

        static bool Plus(Keyboard kb) => kb.equalsKey.wasPressedThisFrame || kb.numpadPlusKey.wasPressedThisFrame;
        static bool Minus(Keyboard kb) => kb.minusKey.wasPressedThisFrame || kb.numpadMinusKey.wasPressedThisFrame;

        void LiftMoveTool(Keyboard kb, Mouse mouse, Vector2 m, PlanDoc.Storey st, bool shift, PlanDoc.Lift l, ref string tip)
        {
            bool del = kb.deleteKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame;
            bool press = mouse.leftButton.wasPressedThisFrame;
            string before = Before();
            var served = _plan.Served(l);
            if (served.Count < 2) { tip = "An elevator with nowhere to go."; if (del) AskLiftOut(l); return; }
            string name = PlanDoc.Lift.NameOf(l.kind);
            string range = $"from the {served[0].name.ToLowerInvariant()} up to the {served[served.Count - 1].name.ToLowerInvariant()}";
            int here = _plan.IndexOf(st.id), lo = _plan.IndexOf(l.from), hi = _plan.IndexOf(l.to);
            if (!_plan.Serves(l, st.id))
            {
                tip = $"{Cap(name)}, {range}: it doesn't stop on this story.  + brings it {(here > hi ? "up" : "down")} to this story too · Delete takes it out (it asks)";
                if (del) { AskLiftOut(l); return; }
                if (Plus(kb))
                {
                    char door = l.DoorOn(here > hi ? l.to : l.from);
                    for (int i = Mathf.Min(here, lo); i <= Mathf.Max(here, hi); i++) if (!l.doors.ContainsKey(_plan.storeys[i].id)) l.doors[_plan.storeys[i].id] = door;
                    if (here > hi) l.to = st.id; else l.from = st.id;
                    LiftTry(before, $"The elevator comes {(here > hi ? "up" : "down")} to the {st.name.ToLowerInvariant()} now. R turns its door here.");
                }
                return;
            }
            int last = _plan.storeys.Count - 1;
            string plusSays = hi < last ? $"+ takes it up to the {_plan.storeys[hi + 1].name.ToLowerInvariant()}" : lo > 0 ? $"+ takes it down to the {_plan.storeys[lo - 1].name.ToLowerInvariant()}" : "it reaches every story";
            string minusSays = hi - lo < 2 ? "" : here == lo ? " · - stops it short of this story" : $" · - stops it short of the {_plan.storeys[hi].name.ToLowerInvariant()}";
            tip = $"{Cap(name)}, {range}. Its door on this story faces {Facing(l.DoorOn(st.id))}; music: {MusicName(l)}.\n" +
                  $"Drag to move it · R: this story's door faces the next way · K: another kind · M: other music · {plusSays}{minusSays} · Delete takes it out (it asks)";
            if (del) { AskLiftOut(l); return; }
            if (kb.rKey.wasPressedThisFrame)
            {
                l.doors[st.id] = NextSide(l.DoorOn(st.id));
                LiftTry(before, $"Its door on the {st.name.ToLowerInvariant()} faces {Facing(l.doors[st.id])} now.");
                return;
            }
            if (kb.kKey.wasPressedThisFrame)
            {
                string was = l.kind;
                l.kind = NextKind(l.kind);
                // (a home lift is smaller: keep its middle where it was; outside, only a glass one may stand)
                if (_plan.Outside(l) && l.kind != "glass") { l.kind = "glass"; }
                LiftTry(before, l.kind == was ? "Out of doors only a glass elevator will do." : $"It is {PlanDoc.Lift.ANameOf(l.kind)} now.");
                return;
            }
            if (kb.mKey.wasPressedThisFrame)
            {
                NextMusic(l);
                LiftTry(before, $"Music in the elevator: {MusicName(l)}.");
                return;
            }
            if (Plus(kb))
            {
                // one storey more: up past its top, or (already at the top of the house) down past its bottom
                if (hi < last) { var to = _plan.storeys[hi + 1]; l.doors[to.id] = l.DoorOn(l.to); l.to = to.id; LiftTry(before, $"The elevator goes up to the {to.name.ToLowerInvariant()} now. R turns its door there (Page Up shows it)."); }
                else if (lo > 0) { var to = _plan.storeys[lo - 1]; l.doors[to.id] = l.DoorOn(l.from); l.from = to.id; LiftTry(before, $"The elevator goes down to the {to.name.ToLowerInvariant()} now. R turns its door there (Page Down shows it)."); }
                else Say("It already reaches every story of the house.");
                return;
            }
            if (Minus(kb))
            {
                // one storey less: this one if it is the bottom, else the top
                if (hi - lo < 2) { Say("It only goes between two stories: Delete takes it out instead."); return; }
                var gone = here == lo ? _plan.storeys[lo] : _plan.storeys[hi];
                l.doors.Remove(gone.id);
                if (here == lo) l.from = _plan.storeys[lo + 1].id; else l.to = _plan.storeys[hi - 1].id;
                LiftTry(before, $"The elevator doesn't come to the {gone.name.ToLowerInvariant()} any more. Ctrl+Z brings it back.");
                return;
            }
            if (press) { BeginDrag("lift", m); _dragId = l.id; _dragFrom = m - new Vector2(l.x, l.y); _dragDoors = new Dictionary<string, char>(l.doors); }
        }

        void LiftPlaceTool(Keyboard kb, bool press, Vector2 m, PlanDoc.Storey st, string before, ref string tip)
        {
            if (kb.rKey.wasPressedThisFrame) _liftDoor = NextSide(_liftDoor);
            if (kb.kKey.wasPressedThisFrame) _liftKind = NextKind(_liftKind);
            int si = _plan.IndexOf(st.id), last = _plan.storeys.Count - 1;
            if (_plan.storeys.Count < 2) { tip = "An elevator needs two stories: add one first."; return; }
            // the storeys it will reach: _liftUp above this one and _liftDown below, at least two in all; + adds one
            // (above, or below once it reaches the top), - takes one off (the top first)
            int lo = Mathf.Max(0, si - _liftDown), hi = Mathf.Min(last, si + _liftUp);
            if (hi - lo < 1) { if (hi < last) hi++; else lo--; }
            if (Plus(kb))
            {
                if (hi < last) hi++; else if (lo > 0) lo--; else Say("It already reaches every story of the house.");
            }
            if (Minus(kb))
            {
                if (hi - lo < 2) Say("An elevator goes between two stories at least.");
                else if (hi > si) hi--; else lo++;
            }
            _liftUp = hi - si; _liftDown = si - lo;
            string from = _plan.storeys[lo].id, to = _plan.storeys[hi].id;
            var l = new PlanDoc.Lift { id = "new", from = from, to = to, x = PlanDoc.Snap(m.x), y = PlanDoc.Snap(m.y), kind = _liftKind };
            // (a home lift's shaft is a metre and a half: its middle sits between grid lines so its walls sit on them)
            if (l.S / 2 % PlanDoc.Grid > 0.01f) { l.x = Mathf.Round((m.x - 0.125f) / PlanDoc.Grid) * PlanDoc.Grid + 0.125f; l.y = Mathf.Round((m.y - 0.125f) / PlanDoc.Grid) * PlanDoc.Grid + 0.125f; }
            for (int i = lo; i <= hi; i++) l.doors[_plan.storeys[i].id] = _liftDoor;
            if (l.kind == "glass") SnapToWall(_plan, l, st.id);
            var already = InWalls(_plan);      // (before the lift being tried is in it)
            _plan.lifts.Add(l);
            _inWallsBefore = null;
            string no = PlanOps.LiftProblem(_plan, l);
            if (no == null) { _inWallsBefore = already; no = PlanProblem(); _dragBlockers.Clear(); }
            var f = PlanDoc.Footprint(l);
            var c = no != null ? PBad : PGood;
            PRect(f.x0, f.y0, f.x1, f.y1, new Color(c.r, c.g, c.b, 0.35f)); POutline(f, 3, c);
            char side = l.DoorOn(st.id);
            float hw = PlanDoc.Lift.DoorW(l.kind) / 2, t = 0.1f;
            if (side == 'N') PRect(l.x - hw, f.y1 - t, l.x + hw, f.y1 + t, c);
            else if (side == 'S') PRect(l.x - hw, f.y0 - t, l.x + hw, f.y0 + t, c);
            else if (side == 'E') PRect(f.x1 - t, l.y - hw, f.x1 + t, l.y + hw, c);
            else PRect(f.x0 - t, l.y - hw, f.x0 + t, l.y + hw, c);
            PLabel(l.x, l.y, $"Elevator {ShortName(_plan.storeys[lo])}–{ShortName(_plan.storeys[hi])}\ndoor: {Facing(side)}", 14, PInk);
            string a = _plan.StoreyOf(from).name.ToLowerInvariant(), b = _plan.StoreyOf(to).name.ToLowerInvariant();
            tip = (no != null ? no + "\n" : $"Click to build {PlanDoc.Lift.ANameOf(l.kind)} here, from the {a} up to the {b} ({hi - lo + 1} stories).\n")
                  + $"+ / -: more or fewer stories · R turns its door (now {Facing(side)}) · K: another kind (now {PlanDoc.Lift.NameOf(l.kind)})" + (l.kind == "glass" ? " · outside the house, a glass elevator goes against the nearest outside wall" : "")
                  + " · point at a built elevator to change it";
            if (press && no == null)
            {
                l.id = _plan.NewId("lift_");
                PlanCommit(before, $"Elevator built. In the house, press the button by its door to call it. Page Up and Page Down show it on the other stories; + on one it doesn't reach brings it there.");
            }
            else { _plan.lifts.Remove(l); if (press) Say(no); }
        }

        void AskLiftOut(PlanDoc.Lift l)
        {
            EnsureYours();
            var after = PlanDoc.FromJson(_plan.ToJson());
            if (after.lifts.RemoveAll(x => x.id == l.id) == 0) return;
            var served = _plan.Served(l);
            string a = served.Count > 0 ? served[0].name.ToLowerInvariant() : "bottom", b = served.Count > 0 ? served[served.Count - 1].name.ToLowerInvariant() : "top";
            bool outside = _plan.Outside(l);
            AskTakeOut("Take this elevator out?", $"The {PlanDoc.Lift.NameOf(l.kind)} from the {a} up to the {b}: its shaft, its car and its doors. " + (outside ? "Its tower comes down and the doorways through the wall close up." : "The floors close over where it ran."),
                null, "Ctrl+Z brings it back.", "Keep the elevator", "Take it out", new List<PlanDoc.Rect4> { PlanDoc.Footprint(l) }, after, "Lift taken out. Ctrl+Z brings it back.");
        }
    }
}
