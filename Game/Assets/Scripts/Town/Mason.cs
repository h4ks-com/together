using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.Town
{
    /// <summary>What something is made of: its paint, and which of the town's surfaces is under it (Art/town/skins.js).
    /// par: on brick, how much the mortar shows. id: which window it belongs to (glass and what hangs behind it).</summary>
    public struct Stuff
    {
        public Color32 c; public byte skin, par, id;
        public const byte Brick = 0, Plaster = 1, Stone = 2, Ashlar = 3, Rubble = 4, Pantile = 5, Slate = 6, Flat = 7, Wood = 8, Boards = 9, Copper = 10, Metal = 11, Leaf = 12, Cloth = 13, Thatch = 14, Flint = 15, /* (no picture under these two: par says how much they shine; Frost has a window's number too and lights up with it) */ Smooth = 16, Frost = 17, Glass = 20, Lamp = 21, Veil = 22, Room = 23, Clear = 24, /* (painted ones again: boards lapped and painted, which go level, the pattern turned; a smooth new coat; steel sheets with standing seams) */ Siding = 18, Render = 19, Seam = 25, /* (the soft light round a lamp: TownPane.shader) */ Halo = 27, /* (the light a lit window lets out over its sill and wall) */ Spill = 28, /* (the sawn end of a log: par, its radius in millimeters) */ Sawn = 29, /* (no picture: it shines of itself after dark in its own color, by the clock of the house whose number it has, or all evening; par: how strongly) */ Lit = 26;
        /// <summary>Does it have a picture of its own (Art/town/skins.js)?</summary>
        public bool Painted => skin < 16 || skin == Siding || skin == Render || skin == Seam;
        public Stuff(Color32 c, byte skin, byte par = 0, byte id = 0) { this.c = c; this.skin = skin; this.par = par; this.id = id; }
        public Stuff Dark(float k) { var s = this; s.c = new Color32((byte)Mathf.Min(255, c.r * k), (byte)Mathf.Min(255, c.g * k), (byte)Mathf.Min(255, c.b * k), c.a); return s; }
        public Stuff As(byte skin, byte par = 0) { var s = this; s.skin = skin; s.par = par; return s; }
        public static Color32 Hex(string h) { int v = Convert.ToInt32(h, 16); return new Color32((byte)(v >> 16), (byte)(v >> 8 & 255), (byte)(v & 255), 255); }
        public static Color32[] Hexes(string s) { var a = s.Split(' '); var r = new Color32[a.Length]; for (int i = 0; i < a.Length; i++) r[i] = Hex(a[i]); return r; }
    }

    /// <summary>Always the same throws of the dice for the same building.</summary>
    public struct Dice
    {
        uint s; public Dice(int seed) { s = (uint)(seed * 2654435761u + 0x9E3779B9u) | 1; F(); F(); }
        public float F() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s & 0xFFFFFF) / 16777216f; }
        public float R(float a, float b) => a + (b - a) * F();
        public int I(int n) => Mathf.Min(n - 1, (int)(F() * n));
        public bool P(float p) => F() < p;
        public T Of<T>(T[] a) => a[I(a.Length)];
        public byte Id() => (byte)(1 + I(250));
    }

    /// <summary>An opening in a wall; rise: how high the arch over it goes (0: a straight top). y1 is the very top.</summary>
    public struct Hole
    {
        public float x0, x1, y0, y1, rise;
        public Hole(float x0, float x1, float y0, float y1, float rise = 0) { this.x0 = x0; this.x1 = x1; this.y0 = y0; this.y1 = y1; this.rise = rise; }
        public float Cx => (x0 + x1) / 2; public float W => x1 - x0; public float H => y1 - y0; public float Spring => y1 - rise;
        /// <summary>The opening's edge: up the left side, over, and down the right, grown by g.</summary>
        public List<Vector3> Edge(int seg, float g = 0, float z = 0, bool sill = false)
        {
            var p = new List<Vector3> { new Vector3(x0 - g, sill ? y0 - g : y0, z) };
            if (rise <= 0.001f) { p.Add(new Vector3(x0 - g, y1 + g, z)); p.Add(new Vector3(x1 + g, y1 + g, z)); }
            else for (int i = 0; i <= seg; i++) { float a = Mathf.PI * (1 - i / (float)seg); p.Add(new Vector3(Cx + Mathf.Cos(a) * (W / 2 + g), Spring + Mathf.Sin(a) * Mathf.Max(0.004f, rise + g), z)); }
            p.Add(new Vector3(x1 + g, sill ? y0 - g : y0, z)); return p;
        }
        public float TopAt(float x) { if (rise <= 0.001f) return y1; float u = Mathf.Clamp((x - Cx) / (W / 2), -1, 1); return Spring + rise * Mathf.Sqrt(1 - u * u); }
    }

    /// <summary>Builds a building's mesh out of walls, mouldings, turned and bent things. Worked in the space of one face at a
    /// time: x to the right as you look at it, y up, z out towards you.</summary>
    public class Mason
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct Vert { public Vector3 p; public short nx, ny, nz, nw; public Color32 c; public Vector2 uv; public Color32 k; }
        static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm16, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2), new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm8, 4),
        };
        public Vert[] v = new Vert[4096]; public int nv; public int[] t = new int[8192]; public int nt;
        /// <summary>Clear panes go in a list of their own: they are drawn after everything else.</summary>
        public int[] t2 = new int[1024]; public int nt2; public bool clear;
        public int Triangles => (nt + nt2) / 3;
        /// <summary>Nothing is kept: the builders only go through the house for where its steps and landings are (Town.StepsOf),
        /// many times faster than making all of it to throw away.</summary>
        public bool dry;
        /// <summary>What is made now is as thin as a finger: a wire, the rods of an aerial. It throws no shadow: the sun is a disc and not a point, and ten meters behind a wire there is nothing left of
        /// its shadow; drawn all the same it was a row of dashes, thinner than the squares shadows are drawn in, that ran along the walls.</summary>
        public bool thin;
        /// <summary>Told of every corner as it is made (FacesTest asks who makes them).</summary>
        public Action<int> who = Watch;
        /// <summary>The same for everything that is begun on this thread from now on.</summary>
        [ThreadStatic] public static Action<int> Watch;
        public void Clear() { nv = nt = nt2 = 0; clear = false; thin = false; leaf = false; lean = 0; Shade = null; ao = 1; shift = Vector2.zero; Over = null; }
        /// <summary>Moves the surfaces' pattern along, so no two houses have the same bricks in the same places.</summary>
        /// <summary>Where on the pattern a spot of this face lies, when it isn't simply measured across it and up.</summary>
        public Func<float, float, Vector2> Over;
        public Vector2 shift; public bool swap;      // (swap: the pattern turned a quarter, for bricks standing on end)

        // the face being worked on, and how much sky reaches it
        Vector3 _o, _r = Vector3.left, _u = Vector3.up, _n = Vector3.forward; public float ao = 1; public Func<float, float, float> Shade;
        /// <summary>Everything leans out by this much a metre (old fronts do).</summary>
        public float lean;
        public void Face(Vector3 origin, int quarter)
        {
            _o = origin; _r = Quarter(Vector3.left, quarter); _n = Quarter(Vector3.forward, quarter); _u = Vector3.up;
        }
        /// <summary>A face turned by any angle (degrees round from the front).</summary>
        public void Face(Vector3 origin, float yaw) { float s = Mathf.Sin(yaw * Mathf.Deg2Rad), c = Mathf.Cos(yaw * Mathf.Deg2Rad); _o = origin; _r = new Vector3(-c, 0, s); _n = new Vector3(s, 0, c); _u = Vector3.up; }
        public struct Frame { public Vector3 o, r, u, n; public float lean; public Func<float, float, float> shade; }
        public Frame Here { get => new Frame { o = _o, r = _r, u = _u, n = _n, lean = lean, shade = Shade }; set { _o = value.o; _r = value.r; _u = value.u; _n = value.n; lean = value.lean; Shade = value.shade; } }
        /// <summary>Go on in a space of its own at a place in this one (given which way its right and its up point); put Here back after.</summary>
        public void Onto(Vector3 at, Vector3 right, Vector3 up)
        {
            right = right.normalized; var nn = Cross(right, up).normalized; up = Cross(nn, right); Vector3 W(Vector3 d) => _r * d.x + _u * d.y + _n * d.z; var o = At(at); Vector3 r = W(right), u = W(up), n = W(nn); _o = o; _r = r; _u = u; _n = n; lean = 0; Shade = null;
        }
        /// <summary>Where a place in this face's space is in the building's.</summary>
        public Vector3 At(Vector3 p) => _o + _r * p.x + _u * p.y + _n * (p.z + (lean != 0 && p.y > 0 ? p.y * lean : 0));
        static Vector3 Quarter(Vector3 p, int q) => (q & 3) == 0 ? p : (q & 3) == 1 ? new Vector3(p.z, p.y, -p.x) : (q & 3) == 2 ? new Vector3(-p.x, p.y, -p.z) : new Vector3(-p.z, p.y, p.x);

        /// <summary>What the years do to it, for TownWalls.hlsl, said in the alpha of a corner's paint (255: nothing, as everything is that isn't a house). coat: 0 an old wall outside,
        /// whose plaster may have come off, 64 a newer one; edges: the edges of blocks are worn; leaf: what is made now is a door that opens (its handle beside leafX, its foot at leafY).</summary>
        public byte coat = 255; public bool edges, leaf; public float leafX, leafY; byte _mark = 255; bool _run; float _sill, _runA, _runB;
        const float RunDown = 1.3f;      // (how far rain leaves its marks under a sill)
        static short S(float f) => (short)Mathf.Clamp(Mathf.RoundToInt(f * 32767f), -32767, 32767);
        public int V(Vector3 p, Vector3 n, float tu, float tv, in Stuff m, float shade = -1)
        {
            if (dry) return 0; if (who != null) who(nv);
            if (nv == v.Length) Array.Resize(ref v, nv * 2); if (swap) (tu, tv) = (tv, tu);
            float z = p.z + (lean != 0 && p.y > 0 ? p.y * lean : 0), a = (shade >= 0 ? shade : 1) * ao * (Shade != null ? Shade(p.x, p.y) : 1); var w = _r * n.x + _u * n.y + _n * n.z; float l = w.magnitude; if (l > 1e-6f) w /= l; var paint = m.c; byte id = m.id;
            if (leaf && (m.skin == Stuff.Wood || m.skin == Stuff.Boards)) { paint.a = (byte)(192 + Mathf.RoundToInt(Mathf.Clamp01((p.y - leafY) / 2.4f) * 62)); id = (byte)Mathf.RoundToInt(Mathf.Clamp01((p.x - leafX) * 0.5f + 0.5f) * 255); }
            else if (_mark != 255) { paint.a = _mark; if (_run) { paint.a = (byte)(_mark + Mathf.RoundToInt(Mathf.Clamp01(1 - (_sill - p.y) / RunDown) * 63)); id = (byte)Mathf.RoundToInt(Mathf.Clamp01((p.x - _runA) / (_runB - _runA)) * 255); } }
            else if (coat != 255 && (m.skin >= Stuff.Pantile && m.skin <= Stuff.Flat || m.skin == Stuff.Thatch)) paint.a = coat;      // (its roof: moss on an old one)
            v[nv] = new Vert { p = _o + _r * p.x + _u * p.y + _n * z, nx = S(w.x), ny = S(w.y), nz = S(w.z), nw = thin ? (short)32767 : (short)0, c = paint, uv = Over != null && m.Painted ? Over(p.x, p.y) : new Vector2(tu + (m.Painted ? shift.x : 0), tv + (m.Painted ? shift.y : 0)), k = new Color32(m.skin, m.par, id, (byte)Mathf.Clamp(a * 255f, 0, 255)) };
            return nv++;
        }
        public void T(int a, int b, int c)
        {
            if (dry) return;
            if (clear) { if (nt2 + 3 > t2.Length) Array.Resize(ref t2, t2.Length * 2); t2[nt2++] = a; t2[nt2++] = b; t2[nt2++] = c; return; }
            if (nt + 3 > t.Length) Array.Resize(ref t, t.Length * 2); t[nt++] = a; t[nt++] = b; t[nt++] = c;
        }
        public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);

        static Vector2 Flat(Vector3 p, Vector3 n) { float x = Mathf.Abs(n.x), y = Mathf.Abs(n.y), z = Mathf.Abs(n.z); return y > x && y > z ? new Vector2(p.x, p.z) : x > z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y); }
        /// <summary>Four corners in order round the edge, seen from the side n points to.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, in Stuff m, float shade = -1)
        {
            Vector2 ua = Flat(a, n), ub = Flat(b, n), uc = Flat(c, n), ud = Flat(d, n); Quad(a, b, c, d, n, n, n, n, ua, ub, uc, ud, m, shade);
        }
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, in Stuff m, float shade = -1)
        {
            var g = Cross(c - a, d - b); if (g.sqrMagnitude < 1e-12f) return; int i = V(a, na, ua.x, ua.y, m, shade), j = V(b, nb, ub.x, ub.y, m, shade), k = V(c, nc, uc.x, uc.y, m, shade), l = V(d, nd, ud.x, ud.y, m, shade);
            if (Vector3.Dot(g, na + nb + nc + nd) > 0) { T(i, k, j); T(i, l, k); } else { T(i, j, k); T(i, k, l); }
        }
        /// <summary>The light of a lit window (id: whose) where it falls: on its sill, up the sides of the opening and under its head, dying toward the street; and behind its panes (at glass) a breath of
        /// it, so that they burn warm. deep: how far back the frame stands, sill: how far the sill sticks out. Laid a hair before what it lights, among the clear panes: no draw of its own.</summary>
        public void Spill(Hole h, float deep, float sill, float glass, byte id, byte behind = 3, bool round = false)
        {
            if (dry) return; var s = new Stuff(new Color32(255, 255, 255, 255), Stuff.Spill, 0, id); bool was = clear; clear = true; const float e = 0.004f; float top = h.rise > 0.001f ? h.Spring : h.y1; Vector2 a = new Vector2(0, 0), b = new Vector2(0, 1), c = new Vector2(1, 1), d = new Vector2(1, 0);
            void On(Vector3 p, Vector3 q, Vector3 r, Vector3 t, Vector3 n, byte what) { s.par = what; s.c = new Color32((byte)Mathf.Clamp((t - p).magnitude * 50f, 1, 255), (byte)Mathf.Clamp((q - p).magnitude * 50f, 1, 255), 255, 255); /* (its size, for what is drawn on it) */ Quad(p, q, r, t, n, n, n, n, a, b, c, d, s, 1); }
            On(new Vector3(h.x0, h.y0 + e, -deep), new Vector3(h.x0, h.y0 + e, sill - 0.003f), new Vector3(h.x1, h.y0 + e, sill - 0.003f), new Vector3(h.x1, h.y0 + e, -deep), Vector3.up, 1);
            On(new Vector3(h.x0 + e, h.y0, -deep), new Vector3(h.x0 + e, h.y0, -e), new Vector3(h.x0 + e, top, -e), new Vector3(h.x0 + e, top, -deep), Vector3.right, 2); On(new Vector3(h.x1 - e, h.y0, -deep), new Vector3(h.x1 - e, h.y0, -e), new Vector3(h.x1 - e, top, -e), new Vector3(h.x1 - e, top, -deep), Vector3.left, 2);
            if (h.rise <= 0.001f) On(new Vector3(h.x0, h.y1 - e, -deep), new Vector3(h.x0, h.y1 - e, -e), new Vector3(h.x1, h.y1 - e, -e), new Vector3(h.x1, h.y1 - e, -deep), Vector3.down, 2);
            if (glass > 0) { float f = 0.07f; On(new Vector3(h.x0 + f, h.y0 + f, -glass), new Vector3(h.x0 + f, top - f, -glass), new Vector3(h.x1 - f, top - f, -glass), new Vector3(h.x1 - f, h.y0 + f, -glass), Vector3.forward, behind); }
            if (round && glass > 0) { const float o = 0.42f, z = 0.07f; On(new Vector3(h.x0 - o, h.y0 - o, z), new Vector3(h.x0 - o, top + o, z), new Vector3(h.x1 + o, top + o, z), new Vector3(h.x1 + o, h.y0 - o, z), Vector3.forward, 9); }      // (what frame, sill and the wall close by have of it, dying away to nothing)
            clear = was;
        }
        /// <summary>A log lying along the face's own depth, from z0 out to z1 where its sawn end shows: never quite round, its bark along it.</summary>
        public void Log(Vector3 at, float r, float z0, float z1, int sides, float turn, in Stuff bark, in Stuff wood)
        {
            if (dry) return; var end = new Stuff(wood.c, Stuff.Sawn, (byte)Mathf.Clamp(r * 1000, 1, 255)); float R(float a) => r * (1 + 0.045f * Mathf.Sin(2 * a + turn) + 0.02f * Mathf.Sin(3 * a + turn * 2.3f)); Vector3 E(float a) => new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
            int mid = V(at + Vector3.forward * z1, Vector3.forward, 0, 0, end); int was = -1; for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides; var e = E(a) * R(a); int k = V(at + e + Vector3.forward * z1, Vector3.forward, e.x, e.y, end); if (i > 0) { var g = Cross(E(a - 0.1f), E(a)); if (g.z > 0) T(mid, k, was); else T(mid, was, k); } was = k; if (i == 0) continue;
                float b = (i - 1) * Mathf.PI * 2 / sides; var q = E(b) * R(b); Quad(at + q + Vector3.forward * z0, at + e + Vector3.forward * z0, at + e + Vector3.forward * z1, at + q + Vector3.forward * z1, E(b), E(a), E(a), E(b), new Vector2(b * r, z0), new Vector2(a * r, z0), new Vector2(a * r, z1), new Vector2(b * r, z1), bark);
            }
        }
        /// <summary>The soft light round a lamp (how far it reaches): four corners in one place, which the glass's shader turns to whoever looks. Among the clear panes: no draw of its own.</summary>
        public void Halo(Vector3 p, float reach, Color32 c)
        {
            if (dry) return; var s = new Stuff(c, Stuff.Halo, (byte)Mathf.Clamp(reach * 100f, 1, 255)); var f = Vector3.forward; int a = V(p, f, -1, -1, s, 1), b = V(p, f, -1, 1, s, 1), d = V(p, f, 1, 1, s, 1), e = V(p, f, 1, -1, s, 1); bool was = clear; clear = true; T(a, b, d); T(a, d, e); clear = was;
        }
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 n, in Stuff m, float shade = -1)
        {
            var g = Cross(b - a, c - a); if (g.sqrMagnitude < 1e-12f) return; Vector2 ua = Flat(a, n), ub = Flat(b, n), uc = Flat(c, n); int i = V(a, n, ua.x, ua.y, m, shade), j = V(b, n, ub.x, ub.y, m, shade), k = V(c, n, uc.x, uc.y, m, shade);
            if (Vector3.Dot(g, n) > 0) T(i, k, j); else T(i, j, k);
        }

        // ------------------------------------------------------------------ boxes

        public const int L = 1, R = 2, Up = 4, Dn = 8, Bk = 16, All = 15;
        /// <summary>A block, its front edges eased by e. sides: which of its sides show.</summary>
        public void Box(float x0, float x1, float y0, float y1, float z0, float z1, in Stuff m, float e = 0, int sides = All, float shade = -1)
        {
            if (x1 - x0 < 1e-4f || y1 - y0 < 1e-4f) return; e = Mathf.Min(e, Mathf.Min(x1 - x0, y1 - y0, (z1 - z0) * 2) * 0.35f); float z = z1 - e; var f = Vector3.forward; bool wasSwap = swap; if ((m.skin == Stuff.Wood || m.skin == Stuff.Boards && y1 - y0 < 0.32f) && x1 - x0 > (y1 - y0) * 1.6f) swap = true;      // (a beam's grain goes along it)
            Quad(new Vector3(x0 + e, y0 + e, z1), new Vector3(x0 + e, y1 - e, z1), new Vector3(x1 - e, y1 - e, z1), new Vector3(x1 - e, y0 + e, z1), f, m, shade);
            if (e > 0)
            {
                if (edges) _mark = 176;
                if ((sides & L) != 0) Quad(new Vector3(x0, y0, z), new Vector3(x0, y1, z), new Vector3(x0 + e, y1 - e, z1), new Vector3(x0 + e, y0 + e, z1), new Vector3(-0.7f, 0, 0.7f), m, shade);
                if ((sides & R) != 0) Quad(new Vector3(x1, y0, z), new Vector3(x1, y1, z), new Vector3(x1 - e, y1 - e, z1), new Vector3(x1 - e, y0 + e, z1), new Vector3(0.7f, 0, 0.7f), m, shade);
                if ((sides & Up) != 0) Quad(new Vector3(x0, y1, z), new Vector3(x1, y1, z), new Vector3(x1 - e, y1 - e, z1), new Vector3(x0 + e, y1 - e, z1), new Vector3(0, 0.7f, 0.7f), m, shade);
                if ((sides & Dn) != 0) Quad(new Vector3(x0, y0, z), new Vector3(x1, y0, z), new Vector3(x1 - e, y0 + e, z1), new Vector3(x0 + e, y0 + e, z1), new Vector3(0, -0.7f, 0.7f), m, shade);
                _mark = 255;
            }
            if ((sides & L) != 0) Quad(new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x0, y1, z), new Vector3(x0, y0, z), Vector3.left, m, shade);
            if ((sides & R) != 0) Quad(new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z), new Vector3(x1, y0, z), Vector3.right, m, shade);
            if ((sides & Up) != 0) Quad(new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z), new Vector3(x0, y1, z), Vector3.up, m, shade);
            if ((sides & Dn) != 0) Quad(new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y0, z), new Vector3(x0, y0, z), Vector3.down, m, shade);
            if ((sides & Bk) != 0) Quad(new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y0, z0), Vector3.back, m, shade);
            swap = wasSwap;
        }

        // ------------------------------------------------------------------ walls with openings

        /// <summary>A wall whose left and right edges are given at some heights (straight between), with openings cut in it.</summary>
        public void Wall(List<(float y, float x0, float x1)> edge, float z, List<Hole> holes, in Stuff m, params float[] more)
        {
            float lo = edge[0].y, hi = edge[edge.Count - 1].y; var ys = new List<float>(); var xs = new List<float>(); foreach (var e in edge) ys.Add(e.y); foreach (float y in more) if (y > lo && y < hi) ys.Add(y);
            if (holes != null) foreach (var h in holes) { if (h.y0 > lo && h.y0 < hi) ys.Add(h.y0); if (h.y1 > lo && h.y1 < hi) ys.Add(h.y1); if (h.rise > 0 && h.Spring > lo && h.Spring < hi) ys.Add(h.Spring); xs.Add(h.x0); xs.Add(h.x1); if (h.rise > 0.001f) xs.Add(h.Cx); }
            ys.Sort(); xs.Sort(); var f = Vector3.forward; for (int i = xs.Count - 1; i > 0; i--) if (xs[i] - xs[i - 1] < 0.002f) xs.RemoveAt(i);
            (float, float) At(float y, bool above) { for (int i = 0; i + 1 < edge.Count; i++) { var a = edge[i]; var b = edge[i + 1]; if (b.y - a.y < 1e-5f) continue; if (above ? y >= a.y - 1e-5f && y < b.y - 1e-5f : y > a.y + 1e-5f && y <= b.y + 1e-5f) { float q = Mathf.Clamp01((y - a.y) / (b.y - a.y)); return (Mathf.Lerp(a.x0, b.x0, q), Mathf.Lerp(a.x1, b.x1, q)); } } return (edge[edge.Count - 1].x0, edge[edge.Count - 1].x1); }
            _mark = coat;
            for (int i = 0; i + 1 < ys.Count; i++)
            {
                float y0 = ys[i], y1 = ys[i + 1]; if (y1 - y0 < 1e-4f) continue; float mid = (y0 + y1) / 2; var (l0, r0) = At(y0, true); var (l1, r1) = At(y1, false); float a = Mathf.Max(l0, l1) + 0.003f, b = Mathf.Min(r0, r1) - 0.003f, p0 = l0, p1 = l1;
                for (int j = 0; j <= xs.Count; j++)
                {
                    bool end = j == xs.Count; if (!end && (xs[j] <= a || xs[j] >= b)) continue; float q0 = end ? r0 : xs[j], q1 = end ? r1 : xs[j], c = (p0 + p1 + q0 + q1) / 4; bool open = false;
                    if (holes != null) foreach (var h in holes) if (mid > h.y0 && mid < h.y1 && c > h.x0 && c < h.x1) { open = true; break; }
                    if (!open)
                    {
                        // (rain off the sill of the nearest opening over this piece)
                        if (coat != 255 && holes != null) { float at = 1e9f; foreach (var h in holes) if (c > h.x0 && c < h.x1 && h.y0 > mid && h.y0 < at && h.y0 - y1 < RunDown) { at = h.y0; _sill = h.y0; _runA = h.x0; _runB = h.x1; _run = true; } }
                        Quad(new Vector3(p0, y0, z), new Vector3(p1, y1, z), new Vector3(q1, y1, z), new Vector3(q0, y0, z), f, m); _run = false;
                    }
                    p0 = q0; p1 = q1;
                }
            }
            // the corners over the arches
            if (holes != null) foreach (var h in holes) if (h.rise > 0.001f && h.y1 <= hi + 0.01f)
            {
                const int N = 12; Vector3 P(int i) { float u = Mathf.PI * (1 - i / (float)N); return new Vector3(h.Cx + Mathf.Cos(u) * h.W / 2, h.Spring + Mathf.Sin(u) * h.rise, z); }
                for (int i = 0; i < N; i++) Tri(new Vector3(i < N / 2 ? h.x0 : h.x1, h.y1, z), P(i), P(i + 1), f, m);
            }
            _mark = 255;
        }
        public void Wall(float x0, float x1, float y0, float y1, float z, List<Hole> holes, in Stuff m, params float[] more) => Wall(new List<(float, float, float)> { (y0, x0, x1), (y1, x0, x1) }, z, holes, m, more);
        /// <summary>The thickness of the wall seen inside an opening, from z back by deep.</summary>
        public void Reveal(Hole h, float z, float deep, in Stuff m, int seg = 12, bool floor = true)
        {
            var e = h.Edge(seg, 0, z); var b = new Vector3(0, 0, -deep);
            for (int i = 0; i + 1 < e.Count; i++) { Vector3 p = e[i], q = e[i + 1], d = (q - p).normalized, n = new Vector3(d.y, -d.x, 0); Quad(p, q, q + b, p + b, n, m, 0.74f); }
            if (floor) Quad(new Vector3(h.x0, h.y0, z), new Vector3(h.x1, h.y0, z), new Vector3(h.x1, h.y0, z - deep), new Vector3(h.x0, h.y0, z - deep), Vector3.up, m, 0.9f);
        }

        // ------------------------------------------------------------------ mouldings

        /// <summary>A moulding drawn along a path that lies in the plane whose normal is N. Its cut: points (out from the path,
        /// along N), so ordered that its face is on the right hand going along. Corners are mitred.</summary>
        public void Run(List<Vector3> path, Vector3 N, Vector2[] cut, in Stuff m, bool ends = true, bool loop = false, float bend = 40f, float shade = -1)
        {
            int n = path.Count; if (n < 2) return; int segs = loop ? n : n - 1; float cosB = Mathf.Cos(bend * Mathf.Deg2Rad);
            Vector3 Dir(int i) => (path[(i + 1) % n] - path[i % n]).normalized; Vector3 Side(Vector3 d) => Cross(N, d).normalized;
            var at = new Vector3[n]; var soft = new bool[n]; var nrm = new Vector3[n];      // at each corner: which way is out, stretched to mitre
            for (int i = 0; i < n; i++)
            {
                bool first = !loop && i == 0, last = !loop && i == n - 1; Vector3 s0 = Side(first ? Dir(0) : Dir((i + n - 1) % n)), s1 = Side(last ? Dir(n - 2) : Dir(i)); if (first) s0 = s1; if (last) s1 = s0;
                var mid = (s0 + s1).normalized; if (mid.sqrMagnitude < 0.5f) mid = s1; float k = Mathf.Max(0.25f, Vector3.Dot(mid, s1)); at[i] = mid / k; nrm[i] = mid; soft[i] = Vector3.Dot(s0, s1) > cosB && Vector3.Dot(s0, s1) < 0.99999f;
            }
            bool wasSwap = swap; if (m.skin == Stuff.Wood) swap = true;      // (the grain goes along a moulding, not over it)
            float along = 0; var across = new float[cut.Length]; for (int j = 1; j < cut.Length; j++) across[j] = across[j - 1] + (cut[j] - cut[j - 1]).magnitude;
            for (int i = 0; i < segs; i++)
            {
                int q = (i + 1) % n; Vector3 d = Dir(i), s = Side(d); float len = (path[q] - path[i]).magnitude; if (len < 1e-5f) continue;
                for (int j = 0; j + 1 < cut.Length; j++)
                {
                    Vector2 a = cut[j], b = cut[j + 1], e = (b - a).normalized; Vector3 face = s * e.y - N * e.x, f0 = soft[i] ? nrm[i] * e.y - N * e.x : face, f1 = soft[q] ? nrm[q] * e.y - N * e.x : face;
                    Vector3 pa = path[i] + at[i] * a.x + N * a.y, pb = path[i] + at[i] * b.x + N * b.y, qa = path[q] + at[q] * a.x + N * a.y, qb = path[q] + at[q] * b.x + N * b.y;
                    Quad(pa, pb, qb, qa, f0, f0, f1, f1, new Vector2(along, across[j]), new Vector2(along, across[j + 1]), new Vector2(along + len, across[j + 1]), new Vector2(along + len, across[j]), m, shade);
                }
                along += len;
            }
            if (ends && !loop)
                for (int w = 0; w < 2; w++)
                {
                    int i = w == 0 ? 0 : n - 1; var d = w == 0 ? -Dir(0) : Dir(n - 2); var c0 = path[i] + at[i] * cut[0].x + N * cut[0].y;
                    for (int j = 1; j + 1 < cut.Length; j++) Tri(c0, path[i] + at[i] * cut[j].x + N * cut[j].y, path[i] + at[i] * cut[j + 1].x + N * cut[j + 1].y, d, m, shade);
                }
            swap = wasSwap;
        }
        /// <summary>A flat band round an opening, w wide and standing t out from z, along its edge.</summary>
        public void Band(List<Vector3> edge, float w, float t, in Stuff m, float ease = 0.008f, bool ends = true, float back = 0)
            => Run(edge, Vector3.forward, ease > 0 ? new[] { new Vector2(w, -back), new Vector2(w, t - ease), new Vector2(w - ease, t), new Vector2(ease, t), new Vector2(0, t - ease), new Vector2(0, -back) } : new[] { new Vector2(w, -back), new Vector2(w, t), new Vector2(0, t), new Vector2(0, -back) }, m, ends);
        /// <summary>A cornice or string course along the top of a wall from x0 to x1 at height y, turning back round the corners where
        /// asked. Its cut: (out, up) from the wall at its underside to the wall at its top.</summary>
        public void Cornice(float x0, float x1, float y, float z, Vector2[] cut, in Stuff m, float backL = 0, float backR = 0, float shade = -1)
        {
            var p = new List<Vector3>(); if (backR > 0) p.Add(new Vector3(x1, y, z - backR)); p.Add(new Vector3(x1, y, z)); p.Add(new Vector3(x0, y, z)); if (backL > 0) p.Add(new Vector3(x0, y, z - backL)); Run(p, Vector3.up, cut, m, true, false, 40, shade);
        }
        public static Vector2[] Cut(params float[] a) { var r = new Vector2[a.Length / 2]; for (int i = 0; i < r.Length; i++) r[i] = new Vector2(a[i * 2], a[i * 2 + 1]); return r; }
        /// <summary>A classical cornice's cut, h high and out by o: a little bead, a hollow, a fascia and a rounded top.</summary>
        public static Vector2[] Crown(float h, float o) => Cut(0, 0, 0.12f * o, 0, 0.12f * o, 0.12f * h, 0.22f * o, 0.20f * h, 0.30f * o, 0.34f * h, 0.55f * o, 0.46f * h, 0.78f * o, 0.50f * h, 0.78f * o, 0.68f * h, 0.84f * o, 0.70f * h, 0.94f * o, 0.80f * h, o, 0.92f * h, o, h, 0, h + 0.05f * o);
        public static Vector2[] Ledge(float h, float o) => Cut(0, 0, 0.5f * o, 0.12f * h, 0.62f * o, 0.42f * h, o, 0.55f * h, o, 0.9f * h, 0.94f * o, h, 0, h + 0.12f * o);

        // ------------------------------------------------------------------ turned and bent things

        /// <summary>Turned on a lathe about an upright: (radius, height) from the bottom up.</summary>
        public void Turned(Vector3 at, Vector2[] cut, int seg, in Stuff m, float from = 0, float round = 360, float shade = -1)
        {
            int k = cut.Length; var nr = new Vector2[k]; for (int j = 0; j < k; j++) { var a = cut[Mathf.Max(0, j - 1)]; var b = cut[Mathf.Min(k - 1, j + 1)]; var d = (b - a).normalized; nr[j] = new Vector2(d.y, -d.x); }
            for (int j = 0; j + 1 < k; j++)
            {
                Vector2 a = cut[j], b = cut[j + 1]; if ((b - a).sqrMagnitude < 1e-9f) continue; var e = (b - a).normalized; var hard = new Vector2(e.y, -e.x); Vector2 na = Vector2.Dot(nr[j], hard) > 0.8f ? nr[j] : hard, nb = Vector2.Dot(nr[j + 1], hard) > 0.8f ? nr[j + 1] : hard;
                for (int i = 0; i < seg; i++)
                {
                    float t0 = (from + round * i / seg) * Mathf.Deg2Rad, t1 = (from + round * (i + 1) / seg) * Mathf.Deg2Rad; Vector3 d0 = new Vector3(Mathf.Cos(t0), 0, Mathf.Sin(t0)), d1 = new Vector3(Mathf.Cos(t1), 0, Mathf.Sin(t1)); float r = Mathf.Max(a.x, b.x);
                    Vector3 p0 = at + d0 * a.x + Vector3.up * a.y, p1 = at + d0 * b.x + Vector3.up * b.y, p2 = at + d1 * b.x + Vector3.up * b.y, p3 = at + d1 * a.x + Vector3.up * a.y;
                    if (a.x < 1e-4f) p3 = p0; if (b.x < 1e-4f) p2 = p1; Round(p0, p1, p2, p3, d0 * na.x + Vector3.up * na.y, d0 * nb.x + Vector3.up * nb.y, d1 * nb.x + Vector3.up * nb.y, d1 * na.x + Vector3.up * na.y, t0 * r, t1 * r, a.y, b.y, m, shade);
                }
            }
        }
        void Round(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, float u0, float u1, float v0, float v1, in Stuff m, float shade)
        {
            var hint = na + nb + nc + nd; int i = V(a, na, u0, v0, m, shade), j = V(b, nb, u0, v1, m, shade), k = V(c, nc, u1, v1, m, shade), l = V(d, nd, u1, v0, m, shade);
            var g = Cross(b - a, c - a); if (g.sqrMagnitude > 1e-13f) { if (Vector3.Dot(g, hint) > 0) T(i, k, j); else T(i, j, k); } g = Cross(c - a, d - a); if (g.sqrMagnitude > 1e-13f) { if (Vector3.Dot(g, hint) > 0) T(i, l, k); else T(i, k, l); }
        }
        /// <summary>A bar bent along a path. r2: how thick it is at its end (as at its start if none is given).</summary>
        public void Bar(IList<Vector3> path, float r, int seg, in Stuff m, bool caps = true, float shade = -1, float flat = 1, float r2 = -1)
        {
            int n = path.Count; if (n < 2) return; Vector3 up = Vector3.zero; var ring = new Vector3[n, seg]; var nor = new Vector3[n, seg]; float along = 0; var run = new float[n];
            for (int i = 0; i < n; i++)
            {
                var d = (path[Mathf.Min(n - 1, i + 1)] - path[Mathf.Max(0, i - 1)]).normalized; if (i == 0) up = Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.forward; var s = Cross(d, up).normalized; up = Cross(s, d).normalized; if (i > 0) along += (path[i] - path[i - 1]).magnitude; run[i] = along;
                for (int k = 0; k < seg; k++) { float a = 2 * Mathf.PI * (k + 0.5f) / seg; var o = s * Mathf.Cos(a) + up * (Mathf.Sin(a) * flat); ring[i, k] = path[i] + o * (r2 < 0 ? r : Mathf.Lerp(r, r2, i / (n - 1f))); nor[i, k] = (s * Mathf.Cos(a) * flat + up * Mathf.Sin(a)).normalized; }
            }
            for (int i = 0; i + 1 < n; i++) for (int k = 0; k < seg; k++) { int q = (k + 1) % seg; Round(ring[i, k], ring[i + 1, k], ring[i + 1, q], ring[i, q], nor[i, k], nor[i + 1, k], nor[i + 1, q], nor[i, q], k * 0.02f, (k + 1) * 0.02f, run[i], run[i + 1], m, shade); }
            if (caps) for (int w = 0; w < 2; w++) { int i = w == 0 ? 0 : n - 1; var d = w == 0 ? path[0] - path[1] : path[n - 1] - path[n - 2]; for (int k = 1; k + 1 < seg; k++) Tri(ring[i, 0], ring[i, k], ring[i, k + 1], d.normalized, m, shade); }
        }
        public void Bar(Vector3 a, Vector3 b, float r, int seg, in Stuff m, bool caps = false, float shade = -1) => Bar(new[] { a, b }, r, seg, m, caps, shade);
        public void Ball(Vector3 at, float r, in Stuff m, int seg = 8, int rings = 5) { var c = new Vector2[rings + 1]; for (int i = 0; i <= rings; i++) { float a = Mathf.PI * (i / (float)rings - 0.5f); c[i] = new Vector2(i == 0 || i == rings ? 0 : Mathf.Cos(a) * r, Mathf.Sin(a) * r); } Turned(at, c, seg, m); }

        /// <summary>A flat shape (points round its edge, seen from the front), thick from z0 to z1, its rim showing. The shape must be
        /// one you could cut into slices from its first point.</summary>
        public void Plate(IList<Vector2> edge, float z0, float z1, in Stuff m, float shade = -1, bool back = false)
        {
            int n = edge.Count; Vector2 c = Vector2.zero; foreach (var p in edge) c += p; c /= n; float area = 0; for (int i = 0; i < n; i++) { var a = edge[i]; var b = edge[(i + 1) % n]; area += a.x * b.y - b.x * a.y; }
            for (int i = 0; i < n; i++)
            {
                Vector2 a = edge[i], b = edge[(i + 1) % n]; Tri(new Vector3(c.x, c.y, z1), new Vector3(a.x, a.y, z1), new Vector3(b.x, b.y, z1), Vector3.forward, m, shade); if (back) Tri(new Vector3(c.x, c.y, z0), new Vector3(a.x, a.y, z0), new Vector3(b.x, b.y, z0), Vector3.back, m, shade);
                var d = (b - a).normalized; var o = area > 0 ? new Vector3(d.y, -d.x, 0) : new Vector3(-d.y, d.x, 0); Quad(new Vector3(a.x, a.y, z0), new Vector3(a.x, a.y, z1), new Vector3(b.x, b.y, z1), new Vector3(b.x, b.y, z0), o, m, shade);
            }
        }
        /// <summary>A ribbon of stone curling along a path in the face's plane: its width at the start and end, its thickness out.</summary>
        public void Curl(IList<Vector2> path, float w0, float w1, float z0, float z1, in Stuff m, float shade = -1, bool back = false)
        {
            int n = path.Count; var l = new Vector2[n]; var r = new Vector2[n]; for (int i = 0; i < n; i++) { var d = (path[Mathf.Min(n - 1, i + 1)] - path[Mathf.Max(0, i - 1)]).normalized; var o = new Vector2(-d.y, d.x) * Mathf.Lerp(w0, w1, i / (n - 1f)) * 0.5f; l[i] = path[i] + o; r[i] = path[i] - o; }
            Vector3 P(Vector2 q, float z) => new Vector3(q.x, q.y, z); float ez = Mathf.Min(0.012f, (z1 - z0) * 0.4f);
            for (int i = 0; i + 1 < n; i++)
            {
                Vector2 la = Vector2.Lerp(l[i], path[i], 0.22f), lb = Vector2.Lerp(l[i + 1], path[i + 1], 0.22f), ra = Vector2.Lerp(r[i], path[i], 0.22f), rb = Vector2.Lerp(r[i + 1], path[i + 1], 0.22f); Quad(P(la, z1), P(lb, z1), P(rb, z1), P(ra, z1), Vector3.forward, m, shade); if (back) Quad(P(l[i], z0), P(l[i + 1], z0), P(r[i + 1], z0), P(r[i], z0), Vector3.back, m, shade);
                Vector2 ol = (l[i] - path[i]).normalized, or = -ol; Quad(P(l[i], z1 - ez), P(l[i + 1], z1 - ez), P(lb, z1), P(la, z1), new Vector3(ol.x, ol.y, 1), m, shade); Quad(P(r[i], z1 - ez), P(r[i + 1], z1 - ez), P(rb, z1), P(ra, z1), new Vector3(or.x, or.y, 1), m, shade);
                Quad(P(l[i], z0), P(l[i + 1], z0), P(l[i + 1], z1 - ez), P(l[i], z1 - ez), new Vector3(ol.x, ol.y, 0), m, shade); Quad(P(r[i], z0), P(r[i + 1], z0), P(r[i + 1], z1 - ez), P(r[i], z1 - ez), new Vector3(or.x, or.y, 0), m, shade);
            }
        }

        /// <summary>A flat stroke w wide along a path on the face.</summary>
        public void Stroke(IList<Vector2> p, float w, float z, in Stuff m)
        {
            int n = p.Count; Vector3 P(Vector2 q) => new Vector3(q.x, q.y, z); Vector2 D(int i) => (p[i + 1] - p[i]).normalized; Vector2 O(int i, int at) { var d = D(i); int j = at == 0 ? i - 1 : i + 1; if (j >= 0 && j < n - 1 && Vector2.Dot(D(j), d) > 0.75f) d = (d + D(j)).normalized; return new Vector2(-d.y, d.x) * (w / 2); }
            for (int i = 0; i + 1 < n; i++) { Vector2 a = O(i, 0), b = O(i, 1); Quad(P(p[i] + a), P(p[i + 1] + b), P(p[i + 1] - b), P(p[i] - a), Vector3.forward, m); }
        }
        /// <summary>Four corners of something that may be bent: its normal is worked out, turned towards 'to'.</summary>
        public void Free(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 to, in Stuff m, float shade = -1) { var n = Cross(c - a, d - b).normalized; if (Vector3.Dot(n, to) < 0) n = -n; Quad(a, b, c, d, n, m, shade); }

        // ------------------------------------------------------------------ leaves and flowers

        /// <summary>The same number for the same spot, 0 to 1: no two leaves or flowers quite alike, and nobody's throws of the dice are used up for it.</summary>
        static float Luck(Vector3 p, float k) { float f = Mathf.Sin(p.x * 127.1f + p.y * 311.7f + p.z * 74.7f + k) * 4375.5f; return f - Mathf.Floor(f); }
        /// <summary>A leaf: from its stem at p along d, its face towards n. A small one is seen close by: it bends over toward its tip, lies in a fold along its
        /// lighter middle vein, and is rounded; a big one stands for many from further off and is a folded lozenge.</summary>
        public void Leaf(Vector3 p, Vector3 d, Vector3 n, float len, float wide, in Stuff m, float shade = -1)
        {
            if (dry) return;
            if (m.skin == Stuff.Leaf && len > 0.02f && (len < 0.118f || wide < len * 0.1f)) { Bent(p, d, n, len, wide, m, shade); return; }
            Fold(p, d, n, len, wide, m, shade);
        }
        void Fold(Vector3 p, Vector3 d, Vector3 n, float len, float wide, in Stuff m, float shade)
        {
            var s = Cross(d, n).normalized; Vector3 tip = p + d * len, a = p + d * (len * 0.45f) + s * wide + n * (len * 0.10f), b = p + d * (len * 0.45f) - s * wide + n * (len * 0.10f); Vector3 na = (n * 1.6f + s * 0.5f).normalized, nb = (n * 1.6f - s * 0.5f).normalized;
            int i = V(p, n, p.x, p.y, m, shade * (shade > 0 ? 0.85f : 1)), j = V(a, na, a.x, a.y, m, shade), k = V(tip, n, tip.x, tip.y, m, shade), l = V(b, nb, b.x, b.y, m, shade); T(i, j, k); T(i, k, l); T(i, k, j); T(i, l, k);
        }
        void Bent(Vector3 p, Vector3 d, Vector3 n, float len, float wide, in Stuff m, float shade)
        {
            var e = Cross(d, n).normalized; var up = Cross(e, d).normalized; if (Vector3.Dot(up, n) < 0) up = -up; float luck = Luck(p, 0), drop = len * Mathf.Lerp(0.04f, 0.24f, luck), twist = (Luck(p, 3) - 0.5f) * 0.5f, k = Mathf.Lerp(0.95f, 1.06f, Luck(p, 7)); Stuff body = m.Dark(k), vein = m.Dark(k * 1.17f), edge = m.Dark(k * 0.93f);
            Vector3 At(float t, float x) { float h = len * 0.20f * Mathf.Sin(t * 2.4f) - drop * t * t; var c = Mathf.Cos(twist * t); var q = Mathf.Sin(twist * t); return p + d * (t * len) + e * (x * wide * c) + up * (h + Mathf.Abs(x) * wide * 0.34f + x * wide * q); }
            int foot = V(p, n, p.x, p.y, vein, shade * (shade > 0 ? 0.72f : 1)), was = -1; Vector3 nl = (up * 1.5f + e * 0.75f).normalized, nr = (up * 1.5f - e * 0.75f).normalized;
            // (x of a row: how wide it is there; the profile of a rounded leaf that ends in a point)
            for (int i = 0; i < 3; i++)
            {
                float t = i == 0 ? 0.20f : i == 1 ? 0.48f : 0.78f, x = i == 0 ? 0.74f : i == 1 ? 1.06f : 0.66f; Vector3 a = At(t, x), c = At(t, 0), b = At(t, -x); var back = d * (0.55f * (t - 0.35f)); int A = V(a, nl + back, a.x, a.y, edge, shade), C = V(c, up + back, c.x, c.y, i < 2 ? vein : body, shade), B = V(b, nr + back, b.x, b.y, edge, shade);
                if (was < 0) { Both(foot, A, C); Both(foot, C, B); } else { Both(was, A, C); Both(was, C, was + 1); Both(was + 1, C, B); Both(was + 1, B, was + 2); } was = A;
            }
            var z = At(1, 0); int tip = V(z, up + d * 0.4f, z.x, z.y, body, shade); Both(was, tip, was + 1); Both(was + 1, tip, was + 2);
            // (what it hangs on; the small ones of a bush have two smaller ones beside them on the same twig)
            var from = p - d * (len * 0.75f) - up * (len * 0.14f); Twig(from, p, len * 0.013f, n, m, shade); if (len > 0.066f || wide < len * 0.2f) return;
            for (int i = -1; i <= 1; i += 2) { var q = Vector3.Lerp(from, p, i < 0 ? 0.30f : 0.62f); var way = (d * 0.75f + e * i + up * (0.5f * Luck(p, i) - 0.1f)).normalized; float l = len * Mathf.Lerp(0.62f, 0.86f, Luck(p, i * 5)); Fold(q, way, up, l, wide * l / len, edge, shade > 0 ? shade * 0.92f : shade); }
        }
        /// <summary>A stem as thin as a straw, seen from any side.</summary>
        void Twig(Vector3 a, Vector3 b, float r, Vector3 n, in Stuff m, float shade)
        {
            var d = (b - a).normalized; var x = Cross(d, n).normalized * r; var y = Cross(d, x); int f = nv; for (int i = 0; i < 3; i++) { var o = i == 0 ? x : i == 1 ? y - x * 0.5f : -y - x * 0.5f; V(a + o, o, a.x, a.y, m, shade); V(b + o, o, b.x, b.y, m, shade); }
            for (int i = 0; i < 3; i++) { int g = f + i * 2, h = f + (i + 1) % 3 * 2; T(g, g + 1, h); T(h, g + 1, h + 1); }
        }
        static readonly Stuff Stalk = new Stuff(new Color32(0x74, 0x94, 0x4A, 255), Stuff.Leaf);
        void Both(int a, int b, int c) { T(a, b, c); T(a, c, b); }
        /// <summary>An open flower of five petals, and its eye. A small one is seen close by: its petals are rounded and notched, lie one over the next all the way
        /// round, deepen toward the heart, and stand round a domed eye; some are only half open. A big one stands for several from further off.</summary>
        public void Flower(Vector3 p, Vector3 n, float r, in Stuff petal, in Stuff eye, float turn = 0)
        {
            if (dry) return; var a = Mathf.Abs(n.y) < 0.9f ? Cross(Vector3.up, n).normalized : Vector3.right; var b = Cross(n, a).normalized;
            if (r < 0.05f)
            {
                float luck = Luck(p, 1), open = luck < 0.25f ? 0.55f : 1, k = Mathf.Lerp(0.94f, 1.05f, Luck(p, 5)); if (open < 1) r *= 0.86f; float rise = open < 1 ? 0.62f : 0.20f; Stuff heart = petal.Dark(k * 0.70f), body = petal.Dark(k * 0.97f), rim = petal.Dark(k * 1.07f); Vector3 D(float q) => a * Mathf.Cos(q) + b * Mathf.Sin(q);
                for (int i = 0; i < 5; i++)
                {
                    float t = turn + i * 1.2566f + (Luck(p, i * 2.3f) - 0.5f) * 0.16f, l = r * Mathf.Lerp(0.93f, 1.06f, Luck(p, i * 3.1f)), half = open < 1 ? 0.92f : 0.76f;
                    // (across: from one edge, which lies on top of the petal before it, to the other, which lies under the next; out: along it; up: how far it is from flat)
                    int P(float across, float along, float high, in Stuff s, float bend) { var o = D(t + across * half); return V(p + o * (l * along * open + l * (1 - open) * 0.30f) + n * (l * (high * rise * 5f - 0.05f - across * 0.05f)), n * (open < 1 ? 0.6f : 1.1f) + D(t) * (bend + across * 0.1f) + D(t + 1.5708f) * (across * 0.35f), 0.05f + across * 0.04f, along * 0.1f, s, along < 0.3f ? 0.80f : 1); }
                    int i0 = P(-0.55f, 0.14f, 0.00f, heart, -0.3f), i1 = P(0.55f, 0.14f, 0.00f, heart, -0.3f), m0 = P(-0.92f, 0.60f, 0.11f, body, -0.12f), mc = P(0, 0.62f, 0.08f, body, -0.25f), m1 = P(0.92f, 0.60f, 0.11f, body, -0.12f), o0 = P(-0.62f, 0.97f, 0.14f, rim, 0.30f), oc = P(0, 0.93f, 0.13f, rim, 0.22f), o1 = P(0.62f, 0.97f, 0.14f, rim, 0.30f);
                    Side(i0, m0, mc, n); Side(i0, mc, i1, n); Side(i1, mc, m1, n); Side(m0, o0, mc, n); Side(o0, oc, mc, n); Side(oc, o1, mc, n); Side(o1, m1, mc, n);
                }
                // (its stalk, and the green cup it sits in)
                Twig(p - n * (r * 2.6f) - Vector3.up * (r * 0.5f), p - n * (r * 0.05f), r * 0.045f, a, Stalk, 0.8f); int c0 = V(p - n * (r * 0.42f), -n, 0, 0, Stalk, 0.8f), c1 = 0, c2 = 0; for (int i = 0; i < 4; i++) { var o = D(i * 1.5708f); int q = V(p + o * (r * 0.26f) - n * (r * 0.02f), o - n, 0, 0, Stalk, 0.9f); if (i == 0) c2 = q; else Side(c0, c1, q, -n); c1 = q; } Side(c0, c1, c2, -n);
                // (its eye)
                var low = eye.Dark(0.74f); int top = V(p + n * (r * 0.19f), n, 0, 0, eye), was = 0, first = 0; for (int i = 0; i < 6; i++) { var o = D(turn + 0.4f + i * 1.0472f); int q = V(p + o * (r * 0.19f) + n * (r * 0.05f), n * 0.7f + o, 0, 0, low); if (i == 0) first = q; else Side(top, was, q, n); was = q; } Side(top, was, first, n); return;
            }
            int c = V(p - n * (r * 0.16f), n, 0, 0, petal, 0.82f);
            for (int i = 0; i < 5; i++)
            {
                float t = turn + i * 1.2566f; Vector3 D(float q) => a * Mathf.Cos(q) + b * Mathf.Sin(q); int u = V(p + D(t - 0.42f) * (r * 0.8f) + n * (r * 0.1f), n + D(t) * 0.35f, 0.1f, 0, petal), w = V(p + D(t) * r + n * (r * 0.16f), n + D(t) * 0.35f, 0.1f, 0.1f, petal), x = V(p + D(t + 0.42f) * (r * 0.8f) + n * (r * 0.1f), n + D(t) * 0.35f, 0, 0.1f, petal); Side(c, u, w, n); Side(c, w, x, n);
            }
            int e0 = V(p + a * (r * 0.2f) + n * (r * 0.1f), n, 0, 0, eye), e1 = V(p + (b * 0.8f - a * 0.6f) * (r * 0.2f) + n * (r * 0.1f), n, 0, 0, eye), e2 = V(p - (b * 0.8f + a * 0.6f) * (r * 0.2f) + n * (r * 0.1f), n, 0, 0, eye); Side(e0, e1, e2, n);
        }
        void Side(int a, int b, int c, Vector3 n) { var w = _r * n.x + _u * n.y + _n * n.z; if (Vector3.Dot(Cross(v[b].p - v[a].p, v[c].p - v[a].p), w) < 0) T(a, c, b); else T(a, b, c); }

        // ------------------------------------------------------------------ the mesh

        ushort[] _small; Bounds? _box;
        /// <summary>Everything about the mesh that another thread can work out beforehand.</summary>
        public Mason Pack() { int all = nt + nt2; if (nv < 65500) { var s = new ushort[all]; for (int i = 0; i < nt; i++) s[i] = (ushort)t[i]; for (int i = 0; i < nt2; i++) s[nt + i] = (ushort)t2[i]; _small = s; } _box = Bounds(); return this; }
        public Mesh Make(string name, bool keep = false)
        {
            if (_box == null) Pack();
            var me = new Mesh { name = name }; const MeshUpdateFlags Fast = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;
            me.SetVertexBufferParams(nv, Layout); me.SetVertexBufferData(v, 0, 0, nv, 0, Fast);
            int all = nt + nt2; if (_small != null) { me.SetIndexBufferParams(all, IndexFormat.UInt16); me.SetIndexBufferData(_small, 0, 0, all, Fast); }
            else { me.SetIndexBufferParams(all, IndexFormat.UInt32); me.SetIndexBufferData(t, 0, 0, nt, Fast); if (nt2 > 0) me.SetIndexBufferData(t2, 0, nt, nt2, Fast); }
            me.subMeshCount = nt2 > 0 ? 2 : 1; me.SetSubMesh(0, new SubMeshDescriptor(0, nt), Fast); if (nt2 > 0) me.SetSubMesh(1, new SubMeshDescriptor(nt, nt2), Fast); me.bounds = _box.Value; if (!keep) me.UploadMeshData(true); return me;
        }
        public Bounds Bounds() { if (nv == 0) return new Bounds(); Vector3 a = v[0].p, b = a; for (int i = 1; i < nv; i++) { a = Vector3.Min(a, v[i].p); b = Vector3.Max(b, v[i].p); } var q = new Bounds(); q.SetMinMax(a, b); return q; }
        /// <summary>Everything in another, moved to where it stands (for the far-off shapes, many to a mesh).</summary>
        public void Take(Mason o, Matrix4x4 at)
        {
            int k = nv; while (nv + o.nv > v.Length) Array.Resize(ref v, v.Length * 2); while (nt + o.nt > t.Length) Array.Resize(ref t, t.Length * 2);
            for (int i = 0; i < o.nv; i++) { var q = o.v[i]; q.p = at.MultiplyPoint3x4(q.p); var w = at.MultiplyVector(new Vector3(q.nx, q.ny, q.nz)); q.nx = (short)w.x; q.ny = (short)w.y; q.nz = (short)w.z; v[nv++] = q; }
            for (int i = 0; i < o.nt; i++) t[nt++] = o.t[i] + k;
        }
    }
}
