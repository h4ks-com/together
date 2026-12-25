using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Animals;
using Together.Cooking;
using Together.Games;
using Together.Net;
using Together.Player;
using Together.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Build
{
    /// <summary>-tg-pondtest host|guest|alone: ponds. A garden pond dug as the pool tools dig one (its bed shelving in
    /// from the bank, its water, what it is dressed with, the fish that come), changed into a swimming pool and filled
    /// in; the island's own ponds (where they are, that they are water with dry banks and a hole in the ground under
    /// them, their names, their fish, that the phone doesn't count those as kept); a fish caught from one with the rod
    /// and another coming back; a second game sees the host's ponds. Silent; nothing of hers read or saved.</summary>
    public class PondTest : MonoBehaviour
    {
        public static string Role() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-pondtest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        int _bad; string _role; FirstPersonController _me;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[PondTest] {_role} {(ok ? "ok" : "WRONG")}: {s}"); }
        void Aim(Vector3 at) { var d = at - _me.head.position; _me.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg); }
        IEnumerator Until(System.Func<bool> done, float most) { float t = Time.time + most; while (!done() && Time.time < t) yield return null; }
        string Put(string id, Vector3 at) { string key = HouseLayout.NewKey(); NetGame.Instance.SendHandPlace(new HouseLayout.State { key = key, id = id, present = true, pos = at, rot = Quaternion.identity }); return key; }
        static Placed Thing(string key) => key != null && Placed.All.TryGetValue(key, out var p) ? p : null;

        /// <summary>The spot of a pond furthest from its edge (in its own space).</summary>
        static Vector2 Middle(PoolSpec s)
        {
            var o = s.Outline; float x0 = o.Min(p => p.x), x1 = o.Max(p => p.x), y0 = o.Min(p => p.y), y1 = o.Max(p => p.y); Vector2 best = Vector2.zero; float bd = -1;
            for (int i = 0; i <= 30; i++) for (int j = 0; j <= 30; j++) { var q = new Vector2(Mathf.Lerp(x0, x1, i / 30f), Mathf.Lerp(y0, y1, j / 30f)); float d = s.EdgeDistance(q); if (d > bd) { bd = d; best = q; } }
            return best;
        }
        /// <summary>What the earth of a pond is, straight down from over a spot of it (its own space): the height found, against the pond's rim.</summary>
        static float Earth(Pool p, Vector2 l)
        {
            var from = p.World(l, 3f);
            foreach (var h in Physics.RaycastAll(from, Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                if (h.collider.GetComponentInParent<Pool>() == p && h.collider.name.StartsWith("Pond bed")) return h.point.y - p.transform.position.y;
            return float.NaN;
        }
        static string Dressing(Pool p, out int stones, out int plants, out int lilies, out bool placed)
        {
            stones = plants = lilies = 0; placed = true; var root = p.transform.Find("Pond dressing"); if (root == null) return "no dressing";
            var s = p.spec; var notes = new List<string>();
            foreach (Transform t in root)
            {
                var l = new Vector2(t.localPosition.x, t.localPosition.z); float d = s.EdgeDistance(l), y = t.localPosition.y;
                if (t.name.StartsWith("pond_rock")) { stones++; if (d > 0.05f) { placed = false; notes.Add($"{t.name} {d:0.00} m inside the edge"); } }
                else if (t.name == "pond_reeds" || t.name == "pond_iris") { plants++; if (d < 0.1f || y > s.Level) { placed = false; notes.Add($"{t.name} at {d:0.00} m in, foot at {y:0.00}"); } }
                else if (t.name.StartsWith("pond_lily")) { lilies++; if (s.Depth(l) + s.Level < 0.3f || Mathf.Abs(y - s.Level) > 0.012f) { placed = false; notes.Add($"{t.name} over {s.Depth(l) + s.Level:0.00} m of water at {y:0.000}"); } }
            }
            return notes.Count == 0 ? "each where it belongs" : string.Join("; ", notes.Take(4));
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; Fishing.TestQuick = true; FishKeep.TestQuick = true; _role = Role(); yield return new WaitForSeconds(_role == "guest" ? 6f : 10f);
            _me = Media.Radio.LocalPlayer(); var me = _me; var net = NetGame.Instance; NetGame.AutoWalkPaused = true;
            if (Mouse.current == null) InputSystem.AddDevice<Mouse>();
            me.scripted = true; me.SetThirdPerson(false);
            FishKeep.Ensure(); WildPonds.Ensure();
            if (_role == "guest") { yield return Guest(); yield break; }
            if (_role == "host") { float wait = Time.time + 45f; while (net.Others.Count() < 1 && Time.time < wait) yield return null; yield return new WaitForSeconds(2f); }

            // ---- a garden pond dug as the pool tools dig one
            {
                var ready = PoolSpec.Ready.FirstOrDefault(r => r.id == "ready_pond"); var spec = ready.spec;
                Vector3 at = default; float rim = 0; bool found = false; var h = StreetDoc.Home;
                if (spec != null)
                    for (float x = h.x0 + 4; x < h.x1 - 4 && !found; x += 1f)
                        for (float y = h.y0 + 4; y < h.y1 - 4 && !found; y += 1f)
                        {
                            var w = PlanDoc.World(x, y, 0);
                            if (PoolDigger.Problem(spec, w, 0, null, out rim) != null || PoolDigger.InTheWay(spec, w, 0, rim).Count > 0) continue;
                            at = new Vector3(w.x, rim, w.z); found = true;
                        }
                if (!found) Say(false, spec == null ? "the pool tools have no ready-made garden pond" : "nowhere in the yard to dig a pond for the test");
                else
                {
                    string key = HouseLayout.NewKey(); HouseLayout.Do(new HouseLayout.State { key = key, id = spec.Id, present = true, pos = at });
                    yield return new WaitForSeconds(2.5f);
                    var pool = Thing(key) != null ? Thing(key).GetComponent<Pool>() : null;
                    if (pool == null) Say(false, "the garden pond was not made");
                    else
                    {
                        var s = pool.spec; var mid = Middle(s); var o = s.Outline; var e0 = o[0]; var inward = (mid - e0).normalized;
                        // the earth from the bank to the middle, against what it is meant to be
                        float worst = 0; var seen = new List<string>(); bool down = true; float last = 1;
                        foreach (float d in new[] { -0.2f, 0.06f, 0.25f, 0.5f, 0.9f })
                        {
                            var l = e0 + inward * d; float real = s.EdgeDistance(l), y = Earth(pool, l), want = PoolBuilder.PondY(s, real);
                            if (float.IsNaN(y)) { worst = 9; seen.Add($"{d:0.00} m in: no earth"); continue; }
                            worst = Mathf.Max(worst, Mathf.Abs(y - want)); seen.Add($"{d:0.00} m in: {y * 100:0} cm"); if (y > last + 0.005f) down = false; last = y;
                        }
                        float deepest = Earth(pool, mid);
                        Say(worst < 0.05f && down && Mathf.Abs(deepest + s.deep) < 0.06f && s.pond && Mathf.Abs(s.Level + 0.08f) < 0.001f,
                            $"a garden pond dug in the yard ({Mathf.Abs(PoolSpec.Area(o)):0.0} m², {s.Inradius:0.0} m from edge to middle): its earth from the bank in: {string.Join(", ", seen)}, {deepest * 100:0} cm in the middle (never more than {worst * 100:0} cm from its drawing); water {-s.Level * 100:0} cm under the bank");
                        // water, a dry bank, nothing of a swimming pool
                        bool wet = pool.At(pool.World(mid), out float surf, out float bed), dry = !pool.At(pool.World(e0 + inward * 0.04f), out _, out _);
                        var sheet = pool.transform.Find("Water")?.GetComponent<MeshRenderer>();
                        bool plain = pool.transform.Find("Pool floor") == null && pool.transform.Find("Pool edge") == null && pool.transform.Find("Pool steps") == null && pool.GetComponentsInChildren<Light>().Length == 0;
                        string how = Dressing(pool, out int stones, out int plants, out int lilies, out bool placed);
                        Say(wet && dry && surf - bed > 0.6f && sheet != null && sheet.sharedMaterial != null && plain && stones >= 3 && plants >= 2 && lilies >= 1 && placed,
                            $"it is water in the middle ({(surf - bed) * 100:0} cm deep) and dry at the bank; no tiles, edge, steps or lights; dressed with {PoolBuilder.LastDressed} ({stones} stones, {plants} plants, {lilies} lilies found: {how})");
                        // its fish
                        yield return new WaitForSeconds(1.5f);
                        var home = pool.GetComponent<FishHome>(); var fish = FishKeep.In(key).ToList(); bool swam = home != null && home.swim.Count == fish.Count && fish.Count >= 2; bool inWater = true; float t0 = Time.time;
                        while (home != null && Time.time - t0 < 2f) { foreach (var f in home.swim) if (f.t == null || !home.Holds(pool.transform.InverseTransformPoint(f.t.TransformPoint(f.mid)), 0.02f)) inWater = false; yield return null; }
                        float least = home != null && home.swim.Count > 0 ? home.swim.Min(f => s.Depth(new Vector2(f.pos.x, f.pos.z)) + s.Level) : 0;
                        Say(swam && inWater && home.what == "pond" && fish.All(x => Fish.Get(x) != null && Fish.Get(x).water.Contains("pond")),
                            $"fish came to live in it by themselves: {FishKeep.Count(fish)} (room {home?.room}); {home?.swim.Count} drawn, {(inWater ? "all in the water for 2 s" : "NOT all in the water")}, the shallowest over {least * 100:0} cm of water");
                        // made into a swimming pool: tiles and an edge again, and the fish still there
                        var as1 = s.Copy(); as1.pond = false; as1.shallow = 1f; as1.deep = 1.6f; as1.steps = true;
                        HouseLayout.Do(new HouseLayout.State { key = key, id = as1.Id, present = true, pos = at }); yield return new WaitForSeconds(2.5f);
                        pool = Thing(key) != null ? Thing(key).GetComponent<Pool>() : null; home = pool != null ? pool.GetComponent<FishHome>() : null;
                        Say(pool != null && !pool.spec.pond && pool.transform.Find("Pool floor") != null && pool.transform.Find("Pond dressing") == null && pool.GetComponent<PondLife>() == null && home != null && home.what == "pool" && FishKeep.In(key).Count == fish.Count && home.swim.Count == fish.Count && home.swim.All(f => f.t != null),
                            $"its kind changed to a swimming pool: tiled floor {(pool != null && pool.transform.Find("Pool floor") != null ? "yes" : "no")}, the pond's stones and plants gone, its {FishKeep.In(key).Count} fish still in it and drawn ({home?.swim.Count(f => f.t != null)})");
                        HouseLayout.Do(new HouseLayout.State { key = key, id = as1.Id, present = false, pos = at }); yield return new WaitForSeconds(1f);
                        Say(Thing(key) == null, "filled in again: gone");
                    }
                }
            }

            // ---- the island's own ponds
            yield return Until(() => WildPonds.Sites.Count > 0, 60f); yield return new WaitForSeconds(1.5f);
            var wild = Pool.All.Where(WildPonds.Is).ToList();
            if (wild.Count == 0) { Say(false, "the island has no ponds (" + WildPonds.Chose + ")"); Debug.Log($"[PondTest] {_role} done: {_bad} wrong"); yield break; }
            {
                var plan = Town.Town.One.Plan; int water = 0, banks = 0, named = 0, stocked = 0, dressed = 0; var notes = new List<string>();
                foreach (var p in wild)
                {
                    var mid = Middle(p.spec); var e0 = p.spec.Outline[0];
                    if (p.At(p.World(mid), out float sf, out float bd) && sf - bd > 0.5f) water++; else notes.Add("not water in the middle");
                    if (!p.At(p.World(e0 + (mid - e0).normalized * 0.04f), out _, out _)) banks++;
                    string name = WildPonds.NameOf(p); if (name != null && plan.places.Any(q => q.name == name && (q.at - PlanDoc.Plan(p.transform.position)).magnitude < 1f)) named++;
                    var want = FishKeep.PondFish(FishKeep.One.HomeOf(p)); if (FishKeep.In(FishKeep.KeyOf(p)).Count == want.Count && want.Count >= 2) stocked++;
                    Dressing(p, out int st, out int pl, out int li, out bool ok); if (st >= 3 && pl >= 2 && li >= 1 && ok) dressed++; else notes.Add($"{name}: {st} stones, {pl} plants, {li} lilies{(ok ? "" : ", something misplaced")}");
                }
                float nearest = wild.Min(p => Vector3.Distance(p.transform.position, PlanDoc.World(0, 0, 0)));
                bool apart = true; for (int i = 0; i < wild.Count; i++) for (int j = i + 1; j < wild.Count; j++) if (Vector3.Distance(wild[i].transform.position, wild[j].transform.position) < 100f) apart = false;
                int inStreet = wild.Count(p => Town.TownPlan.Ours(PlanDoc.Plan(p.transform.position), 0));
                Say(wild.Count >= 5 && water == wild.Count && banks == wild.Count && named == wild.Count && stocked == wild.Count && dressed == wild.Count && apart && inStreet == 0 && nearest < 500f,
                    $"the island's ponds: {WildPonds.Chose}; all {wild.Count} are water in the middle ({water}) with dry banks ({banks}), named places ({named}), with their fish ({stocked}), dressed ({dressed}); none in the street, the nearest {nearest:0} m from the house, none nearer than 100 m to another{(notes.Count > 0 ? "; " + string.Join("; ", notes.Take(4)) : "")}");
                var kept = FishKeep.Kept(false).ToList(); var all = FishKeep.Kept().ToList();
                Say(kept.Count == 0 && all.Count == wild.Count, $"the phone's list of fish kept leaves the island's ponds out ({kept.Count} places listed); a companion standing by one is told of it (\"{all.FirstOrDefault().fish} in the {all.FirstOrDefault().what}\")");
            }

            // ---- at the nearest one: a hole in the ground under it, and a fish caught from it
            {
                var p = wild.OrderBy(q => Vector3.Distance(q.transform.position, me.transform.position)).First(); var s = p.spec; var mid = Middle(s); var o = s.Outline;
                me.Warp(p.transform.position + Vector3.up * 0.4f); yield return new WaitForSeconds(4f);
                // somewhere on the bank with a clear look at the middle
                // on the stretch of bank every pond leaves open, as a player would stand
                var life = p.GetComponent<PondLife>(); Vector3 target = p.World(mid, s.Level), stand = p.World(life.openAt - life.openInward * 0.8f, 0.05f);
                bool clear = !Physics.Linecast(stand + Vector3.up * 0.25f, target + Vector3.up * 0.03f, ~0, QueryTriggerInteraction.Ignore);
                var stretch = Enumerable.Range(-3, 7).Select(k => life.openAt + new Vector2(-life.openInward.y, life.openInward.x) * (k * 0.15f)).ToList();
                var rootD = p.transform.Find("Pond dressing"); int onIt = 0;
                foreach (Transform t in rootD) if (!t.name.StartsWith("pond_pebbles") && stretch.Any(q => (new Vector2(t.localPosition.x, t.localPosition.z) - q).magnitude < 0.35f)) onIt++;
                clear &= onIt == 0;
                me.Warp(stand + Vector3.up * 0.1f); yield return new WaitForSeconds(1.5f);
                float under = Earth(p, mid);
                float ground = float.NaN; var outside = p.World(o[0] + (o[0] - mid).normalized * 1.2f, 3f);
                if (Physics.Raycast(outside, Vector3.down, out var gh, 8f, ~0, QueryTriggerInteraction.Ignore)) ground = gh.point.y - p.transform.position.y;
                bool nothing = !Physics.OverlapSphere(p.World(mid, 1.2f), 0.9f, ~0, QueryTriggerInteraction.Ignore).Any(c => c.GetComponentInParent<Pool>() != p && c.GetComponentInParent<CharacterController>() == null);
                bool feet = Mathf.Abs(me.transform.position.y - p.transform.position.y) < 0.6f;
                Say(Mathf.Abs(under + s.deep) < 0.06f && !float.IsNaN(ground) && ground > -0.3f && ground < 0.06f && nothing && feet,
                    $"at {WildPonds.NameOf(p)}, {Vector3.Distance(p.transform.position, PlanDoc.World(0, 0, 0)):0} m from the house: the ground is cut away under it (its earth {under * 100:0} cm down in the middle, where the grass was), the grass beside it {ground * 100:0} cm from its rim, nothing else standing in it, and I stand on its bank");
                // the rod
                string key = FishKeep.KeyOf(p); var before = FishKeep.In(key).ToList();
                string rodKey = Put("fishing_rod", me.transform.position + Vector3.up * 0.2f); yield return new WaitForSeconds(1f);
                var rodThing = Thing(rodKey); var rod = rodThing != null ? rodThing.GetComponent<Tool>() : null;
                if (rod == null) Say(false, "no fishing rod to fish the pond with");
                else
                {
                    Holder.Take(rod); yield return new WaitForSeconds(0.4f);
                    var fi = Fishing.One; for (int i = 0; i < 5; i++) { Aim(target); yield return null; }
                    bool aimed = Fishing.AimWater(me, out var castAt, out string why); string how = aimed ? $"a cast {Vector3.Distance(castAt, me.transform.position):0.0} m out" : $"no cast (\"{why}\"; my eye {me.head.position.y - p.transform.position.y:0.00} m over the rim, {Vector3.Distance(me.head.position, target):0.0} m from its middle, holding {(Holder.Current != null ? Holder.Current.name : "nothing")})";
                    if (!aimed)
                    {
                        var hits = Physics.RaycastAll(me.head.position, me.head.forward, 6f, ~0, QueryTriggerInteraction.Ignore).OrderBy(x => x.distance).Select(x => $"{x.collider.name} of {x.collider.transform.root.name} at {x.distance:0.00}").Take(5);
                        bool over = Water.Over(target - Vector3.up * 0.03f, out float sf2, out float bd2);
                        how += $"; along my look: {string.Join(", ", hits)}; my look falls {me.head.forward.y:0.000} a meter, wanted {(target - me.head.position).normalized.y:0.000}; just under its middle is {(over ? $"water ({sf2 - bd2:0.00} m)" : "not water")}; swimming {me.Swimming}";
                    }
                    Controls.Press("fire"); yield return null; yield return null;
                    yield return Until(() => fi.State == Fishing.Bite, 10f); string kind = fi.WaterKind; int state = fi.State; yield return null; Controls.Press("fire"); yield return null; yield return null;
                    string hooked = fi.Hooked?.id; float t1 = Time.time;
                    while (fi.State == Fishing.Fight && Time.time - t1 < 40f) { if (!fi.Running) Controls.Press("fire"); yield return null; }
                    yield return new WaitForSeconds(0.8f); var landed = Thing(fi.LastKey); var after = FishKeep.In(key).ToList();
                    Say(clear && kind == "pool" && hooked != null && before.Contains(hooked) && landed != null && landed.catalogueId == "food_" + hooked && after.Count == before.Count - 1,
                        $"the rod cast into it from the open bank{(clear ? " (no stone or plant on it, a clear look at the middle)" : " (NOT clear: " + onIt + " things on it)")}: {how}, {(state == Fishing.Bite ? "a bite" : $"no bite in 10 s (state {state}, \"{fi.LastLine}\")")}, the {hooked} that lives there hooked and landed ({landed?.catalogueId}); the pond had {FishKeep.Count(before)}, now {FishKeep.Count(after)}");
                    Holder.PutDownAhead(me, null);
                    yield return Until(() => FishKeep.In(key).Count == before.Count, 12f);
                    Say(FishKeep.In(key).Count == before.Count, $"another came to the pond after a while (3 s in a test, twenty minutes in a game): {FishKeep.Count(FishKeep.In(key))}");
                }
            }
            if (_role == "host") yield return new WaitForSeconds(3f);
            Debug.Log($"[PondTest] {_role} done: {_bad} wrong");
        }

        IEnumerator Guest()
        {
            yield return Until(() => WildPonds.Sites.Count > 0 && Pool.All.Any(WildPonds.Is), 60f); yield return new WaitForSeconds(2f);
            var wild = Pool.All.Where(WildPonds.Is).ToList();
            var p = wild.OrderBy(q => Vector3.Distance(q.transform.position, _me.transform.position)).FirstOrDefault();
            if (p != null) { _me.Warp(p.transform.position + Vector3.up * 0.4f); yield return new WaitForSeconds(3f); }
            var home = p != null ? p.GetComponent<FishHome>() : null;
            yield return Until(() => home != null && home.swim.Count > 0, 10f);
            Say(wild.Count >= 5 && wild.Count == WildPonds.Sites.Count && home != null && home.swim.Count >= 1,
                $"the host's ponds are here too: {wild.Count} of them, the nearest ({WildPonds.NameOf(p)}) at {(p != null ? p.transform.position.x : 0):0},{(p != null ? p.transform.position.z : 0):0} with {home?.swim.Count} fish drawn in it ({FishKeep.Count(FishKeep.In(FishKeep.KeyOf(p)))})");
            Debug.Log($"[PondTest] {_role} done: {_bad} wrong");
        }
    }
}
