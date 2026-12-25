using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.Player
{
    /// <summary>-tg-rooftest (with -tg-yourhouse): her house's roof (the biggest), every 40 cm: is there anything over the
    /// head of someone standing there, or pressing into them? Every such place, and spots all over the roof besides, are
    /// then tried for real: dropped onto, jumped on (nothing may be hit going up) and walked off four ways. The street's
    /// other roofs get spots all over too. Silent, nothing saved.</summary>
    public class RoofTest : MonoBehaviour
    {
        public static string Role() => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-rooftest") >= 0 ? "on" : null;
        static void Log(string s) => Debug.Log("[RoofTest] " + s);

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            yield return new WaitForSeconds(14f);
            var me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true; me.aiDriven = true;
            var cc = me.GetComponent<CharacterController>();
            var roofs = FindObjectsByType<MeshCollider>(FindObjectsSortMode.None).Where(c => c.name == "Roof_pitched").ToList();
            // her house: the one she plays in (the scene's house, its roof Roof_N / Roof_S), or with -tg-yourhouse the one built from its plan
            var rn = GameObject.Find("Roof_N"); var house = GameObject.Find("Your house");
            if (rn != null && (house == null || !house.activeInHierarchy)) { var h = rn.transform; while (h.parent != null && h.parent.parent != null) h = h.parent; house = h.gameObject; }
            if (house == null) { Log("done: 1 wrong (her house isn't up)"); yield break; }
            Log($"her house: {house.name} ({house.GetComponentsInChildren<Collider>().Length} shapes); Roof_N {(rn == null ? "not there" : rn.GetComponent<Collider>() == null ? "has no shape of its own" : "is solid")}");
            int spots = 0, stuck = 0, bumped = 0; var bad = new List<string>(); bool quick = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-roofquick") >= 0;
            Log($"the house is {(HouseBuilder.Yours ? "built from her plan" : "as it was built")}; roof: {(HouseBuilder.Doc == null ? "the model's" : HouseBuilder.Doc.roof == "flat" ? "flat" : "pitched")}; things still put away: {YourHouse.Away}; pitched roofs standing: {string.Join(", ", roofs.Where(r => r.transform.IsChildOf(house.transform)).Select(r => $"{r.bounds.size.x:0.0} x {r.bounds.size.z:0.0} m, {r.bounds.size.y:0.0} m high, its top {r.bounds.max.y:0.0} m up"))}");
            bool Mine(Collider c) => c.GetComponentInParent<FirstPersonController>() != null || c is CharacterController;

            IEnumerator Try(Vector3 at, Vector3 normal, string who)
            {
                spots++;
                cc.enabled = false; me.transform.position = at + Vector3.up * 2f; cc.enabled = true; me.aiMove = Vector3.zero;      // (landing on it)
                yield return new WaitForSeconds(0.8f);
                bool landed = cc.isGrounded || me.transform.position.y < at.y + 0.6f;
                int b0 = me.BumpCount; float y0 = me.transform.position.y, top = y0;
                me.JumpNow();
                float t = Time.time + 0.9f; while (Time.time < t) { top = Mathf.Max(top, me.transform.position.y); yield return null; }
                bool head = me.BumpCount > b0; float rise = top - y0;
                int ways = 0;
                foreach (var dir in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                {
                    cc.enabled = false; me.transform.position = at + Vector3.up * 0.25f; cc.enabled = true;
                    yield return new WaitForSeconds(0.15f);
                    var p0 = me.transform.position; me.aiMove = me.transform.InverseTransformDirection(dir) * 2f;
                    yield return new WaitForSeconds(0.4f);
                    me.aiMove = Vector3.zero;
                    var d = me.transform.position - p0; d.y = 0; if (d.magnitude > 0.3f) ways++;
                }
                bool isStuck = ways < 2 || landed && rise < 0.25f;      // (not landed: it fell off the edge, and couldn't jump from the air)
                if (head) bumped++; if (isStuck) stuck++;
                if (head || isStuck)
                {
                    var over = Physics.RaycastAll(at + Vector3.up * 0.1f, Vector3.up, 2.2f, ~0, QueryTriggerInteraction.Ignore).Where(h => !Mine(h.collider)).Select(h => $"{h.collider.name} {h.distance:0.00} m up").ToList();
                    bad.Add($"{who} at {at.x:0.0},{at.y:0.00},{at.z:0.0} (slope {Vector3.Angle(normal, Vector3.up):0}°): rose {rise:0.00} m{(head ? ", head bumped" : "")}, walked {ways} of 4 ways; over it: {(over.Count == 0 ? "nothing" : string.Join(", ", over))}");
                }
            }

            // ---- her house's roofs (the tops of it, whatever they are), every 40 cm
            var hcs = house.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger).ToList(); var high = hcs.Where(c => c.name.StartsWith("Roof") || c.bounds.min.y > 2.5f).ToList(); if (high.Count == 0) high = hcs; var hb = high[0].bounds; foreach (var c in high) hb.Encapsulate(c.bounds); var suspects = new List<(Vector3 at, Vector3 n)>(); var all = new List<(Vector3, Vector3)>(); int looked = 0;
            float rad = cc.radius * me.transform.lossyScale.y, tall = cc.height * me.transform.lossyScale.y;
            for (float x = hb.min.x + 0.2f; x < hb.max.x; x += 0.4f)
                for (float z = hb.min.z + 0.2f; z < hb.max.z; z += 0.4f)
                {
                    var hs = Physics.RaycastAll(new Vector3(x, hb.max.y + 5, z), Vector3.down, hb.size.y + 10, ~0, QueryTriggerInteraction.Ignore).Where(h => !Mine(h.collider)).OrderBy(h => h.distance).ToList();
                    if (hs.Count == 0 || !hs[0].collider.transform.IsChildOf(house.transform) || hs[0].point.y < Mathf.Max(hb.min.y + 2.5f, 2.5f)) continue;      // (her house's top, not the garden)
                    looked++; var at = hs[0].point; var up = hs[0].normal; all.Add((at, up));
                    if (up.y < 0.5f) continue;      // (a wall's face, not somewhere to stand)
                    var c0 = at + up * (rad + 0.03f); var c1 = c0 + Vector3.up * (tall - 2 * rad);      // (standing there: the bottom of the capsule resting on it)
                    var pressing = Physics.OverlapCapsule(c0, c1, rad * 0.95f, ~0, QueryTriggerInteraction.Ignore).Where(k => !Mine(k)).Select(k => k.name).Distinct().ToList();
                    bool over = Physics.SphereCast(c1, rad * 0.9f, Vector3.up, out var oh, 0.9f, ~0, QueryTriggerInteraction.Ignore) && !Mine(oh.collider);
                    if (pressing.Count == 0 && !over) continue;
                    suspects.Add((at, up));
                    if (suspects.Count <= 60) Log($"suspect at {at.x:0.0},{at.y:0.00},{at.z:0.0} on {hs[0].collider.name} (slope {Vector3.Angle(up, Vector3.up):0}°):{(pressing.Count > 0 ? " pressing into " + string.Join(", ", pressing) : "")}{(over ? $" over the head: {oh.collider.name} {oh.distance:0.00} m above" : "")}");
                }
            var tops = all.Select(a => Physics.Raycast(a.Item1 + Vector3.up * 0.5f, Vector3.down, out var th, 1f, ~0, QueryTriggerInteraction.Ignore) ? th.collider.name : "?").GroupBy(n => n).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}").Take(12);
            Log($"her house's tops ({hb.size.x:0.0} x {hb.size.z:0.0} m, up to {hb.max.y:0.00}): {string.Join(", ", tops)}");
            Log($"her roofs: {looked} places every 40 cm, {suspects.Count} with something over the head or pressing in");
            // what meets where the first few were found: each shape's box
            foreach (var (sa, _) in suspects.Take(3))
                foreach (var k in Physics.OverlapBox(sa + Vector3.up * 0.5f, new Vector3(0.6f, 0.7f, 0.6f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore).Where(k => !Mine(k)))
                    Log($"  by {sa.x:0.0},{sa.y:0.00},{sa.z:0.0}: {k.name} ({k.GetType().Name}) from {k.bounds.min.x:0.00},{k.bounds.min.y:0.00},{k.bounds.min.z:0.00} to {k.bounds.max.x:0.00},{k.bounds.max.y:0.00},{k.bounds.max.z:0.00}");
            // standing on each found place exactly (as one would by flying in sideways), not dropped onto it: can they get away?
            int wedged = 0, knocked = 0;
            foreach (var (sa, sn) in suspects.Take(quick ? 12 : 40))
            {
                cc.enabled = false; me.transform.position = sa + Vector3.up * 0.02f; cc.enabled = true; me.aiMove = Vector3.zero; yield return new WaitForSeconds(0.3f);
                var from = me.transform.position; int b0 = me.BumpCount; me.JumpNow(); float top = from.y; for (float q = 0; q < 0.9f; q += Time.deltaTime) { top = Mathf.Max(top, me.transform.position.y); yield return null; }
                int ways = 0; foreach (var dir in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right }) { cc.enabled = false; me.transform.position = sa + Vector3.up * 0.02f; cc.enabled = true; yield return new WaitForSeconds(0.1f); var p0 = me.transform.position; me.aiMove = me.transform.InverseTransformDirection(dir) * 2f; yield return new WaitForSeconds(0.4f); me.aiMove = Vector3.zero; var dd = me.transform.position - p0; dd.y = 0; if (dd.magnitude > 0.3f) ways++; }
                bool k1 = me.BumpCount > b0; if (k1) knocked++; if (ways < 2 || top - from.y < 0.25f) wedged++;
                if (k1 || ways < 2 || top - from.y < 0.25f) Log($"{(ways < 2 || top - from.y < 0.25f ? "WRONG" : "(a low roof, walked out of)")}: standing at {sa.x:0.0},{sa.y:0.00},{sa.z:0.0}: rose {top - from.y:0.00}{(k1 ? ", knocked the head" : "")}, walked {ways} of 4 ways; settled at {from.x:0.00},{from.y:0.00},{from.z:0.00}; over: {string.Join(", ", Physics.RaycastAll(from + Vector3.up * 0.05f, Vector3.up, 2.5f, ~0, QueryTriggerInteraction.Ignore).Where(h => !Mine(h.collider)).OrderBy(h => h.distance).Select(h => $"{h.collider.name} {h.distance:0.00}"))}; touching: {string.Join(", ", Physics.OverlapCapsule(from + Vector3.up * (rad + 0.01f), from + Vector3.up * (tall - rad), rad + 0.03f, ~0, QueryTriggerInteraction.Ignore).Where(k => !Mine(k)).Select(k => $"{k.name} [{k.bounds.min.x:0.00},{k.bounds.min.y:0.00},{k.bounds.min.z:0.00} to {k.bounds.max.x:0.00},{k.bounds.max.y:0.00},{k.bounds.max.z:0.00}]").Distinct().Take(6))}");
            }
            Log($"stood exactly on {Mathf.Min(quick ? 12 : 40, suspects.Count)} found places: {wedged} stuck, {knocked} knocked the head (a jump under a low roof does: wrong only when stuck)");
            stuck += wedged;
            var rnd = new System.Random(5);
            foreach (var (at, n) in suspects.Take(quick ? 8 : 60).Concat(all.OrderBy(_ => rnd.Next()).Take(quick ? 16 : 60))) yield return Try(at, n, "hers");
            Log($"her roof tried at {spots} spots: {stuck} stuck, {bumped} bumped the head");

            // ---- the street's other roofs
            foreach (var roof in roofs.Where(_ => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-allroofs") >= 0))
            {
                var b = roof.bounds; float step = Mathf.Max(0.8f, Mathf.Sqrt(b.size.x * b.size.z / 40f));
                for (float x = b.min.x + 0.3f; x < b.max.x; x += step)
                    for (float z = b.min.z + 0.3f; z < b.max.z; z += step)
                    {
                        var hits = Physics.RaycastAll(new Vector3(x, b.max.y + 5, z), Vector3.down, b.size.y + 10, ~0, QueryTriggerInteraction.Ignore).Where(h => !Mine(h.collider)).OrderBy(h => h.distance).ToList();
                        if (hits.Count == 0 || hits[0].collider != roof) continue;
                        yield return Try(hits[0].point, hits[0].normal, roof.transform.parent?.name ?? roof.transform.root.name);
                    }
            }
            foreach (var s in bad.Take(80)) Log((s.Contains("walked 0 of") || s.Contains("walked 1 of") || s.Contains("rose 0.0") || s.Contains("rose 0.1") || s.Contains("rose -") ? "WRONG: " : "(knocked a low roof, walked out of it) ") + s);
            Log($"{spots} spots in all: {stuck} stuck, {bumped} bumped the head");
            Log($"done: {stuck} wrong");
        }
    }
}
