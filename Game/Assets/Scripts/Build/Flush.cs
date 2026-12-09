using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// Flat things never lie in the same plane as what they are against. A tiled splashback pushed back until its
    /// face is level with the wall, a rug laid over another at the same height, a picture sunk into the plaster: two
    /// surfaces in one plane flicker as the view moves, since neither is in front. Each thin, flat part of a thing
    /// (a panel, a rug, a mat) is checked when the house is ready and whenever the thing is moved; one found level
    /// with, or a little behind, the surface in front of it is brought out to stand a few millimetres proud.
    /// Only where it is drawn moves: where the thing "is" (and is saved) stays as it was.
    /// </summary>
    public class Flush : MonoBehaviour
    {
        const float Proud = 0.004f;
        static readonly Dictionary<int, Vector3> _rest = new Dictionary<int, Vector3>();      // each part's own place in its thing, before any bringing out
        readonly HashSet<string> _again = new HashSet<string>();
        /// <summary>How many parts were brought out the last time everything was checked (tests read it).</summary>
        public static int Fixed { get; private set; }
        public static readonly List<string> Said = new List<string>();

        IEnumerator Start()
        {
            HouseLayout.Applied += s => { if (s.present && s.key != null) _again.Add(s.key); };
            yield return new WaitForSeconds(4f);
            All();
        }

        void LateUpdate()
        {
            if (_again.Count == 0 || Time.frameCount % 20 != 0) return;
            // (not while it is in someone's hand or in the air)
            var done = new List<string>();
            foreach (var key in _again)
            {
                if (!Placed.All.TryGetValue(key, out var p) || p == null) { done.Add(key); continue; }
                if (p.GetComponent<Rigidbody>() != null) continue;
                Check(p);
                done.Add(key);
            }
            foreach (var k in done) _again.Remove(k);
        }

        public static void All()
        {
            Fixed = 0; Said.Clear();
            Physics.SyncTransforms();
            foreach (var p in new List<Placed>(Placed.All.Values)) if (p != null && p.gameObject.activeInHierarchy) Fixed += Check(p);
            if (Fixed > 0) Debug.Log($"[Flush] {Fixed} flat part(s) lay level with what they are against and were brought out: {string.Join("; ", Said)}");
        }

        /// <summary>Checks one thing's flat parts. Gives how many were brought out.</summary>
        public static int Check(Placed p)
        {
            int n = 0;
            var mine = p.Bounds;
            float myVolume = mine.size.x * mine.size.y * mine.size.z;
            var slabs = new List<(Transform t, Bounds b, int axis)>();
            foreach (var r in p.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var t = r.transform;
                // (a cupboard's door, a drawer front, a door leaf: those move by themselves and stand where they are hung)
                if (t.GetComponentInParent<OpenPart>() != null || t.GetComponentInParent<Together.World.Door>() != null) continue;
                var owner = t.GetComponentInParent<Placed>();
                if (owner != p) continue;
                int id = t.GetInstanceID();
                if (t != p.transform)
                {
                    if (_rest.TryGetValue(id, out var rest)) t.localPosition = rest; else _rest[id] = t.localPosition;
                }
                var lb = mf.sharedMesh.bounds;
                var size = Vector3.Scale(lb.size, t.lossyScale);
                size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
                int thin = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
                int u = (thin + 1) % 3, w = (thin + 2) % 3;
                if (size[thin] > 0.03f || size[u] * size[w] < 0.04f) continue;
                var axis = Vector3.zero; axis[thin] = 1;
                var normal = t.TransformDirection(axis).normalized;
                var centre = t.TransformPoint(lb.center);
                float half = size[thin] * 0.5f;
                Vector3 along = t.TransformDirection(new Vector3(u == 0 ? 1 : 0, u == 1 ? 1 : 0, u == 2 ? 1 : 0)).normalized * (size[u] * 0.5f);
                Vector3 across = t.TransformDirection(new Vector3(w == 0 ? 1 : 0, w == 1 ? 1 : 0, w == 2 ? 1 : 0)).normalized * (size[w] * 0.5f);
                float push = 0; int sign = 0; string against = null;
                for (int side = -1; side <= 1; side += 2)
                {
                    var n3 = normal * side;
                    // from a little way in front of this face, looking back at it: what is the first thing there, and how deep?
                    foreach (var (a, b) in new[] { (0f, 0f), (0.6f, 0.6f), (-0.6f, 0.6f), (0.6f, -0.6f), (-0.6f, -0.6f) })
                    {
                        var from = centre + along * a + across * b + n3 * (half + 0.2f);
                        float nearest = float.MaxValue; Collider first = null;
                        foreach (var h in Physics.RaycastAll(from, -n3, 0.2f + size[thin] + 0.02f, ~0, QueryTriggerInteraction.Ignore))
                        {
                            if (h.collider.transform.IsChildOf(p.transform) || h.distance >= nearest) continue;
                            if (h.collider.GetComponentInParent<Together.Player.FirstPersonController>() != null) continue;
                            // (only what it lies against counts: the house itself, or something much bigger. Not the bread on the plate.)
                            var other = h.collider.GetComponentInParent<Placed>();
                            if (other != null) { var ob = other.Bounds; if (ob.size.x * ob.size.y * ob.size.z < myVolume * 4f) continue; }
                            nearest = h.distance; first = h.collider;
                        }
                        if (first == null) continue;
                        // how far that surface stands in front of my face (+: it covers me; 0: level; -: I am proud of it)
                        float over = 0.2f - nearest;
                        // (only level counts: proud of it is right, and well behind it is a plate on a shelf or a thing in a cupboard, hidden and no trouble)
                        if (Mathf.Abs(over) > 0.0025f) continue;
                        if (over + Proud > push) { push = over + Proud; sign = side; against = first.name; }
                    }
                }
                { var wb = r.bounds; int wa = wb.size.x <= wb.size.y && wb.size.x <= wb.size.z ? 0 : wb.size.y <= wb.size.z ? 1 : 2; if (wb.size[wa] <= 0.035f) slabs.Add((t, wb, wa)); }
                if (sign == 0) continue;
                t.position += normal * (sign * push);
                n++;
                if (Said.Count < 40) Said.Add($"{p.label ?? p.key}/{r.name} against {against}, out {push * 1000f:0.0} mm");
            }
            // two flat parts of the one thing lying level, one over the other (a small rug on a big one): the smaller is raised
            for (int i = 0; i < slabs.Count; i++)
                for (int j = 0; j < slabs.Count; j++)
                {
                    if (i == j) continue;
                    var (ta, a, ax) = slabs[i]; var (_, b, bx) = slabs[j];
                    if (ax != bx || ta == p.transform) continue;
                    int u = (ax + 1) % 3, w = (ax + 2) % 3;
                    if (a.size[u] * a.size[w] > b.size[u] * b.size[w] || (a.size[u] * a.size[w] == b.size[u] * b.size[w] && i < j)) continue;      // the smaller one moves
                    if (a.min[u] > b.max[u] - 0.01f || a.max[u] < b.min[u] + 0.01f || a.min[w] > b.max[w] - 0.01f || a.max[w] < b.min[w] + 0.01f) continue;
                    bool top = Mathf.Abs(a.max[ax] - b.max[ax]) < 0.0015f, bottom = Mathf.Abs(a.min[ax] - b.min[ax]) < 0.0015f;
                    if (!top && !bottom) continue;
                    var step = Vector3.zero; step[ax] = top ? Proud : -Proud;
                    if (ax == 1) step = Vector3.up * Proud;      // (lying flat: up, never down into the floor)
                    ta.position += step;
                    n++;
                    if (Said.Count < 40) Said.Add($"{p.label ?? p.key}/{ta.name} over {slabs[j].t.name}, out {Proud * 1000f:0.0} mm");
                }
            // a thing with glass in it (a glass-sided computer, a tank, a lantern) shows its own floor through the glass:
            // standing with that floor level with the top it is on, the two flicker. It is drawn a hair higher.
            bool glass = false;
            var all = p.GetComponentsInChildren<MeshRenderer>();
            foreach (var r in all)
            {
                if (glass) break;
                foreach (var m in r.sharedMaterials) if (m != null && m.name.ToLowerInvariant().Contains("glass")) { glass = true; break; }
            }
            if (glass && p.transform.childCount > 0 && p.GetComponentInChildren<OpenPart>() == null)
            {
                var kids = new List<Transform>();
                foreach (Transform k in p.transform)
                {
                    if (k.GetComponentInParent<OpenPart>() != null) continue;
                    int id = k.GetInstanceID();
                    if (_rest.TryGetValue(id, out var rest)) { if (!slabs.Exists(s => s.t == k)) k.localPosition = rest; } else _rest[id] = k.localPosition;
                    kids.Add(k);
                }
                bool any = false; var box = new Bounds();
                foreach (var r in all) { if (!r.enabled || r.transform == p.transform) continue; if (!any) { box = r.bounds; any = true; } else box.Encapsulate(r.bounds); }
                if (any && box.size.y > 0.06f)
                {
                    var from = new Vector3(box.center.x, box.min.y + 0.05f, box.center.z);
                    float nearest = float.MaxValue; string on = null;
                    foreach (var h in Physics.RaycastAll(from, Vector3.down, 0.06f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (h.collider.transform.IsChildOf(p.transform) || h.distance >= nearest) continue;
                        if (h.collider.GetComponentInParent<Together.Player.FirstPersonController>() != null) continue;
                        // (only on another thing's top: a floor is never seen through a thing's own base)
                        if (h.collider.GetComponentInParent<Placed>() == null) continue;
                        nearest = h.distance; on = h.collider.name;
                    }
                    if (on != null && Mathf.Abs(0.05f - nearest) <= 0.0025f)
                    {
                        foreach (var k in kids) k.position += Vector3.up * 0.002f;
                        n++;
                        if (Said.Count < 40) Said.Add($"{p.label ?? p.key} (glass) standing level on {on}, up 2.0 mm");
                    }
                }
            }
            return n;
        }
    }
}
