using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>-tg-shipfighttest host|guest [only=ships,fair,hand,crew,folk,harm,sink,merchant,cost,guest]: cannons, harm and merchants, silent, nothing saved. Who may be fired on; a gun loaded, aimed and fired with the keys a person has; a
    /// side of guns by the crew, one after another and never quick; water, planks, pumps, masts; going down and lying at the dock again; a merchant's whole life; and with a
    /// guest: what the guest sees, and a guest's own shot. Every part begins with two whole ships of its own accord, so any of them can run alone; one that breaks is said and the next goes on. Lines "[Fights] ok:" and "[Fights] WRONG:", then "[Fights] done".</summary>
    public class ShipFightTest : MonoBehaviour
    {
        static string Role() { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-tg-shipfighttest"); return i < 0 ? null : i + 1 < a.Length && !a[i + 1].StartsWith("-") ? a[i + 1] : "host"; }
        public static bool On => Role() != null;
        static void Log(string s) => Debug.Log("[Fights] " + s); int _wrong; void Check(bool ok, string what) { if (!ok) _wrong++; Log((ok ? "ok: " : "WRONG: ") + what); }
        static IEnumerator Until(Func<bool> yes, float most) { float t = Time.time + most; while (!yes() && Time.time < t) yield return null; }
        FirstPersonController _me; Vector3 _sea; bool _guest;

        IEnumerator Start()
        { if (UnityEngine.InputSystem.Mouse.current == null) UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();      // (a headless game has none, and then no key reaches the player)
            HouseLayout.SaveEnabled = false; Merchants.Off = true; string role = Role(); _guest = role == "guest"; yield return new WaitForSeconds(4); float t = Time.time + 240; while (Time.time < t && (!Town.Town.Ready || Media.Radio.LocalPlayer() == null || !ShipChart.Draw())) yield return new WaitForSeconds(0.5f);
            _me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true; if (_me == null) { Log("WRONG: nobody to play with"); Log("done"); yield break; } _me.scripted = true; if (ShipPlan.Get("galleon") == null || ShipPlan.Get("brig") == null) { Log("WRONG: no plan of the galleon or the brig in this build"); Log("done"); yield break; }
            if (_guest) yield return Run("guest", Guest()); else
            {
                var parts = new (string id, Func<IEnumerator> run)[] { ("ships", Ships), ("fair", Fair), ("hand", Hand), ("crew", Crew), ("folk", Folk), ("harm", Harm), ("sink", Sink), ("merchant", Merchant), ("cost", Cost), ("guest", WithGuest) };
                foreach (var o in Only) if (parts.All(q => q.id != o)) Check(false, $"there is no part called {o}"); yield return Run("the sea", Sea()); if (_ready) foreach (var q in parts) if (Only.Count > 0 ? Only.Contains(q.id) : q.id != "cost" || Environment.GetCommandLineArgs().Contains("-tg-shipcost")) { Log("-- " + q.id); yield return Run(q.id, q.run()); }
            }
            Log(_guest ? $"guest done, {_wrong} wrong" : $"done, {_wrong} wrong");
        }

        static HashSet<string> _only; static HashSet<string> Only { get { if (_only == null) { var a = Environment.GetCommandLineArgs().FirstOrDefault(q => q.StartsWith("only=")); _only = new HashSet<string>(a == null ? new string[0] : a.Substring(5).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)); } return _only; } }

        /// <summary>One part, and every part inside it, stepped from here: whatever breaks at any depth is caught, said with where it was, and the test goes on with the next part.</summary>
        IEnumerator Run(string part, IEnumerator body)
        {
            var stack = new Stack<IEnumerator>(); stack.Push(body); while (stack.Count > 0)
            {
                object now = null; bool wait = false; try { var top = stack.Peek(); if (!top.MoveNext()) stack.Pop(); else if (top.Current is IEnumerator inner && !(inner is CustomYieldInstruction)) stack.Push(inner); else { now = top.Current; wait = true; } }
                catch (Exception e) { Broke(part, e); break; } if (wait) yield return now;
            }
            try { _after?.Invoke(); } catch (Exception e) { Broke(part + " (tidying)", e); } _after = null;
        }
        void Broke(string part, Exception e) { _wrong++; Log($"WRONG: {part} broke: {e.GetType().Name} {e.Message} | " + string.Join(" | ", (e.StackTrace ?? "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && !l.Contains("ThrowHelper")).Take(5))); }
        Action _after; bool _ready;

        /// <summary>A wide piece of deep sea, far from any harbor.</summary>
        static Vector3 OpenSea()
        {
            Vector3 best = new Vector3(0, 0, 0); float bs = -1; for (float x = -7000; x <= 7000; x += 700) for (float z = -7000; z <= 7000; z += 700) { float least = 99; for (int k = 0; k < 12; k++) { var o = Quaternion.Euler(0, k * 30, 0) * Vector3.forward * (k % 2 == 0 ? 900 : 450); least = Mathf.Min(least, ShipChart.Least(x + o.x, z + o.z)); } if (ShipHarbor.Near(new Vector3(x, 0, z), 1500) != null) least = 0; if (least > bs) { bs = least; best = new Vector3(x, 0, z); } } Log($"open sea at {best.x:0}, {best.z:0}, at least {bs:0} m deep"); return best;
        }
        static Ship New(string plan, string who, Vector3 at, float yaw) { var s = ShipBook.New(plan, who, ShipHarbor.All[0].id); if (s == null) return null; s.harbor = null; s.anchored = true; s.x = at.x; s.z = at.z; s.yaw = yaw; ShipBook.Remake(s); var ship = Ship.Of(s.key); ship.PutAt(at, yaw); return ship; }
        /// <summary>Looks where a ball has to go to strike that ship.</summary>
        void AimAt(Ship s, Ship.Gun g, Ship at, int n) { s.Muzzle(g, out var m, out _); var k = ShipGuns.Shot(g.shot); ShipGuns.Solve(m, at.AimSpot(n, k), at.Velocity - s.Velocity, g.K.speed * k.speed, out var d, out _); _me.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Asin(d.y) * Mathf.Rad2Deg); }

        /// <summary>Loads (if need be), aims and fires one gun with the keys: hold, let go, hold...</summary>
        IEnumerator ByHand(Ship s, Ship.Gun g, Ship at, Action<float> took)
        {
            _me.TakeSpot(g.spot); float t0 = -1; byte was = 255; float till = Time.time + 25; while (Time.time < till)
            {
                AimAt(s, g, at, 1); if (g.stage < 3) { if (t0 < 0) t0 = Time.time; if (was != g.stage) { was = g.stage; yield return null; yield return null; continue; } Controls.Press("fire"); yield return null; continue; }
                if (t0 > 0) { took(Time.time - t0); t0 = -2; } if (g.Ready && Mathf.Abs(g.yaw - g.wantYaw) < 0.3f && Mathf.Abs(g.pitch - g.wantPitch) < 0.2f) { yield return null; yield return null; Controls.Press("fire"); yield return null; yield return null; if (g.stage == 0) break; } else yield return null;
            }
        }

        // the two ships every part uses: a galleon of mine and somebody's brig. A ship that went down is made anew by the book (or is gone), so they are asked for again before every part.
        Ship a, b; string _ka, _kb; Vector3 mid;
        Ship Whole(string plan, string who, ref string key, Vector3 at)
        {
            var s = key == null ? null : Ship.Of(key); if (s == null) { if (key != null) Log($"{key} is gone: another {plan}"); s = New(plan, who, at, 0); if (s == null) return null; key = s.key; }
            if (s.Grappled != null) s.GunOrder("cast hooks"); s.state.harbor = null; s.state.anchored = true; s.state.crew = 0; s.Mend(); s.SetSails(0); s.PutAt(at, 0); foreach (var g in s.guns) { g.stage = 3; g.work = 0; g.shot = "round"; g.kicked = g.ports = false; } return s;
        }
        /// <summary>Both ships whole, loaded, at anchor 170 m apart in the open sea, nobody hired, both under the black flag; and I aboard the galleon, or swimming a little way off.</summary>
        IEnumerator Fresh(bool aboard)
        {
            ShipFolk.ForTest = false; if (_me.Aboard != null) { _me.LeaveSpot(); _me.Overboard(mid + new Vector3(40, 0, 40)); yield return null; } a = Whole("galleon", ShipBook.Me, ref _ka, mid); b = Whole("brig", "Somebody", ref _kb, mid + new Vector3(170, 0, 0)); if (a == null || b == null) throw new Exception("no two ships to be had"); Flags(true, true); yield return new WaitForSeconds(1);
            if (aboard) { Check(_me.Board(a, -1), "aboard the galleon"); yield return new WaitForSeconds(0.5f); }
        }
        void Flags(bool x, bool y) { a.state.blackFlag = x; b.state.blackFlag = y; a.FlagForTest(); b.FlagForTest(); }

        IEnumerator Sea()
        {
            _sea = OpenSea(); mid = _sea + new Vector3(0, 0, 500); foreach (var (id, off) in new[] { ("test_a", new Vector3(-520, 0, 0)), ("test_b", new Vector3(520, 0, 0)) }) { var p = _sea + off; ShipHarbor.All.Insert(0, new ShipHarbor { id = id, name = "Test " + id, kind = "isle", at = new[] { p.x, Ship.World_Sea, p.z }, berths = new List<ShipHarbor.BerthSpot> { new ShipHarbor.BerthSpot { at = new[] { p.x, Ship.World_Sea, p.z }, yaw = 0, size = "galleon" }, new ShipHarbor.BerthSpot { at = new[] { p.x + 30, Ship.World_Sea, p.z }, yaw = 0, size = "galleon" } }, makes = new List<string> { "apples", "spices" }, wants = new List<string> { "socks" } }); }
            foreach (var k in Ship.All.ToList()) Log("already there: " + k.key); yield return Fresh(false); Check(true, "two ships put to sea"); _ready = true;
        }

        IEnumerator Ships()
        {
            yield return Fresh(false); Check(ShipGuns.Kinds.All(k => Resources.Load<GameObject>("Ships/parts/cannon_" + k.id) != null), "a model for each of the " + ShipGuns.Kinds.Count + " kinds of cannon"); Check(a.guns.Count(g => !g.None) == a.plan.cannons.Count && a.guns.All(g => a.plan.Floor(a.spots[g.spot].at.x, a.spots[g.spot].at.y, a.spots[g.spot].at.z, out _)), $"{a.guns.Count} cannons on the galleon, {b.guns.Count} on the brig, and a floor to stand on behind every one");
            foreach (var s in new[] { a, b }) { int bad = 0; string first = null; foreach (var g in s.guns) { var gang = s.plan.Of("gangway").First().At; if (ShipPath.Find(s, gang, s.spots[g.spot].at) == null) { bad++; first = first ?? g.c.id; } } foreach (var h in s.plan.holes) { var gang = s.plan.Of("gangway").First().At; var to = s.HoleIn(h.id); if (Reach(s, gang, to) == null) { bad++; first = first ?? h.id; } } int lids = 0, astray = 0; foreach (var g in s.guns) if (g.lid != null) { lids++; var l = s.transform.InverseTransformPoint(g.lid.position); if (Mathf.Abs(l.z - g.c.at[2]) > 1.2f || l.x * g.c.at[0] < 0) astray++; } Check(lids > 0 && astray == 0, $"{s.plan.id}: the drawn ship lies as her marks do, bow for bow ({astray} of {lids} port lids aren't at their guns)"); Check(bad == 0, $"{s.plan.id}: a way on foot from the gangway to every gun and every hole{(bad > 0 ? $" but {bad} (first {first})" : "")}"); }
        }

        // who may be fired on
        IEnumerator Fair()
        {
            yield return Fresh(false); Flags(false, false); Check(!ShipFights.Fair(a, b), "no black flags: not fair"); Flags(true, false); Check(!ShipFights.Fair(a, b) && !ShipFights.Fair(b, a), "only one of two friends flies it: not fair, either way"); Flags(true, true); Check(ShipFights.Fair(a, b) && ShipFights.Fair(b, a), "both fly it: fair");
            b.state.harbor = "test_a"; Check(!ShipFights.Fair(a, b), "one lies in a harbor: not fair"); b.state.harbor = null; b.GunOrder("flag own"); yield return null; yield return null; Check(ShipFights.Fair(a, b) && b.FlagLeft > 40, $"the flag comes down: still fair for {b.FlagLeft:0} s more"); yield return new WaitForSeconds(3); b.FlagForTest(); Check(!ShipFights.Fair(a, b), "and after that no more");
        }

        // a gun by hand
        IEnumerator Hand()
        {
            yield return Fresh(true); var gun = a.guns.Where(g => g.Side == "starboard" && !g.None).OrderBy(g => Mathf.Abs(g.c.at[2])).First(); gun.stage = 0; float took = 0; int struck = ShipShot.Struck; yield return ByHand(a, gun, b, x => took = x); Check(took > 4.5f && took < 8f, $"loaded by hand in {took:0.0} s"); Check(gun.stage == 0 && ShipShot.Flying.Count > 0, "fired: a ball in the air"); Check(gun.kicked || gun.run < 0.95f, "she runs in when she fires");
            yield return Until(() => ShipShot.Flying.Count == 0, 12); Check(ShipShot.Struck == struck + 1, $"it struck the brig (hull {b.state.hull:0.00}, holes {b.state.holes.Count}, torn {b.state.torn.Count})"); Check(GunSounds.Made == 0, "no sound was made in this game");
            // ---- what is not fair does nothing
            Flags(true, false); float hull = b.state.hull; int holes = b.state.holes.Count, no = ShipShot.Refused; gun.stage = 3; gun.kicked = false; yield return ByHand(a, gun, b, _ => { }); yield return Until(() => ShipShot.Flying.Count == 0, 12); Check(b.state.hull == hull && b.state.holes.Count == holes && ShipShot.Refused > no, "the same shot at one who doesn't fly the black flag does no harm");
            int thuds = ShipShot.Splashes; gun.stage = 3; ShipShot.Launch(0xfffff1, a, gun, "round", "iron", mid + new Vector3(12, 6, 0), new Vector3(20, 10, -60), true); yield return Until(() => ShipShot.Flying.Count == 0, 12); Check(ShipShot.Splashes == thuds + 1, "a ball that strikes nothing splashes into the sea");
            Check(ShipShot.Decide(0, 12345, a.key, b, "hull", "", Vector3.zero) == null && b.state.hull == hull, "a hit nobody fired is not believed"); a.state.harbor = "test_a"; gun.stage = 3; gun.shot = "round"; Check(!a.Fire(gun, false, out var why) && why != null, "no firing a ball in a harbor: " + why); gun.shot = "salute"; Check(a.Fire(gun, false, out _) && ShipShot.Flying.Count == 0, "but a salute, which is only smoke"); a.state.harbor = null; gun.shot = "round";
        }

        // the crew fires a side
        IEnumerator Crew()
        {
            yield return Fresh(true); a.state.crew = 14; foreach (var g in a.guns) { g.stage = 3; g.kicked = false; g.shot = "round"; } var times = new List<float>(); int n0 = a.guns.Count(g => g.Side == "starboard" && !g.None); string said = a.GunOrder("fire starboard"); Log("the crew says: " + said); var had = a.guns.ToDictionary(g => g, g => g.puffed); float lean = 0, till = Time.time + 25; int struck = ShipShot.Struck; while (Time.time < till && (a.Firing || times.Count == 0)) { foreach (var g in a.guns) if (g.puffed != had[g]) { had[g] = g.puffed; times.Add(g.puffed); } lean = Mathf.Max(lean, Mathf.Abs(a.Shudder)); yield return null; }
            times.Sort(); float least = 99; for (int i = 1; i < times.Count; i++) least = Mathf.Min(least, times[i] - times[i - 1]); Check(times.Count >= n0 * 0.8f, $"{times.Count} of {n0} guns fired on the order"); Check(least > 0.35f, $"one after another, never closer than {least:0.00} s"); yield return new WaitForSeconds(3); lean = Mathf.Max(lean, Mathf.Abs(a.Shudder)); Check(lean > 0.01f && lean < 1.6f, $"the ship leans from it by {lean:0.00}° at most, slowly"); Check(ShipSmoke.Quickest() < 0.8f, $"no puff of smoke changes faster than {ShipSmoke.Quickest():0.00} of full in a second");
            yield return Until(() => ShipShot.Flying.Count == 0, 10); Check(ShipShot.Struck - struck >= times.Count / 4, $"{ShipShot.Struck - struck} of them struck the brig: hull {b.state.hull:0.00}, {b.state.holes.Count} holes"); float t0 = Time.time; yield return Until(() => a.guns.All(g => g.None || g.stage == 3), 120); Check(a.guns.All(g => g.None || g.stage == 3), $"the crew has loaded again after {Time.time - t0:0} s");
        }

        // her people (walked, not drawn)
        IEnumerator Folk()
        {
            yield return Fresh(true); ShipFolk.ForTest = true; a.state.crew = 10; a.HandsPatch = a.HandsPump = 0; yield return Until(() => a.Folk != null && a.Folk.Hands.Count == ShipFolk.Most, 20); Check(a.Folk != null && a.Folk.Hands.Count == ShipFolk.Most, $"{a.Folk?.Hands.Count} of her crew about on deck"); if (a.Folk != null)
            {
                float off = 0; bool On(ShipFolk.Hand h) => a.plan.Floor(h.at.x, h.at.y, h.at.z, out float y, 0.8f) && Mathf.Abs(y - h.at.y) < 0.5f; bool At(string kind) => a.Folk.Hands.Any(h => h.Kind == kind && h.There); void Look() { foreach (var h in a.Folk.Hands) if (!On(h)) off += Time.deltaTime; }
                foreach (var g in a.guns) if (!g.None) { g.stage = 0; g.work = 0; } float end = Time.time + 60; while (Time.time < end && !At("gun")) { Look(); yield return null; } Check(At("gun"), "they come to the guns to load them"); foreach (var g in a.guns) { g.stage = 3; g.ports = false; }
                a.state.holes.Add(a.plan.holes.First(h => h.below).id); a.HandsPatch = 1; a.HandsPump = 1; bool patch = false, pump = false; end = Time.time + 60; while (Time.time < end && !(patch && pump)) { a.HandsPump = 1; patch |= At("patch"); pump |= At("pump"); if (!patch && a.state.holes.Count == 0) { a.state.holes.Add(a.plan.holes.First(h => h.below).id); a.HandsPatch = 1; } Look(); yield return null; } Check(patch, "one goes down to a hole with planks"); Check(pump, "one goes to the pump");
                a.HandsPatch = a.HandsPump = 0; a.state.holes.Clear(); a.Folk.Shake(a.Folk.Hands[0].at + Vector3.up); var fell = a.Folk.Hands[0].at; yield return new WaitForSeconds(1); Check((a.Folk.Hands[0].at - fell).magnitude < 0.05f, "a ball strikes near: they stumble"); a.state.anchored = false; a.SetSails(1); end = Time.time + 40; bool ropes = false; while (Time.time < end && !ropes) { ropes = At("halyard") || At("brace"); if (a.SailSet > 0.9f) a.SetSails(0); else if (a.SailSet < 0.1f) a.SetSails(1); Look(); yield return null; } Check(ropes, "sails ordered: they haul at the ropes"); a.SetSails(0); end = Time.time + 25; while (Time.time < end) { Look(); yield return null; } Check(off < 0.5f, $"and none of them ever walked where there is no floor ({off:0.0} s)"); a.state.anchored = true;
            }
        }

        // water, planks and pumps
        IEnumerator Harm()
        {
            yield return Fresh(true); var low = a.plan.holes.Where(h => h.below).Take(3).Select(h => h.id).ToList(); a.state.holes.AddRange(low); yield return new WaitForSeconds(6); float w1 = a.state.water; Check(w1 > 0.002f && a.Leaks(out int under) > 0 && under > 0, $"{low.Count} holes under water let in {w1 * 100:0.0}% in 6 s"); a.state.water = 0.4f; yield return new WaitForSeconds(9); Check(a.Settle > 0.2f && a.Slowed < 0.95f, $"with much water in her she lies {a.Settle:0.00} m deeper and keeps {a.Slowed * 100:0}% of her speed");
            string hole = low[0]; var way = Reach(a, _me.AboardAt, a.HoleIn(hole)); _me.PlaceAboard(way != null ? way[way.Count - 1] : a.HoleIn(hole)); yield return null; a.BeginPatch(hole); float t0 = Time.time; while (Time.time < t0 + 10 && a.state.holes.Contains(hole)) { Controls.Press("use"); yield return null; } Check(!a.state.holes.Contains(hole) && a.state.patched.Contains(hole), $"planks held to a hole for {Time.time - t0:0.0} s: it is shut");
            foreach (var h in a.state.holes.ToList()) a.Patch(h); yield return null; w1 = a.state.water; if (a.Pumps == 0) Check(false, "the galleon has no pumps"); else { _me.TakeSpot(a.PumpSpot(0)); t0 = Time.time; while (Time.time < t0 + 6) { Controls.Press("forward"); yield return null; } Check(a.state.water < w1 - 0.01f, $"six seconds at the pump: {w1 * 100:0.0}% to {a.state.water * 100:0.0}%"); _me.LeaveSpot(); }
            a.state.crew = 12; a.state.holes.Add(low[1]); a.state.patched.Remove(low[1]); Log(a.GunOrder("patch")); Log(a.GunOrder("pump")); yield return new WaitForSeconds(10); Check(a.state.holes.Count == 0 && a.HandsPump > 0, "the crew patches and pumps on an order"); 
            var mast = a.plan.masts[0]; int balls = 0; while (!a.state.fallen.Contains(mast.id) && balls++ < 40) a.Hurt("mast", mast.id, ShipPlan.V(mast.foot), ShipGuns.Of("iron"), ShipGuns.Shot("chain")); Check(balls >= 2 && balls < 12 && a.plan.sails.Where(s => s.mast == mast.id).All(s => a.SailWhole(s.id) == 0), $"a mast goes over the side after {balls} chain shots, and its sails with it"); int price = a.MendPrice; a.Mend(); Check(price > 0 && a.MendPrice == 0 && a.state.fallen.Count == 0, $"the shipyard mends it all for ¢{price}");
        }

        // down, and back again
        IEnumerator Sink()
        {
            yield return Fresh(true); ShipFolk.ForTest = true; var low = a.plan.holes.Where(h => h.below).Take(3).Select(h => h.id).ToList(); a.state.cargo.Add(new ShipState.Cargo { id = "spices", n = 20 }); a.state.look.paint = "plum"; a.state.look.guns[a.plan.cannons[0].id] = "bronze"; a.state.things.Add("none"); string key = a.key; a.state.crew = 0; a.state.holes.Add(low[0]); a.state.water = 0.9999f; int pumpAt = a.Pumps > 0 ? a.PumpSpot(0) : 0; _me.PlaceAboard(a.spots[pumpAt].at); yield return new WaitForSeconds(3); Check(a.Sinking && ShipFights.Said != null, "too much water: she goes down. " + ShipFights.Said); Check(_me.Aboard == a, "and nobody is thrown out of the hold: one can still climb up"); Check(ShipLoot.Afloat > 0, $"{ShipLoot.Afloat} crates float up"); a.state.crew = 6; _me.PlaceAboard(a.plan.Of("gangway").First().At); yield return new WaitForSeconds(4); Check(_me.Aboard == a, "there is time: a while later I still stand on her deck"); int crewed = a.Folk != null ? a.Folk.Hands.Count : 0;
            a.GoingForTest(0.7f); yield return Until(() => _me.Aboard == null, 15); Check(_me.Aboard == null, "then the sea takes her from under me"); Check(crewed > 0 && ShipFolk.Swimmers.Count > 0, $"{crewed} of her crew were aboard, {ShipFolk.Swimmers.Count} have jumped and swim"); a.state.crew = 0;  yield return new WaitForSeconds(2); Check(_me.Swimming && _me.transform.position.y > Ship.World_Sea - 3, $"and I am swimming (at {_me.transform.position.y - Ship.World_Sea:0.0} m)"); Check(Fly.Craft.Find("wreck:" + key) != null, "her small boat is there"); int fl = ShipLoot.Afloat; bool ok = false; ShipAsk.Send("fish", new JObject { ["id"] = 1 }, (o, s) => { ok = o; Log("fishing: " + s); }); Check(ok && ShipLoot.Afloat == fl - 1, "a crate fished out");
            if (Ship.Of(key) != null) Ship.Of(key).GoingForTest(1f); yield return new WaitForSeconds(1.5f); a = Ship.Of(key); Check(a != null && !a.Sinking && !string.IsNullOrEmpty(a.state.harbor) && a.state.water == 0 && a.state.hull == 1 && a.state.holes.Count == 0, $"she lies at {a?.state.harbor} again, whole"); if (a == null) yield break; Check(a.state.look.paint == "plum" && a.state.look.guns.Count == 1 && a.state.things.Count == 1 && a.state.cargo.Count == 0, "with her paint, her guns and her furniture; only the cargo is gone"); a.state.things.Clear();
        }

        // a merchant
        IEnumerator Merchant()
        {
            yield return Fresh(false); _after = () => Merchants.Testing = false; Merchants.Testing = true; Vector3 far = _sea + new Vector3(0, 0, -300); var trip = Merchants.Begin(far, "brig"); Check(trip != null && trip.ship != null && trip.ship.Merchant && trip.ship.state.cargo.Count > 0, $"a merchant sets out: {trip?.ship?.state.name}, {string.Join(", ", trip?.ship?.state.cargo.Select(c => c.n + " " + c.id) ?? new string[0])}"); if (trip == null || trip.ship == null) yield break; var m = trip.ship; trip.from = "test_a"; trip.to = "test_b"; trip.order = 0; var from0 = m.transform.position; yield return new WaitForSeconds(40); Check((m.transform.position - from0).magnitude > 15, $"she sails: {(m.transform.position - from0).magnitude:0} m in 40 s, {trip.doing}");
            a.state.harbor = null; a.state.anchored = false; a.PutAt(m.transform.position + new Vector3(150, 0, 0), m.Yaw); a.state.blackFlag = false; a.FlagForTest(); Check(!ShipFights.Fair(a, m), "without the black flag a merchant is left in peace"); a.state.blackFlag = true; a.FlagForTest(); Check(ShipFights.Fair(a, m) && !ShipFights.Fair(m, a), "with it she may be fired on; she doesn't begin"); ShipFights.Provoked(a, m); yield return new WaitForSeconds(3); Check(ShipFights.Fair(m, a) && trip.doing == "flees", "fired on, she turns away and may answer"); a.PutAt(m.transform.position + m.transform.right * 130, m.Yaw); int sh = ShipShot.Flying.Count; bool answered = false; float t0 = Time.time; while (Time.time < t0 + 40 && !answered) { answered = m.guns.Any(g => g.puffed > t0); ShipFights.Provoked(a, m); a.PutAt(m.transform.position + m.transform.right * 130, m.Yaw); yield return null; } Check(answered, "she fires back");
            int hits = 0; while (!Merchants.Struck(m) && hits++ < 60) { m.Hurt("hull", "", new Vector3(1, 0.5f, UnityEngine.Random.Range(-12f, 12f)), ShipGuns.Of("iron"), ShipGuns.Shot("round")); m.Hurt("sail", m.plan.sails[hits % m.plan.sails.Count].id, Vector3.zero, ShipGuns.Of("iron"), ShipGuns.Shot("chain")); yield return new WaitForSeconds(0.6f); } Check(Merchants.Struck(m) && hits > 2 && hits < 30, $"she strikes her colors after {hits} hits on hull and sail each");
            yield return new WaitForSeconds(3); a.state.crew = 0; a.SetSails(0); yield return Until(() => m.Speed < 1.2f, 90); a.PutAt(m.transform.position + m.transform.right * ((a.plan.beam + m.plan.beam) / 2 + 8), m.Yaw + 6); yield return new WaitForSeconds(0.5f); Log(a.GunOrder("grapple")); Check(a.Grappled == m && m.Grappled == a, "the hooks hold her"); yield return new WaitForSeconds(14); Check(ShipLoot.Gap(a, m) < 1.6f, $"she lies alongside, {ShipLoot.Gap(a, m):0.0} m off"); Check(ShipLoot.Crossing(a, m, out var la, out var lb), $"planks from {la} to {lb}");
            if (_me.Aboard == null) _me.Board(a, -1); _me.PlaceAboard(la); yield return null; _me.StepOver(m, lb); yield return null; Check(_me.Aboard == m, "I step across"); string good = m.state.cargo[0].id; int many = m.state.cargo[0].n, mine = ShipTrade.Count(a.state, good); ShipAsk.Send("unload", new JObject { ["ship"] = m.key, ["good"] = good }, (o, s) => Log("taking: " + s)); Check(ShipTrade.Count(a.state, good) == mine + many && ShipTrade.Count(m.state, good) == 0, $"{many} crates of {good} are in my hold"); double money = Wallet.Mine; m.state.look.more["purse"] = "40"; ShipAsk.Send("strongbox", new JObject { ["ship"] = m.key }, (o, s) => Log("strongbox: " + s)); Check(Math.Abs(Wallet.Mine - money - 40) < 0.01, "the strongbox pays"); a.state.crew = 6; int left = m.state.cargo.Sum(c => c.n); Log(a.GunOrder("plunder")); yield return new WaitForSeconds(12); Check(left == 0 || m.state.cargo.Sum(c => c.n) < left, "the crew carries the rest over");
            _me.StepOver(a, la); yield return null; Log(a.GunOrder("cast hooks")); Check(a.Grappled == null && m.Grappled == null, "cast off"); trip.struckAt = Time.time - 1000; trip.calm = -100; trip.robbed = true; yield return new WaitForSeconds(2); Check(!Merchants.Struck(m) && !trip.struck && m.Soundness > 0.4f, $"she patches herself up and goes on ({m.Soundness:0.00} sound)"); Check(trip.shy.ContainsKey(a.key), "and remembers that ship"); a.PutAt(_sea + new Vector3(-3000, 0, 0), 0); trip.shy.Clear(); trip.enemy = null; m.state.harbor = "test_b"; trip.stay = 0; yield return new WaitForSeconds(1.5f); Check(m.state.cargo.Sum(c => c.n) > 0 && m.state.hull == 1, "in port she is mended and laden again"); yield return Until(() => string.IsNullOrEmpty(m.state.harbor), 30); Check(string.IsNullOrEmpty(m.state.harbor), "and puts to sea again"); string mk = m.key; m.Sink(); yield return null; m.GoingForTest(1); yield return new WaitForSeconds(1.5f); Check(Ship.Of(mk) == null && Merchants.All.All(q => q.key != mk), "one that went down is gone from the book");
        }

        // with a guest
        IEnumerator WithGuest()
        {
            yield return Fresh(false); var net = NetGame.Instance; if (net == null || !net.InRoom) { Log("(no room: the net part was not tried)"); yield break; } yield return Until(() => net.Others.Any(), 60); if (!net.Others.Any()) { Check(false, "no guest came"); yield break; }
            yield return Fresh(false); b.Hurt("hull", "", new Vector3(-2, 0, 3), ShipGuns.Of("iron"), ShipGuns.Shot("round")); a.state.name = "Net"; b.state.name = "Target " + b.state.holes.Count + " " + b.state.hull.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture); ShipBook.Changed(a.state); ShipBook.Changed(b.state); foreach (var g in a.guns) { g.stage = 3; g.kicked = false; } a.TellGuns(); int struck = ShipShot.Struck; yield return Until(() => ShipShot.Struck > struck, 120); Check(ShipShot.Struck > struck, "the guest's own shot was believed and did harm"); yield return new WaitForSeconds(2); b.state.name = "Over " + b.state.holes.Count; ShipBook.Changed(b.state); yield return new WaitForSeconds(6);
        }
        static List<Vector3> Reach(Ship s, Vector3 from, Vector3 to) { foreach (float r in new[] { 0f, 0.6f, 1.2f, 1.8f }) for (int k = 0; k < (r == 0 ? 1 : 8); k++) for (int d = -1; d <= 2; d++) { var p = to + Quaternion.Euler(0, k * 45, 0) * Vector3.forward * r + Vector3.down * d * 0.6f; var w = ShipPath.Find(s, from, p); if (w != null) return w; } return null; }

        /// <summary>What it costs a frame, by the clock (there is no picture card in this game, so drawing isn't in it): two ships, then their crews walking, then a whole side of guns with its
        /// smoke, then bodies on the crews. Every stretch some seconds; the numbers are said, nothing is right or wrong about them.</summary>
        IEnumerator Cost()
        {
            yield return Fresh(false); int fps = Application.targetFrameRate, sync = QualitySettings.vSyncCount; _after = () => { ShipCost.End(); ShipFolk.ForTest = ShipFolk.BodiesForTest = false; Application.targetFrameRate = fps; QualitySettings.vSyncCount = sync; if (a != null) { a.Folk?.Away(); a.state.crew = 0; } if (b != null) { b.Folk?.Away(); b.state.crew = 0; } }; Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0; b.PutAt(mid + new Vector3(90, 0, 0), 0); yield return new WaitForSeconds(8);
            IEnumerator Measure(string what, float secs, Action each = null) { ShipCost.Begin(); int n = 0; float worst = 0, t0 = Time.realtimeSinceStartup, was = t0; int gc = GC.CollectionCount(0); while (Time.realtimeSinceStartup < t0 + secs) { each?.Invoke(); yield return null; ShipCost.Frame(); float now = Time.realtimeSinceStartup; worst = Mathf.Max(worst, now - was); was = now; n++; } string mine = ShipCost.End(); Log($"cost, {what}: whole frame {(was - t0) * 1000 / n:0.0} ms (worst {worst * 1000:0}), {n} frames, memory tidied {GC.CollectionCount(0) - gc} times; ours: {mine}"); }
            yield return Measure("two ships, nobody aboard", 8); ShipFolk.ForTest = true; a.state.crew = b.state.crew = 14; foreach (var s in new[] { a, b }) { var l = s.plan.holes.Where(h => h.below).Take(2).Select(h => h.id); s.state.holes.AddRange(l); s.HandsPatch = 2; s.HandsPump = 2; } yield return new WaitForSeconds(3); yield return Measure("and twelve of their crews at work", 8); a.Mend(); b.Mend();
            foreach (var g in a.guns) { g.stage = 3; g.shot = "round"; } string said = a.GunOrder("fire starboard"); Log("broadside: " + said); yield return Measure("and a whole side fired", 14); yield return Until(() => ShipShot.Flying.Count == 0, 10);
            // bodies: this game's own avatar, worn by everybody of the crew
            var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, "-tg-avatar"); string file = i >= 0 && i + 1 < args.Length ? args[i + 1] : null; if (file != null && System.IO.File.Exists(file))
            {
                var job = Restaurant.Looks.Register(file); yield return Until(() => job.IsCompleted, 30); string hash = job.IsCompleted ? job.Result : null; if (hash != null) { var f = new[] { hash }; ShipFolk.BodiesForTest = true; Action eye = () => { a.FacesForTest(f); b.FacesForTest(f); }; float till = Time.time + 60; while (Time.time < till && ShipFolk.BodiesNow < 6) { eye(); yield return null; } yield return new WaitForSeconds(3); Log($"{ShipFolk.BodiesNow} of them have bodies (those on the open deck)"); if (ShipFolk.BodiesNow > 0) yield return Measure("with bodies that move", 8, eye); else Log("(no bodies came: not measured)"); }
            }
            else Log("(no avatar file: bodies not measured)");
        }

        IEnumerator Guest()
        {
            Ship A() => Ship.All.Find(s => s.state.name == "Net"); Ship B() => Ship.All.Find(s => s.state.name != null && s.state.name.StartsWith("Target ")); yield return Until(() => A() != null && B() != null, 1300); var a = A(); var b = B(); Check(a != null && b != null, "the guest sees both ships"); if (a == null || b == null) yield break; yield return new WaitForSeconds(3); var n = b.state.name.Split(' '); Check(b.state.holes.Count.ToString() == n[1] && Mathf.Abs(b.state.hull - float.Parse(n[2], System.Globalization.CultureInfo.InvariantCulture)) < 0.01f, $"and her harm as the host has it: {b.state.holes.Count} holes, hull {b.state.hull:0.000}"); Check(a.guns.Count(g => g.stage == 3) > a.guns.Count / 2, "and how the guns stand");
            a.FlagForTest(); b.FlagForTest(); Check(_me.Board(a, -1), "the guest goes aboard"); yield return new WaitForSeconds(1.5f); var gun = a.guns.Where(g => g.Side == "starboard" && !g.None).OrderBy(g => Mathf.Abs(g.c.at[2])).First(); for (int i = 0; i < 4 && !b.state.name.StartsWith("Over"); i++) { yield return ByHand(a, gun, b, _ => { }); yield return Until(() => ShipShot.Flying.Count == 0, 12); yield return new WaitForSeconds(3); } yield return Until(() => b.state.name.StartsWith("Over"), 20); Check(b.state.name == "Over " + b.state.holes.Count, $"after the guest's shot both games have the same: {b.state.name}, {b.state.holes.Count} holes here"); Check(GunSounds.Made == 0, "no sound in the guest's game");
        }
    }
}
