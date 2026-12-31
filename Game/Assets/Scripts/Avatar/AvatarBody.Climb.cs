using Together.Moving;
using UnityEngine;

namespace Together.Avatars
{
    /// <summary>What a body climbs by: every rung (or cleat on a mast), from the lowest up.</summary>
    public sealed class Rungs
    {
        /// <summary>The middle of each rung, in the space they stand in (the world, or a ship).</summary>
        public Vector3[] at;
        public Transform space;
        /// <summary>The floor under them; what a hand holds on to once it is past the last of them.</summary>
        public Vector3 floor, hold;
        /// <summary>From the climber to the rungs, level.</summary>
        public Vector3 face = Vector3.forward;
        /// <summary>How far they reach to either side, and how far apart they are (about).</summary>
        public float half = 0.18f, step = 0.28f;
        /// <summary>How far they lean away from the climber (degrees): the back leans with them.</summary>
        public float lean;

        /// <summary>How many rungs at a time a body of this size takes.</summary>
        public int Skip(float size) => Mathf.Clamp(Mathf.RoundToInt(0.58f * size / step), 1, 8);
        /// <summary>As fast as it climbs them without scrambling, m/s.</summary>
        public float Pace(float size, float rounds) => rounds * Skip(size) * step;

        public Vector3 Out(Vector3 p) => space != null ? space.TransformPoint(p) : p;
        public Vector3 In(Vector3 p) => space != null ? space.InverseTransformPoint(p) : p;
        public Quaternion Turn => space != null ? space.rotation : Quaternion.identity;

        /// <summary>Which rung is at this height: 3.5 is half way from the fourth to the fifth. Below the first and above the last it goes on evenly.</summary>
        public float Index(float y)
        {
            int n = at.Length; if (y <= at[0].y) return (y - at[0].y) / step; if (y >= at[n - 1].y) return n - 1 + (y - at[n - 1].y) / step;
            int a = 0, b = n - 1; while (b - a > 1) { int m = (a + b) / 2; if (at[m].y <= y) a = m; else b = m; }
            return a + (y - at[a].y) / Mathf.Max(1e-4f, at[b].y - at[a].y);
        }
    }

    /// <summary>
    /// Climbing. Hands and feet hold the rungs: a hand and the foot across from it go together, each to the next rung but one, while
    /// the other two hold on. Where every limb is follows from how high up the body is and from nothing else, so it climbs down as
    /// it climbs up, stands still when the climber does, and others see it the same without being told anything.
    /// </summary>
    public partial class AvatarBody
    {
        const float SwingFrom = 0.5f;      // (of its round, a limb holds on for this much and is on its way for the rest)
        Rungs _rungs; int _rungsFrame = -10; float _climbW, _climbC; int _climbSkip = 2;
        readonly Vector3[] _rungFoot = new Vector3[2]; readonly float[] _rungFootW = new float[2]; readonly bool[] _rungSwing = new bool[2];
        /// <summary>A foot has come down on a rung, there.</summary>
        [System.NonSerialized] public System.Action<Vector3> rungTrod;
        /// <summary>How much of the body is climbing (0..1).</summary>
        public float ClimbNow => _climbW;

        /// <summary>On these rungs, for this frame: call it every frame, before the bodies are posed, once whoever this is has been moved.</summary>
        public void Climb(Rungs r)
        {
            if (r == null || r.at == null || r.at.Length == 0 || Animator == null || !Animator.isHuman) return;
            var owner = transform.parent != null ? transform.parent : transform; float size = Size;
            bool before = Time.frameCount - _rungsFrame <= 1 && _rungs == r; _rungs = r; _rungsFrame = Time.frameCount;
            speed = 0f;      // (nobody walks up a ladder)
            if (_arms == null) Bone(HumanBodyBones.Hips); if (_arms == null) return;
            var me = r.In(owner.position); var side = Vector3.Cross(Vector3.up, r.face);
            int skip = _climbSkip = r.Skip(size);
            // a foot goes up to about the other knee, and is left behind until the leg is all but straight
            float high = Mathf.Max(0.42f * size, SwingFrom * skip * r.step + (skip % 2) * 0.5f * r.step + 0.07f * size), c = _climbC = r.Index(me.y + high);
            int up = Mathf.Max(1, Mathf.FloorToInt((1.62f * size - high) / r.step));
            for (int i = 0; i < 2; i++)
            {
                float sg = i == 0 ? -1f : 1f;
                // the foot, on the ball of it
                Round(c, i, skip, out int a, out int b, out float e, out float lift);
                Vector3 pa = FootOn(r, a, i, me, side * sg, size), pb = b == a ? pa : FootOn(r, b, i, me, side * sg, size);
                var foot = Vector3.Lerp(pa, pb, e) - r.face * (0.10f * size * lift);
                _rungFoot[i] = foot; _rungFootW[i] = Smooth(-0.16f, -0.04f, (foot.y - me.y) / size - _ankle[i] / size);
                bool swings = e > 0f && e < 1f;
                if (_rungSwing[i] && !swings && before && _climbW > 0.6f) rungTrod?.Invoke(r.Out(foot));
                _rungSwing[i] = swings;
                // the hand across from it
                bool right = i == 0; float hs = -sg;
                if (Holding(right)) continue;      // (what it holds it goes on holding: the other hand will do)
                Vector3 ha = HandOn(r, a + up, side * hs, size), hb = HandOn(r, b + up, side * hs, size);
                var hand = Vector3.Lerp(ha, hb, e) - r.face * (0.07f * size * lift);
                if (hand.y - me.y < 0.72f * size) continue;      // (over the top: it lets go)
                var at = r.Out(hand);
                if (before && _errands[right ? 1 : 0].hand.on) _errands[right ? 1 : 0].last = owner.InverseTransformPoint(at);      // (on its way from rung to rung it is as quick as it is)
                Send(right, at, Mathf.Lerp(0.95f, 0.35f, lift), null, r.Turn * (side * -hs), null, false);
            }
        }

        /// <summary>Where one of the two pairs is in its round: from which rung to which, and how far along.</summary>
        static void Round(float c, int pair, int skip, out int a, out int b, out float e, out float lift)
        {
            float half = pair * skip * 0.5f, u = (c - half) / skip; int n = Mathf.FloorToInt(u); float t = Mathf.Clamp01((u - n - SwingFrom) / (1f - SwingFrom));
            a = n * skip + (int)half; b = t > 0f ? a + skip : a; e = Mathf.Lerp(t, Mathf.SmoothStep(0f, 1f, t), 0.7f); lift = 16f * t * t * (1f - t) * (1f - t);
        }

        Vector3 FootOn(Rungs r, int k, int i, Vector3 me, Vector3 side, float size)
        {
            if (k < 0) return new Vector3(me.x, r.floor.y + _ankle[i], me.z) + side * (0.08f * size);
            return r.at[Mathf.Min(k, r.at.Length - 1)] + side * Mathf.Min(0.09f * size, r.half * 0.6f) - r.face * _ball[i] + Vector3.up * (_ankle[i] + 0.015f);
        }
        static Vector3 HandOn(Rungs r, int k, Vector3 side, float size) => (k >= r.at.Length ? r.hold : r.at[Mathf.Max(0, k)]) + side * Mathf.Min(0.15f * size, r.half * 0.8f) - r.face * (0.02f * size);

        /// <summary>The body on the rungs: the weight goes over to whichever foot is standing, the shoulders turn with the hand
        /// that reaches, and the feet are put where they stand. (The hands have been sent.)</summary>
        void OnRungs(Transform owner, float dt)
        {
            bool on = _rungs != null && Time.frameCount - _rungsFrame <= 1 && !Flopped && riding == null && !seated;
            _climbW = Mathf.MoveTowards(_climbW, on ? 1f : 0f, dt * (on ? 5f : 4f)); if (_climbW <= 0.001f) { if (!on) _rungs = null; return; }
            if (_rungs == null || !_legs[0].Whole || !_legs[1].Whole) return;
            var r = _rungs; float w = Mathf.SmoothStep(0f, 1f, _climbW), size = Size, turn = Mathf.Sin(_climbC / _climbSkip * 2f * Mathf.PI);
            float hipsUp = Vector3.Dot(_hips.position - owner.position, owner.up); var back = Quaternion.AngleAxis(r.lean * w, owner.right);
            _hips.position += owner.right * (-0.022f * size * turn * w) - owner.up * (0.02f * size * w) + owner.forward * (hipsUp * Mathf.Tan(r.lean * Mathf.Deg2Rad) * w); _hips.rotation = back * _hips.rotation;
            if (_head != null) _head.rotation = Quaternion.Inverse(back) * _head.rotation;
            if (_spine != null) _spine.rotation = Quaternion.AngleAxis(3f * turn * w, owner.up) * _spine.rotation;
            if (_chest != null) _chest.rotation = Quaternion.AngleAxis(4f * turn * w, owner.up) * Quaternion.AngleAxis(3f * w, owner.right) * _chest.rotation;
            var face = r.Turn * r.face; var q = Quaternion.LookRotation(face, owner.up);
            for (int i = 0; i < 2; i++)
            {
                float sg = i == 0 ? -1f : 1f, k = w * _rungFootW[i]; if (k <= 0.001f) continue;
                // (the knees go out to the sides, clear of the rungs)
                FootTo(i, r.Out(_rungFoot[i]), q * Quaternion.Euler(-6f, sg * 9f, 0f) * _footRest[i], k, (face * 0.7f + owner.right * (sg * 0.36f)).normalized, owner);
            }
        }

        /// <summary>A foot put somewhere (its ankle there, turned like this), by weight k, the knee going this way.</summary>
        void FootTo(int i, Vector3 to, Quaternion rot, float k, Vector3 knee, Transform owner)
        {
            var l = _legs[i]; to = Vector3.Lerp(l.foot.position, to, k); rot = Quaternion.Slerp(l.foot.rotation, rot, k);
            var hinge = l.upper.rotation * l.hinge; var asIs = Vector3.Cross(hinge, (l.foot.position - l.upper.position).normalized);
            BendLimb(l.upper, l.lower, l.foot.position, to, Vector3.Slerp(asIs, knee, k), hinge, owner.forward); l.foot.rotation = rot;
        }
    }
}
