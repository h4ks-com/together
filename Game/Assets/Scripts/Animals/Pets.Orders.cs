using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using Together.World;
using UnityEngine;

namespace Together.Animals
{
    /// <summary>
    /// Orders for my pets, from the Pets app. Her words, 2026-12-24: "also the pets app sucks, a massive list of something
    /// to painstakingly scroll through, and what a lack of options. how can I send one or more pets home? how can I select
    /// all dogs? how can I select all who are already at home? how can I do anything, options to follow/stalk, keep
    /// waypoint updated, options to make lots of noise around them."
    /// Three orders for any number of pets at once: Come to me, Go home, Wait here. Each pet goes by a real way, as one
    /// sent to find somebody does (Pets.Find.cs): out by the doors that open, along the streets, in at the gate, never
    /// through a wall or a locked door. One with no way out waits where it is, says so once, and sets off by itself as
    /// soon as there is a way.
    /// Home is my own house in my own world. Her answer: once home they "stay in and around the house as they please"
    /// until she calls them (Pets.Home.cs). In a friend's world a pet sent home leaves that world, and one that is at
    /// home is not there to be called.
    /// </summary>
    public partial class Pets
    {
        public const int GoingHome = 3, ToWait = 4;
        /// <summary>For tests: how long an errand may take before the pet is simply put where it was going (seconds; 0: by how far it is).</summary>
        public static float ErrandLimit;

        List<Pet> Picked(IEnumerable<int> which) => (which ?? Enumerable.Empty<int>()).Distinct().Where(i => i >= 0 && i < Mine.Count).Select(i => Mine[i]).ToList();
        static string Is(List<Pet> l) => l.Count == 1 ? "is" : "are";
        /// <summary>"Inky", "Inky and Soot", "Inky, Soot and Jet", and from four on "Your crows" / "Your animals" / "4 of your crows".</summary>
        static string Named(List<Pet> list)
        {
            if (list.Count <= 2) return Group(list);
            if (list.Count == 3) return $"{list[0].name}, {list[1].name} and {list[2].name}";
            var kinds = list.Select(p => p.species).Distinct().ToList(); var sp = kinds.Count == 1 ? Species.Get(kinds[0]) : null;
            int ofKind = sp != null ? Mine.Count(p => p.species == sp.id) : Mine.Count;
            return list.Count >= ofKind ? "Your " + (sp != null ? sp.plural : "animals") : $"{list.Count} of your " + (sp != null ? sp.plural : "animals");
        }
        static string Elsewhere(List<Pet> cant) => cant.Count == 0 ? "" : $" {Named(cant)} {Is(cant)} in another world and can't hear you from here.";

        // ------------------------------------------------------------------ what the Pets app shows

        /// <summary>The orders the app offers for the pets picked (their names in the bridge's "order"), in the order
        /// they are shown. The app draws what is here: it has no list of its own.</summary>
        public static readonly (string id, string name)[] Orders = { ("come", "Come to me"), ("home", "Go home"), ("wait", "Wait here") };
        /// <summary>What pets sent after somebody can do when they have found them, in her words: Follow, "right
        /// beside them in plain view"; Stalk, "hanging back, up high, out of the way". Come back is my own.</summary>
        public static readonly (int v, string name, string line)[] Afters =
        {
            (AfterFollow, "Follow", "They keep right beside them, in plain view."),
            (AfterStalk, "Stalk", "They hang back, up high and out of the way."),
            (AfterBack, "Come back", "They come back to you. A waypoint marks where they were seen."),
        };

        /// <summary>A pet's place in a few words, for its tile.</summary>
        public static string ShortOf(Pet p)
        {
            var s = p.scout;
            if (p.away || s == null) return p.home ? "At home" : p.stay ? "Waiting" : "With you";
            if (s.waiting || s.shutTold) return "Shut in"; if (SeaSaid(p) is string sea) return sea; if (BelowSaid(p) is string below) return below;
            if (s.mode == GoingHome) return "Going home";
            if (s.mode == ToWait) return "Coming to wait";
            if (s.mode == Homing || p.hunt == null) return "Coming to you";
            var h = p.hunt;
            return !h.found ? "Finding " + h.name : h.SeenNow ? (h.after == AfterFollow ? "Following " : "Stalking ") + h.name : "Lost " + h.name;
        }
        /// <summary>What colour its tile's mark is, in a word: "with", "home", "wait", "look" (out looking), "on"
        /// (with the one it found), "move" (on its way somewhere), "bad" (shut in, or lost sight), "away".</summary>
        public static string ToneOf(Pet p)
        {
            if (p.away) return "away";
            var s = p.scout;
            if (s == null) return p.home ? "home" : p.stay ? "wait" : "with";
            if (s.waiting || s.shutTold) return "bad";
            if (s.mode != Searching || p.hunt == null) return "move";
            return !p.hunt.found ? "look" : p.hunt.SeenNow ? "on" : "bad";
        }

        static string Family(Species sp) => sp == null ? "animal" : sp.dog ? "dog" : sp.cat ? "cat" : sp.bird ? "bird" : sp.id;
        static string FamilyWord(string family) => family == "dog" ? "dogs" : family == "cat" ? "cats" : family == "bird" ? "birds" : null;

        /// <summary>The pick buttons of the Pets app, made from the pets I have and where they are just now. Her words:
        /// "how can I select all dogs? how can I select all who are already at home?" Row 0, what they are: all of
        /// them; each family (dogs, cats, birds; any other kind is a family of its own) when there is more than one
        /// family; and each kind in a family that has several. Row 1, where they are: with me, at home, waiting, out
        /// after somebody, on the way somewhere, in another world: each only while some are.</summary>
        public static List<(string key, string label, int row, List<int> which)> Groups()
        {
            var l = new List<(string, string, int, List<int>)>(); var mine = Mine; if (mine.Count == 0) return l;
            l.Add(("all", "All", 0, Enumerable.Range(0, mine.Count).ToList()));
            var fams = new List<string>();
            foreach (var p in mine) { string f = Family(Species.Get(p.species)); if (!fams.Contains(f)) fams.Add(f); }
            foreach (var f in fams)
            {
                var idx = Enumerable.Range(0, mine.Count).Where(i => Family(Species.Get(mine[i].species)) == f).ToList();
                var kinds = idx.Select(i => mine[i].species).Distinct().ToList(); string word = FamilyWord(f);
                string plural = Species.Get(kinds[0])?.plural ?? kinds[0];
                // (one kind in it: by its own name, "Crows"; unless that ends in the family's, "village dogs": "Dogs")
                if (fams.Count > 1) l.Add(("family:" + f, Cap(kinds.Count > 1 || word == null || plural.EndsWith(word) ? word ?? plural : plural), 0, idx));
                if (kinds.Count > 1) foreach (var k in kinds) l.Add(("kind:" + k, Cap(Species.Get(k)?.plural ?? k), 0, idx.Where(i => mine[i].species == k).ToList()));
            }
            foreach (var (state, label) in new[] { ("with", "With you"), ("home", "At home"), ("wait", "Waiting"), ("out", "Out"), ("way", "On the way"), ("away", "In another world") })
            {
                var idx = Enumerable.Range(0, mine.Count).Where(i => StateOf(mine[i]) == state).ToList();
                if (idx.Count > 0) l.Add(("where:" + state, label, 1, idx));
            }
            return l;
        }

        /// <summary>For tests: is this spot on my own plot?</summary>
        public static bool OnMyPlot(Vector3 world) => AtHome(world);
        /// <summary>Is this spot on my own plot (the house and its garden)?</summary>
        static bool AtHome(Vector3 world)
        {
            var p = PlanDoc.Plan(world); var h = StreetDoc.Home;
            return p.x > Mathf.Min(h.x0, h.x1) && p.x < Mathf.Max(h.x0, h.x1) && p.y > Mathf.Min(h.y0, h.y1) && p.y < Mathf.Max(h.y0, h.y1);
        }

        /// <summary>Off whatever it was doing (a search, an errand), with nothing new to do yet.</summary>
        void Unbusy(Pet p)
        {
            Drop(p, false); p.scout = null; p.roam = null; _shutNew.Remove(p);
            if (p.bird != null) { p.bird.mode = Following; p.bird.lost = 0; }
        }

        /// <summary>These pets come to me, from wherever they are: off a search, from home, from where they wait.</summary>
        public string Come(IEnumerable<int> which)
        {
            var me = Media.Radio.LocalPlayer(); if (NetGame.Instance == null || me == null) return "The game isn't up yet.";
            var list = Picked(which); if (list.Count == 0) return "Pick the pets first.";
            var coming = new List<Pet>(); var here = new List<Pet>(); var cant = new List<Pet>();
            foreach (var p in list)
            {
                if (p.away) { cant.Add(p); continue; }
                bool with = p.scout == null && !p.stay && !p.home;
                if (with) { here.Add(p); continue; }
                Vector3? side = p.stay ? p.stayAt : (Vector3?)null;
                Unbusy(p); p.stay = false; p.stayIn = ""; p.stayAt = Vector3.zero; p.home = false;
                // (right by me with nothing between: it is simply with me again. Else it comes by a real way)
                var to = me.transform.position - p.pos;
                if (p.body != null && (Flat(to) > 5f || Mathf.Abs(to.y) > 2.2f || Wall(p.pos + Vector3.up * 0.3f, me.HeadPoint)))
                    p.scout = new Scout { mode = Homing, homeAt = Time.time, was = p.pos, wasAt = Time.time, side = side };
                coming.Add(p);
            }
            if (coming.Count > 0) { Debug.Log($"[Pets] called to me: {string.Join(", ", coming.Select(p => p.name))}"); Touch(); }
            string said = coming.Count > 0 ? $"{Named(coming)} {Is(coming)} coming to you." : here.Count > 0 ? $"{Named(here)} {Is(here)} with you already." : "";
            return (said + Elsewhere(cant)).Trim();
        }

        /// <summary>These pets go home, and live there as they please until I call them.</summary>
        public string GoHome(IEnumerable<int> which)
        {
            var me = Media.Radio.LocalPlayer(); if (NetGame.Instance == null || me == null) return "The game isn't up yet.";
            var list = Picked(which); if (list.Count == 0) return "Pick the pets first.";
            var going = new List<Pet>(); var there = new List<Pet>(); var already = new List<Pet>(); var cant = new List<Pet>();
            foreach (var p in list)
            {
                if (p.away) { cant.Add(p); continue; }
                if (p.home && (p.scout == null || p.scout.mode == GoingHome)) { already.Add(p); continue; }
                Vector3? side = p.stay ? p.stayAt : (Vector3?)null;
                Unbusy(p); p.stay = false; p.stayIn = ""; p.stayAt = Vector3.zero; p.home = true;
                // (one that is on my plot already is at home: no journey)
                if (_world != "mine" || !AtHome(p.pos)) { p.scout = new Scout { mode = GoingHome, homeAt = Time.time, was = p.pos, wasAt = Time.time, side = side }; going.Add(p); }
                else there.Add(p);
            }
            if (going.Count + there.Count > 0) { Debug.Log($"[Pets] sent home: on the way {string.Join(", ", going.Select(p => p.name))}; there already {string.Join(", ", there.Select(p => p.name))}"); Touch(); }
            string said = going.Count > 0 ? $"{Named(going)} {Is(going)} going home{(_world != "mine" ? ", to your own world" : "")}." : "";
            if (there.Count > 0) said += $" {Named(there)} {Is(there)} at home here, and free to wander.";
            if (going.Count + there.Count == 0 && already.Count > 0) said = $"{Named(already)} {Is(already)} at home already, or on the way.";
            return (said + Elsewhere(cant)).Trim();
        }

        /// <summary>These pets wait: the ones with me where they are, the others come to where I stand and wait there.</summary>
        public string WaitHere(IEnumerable<int> which)
        {
            var me = Media.Radio.LocalPlayer(); if (NetGame.Instance == null || me == null) return "The game isn't up yet.";
            var list = Picked(which); if (list.Count == 0) return "Pick the pets first.";
            var here = new List<Pet>(); var coming = new List<Pet>(); var cant = new List<Pet>(); int k = 0;
            var spot = me.transform.position; var head = me.HeadPoint;
            if (FloorAt(spot + Vector3.up * 0.5f, 60f, out var under)) spot = under.point;      // (in the air: they wait on the ground under me)
            foreach (var p in list)
            {
                if (p.away) { cant.Add(p); continue; }
                var sp = Species.Get(p.species); bool flier = sp != null && Perches(sp);
                bool with = p.scout == null && !p.stay && !p.home;
                // (one that waits right here already goes on waiting where it is)
                if (p.stay && p.scout == null && Flat(p.stayAt - spot) < 4f && Mathf.Abs(p.stayAt.y - spot.y) < 3f) { here.Add(p); continue; }
                Vector3? side = p.stay ? p.stayAt : (Vector3?)null;
                Unbusy(p); p.home = false; p.stay = true; p.stayIn = _world;
                if (with) { p.stayAt = p.pos; here.Add(p); continue; }
                p.stayAt = flier ? head + Vector3.up * 0.2f : WaitSpot(spot, k++);
                p.scout = new Scout { mode = ToWait, homeAt = Time.time, was = p.pos, wasAt = Time.time, side = side };
                coming.Add(p);
            }
            if (here.Count + coming.Count > 0) { Debug.Log($"[Pets] told to wait at {spot}: here {string.Join(", ", here.Select(p => p.name))}; coming {string.Join(", ", coming.Select(p => p.name))}"); Touch(); }
            string said = here.Count > 0 ? $"{Named(here)} wait{(here.Count == 1 ? "s" : "")} here." : "";
            if (coming.Count > 0) said += $" {Named(coming)} {Is(coming)} coming to wait here.";
            return (said + Elsewhere(cant)).Trim();
        }

        /// <summary>A place to wait near a spot for the k-th of several: a step off it, on floor, with nothing between.</summary>
        static Vector3 WaitSpot(Vector3 spot, int k)
        {
            for (int n = 0; n < 6; n++)
            {
                var q = spot + Quaternion.Euler(0, (k + n) * 72f + 20f, 0) * Vector3.forward * (0.7f + 0.28f * ((k + n) / 5));
                if (!FloorAt(q + Vector3.up * 0.5f, 1.3f, out var fl) || fl.normal.y < 0.6f || Mathf.Abs(fl.point.y - spot.y) > 0.45f) continue;
                if (Wall(spot + Vector3.up * 0.3f, fl.point + Vector3.up * 0.3f) || Solid(fl.point + Vector3.up * 0.45f, 0.12f)) continue;
                return fl.point;
            }
            return spot;
        }

        // ------------------------------------------------------------------ on its way

        /// <summary>One frame of an errand that is no search: coming to me, going home, going to where it is to wait.
        /// All the way on its own feet or wings. Too long on the way (a way that keeps failing), it is put there.</summary>
        void Errand(FirstPersonController me, Pet p, Species sp, int i, float dt)
        {
            var s = p.scout; bool flier = Perches(sp); p.body.lookAt = null;
            float pace = flier ? sp.fly * 1.15f : Mathf.Max(sp.walk * 2f, sp.run * 0.9f); Vector3 goal; float within;
            if (s.mode == GoingHome)
            {
                if (_world != "mine") { Leave(me, p, sp, s, flier, pace, dt); return; }
                if (Time.time < s.restUntil) { Hover(p, sp, dt); return; }
                if (!s.hasSpot)
                {
                    if (!HomeSpot(flier, out s.spot)) { Hover(p, sp, dt); return; }
                    s.hasSpot = true; Begin(s);
                }
                goal = flier ? s.spot + Vector3.up * 4f : s.spot; within = flier ? 14f : 1.2f;
            }
            else if (s.mode == ToWait) { goal = flier ? p.stayAt + Vector3.up * 1.5f : p.stayAt; within = flier ? 5f : 0.35f; }
            else { goal = flier ? me.HeadPoint + Vector3.up * 2f : me.transform.position; within = flier ? 20f : 5f; }
            if (s.limit <= 0f) s.limit = ErrandLimit > 0f ? ErrandLimit : Mathf.Max(240f, Flat(goal - p.pos) / Mathf.Max(0.5f, pace) * 1.6f + 40f);
            int r = Go(null, p, sp, s, goal, within, pace, dt);
            if (r == 2 && s.shut) { ErrandShut(p, s); return; }
            if (s.trying && (r == 1 || (s.begun && !s.finding && (flier || s.path != null)))) ErrandFreed(p, s);
            bool late = Time.time - s.homeAt > s.limit;
            if (r == 0 && !late) return;
            if (r != 1 && Trace) Debug.Log($"[Pets] {p.name} {(late ? "has been too long on its way" : "can't get there (" + s.why + ")")}: at {p.pos}");
            if (s.mode == GoingHome)
            {
                // (that spot can't be got to: another, a few times over; in the end it is put at home)
                if (r == 2 && !late) { s.tries++; s.hasSpot = false; Begin(s); if (s.tries % 4 == 0) s.restUntil = Time.time + 6f; return; }
                if (r != 1 && !AtHome(p.pos)) { Debug.Log($"[Pets] {p.name} found no way home in {s.limit:0} s: put there"); HomePlace(p, sp); }
                p.scout = null; p.roam = null;
            }
            else if (s.mode == ToWait)
            {
                if (r == 1) { if (!flier) p.stayAt = p.pos; }      // (where it has stopped is where it waits: no hop to the very spot)
                else if (late) { Debug.Log($"[Pets] {p.name} found no way to where it is to wait in {s.limit:0} s: put there"); p.pos = p.stayAt; }
                else p.stayAt = p.pos;      // (no way all the way: it waits as near as it got)
                p.scout = null; Save();
            }
            else p.scout = null;
            p.hunt = null; _shutNew.Remove(p);
            if (p.bird != null) { p.bird.mode = Following; p.bird.lost = 0; }
            PhoneChanged();
        }

        /// <summary>Sent home from a friend's world: it goes off (out by the gate of the plot it is in, or away from me),
        /// and once it is out of my sight, or well away, it is in my own world and not in this one.</summary>
        void Leave(FirstPersonController me, Pet p, Species sp, Scout s, bool flier, float pace, float dt)
        {
            if (!s.hasSpot)
            {
                Vector3 goal;
                if (!flier && YardAt(p.pos, out var gate, out _)) goal = gate;
                else
                {
                    var d = p.pos - me.transform.position; d.y = 0; d = d.sqrMagnitude > 0.01f ? d.normalized : Quaternion.Euler(0, p.yaw, 0) * Vector3.forward;
                    goal = p.pos + d * 70f;
                    if (flier) goal.y += 25f; else { float gy = Ground.Height(PlanDoc.Plan(goal)); if (!float.IsNaN(gy)) goal.y = gy; }
                }
                s.spot = goal; s.hasSpot = true; Begin(s);
            }
            int r = Go(null, p, sp, s, s.spot, flier ? 12f : 1.5f, pace, dt);
            if (r == 2 && s.shut) { ErrandShut(p, s); return; }
            if (s.trying && (r == 1 || (s.begun && !s.finding && (flier || s.path != null)))) ErrandFreed(p, s);
            float far = Flat(p.pos - me.transform.position);
            bool gone = r != 0 || Time.time - s.homeAt > 90f || far > 45f || (far > 20f && Wall(Eye(p, sp), me.HeadPoint, true, me.transform));
            if (!gone) return;
            Debug.Log($"[Pets] {p.name} has gone home to my own world ({far:0} m off)");
            p.scout = null; p.roam = null; _shutNew.Remove(p); PhoneChanged();
        }

        // ------------------------------------------------------------------ shut in on an errand

        readonly List<Pet> _shutNew = new List<Pet>(), _freedNew = new List<Pet>(); float _shutSayAt, _freedSayAt;

        /// <summary>No way out of where it is: it waits there, and looks again every few seconds.</summary>
        void ErrandShut(Pet p, Scout s)
        {
            if (!s.shutTold)
            {
                Debug.Log($"[Pets] {p.name} can find no way out from {p.pos} ({s.why}): it waits there, and looks again every few seconds");
                s.shutTold = true; if (!_shutNew.Contains(p)) _shutNew.Add(p); if (_shutNew.Count == 1) _shutSayAt = Time.time + 1.2f;
            }
            string why = s.why; Begin(s); s.why = why; s.waiting = true; s.trying = false; s.tryAt = Time.time + 5f; s.perch = null;
            if (p.bird != null) { p.bird.mode = Following; p.bird.lost = 0; }
            PhoneChanged();
        }
        void ErrandFreed(Pet p, Scout s)
        {
            s.trying = false; if (!s.shutTold) return;
            s.shutTold = false; Debug.Log($"[Pets] {p.name} has a way out now, from {p.pos}");
            if (!_shutNew.Remove(p)) { _freedNew.Add(p); if (_freedNew.Count == 1) _freedSayAt = Time.time + 1.5f; }
            PhoneChanged();
        }

        /// <summary>Shut in on an errand: it stays where it is (a bird up on something near), and looks for a way again in a while.</summary>
        void ErrandWait(Pet p, Species sp, float dt)
        {
            var s = p.scout; p.body.lookAt = null;
            if (Time.time > s.tryAt) { s.waiting = false; s.trying = true; Begin(s); if (p.bird != null) { p.bird.mode = Following; p.bird.lost = 0; } return; }
            if (!Perches(sp)) { p.still += dt; p.state = p.still > 1.5f && !sp.hog ? Creature.Sit : Creature.Idle; return; }
            var b = p.bird ?? (p.bird = new Bird());
            if (s.perch == null && Time.time > s.feelAt)
            {
                s.feelAt = Time.time + 0.4f;
                float floorY = FloorAt(p.pos + Vector3.up * 0.2f, 30f, out var fl) ? fl.point.y : p.pos.y - 1f;
                float roof = Physics.Raycast(p.pos + Vector3.up * 0.1f, Vector3.up, out var over, 6f, ~0, QueryTriggerInteraction.Ignore) ? over.point.y : float.PositiveInfinity;
                if (HighPlace(p.pos, floorY, p.pos + Vector3.up * 0.1f, !float.IsPositiveInfinity(roof), roof, 0.3f, null, 5f, out var at) && !Taken(p, at, 0.4f)) { s.perch = at; b.perch = at; b.mode = ToPerch; }
            }
            if (s.perch == null) { Hover(p, sp, dt); return; }
            var to = s.perch.Value - p.pos;
            if (to.sqrMagnitude < 0.07f * 0.07f) { p.pos = s.perch.Value; b.vel = Vector3.zero; b.mode = Perched; p.state = Creature.Idle; p.still += dt; return; }
            Wing(p, b, s.perch.Value + Vector3.up * (Flat(to) > 0.35f ? 0.3f : 0.01f), sp.fly * 0.6f, dt, true, Vector3.zero);
        }

        /// <summary>What I am told about the ones shut in on an errand, a few at a time.</summary>
        void ErrandsTick()
        {
            _shutNew.RemoveAll(p => p.scout == null || !Mine.Contains(p));
            if (_shutNew.Count > 0 && Time.time > _shutSayAt)
            {
                bool one = _shutNew.Count == 1;
                UI.Toasts.Tell("paw", $"{Named(_shutNew)} can't get out", $"There is no open way out for {(one ? "it" : "them")}. {(one ? "It sets" : "They set")} off as soon as there is one: unlock or open a door.", "petshut", 8f);
                _shutNew.Clear();
            }
            if (_freedNew.Count > 0 && Time.time > _freedSayAt)
            {
                bool one = _freedNew.Count == 1;
                UI.Toasts.Tell("paw", $"{Named(_freedNew)} found a way out", $"{(one ? "It is" : "They are")} on the way.", "petshut", 6f);
                _freedNew.Clear();
            }
        }
    }
}
