using System.Collections.Generic;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// Furniture from the catalogue arrives as one solid box, which is right for a cushion or a fridge and wrong for
    /// anything with room in it: a cube shelf, a bookcase, a table, a clothes rail. Such a piece is given its real
    /// shape instead, so things go into a shelf's cubbies and under a table (thrown, set down by hand, or placed in
    /// build mode), the centre pointer and your hands reach what stands inside, and a ball rolls under a bench.
    /// Whether a piece has room in it is measured, not listed: lines are sent through its box from every side, and
    /// it counts as open when enough of them get well inside (or right through) before they meet anything.
    /// Seats keep their box (looking between a chair's slats should still find the chair), and so does anything light
    /// enough to be carried in a hand.
    /// </summary>
    public static class OpenShapes
    {
        static readonly Dictionary<string, bool> _known = new Dictionary<string, bool>();

        public static void Fit(GameObject go, string model)
        {
            var box = go.GetComponent<BoxCollider>();
            if (box == null || go.GetComponentsInChildren<Collider>().Length != 1) return;      // (anything with its own colliders knows its shape already)
            if (Together.World.Seats.CanSitOn(model)) return;
            if (go.GetComponentInChildren<Together.Player.IUsable>() != null) return;      // (a pool table, a rack, a machine: their own code knows their shape)
            var size = Vector3.Scale(box.size, go.transform.lossyScale);
            if (!Together.Player.Hands.IsHeavy(new Bounds(Vector3.zero, size))) return;
            var meshes = new List<MeshFilter>();
            int tris = 0;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || !mf.sharedMesh.isReadable || mf.GetComponent<Renderer>() == null) continue;
                meshes.Add(mf); tris += mf.sharedMesh.triangles.Length / 3;
            }
            if (meshes.Count == 0 || tris > 200000) return;
            if (_known.TryGetValue(model, out bool open) && !open) return;

            var made = new List<MeshCollider>();
            foreach (var mf in meshes)
            {
                Together.World.Solids.Now(mf.sharedMesh); var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                made.Add(mc);
            }
            if (!_known.ContainsKey(model))
            {
                Physics.SyncTransforms();
                _known[model] = open = Measure(go.transform, box, made, out string said);
                Debug.Log($"[Shapes] {model}: {said}: {(open ? "it has room in it, so it gets its real shape" : "solid enough: it stays a box")}");
            }
            if (!open) { foreach (var mc in made) Object.Destroy(mc); return; }
            box.enabled = false;
            Object.Destroy(box);
        }

        // lines through the box from each of its six sides: how many get a third of the way in or further
        static bool Measure(Transform t, BoxCollider box, List<MeshCollider> shape, out string said)
        {
            const int N = 9;
            Vector3 half = box.size / 2f;
            float bestSide = 0, all = 0; int sides = 0;
            for (int axis = 0; axis < 3; axis++)
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    if (axis == 1 && sign < 0) continue;      // (from underneath says nothing about what you can put in it)
                    int u = (axis + 1) % 3, v = (axis + 2) % 3;
                    int deep = 0, n = 0;
                    for (int i = 0; i < N; i++)
                        for (int j = 0; j < N; j++)
                        {
                            Vector3 local = box.center;
                            local[u] += half[u] * (((i + 0.5f) / N) * 2f - 1f) * 0.9f;
                            local[v] += half[v] * (((j + 0.5f) / N) * 2f - 1f) * 0.9f;
                            local[axis] += half[axis] * sign * 1.05f;
                            Vector3 dirLocal = Vector3.zero; dirLocal[axis] = -sign;
                            Vector3 from = t.TransformPoint(local), dir = t.TransformDirection(dirLocal).normalized;
                            float depth = half[axis] * 2f * Mathf.Abs(t.lossyScale[axis]);
                            float nearest = float.MaxValue;
                            var ray = new Ray(from, dir);
                            foreach (var mc in shape) if (mc.Raycast(ray, out var hit, depth * 1.1f)) nearest = Mathf.Min(nearest, hit.distance);
                            n++;
                            if (nearest > depth * 0.38f) deep++;
                        }
                    float share = deep / (float)n;
                    bestSide = Mathf.Max(bestSide, share); all += share; sides++;
                }
            said = $"from its most open side {bestSide * 100:0}% of lines get well inside, {all / sides * 100:0}% over all sides";
            return bestSide > 0.4f;
        }
    }
}
