using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.Player;
using Together.Wear;
using UnityEngine;

namespace Together.World
{
    /// <summary>What there is to do in the town under the sea: buying at the clams, holding one's breath, the red cap, furnishing an empty shell,
    /// finding the town, and swimming with a tail (that one needs an avatar).</summary>
    public partial class UndertowTest
    {
        static string MyName => NetGame.Instance != null ? NetGame.Instance.playerName : "Player";
        IEnumerator Things()
        {
            DayCycle.TestMinute = 24; if (Does("stalls")) yield return Stalls(); if (Does("air")) yield return Breath(); if (Does("cap")) yield return Cap(); if (Does("build")) yield return Furnish(); if (Does("found")) Found(); if (Does("tail")) yield return ATail();
        }
        void Hang(Vector3 eye) { _me.Warp(eye - Vector3.up * _me.eyeHeight); _me.aiMove = Vector3.zero; }
        void Look(Vector3 at) { var d = (at - (_me.head != null ? _me.head.position : _me.EyePoint)).normalized; _me.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Asin(Mathf.Clamp(d.y, -1, 1)) * Mathf.Rad2Deg); }
        static Bounds Box(Component c) { var r = c.GetComponentsInChildren<Renderer>(); var b = r.Length > 0 ? r[0].bounds : new Bounds(c.transform.position, Vector3.one * 0.1f); foreach (var x in r) b.Encapsulate(x.bounds); return b; }

        IEnumerator Stalls()
        {
            while (Inventory.Count > 0) Inventory.Remove(0); Hang(SeaTown.Market + new Vector3(0, 3, 8)); float t = Time.time; while (SeaTown.ForSale < 17 && Time.time - t < 60) yield return null; Say(SeaTown.ForSale == 17, $"{SeaTown.ForSale} things lie in the clams (17)");
            var goods = FindObjectsByType<SkyGood>(FindObjectsSortMode.None).Where(g => g.bag != null).ToList(); var clams = SeaTown.Told["clams"].Select(c => (at: SeaTown.At + new Vector3((float)c["p"][0], (float)c["p"][1], (float)c["p"][2]), way: new Vector3((float)c["way"][0], (float)c["way"][1], (float)c["way"][2]).normalized)).ToList(); int seen = 0; var from = new Dictionary<SkyGood, Vector3>();
            foreach (var g in goods)
            {
                var b = Box(g); var c = clams.OrderBy(q => (q.at - b.center).sqrMagnitude).First(); var side = Vector3.Cross(Vector3.up, c.way).normalized; bool ok = false; string met = "";
                foreach (float up in new[] { 0.35f, 0.7f, 0.1f }) foreach (float s in new[] { 0f, 0.5f, -0.5f })
                    {
                        if (ok) break; var eye = b.center + (c.way + Vector3.up * up + side * s).normalized * 1.85f; if (Physics.CheckSphere(eye - Vector3.up * 0.22f, 0.32f, 1, QueryTriggerInteraction.Ignore)) { met = "no room to hang there"; continue; }
                        Hang(eye); for (int i = 0; i < 12; i++) { yield return null; if (i > 1) Look(b.center); } yield return null; if (_me.LookingAt(out var hit) && hit.collider.GetComponentInParent<SkyGood>() == g) { ok = true; from[g] = eye; } else met = hit.collider != null ? hit.collider.name : "nothing";
                    }
                if (ok) seen++; else Say(false, $"{g.name} at {S(b.center)} can't be looked at from before its clam ({met})");
            }
            Say(seen == goods.Count, $"{seen} of {goods.Count} can be looked at and reached from before their clams");
            foreach (var g in goods.GroupBy(x => x.id).Select(x => x.First()))
            {
                var w = Wares.Get(g.id); Wallet.Earn(MyName, w.price + 1, "a test"); yield return new WaitForSeconds(0.2f); int had = Inventory.Count; double money = Wallet.Mine; string word = g.Word(_me); g.Use(_me); yield return new WaitForSeconds(0.9f); string model = w.model; bool tail = Wearables.IsTail(model), got = tail ? _me.HasOn(model) : Inventory.Count == had + 1 && Inventory.All.Last().id == model;
                Say(got && Mathf.Abs((float)(money - Wallet.Mine) - w.price) < 0.011f, $"\"{word}\": {(got ? tail ? "it is on me" : "in the inventory" : "NOT GOT")}, paid {money - Wallet.Mine:0.00}"); if (!tail && got) Inventory.Remove(Inventory.Count - 1);
            }
            Say(_me.Wearing.Count(x => x != null && x.kind != null && Wearables.IsTail(x.kind.id)) <= 1, "one tail at a time"); while (Inventory.Count > 0) Inventory.Remove(0); foreach (var w in _me.Wearing.Where(x => x != null && x.kind != null).ToList()) Inventory.TakeOff(w.GetComponent<Placed>(), _me); yield return null; while (Inventory.Count > 0) Inventory.Remove(0);
        }

        IEnumerator Breath()
        {
            FirstPersonController.TestBreath = true; _me.Cap(false); yield return new WaitForSeconds(5);
            foreach (int n in new[] { 3, 25 })
            {
                var h = SeaTown.Homes.First(q => q.n == n); _me.Cap(true); _me.Cap(false); Hang(h.Room); yield return new WaitForSeconds(0.8f); Say(_me.HoldingBreath, $"in {h.Called} without a cap: breath held"); float t = Time.time; while (!_me.CarriedUp && Time.time - t < 40) yield return null; float held = Time.time - t; Say(_me.CarriedUp && held > 24 && held < 30, $"it lasts {held:0.0} s");
                float y = T.position.y, bad = 0; t = Time.time; while (_me.CarriedUp && Time.time - t < 60) { _me.aiMove = new Vector3(0, 0, 1); yield return null; } _me.aiMove = Vector3.zero; bad = Time.time - t; yield return new WaitForSeconds(1.5f); bool free = !Physics.OverlapCapsule(T.position + Vector3.up * 0.4f, T.position + Vector3.up * 1.2f, 0.2f, 1, QueryTriggerInteraction.Ignore).Any(q => !q.transform.IsChildOf(T));
                Say(!_me.CarriedUp && _me.GetComponent<CharacterController>().enabled && free && T.position.y > y + 8, $"then the water carries one up, {T.position.y - y:0} m in {bad:0} s, to {S(T.position)}{(free ? "" : ", INTO SOMETHING")}");
            }
            var lake = SeaTown.At + new Vector3(0, 0, 400); lake.y = -6; Hang(lake); yield return new WaitForSeconds(2); Say(_me.Swimming && !_me.HoldingBreath && _me.Air > 0.05f, "anywhere else under water nobody runs out of breath"); FirstPersonController.TestBreath = false;
        }

        IEnumerator Cap()
        {
            FirstPersonController.TestBreath = true; _me.Cap(false); DayCycle.TestMinute = 24; yield return null; yield return null; _me.Warp(SeaTown.BellNow + Quaternion.Euler(0, 200, 0) * new Vector3(0, -5f, 10.6f)); yield return new WaitForSeconds(0.5f); float t = Time.time; while (_me.Aboard == null && Time.time - t < 14) { _me.aiRise = 1; yield return null; } _me.aiRise = 0; Say(_me.Aboard == SeaTown.Bell, "in the Bell without a cap");
            var hooks = FindObjectsByType<CapHook>(FindObjectsSortMode.None); Say(hooks.Length == 6, $"{hooks.Length} hooks round its pillar (6)"); CapHook found = null; t = Time.time;
            while (found == null && Time.time - t < 12) { var near = hooks.OrderBy(q => (q.transform.position - _me.EyePoint).sqrMagnitude).First(); Look(near.transform.position); _me.aiMove = (near.transform.position - _me.EyePoint).magnitude > 1.6f ? new Vector3(0, 0, 1.5f) : Vector3.zero; yield return null; if (_me.LookingAt(out var hit)) found = hit.collider.GetComponentInParent<CapHook>(); }
            _me.aiMove = Vector3.zero; Say(found != null, $"a cap on its hook can be looked at from where one stands ({(found != null ? found.Word(_me) : "none")}, {(hooks.Length > 0 ? hooks.Min(q => (q.transform.position - _me.EyePoint).magnitude) : 0):0.0} m)"); if (found != null) { found.Use(_me); yield return null; Say(_me.RedCap && _me.Aboard == SeaTown.Bell, "Use puts it on, and one stays in the Bell"); }
            string no; _me.Disembark(out no); yield return new WaitForSeconds(5); Say(_me.Swimming && _me.RedCap && !_me.HoldingBreath, "out in the water with it: no breath to hold"); float y = T.position.y; yield return new WaitForSeconds(4); Say(Mathf.Abs(T.position.y - y) < 0.4f, $"it hangs still ({T.position.y - y:0.00} m in 4 s)");
            var away = SeaTown.At + new Vector3(0, 0, 420); away.y = -6; Hang(away); t = Time.time; while (_me.RedCap && Time.time - t < 20) yield return null; Say(!_me.RedCap, $"well away from the town it goes back by itself, after {Time.time - t:0} s"); FirstPersonController.TestBreath = false;
        }

        /// <summary>Build mode in an ordinary house, where nothing opens: a chair on the floor, a thing on the chair, a picture on the wall.</summary>
        IEnumerator AtHome()
        {
            BuildMode.Ensure(); var bm = BuildMode.Instance; var room = T.position; if (!Physics.Raycast(room + Vector3.up, Vector3.down, out var floor, 4f, 1, QueryTriggerInteraction.Ignore)) { Say(false, "no floor at home"); yield break; } string no = "?"; Placed chair = null, toy = null, frame = null; void Away(Placed p) { if (p != null) HouseLayout.Do(new HouseLayout.State { key = p.key, id = p.catalogueId, present = false, pos = p.transform.position, rot = p.transform.rotation }); }
            yield return bm.TestPlace("armchair_velvet", floor.point, (a, b) => { no = a; chair = b; }, 3f); Say(chair != null, $"at home: an armchair on the floor ({no ?? "yes, " + S(chair.transform.position)})"); if (chair == null) { bm.TestLeave(); yield break; } var seat = chair.Bounds; Physics.SyncTransforms();
            var on = new Vector3(seat.center.x, seat.max.y, seat.center.z); if (Physics.Raycast(on + Vector3.up * 0.3f, Vector3.down, out var s, 2f, ~0, QueryTriggerInteraction.Ignore)) on = s.point; yield return bm.TestPlace("sea_sheep_plush", on, (a, b) => { no = a; toy = b; }); string under = "nothing"; if (toy != null && Physics.Raycast(new Vector3(toy.Bounds.center.x, toy.Bounds.min.y + 0.02f, toy.Bounds.center.z), Vector3.down, out var u, 0.5f, ~0, QueryTriggerInteraction.Ignore)) under = u.collider.name + (u.collider.GetComponentInParent<Placed>() is Placed q ? " of " + q.catalogueId : ""); Say(toy != null && toy.Bounds.min.y > seat.min.y + 0.2f && toy.Bounds.min.y < seat.max.y + 0.05f, $"at home: a toy on its seat ({no ?? $"{toy.Bounds.min.y - seat.min.y:0.00} m over the chair's feet, on {under}; the chair is {seat.size.y:0.00} m high"})");
            RaycastHit wall = default; bool any = false; for (int k = 0; k < 24 && !any; k++) { var d = Quaternion.Euler(0, k * 15, 0) * Vector3.forward; any = Physics.Raycast(new Vector3(room.x, seat.min.y + 1.6f, room.z), d, out wall, 7f, 1, QueryTriggerInteraction.Ignore) && Mathf.Abs(wall.normal.y) < 0.05f && wall.collider.GetComponentInParent<Placed>() == null && wall.collider.GetComponentInParent<Door>() == null; if (any) { no = "?"; frame = null; yield return bm.TestPlace("hanging_picture_frame_02", wall.point, (a, b) => { no = a; frame = b; }); any = frame != null; } }
            Say(frame != null && frame.Bounds.min.y > seat.min.y + 0.7f, $"at home: a picture on the wall ({no ?? $"yes, {(frame != null ? frame.Bounds.min.y - seat.min.y : 0):0.00} m over the chair's feet"}; I stand at {room.y:0.0}, the chair at {seat.min.y:0.0}, what is felt under me at {floor.point.y:0.0})"); Say(Shader.GetGlobalVector("_TgOpen").w == 0, "at home nothing is opened"); Away(toy); Away(chair); Away(frame); bm.TestLeave(); yield return null;
        }

        IEnumerator Furnish()
        {
            BuildMode.Ensure(); var bm = BuildMode.Instance; if (bm == null) { Say(false, "no build mode"); yield break; }
            foreach (var h in SeaTown.Homes.Where(q => q.empty))
            {
                Hang(h.Room); yield return new WaitForSeconds(1f); if (!Physics.Raycast(h.Room, Vector3.down, out var floor, h.size, 1, QueryTriggerInteraction.Ignore)) { Say(false, h.Called + " has no floor"); continue; } int stood = 0; var said = new List<string>(); var stay = new List<Placed>(); void Away(Placed p) => HouseLayout.Do(new HouseLayout.State { key = p.key, id = p.catalogueId, present = false, pos = p.transform.position, rot = p.transform.rotation });
                foreach (var (id, dx, dz) in new[] { ("sea_sheep_plush", 0.9f, 0f), ("armchair_velvet", -0.8f, 0.3f), ("bed_double", 0f, -0.3f), ("lamp_floor_paper", 0.3f, 1.1f) })
                {
                    string no = "?"; Placed got = null; yield return bm.TestPlace(id, floor.point + new Vector3(dx, 0, dz), (a, b) => { no = a; got = b; }, 1.8f, b => SeaTown.HomeAt(b.center) == h); if (got != null && SeaTown.HomeAt(got.Bounds.center) == h) { stood++; if (TestLook.On) stay.Add(got); else Away(got); yield return null; } else said.Add($"{id}: {no ?? "not in it, at " + S(got.transform.position)}");
                }
                yield return TestLook.Take("open_" + h.n, bm.TestStand); foreach (var p in stay) Away(p); bm.TestLeave(); yield return null; Say(stood >= 3, $"{h.Called} ({h.size:0.0} m): {stood} of 4 things stand in it{(said.Count > 0 ? "; " + string.Join("; ", said) : "")}");
            }
            yield return new WaitForSeconds(0.5f); Say(!BuildMode.Active && Shader.GetGlobalVector("_TgOpen").w == 0, "and the shells are whole again");
        }

        void Found()
        {
            Finds.TestFresh(); int before = Property.Places().Count(p => p.id.StartsWith("town:sea-")); Say(Finds.At(SeaTown.Market + Vector3.up * 2).Any(p => p.name == SeaTown.Name), "whoever is there has found it"); Finds.Came(SeaTown.Name); var homes = Property.Places().Where(p => p.id.StartsWith("town:sea-")).ToList(); int named = homes.Count(p => p.name.StartsWith("\"")), empty = homes.Count(p => p.name.EndsWith("empty"));
            Say(before == 0 && homes.Count > 60 && empty == 5, $"homes to give: {before} before, {homes.Count} after, {named} with a name, {empty} empty"); Say(homes.Select(p => p.name).Distinct().Count() == homes.Count, "no two of them are called the same"); var where = SeaTown.Where(SeaTown.Homes.First(q => q.empty).Room); Say(where != null && where.Contains(SeaTown.Name), $"\"{where}\"");
        }

        IEnumerator ATail()
        {
            var body = NetGame.Instance != null ? NetGame.Instance.MyBody : null; float t0 = Time.realtimeSinceStartup; while (body == null && Time.realtimeSinceStartup - t0 < 60) { yield return null; body = NetGame.Instance != null ? NetGame.Instance.MyBody : null; } if (body == null || body.HipBone == null) { Say(Part == "", "no avatar: a tail can't be tried on"); yield break; }
            var start = SeaTown.At + new Vector3(-20, 0, 60); start.y = -40; float Speed(Vector3 a) => (T.position - a).magnitude; IEnumerator Dash() { Hang(start); yield return new WaitForSeconds(1); _me.SetLook(0, 0); _me.aiMove = new Vector3(0, 0, _me.walkSpeed); _me.aiDive = true; yield return new WaitForSeconds(1.5f); }
            yield return Dash(); var p0 = T.position; yield return new WaitForSeconds(2); float legs = Speed(p0) / 2; _me.aiMove = Vector3.zero; while (Inventory.Count > 0) Inventory.Remove(0); Inventory.Add(new Inventory.Entry { id = Wearables.TailTeal, key = "", label = "" }); string no = Inventory.Wear(0, _me); yield return new WaitForSeconds(1.5f); var tail = body.GetComponent<TailBody>(); Say(no == null && _me.HasOn(Wearables.TailTeal) && tail != null, $"a tail on ({no ?? "yes"})"); if (tail == null) yield break;
            var a = body.Animator; Transform left = a.GetBoneTransform(HumanBodyBones.LeftUpperLeg), foot = a.GetBoneTransform(HumanBodyBones.LeftFoot); yield return Dash(); p0 = T.position; float high = -9, low = 9, legsNow = 0; for (float t = 0; t < 2; t += Time.deltaTime) { yield return new WaitForEndOfFrame(); float y = (tail.Fluke - body.HipBone.position).y; high = Mathf.Max(high, y); low = Mathf.Min(low, y); legsNow = Mathf.Max(legsNow, (foot.position - left.position).magnitude); }
            float fin = Speed(p0) / 2; _me.aiMove = Vector3.zero; var f = tail.Fit; Say(tail.Grown > 0.99f && legsNow < 0.03f, $"in the water it is there and the legs are gone (grown {tail.Grown:0.00}, a leg {legsNow * 100:0.0} cm)"); Say(f != null && f.whole > 0.7f && f.whole < 1.9f, $"{(f != null ? f.whole : 0):0.00} m long, from {(f != null ? f.read : 0)} points of the body"); Say(high - low > 0.15f, $"it beats, its end moves {high - low:0.00} m up and down"); Say(fin > legs * 2.8f && fin < legs * 4, $"{fin:0.0} m/s with it, {legs:0.0} without");
            float back = Vector3.Dot(tail.Fluke - body.HipBone.position, T.forward); Say(back < -0.3f, $"it trails behind ({back:0.00} m)"); var seen = tail.Seen; Say(seen != null && seen.gameObject.layer == body.gameObject.layer, "its wearer sees it too"); Vector3 beach = SeaTown.At + new Vector3(215, 0, -265); for (int k = 0; k < 60 && BigLand.At(beach.x, beach.z) < 1.5f; k++) beach += new Vector3(6, 0, -4); beach.y = BigLand.At(beach.x, beach.z) + 0.3f; _me.Warp(beach); yield return new WaitForSeconds(4); yield return new WaitForEndOfFrame();
            Say(!_me.Swimming && tail.Grown <= 0 && (foot.position - left.position).magnitude > 0.4f && _me.HasOn(Wearables.TailTeal), $"on dry ground there are legs again ({(foot.position - left.position).magnitude:0.00} m), and it is still worn"); foreach (var w in _me.Wearing.Where(x => x != null && x.kind != null).ToList()) Inventory.TakeOff(w.GetComponent<Placed>(), _me); yield return new WaitForSeconds(0.6f); Say(!_me.HasOn(Wearables.TailTeal), "and off again"); while (Inventory.Count > 0) Inventory.Remove(0);
        }
    }
}
