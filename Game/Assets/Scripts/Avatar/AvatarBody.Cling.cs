using Together.Moving;
using UnityEngine;

namespace Together.Avatars
{
    /// <summary>
    /// Hanging on a bare wall (the gecko gloves). There is nothing to say where a hand should go, so each limb holds the spot it is
    /// on until the body has left it behind, then goes on ahead to a new one: a hand and the foot across from it, then the other two.
    /// </summary>
    public partial class AvatarBody
    {
        // left hand, right hand, left foot, right foot
        readonly Vector3[] _holdAt = new Vector3[4], _holdFrom = new Vector3[4], _holdTo = new Vector3[4];
        int _clingFrame = -10, _clingPair = -1; float _clingT, _clingW, _clingOut; Vector3 _clingN, _clingWas; Spring3 _clingV;

        /// <summary>On a wall, for this frame. at: a point of the wall before the chest; n: the way it faces, level; deeper: how much further in the wall is where the feet are.</summary>
        public void Cling(Vector3 at, Vector3 n, float deeper)
        {
            if (Animator == null || !Animator.isHuman) return; if (_arms == null) Bone(HumanBodyBones.Hips); if (_arms == null) return;
            var owner = transform.parent != null ? transform.parent : transform; float size = Size, dt = Mathf.Max(1e-4f, Time.deltaTime); bool before = Time.frameCount - _clingFrame <= 1; _clingFrame = Time.frameCount; speed = 0f;
            var me = owner.position; if (!before || (me - _clingWas).sqrMagnitude > size * size) { before = false; _clingV.Set(Vector3.zero); _clingN = n; _clingPair = -1; _clingOut = deeper; } else { _clingV.To((me - _clingWas) / dt, 3f, 1f, dt); _clingN = Vector3.Slerp(_clingN, n, 1f - Mathf.Exp(-9f * dt)).normalized; _clingOut = Mathf.Lerp(_clingOut, deeper, 1f - Mathf.Exp(-7f * dt)); }
            _clingWas = me; n = _clingN; var side = Vector3.Cross(Vector3.up, -n); var foot = me - n * Vector3.Dot(me - at, n);      // (straight before my feet, in the wall)
            Vector3 Home(int i) { float sg = i % 2 == 0 ? -1f : 1f; return i < 2 ? foot + side * (0.2f * sg * size) + Vector3.up * (1.34f * size) + n * 0.02f : foot + side * (0.13f * sg * size) + Vector3.up * (0.34f * size) - n * _clingOut; }
            float quick = _clingV.x.magnitude / size, takes = Mathf.Lerp(0.3f, 0.15f, quick / 1.6f);
            for (int i = 0; i < 4; i++) if (!before || (_holdAt[i] - Home(i)).sqrMagnitude > 0.4f * size * size) _holdAt[i] = _holdFrom[i] = Home(i);
            if (_clingPair < 0)
            {
                // which pair is left furthest behind; standing still they come square again, unhurried
                float a = Mathf.Max((_holdAt[0] - Home(0)).magnitude, (_holdAt[3] - Home(3)).magnitude), b = Mathf.Max((_holdAt[1] - Home(1)).magnitude, (_holdAt[2] - Home(2)).magnitude);
                if (Mathf.Max(a, b) > (quick > 0.15f ? 0.09f : 0.06f) * size) { _clingPair = a >= b ? 0 : 1; _clingT = 0f; for (int i = 0; i < 4; i++) _holdFrom[i] = _holdAt[i]; }
            }
            float lift = 0f;
            if (_clingPair >= 0)
            {
                _clingT = Mathf.Min(1f, _clingT + dt / takes); float e = Mathf.SmoothStep(0f, 1f, _clingT); lift = Mathf.Sin(_clingT * Mathf.PI); lift *= lift;
                int h = _clingPair == 0 ? 0 : 1, f = _clingPair == 0 ? 3 : 2; var ahead = Vector3.ClampMagnitude(_clingV.x * (takes * (1f - _clingT + 0.5f)), 0.22f * size);
                _holdAt[h] = Vector3.Lerp(_holdFrom[h], Home(h) + ahead, e); _holdAt[f] = Vector3.Lerp(_holdFrom[f], Home(f) + ahead, e); if (_clingT >= 1f) { _clingPair = -1; }
            }
            // (faster than hands can follow, they slide)
            for (int i = 0; i < 4; i++) { var h = Home(i); _holdAt[i] = h + Vector3.ClampMagnitude(_holdAt[i] - h, (i < 2 ? 0.2f : 0.25f) * size); }
            for (int i = 0; i < 2; i++)
            {
                bool right = i == 1; if (Holding(right)) continue; var to = _holdAt[i] + n * (_clingPair == i ? 0.07f * size * lift : 0f);
                if (before && _errands[i].hand.on) _errands[i].last = owner.InverseTransformPoint(to); Send(right, to, 0.1f, -n, null, null, false);
            }
            for (int i = 0; i < 2; i++) _rungFoot[i] = _holdAt[2 + i] + n * (_clingPair == 1 - i ? 0.08f * size * lift : 0f);
        }

        void OnTheWall(Transform owner, float dt)
        {
            bool on = Time.frameCount - _clingFrame <= 1 && !Flopped && riding == null && !seated; _clingW = Mathf.MoveTowards(_clingW, on ? 1f : 0f, dt * (on ? 5f : 4f)); if (_clingW <= 0.001f || !_legs[0].Whole || !_legs[1].Whole) return;
            float w = Mathf.SmoothStep(0f, 1f, _clingW); _hips.position -= owner.up * (0.04f * Size * w);
            // on the balls of the feet, the toes up along the wall
            var toes = (-_clingN + Vector3.up * 0.75f).normalized; var q = Quaternion.LookRotation(toes, _clingN * 0.75f + Vector3.up);
            for (int i = 0; i < 2; i++) FootTo(i, _rungFoot[i] - toes * _ball[i] + (_clingN * 0.75f + Vector3.up).normalized * (_ankle[i] * 0.6f), q * _footRest[i], w, (-_clingN * 0.4f + owner.right * (i == 0 ? -0.8f : 0.8f)).normalized, owner);
        }
    }
}
