using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.Player;
using Together.Town;
using UnityEngine;

namespace Together.World
{
    /// <summary>-tg-gathertest host|guest: the things that grow back. Where they grow (never in water, on a road, in a town;
    /// the same every time); picked with the pick-up control as a player does it; gone for both players; grown back in their
    /// own time and not before; what is left lying out in the open tidied away, and what is meant to be where it is left
    /// alone. Silent; nothing of hers read or saved.</summary>
    public class GatherTest : MonoBehaviour
    {
        public static string Role() { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-tg-gathertest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        int _bad; string _role;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[GatherTest] {_role} {(ok ? "ok" : "WRONG")}: {s}"); }
        void Done() => Debug.Log($"[GatherTest] {(_role == "guest" ? "guest " : "")}done: {_bad} wrong");

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; Gather.TestFresh(); Finds.TestFresh(); _role = Role(); var me = Media.Radio.LocalPlayer(); while (me == null) { yield return null; me = Media.Radio.LocalPlayer(); } NetGame.AutoWalkPaused = true; me.scripted = true; var net = NetGame.Instance;
            float t0 = Time.time; while ((!Town.Town.Ready || !Flora.Ready || Wild.Here == null || !Ground.HasBig) && Time.time - t0 < 240) yield return null; yield return new WaitForSeconds(2);
            if (Wild.Here == null || !Flora.Ready) { Say(false, "nothing to pick anywhere"); Done(); yield break; }
            if (_role == "guest") { yield return Guest(me, net); Done(); yield break; }

            // ---- every sort is what it says
            var here = Wild.All.Where(s => Wild.Here[s.index]).ToList(); var not = Wild.All.Where(s => !Wild.Here[s.index]).Select(s => s.item).ToList(); Say(not.Count == 0, $"{here.Count} of {Wild.All.Count} sorts are in this build{(not.Count > 0 ? "; not: " + string.Join(" ", not) : "")}");
            var noFood = Wild.All.Where(s => s.item.StartsWith("food_") && Food.Get(s.item) == null).Select(s => s.item).ToList(); Say(noFood.Count == 0, "the kitchen knows every wild food" + (noFood.Count > 0 ? "; not: " + string.Join(" ", noFood) : "")); var unknown = Wild.All.Where(s => s.by != null).SelectMany(s => s.by).Where(b => Flora.All.All(f => f.id != b)).ToList(); Say(unknown.Count == 0, "every plant they grow by is in the land " + string.Join(" ", unknown));

            // ---- every dish of the kitchen's table, made out of the first things that fit it: is it called what it should be?
            var wildIds = new HashSet<string>(WildFood.Ids); int dishes = 0, wildOnes = 0; var other = new List<string>(); var wrong = new List<string>();
            foreach (var (line, with, want, got) in Dishes.Tried()) { dishes++; bool wild = with.Any(wildIds.Contains); if (wild) wildOnes++; if (got.ToLowerInvariant().Contains(want.ToLowerInvariant())) continue; (wild ? wrong : other).Add($"{line.Trim()}: {string.Join(" + ", with)} is \"{got}\""); }
            Say(wrong.Count == 0 && wildOnes > 20, $"{wildOnes} dishes of wild food can be cooked and are called what they should be{(wrong.Count > 0 ? "; not: " + string.Join("; ", wrong) : "")}"); Debug.Log($"[GatherTest] of the table's {dishes} lines {other.Count} of the shop's are called something else when made the shortest way: {string.Join("; ", other)}");

            // ---- where they grow: one cell in nine of the whole land
            var clock = System.Diagnostics.Stopwatch.StartNew(); int cells = 0; var by = new int[Wild.All.Count]; var ids = new HashSet<int>(); int limbs = 0, inTown = 0, bare = 0, twice = 0, wet = 0, road = 0, town = 0, off = 0, steep = 0, all = 0; double slow = 0; var spots = new List<Wild.Spot>(); float began = Time.realtimeSinceStartup;
            for (int j = 1; j < Flora.Cells; j += 3) for (int i = 1; i < Flora.Cells; i += 3)
            {
                double was = clock.Elapsed.TotalMilliseconds; var l = Wild.InNow(i, j); double took = clock.Elapsed.TotalMilliseconds - was; slow = Math.Max(slow, took); cells++;
                foreach (var s in l)
                {
                    all++; by[s.sort]++; if (!ids.Add(s.id)) twice++; var so = s.Sort;
                    if (so.limb)
                    {
                        // (a bough: it has its own tree behind it, at that tree's foot and as big; no house, no lane where it hangs)
                        limbs++; var back = s.at - Quaternion.Euler(0, s.yaw, 0) * Vector3.forward * so.off * s.size; bool tree = Flora.Near(back, 0.3f).Any(q => so.by.Contains(q.sp.id) && Mathf.Abs(q.it.at.y + 0.05f - s.at.y) < 0.02f && Mathf.Abs(q.it.Size(q.sp) - s.size) < 0.01f); var its = TownLays.At(s.at.x, s.at.z); if (its != null && ++inTown % 12 == 1) Debug.Log($"[GatherTest] a bough: {so.name}, {its.name} {s.at.x - its.at.x:0.0} {s.at.z - its.at.y:0.0}, {s.at.y:0.0} m up, turned {s.yaw:0}");
                        if (!tree || its != null && (its.Under(s.at.x, s.at.z, 0.3f) || its.LaneOut(s.at.x, s.at.z) < 0.2f)) { bare++; if (bare < 4) Debug.Log($"[GatherTest] a bough at fault: {so.name} at {s.at}, its tree {tree}"); } if (spots.Count < 60000) spots.Add(s); continue;
                    } float g = Ground.Field.At(s.at.x, s.at.z); if (Mathf.Abs(g - s.at.y) > 0.02f && so.where != Wild.Where.Afloat) off++; if (BigLand.TownAt(s.at.x, s.at.z) != null) town++; if (BigLand.Own(s.at.x, s.at.z) < 0.3f && BigLand.Lined(s.at.x, s.at.z) && BigLand.RoadOut(s.at.x, s.at.z) < 0.3f) road++;
                    if (so.where != Wild.Where.Afloat && (g < TownPlan.Sea + 0.15f || BigLand.LakeAt(s.at.x, s.at.z) is var lake && lake != null && lake.y > g + 0.02f)) wet++; if (spots.Count < 60000) spots.Add(s);
                }
                if (Time.realtimeSinceStartup - began > 0.05f) { yield return null; began = Time.realtimeSinceStartup; }
            }
            Say(all > 500 && twice == 0, $"{all} in {cells} of the land's {Flora.Cells * Flora.Cells} squares, no two the same; {clock.Elapsed.TotalMilliseconds / cells:0.00} ms a square, {slow:0.0} at most"); Say(limbs > 60 && inTown > 40 && bare == 0, $"{limbs} low boughs with fruit, {inTown} of them in the towns' orchards, each on its own tree and clear of houses and lanes ({bare} not)"); Say(off == 0 && wet == 0 && road == 0 && town == 0, $"all on the ground ({off} off it), none under water ({wet}), on a road ({road}) or in a town ({town})");
            var none = here.Where(s => by[s.index] == 0).Select(s => s.name).ToList(); Say(none.Count <= 3, $"every sort grows somewhere{(none.Count > 0 ? "; none seen of: " + string.Join(", ", none) : "")}"); Debug.Log("[GatherTest] in the whole land about: " + string.Join(", ", here.OrderByDescending(s => by[s.index]).Select(s => $"{by[s.index] * 9} {s.name}")));
            { int same = 0, n = 0; var some = spots.Where((s, k) => k % 97 == 0).Take(40).ToList(); Wild.Forget(); foreach (var s in some) { n++; int ci = Flora.CellX(s.at.x), cj = Flora.CellZ(s.at.z); bool got = false; for (int a = -1; a <= 1 && !got; a++) for (int b = -1; b <= 1 && !got; b++) got = Wild.InNow(ci + a, cj + b).Any(q => q.id == s.id && (q.at - s.at).sqrMagnitude < 1e-6f && q.yaw == s.yaw); if (got) same++; } Say(same == n, $"worked out again, the same ones in the same places: {same} of {n}"); }
            int beach = spots.Count(s => s.Sort.where == Wild.Where.Shore && BigLand.Own(s.at.x, s.at.z) > 0.6f); Say(beach > 0, $"the city's own beach has some too: {beach} in the squares looked at");

            // ---- picked as a player picks
            var hands = Hands.Instance; string firstKey = null; Wild.Spot one = default;
            foreach (bool lies in new[] { true, false })
            {
                var from = spots.Where(s => s.Sort.Lies == lies && s.Sort.where != Wild.Where.Afloat && BigLand.Own(s.at.x, s.at.z) < 0.2f).Where((s, k) => k % 7 == 3).Take(12).ToList(); if (from.Count == 0) { Say(!here.Any(s => s.Lies == lies), lies ? "nothing lies anywhere" : "(no growing models in this build yet)"); continue; }
                int took = 0, tried = 0; string why = "";
                foreach (var s in from)
                {
                    if (tried >= 4) break; tried++; var stand = s.at; float even = 1e9f; Ground.FirmNow(s.at); yield return null;
                    // (as a player would: from the side where the ground is most level and nothing is in the way)
                    for (int a = 0; a < 12; a++) { var side = Quaternion.Euler(0, s.yaw + 40 + a * 30, 0) * Vector3.forward; var c = s.at + side * 1.1f; c.y = Ground.Field.At(c.x, c.z) + 0.1f; float rough = Mathf.Abs(c.y - 0.1f - s.at.y) + a * 0.01f + (Physics.CheckCapsule(c + Vector3.up * 0.45f, c + Vector3.up * 1.4f, 0.3f, ~0, QueryTriggerInteraction.Ignore) ? 5f : 0); if (rough < even) { even = rough; stand = c; } }
                    Ground.FirmNow(stand); me.Warp(stand); yield return new WaitForSeconds(1.2f);
                    Gather.Pointed(me.EyePoint, Vector3.down, me.EyePoint, 1); var goal = lies ? s.at + Vector3.up * 0.05f : Gather.Middle(s, out _); hands.TestAim((goal - me.EyePoint).normalized, false); yield return new WaitForSeconds(0.4f); string word = hands.TakeWord; var aimed = Gather.Aimed; hands.TestAim((goal - me.EyePoint).normalized, true); yield return new WaitForSeconds(2.2f); var p = hands.Held;
                    bool ok = aimed != null && p != null && p.catalogueId == aimed.Value.Sort.item && Gather.WildKey(p.key) && !Gather.Ripe(aimed.Value); if (ok) { took++; one = aimed.Value; firstKey = p.key; } else why += $"; {s.Sort.name} at {s.at}: aimed {(aimed != null ? aimed.Value.Sort.name : "nothing")}, word \"{word}\", {(s.at - me.EyePoint).magnitude:0.0} m from my eyes, {(Gather.Ripe(s) ? "ripe" : "not ripe")}, I stand {me.transform.position.y - Ground.Field.At(me.transform.position.x, me.transform.position.z):0.00} m over the ground, holding {(p != null ? p.catalogueId : "nothing")}";
                    if (ok && tried < 4) { hands.TestAim(null, false); hands.Unhand(); var st = HouseLayout.Current(p.key); st.present = false; HouseLayout.Apply(st, true); yield return null; }
                    if (ok && tried == 1) Say(word == Gather.Word(one), $"the pointer says \"{word}\"");
                    if (hands.Held != null && tried >= 4) break;
                }
                hands.TestAim(null, false); Say(took >= tried - 1 && took > 0, $"{(lies ? "what lies there taken" : "what grows picked")} with the pick-up control: {took} of {tried}{why}"); if (hands.Held != null) { var h = hands.Held; hands.Unhand(); var st = HouseLayout.Current(h.key); st.present = false; HouseLayout.Apply(st, true); } yield return null;
            }

            // ---- it grows back in its own time
            if (firstKey != null) { var so = one.Sort; Gather.Skew += so.days * 3600 * 0.5; float half = Gather.Grown(one); bool early = Gather.Ripe(one); Gather.Skew += so.days * 3600 * 0.52; Say(!early && half > 0.45f && half < 0.55f && Gather.Ripe(one), $"{one.Sort.name}: half grown ({half * 100:0}%) at half its {so.days} days, ripe after them"); }

            // ---- the other player: what I pick is gone for them, and theirs for me
            { float wait = Time.time + 60; while (net != null && net.InRoom && net.Others.Count() < 1 && Time.time < wait) yield return null; }
            if (net != null && net.InRoom && net.Others.Any())
            {
                var a = spots.First(s => Gather.Ripe(s) && s.Sort.days >= 2); Gather.Pick(a, true); Debug.Log($"[GatherTest] host picked {a.id}"); net.SendEnvelope(NetGame.Everyone, "gathertest", "picked " + a.id); string said = null; void On(byte f, string k, string h, byte[] d) { if (k == "gathertest") said = h; }
                net.EnvelopeReceived += On; float wait = Time.time + 120; while (said == null && Time.time < wait) yield return null; net.EnvelopeReceived -= On; int id = said != null && said.StartsWith("mine ") ? int.Parse(said.Substring(5)) : -1; yield return new WaitForSeconds(1);
                var theirs = spots.Where(s => s.id == id).ToList(); Say(theirs.Count == 1 && !Gather.Ripe(theirs[0]), $"what the other player picked is gone here too ({(theirs.Count == 1 ? theirs[0].Sort.name : said ?? "never told")})");
            }
            else Say(false, "nobody else came");

            // ---- left lying about
            Gather.StayFor = 6f; var open = spots.Where(s => s.Sort.where == Wild.Where.Ground && BigLand.Own(s.at.x, s.at.z) < 0.05f).Skip(5).First().at; Ground.FirmNow(open); string Put(string id, Vector3 at, bool wild) { string key = HouseLayout.NewKey(wild); HouseLayout.Apply(new HouseLayout.State { key = key, id = id, present = true, pos = at, rot = Quaternion.identity }, true); return key; }
            me.Warp(open + Vector3.up * 0.2f); yield return new WaitForSeconds(1); var home = PlanDoc.World((StreetDoc.Home.x0 + StreetDoc.Home.x1) / 2, StreetDoc.Home.y0 + 1.2f, 0.05f);
            string loose = Put("food_banana", open + Vector3.right * 0.6f, true), bought = Put("food_banana", open - Vector3.right * 0.6f, false), garden = Put("food_banana", home, true); yield return new WaitForSeconds(12); Say(Placed.All.ContainsKey(loose), "left lying with me standing by: it stays");
            me.Warp(home + Vector3.up * 0.3f); float till = Time.time + 25; while (Placed.All.ContainsKey(loose) && Time.time < till) yield return null;
            Say(!Placed.All.ContainsKey(loose), "with nobody near it tidies itself away"); Say(Placed.All.ContainsKey(bought), "a bought one beside it stays"); Say(Placed.All.ContainsKey(garden), "one in my own garden stays"); Say(HouseLayout.All().All(s => s.key != loose), "and nothing keeps remembering it");
            // ---- through the inventory and out again it is still a wild one
            { var p = Placed.All.TryGetValue(garden, out var g) ? g : null; int had = Inventory.Count; string no = Inventory.PutIn(p); var e = no == null ? Inventory.All.Last() : null; Say(no == null && e.wild && Inventory.Entry.Read(e.Write()).wild && Inventory.Count == had + 1, $"into the inventory: {no ?? e.Name + (e.wild ? ", still a wild one" : ", forgotten where it is from")}"); if (no == null) Inventory.Remove(Inventory.Count - 1); }
            Done();
        }

        IEnumerator Guest(FirstPersonController me, NetGame net)
        {
            string said = null; void On(byte f, string k, string h, byte[] d) { if (k == "gathertest") said = h; } net.EnvelopeReceived += On; float wait = Time.time + 400; while (said == null && Time.time < wait) yield return null; net.EnvelopeReceived -= On; int id = said != null && said.StartsWith("picked ") ? int.Parse(said.Substring(7)) : -1; yield return new WaitForSeconds(1);
            var gone = Gather.BookHas(id); Say(id >= 0 && gone, $"what the host picked is gone here ({id})"); Wild.Spot? mine = null; for (int j = 100; j > 1 && mine == null; j -= 3) for (int i = 100; i > 1 && mine == null; i -= 3) foreach (var s in Wild.InNow(i, j)) if (Gather.Ripe(s) && s.Sort.days >= 1) { mine = s; break; }
            if (mine == null) { Say(false, "nothing for me to pick"); yield break; } var p = Gather.Pick(mine.Value, true); Say(p != null, $"I picked {mine.Value.Sort.name}"); net.SendEnvelope(NetGame.Everyone, "gathertest", "mine " + mine.Value.id); yield return new WaitForSeconds(3); Say(!Gather.Ripe(mine.Value), "and it is gone here");
        }
    }
}
