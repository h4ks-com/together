using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.Town;
using UnityEngine;
using PlanDoc = Together.Build.PlanDoc;

namespace Together.World
{
    /// <summary>
    /// Is a house big enough for people? Its doors, ceilings and rooms against the least that is comfortable for somebody of 1.9 meters; every
    /// stair walked up and down by a body as broad and as tall as that, which can't jump and can't climb a slope steeper than the game's
    /// people can; and everything that opens near enough to somewhere one can stand.
    /// </summary>
    public partial class InsideTest
    {
        const float LeastDoorW = 0.90f, LeastDoorH = 2.05f, LeastCeiling = 2.55f, LeastWide = 2.3f, LeastRoom = 8f, LeastBathWide = 1.55f, LeastBath = 3.6f, LeastHome = 48f, Tall = 1.85f, Broad = 0.24f;
        static int _stairs, _climbedAll, _opens, _reached, _baths; static float _smallest = 1e9f, _homes, _homesN; static string _smallestAt;

        void Measures(TownPlan.Building b, PlanDoc d, List<string> wrong, ICollection<Vector3> seen)
        {
            foreach (var o in d.openings.Where(o => o.kind == "door" || o.kind == "open")) if (o.w < LeastDoorW || o.zt < LeastDoorH) wrong.Add($"a door of only {o.w:0.00} by {o.zt:0.00}");
            bool round = b.kind == "windmill" || b.kind == "roundbarn"; float all = 0; foreach (var r in d.rooms.Where(r => !r.Outdoor))
            {
                var st = d.StoreyOf(r.storey); float a = r.W * r.D * (r.round > 0 ? 0.785f : 1); all += a; if (!r.Bare && st.h < LeastCeiling && !round) wrong.Add($"{r.name}: a ceiling at {st.h:0.00}");
                // (a bathroom has a measure of its own; a kitchen with no wall between it and the living room is part of that room)
                bool bath = r.name == "Bathroom", part = r.name == "Kitchen" && d.openings.Any(o => o.kind == "open" && o.storey == r.storey && o.w > 1.6f); if (bath) _baths++;
                if (r.kind != "hall" && r.name != "Cloakroom" && !part && (Mathf.Min(r.W, r.D) < (bath ? LeastBathWide : LeastWide) || a < (bath ? LeastBath : LeastRoom))) wrong.Add($"{r.name} is only {r.W:0.0} by {r.D:0.0}");
            }
            if (b.kind is "row" or "gable" or "cottage" or "flintcot" or "tallhouse") { _homes += all; _homesN++; if (!d.rooms.Any(r => r.name == "Bathroom")) wrong.Add("no bathroom"); if (b.kind != "cottage" && !d.rooms.Any(r => r.name == "Kitchen")) wrong.Add("no kitchen"); if (all < _smallest) { _smallest = all; _smallestAt = b.id; } if (all < LeastHome) wrong.Add($"only {all:0} square meters in all"); }
            // up every stair and down again, on foot
            var root = Town.Town.One.OpenedOf(b.id).root; if (d.stairs.Count > 0)
            {
                var go = new GameObject("Somebody tall"); go.SetActive(false); var cc = go.AddComponent<CharacterController>(); cc.height = Tall; cc.radius = Broad; cc.center = Vector3.up * (Tall / 2 + 0.02f); cc.stepOffset = 0.25f; cc.slopeLimit = 45; cc.skinWidth = 0.02f; go.SetActive(true);
                foreach (var door in root.GetComponentsInChildren<Door>(true)) foreach (var c in door.GetComponentsInChildren<Collider>(true)) if (c.enabled && c.gameObject.activeInHierarchy) Physics.IgnoreCollision(cc, c); var me = Media.Radio.LocalPlayer(); foreach (var c in me.GetComponentsInChildren<Collider>()) if (c.enabled) Physics.IgnoreCollision(cc, c);
                foreach (var s in d.stairs)
                {
                    int i = d.IndexOf(s.storey); if (i < 0 || i + 1 >= d.storeys.Count) continue; _stairs++; float z0 = d.storeys[i].z, z1 = d.storeys[i + 1].z, run = s.Steps(z1 - z0) * s.Deep; var v = s.dir switch { 0 => new Vector2(0, 1), 1 => new Vector2(1, 0), 2 => new Vector2(0, -1), _ => new Vector2(-1, 0) }; Vector3 At(float t, float z) => d.ToWorld(s.x + v.x * t, s.y + v.y * t, z); var way = (At(1, 0) - At(0, 0)).normalized;
                    float slope = Mathf.Atan2(z1 - z0, run) * Mathf.Rad2Deg; bool Walk(float from, float zf, Vector3 dir, float far, float zEnd, out string how) { cc.enabled = false; go.transform.position = At(from, zf + 0.06f); cc.enabled = true; Physics.SyncTransforms(); for (int n = 0; n < Mathf.CeilToInt(far / 0.04f) + 40 && Vector3.Dot(go.transform.position - At(from, 0), dir) < far; n++) cc.Move(dir * 0.04f + Vector3.down * 0.05f); var p = go.transform.position; float went = Vector3.Dot(p - At(from, 0), dir); how = $"{went:0.00} of {far:0.00} m along, {p.y - At(0, zf).y:+0.00;-0.00} m up"; return Mathf.Abs(p.y - At(0, zEnd).y) < 0.16f && went > far - 0.35f; }
                    // (somebody stands on what is there: how far the floor goes on past the head of the stair is what they have to turn in)
                    bool up = Walk(-0.55f, z0, way, run + 0.55f + 0.55f, z1, out string h1), down = Walk(run + 0.55f, z1, -way, run + 0.55f + 0.55f, z0, out string h2); if (up && down) _climbedAll++; else wrong.Add($"its stair ({slope:0} degrees, {s.Wide:0.00} wide) can't be walked {(up ? "down: " + h2 : "up: " + h1)}"); if (slope > 40) wrong.Add($"a stair of {slope:0} degrees");
                }
                go.SetActive(false); Destroy(go);
            }
            // what opens can be got at: from somewhere one can stand, an arm's length from its front or its side
            string mine = Town.Town.Fitted + b.id + ":"; foreach (var p in Placed.All.Values.Where(p => p != null && p.key != null && p.key.StartsWith(mine, StringComparison.Ordinal) && p.GetComponentInChildren<Openable>(true) != null)) { _opens++; var bb = p.Bounds; bool near = seen.Any(w => { if (w.y > bb.max.y + 0.3f || w.y < bb.min.y - 1.7f) return false; float dx = Mathf.Max(0, Mathf.Abs(w.x - bb.center.x) - bb.extents.x), dz = Mathf.Max(0, Mathf.Abs(w.z - bb.center.z) - bb.extents.z); return dx * dx + dz * dz < 0.75f * 0.75f; }); if (near) _reached++; else wrong.Add($"nobody gets near the {p.catalogueId}"); }
        }
        // the camera behind one's head: from everywhere one can stand, whichever way one looks, it stays in the room (not out through the slope of the roof); counted as well as it was done before
        static long _views, _through, _throughOld;
        void Cameras(PlanDoc d, List<string> wrong, ICollection<Vector3> seen, Player.FirstPersonController me)
        {
            var inv = d.frame.inverse; var high = seen.Where(w => inv.MultiplyPoint3x4(w).y > 1.5f).ToList(); var low = seen.Where(w => { var l = inv.MultiplyPoint3x4(w); return l.y <= 1.5f && d.RoomAt(d.storeys[0].id, -l.x, -l.z) != null; }).ToList(); var at = new List<Vector3>(); void Some(List<Vector3> from, int n) { for (int i = 0; i < n && from.Count > 0; i++) at.Add(from[(int)((i + 0.5f) / n * from.Count)]); } Some(high, 60); Some(low, 30);
            bool back = Physics.queriesHitBackfaces; int here = 0; string first = null; bool Cut(Vector3 a, Vector3 b, out string by) { by = null; Physics.queriesHitBackfaces = true; bool hit = false; if (Physics.Linecast(a, b, out var h, ~0, QueryTriggerInteraction.Ignore) && !Mine(h.collider)) { hit = true; by = h.collider.name; } Physics.queriesHitBackfaces = false; return hit; }
            foreach (var w in at) for (int k = 0; k < 8; k++) foreach (float pitch in new[] { -12f, 12f, 42f })
            {
                _views++; var c = me.CameraIf(w, k * 45, pitch, out var pivot); var chest = w + Vector3.up * (me.EyeHeightNow * 0.7f); if (Cut(chest, pivot, out var by) || Cut(pivot, c, out by)) { _through++; here++; var l = inv.MultiplyPoint3x4(w); first ??= $"standing at x {-l.x:0.0}, y {-l.z:0.0}, up {l.y:0.0}, looking {k * 45}, {pitch}: through {by}"; if (here <= 6) Debug.Log("[InsideTest] camera " + Where(inv, chest, pivot, c)); }
                var p0 = w + Vector3.up * (me.EyeHeightNow + 0.12f); var dir = -(Quaternion.Euler(pitch, k * 45, 0) * Vector3.forward); float dist = 2.6f; if (Physics.SphereCast(p0, 0.2f, dir, out var hb, dist, ~0, QueryTriggerInteraction.Ignore)) dist = Mathf.Max(0.35f, hb.distance - 0.05f); if (Cut(p0, p0 + dir * dist + Vector3.up * 0.15f, out _)) _throughOld++;
            }
            Physics.queriesHitBackfaces = back; if (here > 0) wrong.Add($"the camera behind one's head goes out in {here} views ({first})");
        }
        // (where a camera went through something: from where to where, what it met there and whether it met its face or its back)
        static string Where(Matrix4x4 inv, Vector3 chest, Vector3 pivot, Vector3 cam)
        {
            string P(Vector3 w) { var l = inv.MultiplyPoint3x4(w); return $"({-l.x:0.00} {-l.z:0.00} {l.y:0.00})"; } string Met(Vector3 a, Vector3 b) { Physics.queriesHitBackfaces = true; bool any = Physics.Linecast(a, b, out var h, ~0, QueryTriggerInteraction.Ignore); Physics.queriesHitBackfaces = false; bool face = Physics.Linecast(a, b, out var h2, ~0, QueryTriggerInteraction.Ignore); if (!any) return "nothing"; float r = 9; foreach (var c in Physics.OverlapSphere(a, 0.2f, ~0, QueryTriggerInteraction.Ignore)) if (c == h.collider) r = 0; return $"{h.collider.name} at {P(h.point)} {(face && (h2.point - h.point).sqrMagnitude < 1e-4f ? "its face" : "its back")}, looks {inv.MultiplyVector(h.normal):0.0}, {(r == 0 ? "in the ball at the start" : "clear at the start")}"; }
            string Ball(Vector3 a, Vector3 way, float far) { Physics.queriesHitBackfaces = true; var hs = Physics.SphereCastAll(a, 0.2f, way, far, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).Take(5).Select(h => $"{h.collider.name} after {h.distance:0.000}{(h.point == Vector3.zero ? " (in it)" : " at " + P(h.point))}"); Physics.queriesHitBackfaces = false; return string.Join(", ", hs); }
            return $"chest {P(chest)} pivot {P(pivot)} camera {P(cam)}: up it meets {Met(chest, pivot)}; back it meets {Met(pivot, cam)}; the ball meets [{Ball(pivot, (cam - pivot).normalized, 2.6f)}] of 2.6, the camera is {Vector3.Distance(pivot, cam):0.000} away";
        }
        void MeasuresDone() { Say(_through == 0, $"{_views} views from behind the head: {_through} go through a wall, a ceiling or a roof (the way it was before: {_throughOld})"); Say(_climbedAll == _stairs, $"{_climbedAll} of {_stairs} stairs walked up and down by somebody {Tall:0.00} m tall who can't jump"); Say(_reached == _opens, $"{_reached} of {_opens} chests, cupboards and the like within reach"); if (_homesN > 0) Debug.Log($"[InsideTest] {_baths} bathrooms; homes: {_homes / _homesN:0} square meters each, the smallest {_smallest:0} ({_smallestAt})"); }
    }
}
