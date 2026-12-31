using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.Player;
using Together.Town;
using Together.World;
using UnityEngine;
using UnityEngine.AI;

namespace Together.Animals
{
    /// <summary>
    /// Pets sent out to find somebody. The wish, 2026-12-24: "can you make it so that I can use my animals to send them
    /// out to go find someone in particular and set a waypoint to the target when found, if found. if I send my crows out
    /// to find someone, the crows should stalk the target and keep the waypoint updated."
    /// Her answers: sent from the Pets app (tick pets, Find someone, pick the person); it is a REAL search (they travel at
    /// their own speed, the person is found only when one of them can see them, and it can fail); people whose names are
    /// hidden (a paint fight, the fox ring) CAN be found: that is what she wants them for, and it is why the waypoint here
    /// asks no name rule; every pet sent then stays with the person (birds on high things round them, the others a few
    /// steps off on foot) and keeps the waypoint where they are; out of their sight it stays at the last place seen;
    /// the person is told ("Mila's crows are watching you"); Call back brings them home and takes the waypoint away.
    /// A locked door is a wall to them. Shut in with no way out, one says so, is simply with me meanwhile, and sets off
    /// by itself as soon as there is a way.
    /// </summary>
    public partial class Pets
    {
        public class Place { public Vector3 at; public bool seen, people; public Pet by; }
        public class Hunt
        {
            public int who; public string name, finder; public float began, seenTime = -999f, gone; public Vector3 seenAt, seenVel, seenFrom; public bool found, lostSaid, told;
            public Pet seer; public bool seerOut = true, hasFocus; public int pass;
            /// <summary>What they do when they have found them (AfterFollow, AfterStalk, AfterBack); whether the waypoint
            /// keeps up with the person or stays where they were found; whether they make all the noise they can round
            /// them (her answer: a switch; "while on they caw and bark around the person without stopping").</summary>
            public int after = AfterStalk; public bool keep = true, noise; public Vector3 foundAt;
            public UI.Waypoint mark; public readonly List<Place> places = new List<Place>(); public readonly Focus near = new Focus { strict = true };
            public readonly List<Pet> on = new List<Pet>(); public readonly List<List<Vector3>> exits = new List<List<Vector3>>();
            // shut in with no way out: who is to be told of (once, together), whose turn it is to look again, and when
            public readonly List<Pet> shutNew = new List<Pet>(), freedNew = new List<Pet>(); public float shutSayAt, freedSayAt, tryAt; public int tryNext;
            public bool SeenNow => Time.time - seenTime < 1.5f;
            /// <summary>Where they are, by what was last really seen of them: a moment on from the last sighting while
            /// sightings keep coming, the last place seen once they stop. (Never where they are unseen.)</summary>
            public Vector3 Where => Time.time - seenTime < 0.4f ? seenAt + seenVel * (Time.time - seenTime) : seenAt;
            public bool Fresh => Time.time - seenTime < 0.4f;
        }
        public class Scout
        {
            public int mode; public Place goal;
            // the leg it is on
            public bool begun, open = true, shut, reach, wallAhead, finding; public readonly List<(Vector3 to, bool floors)> stages = new List<(Vector3, bool)>(); public int stage, goalYard = -2, round; public float yardAt, restUntil; public List<Vector3> exit, path; public int at, fails; public Vector3 pathTo, was; public Task<List<Vector2>> job; public SeaLines.Trip trip; /// <summary>Only a part of a longer way (to a station).</summary>
            public bool inner;
            public float lookAt, skyAt, planAt, feelAt, heightAt, sweepAt, wasAt, held, stuck, cruise, homeAt, circle, directAt; public bool wall, direct; public string why = "";
            // doors: the one on its way that would not open, and the ones that are walls to it for now because they would not (until when)
            public Door block; public readonly List<(Door door, float until)> barred = new List<(Door, float)>();
            // shut in, with no way out from where it is: it is simply with me (waiting) until one of them, looking again
            // in turn (trying), has a way. shutTold: I have been told, or am about to be
            public bool waiting, trying, shutTold;
            // where it was waiting when it was sent (a bird that is in the thickness of something sets off from the side this is on)
            public Vector3? side;
            // an errand that is no search (Pets.Orders.cs): the spot it goes to, how long it may take, how often that spot
            // could not be got to; shut in, when it looks again and where a bird sits meanwhile
            public Vector3 spot; public bool hasSpot; public float limit, tryAt; public int tries; public Vector3? perch;
        }
        /// <summary>What a scout is doing: Searching (looking for somebody, or with them); Homing (coming to me); and
        /// GoingHome, ToWait (Pets.Orders.cs).</summary>
        public const int Searching = 0, Homing = 2;
        /// <summary>What they do once they have found them. Her answer of 2026-12-24: follow and stalk are "two
        /// different ways": Follow, "right beside them in plain view"; Stalk, "hanging back, up high, out of the
        /// way". ComeBack is my own addition: the waypoint marks where they were seen and the pets come back.</summary>
        public const int AfterFollow = 0, AfterStalk = 1, AfterBack = 2;
        public readonly List<Hunt> Hunts = new List<Hunt>();
        /// <summary>How long they look before they give up and come home (seconds).</summary>
        public static float FindLimit = 600f;
        /// <summary>For tests: how many ways over the floors have been worked out, and how many found none.</summary>
        public static int Ways, NoWays;
        /// <summary>For tests: say in the log how each one is getting on.</summary>
        public static bool Trace;
        /// <summary>For tests: is something that stops an animal between two points? (What it goes by itself.)</summary>
        public static bool WallBetween(Vector3 a, Vector3 b) => Wall(a, b);
        /// <summary>For tests: the first thing that stops an animal between two points (null: nothing).</summary>
        public static string WallNamed(Vector3 a, Vector3 b)
        {
            var d = b - a; float far = d.magnitude; if (far < 1e-3f) return null;
            int n = Physics.RaycastNonAlloc(a, d / far, _hits, far, ~0, QueryTriggerInteraction.Ignore); string best = null; float bd = float.MaxValue;
            for (int i = 0; i < n; i++) if (_hits[i].distance < bd && Stops(_hits[i].collider, false)) { bd = _hits[i].distance; var t = _hits[i].collider.transform; best = _hits[i].collider.name + (t.parent != null ? " of " + t.parent.name : "") + $" ({bd * 100f:0.0} cm along, its face turned {(Vector3.Dot(_hits[i].normal, Vector3.up) > 0.7f ? "up" : Vector3.Dot(_hits[i].normal, Vector3.up) < -0.7f ? "down" : "sideways")})"; }
            return best;
        }

        // ------------------------------------------------------------------ words

        static string Group(List<Pet> list)
        {
            if (list.Count == 0) return "Nobody";
            if (list.Count == 1) return list[0].name;
            if (list.Count == 2) return list[0].name + " and " + list[1].name;
            var kinds = list.Select(p => p.species).Distinct().ToList(); var sp = kinds.Count == 1 ? Species.Get(kinds[0]) : null;
            return "Your " + (sp != null ? sp.plural : "animals");
        }
        static string Whose(string owner, List<Pet> list)
        {
            var kinds = list.Select(p => p.species).Distinct().ToList(); var sp = kinds.Count == 1 ? Species.Get(kinds[0]) : null;
            if (list.Count == 1) return $"{owner}'s {(sp != null ? sp.name : "animal")} {list[0].name}";
            return $"{owner}'s {(sp != null ? sp.plural : "animals")}";
        }
        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
        static void PhoneChanged() { var hub = Together.Phone.PhoneHub.Instance; if (hub != null) hub.Changed(); }

        /// <summary>What this pet is doing, for the Pets app ("" when it is simply with me).</summary>
        public static string TaskOf(Pet p)
        {
            if (p.away) return p.home ? "At home, in your own world" : p.stayIn == "mine" ? "Waiting in your own world, where you left it" : "Waiting in " + (p.stayIn.StartsWith("room:") && p.stayIn.Length > 5 ? p.stayIn.Substring(5) + "'s" : "another") + " world, where you left it";
            var s = p.scout;
            if (s == null) return p.home ? "At home" : "";
            if (s.waiting || s.shutTold) return s.mode == Homing ? "Shut in: comes when a way opens" : "Shut in: goes when a way opens";
            if (s.mode == GoingHome) return "Going home";
            if (s.mode == ToWait) return "Coming to wait";
            if (s.mode == Homing || p.hunt == null) return "Coming back to you";
            var h = p.hunt;
            return !h.found ? "Out looking for " + h.name : h.SeenNow ? (h.after == AfterFollow ? "Following " : "Stalking ") + h.name : "Waiting where " + h.name + " was last seen";
        }
        /// <summary>Where a pet is, in a word, for the app's pick buttons: "with" me, at "home", told to "wait", "out"
        /// after somebody, on the "way" somewhere, or "away" in another world.</summary>
        public static string StateOf(Pet p)
        {
            if (p.away) return "away";
            var s = p.scout;
            if (s != null) return p.hunt != null && s.mode == Searching ? "out" : "way";
            return p.home ? "home" : p.stay ? "wait" : "with";
        }
        /// <summary>How a search is going, in a line.</summary>
        public static string Said(Hunt h)
        {
            if (!h.found) { int m = Mathf.FloorToInt((Time.time - h.began) / 60f); return m < 1 ? "Looking: just set off" : $"Looking: {m} min so far"; }
            string where = At(UI.Waypoints.Where(h.seenAt));
            if (h.SeenNow) return "In sight, " + where;
            int away = Mathf.FloorToInt((Time.time - h.seenTime) / 60f);
            return $"Out of sight{(away >= 1 ? $" for {away} min" : "")}; last seen {where}";
        }
        static string At(string where) => where == "home" ? "at home" : where == "the street" ? "on the street" : where == "a spot on the island" ? "out on the island" : where.StartsWith("near ") ? where : "at " + where;

        /// <summary>Everybody a pet could be sent to find: the other players and companions, and the people who live here.
        /// Somebody whose name is hidden is in it too (her answer: "that is exactly what I want them for").</summary>
        public static List<(int num, string name, string kind)> People()
        {
            var list = new List<(int, string, string)>(); var net = NetGame.Instance; if (net == null) return list;
            foreach (var o in net.Others)
            {
                if (o == null) continue; string n = net.NameOf(o.id); if (string.IsNullOrWhiteSpace(n)) continue;
                list.Add((o.id, n, Together.AI.AiSpawner.Brought(n) ? "Companion" : "Player"));
            }
            foreach (var n in Npc.All) if (n != null && n.who != null && !string.IsNullOrWhiteSpace(n.who.name)) list.Add((n.who.num, n.Name, "Lives around here"));
            return list;
        }

        // ------------------------------------------------------------------ sending, calling back

        /// <summary>These pets (their places in my list) go and look for this person. The answer is what the phone says.</summary>
        public string Find(IEnumerable<int> which, int who, int after = AfterStalk, bool keep = true, bool noise = false)
        {
            var net = NetGame.Instance; var me = Media.Radio.LocalPlayer(); if (net == null || me == null) return "The game isn't up yet.";
            if (who == net.MyId) return "That's you.";
            string name = net.NameOf((byte)who); if (string.IsNullOrWhiteSpace(name)) return "Nobody by that name is here.";
            // (one that is in another world can't be sent from here; one at home that has not been put there yet can)
            var asked = Picked(which); var cant = asked.Where(p => p.away).ToList(); var list = asked.Where(p => !p.away && (p.body != null || p.home)).ToList();
            if (list.Count == 0) return cant.Count > 0 ? Elsewhere(cant).Trim() : "Pick the pets to send first.";
            var h = Hunts.FirstOrDefault(x => x.who == who);
            foreach (var p in list) if (p.hunt != null && p.hunt != h) Drop(p);
            if (h == null) { h = new Hunt { who = who, name = name, began = Time.time }; MakePlaces(h, me.transform.position, float.MaxValue); Hunts.Add(h); }
            h.after = Mathf.Clamp(after, AfterFollow, AfterBack); h.keep = keep; h.noise = noise; Way(h);
            foreach (var p in list)
            {
                var side = p.stay ? p.stayAt : (Vector3?)null;
                Unbusy(p); p.stay = false; p.stayIn = ""; p.stayAt = Vector3.zero; p.home = false;
                p.scout = new Scout { was = p.pos, wasAt = Time.time, side = side }; p.hunt = h;
                if (p.bird != null) { p.bird.mode = Following; p.bird.lost = 0; }
            }
            Fill(h);
            // (found already, and they are only to say where: the newcomers too)
            if (h.found && h.after == AfterBack) { var back = h.on.ToList(); BackNow(h); Touch(); return $"{h.name} is found already: {Named(back)} {Is(back)} coming back.{Elsewhere(cant)}"; }
            Debug.Log($"[Pets] {string.Join(", ", list.Select(p => p.name))} sent to find {name} ({h.places.Count} places to look)");
            Touch();
            return (h.found ? $"{Named(list)} {(list.Count == 1 ? "goes" : "go")} to join the others with {name}." : $"{Named(list)} set{(list.Count == 1 ? "s" : "")} off to find {name}.") + Elsewhere(cant);
        }

        /// <summary>How the birds and the others keep to the one they have found, by what was asked of this search.</summary>
        static void Way(Hunt h)
        {
            var f = h.near; bool far = h.after != AfterFollow;
            f.reach = far ? 24f : 9f; f.least = far ? 7f : 0f; f.high = far ? 1.5f : 0f; f.leave = far ? 30f : 11f; f.outBy = far ? 9f : 0.7f; f.upBy = far ? 6.5f : 0.5f;
            f.spots.Clear();
        }

        /// <summary>A search under way is told something else to do when they are found, or about its waypoint or its
        /// noise (null: as it is). The answer is what the phone says.</summary>
        public string SetHunt(int who, int? after, bool? keep, bool? noise)
        {
            var h = Hunts.FirstOrDefault(x => x.who == who); if (h == null) return "They are not out after that person anymore.";
            Fill(h); string said = "";
            if (keep.HasValue && keep.Value != h.keep) { h.keep = keep.Value; said = h.keep ? $"The waypoint keeps up with {h.name}." : $"The waypoint stays where {h.name} was found."; }
            if (noise.HasValue && noise.Value != h.noise) { h.noise = noise.Value; said = h.noise ? $"{Named(h.on)} make{(h.on.Count == 1 ? "s" : "")} all the noise {(h.on.Count == 1 ? "it" : "they")} can around {h.name}." : $"{Named(h.on)} {Is(h.on)} quiet again."; }
            if (after.HasValue && Mathf.Clamp(after.Value, AfterFollow, AfterBack) != h.after)
            {
                h.after = Mathf.Clamp(after.Value, AfterFollow, AfterBack); Way(h);
                foreach (var p in h.on) if (p.scout != null && h.found) { p.scout.reach = false; Begin(p.scout); if (p.bird != null) { p.bird.mode = Following; p.bird.lost = 0; } }
                if (h.after == AfterBack && h.found) { string who2 = Named(h.on); bool one = h.on.Count == 1; BackNow(h); Touch(); return $"{who2} {(one ? "is" : "are")} coming back. The waypoint marks where {h.name} was last seen."; }
                said = h.after == AfterFollow ? $"{Named(h.on)} keep{(h.on.Count == 1 ? "s" : "")} right beside {h.name}, in plain view." : h.after == AfterStalk ? $"{Named(h.on)} hang{(h.on.Count == 1 ? "s" : "")} back from {h.name}, up high and out of the way." : $"{Named(h.on)} will come back as soon as {h.name} is found.";
            }
            PhoneChanged(); return said;
        }

        /// <summary>They have seen the person and were only to say where: the waypoint stays there, an ordinary one now,
        /// and they come back to me. The person is told they were seen.</summary>
        void BackNow(Hunt h)
        {
            Fill(h); string where = UI.Waypoints.Where(h.seenAt); bool one = h.on.Count == 1;
            if (h.mark != null) { UI.Waypoints.Remove(h.mark, null); h.mark = null; }
            UI.Waypoints.OnSpot(h.seenAt, h.name + " (seen here)", false);
            UI.Toasts.Tell("paw", $"{Named(h.on)} {(one ? "is" : "are")} coming back", $"{h.name} was seen {At(where)}. A waypoint marks the spot.", "pethunt", 7f);
            Debug.Log($"[Pets] {h.name} seen at {h.seenAt} ({where}): {string.Join(", ", h.on.Select(p => p.name))} come back");
            TellThem(h, false, true);
            End(h);
        }

        /// <summary>The pets watching or looking for this person come back to me (who &lt; 0: all of them, whoever they
        /// are after; which: only these of them, by their places in my list).</summary>
        public string CallBack(int who, IEnumerable<int> which = null)
        {
            if (which != null && who >= 0)
            {
                var h1 = Hunts.FirstOrDefault(h => h.who == who); if (h1 == null) return "None of them is out.";
                Fill(h1); var some = Picked(which).Where(p => p.hunt == h1).ToList(); if (some.Count == 0) return "Pick the ones to call back first.";
                if (some.Count < h1.on.Count)
                {
                    foreach (var p in some) Drop(p);
                    Fill(h1); string back1 = $"{Named(some)} {Is(some)} coming back";
                    UI.Toasts.Tell("paw", "Called back", back1 + $". {Named(h1.on)} stay{(h1.on.Count == 1 ? "s" : "")} on {h1.name}.", "pethunt", 5f);
                    Touch(); return back1;
                }
            }
            var hs = Hunts.Where(h => who < 0 || h.who == who).ToList(); if (hs.Count == 0) return "None of them is out.";
            var all = new List<Pet>(); bool marks = false;
            foreach (var h in hs) { Fill(h); all.AddRange(h.on); marks |= h.mark != null; End(h); }
            string said = $"{Named(all)} {(all.Count == 1 ? "is" : "are")} coming back";
            UI.Toasts.Tell("paw", "Called back", said + (marks ? ". The waypoint is gone." : "."), "pethunt", 5f);
            Touch(); return said;
        }

        static void Fill(Hunt h) { h.on.Clear(); foreach (var p in Mine) if (p.hunt == h) h.on.Add(p); }

        /// <summary>This one is off the search and back to being simply mine (it finds its own way back to me).</summary>
        void Drop(Pet p, bool home = true)
        {
            var h = p.hunt; p.hunt = null; if (h != null) h.on.Remove(p);
            if (p.scout == null) return;
            if (home) { p.scout = new Scout { mode = Homing, homeAt = Time.time, was = p.pos, wasAt = Time.time }; }
            else p.scout = null;
            if (p.bird != null) { p.bird.mode = Following; p.bird.lost = 0; }
        }

        void End(Hunt h)
        {
            Fill(h);
            if (h.mark != null) { UI.Waypoints.Remove(h.mark, null); h.mark = null; }
            if (h.told) TellThem(h, false);
            foreach (var p in h.on.ToList()) Drop(p);
            Hunts.Remove(h); PhoneChanged();
        }

        /// <summary>Everything about searches is forgotten (the game has gone).</summary>
        void ForgetHunts()
        {
            foreach (var h in Hunts) if (h.mark != null) UI.Waypoints.Remove(h.mark, null);
            Hunts.Clear(); foreach (var p in Mine) { p.hunt = null; p.scout = null; }
        }

        // ------------------------------------------------------------------ where to look

        /// <summary>The places to look, within some way of a spot: where people are (my own house, every plot of the
        /// street, every named place of the island), and the land between, a look every so often.</summary>
        void MakePlaces(Hunt h, Vector3 from, float within)
        {
            h.places.Clear(); h.pass++;
            var town = Together.Town.Town.One; var land = town != null ? town.Land : null;
            void Add(Vector2 plan, bool people, float apart)
            {
                float gy = Ground.Height(plan); if (float.IsNaN(gy) && land != null) gy = land.At(plan);
                if (float.IsNaN(gy) || gy < TownPlan.Sea - 0.3f) return;
                var at = PlanDoc.World(plan.x, plan.y, gy); var d = at - from; d.y = 0;
                if (d.sqrMagnitude > (double)within * within) return;
                foreach (var q in h.places) { var e = q.at - at; e.y = 0; if (e.sqrMagnitude < apart * apart) return; }
                h.places.Add(new Place { at = at, people = people });
            }
            var home = StreetDoc.Home; Add(new Vector2((home.x0 + home.x1) / 2, Mathf.Min(home.y0, home.y1) - 4f), true, 12f); Add(new Vector2((home.x0 + home.x1) / 2, Mathf.Max(home.y0, home.y1) + 4f), true, 12f);
            if (Street.Doc != null) foreach (var p in Street.Doc.plots) Add(p.Gate + p.Out * 1.8f, true, 12f);
            if (town != null && town.Plan != null) foreach (var q in town.Plan.places) if (!q.road) Add(q.at, true, 25f);
            var keep = TownPlan.Keep;
            for (float x = keep.x0 + 20f; x < keep.x1; x += 45f) for (float y = keep.y0 + 20f; y < keep.y1; y += 45f) Add(new Vector2(x, y), false, 30f);
            if (land != null)
                for (float x = TownPlan.X0 + 50f; x < TownPlan.X1; x += 100f) for (float y = TownPlan.Y0 + 50f; y < TownPlan.Y1; y += 100f)
                { var p = new Vector2(x, y); if (!TownPlan.Ours(p) && !Lie.Wild(p) && land.Walkable(p)) Add(p, false, 60f); }
            // out on the big land: along its roads, where people go, and here and there over the open country
            if (BigLand.There)
            {
                foreach (var r in BigLand.Roads) { float gone = 200f; for (int i = 0; i < r.x.Length; i++) { if (i > 0) gone += new Vector2(r.x[i] - r.x[i - 1], r.z[i] - r.z[i - 1]).magnitude; if (gone < 200f) continue; var p = new Vector2(-r.x[i], -r.z[i]); if (Lie.Wild(p)) { Add(p, true, 150f); gone = 0; } } }
                float ax = Mathf.Max(BigLand.X0, from.x - within), bx = Mathf.Min(BigLand.X0 + BigLand.Size, from.x + within), az = Mathf.Max(BigLand.Z0, from.z - within), bz = Mathf.Min(BigLand.Z0 + BigLand.Size, from.z + within), step = within < 1000f ? 160f : 480f;
                for (float x = Mathf.Ceil(ax / step) * step; x < bx; x += step) for (float z = Mathf.Ceil(az / step) * step; z < bz; z += step) { var p = new Vector2(-x, -z); if (Lie.Wild(p)) Add(p, false, step * 0.6f); }
            }
        }

        Place Pick(Hunt h, Pet p, bool flier)
        {
            Place best = null; float bd = float.MaxValue; bool any = false;
            for (int pass = 0; pass < 2 && best == null; pass++)
            {
                foreach (var q in h.places)
                {
                    if (q.seen) continue; any = true;
                    if (q.by != null && q.by != p && q.by.hunt == h && q.by.scout != null && q.by.scout.goal == q) continue;      // (another of them is on its way there)
                    var d = q.at - p.pos; d.y = 0; float cost = d.magnitude * (q.people ? 0.6f : 1f);
                    if (cost < bd) { bd = cost; best = q; }
                }
                // everywhere looked at once: again from the start (people move)
                if (best == null && !any && pass == 0) { foreach (var q in h.places) { q.seen = false; q.by = null; } h.pass++; }
            }
            return best;
        }

        // ------------------------------------------------------------------ what is solid to them, and seeing

        static readonly Dictionary<int, (byte kind, Door door)> _what = new Dictionary<int, (byte, Door)>(); static float _whatAt;
        // (the doors that are walls to the animal whose way is being worked out or gone just now: Go fills and empties it)
        static readonly List<Door> _barredNow = new List<Door>();
        const float FlyLift = 0.9f;
        /// <summary>0: solid; 1: a body (an animal, a person); 2: part of a door; 3: glass.</summary>
        static (byte kind, Door door) What(Collider c)
        {
            if (Time.time - _whatAt > 30f) { _what.Clear(); _whatAt = Time.time; }
            int id = c.GetInstanceID(); if (_what.TryGetValue(id, out var w)) return w;
            byte kind = 0; Door door = null;
            if (c is CharacterController || c.GetComponentInParent<Creature>() != null || c.GetComponentInParent<RemotePlayer>() != null || c.GetComponentInParent<FirstPersonController>() != null
                || c.GetComponentInParent<Npc>() != null || c.GetComponentInParent<Animator>() != null) kind = 1;
            else if ((door = c.GetComponentInParent<Door>()) != null) kind = 2;
            else
            {
                var r = c.GetComponent<Renderer>(); var m = r != null ? r.sharedMaterial : null;
                if (m != null && m.name.IndexOf("glass", StringComparison.OrdinalIgnoreCase) >= 0) kind = 3;
            }
            return _what[id] = (kind, door);
        }
        /// <summary>Does this stop an animal going by? A body or a loose thing doesn't; a door that opens doesn't (it is
        /// pushed open on the way), a locked one does. glass (looking, not going): a pane doesn't, any door's leaf does.</summary>
        static bool Stops(Collider c, bool glass)
        {
            if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) return false;
            var w = What(c);
            if (w.kind == 1) return false;
            if (w.kind == 2)
            {
                if (glass) return true;      // (nobody sees through a door's leaf, where it stands)
                // (the leaf itself, not the one it works: the fixed half of a sliding pair is glass in a frame, and never
                // moves. Until 2026-12-24 it counted as the half that slides, and an animal's way could go through it.)
                var d = w.door; return d == null || !d.WalkThrough || (_barredNow.Count > 0 && _barredNow.Contains(d));
            }
            return !(glass && w.kind == 3);
        }
        /// <summary>Is there a wall (anything that stops an animal) between two points? glass: a window pane is none (for looking).</summary>
        static bool Wall(Vector3 a, Vector3 b, bool glass = false, Transform skip = null)
        {
            var d = b - a; float far = d.magnitude; if (far < 1e-3f) return false;
            int n = Physics.RaycastNonAlloc(a, d / far, _hits, far, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) { if (skip != null && _hits[i].collider.transform.IsChildOf(skip)) continue; if (Stops(_hits[i].collider, glass)) return true; }
            return n >= _hits.Length;
        }
        /// <summary>The floor under a point (the nearest thing that would hold an animal up).</summary>
        static bool FloorAt(Vector3 from, float far, out RaycastHit best)
        {
            best = default; float d0 = float.MaxValue;
            int n = Physics.RaycastNonAlloc(from, Vector3.down, _hits, far, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (_hits[i].distance < d0 && Stops(_hits[i].collider, false)) { d0 = _hits[i].distance; best = _hits[i]; }
            return d0 < float.MaxValue;
        }
        /// <summary>Open sky over a point. Three lines a hand apart, not one: one line can run up the join between two
        /// pieces of a roof.</summary>
        static bool Sky(Vector3 at) => !Wall(at, at + Vector3.up * 70f) && !Wall(at + new Vector3(0.13f, 0, 0.07f), at + new Vector3(0.13f, 70f, 0.07f)) && !Wall(at + new Vector3(-0.07f, 0, 0.13f), at + new Vector3(-0.07f, 70f, 0.13f));
        static readonly Collider[] _over = new Collider[24];
        /// <summary>Is the animal's own body, at this spot, in something that stops it (in the thickness of a wall, in a
        /// window's glass, in a cupboard)? A step of a way is never there. (Until 2026-12-24 nothing asked: a step could
        /// be on a window's sill level with the glass, at the corner of the opening, and the next one out through the
        /// wall from inside it, where no line meets a face. Birds left a locked house that way.)</summary>
        static bool Solid(Vector3 at, float round)
        {
            int n = Physics.OverlapSphereNonAlloc(at, round, _over, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (Stops(_over[i], false)) return true;
            return n >= _over.Length;
        }
        /// <summary>Is there a wall between two points for a body, not for a hair: the line itself and one a hand's width
        /// to either side of it (one line alone can pass between two pieces that only touch).</summary>
        static bool WallWide(Vector3 a, Vector3 b, float half = 0.15f)
        {
            if (Wall(a, b)) return true;
            var d = b - a; d.y = 0; if (d.sqrMagnitude < 1e-6f) return false;
            var side = new Vector3(d.z, 0, -d.x).normalized * half;
            return Wall(a + side, b + side) || Wall(a - side, b - side);
        }
        static readonly RaycastHit[] _blade = new RaycastHit[16];
        /// <summary>Something thin standing between two points, which lines a hand apart pass either side of: the bars of
        /// a railing, a post, a table's leg. A flat blade as wide as the animal is pushed along the line, at the height
        /// the lines are asked at (thin up and down: a stair's next step is under it as it is under the lines). What it
        /// is in already where it starts does not count: the lines and Solid ask about that. (Until 2026-12-24 a dog
        /// at home walked between the bars of the terrace's railing: three lines, and a bar between two of them.)</summary>
        static bool Bars(Vector3 a, Vector3 b, float half = 0.15f)
        {
            var d = b - a; float far = d.magnitude; var flat = new Vector3(d.x, 0, d.z);
            if (far < 1e-3f || flat.sqrMagnitude < 1e-6f) return false;
            int n = Physics.BoxCastNonAlloc(a, new Vector3(half, 0.02f, 0.01f), d / far, _blade, Quaternion.LookRotation(flat), far, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (_blade[i].distance > 1e-4f && Stops(_blade[i].collider, false)) return true;
            return n >= _blade.Length;
        }
        static float Flat(Vector3 d) => new Vector2(d.x, d.z).magnitude;

        /// <summary>Can this pet see that person just now? Near enough, and nothing between its eye and them but air and
        /// glass. (Somebody not drawn at all, the fox ring, is seen all the same: her answer.)</summary>
        static Vector3 Eye(Pet p, Species sp) => p.pos + Vector3.up * Mathf.Max(0.06f, sp.body * 0.5f);
        static bool Sees(Pet p, Species sp, Transform t)
        {
            var eye = Eye(p, sp); var at = t.position; float tall = Mathf.Clamp(t.lossyScale.y, 0.3f, 3f);
            float far = Perches(sp) ? (p.state == Creature.Fly ? 75f : 60f) : 32f;
            if ((at - eye).sqrMagnitude > far * far) return false;
            for (int k = 0; k < 3; k++) if (!Wall(eye, at + Vector3.up * ((k == 0 ? 1.0f : k == 1 ? 1.5f : 0.35f) * tall), true, t)) return true;
            return false;
        }

        // ------------------------------------------------------------------ a way over the floors

        struct Cell { public Vector3 at; public int from; public float g; }
        static readonly List<Cell> _cells = new List<Cell>(); static readonly Dictionary<long, int> _cellAt = new Dictionary<long, int>(); static readonly List<(float f, int k)> _heap = new List<(float, int)>();
        static readonly int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 }, DZ = { 0, 0, 1, -1, 1, -1, 1, -1 };
        const float CellSize = 0.5f;
        // (one way is worked out at a time, a few hundred cells of it a frame: whose turn it is, and what was asked)
        static Scout _wayFor; static int _wayTouched, _wayPopped, _wayMost, _wayFrames; static Vector3 _wayFrom; static Vector3? _wayGoal; static float _wayNear, _wayLift; static bool _wayFlier; static long _wayTicks;
        /// <summary>The most of a frame (in thousandths of a second) that working out a way may take.</summary>
        public static float WayBudget = 2.5f;
        static long Key(Vector3 v) => ((long)(Mathf.RoundToInt(v.x / CellSize) & 0xFFFFF)) | ((long)(Mathf.RoundToInt(v.z / CellSize) & 0xFFFFF) << 20) | ((long)(Mathf.RoundToInt(v.y / 1.2f) & 0xFFFF) << 40);
        static float Ahead(Vector3 v) => _wayGoal.HasValue ? Flat(_wayGoal.Value - v) : 0f;
        static void Push(float f, int k) { _heap.Add((f, k)); int c = _heap.Count - 1; while (c > 0) { int q = (c - 1) / 2; if (_heap[q].f <= _heap[c].f) break; (_heap[q], _heap[c]) = (_heap[c], _heap[q]); c = q; } }
        static int Pop()
        {
            int r = _heap[0].k; _heap[0] = _heap[_heap.Count - 1]; _heap.RemoveAt(_heap.Count - 1); int c = 0;
            while (true) { int l = c * 2 + 1; if (l >= _heap.Count) break; if (l + 1 < _heap.Count && _heap[l + 1].f < _heap[l].f) l++; if (_heap[c].f <= _heap[l].f) break; (_heap[c], _heap[l]) = (_heap[l], _heap[c]); c = l; }
            return r;
        }

        /// <summary>Where a way over the floors starts for an animal that is up on something (a cat on a table): the
        /// lowest floor near it that it can get down to, straight or across and then down. Down from a thing it could
        /// be on (a table, a bed, a wardrobe: MostDown), never down a stairwell or a lift shaft to another storey: until
        /// 2026-12-24 it looked nine metres down, and a fox on the upstairs landing beside the open stairwell set off
        /// from the cellar floor, found the cellar door locked and said it was shut in.</summary>
        const float MostDown = 2.2f;
        static Vector3 Start(Vector3 pos, float lift)
        {
            var eye = pos + Vector3.up * 0.15f; bool any = false; Vector3 best = pos; float by = float.MaxValue, bd = 0;
            for (int k = -1; k < 32; k++)
            {
                var q = k < 0 ? pos : pos + Quaternion.Euler(0, k * 45f + (k / 8) * 22.5f, 0) * Vector3.forward * (0.6f + 0.7f * (k / 8));
                if (!FloorAt(new Vector3(q.x, pos.y + 0.3f, q.z), 0.3f + MostDown, out var fl) || fl.normal.y < 0.55f) continue;
                var to = fl.point + Vector3.up * lift; var over = new Vector3(to.x, Mathf.Max(eye.y, to.y), to.z);
                if (Wall(eye, to) && (Wall(eye, over) || Wall(over, to))) continue;
                float d = Flat(fl.point - pos);
                if (!any || fl.point.y < by - 0.3f || (fl.point.y < by + 0.3f && d < bd)) { any = true; best = fl.point + Vector3.up * 0.02f; by = fl.point.y; bd = d; }
            }
            return best;
        }

        /// <summary>How far up from a spot on something the air is free (up to most).</summary>
        static float Headroom(Vector3 on, float most)
        {
            float best = most; int n = Physics.RaycastNonAlloc(on + Vector3.up * 0.04f, Vector3.up, _hits, most, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (_hits[i].distance < best && Stops(_hits[i].collider, false)) best = _hits[i].distance;
            return best + 0.04f;
        }
        /// <summary>Is a line through the air free, with a little room all round it?</summary>
        static bool Clear(Vector3 a, Vector3 b)
        {
            var d = b - a; if (d.sqrMagnitude < 1e-4f) return true; d.Normalize();
            var side = Vector3.Cross(Vector3.up, d); if (side.sqrMagnitude < 1e-4f) side = Vector3.right; side = side.normalized * 0.2f; var up = Vector3.Cross(d, side).normalized * 0.14f;
            return !Wall(a, b) && !Wall(a + side, b + side) && !Wall(a - side, b - side) && !Wall(a + up, b + up) && !Wall(a - up, b - up);
        }

        /// <summary>May a bird go from one spot of its way to the next one over (at: its place on the grid; set to the
        /// height it flies there)? 0: yes. Else why not: 1 nothing under it, 2 no room over what is under it, 3 the spot
        /// is in something, 4 something is between the two.</summary>
        static float Over(Vector3 c) => Mathf.Clamp(Headroom(c, 0.36f) - 0.1f, 0f, 0.3f);
        static int FlyStep(Vector3 c, ref Vector3 at, float lift, float over)
        {
            // (whatever is under the next spot, up to a little over where it flies now, and down a long drop. over: how
            // far over where it flies now, never more than it has free air over it: close under a ceiling, looking from
            // higher found the top of the ceiling, and a bird there could take no step at all)
            if (!FloorAt(new Vector3(at.x, c.y + over, at.z), over + lift + 3.2f, out var fl) || fl.normal.y < 0.2f) return 1;
            float room = Headroom(fl.point, lift + 0.3f); if (room < 0.45f) return 2;      // (no room for a bird between that and what hangs over it)
            at.y = fl.point.y + Mathf.Min(lift, room - 0.25f);
            if (Solid(at, 0.14f)) return 3;      // (in a wall's thickness, in the glass: no bird is ever there)
            // (it rises or sinks over the lower of the two, and crosses at the height of the higher)
            float hi = Mathf.Max(c.y, at.y); var a1 = new Vector3(c.x, hi, c.z); var b1 = new Vector3(at.x, hi, at.z);
            if (Wall(c, a1) || WallWide(a1, b1) || Wall(b1, at)) return 4;
            return 0;
        }

        /// <summary>Where a bird's way through the air starts: a little over where it is, in free air (it sits on
        /// something, and a thin perch against a wall would be in the way of its own first step: until 2026-12-24 a crow
        /// on the coat rail found 'no way out' after looking at one spot). And if it is in the thickness of something
        /// just then (keeping me company it flies through whatever it likes), the nearest free spot on the side it
        /// belongs on: where it was waiting, or where I am. Never the far side of a wall it happens to be in.</summary>
        static Vector3 FlyFrom(Vector3 from, Vector3? side)
        {
            var up = from + Vector3.up * Mathf.Clamp(Headroom(from, 0.5f) - 0.2f, 0f, 0.25f);
            if (!Solid(up, 0.1f)) return up;
            if (side.HasValue)
                for (float t = 0.15f; t < 4f; t += 0.15f)
                {
                    var q = Vector3.MoveTowards(from, side.Value, t);
                    if (!Solid(q, 0.12f)) return q;
                    if ((q - side.Value).sqrMagnitude < 1e-4f) break;
                }
            return up;
        }

        /// <summary>For the log, when a bird's way ends where it began: what stops each step from there.</summary>
        static string StepsFrom(Vector3 c, float lift)
        {
            var sb = new System.Text.StringBuilder();
            for (int n = 0; n < 8; n++)
            {
                var at = new Vector3(Mathf.Round((c.x + DX[n] * CellSize) / CellSize) * CellSize, c.y, Mathf.Round((c.z + DZ[n] * CellSize) / CellSize) * CellSize);
                if (Flat(at - c) < 0.1f) continue;
                int why = FlyStep(c, ref at, lift, Over(c)); string what = "";
                if (why == 3) { int k = Physics.OverlapSphereNonAlloc(at, 0.14f, _over, ~0, QueryTriggerInteraction.Ignore); for (int i = 0; i < k; i++) if (Stops(_over[i], false)) { what = _over[i].name; break; } }
                if (why == 4)
                {
                    float hi = Mathf.Max(c.y, at.y); var a1 = new Vector3(c.x, hi, c.z); var b1 = new Vector3(at.x, hi, at.z); var d = b1 - a1; var side = new Vector3(d.z, 0, -d.x).normalized * 0.15f;
                    foreach (var (a, b, which) in new[] { (c, a1, "going up"), (a1, b1, "across"), (a1 + side, b1 + side, "across, to one side"), (a1 - side, b1 - side, "across, to the other side"), (b1, at, "coming down") })
                    {
                        var dd = b - a; float far = dd.magnitude; if (far < 1e-3f) continue;
                        int k = Physics.RaycastNonAlloc(a, dd / far, _hits, far, ~0, QueryTriggerInteraction.Ignore);
                        for (int i = 0; i < k && what == ""; i++) if (Stops(_hits[i].collider, false)) what = _hits[i].collider.name + " " + which;
                        if (what != "") break;
                    }
                }
                sb.Append($" ({DX[n]},{DZ[n]}) to {at}: {(why == 0 ? "free" : why == 1 ? "nothing under it" : why == 2 ? "no room over what is under it" : why == 3 ? "in " + what : "behind " + what)};");
            }
            return sb.ToString();
        }

        /// <summary>A way an animal can go from a spot: to the open sky (no goal), or to within a little of a goal.
        /// Through doorways and doors that open, up and down stairs; a locked door is a wall.
        /// On foot: over the floors, round the furniture (the points are on the floor).
        /// flier: through the air, keeping `lift` over whatever is under it (less where something hangs low), so over
        /// tables, counters and sofas and down off whatever it sat on; from is where the bird is. (The points are `lift`
        /// under the line it flies, as Along wants them.)
        /// 0: still being worked out (ask again next frame); 1: found; 2: there is none.</summary>
        static int Find(Scout s, Vector3 from, Vector3? goal, float near, float lift, int most, out List<Vector3> path, bool flier = false)
        {
            const float C = CellSize; path = null;
            if (_wayFor != null && _wayFor != s && Time.frameCount - _wayTouched <= 2) return 0;      // (another's turn)
            bool same = _wayFor == s && _wayFlier == flier && goal.HasValue == _wayGoal.HasValue && (!goal.HasValue || (goal.Value - _wayGoal.Value).sqrMagnitude < 0.6f * 0.6f);
            if (!same)
            {
                Ways++; _wayFor = null;
                if (!FloorAt(from + Vector3.up * 0.4f, 9f, out var f0)) { NoWays++; return 2; }
                _wayFor = s; _wayPopped = 0; _wayMost = most; _wayFrom = from; _wayGoal = goal; _wayNear = near; _wayLift = lift; _wayFlier = flier; _wayTicks = 0; _wayFrames = 0;
                _cells.Clear(); _cellAt.Clear(); _heap.Clear();
                var start = flier ? from : new Vector3(from.x, f0.point.y, from.z);
                _cells.Add(new Cell { at = start, from = -1, g = 0 }); _cellAt[Key(start)] = 0; Push(Ahead(start), 0);
            }
            _wayTouched = Time.frameCount; lift = _wayLift; _wayFrames++;
            int found = -1, did = 0; long t0 = System.Diagnostics.Stopwatch.GetTimestamp(), budget = (long)(WayBudget * 0.001 * System.Diagnostics.Stopwatch.Frequency);
            while (_heap.Count > 0 && _wayPopped < _wayMost && (did < 24 || System.Diagnostics.Stopwatch.GetTimestamp() - t0 < budget))
            {
                int k = Pop(); var c = _cells[k]; _wayPopped++; did++; float over = _wayFlier ? Over(c.at) : 0f;
                if (_wayGoal.HasValue ? Flat(c.at - _wayGoal.Value) < _wayNear && Mathf.Abs(c.at.y - (_wayFlier ? lift : 0f) - _wayGoal.Value.y) < 2.2f : Sky(c.at + Vector3.up * (_wayFlier ? 0.1f : 0.35f))) { found = k; break; }
                for (int n = 0; n < 8; n++)
                {
                    // (cells sit on a half-metre grid, whatever spot it set off from)
                    var at = new Vector3(Mathf.Round((c.at.x + DX[n] * C) / C) * C, c.at.y, Mathf.Round((c.at.z + DZ[n] * C) / C) * C);
                    if (Flat(at - c.at) < 0.1f) continue;
                    float cost = Flat(at - c.at);
                    if (_wayFlier)
                    {
                        if (FlyStep(c.at, ref at, lift, over) != 0) continue;
                        cost += Mathf.Abs(at.y - c.at.y) * 0.6f;
                    }
                    else
                    {
                        if (!FloorAt(new Vector3(at.x, c.at.y + 0.5f, at.z), 1.15f, out var fl) || fl.normal.y < 0.55f || fl.point.y - c.at.y > 0.38f) continue;      // (a drop, a wall's foot, too high a step)
                        at.y = fl.point.y;
                        // (its body is not in a wall's thickness: asked a little over the height of a stair's next step, which is no wall)
                        if (Solid(at + Vector3.up * 0.45f, 0.1f) || WallWide(c.at + Vector3.up * lift, at + Vector3.up * lift) || Bars(c.at + Vector3.up * lift, at + Vector3.up * lift)) continue;
                    }
                    long key = Key(at); float g = c.g + cost;
                    if (_cellAt.TryGetValue(key, out int had)) { if (_cells[had].g <= g + 1e-3f) continue; _cells[had] = new Cell { at = _cells[had].at, from = k, g = g }; Push(g + Ahead(_cells[had].at), had); continue; }
                    _cells.Add(new Cell { at = at, from = k, g = g }); _cellAt[key] = _cells.Count - 1; Push(g + Ahead(at), _cells.Count - 1);
                }
            }
            _wayTicks += System.Diagnostics.Stopwatch.GetTimestamp() - t0;
            if (found < 0 && _heap.Count > 0 && _wayPopped < _wayMost) return 0;
            _wayFor = null;
            if (Trace) Debug.Log($"[Pets] way {(_wayFlier ? "through the air " : "")}from {_wayFrom} {(_wayGoal.HasValue ? "to " + _wayGoal.Value : "out")}: {(found < 0 ? "none" : "found")} after {_wayPopped} cells looked at ({_cells.Count} reached), {_wayTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency:0.0} ms over {_wayFrames} frames");
            if (Trace && found < 0 && _wayFlier && _cells.Count <= 3) Debug.Log($"[Pets]   it could take no step from {_cells[0].at}:{StepsFrom(_cells[0].at, lift)}");
            if (found < 0) { NoWays++; return 2; }
            var raw = new List<Vector3>(); for (int k = found, guard = 0; k >= 0 && guard < 200000; k = _cells[k].from, guard++) raw.Add(_cells[k].at); raw.Reverse();
            if (_wayFlier)
            {
                // the corners it turns going up and down, then every stretch straightened that is free all round
                var bent = new List<Vector3> { raw[0] };
                for (int q = 1; q < raw.Count; q++)
                {
                    var a = raw[q - 1]; var b = raw[q];
                    if (Mathf.Abs(a.y - b.y) > 0.05f) bent.Add(a.y < b.y ? new Vector3(a.x, b.y, a.z) : new Vector3(b.x, a.y, b.z));
                    bent.Add(b);
                }
                path = new List<Vector3> { bent[0] }; int at = 0;
                while (at < bent.Count - 1)
                {
                    int j = at + 1;
                    for (int ahead = 40; ahead >= 2; ahead = ahead > 3 ? ahead / 2 : ahead - 1) { int m = at + ahead; if (m < bent.Count && Clear(bent[at], bent[m])) { j = m; break; } }
                    path.Add(bent[j]); at = j;
                }
                for (int q = 0; q < path.Count; q++) path[q] -= Vector3.up * lift;
                return 1;
            }
            // straight where it can be: over level floor with nothing in the way a hand's width to either side
            path = new List<Vector3> { raw[0] }; int i = 0;
            while (i < raw.Count - 1)
            {
                int j = i + 1;
                for (int ahead = 24; ahead >= 2; ahead = ahead > 3 ? ahead / 2 : ahead - 1)
                {
                    int m = i + ahead; if (m >= raw.Count) continue;
                    bool level = true; for (int q = i + 1; q <= m && level; q++) level = Mathf.Abs(raw[q].y - raw[i].y) < 0.1f;
                    if (!level) continue;
                    var a = raw[i] + Vector3.up * lift; var b = raw[m] + Vector3.up * lift; var side = Vector3.Cross(Vector3.up, (b - a).normalized) * 0.16f;
                    if (Wall(a, b) || Wall(a + side, b + side) || Wall(a - side, b - side) || Bars(a, b, 0.16f)) continue;
                    bool floor = true; float len = Flat(b - a);
                    for (float along = C; along < len && floor; along += C) { var p = Vector3.Lerp(raw[i], raw[m], along / len); floor = FloorAt(p + Vector3.up * 0.5f, 0.75f, out _); }
                    if (floor) { j = m; break; }
                }
                path.Add(raw[j]); i = j;
            }
            return 1;
        }

        /// <summary>A fenced plot a spot is in (my own, or one of the street's), and a spot on the street just outside its
        /// gate: an animal on foot leaves and enters by the gate. which: -1 none, 0 mine, then the street's plots.</summary>
        static bool YardAt(Vector3 world, out Vector3 gate, out int which)
        {
            var p = PlanDoc.Plan(world); gate = default; which = -1; Vector2 g;
            var h = StreetDoc.Home;
            if (p.x > h.x0 && p.x < h.x1 && p.y > h.y0 && p.y < h.y1) { which = 0; g = StreetBuilder.HomeGate + Vector2.down * 1.8f; }
            else
            {
                var plot = Street.Doc != null ? Street.PlotAt(p) : null; if (plot == null) return false;
                which = 1 + Street.Doc.plots.IndexOf(plot); g = plot.Gate + plot.Out * 1.8f;
            }
            float gy = Ground.Height(g); gate = PlanDoc.World(g.x, g.y, float.IsNaN(gy) ? world.y : gy);
            if (FloorAt(gate + Vector3.up * 2f, 6f, out var fl)) gate = fl.point;
            return true;
        }

        // ------------------------------------------------------------------ going somewhere

        static void Begin(Scout s)
        {
            if (_wayFor == s) _wayFor = null;
            s.begun = false; s.exit = null; s.path = null; s.job = null; s.at = 0; s.fails = 0; s.shut = false; s.wallAhead = false; s.stuck = 0; s.held = 0; s.planAt = 0; s.direct = false; s.directAt = 0;
            s.finding = false; s.stages.Clear(); s.stage = 0; s.yardAt = 0;
        }

        void Hover(Pet p, Species sp, float dt)
        {
            if (Perches(sp)) { var b = p.bird ?? (p.bird = new Bird()); b.vel = Vector3.MoveTowards(b.vel, Vector3.zero, 10f * dt); p.pos += b.vel * dt; p.state = Creature.Fly; }
            else p.state = Creature.Idle;
        }

        /// <summary>One frame along a way of points. 0: going; 1: at its end; 2: a door on it will not open (s.block: which).
        /// Only a door the way really goes through counts: the next stretch of the way, as far ahead as a door takes to
        /// open, crosses its doorway. (Until 2026-12-24 it was any door the animal was heading towards, so a locked door
        /// beside its way stopped it; it waited for a door to stand open and still, a third of a second in which the
        /// door was already about to shut again; and after eight seconds at a door it gave up the search for good.)
        /// It is asked to open in good time, gone through as soon as it stands half open, and kept open while the animal
        /// is on its way through (asked again: the game that decides shuts a door nobody has asked for lately).</summary>
        int Along(Pet p, Species sp, Scout s, List<Vector3> path, float pace, float lift, bool flier, float dt)
        {
            if (s.at >= path.Count) return 1;
            var next = path[s.at] + Vector3.up * lift; var d = next - p.pos; var flat = new Vector3(d.x, 0, d.z); float fd = flat.magnitude, all = d.magnitude;
            // (a bird rounds a corner of its way only where the straight line on to the point after it is free all round,
            // and never the first one, which is the free air over where it sat: until 2026-12-24 it turned for the next
            // point 30 cm before every corner, and went a few centimetres through the end of a wall on the way, or
            // through the coat it had been sitting on)
            bool reached = flier ? all < 0.07f || (all < 0.3f && s.at > 0 && s.at + 1 < path.Count && Clear(p.pos, path[s.at + 1] + Vector3.up * lift)) : fd < 0.12f;
            if (reached) { s.at++; return s.at >= path.Count ? 1 : 0; }
            var dir = flier ? d / all : flat / fd; var vel = dir * pace; bool hold = false; var net = NetGame.Instance; Door first = null;
            float far = Mathf.Max(1.15f, pace * 0.33f), left = far, reach = (far + 4f) * (far + 4f);
            var up0 = flier ? Vector3.zero : Vector3.up * 0.3f; var a = p.pos + up0;
            for (int k = s.at; k < path.Count && left > 0f; k++)
            {
                var b = path[k] + Vector3.up * lift + up0; float len = (b - a).magnitude;
                if (len < 1e-4f) continue;
                if (len > left) b = a + (b - a) / len * left;
                foreach (var door in Door.All)
                {
                    if ((door.Doorway - a).sqrMagnitude > reach || door.worksAnother != null || !door.Through(a, b)) continue;
                    if (door.State != 0)
                    {
                        if (!door.Propped && Time.time - door.askedAt > 0.5f && net != null) net.RequestDoor(door, door.State);
                        if (door.Open01 < 0.5f) { hold = true; if (first == null) first = door; }
                        continue;
                    }
                    if (door.locked || !door.WalkThrough || _barredNow.Contains(door)) { s.block = door; return 2; }
                    if (Time.time - door.askedAt > 0.6f && net != null) net.RequestDoor(door, door.StateWanted(p.pos));
                    hold = true; if (first == null) first = door;
                }
                left -= len; a = b;
            }
            // (three seconds at a door that should open: somebody is standing in its swing, or it is not this one's to
            // open. Another way, then)
            if (hold) { s.held += dt; Hover(p, sp, dt); if (s.held > 3f) { s.block = first; return 2; } return 0; }
            s.held = 0;
            float step = Mathf.Min(pace * dt, flier ? all : fd);
            p.pos += dir * step;
            if (flier) { var b = p.bird ?? (p.bird = new Bird()); b.vel = vel; p.state = Creature.Fly; }
            else
            {
                if (FloorAt(new Vector3(p.pos.x, p.pos.y + 0.5f, p.pos.z), 1.4f, out var fl)) p.pos.y = Mathf.Abs(fl.point.y - p.pos.y) < 0.02f ? fl.point.y : Mathf.MoveTowards(p.pos.y, fl.point.y, Mathf.Max(3f, pace * 2f) * dt);
                else p.pos.y = Mathf.MoveTowards(p.pos.y, path[s.at].y, 3f * dt);
                p.state = pace > sp.walk * 1.7f ? Creature.Run : Creature.Walk;
            }
            var look = new Vector3(dir.x, 0, dir.z);
            if (look.sqrMagnitude > 1e-4f) p.yaw = Mathf.SmoothDampAngle(p.yaw, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, ref p.spin, flier ? 0.08f : 0.12f, 700f, dt);
            p.still = 0;
            return 0;
        }

        /// <summary>Flying somewhere under the open sky: well over whatever is under it and in front of it, and down onto
        /// the place at the end.</summary>
        void Air(Pet p, Species sp, Scout s, Vector3 goal, float pace, float dt)
        {
            var b = p.bird ?? (p.bird = new Bird()); var to = goal - p.pos; float flat = Flat(to);
            var dir = flat > 0.2f ? new Vector3(to.x, 0, to.z) / flat : Quaternion.Euler(0, p.yaw, 0) * Vector3.forward;
            if (Time.time > s.heightAt)
            {
                s.heightAt = Time.time + 0.2f;
                float under = FloorAt(p.pos + Vector3.up * 0.2f, 400f, out var u) ? u.point.y : p.pos.y - 20f, high = under;
                if (FloorAt(p.pos + dir * 14f + Vector3.up * 45f, 440f, out var a1)) high = Mathf.Max(high, a1.point.y);
                if (FloorAt(p.pos + dir * 28f + Vector3.up * 45f, 440f, out var a2)) high = Mathf.Max(high, a2.point.y);
                s.cruise = Mathf.Max(high + 7f, under + 13f);
                s.wall = Wall(p.pos, p.pos + dir * 9f);
            }
            Vector3 aim;
            if (flat < 22f && (flat < 4f || !Wall(p.pos, goal))) aim = goal;      // (coming down on it)
            else if (s.wall && p.pos.y < s.cruise - 0.5f) aim = p.pos + Vector3.up * 6f + dir * 0.4f;      // (up the face of what is in front first)
            else aim = new Vector3(p.pos.x + dir.x * 12f, s.cruise, p.pos.z + dir.z * 12f);
            var want = (aim - p.pos).normalized * Mathf.Min(pace, (aim - p.pos).magnitude * 2.2f + 1f);
            b.vel = Vector3.MoveTowards(b.vel, want, (8f + pace) * dt);
            p.pos += b.vel * dt;
            var f = new Vector3(b.vel.x, 0, b.vel.z);
            if (f.sqrMagnitude > 0.25f * 0.25f) p.yaw = Mathf.MoveTowardsAngle(p.yaw, Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg, 300f * dt);
            p.state = Creature.Fly; p.still = 0;
        }

        /// <summary>A way out that one of the others on this search has already found, if this one can see a point of it.</summary>
        static List<Vector3> Shared(Hunt h, Vector3 from, float lift)
        {
            if (h == null) return null;
            foreach (var e in h.exits)
                for (int k = 0; k < e.Count; k += 2)
                    if ((e[k] - from).sqrMagnitude < 7f * 7f && !WallWide(from, e[k] + Vector3.up * lift))
                    {
                        var way = new List<Vector3> { from - Vector3.up * lift }; way.AddRange(e.GetRange(k, e.Count - k)); return way;
                    }
            return null;
        }

        /// <summary>Is it out where it can look about: a bird under the open sky, another animal off the plot it set out from?</summary>
        static bool Abroad(Scout s, bool flier) => s.begun && (flier ? s.exit == null : s.stages.Count > 0 && s.stage == s.stages.Count - 1);

        /// <summary>One frame of going to a place, by whatever way there is. A bird: out from under a roof first (over the
        /// floors, through the doors), then through the air. Another animal: out of the plot it is in by its gate, along the
        /// street's map or the island's paths, in at the gate of the plot the place is in, and over the floors to it; round
        /// whatever stands in the way. 0: on the way; 1: there; 2: no way (shut: it could not even get out).
        /// abroad: being near the place counts only once it is out where it can see it.</summary>
        int Go(Hunt h, Pet p, Species sp, Scout s, Vector3 goal, float within, float pace, float dt, bool abroad = false)
        {
            // (the doors that would not open for this one are walls to it, in working out its way and in going it)
            _barredNow.Clear();
            for (int k = s.barred.Count - 1; k >= 0; k--) { var b = s.barred[k]; if (b.door == null || Time.time > b.until || !b.door.WalkThrough) s.barred.RemoveAt(k); else _barredNow.Add(b.door); }
            try { return GoOn(h, p, sp, s, goal, within, pace, dt, abroad); }
            finally { _barredNow.Clear(); }
        }

        /// <summary>A door on its way would not open for it: a wall to this one for a while (it works out another way),
        /// and no way out through it that one of the others found is handed on any more.</summary>
        static void Bar(Hunt h, Pet p, Scout s)
        {
            var door = s.block; s.block = null; s.held = 0; if (door == null) return;
            s.barred.RemoveAll(b => b.door == door); s.barred.Add((door, Time.time + 12f)); if (!_barredNow.Contains(door)) _barredNow.Add(door);
            if (h != null) h.exits.RemoveAll(e => { for (int k = 1; k < e.Count; k++) if (door.Through(e[k - 1] + Vector3.up * FlyLift, e[k] + Vector3.up * FlyLift)) return true; return false; });
            if (Trace) Debug.Log($"[Pets] {p.name}: {door.name} will not open for it ({(door.locked ? "locked" : door.State != 0 ? "held where it is" : "shut")}): another way");
        }

        int GoOn(Hunt h, Pet p, Species sp, Scout s, Vector3 goal, float within, float pace, float dt, bool abroad)
        {
            bool flier = Perches(sp); var to = goal - p.pos; float flat = Flat(to), lift = flier ? FlyLift : 0.25f;
            // (on foot, a spot to stand on is reached on its own floor: until 2026-12-24 anything within 3 m of height
            // counted, and a dog going home "got to" a spot in the cellar from half way down the stairs over it)
            bool there = flat < within && (flier || Mathf.Abs(to.y) < (within < 2f ? 1.2f : 3f));
            // (under the ground, or it is and I am not: down or up the stairs, by train)
            if (!s.inner && Together.World.Deep.There)
            {
                if (p.below != null && p.below.at < p.below.parts.Count && p.below.parts[p.below.at].ride != null && (p.pos - p.below.last).sqrMagnitude > 60f * 60f) p.below = null; else if (StationOf(p.pos) != StationOf(goal)) there = false;
                if (!(there && p.below == null) && Descend(p, goal)) { int below = GoBelow(h, p, sp, s, goal, pace, dt); if (below != 1) return below; }
                else if (!there && StationOf(goal) == null && Together.World.Deep.TunnelAt(goal + Vector3.up * 0.7f, out _, out _)) { p.state = flier ? Creature.Idle : Creature.Sit; s.wasAt = Time.time; s.stuck = 0; if (s.limit > 0) s.limit += dt; return 0; }      // (they are in a train: it waits on the platform)
            }
            if (there && !abroad) return 1;
            // (over the sea: by the ferry)
            if (!flier && p.sea != null) { if (p.sea.step == 3 && (p.pos - p.sea.last).sqrMagnitude > 6f * 6f) p.sea = null;      /* (something else has put it elsewhere meanwhile) */ else { int over = p.sea.step == 0 && p.sea.leg == s ? 1 : AtSea(h, p, sp, s, pace, dt); if (over != 1) return over; } }
            // (not getting anywhere, and no door holding it up: this place can't be reached)
            if (Time.time - s.wasAt > 2f) { s.stuck = (p.pos - s.was).sqrMagnitude < 0.3f * 0.3f && s.held <= 0f && s.job == null && !s.finding ? s.stuck + (Time.time - s.wasAt) : 0f; s.was = p.pos; s.wasAt = Time.time; if (s.stuck > 7f) { s.why = "stuck"; return 2; } }

            if (flier)
            {
                // ---- under a roof as it sets off: the way out first
                if (!s.begun)
                {
                    // (from free air a little over where it is; and if it is in the thickness of something, from the side
                    // it belongs on: where it was waiting when it was sent, or where I am)
                    var mine = Media.Radio.LocalPlayer();
                    var from = FlyFrom(p.pos, s.side ?? (mine != null ? mine.HeadPoint : (Vector3?)null));
                    // (asked from that spot itself: until 2026-12-24 from a hand over the bird, which is over the ceiling
                    // for one that hovers close under it, and it flew out through it)
                    if (!Sky(from) && !(flat < 14f && !WallWide(from, goal + Vector3.up * 0.3f)))
                    {
                        List<Vector3> way = null;
                        if (!s.finding)
                        {
                            // (under an eave, a porch, a tree: out sideways is enough)
                            for (int k = 0; k < 16 && way == null; k++) { var q = from + Quaternion.Euler(0, k * 45f, 0) * Vector3.forward * (k < 8 ? 3f : 6.5f); if (!WallWide(from, q) && Sky(q)) way = new List<Vector3> { from - Vector3.up * lift, q - Vector3.up * lift }; }
                            if (way == null && !FloorAt(p.pos + Vector3.up * 0.4f, 9f, out _)) way = new List<Vector3>();      // (high up with nothing near under it: it is out)
                            if (way == null) way = Shared(h, from, lift);
                        }
                        if (way == null)
                        {
                            s.finding = true;
                            int f = Find(s, from, null, 0f, lift, 12000, out way, true);
                            if (f == 0) { Hover(p, sp, dt); return 0; }
                            s.finding = false;
                            if (f == 2) { s.shut = true; s.why = "no way out"; return 2; }
                            if (h != null && h.exits.Count < 6) h.exits.Add(way);
                        }
                        s.exit = way; s.at = 0;
                    }
                    s.begun = true;
                }
                if (s.exit != null)
                {
                    int r = Along(p, sp, s, s.exit, 4.5f, lift, true, dt);
                    // (a door on the way out will not open: it works out another way out, and only with none is it shut in)
                    if (r == 2) { Bar(h, p, s); s.exit = null; s.at = 0; s.begun = false; s.why = "a door on the way out"; return 0; }
                    if (r == 1) { s.exit = null; s.at = 0; }
                    return 0;
                }
                if (there) return 1;
                Air(p, sp, s, goal, pace, dt); return 0;
            }

            // ---- on foot: the plots it must leave and enter by their gates
            if (!s.begun || Time.time > s.yardAt)
            {
                s.yardAt = Time.time + 1f;
                bool inA = YardAt(p.pos, out var gateA, out int a), inB = YardAt(goal, out var gateB, out int b);
                if (!s.begun || b != s.goalYard)
                {
                    s.stages.Clear(); s.stage = 0; s.path = null; s.direct = false; s.job = null; s.goalYard = b; s.finding = false; if (_wayFor == s) _wayFor = null;
                    if (a == b) s.stages.Add((goal, inA));
                    else { if (inA) s.stages.Add((gateA, true)); if (inB) s.stages.Add((gateB, false)); s.stages.Add((goal, inB)); }
                    s.begun = true;
                }
            }
            var st = s.stages[s.stage]; bool last = s.stage == s.stages.Count - 1; var aim = last ? goal : st.to; var d = aim - p.pos; float fd = Flat(d);
            if (last && there) return 1;
            if (!last && fd < 1.3f && Mathf.Abs(d.y) < 3f) { s.stage++; s.path = null; s.direct = false; s.job = null; s.fails = 0; return 0; }

            // straight there while nothing is between (and as the place moves)
            if (fd < 30f && s.job == null && !s.finding && Time.time > s.directAt) { s.directAt = Time.time + 0.2f; s.direct = !Wall(p.pos + Vector3.up * lift, aim + Vector3.up * lift); }
            if (fd < 30f && s.direct && s.job == null && !s.wallAhead && !s.finding) { if (s.path == null || s.path.Count != 1) s.path = new List<Vector3> { aim }; s.path[0] = aim; s.at = 0; s.pathTo = aim; }
            else if (s.path != null && !s.finding && (aim - s.pathTo).sqrMagnitude > Mathf.Pow(Mathf.Max(1.2f, fd * 0.2f), 2)) s.path = null;
            if (s.job != null)
            {
                if (!s.job.IsCompleted) { Hover(p, sp, dt); return 0; }
                var r = s.job.IsFaulted ? null : s.job.Result; s.job = null; if (ByTrain(p, s, aim, r, pace)) { s.path = null; return 0; } if (r == null && s.trip != null && p.sea == null) { p.sea = CrossBy(s.trip); s.trip = null; if (p.sea != null) { if (Trace) Debug.Log($"[Pets] {p.name}: over the sea, by {p.sea.trip.Words}"); s.path = null; return 0; } }
                if (Trace) Debug.Log($"[Pets] {p.name}: by the island's paths, {(r != null ? r.Count : 0)} points");
                s.path = new List<Vector3>(); s.at = 0;
                if (r != null) for (int k = 1; k < r.Count; k++) { float gy = Ground.Height(r[k]); s.path.Add(PlanDoc.World(r[k].x, r[k].y, float.IsNaN(gy) ? p.pos.y : gy)); }
                s.path.Add(aim);
            }
            if (s.path == null)
            {
                if (!s.finding && Time.time < s.planAt) { Hover(p, sp, dt); return 0; }
                if (!s.finding) { s.pathTo = aim; s.at = 0; }
                if (st.floors || fd < 22f || s.finding)
                {
                    // over the floors: of this plot and its house, or a short way round something
                    s.finding = true;
                    int f = Find(s, Start(p.pos, lift), s.pathTo, last ? Mathf.Clamp(within, 0.8f, 2.5f) : 1.2f, lift, st.floors ? 16000 : 2500, out var w);
                    if (f == 0) { Hover(p, sp, dt); return 0; }
                    s.finding = false; s.planAt = Time.time + 0.5f;
                    if (f == 1) { s.path = w; s.at = 0; if (Trace) Debug.Log($"[Pets] {p.name}: a way over the floors, {w.Count} points"); }
                    else if (st.floors) { s.shut = s.stage == 0 && s.stages.Count > 1; s.why = s.shut ? "no way out to the gate" : "no way over the floors"; return 2; }
                }
                if (s.path == null)
                {
                    if (NavMesh.SamplePosition(p.pos, out var na, 1.5f, NavMesh.AllAreas) && NavMesh.SamplePosition(aim, out var nb, 4f, NavMesh.AllAreas) && Mapped(na.position, nb.position, out var corners)) { s.path = corners; if (Trace) Debug.Log($"[Pets] {p.name}: by the street's map, {corners.Count} corners"); }
                    else
                    {
                        var land = Together.Town.Town.One != null ? Together.Town.Town.One.Land : null;
                        if (land == null) s.path = new List<Vector3> { aim };
                        else { Vector2 from = PlanDoc.Plan(p.pos), end = PlanDoc.Plan(aim); s.trip = null; s.job = Task.Run(() => { var w = land.Route(from, end); if (w == null) s.trip = SeaLines.Over(-from, -end); return w; }); }
                    }
                }
                if (s.path == null) { Hover(p, sp, dt); return 0; }
            }
            // (what the maps don't know about stands in the way: round it, over the floors)
            if (!s.finding && s.at < s.path.Count && Time.time > s.feelAt)
            {
                s.feelAt = Time.time + 0.15f; var next = s.path[s.at]; var fwd = next - p.pos; fwd.y = 0; float nd = fwd.magnitude;
                if (nd > 0.3f)
                {
                    fwd /= nd; var ahead = p.pos + fwd * Mathf.Min(0.9f, nd);
                    s.wallAhead = !FloorAt(ahead + Vector3.up * 0.6f, 1.5f, out var fl) || Wall(p.pos + Vector3.up * 0.3f, new Vector3(ahead.x, fl.point.y + 0.3f, ahead.z));
                    if (s.wallAhead) { int j = s.at; while (j < s.path.Count - 1 && Flat(s.path[j] - p.pos) < 5f) j++; s.round = j; }
                }
                else s.wallAhead = false;
            }
            if (s.wallAhead)
            {
                int j = Mathf.Clamp(s.round, s.at, s.path.Count - 1); s.finding = true;
                int f = Find(s, Start(p.pos, lift), s.path[j], 1.2f, lift, 5000, out var w);
                if (f == 0) { Hover(p, sp, dt); return 0; }
                s.finding = false; s.wallAhead = false;
                if (f == 1) { s.path.RemoveRange(s.at, j - s.at + 1); s.path.InsertRange(s.at, w); s.direct = false; s.directAt = Time.time + 1.5f; s.feelAt = Time.time + 0.6f; }
                else { s.fails++; if (s.fails >= 2) { s.why = "no way round"; return 2; } s.path = null; s.planAt = Time.time + 1f; }
                Hover(p, sp, dt); return 0;
            }
            int went = Along(p, sp, s, s.path, pace, 0f, false, dt);
            if (went == 2)
            {
                // a door on the way will not open: another way if there is one (over the floors, it is a wall now)
                Bar(h, p, s); s.path = null; s.direct = false; s.directAt = Time.time + 1.5f; s.planAt = 0; s.fails++; s.why = "a door";
                if (s.fails >= 4) return 2;
                return 0;
            }
            if (went == 1)
            {
                s.path = null;
                if (last && Flat(goal - p.pos) < within + 1.5f) return 1;
                if (!last && Flat(aim - p.pos) < 2.5f) { s.stage++; s.direct = false; s.fails = 0; return 0; }
                s.fails++; if (s.fails >= 3) { s.why = "the way ends short"; return 2; }
            }
            return 0;
        }
        static bool Mapped(Vector3 a, Vector3 b, out List<Vector3> corners)
        {
            corners = null; var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(a, b, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete || path.corners.Length == 0) return false;
            corners = path.corners.ToList(); return true;
        }

        // ------------------------------------------------------------------ every frame

        static Transform Target(Hunt h, NetGame net)
        {
            var t = net.TransformOfPlayer((byte)h.who);
            return t != null && t.gameObject.activeInHierarchy ? t : null;
        }

        void HuntsTick(FirstPersonController me, NetGame net, float dt)
        {
            HookNet(net);
            for (int k = Hunts.Count - 1; k >= 0; k--)
            {
                var h = Hunts[k]; Fill(h);
                if (h.on.Count == 0) { End(h); continue; }
                ShutTick(h);
                // (a player who has left the game can't be found or watched)
                if (!NpcDoc.IsPerson(h.who) && !net.Others.Any(o => o != null && o.id == h.who))
                {
                    h.gone += dt;
                    if (h.gone > 6f) { UI.Toasts.Tell("paw", $"{h.name} is not here anymore", $"{Group(h.on)} {(h.on.Count == 1 ? "is" : "are")} coming home.", "pethunt", 6f); End(h); continue; }
                }
                else h.gone = 0;
                var t = Target(h, net); bool seen = t != null && h.SeenNow;
                if (seen && !h.found) { Found(h); if (h.after == AfterBack) { BackNow(h); continue; } }
                if (!h.found)
                {
                    if (Time.time - h.began > FindLimit)
                    {
                        Debug.Log($"[Pets] {h.name} not found after {Time.time - h.began:0} s: they come home");
                        UI.Toasts.Tell("paw", $"{Group(h.on)} couldn't find {h.name}", (h.on.Count == 1 ? "It is" : "They are") + " coming home.", "pethunt", 7f);
                        End(h);
                    }
                    continue;
                }
                // ---- found: the waypoint is where they are while one of them sees them, and stays where they were last seen
                if (h.mark != null && !UI.Waypoints.All.Contains(h.mark)) h.mark = null;      // (I took it away myself)
                if (seen)
                {
                    if (h.lostSaid)
                    {
                        h.lostSaid = false; if (h.mark == null) h.mark = UI.Waypoints.Watched(h.name, h.seenAt);
                        UI.Toasts.Tell("paw", $"{(h.seer != null ? h.seer.name : Group(h.on))} has {h.name} in sight again", Cap(At(UI.Waypoints.Where(h.seenAt))) + ".", "pethunt", 5f);
                        foreach (var p in h.on) if (p.scout != null) { p.scout.goal = null; Begin(p.scout); }
                        PhoneChanged();
                    }
                    // (where they were really seen, not where they are; and with "keep updated" off, where they were found)
                    if (h.mark != null) { if (h.keep) { h.mark.spot = h.Where; h.mark.name = h.name; } else { h.mark.spot = h.foundAt; h.mark.name = h.name + " (found here)"; } }
                }
                else
                {
                    if (h.mark != null) { if (h.keep) { h.mark.spot = h.seenAt; h.mark.name = h.name + " (last seen here)"; } else { h.mark.spot = h.foundAt; h.mark.name = h.name + " (found here)"; } }
                    if (!h.lostSaid && Time.time - h.seenTime > 25f)
                    {
                        h.lostSaid = true; MakePlaces(h, h.seenAt, 170f);
                        UI.Toasts.Tell("paw", $"{Group(h.on)} lost sight of {h.name}", "The waypoint stays where they were last seen. " + (h.on.Count == 1 ? "It waits" : "They wait") + " there and " + (h.on.Count == 1 ? "looks" : "look") + " around.", "pethunt", 7f);
                        PhoneChanged();
                    }
                }
                // ---- where they gather: on the person while they are out of doors (or one of them is in there with them), else
                //      where they were last out in the open (birds wait outside a house, they don't go in through its walls)
                var f = h.near; f.skip = t; f.aloft = 0; f.aboard = false; f.strict = true;
                if (seen && h.Fresh)
                {
                    float tall = Mathf.Clamp(t.lossyScale.y, 0.3f, 3f); var at = h.Where;
                    bool roofed = !Sky(at + Vector3.up * 1.7f * tall), beside = h.seer != null && !h.seerOut && (h.seer.pos - at).sqrMagnitude < 14f * 14f;
                    if (!roofed || beside) Put(f, at, at + Vector3.up * 1.5f * tall, dt, h.hasFocus);
                    else if (!h.hasFocus && h.seer != null) { var under = FloorAt(h.seer.pos + Vector3.up * 0.3f, 60f, out var fl) ? fl.point : h.seer.pos; Put(f, under, under + Vector3.up * 1.5f, dt, false); }
                    else { f.speed = 0; f.vel = Vector3.zero; }
                    h.hasFocus = true;
                }
                else { f.speed = 0; f.vel = Vector3.zero; }
                bool birds = false; foreach (var p in h.on) { var sp = Species.Get(p.species); if (sp != null && Perches(sp)) { birds = true; break; } }
                Look(f, birds, dt);
            }
        }
        static void Put(Focus f, Vector3 feet, Vector3 head, float dt, bool had)
        {
            var went = had ? (feet - f.feet) / Mathf.Max(dt, 1e-4f) : Vector3.zero; if (went.sqrMagnitude > 40f * 40f) went = Vector3.zero;
            f.vel = Vector3.Lerp(f.vel, went, 1f - Mathf.Exp(-6f * dt)); f.speed = Mathf.Lerp(f.speed, went.magnitude, 1f - Mathf.Exp(-6f * dt));
            f.feet = feet; f.head = head;
            if (f.trail.Count == 0 || (f.trail[f.trail.Count - 1] - feet).sqrMagnitude > 0.3f * 0.3f) { f.trail.Add(feet); if (f.trail.Count > 320) f.trail.RemoveRange(0, 80); }
        }

        void Found(Hunt h)
        {
            h.found = true; h.finder = h.seer != null ? h.seer.name : Group(h.on); h.lostSaid = false; h.foundAt = h.seenAt;
            string where = UI.Waypoints.Where(h.seenAt);
            Debug.Log($"[Pets] {h.finder} found {h.name} at {h.seenAt} ({where}) after {Time.time - h.began:0} s");
            foreach (var p in h.on) if (p.scout != null) { p.scout.goal = null; Begin(p.scout); }
            if (h.after == AfterBack) { PhoneChanged(); return; }      // (they only say where, and come back: BackNow)
            h.mark = UI.Waypoints.Watched(h.name, h.seenAt);
            UI.Toasts.Tell("paw", $"{h.finder} found {h.name}", Cap(At(where)) + (h.keep ? ". A waypoint is on them, kept for as long as they are watched." : ". A waypoint marks where."), "pethunt", 8f);
            TellThem(h, true); PhoneChanged();
        }

        /// <summary>Looking: can it see them from where it is? (One that waits shut in looks too: they may come to it.)</summary>
        void HuntLook(Hunt h, Pet p, Species sp, Scout s, int i, Transform t)
        {
            if (t == null || Time.time <= s.lookAt) return;
            // (while it watches them it looks often, so the waypoint keeps up with them; searching, a few times a second)
            s.lookAt = Time.time + (h.found ? 0.12f : 0.3f) + 0.02f * (i % 6);
            if (!Sees(p, sp, t)) return;
            var at = t.position; float gap = Time.time - h.seenTime;
            if (gap > 0.6f) h.seenVel = Vector3.zero; else if (gap > 1e-3f) h.seenVel = Vector3.Lerp(h.seenVel, Vector3.ClampMagnitude((at - h.seenAt) / gap, 40f), 0.5f);
            h.seenTime = Time.time; h.seenAt = at; h.seenFrom = Eye(p, sp); h.seer = p; h.seerOut = Sky(p.pos + Vector3.up * 0.35f);
        }

        /// <summary>One of mine that is out: looking, watching, or on its way home.</summary>
        void HuntStep(FirstPersonController me, Pet p, Species sp, int i, float dt)
        {
            var s = p.scout; var h = p.hunt; bool flier = Perches(sp); p.body.lookAt = null;
            // ---- no search: coming to me, going home, going to where it is to wait (Pets.Orders.cs)
            if (s.mode != Searching || h == null) { Errand(me, p, sp, i, dt); return; }
            var net = NetGame.Instance; var t = Target(h, net); int rank = h.on.IndexOf(p); if (rank < 0) rank = 0;
            HuntLook(h, p, sp, s, i, t);
            // (told to make noise: all it can, once it is by them)
            p.rowdy = h.noise && h.found && t != null && Flat(p.pos - h.Where) < 34f;
            if (t != null && h.found) p.body.lookAt = h.Where + Vector3.up * 1.4f * Mathf.Clamp(t.lossyScale.y, 0.3f, 3f);
            // ---- found: with them. Lost again: two keep watch where they were last seen, the others look about near there
            if (h.found && (!h.lostSaid || rank < 2)) { Stalk(h, p, sp, s, i, rank, dt); return; }
            if (p.bird != null && p.bird.mode != Following) { p.bird.mode = Following; p.bird.lost = 0; }
            Search(h, p, sp, s, flier, dt);
        }

        void Search(Hunt h, Pet p, Species sp, Scout s, bool flier, float dt)
        {
            if (s.goal == null || s.goal.seen)
            {
                s.goal = Pick(h, p, flier); Begin(s);
                if (s.goal == null) { Circle(p, sp, s, dt); return; }
                s.goal.by = p;
                if (Trace) Debug.Log($"[Pets] {p.name} at {p.pos} goes to look at {s.goal.at} ({Flat(s.goal.at - p.pos):0} m{(s.goal.people ? ", a place people are" : "")})");
            }
            float see = flier ? 45f : 16f;
            int r = Go(h, p, sp, s, s.goal.at + (flier ? Vector3.up * 10f : Vector3.zero), see, flier ? sp.fly * 1.2f : Mathf.Max(sp.walk * 2f, sp.run * 0.8f), dt, true);
            if (ShutOrFreed(h, p, s, r, flier)) return;
            if (r != 0 && Trace) Debug.Log($"[Pets] {p.name} {(r == 1 ? "has looked there" : "can't get there (" + s.why + ")")}: now at {p.pos}");
            if (r != 0) { s.goal.seen = true; s.goal = null; }
            // (whatever it passes on its way has been looked at too)
            if (Time.time > s.sweepAt && s.goal != null && Abroad(s, flier)) { s.sweepAt = Time.time + 0.7f; foreach (var q in h.places) if (!q.seen && Flat(q.at - p.pos) < see) q.seen = true; }
        }

        /// <summary>Nowhere to go just now: a bird flies a slow circle where it is, another animal stands and looks about.</summary>
        void Circle(Pet p, Species sp, Scout s, float dt)
        {
            if (!Perches(sp)) { p.state = Creature.Idle; p.still += dt; return; }
            var b = p.bird ?? (p.bird = new Bird()); s.circle += dt * 0.6f;
            var want = new Vector3(Mathf.Cos(s.circle), 0, Mathf.Sin(s.circle)) * 3f;
            b.vel = Vector3.MoveTowards(b.vel, want, 8f * dt); p.pos += b.vel * dt;
            p.yaw = Mathf.MoveTowardsAngle(p.yaw, Mathf.Atan2(b.vel.x, b.vel.z) * Mathf.Rad2Deg, 300f * dt); p.state = Creature.Fly;
        }

        /// <summary>After a step of going somewhere: is it shut in (then it waits), or has one that was looking for a way
        /// out again got one (then the others that wait look at once)?</summary>
        bool ShutOrFreed(Hunt h, Pet p, Scout s, int r, bool flier)
        {
            if (r == 2 && s.shut) { ShutIn(h, p); return true; }
            if (s.trying && (r == 1 || (s.begun && !s.finding && (flier || s.path != null)))) Freed(h, p);
            return false;
        }

        /// <summary>No way out of where it is (every door on the way locked, or none): it stays on the search, and is
        /// simply with me meanwhile (Pets.Step); every few seconds one of those that wait looks again (HuntsTick), so
        /// they go by themselves as soon as a door is unlocked or opened. I am told once. (Until 2026-12-24 it was taken
        /// off the search for good, and had to be sent again.)</summary>
        void ShutIn(Hunt h, Pet p)
        {
            var s = p.scout; if (s == null) return;
            if (!s.shutTold)
            {
                Debug.Log($"[Pets] {p.name} can find no way out from {p.pos} ({s.why}): it waits, and looks again every few seconds");
                s.shutTold = true; h.shutNew.Add(p); if (h.shutNew.Count == 1) h.shutSayAt = Time.time + 1.2f;
            }
            string why = s.why; Begin(s); s.why = why; s.waiting = true; s.trying = false;
            if (p.bird != null) { p.bird.mode = Following; p.bird.lost = 0; }
            PhoneChanged();
        }

        void Freed(Hunt h, Pet p)
        {
            var s = p.scout; s.trying = false;
            if (s.shutTold)
            {
                s.shutTold = false; Debug.Log($"[Pets] {p.name} has a way out now, from {p.pos}");
                // (told that it was shut in: told that it is out. Not yet told: nothing to tell)
                if (!h.shutNew.Remove(p)) { h.freedNew.Add(p); if (h.freedNew.Count == 1) h.freedSayAt = Time.time + 1.5f; }
            }
            foreach (var q in h.on) if (q.scout != null && q.scout.waiting) { q.scout.waiting = false; q.scout.trying = true; Begin(q.scout); }
            PhoneChanged();
        }

        /// <summary>"Inky", "Inky and Soot", "Your crows" when it is all of them, "Three of your crows" when it is not.</summary>
        static string Some(Hunt h, List<Pet> list)
        {
            if (list.Count <= 2 || list.Count >= h.on.Count) return Group(list);
            var kinds = list.Select(p => p.species).Distinct().ToList(); var sp = kinds.Count == 1 ? Species.Get(kinds[0]) : null;
            string[] words = { "", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten", "Eleven", "Twelve" };
            return (list.Count < words.Length ? words[list.Count] : list.Count.ToString()) + " of your " + (sp != null ? sp.plural : "animals");
        }

        /// <summary>The ones that are shut in: one of them looks again every few seconds, in turn; and what I am told.</summary>
        void ShutTick(Hunt h)
        {
            if (Time.time > h.tryAt)
            {
                h.tryAt = Time.time + 5f; int n = h.on.Count;
                for (int q = 0; q < n; q++)
                {
                    var w = h.on[(h.tryNext + q) % n]; if (w.scout == null || !w.scout.waiting) continue;
                    w.scout.waiting = false; w.scout.trying = true; Begin(w.scout); h.tryNext = (h.tryNext + q + 1) % n; break;
                }
            }
            if (h.shutNew.Count > 0 && Time.time > h.shutSayAt)
            {
                bool one = h.shutNew.Count == 1;
                UI.Toasts.Tell("paw", $"{Some(h, h.shutNew)} can't get out", $"There is no open way out for {(one ? "it" : "them")}. {(one ? "It sets" : "They set")} off as soon as there is one: unlock or open a door.", "petshut", 8f);
                h.shutNew.Clear();
            }
            if (h.freedNew.Count > 0 && Time.time > h.freedSayAt)
            {
                bool one = h.freedNew.Count == 1;
                UI.Toasts.Tell("paw", $"{Some(h, h.freedNew)} found a way out", $"{(one ? "It is" : "They are")} off to {(h.found ? "join the watch on" : "find")} {h.name}.", "petshut", 6f);
                h.freedNew.Clear();
            }
        }

        void Stalk(Hunt h, Pet p, Species sp, Scout s, int i, int rank, float dt)
        {
            var f = h.near;
            if (Perches(sp))
            {
                var b = p.bird ?? (p.bird = new Bird()); var over = f.head + Vector3.up * (3f + f.upBy); float flat = Flat(over - p.pos);
                if (!s.reach && Time.time > s.restUntil && (flat > f.leave + 7f || (b.mode == Following && b.lost > 5f && flat > 6f + f.outBy))) { s.reach = true; Begin(s); b.mode = Following; }
                if (s.reach)
                {
                    int r = Go(h, p, sp, s, over, Mathf.Max(9f, f.outBy + 6f), sp.fly * 1.15f, dt);
                    if (ShutOrFreed(h, p, s, r, true)) return;
                    if (r != 0) { s.reach = false; b.lost = 0; Begin(s); if (r == 2) s.restUntil = Time.time + 5f; }
                    return;
                }
                BirdStep(f, p, sp, i, dt); return;
            }
            // ---- on foot, behind them on the way they came, sitting while they stand: right beside them (Follow), or
            //      hanging well back (Stalk)
            bool close = h.after == AfterFollow;
            float back = close ? 1.0f + 0.5f * rank : 9f + 2.2f * rank; var want = f.feet; float gone = 0; var at = f.feet;
            for (int k = f.trail.Count - 1; k >= 0 && gone < back; k--) { float d = Vector3.Distance(at, f.trail[k]); if (gone + d >= back) { want = Vector3.Lerp(at, f.trail[k], (back - gone) / Mathf.Max(d, 1e-4f)); gone = back; break; } gone += d; at = f.trail[k]; want = at; }
            if (gone < back * 0.5f)
            {
                // (they have not gone far enough to be behind them on their way: off to one side, as far as there is
                // open floor that way, and never the far side of a wall from them)
                want = f.feet; bool got = false;
                for (int k = 0; k < 6 && !got; k++)
                    for (float off = back; off >= (close ? 0.8f : 3f) && !got; off *= 0.6f)
                    {
                        var q = f.feet + Quaternion.Euler(0, rank * 97f + 40f + k * 60f, 0) * Vector3.forward * off;
                        if (!Wall(f.feet + Vector3.up * 0.3f, q + Vector3.up * 0.3f)) { want = q; got = true; }
                    }
            }
            float far = Flat(want - p.pos);
            if (!s.reach && far > (close ? 1.0f : 3f) && Time.time > s.restUntil) { s.reach = true; Begin(s); }
            if (s.reach)
            {
                int r = Go(h, p, sp, s, want, 0.4f, Mathf.Clamp(far * 1.5f, sp.walk, sp.run), dt);
                if (ShutOrFreed(h, p, s, r, false)) return;
                if (r != 0) { s.reach = false; Begin(s); if (r == 2) { s.restUntil = Time.time + 4f; if (Trace) Debug.Log($"[Pets] {p.name} can't get to them just now ({s.why}): at {p.pos}"); } }
                return;
            }
            p.still += dt;
            var to = f.feet - p.pos; to.y = 0;
            if (to.sqrMagnitude > 0.01f) p.yaw = Mathf.SmoothDampAngle(p.yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, ref p.spin, 0.25f, 220f, dt);
            p.state = p.still > 1.5f && !sp.bird && !sp.hog ? Creature.Sit : Creature.Idle;
        }

        // ------------------------------------------------------------------ telling the person

        [Serializable] class Watch { public string text; public int npc = -1; public bool on; }
        NetGame _hookedNet;
        void HookNet(NetGame net)
        {
            if (_hookedNet == net) return; _hookedNet = net;
            net.EnvelopeReceived += (from, kind, header, data) =>
            {
                if (kind != "petwatch" || from == net.MyId) return;
                Watch w; try { w = JsonUtility.FromJson<Watch>(header); } catch { return; }
                if (w == null || string.IsNullOrWhiteSpace(w.text)) return;
                string text = w.text.Length > 160 ? w.text.Substring(0, 160) : w.text;
                if (w.npc >= 0) { if (Kitchen.Decides) { var n = Npc.ByNum(w.npc); if (n != null) n.Told(text); } return; }
                ToldWatched(text, w.on);
            };
        }
        /// <summary>For tests: what I was last told about being watched.</summary>
        public static string LastTold { get; private set; }
        static void ToldWatched(string text, bool on)
        {
            LastTold = text; Debug.Log("[Pets] told: " + text);
            UI.Toasts.Tell("paw", on ? "You are being watched" : "They have gone", text, "petwatch", 7f);
            var ai = Together.AI.AiAgent.Instance;
            if (ai != null) ai.Notice(text + (on ? " (They are real animals, near you now. They follow you and show their owner where you are.)" : ""));
        }
        /// <summary>The person found is told (her answer), and told again when the animals leave them.</summary>
        void TellThem(Hunt h, bool on, bool seenOnly = false)
        {
            var net = NetGame.Instance; if (net == null) return; Fill(h); if (h.on.Count == 0) return;
            string who = Whose(string.IsNullOrWhiteSpace(net.playerName) ? "Somebody" : net.playerName, h.on), text = seenOnly ? $"{who} {(h.on.Count == 1 ? "has" : "have")} seen you, and gone back to say where you are." : on ? $"{who} {(h.on.Count == 1 ? "is" : "are")} watching you." : $"{who} {(h.on.Count == 1 ? "has" : "have")} stopped watching you.";
            h.told = on;
            if (NpcDoc.IsPerson(h.who))
            {
                if (Kitchen.Decides) { var n = Npc.ByNum(h.who); if (n != null) n.Told(text); }
                else if (net.InRoom) net.SendEnvelope(RelayProtocol.HostId, "petwatch", JsonUtility.ToJson(new Watch { text = text, npc = h.who, on = on }));
                return;
            }
            if (net.InRoom) net.SendEnvelope((byte)h.who, "petwatch", JsonUtility.ToJson(new Watch { text = text, on = on }));
        }
    }
}
