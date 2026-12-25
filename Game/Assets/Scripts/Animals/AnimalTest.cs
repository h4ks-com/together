using System.Collections;
using System.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Animals
{
    /// <summary>-tg-animaltest host|guest|alone: wild animals (shy, never nearer than they dare, eating what is left out,
    /// warming to who feeds them, fed from the hand, stroked, going home with them) and pets (following, wearing what
    /// I wear, flying with me, riding my bike). Silent; nothing of hers read or saved; feeds count at once.</summary>
    public class AnimalTest : MonoBehaviour
    {
        public static string Role() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-animaltest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        int _bad; string _role; FirstPersonController _me;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[AnimalTest] {_role} {(ok ? "ok" : "WRONG")}: {s}"); }
        IEnumerator Hold(float seconds, params string[] keys) { float until = Time.time + seconds; while (Time.time < until) { foreach (var k in keys) Controls.Press(k); yield return null; } }
        static Vector3 Floor(Vector3 p) => Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var h, 8f, ~0, QueryTriggerInteraction.Ignore) ? h.point : p;
        void Aim(Vector3 at) { var d = at - _me.head.position; _me.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg); }
        IEnumerator UseOn(Creature c) { for (int i = 0; i < 12; i++) { Aim(c.Middle); yield return null; } Aim(c.Middle); Controls.Press("use"); yield return null; yield return null; }
        string Put(string id, Vector3 at) { string key = HouseLayout.NewKey(); NetGame.Instance.SendHandPlace(new HouseLayout.State { key = key, id = id, present = true, pos = at, rot = Quaternion.identity }); return key; }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; Wildlife.TestQuick = true; _role = Role(); yield return new WaitForSeconds(_role == "guest" ? 6f : 10f);
            _me = Media.Radio.LocalPlayer(); var me = _me; var net = NetGame.Instance; NetGame.AutoWalkPaused = true;
            if (Mouse.current == null) InputSystem.AddDevice<Mouse>();
            me.scripted = true; me.SetThirdPerson(false);
            var big = StreetDoc.Home; var spot = Floor(PlanDoc.World((big.x0 + big.x1) / 2, Mathf.Min(big.y0, big.y1) - 4f, 0.05f));
            var dir = Vector3.right; Vector3 P(float d, float side = 0) => Floor(spot + dir * d + Vector3.forward * side);
            if (_role == "guest") { yield return Guest(spot); yield break; }
            if (_role == "host") { float wait = Time.time + 45f; while (net.Others.Count() < 1 && Time.time < wait) yield return null; yield return new WaitForSeconds(2f); }
            me.Warp(spot + Vector3.up * 0.05f); me.SetLook(90, 0); yield return new WaitForSeconds(3.5f);
            var wl = Wildlife.One; var pets = Pets.One;
            if (wl == null || pets == null) { Say(false, "no animals at all (Wildlife never started)"); Debug.Log("[AnimalTest] done: 1 wrong"); yield break; }

            // ---- who lives round here
            {
                float nearest = 999; int wet = 0, indoors = 0;
                foreach (var w in wl.All) { nearest = Mathf.Min(nearest, Vector3.Distance(w.pos, me.transform.position)); if (!w.air && World.Water.Over(w.pos + Vector3.up * 0.3f, out float s, out float bed) && s > w.pos.y + 0.02f) { wet++; Debug.Log($"[AnimalTest] in water: {w.id} at {w.pos} (home {w.home}), state {w.state}, the water's top {s:0.00}, its bed {bed:0.00}, ground {World.Ground.Height(PlanDoc.Plan(w.pos)):0.00}"); } if (!Ride.Outside(w.pos)) indoors++; }
                Say(wl.Count > 0 && nearest > 3f && wet == 0 && indoors == 0, $"living within 110 m of the front of the house: {wl.Report()} ({wl.Count} in all); the nearest {nearest:0} m from me; {wet} standing in water, {indoors} indoors");
            }
            Wildlife.OnlyPut = true; wl.Clear(); yield return null;
            var pigeonKind = Species.Get("pigeon"); var bread = Food.Get("food_sweetcorn"); var loaf = Food.Get("food_bread"); var rice = Food.Get("food_rice");
            foreach (var kind in Species.All) if ((loaf != null && kind.Likes(loaf)) || (rice != null && kind.Likes(rice)) || (kind.Fed && (kind.eats == null || kind.eats.Length == 0))) Say(false, $"{kind.A} would take bread or rice, or has no foods in words");
            if (bread == null || !pigeonKind.Likes(bread)) Say(false, $"sweetcorn isn't something a pigeon eats ({(bread == null ? "no such food" : bread.kind)})");

            // ---- a pigeon: leaves when a stranger comes near
            {
                var w = wl.Put(pigeonKind, P(12)); yield return new WaitForSeconds(2.5f);
                bool calm = !w.air && Vector3.Distance(w.pos, me.transform.position) > 5f; var was = w.pos;
                me.Warp(w.pos - dir * 2f + Vector3.up * 0.05f); float t0 = Time.time; bool flew = false; float beat = 0, high = 0;
                while (Time.time - t0 < 6f && (!flew || w.air)) { flew |= w.air; if (w.body != null) { beat = Mathf.Max(beat, Mathf.Abs(w.body.WingBeat)); high = Mathf.Max(high, w.pos.y - was.y); } yield return new WaitForEndOfFrame(); }
                float off = Vector3.Distance(w.pos, me.transform.position);
                Say(calm && flew && !w.air && off > 8f && beat > 30f && high > 1f, $"a pigeon 12 m off: stays (I am a stranger, it lets me to {pigeonKind.shy:0.0} m). At 2 m from it: it flew off, wings beating {beat:0} degrees, {high:0.0} m up, and came down {off:0} m from me");
                wl.Clear();
            }
            // ---- a hedgehog curls up; a fox runs
            {
                me.Warp(spot + Vector3.up * 0.05f); yield return null;
                var hog = wl.Put(Species.Get("hedgehog"), P(9, 3)); yield return new WaitForSeconds(1f); var was = hog.pos;
                me.Warp(hog.pos - dir * 1.4f + Vector3.up * 0.05f); yield return new WaitForSeconds(1.2f);
                bool curled = hog.state == Creature.Curl; float eyes = hog.body.EyesOpen; yield return new WaitForSeconds(1.5f); float moved = Vector3.Distance(hog.pos, hog.state == Creature.Curl ? hog.pos : was);
                me.Warp(spot + Vector3.up * 0.05f); float t0 = Time.time; while (hog.state == Creature.Curl && Time.time - t0 < 6f) yield return null;
                Say(curled && eyes < 0.3f && hog.state != Creature.Curl, $"a hedgehog, me 1.4 m from it: curled up where it was, eyes shut ({eyes:0.00} open); uncurled {Time.time - t0:0.0} s after I had gone");
                wl.Clear();
                var fox = wl.Put(Species.Get("fox"), P(22)); yield return new WaitForSeconds(1f);
                me.Warp(fox.pos - dir * 7f + Vector3.up * 0.05f); t0 = Time.time; float fast = 0, swing = 0;
                while (Time.time - t0 < 3.5f) { fast = Mathf.Max(fast, fox.body.Speed); swing = Mathf.Max(swing, Mathf.Abs(fox.body.LegSwing)); yield return new WaitForEndOfFrame(); }
                float off = Vector3.Distance(fox.pos, me.transform.position);
                Say(off > 10.5f && fast > 4f && swing > 25f, $"a fox, me 7 m from it (it lets a stranger to {fox.sp.shy:0} m): ran off at up to {fast:0.0} m/s, legs swinging {swing:0} degrees, to {off:0} m from me; it never came nearer");
                wl.Clear();
            }

            // ---- feeding a pigeon: left on the ground, then from the hand; it warms to me, and comes home with me
            me.Warp(spot + Vector3.up * 0.05f); me.SetLook(90, 0); yield return null;
            {
                var w = wl.Put(pigeonKind, P(11)); yield return new WaitForSeconds(0.5f);
                // standing over the food: it won't come
                string key = Put("food_sweetcorn", P(6) + Vector3.up * 0.02f); me.Warp(P(6) - dir * 1.0f + Vector3.up * 0.05f); yield return new WaitForSeconds(5f);
                bool waited = Placed.All.ContainsKey(key) && Vector3.Distance(w.pos, me.transform.position) > 2.5f;
                me.Warp(spot + Vector3.up * 0.05f); float t0 = Time.time, down = 0; bool ate = false;
                while (Placed.All.ContainsKey(key) && Time.time - t0 < 25f) { ate |= w.state == Creature.Eat; down = Mathf.Max(down, w.body.HeadDown); yield return new WaitForEndOfFrame(); }
                float trust = Wildlife.Trust(w, net.playerName);
                Say(waited && ate && !Placed.All.ContainsKey(key) && Mathf.Abs(trust - 0.25f) < 0.01f && down > 30f, $"a loaf left 6 m from me and 5 m from a pigeon. Me standing a meter from the loaf for 5 s: {(waited ? "it kept away" : "it came anyway")}. Me back at 6 m: it came, pecked at it (head {down:0} degrees down) and the loaf was gone {Time.time - t0:0.0} s later; it trusts me {trust * 100:0}% (a friend for life after {pigeonKind.Feeds} feeds)");
                key = Put("food_sweetcorn", P(6) + Vector3.up * 0.02f); t0 = Time.time; while (Placed.All.ContainsKey(key) && Time.time - t0 < 25f) yield return null;
                trust = Wildlife.Trust(w, net.playerName);
                // it knows me now: it comes to meet me
                t0 = Time.time; bool glad = false; float near = 99;
                while (Time.time - t0 < 14f && !(glad && near < 2.6f)) { glad |= w.state == Creature.Happy; near = Mathf.Min(near, Vector3.Distance(w.pos, me.transform.position)); yield return null; }
                Say(Mathf.Abs(trust - 0.5f) < 0.01f && near < 2.6f && glad, $"a second loaf: {trust * 100:0}%. Now it comes to meet me: to {near:0.0} m, and was glad ({(glad ? "it showed it" : "it did not show it")})");
                // from the hand
                key = Put("food_sweetcorn", me.transform.position + dir * 0.4f + Vector3.up * 0.3f); yield return new WaitForSeconds(0.4f);
                Hands.Instance.TestHold(Placed.All[key]); yield return new WaitForSeconds(0.3f);
                string word = UI.Reticle.WordFor(me, out _); for (int i = 0; i < 12; i++) { Aim(w.body.Middle); yield return null; } word = UI.Reticle.WordFor(me, out _);
                int loved = w.body.Loved; yield return UseOn(w.body); yield return new WaitForSeconds(0.6f);
                trust = Wildlife.Trust(w, net.playerName);
                Say(word == "feed" && !Placed.All.ContainsKey(key) && Hands.Instance.Held == null && Mathf.Abs(trust - 0.75f) < 0.01f && w.body.Loved > loved, $"a loaf in my hand, pointing at the pigeon {Vector3.Distance(w.pos, me.transform.position):0.0} m off: the word is \"{word}\"; Use: it ate from my hand (the loaf gone, my hand empty), hearts, {trust * 100:0}%");
                Hands.Instance.TestLet();
                // stroked
                yield return new WaitForSeconds(2.2f); for (int i = 0; i < 12; i++) { Aim(w.body.Middle); yield return null; } word = UI.Reticle.WordFor(me, out _); loved = w.body.Loved;
                yield return UseOn(w.body); yield return new WaitForSeconds(0.4f);
                Say(word == "stroke" && w.body.Loved > loved && w.state == Creature.Happy, $"empty hands: the word is \"{word}\"; Use: stroked, it is glad, hearts");
                // the last feed: mine for good
                me.Warp(spot + Vector3.up * 0.05f); yield return new WaitForSeconds(0.3f);
                key = Put("food_sweetcorn", me.transform.position + dir * 1.2f + Vector3.up * 0.02f); t0 = Time.time; while (pets.Mine_.Count == 0 && Time.time - t0 < 25f) yield return null;
                yield return new WaitForSeconds(0.5f);
                Say(pets.Mine_.Count == 1 && wl.Count == 0 && pets.Mine_[0].body != null, $"a fourth loaf, at my feet: it ate it and is my pet now: {(pets.Mine_.Count == 1 ? pets.Mine_[0].name + " the " + pets.Mine_[0].species : "nothing")}; no wild pigeon left there");
            }
            if (pets.Mine_.Count == 0) { Debug.Log($"[AnimalTest] done: {_bad + 1} wrong"); yield break; }

            // ---- pets follow, all of them
            var fox2 = pets.Adopt(Species.Get("fox"), 4242, me.transform.position - dir * 2f, 90);
            var hog2 = pets.Adopt(Species.Get("hedgehog"), 777, me.transform.position - dir * 2.5f, 90);
            yield return new WaitForSeconds(1f);
            {
                var p0 = me.transform.position; float t0 = Time.time, swing = 0, beat = 0, lag = 0; bool ran = false;
                while (Time.time - t0 < 3f) { Controls.Press("forward"); Controls.Press("run"); swing = Mathf.Max(swing, Mathf.Abs(fox2.body.LegSwing)); beat = Mathf.Max(beat, Mathf.Abs(pets.Mine_[0].body.WingBeat)); ran |= fox2.state == Creature.Run; lag = Mathf.Max(lag, Vector3.Distance(fox2.pos, me.transform.position)); yield return new WaitForEndOfFrame(); }
                float went = Vector3.Distance(p0, me.transform.position); yield return new WaitForSeconds(3.2f);
                float far = Mathf.Max(Vector3.Distance(fox2.pos, me.transform.position), Vector3.Distance(hog2.pos, me.transform.position));
                var bird = pets.Mine_[0]; float birdFar = Vector3.Distance(bird.pos, me.transform.position), birdUp = bird.pos.y - Floor(bird.pos).y;
                Say(went > 10f && far < 3.2f && ran && swing > 25f && fox2.state == Creature.Sit && beat > 25f && birdFar < 12f, $"three pets (a pigeon, a fox, a hedgehog). I ran {went:0} m in 3 s: the fox ran behind (legs {swing:0} degrees, never more than {lag:0.0} m back), the pigeon flew (wings {beat:0} degrees); 3 s after I stopped the fox and the hedgehog are within {far:0.0} m and the fox is sitting; the pigeon is {birdFar:0.0} m off, {birdUp:0.0} m over what is under it");
            }
            // ---- a bird of mine is never on the floor: it flies round me, and sits on something high when I stand still
            {
                var bird = pets.Mine_[0]; me.Warp(spot + Vector3.up * 0.05f); yield return new WaitForSeconds(0.5f);
                float t0 = Time.time, low = 99f; bool sat = false;
                while (Time.time - t0 < 14f && !sat) { sat = bird.bird != null && bird.bird.mode == Pets.Perched; if (bird.bird != null && bird.bird.mode == Pets.Following && Physics.Raycast(bird.pos + Vector3.up * 0.1f, Vector3.down, out var under, 30f, ~0, QueryTriggerInteraction.Ignore)) low = Mathf.Min(low, under.distance - 0.1f); yield return null; }
                float took = Time.time - t0, high = bird.pos.y - me.transform.position.y, off = Vector3.Distance(bird.pos, me.transform.position); byte sitState = bird.state; float air = bird.body.Air;
                yield return new WaitForSeconds(1f); air = bird.body.Air;
                Say(sat && high >= 1f && off < 14f && sitState == Creature.Idle && air < 0.05f && pets.PerchesKnown > 0 && low > 0.4f, $"standing still in front of the house: {pets.PerchesKnown} high places found round me; the pigeon {(sat ? $"sat down on one after {took:0.0} s" : "never sat down")}, {high:0.0} m above my feet and {off:0.0} m from me, wings shut ({air:0.00}); flying round me before that it was never lower than {low:0.00} m over what was under it");
                // I go: it leaves its perch and comes
                var p0 = me.transform.position; t0 = Time.time; while (Time.time - t0 < 4f) { Controls.Press("forward"); Controls.Press("run"); yield return null; }
                float gone = Vector3.Distance(p0, me.transform.position); yield return new WaitForSeconds(0.4f);
                bool came = bird.bird.mode != Pets.Perched || Vector3.Distance(bird.pos, me.transform.position) < 11f; off = Vector3.Distance(bird.pos, me.transform.position);
                Say(gone > 12f && came && off < 12f, $"I ran {gone:0} m on: the pigeon {(bird.bird.mode == Pets.Perched ? "sits" : "is flying")} {off:0.0} m from me (it left its perch and came)");
                me.Warp(spot + Vector3.up * 0.05f); yield return new WaitForSeconds(2.5f);
            }
            // ---- stroking my own
            {
                int loved = fox2.body.Loved; for (int i = 0; i < 12; i++) { Aim(fox2.body.Middle); yield return null; } string word = UI.Reticle.WordFor(me, out _);
                yield return UseOn(fox2.body); yield return new WaitForSeconds(0.3f);
                Say(word == "stroke " + fox2.name && fox2.body.Loved > loved && fox2.state == Creature.Happy, $"pointing at my fox: \"{word}\"; Use: hearts, tail wagging {Mathf.Abs(fox2.body.TailWag):0} degrees");
                me.SetLook(90, 0);
            }
            // ---- the phone's Pets app (its asks, through the phone's own bridge), and what a companion is told
            {
                var st = Together.Phone.PhoneBridge.TestState()["pets"]; int n = (st?["mine"] as Newtonsoft.Json.Linq.JArray)?.Count ?? 0, kinds = (st?["kinds"] as Newtonsoft.Json.Linq.JArray)?.Count ?? 0, knows = (st?["knows"] as Newtonsoft.Json.Linq.JArray)?.Count ?? -1;
                string was = fox2.name; var r1 = Together.Phone.PhoneBridge.TestDo("pets", new Newtonsoft.Json.Linq.JObject { ["index"] = 1, ["name"] = "  Rusty  " });
                var r0 = Together.Phone.PhoneBridge.TestDo("pets", new Newtonsoft.Json.Linq.JObject { ["index"] = 1, ["name"] = "   " });
                Say(n == 3 && kinds == Species.All.Count(s => s.Fed) && knows >= 0 && fox2.name == "Rusty" && (string)r0["said"] == "Give it a name first", $"the Pets app: {n} pets listed, {kinds} kinds of animal, {knows} wild ones getting to know me; renamed {was} \"{fox2.name}\" (\"{(string)r1["said"]}\"); an empty name refused (\"{(string)r0["said"]}\")");
                var r2 = Together.Phone.PhoneBridge.TestDo("pets", new Newtonsoft.Json.Linq.JObject { ["index"] = 1, ["stay"] = true });
                var stayAt = fox2.pos; var back = me.transform.position; me.Warp(back + dir * 9f); yield return new WaitForSeconds(2.5f);
                float moved = Vector3.Distance(fox2.pos, stayAt), others = Mathf.Max(Vector3.Distance(pets.Mine_[0].pos, me.transform.position) - 8f, Vector3.Distance(hog2.pos, me.transform.position));
                string told = Together.AI.AiAgent.AnimalsAbout(me.transform.position).Trim();
                Together.Phone.PhoneBridge.TestDo("pets", new Newtonsoft.Json.Linq.JObject { ["index"] = 1, ["stay"] = false }); yield return new WaitForSeconds(3f);
                float came = Vector3.Distance(fox2.pos, me.transform.position);
                Say(moved < 0.3f && others < 3.5f && came < 3.5f && told.Contains("Rusty") && told.Contains("pet fox"), $"Wait here (\"{(string)r2["said"]}\"): I went 9 m on, the fox stayed (moved {moved:0.00} m) and the other two came (within {others:0.0} m); Wait here off: it came (to {came:0.0} m). A companion beside me is told: {told.Replace("\n", " | ")}");
            }
            // ---- where one waits is written down with it, and one that waits in another world is not in this one
            //      (her report of 2026-12-24: two dogs told to wait stood at the corner of the house, the middle of the
            //      world, when the game was opened again: the spot was never in the file)
            {
                Together.Phone.PhoneBridge.TestDo("pets", new Newtonsoft.Json.Linq.JObject { ["index"] = 1, ["stay"] = true }); yield return null;
                var spot1 = fox2.pos; var read = JsonUtility.FromJson<Pets.Pet>(JsonUtility.ToJson(fox2));
                bool kept = read != null && read.stay && read.stayIn == "mine" && Vector3.Distance(read.stayAt, spot1) < 0.002f && !Pets.Mend(read) && read.stay;
                var old = JsonUtility.FromJson<Pets.Pet>("{\"species\":\"village_dog\",\"name\":\"Doudou\",\"seed\":7,\"since\":\"2026-12-01\",\"stay\":true}");
                bool mended = old != null && old.stay && Pets.Mend(old) && !old.stay;
                Say(kept && mended, $"told to wait, the fox's spot is in what is written of it (read back: waiting {read?.stay}, in \"{read?.stayIn}\", {(read != null ? Vector3.Distance(read.stayAt, spot1) : -1f):0.000} m from where it is); one from a file with no spot stops waiting and is with me again ({(mended ? "yes" : "NO")})");
                // as if I had gone into a friend's world: the fox waits in mine
                Pets.TestWorld = "room:somebody"; yield return new WaitForSeconds(1.0f);
                bool gone = fox2.body == null && fox2.away && fox2.state == Creature.Gone, othersHere = pets.Mine_[0].body != null && hog2.body != null; string task = Pets.TaskOf(fox2);
                Pets.TestWorld = null; yield return new WaitForSeconds(1.0f);
                float off = Vector3.Distance(fox2.pos, spot1);
                Say(gone && othersHere && task.Contains("your own world") && fox2.body != null && !fox2.away && off < 0.05f, $"in somebody else's world the fox that waits in mine is not there ({(gone ? "no body" : "STILL THERE")}; the phone says \"{task}\"), the other two are ({(othersHere ? "yes" : "NO")}); back in mine it is waiting where I left it ({off:0.00} m off)");
                Together.Phone.PhoneBridge.TestDo("pets", new Newtonsoft.Json.Linq.JObject { ["index"] = 1, ["stay"] = false }); yield return new WaitForSeconds(3f);
            }
            // ---- on my bike
            {
                string bike = Put("bike_swallow", me.transform.position + dir * 1.6f); yield return new WaitForSeconds(0.8f);
                var ride = Ride.ByKey(bike); yield return null;
                if (ride != null) { me.Warp(ride.transform.position + Quaternion.Euler(0, ride.transform.eulerAngles.y, 0) * Vector3.left * 0.8f + Vector3.up * 0.05f); yield return new WaitForSeconds(1.2f); ride.Use(me); }
                yield return new WaitForSeconds(1.5f); bool on = me.Riding != null;
                int seated = pets.Mine_.Count(p => Vector3.Distance(p.pos, ride != null ? ride.transform.position : p.pos + Vector3.one * 9) < 1.6f && p.still == 0 && p.state != Creature.Walk && p.state != Creature.Run);
                var p0 = me.transform.position; me.aiDriven = true; me.aiMove = new Vector3(0, 0, 99f); yield return new WaitForSeconds(2.5f); me.aiMove = Vector3.zero; me.aiDriven = false; float went = Vector3.Distance(p0, me.transform.position);
                float far = pets.Mine_.Max(p => Vector3.Distance(p.pos, ride != null ? ride.transform.position : p.pos));
                Say(on && pets.RideSeats > 0 && seated == 3 && went > 6f && far < 1.6f, $"on the flying bicycle{(on ? "" : " (I am NOT on it)")} ({pets.RideSeats} places for them besides the bars): {seated} of 3 aboard; ridden {went:0} m: none more than {far:0.0} m from the bike");
                Controls.Press("use"); yield return new WaitForSeconds(1.5f);
                float beside = Mathf.Max(Vector3.Distance(fox2.pos, me.transform.position), Vector3.Distance(hog2.pos, me.transform.position));
                Say(me.Riding == null && beside < 3.5f && pets.Mine_[0].state == Creature.Fly, $"off the bike: the fox and the hedgehog are down beside me again, the further {beside:0.0} m; the pigeon is in the air again");
            }
            // ---- they wear what I wear, and fly with me
            {
                string hat = Put("hat_heli", P(0, 0) + (me.transform.position - spot) + dir * 1.2f); yield return new WaitForSeconds(0.8f);
                var worn = Fly.Wings.ByKey(hat); if (worn != null) worn.Use(me); yield return new WaitForSeconds(1.2f);
                bool hats = pets.Mine_.All(p => p.body.species.FliesItself ? p.body.WornCount == 0 && p.body.WornWings == "" : p.body.WornWings == "hat_heli" && p.body.WornCount == 1);
                // (the hard case: the pigeon sitting on something low when I take off. It has to leave it and come up
                // with me: once it stayed on a fence while I hovered 9 m over it, and which it did was chance)
                var pigeon = pets.Mine_[0]; float w0 = Time.time; while (Time.time - w0 < 16f && !(pigeon.bird != null && pigeon.bird.mode == Pets.Perched)) yield return null;
                bool satLow = pigeon.bird != null && pigeon.bird.mode == Pets.Perched; float satAt = pigeon.pos.y - me.transform.position.y;
                float y0 = me.transform.position.y; Controls.Press("jump"); yield return new WaitForSeconds(0.3f); Controls.Press("jump"); yield return Hold(1.6f, "jump"); yield return new WaitForSeconds(2.2f);
                float up = me.transform.position.y - y0, low = pets.Mine_.Min(p => p.pos.y - y0), offBy = pets.Mine_.Max(p => Vector3.Distance(p.pos, me.transform.position) - (p.body.species.FliesItself ? 3f : 0f));
                bool flying = pets.Mine_.All(p => p.body.aloft) && fox2.state == Creature.Float && pets.Mine_[0].state == Creature.Fly;
                Say(worn != null && hats && up > 4f && low > up - 1.5f && offBy < 3.5f && flying, $"the helicopter hat on me: a small one on the fox and the hedgehog, none on the pigeon, which has wings of its own ({(hats ? "yes" : "no")}). Up {up:0.0} m and hovering: the lowest of them {low:0.0} m up, none more than {offBy:0.0} m from me, the fox and hedgehog paddling the air, the pigeon on its own wings ({(satLow ? $"it was sitting {satAt:0.0} m above my feet when I took off, and left its perch" : "it was in the air when I took off: it never sat down in 16 s")})");
                float t0 = Time.time; while (me.Winging && Time.time - t0 < 8f) { Controls.Press("dive"); yield return null; } yield return new WaitForSeconds(2f);
                float highest = pets.Mine_.Where(p => !p.body.species.FliesItself).Max(p => p.pos.y - me.transform.position.y);
                string shoes = Put("shoes_comet", me.transform.position + dir * 1.0f); yield return new WaitForSeconds(0.8f);
                var sh = Fly.Shoes.ByKey(shoes); if (sh != null) sh.Use(me); yield return new WaitForSeconds(1.2f);
                int hatOn = me.Worn != null ? 1 : 0;
                Say(!me.Winging && highest < 0.4f && me.Feet != null && fox2.body.WornShoes == "shoes_comet" && fox2.body.WornCount == 2 + hatOn && pets.Mine_[0].body.WornCount == 0 && hog2.body.WornCount == 2 + hatOn, $"down again: the fox and the hedgehog on the ground with me (the higher {highest:0.00} m above my feet). Flying shoes on me: {(me.Feet != null ? "on" : "NOT on")}{(hatOn == 1 ? ", the hat still on" : ", and with them the hat came off")}; the fox and the hedgehog wear {fox2.body.WornCount - hatOn} small pairs each{(hatOn == 1 ? " and their hats" : ", and no hats now")}; the pigeon wears nothing ({pets.Mine_[0].body.WornCount}): it flies by itself");
            }
            // ---- my gloves on their front paws; with me on a board's deck; with me in a lift
            {
                string gl = Put("gloves_comet", me.transform.position + dir * 1.0f); yield return new WaitForSeconds(0.8f);
                var g = Fly.Gloves.All.FirstOrDefault(x => x != null && x.placed != null && x.placed.key == gl); if (g != null) g.Use(me); yield return new WaitForSeconds(1.2f);
                Say(me.Gloved != null && fox2.body.WornGloves == "gloves_comet", $"my comet gloves on{(me.Gloved != null ? "" : " (they are NOT on me)")}: the fox has a pair on its front paws (\"{fox2.body.WornGloves}\", {fox2.body.WornCount} things on it)");
                if (me.Gloved != null) me.GlovesOff();
                yield return new WaitForSeconds(0.5f);
                string board = Put("skateboard", me.transform.position + dir * 1.4f); yield return new WaitForSeconds(0.8f);
                var deck = Ride.ByKey(board);
                if (deck != null) { me.Warp(deck.transform.position + Quaternion.Euler(0, deck.transform.eulerAngles.y, 0) * Vector3.left * 0.6f + Vector3.up * 0.05f); yield return new WaitForSeconds(1.0f); deck.Use(me); }
                yield return new WaitForSeconds(1.5f);
                float near = Mathf.Min(Vector3.Distance(fox2.pos, me.transform.position), Vector3.Distance(hog2.pos, me.transform.position));
                Say(me.OnRide && near < 0.6f && pets.How != "deck", $"on a skateboard{(me.OnRide ? "" : " (I am NOT on it)")}: one that walks rides the deck in front of my feet ({near:0.00} m from me); the pigeon does not ({pets.How})");
                if (me.Riding != null && deck != null) deck.Use(me);
                yield return new WaitForSeconds(0.8f);
                var car = Together.Build.LiftCar.All.FirstOrDefault(c => c != null && c.Car != null);
                if (car == null) Debug.Log($"[AnimalTest] {_role} no elevator in this house: pets in an elevator not checked");
                else
                {
                    me.Warp(car.Car.position + Vector3.up * 0.1f); yield return new WaitForSeconds(1.0f);
                    float flat = pets.Mine_.Max(p => new Vector2(p.pos.x - me.transform.position.x, p.pos.z - me.transform.position.z).magnitude), dy = pets.Mine_.Where(p => !p.body.species.FliesItself).Max(p => Mathf.Abs(p.pos.y - me.transform.position.y)), hover = pets.Mine_[0].pos.y - me.transform.position.y;
                    Say(pets.How == "carried" && flat < 0.8f && dy < 0.35f && hover > 0.7f && hover < 2.3f, $"in an elevator's car: all of them are in it with me ({pets.How}; the furthest {flat:0.00} m from me; the fox and the hedgehog on its floor, {dy:0.00} m above or below my feet; the pigeon hovering {hover:0.0} m up, by my head)");
                }
            }
            {
                int n = pets.Mine_.Count; var body = hog2.body; var r = Together.Phone.PhoneBridge.TestDo("pets", new Newtonsoft.Json.Linq.JObject { ["index"] = 2, ["free"] = true }); yield return null; yield return null;
                Say(pets.Mine_.Count == n - 1 && !pets.Mine_.Contains(hog2) && body == null, $"Set free from the app (\"{(string)r["said"]}\"): {n} pets, then {pets.Mine_.Count}, and it is gone from beside me");
            }
            yield return new WaitForSeconds(_role == "host" ? 3f : 0.2f);
            Debug.Log(_bad == 0 ? "[AnimalTest] done: 0 wrong" : $"[AnimalTest] done: {_bad} wrong");
        }

        IEnumerator Guest(Vector3 spot)
        {
            var me = _me; var net = NetGame.Instance; me.Warp(spot + new Vector3(-5f, 0.05f, 4f)); me.SetLook(90, 0);
            float until = Time.time + 300f; int wild = 0, most = 0; bool flew = false, curled = false, hats = false, aloft = false, shoes = false, told = false; string names = ""; float nearThem = 99;
            var shown = new bool[64]; int hid = -1; bool again = false;
            var wl = Wildlife.One; var pets = Pets.One;
            while (Time.time < until && !told)
            {
                yield return new WaitForEndOfFrame(); wl = Wildlife.One; pets = Pets.One; if (wl == null || pets == null) continue;
                wild = Mathf.Max(wild, wl.SeenCount);
                foreach (var c in wl.SeenAll) if (c != null) { flew |= c.state == Creature.Fly && c.Air > 0.5f; curled |= c.state == Creature.Curl; }
                int n = pets.OthersCount(0); most = Mathf.Max(most, n);
                if (n >= 3)
                {
                    names = string.Join(", ", Enumerable.Range(0, n).Select(i => pets.OthersName(0, i)));
                    var o = net.Others.FirstOrDefault();
                    for (int i = 0; i < n && i < shown.Length; i++) { var b = pets.OthersBody(0, i); if (b == null) continue; if (b.gameObject.activeSelf) { shown[i] = true; again |= hid == i; } else if (shown[i] && hid < 0) hid = i; }
                    for (int i = 0; i < n; i++) { var b = pets.OthersBody(0, i); if (b == null || !b.gameObject.activeSelf) continue; hats |= b.WornWings == "hat_heli"; aloft |= b.aloft && b.state == Creature.Float; shoes |= b.WornShoes == "shoes_comet"; if (o != null) nearThem = Mathf.Min(nearThem, Vector3.Distance(b.transform.position, o.transform.position)); }
                    if (shoes) { yield return new WaitForSeconds(1f); told = true; }
                }
            }
            Say(wild > 0 && flew && curled, $"saw the wild ones the host's game runs: up to {wild} at once, a pigeon flying off, a hedgehog curled up");
            Say(most >= 3 && hats && aloft && shoes && nearThem < 3f, $"saw their pets: {most} ({names}), within {nearThem:0.0} m of them, with small helicopter hats, in the air with them, then in small flying shoes");
            Say(hid >= 0 && again, $"one of theirs that waits in another world was not shown here meanwhile ({(hid >= 0 ? pets.OthersName(0, hid) : "NONE WAS HIDDEN")}), and was again when they were back ({(again ? "yes" : "NO")})");
            Debug.Log(_bad == 0 ? "[AnimalTest] guest done: 0 wrong" : $"[AnimalTest] guest done: {_bad} wrong");
        }
    }
}
