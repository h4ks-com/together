using System.Collections;
using System.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.Player;
using Together.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Games
{
    /// <summary>-tg-fishtest host|guest|alone: the rod taken, a cast onto the nearest water, a nibble pulled too early,
    /// a bite missed, a line snapped by reeling against a run, a fish played and landed, the catch as food; a second
    /// game sees the float. Silent; nothing of hers read or saved; bites come quickly.</summary>
    public class FishingTest : MonoBehaviour
    {
        public static string Role() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-fishtest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        int _bad; string _role; FirstPersonController _me;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[FishTest] {_role} {(ok ? "ok" : "WRONG")}: {s}"); }
        static Vector3 Floor(Vector3 p) => Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var h, 8f, ~0, QueryTriggerInteraction.Ignore) ? h.point : p;
        void Aim(Vector3 at) { var d = at - _me.head.position; _me.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg); }
        IEnumerator Click(Vector3? at = null) { for (int i = 0; i < 3; i++) { if (at.HasValue) Aim(at.Value); yield return null; } Controls.Press("fire"); yield return null; yield return null; }
        IEnumerator Until(System.Func<bool> done, float most) { float t = Time.time + most; while (!done() && Time.time < t) yield return null; }

        /// <summary>Dry ground to stand on with deep enough water eight metres on, as near the house as there is.</summary>
        public static bool Bank(Vector3 from, out Vector3 stand, out Vector3 water)
        {
            stand = water = default;
            for (float r = 6f; r < 500f; r += 6f)
                for (int a = 0; a < 32; a++)
                {
                    var dir = Quaternion.Euler(0, a * 11.25f, 0) * Vector3.forward; var p = from + dir * r;
                    float g = Ground.Height(PlanDoc.Plan(p));
                    if (float.IsNaN(g) || g < Together.Town.TownPlan.Sea + 0.35f || g > Together.Town.TownPlan.Sea + 2.5f || !Together.Build.Ride.Outside(p)) continue;
                    for (int b = 0; b < 24; b++)
                    {
                        var to = Quaternion.Euler(0, (b % 8) * 45f, 0) * Vector3.forward; var w = p + to * (8f + 5f * (b / 8)); w.y = g;
                        if (!Water.Over(w, out float s, out float bed) || s - bed < 0.7f || Fishing.KindAt(w, out _) == "pool") continue;
                        var mid = p + to * 3f; float gm = Ground.Height(PlanDoc.Plan(mid)); if (float.IsNaN(gm) || gm > g + 0.6f) continue;
                        stand = new Vector3(p.x, g, p.z); water = new Vector3(w.x, s, w.z); return true;
                    }
                }
            return false;
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; Fishing.TestQuick = true; _role = Role(); yield return new WaitForSeconds(_role == "guest" ? 6f : 10f);
            _me = Media.Radio.LocalPlayer(); var me = _me; var net = NetGame.Instance; NetGame.AutoWalkPaused = true;
            if (Mouse.current == null) InputSystem.AddDevice<Mouse>();
            me.scripted = true; me.SetThirdPerson(false);
            if (_role == "guest") { yield return Guest(); yield break; }
            if (_role == "host") { float wait = Time.time + 45f; while (net.Others.Count() < 1 && Time.time < wait) yield return null; yield return new WaitForSeconds(2f); }
            var big = StreetDoc.Home; var home = PlanDoc.World((big.x0 + big.x1) / 2, Mathf.Min(big.y0, big.y1) - 4f, 0.05f);
            if (!Bank(home, out var stand, out var water))
            {
                float lowest = 99, nearWet = 9999, deep = 0; int nan = 0, n = 0;
                for (float r = 6f; r < 500f; r += 6f) for (int a = 0; a < 32; a++)
                {
                    var p = home + Quaternion.Euler(0, a * 11.25f, 0) * Vector3.forward * r; float g = Ground.Height(PlanDoc.Plan(p)); n++;
                    if (float.IsNaN(g)) { nan++; continue; } lowest = Mathf.Min(lowest, g);
                    p.y = Together.Town.TownPlan.Sea; if (Water.Over(p, out float s, out float bed) && Fishing.KindAt(p, out _) != "pool") { if (r < nearWet) nearWet = r; deep = Mathf.Max(deep, s - bed); }
                }
                Debug.Log($"[FishTest] of {n} spots {nan} have no ground; the lowest ground {lowest:0.00} (sea {Together.Town.TownPlan.Sea:0.00}); nearest town water {nearWet:0} m, deepest {deep:0.0} m; home {home}");
            }
            if (stand == default) { Say(false, "no bank with water beside it within 500 m of the house"); Debug.Log("[FishTest] done: 1 wrong"); yield break; }
            me.Warp(stand + Vector3.up * 0.3f); yield return new WaitForSeconds(4f);
            Fishing.Ensure(); var fi = Fishing.One;
            string kind = Fishing.KindAt(water, out _);
            Say(kind == "sea" || kind == "fresh", $"a bank {Vector3.Distance(home, stand):0} m from the house, my feet {me.transform.position.y - water.y:0.00} m above the water 8 m on; the water there is \"{kind}\"");

            // ---- the rod, and the fish as food
            string key = HouseLayout.NewKey(); net.SendHandPlace(new HouseLayout.State { key = key, id = "fishing_rod", present = true, pos = me.transform.position + Vector3.right * 0.5f + Vector3.up * 0.1f, rot = Quaternion.identity });
            yield return new WaitForSeconds(0.8f);
            var rod = Placed.All.TryGetValue(key, out var rp) && rp != null ? rp.GetComponent<Tool>() : null;
            if (rod == null || !rod.rod) { Say(false, "the fishing rod is not a thing to hold"); Debug.Log("[FishTest] done: 1 wrong"); yield break; }
            Holder.Take(rod); yield return new WaitForSeconds(0.5f);
            var parts = Fishing.Of(rod); var perch = Food.Get("food_perch");
            float up = Vector3.Dot((parts.TipWorld - rod.transform.TransformPoint(parts.grip)).normalized, Vector3.up);
            Say(Holder.Current == rod && parts.floatT != null && parts.crank != null && up > 0.8f && perch != null && perch.kind == "fish" && !Food.All.Contains(perch) && Kitchen.Label("food_perch") == "perch" && Wares.PriceOf("fishing_rod") > 0,
                $"the rod in my hand, carried tip up ({Mathf.Asin(up) * Mathf.Rad2Deg:0} degrees), {(parts.TipWorld - rod.transform.TransformPoint(parts.grip)).magnitude:0.00} m from grip to tip, with its float and reel handle; {Food.Money(Wares.PriceOf("fishing_rod"))} in the Home store; a perch is food (\"{Kitchen.Label("food_perch")}\", {perch?.kind}, {perch?.seconds:0} s in a pan) and not on the supermarket's shelves");

            // ---- looking at dry land: no cast; at the water: the float flies there
            {
                me.SetLook(Mathf.Atan2(stand.x - water.x, stand.z - water.z) * Mathf.Rad2Deg, 20); yield return null; yield return null;
                bool dry = !Fishing.AimWater(me, out _, out string why);
                for (int i = 0; i < 3; i++) { Aim(water); yield return null; } if (!Fishing.AimWater(me, out var seen, out string whyNot)) Debug.Log($"[FishTest] looking at the water, no cast: {whyNot} (eyes {me.head.position}, looking {me.head.forward}, at {water})");
                yield return Click(water); bool casting = fi.State == Fishing.Cast; float t0 = Time.time, top = 0;
                while (fi.State == Fishing.Cast && Time.time - t0 < 4f) { top = Mathf.Max(top, fi.Float.y - water.y); yield return null; }
                yield return new WaitForSeconds(0.3f);
                float off = Vector3.Distance(new Vector3(fi.Float.x, 0, fi.Float.z), new Vector3(seen.x, 0, seen.z)); Water.Over(fi.Float, out float surf, out _);
                Say(dry && casting && fi.State == Fishing.Wait && off < 1.5f && Mathf.Abs(fi.Float.y - surf) < 0.05f && top > 0.8f && Vector3.Distance(parts.floatT.position, fi.Float) < 0.01f && parts.floatT.lossyScale.x > 2.5f * parts.floatScale.x,
                    $"looking away from the water: \"{why}\". Looking at it and the button: cast, the float rose {top:0.0} m and came down {off:0.0} m from where I looked in {Time.time - t0:0.0} s, sitting {(fi.Float.y - surf) * 100f:0.0} cm off the surface, three times its size");
            }
            // ---- a nibble: pulling then loses it
            {
                yield return Until(() => fi.Nibbling, 4f); bool nib = fi.Nibbling; float dip = 0; for (float t1 = Time.time; Time.time - t1 < 0.25f;) { dip = Mathf.Max(dip, fi.Dip); yield return null; }
                yield return Click(); yield return null;
                Say(nib && dip > 0.01f && fi.State == Fishing.None && fi.LastLine.StartsWith("Too early") && !parts.out_ && Vector3.Distance(parts.floatT.localPosition, parts.floatHome) < 0.001f,
                    $"a nibble dipped the float {dip * 100f:0.0} cm; the button then: \"{fi.LastLine}\", the line is in and the float back on the rod");
            }
            // ---- a bite: left alone it gets away; hooked, and reeled against its run, the line snaps
            {
                Fishing.TestFish = kind == "sea" ? "sea_bass" : "carp";
                yield return Click(water); yield return Until(() => fi.State == Fishing.Wait, 4f);
                yield return Until(() => fi.State == Fishing.Bite, 5f); bool bite = fi.State == Fishing.Bite; float under = 0; string read = "";
                while (fi.State == Fishing.Bite) { under = Mathf.Max(under, fi.Dip); read = UI.Readout.Last + " / " + UI.Readout.LastUnder; yield return null; }
                string got = fi.LastLine;
                Say(bite && under > 0.1f && fi.State == Fishing.Wait && got.Contains("got away") && read.StartsWith("A bite!"), $"a bite: the float went {under * 100f:0} cm under, the screen said \"{read}\"; left alone: \"{got}\", and the float is waiting again");
                yield return Until(() => fi.State == Fishing.Bite, 6f); yield return null; Controls.Press("fire"); yield return null; yield return null;
                bool hooked = fi.State == Fishing.Fight && fi.Hooked != null; string what = fi.Hooked?.name; float cm = fi.Cm, most = 0, t0 = Time.time; string line = "";
                while (fi.State == Fishing.Fight && Time.time - t0 < 20f) { Controls.Press("fire"); most = Mathf.Max(most, fi.Tension); if (fi.Running) line = UI.Readout.LastUnder; yield return null; }
                Say(hooked && fi.State == Fishing.None && fi.LastLine.Contains("snapped") && fi.Caught == 0, $"the button on the bite: hooked ({what}, {cm:0} cm). Reeling without ever easing off: strain to {most:0.00}, \"{line}\", then after {Time.time - t0:0.0} s \"{fi.LastLine}\"");
            }
            // ---- played properly: reel while it rests, ease off while it runs
            {
                Fishing.TestFish = kind == "sea" ? "mackerel" : "trout";
                yield return Click(water); yield return Until(() => fi.State == Fishing.Bite, 9f); yield return null; Controls.Press("fire"); yield return null; yield return null;
                bool hooked = fi.State == Fishing.Fight; float line0 = fi.Line, most = 0, far = 0, t0 = Time.time, elev = 0; int runs = 0; bool was = false; var crank0 = parts.crank.localRotation; float turned = 0;
                while (fi.State == Fishing.Fight && Time.time - t0 < 60f)
                {
                    if (!fi.Running) Controls.Press("fire");
                    if (fi.Running && !was) runs++; was = fi.Running;
                    most = Mathf.Max(most, fi.Tension); far = Mathf.Max(far, fi.Line); elev = Mathf.Max(elev, fi.Elevation); turned = Mathf.Max(turned, Quaternion.Angle(crank0, parts.crank.localRotation));
                    yield return null;
                }
                float took = Time.time - t0; yield return new WaitForSeconds(0.8f);
                Placed fish = fi.LastKey != null && Placed.All.TryGetValue(fi.LastKey, out var fp) ? fp : null; var ing = fish != null ? Food.Get(fish.catalogueId) : null;
                float near = fish != null ? Vector3.Distance(fish.transform.position, me.transform.position) : 99; bool wet = fish != null && Water.At(fish.transform.position, out _, out _);
                Say(hooked && fi.Caught == 1 && fish != null && ing != null && ing.kind == "fish" && near < 1.5f && !wet && most < 1f && runs >= 1 && turned > 90f && Fishing.IsFresh(fish) && fi.State == Fishing.None && !parts.out_,
                    $"hooked {line0:0.0} m out and played: it ran {runs} time(s) (out to {far:0.0} m), strain never over {most:0.00}, the rod up to {elev:0} degrees, the reel's handle turning; landed in {took:0.0} s: {fi.LastLine}. It lies {near:0.0} m from me on dry ground, is food ({ing?.name}), and is marked as a fresh catch the animals leave alone ({(fish != null && Fishing.IsFresh(fish) ? "yes" : "no")}; handle turned {turned:0} degrees; float home {(!parts.out_ ? "yes" : "no")})");
                // picked up, it is something held like any food
                if (fish != null)
                {
                    Holder.PutDownAhead(me, null); yield return new WaitForSeconds(0.4f);
                    bool down = Holder.Current == null && rod.transform.position.y - me.transform.position.y < 0.3f && Mathf.Abs(Vector3.Dot(rod.transform.TransformDirection(parts.Axis), Vector3.up)) < 0.2f;
                    Hands.Instance.TestHold(fish); yield return new WaitForSeconds(0.5f);
                    bool held = Hands.Instance.Held == fish || Hands.Instance.Carried == fish;
                    Hands.Instance.TestLet(); yield return new WaitForSeconds(0.3f);
                    Say(down && held, $"the rod put down lies flat on the ground ({(down ? "yes" : "no")}); the fish taken in the hands as any food is ({(held ? "yes" : "no")})");
                }
            }
            yield return new WaitForSeconds(_role == "host" ? 3f : 0.2f);
            Debug.Log(_bad == 0 ? "[FishTest] done: 0 wrong" : $"[FishTest] done: {_bad} wrong");
        }

        IEnumerator Guest()
        {
            var fi = Fishing.One; float until = Time.time + 200f; bool waiting = false, fight = false, rodOut = false, home = false; float onWater = 99;
            while (Time.time < until)
            {
                fi = Fishing.One;
                if (fi != null)
                {
                    byte s = fi.OthersState(0);
                    if (s == Fishing.Wait) { waiting = true; var f = fi.OthersFloat(0); if (Water.Over(f, out float surf, out _)) onWater = Mathf.Min(onWater, Mathf.Abs(f.y - surf)); }
                    if (s == Fishing.Fight) fight = true;
                    if (s != Fishing.None && fi.OthersRod(0)) rodOut = true;
                    if (fight && rodOut && s == Fishing.None && !fi.OthersRod(0)) { if (Fishing.Fresh.Count > 0) { home = true; break; } }
                }
                var host = NetGame.Instance.Others.FirstOrDefault();
                if (host == null && (waiting || Time.time > until - 150f)) break;
                yield return null;
            }
            Say(waiting && fight && rodOut && home && onWater < 0.1f, $"the other game's line: seen waiting ({(waiting ? "yes" : "no")}) with the float {onWater * 100f:0} cm off the water, a fish on ({(fight ? "yes" : "no")}), the float out on their rod here ({(rodOut ? "yes" : "no")}), and back on the rod afterwards ({(home ? "yes" : "no")})");
            Debug.Log(_bad == 0 ? "[FishTest] guest done: 0 wrong" : $"[FishTest] guest done: {_bad} wrong");
        }
    }
}
