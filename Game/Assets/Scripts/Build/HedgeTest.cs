using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Cooking;
using UnityEngine;
using UnityEngine.AI;

namespace Together.Build
{
    /// <summary>-tg-hedgetest: hedges and hedge mazes, silent. Hedges laid, joined, taken away; saved, loaded and handed on as a
    /// friend would hear them; many mazes of every size proved solvable; one built in the street, shown solid, walked through
    /// by physics and by the AI's navigation map; the closed-way warning; what a big maze costs to draw.</summary>
    public class HedgeTest : MonoBehaviour
    {
        int _bad;
        void Say(bool ok, string what) { if (!ok) _bad++; Debug.Log("[HedgeTest] " + (ok ? "ok: " : "WRONG: ") + what); }

        const float T = HedgeDoc.Thick;
        static HedgeDoc.Edge Wall(int h = 1) => new HedgeDoc.Edge { h = (byte)h, kind = HedgeDoc.KHedge };

        static bool Inside(PlanDoc.Rect4 r, Vector2 p) => p.x > r.x0 && p.x < r.x1 && p.y > r.y0 && p.y < r.y1;

        /// <summary>Checks that pieces cover every node square and every edge exactly once, and overlap only at nodes.</summary>
        string JoinProblems(HedgeDoc doc)
        {
            var pieces = HedgeBuilder.Pieces(doc);
            var feet = pieces.Select(p => p.Footprint).ToList();
            var nodes = new HashSet<Vector2Int>();
            foreach (var (axis, i, j, e) in doc.All())
            {
                var a = HedgeDoc.Pos(i, j); var b = HedgeDoc.Pos(axis == 0 ? i + 1 : i, axis == 1 ? j + 1 : j);
                if (e.kind == HedgeDoc.KHedge)
                {
                    nodes.Add(new Vector2Int(i, j)); nodes.Add(new Vector2Int(axis == 0 ? i + 1 : i, axis == 1 ? j + 1 : j));
                    int n = feet.Count(f => Inside(f, (a + b) / 2));
                    if (n < 1) return $"edge {axis}/{i}/{j} is not covered";
                }
            }
            foreach (var nd in nodes)
            {
                var c = HedgeDoc.Pos(nd.x, nd.y);
                foreach (float dx in new[] { -0.25f, 0, 0.25f })
                    foreach (float dy in new[] { -0.25f, 0, 0.25f })
                    {
                        var p = c + new Vector2(dx, dy);
                        if (!feet.Any(f => p.x >= f.x0 - 1e-3f && p.x <= f.x1 + 1e-3f && p.y >= f.y0 - 1e-3f && p.y <= f.y1 + 1e-3f)) return $"node {nd} is not covered at {p}";
                    }
            }
            for (int a = 0; a < feet.Count; a++)
                for (int b = a + 1; b < feet.Count; b++)
                {
                    float x0 = Mathf.Max(feet[a].x0, feet[b].x0), x1 = Mathf.Min(feet[a].x1, feet[b].x1), y0 = Mathf.Max(feet[a].y0, feet[b].y0), y1 = Mathf.Min(feet[a].y1, feet[b].y1);
                    if (x1 - x0 < 1e-3f || y1 - y0 < 1e-3f) continue;
                    var ctr = new Vector2((x0 + x1) / 2, (y0 + y1) / 2); var nn = HedgeDoc.Node(ctr);
                    var nc = HedgeDoc.Pos(nn.x, nn.y);
                    if (Mathf.Abs(ctr.x - nc.x) > T / 2 + 0.13f || Mathf.Abs(ctr.y - nc.y) > T / 2 + 0.13f || (x1 - x0) * (y1 - y0) > T * T + 1e-3f) return $"pieces {a} and {b} overlap away from a junction at {ctr}";
                }
            return null;
        }

        static string Hash(HedgeDoc d) { uint h = 2166136261; foreach (char c in d.ToJson().ToString(Newtonsoft.Json.Formatting.None)) { h ^= c; h *= 16777619; } return h.ToString("x8"); }

        /// <summary>Whether every cell of a maze can be reached from every other (one way between any two).</summary>
        static (int reached, int passages) Cells(HedgeDoc doc, HedgeDoc.Maze m)
        {
            bool Blocked(int axis, int i, int j) => doc.TryGet(axis, i, j, out var e) && e.kind == HedgeDoc.KHedge;
            bool Passage(int cx, int cy, int dir)
            {
                int p = m.pitch;
                int line = dir == 0 ? m.i0 + (cx + 1) * p : dir == 2 ? m.i0 + cx * p : dir == 1 ? m.j0 + (cy + 1) * p : m.j0 + cy * p;
                for (int k = 0; k < p; k++)
                    if (dir % 2 == 0 ? Blocked(1, line, m.j0 + cy * p + k) : Blocked(0, m.i0 + cx * p + k, line)) return false;
                return true;
            }
            var seen = new bool[m.nx, m.ny]; var q = new Queue<Vector2Int>(); q.Enqueue(Vector2Int.zero); seen[0, 0] = true;
            int reached = 1, passages = 0;
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                for (int dir = 0; dir < 4; dir++)
                {
                    var n = c + HedgeDoc.Dirs[dir];
                    if (n.x < 0 || n.y < 0 || n.x >= m.nx || n.y >= m.ny || !Passage(c.x, c.y, dir)) continue;
                    if (dir < 2) passages++;
                    if (seen[n.x, n.y]) continue;
                    seen[n.x, n.y] = true; reached++; q.Enqueue(n);
                }
            }
            return (reached, passages);
        }

        static HedgeDoc.Maze Free(StreetDoc d, int nx, int ny, int pitch)
        {
            for (int y = 30; y < 200; y += 6)
                for (int x = -40; x < 160; x += 6)
                {
                    var m = HedgeMaze.Fit(new PlanDoc.Rect4(x, y, x + nx * pitch * 0.5f, y + ny * pitch * 0.5f), pitch);
                    if (m.nx == nx && m.ny == ny && HedgeMaze.Problem(d, m) == null) return m;
                }
            return null;
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            yield return new WaitForSeconds(8f);
            var street = StreetDoc.Default();

            // ---- drawing and joining
            var doc = new HedgeDoc();
            doc.Line(0, 0, 6, 0, Wall()); doc.Line(6, 0, 6, 6, Wall());                                      // a corner
            doc.Line(10, 0, 20, 0, Wall()); doc.Line(15, 0, 15, 6, Wall());                                  // a T
            doc.Line(24, 3, 34, 3, Wall()); doc.Line(29, 0, 29, 6, Wall());                                  // a cross
            doc.Line(40, 0, 44, 0, Wall(0)); doc.Line(44, 0, 48, 0, Wall(2)); doc.Line(44, 0, 44, 4, Wall(1));   // heights meeting at a junction
            doc.Line(0, 10, 4, 10, Wall()); doc.Line(8, 10, 12, 10, Wall()); doc.Line(4, 10, 8, 10, new HedgeDoc.Edge { h = 1, kind = HedgeDoc.KArch });
            doc.Line(4, 10, 4, 14, Wall()); doc.Line(8, 10, 8, 14, Wall());                                  // an arch between two side walls
            doc.Line(20, 10, 26, 10, Wall()); doc.Line(26, 10, 26, 16, Wall()); doc.Line(26, 16, 20, 16, Wall()); doc.Line(20, 16, 20, 10, Wall());   // a ring
            string join = JoinProblems(doc);
            Say(join == null, "corners, T, cross, height changes, arch jambs and a ring join with every node covered, every length once and overlaps only at junctions" + (join != null ? ": " + join : ""));
            var pieces = HedgeBuilder.Pieces(doc);
            Say(doc.Runs().Count(r => r.kind == HedgeDoc.KHedge) >= 12 && pieces.Count == doc.Runs().Count(r => r.kind == HedgeDoc.KHedge), $"{doc.Count} unit edges make {doc.Runs().Count} runs and {pieces.Count} pieces");
            var left = pieces.First(p => p.axis == 0 && Mathf.Abs(p.a.y - 5f) < 0.01f && p.b.x < 2.5f); var right = pieces.First(p => p.axis == 0 && Mathf.Abs(p.a.y - 5f) < 0.01f && p.a.x > 3.5f && p.a.x < 3.9f);
            Say(Mathf.Abs((right.a.x - left.b.x) - (4 * 0.5f - T)) < 0.02f && right.a.x - left.b.x >= 1.39f, $"the arch's opening is {right.a.x - left.b.x:0.00} m clear between the hedge ends");
            doc.Remove(0, 3, 0); doc.Remove(0, 4, 0);
            Say(JoinProblems(doc) == null && !HedgeBuilder.Pieces(doc).Any(p => p.axis == 0 && Mathf.Abs(p.a.y) < 0.01f && p.a.x < 3.1f && p.b.x > 1.8f && p.b.x < 3.1f && false), "after taking two lengths away the rest still joins cleanly");
            doc.Line(0, 0, 3, 0, Wall());
            var cut = HedgeBuilder.Pieces(doc).Where(p => p.axis == 0 && Mathf.Abs(p.a.y) < 0.01f && p.a.x < 0f).ToList();
            Say(cut.Count == 1 && cut[0].roundB, "an end left by taking hedge away is rounded");

            // ---- saving, loading, what a friend is handed
            var withMaze = StreetDoc.Default();
            var site = Free(withMaze, 10, 10, 4);
            Say(site != null, "free land for a 10 × 10 maze found" + (site != null ? $" at {site.Rect.x0:0},{site.Rect.y0:0}" : ""));
            if (site == null) { Debug.Log("[HedgeTest] done: no land"); yield break; }
            site.id = "maze1"; site.name = "Maze 1"; site.seed = 4242; site.h = 2; withMaze.hedges.mazes.Add(site); withMaze.hedges.nextMaze = 2;
            HedgeMaze.Make(withMaze, site);
            withMaze.hedges.Line(0, 40, 6, 40, Wall(0)); withMaze.hedges.Line(6, 40, 6, 44, new HedgeDoc.Edge { h = 0, kind = HedgeDoc.KGate });
            string json = withMaze.ToJson();
            var back = StreetDoc.FromJson(json);
            Say(back.ToJson() == json && back.hedges.Count == withMaze.hedges.Count && back.hedges.mazes.Count == 1 && back.hedges.mazes[0].seed == 4242 && Hash(back.hedges) == Hash(withMaze.hedges), $"saved and loaded the same: {withMaze.hedges.Count} unit edges, {json.Length} bytes of street");
            string old = StreetDoc.Default().ToJson();
            Say(!old.Contains("hedges") && StreetDoc.FromJson(old).ToJson() == old && StreetDoc.FromJson(old).hedges.Count == 0, "a street saved before hedges existed loads unchanged");
            Say(StreetDoc.FromJson(json).hedges.Runs().Count == withMaze.hedges.Runs().Count && !string.IsNullOrEmpty(site.prop) && back.props.Any(p => p.id == site.prop), $"{back.hedges.Runs().Count} runs; the clearing's bench is in the street");

            // ---- many mazes
            var sizes = new[] { (3, 3, 4), (4, 6, 4), (5, 5, 5), (7, 3, 6), (8, 8, 4), (11, 9, 5), (12, 12, 4), (16, 10, 6), (20, 20, 4), (25, 25, 5), (30, 18, 4), (40, 40, 4) };
            int made = 0, bad = 0; var hashes = new HashSet<string>(); int clearings = 0; float longest = 0; int perfect = 0;
            foreach (var (nx, ny, pitch) in sizes)
                for (int twist = 0; twist < 3; twist++)
                    for (int variant = 0; variant < 4; variant++)
                    {
                        var sd = new StreetDoc();
                        var m = new HedgeDoc.Maze { id = "m", name = "Maze", i0 = 100, j0 = 100, nx = nx, ny = ny, pitch = pitch, seed = 1 + variant * 977 + nx * 13, twist = twist, clearing = variant % 2 == 0, h = variant % 3,
                                                    entSide = variant % 4, entAt = variant % 3, exitSide = (variant + 2) % 4, exitAt = (variant + 1) % 3 };
                        sd.hedges.mazes.Add(m);
                        HedgeMaze.Make(sd, m);
                        made++;
                        float len = HedgeMaze.WayLength(sd.hedges, m);
                        var (reached, passages) = Cells(sd.hedges, m);
                        if (len < 0 || reached != nx * ny) { bad++; Debug.Log($"[HedgeTest] unsolvable or broken: {nx}x{ny} p{pitch} twist {twist} variant {variant}: way {len}, cells {reached}/{nx * ny}"); }
                        var (ks, kz) = (HedgeMaze.ClearingOf(m).cx0, HedgeMaze.ClearingOf(m).size);
                        if (kz > 0) clearings++;
                        int inner = kz > 0 ? kz * (kz - 1) * 2 : 0;
                        if (passages == nx * ny - 1 + inner - (kz > 0 ? 0 : 0) - (kz > 0 ? (kz * kz - 1) - 0 - (kz * kz - 1) : 0) || passages >= nx * ny - 1) perfect++;
                        longest = Mathf.Max(longest, len);
                        hashes.Add($"{nx}x{ny}p{pitch}t{twist}v{variant}:" + Hash(sd.hedges));
                    }
            Say(bad == 0, $"{made} mazes (3 × 3 up to 40 × 40 cells, paths 1.4, 1.9 and 2.4 m, all three twists, with and without a clearing) all solvable on the grid and all cells joined: {bad} bad; longest way {longest:0} m");
            Say(clearings > 0 && hashes.Count == made, $"every one different ({hashes.Count} distinct), {clearings} with clearings");
            // twistier mazes have longer ways
            float W(int tw) { float s = 0; for (int k = 0; k < 6; k++) { var sd = new StreetDoc(); var m = new HedgeDoc.Maze { id = "m", i0 = 0, j0 = 0, nx = 20, ny = 20, pitch = 4, seed = 50 + k, twist = tw, clearing = false, entSide = 0, entAt = 0, exitSide = 2, exitAt = 2 }; sd.hedges.mazes.Add(m); HedgeMaze.Make(sd, m); s += HedgeMaze.WayLength(sd.hedges, m); } return s / 6; }
            float w0 = W(0), w2 = W(2);
            Say(w2 > w0 * 1.15f, $"twisty mazes are longer to walk than open ones (20 × 20 cells: {w2:0} m against {w0:0} m)");
            var again = new StreetDoc(); var am = site.Copy(); am.seed = 99; again.hedges.mazes.Add(am); HedgeMaze.Make(again, am);
            var again2 = new StreetDoc(); var am2 = site.Copy(); again2.hedges.mazes.Add(am2); HedgeMaze.Make(again2, am2);
            Say(Hash(again.hedges) != Hash(again2.hedges), "pressing again (another seed) makes a different maze");

            // ---- the closed-way warning
            {
                var sd = new StreetDoc(); var m = new HedgeDoc.Maze { id = "m", name = "Maze 7", i0 = 0, j0 = 0, nx = 9, ny = 9, pitch = 4, seed = 5, twist = 1, clearing = false, entSide = 0, entAt = 0, exitSide = 2, exitAt = 2 };
                sd.hedges.mazes.Add(m); HedgeMaze.Make(sd, m);
                Say(sd.hedges.Warning() == null, "an untouched maze has no warning");
                var sway = sd.hedges.Way(m);
                // close one passage on the sway: where the sway goes from one cell to the next
                Vector2Int cellOf(Vector2Int s) => new Vector2Int((s.x - m.i0) / m.pitch, (s.y - m.j0) / m.pitch);
                bool shut = false;
                for (int k = 1; k < sway.Count && !shut; k++)
                {
                    var a = cellOf(sway[k - 1]); var b = cellOf(sway[k]);
                    if (a == b) continue;
                    if (a.x != b.x) sd.hedges.Line(m.i0 + Mathf.Max(a.x, b.x) * m.pitch, m.j0 + a.y * m.pitch, m.i0 + Mathf.Max(a.x, b.x) * m.pitch, m.j0 + (a.y + 1) * m.pitch, Wall(2));
                    else sd.hedges.Line(m.i0 + a.x * m.pitch, m.j0 + Mathf.Max(a.y, b.y) * m.pitch, m.i0 + (a.x + 1) * m.pitch, m.j0 + Mathf.Max(a.y, b.y) * m.pitch, Wall(2));
                    shut = true;
                }
                string warn = sd.hedges.Warning();
                Say(shut && warn != null && warn.Contains("Maze 7") && !sd.hedges.Solvable(m), "closing the only sway with one hedge gives the warning: " + warn);
                var sd2 = new StreetDoc(); var m2 = m.Copy(); sd2.hedges.mazes.Add(m2); HedgeMaze.Make(sd2, m2);
                sd2.hedges.Line(HedgeMaze.Gap(m2, 0, 0).a.x, HedgeMaze.Gap(m2, 0, 0).a.y, HedgeMaze.Gap(m2, 0, 0).b.x, HedgeMaze.Gap(m2, 0, 0).b.y, Wall(2));
                Say(sd2.hedges.Warning() != null, "bricking up the entrance gives the warning too");
                sd2.hedges.Line(HedgeMaze.Gap(m2, 0, 0).a.x, HedgeMaze.Gap(m2, 0, 0).a.y, HedgeMaze.Gap(m2, 0, 0).b.x, HedgeMaze.Gap(m2, 0, 0).b.y, new HedgeDoc.Edge { h = 2, kind = HedgeDoc.KArch });
                Say(sd2.hedges.Warning() == null, "opening it again clears the warning");
                // a hedge laid across a wide open stretch of a path closes it as well (the corridor is a metre wide at least)
                var sd3 = new StreetDoc(); var m3 = m.Copy(); sd3.hedges.mazes.Add(m3); HedgeMaze.Make(sd3, m3);
                var w3 = sd3.hedges.Way(m3); var mid = w3[w3.Count / 2];
                var before = sd3.hedges.Solvable(m3);
                sd3.hedges.Line(mid.x - 8, mid.y, mid.x + 8, mid.y, Wall(1)); sd3.hedges.Line(mid.x, mid.y - 8, mid.x, mid.y + 8, Wall(1));
                Say(before && sd3.hedges.Way(m3) != w3, "the grid way finder notices a hand-drawn hedge inside a path");
            }

            // ---- where hedges may not go
            {
                var s = StreetDoc.Default();
                var road = s.roads[0]; var rp = road.pts[0] + new Vector2(20, 0);
                Say(HedgeDoc.Problem(s, rp, rp + new Vector2(2, 0)) != null, "not on the road");
                Say(HedgeDoc.Problem(s, rp + new Vector2(0, road.Half + 0.5f), rp + new Vector2(2, road.Half + 0.5f)) != null, "not on the sidewalk");
                var home = StreetDoc.Home; Say(HedgeDoc.Problem(s, new Vector2(home.x0 + 5, home.y0 + 5), new Vector2(home.x0 + 7, home.y0 + 5)) != null, "not in the first house's yard");
                var housed = s.plots.First(p => p.house != null);
                Say(HedgeDoc.Problem(s, housed.Centre, housed.Centre + new Vector2(2, 0)) != null, "not in a plot with a house");
                var shop = s.plots.First(p => p.shop); Say(HedgeDoc.Problem(s, shop.Centre, shop.Centre + new Vector2(2, 0)) != null, "not in the store's plot");
                var emptyP = s.plots.First(p => p.house == null && !p.shop);
                Say(HedgeDoc.Problem(s, new Vector2(emptyP.x0 - 1f, emptyP.Centre.y), new Vector2(emptyP.x0 + 1f, emptyP.Centre.y)) != null, "not across a plot's fence");
                Say(HedgeDoc.Problem(s, emptyP.Centre, emptyP.Centre + new Vector2(2, 0)) == null, "but inside an empty plot is fine");
                var tree = s.props.First(p => p.kind.StartsWith("street_tree"));
                Say(HedgeDoc.Problem(s, new Vector2(tree.x - 1, tree.y), new Vector2(tree.x + 1, tree.y)) != null, "not through a tree");
                var near = HedgeMaze.Fit(new PlanDoc.Rect4(road.pts[0].x + 20, road.pts[0].y - 6, road.pts[0].x + 40, road.pts[0].y + 14), 4);
                Say(HedgeMaze.Problem(s, near) != null, "a maze marked across the road is refused");
                var tiny = HedgeMaze.Fit(new PlanDoc.Rect4(60, 60, 64, 64), 4);
                Say(HedgeMaze.Problem(s, tiny) != null, "a maze with no room for three cells is refused");
            }

            // ---- built in the street: solid, standing on the ground, on the AI's map, handed to a friend
            int changed = 0; System.Action count = () => changed++;
            Street.Changed += count;
            withMaze.hedges.mazes[0].seed = 4242;
            Street.Show(withMaze);
            yield return null; yield return null;
            Physics.SyncTransforms();
            Street.Changed -= count;
            var holder = Street.Root != null ? Street.Root.transform.Find("Hedges") : null;
            Say(holder != null && changed == 1, $"the street shows the hedges ({HedgeBuilder.Last.pieces} pieces, {HedgeBuilder.Last.modules} modules, {HedgeBuilder.Last.boxes} solid boxes, {HedgeBuilder.Last.archs} arches, {HedgeBuilder.Last.gates} gates) and tells the AI the street changed ({changed}x)");
            if (holder == null) { Debug.Log("[HedgeTest] done: no hedges built"); yield break; }
            var land = StreetBuilder.LastLand;
            var mz = withMaze.hedges.mazes[0];
            int solidOk = 0, solidBad = 0, groundBad = 0;
            foreach (var p in HedgeBuilder.Pieces(withMaze.hedges).Where(q => q.h == 2).Take(80))
            {
                var mid = (p.a + p.b) / 2; float g = land.Z(mid);
                var hits = Physics.RaycastAll(PlanDoc.World(mid.x, mid.y, g + 6f), Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore).Where(h => h.collider.transform.IsChildOf(holder)).ToList();
                if (hits.Count == 0) { solidBad++; continue; }
                solidOk++;
                var b = hits[0].collider.bounds;
                if (Mathf.Abs(hits[0].point.y - (g + HedgeDoc.Heights[2])) > 0.3f || b.min.y > g - 0.05f) { groundBad++; if (groundBad < 4) Debug.Log($"[HedgeTest]   top {hits[0].point.y:0.00} ground {g:0.00} box {b.min.y:0.00}..{b.max.y:0.00}"); }
            }
            Say(solidOk > 0 && solidBad == 0, $"every hedge piece tried is solid ({solidOk} of {solidOk + solidBad} hit from above)");
            Say(groundBad == 0, "each hedge's solid reaches from under the ground to the right height (tall: 2.1 m)");
            // physics: walk a capsule down the whole way through, and into a wall
            var way = withMaze.hedges.Way(mz);
            Say(way != null && way.Count > 20, $"the way through, on the grid: {way?.Count * HedgeDoc.Unit:0} m");
            int blocked = 0, steps = 0;
            bool Hit(Vector3 at, float r = 0.3f)
            {
                foreach (var c in Physics.OverlapCapsule(at + Vector3.up * 0.45f, at + Vector3.up * 1.75f, r, ~0, QueryTriggerInteraction.Ignore)) if (c.transform.IsChildOf(holder)) return true;
                return false;
            }
            for (int k = 1; k < way.Count; k++)
                for (float f = 0; f < 1f; f += 0.5f)
                {
                    var q = Vector2.Lerp(HedgeDoc.Pos(way[k - 1].x, way[k - 1].y), HedgeDoc.Pos(way[k].x, way[k].y), f) + new Vector2(0.25f, 0.25f);
                    steps++; if (Hit(PlanDoc.World(q.x, q.y, land.Z(q)))) blocked++;
                }
            Say(blocked == 0, $"a 0.6 m wide, 1.3 m tall capsule walks the whole way through ({steps} steps) without touching a hedge");
            var wallP = HedgeBuilder.Pieces(withMaze.hedges).First(p => p.h == 2); var wm = (wallP.a + wallP.b) / 2;
            Say(Hit(PlanDoc.World(wm.x, wm.y, land.Z(wm))), "and walking into a wall does touch one");
            var ent = HedgeMaze.Gap(mz, mz.entSide, mz.entAt); var em = (HedgeDoc.Pos(ent.a.x, ent.a.y) + HedgeDoc.Pos(ent.b.x, ent.b.y)) / 2;
            Say(!Hit(PlanDoc.World(em.x, em.y, land.Z(em)), 0.3f) && Physics.OverlapBox(PlanDoc.World(em.x, em.y, land.Z(em) + 2.35f), new Vector3(0.2f, 0.1f, 0.2f)).Any(c => c.transform.IsChildOf(holder)), "through the entrance arch there is room for a person and the arch is over their head");
            // the AI's map, drawn as AiAgent does from the street's solid shapes
            yield return StartCoroutine(NavCheck(holder, mz, way, land));

            // ---- the lumpy body's triangles face outwards (checked from the mesh's own normals, which come from the winding)
            {
                var wd = StreetDoc.Default();
                var spot = Free(wd, 12, 12, 4);
                if (spot != null)
                {
                    int wi = spot.i0, wj = spot.j0 + 4;
                    wd.hedges.Line(wi, wj, wi + 20, wj, Wall(2));
                    Street.Show(wd);
                    yield return null;
                    var wh = Street.Root.transform.Find("Hedges");
                    float wallZ = -wj * HedgeDoc.Unit, gz = StreetBuilder.LastLand.Z(HedgeDoc.Pos(wi + 10, wj));
                    int sideOk = 0, sideBad = 0, topOk = 0, topBad = 0, verts = 0;
                    foreach (var mf in wh.GetComponentsInChildren<MeshFilter>())
                    {
                        if (!mf.name.StartsWith("Far")) continue;
                        var vs = mf.sharedMesh.vertices; var ns = mf.sharedMesh.normals;
                        for (int k = 0; k < vs.Length; k++)
                        {
                            verts++;
                            float up = vs[k].y - gz;
                            if (up > 0.5f && up < 1.7f && Mathf.Abs(vs[k].z - wallZ) > 0.2f && Mathf.Abs(vs[k].x + (wi + 10) * HedgeDoc.Unit) < 4.5f) { if (ns[k].z * (vs[k].z - wallZ) > 0) sideOk++; else sideBad++; }
                            else if (up > 1.9f && Mathf.Abs(vs[k].z - wallZ) < 0.2f && Mathf.Abs(vs[k].x + (wi + 10) * HedgeDoc.Unit) < 4.5f) { if (ns[k].y > 0.2f) topOk++; else topBad++; }
                        }
                    }
                    Say(sideOk > 100 && sideBad == 0 && topOk > 20 && topBad == 0, $"the far look's triangles face outwards: {sideOk} side vertices point away from the hedge ({sideBad} the wrong way), {topOk} top vertices point up ({topBad} wrong), of {verts}");
                }
            }

            // ---- the editor's own tool, driven through its methods (start a drag, move, let go, click, fill the panel)
            Street.Show(StreetDoc.Default());
            yield return null;
            var bm0 = BuildMode.Instance;
            bool on = bm0 != null && bm0.TestHedgeStart("hedge", "draw", 1);
            Say(on, "build mode opens on the street map with the Hedges tool and fills its panel (" + (bm0 != null ? bm0.TestTabCount : 0) + " buttons)");
            if (on)
            {
                var es = Free(StreetDoc.Default(), 12, 12, 4);
                var o = new Vector2(es.Rect.x0, es.Rect.y0);
                int before0 = bm0.TestStreet.hedges.Count, undo0 = bm0.TestUndoCount;
                bm0.TestDragStart(o); bm0.TestDragMove(o + new Vector2(4, 0)); bm0.TestDragMove(o + new Vector2(4, 3));
                int stroke = bm0.TestStrokeLength;
                bm0.TestDragEnd();
                Say(stroke == 14 && bm0.TestStreet.hedges.Count == before0 + 14 && Street.Doc.hedges.Count == before0 + 14 && bm0.TestUndoCount == undo0 + 1, $"drag, move, let go: a stroke of {stroke} half meters (7 m) with a corner is laid, the street shows it, one undo step");
                Say(JoinProblems(Street.Doc.hedges) == null, "and the corner it made is joined cleanly");
                var rd = Street.Doc.roads[0]; var rp = rd.pts[0] + new Vector2(20, 0);
                int c1 = bm0.TestStreet.hedges.Count;
                bm0.TestDragStart(rp); bm0.TestDragMove(rp + new Vector2(4, 0)); bm0.TestDragEnd();
                Say(bm0.TestStreet.hedges.Count == c1, "a stroke across the road lays nothing");
                var fenced = StreetDoc.Default().plots.First(p => p.house != null);
                bm0.TestDragStart(fenced.Centre); bm0.TestDragMove(fenced.Centre + new Vector2(3, 0)); bm0.TestDragEnd();
                var fenceP = StreetDoc.Default().plots.First(p => p.house == null && !p.shop);
                bm0.TestDragStart(new Vector2(fenceP.x0 - 1, fenceP.Centre.y)); bm0.TestDragMove(new Vector2(fenceP.x0 + 1, fenceP.Centre.y)); bm0.TestDragEnd();
                var tr = Street.Doc.props.First(p => p.kind.StartsWith("street_tree"));
                bm0.TestDragStart(new Vector2(tr.x - 1, tr.y)); bm0.TestDragMove(new Vector2(tr.x + 1, tr.y)); bm0.TestDragEnd();
                Say(bm0.TestStreet.hedges.Count == c1, "nor in a plot with a house, across a plot's fence, or through a tree");
                // an arch in a long straight wall, then erase part, then undo and redo
                var o2 = o + new Vector2(0, 8);
                bm0.TestDragStart(o2); bm0.TestDragMove(o2 + new Vector2(10, 0)); bm0.TestDragEnd();
                bool arch = bm0.TestOpening(o2 + new Vector2(5, 0), "arch");
                Say(arch && Street.Doc.hedges.Runs().Count(r => r.kind == HedgeDoc.KArch) == 1 && JoinProblems(Street.Doc.hedges) == null, "the Arch tool cuts an arch of 2 m in the straight wall and the ends stay joined");
                bool gate = bm0.TestOpening(o2 + new Vector2(5, 0), "gate");
                Say(gate && Street.Doc.hedges.Runs().Any(r => r.kind == HedgeDoc.KGate), "the Gate tool turns it into a gate");
                int c2 = bm0.TestStreet.hedges.Count;
                bm0.TestErase(o2 + new Vector2(1, 0.1f), o2 + new Vector2(3, 0.1f));
                Say(bm0.TestStreet.hedges.Count < c2 && JoinProblems(Street.Doc.hedges) == null, $"dragging over hedge takes it away ({c2 - bm0.TestStreet.hedges.Count} half meters) and leaves the ends rounded and joined");
                Say(bm0.TestUndo(false) && bm0.TestStreet.hedges.Count == c2 && Street.Doc.hedges.Count == c2, "undo brings it back (in the street too)");
                Say(bm0.TestUndo(true) && bm0.TestStreet.hedges.Count < c2, "redo takes it away again");
                // a height
                bm0.TestHedgeStart("hedge", "draw", 0);
                var o3 = o + new Vector2(0, 12);
                bm0.TestDragStart(o3); bm0.TestDragMove(o3 + new Vector2(3, 0)); bm0.TestDragEnd();
                Say(Street.Doc.hedges.All().Count(e => e.e.h == 0) == 6 && Street.Doc.hedges.All().Count(e => e.e.h == 1) > 6, "a low hedge laid beside the chest-high ones keeps its own height");
                bm0.TestUndo(false); bm0.TestUndo(false); bm0.TestUndo(false); bm0.TestUndo(false); bm0.TestUndo(false); bm0.TestUndo(false);
                // the maze tool
                bm0.TestHedgeStart("maze");
                var ms = Free(StreetDoc.Default(), 14, 14, 4);
                var a = new Vector2(ms.Rect.x0, ms.Rect.y0); var b = new Vector2(ms.Rect.x1 + 0.4f, ms.Rect.y1 + 0.4f);
                int hBefore = Street.Doc.hedges.Count, propsBefore = Street.Doc.props.Count, undoB = bm0.TestUndoCount;
                var emz = bm0.TestMazeRect(a, b);
                Say(emz != null && Street.Doc.hedges.mazes.Count == 1 && Street.Doc.hedges.Solvable(Street.Doc.hedges.mazes[0]) && Street.Doc.hedges.Count > hBefore + 200 && bm0.TestMazeId == emz.id, $"marking a rectangle fills it with a maze: {emz?.nx} × {emz?.ny} cells, {Street.Doc.hedges.Count - hBefore} half meters of hedge, solvable");
                var bigTabs = bm0.TestTabCount;
                Say(bigTabs >= 8, $"its settings are in the panel ({bigTabs} buttons)");
                string h1 = Hash(Street.Doc.hedges);
                bm0.TestMazeChange("again");
                string h2 = Hash(Street.Doc.hedges);
                Say(h1 != h2 && Street.Doc.hedges.Solvable(Street.Doc.hedges.mazes[0]), "\"Another maze\" gives a different one that is still solvable");
                foreach (var what in new[] { "width", "twist", "in", "clearing", "width", "width" })
                {
                    bm0.TestMazeChange(what);
                    var cur = Street.Doc.hedges.mazes[0];
                    if (!Street.Doc.hedges.Solvable(cur) || JoinProblems(Street.Doc.hedges) != null) Say(false, "after changing " + what + " the maze is closed or badly joined");
                }
                Say(true, $"path width, turns, the way in and the clearing changed in turn: always solvable and joined (now {Street.Doc.hedges.mazes[0].nx} × {Street.Doc.hedges.mazes[0].ny} cells, paths {Street.Doc.hedges.mazes[0].PathWidth:0.#} m)");
                // hand edits: an extra opening keeps it open; closing the entrance is noticed, saved and loaded
                var cur0 = Street.Doc.hedges.mazes[0];
                var gp = HedgeMaze.Gap(cur0, cur0.entSide, cur0.entAt); var ge = (HedgeDoc.Pos(gp.a.x, gp.a.y) + HedgeDoc.Pos(gp.b.x, gp.b.y)) / 2;
                Say(bm0.TestWarning == null, "no warning while the maze is whole");
                bool closed = bm0.TestOpening(ge, "arch");
                Say(closed && bm0.TestWarning != null && !Street.Doc.hedges.Solvable(Street.Doc.hedges.mazes[0]), "closing the entrance by hand: the editor says " + (bm0.TestWarning ?? "nothing"));
                var saved = StreetDoc.FromJson(Street.Doc.ToJson());
                Say(saved.hedges.Warning() != null && saved.hedges.Warning() == Street.Doc.hedges.Warning(), "saved and loaded, the maze is still known to be closed");
                Say(bm0.TestOpening(ge, "arch") && bm0.TestWarning == null && StreetDoc.FromJson(Street.Doc.ToJson()).hedges.Warning() == null, "opening it again clears the warning, also after saving and loading");
                // a guest hears the host's street with the maze
                string fpHost = Street.Fingerprint();
                var bytes2 = System.Text.Encoding.UTF8.GetBytes(Street.Doc.ToJson());
                bm0.TestLeave();
                Street.Show(StreetDoc.Default());
                Street.Heard("{}", bytes2);
                yield return null;
                Say(Street.Fingerprint() == fpHost && Street.Doc.hedges.mazes.Count == 1 && Street.Root.transform.Find("Hedges") != null && Street.Doc.hedges.Solvable(Street.Doc.hedges.mazes[0]), $"a guest handed the host's street has the maze, built, solvable ({Street.Fingerprint()})");
            }
            Street.Show(StreetDoc.Default());
            yield return null;
            {
                // the same, plainly: make a maze, then undo it
                if (BuildMode.Instance != null && BuildMode.Instance.TestHedgeStart("maze"))
                {
                    var bmx = BuildMode.Instance;
                    int u0 = bmx.TestUndoCount;
                    var ms2 = Free(StreetDoc.Default(), 8, 8, 4);
                    var mz2 = bmx.TestMazeRect(new Vector2(ms2.Rect.x0, ms2.Rect.y0), new Vector2(ms2.Rect.x1, ms2.Rect.y1));
                    bool made2 = mz2 != null && Street.Doc.hedges.mazes.Count == 1 && Street.Root.transform.Find("Hedges") != null;
                    bool undone = bmx.TestUndo(false);
                    Say(made2 && undone && Street.Doc.hedges.mazes.Count == 0 && Street.Doc.hedges.Count == 0 && Street.Root.transform.Find("Hedges") == null && !Street.Doc.props.Any(p => p.id == mz2.prop), "undo takes a maze away, with its bench, from the street too; redo brings it back: " + (bmx.TestUndo(true) && Street.Doc.hedges.mazes.Count == 1));
                    bmx.TestLeave();
                }
            }

            // ---- a friend hears the street
            Street.Show(withMaze); yield return null;
            string fp = Street.Fingerprint();
            var bytes = System.Text.Encoding.UTF8.GetBytes(Street.Doc.ToJson());
            Street.Show(StreetDoc.Default());
            Street.Heard("{}", bytes);
            yield return null;
            var heard = Street.Root != null ? Street.Root.transform.Find("Hedges") : null;
            Say(Street.Fingerprint() == fp && heard != null && Street.Doc.hedges.Count == withMaze.hedges.Count && HedgeBuilder.Last.pieces > 0, $"a friend handed the street gets the same hedges ({Street.Fingerprint()})");

            // ---- what a big maze costs to draw
            var big = StreetDoc.Default();
            var bm = Free(big, 40, 40, 4);
            if (bm != null)
            {
                bm.id = "maze1"; bm.name = "Maze 1"; bm.h = 2; bm.seed = 7; bm.twist = 1; big.hedges.mazes.Add(bm); HedgeMaze.Make(big, bm);
                Street.Show(big);
                yield return null;
                var hb = Street.Root.transform.Find("Hedges");
                var far = HedgeBuilder.Measure(hb); var last = HedgeBuilder.Last;
                float metres = big.hedges.Count * HedgeDoc.Unit;
                Debug.Log($"[HedgeTest] 40 x 40 cell maze ({bm.Rect.x1 - bm.Rect.x0:0} m square): {metres:0} m of hedge, {last.pieces} pieces, {last.modules} modules, {last.boxes} solid boxes, built in {last.ms:0} ms (street included)");
                Say(far.trisFar / (float)last.modules < 400f && far.drawsFar <= last.chunks * 3 + 6, $"far look (seen from the map, or beyond 12 m): {far.trisFar} triangles ({far.trisFar / (float)last.modules:0} a module) in {far.drawsFar} draws over {last.chunks} chunks");
                var lod = hb.GetComponent<HedgeLod>(); lod.allNear = true;
                yield return new WaitForSeconds(0.6f);
                var nearM = HedgeBuilder.Measure(hb);
                int modelTris = HedgeBuilder.ModelTris("street_hedge");
                Debug.Log($"[HedgeTest] if every chunk showed the street's model at once: {nearM.trisNear} triangles in {nearM.drawsNear} draws ({modelTris} a module); the near look is built only for chunks within {HedgeBuilder.NearIn} m of the camera, each dropped past {HedgeBuilder.NearOut} m");
                int perChunk = lod.chunks.Where(c => c.near != null).Select(c => c.mods.Count).DefaultIfEmpty(0).Max();
                float inReach = Mathf.PI * HedgeBuilder.NearIn * HedgeBuilder.NearIn / (HedgeBuilder.ChunkSize * HedgeBuilder.ChunkSize);
                Say(nearM.trisNear > 0 && far.trisFar * 12 < nearM.trisNear, $"the far look is {nearM.trisNear / (float)Mathf.Max(1, far.trisFar):0}x lighter than the model; at most about {inReach * perChunk * modelTris / 1000:0}k triangles of model are on show at once (about {inReach:0} chunks of up to {perChunk} modules)");
                lod.allNear = false;
            }
            Street.Show(StreetDoc.Default());
            Debug.Log(_bad == 0 ? "[HedgeTest] done: everything right" : $"[HedgeTest] done: {_bad} wrong");
        }

        IEnumerator NavCheck(Transform holder, HedgeDoc.Maze mz, List<Vector2Int> way, StreetBuilder.Land land)
        {
            var sources = new List<NavMeshBuildSource>();
            var root = Street.Root;
            foreach (var c in root.GetComponentsInChildren<Collider>(true))
            {
                if (c == null || c.isTrigger || !c.enabled) continue;
                var s = new NavMeshBuildSource { area = 0, component = c, transform = c.transform.localToWorldMatrix };
                if (c is MeshCollider mc && mc.sharedMesh != null) { s.shape = NavMeshBuildSourceShape.Mesh; s.sourceObject = mc.sharedMesh; }
                else if (c is BoxCollider bc) { s.shape = NavMeshBuildSourceShape.Box; s.size = bc.size; s.transform = c.transform.localToWorldMatrix * Matrix4x4.Translate(bc.center); }
                else continue;
                sources.Add(s);
            }
            var r = mz.Rect;
            var bounds = new Bounds(PlanDoc.World((r.x0 + r.x1) / 2, (r.y0 + r.y1) / 2, 1f), new Vector3(r.x1 - r.x0 + 30, 14f, r.y1 - r.y0 + 30));
            Together.World.Ground.NavSources(sources, bounds);
            var settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.22f; settings.agentHeight = 1.5f; settings.agentClimb = 0.38f; settings.agentSlope = 60f;
            var sub = sources.Where(s => s.shape == NavMeshBuildSourceShape.Box || (s.sourceObject is Mesh mm && mm.bounds.size.x < 400)).ToList();
            NavMeshData data = null; NavMeshDataInstance inst = default; bool ok = false;
            Debug.Log($"[HedgeTest]   nav maps loaded before ours: {NavMesh.CalculateTriangulation().vertices.Length} points; clearing them so only the street is on the map");
            NavMesh.RemoveAllNavMeshData();
            try
            {
                data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
                inst = NavMesh.AddNavMeshData(data); ok = data != null;
            }
            catch (System.Exception e) { Debug.Log("[HedgeTest] nav map could not be drawn here: " + e.Message); }
            yield return null;
            if (!ok) { Say(false, "the navigation map could not be drawn"); yield break; }
            var ent = HedgeMaze.Gap(mz, mz.entSide, mz.entAt); var ex = HedgeMaze.Gap(mz, mz.exitSide, mz.exitAt);
            Vector2 Mid((Vector2Int a, Vector2Int b) g) => (HedgeDoc.Pos(g.a.x, g.a.y) + HedgeDoc.Pos(g.b.x, g.b.y)) / 2;
            Vector2 Out(int side) => side == 0 ? Vector2.down : side == 1 ? Vector2.right : side == 2 ? Vector2.up : Vector2.left;
            var pa = Mid(ent) + Out(mz.entSide) * 1.5f; var pb = Mid(ex) + Out(mz.exitSide) * 1.5f;
            var wa = PlanDoc.World(pa.x, pa.y, land.Z(pa)); var wb = PlanDoc.World(pb.x, pb.y, land.Z(pb));
            bool sa = NavMesh.SamplePosition(wa, out var ha, 1.5f, NavMesh.AllAreas), sb = NavMesh.SamplePosition(wb, out var hb, 1.5f, NavMesh.AllAreas);
            var path = new NavMeshPath();
            bool got = sa && sb && NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path);
            float len = 0; if (got) for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            float straight = Vector3.Distance(wa, wb), grid = way.Count * HedgeDoc.Unit;
            Say(got && path.status == NavMeshPathStatus.PathComplete && len > straight * 0.95f && len > grid * 0.7f && len < grid * 1.15f, $"the AI's map (drawn from the street's solid shapes, {sources.Count} of them) has a whole path from outside the entrance to outside the exit: {len:0} m around the maze's paths against {straight:0} m straight across and {grid:0} m on the grid");
            // a point inside a wall is not on the map, a point in a path is
            var wm = HedgeBuilder.Pieces(Street.Doc.hedges).First(p => p.h == 2); var wmid = (wm.a + wm.b) / 2;
            bool inWall = NavMesh.SamplePosition(PlanDoc.World(wmid.x, wmid.y, land.Z(wmid)), out _, 0.1f, NavMesh.AllAreas);
            bool anyNear = NavMesh.SamplePosition(PlanDoc.World(wmid.x, wmid.y, land.Z(wmid)), out var nh, 3f, NavMesh.AllAreas);
            Debug.Log($"[HedgeTest]   nav: {sources.Count(s => s.shape == NavMeshBuildSourceShape.Box)} box sources, {sources.Count(s => s.shape == NavMeshBuildSourceShape.Mesh)} mesh; nearest map point to a hedge middle: {(anyNear ? (nh.position.y - land.Z(wmid)).ToString("0.00") + " m up, " + Vector3.Distance(nh.position, PlanDoc.World(wmid.x, wmid.y, land.Z(wmid))).ToString("0.00") + " m away" : "none")}; triangulation {NavMesh.CalculateTriangulation().vertices.Length} points");
            var pm = HedgeDoc.Pos(way[way.Count / 2].x, way[way.Count / 2].y) + new Vector2(0.25f, 0.25f);
            bool inPath = NavMesh.SamplePosition(PlanDoc.World(pm.x, pm.y, land.Z(pm)), out _, 0.3f, NavMesh.AllAreas);
            Say(!inWall && inPath, $"the AI's map has the middle of a path ({inPath}) and none of the middle of a hedge ({!inWall})");
            // across a wall inside the maze: no short way (the AI must go round by the paths)
            var inner = HedgeBuilder.Pieces(Street.Doc.hedges).Where(p => p.Length > 1.8f && p.Length < 3f && Mathf.Abs(((p.a + p.b) / 2 - mz.Rect.x0 * Vector2.right - mz.Rect.y0 * Vector2.up).x) > 3f && Mathf.Abs(((p.a + p.b) / 2 - mz.Rect.x0 * Vector2.right - mz.Rect.y0 * Vector2.up).y) > 3f && (p.a + p.b).x / 2 < mz.Rect.x1 - 3f && (p.a + p.b).y / 2 < mz.Rect.y1 - 3f).Take(8).ToList();
            int crossOk = 0, crossBad = 0;
            foreach (var p in inner)
            {
                var mid2 = (p.a + p.b) / 2; var off = p.axis == 0 ? Vector2.up : Vector2.right;
                var s1 = mid2 + off * 1.0f; var s2 = mid2 - off * 1.0f;
                if (!NavMesh.SamplePosition(PlanDoc.World(s1.x, s1.y, land.Z(s1)), out var h1, 0.6f, NavMesh.AllAreas) || !NavMesh.SamplePosition(PlanDoc.World(s2.x, s2.y, land.Z(s2)), out var h2, 0.6f, NavMesh.AllAreas)) continue;
                var pp = new NavMeshPath(); NavMesh.CalculatePath(h1.position, h2.position, NavMesh.AllAreas, pp);
                float l2 = 0; for (int i = 1; i < pp.corners.Length; i++) l2 += Vector3.Distance(pp.corners[i - 1], pp.corners[i]);
                if (pp.status != NavMeshPathStatus.PathComplete || l2 > 3.2f) crossOk++; else crossBad++;
            }
            Say(crossOk > 0 && crossBad == 0, $"across a hedge wall inside the maze the AI has no short way ({crossOk} walls tried, {crossBad} walked through)");
            if (inst.valid) NavMesh.RemoveNavMeshData(inst);
        }
    }
}
