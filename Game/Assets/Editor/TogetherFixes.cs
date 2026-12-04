// Together: things put right in the built scene without re-exporting from Blender or re-baking the lighting.
// Every step looks at how things stand now and only moves what is wrong, so running it again changes nothing.
using System.Collections.Generic;
using System.Linq;
using Together.World;
using UnityEngine;

public static class TogetherFixes
{
    static Dictionary<string, MeshRenderer> _all;

    static MeshRenderer Find(string name) => _all.TryGetValue(name, out var r) ? r : null;

    public static void Apply()
    {
        _all = new Dictionary<string, MeshRenderer>();
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (!_all.ContainsKey(r.name)) _all[r.name] = r;
        Doors();
        Chairs();
        Pillows();
        ArtInFrames();
    }

    // ---------------------------------------------------------------- pictures

    /// <summary>The painted pictures (hills, suns) were bigger than the frames they hang in and stood a little in
    /// front of them, spilling over the sides. Shrink each to fit the frame's opening and set it flush with the frame.</summary>
    static void ArtInFrames()
    {
        const float border = 0.055f;
        var frames = _all.Values.Where(r => r.name.StartsWith("Frame_")).ToList();
        foreach (var art in _all.Values.Where(r => r.name.StartsWith("Art_")).ToList())
        {
            var ab = art.bounds;
            MeshRenderer best = null;
            float bestOverlap = 0;
            foreach (var f in frames)
            {
                var fb = f.bounds;
                var lo = Vector3.Max(ab.min, fb.min - Vector3.one * 0.03f);
                var hi = Vector3.Min(ab.max, fb.max + Vector3.one * 0.03f);
                var d = hi - lo;
                if (d.x < 0 || d.y < 0 || d.z < 0) continue;
                float o = Mathf.Max(d.x, 0.001f) * Mathf.Max(d.y, 0.001f) * Mathf.Max(d.z, 0.001f);
                if (o > bestOverlap) { bestOverlap = o; best = f; }
            }
            if (best == null) { Debug.Log($"[Together] {art.name}: no frame round it, left as it is"); continue; }
            var fbx = best.bounds;
            // which way the wall faces: the frame's thinnest side
            int n = fbx.size.x < fbx.size.z ? 0 : 2;
            int u = n == 0 ? 2 : 0;
            float innerU = Mathf.Max(0.05f, fbx.size[u] - 2 * border), innerV = Mathf.Max(0.05f, fbx.size.y - 2 * border);
            float s = Mathf.Min(1f, 0.96f * innerU / Mathf.Max(ab.size[u], 0.01f), 0.96f * innerV / Mathf.Max(ab.size.y, 0.01f));      // already fitting: left alone
            var t = art.transform;
            var c = ab.center;
            t.position = c + (t.position - c) * s;
            t.localScale *= s;
            // centre it in the frame, then sit it on the frame's face on the room side (the side the picture was on)
            var target = fbx.center;
            float roomSide = Mathf.Sign(ab.center[n] - fbx.center[n]);
            if (roomSide == 0) roomSide = 1;
            target[n] = fbx.center[n] + roomSide * (fbx.extents[n] + 0.0015f + ab.extents[n] * s);
            var move = target - c;
            t.position += move;
            Debug.Log($"[Together] {art.name} fitted into {best.name}: scaled {s:0.00}");
        }
    }

    // ---------------------------------------------------------------- doors

    static Door DoorOn(string name)
    {
        var r = Find(name);
        if (r == null) { Debug.LogWarning("[Together] no door leaf " + name); return null; }
        var d = r.GetComponent<Door>();
        if (d == null) d = r.gameObject.AddComponent<Door>();
        d.worksAnother = null;
        return d;
    }

    static void Doors()
    {
        // every hinged door in the house: the leaf's own origin is its hinge. The front door and the locked door
        // start locked; the host can unlock them (L).
        foreach (var name in _all.Keys.Where(n => n.StartsWith("Door_") && n.EndsWith("_Leaf")).OrderBy(n => n).ToList())
        {
            var d = DoorOn(name);
            if (d == null) continue;
            bool locked = name.Contains("Locked") || name.Contains("Front");
            d.kind = Door.Kind.Swing;
            d.locked = locked;
            d.hinge = d.transform.position;
            d.openAngle = 96f;
            Debug.Log($"[Together] door {name}: swings on hinge {d.hinge}{(locked ? ", starts locked" : "")}");
        }
        // balcony: two glazed leaves on separate tracks; the first slides across in front of the second
        var a = DoorOn("Balcony_DoorLeaf_1");
        var b = DoorOn("Balcony_DoorLeaf_2");
        if (a != null && b != null)
        {
            var ba = a.GetComponent<Renderer>().bounds;
            var bb = b.GetComponent<Renderer>().bounds;
            Vector3 dir = bb.center - ba.center;
            dir.y = 0;
            bool alongX = Mathf.Abs(dir.x) > Mathf.Abs(dir.z);
            float width = alongX ? ba.size.x : ba.size.z;
            dir = alongX ? new Vector3(Mathf.Sign(dir.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(dir.z));
            a.kind = Door.Kind.Slide;
            a.locked = false;
            a.slide = dir * (width - 0.12f);
            a.time = 0.9f;
            b.kind = Door.Kind.Slide;
            b.slide = Vector3.zero;
            b.worksAnother = a;
            Debug.Log($"[Together] balcony door: leaf 1 slides {a.slide}");
        }
    }

    // ---------------------------------------------------------------- dining chairs

    static Vector3[] WorldVerts(MeshRenderer r)
    {
        var t = r.transform;
        return r.GetComponent<MeshFilter>().sharedMesh.vertices.Select(v => t.TransformPoint(v)).ToArray();
    }

    /// <summary>The chairs were built with their backs to the table. Turn round any whose back is on the table side.</summary>
    static void Chairs()
    {
        var table = Find("DiningTable");
        if (table == null) return;
        Vector3 centre = table.bounds.center;
        for (int i = 1; i <= 8; i++)
        {
            var r = Find("DiningChair_" + i);
            if (r == null) continue;
            var verts = WorldVerts(r);
            var high = verts.Where(v => v.y > 0.7f).ToArray();          // only the backrest is up here
            var low = verts.Where(v => v.y < 0.3f).ToArray();           // the legs: their middle is the chair's middle
            if (high.Length == 0 || low.Length == 0) continue;
            Vector3 back = high.Aggregate(Vector3.zero, (s, v) => s + v) / high.Length;
            Vector3 mid = low.Aggregate(Vector3.zero, (s, v) => s + v) / low.Length;
            // the two back legs carry on up, so the legs' middle sits a little toward the back; the seat's middle is the
            // midpoint of the bounds, which is what turning must keep in place
            Vector3 pivot = r.bounds.center;
            Vector3 toBack = back - mid; toBack.y = 0;
            Vector3 toTable = centre - pivot; toTable.y = 0;
            bool wrong = Vector3.Dot(toBack, toTable) > 0;
            Debug.Log($"[Together] {r.name}: back is {(wrong ? "toward the table: turning it round" : "away from the table: fine")}");
            if (!wrong) continue;
            var turn = Quaternion.Euler(0, 180, 0);
            var t = r.transform;
            pivot.y = 0;
            t.SetPositionAndRotation(pivot + turn * (t.position - pivot), turn * t.rotation);
        }
    }

    // ---------------------------------------------------------------- sofa throw pillows

    /// <summary>The direction a flat-ish object is thinnest in (the normal of a pillow's face).</summary>
    static Vector3 ThinAxis(Vector3[] v, Vector3 c)
    {
        float xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
        foreach (var p in v)
        {
            var d = p - c;
            xx += d.x * d.x; xy += d.x * d.y; xz += d.x * d.z; yy += d.y * d.y; yz += d.y * d.z; zz += d.z * d.z;
        }
        float tr = xx + yy + zz;
        // the strongest direction of (trace - covariance) is the weakest direction of the covariance
        Vector3 n = new Vector3(0.31f, 0.52f, 0.79f);
        for (int i = 0; i < 200; i++)
        {
            n = new Vector3((tr - xx) * n.x - xy * n.y - xz * n.z, -xy * n.x + (tr - yy) * n.y - yz * n.z, -xz * n.x - yz * n.y + (tr - zz) * n.z).normalized;
        }
        return n;
    }

    static Vector3 Axis(Vector3 v)
    {
        v.y = 0;
        return Mathf.Abs(v.x) >= Mathf.Abs(v.z) ? new Vector3(Mathf.Sign(v.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(v.z));
    }

    /// <summary>The pillows meant to be propped against the back cushions were tipped the wrong way and flopped
    /// forward off the seats, and one of the flat ones slid off the front. Stand the propped ones back against the
    /// cushion behind them and lay the flat ones on the seat.</summary>
    static void Pillows()
    {
        var seats = _all.Values.Where(r => r.name.StartsWith("Sofa_Seat_") && !r.name.Contains("_piping_")).ToList();
        var backs = _all.Values.Where(r => r.name.StartsWith("Sofa_Back_") && !r.name.Contains("_piping_")).ToList();
        if (seats.Count == 0 || backs.Count == 0) return;
        for (int i = 1; i <= 12; i++)
        {
            var r = Find("ThrowPillow_" + i);
            if (r == null) continue;
            bool flat = i == 2 || i == 4;
            var verts = WorldVerts(r);
            Vector3 c = verts.Aggregate(Vector3.zero, (s, v) => s + v) / verts.Length;
            var seat = seats.OrderBy(s => s.bounds.SqrDistance(c)).First();
            var back = backs.OrderBy(b => (b.bounds.center - seat.bounds.center).sqrMagnitude).First();
            Vector3 f = Axis(seat.bounds.center - back.bounds.center);                          // out from the back, across the seat
            float backFront = Vector3.Dot(f, back.bounds.center) + Mathf.Abs(Vector3.Dot(f, back.bounds.extents));
            float seatFront = Vector3.Dot(f, seat.bounds.center) + Mathf.Abs(Vector3.Dot(f, seat.bounds.extents));
            float seatTop = seat.bounds.max.y;

            Vector3 n = ThinAxis(verts, c);
            Vector3 want;
            if (flat)
            {
                if (n.y < 0) n = -n;
                want = Vector3.up;
            }
            else
            {
                Vector3 nh = new Vector3(n.x, 0, n.z);
                if (Vector3.Dot(nh, f) < 0) { nh = -nh; n = -n; }
                nh = nh.magnitude < 0.2f ? f : nh.normalized;                                   // keep the casual angle it was left at
                want = (nh * Mathf.Cos(14f * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(14f * Mathf.Deg2Rad)).normalized;   // leaning back
            }
            var turn = Quaternion.FromToRotation(n, want);
            float minY = float.MaxValue, rear = float.MaxValue, front = float.MinValue;
            foreach (var v in verts)
            {
                var p = c + turn * (v - c);
                minY = Mathf.Min(minY, p.y);
                float along = Vector3.Dot(p, f);
                rear = Mathf.Min(rear, along);
                front = Mathf.Max(front, along);
            }
            float up = seatTop - 0.02f - minY;                                                  // settled a little into the cushion
            float slideF = flat ? backFront + 0.01f - rear : backFront - 0.03f - rear;          // propped: pressed against the back
            if (flat) slideF = Mathf.Min(slideF, Mathf.Max(seatFront + 0.03f - front, backFront - 0.03f - rear));
            Vector3 move = Vector3.up * up + f * slideF;
            float angle = Quaternion.Angle(Quaternion.identity, turn);
            Debug.Log($"[Together] {r.name} ({(flat ? "flat" : "propped")}) on {seat.name} against {back.name}: turned {angle:0.0} deg, moved {move.magnitude:0.000} m");
            if (angle < 0.5f && move.magnitude < 0.004f) continue;
            foreach (var part in _all.Values.Where(x => x.name == r.name || x.name.StartsWith(r.name + "_piping_")))
            {
                var t = part.transform;
                t.SetPositionAndRotation(c + turn * (t.position - c) + move, turn * t.rotation);
            }
        }
    }
}
