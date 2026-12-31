using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Together.Build;
using Together.Fly;
using Together.Town;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// The tunnels of the Deep Road, made as one goes: forty meters at a time, the stretches one can see from where one is.
    /// A tunnel is lined as the land above it builds: glazed tile under the city, brick under the Downs, blue rock in the
    /// snow, red banded stone, black stone with fire in its joints, timber in the woods. Where two tunnels part they are one
    /// hall until each has its own walls. The lamps' light is painted into it (there are 58 km of them).
    /// </summary>
    public sealed class DeepTubes : MonoBehaviour
    {
        const float Long = 40f, Ring = 2.5f, R = Deep.TubeHalf, Spring = Deep.Spring, Bed = Deep.Bed, LampEvery = 20f; const int PerChunk = 16, Arc = 12;
        sealed class Bit { public GameObject go; public Mesh mesh, solid; public MeshCollider stand; public float used; public Task<Made> making; public Vector3 mid; }
        sealed class Made { public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public List<Color> c = new List<Color>(); public List<int> t = new List<int>(); public List<Vector3> sv = new List<Vector3>(); public List<int> st = new List<int>(); }
        readonly Dictionary<long, Bit> _bits = new Dictionary<long, Bit>(); Material _mat; float _next; readonly HashSet<long> _want = new HashSet<long>(); float[][] _along;
        /// <summary>For the test: how many stretches stand, and whether one is there round a spot.</summary>
        /// <summary>Is any stretch still being made?</summary>
        public bool Busy { get { foreach (var b in _bits.Values) if (b.making != null) return true; return false; } }
        public int Standing => _bits.Count; public static bool AllSolid; public static DeepTubes One { get; private set; }

        void Awake()
        {
            One = this; _mat = new Material(Shader.Find("Together/Painted")) { name = "tunnel" }; _mat.SetFloat("_VertexPaint", 1); _mat.SetFloat("_Paint", 0.05f); _mat.SetFloat("_PaintScale", 1.4f); _mat.SetFloat("_Pattern", 0); _mat.SetColor("_EmissionColor", new Color(0.62f, 0.62f, 0.62f)); _along = new float[Deep.TrackNames.Length][]; Parts();
        }
        void OnDestroy() { if (One == this) One = null; }

        // ------------------------------------------------------------------ where tunnels part

        // for each point of a track: another track at its own height beside it: how far to the right of it (0 and NaN: none)
        float[][] _beside; bool[][] _first; (int t, int i)[][] _other;
        void Parts()
        {
            int n = Deep.TrackNames.Length; _beside = new float[n][]; _first = new bool[n][]; _other = new (int, int)[n][]; for (int t = 0; t < n; t++) { int k = Deep.Points(t).Length; _beside[t] = new float[k]; _first[t] = new bool[k]; _other[t] = new (int, int)[k]; for (int i = 0; i < k; i++) _beside[t][i] = float.NaN; }
            for (int t = 0; t < n; t++)
            {
                var p = Deep.Points(t); for (int i = 0; i < p.Length; i++)
                {
                    if (Mathf.Min(i, p.Length - 1 - i) > 125) continue;      // (they part within some 200 m of a station)
                    var a = p[Mathf.Max(0, i - 1)]; var b = p[Mathf.Min(p.Length - 1, i + 1)]; var f = (b - a); f.y = 0; f.Normalize(); var right = new Vector3(f.z, 0, -f.x); float best = 2 * R + 1.6f;      // (a little further than they touch: from that the exact spot where they part is worked out)
                   
                    foreach (var (o, j) in Deep.Near(p[i])) { if (o == t) continue; var q = Deep.Points(o); if (Mathf.Abs(q[j].y - p[i].y) > 1.2f) continue; for (int s = -1; s <= 0; s++) { int j0 = j + s; if (j0 < 0 || j0 + 1 >= q.Length) continue; Vector3 u = q[j0], d = q[j0 + 1] - u; float w = Mathf.Clamp01(((p[i].x - u.x) * d.x + (p[i].z - u.z) * d.z) / Mathf.Max(1e-4f, d.x * d.x + d.z * d.z)); var c = u + d * w - p[i]; float side = c.x * right.x + c.z * right.z, ahead = c.x * f.x + c.z * f.z; if (Mathf.Abs(ahead) > 1.5f) continue; float off = new Vector2(c.x, c.z).magnitude; if (off < best) { best = off; _beside[t][i] = side; _first[t][i] = t < o; _other[t][i] = (o, j); } } }
                }
                // (while they still lie on each other nothing says to which side the other will go: that is read from where they have parted)
                float sure = 0; void Read(int i) { float v = _beside[t][i]; if (float.IsNaN(v)) { sure = 0; return; } if (Mathf.Abs(v) > 0.25f) sure = Mathf.Sign(v); else if (sure != 0) _beside[t][i] = sure * Mathf.Max(Mathf.Abs(v), 0.001f); }
                for (int i = 0; i < p.Length; i++) Read(i); sure = 0; for (int i = p.Length - 1; i >= 0; i--) Read(i);
            }
        }

        /// <summary>For the test: the points of a track where another tunnel parts from it.</summary>
        public IEnumerable<float> Partings(string track) { int t = Array.IndexOf(Deep.TrackNames, track); for (int i = 0; i + 1 < _beside[t].Length; i++) { bool a = Mathf.Abs(_beside[t][i]) < 2 * R, b = Mathf.Abs(_beside[t][i + 1]) < 2 * R; if (a != b) yield return i + 0.5f; } }

        // ------------------------------------------------------------------ which stretches

        static long Key(int t, int k) => ((long)t << 32) | (uint)k;
        static int Chunks(int t) => Mathf.CeilToInt((Deep.Points(t).Length - 1) * 5f / Long);
        void Update()
        {
            using var tookHere = Hitches.Took("underground line");
            float now = Time.unscaledTime; if (now >= _next)
            {
                _next = now + 0.15f; _want.Clear(); var eye = Drone.Eye;
                bool byDay = !Down.EyeUnder && Deep.InOpen(eye);      // (from a cutting one looks into the tunnel mouths)
                if (Down.EyeUnder || byDay)
                {
                    bool hall = byDay || Deep.StationAt(eye) != null; float near = hall ? 150f : 45f; void Take(int t, int i, int span) { int c = Chunks(t), k0 = Mathf.FloorToInt((i * 5f - span) / Long), k1 = Mathf.FloorToInt((i * 5f + span) / Long); for (int k = Mathf.Max(0, k0); k <= Mathf.Min(c - 1, k1); k++) _want.Add(Key(t, k)); }
                    foreach (var (t, i) in Deep.Near(eye, hall ? 7 : 2)) if ((Deep.Points(t)[i] - eye).sqrMagnitude < near * near) Take(t, i, 5);
                    // (along one's own, as far as one sees, and into the next one where it ends in a station)
                    if (Deep.TunnelAt(eye, out int own, out float at))
                    {
                        Take(own, (int)at, 270); int n = Deep.Points(own).Length;
                        // (where another tunnel runs open beside it one looks into that one too, as far as into one's own)
                        int seen = -1, from = 0; void Along(int to) { if (seen < 0) return; Take(seen, (from + to) / 2, Mathf.Abs(to - from) * 5 / 2 + 120); seen = -1; } int last = 0;
                        for (int i = Mathf.Max(0, (int)at - 54); i <= Mathf.Min(n - 1, (int)at + 54); i++) { bool open = !float.IsNaN(_beside[own][i]); if (!open || seen >= 0 && _other[own][i].t != seen) Along(last); if (!open) continue; if (seen < 0) { seen = _other[own][i].t; from = _other[own][i].i; } last = _other[own][i].i; } Along(last);
                        foreach (bool end in new[] { false, true }) { float left = (end ? n - 1 - at : at) * 5f; if (left > 270f) continue; var p = Deep.Points(own)[end ? n - 1 : 0]; foreach (var (t, i) in Deep.Near(p, 7)) if ((Deep.Points(t)[i] - p).sqrMagnitude < (290f - left) * (290f - left)) Take(t, i, 5); }
                    }
                }
                foreach (long k in _want) if (!_bits.ContainsKey(k)) _bits[k] = Begin((int)(k >> 32), (int)(k & 0xffffffff)); List<long> gone = null; foreach (var q in _bits) { if (_want.Contains(q.Key)) q.Value.used = now; else if (now - q.Value.used > 6f && (q.Value.making == null || q.Value.making.IsCompleted)) (gone ??= new List<long>()).Add(q.Key); }
                if (gone != null) foreach (long k in gone) { var b = _bits[k]; if (b.go != null) Destroy(b.go); if (b.mesh != null) Destroy(b.mesh); if (b.solid != null) Destroy(b.solid); _bits.Remove(k); }
            }
            // what is ready is put up, two a frame; solid only round somebody on foot down there
            int up = 0; var me = Media.Radio.LocalPlayer(); bool walks = me != null && (me.Aboard == null || AllSolid) && Down.EyeUnder;
            foreach (var b in _bits.Values)
            {
                if (b.making != null && b.making.IsCompleted && up < 2) { up++; Raise(b); }
                if (walks && b.stand == null && b.solid != null && (AllSolid || (b.mid - me.transform.position).sqrMagnitude < 60f * 60f)) { b.stand = b.go.AddComponent<MeshCollider>(); b.stand.sharedMesh = b.solid; }
            }
        }
        Bit Begin(int t, int k) { var p = Deep.Points(t); var b = new Bit { used = Time.unscaledTime, mid = p[Mathf.Clamp((int)((k + 0.5f) * Long / 5f), 0, p.Length - 1)] }; b.making = Task.Run(() => Make(t, k)); return b; }
        void Raise(Bit b)
        {
            var made = b.making; b.making = null; if (made.IsFaulted) { Debug.LogError("[Deep] a tunnel could not be made: " + made.Exception?.InnerException); return; } var m = made.Result; if (m.v.Count == 0) return;
            b.go = new GameObject("tunnel"); b.go.transform.SetParent(transform, false); b.mesh = new Mesh { name = "tunnel" }; if (m.v.Count > 65000) b.mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; b.mesh.SetVertices(m.v); b.mesh.SetNormals(m.n); b.mesh.SetColors(m.c); b.mesh.SetTriangles(m.t, 0); b.mesh.RecalculateBounds(); b.go.AddComponent<MeshFilter>().sharedMesh = b.mesh; var r = b.go.AddComponent<MeshRenderer>(); r.sharedMaterial = _mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (m.sv.Count > 0) { b.solid = new Mesh { name = "tunnel to stand in" }; b.solid.SetVertices(m.sv); b.solid.SetTriangles(m.st, 0); }
        }

        // ------------------------------------------------------------------ how it is lined

        sealed class Lining { public Color[] stone; public Color joint, rib, lamp, rail; public float glow, rough, vary; public bool timber, bands; }
        static Color H(string s) { ColorUtility.TryParseHtmlString("#" + s, out var c); return c.linear; }
        static Lining[] _linings;
        static Lining Of(BigLand.Kind k)
        {
            if (_linings == null)
            {
                Lining L(string stones, string joint, string rib, string lamp, float vary, float rough = 0, float glow = 0, bool timber = false, bool bands = false) { var a = stones.Split(' '); var s = new Color[a.Length]; for (int i = 0; i < a.Length; i++) s[i] = H(a[i]); return new Lining { stone = s, joint = H(joint), rib = H(rib), lamp = H(lamp), vary = vary, rough = rough, glow = glow, timber = timber, bands = bands }; }
                var l = new Lining[BigLand.Kinds];
                l[(int)BigLand.Kind.city] = L("F1E6CC EADCBD F4ECD8", "8C8172", "2F8C86", "FFE2A8", 0.05f, bands: true);                 // glazed tile, a teal band
                l[(int)BigLand.Kind.farm] = L("B5614C A8543F C07058 9C4C3A", "D9CDB4", "D8C3A5", "FFDC9A", 0.10f);                          // brick
                l[(int)BigLand.Kind.moor] = L("6E7F78 7C8A7C 5F706C 88937F", "3C4A48", "4C5A58", "F2F0B8", 0.10f, 0.05f);                  // gray-green stone
                l[(int)BigLand.Kind.frost] = L("8FA9C4 A6BDD4 7C97B6 BCD0E2", "4E6684", "6F88A8", "D6ECFF", 0.10f, 0.13f, 0.10f);          // blue rock with ice in it
                l[(int)BigLand.Kind.canyon] = L("C4623C D9835A A94E33 E3A176", "7A3424", "8E3F2A", "FFD08A", 0.08f, 0.09f, bands: true);   // red banded rock
                l[(int)BigLand.Kind.dunes] = L("E2BC84 D8AC70 EACB9A", "A67F4C", "C08F58", "FFE0A0", 0.07f, 0.05f, bands: true);
                l[(int)BigLand.Kind.savanna] = L("CFA45E C29550 DAB574", "8A6636", "9C7440", "FFDC98", 0.08f, 0.04f);
                l[(int)BigLand.Kind.jungle] = L("4F6B4A 5C7A52 455E46 6E8A58", "24382A", "6B4F38", "E6FFB0", 0.12f, 0.10f);                  // mossy stone
                l[(int)BigLand.Kind.wood] = L("8A5F3C 9A6D46 7A5234 A87C52", "43301F", "5E4029", "FFD890", 0.10f, 0, 0, true);              // boards and bent beams
                l[(int)BigLand.Kind.marsh] = L("7FA090 8FB0A0 70917F", "3F5A50", "5B7A6C", "DFFFE2", 0.08f);
                l[(int)BigLand.Kind.fire] = L("2E2A30 3A343A 262228 453C40", "FF6A22", "1E1A20", "FFB060", 0.12f, 0.10f, 1f);                // black stone, fire in its joints
                l[(int)BigLand.Kind.isle] = l[(int)BigLand.Kind.city]; _linings = l;
            }
            return _linings[(int)k];
        }
        // (Dornhal's and Tockhollow's people are the diggers: near their halls it is their stone)
        static BigLand.Kind KindAt(Vector3 p, float dither) { foreach (var s in Deep.Stations) { float d = (new Vector2(p.x, p.z) - new Vector2(s.at.x, s.at.z)).magnitude; if (s.id == "dornhal" && d < 620f + dither * 240f) return BigLand.Kind.fire; } if (BigLand.Own(p.x, p.z) > 0.3f) return BigLand.Kind.city; return BigLand.KindOf(p.x + dither * 70f, p.z - dither * 55f); }

        // ------------------------------------------------------------------ made (on another thread)

        static float Rnd(int a, int b, uint c) => Flora.Rnd(a, b, c);
        struct Frame { public Vector3 p, f, r; public float beside; }
        Frame At(int t, float s)
        {
            var q = Deep.Points(t); int n = q.Length; float u = Mathf.Clamp(s / 5f, 0, n - 1 - 1e-3f); int i = (int)u; u -= i; Vector3 P(int j) => q[Mathf.Clamp(j, 0, n - 1)]; Vector3 a = P(i - 1), b = P(i), c = P(i + 1), d = P(i + 2);
            var p = 0.5f * (2 * b + (c - a) * u + (2 * a - 5 * b + 4 * c - d) * (u * u) + (3 * b - a - 3 * c + d) * (u * u * u)); var f = 0.5f * ((c - a) + 2 * (2 * a - 5 * b + 4 * c - d) * u + 3 * (3 * b - a - 3 * c + d) * (u * u)); f.y *= 1; f.Normalize(); var flat = new Vector3(f.x, 0, f.z).normalized;
            float x = _beside[t][i], y = _beside[t][Mathf.Min(n - 1, i + 1)], o = float.IsNaN(x) ? y : float.IsNaN(y) ? x : Mathf.Lerp(x, y, u); return new Frame { p = p, f = f, r = new Vector3(flat.z, 0, -flat.x), beside = o };
        }
        // how high the vault is at x to the side of the track's middle (over flat stones, not a true round)
        static float Seam(float x) { var s = Shape(); x = Mathf.Abs(x); for (int i = s.Length / 2; i + 1 < s.Length; i++) if (s[i + 1].y >= Spring && x >= s[i].x && x <= s[i + 1].x) return Mathf.Lerp(s[i].y, s[i + 1].y, Mathf.InverseLerp(s[i].x, s[i + 1].x, x)); return Spring; }
        // the shape of it across: from the bed on the left up over the crown to the bed on the right
        static Vector2[] _shape;
        static Vector2[] Shape() { if (_shape != null) return _shape; var l = new List<Vector2> { new Vector2(-R, Bed), new Vector2(-R, 0.55f), new Vector2(-R, 1.35f), new Vector2(-R, Spring) }; for (int i = 1; i < Arc; i++) { float a = Mathf.PI * (1 - i / (float)Arc); l.Add(new Vector2(Mathf.Cos(a) * R, Spring + Mathf.Sin(a) * R)); } l.Add(new Vector2(R, Spring)); l.Add(new Vector2(R, 1.35f)); l.Add(new Vector2(R, 0.55f)); l.Add(new Vector2(R, Bed)); return _shape = l.ToArray(); }

        Made Make(int t, int k)
        {
            var o = new Made(); float whole = (Deep.Points(t).Length - 1) * 5f, s0 = k * Long, s1 = Mathf.Min(whole, s0 + Long); const float Wall = 24.55f; s0 = Mathf.Max(s0, Mathf.Max(Wall, Deep.OpenStart(t))); s1 = Mathf.Min(s1, whole - Mathf.Max(Wall, Deep.OpenEnd(t))); if (s1 - s0 < 0.05f) return o;
            int n = Mathf.Max(1, Mathf.RoundToInt((s1 - s0) / Ring)); float step = (s1 - s0) / n; var shape = Shape(); int m = shape.Length; var along = new List<float>(); for (int i = 0; i <= n; i++) along.Add(s0 + i * step);
            // (and one frame exactly where another tunnel parts from this one: there the wall between them begins, for both of them)
            for (int i = 0; i + 1 < along.Count; i++)
            {
                float a = Mathf.Abs(At(t, along[i]).beside) - 2 * R, b = Mathf.Abs(At(t, along[i + 1]).beside) - 2 * R; if (float.IsNaN(a) || float.IsNaN(b) || a > 0 == b > 0) continue; float lo = along[i], hi = along[i + 1]; for (int q = 0; q < 24; q++) { float c = (lo + hi) / 2, v = Mathf.Abs(At(t, c).beside) - 2 * R; if (v > 0 == a > 0) lo = c; else hi = c; }
                float at = (lo + hi) / 2; if (at - along[i] < 0.06f && i > 0) along[i] = at; else if (along[i + 1] - at < 0.06f && i + 2 < along.Count) along[i + 1] = at; else along.Insert(i + 1, at); i++;
            }
            n = along.Count - 1; var fr = new Frame[n + 1]; for (int i = 0; i <= n; i++) fr[i] = At(t, along[i]);
            void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inward, Color ca, Color cb, Color cc, Color cd)
            {
                var nn = Vector3.Cross(b - a, c - a); if (nn.sqrMagnitude < 1e-9f) nn = Vector3.Cross(c - a, d - a); if (nn.sqrMagnitude < 1e-9f) return; nn.Normalize(); bool flip = Vector3.Dot(nn, inward) < 0; if (flip) nn = -nn; int q = o.v.Count; o.v.Add(a); o.v.Add(b); o.v.Add(c); o.v.Add(d); for (int i = 0; i < 4; i++) o.n.Add(nn); o.c.Add(To(ca)); o.c.Add(To(cb)); o.c.Add(To(cc)); o.c.Add(To(cd));
                if (flip) { o.t.Add(q); o.t.Add(q + 2); o.t.Add(q + 1); o.t.Add(q); o.t.Add(q + 3); o.t.Add(q + 2); } else { o.t.Add(q); o.t.Add(q + 1); o.t.Add(q + 2); o.t.Add(q); o.t.Add(q + 2); o.t.Add(q + 3); }
            }
            // the lamps' light as it falls on a spot (they hang on the right-hand wall, one every 20 m, all along the whole line)
            float Lit(float s, Vector2 at) { float l = 0; float z = Mathf.Round(s / LampEvery) * LampEvery; for (int j = -1; j <= 1; j++) { float d = s - (z + j * LampEvery), dx = at.x - (R - 0.25f), dy = at.y - 2.35f, q = d * d + dx * dx + dy * dy; l += 1f / (1f + q * 0.16f); } return 0.16f + 1.15f * l; }
            Vector3 W(Frame f, Vector2 at) => f.p + f.r * at.x + Vector3.up * at.y;
            // (where another tunnel runs beside this one: only its own half, up to the middle between them)
            bool Out(Frame f, float x) => !float.IsNaN(f.beside) && f.beside != 0 && (x - f.beside / 2) * Mathf.Sign(f.beside) > 0; Vector2 Cut(Frame f, Vector2 a, Vector2 b) { float h = f.beside / 2, d = b.x - a.x; float w = Mathf.Abs(d) < 1e-5f ? 0 : Mathf.Clamp01((h - a.x) / d); return Vector2.Lerp(a, b, w); }
            bool Piece(Frame f, ref Vector2 a, ref Vector2 b) { bool oa = Out(f, a.x), ob = Out(f, b.x); if (oa && ob) return false; if (oa) a = Cut(f, a, b); else if (ob) b = Cut(f, a, b); return true; }

            for (int i = 0; i < n; i++)
            {
                Frame a = fr[i], b = fr[i + 1]; float sa = along[i], sb = along[i + 1], sm = (sa + sb) / 2;
                // (open to the other tunnel, or closed: one or the other from frame to frame)
                float by = Mathf.Abs(At(t, sm).beside); if (by < 2 * R) { float Held(float v) => Mathf.Sign(v) * Mathf.Min(Mathf.Abs(v), 2 * R - 2e-4f); a.beside = Held(float.IsNaN(a.beside) ? b.beside : a.beside); b.beside = Held(float.IsNaN(b.beside) ? a.beside : b.beside); } else a.beside = b.beside = float.NaN;
                int ring = Mathf.RoundToInt(sm / Ring); var mid = (a.p + b.p) / 2;
                var kind = KindAt(mid, Rnd(ring, t, 91) * 2 - 1); var l = Of(kind); var centre = (W(a, new Vector2(0, 1.9f)) + W(b, new Vector2(0, 1.9f))) / 2;
                for (int j = 0; j + 1 < m; j++)
                {
                    Vector2 a0 = shape[j], a1 = shape[j + 1], b0 = a0, b1 = a1; bool ia = Piece(a, ref a0, ref a1), ib = Piece(b, ref b0, ref b1); if (!ia && !ib) continue; if (!ia) a0 = a1 = new Vector2(a.beside / 2, Seam(a.beside / 2)); if (!ib) b0 = b1 = new Vector2(b.beside / 2, Seam(b.beside / 2));
                    bool whole_ = ia && ib && a0 == shape[j] && a1 == shape[j + 1] && b0 == a0 && b1 == a1; Vector2 mm = (a0 + a1 + b0 + b1) / 4; var inward = centre - (W(a, mm) + W(b, mm)) / 2; inward.y = Mathf.Lerp(inward.y, 0, mm.y < Spring ? 1 : 0);
                    // the joint behind, then the stone before it, a little smaller, a little nearer
                    var jc = l.joint; float jg = l.glow > 0.5f ? 1.6f + 0.9f * Rnd(ring, j, 5) : 0.55f; Color J(float s, Vector2 q) => jc * (l.glow > 0.5f ? jg : jg * Lit(s, q)); Tri(W(a, a0), W(b, b0), W(b, b1), W(a, a1), inward, J(sa, a0), J(sb, b0), J(sb, b1), J(sa, a1)); if (!whole_) { var plain = l.stone[0]; }
                    int cut = l.timber ? 1 : 2; for (int p = 0; p < cut; p++)
                    {
                        // (each course sets its joints half a stone on from the one under it)
                        float shift = l.timber ? 0 : (j & 1) * 0.25f, u0 = cut == 1 ? 0.0f : p * 0.5f, u1 = u0 + (cut == 1 ? 1f : 0.5f); float g = l.timber ? 0.012f : 0.010f, gu = l.timber ? 0.0f : 0.016f; if (!whole_) shift = 0; float v0 = Mathf.Clamp01(u0 + gu + (p == 0 ? 0 : shift)), v1 = Mathf.Clamp01(u1 - gu + (p == 0 ? shift : 0));
                        Vector2 q00 = Vector2.Lerp(a0, b0, v0), q01 = Vector2.Lerp(a1, b1, v0), q10 = Vector2.Lerp(a0, b0, v1), q11 = Vector2.Lerp(a1, b1, v1); if ((q00 - q01).sqrMagnitude < 0.0025f && (q10 - q11).sqrMagnitude < 0.0025f) continue;
                        Frame F(float w) => new Frame { p = Vector3.Lerp(a.p, b.p, w), r = Vector3.Slerp(a.r, b.r, w) }; Frame f0 = F(v0), f1 = F(v1); Vector2 In(Vector2 q, float by) { var to = q.y < Spring ? new Vector2(-Mathf.Sign(q.x), 0) : (new Vector2(0, Spring) - q).normalized; return q + to * by; }
                        Vector2 Near(Vector2 q, Vector2 other) => q + (other - q).normalized * g; float D(int c) => 0.030f + l.rough * (0.15f + 0.85f * Rnd(ring * 8 + p * 4 + c, j, 17)); float hue = Rnd(ring * 2 + p, j * 3 + t, 23); var stone = l.bands && kind != BigLand.Kind.city ? l.stone[(int)(Mathf.Repeat(mid.y * 0.45f + mm.y * 1.4f + 0.4f * hue, l.stone.Length))] : l.stone[(int)(hue * 0.999f * l.stone.Length)];
                        if (kind == BigLand.Kind.city) { if (j == 2 || j == m - 4) stone = H("2F8C86") * (0.9f + 0.2f * hue); else if (j == 1 || j == m - 3) stone = H("E2B24C") * (0.92f + 0.16f * hue); }
                        stone *= 1 - l.vary + 2 * l.vary * Rnd(ring * 2 + p, j, 41); if (l.glow > 0 && l.glow < 0.5f && Rnd(ring * 2 + p, j, 57) > 0.93f) stone = Color.Lerp(stone, new Color(0.55f, 0.85f, 1.2f), 0.7f) * 1.7f;      // (ice, with a light in it)
                        Vector2 c00 = In(Near(q00, q01), D(0)), c01 = In(Near(q01, q00), D(1)), c10 = In(Near(q10, q11), D(2)), c11 = In(Near(q11, q10), D(3)); float s00 = Mathf.Lerp(sa, sb, v0), s11 = Mathf.Lerp(sa, sb, v1); Tri(W(f0, c00), W(f1, c10), W(f1, c11), W(f0, c01), inward, stone * Lit(s00, c00), stone * Lit(s11, c10), stone * Lit(s11, c11), stone * Lit(s00, c01));
                    }
                }
                // a rib at every other ring, standing out of the wall
                if ((ring & 1) == 0 && float.IsNaN(a.beside))
                {
                    float d = l.timber ? 0.17f : 0.10f, w = l.timber ? 0.13f : 0.10f; var x = new Frame { p = Vector3.Lerp(a.p, b.p, 0.02f), r = a.r, f = a.f }; var fwd = a.f * w; Vector2 In(Vector2 q, float by) { var to = q.y < Spring ? new Vector2(-Mathf.Sign(q.x), 0) : (new Vector2(0, Spring) - q).normalized; return q + to * by; }
                    for (int j = 0; j + 1 < m; j++) { Vector2 p0 = In(shape[j], d), p1 = In(shape[j + 1], d), o0 = shape[j], o1 = shape[j + 1]; var c0 = l.rib * Lit(sa, p0) * 1.05f; var c1 = l.rib * Lit(sa, p1) * 1.05f; var inw = centre - W(x, (p0 + p1) / 2); Tri(W(x, p0) - fwd, W(x, p0) + fwd, W(x, p1) + fwd, W(x, p1) - fwd, inw, c0, c0, c1, c1); foreach (int e in new[] { -1, 1 }) Tri(W(x, p0) + fwd * e, W(x, o0) + fwd * e, W(x, o1) + fwd * e, W(x, p1) + fwd * e, a.f * e, c0 * 0.8f, c0 * 0.6f, c1 * 0.6f, c1 * 0.8f); }
                }
                Floor(o, Tri, a, b, sa, sb, ring, l, Lit, Out);
                // (and where they part a post of stone stands at the end of the wall between them)
                if (i + 1 < n) { float next = Mathf.Abs(At(t, (along[i + 1] + along[i + 2]) / 2).beside); bool open = by < 2 * R, then = next < 2 * R; if (open != then) { float side = Mathf.Sign(fr[i + 1].beside); Box(Tri, fr[i + 1], new Vector2(side * (R + 0.02f), (Bed + Spring) / 2 + 0.05f), side * 0.16f, (Spring - Bed) / 2 + 0.12f, 0.17f, l.rib * Lit(sb, new Vector2(side * R, 1.4f)) * 1.05f); } }
                // where the two vaults meet: a keel of stone along the seam, and the edge of the bed (theirs may lie a hand lower)
                if (!float.IsNaN(a.beside) && a.beside != 0 && b.beside != 0)
                {
                    float side = Mathf.Sign(a.beside), ha = Mathf.Abs(a.beside) / 2, hb = Mathf.Abs(b.beside) / 2; float Top(float h) => Seam(h); float Hang(float h) => 0.03f + 0.20f * (h / R) * (h / R); const float thick = 0.06f; Vector2 K(float h, float inn, float up) => new Vector2(side * Mathf.Max(0, h - inn), Top(h) + up);
                    Vector2 a0 = K(ha, thick, -Hang(ha)), a1 = K(ha, thick, 0.14f), b0 = K(hb, thick, -Hang(hb)), b1 = K(hb, thick, 0.14f), a2 = K(ha, -0.09f, 0.04f - Hang(ha)), b2 = K(hb, -0.09f, 0.04f - Hang(hb));      // (each reaches a hand over the middle: no seam)
                    var c = l.rib * 1.05f; Color ca = c * Lit(sa, a0), cb = c * Lit(sb, b0); Tri(W(a, a0), W(b, b0), W(b, b1), W(a, a1), -a.r * side, ca, cb, cb, ca); Tri(W(a, a0), W(b, b0), W(b, b2), W(a, a2), Vector3.down, ca * 0.8f, cb * 0.8f, cb * 0.8f, ca * 0.8f);
                    Vector2 e0 = new Vector2(side * ha, Bed), e1 = new Vector2(side * hb, Bed), low = new Vector2(0, -0.22f); var dark = l.joint * 0.5f; Tri(W(a, e0), W(b, e1), W(b, e1 + low), W(a, e0 + low), a.r * side, dark * Lit(sa, e0), dark * Lit(sb, e1), dark * Lit(sb, e1), dark * Lit(sa, e0));
                    Vector2 g0 = new Vector2(side * 0.10f, -0.03f), g1 = new Vector2(-side * 0.02f, -0.006f); var bed = Color.Lerp(l.joint.maxColorComponent > 0.8f && l.glow > 0.5f ? l.stone[0] : l.joint, H("5A524E"), 0.6f) * 0.95f; Tri(W(a, e0 + g1), W(b, e1 + g1), W(b, e1 + g0), W(a, e0 + g0), Vector3.up, bed * Lit(sa, e0), bed * Lit(sb, e1), bed * Lit(sb, e1), bed * Lit(sa, e0));
                }
                // what runs along the walls: three cables in their hangers on the left, a ledge to walk on at the right
                bool right = !(Out(a, R - 0.3f) || Out(b, R - 0.3f)), left = !(Out(a, -R + 0.3f) || Out(b, -R + 0.3f));
                if (left) for (int c = 0; c < 3; c++)
                { float y = 1.62f + c * 0.13f, x = -R + 0.15f, dip = 0.03f + 0.02f * c; bool even = (ring & 1) == 0; float ya = y - (even ? 0 : dip), yb = y - (even ? dip : 0), h = 0.028f; var col = H(c == 0 ? "3A3440" : c == 1 ? "7A3A34" : "3E4A52"); Vector2 A(float yy, float ox, float oy) => new Vector2(x + ox, yy + oy); var inw = a.r; Tri(W(a, A(ya, h, -h)), W(b, A(yb, h, -h)), W(b, A(yb, h, h)), W(a, A(ya, h, h)), inw, col * Lit(sa, A(ya, 0, 0)), col * Lit(sb, A(yb, 0, 0)), col * 1.3f * Lit(sb, A(yb, 0, 0)), col * 1.3f * Lit(sa, A(ya, 0, 0))); Tri(W(a, A(ya, -h, h)), W(b, A(yb, -h, h)), W(b, A(yb, h, h)), W(a, A(ya, h, h)), Vector3.up, col * Lit(sa, A(ya, 0, 0)), col * Lit(sb, A(yb, 0, 0)), col * Lit(sb, A(yb, 0, 0)), col * Lit(sa, A(ya, 0, 0))); Tri(W(a, A(ya, -h, -h)), W(b, A(yb, -h, -h)), W(b, A(yb, h, -h)), W(a, A(ya, h, -h)), Vector3.down, col * 0.4f, col * 0.4f, col * 0.4f, col * 0.4f); if (c == 0 && even) Box(Tri, a, new Vector2(x - 0.02f, y + 0.13f), 0.05f, 0.24f, 0.03f, H("55505C") * Lit(sa, new Vector2(x, y))); }
                if (right) { float x0 = 1.79f, x1 = R, top = 0.42f; var c = l.rib; Tri(W(a, new Vector2(x0, top)), W(b, new Vector2(x0, top)), W(b, new Vector2(x1, top)), W(a, new Vector2(x1, top)), Vector3.up, c * 1.15f * Lit(sa, new Vector2(x0, top)), c * 1.15f * Lit(sb, new Vector2(x0, top)), c * 0.8f * Lit(sb, new Vector2(x1, top)), c * 0.8f * Lit(sa, new Vector2(x1, top))); Tri(W(a, new Vector2(x0, Bed)), W(b, new Vector2(x0, Bed)), W(b, new Vector2(x0, top)), W(a, new Vector2(x0, top)), -a.r, c * 0.45f * Lit(sa, new Vector2(x0, 0)), c * 0.45f * Lit(sb, new Vector2(x0, 0)), c * 0.8f * Lit(sb, new Vector2(x0, top)), c * 0.8f * Lit(sa, new Vector2(x0, top))); }
                // a lamp in its brass cage
                float lamp = Mathf.Round(sm / LampEvery) * LampEvery; if (lamp >= sa && lamp < sb && right) { var f = At(t, lamp); Box(Tri, f, new Vector2(R - 0.14f, 2.35f), 0.06f, 0.13f, 0.10f, l.lamp * 3.6f); Box(Tri, f, new Vector2(R - 0.13f, 2.52f), 0.09f, 0.035f, 0.14f, H("C9A35A") * 0.9f); Box(Tri, f, new Vector2(R - 0.13f, 2.18f), 0.09f, 0.035f, 0.14f, H("C9A35A") * 0.7f); }
            }
            // what is stood on, and what stops one: the bed, the walls, the ledge
            for (int i = 0; i <= n; i++) { var f = fr[i]; int b = o.sv.Count; Vector2[] s = { new Vector2(-R, 3.2f), new Vector2(-R, Bed), new Vector2(1.79f, Bed), new Vector2(1.79f, 0.42f), new Vector2(R - 0.05f, 0.42f), new Vector2(R - 0.05f, 3.2f), new Vector2(0, Deep.Crown), new Vector2(-R, 3.2f) }; bool cut = !float.IsNaN(f.beside); foreach (var q in s) { var w = q; if (cut && Out(f, w.x)) { w.x = f.beside / 2; if (w.y < 1f) w.y = Bed; else w.y = Deep.Crown; } o.sv.Add(W(f, w)); } if (i == 0) continue; for (int j = 0; j < 7; j++) { int a0 = b - 8 + j, a1 = a0 + 1, b0 = b + j, b1 = b0 + 1; o.st.AddRange(new[] { a0, b0, a1, a1, b0, b1, a0, a1, b0, a1, b1, b0 }); } }
            return o;
        }
        delegate void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inward, Color ca, Color cb, Color cc, Color cd);
        static void Box(Quad Tri, Frame f, Vector2 at, float hx, float hy, float hz, Color c)
        {
            Vector3 m = f.p + f.r * at.x + Vector3.up * at.y, x = f.r * hx, y = Vector3.up * hy, z = f.f * hz; Tri(m - x - y - z, m - x - y + z, m - x + y + z, m - x + y - z, -x, c, c, c, c); foreach (int s in new[] { -1, 1 }) { Tri(m - x - y + z * s, m + x - y + z * s, m + x + y + z * s, m - x + y + z * s, z * s, c * 0.85f, c * 0.85f, c * 0.85f, c * 0.85f); Tri(m - x - z + y * s, m + x - z + y * s, m + x + z + y * s, m - x + z + y * s, y * s, c * (s > 0 ? 1f : 0.6f), c * (s > 0 ? 1f : 0.6f), c * (s > 0 ? 1f : 0.6f), c * (s > 0 ? 1f : 0.6f)); }
        }
        /// <summary>The bed, its sleepers and the two rails.</summary>
        static void Floor(Made o, Quad Tri, Frame a, Frame b, float sa, float sb, int ring, Lining l, Func<float, Vector2, float> Lit, Func<Frame, float, bool> Out)
        {
            Vector3 W(Frame f, float x, float y) => f.p + f.r * x + Vector3.up * y; float Lim(Frame f, float x) => Out(f, x) ? f.beside / 2 : x; var stone = Color.Lerp(l.joint.maxColorComponent > 0.8f && l.glow > 0.5f ? l.stone[0] : l.joint, H("5A524E"), 0.6f);
            float[] xs = { -R, -1.1f, 0, 1.1f, R }; for (int j = 0; j < 4; j++) { float a0 = Lim(a, xs[j]), a1 = Lim(a, xs[j + 1]), b0 = Lim(b, xs[j]), b1 = Lim(b, xs[j + 1]); if (a1 - a0 < 0.01f && b1 - b0 < 0.01f) continue; Color C(float s, float x) => stone * (0.8f + 0.3f * Rnd(Mathf.RoundToInt(s / Ring), Mathf.RoundToInt(x * 7), 61)) * Lit(s, new Vector2(x, Bed)); Tri(W(a, a0, Bed), W(b, b0, Bed), W(b, b1, Bed), W(a, a1, Bed), Vector3.up, C(sa, xs[j]), C(sb, xs[j]), C(sb, xs[j + 1]), C(sa, xs[j + 1])); }
            // (three sleepers and a bit to a ring, counted along the whole track so that they never jump)
            bool alone = float.IsNaN(a.beside) || Mathf.Abs(a.beside) > 0.05f; var wood = H("4A3A34"); const float Every = 2.5f / 3f; int k0 = Mathf.CeilToInt(sa / Every - 1e-3f), k1 = Mathf.CeilToInt(sb / Every - 1e-3f); if (alone || a.beside < 0) for (int k = k0; k < k1; k++) { float w = Mathf.InverseLerp(sa, sb, k * Every); var f = new Frame { p = Vector3.Lerp(a.p, b.p, w), f = Vector3.Slerp(a.f, b.f, w), r = Vector3.Slerp(a.r, b.r, w), beside = a.beside }; float x0 = Lim(f, -1.2f), x1 = Lim(f, 1.2f); if (x1 - x0 < 0.2f) continue; float y = -0.14f; var z = f.f * 0.12f; var c = wood * (0.85f + 0.3f * Rnd(k, 3, 71)) * Lit(k * Every, new Vector2(0, 0)); Tri(W(f, x0, y) - z, W(f, x0, y) + z, W(f, x1, y) + z, W(f, x1, y) - z, Vector3.up, c, c, c, c); foreach (int s in new[] { -1, 1 }) Tri(W(f, x0, y) + z * s, W(f, x1, y) + z * s, W(f, x1, Bed) + z * s, W(f, x0, Bed) + z * s, f.f * s, c * 0.7f, c * 0.7f, c * 0.5f, c * 0.5f); }
            // (while two tracks still lie on each other one of them has the rails for both)
            if (!alone && a.beside > 0) return; var steel = H("9AA3AE"); foreach (int s in new[] { -1, 1 }) { float x = s * (1.435f / 2 + 0.035f), h = 0.035f; Color T(float at) => steel * 1.25f * Lit(at, new Vector2(x, 0)); Color S(float at) => H("5E4A42") * 0.8f * Lit(at, new Vector2(x, 0)); Tri(W(a, x - h, 0), W(b, x - h, 0), W(b, x + h, 0), W(a, x + h, 0), Vector3.up, T(sa), T(sb), T(sb), T(sa)); foreach (int e in new[] { -1, 1 }) Tri(W(a, x + h * e, 0), W(b, x + h * e, 0), W(b, x + h * e * 1.8f, -0.14f), W(a, x + h * e * 1.8f, -0.14f), a.r * e, S(sa) * 1.3f, S(sb) * 1.3f, S(sb) * 0.7f, S(sa) * 0.7f); }
        }
static Color To(Color c) => new Color(c.r * 0.72f, c.g * 0.72f, c.b * 0.72f, 1f);      // (as the shader reads them: plain light, a lamp more than one)
    }
}
