using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using UnityEngine;
using UnityEngine.AI;

namespace Together.AI
{
    /// <summary>
    /// Lifts, for her. On her map each lift joins the landings of every pair of storeys it serves, so a way to another
    /// floor may go by lift. At the landing she calls it (the button lights), waits, steps in when its doors are open,
    /// presses her floor and rides; at her floor she steps out. Anyone coming the same way is taken along: before she
    /// presses her floor she holds the doors for whoever is near the landing, until they're in. In the old cage lift she
    /// pulls the gate herself, and shuts it behind her when she gets out.
    /// </summary>
    public partial class AiAgent
    {
        readonly List<NavMeshLinkInstance> _liftLinks = new List<NavMeshLinkInstance>();
        LiftCar _lift;
        int _liftFrom, _liftTo, _liftStage;
        float _liftSince, _liftPressed, _liftHolding;

        /// <summary>(For the test: how much a way by lift counts against walking.)</summary>
        float _liftCost = 2.5f;

        /// <summary>The lifts on her map: one link between the landings of each pair of storeys a lift serves.</summary>
        void LinkLifts()
        {
            foreach (var l in _liftLinks) NavMesh.RemoveLink(l);
            _liftLinks.Clear();
            int n = 0;
            foreach (var car in LiftCar.All)
            {
                if (car == null || !car.isActiveAndEnabled || car.Stops < 2) continue;
                for (int i = 0; i < car.Stops; i++)
                    for (int j = i + 1; j < car.Stops; j++)
                    {
                        // (the wait and the ride count for something: a flight of stairs close by is as good)
                        var link = NavMesh.AddLink(new NavMeshLinkData { startPosition = car.WaitPoint(i), endPosition = car.WaitPoint(j), width = 0.4f, bidirectional = true, area = 0, agentTypeID = 0, costModifier = _liftCost });
                        if (NavMesh.IsLinkValid(link)) { _liftLinks.Add(link); n++; }
                    }
            }
            if (LiftCar.All.Count > 0) Debug.Log($"[AI] {LiftCar.All.Count} elevators on her map ({n} ways between floors)");
        }

        /// <summary>For what she knows of the house: its lifts, which floors they go to, and where each is now.</summary>
        string LiftsLine()
        {
            var said = new List<string>();
            foreach (var car in LiftCar.All)
            {
                if (car == null || car.plan == null || car.Stops < 2) continue;
                if (car.transform.parent == null || car.transform.parent.name != "Your house") continue;
                string where = car.Moving ? $"on its way to the {car.NameOf(car.To)}" : $"standing at the {car.NameOf(car.At)}{(car.DoorOpen > 0.5f ? ", open" : "")}";
                said.Add($"{PlanDoc.Lift.ANameOf(car.spec.kind)} from the {car.NameOf(0)} to the {car.NameOf(car.Stops - 1)} ({where}{(car.Locked ? ", locked by the host" : "")}{(InLift && _lift == car ? "; you are in it or waiting for it" : "")})");
            }
            return said.Count == 0 ? "" : "Elevators (your way to another floor takes one by itself when it is quicker; walking there, you call it, step in and press your floor): " + string.Join("; ", said) + ".\n";
        }

        // ---------------------------------------------------------------- test

        /// <summary>Test (-tg-ai-liftprobe, a silent copy that saves nothing): a lift put into the player's own house (a
        /// steel one, then the old cage), and she is sent from the lowest floor it serves to the highest and back. Does
        /// she ride it (calling it, stepping in, pressing her floor, stepping out; the cage's gate pulled and shut behind
        /// her), and does she get there?</summary>
        System.Collections.IEnumerator LiftProbe()
        {
            HouseLayout.SaveEnabled = false;
            yield return new WaitForSeconds(4f);
            PlanDoc d = null;
            try
            {
                var j = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(Application.persistentDataPath, "your_house.json")));
                if ((bool?)j["on"] ?? false) d = PlanDoc.FromJson(j["plan"].ToString());
            }
            catch (System.Exception e) { Debug.Log("[LiftProbe] the player's house couldn't be read: " + e.Message); }
            if (d == null) d = PlanDoc.Built();
            yield return new WaitForSeconds(8f);
            NetGame.AutoWalkPaused = true;
            var cc = _me.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = true;
            int wrong = 0;
            void Say(bool ok, string what) { if (!ok) wrong++; Debug.Log($"[LiftProbe] {(ok ? "ok" : "WRONG")}: {what}"); }
            foreach (var kind in new[] { "steel", "cage" })
            {
                d.lifts.Clear();
                var l = LiftTest.Find(d, kind, false);
                if (l == null) { Say(false, $"{kind}: nowhere for an elevator in this house"); continue; }
                d.lifts.Add(l);
                HouseBuilder.Show(PlanDoc.FromJson(d.ToJson()), true);
                float t0 = Time.time;
                yield return new WaitForSeconds(1f);
                while (Time.time - t0 < 20f && (_navStale || _navDirtyAt > 0)) yield return null;
                yield return new WaitForSeconds(1f);
                var car = LiftCar.All.FirstOrDefault(c => c != null && c.plan != null && c.plan.id == l.id);
                if (car == null) { Say(false, $"{kind}: not built"); continue; }
                Say(_liftLinks.Count > 0, $"{kind}: {_liftLinks.Count} ways by elevator on her map ({car.Stops} floors: {string.Join(", ", car.served.Select(s => s.name))})");
                int top = car.Stops - 1;
                Vector3 Out(int stop) { var v = car.WaitPoint(stop) - car.LandingPoint(stop); v.y = 0; return v.normalized; }
                _me.Warp(car.WaitPoint(0) + Out(0) * 1.4f + Vector3.up * 0.05f);
                yield return new WaitForSeconds(1.5f);
                foreach (int goal in new[] { top, 0 })
                {
                    for (int pass = 0; pass < 2; pass++)
                    {
                        // (the second time, only if she walked: the lift made the cheaper way, to see her ride it)
                        _liftCost = pass == 0 ? 2.5f : 0.2f;
                        LinkLifts();
                        var dest = car.WaitPoint(goal) + Out(goal) * 1.2f;
                        var t = new Target { kind = "place", name = "the landing by the elevator on the " + car.NameOf(goal), point = dest };
                        float tw = Time.time; bool rode = false; bool shutBehind = false;
                        var task = Walk(t, 0.5f);
                        while (!task.IsCompleted && Time.time - tw < 240f)
                        {
                            if (_lift != null) rode = true;
                            yield return null;
                        }
                        if (car.spec.gate && rode) { float tg = Time.time; while (Time.time - tg < 6f && car.Open) yield return null; shutBehind = !car.Open; }
                        string said = task.IsCompleted ? task.Result : "still on her way after 4 minutes";
                        float dy = Mathf.Abs(_me.transform.position.y - dest.y);
                        if (!rode && pass == 0) { Debug.Log($"[LiftProbe] {kind}: to the {car.NameOf(goal)} she walked (stairs), {Time.time - tw:0} s: \"{said}\"; again with the elevator made the cheaper way"); _me.Warp(goal == top ? car.WaitPoint(0) + Out(0) * 1.4f + Vector3.up * 0.05f : car.WaitPoint(top) + Out(top) * 1.4f + Vector3.up * 0.05f); yield return new WaitForSeconds(1f); continue; }
                        Say(rode && dy < 0.6f, $"{kind}: sent to the {car.NameOf(goal)}: {(rode ? "rode the elevator" : "did NOT ride it")}, {Time.time - tw:0} s, ended {dy:0.00} m from that floor's height: \"{said}\"");
                        if (car.spec.gate && rode) Say(shutBehind, $"{kind}: she shut the gate behind her ({(car.Open ? "left OPEN" : "shut")})");
                        break;
                    }
                }
                _liftCost = 2.5f;
            }
            Debug.Log($"[LiftProbe] done: {wrong} wrong");
        }

        /// <summary>Is she riding (or waiting for) a lift?</summary>
        bool InLift => _lift != null;

        /// <summary>On her way: at a lift's landing, with the way going on from another of its landings, she rides it.
        /// True while she is busy with it.</summary>
        bool RideLift(Vector3 pos)
        {
            if (_lift != null)
            {
                if (_corners == null && _liftStage < 2) { LiftDone("not going anywhere now"); return false; }      // (the walk was called off while she waited)
                return LiftStep(pos);
            }
            if (_corners == null || _corner >= _corners.Length || LiftCar.All.Count == 0) return false;
            var next = _corners[_corner];
            foreach (var car in LiftCar.All)
            {
                if (car == null || !car.isActiveAndEnabled) continue;
                for (int i = 0; i < car.Stops; i++)
                {
                    var w = car.WaitPoint(i);
                    if (Vector3.Distance(Flat(pos), Flat(w)) > 0.7f || Mathf.Abs(pos.y - w.y) > 0.9f) continue;
                    for (int j = 0; j < car.Stops; j++)
                    {
                        if (j == i) continue;
                        var wj = car.WaitPoint(j);
                        if (Vector3.Distance(Flat(next), Flat(wj)) > 0.7f || Mathf.Abs(next.y - wj.y) > 0.9f) continue;
                        if (car.Locked) { Finish("the elevator is locked"); return true; }
                        // (her way may go on by the same lift, a floor at a time on the map: she stays in to the last)
                        for (int c = _corner + 1; c < _corners.Length; c++)
                        {
                            int k = -1;
                            for (int s = 0; s < car.Stops; s++) { var ws = car.WaitPoint(s); if (Vector3.Distance(Flat(_corners[c]), Flat(ws)) < 0.7f && Mathf.Abs(_corners[c].y - ws.y) < 0.9f) { k = s; break; } }
                            if (k < 0) break;
                            if (k != i) j = k;
                        }
                        _lift = car; _liftFrom = i; _liftTo = j; _liftStage = 0; _liftSince = Time.time; _liftPressed = -99f; _liftHolding = -1f;
                        Debug.Log($"[AI] taking the elevator from the {car.NameOf(i)} to the {car.NameOf(j)}");
                        return LiftStep(pos);
                    }
                }
            }
            return false;
        }

        /// <summary>Out of the lift: the rest of the way worked out afresh from this landing (the person she is with may
        /// have gone on meanwhile).</summary>
        void OnFromLift()
        {
            if (_corners == null || _walkTarget == null) return;
            if (Plan(_walkTarget, _arrive) != null) Finish("you lost the way to " + _walkTarget.name);
        }

        void LiftDone(string why)
        {
            Debug.Log("[AI] lift: " + why);
            _lift = null;
            _me.aiMove = Vector3.zero;
            _stuckFor = 0;
            _lastPos = _me.transform.position;
        }

        /// <summary>Walks a step towards a point (on the level). True once there.</summary>
        bool StepTo(Vector3 pos, Vector3 to, float within)
        {
            var d = Flat(to - pos);
            if (d.magnitude < within) { _me.aiMove = Vector3.zero; return true; }
            float want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            _yaw = Mathf.MoveTowardsAngle(_yaw, want, 360f * Time.deltaTime);
            float off = Mathf.Abs(Mathf.DeltaAngle(_yaw, want));
            _me.aiMove = new Vector3(0, 0, off < 60f ? Mathf.Clamp(d.magnitude * 2f, 0.4f, 1.1f) : 0f);
            return false;
        }

        void Face(Vector3 pos, Vector3 at)
        {
            var d = Flat(at - pos);
            if (d.sqrMagnitude > 0.01f) _yaw = Mathf.MoveTowardsAngle(_yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 300f * Time.deltaTime);
        }

        /// <summary>Somebody (not her) near this landing and not yet in the car: she holds the lift for them.</summary>
        bool SomeoneComing(LiftCar car, int stop)
        {
            var at = car.WaitPoint(stop);
            if (_net == null) return false;
            foreach (var o in _net.Others)
            {
                if (o == null) continue;
                var p = o.transform.position;
                if (car.InCar(p)) continue;
                if (Mathf.Abs(p.y - at.y) < 1.3f && Vector3.Distance(Flat(p), Flat(at)) < 5f) return true;
            }
            return false;
        }

        bool LiftStep(Vector3 pos)
        {
            var car = _lift;
            _stuckFor = 0;
            if (car == null) { LiftDone("the elevator is gone"); return false; }
            if (Time.time - _liftSince > 150f) { LiftDone("gave up"); Finish("you gave up waiting for the elevator"); return true; }
            var buttons = car.Buttons;
            switch (_liftStage)
            {
                case 0:      // at the landing: call it, wait for it
                {
                    var w = car.WaitPoint(_liftFrom);
                    StepTo(pos, w, 0.3f);
                    Face(pos, car.LandingPoint(_liftFrom));
                    if (car.Locked) { LiftDone("locked"); Finish("the elevator is locked"); return true; }
                    if (car.spec.gate)
                    {
                        if (!car.Moving && car.At == _liftFrom)
                        {
                            if (car.Open && car.DoorOpen > 0.97f) { _liftStage = 1; return true; }
                            if (!car.Open && Time.time - _liftPressed > 2.5f) { _liftPressed = Time.time; car.PressGate(car.HallGate(_liftFrom), _me); }
                            return true;
                        }
                    }
                    else if (car.StandingOpenAt(_liftFrom)) { _liftStage = 1; return true; }
                    // (standing here shut, it is pressed too: that opens it)
                    bool called = car.To == _liftFrom || (car.Wanted & (1u << _liftFrom)) != 0 || (!car.Moving && car.At == _liftFrom && car.Open);
                    if (!called && Time.time - _liftPressed > 3f)
                    {
                        var call = buttons.FirstOrDefault(b => b != null && b.action == LiftButton.Act.Call && b.stop == _liftFrom);
                        if (call != null) { _liftPressed = Time.time; car.Press(call, _me); Debug.Log($"[AI] called the elevator to the {car.NameOf(_liftFrom)}"); }
                    }
                    return true;
                }
                case 1:      // in through the open doors, to the back of the car
                {
                    if (car.Moving || (!car.spec.gate && !car.Open && car.DoorOpen < 0.6f && !car.InCar(pos))) { _liftStage = 0; return true; }      // (gone without her: call it again)
                    if (!car.spec.gate && Time.time - _liftPressed > 1.5f && !car.InCar(pos))
                    {
                        var open = buttons.FirstOrDefault(b => b != null && b.action == LiftButton.Act.Call && b.stop == _liftFrom);
                        if (open != null) { _liftPressed = Time.time; car.Press(open, _me); }      // (keeps them open)
                    }
                    if (StepTo(pos, car.InsidePoint(_liftFrom), 0.25f) && car.InCar(pos)) { _liftStage = 2; _liftHolding = Time.time; Debug.Log("[AI] in the elevator"); }
                    return true;
                }
                case 2:      // in: hold it for anyone coming, then press her floor (shutting the gate first, in the cage)
                {
                    _me.aiMove = Vector3.zero;
                    Face(pos, car.LandingPoint(_liftFrom));
                    if (car.Moving) { _liftStage = 3; return true; }
                    if (SomeoneComing(car, _liftFrom) && Time.time - _liftHolding < 14f)
                    {
                        if (!car.spec.gate && !car.Open && Time.time - _liftPressed > 1f)
                        {
                            var open = buttons.FirstOrDefault(b => b != null && b.action == LiftButton.Act.Open);
                            if (open != null) { _liftPressed = Time.time; car.Press(open, _me); }
                        }
                        return true;
                    }
                    if (car.spec.gate && car.Open)
                    {
                        if (Time.time - _liftPressed > 2f) { _liftPressed = Time.time; car.PressGate(car.CarGate(_liftFrom), _me); }
                        return true;
                    }
                    bool going = car.To == _liftTo || (car.Wanted & (1u << _liftTo)) != 0;
                    if (!going && Time.time - _liftPressed > 2f)
                    {
                        var go = buttons.FirstOrDefault(b => b != null && b.action == LiftButton.Act.Go && b.stop == _liftTo);
                        if (go != null) { _liftPressed = Time.time; car.Press(go, _me); Debug.Log($"[AI] pressed for the {car.NameOf(_liftTo)}"); }
                    }
                    return true;
                }
                case 3:      // riding
                {
                    _me.aiMove = Vector3.zero;
                    if (!car.InCar(pos)) { LiftDone("got out on the way"); return false; }
                    if (car.Moving) return true;
                    if (car.At != _liftTo)
                    {
                        // stopped at another floor (somebody called it there): stay in; if her floor isn't wanted any more, press it again
                        bool going = (car.Wanted & (1u << _liftTo)) != 0;
                        if (!going && Time.time - _liftPressed > 2f)
                        {
                            var go = buttons.FirstOrDefault(b => b != null && b.action == LiftButton.Act.Go && b.stop == _liftTo);
                            if (go != null) { _liftPressed = Time.time; car.Press(go, _me); }
                        }
                        return true;
                    }
                    if (car.spec.gate)
                    {
                        if (!car.Open) { if (Time.time - _liftPressed > 2f) { _liftPressed = Time.time; car.PressGate(car.CarGate(_liftTo), _me); } return true; }
                        if (car.DoorOpen < 0.97f) return true;
                    }
                    else if (!car.StandingOpenAt(_liftTo))
                    {
                        if (!car.Open && Time.time - _liftPressed > 2f)
                        {
                            var open = buttons.FirstOrDefault(b => b != null && b.action == LiftButton.Act.Open);
                            if (open != null) { _liftPressed = Time.time; car.Press(open, _me); }
                        }
                        return true;
                    }
                    _liftStage = 4;
                    return true;
                }
                case 4:      // out onto the landing
                {
                    if (StepTo(pos, car.WaitPoint(_liftTo), 0.3f))
                    {
                        if (car.spec.gate) { _liftStage = 5; _liftPressed = Time.time; return true; }
                        LiftDone($"out at the {car.NameOf(_liftTo)}");
                        OnFromLift();
                    }
                    return true;
                }
                case 5:      // (the cage) shut the gate behind her, unless somebody is still getting out
                {
                    _me.aiMove = Vector3.zero;
                    Face(pos, car.LandingPoint(_liftTo));
                    if (!car.Open || car.Moving || car.At != _liftTo) { LiftDone($"out at the {car.NameOf(_liftTo)}, gate shut"); OnFromLift(); return true; }
                    if (Time.time - _liftPressed > 1.2f)
                    {
                        bool anyoneIn = _net != null && _net.Others.Any(o => o != null && car.InCar(o.transform.position));
                        if (anyoneIn) { LiftDone($"out at the {car.NameOf(_liftTo)} (left the gate for the others)"); OnFromLift(); return true; }
                        _liftPressed = Time.time;
                        car.PressGate(car.HallGate(_liftTo), _me);
                    }
                    if (Time.time - _liftSince > 140f) { LiftDone("left the gate"); OnFromLift(); }
                    return true;
                }
            }
            return false;
        }
    }
}
