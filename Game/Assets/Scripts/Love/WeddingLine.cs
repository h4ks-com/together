using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Together.Net;
using UnityEngine;

namespace Together.Love
{
    /// <summary>
    /// Where a wedding is set, a line of socks is strung up at the spot: little socks in the two's own colors and
    /// their pattern, pegged to a cord between two poles. It stands behind whoever says the words; where there is no
    /// room there, along one side of the two; and where there is no room at all it is left out. It is there from the
    /// moment the wedding is set until a few minutes after it, in every game that draws, so everyone can see where a
    /// wedding will be. It is only something to look at: nobody bumps into it. (My own addition, not asked for: the
    /// spot had nothing to show for itself.)
    /// </summary>
    public static class WeddingLine
    {
        /// <summary>How long it stays up after the wedding is over or put off (tests shorten it).</summary>
        public static float Linger = 240f;
        // made when I come this near, taken down again when I am this far (the ground far away has nothing to stand it on)
        const float Near = 140f, Far = 220f;
        // and this near, a line that is up is looked at again every few seconds: has something come to stand in it?
        const float Sure = 40f;
        /// <summary>How many times a line has been put up again because its room was gone (tests read it).</summary>
        public static int Rehung;
        // one sock on the line: a shin's worth of sock is this many metres (a sock a hand long, not a real one's size)
        const float Size = 0.36f, Apart = 0.36f;
        // the flat sock, in shins: its leg, the turn at the heel, its foot, how wide it lies, how thick
        const float LegLong = 0.62f, Turn = 0.16f, FootLong = 0.46f, Wide = 0.26f, Thick = 0.035f;
        static readonly SockFit.Layout Lay = new SockFit.Layout
        {
            total = LegLong + Turn * Mathf.PI * 0.5f + FootLong, toe = 0.13f, heelAt = FootLong + Turn * Mathf.PI * 0.25f, heelLong = 0.14f,
            cuffFrom = LegLong + Turn * Mathf.PI * 0.5f + FootLong - 0.12f, around = 2f * Wide,
        };

        sealed class Line
        {
            public Vector3 spot; public string paint; public GameObject go; public float goneAt = -1f, triedAt = -1e9f, lookedAt = -1e9f; public Stand at; public string why;
            public Transform[] socks; public Quaternion[] rest; public float[] phase; public MeshRenderer[][] wears = { null, null };
            public readonly Material[] cloth = new Material[2]; public readonly Texture2D[] tex = new Texture2D[2];
            public readonly Task<Color32[]>[] painting = new Task<Color32[]>[2];
            public readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();
        }
        static readonly Dictionary<string, Line> _lines = new Dictionary<string, Line>();
        static readonly HashSet<string> _set = new HashSet<string>(); static readonly List<string> _gone = new List<string>();
        static float _at;
        static Mesh _sock, _box, _post, _ball; static Material _wood, _cord;

        /// <summary>How many lines there are, and how many socks hang on one couple's (tests read these).</summary>
        public static int Count => _lines.Count;
        public static int SocksOn(string a, string b) => _lines.TryGetValue(a + "|" + b, out var l) && l.go != null && l.socks != null ? l.socks.Length : 0;
        public static bool Painted(string a, string b) => _lines.TryGetValue(a + "|" + b, out var l) && l.cloth[0] != null && l.cloth[1] != null;
        public static Vector3? MiddleOf(string a, string b) => _lines.TryGetValue(a + "|" + b, out var l) && l.go != null ? l.go.transform.position : (Vector3?)null;
        /// <summary>A place along the straight line between the tops of its two poles (0 at one, 1 at the other).</summary>
        public static Vector3? CordAt(string a, string b, float t) => _lines.TryGetValue(a + "|" + b, out var l) && l.go != null ? Vector3.Lerp(l.at.footA, l.at.footB, t) + Vector3.up * l.at.tall : (Vector3?)null;
        /// <summary>Why there is no line for these two, when there is none for want of room.</summary>
        public static string WhyNot(string a, string b) => _lines.TryGetValue(a + "|" + b, out var l) ? l.why : null;

        /// <summary>Every frame, in every game.</summary>
        public static void Tick()
        {
            if (NetGame.Headless) return;
            Sway();
            if (Time.unscaledTime < _at) return;
            _at = Time.unscaledTime + 0.5f;
            var me = Media.Radio.LocalPlayer();
            _set.Clear();
            foreach (var c in Hearts.Couples)
            {
                if (c == null || c.wedding == null || !c.wedding.set) continue;
                string key = c.a + "|" + c.b; _set.Add(key);
                Vector3 spot = c.wedding.Spot;
                string paint = (SockLook.Known(c.sock) ? c.sock : SockLook.First) + "|" + c.ColorA + "|" + c.ColorB;
                if (_lines.TryGetValue(key, out var line) && (line.spot - spot).sqrMagnitude > 0.04f) { Down(line); _lines.Remove(key); line = null; }      // (set somewhere else)
                if (line == null) _lines[key] = line = new Line { spot = spot };
                line.goneAt = -1f;
                if (me == null) continue;
                float far = Flat(me.transform.position, spot);
                if (line.go == null && far < Near && Time.unscaledTime - line.triedAt > (line.why == null ? 5f : 10f)) { line.triedAt = Time.unscaledTime; Up(line); }
                else if (line.go != null && far > Far) Strike(line);
                else if (line.go != null && far < Sure && Time.unscaledTime - line.lookedAt > 5f)
                {
                    // near enough for everything round it to be there: does it still have its room? If not it is put up again, where there is
                    line.lookedAt = Time.unscaledTime;
                    string wrong = Unfit(line.at);
                    if (wrong == null && !line.at.floored && Floor(line.spot, line.spot.y) != null) wrong = "the ground under it is there now";
                    if (wrong != null) { Debug.Log($"[Wedding] the line of socks is put up again: {wrong}"); Strike(line); line.triedAt = Time.unscaledTime; Up(line); Rehung++; }
                }
                if (line.go != null && line.paint != paint) { line.paint = paint; Paint(line, c); }
            }
            // over, put off, or parted: it stays a little while, then it is taken down
            _gone.Clear();
            foreach (var kv in _lines)
            {
                if (_set.Contains(kv.Key)) continue;
                if (kv.Value.goneAt < 0f) kv.Value.goneAt = Time.unscaledTime + Linger;
                else if (Time.unscaledTime >= kv.Value.goneAt) _gone.Add(kv.Key);
            }
            foreach (string key in _gone) { Down(_lines[key]); _lines.Remove(key); }
        }

        static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }
        static bool Somebody(Collider c) => c == null || c.GetComponentInParent<CharacterController>() != null || c.GetComponentInParent<Avatars.AvatarBody>() != null || c.GetComponentInParent<Rigidbody>() != null;
        static string Named(Collider c) { var t = c.transform; string s = t.name; for (int i = 0; i < 2 && t.parent != null; i++) { t = t.parent; s = t.name + "/" + s; } return "\"" + s + "\""; }

        // ---- finding room for it. Nothing is worked out from one look along a line (a roof seen from underneath is not
        // seen at all that way): a place is tried, and the space the thing would fill is free or it is not.

        static readonly RaycastHit[] _hits = new RaycastHit[24];
        static readonly Collider[] _over = new Collider[24];
        // what is looked for: everything a ray is meant to find (not the layer kept for what rays must pass through)
        const int Solid = Physics.DefaultRaycastLayers;
        // how far from the spot it may stand (the farthest first; whoever says the words stands 1.8 m from the two, and
        // it is never nearer than that), how far out to each side a pole may stand, how tall a pole may be
        static readonly float[] Backs = { 2.7f, 2.2f }, Reaches = { 1.75f, 1.45f, 1.15f, 0.85f, 0.55f }, Talls = { 2.25f, 2.0f, 1.75f, 1.55f };
        // from the top of a pole down to the toes of the socks where they hang lowest
        const float Drop = 0.6f;

        /// <summary>The floor under a place, nearest to a height (not the heads of people standing there, nor the floor of
        /// the storey below; and where a table stands, the floor under it, not its top).</summary>
        static Vector3? Floor(Vector3 at, float nearY)
        {
            int n = Physics.RaycastNonAlloc(new Vector3(at.x, nearY + 2.2f, at.z), Vector3.down, _hits, 4.4f, Solid, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; Vector3? found = null;
            for (int i = 0; i < n; i++)
            {
                var h = _hits[i];
                if (Somebody(h.collider) || h.normal.y < 0.5f) continue;
                float d = Mathf.Abs(h.point.y - nearY);
                if (d < best) { best = d; found = h.point; }
            }
            return found;
        }
        /// <summary>What is in the upright round space of a pole this tall (its knob too) standing at a place, if anything is. People don't count.</summary>
        static Collider InPole(Vector3 foot, float tall)
        {
            int n = Physics.OverlapCapsuleNonAlloc(foot + Vector3.up * 0.22f, foot + Vector3.up * tall, 0.09f, _over, Solid, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!Somebody(_over[i])) return _over[i];
            return null;
        }
        /// <summary>What is in a box lying from one place to another, this much above and below that line and to either side of it, if anything is.</summary>
        static Collider InBox(Vector3 a, Vector3 b, float halfHigh, float halfWide)
        {
            Vector3 along = b - a; float far = along.magnitude;
            if (far < 0.02f || halfHigh <= 0f) return null;
            int n = Physics.OverlapBoxNonAlloc((a + b) * 0.5f, new Vector3(halfWide, halfHigh, far * 0.5f), _over, Quaternion.LookRotation(along / far, Vector3.up), Solid, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!Somebody(_over[i])) return _over[i];
            return null;
        }
        /// <summary>What is in the space where the cord and its socks hang between two poles, if anything is.</summary>
        static Collider InHang(Vector3 footA, Vector3 footB, float tall)
        {
            Vector3 a = footA + Vector3.up * (tall - Drop * 0.5f), b = footB + Vector3.up * (tall - Drop * 0.5f), dir = (b - a).normalized;
            return InBox(a + dir * 0.12f, b - dir * 0.12f, Drop * 0.5f, 0.05f);
        }

        /// <summary>Where a line stands: the middle of it on the ground, the feet of its two poles, how tall they are,
        /// how far behind the spot it is, and whether there was any floor to be found at the spot at all.</summary>
        struct Stand { public Vector3 mid, footA, footB, fwd; public float tall, back; public bool floored; public string side; }
        struct PoleAt { public bool ok; public Vector3 foot; public float tall; public Collider inIt; }

        /// <summary>A pole at a place: on the floor there (near the height of the floor in the middle: not down a drop,
        /// not up on another storey), and as tall as it has room to be.</summary>
        static PoleAt Pole(Vector3 at, float floorY, bool floored)
        {
            var p = new PoleAt { foot = new Vector3(at.x, floorY, at.z) };
            if (floored)
            {
                var f = Floor(at, floorY);
                if (f == null || Mathf.Abs(f.Value.y - floorY) > 0.7f) return p;
                p.foot = f.Value;
            }
            foreach (float h in Talls)
            {
                p.inIt = InPole(p.foot, h);
                if (p.inIt == null) { p.ok = true; p.tall = h; return p; }
            }
            return p;
        }

        static readonly PoleAt[] _poleA = new PoleAt[5], _poleB = new PoleAt[5];
        /// <summary>Where the line can stand for a wedding at this spot: behind whoever says the words if there is room
        /// there; if not, along one side of the two (never between them and the one who marries them, never before the
        /// guests). The widest and tallest that has its room. False when there is no room for it; and then why.</summary>
        static bool Place(Vector3 spot, out Stand best, out string why)
        {
            best = default; why = null;
            var under = Floor(spot, spot.y);
            Vector3 ground = under ?? spot; bool floored = under != null;
            // how much room there is over the two themselves: the way from them to the line is looked along as high as that
            // (so the top of a doorway is a wall to it, and under a low roof it is not asked for more height than there is)
            float over = 0f;
            foreach (float h in Talls) if (h >= 1.75f && InPole(ground, h) == null) { over = h; break; }
            if (over <= 0f) { why = $"no room over the spot itself ({Named(InPole(ground, 1.75f))})"; return false; }
            float score = 0f; var notes = new System.Text.StringBuilder();
            // (the wedding stands one way always: the two side by side east and west, the words said from the north of them, the guests to the south)
            Toward(ground, floored, over, Vector3.forward, Vector3.right, "behind", ref score, ref best, notes);
            if (score <= 0f)
            {
                Toward(ground, floored, over, Vector3.right, Vector3.back, "east of", ref score, ref best, notes);
                Toward(ground, floored, over, Vector3.left, Vector3.forward, "west of", ref score, ref best, notes);
            }
            if (score > 0f) return true;
            why = notes.Length > 0 ? notes.ToString().TrimEnd(' ', ';') : "no room";
            return false;
        }

        /// <summary>The best place for it to one side of the spot (fwd: away from the two; right: along the line), if it is better than what is had already.</summary>
        static void Toward(Vector3 ground, bool floored, float over, Vector3 fwd, Vector3 right, string side, ref float score, ref Stand best, System.Text.StringBuilder notes)
        {
            foreach (float back in Backs)
            {
                Vector3 mid = ground + fwd * back;
                if (floored)
                {
                    var f = Floor(mid, ground.y);
                    if (f == null || Mathf.Abs(f.Value.y - ground.y) > 1.2f) { notes.Append($"{back:0.0} m {side} it: no floor; "); continue; }
                    mid = f.Value;
                }
                float low = 0.95f, high = over - 0.1f;
                var between = InBox(ground + fwd * 0.45f + Vector3.up * ((low + high) * 0.5f), mid + Vector3.up * ((low + high) * 0.5f), (high - low) * 0.5f, 0.08f);
                if (between != null) { notes.Append($"{back:0.0} m {side} it: {Named(between)} is between; "); continue; }
                int canA = 0, canB = 0;
                for (int i = 0; i < Reaches.Length; i++)
                {
                    _poleA[i] = Pole(mid - right * Reaches[i], mid.y, floored); _poleB[i] = Pole(mid + right * Reaches[i], mid.y, floored);
                    if (_poleA[i].ok) canA++; if (_poleB[i].ok) canB++;
                }
                if (canA == 0 || canB == 0)
                {
                    var p = canA == 0 ? _poleA[Reaches.Length - 1] : _poleB[Reaches.Length - 1];
                    notes.Append($"{back:0.0} m {side} it: no place for a pole at one end ({(p.inIt != null ? Named(p.inIt) + " is there" : "no floor there")}); ");
                    continue;
                }
                Collider across = null; bool any = false;
                for (int i = 0; i < Reaches.Length; i++)
                    for (int j = 0; j < Reaches.Length; j++)
                    {
                        var a = _poleA[i]; var b = _poleB[j];
                        if (!a.ok || !b.ok || Mathf.Abs(a.foot.y - b.foot.y) > 0.6f) continue;
                        float tall = Mathf.Min(a.tall, b.tall), wide = Reaches[i] + Reaches[j];
                        // (wider is better, taller is better still: over everybody's head if it can be; and farther off, a little)
                        float s = wide + 2f * (tall - Talls[Talls.Length - 1]) + 0.15f * back - 0.02f * Mathf.Abs(i - j);
                        if (s <= score) continue;
                        var hit = InHang(a.foot, b.foot, tall);
                        if (hit != null) { across = hit; continue; }
                        score = s; any = true;
                        best = new Stand { mid = mid, footA = a.foot, footB = b.foot, tall = tall, back = back, floored = floored, fwd = fwd, side = side };
                    }
                if (!any && across != null) notes.Append($"{back:0.0} m {side} it: {Named(across)} is across where it would hang; ");
                if (any && best.tall >= Talls[0] && Vector3.Distance(best.footA, best.footB) >= 2f * Reaches[0] - 0.01f) return;      // (all it could ever be: look no further)
            }
        }

        /// <summary>What is wrong with a line standing so, or null when it has its room: its poles' places free and on
        /// their floor, nothing across the cord or the socks. (A line put up from far off stood where the walls round it
        /// were not yet there to be found; and things are moved in a house.) More room than it has doesn't count: it
        /// stays as it is. It is the same measure it was put up by, so a line is never put up only to be taken down.</summary>
        static string Unfit(Stand s)
        {
            foreach (var foot in new[] { s.footA, s.footB })
            {
                if (s.floored) { var f = Floor(foot, foot.y); if (f == null || Mathf.Abs(f.Value.y - foot.y) > 0.3f) return "the floor under a pole is gone"; }
                var inIt = InPole(foot, s.tall);
                if (inIt != null) return $"{Named(inIt)} is where a pole stands";
            }
            var across = InHang(s.footA, s.footB, s.tall);
            return across != null ? $"{Named(across)} is across where it hangs" : null;
        }

        /// <summary>Puts the line up: two poles, the cord between them, the socks on it. False if there is no room for it here.</summary>
        static bool Up(Line line)
        {
            if (!Place(line.spot, out var s, out string why))
            {
                if (line.why != why) { line.why = why; Debug.Log($"[Wedding] no line of socks at {line.spot}: {why}"); }      // (said once, for whoever reads the log)
                return false;
            }
            line.at = s; line.why = null;
            Vector3 fwd = s.fwd, mid = s.mid, footA = s.footA, footB = s.footB; float tall = s.tall, back = s.back;
            Vector3 topA = footA + Vector3.up * tall, topB = footB + Vector3.up * tall;
            float span = Vector3.Distance(topA, topB), sag = Mathf.Min(0.24f, 0.075f * span);
            Vector3 Cord(float t) => Vector3.Lerp(topA, topB, t) - Vector3.up * (sag * 4f * t * (1f - t));

            Meshes();
            var root = new GameObject("wedding sock line"); root.transform.position = mid;
            line.go = root;
            GameObject Thing(string name, Mesh mesh, Material mat, Vector3 at, Quaternion turn, Vector3 size)
            {
                var g = new GameObject(name); g.transform.SetParent(root.transform, false);
                g.transform.position = at; g.transform.rotation = turn; g.transform.localScale = size;
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
                return g;
            }
            foreach (var (foot, top) in new[] { (footA, topA), (footB, topB) })
            {
                Thing("pole", _post, _wood, (foot + top) * 0.5f, Quaternion.identity, new Vector3(0.055f, tall * 0.5f, 0.055f));
                Thing("knob", _ball, _wood, top + Vector3.up * 0.03f, Quaternion.identity, Vector3.one * 0.095f);
            }
            // the cord: a thin round thing along its hang
            {
                const int along = 20, round = 6; const float thick = 0.007f;
                var vs = new List<Vector3>(); var ns = new List<Vector3>(); var tr = new List<int>();
                for (int i = 0; i <= along; i++)
                {
                    float t = i / (float)along; Vector3 p = Cord(t), dir = (Cord(Mathf.Min(1f, t + 0.02f)) - Cord(Mathf.Max(0f, t - 0.02f))).normalized;
                    Vector3 a = Vector3.Cross(dir, fwd).normalized, b = Vector3.Cross(dir, a);
                    for (int k = 0; k < round; k++) { float th = k / (float)round * Mathf.PI * 2f; Vector3 n = a * Mathf.Cos(th) + b * Mathf.Sin(th); vs.Add(p - mid + n * thick); ns.Add(n); }
                }
                for (int i = 0; i < along; i++)
                    for (int k = 0; k < round; k++)
                    {
                        int a = i * round + k, b = i * round + (k + 1) % round, c = a + round, d = b + round;
                        tr.Add(a); tr.Add(b); tr.Add(c); tr.Add(b); tr.Add(d); tr.Add(c);
                    }
                var cord = new Mesh { name = "wedding cord" };
                cord.SetVertices(vs); cord.SetNormals(ns); cord.SetTriangles(tr, 0); cord.RecalculateBounds();
                line.made.Add(cord);
                Thing("cord", cord, _cord, mid, Quaternion.identity, Vector3.one);
            }
            // the socks, hung by their cuffs: turn about (one's toe to the left, the next one's to the right), one of each color in turn
            int count = Mathf.Clamp(Mathf.FloorToInt((span - 0.3f) / Apart), 2, 12);
            line.socks = new Transform[count]; line.rest = new Quaternion[count]; line.phase = new float[count];
            var wears = new[] { new List<MeshRenderer>(), new List<MeshRenderer>() };
            for (int i = 0; i < count; i++)
            {
                float t = 0.5f + (i - (count - 1) * 0.5f) * Apart / span;
                Vector3 p = Cord(t);
                var turn = Quaternion.LookRotation((i & 1) == 0 ? fwd : -fwd, Vector3.up);
                var sock = Thing("sock", _sock, null, p - Vector3.up * 0.012f, turn, Vector3.one * Size);
                var draws = sock.GetComponent<MeshRenderer>(); draws.enabled = false;      // (not seen until it is painted)
                wears[i & 1].Add(draws);
                line.socks[i] = sock.transform; line.rest[i] = turn; line.phase[i] = i * 1.7f + (line.spot.x + line.spot.z) * 0.37f;
                Thing("peg", _box, _wood, p + Vector3.up * 0.004f, turn, new Vector3(0.013f, 0.05f, 0.022f));
            }
            line.wears[0] = wears[0].ToArray(); line.wears[1] = wears[1].ToArray();
            line.paint = null;
            Debug.Log($"[Wedding] a line of {count} socks is up, {span:0.0} m long, {tall:0.00} m high, {back:0.0} m {s.side} the spot");
            return true;
        }

        /// <summary>The socks' pictures: one in each one's color with the other's as its second, like the socks they wear.</summary>
        static void Paint(Line line, Hearts.Couple c)
        {
            string pattern = SockLook.Known(c.sock) ? c.sock : SockLook.First;
            Color a = SockLook.Parse(c.ColorA, Color.white), b = SockLook.Parse(c.ColorB, Color.gray);
            line.painting[0] = Task.Run(() => SockLook.Pixels(pattern, a, b, Lay));
            line.painting[1] = Task.Run(() => SockLook.Pixels(pattern, b, a, Lay));
        }

        /// <summary>They swing a little, each in its own time; and a picture that has been painted is put on.</summary>
        static void Sway()
        {
            if (_lines.Count == 0) return;
            float now = Time.time;
            foreach (var line in _lines.Values)
            {
                if (line.go == null) continue;
                for (int k = 0; k < 2; k++)
                {
                    var job = line.painting[k];
                    if (job == null || !job.IsCompleted) continue;
                    line.painting[k] = null;
                    if (job.Status != TaskStatus.RanToCompletion || job.Result == null) continue;
                    var old = line.tex[k];
                    line.tex[k] = SockLook.Picture(job.Result);
                    if (line.cloth[k] == null) { line.cloth[k] = Socks.Cloth(line.tex[k]); line.cloth[k].SetFloat("_Cull", 0f); } else line.cloth[k].SetTexture("_BaseMap", line.tex[k]);
                    if (old != null) UnityEngine.Object.Destroy(old);
                    if (line.wears[k] != null) foreach (var r in line.wears[k]) if (r != null) { r.sharedMaterial = line.cloth[k]; r.enabled = true; }
                }
                if (line.socks == null) continue;
                for (int i = 0; i < line.socks.Length; i++)
                {
                    if (line.socks[i] == null) continue;
                    float ph = line.phase[i];
                    line.socks[i].rotation = line.rest[i] * Quaternion.Euler(Mathf.Sin(now * 1.5f + ph) * 6f + Mathf.Sin(now * 0.47f + ph * 0.6f) * 3f, 0f, Mathf.Sin(now * 1.1f + ph * 1.3f) * 3.5f);
                }
            }
        }

        /// <summary>The things are taken away (I am far off); the line is put up again when I come back.</summary>
        static void Strike(Line line)
        {
            if (line.go != null) UnityEngine.Object.Destroy(line.go);
            foreach (var o in line.made) if (o != null) UnityEngine.Object.Destroy(o);
            line.made.Clear();
            for (int k = 0; k < 2; k++)
            {
                if (line.cloth[k] != null) UnityEngine.Object.Destroy(line.cloth[k]);
                if (line.tex[k] != null) UnityEngine.Object.Destroy(line.tex[k]);
                line.cloth[k] = null; line.tex[k] = null; line.painting[k] = null; line.wears[k] = null;
            }
            line.go = null; line.socks = null; line.paint = null;
        }
        static void Down(Line line) => Strike(line);

        static void Meshes()
        {
            if (_sock == null) _sock = FlatSock();
            // (made here, each a unit across and the post two tall like the stock ones: nothing is asked of the build that it may not have)
            if (_box == null) _box = Round(4, 1, 0.5f, true);
            if (_post == null) _post = Round(12, 1, 1f, false);
            if (_ball == null) _ball = Round(12, 8, 0.5f, false, true);
            Material Mat(string name, Color c)
            {
                var m = new Material(Shader.Find("Together/Painted") ?? Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
                return m;
            }
            if (_wood == null) _wood = Mat("wedding pole", new Color(0.52f, 0.36f, 0.23f));
            if (_cord == null) _cord = Mat("wedding cord", new Color(0.93f, 0.89f, 0.78f));
        }

        /// <summary>A thing with so many sides round an upright middle line, half a unit out from it: a post (two rings,
        /// flat ends), a box (four sides, square), a ball (rings from the bottom to the top).</summary>
        static Mesh Round(int sides, int rings, float half, bool square, bool ball = false)
        {
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var tr = new List<int>();
            float turn = square ? Mathf.PI / sides : 0f, out_ = square ? 0.5f / Mathf.Cos(Mathf.PI / sides) : 0.5f;
            if (ball)
            {
                for (int i = 0; i <= rings; i++)
                {
                    float lat = -Mathf.PI * 0.5f + Mathf.PI * i / rings, y = Mathf.Sin(lat) * 0.5f, r = Mathf.Cos(lat) * 0.5f;
                    for (int k = 0; k <= sides; k++) { float th = k / (float)sides * Mathf.PI * 2f; var p = new Vector3(Mathf.Cos(th) * r, y, Mathf.Sin(th) * r); vs.Add(p); ns.Add(p.normalized); }
                }
                for (int i = 0; i < rings; i++)
                    for (int k = 0; k < sides; k++)
                    {
                        int a = i * (sides + 1) + k, b = a + 1, c = a + sides + 1, d = c + 1;
                        tr.Add(a); tr.Add(c); tr.Add(b); tr.Add(b); tr.Add(c); tr.Add(d);
                    }
            }
            else
            {
                // the sides (each with its own points when it is a box, so its faces are flat)
                for (int k = 0; k < sides; k++)
                {
                    float a0 = turn + k / (float)sides * Mathf.PI * 2f, a1 = turn + (k + 1) / (float)sides * Mathf.PI * 2f;
                    Vector3 p0 = new Vector3(Mathf.Cos(a0) * out_, 0f, Mathf.Sin(a0) * out_), p1 = new Vector3(Mathf.Cos(a1) * out_, 0f, Mathf.Sin(a1) * out_);
                    Vector3 n0 = square ? (p0 + p1).normalized : p0.normalized, n1 = square ? n0 : p1.normalized;
                    int at = vs.Count;
                    vs.Add(p0 - Vector3.up * half); vs.Add(p1 - Vector3.up * half); vs.Add(p0 + Vector3.up * half); vs.Add(p1 + Vector3.up * half);
                    ns.Add(n0); ns.Add(n1); ns.Add(n0); ns.Add(n1);
                    tr.Add(at); tr.Add(at + 2); tr.Add(at + 1); tr.Add(at + 1); tr.Add(at + 2); tr.Add(at + 3);
                }
                // the two ends
                foreach (float end in new[] { -1f, 1f })
                {
                    int mid = vs.Count; vs.Add(Vector3.up * (half * end)); ns.Add(Vector3.up * end);
                    for (int k = 0; k <= sides; k++) { float a = turn + k / (float)sides * Mathf.PI * 2f; vs.Add(new Vector3(Mathf.Cos(a) * out_, half * end, Mathf.Sin(a) * out_)); ns.Add(Vector3.up * end); }
                    for (int k = 0; k < sides; k++) { if (end > 0f) { tr.Add(mid); tr.Add(mid + 2 + k); tr.Add(mid + 1 + k); } else { tr.Add(mid); tr.Add(mid + 1 + k); tr.Add(mid + 2 + k); } }
                }
            }
            var m = new Mesh { name = ball ? "wedding knob" : square ? "wedding peg" : "wedding pole" };
            m.SetVertices(vs); m.SetNormals(ns); m.SetTriangles(tr, 0); m.RecalculateBounds();
            return m;
        }

        /// <summary>A sock with nobody in it, lying flat as it hangs by its cuff: the leg straight down, the foot turned
        /// out to one side. One unit is a shin; it hangs from where its cuff's middle is. Its picture is laid on it the
        /// way a worn sock's is: round it, the front in the middle; from the toe at the bottom to the cuff's edge.</summary>
        static Mesh FlatSock()
        {
            const int round = 14, rings = 34;
            float arc = Turn * Mathf.PI * 0.5f, total = LegLong + arc + FootLong;
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
            for (int i = 0; i <= rings; i++)
            {
                float s = i / (float)rings * total;      // from the cuff down
                Vector2 mid, front;
                if (s < LegLong) { mid = new Vector2(0f, -s); front = new Vector2(1f, 0f); }
                else if (s < LegLong + arc) { float a = (s - LegLong) / Turn; mid = new Vector2(Turn - Turn * Mathf.Cos(a), -LegLong - Turn * Mathf.Sin(a)); front = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); }
                else { float f = s - LegLong - arc; mid = new Vector2(Turn + f, -LegLong - Turn); front = new Vector2(0f, 1f); }
                float left = total - s, taper = left < 0.11f ? Mathf.Sqrt(Mathf.Clamp01(left / 0.11f) * 0.93f + 0.07f) : 1f;
                for (int k = 0; k <= round; k++)
                {
                    float th = -Mathf.PI + k / (float)round * Mathf.PI * 2f;
                    float c = Mathf.Cos(th), sn = Mathf.Sin(th);
                    vs.Add(new Vector3(mid.x + front.x * c * Wide * 0.5f * taper, mid.y + front.y * c * Wide * 0.5f * taper, sn * Thick * 0.5f * taper));
                    ns.Add(new Vector3(front.x * c * Thick, front.y * c * Thick, sn * Wide).normalized);
                    uv.Add(new Vector2(k / (float)round, 1f - s / total));
                }
            }
            for (int i = 0; i < rings; i++)
                for (int k = 0; k < round; k++)
                {
                    int a = i * (round + 1) + k, b = a + 1, c = a + round + 1, d = c + 1;
                    tr.Add(a); tr.Add(b); tr.Add(c); tr.Add(b); tr.Add(d); tr.Add(c);      // (facing out)
                }
            var m = new Mesh { name = "a sock on the line" };
            m.SetVertices(vs); m.SetNormals(ns); m.SetUVs(0, uv); m.SetTriangles(tr, 0); m.RecalculateBounds();
            return m;
        }
    }
}
