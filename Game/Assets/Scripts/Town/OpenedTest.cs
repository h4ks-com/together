using System.Collections;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using Together.World;
using UnityEngine;

namespace Together.Town
{
    /// <summary>-tg-openedtest: a town building opened up, as the map's "Open it up" does. Its rooms (one a storey, filling
    /// it), its front's windows and doors as the plan's, real glass where the front has glass, no ground through its
    /// floor, in by its door on foot, the door locked, given to a friend (all of it) through Property as the phone does,
    /// its plan's frame there and back, kept in the island's save, and closed again (rooms, ground and all back as they
    /// were). Silent, nothing saved.</summary>
    public class OpenedTest : MonoBehaviour
    {
        public static string Role() => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-openedtest") >= 0 ? "on" : null;
        int _bad; void Say(bool ok, string what) { if (!ok) _bad++; Debug.Log("[OpenedTest] " + (ok ? "ok: " : "WRONG: ") + what); }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; float t0 = Time.realtimeSinceStartup;
            while ((!Town.Ready || Media.Radio.LocalPlayer() == null) && Time.realtimeSinceStartup - t0 < 180 || Time.realtimeSinceStartup - t0 < 14) yield return null;
            if (!Town.Ready) { Debug.Log("[OpenedTest] done: 1 wrong (the island never stood)"); yield break; }
            var t = Town.One; var me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true; me.GetComponent<CharacterController>().enabled = true; me.aiDriven = true;
            foreach (var style in new[] { TownPlan.Style.old, TownPlan.Style.tall })
            {
                var pick = t.Plan.buildings.Where(x => x.style == style && !x.Open && x.floors >= 3 && x.floors <= 7 && Opened.Shells(x, t.Hidden(x)) != null).OrderBy(x => (x.Centre - PlanDoc.Plan(me.transform.position)).magnitude).FirstOrDefault();
                if (pick == null) { Say(false, $"no {style} building to open"); continue; }
                yield return One(t, me, pick);
            }
            Debug.Log($"[OpenedTest] done: {_bad} wrong");
        }

        IEnumerator One(Town t, FirstPersonController me, TownPlan.Building pick)
        {
            string id = pick.id; var front = pick.Centre + pick.Out * (pick.D / 2 + 2.5f);
            me.Warp(PlanDoc.World(front.x, front.y, t.Land.At(front) + 0.3f)); yield return new WaitForSeconds(3f);
            var before = TownEdits.ToJson(TownEdits.Now);
            float groundWas = Ground.Height(pick.Centre);
            // ---- open it, as the map does
            var b = pick.Copy(); b.name = Opened.NameFor(b, t.Plan); b.inside = Opened.Shells(b, t.Hidden(b));
            Say(b.inside != null && b.inside.Count == 1, $"{pick.style} building {id} ({pick.floors} stories, {pick.W:0} x {pick.D:0} m{(pick.shop ? ", a store" : "")}): a shell to open, named \"{b.name}\"");
            Say(TownEdits.Commit(TownEdits.With(id, b)), "opened");
            yield return new WaitForSeconds(4f);
            var made = t.OpenedOf(id); var nb = t.Building(id);
            Say(made != null && made.root != null, "its inside stands");
            if (made == null) yield break;
            var d = Opened.SiteDoc("town:" + id);
            var rooms = HousePlan.RoomsOf("town:" + id);
            Say(d != null && d.storeys.Count == pick.floors && rooms.Count >= pick.floors, $"{d?.storeys.Count} stories for {pick.floors} floors, {rooms.Count} rooms known by name ({string.Join(", ", rooms.Take(4).Select(r => r.FullName))})");
            // its front's windows and doors as the plan's
            var hid = t.Hidden(nb); string pid = "city_" + nb.style + "_" + TownKit.PieceId(nb, 0, 0, 0); var part = TownKit.Get(pid);
            Debug.Log($"[OpenedTest]   hidden by neighbors: {string.Join(", ", (hid ?? new float[0]).Select(h => h.ToString("0.0")))}; front piece {pid}: {(part == null ? "NOT READ" : $"{part.v.Length} points, slots {string.Join(" ", part.s.GroupBy(x => x).Select(g => g.Key + " " + g.Count()))}, depth of glass {(part.s.Select((x, i) => (x, i)).Where(q => q.x == TownKit.Slot.Glass).Select(q => -part.v[q.i].z).DefaultIfEmpty(0).Min()):0.000} to {(part.s.Select((x, i) => (x, i)).Where(q => q.x == TownKit.Slot.Glass).Select(q => -part.v[q.i].z).DefaultIfEmpty(0).Max()):0.000}")}");
            var gaps = Opened.Gaps(nb, hid); var fac = d.openings.Where(o => o.facade).ToList();
            int gw = gaps.Count(g => !g.door), gd = gaps.Count(g => g.door), pw = fac.Count(o => o.kind == "window"), pd = fac.Count(o => o.kind != "window");
            Say(gw > 0 && gd > 0 && pd >= 1 && Mathf.Abs(gw - pw) <= gw / 10 + 1, $"the front has {gw} windows and {gd} doors; the plan {pw} windows and {pd} doors");
            int glass = made.root.GetComponentsInChildren<MeshRenderer>(true).Count(r => r.sharedMaterial != null && r.sharedMaterial == HouseBuilder.GlassMaterial);
            Debug.Log($"[OpenedTest]   {glass} pieces drawn in the house's glass");
            // no ground through its floor
            var g0 = d.storeys[0]; int through = 0, n = 0;
            var land = Opened.SiteLand("town:" + id).Value;
            for (float x = land.x0 + 0.4f; x < land.x1 - 0.3f; x += 0.9f)
                for (float y = land.y0 + 0.4f; y < land.y1 - 0.3f; y += 0.9f)
                {
                    var w = d.ToWorld(x, y, g0.z + 1.2f); n++;
                    var hits = Physics.RaycastAll(w, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore).Where(h => h.collider.GetComponentInParent<FirstPersonController>() == null).OrderBy(h => h.distance).ToList();
                    if (hits.Count > 0 && Ground.Is(hits[0].collider)) through++;
                }
            Say(n > 4 && through == 0, $"its ground floor: {n} places, the ground first under {through} (the ground was {groundWas:0.00} at its middle, now {Ground.Height(pick.Centre):0.00}, NaN: holed)");
            // the frame there and back
            var p = d.ToPlan(d.ToWorld(land.x0 + 1.3f, land.y0 + 0.7f, 2.2f)); float off = (p - new Vector2(land.x0 + 1.3f, land.y0 + 0.7f)).magnitude;
            var room0 = rooms.FirstOrDefault(r => r.storey == g0.id); var mid = room0 != null ? room0.Point(0.5f, room0.local.min.y + 1f, 0.5f) : Vector3.zero;
            Say(off < 0.001f && room0 != null && HousePlan.At(mid) == room0, $"its plan's frame: there and back {off * 1000:0.000} mm; the middle of {room0?.FullName} is in it");
            // in by its door, on foot
            var doors = made.root.GetComponentsInChildren<Door>(true).Where(x => x.WalkThrough && Mathf.Abs(x.Doorway.y - (made.root.transform.position.y + g0.z + 1f)) < 1.6f).ToList();
            var outer = doors.OrderBy(x => { var o = (Vector3)PlanDoc.World(pick.Out.x, pick.Out.y, 0) - PlanDoc.World(0, 0, 0); return Vector3.Dot(x.Doorway - PlanDoc.World(pick.Centre.x, pick.Centre.y, 0), o); }).LastOrDefault();
            if (outer == null) Say(false, "no front door to go in by");
            else
            {
                var nrm = Vector3.Cross(Vector3.up, outer.Along).normalized; var c3 = PlanDoc.World(pick.Centre.x, pick.Centre.y, 0); c3.y = outer.Doorway.y; if (Vector3.Dot(outer.Doorway - c3, nrm) < 0) nrm = -nrm;      // (outwards)
                var start = outer.Doorway + nrm * 2.2f; Physics.Raycast(start + Vector3.up * 2, Vector3.down, out var sh, 6f, ~0, QueryTriggerInteraction.Ignore);
                me.Warp(sh.point + Vector3.up * 0.05f); yield return new WaitForSeconds(0.6f);
                var yaw = Quaternion.LookRotation(-nrm).eulerAngles.y; bool inside = false;
                for (float s = 0; s < 7f && !inside; s += Time.deltaTime) { me.SetLook(yaw, 0); me.aiMove = new Vector3(0, 0, 1.4f); yield return null; var r = HousePlan.At(me.transform.position); inside = r != null && r.house == "town:" + id && Vector3.Dot(me.transform.position - outer.Doorway, -nrm) > 0.8f; }
                me.aiMove = Vector3.zero;
                Say(inside, $"walked in by its door ({HousePlan.NameAt(me.transform.position)}), the door {(outer.State != 0 ? "opened" : "shut")}");
                yield return new WaitForSeconds(2.5f);
                // locked: it stays shut on anyone walking at it
                me.Warp(sh.point + Vector3.up * 0.05f); yield return new WaitForSeconds(2.5f);
                var net = NetGame.Instance; if (outer.State != 0) { outer.Set(0); yield return new WaitForSeconds(0.8f); }
                if (net != null) net.RequestLock(outer); yield return new WaitForSeconds(0.5f);
                bool shut = true; for (float s = 0; s < 3f; s += Time.deltaTime) { me.SetLook(yaw, 0); me.aiMove = new Vector3(0, 0, 1.4f); yield return null; if (outer.State != 0) shut = false; }
                me.aiMove = Vector3.zero;
                Say(outer.locked && shut, $"locked ({outer.locked}), it stayed shut on someone walking into it");
                if (net != null && outer.locked) net.RequestLock(outer);
            }
            // given to a friend from the phone
            var places = Property.Places(); var whole = places.FirstOrDefault(x => x.id == "town:" + id);
            Say(whole.id != null && places.Count(x => x.group == whole.group) >= 1 + pick.floors, $"the phone's list has \"{whole.name}\" under \"{whole.group}\", with {places.Count(x => x.group == whole.group) - 1} rooms");
            Say(Property.Set("friend-print", "Friend", "town:" + id, true) == null && room0 != null && Property.Owns("friend-print", mid), "given to Friend: they own its rooms");
            Say(Property.DeliveryDoor("friend-print", out var dd, out _) && (new Vector2(dd.x, dd.z) - new Vector2(PlanDoc.World(front.x, front.y, 0).x, PlanDoc.World(front.x, front.y, 0).z)).magnitude < 3f, $"the Home store delivers to its front step ({dd})");
            Property.Set("friend-print", "Friend", "town:" + id, false);
            Say(!Property.Owns("friend-print", mid), "and taken back");
            // kept in the island's save
            var again = TownEdits.FromJson(TownEdits.ToJson(TownEdits.Now)); var kept = again.things.TryGetValue(id, out var e) ? e.b : null;
            Say(kept != null && kept.Open && kept.inside[0] == t.Building(id).inside[0] && kept.name == b.name, "kept in the island's save, rooms and name");
            // closed again
            var shut2 = t.Building(id).Copy(); shut2.inside = null;
            TownEdits.Commit(TownEdits.With(id, shut2)); yield return new WaitForSeconds(3f);
            Say(t.OpenedOf(id) == null && HousePlan.RoomsOf("town:" + id).Count == 0 && Mathf.Abs(Ground.Height(pick.Centre) - groundWas) < 0.01f || float.IsNaN(groundWas), $"closed again: no inside, no rooms, the ground back ({Ground.Height(pick.Centre):0.00})");
            TownEdits.Commit(TownEdits.FromJson(before)); yield return new WaitForSeconds(2f);
        }
    }
}
