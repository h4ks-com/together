using System.Collections.Generic;
using Together.Cooking;
using Together.Fly;
using Together.Player;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>Flying her with Fairy Dust. A canister gives five minutes in the air, counted only there. It is flown as the plane wings are: she needs a run to get up and speed to
    /// stay up; she banks round, climbs and dives; too slow, or with no dust left, she sinks softly back to the sea. Over land she never comes down: what is left of the dust
    /// carries her on, over the roofs, to the nearest open water.</summary>
    public partial class Ship
    {
        public const float DustEach = FlyModel.Each, FlyLeast = FlyModel.Stall, FlyEasy = FlyModel.Easy, FlyMost = FlyModel.Most; readonly FlyModel _air = new FlyModel();
        float _climb, _bank, _nose, _boost, _runFor, _runRest, _floor, _floorAt, _saidDust = 1e9f, _dustTold, _angle; public float Throttle { get; private set; } /// <summary>Too slow: the air doesn't carry her.</summary>
        public bool Slack { get; private set; }
        /// <summary>Seconds of flight in all her canisters together.</summary>
        public float DustLeft => state == null || state.dust.Count == 0 ? 0 : (state.dustLeft > 0 ? state.dustLeft : DustEach) + DustEach * (state.dust.Count - 1);
        /// <summary>Meters over the sea, how steeply she goes up (degrees), how far she is banked.</summary>
        public float Climb => _climb; public float Bank => _bank; public bool RunningUp => _boost > 0;

        void FlyMade() { _saidDust = DustLeft; }

        /// <summary>The dust she has: used up only in the air. (Every game counts along; the host's count is the true one.)</summary>
        void FlyTick(float dt, bool mine)
        {
            if (Kitchen.Decides && state.dust.Count > 0 && state.dustLeft <= 0) state.dustLeft = DustEach; float real = Mathf.Min(Time.unscaledDeltaTime, 0.25f);
            if (Flying && state.dust.Count > 0)
            {
                if (Kitchen.Decides) { int n = FlyModel.Burn(ref state.dustLeft, state.dust.Count, real); if (n < state.dust.Count) { while (state.dust.Count > n) state.dust.RemoveAt(0); ShipBook.Changed(state); } } else state.dustLeft = Mathf.Max(0.01f, state.dustLeft - real);
                if (Kitchen.Decides && Time.unscaledTime > _dustTold) { _dustTold = Time.unscaledTime + 10f; ShipBook.Changed(state); }
            }
            float left = DustLeft; var me = Media.Radio.LocalPlayer(); if (me != null && me.Aboard == this && Flying) { if (left < 60 && _saidDust >= 60) SayMe("One minute of Fairy Dust left. Look for open water."); else if (left < 20 && _saidDust >= 20) SayMe("The Fairy Dust is nearly gone."); else if (left <= 0 && _saidDust > 0) SayMe("The Fairy Dust is used up. She glides down to the sea."); } _saidDust = left;
            if (!mine) return; if (Flying) { _boost = 0; return; }
            // the run for it: Jump held at the wheel, dust in the sockets, and she gathers way until she lifts. (A run is short: the dust is for flying, not for pushing her over the sea.)
            bool wants = me != null && me.Aboard == this && me.AtHelm && Lift > 0.1f && left > 0 && !Tied && !_warping && !Sinking; if (wants && Cable > 0.2f && state.anchored) { if (Time.time > _toldAt) { _toldAt = Time.time + 6; Tell(me, "The anchor is still down."); } wants = false; }
            if (Lift > 0.1f && me != null && me.Aboard == this && me.AtHelm && left <= 0 && Time.time > _toldAt) { _toldAt = Time.time + 6; Tell(me, "She flies on Fairy Dust. There is none in the sockets."); }
            _runRest = Mathf.Max(0, _runRest - dt); if (wants && _runRest <= 0) { _runFor += dt; _boost = FlyModel.Run(Air.vF); if (_runFor > 26) { _runRest = 20; _runFor = 0; Tell(me, "She can't get up enough speed to fly. Open the sails, or wait for a better wind, and try again."); } if (Air.vF > FlyModel.Off) { if (Clearance() <= Shallows + 0.01f) Lifted(); else if (Time.time > _toldAt) { _toldAt = Time.time + 8; Tell(me, $"She can't lift off here: {_before} is ahead. Turn her toward open water."); Debug.Log($"[Ships] {key} can't lift off at {_sea.x:0} {_sea.z:0}, heading {Yaw:0}: {_beforeWhat}"); } } } else { _boost = 0; _runFor = Mathf.Max(0, _runFor - dt * 2); }
        }
        float _toldAt;
        void Lifted() { Flying = true; _climb = 0.4f; _angle = 2; _bank = Air.lean * 0.5f; _nose = 0; _boost = 0; _runFor = 0; Throttle = 1; _floor = 0; Slack = false; High = Mathf.Max(High, 0.05f); Aground = _kedge = false; if (PlankOut) PlankOut = false; Debug.Log($"[Ships] {key} takes off at {Air.vF:0.0} m/s, {DustLeft:0} s of dust"); }

        /// <summary>What she keeps over shallow water. She may lift off over it (it carried her until now, and she is up over it at once); only land or something standing up out of the sea ahead of her stops that.</summary>
        float Shallows => plan.draft + 5f; string _before = "land", _beforeWhat = "";
        /// <summary>How high above the sea she has to be here and a little way on: over open water nothing at all, else over the land, its trees and its roofs.</summary>
        float Clearance()
        {
            float need = 0; var f = Forward; float look = plan.length * 0.5f + Mathf.Max(10, Air.vF) * 7f; for (float s = -plan.length * 0.5f; s <= look; s += 14f) for (int k = -1; k <= 1; k++) { var p = _sea + f * s + Quaternion.Euler(0, Yaw, 0) * Vector3.right * (k * plan.beam); float d = ShipChart.Depth(p.x, p.z); if (d > plan.draft + 1.2f) continue; float up = d < -0.5f ? -d + 26f + plan.draft : Shallows; if (up > need) { need = up; _before = "land"; _beforeWhat = $"{-d:0.0} m of land {s:0} m on"; } }
            var me = Media.Radio.LocalPlayer(); if (me != null && (me.transform.position - transform.position).sqrMagnitude < 150 * 150) for (float s = -plan.length * 0.4f; s <= look; s += 11f) { var p = _sea + f * s; if (LandBelow(new Vector3(p.x, World_Sea + High + 160, p.z), High + 158, out float y) && y > World_Sea + 1.5f && y - World_Sea + Shallows > need) { need = y - World_Sea + Shallows; _before = "something tall"; _beforeWhat = $"{_belowName}, {y - World_Sea:0.0} m high, {s:0} m on"; } }
            return need;
        }

        /// <summary>The first thing below there she has to stay above. What goes along with her is none: the boat in her pool is no child of hers, and taken for ground it would hold her up, always a little higher, for good.</summary>
        static readonly RaycastHit[] _below = new RaycastHit[32]; static string _belowName = "";
        bool LandBelow(Vector3 from, float far, out float y)
        {
            int n = Physics.RaycastNonAlloc(from, Vector3.down, _below, far, ~0, QueryTriggerInteraction.Ignore); float best = float.MaxValue; y = 0;
            for (int i = 0; i < n; i++) { var h = _below[i]; if (h.distance >= best || Own(h.collider)) continue; var c = h.collider.GetComponentInParent<SmallCraft>(); if (c != null && c.home == this || h.collider.GetComponentInParent<FirstPersonController>() != null || h.collider.GetComponentInParent<Animals.Creature>() != null) continue; best = h.distance; y = h.point.y; _belowName = h.collider.name; }
            return best < float.MaxValue;
        }

        void FlyStep(float dt)
        {
            var me = Media.Radio.LocalPlayer(); bool wheel = me != null && me.Aboard == this && me.AtHelm; float V = Air.vF, left = DustLeft, thr = 0, wantBank = 0, wantUp = 0; bool brake = false; Air.vL *= Mathf.Exp(-0.8f * dt); if (state.anchored) Raise(true);
            if (TakesOver(wheel && !(me.aiDriven && !me.scripted), Mathf.Abs(Keys.x) > 0.1f || Mathf.Abs(Lift) > 0.1f || Mathf.Abs(Keys.y) > 0.1f)) PilotOff("The wheel is yours.");
            if (PilotOn && FlyPilot(out float head, out float high)) { wantBank = Mathf.Clamp(Mathf.DeltaAngle(Yaw, head) * 0.9f, -22, 22); wantUp = Mathf.Clamp((high - High) * 0.5f, -14, 13); thr = Mathf.Clamp01(FlyModel.EasyPower + (FlyEasy - V) * 0.15f + Mathf.Max(0, wantUp) * 0.03f); }
            else if (wheel) { brake = Keys.y < -0.1f; thr = brake ? 0 : Keys.y > 0.1f ? Fast ? 1 : FlyModel.EasyPower : 0; if (Lift > 0.1f && !brake) thr = Mathf.Max(thr, 0.75f); wantBank = Keys.x * 24f; wantUp = Lift > 0.1f ? 16 : Lift < -0.1f ? -18 : 0; if (me.aiDriven && !me.scripted && Want.sqrMagnitude > 0.01f) { thr = 0.6f; wantBank = Mathf.Clamp(Mathf.DeltaAngle(Yaw, Mathf.Atan2(Want.x, Want.z) * Mathf.Rad2Deg), -22, 22); } }
            else { thr = FlyModel.EasyPower; }      // (nobody at the wheel: on, level, as long as there is dust)
            if (left <= 0) { thr = 0; wantUp = Mathf.Min(wantUp, -7); }
            if (Time.time > _floorAt) { _floorAt = Time.time + 0.25f; _floor = Clearance(); if (_floor > 0 && (left <= 0 || Slack)) _home = ShipChart.Out(_sea + Forward * 30); }
            if (_floor > 0 && left <= 0) { var to = _home - _sea; to.y = 0; if (to.sqrMagnitude > 100) wantBank = Mathf.Clamp(Mathf.DeltaAngle(Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg) * 0.9f, -22, 22); if (V < 12) V += 1.2f * dt; }      // (the last of it: on to the sea by herself)
            var a = _air; a.v = V; a.bank = _bank; a.angle = _angle; a.climb = _climb; a.throttle = Throttle; a.slack = Slack; a.Step(dt, thr, brake, wantBank, Heights.Climb(World_Sea + High, wantUp, 40f, 0.5f), High, _floor);
            if (a.slack && !Slack && wheel && Time.time > _toldAt) { _toldAt = Time.time + 8; Tell(me, $"Too slow: she is sinking. {Key("forward")} for more dust, or let her down on the water."); }
            V = a.v; _bank = a.bank; _angle = a.angle; _climb = a.climb; Throttle = a.throttle; Slack = a.slack; Air.vF = V; Air.turn = a.turn; float c = _angle * Mathf.Deg2Rad; _nose = Mathf.Lerp(_nose, Mathf.Clamp(_angle, -13, 14), 1 - Mathf.Exp(-1.5f * dt));
            var by = Forward * V * Mathf.Cos(c) * dt; float hits = 0; if (Time.time > _solidAt) { _solidAt = Time.time + 0.2f; _airHit = false; if (High > 1 && me != null && (me.transform.position - transform.position).sqrMagnitude < 200 * 200) { hits = HitsAt(_sea + by * (0.6f / Mathf.Max(dt, 0.001f)), Yaw); _airHit = hits > 0; } }
            if (_airHit) { by *= 0.25f; Air.vF = Mathf.Max(5, V - 7 * dt); _climb = Mathf.Max(_climb, 7); } Aside(dt); _sea += by; Yaw = Mathf.Repeat(Yaw + Air.turn * dt, 360); High = Mathf.Max(0, High + _climb * dt);
            Air.lean = _bank * 0.4f; if (High <= 0.02f && _climb <= 0 && _floor <= 0) Down();
        }
        bool _airHit; Vector3 _home;
        float HitsAt(Vector3 at, float yaw) { int n = 0; var q = Quaternion.Euler(0, yaw, 0); foreach (var b in plan.hull) if (b.c != null && b.s != null) n += Hits(at + q * ShipPlan.V(b.c) + Vector3.up * (World_Sea + High), ShipPlan.V(b.s) * 0.5f, q * Quaternion.Euler(0, b.yaw, 0)); return n; }
        void Down()
        {
            _heaveV += Mathf.Clamp(_climb, -1.6f, 0); Flying = false; High = 0; ThudAt = Time.time; ThudHard = 0.25f;      // (she goes in a little deeper by the speed she came down with, and rises again)
            Air.turn *= 0.4f; Air.lean = _leaned; Throttle = 0; _moving = Time.time + 2; Debug.Log($"[Ships] {key} is down on the water at {Air.vF:0.0} m/s, {DustLeft:0} s of dust left"); foreach (float z in new[] { 0.35f, 0f, -0.3f }) foreach (int s in new[] { -1, 1 }) World.Water.Ring(transform.TransformPoint(new Vector3(s * plan.beam * 0.6f, 0, plan.length * z)), 0.9f); if (PilotOn && _pilot != "hold") _way = null;
        }

        /// <summary>Where the pilot wants her in the air: that heading and that high.</summary>
        bool FlyPilot(out float head, out float high)
        {
            head = _heading; high = _holdHigh; if (_pilot == "hold") return true; var d = _goal - _sea; d.y = 0; float l = d.magnitude; head = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; high = Mathf.Max(60, _holdHigh);
            // down on open water some way before it, and in under sail
            if (l < Mathf.Max(1400, High * 5 + 500)) high = -20; return true;
        }
        float _holdHigh;
    }
}
