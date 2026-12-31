using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Games
{
    /// <summary>
    /// A pool table you can play on. Take a cue (E on it), walk up to the table: once the cue ball is within reach the
    /// cue lines up behind it, pointing where you look, with a faint line showing where the cue ball will go. Hold the
    /// shoot button, pull the mouse back to draw the cue, push it forward to strike: how fast you push is how hard you
    /// hit. Everyone sees the same shot (each game runs the same table from the same start; the striker's game has the
    /// last word on where everything ended up). Potted balls rest in the pocket cups. A potted cue ball waits on the
    /// rail beside its pocket: E picks it up, and E (or a click) puts it down wherever you like on the cloth, as pool
    /// rules let you. E on the table, twice, racks the balls again. A small sign above the table keeps track of who has
    /// spots and who has stripes, and what has gone down; nothing else is refereed.
    /// </summary>
    public class PoolTable : MonoBehaviour, IUsable
    {
        public static readonly List<PoolTable> All = new List<PoolTable>();
        /// <summary>The cue ball's holder, if it's me: which table.</summary>
        static PoolTable _whiteInMyHand;
        static PoolTable _aiming;

        public Placed placed;
        public readonly PoolSim sim = new PoolSim();
        Transform _ballsRoot;
        readonly Transform[] _views = new Transform[16];
        readonly Vector3[] _lastLocal = new Vector3[16];
        readonly List<PoolSim.Event> _events = new List<PoolSim.Event>();
        double _accum;
        bool _rolling;
        byte _striker = 0xFE;
        readonly List<int> _pottedThisShot = new List<int>();
        byte _spots = 0xFE, _stripes = 0xFE;      // who has which (0xFE: nobody yet)
        byte _inHand = 0xFF;                       // who is holding the cue ball (0xFF: nobody)
        float _confirmUntil;
        public float LastShotAt { get; private set; } = -999f;
        public byte LastStriker => _striker;
        readonly HashSet<byte> _playedBy = new HashSet<byte>();
        TextMesh _sign;
        LineRenderer _line;
        float _draw, _drawSpeed, _lastDraw;
        bool _struckThisPress;
        Vector3 _aimLocal = Vector3.right;
        Vector2 _whiteSpot;

        public string Key => placed != null ? placed.key : name;

        void Awake()
        {
            placed = GetComponent<Placed>();
            All.Add(this);
            SetUpColliders();
            _ballsRoot = new GameObject("Balls").transform;
            _ballsRoot.SetParent(transform, false);
            for (int i = 0; i < 16; i++) _views[i] = MakeBall(i);
            sim.Rack(1);
            Place();
            if (!NetGame.Headless) MakeSign();
        }

        void Start()
        {
            // a state that arrived before this table was built here
            if (GamesHub.PendingPool.TryGetValue(Key, out var p)) { GamesHub.PendingPool.Remove(Key); OnMessage(p.from, p.h); }
        }

        void OnDestroy()
        {
            All.Remove(this);
            if (_whiteInMyHand == this) _whiteInMyHand = null;
            if (_aiming == this) { _aiming = null; Holder.CueLine = null; FirstPersonController.LookLocked = false; }
        }

        /// <summary>The model's single box would cover the cloth: instead, the body up to the cloth, and the rails round it.</summary>
        void SetUpColliders()
        {
            float bed = (float)PoolSim.BED, top = (float)PoolSim.TOP;
            float hx = (float)(PoolSim.L / 2 + PoolSim.CUSH + PoolSim.RAIL), hz = (float)(PoolSim.W / 2 + PoolSim.CUSH + PoolSim.RAIL);
            foreach (var c in GetComponents<BoxCollider>()) Destroy(c);
            var body = gameObject.AddComponent<BoxCollider>();
            body.center = new Vector3(0, bed / 2, 0);
            body.size = new Vector3(hx * 2, bed, hz * 2);
            float rz = (float)(PoolSim.W / 2 + hz) / 2, rx = (float)(PoolSim.L / 2 + hx) / 2;
            float band = hz - (float)PoolSim.W / 2;
            foreach (int s in new[] { -1, 1 })
            {
                var a = gameObject.AddComponent<BoxCollider>();
                a.center = new Vector3(0, (bed + top) / 2, s * rz); a.size = new Vector3(hx * 2, top - bed, band);
                var b = gameObject.AddComponent<BoxCollider>();
                b.center = new Vector3(s * rx, (bed + top) / 2, 0); b.size = new Vector3(hx - (float)PoolSim.L / 2, top - bed, hz * 2);
            }
        }

        // ------------------------------------------------------------------ the balls you see

        static readonly Color[] BallColours =
        {
            new Color(0.97f, 0.96f, 0.92f), Hex("F2C230"), Hex("2457C9"), Hex("D63A2F"), Hex("6A3BA8"), Hex("F07A22"), Hex("1E8A4E"), Hex("7A2430"),
            new Color(0.08f, 0.08f, 0.09f),
        };
        static Color Hex(string h) => PaintGuns.Hex(h);
        static Mesh _sphere;
        static bool? _uMirrored;

        Transform MakeBall(int n)
        {
            if (_sphere == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _sphere = tmp.GetComponent<MeshFilter>().sharedMesh;
                Destroy(tmp);
            }
            var go = new GameObject(n == 0 ? "Cue ball" : "Ball " + n);
            go.transform.SetParent(_ballsRoot, false);
            go.transform.localScale = Vector3.one * (float)(PoolSim.R * 2);
            go.AddComponent<MeshFilter>().sharedMesh = _sphere;
            var r = go.AddComponent<MeshRenderer>();
            // the game's own shader: the built game only carries shaders its scenes use, and stock Lit came out dark
            var m = new Material(Shader.Find("Together/Painted") ?? Shader.Find("Universal Render Pipeline/Lit")) { name = "pool ball " + n };
            m.SetFloat("_Paint", 0f);
            m.SetFloat("_TexLum", 0.5f);
            if (!NetGame.Headless)
            {
                var tex = BallTexture(n);
                m.SetTexture("_BaseMap", tex);
                m.mainTexture = tex;
            }
            m.SetColor("_BaseColor", Color.white);
            r.sharedMaterial = m;
            if (n == 0)
            {
                // the cue ball can be picked up when it's potted (or any time the table is still): a generous target
                var col = go.AddComponent<SphereCollider>();
                col.radius = 0.9f;
                go.AddComponent<CueBall>().table = this;
            }
            return go.transform;
        }

        /// <summary>A ball's picture, wrapped round it: its colour (or white with a band, for stripes), and its number in a
        /// white circle on two sides, drawn with a tiny pixel font.</summary>
        Texture2D BallTexture(int n)
        {
            const int W = 256, H = 128;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var px = new Color32[W * H];
            var white = new Color(0.97f, 0.96f, 0.92f);
            var col = n == 0 ? white : BallColours[n > 8 ? n - 8 : n];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    bool band = PoolSim.IsStripe(n) ? Mathf.Abs(y - H / 2) < H / 6 : true;
                    px[y * W + x] = band ? col : white;
                }
            if (n > 0)
            {
                if (_uMirrored == null) _uMirrored = Mirrored();
                foreach (int cx in new[] { W / 4, W * 3 / 4 })
                {
                    for (int y = -18; y <= 18; y++)
                        for (int x = -18; x <= 18; x++)
                            if (x * x + y * y <= 17 * 17) px[(H / 2 + y) * W + (cx + x + W) % W] = (Color32)white;
                    string s = n.ToString();
                    int sc = 3, w = s.Length * 3 * sc + (s.Length - 1) * sc;
                    for (int d = 0; d < s.Length; d++)
                    {
                        int[] g = Digits[s[d] - '0'];
                        for (int gy = 0; gy < 5; gy++)
                            for (int gx = 0; gx < 3; gx++)
                            {
                                if (((g[gy] >> (2 - gx)) & 1) == 0) continue;
                                for (int sy = 0; sy < sc; sy++)
                                    for (int sx = 0; sx < sc; sx++)
                                    {
                                        int x = -w / 2 + d * 4 * sc + gx * sc + sx;
                                        if (_uMirrored == true) x = -x;
                                        int y = 7 - gy * sc - sy;
                                        px[(H / 2 + y) * W + (cx + x + W) % W] = new Color32(25, 22, 20, 255);
                                    }
                            }
                    }
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        static readonly int[][] Digits =
        {
            new[] { 7, 5, 5, 5, 7 }, new[] { 2, 6, 2, 2, 7 }, new[] { 7, 1, 7, 4, 7 }, new[] { 7, 1, 7, 1, 7 }, new[] { 5, 5, 7, 1, 1 },
            new[] { 7, 4, 7, 1, 7 }, new[] { 7, 4, 7, 5, 7 }, new[] { 7, 1, 2, 2, 2 }, new[] { 7, 5, 7, 5, 7 }, new[] { 7, 5, 7, 1, 7 },
        };

        /// <summary>Would writing left-to-right along the sphere's u come out back to front, seen from outside? (Looked up from the mesh.)</summary>
        static bool Mirrored()
        {
            if (!_sphere.isReadable) return false;
            var v = _sphere.vertices; var uv = _sphere.uv;
            float sum = 0;
            for (int i = 0; i < v.Length; i++)
                if (Mathf.Abs(v[i].y) < 0.08f && v[i].z > 0.4f && uv[i].x > 0.05f && uv[i].x < 0.95f) sum += v[i].x * (uv[i].x - 0.5f);
            // seen from +z (outside), right is -x: u should grow toward -x
            return sum > 0;
        }

        /// <summary>Puts every ball where the table says (potted ones in their pocket's cup; a potted cue ball on the rail).</summary>
        void Place(bool roll = false)
        {
            for (int i = 0; i < 16; i++)
            {
                var b = sim.balls[i];
                Vector3 local;
                if (i == 0 && _inHand != 0xFF)
                {
                    _views[0].gameObject.SetActive(_inHand != MyId());
                    if (_inHand == MyId()) continue;
                    var body = NetGame.Instance != null ? NetGame.Instance.BodyOfPlayer(_inHand) : null;
                    var hand = body != null ? body.HandPosition(true) : null;
                    var who = NetGame.Instance != null ? NetGame.Instance.TransformOfPlayer(_inHand) : null;
                    var world = hand ?? (who != null ? who.position + Vector3.up * 1.0f + who.forward * 0.3f : transform.position + Vector3.up);
                    _views[0].position = world;
                    continue;
                }
                _views[i].gameObject.SetActive(true);
                if (!b.down) local = new Vector3((float)b.x, (float)(PoolSim.BED + PoolSim.R), (float)b.z);
                else if (i == 0)
                {
                    var (x, z) = PoolSim.RailSpot(b.pocket);
                    local = new Vector3((float)x, (float)(PoolSim.TOP + PoolSim.R), (float)z);
                }
                else
                {
                    // in the cup under the pocket, stacked round its bottom
                    var p = PoolSim.Pockets[b.pocket];
                    float a = b.order * 2.1f;
                    float ring = b.order == 0 ? 0 : 0.026f;
                    local = new Vector3((float)p.x + Mathf.Cos(a) * ring, (float)(PoolSim.BED - 0.147 + PoolSim.R) + (b.order / 3) * 0.045f + (b.order > 0 ? 0.01f : 0), (float)p.z + Mathf.Sin(a) * ring);
                }
                var t = _views[i];
                if (roll)
                {
                    var moved = local - _lastLocal[i];
                    moved.y = 0;
                    float dist = moved.magnitude;
                    if (dist > 1e-5f && dist < 0.5f)
                    {
                        var axis = Vector3.Cross(Vector3.up, moved / dist);
                        t.localRotation = Quaternion.AngleAxis(dist / (float)PoolSim.R * Mathf.Rad2Deg, axis) * t.localRotation;
                    }
                }
                t.localPosition = local;
                _lastLocal[i] = local;
            }
        }

        static byte MyId() => (byte)(NetGame.Instance != null && NetGame.Instance.InRoom ? NetGame.Instance.MyId : 0);

        // ------------------------------------------------------------------ every frame

        void Update()
        {
            using var tookHere = Hitches.Took("games");
            if (_rolling)
            {
                _accum += Mathf.Min(Time.deltaTime, 0.1f);
                int steps = (int)(_accum / 0.001);
                _accum -= steps * 0.001;
                _events.Clear();
                sim.Step(steps, _events);
                foreach (var e in _events) OnEvent(e);
                if (!sim.Moving) ShotOver();
            }
            Place(true);
            AimCue();
            HoldWhite();
            UpdateSign();
        }

        void OnEvent(PoolSim.Event e)
        {
            var at = transform.TransformPoint(new Vector3((float)e.x, (float)(PoolSim.BED + PoolSim.R), (float)e.z));
            switch (e.what)
            {
                case PoolSim.Hit.BallBall: if (e.speed > 0.03) Sounds.Play("click", at, Mathf.Clamp01((float)e.speed / 3f)); break;
                case PoolSim.Hit.Cushion: if (e.speed > 0.05) Sounds.Play("cushion", at, Mathf.Clamp01((float)e.speed / 4f)); break;
                case PoolSim.Hit.Pocket:
                    Sounds.Play("pocket", at, 0.8f);
                    if (e.a > 0) _pottedThisShot.Add(e.a);
                    if (e.a == 0 && _striker == MyId() && !NetGame.Headless) GamesHub.Hint("The cue ball went in: it's on the rail by the pocket. E picks it up, E again puts it where you want it.", 4f);
                    break;
            }
        }

        void ShotOver()
        {
            _rolling = false;
            // the light referee: the first ball potted after the break decides who has spots and who has stripes
            if (_spots == 0xFE && _stripes == 0xFE)
            {
                foreach (int n in _pottedThisShot)
                {
                    if (n == 8) continue;
                    if (PoolSim.IsSpot(n)) _spots = _striker; else _stripes = _striker;
                    Together.UI.Toasts.Tell("game", "Pool", _striker == MyId() ? (PoolSim.IsSpot(n) ? "You're on spots." : "You're on stripes.") : $"{GamesHub.NameOf(_striker)} is on {(PoolSim.IsSpot(n) ? "spots" : "stripes")}.", "pool:sides");
                    break;
                }
            }
            if (_pottedThisShot.Contains(8))
            {
                // the frame is over. Whoever potted the black with all their own balls down (and kept the white up) has
                // won it; potted too soon, or with the white, the other player has.
                bool spots = _spots == _striker, stripes = _stripes == _striker;
                bool cleared = (spots || stripes) && !sim.balls[0].down;
                if (cleared) for (int i = 1; i < 16; i++) if (i != 8 && PoolSim.IsSpot(i) == spots && !sim.balls[i].down) { cleared = false; break; }
                byte other = spots ? _stripes : stripes ? _spots : (byte)0xFE;
                byte winner = cleared ? _striker : other;
                string who = _striker == MyId() ? "You" : GamesHub.NameOf(_striker);
                Together.UI.Toasts.Tell("game", "Pool", winner == 0xFE || winner == 0xFF ? $"{who} potted the black."
                    : winner == _striker ? $"{who} potted the black and won the frame!" : $"{who} potted the black too soon: {(winner == MyId() ? "you win" : GamesHub.NameOf(winner) + " wins")} the frame.", "pool:black", 8f);
                if (winner != 0xFE && winner != 0xFF && Together.Cooking.Kitchen.Decides)
                    Together.Cooking.Wallet.Earn(GamesHub.NameOf(winner), other != 0xFE && other != 0xFF && other != _striker || winner != _striker ? 3f : 1f, "winning a frame of pool");
            }
            _pottedThisShot.Clear();
            Debug.Log($"[Pool] {Key}: shot over; down: {Down()}; spots {GamesHub.NameOf(_spots)}, stripes {GamesHub.NameOf(_stripes)}");
            if (_striker == MyId()) Share(NetGame.Everyone, "state");      // the striker has the last word
        }

        string Down()
        {
            var l = new List<string>();
            for (int i = 0; i < 16; i++) if (sim.balls[i].down) l.Add(i == 0 ? "cue ball" : i.ToString());
            return l.Count == 0 ? "nothing" : string.Join(" ", l);
        }

        // ------------------------------------------------------------------ the cue

        /// <summary>Is the cue ball on the cloth, the table still, and within reach of where I'm standing?</summary>
        bool InReach(Transform me)
        {
            if (sim.Moving || _rolling || _inHand != 0xFF || sim.balls[0].down) return false;
            var white = transform.TransformPoint(new Vector3((float)sim.balls[0].x, (float)(PoolSim.BED + PoolSim.R), (float)sim.balls[0].z));
            var d = white - me.position; d.y = 0;
            return d.magnitude < 1.55f && Mathf.Abs(white.y - me.position.y - 0.85f) < 0.6f;
        }

        void AimCue()
        {
            var me = Hands.Instance != null ? Hands.Instance.GetComponent<FirstPersonController>() : null;
            bool mine = me != null && Holder.Current != null && Holder.Current.IsCue && InReach(me.transform);      // (the AI's cue lines up too; she strikes through Strike)
            if (mine && _aiming != null && _aiming != this && _aiming.InReach(me.transform)) mine = false;      // (two tables side by side: the first one wins)
            if (!mine)
            {
                if (_aiming == this) { _aiming = null; Holder.CueLine = null; FirstPersonController.LookLocked = false; }
                if (_line != null) _line.enabled = false;
                _draw = 0;
                return;
            }
            _aiming = this;
            // aim: where I'm looking, flat on the table
            // (from the way I face, not the view: leaning over the table tips the view nearly straight down, and the
            // little that's left of its sideways direction swung about: the cue and her whole body shook)
            var fwd = transform.InverseTransformDirection(Quaternion.Euler(0, me.Yaw, 0) * Vector3.forward);
            fwd.y = 0;
            if (fwd.sqrMagnitude > 1e-4f) _aimLocal = fwd.normalized;
            bool free = !me.aiDriven && Cursor.lockState == CursorLockMode.Locked && !me.inputCaptured && !FirstPersonController.PointerMode;
            bool held = free && Controls.Held("fire");
            FirstPersonController.LookLocked = held;
            if (held)
            {
                float dy = Mouse.current != null ? Mouse.current.delta.ReadValue().y : 0;
                _draw = Mathf.Clamp(_draw - dy * 0.0007f, -0.02f, 0.3f);
                float v = (_draw - _lastDraw) / Mathf.Max(Time.deltaTime, 1e-4f);
                _drawSpeed = Mathf.Lerp(_drawSpeed, v, 0.5f);
                if (_draw <= 0 && _lastDraw > 0 && !_struckThisPress)
                {
                    // pushed through: the stroke's speed is the shot's
                    float speed = Mathf.Clamp(-_drawSpeed * 4.2f, 0.08f, (float)PoolSim.MaxSpeed);
                    _struckThisPress = true;
                    Strike(transform.TransformDirection(_aimLocal), speed);
                    _draw = 0;
                }
                _lastDraw = _draw;
            }
            else
            {
                _struckThisPress = false;
                _draw = Mathf.MoveTowards(_draw, 0, Time.deltaTime * 0.5f);
                _lastDraw = _draw;
                _drawSpeed = 0;
            }
            var whiteLocal = new Vector3((float)sim.balls[0].x, (float)(PoolSim.BED + PoolSim.R), (float)sim.balls[0].z);
            var dirW = transform.TransformDirection((_aimLocal + Vector3.down * 0.07f).normalized);
            var tip = transform.TransformPoint(whiteLocal) - dirW * ((float)PoolSim.R + 0.012f + Mathf.Max(0, _draw));
            Holder.CueLine = (tip, dirW);
            DrawAimLine(whiteLocal);
        }

        /// <summary>The faint line: from the cue ball to whatever it would meet first, and a short one showing where a ball it hits would go.</summary>
        void DrawAimLine(Vector3 whiteLocal)
        {
            if (NetGame.Headless) return;
            if (_line == null)
            {
                _line = new GameObject("Aim line").AddComponent<LineRenderer>();
                _line.transform.SetParent(transform, false);
                _line.useWorldSpace = false;
                _line.widthMultiplier = 0.0022f;
                var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                m.SetColor("_BaseColor", new Color(0.86f, 0.92f, 0.9f));
                _line.material = m;
                _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _line.numCapVertices = 2;
            }
            _line.enabled = true;
            double ox = whiteLocal.x, oz = whiteLocal.z, dx = _aimLocal.x, dz = _aimLocal.z;
            double R = PoolSim.R, best = 3.0;
            int hitBall = -1;
            for (int i = 1; i < 16; i++)
            {
                var b = sim.balls[i];
                if (b.down) continue;
                double px = b.x - ox, pz = b.z - oz;
                double along = px * dx + pz * dz;
                if (along <= 0) continue;
                double perp2 = px * px + pz * pz - along * along;
                if (perp2 > 4 * R * R) continue;
                double t = along - System.Math.Sqrt(4 * R * R - perp2);
                if (t < best) { best = t; hitBall = i; }
            }
            // or the cushion
            double tx = dx > 0 ? (PoolSim.L / 2 - R - ox) / dx : dx < 0 ? (-PoolSim.L / 2 + R - ox) / dx : 9;
            double tz = dz > 0 ? (PoolSim.W / 2 - R - oz) / dz : dz < 0 ? (-PoolSim.W / 2 + R - oz) / dz : 9;
            double wall = System.Math.Min(tx, tz);
            if (wall < best) { best = wall; hitBall = -1; }
            float y = (float)(PoolSim.BED + 0.002);
            var a = new Vector3((float)ox, y, (float)oz);
            var e = new Vector3((float)(ox + dx * best), y, (float)(oz + dz * best));
            if (hitBall > 0)
            {
                // the object ball heads off along the line between the two centres
                var ob = sim.balls[hitBall];
                var n = new Vector3((float)(ob.x - (ox + dx * best)), 0, (float)(ob.z - (oz + dz * best))).normalized;
                var obc = new Vector3((float)ob.x, y, (float)ob.z);
                _line.positionCount = 4;
                _line.SetPositions(new[] { a, e, obc, obc + n * 0.25f });
            }
            else
            {
                _line.positionCount = 2;
                _line.SetPositions(new[] { a, e });
            }
        }

        /// <summary>Hits the cue ball this way (a world direction, flattened onto the table) this hard (metres a second). Tells everyone.</summary>
        public bool Strike(Vector3 worldDir, float speed)
        {
            if (sim.Moving || _rolling || _inHand != 0xFF || sim.balls[0].down) return false;
            var d = transform.InverseTransformDirection(worldDir);
            d.y = 0;
            if (d.sqrMagnitude < 1e-6f) return false;
            d.Normalize();
            speed = Mathf.Clamp(speed, 0.05f, (float)PoolSim.MaxSpeed);
            byte me = MyId();
            var h = StateJson("strike");
            h["vx"] = (double)(d.x * speed); h["vz"] = (double)(d.z * speed); h["by"] = me;
            StartShot(me, (double)h["vx"], (double)h["vz"]);
            Send(NetGame.Everyone, h);
            Debug.Log($"[Pool] {Key}: I struck the cue ball at {speed:0.00} m/s");
            return true;
        }

        void StartShot(byte by, double vx, double vz)
        {
            // the second person to play gets whichever group the first didn't
            if (by != 0xFE)
            {
                if (_spots != 0xFE && _stripes == 0xFE && by != _spots) _stripes = by;
                else if (_stripes != 0xFE && _spots == 0xFE && by != _stripes) _spots = by;
            }
            _striker = by;
            _playedBy.Add(by);
            _pottedThisShot.Clear();
            sim.Strike(vx, vz);
            _rolling = true;
            _accum = 0;
            LastShotAt = Time.time;
            var at = transform.TransformPoint(new Vector3((float)sim.balls[0].x, (float)(PoolSim.BED + PoolSim.R), (float)sim.balls[0].z));
            Sounds.Play("strike", at, Mathf.Clamp01(Mathf.Sqrt((float)(vx * vx + vz * vz)) / 4f));
        }

        // ------------------------------------------------------------------ the cue ball in hand

        /// <summary>E on the cue ball: pick it up (if the table is still).</summary>
        public void PickWhite()
        {
            if (sim.Moving || _rolling) return;
            if (_inHand != 0xFF) { if (_inHand != MyId()) GamesHub.Hint("Someone has the cue ball.", 2f); return; }
            if (_whiteInMyHand != null) return;
            _inHand = MyId();
            _whiteInMyHand = this;
            var h = new JObject { ["t"] = Key, ["op"] = "pick", ["by"] = MyId() };
            Send(NetGame.Everyone, h);
            if (!NetGame.Headless) GamesHub.Hint("Look at the cloth where you want it and press E (or click) to put it down.", 3.5f);
            Debug.Log($"[Pool] {Key}: picked up the cue ball");
        }

        void HoldWhite()
        {
            if (_whiteInMyHand != this) { if (_ghost != null) _ghost.SetActive(false); return; }
            var me = Hands.Instance != null ? Hands.Instance.GetComponent<FirstPersonController>() : null;
            if (me == null) return;
            // where my view meets the cloth
            var o = transform.InverseTransformPoint(me.head.position);
            var d = transform.InverseTransformDirection(me.head.forward);
            float plane = (float)(PoolSim.BED + PoolSim.R);
            bool ok = d.y < -0.05f;
            if (ok)
            {
                float t = (plane - o.y) / d.y;
                var p = o + d * t;
                _whiteSpot = new Vector2(Mathf.Clamp(p.x, (float)(-PoolSim.L / 2 + PoolSim.R + 0.003), (float)(PoolSim.L / 2 - PoolSim.R - 0.003)),
                                         Mathf.Clamp(p.z, (float)(-PoolSim.W / 2 + PoolSim.R + 0.003), (float)(PoolSim.W / 2 - PoolSim.R - 0.003)));
            }
            if (NetGame.Headless) return;
            if (_ghost == null)
            {
                _ghost = new GameObject("Cue ball (in hand)");
                _ghost.transform.SetParent(transform, false);
                _ghost.transform.localScale = Vector3.one * (float)(PoolSim.R * 2);
                _ghost.AddComponent<MeshFilter>().sharedMesh = _sphere;
                _ghost.AddComponent<MeshRenderer>().sharedMaterial = _views[0].GetComponent<MeshRenderer>().sharedMaterial;
            }
            _ghost.SetActive(true);
            bool free = sim.FreeSpot(_whiteSpot.x, _whiteSpot.y);
            // hovering a little over the spot while it can't go there
            _ghost.transform.localPosition = new Vector3(_whiteSpot.x, plane + (free ? 0.004f : 0.03f), _whiteSpot.y);
            if (Controls.Down("fire") && Cursor.lockState == CursorLockMode.Locked) TryPlaceWhite();
        }

        GameObject _ghost;

        /// <summary>E (or a click) while I hold the cue ball: put it down where I'm looking on the cloth, if there's room.</summary>
        public static bool TryPlaceWhite()
        {
            var t = _whiteInMyHand;
            if (t == null) return false;
            return t.PlaceWhite(t._whiteSpot.x, t._whiteSpot.y);
        }

        public bool PlaceWhite(float x, float z)
        {
            if (_whiteInMyHand != this) return false;
            if (!sim.FreeSpot(x, z)) { GamesHub.Hint("There's no room for it there.", 1.5f); return true; }
            sim.Place(0, x, z);
            _inHand = 0xFF;
            _whiteInMyHand = null;
            if (_ghost != null) _ghost.SetActive(false);
            Share(NetGame.Everyone, "state");
            Sounds.Play("click", transform.TransformPoint(new Vector3(x, (float)PoolSim.BED, z)), 0.3f);
            Debug.Log($"[Pool] {Key}: put the cue ball down at {x:0.000}, {z:0.000}");
            return true;
        }

        /// <summary>For the AI and tests: the cue ball's spot on the cloth (table space), or null when it's off the cloth.</summary>
        public Vector2? WhiteOnCloth => sim.balls[0].down || _inHand != 0xFF ? (Vector2?)null : new Vector2((float)sim.balls[0].x, (float)sim.balls[0].z);
        public bool WhiteNeedsPlacing => sim.balls[0].down && _inHand == 0xFF;
        public bool Busy => _rolling || sim.Moving;
        public bool Holding => _whiteInMyHand == this;

        // ------------------------------------------------------------------ racking

        public void Use(FirstPersonController by)
        {
            if (TryPlaceWhite()) return;
            if (Time.time > _confirmUntil)
            {
                _confirmUntil = Time.time + 3f;
                GamesHub.Hint("Press E on the table again to rack the balls up (this starts a new game).", 3f);
                return;
            }
            _confirmUntil = 0;
            Rack();
        }

        /// <summary>A new game: the balls racked, the cue ball on its spot, nobody spots or stripes yet. Tells everyone.</summary>
        public void Rack()
        {
            if (_rolling) { sim.Step(100000, null); _rolling = false; }
            sim.Rack(Random.Range(1, int.MaxValue));
            _spots = _stripes = 0xFE;
            _inHand = 0xFF;
            if (_whiteInMyHand == this) _whiteInMyHand = null;
            _playedBy.Clear();
            for (int i = 0; i < 16; i++) _views[i].localRotation = Quaternion.Euler(Random.Range(0, 360f), Random.Range(0, 360f), 0);
            Place();
            Share(NetGame.Everyone, "state");
            Sounds.Play("rack", transform.position + Vector3.up * 0.9f, 0.8f);
            Debug.Log($"[Pool] {Key}: racked");
        }

        // ------------------------------------------------------------------ the sign over the table

        void MakeSign()
        {
            var go = new GameObject("Pool sign");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0, 1.45f, 0);
            _sign = go.AddComponent<TextMesh>();
            _sign.anchor = TextAnchor.MiddleCenter;
            _sign.alignment = TextAlignment.Center;
            _sign.fontSize = 48;
            _sign.characterSize = 0.0105f;
            var font = Resources.Load<Font>("Fredoka") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _sign.font = font;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            _sign.color = new Color(1f, 0.95f, 0.85f, 0.95f);
        }

        void UpdateSign()
        {
            if (_sign == null) return;
            var cam = Camera.main;
            bool show = cam != null && (cam.transform.position - transform.position).sqrMagnitude < 36f && _playedBy.Count > 0;
            _sign.gameObject.SetActive(show);
            if (!show) return;
            int spotsDown = 0, stripesDown = 0;
            for (int i = 1; i < 16; i++) if (sim.balls[i].down) { if (PoolSim.IsSpot(i)) spotsDown++; else if (PoolSim.IsStripe(i)) stripesDown++; }
            string Who(byte id) => id == 0xFE ? "?" : GamesHub.NameOf(id);
            string text = _spots == 0xFE && _stripes == 0xFE
                ? $"Spots or stripes: the first ball potted decides\n{spotsDown} spots, {stripesDown} stripes down"
                : $"Spots: {Who(_spots)} ({spotsDown}/7 down)\nStripes: {Who(_stripes)} ({stripesDown}/7 down)";
            if (sim.balls[8].down) text += "\nThe 8 ball is down";
            _sign.text = text;
            _sign.transform.rotation = Quaternion.LookRotation(_sign.transform.position - cam.transform.position);
        }

        public string Summary()
        {
            int spotsDown = 0, stripesDown = 0, onTable = 0;
            for (int i = 1; i < 16; i++) { if (sim.balls[i].down) { if (PoolSim.IsSpot(i)) spotsDown++; else if (PoolSim.IsStripe(i)) stripesDown++; } else onTable++; }
            return $"spots: {(_spots == 0xFE ? "nobody yet" : GamesHub.NameOf(_spots))} ({spotsDown} down), stripes: {(_stripes == 0xFE ? "nobody yet" : GamesHub.NameOf(_stripes))} ({stripesDown} down), {onTable} balls on the table, the 8 {(sim.balls[8].down ? "is down" : "is up")}, cue ball {(sim.balls[0].down ? "potted" : _inHand != 0xFF ? "in someone's hand" : "on the cloth")}";
        }

        public IEnumerable<byte> PlayedBy => _playedBy;

        // ------------------------------------------------------------------ network

        JObject StateJson(string op)
        {
            var b = new JArray();
            for (int i = 0; i < 16; i++)
            {
                var x = sim.balls[i];
                b.Add(new JArray(x.x, x.z, x.down ? 1 : 0, x.pocket, x.order));
            }
            var played = new JArray();
            foreach (var p in _playedBy) played.Add(p);
            return new JObject { ["t"] = Key, ["op"] = op, ["b"] = b, ["sp"] = _spots, ["st"] = _stripes, ["h"] = _inHand, ["pl"] = played };
        }

        void Share(byte to, string op) => Send(to, StateJson(op));

        void Send(byte to, JObject h)
        {
            var net = NetGame.Instance;
            if (net == null || !net.InRoom) return;
            net.SendEnvelope(to, "pool", h.ToString(Newtonsoft.Json.Formatting.None));
        }

        /// <summary>The host tells someone who just came in how this table stands.</summary>
        public void SendStateTo(byte id) => Share(id, "state");

        void ReadState(JObject h)
        {
            var b = (JArray)h["b"];
            if (b == null || b.Count != 16) return;
            var balls = new PoolSim.Ball[16];
            for (int i = 0; i < 16; i++)
            {
                var a = (JArray)b[i];
                double x = (double)a[0], z = (double)a[1];
                if (double.IsNaN(x) || double.IsNaN(z) || System.Math.Abs(x) > 1.2 || System.Math.Abs(z) > 0.7) return;
                balls[i] = new PoolSim.Ball { x = x, z = z, down = (int)a[2] != 0, pocket = Mathf.Clamp((int)a[3], 0, 5), order = Mathf.Clamp((int)a[4], 0, 15) };
            }
            sim.SetAll(balls);
            _spots = (byte)((int?)h["sp"] ?? 0xFE);
            _stripes = (byte)((int?)h["st"] ?? 0xFE);
            _inHand = (byte)((int?)h["h"] ?? 0xFF);
            if (_whiteInMyHand == this && _inHand != MyId()) _whiteInMyHand = null;
            if (h["pl"] is JArray pl) { _playedBy.Clear(); foreach (var p in pl) _playedBy.Add((byte)(int)p); }
        }

        public void OnMessage(byte from, JObject h)
        {
            switch ((string)h["op"])
            {
                case "strike":
                    if (_rolling) sim.Step(100000, null);      // (a late shot of mine still running: finish it first)
                    ReadState(h);
                    StartShot(from, (double)h["vx"], (double)h["vz"]);
                    break;
                case "state":
                    _rolling = false;
                    ReadState(h);
                    Place();
                    break;
                case "pick":
                    _inHand = from;
                    break;
            }
        }

        /// <summary>Someone left the room: if they had the cue ball, it goes back where it was.</summary>
        public void Forget(byte id)
        {
            if (_inHand == id) { _inHand = 0xFF; Place(); }
        }
    }

    /// <summary>The cue ball: E on it picks it up.</summary>
    public class CueBall : MonoBehaviour, IUsable
    {
        public PoolTable table;
        public void Use(FirstPersonController by) { if (!PoolTable.TryPlaceWhite()) table.PickWhite(); }
    }
}
