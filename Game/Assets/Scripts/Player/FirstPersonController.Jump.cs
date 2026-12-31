using Together.Net;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Player
{
    /// <summary>
    /// Jumping, and whatever you make of it. Space jumps (held a little longer, a little higher). Keep it held in the air and
    /// the mouse turns you over: forwards, backwards, sideways; stepping left or right twists you. Held, you are tucked
    /// up and turn faster; let go and you stretch out and turn slower. Nothing evens you out: come down near enough to
    /// your feet and you stay up, otherwise you go limp, land in a heap, and get back up.
    /// </summary>
    public partial class FirstPersonController
    {
        const float JumpSpeed0 = 3.45f, Gravity0 = 9.81f;
        static float JumpSpeed => JumpSpeed0 * ConsoleJump; static float Gravity => Gravity0 * ConsoleGravity;      // (the console's gravity and jump.height)
        /// <summary>Landing within this many degrees of upright is landing on your feet.</summary>
        const float OnFeet = 40f;

        /// <summary>Off the ground in a jump or a real drop (not just going down a step).</summary>
        public bool Airborne { get; private set; }
        /// <summary>How I am turned from upright, in my own space.</summary>
        public Quaternion Tumble { get; private set; } = Quaternion.identity;
        public float Tuck { get; private set; }
        /// <summary>In a heap on the floor, or still getting up from it.</summary>
        public bool Down { get; private set; }
        public bool GettingUp => _upFor > 0f;
        /// <summary>Degrees a second, about my own right, up and forward.</summary>
        public Vector3 Spin => _spin;
        /// <summary>The last landing, in a few words (tests read it).</summary>
        public string LastLanding { get; private set; } = "";

        Vector3 _spin, _turned;
        float _airFor, _jumpAsked = -9f, _groundAt, _downFor, _stillFor, _upFor, _stepOffset = -1f;
        bool _jumped, _spaceHeld, _boosting;
        // a scripted go (tests, companions): how long Space stays held, and the mouse meanwhile
        float _scriptHold; Vector2 _scriptMouse;

        /// <summary>Jumps as if Space were pressed (the emote, companions, tests). hold: kept down this long, the mouse
        /// moving this much a second.</summary>
        public void JumpNow(float hold = 0.12f, Vector2 mouse = default)
        {
            if (Seated || OnRide || Down || Swimming) return;
            _jumpAsked = Time.time;
            _scriptHold = hold; _scriptMouse = mouse;
        }

        float _rollAt = -1f; const float RollFor = 0.82f;
        /// <summary>A jump head over heels, judged to come round to the feet again: a dive over something (companions).</summary>
        public void DiveNow() { JumpNow(0.28f); _rollAt = 0f; }

        /// <summary>A quick step (into a kick), this far along the ground.</summary>
        public void StepIn(Vector3 by) { if (!Airborne && !Down && !Seated && !OnRide) _velocity += Vector3.ClampMagnitude(new Vector3(by.x, 0, by.z), 0.8f) * 12f; }

        void StopTumbling()
        {
            Airborne = _jumped = _boosting = false; _rollAt = -1f;
            Tumble = Quaternion.identity; _spin = _turned = Vector3.zero; Tuck = 0; _airFor = 0;
            if (_stepOffset >= 0) { _cc.stepOffset = _stepOffset; _stepOffset = -1f; }
        }

        /// <summary>Space, and the mouse while it is held in the air. Takes the look away from the view when it is turning me.</summary>
        void JumpKeys(bool active, ref Vector2 look, Vector2 mouse)
        {
            if (active && !Seated && !OnRide && !Down && Controls.Down("jump")) { _jumpAsked = Time.time; if (OnPogo) _pogoPressAt = Time.time; }
            bool held = active && Controls.Held("jump");
            if (_scriptHold > 0f) { _scriptHold -= Time.deltaTime; held = true; mouse = _scriptMouse * Time.deltaTime; }
            _spaceHeld = held;
            if (!Airborne || !held || _airFor < 0.04f) return;
            look = Vector2.zero;
            // a shove of the mouse is a shove of the body: it goes on turning by itself
            _spin.x += mouse.y * 1.15f;
            _spin.z -= mouse.x * 1.15f;
            if (active) _spin.y += ((Controls.Held("right") ? 1 : 0) - (Controls.Held("left") ? 1 : 0)) * 900f * Time.deltaTime;
            _spin = Vector3.ClampMagnitude(_spin, 900f);
        }

        /// <summary>The up and down of it: called just before the controller is moved.</summary>
        void JumpStep()
        {
            float dt = Time.deltaTime;
            bool ground = _cc.isGrounded && _fall <= 0f;
            if (ground) _groundAt = Time.time;
            if (Time.time - _jumpAsked < Mathf.Max(0.14f, dt * 1.5f) && Time.time - _groundAt < 0.1f && !Down && _upFor <= 0f && !OnPogo && !Handstanding)
            {
                _jumpAsked = -9f; _groundAt = -9f;
                _fall = JumpSpeed * Bounce() * Mathf.Sqrt(Size) * WearJump;      /* Together.Wear.Wearables: springheel boots */      // (as many times as high as I am big)
                _jumped = _boosting = true; ground = false;
                Airborne = true; _airFor = 0;
                if (_stepOffset < 0) { _stepOffset = _cc.stepOffset; _cc.stepOffset = 0.03f; }
                NetGame.Instance?.Leapt();
            }
            if (ground)
            {
                if (OnPogo) { PogoGround(dt); return; }      // (the spring takes the landing, and throws me again)
                if (Airborne)
                {
                    float hit = -_lastFall; bool soft = hit > 2.6f && OnCloud(); Land(soft ? 2f : hit);
                    if (soft && !Down)
                    {
                        _fall = Mathf.Min(9f, hit * 0.7f); _lastFall = 0; _jumped = true; _boosting = false; Airborne = true; _airFor = 0; if (_stepOffset < 0) { _stepOffset = _cc.stepOffset; _cc.stepOffset = 0.03f; }
                        Together.Games.Sounds.Play("rustle", transform.position, 0.22f, 0.65f); NetGame.Instance?.Leapt(); return;
                    }
                }
                _fall = -1f;
                _lastFall = 0;
                return;
            }
            if (!_spaceHeld || _airFor > 0.2f || _fall <= 0) _boosting = false;
            _fall -= (_boosting ? 0.22f : 1f) * Gravity * dt;
            _lastFall = _fall;
            if (!Airborne && _fall < -3.4f) { Airborne = true; if (_stepOffset < 0) { _stepOffset = _cc.stepOffset; _cc.stepOffset = 0.03f; } }
            if (!Airborne) return;
            _airFor += dt;
            if (_rollAt >= 0f && _jumped)
            {
                float u = Mathf.Clamp01((_airFor - 0.1f) / RollFor), a = 360f * u * u * (3f - 2f * u);
                _spin = Vector3.zero; _turned = new Vector3(a, 0, 0); Tumble = Quaternion.AngleAxis(a, Vector3.right); Tuck = Mathf.Sin(u * Mathf.PI); return;
            }

            Tuck = Mathf.MoveTowards(Tuck, _spaceHeld && _spin.magnitude > 70f ? 1f : 0f, dt * 6f);
            _spin *= Mathf.Exp(-0.25f * dt);
            var step = _spin * (Mathf.Lerp(0.72f, 1.3f, Tuck) * dt);
            _turned += step;
            if (step.sqrMagnitude > 1e-9f) Tumble = Tumble * Quaternion.AngleAxis(step.magnitude, step.normalized);
        }
        float _lastFall;

        /// <summary>Thrown into the air as a jump is (out of something moving): going this way, and up this fast. Lands
        /// as any jump does, on the feet or in a heap.</summary>
        void Leap(Vector3 along, float up)
        {
            StopTumbling();
            _velocity = new Vector3(along.x, 0, along.z); _fall = up;
            _jumped = true; _boosting = false; Airborne = true; _airFor = 0; _groundAt = -9f; _jumpAsked = -9f;
            if (_stepOffset < 0) { _stepOffset = _cc.stepOffset; _cc.stepOffset = 0.03f; }
            NetGame.Instance?.Leapt();
        }
        /// <summary>Out of the Kiln's hot lake with a hop, that way: no harm done, only hot feet.</summary>
        public void HotFeet(Vector3 along, float level)
        {
            if (_cc != null && transform.position.y < level + 0.2f) { _cc.enabled = false; transform.position = new Vector3(transform.position.x, level + 0.25f, transform.position.z); _cc.enabled = true; }
            Leap(along, 7.5f); Together.Games.Sounds.Play("sizzle", transform.position, 0.7f, 1f);
        }
        /// <summary>How many times the head has met something going up (tests read it).</summary>
        public int BumpCount { get; private set; }

        /// <summary>The head met the ceiling: no more going up (and it is heard).</summary>
        void Bumped()
        {
            if (_fall <= 0.2f) return;
            BumpCount++;
            if (_fall > 1.2f) Together.Games.Sounds.Play("knock", transform.position + Vector3.up * _eye, Mathf.Clamp01(_fall / 6f), 0.9f);
            _fall = 0f; _boosting = false;
        }

        void Land(float impact)
        {
            float tilt = Vector3.Angle(Vector3.up, Tumble * Vector3.up), rate = _spin.magnitude;
            _rollAt = -1f; impact /= Mathf.Sqrt(Size);
            string trick = Trick(out int turns);
            bool feet = tilt < OnFeet && rate < 720f && impact < 9.5f;
            var body = NetGame.Instance != null ? NetGame.Instance.MyBody : null;
            LastLanding = $"{(feet ? "on their feet" : "in a heap")}, {tilt:0} degrees off upright, still turning at {rate:0}, coming down at {impact:0.0} m/s{(trick != null ? ", after a " + trick : "")}";
            var spin = transform.rotation * (Tumble * _spin) * Mathf.Deg2Rad;
            var v = new Vector3(_velocity.x, Mathf.Max(_lastFall, -5f), _velocity.z);
            _jumped = _boosting = false; Airborne = false; _airFor = 0; Tuck = 0;
            if (_stepOffset >= 0) { _cc.stepOffset = _stepOffset; _stepOffset = -1f; }
            _turned = Vector3.zero;
            if (!feet && body != null && body.Flop(v, spin))
            {
                _spin = Vector3.zero; Tumble = Quaternion.identity;
                Down = true; _downFor = _stillFor = 0;
                _velocity = Vector3.zero;
                NetGame.Instance.Flopped(v, spin, trick);
                Debug.Log("[Jump] landed " + LastLanding);
                return;
            }
            // which way I face now is which way I face: only the lean is left to right itself
            var ahead = Tumble * Vector3.forward; ahead.y = 0;
            if (ahead.sqrMagnitude > 0.01f)
            {
                float turn = Vector3.SignedAngle(Vector3.forward, ahead, Vector3.up);
                _yaw += turn;
                Tumble = Quaternion.AngleAxis(-turn, Vector3.up) * Tumble;
                transform.rotation = Quaternion.Euler(0, _yaw, 0);
            }
            _spin = Vector3.zero;
            if (body != null) body.Landed(impact);
            if (trick != null || impact > 2.5f) NetGame.Instance?.LandedWell(impact, trick, tilt > 22f);
            if (trick != null) Debug.Log("[Jump] landed " + LastLanding);
        }

        /// <summary>What that was, if it was anything: "backflip", "double frontflip", "sideways flip", "spin".</summary>
        string Trick(out int turns)
        {
            float x = Mathf.Abs(_turned.x), z = Mathf.Abs(_turned.z), y = Mathf.Abs(_turned.y), most = Mathf.Max(x, Mathf.Max(y, z));
            turns = Mathf.FloorToInt((most + 75f) / 360f);
            if (turns < 1) return null;
            string many = turns == 1 ? "" : turns == 2 ? "double " : turns == 3 ? "triple " : turns + "-times-over ";
            string kind = most == x ? (_turned.x < 0 ? "backflip" : "front flip") : most == z ? "sideways flip" : "spin";
            return many + kind;
        }

        /// <summary>Lying there, then getting up. True: nothing else moves me.</summary>
        bool DownStep(bool active)
        {
            float dt = Time.deltaTime;
            if (HurlStep(active)) { transform.rotation = Quaternion.Euler(0, _yaw, 0); _eye = Mathf.Lerp(_eye, 0.9f, 1f - Mathf.Exp(-5f * dt)); PlaceHead(0); return true; }
            if (_upFor > 0f) { _upFor -= dt; if (_upFor <= 0f) Down = false; }
            else if (Down)
            {
                var body = NetGame.Instance != null ? NetGame.Instance.MyBody : null;
                _downFor += dt;
                _stillFor = body != null && body.Flopped && body.FlopSpeed > 0.5f ? 0f : _stillFor + dt;
                bool wants = active && (Controls.Down("jump") || Controls.Down("forward") || Controls.Down("back") || Controls.Down("left") || Controls.Down("right"));
                if (body == null || !body.Flopped || _stillFor > 0.55f || _downFor > 3.2f || (wants && _downFor > 0.9f))
                {
                    if (body != null && body.Flopped)
                    {
                        // up where the body has got to (as far as walls let me go)
                        var to = body.FlopPlace - transform.position; to.y = 0;
                        if (to.magnitude < 12f)
                        {
                            _cc.Move(Vector3.up * 0.05f);
                            for (int i = 0; i < 10; i++) _cc.Move(to * 0.1f);
                            float drop = transform.position.y - (body.FlopPlace.y - 0.1f);
                            _cc.Move(Vector3.down * Mathf.Clamp(drop, 0.1f, 3f));      // (it may have gone down a step or two)
                        }
                        body.GetUp();
                        NetGame.Instance.GotUp();
                    }
                    _upFor = 0.95f;
                    _fall = -1f; _lastFall = 0;
                }
            }
            if (!Down) return false;
            transform.rotation = Quaternion.Euler(0, _yaw, 0);
            _eye = Mathf.Lerp(_eye, _upFor > 0f ? eyeHeight : 0.45f, 1f - Mathf.Exp(-5f * dt));
            PlaceHead(0);
            return true;
        }

        /// <summary>Landed on my feet with a lean: it rights itself, quickly.</summary>
        void Straighten()
        {
            if (Airborne || Tumble == Quaternion.identity) return;
            Tumble = Quaternion.Slerp(Tumble, Quaternion.identity, 1f - Mathf.Exp(-11f * Time.deltaTime));
            if (Quaternion.Angle(Tumble, Quaternion.identity) < 0.3f) Tumble = Quaternion.identity;
        }
    }
}
