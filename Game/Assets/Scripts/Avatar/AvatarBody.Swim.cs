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
        bool _swam; float _swimW, _swimGo, _swimTilt; Vector3 _swimOff;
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
            _hips.rotation = Quaternion.AngleAxis(_swimTilt * w, owner.right) * _hips.rotation;
            var want = owner.position + Vector3.up * (EyeHeight - 0.07f * EyeHeight / 1.45f);
            _hips.position += (want - _head.position) * w;
        }
    }
}
