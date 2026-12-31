using Together.Fly;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Player
{
    /// <summary>Aboard something that carries people (a balloon, a tram, a boat): standing, walking about or sitting in
    /// it while it goes, and steering it from the place that steers.</summary>
    public partial class FirstPersonController
    {
        public Craft Aboard { get; private set; }
        /// <summary>Where I am in it, in its own space.</summary>
        public Vector3 AboardAt { get; private set; }
        /// <summary>Which of its places I have (-1: walking about).</summary>
        public int AboardSpot { get; private set; } = -1;
        public bool AtHelm => Aboard != null && AboardSpot >= 0 && Aboard.spots[AboardSpot].helm;
        public bool AboardSeated => Aboard != null && AboardSpot >= 0 && Aboard.spots[AboardSpot].seat;
        public float AboardSpeed { get; private set; }
        /// <summary>A companion's wishes at the steering: across the ground in the world, and up or down.</summary>
        [System.NonSerialized] public Vector3 aiHelm;
        [System.NonSerialized] public bool aiHelmFast;
        Vector3 _abEase; float _abYaw;

        public bool Board(Craft c, int spot)
        {
            if (c == null || Aboard != null || Seated || Down) return false;
            if (Riding != null) GetOff();
            StopTumbling(); StopSwim(); _climbT = 0;
            var was = transform.position;
            _cc.enabled = false;
            Aboard = c; AboardSpot = -1; _velocity = Vector3.zero; _fall = 0; aiHelm = Vector3.zero;
            AboardAt = c.Enter(c.ToLocal(was));
            _abYaw = c.TurnAt(AboardAt);
            if (spot >= 0 && !c.Taken(spot)) TakeSpot(spot);
            _abEase = was - c.ToWorld(AboardAt);
            string help = c.Help(AtHelm); if (help != null && AboardSpot < 0) Craft.Tell(this, help);
            Debug.Log($"[Craft] aboard {c.key}{(AtHelm ? ", steering" : "")}");
            return true;
        }

        public void TakeSpot(int spot)
        {
            var s = Aboard.spots[spot];
            var was = Aboard.ToWorld(AboardAt) + _abEase;
            AboardSpot = spot; AboardAt = s.at;
            _abEase = was - Aboard.ToWorld(s.at); _abYaw = Aboard.TurnAt(s.at);
            if (s.seat) _yaw = _abYaw + s.yaw; else if (Aboard is Together.Ships.Ship || Aboard is Together.Town.Round) _turnTo = _abYaw + s.yaw;      // (my body to the wheel, my view left alone)
            string help = Aboard.Help(s.helm); if (help != null) Craft.Tell(this, help);
        }

        public void LeaveSpot()
        {
            if (AboardSpot < 0) return;
            var was = Aboard.ToWorld(AboardAt) + _abEase;
            Aboard.Want = Vector3.zero; Aboard.Lift = 0; Aboard.Keys = Vector2.zero; Aboard.Fast = false;
            AboardSpot = -1; AboardAt = Aboard.Walkable(AboardAt, true);
            _abEase = was - Aboard.ToWorld(AboardAt);
        }

        /// <summary>Off it, to the ground beside it. False (and why) if that can't be done just now.</summary>
        public bool Disembark(out string why)
        {
            why = null;
            if (Aboard == null) return true;
            if (Aboard is World.SeaBell bell) { SlipOut(bell, 0, _yaw); return true; }
            why = Aboard.NotOff(); if (why != null) return false;
            var to = Aboard.Off(AboardAt, _yaw);
            if (to == null) { why = "There's nowhere to step off here."; return false; }
            LeaveSpot();
            Debug.Log($"[Craft] off {Aboard.key} at {to.Value}");
            Aboard = null; AboardSpeed = 0;
            transform.position = to.Value; _cc.enabled = true; _velocity = Vector3.zero; _fall = 0; _lastSafe = to.Value;
            return true;
        }

        /// <summary>Space, anywhere but at the controls: out over the side, whatever it is doing (going along, up in the
        /// air), with its speed and a hop, through the nearest way out.</summary>
        public bool JumpOut()
        {
            if (Aboard == null || AtHelm || !Aboard.Leapable) return false;
            var c = Aboard; var here = c.ToWorld(AboardAt) + _abEase;
            var to = c.Over(here, _yaw);
            LeaveSpot();
            Debug.Log($"[Craft] jumped out of {c.key} at {to}, going {c.Velocity.magnitude:0.0} m/s");
            Aboard = null; AboardSpeed = 0; _abEase = Vector3.zero;
            transform.position = to; _cc.enabled = true;
            var away = to - here; away.y = 0; away = away.sqrMagnitude > 1e-4f ? away.normalized : transform.forward;
            Leap(c.Velocity + away * 1.6f, Mathf.Max(c.Velocity.y, 0f) + JumpSpeed * 0.8f * Mathf.Sqrt(Size));
            return true;
        }

        /// <summary>Walked in by an open door: from here on I go with it, at the pace I came in.</summary>
        public void WalkAboard(Craft c, Vector3 local)
        {
            if (c == null || Aboard != null || Seated || Down || Riding != null) return;
            StopTumbling(); _climbT = 0; var was = transform.position; _cc.enabled = false; Aboard = c; AboardSpot = -1; _fall = 0; aiHelm = Vector3.zero; AboardAt = c.Walkable(local, true); _abYaw = c.TurnAt(AboardAt); _abEase = was - c.ToWorld(AboardAt);
            Debug.Log($"[Craft] walked aboard {c.key}");
        }

        /// <summary>Walked out by an open door, on at the same pace on whatever is outside it.</summary>
        void WalkOut()
        {
            var c = Aboard; var at = c.ToWorld(AboardAt) + _abEase; if (c.Ground(at + Vector3.up * 1.0f, 2.2f, out var g)) at.y = g.y + 0.03f; Debug.Log($"[Craft] walked out of {c.key} at {at}"); LeaveSpot(); Aboard = null; AboardSpeed = 0; _abEase = Vector3.zero; transform.position = at; _cc.enabled = true; _fall = 0; _lastSafe = at;
        }

        void UseAboard()
        {
            // at the steering: let go of it. Else the place I look at; else off
            if (AboardSpot < 0 && Together.Ships.ShipTreasure.ReadHeld(this)) return;      // (a treasure map in my hand)
            if (AboardSpot < 0 && !AtHelm && Together.Ships.ShipRooms.UseSeen(this)) return;      // (a pan, a stove: before the chair beside it)
            if (AboardSpot >= 0) { LeaveSpot(); Craft.Tell(this, Aboard.Help(false)); return; }
            if (Aboard.UseIn(this)) return;
            int best = -1; float score = 0.8f;
            for (int i = 0; i < Aboard.spots.Count; i++)
            {
                if (Aboard.Taken(i) || Aboard is Together.Ships.Ship) continue;      // (a ship has said already what is meant, by deck and room)
                var to = Aboard.ToWorld(Aboard.spots[i].at) + Vector3.up * (Aboard.spots[i].seat ? 0.5f : 0.9f) - EyePoint;
                if (new Vector2(to.x, to.z).magnitude > 1.7f) continue;
                float s = Vector3.Dot(to.normalized, Quaternion.Euler(_pitch, _yaw, 0) * Vector3.forward);
                if (s > score) { score = s; best = i; }
            }
            if (best >= 0) { TakeSpot(best); return; }
            // (something that hangs or stands in it and has a use of its own: a red cap in the Bell)
            if (LookingToUse(out var seen) && seen.collider.transform.IsChildOf(Aboard.transform) && seen.collider.GetComponentInParent<IUsable>() is IUsable own && !(own is Craft)) { _meant = seen; try { own.Use(this); } finally { _meant = null; } return; }
            if (!Disembark(out var why)) Craft.Tell(this, why);
        }

        bool AboardStep(Vector3 wish, bool active)
        {
            if (Aboard == null) { if (!ReferenceEquals(Aboard, null)) Fallen(); return false; }
            if (!Aboard.gameObject.activeInHierarchy) { Fallen(); return false; }
            if (active && !aiDriven && !AtHelm && !Together.Fly.Drone.Steering && Controls.Down("jump") && JumpOut()) return false;
            var c = Aboard; float dt = Time.deltaTime;
            if (c is World.SeaBell bell && active && !aiDriven && !Together.Fly.Drone.Steering && LeavesBell(bell, wish)) return SlipStep();
            float turn = c.TurnAt(AboardAt), round = Mathf.DeltaAngle(_abYaw, turn); _yaw += round; _bodyYaw += round; if (_turnTo.HasValue) _turnTo += round; _abYaw = turn;      // (what carries me takes my view and my body round with it)
            float speed = 0;
            if (AtHelm)
            {
                if (aiDriven) { c.Want = new Vector3(aiHelm.x, 0, aiHelm.z); c.Lift = aiHelm.y; c.Fast = aiHelmFast; c.Keys = new Vector2(0, c is Together.Town.Round ? Vector3.Dot(c.Want, c.transform.forward) : c.Want.magnitude); }
                else
                {
                    float H(string id) => active && Controls.Held(id) ? 1f : 0f;
                    var k = new Vector2(H("right") - H("left"), H("forward") - H("back"));
                    if (Together.Fly.Drone.Steering) k = Vector2.zero;
                    c.Keys = k; c.Want = Quaternion.Euler(0, _yaw, 0) * Vector3.ClampMagnitude(new Vector3(k.x, 0, k.y), 1f);
                    c.Lift = Together.Fly.Drone.Steering ? 0 : H("jump") - H("dive"); c.Fast = H("run") > 0;
                }
                AboardAt = c.spots[AboardSpot].at;
            }
            else if (AboardSpot >= 0) AboardAt = c.spots[AboardSpot].at;
            else
            {
                var before = AboardAt;
                _velocity = Vector3.Lerp(_velocity, Quaternion.Euler(0, MoveYaw, 0) * wish, 1f - Mathf.Exp(-12f * dt));
                var step = Quaternion.Inverse(Quaternion.Euler(0, turn, 0)) * _velocity * dt; step.y = 0;
                AboardAt = c.Walkable(before + step, true);
                if (c.WalkedOut(AboardAt)) { WalkOut(); return false; }
                speed = (AboardAt - before).magnitude / Mathf.Max(dt, 1e-4f);
            }
            AboardSpeed = Mathf.Lerp(AboardSpeed, speed, 1f - Mathf.Exp(-12f * dt));
            _abEase *= Mathf.Max(Mathf.Exp(-7f * dt), 1f - 9f * dt / Mathf.Max(0.01f, _abEase.magnitude));      // (into the Bell from above it is a fall of ten meters, not a jump of the picture)
            transform.position = c.ToWorld(AboardAt) + _abEase;
            float head = 0;
            if (AboardSeated)
            {
                float seat = turn + c.spots[AboardSpot].yaw;
                head = Mathf.Clamp(Mathf.DeltaAngle(seat, _yaw), -115f, 115f); _yaw = seat + head;
                transform.rotation = Quaternion.Euler(0, seat, 0);
            }
            else head = FaceBody(wish, active);      // (as on the ground)
            _eye = Mathf.Lerp(_eye, AboardSeated ? seatedEyeHeight : eyeHeight, 1f - Mathf.Exp(-9f * dt));
            PlaceHead(head);
            return true;
        }

        // what I was in is gone
        void Fallen()
        {
            Aboard = null; AboardSpot = -1; AboardSpeed = 0;
            _cc.enabled = true; _fall = 0;
        }
    }
}
