using System.Collections.Generic;
using System.Linq;
using Together.Avatars;
using Together.Build;
using Together.Cooking;
using Together.Fly;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Tricks
{
    /// <summary>
    /// Something to get on and keep your balance on: a pogo stick, a unicycle (her asks of 2026-12-21). Use gets on, Use
    /// again gets off. Whoever is on one says so in their movement, with how far the spring is squeezed or how far they
    /// lean, and every game puts the toy under them: the pogo's frame slides down its shaft and the spring squeezes, the
    /// unicycle's wheel rolls with the ground and its pedals go round and stay level, and the rider's body stands on the
    /// pegs holding the bars, or sits on the saddle with its arms out. How it is ridden is in
    /// Player/FirstPersonController.Toys.cs. The models are mine (Art/catalogue_gen/wearkit.py).
    /// </summary>
    [DefaultExecutionOrder(-50)]      // (after everybody has moved, before their bodies are posed)
    public class Toy : MonoBehaviour, IUsable, IWorded
    {
        public class Kind { public string id, name; public bool pogo, uni; public byte code; }
        /// <summary>What a body is doing that is not on a toy at all: standing on its hands.</summary>
        public const byte Handstand = 3;
        static readonly Dictionary<string, Kind> Kinds = new[]
        {
            new Kind { id = "pogo_stick", name = "pogo stick", pogo = true, code = 1 },
            new Kind { id = "unicycle", name = "unicycle", uni = true, code = 2 },
        }.ToDictionary(k => k.id);
        public static Kind KindOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            int cut = id.IndexOfAny(new[] { '@', '#', '~' });
            return Kinds.TryGetValue(cut < 0 ? id : id.Substring(0, cut), out var k) ? k : null;
        }
        public static void Attach(GameObject go, string id) { var k = KindOf(id); if (k != null && go.GetComponent<Toy>() == null) go.AddComponent<Toy>().Set(k); }
        public static readonly List<Toy> All = new List<Toy>();
        public static Toy ByKey(string key) => key != null && Placed.All.TryGetValue(key, out var p) && p != null ? p.GetComponent<Toy>() : null;

        // the models' own measures (metres, before they are made the rider's size)
        public const float PogoTravel = 0.16f, PogoSpring = 0.255f, PogoPeg = 0.374f, WheelRadius = 0.255f, SaddleUp = 0.916f;

        public Kind kind { get; private set; }
        public Placed placed { get; private set; }
        /// <summary>How big it is made for whoever is on it (1: a grown-up).</summary>
        public float Scale { get; private set; } = 1f;
        /// <summary>For checking: how far the wheel has turned (degrees), and how far each foot is from its peg or pedal.</summary>
        public float WheelTurned => _wheel;
        /// <summary>How far the pogo stick's frame has slid down its shaft (metres, in the model's own size).</summary>
        public float FrameDown => kind != null && kind.pogo ? Vector3.Dot(transform.InverseTransformPoint(_p["frame"].t.position) - _p["frame"].pos, -_u) : 0f;
        public Vector2 FeetOff => _body != null ? _body.RideMiss : Vector2.zero;

        class Piece { public Transform t; public Vector3 pos, scale; public Quaternion rel; }
        readonly Dictionary<string, Vector3> _m = new Dictionary<string, Vector3>();
        readonly Dictionary<string, Piece> _p = new Dictionary<string, Piece>();
        Vector3 _u, _b, _scale, _right, _springAxis; Quaternion _own;
        string _footL, _footR, _gripL, _gripR;
        // what is seen of it: the spring giving a little past straight as it lets go, the stick tipped the way it is going, the arms a moment behind the lean
        Moving.Spring _coil, _tipF, _tipR, _seenA, _seenB, _arms; Moving.Felt _felt; float _come; Vector3 _comeAt; Quaternion _comeRot;
        /// <summary>Got on, it comes under them from where it stood; it is not suddenly there.</summary>
        void Stand(Vector3 at, Quaternion rot)
        {
            if (_come > 0) { _come = Mathf.Max(0, _come - Time.deltaTime / 0.3f); float k = Mathf.SmoothStep(0, 1, _come); at += _comeAt * k; rot = Quaternion.Slerp(rot, _comeRot, k); }
            transform.SetPositionAndRotation(at, rot);
        }
        bool _on; float _alone, _wheel; Vector3 _from, _lastAt; AvatarBody _body; Transform _root; Quaternion _tumble = Quaternion.identity;
        readonly AvatarBody.RidingPose _pose = new AvatarBody.RidingPose();
        readonly List<Collider> _off = new List<Collider>();

        void Set(Kind k)
        {
            kind = k; placed = GetComponent<Placed>(); _scale = transform.localScale;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                int cut = t.name.IndexOf("__", System.StringComparison.Ordinal); if (cut < 0) continue;
                string n = t.name.Substring(cut + 2);
                if (n.StartsWith("at_")) _m[n.Substring(3)] = transform.InverseTransformPoint(t.position);
                else _p[n] = new Piece { t = t, pos = transform.InverseTransformPoint(t.position), scale = t.localScale, rel = Quaternion.Inverse(transform.rotation) * t.rotation };
            }
            string[] need = k.pogo ? new[] { "up", "back", "peg_l", "peg_r", "grip_l", "grip_r" } : new[] { "up", "back", "seat", "hub", "pedal_l", "pedal_r" };
            string[] parts = k.pogo ? new[] { "frame", "spring" } : new[] { "wheel", "pedal_l", "pedal_r" };
            if (need.Any(x => !_m.ContainsKey(x)) || parts.Any(x => !_p.ContainsKey(x))) { Debug.LogWarning("[Toy] " + k.id + " is missing a piece or a mark"); kind = null; return; }
            _u = _m["up"].normalized; _b = Vector3.ProjectOnPlane(_m["back"], _u).normalized; _own = Quaternion.LookRotation(-_b, _u); _right = _own * Vector3.right;
            // which of a pair is on the rider's left
            bool LeftIs(string a) => Vector3.Dot(_m[a], _right) < 0;
            if (k.pogo)
            {
                _footL = LeftIs("peg_l") ? "peg_l" : "peg_r"; _footR = _footL == "peg_l" ? "peg_r" : "peg_l";
                _gripL = LeftIs("grip_l") ? "grip_l" : "grip_r"; _gripR = _gripL == "grip_l" ? "grip_r" : "grip_l";
                var ax = _p["spring"].t.InverseTransformDirection(transform.TransformDirection(_u));
                _springAxis = Mathf.Abs(ax.x) > 0.7f ? Vector3.right : Mathf.Abs(ax.y) > 0.7f ? Vector3.up : Vector3.forward;
            }
            else { _footL = LeftIs("pedal_l") ? "pedal_l" : "pedal_r"; _footR = _footL == "pedal_l" ? "pedal_r" : "pedal_l"; }
            gameObject.AddComponent<ToyAfter>().toy = this;
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); var me = Media.Radio.LocalPlayer(); if (me != null && me.OnToy == this) me.ToyGone(); Let(); }

        // ------------------------------------------------------------------ who is on it

        public bool Who(out Transform root, out AvatarBody body, out bool mine, out float a, out float b, out Quaternion tumble)
        {
            root = null; body = null; mine = false; a = b = 0; tumble = Quaternion.identity; var net = NetGame.Instance; var me = Media.Radio.LocalPlayer();
            if (me != null && me.OnToy == this) { root = me.transform; body = net != null ? net.MyBody : null; mine = true; a = me.ToyA; b = me.ToyB; tumble = me.Tumble; return true; }
            if (net != null && placed != null && kind != null) foreach (var o in net.Others) if (o != null && o.trick == kind.code && o.trickKey == placed.key) { root = o.transform; body = o.body; a = o.trickA; b = o.trickB; tumble = o.body != null ? o.body.tumble : o.tumble; return true; }
            return false;
        }
        public bool Taken => Who(out _, out _, out _, out _, out _, out _);
        public string Word(FirstPersonController me) => kind == null || me == null || Taken ? null : "get on";
        public void Use(FirstPersonController by)
        {
            if (kind == null || by == null || Taken) return; var net = NetGame.Instance;
            if (net != null && placed != null && net.HeldByOther(placed.key)) return;
            by.ToyOn(this);
        }
        public void Took(FirstPersonController me) { NetGame.Instance?.SendHandGrab(placed.key, true); }

        /// <summary>Got off: standing beside them; fallen off: lying where it fell.</summary>
        public void PutDown(FirstPersonController me, bool fell)
        {
            var rot = Quaternion.Euler(0, me.transform.eulerAngles.y, 0); var at = me.transform.position + rot * new Vector3(fell ? 0.2f : 0.55f, 0, fell ? 0.5f : 0.1f) * Mathf.Max(Scale, 0.2f);
            Let();
            if (Physics.Raycast(at + Vector3.up * 1.1f, Vector3.down, out var g, 4f, ~0, QueryTriggerInteraction.Ignore)) at.y = g.point.y; else at.y = me.transform.position.y;
            var stand = Quaternion.LookRotation(rot * Vector3.forward, Vector3.up);
            if (fell) { stand = stand * Quaternion.AngleAxis(88f, Vector3.forward); at.y += 0.03f + (kind.uni ? 0.05f : 0f); }
            var s = new HouseLayout.State { key = placed.key, id = placed.catalogueId, present = true, pos = at, rot = stand * Quaternion.Inverse(_own) };
            transform.SetPositionAndRotation(s.pos, s.rot);
            var net = NetGame.Instance; if (net != null) net.SendHandPlace(s); else HouseLayout.Apply(s, true);
        }

        void Let()      // nobody is on it
        {
            if (!_on) return; _on = false; transform.localScale = _scale; Scale = 1f; _tumble = Quaternion.identity; _root = null;
            foreach (var p in _p.Values) if (p.t != null) { p.t.position = transform.TransformPoint(p.pos); p.t.rotation = transform.rotation * p.rel; p.t.localScale = p.scale; }
            foreach (var c in _off) if (c != null) c.enabled = true; _off.Clear();
            Free();
        }
        void Free()
        {
            if (_body == null) return;
            if (_body.riding == _pose) _body.riding = null;
            foreach (var h in new[] { _body.leftHand, _body.rightHand }) { h.on = false; h.worldTarget = null; h.along = null; h.noBend = false; }
            _body = null;
        }
        static void Hand(AvatarBody.HandControl c, Vector3 at, Vector3? along, float grip) { c.on = true; c.worldTarget = at; c.along = along; c.grip = grip; c.noBend = true; }

        // ------------------------------------------------------------------ every frame

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("tricks");
            if (kind == null || placed == null) return;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            if (!Who(out var root, out var body, out bool mine, out float a, out float b, out var tumble))
            {
                if (!_on) return;
                Free(); _alone += dt; var now = HouseLayout.Current(placed.key);      // (whoever was on it has put it down, or their game has closed)
                if ((now.pos - _from).sqrMagnitude > 1e-6f || _alone > 1.5f) { Let(); transform.SetPositionAndRotation(now.pos, now.rot); }
                return;
            }
            _alone = 0;
            if (!_on) { _comeAt = transform.position - root.position; _comeRot = transform.rotation; _come = _comeAt.sqrMagnitude < 6f ? 1f : 0; _coil = _tipF = _tipR = _arms = default; _seenA.Set(a); _seenB.Set(b); _felt.Forget(); _on = true; _from = HouseLayout.Current(placed.key).pos; _lastAt = root.position; WornThings.PutOn(placed); }
            WornThings.Keep(this, null, _off);
            if (_body != body) { Free(); _body = body; }
            _root = root; _tumble = tumble;
            float grown = Mathf.Max(root.lossyScale.y, 0.01f); Scale = body != null ? Mathf.Clamp(body.HipHeight / 0.88f, 0.03f, 30f) * grown : grown;
            transform.localScale = _scale * Scale;
            var face = Quaternion.Euler(0, root.eulerAngles.y, 0);
            if (!mine) { a = _seenA.To(a, kind.pogo ? 8f : 3.6f, 0.9f, dt); b = _seenB.To(b, 3.6f, 0.9f, dt); }      // (heard of twenty times a second: eased from one to the next)
            if (kind.pogo) Pogo(root, body, face, Mathf.Clamp01(a), dt); else Uni(root, body, face, a, b, dt);
        }

        void Pogo(Transform root, AvatarBody body, Quaternion face, float squash, float dt)
        {
            if (squash > 0.02f) { _coil.v = Mathf.Clamp((squash - _coil.x) / dt, -16f, 16f) * 0.3f; _coil.x = squash; } else _coil.To(0, 4.5f, 0.55f, dt);
            squash = _coil.x;
            _felt.Step(root.position, dt); var going = Quaternion.Inverse(face) * _felt.Velocity / Mathf.Max(Scale, 0.2f);
            _tipF.To(Moving.Springs.Soft(going.z * 1.5f, 9f), 1.5f, 0.7f, dt); _tipR.To(Moving.Springs.Soft(going.x * 1.5f, 9f), 1.5f, 0.7f, dt);
            face *= Quaternion.Euler(_tipF.x, 0, -_tipR.x);
            Stand(root.position, face * Quaternion.Inverse(_own));
            var down = -_u * (squash * PogoTravel);
            var fr = _p["frame"]; fr.t.position = transform.TransformPoint(fr.pos + down);
            var sp = _p["spring"]; float k = (PogoSpring - squash * PogoTravel) / PogoSpring;
            sp.t.localScale = Vector3.Scale(sp.scale, Vector3.one + _springAxis * (k - 1f));
            if (body == null) return;
            _pose.standing = true; _pose.frame = face; _pose.turn = 0; _pose.bend = 0.03f + squash * 0.15f; _pose.lean = 5f + squash * 12f; _pose.reach = false;
            _pose.left = transform.TransformPoint(_m[_footL] + down); _pose.right = transform.TransformPoint(_m[_footR] + down);
            _pose.leftFrame = _pose.rightFrame = face; _pose.leftToe = _pose.rightToe = 0; _pose.seat = transform.position;
            body.riding = _pose;
            var rt = face * Vector3.right;
            Hand(body.leftHand, transform.TransformPoint(_m[_gripL] + down), rt, 0.85f); Hand(body.rightHand, transform.TransformPoint(_m[_gripR] + down), -rt, 0.85f);
        }

        void Uni(Transform root, AvatarBody body, Quaternion face, float pitch, float roll, float dt)
        {
            // leaning about where the tyre meets the ground: forward and back, and to the side
            var frame = Quaternion.AngleAxis(pitch, face * Vector3.right) * Quaternion.AngleAxis(-roll, face * Vector3.forward) * face;
            Stand(root.position, frame * Quaternion.Inverse(_own));
            var step = root.position - _lastAt; _lastAt = root.position; if (step.magnitude > 3f) step = Vector3.zero;
            _wheel = Mathf.Repeat(_wheel + Vector3.Dot(step, face * Vector3.forward) / (WheelRadius * Scale) * Mathf.Rad2Deg + 3600f, 360f);
            var spin = Quaternion.AngleAxis(_wheel, _right);
            var w = _p["wheel"]; w.t.rotation = transform.rotation * spin * w.rel;
            Vector3 hub = _m["hub"];
            foreach (var n in new[] { "pedal_l", "pedal_r" }) { var p = _p[n]; p.t.position = transform.TransformPoint(hub + spin * (p.pos - hub)); p.t.rotation = transform.rotation * p.rel; }
            if (body == null) return;
            _pose.standing = false; _pose.frame = frame; _pose.turn = 0; _pose.bend = 0; _pose.lean = 3f; _pose.reach = false;
            _pose.seat = transform.TransformPoint(_m["seat"]);
            _pose.left = transform.TransformPoint(hub + spin * (_m[_footL] - hub)); _pose.right = transform.TransformPoint(hub + spin * (_m[_footR] - hub));
            _pose.leftFrame = _pose.rightFrame = frame; _pose.leftToe = _pose.rightToe = 0;
            body.riding = _pose;
            // arms out to the sides, the one on the high side lifted: as anyone holds them to keep a balance
            Vector3 up = frame * Vector3.up, rt = frame * Vector3.right, fw = frame * Vector3.forward; float s = Scale, tip = Mathf.Clamp(_arms.To(roll, 2.2f, 0.55f, dt), -30f, 30f) * 0.011f + Mathf.Clamp(_arms.v * 0.0012f, -0.09f, 0.09f);
            Hand(body.leftHand, _pose.seat + (-rt * 0.5f + up * (0.5f + tip) + fw * 0.08f) * s, null, 0.1f);
            Hand(body.rightHand, _pose.seat + (rt * 0.5f + up * (0.5f - tip) + fw * 0.08f) * s, null, 0.1f);
        }

        /// <summary>After the bodies are posed: turned over with its rider in a flip, about the rider's middle.</summary>
        public void After()
        {
            if (!_on || _root == null || Quaternion.Angle(_tumble, Quaternion.identity) < 0.05f) return;
            var mid = _root.TransformPoint(_body != null ? _body.Middle : Vector3.up * 0.93f);
            var turn = _root.rotation * _tumble * Quaternion.Inverse(_root.rotation);
            transform.SetPositionAndRotation(mid + turn * (transform.position - mid), turn * transform.rotation);
        }

        public string Report() => kind == null ? "not a toy" : $"{kind.id}: size {Scale:0.00}, {(kind.pogo ? $"frame {Vector3.Dot(transform.InverseTransformPoint(_p["frame"].t.position) - _p["frame"].pos, -_u):0.000} m down its shaft" : $"wheel at {_wheel:0} degrees")}, feet off by {FeetOff.x * 100:0.0} and {FeetOff.y * 100:0.0} cm";
    }

    /// <summary>(Runs after the bodies are posed, for Toy.After.)</summary>
    [DefaultExecutionOrder(300)]
    public class ToyAfter : MonoBehaviour
    {
        public Toy toy;
        void LateUpdate() { using var tookHere = Hitches.Took("tricks"); if (toy != null) toy.After(); }
    }
}
