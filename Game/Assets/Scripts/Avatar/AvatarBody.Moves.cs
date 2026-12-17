using System.Collections.Generic;
using UnityEngine;

namespace Together.Avatars
{
    /// <summary>
    /// What a body does when its owner throws it about: turning over in the air, tucked up or arms flailing; going limp
    /// and landing in a heap (a real one: each limb falls by itself), then getting back up; kicking with either foot;
    /// and arms going round somebody in a hug. Set by whoever owns the body (the player, or the network for others).
    /// </summary>
    public partial class AvatarBody
    {
        // ------------------------------------------------------------------ turning over in the air

        /// <summary>Off the ground (a jump or a fall).</summary>
        [System.NonSerialized] public bool airborne;
        /// <summary>How the body is turned from upright, in its owner's space, about its own middle.</summary>
        [System.NonSerialized] public Quaternion tumble = Quaternion.identity;
        /// <summary>Knees up and arms round them (1) or stretched out, arms flailing (0).</summary>
        [System.NonSerialized] public float tuck;
        /// <summary>The owner's view turns over with the body (Settings: FLIPS).</summary>
        [System.NonSerialized] public bool viewTumbles = true;

        float _airW, _tuckNow, _dip, _dipFor, _windmill;
        bool _tumbled;
        Vector3 _uprightPos;
        Quaternion _uprightRot;

        /// <summary>The middle a body turns about, above its feet.</summary>
        public Vector3 Middle => new Vector3(0, HipHeight * 1.06f, 0);

        /// <summary>Feet on the ground again, this fast (metres a second): the knees give.</summary>
        public void Landed(float impact)
        {
            _dip = Mathf.Clamp((impact - 1.5f) * 0.055f, 0.03f, 0.34f) * HipHeight / 0.85f;
            _dipFor = 0.16f;
        }

        // everything else here works on an upright body: last frame's turning over is taken off first, and put back last
        void Untumble()
        {
            if (!_tumbled) return;
            transform.localRotation = _uprightRot;
            transform.localPosition = _uprightPos;
            _tumbled = false;
        }

        void Tumble()
        {
            if (Quaternion.Angle(tumble, Quaternion.identity) < 0.05f) return;
            _uprightRot = transform.localRotation;
            _uprightPos = transform.localPosition;
            transform.localRotation = tumble * _uprightRot;
            transform.localPosition = Middle + tumble * (_uprightPos - Middle);
            _tumbled = true;
            if (ownerCamera == null || !viewTumbles) return;
            var owner = transform.parent != null ? transform.parent : transform;
            var turn = owner.rotation * tumble * Quaternion.Inverse(owner.rotation);
            var mid = owner.TransformPoint(Middle);
            ownerCamera.SetPositionAndRotation(mid + turn * (ownerCamera.position - mid), turn * ownerCamera.rotation);
        }

        void AirPose()
        {
            _airW = Mathf.MoveTowards(_airW, airborne ? 1f : 0f, Time.deltaTime * (airborne ? 7f : 5f));
            _tuckNow = Mathf.Lerp(_tuckNow, tuck, 1f - Mathf.Exp(-11f * Time.deltaTime));
            _dipFor -= Time.deltaTime;
            if (_airW < 0.001f || _hips == null || Animator == null || !Animator.isHuman) return;
            var owner = transform.parent != null ? transform.parent : transform;
            Vector3 up = owner.up, fwd = owner.forward, right = owner.right;
            float w = Mathf.SmoothStep(0, 1, _airW), size = HipHeight / 0.85f, k = _tuckNow;
            // the back rounds into the tuck
            Turn(HumanBodyBones.Spine, right, 26f * k * w);
            Turn(HumanBodyBones.Chest, right, 18f * k * w);
            Turn(HumanBodyBones.Neck, right, 22f * k * w);
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f;
                var thigh = Animator.GetBoneTransform(i == 0 ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
                if (thigh == null) continue;
                // stretched: one leg a little before the other. Tucked: heels up under the seat, knees to the chest
                var loose = thigh.position - up * (HipHeight * 0.84f) + fwd * ((i == 0 ? 0.16f : -0.14f) * size) + right * (s * 0.05f * size);
                var tight = thigh.position - up * (0.26f * size) + fwd * (0.24f * size) + right * (s * 0.03f * size);
                Leg(i, Vector3.Lerp(loose, tight, k), owner.rotation, Mathf.Lerp(30f, 38f, k), owner.rotation, w);
            }
            _windmill += Time.deltaTime * 9f;
            foreach (var (c, isRight) in new[] { (rightHand, true), (leftHand, false) })
            {
                float free = w * (1f - Mathf.Clamp01(c.weight));      // (a hand that is holding something keeps hold of it)
                var upper = Animator.GetBoneTransform(isRight ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
                var lower = Animator.GetBoneTransform(isRight ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
                var hand = Animator.GetBoneTransform(isRight ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
                if (free < 0.001f || upper == null || lower == null || hand == null) continue;
                var side = isRight ? right : -right;
                float a = _windmill + (isRight ? 0f : 2.1f);
                var flail = (side * 1.1f + up * (0.45f + 0.5f * Mathf.Sin(a)) + fwd * (0.45f * Mathf.Cos(a))).normalized;
                var hug = (fwd * 0.9f - up * 0.5f + side * 0.32f).normalized;
                Aim(upper, lower.position - upper.position, Vector3.Slerp(flail, hug, k), free);
                var flail2 = (side * 0.8f + up * (0.9f + 0.4f * Mathf.Sin(a + 0.8f)) + fwd * 0.2f).normalized;
                var hug2 = (fwd * 0.35f - up * 0.75f - side * 0.55f).normalized;
                Aim(lower, hand.position - lower.position, Vector3.Slerp(flail2, hug2, k), free);
            }
        }

        void Turn(HumanBodyBones b, Vector3 axis, float degrees)
        {
            var t = Animator.GetBoneTransform(b);
            if (t != null) t.rotation = Quaternion.AngleAxis(degrees, axis) * t.rotation;
        }

        // ------------------------------------------------------------------ going limp

        class Limb { public HumanBodyBones bone; public Transform t; public Rigidbody rb; public Collider col; public Joint joint; }
        List<Limb> _limbs;
        readonly List<(Transform t, Quaternion rest)> _restLocal = new List<(Transform, Quaternion)>();
        Quaternion _hipsRestWorld = Quaternion.identity;
        readonly Dictionary<Transform, Quaternion> _fellAs = new Dictionary<Transform, Quaternion>();
        Vector3 _fellHips;
        Quaternion _fellHipsRot;
        float _rise = 1f;      // 0 as they lay, 1 back to normal
        bool _kneeling;

        /// <summary>Lying limp where they fell.</summary>
        public bool Flopped => _limbs != null;
        /// <summary>Getting back on their feet.</summary>
        public bool Rising => _rise < 1f;
        public Vector3 FlopPlace => _hips != null ? _hips.position : transform.position;
        public Vector3 FlopVelocity => _limbs != null && _limbs.Count > 0 ? _limbs[0].rb.linearVelocity : Vector3.zero;

        /// <summary>Limp and going far: cut loose from whoever moves it, so that they can follow it.</summary>
        public void Detach() { if (_limbs == null || transform.parent == null) return; _loose = transform.localScale; transform.SetParent(null, true); }
        /// <summary>Theirs again, lying as it lies.</summary>
        public void Reattach(Transform owner)
        {
            if (transform.parent == owner) return;
            Vector3 at = _hips != null ? _hips.position : default; var q = _hips != null ? _hips.rotation : default;
            transform.SetParent(owner, false); transform.localPosition = Vector3.zero; transform.localRotation = Quaternion.identity; transform.localScale = _loose;
            if (_hips != null) _hips.SetPositionAndRotation(at, q);
            Physics.SyncTransforms();
        }
        Vector3 _loose = Vector3.one;

        /// <summary>Somebody else's limp body, drawn after where it is in their own game (gently: it still tumbles as it likes).</summary>
        public void FlopSteer(Vector3 to)
        {
            if (_limbs == null) return; var off = to - FlopPlace; if (off.sqrMagnitude < 2.5f * 2.5f) return;
            var add = Vector3.ClampMagnitude(off * 2.2f, 40f) * Mathf.Min(Time.deltaTime, 0.05f) * 2f; foreach (var l in _limbs) l.rb.linearVelocity += add;
        }

        /// <summary>How fast the limp body is still moving.</summary>
        public float FlopSpeed
        {
            get
            {
                if (_limbs == null) return 0;
                float v = 0;
                foreach (var l in _limbs) v = Mathf.Max(v, l.rb.linearVelocity.magnitude * (l.bone == HumanBodyBones.Hips || l.bone == HumanBodyBones.Chest ? 1f : 0.5f));
                return v;
            }
        }

        void RememberLimp()
        {
            foreach (HumanBodyBones b in System.Enum.GetValues(typeof(HumanBodyBones)))
            {
                if (b == HumanBodyBones.LastBone) continue;
                var t = Animator.GetBoneTransform(b);
                if (t != null) { _restLocal.Add((t, t.localRotation)); _restWorld.Add((t, Quaternion.Inverse(transform.rotation) * t.rotation)); }
            }
            if (_hips != null) _hipsRestWorld = Quaternion.Inverse(transform.rotation) * _hips.rotation;
        }

        /// <summary>Goes limp, moving this fast and turning this fast (radians a second, in the world). False: this model can't.</summary>
        public bool Flop(Vector3 velocity, Vector3 turning)
        {
            try { return GoLimp(velocity, turning); }
            catch (System.Exception e)
            {
                // half limp is worse than not limp: such a body is never moved again
                Debug.LogWarning("[Body] couldn't go limp: " + e.Message);
                if (_limbs != null) { LoseLimbs(); Animator.enabled = true; _rise = 1f; }
                return false;
            }
        }

        /// <summary>Takes the limp body's physics off again, at once: they may fall again this very moment (several
        /// falls can arrive together after a pause), and a limb still waiting to lose its old physics can't be given new.</summary>
        void LoseLimbs()
        {
            foreach (var l in _limbs) if (l.joint != null) DestroyImmediate(l.joint);
            foreach (var l in _limbs)
            {
                if (l.col != null) DestroyImmediate(l.col.gameObject);
                if (l.rb != null) DestroyImmediate(l.rb);
            }
            _limbs = null;
        }

        bool GoLimp(Vector3 velocity, Vector3 turning)
        {
            if (Flopped || seated || Animator == null || !Animator.isHuman || _hips == null || _restLocal.Count == 0) return false;
            // how they are this moment, turned over as they are
            var owner = transform.parent != null ? transform.parent : transform;
            var now = new List<(Transform t, Quaternion r)>();
            foreach (var (t, _) in _restLocal) now.Add((t, t.localRotation));
            Vector3 hipsAt = _hips.position; Quaternion hipsAs = _hips.rotation;
            Animator.enabled = false;
            Untumble();
            // the joints are fitted to the body standing as it was made (arms out), which is what their limits are measured from
            foreach (var (t, rest) in _restLocal) t.localRotation = rest;
            _hips.rotation = transform.rotation * _hipsRestWorld;
            Physics.SyncTransforms();

            _limbs = new List<Limb>();
            Vector3 up = transform.up, right = transform.right, fwd = transform.forward;
            float size = HipHeight / 0.85f;
            Transform B(HumanBodyBones b) => Animator.GetBoneTransform(b);
            var chest = B(HumanBodyBones.Chest) != null ? HumanBodyBones.Chest : HumanBodyBones.Spine;
            Add(HumanBodyBones.Hips, 14f, null, 0, default, default, 0, 0, 0);
            Add(chest, 18f, B(HumanBodyBones.Neck) ?? _head, 0.105f * size, right, fwd, -35, 35, 22, HumanBodyBones.Hips);
            Add(HumanBodyBones.Head, 5f, null, 0, right, fwd, -45, 40, 30, chest);
            for (int i = 0; i < 2; i++)
            {
                bool l = i == 0;
                var thigh = l ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg; var shin = l ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg; var foot = l ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot;
                var arm = l ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm; var fore = l ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm; var hand = l ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand;
                Add(thigh, 7f, B(shin), 0.066f * size, right, fwd, -25, 110, 32, HumanBodyBones.Hips);
                Add(shin, 3.5f, B(foot), 0.05f * size, right, fwd, -125, 0, 3, thigh);
                Add(arm, 2f, B(fore), 0.04f * size, up, fwd, -80, 80, 75, chest);
                Add(fore, 1.4f, B(hand), 0.034f * size, up, fwd, l ? -135 : 0, l ? 0 : 135, 4, arm);
            }

            void Add(HumanBodyBones bone, float mass, Transform to, float radius, Vector3 axis, Vector3 swing, float low, float high, float swingLimit, HumanBodyBones parent = HumanBodyBones.LastBone)
            {
                var t = B(bone);
                if (t == null) return;
                var l = new Limb { bone = bone, t = t, rb = t.gameObject.AddComponent<Rigidbody>() };
                var holder = new GameObject("limp " + bone);      // (the shape is a child of its own, so it can be turned any way the bone isn't)
                holder.transform.SetParent(t, false);
                float scale = Mathf.Max(1e-4f, t.lossyScale.x);
                if (bone == HumanBodyBones.Hips)
                {
                    holder.transform.rotation = transform.rotation;
                    var box = holder.AddComponent<BoxCollider>();
                    box.size = new Vector3(0.25f, 0.18f, 0.17f) * size / scale;
                    l.col = box;
                }
                else if (bone == HumanBodyBones.Head)
                {
                    holder.transform.position = t.position + up * (0.07f * size);
                    var ball = holder.AddComponent<SphereCollider>();
                    ball.radius = 0.1f * size / scale;
                    l.col = ball;
                }
                else
                {
                    var end = to != null ? to.position : t.position + up * (0.2f * size);
                    var along = end - t.position;
                    holder.transform.SetPositionAndRotation((t.position + end) * 0.5f, Quaternion.FromToRotation(Vector3.up, along.normalized));
                    var cap = holder.AddComponent<CapsuleCollider>();
                    cap.direction = 1; cap.radius = radius / scale; cap.height = (along.magnitude + radius * 1.2f) / scale;
                    l.col = cap;
                }
                l.col.sharedMaterial = _limpSkin ??= new PhysicsMaterial("limp") { dynamicFriction = 0.55f, staticFriction = 0.6f, bounciness = 0.08f };
                l.rb.mass = mass;
                l.rb.linearDamping = 0.05f; l.rb.angularDamping = 1.4f;
                l.rb.interpolation = RigidbodyInterpolation.Interpolate;
                l.rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                l.rb.maxDepenetrationVelocity = 2.5f; l.rb.maxAngularVelocity = 22f;
                l.rb.solverIterations = 14;
                var on = parent == HumanBodyBones.LastBone ? null : _limbs.Find(x => x.bone == parent);
                if (on != null)
                {
                    var j = t.gameObject.AddComponent<CharacterJoint>();
                    j.axis = t.InverseTransformDirection(axis).normalized;
                    j.swingAxis = t.InverseTransformDirection(swing).normalized;
                    j.connectedBody = on.rb;
                    j.lowTwistLimit = new SoftJointLimit { limit = low };
                    j.highTwistLimit = new SoftJointLimit { limit = high };
                    j.swing1Limit = j.swing2Limit = new SoftJointLimit { limit = swingLimit };
                    j.enableProjection = true; j.enablePreprocessing = false;
                    l.joint = j;
                }
                _limbs.Add(l);
            }

            // the limbs pass through each other and through people, and meet everything else
            for (int i = 0; i < _limbs.Count; i++)
                for (int k = i + 1; k < _limbs.Count; k++) Physics.IgnoreCollision(_limbs[i].col, _limbs[k].col);
            foreach (var cc in FindObjectsByType<CharacterController>(FindObjectsSortMode.None))
                foreach (var l in _limbs) Physics.IgnoreCollision(l.col, cc);

            // and back to how they were when they went limp, with the speed they had
            foreach (var (t, r) in now) t.localRotation = r;
            _hips.SetPositionAndRotation(hipsAt, hipsAs);
            Physics.SyncTransforms();
            foreach (var l in _limbs)
            {
                l.rb.linearVelocity = velocity + Vector3.Cross(turning, l.rb.worldCenterOfMass - hipsAt);
                l.rb.angularVelocity = turning;
            }
            _airW = 0; _tuckNow = 0; _rise = 1f;
            return true;
        }
        static PhysicsMaterial _limpSkin;

        /// <summary>Pulls themself together and gets up, from however they lie. (The owner has moved under them by now.)</summary>
        public void GetUp(bool inAir = false)
        {
            if (!Flopped) return;
            _fellAs.Clear();
            foreach (var (t, _) in _restLocal) _fellAs[t] = t.localRotation;
            _fellHips = _hips.position; _fellHipsRot = _hips.rotation;
            LoseLimbs();
            Animator.enabled = true;
            int kneel = Animator.StringToHash("Emote_kneel");
            _kneeling = !inAir && Animator.HasState(0, kneel);
            if (_kneeling) Animator.Play(kneel, 0, 0f);
            _lasting = null;
            _rise = 0f;
        }

        // blends from how they lay to what the animation is doing (on one knee, then standing)
        void Rise()
        {
            if (_rise >= 1f) return;
            _rise = Mathf.Min(1f, _rise + Time.deltaTime / 0.95f);
            if (_kneeling && _rise > 0.5f) { _kneeling = false; Animator.CrossFadeInFixedTime("Move", 0.45f); }
            float w = 1f - Mathf.SmoothStep(0, 1, Mathf.Clamp01(_rise / 0.62f));
            if (w <= 0f) return;
            foreach (var kv in _fellAs) if (kv.Key != null && kv.Key != _hips) kv.Key.localRotation = Quaternion.Slerp(kv.Key.localRotation, kv.Value, w);
            if (_hips != null) _hips.SetPositionAndRotation(Vector3.Lerp(_hips.position, _fellHips, w), Quaternion.Slerp(_hips.rotation, _fellHipsRot, w));
        }

        /// <summary>The owner's view while they lie there, and as they get up: out of the head, wherever it has got to.</summary>
        void LimpView(float w)
        {
            if (ownerCamera == null || _head == null || w <= 0.001f) return;
            float size = Mathf.Clamp(EyeHeight / 1.45f, 0.5f, 1.8f);
            var facing = HeadFacing;
            var eyes = _head.position + facing * new Vector3(0, 0.07f, 0.05f) * size;
            ownerCamera.position = Vector3.Lerp(ownerCamera.position, eyes, w);
            if (viewTumbles) ownerCamera.rotation = Quaternion.Slerp(ownerCamera.rotation, facing, w);
        }

        /// <summary>For checking: how far a knee (or an elbow) is bent the way it bends, in degrees; less than 0 is the wrong way.</summary>
        public float BendOf(HumanBodyBones upper, HumanBodyBones lower, bool knee)
        {
            Transform u = Animator.GetBoneTransform(upper), l = Animator.GetBoneTransform(lower);
            Quaternion ru = Quaternion.identity, rl = Quaternion.identity;
            foreach (var (t, rest) in _restWorld) { if (t == u) ru = rest; if (t == l) rl = rest; }
            // each bone's turn from how it was made; the lower one's seen from the upper
            var rel = Quaternion.Inverse(u.rotation * Quaternion.Inverse(ru)) * (l.rotation * Quaternion.Inverse(rl));
            var axis = knee ? Vector3.right : lower == HumanBodyBones.LeftLowerArm ? Vector3.up : Vector3.down;
            var q = new Quaternion(axis.x * Vector3.Dot(new Vector3(rel.x, rel.y, rel.z), axis), axis.y * Vector3.Dot(new Vector3(rel.x, rel.y, rel.z), axis), axis.z * Vector3.Dot(new Vector3(rel.x, rel.y, rel.z), axis), rel.w);
            float a = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(q.x, q.y, q.z), axis), q.w) * Mathf.Rad2Deg;
            return Mathf.DeltaAngle(0, a);
        }
        readonly List<(Transform t, Quaternion rest)> _restWorld = new List<(Transform, Quaternion)>();

        // ------------------------------------------------------------------ feet moved by the player

        /// <summary>One foot under the player's control: how far the leg is swung forward (0 down, 90 straight ahead; less
        /// than 0 back) and out to its own side, in degrees.</summary>
        public class FootControl
        {
            public bool on;
            public float swing, side;
            internal float weight, swingNow, sideNow;
        }
        public readonly FootControl leftFoot = new FootControl(), rightFoot = new FootControl();
        /// <summary>Ease the foot to where it is told (others' feet, told only now and then).</summary>
        [System.NonSerialized] public bool easeFeet;

        /// <summary>Where the ball of a foot is, or null if the model has no such bone.</summary>
        public Vector3? FootPosition(bool right)
        {
            if (Animator == null || !Animator.isHuman) return null;
            var foot = Animator.GetBoneTransform(right ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot);
            var toes = Animator.GetBoneTransform(right ? HumanBodyBones.RightToes : HumanBodyBones.LeftToes);
            if (foot == null) return null;
            return toes != null ? Vector3.Lerp(foot.position, toes.position, 0.75f) : foot.position;
        }

        void Feet()
        {
            if (Animator == null || !Animator.isHuman) return;
            var owner = transform.parent != null ? transform.parent : transform;
            float size = HipHeight / 0.85f;
            for (int i = 0; i < 2; i++)
            {
                var c = i == 0 ? leftFoot : rightFoot;
                c.weight = Mathf.MoveTowards(c.weight, c.on && !seated ? 1f : 0f, Time.deltaTime * (c.on ? 9f : 5f));
                if (c.weight <= 0.001f) { c.swingNow = c.swing; c.sideNow = c.side; continue; }
                float e = easeFeet ? 1f - Mathf.Exp(-22f * Time.deltaTime) : 1f;
                c.swingNow = Mathf.Lerp(c.swingNow, c.swing, e); c.sideNow = Mathf.Lerp(c.sideNow, c.side, e);
                float w = Mathf.SmoothStep(0, 1, c.weight), s = i == 0 ? -1f : 1f;
                // leaning away from the leg, for balance
                Turn(HumanBodyBones.Spine, owner.right, -Mathf.Max(0, c.swingNow) * 0.16f * w);
                Turn(HumanBodyBones.Spine, owner.forward, c.sideNow * s * 0.22f * w);
                var thigh = Animator.GetBoneTransform(i == 0 ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
                if (thigh == null) continue;
                var turn = Quaternion.AngleAxis(c.sideNow * s, owner.forward) * Quaternion.AngleAxis(-c.swingNow, owner.right);
                // drawn back the knee is bent; swung through, the leg is all but straight
                float reach = (HipHeight * 0.93f) * Mathf.Lerp(0.8f, 1f, Mathf.InverseLerp(-25f, 45f, c.swingNow));
                var sole = thigh.position + turn * (-owner.up) * reach + turn * owner.forward * (0.06f * size);
                Leg(i, sole, turn * owner.rotation, Mathf.Lerp(8f, 26f, Mathf.Clamp01(c.swingNow / 80f)), owner.rotation, w);
            }
        }

        // ------------------------------------------------------------------ hugs

        /// <summary>Whose shoulders these arms are round (null: nobody's).</summary>
        [System.NonSerialized] public AvatarBody hugging;
        AvatarBody _hugged;
        float _hugW;
        public bool Hugging => hugging != null;
        /// <summary>For checking: how far each palm is from where it should lie on their back.</summary>
        public Vector2 HugMiss => new Vector2(leftHand.miss, rightHand.miss);

        void Hug()
        {
            var t = hugging;
            if (t != null && (t._hips == null || Flopped || airborne || seated)) t = null;
            _hugW = Mathf.MoveTowards(_hugW, t != null ? 1f : 0f, Time.deltaTime * 3f);
            if (t == null)
            {
                if (_hugged != null)
                {
                    _hugged = null;
                    foreach (var c in new[] { rightHand, leftHand }) { c.on = false; c.worldTarget = null; c.noBend = false; c.around = false; }
                }
            }
            else
            {
                _hugged = t;
                var owner = transform.parent != null ? transform.parent : transform;
                float theirs = t.HipHeight / 0.85f;
                Vector3 hips = t._hips.position, neck = t._neck != null ? t._neck.position : hips + Vector3.up * 0.45f * theirs;
                var through = Vector3.ProjectOnPlane(Vector3.Lerp(hips, neck, 0.6f) - transform.position, Vector3.up);
                through = through.sqrMagnitude < 1e-5f ? owner.forward : through.normalized;
                var across = Vector3.Cross(Vector3.up, through);
                // palms flat on the far side of them: one up between the shoulders, the other in the small of the back
                void Put(HandControl c, float high, float side)
                {
                    c.on = true; c.grip = 0.12f; c.noBend = true; c.around = true;
                    c.worldTarget = Vector3.Lerp(hips, neck, high) + through * (0.115f * theirs) + across * (side * theirs);
                }
                Put(rightHand, 0.78f, -0.03f);
                Put(leftHand, 0.42f, 0.04f);
            }
            if (_hugW <= 0.001f) return;
            float w = Mathf.SmoothStep(0, 1, _hugW);
            var o = transform.parent != null ? transform.parent : transform;
            // leaning in, head laid to one side (both to their own right, so two heads pass each other)
            Turn(HumanBodyBones.Spine, o.right, 7f * w);
            if (_neck != null) _neck.rotation = Quaternion.AngleAxis(-13f * w, o.forward) * Quaternion.AngleAxis(6f * w, o.up) * _neck.rotation;
            if (_head != null) _head.rotation = Quaternion.AngleAxis(-12f * w, o.forward) * _head.rotation;
        }
    }
}
