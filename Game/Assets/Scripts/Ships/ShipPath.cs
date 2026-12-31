using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>The way on foot from one place in a ship to another, over all her decks and stairs (by the height grids of her marks), for companions and for the hands of her crew.
    /// What a deck looks like to feet is worked out once for each plan; ways can be looked for off the main thread.</summary>
    public static class ShipPath
    {
        /// <summary>A plan's floors as cells that know their neighbors.</summary>
        public sealed class Nav
        {
            readonly List<ShipPlan.Level> _l; readonly int[] _first, _id; public readonly float cell;
            public readonly Vector3[] at; public readonly int[] near; public readonly bool[] edge, sky, main;      // (main: joined to the most of her; a nest up a mast isn't)
            public Nav(ShipPlan plan)
            {
                _l = plan.levels; cell = _l.Count > 0 ? _l[0].cell : 0.2f; _first = new int[_l.Count + 1]; int all = 0; for (int i = 0; i < _l.Count; i++) { _first[i] = all; all += _l[i].nx * _l[i].nz; } _first[_l.Count] = all; _id = new int[all]; var p = new List<Vector3>(); var lev = new List<int>();
                for (int l = 0; l < _l.Count; l++) { var v = _l[l]; for (int k = 0; k < v.nx * v.nz; k++) { if (v.h[k] == ShipPlan.Level.None) { _id[_first[l] + k] = -1; continue; } _id[_first[l] + k] = p.Count; p.Add(new Vector3(v.x0 + (k % v.nx + 0.5f) * v.cell, v.h[k] / 100f, v.z0 + (k / v.nx + 0.5f) * v.cell)); lev.Add(l); } }
                at = p.ToArray(); int n = at.Length; near = new int[n * 8]; edge = new bool[n]; sky = new bool[n]; main = new bool[n];
                for (int c = 0; c < n; c++)
                {
                    var q = at[c]; for (int d = 0; d < 8; d++) { int o = Cell(q.x + DX[d] * cell, q.y, q.z + DZ[d] * cell, 0.45f); if (o >= 0 && d > 3 && (Cell(q.x + DX[d] * cell, q.y, q.z, 0.45f) < 0 || Cell(q.x, q.y, q.z + DZ[d] * cell, 0.45f) < 0)) o = -1; near[c * 8 + d] = o; if (o < 0) edge[c] = true; }
                    bool open = true; foreach (var v in _l) if (v.At(q.x, q.z, out float y) && y > q.y + 1.5f) { open = false; break; } sky[c] = open;
                }
                var seen = new int[n]; int mark = 0, most = 0, best = 0; var line = new Queue<int>(); for (int c = 0; c < n; c++) { if (seen[c] != 0) continue; mark++; int many = 0; seen[c] = mark; line.Enqueue(c); while (line.Count > 0) { int e = line.Dequeue(); many++; for (int d = 0; d < 8; d++) { int o = near[e * 8 + d]; if (o >= 0 && seen[o] == 0) { seen[o] = mark; line.Enqueue(o); } } } if (many > most) { most = many; best = mark; } }
                for (int c = 0; c < n; c++) main[c] = seen[c] == best;
            }
            static readonly int[] DX = { 1, -1, 0, 0, 1, -1, 1, -1 }, DZ = { 0, 0, 1, -1, 1, 1, -1, -1 };
            /// <summary>The floor cell under a point, not further from it in height than that. -1: none.</summary>
            public int Cell(float x, float y, float z, float step)
            {
                int best = -1; float bd = step; for (int l = 0; l < _l.Count; l++) { var v = _l[l]; int a = Mathf.FloorToInt((x - v.x0) / v.cell), b = Mathf.FloorToInt((z - v.z0) / v.cell); if (a < 0 || b < 0 || a >= v.nx || b >= v.nz) continue; int k = b * v.nx + a; short h = v.h[k]; if (h == ShipPlan.Level.None) continue; float d = Mathf.Abs(h / 100f - y); if (d <= bd) { bd = d; best = _id[_first[l] + k]; } } return best;
            }
            /// <summary>The floor cell nearest to a point (joined: one that can be walked to). -1: none within reach.</summary>
            public int Near(Vector3 p, float reach = 1.7f, float step = 0.7f, bool joined = false)
            {
                int rings = Mathf.CeilToInt(reach / cell); for (int r = 0; r <= rings; r++) { int m = Mathf.Max(1, r * 6); for (int k = 0; k < m; k++) { float w = k * Mathf.PI * 2 / m; int c = Cell(p.x + Mathf.Cos(w) * r * cell, p.y, p.z + Mathf.Sin(w) * r * cell, step); if (c >= 0 && (!joined || main[c])) return c; } } return -1;
            }
        }
        static readonly Dictionary<ShipPlan, Task<Nav>> _navs = new Dictionary<ShipPlan, Task<Nav>>();
        static Task<Nav> Job(ShipPlan p) { if (!_navs.TryGetValue(p, out var t)) _navs[p] = t = Task.Run(() => new Nav(p)); return t; }
        /// <summary>Her floors, if they are worked out already (else they are being worked out; null for now).</summary>
        public static Nav Ready(ShipPlan p) { var t = Job(p); return t.IsCompleted && !t.IsFaulted ? t.Result : null; }
        public static Nav Of(ShipPlan p) => Job(p).Result;

        /// <summary>Corners from here to there in the ship's own space (null: there is no way).</summary>
        public static List<Vector3> Find(Ship s, Vector3 from, Vector3 to) => Find(Of(s.plan), s.WalkBlocks.Count > 0 ? s.WalkBlocks.ToArray() : null, from, to);
        /// <summary>The same, looked for while the game goes on.</summary>
        public static Task<List<Vector3>> Ask(Ship s, Vector3 from, Vector3 to) { var n = Of(s.plan); var b = s.WalkBlocks.Count > 0 ? s.WalkBlocks.ToArray() : null; return Task.Run(() => Find(n, b, from, to)); }

        [ThreadStatic] static int[] _from, _cost; [ThreadStatic] static List<int>[] _pots; const int Pots = 32;
        static bool Shut(Bounds[] blocks, Vector3 q) { if (blocks != null) foreach (var b in blocks) { var o = q - b.center; if (Mathf.Abs(o.x) < b.extents.x + 0.18f && Mathf.Abs(o.z) < b.extents.z + 0.18f && q.y + 1.5f > b.min.y && q.y + 0.12f < b.max.y) return true; } return false; }
        static List<Vector3> Find(Nav n, Bounds[] blocks, Vector3 from, Vector3 to)
        {
            int all = n.at.Length, a = n.Near(from), z = n.Near(to); if (a < 0 || z < 0) return null; if (_from == null || _from.Length < all) { _from = new int[all]; _cost = new int[all]; } for (int i = 0; i < all; i++) { _from[i] = -1; _cost[i] = int.MaxValue; } if (_pots == null) { _pots = new List<int>[Pots]; for (int i = 0; i < Pots; i++) _pots[i] = new List<int>(); } foreach (var p in _pots) p.Clear();
            // from the end, so that following it back gives the way in order; the middle of a passage is dearer than nothing but cheaper than its walls
            _cost[z] = 0; _from[z] = z; _pots[0].Add(z); int left = 1; bool got = a == z; for (int now = 0; left > 0 && !got; now++)
            {
                var pot = _pots[now % Pots]; for (int i = 0; i < pot.Count; i++)
                {
                    int c = pot[i]; left--; if (_cost[c] != now) continue; if (c == a) { got = true; break; }
                    for (int d = 0; d < 8; d++) { int o = n.near[c * 8 + d]; if (o < 0) continue; int w = now + (d < 4 ? 10 : 14) + (n.edge[o] ? 9 : 0); if (w >= _cost[o] || o != a && Shut(blocks, n.at[o])) continue; _cost[o] = w; _from[o] = c; _pots[w % Pots].Add(o); left++; }
                }
                pot.Clear();
            }
            if (!got) return null; var way = new List<Vector3>(); var ids = new List<int>(); int e = a, guard = 0; while (e != z && guard++ < all) { ids.Add(e); e = _from[e]; } ids.Add(z);
            // only its corners: straight on as far as there is open floor, else where the way turns
            int at = 0; way.Add(n.at[ids[0]]); while (at < ids.Count - 1)
            {
                int far = at + 1; var d0 = Flat(n.at[ids[far]] - n.at[ids[at]]); while (far + 1 < ids.Count && (Flat(n.at[ids[far + 1]] - n.at[ids[far]]) - d0).sqrMagnitude < 1e-4f) far++;
                for (int j = Mathf.Min(ids.Count - 1, at + 70); j > far; j -= 3) if (Straight(n, blocks, n.at[ids[at]], n.at[ids[j]])) { far = j; break; } at = far; way.Add(n.at[ids[at]]);
            }
            return way;
        }
        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
        static bool Straight(Nav n, Bounds[] blocks, Vector3 p, Vector3 q)
        {
            float l = Flat(q - p).magnitude; if (Mathf.Abs(q.y - p.y) > 0.3f) return false; int k = Mathf.CeilToInt(l / 0.12f); float y = p.y; for (int i = 1; i < k; i++) { var o = Vector3.Lerp(p, q, i / (float)k); int c = n.Cell(o.x, y, o.z, 0.3f); if (c < 0 || n.edge[c] && i > 3 && i < k - 3 || Shut(blocks, n.at[c])) return false; y = n.at[c].y; } return Mathf.Abs(y - q.y) < 0.3f;
        }
    }
}
