using Together.Build;
using Together.Moving;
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
        /// <summary>Up in the air on the flying bicycle, and whether I am pedalling there.</summary>
        public bool Flying { get; private set; }
        public bool FlyPedalling { get; private set; }
        /// <summary>For companions: how fast to climb (or, below 0, to come down), metres a second.</summary>
        [System.NonSerialized] public float aiClimb;
        /// <summary>For companions: wings out, off the ground.</summary>
        [System.NonSerialized] public bool aiFly;
        float _flyV;
        float _sprayAt;
        float _rideYaw, _rideTurn, _rideAlone, _rideToldAt, _rideDoorAt;

        public void GetOn(Ride ride, int seat)
        {
            if (ride == null || ride.kind == null || Seated || Aboard != null || ride.Taken(seat)) return;
            if (Riding != null) GetOff();
            if (OnToy != null) ToyOff(); if (Handstanding) return;
            RideSpeed = 0; _rideTurn = 0; _rideAlone = 0; _rideWasSet = false; Flying = FlyPedalling = aiFly = false; _flyV = 0; aiClimb = 0; _velocity = Vector3.zero; _fall = 0;
            _rideYaw = ride.HeadingNow; var stood = transform.position; float faced = transform.eulerAngles.y, looked = _yaw;
            if (seat != Ride.Wheeled)
            {
                _cc.enabled = false;
                transform.position = ride.transform.position + Vector3.up * 0.03f;
                _cc.enabled = seat == Ride.Rider;
                _yaw = _rideYaw;
            }
            Riding = ride; RideSeat = seat;
            ride.Took(this, seat);
            if (seat != Ride.Wheeled) { transform.rotation = Quaternion.Euler(0, _rideYaw, 0); StepOver(stood, faced, looked); }
            Debug.Log($"[Ride] {(seat == Ride.Rider ? "riding" : Ride.Carried(seat) ? "passenger on" : "wheeling")} {ride.kind.id} at {transform.position}");
        }

        Slide _over; float _overLook;
        /// <summary>Put somewhere at once (on a saddle, off it): I have it in hand from this moment, and am seen to step over, my view with me.</summary>
        void StepOver(Vector3 stood, float faced, float looked) { _over = Slide.From(gameObject, stood, faced); _overLook = Mathf.DeltaAngle(_yaw, looked); }

        public void GetOff() => GetOff(false);

        /// <summary>Space while it goes (or up in the air): off the side with its speed and a hop, landing as a jump does.
        /// Standing still on the ground it is just getting off.</summary>
        void LeapOff()
        {
            var ride = Riding; if (ride == null) return;
            var v = _rideVel; bool air = Flying || ride.InAir && ride.Gap > 0.3f;
            if (!air && new Vector2(v.x, v.z).magnitude < 0.6f) { GetOff(); return; }
            var from = transform.position; if (!air && !_sk) ride.LeavesGoing(v);      // (it rolls on without me: Build/Ride.Alone.cs)
            GetOff(true);
            var away = transform.position - from; away.y = 0; away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.zero;
            Debug.Log($"[Ride] jumped off {ride.kind.id} going {v.magnitude:0.0} m/s{(air ? $", {ride.Gap:0.0} m up" : "")}");
            Leap(v + away * 1.2f, Mathf.Max(v.y, 0f) + JumpSpeed * 0.8f * Mathf.Sqrt(Size));
        }
        Vector3 _rideVel, _rideWas; bool _rideWasSet;

        void GetOff(bool leap)
        {
            if (Riding == null) return;
            var ride = Riding; int seat = RideSeat;
            if (_sk) SkateLeave();
            Riding = null; RideSeat = 0; RideSpeed = 0; Flying = FlyPedalling = aiFly = false; _flyV = 0; aiClimb = 0;
            _cc.enabled = false;
            if (seat != Ride.Wheeled)
            {
                // off to the side there is room on (the left first, as people do)
                var rot = Quaternion.Euler(0, _rideYaw, 0);
                var from = transform.position; float faced = transform.eulerAngles.y;
                float behind = seat == Ride.Passenger ? ride.kind.fly ? -1.2f : -0.5f : seat == Ride.Third ? 0.4f : 0f, out_ = ride.kind.fly ? 0.8f : 0.62f;
                var best = from;
                foreach (var d in new[] { new Vector3(-out_, 0, behind), new Vector3(out_, 0, behind), new Vector3(0, 0, ride.kind.fly ? -2.5f : -1.4f), new Vector3(0, 0, ride.kind.fly ? 2f : 1.5f) })
                {
                    var p = from + rot * d;
                    if (Room(p, ride, !leap)) { best = p; break; }
                }
                transform.position = best + Vector3.up * 0.04f; if (!leap) StepOver(from, faced, _yaw);
            }
            ride.Left(seat);
            _cc.enabled = true;
            _velocity = Vector3.zero; _fall = 0;
            Debug.Log($"[Ride] off {ride.kind.id} at {transform.position}");
        }

        static bool Room(Vector3 p, Ride ride, bool ground = true)
        {
            foreach (var c in Physics.OverlapCapsule(p + Vector3.up * 0.5f, p + Vector3.up * 1.4f, 0.24f, ~0, QueryTriggerInteraction.Ignore))
                if (!c.transform.IsChildOf(ride.transform) && !(c is CharacterController)) return false;
            return !ground || Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Use, while on a ride or wheeling one.</summary>
        void UseRide()
        {
            var ride = Riding;
            if (ride.InAir && ride.Gap > 0.9f && RideSeat != Ride.Wheeled)
            {
                if (!aiDriven && Time.time > _rideToldAt) { _rideToldAt = Time.time + 3f; UI.Toasts.Say("coin", $"You're {ride.Gap:0} meters up. {(RideSeat == Ride.Rider ? "Stop pedalling and it glides down." : "You can get off when it lands.")}", "ride"); }
                return;
            }
            if (RideSeat == Ride.Wheeled && Ride.Outside(transform.position) && Ride.Outside(ride.transform.position)) { GetOff(); GetOn(ride, Ride.Rider); return; }
            // (Jump hops on these now, so Use is also the way off one that is going: off the side with its speed)
            if (RideSeat == Ride.Rider && SkateKind != SkateSet.None && SkateKind != SkateSet.Heavy)
            {
                if (Skating) SkateLeave();
                if (new Vector2(_rideVel.x, _rideVel.z).magnitude >= 0.6f) { LeapOff(); return; }
            }
            GetOff();
        }

        /// <summary>For checking: as if I pressed Use.</summary>
        public void ToggleRideForTest() => UseRide();
        /// <summary>For checking: as if I pressed Space on it.</summary>
        public void JumpOffForTest() => LeapOff();

        /// <summary>A frame on wheels. True if it has moved me (walking is left out).</summary>
        bool RideStep(bool active)
        {
            if (Riding == null) return false;
            if (!Riding.gameObject.activeInHierarchy) { GetOff(); return false; }
            if (RideSeat == Ride.Wheeled) { _rideWasSet = false; return false; }
            float dt = Time.deltaTime;
            if (_rideWasSet && dt > 0) _rideVel = Vector3.Lerp(_rideVel, (transform.position - _rideWas) / dt, 1f - Mathf.Exp(-40f * dt)); else _rideVel = Vector3.zero;
            _rideWas = transform.position; _rideWasSet = true;
            if (Ride.Carried(RideSeat))
            {
                _rideYaw = Riding.HeadingNow;
                _rideAlone = Riding.Taken(Ride.Rider) ? 0 : _rideAlone + dt;
                if (_rideAlone > 0.4f && Riding.Gap > 0.9f) { var left = Riding; GetOff(); GetOn(left, Ride.Rider); Flying = true; return true; }      // (up in the air: I take the handlebars)
                if (_rideAlone > 0.4f) { GetOff(); return false; }      // whoever was riding got off: so do I
                if (active && !aiDriven && SpacePressed) { LeapOff(); return false; }
                RideView(true);
                return true;
            }

            if (SkateStep(active)) { if (Riding != null) RideView(); return true; }
            if (Riding == null) return false;

            float top = Riding.kind.top, want = 0;
            bool brake = false;
            if (aiDriven) { want = Mathf.Clamp(aiMove.z, -1.3f, top); brake = want >= 0 && want < RideSpeed - 0.5f; }
            else if (active)
            {
                if (SpacePressed && (Riding.kind.fly ? Flying : SkateKind == SkateSet.Heavy || SkateKind == SkateSet.None)) { LeapOff(); return false; }      // (the others hop: FirstPersonController.Skate.cs)
                if (Controls.Down("fire") && Riding.kind.bell) { BellCount++; Riding.Bell(); }
                if (Controls.Held("back")) { brake = RideSpeed > 0.1f; want = brake ? 0 : -1f; }
                else if (Controls.Held("forward")) want = top;
            }
            float rate = want > RideSpeed ? Mathf.Lerp(4.2f, 1.6f, Mathf.Clamp01(RideSpeed / top)) : brake ? 8.5f : 1.5f;
            if (want < 0) rate = 3f;
            if (Riding.kind.fly) FlyStep(active, ref want, ref rate, dt);
            RideSpeed = Mathf.MoveTowards(RideSpeed, want, rate * dt);

            // towards where I look: wider the faster (as much as tyres hold)
            float speed = Mathf.Abs(RideSpeed);
            float most = speed < 0.15f ? 70f : Mathf.Min(125f, 430f / Mathf.Max(speed, 0.1f));
            float off = Mathf.DeltaAngle(_rideYaw, AutoOn && Flying ? _autoYaw : _yaw);
            _rideTurn = Mathf.Lerp(_rideTurn, Mathf.Clamp(off * 3.4f, -most, most), 1f - Mathf.Exp(-9f * dt));
            _rideYaw += _rideTurn * dt;
            var rot = Quaternion.Euler(0, _rideYaw, 0);
            var fwd = rot * Vector3.forward;
            transform.rotation = rot;

            if (RideSpeed > 0.01f) Ahead(fwd, dt);
            float sea = 0; bool afloat = !Flying && Riding != null && Riding.kind != null && Riding.kind.hover && World.Water.Over(transform.position, out sea, out _) && transform.position.y < sea + 0.05f;      // (a hoverboard goes over water as over the ground)
            if (afloat && RideSpeed > 2.5f && Time.time > _sprayAt) { _sprayAt = Time.time + 0.18f; World.Water.Splash(new Vector3(transform.position.x, sea, transform.position.z) - fwd * 0.45f, Mathf.Clamp01(RideSpeed / 9f) * 0.09f); }
            _fall = Flying ? _flyV : afloat ? Mathf.Clamp((sea - transform.position.y) * 8f, 0f, 6f) : _cc.isGrounded ? -2f : _fall - 9.81f * dt;
            if (_cc.isGrounded || afloat) _lastSafe = transform.position;
            if (FellOut(transform.position))
            {
                _cc.enabled = false; transform.position = _lastSafe + Vector3.up * 0.1f; _cc.enabled = true;
                _fall = 0; RideSpeed = 0;
            }
            var before = transform.position;
            if (_cc.enabled) _cc.Move((fwd * RideSpeed + Vector3.up * _fall) * dt); if (afloat && _fall < 0.01f) _fall = 0;
            var went = transform.position - before; went.y = 0;
            if (speed > 0.5f && went.magnitude < speed * dt * 0.35f) RideSpeed *= Mathf.Exp(-9f * dt);      // up against something
            _velocity = Vector3.zero;
            RideView(true);
            return true;
        }

        /// <summary>Wings: pedalling takes it forward, and up the more I look up; not pedalling, it glides and sinks gently,
        /// slower still just over the ground. It never drops: rolled off an edge the wings come out by themselves, and over
        /// water it keeps above it.</summary>
        void FlyStep(bool active, ref float want, ref float rate, float dt)
        {
            bool mine = active && !aiDriven, space = mine && Keyboard.current != null && Keyboard.current.spaceKey.isPressed;
            float gap = Riding.Gap;
            if (!Flying)
            {
                FlyPedalling = false;
                if (mine && SpacePressed || aiDriven && aiFly) { Flying = true; _flyV = 2.6f; Debug.Log($"[Ride] takes off at {transform.position}"); }
                else if (!_cc.isGrounded && _fall < -3.5f && gap > 0.8f) { Flying = true; _flyV = _fall; }
                else return;
            }
            bool go = aiDriven ? aiMove.z > 0.2f || aiClimb > 0.1f : mine && Controls.Held("forward");
            bool back = mine && Controls.Held("back");
            FlyPedalling = go || space;
            float up;
            if (aiDriven) up = aiClimb;
            else if (FlyPedalling) up = space ? 3.2f : Mathf.Clamp(0.55f - _pitch * 0.085f, -3.6f, 3.6f);
            else up = -1.15f - Mathf.Max(0, _pitch - 12f) * 0.04f;
            if (AutoOn) { up = _autoUp; FlyPedalling = true; }      // (the autopilot: it pedals on, as high or as level as it was going)
            up = Fly.Heights.Climb(transform.position.y, up);
            if (up < 0) up = Mathf.Max(up, -(0.45f + gap * 0.55f));                   // (it sets itself down softly)
            if (World.Water.Over(transform.position, out float surface, out _) && gap < 4f && Mathf.Abs(transform.position.y - gap - surface) < 0.3f) up = Mathf.Max(up, (0.7f - gap) * 2.5f);
            _flyV = Mathf.Lerp(_flyV, up, 1f - Mathf.Exp(-2.6f * dt));
            float top = 9.5f;
            if (aiDriven) { want = Mathf.Clamp(aiMove.z, 0, top); rate = want > RideSpeed ? 2.6f : 3.5f; }
            else if (AutoOn) { want = Mathf.Min(_autoSpeed, top); rate = 2.6f; }
            else if (back) { want = 0; rate = 4f; }
            else if (go) { want = top; rate = 2.6f; }
            else { want = Mathf.Min(RideSpeed, 4f); rate = 0.8f; }                     // (a glide keeps some of its way)
            if (_cc.isGrounded && _flyV <= 0.05f && !space) { Flying = FlyPedalling = false; aiFly = false; _flyV = 0; Debug.Log($"[Ride] lands at {transform.position}, {RideSpeed:0.0} m/s"); }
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
                if (Together.Park.ParkPiece.Ridden(h, out _, out _)) continue;   // a ramp: wheels go up it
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

        float _viewSlack = 115f;
        /// <summary>The view on a ride. Steering it, the view leads the handlebars by what a neck turns and no more (it goes
        /// where I look). Where my look steers nothing (carried on somebody's ride, or the autopilot flying it) the camera
        /// behind my head goes all the way round me, as it does round a seat; through my own eyes it is still a neck.
        /// When the ride is mine to steer again the camera is brought round to that, not thrown.</summary>
        void RideView(bool hold = false)
        {
            _eye = Mathf.Lerp(_eye, Riding.EyeAbove(eyeHeight, RideSeat), 1f - Mathf.Exp(-9f * Time.deltaTime));
            bool free = ThirdPerson && (Ride.Carried(RideSeat) || AutoOn && Flying);
            _viewSlack = free ? 180f : Mathf.MoveTowards(_viewSlack, 115f, 300f * Time.deltaTime);
            float turn = Mathf.DeltaAngle(_rideYaw, _yaw);
            if (_viewSlack < 180f) { turn = Mathf.Clamp(turn, -_viewSlack, _viewSlack); if (hold) _yaw = _rideYaw + turn; }
            PlaceHead(turn);
        }
    }
}
