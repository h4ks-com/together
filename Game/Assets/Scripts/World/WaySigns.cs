using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Together.Build;
using Together.Cooking;
using Together.Player;
using Together.Town;

namespace Together.World
{
    /// <summary>
    /// The signposts of the big land: one at every fork of its roads, an arm for each way out of it, with the name of the
    /// next town along it and how far that is by the road (and Leftover, on the arm that leads to it soonest). Worked out
    /// from the roads themselves, so a sign is never wrong. Models: way_sign and way_sign_arm.
    /// </summary>
    public sealed class WaySigns : MonoBehaviour
    {
        public sealed class Arm { public Vector2 way; public string name; public float far; }
        public sealed class Sign { public Vector3 at; public string where; public readonly List<Arm> arms = new List<Arm>(); }
        sealed class Node { public Vector2 p; public string name; public readonly List<Edge> out_ = new List<Edge>(); }
        sealed class Edge { public Node to; public float len; public Vector2 way; public List<Vector2> pts; }

        static readonly Lazy<List<Sign>> _all = new Lazy<List<Sign>>(Plan); public static List<Sign> All => _all.Value;
        static readonly Lazy<List<Node>> _net = new Lazy<List<Node>>(Net);
        public const string City = "Leftover";

        /// <summary>The roads as a net: from fork to fork.</summary>
        static List<Node> Net()
        {
            var nodes = new List<Node>(); if (!BigLand.There) return nodes; BigLand.Warm();
            Node At(Vector2 p) { foreach (var n in nodes) if ((n.p - p).sqrMagnitude < 18f * 18f) return n; var t = BigLand.TownAt(p.x, p.y, 40f); var m = new Node { p = p, name = BigLand.Own(p.x, p.y) > 0.3f ? City : t?.name ?? BigLand.TrailEnd(p) }; nodes.Add(m); return m; }
            var roads = BigLand.Roads.Where(r => r.x.Length > 1).ToList(); var ends = new List<Vector2>(); foreach (var r in roads) { ends.Add(new Vector2(r.x[0], r.z[0])); ends.Add(new Vector2(r.x[r.x.Length - 1], r.z[r.z.Length - 1])); }
            foreach (var r in roads)
            {
                int n = r.x.Length; var s = new float[n]; for (int i = 1; i < n; i++) s[i] = s[i - 1] + new Vector2(r.x[i] - r.x[i - 1], r.z[i] - r.z[i - 1]).magnitude; var on = new List<(float s, Node n)>();
                foreach (var e in ends) { float best = 14f * 14f, where = -1; for (int i = 0; i + 1 < n; i++) { Vector2 a = new Vector2(r.x[i], r.z[i]), b = new Vector2(r.x[i + 1], r.z[i + 1]), d = b - a; float t = Mathf.Clamp01(Vector2.Dot(e - a, d) / Mathf.Max(1e-4f, d.sqrMagnitude)), q = (a + d * t - e).sqrMagnitude; if (q < best) { best = q; where = Mathf.Lerp(s[i], s[i + 1], t); } } if (where >= 0) on.Add((where, At(e))); }
                Vector2 Spot(float q) { q = Mathf.Clamp(q, 0, s[n - 1]); int i = 0; while (i < n - 2 && s[i + 1] < q) i++; float t = Mathf.InverseLerp(s[i], s[i + 1], q); return Vector2.Lerp(new Vector2(r.x[i], r.z[i]), new Vector2(r.x[i + 1], r.z[i + 1]), t); }
                on = on.OrderBy(q => q.s).ToList(); for (int i = 0; i + 1 < on.Count; i++) { var (sa, a) = on[i]; var (sb, b) = on[i + 1]; if (a == b) continue; float len = sb - sa; var go = new List<Vector2> { Spot(sa) }; for (int k = 0; k < n; k++) if (s[k] > sa + 0.5f && s[k] < sb - 0.5f) go.Add(new Vector2(r.x[k], r.z[k])); go.Add(Spot(sb)); var back = new List<Vector2>(go); back.Reverse(); a.out_.Add(new Edge { to = b, len = len, pts = go, way = (Spot(sa + Mathf.Min(16, len / 2)) - Spot(sa)).normalized }); b.out_.Add(new Edge { to = a, len = len, pts = back, way = (Spot(sb - Mathf.Min(16, len / 2)) - Spot(sb)).normalized }); }
            }
            return nodes;
        }
        /// <summary>A sign where three ways or more meet.</summary>
        static List<Sign> Plan()
        {
            var l = new List<Sign>(); foreach (var f in _net.Value)
            {
                if (f.out_.Count < 3 || BigLand.Own(f.p.x, f.p.y) > 0.3f) continue;
                // the soonest way to everywhere, and by which arm it begins
                var far = new Dictionary<Node, (float d, Edge by)> { [f] = (0, null) }; var open = new List<Node> { f }; while (open.Count > 0) { var n = open.OrderBy(q => far[q].d).First(); open.Remove(n); foreach (var e in n.out_) { float d = far[n].d + e.len; if (!far.TryGetValue(e.to, out var had) || d < had.d - 0.01f) { far[e.to] = (d, n == f ? e : far[n].by); if (!open.Contains(e.to)) open.Add(e.to); } } }
                var sign = new Sign { where = f.name }; var said = new HashSet<string> { f.name ?? "" };
                foreach (var e in f.out_) { var next = far.Where(q => q.Value.by == e && q.Key.name != null && !said.Contains(q.Key.name)).OrderBy(q => q.Value.d).Select(q => (q.Key.name, q.Value.d)).FirstOrDefault(); if (next.name == null) continue; said.Add(next.name); sign.arms.Add(new Arm { way = e.way, name = next.name, far = next.d }); }
                if (!said.Contains(City)) { var home = far.Where(q => q.Key.name == City).OrderBy(q => q.Value.d).FirstOrDefault(); if (home.Key != null && home.Value.by != null) sign.arms.Add(new Arm { way = home.Value.by.way, name = City, far = home.Value.d }); }
                if (sign.arms.Count < 2 || !Place(f, out sign.at)) continue; l.Add(sign);
            }
            Together.Ships.IslesHarbor.Signs(l); return l;
        }
        /// <summary>The way by road from one town (or the city) to another: its points, or none.</summary>
        public static List<Vector2> RoadWay(string from, string to)
        {
            var o = new List<Vector2>(); var far = new Dictionary<Node, (float d, Node by, Edge e)>(); var open = new List<Node>(); foreach (var n in _net.Value) if (n.name == from) { far[n] = (0, null, null); open.Add(n); } Node end = null;
            while (open.Count > 0) { var n = open.OrderBy(q => far[q].d).First(); open.Remove(n); if (n.name == to) { end = n; break; } foreach (var e in n.out_) { float d = far[n].d + e.len; if (!far.TryGetValue(e.to, out var had) || d < had.d - 0.01f) { far[e.to] = (d, n, e); if (!open.Contains(e.to)) open.Add(e.to); } } }
            var l = new List<Edge>(); for (var n = end; n != null && far[n].by != null; n = far[n].by) l.Add(far[n].e); l.Reverse(); foreach (var e in l) o.AddRange(o.Count == 0 ? e.pts : e.pts.Skip(1)); return o;
        }
        /// <summary>Beside the fork, in the widest gap between its ways, on level ground.</summary>
        static bool Place(Node f, out Vector3 at)
        {
            at = default; float most = -1e9f; for (int a = 0; a < 24; a++)
            {
                var u = new Vector2(Mathf.Cos(a * 0.2618f), Mathf.Sin(a * 0.2618f)); float gap = 180; foreach (var e in f.out_) gap = Mathf.Min(gap, Vector2.Angle(u, e.way));
                for (float r = 3f; r <= 14f; r += 0.75f) { var p = f.p + u * r; float road = BigLand.RoadOut(p.x, p.y); if (road < 0.7f) continue; float y = BigLand.At(p.x, p.y), lean = Mathf.Abs(BigLand.At(p.x + 1, p.y) - y) + Mathf.Abs(BigLand.At(p.x, p.y + 1) - y); if (BigLand.RiverOut(p.x, p.y) < 1.5f || BigLand.UnderBridge(p.x, p.y, 1f) || lean > 0.7f || y < TownPlan.Sea + 0.6f || Shrines.On(p.x, p.y, 1f)) continue; float good = gap * 0.05f - r - lean * 6f; if (good > most) { most = good; at = new Vector3(p.x, y, p.y); } break; }
            }
            return most > -1e8f;
        }

        // ------------------------------------------------------------------ standing there

        public static WaySigns One { get; private set; }
        public static void Begin(Transform under)
        {
            if (One != null || !BigLand.There) return; var g = new GameObject("Way signs"); g.transform.SetParent(under, false); One = g.AddComponent<WaySigns>(); var post = Standing.Has("way_sign") ? StreetBuilder.Prefab("way_sign") : null; var arm = Standing.Has("way_sign_arm") ? StreetBuilder.Prefab("way_sign_arm") : null; if (post == null || arm == null) { Debug.LogWarning("[Signs] no models yet: way_sign, way_sign_arm"); return; }
            foreach (var s in All) WaySign.Make(s, post, arm, g.transform);
        }
    }

    /// <summary>One of them, that can be read (its words big, for whoever can't make them out).</summary>
    public sealed class WaySign : MonoBehaviour, IUsable, IWorded
    {
        public WaySigns.Sign sign; readonly List<(TextMesh t, WaySigns.Arm a)> _words = new List<(TextMesh, WaySigns.Arm)>(); bool _us;
        public static void Make(WaySigns.Sign s, GameObject post, GameObject arm, Transform under)
        {
            var go = new GameObject("Way sign" + (s.where != null ? " at " + s.where : "")); go.transform.SetParent(under, false); go.transform.position = s.at; var q = go.AddComponent<WaySign>(); q.sign = s; var c = go.AddComponent<CapsuleCollider>(); c.center = new Vector3(0, 1.3f, 0); c.height = 2.6f; c.radius = 0.12f;
            var near = new List<Renderer>(); var far = new List<Renderer>(); GameObject Part(GameObject of, Transform to, List<Renderer> l) { var g = Instantiate(of, to); g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.identity; foreach (var k in g.GetComponentsInChildren<Collider>()) { k.enabled = false; Destroy(k); } l.AddRange(g.GetComponentsInChildren<Renderer>()); return g; }
            var post2 = Standing.Has("way_sign_mid") ? StreetBuilder.Prefab("way_sign_mid") : null; var arm2 = Standing.Has("way_sign_arm_mid") ? StreetBuilder.Prefab("way_sign_arm_mid") : null; Part(post, go.transform, near).name = "post"; if (post2 != null) Part(post2, go.transform, far).name = "post from further off";
            float y = 2.24f; foreach (var a in s.arms.OrderBy(a => a.far))
            {
                // (an arm's holder looks along the way with its own +X; the model in it is turned so that its point does)
                var g = new GameObject("arm: " + a.name); g.transform.SetParent(go.transform, false); g.transform.localPosition = new Vector3(0, y, 0); g.transform.localRotation = Quaternion.Euler(0, -Mathf.Atan2(a.way.y, a.way.x) * Mathf.Rad2Deg, 0); y -= 0.235f; var b = g.AddComponent<BoxCollider>(); b.center = new Vector3(0.5f, 0, 0); b.size = new Vector3(0.95f, 0.19f, 0.06f);
                var turn = Quaternion.Euler(0, Points(arm) ? 0 : 180, 0); Part(arm, g.transform, near).transform.localRotation = turn; if (arm2 != null) Part(arm2, g.transform, far).transform.localRotation = turn;
                foreach (float side in new[] { 1f, -1f }) { var t = Supermarket.Words(g.transform, "", g.transform.position + g.transform.right * 0.44f + g.transform.forward * (side * 0.021f), Quaternion.LookRotation(-g.transform.forward * side, Vector3.up), 0.088f, new Color(0.20f, 0.13f, 0.10f), "words"); near.Add(t.GetComponent<Renderer>()); q._words.Add((t, a)); }
            }
            q.Write(); var lod = go.AddComponent<LODGroup>(); lod.SetLODs(far.Count > 0 ? new[] { new LOD(0.09f, near.ToArray()), new LOD(0.006f, far.ToArray()) } : new[] { new LOD(0.006f, near.ToArray()) }); lod.RecalculateBounds();
        }
        /// <summary>Does the arm's model point along its own +X?</summary>
        static bool Points(GameObject arm) { var b = new Bounds(); bool any = false; foreach (var f in arm.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh != null) { var m = arm.transform.worldToLocalMatrix * f.transform.localToWorldMatrix; var c = m.MultiplyPoint3x4(f.sharedMesh.bounds.center); if (!any) { b = new Bounds(c, Vector3.zero); any = true; } else b.Encapsulate(c); } return b.center.x >= 0; }
        void Write() { _us = UI.Units.US; foreach (var (t, a) in _words) { t.text = a.name + "  " + UI.Units.Distance(a.far); t.transform.localScale = Vector3.one; float wide = t.GetComponent<Renderer>().bounds.size.magnitude; if (wide > 0.76f) t.transform.localScale = Vector3.one * (0.76f / wide); } }
        float _next; void Update() { if (Time.unscaledTime < _next) return; _next = Time.unscaledTime + 2f; if (_us != UI.Units.US) Write(); }
        public string Word(FirstPersonController me) => "read";
        public string Said => string.Join("; ", sign.arms.OrderBy(a => a.far).Select(a => $"{a.name} {UI.Units.Distance(a.far)}, {Shrines.Wind(a.way.x, a.way.y)}"));
        public void Use(FirstPersonController by) { by.LastUseSaid = Said; if (!by.aiDriven) UI.Toasts.Tell("ring", "Way sign", Said + ".", "waysign", 7f); }
    }
}
