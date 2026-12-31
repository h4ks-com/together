using Together.Build;
using Together.Moving;
using UnityEngine;

namespace Together.Player
{
    /// <summary>What is in a hand goes where the hand really is, in the same picture: the body has reached by now, so the thing
    /// is put in the palm it is seen in (placed before the arm was, it trailed one picture behind the fingers).</summary>
    [DefaultExecutionOrder(40)]
    public class HandsLate : MonoBehaviour
    {
        void LateUpdate()
        {
            using var tookHere = Hitches.Took("hands");
            if (Hands.Instance != null) Hands.Instance.Late();
            if (Together.Net.NetGame.Instance != null) Together.Net.NetGame.Instance.CarriedLate();
        }
    }

    public partial class Hands
    {
        bool _carryNow, _workRight = true;
        float _closeTo = 1f;                // how far the fingers close on what is held: all the way round a handle, half round a jar
        bool _both; float _halfWide;        // a wide thing is carried between two hands
        Vector3 _toMid = Vector3.down;      // from the point the hand goes to, towards the thing's middle (in my space)
        Spring3 _quickFrom;                 // where the hand is being sent, from where I stand

        /// <summary>The hand what I hold is in.</summary>
        public bool HeldRight => _heldRight;

        /// <summary>After the body has reached: what is held goes into the palm.</summary>
        internal void Late()
        {
            if (!_carryNow || _held == null) return;
            _carryNow = false;
            var b = Body;
            var palm = (b != null ? b.HandPosition(_workRight) : null) ?? Aim(_workRight ? rightLocal : leftLocal);
            Carry(palm);
            // (tipped, as the hand is turned: a jug being poured)
            if (b == null || _held == null || _heavy || !b.Working(_workRight)) return;
            var tip = b.HeldTurn(_workRight); var t = _held.transform; t.SetPositionAndRotation(palm + tip * (t.position - palm), tip * t.rotation);
        }

        /// <summary>The hand's way to a point, on a spring that travels with me: at a run it doesn't trail behind.</summary>
        Vector3 Ease(Vector3 to, float hz, float damp) => _quickAt = transform.position + _quickFrom.To(to - transform.position, hz, damp, Time.deltaTime);
        void EaseFrom(Vector3 at) { _quickAt = at; _quickFrom.Set(at - transform.position); }

        /// <summary>How the fingers fit what is held, and whether it takes both hands.</summary>
        void Fit(Bounds b)
        {
            float thin = 2f * Mathf.Min(b.extents.x, b.extents.y, b.extents.z);
            _closeTo = _weight ? 0.95f : _heavy ? 0.45f : Mathf.Lerp(1f, 0.42f, Mathf.InverseLerp(0.03f, 0.16f, thin));
            var r = transform.right; _halfWide = Mathf.Abs(r.x) * b.extents.x + Mathf.Abs(r.z) * b.extents.z;
            _both = _quick && !_heavy && !_weight && _halfWide > 0.15f && b.extents.y > 0.03f && !_me.aiDriven;
        }

        /// <summary>Which way a palm faces that takes a thing whose middle lies this way from it: down onto it, up under it, and
        /// from the side for whatever stands before me.</summary>
        Vector3 PalmTo(Vector3 toMid, bool right)
        {
            toMid.Normalize(); var side = right ? -transform.right : transform.right;
            var v = Vector3.up * toMid.y + (side * 0.8f + transform.forward * 0.35f) * Mathf.Sqrt(Mathf.Max(0f, 1f - toMid.y * toMid.y));
            return v.sqrMagnitude < 1e-4f ? side : v.normalized;
        }

        /// <summary>How the hands are turned to what they reach for or hold.</summary>
        void Palms(Together.Avatars.AvatarBody body, bool tool)
        {
            Vector3? r = null, l = null;
            if (!tool && _quick && !_quickClosed) r = PalmTo(transform.TransformDirection(_toMid), true);
            else if (!tool && _held != null)
            {
                if (_weight)
                {
                    // (a bar lies across me: the thumbs towards each other)
                    if (_heldRight || _twoHands) body.rightHand.along = -transform.right;
                    if (!_heldRight || _twoHands) body.leftHand.along = transform.right;
                }
                else if (_heavy) { if (_heldRight) r = transform.forward; else l = transform.forward; }
                else if (_both && _quick) { r = -transform.right; l = transform.right; }
                else if (_heldRight) r = PalmTo(transform.TransformDirection(_armRest), true); else l = PalmTo(transform.TransformDirection(_armRest), false);
            }
            body.rightHand.face = r; body.leftHand.face = l;
        }

        /// <summary>The other hand, on the far side of a wide thing.</summary>
        Vector3? OtherSide()
        {
            if (!_both || !_quick || !_quickClosed || _quickManual || _held == null) return null;
            float k = Mathf.SmoothStep(0f, 1f, _heldFor / 0.2f);
            return _quickAt - transform.right * (_halfWide * (1f + k));
        }
    }
}
