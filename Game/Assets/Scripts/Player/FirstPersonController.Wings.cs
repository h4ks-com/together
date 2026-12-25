using Together.Build;
using Together.Fly;
using UnityEngine;

namespace Together.Player
{
    /// <summary>Flying with wings on: Jump again in the air spreads them, forward goes where I look, Jump climbs, Swim down
    /// sinks, Run is faster; letting go glides gently down and I land on my feet.</summary>
    public partial class FirstPersonController
    {
        /// <summary>The wings I have on, and whether I am up in the air on them.</summary>
        public Wings Worn { get; private set; }
        public bool Winging { get; private set; }
        /// <summary>In the air by wings or on the flying bicycle.</summary>
        public bool InFlight => Winging || Flying || Soaring;
        /// <summary>I have something on that flies.</summary>
        public bool OwnWay => Worn != null || Feet != null && Feet.kind != null && Feet.kind.flies;
        public bool CanFly => OwnWay && !OnRide && !Seated && Aboard == null && !Swimming || Steering && Riding.kind.fly;
        public float FlyGap => Soaring ? Feet.Gap : Winging ? Worn.Gap : Riding != null ? Riding.Gap : 0f;
        Vector3 _wingV; float _wingToldAt;
        const float WingCeiling = 160f;

        public void WingsOn(Wings w)
        {
            if (w == null || w.kind == null || w == Worn || w.Taken) return;
            if (Worn != null) WingsOff();
            if (Feet != null && Feet.kind.flies) { if (Soaring && Feet.Gap > 1.2f) return; ShoesOff(); }      // (one way of flying at a time)
            Worn = w; w.Took(this); Debug.Log($"[Wings] {w.kind.id} on");
        }
        public void WingsOff()
        {
            if (Worn == null) return;
            var w = Worn; if (Winging) Fold(); Worn = null; w.PutDown(this); Debug.Log($"[Wings] {w.kind.id} off at {w.transform.position}");
        }
        /// <summary>The wings went away while on (the house changed, the game is closing): off, without putting them anywhere.</summary>
        public void WingsGone() { if (Worn == null) return; var w = Worn; if (Winging) Fold(); Worn = null; Debug.Log($"[Wings] {(w.kind != null ? w.kind.id : "?")} gone from the house"); }
        /// <summary>The key that hangs a jacket up: the wings first, then the jacket. True if it was the wings.</summary>
        bool TakeWingsOff()
        {
            if (Worn == null) return false;
            if (Winging && Worn.Gap > 1.2f) { if (Time.time > _wingToldAt) { _wingToldAt = Time.time + 3f; UI.Toasts.Say("coin", $"Not {Worn.Gap:0} meters up! Land first.", "wings"); } return true; }
            WingsOff(); return true;
        }

        /// <summary>Room to spread them here: out of doors always; indoors when they are small enough (a small wearer's, or made
        /// small in the Wings app).</summary>
        bool WingRoom(out bool outside) { outside = Ride.Outside(transform.position); return outside || Worn.Span <= Wings.IndoorSpan; }

        void Fold() { Winging = false; aiFly = false; aiClimb = 0; _velocity = Vector3.ClampMagnitude(new Vector3(_wingV.x, 0, _wingV.z), runSpeed); _fall = -1f; _lastFall = 0; _wingV = Vector3.zero; }

        /// <summary>A frame on wings. True if it has moved me.</summary>
        bool WingStep(bool active)
        {
            if (Worn == null) return false;
            if (!Worn.gameObject.activeInHierarchy) { WingsOff(); return false; }
            float dt = Time.deltaTime; bool keys = active && !aiDriven;
            if (!Winging)
            {
                if (Swimming || Down || Seated || Aboard != null || OnRide || OnToy != null || Handstanding) return false;
                bool again = keys && Controls.Down("jump") && Airborne && _airFor > 0.1f, caught = Airborne && _fall < -8.5f && Worn.Gap > 2f;
                if (!again && !caught && !(aiDriven && aiFly)) return false;
                if (!WingRoom(out _))
                {
                    if (again && Time.time > _wingToldAt) { _wingToldAt = Time.time + 5f; UI.Toasts.Say("coin", $"They're {Worn.Span:0.0} m across: no room to spread them in here. Outside! (Or make them smaller in the Wings app on your phone.)", "wings"); }
                    return false;
                }
                _wingV = Worn.kind.plane && !aiDriven ? new Vector3(_velocity.x, _fall, _velocity.z) : new Vector3(_velocity.x, caught ? _fall * 0.8f : Mathf.Max(_fall, 2.2f), _velocity.z);
                if (Worn.kind.plane && !aiDriven) PlaneStart();
                StopTumbling(); Winging = true; _jumpAsked = -9f; Debug.Log($"[Wings] up at {transform.position}");
            }
            if (Swimming || Down || Seated || OnRide) { Fold(); return false; }
            if (!WingRoom(out bool outside)) { Fold(); return false; }
            if (Worn.kind.plane && !aiDriven) return PlaneStep(keys, outside, dt);
            if (Worn.kind.heli) return HeliStep(keys, outside, dt);

            float gap = Worn.Gap; bool climb = keys && Controls.Held("jump"), sink = keys && Controls.Held("dive"), fast = keys && Controls.Held("run");
            Vector3 want = Vector3.zero; bool going = false;
            if (aiDriven) { want = Quaternion.Euler(0, _yaw, 0) * new Vector3(0, 0, Mathf.Clamp(aiMove.z, 0, outside ? 12f : 3.2f)); want.y = aiClimb; going = true; }
            else if (keys)
            {
                float x = (Controls.Held("right") ? 1 : 0) - (Controls.Held("left") ? 1 : 0), z = (Controls.Held("forward") ? 1 : 0) - (Controls.Held("back") ? 1 : 0);
                if (x != 0 || z != 0)
                {
                    float tilt = Mathf.Abs(_pitch) < 5f ? 0 : _pitch - Mathf.Sign(_pitch) * 5f;      // (looking about level keeps level)
                    want = Quaternion.Euler(tilt, _yaw, 0) * Vector3.ClampMagnitude(new Vector3(x * 0.7f, 0, z < 0 ? z * 0.4f : z), 1f) * (!outside ? fast ? 4.5f : 3.2f : fast ? 17f : 10f); going = true;
                }
                if (climb) { want.y = Mathf.Max(want.y, 0) + (outside ? 4.2f : 2f); going = true; }
                if (sink) { want.y = Mathf.Min(want.y, 0) - (outside ? 5f : 2f); going = true; }
            }
            if (outside && World.Gifts.Wind > 1f) { want.x *= World.Gifts.Wind; want.z *= World.Gifts.Wind; }      // (the Wanderer's wind behind me)
            if (AutoOn) { want = !outside ? Vector3.ClampMagnitude(_autoV, 3.2f) : _autoV; going = true; climb = sink = false; }      // (the autopilot holds what it was given)
            if (!going) want = new Vector3(_wingV.x * 0.5f, outside ? -1.3f : -0.5f, _wingV.z * 0.5f);
            if (gap > WingCeiling - 12f) want.y = Mathf.Min(want.y, (WingCeiling - gap) * 0.4f);
            if (want.y < 0) want.y = Mathf.Max(want.y, -(0.7f + gap * 1.1f));                        // (a soft landing, whatever the dive)
            bool water = World.Water.Over(transform.position, out float top, out _) && Mathf.Abs(transform.position.y - gap - top) < 0.3f;
            if (water && gap < 3f && !sink) want.y = Mathf.Max(want.y, (0.6f - gap) * 2.5f);
            if (water && sink && gap < 0.35f) { Fold(); return false; }                              // (down into the water, if that is what I want)
            float k = going ? 2.1f : 0.8f, kv = going ? 2.8f : 1.7f;
            _wingV.x = Mathf.Lerp(_wingV.x, want.x, 1f - Mathf.Exp(-k * dt)); _wingV.z = Mathf.Lerp(_wingV.z, want.z, 1f - Mathf.Exp(-k * dt)); _wingV.y = Mathf.Lerp(_wingV.y, want.y, 1f - Mathf.Exp(-kv * dt));

            // indoors: gently, and through a doorway at the height that fits it, as in the flying shoes
            if (!outside && _wingV.magnitude > 4.5f) _wingV = Vector3.Lerp(_wingV, Vector3.ClampMagnitude(_wingV, 4.5f), 1f - Mathf.Exp(-14f * dt));
            if (!outside && going) { float fit = FitThrough(new Vector3(want.x, 0, want.z)); if (fit != 0) { _fitUntil = Time.time + 0.35f; _wingV.y = fit < 0 ? Mathf.Min(_wingV.y, Mathf.Max(fit * 5f, -3f)) : Mathf.Max(_wingV.y, Mathf.Min(fit * 5f, 3f)); } }
            float turned = FaceAir(dt);      // (my body the way I look; locked, with only the view turning, while the autopilot has it)
            _eye = Mathf.Lerp(_eye, eyeHeight, 1f - Mathf.Exp(-9f * dt)); PlaceHead(turned);
            var before = transform.position; _cc.Move(_wingV * dt); var did = (transform.position - before) / Mathf.Max(dt, 1e-4f);
            if (did.magnitude < _wingV.magnitude * 0.6f) _wingV = Vector3.Lerp(_wingV, did, 1f - Mathf.Exp(-12f * dt));      // up against something
            if (FellOut(transform.position)) { _cc.enabled = false; transform.position = _lastSafe + Vector3.up * 0.1f; _cc.enabled = true; Fold(); return true; }
            _velocity = Vector3.zero; _fall = 0;
            if (_cc.isGrounded && _wingV.y <= 0.1f && !climb && !(aiDriven && aiClimb > 0.1f) && !(Time.time < _fitUntil && !sink)) { Debug.Log($"[Wings] down at {transform.position}, {did.magnitude:0.0} m/s"); _lastSafe = transform.position; Fold(); _groundAt = Time.time; }
            return true;
        }
    }
}
