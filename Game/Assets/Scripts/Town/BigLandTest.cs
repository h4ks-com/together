using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.World;
using UnityEngine;

namespace Together.Town
{
    /// <summary>-tg-landbake "file": how far every piece of the big land strays, worked out over all of it and written down
    /// for the next build (Ground.Keep; Art/world/bake_levels.sh puts it in place). Silent, nothing else saved.</summary>
    public class LandBake : MonoBehaviour
    {
        public static string Role() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-landbake"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; float t0 = Time.realtimeSinceStartup;
            while (!Town.Ready && Time.realtimeSinceStartup - t0 < 300) yield return null;
            Debug.Log("[LandBake] done: " + (Town.Ready ? Ground.Keep(Role()) : "the island never stood"));
        }
    }

    /// <summary>-tg-biglandtest: the big land, checked. One ground: the same height at a page's edge from both sides, and the
    /// island's rectangle meeting the land round it without a step. What is stood on is the ground as drawn, wherever
    /// somebody goes. How far pieces stray, as kept, is never less than the truth. Somebody walking, and somebody put down
    /// far away, stands on it. No light through it from the air, by a river, in the mountains. The water: rivers never run
    /// up, lie in their beds, lakes are held. And what it costs a frame to run and to fly. Silent, nothing saved.</summary>
    public class BigLandTest : MonoBehaviour
    {
        public static string Role() => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-biglandtest") >= 0 ? "on" : null;
        static int _bad;
        static void Log(string s) => Debug.Log("[BigLandTest] " + s);
        static void Say(bool ok, string s) { if (!ok) _bad++; Log((ok ? "RIGHT: " : "WRONG: ") + s); }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; float t0 = Time.realtimeSinceStartup;
            while (!Town.Ready && Time.realtimeSinceStartup - t0 < 300) yield return null;
            if (!Town.Ready) { Log("done: the island never stood"); yield break; }
            yield return new WaitForSeconds(4f);
            if (!Ground.HasBig) { Log("done: WRONG: there is no big land in this build"); yield break; }
            var me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true; me.aiDriven = true; var cc = me.GetComponent<CharacterController>();
            var F = (WorldField)Ground.Field; var rnd = new System.Random(11); float R() => (float)rnd.NextDouble(); float Rx() => BigLand.OldX + 40 + R() * (BigLand.OldSize - 80); float Rz() => BigLand.OldZ + 40 + R() * (BigLand.OldSize - 80);
            Log($"{BigLand.Rivers.Length} rivers and streams, {BigLand.Roads.Length} roads, {BigLand.Bridges.Length} bridges, {BigLand.Lakes.Length} lakes; {Ground.FirmShown()}; {Ground.Shown()}");

            // ---- one height at every spot, however it is come by
            float worst = 0; Vector3 at = default; int n = 0;
            for (int k = 0; k < 300; k++)
            {
                int a = rnd.Next(0, WorldField.Pages - 1), b = rnd.Next(0, WorldField.Pages - 1); var p = F.Loose(a, b); var q = F.Loose(a + 1, b);
                for (int m = 0; m < 40; m++) { int j = b * WorldField.Page + rnd.Next(0, WorldField.Page + 1), i = (a + 1) * WorldField.Page + rnd.Next(-3, 4); float u = p.Get(i, j), v = q.Get(i, j), w = F.Get(i, j), d = Mathf.Max(Mathf.Abs(u - v), Mathf.Abs(u - w)); n++; if (d > worst) { worst = d; at = new Vector3(F.X(i), u, F.Z(j)); } }
            }
            Say(worst < 0.0011f, $"pages agree at their edges and with the ground asked for by itself: {n} places, furthest apart {worst * 1000:0.00} mm at {at}");
            // ---- the island's rectangle: no step where it ends
            worst = 0; n = 0; var isle = F.IsleRect;
            for (int side = 0; side < 4; side++) for (int k = 0; k <= (side < 2 ? isle.width : isle.height); k += 3)
            {
                int i = side == 0 || side == 1 ? isle.xMin + k : side == 2 ? isle.xMin : isle.xMax, j = side == 0 ? isle.yMin : side == 1 ? isle.yMax : isle.yMin + k; int di = side == 2 ? -1 : side == 3 ? 1 : 0, dj = side == 0 ? -1 : side == 1 ? 1 : 0;
                float inn = F.Get(i - di, j - dj), on = F.Get(i, j), o = F.Get(i + di, j + dj), bend = BigLand.Lined(F.X(i), F.Z(j)) || Rail.Near(F.X(i), F.Z(j), 60) ? 0 : Mathf.Abs(inn - 2 * on + o); n++;      // (a brook's bank is a bend of its own)
                if (bend > worst) { worst = bend; at = new Vector3(F.X(i), on, F.Z(j)); }
                float want = BigLand.At(F.X(i), F.Z(j)); if (Mathf.Abs(want - on) > 0.004f && Mathf.Abs(want - on) > worst) { worst = Mathf.Abs(want - on); at = new Vector3(F.X(i), on, F.Z(j)); }
            }
            Say(worst < 0.25f, $"the island's ground runs on into the land round it: {n} places along its edge, the sharpest bend over a meter {worst * 100:0.0} cm at {at}");
            // ---- the join: how steep the ground is where one becomes the other
            { int steep = 0, all = 0; float most = 0; Vector3 mostAt = default; for (int j = isle.yMin; j < isle.yMax; j += 8) for (int i = isle.xMin; i < isle.xMax; i += 8) { float own = BigLand.Own(F.X(i), F.Z(j)); if (own <= 0.001f || own >= 0.999f) continue; float g = 1 - F.Normal(i, j, 4).y, slope = Mathf.Tan(Mathf.Acos(1 - g)); all++; if (slope > 0.6f) steep++; if (slope > most) { most = slope; mostAt = new Vector3(F.X(i), F.Get(i, j), F.Z(j)); } } Say(all > 0 && steep < all * 0.003f, $"where the island's land becomes the big land's: {all} places, {steep} of them steeper than 31 degrees, the steepest {Mathf.Atan(most) * Mathf.Rad2Deg:0} degrees at {mostAt}"); }
            // ---- how far pieces stray
            worst = 0; n = 0; for (int k = 0; k < 60; k++) { int a = rnd.Next(0, WorldField.Pages), b = rnd.Next(0, WorldField.Pages); float s = Ground.KeptShort(a, b); n++; if (s > worst) worst = s; }
            Say(worst < 0.0011f, $"how far each piece strays, as kept, is never less than it does: {n} blocks, short by {worst * 1000:0.0} mm at most");

            // ---- stood on = drawn, wherever somebody is
            var spots = new List<Vector3>(); for (int k = 0; k < 4000 && spots.Count < 24; k++) { float x = Rx(), z = Rz(); float y = BigLand.At(x, z); if (y > TownPlan.Sea + 1 && BigLand.Own(x, z) < 0.01f && F.Normal(F.I(x), F.J(z), 4).y > 0.8f && BigLand.LakeAt(x, z) == null && BigLand.RiverOut(x, z) > 4) spots.Add(new Vector3(x, y, z)); }
            worst = 0; n = 0; int none = 0, fell = 0; float slowest = 0; var said = new List<string>();
            foreach (var s in spots)
            {
                me.Warp(s + Vector3.up * 0.15f); float began = Time.realtimeSinceStartup; Ground.FirmNow(s); slowest = Mathf.Max(slowest, Time.realtimeSinceStartup - began);
                for (int f = 0; f < 45; f++) yield return null;
                float feet = me.transform.position.y, g = F.At(me.transform.position.x, me.transform.position.z); if (Mathf.Abs(feet - g) > 0.35f) { fell++; said.Add($"{me.transform.position} is {feet - g:0.00} m off the ground"); }
                for (int k = 0; k < 60; k++) { float x = s.x + (R() - 0.5f) * 60, z = s.z + (R() - 0.5f) * 60, want = F.At(x, z); if (!Ground.Firm(new Vector3(x, 0, z))) { none++; continue; } if (!Physics.Raycast(new Vector3(x, want + 60, z), Vector3.down, out var h, 90, ~0, QueryTriggerInteraction.Ignore) || !Ground.Is(h.collider)) { none++; continue; } n++; float d = Mathf.Abs(h.point.y - want); if (d > worst) { worst = d; at = h.point; } }
            }
            Say(n > 1000 && worst < 0.012f, $"what is stood on is the ground as drawn: {n} places round {spots.Count} spots all over the land, furthest apart {worst * 1000:0.0} mm at {at} ({none} not firm yet or under something)");
            Say(fell == 0, $"put down far away, you stand on the ground there: {spots.Count - fell} of {spots.Count}{(said.Count > 0 ? "; " + string.Join("; ", said.Take(4)) : "")}; the ground made firm in {slowest * 1000:0} ms at most");
            // the coarse ground everywhere: a line down always meets it
            { int miss = 0; float far = 0; for (int k = 0; k < 4000; k++) { float x = Rx(), z = Rz(), want = F.At(x, z); if (!Physics.Raycast(new Vector3(x, want + 80, z), Vector3.down, out var h, 200, ~0, QueryTriggerInteraction.Ignore)) miss++; else if (Ground.Is(h.collider) && !Ground.Firm(h.point)) far = Mathf.Max(far, Mathf.Abs(h.point.y - want)); } Say(miss == 0, $"everywhere has ground that a line of sight meets: {4000 - miss} of 4000 (the coarse ground is up to {far:0.0} m off the true one)"); }

            // ---- walking a long way, over the edges of tiles
            { var s = spots.OrderBy(q => q.y).ElementAt(spots.Count / 2); me.Warp(s + Vector3.up * 0.2f); yield return null; Ground.FirmNow(s); int off = 0, steps = 0; float gap = 0; var dir = new Vector3(0.8f, 0, 0.6f); if (cc != null) for (int f = 0; f < 900; f++) { cc.Move(dir * 5.5f / 60f + Vector3.down * 8f / 60f); yield return null; var p = me.transform.position; if (p.y < TownPlan.Sea) break; float g = F.At(p.x, p.z), d = Mathf.Abs(p.y - g); steps++; gap = Mathf.Max(gap, d); if (d > 0.6f) off++; } Say(steps > 100 && off < steps * 0.02f, $"walking {(me.transform.position - s).magnitude:0} m across country keeps to the ground: {off} of {steps} frames more than 60 cm off it (at most {gap:0.00} m); {Ground.FirmShown()}"); }

            // ---- the water
            {
                int up = 0, high = 0, checkedAt = 0; float over = 0; string where = "";
                foreach (var r in BigLand.Rivers) for (int k = 0; k < r.x.Length; k++) { if (k > 0 && r.y[k] > r.y[k - 1] + 0.001f) up++; if (k % 3 != 0) continue; float bed = F.At(r.x[k], r.z[k]); checkedAt++; if (bed > r.y[k] - 0.05f) { high++; if (bed - r.y[k] > over) { over = bed - r.y[k]; where = $"{r.name} at ({r.x[k]:0}, {r.z[k]:0})"; } } }
                Say(up == 0, $"no river runs uphill: {up} places where one does"); Say(high < checkedAt * 0.01f, $"rivers lie in their beds: {high} of {checkedAt} places dry{(high > 0 ? $", the worst {over:0.0} m at {where}" : "")}");
                int wet = 0, swim = 0; foreach (var r in BigLand.Rivers) { int k = r.x.Length / 2; var p = new Vector3(r.x[k], r.y[k] - 0.1f, r.z[k]); wet++; if (Water.At(p, out float surf, out _) && Mathf.Abs(surf - r.y[k]) < 0.3f) swim++; } foreach (var l in BigLand.Lakes) { var p = new Vector3(l.x + (l.islet > 0 ? l.islet + 5f : 0f), l.y - 0.3f, l.z); wet++; if (Water.At(p, out float surf, out _) && Mathf.Abs(surf - l.y) < 0.05f) swim++; else Log($"   no water in {l.name} at ({l.x:0}, {l.z:0}): the ground there is {F.At(l.x, l.z):0.0}, its water at {l.y:0.0}"); } Say(swim >= wet * 0.98f, $"rivers and lakes are water to be in: {swim} of {wet}");
                int onLand = 0; for (int k = 0; k < 6000; k++) { float x = Rx(), z = Rz(), y = F.At(x, z); if (y > TownPlan.Sea + 0.4f && BigLand.RiverOut(x, z) > 1.5f && BigLand.LakeAt(x, z) == null && Water.Over(new Vector3(x, y, z), out float su, out _) && su > y + 0.05f) onLand++; } Say(onLand == 0, $"no water stands on dry land: {onLand} of 6000 places");
            }

            // ---- the bridges
            {
                int walked = 0, asked = 0; float tallest = 0; var bad = new List<string>(); foreach (var c in Crossings.One != null ? Crossings.One.All : new List<Crossings.Crossing>())
                {
                    asked++; var dir = c.b - c.a; dir.y = 0; float long2 = dir.magnitude; dir /= long2; var from = c.a - dir * 8f; from.y = F.At(from.x, from.z) + 0.15f; me.Warp(from); Ground.FirmNow(from); yield return new WaitForSeconds(0.4f); float was = float.NaN, step = 0; bool hole = false; string spot = "";
                    for (float s = -4f; s <= long2 + 4f; s += 0.2f) { var p = c.a + dir * s; if (!Physics.Raycast(new Vector3(p.x, Mathf.Max(c.a.y, c.b.y) + 3f, p.z), Vector3.down, out var h, 30, ~0, QueryTriggerInteraction.Ignore)) { hole = true; continue; } if (!float.IsNaN(was) && Mathf.Abs(h.point.y - was) > step) { step = Mathf.Abs(h.point.y - was); spot = $"{s:0.0} m along, onto {h.collider.name} of {h.collider.transform.root.name}"; } was = h.point.y; }
                    if (!hole && step < 0.28f) walked++; else bad.Add($"{c.go.name}: a step of {step:0.00} m {spot}{(hole ? ", a hole" : "")}"); tallest = Mathf.Max(tallest, step); Log($"{c.go.name}: {c.bays} bays, stretched {c.stretch:0.00}, the biggest step {step:0.00} m {spot}");
                }
                Say(asked == BigLand.Bridges.Length && walked == asked, $"every bridge can be walked over from road to road: {walked} of {asked}, the biggest step {tallest:0.00} m{(bad.Count > 0 ? "; not: " + string.Join("; ", bad) : "")}");
            }

            // ---- what there is to find, and the weather of each land
            {
                Finds.TestFresh(); int before = UI.MapMarks.Spots.Count, known = Finds.All.Count(Finds.Has); var lost = new List<string>(); foreach (var p in Finds.All.Where(q => !Finds.Has(q)).ToList())      // (the city's own stations are known from the start)
                {
                    bool got = false; for (int tr = 0; tr < 6000 && !got; tr++) { float r = tr * 0.25f, a2 = tr * 2.4f; var q = p.at + new Vector3(Mathf.Cos(a2) * r, 0, Mathf.Sin(a2) * r); q.y = p.at.y < F.At(p.at.x, p.at.z) - 6 || p.at.y > F.At(p.at.x, p.at.z) + 200 ? p.at.y : Mathf.Max(F.At(q.x, q.z), p.kind == Finds.Kind.Water ? p.at.y : -9f); got = Finds.At(q).Any(z => z.name == p.name); }
                    if (!got) lost.Add(p.name); else Finds.Add(p);
                }
                Say(lost.Count == 0 && Finds.All.Count >= 15, $"each of the {Finds.All.Count} places to find can be come to: {string.Join(", ", Finds.All.Select(p => p.name))}{(lost.Count > 0 ? "; not: " + string.Join(", ", lost) : "")}");
                Say(UI.MapMarks.Spots.Count == before + Finds.All.Count - known - lost.Count, $"names on the map only once found: {before} before, {UI.MapMarks.Spots.Count} after"); Finds.TestFresh();
                string Air(BigLand.Kind k, System.Func<Weather.Sky, float> of, float over) { for (int tr = 0; tr < 40000; tr++) { float x = Rx(), z = Rz(); if (BigLand.KindOf(x, z) != k) continue; var s = new float[BigLand.Kinds]; BigLand.Shares(x, z, s); if (s[(int)k] < 0.95f) continue; var at = new Vector3(x, F.At(x, z), z); int some = 0, all2 = 0; for (double t = 0; t < 86400 * 5; t += 97) { all2++; if (of(Weather.At(at, 0.5f, t)) > over) some++; } return $"{100f * some / all2:0} %"; } return "?"; }
                Log($"the weather, over five days: snow in the Teeth {Air(BigLand.Kind.frost, s => s.snow, 0.1f)} of the time (thick {Air(BigLand.Kind.frost, s => s.snow, 0.7f)}), rain in the Steam {Air(BigLand.Kind.jungle, s => s.rain, 0.1f)}, on the Moor {Air(BigLand.Kind.moor, s => s.rain, 0.1f)}, on the Downs {Air(BigLand.Kind.farm, s => s.rain, 0.1f)}, blowing sand {Air(BigLand.Kind.dunes, s => s.sand, 0.5f)}, mist on the Fen {Air(BigLand.Kind.marsh, s => s.mist, 0.5f)}");
                var town = Weather.At(new Vector3(-250, 5, 60), 0.5f, 12345); Say(town.snow + town.rain + town.sand + town.ash + town.mist + town.flies + town.pollen < 0.001f, "the city keeps the weather it had");
            }

            // ---- the signposts
            {
                var signs = WaySigns.All; int wrong = 0, inRoad = 0; foreach (var s in signs) { if (s.arms.Select(a => a.name).Distinct().Count() != s.arms.Count || s.arms.Any(a => a.far < 20 || a.way.sqrMagnitude < 0.9f)) wrong++; if (BigLand.RoadOut(s.at.x, s.at.z) < 0.6f || Mathf.Abs(F.At(s.at.x, s.at.z) - s.at.y) > 0.2f) inRoad++; Log($"signpost {(s.where != null ? "at " + s.where : $"at ({s.at.x:0}, {s.at.z:0})")}: {string.Join("; ", s.arms.Select(a => $"{a.name} {a.far / 1000f:0.0} km {Shrines.Wind(a.way.x, a.way.y)}"))}"); }
                Say(signs.Count >= 8 && wrong == 0 && inRoad == 0, $"{signs.Count} signposts, {wrong} that say something twice or nothing, {inRoad} in a road or off the ground; every town is named on {BigLand.Towns.Count(t => signs.Any(s => s.arms.Any(a => a.name == t.name)))} of {BigLand.Towns.Length}");
            }

            // ---- what a place sounds like
            {
                LandSounds.Heard Ear(Vector3 p, float night = 0, float wet = 0) => LandSounds.At(new Vector3(p.x, Mathf.Max(TownPlan.Sea, BigLand.At(p.x, p.z)) + 1.6f, p.z), night, wet); var riv = BigLand.Rivers.OrderByDescending(r => r.x.Length).First(); int mid = riv.x.Length / 2; var by = Ear(new Vector3(riv.x[mid] + 6, 0, riv.z[mid])); var fall = Ear(LandSounds.Biggest + Vector3.right * 30); var off = LandSounds.Biggest; var far = LandSounds.At(off + new Vector3(0, 400, 0), 0, 0);
                Say(LandSounds.Falls > 3 && by.brook > 0.15f && (by.brookAt - new Vector3(riv.x[mid], riv.y[mid], riv.z[mid])).magnitude < 12 && fall.fall > 0.3f && far.fall < fall.fall * 0.2f, $"by {riv.name} there is water to hear ({by.brook:0.00} at {by.brookAt}); {LandSounds.Falls} falls, the biggest at {LandSounds.Biggest}: {fall.fall:0.00} beside it, {far.fall:0.00} from 400 m over it");
                var dock = SeaLines.All.Count > 0 ? SeaLines.All[0].piers[2] : null; var shore = dock != null ? Ear(new Vector3(dock.foot.x, 0, dock.foot.y)) : default; Vector3 Of(BigLand.Kind k) { for (int i = 0; i < 4000; i++) { float x = BigLand.X0 + Flora.Rnd(i, 1, 9) * BigLand.Size, z = BigLand.Z0 + Flora.Rnd(i, 2, 9) * BigLand.Size; if (BigLand.KindOf(x, z) == k && BigLand.At(x, z) > 3 && BigLand.Own(x, z) < 0.01f) return new Vector3(x, 0, z); } return default; }
                var wood = Ear(Of(BigLand.Kind.wood)); var night = Ear(Of(BigLand.Kind.savanna), 1); var day = Ear(Of(BigLand.Kind.savanna)); var frost = Ear(Of(BigLand.Kind.frost), 1); var wetNight = Ear(Of(BigLand.Kind.savanna), 1, 1); var fire = BigLand.Fire is Vector3 fm ? LandSounds.At(fm + Vector3.up * 90, 0, 0) : default;
                Say(dock == null || shore.surf > 0.3f && (shore.surfAt - new Vector3(dock.foot.x, TownPlan.Sea, dock.foot.y)).magnitude < 60, $"waves at {(dock != null ? dock.stop : "no pier")}: {shore.surf:0.00}"); Say(wood.leaves > 0.2f && night.crickets > 0.5f && day.crickets == 0 && wetNight.crickets < 0.05f && frost.crickets < 0.1f && frost.air > 0.3f && (BigLand.Fire == null || fire.lava > 0.7f), $"leaves in the wood {wood.leaves:0.00}, crickets on a warm night {night.crickets:0.00}, by day {day.crickets:0.00}, in the rain {wetNight.crickets:0.00}, in the snow {frost.crickets:0.00}; thin air there {frost.air:0.00}; over the fire {fire.lava:0.00}");
                foreach (var what in new[] { "brook", "fall", "surf", "lap", "wash" }) Say(LandSounds.Recorded(what) != null && LandSounds.Recorded(what).length > 30, $"the recorded sound of {what}"); foreach (var what in new[] { "leaves", "air", "crickets", "insects", "lava" }) { var d = LandSounds.Make(what); float peak = 0, sum = 0, step = 0; int cross = 0, bad = 0; for (int i = 0; i < d.Length; i++) { if (float.IsNaN(d[i])) bad++; peak = Mathf.Max(peak, Mathf.Abs(d[i])); sum += d[i] * d[i]; if (i >= 2) { step = Mathf.Max(step, Mathf.Abs(d[i] - d[i - 2])); if (d[i] > 0 != d[i - 2] > 0) cross++; } } float seam = Mathf.Max(Mathf.Abs(d[0] - d[d.Length - 2]), Mathf.Abs(d[1] - d[d.Length - 1])), rms = Mathf.Sqrt(sum / d.Length); Say(bad == 0 && peak <= 0.951f && rms > 0.01f && seam <= step, $"the sound of {what}: {d.Length / 64000f:0} s, loudest {peak:0.00}, on the whole {rms:0.000}, crossing the middle {cross / (d.Length / 32000f) / 2:0} times a second, its seam {seam:0.000} (the biggest step in it {step:0.000})"); yield return null; }
                // (and played, with every one of them muted: beside that brook, then far from any)
                LandSounds.TestOn = true; LandSounds.Begin(Town.One.transform); LandSounds.TestOn = false; var ear = Media.Radio.LocalPlayer(); void To(Vector3 p) { p.y = Mathf.Max(TownPlan.Sea, BigLand.At(p.x, p.z)) + 0.2f; Ground.FirmNow(p); ear.Warp(p); }
                float heard0 = Time.realtimeSinceStartup; To(new Vector3(riv.x[mid] + riv.half[mid] + 3, 0, riv.z[mid])); while (Time.realtimeSinceStartup - heard0 < 9) yield return null; float near = LandSounds.One.LoudOf("brook", out var where); float gap = (where - new Vector3(riv.x[mid], riv.y[mid], riv.z[mid])).magnitude; var dunes = Of(BigLand.Kind.dunes); To(dunes); heard0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - heard0 < 7) yield return null; float gone = LandSounds.One.LoudOf("brook", out _), air = LandSounds.One.LoudOf("air", out _);
                Say(near > 0.03f && gap < 20 && gone < 0.01f && air > 0.01f, $"played (muted): the brook {near:0.00} loud, {gap:0} m from the spot; out on the sands it has gone ({gone:0.00}) and there is the wind ({air:0.00})"); To(Vector3.zero); yield return new WaitForSeconds(1);
            }

            // ---- border stones, watchtowers, sock trees
            {
                int bad = 0; string which = ""; foreach (var m in Landmarks.All) { var lake = BigLand.LakeAt(m.at.x, m.at.z); if (m.at.y < TownPlan.Sea + 0.8f || lake != null || BigLand.Lined(m.at.x, m.at.z) && BigLand.RoadOut(m.at.x, m.at.z) < (m.tower ? 5f : 1f) || BigLand.InTown(m.at.x, m.at.z, 10f)) { bad++; which += " " + m.name; } Log($"{m.name} at ({m.at.x:0}, {m.at.y:0}, {m.at.z:0})"); } foreach (var t in Shrines.Trees) Log($"{t.name} at ({t.at.x:0}, {t.at.y:0}, {t.at.z:0}), {BigLand.RoadOut(t.at.x, t.at.z):0.0} m from the road");
                int stones = Landmarks.All.Count(m => !m.tower), towers = Landmarks.All.Count(m => m.tower); Say(bad == 0 && stones >= Telling.Strokes && towers >= 5 && Shrines.Trees.Count >= 6 && Landmarks.All.Select(m => m.name).Distinct().Count() == Landmarks.All.Count, $"{stones} border stones, {towers} watchtowers, {Shrines.Trees.Count} sock trees; {bad} stand wrong{which}"); foreach (var m in Landmarks.All.Where(m => m.tower).Take(2)) Log($"from {m.name}: {Landmarks.View(m)}");
                Telling.TestFresh(); int k = 0; foreach (var m in Landmarks.All.Where(m => !m.tower).Take(Telling.Strokes)) if (Telling.Trace(m.id, out int have) && have == ++k) { } Say(k == Telling.Strokes && Telling.Whole && !Telling.Trace(Landmarks.All.First(m => !m.tower).id, out _) && Enumerable.Range(0, Telling.Strokes).All(i => Telling.Stroke(i).Length > 4 && Telling.Stroke(i).All(p => Mathf.Abs(p.x) <= 1f && Mathf.Abs(p.y) <= 1f)) && Gifts.Wind > 1.03f && Telling.Page().Contains("footprint"), $"eight stones give the eighth mark, line by line ({k})"); Telling.TestFresh();
            }

            // ---- the ways on foot over it
            {
                var town = Town.One.Land; while (!FarWays.Warm().IsCompleted) yield return null; int found = 0, asked = 0, wet = 0, cliff = 0; float slow = 0, all = 0; var not = new List<string>(); var starts = new[] { new Vector2(300, 520), new Vector2(-300, 1000) };
                var ends = BigLand.Towns.Select(t => (t.name, at: new Vector2(-t.at.x, -t.at.z))).Concat(BigLand.Seats.Where(t => !t.under).Select(t => (t.name, at: new Vector2(-t.at.x, -t.at.z)))).ToList();
                foreach (var (name, end) in ends)
                {
                    asked++; var s = starts[asked % 2]; var way = town.Route(s, end); slow = Mathf.Max(slow, FarWays.Took); all += FarWays.Took; if (way == null && SeaLines.Over(-s, -end) is SeaLines.Trip trip) { way = town.Route(-trip.off.head, end); if (way != null) Log($"to {name}: over the sea, by {trip.Words}"); } if (way == null) { not.Add(name); continue; } found++; float len = 0;
                    for (int k = 1; k < way.Count; k++)
                    {
                        len += (way[k] - way[k - 1]).magnitude; int steps2 = Mathf.CeilToInt((way[k] - way[k - 1]).magnitude / 2f); float was = float.NaN;
                        for (int q = 0; q <= steps2; q++) { var m = Vector2.Lerp(way[k - 1], way[k], steps2 == 0 ? 0 : q / (float)steps2); if (!Lie.Wild(m)) { was = float.NaN; continue; } float y = BigLand.At(-m.x, -m.y); bool bridge = BigLand.Bridges.Any(b => (b.x + m.x) * (b.x + m.x) + (b.z + m.y) * (b.z + m.y) < (b.len / 2 + 7) * (b.len / 2 + 7)); if (bridge || SeaLines.All.Any(l => l.piers.Any(e => { var w = new Vector2(-m.x, -m.y); var a = e.head - e.toShore * 4f; float t = Mathf.Clamp01(Vector2.Dot(w - a, e.foot - a) / Mathf.Max(1f, (e.foot - a).sqrMagnitude)); return (a + (e.foot - a) * t - w).magnitude < 4f; }))) { was = float.NaN; continue; } if (y < TownPlan.Sea - 1.4f || BigLand.RiverAt(-m.x, -m.y, out float su, out _, out _) && su - y > 1.4f) { wet++; if (wet % 5 == 1) Log($"wet on the way to {name} at ({-m.x:0}, {y:0.0}, {-m.y:0})"); } if (!float.IsNaN(was) && Mathf.Abs(y - was) > 3.4f) cliff++; was = y; }
                    }
                    Log($"the way to {name}: {len / 1000f:0.0} km ({(end - s).magnitude / 1000f:0.0} straight), {way.Count} corners, {FarWays.Looked} squares looked at, {FarWays.Took:0} ms");
                }
                Say(not.Count == 0, $"a way on foot from the city to each of {asked} places (the map of them made in {FarWays.MadeIn:0} ms; {all / Mathf.Max(1, asked):0} ms a way, the longest {slow:0}){(not.Count > 0 ? "; none to: " + string.Join(", ", not) : "")}"); Say(wet == 0, $"none goes through deep water: {wet} spots"); Say(cliff < 4, $"none goes up a cliff: {cliff} steps of two meters that rise over 3.4");
                // down from where the sky town's stream sets one down, by the top of the tallest mountain: there is a way down on foot (and none back up it)
                var peak = new Vector2(-3917, 119); FarWays.NoScramble = true; var before = town.Route(peak, starts[0]); FarWays.NoScramble = false; var down = town.Route(peak, starts[0]); var up = town.Route(starts[0], peak); float dl = 0, drop = 0; if (down != null) for (int k = 1; k < down.Count; k++) { dl += (down[k] - down[k - 1]).magnitude; if (Lie.Wild(down[k]) && Lie.Wild(down[k - 1])) drop = Mathf.Max(drop, (BigLand.At(-down[k - 1].x, -down[k - 1].y) - BigLand.At(-down[k].x, -down[k].y)) / Mathf.Max(1f, (down[k] - down[k - 1]).magnitude)); }
                {
                    var plan = Town.One.Plan; var plate = RoadSigns.Plate("LARKSPUR CLOSE"); var pb = plate.bounds; int roads = 0, named = 0; foreach (var q in plan.places) if (q.road) roads++; foreach (var q in plan.places) if (!q.road && (q.name == "the green" || q.name == "the school" || q.name == "the village hall" || q.name.StartsWith("the playground") || q.name.StartsWith("the allotments") || q.name.StartsWith("The "))) named++;
                    Say(plan.signs.Count > 100 && roads > 100 && plate.vertexCount > 400 && pb.size.x > 1f && pb.size.x < 3f && pb.max.y > 0.9f && pb.max.y < 1f, $"the town's roads have names: {roads} of them, on {plan.signs.Count} plates (one for 'Larkspur Close' is {pb.size.x:0.00} m wide, its top {pb.max.y:0.00} m up, {plate.vertexCount} corners); {named} places of the village are known (the green, pubs, the hall, the school, playgrounds, allotments)"); Destroy(plate);
                }
                {
                    // the railway: its two circles, what stands on arches, the trains and their rounds, a length of track as a shape, the engine as she was modelled
                    var rt = Together.World.RailTrack.One; var loops = Together.World.Rail.Loops; float steep = 0, low = 1e9f, under = 0; string lowAt = ""; foreach (var lp in loops) for (float q = 0; q < lp.length; q += 10f) { var a = lp.At(q); var b = lp.At(q + 10f); steep = Mathf.Max(steep, Mathf.Abs(b.y - a.y) / 10f); float over = a.y - Mathf.Max(Together.World.Rail.GroundAt(a.x, a.z), BigLand.Sea); if (over < low) { low = over; lowAt = $"{lp.id} at {q:0} m ({a.x:0}, {a.z:0}): rails {a.y:0.0}, land {Together.World.Rail.GroundAt(a.x, a.z):0.0}, drawn on {lp.Ground(q):0.0}; the land along it from 12 m before, every 2 m: " + string.Join(" ", System.Linq.Enumerable.Range(-6, 13).Select(k => { var c = lp.At(q + k * 2f); return Together.World.Rail.GroundAt(c.x, c.z).ToString("0"); })) + "; natural there " + BigLand.ReaderHere().Natural(a.x, a.z).ToString("0.0") + $"; the line's points about it: {string.Join(" ", System.Linq.Enumerable.Range(-1, 3).Select(k => { int i = ((int)(q / lp.step) + k + lp.p.Length) % lp.p.Length; var c = lp.p[i]; return $"[{i}: {c.x:0.0}, {c.z:0.0} rails {c.y:0.0} land now {Together.World.Rail.GroundAt(c.x, c.z):0.0} kept {lp.ground[i]:0.0}]"; }))}; asked at {a.x:0.0}, {a.z:0.0}"; } if (over < 0.2f) under += 10; }
                    Say(Together.World.Rail.Go && loops.Length >= 1 && rt != null && steep < 0.045f && low > 0.2f, $"the railway is laid: {string.Join(", ", System.Array.ConvertAll(loops, l => $"{l.name} {l.length / 1000:0.0} km, {l.stops.Count} stations"))}; steepest 1 in {(steep > 0 ? 1 / steep : 0):0}; nowhere are the rails less than {low:0.0} m over the land or the water ({lowAt}); {under:0} m of line lie lower than they should");
                    if (rt != null)
                    {
                        int arches = 0; foreach (var rs in Together.World.RailTrack.Runs) foreach (var r in rs) arches += r.spans; int tris = 0, lengths = 0; float tall = 0; var sw = System.Diagnostics.Stopwatch.StartNew();
                        for (int l = 0; l < loops.Length; l++) for (int c = 0; c * Together.World.RailTrack.Chunk < loops[l].length; c += 37) { var shp = Together.World.RailTrack.Shape(l, c, 2, BigLand.At).Make("t"); tris += (int)(shp.GetIndexCount(0) / 3); tall = Mathf.Max(tall, shp.bounds.size.y); lengths++; Destroy(shp); }
                        Say(lengths > 0 && tris / lengths > 800, $"its track can be made: {lengths} lengths of 80 m tried, {tris / Mathf.Max(1, lengths)} triangles each on average, the tallest shape {tall:0} m, {sw.ElapsedMilliseconds / Mathf.Max(1, lengths)} ms each; {arches} arches in all");
                        Say(rt.trains.Count >= 2, $"trains run on it: {string.Join("; ", rt.trains.ConvertAll(t => $"{t.route.name} on {t.route.id}: {t.route.Period / 60:0.0} min round, {t.route.stops.Count} stops, {t.RailCensus()}"))}");
                        var eng = Resources.Load<GameObject>("Trains/valeyard_engine"); if (eng != null) { var go = Instantiate(eng); Bounds? bb = null; foreach (var r in go.GetComponentsInChildren<Renderer>()) { if (bb == null) bb = r.bounds; else { var x = bb.Value; x.Encapsulate(r.bounds); bb = x; } } var bz = bb ?? new Bounds(); Say(bz.size.z > 11f && bz.size.z < 12.6f && bz.size.y > 3.6f && bz.size.y < 4.6f && bz.min.y > -0.1f, $"the engine as modelled: {bz.size.x:0.00} m wide, {bz.size.y:0.00} high, {bz.size.z:0.00} long, lowest point {bz.min.y:0.00}, {go.GetComponentsInChildren<Transform>().Length} parts"); Destroy(go); } else Say(false, "the engine's model is in the game");
                    }
                }
                Say(down != null, $"from the mountain's top (where the stream sets down, {BigLand.At(3917, -119):0} m up) there is a way down to the city on foot: {(down != null ? $"{dl / 1000f:0.0} km, {down.Count} corners, steepest stretch {Mathf.Atan(drop) * Mathf.Rad2Deg:0} degrees down, {FarWays.Took:0} ms" : "none")}; without scrambling down steep ground: {(before != null ? "also one" : "none")}; back up to the top: {(up != null ? (up[up.Count - 1] - peak).magnitude.ToString("0") + " m short of it" : "none")}");
            }

            // ---- the trodden trails to the Seats: every one walked with one's own body, from where it leaves the road to the Seat
            if (cc != null)
            {
                foreach (var seat in BigLand.Seats)
                {
                    if (seat.under) continue; if (seat.way.Length < 2) { Say(false, $"{seat.name} has no trail"); continue; }
                    Vector3 P(Vector2 q) => new Vector3(q.x, F.At(q.x, q.y), q.y); var at0 = P(seat.way[0]); Ground.FirmNow(at0); me.Warp(at0 + Vector3.up * 0.2f); yield return new WaitForSeconds(0.4f);
                    int stuck = 0, off = 0, moves = 0; float len = 0, steep = 0, deep = 0, firm = 0; string where = ""; float road0 = BigLand.RoadOut(at0.x, at0.z);
                    for (int k = 1; k < seat.way.Length; k++)
                    {
                        var to = seat.way[k]; float leg = (to - seat.way[k - 1]).magnitude; len += leg; firm += leg; if (firm > 24) { firm = 0; Ground.FirmNow(P(to)); }
                        if (leg > 1f) steep = Mathf.Max(steep, Mathf.Abs(P(to).y - P(seat.way[k - 1]).y) / leg);
                        float best = 1e9f; int since = 0;
                        while (true)
                        {
                            var p = me.transform.position; var d = to - new Vector2(p.x, p.z); float m = d.magnitude; if (m < 0.35f) break; if (m < best - 0.05f) { best = m; since = 0; } else if (++since > 60) { stuck++; if (stuck < 5) where += $" ({p.x:0.0}, {p.y:0.0}, {p.z:0.0})"; me.Warp(P(to) + Vector3.up * 0.2f); yield return null; break; }
                            d *= Mathf.Min(0.1f, m) / m; cc.Move(new Vector3(d.x, -0.12f, d.y)); if (++moves % 5 == 0) yield return null;
                            p = me.transform.position; if (BigLand.TrailOut(p.x, p.z) > 0.6f && BigLand.RoadOut(p.x, p.z) > 0 && new Vector2(p.x - seat.at.x, p.z - seat.at.z).magnitude > seat.level + 2f) off++;      // (on the Seat's own level ground it ends)
                            if (BigLand.RiverAt(p.x, p.z, out float top, out _, out _)) deep = Mathf.Max(deep, top - p.y); if (BigLand.LakeAt(p.x, p.z) != null) deep = Mathf.Max(deep, 0);
                        }
                    }
                    var end = me.transform.position; float left = new Vector2(end.x - seat.at.x, end.z - seat.at.z).magnitude; Say(stuck == 0 && off == 0 && deep < 0.9f && left < Mathf.Max(16f, seat.size), $"the trail to {seat.name} walked: {len:0} m, {road0:0.0} m from the road where it leaves it, steepest {steep:0.00}, water to {deep:0.0} m, ends {left:0} m from the middle of the Seat; stuck {stuck} times{where}, {off} steps beside it");
                }
            }

            // ---- what it costs
            if (!Town.Blind)
            {
                foreach (var r in me.GetComponentsInChildren<Renderer>(true)) r.enabled = false; if (cc != null) cc.enabled = false; me.enabled = false; var cam = Camera.main; cam.transform.SetParent(null, true); var g0 = Ground.One; var sw = new System.Diagnostics.Stopwatch();
                Vector3 C(float x, float z, float up2) => new Vector3(x, F.At(x, z) + up2, z);
                foreach (var (name, from, dir, v, frames) in new[] { ("running 6 m a second", C(spots[0].x, spots[0].z, 1.7f), new Vector3(1, 0, 0.4f).normalized, 6f, 400), ("flying 48 m a second, 60 m up", C(2300, -900, 60), new Vector3(1, 0, -0.35f).normalized, 48f, 600), ("flying 100 m a second, 300 m up", C(1800, -3200, 300), new Vector3(0.9f, 0, 0.5f).normalized, 100f, 600) })
                {
                    cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(dir)); for (int f = 0; f < 60; f++) yield return null; Ground.SettleNow(); var ms = new List<float>(); var whole = new List<float>();
                    for (int f = 0; f < frames; f++) { var e = cam.transform.position + dir * v / 60f; e.y = Mathf.Max(e.y, F.At(e.x, e.z) + (v < 10 ? 1.7f : 25f)); if (v < 10) e.y = F.At(e.x, e.z) + 1.7f; cam.transform.position = e; me.transform.position = e; sw.Restart(); g0.SendMessage("Update"); ms.Add((float)sw.Elapsed.TotalMilliseconds); float u = Time.realtimeSinceStartup; yield return null; whole.Add((Time.realtimeSinceStartup - u) * 1000); }
                    ms.Sort(); whole.Sort(); Log($"{name}: the ground's own work {ms.Average():0.00} ms a frame on average, {ms[(int)(ms.Count * 0.95f)]:0.00} ms in 95 of 100, at most {ms[ms.Count - 1]:0.0} ms (whole frames {whole[whole.Count / 2]:0.0} ms, 95 of 100 within {whole[(int)(whole.Count * 0.95f)]:0.0}); {Ground.Shown()}; {Ground.FirmShown()}");
                }
            }
            Log("done: " + (_bad == 0 ? "everything as it should be" : _bad + " wrong"));
        }
    }
}
