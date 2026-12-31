using System.Collections;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>Test (-tg-stovetest): each kind of stove is stood before the player with a pan and an egg on every ring. The rings are lit: every egg cooks,
    /// what glows gets hot, and cools again when they are put out. A tin in its shut oven bakes; the same tin in the closet or the drawer that isn't the oven
    /// stays cold; with the oven's door open it stops.</summary>
    public class StoveTest : MonoBehaviour
    {
        int _bad;
        void Say(bool ok, string what) { if (!ok) _bad++; Debug.Log("[StoveTest] " + (ok ? "ok: " : "WRONG: ") + what); }
        static string Make(string id, Vector3 at, Quaternion rot) { string key = HouseLayout.NewKey(); HouseLayout.Apply(new HouseLayout.State { key = key, id = id, present = true, pos = at, rot = rot }, true); return key; }
        static void Gone(string key) { if (key != null) HouseLayout.Apply(new HouseLayout.State { key = key, present = false }, true); }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; yield return new WaitForSeconds(6f);
            var me = Together.Media.Radio.LocalPlayer(); Vector3 at = me.transform.position + me.transform.forward * 2.2f; var rot = Quaternion.LookRotation(-me.transform.forward, Vector3.up);
            foreach (var (id, rings, by) in new[] { ("range_iron", 6, Cooker.Heats.Lid), ("stove_electric", 4, Cooker.Heats.Coil), ("stove_retro", 4, Cooker.Heats.Gas), ("cooker_house", 4, Cooker.Heats.Gas), ("fogao_lenha", 2, Cooker.Heats.Wood) })
            {
                string key = Make(id, at, rot); yield return null; yield return null; yield return null;
                if (!Placed.All.TryGetValue(key, out var p) || p == null) { Say(false, id + " isn't in the catalog"); continue; }
                var c = p.GetComponent<Cooker>(); if (c == null) { Say(false, id + " can't be cooked on"); Gone(key); continue; }
                Say(c.by == by && c.RingCount >= rings, $"{id}: {c.RingCount} rings, heat by {c.by}{(c.Glowing > 0 ? $", {c.Glowing} pieces that glow" : "")}"); bool glows = by == Cooker.Heats.Coil || by == Cooker.Heats.Lid; if (glows) Say(c.Glowing == c.RingCount, $"{id}: every ring has its own piece that glows ({c.Glowing} of {c.RingCount})");

                // a pan on every ring in turn, an egg in it
                int hot = 0; float glow = 0; for (int i = 0; i < c.RingCount; i++)
                {
                    string pan = Make("cook_pan", c.RingPoint(i), Quaternion.identity); yield return null; yield return null; string egg = Make("food_egg", c.RingPoint(i) + Vector3.up * 0.08f, Quaternion.identity); yield return null; yield return null; yield return null;
                    var v = Vessel.All.FirstOrDefault(q => q != null && q.Key == pan); var s = Kitchen.Of(pan); if (s.bits.Count == 0) { Kitchen.Do("add", new JObject { ["f"] = egg, ["k"] = pan }); yield return null; }
                    if (v == null || s.bits.Count == 0) { Say(false, $"{id}, ring {i}: no egg got into the pan"); Gone(pan); Gone(egg); continue; }
                    yield return new WaitForSeconds(0.8f); bool cold = !v.Hot; Kitchen.Do("ring", new JObject { ["c"] = c.Key, ["i"] = i, ["on"] = true }); yield return new WaitForSeconds(glows ? 5.5f : 1.5f);
                    if (cold && v.Hot && s.bits.Count > 0 && s.bits[0].cook > 0) hot++; else Debug.Log($"[StoveTest]   {id}, ring {i} at {c.RingPoint(i)}: {(cold ? "" : "hot before it was lit, ")}{(v.Hot ? "hot" : "cold")}, the egg {(s.bits.Count > 0 ? s.bits[0].cook : -1):0.00} done, the pan {(v.transform.position - c.RingPoint(i)).magnitude:0.00} m from the ring");
                    glow = Mathf.Max(glow, c.HeatOf(i)); if (glows && c.HeatOf(i) < 0.99f) Say(false, $"{id}, ring {i} got only {c.HeatOf(i):0.00} hot"); Kitchen.Do("ring", new JObject { ["c"] = c.Key, ["i"] = i, ["on"] = false }); Gone(pan);
                }
                Say(hot == c.RingCount, $"{id}: an egg cooks on {hot} of {c.RingCount} rings"); if (glows) { yield return new WaitForSeconds(12f); Say(Enumerable.Range(0, c.RingCount).All(i => c.HeatOf(i) <= 0), id + ": put out, they are cold again after 12 s"); }

                // its oven
                var o = p.GetComponent<Openable>(); var oven = o != null ? o.Spaces.FirstOrDefault(s => s.name.Contains("oven")) : null;
                if (glows) Say(oven != null, id + (oven != null ? " has an oven" : " has no oven"));
                if (oven != null && id != "cooker_house")
                {
                    Vector3 In(Openable.Space s) => (s.part != null ? s.part.t : o.transform).TransformPoint(new Vector3(s.box.center.x, s.box.min.y + 0.012f, s.box.center.z)); string tin = Make("cook_roasting_tin", In(oven), rot); yield return null; yield return null;
                    var t = Vessel.All.FirstOrDefault(q => q != null && q.Key == tin); var b = t.GetComponent<Placed>().Bounds.size; bool fits = Mathf.Max(b.x, b.z) <= Mathf.Max(oven.box.size.x, oven.box.size.z) + 0.01f && Mathf.Min(b.x, b.z) <= Mathf.Min(oven.box.size.x, oven.box.size.z) + 0.01f && b.y <= oven.box.size.y + 0.02f; Say(fits, $"{id}: a roasting tin ({b.x:0.00} x {b.z:0.00} x {b.y:0.00}) {(fits ? "fits" : "doesn't fit")} in its oven ({oven.box.size.x:0.00} x {oven.box.size.z:0.00} x {oven.box.size.y:0.00})");
                    string egg = Make("food_egg", t.FloorPoint + Vector3.up * 0.06f, Quaternion.identity); yield return null; yield return null; yield return null; var s = Kitchen.Of(tin); if (s.bits.Count == 0) Kitchen.Do("add", new JObject { ["f"] = egg, ["k"] = tin }); yield return new WaitForSeconds(1.2f);
                    Say(t.Hot && s.method == "bake", $"{id}: with its door shut it bakes ({(t.Hot ? "hot" : "cold")}, {s.method})");
                    var door = o.Parts.Find(q => q.name.Contains("oven")); if (door != null) { o.Toggle(door); yield return new WaitForSeconds(2f); Say(!t.Hot, id + ": with its door open it doesn't"); o.Toggle(door); yield return new WaitForSeconds(1.5f); }
                    foreach (var other in o.Spaces.Where(q => !q.name.Contains("oven"))) { HouseLayout.Apply(new HouseLayout.State { key = tin, id = "cook_roasting_tin", present = true, pos = In(other), rot = rot }, true); yield return new WaitForSeconds(1.4f); Say(!t.Hot, $"{id}: in its {other.name} nothing bakes"); }
                    Gone(tin);
                }
                Gone(key); yield return new WaitForSeconds(0.3f);
            }
            // what keeps food cold, by the words one would use
            foreach (var id in new[] { "icebox_oak", "fridge_white", "fridge_steel" }) { string key = Make(id, at, rot); yield return null; yield return null; var o = Placed.All.TryGetValue(key, out var p) && p != null ? p.GetComponent<Openable>() : null; Say(o != null && o.Parts.Count(q => q.kind == "door") >= 2 && o.Spaces.Count >= 5, $"{id}: {(o != null ? o.Parts.Count : 0)} parts that open, {(o != null ? o.Spaces.Count : 0)} shelves and racks"); Gone(key); yield return null; }
            Debug.Log($"[StoveTest] done: {_bad} wrong");
        }
    }
}
