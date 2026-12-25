using System.Collections;
using System.Linq;
using Together.Net;
using Together.World;
using UnityEngine;

namespace Together.Build
{
    /// <summary>-tg-secrettest (with -tg-yourhouse -tg-secrets): every one-sided secret door standing (her own, and a bookcase
    /// and a mirror put in her hall for the run) is tried from both sides. From its front, away from its hidden spot, Use
    /// does nothing. From the room behind, Use on its back pushes it open; and standing behind the open door, looking
    /// through the doorway at its back, Use pulls it shut. Silent, nothing saved.</summary>
    public class SecretTest : MonoBehaviour
    {
        public static string Role() => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-secrettest") >= 0 ? "on" : null;
        static void Log(string s) => Debug.Log("[SecretTest] " + s);

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            yield return new WaitForSeconds(14f);
            var me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true; me.aiDriven = true;
            var cc = me.GetComponent<CharacterController>();
            int wrong = 0;
            var backs = FindObjectsByType<SecretSpot>(FindObjectsSortMode.None).Where(s => s.behind && s.door != null).OrderBy(s => s.door.name).ToList();
            Log($"the house is {(HouseBuilder.Yours ? "built from her plan" : "as it was built")}, {(HouseBuilder.Doc != null ? HouseBuilder.Doc.storeys.Count : 0)} stories; secret doors with a back: {backs.Count} ({string.Join(", ", backs.Select(s => s.door.name))})");
            if (backs.Count == 0) wrong++;

            bool Look(Vector3 from, Vector3 to, out RaycastHit hit)
            {
                hit = default; float nearest = float.MaxValue; Vector3 d = to - from;
                foreach (var h in Physics.RaycastAll(from, d.normalized, d.magnitude + 0.4f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (h.collider.transform.IsChildOf(me.transform) || h.distance >= nearest) continue;
                    nearest = h.distance; hit = h;
                }
                return hit.collider != null;
            }

            foreach (var spot in backs)
            {
                var door = spot.door; var col = spot.GetComponent<Collider>(); var leaf = door.GetComponentInChildren<Renderer>();
                Vector3 mid = col.bounds.center, away = spot.transform.TransformDirection(spot.away), size = col.bounds.size;
                float floor = mid.y - size.y / 2;
                Vector3 low = new Vector3(mid.x, floor + 0.3f, mid.z), shutAt = leaf.bounds.center;
                string name = door.name.Replace("Secret_", "").Replace("_Leaf", "");
                if (door.State != 0) { door.Set(0); yield return new WaitForSeconds(1.5f); }

                // from its front, low down (away from the book, the frame's corner): it is only a bookcase, a mirror
                if (Look(low - away * 1.2f, low, out var fh) && fh.collider.GetComponentInParent<Door>() == door)
                {
                    bool did = me.UseHit(fh); yield return null;
                    bool ok = !did && door.State == 0; if (!ok) wrong++;
                    Log($"{name}: from its front, Use on it (not on its hidden spot) {(ok ? "does nothing" : "WRONG: works it")}");
                    if (door.State != 0) { door.Set(0); yield return new WaitForSeconds(1.5f); }
                }
                else Log($"{name}: its front couldn't be looked at from 1.2 m ({(fh.collider != null ? fh.collider.name : "nothing")} in the way): not tried");

                // from the room behind, someone 0.7 m back from the doorway
                Vector3 stand = mid + away * 0.7f;
                cc.enabled = false; me.transform.position = new Vector3(stand.x, floor + 0.05f, stand.z); cc.enabled = true;
                yield return null;
                bool saw = Look(stand, mid, out var bh);
                string says = spot.Hint; bool opened = saw && me.UseHit(bh);
                yield return new WaitForSeconds(1.6f);
                float swung = (leaf.bounds.center - shutAt).magnitude;
                bool okOpen = opened && door.State != 0 && swung > 0.2f; if (!okOpen) wrong++;
                Log($"{name}: shut, from behind (\"{says}\"): {(okOpen ? $"it opens ({swung:0.00} m)" : $"WRONG: looked at {(saw ? bh.collider.name : "nothing")}, state {door.State}, moved {swung:0.00} m")}");

                // still behind it, the door standing open in the other room: its back seen through the doorway
                bool shut = false; string from = ""; says = spot.Hint;
                foreach (float back in new[] { 0.7f, 0.4f, 0.15f })
                {
                    Vector3 at = mid + away * back, to = col.bounds.center;
                    if (!Look(at, to, out var oh)) continue;
                    var onDoor = oh.collider.GetComponentInParent<Door>();
                    if (onDoor != door) { from += $"{back:0.00} m back: {oh.collider.name} in the way; "; continue; }
                    if (!me.UseHit(oh)) { from += $"{back:0.00} m back: Use did nothing; "; continue; }
                    shut = true; from = $"{back:0.00} m back from the doorway"; break;
                }
                yield return new WaitForSeconds(1.6f);
                bool okShut = shut && door.State == 0 && (leaf.bounds.center - shutAt).magnitude < 0.05f; if (!okShut) wrong++;
                Log($"{name}: open, from behind (\"{says}\"): {(okShut ? "it shuts, " + from : "WRONG: " + from + $" state {door.State}")}");
            }
            // ---- floor hatches: pushed open from underneath, pulled shut from underneath by the ladder's top rungs,
            //      and shut from above at the rim where the ring was
            var ladders = FindObjectsByType<Ladder>(FindObjectsSortMode.None).Where(l => l.lid != null).ToList();
            if (ladders.Count == 0) Log("no floor hatch in this house: hatches not checked");
            me.SetThirdPerson(false);      // (from my own eyes: behind the head the camera is the thing that looks)
            foreach (var ladder in ladders)
            {
                var lid = ladder.lid; string hn = ladder.name;
                System.Func<Vector3, RaycastHit?> look = at =>
                {
                    var d = at - me.head.position; me.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg);
                    return null;
                };
                var lc = ladder.GetComponent<Collider>(); if (lc == null) { Log($"{hn}: WRONG: the ladder has nothing to look at"); wrong++; continue; }
                lid.Set(0); yield return new WaitForSeconds(1.5f);
                me.Warp(ladder.bottom); yield return new WaitForSeconds(0.4f);
                var low = new Vector3(lc.bounds.center.x + 0.2f, ladder.bottom.y + 1.0f, lc.bounds.center.z);      // (a rail: between the rungs there is only the wall behind)
                for (int i = 0; i < 4; i++) { look(low); yield return null; }
                bool sawLow = me.LookingAt(out var h1) && h1.collider == lc;
                if (sawLow) ladder.Use(me);
                yield return new WaitForSeconds(1.5f);
                bool opened = lid.State != 0;
                Log($"{hn}: from underneath, Use on the ladder {(opened ? "pushes the hatch open" : $"WRONG: did not open it (ladder looked at: {sawLow})")}"); if (!opened) wrong++;
                var high = new Vector3(lc.bounds.center.x + 0.2f, Mathf.Lerp(ladder.bottom.y, ladder.top.y, 0.8f), lc.bounds.center.z);
                for (int i = 0; i < 4; i++) { look(high); yield return null; }
                bool sawHigh = me.LookingAt(out var h2) && h2.collider == lc, shuts = sawHigh && ladder.Shuts(me, h2.point);
                float yWas = me.transform.position.y;
                if (sawHigh) ladder.Use(me);
                yield return new WaitForSeconds(1.5f);
                bool shut = lid.State == 0 && Mathf.Abs(me.transform.position.y - yWas) < 0.5f;
                Log($"{hn}: from underneath, Use on the ladder's top rungs {(shut ? "pulls the hatch shut over my head (I stay below)" : $"WRONG: state {lid.State}, top rungs looked at {sawHigh} at {(sawHigh ? h2.point.y - ladder.bottom.y : 0):0.00} m up, said to shut {shuts}, I moved {me.transform.position.y - yWas:0.00} m; within 6 m I see {(me.LookingAt(out var f2, 6f) ? f2.collider.name + $" at {f2.distance:0.00} m" : "nothing")}; head {me.head.position}, aiming at {high}, head looks {me.head.forward}")}"); if (!shut) wrong++;
                // from above: open it by its ring, then shut it at the rim
                lid.Set(1); yield return new WaitForSeconds(1.5f);
                me.Warp(ladder.top); yield return new WaitForSeconds(0.4f);
                var rim = ladder.transform.parent.GetComponentsInChildren<SecretSpot>().FirstOrDefault(s => s.hintOpen != null && s.transform.parent == ladder.transform.parent);
                if (rim == null) { Log($"{hn}: WRONG: no rim to shut it by from above"); wrong++; continue; }
                for (int i = 0; i < 4; i++) { look(rim.transform.position); yield return null; }
                bool sawRim = me.LookingAt(out var h3) && h3.collider != null && h3.collider.GetComponent<SecretSpot>() == rim;
                if (sawRim) rim.Use(me);
                yield return new WaitForSeconds(1.5f);
                bool shutAbove = lid.State == 0;
                Log($"{hn}: from above, with the hatch open, Use on the rim where the ring was {(shutAbove ? "slides it shut" : $"WRONG: state {lid.State}, rim looked at {sawRim} (saw {(h3.collider != null ? h3.collider.name : "nothing")}); within 6 m I see {(me.LookingAt(out var f3, 6f) ? f3.collider.name + $" at {f3.distance:0.00} m" : "nothing")}; head {me.head.position}, rim at {rim.transform.position}, head looks {me.head.forward}")}"); if (!shutAbove) wrong++;
            }
            Log($"done: {wrong} wrong");
        }
    }
}
