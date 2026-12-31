using UnityEngine;

namespace Together.Avatars
{
    /// <summary>
    /// People far off. Everything a body does over its animation (breath, feet on the ground, swinging arms) is worked out every frame near by,
    /// every second frame from 25 meters and every third from 45, each body in its own turn; in between, what it came to is carried on over
    /// the animation, which itself runs every frame, and eased from one to the next, so nobody moves by jerks. Whoever is busy with something that has to be
    /// exact (riding, climbing, working with their hands, sitting down, falling) is done in full wherever they are.
    /// </summary>
    public partial class AvatarBody
    {
        /// <summary>For this class only: time as this body has it. Worked out every third frame, three frames have gone by since the last time.</summary>
        static class Time
        {
            internal static float Passed = -1f;
            public static float deltaTime => Passed >= 0f ? Passed : UnityEngine.Time.deltaTime;
            public static float time => UnityEngine.Time.time;
            public static float unscaledTime => UnityEngine.Time.unscaledTime;
            public static float unscaledDeltaTime => UnityEngine.Time.unscaledDeltaTime;
            public static float realtimeSinceStartup => UnityEngine.Time.realtimeSinceStartup;
            public static int frameCount => UnityEngine.Time.frameCount;
        }

        static readonly HumanBodyBones[] FarOnes =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head,
            HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
        };
        Transform[] _farBones; Quaternion[] _farClip, _farTo, _farNow; Vector3 _farHipsTo, _farHipsNow; float _farW, _owed; int _turn;

        /// <summary>How many frames one working out lasts for this body, as far off as it is.</summary>
        int Lasts()
        {
            if (mine || ownerCamera != null || _hips == null || _arms == null || !_living || Animator == null || !Animator.isHuman || Flopped || Rising || airborne || swimming || flying || carried || riding != null || _rideW > 0f || _climbW > 0f || _clingW > 0f || _haulT >= 0f || _sitT < 1f
                || handstand > 0f || hugging != null || _hugW > 0f || _swimW > 0f || _flyW > 0f || _airW > 0f || HandsBusy || leftFoot.on || rightFoot.on || tumble != Quaternion.identity || _inMirror || Occupied(rightHand) || Occupied(leftHand) || _errands != null && (Occupied(_errands[0].hand) || Occupied(_errands[1].hand)) || Time.frameCount - _stanceFrame < 30 || Time.frameCount - _watchFrame < 30) return 1;
            Detail(); float far = (_camAt - transform.position).magnitude * _camZoom / Mathf.Max(1f, Size); return far < 25f ? 1 : far < 45f ? 2 : 3;
        }

        bool _wide = true, _boxed;
        /// <summary>How big a space each part of somebody else's body is taken to fill: once and for all as far as they can reach, not measured anew at every frame. So what is behind the
        /// camera is neither measured nor bent. (Lying limp, a body may be somewhere else than where it stands: then it is measured, as it was.)</summary>
        void Boxes()
        {
            bool wide = Flopped || Rising || UnityEngine.Time.time < _exactTo; if (_boxed && wide == _wide) return; _boxed = true; _wide = wide; _wideAt = UnityEngine.Time.frameCount; float r = 0.95f * (EyeHeight > 0.2f ? EyeHeight * 1.08f : 1.6f) * Mathf.Max(0.01f, Mathf.Abs(transform.lossyScale.y));      // (from their hips: up to a raised hand, down to their toes)
            foreach (var s in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (s.sharedMesh == null || s.GetComponentInParent<AvatarBody>() != this) continue; if (wide) { s.updateWhenOffscreen = true; continue; }
                var by = s.rootBone != null ? s.rootBone : s.transform; var z = by.lossyScale; float big = Mathf.Max(1e-4f, Mathf.Min(Mathf.Abs(z.x), Mathf.Min(Mathf.Abs(z.y), Mathf.Abs(z.z))));
                var mid = s.bounds.center; if ((mid - _hips.position).sqrMagnitude > r * r) mid = _hips.position;      // (its middle stays where it was: what can be seen through is drawn in the order of the middles)
                s.updateWhenOffscreen = false; s.localBounds = new Bounds(by.InverseTransformPoint(mid), Vector3.one * (2f * r / big));
            }
        }

        float _exactTo; int _wideAt;
        /// <summary>For who wants to know how far the body really reaches (a hat, for the top of the hair): true once each part's bounds are its true ones, some frames after the first asking.</summary>
        internal bool Exact()
        {
            if (mine || ownerCamera != null || !_boxed) return true; _exactTo = UnityEngine.Time.time + 0.3f; return _wide && UnityEngine.Time.frameCount - _wideAt >= 3;
        }

        static bool Occupied(HandControl c) => c.on || c.weight > 0.001f;

        /// <summary>For checking (-tg-bodycost): what all bodies' working out took, on the stopwatch's own scale.</summary>
        internal static bool Timed; internal static long Took;
        void LateUpdate() { using var tookHere = Hitches.Took("bodies: posing"); if (!Timed) { Late(); return; } long t = System.Diagnostics.Stopwatch.GetTimestamp(); Late(); Took += System.Diagnostics.Stopwatch.GetTimestamp() - t; }
        void Late()
        {
            int every = Lasts(); float dt = UnityEngine.Time.deltaTime; _owed += dt; if (!mine && ownerCamera == null && _living && _hips != null) Boxes();
            if (every == 1 && _farW <= 0f) { InFull(); return; }
            if (_farBones == null)
            {
                _farBones = new Transform[FarOnes.Length]; _farClip = new Quaternion[FarOnes.Length]; _farTo = new Quaternion[FarOnes.Length]; _farNow = new Quaternion[FarOnes.Length]; for (int i = 0; i < FarOnes.Length; i++) _farBones[i] = Bone(FarOnes[i]);
            }
            bool first = _farW <= 0f, now = first || every == 1 || ++_turn >= every; _farW = every > 1 ? 1f : Mathf.MoveTowards(_farW, 0f, dt * 5f); if (_turn > every) _turn = Mathf.Abs(GetInstanceID()) % every;
            var clipHips = _hips.localPosition; for (int i = 0; i < _farBones.Length; i++) if (_farBones[i] != null) _farClip[i] = _farBones[i].localRotation;
            if (now)
            {
                _turn = first ? Mathf.Abs(GetInstanceID()) % every : 0; InFull(); if (Flopped) { _farW = 0f; return; }
                for (int i = 0; i < _farBones.Length; i++) if (_farBones[i] != null) _farTo[i] = Quaternion.Inverse(_farClip[i]) * _farBones[i].localRotation; _farHipsTo = _hips.localPosition - clipHips;
                if (first) { for (int i = 0; i < _farTo.Length; i++) _farNow[i] = _farTo[i]; _farHipsNow = _farHipsTo; return; }
            }
            if (every == 1 && _farW <= 0f) return;
            float k = 1f - Mathf.Exp(-(every == 1 ? 30f : 18f) * dt);
            for (int i = 0; i < _farBones.Length; i++) if (_farBones[i] != null) { _farNow[i] = Quaternion.Slerp(_farNow[i], _farTo[i], k); _farBones[i].localRotation = _farClip[i] * _farNow[i]; }
            _farHipsNow = Vector3.Lerp(_farHipsNow, _farHipsTo, k); _hips.localPosition = clipHips + _farHipsNow;
        }

        void InFull() { Time.Passed = _owed; _owed = 0f; try { Pose(); } finally { Time.Passed = -1f; } }
    }
}
