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
    /// <summary>-tg-shrinetest host|guest: the Makers' shrines. Where they stand (beside a road, level, dry, out of the
    /// towns, the same on both computers); the right thing left there as a player leaves it, and the wrong one not; it lies
    /// there for both players till the day turns; taken back, the gift goes with it; each gift does what it says; a song
    /// for Rain; whose day it is shows in the weather. Silent; nothing of hers read or saved.</summary>
    public class ShrineTest : MonoBehaviour
    {
        public static string Role() { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-tg-shrinetest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        int _bad; string _role;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[ShrineTest] {_role} {(ok ? "ok" : "WRONG")}: {s}"); }
        void Done() => Debug.Log($"[ShrineTest] {(_role == "guest" ? "guest " : "")}done: {_bad} wrong");
        static string Sum() { unchecked { uint h = 2166136261; foreach (var s in Shrines.All) foreach (char c in $"{s.id}{s.maker.id}{s.at.x:0.00}{s.at.z:0.00}{s.name}") h = (h ^ c) * 16777619; return Shrines.All.Count + "/" + h.ToString("x8"); } }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; Gather.TestFresh(); Finds.TestFresh(); Shrines.TestFresh(); Gifts.TestFresh(); Telling.TestFresh(); _role = Role(); var me = Media.Radio.LocalPlayer(); while (me == null) { yield return null; me = Media.Radio.LocalPlayer(); } NetGame.AutoWalkPaused = true; me.scripted = true; var net = NetGame.Instance;
            float t0 = Time.time; while ((!Town.Town.Ready || !Ground.HasBig || Shrines.One == null) && Time.time - t0 < 240) yield return null; yield return new WaitForSeconds(2); if (Shrines.One == null) { Say(false, "no shrines anywhere"); Done(); yield break; }
            string said = null; if (net != null) net.EnvelopeReceived += (f, k, h, d) => { if (k == "shrinetest") said = h; };
            IEnumerator Hear(string begins, float most) { float w = Time.time + most; while ((said == null || !said.StartsWith(begins)) && Time.time < w) yield return null; }
            var all = Shrines.All; var way = all.Where(s => !s.seat).ToList();

            if (_role == "guest")
            {
                yield return Hear("left ", 400); var p = (said ?? "").Split(' '); Say(p.Length > 2 && p[2] == Sum(), $"the shrines stand in the same places here: {Sum()}, there {(p.Length > 2 ? p[2] : "?")}"); if (p.Length < 3) { Done(); yield break; }
                var s = Shrines.Get(int.Parse(p[1])); yield return new WaitForSeconds(2); var there = Shrines.At(s).ToList(); Say(there.Count == 1 && there[0].who == "Ann", $"what the host left at {s.name} lies there for me too: {string.Join(", ", there.Select(l => l.Entry.Name + " by " + l.who))}"); Say(Gifts.Has("Ann", s.maker), $"I know whose gift the host carries: {s.maker.name}");
                { string t = Shrines.Leave(s, out bool none); Say(!none, "with empty hands: " + t); } net.SendEnvelope(NetGame.Everyone, "shrinetest", "seen"); yield return Hear("back", 120); yield return new WaitForSeconds(2); Say(!Shrines.At(s).Any() && !Gifts.Has("Ann", s.maker), "taken back there: it is gone here, and the gift too"); Done(); yield break;
            }

            // ---- where they stand
            Say(way.Count >= 25 && all.Count(s => s.seat) == 7, $"{way.Count} wayside shrines and {all.Count(s => s.seat)} Seats: " + string.Join(", ", Makers.All.Select(m => m.name + " " + way.Count(s => s.maker == m)))); Say(Makers.All.All(m => way.Count(s => s.maker == m) >= 2), "every Maker has some shrines");
            Say(all.Select(s => s.name).Distinct().Count() == all.Count, "no two of one name, such as: " + string.Join("; ", way.Where((s, k) => k % 6 == 0).Select(s => s.name)));
            {
                var lone = new List<string>(); int off = 0, wet = 0, town = 0, road = 0; string why = ""; foreach (var s in way) { float g = Ground.Field.At(s.at.x, s.at.z); if (Mathf.Abs(g - s.at.y) > 0.5f) { off++; why += $" {s.name} {g - s.at.y:0.00}"; } if (g < TownPlan.Sea + 0.5f || BigLand.LakeAt(s.at.x, s.at.z) != null) wet++; if (BigLand.TownAt(s.at.x, s.at.z) != null) town++; float r = BigLand.RoadOut(s.at.x, s.at.z); if (r < 1.5f) { road++; why += $" {s.name} {r:0.0} m from the road"; } else if (r > 6f) lone.Add(s.name); }
                Say(off + wet + town + road == 0, $"on the ground, dry, by the road and out of the towns ({off} off the ground, {wet} wet, {town} in a town, {road} on the road){why}; off by themselves: {(lone.Count == 0 ? "none" : string.Join(", ", lone))}"); Say(lone.Count <= 12, $"{way.Count - lone.Count} stand right by a road"); float near = 1e9f; foreach (var a in way) foreach (var b in way) if (a != b) near = Mathf.Min(near, (a.at - b.at).magnitude); Say(near > 400, $"the nearest two are {near:0} m apart");
            }
            { var no = new List<string>(); foreach (var m in Makers.All) { var likes = Resources.LoadAll<GameObject>("Catalogue").Select(g => g.name).Where(id => m.takes(id)).ToList(); if (likes.Count == 0) no.Add(m.name); Debug.Log($"[ShrineTest] {m.name} takes {likes.Count}: {string.Join(" ", likes.Take(24))}"); yield return null; } Say(no.Count == 0, "there is something in this build for every Maker" + (no.Count > 0 ? "; nothing for: " + string.Join(", ", no) : "")); }
            var models = Makers.All.Select(m => "shrine_" + m.id).Concat(Makers.All.Take(7).Select(m => "seat_" + m.id)).Where(id => StreetBuilder.Prefab(id) == null).ToList(); Say(models.Count == 0, "all have their models" + (models.Count > 0 ? "; not: " + string.Join(" ", models) : ""));

            // ---- the models: each as near and further off, turned the right way, solid but for its leaves
            {
                var ids = Standing.Ids.Where(i => !i.EndsWith("_mid") && i != DeepDoor.Way).ToList();   /* the old tunnel is a piece of its station: nobody sees it from further off */
                var none = ids.Where(i => !Standing.Has(i + "_mid")).ToList(); Say(ids.Count >= 15 && none.Count == 0, $"{ids.Count} models of the land, each with one for further off{(none.Count > 0 ? "; not: " + string.Join(", ", none) : "")}");
                Bounds Of(GameObject g, bool solid) { var b = new Bounds(); bool any = false; if (solid) { foreach (var c in g.GetComponentsInChildren<MeshCollider>()) if (c.sharedMesh != null) { if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds); } } else foreach (var r in g.GetComponentsInChildren<MeshRenderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); } return b; }
                var here = new GameObject("models seen").transform; here.position = new Vector3(0, 400, 0); foreach (var id in ids)
                {
                    var w = System.Diagnostics.Stopwatch.StartNew(); var g = Standing.Put(id, here); if (g == null) { Say(false, id + " can't be put"); continue; } float ms = (float)w.Elapsed.TotalMilliseconds; yield return null; Physics.SyncTransforms(); var a = Of(g, false); var s = Of(g, true); int mats = g.GetComponentsInChildren<MeshRenderer>().Sum(r => r.sharedMaterials.Length); bool off = g.GetComponentsInChildren<BoxCollider>().Length > 0;
                    float foot = a.min.y - 400, top = a.max.y - 400; Say(!off && s.size.y > a.size.y * 0.3f && (id == "way_sign_arm" || id == "sea_ferry" || foot < -0.35f), $"{id}: {a.size.x:0.0} x {a.size.y:0.0} x {a.size.z:0.0} m, foot {foot:0.00}, top {top:0.0}, solid {s.size.x:0.0} x {s.size.y:0.0} x {s.size.z:0.0}, {mats} paints, put there in {ms:0} ms"); Destroy(g);
                }
                Destroy(here.gameObject);
                // (an arm's point looks along its way; a ferry's wheel is before her house and her stern behind; a board looks at whoever comes from the shore)
                var signs = FindObjectsByType<WaySign>(FindObjectsSortMode.None); int wrong = 0; foreach (var q in signs) foreach (var a in q.sign.arms) { var arm = q.transform.Find("arm: " + a.name); if (arm == null) { wrong++; continue; } var mid = Vector3.zero; int k = 0; foreach (var r in arm.GetComponentsInChildren<MeshRenderer>()) if (r.GetComponent<TextMesh>() == null) { mid += r.bounds.center - arm.position; k++; } if (k == 0 || Vector3.Dot((mid / k).normalized, new Vector3(a.way.x, 0, a.way.y)) < 0.95f) wrong++; } Say(signs.Length > 0 && wrong == 0, $"{signs.Length} signposts, {signs.Sum(q => q.sign.arms.Count)} arms, {wrong} of them pointing another way");
                var ship = Town.Round.All.FirstOrDefault(r => r.Ship); Transform wheel = ship == null ? null : ship.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.EndsWith("__wheel")); if (wheel == null) Say(false, "the ferry has a wheel"); else { var at = ship.transform.InverseTransformPoint(wheel.GetComponent<Renderer>().bounds.center); var all_ = Of(ship.gameObject, false); Say(Mathf.Abs(at.z - 1.3f) < 0.15f && Mathf.Abs(at.x) < 0.1f && Mathf.Abs(at.y - 2.07f) < 0.15f, $"the ferry's wheel is at {at:0.00} on her, before the helmsman; she is {Mathf.Max(all_.size.x, all_.size.z):0.0} m long"); }
                int piers = SeaLines.All.Sum(l => l.piers.Count), sunk = 0; string where = ""; foreach (var b in FerryBoard.All) { var p = b.transform.position; float g = Ground.Field.At(p.x, p.z); bool on = Mathf.Abs(p.y - g) < 0.35f || Mathf.Abs(p.y - Town.TownPlan.Street) < 0.02f; if (!on) { sunk++; where += $" {b.pier.stop} {p.y - g:0.00}"; } } var rows = FerryBoard.All.Select(b => b.Rows()).ToList(); Say(FerryBoard.All.Count == piers && sunk == 0 && rows.All(r => r.Count > 1), $"{FerryBoard.All.Count} boards at {piers} piers, {sunk} off the ground{where}; the first says: {string.Join(" | ", rows.FirstOrDefault() ?? new List<string>())}");
                foreach (var b in FerryBoard.All.Take(3)) { var c = b.GetComponentsInChildren<TextMesh>(); var clock = b.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.EndsWith("at_clock")); Say(c.Length >= 5 && clock != null && Vector3.Dot(clock.position - b.transform.position, b.transform.forward) > 0.02f, $"{b.pier.stop}: its clock and words on the side that looks at the shore ({c.Length} rows, clock {(clock == null ? -1 : Vector3.Dot(clock.position - b.transform.position, b.transform.forward)):0.00} m before it)"); }
            }

            // ---- left there as a player does it
            var hands = Hands.Instance; IEnumerator Take(string id) { var at = me.EyePoint + me.transform.forward * 0.45f - Vector3.up * 0.4f; string key = HouseLayout.NewKey(false); HouseLayout.Apply(new HouseLayout.State { key = key, id = id, present = true, pos = at, rot = Quaternion.identity }, true); yield return null; if (Placed.All.TryGetValue(key, out var p)) hands.ComeToHand(p); yield return new WaitForSeconds(0.8f); }
            RaycastHit hit = default; IEnumerator Stand(Shrines.Shrine s) { var front = s.at + Quaternion.Euler(0, s.yaw, 0) * Vector3.forward * 1.5f; Ground.FirmNow(front); front.y = Ground.Field.At(front.x, front.z) + 0.1f; me.Warp(front); yield return new WaitForSeconds(1.6f); }
            bool Point(Shrines.Shrine s) { hit = default; foreach (var h in Physics.RaycastAll(me.EyePoint, (s.at + Vector3.up * 0.8f - me.EyePoint).normalized, 3.5f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance)) if (!h.collider.transform.IsChildOf(me.transform) && h.collider.GetComponentInParent<Placed>() == null) { hit = h; break; } return hit.collider != null && hit.collider.GetComponentInParent<ShrineSpot>() != null; }
            var kiln = way.First(s => s.maker == Makers.Kiln); yield return Stand(kiln); Say(Point(kiln), $"I stand before {kiln.name} and look at {(hit.collider != null ? hit.collider.name : "nothing")}"); var spot = hit.collider != null ? hit.collider.GetComponentInParent<ShrineSpot>() : null; if (spot == null) { Done(); yield break; }
            Say(Finds.All.Any(p => p.name == kiln.name), "it is one of the places to find"); yield return Take("food_banana"); string word = spot.Word(me); me.UseHit(hit); yield return null; Say(hands.Held != null && word == "read" && Gifts.Carried(out _) == null, $"a banana is not for the Kiln: \"{me.LastUseSaid}\"");
            { var h = hands.Held; if (h != null) { hands.Unhand(); var st = HouseLayout.Current(h.key); st.present = false; HouseLayout.Apply(st, true); } } yield return Take("food_bread"); word = spot.Word(me); string breadKey = hands.Held != null ? hands.Held.key : ""; me.UseHit(hit); yield return new WaitForSeconds(0.3f);
            Say(hands.Held == null && !Placed.All.ContainsKey(breadKey) && Shrines.At(kiln).Count() == 1 && spot.Shown == 1, $"a loaf is: \"{word}\", \"{me.LastUseSaid}\"; {Shrines.At(kiln).Count()} lies there, {spot.Shown} to be seen"); Say(Gifts.Mine(Makers.Kiln) && Gifts.Carried(out float min) == Makers.Kiln && min > 58 && min <= 60, "and I carry the Kiln's gift for an hour"); Say(Finds.Has(Finds.All.First(p => p.name == kiln.name)), "the shrine is on my map now");
            Say(Gifts.Fire(me.transform.position) == 2f && Gifts.Fire(me.transform.position + Vector3.right * 30) == 1f, $"my fire is twice as quick where I stand ({Gifts.Fire(me.transform.position)}), not elsewhere ({Gifts.Fire(me.transform.position + Vector3.right * 30)})");
            // ---- the other player sees it
            { float wait = Time.time + 90; while (net != null && net.InRoom && !net.Others.Any() && Time.time < wait) yield return null; }
            if (net != null && net.Others.Any()) { for (int k = 0; k < 40 && said != "seen"; k++) { net.SendEnvelope(NetGame.Everyone, "shrinetest", $"left {kiln.id} {Sum()}"); yield return Hear("seen", 5); } Say(said == "seen", "the other player has looked"); } else Say(false, "nobody else came");
            word = spot.Word(me); me.UseHit(hit); yield return new WaitForSeconds(0.6f); Say(hands.Held != null && hands.Held.catalogueId == "food_bread" && !Shrines.At(kiln).Any() && Gifts.Carried(out _) == null && spot.Shown == 0, $"\"{word}\": \"{me.LastUseSaid}\", the loaf is in my hand again ({(hands.Held != null ? hands.Held.catalogueId : "nothing")}) and the gift is gone"); net?.SendEnvelope(NetGame.Everyone, "shrinetest", "back"); yield return new WaitForSeconds(6);
            // ---- the story cut into them
            {
                var cut = way.Select(q => Telling.Of(q)).ToList(); var (have, lines) = Telling.Count(); int twice = cut.Count - cut.Select(v => v == null ? 0 : v.n).Distinct().Count(); Say(cut.All(v => v != null) && way.All(q => Telling.Of(q).maker == q.maker) && Shrines.All.Where(q => q.seat).All(q => Telling.Words(q) != null), $"every shrine has its line of the story: {cut.Count} shrines, {twice} say what another says already; {lines} lines to find; by Maker {string.Join(", ", Makers.All.Select(m => m.id + " " + way.Count(q => q.maker == m)))}");
                var h = hands.Held; if (h != null) { hands.Unhand(); var st = HouseLayout.Current(h.key); st.present = false; HouseLayout.Apply(st, true); } yield return null; int was = have; me.UseHit(hit); yield return null; var (now, _) = Telling.Count(); string page = UI.HelpBook.Get("telling")?.body ?? ""; Say(now == was + 1 && me.LastUseSaid.Contains(Telling.Words(kiln)) && page.Contains(Telling.Words(kiln)) && page.Contains("not read yet"), $"read with empty hands: \"{me.LastUseSaid}\"; {now} of {lines} in the Telling"); me.UseHit(hit); yield return null; Say(Telling.Count().have == now, "read again it is not counted twice"); yield return Take("food_bread");
            }
            // ---- until the day turns
            me.UseHit(hit); yield return null; int lay = Shrines.At(kiln).Count(); Makers.TestLater = 3600; yield return new WaitForSeconds(1); Say(lay == 1 && !Shrines.At(kiln).Any() && spot.Shown == 0, $"left again ({lay}); the next day the shelf is empty ({Shrines.At(kiln).Count()}, {spot.Shown} to be seen)"); Makers.TestLater = 0; Gather.Skew += 3700; yield return new WaitForSeconds(0.5f); Say(Gifts.Carried(out _) == null, "and after an hour the gift is over"); Gather.Skew -= 3700;

            // ---- what each does
            { var s = way.First(q => q.maker == Makers.Rain); yield return Stand(s); net?.SpeakAloud("la la la, rain on the leaves", 2); float w = Time.time + 6; while (!Gifts.Mine(Makers.Rain) && Time.time < w) yield return null; Say(Gifts.Mine(Makers.Rain), $"a song at {s.name} is enough"); int had = Inventory.Count; Wild.Spot? some = null; for (int j = 100; j > 1 && some == null; j -= 3) for (int i = 100; i > 1 && some == null; i -= 3) foreach (var q in Wild.InNow(i, j)) if (Gather.Ripe(q)) { some = q; break; } if (some != null) { Gather.Pick(some.Value, true); Say(Inventory.Count == had + 1 && Inventory.All.Last().id == some.Value.Sort.item, $"with Rain's gift what I pick comes double: {some.Value.Sort.name}"); if (Inventory.Count > had) Inventory.Remove(Inventory.Count - 1); } }
            {
                Vector3 deep = default; var rnd = new System.Random(5); for (int k = 0; k < 300000 && deep == default; k++) { float x = BigLand.OldX + 200 + (float)rnd.NextDouble() * 9800, z = BigLand.OldZ + 200 + (float)rnd.NextDouble() * 9800; var p = new Vector3(x, BigLand.At(x, z), z); if (BigLand.CoverAt(x, z).x > 0.9f && Gifts.DeepSnow(p) > 0.95f && Mathf.Abs(BigLand.At(x + 6, z) - p.y) + Mathf.Abs(BigLand.At(x, z + 12) - p.y) < 1.2f && Flora.Ready) deep = p; }
                IEnumerator Walk(Action<float> got) { Ground.FirmNow(deep); me.Warp(deep + Vector3.up * 0.15f); me.SetLook(0, 0); yield return new WaitForSeconds(1); var from = me.transform.position; float t = Time.time; me.aiDriven = true; me.aiMove = new Vector3(0, 0, 3f); yield return new WaitForSeconds(2.5f); me.aiMove = Vector3.zero; me.aiDriven = false; var to = me.transform.position; to.y = from.y; got((to - from).magnitude / (Time.time - t)); }
                float a = 0, b = 0, c = 0; Gifts.Give(Makers.Tide); yield return Walk(v => a = v); Gifts.Give(Makers.Hoar); yield return Walk(v => b = v); Gifts.Give(Makers.Wanderer); Makers.TestDay = 0; var home = me.transform.position; yield return Walk(v => c = v); Makers.TestDay = -1; Say(deep != default && a > 0.5f && a < b * 0.85f && b > 1.5f, $"deep snow at {deep}: {a:0.00} m/s, with warm feet {b:0.00}"); Say(c > a * 1.03f, $"with the Wanderer's wind {c:0.00}");
            }
            { Gifts.Give(Makers.Deep); var q = Finds.All.Where(p => !Finds.Has(p)).OrderBy(p => p.kind == Finds.Kind.Seat ? 0 : 1).First(); var by = q.at + new Vector3(260, 0, 0); by.y = BigLand.At(by.x, by.z) + 0.2f; Ground.FirmNow(by); me.Warp(by); yield return new WaitForSeconds(1.5f); float off = Shrines.HumAt is Vector3 h ? new Vector2(h.x - me.transform.position.x, h.z - me.transform.position.z).magnitude : -1; Say(off >= 0 && off < 300, $"the Deep hums for something {off:0} m off, by {q.name}"); }
            { Gifts.Give(Makers.Lamp); DayCycle.TestMinute = 50; DayCycle.On = true; var moods = FindFirstObjectByType<MoodController>(); if (moods != null) moods.Set("auto"); float w = Time.time + 9; while (Gifts.Sight < 1.2f && Time.time < w) yield return null; float lit = Gifts.Sight; Debug.Log($"[ShrineTest] sight {lit:0.00} at minute 50 (night share {(Weather.One != null ? Weather.One.Night : -1):0.00})"); DayCycle.TestMinute = -1; Say(lit > 1f, $"the Lamp's sight by night: {lit:0.0} stops"); }
            // ---- whose day it is, in the sky
            {
                float Mean(int day, BigLand.Kind k, Func<Weather.Sky, float> of) { Makers.TestDay = day; float sum = 0; int n = 0; for (int i = 0; i < 60000 && n < 240; i++) { float x = BigLand.OldX + 100 + (i * 97) % 10000, z = BigLand.OldZ + 100 + (i * 61) % 10000; if (BigLand.KindOf(x, z) != k || BigLand.Own(x, z) > 0.05f) continue; n++; sum += of(Weather.At(new Vector3(x, BigLand.At(x, z), z), 0, 9000 + i * 37)); } Makers.TestDay = -1; return n > 0 ? sum / n : -1; }
                float s0 = Mean(7, BigLand.Kind.frost, s => s.snow), s1 = Mean(0, BigLand.Kind.frost, s => s.snow), s2 = Mean(1, BigLand.Kind.frost, s => s.snow), r0 = Mean(7, BigLand.Kind.jungle, s => s.rain), r1 = Mean(2, BigLand.Kind.jungle, s => s.rain), m0 = Mean(7, BigLand.Kind.marsh, s => s.mist), m1 = Mean(6, BigLand.Kind.marsh, s => s.mist); Say(s1 > s0 * 1.15f && s2 < s0 * 0.5f && r1 > r0 * 1.3f && m1 > m0 * 1.2f, $"snow in the Teeth {s0:0.00} on another day, {s1:0.00} on Hoarday, {s2:0.00} on Lampday; rain in the Steam {r0:0.00} and {r1:0.00} on Rainday; mist on the Fen {m0:0.00} and {m1:0.00} on Deepday");
                Say(Makers.Of(0) != null && Enumerable.Range(0, 8).Select(d => Makers.Of(d * 3600.0 + 3500).index).Distinct().Count() == 8, "eight days in the week: " + string.Join(", ", Enumerable.Range(0, 8).Select(d => Makers.Of(d * 3600.0 + 3500).day)) + $"; today is {Makers.Today.day}");
            }
            Done();
        }
    }
}
