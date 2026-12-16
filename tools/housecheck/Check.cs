// Checks the town's houses without starting the game: builds many of them the way the game does and looks for mistakes that
// would show - a piece facing the wrong way, a hole one can see into the house through, two surfaces fighting for one place.
// Run with tools/housecheck/run.sh [how many] [detail 0..3].
using System; using System.Collections.Generic; using System.Linq; using Together.Town; using UnityEngine;
namespace Together.Town
{
    public class TownPlan { public enum Style { old, deco, canal, port, tall, church } public class Building { public string id; public Style style; public float x, y, ang; public int w = 3, d = 3, floors = 3, wall, accent, seed; public bool shop; public float W => w * 3f; public float D => d * 3f; public float Height => 4f + (floors - 1) * 3.2f; } }
}
static class Check
{
    const float Px = 0.02f;
    static void Main(string[] a)
    {
        int n = a.Length > 0 ? int.Parse(a[0]) : 12, only = a.Length > 1 ? int.Parse(a[1]) : -1, from = a.Length > 2 ? int.Parse(a[2]) : 0; var sums = new long[4]; var max = new int[4]; var ms = new double[4]; var worst = new Dictionary<string, (int c, string e)>(); var gables = new Dictionary<string, int>();
        for (int i = from; i < from + n; i++) for (int det = 3; det >= 0; det--)
        {
            var r = new System.Random(i * 7919); var b = new TownPlan.Building { id = "t" + i, style = TownPlan.Style.canal, w = 2 + i % 3, d = 3, floors = 3 + r.Next(3), wall = r.Next(9), accent = r.Next(64), seed = r.Next(100000), shop = i % 4 == 1 }; var hid = new float[4];
            if (Kirk) { b.style = TownPlan.Style.church; b.w = 4; b.d = 10; b.floors = 4; b.shop = false; } var m = new Mason(); var sw = System.Diagnostics.Stopwatch.StartNew(); try { if (Kirk) Church.Make(b, det, m, true); else CanalHouse.Make(b, det, hid, m, true); } catch (Exception e) { Console.WriteLine($"{i} det {det}: {e}"); continue; } ms[det] += sw.Elapsed.TotalMilliseconds; sums[det] += m.Triangles; max[det] = Math.Max(max[det], m.Triangles);
            if (det == 3 && !Kirk) foreach (var f in CanalHouse.Fronts(b)) gables[f.gable.ToString()] = gables.TryGetValue(f.gable.ToString(), out int q) ? q + 1 : 1; string tag = Kirk ? "church det " + det : $"#{i} {string.Join("+", CanalHouse.Fronts(b).Select(f => f.gable))} det {det}"; if (only >= 0 && only != det) continue;
            void Say(string k, int c, string e) { if (c <= 0) return; if (!worst.TryGetValue(k, out var w) || w.c < c) worst[k] = (c, tag + " " + e); counts[k] = counts.TryGetValue(k, out int z) ? z + c : c; }
            // numbers, facing
            int nan = 0, flip = 0, thin = 0; string fe = "", ne = ""; for (int v = 0; v < m.nv; v++) { var p = m.v[v].p; if (float.IsNaN(p.x + p.y + p.z) || float.IsInfinity(p.x + p.y + p.z) || Mathf.Abs(p.x) > 40 || Mathf.Abs(p.y) > 70 || Mathf.Abs(p.z) > 40) { nan++; ne = $"skin {m.v[v].k.r} {m.v[v].c.r:X2}{m.v[v].c.g:X2}{m.v[v].c.b:X2} {p} after {(v > 0 ? m.v[v - 1].p.ToString() : "")}"; } }
            var twin = new HashSet<(int, int, int)>(); for (int t = 0; t < m.nt; t += 3) twin.Add(Key(m.t[t], m.t[t + 1], m.t[t + 2])); if (det == Tal) { for (int t = 0; t < m.nt; t += 3) { var q = m.v[m.t[t]]; string k = $"{q.k.r}:{q.c.r:X2}{q.c.g:X2}{q.c.b:X2}"; tally[k] = tally.TryGetValue(k, out int z) ? z + 1 : 1; } tally["clear"] = tally.TryGetValue("clear", out int cl) ? cl + m.nt2 / 3 : m.nt2 / 3; }
            for (int t = 0; t < m.nt; t += 3) { var A = m.v[m.t[t]]; var B = m.v[m.t[t + 1]]; var C = m.v[m.t[t + 2]]; if (A.k.r == Stuff.Leaf || A.k.r == Stuff.Veil || twin.Contains(Key(m.t[t], m.t[t + 2], m.t[t + 1]))) continue; var g = Vector3.Cross(B.p - A.p, C.p - A.p); if (g.sqrMagnitude < 1e-12f) { thin++; continue; } var nn = new Vector3(A.nx + B.nx + C.nx, A.ny + B.ny + C.ny, A.nz + B.nz + C.nz); if (Vector3.Dot(g, nn) < 0) { flip++; string k = $"skin {A.k.r} {A.c.r:X2}{A.c.g:X2}{A.c.b:X2}"; flips[k] = flips.TryGetValue(k, out var o) ? (o.Item1 + 1, o.Item2) : (1, $"{tag} {A.p} {B.p} {C.p}"); } }
            Say("numbers out of range", nan, ne); Say("facing the wrong way", flip, fe); Say("nothing-sized pieces", thin, "");
            // looked at from several sides
            foreach (var (name, yaw, pitch) in new[] { ("front", 0f, 0f), ("left of the front", -38f, 4f), ("right of the front", 42f, 10f), ("from above", 20f, 48f), ("from below", 12f, -35f), ("the back", 180f, 5f), ("behind and above", 160f, 40f) }) Look(m, yaw, pitch, name, det, Say);
        }
        for (int d = 3; d >= 0; d--) Console.WriteLine($"detail {d}: {sums[d] / n} triangles on average, {max[d]} at most, {ms[d] / n:0.0} ms"); Console.WriteLine(string.Join(", ", gables.Select(g => g.Key + " " + g.Value)));
        foreach (var w in worst.OrderByDescending(x => x.Value.c)) Console.WriteLine($"{w.Key}: {counts[w.Key]} in all, most: {w.Value.c} in {w.Value.e}"); foreach (var w in flips.OrderByDescending(x => x.Value.Item1).Take(8)) Console.WriteLine($"  flipped {w.Key}: {w.Value.Item1}, e.g. {w.Value.Item2}"); Console.WriteLine("made of (per house, detail " + Tal + "): " + string.Join(", ", tally.OrderByDescending(x => x.Value).Take(18).Select(x => x.Key + " " + x.Value / n))); if (worst.Count == 0) Console.WriteLine("nothing wrong found");
    }
    static readonly bool Kirk = Environment.GetEnvironmentVariable("KIRK") == "1";
    static readonly int Tal = int.Parse(Environment.GetEnvironmentVariable("TALLY") ?? "3");
    static (int, int, int) Key(int a, int b, int c) => a < b && a < c ? (a, b, c) : b < c ? (b, c, a) : (c, a, b);
    static readonly Dictionary<string, int> tally = new Dictionary<string, int>();
    static readonly Dictionary<string, (int, string)> flips = new Dictionary<string, (int, string)>();
    static readonly Dictionary<string, int> counts = new Dictionary<string, int>();
    static void Look(Mason m, float yaw, float pitch, string name, int det, Action<string, int, string> say)
    {
        float cy = Mathf.Cos(yaw * Mathf.Deg2Rad), sy = Mathf.Sin(yaw * Mathf.Deg2Rad), cp = Mathf.Cos(pitch * Mathf.Deg2Rad), sp = Mathf.Sin(pitch * Mathf.Deg2Rad); var to = new Vector3(sy * cp, sp, cy * cp); var right = new Vector3(-cy, 0, sy); var up = new Vector3(-sy * sp, cp, -cy * sp); // 'to' points from the house to whoever looks
        int nv = m.nv; var X = new float[nv]; var Y = new float[nv]; var Z = new float[nv]; float x0 = 1e9f, x1 = -1e9f, y0 = 1e9f, y1 = -1e9f; for (int i = 0; i < nv; i++) { var p = m.v[i].p; X[i] = Vector3.Dot(p, right); Y[i] = Vector3.Dot(p, up); Z[i] = Vector3.Dot(p, to); if (X[i] < x0) x0 = X[i]; if (X[i] > x1) x1 = X[i]; if (Y[i] < y0) y0 = Y[i]; if (Y[i] > y1) y1 = Y[i]; }
        int W = (int)((x1 - x0) / Px) + 2, H = (int)((y1 - y0) / Px) + 2; var d1 = new float[W * H]; var t1 = new int[W * H]; var d2 = new float[W * H]; var t2 = new int[W * H]; for (int i = 0; i < d1.Length; i++) { d1[i] = d2[i] = -1e9f; t1[i] = t2[i] = -1; }
        for (int t = 0; t < m.nt; t += 3)
        {
            int a = m.t[t], b = m.t[t + 1], c = m.t[t + 2]; float ax = (X[a] - x0) / Px, ay = (Y[a] - y0) / Px, bx = (X[b] - x0) / Px, by = (Y[b] - y0) / Px, cx = (X[c] - x0) / Px, cyy = (Y[c] - y0) / Px, ar = (bx - ax) * (cyy - ay) - (cx - ax) * (by - ay); if (Mathf.Abs(ar) < 1e-6f) continue;
            int ix0 = Math.Max(0, (int)Math.Ceiling(Math.Min(ax, Math.Min(bx, cx)) - 0.5f)), ix1 = Math.Min(W - 1, (int)Math.Floor(Math.Max(ax, Math.Max(bx, cx)) - 0.5f)), iy0 = Math.Max(0, (int)Math.Ceiling(Math.Min(ay, Math.Min(by, cyy)) - 0.5f)), iy1 = Math.Min(H - 1, (int)Math.Floor(Math.Max(ay, Math.Max(by, cyy)) - 0.5f));
            for (int y = iy0; y <= iy1; y++) for (int x = ix0; x <= ix1; x++)
            {
                float px = x + 0.5f, py = y + 0.5f, u = ((bx - px) * (cyy - py) - (cx - px) * (by - py)) / ar, v = ((cx - px) * (ay - py) - (ax - px) * (cyy - py)) / ar, w = 1 - u - v; if (u < 0 || v < 0 || w < 0) continue; float z = u * Z[a] + v * Z[b] + w * Z[c]; int i = y * W + x;
                if (z > d1[i]) { d2[i] = d1[i]; t2[i] = t1[i]; d1[i] = z; t1[i] = t; } else if (z > d2[i]) { d2[i] = z; t2[i] = t; }
            }
        }
        bool Back(int t) { var A = m.v[m.t[t]].p; return Vector3.Dot(Vector3.Cross(m.v[m.t[t + 1]].p - A, m.v[m.t[t + 2]].p - A), to) < 0; }
        int holes = 0, fight = 0; string he = "", fe = ""; var where = new Dictionary<string, int>(); var fw = new Dictionary<string, int>();
        for (int y = 1; y < H - 1; y++) for (int x = 1; x < W - 1; x++)
        {
            int i = y * W + x, t = t1[i]; if (t < 0) continue; var A = m.v[m.t[t]]; if (pitch < 0 && m.v[m.t[t]].p.y < 4) continue; bool leafy = A.k.r == Stuff.Leaf || A.k.r == Stuff.Veil;
            if (!leafy && Back(t) && !(t2[i] >= 0 && d1[i] - d2[i] < 0.0002f && !Back(t2[i]))) { var P = right * (x0 + (x + 0.5f) * Px) + up * (y0 + (y + 0.5f) * Px) + to * d1[i]; var F = Front(m, i, x, y, W, H, t1, d1, Back, right, up, to, x0, y0); string k = $"skin {A.k.r} {A.c.r:X2}{A.c.g:X2}{A.c.b:X2} seen past ({Mathf.Round(F.x * 2) / 2:0.0} {Mathf.Round(F.y * 2) / 2:0.0} {Mathf.Round(F.z * 2) / 2:0.0})"; where[k] = where.TryGetValue(k, out int q) ? q + 1 : 1; holes++; }
            else if (!leafy && !Back(t) && t2[i] >= 0 && d1[i] - d2[i] < 0.0004f) { var B = m.v[m.t[t2[i]]]; if (!Back(t2[i]) && (B.c.r != A.c.r || B.c.g != A.c.g || B.c.b != A.c.b) && Same(m, t, t2[i])) { string k = $"skin {A.k.r} {A.c.r:X2}{A.c.g:X2}{A.c.b:X2} and {B.k.r} {B.c.r:X2}{B.c.g:X2}{B.c.b:X2} near ({A.p.x:0.00} {A.p.y:0.00} {A.p.z:0.00})"; fw[k] = fw.TryGetValue(k, out int q) ? q + 1 : 1; fight++; } }
        }
        string Top(Dictionary<string, int> q) => string.Join(" | ", q.OrderByDescending(v => v.Value).Take(2).Select(v => v.Value + "x " + v.Key)); if (holes > 25) say("see into it, " + name + (det < 2 ? " (plain)" : ""), holes, Top(where)); if (fight > 25) say("surfaces fighting, " + name + (det < 2 ? " (plain)" : ""), fight, Top(fw));
    }
    // the nearest place beside a hole that is rightly there: where to look for the mistake
    static Vector3 Front(Mason m, int i, int x, int y, int W, int H, int[] t1, float[] d1, Func<int, bool> back, Vector3 right, Vector3 up, Vector3 to, float x0, float y0)
    {
        for (int r = 1; r < 200; r++) foreach (var (dx, dy) in new[] { (0, -r), (r, 0), (-r, 0), (0, r) }) { int a = x + dx, b = y + dy; if (a < 0 || b < 0 || a >= W || b >= H) continue; int j = b * W + a; if (t1[j] >= 0 && !back(t1[j])) return right * (x0 + (a + 0.5f) * Px) + up * (y0 + (b + 0.5f) * Px) + to * d1[j]; } return Vector3.zero;
    }
    static bool Same(Mason m, int t, int u) { Vector3 N(int q) => Vector3.Cross(m.v[m.t[q + 1]].p - m.v[m.t[q]].p, m.v[m.t[q + 2]].p - m.v[m.t[q]].p).normalized; return Mathf.Abs(Vector3.Dot(N(t), N(u))) > 0.999f; }
}
