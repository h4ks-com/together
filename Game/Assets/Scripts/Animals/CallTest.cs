using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Net;
using UnityEngine;

namespace Together.Animals
{
    /// <summary>-tg-calltest: the animals' voices. That every animal's and every flock's noise exists; that each way each
    /// one can go is a sound of the right length, loud enough, not clipped, with no click at its ends, with most of its
    /// sound where that animal's voice is, and no two ways the same; that a noise that goes round has no join; when
    /// animals call by the shared clock (asleep: never; evening singers more at dusk; by night only the night's own); that
    /// animals near the player do call, and are silent asleep; the noises for gladness, for getting up and for a fright;
    /// how far each carries and what a wall does; the flocks' calls and wings. Silent (it only counts); nothing saved.</summary>
    public class CallTest : MonoBehaviour
    {
        public static bool Asked() => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-calltest") >= 0;
        int _bad;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[CallTest] {(ok ? "ok" : "WRONG")}: {s}"); }

        /// <summary>How much of a sound is at each of 48 pitches from 40 to 11000 (a row of narrow listeners, each a seventh of an octave from the next).</summary>
        static float[] Spread(float[] d, out float[] at)
        {
            const int B = 48; at = new float[B]; var e = new float[B];
            int n = Mathf.Min(d.Length, Calls.Rate * 3);
            for (int b = 0; b < B; b++)
            {
                at[b] = 40f * Mathf.Pow(11000f / 40f, b / (B - 1f));
                float fc = 2f * Mathf.Sin(Mathf.PI * at[b] / (Calls.Rate * 2f)), damp = 0.26f, lo = 0, bd = 0; double sum = 0;
                for (int i = 0; i < n; i++)
                {
                    float x = d[i];
                    lo += fc * bd; float hi = x - lo - damp * bd; bd += fc * hi;
                    lo += fc * bd; hi = x - lo - damp * bd; bd += fc * hi;
                    sum += bd * bd;
                }
                e[b] = (float)sum;
            }
            return e;
        }

        IEnumerator Start()
        {
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 240f && (Flocks.One == null || !Flocks.One.Laid || Media.Radio.LocalPlayer() == null)) yield return null;
            var fl = Flocks.One; var me = Media.Radio.LocalPlayer();
            if (fl == null || !fl.Laid || me == null) { Say(false, "the game never got going"); Debug.Log("[CallTest] done: 1 wrong"); yield break; }
            yield return new WaitForSeconds(2f);

            // ================================================================= every animal and every flock has its noise
            {
                var missing = new List<string>(); var silent = new List<string>(); var has = new List<string>();
                foreach (var sp in Species.All)
                {
                    foreach (string c in new[] { sp.call, sp.alarm, sp.glad }) if (c != null && Calls.Get(c) == null) missing.Add(sp.name + ": " + c);
                    if (sp.call == null && sp.alarm == null) silent.Add(sp.name); else has.Add(sp.name + " " + (sp.call ?? sp.alarm));
                }
                foreach (var k in Flocks.Kinds) if (k.call != null && Calls.Get(k.call) == null) missing.Add(k.id + ": " + k.call);
                foreach (string c in new[] { "wings", "flutter", "rush" }) if (Calls.Get(c) == null) missing.Add(c);
                Say(missing.Count == 0, missing.Count == 0 ? $"every animal's noise is there ({has.Count} kinds: {string.Join(", ", has)}); with no voice at all: {(silent.Count == 0 ? "none" : string.Join(", ", silent))}"
                    : "no such noise: " + string.Join("; ", missing));
                Say(silent.All(s => s == "pond turtle"), "the only silent animal is the pond turtle (a real one makes no noise)" + (silent.All(s => s == "pond turtle") ? "" : ": also " + string.Join(", ", silent.Where(s => s != "pond turtle"))));
            }

            // ================================================================= each noise, every way it can go
            {
                var wrong = new List<string>(); var lines = new List<string>(); int made = 0; float longest = 0, all = 0; string longestOf = "";
                foreach (var v in Calls.All.OrderBy(x => x.name))
                {
                    float secLo = 99f, secHi = 0f, share = 1f, top = 0f; float[] first = null; bool same = false;
                    for (int w = 0; w < v.ways; w++)
                    {
                        float m0 = Time.realtimeSinceStartup;
                        var d = Calls.Data(v.name, w);
                        float took = (Time.realtimeSinceStartup - m0) * 1000f; all += took; if (took > longest) { longest = took; longestOf = v.name; }
                        made++;
                        if (d == null || d.Length < 400) { wrong.Add($"{v.name} {w}: nothing"); continue; }
                        float secs = d.Length / (float)Calls.Rate; secLo = Mathf.Min(secLo, secs); secHi = Mathf.Max(secHi, secs);
                        float peak = 0; double sq = 0, sum = 0, step = 0; bool nan = false;
                        for (int i = 0; i < d.Length; i++) { float a = Mathf.Abs(d[i]); if (float.IsNaN(d[i]) || float.IsInfinity(d[i])) nan = true; if (a > peak) peak = a; sq += d[i] * d[i]; sum += d[i]; if (i > 0) step += Mathf.Abs(d[i] - d[i - 1]); }
                        float rms = Mathf.Sqrt((float)(sq / d.Length)), mean = (float)(sum / d.Length), typical = (float)(step / (d.Length - 1));
                        if (nan) { wrong.Add($"{v.name} {w}: not a number in it"); continue; }
                        if (secs < 0.02f || secs > 6f) wrong.Add($"{v.name} {w}: {secs:0.00} s long");
                        if (peak < 0.5f || peak > 0.92f) wrong.Add($"{v.name} {w}: its loudest point is {peak:0.00} (0.9 is meant)");
                        if (rms < 0.02f) wrong.Add($"{v.name} {w}: nearly nothing in it ({rms:0.000})");
                        if (Mathf.Abs(mean) > 0.01f) wrong.Add($"{v.name} {w}: lopsided ({mean:0.000})");
                        if (v.loop) { float join = Mathf.Abs(d[0] - d[d.Length - 1]); if (join > typical * 6f + 0.02f) wrong.Add($"{v.name}: a join where it goes around ({join:0.000}, an ordinary step is {typical:0.000})"); }
                        else if (Mathf.Abs(d[0]) > 0.02f || Mathf.Abs(d[d.Length - 1]) > 0.02f) wrong.Add($"{v.name} {w}: a click at its start or end ({d[0]:0.000}, {d[d.Length - 1]:0.000})");
                        // where its sound is
                        var e = Spread(d, out var at); float total = e.Sum(), inside = 0, best = 0;
                        for (int b = 0; b < e.Length; b++) { if (at[b] >= v.lo / 1.1f && at[b] <= v.hi * 1.1f) inside += e[b]; if (e[b] > best) { best = e[b]; top = at[b]; } }
                        float part = total > 0 ? inside / total : 0f; share = Mathf.Min(share, part);
                        if (part < 0.6f || top < v.lo / 1.1f || top > v.hi * 1.1f) wrong.Add($"{v.name} {w}: only {part * 100f:0}% of it between {v.lo:0} and {v.hi:0}, strongest at {top:0}");
                        if (w == 0) first = d;
                        else if (first != null && first.Length == d.Length) { double diff = 0; for (int i = 0; i < d.Length; i++) diff += Mathf.Abs(d[i] - first[i]); if (diff / d.Length < 0.01) same = true; }
                    }
                    if (same) wrong.Add(v.name + ": two of its ways are the same");
                    lines.Add($"{v.name} x{v.ways} {secLo:0.0}-{secHi:0.0}s strongest {top:0} ({share * 100f:0}% in {v.lo:0}-{v.hi:0}) carries {v.reach:0} m");
                    yield return null;
                }
                Say(wrong.Count == 0, $"{made} sounds of {Calls.All.Count()} noises, each the right length, not clipped, no clicks, its sound where that voice is: " + string.Join("; ", lines)
                    + (wrong.Count > 0 ? " | WRONG: " + string.Join("; ", wrong.Take(14)) : ""));
                Debug.Log($"[CallTest] note: making them all took {all:0} ms, the slowest ({longestOf}) {longest:0} ms: each is made the first time it is heard");
            }

            // ================================================================= when they call, by the clock
            {
                int Count(Species sp, int seed, byte state, string mood, double from, double to, List<double> when = null)
                {
                    int n = 0;
                    for (long slot = (long)(from / sp.callEvery) - 1; slot <= (long)(to / sp.callEvery) + 1; slot++)
                    {
                        double at = Creature.CallAt(sp, seed, slot, out float draw);
                        if (at < from || at >= to) continue;
                        if (draw < Creature.CallChance(sp, state, mood)) { n++; when?.Add(at); }
                    }
                    return n;
                }
                var duck = Species.Get("duck"); var robin = Species.Get("robin"); var pigeon = Species.Get("pigeon"); var frog = Species.Get("frog"); var owl = Species.Get("owl"); var duckling = Species.Get("duckling");
                int hour = Count(duck, 1234, Creature.Idle, "day", 0, 36000), asleep = Count(duck, 1234, Creature.Sleep, "day", 0, 36000) + Count(duck, 1234, Creature.Doze, "day", 0, 36000), eating = Count(duck, 1234, Creature.Dabble, "day", 0, 36000);
                int young = Count(duckling, 99, Creature.Eat, "day", 0, 36000);
                Say(hour > 150 && hour < 290 && asleep == 0 && eating == 0 && young > 300, $"a duck awake calls {hour} times in ten hours (its moments come every {duck.callEvery:0} s and it takes about one in twenty of them: a tenth of what it did); asleep or dozing on the water {asleep}; tipped up feeding {eating}; a duckling goes on peeping while it eats ({young})");
                int rDay = Count(robin, 77, Creature.Idle, "day", 0, 36000), rDusk = Count(robin, 77, Creature.Idle, "dusk", 0, 36000);
                int pDay = Count(pigeon, 5, Creature.Idle, "day", 0, 36000), pNight = Count(pigeon, 5, Creature.Idle, "night", 0, 36000);
                int fDay = Count(frog, 8, Creature.Idle, "day", 0, 36000), fDusk = Count(frog, 8, Creature.Idle, "dusk", 0, 36000), fNight = Count(frog, 8, Creature.Idle, "night", 0, 36000), oNight = Count(owl, 3, Creature.Sit, "night", 0, 36000);
                Say(rDusk > rDay * 1.4f && pNight < pDay * 0.5f && pNight > 0 && fNight == fDay && fDusk > fDay && oNight > 50,
                    $"in ten hours: a robin sings {rDay} times by day and {rDusk} at dusk; a pigeon coos {pDay} times by day and {pNight} by night; a frog croaks {fDay} by day, {fDusk} at dusk, {fNight} by night; an owl hoots {oNight} times in ten hours of night");
                var a = new List<double>(); var b = new List<double>(); Count(duck, 1234, Creature.Idle, "day", 0, 36000, a); Count(duck, 4321, Creature.Idle, "day", 0, 36000, b);
                int together = a.Count(x => b.Any(y => System.Math.Abs(x - y) < 0.05)); float gapLo = 999f; for (int i = 1; i < a.Count; i++) gapLo = Mathf.Min(gapLo, (float)(a[i] - a[i - 1]));
                var again = new List<double>(); Count(duck, 1234, Creature.Idle, "day", 0, 36000, again);
                Say(together <= a.Count / 10 && a.SequenceEqual(again), $"two ducks don't call in step ({together} of {a.Count} calls within a twentieth of a second of the other's); one duck's calls come at the same moments every time they are worked out (the shortest gap between two: {gapLo:0.0} s)");
            }

            // ================================================================= animals near me do call; asleep they don't
            var ear = me.transform.position + Vector3.up * 1.5f; Calls.EarForTest = ear;
            {
                Creature.Chatty = true;
                var young = new List<Creature>(); var dk = Species.Get("duckling");
                for (int i = 0; i < 10; i++) { var c = Creature.Make(dk, 1000 + i * 37); if (c == null) continue; c.transform.position = ear + new Vector3(1f + 0.15f * i, -1.4f, 2f); young.Add(c); }
                int before = Calls.MadeOf("peep"), heard = Calls.HeardAll;
                yield return new WaitForSeconds(10.5f);
                int said = young.Count(c => c.Said >= 1), peeps = Calls.MadeOf("peep") - before, reached = Calls.HeardAll - heard;
                Say(young.Count == 10 && said == 10 && peeps >= 10 && reached >= 10, $"ten ducklings beside me for ten seconds: {said} of {young.Count} peeped, {peeps} peeps in all, {reached} reached my ears (the last at {Calls.LastGain * 100f:0}% of its loudness, {Calls.LastWalls} walls between)");
                foreach (var c in young) c.state = Creature.Sleep;
                yield return null; yield return null;
                int was = young.Sum(c => c.Said);
                yield return new WaitForSeconds(10.5f);
                Say(young.Sum(c => c.Said) == was, $"the same ten asleep for ten seconds: {young.Sum(c => c.Said) - was} peeps");
                foreach (var c in young) Destroy(c.gameObject);

                // ---- glad, getting up, a fright
                var got = new List<string>(); bool ok = true;
                IEnumerator Try(string kind, byte from, byte to, string want, string label)
                {
                    var sp = Species.Get(kind); var c = Creature.Make(sp, 4242);
                    if (c == null) { ok = false; got.Add(label + ": no " + kind); yield break; }
                    c.transform.position = ear + new Vector3(2f, -1.4f, 1f); c.state = from;
                    yield return null; yield return null;
                    int wings = Calls.MadeOf("wings"), n = c.Said; c.state = to;
                    yield return null; yield return null;
                    string said = c.Said > n ? c.LastSaid : "nothing"; bool flap = Calls.MadeOf("wings") > wings;
                    bool good = said == (want ?? "nothing") && flap == (to == Creature.Fly);
                    if (!good) ok = false;
                    got.Add($"{label}: {said}{(flap ? " and its wings" : "")}{(good ? "" : " (WRONG: meant " + (want ?? "nothing") + ")")}");
                    Destroy(c.gameObject);
                }
                yield return Try("cat", Creature.Idle, Creature.Happy, "purr", "a cat stroked");
                yield return Try("village_dog", Creature.Idle, Creature.Happy, "woof", "a dog glad to see me");
                yield return Try("duck", Creature.Idle, Creature.Happy, "quack", "a duck that knows me");
                yield return Try("duck", Creature.Idle, Creature.Fly, "quack", "a duck startled into the air");
                yield return Try("pigeon", Creature.Walk, Creature.Fly, null, "a pigeon getting up");
                {
                    var owl = Creature.Make(Species.Get("owl"), 4242);
                    if (owl != null)
                    {
                        owl.transform.position = ear + new Vector3(2f, -1.4f, 1f); owl.state = Creature.Sit; yield return null; yield return null;
                        int wings = Calls.MadeOf("wings"); owl.state = Creature.Fly; yield return null; yield return null;
                        bool quiet = Calls.MadeOf("wings") == wings; if (!quiet) ok = false;
                        got.Add("an owl taking off: " + (quiet ? "no sound of wings" : "WRONG: a clatter of wings")); Destroy(owl.gameObject);
                    }
                }
                yield return Try("rabbit", Creature.Eat, Creature.Run, "thump", "a rabbit startled");
                yield return Try("deer", Creature.Idle, Creature.Run, "bark", "a deer startled");
                yield return Try("hedgehog", Creature.Walk, Creature.Curl, null, "a hedgehog curling up");
                yield return Try("fox", Creature.Idle, Creature.Run, null, "a fox running off");
                Say(ok, string.Join("; ", got));
                Creature.Chatty = false;
            }

            // ================================================================= how far each carries, and walls
            {
                var robin = Calls.Get("robin"); var honk = Calls.Get("honk"); var up = ear + Vector3.up * 400f;      // (high in the open air: nothing between)
                float g5 = Calls.Gain(robin, up + Vector3.right * 1.5f, up, out _), g30 = Calls.Gain(robin, up + Vector3.right * 8f, up, out _), g60 = Calls.Gain(robin, up + Vector3.right * 16f, up, out _);
                float h150 = Calls.Gain(honk, up + Vector3.right * 30f, up, out _), h310 = Calls.Gain(honk, up + Vector3.right * 62f, up, out _);
                Say(g5 > 0.8f && g30 > 0.05f && g30 < g5 && g60 == 0f && h150 > 0.1f && h310 == 0f && robin.reach < 16f && honk.reach <= 60f && Calls.All.All(v => v.reach <= 60f && v.loud <= 0.25f), $"heard only from close by: a robin's song at 1.5 m is at {g5 * 100f:0}% of its loudness, at 8 m {g30 * 100f:0}%, at 16 m {g60 * 100f:0}% (it carries {robin.reach:0} m); a goose's honk at 30 m {h150 * 100f:0}%, at 62 m {h310 * 100f:0}% (it carries {honk.reach:0} m); the furthest any noise carries is {Calls.All.Max(v => v.reach):0} m and the loudest is played at {Calls.All.Max(v => v.loud) * 100f:0}% (a quarter of full)");
                // a wall: somewhere 4 m from my ears with the house's wall between
                string wall = "no spot 4 m from me has a wall between (not tested here)"; bool wallOk = true;
                for (int i = 0; i < 16; i++)
                {
                    var from = ear + Quaternion.Euler(0, i * 22.5f, 0) * Vector3.forward * 4f;
                    int walls = Media.Hearing.Walls(from, ear); if (walls < 1) continue;
                    float through = Calls.Gain(robin, from, ear, out int counted), open = Calls.Fall(4f / robin.reach);
                    wallOk = counted == walls && through < open * 0.5f && through > 0f;
                    wall = $"a robin 4 m off with {walls} wall{(walls > 1 ? "s" : "")} between is at {through * 100f:0}% (in the open {open * 100f:0}%)";
                    break;
                }
                Say(wallOk, wall);
            }

            // ================================================================= how busy the air is, where animals really live
            {
                var wl = Wildlife.One; var moods0 = FindFirstObjectByType<World.MoodController>();
                NetGame.AutoWalkPaused = true; me.scripted = true;
                var lines = new List<string>(); bool ok = true;
                IEnumerator Listen(string where, string mood, float secs)
                {
                    if (moods0 != null && moods0.Current != mood) { moods0.Set(mood); float w0 = Time.time; while (moods0.Current != mood && Time.time - w0 < 12f) yield return null; }
                    yield return new WaitForSeconds(6f);      // (the animals of the place turn up)
                    var was = Calls.Made.ToDictionary(kv => kv.Key, kv => kv.Value); int heard = Calls.HeardAll; float w = Time.time;
                    var saidWas = Creature.All.Where(c => c != null).ToDictionary(c => c, c => (c.Said, c.GotUp));
                    while (Time.time - w < secs) { Calls.EarForTest = me.transform.position + Vector3.up * 1.5f; yield return null; }
                    int n = Calls.HeardAll - heard; float aMinute = n * 60f / secs;
                    var by = Calls.Made.Select(kv => (kv.Key, n: kv.Value - (was.TryGetValue(kv.Key, out int b) ? b : 0))).Where(x => x.n > 0).OrderByDescending(x => x.n).Select(x => x.n + " " + x.Key);
                    if (mood != "night" && aMinute > 12f) ok = false;
                    if (mood == "night" && aMinute > 6f) ok = false;
                    var live = Creature.All.Where(c => c != null && c.species != null).ToList();
                    Debug.Log($"[CallTest] note: {where}: " + string.Join("; ", live.GroupBy(c => c.species.name).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key} (doing {string.Join(",", g.GroupBy(c => c.state).Select(x => x.Key + "x" + x.Count()))}) said {g.Sum(c => c.Said - (saidWas.TryGetValue(c, out var o) ? o.Said : 0))}, got up {g.Sum(c => c.GotUp - (saidWas.TryGetValue(c, out var o2) ? o2.GotUp : 0))}")));
                    lines.Add($"{where}: {aMinute:0} noises a minute reach my ears, with {(wl != null ? wl.Count : 0)} animals about (made anywhere, heard or not: {string.Join(", ", by)})");
                }
                var start = me.transform.position;
                if (PondLifeTest.Pond(out var mid, out _))
                {
                    me.Warp(PondLifeTest.Bank(mid, mid + Vector3.right * 30f, 16f) + Vector3.up * 0.05f);      // (well back, as someone walking up would be when the animals are first there)
                    yield return Listen("on the bank of the pond by day", "day", 60f);
                    yield return Listen("the same bank at dusk", "dusk", 60f);
                    yield return Listen("the same bank by night", "night", 60f);
                }
                else lines.Add("no pond to listen at");
                if (moods0 != null) moods0.Set("day");
                me.Warp(start); yield return new WaitForSeconds(1f);
                Say(ok, "how quiet the air is now (meant: by day no more than 12 noises a minute reach the ears, by night no more than 6; it was 62 to 74 by day before): " + string.Join("; ", lines));
            }

            // ================================================================= the flocks: calls and wings
            {
                var moods = FindFirstObjectByType<World.MoodController>();
                IEnumerator Light(string m) { if (moods == null) yield break; moods.Set(m); float w = Time.time; while (moods.Current != m && Time.time - w < 12f) { yield return null; if (moods.Current != m) moods.Set(m); } yield return new WaitForSeconds(4.6f); }
                yield return Light("day");
                Flocks.Chatty = true;      // (every one of a flock's moments taken, to hear that its calls reach the ears; in play it takes one in ten)
                var geese = fl.All.FirstOrDefault(f => f.kind.id == "geese" && f.Shown);
                if (geese == null) Say(false, "no geese about by day");
                else
                {
                    int honks = Calls.MadeOf("honk"), said = geese.Said, heard = Calls.HeardAll; float w = Time.time, far = 999f; string whose = "";
                    while (Time.time - w < 9f) { Calls.EarForTest = Flocks.Where(geese, 0, Flocks.Clock) + Vector3.down * 8f; yield return null; if (fl.WingsFar >= 0) { far = Mathf.Min(far, fl.WingsFar); whose = fl.WingsOf; } }
                    Say(geese.Said - said >= 2 && Calls.HeardAll - heard >= 2 && whose == "geese" && far < 13f, $"8 m under a skein of {geese.count} geese for nine seconds, made to call at every one of its moments: {geese.Said - said} honks from it ({Calls.MadeOf("honk") - honks} honks in all, {Calls.HeardAll - heard} noises reached my ears); the wings I hear are those of the {whose}, the nearest bird {far:0} m off");
                    Calls.EarForTest = new Vector3(9000f, 50f, 9000f); int then = fl.All.Sum(f => f.Said);
                    yield return new WaitForSeconds(4f);
                    Say(fl.All.Sum(f => f.Said) == then && fl.WingsOf == "" && fl.RushFar < 0, $"nine kilometers from everything for four seconds: {fl.All.Sum(f => f.Said) - then} flock calls, wings heard: {(fl.WingsOf == "" ? "none" : fl.WingsOf)}");
                }
                yield return Light("dusk");
                var mur = fl.All.FirstOrDefault(f => f.kind.id == "murmuration" && f.Shown);
                if (mur == null) Say(false, "no murmuration at dusk");
                else
                {
                    float w = Time.time, far = 999f; int said = mur.Said;
                    while (Time.time - w < 5f) { Calls.EarForTest = Flocks.Where(mur, 0, Flocks.Clock) + Vector3.down * 20f; yield return null; if (fl.RushFar >= 0) far = Mathf.Min(far, fl.RushFar); }
                    Say(far < 57f && mur.Said - said >= 2, $"20 m under a murmuration of {mur.count} at dusk: its roar is heard from {far:0} m (it carries {Calls.Get("rush").reach:0} m), {mur.Said - said} starlings' calls in five seconds");
                    yield return Light("night");
                    int then = fl.All.Sum(f => f.Said); w = Time.time;
                    while (Time.time - w < 4f) { Calls.EarForTest = Flocks.Where(mur, 0, Flocks.Clock) + Vector3.down * 20f; yield return null; }
                    Say(fl.All.Sum(f => f.Said) == then && fl.RushFar < 0 && fl.WingsOf == "", $"the same place by night for four seconds: {fl.All.Sum(f => f.Said) - then} flock calls, no wings (the sky is empty)");
                }
                if (moods != null) moods.Set("day");
            }
            Calls.EarForTest = null; Flocks.Chatty = false;
            Debug.Log($"[CallTest] done: {_bad} wrong");
        }
    }
}
