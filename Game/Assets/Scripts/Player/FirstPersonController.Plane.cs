using Together.Fly;
using UnityEngine;

namespace Together.Player
{
    /// <summary>
    /// Flying on plane wings (her pick of 2026-12-21: "like a real plane"). They never beat. They carry me only while I
    /// am going fast enough through the air, so I get up by running and jumping, or by dropping from somewhere high.
    ///
    /// I fly where I look: the wings bank over and the bend follows from the bank, as it does for a plane. Forward is
    /// the engines, Run is full power, Back is the air brake; Jump pulls the nose up a little more and Swim down pushes
    /// it down. Going up costs speed and coming down gives it back. Too slow and the wings stall: the nose drops and I
    /// fall until the speed is back. Coming down gently puts me on my feet; coming down hard is a heap.
    ///
    /// A companion wearing them is flown steadily, as on any wings (it flies routes, and a route wants a hover): only
    /// the look of it is a plane's.
    /// </summary>
    public partial class FirstPersonController
    {
        /// <summary>For someone of the usual size (metres a second): below this the wings do not carry; what the engines
        /// hold level on Forward; and on Run.</summary>
        public const float PlaneStall = 7f, PlaneCruise = 14f, PlaneFast = 22f;
        // drag for each metre a second, squared (it gives a glide of about 1 in 7 at 10 m/s), and the engines' push
        const float PlaneDrag = 0.0136f, PlanePush = PlaneDrag * PlaneFast * PlaneFast, PlaneEasy = PlaneCruise * PlaneCruise / (PlaneFast * PlaneFast);

        /// <summary>How fast through the air, how far banked over (+ the right wing down), how steeply up, how much engine.</summary>
        public float PlaneSpeed { get; private set; }
        public float PlaneBank { get; private set; }
        public float PlaneClimb { get; private set; }
        public float Throttle { get; private set; }
        /// <summary>Too slow: the wings are not carrying me.</summary>
        public bool Stalled { get; private set; }
        /// <summary>How the last flight on them ended (for checking).</summary>
        public string LastPlaneLanding { get; private set; } = "";
        float _planeYaw, _stallTold;
        /// <summary>The speed below which they stall, for my size.</summary>
        public float PlaneStallNow => PlaneStall * Pace;

        /// <summary>The wings have just swung out: I go on as I was going.</summary>
        void PlaneStart()
        {
            PlaneSpeed = Mathf.Max(_wingV.magnitude, 0.5f);
            var flat = new Vector3(_wingV.x, 0, _wingV.z);
            _planeYaw = flat.magnitude > 1f ? Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg : transform.eulerAngles.y;
            PlaneClimb = Mathf.Asin(Mathf.Clamp(_wingV.y / PlaneSpeed, -1f, 1f)) * Mathf.Rad2Deg;
            PlaneBank = 0; Throttle = 0; Stalled = false;
        }

        /// <summary>A frame on plane wings.</summary>
        bool PlaneStep(bool keys, bool outside, float dt)
        {
            float s = Pace, vs = PlaneStall * s, kd = PlaneDrag / (s * s), gap = Worn.Gap, V = PlaneSpeed;
            float thr = aiDriven ? Mathf.Clamp01(aiMove.z / 8f) : AutoOn ? _autoThr : !keys ? 0f : Controls.Held("run") ? 1f : Controls.Held("forward") ? PlaneEasy : 0f;
            bool brake = keys && !AutoOn && Controls.Held("back");
            Throttle = Mathf.MoveTowards(Throttle, thr, dt * 1.6f);

            if (!Stalled && V < vs)
            {
                Stalled = true; Debug.Log($"[Plane] stalled at {V:0.0} m/s, {gap:0} m up");
                if (!aiDriven && Time.time > _stallTold) { _stallTold = Time.time + 8f; UI.Toasts.Say("coin", $"Stalled: too slow for the wings. Nose down and {Controls.Describe(Controls.Get("run")[0])} for power until the speed is back.", "wings"); }
            }
            else if (Stalled && V > vs * 1.25f) { Stalled = false; Debug.Log($"[Plane] flying again at {V:0.0} m/s, {gap:0} m up"); }
            float lift = Stalled ? 0.2f : Mathf.Min(3.2f, V * V / (vs * vs));      // (how many times my weight the wings can carry at this speed)

            // where I want to go: the way I look
            float wantBank = 0, wantClimb = -55f;
            if (!Stalled)
            {
                float x = keys && !AutoOn ? (Controls.Held("right") ? 1 : 0) - (Controls.Held("left") ? 1 : 0) : 0;
                wantBank = Mathf.Clamp(Mathf.DeltaAngle(_planeYaw, AutoOn ? _autoYaw : _yaw) * 1.8f + x * 40f, -62f, 62f);
                float tilt = aiDriven ? -Mathf.Clamp(aiClimb * 8f, -35f, 35f) : Mathf.Abs(_pitch) < 5f ? 0 : _pitch - Mathf.Sign(_pitch) * 5f;      // (looking about level keeps level)
                wantClimb = -tilt + (keys && Controls.Held("jump") ? 25f : 0f) - (keys && Controls.Held("dive") ? 25f : 0f);
                if (AutoOn) wantClimb = _autoClimb;      // (the autopilot: the heading, the climb and the engines as they were)
                wantClimb = Mathf.Clamp(wantClimb, -70f, 60f);
                // hands off and looking about level, they settle into a glide as a trimmed plane does: the nose eases down
                // to keep the speed. (Looking up is pulling the nose up, and that is how they are stalled.)
                if (Throttle < 0.05f && wantClimb < 10f && wantClimb > -9f) wantClimb = Mathf.Lerp(-9f, wantClimb, Mathf.InverseLerp(vs * 1.25f, vs * 1.5f, V));
                if (gap > WingCeiling - 15f) wantClimb = Mathf.Min(wantClimb, (WingCeiling - gap) * 2f);
            }
            PlaneBank += Mathf.Clamp((wantBank - PlaneBank) * 5f, -150f, 150f) * (Stalled ? 0.4f : 1f) * dt;
            float b = PlaneBank * Mathf.Deg2Rad, c = PlaneClimb * Mathf.Deg2Rad;

            // the bend comes from the lift leaning over; what is left of it upright holds the nose up
            float used = Mathf.Min(lift, 1f / Mathf.Max(0.3f, Mathf.Cos(b)));
            _planeYaw += 9.81f * used * Mathf.Sin(b) / Mathf.Max(V, 2f) * Mathf.Rad2Deg * dt;
            float canUp = (lift * Mathf.Cos(b) - Mathf.Cos(c)) * 9.81f / Mathf.Max(V, 2f) * Mathf.Rad2Deg;
            PlaneClimb = Mathf.Clamp(PlaneClimb + Mathf.Clamp((wantClimb - PlaneClimb) * 3.5f, -70f, Mathf.Min(70f, canUp)) * dt, -85f, 80f);
            c = PlaneClimb * Mathf.Deg2Rad;

            // speed: the engines, the air, and the hill I am going up or down
            float drag = kd * V * V * (1f + (brake ? 3.5f : 0f) + 0.5f * Mathf.Max(0f, used - 1f) + (Stalled ? 0.5f : 0f));
            V = Mathf.Max(0.5f, V + (Throttle * PlanePush - drag - 9.81f * Mathf.Sin(c)) * dt);
            _wingV = Quaternion.Euler(-PlaneClimb, _planeYaw, 0) * Vector3.forward * V;

            transform.rotation = Quaternion.Euler(0, _planeYaw, 0);
            float seen = Mathf.DeltaAngle(_planeYaw, _yaw);
            if (AutoOn && !ThirdPerson) { seen = Mathf.Clamp(seen, -115f, 115f); _yaw = _planeYaw + seen; }      // (the autopilot has the heading: through my own eyes I look round as far as a neck goes; the camera behind my head goes all the way)
            _eye = Mathf.Lerp(_eye, eyeHeight, 1f - Mathf.Exp(-9f * dt)); PlaceHead(seen);
            var before = transform.position; var touched = _cc.Move(_wingV * dt); var did = (transform.position - before) / Mathf.Max(dt, 1e-4f);
            _velocity = Vector3.zero; _fall = 0;
            if (FellOut(transform.position)) { _cc.enabled = false; transform.position = _lastSafe + Vector3.up * 0.1f; _cc.enabled = true; Fold(); return true; }
            if (!aiDriven) UI.Readout.Say((AutoOn ? "Autopilot     " : "") + $"{V * 3.6f:0} km/h     {gap:0} m up", Stalled ? "STALLED: nose down, power on" : V < vs * 1.2f ? $"slow: they stall under {vs * 3.6f:0} km/h" : brake ? "air brake" : Throttle > 0.9f ? "full power" : Throttle > 0.05f ? "engines on" : "gliding", Stalled || V < vs * 1.2f);

            bool ground = _cc.isGrounded || (touched & CollisionFlags.Below) != 0;
            float sink = -_wingV.y;
            if (ground)
            {
                bool gentle = sink < 4.5f * Mathf.Sqrt(Size) && Mathf.Abs(PlaneBank) < 40f;
                if (gentle && Throttle > 0.9f && V > vs * 1.15f && wantClimb > 0f) { PlaneClimb = Mathf.Max(PlaneClimb, 1f); PlaneSpeed = V; return true; }      // (full power and pulling up: off again)
                LastPlaneLanding = $"{(gentle ? "on my feet" : "hard")}: {V:0.0} m/s, sinking {sink:0.0}, banked {PlaneBank:0}{(Stalled ? ", stalled" : "")}";
                Debug.Log($"[Plane] down at {transform.position}, {LastPlaneLanding}"); _lastSafe = transform.position;
                Fold(); _groundAt = Time.time;
                if (!gentle) { Airborne = true; _lastFall = -Mathf.Max(sink, 11f * Mathf.Sqrt(Size)); }      // (the landing a fall that hard would be)
                return true;
            }
            // into something: what speed is left is what I still have, going the way I slid
            if (did.magnitude < V * 0.75f)
            {
                if (V - did.magnitude > 8f * s && did.magnitude < V * 0.4f) { LastPlaneLanding = $"flew into something at {V:0.0} m/s"; Debug.Log($"[Plane] {LastPlaneLanding} at {transform.position}"); _wingV = did; Fold(); return true; }
                V = Mathf.Lerp(V, Mathf.Max(did.magnitude, 0.5f), 1f - Mathf.Exp(-14f * dt));
                if (did.magnitude > 1f)
                {
                    var flat = new Vector3(did.x, 0, did.z);
                    if (flat.magnitude > 0.5f) _planeYaw = Mathf.MoveTowardsAngle(_planeYaw, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg, 240f * dt);
                    PlaneClimb = Mathf.MoveTowards(PlaneClimb, Mathf.Asin(Mathf.Clamp(did.y / did.magnitude, -1f, 1f)) * Mathf.Rad2Deg, 240f * dt);
                }
            }
            PlaneSpeed = V;
            return true;
        }
    }
}
