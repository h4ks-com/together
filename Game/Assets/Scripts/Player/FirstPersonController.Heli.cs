using Together.Fly;
using UnityEngine;

namespace Together.Player
{
    /// <summary>
    /// Flying in the helicopter hat (her ask of 2026-12-21: "fly like a helicopter"). Jump again in the air starts the
    /// rotor. Jump goes straight up and Swim down straight down; with nothing held it hovers where it is. The walking
    /// keys tilt me along, level, whatever I am looking at; Run is faster. Indoors too, gently. Coming down onto the
    /// ground lands me and the rotor runs down.
    /// </summary>
    public partial class FirstPersonController
    {
        /// <summary>Metres a second: along and faster along (out of doors), up, down.</summary>
        public const float HeliAlong = 7f, HeliFast = 11f, HeliUp = 5f, HeliDown = 6f;

        bool HeliStep(bool keys, bool outside, float dt)
        {
            float gap = Worn.Gap, s = Pace; bool climb = keys && Controls.Held("jump"), sink = keys && Controls.Held("dive"), fast = keys && Controls.Held("run");
            Vector3 want = Vector3.zero; bool along = false;
            if (aiDriven) { want = Quaternion.Euler(0, _yaw, 0) * new Vector3(0, 0, Mathf.Clamp(aiMove.z, 0, outside ? HeliFast : 3.2f)); want.y = Mathf.Clamp(aiClimb, -HeliDown, HeliUp); along = want.sqrMagnitude > 0.01f; }
            else if (keys)
            {
                float x = (Controls.Held("right") ? 1 : 0) - (Controls.Held("left") ? 1 : 0), z = (Controls.Held("forward") ? 1 : 0) - (Controls.Held("back") ? 1 : 0);
                if (x != 0 || z != 0) { want = Quaternion.Euler(0, _yaw, 0) * Vector3.ClampMagnitude(new Vector3(x, 0, z), 1f) * (!outside ? 3.2f : fast ? HeliFast : HeliAlong) * s; along = true; }
                if (climb) want.y = (outside ? HeliUp : 2.2f) * s;
                if (sink) want.y = -(outside ? HeliDown : 2.2f) * s;
            }
            if (outside && World.Gifts.Wind > 1f) { want.x *= World.Gifts.Wind; want.z *= World.Gifts.Wind; }      // (the Wanderer's wind behind me)
            if (AutoOn) { want = !outside ? Vector3.ClampMagnitude(_autoV, 3.2f) : _autoV; along = new Vector2(want.x, want.z).sqrMagnitude > 0.01f; climb = sink = false; }      // (the autopilot holds what it was given)
            if (gap > WingCeiling - 12f) want.y = Mathf.Min(want.y, (WingCeiling - gap) * 0.4f);
            if (want.y < 0) want.y = Mathf.Max(want.y, -(0.7f + gap * 1.1f));                        // (it sets me down, it does not drop me)
            bool water = World.Water.Over(transform.position, out float top, out _) && Mathf.Abs(transform.position.y - gap - top) < 0.3f;
            if (water && gap < 1.2f && !sink) want.y = Mathf.Max(want.y, (0.6f - gap) * 2.5f);
            if (water && sink && gap < 0.35f) { Fold(); return false; }                              // (down into the water, if that is what I want)
            // it takes a moment to tip over and gather way, and a moment to stop; up and down it answers at once
            float k = along ? 1.7f : 1.3f;
            _wingV.x = Mathf.Lerp(_wingV.x, want.x, 1f - Mathf.Exp(-k * dt)); _wingV.z = Mathf.Lerp(_wingV.z, want.z, 1f - Mathf.Exp(-k * dt)); _wingV.y = Mathf.Lerp(_wingV.y, want.y, 1f - Mathf.Exp(-3.4f * dt));

            // indoors: through a doorway at the height that fits it, as in the flying shoes
            if (!outside && _wingV.magnitude > 4.5f) _wingV = Vector3.Lerp(_wingV, Vector3.ClampMagnitude(_wingV, 4.5f), 1f - Mathf.Exp(-14f * dt));
            if (!outside && along) { float fit = FitThrough(new Vector3(want.x, 0, want.z)); if (fit != 0) { _fitUntil = Time.time + 0.35f; _wingV.y = fit < 0 ? Mathf.Min(_wingV.y, Mathf.Max(fit * 5f, -3f)) : Mathf.Max(_wingV.y, Mathf.Min(fit * 5f, 3f)); } }
            float turned = FaceAir(dt);      // (my body the way I look; locked, with only the view turning, while the autopilot has it)
            _eye = Mathf.Lerp(_eye, eyeHeight, 1f - Mathf.Exp(-9f * dt)); PlaceHead(turned);
            var before = transform.position; var touched = _cc.Move(_wingV * dt); var did = (transform.position - before) / Mathf.Max(dt, 1e-4f);
            if (did.magnitude < _wingV.magnitude * 0.6f) _wingV = Vector3.Lerp(_wingV, did, 1f - Mathf.Exp(-12f * dt));      // up against something (a ceiling, a wall)
            if (FellOut(transform.position)) { _cc.enabled = false; transform.position = _lastSafe + Vector3.up * 0.1f; _cc.enabled = true; Fold(); return true; }
            _velocity = Vector3.zero; _fall = 0;
            if (_cc.isGrounded && _wingV.y <= 0.1f && !climb && !(aiDriven && aiClimb > 0.1f) && !(Time.time < _fitUntil && !sink)) { Debug.Log($"[Heli] down at {transform.position}, {did.magnitude:0.0} m/s"); _lastSafe = transform.position; Fold(); _groundAt = Time.time; }
            return true;
        }
    }
}
