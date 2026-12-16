using System.Collections.Generic;
using Together.Build;
using UnityEngine;

namespace Together.Town
{
    /// <summary>The island's ground as a grid of heights, four metres apart: what is drawn, walked on, floated over and
    /// built on all come from it, so they agree. Buildings stand on levelled ground; canals and basins are whole cells
    /// cut down to their beds. And the picture that says where the paving, cobbles, sand and grass are.</summary>
    public class TownLand
    {
        public const float C = 4f;
        public readonly int nx, ny; public readonly float[] z; public readonly bool[] cut;
        public readonly TownPlan plan;
        public const int MW = 2048, MH = 2048;
        public readonly Color32[] map = new Color32[MW * MH];

        public TownLand(TownPlan p)
        {
            plan = p; nx = Mathf.RoundToInt((TownPlan.X1 - TownPlan.X0) / C); ny = Mathf.RoundToInt((TownPlan.Y1 - TownPlan.Y0) / C);
            z = new float[(nx + 1) * (ny + 1)]; cut = new bool[nx * ny];
            for (int j = 0; j <= ny; j++) for (int i = 0; i <= nx; i++) z[j * (nx + 1) + i] = TownPlan.Wild(P(i, j));
            foreach (var b in p.buildings) Level(b);
            foreach (var f in p.flats)
                for (int j = 0; j <= ny; j++) for (int i = 0; i <= nx; i++) { float d = (P(i, j) - f.p).magnitude; if (d > f.r + 12) continue; int k = j * (nx + 1) + i; z[k] = Mathf.Lerp(f.z, z[k], Mathf.SmoothStep(0, 1, (d - f.r) / 12f)); }
            // at a footbridge's feet the ground comes up to the path, so the planks start level with it
            foreach (var (at, r) in p.level)
                for (int j = 0; j <= ny; j++) for (int i = 0; i <= nx; i++) { float d = (P(i, j) - at).magnitude; if (d > r + 5) continue; int k = j * (nx + 1) + i; z[k] = Mathf.Lerp(TownPlan.Street, z[k], Mathf.SmoothStep(0, 1, (d - r) / 5f)); }
            foreach (var q in p.cuts)
            {
                int i0 = Mathf.RoundToInt((q.x0 - TownPlan.X0) / C), i1 = Mathf.RoundToInt((q.x1 - TownPlan.X0) / C), j0 = Mathf.RoundToInt((q.y0 - TownPlan.Y0) / C), j1 = Mathf.RoundToInt((q.y1 - TownPlan.Y0) / C);
                for (int j = j0; j < j1; j++) for (int i = i0; i < i1; i++) if (In(i, j)) cut[j * nx + i] = true;
                // the banks stand at street height, even where the land would have sloped into the lagoon
                for (int j = j0 - 2; j <= j1 + 2; j++) for (int i = i0 - 2; i <= i1 + 2; i++)
                    if (i >= 0 && j >= 0 && i <= nx && j <= ny) { int k = j * (nx + 1) + i; if (TownPlan.Shore(P(i, j)) > 6) z[k] = Mathf.Max(z[k], TownPlan.Street); }
            }
            Paint();
        }

        Vector2 P(int i, int j) => new Vector2(TownPlan.X0 + i * C, TownPlan.Y0 + j * C);
        bool In(int i, int j) => i >= 0 && j >= 0 && i < nx && j < ny;

        /// <summary>The ground made flat under a building, at the height of its doorstep.</summary>
        public void Level(TownPlan.Building b)
        {
            var step = b.Centre + b.Out * (b.D / 2 + 1.2f);
            b.z = Mathf.Max(TownPlan.Street, TownPlan.Wild(step));
            float r = b.Reach + 6; int i0 = Mathf.FloorToInt((b.x - r - TownPlan.X0) / C), i1 = Mathf.CeilToInt((b.x + r - TownPlan.X0) / C), j0 = Mathf.FloorToInt((b.y - r - TownPlan.Y0) / C), j1 = Mathf.CeilToInt((b.y + r - TownPlan.Y0) / C);
            for (int j = Mathf.Max(0, j0); j <= Mathf.Min(ny, j1); j++) for (int i = Mathf.Max(0, i0); i <= Mathf.Min(nx, i1); i++)
            {
                var l = b.Local(P(i, j));
                if (Mathf.Abs(l.x) < b.W / 2 + 2.4f && l.y < b.D / 2 + 3.4f && l.y > -b.D / 2 - 0.5f) z[j * (nx + 1) + i] = b.z;
            }
        }

        /// <summary>The height of the ground (or the bed, in the water) at a spot on the map, the same two triangles a cell that are drawn.</summary>
        public float At(Vector2 p)
        {
            float u = (p.x - TownPlan.X0) / C, v = (p.y - TownPlan.Y0) / C; int i = Mathf.FloorToInt(u), j = Mathf.FloorToInt(v);
            if (!In(i, j)) return TownPlan.Sea - 6.2f;
            if (cut[j * nx + i]) return TownPlan.BedCut;
            u -= i; v -= j; int k = j * (nx + 1) + i; float a = z[k], b = z[k + 1], c = z[k + nx + 2], d = z[k + nx + 1];
            return u >= v ? a + (b - a) * u + (c - b) * v : a + (c - d) * u + (d - a) * v;
        }
        public Vector3 On(Vector2 p, float up = 0) => PlanDoc.World(p.x, p.y, At(p) + up);

        // ------------------------------------------------------------------ the picture of what covers it

        const float Range = 8f;
        static byte Enc(float inside) => (byte)Mathf.Clamp(Mathf.RoundToInt((0.5f + inside / (2 * Range)) * 255), 0, 255);
        public static Vector2 MapScale => new Vector2((TownPlan.X1 - TownPlan.X0) / MW, (TownPlan.Y1 - TownPlan.Y0) / MH);
        public void Paint()
        {
            float sx = MapScale.x, sy = MapScale.y;
            var row = new Color32[0];
            for (int y = 0; y < MH; y++) for (int x = 0; x < MW; x++)
            {
                var p = new Vector2(TownPlan.X0 + (x + 0.5f) * sx, TownPlan.Y0 + (y + 0.5f) * sy);
                float s = TownPlan.Shore(p), wide = TownPlan.Beach(p) > 0.5f ? 44f : 11f;
                map[y * MW + x] = new Color32(0, 0, Enc(wide - s), 0);
            }
            foreach (var q in plan.strips) Lay(q);
        }
        /// <summary>One strip of paving put into the picture.</summary>
        public void Lay(TownPlan.Strip q)
        {
            float sx = MapScale.x, sy = MapScale.y;
            {
                float h = q.w / 2, m = h + Range; int x0 = Mathf.Max(0, (int)((Mathf.Min(q.a.x, q.b.x) - m - TownPlan.X0) / sx)), x1 = Mathf.Min(MW - 1, (int)((Mathf.Max(q.a.x, q.b.x) + m - TownPlan.X0) / sx)), y0 = Mathf.Max(0, (int)((Mathf.Min(q.a.y, q.b.y) - m - TownPlan.Y0) / sy)), y1 = Mathf.Min(MH - 1, (int)((Mathf.Max(q.a.y, q.b.y) + m - TownPlan.Y0) / sy));
                var ab = q.b - q.a; float l2 = Mathf.Max(1e-6f, ab.sqrMagnitude); bool square = q.w > 30;      // (a whole court: square ends)
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector2(TownPlan.X0 + (x + 0.5f) * sx, TownPlan.Y0 + (y + 0.5f) * sy); float t = Vector2.Dot(p - q.a, ab) / l2, d;
                    if (square && l2 > 1) { float len = Mathf.Sqrt(l2); d = Mathf.Min(h - (p - q.a - ab * t).magnitude, Mathf.Min(t, 1 - t) * len); } else d = h - (p - q.a - ab * Mathf.Clamp01(t)).magnitude;
                    if (d < -Range) continue;
                    byte e = Enc(d); ref var c = ref map[y * MW + x];
                    if (q.top) { byte n = (byte)(255 - e); if (q.cover != TownPlan.Cover.Flag && c.r > n) c.r = n; if (q.cover != TownPlan.Cover.Cobble && c.g > n) c.g = n; if (q.cover != TownPlan.Cover.Sand && c.b > n) c.b = n; if (c.a > n) c.a = n; if (q.cover == TownPlan.Cover.None || q.cover == TownPlan.Cover.Grass) continue; }      // (grass is what lies under everything)
                    switch (q.cover) { case TownPlan.Cover.Flag: if (e > c.r) c.r = e; break; case TownPlan.Cover.Cobble: if (e > c.g) c.g = e; break; case TownPlan.Cover.Sand: if (e > c.b) c.b = e; break; default: if (e > c.a) c.a = e; break; }
                }
            }
        }

        // ------------------------------------------------------------------ as meshes

        public const int Tile = 32;      // cells a side (128 m)
        public int TX => (nx + Tile - 1) / Tile; public int TY => (ny + Tile - 1) / Tile;

        public class Piece { public Vector3[] v, n; public int[] t; public Vector3[] wv, wn; public int[] wt; public bool deep; }
        /// <summary>One tile's ground and quay walls (none where the street's own land is). Safe away from the main thread.</summary>
        public Piece Mesh(int tx, int ty, PlanDoc.Rect4 hole)
        {
            int i0 = tx * Tile, j0 = ty * Tile, i1 = Mathf.Min(nx, i0 + Tile), j1 = Mathf.Min(ny, j0 + Tile), w = i1 - i0 + 1;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>(); var wv = new List<Vector3>(); var wn = new List<Vector3>(); var wt = new List<int>(); float hi = -99;
            for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
            {
                float h = z[j * (nx + 1) + i]; hi = Mathf.Max(hi, h); v.Add(PlanDoc.World(TownPlan.X0 + i * C, TownPlan.Y0 + j * C, h));
                float G(int a, int b) => z[Mathf.Clamp(b, 0, ny) * (nx + 1) + Mathf.Clamp(a, 0, nx)];
                n.Add(new Vector3((G(i + 1, j) - G(i - 1, j)) / (2 * C), 1, (G(i, j + 1) - G(i, j - 1)) / (2 * C)).normalized);
            }
            bool Cut(int i, int j) => In(i, j) && cut[j * nx + i];
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nn) { int k = wv.Count; wv.Add(a); wv.Add(b); wv.Add(c); wv.Add(d); for (int q = 0; q < 4; q++) wn.Add(nn); if (Vector3.Dot(Vector3.Cross(b - a, c - a), nn) < 0) wt.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 }); else wt.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 }); }
            for (int j = j0; j < j1; j++) for (int i = i0; i < i1; i++)
            {
                float cx = TownPlan.X0 + (i + 0.5f) * C, cy = TownPlan.Y0 + (j + 0.5f) * C;
                if (cx > hole.x0 && cx < hole.x1 && cy > hole.y0 && cy < hole.y1) continue;
                int a = (j - j0) * w + (i - i0), b = a + 1, c = a + w + 1, d = a + w;
                if (!Cut(i, j)) { t.Add(a); t.Add(c); t.Add(b); t.Add(a); t.Add(d); t.Add(c); continue; }
                Vector3 B(int q) { var o = v[q]; o.y = TownPlan.BedCut; return o; }
                Quad(B(a), B(b), B(c), B(d), Vector3.up);
                if (!Cut(i - 1, j)) Quad(v[a], v[d], B(d), B(a), Vector3.left); if (!Cut(i + 1, j)) Quad(v[b], v[c], B(c), B(b), Vector3.right);      // (map x runs the other way in the world)
                if (!Cut(i, j - 1)) Quad(v[a], v[b], B(b), B(a), Vector3.back); if (!Cut(i, j + 1)) Quad(v[d], v[c], B(c), B(d), Vector3.forward);
            }
            // which way round is up: the map is turned about in the world, so look
            if (t.Count > 2 && Vector3.Cross(v[t[1]] - v[t[0]], v[t[2]] - v[t[0]]).y < 0) for (int k = 0; k < t.Count; k += 3) (t[k + 1], t[k + 2]) = (t[k + 2], t[k + 1]);
            return new Piece { v = v.ToArray(), n = n.ToArray(), t = t.ToArray(), wv = wv.ToArray(), wn = wn.ToArray(), wt = wt.ToArray(), deep = hi < TownPlan.Sea - 5.9f };
        }

        // ------------------------------------------------------------------ the way on foot

        byte[] _walk;      // 0 no, 1 yes, 2 a bridge
        public void Walks()
        {
            var w = new byte[nx * ny];
            for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++)
            {
                int k = j * (nx + 1) + i; float a = z[k], b = z[k + 1], c = z[k + nx + 2], d = z[k + nx + 1], lo = Mathf.Min(Mathf.Min(a, b), Mathf.Min(c, d)), hi = Mathf.Max(Mathf.Max(a, b), Mathf.Max(c, d));
                if (!cut[j * nx + i] && lo > TownPlan.Sea - 0.25f && hi - lo < C * 0.8f) w[j * nx + i] = 1;
            }
            foreach (var b in plan.buildings)
            {
                float r = b.Reach + 3; int i0 = Mathf.FloorToInt((b.x - r - TownPlan.X0) / C), i1 = Mathf.CeilToInt((b.x + r - TownPlan.X0) / C), j0 = Mathf.FloorToInt((b.y - r - TownPlan.Y0) / C), j1 = Mathf.CeilToInt((b.y + r - TownPlan.Y0) / C);
                for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) if (In(i, j) && b.Contains(P(i, j) + new Vector2(C / 2, C / 2), 0.9f)) w[j * nx + i] = 0;
            }
            foreach (var b in plan.bridges) { int n = Mathf.CeilToInt((b.b - b.a).magnitude / 2) + 2; var d = (b.b - b.a).normalized; for (int k = -1; k <= n; k++) { var p = b.a + d * (k * 2); int i = Mathf.FloorToInt((p.x - TownPlan.X0) / C), j = Mathf.FloorToInt((p.y - TownPlan.Y0) / C); if (In(i, j) && (p - b.a).magnitude < (b.b - b.a).magnitude + 3) w[j * nx + i] = 2; } }
            _walk = w;
        }
        public bool Walkable(Vector2 p) { int i = Mathf.FloorToInt((p.x - TownPlan.X0) / C), j = Mathf.FloorToInt((p.y - TownPlan.Y0) / C); return _walk != null && In(i, j) && _walk[j * nx + i] != 0; }

        int Near(Vector2 p)
        {
            int i = Mathf.FloorToInt((p.x - TownPlan.X0) / C), j = Mathf.FloorToInt((p.y - TownPlan.Y0) / C);
            for (int r = 0; r < 12; r++) { int best = -1; float bd = 1e9f; for (int a = -r; a <= r; a++) for (int b = -r; b <= r; b++) { if (Mathf.Max(Mathf.Abs(a), Mathf.Abs(b)) != r || !In(i + a, j + b) || _walk[(j + b) * nx + i + a] == 0) continue; float d = a * a + b * b; if (d < bd) { bd = d; best = (j + b) * nx + i + a; } } if (best >= 0) return best; }
            return -1;
        }

        /// <summary>The way on foot from one spot of the map to another: corners, or null if there is none.</summary>
        public List<Vector2> Route(Vector2 from, Vector2 to)
        {
            if (_walk == null) return null;
            int s = Near(from), g = Near(to); if (s < 0 || g < 0) return null;
            int N = nx * ny; var cost = new float[N]; var came = new int[N]; for (int k = 0; k < N; k++) cost[k] = float.MaxValue;
            var heap = new List<(float f, int k)>();
            void Push(float f, int k) { heap.Add((f, k)); int c = heap.Count - 1; while (c > 0) { int q = (c - 1) / 2; if (heap[q].f <= heap[c].f) break; (heap[q], heap[c]) = (heap[c], heap[q]); c = q; } }
            int Pop() { int r = heap[0].k; heap[0] = heap[heap.Count - 1]; heap.RemoveAt(heap.Count - 1); int c = 0; while (true) { int l = c * 2 + 1; if (l >= heap.Count) break; if (l + 1 < heap.Count && heap[l + 1].f < heap[l].f) l++; if (heap[c].f <= heap[l].f) break; (heap[c], heap[l]) = (heap[l], heap[c]); c = l; } return r; }
            int gi = g % nx, gj = g / nx; float H(int k) { int a = Mathf.Abs(k % nx - gi), b = Mathf.Abs(k / nx - gj); return Mathf.Max(a, b) + 0.414f * Mathf.Min(a, b); }
            cost[s] = 0; came[s] = s; Push(H(s), s); var done = new bool[N];
            while (heap.Count > 0)
            {
                int k = Pop(); if (k == g) break; if (done[k]) continue; done[k] = true; int i = k % nx, j = k / nx;
                for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
                {
                    if ((a == 0 && b == 0) || !In(i + a, j + b)) continue; int q = k + b * nx + a; if (_walk[q] == 0 || done[q]) continue;
                    if (a != 0 && b != 0 && (_walk[k + a] == 0 || _walk[k + b * nx] == 0)) continue;
                    float c = cost[k] + (a != 0 && b != 0 ? 1.414f : 1f); if (c < cost[q]) { cost[q] = c; came[q] = k; Push(c + H(q), q); }
                }
            }
            if (cost[g] == float.MaxValue) return null;
            var path = new List<int>(); for (int k = g; k != s; k = came[k]) path.Add(k); path.Add(s); path.Reverse();
            Vector2 Mid(int k) => new Vector2(TownPlan.X0 + (k % nx + 0.5f) * C, TownPlan.Y0 + (k / nx + 0.5f) * C);
            // straight on as long as the line between is all good ground
            var outp = new List<Vector2> { from }; int at = 0;
            while (at < path.Count - 1)
            {
                int far = at + 1; bool bridge = _walk[path[at]] == 2;
                for (int k = at + 2; k < path.Count && k < at + 30; k++)
                {
                    if (bridge || _walk[path[k]] == 2) break;
                    Vector2 p = Mid(path[at]), q = Mid(path[k]); int n = Mathf.CeilToInt((q - p).magnitude / 1.3f); bool ok = true;
                    var side = new Vector2(-(q - p).y, (q - p).x).normalized * 0.8f;
                    for (int m = 0; m <= n && ok; m++) { var c = Vector2.Lerp(p, q, m / (float)n); ok = Walkable(c + side) && Walkable(c - side); }
                    if (ok) far = k; else break;
                }
                at = far; var c2 = Mid(path[at]);
                if (_walk[path[at]] == 2) foreach (var b in plan.bridges) { var d = (b.b - b.a).normalized; float l = (b.b - b.a).magnitude, t = Vector2.Dot(c2 - b.a, d); var on = b.a + d * Mathf.Clamp(t, 0, l); if ((on - c2).magnitude < 4.2f && t > -4 && t < l + 4) { c2 = on; break; } }      // (along the middle of the bridge)
                outp.Add(c2);
            }
            if ((outp[outp.Count - 1] - to).magnitude < 7) outp.Add(to);
            return outp;
        }
    }
}
