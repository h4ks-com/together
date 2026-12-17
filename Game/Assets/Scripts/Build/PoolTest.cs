using System.Collections;
using System.Linq;
using Together.Player;
using Together.World;
using UnityEngine;

namespace Together.Build
{
    /// <summary>-tg-pooltest: pools, silent and unsaved. Each ready-made one is dug in the garden, looked through (is the
    /// ground gone, is the bottom where it should be), and filled in again; then one is waded into, swum, dived, climbed
    /// out of and jumped into, and the swimming body is measured.</summary>
    public class PoolTest : MonoBehaviour
    {
        int _bad;
        void Say(bool ok, string what) { if (!ok) _bad++; Debug.Log("[PoolTest] " + (ok ? "ok: " : "WRONG: ") + what); }

        static float Down(Vector3 from, float far = 8f)
        {
            float y = float.MinValue;
            foreach (var h in Physics.RaycastAll(from, Vector3.down, far, ~0, QueryTriggerInteraction.Ignore))
                if (h.collider.GetComponentInParent<CharacterController>() == null && h.point.y > y) y = h.point.y;
            return y;
        }

        static bool FindSpot(PoolSpec s, out Vector3 at, out float rim, out string last)
        {
            at = default; rim = 0; last = "";
            var h = StreetDoc.Home;
            for (float x = h.x0 + 3; x < h.x1 - 3; x += 1f)
                for (float y = h.y0 + 3; y < h.y1 - 3; y += 1f)
                {
                    var w = PlanDoc.World(x, y, 0);
                    var no = PoolDigger.Problem(s, w, 0, null, out rim);
                    if (no != null) { last = no; continue; }
                    if (PoolDigger.InTheWay(s, w, 0, rim).Count > 0) { last = "things"; continue; }
                    at = new Vector3(w.x, rim, w.z);
                    return true;
                }
            return false;
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            yield return new WaitForSeconds(9f);
            var me = Media.Radio.LocalPlayer(); var net = Net.NetGame.Instance;
            Net.NetGame.AutoWalkPaused = true;
            var cc = me.GetComponent<CharacterController>(); cc.enabled = true;
            me.aiDriven = true; me.gameObject.AddComponent<Bumps>();
            yield return null;

            string key = HouseLayout.NewKey(); Vector3 at = default; float rim = 0; PoolSpec s = null;
            foreach (var r in PoolSpec.Ready)
            {
                s = r.spec;
                var back = PoolSpec.Read(s.Id);
                Say(back != null && back.Id == s.Id && back.points.Count == s.points.Count, $"{r.name}: its design reads back the same ({s.Id.Length} letters)");
                if (!FindSpot(s, out at, out rim, out var why)) { Say(false, $"{r.name}: nowhere to dig it ({why})"); continue; }
                float lawn = Down(at + Vector3.up * 2); int others = Pool.All.Count;      // (the city has pools of its own)
                HouseLayout.Do(new HouseLayout.State { key = key, id = s.Id, present = true, pos = new Vector3(at.x, rim, at.z) });
                yield return null; yield return new WaitForFixedUpdate();
                int holes = 0, wrong = 0; float worst = 0;
                var rnd = new System.Random(4);
                float x0 = s.Outline.Min(p => p.x), x1 = s.Outline.Max(p => p.x), y0 = s.Outline.Min(p => p.y), y1 = s.Outline.Max(p => p.y);
                var plain = s.Copy(); bool steps = s.steps;
                for (int i = 0; i < 160; i++)
                {
                    var p = new Vector2(Mathf.Lerp(x0, x1, (float)rnd.NextDouble()), Mathf.Lerp(y0, y1, (float)rnd.NextDouble()));
                    if (!s.Inside(p)) continue;
                    if (s.Outline.Select((q, k) => Near(q, s.Outline[(k + 1) % s.Outline.Count], p)).Min() < 0.08f) continue;
                    holes++;
                    float y = Down(new Vector3(at.x + p.x, rim + 1.5f, at.z + p.y)), want = rim - s.Depth(p), off = Mathf.Abs(y - want);
                    if (steps && s.T(p) < 0.35f && y > want && y < rim - 0.1f) off = 0;
                    worst = Mathf.Max(worst, off); if (off > 0.03f) wrong++;
                }
                Say(wrong == 0 && holes > 30, $"{r.name}: dug at {at}, {PoolDigger.LastDig}; the bottom is where it should be at {holes - wrong} of {holes} spots (worst {worst:0.00} m)");
                // no gap round the edge: walk the ring just outside
                int gaps = 0; float w = PoolBuilder.EdgeWidth(s);
                foreach (float o in new[] { 0.02f, w * 0.5f, w + 0.03f, w + 0.15f })
                    foreach (var p in PoolSpec.Grow(s.Outline, o)) { float y = Down(new Vector3(at.x + p.x, rim + 1.5f, at.z + p.y)); if (y < rim - 0.35f) gaps++; }
                Say(gaps == 0, $"{r.name}: no gap between the edge and the ground ({gaps})");
                HouseLayout.Undo();
                yield return null; yield return new WaitForFixedUpdate();
                float after = Down(at + Vector3.up * 2);
                Say(Mathf.Abs(after - lawn) < 0.005f && Pool.All.Count == others, $"{r.name}: undone, the ground is whole again ({lawn:0.000} then {after:0.000}), {others} other pools then {Pool.All.Count}: {string.Join(", ", Pool.All.Select(p => p.name + " " + p.GetComponent<Placed>()?.key + " " + p.transform.position))}");
            }

            var mind = me.GetComponent<AI.AiAgent>() ?? FindFirstObjectByType<AI.AiAgent>();
            if (mind != null) { yield return Companion(mind, me, key); yield break; }
            // swimming, in the family pool made deeper
            s = PoolSpec.Ready[0].spec; s.deep = 2.6f; s = s.Copy();
            // (with room to walk round it: the garden's hedge is solid)
            var room = s.Copy(); for (int i = 0; i < room.points.Count; i++) room.points[i] = new Vector2(room.points[i].x * 1.45f, room.points[i].y * 1.5f);
            if (FindSpot(room.Copy(), out at, out rim, out _))
            {
                HouseLayout.Do(new HouseLayout.State { key = key, id = s.Id, present = true, pos = new Vector3(at.x, rim, at.z) });
                yield return null; yield return new WaitForFixedUpdate();
                var pool = Pool.All.First(p => p.GetComponent<Placed>()?.key == key);
                float surface = rim + s.Level;
                Vector3 W(float t) => pool.World(s.Along * s.Reach(t));
                var dir = (W(1) - W(0)).normalized; float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                Debug.Log($"[PoolTest] along {s.Along} and {pool.spec.Along}, from {W(0)} to {W(1)}, facing {yaw:0}");
                // walk in down the steps
                me.Warp(W(0) - dir * 0.9f + Vector3.up * 0.12f); me.SetLook(yaw, 0);
                float t0 = Time.time, swimAt = -1; me.aiMove = new Vector3(0, 0, 2f);
                while (Time.time - t0 < 9f) { if (me.Swimming && swimAt < 0) swimAt = pool.spec.T(pool.Local(me.transform.position)); if (pool.spec.T(pool.Local(me.transform.position)) > 0.85f) break; yield return null; }
                Say(swimAt > 0.05f && me.Swimming, $"walked in at the shallow end and was swimming {swimAt:0.00} of the way along, after {Time.time - t0:0.0} s at {pool.spec.T(pool.Local(me.transform.position)):0.00}");
                me.aiMove = Vector3.zero;
                yield return new WaitForSeconds(2.5f);
                float eyes = me.transform.position.y + me.eyeHeight - surface;
                Debug.Log($"[PoolTest] touching: {string.Join(", ", Physics.OverlapSphere(me.transform.position + Vector3.up * (me.eyeHeight - 0.3f), 0.6f, ~0, QueryTriggerInteraction.Ignore).Select(c => c.name))}; swimming {me.Swimming}, at {pool.spec.T(pool.Local(me.transform.position)):0.00}, feet {me.transform.position.y - surface:0.00}");
                Say(me.Swimming && eyes > 0.05f && eyes < 0.22f, $"floats with the eyes {eyes * 100:0} cm over the water");
                var b = net.MyBody;
                if (b != null && b.Animator != null)
                {
                    var head = b.Animator.GetBoneTransform(HumanBodyBones.Head); var hips = b.Animator.GetBoneTransform(HumanBodyBones.Hips); var foot = b.Animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                    Debug.Log($"[PoolTest] treading water: head {head.position.y - surface:0.00}, hips {hips.position.y - surface:0.00}, foot {foot.position.y - surface:0.00} m from the surface; weight {b.SwimWeight:0.0}");
                    Say(b.SwimWeight > 0.9f && head.position.y > surface - 0.05f && hips.position.y < surface - 0.2f, "treading water: the head is out and the hips are under");
                    me.SetLook(yaw + 180, 0); me.aiMove = new Vector3(0, 0, 2.4f);
                    yield return new WaitForSeconds(1.5f);
                    yield return new WaitForEndOfFrame();
                    float lie = Mathf.Asin(Mathf.Clamp((head.position - hips.position).normalized.y, -1, 1)) * Mathf.Rad2Deg;
                    Say(Vector3.Dot((head.position - hips.position).normalized, -dir) > 0.6f, $"swimming at {me.SwimSpeed:0.0} m/s: the body lies {lie:0} degrees from level, head first ({Vector3.Dot((head.position - hips.position).normalized, -dir):0.00}), foot {foot.position.y - surface:0.00}");
                }
                // dive
                me.Warp(W(0.8f) + Vector3.down * 0.6f); me.SetLook(yaw + 180, 55); me.aiDive = true; me.aiRise = -1; me.aiMove = Vector3.zero;
                float low = 9;
                for (t0 = Time.time; Time.time - t0 < 2.5f;) { low = Mathf.Min(low, me.transform.position.y + me.eyeHeight - surface); yield return null; }
                Say(low < -1f, $"dived until the eyes were {-low:0.0} m down");
                Say(me.transform.position.y + me.eyeHeight > rim - 2.6f, "stayed above the bottom");
                me.aiDive = false; me.aiRise = 0;
                for (t0 = Time.time; Time.time - t0 < 9f && me.transform.position.y + me.eyeHeight < surface;) yield return null;
                Say(me.transform.position.y + me.eyeHeight > surface, $"came up again in {Time.time - t0:0.0} s");
                // out over the deep end
                me.SetLook(yaw, 0); me.aiMove = new Vector3(0, 0, 2.4f);
                for (t0 = Time.time; Time.time - t0 < 8f;) { if (!me.Swimming && !me.ClimbingOut && me.transform.position.y > rim - 0.05f) break; yield return null; }
                Say(!me.Swimming && me.transform.position.y > rim - 0.05f, $"climbed out at the deep end in {Time.time - t0:0.0} s, standing at {me.transform.position.y - rim:0.00} m from the edge's height");
                me.aiMove = Vector3.zero; yield return new WaitForSeconds(0.5f);
                // and a jump in
                me.Warp(W(1) + dir * 0.6f + Vector3.up * 0.1f); me.SetLook(yaw + 180, 0); yield return new WaitForSeconds(0.3f);
                me.aiMove = new Vector3(0, 0, 3.6f); yield return new WaitForSeconds(0.1f); me.JumpNow(0.12f);
                bool went = false; low = 9;
                for (t0 = Time.time; Time.time - t0 < 3f;) { went |= me.Swimming; low = Mathf.Min(low, me.transform.position.y + me.eyeHeight - surface); if (me.Swimming) me.aiMove = Vector3.zero; yield return null; }
                Say(went && !me.Down, $"jumped in: the eyes went {-low:0.00} m under, and it was no fall");
                // out at the shallow end, on foot
                me.SetLook(yaw + 180, 0); me.aiMove = new Vector3(0, 0, 2.2f);
                for (t0 = Time.time; Time.time - t0 < 12f;) { if (!me.Swimming && !me.ClimbingOut && me.transform.position.y > rim - 0.05f) break; yield return null; }
                Say(!me.Swimming && me.transform.position.y > rim - 0.05f, $"out at the shallow end after {Time.time - t0:0.0} s: {pool.spec.T(pool.Local(me.transform.position)):0.00} along, {me.transform.position.y - rim:0.00} m from the edge's height, {(me.Swimming ? "swimming" : "on foot")}, step {cc.stepOffset:0.00}");
                me.aiMove = Vector3.zero;
                // made over while it stands
                var other = s.Copy(); other.deep = 1.6f; other.tiles = "penny@mint";
                HouseLayout.Do(new HouseLayout.State { key = key, id = other.Id, present = true, pos = new Vector3(at.x, rim, at.z) });
                yield return null; yield return new WaitForFixedUpdate();
                float d = rim - Down(W(0.9f) + Vector3.up * 1.5f);
                Say(Pool.All.Count(p => p.GetComponent<Placed>()?.key == key) == 1 && Mathf.Abs(d - 1.6f) < 0.03f, $"made over: 1.6 m deep now ({d:0.00})");
            }
            else Say(false, "nowhere to swim");
            // the slide, and a ring afloat
            s = PoolSpec.Ready[0].spec; s = s.Copy();
            HouseLayout.Do(new HouseLayout.State { key = key, id = s.Id, present = true, pos = new Vector3(at.x, rim, at.z) });
            string ring = HouseLayout.NewKey(), slide = HouseLayout.NewKey();
            HouseLayout.Do(new HouseLayout.State { key = ring, id = "pool_ring", present = true, pos = new Vector3(at.x + 1, rim - 0.9f, at.z) });
            HouseLayout.Do(new HouseLayout.State { key = slide, id = "pool_slide", present = true, pos = new Vector3(at.x, rim + 0.04f, at.z - 2.6f), rot = Quaternion.Euler(0, 0, 0) });
            yield return new WaitForSeconds(1f);
            if (Placed.All.TryGetValue(ring, out var rp)) Say(Mathf.Abs(rp.transform.position.y - (rim + s.Level)) < 0.08f, $"the ring floats ({rp.transform.position.y - rim - s.Level:0.00} m from the surface)");
            else Say(false, "no ring");
            if (Placed.All.TryGetValue(slide, out var sp) && sp.GetComponent<PoolSlide>() != null)
            {
                var b0 = sp.Bounds; Debug.Log($"[PoolTest] the slide stands {b0.min} to {b0.max}");
                me.Warp(new Vector3(at.x + 1.2f, rim + 0.1f, at.z - 3.6f)); yield return null;
                sp.GetComponent<PoolSlide>().Use(me);
                float t1 = Time.time, high = 0; bool sat = false, inIt = false;
                while (Time.time - t1 < 7f && !inIt) { high = Mathf.Max(high, me.transform.position.y - rim); sat |= me.Sliding; inIt = me.Swimming || (Time.time - t1 > 2f && Water.At(me.transform.position, out _, out _)); yield return null; }
                Say(sat && inIt && high > 1.7f, $"down the slide: up to {high:0.0} m, sat, and in the water after {Time.time - t1:0.0} s at {me.transform.position - at}");
                foreach (var h in new[] { 0.1f, -1.0f, -2.2f, -3.0f }) { float y = Down(sp.transform.TransformPoint(new Vector3(0, 2.6f, -h)), 3f); Debug.Log($"[PoolTest] the chute {-h:0.0} m along is at {y - rim - 0.04f:0.00}"); }
            }
            else Say(false, "no slide");
            me.aiMove = Vector3.zero;
            HouseLayout.Undo(); HouseLayout.Undo();
            yield return null;
            // the builder's own page
            var build = FindFirstObjectByType<BuildMode>();
            if (build != null) Say(build.TestPools(out string told), "the Pools page: " + told);
            var bumps = me.GetComponent<Bumps>();
            Say(bumps.ground == 0, $"ran into nothing in the water but the pool itself ({bumps.ground})");
            Debug.Log(_bad == 0 ? "[PoolTest] done: everything as it should be" : $"[PoolTest] done: {_bad} wrong");
        }

        IEnumerator Companion(AI.AiAgent mind, FirstPersonController me, string key)
        {
            var s = PoolSpec.Ready[0].spec; s.deep = 2.4f; s = s.Copy();
            var room = s.Copy(); for (int i = 0; i < room.points.Count; i++) room.points[i] = new Vector2(room.points[i].x * 1.45f, room.points[i].y * 1.5f);
            if (!FindSpot(room.Copy(), out var at, out float rim, out _)) { Say(false, "nowhere for the companion to swim"); yield break; }
            HouseLayout.Do(new HouseLayout.State { key = key, id = s.Id, present = true, pos = new Vector3(at.x, rim, at.z) });
            yield return new WaitForSeconds(14f);      // (its map of where it can walk is drawn again)
            me.Warp(at + new Vector3(1.5f, 0.1f, 3f));      // (from the garden: the way out of the built house is another test's business)
            foreach (var (name, how) in new[] { ("swim", "get in"), ("swim", "lengths"), ("swim", "dive"), ("get_out_of_water", ""), ("swim", "jump in"), ("get_out_of_water", "") })
            {
                var t = mind.SwimForTest(name, how); float t0 = Time.time, low = 9, far = 0; var was = me.transform.position;
                while (!t.IsCompleted && Time.time - t0 < 90f) { low = Mathf.Min(low, me.transform.position.y + me.eyeHeight - rim); far = Mathf.Max(far, (me.transform.position - was).magnitude); yield return null; }
                string told = t.IsCompleted ? (t.IsFaulted ? t.Exception.InnerException?.Message : t.Result) : "never finished";
                bool wet = Water.At(me.transform.position, out _, out _);
                Say(t.IsCompleted && !t.IsFaulted && wet == (name == "swim") && (how != "dive" || low < -0.9f), $"companion, {name} {how}: {told} ({Time.time - t0:0} s, {far:0.0} m, lowest eyes {low:0.0}) at {me.transform.position - at}, by {string.Join(", ", Physics.OverlapSphere(me.transform.position + Vector3.up * 0.8f, 0.55f, ~0, QueryTriggerInteraction.Ignore).Select(c => c.name))}");
            }
            Debug.Log(_bad == 0 ? "[PoolTest] done: everything as it should be" : $"[PoolTest] done: {_bad} wrong");
        }

        static float Near(Vector2 a, Vector2 b, Vector2 p) { var e = b - a; float k = Mathf.Clamp01(Vector2.Dot(p - a, e) / Mathf.Max(1e-6f, e.sqrMagnitude)); return Vector2.Distance(p, a + e * k); }
    }
}

namespace Together.Build
{
    /// <summary>For the pool test: what the swimmer's controller runs into.</summary>
    public class Bumps : UnityEngine.MonoBehaviour
    {
        public int ground;
        void OnControllerColliderHit(UnityEngine.ControllerColliderHit hit)
        {
            // (under the surface there should be nothing but the pool itself)
            if (UnityEngine.Mathf.Abs(hit.normal.y) < 0.5f && hit.collider.GetComponentInParent<Pool>() == null && World.Water.At(hit.point, out _, out _)) ground++;
        }
    }
}
