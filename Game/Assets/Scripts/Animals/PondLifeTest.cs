using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Animals
{
    /// <summary>-tg-pondlife host|guest: the animals that came after the first seven. Every kind's models load with their
    /// parts; who lives round one of the island's ponds by day and by night; a duck with her ducklings on the water
    /// (afloat at the waterline, the young in a line behind her, tipping up to feed, eating what is left at the edge,
    /// paddling off and not flying when walked at, a friend for life but never a pet); a drake that does fly and does
    /// become a pet; the heron, the frog and the pond turtle. Silent; nothing of hers read or saved.</summary>
    public class PondLifeTest : MonoBehaviour
    {
        public static string Role() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-pondlife"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        int _bad; string _role; FirstPersonController _me;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[PondLife] {_role} {(ok ? "ok" : "WRONG")}: {s}"); }
        static Vector3 Floor(Vector3 p) => Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var h, 8f, ~0, QueryTriggerInteraction.Ignore) ? h.point : p;
        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        string Put(string id, Vector3 at) { string key = HouseLayout.NewKey(); NetGame.Instance.SendHandPlace(new HouseLayout.State { key = key, id = id, present = true, pos = at, rot = Quaternion.identity }); return key; }

        /// <summary>The pond nearest the house: its middle on the water, and the bank on the side of `from` (dry ground just outside the water).</summary>
        internal static bool Pond(out Vector3 middle, out float surface)
        {
            middle = Vector3.zero; surface = 0; Pool best = null; float d0 = float.MaxValue;
            var home = PlanDoc.World((StreetDoc.Home.x0 + StreetDoc.Home.x1) / 2, (StreetDoc.Home.y0 + StreetDoc.Home.y1) / 2, 0);
            foreach (var p in Pool.All) if (p != null && p.spec != null && p.spec.pond) { float d = Flat(p.transform.position, home); if (d < d0) { d0 = d; best = p; } }
            if (best == null) return false;
            // (the deepest of a ring of spots: its middle may be an island of lilies' roots, but water all the same)
            var c = best.transform.position; float deep = 0;
            for (int i = 0; i < 60; i++)
            {
                var q = c + Quaternion.Euler(0, i * 47f, 0) * Vector3.forward * (i * 0.05f);
                if (best.At(q, out float s, out float bed) && s - bed > deep) { deep = s - bed; middle = new Vector3(q.x, s, q.z); surface = s; }
            }
            return deep > 0.15f;
        }
        internal static Vector3 Bank(Vector3 middle, Vector3 towards, float beyond)
        {
            var dir = towards - middle; dir.y = 0; dir.Normalize(); var p = middle;
            for (int i = 0; i < 400 && World.Water.Over(p + Vector3.up * 0.3f, out _, out _); i++) p += dir * 0.05f;
            return Floor(p + dir * beyond + Vector3.up);
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; Wildlife.TestQuick = true; _role = Role(); yield return new WaitForSeconds(_role == "guest" ? 6f : 10f);
            _me = Media.Radio.LocalPlayer(); var me = _me; var net = NetGame.Instance; NetGame.AutoWalkPaused = true; me.scripted = true;
            { float tw = Time.time + 150f; while ((!Together.Town.Town.Ready || !Pool.All.Any(p => p != null && p.spec != null && p.spec.pond)) && Time.time < tw) yield return null; yield return new WaitForSeconds(3f); }
            if (!Pond(out var mid, out float top)) { Say(false, "no pond anywhere"); Debug.Log($"[PondLife] {(_role == "guest" ? "guest " : "")}done: 1 wrong"); yield break; }
            var side = Bank(mid, mid + Vector3.right * 30f, 0.6f);
            if (_role == "guest") { yield return Guest(mid, side); yield break; }
            { float wait = Time.time + 45f; while (net.Others.Count() < 1 && Time.time < wait) yield return null; yield return new WaitForSeconds(2f); }
            var wl = Wildlife.One; var pets = Pets.One;
            if (wl == null || pets == null) { Say(false, "no animals at all"); Debug.Log("[PondLife] done: 1 wrong"); yield break; }

            // ================================================================= every kind's models, and their parts
            {
                var wrong = new List<string>(); int models = 0;
                foreach (var sp in Species.All)
                    foreach (string m in sp.models ?? new[] { sp.model })
                    {
                        models++;
                        int seed = 0; while (sp.ModelFor(seed) != m && seed < 50) seed++;
                        var c = Creature.Make(sp, seed);
                        if (c == null) { wrong.Add(m + ": no model"); continue; }
                        if (c.PieceOf("head") == null && !sp.frog && !sp.crab) wrong.Add(m + ": no head piece");      // (a frog and a crab are all one with their heads)
                        if (sp.bird && (c.PieceOf("wing_l") == null || c.PieceOf("wing_r") == null || c.PieceOf("leg_l") == null)) wrong.Add(m + ": a bird without wings or legs to move");
                        if (!sp.bird && c.PieceOf("leg_fl") == null) wrong.Add(m + ": no front legs to move");
                        if (sp.swims && Mathf.Abs(c.Point("waterline").y - c.transform.position.y - 0.2f * c.size) < 1e-4f) wrong.Add(m + ": no waterline mark");
                        c.transform.position = side + Vector3.up * 30f;
                        foreach (byte st in new byte[] { Creature.Idle, Creature.Walk, Creature.Eat, Creature.Sit, Creature.Sleep, Creature.Fly, Creature.Happy, Creature.Curl, Creature.Float, Creature.Swim, Creature.Dabble, Creature.Doze }) { c.state = st; yield return null; }
                        var b = Together.Games.Tool.LocalBounds(c.transform);
                        if (float.IsNaN(b.size.x) || b.size.magnitude > 6f) wrong.Add(m + $": {b.size.magnitude:0.0} m across after every state");
                        Destroy(c.gameObject);
                    }
                int others = 0;
                foreach (string m in new[] { "animal_buzzard", "animal_swallow" })
                { others++; if (Resources.Load<GameObject>("Catalogue/" + m) == null) wrong.Add(m + ": no model"); }
                Say(wrong.Count == 0, $"{Species.All.Length} kinds of animal, {models} models between them, each with a head and legs or wings that move, through every thing it can be doing; {others} more models for the sky{(wrong.Count > 0 ? ": " + string.Join("; ", wrong) : "")}");
                var noFood = Species.All.Where(s => s.Fed && (s.eats == null || s.eats.Length == 0 || s.gain <= 0)).Select(s => s.name).ToList();
                var bad = new List<string>();
                foreach (var s in Species.All) foreach (string f in new[] { "food_bread", "food_rice", "food_milk", "food_cheese", "food_crisps", "food_bacon" }) { var ing = Food.Get(f); if (ing != null && s.Likes(ing)) bad.Add(s.name + " takes " + ing.name); }
                Say(noFood.Count == 0 && bad.Count == 0, $"every kind that can be fed has its foods in words and a number of meals; none takes bread, rice, milk, cheese, chips or bacon{(noFood.Count + bad.Count > 0 ? ": " + string.Join(", ", noFood.Concat(bad)) : "")}");
            }

            // ================================================================= who lives round the pond, by day
            me.Warp(Bank(mid, mid + Vector3.right * 30f, 14f) + Vector3.up * 0.05f); yield return new WaitForSeconds(5f);
            {
                int wet = 0, lost = 0, dayOnly = 0, nightOnly = 0, young = 0;
                foreach (var w in wl.All)
                {
                    bool over = World.Water.Over(w.pos + Vector3.up * 0.3f, out float s, out float bed) && s - bed > 0.04f;
                    if (!w.air && over && !w.sp.swims && !(w.sp.wader && s - bed < 0.35f)) { wet++; Debug.Log($"[PondLife] in water: {w.id} at {w.pos}"); }
                    if (w.sp.little) { young++; if (wl.Find(w.mother) == null) lost++; }
                    if (w.sp.night) nightOnly++; if (w.sp.day) dayOnly++;
                }
                Say(wl.Count > 0 && wet == 0 && lost == 0 && nightOnly == 0, $"by day, within 110 m of the pond: {wl.Report()} ({wl.Count} in all, {young} of them young with their mothers); {wet} that can't swim in the water, {lost} young without a mother, {nightOnly} night animals out by day");
                var onPond = wl.All.Where(w => Flat(w.pos, mid) < 12f).GroupBy(w => w.sp.plural).Select(g => g.Count() + " " + g.Key).ToList();
                Debug.Log($"[PondLife] host: on and beside the pond itself: {(onPond.Count > 0 ? string.Join(", ", onPond) : "nobody")}");
            }

            // ================================================================= by night
            var moods = FindFirstObjectByType<World.MoodController>();
            if (moods != null)
            {
                moods.Set("night"); yield return new WaitForSeconds(4f);
                int dayNear = wl.All.Count(w => w.sp.day && net != null && Flat(w.pos, me.transform.position) > 30f);
                var night = wl.All.Where(w => w.sp.night).GroupBy(w => w.sp.plural).Select(g => g.Count() + " " + g.Key).ToList();
                Say(Wildlife.Dark && dayNear == 0, $"by night: {wl.Report()}; day birds left further off than 30 m: {dayNear}; out only now: {(night.Count > 0 ? string.Join(", ", night) : "none in these squares")}");
                moods.Set("day"); yield return new WaitForSeconds(2f);
            }
            else Say(false, "no time of day to change");
            Wildlife.OnlyPut = true; wl.Clear(); yield return null;

            // ================================================================= a duck and her ducklings
            var duck = Species.Get("duck"); Wildlife.Wild hen = null;
            for (int k = 0; k < 40 && hen == null; k++) { wl.Clear(); var w = wl.Put(duck, mid, "duck:test:h" + k); if (w != null && w.body.model == "animal_mallard_hen") hen = w; }
            if (hen == null) { Say(false, "no hen among forty ducks"); }
            else
            {
                me.Warp(Bank(mid, mid + Vector3.right * 30f, 9f) + Vector3.up * 0.05f);
                yield return new WaitForSeconds(2.5f);
                var brood = wl.BroodOf(hen); float far = 0; int afloat = 0;
                foreach (var y in brood) { far = Mathf.Max(far, Flat(y.pos, hen.pos)); if (y.afloat && Mathf.Abs(y.pos.y - top) < 0.03f) afloat++; }
                Say(hen.afloat && Mathf.Abs(hen.pos.y - top) < 0.03f && hen.body.Afloat > 0.9f && brood.Count >= 2 && afloat == brood.Count && far < 0.4f * brood.Count + 1.2f,
                    $"a duck put on the pond: {(hen.afloat ? "afloat" : "NOT afloat")}{(hen.air ? ", in the air" : "")} ({hen.pos.y - top:0.00} m off the water's top, {Flat(hen.pos, mid):0.0} m from its middle, shown as {hen.shown}, sitting {hen.body.Afloat:0.0} of the way down to her waterline), {brood.Count} ducklings behind her, {afloat} of them afloat, the last {far:0.0} m from her");
                // she swims about, and they keep up
                float t0 = Time.time, swum = 0, worst = 0, wetFor = 0, airFor = 0; var last = hen.pos; bool tipped = false, swimming = false; float tip = 0;
                while (Time.time - t0 < 45f && !(tipped && swum > 2f))
                {
                    yield return null; swum += Flat(hen.pos, last); last = hen.pos; swimming |= hen.shown == Creature.Swim;
                    tip = Mathf.Max(tip, hen.body.TippedUp); tipped |= hen.shown == Creature.Dabble && hen.body.TippedUp > 60f;
                    if (hen.afloat) wetFor += Time.deltaTime; if (hen.air) airFor += Time.deltaTime;
                    foreach (var y in brood) worst = Mathf.Max(worst, Flat(y.pos, hen.pos));
                }
                Say(swimming && tipped && swum > 2f && worst < 0.4f * brood.Count + 2.5f, $"in {Time.time - t0:0} s she swam {swum:0.0} m about the pond and tipped up to feed ({tip:0} degrees over); her ducklings were never more than {worst:0.0} m behind; afloat for {wetFor:0} s of it, in the air for {airFor:0} s");

                // food at the water's edge: she comes for it, and it counts for me
                var edge = Bank(mid, me.transform.position, 0.35f); int told = Wildlife.ToldCount;
                me.Warp(Bank(mid, me.transform.position, 3f) + Vector3.up * 0.05f); yield return new WaitForSeconds(0.5f);
                string corn = Put("food_sweetcorn", edge + Vector3.up * 0.03f); yield return new WaitForSeconds(1.5f);
                me.Warp(Bank(mid, me.transform.position, 9f) + Vector3.up * 0.05f);
                t0 = Time.time; while (Time.time - t0 < 70f && Wildlife.Trust(hen, net.playerName) < 0.19f) yield return null;
                Say(Wildlife.Trust(hen, net.playerName) > 0.19f && Wildlife.ToldCount > told, $"sweetcorn left on the bank 35 cm from the water, me 9 m back: {(Wildlife.Trust(hen, net.playerName) > 0.19f ? $"she came out for it after {Time.time - t0:0} s" : $"not eaten in 70 s (she is {Flat(hen.pos, edge):0.0} m from it, {(hen.afloat ? "afloat" : "ashore")})")}; told \"{Wildlife.ToldLine}\"");

                // walked at: she paddles off with them, and doesn't fly
                yield return new WaitForSeconds(3f);
                t0 = Time.time; while (Time.time - t0 < 25f && !hen.afloat) yield return null;
                var near = Bank(mid, hen.pos + (hen.pos - mid).normalized * 20f + Vector3.right * 0.01f, 0.5f); float before = Flat(hen.pos, near); bool flew = false;
                me.Warp(near + Vector3.up * 0.05f); float gone = 0;
                for (t0 = Time.time; Time.time - t0 < 5f;) { yield return null; flew |= hen.air; gone = Mathf.Max(gone, Flat(hen.pos, near)); }
                Say(!flew && (before > 2.6f || gone > before + 0.5f), $"me stepping up to the bank {before:0.0} m from her: she {(flew ? "flew off and left her ducklings" : gone > before + 0.5f ? $"paddled off to {gone:0.0} m" : "stayed (too far to mind)")}; ducklings with her: {wl.BroodOf(hen).Count(y => Flat(y.pos, hen.pos) < 4f)} of {brood.Count}");

                // fed all the way: a friend for life who stays
                me.Warp(Bank(mid, mid + Vector3.right * 30f, 9f) + Vector3.up * 0.05f); int petsWas = Pets.Mine.Count;
                for (int i = 0; i < 6 && Wildlife.Trust(hen, net.playerName) < 0.999f; i++) wl.TestFeed(hen, net.playerName, "food_sweetcorn");
                yield return new WaitForSeconds(1f);
                Say(Wildlife.Trust(hen, net.playerName) > 0.999f && Pets.Mine.Count == petsWas && wl.Find(hen.handle) != null && Wildlife.ToldLine.Contains("friend for life"), $"fed until she trusts me all the way: still on her pond with her ducklings, not my pet; told \"{Wildlife.ToldLine}\"");
            }

            // ================================================================= a drake: flies when walked at, and becomes a pet
            {
                wl.Clear(); Wildlife.Wild drake = null;
                for (int k = 0; k < 40 && drake == null; k++) { wl.Clear(); var w = wl.Put(duck, mid, "duck:test:d" + k); if (w != null && w.body.model == "animal_mallard") drake = w; }
                me.Warp(Bank(mid, mid + Vector3.right * 30f, 9f) + Vector3.up * 0.05f); yield return new WaitForSeconds(1.5f);
                bool none = drake != null && wl.BroodOf(drake).Count == 0 && drake.afloat;
                // (on the water he paddles off as she did; on the bank he flies)
                var bank = Bank(mid, mid + Vector3.back * 30f, 1.2f); Wildlife.Wild ashore = wl.Put(duck, bank, "duck:test:ashore", false);
                yield return new WaitForSeconds(1f); me.Warp(bank + (bank - mid).normalized * 1.5f + Vector3.up * 0.05f); bool flew = false;
                for (float t0 = Time.time; Time.time - t0 < 3f;) { yield return null; flew |= ashore != null && ashore.air; }
                Say(none && flew, $"a drake on the pond: afloat, no ducklings; a duck standing on the bank with me 1.5 m from it: {(flew ? "flew off" : "stayed")}");
                me.Warp(Bank(mid, mid + Vector3.right * 30f, 9f) + Vector3.up * 0.05f); int petsWas = Pets.Mine.Count;
                if (drake != null) for (int i = 0; i < 6 && wl.Find(drake.handle) != null; i++) wl.TestFeed(drake, net.playerName, "food_sweetcorn");
                yield return new WaitForSeconds(2f);
                Say(Pets.Mine.Count == petsWas + 1 && Pets.Mine.Last().species == "duck", $"the drake fed all the way: {(Pets.Mine.Count == petsWas + 1 ? "my pet (" + Pets.Mine.Last().name + " the " + Pets.Mine.Last().species + ")" : "not my pet")}");
            }

            // ================================================================= heron, frog, pond turtle
            {
                wl.Clear(); me.Warp(Bank(mid, mid + Vector3.right * 30f, 16f) + Vector3.up * 0.05f);
                var b1 = Bank(mid, mid + Vector3.left * 30f, 0.8f); var b2 = Bank(mid, mid + Vector3.forward * 30f, 0.8f); var b3 = Bank(mid, mid + Vector3.back * 30f, 0.8f);
                var heron = wl.Put(Species.Get("heron"), b1); var frog = wl.Put(Species.Get("frog"), b2); var turtle = wl.Put(Species.Get("terrapin"), b3);
                yield return new WaitForSeconds(8f);
                bool heronOk = heron != null && !heron.afloat && (!World.Water.Over(heron.pos + Vector3.up * 0.3f, out float hs, out float hb) || hs - hb < 0.35f);
                Say(heronOk && frog != null && turtle != null, $"a heron on the bank: {(heron == null ? "none" : heron.afloat ? "floating like a duck" : "on its feet")}, {Flat(heron?.pos ?? b1, b1):0.0} m from where it began; a frog {(frog != null && frog.afloat ? "in the water" : "on the bank")}; a pond turtle {(turtle != null && turtle.afloat ? "in the water" : "on the bank")}");
                // the frog can't be fed or stroked, and says so; the turtle pulls its head in
                int told = Wildlife.ToldCount; me.Warp(frog.pos + (frog.pos - mid).normalized * 4f + Vector3.up * 0.05f); yield return new WaitForSeconds(0.3f);
                wl.Asked((byte)net.MyId, frog.handle, Wildlife.AskStroke, ""); yield return null;
                bool frogSaid = Wildlife.ToldCount > told && Wildlife.ToldLine.Contains("flies");
                if (!turtle.afloat) { me.Warp(turtle.pos + (turtle.pos - mid).normalized * 1.5f + Vector3.up * 0.05f); }
                bool curled = false; for (float t0 = Time.time; Time.time - t0 < 2.5f;) { yield return null; curled |= turtle.state == Creature.Curl; }
                Say(frogSaid && (curled || turtle.afloat), $"Use on the frog: \"{Wildlife.ToldLine}\"; me 1.5 m from the turtle: {(turtle.afloat ? "it was in the water" : curled ? "it pulled its head and legs in" : "it took no notice")}");
            }
            net.SendEnvelope(NetGame.Everyone, "pondlife", "done");
            yield return new WaitForSeconds(1f);
            Debug.Log($"[PondLife] done: {_bad} wrong");
        }

        IEnumerator Guest(Vector3 mid, Vector3 side)
        {
            var me = _me; var net = NetGame.Instance; me.Warp(Bank(mid, mid + Vector3.right * 30f, 11f) + Vector3.forward * 3f + Vector3.up * 0.05f);
            bool done = false; net.EnvelopeReceived += (f, kind, header, _) => { if (kind == "pondlife" && header == "done") done = true; };
            float until = Time.time + 400f; int most = 0; bool swim = false, dabble = false, low = false; var kinds = new HashSet<string>();
            while (Time.time < until && !done)
            {
                yield return new WaitForEndOfFrame(); var wl = Wildlife.One; if (wl == null) continue;
                most = Mathf.Max(most, wl.SeenCount);
                foreach (var c in wl.SeenAll) if (c != null) { kinds.Add(c.species.name); swim |= c.state == Creature.Swim; dabble |= c.state == Creature.Dabble && c.TippedUp > 50f; low |= c.Afloat > 0.9f; }
            }
            Say(swim && dabble && low && kinds.Contains("duckling"), $"the other player's game: up to {most} animals seen at once ({string.Join(", ", kinds)}); ducks seen swimming: {swim}, down at their waterline: {low}, tipped up to feed: {dabble}");
            Debug.Log($"[PondLife] guest done: {_bad} wrong");
        }
    }
}
