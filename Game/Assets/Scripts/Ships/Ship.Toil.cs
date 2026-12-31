using Together.Avatars;
using Together.Net;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>What everybody aboard is seen to do with their hands and their backs: whoever steers has the wheel, whoever serves a gun, pumps, hauls, turns the winch or holds planks to a
    /// hole is at it with all of themselves. Players, friends and companions here; the ship's own crew by the same few lines from ShipFolk. Only seen: nothing is decided here.</summary>
    public partial class Ship
    {
        const float ToilSeen = 90f;
        internal void Toils()
        {
            if (plan == null || NetGame.Headless || (Fly.Drone.Eye - transform.position).sqrMagnitude > (ToilSeen + plan.length) * (ToilSeen + plan.length)) return; var net = NetGame.Instance; if (net == null) return; var me = Media.Radio.LocalPlayer();
            if (me != null && me.Aboard == this) Toil(net.MyBody, me.AboardSpot, _job?.kind, _job?.mast, true); foreach (var o in net.Others)
            {
                if (o == null || o.aboard != key || o.body == null) continue; string kind = null, mast = null; if (o.aboardSpot < 0) foreach (var h in _hands) if (h.who == o.playerName) { kind = h.kind; mast = h.mast; } Toil(o.body, o.aboardSpot, kind, mast, false);
            }
        }
        void Toil(AvatarBody b, int spot, string job, string mast, bool mine)
        {
            if (b == null || !b.CanWork) return; var here = b.transform.position;
            if (spot >= 0)
            {
                if (spot < spots.Count && spots[spot].helm) { AtWheel(b, Quaternion.Euler(0, spots[spot].yaw, 0) * Vector3.forward); return; }
                var g = GunAt(spot); if (g != null) { bool works = g.stage < 3 && (!mine || _held && !_fresh); AtGun(b, g, works, mine ? g.work : -1f); return; }
                foreach (var p in _pumps) if (p.spot == spot) { AtPump(b, p.node, p.p.yaw); return; } return;
            }
            if (mine && PatchShip == this && PatchHole != null) { var p = HoleIn(PatchHole); AtHole(b, p, false); return; }
            if (job == null) return; if (job == "capstan") { Winch(b); return; } if (job != "halyard" && job != "brace") return;
            ShipPlan.Place at = null; float bd = 2.4f * 2.4f; var l = transform.InverseTransformPoint(here); foreach (var p in plan.places) if (p.kind == job && (string.IsNullOrEmpty(mast) || p.mast == mast)) { float d = (p.At - l).sqrMagnitude; if (d < bd) { bd = d; at = p; } } if (at == null) return;
            var r = MastOf(at); AtRope(b, job, transform.TransformPoint(at.At + Quaternion.Euler(0, at.yaw, 0) * Vector3.forward * 0.42f), job == "halyard" ? Mathf.Abs(r.set - r.want) < 0.02f : Mathf.Abs(Mathf.DeltaAngle(r.brace, r.braceWant)) < 1f && !_hauled.HasValue);
        }

        // ---- each of them, for whoever does it
        internal void AtRope(AvatarBody b, string job, Vector3 rope, bool idle)
        {
            // (at an arm's length before them, whichever side of the rope they stand on)
            var o = b.transform.position; var to = rope - o; to.y = 0; var f = b.Stands * Vector3.forward; if (to.sqrMagnitude < 0.02f || Vector3.Dot(to.normalized, f) < 0.3f) return; to = to.normalized * Mathf.Min(to.magnitude, 0.37f * b.Grown); bool up = job == "halyard";
            b.Haul(o + to + Vector3.up * ((up ? 1.3f : 1.12f) * b.Grown), up ? (Vector3.up + f * 0.06f).normalized : (f + Vector3.up * 0.22f).normalized, idle);
        }
        internal void AtWheel(AvatarBody b, Vector3 ahead)
        {
            ShipPlan.Place p = null; foreach (var q in plan.places) if (q.kind == "wheel") { p = q; break; } float z = p != null && p.size > 0.1f ? p.size : 1f; var away = transform.TransformDirection(ahead); Vector3 mid;
            if (_wheelPart != null) mid = _wheelPart.t.position; else if (p != null) mid = transform.TransformPoint(new Vector3(p.At.x, transform.InverseTransformPoint(b.transform.position).y + 1.12f * z, p.At.z)); else mid = b.transform.position + away * 0.45f + Vector3.up * 1.1f;
            var d = mid - b.transform.position; float up = d.y; d.y = 0; if (d.magnitude > 1.5f * b.Grown || up < 0.3f || up > 2.2f) return; b.Steer(mid - away * 0.07f, -away, 0.44f * z, -_wheelAt);
        }
        internal void AtGun(AvatarBody b, Gun g, bool works, float part)
        {
            var f = transform.TransformDirection(Quaternion.Euler(0, g.c.yaw + g.yaw, 0) * Vector3.forward); var pivot = transform.TransformPoint(ShipPlan.V(g.c.at) + Vector3.up * PivotUp * GunScale) - f * (Slide * GunScale * (1f - g.run)); var o = b.transform.position; var to = o - pivot; to.y = 0; var side = Vector3.ProjectOnPlane(to, f).normalized; var beside = o + b.Stands * new Vector3(0.24f, 0f, 0.22f) * b.Grown;
            if (Vector3.Dot(to, f) < -0.7f)
            {
                // behind her: what is done is done over her breech
                var breech = pivot - f * (0.42f * GunScale) + Vector3.up * (0.14f * GunScale); var back = (o - breech); back.y = 0; float far = back.magnitude; back = far > 0.01f ? back / far : -f; if (far > 0.72f * b.Grown) breech += back * (far - 0.72f * b.Grown); if (!works) { b.Tend(breech, back); return; } b.Serve(g.stage, breech + Vector3.up * 0.06f, back, beside, ShipGuns_Takes(g)); return;
            }
            // at her mouth, from the side: the rammer comes in from the front
            var mouth = pivot + f * (g.K.mouth * GunScale); var way = (f + side * 0.45f).normalized; var gap = mouth - o; gap.y = 0; float l = gap.magnitude; if (l > 0.85f * b.Grown) mouth -= gap * ((l - 0.85f * b.Grown) / l); if (works) b.Serve(g.stage, mouth, way, beside, ShipGuns_Takes(g)); else b.Tend(mouth - f * 0.3f, side);
        }
        static float ShipGuns_Takes(Gun g) => StageTakes[Mathf.Clamp(g.stage, 0, 2)] * g.K.load;
        internal void AtPump(AvatarBody b, Transform node, float yaw)
        {
            if (node == null) return; var m = node.TransformPoint(new Vector3(0, -0.18f, 0.72f)); var x = transform.TransformDirection(Quaternion.Euler(0, yaw + 90, 0) * Vector3.forward) * 0.1f; if ((m - b.transform.position).sqrMagnitude > 3f) return; if (Vector3.Dot(x, b.Stands * Vector3.right) < 0) x = -x; b.Pump(m - x, m + x);
        }
        internal void AtHole(AvatarBody b, Vector3 hole, bool kneels)
        {
            var p = transform.TransformPoint(hole); var o = b.transform.position; var back = o - p; back.y = 0; float far = back.magnitude; back = far > 0.05f ? back / far : -(b.Stands * Vector3.forward); if (far > 0.68f * b.Grown) p += back * (far - 0.68f * b.Grown); p.y = Mathf.Clamp(p.y, o.y + (kneels ? 0.25f : 0.5f) * b.Grown, o.y + 1.4f * b.Grown); b.Hammer(p, back, kneels);
        }
        internal void Winch(AvatarBody b) { var f = b.Stands; var m = b.transform.position + f * new Vector3(0, 0.98f, 0.42f) * b.Grown; var x = f * Vector3.right * (0.21f * b.Grown); b.Bar(m - x, m + x); }
    }
}

namespace Together.Ships
{
    /// <summary>Once everybody aboard is where they are this frame, and before their bodies are posed.</summary>
    [DefaultExecutionOrder(-30)]
    public sealed class ShipToil : MonoBehaviour
    {
        static ShipToil _one; public static void Ensure() { if (_one != null) return; _one = new GameObject("Ship toil").AddComponent<ShipToil>(); DontDestroyOnLoad(_one.gameObject); }
        void LateUpdate() { using var tookHere = Hitches.Took("ship crews"); for (int i = 0; i < Ship.All.Count; i++) if (Ship.All[i] != null) Ship.All[i].Toils(); }
    }
}
