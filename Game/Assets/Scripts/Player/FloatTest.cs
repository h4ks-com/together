using System.Collections;
using System.Linq;
using Together.Build;
using Together.Fly;
using Together.Net;
using Together.World;
using UnityEngine;

namespace Together.Player
{
    /// <summary>-tg-floattest (with -tg-yourhouse): floating in the flying shoes in her house, a metre and more off the floor,
    /// straight at every indoor doorway: through each one without coming down to the floor or landing. Silent, nothing saved.</summary>
    public class FloatTest : MonoBehaviour
    {
        public static string Role() => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-floattest") >= 0 ? "on" : null;
        int _bad; void Say(bool ok, string what) { if (!ok) _bad++; Debug.Log("[FloatTest] " + (ok ? "ok: " : "WRONG: ") + what); }

        static string Ahead(FirstPersonController me, Vector3 way)
        {
            var from = me.transform.position + Vector3.up * (me.BodyHeight / 2); string s = $"I am at {me.transform.position.x:0.00},{me.transform.position.y:0.00},{me.transform.position.z:0.00}";
            foreach (var h in Physics.SphereCastAll(from - way * 0.3f, 0.1f, way, 1.6f, ~0, QueryTriggerInteraction.Ignore).OrderBy(x => x.distance).Take(3))
            { if (h.collider is CharacterController) continue; var t = h.collider.transform; string p = t.name; for (int i = 0; i < 3 && t.parent != null; i++) { t = t.parent; p = t.name + "/" + p; } s += $"; {p} {h.distance - 0.3f:0.00} m on"; }
            return s;
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; yield return new WaitForSeconds(14f);
            var me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true; me.GetComponent<CharacterController>().enabled = true; me.aiDriven = true;
            // indoor doors people walk through, with floor both sides
            var doors = Door.All.Where(d => d != null && d.WalkThrough && d.Width > 0.6f && d.kind == Door.Kind.Swing).Where(d =>
            {
                var n = Vector3.Cross(Vector3.up, d.Along).normalized;
                foreach (var s in new[] { 1f, -1f }) { var p = d.Doorway + n * (1.4f * s); if (Ride.Outside(p) || !Physics.Raycast(p, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore)) return false; }
                return true;
            }).Take(5).ToList();
            Debug.Log($"[FloatTest] {doors.Count} indoor doors to float through");
            if (doors.Count == 0) { Debug.Log("[FloatTest] done: 1 wrong (no doors)"); yield break; }
            var first = doors[0]; var n0 = Vector3.Cross(Vector3.up, first.Along).normalized; var at0 = first.Doorway + n0 * 1.6f;
            Physics.Raycast(at0, Vector3.down, out var g0, 3f, ~0, QueryTriggerInteraction.Ignore); me.Warp(g0.point + Vector3.up * 0.05f); yield return null;
            string key = HouseLayout.NewKey();
            HouseLayout.Apply(new HouseLayout.State { key = key, id = "shoes_comet", present = true, pos = g0.point + Vector3.up * 0.02f, rot = Quaternion.identity }, true); yield return null;
            var shoes = Shoes.ByKey(key); if (shoes == null) { Debug.Log("[FloatTest] done: 1 wrong (no shoes)"); yield break; }
            shoes.Use(me); yield return new WaitForSeconds(0.5f);
            Say(me.Feet == shoes, "shoes on"); bool small = me.BodyHeight < 0.8f;
            Debug.Log($"[FloatTest] my body is {me.BodyHeight:0.00} m tall: {(small ? "it fits under a doorway at these heights, so it must go straight through, no lower" : "it has to dip under the top of a doorway")}");
            foreach (var d in doors)
            {
                foreach (float height in new[] { 0.9f, 1.4f })
                {
                    var n = Vector3.Cross(Vector3.up, d.Along).normalized; var from = d.Doorway + n * 1.6f;
                    Physics.Raycast(from, Vector3.down, out var g, 3f, ~0, QueryTriggerInteraction.Ignore);
                    me.aiMove = Vector3.zero; me.aiClimb = 0; me.Warp(g.point + Vector3.up * 0.05f); yield return new WaitForSeconds(0.3f);
                    me.aiFly = true; yield return null; yield return null; me.aiFly = false;
                    for (float t = 0; t < 3f && me.Soaring && shoes.Gap < height; t += Time.deltaTime) { me.aiClimb = 1.5f; yield return null; }
                    for (float t = 0; t < 1.5f && me.Soaring && shoes.Gap > height + 0.15f; t += Time.deltaTime) { me.aiClimb = -1f; yield return null; }
                    me.aiClimb = 0; yield return new WaitForSeconds(0.4f);
                    if (!me.Soaring) { Say(false, $"door at {d.Doorway}: couldn't get up {height} m off the floor (gap {shoes.Gap:0.00})"); continue; }
                    float start = shoes.Gap, low = start, y0 = me.transform.position.y; bool landed = false, through = false; string why = ""; me.FitWhy = "";
                    var yaw = Quaternion.LookRotation(-n).eulerAngles.y;
                    for (float t = 0; t < 5f; t += Time.deltaTime)
                    {
                        me.SetLook(yaw, 0); me.aiMove = new Vector3(0, 0, 2.5f); yield return null;
                        if (!me.Soaring) { landed = true; break; }
                        low = Mathf.Min(low, start + me.transform.position.y - y0); if (why == "" && me.FitWhy != "") why = $"{me.FitWhy} (then {shoes.Gap:0.00} m up)";
                        if (Vector3.Dot(me.transform.position - d.Doorway, -n) > 0.9f) { through = true; break; }
                    }
                    me.aiMove = Vector3.zero;
                    Say(through && !landed && low > 0.02f && (!small || start - low < 0.12f), $"door at {d.Doorway.x:0.0},{d.Doorway.z:0.0} ({d.Width:0.00} m wide), floating {start:0.00} m up: {(through ? "through" : "NOT through")}{(landed ? ", LANDED" : "")}, lowest {low:0.00} m off the floor{(why != "" ? "; in the way: " + why : "")}{(through ? "" : "; ahead of me: " + Ahead(me, -n))}");
                    if (!me.Soaring) { me.aiFly = false; yield return new WaitForSeconds(0.5f); }
                }
            }
            // wings small enough to spread indoors (a small wearer's): the same, on wings
            me.ShoesOff(); yield return new WaitForSeconds(0.6f); string wkey = HouseLayout.NewKey();
            HouseLayout.Apply(new HouseLayout.State { key = wkey, id = "wings_angel", present = true, pos = me.transform.position + me.transform.forward * 0.5f, rot = Quaternion.identity }, true); yield return null;
            var wings = Wings.ByKey(wkey); if (wings != null) wings.Use(me); yield return new WaitForSeconds(0.8f);
            if (wings == null || me.Worn != wings) Say(false, "couldn't put wings on");
            else if (wings.Span > Wings.IndoorSpan)
            {
                me.aiClimb = 1.5f; me.aiFly = true; yield return new WaitForSeconds(0.5f); me.aiFly = false; me.aiClimb = 0;
                Say(!me.Winging, $"wings {wings.Span:0.00} m across: too wide to spread indoors, and they stay folded");
            }
            else foreach (var d in doors.Take(3))
            {
                const float height = 1.2f; var n = Vector3.Cross(Vector3.up, d.Along).normalized; var from = d.Doorway + n * 1.6f;
                Physics.Raycast(from, Vector3.down, out var g, 3f, ~0, QueryTriggerInteraction.Ignore);
                me.aiMove = Vector3.zero; me.aiFly = false; me.Warp(g.point + Vector3.up * 0.05f); yield return new WaitForSeconds(0.4f);
                me.aiClimb = 1.5f; me.aiFly = true; for (float t = 0; t < 3f && wings.Gap < height; t += Time.deltaTime) yield return null;
                me.aiClimb = 0; yield return new WaitForSeconds(0.4f);
                if (!me.Winging) { Say(false, $"door at {d.Doorway}: couldn't get up on wings indoors ({wings.Span:0.00} m across)"); continue; }
                float start = wings.Gap, low = start, y0 = me.transform.position.y; bool landed = false, through = false; me.FitWhy = ""; var yaw = Quaternion.LookRotation(-n).eulerAngles.y;
                for (float t = 0; t < 5f; t += Time.deltaTime)
                {
                    me.SetLook(yaw, 0); me.aiMove = new Vector3(0, 0, 2.5f); yield return null;
                    if (!me.Winging) { landed = true; break; }
                    low = Mathf.Min(low, start + me.transform.position.y - y0);
                    if (Vector3.Dot(me.transform.position - d.Doorway, -n) > 0.9f) { through = true; break; }
                }
                me.aiMove = Vector3.zero;
                Say(through && !landed && start - low < 0.12f, $"on wings {wings.Span:0.00} m across, door at {d.Doorway.x:0.0},{d.Doorway.z:0.0}, {start:0.00} m up: {(through ? "through" : "NOT through")}{(landed ? ", FOLDED" : "")}, lowest {low:0.00} m off the floor{(me.FitWhy != "" ? "; in the way: " + me.FitWhy : "")}{(through ? "" : "; ahead of me: " + Ahead(me, -n))}");
                me.aiFly = false; me.aiClimb = -2f; for (float t = 0; t < 4f && me.Winging; t += Time.deltaTime) yield return null; me.aiClimb = 0;
            }
            Debug.Log($"[FloatTest] done: {_bad} wrong");
        }
    }
}
