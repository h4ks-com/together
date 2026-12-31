using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Games
{
    /// <summary>
    /// A mirror ball, a light fixed to the ceiling on its chain and motor (never carried; the builder moves it). The host
    /// switches it on (E, or the phone's Smart home app) and sets it up: on, it turns and throws hundreds of sharp dots
    /// of light over the walls, floor, ceiling and furniture, with faint beams through the air to each one, its tiles
    /// glinting, and its room's own light dimmed so the dots stand out. Colours: white, pastel, rainbow or one colour.
    /// </summary>
    public class DiscoBall : MonoBehaviour, IUsable
    {
        public class Settings
        {
            public bool on;
            public string mode = "white";        // white, pastel, rainbow, colour
            public string colour = "#FF6FD8";    // for "colour"
            public float spin = 0.35f;           // 0 stopped .. 1 fast
            public bool beams = true;
            public float dim = 0.6f;             // how far the room's light goes down: 0 not at all .. 1 nearly dark
            public string shape = "rect";        // see Shapes

            public JObject ToJson() => new JObject { ["on"] = on, ["mode"] = mode, ["colour"] = colour, ["spin"] = spin, ["beams"] = beams, ["dim"] = dim, ["shape"] = shape };

            public static Settings From(JToken t)
            {
                var s = new Settings();
                if (t == null) return s;
                if (t.Type == JTokenType.Boolean) { s.on = (bool)t; return s; }      // (saved before the ball had settings)
                if (t is JObject o) s.Patch(o);
                return s;
            }

            /// <summary>Takes whatever the patch says, within bounds; the rest stays.</summary>
            public void Patch(JObject o)
            {
                if (o["on"] != null) on = (bool)o["on"];
                var m = (string)o["mode"];
                if (m == "white" || m == "pastel" || m == "rainbow" || m == "colour") mode = m;
                var c = (string)o["colour"];
                if (c != null && ColorUtility.TryParseHtmlString(c.StartsWith("#") ? c : "#" + c, out _) && c.Length <= 9) colour = c.StartsWith("#") ? c : "#" + c;
                if (o["spin"] != null) spin = Mathf.Clamp01((float)o["spin"]);
                if (o["beams"] != null) beams = (bool)o["beams"];
                if (o["dim"] != null) dim = Mathf.Clamp01((float)o["dim"]);
                var sh = (string)o["shape"];
                if (sh != null && Array.IndexOf(Shapes, sh) >= 0) shape = sh;
            }

            public Settings Copy() => From(ToJson());
        }

        /// <summary>The shapes its dots can take (the Smart home app's names for them).</summary>
        public static readonly string[] Shapes = { "rect", "circle", "hearts", "starsmoons", "diamonds", "snowflakes", "butterflies", "notes", "flowers" };

        /// <summary>A dot's shape number for the shader: stars come with a few moons among them, notes single and double.</summary>
        float ShapeOf(int i, string shape)
        {
            switch (shape)
            {
                case "circle": return 0;
                case "hearts": return 2;
                case "starsmoons": return _variant[i] < 0.3f ? 4 : 3;
                case "diamonds": return 5;
                case "snowflakes": return 6;
                case "butterflies": return 7;
                case "notes": return _variant[i] < 0.5f ? 8 : 9;
                case "flowers": return 10;
                default: return 1;
            }
        }

        public static readonly List<DiscoBall> All = new List<DiscoBall>();
        public static readonly Dictionary<string, Settings> States = new Dictionary<string, Settings>();

        Placed _placed;
        Transform _spinner;
        Vector3 _centreLocal;      // the ball's middle, in the thing's own space
        float _radius = 0.2f;
        float _angle;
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

        // ------------------------------------------------------------------ what it is

        void Awake()
        {
            _placed = GetComponent<Placed>();
            All.Add(this);
            // the turning part: the ball, cap and chain under the motor, moved onto a child (the thing itself mustn't
            // turn: its turn is saved with the house). The motor and ceiling plate stay still.
            _spinner = new GameObject("Spinner").transform;
            _spinner.SetParent(transform, false);
            var lb = Tool.LocalBounds(transform);
            _radius = Mathf.Min(lb.size.x, lb.size.z) * 0.5f;
            _centreLocal = new Vector3(lb.center.x, lb.min.y + _radius, lb.center.z);
            float motorBelow = lb.max.y - 0.1f;
            _spinner.localPosition = new Vector3(_centreLocal.x, 0, _centreLocal.z);
            foreach (var r in GetComponentsInChildren<MeshRenderer>())
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || r.transform.IsChildOf(_spinner)) continue;
                if (transform.InverseTransformPoint(r.bounds.center).y > motorBelow) continue;      // the motor and plate
                var copy = new GameObject("Ball look");
                copy.transform.SetParent(_spinner, false);
                copy.transform.position = r.transform.position;
                copy.transform.rotation = r.transform.rotation;
                copy.transform.localScale = Vector3.Scale(r.transform.lossyScale, Inverse(_spinner.lossyScale));
                copy.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var nr = copy.AddComponent<MeshRenderer>();
                nr.sharedMaterials = r.sharedMaterials;
                nr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.forceRenderingOff = true;      // (still there for its size; the copy on the spinner is what's seen)
            }
            if (!NetGame.Headless) MakeShow();
        }

        static Vector3 Inverse(Vector3 v) => new Vector3(1f / v.x, 1f / v.y, 1f / v.z);

        void Start()
        {
            Refresh();
            HangFromCeiling();
        }

        void OnDestroy()
        {
            All.Remove(this);
            if (_dots != null) Destroy(_dots);
            if (_beams != null) Destroy(_beams);
            if (_glints != null) Destroy(_glints);
        }

        /// <summary>Where the ceiling is above a point: the real ceiling the house has there (as seen from below, and not
        /// some lamp or shelf hanging from it), or the plan's ceiling if nothing's found.</summary>
        public static float CeilingAbove(Vector3 p, Transform ignore)
        {
            var room = HousePlan.At(p);
            float? found = null;
            bool was = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            try
            {
                var hits = Physics.RaycastAll(p + Vector3.up * 0.05f, Vector3.up, 8f, ~0, QueryTriggerInteraction.Ignore);
                Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                foreach (var h in hits)
                {
                    if (ignore != null && h.collider.transform.IsChildOf(ignore)) continue;
                    if (h.collider.GetComponent<CharacterController>() != null) continue;
                    var pl = h.collider.GetComponentInParent<Placed>();
                    if (pl != null && !pl.IsHouseFurniture) continue;      // not from a lamp, another ball, a shelf
                    if (pl != null && pl.IsHouseFurniture && room != null && h.point.y < room.Ceiling - 0.3f) continue;
                    found = h.point.y;
                    break;
                }
            }
            finally { Physics.queriesHitBackfaces = was; }
            if (found.HasValue && (room == null || found.Value <= room.Ceiling + 0.4f)) return found.Value;
            return room != null ? room.Ceiling : p.y + 2.6f;
        }

        /// <summary>The host's game makes sure it hangs with its ceiling plate against the ceiling (one put up before
        /// this was careful about it could be floating), and tells everyone.</summary>
        void HangFromCeiling()
        {
            var net = NetGame.Instance;
            if (net != null && net.InRoom && !net.IsHost) return;
            if (_placed == null || _placed.key == null || !_placed.key.StartsWith("P:")) return;
            if (!HouseLayout.Has(_placed.key)) return;      // still in the builder's hand: it hangs it where it's put
            var b = _placed.Bounds;
            float ceiling = CeilingAbove(new Vector3(b.center.x, b.min.y, b.center.z), transform);
            float gap = ceiling - b.max.y;
            if (Mathf.Abs(gap) < 0.02f) return;
            Debug.Log($"[Games] disco ball {_placed.key} was {gap:0.00} m from the ceiling: hung it up there");
            var s = HouseLayout.Current(_placed.key);
            s.id = s.id ?? _placed.catalogueId;
            s.present = true;
            s.pos = transform.position + Vector3.up * gap;
            s.rot = transform.rotation;
            HouseLayout.Apply(s, true);
        }

        // ------------------------------------------------------------------ switching it and setting it up (the host)

        static bool IAmHost
        {
            get { var net = NetGame.Instance; return net == null || !net.InRoom || net.IsHost; }
        }

        public void Use(FirstPersonController by)
        {
            if (!IAmHost) { GamesHub.Hint("Only the host can switch the disco ball", 2.5f); return; }
            Change(Key, new JObject { ["on"] = !On });
        }

        /// <summary>The host changes a ball's settings (anything left out stays as it is): here, for everyone, and saved.</summary>
        public static bool Change(string key, JObject patch)
        {
            if (!IAmHost || string.IsNullOrEmpty(key)) return false;
            if (!States.TryGetValue(key, out var s)) States[key] = s = new Settings();
            s.Patch(patch);
            foreach (var d in All) if (d.Key == key) d.Refresh();
            var net = NetGame.Instance;
            if (net != null && net.InRoom) net.SendEnvelope(NetGame.Everyone, "disco", new JObject { ["k"] = key, ["s"] = s.ToJson() }.ToString(Newtonsoft.Json.Formatting.None));
            GamesHub.SaveSoon();
            Debug.Log($"[Games] disco ball {key}: {s.ToJson().ToString(Newtonsoft.Json.Formatting.None)}");
            return true;
        }

        /// <summary>The host's word on a ball (or on all of them, for someone arriving).</summary>
        public static void Heard(string key, JToken settings)
        {
            States[key] = Settings.From(settings);
            foreach (var d in All) if (d.Key == key) d.Refresh();
        }

        public static void RefreshAll() { foreach (var d in All) d.Refresh(); }

        void Refresh()
        {
            if (_wash != null) _wash.enabled = On;
            Together.Phone.PhoneHub.Instance?.Changed();      // the Smart home app shows it
        }

        // ------------------------------------------------------------------ the show

        const int Rays = 320, Glints = 46;
        Vector3[] _dirs;                 // in the spinner's space
        float[] _hue, _pastelPick, _variant;
        Vector3[] _glintAt; float[] _glintPhase;
        Mesh _dots, _beams, _glints;
        static Material _dotMat, _beamMat, _glintMat;
        Light _wash;
        float _show;                     // 0 off .. 1 fully on (fades)

        void MakeShow()
        {
            var rng = new System.Random(_placed != null && _placed.key != null ? _placed.key.GetHashCode() : 7);
            // directions off the tiles: all round, a little thinner straight down, none up into the motor
            var dirs = new List<Vector3>();
            float golden = Mathf.PI * (3f - Mathf.Sqrt(5f));
            for (int i = 0; dirs.Count < Rays && i < Rays * 3; i++)
            {
                float y = 1f - (i + 0.5f) / (Rays * 1.18f) * 2f;
                if (y > 0.72f) continue;
                if (y < -1f) break;
                float r = Mathf.Sqrt(Mathf.Max(0, 1 - y * y));
                float th = golden * i + (float)rng.NextDouble() * 0.35f;
                var d = new Vector3(Mathf.Cos(th) * r, y, Mathf.Sin(th) * r);
                d += new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 0.06f;
                dirs.Add(d.normalized);
            }
            _dirs = dirs.ToArray();
            _hue = new float[_dirs.Length];
            _pastelPick = new float[_dirs.Length];
            _variant = new float[_dirs.Length];
            for (int i = 0; i < _dirs.Length; i++) { _hue[i] = (float)rng.NextDouble(); _pastelPick[i] = (float)rng.NextDouble(); _variant[i] = (float)rng.NextDouble(); }
            _glintAt = new Vector3[Glints];
            _glintPhase = new float[Glints];
            for (int i = 0; i < Glints; i++)
            {
                var d = new Vector3((float)rng.NextDouble() * 2 - 1, (float)rng.NextDouble() * 1.7f - 1, (float)rng.NextDouble() * 2 - 1).normalized;
                _glintAt[i] = d;
                _glintPhase[i] = (float)rng.NextDouble() * 100f;
            }

            if (_dotMat == null)
            {
                var sh = Resources.Load<Shader>("Shaders/DiscoLight") ?? Shader.Find("Together/DiscoLight");
                if (sh == null) { Debug.LogWarning("[Games] the disco light shader isn't in the build"); return; }
                _dotMat = new Material(sh) { name = "Disco dots" }; _dotMat.SetFloat("_Kind", 0);
                _beamMat = new Material(sh) { name = "Disco beams" }; _beamMat.SetFloat("_Kind", 1);
                _glintMat = new Material(sh) { name = "Disco glints" }; _glintMat.SetFloat("_Kind", 2);
            }
            _dots = NewMesh("Disco dots"); _beams = NewMesh("Disco beams"); _glints = NewMesh("Disco glints");

            var g = new GameObject("Disco wash");
            g.transform.SetParent(transform, false);
            g.transform.localPosition = _centreLocal;
            _wash = g.AddComponent<Light>();
            _wash.type = LightType.Point;
            _wash.range = 6f;
            _wash.intensity = 0f;
            _wash.shadows = LightShadows.None;
            _wash.enabled = false;
        }

        static Mesh NewMesh(string name)
        {
            var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.MarkDynamic();
            return m;
        }

        Color DotColour(int i, Settings s, float t)
        {
            switch (s.mode)
            {
                case "pastel": return Color.HSVToRGB(_hue[i], 0.38f, 1f);
                case "rainbow": return Color.HSVToRGB(Mathf.Repeat(_hue[i] * 0.35f + t * 0.045f + _dirs[i].y * 0.15f, 1f), 0.85f, 1f);
                case "colour":
                    ColorUtility.TryParseHtmlString(s.colour, out var c);
                    return Color.Lerp(c, Color.white, _pastelPick[i] * 0.25f);
                default: return _pastelPick[i] < 0.14f ? Color.HSVToRGB(_hue[i], 0.32f, 1f) : new Color(1f, 0.97f, 0.92f);
            }
        }

        readonly List<Vector3> _v = new List<Vector3>(), _bv = new List<Vector3>(), _gv = new List<Vector3>();
        readonly List<Color> _c = new List<Color>(), _bc = new List<Color>(), _gc = new List<Color>();
        readonly List<Vector2> _uv = new List<Vector2>(), _buv = new List<Vector2>(), _guv = new List<Vector2>(), _sv = new List<Vector2>();
        readonly List<int> _i = new List<int>(), _bi = new List<int>(), _gi = new List<int>();

        void Update()
        {
            using var tookHere = Hitches.Took("games");
            var s = S;
            _show = Mathf.MoveTowards(_show, s.on ? 1f : 0f, Time.deltaTime * 1.4f);
            if (s.on) _angle = (_angle + Time.deltaTime * s.spin * 60f) % 360f;
            _spinner.localRotation = Quaternion.Euler(0, _angle, 0);
            if (NetGame.Headless || _dirs == null || _dotMat == null) return;
            if (_wash != null)
            {
                _wash.enabled = _show > 0.01f;
                float t0 = Time.time;
                Color avg = s.mode == "rainbow" ? Color.HSVToRGB(Mathf.Repeat(t0 * 0.045f, 1f), 0.6f, 1f)
                    : s.mode == "colour" ? DotColour(0, s, t0) : s.mode == "pastel" ? new Color(1f, 0.85f, 0.95f) : new Color(1f, 0.95f, 0.9f);
                _wash.color = avg;
                _wash.intensity = 0.55f * _show;
            }
            if (_show <= 0.001f) return;
            Draw(s);
        }

        void Draw(Settings s)
        {
            var cam = Camera.main;
            if (cam == null) return;
            float t = Time.time;
            Vector3 centre = transform.TransformPoint(_centreLocal);
            float hazeBoost = 1f + 3.5f * SmokeMachine.HazeAt(centre);      // a smoke machine's haze makes the beams stand out
            var rot = _spinner.rotation;
            Vector3 eye = cam.transform.position;
            // nothing to draw for someone far away on another floor
            if ((eye - centre).sqrMagnitude > 40f * 40f) return;

            _v.Clear(); _c.Clear(); _uv.Clear(); _i.Clear(); _sv.Clear();
            _bv.Clear(); _bc.Clear(); _buv.Clear(); _bi.Clear();
            _gv.Clear(); _gc.Clear(); _guv.Clear(); _gi.Clear();

            for (int i = 0; i < _dirs.Length; i++)
            {
                var dir = rot * _dirs[i];
                var from = centre + dir * (_radius + 0.03f);
                if (!Physics.Raycast(from, dir, out var hit, 18f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (hit.collider.transform.IsChildOf(transform)) continue;
                float d = hit.distance + _radius;
                var n = hit.normal;
                // a dot in the chosen shape: upright on the walls; on the floor and ceiling lined up with the way it
                // sweeps as the ball turns; drawn out where the light glances across the surface
                float shapeNo = ShapeOf(i, s.shape);
                float size = (0.028f + d * 0.02f) * 0.5f * (shapeNo < 0.5f ? 1f : shapeNo < 1.5f ? 1.35f : 1.45f);
                float facing = Mathf.Max(0.28f, -Vector3.Dot(dir, n));
                Vector3 upOn = Mathf.Abs(n.y) < 0.7f ? Vector3.ProjectOnPlane(Vector3.up, n) : Vector3.ProjectOnPlane(Vector3.Cross(Vector3.up, hit.point - centre), n);
                if (upOn.sqrMagnitude < 1e-6f) upOn = Vector3.ProjectOnPlane(Vector3.forward, n);
                upOn.Normalize();
                var rightOn = Vector3.Cross(n, upOn);
                var along = Vector3.ProjectOnPlane(dir, n);
                along = along.sqrMagnitude > 1e-6f ? along.normalized : upOn;
                float stretch = 1f / facing - 1f;
                Vector3 Corner(float x, float y)
                {
                    var o = (rightOn * x + upOn * y) * size;
                    return o + along * Vector3.Dot(o, along) * stretch;
                }
                var p = hit.point + n * 0.004f;
                float bright = 2.4f / (1f + 0.035f * d * d) * _show;
                var col = DotColour(i, s, t);
                var cc = new Color(col.r, col.g, col.b, bright);
                int k = _v.Count;
                _v.Add(p + Corner(-1, -1)); _v.Add(p + Corner(1, -1)); _v.Add(p + Corner(1, 1)); _v.Add(p + Corner(-1, 1));
                _uv.Add(new Vector2(-1, -1)); _uv.Add(new Vector2(1, -1)); _uv.Add(new Vector2(1, 1)); _uv.Add(new Vector2(-1, 1));
                var sv = new Vector2(shapeNo, 0);
                _sv.Add(sv); _sv.Add(sv); _sv.Add(sv); _sv.Add(sv);
                _c.Add(cc); _c.Add(cc); _c.Add(cc); _c.Add(cc);
                _i.Add(k); _i.Add(k + 1); _i.Add(k + 2); _i.Add(k); _i.Add(k + 2); _i.Add(k + 3);

                if (s.beams)
                {
                    // a faint shaft from the ball to the dot, always turned to face the eye
                    var mid = (from + p) * 0.5f;
                    var side = Vector3.Cross(dir, eye - mid);
                    if (side.sqrMagnitude < 1e-8f) continue;
                    side.Normalize();
                    float w0 = 0.006f, w1 = size * 0.7f;
                    float beam = 0.085f * hazeBoost * _show * (0.75f + 0.25f * Mathf.Sin(t * 1.7f + i));
                    var bc = new Color(col.r, col.g, col.b, beam);
                    int m = _bv.Count;
                    _bv.Add(from - side * w0); _bv.Add(from + side * w0); _bv.Add(p + side * w1); _bv.Add(p - side * w1);
                    _buv.Add(new Vector2(-1, 0)); _buv.Add(new Vector2(1, 0)); _buv.Add(new Vector2(1, d)); _buv.Add(new Vector2(-1, d));
                    _bc.Add(bc); _bc.Add(bc); _bc.Add(bc); _bc.Add(bc);
                    _bi.Add(m); _bi.Add(m + 1); _bi.Add(m + 2); _bi.Add(m); _bi.Add(m + 2); _bi.Add(m + 3);
                }
            }

            // the tiles catching the light: little stars that come and go on the side facing the eye
            var right = cam.transform.right; var up = cam.transform.up;
            for (int i = 0; i < _glintAt.Length; i++)
            {
                var nrm = rot * _glintAt[i];
                var p = centre + nrm * (_radius + 0.005f);
                float face = Vector3.Dot(nrm, (eye - p).normalized);
                if (face < 0.15f) continue;
                float tw = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 2.3f + _glintPhase[i])), 10f);
                if (tw < 0.02f) continue;
                float sz = 0.07f * (0.6f + tw * 0.6f);
                var col = DotColour(i % _dirs.Length, s, t);
                var gc = new Color(col.r, col.g, col.b, 3f * tw * face * _show);
                int k = _gv.Count;
                _gv.Add(p - right * sz - up * sz); _gv.Add(p + right * sz - up * sz); _gv.Add(p + right * sz + up * sz); _gv.Add(p - right * sz + up * sz);
                _guv.Add(new Vector2(-1, -1)); _guv.Add(new Vector2(1, -1)); _guv.Add(new Vector2(1, 1)); _guv.Add(new Vector2(-1, 1));
                _gc.Add(gc); _gc.Add(gc); _gc.Add(gc); _gc.Add(gc);
                _gi.Add(k); _gi.Add(k + 1); _gi.Add(k + 2); _gi.Add(k); _gi.Add(k + 2); _gi.Add(k + 3);
            }

            Fill(_dots, _v, _c, _uv, _i);
            if (_v.Count > 0) _dots.SetUVs(1, _sv);
            Fill(_beams, _bv, _bc, _buv, _bi);
            Fill(_glints, _gv, _gc, _guv, _gi);
            var big = new Bounds(centre, Vector3.one * 40f);
            _dots.bounds = big; _beams.bounds = big; _glints.bounds = big;
            if (_v.Count > 0) Graphics.RenderMesh(new RenderParams(_dotMat) { worldBounds = big }, _dots, 0, Matrix4x4.identity);
            if (_bv.Count > 0) Graphics.RenderMesh(new RenderParams(_beamMat) { worldBounds = big }, _beams, 0, Matrix4x4.identity);
            if (_gv.Count > 0) Graphics.RenderMesh(new RenderParams(_glintMat) { worldBounds = big }, _glints, 0, Matrix4x4.identity);
        }

        static void Fill(Mesh m, List<Vector3> v, List<Color> c, List<Vector2> uv, List<int> i)
        {
            m.Clear();
            if (v.Count == 0) return;
            m.SetVertices(v); m.SetColors(c); m.SetUVs(0, uv); m.SetTriangles(i, 0, false);
        }

        // ------------------------------------------------------------------ its room goes dim

        static readonly Vector4[] _dimMin = new Vector4[4], _dimMax = new Vector4[4];

        /// <summary>How far a mirror ball has dimmed the light here (0 not at all .. about 0.85).</summary>
        public static float DimAt(Vector3 p)
        {
            float dim = 0;
            for (int i = 0; i < 4; i++)
            {
                if (_dimMin[i].w <= 0.001f) continue;
                if (p.x >= _dimMin[i].x && p.y >= _dimMin[i].y && p.z >= _dimMin[i].z && p.x <= _dimMax[i].x && p.y <= _dimMax[i].y && p.z <= _dimMax[i].z) dim = Mathf.Max(dim, _dimMin[i].w);
            }
            return dim;
        }

        /// <summary>The colour of the light mirror balls that are on throw round this point's room (for fog to catch).</summary>
        public static Color GlowAt(Vector3 p)
        {
            var room = HousePlan.At(p);
            var c = Color.black;
            if (room == null) return c;
            foreach (var d in All)
                if (d != null && d._wash != null && d._wash.enabled && HousePlan.At(d.transform.position) == room) c += d._wash.color * (0.5f * d._show);
            return c;
        }
        float _dimNow;

        /// <summary>Every frame (GamesHub): the rooms with a ball on are dimmed by the Painted shader, fading in and out.</summary>
        public static void TickRooms()
        {
            if (NetGame.Headless) return;
            Array.Clear(_dimMin, 0, 4); Array.Clear(_dimMax, 0, 4);
            int n = 0;
            foreach (var d in All)
            {
                if (d == null) continue;
                var s = d.S;
                d._dimNow = Mathf.MoveTowards(d._dimNow, s.on ? s.dim * 0.85f : 0f, Time.deltaTime * 0.8f);
                if (d._dimNow <= 0.001f || n >= 4) continue;
                var room = HousePlan.At(d.transform.TransformPoint(d._centreLocal));
                if (room == null) continue;
                // two balls in one room: the deeper dimming wins
                int same = -1;
                for (int j = 0; j < n; j++) if ((Vector3)_dimMin[j] == room.box.min) same = j;
                if (same >= 0) { _dimMin[same].w = Mathf.Max(_dimMin[same].w, d._dimNow); continue; }
                var mn = room.box.min; var mx = room.box.max;
                _dimMin[n] = new Vector4(mn.x, mn.y, mn.z, d._dimNow);
                _dimMax[n] = new Vector4(mx.x, mx.y, mx.z, 0);
                n++;
            }
            Shader.SetGlobalVectorArray("_TgDimMin", _dimMin);
            Shader.SetGlobalVectorArray("_TgDimMax", _dimMax);
        }
    }
}
