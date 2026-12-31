using UnityEngine;

namespace Together.Avatars
{
    /// <summary>Up over an edge, out of the water or off the rails: both palms down on it, a push, one foot up beside them, and standing.
    /// (Whoever owns the body moves it; this is what arms, back and legs do meanwhile.)</summary>
    public partial class AvatarBody
    {
        Vector3 _haulEdge, _haulWay; float _haulT = -1f, _haulTakes = 0.75f;

        /// <summary>From now on, for so long, over this edge, going this way (level).</summary>
        public void Haul(Vector3 edge, Vector3 way, float takes) { way.y = 0f; if (way.sqrMagnitude < 1e-4f) return; _haulEdge = edge; _haulWay = way.normalized; _haulTakes = Mathf.Max(0.2f, takes); _haulT = 0f; }

        // (a high edge takes longer: a kick for it first, a knee on it, then the foot)
        static float HighHaul(float takes) => Mathf.InverseLerp(0.75f, 1.2f, takes);
        /// <summary>How far up one is after this much of it (0..1; a little under 0 at the kick).</summary>
        public static float HaulRise(float k, float takes)
        {
            float h = HighHaul(takes), low = Mathf.SmoothStep(0f, 1f, k / 0.75f); if (h <= 0f) return low;
            float high = -0.05f * Mathf.Sin(Mathf.Clamp01(k / 0.16f) * Mathf.PI) + 0.74f * Mathf.SmoothStep(0f, 1f, (k - 0.08f) / 0.4f) + 0.26f * Mathf.SmoothStep(0f, 1f, (k - 0.52f) / 0.38f); return Mathf.Lerp(low, high, h);
        }
        float HaulLean => Mathf.SmoothStep(0f, 1f, _haulT / 0.35f) * (1f - Mathf.SmoothStep(0f, 1f, (_haulT - 0.55f) / 0.65f));

        void HaulHands(Transform owner, float dt)
        {
            if (_haulT < 0f) return; _haulT += dt / _haulTakes; if (_haulT > 1.25f || Flopped || seated || (owner.position - _haulEdge).sqrMagnitude > 9f * Size * Size) { _haulT = -1f; return; }
            if (_haulT > 0.74f) return; float size = Size, lean = HaulLean; var side = Vector3.Cross(Vector3.up, _haulWay) * (0.2f * size); var at = _haulEdge + _haulWay * (0.07f * size) + Vector3.up * 0.015f;
            // (only as far as an arm goes: under a high edge the hands come up to it with the body, and they leave it when it is too far below)
            var mid = HandTargetWorld(Vector3.zero) + owner.forward * (0.17f * size * lean) - owner.up * (0.33f * size * lean); float arm = 0.47f * size; if (_haulT > 0.4f && (at - mid).magnitude > arm * 1.12f && at.y < mid.y) return;
            at = mid + Vector3.ClampMagnitude(at - mid, arm);
            for (int i = 0; i < 2; i++) if (!Holding(i == 1)) Send(i == 1, at + side * (i == 0 ? -1f : 1f), 0.12f, Vector3.down, null, null, false);
        }

        void HaulLegs(Transform owner)
        {
            if (_haulT < 0f || !_legs[0].Whole || !_legs[1].Whole) return; float k = _haulT, size = Size, lean = HaulLean, h = HighHaul(_haulTakes); var across = owner.right;
            // folded over the edge first, and straightened up once a foot is on it
            Vector3 f0 = _legs[0].foot.position, f1 = _legs[1].foot.position; if (h > 0f && k < 0.4f) { float kick = Mathf.Sin(k / 0.4f * Mathf.PI) * h * 0.2f * size, a = k * 26f; f0 += owner.forward * (kick * Mathf.Sin(a)) + owner.up * (kick * 0.4f); f1 -= owner.forward * (kick * Mathf.Sin(a)) - owner.up * (kick * 0.4f); }
            Quaternion q0 = _legs[0].foot.rotation, q1 = _legs[1].foot.rotation;
            _hips.position -= owner.up * (0.3f * size * lean) + owner.forward * (0.05f * size * lean); _hips.rotation = Quaternion.AngleAxis(16f * lean, across) * _hips.rotation;
            if (_spine != null) _spine.rotation = Quaternion.AngleAxis(12f * lean, across) * _spine.rotation; if (_chest != null) _chest.rotation = Quaternion.AngleAxis(12f * lean, across) * _chest.rotation; if (_head != null) _head.rotation = Quaternion.AngleAxis(-32f * lean, across) * _head.rotation;
            // the first foot comes up onto the edge between the hands and takes the weight; the other follows by itself
            float w = Mathf.SmoothStep(0f, 1f, (k - 0.3f) / 0.42f) * (1f - Mathf.SmoothStep(0f, 1f, (k - 0.85f) / 0.35f));
            var side = Vector3.Cross(Vector3.up, _haulWay); float over = Mathf.Sin(Mathf.Clamp01((k - 0.3f) / 0.42f) * Mathf.PI) * 0.09f * size;
            var foot = _haulEdge + _haulWay * (Mathf.Lerp(0.17f, Mathf.Lerp(-0.1f, 0.17f, Mathf.SmoothStep(0f, 1f, (k - 0.6f) / 0.2f)), h) * size) + side * (0.07f * size) + Vector3.up * _ankle[1]; var knee = (owner.forward + side * 0.35f).normalized;
            // (no higher than a leg folds: until the hips are over the edge the foot waits below it)
            foot.y = Mathf.Min(foot.y, _hips.position.y - 0.34f * size); foot = Vector3.Lerp(f1 + (_haulWay * 0.1f + Vector3.up * 0.1f) * (size * w * (1f - w) * 4f), foot, w);
            FootTo(1, foot + Vector3.up * over, Quaternion.Slerp(q1, Quaternion.LookRotation(_haulWay, Vector3.up) * _footRest[1], w), Mathf.Max(lean, w), knee, owner);
            FootTo(0, f0, q0, lean, (owner.forward - side * 0.2f).normalized, owner);
        }
    }
}
