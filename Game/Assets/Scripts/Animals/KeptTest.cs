using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.World;
using UnityEngine;

namespace Together.Animals
{
    /// <summary>-tg-kepttest: the animals a village keeps: all of them there, each lot on ground of its own, grazing about, never through a wall or
    /// over a fence; hens to bed at dusk and out in the morning; stroked by somebody they don't know. Silent; nothing of hers read or saved.</summary>
    public class KeptTest : MonoBehaviour
    {
        public static bool Asked => Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-kepttest") >= 0;
        int _bad; void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[KeptTest] {(ok ? "ok" : "WRONG")}: {s}"); }

        /// <summary>For so many seconds: how far each lot's animals got from their own ground, how far each of them went, what they were seen doing, and
        /// what they stood in.</summary>
        IEnumerator Watch(float seconds, string when)
        {
            var wl = Wildlife.One; var out_ = new Dictionary<string, float>(); var went = new Dictionary<int, float>(); var last = new Dictionary<int, Vector3>(); var doing = new Dictionary<string, Dictionary<byte, int>>(); var stuck = new Dictionary<string, string>(); int looks = 0, air = 0;
            float till = Time.time + seconds, next = 0; var cols = new Collider[8];
            while (Time.time < till)
            {
                yield return null; if (Time.time < next) continue; next = Time.time + 0.4f; looks++;
                foreach (var w in wl.All.Where(w => w.kept != null))
                {
                    var p = new Vector2(w.pos.x, w.pos.z); if (!w.kept.Has(p)) { float d = (w.kept.Nearest(p) - p).magnitude; if (!out_.TryGetValue(w.id, out var o) || d > o) out_[w.id] = d; }
                    if (last.TryGetValue(w.handle, out var l)) went[w.handle] = (went.TryGetValue(w.handle, out var g) ? g : 0) + (l - w.pos).magnitude; last[w.handle] = w.pos;
                    if (w.air) air++; if (!doing.TryGetValue(w.sp.id, out var ds)) doing[w.sp.id] = ds = new Dictionary<byte, int>(); ds[w.state] = (ds.TryGetValue(w.state, out var c) ? c : 0) + 1;
                    float r = Mathf.Max(0.04f, w.body.Round * 0.5f); int n = Physics.OverlapSphereNonAlloc(w.pos + Vector3.up * (r + 0.12f), r, cols, ~0, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < n; i++) if (cols[i].GetComponentInParent<Creature>() == null && cols[i].GetComponentInParent<Player.FirstPersonController>() == null && !(cols[i] is TerrainCollider) && cols[i].name.IndexOf("ground", StringComparison.OrdinalIgnoreCase) < 0) stuck[w.id] = $"{cols[i].name} at {w.pos}";
                }
            }
            string kinds = string.Join("; ", doing.Select(k => k.Key + " " + string.Join(" ", k.Value.OrderByDescending(v => v.Value).Select(v => $"{State(v.Key)} {100 * v.Value / k.Value.Values.Sum()}%"))));
            Say(out_.Values.All(v => v < 0.8f), $"{when}: each on its own ground{(out_.Count > 0 ? "; off it: " + string.Join(", ", out_.OrderByDescending(v => v.Value).Take(6).Select(v => $"{v.Key} {v.Value:0.0} m")) : "")}");
            Say(air == 0, $"{when}: none flew"); Say(stuck.Count == 0, $"{when}: none stood in anything{(stuck.Count > 0 ? ": " + string.Join(", ", stuck.Take(8).Select(v => v.Key + " in " + v.Value)) : "")}");
            Debug.Log($"[KeptTest] {when}, {looks} looks: {kinds}"); Debug.Log($"[KeptTest] {when}: went " + string.Join(", ", went.GroupBy(v => wl.Find(v.Key)?.sp.id ?? "gone").Select(g => $"{g.Key} {g.Min(v => v.Value):0}-{g.Max(v => v.Value):0} m")));
        }
        static string State(byte s) => s == Creature.Idle ? "stands" : s == Creature.Walk ? "walks" : s == Creature.Run ? "runs" : s == Creature.Eat ? "eats" : s == Creature.Sleep ? "lies" : s == Creature.Sit ? "sits" : "does " + s;

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; var me = Media.Radio.LocalPlayer(); while (me == null) { yield return null; me = Media.Radio.LocalPlayer(); } NetGame.AutoWalkPaused = true; me.scripted = true;
            float t0 = Time.time; while ((!Town.Town.Ready || !Ground.HasBig || !Flora.Ready || Wildlife.One == null) && Time.time - t0 < 240) yield return null; var town = Town.Town.One; var wl = Wildlife.One;
            DayCycle.TestMinute = 10f; DayCycle.On = true; FindFirstObjectByType<MoodController>()?.Set("auto"); yield return new WaitForSeconds(2f); var lots = Wildlife.Lots; Say(lots.Count > 0, $"{lots.Count} lots, {lots.Sum(l => l.All)} animals to keep");
            var args = System.Environment.GetCommandLineArgs(); int ai = System.Array.IndexOf(args, "-tg-kepttest"); string of = ai + 1 < args.Length && !args[ai + 1].StartsWith("-") ? args[ai + 1] : "stillmere"; var lay = TownLays.All.First(l => l.file.EndsWith(of)); var at = lay.at; float y = Ground.Field.At(at.x, at.y); me.Warp(new Vector3(at.x, y + 0.3f, at.y)); t0 = Time.time; while ((town.Shaping > 0 || !Ground.Firm(me.transform.position)) && Time.time - t0 < 90) yield return null; me.Warp(new Vector3(at.x, Ground.Field.At(at.x, at.y) + 0.1f, at.y));
            t0 = Time.time; float[] ask = { 0, 0 }; while (Time.time - t0 < 60 && lots.Any(l => !l.up && (l.at - at).magnitude < 60)) yield return null; yield return new WaitForSeconds(3f);

            // all there, lot by lot, from where each of them is
            foreach (var l in lots)
            {
                var g = l.at + new Vector2(4, 0); var spot = new Vector3(g.x, Ground.Field.At(g.x, g.y) + 0.1f, g.y); me.Warp(spot); t0 = Time.time; while (Time.time - t0 < 25 && !(l.up && wl.All.Count(w => w.kept == l) >= l.All)) yield return null;
                int n = wl.All.Count(w => w.kept == l); if (n != l.All || !l.up) Say(false, $"{l.id} {l.sp.id}: {n} of {l.All} are there");
            }
            int all = wl.All.Count(w => w.kept != null); Say(all > 0, $"{all} about at once from the last of them; kinds: " + string.Join(", ", wl.All.Where(w => w.kept != null).GroupBy(w => w.sp.id).Select(g => $"{g.Count()} {g.Key}")));
            var mid = new Vector3(at.x + 40, 0, at.y - 30); mid.y = Ground.Field.At(mid.x, mid.z) + 0.1f; me.Warp(mid); yield return new WaitForSeconds(2f); Time.timeScale = 3f; yield return Watch(110f, "morning"); DayCycle.TestMinute = 24f; yield return Watch(60f, "noon");

            // stroked by somebody they don't know
            foreach (var kind in new[] { "sheep", "hen", "cow", "donkey", "pig", "sheepdog" })
            {
                var w = wl.All.FirstOrDefault(q => q.kept != null && q.sp.id == kind); if (w == null) { var l = lots.First(q => q.sp.id == kind); me.Warp(new Vector3(l.at.x + 3, Ground.Field.At(l.at.x + 3, l.at.y) + 0.1f, l.at.y)); yield return new WaitForSeconds(5f); w = wl.All.FirstOrDefault(q => q.kept == l); } if (w == null) { Say(false, "no " + kind + " to stroke"); continue; }
                Time.timeScale = 1f; string word = null; bool stroked = false; for (int i = 0; i < 40 && !stroked; i++)
                {
                    var from = w.pos - Quaternion.Euler(0, w.yaw + 90, 0) * Vector3.forward * (w.sp.body + 0.6f); from.y = Ground.Field.At(from.x, from.z) + 0.05f; me.Warp(from); yield return new WaitForSeconds(0.25f); word = w.body.word(me);
                    if (!string.IsNullOrEmpty(word)) { w.body.use(me); stroked = true; }
                }
                Say(stroked, $"a {kind}: \"{word}\""); yield return new WaitForSeconds(0.6f);
            }

            // dusk, night, morning
            me.Warp(mid); Time.timeScale = 3f; DayCycle.TestMinute = 50f; yield return new WaitForSeconds(4f); Debug.Log($"[KeptTest] dark: {Wildlife.Dark}"); float dusk = Time.time; var hens = lots.Where(l => l.house.HasValue && l.sp.bird).ToList();
            while (Time.time - dusk < 240 && wl.All.Any(w => w.kept != null && hens.Contains(w.kept))) yield return null; var late = wl.All.Where(w => w.kept != null && hens.Contains(w.kept)).ToList();
            Say(late.Count == 0, $"the hens are in their houses {Time.time - dusk:0} s after dark{(late.Count > 0 ? "; still out: " + string.Join(", ", late.Take(8).Select(w => $"{w.id} {(new Vector2(w.pos.x, w.pos.z) - w.kept.house.Value).magnitude:0.0} m from the door")) : "")}");
            yield return Watch(36f, "night"); DayCycle.TestMinute = 8f; float dawn = Time.time; yield return new WaitForSeconds(3f); while (Time.time - dawn < 200 && hens.Any(l => l.up && wl.All.Count(w => w.kept == l) < l.All)) yield return null;
            Say(hens.Where(l => l.up).All(l => wl.All.Count(w => w.kept == l) == l.All), $"out again {Time.time - dawn:0} s after sunrise: " + string.Join(", ", hens.Select(l => $"{wl.All.Count(w => w.kept == l)}/{l.All}"))); yield return Watch(60f, "after sunrise");

            // left, and come back to
            Time.timeScale = 1f; me.Warp(new Vector3(0, 1, 0)); yield return new WaitForSeconds(6f); Say(!wl.All.Any(w => w.kept != null), "nobody near: none of them is kept up"); me.Warp(mid); t0 = Time.time; while (Time.time - t0 < 40 && !wl.All.Any(w => w.kept != null)) yield return null; Say(wl.All.Any(w => w.kept != null), "back again: they are there");
            Debug.Log($"[KeptTest] done: {_bad} wrong");
        }
    }
}
