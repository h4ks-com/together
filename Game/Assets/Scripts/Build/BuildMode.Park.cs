using Together.Park;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// Setting down the skate park's pieces (asked for on 2026-12-23: "individual buildable ramps that I can make something
    /// cool with"). A ramp carried near another closes up to it: its side goes flush against the other's side, and where
    /// their ends nearly line up, they line up, so a row of quarter pipes is one wall with no gap for a wheel to drop
    /// into. It works from what is ridden (each piece's own description), not from the model's outline, so a rail's feet
    /// or a deck's fence posts do not hold two ramps apart. G (free placing) switches it off with the grid.
    /// </summary>
    public partial class BuildMode
    {
        const float ParkReach = 0.45f;      // (how near a side has to be before it closes up)

        /// <summary>Where a park piece carried to p (turned 'turn' degrees) is put: p, or flush against the nearest piece.</summary>
        Vector3 ParkSnap(Vector3 p, float turn, Placed carried)
        {
            var mine = ParkPiece.DefOf(carried.catalogueId);
            if (mine == null) return p;
            float best = ParkReach; Vector3 to = p; bool any = false;
            foreach (var other in ParkPiece.All)
            {
                if (other == null || other.def == null || other.transform.IsChildOf(carried.transform)) continue;
                var ot = other.transform;
                if (Mathf.Abs(ot.position.y - p.y) > 0.3f || ot.up.y < 0.99f) continue;                     // (on the same ground, and standing straight)
                float rel = Mathf.DeltaAngle(ot.eulerAngles.y, turn), quarter = Mathf.Round(rel / 90f) * 90f;
                if (Mathf.Abs(rel - quarter) > 1.5f) continue;                                              // only pieces square to this one
                if ((ot.position - p).sqrMagnitude > Sq(other.def.size.magnitude + mine.size.magnitude)) continue;

                // in the other piece's own space both are plain rectangles: A is its own, B is mine where I hold it
                Vector2 a0 = new Vector2(other.def.min.x, other.def.min.z), a1 = a0 + new Vector2(other.def.size.x, other.def.size.z);
                var q = Quaternion.Euler(0, quarter, 0);
                Vector3 c0 = q * new Vector3(mine.min.x, 0, mine.min.z), c1 = q * new Vector3(mine.min.x + mine.size.x, 0, mine.min.z + mine.size.z);
                var at = ot.InverseTransformPoint(p);
                Vector2 b0 = new Vector2(Mathf.Min(c0.x, c1.x) + at.x, Mathf.Min(c0.z, c1.z) + at.z), b1 = new Vector2(Mathf.Max(c0.x, c1.x) + at.x, Mathf.Max(c0.z, c1.z) + at.z);

                for (int axis = 0; axis < 2; axis++)
                {
                    int side = 1 - axis;
                    // flush along this axis: my far side against its near side, or my near side against its far side
                    float d1 = a0[axis] - b1[axis], d2 = a1[axis] - b0[axis];
                    float flush = Mathf.Abs(d1) < Mathf.Abs(d2) ? d1 : d2;
                    if (Mathf.Abs(flush) >= best) continue;
                    // (only beside it: the two must share some of the other direction, or nearly)
                    if (b1[side] < a0[side] - ParkReach || b0[side] > a1[side] + ParkReach) continue;
                    // and across: ends level with its ends, or middle on its middle, whichever is nearest and near enough
                    float e0 = a0[side] - b0[side], e1 = a1[side] - b1[side], mid = (a0[side] + a1[side] - b0[side] - b1[side]) * 0.5f;
                    float across = Mathf.Abs(e0) <= Mathf.Abs(e1) ? e0 : e1;
                    if (Mathf.Abs(mid) < Mathf.Abs(across)) across = mid;
                    if (Mathf.Abs(across) > ParkReach) across = 0;
                    var shift = Vector3.zero; shift[axis == 0 ? 0 : 2] = flush; shift[side == 0 ? 0 : 2] = across;
                    best = Mathf.Abs(flush); to = p + ot.TransformVector(shift); any = true;
                }
            }
            return any ? new Vector3(to.x, p.y, to.z) : p;
        }

        static float Sq(float v) => v * v;

        static bool IsPark(Placed p) => p != null && ParkPiece.Is(p.catalogueId);
    }
}
