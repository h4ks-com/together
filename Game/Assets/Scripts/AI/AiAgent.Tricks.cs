using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Animals;
using Together.Build;
using Together.Cooking;
using Together.Games;
using Together.Net;
using Together.Player;
using Together.Tricks;
using Together.World;
using UnityEngine;

namespace Together.AI
{
    /// <summary>
    /// What a companion can do that a person does with keys and a mouse: bounce on a pogo stick, ride a unicycle, stand
    /// on her hands, fish, feed and stroke animals, and listen to the radio on her phone. Nothing is faked for her: the
    /// balance is the same balance (Player/FirstPersonController.Toys.cs gives her a sense of it in place of a mouse, good
    /// but not perfect), the pogo's timing is a press that is sometimes late, the fish has to be hooked in its moment and
    /// eased off while it runs, and a wild animal has to come to trust her as it would anyone.
    /// </summary>
    public partial class AiAgent
    {
        static IEnumerable<JObject> TrickTools() => new[]
        {
            Fn("get_on_toy", "Get on a pogo stick or a unicycle that stands about. It is real balancing and timing: now and then you come off. While you are on it, walk_to and follow take you there on it (the pogo stick hops along, the unicycle pedals). Asked again while you are on the pogo stick, it changes how high you bounce. get_off gets off.", ("thing", "'pogo stick' or 'unicycle'; empty for the nearest of either"), ("height", "pogo stick only: how high to bounce, 1 (a little hop) to 7 (four meters: only out of doors)")),
            Fn("handstand", "Stand on your hands and keep your balance for a while (real balancing: you may fall over). When someone else is up on their hands at the same time it is a contest, and whoever stays up longest wins.", ("seconds", "how long to stay up if you can, 3 to 120"), ("walk", "how many meters to walk on your hands (harder), or empty to stay where you are")),
            Fn("fish", "Go fishing at water within a cast of where you stand (a pond, a canal, the sea, a pool or tank with fish in it): you take a fishing rod if you hold none, cast, wait for a bite, hook it and reel it in. It takes a minute or two. What you catch lies at your feet: pick_up, then cook it, or put it in a fish tank or a pond to keep it alive."),
            Fn("feed_animal", "Offer a wild animal the food you are holding (pick_up something it likes first: how_to 'wild animals' says what each one eats). One that doesn't know you yet: you put the food down near it and step back, and it comes to eat. One that knows you well eats from your hand. Fed often enough over some days, it becomes your own pet and follows you everywhere.", ("animal", "which kind (fox, pigeon, hedgehog...), or empty for the nearest")),
            Fn("stroke_animal", "Stroke an animal: a pet (yours or someone else's), or a wild one that already trusts you.", ("animal", "the pet's name, or the kind of animal")),
            Fn("gather", "Pick something that grows or lies out in the land beyond the city: berries, nuts, mushrooms, fruit, herbs, flowers, shells, stones, feathers. You walk to the nearest one and take it in your hand. It grows back in a day or a few.", ("what", "what you would like ('blackberries', 'mushrooms', 'a shell'), or empty for whatever is nearest")),
            Fn("leave_at_shrine", "Leave the thing you are holding at a wayside shrine of the Makers, out in the land beyond the city. You walk to the nearest one that likes it. If the Maker does, you carry that Maker's gift for an hour. Hoar likes wool; the Lamp glass or a lamp; Rain fruit or a song; the Kiln bread or a pot; Tide a shell or a caught fish; the Root acorns or honey; the Deep a stopped watch or a candle; the Wanderer one odd sock.", ("maker", "whose shrine (hoar, lamp, rain, kiln, tide, root, deep, wanderer), or empty for the nearest that likes what you hold"), ("song", "only at Rain's shrine, with empty hands: the words of a short song of your own to sing there")),
            Fn("name_pet", "Give one of your own pets a new name.", ("pet", "the name it has now"), ("name", "its new name")),
            Fn("pocket_radio", "The radio on your own phone, in your ears only: nobody else hears it, and while it is on you don't hear the radios in the rooms.", ("station", "a station name from the list, or 'off'")),
        };
        static readonly HashSet<string> TrickToolNames = new HashSet<string> { "get_on_toy", "handstand", "fish", "feed_animal", "stroke_animal", "name_pet", "pocket_radio", "gather", "leave_at_shrine" };

        /// <summary>How far a wild animal has come to trust her, by kind, from what she has been told (per cent).</summary>
        readonly Dictionary<string, int> _animalTrust = new Dictionary<string, int>();
        int _toldSeen;

        /// <summary>To the nearest ripe one, and it is picked by her own hand.</summary>
        async Task<string> DoGather(string what)
        {
            var me = _me.transform.position; var hands = Hands.Instance; if (hands == null) return "your hands aren't working"; if (hands.Held != null) return "you are holding " + hands.HeldLabel + ": put_down or put it in your inventory first";
            if (World.Gather.One == null) return "nothing grows wild here"; what = (what ?? "").ToLowerInvariant().Trim(); foreach (var w in new[] { "some ", "a ", "an ", "the ", "wild " }) if (what.StartsWith(w)) what = what.Substring(w.Length); bool any = what == "" || what == "anything" || what == "something" || what == "food";
            var sort = any ? null : World.Wild.Called(what); if (!any && sort == null) return $"nothing called \"{what}\" grows or lies out in the land"; string near = World.Gather.About(me);
            for (int tries = 0; tries < 3; tries++)
            {
                var got = World.Gather.Nearest(_me.transform.position, sort, any ? 60f : 160f); if (!(got is World.Wild.Spot s)) return any ? "there is nothing to pick within a minute's walk of you: it grows out in the land, beyond the city" : $"there are no {sort.name} to pick within 160 meters of you{(near != null ? "; near you there are " + near : "")}";
                var t = new Target { name = s.Sort.name, kind = "place", point = s.at }; string walked = await WalkTo(t, 0.8f); if (!walked.StartsWith("you are")) { if (tries == 2 || walked.Contains("stopped")) return walked; continue; }
                if (!World.Gather.Ripe(s)) continue; _lookPoint = s.at; await Task.Delay(350); if (this == null) return ""; var p = World.Gather.Pick(s, true); if (p == null) continue; Physics.SyncTransforms();
                var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously); StartCoroutine(hands.AiGrab(p, ok => done.TrySetResult(ok)));
                return await done.Task ? $"you picked {s.Sort.name} and are holding them. gather again for more (put these in your inventory first)" : $"you picked {s.Sort.name}: they lie at your feet (pick_up)";
            }
            return "somebody else had it first each time";
        }

        /// <summary>To a shrine, and what she holds is left there (or, at Rain's, a song is sung).</summary>
        async Task<string> DoShrine(string whose, string song)
        {
            if (World.Shrines.All.Count == 0) return "there are no shrines here"; var hands = Hands.Instance; var m = World.Makers.Called(whose); if (!string.IsNullOrWhiteSpace(whose) && m == null) return $"there is no Maker called \"{whose}\""; bool sings = !string.IsNullOrWhiteSpace(song); if (sings) m = World.Makers.Rain;
            var held = hands != null ? hands.Held : null; if (!sings && held == null) return "your hands are empty: pick up or gather what the Maker likes first" + (m != null ? $" ({m.name} likes {m.likes})" : ""); if (!sings && m != null && !m.takes(held.catalogueId ?? "")) return $"{m.name} wouldn't want {hands.HeldLabel}: {m.name} likes {m.likes}";
            var me = _me.transform.position; World.Shrines.Shrine s = null; float far = 900f; foreach (var q in World.Shrines.All) { if (m != null ? q.maker != m : !q.maker.takes(held.catalogueId ?? "")) continue; float d = Vector3.Distance(q.Foot, me); if (d < far) { far = d; s = q; } } if (s == null) return m != null ? $"no shrine of {m.name} is within fifteen minutes' walk of here" : $"no Maker with a shrine near here likes {hands.HeldLabel}";
            var front = s.seat ? s.Foot : s.at + Quaternion.Euler(0, s.yaw, 0) * Vector3.forward * 1.3f; string walked = await WalkTo(new Target { name = s.name, kind = "place", point = front }, 0.9f); if (this == null) return ""; if (!walked.StartsWith("you are")) return walked; _lookPoint = (s.seat ? s.Foot + Quaternion.Euler(0, s.yaw, 0) * Vector3.back * 1.5f : s.at) + Vector3.up; await Task.Delay(600); if (this == null) return "";
            if (sings) { NetGame.Instance.SpeakAloud("♪ " + song.Trim().Trim('♪').Trim() + " ♪", 2); World.Shrines.Sing(); return World.Gifts.Mine(World.Makers.Rain) ? $"you sang at {s.name}, and carry Rain's gift now: {World.Makers.Rain.does}" : $"you sang at {s.name}"; }
            string said = World.Shrines.Leave(s, out _); return said;
        }

        async Task<string> DoTricks(string name, JObject a)
        {
            string Arg(string k) => ((string)a[k] ?? "").Trim();
            switch (name)
            {
                case "get_on_toy": return await GetOnToy(Arg("thing").ToLowerInvariant(), Arg("height"));
                case "handstand": return await DoHandstand(Arg("seconds"), Arg("walk"));
                case "fish": return await DoFish();
                case "gather": return await DoGather(Arg("what"));
                case "leave_at_shrine": return await DoShrine(Arg("maker"), Arg("song"));
                case "feed_animal": return await DoFeed(Arg("animal").ToLowerInvariant());
                case "stroke_animal": return await DoStroke(Arg("animal").ToLowerInvariant());
                case "name_pet":
                {
                    var pets = Pets.Mine; string was = Arg("pet").ToLowerInvariant(), now = Arg("name");
                    if (pets.Count == 0) return "you have no pet of your own";
                    if (now == "") return "what should it be called?";
                    int i = pets.FindIndex(p => p.name.ToLowerInvariant() == was); if (i < 0) i = pets.FindIndex(p => was != "" && (p.name.ToLowerInvariant().Contains(was) || was.Contains(p.species.Replace('_', ' '))));
                    if (i < 0 && pets.Count == 1) i = 0;
                    if (i < 0) return "you have no pet called that; yours are " + string.Join(", ", pets.Select(p => p.name));
                    string old = pets[i].name; Pets.One.Rename(i, now);
                    return $"{old} is called {pets[i].name} now";
                }
                case "pocket_radio":
                {
                    string want = Arg("station").ToLowerInvariant(); var list = _net.PocketStations();
                    if (want == "off" || want == "stop" || want == "nothing") { Together.Media.PocketRadio.Tune(null, null); return "your own radio is off"; }
                    if (list.Count == 0) return "there are no stations to tune to (the host keeps the list)";
                    var st = list.FirstOrDefault(s => (s.name ?? "").ToLowerInvariant() == want) ?? list.FirstOrDefault(s => want != "" && ((s.name ?? "").ToLowerInvariant().Contains(want) || want.Contains((s.name ?? "~").ToLowerInvariant())));
                    if (st == null && want == "") st = list[0];
                    if (st == null) return $"there is no station called \"{Arg("station")}\"; there are: {string.Join(", ", list.Select(s => s.name))}";
                    Together.Media.PocketRadio.Tune(st.name, st.url);
                    return $"your own radio is on {st.name}, in your ears only: nobody else hears it. pocket_radio 'off' switches it off";
                }
            }
            return "there is no such action";
        }

        // ------------------------------------------------------------------ pogo stick, unicycle

        static int PogoWanted(string height, bool outside)
        {
            int n = 0; foreach (char c in height) if (char.IsDigit(c)) { n = c - '0'; break; }
            if (n == 0) n = height.Contains("high") ? 5 : height.Contains("low") || height.Contains("little") ? 1 : outside ? 3 : 2;
            return Mathf.Clamp(n, 1, outside ? 7 : 3) - 1;      // (indoors the ceiling is in the way)
        }

        async Task<string> GetOnToy(string want, string height)
        {
            bool outside = Ride.Outside(_me.transform.position);
            if (_me.OnToy != null && (want == "" || _me.OnToy.kind.name.Contains(want) || want.Contains(_me.OnToy.kind.name) || want.Contains("pogo") && _me.OnPogo || want.Contains("uni") && _me.OnUni))
            {
                if (!_me.OnPogo) return "you are on the unicycle already: walk_to somewhere, or follow someone, and you pedal there";
                _me.aiPogo = PogoWanted(height, outside);
                return $"you are on the pogo stick, now trying for bounce {_me.aiPogo + 1} of 7 (about {Together.Player.FirstPersonController.PogoHeights[_me.aiPogo]:0.0} m)";
            }
            if (_me.OnRide || _me.Aboard != null) return "get off what you are riding first";
            if (_me.Swimming) return "not in the water";
            if (_me.Handstanding) return "you are on your hands: come down first";
            if (_me.OnToy != null) { _me.ToyOff(); await Wait(0.4f); }
            var hands = Hands.Instance; if (hands != null && hands.Held != null) return $"you are holding {hands.HeldLabel}: put it down first";
            bool Fits(Toy x) => want == "" || x.kind.name.Contains(want) || want.Contains(x.kind.name) || want.Contains("pogo") && x.kind.pogo || want.Contains("uni") && x.kind.uni;
            var me = _me.transform.position;
            var toy = Toy.All.Where(x => x != null && x.kind != null && x.placed != null && !x.Taken && !_net.HeldByOther(x.placed.key) && Fits(x) && !InShutRoom(x.transform.position)).OrderBy(x => (x.transform.position - me).sqrMagnitude).FirstOrDefault();
            if (toy == null) return want.Contains("pogo") ? "there is no pogo stick about that nobody is on (the home store on the phone sells them)" : want.Contains("uni") ? "there is no unicycle about that nobody is on (the home store on the phone sells them)" : "there is no pogo stick or unicycle about that nobody is on (the home store on the phone sells them)";
            var tg = new Target { name = "the " + toy.kind.name, kind = "thing", transform = toy.transform, point = toy.transform.position, placed = toy.placed, col = toy.GetComponentInChildren<Collider>() };
            if (Vector3.Distance(Flat(tg.point), Flat(me)) > 1.5f) { var went = await WalkTo(tg, 1.1f); if (!went.StartsWith("you are")) return went; }
            if (toy.Taken) return $"someone got on the {toy.kind.name} before you";
            if (_me.Seated) _me.StandUp();
            for (float t = 0; t < 3f && _me.Airborne; t += 0.1f) await Task.Delay(100);
            _me.aiPogo = toy.kind.pogo ? PogoWanted(height, Ride.Outside(_me.transform.position)) : -1;
            _me.ToyOn(toy);
            if (_me.OnToy != toy) return $"you couldn't get on the {toy.kind.name}";
            _yaw = _me.Yaw;
            return toy.kind.pogo
                ? $"you are on the pogo stick, bouncing, and trying for bounce {_me.aiPogo + 1} of 7 (about {Together.Player.FirstPersonController.PogoHeights[_me.aiPogo]:0.0} m): it takes a few landings to get there. walk_to and follow hop you along. get_on_toy with another height changes it; get_off gets off"
                : "you are up on the unicycle, keeping your balance: walk_to somewhere, or follow someone, and you pedal there (not fast; you may come off). get_off gets off";
        }

        /// <summary>Off a toy, or down from her hands: part of get_off. Null: she was on neither.</summary>
        async Task<string> OffToy()
        {
            if (_me.Handstanding) { if (_me.HandUp) _me.HandstandKey(); for (float t = 0; t < 2f && _me.Handstanding; t += 0.1f) await Task.Delay(100); return "you are back on your feet"; }
            if (_me.OnToy == null) return null;
            string was = _me.OnToy.kind.name; string how = _me.OnPogo ? $" (your best bounce was {_me.PogoBest:0.0} m, over {_me.PogoBounces} bounces)" : $" (you were up for {_me.UniTime:0} s and went {_me.UniFar:0} m)";
            for (float t = 0; t < 4f && _me.Airborne; t += 0.1f) await Task.Delay(100);      // (a pogo stick: down first)
            _me.ToyOff(); _me.aiPogo = -1; _yaw = _me.Yaw;
            return $"you got off the {was}; it stands beside you{how}";
        }

        // ------------------------------------------------------------------ on her hands

        async Task<string> DoHandstand(string seconds, string walk)
        {
            if (_me.Handstanding) return "you are on your hands already: get_off brings your feet down";
            if (_me.OnRide || _me.OnToy != null || _me.Aboard != null) return "get off what you are on first";
            if (_me.Swimming || _me.Winging || _me.Soaring) return "not here: on the ground, on your feet";
            var hands = Hands.Instance; if (hands != null && hands.Held != null) return $"not with {hands.HeldLabel} in your hand: put it down first";
            float.TryParse(seconds, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float want); want = Mathf.Clamp(want <= 0 ? 12f : want, 3f, 120f);
            float.TryParse(walk, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float far); far = Mathf.Clamp(far, 0f, 20f);
            _walk?.TrySetResult("you stopped to do something else"); _walk = null; _corners = null; _me.aiMove = Vector3.zero;
            if (_me.Seated) _me.StandUp();
            for (float t = 0; t < 3f && (_me.Airborne || _me.Down || _me.GettingUp); t += 0.1f) await Task.Delay(100);
            _me.HandstandKey();
            if (!_me.Handstanding) return "you couldn't get up on your hands here";
            for (float t = 0; t < 2f && _me.Handstanding && !_me.HandUp; t += 0.05f) await Task.Delay(50);
            while (_me.HandUp && _me.HandTime < want)
            {
                _me.aiMove = far > 0 && _me.HandWalked < far ? new Vector3(0, 0, 1f) : Vector3.zero;
                await Task.Delay(50);
            }
            _me.aiMove = Vector3.zero;
            if (_me.HandUp) _me.HandstandKey();
            for (float t = 0; t < 3f && _me.Handstanding; t += 0.1f) await Task.Delay(100);
            await Wait(0.6f);
            string how = _me.LastHand.Replace("on my feet", "on your feet").Replace("on my hands", "on your hands").Replace("from under me", "from under you");
            string board = HandstandBoard.Last.StartsWith("Handstand contest") ? " " + HandstandBoard.Last.Replace("you ", _net.playerName + " ").Replace("You win", _net.playerName + " wins") : "";
            return $"you {how}.{board}";
        }

        // ------------------------------------------------------------------ fishing

        /// <summary>Water deep enough to fish, within a cast of her: the nearest she has a clear throw to.</summary>
        bool FishSpot(out Vector3 at)
        {
            at = default; var me = _me.transform.position; var eye = me + Vector3.up * 1.4f;
            foreach (float r in new[] { 3f, 4.5f, 6f, 8f, 10f, 13f, 16f, 19f, 22f })
                for (int i = 0; i < 24; i++)
                {
                    var q = me + Quaternion.Euler(0, i * 15f, 0) * Vector3.forward * r;
                    if (!Water.Over(q, out float s, out float bed) || s - bed < 0.3f || s > me.y + 1.2f) continue;
                    var spot = new Vector3(q.x, s, q.z);
                    if (Physics.Linecast(eye, spot + Vector3.up * 0.25f, out var hit, ~0, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(_me.transform)) continue;
                    at = spot; return true;
                }
            return false;
        }

        async Task<string> DoFish()
        {
            if (_me.Swimming) return "not while you are swimming: get_out_of_water first";
            if (_me.OnRide || _me.OnToy != null || _me.Winging || _me.Soaring || _me.Handstanding) return "on your feet first (get_off)";
            var got = await TakeTool(x => x.rod, "a fishing rod");
            if (got != null) return got.Contains("no a fishing rod") || got.StartsWith("there's no") ? "there is no fishing rod free (the home store on the phone sells them)" : got;
            if (!FishSpot(out var at)) return "you have a fishing rod, but there is no water within a cast of where you stand: walk_to a pond, the canal, the sea or a pool first, then fish";
            _walk?.TrySetResult("you stopped to do something else"); _walk = null; _corners = null; _me.aiMove = Vector3.zero;
            _lookAt = null; _lookPoint = at;
            Fishing.Ensure(); var f = Fishing.One; Fishing.AiFire = false;
            await Wait(0.8f);
            if (f.State != Fishing.None) { f.End(null); await Wait(0.3f); }
            if (!f.TestCast(at)) return "you couldn't cast the line";
            int had = f.Caught; float began = Time.time, biteSeen = -1, changed = Time.time, dry = -1; bool running = false, hookedOne = false; string fish = null;
            while (Time.time - began < 150f && f.State != Fishing.None)
            {
                await Task.Delay(40);
                if (Holder.Current == null || !Holder.Current.rod) break;
                switch (f.State)
                {
                    case Fishing.Wait:
                        Fishing.AiFire = false; biteSeen = -1;
                        if (f.NoFish) { if (dry < 0) dry = Time.time; if (Time.time - dry > 5f) { f.End(null); Fishing.AiFire = false; return "you fished a while, but nothing lives in this water: try a pond, the canal or the sea"; } }
                        break;
                    case Fishing.Bite:
                        if (biteSeen < 0) biteSeen = Time.time + Random.Range(0.22f, 0.5f);      // (she sees the float go under, then strikes)
                        Fishing.AiFire = Time.time >= biteSeen;
                        break;
                    case Fishing.Fight:
                        if (!hookedOne) { hookedOne = true; fish = f.Hooked != null ? f.Hooked.A : "a fish"; Fishing.AiFire = false; changed = Time.time; running = f.Running; }
                        if (f.Running != running) { running = f.Running; changed = Time.time; }
                        // reel while it is tired, ease off while it runs (a moment after it turns), and never past what the line takes
                        if (Time.time - changed > 0.22f) Fishing.AiFire = !running && f.Tension < 0.85f;
                        else if (f.Tension > 0.9f) Fishing.AiFire = false;
                        break;
                    default: Fishing.AiFire = false; break;
                }
            }
            Fishing.AiFire = false;
            if (f.State != Fishing.None) { f.End(null); return hookedOne ? $"you had {fish} on the line a long time and let it go in the end" : "you fished for a good while and nothing bit: try again, or somewhere else"; }
            if (f.Caught > had)
            {
                string key = f.LastKey; var p = key != null && Placed.All.TryGetValue(key, out var pl) ? pl : null;
                return $"you {f.LastLine}! It lies at your feet{(p != null && !string.IsNullOrEmpty(p.label) ? " (\"" + p.label + "\")" : "")}: pick_up to carry it, then cook it, or put it in a fish tank or a pond to keep it alive. fish again for another";
            }
            string line = f.LastLine ?? "";
            return hookedOne ? $"you hooked {fish}, but lost it: {line.Replace("your", "the")}" : line.Length > 0 && Time.time - began < 149f ? "no catch: " + char.ToLowerInvariant(line[0]) + line.Substring(1) : "nothing bit";
        }

        // ------------------------------------------------------------------ animals

        static bool KindFits(Creature c, string want) => want == "" || want == "animal" || c.species.name.Contains(want) || want.Contains(c.species.name) || want.Contains(c.species.plural) || c.species.id.Contains(want.Replace(' ', '_')) || want.Contains("dog") && c.species.dog || want.Contains("bird") && c.species.bird;

        /// <summary>What the animals' keeper has told her since she last looked (it ate, it knows her, it is hers now).</summary>
        string AnimalNews(Species about = null)
        {
            if (Wildlife.ToldCount == _toldSeen) return null;
            _toldSeen = Wildlife.ToldCount; string line = Wildlife.ToldLine;
            var m = System.Text.RegularExpressions.Regex.Match(line, @"(\d+)%");
            foreach (var sp in Species.All) if (line.Contains("The " + sp.name) || about == sp) { if (m.Success) _animalTrust[sp.id] = int.Parse(m.Groups[1].Value); else if (line.Contains("your pet now")) _animalTrust.Remove(sp.id); break; }
            return line;
        }
        /// <summary>Every frame: anything she is told about an animal while she is doing something else reaches her as something that happened.</summary>
        void TrickTick()
        {
            if (_feeding || Wildlife.ToldCount == _toldSeen) return;
            var line = AnimalNews(); if (!string.IsNullOrEmpty(line)) Observe(line, 2);
        }
        bool _feeding;

        async Task<string> DoFeed(string want)
        {
            var hands = Hands.Instance; var held = hands != null ? hands.Held : null; var ing = held != null ? Food.Get(held.catalogueId) : null;
            var me = _me.transform.position;
            var wild = Creature.All.Where(c => c != null && c.gameObject.activeInHierarchy && c.species != null && c.petName == null && c.use != null && Vector3.Distance(c.transform.position, me) < 45f && KindFits(c, want)).ToList();
            if (wild.Count == 0) return want == "" ? "there is no wild animal near you (they live out of doors: on the street, in the yards, on the island)" : $"there is no wild {want} near you";
            if (ing == null) return $"you are holding no food: pick_up something it likes first ({string.Join("; ", wild.Select(c => c.species).Distinct().Select(s => $"a {s.name} eats {s.Eats}"))})";
            var one = wild.OrderBy(c => c.species.Likes(ing) ? 0 : 1).ThenBy(c => (c.transform.position - me).sqrMagnitude).First(); var sp = one.species;
            if (!sp.Likes(ing)) return $"a {sp.name} doesn't eat {ing.name}: it eats {sp.Eats}";
            if (_me.OnRide || _me.OnToy != null || _me.Winging || _me.Soaring || _me.Handstanding) return "on your feet first (get_off)";
            _feeding = true;
            try
            {
                AnimalNews();      // (anything older is read and done with)
                int told = Wildlife.ToldCount; string key = held.key; int known = _animalTrust.TryGetValue(sp.id, out int pc) ? pc : 0;
                async Task<string> News(float most) { for (float t = 0; t < most; t += 0.1f) { if (Wildlife.ToldCount != told) return AnimalNews(sp); await Task.Delay(100); } return null; }

                // one that knows her well: from the hand
                if (known >= Mathf.RoundToInt(Wildlife.HandTrust * 100))
                {
                    var near = new Target { name = "the " + sp.name, kind = "thing", transform = one.transform, point = one.transform.position };
                    if (Vector3.Distance(Flat(one.transform.position), Flat(me)) > 2.5f) { var went = await WalkTo(near, 2f); if (!went.StartsWith("you are")) return went; }
                    if (one == null) return $"the {sp.name} has gone";
                    _lookAt = one.transform; await Wait(0.5f);
                    if (Vector3.Distance(one.transform.position, _me.transform.position) < 5.5f)
                    {
                        one.use(_me); string line = await News(2.5f);
                        if (line != null && !line.Contains("isn't sure enough")) return line;
                        told = Wildlife.ToldCount;
                    }
                }

                // one that doesn't: the food on the ground a little way from it, and she steps well back
                float keep = Mathf.Max(3f, sp.shy * Mathf.Clamp01(1f - known / 70f) + 2f);
                var from = one.transform.position; var mine = _me.transform.position;
                if (Vector3.Distance(Flat(from), Flat(mine)) > keep + 1.5f)
                {
                    var tg = new Target { name = "the " + sp.name, kind = "thing", point = from };
                    var went = await WalkTo(tg, keep);
                    if (!went.StartsWith("you are")) return went;
                }
                if (hands.Held == null || hands.Held.key != key) return "the food is no longer in your hand";
                if (!Ride.Outside(_me.transform.position)) return $"the {sp.name} won't come indoors for it: put the food down out of doors, near where it is";
                var laid = _me.transform.position;
                await Do("put_down", new JObject());
                await Wait(1.6f);      // (long enough for the animals' keeper to see who left it)
                if (one == null) return $"you put the {ing.name} down, but the {sp.name} has gone";
                var away = Flat(laid - one.transform.position); away = away.sqrMagnitude > 0.01f ? away.normalized : -(Quaternion.Euler(0, _yaw, 0) * Vector3.forward);
                float back = Mathf.Max(3.5f, sp.shy * 0.8f + 1f); string stepped = null;
                foreach (float turn in new[] { 0f, 35f, -35f, 70f, -70f, 110f, -110f })
                {
                    var to = laid + Quaternion.Euler(0, turn, 0) * away * back;
                    if (!Physics.Raycast(to + Vector3.up * 2f, Vector3.down, out var floor, 5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    stepped = await WalkTo(new Target { name = "a few steps back", kind = "thing", point = floor.point }, 0.6f);
                    if (stepped.StartsWith("you are")) break;
                }
                _lookAt = one != null ? one.transform : null; _lookPoint = laid;
                string news = await News(50f);
                if (news != null) return news;
                bool there = Placed.All.TryGetValue(key, out var still) && still != null && still.gameObject.activeInHierarchy;
                return there ? $"you put the {ing.name} down for the {sp.name} and stepped back, but it hasn't come for it yet: it won't while anyone it doesn't trust is near the food. Leave it there and move further off; it may come when you have gone"
                    : $"the {ing.name} has gone: the {sp.name} must have eaten it";
            }
            finally { _feeding = false; }
        }

        async Task<string> DoStroke(string want)
        {
            var me = _me.transform.position;
            var all = Creature.All.Where(c => c != null && c.gameObject.activeInHierarchy && c.species != null && c.use != null && Vector3.Distance(c.transform.position, me) < 45f).ToList();
            var one = all.Where(c => c.petName != null && want != "" && (c.petName().ToLowerInvariant() == want || want.Contains(c.petName().ToLowerInvariant()))).OrderBy(c => (c.transform.position - me).sqrMagnitude).FirstOrDefault()
                ?? all.Where(c => KindFits(c, want)).OrderBy(c => c.petName != null ? 0 : 1).ThenBy(c => (c.transform.position - me).sqrMagnitude).FirstOrDefault();
            if (one == null) return want == "" ? "there is no animal near you" : $"there is no animal called or like \"{want}\" near you";
            var sp = one.species; string called = one.petName != null ? one.petName() : "the " + sp.name;
            if (_me.OnRide || _me.OnToy != null || _me.Winging || _me.Soaring || _me.Handstanding) return "on your feet first (get_off)";
            _feeding = true;
            try
            {
                AnimalNews(); int told = Wildlife.ToldCount, loved = one.Loved;
                if (Vector3.Distance(Flat(one.transform.position), Flat(me)) > 1.8f)
                {
                    var went = await WalkTo(new Target { name = called, kind = "thing", transform = one.transform, point = one.transform.position }, 1.4f);
                    if (!went.StartsWith("you are")) return went;
                }
                if (one == null) return $"{called} has gone";
                if (Vector3.Distance(one.transform.position, _me.transform.position) > 5.5f) return $"{called} moved off before you got near: it doesn't know you well enough yet. Feed it first (feed_animal)";
                _lookAt = one.transform; await Wait(0.4f);
                one.use(_me);
                for (float t = 0; t < 2.5f && Wildlife.ToldCount == told && one != null && one.Loved == loved; t += 0.1f) await Task.Delay(100);
                if (Wildlife.ToldCount != told) return AnimalNews(sp);
                if (one != null && one.Loved > loved) return one.petName != null ? $"you stroked {called}, {(one.owner != null && one.owner() == _net.playerName ? "your own" : one.owner?.Invoke() + "'s")} {sp.name}: it loves it (little hearts rise from it)" : $"you stroked the {sp.name}: little hearts rise from it";
                return $"you reached out to {called}, but it took no notice";
            }
            finally { _feeding = false; }
        }

        // ------------------------------------------------------------------ what she knows of all this

        /// <summary>For her own picture of herself: on a toy, on her hands, a rod in her hand, her radio, her pets.</summary>
        string TrickWords()
        {
            var sb = new System.Text.StringBuilder();
            if (_me.OnPogo) sb.Append($" You are bouncing on the pogo stick (bounce {_me.PogoLevel + 1} of 7, about {Together.Player.FirstPersonController.PogoHeights[_me.PogoLevel]:0.0} m high): walk_to and follow hop you along; get_off gets off.");
            else if (_me.OnUni) sb.Append($" You are up on the unicycle, keeping your balance ({_me.UniTime:0} s so far): walk_to and follow pedal you along; get_off gets off.");
            if (_me.HandUp) sb.Append($" You are standing on your hands ({_me.HandTime:0} s so far).");
            if (Holder.Current != null && Holder.Current.rod) sb.Append(" You are holding a fishing rod: fish casts it at water near you; put_back or put_down when you have done.");
            if (Together.Media.PocketRadio.On) sb.Append($" Your own radio is on in your ears ({Together.Media.PocketRadio.Station}): only you hear it.");
            var pets = Pets.Mine;
            if (pets.Count > 0) sb.Append(" Your own pets, who follow you everywhere: " + string.Join(", ", pets.Select(p => $"{p.name} the {(Species.Get(p.species)?.name ?? p.species)}")) + ".");
            return sb.ToString();
        }

        /// <summary>What someone else is up to on a toy, on their hands or with a rod, in words; null if none of that.</summary>
        static string TrickWords(RemotePlayer rp)
        {
            if (rp == null) return null;
            if (rp.trick == Toy.Handstand) return "standing on their hands";
            var toy = rp.trick != 0 ? Toy.ByKey(rp.trickKey) : null;
            if (toy != null && toy.kind != null) return toy.kind.pogo ? "bouncing on a pogo stick" : "riding a unicycle";
            byte fishing = Fishing.One != null ? Fishing.One.OthersState(rp.id) : Fishing.None;
            return fishing == Fishing.None ? null : fishing == Fishing.Fight ? "fishing, with a fish on the line" : fishing == Fishing.Bite ? "fishing, with a bite" : "fishing";
        }

        string TrickIdea(List<Target> people)
        {
            if (_me.OnToy != null || _me.Handstanding) return null;
            foreach (var p in people)
            {
                var rp = p.transform != null ? p.transform.GetComponent<RemotePlayer>() : null; if (rp == null || p.dist > 15f) continue;
                if (rp.trick == Toy.Handstand) return $"{p.name} is standing on their hands: you could join in (handstand) and see who stays up longest";
                if (rp.trick != 0 && Toy.All.Any(t => t != null && t.kind != null && !t.Taken)) return $"{p.name} is on a {(Toy.ByKey(rp.trickKey)?.kind?.name ?? "toy")}: there is another one free you could get on (get_on_toy)";
            }
            return null;
        }
    }
}
