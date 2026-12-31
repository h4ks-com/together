using Together.Fly;
using UnityEngine;

namespace Together.Player
{
    /// <summary>
    /// The autopilot (asked for on 2026-12-24: "some kind of autopilot toggle for flying, so I can lock a speed and
    /// direction while using my phone"). One key, in the air: whatever speed and direction I have at that moment is
    /// held, with my hands off the keys, the phone up, or typing on it. The same key again, or any flying key pressed
    /// afresh, takes it back; so does landing, and flying into something that stops me.
    /// In the flying shoes, on wings and under the helicopter hat it holds the very speed and way I was going. Plane
    /// wings keep their heading, their climb and their engines as they were (their speed is the air's affair). The flying
    /// bicycle pedals on the way it was pointed, as fast and as steeply as it was going.
    /// While it holds, my body stays facing as it was and the mouse turns only the view (the wish, 2026-12-24: "the
    /// camera being able to turn while in autopilot is expected... the character should LOCK when autopilot"): all the
    /// way round me with the camera behind my head, as far as a neck goes through my own eyes (FaceAir in
    /// FirstPersonController.Look.cs; RideView for the bicycle; PlaneStep for plane wings).
    /// </summary>
    public partial class FirstPersonController
    {
        /// <summary>The autopilot is holding my flight.</summary>
        public bool Autopilot { get; private set; }
        /// <summary>(for the flying steps: it is on, and it is my own flight, not a companion's)</summary>
        bool AutoOn => Autopilot && (!aiDriven || _autoTest);
        bool _autoTest;      // (a test flies by script, which is how a companion flies: it says so, to have the autopilot all the same)
        Vector3 _autoV, _autoWas;
        float _autoYaw, _autoClimb, _autoThr, _autoUp, _autoSpeed, _autoStuck, _autoToldAt;

        static readonly string[] FlyingKeys = { "forward", "back", "left", "right", "jump", "dive" };
        static readonly string[] Compass = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };
        /// <summary>A direction over the ground in words (north is the way the map's top will be: +Z).</summary>
        public static string Heading(Vector3 way)
        {
            if (new Vector2(way.x, way.z).sqrMagnitude < 0.01f) return "";
            float a = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg; if (a < 0) a += 360f;
            return Compass[Mathf.RoundToInt(a / 45f) % 8];
        }

        bool InTheAir => Soaring || Winging || Flying;
        Vector3 AirVelocity => Soaring ? _soarV : Winging ? _wingV : Flying ? Quaternion.Euler(0, _rideYaw, 0) * Vector3.forward * RideSpeed + Vector3.up * _flyV : Vector3.zero;

        /// <summary>Holds what I am doing now. False (and says why) when I am not flying.</summary>
        public bool AutopilotOn()
        {
            if (aiDriven && !_autoTest) return false;
            if (!InTheAir)
            {
                if (Time.time > _autoToldAt) { _autoToldAt = Time.time + 3f; UI.Toasts.Say("star", "The autopilot is for flying: take off first.", "autopilot"); }
                return false;
            }
            var v = AirVelocity;
            // (nearly level is level: nobody means to sink a hand's breadth a second into the sea)
            if (Mathf.Abs(v.y) < 0.06f * v.magnitude || Mathf.Abs(v.y) < 0.25f) v.y = 0;
            if (v.magnitude < 0.6f) v = Vector3.zero;      // (hanging still: held where I am)
            _autoV = v;
            bool plane = Winging && Worn != null && Worn.kind.plane;
            _autoYaw = plane ? _planeYaw : Flying ? _rideYaw : transform.eulerAngles.y;      // (my body as it faces now: it is held so, see FaceAir)
            _autoClimb = Mathf.Abs(PlaneClimb) < 3f ? 0f : PlaneClimb; _autoThr = Throttle;
            _autoUp = Mathf.Abs(_flyV) < 0.25f ? 0f : _flyV; _autoSpeed = RideSpeed;
            Autopilot = true; _autoStuck = 0; _autoWas = transform.position;
            string key = Controls.Describe(Controls.Get("autopilot")[0]);
            string what = plane ? $"heading {Heading(Quaternion.Euler(0, _autoYaw, 0) * Vector3.forward)}, {(_autoClimb > 0 ? "climbing" : _autoClimb < 0 ? "going down" : "level")}"
                : v == Vector3.zero ? "holding you where you are"
                : $"{UI.Units.Speed(v.magnitude)}{(Heading(v).Length > 0 ? ", heading " + Heading(v) : "")}{(v.y > 0.5f ? ", climbing" : v.y < -0.5f ? ", going down" : "")}";
            UI.Toasts.Say("star", $"Autopilot on: {what}. {key} or any flying key takes it back.", "autopilot");
            Debug.Log($"[Autopilot] on: {v.magnitude:0.0} m/s, {v}, at {transform.position}");
            return true;
        }

        public void AutopilotOff(string why = null)
        {
            if (!Autopilot) return;
            Autopilot = false;
            if (!aiDriven) UI.Toasts.Say("star", why ?? "Autopilot off: it is yours again.", "autopilot");
            Debug.Log($"[Autopilot] off{(why != null ? ": " + why : "")} at {transform.position}");
        }

        /// <summary>Every frame, before the flying itself.</summary>
        void AutopilotStep(bool active)
        {
            if (aiDriven && !_autoTest) { Autopilot = false; return; }
            if (Autopilot)
            {
                if (!InTheAir) { AutopilotOff("Autopilot off: you are down."); return; }
                if (active)
                    foreach (var k in FlyingKeys)
                        if (Controls.Down(k)) { AutopilotOff(); break; }
            }
            if (active && Controls.Down("autopilot")) { if (Autopilot) AutopilotOff(); else AutopilotOn(); }
            if (!Autopilot) return;
            // up against something that will not let me by: it lets go instead of pushing on for ever
            float dt = Time.deltaTime, asked = (Soaring || Winging) && !(Worn != null && Worn.kind.plane && Winging) ? _autoV.magnitude : Flying ? _autoSpeed : 0f;
            float went = dt > 1e-5f ? (transform.position - _autoWas).magnitude / dt : asked; _autoWas = transform.position;
            _autoStuck = asked > 2f && went < asked * 0.2f ? _autoStuck + dt : 0f;
            if (_autoStuck > 1.5f) { AutopilotOff("Autopilot off: something is in the way."); return; }
            // what it is holding, said quietly while it holds (the plane wings have a readout of their own)
            if (Winging && Worn != null && Worn.kind.plane) return;
            var v = AirVelocity; float gap = FlyGap;
            UI.Readout.Say($"Autopilot     {UI.Units.Speed(v.magnitude)}{(Heading(v).Length > 0 ? "     " + Heading(v) : "")}     {UI.Units.Length(gap)} up",
                $"{Controls.Describe(Controls.Get("autopilot")[0])} or any flying key takes it back");
        }

        /// <summary>For the tests: as the key does.</summary>
        public bool AutopilotForTest(bool on) { _autoTest = true; if (on) return AutopilotOn(); AutopilotOff(); _autoTest = false; return true; }
    }
}
