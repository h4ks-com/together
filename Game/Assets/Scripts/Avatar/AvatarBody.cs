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
    public partial class AvatarBody : MonoBehaviour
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

        /// <summary>Spreads the building of an avatar over frames by time: it works on until the frame's share is used,
        /// and only then waits for the next frame. The library's own way waits for a new frame at every step (a texture,
        /// a mesh, a material) whether or not any time has gone: a 5 MB avatar took about 950 frames, ten seconds and
        /// more while the world was being built behind the menu. The share is for all the avatars being built in a
        /// frame together, so two at once (my body and the menu's picture of me) don't hold the screen twice as long.</summary>
        sealed class BudgetCaller : UniGLTF.IAwaitCaller
        {
            static int _frame = -1;
            static float _frameStart;
            readonly float _budget;
            /// <summary>The longest the screen was held up by avatars in one frame (seconds).</summary>
            public float Longest;
            public BudgetCaller(float budget) { _budget = budget; Begin(); }
            /// <summary>Notes when avatar work began in this frame, the first time any avatar works in it.</summary>
            static void Begin() { if (Time.frameCount != _frame) { _frame = Time.frameCount; _frameStart = Time.realtimeSinceStartup; } }
            async Task Frame()
            {
                Longest = Mathf.Max(Longest, Time.realtimeSinceStartup - _frameStart);
                await Task.Yield();
                Begin();
            }
            /// <summary>Much longer while nobody can see the world (the start menu or the loading screen is over it).</summary>
            float Budget => Together.UI.LoadingScreen.Covered ? Mathf.Max(_budget, 0.04f) : _budget;
            public Task NextFrame() { Begin(); return Time.realtimeSinceStartup - _frameStart >= Budget ? Frame() : Task.CompletedTask; }
            public Task NextFrameIfTimedOut() => NextFrame();
            public Task Run(Action action) { action(); return NextFrame(); }
            public async Task<T> Run<T>(Func<T> action) { var r = action(); await NextFrame(); return r; }
        }

        /// <summary>What reading a VRM file gives: plain data, with nothing of the game's in it, so it is made on a thread.</summary>
        sealed class ReadVrm : IDisposable
        {
            public UniGLTF.GltfData Gltf, Converted;
            public Vrm10Data Data;
            public double Seconds;
            public void Dispose() { Converted?.Dispose(); Gltf?.Dispose(); }

            /// <summary>Reads the file: as VRM 1.0, or an older 0.x one converted to 1.0. Throws if it is neither.</summary>
            public static ReadVrm From(byte[] bytes)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var r = new ReadVrm();
                try
                {
                    r.Gltf = UniGLTF.GlbLowLevelParser.Parse("", bytes);
                    r.Data = Vrm10Data.Parse(r.Gltf);
                    if (r.Data == null)
                    {
                        r.Converted = Vrm10Data.Migrate(r.Gltf, out var converted, out var migration);
                        r.Data = converted;
                        if (r.Data == null) throw new Exception(migration?.Message ?? "it is neither VRM 1.0 nor 0.x");
                    }
                    r.Seconds = clock.Elapsed.TotalSeconds;
                    return r;
                }
                catch { r.Dispose(); throw; }
            }
        }

        /// <summary>How many of my own avatar's loads (mine, and the menu's picture of me) are under way: everyone
        /// else's wait for them, so mine is never queued behind the shopkeeper's.</summary>
        static int _mineLoading;

        /// <summary>Loads a VRM (0.x or 1.0) from its bytes. Returns null and reports why if it isn't a usable model.
        /// The file is read on a thread of its own, at once, while the game goes on (at startup, while the house, the
        /// street and the supermarket are built); then the avatar is built from it, a share of each frame at a time.
        /// Mine (my own body, and the menu's picture of me) is built first and fast: up to 50 ms of a frame. Anyone
        /// else's is built after mine, up to 8 ms of a frame, so a friend arriving mid-game doesn't make it stutter.
        /// (The library's own way went back and forth between the thread and the game for every step of the reading,
        /// and at startup each trip waited for the world to finish building: two seconds for a quarter of a second
        /// of reading.)</summary>
        public static async Task<AvatarBody> LoadAsync(byte[] bytes, string label, bool mine = false)
        {
            float t0 = Time.realtimeSinceStartup; int f0 = Time.frameCount;
            if (mine) _mineLoading++;
            ReadVrm read = null;
            try
            {
                // The loader converts older VRM 0.x files in place, rewriting the very bytes it is given. Always hand it a
                // copy: the caller keeps the original to send to other players, and a half-converted file loads twisted.
                var copy = (byte[])bytes.Clone();
                read = await Task.Factory.StartNew(() => ReadVrm.From(copy), System.Threading.CancellationToken.None,
                    TaskCreationOptions.LongRunning, TaskScheduler.Default);
                float tRead = Time.realtimeSinceStartup;
                if (!mine) while (_mineLoading > 0) await Task.Delay(50);
                float tBuild = Time.realtimeSinceStartup;
                var caller = new BudgetCaller(mine ? 0.05f : 0.008f);
                Vrm10Instance vrm;
                // no control rig: the animation system drives the model's real bones and does the retargeting itself
                using (var loader = new Vrm10Importer(read.Data, useControlRig: false))
                {
                    var built = await loader.LoadAsync(caller);
                    vrm = built != null ? built.GetComponent<Vrm10Instance>() : null;
                    if (vrm == null)
                    {
                        if (built != null) built.Dispose();
                        throw new Exception("it built, but not as a VRM");
                    }
                    built.ShowMeshes();
                }
                float tVrm = Time.realtimeSinceStartup;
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
                    body.RememberRest();
                    body.RememberFeet();
                    body.RememberLimp();
                    // the face: by the model's own expressions, by shapes it has under telling names, or made from its geometry
                    body.Face = AvatarFace.Build(vrm, head, body._eyesMove);
                    if (!body._eyesMove && body.Face.CanLook) { body._eyesMove = true; body._lookByFace = true; body._eyeNote += "; the pupils slide across the eyes (made from the model's geometry)"; }
                    if (hips != null) body.HipHeight = hips.position.y - vrm.transform.position.y;
                    if (_motion == null) _motion = Resources.Load<RuntimeAnimatorController>("AvatarMotion");
                    body.Animator.runtimeAnimatorController = _motion;
                    body.Animator.applyRootMotion = false;
                    body.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    body.Animator.updateMode = AnimatorUpdateMode.Normal;
                    Together.Media.Footsteps.On(body);
                }
                AvatarProbe.Stage(vrm.gameObject, label, "2 animation controller assigned");
                foreach (var r in vrm.GetComponentsInChildren<Renderer>(true))
                {
                    r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
                    if (r is SkinnedMeshRenderer s) s.updateWhenOffscreen = true;
                }
                float t1 = Time.realtimeSinceStartup;
                Debug.Log($"[Avatar] {label} loaded in {t1 - t0:0.00} s over {Time.frameCount - f0} frames ({bytes.Length / 1048576f:0.0} MB: read on a thread in {read.Seconds:0.00} s{(tRead - t0 > read.Seconds + 0.1f ? $", picked up {tRead - t0 - read.Seconds:0.0} s later as the game was busy" : "")}{(tBuild - tRead > 0.05f ? $", waited {tBuild - tRead:0.0} s for mine" : "")}, built in {tVrm - tBuild:0.00} s, the face and the rest {t1 - tVrm:0.00} s; the screen held up {caller.Longest * 1000f:0} ms at most); {t1:0.0} s after the game started");
                return body;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Avatar] could not load {label}: {e.Message}");
                return null;
            }
            finally
            {
                if (mine) _mineLoading--;
                read?.Dispose();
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
            if (seated || Flopped || string.IsNullOrEmpty(name)) return;
            string id = name.Replace(' ', '_');
            // (up again from a lasting one, without having to walk off: the wedding says so when the kneeling is done)
            if (id == "stand")
            {
                if (_lasting != null && Animator != null && Animator.runtimeAnimatorController != null) Animator.CrossFadeInFixedTime("Move", 0.25f);
                _lasting = null;
                return;
            }
            if (id == "wave" || id == "nod" || id == "shake_head") { _gesture = id; _gestureT = 0; return; }
            if (Animator == null || Animator.runtimeAnimatorController == null) return;
            int hash = Animator.StringToHash("Emote_" + id);
            if (!Animator.HasState(0, hash)) { Debug.LogWarning("[Avatar] no emote " + id); return; }
            Animator.CrossFadeInFixedTime(hash, 0.2f);
            _lasting = Lasting.Contains(id) ? id : null;
        }

        // ------------------------------------------------------------------ the face

        float _lid;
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
        bool _inMirror;
        float _biasYaw, _biasNod, _straight;
        bool _hasBias;

        /// <summary>The standing and sitting animations hold the head a little turned and bowed (the library's idle looks
        /// about 12 degrees to its left and 10 down). Whatever steady turn the animation holds is taken out, so the face
        /// points where the person is looking; quick movement (a nod, the bob of a walk) is left alone.</summary>
        void Straighten()
        {
            if (_head == null || Animator == null || Animator.runtimeAnimatorController == null || !_rest.ContainsKey(_head)) return;
            var st = Animator.GetCurrentAnimatorStateInfo(0);
            bool plain = (st.IsName("Move") || st.IsName("Seated")) && !Animator.IsInTransition(0) && _gesture == null;
            _straight = Mathf.MoveTowards(_straight, plain ? 1f : 0f, Time.deltaTime * 3f);
            var f = FromRest(_head) * Vector3.forward;      // in the model's own space
            float yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            float nod = -Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg;      // + is down
            if (!_hasBias) { _biasYaw = yaw; _biasNod = nod; _hasBias = true; }
            float k = 1f - Mathf.Exp(-Time.deltaTime / 0.4f);
            _biasYaw = Mathf.Lerp(_biasYaw, yaw, k);
            _biasNod = Mathf.Lerp(_biasNod, nod, k);
            if (_straight < 0.001f) return;
            float y = Mathf.Clamp(_biasYaw, -30f, 30f) * _straight, n = Mathf.Clamp(_biasNod, -30f, 30f) * _straight;
            var across = transform.rotation * (Quaternion.Euler(0, yaw, 0) * Vector3.right);
            _head.rotation = Quaternion.AngleAxis(-y, transform.up) * Quaternion.AngleAxis(-n, across) * _head.rotation;
        }

        /// <summary>Aims the eyes at what they are looking at, from where the eyes really are and the way the head faces now
        /// (after it has been turned). The model then turns its eyes, or slides its pupils, by its own rules.</summary>
        void Eyes()
        {
            if (Vrm == null || Vrm.Runtime == null || _head == null || _gaze == null) return;
            var local = Quaternion.Inverse(HeadFacing) * (_gazePos - EyesWorld);
            if (local.sqrMagnitude < 1e-6f) return;
            float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            float up = Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;
            Vrm.Runtime.LookAt.SetYawPitchManually(Mathf.Clamp(yaw, -60f, 60f), Mathf.Clamp(up, -45f, 45f));
        }
        AvatarBody _meeting;           // whose eyes these are meeting (null: nobody)
        float _turnYaw, _turnPitch;     // how far the head is turned towards them, on top of the body

        /// <summary>Where this avatar's eyes are (a little above the head joint).</summary>
        public Vector3 EyesWorld
        {
            get
            {
                var owner = transform.parent != null ? transform.parent : transform;
                if (_head == null) return owner.position + Vector3.up * EyeHeight;
                // between the model's own two eyes (kept as a place on the head, so it holds while the head is shrunk away)
                if (_hasEyes) return _head.position + _head.rotation * (_eyesOnHead * transform.lossyScale.x);
                return _head.position + owner.up * (0.07f * Mathf.Clamp(EyeHeight / 1.45f, 0.5f, 1.8f));
            }
        }

        /// <summary>Which way the head faces and which way is up for it, whatever way this model's head bone is built.</summary>
        Quaternion HeadFacing => transform.rotation * FromRest(_head);
        /// <summary>The head: its bone, and the way it is turned now (as the body's own turn is when it looks straight ahead).</summary>
        public Transform HeadBone => _head;
        public Quaternion HeadFrame => _head != null ? HeadFacing : transform.rotation;
        /// <summary>For checking: the way the face points now.</summary>
        public Vector3 HeadForwardNow => _head != null ? HeadFacing * Vector3.forward : transform.forward;

        /// <summary>The eyes look where the person is looking. If someone else's face is near the middle of their view,
        /// the eyes go to that face, and the head turns a little to meet it: two people facing each other look at each other.</summary>
        void Gaze()
        {
            if (Vrm == null || _head == null) return;
            if (_gaze == null)
            {
                _gaze = new GameObject("Gaze").transform;
                _gaze.SetParent(transform, false);
                // the eyes are aimed from here (Eyes, below): the model's own aiming starts from the head's joint, not the
                // eyes, and is worked out before the head has been turned
                Vrm.LookAtTargetType = VRM10ObjectLookAt.LookAtTargetTypes.YawPitchValue;
                _gazePos = EyesWorld + transform.forward * 2f;
            }
            var owner = transform.parent != null ? transform.parent : transform;
            var eyes = EyesWorld;
            // (the look may be turned from the way the body faces: the head, then the shoulders, go with it)
            float look = Mathf.Clamp(headYaw, -115f, 115f);
            var view = Quaternion.AngleAxis(look, owner.up) * (Quaternion.AngleAxis(Mathf.Clamp(pitch, -70f, 70f), owner.right) * owner.forward);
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
            // looking into a mirror: the eyes go to their own reflection (unless someone's face is nearer the middle)
            _inMirror = false;
            if (World.Mirrors.Reflection(eyes, view, out var image, out float off) && off < bestAngle) { best = null; _meeting = null; target = image; _inMirror = true; }
            if (photoFocus.HasValue) { best = null; target = photoFocus.Value; }
            _gazePos = Vector3.Lerp(_gazePos, target, 1f - Mathf.Exp(-12f * Time.deltaTime));
            _gaze.position = _gazePos;

            // the head turns some of the way towards them (not the owner's own: their view is the camera)
            float wantYaw = look, wantPitch = 0f;
            if (best != null && !hideHeadForOwner && !seated)
            {
                var to = best.EyesWorld - eyes;
                var flatTo = Vector3.ProjectOnPlane(to, owner.up);
                // (eyes that can turn do the last of it; eyes that are part of the face can't, so the head goes all the way)
                wantYaw = look + Mathf.Clamp(Mathf.DeltaAngle(look, Vector3.SignedAngle(owner.forward, flatTo, owner.up)), -40f, 40f) * (_eyesMove ? 0.75f : 1f);
                float upAngle = -Mathf.Atan2(Vector3.Dot(to, owner.up), flatTo.magnitude) * Mathf.Rad2Deg;      // + is down, like pitch
                wantPitch = Mathf.Clamp(upAngle - Mathf.Clamp(pitch, -70f, 70f), -30f, 30f) * (_eyesMove ? 0.8f : 1f);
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
            // (their own turn of the head is as quick as they make it; turning to meet someone's eyes is unhurried)
            _turnYaw = Mathf.Lerp(_turnYaw, wantYaw, best == null && !photoFocus.HasValue ? 1f - Mathf.Exp(-14f * Time.deltaTime) : k);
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
                if (Face != null && Face.Moves(FaceNames[i])) Face.Set(FaceNames[i], _faceNow[i]);
                else ex.SetWeight(keys[i], _faceNow[i]);
            }
            // eyes: shut while asleep, otherwise a blink every few seconds
            float blink = 0f;
            if (want == "sleep") blink = 1f;
            else
            {
                if (Time.time > _blinkAt) { _blinkAt = Time.time + UnityEngine.Random.Range(2.2f, 6f); _blinkFor = 0.13f; }
                if (_blinkFor > 0) { _blinkFor -= Time.deltaTime; blink = 1f; }
            }
            if (Face != null && Face.Moves("blink")) { _lid = Mathf.MoveTowards(_lid, blink, Time.deltaTime * 16f); Face.Set("blink", _lid); }      // (a made lid travels; it doesn't snap)
            else ex.SetWeight(UniVRM10.ExpressionKey.Blink, blink);
        }

        void Update()
        {
            Faces();
            if (Animator == null || Animator.runtimeAnimatorController == null) return;
            if (Flopped) return;
            if (_lasting != null && (speed > 0.4f || seated))
            {
                Animator.CrossFadeInFixedTime("Move", 0.25f);
                _lasting = null;
            }
            SwimDrive();
            Animator.speed = !seated && !flying && speed > 4.7f ? Mathf.Min(2.2f, speed / 4.2f) : 1f;      // (in running shoes the legs really do go faster)
            Animator.SetFloat(SpeedId, seated || flying ? 0f : speed, 0.12f, Time.deltaTime);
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
        /// <summary>Turns a bone that bends on a hinge (a forearm at the elbow): about the hinge first, then whatever little is
        /// left. Turning the shortest way, a forearm folding nearly back on itself (a hand close in to the shoulder) has no
        /// settled way to turn, and the arm flaps from frame to frame; about its hinge it always bends the one way.</summary>
        static void AimHinged(Transform bone, Vector3 pointing, Vector3 want, Vector3 hinge, float w)
        {
            if (pointing.sqrMagnitude < 1e-6f || hinge.sqrMagnitude < 1e-8f) { Aim(bone, pointing, want, w); return; }
            hinge.Normalize(); var p = pointing.normalized;
            Vector3 pp = Vector3.ProjectOnPlane(p, hinge), wp = Vector3.ProjectOnPlane(want, hinge);
            var first = pp.sqrMagnitude > 1e-6f && wp.sqrMagnitude > 1e-6f ? Quaternion.AngleAxis(Vector3.SignedAngle(pp, wp, hinge), hinge) : Quaternion.identity;
            var turn = Quaternion.FromToRotation(first * p, want) * first;
            bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, w) * bone.rotation;
        }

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
            /// <summary>Going round somebody: the elbow out to the side rather than down.</summary>
            public bool around;
            internal float weight, gripNow;
            internal Vector3 world, rel;      // (rel: where it is going, from whoever's body it is: the easing is done there)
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
                    if (flying && _flyW > 0.999f) continue;      // (in the air nobody bends at the waist or squats to reach: there is no floor to reach down to)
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
                    float grounded = flying ? 1f - Mathf.SmoothStep(0, 1, _flyW) : 1f;      // (less and less as the flying pose comes on; down again, at once: a hand goes to the ground in a hard landing)
                    want = Mathf.Max(want, need * Mathf.SmoothStep(0, 1, c.weight) * grounded);
                    // still short after bending as far as a back goes: the knees do the rest (down to the floor)
                    if (nearest < float.MaxValue && nearest > reach) wantCrouch = Mathf.Max(wantCrouch, (nearest - reach) * 1.2f * Mathf.SmoothStep(0, 1, c.weight) * grounded);
                }
            if (_dipFor > 0) wantCrouch = Mathf.Max(wantCrouch, _dip);      // (the knees give on landing)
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
            bool phone = !c.worldTarget.HasValue && (c.local - PhoneLocal).sqrMagnitude < 0.0009f;
            // the phone is held the way I look: where my head is turned from my body (in a seat, or with the autopilot
            // flying me) the hand takes it round with my face, as far as an arm does
            var round = phone ? Quaternion.Euler(0, Mathf.Clamp(headYaw, -75f, 75f), 0) : Quaternion.identity;
            if (phone && Mathf.Abs(headYaw) > 0.5f) want = HandTargetWorld(round * c.local);
            // flying with the phone out: it is held before the face, wherever the body's tip has put the face
            if (phone && _flyW > 0.001f && _head != null)
            {
                float scale = (HandTargetWorld(Vector3.forward) - HandTargetWorld(Vector3.zero)).magnitude;
                want = Vector3.Lerp(want, _head.position + _flyFace * (round * PhoneFromHead * scale), Mathf.SmoothStep(0, 1, _flyW));
            }
            // The hand eases to where it is going, and the easing rides with the body. (Until 2026-12-24 it was eased in the
            // world: the point trailed behind by a twelfth of a second of travel, a hand's breadth at a walk but 2.5 m
            // at 30 m/s in the flying shoes, so the arm reached back through the body for it and the body bent and squatted
            // after it. Her report: the avatar "trying to insert its phone into unwanted places on itself".)
            var owner = transform.parent != null ? transform.parent : transform;
            var rel = owner.InverseTransformPoint(want);
            c.rel = c.started && !c.worldTarget.HasValue ? Vector3.Lerp(c.rel, rel, 1f - Mathf.Exp(-12f * Time.deltaTime)) : rel;
            c.world = c.worldTarget.HasValue ? want : owner.TransformPoint(c.rel);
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
            var bend = Vector3.ProjectOnPlane(c.around ? side * 1.5f - owner.up * 0.35f : -owner.up + side * 0.6f - owner.forward * 0.25f, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(-owner.up, dir);
            bend.Normalize();
            float cosA = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
            var elbowWant = S + dir * (a * cosA) + bend * (a * Mathf.Sqrt(1f - cosA * cosA));
            Aim(upper, E - S, (elbowWant - S).normalized, w);
            E = lower.position; H = HandPosition(right) ?? hand.position;
            c.missMid = (E - elbowWant).magnitude;
            AimHinged(lower, H - E, (S + dir * d - E).normalized, Vector3.Cross(dir, bend), w);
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
            if (Flopped) { LimpView(1f); OwnersView(); return; }      // limp: the limbs are where they have fallen
            Untumble();
            Rise();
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
            if (_swimW < 0.5f) Straighten();
            SwimPose();
            RidePose();
            FlyPose();
            HeroPose();
            Gaze();
            if (_head != null && (Mathf.Abs(pitch) > 0.01f || Mathf.Abs(_turnYaw) > 0.1f || Mathf.Abs(_turnPitch) > 0.1f))
            {
                var axis = transform.right;      // turning about +right by a positive angle tips the face down, matching the camera
                float p = Mathf.Clamp(pitch * (1f - 0.75f * _swimGo * _swimW) * (1f - 0.8f * flyFlat * _flyW) + _turnPitch, -70f, 70f);
                var up = transform.up;
                // a neck turns so far; past that the shoulders come round (looking over one's shoulder)
                float neckYaw = Mathf.Clamp(_turnYaw, -70f, 70f), chestYaw = _turnYaw - neckYaw;
                if (Mathf.Abs(chestYaw) > 0.1f) { Turn(HumanBodyBones.Spine, up, chestYaw * 0.45f); Turn(HumanBodyBones.Chest, up, chestYaw * 0.55f); }
                if (_neck != null) _neck.rotation = Quaternion.AngleAxis(neckYaw * 0.4f, up) * Quaternion.AngleAxis(p * 0.4f, axis) * _neck.rotation;
                _head.rotation = Quaternion.AngleAxis(neckYaw * 0.6f, up) * Quaternion.AngleAxis(p * 0.6f, axis) * _head.rotation;
            }
            TurnSteps();
            Gesture();
            Hug();
            ArmsAndHands();
            AirPose();
            Feet();
            Flinching();
            Eyes();
            // First person: the view sits where the face is and turns as a head does, about the joint at the base of the
            // skull. Looking down swings the eyes forward and down over the chest (no headless body underneath), and
            // when the back bends to reach low the view goes with the head and leans too.
            if (ownerCamera != null && _head != null)
            {
                float target = seated || riding != null ? 0f : Mathf.Clamp01(_bend / 6f);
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
            if (Rising) LimpView(1f - Mathf.SmoothStep(0, 1, _rise));
            HandstandArms();
            Tumble();
            HandstandPlant();
            OwnersView();
        }

        void OwnersView()
        {
            // The owner looks out from inside the head, so their own view must never draw it. The body is in two copies
            // (SplitForOwner): one without the head for the owner's own view, the whole one for mirrors, photos and
            // looking from behind; which the main view gets is set here, in the same breath as everything else.
            if (mine)
            {
                var cam = Camera.main;
                if (cam != null) cam.cullingMask = Mask(cam.cullingMask, Split && hideHeadForOwner);
            }
            // (a model that couldn't be split has its head shrunk away instead, as before)
            HeadShrunk = !Split && hideHeadForOwner && !showHeadForSelfie;
            if (_head != null) _head.localScale = HeadShrunk ? Vector3.one * 0.0001f : Vector3.one;
        }

        // ------------------------------------------------------------------ the owner's own view never has the head in it

        /// <summary>Drawn only for the owner's own eyes (their body without the head) / only for every other view (the whole body).</summary>
        public const int OwnEyesLayer = 9, OtherViewsLayer = 10;
        /// <summary>This is my own body (set by whoever owns it).</summary>
        public bool mine;
        /// <summary>The body is in two copies, one headless for the owner's own eyes.</summary>
        public bool Split { get; private set; }
        public bool HeadShrunk { get; private set; }

        /// <summary>What a camera draws: from inside my own head, the headless copy; from anywhere else, the whole one.</summary>
        public static int Mask(int mask, bool fromInsideMyHead) =>
            fromInsideMyHead ? (mask | 1 << OwnEyesLayer) & ~(1 << OtherViewsLayer) : (mask | 1 << OtherViewsLayer) & ~(1 << OwnEyesLayer);

        /// <summary>The layer for something fixed to one of a body's bones: on my own head it belongs to the other views only.</summary>
        public static int LayerOn(Transform bone)
        {
            var body = bone != null ? bone.GetComponentInParent<AvatarBody>() : null;
            if (body != null && body.Split && body._head != null && bone.IsChildOf(body._head)) return OtherViewsLayer;
            return bone != null ? bone.gameObject.layer : 0;
        }

        /// <summary>Makes the owner's copy of the body: every part that hangs on the head (face, hair, hats) is drawn for
        /// other views only, and a copy with the head's part cut away is drawn for the owner's own. Nothing is shown or
        /// hidden from frame to frame after this, so the head cannot flash into the owner's view.</summary>
        public async Task SplitForOwner()
        {
            if (Split || Vrm == null || Vrm.Vrm == null) return;
            try
            {
                var fp = Vrm.Vrm.FirstPerson;
                // every part the model doesn't speak for is worked out from which bones it hangs on
                var listed = new HashSet<string>();
                foreach (var f in fp.Renderers) listed.Add(f.Renderer);
                foreach (var r in GetComponentsInChildren<Renderer>(true))
                {
                    if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;
                    string path = UniGLTF.UnityExtensions.RelativePathFrom(r.transform, transform);
                    if (listed.Add(path)) fp.Renderers.Add(new RendererFirstPersonFlags { Renderer = path, FirstPersonFlag = UniGLTF.Extensions.VRMC_vrm.FirstPersonType.auto });
                }
                await fp.SetupAsync(gameObject, new UniGLTF.RuntimeOnlyAwaitCaller(), true, OwnEyesLayer, OtherViewsLayer);
                if (this == null) return;
                int made = 0, whole = 0;
                foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (r.gameObject.layer == OtherViewsLayer) whole++;
                    if (r.gameObject.layer != OwnEyesLayer || !r.name.StartsWith("_headless_")) continue;
                    var from = r.transform.parent != null ? r.transform.parent.GetComponent<SkinnedMeshRenderer>() : null;
                    r.enabled = from == null || from.enabled;
                    r.updateWhenOffscreen = true;
                    r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
                    if (from != null)
                    {
                        r.shadowCastingMode = from.shadowCastingMode; r.receiveShadows = from.receiveShadows; r.localBounds = from.localBounds;
                        for (int i = 0; i < Mathf.Min(r.sharedMesh.blendShapeCount, from.sharedMesh.blendShapeCount); i++) r.SetBlendShapeWeight(i, from.GetBlendShapeWeight(i));
                    }
                    made++;
                }
                Split = whole > 0;
                Debug.Log($"[Avatar] my body is in two copies: {whole} part(s) for other views only, {made} headless for my own eyes");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Avatar] couldn't make a headless copy for my own view (the head is shrunk away instead): " + e.Message);
            }
        }

        // ------------------------------------------------------------------ measuring (test: -tg-gazetest)

        public static readonly bool Measuring = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-gazetest") >= 0;
        readonly Dictionary<Transform, Quaternion> _rest = new Dictionary<Transform, Quaternion>();
        Transform _eyeL, _eyeR;
        Vector3 _eyesOnHead;
        bool _hasEyes;
        float _measureAt;
        string _eyeNote = "";

        /// <summary>The model has just loaded and stands in its rest pose: remember how each bone is turned, measured from
        /// the model's own root, so later "how far is the head tipped" has something to be measured against.</summary>
        /// <summary>How a bone was turned when the model stood in its rest pose (arms out), measured from the model's own root.
        /// Clothes are fitted from this, whatever the body happens to be doing when they are put on.</summary>
        public bool RestOf(Transform bone, out Quaternion rest)
        {
            rest = Quaternion.identity;
            return bone != null && _rest.TryGetValue(bone, out rest);
        }

        void RememberRest()
        {
            // (the animation system's skeleton often leaves the eyes out; the model's own list has them)
            var human = Vrm != null ? Vrm.GetComponent<UniHumanoid.Humanoid>() : null;
            _eyeL = human != null && human.LeftEye != null ? human.LeftEye : Animator.GetBoneTransform(HumanBodyBones.LeftEye);
            _eyeR = human != null && human.RightEye != null ? human.RightEye : Animator.GetBoneTransform(HumanBodyBones.RightEye);
            var inv = Quaternion.Inverse(transform.rotation);
            foreach (var b in new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head,
                HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm,
                HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
            {
                var t = Animator.GetBoneTransform(b);
                if (t != null) _rest[t] = inv * t.rotation;
            }
            FindEyes();
            foreach (var t in new[] { _eyeL, _eyeR }) if (t != null) _rest[t] = inv * t.rotation;
            if (_head != null && _eyeL != null && _eyeR != null)
            {
                float size = Mathf.Max(1e-4f, transform.lossyScale.x);
                _eyesOnHead = Quaternion.Inverse(_head.rotation) * ((_eyeL.position + _eyeR.position) * 0.5f - _head.position) / size;
                _hasEyes = true;
            }
            EyeReach();
            gameObject.AddComponent<AvatarEyes>().body = this;
            if (Measuring) gameObject.AddComponent<AvatarMeasure>().body = this;
        }

        float _eyeGain = 1f;
        bool _eyesMove, _lookByFace;
        /// <summary>How this model's face is moved (see AvatarFace).</summary>
        public AvatarFace Face { get; private set; }

        /// <summary>The mouth opens this far (0 shut, 1 wide) as the person speaks.</summary>
        public void Mouth(float open)
        {
            open = Mathf.Clamp01(open);
            if (Face != null && Face.Moves("aa")) Face.Set("aa", open);
            else if (Vrm != null && Vrm.Runtime != null) Vrm.Runtime.Expression.SetWeight(ExpressionKey.Aa, open);
        }

        /// <summary>Finds a model's eye bones when the model doesn't say which they are (many don't: then nothing ever
        /// turned their eyes, and they stared wherever the head pointed): the bones under the head named as eyes, one
        /// each side of the face, that some part of the mesh hangs on.</summary>
        void FindEyes()
        {
            if (_head == null || (_eyeL != null && _eyeR != null)) return;
            var skinned = new HashSet<Transform>();
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true)) foreach (var bone in smr.bones) if (bone != null) skinned.Add(bone);
            Transform l = null, r = null; int dl = int.MaxValue, dr = int.MaxValue;
            foreach (var t in _head.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (!n.Contains("eye") || n.Contains("brow") || n.Contains("lid") || n.Contains("lash") || n.Contains("tear") || n.Contains("occl") || n.Contains("socket")) continue;
                if (!skinned.Contains(t)) continue;
                int depth = 0; for (var p = t; p != null && p != _head; p = p.parent) depth++;
                float x = transform.InverseTransformPoint(t.position).x - transform.InverseTransformPoint(_head.position).x;
                if (x < -0.008f && depth < dl) { l = t; dl = depth; }
                if (x > 0.008f && depth < dr) { r = t; dr = depth; }
            }
            if (l != null && r != null) { _eyeL = l; _eyeR = r; _eyeNote = $"eye bones found by name ({l.name}, {r.name}); "; }
        }

        /// <summary>How far the eye bones turn for what is asked. A real eyeball turns exactly as far as it looks. A drawn
        /// pupil on a nearly flat eye has to slide as far across the eye as a real one would (about its own width for
        /// every 60 degrees), and how many degrees of the bone that takes depends on how far the pupil sits from the
        /// bone: measured here, on each model, from the mesh that hangs on its eye bones.</summary>
        void EyeReach()
        {
            if (_eyeL == null || _eyeR == null) { _eyeNote += "no eye bones: the eyes are moved by the face's own shapes, if it has them"; return; }
            float depth = 0, width = 0; int n = 0;
            try
            {
                foreach (var eye in new[] { _eyeL, _eyeR })
                {
                    Vector3 fwd = Quaternion.Inverse(eye.rotation) * transform.forward, right = Quaternion.Inverse(eye.rotation) * transform.right;
                    foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        int k = Array.IndexOf(smr.bones, eye);
                        var mesh = smr.sharedMesh;
                        if (k < 0 || mesh == null || !mesh.isReadable) continue;
                        var bw = mesh.boneWeights; var vs = mesh.vertices; var bind = mesh.bindposes[k];
                        float lo = float.MaxValue, hi = float.MinValue, sum = 0; int c = 0;
                        for (int i = 0; i < bw.Length; i++)
                        {
                            var q = bw[i];
                            float held = (q.boneIndex0 == k ? q.weight0 : 0) + (q.boneIndex1 == k ? q.weight1 : 0) + (q.boneIndex2 == k ? q.weight2 : 0) + (q.boneIndex3 == k ? q.weight3 : 0);
                            if (held < 0.5f) continue;
                            var p = bind.MultiplyPoint3x4(vs[i]);
                            float x = Vector3.Dot(p, right); lo = Mathf.Min(lo, x); hi = Mathf.Max(hi, x);
                            sum += Vector3.Dot(p, fwd); c++;
                        }
                        if (c < 3) continue;
                        float size = eye.lossyScale.x / Mathf.Max(1e-4f, transform.lossyScale.x);
                        depth += sum / c * size; width += (hi - lo) * size; n++;
                    }
                }
            }
            catch (Exception e) { _eyeNote += "couldn't measure the eyes: " + e.Message + "; "; n = 0; }
            // a ball around the bone (its middle at the bone): turns as far as it looks. Flat, out in front: by its width over its distance.
            _eyeGain = 1f;
            if (n > 0 && depth / n > 0.25f * width / n) _eyeGain = Mathf.Clamp(width / n / (depth / n), 0.35f, 1.3f);
            // Nothing hangs on them (the eyes are part of the face itself, as on Cappie's model): turning them moves
            // nothing, so the eyes look wherever the face points, and the head does all of the looking.
            _eyesMove = n > 0;
            _eyeNote += n > 0 ? $"what hangs on the eye bones is {width / n * 1000:0.0} mm wide, its middle {depth / n * 1000:0.0} mm out in front of them: the bones turn {_eyeGain:0.00} of the way asked" : "nothing hangs on the eye bones (the eyes are part of the face): the head does all the looking";
            if (Measuring) Debug.Log($"[Measure] {name} eyes: {_eyeNote}");
        }

        /// <summary>Turns the eye bones to look at what they are looking at, each from where it is (so close things are
        /// looked at with both eyes turned in). Run after the model's own eye movement, which it replaces, and before
        /// mirrors take their picture.</summary>
        public void TurnEyes()
        {
            if (_lookByFace && Face != null && _head != null && _gaze != null)
            {
                var to = Quaternion.Inverse(HeadFacing) * (_gazePos - EyesWorld);
                if (to.sqrMagnitude < 1e-6f) return;
                float y = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, u = Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                Face.Set("lookright", Mathf.Clamp01(y / 35f)); Face.Set("lookleft", Mathf.Clamp01(-y / 35f));
                Face.Set("lookup", Mathf.Clamp01(u / 20f)); Face.Set("lookdown", Mathf.Clamp01(-u / 25f));
                return;
            }
            if (!_eyesMove || _eyeL == null || _eyeR == null || _head == null || _gaze == null) return;
            var facing = HeadFacing;
            foreach (var eye in new[] { _eyeL, _eyeR })
            {
                if (!_rest.TryGetValue(eye, out var rest)) continue;
                var local = Quaternion.Inverse(facing) * (_gazePos - eye.position);
                if (local.sqrMagnitude < 1e-6f) continue;
                float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -35f, 35f);
                float up = Mathf.Clamp(Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -25f, 20f);
                eye.rotation = facing * Quaternion.Euler(-up * _eyeGain, yaw * _eyeGain, 0f) * rest;
            }
        }

        /// <summary>How a bone is turned from its rest, seen in the model's own space (what was straight ahead and
        /// upright at rest, now).</summary>
        Quaternion FromRest(Transform t)
        {
            if (t == null || !_rest.TryGetValue(t, out var rest)) return Quaternion.identity;
            return Quaternion.Inverse(transform.rotation) * t.rotation * Quaternion.Inverse(rest);
        }
        Quaternion FromRest(HumanBodyBones b) => FromRest(Animator.GetBoneTransform(b));

        static string Tip(Quaternion q)
        {
            Vector3 up = q * Vector3.up, f = q * Vector3.forward;
            // side: + leans to its right; nod: + tips forward (down); turn: + turned to its right
            return $"side {Mathf.Atan2(up.x, up.y) * Mathf.Rad2Deg:0.0} nod {Mathf.Atan2(up.z, up.y) * Mathf.Rad2Deg:0.0} turn {Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg:0.0}";
        }

        public void Measure()
        {
            if (Time.time < _measureAt || Animator == null) return;
            _measureAt = Time.time + 3f;
            var sb = new System.Text.StringBuilder();
            sb.Append($"[Measure] {name} mine={(transform.parent != null && transform.parent.GetComponent<Together.Player.FirstPersonController>() != null)} hideHead={hideHeadForOwner} walk={walk} speed={speed:0.00} seated={seated} pitch={pitch:0.0} meeting={(_meeting != null ? _meeting.name : _inMirror ? "own reflection" : "nobody")} split={Split} face=[{(Face != null ? Face.Report : "none")}] straightened by yaw {_biasYaw * _straight:0.0} nod {_biasNod * _straight:0.0}; {_eyeNote}\n");
            foreach (var b in new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head })
                if (Animator.GetBoneTransform(b) != null) sb.Append($"   {b}: {Tip(FromRest(b))}\n");
            if (Face != null && _head != null && Face.Iris(out var iris))
            {
                var off = iris - _head.position;

                sb.Append($"   an iris is {Vector3.Dot(off, transform.forward) * 1000:0} mm in front of the head joint, {Vector3.Dot(off, transform.right) * 1000:0} mm to the body's right, {Vector3.Dot(off, transform.up) * 1000:0} mm above it\n");
            }
            if (_head != null && _hips != null)
            {
                var h = transform.InverseTransformPoint(_head.position); var p = transform.InverseTransformPoint(_hips.position);
                sb.Append($"   head stands at x {h.x:0.000} z {h.z:0.000}; hips at x {p.x:0.000} z {p.z:0.000} (0 is over the feet's middle)\n");
            }
            if (Vrm != null && Vrm.Runtime != null && _gaze != null)
            {
                sb.Append($"   asked of the eyes: right {Vrm.Runtime.LookAt.Yaw:0.0} up {Vrm.Runtime.LookAt.Pitch:0.0}\n");
                foreach (var (eye, b) in new[] { (_eyeL, HumanBodyBones.LeftEye), (_eyeR, HumanBodyBones.RightEye) })
                {
                    if (eye == null) { sb.Append($"   {b}: no bone\n"); continue; }
                    var looks = transform.rotation * FromRest(eye) * Vector3.forward;
                    var want = (_gaze.position - eye.position).normalized;
                    var inv = Quaternion.Inverse(transform.rotation);
                    Vector3 l = inv * looks, w = inv * want;
                    float yawL = Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg, yawW = Mathf.Atan2(w.x, w.z) * Mathf.Rad2Deg;
                    float upL = Mathf.Asin(Mathf.Clamp(l.y, -1, 1)) * Mathf.Rad2Deg, upW = Mathf.Asin(Mathf.Clamp(w.y, -1, 1)) * Mathf.Rad2Deg;
                    sb.Append($"   {b}: looks right {yawL:0.0} up {upL:0.0}; its target is right {yawW:0.0} up {upW:0.0}; MISSES by right {Mathf.DeltaAngle(yawW, yawL):0.0} up {upL - upW:0.0} (total {Vector3.Angle(looks, want):0.0}), target {(_gaze.position - eye.position).magnitude:0.00} m away, eye at {transform.InverseTransformPoint(eye.position)}\n");
                }
                sb.Append($"   EyesWorld (in model space) {transform.InverseTransformPoint(EyesWorld)} head joint {transform.InverseTransformPoint(_head.position)}\n");
            }
            Debug.Log(sb.ToString());
        }

        /// <summary>The phone's selfie camera is on: the head stays whole for whole frames (the body's shape is worked out
        /// once a frame, so showing it for one camera's picture alone comes too late); the owner's own view keeps out of
        /// it by starting a little further forward.</summary>
        public bool showHeadForSelfie;

        /// <summary>Shows or hides the owner's own head for one camera's picture (a selfie shows your face).</summary>
        public void HeadVisibleForNow(bool visible)
        {
            if (_head != null) _head.localScale = Split || visible || !hideHeadForOwner || showHeadForSelfie ? Vector3.one : Vector3.one * 0.0001f;
        }
    }

    /// <summary>Turns the body's eyes after the model has done its own moving (which runs at 11000) and before the mirrors
    /// take their pictures (11500).</summary>
    [DefaultExecutionOrder(11200)]
    public class AvatarEyes : MonoBehaviour
    {
        public AvatarBody body;
        void LateUpdate() { if (body != null) body.TurnEyes(); }
    }

    /// <summary>Test only (-tg-gazetest): writes the body's measurements after everything else has moved it this frame.</summary>
    [DefaultExecutionOrder(12000)]
    public class AvatarMeasure : MonoBehaviour
    {
        public AvatarBody body;
        void LateUpdate() { if (body != null) body.Measure(); }
    }
}
