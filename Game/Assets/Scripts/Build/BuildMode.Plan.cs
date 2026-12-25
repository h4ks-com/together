using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Together.Player;

namespace Together.Build
{
    /// <summary>
    /// Build mode's floor plan: the storey seen from straight above, north up, with its plan drawn over it. Drag a wall
    /// to move it (the rooms either side change together), draw new rooms, divide a room, set doors, archways,
    /// windows and secret doors into walls and slide them along, add stairs, hatches and storeys. The house is rebuilt
    /// each time you let go. The first change makes it "your house", and that is the house from then on; "Start again from
    /// as built" undoes every change, on asking.
    /// </summary>
    public partial class BuildMode
    {
        /// <summary>The plan being worked on. (Set whole, its kept text is forgotten: see Before.)</summary>
        PlanDoc _plan { get => _planNow; set { _planNow = value; _planText = null; } }
        PlanDoc _planNow;
        string _planText;
        static readonly bool PlanTesting = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-autotest") >= 0;

        /// <summary>The plan as text before a change is made to it (what undo goes back to). The tools take this every
        /// frame the pointer is over something, ready for a key or a click, and writing a tall building's plan out takes
        /// milliseconds: so it is written out on the frames where a key or a mouse button did something, and kept
        /// between them (it is only used on those frames; a test checks the kept one against a fresh one every time).</summary>
        string Before()
        {
            var kb = Keyboard.current; var mouse = Mouse.current;
            bool acted = (kb != null && kb.wasUpdatedThisFrame) || (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.leftButton.wasReleasedThisFrame || mouse.rightButton.wasPressedThisFrame));
            if (_planText == null || acted || PlanTesting)
            {
                string now = _plan.ToJson();
                if (PlanTesting && _planText != null && _planText != now) Debug.LogError("[Build] the plan's kept text was stale: something changed the plan without saying so");
                _planText = now;
            }
            return _planText;
        }

        /// <summary>A thing in the world as the plan tools see it: its box on the plan and its heights, in the plan's own frame.</summary>
        struct Measured { public Placed p; public PlanDoc.Rect4 box; public float cy, y0, y1; }
        readonly List<Measured> _things = new List<Measured>();
        int _thingsFrame = -1; Matrix4x4 _thingsFrameOf;
        /// <summary>Everything placed in the world, measured once a frame for all the checks of that frame (what stands
        /// in a wall, what stands in a lift's shaft: asked several times a frame while something is dragged).</summary>
        List<Measured> Things()
        {
            var pf = PF; int f = Time.frameCount;
            if (_thingsFrame == f && pf == _thingsFrameOf) return _things;
            _thingsFrame = f; _thingsFrameOf = pf; _things.Clear();
            var inv = pf.inverse;
            foreach (var p in Placed.All.Values)
            {
                if (p == null || !p.gameObject.activeInHierarchy) continue;
                var b = p.BoundsKept; float cy = inv.MultiplyPoint3x4(b.center).y;
                _things.Add(new Measured { p = p, box = PlanBox(b, inv), cy = cy, y0 = cy - b.extents.y, y1 = cy + b.extents.y });
            }
            return _things;
        }
        /// <summary>Things have been moved, taken out or brought back: they are measured again when next asked about.</summary>
        void ThingsMoved() { _thingsFrame = -1; Placed.MeasureAfresh = Time.frameCount; }
        string _tool = "move";
        float _ortho = 13f;
        bool _wasOrtho;
        Canvas _planCanvas;
        readonly List<Image> _pImgs = new List<Image>();
        readonly List<Text> _pTexts = new List<Text>();
        int _pUsed, _tUsed;
        /// <summary>One step of undo: the plan to go back to, the hung things that moved with a wall, and the things
        /// that went out of the house with a room or a storey (how each was, and gone).</summary>
        class PlanStep { public string json; public List<(string key, Vector3 by)> hung; public List<(HouseLayout.State was, HouseLayout.State now)> things; }
        readonly List<PlanStep> _planUndo = new List<PlanStep>();
        readonly List<PlanStep> _planRedo = new List<PlanStep>();

        // what is being dragged
        string _drag;                    // null, "wall", "opening", "stair", "hatch", "room", "divide"
        string _dragBase;                // the plan as it was when the drag began
        HashSet<string> _inWallsBefore;
        string _dragRoom, _dragId; char _dragSide;
        Vector2 _dragFrom;
        float _dragPos0;
        bool _dragAll;
        bool _dragSeg; float _dragAlong;     // Alt: only the stretch of the wall at _dragAlong
        string _dragProblem;
        List<Placed> _dragBlockers = new List<Placed>();
        int _stairDir;
        char _liftDoor = 'S';
        int _liftUp = 1, _liftDown = 0;      // (the Lift tool: how many storeys above and below the one shown a new lift reaches; + and - change them)
        string _liftKind = "steel";

        /// <summary>The box that asks before anything is taken out of the house.</summary>
        class Ask
        {
            public string title, detail, lead, undo, keep, go;
            public List<Placed> things = new List<Placed>();
            public List<PlanDoc.Rect4> red = new List<PlanDoc.Rect4>();
            public int storey;
            public Action yes;
        }
        Ask _ask;
        GameObject _askGo;

        static readonly Color PInk = new Color(0.25f, 0.08f, 0.22f, 0.95f);
        static readonly Color PHot = new Color(1f, 0.35f, 0.75f, 1f);
        static readonly Color PBad = new Color(1f, 0.25f, 0.3f, 1f);
        static readonly Color PGood = new Color(0.4f, 0.95f, 0.55f, 1f);
        static readonly Color PDim = new Color(1f, 0.35f, 0.75f, 0.35f);

        static readonly string[] RoomNames = { "Room", "Bedroom", "Bathroom", "Kitchen", "Dining room", "Living room", "Study", "Library", "Playroom", "Dressing room", "Pantry", "Storage", "Hall", "Landing", "Secret room", "Studio", "Guest room", "Nursery", "Gym", "Workshop" };

        static readonly (string id, string name, string about)[] Tools =
        {
            ("move", "Move and change", "Drag a wall, a door, a window or stairs. Point at something and press Delete to take it out."),
            ("room", "New room", "Drag out a rectangle where there is nothing yet."),
            ("divide", "Divide a room", "Drag across a room to put a wall there."),
            ("door", "Door", "Click a wall."), ("arch", "Archway", "Click a wall."), ("window", "Window", "Click an outside wall."),
            ("bookcase", "Secret: bookcase door", "A bookcase that swings open when one book is pulled."),
            ("panel", "Secret: hidden panel", "A piece of the wall that opens: press its top corner."),
            ("mirror", "Secret: mirror door", "A tall mirror that swings open: press the corner of its frame."),
            ("walkthrough", "Secret: walk-through wall", "Looks like the wall. You walk straight through it."),
            ("hatch", "Secret: floor hatch", "A lid in the floor with a ladder down: lift its little brass ring."),
            ("stairs", "Stairs", "A flight up to the next story. R turns it."),
            ("lift", "Elevator", "An elevator between stories: click where its shaft goes. R turns its door, K picks the kind."),
        };

        /// <summary>For tests: build mode on, showing the floor plan.</summary>
        public void TestPlan(string tool)
        {
            if (!_active) Toggle();
            if (!_active) return;
            SetMode("plan");
            _tool = tool;
            FillTiles();
            StartCoroutine(TestAll());
        }

        System.Collections.IEnumerator TestAll()
        {
            TestSegments();
            yield return TestWallMove();
            yield return TestTakeOut();
        }

        /// <summary>For tests: Alt picks one stretch of a long wall; taking it out or moving it touches only that stretch.</summary>
        static void TestSegments()
        {
            PlanDoc Doc()
            {
                var d = new PlanDoc();
                d.rooms.Add(new PlanDoc.Room { id = "A", name = "Stair hall", storey = "G", x0 = 0, y0 = 0, x1 = 4, y1 = 8 });
                d.rooms.Add(new PlanDoc.Room { id = "B", name = "Entrance hall", storey = "G", x0 = 4, y0 = 0, x1 = 8, y1 = 4 });
                d.rooms.Add(new PlanDoc.Room { id = "C", name = "Kitchen", storey = "G", x0 = 4, y0 = 4, x1 = 8, y1 = 8 });
                d.rooms.Add(new PlanDoc.Room { id = "D", name = "Entrance hall", storey = "G", x0 = 0, y0 = 8, x1 = 4, y1 = 12 });
                d.rooms.Add(new PlanDoc.Room { id = "E", name = "Porch", storey = "G", x0 = 4, y0 = 8, x1 = 8, y1 = 12 });
                return d;
            }
            int bad = 0;
            void Check(bool ok, string what) { if (!ok) bad++; Debug.Log($"[Build] segment test: {(ok ? "PASS" : "FAIL")} {what}"); }
            var d1 = Doc();
            var whole = PlanOps.LineOf(d1, d1.rooms[0], 'E');
            Check(whole.a == 0 && whole.b == 12 && whole.sides.Count == 5, $"the long wall x=4 runs 0..12 with 5 room edges ({whole.a}..{whole.b}, {whole.sides.Count})");
            var s1 = PlanOps.Segment(d1, whole, 2);
            Check(s1.a == 0 && s1.b == 4 && s1.sides.Count == 2 && PlanOps.IsPart(s1, whole), $"Alt at 2 m picks 0..4 ({s1.a}..{s1.b}, {s1.sides.Count} edges)");
            var s3 = PlanOps.Segment(d1, whole, 10);
            Check(s3.a == 8 && s3.b == 12 && s3.sides.Count == 2, $"Alt at 10 m picks 8..12 ({s3.a}..{s3.b})");
            Check(PlanOps.CantMoveAlone(s1) != null, "the stretch beside the stair hall can't move alone (the stair hall runs on)");
            Check(PlanOps.CantMoveAlone(s3) == null, "the stretch 8..12 between two rooms that end there can move alone");
            var cut = new List<string>();
            string no = PlanOps.MergeSegment(d1, s3, cut);
            Check(no == null && cut.Count == 0 && d1.rooms.Count == 4 && d1.rooms.Any(r => r.x0 == 0 && r.x1 == 8 && r.y0 == 8 && r.y1 == 12), $"taking 8..12 out joins those two rooms only ({no ?? "ok"}, {d1.rooms.Count} rooms)");
            Check(d1.rooms.Any(r => r.id == "A" && r.y1 == 8) && d1.rooms.Any(r => r.id == "C"), "the rest of the long wall is still there");
            var d2 = Doc();
            var s2 = PlanOps.Segment(d2, PlanOps.LineOf(d2, d2.rooms[0], 'E'), 2);
            cut.Clear();
            no = PlanOps.MergeSegment(d2, s2, cut);
            Check(no == null && cut.Count == 1 && d2.rooms.Count == 5 && d2.rooms.Any(r => r.x0 == 0 && r.x1 == 8 && r.y0 == 0 && r.y1 == 4) && d2.rooms.Any(r => r.x0 == 0 && r.x1 == 4 && r.y0 == 4 && r.y1 == 8),
                $"taking 0..4 out cuts the stair hall at 4 m and joins its lower part to the entrance hall ({no ?? "ok"}, cut {string.Join(",", cut)}, {d2.rooms.Count} rooms)");
            var d3 = Doc();
            var s4 = PlanOps.Segment(d3, PlanOps.LineOf(d3, d3.rooms[0], 'E'), 10);
            PlanOps.Move(d3, s4, 5);
            Check(d3.rooms.First(r => r.id == "D").x1 == 5 && d3.rooms.First(r => r.id == "E").x0 == 5 && d3.rooms.First(r => r.id == "A").x1 == 4, "moving 8..12 moves only those two rooms' edges");
            Debug.Log($"[Build] segment test: {(bad == 0 ? "ALL PASS" : bad + " FAILED")}");
        }

        static int Standing() => Placed.All.Values.Count(p => p != null && p.gameObject.activeInHierarchy);

        /// <summary>For tests: the box asks before a room goes; keeping keeps; taking it out takes its furniture, and undo
        /// brings it all back; a basement level is dug, given a room under the garden, and filled in again.
        /// (-tg-planask: stops with the box open, for a picture.)</summary>
        System.Collections.IEnumerator TestTakeOut()
        {
            yield return new WaitForSeconds(0.5f);
            var args = Environment.GetCommandLineArgs();
            PlanDoc Without(PlanDoc.Room r) { var d = PlanDoc.FromJson(_plan.ToJson()); d.rooms.RemoveAll(x => x.id == r.id); return d; }
            var pick = _plan.rooms.Where(r => !r.Outdoor && r.kind != "hall").OrderByDescending(r => Whole(YourHouse.ThingsLost(_plan, Without(r)))).First();
            int had = YourHouse.ThingsLost(_plan, Without(pick)).Count, all = Standing();
            _storey = _plan.IndexOf(pick.storey); _pivot = PF.MultiplyPoint3x4(PlanDoc.World((pick.x0 + pick.x1) / 2, (pick.y0 + pick.y1) / 2, PStorey.z)); Cutaway();
            yield return null;
            AskRoomOut(pick);
            yield return new WaitForSeconds(0.3f);
            Debug.Log($"[Build] ask test: before the {pick.name} goes the box is {(_ask != null && _askGo != null ? "open" : "MISSING")}, naming {_ask?.things.Count} things (the room holds {had}): {(_ask != null ? Named(_ask.things, 6) : "")}");
            if (Array.IndexOf(args, "-tg-planask") >= 0) yield break;
            AskClose(false);
            yield return new WaitForSeconds(0.3f);
            Debug.Log($"[Build] ask test: kept: the room is {(_plan.rooms.Any(r => r.id == pick.id) ? "still there" : "GONE")}, {Standing()} things standing (were {all})");
            AskRoomOut(_plan.rooms.First(r => r.id == pick.id));
            yield return null;
            AskClose(true);
            yield return new WaitForSeconds(0.6f);
            bool roomGone = YourHouse.Doc.rooms.All(r => r.id != pick.id);
            int left = Standing();
            Debug.Log($"[Build] ask test: taken out: room gone {roomGone}; {all - left} things went with it (it held {had}); {Standing()} standing");
            bool undone = PlanUndo(false);
            yield return new WaitForSeconds(0.6f);
            Debug.Log($"[Build] ask test: undo {undone}: room back {YourHouse.Doc.rooms.Any(r => r.id == pick.id)}; {Standing()} things standing (were {all}); still in the room: {YourHouse.ThingsLost(_plan, Without(_plan.rooms.First(r => r.id == pick.id))).Count}");
            PlanUndo(true);
            yield return new WaitForSeconds(0.6f);
            int again = Standing();
            PlanUndo(false);
            yield return new WaitForSeconds(0.6f);
            Debug.Log($"[Build] ask test: redo took them again ({all - again} gone), undo brought them back ({Standing()} standing, were {all})");

            // a level dug underneath, with a room half under the house and half under the garden, and stairs up
            string before = _plan.ToJson();
            string no = PlanOps.AddStoreyBelow(_plan);
            var low = _plan.storeys[0];
            var cellar = PlanOps.NewRoom(_plan, low.id, 20f, 1f, 34f, 8f);
            cellar.name = "Storage";
            _plan.stairs.Add(new PlanDoc.Stair { id = _plan.NewId("stairs_"), storey = low.id, x = 22f, y = 1.5f, dir = 0 });
            var annexe = PlanOps.NewRoom(_plan, _plan.storeys[1].id, 27f, 10f, 32f, 15f);      // and one on the old basement's level, out under the lawn
            annexe.name = "Pantry";
            var past = PlanDoc.FromJson(_plan.ToJson()); PlanOps.NewRoom(past, low.id, 36f, 10f, 42f, 14f);
            var window = PlanOps.Make(_plan, "window", cellar, 'S', 30f, false);
            Debug.Log($"[Build] dig test: dug: {no ?? "fine"}; the plan: {PlanOps.Problem(_plan) ?? "fine"}; a window down there: {PlanOps.CantPlace(_plan, window) ?? "ALLOWED"}; a room past the hedge: {PlanOps.Problem(past) ?? "ALLOWED"}; ceiling under the lawn at {_plan.storeys[1].z + _plan.HeightOf(annexe):0.00} (the lawn's underside is {PlanDoc.LawnUnder})");
            if (PlanOps.Problem(_plan) != null) { _plan = PlanDoc.FromJson(before); yield break; }
            _inWallsBefore = null;
            PlanCommit(before, "Dug (test).");
            _storey = 0; _pivot.y = PStorey.z; Cutaway();
            yield return new WaitForSeconds(0.6f);
            Debug.Log($"[Build] dig test: built ({YourHouse.Fingerprint()}): {HousePlan.Storeys.Count} stories, lowest floor at {HousePlan.Storeys[0].z:0.0}; the cellar's floor {(GameObject.Find(cellar.id + "_floor") != null ? "is there" : "MISSING")}, its roof {(GameObject.Find("Rooftop_" + cellar.id) == null ? "rightly isn't" : "IS THERE")}; the built stairwell is on stories {string.Join(",", _plan.storeys.Where(s => _plan.ShaftOn(s.id)).Select(s => s.id))}; falling out of the world is below {Together.Player.FirstPersonController.FallBelow:0.0}");
            if (Array.IndexOf(args, "-tg-plandig") >= 0) yield break;
            AskStoreyOff(false);
            yield return null;
            Debug.Log($"[Build] dig test: before the level is filled in the box is {(_ask != null ? "open" : "MISSING")}");
            AskClose(true);
            yield return new WaitForSeconds(0.6f);
            Debug.Log($"[Build] dig test: filled in: {HousePlan.Storeys.Count} stories, stairwell on {string.Join(",", YourHouse.Doc.storeys.Where(s => YourHouse.Doc.ShaftOn(s.id)).Select(s => s.id))}; undo: {PlanUndo(false)} gives {_plan.storeys.Count}");
        }

        // ------------------------------------------------------------------ in and out

        void PlanEnter()
        {
            _plan = YourHouse.Editable();
            _drag = null;
            if (_cam != null) { _wasOrtho = _cam.orthographic; }
            EnsureOverlay();      // (under the panel)
            _planCanvas.gameObject.SetActive(true);
            if (YourHouse.Site != null) SiteStoreys();
            _storey = Mathf.Clamp(_storey, 0, _plan.storeys.Count - 1);
        }

        void PlanLeave()
        {
            if (_drag != null && _dragBase != null) _plan = PlanDoc.FromJson(_dragBase);
            _drag = null;
            AskClose(false);
            if (_planCanvas != null) _planCanvas.gameObject.SetActive(false);
            if (_cam != null) _cam.orthographic = _wasOrtho;
        }

        PlanDoc.Storey PStorey => _plan.storeys[Mathf.Clamp(_storey, 0, _plan.storeys.Count - 1)];

        // ------------------------------------------------------------------ drawing over the view

        /// <summary>Where the plan being drawn stands in the world: a town building's own turn and place (its plan is in its
        /// own frame, front to the south), else nowhere special. The view turns with it, so its plan is drawn as one's own.</summary>
        Matrix4x4 PF => _mode == "plan" && YourHouse.TownSite ? YourHouse.Frame : Matrix4x4.identity;

        Vector2 PScreen(float x, float y) => _cam.WorldToScreenPoint(PF.MultiplyPoint3x4(PlanDoc.World(x, y, _plan != null ? PStorey.z : 0)));

        Vector2 PMouse(Mouse mouse)
        {
            var m = mouse.position.ReadValue();
            var w = PF.inverse.MultiplyPoint3x4(_cam.ScreenToWorldPoint(new Vector3(m.x, m.y, 10f)));
            return new Vector2(-w.x, -w.z);
        }

        /// <summary>Something in the world, as a box on the plan.</summary>
        PlanDoc.Rect4 PBox(Bounds b) => PlanBox(b, PF.inverse);
        static PlanDoc.Rect4 PlanBox(Bounds b, Matrix4x4 inv)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                var c = inv.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, b.center.y, (i & 2) == 0 ? b.min.z : b.max.z));
                x0 = Mathf.Min(x0, -c.x); x1 = Mathf.Max(x1, -c.x); y0 = Mathf.Min(y0, -c.z); y1 = Mathf.Max(y1, -c.z);
            }
            return new PlanDoc.Rect4(x0, y0, x1, y1);
        }

        float MetresPerPixel => 2f * _cam.orthographicSize / Mathf.Max(1, Screen.height);

        Image PRect(float x0, float y0, float x1, float y1, Color c, float growPx = 0)
        {
            Image img;
            if (_pUsed < _pImgs.Count) img = _pImgs[_pUsed];
            else
            {
                img = new GameObject("r").AddComponent<Image>();
                img.transform.SetParent(_planCanvas.transform, false);
                img.raycastTarget = false;
                img.rectTransform.anchorMin = img.rectTransform.anchorMax = img.rectTransform.pivot = Vector2.zero;
                _pImgs.Add(img);
            }
            _pUsed++;
            Vector2 a = PScreen(Mathf.Min(x0, x1), Mathf.Min(y0, y1)), b = PScreen(Mathf.Max(x0, x1), Mathf.Max(y0, y1));
            img.gameObject.SetActive(true);
            img.transform.SetSiblingIndex(_pUsed + _tUsed - 1);
            img.color = c;
            img.rectTransform.pivot = Vector2.zero; img.rectTransform.localRotation = Quaternion.identity;
            img.rectTransform.anchoredPosition = new Vector2(a.x - growPx, a.y - growPx);
            img.rectTransform.sizeDelta = new Vector2(b.x - a.x + growPx * 2, b.y - a.y + growPx * 2);
            return img;
        }

        void POutline(PlanDoc.Rect4 r, float px, Color c)
        {
            PRect(r.x0, r.y0, r.x1, r.y0, c, px / 2); PRect(r.x0, r.y1, r.x1, r.y1, c, px / 2);
            PRect(r.x0, r.y0, r.x0, r.y1, c, px / 2); PRect(r.x1, r.y0, r.x1, r.y1, c, px / 2);
        }

        void PLabel(float x, float y, string s, int size, Color c)
        {
            s = Together.UI.Units.Text(s);
            Text t;
            if (_tUsed < _pTexts.Count) t = _pTexts[_tUsed];
            else
            {
                t = new GameObject("t").AddComponent<Text>();
                t.transform.SetParent(_planCanvas.transform, false);
                t.font = _font; t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
                t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
                t.rectTransform.anchorMin = t.rectTransform.anchorMax = Vector2.zero; t.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                t.rectTransform.sizeDelta = new Vector2(10, 10);
                t.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 0.95f, 0.98f, 0.9f);
                _pTexts.Add(t);
            }
            _tUsed++;
            t.gameObject.SetActive(true);
            t.transform.SetAsLastSibling();
            t.text = s; t.fontSize = size; t.color = c;
            t.rectTransform.anchoredPosition = PScreen(x, y);
        }

        void PEnd()
        {
            for (int i = _pUsed; i < _pImgs.Count; i++) _pImgs[i].gameObject.SetActive(false);
            for (int i = _tUsed; i < _pTexts.Count; i++) _pTexts[i].gameObject.SetActive(false);
        }

        static Color KindColour(string kind)
        {
            switch (kind)
            {
                case "door": return new Color(0.62f, 0.36f, 0.2f);
                case "arch": case "open": return new Color(0.98f, 0.93f, 0.85f);
                case "window": return new Color(0.45f, 0.78f, 1f);
                default: return new Color(0.66f, 0.4f, 0.95f);      // the secret ones
            }
        }

        PlanDoc.Rect4 RectOf(PlanDoc.Opening o, float halfThick)
        {
            return o.axis == 'y' ? new PlanDoc.Rect4(o.at - o.w / 2, o.pos - halfThick, o.at + o.w / 2, o.pos + halfThick)
                                 : new PlanDoc.Rect4(o.pos - halfThick, o.at - o.w / 2, o.pos + halfThick, o.at + o.w / 2);
        }

        // ------------------------------------------------------------------ furniture and walls

        /// <summary>The things standing on the floor that a wall of this plan runs through.</summary>
        HashSet<string> InWalls(PlanDoc d)
        {
            var bad = new HashSet<string>();
            // anything at all where a lift's shaft goes (hung on a wall, from a ceiling, a rug on the floor): the shaft
            // takes the walls, floors and ceilings it passes through
            foreach (var l in d.lifts) foreach (var p in InShaft(d, l, _carrying)) bad.Add(p.key);
            // (the ground the plan covers: everything standing elsewhere on the island is passed by at once)
            float ax0 = float.MaxValue, ay0 = float.MaxValue, ax1 = float.MinValue, ay1 = float.MinValue;
            foreach (var r in d.rooms) { ax0 = Mathf.Min(ax0, r.x0); ay0 = Mathf.Min(ay0, r.y0); ax1 = Mathf.Max(ax1, r.x1); ay1 = Mathf.Max(ay1, r.y1); }
            foreach (var s in d.stairs) { var f = d.Footprint(s); ax0 = Mathf.Min(ax0, f.x0); ay0 = Mathf.Min(ay0, f.y0); ax1 = Mathf.Max(ax1, f.x1); ay1 = Mathf.Max(ay1, f.y1); }
            ax0 -= 0.2f; ay0 -= 0.2f; ax1 += 0.2f; ay1 += 0.2f;
            foreach (var t in Things())
            {
                var p = t.p;
                if (p == null || p == _carrying) continue;
                if (t.y1 - t.y0 < 0.06f) continue;      // rugs and mats lie under anything
                const float m = 0.06f;
                float cy = t.cy;      // (in the plan's own frame)
                float x0 = t.box.x0 + m, x1 = t.box.x1 - m, y0 = t.box.y0 + m, y1 = t.box.y1 - m;
                if (x1 <= x0 || y1 <= y0) continue;
                if (x0 > ax1 || x1 < ax0 || y0 > ay1 || y1 < ay0) continue;
                if (HangsOnWalls(p) || HangsFromCeiling(p)) continue;
                foreach (var st in d.storeys)
                {
                    if (cy < st.z - 0.05f || cy > st.z + st.h) continue;
                    bool hit = false;
                    foreach (var r in d.RoomsOn(st.id))
                    {
                        if (r.Outdoor) continue;
                        foreach (char side in "NSEW")
                        {
                            float pos = r.Side(side);
                            var (a, e) = r.Span(side);
                            bool ns = side == 'N' || side == 'S';
                            float c0 = ns ? y0 : x0, c1 = ns ? y1 : x1, l0 = ns ? x0 : y0, l1 = ns ? x1 : y1;
                            if (c1 < pos - 0.08f || c0 > pos + 0.08f || l1 < a || l0 > e) continue;
                            if (d.OpeningsIn(r, side).Any(o => !o.IsWindow && !(o.kind == "bookcase" || o.kind == "mirror" || o.kind == "panel") && l0 >= o.at - o.w / 2 - 0.02f && l1 <= o.at + o.w / 2 + 0.02f)) continue;
                            hit = true; break;
                        }
                        if (hit) break;
                    }
                    if (!hit)
                        foreach (var s in d.stairs)
                            if (s.storey == st.id) { var f = d.Footprint(s); if (x0 < f.x1 && x1 > f.x0 && y0 < f.y1 && y1 > f.y0) { hit = true; break; } }
                    if (hit) bad.Add(p.key);
                }
            }
            return bad;
        }

        /// <summary>Checks the plan as it now is: can it be built, and does nothing on the floor end up in a wall?</summary>
        string PlanProblem()
        {
            _dragBlockers.Clear();
            string p = PlanOps.Problem(_plan);
            if (p != null) return p;
            // a town building: every floor filled with rooms out to its outside walls (they go all round it)
            if (PlanOps.InTown(_plan) && PlanDoc.SiteLand.HasValue)
            {
                var land = PlanDoc.SiteLand.Value; float want = (land.x1 - land.x0) * (land.y1 - land.y0);
                foreach (var st in _plan.storeys)
                {
                    float got = _plan.RoomsOn(st.id).Sum(r => (r.x1 - r.x0) * (r.y1 - r.y0));
                    if (got < want - 0.05f) return $"Every floor of the building is filled out to its outside walls: {st.name} would have {want - got:0.#} m² with no room.";
                }
            }
            var now = InWalls(_plan);
            if (_inWallsBefore != null) now.ExceptWith(_inWallsBefore);
            if (now.Count == 0) return null;
            foreach (var k in now) if (Placed.All.TryGetValue(k, out var pl)) _dragBlockers.Add(pl);
            string first = _dragBlockers.Count > 0 ? _dragBlockers[0].label : "something";
            return now.Count == 1 ? $"{first} is in the way (shown in red). Move it first." : $"{first} and {now.Count - 1} more are in the way (shown in red). Move them first.";
        }

        // ------------------------------------------------------------------ committing, undo

        void PlanCommit(string before, string said, List<(string key, Vector3 by)> hung = null, List<Placed> gone = null)
        {
            _planText = null;
            int lost = _plan.DropStrays();
            var things = gone != null && gone.Count > 0 ? YourHouse.TakeOut(gone) : null;
            _planUndo.Add(new PlanStep { json = before, hung = hung, things = things }); if (_planUndo.Count > 100) _planUndo.RemoveAt(0);
            _planRedo.Clear();
            bool first = !YourHouse.On && YourHouse.Site == null;
            if (hung != null) foreach (var (key, by) in hung) MoveThing(key, by);
            YourHouse.Commit(PlanDoc.FromJson(_plan.ToJson()), true);
            if (YourHouse.Site != null) { SiteStoreys(); _storey = Mathf.Clamp(_storey, 0, _plan.storeys.Count - 1); Cutaway(); }
            Say(said + (lost > 0 ? $" {lost} door{(lost == 1 ? "" : "s")} or window{(lost == 1 ? "" : "s")} lost {(lost == 1 ? "its" : "their")} wall and went with it." : "")
                     + (first ? " The house is now built from your plan (lit live); \"Start again from as built\" undoes every change." : ""));
            _storey = Mathf.Clamp(_storey, 0, _plan.storeys.Count - 1);
            ThingsMoved();
        }

        static void MoveThing(string key, Vector3 by)
        {
            if (!Placed.All.ContainsKey(key)) return;
            var s = HouseLayout.Current(key);
            s.pos += by;
            HouseLayout.Do(s);
        }

        bool PlanUndo(bool redo)
        {
            var from = redo ? _planRedo : _planUndo; var to = redo ? _planUndo : _planRedo;
            if (from.Count == 0) return false;
            var step = from[from.Count - 1]; from.RemoveAt(from.Count - 1);
            // (a step holds the plan to go back to, and the hung things that moved to get from it to here)
            var hungBack = step.hung?.Select(h => (h.key, -h.by)).ToList();
            to.Add(new PlanStep { json = _plan.ToJson(), hung = hungBack, things = step.things });
            // (doing it again: the things go before their room does; undoing: the room is back before its things are)
            if (redo && step.things != null) foreach (var (_, now) in step.things) HouseLayout.Apply(now, true);
            _plan = PlanDoc.FromJson(step.json);
            if (hungBack != null) foreach (var (key, by) in hungBack) MoveThing(key, by);
            YourHouse.Commit(PlanDoc.FromJson(step.json), true);
            if (YourHouse.Site != null) { SiteStoreys(); _storey = Mathf.Clamp(_storey, 0, _plan.storeys.Count - 1); Cutaway(); }
            if (!redo && step.things != null) foreach (var (was, _) in step.things) HouseLayout.Apply(was, true);
            _storey = Mathf.Clamp(_storey, 0, _plan.storeys.Count - 1);
            ThingsMoved();
            return true;
        }

        // ------------------------------------------------------------------ every frame

        void PlanUpdate(Keyboard kb, Mouse mouse, bool overPanel, bool ctrl)
        {
            if (_plan == null) PlanEnter();
            // (a frame on which something may be decided: everything is measured afresh for it)
            if (kb.wasUpdatedThisFrame || mouse.leftButton.wasPressedThisFrame || mouse.leftButton.wasReleasedThisFrame) Placed.MeasureAfresh = Time.frameCount;
            // the view: straight down, north up
            bool asking = _ask != null;
            var delta = asking ? Vector2.zero : mouse.delta.ReadValue();
            // (turned with a town building's plan: up the screen is always the plan's north)
            var look = Quaternion.LookRotation(Vector3.down, PF.rotation * Vector3.back); Vector3 sr = look * Vector3.right, su = look * Vector3.up;
            if (mouse.middleButton.isPressed || (mouse.rightButton.isPressed && _drag == null)) _pivot -= (sr * delta.x + su * delta.y) * MetresPerPixel;
            float speed = (kb.leftShiftKey.isPressed ? 16f : 8f) * Time.unscaledDeltaTime;
            if (!ctrl && !asking)
            {
                if (kb.wKey.isPressed) _pivot += su * speed;
                if (kb.sKey.isPressed) _pivot -= su * speed;
                if (kb.aKey.isPressed) _pivot -= sr * speed;
                if (kb.dKey.isPressed) _pivot += sr * speed;
            }
            float wheel = mouse.scroll.ReadValue().y;
            if (!overPanel && !asking && Mathf.Abs(wheel) > 0.1f) _ortho = Mathf.Clamp(_ortho * (wheel > 0 ? 0.88f : 1.13f), 2.5f, 30f);
            var st = PStorey;
            _cam.orthographic = true;
            _cam.orthographicSize = _ortho;
            _cam.transform.SetPositionAndRotation(new Vector3(_pivot.x, PF.m13 + st.z + st.h + 40f, _pivot.z), look);

            if (_drag == null && !asking)
            {
                if (ctrl && kb.zKey.wasPressedThisFrame && !kb.leftShiftKey.isPressed) Say(PlanUndo(false) ? "Undone." : "Nothing to undo.");
                if (ctrl && (kb.yKey.wasPressedThisFrame || (kb.zKey.wasPressedThisFrame && kb.leftShiftKey.isPressed))) Say(PlanUndo(true) ? "Redone." : "Nothing to redo.");
                if (kb.pageUpKey.wasPressedThisFrame && _storey < _plan.storeys.Count - 1) { _storey++; _pivot.y = PStorey.z; Cutaway(); }
                if (kb.pageDownKey.wasPressedThisFrame && _storey > 0) { _storey--; _pivot.y = PStorey.z; Cutaway(); }
                st = PStorey;
            }

            _pUsed = _tUsed = 0;
            var m = PMouse(mouse);
            float tol = 9f * MetresPerPixel;
            bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;

            // ---- what the pointer is on
            PlanDoc.Opening hoverO = null; PlanDoc.Stair hoverS = null; PlanDoc.Hatch hoverH = null; PlanDoc.Room hoverR = null, wallRoom = null; char wallSide = 'N';
            PlanDoc.Lift hoverL = null;
            if (!overPanel && _drag == null && !asking)
            {
                foreach (var o in _plan.openings)
                {
                    if (o.storey != st.id) continue;
                    var r = RectOf(o, tol);
                    if (m.x >= r.x0 && m.x <= r.x1 && m.y >= r.y0 && m.y <= r.y1) { hoverO = o; break; }
                }
                if (hoverO == null) foreach (var s in _plan.stairs) { var f = _plan.Footprint(s); if (s.storey == st.id && m.x >= f.x0 && m.x <= f.x1 && m.y >= f.y0 && m.y <= f.y1) hoverS = s; }
                if (hoverO == null && hoverS == null) foreach (var h in _plan.hatches) { var f = PlanDoc.Footprint(h); if (h.storey == st.id && m.x >= f.x0 && m.x <= f.x1 && m.y >= f.y0 && m.y <= f.y1) hoverH = h; }
                // a lift can be pointed at from any storey (to bring it to this one too)
                if (hoverO == null && hoverS == null && hoverH == null) foreach (var l in _plan.lifts) { var f = PlanDoc.Footprint(l); if (m.x >= f.x0 && m.x <= f.x1 && m.y >= f.y0 && m.y <= f.y1) hoverL = l; }
                float best = _tool == "move" ? tol : 0.75f;
                foreach (var r in _plan.RoomsOn(st.id))
                {
                    if (r.Contains(m.x, m.y)) hoverR = hoverR ?? r;
                    foreach (char side in "NSEW")
                    {
                        float pos = r.Side(side);
                        var (a, b) = r.Span(side);
                        bool ns = side == 'N' || side == 'S';
                        float across = Mathf.Abs((ns ? m.y : m.x) - pos), along = ns ? m.x : m.y;
                        if (along < a - 0.01f || along > b + 0.01f || across > best) continue;
                        // of two rooms sharing a wall, the one the pointer is in
                        if (across < best - 0.001f || r.Contains(m.x, m.y)) { best = across; wallRoom = r; wallSide = side; }
                    }
                }
            }

            // ---- how far the garden goes; and underground, where the house stands overhead
            POutline(PlanDoc.Plot, 2, new Color(0.35f, 0.75f, 0.45f, 0.8f));
            PLabel((PlanDoc.Plot.x0 + PlanDoc.Plot.x1) / 2, PlanDoc.Plot.y1 + 0.5f, "the garden hedge: rooms can reach as far as this", 13, new Color(0.2f, 0.45f, 0.28f));
            if (_plan.Underground(st))
            {
                if (_storey + 1 < _plan.storeys.Count)
                    foreach (var r in _plan.RoomsOn(_plan.storeys[_storey + 1].id)) POutline(PlanDoc.RectOf(r), 1, new Color(0.3f, 0.3f, 0.36f, 0.4f));
                POutline(PlanDoc.Foot, 2, new Color(0.3f, 0.3f, 0.36f, 0.75f));
                if (!_plan.RoomsOn(st.id).Any()) PLabel((PlanDoc.Foot.x0 + PlanDoc.Foot.x1) / 2, (PlanDoc.Foot.y0 + PlanDoc.Foot.y1) / 2, "the house overhead\n(the thin lines are the rooms of the story above)", 15, PInk);
            }

            // ---- the rooms, walls, doors and stairs of this storey
            foreach (var r in _plan.RoomsOn(st.id))
            {
                bool hot = _tool == "move" && _drag == null && r == hoverR && wallRoom == null && hoverO == null && hoverS == null && hoverH == null && hoverL == null;
                PRect(r.x0, r.y0, r.x1, r.y1, r.Outdoor ? new Color(0.5f, 0.9f, 0.6f, hot ? 0.3f : 0.12f) : new Color(1f, 0.6f, 0.85f, hot ? 0.3f : 0.08f));
            }
            if (_plan.ShaftOn(st.id))
            {
                var sh = _plan.Shaft;
                PRect(sh.x0, sh.y0, sh.x1, sh.y1, new Color(0.3f, 0.3f, 0.36f, 0.35f));
                PLabel((sh.x0 + sh.x1) / 2, (sh.y0 + sh.y1) / 2, "Stairs\n(built in)", 15, PInk);
            }
            foreach (var r in _plan.RoomsOn(st.id)) POutline(PlanDoc.RectOf(r), r.Outdoor ? 2 : 4, PInk);
            foreach (var o in _plan.openings)
            {
                if (o.storey != st.id) continue;
                var r = RectOf(o, 0);
                bool bad = _drag == "opening" && o.id == _dragId && _dragProblem != null;
                var c = bad ? PBad : KindColour(o.kind);
                var img = PRect(r.x0, r.y0, r.x1, r.y1, o == hoverO || (o.id == _dragId && _drag == "opening" && !bad) ? PHot : c);
                // (as thick as a wall on screen, and no thinner than you can click)
                float px = 5f;
                if (o.axis == 'y') { img.rectTransform.anchoredPosition -= new Vector2(0, px); img.rectTransform.sizeDelta += new Vector2(0, px * 2); }
                else { img.rectTransform.anchoredPosition -= new Vector2(px, 0); img.rectTransform.sizeDelta += new Vector2(px * 2, 0); }
                if (o.Secret && o.kind != "walkthrough" && o.kind != "panel")
                {
                    // which room it shows its face to
                    float off = (o.flip ? 1 : -1) * 0.22f;
                    if (o.axis == 'y') PRect(o.at - o.w / 2, o.pos + off * 0.4f, o.at + o.w / 2, o.pos + off, new Color(0.66f, 0.4f, 0.95f, 0.55f));
                    else PRect(o.pos + off * 0.4f, o.at - o.w / 2, o.pos + off, o.at + o.w / 2, new Color(0.66f, 0.4f, 0.95f, 0.55f));
                }
            }
            foreach (var s in _plan.stairs)
            {
                int si = _plan.IndexOf(s.storey);
                bool here = s.storey == st.id, above = si == _storey - 1;
                if (!here && !above) continue;
                var f = _plan.Footprint(s);
                bool bad = _drag == "stair" && s.id == _dragId && _dragProblem != null;
                PRect(f.x0, f.y0, f.x1, f.y1, bad ? new Color(1f, 0.25f, 0.3f, 0.5f) : here ? new Color(0.85f, 0.62f, 0.35f, s == hoverS ? 0.8f : 0.5f) : new Color(0.2f, 0.2f, 0.25f, 0.3f));
                POutline(f, 2, s == hoverS ? PHot : PInk);
                string arrow = s.dir == 0 ? "up: north" : s.dir == 1 ? "up: east" : s.dir == 2 ? "up: south" : "up: west";
                PLabel((f.x0 + f.x1) / 2, (f.y0 + f.y1) / 2, here ? "Stairs\n" + arrow : "Stairwell", 14, PInk);
            }
            foreach (var h in _plan.hatches)
            {
                bool here = h.storey == st.id, under = _plan.IndexOf(h.storey) == _storey + 1;
                if (!here && !under) continue;
                var f = PlanDoc.Footprint(h);
                PRect(f.x0, f.y0, f.x1, f.y1, new Color(0.66f, 0.4f, 0.95f, here ? (h == hoverH ? 0.9f : 0.6f) : 0.25f));
                POutline(f, 2, h == hoverH ? PHot : PInk);
                PLabel(h.x, h.y, here ? "Hatch" : "Ladder", 13, PInk);
            }
            foreach (var l in _plan.lifts) DrawLift(l, st, l == hoverL, _drag == "lift" && l.id == _dragId && _dragProblem != null);
            foreach (var r in _plan.RoomsOn(st.id))
                if (r.W * r.D > 3f) PLabel((r.x0 + r.x1) / 2, (r.y0 + r.y1) / 2, $"{r.name}\n{r.W:0.##} × {r.D:0.##} m", r.W > 4 && r.D > 3 ? 18 : 13, PInk);
            foreach (var p in _dragBlockers)
                if (p != null) POutline(PBox(p.Bounds), 3, PBad);

            // ---- the tool in hand
            string tip = Tools.First(t => t.id == _tool).about;
            if (_tool == "move" && !_plan.RoomsOn(st.id).Any()) tip = "Nothing is built on this level yet. Choose New room and drag one out: under the house, or out under the yard.";
            if (asking)
            {
                // what would go, in red, while the box asks
                if (_ask.storey == _storey)
                {
                    foreach (var r in _ask.red) { PRect(r.x0, r.y0, r.x1, r.y1, new Color(1f, 0.25f, 0.3f, 0.28f)); POutline(r, 5, PBad); }
                    foreach (var p in _ask.things) if (p != null) POutline(PBox(p.Bounds), 3, PBad);
                }
                tip = "";
                if (kb.escapeKey.wasPressedThisFrame) AskClose(false);
            }
            else if (_drag != null) PlanDrag(kb, mouse, m, st, shift, ref tip);
            else if ((_tool == "move" || _tool == "lift") && hoverL != null && !overPanel) LiftMoveTool(kb, mouse, m, st, shift, hoverL, ref tip);      // (pointing at a lift with either tool: change that lift)
            else if (_tool == "move") PlanMoveTool(kb, mouse, m, st, shift, overPanel, hoverO, hoverS, hoverH, hoverR, wallRoom, wallSide, ref tip);
            else if (!overPanel) PlanPlaceTool(kb, mouse, m, st, hoverR, wallRoom, wallSide, ref tip);
            PEnd();

            if (_info != null)
                _info.text = $"{st.name}   (Page Up / Page Down: other floors)   ·   {(YourHouse.Site != null ? Street.Plot(YourHouse.Site)?.name + ", on the street" : YourHouse.On ? "Your house" : "The house as built")}\n{tip}" +
                             "\nMiddle-drag, right-drag or W A S D moves the view · wheel zooms · Ctrl+Z undo · Ctrl+Y redo" +
                             $" · {Controls.Describe(Controls.Get("build")[0])} or Esc leaves build mode" +
                             (Time.unscaledTime < _sayUntil ? "\n" + _said : "");
        }

        // ------------------------------------------------------------------ asking before anything is taken out

        static string Plural(int n, string one, string many) => n == 1 ? "1 " + one : n + " " + many;

        /// <summary>The things by name, the same ones counted together: "Desk, Chair ×4, Rug".</summary>
        string Named(List<Placed> things, int most = 14)
        {
            var names = new List<string>(); var count = new Dictionary<string, int>();
            foreach (var p in things)
            {
                if (p == null || (p.key != null && p.key.Contains("/"))) continue;      // (a board's pieces are part of the board)
                string n = NameOfThing(p);
                if (count.ContainsKey(n)) count[n]++; else { count[n] = 1; names.Add(n); }
            }
            var said = names.Take(most).Select(n => count[n] > 1 ? $"{n} ×{count[n]}" : n).ToList();
            if (names.Count > most) said.Add($"and {names.Count - most} more kinds of thing");
            return string.Join(", ", said);
        }

        /// <summary>What a thing is called: its name in the builder's list if it came from there, else the house's name for it.</summary>
        string NameOfThing(Placed p)
        {
            string id = p.catalogueId;
            if (!string.IsNullOrEmpty(id) && id.StartsWith("clone:") && Placed.All.TryGetValue(id.Substring(6), out var original) && original != null && original != p) return NameOfThing(original);
            if (!string.IsNullOrEmpty(id) && !id.StartsWith("clone:"))
            {
                if (id.Contains("#photo=")) return "Printed photo";
                int cut = id.IndexOfAny(new[] { '@', '#' });
                string model = cut < 0 ? id : id.Substring(0, cut);
                var it = _catalogue.FirstOrDefault(c => c.id == model);
                if (!string.IsNullOrEmpty(it.name)) return char.ToUpperInvariant(it.name[0]) + it.name.Substring(1);
            }
            string n = string.IsNullOrEmpty(p.label) ? (id ?? "thing").Replace('_', ' ') : p.label;
            return char.ToUpperInvariant(n[0]) + n.Substring(1);
        }

        static int Whole(List<Placed> things) => things.Count(p => p != null && !(p.key != null && p.key.Contains("/")));

        /// <summary>Taking things out is always done to your house: if the house as built is showing, yours comes back first.</summary>
        void EnsureYours()
        {
            if (YourHouse.On || YourHouse.Doc == null) return;
            YourHouse.Commit(YourHouse.Doc, true);
            _plan = YourHouse.Editable();
            _storey = Mathf.Clamp(_storey, 0, _plan.storeys.Count - 1);
            FillTabs();
        }

        /// <summary>Asks, with a box, before the plan becomes "after". lead: how the things are spoken of ("in it").</summary>
        void AskTakeOut(string title, string detail, string lead, string undo, string keep, string go, List<PlanDoc.Rect4> red, PlanDoc after, string said, Action then = null)
        {
            var before = _plan;
            AskOpen(new Ask
            {
                title = title, detail = detail, lead = lead, undo = undo, keep = keep, go = go, red = red ?? new List<PlanDoc.Rect4>(), storey = _storey,
                things = YourHouse.ThingsLost(_plan, after),
                yes = () =>
                {
                    if (_plan != before) return;      // (the plan changed under the box: nothing is done)
                    string was = _plan.ToJson();
                    var gone = YourHouse.ThingsLost(_plan, after);
                    _plan = after;
                    _inWallsBefore = null;
                    PlanCommit(was, said + (gone.Count > 0 ? $" {Plural(Whole(gone), "thing", "things")} went with it." : ""), null, gone);
                    then?.Invoke();
                },
            });
        }

        void AskOpen(Ask a)
        {
            AskClose(false);
            if (_canvas == null) return;
            _ask = a;
            var root = new GameObject("Ask").AddComponent<RectTransform>();
            root.SetParent(_canvas.transform, false);
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero;
            _askGo = root.gameObject;
            var nowhere = new Navigation { mode = Navigation.Mode.None };
            // the plan dims; clicking anywhere on it keeps everything
            var dim = new GameObject("Dim").AddComponent<Image>();
            dim.transform.SetParent(root, false);
            dim.color = new Color(0.10f, 0.02f, 0.09f, 0.62f);
            dim.rectTransform.anchorMin = Vector2.zero; dim.rectTransform.anchorMax = Vector2.one; dim.rectTransform.offsetMin = dim.rectTransform.offsetMax = Vector2.zero;
            var away = dim.gameObject.AddComponent<UnityEngine.UI.Button>();
            away.transition = Selectable.Transition.None; away.navigation = nowhere;
            away.onClick.AddListener(() => AskClose(false));
            // the card
            var card = new GameObject("Card").AddComponent<Image>();
            card.transform.SetParent(root, false);
            card.color = new Color(0.33f, 0.11f, 0.31f, 0.98f);
            var crt = card.rectTransform;
            // (beside what it asks about, not on top of it: the red outline stays in view)
            float cardX = 0.5f;
            if (a.red.Count > 0 && a.storey == _storey && _cam != null)
            {
                float x0 = a.red.Min(r => r.x0), x1 = a.red.Max(r => r.x1), y0 = a.red.Min(r => r.y0), y1 = a.red.Max(r => r.y1);
                float f = PScreen((x0 + x1) / 2, (y0 + y1) / 2).x / Mathf.Max(1, Screen.width);
                if (f > 0.24f && f < 0.76f) cardX = f < 0.5f ? 0.75f : 0.25f;
            }
            crt.anchorMin = crt.anchorMax = new Vector2(cardX, 0.58f); crt.pivot = new Vector2(0.5f, 0.5f); crt.sizeDelta = new Vector2(860, 100);
            var col = card.gameObject.AddComponent<VerticalLayoutGroup>();
            col.padding = new RectOffset(44, 44, 40, 36); col.spacing = 14;
            col.childControlWidth = true; col.childControlHeight = true; col.childForceExpandWidth = true; col.childForceExpandHeight = false;
            card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var stripe = new GameObject("Stripe").AddComponent<Image>();
            stripe.transform.SetParent(card.transform, false);
            stripe.color = PBad; stripe.raycastTarget = false;
            stripe.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            stripe.rectTransform.anchorMin = new Vector2(0, 1); stripe.rectTransform.anchorMax = new Vector2(1, 1); stripe.rectTransform.pivot = new Vector2(0.5f, 1);
            stripe.rectTransform.offsetMin = new Vector2(0, -8); stripe.rectTransform.offsetMax = Vector2.zero;
            Text Line(string name, string s, int size, Color c, FontStyle style = FontStyle.Normal)
            {
                var t = new GameObject(name).AddComponent<Text>();
                t.transform.SetParent(card.transform, false);
                t.font = _font; t.fontSize = size; t.color = c; t.fontStyle = style; t.text = s; t.raycastTarget = false;
                t.alignment = TextAnchor.UpperLeft; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.lineSpacing = 1.1f;
                return t;
            }
            Line("Title", a.title, 34, new Color(1f, 0.95f, 0.98f), FontStyle.Bold);
            if (!string.IsNullOrEmpty(a.detail)) Line("Detail", a.detail, 24, Ink);
            int n = Whole(a.things);
            if (n > 0)
            {
                Line("Count", $"{Plural(n, "thing", "things")} {a.lead ?? "there"} {(n == 1 ? "goes" : "go")} with it:", 24, Ink);
                Line("Things", Named(a.things), 22, new Color(1f, 0.78f, 0.9f));
            }
            else if (a.lead != null) Line("Count", $"Nothing is standing {a.lead}: no furniture goes.", 24, Ink);
            Line("Undo", a.undo, 22, new Color(0.72f, 1f, 0.82f));
            var row = new GameObject("Buttons").AddComponent<RectTransform>();
            row.SetParent(card.transform, false);
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 28; hl.padding = new RectOffset(0, 0, 14, 0);
            hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = true; hl.childForceExpandHeight = true;
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 82;
            var keep = Button(row, a.keep, () => AskClose(false));
            keep.name = "Keep";
            keep.GetComponent<Image>().color = new Color(0.56f, 0.33f, 0.56f, 1f);
            var go = Button(row, a.go, () => AskClose(true));
            go.name = "Go";
            go.GetComponent<Image>().color = new Color(0.84f, 0.17f, 0.28f, 1f);
            foreach (var b in new[] { keep, go })
            {
                b.GetComponent<UnityEngine.UI.Button>().navigation = nowhere;
                var t = b.GetComponentInChildren<Text>();
                t.fontSize = 25; t.resizeTextForBestFit = true; t.resizeTextMinSize = 16; t.resizeTextMaxSize = 25;
                t.rectTransform.offsetMin = new Vector2(12, 0); t.rectTransform.offsetMax = new Vector2(-12, 0);
            }
            // (Enter must do nothing: no button is ever the chosen one)
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        void AskClose(bool yes)
        {
            var a = _ask;
            _ask = null;
            if (_askGo != null) Destroy(_askGo);
            _askGo = null;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            if (a == null) return;
            if (yes) a.yes?.Invoke(); else Say("Nothing was taken out.");
        }

        void AskOpeningOut(PlanDoc.Opening o)
        {
            EnsureYours();
            var after = PlanDoc.FromJson(_plan.ToJson());
            if (after.openings.RemoveAll(x => x.id == o.id) == 0) return;
            string name = PlanOps.NameOf(o.kind), low = name.ToLowerInvariant();
            string what = o.Secret ? $"The {low} {PlanOps.Where(_plan, o)}. The wall closes up where it was." : $"The {low} {PlanOps.Where(_plan, o)}.{(o.IsWindow ? "" : " The wall closes up where it was.")}";
            AskTakeOut($"Take this {low} out?", what, null, "Ctrl+Z brings it back.", $"Keep the {low}", "Take it out", new List<PlanDoc.Rect4> { RectOf(o, 0.2f) }, after, $"{name} taken out. Ctrl+Z brings it back.");
        }

        void AskStairsOut(PlanDoc.Stair s)
        {
            EnsureYours();
            var after = PlanDoc.FromJson(_plan.ToJson());
            if (after.stairs.RemoveAll(x => x.id == s.id) == 0) return;
            int at = _plan.IndexOf(s.storey);
            string up = at >= 0 && at + 1 < _plan.storeys.Count ? _plan.storeys[at + 1].name.ToLowerInvariant() : "story above";
            AskTakeOut("Take these stairs out?", $"The flight from the {_plan.storeys[Mathf.Max(0, at)].name.ToLowerInvariant()} up to the {up}. The floor closes over where they came up.", null, "Ctrl+Z brings them back.",
                "Keep the stairs", "Take them out", new List<PlanDoc.Rect4> { _plan.Footprint(s) }, after, "Stairs taken out. Ctrl+Z brings them back.");
        }

        void AskHatchOut(PlanDoc.Hatch h)
        {
            EnsureYours();
            var after = PlanDoc.FromJson(_plan.ToJson());
            if (after.hatches.RemoveAll(x => x.id == h.id) == 0) return;
            int at = _plan.IndexOf(h.storey);
            var up = _plan.RoomAt(h.storey, h.x, h.y); var down = at > 0 ? _plan.RoomAt(_plan.storeys[at - 1].id, h.x, h.y) : null;
            AskTakeOut("Take this hatch out?", $"The secret hatch in the floor of the {(up != null ? up.name : "room")}, with its ladder down to the {(down != null ? down.name : "room below")}. The floor closes over.", null, "Ctrl+Z brings it back.",
                "Keep the hatch", "Take it out", new List<PlanDoc.Rect4> { PlanDoc.Footprint(h) }, after, "Hatch taken out. Ctrl+Z brings it back.");
        }

        void AskWallOut(PlanDoc.Room wallRoom, char wallSide)
        {
            EnsureYours();
            var after = PlanDoc.FromJson(_plan.ToJson());
            var room = after.rooms.FirstOrDefault(r => r.id == wallRoom.id);
            if (room == null) return;
            var line = PlanOps.LineOf(after, room, wallSide);
            string a = line.sides.Count > 0 ? line.sides[0].room.name : "room", b = line.sides.Count > 1 ? line.sides[1].room.name : "room";
            var red = new List<PlanDoc.Rect4>();
            foreach (var (r, s) in line.sides) { var (la, lb) = r.Span(s); red.Add(line.axis == 'x' ? new PlanDoc.Rect4(line.pos - 0.12f, la, line.pos + 0.12f, lb) : new PlanDoc.Rect4(la, line.pos - 0.12f, lb, line.pos + 0.12f)); }
            string no = PlanOps.Merge(after, line);
            if (no != null) { Say(no); return; }
            // (nothing on the floor may end up inside a wall of the room they become)
            var mine = _plan;
            _inWallsBefore = InWalls(mine);
            _plan = after; no = PlanProblem(); _plan = mine;
            _dragBlockers.Clear(); _inWallsBefore = null;
            if (no != null) { Say(no); return; }
            int strays = PlanDoc.FromJson(after.ToJson()).DropStrays();
            AskTakeOut("Take this wall out?", $"The {a} and the {b} become one room, the {a}." + (strays > 0 ? $" {Plural(strays, "door or window", "doors or windows")} in the wall {(strays == 1 ? "goes" : "go")} with it." : "") + " Nothing standing in either room is touched.",
                null, "Ctrl+Z brings the wall back.", "Keep the wall", "Take it out", red, after, "Wall taken out: one room now. Ctrl+Z brings it back.");
        }

        /// <summary>Alt+Delete on a wall: only the stretch from a to b comes out.</summary>
        void AskSegmentOut(float from, float to, PlanDoc.Room wallRoom, char wallSide)
        {
            EnsureYours();
            var after = PlanDoc.FromJson(_plan.ToJson());
            var room = after.rooms.FirstOrDefault(r => r.id == wallRoom.id);
            if (room == null) return;
            var seg = PlanOps.Segment(after, PlanOps.LineOf(after, room, wallSide), (from + to) / 2f);
            string no = PlanOps.BuiltIn(after, seg);
            if (no != null) { Say(no); return; }
            var names = seg.sides.Select(x => x.room.name).Distinct().ToList();
            var cut = new List<string>();
            no = PlanOps.MergeSegment(after, seg, cut);
            if (no != null) { Say(no); return; }
            var mine = _plan;
            _inWallsBefore = InWalls(mine);
            _plan = after; no = PlanProblem(); _plan = mine;
            _dragBlockers.Clear(); _inWallsBefore = null;
            if (no != null) { Say(no); return; }
            var red = new List<PlanDoc.Rect4> { seg.axis == 'x' ? new PlanDoc.Rect4(seg.pos - 0.12f, seg.a, seg.pos + 0.12f, seg.b) : new PlanDoc.Rect4(seg.a, seg.pos - 0.12f, seg.b, seg.pos + 0.12f) };
            int strays = PlanDoc.FromJson(after.ToJson()).DropStrays();
            string who = names.Count == 2 ? (names[0] == names[1] ? $"the two parts of the {names[0]}" : $"the {names[0]} and the {names[1]}") : "the rooms either side";
            string cuts = cut.Count == 0 ? "" : $" The {string.Join(" and the ", cut.Select(c => c.ToLowerInvariant()))} {(cut.Count == 1 ? "runs" : "run")} on past it, so {(cut.Count == 1 ? "it is" : "they are")} cut where the stretch ends (a room is a rectangle) and only the part beside the stretch joins in; the rest of the wall stays.";
            AskTakeOut("Take this stretch of wall out?", $"{seg.b - seg.a:0.##} m of wall comes out and {who} open into each other there.{cuts}" + (strays > 0 ? $" {Plural(strays, "door or window", "doors or windows")} in it {(strays == 1 ? "goes" : "go")} with it." : "") + " Nothing standing in the rooms is touched.",
                null, "Ctrl+Z brings it back.", "Keep it", "Take it out", red, after, "That stretch of wall is out. Ctrl+Z brings it back.");
        }

        void AskRoomOut(PlanDoc.Room room)
        {
            EnsureYours();
            var after = PlanDoc.FromJson(_plan.ToJson());
            if (after.rooms.RemoveAll(r => r.id == room.id) == 0) return;
            int stairs = after.stairs.RemoveAll(s => PlanOps.StairProblem(after, s) != null);
            int hatches = after.hatches.RemoveAll(h => PlanOps.HatchProblem(after, h) != null);
            int lifts = after.lifts.RemoveAll(l => PlanOps.LiftProblem(after, l) != null);
            int strays = PlanDoc.FromJson(after.ToJson()).DropStrays();
            var with = new List<string>();
            if (strays > 0) with.Add(Plural(strays, "door or window", "doors and windows"));
            if (stairs > 0) with.Add(stairs == 1 ? "the stairs that need it" : $"{stairs} flights of stairs that need it");
            if (hatches > 0) with.Add(hatches == 1 ? "a hatch that needs it" : $"{hatches} hatches that need it");
            if (lifts > 0) with.Add(lifts == 1 ? "the elevator that stands in it" : $"{lifts} elevators that stand in it");
            string low = room.name;
            AskTakeOut($"Take the {low} out of the house?", $"Its walls, floor and ceiling go" + (with.Count > 0 ? ", and with them " + string.Join(", ", with) : "") + ".", "in it",
                "Ctrl+Z brings the room and all of it back.", $"Keep the {low}", "Take it out", new List<PlanDoc.Rect4> { PlanDoc.RectOf(room) }, after, "Room taken out. Ctrl+Z brings it back, with everything that was in it.");
        }

        void AskStoreyOff(bool top)
        {
            EnsureYours();
            var after = PlanDoc.FromJson(_plan.ToJson());
            var st = top ? _plan.storeys[_plan.storeys.Count - 1] : _plan.storeys[0];
            string no = top ? PlanOps.RemoveTopStorey(after) : PlanOps.RemoveBottomStorey(after);
            if (no != null) { Say(no); return; }
            int rooms = _plan.RoomsOn(st.id).Count();
            string low = st.name;
            _storey = top ? _plan.storeys.Count - 1 : 0; _pivot.y = PStorey.z; Cutaway();
            AskTakeOut(top ? $"Take the {low} off the house?" : $"Fill the {low} in?",
                (rooms > 0 ? $"Its {Plural(rooms, "room", "rooms")} go" : "It has no rooms yet; the level itself goes") + (top ? ", with the stairs up to it and any hatch in its floor." : ", with the stairs up out of it and any hatch down into it.")
                    + (_plan.lifts.Any(l => (top ? l.to : l.from) == st.id) ? " An elevator that reaches it stops a story short (one that served only two stories goes)." : ""),
                rooms > 0 ? "on it" : null, "Ctrl+Z brings the story and all of it back.", $"Keep the {low}", top ? "Take it off" : "Fill it in",
                _plan.RoomsOn(st.id).Select(PlanDoc.RectOf).ToList(), after, top ? "Story taken off. Ctrl+Z brings it back, with everything that was on it." : "Level filled in. Ctrl+Z brings it back, with everything that was in it.",
                () => { _storey = top ? _plan.storeys.Count - 1 : 0; _pivot.y = PStorey.z; Cutaway(); });
        }

        void AskStartAgain()
        {
            if (YourHouse.Doc == null) { Say("Nothing has been changed yet."); return; }
            EnsureYours();
            var after = PlanDoc.Built();
            after.DropStrays();
            if (after.ToJson() == _plan.ToJson()) { Say("Your house is already the same as the built one."); return; }
            var mine = _plan; var built = PlanDoc.Built();
            int newRooms = mine.rooms.Count(r => built.rooms.All(x => x.id != r.id)), goneRooms = built.rooms.Count(r => mine.rooms.All(x => x.id != r.id));
            int storeys = mine.storeys.Count - built.storeys.Count;
            var parts = new List<string>();
            if (storeys > 0) parts.Add(Plural(storeys, "story you added", "stories you added"));
            if (newRooms > 0) parts.Add(Plural(newRooms, "room you made", "rooms you made"));
            if (goneRooms > 0) parts.Add(Plural(goneRooms, "room you took out comes back", "rooms you took out come back"));
            AskTakeOut("Start again from the house as built?",
                "Every change you have made to the walls, rooms, doors, windows, stairs, elevators and secret doors is undone" + (parts.Count > 0 ? ": " + string.Join(", ", parts) : "") + ". How the rooms are decorated and furnished stays.",
                Whole(YourHouse.ThingsLost(mine, after)) > 0 ? "in rooms the built house doesn't have" : null,
                "Ctrl+Z brings your house back, with everything in it.", "Keep my house", "Start again",
                mine.rooms.Where(r => r.storey == PStorey.id && built.rooms.All(x => x.id != r.id)).Select(PlanDoc.RectOf).ToList(), after,
                "Your house is the same as the built one again. Ctrl+Z brings your changes back.",
                () => { _storey = Mathf.Min(_storey, _plan.storeys.Count - 1); _pivot.y = PStorey.z; Cutaway(); });
        }

        void BeginDrag(string what, Vector2 m)
        {
            _drag = what;
            _dragBase = Before();
            _dragDoors = null;
            _dragFrom = m;
            _dragProblem = null;
            _inWallsBefore = InWalls(_plan);
            _dragBlockers.Clear();
        }

        /// <summary>Each frame of a drag starts from the plan as it was when the drag began. A wall moved, a room drawn
        /// or a room divided is worked out afresh from that (read back from its text); a door, stairs, a lift or a hatch
        /// only moves, so it is simply put where the pointer now is, and the plan is not read again (a lift's doors,
        /// which a glass lift turns to face the wall it snaps to, are put back as they were).</summary>
        void DragAfresh()
        {
            if (_drag == "wall" || _drag == "room" || _drag == "divide") { _plan = PlanDoc.FromJson(_dragBase); return; }
            if (_drag == "lift" && _dragDoors != null)
            {
                var l = _plan.lifts.FirstOrDefault(x => x.id == _dragId);
                if (l != null) { l.doors.Clear(); foreach (var kv in _dragDoors) l.doors[kv.Key] = kv.Value; }
            }
        }
        Dictionary<string, char> _dragDoors;

        void EndDrag(bool keep, string said, List<(string key, Vector3 by)> hung = null)
        {
            string before = _dragBase;
            _drag = null; _dragId = null;
            _dragBlockers.Clear();
            if (!keep || _plan.ToJson() == before) { _plan = PlanDoc.FromJson(before); if (!keep && said != null) Say(said); return; }
            PlanCommit(before, said, hung);
        }

        // ------------------------------------------------------------------ the Move tool

        void PlanMoveTool(Keyboard kb, Mouse mouse, Vector2 m, PlanDoc.Storey st, bool shift, bool overPanel,
            PlanDoc.Opening hoverO, PlanDoc.Stair hoverS, PlanDoc.Hatch hoverH, PlanDoc.Room hoverR, PlanDoc.Room wallRoom, char wallSide, ref string tip)
        {
            if (overPanel) return;
            bool del = kb.deleteKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame;
            bool press = mouse.leftButton.wasPressedThisFrame;
            if (hoverO != null)
            {
                string name = PlanOps.NameOf(hoverO.kind);
                tip = $"{name}, {hoverO.w:0.0#} m wide{(hoverO.locked ? ", locked" : "")}.  Drag to slide it along · [ and ] narrower and wider" +
                      (hoverO.kind == "door" || hoverO.kind == "bookcase" || hoverO.kind == "mirror" || hoverO.kind == "panel" ? " · F: hinge on the other side" : "") +
                      (hoverO.kind == "bookcase" || hoverO.kind == "mirror" ? " · V: face the other room" : "") +
                      (hoverO.kind == "window" ? " · U and J taller and shorter" : "") + " · Delete takes it out";
                if (hoverO.facade && YourHouse.TownSite) { tip = $"{name} in the building's front: it is where the outside has it, so it stays as it is."; if (del || press) Say(tip); return; }
                string before = Before();
                if (del) { AskOpeningOut(hoverO); return; }
                if (kb.fKey.wasPressedThisFrame) { hoverO.hingeB = !hoverO.hingeB; PlanCommit(before, "Hinged on the other side."); return; }
                if (kb.vKey.wasPressedThisFrame && hoverO.Secret) { hoverO.flip = !hoverO.flip; PlanCommit(before, "It faces the other room now."); return; }
                float grow = kb.rightBracketKey.wasPressedThisFrame ? 0.1f : kb.leftBracketKey.wasPressedThisFrame ? -0.1f : 0;
                if (grow != 0)
                {
                    float was = hoverO.w;
                    hoverO.w = Mathf.Clamp(Mathf.Round((hoverO.w + grow) * 10f) / 10f, 0.6f, 6f);
                    string no = PlanOps.CantPlace(_plan, hoverO);
                    if (no != null || hoverO.w == was) { hoverO.w = was; Say(no ?? "That is as far as it goes."); }
                    else PlanCommit(before, $"{name}: {hoverO.w:0.0} m wide.");
                    return;
                }
                if (hoverO.kind == "window" && (kb.uKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame))
                {
                    hoverO.zt = Mathf.Clamp(hoverO.zt + (kb.uKey.wasPressedThisFrame ? 0.1f : -0.1f), hoverO.zb + 0.4f, st.h - 0.15f);
                    PlanCommit(before, $"Window: {hoverO.zt - hoverO.zb:0.0} m tall.");
                    return;
                }
                if (press) { BeginDrag("opening", m); _dragId = hoverO.id; }
                return;
            }
            if (hoverS != null)
            {
                tip = "Stairs up to the next story.  Drag to move them · R turns them · Delete takes them out";
                string before = Before();
                if (del) { AskStairsOut(hoverS); return; }
                if (kb.rKey.wasPressedThisFrame)
                {
                    hoverS.dir = (hoverS.dir + 1) % 4;
                    _inWallsBefore = InWalls(PlanDoc.FromJson(before));
                    string no = PlanProblem();
                    _dragBlockers.Clear();
                    if (no != null) { _plan = PlanDoc.FromJson(before); Say(no); } else PlanCommit(before, "Turned.");
                    return;
                }
                if (press) { BeginDrag("stair", m); _dragId = hoverS.id; _dragFrom = m - new Vector2(hoverS.x, hoverS.y); }
                return;
            }
            if (hoverH != null)
            {
                tip = "A secret hatch in the floor, with a ladder down.  Drag to move it · Delete takes it out";
                string before = Before();
                if (del) { AskHatchOut(hoverH); return; }
                if (press) { BeginDrag("hatch", m); _dragId = hoverH.id; _dragFrom = m - new Vector2(hoverH.x, hoverH.y); }
                return;
            }
            if (wallRoom != null)
            {
                var whole = PlanOps.LineOf(_plan, wallRoom, wallSide);
                bool alt = kb.leftAltKey.isPressed || kb.rightAltKey.isPressed;
                float along = whole.axis == 'x' ? m.y : m.x;
                var seg = PlanOps.Segment(_plan, whole, along);
                bool part = PlanOps.IsPart(seg, whole);
                if (alt && part)
                {
                    if (whole.axis == 'x') PRect(whole.pos, whole.a, whole.pos, whole.b, PDim, 1); else PRect(whole.a, whole.pos, whole.b, whole.pos, PDim, 1);
                    if (seg.axis == 'x') PRect(seg.pos, seg.a, seg.pos, seg.b, PHot, 4); else PRect(seg.a, seg.pos, seg.b, seg.pos, PHot, 4);
                    tip = $"Just this stretch of the wall ({seg.b - seg.a:0.##} m).  Alt+drag moves only it, if the rooms either side end where it does · Alt+Delete takes only it out (opens the rooms either side into each other here)";
                    if (del) { AskSegmentOut(seg.a, seg.b, wallRoom, wallSide); return; }
                    if (press)
                    {
                        string no = PlanOps.BuiltIn(_plan, seg) ?? PlanOps.CantMoveAlone(seg);
                        if (no != null) { Say(no); return; }
                        BeginDrag("wall", m);
                        _dragRoom = wallRoom.id; _dragSide = wallSide; _dragPos0 = seg.pos; _dragAll = false; _dragSeg = true; _dragAlong = (seg.a + seg.b) / 2f;
                    }
                    return;
                }
                foreach (var (r, s) in whole.sides)
                {
                    var (a, b) = r.Span(s);
                    if (whole.axis == 'x') PRect(whole.pos, a, whole.pos, b, PHot, 3); else PRect(a, whole.pos, b, whole.pos, PHot, 3);
                }
                tip = "A wall.  Drag to move it (the rooms either side change together; what hangs on it goes with it) · Shift+drag: the same wall on every story · Delete takes it out (two rooms become one)"
                    + (part ? "\nHold Alt to pick just the stretch of it under the pointer." : "");
                if (del) { AskWallOut(wallRoom, wallSide); return; }
                if (press)
                {
                    string no = PlanOps.BuiltIn(_plan, whole);
                    if (no != null) { Say(no); return; }
                    BeginDrag("wall", m);
                    _dragRoom = wallRoom.id; _dragSide = wallSide; _dragPos0 = whole.pos; _dragAll = shift; _dragSeg = false;
                }
                return;
            }
            if (hoverR != null)
            {
                tip = $"{hoverR.name}.  N: another name · O: {(hoverR.Outdoor ? "make it an indoor room" : "make it outdoors (a terrace)")} · T: skirting and cornice {(hoverR.trim ? "off" : "on")} · Delete takes the room out, with what is in it (it asks first)\nDrag its walls to change its size. Paint it in Decorate.";
                string before = Before();
                if (kb.nKey.wasPressedThisFrame)
                {
                    int at = Array.IndexOf(RoomNames, hoverR.name);
                    hoverR.name = RoomNames[(at + (shift ? RoomNames.Length - 1 : 1) + RoomNames.Length) % RoomNames.Length];
                    PlanCommit(before, $"It is the {hoverR.name.ToLowerInvariant()} now. (N again for the next name, Shift+N for the one before.)");
                }
                else if (kb.oKey.wasPressedThisFrame)
                {
                    hoverR.kind = hoverR.Outdoor ? "room" : "outdoor";
                    _inWallsBefore = null;
                    string no = PlanOps.Problem(_plan);
                    if (no != null) { _plan = PlanDoc.FromJson(before); Say(no); } else PlanCommit(before, hoverR.Outdoor ? "Outdoors now: no walls or ceiling." : "Indoors now.");
                }
                else if (kb.tKey.wasPressedThisFrame) { hoverR.trim = !hoverR.trim; PlanCommit(before, hoverR.trim ? "Skirting and cornice on." : "Skirting and cornice off."); }
                else if (del) AskRoomOut(hoverR);
            }
        }

        // ------------------------------------------------------------------ dragging

        void PlanDrag(Keyboard kb, Mouse mouse, Vector2 m, PlanDoc.Storey st, bool shift, ref string tip)
        {
            bool cancel = kb.escapeKey.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame;
            bool release = !mouse.leftButton.isPressed;
            var hung = new List<(string key, Vector3 by)>();
            DragAfresh();
            switch (_drag)
            {
                case "wall":
                {
                    var room = _plan.rooms.FirstOrDefault(r => r.id == _dragRoom);
                    if (room == null) { EndDrag(false, null); return; }
                    float to = PlanDoc.Snap(_dragSide == 'E' || _dragSide == 'W' ? m.x : m.y);
                    float by = to - _dragPos0;
                    var lines = MoveWall(room, _dragSide, to, _dragAll, hung, _dragSeg ? _dragAlong : float.NaN);
                    foreach (var l in lines)
                        if (l.storey == st.id)
                        {
                            if (l.axis == 'x') PRect(to, l.a, to, l.b, _dragProblem != null ? PBad : PGood, 3); else PRect(l.a, to, l.b, to, _dragProblem != null ? PBad : PGood, 3);
                        }
                    tip = _dragProblem ?? $"Moving the wall {Mathf.Abs(by):0.##} m{(_dragAll ? " on every story" : "")}. Let go to build it · right-click or Esc: leave it where it was";
                    if (cancel) { EndDrag(false, null); return; }
                    if (release) EndDrag(_dragProblem == null, _dragProblem ?? (hung.Count > 0 ? $"Wall moved, and {hung.Count} thing{(hung.Count == 1 ? "" : "s")} hanging on it." : "Wall moved."), hung);
                    return;
                }
                case "opening":
                {
                    var o = _plan.openings.FirstOrDefault(x => x.id == _dragId);
                    if (o == null) { EndDrag(false, null); return; }
                    o.at = Mathf.Round((o.axis == 'y' ? m.x : m.y) * 8f) / 8f;
                    _dragProblem = PlanOps.CantPlace(_plan, o);
                    tip = _dragProblem ?? "Let go to set it there · right-click or Esc: leave it where it was";
                    if (cancel) { EndDrag(false, null); return; }
                    if (release) EndDrag(_dragProblem == null, _dragProblem ?? PlanOps.NameOf(o.kind) + " moved.");
                    return;
                }
                case "stair":
                {
                    var s = _plan.stairs.FirstOrDefault(x => x.id == _dragId);
                    if (s == null) { EndDrag(false, null); return; }
                    if (kb.rKey.wasPressedThisFrame) { _stairDir = (s.dir + 1) % 4; var b = PlanDoc.FromJson(_dragBase); b.stairs.First(x => x.id == _dragId).dir = _stairDir; _dragBase = b.ToJson(); s.dir = _stairDir; }
                    s.x = PlanDoc.Snap(m.x - _dragFrom.x); s.y = PlanDoc.Snap(m.y - _dragFrom.y);
                    _dragProblem = PlanProblem();
                    tip = _dragProblem ?? "Let go to build them there · right-click or Esc: leave them where they were";
                    if (cancel) { EndDrag(false, null); return; }
                    if (release) EndDrag(_dragProblem == null, _dragProblem ?? "Stairs moved.");
                    return;
                }
                case "lift":
                {
                    var l = _plan.lifts.FirstOrDefault(x => x.id == _dragId);
                    if (l == null) { EndDrag(false, null); return; }
                    l.x = PlanDoc.Snap(m.x - _dragFrom.x); l.y = PlanDoc.Snap(m.y - _dragFrom.y);
                    if (l.kind == "glass") SnapToWall(_plan, l, st.id);
                    _dragProblem = PlanProblem();
                    tip = _dragProblem ?? "Let go to build it there · right-click or Esc: leave it where it was";
                    if (cancel) { EndDrag(false, null); return; }
                    if (release) EndDrag(_dragProblem == null, _dragProblem ?? "Lift moved.");
                    return;
                }
                case "hatch":
                {
                    var h = _plan.hatches.FirstOrDefault(x => x.id == _dragId);
                    if (h == null) { EndDrag(false, null); return; }
                    h.x = PlanDoc.Snap(m.x - _dragFrom.x); h.y = PlanDoc.Snap(m.y - _dragFrom.y);
                    _dragProblem = PlanProblem();
                    tip = _dragProblem ?? "Let go to set it there · right-click or Esc: leave it where it was";
                    if (cancel) { EndDrag(false, null); return; }
                    if (release) EndDrag(_dragProblem == null, _dragProblem ?? "Hatch moved.");
                    return;
                }
                case "room":
                {
                    float x0 = PlanDoc.Snap(_dragFrom.x), y0 = PlanDoc.Snap(_dragFrom.y), x1 = PlanDoc.Snap(m.x), y1 = PlanDoc.Snap(m.y);
                    bool big = Mathf.Abs(x1 - x0) >= 1f && Mathf.Abs(y1 - y0) >= 1f;
                    if (big) PlanOps.NewRoom(_plan, st.id, x0, y0, x1, y1);
                    _dragProblem = big ? PlanProblem() : "Drag it out to at least a meter each way.";
                    var c = _dragProblem != null ? PBad : PGood;
                    PRect(x0, y0, x1, y1, new Color(c.r, c.g, c.b, 0.25f));
                    POutline(new PlanDoc.Rect4(Mathf.Min(x0, x1), Mathf.Min(y0, y1), Mathf.Max(x0, x1), Mathf.Max(y0, y1)), 3, c);
                    PLabel((x0 + x1) / 2, (y0 + y1) / 2, $"{Mathf.Abs(x1 - x0):0.##} × {Mathf.Abs(y1 - y0):0.##} m", 16, PInk);
                    tip = _dragProblem ?? "Let go to build the room · right-click or Esc: never mind";
                    if (cancel) { EndDrag(false, null); return; }
                    if (release) EndDrag(_dragProblem == null, big ? _dragProblem ?? "A new room. Give it a door (Door, then click one of its walls); N names it in Move and change." : null);
                    return;
                }
                case "divide":
                {
                    var room = _plan.rooms.FirstOrDefault(r => r.id == _dragRoom);
                    if (room == null) { EndDrag(false, null); return; }
                    var d = m - _dragFrom;
                    bool wallAtX = Mathf.Abs(d.y) > Mathf.Abs(d.x);      // dragging up or down draws a wall running north-south
                    float c = PlanDoc.Snap(wallAtX ? _dragFrom.x : _dragFrom.y);
                    bool far = d.magnitude > 0.4f;
                    string no = null;
                    if (far) PlanOps.Divide(_plan, room, wallAtX, c, out no);
                    _dragProblem = !far ? "Drag across the room, the way the wall should run." : no ?? PlanProblem();
                    var col = _dragProblem != null ? PBad : PGood;
                    if (far) { if (wallAtX) PRect(c, room.y0, c, room.y1, col, 3); else PRect(room.x0, c, room.x1, c, col, 3); }
                    tip = _dragProblem ?? "Let go to build the wall · right-click or Esc: never mind";
                    if (cancel) { EndDrag(false, null); return; }
                    if (release) EndDrag(_dragProblem == null, far ? _dragProblem ?? "Two rooms now. Give the new one a door." : null);
                    return;
                }
            }
            EndDrag(false, null);
        }

        /// <summary>Moves a wall of the working plan (and, with all, the same wall on every storey), noting what hangs
        /// on it and has to go with it. Sets _dragProblem.</summary>
        List<PlanOps.Line> MoveWall(PlanDoc.Room room, char side, float to, bool all, List<(string key, Vector3 by)> hung, float only = float.NaN)
        {
            var line = PlanOps.LineOf(_plan, room, side);
            if (!float.IsNaN(only)) { line = PlanOps.Segment(_plan, line, only); all = false; }
            var lines = new List<PlanOps.Line> { line };
            if (all) lines.AddRange(PlanOps.OnOtherStoreys(_plan, line).Where(l => PlanOps.BuiltIn(_plan, l) == null));
            float by = to - line.pos;
            if (YourHouse.TownSite && Mathf.Abs(by) > 0.001f && Together.Town.Opened.OutsideWall(YourHouse.Site, line.axis, line.pos))
            {
                _dragProblem = "That is the building's outside wall: it stays where the outside is.";
                return lines;
            }
            var inv = PF.inverse;
            foreach (var l in lines)
            {
                var ls = _plan.StoreyOf(l.storey);
                foreach (var p in Placed.All.Values)
                {
                    if (p == null || !p.gameObject.activeInHierarchy || !HangsOnWalls(p)) continue;
                    var c = inv.MultiplyPoint3x4(p.Bounds.center);      // (in the plan's own frame: a town building's is turned)
                    float across = l.axis == 'x' ? -c.x : -c.z, along = l.axis == 'x' ? -c.z : -c.x;
                    if (Mathf.Abs(across - l.pos) > 0.3f || along < l.a || along > l.b || c.y < ls.z || c.y > ls.z + ls.h) continue;
                    hung.Add((p.key, PF.MultiplyVector(l.axis == 'x' ? new Vector3(-by, 0, 0) : new Vector3(0, 0, -by))));
                }
                PlanOps.Move(_plan, l, to);
            }
            _dragProblem = Mathf.Abs(by) < 0.001f ? null : PlanProblem();
            if (!float.IsNaN(only)) _dragProblem = PlanOps.CantMoveAlone(line) ?? _dragProblem;
            return lines;
        }

        /// <summary>For tests: the entrance hall's west wall is dragged half a metre into the kitchen, as the mouse would.</summary>
        System.Collections.IEnumerator TestWallMove()
        {
            yield return new WaitForSeconds(1f);
            bool built = false;
            foreach (var (id, side, to) in new[] { ("G_HallS", 'W', 10.5f), ("G_HallS", 'W', 9.5f), ("A_Nook", 'E', 5.5f), ("U_Bed1", 'N', 6.75f), ("B_Laundry", 'N', 8.5f) })
            {
                if (built) break;
                var room = _plan.rooms.First(r => r.id == id);
                string before = _plan.ToJson();
                _dragBase = before;
                _inWallsBefore = InWalls(_plan);
                var hung = new List<(string key, Vector3 by)>();
                MoveWall(room, side, to, false, hung);
                Debug.Log($"[Build] plan test: {id}'s {side} wall to {to}: {_dragProblem ?? "fine"}; {hung.Count} things hang on it; {_inWallsBefore.Count} things stood against walls before");
                if (_dragProblem != null) { _plan = PlanDoc.FromJson(before); yield return new WaitForSeconds(0.5f); _dragBlockers.Clear(); continue; }
                PlanCommit(before, "Wall moved (test).", hung);
                built = true;
                yield return new WaitForSeconds(0.5f);
                string after = _plan.ToJson();
                bool undone = PlanUndo(false) && _plan.ToJson() == before;
                bool redone = PlanUndo(true) && _plan.ToJson() == after;
                Debug.Log($"[Build] plan test: built ({YourHouse.Fingerprint()}); undo gives the plan back: {undone}; redo: {redone}; {_plan.DropStrays()} strays");
            }
            _dragBase = null;
        }

        // ------------------------------------------------------------------ the tools that add things

        void PlanPlaceTool(Keyboard kb, Mouse mouse, Vector2 m, PlanDoc.Storey st, PlanDoc.Room hoverR, PlanDoc.Room wallRoom, char wallSide, ref string tip)
        {
            bool press = mouse.leftButton.wasPressedThisFrame;
            if (kb.rKey.wasPressedThisFrame) _stairDir = (_stairDir + 1) % 4;
            string before = Before();
            switch (_tool)
            {
                case "lift": LiftPlaceTool(kb, press, m, st, before, ref tip); return;
                case "room":
                    PRect(PlanDoc.Snap(m.x), PlanDoc.Snap(m.y), PlanDoc.Snap(m.x), PlanDoc.Snap(m.y), PGood, 4);
                    if (press) BeginDrag("room", m);
                    return;
                case "divide":
                    if (hoverR == null) { tip = "Point at the room to divide, then drag across it the way the wall should run."; return; }
                    if (press) { BeginDrag("divide", m); _dragRoom = hoverR.id; }
                    return;
                case "stairs":
                {
                    var s = new PlanDoc.Stair { id = "new", storey = st.id, x = PlanDoc.Snap(m.x), y = PlanDoc.Snap(m.y), dir = _stairDir };
                    var already = InWalls(_plan);      // (before the stairs being tried are in it)
                    _plan.stairs.Add(s);
                    _inWallsBefore = null;
                    string no = PlanOps.StairProblem(_plan, s);
                    if (no == null) { _inWallsBefore = already; no = PlanProblem(); _dragBlockers.Clear(); }
                    var f = _plan.Footprint(s);
                    var c = no != null ? PBad : PGood;
                    PRect(f.x0, f.y0, f.x1, f.y1, new Color(c.r, c.g, c.b, 0.35f)); POutline(f, 3, c);
                    PLabel((f.x0 + f.x1) / 2, (f.y0 + f.y1) / 2, s.dir == 0 ? "up: north" : s.dir == 1 ? "up: east" : s.dir == 2 ? "up: south" : "up: west", 14, PInk);
                    tip = no ?? "Click to build the stairs there (they start at the pointer and climb the way shown) · R turns them";
                    if (press && no == null) { s.id = _plan.NewId("stairs_"); PlanCommit(before, "Stairs built. Page Up to see where they come up."); }
                    else { _plan.stairs.Remove(s); if (press) Say(no); }
                    return;
                }
                case "hatch":
                {
                    var h = new PlanDoc.Hatch { id = "new", storey = st.id, x = PlanDoc.Snap(m.x), y = PlanDoc.Snap(m.y) };
                    _plan.hatches.Add(h);
                    string no = PlanOps.HatchProblem(_plan, h);
                    var f = PlanDoc.Footprint(h);
                    var c = no != null ? PBad : PGood;
                    PRect(f.x0, f.y0, f.x1, f.y1, new Color(c.r, c.g, c.b, 0.4f)); POutline(f, 3, c);
                    tip = no ?? "Click to set a secret hatch in this floor, with a ladder to the story below. Lay a rug over it if you like.";
                    if (press && no == null) { h.id = _plan.NewId("hatch_"); PlanCommit(before, "Hatch set. In the house, look at its little brass ring and press Use; underneath, use the ladder."); }
                    else { _plan.hatches.Remove(h); if (press) Say(no); }
                    return;
                }
                default:
                {
                    if (wallRoom == null) { tip = Tools.First(t => t.id == _tool).about + "  Point at a wall."; return; }
                    bool ns = wallSide == 'N' || wallSide == 'S';
                    float at = Mathf.Round((ns ? m.x : m.y) * 8f) / 8f;
                    bool flip = (ns ? m.y : m.x) > wallRoom.Side(wallSide);
                    var o = PlanOps.Make(_plan, _tool, wallRoom, wallSide, at, flip);
                    var (a, b) = wallRoom.Span(wallSide);
                    if (b - a >= o.w + 0.2f) o.at = Mathf.Clamp(o.at, a + o.w / 2 + 0.1f, b - o.w / 2 - 0.1f);
                    string no = PlanOps.CantPlace(_plan, o);
                    if (no == null && o.kind == "window" && wallRoom.Outdoor) no = "Windows go in the walls of indoor rooms.";
                    if (no == null && YourHouse.TownSite && Together.Town.Opened.OutsideWall(YourHouse.Site, o.axis, o.pos)) no = "That is the building's outside wall: its doors and windows are the ones its front has.";
                    var c = no != null ? PBad : PGood;
                    var r = RectOf(o, 0);
                    var img = PRect(r.x0, r.y0, r.x1, r.y1, c);
                    if (o.axis == 'y') { img.rectTransform.anchoredPosition -= new Vector2(0, 6); img.rectTransform.sizeDelta += new Vector2(0, 12); }
                    else { img.rectTransform.anchoredPosition -= new Vector2(6, 0); img.rectTransform.sizeDelta += new Vector2(12, 0); }
                    if (o.kind == "bookcase" || o.kind == "mirror")
                    {
                        float off = (o.flip ? 1 : -1) * 0.25f;
                        if (o.axis == 'y') PRect(o.at - o.w / 2, o.pos, o.at + o.w / 2, o.pos + off, new Color(c.r, c.g, c.b, 0.5f));
                        else PRect(o.pos, o.at - o.w / 2, o.pos + off, o.at + o.w / 2, new Color(c.r, c.g, c.b, 0.5f));
                    }
                    tip = no ?? $"Click to set the {PlanOps.NameOf(o.kind).ToLowerInvariant()} there." + (o.kind == "bookcase" || o.kind == "mirror" ? " It faces the room the pointer is in." : "");
                    if (!press) return;
                    if (no != null) { Say(no); return; }
                    o.id = _plan.NewId(o.kind + "_");
                    _plan.openings.Add(o);
                    _inWallsBefore = null;
                    PlanCommit(before, SetSaid(o.kind));
                    return;
                }
            }
        }

        static string SetSaid(string kind)
        {
            switch (kind)
            {
                case "bookcase": return "Bookcase door set. In the house: look right at the one red book and press Use.";
                case "panel": return "Hidden panel set: it wears whatever the wall wears. In the house: look right at its top corner (the far one from the hinge) and press Use.";
                case "mirror": return "Mirror door set. In the house: look right at the bottom corner of its frame and press Use.";
                case "walkthrough": return "Walk-through wall set: it looks like the wall, and you walk straight through.";
                default: return PlanOps.NameOf(kind) + " set. Drag it in Move and change to slide it along.";
            }
        }

        // ------------------------------------------------------------------ the panel in plan mode

        void FillPlanTabs()
        {
            if (YourHouse.Site != null)
            {
                // a house on the street: no "as built" to go back to, and nothing dug under it
                Button(_tabs, "Back to the street map", () => SetMode("street")).name = "Tab_street";
                Button(_tabs, "Add a story on top", () =>
                {
                    string before = _plan.ToJson();
                    string no = PlanOps.AddStorey(_plan);
                    if (no != null) { Say(no); return; }
                    PlanCommit(before, "A new story, with the same rooms as the one below and no doors yet. It needs stairs: go down a floor and build some up to it.");
                    _storey = _plan.storeys.Count - 1; _pivot.y = PStorey.z; Cutaway();
                }).name = "Tab_add";
                if (_plan != null && _plan.storeys.Count > 1) Button(_tabs, "Take the top story off", () => AskStoreyOff(true)).name = "Tab_remove";
                foreach (Transform t in _tabs)
                {
                    var label = t.GetComponentInChildren<Text>();
                    if (label == null) continue;
                    label.resizeTextForBestFit = true; label.resizeTextMinSize = 13; label.resizeTextMaxSize = 22;
                    label.rectTransform.offsetMin = new Vector2(8, 0); label.rectTransform.offsetMax = new Vector2(-8, 0);
                }
                return;
            }
            if (_plan == null) _plan = YourHouse.Editable();      // (build mode opened on this tab: the panel is made before the plan tools start)
            Button(_tabs, _plan.roof == "flat" ? "Roof: flat (change)" : "Roof: pitched (change)", () =>
            {
                string before = _plan.ToJson(); _plan.roof = _plan.roof == "flat" ? "" : "flat";
                PlanCommit(before, _plan.roof == "flat" ? "A flat roof over the top story, to stand on. Ctrl+Z brings the pitched one back." : "A pitched roof of tiles over the top story. Ctrl+Z brings the flat one back.");
                FillTabs();
            }).name = "Tab_roof";
            Button(_tabs, "Add a story on top", () =>
            {
                string before = _plan.ToJson();
                string no = PlanOps.AddStorey(_plan);
                if (no != null) { Say(no); return; }
                PlanCommit(before, "A new story, with the same rooms as the one below and no doors yet. It needs stairs: go down a floor and build some up to it.");
                _storey = _plan.storeys.Count - 1; _pivot.y = PStorey.z; Cutaway();
            }).name = "Tab_add";
            Button(_tabs, "Add a story underneath", () =>
            {
                string before = _plan.ToJson();
                string no = PlanOps.AddStoreyBelow(_plan);
                if (no != null) { Say(no); return; }
                PlanCommit(before, "A new level is dug under the house, empty. Choose New room and draw its rooms (they can reach out under the yard); then build stairs up from it, or set a hatch in the floor above.");
                _storey = 0; _pivot.y = PStorey.z; Cutaway();
            }).name = "Tab_dig";
            Button(_tabs, "Take the top story off", () => AskStoreyOff(true)).name = "Tab_remove";
            Button(_tabs, "Fill the lowest level in", () => AskStoreyOff(false)).name = "Tab_fill";
            Button(_tabs, "Start again from as built", AskStartAgain).name = "Tab_again";
            foreach (Transform t in _tabs)
            {
                var label = t.GetComponentInChildren<Text>();
                if (label == null) continue;
                label.resizeTextForBestFit = true; label.resizeTextMinSize = 13; label.resizeTextMaxSize = 22;
                label.rectTransform.offsetMin = new Vector2(8, 0); label.rectTransform.offsetMax = new Vector2(-8, 0);
            }
        }

        int FillPlanTiles()
        {
            int n = 0;
            foreach (var tool in Tools)
            {
                if (!Found(tool.name, tool.about, tool.id.Replace("_", " "))) continue;
                n++;
                var id = tool.id;
                var tile = new GameObject("Tool_" + id).AddComponent<Image>();
                tile.transform.SetParent(_tiles, false);
                tile.rectTransform.sizeDelta = new Vector2(190, 176);
                var size = tile.gameObject.AddComponent<LayoutElement>();
                size.preferredWidth = 190; size.preferredHeight = 176;
                tile.color = _tool == id ? Together.UI.Look.Hot : Together.UI.Look.Tile;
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
                    _tool = id;
                    float keep = _tiles.anchoredPosition.x;
                    FillTiles();
                    _tiles.anchoredPosition = new Vector2(keep, _tiles.anchoredPosition.y);
                });
            }
            return n;
        }
    }
}
