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
        /// <summary>The way they walk: 0 the plain walk, 1 soft and feminine, 2 cute and bouncy, 3 catwalk strut (each
        /// with its own standing pose and run).</summary>
        public int walk;
        public bool hideHeadForOwner;
        /// <summary>The owner's first-person camera. When the body leans over (reaching down), the camera goes with the
        /// head and leans too, instead of staying upright above a headless bending body.</summary>
        public Transform ownerCamera;
        float _lean;
        Vector3 _eyeLocal;
        bool _hasEye;

        Transform _head, _neck, _hips;
        static RuntimeAnimatorController _motion;
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int SeatedId = Animator.StringToHash("Seated");
        static readonly int StyleId = Animator.StringToHash("Style");
        public static readonly string[] Walks = { "The usual", "Soft and feminine", "Cute and bouncy", "Catwalk strut" };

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
                    // the model arrives standing with flat, open hands: remember each finger like that, as "open"
                    foreach (var set in new[] { RightFingers, LeftFingers })
                        foreach (var finger in set)
                            foreach (var joint in finger)
                            {
                                var t = body.Animator.GetBoneTransform(joint);
                                if (t != null) body._openFingers[t] = t.localRotation;
                            }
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

        // ------------------------------------------------------------------ the face

        string _face = "neutral";
        float _faceUntil, _blinkAt, _blinkFor;
        readonly float[] _faceNow = new float[5];
        static readonly string[] FaceNames = { "happy", "angry", "sad", "relaxed", "surprised" };

        /// <summary>Shows a feeling on the face for a while: happy, angry, sad, relaxed, surprised; "sleep" shuts the eyes;
        /// "neutral" clears it.</summary>
        /// <summary>Posing for a selfie someone's game is taking for this avatar: the head and eyes turn to this point (the
        /// lens) and the right hand holds the phone up at photoHand. Null when not posing.</summary>
        public Vector3? photoFocus, photoHand;
        bool _hadPhotoHand;

        public void SetFace(string name, float seconds)
        {
            _face = string.IsNullOrEmpty(name) ? "neutral" : name.ToLowerInvariant();
            _faceUntil = Time.time + Mathf.Max(0.5f, seconds);
        }

        // ------------------------------------------------------------------ eye contact

        public static readonly List<AvatarBody> All = new List<AvatarBody>();
        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);

        Transform _gaze;
        Vector3 _gazePos;
        AvatarBody _meeting;           // whose eyes these are meeting (null: nobody)
        float _turnYaw, _turnPitch;     // how far the head is turned towards them, on top of the body

        /// <summary>Where this avatar's eyes are (a little above the head joint).</summary>
        public Vector3 EyesWorld
        {
            get
            {
                var owner = transform.parent != null ? transform.parent : transform;
                return _head != null ? _head.position + owner.up * (0.07f * Mathf.Clamp(EyeHeight / 1.45f, 0.5f, 1.8f)) : owner.position + Vector3.up * EyeHeight;
            }
        }

        /// <summary>The eyes look where the person is looking. If someone else's face is near the middle of their view,
        /// the eyes go to that face, and the head turns a little to meet it: two people facing each other look at each other.</summary>
        void Gaze()
        {
            if (Vrm == null || _head == null) return;
            if (_gaze == null)
            {
                _gaze = new GameObject("Gaze").transform;
                _gaze.SetParent(transform, false);
                Vrm.LookAtTargetType = VRM10ObjectLookAt.LookAtTargetTypes.SpecifiedTransform;
                Vrm.LookAtTarget = _gaze;
                _gazePos = EyesWorld + transform.forward * 2f;
            }
            var owner = transform.parent != null ? transform.parent : transform;
            var eyes = EyesWorld;
            var view = Quaternion.AngleAxis(Mathf.Clamp(pitch, -70f, 70f), owner.right) * owner.forward;
            AvatarBody best = null;
            float bestAngle = 30f;
            foreach (var o in All)
            {
                if (o == null || o == this || o._head == null || !o.isActiveAndEnabled) continue;
                var to = o.EyesWorld - eyes;
                float d = to.magnitude;
                if (d < 0.3f || d > 8f) continue;
                float a = Vector3.Angle(view, to) - (o == _meeting ? 8f : 0f);      // (a little reluctant to look away again)
                if (a < bestAngle) { bestAngle = a; best = o; }
            }
            _meeting = best;
            var target = best != null ? best.EyesWorld : eyes + view * 2.5f;
            if (photoFocus.HasValue) { best = null; target = photoFocus.Value; }
            _gazePos = Vector3.Lerp(_gazePos, target, 1f - Mathf.Exp(-12f * Time.deltaTime));
            _gaze.position = _gazePos;

            // the head turns some of the way towards them (not the owner's own: their view is the camera)
            float wantYaw = 0f, wantPitch = 0f;
            if (best != null && !hideHeadForOwner && !seated)
            {
                var to = best.EyesWorld - eyes;
                var flatTo = Vector3.ProjectOnPlane(to, owner.up);
                wantYaw = Mathf.Clamp(Vector3.SignedAngle(owner.forward, flatTo, owner.up), -40f, 40f) * 0.75f;
                float upAngle = -Mathf.Atan2(Vector3.Dot(to, owner.up), flatTo.magnitude) * Mathf.Rad2Deg;      // + is down, like pitch
                wantPitch = Mathf.Clamp(upAngle - Mathf.Clamp(pitch, -70f, 70f), -30f, 30f) * 0.8f;
            }
            if (photoFocus.HasValue)
            {
                // posing for a selfie: the whole face turns to the lens, not just some of the way
                var to = photoFocus.Value - eyes;
                var flatTo = Vector3.ProjectOnPlane(to, owner.up);
                wantYaw = Mathf.Clamp(Vector3.SignedAngle(owner.forward, flatTo, owner.up), -60f, 60f);
                float upAngle = -Mathf.Atan2(Vector3.Dot(to, owner.up), flatTo.magnitude) * Mathf.Rad2Deg;
                wantPitch = Mathf.Clamp(upAngle - Mathf.Clamp(pitch, -70f, 70f), -80f, 80f);
            }
            float k = 1f - Mathf.Exp((photoFocus.HasValue ? -14f : -6f) * Time.deltaTime);
            _turnYaw = Mathf.Lerp(_turnYaw, wantYaw, k);
            _turnPitch = Mathf.Lerp(_turnPitch, wantPitch, k);
        }

        void Faces()
        {
            if (Vrm == null || Vrm.Runtime == null) return;
            var ex = Vrm.Runtime.Expression;
            string want = Time.time < _faceUntil ? _face : "neutral";
            var keys = new[] { UniVRM10.ExpressionKey.Happy, UniVRM10.ExpressionKey.Angry, UniVRM10.ExpressionKey.Sad, UniVRM10.ExpressionKey.Relaxed, UniVRM10.ExpressionKey.Surprised };
            for (int i = 0; i < 5; i++)
            {
                _faceNow[i] = Mathf.MoveTowards(_faceNow[i], want == FaceNames[i] ? 1f : 0f, Time.deltaTime * 3f);
                ex.SetWeight(keys[i], _faceNow[i]);
            }
            // eyes: shut while asleep, otherwise a blink every few seconds
            float blink = 0f;
            if (want == "sleep") blink = 1f;
            else
            {
                if (Time.time > _blinkAt) { _blinkAt = Time.time + UnityEngine.Random.Range(2.2f, 6f); _blinkFor = 0.13f; }
                if (_blinkFor > 0) { _blinkFor -= Time.deltaTime; blink = 1f; }
            }
            ex.SetWeight(UniVRM10.ExpressionKey.Blink, blink);
        }

        void Update()
        {
            Faces();
            if (Animator == null || Animator.runtimeAnimatorController == null) return;
            if (_lasting != null && (speed > 0.4f || seated))
            {
                Animator.CrossFadeInFixedTime("Move", 0.25f);
                _lasting = null;
            }
            Animator.SetFloat(SpeedId, seated ? 0f : speed, 0.12f, Time.deltaTime);
            Animator.SetBool(SeatedId, seated);
            Animator.SetFloat(StyleId, Mathf.Clamp(walk, 0, Walks.Length - 1));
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

        // ------------------------------------------------------------------ hands moved by the player

        /// <summary>One hand under the player's control. Set by whoever owns this body (Hands for me, the network for
        /// others): on, where the hand should be, and how closed it is (0 open, 1 a fist). Where is measured from
        /// the middle of the shoulders in the player's own space (x right, y up, z forward), in units of a standard
        /// arm (StandardArm metres): each avatar scales it by its own arm, so small and tall avatars both reach.</summary>
        public class HandControl
        {
            public bool on;
            public Vector3 local;
            public float grip;
            /// <summary>Holding a tool: the exact point in the world the palm goes to (instead of local). Kept apart from
            /// local because a world point turned into shoulder space chases the body as it bends to reach: it shook.</summary>
            public Vector3? worldTarget;
            /// <summary>The way the held thing runs through the fist (towards the thumb): the hand turns to wrap round it.</summary>
            public Vector3? along;
            /// <summary>Don't bend over or crouch to reach (carrying something at your side while walking).</summary>
            public bool noBend;
            internal float weight, gripNow;
            internal Vector3 world;
            internal bool started;
            /// <summary>For checking: the arm's length, how far the target was from the shoulder, and how far the
            /// wrist ended up from the target right after reaching (last frame).</summary>
            public float armLength, targetDistance, miss, missMid;
        }

        public readonly HandControl rightHand = new HandControl(), leftHand = new HandControl();

        /// <summary>The arm length hand positions are written for; each avatar scales them by its own.</summary>
        public const float StandardArm = 0.55f;

        /// <summary>The other way round: the hand control position that would put the hand at this point.</summary>
        public Vector3 HandOffsetFor(Vector3 world)
        {
            var owner = transform.parent != null ? transform.parent : transform;
            var zero = HandTargetWorld(Vector3.zero);
            var unit = (HandTargetWorld(Vector3.forward) - zero).magnitude;
            return Quaternion.Inverse(owner.rotation) * (world - zero) / Mathf.Max(unit, 1e-4f);
        }

        /// <summary>Where a hand control position is in the world, on this avatar.</summary>
        public Vector3 HandTargetWorld(Vector3 fromShoulders)
        {
            var owner = transform.parent != null ? transform.parent : transform;
            if (Animator == null || !Animator.isHuman) return owner.TransformPoint(new Vector3(0, EyeHeight - 0.25f, 0) + fromShoulders);
            var ru = Animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var lu = Animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var rl = Animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var rh = Animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (ru == null || lu == null || rl == null || rh == null) return owner.TransformPoint(new Vector3(0, EyeHeight - 0.25f, 0) + fromShoulders);
            float arm = (rl.position - ru.position).magnitude + (rh.position - rl.position).magnitude;
            var mid = (ru.position + lu.position) * 0.5f;
            return mid + owner.rotation * (fromShoulders * (arm / StandardArm));
        }

        /// <summary>Where a hand really is now (its palm), or null if the model has no such bone.</summary>
        public Vector3? HandPosition(bool right)
        {
            if (Animator == null) return null;
            var hand = Animator.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            var mid = Animator.GetBoneTransform(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
            if (hand == null) return null;
            return mid != null ? Vector3.Lerp(hand.position, mid.position, 0.6f) : hand.position;
        }

        float _bend;
        /// <summary>For checking: how far the body is bent forward to reach (degrees).</summary>
        public float BendNow => _bend;

        /// <summary>For checking: how far the middle fingertip joint is from the wrist, in lengths of the palm
        /// (about 1.8 with the hand flat open, under 1 in a fist).</summary>
        public float FingerSpread(bool right)
        {
            if (Animator == null) return -1;
            var hand = Animator.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            var knuckle = Animator.GetBoneTransform(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
            var tip = Animator.GetBoneTransform(right ? HumanBodyBones.RightMiddleDistal : HumanBodyBones.LeftMiddleDistal);
            if (hand == null || knuckle == null || tip == null) return -1;
            return (tip.position - hand.position).magnitude / Mathf.Max((knuckle.position - hand.position).magnitude, 1e-4f);
        }

        void ArmsAndHands()
        {
            if (Animator == null || !Animator.isHuman) return;
            var owner = transform.parent != null ? transform.parent : transform;
            // posing for a selfie: the right hand holds the phone up where the picture is taken from
            if (photoHand.HasValue) { rightHand.on = true; rightHand.worldTarget = photoHand; rightHand.grip = 0.55f; rightHand.noBend = true; }
            else if (_hadPhotoHand) { rightHand.on = false; rightHand.worldTarget = null; rightHand.noBend = false; }
            _hadPhotoHand = photoHand.HasValue;
            // where each hand is going, measured from the shoulders as they stand (before any bending)
            Target(rightHand);
            Target(leftHand);
            // reaching low or far: bend forward at the waist, just as far as it takes to bring the shoulder within reach
            // of the hand's target (up to 80 degrees, enough to touch the floor)
            float want = 0, wantCrouch = 0;
            var spineBone = Animator.GetBoneTransform(HumanBodyBones.Spine);
            if (spineBone != null)
                foreach (var (c, isRight) in new[] { (rightHand, true), (leftHand, false) })
                {
                    if (c.weight <= 0.001f || !c.on || c.noBend) continue;
                    var up =Animator.GetBoneTransform(isRight ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
                    var lo = Animator.GetBoneTransform(isRight ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
                    var palm = HandPosition(isRight);
                    if (up == null || lo == null || !palm.HasValue) continue;
                    float reach = ((lo.position - up.position).magnitude + (palm.Value - lo.position).magnitude) * 0.92f;
                    // only for reaching down (a target well below the shoulder): reaching up or out just stretches the arm
                    if (c.world.y > up.position.y - reach * 0.5f) continue;
                    var pivot = spineBone.position;
                    float need = 0f, nearest = float.MaxValue;
                    for (float ang = 0; ang <= 65f; ang += 5f)
                    {
                        var shoulder = pivot + Quaternion.AngleAxis(ang, owner.right) * (up.position - pivot);
                        float dist = (c.world - shoulder).magnitude;
                        if (dist <= reach) { need = ang; break; }
                        if (dist < nearest) { nearest = dist; need = ang; }      // can't quite get there: as near as bending gets
                    }
                    want = Mathf.Max(want, need * Mathf.SmoothStep(0, 1, c.weight));
                    // still short after bending as far as a back goes: the knees do the rest (down to the floor)
                    if (nearest < float.MaxValue && nearest > reach) wantCrouch = Mathf.Max(wantCrouch, (nearest - reach) * 1.2f * Mathf.SmoothStep(0, 1, c.weight));
                }
            Crouch(wantCrouch, owner);
            _bend = Mathf.Lerp(_bend, want, 1f - Mathf.Exp(-8f * Time.deltaTime));
            if (_bend > 0.1f && !seated)
            {
                var spine = Animator.GetBoneTransform(HumanBodyBones.Spine);
                var chest = Animator.GetBoneTransform(HumanBodyBones.Chest);
                if (spine != null) spine.rotation = Quaternion.AngleAxis(_bend * (chest != null ? 0.6f : 1f), owner.right) * spine.rotation;
                if (chest != null) chest.rotation = Quaternion.AngleAxis(_bend * 0.4f, owner.right) * chest.rotation;
            }
            Arm(rightHand, true, owner);
            Arm(leftHand, false, owner);
        }

        float _crouch;
        public float CrouchNow => _crouch;
        /// <summary>A measurement of the legs in the last squat (for the self-test).</summary>
        public string LegsNow { get; private set; } = "";

        /// <summary>Lowers the hips by bending the knees, feet staying where they stand.</summary>
        void Crouch(float want, Transform owner)
        {
            if (_hips == null || seated) { _crouch = 0; return; }
            float hipsUp = _hips.position.y - owner.position.y;
            want = Mathf.Clamp(want, 0f, Mathf.Max(0f, hipsUp * 0.78f));
            _crouch = Mathf.Lerp(_crouch, want, 1f - Mathf.Exp(-8f * Time.deltaTime));
            if (_crouch < 0.004f) return;
            var legs = new[]
            {
                (Animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg), Animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg), Animator.GetBoneTransform(HumanBodyBones.LeftFoot), -1f),
                (Animator.GetBoneTransform(HumanBodyBones.RightUpperLeg), Animator.GetBoneTransform(HumanBodyBones.RightLowerLeg), Animator.GetBoneTransform(HumanBodyBones.RightFoot), 1f),
            };
            var feet = new (Vector3 pos, Quaternion rot)[2];
            for (int i = 0; i < 2; i++) if (legs[i].Item3 != null) feet[i] = (legs[i].Item3.position, legs[i].Item3.rotation);
            // the hips go down and a little back, as they do when you squat
            _hips.position += Vector3.down * _crouch - owner.forward * (_crouch * 0.22f);
            for (int i = 0; i < 2; i++)
            {
                var (upper, lower, foot, sideSign) = legs[i];
                if (upper == null || lower == null || foot == null) continue;
                Vector3 S = upper.position, E = lower.position, F = foot.position;
                float a = (E - S).magnitude, b = (F - E).magnitude;
                if (a < 1e-4f || b < 1e-4f) continue;
                var toT = feet[i].pos - S;
                float d = Mathf.Clamp(toT.magnitude, Mathf.Abs(a - b) + 0.01f, a + b - 0.003f);
                var dir = toT.sqrMagnitude > 1e-8f ? toT.normalized : Vector3.down;
                // knees forward and turned out, further out the deeper the squat (as real knees go, over the toes)
                float deep = Mathf.Clamp01(_crouch / Mathf.Max(0.05f, hipsUp * 0.78f));
                // which side this leg is on is read from the body itself (its hip joint against the middle of the hips)
                float sideOf = Mathf.Sign(Vector3.Dot(S - _hips.position, owner.right));
                if (Mathf.Abs(Vector3.Dot(S - _hips.position, owner.right)) < 0.005f) sideOf = sideSign;
                var knee = Vector3.ProjectOnPlane(owner.forward + owner.right * (sideOf * Mathf.Lerp(0.35f, 0.75f, deep)), dir);
                if (knee.sqrMagnitude < 1e-6f) knee = owner.forward;
                knee.Normalize();
                float cosA = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
                var kneeWant = S + dir * (a * cosA) + knee * (a * Mathf.Sqrt(1f - cosA * cosA));
                // Each bone is turned with its hinge kept in hand: the thigh to point at the knee with the knee's hinge square
                // to the leg's plane, then the shin to point at the foot about that same hinge. (Turning a bone "the
                // shortest way" instead leaves its roll to chance, and near a fully bent knee the shin flipped round the
                // inside: the legs looked crossed.)
                var hinge = Vector3.Cross(dir, knee).normalized;
                if (hinge.sqrMagnitude < 0.5f) hinge = -owner.right;
                upper.rotation = Quaternion.LookRotation(kneeWant - S, hinge) * Quaternion.Inverse(Quaternion.LookRotation(E - S, -owner.right)) * upper.rotation;
                E = lower.position; F = foot.position;
                var toFoot = S + dir * d - E;
                if (toFoot.sqrMagnitude > 1e-8f && (F - E).sqrMagnitude > 1e-8f)
                    lower.rotation = Quaternion.LookRotation(toFoot, hinge) * Quaternion.Inverse(Quaternion.LookRotation(F - E, hinge)) * lower.rotation;
                foot.rotation = feet[i].rot;      // flat on the floor, as it was
            }
            if (legs[0].Item2 != null && legs[1].Item2 != null && legs[0].Item1 != null && legs[1].Item1 != null && legs[0].Item3 != null && legs[1].Item3 != null)
                LegsNow = $"across the body, left to right: hips {Vector3.Dot(legs[1].Item1.position - legs[0].Item1.position, owner.right):0.00} m apart, knees {Vector3.Dot(legs[1].Item2.position - legs[0].Item2.position, owner.right):0.00}, feet {Vector3.Dot(legs[1].Item3.position - legs[0].Item3.position, owner.right):0.00}; feet moved {(legs[0].Item3.position - feet[0].pos).magnitude:0.000} and {(legs[1].Item3.position - feet[1].pos).magnitude:0.000}";
        }

        void Target(HandControl c)
        {
            c.weight = Mathf.MoveTowards(c.weight, c.on ? 1f : 0f, Time.deltaTime * 5f);
            c.gripNow = Mathf.Lerp(c.gripNow, c.on ? c.grip : 0f, 1f - Mathf.Exp(-20f * Time.deltaTime));
            if (c.weight <= 0.001f) { c.started = false; return; }
            var want = c.worldTarget ?? HandTargetWorld(c.local);
            c.world = c.started && !c.worldTarget.HasValue ? Vector3.Lerp(c.world, want, 1f - Mathf.Exp(-12f * Time.deltaTime)) : want;
            c.started = true;
        }

        void Arm(HandControl c, bool right, Transform owner)
        {
            if (c.weight <= 0.001f) return;
            float w = Mathf.SmoothStep(0, 1, c.weight);

            var upper = Animator.GetBoneTransform(right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
            var lower = Animator.GetBoneTransform(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
            var hand = Animator.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            if (upper == null || lower == null || hand == null) return;

            // two-bone reach: the elbow goes where a real elbow would (down, out to the side, a little back), the
            // forearm then points the palm at the target (the palm, not the wrist: that's what you reach with).
            // Aimed by direction, so it works on every skeleton.
            Vector3 S = upper.position, E = lower.position, H = HandPosition(right) ?? hand.position;
            float a = (E - S).magnitude, b = (H - E).magnitude;
            if (a < 1e-4f || b < 1e-4f) return;
            var toT = c.world - S;
            float d = Mathf.Clamp(toT.magnitude, Mathf.Abs(a - b) + 0.01f, a + b - 0.005f);
            var dir = toT.sqrMagnitude > 1e-8f ? toT.normalized : owner.forward;
            var side = right ? owner.right : -owner.right;
            var bend = Vector3.ProjectOnPlane(-owner.up + side * 0.6f - owner.forward * 0.25f, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(-owner.up, dir);
            bend.Normalize();
            float cosA = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
            var elbowWant = S + dir * (a * cosA) + bend * (a * Mathf.Sqrt(1f - cosA * cosA));
            Aim(upper, E - S, (elbowWant - S).normalized, w);
            E = lower.position; H = HandPosition(right) ?? hand.position;
            c.missMid = (E - elbowWant).magnitude;
            Aim(lower, H - E, (S + dir * d - E).normalized, w);
            c.armLength = a + b;
            c.targetDistance = toT.magnitude;
            c.miss = ((HandPosition(right) ?? hand.position) - c.world).magnitude;

            // holding something: roll the hand about its own length (as a forearm turns) so the thing runs through the
            // fist the way it should: thumb towards `along`. Rolling about the line through the palm barely moves the palm.
            if (c.along.HasValue)
            {
                var idx = Animator.GetBoneTransform(right ? HumanBodyBones.RightIndexProximal : HumanBodyBones.LeftIndexProximal);
                var mid = Animator.GetBoneTransform(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
                var lit = Animator.GetBoneTransform(right ? HumanBodyBones.RightLittleProximal : HumanBodyBones.LeftLittleProximal);
                if (idx != null && mid != null && lit != null)
                {
                    var length = (mid.position - hand.position).normalized;
                    var thumbNow = Vector3.ProjectOnPlane(idx.position - lit.position, length);
                    var thumbWant = Vector3.ProjectOnPlane(c.along.Value, length);
                    if (thumbNow.sqrMagnitude > 1e-6f && thumbWant.sqrMagnitude > 1e-6f)
                        hand.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(thumbNow, thumbWant, length) * w, length) * hand.rotation;
                }
            }

            // the fingers: open (as the model was made, whatever the animation is doing with them), then closed by the grip
            foreach (var finger in right ? RightFingers : LeftFingers)
                foreach (var joint in finger)
                {
                    var t = Animator.GetBoneTransform(joint);
                    if (t != null && _openFingers.TryGetValue(t, out var open)) t.localRotation = Quaternion.Slerp(t.localRotation, open, w);
                }
            if (c.gripNow > 0.01f) CurlFingers(right, c.gripNow * w);
        }

        readonly Dictionary<Transform, Quaternion> _openFingers = new Dictionary<Transform, Quaternion>();

        static readonly HumanBodyBones[][] RightFingers =
        {
            new[] { HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal },
            new[] { HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal },
            new[] { HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal },
            new[] { HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal },
            new[] { HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal },
        };
        static readonly HumanBodyBones[][] LeftFingers =
        {
            new[] { HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal },
            new[] { HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal },
            new[] { HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal },
            new[] { HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal },
            new[] { HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.LeftThumbDistal },
        };

        /// <summary>Closes the fingers towards the palm, joint by joint, by g (0 open, 1 a fist). The palm's facing is
        /// worked out from the knuckles, so it works whatever way the model's finger bones are set up.</summary>
        void CurlFingers(bool right, float g)
        {
            var fingers = right ? RightFingers : LeftFingers;
            var hand = Animator.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            var index = Animator.GetBoneTransform(fingers[0][0]);
            var middle = Animator.GetBoneTransform(fingers[1][0]);
            var little = Animator.GetBoneTransform(fingers[3][0]);
            if (hand == null || index == null || middle == null || little == null) return;
            var along = (middle.position - hand.position).normalized;      // wrist to knuckles
            var thumbward = (index.position - little.position).normalized;
            var palm = Vector3.Cross(along, thumbward).normalized * (right ? 1f : -1f);
            // Each finger folds about its own knuckle line: one axis per finger, worked out once from the open hand
            // (across the finger, in the plane of the palm), and used for all three of its joints, so the finger rolls
            // up on itself the way a real one does. The thumb folds across the front of the palm.
            float[] angles = { 75f, 95f, 65f };
            float[] thumbAngles = { 30f, 25f, 45f };
            for (int f = 0; f < fingers.Length; f++)
            {
                bool thumb = f == 4;
                var first = Animator.GetBoneTransform(fingers[f][0]);
                var second = Animator.GetBoneTransform(fingers[f][1]);
                if (first == null || second == null) continue;
                var pointing = (second.position - first.position).normalized;
                var axis = Vector3.Cross(pointing, palm);
                if (axis.sqrMagnitude < 1e-6f) continue;
                axis.Normalize();
                for (int j = 0; j < 3; j++)
                {
                    var bone = Animator.GetBoneTransform(fingers[f][j]);
                    if (bone == null) continue;
                    float ang = (thumb ? thumbAngles[j] : angles[j]) * g;
                    bone.rotation = Quaternion.AngleAxis(ang, axis) * bone.rotation;
                }
            }
        }

        // ------------------------------------------------------------------ being slapped

        float _flinchT = 99f;
        Vector3 _flinchDir;

        /// <summary>A quick flinch away from a hit coming from this direction (the way the hand was moving).</summary>
        public void Flinch(Vector3 hitDirection)
        {
            hitDirection.y = 0;
            if (hitDirection.sqrMagnitude < 1e-6f) hitDirection = -transform.forward;
            _flinchDir = hitDirection.normalized;
            _flinchT = 0;
        }

        void Flinching()
        {
            if (_flinchT > 0.6f || Animator == null) return;
            _flinchT += Time.deltaTime;
            // sharp away, eased back
            float e = _flinchT < 0.08f ? _flinchT / 0.08f : Mathf.Exp(-(_flinchT - 0.08f) * 7f);
            var axis = Vector3.Cross(Vector3.up, _flinchDir);
            var chest = Animator.GetBoneTransform(HumanBodyBones.Chest) ?? Animator.GetBoneTransform(HumanBodyBones.Spine);
            if (chest != null) chest.rotation = Quaternion.AngleAxis(8f * e, axis) * chest.rotation;
            if (_head != null) _head.rotation = Quaternion.AngleAxis(22f * e, axis) * Quaternion.AngleAxis(18f * e * Mathf.Sign(Vector3.Dot(_flinchDir, transform.right)), transform.up) * _head.rotation;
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
            Gaze();
            if (_head != null && (Mathf.Abs(pitch) > 0.01f || Mathf.Abs(_turnYaw) > 0.1f || Mathf.Abs(_turnPitch) > 0.1f))
            {
                var axis = transform.right;      // turning about +right by a positive angle tips the face down, matching the camera
                float p = Mathf.Clamp(pitch + _turnPitch, -70f, 70f);
                var up = transform.up;
                if (_neck != null) _neck.rotation = Quaternion.AngleAxis(_turnYaw * 0.4f, up) * Quaternion.AngleAxis(p * 0.4f, axis) * _neck.rotation;
                _head.rotation = Quaternion.AngleAxis(_turnYaw * 0.6f, up) * Quaternion.AngleAxis(p * 0.6f, axis) * _head.rotation;
            }
            Gesture();
            ArmsAndHands();
            Flinching();
            // First person: the view sits where the face is and turns as a head does, about the joint at the base of the
            // skull. Looking down swings the eyes forward and down over the chest (no headless body underneath), and
            // when the back bends to reach low the view goes with the head and leans too.
            if (ownerCamera != null && _head != null)
            {
                float target = seated ? 0f : Mathf.Clamp01(_bend / 6f);
                _lean = Mathf.MoveTowards(_lean, target, Time.deltaTime * 6f);
                if (_lean > 0.001f)
                {
                    // lean the view with the back, without tipping past straight down
                    float down = Mathf.Asin(Mathf.Clamp(-ownerCamera.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
                    float add = Mathf.Min(_bend * 0.6f * _lean, Mathf.Max(0f, 82f - down));
                    ownerCamera.rotation = Quaternion.AngleAxis(add, transform.right) * ownerCamera.rotation;
                }
                // the eyes: up and forward from the head's joint, along the way the view now faces
                float size = Mathf.Clamp(EyeHeight / 1.45f, 0.5f, 1.8f);
                var eyes = _head.position + ownerCamera.up * (0.07f * size) + ownerCamera.forward * (0.03f * size);      // (further forward put the arms behind the view)
                var owner = transform.parent != null ? transform.parent : transform;
                var local = owner.InverseTransformPoint(eyes);
                // eased a little, so the steps of the walk don't shake the view
                _eyeLocal = _hasEye ? Vector3.Lerp(_eyeLocal, local, 1f - Mathf.Exp(-16f * Time.deltaTime)) : local;
                _hasEye = true;
                ownerCamera.position = owner.TransformPoint(_eyeLocal);
            }
            else { _lean = 0f; _hasEye = false; }
            // the owner looks out from inside the head, so their own copy hides it
            if (_head != null) _head.localScale = hideHeadForOwner && !showHeadForSelfie ? Vector3.one * 0.0001f : Vector3.one;
        }

        /// <summary>The phone's selfie camera is on: the head stays whole for whole frames (the body's shape is worked out
        /// once a frame, so showing it for one camera's picture alone comes too late); the owner's own view keeps out of
        /// it by starting a little further forward.</summary>
        public bool showHeadForSelfie;

        /// <summary>Shows or hides the owner's own head for one camera's picture (a selfie shows your face).</summary>
        public void HeadVisibleForNow(bool visible)
        {
            if (_head != null) _head.localScale = visible || !hideHeadForOwner || showHeadForSelfie ? Vector3.one : Vector3.one * 0.0001f;
        }
    }
}
