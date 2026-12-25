using System.Collections.Generic;
using Together.Build;
using Together.Net;
using Together.World;
using UnityEngine;

namespace Together.Player
{
    /// <summary>Growing: a moonring mushroom, raw or in a meal, makes me four times my size for half a minute; another doubles
    /// it, up to five of them. One more than that and I faint, and come round my own size. A giant steps over what is in the
    /// way, and fits through no door: going to one (or sitting, riding, swimming) makes me small until I am out and about
    /// again, and the half minute waits for me.</summary>
    public partial class FirstPersonController
    {
        public const int MostMushrooms = 5; const float GrowFor = 30f;
        /// <summary>How many times my own size I am now, and how many mushrooms are in me.</summary>
        public float Size { get; private set; } = 1f;
        public int Mushrooms { get; private set; }
        public float GrowLeft => _growLeft;
        public bool Fainting => _faint > 0f;
        /// <summary>The size so many of them make.</summary>
        public static float SizeFor(int mushrooms) => mushrooms <= 0 ? 1f : 4f * Mathf.Pow(2f, Mathf.Min(mushrooms, MostMushrooms) - 1);
        /// <summary>A long leg goes further in a stride, but swings slower.</summary>
        public float Pace => Mathf.Pow(Size, 0.7f);
        /// <summary>(me, what happened: "grew", "faint", "small")</summary>
        public static event System.Action<FirstPersonController, string> Grew;

        float _growLeft, _faint, _smallUntil, _radius0 = -1f, _step0, _near0 = -1f, _lift, _wasY; bool _squeezed, _warned;

        public void AteMushroom()
        {
            if (_faint > 0f) return;
            if (Mushrooms >= MostMushrooms)
            {
                Mushrooms = 0; _growLeft = 0; _faint = 8f;
                Debug.Log("[Grow] one too many: fainting"); Tell("One too many… everything is spinning.");
                return;
            }
            Mushrooms++; _growLeft = GrowFor; _warned = false;
            Debug.Log($"[Grow] {Mushrooms} eaten: {SizeFor(Mushrooms):0} times the size");
            if (Squeezed()) Tell("You can feel it, but there's no room in here. Go outside and you'll grow.");
            Grew?.Invoke(this, "grew");
        }
        void Tell(string s) { if (!aiDriven && !NetGame.Headless) UI.Toasts.Say("star", s, "grow"); }

        /// <summary>No room to be big: under a roof, in a seat, on a bicycle, in the water, at a door.</summary>
        bool Squeezed()
        {
            if (!Ride.Outside(transform.position) || Seated || OnRide || Aboard != null || Swimming || Down && _faint <= 0f) return true;
            if (Time.time < _smallUntil) return true;
            if (SizeFor(Mushrooms) > 8.5f) return false;      // (far too big to be going for a door by walking up to it: Use on the door does it)
            float near = _squeezed ? 5f : 2.2f;
            foreach (var d in Door.All)
                if (d != null && !d.secret && d.gameObject.activeInHierarchy && (d.transform.position - transform.position).sqrMagnitude < near * near) return true;
            return false;
        }

        float _height0 = -1f, _radiusMade; Vector3 _centre0;
        /// <summary>How tall my body is for bumping into things, feet to the top of the head (before any mushroom).</summary>
        public float BodyHeight => _height0 < 0f ? _cc != null ? _cc.height : 1.6f : Swimming ? _ccHeight : _cc.height;
        /// <summary>My body for bumping into things, made the size my avatar really is: a small one is small, so it passes under
        /// what a small body passes under (the top of a doorway, floating through it) and between what it fits between. Never
        /// bigger than a grown-up's, which is what the house was built round.</summary>
        public void FitBody(float eye)
        {
            if (_cc == null) _cc = GetComponent<CharacterController>(); if (_cc == null) return;
            if (_radius0 < 0f) { _radius0 = _cc.radius; _step0 = _cc.stepOffset; _wasY = transform.position.y; }
            if (_height0 < 0f) { _height0 = _cc.height; _centre0 = _cc.center; _radiusMade = _cc.radius; }
            float h = Mathf.Clamp(eye * (_height0 / 1.5f), 0.26f, _height0), r = Mathf.Clamp(h * (_radiusMade / _height0), 0.12f, _radiusMade);
            h = Mathf.Max(h, 2f * r + 0.02f); var centre = new Vector3(_centre0.x, h / 2f + (_centre0.y - _height0 / 2f), _centre0.z);
            _radius0 = r; _cc.radius = Mathf.Min(r, 1f / Mathf.Max(Size, 0.01f));
            if (Swimming) { _ccHeight = h; _ccCentre = centre; } else { _cc.height = h; _cc.center = centre; }
            Debug.Log($"[Body] {h:0.00} m tall, {r * 2:0.00} m across (eyes {eye:0.00} m up)");
        }

        void GrowStep()
        {
            float dt = Time.deltaTime;
            if (_radius0 < 0f) { _radius0 = _cc.radius; _step0 = _cc.stepOffset; _wasY = transform.position.y; }
            if (Mushrooms == 0 && Size == 1f && _faint <= 0f && WearSize == 1f) return;      /* Together.Wear.Wearables: pixie brooch */
            bool was = _squeezed; _squeezed = Mushrooms > 0 && Squeezed();
            if (Mushrooms > 0 && !_squeezed)
            {
                _growLeft -= dt;
                if (_growLeft < 6f && !_warned) { _warned = true; Tell("It's wearing off…"); }
                if (_growLeft <= 0f) { Mushrooms = 0; Debug.Log("[Grow] worn off"); Grew?.Invoke(this, "small"); }
            }
            float to = _squeezed ? 1f : Mushrooms == 0 ? WearSize : SizeFor(Mushrooms), rate = _squeezed || was ? 3.2f : _faint > 0f ? 5f : 0.9f;
            if (Size != to) SetSize(Mathf.Exp(Mathf.MoveTowards(Mathf.Log(Size), Mathf.Log(to), rate * dt)));
            if (Mathf.Abs(Size - to) < 0.002f) SetSize(to);
            // a step up on to a wall or a roof is a metre or ten in one go: the view is eased up after it
            float up = transform.position.y - _wasY; _wasY = transform.position.y;
            if (Size > 1.5f && Mathf.Abs(up) > 0.12f * Size && _cc.isGrounded) _lift -= Mathf.Clamp(up, -0.6f * Size, 0.6f * Size);
            _lift *= Mathf.Exp(-5f * dt);
            if (Size > 2f && _faint <= 0f) StepOver(dt); _wasAt = transform.position;
            if (_faint > 0f) FaintStep(dt);
        }

        Vector3 _wasAt;
        /// <summary>A giant held up by something no higher than half a shin to them (a car, a wall, for the biggest a house): up on to it.</summary>
        void StepOver(float dt)
        {
            var go = new Vector3(_velocity.x, 0, _velocity.z); float speed = go.magnitude; if (speed < 0.5f || !_cc.isGrounded || Airborne || InFlight || Down) return;
            var did = transform.position - _wasAt; did.y = 0; if (did.magnitude > speed * dt * 0.5f) return;
            var dir = go / speed; float most = 0.25f * Size, r = Mathf.Max(_cc.radius * Size, 0.3f); var ahead = transform.position + dir * (r + 0.35f);
            var from = ahead + Vector3.up * (most + 0.3f); if (Physics.CheckSphere(from, 0.2f, ~0, QueryTriggerInteraction.Ignore)) return;      // (higher than that: a wall)
            if (!Physics.Raycast(from, Vector3.down, out var top, most + 0.2f, ~0, QueryTriggerInteraction.Ignore)) return; float up = top.point.y - transform.position.y; if (up < 0.2f) return;
            _cc.Move(Vector3.up * (up + 0.15f)); if (transform.position.y < top.point.y) return; _cc.Move(dir * (r + 0.4f));
        }

        void SetSize(float s)
        {
            Size = s; transform.localScale = Vector3.one * s;
            // (round the feet a giant is no wider than a metre, or no street would let them through)
            _cc.radius = Mathf.Min(_radius0, 1f / s);
            float step = s < 1.05f ? _step0 : Mathf.Min(1.6f, 0.25f * s);      // (the engine allows no more: StepOver does the rest)
            if (_stepOffset >= 0f) _stepOffset = step; else _cc.stepOffset = step;
            if (aiDriven || NetGame.Headless) return;
            var cam = Camera.main; if (cam == null) return;
            if (_near0 < 0f) _near0 = cam.nearClipPlane;
            if (!Together.Fly.Drone.Full) cam.nearClipPlane = _near0 * Mathf.Clamp(s, 1f, 10f);
        }

        /// <summary>Small again in a moment, then down I go.</summary>
        void FaintStep(float dt)
        {
            _faint -= dt;
            if (Soaring) Alight();
            if (Winging) Fold();
            if (Size > 1.01f || !_cc.isGrounded && _faint > 0.5f && !Swimming) return;
            _faint = 0f; SetSize(1f); StopTumbling();
            var body = NetGame.Instance != null ? NetGame.Instance.MyBody : null;
            Vector3 v = transform.forward * -0.6f, spin = transform.right * -0.8f;
            if (!Seated && !OnRide && !Swimming && body != null && body.Flop(v, spin))
            {
                Down = true; _downFor = -2f; _stillFor = -2.2f; _velocity = Vector3.zero;
                NetGame.Instance.Flopped(v, spin, null);
            }
            Debug.Log("[Grow] fainted"); Grew?.Invoke(this, "faint");
        }

        /// <summary>Use on a door while I am big: small first, so I can go in.</summary>
        void SmallForDoor() { if (Mushrooms > 0) { _smallUntil = Time.time + 6f; } }
    }
}
