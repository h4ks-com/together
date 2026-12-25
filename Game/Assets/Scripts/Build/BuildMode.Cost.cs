using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Build
{
    /// <summary>What the floor plan tools cost, measured (for test_editcost.sh): each of the things done every frame
    /// while a lift is placed or dragged, a change being built, and whole frames in the editor.</summary>
    public partial class BuildMode
    {
        /// <summary>What the plan tools took of the last frame they ran in (ms).</summary>
        public static double PlanMs;
        float _slowSaid = -100;

        static double Ms(Action a, int times)
        {
            a(); var w = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < times; i++) a();
            return w.Elapsed.TotalMilliseconds / times;
        }

        public IEnumerator TestEditCost(string site, Action<string, double> said)
        {
            if (Keyboard.current == null) InputSystem.AddDevice<Keyboard>();
            if (Mouse.current == null) InputSystem.AddDevice<Mouse>();
            if (!_active) Toggle();
            yield return null; yield return null;
            PlanTown(site);
            yield return null; yield return null;
            if (_plan == null) PlanEnter();
            var kb = Keyboard.current; var mouse = Mouse.current;
            var land = PlanDoc.SiteLand.Value; var mid = new Vector2((land.x0 + land.x1) / 2, (land.y0 + land.y1) / 2);
            said($"the plan: {_plan.storeys.Count} stories, {_plan.rooms.Count} rooms, {_plan.openings.Count} doors and windows, {_plan.lifts.Count} elevators; {Placed.All.Count} placed things in the world", -1);
            string json = _plan.ToJson();
            said($"the plan as text ({json.Length} letters)", Ms(() => _plan.ToJson(), 10));
            said("the plan read back from text", Ms(() => PlanDoc.FromJson(json), 10));
            said("can it be built (PlanOps.Problem)", Ms(() => PlanOps.Problem(_plan), 10));
            {
                Placed.MeasureAfresh = Time.frameCount; _thingsFrame = -1; var w0 = System.Diagnostics.Stopwatch.StartNew(); int n = Things().Count;
                said($"every thing in the world measured afresh, as on a click ({n} things)", w0.Elapsed.TotalMilliseconds);
            }
            said("every thing looked at again, as on every other frame (moved ones measured)", Ms(() => { _thingsFrame = -1; Things(); }, 10));
            said("what stands in its walls (InWalls), things measured", Ms(() => { _thingsFrame = -1; InWalls(_plan); }, 10));
            said("the whole check (PlanProblem), things measured", Ms(() => { _thingsFrame = -1; PlanProblem(); }, 10));
            said("where the plan stands (asked for every point drawn), a thousand times", Ms(() => { Matrix4x4 m = default; for (int i = 0; i < 1000; i++) m = PF; }, 5));
            // a lift, as the Lift tool builds one: every frame it is over the plan, then the click
            _tool = "lift"; _storey = 0; var st = PStorey; string tip = "";
            Vector2 spot = mid; bool found = false;
            for (float x = land.x0 + 1.5f; x < land.x1 - 1.5f && !found; x += 0.5f)
                for (float y = land.y0 + 1.5f; y < land.y1 - 1.5f && !found; y += 0.5f)
                {
                    var l = new PlanDoc.Lift { id = "new", from = _plan.storeys[0].id, to = _plan.storeys[_plan.storeys.Count - 1].id, x = PlanDoc.Snap(x), y = PlanDoc.Snap(y), kind = _liftKind };
                    foreach (var s in _plan.storeys) l.doors[s.id] = _liftDoor;
                    _plan.lifts.Add(l); _inWallsBefore = null; string no = PlanOps.LiftProblem(_plan, l) ?? PlanProblem(); _plan.lifts.Remove(l);
                    if (no == null) { spot = new Vector2(x, y); found = true; }
                }
            _liftUp = _plan.storeys.Count - 1; _liftDown = 0;
            said($"one frame of the elevator tool over the plan ({(found ? "a place it fits" : "nowhere it fits")})", Ms(() => { _pUsed = _tUsed = 0; _thingsFrame = -1; string before = Before(); LiftPlaceTool(kb, false, spot, st, before, ref tip); }, 5));
            if (found)
            {
                var w = System.Diagnostics.Stopwatch.StartNew();
                { string before = Before(); LiftPlaceTool(kb, true, spot, st, before, ref tip); }
                said($"the click that builds it ({_plan.lifts.Count} elevators now)", w.Elapsed.TotalMilliseconds);
                float worst = 0; double its = 0; int at = 0; for (int i = 0; i < 240; i++) { yield return null; if (Time.unscaledDeltaTime > worst) { worst = Time.unscaledDeltaTime; its = PlanMs; at = i; } }
                said($"the longest frame in the 240 after it (frame {at}; the plan tools' part of it {its:0.0} ms)", worst * 1000.0);
                // dragged: every frame of the drag
                var lift = _plan.lifts[_plan.lifts.Count - 1];
                BeginDrag("lift", spot); _dragId = lift.id; _dragFrom = Vector2.zero; _dragDoors = new Dictionary<string, char>(lift.doors);
                int step = 0;
                said("one frame of dragging that elevator", Ms(() =>
                {
                    _pUsed = _tUsed = 0; _thingsFrame = -1; DragAfresh();
                    var l = _plan.lifts.FirstOrDefault(x => x.id == _dragId); l.x = PlanDoc.Snap(spot.x + 0.25f * (step++ % 5)); l.y = PlanDoc.Snap(spot.y);
                    _dragProblem = PlanProblem();
                }, 10));
                EndDrag(false, null);
                said($"the elevator is back where it was after the drag was given up: {(_plan.ToJson() == _dragBase ? "yes" : "NO")}", -1);
                // a wall dragged
                var room = _plan.RoomsOn(st.id).FirstOrDefault();
                if (room != null)
                {
                    BeginDrag("wall", mid);
                    said("one frame of dragging a wall", Ms(() => { _thingsFrame = -1; DragAfresh(); _dragProblem = PlanProblem(); }, 10));
                    EndDrag(false, null);
                }
            }
            // whole frames with the plan up and nothing pressed
            float sum = 0, most = 0; double tools = 0, toolsMost = 0, mostTools = 0; int mostAt = 0;
            for (int i = 0; i < 240; i++) { yield return null; sum += Time.unscaledDeltaTime; tools += PlanMs; toolsMost = Math.Max(toolsMost, PlanMs); if (Time.unscaledDeltaTime > most) { most = Time.unscaledDeltaTime; mostTools = PlanMs; mostAt = i; } }
            said("a frame in the editor with the elevator tool, nothing pressed (mean of 240)", sum / 240 * 1000.0);
            said("the plan tools' part of a frame (mean; in a test this includes writing the plan out every frame, which the real game does not)", tools / 240);
            said("the plan tools' longest frame", toolsMost);
            said($"the longest whole frame (frame {mostAt}; the plan tools' part of it {mostTools:0.0} ms)", most * 1000.0);
            _tool = "move";
            Toggle();
            yield return null;
            sum = 0; most = 0; for (int i = 0; i < 240; i++) { yield return null; sum += Time.unscaledDeltaTime; most = Mathf.Max(most, Time.unscaledDeltaTime); }
            said("a frame out of the editor (mean of 240)", sum / 240 * 1000.0);
            said("the longest of those", most * 1000.0);
        }

        /// <summary>For checking the look of each way of building: the ways there are, and one gone into.</summary>
        public IEnumerable<string> TestModes() => new[] { "things", "paint", "plan", "street", "pools" };
        public void TestMode(string mode) { if (!_active) Toggle(); SetMode(mode); }
    }
}
