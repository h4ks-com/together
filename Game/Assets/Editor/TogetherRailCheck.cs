using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Town;
using Together.World;
using UnityEngine;

/// <summary>Do the railway's models stand where their solid shapes are, and is the track solid? For every piece of the kits: the floors its maker wrote down
/// (boxes with a top between -0.5 and 9 m) are looked for in what is drawn, a finger's breadth about them; and the other way round, tried both as the
/// game puts it up and turned half round, so that a wrong turn cannot pass. usage: run_unity.sh TogetherRailCheck.Run</summary>
public static class TogetherRailCheck
{
    static float Found(GameObject root, List<Collider> drawn, JArray boxes, bool turned)
    {
        int all = 0, hit = 0; var rnd = new System.Random(7);
        foreach (var b in boxes)
        {
            float x0 = Mathf.Min((float)b[0], (float)b[3]), x1 = Mathf.Max((float)b[0], (float)b[3]), z0 = Mathf.Min((float)b[1], (float)b[4]), z1 = Mathf.Max((float)b[1], (float)b[4]), top = Mathf.Max((float)b[2], (float)b[5]);
            if ((x1 - x0) * (z1 - z0) < 0.5f || top < -0.5f || top > 9f) continue;
            for (int i = 0; i < 6; i++)
            {
                var p = new Vector3(Mathf.Lerp(x0, x1, 0.05f + 0.9f * (float)rnd.NextDouble()), top + 0.25f, Mathf.Lerp(z0, z1, 0.05f + 0.9f * (float)rnd.NextDouble())); if (turned) { p.x = -p.x; p.z = -p.z; } all++;
                foreach (var c in drawn) if (c.Raycast(new Ray(root.transform.TransformPoint(p), Vector3.down), out _, 0.45f)) { hit++; break; }
            }
        }
        return all == 0 ? -1 : hit / (float)all;
    }
    public static void Run()
    {
        int bad = 0, seen = 0; void Say(bool ok, string s) { if (!ok) bad++; Debug.Log("[Together] rail check " + (ok ? "RIGHT: " : "WRONG: ") + s); }
        foreach (var ta in Resources.LoadAll<TextAsset>("Trains"))
        {
            if (!ta.name.EndsWith("_marks")) continue; string id = ta.name.Substring(0, ta.name.Length - 6); var p = Resources.Load<GameObject>("Trains/" + id); JObject j; try { j = JObject.Parse(ta.text); } catch { continue; } if (p == null || !(j["colliders"] is JArray boxes) || boxes.Count == 0) continue;
            var root = new GameObject(id); var go = Round.Model(p, root.transform); var drawn = new List<Collider>(); foreach (var f in go.GetComponentsInChildren<MeshFilter>()) { var c = f.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = f.sharedMesh; drawn.Add(c); } Physics.SyncTransforms();
            float here = Found(root, drawn, boxes, false), other = Found(root, drawn, boxes, true); if (here >= 0) { seen++; bool same = Mathf.Abs(here - other) < 0.02f; if (Mathf.Max(here, other) >= 0.3f && here < other - 0.02f) Say(false, $"{id}: of the solid floors {here:P0} are drawn where they are ({other:P0} if turned half round)"); else Debug.Log($"[Rail check] {id}: {here:P0} ({other:P0} turned){(same ? " (alike both ways)" : "")}"); }
            Object.DestroyImmediate(root);
        }
        Say(seen > 20 && bad == 0, $"{seen} models looked at, {bad} lie otherwise than their solid shapes");
        // the track: a near length has a surface one stands on, at the ballast's height, all along and across
        { var dt = Resources.Load<TextAsset>("World/rail"); if (dt != null && !Deep.There) Deep.Read(dt.text); }
        Rail.Load(); RailTrack.Arches(); var lp = Rail.Loops[0]; int tried = 0, stood = 0; float worst = 0;
        foreach (int i in new[] { 3, 60, 150, (int)(lp.great / RailTrack.Chunk), (int)(lp.great / RailTrack.Chunk) + 1 })
        {
            var me = RailTrack.Shape(0, i, 2, (x, z) => -0.2f).Make("t", true); var g = new GameObject("t"); g.transform.position = lp.At((i + 0.5f) * RailTrack.Chunk); var c = g.AddComponent<MeshCollider>(); c.sharedMesh = me; Physics.SyncTransforms();
            for (float s = i * RailTrack.Chunk + 2; s < (i + 1) * RailTrack.Chunk - 2; s += 3.3f) foreach (float x in new[] { -3.9f, -2.1f, 0f, 2.1f, 3.9f })
            {
                var d = lp.Dir(s); var r = Vector3.Cross(Vector3.up, new Vector3(d.x, 0, d.z).normalized); var q = lp.At(s) + r * x; tried++; if (c.Raycast(new Ray(q + Vector3.up * 1.5f, Vector3.down), out var h, 4f)) { stood++; worst = Mathf.Max(worst, Mathf.Abs(h.point.y - (q.y - Rail.Bed))); }
            }
            Object.DestroyImmediate(g);
        }
        Say(stood == tried && worst < 0.3f, $"the track is solid: {stood} of {tried} spots on it can be stood on, at most {worst:0.00} m from the ballast's height");
        // a whole station: wherever a floor is drawn one stands on it, and nothing solid is where nothing is drawn; what stands about on it touches it
        foreach (bool great in new[] { false, true })
        {
            var st = RailStations.Whole(great, 2, new Material(Shader.Find("Together/Painted"))); if (st == null) { Say(false, "no station to look at"); continue; } var solids = st.GetComponentsInChildren<Collider>().ToList();
            var inv = st.transform.worldToLocalMatrix; foreach (var f in st.GetComponentsInChildren<MeshFilter>()) { if (f.GetComponentsInParent<Transform>().Any(t => t.name == "far")) continue; var c = f.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = f.sharedMesh; f.gameObject.layer = 31; }
            if (great)
            {
                // the underground's track lies open from mouth to mouth: nothing drawn over it or through where its train goes (its podium and the coast line beside it too)
                var add = new List<GameObject>(); foreach (int i in new[] { -4, -3, -2, -1, 0, 1, 2, 3, 4 }) { int all = Mathf.CeilToInt(lp.length / RailTrack.Chunk), c = (int)(lp.great / RailTrack.Chunk) + i; c = (c % all + all) % all; var g = new GameObject("the line's length " + c) { layer = 31 }; g.transform.position = lp.At((c + 0.5f) * RailTrack.Chunk); g.AddComponent<MeshCollider>().sharedMesh = RailTrack.Shape(0, c, 2, (x, z) => -0.2f).Make("t", true); add.Add(g); }
                Physics.SyncTransforms(); int over = 0, looked = 0; var what = new Dictionary<string, (int n, float lo, float hi, float up)>(); bool deep = st.GetComponentsInChildren<Transform>().Any(t => t.name.StartsWith("sgl_"));
                for (float z = -288; z <= 288; z += 0.5f) foreach (float x in new[] { -1.15f, -0.4f, 0.4f, 1.15f })
                {
                    float y = 0.3f - 0.04f * Mathf.Max(0, Mathf.Abs(z) - 113.7f); looked++; if (!Physics.Raycast(st.transform.TransformPoint(new Vector3(13.6f + x, y + 3.1f, z)), Vector3.down, out var h, 2.8f, 1 << 31)) continue;
                    over++; string n = (h.collider.transform.parent != null ? h.collider.transform.parent.name + "/" : "") + h.collider.name; float up = 3.1f - h.distance; what[n] = what.TryGetValue(n, out var w) ? (w.n + 1, Mathf.Min(w.lo, z), Mathf.Max(w.hi, z), Mathf.Max(w.up, up)) : (1, z, z, up);
                }
                Say(over == 0 && deep, $"over the underground's track ({looked} spots, its cuttings {(deep ? "stand" : "ARE NOT THERE")}) lies: {(over == 0 ? "nothing" : string.Join("; ", what.Select(q => $"{q.Key} at {q.Value.n} spots, z {q.Value.lo:0} to {q.Value.hi:0}, up to {q.Value.up:0.00} m over the rails")))}"); foreach (var g in add) Object.DestroyImmediate(g);
            }
            foreach (var s in solids) s.gameObject.layer = 30; Physics.SyncTransforms(); int floor = 0, through = 0, air = 0; var where = new List<string>(); var whereAir = new List<string>(); float wide = great ? 100 : 28;
            for (float x = -wide; x <= wide; x += 0.77f) for (float z = -96; z <= 96; z += 1.13f)
            {
                var o = st.transform.TransformPoint(new Vector3(x, 1.25f + 0.35f, z)); bool d = Physics.Raycast(o, Vector3.down, out var hd, 0.7f, 1 << 31), s = Physics.Raycast(o, Vector3.down, out var hs, 0.7f, 1 << 30); if (d && hd.normal.y < 0.7f) continue;
                if (d) floor++; if (d && (!s || Mathf.Abs(hs.point.y - hd.point.y) > 0.2f)) { through++; if (through % 60 == 1) where.Add($"({x:0},{z:0}) {hd.collider.name}"); }
                if (!d && s && !Physics.Raycast(o + Vector3.up * 0.3f, Vector3.down, 1.2f, 1 << 31)) { air++; if (air % 60 == 1) whereAir.Add($"({x:0},{z:0}) {hs.collider.transform.parent.name}"); }
            }
            Say(floor > 500 && through < floor * 0.02f, $"{st.name}: of {floor} spots of drawn floor at platform height {through} would be fallen through: {string.Join(", ", where.Take(8))}"); Say(air < floor * 0.02f, $"{st.name}: {air} spots hold one up where nothing is drawn: {string.Join(", ", whereAir.Take(8))}");
            int stand = 0, hang = 0; var hung = new List<string>(); foreach (Transform t in st.GetComponentsInChildren<Transform>()) { if (!(t.name.EndsWith("_bench") || t.name.EndsWith("_lamp") || t.name.EndsWith("_nameboard"))) continue; stand++; if (!Physics.Raycast(t.position + Vector3.up * 0.3f, Vector3.down, out var h, 0.45f, 1 << 30)) { hang++; hung.Add($"{t.name} {st.transform.InverseTransformPoint(t.position):0}"); } }
            Say(hang == 0, $"{st.name}: {stand} benches, lamps and name boards, {hang} with no floor under them: {string.Join(", ", hung.Take(8))}"); Object.DestroyImmediate(st.transform.root.gameObject);
        }
        Debug.Log($"[Together] rail check done: {bad} wrong");
    }
}
