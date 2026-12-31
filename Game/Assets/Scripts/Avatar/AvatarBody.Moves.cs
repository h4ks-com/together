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

        void Turn(HumanBodyBones b, Vector3 axis, float degrees)
        {
            var t = Bone(b);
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
                var t = Bone(b);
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
            TrueElbow(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, Vector3.up); TrueElbow(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, Vector3.down);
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
            var chest = Bone(HumanBodyBones.Chest) != null ? HumanBodyBones.Chest : HumanBodyBones.Spine;
            Add(HumanBodyBones.Hips, 14f, null, 0, default, default, 0, 0, 0);
            Add(chest, 18f, Bone(HumanBodyBones.Neck) ?? _head, 0.105f * size, right, fwd, -35, 35, 22, HumanBodyBones.Hips);
            Add(HumanBodyBones.Head, 5f, null, 0, right, fwd, -45, 40, 30, chest);
            for (int i = 0; i < 2; i++)
            {
                bool l = i == 0;
                var thigh = l ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg; var shin = l ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg; var foot = l ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot;
                var arm = l ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm; var fore = l ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm; var hand = l ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand;
                Add(thigh, 7f, Bone(shin), 0.066f * size, right, fwd, -25, 110, 32, HumanBodyBones.Hips);
                Add(shin, 3.5f, Bone(foot), 0.05f * size, right, fwd, -125, 0, 3, thigh);
                Add(arm, 2f, Bone(fore), 0.04f * size, up, fwd, -80, 80, 75, chest);
                Add(fore, 1.4f, Bone(hand), 0.034f * size, up, fwd, l ? -135 : 0, l ? 0 : 135, 4, arm);
            }

            void Add(HumanBodyBones bone, float mass, Transform to, float radius, Vector3 axis, Vector3 swing, float low, float high, float swingLimit, HumanBodyBones parent = HumanBodyBones.LastBone)
            {
                var t = Bone(bone);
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

        /// <summary>The arm points where it did, but rolled so that the elbow is bent about its own hinge: a joint that starts outside its limits can settle the wrong way round.</summary>
        void TrueElbow(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand, Vector3 hinge, float part = 1f)
        {
            Transform u = Bone(upper), l = Bone(lower), h = Bone(hand); if (u == null || l == null || h == null || part <= 0f) return;
            Quaternion ru = Quaternion.identity, rl = Quaternion.identity; foreach (var (t, rest) in _restWorld) { if (t == u) ru = rest; if (t == l) rl = rest; }
            Vector3 du = (l.position - u.position).normalized, dl = (h.position - l.position).normalized; float bend = Vector3.Angle(du, dl);
            var turned = u.rotation * Quaternion.Inverse(ru); Vector3 axis = Vector3.ProjectOnPlane(turned * hinge, du), want = Vector3.Cross(du, dl);
            if (axis.sqrMagnitude < 1e-6f) return;
            float w = Mathf.InverseLerp(3f, 14f, bend); if (w > 0f && want.sqrMagnitude > 1e-6f) turned = Quaternion.AngleAxis(Vector3.SignedAngle(axis, want, du) * w, du) * turned;
            Quaternion lu = u.rotation, ll = l.rotation; u.rotation = Quaternion.Slerp(lu, turned * ru, part); l.rotation = Quaternion.Slerp(ll, turned * Quaternion.AngleAxis(Mathf.Min(bend, 130f), hinge) * rl, part);
        }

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
            // a hand to the ground first, then the hips come up over the knees, the back after them and the head last
            if (_kneeling && _rise > 0.08f && _rise < 0.55f && _arms != null) { var o = transform.parent != null ? transform.parent : transform; bool r = _own > 1f; Send(r, o.position + o.rotation * new Vector3((r ? 0.24f : -0.24f) * Size, 0.015f, 0.26f * Size), 0.1f, Vector3.down, null, null, false); }
            float w = 1f - Ease(_rise / 0.66f), limbs = 1f - Ease((_rise - 0.03f) / 0.66f), head = 1f - Ease((_rise - 0.1f) / 0.72f);
            if (head <= 0f) return;
            foreach (var kv in _fellAs) if (kv.Key != null && kv.Key != _hips) kv.Key.localRotation = Quaternion.Slerp(kv.Key.localRotation, kv.Value, kv.Key == _head || kv.Key == _neck ? head : kv.Key == _spine || kv.Key == _chest ? w : limbs);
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
            Transform u = Bone(upper), l = Bone(lower);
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
            var foot = Bone(right ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot);
            var toes = Bone(right ? HumanBodyBones.RightToes : HumanBodyBones.LeftToes);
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
                // the hip goes with it, the shoulders the other way, and so does the other arm
                Turn(HumanBodyBones.Spine, owner.up, -s * c.swingNow * 0.10f * w); Turn(HumanBodyBones.Chest, owner.up, s * c.swingNow * 0.22f * w); if (_head != null) Turn(HumanBodyBones.Neck, owner.up, -s * c.swingNow * 0.12f * w);
                for (int j = 0; j < 2 && _arms != null; j++) { var a = _arms[j]; float free = w * (1f - Taken(j)) * _detail; if (a.upper == null || free <= 0.01f) continue; float with = j == i ? 1f : -1f, t = c.swingNow; Lean(a.upper, owner.right, with * t * 0.42f * free); Lean(a.upper, owner.forward, (j == 0 ? -1f : 1f) * Mathf.Abs(t) * 0.24f * free); }
                var thigh = Bone(i == 0 ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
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
        float _hugW, _hugFor;
        public bool Hugging => hugging != null;
        /// <summary>For checking: how far each palm is from where it should lie on their back.</summary>
        public Vector2 HugMiss => new Vector2(leftHand.miss, rightHand.miss);

        void Hug()
        {
            var t = hugging;
            if (t != null && (t._hips == null || Flopped || airborne || seated)) t = null;
            _hugW = Mathf.MoveTowards(_hugW, t != null ? 1f : 0f, Time.deltaTime * 2.2f); _hugFor = t != null ? _hugFor + Time.deltaTime : 0f;
            if (t == null)
            {
                if (_hugged != null)
                {
                    _hugged = null;
                    for (int i = 0; i < 2; i++) { var c = i == 0 ? rightHand : leftHand; c.on = false; c.worldTarget = null; c.noBend = false; c.around = false; c.leave = 2.6f; }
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
                // (a pat or two on the back, once settled; and both rock a little, as one)
                float pat = _hugFor > 1.1f ? Mathf.Max(0f, Mathf.Sin((_hugFor - 1.1f) * 7.5f)) * 0.03f * Smooth(1.1f, 1.4f, _hugFor) * (1f - Smooth(2.1f, 2.5f, _hugFor)) : 0f;
                Put(rightHand, 0.78f, -0.03f); if (_own > 1f) rightHand.worldTarget -= through * -pat * theirs;
                if (_hugFor > 0.12f) Put(leftHand, 0.42f, 0.04f);
            }
            if (_hugW <= 0.001f) return;
            float w = Mathf.SmoothStep(0, 1, _hugW);
            var o = transform.parent != null ? transform.parent : transform;
            // leaning in, head laid to one side (both to their own right, so two heads pass each other)
            Turn(HumanBodyBones.Spine, o.right, 7f * w);
            Turn(HumanBodyBones.Spine, o.forward, 1.6f * w * Mathf.Sin(_hugFor * 1.7f) * Smooth(0.5f, 1.5f, _hugFor) * (hugging != null && hugging.GetInstanceID() < GetInstanceID() ? 1f : -1f));
            if (_neck != null) _neck.rotation = Quaternion.AngleAxis(-13f * w, o.forward) * Quaternion.AngleAxis(6f * w, o.up) * _neck.rotation;
            if (_head != null) _head.rotation = Quaternion.AngleAxis(-12f * w, o.forward) * _head.rotation;
        }
    }
}
