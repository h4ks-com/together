using System.Collections;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>Test (-tg-sinktest): the kitchen sinks you can place. Each is put down on a free bit of floor; it must
    /// be a sink with its spout and bowl marked, cupboard doors that open and a space in the bowl; a saucepan set in the
    /// bowl must rest in it (not float on the worktop), fill while the tap runs, and pour away when tipped there.</summary>
    public class SinkTest : MonoBehaviour
    {
        int _bad;

        void Say(bool ok, string what)
        {
            if (!ok) _bad++;
            Debug.Log("[SinkTest] " + (ok ? "ok: " : "WRONG: ") + what);
        }

        static Vector3? FreeSpot(Vector3 near, Vector3 half)
        {
            for (float r = 1.5f; r < 18f; r += 0.5f)
                for (int k = 0; k < 24; k++)
                {
                    float a = k * Mathf.PI * 2 / 24;
                    var p = near + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r;
                    if (!Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out var floor, 3f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(floor.point.y - near.y) > 0.3f) continue;
                    if (Physics.CheckBox(floor.point + Vector3.up * (half.y + 0.05f), half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
                    return floor.point;
                }
            return null;
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            yield return new WaitForSeconds(8f);
            Physics.SyncTransforms();
            var me = FindFirstObjectByType<Player.FirstPersonController>();
            Vector3 from = me != null ? me.transform.position : Vector3.zero;
            foreach (var id in new[] { "kitchen_sink_unit", "kitchen_sink_belfast" })
            {
                var spot = FreeSpot(from, new Vector3(0.7f, 0.7f, 0.6f));
                if (spot == null) { Say(false, $"a free spot for the {id}"); continue; }
                string key = HouseLayout.NewKey();
                HouseLayout.Apply(new HouseLayout.State { key = key, id = id, present = true, pos = spot.Value, rot = Quaternion.identity }, true);
                yield return new WaitForSeconds(1f);
                Physics.SyncTransforms();
                Placed.All.TryGetValue(key, out var placed);
                Say(placed != null, $"{id} is placed at {spot.Value}");
                if (placed == null) continue;
                var sink = placed.GetComponent<Sink>();
                Say(sink != null && sink.Key != null, $"{id} is a sink (key {sink?.Key})");
                if (sink == null) continue;
                Vector3 spout = sink.Spout, basin = sink.Basin;
                bool marked = placed.GetComponentsInChildren<Transform>(true).Count(t => t.name.EndsWith("__at_spout") || t.name.EndsWith("__at_basin")) == 2;
                Say(marked && spout.y - basin.y > 0.15f && spout.y - basin.y < 0.6f && new Vector2(spout.x - basin.x, spout.z - basin.z).magnitude < 0.12f,
                    $"{id}: the spout ({spout}) stands {spout.y - basin.y:0.00} m over the bowl ({basin}), {new Vector2(spout.x - basin.x, spout.z - basin.z).magnitude:0.00} m off its middle");
                var op = placed.GetComponent<Openable>();
                Say(op != null && op.Parts.Count == 2 && op.Spaces.Any(s => s.name == "sink") && op.Spaces.Any(s => s.name.StartsWith("cupboard")),
                    $"{id}: {(op == null ? "nothing opens" : op.Parts.Count + " doors (" + string.Join(", ", op.Parts.Select(p => p.name)) + "), spaces " + string.Join(", ", op.Spaces.Select(s => s.name)))}");
                // what you see from a step in front: the doors, not the inside of the cupboard
                string seen = "";
                bool doorHit = false;
                var doorCol = placed.GetComponentsInChildren<OpenPart>().Select(p => p.GetComponent<Collider>()).FirstOrDefault(c => c != null);
                var outward = doorCol != null ? doorCol.bounds.center - placed.Bounds.center : placed.transform.forward;
                outward.y = 0; outward.Normalize();
                foreach (var dir in new[] { outward })
                {
                    var eye = placed.Bounds.center + dir * 0.9f + Vector3.up * (0.4f - placed.Bounds.center.y + placed.Bounds.min.y);
                    if (Physics.Raycast(eye, -dir, out var dh, 1.5f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        seen += dh.collider.name + " ";
                        if (dh.collider.GetComponentInParent<OpenPart>() != null) doorHit = true;
                    }
                }
                Say(doorHit, $"{id}: looking at it at knee height from the front finds a door ({seen.Trim()})");
                // looking down into the bowl finds the sink, and its floor is down in the bowl
                var down = basin + new Vector3(0.07f, 0.6f, 0.04f);
                bool bowlHit = Physics.Raycast(down, Vector3.down, out var bh, 1.2f, ~0, QueryTriggerInteraction.Ignore);
                Say(bowlHit && bh.collider.GetComponentInParent<Sink>() == sink && Mathf.Abs(bh.point.y - basin.y) < 0.05f,
                    $"{id}: looking down into the bowl finds {(bowlHit ? bh.collider.name + " at " + bh.point.y.ToString("0.000") : "nothing")} (bowl floor {basin.y:0.000})");

                // a saucepan in the bowl
                string pot = HouseLayout.NewKey();
                HouseLayout.Apply(new HouseLayout.State { key = pot, id = "cook_pot", present = true, pos = basin + Vector3.up * 0.02f, rot = Quaternion.identity }, true);
                yield return new WaitForSeconds(0.5f);
                Placed.All.TryGetValue(pot, out var pp);
                var v = pp != null ? pp.GetComponent<Vessel>() : null;
                Say(v != null, "a saucepan is put in the bowl");
                if (v == null) continue;
                Say(sink.Near(v.transform.position), $"{id}: the saucepan at {v.transform.position} counts as in the sink");
                Kitchen.Do("tap", new JObject { ["s"] = sink.Key, ["on"] = true });
                yield return new WaitForSeconds(4f);
                Say(sink.Running && v.S.water > 0.8f, $"{id}: the faucet runs and the saucepan fills ({v.S.water:0.00})");
                Kitchen.Do("tap", new JObject { ["s"] = sink.Key, ["on"] = false });
                yield return new WaitForSeconds(0.5f);
                Say(!sink.Running, $"{id}: the faucet turns off");
                Kitchen.Do("tip", new JObject { ["k"] = v.Key, ["to"] = sink.Key });
                yield return new WaitForSeconds(0.5f);
                Say(v.S.water < 0.05f, $"{id}: tipped at the sink, the water is poured away ({v.S.water:0.00})");
                HouseLayout.Apply(new HouseLayout.State { key = pot, id = "cook_pot", present = false }, true);
            }
            Debug.Log($"[SinkTest] {(_bad == 0 ? "ALL PASS" : _bad + " WRONG")}");
            Debug.Log("[SinkTest] finished");
        }
    }
}
