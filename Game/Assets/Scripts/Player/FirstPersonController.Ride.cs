using Together.Build;
using Together.Net;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Player
{
    /// <summary>On a bicycle, a board or a scooter: forward goes, back brakes (and walks it backwards from a stand), and
    /// it turns towards where you look, wider the faster you go. Only out of doors: it stops at a doorway.</summary>
    public partial class FirstPersonController
    {
        /// <summary>What I am riding (or wheeling along), and where on it.</summary>
        public Ride Riding { get; private set; }
        public int RideSeat { get; private set; }
        public bool OnRide => Riding != null && RideSeat != Ride.Wheeled;
        /// <summary>Wheels are under me and I am the one steering.</summary>
        public bool Steering => Riding != null && RideSeat == Ride.Rider;
        public float RideSpeed { get; private set; }
        /// <summary>How many times I have rung the bell (it goes out with my movement, and the others' games ring it).</summary>
        public byte BellCount { get; private set; }
        float _rideYaw, _rideTurn, _rideAlone, _rideToldAt, _rideDoorAt;

        public void GetOn(Ride ride, int seat)
        {
            if (ride == null || ride.kind == null || Seated || Aboard != null || ride.Taken(seat)) return;
            if (Riding != null) GetOff();
            RideSpeed = 0; _rideTurn = 0; _rideAlone = 0; _velocity = Vector3.zero; _fall = 0;
            _rideYaw = ride.HeadingNow;
            if (seat != Ride.Wheeled)
            {
                _cc.enabled = false;
                transform.position = ride.transform.position + Vector3.up * 0.03f;
                _cc.enabled = seat == Ride.Rider;
                _yaw = _rideYaw;
            }
            Riding = ride; RideSeat = seat;
            ride.Took(this, seat);
            if (seat != Ride.Wheeled) transform.rotation = Quaternion.Euler(0, _rideYaw, 0);
            Debug.Log($"[Ride] {(seat == Ride.Rider ? "riding" : seat == Ride.Passenger ? "passenger on" : "wheeling")} {ride.kind.id} at {transform.position}");
        }

        public void GetOff()
        {
            if (Riding == null) return;
            var ride = Riding; int seat = RideSeat;
            Riding = null; RideSeat = 0; RideSpeed = 0;
            _cc.enabled = false;
            if (seat != Ride.Wheeled)
            {
                // off to the side there is room on (the left first, as people do)
                var rot = Quaternion.Euler(0, _rideYaw, 0);
                var from = transform.position;
                float behind = seat == Ride.Passenger ? -0.5f : 0f;
                var best = from;
                foreach (var d in new[] { new Vector3(-0.62f, 0, behind), new Vector3(0.62f, 0, behind), new Vector3(0, 0, -1.4f), new Vector3(0, 0, 1.5f) })
                {
                    var p = from + rot * d;
                    if (Room(p, ride)) { best = p; break; }
                }
                transform.position = best + Vector3.up * 0.04f;
            }
            ride.Left(seat);
            _cc.enabled = true;
            _velocity = Vector3.zero; _fall = 0;
            Debug.Log($"[Ride] off {ride.kind.id} at {transform.position}");
        }

        static bool Room(Vector3 p, Ride ride)
        {
            foreach (var c in Physics.OverlapCapsule(p + Vector3.up * 0.5f, p + Vector3.up * 1.4f, 0.24f, ~0, QueryTriggerInteraction.Ignore))
                if (!c.transform.IsChildOf(ride.transform) && !(c is CharacterController)) return false;
            return Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Use, while on a ride or wheeling one.</summary>
        void UseRide()
        {
            var ride = Riding;
            if (RideSeat == Ride.Wheeled && Ride.Outside(transform.position) && Ride.Outside(ride.transform.position)) { GetOff(); GetOn(ride, Ride.Rider); return; }
            GetOff();
        }

        /// <summary>A frame on wheels. True if it has moved me (walking is left out).</summary>
        bool RideStep(bool active)
        {
            if (Riding == null) return false;
            if (!Riding.gameObject.activeInHierarchy) { GetOff(); return false; }
            if (RideSeat == Ride.Wheeled) return false;
            float dt = Time.deltaTime;
            if (RideSeat == Ride.Passenger)
            {
                _rideYaw = Riding.HeadingNow;
                _rideAlone = Riding.Taken(Ride.Rider) ? 0 : _rideAlone + dt;
                if (_rideAlone > 0.4f) { GetOff(); return false; }      // whoever was riding got off: so do I
                if (active && !aiDriven && SpacePressed) { GetOff(); return false; }
                RideView();
                return true;
            }

            float top = Riding.kind.top, want = 0;
            bool brake = false;
            if (aiDriven) { want = Mathf.Clamp(aiMove.z, 0, top); brake = want < RideSpeed - 0.5f; }
            else if (active)
            {
                if (SpacePressed) { GetOff(); return false; }
                if (Controls.Down("fire") && Riding.kind.bell) { BellCount++; Riding.Bell(); }
                if (Controls.Held("back")) { brake = RideSpeed > 0.1f; want = brake ? 0 : -1f; }
                else if (Controls.Held("forward")) want = top;
            }
            float rate = want > RideSpeed ? Mathf.Lerp(4.2f, 1.6f, Mathf.Clamp01(RideSpeed / top)) : brake ? 8.5f : 1.5f;
            if (want < 0) rate = 3f;
            RideSpeed = Mathf.MoveTowards(RideSpeed, want, rate * dt);

            // towards where I look: wider the faster (as much as tyres hold)
            float speed = Mathf.Abs(RideSpeed);
            float most = speed < 0.15f ? 70f : Mathf.Min(125f, 430f / Mathf.Max(speed, 0.1f));
            float off = Mathf.DeltaAngle(_rideYaw, _yaw);
            _rideTurn = Mathf.Lerp(_rideTurn, Mathf.Clamp(off * 3.4f, -most, most), 1f - Mathf.Exp(-9f * dt));
            _rideYaw += _rideTurn * dt;
            _yaw = _rideYaw + Mathf.Clamp(Mathf.DeltaAngle(_rideYaw, _yaw), -115f, 115f);
            var rot = Quaternion.Euler(0, _rideYaw, 0);
            var fwd = rot * Vector3.forward;
            transform.rotation = rot;

            if (RideSpeed > 0.01f) Ahead(fwd, dt);
            _fall = _cc.isGrounded ? -2f : _fall - 9.81f * dt;
            if (_cc.isGrounded) _lastSafe = transform.position;
            if (transform.position.y < FallBelow)
            {
                _cc.enabled = false; transform.position = _lastSafe + Vector3.up * 0.1f; _cc.enabled = true;
                _fall = 0; RideSpeed = 0;
            }
            var before = transform.position;
            if (_cc.enabled) _cc.Move((fwd * RideSpeed + Vector3.up * _fall) * dt);
            var went = transform.position - before; went.y = 0;
            if (speed > 0.5f && went.magnitude < speed * dt * 0.35f) RideSpeed *= Mathf.Exp(-9f * dt);      // up against something
            _velocity = Vector3.zero;
            RideView();
            return true;
        }

        static bool SpacePressed => Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;

        /// <summary>What is in front of the front wheel: a wall stops it, a shut gate is opened, indoors is not for riding.</summary>
        void Ahead(Vector3 fwd, float dt)
        {
            float reachOut = Riding.Front + 0.12f + RideSpeed * Mathf.Max(dt, 0.05f);
            var net = NetGame.Instance;
            if (!Ride.Outside(transform.position + fwd * reachOut))
            {
                RideSpeed = 0;
                if (!aiDriven && Time.time > _rideToldAt)
                {
                    _rideToldAt = Time.time + 6f;
                    string use = Controls.Describe(Controls.Get("use")[0]);
                    UI.Toasts.Say("coin", Riding.kind.board ? $"Not indoors. {use} gets off, then pick it up." : $"Not indoors. {use} gets off; inside, {use} on it wheels it.", "ride");
                }
                return;
            }
            float nearest = float.MaxValue; Collider what = null;
            foreach (var h in Physics.SphereCastAll(transform.position + Vector3.up * 0.62f, 0.17f, fwd, reachOut, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.distance >= nearest || h.collider.transform.IsChildOf(transform) || h.collider.transform.IsChildOf(Riding.transform)) continue;
                if (h.distance <= 0 && h.point == Vector3.zero) continue;      // (already touching it: riding away from it must work)
                if (h.normal.y > 0.6f) continue;                                // a slope
                var d = h.collider.GetComponentInParent<World.Door>();
                if (d != null && d.Target.Ajar) continue;
                nearest = h.distance; what = h.collider;
            }
            if (what == null) return;
            var door = what.GetComponentInParent<World.Door>();
            if (door != null && !door.secret && !door.Target.locked && door.Target.State == 0 && net != null && Time.time > _rideDoorAt)
            {
                _rideDoorAt = Time.time + 1f;
                net.RequestDoor(door.Target, door.Target.StateWanted(transform.position));
            }
            RideSpeed = Mathf.Min(RideSpeed, Mathf.Max(0, nearest - Riding.Front) / 0.12f);
        }

        void RideView()
        {
            _eye = Mathf.Lerp(_eye, Riding.EyeAbove(eyeHeight, RideSeat), 1f - Mathf.Exp(-9f * Time.deltaTime));
            PlaceHead(Mathf.Clamp(Mathf.DeltaAngle(_rideYaw, _yaw), -115f, 115f));
        }
    }
}
