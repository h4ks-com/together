using System;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Games
{
    /// <summary>
    /// A laser light machine that stands on the floor or a shelf. While it's on, thin hot lines of light leave its
    /// aperture and land as crisp spots wherever they hit (walls, ceiling, furniture, people). The patterns are: fans of
    /// beams sweeping, a spinning tunnel, a rippling wave, scanning beams, dots and lines crawling over the walls, a
    /// rotating field of tiny stars, and outlines (hearts, stars, a word typed in, and more) drawn on whatever's in front
    /// of it. "Show" runs through them all in turn. The beams are faint in clear air and blaze in a smoke machine's
    /// haze. Colours are classic laser red, green and blue, or white, pastel, rainbow or one colour. The host switches it
    /// and sets it up (E, or the phone's Smart home app); every game draws the same show itself.
    /// </summary>
    public class LaserMachine : MonoBehaviour, IUsable
    {
        public class Settings
        {
            public bool on;
            public string pattern = "show";      // see Patterns
            public string shape = "heart";       // see Shapes (for the "shape" pattern)
            public string text = "PARTY";        // for the "text" shape
            public string mode = "rgb";          // rgb, white, pastel, rainbow, colour
            public string colour = "#7CFFB2";
            public float speed = 0.5f;           // 0 slow .. 1 fast

            public JObject ToJson() => new JObject { ["on"] = on, ["pattern"] = pattern, ["shape"] = shape, ["text"] = text, ["mode"] = mode, ["colour"] = colour, ["speed"] = speed };

            public static Settings From(JToken t)
            {
                var s = new Settings();
                if (t is JObject o) s.Patch(o);
                return s;
            }

            public void Patch(JObject o)
            {
                if (o["on"] != null) on = (bool)o["on"];
                var p = (string)o["pattern"];
                if (p != null && Array.IndexOf(Patterns, p) >= 0) pattern = p;
                var sh = (string)o["shape"];
                if (sh != null && Array.IndexOf(Shapes, sh) >= 0) shape = sh;
                if (o["text"] != null) text = CleanText((string)o["text"]);
                var m = (string)o["mode"];
                if (m == "rgb" || m == "white" || m == "pastel" || m == "rainbow" || m == "colour") mode = m;
                var c = (string)o["colour"];
                if (c != null && c.Length <= 9 && ColorUtility.TryParseHtmlString(c.StartsWith("#") ? c : "#" + c, out _)) colour = c.StartsWith("#") ? c : "#" + c;
                if (o["speed"] != null) speed = Mathf.Clamp01((float)o["speed"]);
            }
        }

        public static readonly string[] Patterns = { "show", "fan", "tunnel", "wave", "scan", "dots", "stars", "shape" };
        public static readonly string[] Shapes = { "heart", "star", "circle", "smiley", "butterfly", "flower", "note", "text" };

        /// <summary>What a typed word can hold: letters, digits, spaces and a little punctuation, up to 14.</summary>
        public static string CleanText(string s)
        {
            if (s == null) return "";
            var sb = new StringBuilder();
            foreach (var ch in s.ToUpperInvariant())
                if (Font.ContainsKey(ch) && sb.Length < 14) sb.Append(ch);
            return sb.ToString().Trim();
        }

        public static readonly List<LaserMachine> All = new List<LaserMachine>();
        public static readonly Dictionary<string, Settings> States = new Dictionary<string, Settings>();

        // the aperture's middle, as parts of the model's box (across, up, back to front), from its "aperture" mark;
        // the projector is tipped up 12 degrees in its yoke
        static readonly Vector3 ApertureMark = new Vector3(0.5f, 0.781f, 0.972f);
        const float Tilt = 12f;

        Placed _placed;
        Bounds _local;
        float _show;
        public string Key => _placed != null ? _placed.key : null;
        public Settings S
        {
            get
            {
                var k = Key ?? "";
                if (!States.TryGetValue(k, out var s)) States[k] = s = new Settings();
                return s;
            }
        }
        public bool On => S.on;

        void Awake()
        {
            _placed = GetComponent<Placed>();
            All.Add(this);
            _local = Tool.LocalBounds(transform);
            var rng = new System.Random(7);
            for (int i = 0; i < StarCount; i++)
            {
                // a wide cone of fixed directions, thicker toward the middle
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = Mathf.Sqrt((float)rng.NextDouble()) * 1.25f;
                _stars[i] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, (float)rng.NextDouble());
            }
        }

        void OnDestroy()
        {
            All.Remove(this);
            if (_lineMesh != null) Destroy(_lineMesh);
            if (_spotMesh != null) Destroy(_spotMesh);
        }

        public Vector3 Aperture => transform.TransformPoint(new Vector3(Mathf.Lerp(_local.min.x, _local.max.x, ApertureMark.x), Mathf.Lerp(_local.min.y, _local.max.y, ApertureMark.y), Mathf.Lerp(_local.min.z, _local.max.z, ApertureMark.z)));
        Vector3 Forward => transform.TransformDirection(new Vector3(0, Mathf.Sin(Tilt * Mathf.Deg2Rad), Mathf.Cos(Tilt * Mathf.Deg2Rad)));
        Vector3 Up => transform.TransformDirection(new Vector3(0, Mathf.Cos(Tilt * Mathf.Deg2Rad), -Mathf.Sin(Tilt * Mathf.Deg2Rad)));

        // ------------------------------------------------------------------ switching it and setting it up (the host)

        static bool IAmHost
        {
            get { var net = NetGame.Instance; return net == null || !net.InRoom || net.IsHost; }
        }

        public void Use(FirstPersonController by)
        {
            if (!IAmHost) { GamesHub.Hint("Only the host can switch the laser machine", 2.5f); return; }
            Change(Key, new JObject { ["on"] = !On });
        }

        public static bool Change(string key, JObject patch)
        {
            if (!IAmHost || string.IsNullOrEmpty(key)) return false;
            if (!States.TryGetValue(key, out var s)) States[key] = s = new Settings();
            s.Patch(patch);
            var net = NetGame.Instance;
            if (net != null && net.InRoom) net.SendEnvelope(NetGame.Everyone, "laser", new JObject { ["k"] = key, ["s"] = s.ToJson() }.ToString(Newtonsoft.Json.Formatting.None));
            GamesHub.SaveSoon();
            Together.Phone.PhoneHub.Instance?.Changed();
            Debug.Log($"[Games] laser machine {key}: {s.ToJson().ToString(Newtonsoft.Json.Formatting.None)}");
            return true;
        }

        public static void Heard(string key, JToken settings)
        {
            States[key] = Settings.From(settings);
            Together.Phone.PhoneHub.Instance?.Changed();
        }

        /// <summary>The colour of the laser light round this point's room (for fog to catch).</summary>
        public static Color GlowAt(Vector3 p)
        {
            var room = HousePlan.At(p);
            var c = Color.black;
            if (room == null) return c;
            foreach (var m in All)
                if (m != null && m._show > 0.01f && HousePlan.At(m.transform.position) == room) c += m._avg * (0.45f * m._show);
            return c;
        }

        // ------------------------------------------------------------------ the show

        const int StarCount = 340;
        readonly Vector3[] _stars = new Vector3[StarCount];
        Mesh _lineMesh, _spotMesh;
        static Material _lineMat, _spotMat;
        Color _avg = Color.white;
        float _clock;

        readonly List<Vector3> _lv = new List<Vector3>(), _sv = new List<Vector3>();
        readonly List<Color> _lc = new List<Color>(), _sc = new List<Color>();
        readonly List<Vector2> _luv = new List<Vector2>(), _suv = new List<Vector2>(), _sshape = new List<Vector2>();
        readonly List<int> _li = new List<int>(), _si = new List<int>();
        Vector3 _eye, _from, _fwd, _right, _up;
        float _haze, _t;
        Settings _s;
        Color _sum; int _sumN;

        void Update()
        {
            using var tookHere = Hitches.Took("games");
            var s = S;
            _show = Mathf.MoveTowards(_show, s.on ? 1f : 0f, Time.deltaTime * 3f);
            _clock += Time.deltaTime * Mathf.Lerp(0.3f, 2f, s.speed);
            if (NetGame.Headless || _show <= 0.001f) return;
            var cam = Camera.main;
            if (cam == null) return;
            if (!Materials()) return;
            _eye = cam.transform.position;
            if ((_eye - transform.position).sqrMagnitude > 40f * 40f) return;
            _s = s; _t = _clock;
            _from = Aperture; _fwd = Forward; _up = Up; _right = Vector3.Cross(_up, _fwd).normalized;
            _haze = SmokeMachine.HazeAt(_from);
            _lv.Clear(); _lc.Clear(); _luv.Clear(); _li.Clear();
            _sv.Clear(); _sc.Clear(); _suv.Clear(); _sshape.Clear(); _si.Clear();
            _sum = Color.black; _sumN = 0;

            string pattern = s.pattern, shape = s.shape;
            if (pattern == "show")
            {
                // a show: each look for nine seconds, in turn
                string[] seq = { "fan", "tunnel", "shape:heart", "wave", "scan", "shape:star", "dots", "stars", "shape:text", "fan", "shape:smiley", "tunnel", "shape:butterfly" };
                var pick = seq[(int)(Time.time / 9f) % seq.Length];
                if (pick.StartsWith("shape:")) { pattern = "shape"; shape = pick.Substring(6); if (shape == "text" && string.IsNullOrEmpty(s.text)) shape = "flower"; }
                else pattern = pick;
            }
            switch (pattern)
            {
                case "fan": Fan(); break;
                case "tunnel": Tunnel(); break;
                case "wave": Wave(); break;
                case "scan": Scan(); break;
                case "dots": Dots(); break;
                case "stars": Stars(); break;
                default: Outline(shape); break;
            }
            if (_sumN > 0) _avg = _sum / _sumN;
            Render();
        }

        bool Materials()
        {
            if (_lineMat != null) return true;
            var sh = Resources.Load<Shader>("Shaders/DiscoLight") ?? Shader.Find("Together/DiscoLight");
            if (sh == null) { Debug.LogWarning("[Games] the laser shader isn't in the build"); return false; }
            _lineMat = new Material(sh) { name = "Laser lines" }; _lineMat.SetFloat("_Kind", 3);
            _spotMat = new Material(sh) { name = "Laser spots" }; _spotMat.SetFloat("_Kind", 0);
            return true;
        }

        // ---- colours

        static readonly Color[] Rgb =
        {
            new Color(1f, 0.06f, 0.1f), new Color(0.1f, 1f, 0.22f), new Color(0.18f, 0.32f, 1f),
            new Color(1f, 0.82f, 0.08f), new Color(0.08f, 0.95f, 1f), new Color(1f, 0.12f, 0.85f),
        };

        /// <summary>Beam i of n's colour. Laser colours: the whole look in one colour, or alternate beams in two, changing
        /// every few seconds (mostly red, green and blue, now and then yellow, cyan or magenta).</summary>
        Color ColourOf(int i, int n)
        {
            var s = _s;
            switch (s.mode)
            {
                case "white": return new Color(1f, 0.97f, 0.95f);
                case "pastel": return Color.HSVToRGB(Mathf.Repeat(i * 0.137f + _t * 0.02f, 1f), 0.4f, 1f);
                case "rainbow": return Color.HSVToRGB(Mathf.Repeat((float)i / Mathf.Max(n, 1) + _t * 0.08f, 1f), 0.92f, 1f);
                case "colour": ColorUtility.TryParseHtmlString(s.colour, out var c); return c;
                default:
                {
                    int step = (int)(_t / 2.2f);
                    int a = Pick(step), b = Pick(step + 7);
                    bool two = step % 3 != 0;
                    return Rgb[two && (i & 1) == 1 ? b : a];
                }
            }
        }

        static int Pick(int step)
        {
            int h = (step * 73856093) ^ 0x5bd1e995;
            h = Math.Abs(h % 10);
            return h < 3 ? 0 : h < 6 ? 1 : h < 8 ? 2 : 3 + (h - 8) + (step & 1);
        }

        // ---- the patterns: (u, v) are angles across and up from where it points, in radians

        Vector3 Dir(float u, float v) => (_fwd + _right * Mathf.Tan(u) + _up * Mathf.Tan(v)).normalized;

        void Fan()
        {
            const int n = 14;
            float roll = Mathf.Sin(_t * 0.31f) * 0.45f;
            float lift = 0.06f + Mathf.Sin(_t * 0.9f) * 0.2f;
            float open = 0.5f + 0.18f * Mathf.Sin(_t * 0.43f);
            for (int i = 0; i < n; i++)
            {
                float u = Mathf.Lerp(-open, open, i / (n - 1f)), v = lift;
                Rot(ref u, ref v, roll, lift);
                Beam(Dir(u, v), ColourOf(i, n), 1f, 0.016f);
            }
        }

        void Tunnel()
        {
            const int n = 22;
            float r = 0.16f + 0.08f * Mathf.Sin(_t * 0.7f);
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n + _t * 0.9f;
                Beam(Dir(Mathf.Cos(a) * r, 0.1f + Mathf.Sin(a) * r), ColourOf(i, n), 1f, 0.014f);
            }
        }

        void Wave()
        {
            const int n = 18;
            for (int i = 0; i < n; i++)
            {
                float u = Mathf.Lerp(-0.62f, 0.62f, i / (n - 1f));
                float v = 0.07f + Mathf.Sin(_t * 1.7f + i * 0.55f) * 0.17f;
                Beam(Dir(u, v), ColourOf(i, n), 1f, 0.015f);
            }
        }

        void Scan()
        {
            const int n = 5;
            for (int k = 0; k < n; k++)
            {
                float u = Mathf.Sin(_t * (0.9f + 0.17f * k) + k * 1.3f) * 0.72f;
                float v = 0.1f + Mathf.Sin(_t * (0.6f + 0.13f * k) + k) * 0.26f;
                Beam(Dir(u, v), ColourOf(k, n), 1.4f, 0.02f);
            }
        }

        readonly Vector3[] _gridHit = new Vector3[10 * 7];
        readonly Vector3[] _gridN = new Vector3[10 * 7];
        readonly bool[] _gridOk = new bool[10 * 7];

        void Dots()
        {
            const int W = 10, H = 7;
            for (int gy = 0; gy < H; gy++)
                for (int gx = 0; gx < W; gx++)
                {
                    int i = gy * W + gx;
                    float u = (gx / (W - 1f) - 0.5f) * 1.3f + Mathf.Sin(_t * 0.6f + gy * 0.8f) * 0.14f;
                    float v = (gy / (H - 1f) - 0.5f) * 0.85f + 0.12f + Mathf.Cos(_t * 0.5f + gx * 0.7f) * 0.11f;
                    var col = ColourOf(gy, H);
                    _gridOk[i] = Beam(Dir(u, v), col, 0.25f, 0.017f, out _gridHit[i], out _gridN[i]);
                }
            // short lines join neighbours on every other row, crawling as the grid moves
            for (int gy = 0; gy < H; gy += 2)
                for (int gx = 0; gx < W - 1; gx++)
                {
                    int i = gy * W + gx;
                    if ((gx + (int)(_t * 1.5f)) % 3 == 0) continue;
                    SurfaceLine(_gridOk[i], _gridHit[i], _gridN[i], _gridOk[i + 1], _gridHit[i + 1], _gridN[i + 1], ColourOf(gy, H));
                }
        }

        void Stars()
        {
            var axis = _fwd;
            var turn = Quaternion.AngleAxis(_t * 9f, axis);
            for (int i = 0; i < StarCount; i++)
            {
                var st = _stars[i];
                var d = (_fwd + turn * (_right * st.x + _up * (st.y + 0.25f))).normalized;
                float tw = 0.55f + 0.45f * Mathf.Sin(Time.time * (2f + st.z * 3f) + st.z * 40f);
                var col = _s.mode == "rgb" ? (st.z < 0.62f ? Rgb[1] : st.z < 0.9f ? Rgb[0] : Rgb[2]) : ColourOf(i, StarCount);
                Beam(d, col * tw, (i % 4 == 0) ? 0.18f : 0f, 0.0085f);
            }
        }

        readonly List<List<Vector2>> _strokes = new List<List<Vector2>>();
        readonly List<Vector3> _hits = new List<Vector3>(), _norms = new List<Vector3>();
        readonly List<bool> _oks = new List<bool>();

        void Outline(string shape)
        {
            Strokes(shape, _strokes);
            float scale = 0.3f * (1f + 0.07f * Mathf.Sin(_t * 1.3f));
            float roll = Mathf.Sin(_t * 0.4f) * 0.22f;
            float cu = Mathf.Sin(_t * 0.23f) * 0.12f, cv = 0.12f + Mathf.Sin(_t * 0.31f) * 0.05f;
            int beamEvery = 3, n = 0;
            for (int si = 0; si < _strokes.Count; si++)
            {
                var pts = _strokes[si];
                _hits.Clear(); _norms.Clear(); _oks.Clear();
                var col = ColourOf(si, _strokes.Count);
                for (int k = 0; k < pts.Count; k++)
                {
                    float u = pts[k].x * scale, v = pts[k].y * scale;
                    Rot(ref u, ref v, roll, 0);
                    bool ok = Beam(Dir(cu + u, cv + v), col, (n++ % beamEvery == 0) ? 0.55f : 0f, 0f, out var hit, out var nrm);
                    _hits.Add(hit); _norms.Add(nrm); _oks.Add(ok);
                }
                for (int k = 0; k + 1 < pts.Count; k++)
                    SurfaceLine(_oks[k], _hits[k], _norms[k], _oks[k + 1], _hits[k + 1], _norms[k + 1], col);
            }
        }

        static void Rot(ref float u, ref float v, float a, float aboutV)
        {
            float y = v - aboutV;
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            float nu = c * u - s * y, nv = s * u + c * y;
            u = nu; v = nv + aboutV;
        }

        // ---- drawing

        bool Beam(Vector3 dir, Color col, float air, float spot) => Beam(dir, col, air, spot, out _, out _);

        /// <summary>One laser: a line through the air from the aperture to where it lands (its brightness `air`, much more
        /// in haze) and a spot there (`spot` across; 0 for none).</summary>
        bool Beam(Vector3 dir, Color col, float air, float spot, out Vector3 hitAt, out Vector3 normal)
        {
            _sum += col; _sumN++;
            bool hitSomething = Physics.Raycast(_from + dir * 0.01f, dir, out var hit, 22f, ~0, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(transform);
            var end = hitSomething ? hit.point : _from + dir * 22f;
            hitAt = end; normal = hitSomething ? hit.normal : -dir;
            float inAir = air * (0.11f + 1.25f * _haze) * _show;
            if (inAir > 0.003f) Line(_from, end, col, inAir, 0f);
            if (hitSomething && spot > 0f)
            {
                var n = hit.normal;
                var upOn = Mathf.Abs(n.y) < 0.7f ? Vector3.ProjectOnPlane(Vector3.up, n) : Vector3.ProjectOnPlane(Vector3.forward, n);
                upOn.Normalize();
                var rightOn = Vector3.Cross(n, upOn);
                float d = hit.distance;
                float size = spot * (0.6f + d * 0.08f);
                var p = hit.point + n * 0.004f;
                var cc = new Color(col.r, col.g, col.b, 2.8f * _show / (1f + 0.02f * d * d));
                int b = _sv.Count;
                _sv.Add(p + (-rightOn - upOn) * size); _sv.Add(p + (rightOn - upOn) * size); _sv.Add(p + (rightOn + upOn) * size); _sv.Add(p + (-rightOn + upOn) * size);
                _suv.Add(new Vector2(-1, -1)); _suv.Add(new Vector2(1, -1)); _suv.Add(new Vector2(1, 1)); _suv.Add(new Vector2(-1, 1));
                var sh = new Vector2(0, 0);
                _sshape.Add(sh); _sshape.Add(sh); _sshape.Add(sh); _sshape.Add(sh);
                _sc.Add(cc); _sc.Add(cc); _sc.Add(cc); _sc.Add(cc);
                _si.Add(b); _si.Add(b + 1); _si.Add(b + 2); _si.Add(b); _si.Add(b + 2); _si.Add(b + 3);
            }
            return hitSomething;
        }

        /// <summary>A thin line through the air, turned to face the eye, at least a pixel or so wide wherever it is.</summary>
        void Line(Vector3 a, Vector3 b, Color col, float bright, float along0)
        {
            var mid = (a + b) * 0.5f;
            var side = Vector3.Cross(b - a, _eye - mid);
            if (side.sqrMagnitude < 1e-10f) return;
            side.Normalize();
            float wa = Mathf.Max(0.0016f, (a - _eye).magnitude * 0.0013f), wb = Mathf.Max(0.0016f, (b - _eye).magnitude * 0.0013f);
            float len = (b - a).magnitude;
            var cc = new Color(col.r, col.g, col.b, bright);
            int k = _lv.Count;
            _lv.Add(a - side * wa); _lv.Add(a + side * wa); _lv.Add(b + side * wb); _lv.Add(b - side * wb);
            _luv.Add(new Vector2(-1, along0)); _luv.Add(new Vector2(1, along0)); _luv.Add(new Vector2(1, along0 + len)); _luv.Add(new Vector2(-1, along0 + len));
            _lc.Add(cc); _lc.Add(cc); _lc.Add(cc); _lc.Add(cc);
            _li.Add(k); _li.Add(k + 1); _li.Add(k + 2); _li.Add(k); _li.Add(k + 2); _li.Add(k + 3);
        }

        /// <summary>A line drawn on a surface between two spots, if they landed on the same surface near each other.</summary>
        void SurfaceLine(bool okA, Vector3 a, Vector3 na, bool okB, Vector3 b, Vector3 nb, Color col)
        {
            if (!okA || !okB) return;
            if (Vector3.Dot(na, nb) < 0.85f || (a - b).sqrMagnitude > 0.8f * 0.8f) return;
            var n = (na + nb).normalized;
            var along = b - a;
            if (along.sqrMagnitude < 1e-8f) return;
            var side = Vector3.Cross(along, n).normalized;
            float d = ((a + b) * 0.5f - _from).magnitude;
            float w = 0.0045f + d * 0.0012f;
            a += n * 0.005f; b += n * 0.005f;
            var cc = new Color(col.r, col.g, col.b, 2.3f * _show / (1f + 0.02f * d * d));
            int k = _lv.Count;
            _lv.Add(a - side * w); _lv.Add(a + side * w); _lv.Add(b + side * w); _lv.Add(b - side * w);
            _luv.Add(new Vector2(-1, 0)); _luv.Add(new Vector2(1, 0)); _luv.Add(new Vector2(1, 0)); _luv.Add(new Vector2(-1, 0));
            _lc.Add(cc); _lc.Add(cc); _lc.Add(cc); _lc.Add(cc);
            _li.Add(k); _li.Add(k + 1); _li.Add(k + 2); _li.Add(k); _li.Add(k + 2); _li.Add(k + 3);
        }

        void Render()
        {
            if (_lineMesh == null) { _lineMesh = new Mesh { name = "Laser lines", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; _lineMesh.MarkDynamic(); }
            if (_spotMesh == null) { _spotMesh = new Mesh { name = "Laser spots", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; _spotMesh.MarkDynamic(); }
            var big = new Bounds(_from, Vector3.one * 50f);
            _lineMesh.Clear();
            if (_lv.Count > 0)
            {
                _lineMesh.SetVertices(_lv); _lineMesh.SetColors(_lc); _lineMesh.SetUVs(0, _luv); _lineMesh.SetTriangles(_li, 0, false);
                _lineMesh.bounds = big;
                Graphics.RenderMesh(new RenderParams(_lineMat) { worldBounds = big }, _lineMesh, 0, Matrix4x4.identity);
            }
            _spotMesh.Clear();
            if (_sv.Count > 0)
            {
                _spotMesh.SetVertices(_sv); _spotMesh.SetColors(_sc); _spotMesh.SetUVs(0, _suv); _spotMesh.SetUVs(1, _sshape); _spotMesh.SetTriangles(_si, 0, false);
                _spotMesh.bounds = big;
                Graphics.RenderMesh(new RenderParams(_spotMat) { worldBounds = big }, _spotMesh, 0, Matrix4x4.identity);
            }
        }

        // ------------------------------------------------------------------ outlines and lettering

        /// <summary>A shape's outline as strokes of points, in -1..1 (+y up).</summary>
        void Strokes(string shape, List<List<Vector2>> into)
        {
            into.Clear();
            List<Vector2> Loop(int n, Func<float, Vector2> f) { var l = new List<Vector2>(n + 1); for (int i = 0; i <= n; i++) l.Add(f(i * Mathf.PI * 2f / n)); return l; }
            switch (shape)
            {
                case "heart":
                    into.Add(Loop(64, a => new Vector2(16f * Mathf.Pow(Mathf.Sin(a), 3), 13f * Mathf.Cos(a) - 5f * Mathf.Cos(2 * a) - 2f * Mathf.Cos(3 * a) - Mathf.Cos(4 * a)) / 17f + new Vector2(0, 0.15f)));
                    break;
                case "star":
                {
                    var l = new List<Vector2>();
                    for (int i = 0; i <= 10; i++)
                    {
                        float a = Mathf.PI / 2 + i * Mathf.PI / 5, r = i % 2 == 0 ? 1f : 0.42f;
                        var p0 = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
                        if (i > 0) { var prev = l[l.Count - 1]; for (int k = 1; k <= 5; k++) l.Add(Vector2.Lerp(prev, p0, k / 5f)); }
                        else l.Add(p0);
                    }
                    into.Add(l);
                    break;
                }
                case "circle": into.Add(Loop(56, a => new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.9f)); break;
                case "smiley":
                    into.Add(Loop(52, a => new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.95f));
                    into.Add(Loop(10, a => new Vector2(-0.33f + Mathf.Cos(a) * 0.09f, 0.28f + Mathf.Sin(a) * 0.12f)));
                    into.Add(Loop(10, a => new Vector2(0.33f + Mathf.Cos(a) * 0.09f, 0.28f + Mathf.Sin(a) * 0.12f)));
                    { var l = new List<Vector2>(); for (int i = 0; i <= 16; i++) { float a = Mathf.Lerp(-2.6f, -0.54f, i / 16f); l.Add(new Vector2(Mathf.Cos(a) * 0.58f, Mathf.Sin(a) * 0.58f + 0.02f)); } into.Add(l); }
                    break;
                case "butterfly":
                    into.Add(Loop(120, a =>
                    {
                        float r = Mathf.Exp(Mathf.Sin(a)) - 2f * Mathf.Cos(4f * a) + Mathf.Pow(Mathf.Sin((2f * a - Mathf.PI) / 24f), 5);
                        return new Vector2(Mathf.Sin(a) * r, Mathf.Cos(a) * r) * 0.27f + new Vector2(0, -0.15f);
                    }));
                    break;
                case "flower":
                    into.Add(Loop(100, a => { float r = 0.45f + 0.55f * Mathf.Abs(Mathf.Cos(2.5f * a)); return new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r) * 0.95f; }));
                    into.Add(Loop(16, a => new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.2f));
                    break;
                case "note":
                    into.Add(Loop(18, a => new Vector2(-0.35f + Mathf.Cos(a) * 0.3f, -0.6f + Mathf.Sin(a) * 0.2f)));
                    into.Add(Dense(new[] { new Vector2(-0.06f, -0.55f), new Vector2(-0.06f, 0.85f), new Vector2(0.45f, 0.55f), new Vector2(0.4f, 0.2f) }));
                    break;
                default: Text(_s.text, into); break;
            }
        }

        static List<Vector2> Dense(Vector2[] pts, float step = 0.07f)
        {
            var l = new List<Vector2> { pts[0] };
            for (int i = 1; i < pts.Length; i++)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt((pts[i] - pts[i - 1]).magnitude / step));
                for (int k = 1; k <= n; k++) l.Add(Vector2.Lerp(pts[i - 1], pts[i], k / (float)n));
            }
            return l;
        }

        void Text(string text, List<List<Vector2>> into)
        {
            if (string.IsNullOrEmpty(text)) text = "PARTY";
            const float cell = 6f;      // a letter is 4 wide, with 2 between
            float width = text.Length * cell - 2f, height = 6f;
            float k = 2f / Mathf.Max(width, height * 1.6f);      // fit across -1..1
            for (int c = 0; c < text.Length; c++)
            {
                if (!Font.TryGetValue(text[c], out var glyph) || glyph.Length == 0) continue;
                foreach (var stroke in glyph.Split('|'))
                {
                    var pts = new Vector2[stroke.Length / 2];
                    for (int i = 0; i < pts.Length; i++)
                        pts[i] = new Vector2((c * cell + (stroke[i * 2] - '0') - width / 2f) * k, ((stroke[i * 2 + 1] - '0') - height / 2f) * k);
                    into.Add(Dense(pts, 0.05f));
                }
            }
        }

        /// <summary>A single-stroke font for laser lettering, each letter on a 4 by 6 grid: strokes split by '|', each a
        /// run of x,y digit pairs.</summary>
        static readonly Dictionary<char, string> Font = new Dictionary<char, string>
        {
            ['A'] = "000316364340|0343", ['B'] = "00063645443303|3342413000", ['C'] = "4536160501103041", ['D'] = "00062644422000",
            ['E'] = "46060040|0333", ['F'] = "460600|0333", ['G'] = "45361605011030414323", ['H'] = "0006|4640|0343",
            ['I'] = "1636|2620|1030", ['J'] = "4641301001", ['K'] = "0006|4602|1340", ['L'] = "060040",
            ['M'] = "0006234640", ['N'] = "00064046", ['O'] = "163645413010010516", ['P'] = "00063645443303",
            ['Q'] = "163645413010010516|2240", ['R'] = "00063645443303|2340", ['S'] = "453616050413334241301001", ['T'] = "0646|2620",
            ['U'] = "060110304146", ['V'] = "062046", ['W'] = "0610233046", ['X'] = "0046|0640",
            ['Y'] = "0623|4623|2320", ['Z'] = "06460040",
            ['0'] = "163645413010010516|0145", ['1'] = "052620|1030", ['2'] = "05163645440040", ['3'] = "05163645443313|334241301001",
            ['4'] = "30360242", ['5'] = "4606033342413000", ['6'] = "4536160501103041423303", ['7'] = "064610",
            ['8'] = "13040516364544331302011030414233", ['9'] = "43130405163645413010",
            ['!'] = "2622|2120", ['?'] = "05163645442322|2120", ['.'] = "2120", ['-'] = "1333", [' '] = "",
            ['+'] = "1333|2224", ['<'] = "450341", ['>'] = "054301",
        };
    }
}
