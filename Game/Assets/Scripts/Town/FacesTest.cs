using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Together.Town;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Together.World
{
    /// <summary>-tg-facestest [part of a house's id, or a kind]: every house of the towns gone over for two faces that lie in one place, look the same
    /// way and don't look the same. No picture can tell which of the two is in front: dots of both show, and other ones at every step one takes. All of a house is
    /// worked out as it is drawn from close by, from further off and when it stands open; nothing is drawn. Told are the ones that can be seen, by who builds them.</summary>
    public class FacesTest : MonoBehaviour
    {
        public static bool Asked => Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-facestest") >= 0;
        const float Apart = 0.0015f, Cell = 0.3f, Least = 0.0001f;      // (so near to each other; the size of the boxes they are sorted into; smaller spots than a square centimeter don't count)
        struct Face { public Vector3 a, b, c, n; public float d; public int first, part; public Color32 col, k; public Vector2 ua, ub, uc; }
        class Part { public string name; public Mason m; public Vector3 at; public Func<Mason, Mason> again; }
        class One { public int i, j; public float area, gap; public Vector3 at; public string by; }
        class Work { public TownPlan.Building b; public string how; public List<Part> parts; public List<Face> faces; public List<One> found; }

        static Vector3 Corner(Mason m, int i, Vector3 at) => m.v[i].p + at;
        static void Take(List<Face> to, Part p, int part)
        {
            var m = p.m; for (int i = 0; i + 2 < m.nt; i += 3)
            {
                int x = m.t[i], y = m.t[i + 1], z = m.t[i + 2]; Vector3 a = Corner(m, x, p.at), b = Corner(m, y, p.at), c = Corner(m, z, p.at), n = Vector3.Cross(b - a, c - a); float l = n.magnitude; if (l < 1e-6f) continue; n /= l;
                to.Add(new Face { a = a, b = b, c = c, n = n, d = Vector3.Dot(n, a), first = Mathf.Min(x, Mathf.Min(y, z)), part = part, col = m.v[x].c, k = m.v[x].k, ua = m.v[x].uv, ub = m.v[y].uv, uc = m.v[z].uv });
            }
        }
        static Vector2 Flat(Vector3 p, int axis) => axis == 0 ? new Vector2(p.y, p.z) : axis == 1 ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y);
        static float Turn(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
        // where on its picture a spot of a face lies
        static Vector2 On(in Face f, Vector3 p)
        {
            Vector3 v0 = f.b - f.a, v1 = f.c - f.a, v2 = p - f.a; float d00 = Vector3.Dot(v0, v0), d01 = Vector3.Dot(v0, v1), d11 = Vector3.Dot(v1, v1), d20 = Vector3.Dot(v2, v0), d21 = Vector3.Dot(v2, v1), q = d00 * d11 - d01 * d01; if (Mathf.Abs(q) < 1e-14f) return f.ua;
            float v = (d11 * d20 - d01 * d21) / q, w = (d00 * d21 - d01 * d20) / q; return f.ua * (1 - v - w) + f.ub * v + f.uc * w;
        }
        static bool Differ(in Face f, in Face g, Vector3 at)
        {
            if (f.k.r != g.k.r) return true; if (Mathf.Abs(f.col.r - g.col.r) > 11 || Mathf.Abs(f.col.g - g.col.g) > 11 || Mathf.Abs(f.col.b - g.col.b) > 11 || Mathf.Abs(f.k.a - g.k.a) > 16) return true;      // (nobody can tell two shades nearer to each other than that)
            if (!new Stuff(f.col, f.k.r).Painted) return false; var u = On(f, at) - On(g, at); return Mathf.Abs(u.x - Mathf.Round(u.x / 2) * 2) > 0.01f || Mathf.Abs(u.y - Mathf.Round(u.y / 2) * 2) > 0.01f;      // (the same stuff, but its pattern lies elsewhere)
        }
        static List<One> Find(List<Face> f)
        {
            var cells = new Dictionary<(int, int, int, int), List<int>>(); var found = new List<One>(); var been = new HashSet<long>(); var ways = new List<int>();
            for (int i = 0; i < f.Count; i++)
            {
                var q = f[i]; Vector3 lo = Vector3.Min(q.a, Vector3.Min(q.b, q.c)) - Vector3.one * 0.002f, hi = Vector3.Max(q.a, Vector3.Max(q.b, q.c)) + Vector3.one * 0.002f; ways.Clear(); ways.Add(0);
                for (int e = 0; e < 3; e++) { float v = q.n[e] * 3 + 4, r = Mathf.Round(v); int was = ways.Count; float o = v - r; int two = Mathf.Abs(o) > 0.46f ? (int)(r + Mathf.Sign(o)) : -1; for (int k = 0; k < was; k++) { int w = ways[k] * 10; ways[k] = w + (int)r; if (two >= 0) ways.Add(w + two); } }
                Vector3Int A = Vector3Int.FloorToInt(lo / Cell), B = Vector3Int.FloorToInt(hi / Cell); for (int x = A.x; x <= B.x; x++) for (int y = A.y; y <= B.y; y++) for (int z = A.z; z <= B.z; z++)
                {
                    if (Mathf.Abs(Vector3.Dot(q.n, new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) * Cell) - q.d) > Cell * 0.88f) continue;
                    foreach (int w in ways) { var key = (x, y, z, w); if (!cells.TryGetValue(key, out var l)) cells[key] = l = new List<int>(4); l.Add(i); }
                }
            }
            var poly = new List<Vector2>(); var next = new List<Vector2>(); foreach (var l in cells.Values) for (int s = 0; s < l.Count; s++) for (int t = s + 1; t < l.Count; t++)
            {
                int i = l[s], j = l[t]; if (i == j) continue; Face p = f[i], q = f[j]; if (Vector3.Dot(p.n, q.n) < 0.9998f) continue; float m0 = Vector3.Dot(q.n, p.a) - q.d, m1 = Vector3.Dot(q.n, p.b) - q.d, m2 = Vector3.Dot(q.n, p.c) - q.d; if (Mathf.Min(m0, Mathf.Min(m1, m2)) > Apart || Mathf.Max(m0, Mathf.Max(m1, m2)) < -Apart) continue;
                if (!been.Add(i < j ? ((long)i << 32) | (uint)j : ((long)j << 32) | (uint)i)) continue;
                // what of the one lies on the other
                Vector3 an = new Vector3(Mathf.Abs(p.n.x), Mathf.Abs(p.n.y), Mathf.Abs(p.n.z)); int axis = an.x > an.y && an.x > an.z ? 0 : an.y > an.z ? 1 : 2; poly.Clear(); poly.Add(Flat(p.a, axis)); poly.Add(Flat(p.b, axis)); poly.Add(Flat(p.c, axis)); Vector2 u0 = Flat(q.a, axis), u1 = Flat(q.b, axis), u2 = Flat(q.c, axis); float way = Mathf.Sign(Turn(u0, u1, u2));
                for (int e = 0; e < 3 && poly.Count > 2; e++)
                {
                    Vector2 g = e == 0 ? u0 : e == 1 ? u1 : u2, h = e == 0 ? u1 : e == 1 ? u2 : u0; next.Clear(); for (int k = 0; k < poly.Count; k++) { Vector2 c0 = poly[k], c1 = poly[(k + 1) % poly.Count]; float s0 = Turn(g, h, c0) * way, s1 = Turn(g, h, c1) * way; if (s0 >= 0) next.Add(c0); if (s0 >= 0 != s1 >= 0) next.Add(Vector2.Lerp(c0, c1, s0 / (s0 - s1))); } (poly, next) = (next, poly);
                }
                if (poly.Count < 3) continue; float area = 0, round = 0; var mid = Vector2.zero; for (int k = 0; k < poly.Count; k++) { Vector2 c0 = poly[k], c1 = poly[(k + 1) % poly.Count]; area += c0.x * c1.y - c1.x * c0.y; round += (c1 - c0).magnitude; mid += c0; } area = Mathf.Abs(area) / 2 / an[axis]; mid /= poly.Count; if (area < Least || area * 2 / Mathf.Max(round, 1e-5f) < 0.0015f) continue;
                float off = (p.d - (axis == 0 ? p.n.y * mid.x + p.n.z * mid.y : axis == 1 ? p.n.x * mid.x + p.n.z * mid.y : p.n.x * mid.x + p.n.y * mid.y)) / p.n[axis]; var at = axis == 0 ? new Vector3(off, mid.x, mid.y) : axis == 1 ? new Vector3(mid.x, off, mid.y) : new Vector3(mid.x, mid.y, off);
                if (Mathf.Abs(Vector3.Dot(q.n, at) - q.d) > Apart || !Differ(p, q, at)) continue; found.Add(new One { i = i, j = j, area = area, at = at, gap = Mathf.Abs(Vector3.Dot(q.n, at) - q.d) });
            }
            return found;
        }

        // the ways a house is drawn, and what it is made of each time
        static IEnumerable<Work> Ways(TownPlan.Building b, float[] hid)
        {
            Part P(string name, Func<Mason, Mason> make, Vector3 at = default) => new Part { name = name, at = at, again = make };
            if (b.style != TownPlan.Style.shore) { for (int det = 3; det >= 1; det--) { int e = det; yield return new Work { b = b, how = "detail " + e, parts = new List<Part> { P("house", m => { if (b.style == TownPlan.Style.church) Church.Make(b, e, m, false); else CanalHouse.Make(b, e, hid, m, false); return m; }) } }; } yield break; }
            for (int det = 3; det >= 0; det--) { int e = det; yield return new Work { b = b, how = "detail " + e, parts = new List<Part> { P("house", m => { ShoreHouse.Make(b, e, hid, m, false); return m; }) } }; }
            if (!ShoreHouse.Roomy(b)) yield break; var w = ShoreHouse.Inside(b, hid); for (int det = 3; det >= 2; det--)
            {
                int e = det; var l = new List<Part> { P("house", m => { ShoreHouse.Make(b, e, hid, m, false, w.real); return m; }), P("timbers", m => ShoreHouse.Carpentry(b, w).m) };
                foreach (var o in w.plan.openings.Concat(w.more)) if (o.kind == "door") foreach (int half in o.w > 1.45f ? new[] { -1, 1 } : new[] { 0 }) { var oo = o; int hh = half; l.Add(P("door", m => ShoreHouse.LeafOf(b, w.plan, oo, hh).m, ShoreHouse.LeafOf(b, w.plan, oo, hh).hinge)); } yield return new Work { b = b, how = "open, detail " + e, parts = l };
            }
        }
        static readonly string[] Skins = { "brick", "plaster", "stone", "ashlar", "rubble", "pantile", "slate", "flat", "wood", "boards", "copper", "metal", "leaf", "cloth", "thatch", "flint", "smooth", "frost", "siding", "render", "glass", "lamp", "veil", "room", "clear", "seam", "glow" };
        static string Name(in Face f) => (f.k.r < Skins.Length ? Skins[f.k.r] : "skin " + f.k.r) + " " + ColorUtility.ToHtmlStringRGB(f.col);
        // who built a corner: the names of what was at work
        static string Who()
        {
            var l = new List<string>(); foreach (var fr in new StackTrace(2, false).GetFrames() ?? new StackFrame[0]) { var me = fr.GetMethod(); if (me == null || me.DeclaringType == null || me.DeclaringType == typeof(Mason) || me.DeclaringType == typeof(FacesTest) || me.DeclaringType.DeclaringType == typeof(FacesTest) || me.DeclaringType.DeclaringType == typeof(Mason)) continue; if (me.DeclaringType.Namespace == null || !me.DeclaringType.Namespace.StartsWith("Together")) break; string s = me.Name; int a = s.IndexOf('<'), c = s.IndexOf('>'); if (a >= 0 && c > a + 1) s = s.Substring(a + 1, c - a - 1) + (s.IndexOf("g__", StringComparison.Ordinal) is int g && g > 0 ? "." + s.Substring(g + 3).Split('|')[0] : ""); if (s is "Make" or "Build" or "MoveNext" or "Carpentry" or "RoundCarpentry") break; if (l.Count == 0 || l[l.Count - 1] != s) l.Add(s); if (l.Count == 4) break; }
            return l.Count == 0 ? "?" : string.Join("<", l);
        }

        IEnumerator Start()
        {
            Build.HouseLayout.SaveEnabled = false; Finds.TestFresh(); Net.NetGame.AutoWalkPaused = true; float t0 = Time.time; while (!Town.Town.Ready && Time.time - t0 < 240) yield return null; var town = Town.Town.One; t0 = Time.time; while (town.Shaping > 0 && Time.time - t0 < 60) yield return null;
            var args = Environment.GetCommandLineArgs(); int ai = Array.IndexOf(args, "-tg-facestest"); string only = ai + 1 < args.Length && !args[ai + 1].StartsWith("-") ? args[ai + 1] : null; int n = 0;
            var all = town.Plan.buildings.Where(b => only != null ? b.id.Contains(only) || b.kind == only : b.style == TownPlan.Style.shore || b.style == TownPlan.Style.church || n++ % 25 == 0).ToList(); Debug.Log($"[Faces] {all.Count} houses");
            var by = new Dictionary<string, (float area, int places, HashSet<string> houses, float most, string example)>(); var jobs = new List<(TownPlan.Building b, Task<List<Work>> t)>(); int next = 0, done = 0, ways = 0; long faces = 0; float began = Time.realtimeSinceStartup; bool back = Physics.queriesHitBackfaces;
            while (done < all.Count)
            {
                while (jobs.Count < 10 && next < all.Count)
                {
                    var b = all[next++]; var hid = town.Hidden(b); jobs.Add((b, Task.Run(() =>
                    {
                        var l = Ways(b, hid).ToList(); foreach (var w in l)
                        {
                            w.faces = new List<Face>(); for (int i = 0; i < w.parts.Count; i++) { w.parts[i].m = w.parts[i].again(new Mason()); Take(w.faces, w.parts[i], i); } w.found = Find(w.faces);
                            // once more, watching who builds the corners of what was found
                            for (int i = 0; i < w.parts.Count; i++)
                            {
                                var ask = new Dictionary<int, string>(); foreach (var o in w.found) { if (w.faces[o.i].part == i) ask[w.faces[o.i].first] = null; if (w.faces[o.j].part == i) ask[w.faces[o.j].first] = null; } if (ask.Count == 0) continue;
                                Mason.Watch = v => { if (ask.ContainsKey(v)) ask[v] = Who(); }; try { w.parts[i].again(new Mason()); } finally { Mason.Watch = null; }
                                foreach (var o in w.found) for (int e = 0; e < 2; e++) { var q = w.faces[e == 0 ? o.i : o.j]; if (q.part != i) continue; string s = ask.TryGetValue(q.first, out var a) && a != null ? a : w.parts[i].name; o.by = o.by == null ? s : string.CompareOrdinal(o.by, s) < 0 ? o.by + "  x  " + s : s + "  x  " + o.by; }
                            }
                        }
                        return l;
                    })));
                }
                yield return null; for (int q = jobs.Count - 1; q >= 0; q--)
                {
                    var (b, t) = jobs[q]; if (!t.IsCompleted) continue; jobs.RemoveAt(q); done++; if (t.IsFaulted) { Debug.Log($"[Faces] WRONG: {b.id}: {t.Exception.InnerException}"); continue; }
                    foreach (var w in t.Result)
                    {
                        ways++; faces += w.faces.Count; if (w.found.Count == 0) continue; var root = new GameObject("Looked at"); root.transform.position = new Vector3(0, 900, 0); var v = new Vector3[w.faces.Count * 3]; var tr = new int[v.Length]; for (int i = 0; i < w.faces.Count; i++) { v[i * 3] = w.faces[i].a; v[i * 3 + 1] = w.faces[i].b; v[i * 3 + 2] = w.faces[i].c; } for (int i = 0; i < tr.Length; i++) tr[i] = i;
                        var me = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = v, triangles = tr }; var c = root.AddComponent<MeshCollider>(); c.cookingOptions = MeshColliderCookingOptions.None; c.sharedMesh = me; Physics.SyncTransforms(); Physics.queriesHitBackfaces = true;
                        foreach (var o in w.found)
                        {
                            var g = w.faces[o.i]; var side = Vector3.Cross(g.n, Mathf.Abs(g.n.y) < 0.9f ? Vector3.up : Vector3.right).normalized; var up = Vector3.Cross(g.n, side); var from = root.transform.position + o.at + g.n * 0.004f; bool seen = false; for (int k = 0; k < 9 && !seen; k++) { float a = k * Mathf.PI / 4; var dir = k == 8 ? g.n : (g.n * 0.55f + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * 0.8f).normalized; if (dir.y > -0.95f && !Physics.Raycast(from, dir, 1.3f, 1 << 0, QueryTriggerInteraction.Ignore)) seen = true; }
                            if (!seen || o.at.y < -0.02f) continue; string key = (o.gap < 0.0004f ? "IN ONE PLACE " : "a millimeter apart ") + (b.style == TownPlan.Style.shore ? "" : b.style + ": ") + o.by; by.TryGetValue(key, out var e); e.houses ??= new HashSet<string>(); e.houses.Add(b.id); e.area += o.area; e.places++; if (o.area > e.most) { e.most = o.area; e.example = $"{b.id} ({b.kind}), {w.how}: {o.area * 10000:0} cm² at x {o.at.x:0.00} up {o.at.y:0.00} z {o.at.z:0.00}, facing {g.n.x:0.0} {g.n.y:0.0} {g.n.z:0.0}: {w.parts[g.part].name} {Name(g)} | {w.parts[w.faces[o.j].part].name} {Name(w.faces[o.j])}"; } by[key] = e;
                        }
                        Destroy(root); Destroy(me);
                    }
                    if (done % 40 == 0) Debug.Log($"[Faces] {done} houses gone over, {Time.realtimeSinceStartup - began:0} s");
                }
            }
            Physics.queriesHitBackfaces = back; foreach (var k in by.OrderBy(x => x.Key[0] == 'I' ? 0 : 1).ThenByDescending(x => x.Value.area).Take(130)) Debug.Log($"[Faces] WRONG: {k.Value.area * 10000:0} cm² in {k.Value.places} places of {k.Value.houses.Count} houses: {k.Key}; the biggest: {k.Value.example}");
            Debug.Log($"[Faces] done: {by.Count} wrong, {by.Count(x => x.Key[0] == 'I')} of them in one place; {all.Count} houses drawn {ways} ways, {faces / 1000}k faces, {Time.realtimeSinceStartup - began:0} s");
        }
    }
}
