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
            AboardAt = c.Walkable(c.transform.InverseTransformPoint(was), true);
            _abYaw = c.transform.eulerAngles.y;
            if (spot >= 0 && !c.Taken(spot)) TakeSpot(spot);
            _abEase = was - c.transform.TransformPoint(AboardAt);
            string help = c.Help(AtHelm); if (help != null && AboardSpot < 0) Craft.Tell(this, help);
            Debug.Log($"[Craft] aboard {c.key}{(AtHelm ? ", steering" : "")}");
            return true;
        }

        public void TakeSpot(int spot)
        {
            var s = Aboard.spots[spot];
            var was = Aboard.transform.TransformPoint(AboardAt) + _abEase;
            AboardSpot = spot; AboardAt = s.at;
            _abEase = was - Aboard.transform.TransformPoint(s.at);
            if (s.seat) _yaw = Aboard.transform.eulerAngles.y + s.yaw;
            string help = Aboard.Help(s.helm); if (help != null) Craft.Tell(this, help);
        }

        public void LeaveSpot()
        {
            if (AboardSpot < 0) return;
            var was = Aboard.transform.TransformPoint(AboardAt) + _abEase;
            Aboard.Want = Vector3.zero; Aboard.Lift = 0; Aboard.Keys = Vector2.zero; Aboard.Fast = false;
            AboardSpot = -1; AboardAt = Aboard.Walkable(AboardAt, true);
            _abEase = was - Aboard.transform.TransformPoint(AboardAt);
        }

        /// <summary>Off it, to the ground beside it. False (and why) if that can't be done just now.</summary>
        public bool Disembark(out string why)
        {
            why = null;
            if (Aboard == null) return true;
            why = Aboard.NotOff(); if (why != null) return false;
            var to = Aboard.Off(AboardAt, _yaw);
            if (to == null) { why = "There's nowhere to step off here."; return false; }
            LeaveSpot();
            Debug.Log($"[Craft] off {Aboard.key} at {to.Value}");
            Aboard = null; AboardSpeed = 0;
            transform.position = to.Value; _cc.enabled = true; _velocity = Vector3.zero; _fall = 0; _lastSafe = to.Value;
            return true;
        }

        void UseAboard()
        {
            // at the steering: let go of it. Else the place I look at; else off
            if (AboardSpot >= 0) { LeaveSpot(); Craft.Tell(this, Aboard.Help(false)); return; }
            int best = -1; float score = 0.8f;
            for (int i = 0; i < Aboard.spots.Count; i++)
            {
                if (Aboard.Taken(i)) continue;
                var to = Aboard.transform.TransformPoint(Aboard.spots[i].at) + Vector3.up * (Aboard.spots[i].seat ? 0.5f : 0.9f) - EyePoint;
                if (new Vector2(to.x, to.z).magnitude > 1.7f) continue;
                float s = Vector3.Dot(to.normalized, Quaternion.Euler(_pitch, _yaw, 0) * Vector3.forward);
                if (s > score) { score = s; best = i; }
            }
            if (best >= 0) { TakeSpot(best); return; }
            if (!Disembark(out var why)) Craft.Tell(this, why);
        }

        bool AboardStep(Vector3 wish, bool active)
        {
            if (Aboard == null) { if (!ReferenceEquals(Aboard, null)) Fallen(); return false; }
            if (!Aboard.gameObject.activeInHierarchy) { Fallen(); return false; }
            var c = Aboard; float dt = Time.deltaTime;
            float turn = c.transform.eulerAngles.y; _yaw += Mathf.DeltaAngle(_abYaw, turn); _abYaw = turn;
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
                _velocity = Vector3.Lerp(_velocity, Quaternion.Euler(0, _yaw, 0) * wish, 1f - Mathf.Exp(-12f * dt));
                var step = Quaternion.Inverse(Quaternion.Euler(0, turn, 0)) * _velocity * dt; step.y = 0;
                AboardAt = c.Walkable(before + step, true);
                speed = (AboardAt - before).magnitude / Mathf.Max(dt, 1e-4f);
            }
            AboardSpeed = Mathf.Lerp(AboardSpeed, speed, 1f - Mathf.Exp(-12f * dt));
            _abEase *= Mathf.Exp(-7f * dt);
            transform.position = c.transform.TransformPoint(AboardAt) + _abEase;
            float head = 0;
            if (AboardSeated)
            {
                float seat = turn + c.spots[AboardSpot].yaw;
                head = Mathf.Clamp(Mathf.DeltaAngle(seat, _yaw), -115f, 115f); _yaw = seat + head;
                transform.rotation = Quaternion.Euler(0, seat, 0);
            }
            else transform.rotation = Quaternion.Euler(0, _yaw, 0);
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
