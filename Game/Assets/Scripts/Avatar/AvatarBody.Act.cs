using Together.Moving;
using UnityEngine;

namespace Together.Avatars
{
    /// <summary>
    /// What the hands do besides holding things: chopping, stirring, scrubbing, a fork to the mouth, a finger on a switch.
    /// Whatever is being worked on says each frame where the palm should be (Send); the arm goes there, does it and comes away
    /// by itself when it isn't told any more. It goes over whatever the hand was doing, so a hand that holds a jug can pour it.
    /// </summary>
    public partial class AvatarBody
    {
        /// <summary>One hand's errand.</summary>
        sealed class Errand
        {
            public readonly HandControl hand = new HandControl();
            public int frame = -10;
            public Vector3 at, last; public float when; public Spring3 off;      // (off: a change of place is taken up over a moment, never jumped)
            public Quaternion turn = Quaternion.identity; public float lean;
        }
        readonly Errand[] _errands = { new Errand(), new Errand() };
        Vector3? _watch; int _watchFrame = -10; float _seatLean;

        /// <summary>Sends a hand to a place, for this frame: call it again every frame it should stay on it (from Update, or from
        /// LateUpdate before the bodies). face: which way the palm faces; along: which way the thumb's side points along a handle.
        /// turn: how a thing already held in it is turned about the palm (a jug tipped). lean: how far a seated body comes to meet it (degrees).</summary>
        public void Send(bool right, Vector3 at, float grip, Vector3? face = null, Vector3? along = null, Quaternion? turn = null, bool bend = true, float lean = 0f)
        {
            var e = _errands[right ? 1 : 0]; var c = e.hand;
            var owner = transform.parent != null ? transform.parent : transform; var here = owner.InverseTransformPoint(at);
            if (c.weight <= 0.001f || !c.on && c.weight < 0.05f) e.off.Set(Vector3.zero);
            else if (Time.frameCount != e.frame)
            {
                // (sent somewhere else altogether: from where it is, it goes over)
                var jump = e.last - here; float since = Mathf.Max(1e-3f, Time.time - e.when);
                if (jump.magnitude > (0.03f + 2.5f * since) * Size) e.off.x += jump;
            }
            e.last = here; e.at = at; e.when = Time.time; e.frame = Time.frameCount; e.turn = turn ?? Quaternion.identity; e.lean = lean;
            c.on = true; c.grip = grip; c.face = face; c.along = along; c.noBend = !bend;
        }

        /// <summary>How far a hand has come to where it was sent (1: it is there).</summary>
        public float Sent(bool right) { var c = _errands[right ? 1 : 0].hand; return Mathf.SmoothStep(0f, 1f, c.weight); }
        /// <summary>It is on an errand (or just coming away from one).</summary>
        public bool Working(bool right) => _errands[right ? 1 : 0].hand.weight > 0.001f;
        /// <summary>How a thing held in this hand is turned about the palm just now (a jug being poured).</summary>
        public Quaternion HeldTurn(bool right) { var e = _errands[right ? 1 : 0]; return e.hand.weight <= 0.001f ? Quaternion.identity : Quaternion.Slerp(Quaternion.identity, e.turn, Mathf.SmoothStep(0f, 1f, e.hand.weight)); }

        /// <summary>Hands can't be sent anywhere: swimming, flying, riding, lying about.</summary>
        public bool HandsBusy => Flopped || riding != null || _climbW > 0.3f || _clingW > 0.3f || _swimW > 0.4f || _flyW > 0.4f || Animator == null || !isActiveAndEnabled;
        /// <summary>It holds something, or the phone.</summary>
        public bool Holding(bool right) { var c = right ? rightHand : leftHand; return c.on; }
        /// <summary>A hand with nothing in it: the one asked for if it can be, else the other. Null: both are full.</summary>
        public bool? FreeHand(bool right) => HandsBusy ? (bool?)null : !Holding(right) ? right : !Holding(!right) ? !right : (bool?)null;
        /// <summary>Near enough to be done by this body, and not behind it: nobody's arm goes across a room.</summary>
        public bool CanReach(Vector3 at)
        {
            var owner = transform.parent != null ? transform.parent : transform;
            var d = at - owner.position; float up = d.y; d.y = 0f; float far = d.magnitude;
            return far < 1.15f * Size && up > -0.4f * Size && up < 2.2f * Size && (far < 0.15f * Size || Vector3.Dot(owner.forward, d) > -0.35f * far);
        }
        /// <summary>The way this body faces.</summary>
        public Quaternion Stands => (transform.parent != null ? transform.parent : transform).rotation;

        /// <summary>Where a fork or a cup comes to: just before the lips (for my own eyes a little lower and further off).</summary>
        public Vector3 Mouth()
        {
            var owner = transform.parent != null ? transform.parent : transform; float s = Size;
            var face = _head != null ? Quaternion.AngleAxis(Mathf.Clamp(headYaw + _turnYaw, -50f, 50f), owner.up) * owner.rotation : owner.rotation;
            return EyesWorld + face * (mine ? new Vector3(0f, -0.125f, 0.10f) : new Vector3(0f, -0.075f, 0.035f)) * s;
        }
        /// <summary>This body's size against an ordinary one.</summary>
        public float Grown => Size;

        /// <summary>The eyes go to what the hands are doing (never my own view: that is the mouse's).</summary>
        public void Watch(Vector3 at) { _watch = at; _watchFrame = Time.frameCount; }

        void Errands(Transform owner, float dt)
        {
            float lean = 0f;
            for (int i = 0; i < 2; i++)
            {
                var e = _errands[i]; var c = e.hand;
                if (Time.frameCount - e.frame > 1) c.on = false; c.leave = 3.1f;
                if (!c.on && c.weight <= 0.001f) { c.weight = 0f; c.started = false; c.worldTarget = null; e.turn = Quaternion.identity; continue; }
                e.off.To(Vector3.zero, 3.2f, 1f, dt);
                c.worldTarget = e.at + owner.TransformVector(e.off.x);
                Target(c, owner, dt);
                lean = Mathf.Max(lean, e.lean * Mathf.SmoothStep(0f, 1f, c.weight));
            }
            _seatLean = lean;
            if (Time.frameCount - _watchFrame > 1) _watch = null;
        }

        /// <summary>How much of a hand is spoken for: by what it holds, or by an errand.</summary>
        float Taken(int i) => Mathf.Max((i == 0 ? leftHand : rightHand).weight, _errands[i].hand.weight);
    }
}
