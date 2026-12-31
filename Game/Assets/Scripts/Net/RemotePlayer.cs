using Together.Moving;
using UnityEngine;

namespace Together.Net
{
    /// <summary>
    /// Another player in the apartment. Until they have a VRM avatar loaded they are shown as a simple stand-in figure
    /// with their name above it. Movement is smoothed between the updates that arrive from the network.
    /// </summary>
    public class RemotePlayer : MonoBehaviour
    {
        public byte id;
        public string playerName;
        /// <summary>When they came in (the loading screen gives them a moment to say what they look like).</summary>
        [System.NonSerialized] public float since;
        public bool Seated { get; private set; }
        /// <summary>The way they walk (AvatarBody.walk), as they last said.</summary>
        [System.NonSerialized] public int Walk;

        Transform _head, _label; TextMesh _labelText; int _bondStamp = -1;
        Vector3 _targetPos;
        /// <summary>Where their own game last said they are (they are drawn a little behind that, or ahead of it).</summary>
        public Vector3 HeardAt => _hasTarget ? _targetPos : transform.position;
        float _targetYaw, _targetPitch;
        /// <summary>How far their head is turned from the way their body faces (degrees, + to their right).</summary>
        [System.NonSerialized] public float headTurn;
        /// <summary>On a pogo stick (1), a unicycle (2), their hands (3): on which toy, and its spring squeezed or their lean (Tricks/Toy).</summary>
        [System.NonSerialized] public byte trick; [System.NonSerialized] public string trickKey; [System.NonSerialized] public float trickA, trickB;
        /// <summary>On a ramp, in the air off one, on a rail: how they stand and what turns (Player/FirstPersonController.Skate.cs).</summary>
        [System.NonSerialized] public Together.Player.SkateShow skate;
        Vector3 _handAt;
        bool _hasTarget;

        /// <summary>Their VRM, once it has arrived. Until then the stand-in figure is shown.</summary>
        public Together.Avatars.AvatarBody body;

        /// <summary>Where their head is: the avatar's head bone once it has loaded, the stand-in's head before.</summary>
        public Transform HeadAnchor
        {
            get
            {
                if (body != null && body.Animator != null)
                {
                    var h = body.Animator.GetBoneTransform(HumanBodyBones.Head);
                    if (h != null) return h;
                }
                return _head != null ? _head : transform;
            }
        }

        public void SetAvatar(Together.Avatars.AvatarBody avatar)
        {
            if (body != null) Destroy(body.gameObject);
            body = avatar;
            Together.Avatars.AvatarProbe.Stage(avatar.gameObject, playerName, "3 about to attach to remote player (player yaw " + transform.eulerAngles.y.ToString("0") + ")");
            avatar.transform.SetParent(transform, false);
            avatar.transform.localPosition = Vector3.zero;
            avatar.transform.localRotation = Quaternion.identity;
            foreach (var r in GetComponentsInChildren<MeshRenderer>())      // put the stand-in away, keep the name
                if (r.transform != _label && !r.transform.IsChildOf(avatar.transform)) r.enabled = false;
            if (_label != null) _label.localPosition = new Vector3(0, avatar.EyeHeight + 0.28f, 0);
            Together.Avatars.AvatarProbe.Stage(avatar.gameObject, playerName, "4 attached to remote player");
        }

        static readonly Color[] Tints =
        {
            new Color(1.0f, 0.55f, 0.62f), new Color(0.55f, 0.78f, 0.95f), new Color(0.62f, 0.86f, 0.62f), new Color(1.0f, 0.82f, 0.5f),
        };

        public static RemotePlayer Create(byte id, string name)
        {
            var go = new GameObject($"Player {id} ({name})");
            var p = go.AddComponent<RemotePlayer>();
            p.id = id;
            p.playerName = name;
            p.since = Time.unscaledTime;

            var tint = Tints[id % Tints.Length];
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(go.transform, false);
            body.transform.localPosition = new Vector3(0, 0.62f, 0);
            body.transform.localScale = new Vector3(0.42f, 0.62f, 0.3f);
            Paint(body, tint);

            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(head.GetComponent<Collider>());
            head.transform.SetParent(go.transform, false);
            head.transform.localPosition = new Vector3(0, 1.42f, 0);
            head.transform.localScale = Vector3.one * 0.3f;
            Paint(head, Color.Lerp(tint, Color.white, 0.5f));
            p._head = head.transform;

            var nose = GameObject.CreatePrimitive(PrimitiveType.Sphere);     // so you can tell which way they are looking
            Destroy(nose.GetComponent<Collider>());
            nose.transform.SetParent(head.transform, false);
            nose.transform.localPosition = new Vector3(0, -0.05f, 0.5f);
            nose.transform.localScale = Vector3.one * 0.22f;
            Paint(nose, tint);

            var label = new GameObject("Name");
            label.transform.SetParent(go.transform, false);
            label.transform.localPosition = new Vector3(0, 1.78f, 0);
            var text = label.AddComponent<TextMesh>();
            text.text = name;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 64;
            text.characterSize = 0.018f;
            text.color = Color.white;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null)
            {
                text.font = font;
                label.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            }
            p._label = label.transform;
            return p;
        }

        static void Paint(GameObject go, Color c)
        {
            var r = go.GetComponent<Renderer>();
            var painted = Shader.Find("Together/Painted");      // the built game only ships shaders the scenes use
            if (painted != null) r.sharedMaterial = new Material(painted);
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", c);
            block.SetColor("_Color", c);
            r.SetPropertyBlock(block);
        }

        public void SetTarget(Vector3 pos, float yaw, float pitch, bool seated)
        {
            float since = Time.time - _heardAt; _heardAt = Time.time; var went = pos - _targetPos;
            _goes = !_hasTarget || since > 0.4f || went.magnitude > 12f ? Vector3.zero : Vector3.Lerp(_goes, went / Mathf.Max(since, 0.02f), 0.45f);
            Heard(pos, yaw, since, went.magnitude); _fast.Hear(pos, yaw, Time.time, 14f); if (_fast.Heard > 2 && _goes != Vector3.zero) _goes = _fast.Goes;
            _targetPos = pos;
            _targetYaw = yaw;
            _targetPitch = pitch;
            Seated = seated;
            if (!_hasTarget)
            {
                transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
                _hasTarget = true;
            }
        }

        /// <summary>The key of what they are carrying in their hand (null: nothing).</summary>
        [System.NonSerialized] public string carrying;
        /// <summary>What they are riding (or wheeling), and their place on it.</summary>
        [System.NonSerialized] public string rideKey;
        [System.NonSerialized] public int rideSeat;
        /// <summary>The wings they have on, and whether they are flying on them.</summary>
        [System.NonSerialized] public string wingKey, wingLook;
        [System.NonSerialized] public bool winging;
        /// <summary>The shoes they have on, whether they are flying in them, and how their streak looks.</summary>
        [System.NonSerialized] public string shoeKey, streak, gloveKey, orbLook;
        /// <summary>Seconds' worth of light between their hands (the comet gloves).</summary>
        [System.NonSerialized] public float charge;
        [System.NonSerialized] public bool soaring;
        /// <summary>How many times their own size they are (moonring mushrooms).</summary>
        [System.NonSerialized] public float size = 1f;
        Vector3 _goes; float _heardAt;
        [System.NonSerialized] public byte rideBell;
        /// <summary>The balloon, tram or boat they are in, which place (-1: walking about), and where in it.</summary>
        [System.NonSerialized] public string aboard;
        [System.NonSerialized] public int aboardSpot;
        [System.NonSerialized] public Vector3 aboardTo, aboardAt;
        string _inIt;
        public bool HandsOut => _rightOn || _leftOn;
        public float LookPitch => _targetPitch;
        /// <summary>Off the ground, and how they are turned in the air; their feet when they kick.</summary>
        bool _swam; float _strokeAt, _handV; Vector3 _tumbleV;
        /// <summary>Their splashes, made here from what they do (going in, strokes, climbing out).</summary>
        void SplashAbout(Vector3 before)
        {
            if (!swimming && !_swam) return;
            var v = (transform.position - before) / Mathf.Max(Time.deltaTime, 1e-4f);
            if (body != null) body.swimSpeed = Mathf.Lerp(body.swimSpeed, Mathf.Min(v.magnitude, 4f), 1f - Mathf.Exp(-8f * Time.deltaTime));
            bool turn = swimming != _swam; _swam = swimming;
            if (!Together.World.Water.Over(transform.position + Vector3.up, out float top, out _)) return;
            var at = new Vector3(transform.position.x, top, transform.position.z);
            float flat = new Vector2(v.x, v.z).magnitude;
            if (turn) { _strokeAt = Time.time; Together.World.Water.Splash(at, swimming ? Mathf.Clamp01(0.12f + Mathf.Max(0, -v.y) / 6f) : 0.25f); }
            else if (flat > 0.5f && top - transform.position.y < (body != null ? body.EyeHeight : 1.5f) + 0.3f && Time.time - _strokeAt > Mathf.Lerp(1.15f, 0.62f, flat / 2.7f))
            { _strokeAt = Time.time; Together.World.Water.Splash(at + transform.forward * 0.4f, Mathf.Lerp(0.06f, 0.2f, flat / 2.7f)); }
        }

        [System.NonSerialized] public bool airborne, footL, footR, swimming, carried;
        [System.NonSerialized] public Quaternion tumble = Quaternion.identity;
        [System.NonSerialized] public float tuck;
        [System.NonSerialized] public Vector2 footLAt, footRAt;

        // Where they were, as it was heard: on foot they are shown a moment behind (longer when the news of them comes
        // unevenly), gliding from one place they really were to the next, so a late message is not seen as a jerk.
        readonly System.Collections.Generic.List<(float t, Vector3 pos, float yaw)> _been = new System.Collections.Generic.List<(float, Vector3, float)>();
        float _gap = 0.05f, _behind = 0.1f;
        void Heard(Vector3 pos, float yaw, float since, float went)
        {
            if (!_hasTarget || since > 1.5f || went > 5f) _been.Clear();      // (set down somewhere else: no gliding across)
            else _gap = since > _gap ? Mathf.Lerp(_gap, since, 0.6f) : Mathf.Lerp(_gap, since, 0.04f);
            _been.Add((Time.time, pos, yaw));
            if (_been.Count > 24) _been.RemoveAt(0);
        }
        // Riding or flying they are shown where they are by now, at the speed they go, and what was guessed wrong is made good
        // softly: neither trailing behind nor surging along with every message.
        readonly NetGlide _fast = new NetGlide(); string _wasOn; int _wasOnSeat; bool _wasFast;
        /// <summary>Just on a ride, or off it: they are there at once (or the ride would come over to them), and are seen to step over.</summary>
        void OnAndOff(bool craft)
        {
            string on = rideKey != null && rideSeat != Together.Build.Ride.Wheeled ? rideKey : null;
            if (on == _wasOn && (on == null || rideSeat == _wasOnSeat)) return;
            bool leapt = on == null && airborne; _wasOn = on; _wasOnSeat = rideSeat; if (craft || leapt || (transform.position - _targetPos).sqrMagnitude > 9f) return;
            var was = transform.position; float yaw = transform.eulerAngles.y;
            transform.SetPositionAndRotation(_targetPos, Quaternion.Euler(0, _targetYaw, 0)); _been.Clear(); _been.Add((Time.time, _targetPos, _targetYaw)); _fast.Forget(); _fast.Hear(_targetPos, _targetYaw, Time.time);
            Slide.From(gameObject, was, yaw);
        }
        bool Glide(out Vector3 pos, out float yaw)
        {
            pos = _targetPos; yaw = _targetYaw;
            _behind = Mathf.MoveTowards(_behind, Mathf.Clamp(_gap * 1.6f, 0.09f, 0.45f), 0.25f * Time.deltaTime);
            if (_been.Count < 2) return false;
            float at = Time.time - _behind;
            if (at <= _been[0].t) { pos = _been[0].pos; yaw = _been[0].yaw; return true; }
            for (int i = _been.Count - 1; i > 0; i--)
            {
                var a = _been[i - 1]; var b = _been[i];
                if (at < a.t) continue;
                float u = Mathf.Clamp01((at - a.t) / Mathf.Max(b.t - a.t, 1e-4f));
                pos = Vector3.Lerp(a.pos, b.pos, u); yaw = Mathf.LerpAngle(a.yaw, b.yaw, u);
                return true;
            }
            return true;
        }

        /// <summary>They have got up: straight to where they now stand (the body eases up from where it lay).</summary>
        public void HereNow() { if (_hasTarget) { transform.position = _targetPos; _been.Clear(); } }

        /// <summary>They say they are lying in a heap (in every movement update).</summary>
        [System.NonSerialized] public bool down;
        float _upFor;

        bool _rightOn, _leftOn;
        Vector3 _rightLocal, _leftLocal;
        float _grip;

        /// <summary>Their hands, as they last sent them (in their own space).</summary>
        public void SetHands(bool rightOn, Vector3 right, bool leftOn, Vector3 left, float grip)
        {
            _rightOn = rightOn; _rightLocal = right;
            _leftOn = leftOn; _leftLocal = left;
            _grip = grip;
        }

        void Update() { using (Hitches.Took("the others")) Every(); }
        void Every()
        {
            if (body != null)
            {
                body.rightHand.on = _rightOn; body.rightHand.local = _rightLocal; body.rightHand.grip = _grip;
                body.leftHand.on = _leftOn; body.leftHand.local = _leftLocal; body.leftHand.grip = _grip;
            }
            if (!_hasTarget) return;
            if (body != null && body.Flopped)
            {
                // lying where they fell: nothing moves them but the fall. But if they have been up for a while in their
                // own game, the news that they got up went missing: up they get, where they really are
                if (down) body.FlopSteer(_targetPos + Vector3.up * 0.5f);      // (thrown a long way: it lands where it lands in their own game)
                _upFor = down ? 0f : _upFor + Time.deltaTime;
                if (_upFor < 1.5f) return;
                Debug.Log($"[Net] {playerName} is up again in their own game: got them up here too ({(transform.position - _targetPos).magnitude:0.0} m away)");
                HereNow();
                body.GetUp();
            }
            _upFor = 0f;
            if (body != null)
            {
                body.swimming = swimming; body.carried = carried; body.carriedV = _goes;
                body.airborne = airborne; body.tuck = tuck; body.easeFeet = true;
                body.tumble = Springs.To(body.tumble, tumble, ref _tumbleV, 5f, 1f, Time.deltaTime);
                // (how far they are over onto their hands is theirs to say, as the turning is, and both ease the same: a guess of
                // how long coming down takes had them upright with their hands still held to the ground, neck-deep in it)
                body.handstand = Mathf.Clamp01(Springs.To(body.handstand, trick == Together.Tricks.Toy.Handstand ? Mathf.Clamp01(trickA > 0.5f ? 1f : trickB) : 0f, ref _handV, 5f, 1f, Time.deltaTime));
                if (trick == 0 && body.handstand < 0.002f) body.handstand = _handV = 0f;
                if (trick == Together.Tricks.Toy.Handstand) { var hs = transform.position - _handAt; hs.y = 0; if (hs.magnitude < 1f) body.handWalk += hs.magnitude; }
                _handAt = transform.position;
                body.leftFoot.on = footL; body.leftFoot.swing = footLAt.x; body.leftFoot.side = footLAt.y;
                body.rightFoot.on = footR; body.rightFoot.swing = footRAt.x; body.rightFoot.side = footRAt.y;
            }
            if (transform.localScale.x != size) transform.localScale = Vector3.one * (Mathf.Abs(transform.localScale.x - size) < 0.003f * size ? size : Mathf.Lerp(transform.localScale.x, size, 1f - Mathf.Exp(-9f * Time.deltaTime)));
            float k = 1f - Mathf.Exp(-14f * Time.deltaTime);
            var before = transform.position;
            var craft = aboard != null ? Together.Fly.Craft.Find(aboard) : null;
            float walked = -1f, turnTo = _targetYaw, turnK = k;
            OnAndOff(craft != null); before = transform.position; bool fast = craft == null && (soaring || winging || carried || rideKey != null);
            if (craft != null)
            {
                if (_inIt != aboard) aboardAt = craft.ToLocal(transform.position);
                var was = aboardAt;
                aboardAt = Vector3.Lerp(aboardAt, aboardTo, k);
                walked = (aboardAt - was).magnitude / Mathf.Max(Time.deltaTime, 1e-4f);
                transform.position = craft.ToWorld(aboardAt);
            }
            // (fast through the air they are drawn where they will be by now, or they would come in jerks)
            else if (fast)
            {
                if (!_wasFast) _fast.Place(transform.position, transform.eulerAngles.y);
                transform.position = _fast.Ahead(Time.time, Time.deltaTime, out turnTo, soaring ? 2.2f : 1.7f); turnK = 1f;
            }
            else if (rideKey == null && Glide(out var here, out float facing))
            {
                // (a soft hand on it, for the change from flying, riding or lying down to walking)
                transform.position = Vector3.Lerp(transform.position, here, 1f - Mathf.Exp(-40f * Time.deltaTime));
                turnTo = facing; turnK = 1f - Mathf.Exp(-30f * Time.deltaTime);
            }
            else transform.position = Vector3.Lerp(transform.position, _targetPos, k);
            _wasFast = fast; _inIt = craft != null ? aboard : null;
            SplashAbout(before);
            if (body != null)
            {
                float v = new Vector2(transform.position.x - before.x, transform.position.z - before.z).magnitude / Mathf.Max(Time.deltaTime, 1e-4f);
                if (rideKey != null && rideSeat != Together.Build.Ride.Wheeled) v = 0;      // (carried along: their legs aren't walking)
                if (winging || soaring) v = 0;
                if (walked >= 0) v = walked;
                v /= Mathf.Max(0.5f, transform.localScale.x);
                body.speed = Mathf.Lerp(body.speed, v, 1f - Mathf.Exp(-10f * Time.deltaTime));
                body.pitch = Mathf.DeltaAngle(0, _targetPitch);
                body.seated = Seated;
                body.walk = Walk;
                body.headYaw = headTurn;
                body.ground = craft != null ? craft.transform : null;
                body.stepTurns = rideKey == null && trick == 0;
            }
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0, turnTo, 0), turnK);
            if (_head != null) _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.Euler(_targetPitch, headTurn, 0), k);
            var cam = Camera.main;
            if (_label != null)
            {
                // in a paint fight nobody in it has a name over their head (a teammate's stays, in the team's color)
                bool hide = NameRule.Hidden(id);
                if (_label.gameObject.activeSelf == hide) _label.gameObject.SetActive(!hide);
                var tint = Together.Games.Fight.NameTint(id) ?? Color.white;
                if (_labelText == null) _labelText = _label.GetComponent<TextMesh>();
                if (_labelText != null && _labelText.color != tint) _labelText.color = tint;
                // engaged or married: it is written under the name, for everyone to see (Love.Hearts)
                if (_labelText != null && _bondStamp != Together.Love.Hearts.Stamp)
                {
                    _bondStamp = Together.Love.Hearts.Stamp;
                    var c = Together.Love.Hearts.Of(playerName);
                    _labelText.richText = true;
                    _labelText.text = c == null ? playerName : playerName + "\n<size=38><color=#ffc2d4>" + (c.Married ? "married to " : "engaged to ") + c.Other(playerName) + "</color></size>";
                }
            }
            if (cam != null && _label != null) _label.rotation = Quaternion.LookRotation(_label.position - cam.transform.position);
        }
    }
}
