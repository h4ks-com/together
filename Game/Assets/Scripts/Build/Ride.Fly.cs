using System.Collections.Generic;
using Together.Moving;
using Together.Player;
using Together.World;
using UnityEngine;

namespace Together.Build
{
    /// <summary>The flying bicycle (the Swallow): cloth wings on brass ribs that beat with its pedals, a fan of a tail, two
    /// chains, gears, and a gauge whose needle shows the height. The wings and tail are modelled shut (rides.py, fan());
    /// here every point of them is read back as how far round, how far out and how far off the fan it is, and the fan is
    /// opened, beaten and bent from that. Everyone's game does this from where the bicycle is and how it moves.</summary>
    public partial class Ride
    {
        /// <summary>How far its wheels are over what is below (ground, roof or water).</summary>
        public float Gap { get; private set; }
        public bool InAir { get; private set; }
        /// <summary>0 folded, 1 spread.</summary>
        public float WingsOut { get; private set; }
        public float NeedleAt { get; private set; }

        float _vy, _beat, _effort, _flapWas, _vyWas;
        Ease01 _spread; Spring _flare, _press;      // (its wings held up and cupped to set down; how hard the air pushes them up)
        bool _pedalling;
        Fan _wingL, _wingR, _tail;
        Links _chain, _chain2;
        AudioSource _wind, _wings;
        static AudioClip _flap;

        static readonly RaycastHit[] _below = new RaycastHit[32];
        /// <summary>What is under this spot, however far down: ground, a roof, water.</summary>
        public float Under(Vector3 at)
        {
            int n = Physics.RaycastNonAlloc(at + Vector3.up * 0.7f, Vector3.down, _below, Together.Fly.Heights.Look, ~0, QueryTriggerInteraction.Ignore);
            float y = float.MinValue;
            for (int i = 0; i < n; i++) if (_below[i].point.y > y && !Ignored(_below[i].collider)) y = _below[i].point.y;
            var p = at; if (y > float.MinValue && p.y - y > 3.5f) p.y = y + 1f;
            if (Water.Over(p, out float s, out _) && s > y && s < at.y + 0.7f) y = s;
            return y > float.MinValue ? y : Together.Fly.Heights.Land(at);
        }

        void SetFly()
        {
            if (!kind.fly) return;
            Vector3 f = _fwd, r = _right, u = Vector3.up;
            float a = 35f * Mathf.Deg2Rad, b = 22f * Mathf.Deg2Rad, c = 6f * Mathf.Deg2Rad;
            foreach (float q in new[] { -1f, 1f })
            {
                var fan = Make(q < 0 ? "wing_l" : "wing_r", new[] { 0.95f, 1.1f, 1.3f, 1.5f, 1.75f }, -78f, 22f,
                    -f * Mathf.Cos(a) + u * Mathf.Sin(a), -f * Mathf.Sin(a) - u * Mathf.Cos(a), r * q, r * q, f, u);
                if (q < 0) _wingL = fan; else _wingR = fan;
            }
            _tail = Make("tail", new[] { 0.82f, 0.68f, 0.56f, 0.68f, 0.82f }, -40f, 40f,
                -f * Mathf.Cos(b) + u * Mathf.Sin(b), -r, f * Mathf.Sin(b) + u * Mathf.Cos(b), -f * Mathf.Cos(c) + u * Mathf.Sin(c), -r, f * Mathf.Sin(c) + u * Mathf.Cos(c));
            _chain = Chain("chain", 0.082f, 0.034f); _chain2 = Chain("chain2", 0.07f, 0.05f);
        }

        Fan Make(string piece, float[] lens, float a0, float a1, Vector3 d, Vector3 s, Vector3 n, Vector3 od, Vector3 os, Vector3 on)
        {
            if (!_pieces.TryGetValue(piece, out var p)) { Debug.LogWarning("[Ride] no " + piece); return null; }
            return new Fan(p, lens, a0, a1, d, s, n, od, os, on);
        }

        Links Chain(string piece, float ra, float rb) =>
            _pieces.TryGetValue(piece, out var p) && _marks.TryGetValue(piece + "_a", out var a) && _marks.TryGetValue(piece + "_b", out var b) ? new Links(p, a, b, _fwd, ra, rb) : null;

        /// <summary>Before it is put in its place: is it up in the air, and do its pedals turn?</summary>
        void FlyFirst(Vector3 at, float vy, bool mine, bool wheeled, float dt)
        {
            Gap = Mathf.Max(0, at.y - Under(at));
            _vy = Mathf.Lerp(_vy, vy, 1f - Mathf.Exp(-6f * dt));
            bool up = mine && Me != null ? Me.Flying : Gap > (InAir ? 0.12f : 0.4f);
            if (wheeled) up = false;
            InAir = up;
            WingsOut = _spread.To(up ? 1f : 0f, up ? 0.8f : 1.2f, dt);
            _pedalling = up && (mine && Me != null ? Me.FlyPedalling : _vy > -0.45f);
            _effort = Mathf.Lerp(_effort, _pedalling ? 1f + Mathf.Clamp(_vy, 0, 3f) * 0.15f : 0f, 1f - Mathf.Exp(-5f * dt));
            _beat = Mathf.Lerp(_beat, _pedalling ? 1f : 0.06f, 1f - Mathf.Exp(-3.5f * dt));
            if (up) _crank += _effort * 1.15f * 360f * dt;
            float pull = Mathf.Clamp((_vy - _vyWas) / dt, -8f, 8f) + (1f / Mathf.Max(0.6f, Mathf.Cos(_roll * Mathf.Deg2Rad)) - 1f) * 9.81f; _vyWas = _vy;
            _press.To(up ? pull : 0, 1.6f, 0.6f, dt);
            _flare.To(up ? Mathf.InverseLerp(2.6f, 0.5f, Gap) * Mathf.InverseLerp(-0.25f, -0.9f, _vy) : 0, 1.1f, 0.8f, dt);
        }

        /// <summary>After it is in its place: wings, tail and chains.</summary>
        void FlyPieces(bool wheeled)
        {
            float ph = _crank * Mathf.Deg2Rad, open = WingsOut;
            float flap = Mathf.Lerp(9f, 14f, 1f - _beat) + 27f * _beat * Mathf.Sin(ph) + Mathf.Clamp(_press.x * 0.8f, -4f, 6f) + _flare.x * 9f;
            float bend = 0.26f * _beat * Mathf.Cos(ph) - 0.05f - Mathf.Clamp(_press.x * 0.012f, -0.05f, 0.09f);      // (pulled up or round a bend, the tips go up)
            float late = Mathf.Clamp(_lean.v * 0.07f, -7f, 7f);      // (going over into a bend, each wing comes a moment after the frame)
            var cam = Camera.main;
            float far = cam != null ? (cam.transform.position - transform.position).sqrMagnitude : 0;
            if (far < 180f * 180f)
            {
                var wl = Quaternion.AngleAxis(-(flap + late), _fwd); var wr = Quaternion.AngleAxis(flap - late, _fwd);
                _wingL?.Pose(open, wl, bend - late * 0.008f, 0.09f + _flare.x * 0.05f); _wingR?.Pose(open, wr, bend + late * 0.008f, 0.09f + _flare.x * 0.05f);
                _tail?.Pose(open, Quaternion.AngleAxis(-_steer * 0.9f, _fwd) * Quaternion.AngleAxis(Springs.Soft(_vy * 5f, 14f) - _flare.x * 12f, _right), 0, 0.03f);
            }
            if (far < 16f * 16f) { _chain?.Run(_crank); _chain2?.Run(_crank); }
            // a beat is heard on every stroke down, and the air going by
            if (InAir && _beat > 0.4f && _flapWas < 0 && Mathf.Cos(ph) >= 0 == false) Flap();
            _flapWas = Mathf.Cos(ph) >= 0 ? -1 : 1;
            if (Net.NetGame.Headless || Application.isBatchMode) return;
            if (InAir && _wind == null) _wind = Air(Fly.Balloon.Hiss(0.5f), true, 2f, 30f);
            if (_wind == null) return;
            _wind.volume = Mathf.MoveTowards(_wind.volume, InAir ? Mathf.Clamp01(Mathf.Abs(_speed) / 10f) * 0.16f : 0f, Time.deltaTime * 0.3f);
            if (_wind.volume > 0 && !_wind.isPlaying) _wind.Play(); else if (_wind.volume <= 0 && _wind.isPlaying) _wind.Stop();
        }

        AudioSource Air(AudioClip clip, bool loop, float near, float far)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = clip; s.loop = loop; s.spatialBlend = 1f; s.minDistance = near; s.maxDistance = far; s.rolloffMode = AudioRolloffMode.Linear; s.dopplerLevel = 0; s.volume = loop ? 0 : 1; s.playOnAwake = false;
            return s;
        }

        void Flap()
        {
            if (Net.NetGame.Headless || Application.isBatchMode) return;
            if (_wings == null) _wings = Air(null, false, 2.5f, 45f);
            if (_flap == null)
            {      // a soft push of cloth against air, with the creak of its ribs under it
                const int rate = 22050; int n = rate * 45 / 100; var d = new float[n]; var rng = new System.Random(9); float lp = 0, lp2 = 0;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)n, w = (float)rng.NextDouble() * 2 - 1, e = Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.55f)); e *= e;
                    lp += (w - lp) * Mathf.Lerp(0.16f, 0.05f, t); lp2 += (lp - lp2) * 0.3f;
                    d[i] = lp2 * e * 2.2f + Mathf.Sin(2 * Mathf.PI * (70f - 25f * t) * i / rate) * e * 0.12f;
                }
                _flap = Clip("wingbeat", d, rate);
            }
            _wings.pitch = Random.Range(0.92f, 1.08f);
            _wings.PlayOneShot(_flap, 0.5f);
        }

        void FlyPark()
        {
            InAir = false; WingsOut = 0; _spread.Set(0); _flare.Set(0); _press.Set(0); _vyWas = 0; _vy = _effort = 0; _beat = 0.06f; Gap = 0; NeedleAt = 0;
            _wingL?.Shut(); _wingR?.Shut(); _tail?.Shut();
            if (_wind != null) _wind.Stop();
        }

        /// <summary>The needle on the gauge: a tick for every ten metres.</summary>
        Quaternion Needle(float dt)
        {
            NeedleAt = Mathf.Lerp(NeedleAt, Mathf.Clamp(Gap, 0, 104f) + (InAir ? Mathf.Sin(Time.time * 1.7f) * 0.25f : 0), 1f - Mathf.Exp(-5f * dt));
            return _marks.TryGetValue("dial", out var d) && _marks.TryGetValue("dial_out", out var o) ? Quaternion.AngleAxis(NeedleAt * 2.7f, (o - d).normalized) : Quaternion.identity;
        }

        /// <summary>For checking: how wide from tip to tip, and whether any point of the wings is out of place.</summary>
        public string WingReport()
        {
            if (_wingL == null || _wingR == null || _tail == null || _chain == null || _chain2 == null) return "MISSING a wing, the tail or a chain";
            Bounds l = _wingL.Box(), r = _wingR.Box(), t = _tail.Box();
            var all = l; all.Encapsulate(r);
            return $"span {Vector3.Scale(all.size, Abs(_right)).magnitude:0.00} m, up {all.max.y:0.00}, low {all.min.y:0.00}, along {Vector3.Scale(all.size, Abs(_fwd)).magnitude:0.00}; tail {Vector3.Scale(t.size, Abs(_right)).magnitude:0.00} wide; worst point off its fan {Mathf.Max(_wingL.Worst, _wingR.Worst, _tail.Worst) * 1000:0.0} mm, worst link {Mathf.Max(_chain.Worst, _chain2.Worst) * 1000:0.0} mm, out {WingsOut:0.0}, beat {_beat:0.0}, needle {NeedleAt:0.0}, gap {Gap:0.0}";
        }
        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        /// <summary>A fan of ribs with cloth between. (FAN_STEP and FAN_GAP in rides.py.)</summary>
        class Fan
        {
            const float Step = 3f * Mathf.Deg2Rad, Lift = 0.02f, Pleat = 0.02f;
            struct Pt { public bool rib; public float u, r, q, n; }
            readonly MeshFilter _f; readonly Mesh _shut; readonly Mesh _mesh;
            readonly Vector3[] _v; readonly Pt[] _p; readonly Matrix4x4 _in;
            readonly Vector3 _root; readonly Quaternion _qs, _qo; readonly float _sgn, _a0, _a1, _mid, _long;
            bool _open;
            public float Worst;

            public Fan(Piece piece, float[] lens, float a0, float a1, Vector3 d, Vector3 s, Vector3 n, Vector3 od, Vector3 os, Vector3 on)
            {
                _f = piece.t.GetComponent<MeshFilter>(); _shut = _f.sharedMesh; _root = piece.at;
                _a0 = a0 * Mathf.Deg2Rad; _a1 = a1 * Mathf.Deg2Rad; _mid = (lens.Length - 1) / 2f; _long = Mathf.Max(lens);
                _qs = Quaternion.LookRotation(d, n); _qo = Quaternion.LookRotation(od, on);
                _sgn = Mathf.Sign(Vector3.Dot(Vector3.Cross(n, d), s));
                if (Mathf.Sign(Vector3.Dot(Vector3.Cross(on, od), os)) != _sgn) Debug.LogWarning("[Ride] a fan that opens inside out");
                var to = Matrix4x4.TRS(piece.at, piece.rot, piece.t.lossyScale); _in = to.inverse;
                _mesh = Object.Instantiate(_shut); _mesh.name = _shut.name + " open"; _mesh.MarkDynamic();
                _v = _shut.vertices; _p = new Pt[_v.Length];
                var metal = new bool[_v.Length];
                var mats = piece.t.GetComponent<MeshRenderer>().sharedMaterials;
                for (int i = 0; i < _shut.subMeshCount; i++) if (i < mats.Length && mats[i] != null && mats[i].name.Contains("metal")) foreach (int v in _shut.GetIndices(i)) metal[v] = true;
                for (int i = 0; i < _v.Length; i++)
                {
                    var w = to.MultiplyPoint3x4(_v[i]) - _root;
                    float x = Vector3.Dot(w, d), y = Vector3.Dot(w, s), z = Vector3.Dot(w, n);
                    Pt p;
                    if (metal[i])
                    {
                        float k = 0, a = 0, least = float.MaxValue;      // the rib it lies nearest to, by how far round and how far off
                        for (int j = 0; j < lens.Length; j++)
                        {
                            float b = (j - _mid) * Step, q = -x * Mathf.Sin(b) + y * Mathf.Cos(b), h = z - (j - _mid) * Lift, e = q * q + h * h;
                            if (e < least) { least = e; k = j; a = b; }
                        }
                        p = new Pt { rib = true, u = k, r = x * Mathf.Cos(a) + y * Mathf.Sin(a), q = -x * Mathf.Sin(a) + y * Mathf.Cos(a), n = z - (k - _mid) * Lift };
                        Worst = Mathf.Max(Worst, Mathf.Abs(p.q) - 0.014f, Mathf.Abs(p.n) - 0.014f);
                    }
                    else
                    {
                        float u = Mathf.Clamp(Mathf.Atan2(y, x) / Step + _mid, 0, lens.Length - 1), r = Mathf.Sqrt(x * x + y * y);
                        p = new Pt { u = u, r = r, n = z - (u - _mid) * Lift - Puff(u) * Pleat * r / _long };
                        Worst = Mathf.Max(Worst, Mathf.Abs(p.n) - 0.004f);
                    }
                    _p[i] = p;
                }
            }

            float Puff(float u) { int i = Mathf.Min((int)u, Mathf.RoundToInt(_mid * 2) - 1); return (i % 2 == 1 ? 1f : -1f) * Mathf.Sin(Mathf.PI * (u - i)); }

            public void Shut() { if (_open) { _f.sharedMesh = _shut; _open = false; } }
            public Bounds Box()
            {
                var v = _open ? _mesh.vertices : _shut.vertices; var m = _in.inverse; var b = new Bounds(m.MultiplyPoint3x4(v[0]), Vector3.zero);
                foreach (var x in v) b.Encapsulate(m.MultiplyPoint3x4(x));
                return b;
            }

            /// <summary>open: 0 shut to 1 spread; turn: what moves it once spread (a beat, a tilt); bend: how far its tips lag; sag: how full the cloth stands.</summary>
            public void Pose(float open, Quaternion turn, float bend, float sag)
            {
                if (open < 0.001f) { Shut(); return; }
                var q = Quaternion.Slerp(_qs, turn * _qo, open);
                Vector3 d = q * Vector3.forward, n = q * Vector3.up, s = Vector3.Cross(n, d) * _sgn;
                float lift = Mathf.Lerp(Lift, 0.004f, open), pleat = Pleat * (1f - open), full = sag * open; bend *= open;
                float last = _mid * 2f;
                for (int i = 0; i < _p.Length; i++)
                {
                    var p = _p[i];
                    float a = Mathf.Lerp((p.u - _mid) * Step, Mathf.Lerp(_a0, _a1, p.u / last), open), c = Mathf.Cos(a), e = Mathf.Sin(a), o = p.r / _long;
                    float z = p.n + (p.u - _mid) * lift - bend * o * o;
                    float x = p.r * c, y = p.r * e;
                    if (p.rib) { x -= p.q * e; y += p.q * c; }
                    else { float w = Puff(p.u); z += w * pleat * o + Mathf.Abs(w) * full * o; }
                    _v[i] = _in.MultiplyPoint3x4(_root + d * x + s * y + n * z);
                }
                _mesh.vertices = _v; _mesh.RecalculateNormals(); _mesh.RecalculateBounds();
                if (!_open) { _f.sharedMesh = _mesh; _open = true; }
            }
        }

        /// <summary>A chain whose links go round with the pedals.</summary>
        class Links
        {
            readonly MeshFilter _f; readonly Mesh _mesh; readonly Vector3[] _v, _o; readonly float[] _s; readonly Matrix4x4 _in;
            readonly Vector2 _a, _b; readonly float _ra, _rb, _a0, _off, _run, _arcA, _arcB, _total; readonly Vector3 _mid, _fw; float _was;
            public float Worst;

            public Links(Piece piece, Vector3 a, Vector3 b, Vector3 fwd, float ra, float rb)
            {
                _f = piece.t.GetComponent<MeshFilter>(); _mid = a; _fw = fwd; _ra = ra; _rb = rb;
                _a = Vector2.zero; _b = new Vector2(Vector3.Dot(b - a, fwd), b.y - a.y);
                float l = _b.magnitude; _a0 = Mathf.Atan2(_b.y, _b.x); _off = Mathf.Acos((ra - rb) / l); _run = Mathf.Sqrt(l * l - (ra - rb) * (ra - rb));
                _arcB = 2 * _off; _arcA = 2 * Mathf.PI - 2 * _off; _total = 2 * _run + _arcA * ra + _arcB * rb;
                int count = Mathf.RoundToInt(_total / 0.0254f) * 2;
                var to = Matrix4x4.TRS(piece.at, piece.rot, piece.t.lossyScale); _in = to.inverse;
                var shut = _f.sharedMesh; _mesh = Object.Instantiate(shut); _mesh.MarkDynamic(); _v = shut.vertices; _s = new float[_v.Length]; _o = new Vector3[_v.Length];
                var dark = new bool[_v.Length]; var mats = piece.t.GetComponent<MeshRenderer>().sharedMaterials;
                for (int i = 0; i < shut.subMeshCount; i++) if (i < mats.Length && mats[i] != null && mats[i].name.Contains("dark")) foreach (int v in shut.GetIndices(i)) dark[v] = true;
                var at = new Vector2[count]; var dir = new float[count];
                for (int i = 0; i < count; i++) at[i] = On(_total * i / count, out dir[i]);
                var side = Vector3.Cross(Vector3.up, fwd);
                for (int i = 0; i < _v.Length; i++)
                {
                    var w = to.MultiplyPoint3x4(_v[i]) - a; var p = new Vector2(Vector3.Dot(w, fwd), w.y); int best = 0; float near = float.MaxValue;
                    for (int j = dark[i] ? 1 : 0; j < count; j += 2) { float e = (at[j] - p).sqrMagnitude; if (e < near) { near = e; best = j; } }
                    var r = p - at[best]; float c = Mathf.Cos(dir[best]), z = Mathf.Sin(dir[best]);
                    _s[i] = _total * best / count; _o[i] = new Vector3(r.x * c + r.y * z, -r.x * z + r.y * c, Vector3.Dot(w, side));
                    Worst = Mathf.Max(Worst, Mathf.Abs(_o[i].x) - 0.0078f, Mathf.Abs(_o[i].y) - 0.0036f);
                }
                _side = side;
            }
            readonly Vector3 _side;

            Vector2 On(float s, out float h)
            {
                s = Mathf.Repeat(s, _total);
                if (s < _arcA * _ra) { h = _a0 + _off + s / _ra; var p = _a + At(h) * _ra; h += Mathf.PI / 2; return p; }
                s -= _arcA * _ra; float h1 = _a0 - _off;
                if (s < _run) return Along(_a + At(h1) * _ra, _b + At(h1) * _rb, s / _run, out h);
                s -= _run;
                if (s < _arcB * _rb) { h = h1 + s / _rb; var p = _b + At(h) * _rb; h += Mathf.PI / 2; return p; }
                s -= _arcB * _rb; h1 = _a0 + _off;
                return Along(_b + At(h1) * _rb, _a + At(h1) * _ra, s / _run, out h);
            }
            static Vector2 At(float h) => new Vector2(Mathf.Cos(h), Mathf.Sin(h));
            static Vector2 Along(Vector2 p, Vector2 e, float k, out float h) { h = Mathf.Atan2(e.y - p.y, e.x - p.x); return Vector2.Lerp(p, e, k); }

            public void Run(float crank)
            {
                if (Mathf.Abs(crank - _was) < 0.01f) return;
                _was = crank;
                float go = -(crank * Mathf.Deg2Rad * _ra) % _total;
                for (int i = 0; i < _v.Length; i++)
                {
                    var p = On(_s[i] + go, out float h); float c = Mathf.Cos(h), z = Mathf.Sin(h); var o = _o[i];
                    _v[i] = _in.MultiplyPoint3x4(_mid + _fw * (p.x + o.x * c - o.y * z) + Vector3.up * (p.y + o.x * z + o.y * c) + _side * o.z);
                }
                _mesh.vertices = _v; _mesh.RecalculateNormals();
                if (_f.sharedMesh != _mesh) _f.sharedMesh = _mesh;
            }
        }
    }
}
