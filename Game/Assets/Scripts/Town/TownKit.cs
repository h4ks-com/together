using System.Collections.Generic;
using Together.Build;
using UnityEngine;

namespace Together.Town
{
    /// <summary>Mesh data as plain arrays, so it can be put together away from the game's own thread.</summary>
    public class TownMesh
    {
        public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public readonly List<Vector2> uv = new List<Vector2>(); public readonly List<Color32> c = new List<Color32>(); public readonly List<int> t = new List<int>();
        public static readonly Vector2 Plain = new Vector2(-1, 0);
        /// <summary>Plain, and a flat panel standing for a thing with a shape of its own (a window and its frame, a door, a
        /// band on the plain version of a wall piece): the ink lines are drawn round it (Town.shader marks it,
        /// InkOutline.shader draws round the mark). Lightly: a fainter line (a shutter).</summary>
        public static readonly Vector2 Raised = new Vector2(-1, 1), RaisedLightly = new Vector2(-1, 0.5f);
        /// <summary>Only for a far-off building's dress (TownKit.Dress): for every corner, the building it belongs to (its middle x
        /// and z, how far it reaches, the height of its top), so the shader can leave it out wherever the close-up walls stand.</summary>
        public List<Vector4> d; public Vector4 at;

        public void Tri(Vector3 a, Vector3 b, Vector3 d, Color32 col, Vector3 nn, Vector2 ua, Vector2 ub, Vector2 ud)
        {
            int k = v.Count; v.Add(a); v.Add(b); v.Add(d); for (int i = 0; i < 3; i++) { n.Add(nn); c.Add(col); } uv.Add(ua); uv.Add(ub); uv.Add(ud); if (this.d != null) for (int i = 0; i < 3; i++) this.d.Add(at);
            t.Add(k); if (Vector3.Dot(Vector3.Cross(b - a, d - a), nn) < 0) { t.Add(k + 2); t.Add(k + 1); } else { t.Add(k + 1); t.Add(k + 2); }
        }
        public void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color32 col, Vector3 nn, Vector2 ua, Vector2 ub, Vector2 ud, Vector2 ue)
        {
            int k = v.Count; v.Add(a); v.Add(b); v.Add(d); v.Add(e); for (int i = 0; i < 4; i++) { n.Add(nn); c.Add(col); } uv.Add(ua); uv.Add(ub); uv.Add(ud); uv.Add(ue); if (this.d != null) for (int i = 0; i < 4; i++) this.d.Add(at);
            if (Vector3.Dot(Vector3.Cross(b - a, d - a), nn) < 0) t.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 }); else t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
        }
        public void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color32 col, Vector3 nn) => Quad(a, b, d, e, col, nn, Plain, Plain, Plain, Plain);

        public Mesh Make(string name)
        {
            if (d != null) return MakeDress(name);
            var m = new Mesh { name = name }; if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(t, 0, true); return m;
        }

        // a dress corner as the graphics card gets it: 36 bytes (the building it belongs to in half floats)
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct DressVertex { public Vector3 p; public uint n; public Color32 c; public Vector2 uv; public ushort dx, dz, dr, dt; }
        static uint Pack(Vector3 n) { uint B(float f) => (uint)(sbyte)Mathf.RoundToInt(Mathf.Clamp(f, -1, 1) * 127) & 0xff; return B(n.x) | B(n.y) << 8 | B(n.z) << 16; }
        static readonly UnityEngine.Rendering.VertexAttributeDescriptor[] DressLayout =
        {
            new UnityEngine.Rendering.VertexAttributeDescriptor(UnityEngine.Rendering.VertexAttribute.Position, UnityEngine.Rendering.VertexAttributeFormat.Float32, 3),
            new UnityEngine.Rendering.VertexAttributeDescriptor(UnityEngine.Rendering.VertexAttribute.Normal, UnityEngine.Rendering.VertexAttributeFormat.SNorm8, 4),
            new UnityEngine.Rendering.VertexAttributeDescriptor(UnityEngine.Rendering.VertexAttribute.Color, UnityEngine.Rendering.VertexAttributeFormat.UNorm8, 4),
            new UnityEngine.Rendering.VertexAttributeDescriptor(UnityEngine.Rendering.VertexAttribute.TexCoord0, UnityEngine.Rendering.VertexAttributeFormat.Float32, 2),
            new UnityEngine.Rendering.VertexAttributeDescriptor(UnityEngine.Rendering.VertexAttribute.TexCoord1, UnityEngine.Rendering.VertexAttributeFormat.Float16, 4),
        };
        DressVertex[] _packed;
        /// <summary>Packs the dress for the graphics card (away from the game's own thread, before Make).</summary>
        public void Pack()
        {
            var a = new DressVertex[v.Count];
            for (int i = 0; i < a.Length; i++) { var q = d[i]; a[i] = new DressVertex { p = v[i], n = Pack(n[i]), c = c[i], uv = uv[i], dx = Mathf.FloatToHalf(q.x), dz = Mathf.FloatToHalf(q.y), dr = Mathf.FloatToHalf(q.z), dt = Mathf.FloatToHalf(q.w) }; }
            _packed = a;
        }
        Mesh MakeDress(string name)
        {
            var m = new Mesh { name = name }; if (_packed == null || _packed.Length != v.Count) Pack(); var a = _packed;
            m.SetVertexBufferParams(a.Length, DressLayout); m.SetVertexBufferData(a, 0, 0, a.Length);
            m.SetIndexBufferParams(t.Count, UnityEngine.Rendering.IndexFormat.UInt32); m.SetIndexBufferData(t, 0, 0, t.Count);
            m.subMeshCount = 1; m.SetSubMesh(0, new UnityEngine.Rendering.SubMeshDescriptor(0, t.Count)); m.RecalculateBounds(); return m;
        }
    }

    /// <summary>The building kit, read once from its models into plain arrays, and buildings put together from it.</summary>
    public static partial class TownKit
    {
        public enum Slot : byte { Fixed, Wall, Trim, Accent, Glass, Door, Shutter, Roof, Lamp }
        public class Part { public Vector3[] v, n; public Color32[] c; public Slot[] s; public int[] t; }
        static readonly Dictionary<string, Part> Parts = new Dictionary<string, Part>();
        public static Part Get(string id) => Parts.TryGetValue(id, out var p) ? p : null;
        static readonly string[] Names = { "g_door", "g_shop", "g_window", "u_window", "u_window2", "u_balcony", "g_corner", "u_corner", "top", "top_corner", "roof_a", "roof_b" };
        public static IEnumerable<string> Ids() { foreach (TownPlan.Style s in System.Enum.GetValues(typeof(TownPlan.Style))) if (s != TownPlan.Style.church && s != TownPlan.Style.shore) foreach (var n in Names) { yield return $"city_{s}_{n}"; if (!n.StartsWith("roof")) yield return $"city_{s}_{n}_far"; } }

        static Slot SlotOf(string m) => m.StartsWith("city_wall") ? Slot.Wall : m.StartsWith("city_trim") ? Slot.Trim : m.StartsWith("city_accent") ? Slot.Accent : m.StartsWith("city_glass") ? Slot.Glass : m.StartsWith("paint_city_door") ? Slot.Door : m.StartsWith("paint_city_shutter") ? Slot.Shutter : m.StartsWith("ceramic_city_roof") ? Slot.Roof : m.StartsWith("lamp") ? Slot.Lamp : Slot.Fixed;

        /// <summary>Clear foil and panes, for the shape drawn from afar, which is all of one opaque piece: what one sees through them there. Soil and leaves low down, then the green beyond, the pale sheet itself
        /// only toward the top, and a rib of the frame every so often (ribs: how far apart).</summary>
        static Color32 Foil(Vector3 p, float ribs)
        {
            Color c = Color.Lerp(new Color(0.36f, 0.33f, 0.25f), new Color(0.44f, 0.53f, 0.33f), Mathf.InverseLerp(0.05f, 0.55f, p.y + 0.13f * Mathf.Sin(p.z * 7.3f + p.x * 5f))); c = Color.Lerp(c, new Color(0.74f, 0.80f, 0.76f), 0.12f + 0.62f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.5f, 2.15f, p.y)));
            if (ribs > 0) { float q = Mathf.Max(Mathf.Abs(p.x) > 1.6f ? p.x : p.z, -1e3f) / ribs; if (Mathf.Abs(q - Mathf.Round(q)) < 0.06f) c = Color.Lerp(c, new Color(0.40f, 0.44f, 0.44f), 0.6f); } return c;
        }
        /// <summary>Reads a model into plain arrays (the game's own thread only).</summary>
        public static Part Read(string id)
        {
            if (Parts.TryGetValue(id, out var got)) return got;
            var prefab = StreetBuilder.Prefab(id); if (prefab == null) { Parts[id] = null; return null; }
            var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color32>(); var s = new List<Slot>(); var t = new List<int>();
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<MeshRenderer>(); var m = mf.sharedMesh; if (r == null || m == null || mf.name.Contains("__at_")) continue;
                var mx = prefab.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix; var mv = m.vertices; var mn = m.normals; var mc = m.colors32;
                bool mirror = mx.determinant < 0;
                for (int sub = 0; sub < m.subMeshCount && sub < r.sharedMaterials.Length; sub++)
                {
                    var mat = r.sharedMaterials[sub]; if (mat == null) continue; var slot = SlotOf(mat.name); var col = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white; bool own = mat.HasProperty("_VertexPaint") && mat.GetFloat("_VertexPaint") > 0.5f; bool foil = mat.name.StartsWith("glass") && (id == "shore_polytunnel" || id == "shore_greenhouse"); var at = new Dictionary<int, int>(); var tr = m.GetTriangles(sub);      // (own: painted by its points)
                    for (int q = 0; q < tr.Length; q++)
                    {
                        int i = tr[mirror ? (q % 3 == 1 ? q + 1 : q % 3 == 2 ? q - 1 : q) : q];
                        if (!at.TryGetValue(i, out int k))
                        {
                            at[i] = k = v.Count; v.Add(mx.MultiplyPoint3x4(mv[i])); n.Add(mn.Length > i ? mx.MultiplyVector(mn[i]).normalized : Vector3.up); s.Add(slot);
                            float sh = mc.Length > i ? mc[i].r / 255f : 1f; var tint = Color.Lerp(new Color(0.60f, 0.50f, 0.72f), Color.white, sh);
                            c.Add(foil ? Foil(v[k], id == "shore_polytunnel" ? 0.9917f : 0) : own && mc.Length > i ? (Color32)((Color)mc[i]).gamma : slot == Slot.Fixed || slot == Slot.Lamp ? (Color)(col * tint) : tint);
                        }
                        t.Add(k);
                    }
                }
            }
            var p = new Part { v = v.ToArray(), n = n.ToArray(), c = c.ToArray(), s = s.ToArray(), t = t.ToArray() };
            for (int i = 0; i < p.c.Length; i++) p.c[i].a = p.s[i] == Slot.Lamp ? (byte)255 : (byte)0;
            return Parts[id] = p;
        }

        /// <summary>A thing as one vertex-painted mesh.</summary>
        public static Mesh Thing(string id)
        {
            var p = Read(id); if (p == null || p.v.Length == 0) return null;
            var m = new TownMesh(); Add(m, p, Vector3.zero, 0, null, 0); return m.Make(id);
        }

        // ------------------------------------------------------------------ colours

        static Color32 H(string s) { ColorUtility.TryParseHtmlString("#" + s, out var c); return c; }
        static Color32[] L(string s) { var a = s.Split(' '); var r = new Color32[a.Length]; for (int i = 0; i < a.Length; i++) r[i] = H(a[i]); return r; }
        static Color32[][] _walls, _roofs; static Color32[] _accents, _doors, _shutters;
        public static void Colours()
        {
            _walls = new[] { L("F3DDB8 EFC9A0 E9B89A F4E6CF E3C7A8 F0D3C0 DDBFA6 F2E0A8 E7D6C4"), L("F9C9CF BFE3DA FBE7B2 C9DDF2 F7D7BE E4D3F0 FAF3E6 F6B8A6 D5EBC9"), L("B5614C 8F4B40 E8D8C0 7E8F9C C98A63 F0E4D0 6F5148 A9B79A D9A77A"), L("C9755A B98A6A D8C3A5 8FA0A8 A65F50 C7B89C 9AA58C"), L("F1EDE4 DCE4E8 E9DED0 CFD9DC F4E7DC D9D3CB E3E8DF") };
            _roofs = new[] { L("C9714F B9604A D08A5E"), L("E6DED2 D8D8D4"), L("7A4A44 5E6470 8A5548"), L("9A8F86 8A8A8E"), L("C9C6C0 B9BDC0") };
            _accents = L("E8897C 4F8C93 F0B95A 6E86B8 D06A6A 7FB08A C77FA8 F2D37A"); _doors = L("4F8C93 B5483C 3F5878 6B8E5A 8A5A8E D9A441 5A4A42 2F6F6A"); _shutters = L("7DB39A 6E92B5 B5755C 8FA66A 5F7F8C C9A36A");
        }

        static Color32 Mul(Color32 a, Color32 b) => new Color32((byte)(a.r * b.r / 255), (byte)(a.g * b.g / 255), (byte)(a.b * b.b / 255), a.a);
        struct Paint { public Color32 wall, trim, accent, door, shutter, roof; }
        /// <summary>The colour of a building's walls (alpha 0: plain, for Town.shader).</summary>
        public static Color32 WallPaint(TownPlan.Building b) { var w = PaintOf(b).wall; w.a = 0; return w; }
        static Paint PaintOf(TownPlan.Building b)
        {
            int s = (int)b.style; var w = _walls[s]; var r = _roofs[s];
            return new Paint { wall = w[b.wall % w.Length], trim = b.style == TownPlan.Style.canal ? H("F7F1E6") : b.style == TownPlan.Style.port ? H("E5DACA") : H("FBF8F2"), accent = _accents[b.accent % 8], door = _doors[(b.accent / 8 + b.seed) % 8], shutter = _shutters[b.seed % 6], roof = r[b.seed % r.Length] };
        }

        static uint Hash(int a, int b, int c) { uint h = (uint)(a * 374761393 + b * 668265263 + c * 2147483647); h = (h ^ (h >> 13)) * 1274126177; return h ^ (h >> 16); }

        /// <summary>lines: the plain version of a wall piece, whose windows, shutters, doors and bands are flat panels a
        /// finger's width off the wall: they are marked for the ink lines to go round. (What she saw, 2026-12-24: lines
        /// round the windows only at the bottoms of tall buildings. Above the tenth floor the pieces are the plain ones,
        /// with nothing in their shape for the lines to find.) The whole pieces are left as they are: they have their
        /// lines from their real depth, and marking them as well (MarkWhole) makes every building within 50 m about
        /// three times as inky, which nobody asked for.</summary>
        public static bool MarkWhole = false;
        static void Add(TownMesh m, Part p, Vector3 at, int quarter, Paint? paint, byte pane, bool hollow = false, bool lines = false)
        {
            if (p == null) return;
            int k = m.v.Count; float cs = quarter == 0 ? 1 : quarter == 2 ? -1 : 0, sn = quarter == 1 ? 1 : quarter == 3 ? -1 : 0;      // (yaw by quarters: z towards x)
            for (int i = 0; i < p.v.Length; i++)
            {
                var v = p.v[i]; var n = p.n[i]; m.v.Add(new Vector3(v.x * cs + v.z * sn + at.x, v.y + at.y, v.z * cs - v.x * sn + at.z)); m.n.Add(new Vector3(n.x * cs + n.z * sn, n.y, n.z * cs - n.x * sn)); m.uv.Add(!lines || !Lined(p.s[i]) ? TownMesh.Plain : p.s[i] == Slot.Shutter ? TownMesh.RaisedLightly : TownMesh.Raised);
                var c = p.c[i];
                if (paint.HasValue)
                {
                    var q = paint.Value;
                    switch (p.s[i]) { case Slot.Wall: c = Mul(c, q.wall); break; case Slot.Trim: c = Mul(c, q.trim); break; case Slot.Accent: c = Mul(c, q.accent); break; case Slot.Door: c = Mul(c, q.door); break; case Slot.Shutter: c = Mul(c, q.shutter); break; case Slot.Roof: c = Mul(c, q.roof); break; }
                }
                if (p.s[i] == Slot.Glass) { c = Mul(c, new Color32(141, 180, 204, 255)); c.a = pane; }
                m.c.Add(c);
            }
            if (!hollow) { foreach (int i in p.t) m.t.Add(i + k); return; }
            // (opened up: no glass and no door leaf in it: the real ones are made with what is inside, Opened.cs)
            for (int i = 0; i + 2 < p.t.Length; i += 3) { if (Gap(p.s[p.t[i]]) || Gap(p.s[p.t[i + 1]]) || Gap(p.s[p.t[i + 2]])) continue; m.t.Add(p.t[i] + k); m.t.Add(p.t[i + 1] + k); m.t.Add(p.t[i + 2] + k); }
        }
        static bool Gap(Slot s) => s == Slot.Glass || s == Slot.Door;
        static bool Lined(Slot s) => s == Slot.Trim || s == Slot.Accent || s == Slot.Glass || s == Slot.Door || s == Slot.Shutter;

        // ------------------------------------------------------------------ a building

        /// <summary>The walls of a building, all its pieces: in its own space (z out of the front door, the doorstep at 0).
        /// near: every moulding on the lower floors; else the plain versions.</summary>
        public static TownMesh Walls(TownPlan.Building b, bool near, float[] hid = null)
        {
            bool hollow = near && b.Open;      // (opened up: its glass and doors are real ones, made with what is inside: Town/Opened.cs)
            hid = hid ?? new float[4]; bool Gone(int side, float upTo) => hid[side & 3] >= upTo - 0.05f;      // (a neighbour stands against it)
            var m = new TownMesh(); var paint = PaintOf(b); string st = "city_" + b.style + "_";
            int front = b.w > 3 && b.seed % 3 != 0 ? b.w / 2 : b.seed % b.w, bal = 2 + b.seed % 3;
            for (int f = 0; f < b.floors; f++)
            {
                float y = f == 0 ? 0 : 4f + (f - 1) * 3.2f; string far = near && (f < 10 || hollow) ? "" : "_far"; float up = y + (f == 0 ? 4f : 3.2f);
                for (int side = 0; side < 4; side++)
                {
                    int n = side % 2 == 0 ? b.w : b.d; float half = n * 1.5f, o = (side % 2 == 0 ? b.D : b.W) / 2;
                    if (!Gone(side, up)) for (int k = 0; k < n; k++)
                    {
                        uint h = Hash(b.seed + side * 31, k, f); string id = PieceId(b, f, side, k);
                        Add(m, Get(st + id + far), Turn(new Vector3(half - 1.5f - k * 3, y, o), side), side, paint, (byte)(1 + h % 199), hollow, MarkWhole || far.Length > 0);
                    }
                    if (!Gone(side, up) || !Gone(side + 1, up)) Add(m, Get(st + (f == 0 ? "g_corner" : "u_corner") + far), Turn(new Vector3(half, y, o), side), side, paint, 0, false, MarkWhole || far.Length > 0);
                }
            }
            float top = b.Height; string tf = near && b.floors <= 10 ? "" : "_far";
            for (int side = 0; side < 4; side++)
            {
                int n = side % 2 == 0 ? b.w : b.d; float half = n * 1.5f, o = (side % 2 == 0 ? b.D : b.W) / 2;
                if (!Gone(side, top + 1)) for (int k = 0; k < n; k++) Add(m, Get(st + "top" + tf), Turn(new Vector3(half - 1.5f - k * 3, top, o), side), side, paint, 0, false, MarkWhole || tf.Length > 0);
                Add(m, Get(st + "top_corner" + tf), Turn(new Vector3(half, top, o), side), side, paint, 0, false, MarkWhole || tf.Length > 0);
            }
            if (b.style == TownPlan.Style.canal) Add(m, Get(st + (b.seed % 3 == 0 ? "roof_b" : "roof_a")), new Vector3(0, top + 0.4f, b.D / 2), 0, paint, (byte)(1 + b.seed % 199));
            else if (b.style == TownPlan.Style.old) { if (near || b.seed % 2 == 0) Add(m, Get(st + "roof_a"), Chimney(b), 0, paint, 0); }
            else
            {
                if (b.seed % 4 != 0) Add(m, Get(st + (b.seed % 2 == 0 ? "roof_a" : "roof_b")), new Vector3((b.seed % 7 - 3) * b.W * 0.08f, top + 0.12f, (b.seed % 3 - 1) * b.D * 0.16f), b.seed % 4, paint, (byte)(1 + b.seed % 199));
                if (b.w * b.d > 30) Add(m, Get(st + "roof_a"), new Vector3(-b.W * 0.3f, top + 0.12f, -b.D * 0.2f), 0, paint, 0);
            }
            return m;
        }
        /// <summary>Which wall piece stands on floor f of a side, k pieces along it (the same for the walls and for what is inside).</summary>
        public static string PieceId(TownPlan.Building b, int f, int side, int k)
        {
            int n = side % 2 == 0 ? b.w : b.d, front = b.w > 3 && b.seed % 3 != 0 ? b.w / 2 : b.seed % b.w, bal = 2 + b.seed % 3;
            if (f == 0) return side == 0 ? (k == front ? "g_door" : b.shop ? "g_shop" : "g_window") : side == 2 && k == n / 2 ? "g_door" : "g_window";
            bool stack = (k + b.seed) % bal == 0; return side == 0 && stack && (f + b.seed) % 2 == 0 ? "u_balcony" : (Hash(b.seed, k, side) & 3) == 0 ? "u_window2" : "u_window";
        }
        public static Vector3 Turn(Vector3 p, int q) => q == 0 ? p : q == 1 ? new Vector3(p.z, p.y, -p.x) : q == 2 ? new Vector3(-p.x, p.y, -p.z) : new Vector3(-p.z, p.y, p.x);

        /// <summary>The shape of a building as it always stands: its body a hand inside the walls, its roof, and the stone it stands on.</summary>
        public static void Body(TownMesh m, TownPlan.Building b, Matrix4x4 at, bool wallsOnly = false)
        {
            bool walls = wallsOnly || !b.Open;      // (opened up: the real rooms are behind its windows; its painted walls are only drawn far off, Town.cs)
            var paint = PaintOf(b); const float In = 0.36f; float hw = b.W / 2 - In, hd = b.D / 2 - In, top = b.Height, sd = b.seed % 97 * 8;
            Vector3 P(float x, float y, float z) => at.MultiplyPoint3x4(new Vector3(x, y, z)); Vector3 D(float x, float y, float z) => at.MultiplyVector(new Vector3(x, y, z));
            for (int side = 0; side < 4; side++)
            {
                float h = side % 2 == 0 ? hw : hd, o = side % 2 == 0 ? hd : hw; int n = side % 2 == 0 ? b.w : b.d; var nn = Turn(new Vector3(0, 0, 1), side); nn = D(nn.x, nn.y, nn.z);
                Vector3 Q(float x, float y, float z) { var q = Turn(new Vector3(x, y, z), side); return P(q.x, q.y, q.z); }
                float u0 = sd + side * 100, u1 = u0 + n, s0 = side == 0 && b.shop ? 4096 : 0; var wl = paint.wall; wl.a = Look(b);      // (Town.shader draws its windows, by its look; +4096: shops along the ground)
                if (walls) m.Quad(Q(-h, 0, o), Q(h, 0, o), Q(h, 4, o), Q(-h, 4, o), wl, nn, new Vector2(u0 + s0, 0), new Vector2(u1 + s0, 0), new Vector2(u1 + s0, 1), new Vector2(u0 + s0, 1));      // (opened up: the real rooms are behind its windows)
                if (b.floors > 1 && walls) m.Quad(Q(-h, 4, o), Q(h, 4, o), Q(h, top, o), Q(-h, top, o), wl, nn, new Vector2(u0, 1), new Vector2(u1, 1), new Vector2(u1, b.floors), new Vector2(u0, b.floors));
                if (wallsOnly) continue; float g = h + In - 0.03f, go = o + In - 0.03f; m.Quad(Q(-g, -6, go), Q(g, -6, go), Q(g, 0.02f, go), Q(-g, 0.02f, go), new Color32(176, 164, 150, 0), nn);
            }
            if (wallsOnly) return;
            float W = b.W / 2, Dp = b.D / 2; var roof = paint.roof; roof.a = 0;
            void Slope(Vector3 a, Vector3 c, Vector3 d, Vector3 e, float run) { var nn = Vector3.Cross(c - a, e - a).normalized; if (nn.y < 0) nn = -nn; m.Quad(a, c, d, e, roof, nn, new Vector2(-2, run), new Vector2(-2, run), new Vector2(-2, 0), new Vector2(-2, 0)); }
            if (b.style == TownPlan.Style.old)
            {
                float x = W + 0.5f, z = Dp + 0.5f, y = top + 0.5f, up = Mathf.Min(W, Dp) * 0.52f; bool along = W >= Dp; float r = Mathf.Abs(W - Dp); float run = Mathf.Min(x, z) * 1.13f;
                Vector3 a = P(-x, y, z), c = P(x, y, z), d = P(x, y, -z), e = P(-x, y, -z), r0 = along ? P(-r, y + up, 0) : P(0, y + up, r), r1 = along ? P(r, y + up, 0) : P(0, y + up, -r);
                if (along) { Slope(a, c, r1, r0, run); Slope(d, e, r0, r1, run); Slope(c, d, r1, r1, run); Slope(e, a, r0, r0, run); }
                else { Slope(c, d, r1, r0, run); Slope(e, a, r0, r1, run); Slope(a, c, r0, r0, run); Slope(d, e, r1, r1, run); }
                m.Quad(a, c, d, e, new Color32(150, 120, 96, 0), D(0, -1, 0));
            }
            else if (b.style == TownPlan.Style.canal)
            {
                float y = top + 0.36f, up = Mathf.Min(3.0f, W * 0.85f), x = W + 0.1f, run = Mathf.Sqrt(x * x + up * up), z = Dp - 0.12f;
                Slope(P(x, y, z), P(x, y, -z), P(0, y + up, -z), P(0, y + up, z), run); Slope(P(-x, y, z), P(-x, y, -z), P(0, y + up, -z), P(0, y + up, z), run);
                var gw = paint.wall; gw.a = 0; m.Tri(P(-x, y, z), P(x, y, z), P(0, y + up, z), gw, D(0, 0, 1), TownMesh.Plain, TownMesh.Plain, TownMesh.Plain); m.Tri(P(-x, y, -z), P(x, y, -z), P(0, y + up, -z), gw, D(0, 0, -1), TownMesh.Plain, TownMesh.Plain, TownMesh.Plain);
            }
            else m.Quad(P(-W + 0.1f, top + 0.12f, Dp - 0.1f), P(W - 0.1f, top + 0.12f, Dp - 0.1f), P(W - 0.1f, top + 0.12f, -Dp + 0.1f), P(-W + 0.1f, top + 0.12f, -Dp + 0.1f), roof, D(0, 1, 0));
        }
        /// <summary>Where an old house's chimney stands: on its hipped roof, sunk a little into it (it used to stand at a fixed
        /// height, and on big roofs the roof swallowed it).</summary>
        public static Vector3 Chimney(TownPlan.Building b) { float x = (b.seed % 5 - 2) * b.W * 0.12f, z = -b.D * 0.14f; return new Vector3(x, Mathf.Max(b.Height + 0.8f, HipAt(b, x, z) - 0.35f), z); }
        /// <summary>How high an old house's hipped roof (Body) is over a point of its plan.</summary>
        public static float HipAt(TownPlan.Building b, float px, float pz)
        {
            float W = b.W / 2, Dp = b.D / 2, y = b.Height + 0.5f, up = Mathf.Min(W, Dp) * 0.52f, r = Mathf.Abs(W - Dp); bool along = W >= Dp; float e = (along ? Dp : W) + 0.5f;
            float d = along ? Mathf.Max(Mathf.Abs(pz), Mathf.Abs(px) - r) : Mathf.Max(Mathf.Abs(px), Mathf.Abs(pz) - r); return y + up * Mathf.Clamp01(1 - d / e);
        }
        public static float RoofHigh(TownPlan.Building b) => b.style == TownPlan.Style.shore ? b.Eaves : b.style == TownPlan.Style.canal ? CanalHouse.High(b) - 2.2f : b.Height + (b.style == TownPlan.Style.old ? 1.6f : b.style == TownPlan.Style.canal ? 1.8f : 0.9f);
    }
}
