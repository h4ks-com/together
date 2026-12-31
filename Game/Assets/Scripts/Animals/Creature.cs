using System.Collections.Generic;
using Together.Moving;
using Together.Player;
using UnityEngine;

namespace Together.Animals
{
    /// <summary>
    /// An animal you can see: its model and how it moves. It has no bones: the model's pieces (head, tail, each leg, each
    /// wing, the eyes) are turned about their own pivots from what it is doing and how far it has just moved. Whoever
    /// owns it (the wild ones' keeper, a pet's owner, or what another game says) only puts it somewhere, turns it and
    /// says what it is doing (state); the steps, the wing beats, the wagging and the blinking follow from that here.
    /// </summary>
    [DefaultExecutionOrder(250)]
    public partial class Creature : MonoBehaviour
    {
        public const byte Idle = 0, Walk = 1, Run = 2, Eat = 3, Sit = 4, Sleep = 5, Fly = 6, Happy = 7, Curl = 8, Float = 9;
        /// <summary>On the water, for one that lives on it: sitting in it up to its waterline and paddling (Swim); tipped up
        /// with its tail in the air to feed off the bottom (Dabble); asleep on it, head laid along its back (Doze).</summary>
        public const byte Swim = 10, Dabble = 11, Doze = 12;
        /// <summary>Not a way of being: what a pet's owner sends for one that is not in this world (it waits in another).</summary>
        public const byte Gone = 255;
        public static readonly List<Creature> All = new List<Creature>();

        public Species species; public int seed; public float size = 1f;
        /// <summary>Which of its kind's models it is (the drake or the hen, a cat's coat).</summary>
        public string model;
        public byte state;
        /// <summary>What it is looking at (its head turns to it), if anything.</summary>
        public Vector3? lookAt;
        /// <summary>What Use on it says and does (set by its owner).</summary>
        /// <summary>A pet's name and whose it is (null for a wild one).</summary>
        public System.Func<string> petName, owner;
        public System.Func<FirstPersonController, string> word; public System.Action<FirstPersonController> use;
        /// <summary>A name shown to tests and logs.</summary>
        public string called;

        class Piece { public Transform t; public Quaternion rest; public Vector3 pos, scale; }
        readonly Dictionary<string, Piece> _p = new Dictionary<string, Piece>();
        readonly Dictionary<string, Vector3> _m = new Dictionary<string, Vector3>();
        Transform _rig;
        float _phase, _speed, _air, _sit, _lie, _eat, _curl, _happy, _blinkAt, _headYaw, _headPitch, _bank, _lastYaw, _legLen, _hipZ, _shoulderZ, _shoulderY, _hipY;
        float _swim, _dab, _wl, _glanceAt, _glanceYaw, _glancePitch; int _glanceN; bool _glanceOwn;
        /// <summary>How deep in the water it sits, how far tipped up it is (for tests).</summary>
        public float Afloat => _swim; public float TippedUp { get; private set; }
        Vector3 _last; bool _has; int _eyeAxis = 1; readonly int[] _wingAxis = new int[2]; readonly int[] _chordAxis = new int[2]; readonly float[] _wingSide = new float[2];
        // (how fast each of its ways of being is coming or going; what its body gives when it lands or steps up; the lean of it, the turn of its head)
        float _airV, _sitV, _lieV, _eatV, _curlV, _happyV, _swimV, _dabV, _yawRate; bool _flew; Spring _give, _nod, _lean, _hy, _hp, _tailY, _tailP;
        public Transform Rig => _rig;
        public float Speed => _speed;
        /// <summary>About how long it is, or how high if it is higher than long, in meters.</summary>
        public float Long => _long * size;
        public float Air => _air;
        /// <summary>How far its legs have swung, its wings beaten (for tests).</summary>
        public float LegSwing { get; private set; } public float WingBeat { get; private set; } public float HeadDown { get; private set; } public float EyesOpen { get; private set; } = 1f;
        public float TailWag { get; private set; }
        /// <summary>Too far off or behind the eye to be worth moving its parts this frame.</summary>
        public bool Unseen { get; private set; }
        /// <summary>Every one moves its parts whether it is looked at or not (for a test with a window).</summary>
        public static bool Always;
        Renderer[] _rends; float _long = 0.3f; bool _far, _dressed;
        float _owed, _tall = 1f; static int _eyeFrame = -1; static Transform _eye; static float _eyeWide = 1f;

        public static Creature Make(Species s, int seed, float size = 1f) { using (Hitches.Took("an animal made", s.id)) return Made(s, seed, size); }
        static Creature Made(Species s, int seed, float size)
        {
            var prefab = Build.StreetBuilder.Prefab(s.ModelFor(seed)); if (prefab == null) return null;
            var go = new GameObject(s.name);
            var c = go.AddComponent<Creature>(); c.species = s; c.seed = seed; c.model = s.ModelFor(seed);
            var rnd = new System.Random(seed); c.size = size * (0.93f + 0.14f * (float)rnd.NextDouble());
            c._blinkAt = Time.time + 1f + 4f * (float)rnd.NextDouble(); c._phase = (float)rnd.NextDouble() * 6f;
            c._rig = new GameObject("rig").transform; c._rig.SetParent(go.transform, false);
            var m = Instantiate(prefab, c._rig); m.name = "model";
            foreach (var col in m.GetComponentsInChildren<Collider>()) Destroy(col);
            c.Set(m.transform);
            return c;
        }

        /// <summary>For the flocks: this model as one shape, lying level as it flies, legs tucked, its wings this many degrees
        /// up from level (a beat goes from 32 down to 60 up), every point carrying its own colour. Its front is along +z and
        /// the ground it stood on is at 0.</summary>
        /// <summary>What the last Baked() had its wings' shoulders at, when it laid them by the beat (NaN: it did not).</summary>
        public static float BakedWing = float.NaN;
        /// <param name="beat">with wings that have joints: the point of a beat to lay them at (0 to 1; below 0 gliding), as a
        /// bird near by beats them; NaN, or wings with no joints: stiff, at <paramref name="wing"/> degrees</param>
        public static Mesh Baked(Species like, string model, float wing, float beat = float.NaN) { using (Hitches.Took("a bird's shape", model)) return Bake(like, model, wing, beat); }
        static Mesh Bake(Species like, string model, float wing, float beat)
        {
            BakedWing = float.NaN;
            var prefab = Build.StreetBuilder.Prefab(model); if (prefab == null) return null;
            var go = new GameObject("bake " + model);
            var c = go.AddComponent<Creature>(); c.species = like; c.model = model; c.size = 1f; c.enabled = false;
            c._rig = new GameObject("rig").transform; c._rig.SetParent(go.transform, false);
            var m = Instantiate(prefab, c._rig); c.Set(m.transform);
            c._rig.localRotation = Quaternion.AngleAxis(like.tilt - 6f, Vector3.right);
            c.Turn("leg_l", Swing(-65f)); c.Turn("leg_r", Swing(-65f)); c.Turn("tail", Swing(14f));
            c.Turn("neck", Quaternion.AngleAxis(like.stretch, Vector3.right)); c.Turn("head", Quaternion.identity);
            int k = 0;
            foreach (string w in new[] { "wing_l", "wing_r" })
            {
                if (!c._p.TryGetValue(w, out var p)) continue;
                p.t.rotation = c._rig.rotation * Quaternion.AngleAxis(c._wingSide[k] * wing, Vector3.forward) * p.rest; k++;
            }
            foreach (string w in new[] { "wingfold_l", "wingfold_r" }) if (c._p.TryGetValue(w, out var fp)) fp.t.gameObject.SetActive(false);      // (it flies: its folded wings are not in this shape)
            var bent = new Dictionary<Transform, (Vector3[] v, Vector3[] n)>();
            if (!float.IsNaN(beat))
            {
                BakedWing = c.BakePose(beat);
                if (!float.IsNaN(BakedWing)) foreach (var limb in c._wing) if (limb != null && limb.Bake(out var bv, out var bn)) bent[limb.Piece] = (bv, bn);
                foreach (string w in new[] { "wingfold_l", "wingfold_r" }) if (c._p.TryGetValue(w, out var fp2)) fp2.t.gameObject.SetActive(false);
            }
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var cs = new List<Color>(); var ts = new List<int>();
            foreach (var mf in m.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = mf.sharedMesh; var r = mf.GetComponent<MeshRenderer>(); if (mesh == null || r == null || !mesh.isReadable) continue;
                var to = go.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix; bool flip = to.determinant < 0;
                var mv = mesh.vertices; var mn = mesh.normals; int at = vs.Count; var mats = r.sharedMaterials;
                if (bent.TryGetValue(mf.transform, out var as_) && as_.v.Length == mv.Length) { mv = as_.v; if (as_.n.Length == mv.Length) mn = as_.n; }
                // (a model with a painted picture carries the same paint at each of its points: a flock has no pictures)
                var own = mesh.colors; bool painted = own != null && own.Length == mv.Length;
                for (int i = 0; i < mv.Length; i++) { vs.Add(to.MultiplyPoint3x4(mv[i])); ns.Add(i < mn.Length ? to.MultiplyVector(mn[i]).normalized : Vector3.up); cs.Add(painted ? own[i] : Color.white); }
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var mat = s < mats.Length ? mats[s] : null; Color col = mat != null && mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.grey;
                    bool pictured = painted && mat != null && mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") != null;
                    var tri = mesh.GetTriangles(s);
                    for (int i = 0; i + 2 < tri.Length; i += 3)
                    {
                        if (!pictured) cs[at + tri[i]] = cs[at + tri[i + 1]] = cs[at + tri[i + 2]] = col;
                        ts.Add(at + tri[i]); ts.Add(at + tri[flip ? i + 2 : i + 1]); ts.Add(at + tri[flip ? i + 1 : i + 2]);
                    }
                }
            }
            go.SetActive(false); Destroy(go);
            if (vs.Count == 0) return null;
            var one = new Mesh { name = model + " flying, wings " + wing.ToString("0") };
            if (vs.Count > 65000) one.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            one.SetVertices(vs); one.SetNormals(ns); one.SetColors(cs); one.SetTriangles(ts, 0); one.RecalculateBounds();
            return one;
        }

        static int Axis(Vector3 v) { v = new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z)); return v.x >= v.y && v.x >= v.z ? 0 : v.y >= v.z ? 1 : 2; }

        void Set(Transform model)
        {
            Vector3 At(string name) { foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (t.name.EndsWith("__at_" + name)) return _rig.InverseTransformPoint(t.position); return Vector3.zero; }
            // stand the model the rig's way: its front along +z, its top along +y, the point under it at the rig's own
            Vector3 mid = At("mid"), f = (At("front") - mid).normalized, u = (At("up") - mid).normalized;
            if (f.sqrMagnitude > 0.5f && u.sqrMagnitude > 0.5f)
            {
                model.localRotation = Quaternion.Inverse(Quaternion.LookRotation(f, u)) * model.localRotation;
                model.localPosition -= At("mid");
            }
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                int cut = t.name.IndexOf("__", System.StringComparison.Ordinal); if (cut < 0) continue;
                string n = t.name.Substring(cut + 2);
                if (n.StartsWith("at_")) _m[n.Substring(3)] = _rig.InverseTransformPoint(t.position);
                else _p[n] = new Piece { t = t, rest = Quaternion.Inverse(_rig.rotation) * t.rotation, pos = _rig.InverseTransformPoint(t.position), scale = t.localScale };
            }
            if (_p.TryGetValue("eyes", out var eyes) && _p.TryGetValue("head", out var head))
            {
                eyes.t.SetParent(head.t, true); eyes.scale = eyes.t.localScale;
                _eyeAxis = Axis(Quaternion.Inverse(eyes.rest) * Vector3.up);
            }
            // (a water bird's neck is a part of its own, turning at its foot, with the head on its end)
            if (_p.TryGetValue("neck", out var neck) && _p.TryGetValue("head", out var onNeck)) { onNeck.t.SetParent(neck.t, true); onNeck.scale = onNeck.t.localScale; }
            string fl = species.bird ? "leg_l" : "leg_fl", bl = species.bird ? "leg_l" : "leg_bl";
            if (_p.TryGetValue(fl, out var a)) { _legLen = a.pos.y; _shoulderZ = a.pos.z; _shoulderY = a.pos.y; }
            if (_p.TryGetValue(bl, out var b)) { _hipZ = b.pos.z; _hipY = b.pos.y; }
            _wl = _m.TryGetValue("waterline", out var wl) ? wl.y : _legLen * 0.85f;
            int k = 0;
            foreach (string w in new[] { "wing_l", "wing_r" })
            {
                if (!_p.TryGetValue(w, out var wing)) continue;
                var tip = _m.TryGetValue("wingtip" + w.Substring(4), out var tp) ? tp - wing.pos : Vector3.right;
                _wingSide[k] = tip.x >= 0 ? 1f : -1f; _wingAxis[k] = Axis(Quaternion.Inverse(wing.rest) * Vector3.right); _chordAxis[k] = Axis(Quaternion.Inverse(wing.rest) * Vector3.forward); k++;
            }
            if (enabled && species.bird) MakeWings();
            if (enabled) { MakeLegs(); MakeTail(); }
            _rig.localScale = Vector3.one * size;
            // (its own length, for how far off it is worth drawing)
            _rends = model.GetComponentsInChildren<Renderer>(true);
            float lo = 0, hi = 0, top = 0;
            foreach (var pc in _p.Values) { lo = Mathf.Min(lo, pc.pos.z); hi = Mathf.Max(hi, pc.pos.z); top = Mathf.Max(top, pc.pos.y); }
            _long = Mathf.Max(0.08f, Mathf.Max(hi - lo, top) * 1.6f);
        }

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        /// <summary>A point of it in the world: crown (the top of its head), back, mouth.</summary>
        public Vector3 Point(string mark) => _m.TryGetValue(mark, out var p) ? _rig.TransformPoint(p) : transform.position + Vector3.up * 0.2f * size;
        public Transform PieceOf(string name) => _p.TryGetValue(name, out var p) ? p.t : null;
        /// <summary>The middle of it, and about how big round, for pointing at it.</summary>
        public Vector3 Middle => transform.position + Vector3.up * Mathf.Max(0.05f, _legLen + 0.03f) * size * (1f - 0.5f * _lie);
        public float Round => Mathf.Max(0.1f, (species.bird ? Mathf.Max(0.11f, species.body * 0.34f) : species.hog ? 0.12f : species.seal ? 0.45f : Mathf.Abs(_shoulderZ - _hipZ) * 0.75f + 0.08f) * size);

        /// <summary>The animal the player is pointing at with Use, if it is nearer than what else they point at.</summary>
        public static Creature Pointed(FirstPersonController me, float nearerThan)
        {
            Creature best = null; float d0 = nearerThan;
            foreach (var c in All)
            {
                if (c == null || (c.word == null && c.use == null)) continue;
                if (me.PointsAt(c.Middle, c.Round, out float d) && d < d0) { d0 = d; best = c; }
            }
            return best;
        }

        static Quaternion Swing(float forward) => Quaternion.AngleAxis(-forward, Vector3.right);
        void Turn(string piece, Quaternion r) { if (_p.TryGetValue(piece, out var p)) p.t.rotation = _rig.rotation * r * p.rest; }
        static float Ease(float from, float to, float rate, float dt) => Mathf.Lerp(from, to, 1f - Mathf.Exp(-rate * dt));
        /// <summary>From one way of being to another and back: gathering speed and losing it, there in this long.</summary>
        static void Into(ref float x, ref float v, bool on, float time, float dt) { var e = new Ease01 { x = x, v = v }; e.To(on ? 1f : 0f, time, dt); x = e.x; v = e.v; }

        void LateUpdate() { using (Hitches.Took("animals")) After(); }
        static readonly string[] FourLegs = { "leg_fl", "leg_fr", "leg_bl", "leg_br" }, TwoWings = { "wing_l", "wing_r" };
        void After()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f), t = Time.time + (seed & 255) * 0.37f;
            var here = transform.position;
            Voice();
            if (!_has) { _last = here; _lastYaw = transform.eulerAngles.y; _has = true; }
            var step = here - _last; _last = here;
            float went = new Vector2(step.x, step.z).magnitude; if (went > 3f && went > 130f * (dt + _owed)) went = 0;      // (put somewhere else)
            // far from the eye, or behind it, there is nothing to move: its blends go straight to where they are heading,
            // so it is right the moment it is looked at again
            // (too small to see from here: not drawn at all. Otherwise by what is drawn, so one in a mirror, in the drone's eye
            // or only casting its shadow into view still moves.)
            // (a companion's own copy of the game draws nothing at all: nobody is there to see a leg move)
            if (Together.Net.NetGame.Headless && !Always && SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                _lastYaw = transform.eulerAngles.y; _speed = 0; Unseen = true;
                _air = state == Fly || state == Float ? 1f : 0f; _swim = state == Swim || state == Dabble || state == Doze ? 1f : 0f; _dab = state == Dabble ? 1f : 0f;
                return;
            }
            if (!Application.isBatchMode && !Always)
            {
                if (_eyeFrame != Time.frameCount) { _eyeFrame = Time.frameCount; var cam = Camera.main; _eye = cam != null ? cam.transform : null; if (cam != null) _eyeWide = 2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad); }
                var eye = _eye; _tall = 1f;
                if (eye != null)
                {
                    float reach = Mathf.Clamp(_long * size * 420f, 60f, 400f);
                    float off = (here - eye.position).magnitude; bool far = off > reach; _tall = _long * size / Mathf.Max(0.05f, off * _eyeWide);      // (how much of the picture it takes, top to bottom)
                    if (far != _far || _dressed) { _far = far; _dressed = false; foreach (var r in _rig.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = far; }
                }
                bool seen = false;
                if (!_far) foreach (var r in _rends) if (r != null && r.isVisible) { seen = true; break; }
                if (!seen)
                {
                    _lastYaw = transform.eulerAngles.y; _speed = 0; Unseen = true; _slopeAt = 0; _slopeSeen = false; _owed = 0;
                    _air = state == Fly || state == Float ? 1f : 0f; _swim = state == Swim || state == Dabble || state == Doze ? 1f : 0f; _dab = state == Dabble ? 1f : 0f;
                    _lie = state == Sleep || state == Doze ? 1f : 0f; _eat = state == Eat ? 1f : 0f; _happy = state == Happy ? 1f : 0f;
                    if (state != Sit) _sit = 0; if (state != Curl) _curl = 0;
                    TippedUp = 80f * _dab;
                    return;
                }
            }
            Unseen = false;
            // (it goes on in every frame; a few dots high, its wings and legs are bent anew every second or third. A little wing that whirrs is left as it is: it would seem to stutter)
            _owed += dt; int every = Always || _tall > 0.022f || species.flap >= 6f && _tall > 0.007f ? 1 : _tall > 0.011f ? 2 : 3;
            if (every > 1 && (Time.frameCount + seed) % every != 0 && _owed + dt < (every == 2 ? 0.037f : 0.055f)) { _last -= step; return; }
            dt = Mathf.Min(_owed, 0.12f); _owed = 0;
            _speed = Ease(_speed, went / dt, 10f, dt);
            _vy = Ease(_vy, Mathf.Abs(step.y) < Mathf.Max(3f, 130f * dt) ? step.y / dt : 0f, 6f, dt);
            float turned = Mathf.DeltaAngle(_lastYaw, transform.eulerAngles.y) / dt; _lastYaw = transform.eulerAngles.y; if (Mathf.Abs(turned) > 1500f) turned = 0f;
            float yawRate = _yawRate = Ease(_yawRate, turned, 14f, dt);
            bool flying = state == Fly, floating = state == Float, swimming = state == Swim || state == Dabble || state == Doze;
            Into(ref _air, ref _airV, flying || floating, 0.32f, dt);
            if (species.bird) Flight(dt, flying);
            bool low = species.frog || species.shell || species.crab || species.seal;      // (already on its belly: it doesn't sit up or lie down)
            Into(ref _sit, ref _sitV, state == Sit && !species.bird && !species.hog && !low, 0.42f, dt);
            Into(ref _lie, ref _lieV, state == Sleep || state == Doze, 0.65f, dt);
            Into(ref _eat, ref _eatV, state == Eat, 0.32f, dt);
            Into(ref _curl, ref _curlV, state == Curl && (species.hog || species.shell), 0.24f, dt);
            Into(ref _swim, ref _swimV, swimming, 0.4f, dt);
            Into(ref _dab, ref _dabV, state == Dabble, 0.55f, dt);
            Into(ref _happy, ref _happyV, state == Happy, 0.32f, dt);
            float stride = Mathf.Max(0.05f, species.stride * size);
            _phase += (floating ? 2.2f * dt : went / stride) * Mathf.PI * 2f;
            float pace = Mathf.Clamp01(_speed / Mathf.Max(0.1f, species.walk * size)), fast = Mathf.Clamp01((_speed - species.walk * 1.5f) / Mathf.Max(0.2f, species.run - species.walk * 1.5f));
            if (floating) { pace = 1f; fast = 0.6f; }
            float ground = 1f - _air, land = ground * (1f - _swim);
            Gait(dt, went, yawRate, land);
            // (what it weighs: its legs give as it comes down out of the air, once, and it stands; and up or down a step its body comes after its feet)
            float legW = _legLen * size, rise = Mathf.Abs(step.y) < 0.45f && _air < 0.1f && _swim < 0.1f ? step.y - _vy * dt : 0f; rise -= Mathf.Clamp(rise, -went * 0.6f, went * 0.6f);
            if (_flew && !flying && !floating && !swimming) { float hard = Mathf.Clamp01(0.45f + Mathf.Abs(_vy) * 0.25f); _give.Push(-11f * legW * hard); _nod.Push(130f * hard); } _flew = flying || floating;
            if (Mathf.Abs(rise) > 0.004f) _give.x = Mathf.Clamp(_give.x - rise, -legW * 0.8f - 0.01f, legW * 0.5f + 0.01f);
            _give.To(0f, 2.6f, 0.6f, dt); _nod.To(0f, 2.4f, 0.55f, dt);
            bool legs = _legs != null;

            // ---- the body as a whole
            Vector3 pos = Vector3.zero; Quaternion rot = Quaternion.identity;
            void About(Vector3 pivot, Quaternion q) { pos = pivot + q * (pos - pivot); rot = q * rot; }
            float amp = Mathf.Lerp(24f, 40f, fast) * pace, s = Mathf.Sin(_phase);
            if (species.bird)
            {
                float hop = legs ? 0f : species.hops ? Mathf.Abs(s) * 0.035f * pace * land : Mathf.Abs(s) * 0.006f * pace * land;
                pos.y += hop;
                // (to eat it tips forward from the hips, its legs bending under it, as far as brings its bill to the ground)
                if (legs) { if (_depth > 0) { About(_peckPivot, Quaternion.AngleAxis(_peckBody * _depth * land, Vector3.right)); pos.y -= _peckDrop * _depth * land; } }
                // (a long neck reaches down by itself: the body only dips)
                else if (_eat > 0) About(new Vector3(0, _legLen, 0), Quaternion.AngleAxis(((species.neck ? 20f : 52f) + (species.neck ? 3f : 10f) * Mathf.Sin(t * 11f)) * _eat * land, Vector3.right));
                // (an owl stands up on its perch; a waddle rolls a duck from foot to foot)
                if (species.upright > 0) About(new Vector3(0, _legLen, 0), Quaternion.AngleAxis(-species.upright * land, Vector3.right));
                if (species.swims && !species.hops && !legs) rot = Quaternion.AngleAxis(s * 7f * pace * land, Vector3.forward) * rot;
                _bank = _lean.To(Mathf.Clamp(yawRate * 0.35f, -40f, 40f) * _air, 1.1f, 0.65f, dt);
                // (in the air it lies level, whatever way its model stands on the ground)
                // (and it noses up as it climbs and down as it drops; slow, working hard, it stands up in the air on its wings)
                float nose = JointedWings ? Mathf.Clamp(-Mathf.Atan2(_vy, Mathf.Max(1.5f, _speed)) * Mathf.Rad2Deg * 0.6f, -28f, 28f) * (1f - _stand) - 24f * _stand * Mathf.Clamp01(_effort * 1.5f) : 0f;
                rot = Quaternion.AngleAxis(-_bank, Vector3.forward) * Quaternion.AngleAxis((species.tilt - 6f + nose) * _air, Vector3.right) * rot;
                pos.y += (JointedWings ? _lift : Mathf.Sin(t * species.flap * Mathf.PI * 2f) * -0.012f) * _air;
                if (_swim > 0)
                {
                    // on the water: down to its waterline, rocking a little; tipped up, its tail in the air, to feed
                    TippedUp = (80f + 5f * Mathf.Sin(t * 7f)) * _dab;
                    if (_dab > 0) About(new Vector3(0, _wl, 0), Quaternion.AngleAxis(TippedUp, Vector3.right));
                    rot = Quaternion.AngleAxis(Mathf.Sin(t * 1.7f) * 2.5f * _swim * (1f - _dab), Vector3.forward) * rot;
                    pos.y += (-_wl + Mathf.Sin(t * 2.3f) * 0.006f + _wl * 0.25f * _dab) * _swim;
                }
                else TippedUp = 0;
            }
            else
            {
                float bound = species.frog ? 0.09f : species.hops ? 0.05f : species.seal ? 0.03f : 0.014f;
                pos.y += (legs ? 0f : Mathf.Abs(s) * bound * pace * land * (species.hog || species.shell || species.crab ? 0.3f : 1f)) + (floating ? Mathf.Sin(t * 2.1f) * 0.03f : 0f);
                if (legs && _depth > 0) About(_peckPivot, Quaternion.AngleAxis(_peckBody * _depth * land, Vector3.right));      // (to eat, its shoulders come down)
                if (species.seal) rot = Quaternion.AngleAxis(s * 6f * pace * land, Vector3.right) * rot;      // (it humps itself along)
                if (species.crab) rot = Quaternion.AngleAxis(90f, Vector3.up) * rot;                         // (it goes sideways)
                if (_swim > 0) { pos.y += (-_wl + Mathf.Sin(t * 2.1f) * 0.006f) * _swim; rot = Quaternion.AngleAxis(Mathf.Sin(t * 1.5f) * 2f * _swim, Vector3.forward) * rot; }
                if (_sit > 0) About(new Vector3(0, _shoulderY, _shoulderZ), Quaternion.AngleAxis(-30f * _sit, Vector3.right));
                if (_lie > 0 && !low) pos.y -= _legLen * 0.72f * _lie;
                if (_happy > 0 && species.dog) rot = Quaternion.AngleAxis(Mathf.Sin(t * 13f) * 5f * _happy, Vector3.up) * rot;
                if (floating) rot = Quaternion.AngleAxis(-8f * _air, Vector3.right) * rot;
            }
            if (legs)
            {
                // what its legs do to it: up and down, rocking, rolling from foot to foot, a hop's hold and leap
                var mid = species.bird ? _peckPivot : new Vector3(0, _legL, (_shoulderZ + _hipZ) * 0.5f);
                About(mid, Quaternion.AngleAxis(_gYaw, Vector3.up) * Quaternion.AngleAxis(_gRoll, Vector3.forward) * Quaternion.AngleAxis(_gPitch, Vector3.right));
                pos += new Vector3(_gx, _gy, _gz); if (land > 0f && _lie < 0.9f) { pos.y += Mathf.Clamp(_give.x, -legW * 0.6f, legW * 0.3f) / size * land * (1f - _lie); About(mid, Quaternion.AngleAxis(Mathf.Clamp(_nod.x, -10f, 10f) * land, Vector3.right)); }
            }
            Slope(dt); if (_lies != Quaternion.identity) { float with = land * (1f - _curl); if (with > 0f) { var tip = Quaternion.Slerp(Quaternion.identity, _bodyLies, with); pos = tip * pos; rot = tip * rot; } }
            _rig.localPosition = pos * size; _rig.localRotation = rot;
            _rig.localScale = Vector3.one * size * (1f + 0.05f * _curl);

            // ---- legs
            LegSwing = amp * s;
            if (legs) LegsPose(dt);
            else if (species.bird)
            {
                // (tucked back in the air; standing straight under an owl; paddling under a duck, trailing when it tips up)
                float tuck = -65f * _air * (1f - 0.75f * _reach) - species.upright * land, paddle = 30f * _swim * (1f - _dab);
                Turn("leg_l", Swing(tuck + (species.hops ? 0 : amp * 1.1f * s) * land + paddle * s));
                Turn("leg_r", Swing(tuck + (species.hops ? 0 : -amp * 1.1f * s) * land - paddle * s));
            }
            else
            {
                float lag = fast * 0.7f;      // at a run the pair lands almost together
                float fl = amp * Mathf.Sin(_phase), fr = amp * Mathf.Sin(_phase + Mathf.PI - Mathf.PI * lag * 0.8f), bl = amp * Mathf.Sin(_phase + Mathf.PI + Mathf.PI * lag * 0.2f), br = amp * Mathf.Sin(_phase + Mathf.PI * lag);
                float front = -30f * _sit + (low ? 0f : 78f * _lie), back = 72f * _sit + (low ? 0f : 80f * _lie);
                if (species.frog || species.hops)
                {
                    // a hop: both hind legs kick back together and both front legs reach, not one after another
                    float kick = Mathf.Abs(s) * pace * land;
                    fl = fr = (species.frog ? 30f : 34f) * kick; bl = br = (species.frog ? -80f : -46f) * kick;
                    if (species.frog) { bl -= 55f * _swim; br -= 55f * _swim; }      // (afloat, its legs trail)
                }
                if (species.crab) { fl = bl = 0; fr = br = 0; }
                if (species.seal) { fl *= 0.6f; fr *= 0.6f; }
                Turn("leg_fl", Swing(fl * (1 - _sit) * (1 - _lie) + front)); Turn("leg_fr", Swing(fr * (1 - _sit) * (1 - _lie) + front));
                Turn("leg_bl", Swing(bl * (1 - _sit) * (1 - _lie) + back)); Turn("leg_br", Swing(br * (1 - _sit) * (1 - _lie) + back));
                foreach (string leg in FourLegs) if (_p.TryGetValue(leg, out var lp)) lp.t.localScale = lp.scale * Mathf.Max(0.02f, 1f - _curl);
                if (species.crab)
                {
                    // its legs lift and set down in turn, each side's pairs opposite; its claws open a little when it is alarmed or eating
                    float lift = 16f * pace;
                    Turn("leg_fl", Quaternion.AngleAxis(lift * s, Vector3.forward)); Turn("leg_bl", Quaternion.AngleAxis(-lift * s, Vector3.forward));
                    Turn("leg_fr", Quaternion.AngleAxis(lift * s, Vector3.forward)); Turn("leg_br", Quaternion.AngleAxis(-lift * s, Vector3.forward));
                    float raise = 24f * Mathf.Max(_happy, _eat * (0.5f + 0.5f * Mathf.Sin(t * 8f)));
                    Turn("claw_l", Quaternion.AngleAxis(-raise, Vector3.right)); Turn("claw_r", Quaternion.AngleAxis(-raise, Vector3.right));
                }
            }

            // ---- wings: folded along the body on the ground, beating in the air
            int k = 0; float beat = Mathf.Sin(t * species.flap * Mathf.PI * 2f); WingBeat = (JointedWings ? _raise : 14f + 46f * beat) * _air;
            foreach (string w in TwoWings)
            {
                if (!_p.TryGetValue(w, out var wing)) continue;
                if (_wing[k] != null) { WingPose(k, wing, w); k++; continue; }
                float side = _wingSide[k];
                var folded = Quaternion.AngleAxis(-side * 58f, Vector3.forward) * Quaternion.AngleAxis(side * 80f, Vector3.up);
                var out_ = Quaternion.AngleAxis(side * WingBeat, Vector3.forward);
                wing.t.rotation = _rig.rotation * Quaternion.Slerp(folded, out_, _air) * wing.rest;
                var sc = wing.scale; sc[_wingAxis[k]] *= Mathf.Lerp(0.62f, 1f, _air);
                // a model with a folded wing of its own (wingfold_l, wingfold_r: modelled lying along its flank) shows that on
                // the ground and its spread wing in the air; they change over as it takes off, each drawn small as it goes
                if (_p.TryGetValue("wingfold" + w.Substring(4), out var fold))
                {
                    float unfold = Mathf.InverseLerp(0.12f, 0.3f, _air);
                    bool spread = unfold > 0.001f, tucked = unfold < 0.999f;
                    if (wing.t.gameObject.activeSelf != spread) wing.t.gameObject.SetActive(spread);
                    if (fold.t.gameObject.activeSelf != tucked) fold.t.gameObject.SetActive(tucked);
                    wing.t.localScale = sc * Mathf.Lerp(0.55f, 1f, unfold);
                    fold.t.localScale = fold.scale * Mathf.Lerp(1f, 0.6f, unfold);
                }
                else
                {
                    // (a wing with no folded shape of its own: drawn narrower as it folds, so its feathers lie along the back
                    // and do not stand over it like a fan)
                    sc[_chordAxis[k]] *= Mathf.Lerp(0.5f, 1f, _air);
                    wing.t.localScale = sc;
                }
                k++;
            }

            // ---- tail
            float wag = species.dog ? Mathf.Sin(t * 15f) * 34f * Mathf.Max(_happy, 0.25f * (state == Sit ? 1 : 0)) : Mathf.Sin(t * 5f) * 10f * _happy;
            TailWag = wag;
            if (species.swims && species.bird) wag += Mathf.Sin(t * 17f) * 16f * Mathf.Clamp01(_swim * (1f - _dab) * _dab * 4f);      // (a waggle as it rights itself)
            if (species.cat) wag = Mathf.Sin(t * 1.6f) * 12f + Mathf.Sin(t * 5f) * 10f * _happy;                                         // (a cat's tail is never quite still)
            var tailR = Quaternion.AngleAxis(wag + Mathf.Sin(_phase) * 7f * pace * (legs ? 0f : 1f), Vector3.up) * Swing(species.bird ? 14f * _air - 22f * _stand * _air : species.seal ? 18f * s * pace : -14f * fast + 20f * _lie);
            Turn("tail", tailR);
            if (_tail != null) TailPose(tailR, dt, t, yawRate, pace);

            // ---- head: towards what it looks at, down to eat, tucked in asleep
            float wantYaw = 0, wantPitch = 0;
            if (lookAt.HasValue && _lie < 0.5f && _curl < 0.5f)
            {
                var to = transform.InverseTransformPoint(lookAt.Value) - (_p.TryGetValue("head", out var hp) ? hp.pos * size : Vector3.up * 0.2f);
                wantYaw = Mathf.Clamp(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -65f, 65f);
                wantPitch = Mathf.Clamp(-Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, -40f, 30f);
            }
            if (legs) { }
            else if (!species.bird) wantPitch += ((species.seal || species.shell || species.frog || species.crab ? 20f : 58f) + 7f * Mathf.Sin(t * 9f)) * _eat;
            else if (species.neck) wantPitch += (46f + 6f * Mathf.Sin(t * 9f)) * _eat * land;
            wantPitch += 30f * _lie + 30f * _sit * 0.0f - 8f * _happy + (species.bird && !species.hops && !legs ? Mathf.Sin(_phase * 2f) * 7f * pace * land : 0f);
            if (_eat > 0.3f) wantYaw = 0;
            // (a bird asleep lays its head back along its body; a duck tipped up keeps its neck straight down)
            if (species.bird) { wantYaw = Mathf.Lerp(wantYaw, 150f, _lie); wantPitch = Mathf.Lerp(wantPitch, 12f, Mathf.Max(_lie, _dab)); if (_dab > 0.3f) wantYaw = 0; }
            // (a bird looks about in quick turns of its head, holding each; it has its eye on what it looks at only some of the time)
            if (species.bird && legs && _eat < 0.3f && _lie < 0.3f && _air < 0.5f)
            {
                if (Time.time > _glanceAt) { var gr = new System.Random(seed * 17 + _glanceN++); _glanceAt = Time.time + 0.5f + 2.2f * (float)(gr.NextDouble() * gr.NextDouble()); _glanceOwn = gr.NextDouble() < 0.4; _glanceYaw = (float)(gr.NextDouble() * 2 - 1) * 60f; _glancePitch = (float)(gr.NextDouble() * 2 - 1) * 12f + 3f; }
                if (!_glanceOwn || !lookAt.HasValue) { wantYaw = _glanceYaw; wantPitch += _glancePitch; }
            }
            if (legs) { wantYaw += Mathf.Clamp(yawRate * 0.1f, -30f, 30f) * land; wantPitch -= _gPitch * 0.7f; }      // (it looks into a turn, and its head keeps level while its body rocks)
            float quick = species.bird && legs ? 26f : 7f;
            _headYaw = _hy.To(wantYaw, quick * 0.27f, 0.72f, dt); _headPitch = _hp.To(wantPitch, (species.bird && legs ? 24f : 9f) * 0.27f, 0.72f, dt);
            float bill = legs ? _peckHead * _depth * (species.bird ? land : 1f) : 0f;      // (down to what it eats: said by Gait, not eased: a jab is quick)
            HeadDown = legs ? _headPitch + bill + _peckBody * _depth : _headPitch + (species.bird ? 52f * _eat : 0f);
            // (sitting, the body leans back: the head stays level)
            // (the neck goes where the head goes, as when they were one piece; in the air it stretches out forward and the
            // head stays level on the end of it)
            bool necked = _p.TryGetValue("neck", out var nk);
            float nod = necked && _p.TryGetValue("head", out var onIt) ? Mathf.Atan2(_headZ, Mathf.Max(0.01f, Mathf.Abs(onIt.pos.y - nk.pos.y))) * Mathf.Rad2Deg : 0f;      // (a long neck does the head's darting forward)
            Turn("neck", Quaternion.AngleAxis(_headYaw, Vector3.up) * Quaternion.AngleAxis(_headPitch + bill + nod + species.stretch * _air, Vector3.right));
            Turn("head", Quaternion.AngleAxis(_headYaw, Vector3.up) * Quaternion.AngleAxis(_headPitch + (necked ? bill * 0.25f - nod : bill) + 30f * _sit + species.upright * land * (species.bird ? 1f : 0f), Vector3.right));
            if (_p.TryGetValue("head", out var hd))
            {
                hd.t.localScale = hd.scale * Mathf.Max(0.02f, 1f - _curl);
                if (legs && species.bird && !necked) hd.t.position = _rig.TransformPoint(hd.pos + new Vector3(0, 0, _headZ));
            }

            // ---- eyes: a blink now and then, shut asleep and curled up, half shut when pleased
            if (Time.time > _blinkAt + 0.13f) _blinkAt = Time.time + 1.6f + 4.5f * Mathf.PerlinNoise(t, 0.3f);
            float open = Time.time > _blinkAt ? 0.08f : 1f;
            open = Mathf.Min(open, 1f - 0.92f * Mathf.Max(_lie, _curl)); open = Mathf.Min(open, 1f - 0.55f * _happy);
            EyesOpen = open;
            if (_p.TryGetValue("eyes", out var ey)) { var sc = ey.scale; sc[_eyeAxis] *= open; ey.t.localScale = sc; }
            WornStep(t);
        }

        // ------------------------------------------------------------------ wearing what its person wears
        /// <summary>Off the ground with its person (its small wings beat, its hat's rotor spins fast).</summary>
        public bool aloft;
        string _shoes = "", _wingsId = "";
        readonly List<GameObject> _worn = new List<GameObject>();
        readonly List<(Transform t, Quaternion rest, float side)> _wornWings = new List<(Transform, Quaternion, float)>();
        Transform _rotor; Vector3 _rotorAxis;
        public string WornShoes => _shoes; public string WornWings => _wingsId; public string WornGloves => _glovesId; public int WornCount => _worn.Count;

        /// <summary>Small copies of its person's shoes (a pair for each pair of feet) and wings or helicopter hat.</summary>
        string _glovesId = "";
        public void Wear(string shoes, string wings, string gloves = "")
        {
            shoes = shoes ?? ""; wings = wings ?? ""; gloves = gloves ?? "";
            // one that flies by itself (a pigeon, a crow, a raven) wears none of my flying gear: its own wings do
            // (the wish, 2026-12-24: "strapping extra wings on crows is weird")
            if (species != null && species.FliesItself) { wings = ""; var kind = Together.Fly.Shoes.KindOf(shoes); if (kind != null && kind.flies) shoes = ""; }
            if (shoes == _shoes && wings == _wingsId && gloves == _glovesId) return;
            _shoes = shoes; _wingsId = wings; _glovesId = gloves;
            foreach (var g in _worn) if (g != null) Destroy(g);
            _worn.Clear(); _wornWings.Clear(); _rotor = null;
            // four feet: my gloves go on its front paws and my shoes on the back ones (shoes alone: on all four)
            bool paws = gloves != "" && !species.bird;
            if (shoes != "") PutShoes(shoes, species.bird ? new[] { ("leg_l", "leg_r") } : paws ? new[] { ("leg_bl", "leg_br") } : new[] { ("leg_fl", "leg_fr"), ("leg_bl", "leg_br") });
            if (paws) PutShoes(gloves, new[] { ("leg_fl", "leg_fr") });
            if (wings != "") PutWings(wings);
        }

        GameObject Copy(string model)
        {
            var prefab = Resources.Load<GameObject>("Catalogue/" + model); if (prefab == null) return null;
            var go = Instantiate(prefab, _rig); go.name = "worn " + model; _dressed = true;
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
            foreach (var col in go.GetComponentsInChildren<Collider>()) Destroy(col);
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>()) Destroy(mb);
            _worn.Add(go);
            return go;
        }

        void PutShoes(string model, (string, string)[] pairs)
        {
            foreach (var (l, r) in pairs)
            {
                if (!_p.TryGetValue(l, out var a) || !_p.TryGetValue(r, out var b)) continue;
                var go = Copy(model); if (go == null) return;
                var box = Together.Games.Tool.LocalBounds(go.transform);
                float gap = Mathf.Max(0.02f, Mathf.Abs(a.pos.x - b.pos.x)), s = Mathf.Clamp(gap * 2.1f / Mathf.Max(0.01f, box.size.x), 0.02f, 2f);
                go.transform.localScale *= s;
                var mid = (a.pos + b.pos) / 2;
                go.transform.localPosition = new Vector3(mid.x - box.center.x * s, -box.min.y * s, mid.z - box.center.z * s + gap * 0.25f);
            }
        }

        void PutWings(string model)
        {
            var kind = Together.Fly.Wings.KindOf(model); var go = Copy(model); if (go == null) return;
            var keep = new List<Transform>(); Transform rotor = null; var mark = new Dictionary<string, Transform>();
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                int cut = t.name.IndexOf("__", System.StringComparison.Ordinal); if (cut < 0) continue;
                string n = t.name.Substring(cut + 2);
                if (n.StartsWith("at_")) mark[n.Substring(3)] = t;
                else if (n == "wing_l" || n == "wing_r" || n == "pack" || n == "hat" || n == "rotor") { keep.Add(t); if (n == "rotor") rotor = t; }
            }
            if (keep.Count > 0) foreach (var mr in go.GetComponentsInChildren<Renderer>(true)) { bool part = false; foreach (var k in keep) if (mr.transform == k || mr.transform.IsChildOf(k)) part = true; if (!part) mr.enabled = false; }
            if (!mark.ContainsKey("root_l") || !mark.ContainsKey("root_r") || !mark.ContainsKey("up") || !mark.ContainsKey("back")) return;
            Vector3 P(string m) => _rig.InverseTransformPoint(mark[m].position);
            Vector3 mid = (P("root_l") + P("root_r")) / 2, u = (P("up") - mid).normalized, bk = Vector3.ProjectOnPlane(P("back") - mid, u).normalized;
            bool heli = kind != null && kind.heli;
            go.transform.localRotation = Quaternion.Inverse(Quaternion.LookRotation(-bk, u)) * go.transform.localRotation;
            go.transform.localScale *= heli ? species.head / 0.108f : species.body / 0.62f;
            var seat = heli ? (_m.TryGetValue("crown", out var cr) ? cr : Vector3.up * 0.2f) : (_m.TryGetValue("back", out var bm) ? bm : Vector3.up * 0.2f);
            go.transform.localPosition += seat - (P("root_l") + P("root_r")) / 2;
            if (heli)
            {
                if (_p.TryGetValue("head", out var head)) go.transform.SetParent(head.t, true);
                _rotor = rotor; if (rotor != null) _rotorAxis = Quaternion.Inverse(rotor.rotation) * _rig.up;
                return;
            }
            if (kind != null && kind.plane) return;      // (stiff wings: they stay as they hang)
            foreach (var t in keep)
                if (t.name.EndsWith("wing_l") || t.name.EndsWith("wing_r"))
                {
                    // (which side it is on: from where the wing's own middle lies)
                    var r0 = t.GetComponentInChildren<Renderer>(); var c = r0 != null ? _rig.InverseTransformPoint(r0.bounds.center) : _rig.InverseTransformPoint(t.position);
                    _wornWings.Add((t, Quaternion.Inverse(_rig.rotation) * t.rotation, c.x >= seat.x ? 1f : -1f));
                }
        }

        void WornStep(float t)
        {
            if (_rotor != null) _rotor.Rotate(_rotorAxis, (aloft ? 11f : 0.6f) * 360f * Time.deltaTime, Space.Self);
            foreach (var (w, rest, side) in _wornWings)
                if (w != null) w.rotation = _rig.rotation * Quaternion.AngleAxis(side * (aloft ? 12f + 30f * Mathf.Sin(t * 13f) : -6f), Vector3.forward) * rest;
        }

        // ------------------------------------------------------------------ its voice
        // When it calls comes from the clock every game shares and its own number, and nothing else: the same animal
        // calls at the same moment in every game, with nothing sent. Its kind's time between calls is a row of spans; in
        // each it has one moment of its own, and whether it calls then goes by what it is doing and the time of day.
        byte _wasState; bool _voiced, _calledNow; long _slot = long.MinValue; double _callAt; float _callP, _alarmAt = -99f;
        /// <summary>Told to make all the noise it can (the Pets app's switch on a search; the wish of 2026-12-24:
        /// "options to make lots of noise around them", and her answer: a switch, and while it is on they caw and bark
        /// round the person without stopping). It calls every second or two at the full strength of its voice. This is
        /// the one exception to her rule that animals are quiet and seldom heard (Calls.Quiet, Calls.Rare): it is
        /// asked for, by her, for these animals, round this person. When it calls still comes from the shared clock
        /// and its own number, so every game hears each call at the same moment.</summary>
        public bool rowdy; long _rowdySlot = long.MinValue; double _rowdyAt; bool _rowdyDone;
        /// <summary>A rowdy one calls once in every span this long (seconds), and this many times as loud as it does
        /// by itself (which makes up for Calls.Quiet: its real voice).</summary>
        public const double RowdyEvery = 1.7; public const float RowdyLoud = 4f;
        /// <summary>How many noises it has made (for tests), and the last.</summary>
        public int Said { get; private set; } public string LastSaid { get; private set; }
        /// <summary>How many times it has got up into the air with a clatter of wings (for tests).</summary>
        public int GotUp { get; private set; }
        /// <summary>For tests: every chance to call is taken.</summary>
        public static bool Chatty;

        static float Hash01(int a, int b)
        {
            unchecked { uint h = (uint)a * 374761393u + (uint)b * 668265263u; h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16; return (h & 0xffffff) / 16777216f; }
        }
        /// <summary>The moment in one span that an animal of this kind with this number may call, and its draw for it (0 to 1).</summary>
        public static double CallAt(Species sp, int seed, long slot, out float draw)
        {
            float off = (seed % 1000) / 1000f;
            draw = Hash01(seed ^ 0x5bd1e995, (int)slot);
            return (slot + off + 0.9 * Hash01(seed, (int)slot)) * sp.callEvery;
        }
        /// <summary>How likely it is to call when its moment comes: never asleep or with its mouth full; young ones more;
        /// the evening singers nearly always as the light goes; by night only those that are about then.</summary>
        public static float CallChance(Species sp, byte state, string mood)
        {
            if (state == Sleep || state == Doze || state == Curl) return 0f;
            if ((state == Eat || state == Dabble) && !sp.little) return 0f;
            bool dusk = mood == "dusk", night = mood == "night" || mood == "eerie";
            float p = sp.little ? 0.7f : 0.55f;
            if (dusk && sp.evensong) p = 0.95f;
            if (sp.dawnsong) { float m = Together.World.DayCycle.Minute; return m >= 54f || m < 2f ? 0.8f : p * Calls.Rare; }      // (a rooster: as the light comes, and hardly ever after)
            if (night && !sp.night && !sp.nightVoice) p *= 0.25f;
            return p * Calls.Rare;      // (one in ten of what it was: Calls.Rare)
        }

        void Say(string what, float loud = 1f)
        {
            if (what == null) return;
            Said++; LastSaid = what;
            // (a small one of its kind is a little higher, a big one a little lower)
            Calls.Play(what, seed + Said, transform.position + Vector3.up * Mathf.Max(0.05f, species.body * 0.5f), loud, Mathf.Clamp(1f / Mathf.Max(0.5f, size), 0.8f, 1.25f));
        }

        void Voice()
        {
            var sp = species; if (sp == null) return;
            if (!_voiced) { _voiced = true; _wasState = state; }
            if (state != _wasState)
            {
                byte was = _wasState; _wasState = state;
                if (state == Happy) Say(sp.glad ?? sp.call);
                else if (state == Fly && sp.bird && was != Float && !sp.night)      // (an owl's wings make no sound)
                {
                    // (getting up: the clatter of its wings, bigger birds lower and louder; a startled one cries out as it goes)
                    GotUp++;
                    Calls.Play("wings", seed + Said, transform.position + Vector3.up * 0.3f, Mathf.Clamp01(sp.body * 3f), Mathf.Clamp(0.34f / Mathf.Max(0.08f, sp.body), 0.7f, 2.2f));
                    if (sp.alarm != null && Time.time - _alarmAt > 8f && (Chatty || Hash01(seed, Said + 77) < 0.6f)) { _alarmAt = Time.time; Say(sp.alarm); }
                }
                else if (state == Run && !sp.bird && sp.alarm != null && (was == Idle || was == Eat || was == Walk || was == Sit) && Time.time - _alarmAt > 8f) { _alarmAt = Time.time; Say(sp.alarm); }
            }
            if (sp.call == null || sp.callEvery <= 0f) return;
            double now = Together.Fly.Craft.Now;
            if (rowdy)
            {
                long rs = (long)System.Math.Floor(now / RowdyEvery);
                if (rs != _rowdySlot) { _rowdySlot = rs; _rowdyAt = (rs + 0.8 * Hash01(seed ^ 0x2545f491, (int)rs)) * RowdyEvery; _rowdyDone = false; }
                if (!_rowdyDone && now >= _rowdyAt)
                {
                    _rowdyDone = true;
                    // (now its alarm, now its ordinary call: a row, not a metronome)
                    if (now - _rowdyAt < 0.6 && state != Sleep && state != Doze && state != Curl) Say(sp.alarm != null && Hash01(seed, (int)rs) < 0.4f ? sp.alarm : sp.call, RowdyLoud);
                }
                return;
            }
            long slot = (long)System.Math.Floor(now / sp.callEvery - (seed % 1000) / 1000f);
            if (slot != _slot) { _slot = slot; _callAt = CallAt(sp, seed, slot, out _callP); _calledNow = false; }
            if (!_calledNow && now >= _callAt)
            {
                _calledNow = true;
                var net = Together.Net.NetGame.Instance;
                if (now - _callAt < 1.0 && (Chatty ? CallChance(sp, state, null) > 0f : _callP < CallChance(sp, state, net != null ? net.MoodNow : null))) Say(sp.call);
            }
        }

        // ------------------------------------------------------------------ little hearts
        static Mesh _heart; static Material _pink;
        /// <summary>A few hearts rise from it (stroked, fed from the hand, glad to see you).</summary>
        public void Hearts(int many = 4)
        {
            Loved++;
            if (Application.isBatchMode) return;
            if (_heart == null)
            {
                var v = new List<Vector3>(); var tr = new List<int>(); v.Add(Vector3.zero);
                for (int i = 0; i <= 40; i++) { float a = i / 40f * Mathf.PI * 2f; v.Add(new Vector3(16f * Mathf.Pow(Mathf.Sin(a), 3), 13f * Mathf.Cos(a) - 5f * Mathf.Cos(2 * a) - 2f * Mathf.Cos(3 * a) - Mathf.Cos(4 * a), 0) / 34f); }
                for (int i = 1; i <= 40; i++) { tr.Add(0); tr.Add(i); tr.Add(i + 1); tr.Add(0); tr.Add(i + 1); tr.Add(i); }
                _heart = new Mesh { name = "heart" }; _heart.SetVertices(v); _heart.SetTriangles(tr, 0); _heart.RecalculateBounds();
                var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                _pink = new Material(sh) { color = new Color(1f, 0.42f, 0.6f) }; if (_pink.HasProperty("_BaseColor")) _pink.SetColor("_BaseColor", new Color(1f, 0.42f, 0.6f));
            }
            for (int i = 0; i < many; i++)
            {
                var go = new GameObject("heart"); go.AddComponent<MeshFilter>().sharedMesh = _heart;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = _pink; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.AddComponent<Heart>().Set(Point("crown") + Random.insideUnitSphere * 0.08f * size, 0.05f + 0.05f * size, i * 0.18f);
            }
        }
        /// <summary>How many times hearts have risen from it (for tests).</summary>
        public int Loved { get; private set; }

        class Heart : MonoBehaviour
        {
            Vector3 _from; float _big, _t, _wait, _sway;
            public void Set(Vector3 from, float big, float wait) { _from = from; _big = big; _wait = wait; _sway = Random.value * 6f; transform.position = from; transform.localScale = Vector3.zero; }
            void Update()
            {
                using var tookHere = Hitches.Took("animals");
                if ((_wait -= Time.deltaTime) > 0) return;
                _t += Time.deltaTime; float k = _t / 1.5f;
                if (k >= 1f) { Destroy(gameObject); return; }
                transform.position = _from + Vector3.up * (0.1f + k * 0.55f) + Vector3.right * Mathf.Sin(_sway + _t * 4f) * 0.04f;
                transform.localScale = Vector3.one * _big * Mathf.Sin(Mathf.Clamp01(k * 4f) * Mathf.PI * 0.5f) * (1f - k * k);
                var cam = Camera.main; if (cam != null) transform.rotation = cam.transform.rotation;
            }
        }
    }
}
