using UnityEngine;

namespace Together.Player
{
    /// <summary>
    /// Standing on my hands (asked for on 2026-12-21: "handstands requiring real balance... like handstand competition...
    /// masters walk on their hands"). The handstand key kicks me up; then the balance is mine to keep, with the mouse: I
    /// lean over forward or back and to the sides, by myself and more the further I have gone, and moving the mouse leans
    /// me back. The walking keys walk me on my hands, slowly, and that is harder to hold. The key again (or Use, or
    /// Jump) brings my feet down; too far over and I fall in a heap. How long I stayed up is told to everyone
    /// (Tricks/HandstandBoard), and when several are up together, who stayed up longest.
    /// </summary>
    public partial class FirstPersonController
    {
        /// <summary>Further over than this (degrees), forward or back, and to a side, and I fall.</summary>
        public const float HandOverPitch = 24f, HandOverRoll = 20f;
        const float HandKick = 0.55f, HandDownFor = 0.45f;
        /// <summary>Kicking up, up, or coming down.</summary>
        public bool Handstanding => _hand != 0;
        /// <summary>Up and balancing.</summary>
        public bool HandUp => _hand == 2;
        /// <summary>How far over: 0 on my feet, 1 upside down.</summary>
        public float HandWeight => _hand == 0 ? 0f : _hand == 2 ? 1f : Mathf.SmoothStep(0, 1, _handK);
        public float HandPitch { get; private set; }
        public float HandRoll { get; private set; }
        /// <summary>How long I have been up this time (seconds), how far I have walked on my hands, my longest since the game began, and how the last one ended.</summary>
        public float HandTime { get; private set; }
        public float HandWalked { get; private set; }
        public float HandBest { get; private set; }
        public string LastHand { get; private set; } = "";
        Moving.Spring _handSway, _handSide; Vector3 _handGo;      // (only seen: the legs go a touch too far as they arrive over my hands, and come back)
        int _hand; float _handK, _handFor, _handYaw, _handSeed, _handDrop;

        /// <summary>The handstand key: up, or down again.</summary>
        public void HandstandKey()
        {
            if (_hand == 2) { _hand = 3; _handK = 1f; return; }
            if (_hand != 0) return;
            if (Seated || OnRide || OnToy != null || Aboard != null || Swimming || Down || Airborne || Winging || Soaring || GettingUp || !_cc.isGrounded) return;
            var hands = Hands.Instance; if (!aiDriven && hands != null && hands.Held != null) { UI.Toasts.Say("coin", "Not with something in your hand: put it down first.", "handstand"); return; }
            _hand = 1; _handK = 0; _handFor = 0; HandPitch = HandRoll = 0; HandTime = HandWalked = 0; AiBalanceNew(); _handYaw = transform.eulerAngles.y; _handSeed = Random.value * 50f; _handDrop = -1f; _balance = Vector2.zero;
            _velocity = Vector3.zero; _handGo = Vector3.zero; _handSway.Set(0); _handSide.Set(0);
            Debug.Log("[Handstand] kicking up");
            if (!aiDriven && !scripted) UI.Toasts.Say("coin", $"Up on your hands. Balance with the mouse: move it against the lean. The walking keys walk you on your hands (harder). {Controls.Name("handstand")} again brings your feet down.", "handstand");
        }

        /// <summary>A frame of it. True: it has moved me.</summary>
        bool HandstandStep(bool active, Vector3 wish)
        {
            if (_hand == 0) return false;
            float dt = Time.deltaTime; bool keys = active && !aiDriven;
            if (Seated || OnRide || Aboard != null || Swimming || Down || Winging || Soaring) { _hand = 0; Tumble = Quaternion.identity; return false; }
            var face = Quaternion.Euler(0, _handYaw, 0); Vector3 go = Vector3.zero;
            if (_hand == 1) { _handK = Mathf.MoveTowards(_handK, 1f, dt / HandKick); if (_handK >= 1f) { _hand = 2; _handFor = 0; _handSway.Push(26f); Debug.Log("[Handstand] up"); } }
            else if (_hand == 3)
            {
                _handK = Mathf.MoveTowards(_handK, 0f, dt / HandDownFor); HandPitch = Mathf.Lerp(HandPitch, 0, 1f - Mathf.Exp(-8f * dt)); HandRoll = Mathf.Lerp(HandRoll, 0, 1f - Mathf.Exp(-8f * dt));
                if (_handK <= 0f) { HandEnded("came down on my feet"); Tumble = Quaternion.identity; _hand = 0; return false; }
            }
            else
            {
                if (keys && (Controls.Down("use") || Controls.Down("jump"))) { _hand = 3; _handK = 1f; }
                var m = _balance + testBalance * dt; _balance = Vector2.zero; if (aiDriven) m += AiBalance(HandPitch, HandRoll, dt);
                _handFor += dt; float live = Mathf.Clamp01(_handFor / 1.2f);      // (the first moment is easy)
                bool walking = wish.sqrMagnitude > 0.01f;
                float grow = (1.35f + (walking ? 0.9f : 0f)) * live, gust = (6.5f + (walking ? 6f : 0f)) * live, t = Time.time;
                float n1 = Mathf.PerlinNoise(t * 0.9f, _handSeed) * 2f - 1f, n2 = Mathf.PerlinNoise(_handSeed, t * 0.81f) * 2f - 1f;
                HandPitch += (grow * HandPitch + gust * n1) * dt + m.y * 0.5f;
                HandRoll += (grow * HandRoll + gust * n2) * dt + m.x * 0.5f;
                HandTime += dt;
                if (walking) go = face * wish.normalized * (0.75f * Pace);
                if (Mathf.Abs(HandPitch) > HandOverPitch || Mathf.Abs(HandRoll) > HandOverRoll)
                {
                    // over: I come down as I fell, turning that way
                    bool side = Mathf.Abs(HandRoll) / HandOverRoll > Mathf.Abs(HandPitch) / HandOverPitch;
                    HandEnded($"fell {(side ? (HandRoll > 0 ? "to the right" : "to the left") : HandPitch > 0 ? "forward" : "backward")}");
                    _hand = 0; _jumped = true; _boosting = false; Airborne = true; _airFor = 0.2f; _fall = 0.4f; _groundAt = -9f;
                    _spin = side ? new Vector3(0, 0, -Mathf.Sign(HandRoll) * 200f) : new Vector3(Mathf.Sign(HandPitch) * 200f, 0, 0);
                    _velocity = face * (side ? Vector3.right * Mathf.Sign(HandRoll) : Vector3.forward * Mathf.Sign(HandPitch)) * 1.2f;
                    HandPitch = HandRoll = 0;
                    return false;
                }
                if (!aiDriven)
                {
                    string lean = (HandRoll < -3f ? "leaning left  " : HandRoll > 3f ? "leaning right  " : "") + (HandPitch > 3f ? "leaning forward" : HandPitch < -3f ? "leaning back" : "");
                    UI.Readout.Say($"Handstand   {HandTime:0.0} s" + (HandWalked > 0.3f ? $"   walked {HandWalked:0.0} m" : "") + (HandBest > 0.05f ? $"   best {HandBest:0.0} s" : ""), lean, Mathf.Abs(HandPitch) > HandOverPitch * 0.6f || Mathf.Abs(HandRoll) > HandOverRoll * 0.6f);
                }
            }
            // over onto my hands, and leaning as I lean
            float w = Mathf.SmoothStep(0, 1, _handK);
            _handGo = Vector3.Lerp(_handGo, go, 1f - Mathf.Exp(-7f * dt)); go = _handGo; var along = Quaternion.Inverse(face) * go;
            // walking, the weight goes over from hand to hand, and the legs hang a little back from the way I go
            float walks = Mathf.Clamp01(go.magnitude / 0.6f); _handSway.To(-along.z * 3f, 1.1f, 0.55f, dt); _handSide.To(Mathf.Sin(HandWalked * 9f) * 2f * walks - along.x * 3f, 1.6f, 0.7f, dt);
            Tumble = Quaternion.AngleAxis((HandPitch + _handSway.x) * w, Vector3.right) * Quaternion.AngleAxis(-(HandRoll + _handSide.x) * w, Vector3.forward) * Quaternion.AngleAxis(180f * w, Vector3.right);
            transform.rotation = face;
            _eye = Mathf.Lerp(_eye, eyeHeight, 1f - Mathf.Exp(-9f * dt)); PlaceHead(Mathf.DeltaAngle(_handYaw, _yaw));
            _handDrop = _cc.isGrounded ? -1f : _handDrop - Gravity * dt;
            var before = transform.position; _cc.Move((go + Vector3.up * _handDrop) * dt);
            var did = transform.position - before; did.y = 0; if (_hand == 2) HandWalked += did.magnitude;
            if (_cc.isGrounded) _lastSafe = transform.position;
            if (_handDrop < -6f) { HandEnded("the floor went from under me"); _hand = 0; Airborne = true; _jumped = true; _fall = _handDrop; return false; }      // (walked off an edge)
            _velocity = Vector3.zero; _fall = 0;
            return true;
        }

        void HandEnded(string how)
        {
            LastHand = $"{how} after {HandTime:0.0} s{(HandWalked > 0.3f ? $", having walked {HandWalked:0.0} m on my hands" : "")}";
            HandBest = Mathf.Max(HandBest, HandTime);
            Debug.Log("[Handstand] " + LastHand);
        }
    }
}
