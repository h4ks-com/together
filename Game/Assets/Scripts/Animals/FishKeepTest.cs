using System.Collections;
using System.Linq;
using Together.Build;
using Together.Cooking;
using Together.Games;
using Together.Net;
using Together.Player;
using Together.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Animals
{
    /// <summary>-tg-keeptest host|guest|alone: caught fish kept alive. Into a tank from the hand, no room for one too
    /// many, swimming inside the water, lifted out again; the goldfish bowl; a pool (in from the hand, out by the rod);
    /// let go into open water; the phone's list and what a companion is told; a second game puts one in too and sees
    /// them swim. Silent; nothing of hers read or saved.</summary>
    public class FishKeepTest : MonoBehaviour
    {
        public static string Role() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-keeptest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        int _bad; string _role; FirstPersonController _me;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[KeepTest] {_role} {(ok ? "ok" : "WRONG")}: {s}"); }
        static Vector3 Floor(Vector3 p) => Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var h, 8f, ~0, QueryTriggerInteraction.Ignore) ? h.point : p;
        void Aim(Vector3 at) { var d = at - _me.head.position; _me.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg); }
        IEnumerator UseAt(Vector3 at) { for (int i = 0; i < 6; i++) { Aim(at); yield return null; } Aim(at); Controls.Press("use"); yield return null; yield return null; yield return new WaitForSeconds(0.5f); }
        IEnumerator Until(System.Func<bool> done, float most) { float t = Time.time + most; while (!done() && Time.time < t) yield return null; }
        string Put(string id, Vector3 at) { string key = HouseLayout.NewKey(); NetGame.Instance.SendHandPlace(new HouseLayout.State { key = key, id = id, present = true, pos = at, rot = Quaternion.identity }); return key; }
        static Placed Thing(string key) => key != null && Placed.All.TryGetValue(key, out var p) ? p : null;
        string Word() { for (int i = 0; i < 2; i++) UI.Reticle.WordFor(_me, out _); return UI.Reticle.WordFor(_me, out _); }
        IEnumerator Hold(string key) { var p = Thing(key); if (p != null) Hands.Instance.TestHold(p); yield return new WaitForSeconds(0.5f); }
        static Vector3 Mid(FishTank t) => t.transform.TransformPoint((t.lo + t.hi) * 0.5f);

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; Fishing.TestQuick = true; _role = Role(); yield return new WaitForSeconds(_role == "guest" ? 6f : 10f);
            _me = Media.Radio.LocalPlayer(); var me = _me; var net = NetGame.Instance; NetGame.AutoWalkPaused = true;
            if (Mouse.current == null) InputSystem.AddDevice<Mouse>();
            me.scripted = true; me.SetThirdPerson(false);
            var big = StreetDoc.Home; var spot = Floor(PlanDoc.World((big.x0 + big.x1) / 2, Mathf.Min(big.y0, big.y1) - 4f, 0.05f));
            var dir = Vector3.right; Vector3 P(float d, float side = 0) => Floor(spot + dir * d + Vector3.forward * side);
            if (_role == "guest") { yield return Guest(); yield break; }
            if (_role == "host") { float wait = Time.time + 45f; while (net.Others.Count() < 1 && Time.time < wait) yield return null; yield return new WaitForSeconds(2f); }
            me.Warp(spot + Vector3.up * 0.05f); me.SetLook(90, 0); yield return new WaitForSeconds(2f);
            FishKeep.Ensure(); var keep = FishKeep.One;

            // ---- a tank; a fish from the hand goes in; one too many does not
            string tankKey = Put("fish_tank", P(1.2f)); string bowlKey = Put("fishbowl", P(1.2f, 1.2f));
            string perch = Put("food_perch", P(0.4f, -0.5f)), trout = Put("food_trout", P(0.5f, -0.7f)), carp = Put("food_carp", P(0.6f, -0.9f)), gold = Put("food_goldfish", P(0.7f, -1.1f)), sardine = Put("food_sardine", P(0.8f, -1.3f));
            yield return new WaitForSeconds(1.2f);
            var tank = Thing(tankKey) != null ? Thing(tankKey).GetComponent<FishTank>() : null; var bowl = Thing(bowlKey) != null ? Thing(bowlKey).GetComponent<FishTank>() : null;
            if (tank == null || bowl == null) { Say(false, $"the fish tank ({(tank != null ? "yes" : "no")}) and the goldfish bowl ({(bowl != null ? "yes" : "no")}) are not places for fish"); Debug.Log("[KeepTest] done: 1 wrong"); yield break; }
            var size = tank.hi - tank.lo;
            Say(size.x > 0.3f && size.y > 0.15f && size.z > 0.1f && tank.room == 6 && bowl.room == 2 && Wares.PriceOf("fish_tank") > 0 && Wares.PriceOf("fish_tank_big") > 0,
                $"the fish tank's water is {size.x * 100:0} by {size.z * 100:0} cm and {size.y * 100:0} cm deep (room 6), the bowl's {(bowl.hi.x - bowl.lo.x) * 100:0} cm across (room 2); tanks {Food.Money(Wares.PriceOf("fish_tank"))} and {Food.Money(Wares.PriceOf("fish_tank_big"))} in the Home store");
            if (_role == "host")
            {
                // (the other game puts the sardine in)
                yield return Until(() => FishKeep.In(tankKey).Contains("sardine"), 30f);
                Say(FishKeep.In(tankKey).Contains("sardine") && Thing(sardine) == null, $"the other game put the sardine in with Use: the tank holds {FishKeep.Count(FishKeep.In(tankKey))}, and the sardine it held is gone");
                yield return new WaitForSeconds(2.5f); yield return UseAt(Mid(tank));      // (the guest has stepped away) lifted out again, so the counts below start clean
                var out0 = Thing(keep.LastKey); if (out0 != null) Kitchen.Remove(out0);
            }
            {
                yield return Hold(perch); for (int i = 0; i < 6; i++) { Aim(Mid(tank)); yield return null; } string word = Word();
                yield return UseAt(Mid(tank)); string said = keep.LastSaid; bool gone = Thing(perch) == null, empty = FishKeep.Holding() == null;
                yield return Hold(trout); yield return UseAt(Mid(tank));
                yield return Hold(carp); yield return UseAt(Mid(tank)); string no = keep.LastSaid; bool kept = FishKeep.Holding() == Thing(carp) && Thing(carp) != null;
                Hands.Instance.TestLet(); yield return new WaitForSeconds(0.3f);
                var l = FishKeep.In(tankKey);
                Say(word == "put the perch in" && gone && empty && l.Count == 2 && l.Contains("perch") && l.Contains("trout") && no.Contains("no room") && kept && FishKeep.Used(tankKey) == 4,
                    $"a perch in my hand, pointing at the tank: \"{word}\"; Use: \"{said}\", my hand empty, the perch no longer a thing lying about; a trout after it; a carp: \"{no}\", still in my hand. In the tank: {FishKeep.Count(l)}");
            }
            // ---- they swim, inside the water, the right way up
            {
                yield return new WaitForSeconds(0.5f);
                var sw = tank.swim.ToList(); float t0 = Time.time, wag = 0, worst = -99, lean = 1, nose = 1; var start = sw.Select(s => s.pos).ToArray(); var far = new float[sw.Count]; bool inside = true;
                while (Time.time - t0 < 5f)
                {
                    for (int i = 0; i < sw.Count; i++)
                    {
                        var s = sw[i]; var mid = tank.transform.InverseTransformPoint(s.t.TransformPoint(s.mid));
                        var along = tank.transform.InverseTransformDirection(s.t.rotation * s.fwd) * (s.len * 0.5f);
                        foreach (var end in new[] { mid + along, mid - along })      // its nose and its tail
                        {
                            if (!tank.Holds(end, 0.004f)) inside = false;
                            worst = Mathf.Max(worst, Mathf.Max(tank.lo.x - end.x, end.x - tank.hi.x, tank.lo.y - end.y, end.y - tank.hi.y, Mathf.Max(tank.lo.z - end.z, end.z - tank.hi.z)));
                        }
                        far[i] = Mathf.Max(far[i], Vector3.Distance(s.pos, start[i])); wag = Mathf.Max(wag, Mathf.Abs(s.Wag));
                        lean = Mathf.Min(lean, Vector3.Dot(s.t.rotation * s.up, tank.transform.up));
                        if (s.vel.sqrMagnitude > 1e-6f) nose = Mathf.Min(nose, Vector3.Dot(s.t.rotation * s.fwd, tank.transform.TransformDirection(s.vel.normalized)));
                    }
                    yield return null;
                }
                Say(sw.Count == 2 && inside && far.All(f => f > 0.03f) && wag > 15f && lean > 0.95f && nose > 0.95f && sw.All(s => s.len <= tank.MostLength + 0.001f && s.tail != null),
                    $"two fish drawn in the tank ({string.Join(" and ", sw.Select(s => $"a {s.id} {s.len * 100:0} cm long"))}); in 5 s they swam {string.Join(" and ", far.Select(f => $"{f * 100:0} cm"))} from where they began, nose and tail never outside the water (at their nearest {-worst * 1000:0} mm from the glass), backs up (never leaning more than {Mathf.Acos(Mathf.Clamp01(lean)) * Mathf.Rad2Deg:0} degrees), noses the way they go, tails beating {wag:0} degrees");
            }
            // ---- lifted out with empty hands
            string lifted;
            {
                for (int i = 0; i < 6; i++) { Aim(Mid(tank)); yield return null; } string word = Word();
                yield return UseAt(Mid(tank)); lifted = keep.LastKey; var f = Thing(lifted);
                Say(word == "lift a fish out" && f != null && f.catalogueId == "food_trout" && Vector3.Distance(f.transform.position, me.transform.position) < 1.2f && FishKeep.In(tankKey).Count == 1 && tank.swim.Count == 1,
                    $"empty hands, pointing at the tank: \"{word}\"; Use: \"{keep.LastSaid}\" ({f?.catalogueId}, {(f != null ? Vector3.Distance(f.transform.position, me.transform.position) : 99):0.0} m from me); one fish left swimming in the tank");
            }
            // ---- the bowl is too small for a carp, big enough for a goldfish
            {
                me.Warp(P(0.2f, 1.2f) + Vector3.up * 0.05f); yield return new WaitForSeconds(0.6f);
                yield return Hold(carp); yield return UseAt(Mid(bowl)); string no = keep.LastSaid; Hands.Instance.TestLet(); yield return new WaitForSeconds(0.3f);
                if (Thing(carp) != null) Kitchen.Remove(Thing(carp)); yield return new WaitForSeconds(0.3f);      // (it fell between me and the bowl)
                yield return Hold(gold); yield return UseAt(Mid(bowl)); yield return new WaitForSeconds(0.3f);
                var s = bowl.swim.FirstOrDefault(); var mid = s != null ? bowl.transform.InverseTransformPoint(s.t.TransformPoint(s.mid)) : Vector3.one * 99;
                Say(no.Contains("too small") && FishKeep.In(bowlKey).SequenceEqual(new[] { "goldfish" }) && s != null && bowl.Holds(mid, 0.004f) && s.len <= bowl.MostLength + 0.001f,
                    $"the bowl: a carp, \"{no}\"; a goldfish goes in and is drawn {(s != null ? s.len * 100 : 0):0} cm long inside the bowl's water");
            }
            // ---- the phone's list, and what a companion beside the tank is told
            {
                var fish = Together.Phone.PhoneBridge.TestState()["pets"]?["fish"] as Newtonsoft.Json.Linq.JArray; string told = Together.AI.AiAgent.AnimalsAbout(me.transform.position).Trim();
                Say(fish != null && fish.Count == 2 && told.Contains("a perch in the fish tank") && told.Contains("a goldfish in the goldfish bowl"), $"the Pets app lists {fish?.Count} places with fish ({string.Join("; ", (fish ?? new Newtonsoft.Json.Linq.JArray()).Select(x => $"{x["home"]}: {x["fish"]}"))}); a companion here is told: {told.Replace("\n", " | ")}");
            }
            // ---- a pool: in from the hand, swimming in it, out again by the rod
            {
                var spec = new PoolSpec { points = new System.Collections.Generic.List<Vector2> { new Vector2(-2, -1.5f), new Vector2(2, -1.5f), new Vector2(2, 1.5f), new Vector2(-2, 1.5f) }, shallow = 1f, deep = 1f, steps = false, lights = false };
                Vector3 at = default; float rim = 0; bool found = false; var h = StreetDoc.Home;
                for (float x = h.x0 + 3; x < h.x1 - 3 && !found; x += 1f)
                    for (float y = h.y0 + 3; y < h.y1 - 3 && !found; y += 1f)
                    {
                        var w = PlanDoc.World(x, y, 0);
                        if (PoolDigger.Problem(spec, w, 0, null, out rim) != null || PoolDigger.InTheWay(spec, w, 0, rim).Count > 0) continue;
                        at = new Vector3(w.x, rim, w.z); found = true;
                    }
                if (!found) Say(false, "nowhere in the yard to dig a pool for the test");
                else
                {
                    string poolKey = HouseLayout.NewKey(); HouseLayout.Do(new HouseLayout.State { key = poolKey, id = spec.Id, present = true, pos = at });
                    yield return new WaitForSeconds(1.5f);
                    var pool = Thing(poolKey) != null ? Thing(poolKey).GetComponent<Pool>() : null; var edge = pool.World(new Vector2(0, -2.3f), 0.05f);
                    me.Warp(edge); yield return new WaitForSeconds(0.8f);
                    var water = pool.World(new Vector2(0, -0.6f), pool.spec.Level);
                    yield return Hold(lifted); for (int i = 0; i < 6; i++) { Aim(water); yield return null; } string word = Word();
                    yield return UseAt(water); yield return new WaitForSeconds(0.6f);
                    var home = pool.GetComponent<FishHome>(); var s = home != null ? home.swim.FirstOrDefault() : null; bool inWater = true; float t0 = Time.time, moved = 0; var p0 = s != null ? s.pos : Vector3.zero;
                    while (s != null && Time.time - t0 < 3f) { if (!home.Holds(pool.transform.InverseTransformPoint(s.t.TransformPoint(s.mid)), 0.01f)) inWater = false; moved = Mathf.Max(moved, Vector3.Distance(s.pos, p0)); yield return null; }
                    Say(word == "put the trout in" && FishKeep.In(poolKey).SequenceEqual(new[] { "trout" }) && Thing(lifted) == null && s != null && inWater && moved > 0.15f && home.what == "pool",
                        $"at the pool with the trout in my hand, looking at the water: \"{word}\"; Use: \"{keep.LastSaid}\"; it is drawn {(s != null ? s.len * 100 : 0):0} cm long, swam {moved:0.0} m in 3 s and stayed in the water");
                    // the rod takes it out again; then the pool is empty
                    string rodKey = Put("fishing_rod", me.transform.position + Vector3.forward * 0.4f + Vector3.up * 0.1f); yield return new WaitForSeconds(0.8f);
                    var rod = Thing(rodKey).GetComponent<Tool>(); Holder.Take(rod); yield return new WaitForSeconds(0.4f);
                    var fi = Fishing.One; water = pool.World(new Vector2(0, 0.9f), pool.spec.Level); for (int i = 0; i < 4; i++) { Aim(water); yield return null; } Controls.Press("fire"); yield return null; yield return null;
                    yield return Until(() => fi.State == Fishing.Bite, 8f); string kind = fi.WaterKind; yield return null; Controls.Press("fire"); yield return null; yield return null;
                    string hooked = fi.Hooked?.id; float t1 = Time.time;
                    while (fi.State == Fishing.Fight && Time.time - t1 < 40f) { if (!fi.Running) Controls.Press("fire"); yield return null; }
                    yield return new WaitForSeconds(0.8f); var landed = Thing(fi.LastKey);
                    bool out1 = kind == "pool" && hooked == "trout" && landed != null && landed.catalogueId == "food_trout" && FishKeep.In(poolKey).Count == 0 && home.swim.Count == 0;
                    for (int i = 0; i < 4; i++) { Aim(water); yield return null; } Controls.Press("fire"); yield return null; yield return null; yield return Until(() => fi.State == Fishing.Wait, 5f); yield return new WaitForSeconds(0.3f);
                    bool none = fi.State == Fishing.Wait && fi.NoFish; Controls.Press("fire"); yield return null; yield return null; yield return null;
                    Holder.PutDownAhead(me, null); yield return new WaitForSeconds(0.3f);
                    Say(out1 && none, $"the rod cast into the pool (\"{kind}\" water): the bite was the {hooked} that lives there; landed ({landed?.catalogueId}), the pool has {FishKeep.In(poolKey).Count} fish and none drawn; cast again: nothing lives there now ({(none ? "yes" : "no")})");
                    lifted = fi.LastKey;
                }
            }
            // ---- let go into open water
            if (FishingTest.Bank(spot, out var stand, out var wet))
            {
                // walk the line from the bank to the water for the first wet spot, and stand a metre short of it
                Vector3 to = (wet - stand); to.y = 0; float len = to.magnitude; to /= len; Vector3 first = wet;
                for (float d = 0; d < len; d += 0.2f) { var q = stand + to * d; q.y = wet.y; if (Water.Over(q, out float s, out float bed) && s - bed > 0.15f) { first = q + to * 0.4f; break; } }
                var feet = first - to * 1.4f; feet.y = Mathf.Max(Ground.Height(PlanDoc.Plan(feet)), wet.y) + 0.3f;
                me.Warp(feet); yield return new WaitForSeconds(3f);
                string k = Put("food_sardine", me.transform.position + Vector3.up * 0.3f); yield return new WaitForSeconds(0.8f);
                Water.Over(first, out float surf, out _); var look = new Vector3(first.x, surf, first.z);
                yield return Hold(k); for (int i = 0; i < 6; i++) { Aim(look); yield return null; } string word = Word();
                yield return UseAt(look);
                Say(word == "let the sardine go" && Thing(k) == null && FishKeep.Holding() == null, $"at the water's edge {Vector3.Distance(spot, me.transform.position):0} m from the house with a sardine in my hand: \"{word}\"; Use: it is gone ({(Thing(k) == null ? "yes" : "no")}), my hand empty");
            }
            else Say(false, "no open water found to let a fish go into");
            if (_role == "host") Say(Wildlife.One != null && (Wildlife.One.Count <= 40 || net.WildPackets > 0), $"{Wildlife.One?.Count} wild animals near the two of us went out in packets of forty ({net.WildPackets} packets so far)");
            yield return new WaitForSeconds(_role == "host" ? 3f : 0.2f);
            Debug.Log(_bad == 0 ? "[KeepTest] done: 0 wrong" : $"[KeepTest] done: {_bad} wrong");
        }

        IEnumerator Guest()
        {
            var me = _me; float until = Time.time + 240f; FishTank tank = null; Placed sardine = null;
            while (Time.time < until && (tank == null || sardine == null))
            {
                tank = FishHome.All.OfType<FishTank>().FirstOrDefault(t => t.what == "fish tank");
                sardine = Placed.All.Values.FirstOrDefault(p => p != null && p.catalogueId == "food_sardine");
                yield return null;
            }
            if (tank == null || sardine == null) { Say(false, "never saw the host's tank and sardine"); Debug.Log("[KeepTest] guest done: 1 wrong"); yield break; }
            yield return new WaitForSeconds(0.5f);
            me.Warp(tank.transform.position + Vector3.forward * -1.0f + Vector3.up * 0.05f); yield return new WaitForSeconds(1f);
            Hands.Instance.TestHold(sardine); yield return new WaitForSeconds(0.6f);
            yield return UseAt(Mid(tank)); yield return new WaitForSeconds(1.5f);
            bool mine = FishKeep.In(tank.key).Contains("sardine"), drawn = tank.swim.Any(s => s.id == "sardine"), handEmpty = FishKeep.Holding() == null; string said = FishKeep.One.LastSaid;
            me.Warp(tank.transform.position + Vector3.forward * -6f + Vector3.up * 0.05f);      // out of the host's way
            int seenWild = Wildlife.One != null ? Wildlife.One.SeenCount : 0;
            int most = 0, mostDrawn = 0; bool pool = false, bowl = false;
            while (Time.time < until)
            {
                most = Mathf.Max(most, FishKeep.In(tank.key).Count); mostDrawn = Mathf.Max(mostDrawn, tank.swim.Count);
                foreach (var h in FishHome.All) { if (h.pool != null && h.swim.Count > 0) pool = true; if (h.what == "goldfish bowl" && h.swim.Count > 0) bowl = true; }
                if (pool && bowl && most >= 2) break;
                yield return null;
            }
            seenWild = Mathf.Max(seenWild, Wildlife.One != null ? Wildlife.One.SeenCount : 0);
            Say(seenWild > 0, $"wild animals shown here: {seenWild} (the host has more than one packet's worth near the house in this test)");
            Say(mine && drawn && handEmpty && most >= 2 && mostDrawn >= 2 && pool && bowl, $"a guest with the sardine in hand, Use on the host's tank: the host said \"{said}\", the tank holds it here ({(mine ? "yes" : "no")}) and it is drawn swimming ({(drawn ? "yes" : "no")}), my hand empty ({(handEmpty ? "yes" : "no")}). Later seen here: {most} fish in the tank ({mostDrawn} drawn), one in the bowl ({(bowl ? "yes" : "no")}), one in the pool ({(pool ? "yes" : "no")})");
            Debug.Log(_bad == 0 ? "[KeepTest] guest done: 0 wrong" : $"[KeepTest] guest done: {_bad} wrong");
        }
    }
}
