using Together.Tricks;
using UnityEngine;

namespace Together.Player
{
    /// <summary>
    /// On a pogo stick or a unicycle (her asks of 2026-12-21).
    ///
    /// The pogo stick bounces by itself, a little. A press of Jump timed to the landing sends it higher, and one right
    /// on the landing higher still; with no press it settles again; Swim down calms it at once. In the air it is a jump
    /// like any other, only higher: hold Jump and the mouse turns me over, and I must come down near enough upright or
    /// I am off it and in a heap. Indoors too: the head meets the ceiling.
    ///
    /// The unicycle has to be balanced, with the mouse: it leans forward and back and to the sides, by itself and more
    /// the further it has gone, and moving the mouse leans me back the other way. Forward pedals, and pedalling brings
    /// the wheel under me (so I lean forward first, then pedal). Left and Right twist it round, which also brings the
    /// wheel under a lean to that side. Rolling steadies it. Too far over and I am off. The look key gives the mouse
    /// back to the view for as long as it is held (and nobody is balancing meanwhile).
    /// </summary>
    public partial class FirstPersonController
    {
        /// <summary>The toy I am on.</summary>
        public Toy OnToy { get; private set; }
        public bool OnPogo => OnToy != null && OnToy.kind != null && OnToy.kind.pogo;
        public bool OnUni => OnToy != null && OnToy.kind != null && OnToy.kind.uni;
        /// <summary>What everyone is told of it: the pogo's spring squeezed (0 to 1); the unicycle's lean forward and to the right (degrees).</summary>
        public float ToyA { get; private set; }
        public float ToyB { get; private set; }
        /// <summary>What I am doing that others must be told of (Toy's codes), and on which toy.</summary>
        public byte TrickCode => OnToy != null && OnToy.kind != null ? OnToy.kind.code : Handstanding ? Toy.Handstand : (byte)0;
        public string TrickKey => OnToy != null && OnToy.placed != null ? OnToy.placed.key : "";
        /// <summary>How much higher the toy holds my body than my own feet would (metres): the camera and my height go up by it.</summary>
        float ToyLift => OnToy == null ? 0f : OnPogo ? (Toy.PogoPeg - PogoSquash * Toy.PogoTravel) * OnToy.Scale : (Toy.SaddleUp + 0.12f - 0.88f) * OnToy.Scale;
        /// <summary>The mouse is balancing me, not turning the view.</summary>
        bool Balancing => (OnUni || HandUp) && !Controls.Held("look");
        Vector2 _balance;
        /// <summary>For checking: a push on the balance as the mouse would give it (degrees of view a second).</summary>
        [System.NonSerialized] public Vector2 testBalance;
        float _toyTall; bool _toyCc; float _toyH0; Vector3 _toyC0;

        // ------------------------------------------------------------------ a companion's own balance and timing
        /// <summary>A companion on the pogo stick: the bounce she is trying for (0 to 6); -1, whatever comes.</summary>
        [System.NonSerialized] public int aiPogo = -1;
        float _aiSeenP, _aiSeenR, _aiLapseAt = -1f, _aiLapseFor = 0.4f; bool _aiHold;
        void AiBalanceNew() { _aiSeenP = _aiSeenR = 0; _aiLapseAt = -1f; _aiLapseFor = 0.4f; }
        /// <summary>What a companion does about a lean, in place of a mouse: she feels it a moment late and pushes against
        /// it, and every so often her mind is elsewhere for a moment. Good at it, not perfect: a long lapse puts her on
        /// the floor, as it would anyone.</summary>
        Vector2 AiBalance(float pitch, float roll, float dt)
        {
            float k = 1f - Mathf.Exp(-dt / 0.14f), now = Time.time;
            _aiSeenP = Mathf.Lerp(_aiSeenP, pitch, k); _aiSeenR = Mathf.Lerp(_aiSeenR, roll, k);
            if (_aiLapseAt < 0f) _aiLapseAt = now + Random.Range(6f, 20f);
            if (now > _aiLapseAt + _aiLapseFor) { _aiLapseAt = now + Random.Range(6f, 20f); float u = Random.value; _aiLapseFor = Mathf.Lerp(0.25f, 1.5f, u * u); }
            if (now > _aiLapseAt) return Vector2.zero;
            return new Vector2(-_aiSeenR, -_aiSeenP) * (5.5f * 2f * dt);
        }

        public void ToyOn(Toy t)
        {
            if (t == null || t.kind == null || t == OnToy || t.Taken) return;
            if (Seated || OnRide || Aboard != null || Swimming || Down || Winging || Soaring || Handstanding || Airborne) return;
            if (OnToy != null) ToyOff();
            OnToy = t; t.Took(this); ToyA = ToyB = 0; _balance = Vector2.zero; AiBalanceNew();
            if (t.kind.pogo) { PogoLevel = 0; _pogoDown = -1f; PogoSquash = 0; PogoBounces = 0; PogoBest = 0; _pogoTop = transform.position.y; LastPogo = ""; }
            else { _uniV = 0; UniPitch = UniRoll = 0; _uniFor = 0; UniTime = UniFar = 0; _uniYaw = transform.eulerAngles.y; _uniDrop = -1f; _uniSeed = Random.value * 50f; }
            Debug.Log($"[Toy] on the {t.kind.name}");
            if (!aiDriven && !scripted)
                UI.Toasts.Say("coin", t.kind.pogo
                    ? $"On the pogo stick. It bounces by itself: press {Controls.Name("jump")} just as it lands to go higher (right on the landing: higher still). Miss and it settles. Hold {Controls.Name("jump")} in the air and the mouse flips you: land upright or you're off. {Controls.Name("dive")} calms it. {Controls.Name("use")} gets off."
                    : $"On the unicycle. Balance with the mouse: move it against the lean. {Controls.Name("forward")} pedals (lean forward a little first), {Controls.Name("left")} and {Controls.Name("right")} twist it round. Rolling is steadier than standing still. {Controls.Name("jump")} hops it. Hold {Controls.Name("look")} to look about. {Controls.Name("use")} gets off.", "toy");
        }

        /// <summary>Off it: beside me, or (fell) lying where I came off.</summary>
        public void ToyOff(bool fell = false)
        {
            if (OnToy == null) return;
            if (_sk) { SkateLeave(); _cc.enabled = true; }      // (off it in the air over a ramp: my own body again)
            var t = OnToy; OnToy = null; ToyA = ToyB = 0; PogoSquash = 0; ToyBody(0);
            if (t.placed != null) t.PutDown(this, fell);
            Debug.Log($"[Toy] off the {(t.kind != null ? t.kind.name : "toy")}{(fell ? " (fell)" : "")}");
        }
        /// <summary>It went away while I was on it (the house changed, the game is closing).</summary>
        public void ToyGone() { if (OnToy == null) return; if (_sk) { SkateLeave(); _cc.enabled = true; } OnToy = null; ToyA = ToyB = 0; PogoSquash = 0; ToyBody(0); }

        /// <summary>My body for bumping into things is taller by what the toy lifts me: the head meets the ceiling where it is.</summary>
        void ToyBody(float lift)
        {
            if (_cc == null || Mathf.Abs(lift - _toyTall) < 0.005f) return;
            float s = Mathf.Max(transform.lossyScale.y, 0.01f);
            if (!_toyCc) { if (lift <= 0f) return; _toyCc = true; _toyH0 = _cc.height; _toyC0 = _cc.center; }
            if (Swimming) return;
            _toyTall = lift;
            if (lift <= 0f) { _cc.height = _toyH0; _cc.center = _toyC0; _toyCc = false; _toyTall = 0; return; }
            _cc.height = _toyH0 + lift / s; _cc.center = _toyC0 + Vector3.up * (lift / s / 2f);
        }

        /// <summary>Every frame, before anything moves me: whatever ends being on a toy ends it.</summary>
        void ToyStep()
        {
            if (OnToy == null) return;
            if (!OnToy.gameObject.activeInHierarchy || OnToy.kind == null) { ToyGone(); return; }
            if (Seated || OnRide || Aboard != null || Swimming || Winging || Soaring) { ToyOff(); return; }
            if (Down) { ToyOff(true); return; }
            ToyBody(OnPogo ? Toy.PogoPeg * OnToy.Scale : ToyLift);
        }

        // ------------------------------------------------------------------ the pogo stick

        /// <summary>How long the spring is on the ground each bounce (seconds), and how high each level of bounce goes (metres).</summary>
        public const float PogoContact = 0.2f;
        public static readonly float[] PogoHeights = { 0.3f, 0.7f, 1.2f, 1.8f, 2.5f, 3.2f, 4.0f };
        public int PogoLevel { get; private set; }
        public float PogoSquash { get; private set; }
        public int PogoBounces { get; private set; }
        /// <summary>The highest my feet have been over where the bounce began (metres), and what the last landing was judged.</summary>
        public float PogoBest { get; private set; }
        public string LastPogo { get; private set; } = "";
        float _pogoDown = -1f, _pogoHit, _pogoPressAt = -9f, _pogoTop, _pogoSaid;

        /// <summary>The walking keys on a pogo stick: hops, not strides.</summary>
        Vector3 PogoWish(Vector3 wish) => Vector3.ClampMagnitude(wish, (Controls.Held("run") ? 5f : 3.4f) * Pace);

        /// <summary>The stick is on the ground: the spring takes me up and throws me again. Called from JumpStep in place of standing.</summary>
        void PogoGround(float dt)
        {
            if (_pogoDown < 0f || Airborne)
            {
                if (Airborne)
                {
                    float tilt = Vector3.Angle(Vector3.up, Tumble * Vector3.up);
                    if (tilt >= OnFeet || _spin.magnitude >= 720f) { LastPogo = $"came down {tilt:0} degrees over: off it"; ToyOff(true); Land(-_lastFall); _fall = -1f; _lastFall = 0; return; }
                    string trick = Trick(out _); if (trick != null) { _pogoSaid = Time.time + 2.5f; LastPogo = "a " + trick + "!"; }
                    PogoBest = Mathf.Max(PogoBest, _pogoTop - transform.position.y);
                    Airborne = _jumped = _boosting = false; _spin = _turned = Vector3.zero; Tuck = 0; _airFor = 0;      // (Straighten brings the last few degrees upright)
                    if (_stepOffset >= 0) { _cc.stepOffset = _stepOffset; _stepOffset = -1f; }
                    if (!aiDriven && !Together.Net.NetGame.Headless && !Application.isBatchMode) Together.Games.Sounds.Play("tock", transform.position, 0.25f + PogoLevel * 0.05f, 0.7f);
                }
                _pogoDown = 0; _pogoHit = Time.time;
                if (aiDriven)      // (a companion's press: mostly in time, often right on it, now and then missed)
                {
                    _aiHold = aiPogo >= 0 && PogoLevel == aiPogo;
                    // (one short of it she presses a touch late on purpose, for one more and not two)
                    if (aiPogo >= 0 && PogoLevel < aiPogo && Random.value > 0.12f) _pogoPressAt = _pogoHit + (PogoLevel == aiPogo - 1 ? Random.Range(0.1f, 0.19f) : Random.Range(-0.15f, 0.2f));
                }
            }
            _pogoDown += dt; PogoSquash = Mathf.Sin(Mathf.PI * Mathf.Clamp01(_pogoDown / PogoContact)) * Mathf.Lerp(0.45f, 1f, PogoLevel / 6f);
            _fall = -1f; _lastFall = 0;
            if (_pogoDown < PogoContact) return;

            // away again: higher for a press of Jump timed to the landing
            float off = _pogoPressAt - _pogoHit; bool calm = !aiDriven && Controls.Held("dive");
            string how;
            if (calm) { PogoLevel = 0; how = "calmed"; }
            else if (off > -0.07f && off < 0.09f) { PogoLevel += 2; how = "right on it"; }
            else if (off > -0.22f && off <= PogoContact) { PogoLevel += 1; how = "in time"; }
            else if (_spaceHeld || aiDriven && _aiHold) how = "held";
            else { PogoLevel -= 1; how = "no press"; }
            PogoLevel = Mathf.Clamp(PogoLevel, 0, PogoHeights.Length - 1);
            if (Time.time > _pogoSaid) LastPogo = how;
            _fall = Mathf.Sqrt(2f * Gravity * PogoHeights[PogoLevel] * Size);
            _jumped = true; _boosting = false; Airborne = true; _airFor = 0; _groundAt = -9f; _pogoDown = -1f; PogoSquash = 0; PogoBounces++; _pogoTop = transform.position.y;
            if (_stepOffset < 0) { _stepOffset = _cc.stepOffset; _cc.stepOffset = 0.03f; }
        }

        /// <summary>Each frame on the pogo stick (after it has moved): what everyone is told, and the line at the top of the screen.</summary>
        void PogoTold()
        {
            ToyA = PogoSquash; ToyB = 0;
            if (Airborne) _pogoTop = Mathf.Max(_pogoTop, transform.position.y);
            if (!aiDriven) UI.Readout.Say($"Pogo   bounce {PogoLevel + 1} of {PogoHeights.Length}   {PogoHeights[PogoLevel]:0.0} m", LastPogo);
        }

        // ------------------------------------------------------------------ the unicycle

        /// <summary>Leaning further than this (degrees), forward or back, and to a side, and I am off.</summary>
        public const float UniOverPitch = 30f, UniOverRoll = 26f;
        public float UniPitch { get; private set; }
        public float UniRoll { get; private set; }
        public float UniSpeed => _uniV;
        /// <summary>How long I have been up on it this time (seconds), how far I have gone (metres), and how the last go ended.</summary>
        public float UniTime { get; private set; }
        public float UniFar { get; private set; }
        public string LastUni { get; private set; } = "";
        float _uniV, _uniFor, _uniYaw, _uniDrop, _uniSeed;

        /// <summary>For checking: pedal as a person holding Forward does, to this speed (a companion keeps to a walking pace).</summary>
        [System.NonSerialized] public float uniWantForTest = -1f;

        /// <summary>A frame on the unicycle. True: it has moved me.</summary>
        bool UniStep(bool active)
        {
            if (!OnUni) return false;
            float dt = Time.deltaTime; bool keys = active && !aiDriven;
            float fwd = keys ? (Controls.Held("forward") ? 1 : 0) - (Controls.Held("back") ? 1 : 0) : 0, twist = keys ? (Controls.Held("right") ? 1 : 0) - (Controls.Held("left") ? 1 : 0) : 0;
            var m = _balance + testBalance * dt; _balance = Vector2.zero; if (aiDriven) m += AiBalance(UniPitch, UniRoll, dt);
            _uniFor += dt; float live = Mathf.Clamp01((_uniFor - 0.6f) / 2.2f);      // (the first moments are easy: time to find it)

            // the wheel: pedalled forward, or back a little; left alone it runs down
            float top = (keys && Controls.Held("run") ? 6.2f : 4.2f) * Pace, want = fwd > 0 ? top : fwd < 0 ? -1.8f * Pace : 0f;
            if (aiDriven)      // (a companion: she pedals where she is walking to, twists round to face it, and slows to turn far)
            {
                float off = Mathf.DeltaAngle(_uniYaw, _yaw);
                twist = Mathf.Clamp(off / 30f, -0.7f, 0.7f); fwd = 1;
                want = aiMove.z > 0.2f ? Mathf.Min(aiMove.z, 2.6f * Pace) * Mathf.Clamp01(1.15f - Mathf.Abs(off) / 40f) : 0f;
            }
            if (uniWantForTest >= 0f) { fwd = 1; want = uniWantForTest; }
            float acc = fwd != 0 ? Mathf.Clamp((want - _uniV) * 3f, -3.5f, 3.5f) : -_uniV * 0.5f;
            _uniV += acc * dt;
            // the lean: it grows by itself, the faster the further over; little gusts push it; rolling steadies it
            float steady = 1f / (1f + Mathf.Abs(_uniV) * 0.3f), grow = 1.25f * steady * live, gust = 6f * steady * live, t = Time.time;
            float n1 = Mathf.PerlinNoise(t * 0.83f, _uniSeed) * 2f - 1f, n2 = Mathf.PerlinNoise(_uniSeed, t * 0.77f) * 2f - 1f;
            // pedalling brings the wheel under a forward lean; twisting brings it under a lean to that side; a lean while rolling
            // turns me that way, and the bend stands me up again
            UniPitch += (grow * UniPitch + gust * n1 - acc * 1.5f) * dt + m.y * 0.5f;
            UniRoll += (grow * UniRoll + gust * n2 - twist * (14f + Mathf.Abs(_uniV) * 6f) - UniRoll * Mathf.Abs(_uniV) * 0.35f) * dt + m.x * 0.5f;
            float turn = (twist * Mathf.Lerp(150f, 90f, Mathf.Clamp01(Mathf.Abs(_uniV) / 4f)) + UniRoll * _uniV * 2.2f) * dt;
            _uniYaw += turn; if (!aiDriven) _yaw += turn;      // (the view goes round with me)
            ToyA = UniPitch; ToyB = UniRoll;
            if (Mathf.Abs(UniPitch) > UniOverPitch || Mathf.Abs(UniRoll) > UniOverRoll) { UniFall(); return true; }

            transform.rotation = Quaternion.Euler(0, _uniYaw, 0);
            _eye = Mathf.Lerp(_eye, eyeHeight, 1f - Mathf.Exp(-9f * dt)); PlaceHead(Mathf.DeltaAngle(_uniYaw, _yaw));
            if (!ThirdPerson && head != null) head.localRotation = head.localRotation * Quaternion.Euler(UniPitch * 0.5f, 0, -UniRoll * 0.8f);      // (through my own eyes, the lean is how the world tilts)
            var before = transform.position; Vector3 did;
            if (SkateStep(active, acc, turn))      // on a ramp, in the air off one, on a rail (FirstPersonController.Skate.cs)
            {
                if (!OnUni) return true;      // (a fall)
                did = transform.position - before; did.y = 0; _uniDrop = -1f;
            }
            else
            {
                _uniDrop = _cc.isGrounded ? -1f : _uniDrop - Gravity * dt;
                _cc.Move((Quaternion.Euler(0, _uniYaw, 0) * Vector3.forward * _uniV + Vector3.up * _uniDrop) * dt);
                did = transform.position - before; did.y = 0;
                if (did.magnitude < Mathf.Abs(_uniV) * dt * 0.5f) _uniV = Mathf.Lerp(_uniV, 0, 1f - Mathf.Exp(-10f * dt));      // up against something
                if (_cc.isGrounded) _lastSafe = transform.position;
            }
            _velocity = Vector3.zero; _fall = 0;
            if (live >= 1f) { UniTime += dt; UniFar += did.magnitude; }
            if (!aiDriven)
            {
                string lean = (UniRoll < -4f ? "leaning left  " : UniRoll > 4f ? "leaning right  " : "") + (UniPitch > 4f ? "leaning forward" : UniPitch < -4f ? "leaning back" : "");
                UI.Readout.Say($"Unicycle   {UniTime:0.0} s   {UniFar:0} m", live < 1f ? "finding your balance..." : lean, Mathf.Abs(UniPitch) > UniOverPitch * 0.6f || Mathf.Abs(UniRoll) > UniOverRoll * 0.6f);
            }
            return true;
        }

        /// <summary>Too far over: off it, the way I was leaning. Slowly, that is a stumble onto my feet; at speed, a heap.</summary>
        void UniFall()
        {
            bool side = Mathf.Abs(UniRoll) / UniOverRoll > Mathf.Abs(UniPitch) / UniOverPitch; float v = _uniV;
            var face = Quaternion.Euler(0, _uniYaw, 0); var way = side ? face * Vector3.right * Mathf.Sign(UniRoll) : face * Vector3.forward * Mathf.Sign(UniPitch);
            LastUni = $"fell {(side ? (UniRoll > 0 ? "to the right" : "to the left") : UniPitch > 0 ? "forward" : "backward")} after {UniTime:0.0} s and {UniFar:0} m, going {v:0.0} m/s";
            Debug.Log("[Toy] unicycle: " + LastUni);
            if (!aiDriven && !scripted) UI.Toasts.Say("coin", $"Off the unicycle: {UniTime:0.0} seconds, {UniFar:0} meters.", "toy");
            ToyOff(true);
            Leap(face * Vector3.forward * v + way * 1.3f, 1.5f);
            float rate = 60f + Mathf.Abs(v) * 70f;
            _spin = side ? new Vector3(0, 0, -Mathf.Sign(UniRoll) * rate) : new Vector3(Mathf.Sign(UniPitch) * rate, 0, 0);
            UniPitch = UniRoll = 0; _uniV = 0;
        }
    }
}
