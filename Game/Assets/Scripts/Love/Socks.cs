using System;
using System.Collections.Generic;
using Together.Avatars;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.Love
{
    /// <summary>
    /// The wedding socks themselves (her answers of 2026-12-24): socks and never rings; you ask with one sock held
    /// out; engaged, each wears one (on the left, the heart's side); the second goes on at the wedding. Each wears
    /// the other's color, with their own in the cuff, heel, toe and pattern. Calf-high, under any shoe and always
    /// showing above it. Who wears what is known from the book (Hearts), the same in every game; this puts it on
    /// their bodies: the sock is cut from the wearer's own leg (SockFit) and painted (SockLook). Pant legs go into
    /// the sock, or hang over it: each wearer's own choice (mine, not hers: tucked in until they say otherwise).
    /// </summary>
    public static class Socks
    {
        /// <summary>Who is engaged or married changed.</summary>
        public static event Action Wearers;
        public static void Changed() => Wearers?.Invoke();
        /// <summary>Does this one wear a wedding sock at all (one, engaged; the pair, married)?</summary>
        public static bool Wears(string name) => Hearts.Of(name) != null;

        public struct Worn
        {
            public int count; public string pattern, main, trim, with;
            /// <summary>Their pant legs hang over the sock (their own choice); else they are tucked into it.</summary>
            public bool over;
            public string Key => count == 0 ? "" : count + "|" + pattern + "|" + main + "|" + trim;
        }

        /// <summary>What somebody has on: nothing, one sock (engaged) or the pair (married). The sock's own color is
        /// the color of the one they are with; their own color is its second.</summary>
        public static Worn Of(string name)
        {
            var c = Hearts.Of(name);
            if (c == null) return default;
            bool first = Hearts.Same(c.a, name);
            return new Worn { count = c.Married || (first ? c.secondA : c.secondB) ? 2 : 1, pattern = SockLook.Known(c.sock) ? c.sock : SockLook.First, main = first ? c.ColorB : c.ColorA, trim = first ? c.ColorA : c.ColorB, with = c.Other(name), over = (first ? c.legsA : c.legsB) == "over" };
        }

        /// <summary>In words, for a mind or a line of text: "one wedding sock, green with pink hearts".</summary>
        public static string Words(string name)
        {
            var w = Of(name);
            if (w.count == 0) return null;
            string look = w.pattern == "plain" ? $"{SockLook.Word(w.main)} with a {SockLook.Word(w.trim)} cuff, heel and toe" : $"{SockLook.Word(w.main)} with {SockLook.Word(w.trim)} {SockLook.NameOf(w.pattern).ToLowerInvariant()}";
            return (w.count == 1 ? "one wedding sock, on the left foot, " : "a pair of wedding socks, ") + look;
        }

        /// <summary>What a mind is told about the socks on its own feet (nothing, if it wears none).</summary>
        public static string ForMind(string name)
        {
            var w = Of(name);
            if (w.count == 0) return "";
            string theirs = SockLook.Word(w.main), mine = SockLook.Word(w.trim);
            return $" You wear {Words(name)}: " + (theirs == mine ? $"you and {w.with} both chose {mine}" : $"{theirs} is {w.with}'s color and {mine} is your own") + $". {w.with} wears the same the other way round."
                + (w.count == 1 ? " The second sock goes on at the wedding." : "");
        }

        static float _at;
        static readonly List<(string name, AvatarBody body)> _bodies = new List<(string, AvatarBody)>();

        /// <summary>Everybody who has a name and a body here, in any game.</summary>
        public static List<(string name, AvatarBody body)> Bodies()
        {
            _bodies.Clear();
            var net = NetGame.Instance;
            if (net == null) return _bodies;
            if (net.MyBody != null) _bodies.Add((net.playerName, net.MyBody));
            foreach (var o in net.Others) if (o != null && o.body != null && !string.IsNullOrEmpty(o.playerName)) _bodies.Add((o.playerName, o.body));
            foreach (var n in Npc.Bodies) if (n.BodyNow != null) _bodies.Add((n.Name, n.BodyNow));
            return _bodies;
        }

        /// <summary>Every frame, in every game that draws: bodies are dressed as the book says. (One sock is cut in a
        /// frame at most: cutting one takes a few hundredths of a second.)</summary>
        public static void Tick()
        {
            if (NetGame.Headless || Time.unscaledTime < _at) return;
            _at = Time.unscaledTime + 0.3f;
            bool may = true;
            foreach (var (name, body) in Bodies())
            {
                if (body == null) continue;
                var worn = Of(name);
                var w = body.GetComponent<SockWearer>();
                if (w == null && worn.count > 0) w = body.gameObject.AddComponent<SockWearer>();
                if (w != null && w.Wear(worn, may)) may = false;
                // asking: the sock they ask with is in their hand until they are answered
                string asks = Hearts.AskingWith(name);
                var held = body.GetComponent<HeldSock>();
                if (asks != null) { if (held == null) held = body.gameObject.AddComponent<HeldSock>(); held.Show(asks); }
                else if (held != null) UnityEngine.Object.Destroy(held);
            }
        }

        /// <summary>The cloth all wedding socks are made of.</summary>
        public static Material Cloth(Texture2D picture)
        {
            var m = new Material(Shader.Find("Together/Painted")) { name = "wedding sock" };
            m.SetColor("_BaseColor", Color.white); m.SetTexture("_BaseMap", picture);
            m.SetFloat("_Paint", 0f); m.SetFloat("_Pattern", 0f); m.SetFloat("_SelfLight", 0.3f);
            return m;
        }
    }

    /// <summary>On a body that wears a wedding sock or the pair: makes them, shows as many as are worn, paints them,
    /// and tucks the trouser legs in. Taken off, the body is exactly as it was.</summary>
    public sealed class SockWearer : MonoBehaviour
    {
        AvatarBody _body;
        readonly SockFit.Fitted[] _fit = new SockFit.Fitted[2];
        readonly bool[] _tried = new bool[2];
        readonly SkinnedMeshRenderer[] _smr = new SkinnedMeshRenderer[2];
        Material _mat; Texture2D _tex; string _lookKey = "", _tuckKey = "";
        SockFit.Trousers? _way;      // what the socks I have were cut for
        int _count;
        // what is being worked out on another thread just now: a sock being cut for each leg, the picture being painted
        readonly SockFit.Job[] _job = new SockFit.Job[2];
        readonly System.Threading.Tasks.Task[] _cut = new System.Threading.Tasks.Task[2];
        System.Threading.Tasks.Task<Color32[]> _painting; string _paintingKey; float _paintTook;
        readonly Dictionary<SkinnedMeshRenderer, Mesh> _was = new Dictionary<SkinnedMeshRenderer, Mesh>();
        readonly List<Mesh> _made = new List<Mesh>();

        public int Count => _count;
        public Socks.Worn Worn { get; private set; }
        public string Why { get; private set; }
        public float PaintMs { get; private set; }
        public SockFit.Fitted Fit(int leg) => _fit[leg];
        public SkinnedMeshRenderer Renderer(int leg) => _smr[leg];
        public Texture2D Picture => _tex;
        /// <summary>How many of the wearer's own meshes have a trouser leg tucked in just now.</summary>
        public int Tucked => _was.Count;
        /// <summary>Nothing more to come: what is worn is cut, painted and on.</summary>
        public bool Settled
        {
            get
            {
                if (_cut[0] != null || _cut[1] != null || _painting != null) return false;
                if (_count == 0) return true;
                for (int leg = 0; leg < 2; leg++) if (_fit[leg] == null && !_tried[leg]) return false;
                return (_fit[0] == null && _fit[1] == null) || _lookKey == Worn.Key;
            }
        }

        /// <summary>Wears this many, looking like this. True if a body had to be read for it (the one heavy thing: one
        /// a frame); with may false nothing heavy is begun now, and it is asked again. The cutting and the painting
        /// are done on other threads, so nobody's game stops for a sock: it is on a moment after it is asked for.</summary>
        public bool Wear(Socks.Worn worn, bool may = true)
        {
            if (_body == null) _body = GetComponent<AvatarBody>();
            if (_body == null) return false;
            bool heavy = false;
            // a sock that was being cut is ready: its mesh is made, and it is put on
            for (int leg = 0; leg < 2; leg++)
            {
                if (_cut[leg] == null || !_cut[leg].IsCompleted) continue;
                var job = _job[leg]; _cut[leg] = null; _job[leg] = null;
                try
                {
                    _fit[leg] = SockFit.Finish(job, out string why);
                    if (_fit[leg] == null) { Why = why; Debug.LogWarning($"[Socks] no {(leg == 0 ? "left" : "right")} sock for {name}: {why}"); }
                    else { Debug.Log($"[Socks] {name}, {(leg == 0 ? "left" : "right")}: {_fit[leg].note}"); Dress(leg); }
                }
                catch (Exception e) { Why = e.Message; Debug.LogWarning($"[Socks] couldn't make a sock for {name}: {e}"); }
            }
            // worn another way than they were cut for (pant legs in, or over): cut again, once nothing is being cut
            var want = worn.over ? SockFit.Trousers.Under : SockFit.Way;
            if (worn.count > 0 && _way != want && _cut[0] == null && _cut[1] == null)
            {
                if (_way != null) Uncut();
                _way = want;
            }
            // both are cut as soon as one is worn: the second is put by for the wedding, so nothing has to be cut in the middle of it
            if (worn.count > 0)
                for (int leg = 0; leg < 2; leg++)
                {
                    if (_fit[leg] != null || _tried[leg]) continue;
                    if (!may || heavy) break;
                    _tried[leg] = true; heavy = true;
                    try
                    {
                        var job = SockFit.Prepare(_body, leg == 0, out string why, _way);
                        if (job == null) { Why = why; Debug.LogWarning($"[Socks] no {(leg == 0 ? "left" : "right")} sock for {name}: {why}"); }
                        else { _job[leg] = job; _cut[leg] = System.Threading.Tasks.Task.Run(() => SockFit.Cut(job)); }
                    }
                    catch (Exception e) { Why = e.Message; Debug.LogWarning($"[Socks] couldn't cut a sock for {name}: {e}"); }
                }
            _count = worn.count; Worn = worn;
            for (int leg = 0; leg < 2; leg++) if (_smr[leg] != null && _smr[leg].gameObject.activeSelf != (leg < _count)) _smr[leg].gameObject.SetActive(leg < _count);
            // the picture
            if (_painting != null && _painting.IsCompleted)
            {
                var done = _painting; _lookKey = _paintingKey; _painting = null; _paintingKey = null;
                if (done.Status == System.Threading.Tasks.TaskStatus.RanToCompletion && done.Result != null)
                {
                    var old = _tex;
                    _tex = SockLook.Picture(done.Result);
                    if (_mat == null) _mat = Socks.Cloth(_tex); else _mat.SetTexture("_BaseMap", _tex);
                    if (old != null) Destroy(old);
                    foreach (var r in _smr) if (r != null) r.sharedMaterial = _mat;
                    PaintMs = _paintTook;
                }
            }
            var any = _fit[0] ?? _fit[1];
            if (_count > 0 && any != null && _painting == null && worn.Key != _lookKey)
            {
                _paintingKey = worn.Key;
                var lay = any.layout; string pattern = worn.pattern; Color main = SockLook.Parse(worn.main, Color.white), trim = SockLook.Parse(worn.trim, Color.gray);
                _painting = System.Threading.Tasks.Task.Run(() => { var clock = System.Diagnostics.Stopwatch.StartNew(); var px = SockLook.Pixels(pattern, main, trim, lay); _paintTook = (float)clock.Elapsed.TotalMilliseconds; return px; });
            }
            string tuck = _count + "|" + _way + "|" + (_fit[0] != null) + (_fit[1] != null);
            if (tuck != _tuckKey) { _tuckKey = tuck; Retuck(); }
            return heavy;
        }

        /// <summary>The socks I have are thrown away (they were cut for another way of wearing them): new ones follow.</summary>
        void Uncut()
        {
            for (int leg = 0; leg < 2; leg++)
            {
                if (_smr[leg] != null) Destroy(_smr[leg].gameObject);
                if (_fit[leg] != null && _fit[leg].mesh != null) Destroy(_fit[leg].mesh);
                _smr[leg] = null; _fit[leg] = null; _tried[leg] = false;
            }
        }

        void Dress(int leg)
        {
            var fit = _fit[leg]; var like = fit.like;
            var go = new GameObject("wedding sock " + (leg == 0 ? "L" : "R"));
            go.transform.SetParent(like.transform.parent, false);
            go.transform.localPosition = like.transform.localPosition; go.transform.localRotation = like.transform.localRotation; go.transform.localScale = like.transform.localScale;
            go.layer = gameObject.layer;
            go.AddComponent<SockPart>();
            var s = go.AddComponent<SkinnedMeshRenderer>();
            s.sharedMesh = fit.mesh; s.bones = fit.bones; s.rootBone = like.rootBone; s.localBounds = like.localBounds;
            s.updateWhenOffscreen = true; s.quality = SkinQuality.Bone4;
            s.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
            s.shadowCastingMode = like.shadowCastingMode; s.receiveShadows = like.receiveShadows;
            if (_mat != null) s.sharedMaterial = _mat; else s.enabled = false;      // (not seen until it is painted)
            _smr[leg] = s;
        }

        /// <summary>A sock is seen exactly when the leg it is on is seen (a hidden body has no socks floating where it was).
        /// And what was being worked out on another thread is put on the moment it is ready.</summary>
        void LateUpdate()
        {
            using var tookHere = Hitches.Took("worn things");
            if ((_cut[0] != null && _cut[0].IsCompleted) || (_cut[1] != null && _cut[1].IsCompleted) || (_painting != null && _painting.IsCompleted)) Wear(Worn, false);
            for (int leg = 0; leg < 2; leg++)
            {
                var s = _smr[leg]; var f = _fit[leg];
                if (s == null || f == null || f.like == null) continue;
                bool on = f.like.enabled && _mat != null;
                if (s.enabled != on) s.enabled = on;
                if (s.forceRenderingOff != f.like.forceRenderingOff) s.forceRenderingOff = f.like.forceRenderingOff;
            }
        }

        /// <summary>The wearer's own clothes back as they were made; then the trouser legs in again for each leg with a sock on.</summary>
        void Retuck()
        {
            foreach (var kv in _was)
            {
                if (kv.Key == null) continue;
                kv.Key.sharedMesh = kv.Value;
                // (a copy of the body with no head, made for the wearer's own eyes while a leg was tucked in: untucked by hand)
                foreach (Transform child in kv.Key.transform)
                {
                    var twin = child.GetComponent<SkinnedMeshRenderer>();
                    if (twin == null || _was.ContainsKey(twin) || !child.name.StartsWith("_headless_", StringComparison.Ordinal)) continue;
                    var m = twin.sharedMesh;
                    if (m != null && m.isReadable && kv.Value != null && m.vertexCount == kv.Value.vertexCount) m.vertices = kv.Value.vertices;
                }
            }
            foreach (var m in _made) if (m != null) Destroy(m);
            _made.Clear(); _was.Clear();
            if ((_way ?? SockFit.Way) != SockFit.Trousers.Tucked) return;
            var moves = new Dictionary<SkinnedMeshRenderer, List<SockFit.Tuck>>();
            for (int leg = 0; leg < _count && leg < 2; leg++)
            {
                if (_fit[leg] == null) continue;
                foreach (var t in _fit[leg].tucks)
                {
                    if (t.smr == null) continue;
                    if (!moves.TryGetValue(t.smr, out var list)) moves[t.smr] = list = new List<SockFit.Tuck>();
                    list.Add(t);
                }
            }
            foreach (var kv in moves)
            {
                var smr = kv.Key;
                var twins = new List<SkinnedMeshRenderer> { smr };
                foreach (Transform child in smr.transform) { var twin = child.GetComponent<SkinnedMeshRenderer>(); if (twin != null && child.name.StartsWith("_headless_", StringComparison.Ordinal)) twins.Add(twin); }
                int points = smr.sharedMesh != null ? smr.sharedMesh.vertexCount : -1;
                foreach (var one in twins)
                {
                    var orig = one.sharedMesh;
                    if (orig == null || !orig.isReadable || orig.vertexCount != points) continue;
                    var copy = Instantiate(orig); copy.name = orig.name + " (tucked)";
                    var vs = copy.vertices;
                    foreach (var t in kv.Value) for (int i = 0; i < t.index.Length; i++) if (t.index[i] >= 0 && t.index[i] < vs.Length) vs[t.index[i]] = t.to[i];
                    copy.vertices = vs;
                    _was[one] = orig; _made.Add(copy); one.sharedMesh = copy;
                }
            }
        }

        void OnDestroy()
        {
            _count = 0; _tuckKey = "";
            try { Retuck(); } catch (Exception) { }
            foreach (var s in _smr) if (s != null) Destroy(s.gameObject);
            foreach (var f in _fit) if (f != null && f.mesh != null) Destroy(f.mesh);
            if (_mat != null) Destroy(_mat);
            if (_tex != null) Destroy(_tex);
        }
    }

    /// <summary>The one sock somebody asks with, in their right hand until they are answered: limp cloth hanging from
    /// the fingers, in their own color (the one who says yes will wear it).</summary>
    public sealed class HeldSock : MonoBehaviour
    {
        AvatarBody _body; Transform _hand, _knuckle; GameObject _go; Material _mat; Texture2D _tex; Mesh _mesh; string _color;
        MeshRenderer _draws; System.Threading.Tasks.Task<Color32[]> _painting;
        public string Color => _color;
        public GameObject Thing => _go;

        static readonly SockFit.Layout Lay = new SockFit.Layout { total = 1.22f, toe = 0.12f, heelAt = 0.5f, heelLong = 0.1f, cuffFrom = 1.1f, around = 0.62f };

        public void Show(string color)
        {
            if (_go != null && color == _color) return;
            _color = color;
            if (_body == null) _body = GetComponent<AvatarBody>();
            var anim = _body != null ? _body.Animator : null;
            if (anim == null || anim.avatar == null || !anim.avatar.isHuman) return;
            _hand = anim.GetBoneTransform(HumanBodyBones.RightHand); _knuckle = anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            if (_hand == null) return;
            Transform knee = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg), ankle = anim.GetBoneTransform(HumanBodyBones.RightFoot);
            float shin = knee != null && ankle != null ? Vector3.Distance(knee.position, ankle.position) : 0.4f;
            var c = SockLook.Parse(color, UnityEngine.Color.white); var pale = UnityEngine.Color.Lerp(c, UnityEngine.Color.white, 0.55f);
            _painting = System.Threading.Tasks.Task.Run(() => SockLook.Pixels(SockLook.First, c, pale, Lay));      // (it is in the hand as soon as it is painted: LateUpdate)
            if (_go == null)
            {
                _go = new GameObject("the sock they ask with"); _go.layer = gameObject.layer;
                _go.transform.SetParent(transform, false);
                _go.AddComponent<SockPart>();
                _mesh = Limp();
                _go.AddComponent<MeshFilter>().sharedMesh = _mesh;
                _draws = _go.AddComponent<MeshRenderer>(); _draws.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
                _draws.enabled = false;
            }
            // (the mesh is made a shin long: sized to whoever holds it; lossyScale so a grown or shrunk body's sock grows with it)
            float world = Mathf.Max(0.02f, shin) / Mathf.Max(1e-4f, transform.lossyScale.y);
            _go.transform.localScale = Vector3.one * world;
        }

        /// <summary>It hangs from the hand, straight down whichever way the hand is turned, swinging a little as they move.</summary>
        void LateUpdate()
        {
            using var tookHere = Hitches.Took("worn things");
            if (_painting != null && _painting.IsCompleted)
            {
                var done = _painting; _painting = null;
                if (done.Status == System.Threading.Tasks.TaskStatus.RanToCompletion && done.Result != null && _draws != null)
                {
                    var old = _tex;
                    _tex = SockLook.Picture(done.Result);
                    if (_mat == null) { _mat = Socks.Cloth(_tex); _mat.SetFloat("_Cull", 0f); } else _mat.SetTexture("_BaseMap", _tex);
                    if (old != null) Destroy(old);
                    _draws.sharedMaterial = _mat; _draws.enabled = true;
                }
            }
            if (_go == null || _hand == null) return;
            Vector3 at = _knuckle != null ? Vector3.Lerp(_hand.position, _knuckle.position, 0.75f) : _hand.position;
            var fwd = transform.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            _go.transform.position = at;
            _go.transform.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up) * Quaternion.Euler(Mathf.Sin(Time.time * 2.1f) * 4f, 0f, Mathf.Sin(Time.time * 1.7f + 1f) * 3f);
        }

        /// <summary>A sock with nobody in it, hanging by its cuff: a flat tube a shin long that turns forward into the
        /// foot. One unit is a shin.</summary>
        static Mesh Limp()
        {
            const int round = 16, rings = 30;
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
            const float leg = 0.62f, foot = 0.42f, turn = 0.1f, wide = 0.115f, flat = 0.03f;
            float total = leg + turn * Mathf.PI * 0.5f + foot;
            for (int i = 0; i <= rings; i++)
            {
                float s = i / (float)rings * total;      // from the cuff down
                Vector3 mid, along, side = Vector3.right, outw;
                if (s < leg) { mid = new Vector3(0, -s, 0); along = Vector3.down; outw = Vector3.forward; }
                else if (s < leg + turn * Mathf.PI * 0.5f)
                {
                    float a = (s - leg) / turn;
                    mid = new Vector3(0, -leg - Mathf.Sin(a) * turn, turn - Mathf.Cos(a) * turn); along = new Vector3(0, -Mathf.Cos(a), Mathf.Sin(a)); outw = new Vector3(0, Mathf.Sin(a), Mathf.Cos(a));
                }
                else { float f = s - leg - turn * Mathf.PI * 0.5f; mid = new Vector3(0, -leg - turn, turn + f); along = Vector3.forward; outw = Vector3.up; }
                float left = total - s, taper = left < 0.09f ? Mathf.Sqrt(Mathf.Clamp01(left / 0.09f)) : 1f;
                float open = s < 0.03f ? 1.15f : 1f;
                for (int k = 0; k <= round; k++)
                {
                    float th = k / (float)round * Mathf.PI * 2f;
                    Vector3 off = side * (Mathf.Sin(th) * wide * 0.5f * taper) + outw * (Mathf.Cos(th) * flat * 0.5f * taper * open);
                    vs.Add(mid + off); ns.Add((side * Mathf.Sin(th) * flat + outw * Mathf.Cos(th) * wide).normalized);
                    uv.Add(new Vector2(k / (float)round + 0.5f, 1f - s / total));
                }
            }
            for (int i = 0; i < rings; i++)
                for (int k = 0; k < round; k++)
                {
                    int a = i * (round + 1) + k, b = a + 1, c = a + round + 1, d = c + 1;
                    tr.Add(a); tr.Add(c); tr.Add(b); tr.Add(b); tr.Add(c); tr.Add(d);
                }
            var m = new Mesh { name = "a sock held out" };
            m.SetVertices(vs); m.SetNormals(ns); m.SetUVs(0, uv); m.SetTriangles(tr, 0); m.RecalculateBounds();
            return m;
        }

        void OnDestroy()
        {
            if (_go != null) Destroy(_go);
            if (_mesh != null) Destroy(_mesh);
            if (_mat != null) Destroy(_mat);
            if (_tex != null) Destroy(_tex);
        }
    }
}
