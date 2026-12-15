using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// The street's hedges (and hedge mazes), kept on a lattice of half metres. Every unit edge between two lattice
    /// nodes is a length of hedge with a height and a kind (hedge, arch, gate); runs, corners and junctions follow from
    /// which edges are there, so nothing has to be joined by hand. Part of the street document: it is saved with the
    /// street, handed to friends with it, and undone with it.
    /// </summary>
    public class HedgeDoc
    {
        public const float Unit = 0.5f;
        /// <summary>How thick a hedge is to walk into (and the measure paths are worked out from).</summary>
        public const float Thick = 0.6f;
        public const int KHedge = 0, KArch = 1, KGate = 2;
        public static readonly float[] Heights = { 0.7f, 1.25f, 2.1f };
        public static readonly string[] HeightNames = { "low", "chest high", "tall" };
        const int Off = 1 << 20;

        public struct Edge { public byte h, kind; public bool Open => kind != KHedge; }

        /// <summary>A hedge maze that was made by the maze button: where it is, how it was made, so it can be made again.</summary>
        public class Maze
        {
            public string id, name = "Maze";
            public int i0, j0;                       // the lower left corner (lattice nodes)
            public int nx = 8, ny = 8;               // cells each way
            public int pitch = 4;                    // lattice units from one wall to the next: 4, 5 or 6 (2, 2.5, 3 m)
            public int seed = 1;
            public int twist = 1;                    // 0 open and branching, 1 winding, 2 twisty
            public int entSide = 0, entAt = 1;       // side S E N W (0..3), and where along it (0 start, 1 middle, 2 end)
            public int exitSide = 2, exitAt = 1;
            public bool clearing = true;
            public int h = 2;                        // height index
            public string prop;                      // the bench in the clearing
            public float PathWidth => pitch * Unit - Thick;
            public int Si => nx * pitch;
            public int Sj => ny * pitch;
            public PlanDoc.Rect4 Rect => new PlanDoc.Rect4(i0 * Unit, j0 * Unit, (i0 + nx * pitch) * Unit, (j0 + ny * pitch) * Unit);
            public bool Contains(Vector2 p, float m = 0) { var r = Rect; return p.x >= r.x0 - m && p.x <= r.x1 + m && p.y >= r.y0 - m && p.y <= r.y1 + m; }
            public Maze Copy() => (Maze)MemberwiseClone();
        }

        readonly Dictionary<long, Edge> _e = new Dictionary<long, Edge>();
        public readonly List<Maze> mazes = new List<Maze>();
        public int Count => _e.Count;
        public bool Empty => _e.Count == 0 && mazes.Count == 0;
        public int nextMaze = 1;

        // ------------------------------------------------------------------ the lattice

        static long Key(int axis, int i, int j) => ((long)(j + Off) << 24) | ((long)(i + Off) << 1) | (long)axis;
        public static void Unkey(long k, out int axis, out int i, out int j) { axis = (int)(k & 1); i = (int)((k >> 1) & 0x7FFFFF) - Off; j = (int)(k >> 24) - Off; }
        public static Vector2 Pos(int i, int j) => new Vector2(i * Unit, j * Unit);
        public static Vector2Int Node(Vector2 p) => new Vector2Int(Mathf.RoundToInt(p.x / Unit), Mathf.RoundToInt(p.y / Unit));
        public static readonly Vector2Int[] Dirs = { new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(-1, 0), new Vector2Int(0, -1) };

        public bool TryGet(int axis, int i, int j, out Edge e) => _e.TryGetValue(Key(axis, i, j), out e);
        public bool Has(int axis, int i, int j) => _e.ContainsKey(Key(axis, i, j));
        public void Set(int axis, int i, int j, Edge e) => _e[Key(axis, i, j)] = e;
        public bool Remove(int axis, int i, int j) => _e.Remove(Key(axis, i, j));
        public void Clear() => _e.Clear();

        /// <summary>The edge leaving a node in one of the four directions (0 +x, 1 +y, 2 -x, 3 -y).</summary>
        public bool Leaving(int i, int j, int dir, out Edge e)
        {
            switch (dir)
            {
                case 0: return TryGet(0, i, j, out e);
                case 1: return TryGet(1, i, j, out e);
                case 2: return TryGet(0, i - 1, j, out e);
                default: return TryGet(1, i, j - 1, out e);
            }
        }

        /// <summary>Whether a node has a length of real hedge (not an opening) going out in this direction.</summary>
        public bool HedgeLeaving(int i, int j, int dir) => Leaving(i, j, dir, out var e) && e.kind == KHedge;

        public IEnumerable<(int axis, int i, int j, Edge e)> All()
        {
            foreach (var kv in _e) { Unkey(kv.Key, out int a, out int i, out int j); yield return (a, i, j, kv.Value); }
        }

        /// <summary>Lays unit edges along a straight line of the lattice (from node to node), returns how many changed.</summary>
        public int Line(int i0, int j0, int i1, int j1, Edge e)
        {
            int n = 0;
            if (j0 == j1) for (int i = Mathf.Min(i0, i1); i < Mathf.Max(i0, i1); i++) { if (!TryGet(0, i, j0, out var was) || was.h != e.h || was.kind != e.kind) n++; Set(0, i, j0, e); }
            else if (i0 == i1) for (int j = Mathf.Min(j0, j1); j < Mathf.Max(j0, j1); j++) { if (!TryGet(1, i0, j, out var was) || was.h != e.h || was.kind != e.kind) n++; Set(1, i0, j, e); }
            return n;
        }

        // ------------------------------------------------------------------ runs

        /// <summary>A straight stretch of edges with one height and kind: from node (i, j), n units along the axis.</summary>
        public struct Run { public int axis, i, j, n; public byte h, kind; public int EndI => axis == 0 ? i + n : i; public int EndJ => axis == 1 ? j + n : j; }

        public List<Run> Runs()
        {
            var runs = new List<Run>();
            foreach (var (axis, i, j, e) in All())
            {
                int pi = axis == 0 ? i - 1 : i, pj = axis == 1 ? j - 1 : j;
                if (TryGet(axis, pi, pj, out var prev) && prev.h == e.h && prev.kind == e.kind) continue;      // (not where a run starts)
                int n = 1;
                while (TryGet(axis, axis == 0 ? i + n : i, axis == 1 ? j + n : j, out var next) && next.h == e.h && next.kind == e.kind) n++;
                runs.Add(new Run { axis = axis, i = i, j = j, n = n, h = e.h, kind = e.kind });
            }
            runs.Sort((a, b) => a.axis != b.axis ? a.axis.CompareTo(b.axis) : a.j != b.j ? a.j.CompareTo(b.j) : a.i != b.i ? a.i.CompareTo(b.i) : 0);
            return runs;
        }

        // ------------------------------------------------------------------ where a hedge may stand

        /// <summary>Whether a plot has something on it that a hedge must stay out of.</summary>
        public static bool Busy(StreetDoc.Plot p) => p.house != null || p.shop;

        /// <summary>What is wrong with a length of hedge between two nodes (null: nothing).</summary>
        public static string Problem(StreetDoc d, Vector2 a, Vector2 b)
        {
            float m = Thick / 2 + 0.05f;
            var lo = new Vector2(Mathf.Min(a.x, b.x) - m, Mathf.Min(a.y, b.y) - m); var hi = new Vector2(Mathf.Max(a.x, b.x) + m, Mathf.Max(a.y, b.y) + m);
            foreach (var p in new[] { a, (a + b) / 2, b })
                if (d.Field(p) < StreetDoc.Walk + Thick / 2) return "A hedge can't go on the road or its sidewalk.";
            var h = StreetDoc.Home;
            if (lo.x < h.x1 + 0.8f && hi.x > h.x0 - 0.8f && lo.y < h.y1 + 0.8f && hi.y > h.y0 - 0.8f) return "That is your own garden: hedges go in the street's open land.";
            foreach (var pl in d.plots)
            {
                bool inter = lo.x < pl.x1 + 0.8f && hi.x > pl.x0 - 0.8f && lo.y < pl.y1 + 0.8f && hi.y > pl.y0 - 0.8f;
                if (!inter) continue;
                if (Busy(pl)) return $"{pl.name} is built on: hedges can't go there.";
                bool inside = lo.x > pl.x0 + 0.8f && hi.x < pl.x1 - 0.8f && lo.y > pl.y0 + 0.8f && hi.y < pl.y1 - 0.8f;
                if (!inside) return $"A hedge can't go across {pl.name}'s fence.";
            }
            foreach (var pr in d.props)
            {
                var q = new Vector2(pr.x, pr.y);
                float dx = Mathf.Max(lo.x - q.x, 0, q.x - hi.x), dy = Mathf.Max(lo.y - q.y, 0, q.y - hi.y);
                if (dx * dx + dy * dy < 0.45f * 0.45f) return "Something is standing there: take it away first.";
            }
            return null;
        }

        public static string ProblemEdge(StreetDoc d, int axis, int i, int j) => Problem(d, Pos(i, j), Pos(axis == 0 ? i + 1 : i, axis == 1 ? j + 1 : j));

        // ------------------------------------------------------------------ reading and writing

        public JObject ToJson()
        {
            var runs = new JArray();
            foreach (var r in Runs()) runs.Add(new JArray(r.axis, r.i, r.j, r.n, (int)r.h, (int)r.kind));
            var mz = new JArray();
            foreach (var m in mazes)
                mz.Add(new JObject
                {
                    ["id"] = m.id, ["name"] = m.name, ["at"] = new JArray(m.i0, m.j0, m.nx, m.ny, m.pitch), ["seed"] = m.seed, ["twist"] = m.twist,
                    ["ent"] = new JArray(m.entSide, m.entAt), ["exit"] = new JArray(m.exitSide, m.exitAt), ["clearing"] = m.clearing, ["h"] = m.h, ["prop"] = m.prop,
                });
            return new JObject { ["runs"] = runs, ["mazes"] = mz, ["next"] = nextMaze };
        }

        public static HedgeDoc FromJson(JToken j)
        {
            var d = new HedgeDoc();
            if (!(j is JObject o)) return d;
            d.nextMaze = (int?)o["next"] ?? 1;
            foreach (var r in o["runs"] as JArray ?? new JArray())
            {
                if (!(r is JArray a) || a.Count < 6) continue;
                int axis = (int)a[0], i = (int)a[1], jj = (int)a[2], n = (int)a[3];
                var e = new Edge { h = (byte)Mathf.Clamp((int)a[4], 0, 2), kind = (byte)Mathf.Clamp((int)a[5], 0, 2) };
                for (int k = 0; k < n; k++) d.Set(axis, axis == 0 ? i + k : i, axis == 1 ? jj + k : jj, e);
            }
            foreach (var m in o["mazes"] as JArray ?? new JArray())
            {
                var at = m["at"] as JArray; var ent = m["ent"] as JArray; var ex = m["exit"] as JArray;
                if (at == null || at.Count < 5) continue;
                d.mazes.Add(new Maze
                {
                    id = (string)m["id"], name = (string)m["name"] ?? "Maze", i0 = (int)at[0], j0 = (int)at[1], nx = (int)at[2], ny = (int)at[3], pitch = (int)at[4],
                    seed = (int?)m["seed"] ?? 1, twist = (int?)m["twist"] ?? 1, entSide = ent != null ? (int)ent[0] : 0, entAt = ent != null ? (int)ent[1] : 1,
                    exitSide = ex != null ? (int)ex[0] : 2, exitAt = ex != null ? (int)ex[1] : 1, clearing = (bool?)m["clearing"] ?? true, h = (int?)m["h"] ?? 2, prop = (string)m["prop"],
                });
            }
            return d;
        }

        // ------------------------------------------------------------------ is the way through still open?

        /// <summary>
        /// Whether there is a way from the maze's entrance to its exit, on a grid of half metre squares: a square is free
        /// when none of its four sides is hedge, and a step from one free square to the next needs both ends of the side
        /// they share clear of hedge (a hedge is 0.6 m thick, so a step past an end would brush it). So a way found is at
        /// least a metre wide all through. Returns the squares of one way (lower left corners), or null.
        /// </summary>
        public List<Vector2Int> Way(Maze m)
        {
            int w = m.Si, hh = m.Sj;
            bool Hedge(int axis, int i, int j) => TryGet(axis, i, j, out var e) && e.kind == KHedge;
            bool NodeClear(int i, int j) => !(HedgeLeaving(i, j, 0) || HedgeLeaving(i, j, 1) || HedgeLeaving(i, j, 2) || HedgeLeaving(i, j, 3));
            bool Free(int a, int b) => NodeClear(a, b) && NodeClear(a + 1, b) && NodeClear(a, b + 1) && NodeClear(a + 1, b + 1);
            var cells = new bool[w, hh];
            for (int a = 0; a < w; a++) for (int b = 0; b < hh; b++) cells[a, b] = Free(m.i0 + a, m.j0 + b);
            var from = new Vector2Int[w, hh]; var seen = new bool[w, hh];
            var q = new Queue<Vector2Int>();
            foreach (var s in Mouth(m, m.entSide, m.entAt)) if (cells[s.x, s.y] && !seen[s.x, s.y]) { seen[s.x, s.y] = true; from[s.x, s.y] = new Vector2Int(-1, -1); q.Enqueue(s); }
            var goal = new HashSet<Vector2Int>(Mouth(m, m.exitSide, m.exitAt));
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                if (goal.Contains(c))
                {
                    var way = new List<Vector2Int>();
                    for (var t = c; t.x >= 0; t = from[t.x, t.y]) way.Add(new Vector2Int(m.i0 + t.x, m.j0 + t.y));
                    way.Reverse();
                    return way;
                }
                for (int dir = 0; dir < 4; dir++)
                {
                    var n = c + Dirs[dir];
                    if (n.x < 0 || n.y < 0 || n.x >= w || n.y >= hh || seen[n.x, n.y] || !cells[n.x, n.y]) continue;
                    // the side the two squares share: its two end nodes
                    int ai = m.i0 + Mathf.Max(c.x, n.x), aj = m.j0 + Mathf.Max(c.y, n.y);
                    bool clear = dir % 2 == 0 ? NodeClear(ai, aj) && NodeClear(ai, aj + 1) : NodeClear(ai, aj) && NodeClear(ai + 1, aj);
                    if (!clear) continue;
                    seen[n.x, n.y] = true; from[n.x, n.y] = c; q.Enqueue(n);
                }
            }
            return null;
        }

        /// <summary>The squares just inside the wall where an entrance or exit is (relative to the maze's corner).</summary>
        public static List<Vector2Int> Mouth(Maze m, int side, int at)
        {
            var list = new List<Vector2Int>();
            int n = side % 2 == 0 ? m.nx : m.ny;
            int c = CellAt(n, at);
            for (int k = 1; k < m.pitch - 1; k++)
            {
                int u = c * m.pitch + k;
                switch (side)
                {
                    case 0: list.Add(new Vector2Int(u, 0)); break;
                    case 2: list.Add(new Vector2Int(u, m.Sj - 1)); break;
                    case 1: list.Add(new Vector2Int(m.Si - 1, u)); break;
                    default: list.Add(new Vector2Int(0, u)); break;
                }
            }
            return list;
        }

        /// <summary>Which cell along a side an entrance sits at: the first, the middle or the last.</summary>
        public static int CellAt(int n, int at) => at == 0 ? 0 : at == 2 ? n - 1 : n / 2;

        public bool Solvable(Maze m) => Way(m) != null;

        /// <summary>Words about every maze whose way through is closed (null: all open).</summary>
        public string Warning()
        {
            var shut = mazes.Where(m => !Solvable(m)).Select(m => m.name).ToList();
            if (shut.Count == 0) return null;
            return (shut.Count == 1 ? shut[0] + " has" : string.Join(" and ", shut) + " have") + " no way through any more: a hedge you changed has closed the only way. Ctrl+Z, or take that hedge away again.";
        }
    }
}
