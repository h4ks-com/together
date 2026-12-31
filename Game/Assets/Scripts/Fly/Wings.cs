using System.Collections.Generic;
using System.Linq;
using Together.Avatars;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Fly
{
    /// <summary>
    /// Wings to wear: angel, dark angel, dragon, fairy. Use puts them on (over whatever is worn) and the key that hangs a
    /// jacket up takes them off again, onto their stand. On the ground they lie folded against the back and stir a little;
    /// out of doors, Jump once more in the air spreads them. Whoever wears them says so in their movement, and every game
    /// beats the wings and lays the body along from how that person moves.
    /// </summary>
    [DefaultExecutionOrder(200)]      // (after the bodies have been posed: they sit on a back)
    public class Wings : MonoBehaviour, IUsable, IWorded
    {
        public class Kind { public string id, name; public float beat = 1.5f, swing = 34f, sound = 1f, pitch = 1f, size = 1f, span = 2.5f; public bool flutter, plane, heli; }      // (span: tip to tip in flight, on a grown-up, metres; plane: stiff wings that never beat, flown as a plane is)
        static readonly Dictionary<string, Kind> Kinds = new[]
        {
            new Kind { id = "wings_angel", name = "angel wings" },
            new Kind { id = "wings_dark", name = "dark angel wings", beat = 1.4f, swing = 37f, pitch = 0.88f, size = 1.05f },
            new Kind { id = "wings_dragon", name = "dragon wings", beat = 1.2f, swing = 36f, sound = 1.25f, pitch = 0.7f, span = 4.3f },
            new Kind { id = "wings_fairy", name = "fairy wings", beat = 8.5f, swing = 26f, sound = 0.4f, pitch = 1.6f, flutter = true, span = 2.2f },
            new Kind { id = "wings_plane", name = "plane wings", plane = true, span = 2.4f, sound = 0f },
            new Kind { id = "hat_heli", name = "helicopter hat", heli = true, span = 0.6f, sound = 0f },      // (worn on the head; flown as a helicopter)
        }.ToDictionary(k => k.id);
        public static Kind KindOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            int cut = id.IndexOfAny(new[] { '@', '#', '~' });
            return Kinds.TryGetValue(cut < 0 ? id : id.Substring(0, cut), out var k) ? k : null;
        }
        public static void Attach(GameObject go, string id) { var k = KindOf(id); if (k != null && go.GetComponent<Wings>() == null) go.AddComponent<Wings>().Set(k); }
        public static readonly List<Wings> All = new List<Wings>();
        public static Wings ByKey(string key) => key != null && Placed.All.TryGetValue(key, out var p) && p != null ? p.GetComponent<Wings>() : null;

        public Kind kind { get; private set; }
        public Placed placed { get; private set; }
        /// <summary>0 folded to 1 spread, how hard they beat, and how far their wearer is laid out along the way they go.</summary>
        public float Out { get; private set; }
        public float Effort { get; private set; }
        public float Flat { get; private set; }
        public float Gap { get; private set; }
        public bool InAir { get; private set; }

        WingRig _l, _r; Vector3 _mid, _o, _u, _b, _scale; readonly List<Renderer> _rest = new List<Renderer>();
        readonly List<Collider> _off = new List<Collider>();
        bool _worn; Vector3 _from, _lastAt, _v; float _phase, _alone, _lastYaw, _turn, _idle, _walk, _bout, _size = 1f; AvatarBody _body;
        string _theirs; WingLook _look = WingLook.Of(""); bool _flutter, _steady; float _beat = 1.5f, _swing = 34f, _held, _pulse = 1f; Streak _tl, _tr; Flurry _flurry;
        /// <summary>How their wearer has designed them (Fly/WingLook.cs).</summary>
        public WingLook Look => _look;
        public Streak TipTrail => _tl;
        public Flurry Flurry => _flurry;
        AudioSource _wind, _flaps; static readonly Dictionary<float, AudioClip> Beats = new Dictionary<float, AudioClip>();

        void Set(Kind k)
        {
            kind = k; placed = GetComponent<Placed>(); _scale = transform.localScale;
            Transform l = null, r = null, pack = null, hat = null, rotor = null; var m = new Dictionary<string, Vector3>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                int cut = t.name.IndexOf("__", System.StringComparison.Ordinal); if (cut < 0) continue;
                string n = t.name.Substring(cut + 2);
                if (n.StartsWith("at_")) m[n.Substring(3)] = transform.InverseTransformPoint(t.position); else if (n == "wing_l") l = t; else if (n == "wing_r") r = t; else if (n == "pack") pack = t; else if (n == "hat") hat = t; else if (n == "rotor") rotor = t;
            }
            if (k.heli)
            {
                if (hat == null || rotor == null || !m.ContainsKey("root_l") || !m.ContainsKey("root_r") || !m.ContainsKey("up") || !m.ContainsKey("back")) { Debug.LogWarning("[Wings] " + k.id + " is missing its hat, its rotor or a mark"); kind = null; return; }
                _mid = (m["root_l"] + m["root_r"]) / 2; _o = (m["root_l"] - m["root_r"]).normalized; _u = (m["up"] - _mid).normalized; _b = (m["back"] - _mid).normalized;
                foreach (var x in GetComponentsInChildren<MeshRenderer>(true)) if (x.transform != hat && x.transform != rotor) _rest.Add(x);
                _rotor = rotor; _rotorRel = Quaternion.Inverse(transform.rotation) * rotor.rotation;
                return;
            }
            if (k.plane)
            {
                foreach (var need in new[] { "root_l", "root_r", "up", "back", "tip_l", "tip_r", "fold_l", "fold_r" }) if (!m.ContainsKey(need)) { l = null; break; }
                if (l == null || r == null) { Debug.LogWarning("[Wings] " + k.id + " is missing a wing or a mark"); kind = null; return; }
                _mid = (m["root_l"] + m["root_r"]) / 2; _o = (m["root_l"] - m["root_r"]).normalized; _u = (m["up"] - _mid).normalized; _b = (m["back"] - _mid).normalized;
                foreach (var x in GetComponentsInChildren<MeshRenderer>(true)) if (x.transform != l && x.transform != r && x.transform != pack) _rest.Add(x);
                _sl = new Swing(transform, l, m["fold_l"], m["tip_l"], _b); _sr = new Swing(transform, r, m["fold_r"], m["tip_r"], _b);
                return;
            }
            var shape = WingRig.Of(k.id);
            if (l == null || r == null || shape == null || !m.ContainsKey("root_l") || !m.ContainsKey("root_r") || !m.ContainsKey("up") || !m.ContainsKey("back")) { Debug.LogWarning("[Wings] " + k.id + " is missing a wing, a mark or its bones"); kind = null; return; }
            _mid = (m["root_l"] + m["root_r"]) / 2; _o = (m["root_l"] - m["root_r"]).normalized; _u = (m["up"] - _mid).normalized; _b = (m["back"] - _mid).normalized;
            foreach (var x in GetComponentsInChildren<MeshRenderer>(true)) if (x.transform != l && x.transform != r) _rest.Add(x);
            _parts = (l, r, m["root_l"], m["root_r"], shape);
        }
        (Transform l, Transform r, Vector3 al, Vector3 ar, WingRig.Shape s) _parts;
        void Bones()      // (made the first time somebody puts them on)
        {
            if (_l != null) return;
            _l = new WingRig(_parts.s, transform, _parts.l, _parts.al, _o, _u, _b); _r = new WingRig(_parts.s, transform, _parts.r, _parts.ar, -_o, _u, _b);
        }

        /// <summary>A stiff wing on its hinge: as it hangs on the stand (swung down), and how far round the hinge it is out.</summary>
        class Swing
        {
            public readonly Transform wing; readonly Transform _root; readonly Quaternion _rel; readonly Vector3 _axis, _hinge, _arm; public readonly float angle;
            public Swing(Transform root, Transform w, Vector3 fold, Vector3 tip, Vector3 axis)
            {
                _root = root; wing = w; _axis = axis; _rel = Quaternion.Inverse(root.rotation) * w.rotation; _hinge = root.InverseTransformPoint(w.position); _arm = fold - _hinge;
                angle = Vector3.SignedAngle(Vector3.ProjectOnPlane(_arm, axis), Vector3.ProjectOnPlane(tip - _hinge, axis), axis);
            }
            public void To(float k) { wing.rotation = _root.rotation * Quaternion.AngleAxis(angle * k, _axis) * _rel; }
            /// <summary>Where the tip is now, in the wings' own space.</summary>
            public Vector3 Tip(float k) => _hinge + Quaternion.AngleAxis(angle * k, _axis) * _arm;
        }
        Swing _sl, _sr; AudioSource _jet; static AudioClip _whine, _chop;
        Transform _rotor; Quaternion _rotorRel; float _spin, _spun, _crown = -1f; AvatarBody _crownOf;
        /// <summary>The helicopter hat: how fast its rotor turns (turns a second).</summary>
        public float RotorSpin => _spin;
        /// <summary>The point of them that is put to the body (between the shoulder blades; the top of the head), in the world.</summary>
        public Vector3 Seat => transform.TransformPoint(_mid);
        /// <summary>On the head, not the back.</summary>
        public bool OnHead => kind != null && kind.heli;
        /// <summary>Plane wings: how far they are banked over (degrees, + the right wing down).</summary>
        public float Bank { get; private set; }

        Moving.Ease01 _spread; Moving.Spring _bank, _load; float _upWas;      // (opening; how far over; how hard the air pushes the tips up)
        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); var me = Media.Radio.LocalPlayer(); if (me != null && me.Worn == this) me.WingsGone(); Let(); }

        // ------------------------------------------------------------------ who has them on

        public bool Who(out Transform root, out AvatarBody body, out bool mine, out bool flying)
        {
            root = null; body = null; mine = flying = false; var net = NetGame.Instance; var me = Media.Radio.LocalPlayer();
            if (me != null && me.Worn == this) { root = me.transform; body = net != null ? net.MyBody : null; mine = true; flying = me.Winging; _theirs = WingLook.Mine; return true; }
            if (net != null && placed != null) foreach (var o in net.Others) if (o != null && o.wingKey == placed.key) { root = o.transform; body = o.body; flying = o.winging; _theirs = o.wingLook; return true; }
            return false;
        }
        public bool Taken => Who(out _, out _, out _, out _);
        public string Word(FirstPersonController me) => kind == null || me == null || Taken ? null : "put on";
        public void Use(FirstPersonController by)
        {
            if (kind == null || by == null || Taken) return; var net = NetGame.Instance;
            if (net != null && placed != null && net.HeldByOther(placed.key)) return;
            by.WingsOn(this);
        }

        static string Key(string action) => Controls.Describe(Controls.Get(action)[0]);
        public void Took(FirstPersonController me)
        {
            NetGame.Instance?.SendHandGrab(placed.key, true);
            if (kind.heli) { if (!me.aiDriven && !WornSave.Quiet) UI.Toasts.Say("coin", $"You're wearing the {kind.name}. Jump and press {Key("jump")} again in the air to start it. {Key("jump")} goes straight up, {Key("dive")} straight down, and with nothing held it hovers where it is. {Key("forward")} and the keys beside it tilt you along; {Key("run")} is faster. It flies indoors too, gently. {Key("hang")} takes it off.", "wings"); return; }
            if (kind.plane) { if (!me.aiDriven && !WornSave.Quiet) UI.Toasts.Say("coin", $"You're wearing the {kind.name}. They fly as a plane does: they need speed. Run, jump, and press {Key("jump")} again in the air (or step off somewhere high). You fly where you look, banking round; {Key("forward")} is the engines, {Key("run")} full power, {Key("back")} the air brake. Climbing costs speed: too slow and you stall and drop until it comes back. Come down gently to land. {Key("hang")} takes them off.", "wings"); return; }
            if (!me.aiDriven && !WornSave.Quiet) UI.Toasts.Say("coin", $"You're wearing the {kind.name}. Outside, jump and press {Key("jump")} again in the air to spread them: {Key("forward")} flies where you look, {Key("jump")} climbs, {Key("run")} is faster, and letting go glides you down. {Key("hang")} takes them off.", "wings");
        }
        /// <summary>Taken off: on their stand, a step in front of whoever wore them.</summary>
        public void PutDown(FirstPersonController me)
        {
            var rot = me.transform.rotation; var at = me.transform.position + rot * new Vector3(0, 0, 0.85f);
            if (Physics.SphereCast(me.transform.position + Vector3.up * 0.9f, 0.25f, rot * Vector3.forward, out var h, 1.1f, ~0, QueryTriggerInteraction.Ignore)) at = me.transform.position + rot * new Vector3(0, 0, Mathf.Max(0.1f, h.distance - 0.2f));
            Let();
            if (Physics.Raycast(at + Vector3.up * 1.1f, Vector3.down, out var g, 4f, ~0, QueryTriggerInteraction.Ignore)) at.y = g.point.y; else at.y = me.transform.position.y;
            var s = new HouseLayout.State { key = placed.key, id = placed.catalogueId, present = true, pos = at, rot = Quaternion.LookRotation(rot * Vector3.forward, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(-_b, _u)) };
            transform.SetPositionAndRotation(s.pos, s.rot); Commit(s);
        }
        static void Commit(HouseLayout.State s) { var net = NetGame.Instance; if (net != null) net.SendHandPlace(s); else HouseLayout.Apply(s, true); }

        void Let()      // nobody has them on
        {
            if (!_worn) return; _worn = false; Out = Effort = Flat = Gap = 0; InAir = false; _v = Vector3.zero; transform.localScale = _scale;
            if (_l != null) { _l.Wear(null); _r.Wear(null); _l.Reshape(null); _r.Reshape(null); }
            _dressed = null; _held = 0; Bank = 0; _spread.Set(0); _bank.Set(0); _load.Set(0); _upWas = 0; if (_sl != null) { _sl.To(0); _sr.To(0); }
            _spin = 0; if (_rotor != null) _rotor.rotation = transform.rotation * _rotorRel;
            if (_jet != null) _jet.Stop();
            if (_tl != null) Destroy(_tl.gameObject); if (_tr != null) Destroy(_tr.gameObject); if (_flurry != null) Destroy(_flurry.gameObject); _tl = _tr = null; _flurry = null;
            if (_l != null) { _l.Show(false); _r.Show(false); } foreach (var x in _rest) if (x != null) x.enabled = true; foreach (var c in _off) if (c != null) c.enabled = true; _off.Clear();
            if (_body != null) { _body.flying = false; _body = null; }
            if (_wind != null) _wind.Stop();
        }

        /// <summary>What is below this spot: ground, a roof or water.</summary>
        static readonly RaycastHit[] _hits = new RaycastHit[32];
        public static float Under(Vector3 at, out bool water)
        {
            int n = Physics.RaycastNonAlloc(at + Vector3.up * 0.7f, Vector3.down, _hits, Heights.Look, ~0, QueryTriggerInteraction.Ignore); float y = float.MinValue; water = false;
            for (int i = 0; i < n; i++) { var c = _hits[i].collider; if (_hits[i].point.y > y && _hits[i].point.y < at.y + 0.3f && !(c is CharacterController) && c.GetComponentInParent<AvatarBody>() == null && c.GetComponentInParent<FirstPersonController>() == null && c.GetComponentInParent<RemotePlayer>() == null) y = _hits[i].point.y; }
            var p = at; if (y > float.MinValue && p.y - y > 3.5f) p.y = y + 1f;
            if (World.Water.Over(p, out float s, out _) && s > y && s < at.y + 1.6f) { y = s; water = true; }
            return y > float.MinValue ? y : Heights.Land(at);
        }

        // ------------------------------------------------------------------ every frame

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("worn things");
            if (kind == null || placed == null) return;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            if (!Who(out var root, out var body, out bool mine, out bool flying))
            {
                if (!_worn) return;
                if (_body != null) { _body.flying = false; _body = null; }
                _alone += dt; var now = HouseLayout.Current(placed.key);      // (whoever wore them has put them down, or their game has closed)
                if ((now.pos - _from).sqrMagnitude > 1e-6f || _alone > 1.5f) { Let(); transform.SetPositionAndRotation(now.pos, now.rot); }
                return;
            }
            _alone = 0;
            if (!_worn)
            {
                if (!kind.plane && !kind.heli) { Bones(); _l.Show(true); _r.Show(true); }
                _worn = true; _from = HouseLayout.Current(placed.key).pos; _lastAt = root.position; _lastYaw = root.eulerAngles.y;
                WornThings.PutOn(placed);
            }
            if (_l != null) { _l.Keep(); _r.Keep(); }
            foreach (var x in _rest) if (x != null && x.enabled) x.enabled = false; WornThings.Keep(this, null, _off);
            if (kind.plane) { Plane(root, body, mine, flying, dt); return; }
            if (kind.heli) { Heli(root, body, mine, flying, dt); return; }
            var look = WingLook.Of(_theirs); if (!ReferenceEquals(look, _dressed)) Dress(look);
            if (_body != body) { if (_body != null) _body.flying = false; _body = body; }

            // how they move
            var step = root.position - _lastAt; _lastAt = root.position; if (step.magnitude > 4f) step = Vector3.zero;
            _v = Vector3.Lerp(_v, step / dt, 1f - Mathf.Exp(-(mine ? 12f : 7f) * dt));
            float yaw = root.eulerAngles.y; _turn = Mathf.Lerp(_turn, Mathf.DeltaAngle(_lastYaw, yaw) / dt, 1f - Mathf.Exp(-5f * dt)); _lastYaw = yaw;
            float across = new Vector2(_v.x, _v.z).magnitude;
            InAir = flying; Gap = flying || mine ? Mathf.Max(0, root.position.y - Under(root.position, out _)) : 0;
            Out = _spread.To(flying ? 1f : 0f, flying ? 0.48f : 0.95f, dt);
            float flat = flying ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3.6f, 8f, across + Mathf.Max(0, -_v.y) * 0.3f)) * (_v.y < -0.4f ? Mathf.InverseLerp(0.6f, 3f, Gap) : 1f) : 0f;
            Flat = Mathf.Lerp(Flat, flat, 1f - Mathf.Exp(-3.2f * dt));
            float over = Mathf.Atan(_turn * Mathf.Deg2Rad * across / 9.81f) * Mathf.Rad2Deg * Flat; Bank = _bank.To(flying ? Moving.Springs.Soft(over, 40f) : 0, 1.7f, 0.7f, dt);
            float pull = Mathf.Clamp((_v.y - _upWas) / dt, -14f, 14f) * 0.6f + (1f / Mathf.Max(0.6f, Mathf.Cos(Bank * Mathf.Deg2Rad)) - 1f) * 9.81f; _upWas = _v.y; _load.To(flying ? pull : 0, 1.9f, 0.6f, dt);
            // level and fast, they go as big birds do: a few deep beats, then a glide on spread wings
            _bout = flying && Flat > 0.6f && Mathf.Abs(_v.y) < 1.5f ? Mathf.Repeat(_bout + dt, 5.6f) : 0; float cruise = _flutter || _steady || _bout <= 0 ? 0 : _bout < 3.1f ? 0.42f : -0.2f;
            float effort = !flying ? 0 : Mathf.Clamp(0.22f + (1f - Flat) * 0.6f + _v.y * 0.28f + cruise, _flutter ? 0.5f : 0.05f, 1.35f);
            Effort = Mathf.Lerp(Effort, effort, 1f - Mathf.Exp(-4f * dt));

            // the beat
            if (flying && Out <= 0.05f) _phase = 0;
            float was = _phase, rate = _beat * (_flutter ? 1f : Mathf.Lerp(0.75f, 1.25f, Mathf.Clamp01(Effort)));
            _held = Mathf.MoveTowards(_held, flying ? 0f : _look.rest, dt / 0.8f);
            _phase = Mathf.Repeat(_phase + rate * 2 * Mathf.PI * dt * (flying ? 1 : 0), 2 * Mathf.PI); const float heard = 0.12f * 2 * Mathf.PI;
            if (flying && was < heard && _phase >= heard && Effort > 0.2f && !_flutter) Flap();
            if (body != null)
            {
                body.flying = flying || Out > 0.6f; body.flyVelocity = _v; body.flyFlat = Flat; body.flyTurn = _turn; body.flySoar = 0; body.flyBeat = _flutter ? 0 : Height(_phase / (2 * Mathf.PI)) * Mathf.Clamp01(Effort);
            }

            Sit(root, body);
            var cam = Camera.main; float far = cam != null ? (cam.transform.position - transform.position).sqrMagnitude : 0;
            if (far < 200f * 200f) Hold(across, dt);
            Air(flying, dt); Shown(flying, far, dt);
        }

        /// <summary>Plane wings: nothing beats. They swing out on their hinges when their wearer is in the air and lie along the
        /// back otherwise; the body lies along the way it goes and banks into its bends.</summary>
        void Plane(Transform root, AvatarBody body, bool mine, bool flying, float dt)
        {
            if (_body != body) { if (_body != null) _body.flying = false; _body = body; }
            var step = root.position - _lastAt; _lastAt = root.position; if (step.magnitude > 6f) step = Vector3.zero;
            _v = Vector3.Lerp(_v, step / dt, 1f - Mathf.Exp(-(mine ? 12f : 7f) * dt));
            float yaw = root.eulerAngles.y; _turn = Mathf.Lerp(_turn, Mathf.DeltaAngle(_lastYaw, yaw) / dt, 1f - Mathf.Exp(-5f * dt)); _lastYaw = yaw;
            float across = new Vector2(_v.x, _v.z).magnitude;
            InAir = flying; Gap = flying || mine ? Mathf.Max(0, root.position.y - Under(root.position, out _)) : 0;
            Out = _spread.To(flying ? 1f : 0f, flying ? 0.38f : 0.75f, dt); Effort = 0;
            Flat = Mathf.Lerp(Flat, flying ? 1f : 0f, 1f - Mathf.Exp(-4f * dt));
            // mine: as I have banked them. Someone else's: as a plane going round that bend at that speed is banked
            var me = mine ? Media.Radio.LocalPlayer() : null;
            float bank = !flying ? 0 : me != null && !me.aiDriven ? me.PlaneBank : Mathf.Clamp(Mathf.Atan(_turn * Mathf.Deg2Rad * Mathf.Max(across, 3f) / 9.81f) * Mathf.Rad2Deg, -65f, 65f);
            Bank = _bank.To(bank, mine ? 3.4f : 1.5f, mine ? 0.85f : 0.8f, dt);
            if (body != null)
            {
                body.flying = flying || Out > 0.6f; body.flyVelocity = _v; body.flyFlat = Flat; body.flyTurn = _turn; body.flySoar = 0; body.flyBeat = 0;
                body.flyBank = Bank; body.flyBankFrame = Time.frameCount;
            }
            Sit(root, body);
            float k = Out; _sl.To(k); _sr.To(k);
            Air(flying, dt); Jet(flying, across, dt);
            // a thin white line from each tip when going fast
            bool lines = flying && Out > 0.9f && _v.magnitude > 15f;
            if (lines && _tl == null) { _tl = Streak.Make("wing tip"); _tr = Streak.Make("wing tip"); }
            if (_tl != null) { _tl.Scale = _tr.Scale = Mathf.Clamp(_size * 0.3f, 0.01f, 4f); _tl.Tick(transform.TransformPoint(_sl.Tip(k)), lines, _v, "ffffff|along||0.1|0.9|1"); _tr.Tick(transform.TransformPoint(_sr.Tip(k)), lines, _v, "ffffff|along||0.1|0.9|1"); }
        }

        /// <summary>The helicopter hat: on the head, its rotor turning lazily on the ground and fast in the air; the body hangs
        /// upright under it and tips the way it goes.</summary>
        void Heli(Transform root, AvatarBody body, bool mine, bool flying, float dt)
        {
            if (_body != body) { if (_body != null) _body.flying = false; _body = body; }
            var step = root.position - _lastAt; _lastAt = root.position; if (step.magnitude > 4f) step = Vector3.zero;
            _v = Vector3.Lerp(_v, step / dt, 1f - Mathf.Exp(-(mine ? 12f : 7f) * dt));
            float yaw = root.eulerAngles.y; _turn = Mathf.Lerp(_turn, Mathf.DeltaAngle(_lastYaw, yaw) / dt, 1f - Mathf.Exp(-5f * dt)); _lastYaw = yaw;
            float across = new Vector2(_v.x, _v.z).magnitude;
            InAir = flying; Gap = flying || mine ? Mathf.Max(0, root.position.y - Under(root.position, out _)) : 0;
            Out = Mathf.MoveTowards(Out, flying ? 1f : 0f, dt / 0.5f); Effort = 0; Flat = 0;
            // (it hangs from its rotor: over the way it goes, further while it gathers speed, and a little the other way to stop)
            float side = Vector3.Dot(_v, root.right), pull = Mathf.Clamp((side - _upWas) / dt, -8f, 8f); _upWas = side; _load.To(flying ? pull : 0, 2f, 1f, dt);
            Bank = _bank.To(flying ? Moving.Springs.Soft(side * 2.1f + _load.x * 1.2f, 16f) : 0f, 1.4f, 0.65f, dt);
            if (body != null)
            {
                body.flying = flying || Out > 0.6f; body.flyVelocity = _v; body.flyFlat = 0; body.flyTurn = _turn; body.flySoar = 0; body.flyBeat = 0;
                body.flyBank = Bank; body.flyBankFrame = Time.frameCount;
            }
            SitOnHead(root, body);
            _spin = Mathf.MoveTowards(Mathf.Lerp(_spin, flying ? 11f : Mathf.Clamp(across * 0.7f, 0.2f, 3f), 1f - Mathf.Exp(-(flying ? 2.6f : 1.3f) * dt)), flying ? 11f : Mathf.Clamp(across * 0.7f, 0.2f, 3f), dt * 0.6f);
            _spun = Mathf.Repeat(_spun + _spin * 360f * dt, 360f);
            _rotor.rotation = transform.rotation * Quaternion.AngleAxis(_spun, _u) * _rotorRel;
            Air(flying, dt);
            if (NetGame.Headless || Application.isBatchMode) return;
            if (flying && _jet == null)
            {
                if (_chop == null)
                {      // the blades going round: soft thumps, eleven turns a second of two blades
                    const int rate = 22050; int n = rate; var d = new float[n]; var rng = new System.Random(11); float a = 0, b = 0;
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)rate, w = (float)rng.NextDouble() * 2 - 1; a += (w - a) * 0.08f; b += (a - b) * 0.08f;
                        float beat = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(2 * Mathf.PI * 22f * t), 3f);
                        d[i] = b * 3.2f * (0.25f + 0.75f * beat) + Mathf.Sin(2 * Mathf.PI * 88f * t) * 0.05f * beat;
                    }
                    _chop = AudioClip.Create("rotor", n, 1, rate, false); _chop.SetData(d, 0);
                }
                _jet = Source(); _jet.clip = _chop; _jet.loop = true;
            }
            if (_jet == null) return;
            _jet.volume = Mathf.MoveTowards(_jet.volume, flying ? 0.16f : 0f, dt * 0.5f); _jet.pitch = Mathf.Clamp(_spin / 11f, 0.4f, 1.1f);
            if (_jet.volume > 0 && !_jet.isPlaying) _jet.Play(); else if (_jet.volume <= 0 && _jet.isPlaying) _jet.Stop();
        }

        /// <summary>On top of the head (hair and all), turned as the head is, the size of the head.</summary>
        void SitOnHead(Transform root, AvatarBody body)
        {
            float grown = Mathf.Max(root.lossyScale.y, 0.01f);
            Vector3 at = root.position + Vector3.up * 1.72f * grown; var rot = root.rotation; _size = grown;
            var head = body != null ? body.HeadBone : null;
            if (head != null)
            {
                float tall = Mathf.Clamp(body.HipHeight / 0.88f, 0.03f, 30f) * grown;
                if (_crownOf != body) { _crownOf = body; _crown = -1f; }
                rot = body.HeadFrame;
                // how far the top of the head is above its bone: measured once, standing upright, from the body's own shape
                if (_crown < 0 && Vector3.Angle(rot * Vector3.up, Vector3.up) < 12f && !body.flying && body.Exact())
                {
                    float top = float.MinValue; foreach (var r in body.GetComponentsInChildren<SkinnedMeshRenderer>()) if (r.enabled && r.gameObject.activeInHierarchy) top = Mathf.Max(top, r.bounds.max.y);
                    if (top > head.position.y) _crown = Mathf.Clamp(top - head.position.y, 0.1f * tall, 0.42f * tall);
                }
                float crown = _crown > 0 ? _crown : 0.2f * tall;
                _size = Mathf.Clamp(crown / 0.21f, 0.6f * tall, 2.4f * tall);
                at = head.position + rot * Vector3.up * (crown - 0.035f * _size);
            }
            _size *= kind.size * _look.size;
            transform.localScale = _scale * _size;
            var own = Quaternion.LookRotation(-_b, _u); var q = rot * Quaternion.Inverse(own);
            transform.SetPositionAndRotation(at - q * Vector3.Scale(_mid, transform.localScale), q);
        }

        /// <summary>The two small engines: a soft whine that rises with speed.</summary>
        void Jet(bool flying, float across, float dt)
        {
            if (NetGame.Headless || Application.isBatchMode) return;
            if (flying && _jet == null)
            {
                if (_whine == null)
                {
                    const int rate = 22050; int n = rate; var d = new float[n]; var rng = new System.Random(7); float a = 0, b = 0;
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)rate, w = (float)rng.NextDouble() * 2 - 1; a += (w - a) * 0.5f; b += (a - b) * 0.12f;
                        float edge = Mathf.Min(1f, Mathf.Min(i, n - 1 - i) / 600f);      // (the hiss fades at the join; the tones are whole turns)
                        d[i] = Mathf.Sin(2 * Mathf.PI * 310f * t) * 0.16f + Mathf.Sin(2 * Mathf.PI * 620f * t) * 0.07f + Mathf.Sin(2 * Mathf.PI * 1240f * t) * 0.03f + (a - b) * 0.5f * (0.6f + 0.4f * edge);
                    }
                    _whine = AudioClip.Create("jet", n, 1, rate, false); _whine.SetData(d, 0);
                }
                _jet = Source(); _jet.clip = _whine; _jet.loop = true;
            }
            if (_jet == null) return;
            _jet.volume = Mathf.MoveTowards(_jet.volume, flying ? 0.07f + Mathf.Clamp01(across / 24f) * 0.11f : 0f, dt * 0.4f); _jet.pitch = 0.75f + Mathf.Clamp01(across / 24f) * 0.6f;
            if (_jet.volume > 0 && !_jet.isPlaying) _jet.Play(); else if (_jet.volume <= 0 && _jet.isPlaying) _jet.Stop();
        }

        /// <summary>Between the shoulder blades, turned as the chest is.</summary>
        void Sit(Transform root, AvatarBody body)
        {
            float grown = Mathf.Max(root.lossyScale.y, 0.01f);      // (a mushroom's size: bigger wings for a bigger body)
            Vector3 at = root.position + (Vector3.up * 1.2f - root.forward * 0.1f) * grown; var rot = root.rotation; _size = grown;
            var an = body != null ? body.Animator : null;
            if (an != null && an.isHuman)
            {
                var l = an.GetBoneTransform(HumanBodyBones.LeftUpperArm); var r = an.GetBoneTransform(HumanBodyBones.RightUpperArm); var hips = an.GetBoneTransform(HumanBodyBones.Hips);
                var low = an.GetBoneTransform(HumanBodyBones.Chest) ?? an.GetBoneTransform(HumanBodyBones.Spine) ?? hips;
                if (l != null && r != null && low != null)
                {
                    Vector3 mid = (l.position + r.position) / 2, across = (r.position - l.position).normalized, up = Vector3.ProjectOnPlane(mid - low.position, across).normalized;
                    var fwd = Vector3.Cross(across, up); _size = Mathf.Clamp(body.HipHeight / 0.88f, 0.03f, 30f) * grown;      // as tall as they are: a fairy has a fairy's wings
                    at = mid - up * (0.075f * _size) - fwd * (0.085f * _size); rot = Quaternion.LookRotation(fwd, up);
                }
            }
            _size *= kind.size * _look.size;
            transform.localScale = _scale * _size;
            var own = Quaternion.LookRotation(-_b, _u); var q = rot * Quaternion.Inverse(own);
            transform.SetPositionAndRotation(at - q * Vector3.Scale(_mid, transform.localScale), q);
        }

        // One beat, p from 0 to 1. The push: wide open, from the top down, a little over half the time. The way back: drawn in at
        // elbow and wrist (they fold together, starting just before the bottom), so it meets little air, and opened again at the top,
        // the hand last. (Birds and bats both do this; small fluttering wings do not fold.)
        const float Push = 0.56f;
        static float Height(float p) => p < Push ? Mathf.Cos(Mathf.PI * p / Push) : -Mathf.Cos(Mathf.PI * (p - Push) / (1 - Push));      // 1 top, -1 bottom
        static float Rising(float p) => p < Push ? -Mathf.Sin(Mathf.PI * p / Push) : Mathf.Sin(Mathf.PI * (p - Push) / (1 - Push));       // -1 pushing down, 1 coming up
        static float Drawn(float p)
        {
            p = Mathf.Repeat(p, 1f); const float from = Push * 0.82f, most = Push + (1 - Push) * 0.45f;
            return p < from ? 0 : p < most ? Mathf.SmoothStep(0, 1, (p - from) / (most - from)) : Mathf.SmoothStep(1, 0, (p - most) / (1 - most));
        }

        void Hold(float across, float dt)
        {
            _idle += dt; _walk += dt * Mathf.Clamp(across, 0, 4f) * 2.6f;
            float p = _phase / (2 * Mathf.PI), e = Mathf.Clamp01(Effort), hover = 1f - Flat;
            var h = new WingRig.Hold();
            float open = Mathf.Max(Out, Mathf.SmoothStep(0, 1, _held)), breath = Mathf.Sin(_idle * 1.5f), stir = Mathf.PerlinNoise(_idle * 1.7f, 3f) * 2 - 1;
            if (_flutter)
            {
                float s = Mathf.Cos(_phase), v = -Mathf.Sin(_phase), amp = _swing * Effort;
                h.out_ = open; h.raise = open * (6f + s * 6f); h.back = Mathf.Lerp(breath * 4f + Mathf.Sin(_idle * 9f) * Mathf.Max(0, Mathf.Sin(_idle * 0.9f) - 0.6f) * 14f, 12f + s * amp, open);
                h.lagBack = -v * 10f * e * open; h.twist = v * 10f * open; h.bend = open * (-v * 26f * e + stir * 4f) + (1 - open) * breath * 3f;
            }
            else
            {
                float s = Height(p), v = Rising(p), up = Mathf.Max(0, v), down = Mathf.Max(0, -v), amp = Mathf.Min(52f, _swing * Effort * Mathf.Lerp(1.3f, 1.05f, Flat)) * (1f + 0.08f * stir);
                float fold = Mathf.Clamp01(e * 1.6f) * Mathf.Lerp(1f, 0.8f, Flat);
                // at rest they breathe, sway with a step, and now and then shake themselves and settle
                float shake = Mathf.Repeat(_idle, 13f) < 1.3f ? Mathf.Sin(Mathf.PI * Mathf.Repeat(_idle, 13f) / 1.3f) : 0, rest = 1f - open;
                h.out_ = open + rest * (0.02f + 0.012f * breath + 0.09f * shake);
                h.elbow = fold * Drawn(p); h.wrist = fold * Drawn(p - 0.045f);
                // upright, the blade is tilted to push air down and the wings sweep from up behind to down in front; laid out, straight up and down
                h.raise = open * Mathf.Lerp(12f + s * amp * 0.78f, 4f + s * amp * 0.12f, Flat) + rest * (breath * 0.8f + shake * 5f + Mathf.Sin(_walk) * Mathf.Clamp01(across / 2f) * 2f);
                h.back = open * (Mathf.Lerp(10f + s * amp * 0.6f, 7f + s * amp, Flat) + up * e * 5f) + rest * (Mathf.Abs(Mathf.Sin(_walk * 0.5f)) * Mathf.Clamp01(across / 3f) * 5f + shake * 4f);
                h.twist = open * (-38f * hover + (up * 15f - down * 8f) * e);
                h.lagBack = open * (-v * 15f * e + (1f - e) * 5f); h.bend = open * ((down * 30f - up * 24f) * e + (1f - e) * (9f + stir * 5f)) + rest * (breath * 1.5f + shake * Mathf.Sin(_idle * 24f) * 4f) + open * Moving.Springs.Soft(_load.x * 1.7f, 16f);      // (pulled up, or round a bend, the tips go up and come back)
                h.splay = open * up * e * 34f + rest * shake * Mathf.Sin(_idle * 24f) * 6f;
                h.belly = open * (down * e * 0.9f - up * e * 0.35f + (1f - e) * (0.4f + stir * 0.15f));
            }
            float lean = Mathf.Clamp(_bank.x * 0.16f + _bank.v * 0.05f, -11f, 11f) * open;      // (the wing on the inside of a bend dips)
            var left = h; var right = h; left.back -= lean; right.back += lean;
            _l.Pose(left); _r.Pose(right);
        }

        // ------------------------------------------------------------------ as their wearer designed them

        WingLook _dressed;
        void Dress(WingLook look)
        {
            _dressed = _look = look; _l.Reshape(look); _r.Reshape(look); _l.Wear(look); _r.Wear(look);
            _flutter = look.style == "flutter" || look.style == "own" && kind.flutter; _steady = look.style == "steady"; bool grand = look.style == "grand";
            // (a way of beating that is not this pair's own takes that way's pace: a feathered pair that flutters, a fairy's that beats like a bird's)
            _beat = (_flutter == kind.flutter ? kind.beat : _flutter ? 8.5f : 1.6f) * look.beat * (grand ? 0.72f : 1f);
            _swing = (_flutter == kind.flutter ? kind.swing : _flutter ? 24f : 34f) * look.swing * (grand ? 1.22f : 1f);
        }

        /// <summary>Their light, the ribbon from each tip and what drifts off them.</summary>
        void Shown(bool flying, float far, float dt)
        {
            var look = _look;
            if (look.glow > 0.004f && far < 200f * 200f)
            {
                float t = Time.time, k = look.pulse == "breathe" ? 0.62f + 0.38f * Mathf.Sin(t * 1.7f) : look.pulse == "twinkle" ? 0.55f + 0.9f * Mathf.Pow(Mathf.PerlinNoise(t * 0.8f, 7f), 2f)
                    : look.pulse == "beat" ? flying && !_flutter ? 0.45f + 0.75f * Mathf.Max(0, -Going) : 0.62f + 0.38f * Mathf.Sin(t * 1.7f) : 1f;
                if (Mathf.Abs(k - _pulse) > 0.01f || k == 1f) { _pulse = k; _l.Glow(look, k); _r.Glow(look, k); }
            }
            bool ribbons = look.trail && flying && Out > 0.5f;
            if (ribbons && _tl == null) { _tl = Streak.Make("wing tip"); _tr = Streak.Make("wing tip"); }
            if (_tl != null)
            {
                string cols = look.Painted ? string.Join(",", look.colours.Select(c => ColorUtility.ToHtmlStringRGB(c))) : ColorUtility.ToHtmlStringRGB(_l.MadeColour);
                string code = cols + "|along||" + look.trailWidth.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "|" + look.trailSecs.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "|1";
                _tl.Scale = _tr.Scale = Mathf.Clamp(_size * 0.3f, 0.01f, 4f); _tl.Tick(_l.TipWorld(), ribbons, _v, code); _tr.Tick(_r.TipWorld(), ribbons, _v, code);
            }
            bool shed = look.bits.Count > 0 && (flying || look.shedAlways) && far < 90f * 90f;
            if (shed && _flurry == null) _flurry = Flurry.Make();
            if (_flurry != null) _flurry.Tick(look, shed, () => (Random.value < 0.5f ? _l : _r).Somewhere(), _size, _v, dt);
        }

        void Air(bool flying, float dt)
        {
            if (NetGame.Headless || Application.isBatchMode) return;
            if (flying && _wind == null) { _wind = Source(); _wind.clip = Balloon.Hiss(0.5f); _wind.loop = true; }
            if (_wind == null) return;
            _wind.volume = Mathf.MoveTowards(_wind.volume, flying ? Mathf.Clamp01(_v.magnitude / 14f) * 0.2f : 0f, dt * 0.35f); _wind.pitch = 0.8f + Mathf.Clamp01(_v.magnitude / 16f) * 0.5f;
            if (_wind.volume > 0 && !_wind.isPlaying) _wind.Play(); else if (_wind.volume <= 0 && _wind.isPlaying) _wind.Stop();
        }
        AudioSource Source() { var s = gameObject.AddComponent<AudioSource>(); s.spatialBlend = 1; s.minDistance = 2.5f; s.maxDistance = 45f; s.rolloffMode = AudioRolloffMode.Linear; s.dopplerLevel = 0; s.playOnAwake = false; s.volume = 0; return s; }

        void Flap()
        {
            if (NetGame.Headless || Application.isBatchMode) return;
            if (_flaps == null) { _flaps = Source(); _flaps.volume = 1; }
            if (!Beats.TryGetValue(kind.pitch, out var clip) || clip == null)
            {      // a broad soft push of air, with the rustle of feathers (or the creak of skin) over it
                const int rate = 22050; int n = rate * 55 / 100; var d = new float[n]; var rng = new System.Random(21); float a = 0, b = 0, hi = 0;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)n, w = (float)rng.NextDouble() * 2 - 1, e = Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.6f)); e *= e;
                    a += (w - a) * Mathf.Lerp(0.14f, 0.04f, t); b += (a - b) * 0.3f; float r = w - hi; hi = w;
                    d[i] = b * e * 2.4f + Mathf.Sin(2 * Mathf.PI * (58f - 20f * t) * i / rate) * e * 0.14f + r * e * 0.012f * (0.5f + 0.5f * Mathf.Sin(t * 160f));
                }
                clip = AudioClip.Create("wing", n, 1, rate, false); clip.SetData(d, 0); Beats[kind.pitch] = clip;
            }
            _flaps.pitch = kind.pitch * Random.Range(0.94f, 1.07f); _flaps.PlayOneShot(clip, Mathf.Clamp01(0.3f + Effort * 0.35f) * kind.sound * _look.sound);
        }

        /// <summary>For checking.</summary>
        public string Report()
        {
            if (kind.heli) return $"{kind.id}: on the head, {Vector3.Distance(transform.TransformPoint(_mid), _crownOf != null && _crownOf.HeadBone != null ? _crownOf.HeadBone.position : transform.position):0.00} m above its bone (crown {_crown:0.00}), size {_size:0.00}, rotor {_spin:0.0} turns a second; out {Out:0.00}, flat {Flat:0.00}, lean {Bank:0}; gap {Gap:0.0}";
            if (kind.plane) { float k = Mathf.SmoothStep(0, 1, Out); return $"{kind.id}: stiff, swung {_sl.angle * k:0} and {_sr.angle * k:0} of {_sl.angle:0} and {_sr.angle:0} degrees; out {Out:0.00}, effort {Effort:0.00}, flat {Flat:0.00}, bank {Bank:0}, size {_size:0.00}; tip to tip {TipOut:0.00} m; gap {Gap:0.0}"; }
            if (_l == null) return kind.id + ": no bones yet";
            Vector3 a = _l.Tip(transform), b = _r.Tip(transform); var l = a - _mid; float q(Vector3 v, Vector3 d) => Vector3.Dot(v, d) * _size;
            return $"{kind.id}: {_l.Bones} bones a wing, points off their bones by {Mathf.Max(_l.Worst, _r.Worst) * 1000:0} mm; out {Out:0.00}, effort {Effort:0.00}, flat {Flat:0.00}, size {_size:0.00}; left tip {q(l, _o):0.00} out, {q(l, _u):0.00} up, {q(l, _b):0.00} back; tip to tip {(a - b).magnitude * _size:0.00} m; gap {Gap:0.0}";
        }
        /// <summary>How big the wearer is to an ordinary grown-up (the wings are made to their size).</summary>
        /// <summary>How wide they are spread in flight, tip to tip (metres), on this wearer and as designed.</summary>
        public float Span => kind == null ? 0 : kind.span * _size * _look.span;
        /// <summary>Wider than this, there is no room to spread them indoors.</summary>
        public const float IndoorSpan = 1.5f;
        public float BodyScale => kind == null || kind.size <= 0f ? _size : _size / (kind.size * _look.size);
        public float TipOut => _sl != null ? (_sl.Tip(Mathf.SmoothStep(0, 1, Out)) - _sr.Tip(Mathf.SmoothStep(0, 1, Out))).magnitude * transform.lossyScale.x : _l == null ? 0 : (_l.Tip(transform) - _r.Tip(transform)).magnitude * _size;
        public float Reach => _l == null ? 0 : _l.Reach(transform) * _size;
        public float Going => _flutter ? -Mathf.Sin(_phase) : Rising(_phase / (2 * Mathf.PI));
        public bool Flutters => _flutter;
        public string Paint => _l == null ? "no bones yet" : $"own materials {_l.Own}, {_l.Colours} colors on its points, light {_l.Lit:0.00}";
        public bool Own => _l != null && _l.Own && _r.Own;
        public int Colours => _l == null ? 0 : _l.Colours;
        public float Lit => _l == null ? 0 : _l.Lit;
        public float BeatRate => _beat;
        public float Off => _l == null ? 9 : Mathf.Max(_l.Worst, _r.Worst);
    }
}
