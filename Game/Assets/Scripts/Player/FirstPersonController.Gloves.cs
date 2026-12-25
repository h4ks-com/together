using Together.Build;
using Together.Fly;
using Together.Net;
using UnityEngine;

namespace Together.Player
{
    /// <summary>The comet gloves: gathering a ball of light and throwing it, and being hit by one: limp through the air until
    /// I come to rest, or until what I fly with catches me.</summary>
    public partial class FirstPersonController
    {
        public Gloves Gloved { get; private set; }
        /// <summary>How many seconds' worth of light is between my hands (0: none).</summary>
        public float Charge { get; private set; }
        public float OrbRest => Mathf.Max(0f, _orbNext - Time.time);
        /// <summary>Thrown by one, and not yet come to rest.</summary>
        public bool Hurled { get; private set; }
        [System.NonSerialized] public bool aiCharge; [System.NonSerialized] public Vector3? aiOrbAt;
        float _orbNext = -9f, _sweep = -1f, _hurlFor, _orbTold; bool _orbHands; Vector3 _hurlV;

        public void GlovesOn(Gloves g) { if (g == null || g == Gloved || g.Taken) return; if (Gloved != null) GlovesOff(); Gloved = g; g.Took(this); Debug.Log("[Orb] gloves on"); }
        public void GlovesOff() { if (Gloved == null) return; var g = Gloved; Gloved = null; Charge = 0; g.PutDown(this); Debug.Log("[Orb] gloves off"); }
        public void GlovesGone() { if (Gloved == null) return; Gloved = null; Charge = 0; Debug.Log("[Orb] gloves gone from the house"); }
        bool TakeGlovesOff() { if (Gloved == null) return false; GlovesOff(); return true; }

        bool HandsFree => !Seated && !OnRide && Aboard == null && !Down && !Swimming && Hugging == null && !HandsHeld && _faint <= 0f && Together.Games.Holder.Current == null && (Hands.Instance == null || Hands.Instance.Held == null);

        void OrbStep(bool active)
        {
            float dt = Time.deltaTime; bool hold = Gloved != null && (aiDriven ? aiCharge : active && Controls.Held("orb")), free = HandsFree;
            if (hold && Charge <= 0f && !aiDriven && Controls.Down("orb") && Time.time > _orbTold)
            {
                if (OrbRest > 0f) { _orbTold = Time.time + 1.5f; UI.Toasts.Say("star", $"The gloves are still catching their breath: {Mathf.CeilToInt(OrbRest)} s.", "orb"); }
                else if (!free) { _orbTold = Time.time + 3f; UI.Toasts.Say("star", "You need both hands free, and your feet under you (or the air).", "orb"); }
            }
            if (hold && free && OrbRest <= 0f) Charge = Mathf.Min(Orb.Longest, Charge + dt);
            else if (Charge > 0f)
            {
                if (!hold && free && Gloved != null && Charge >= 0.3f)
                {
                    Vector3 to; if (aiDriven && aiOrbAt.HasValue) to = aiOrbAt.Value;
                    else
                    {
                        var dir = head != null ? head.forward : transform.forward; to = EyePoint + dir * 300f; float near = 300f;
                        foreach (var h in Physics.RaycastAll(EyePoint + dir * 0.4f, dir, 300f, ~0, QueryTriggerInteraction.Ignore)) if (h.distance < near && !h.collider.transform.IsChildOf(transform)) { near = h.distance; to = h.point; }
                    }
                    Orb.Throw(this, Charge, to); _orbNext = Time.time + Orb.Rest; _sweep = 0f;
                }
                Charge = 0f;
            }
            OrbHands(dt);
        }

        // gathering: one palm before the chest, the other circling over it, as one would warm them at a lantern; thrown: both swept
        // up from the hip and away
        void OrbHands(float dt)
        {
            if (_sweep >= 0f) { _sweep += dt / 0.42f; if (_sweep >= 1f) _sweep = -1f; }
            bool want = Charge > 0f || _sweep >= 0f && !Down; if (!want) { if (_orbHands) { _orbHands = false; Hands.ToolRight = Hands.ToolLeft = null; Hands.ToolGrip = 0.85f; Hands.ToolLeftGrip = 0.85f; } return; }
            _orbHands = true; Hands.ToolGrip = Hands.ToolLeftGrip = 0.04f; var t = transform; Vector3 r = t.right, f = t.forward, u = Vector3.up;
            if (Charge > 0f)
            {
                var mid = Orb.Palms(t, Size, eyeHeight); float body = Mathf.Clamp(eyeHeight, 0.1f, 5f) / 1.5f, gap = Mathf.Lerp(0.10f, 0.25f, Mathf.Clamp01(Charge / 2.5f)) * Size * body, a = Time.time * 1.1f, shake = Mathf.InverseLerp(5f, 10f, Charge) * 0.012f * Size * body;
                var tremble = new Vector3(Mathf.PerlinNoise(Time.time * 17f, 0) - 0.5f, Mathf.PerlinNoise(0, Time.time * 17f) - 0.5f, 0) * 2f * shake;
                Hands.ToolRight = mid - u * gap * 0.75f + r * gap * 0.35f + tremble; // the left hand cups the ball from above, drifting a little and slowly (it went round and round over it once: the
                // whole forearm swung with it, and it looked like the arm flapping)
                Hands.ToolLeft = mid + u * gap * 0.8f + (r * Mathf.Cos(a) + f * Mathf.Sin(a)) * gap * 0.1f - r * gap * 0.2f - tremble;
            }
            else
            {
                float k = Mathf.SmoothStep(0, 1, _sweep), s = Size * Mathf.Clamp(eyeHeight, 0.1f, 5f) / 1.5f; var low = t.position + (u * 0.82f + f * 0.08f + r * 0.16f) * s; var up = t.position + (u * 1.42f + f * 0.62f) * s; var at = Vector3.Lerp(low, up, k) + f * Mathf.Sin(k * Mathf.PI) * 0.16f * s; Hands.ToolRight = at + r * 0.1f * s; Hands.ToolLeft = at - r * 0.1f * s;
            }
        }

        // ------------------------------------------------------------------ hit by one

        /// <summary>Thrown, this fast, limp. False: something holds me where I am (a seat in a balloon).</summary>
        public bool Hurl(Vector3 v, string why)
        {
            if (Aboard != null || _faint > 0f) return false;
            var net = NetGame.Instance; var body = net != null ? net.MyBody : null; Charge = 0;
            if (Hugging != null) StopHugging(); if (Seated) StandUp(); if (OnRide) GetOff(); if (Soaring) Alight(); if (Winging) Fold(); if (Swimming) StopSwim();
            if (Size > 1f) { Mushrooms = 0; _growLeft = 0; SetSize(1f); }
            _kneel = 0; StopTumbling(); if (Down && body != null && body.Flopped) { if (Hurled) body.Reattach(transform); body.GetUp(true); } _upFor = 0f; Down = Hurled = false;
            var spin = Vector3.Cross(Vector3.up, v).normalized * Mathf.Clamp(v.magnitude * 0.3f, 3f, 11f); _cc.Move(Vector3.up * 0.12f); _velocity = new Vector3(v.x, 0, v.z); _fall = v.y; Debug.Log($"[Orb] hurled {v.magnitude:0.0} m/s from {transform.position}");
            if (body != null) body.seated = false;
            if (body == null || !body.Flop(v, spin)) { Airborne = true; _airFor = 0; return true; }
            Down = true; _downFor = _stillFor = 0; Hurled = true; _hurlFor = 0; _hurlV = v; net.Flopped(v, spin, "!" + why); body.Detach(); return true;
        }

        /// <summary>Through the air, and bouncing: I go where my body goes. True while it lasts.</summary>
        bool HurlStep(bool active)
        {
            if (!Hurled) return false;
            var body = NetGame.Instance != null ? NetGame.Instance.MyBody : null; if (!Down || body == null || !body.Flopped) { Hurled = false; if (body != null) body.Reattach(transform); return false; }
            float dt = Time.deltaTime; _hurlFor += dt; var hips = body.FlopPlace; _hurlV = body.FlopVelocity;
            float under = Wings.Under(hips, out bool water), gap = hips.y - under; var at = new Vector3(hips.x, Mathf.Max(hips.y - 0.9f, under + 0.02f), hips.z); if (gap < -0.5f) at.y = hips.y;
            _cc.enabled = false; transform.position = at; _cc.enabled = true; _groundAt = -9f;
            if (FellOut(at)) { Debug.Log($"[Orb] fell out of the world at {hips} (the ground under it: {under:0.0}; water: {World.Water.Over(hips, out float wt, out _)}), {_hurlFor:0.0} s after: back to {_lastSafe}"); Back(body); _cc.enabled = false; transform.position = _lastSafe + Vector3.up * 0.1f; _cc.enabled = true; body.GetUp(true); NetGame.Instance.GotUp(); Down = false; _fall = -1f; _velocity = Vector3.zero; return false; }
            if (World.Water.Over(hips, out float top, out _) && hips.y < top - 0.15f && under < top)      // into the water: that wakes anybody
            {
                World.Water.Splash(new Vector3(hips.x, top, hips.z), Mathf.Clamp01(_hurlV.magnitude / 22f)); Rouse(body); _velocity = Vector3.ClampMagnitude(new Vector3(_hurlV.x, 0, _hurlV.z), 3f); _fall = -2f; return false;
            }
            bool flier = OwnWay && Ride.Outside(transform.position), tap = active && !aiDriven && Controls.Down("jump");
            if (flier && _hurlFor > 0.5f && gap > 2.6f && (tap || _hurlV.y < -8.7f))      // what I fly with catches me
            {
                Rouse(body); Airborne = true; _airFor = 0.3f; _fall = _hurlV.y; _lastFall = _fall; _velocity = new Vector3(_hurlV.x, 0, _hurlV.z); Debug.Log($"[Orb] caught in the air, {gap:0.0} m up, {_hurlFor:0.0} s after"); return false;
            }
            if (_hurlFor > 0.5f && gap < 0.7f && body.FlopSpeed < 2.5f || _hurlFor > 18f) { Back(body); Hurled = false; _downFor = _stillFor = 0; Debug.Log($"[Orb] came to rest at {transform.position}, {_hurlFor:0.0} s after"); return false; }
            return true;
        }
        void Back(Avatars.AvatarBody body) { Hurled = false; body.Reattach(transform); }
        void Rouse(Avatars.AvatarBody body) { Back(body); body.GetUp(true); NetGame.Instance.GotUp(); Down = false; _upFor = 0f; _downFor = 0f; }
    }
}
