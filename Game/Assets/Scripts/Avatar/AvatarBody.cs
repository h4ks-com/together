using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UniVRM10;
using UnityEngine;

namespace Together.Avatars
{
    /// <summary>
    /// A loaded VRM model, moved by real animation (idle, walk, jog, sit down, sitting, stand up) through Unity's
    /// humanoid retargeting. Retargeting maps the animation onto each model's own skeleton, however that model was
    /// built (VRoid, VRM 0.x, VRM 1.0, models facing either way), so every avatar moves correctly.
    /// The head and neck then turn to look where the owner looks.
    /// </summary>
    public class AvatarBody : MonoBehaviour
    {
        public Vrm10Instance Vrm { get; private set; }
        public Animator Animator { get; private set; }
        public float EyeHeight { get; private set; } = 1.45f;
        public float HipHeight { get; private set; } = 0.85f;

        // set by whoever owns this body
        public float speed;         // metres per second along the ground
        public float pitch;         // degrees, + looks down
        public bool seated;
        public bool hideHeadForOwner;

        Transform _head, _neck, _hips;
        static RuntimeAnimatorController _motion;
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int SeatedId = Animator.StringToHash("Seated");

        /// <summary>Loads a VRM (0.x or 1.0) from its bytes. Returns null and reports why if it isn't a usable model.</summary>
        public static async Task<AvatarBody> LoadAsync(byte[] bytes, string label)
        {
            try
            {
                // no control rig: the animation system drives the model's real bones and does the retargeting itself
                // The loader converts older VRM 0.x files in place, rewriting the very bytes it is given. Always hand it a
                // copy: the caller keeps the original to send to other players, and a half-converted file loads twisted.
                var vrm = await Vrm10.LoadBytesAsync((byte[])bytes.Clone(), canLoadVrm0X: true, controlRigGenerationOption: ControlRigGenerationOption.None, showMeshes: true);
                if (vrm == null) return null;
                vrm.gameObject.name = "Avatar (" + label + ")";
                AvatarProbe.Stage(vrm.gameObject, label, "1 just loaded, nothing touched");
                var body = vrm.gameObject.AddComponent<AvatarBody>();
                body.Vrm = vrm;
                body.Animator = vrm.GetComponent<Animator>();
                if (body.Animator == null || body.Animator.avatar == null || !body.Animator.avatar.isHuman)
                {
                    Debug.LogWarning($"[Avatar] {label} has no humanoid skeleton; it will stand still");
                }
                else
                {
                    var head = body.Animator.GetBoneTransform(HumanBodyBones.Head);
                    var hips = body.Animator.GetBoneTransform(HumanBodyBones.Hips);
                    body._head = head;
                    body._hips = hips;
                    body._neck = body.Animator.GetBoneTransform(HumanBodyBones.Neck);
                    if (head != null) body.EyeHeight = head.position.y - vrm.transform.position.y + 0.07f;
                    if (hips != null) body.HipHeight = hips.position.y - vrm.transform.position.y;
                    if (_motion == null) _motion = Resources.Load<RuntimeAnimatorController>("AvatarMotion");
                    body.Animator.runtimeAnimatorController = _motion;
                    body.Animator.applyRootMotion = false;
                    body.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    body.Animator.updateMode = AnimatorUpdateMode.Normal;
                }
                AvatarProbe.Stage(vrm.gameObject, label, "2 animation controller assigned");
                foreach (var r in vrm.GetComponentsInChildren<Renderer>(true))
                {
                    r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
                    if (r is SkinnedMeshRenderer s) s.updateWhenOffscreen = true;
                }
                return body;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Avatar] could not load {label}: {e.Message}");
                return null;
            }
        }

        // ------------------------------------------------------------------ emotes

        static readonly HashSet<string> Lasting = new HashSet<string> { "dance", "chat_away", "crouch", "kneel", "faint" };
        string _lasting, _gesture;
        float _gestureT;

        /// <summary>Plays an emote (from Controls.Emotes). Wave, nod and shake are made here from the arm and head bones;
        /// the rest are animations. Lasting ones (dancing, crouching, fainting) end when the player moves.</summary>
        public void PlayEmote(string name)
        {
            if (seated || string.IsNullOrEmpty(name)) return;
            string id = name.Replace(' ', '_');
            if (id == "wave" || id == "nod" || id == "shake_head") { _gesture = id; _gestureT = 0; return; }
            if (Animator == null || Animator.runtimeAnimatorController == null) return;
            int hash = Animator.StringToHash("Emote_" + id);
            if (!Animator.HasState(0, hash)) { Debug.LogWarning("[Avatar] no emote " + id); return; }
            Animator.CrossFadeInFixedTime(hash, 0.2f);
            _lasting = Lasting.Contains(id) ? id : null;
        }

        void Update()
        {
            if (Animator == null || Animator.runtimeAnimatorController == null) return;
            if (_lasting != null && (speed > 0.4f || seated))
            {
                Animator.CrossFadeInFixedTime("Move", 0.25f);
                _lasting = null;
            }
            Animator.SetFloat(SpeedId, seated ? 0f : speed, 0.12f, Time.deltaTime);
            Animator.SetBool(SeatedId, seated);
        }

        HumanPoseHandler _pose;
        HumanPose _humanPose;
        static Dictionary<string, int> _muscleIndex;

        /// <summary>Blends one humanoid muscle towards a value (-1..1), by weight w.</summary>
        void Muscle(string name, float value, float w)
        {
            if (_muscleIndex == null)
            {
                _muscleIndex = new Dictionary<string, int>();
                for (int i = 0; i < HumanTrait.MuscleCount; i++) _muscleIndex[HumanTrait.MuscleName[i]] = i;
            }
            if (!_muscleIndex.TryGetValue(name, out int k) || _humanPose.muscles == null || k >= _humanPose.muscles.Length) return;
            _humanPose.muscles[k] = Mathf.Lerp(_humanPose.muscles[k], value, w);
        }

        /// <summary>Turns a bone so the direction it points (towards its child) moves towards a wanted direction, by weight w.</summary>
        static void Aim(Transform bone, Vector3 pointing, Vector3 want, float w)
        {
            if (pointing.sqrMagnitude < 1e-6f) return;
            var turn = Quaternion.FromToRotation(pointing.normalized, want);
            bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, w) * bone.rotation;
        }

        void Gesture()
        {
            if (_gesture == null || Animator == null) return;
            _gestureT += Time.deltaTime;
            float length = _gesture == "wave" ? 2.4f : 1.6f;
            if (_gestureT > length) { _gesture = null; return; }
            float w = Mathf.SmoothStep(0, 1, Mathf.Clamp01(_gestureT / 0.3f)) * Mathf.SmoothStep(0, 1, Mathf.Clamp01((length - _gestureT) / 0.35f));
            if (_gesture == "wave")
            {
                // A friendly wave, set in Unity's humanoid muscle space so every avatar's arm moves the same way:
                // upper arm lifted out to the side, elbow bent so the forearm stands up, the forearm rocking side to
                // side from the elbow (the upper arm's twist), and the hand following a little behind.
                // Aim the bones at where a waving arm is: the upper arm out to the side and a little up and forward,
                // the forearm standing upright and rocking side to side (towards the head and away), the hand open
                // to the front. Aiming by direction works the same whatever way each avatar's bones are built.
                var upper = Animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                var lower = Animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                var hand = Animator.GetBoneTransform(HumanBodyBones.RightHand);
                if (upper == null || lower == null || hand == null) return;
                Vector3 right = transform.right, up = transform.up, fwd = transform.forward;
                float rock = Mathf.Sin(_gestureT * 8f);
                Vector3 upperWant = (right * 0.9f + up * 0.32f + fwd * 0.28f).normalized;
                Vector3 lowerWant = (up * 1f + right * (0.12f + rock * 0.42f) + fwd * 0.12f).normalized;
                Aim(upper, lower.position - upper.position, upperWant, w);
                Aim(lower, hand.position - lower.position, lowerWant, w);
                // the palm faces forward: turn the hand so its back faces the player's own face
                var fingers = Animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
                if (fingers != null) Aim(hand, fingers.position - hand.position, (lowerWant + up * 0.2f).normalized, w);
            }
            else if (_head != null)
            {
                var axis = _gesture == "nod" ? transform.right : transform.up;
                float amp = _gesture == "nod" ? 14f : 22f;
                _head.rotation = Quaternion.AngleAxis(Mathf.Sin(_gestureT * (_gesture == "nod" ? 8f : 10f)) * amp * w, axis) * _head.rotation;
            }
        }

        float _drop, _dropApplied;

        void LateUpdate()
        {
            // Sitting: whoever owns this body puts it at the seat's surface, but the sitting animation is made for a
            // figure standing on the floor in front of a chair. Lower the model so its hips rest on the seat (feet
            // then reach down to the floor, as they would).
            float want = 0f;
            if (seated && _hips != null)
            {
                float hipsUp = _hips.position.y - transform.position.y;      // how high the animation holds the hips
                want = -(hipsUp - 0.11f * (HipHeight / 0.85f));                // leave the thickness of a thigh above the seat
            }
            _drop = Mathf.Lerp(_drop, want, 1f - Mathf.Exp(-9f * Time.deltaTime));
            if (!Mathf.Approximately(_drop, _dropApplied))
            {
                transform.localPosition += new Vector3(0, _drop - _dropApplied, 0);
                _dropApplied = _drop;
            }

            // look up and down: turn the neck and head about the body's own left-right axis, after the animation,
            // so it works the same on every skeleton
            if (_head != null && Mathf.Abs(pitch) > 0.01f)
            {
                var axis = transform.right;      // turning about +right by a positive angle tips the face down, matching the camera
                float p = Mathf.Clamp(pitch, -70f, 70f);
                if (_neck != null) _neck.rotation = Quaternion.AngleAxis(p * 0.4f, axis) * _neck.rotation;
                _head.rotation = Quaternion.AngleAxis(p * 0.6f, axis) * _head.rotation;
            }
            Gesture();
            // the owner looks out from inside the head, so their own copy hides it
            if (_head != null) _head.localScale = hideHeadForOwner ? Vector3.one * 0.0001f : Vector3.one;
        }
    }
}
