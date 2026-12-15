using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// Makes a hedge maze that can always be walked through: a perfect maze (one way between any two cells, so the
    /// entrance reaches the exit and everything in between) grown cell by cell, its walls laid as hedge on the street's
    /// lattice, an arch at the entrance and the exit, and if wanted an open clearing in the middle with a bench.
    /// </summary>
    public static class HedgeMaze
    {
        public const int MaxCells = 40, MinCells = 3;
        public static readonly int[] Pitches = { 4, 5, 6 };
        public static readonly string[] SideNames = { "south", "east", "north", "west" };
        public static readonly string[] TwistNames = { "open and branching", "winding", "twisty" };
        public static readonly string[] TwistShort = { "Open", "Winding", "Twisty" };

        public static string AtName(int side, int at) => at == 1 ? "in the middle" : side % 2 == 0 ? (at == 0 ? "at the west end" : "at the east end") : (at == 0 ? "at the south end" : "at the north end");

        /// <summary>How many cells fit in a marked rectangle (at least MinCells each way), or null.</summary>
        public static HedgeDoc.Maze Fit(PlanDoc.Rect4 r, int pitch, HedgeDoc.Maze like = null)
        {
            var a = HedgeDoc.Node(new Vector2(r.x0, r.y0));
            var b = HedgeDoc.Node(new Vector2(r.x1, r.y1));
            int nx = Mathf.Min(MaxCells, (b.x - a.x) / pitch), ny = Mathf.Min(MaxCells, (b.y - a.y) / pitch);
            var m = like != null ? like.Copy() : new HedgeDoc.Maze();
            m.i0 = a.x; m.j0 = a.y; m.nx = nx; m.ny = ny; m.pitch = pitch;
            return m;
        }

        /// <summary>What is wrong with a maze where it stands (null: nothing).</summary>
        public static string Problem(StreetDoc d, HedgeDoc.Maze m)
        {
            if (m.nx < MinCells || m.ny < MinCells) return $"A maze needs room for at least {MinCells} × {MinCells} cells ({MinCells * m.pitch * HedgeDoc.Unit:0.#} m each way at this path width).";
            var r = m.Rect;
            foreach (var o in d.hedges.mazes)
                if (o.id != m.id && o.Rect.Overlaps(new PlanDoc.Rect4(r.x0 - 0.6f, r.y0 - 0.6f, r.x1 + 0.6f, r.y1 + 0.6f))) return "Another maze is there.";
            // the walls all round it, and (cheaper) the rows between, are what could be in the way
            int stepI = Mathf.Max(1, m.pitch);
            for (int cx = 0; cx <= m.nx; cx++)
                for (int cy = 0; cy <= m.ny; cy++)
                {
                    var p = HedgeDoc.Pos(m.i0 + cx * m.pitch, m.j0 + cy * m.pitch);
                    string no = null;
                    if (cx < m.nx) no = HedgeDoc.Problem(d, p, p + new Vector2(m.pitch * HedgeDoc.Unit, 0));
                    if (no == null && cy < m.ny) no = HedgeDoc.Problem(d, p, p + new Vector2(0, m.pitch * HedgeDoc.Unit));
                    if (no != null) return no;
                }
            return null;
        }

        /// <summary>Clears the lattice inside a maze (all hedge between its corners, walls and edge).</summary>
        public static void Wipe(HedgeDoc doc, HedgeDoc.Maze m)
        {
            for (int i = m.i0; i <= m.i0 + m.Si; i++)
                for (int j = m.j0; j <= m.j0 + m.Sj; j++)
                {
                    if (i < m.i0 + m.Si) doc.Remove(0, i, j);
                    if (j < m.j0 + m.Sj) doc.Remove(1, i, j);
                }
        }

        public static (int cx0, int cy0, int size) ClearingOf(HedgeDoc.Maze m)
        {
            int small = Mathf.Min(m.nx, m.ny);
            if (!m.clearing || small < 5) return (0, 0, 0);
            int s = Mathf.Clamp((small / 3) | 1, 3, 7);
            return ((m.nx - s) / 2, (m.ny - s) / 2, s);
        }

        /// <summary>Lays the maze's hedges on the lattice (what was inside is cleared first), and its bench.</summary>
        public static void Make(StreetDoc street, HedgeDoc.Maze m)
        {
            var doc = street.hedges;
            Wipe(doc, m);
            int nx = m.nx, ny = m.ny;
            var rng = new System.Random(m.seed * 7919 + nx * 31 + ny);
            var hw = new bool[nx, ny + 1]; var vw = new bool[nx + 1, ny];
            for (int x = 0; x < nx; x++) for (int y = 0; y <= ny; y++) hw[x, y] = true;
            for (int x = 0; x <= nx; x++) for (int y = 0; y < ny; y++) vw[x, y] = true;
            var seen = new bool[nx, ny];
            var active = new List<Vector2Int>();
            var came = new Dictionary<Vector2Int, int>();
            var (kx, ky, ks) = ClearingOf(m);
            if (ks > 0)
            {
                for (int x = kx; x < kx + ks; x++)
                    for (int y = ky; y < ky + ks; y++)
                    {
                        seen[x, y] = true; active.Add(new Vector2Int(x, y));
                        if (x > kx) vw[x, y] = false;
                        if (y > ky) hw[x, y] = false;
                    }
            }
            else { var s = new Vector2Int(rng.Next(nx), rng.Next(ny)); seen[s.x, s.y] = true; active.Add(s); }
            // twisty: always carry on from the newest cell, and turn corners; open: pick any cell, and keep straight on
            float newest = m.twist == 0 ? 0.3f : m.twist == 1 ? 0.7f : 1f;
            float straight = m.twist == 0 ? 0.55f : m.twist == 1 ? 0.2f : -0.65f;
            var dirs = new List<int>(4);
            while (active.Count > 0)
            {
                int pick = rng.NextDouble() < newest ? active.Count - 1 : rng.Next(active.Count);
                var c = active[pick];
                dirs.Clear();
                for (int dir = 0; dir < 4; dir++)
                {
                    var n = c + HedgeDoc.Dirs[dir];
                    if (n.x >= 0 && n.y >= 0 && n.x < nx && n.y < ny && !seen[n.x, n.y]) dirs.Add(dir);
                }
                if (dirs.Count == 0) { active.RemoveAt(pick); continue; }
                int chosen = dirs[rng.Next(dirs.Count)];
                if (came.TryGetValue(c, out int last) && dirs.Count > 1)
                {
                    bool has = dirs.Contains(last);
                    if (straight > 0 && has && rng.NextDouble() < straight) chosen = last;
                    else if (straight < 0 && rng.NextDouble() < -straight)
                    {
                        var turns = dirs.Where(x => x != last).ToList();
                        if (turns.Count > 0) chosen = turns[rng.Next(turns.Count)];
                    }
                }
                var to = c + HedgeDoc.Dirs[chosen];
                switch (chosen)
                {
                    case 0: vw[to.x, to.y] = false; break;
                    case 2: vw[c.x, c.y] = false; break;
                    case 1: hw[to.x, to.y] = false; break;
                    default: hw[c.x, c.y] = false; break;
                }
                seen[to.x, to.y] = true; came[to] = chosen; active.Add(to);
            }
            var wall = new HedgeDoc.Edge { h = (byte)m.h, kind = HedgeDoc.KHedge };
            var arch = new HedgeDoc.Edge { h = (byte)m.h, kind = HedgeDoc.KArch };
            int p = m.pitch;
            for (int x = 0; x < nx; x++) for (int y = 0; y <= ny; y++) if (hw[x, y]) doc.Line(m.i0 + x * p, m.j0 + y * p, m.i0 + (x + 1) * p, m.j0 + y * p, wall);
            for (int x = 0; x <= nx; x++) for (int y = 0; y < ny; y++) if (vw[x, y]) doc.Line(m.i0 + x * p, m.j0 + y * p, m.i0 + x * p, m.j0 + (y + 1) * p, wall);
            // the way in and the way out
            var ent = Gap(m, m.entSide, m.entAt);
            var exit = Gap(m, m.exitSide, m.exitAt);
            if (ent.a == exit.a && ent.b == exit.b) exit = Gap(m, m.exitSide, m.exitAt == 1 ? 0 : 1);
            doc.Line(ent.a.x, ent.a.y, ent.b.x, ent.b.y, arch);
            doc.Line(exit.a.x, exit.a.y, exit.b.x, exit.b.y, arch);
            // a bench in the clearing
            if (m.prop != null) street.props.RemoveAll(q => q.id == m.prop);
            m.prop = null;
            if (ks > 0)
            {
                var c = HedgeDoc.Pos(m.i0 + (kx * p + ks * p / 2), m.j0 + (ky * p + ks * p / 2));
                if (ks * p % 2 != 0) c += new Vector2(HedgeDoc.Unit / 2, HedgeDoc.Unit / 2);
                var bench = new StreetDoc.Prop { id = street.NewId("prop"), kind = "street_bench", x = c.x, y = c.y, rot = (m.seed % 4) * 90 };
                street.props.Add(bench); m.prop = bench.id;
            }
        }

        /// <summary>The two nodes of the outer wall's length where a way in or out is.</summary>
        public static (Vector2Int a, Vector2Int b) Gap(HedgeDoc.Maze m, int side, int at)
        {
            int p = m.pitch, c = HedgeDoc.CellAt(side % 2 == 0 ? m.nx : m.ny, at);
            switch (side)
            {
                case 0: return (new Vector2Int(m.i0 + c * p, m.j0), new Vector2Int(m.i0 + (c + 1) * p, m.j0));
                case 2: return (new Vector2Int(m.i0 + c * p, m.j0 + m.Sj), new Vector2Int(m.i0 + (c + 1) * p, m.j0 + m.Sj));
                case 1: return (new Vector2Int(m.i0 + m.Si, m.j0 + c * p), new Vector2Int(m.i0 + m.Si, m.j0 + (c + 1) * p));
                default: return (new Vector2Int(m.i0, m.j0 + c * p), new Vector2Int(m.i0, m.j0 + (c + 1) * p));
            }
        }

        /// <summary>The way through, in metres (shortest, as walked along the middle of the paths), or -1 when closed.</summary>
        public static float WayLength(HedgeDoc doc, HedgeDoc.Maze m)
        {
            var way = doc.Way(m);
            return way == null ? -1 : way.Count * HedgeDoc.Unit;
        }
    }
}
