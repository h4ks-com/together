using UnityEngine;

namespace Together.Avatars
{
    public partial class AvatarBody
    {
        /// <summary>In the water: lying along the way they swim, or treading water where they are.</summary>
        [System.NonSerialized] public bool swimming;
        /// <summary>How fast through the water, up and down as well (m/s).</summary>
        [System.NonSerialized] public float swimSpeed;
        static readonly int SwimState = Animator.StringToHash("Swim"), SwimId = Animator.StringToHash("SwimSpeed");
        bool _swam; float _swimW, _swimGo, _swimTilt; Vector3 _swimOff; Together.Moving.Spring _swimRoll, _swimNod;
        /// <summary>0 to 1: how much of the swimming pose is on.</summary>
        public float SwimWeight => _swimW;

        void SwimDrive()
        {
            if (swimming != _swam)
            {
                _swam = swimming;
                if (Animator.HasState(0, SwimState)) Animator.CrossFadeInFixedTime(swimming ? "Swim" : "Move", swimming ? 0.3f : 0.35f);
                _lasting = null;
            }
            if (swimming) Animator.SetFloat(SwimId, swimSpeed, 0.18f, Time.deltaTime);
        }

        /// <summary>The swimming animation is laid about the head: the eyes stay where the swimmer's are and the body
        /// trails out behind, tipped down or up the way they are going.</summary>
        void SwimPose()
        {
            _swimW = Mathf.MoveTowards(_swimW, swimming ? 1f : 0f, Time.deltaTime * 3.2f);
            _swimGo = Mathf.Lerp(_swimGo, swimming ? Mathf.Clamp01(swimSpeed / 1.1f) : 0f, 1f - Mathf.Exp(-4f * Time.deltaTime));
            if (_swimW <= 0f || _hips == null || _head == null) { _swimOff = Vector3.zero; return; }
            var owner = transform.parent != null ? transform.parent : transform;
            float w = Mathf.SmoothStep(0, 1, _swimW);
            _swimTilt = Mathf.Lerp(_swimTilt, Mathf.Clamp(pitch, -75f, 80f) * _swimGo, 1f - Mathf.Exp(-5f * Time.deltaTime));
            // the body rolls after the arm that reaches, and into a turn; treading water it hangs and drifts a little
            float reach = _arms != null && _arms[0].Whole && _arms[1].Whole ? Vector3.Dot(_arms[1].hand.position - _arms[0].hand.position, owner.forward) / (0.6f * Size) : 0f;
            _swimRoll.To(Mathf.Clamp(reach, -1f, 1f) * 9f * _swimGo + Mathf.Clamp(_yawRate * 0.11f, -16f, 16f) + (1f - _swimGo) * 2.5f * Wander(16, 0.17f), 1.1f, 0.85f, Time.deltaTime); _swimNod.To((1f - _swimGo) * 3f * Wander(17, 0.21f), 0.8f, 1f, Time.deltaTime);
            _hips.rotation = Quaternion.AngleAxis(-_swimRoll.x * w, owner.forward) * Quaternion.AngleAxis((_swimTilt + _swimNod.x) * w, owner.right) * _hips.rotation; if (_head != null) _head.rotation = Quaternion.AngleAxis(_swimRoll.x * 0.6f * w, owner.forward) * _head.rotation;
            var want = owner.position + Vector3.up * (EyeHeight - 0.07f * EyeHeight / 1.45f);
            _hips.position += (want - _head.position) * w;
        }
    }
}
