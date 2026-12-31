using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Cooking;
using UnityEngine;

namespace Together.Restaurant
{
    /// <summary>
    /// The street's people who work at a restaurant, doing its work for real (the host's game). A cook takes the
    /// orders in turn and cooks each as a player would, with the kitchen's own steps: the pot filled at the tap, things
    /// chopped, into the pan slowest first, the ring lit, stirred, plated; then the plate goes to the pass. A waiter
    /// carries plates from the pass to whoever ordered them (a player's cooking too), and whoever is idle washes up.
    /// With no waiter in, the cook carries; with no cook in, a waiter still serves what players cook.
    /// A restaurant with a cook at work opens by itself in its hours (a relaxed shift) and closes at closing time.
    /// None of it asks the AI anything.
    /// </summary>
    public class Staff : MonoBehaviour
    {
        static Restaurants R => Restaurants.Instance;
        Site site => R.site;

        string _openedBy;                    // the sign of a shift the staff opened themselves
        float _tickAt, _openTryAt, _noCookUntil;
        readonly Dictionary<Npc, (Coroutine job, float since, string what)> _task = new Dictionary<Npc, (Coroutine, float, string)>();
        readonly Dictionary<int, string> _cooking = new Dictionary<int, string>();     // diner → who is cooking for them
        readonly Dictionary<int, string> _ready = new Dictionary<int, string>();       // diner → their plate, waiting on the pass
        readonly HashSet<int> _serving = new HashSet<int>();
        readonly Dictionary<int, float> _servedAt = new Dictionary<int, float>();      // a plate was just put in front of them: they look at it before anything else is cooked
        readonly HashSet<string> _pans = new HashSet<string>(), _plates = new HashSet<string>();
        readonly Dictionary<string, Vector3> _plateHome = new Dictionary<string, Vector3>();
        readonly Dictionary<string, float> _refused = new Dictionary<string, float>();
        string _homesOf;
        int _passSlot;
        /// <summary>For a test: how many dishes the staff have cooked, served and washed up.</summary>
        public static int Cooked, Served, Washed, Opened;
        public static string LastJob;

        void Update()
        {
            using var tookHere = Hitches.Took("restaurants");
            if (!Kitchen.Decides || R == null || Time.time < _tickAt) return;
            _tickAt = Time.time + 0.5f;
            var r = R;
            if (r.shift == null) { StopAll(); TryOpen(); return; }
            if (r.site == null || r.site.plot == null) return;
            string place = "plot:" + r.site.plot.id;
            var staff = Npc.All.Where(n => n != null && n.who != null && n.who.work == place && NpcDoc.Jobs.AtRestaurant(n.who.job)).ToList();
            if (_openedBy == r.shift.signKey && !r.shift.closing && !staff.Any(n => n.who.job == NpcDoc.Jobs.Cook && n.OnShift && n.PlaceOpen))
            {
                Debug.Log($"[Staff] closing time at {r.site.name}");
                r.CloseShift("closing time"); _openedBy = null;
            }
            if (_homesOf != r.shift.signKey) { _homesOf = r.shift.signKey; _plateHome.Clear(); foreach (var v in Plates()) if (v.S.bits.Count == 0 && !v.S.dirty) _plateHome[v.Key] = v.transform.position; }
            var crew = staff.Where(n => n.OnShift && r.site.OnLand(n.Position, 1.5f)).ToList();
            foreach (var gone in _task.Keys.Where(n => n == null || !crew.Contains(n) || Time.time - _task[n].since > 420f).ToList()) Stop(gone);
            foreach (var d in _ready.Keys.Where(id => !r.diners.TryGetValue(id, out var x) || x == null || x.phase != Diner.Phase.Waiting).ToList()) { _plates.Remove(_ready[d]); _ready.Remove(d); }
            foreach (var n in crew)
            {
                n.StaffHold(6f);
                if (_task.ContainsKey(n) || !n.StaffFree) continue;
                var job = Next(n, crew, out string what);
                if (job != null) { LastJob = n.Name + ": " + what; _task[n] = (StartCoroutine(Run(n, job)), Time.time, what); }
            }
        }

        IEnumerator Run(Npc n, IEnumerator job) { yield return job; _task.Remove(n); }

        void Stop(Npc n)
        {
            if (_task.TryGetValue(n, out var t) && t.job != null) StopCoroutine(t.job);
            _task.Remove(n);
            if (n != null) { foreach (var k in _cooking.Where(c => c.Value == n.Name).Select(c => c.Key).ToList()) _cooking.Remove(k); }
        }

        void StopAll()
        {
            if (_task.Count == 0 && _cooking.Count == 0 && _ready.Count == 0 && _servedAt.Count == 0) return;
            foreach (var n in _task.Keys.ToList()) Stop(n);
            _cooking.Clear(); _ready.Clear(); _serving.Clear(); _servedAt.Clear(); _pans.Clear(); _plates.Clear(); _homesOf = null;
        }

        // ------------------------------------------------------------------ opening up

        /// <summary>No restaurant is open: one whose cook is at work in its hours opens.</summary>
        void TryOpen()
        {
            if (Time.time < _openTryAt) return;
            _openTryAt = Time.time + 3f;
            foreach (var n in Npc.All)
            {
                if (n == null || n.who == null || n.who.job != NpcDoc.Jobs.Cook || !n.OnShift || !n.PlaceOpen || !n.who.work.StartsWith("plot:")) continue;
                if (_refused.TryGetValue(n.who.work, out float until) && Time.time < until) continue;
                var plot = Street.Plot(n.who.work.Substring(5));
                if (plot == null || Street.PlotAt(PlanDoc.Plan(n.Position)) != plot) continue;
                var sign = Placed.All.Values.FirstOrDefault(p => p != null && p.gameObject.activeInHierarchy && p.catalogueId != null && p.catalogueId.StartsWith(Site.SignId) && Street.PlotAt(PlanDoc.Plan(p.transform.position)) == plot);
                if (sign == null) { _refused[n.who.work] = Time.time + 60f; Debug.Log($"[Staff] {n.Name} is in at {plot.name}, but it has no Open sign: it isn't a restaurant yet"); continue; }
                string said = R.OpenShift(sign.key, Shift.Relaxed, n.Name);
                if (R.shift == null) { _refused[n.who.work] = Time.time + 60f; Debug.Log($"[Staff] {n.Name} couldn't open {plot.name}: {said}"); continue; }
                R.shift.byStaff = true; _openedBy = sign.key; Opened++;
                Debug.Log($"[Staff] {n.Name} has opened {plot.name}");
                return;
            }
        }

        // ------------------------------------------------------------------ what to do next

        IEnumerator Next(Npc n, List<Npc> crew, out string what)
        {
            what = null;
            bool cook = n.who.job == NpcDoc.Jobs.Cook, waiterIn = crew.Any(x => x.who.job == NpcDoc.Jobs.Waiter);
            if (!cook || !waiterIn)
            {
                var (d, plate) = PlateToServe();
                if (d != null) { what = $"takes the {d.dish} to {d.dinerName}"; return Serve(n, d, plate); }
            }
            if (cook && Time.time > _noCookUntil)
            {
                var d = NextOrder();
                if (d != null) { what = $"cooks the {d.dish} for {d.dinerName}"; return CookFor(n, d); }
            }
            var dirty = Plates().FirstOrDefault(v => v.S.dirty && !_plates.Contains(v.Key) && !R.IsHeld(v.Key) && R.diners.Values.All(x => x == null || x.plateKey != v.Key));
            if (dirty != null) { what = "washes a plate"; return Wash(n, dirty); }
            return null;
        }

        IEnumerable<Vessel> Plates() => Vessel.All.Where(v => v != null && v.Key != null && v.gameObject.activeInHierarchy && v.kind == Vessel.Kind.Plate && site.OnLand(v.transform.position));

        IEnumerable<Diner> Hungry() => R.diners.Values.Where(d => d != null && d.phase == Diner.Phase.Waiting && d.dish != null && d.plateKey == null).OrderBy(d => d.id);

        bool AtASeat(Vector3 p) => site.seats.Any(s => { var f = p - s.place; f.y = 0; return f.magnitude < 0.4f && Mathf.Abs(p.y - s.table.topY) < 0.15f; });

        /// <summary>A plate that is somebody's order, cooked and not yet in front of them (the staff's own, or a player's
        /// left on a counter), and who it is for.</summary>
        (Diner, string) PlateToServe()
        {
            foreach (var d in Hungry())
            {
                if (_serving.Contains(d.id) || !d.Seated) continue;
                if (_ready.TryGetValue(d.id, out string mine) && Placed.All.TryGetValue(mine, out var p) && p != null) return (d, mine);
                foreach (var v in Vessel.All)
                {
                    if (v == null || v.Key == null || !v.Dishware || !v.gameObject.activeInHierarchy || v.S.bits.Count == 0 || !site.OnLand(v.transform.position)) continue;
                    if (_plates.Contains(v.Key) || _ready.ContainsValue(v.Key) || R.IsHeld(v.Key) || AtASeat(v.transform.position)) continue;
                    if (R.diners.Values.Any(x => x != null && x.plateKey == v.Key)) continue;
                    if (Menu.Judge(v.S, d.dish, out _, out _) != Menu.Verdict.Right) continue;
                    return (d, v.Key);
                }
            }
            return (null, null);
        }

        Diner NextOrder() => Hungry().FirstOrDefault(d => !_cooking.ContainsKey(d.id) && !_ready.ContainsKey(d.id) && !_serving.Contains(d.id) && !(_servedAt.TryGetValue(d.id, out float at) && Time.time - at < 12f));

        // ------------------------------------------------------------------ getting about, and carrying

        static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0; return Vector3.Distance(a, b); }

        IEnumerator Go(Npc n, Vector3 to, float within = 1.2f, float most = 45f)
        {
            if (Flat(n.Position, to) < within) yield break;
            if (!n.StaffGo(to)) yield break;
            float end = Time.time + most;
            yield return null;
            while (n != null && n.StaffWalking && Time.time < end) { n.StaffHold(6f); yield return null; }
        }

        void Move(string key, Vector3 to)
        {
            if (key == null || !Placed.All.TryGetValue(key, out var p) || p == null) return;
            HouseLayout.Apply(new HouseLayout.State { key = key, id = p.catalogueId, present = true, pos = to, rot = Quaternion.Euler(0, p.transform.eulerAngles.y, 0) }, true);
        }

        /// <summary>Walks somewhere with a plate in their hands (it goes along in front of them).</summary>
        IEnumerator Carry(Npc n, string key, Vector3 to, float within = 1.2f)
        {
            if (Flat(n.Position, to) >= within && n.StaffGo(to))
            {
                Kitchen.Fx("carry", key, null, n.who.num);      // (seen in both their hands, all the way)
                float end = Time.time + 45f, next = 0;
                yield return null;
                while (n != null && n.StaffWalking && Time.time < end)
                {
                    n.StaffHold(6f);
                    if (Time.time > next) { next = Time.time + 0.12f; Move(key, n.Position + n.transform.forward * 0.34f + Vector3.up * 1.02f * n.who.size); }
                    yield return null;
                }
                if (n != null) Kitchen.Fx("carried", key, null, n.who.num);
            }
        }

        Vector3 PassSlot()
        {
            int i = _passSlot++ % 6;
            var p = site.PassPoint;
            var along = Vector3.Cross(Vector3.up, site.outward).normalized;
            if (site.pass != null) { var b = site.pass.Bounds; along = b.size.x >= b.size.z ? Vector3.right : Vector3.forward; }
            return p + along * ((i % 3) - 1) * 0.30f + Vector3.up * (0.012f + 0.03f * (i / 3));
        }

        static void Empty(string key)
        {
            var s = Kitchen.Of(key);
            if (s == null) return;
            s.bits.Clear(); s.portions?.Clear(); s.dish = null; s.bites = s.bitesOf = 0; s.dirty = false; s.water = 0; s.method = ""; s.quality = 0;
            Kitchen.Touched(key);
        }

        Placed FindFood(string id) => Placed.All.Values.Where(p => p != null && p.gameObject.activeInHierarchy && p.catalogueId == "food_" + id && site.OnLand(p.transform.position)).OrderBy(p => p.key).FirstOrDefault();

        // ------------------------------------------------------------------ cooking an order

        IEnumerator CookFor(Npc n, Diner d)
        {
            var dish = Menu.Get(d.dish);
            if (dish == null) yield break;
            var pan = Vessel.All.FirstOrDefault(v => v != null && v.Key != null && v.gameObject.activeInHierarchy && site.OnLand(v.transform.position) && !_pans.Contains(v.Key) && v.S.bits.Count == 0 && !R.IsHeld(v.Key)
                && (dish.way == "fry" ? v.kind == Vessel.Kind.Pan : dish.way == "boil" ? v.kind == Vessel.Kind.Pot : v.kind == Vessel.Kind.Dish));
            var plate = Plates().Where(v => v.S.bits.Count == 0 && !v.S.dirty && !_plates.Contains(v.Key) && !R.IsHeld(v.Key) && !AtASeat(v.transform.position) && R.diners.Values.All(x => x == null || x.plateKey != v.Key))
                .OrderBy(v => v.transform.position.y).LastOrDefault();
            if (pan == null || plate == null)
            {
                _noCookUntil = Time.time + 6f;
                Debug.Log($"[Staff] {n.Name} can't cook the {dish.name} yet: {(pan == null ? "no free " + (dish.way == "fry" ? "frying pan" : dish.way == "boil" ? "saucepan" : "oven dish") : "no clean plate")}");
                yield break;
            }
            int id = d.id, num = n.who.num; string by = n.Name, panKey = pan.Key, plateKey = plate.Key;
            _cooking[id] = by; _pans.Add(panKey); _plates.Add(plateKey);
            if (!_plateHome.ContainsKey(plateKey)) _plateHome[plateKey] = plate.transform.position;
            void Do(string act, JObject a) => Kitchen.DoAs(act, a, num, by);
            void Over() { _cooking.Remove(id); _pans.Remove(panKey); }
            Debug.Log($"[Staff] {by} starts on the {dish.name} for {d.dinerName}");
            Vector3 home = pan.transform.position;

            if (dish.way == "boil" && site.sinks.Count > 0)
            {
                var sink = site.sinks[0];
                yield return Carry(n, panKey, sink.transform.position);
                Move(panKey, sink.Basin + Vector3.up * 0.01f);
                yield return null;
                Do("tap", new JObject { ["s"] = sink.Key, ["on"] = true });
                for (float t = 0; t < 30f && Kitchen.Of(panKey).water < 0.6f; t += 0.25f) { n.StaffHold(6f); yield return new WaitForSeconds(0.25f); }
                Do("tap", new JObject { ["s"] = sink.Key, ["on"] = false });
                yield return Carry(n, panKey, home);
                Move(panKey, home);
                yield return null;
            }

            // everything got ready first, then into the pan slowest first, so that it is all done together
            var ready = new List<(string key, string id, float t)>();
            bool fetched = false;
            foreach (var ingId in dish.goes)
            {
                var food = FindFood(ingId);
                if (food == null) { Larder.TopUp(site, new List<Menu.Dish> { dish }, 2); yield return null; food = FindFood(ingId); }
                if (food == null) { Debug.Log($"[Staff] no {ingId} in the larder for the {dish.name}"); Over(); _plates.Remove(plateKey); _noCookUntil = Time.time + 10f; yield break; }
                if (!fetched) { fetched = true; yield return Go(n, food.transform.position, 1.6f); }
                var ing = Food.Get(food.catalogueId);
                string fk = food.key; bool cut = Food.IsChopped(food.catalogueId);
                if (ing != null && ing.chops && ing.uses == 1 && !cut)
                {
                    // on the board, if the place has one: taken there first
                    var board = ChopBoard.All.FirstOrDefault(b => b != null && b.gameObject.activeInHierarchy && site.OnLand(b.transform.position));
                    if (board != null)
                    {
                        yield return Carry(n, fk, board.transform.position, 0.8f);
                        if (n == null || !Placed.All.TryGetValue(fk, out food) || food == null) { Over(); _plates.Remove(plateKey); yield break; }
                        Move(fk, board.Middle); yield return null;
                    }
                    var at = food.transform.position; n.StaffFace(at);
                    for (int i = 0; i < 4; i++) { Do("chop", new JObject { ["f"] = fk }); yield return new WaitForSeconds(0.35f); }
                    yield return null;
                    var bits = Placed.All.Values.Where(p => p != null && p.catalogueId == "food_bits~" + ingId).OrderBy(p => (p.transform.position - at).sqrMagnitude).FirstOrDefault();
                    if (bits == null) { Debug.Log($"[Staff] chopping {ingId} left nothing to cook"); Over(); _plates.Remove(plateKey); yield break; }
                    fk = bits.key; cut = true;
                }
                float secs = ing == null ? 10f : ing.Seasoning ? 0f : Mathf.Max(3f, ing.seconds * (cut ? 1f : 1.6f));
                ready.Add((fk, ingId, secs));
            }
            ready = ready.OrderByDescending(x => x.t).ToList();
            float longest = Mathf.Max(1f, ready[0].t);
            string firstId = ready[0].id;
            int added = 0;
            void AddDue(float firstCook)
            {
                while (added < ready.Count && (added == 0 || firstCook >= 1f - ready[added].t / longest - 0.02f))
                {
                    Do("add", new JObject { ["f"] = ready[added].key, ["k"] = panKey });
                    added++;
                }
            }
            yield return Go(n, home);
            n.StaffFace(home);
            AddDue(0f);
            yield return null;
            Cooker cooker = null; int ring = 0;
            bool oven = dish.way == "bake";
            if (oven)
            {
                cooker = site.cookers.FirstOrDefault(c => c != null && c.GetComponent<Openable>() != null && c.GetComponent<Openable>().Insides.Count > 0 && c.RingCount > 1);
                if (cooker == null) { Debug.Log("[Staff] no oven to bake in"); Empty(panKey); Over(); _plates.Remove(plateKey); _noCookUntil = Time.time + 20f; yield break; }
                var box = cooker.GetComponent<Openable>().Insides[0];
                Move(panKey, cooker.transform.TransformPoint(new Vector3(box.center.x, box.min.y + 0.005f, box.center.z)));
                yield return null;
            }
            else
            {
                cooker = site.cookers.FirstOrDefault(c => c != null && c.RingNear(pan.transform.position, 0.16f) >= 0) ?? site.cookers.FirstOrDefault();
                if (cooker == null) { Empty(panKey); Over(); _plates.Remove(plateKey); yield break; }
                ring = Mathf.Max(0, cooker.RingNear(pan.transform.position, 0.16f));
                Do("ring", new JObject { ["c"] = cooker.Key, ["i"] = ring, ["on"] = true });
            }
            var s = Kitchen.Of(panKey);
            float until = Time.time + 420f; int tick = 0; bool done = false;
            while (Time.time < until && n != null)
            {
                n.StaffHold(6f); if (!n.StaffWalking) n.StaffFace(pan.transform.position);
                if (oven) pan.Heat(0.5f, true);
                else if (tick % 10 == 5) Do("stir", new JObject { ["k"] = panKey });
                var firstBits = s.bits.Where(b => b.id == firstId).ToList();
                if (added < ready.Count) AddDue(firstBits.Count > 0 ? firstBits.Min(b => b.cook) : 1f);
                if (added >= ready.Count)
                {
                    var body = s.bits.Where(b => Food.Get(b.id) == null || !Food.Get(b.id).Seasoning).ToList();
                    if (body.Count == 0 || body.Min(b => b.cook) >= 0.95f) { done = true; break; }
                }
                tick++;
                yield return new WaitForSeconds(0.5f);
            }
            if (!oven) Do("ring", new JObject { ["c"] = cooker.Key, ["i"] = ring, ["on"] = false });
            if (!done || n == null) { Empty(panKey); if (oven) Move(panKey, home); Over(); _plates.Remove(plateKey); yield break; }
            Do("serve", new JObject { ["k"] = panKey, ["to"] = plateKey });
            yield return null;
            Empty(panKey);
            if (oven) Move(panKey, home);
            Cooked++;
            Debug.Log($"[Staff] {by} has plated the {dish.name} for {d?.dinerName ?? "someone who has gone"}: {Menu.NameOf(Kitchen.Of(plateKey))}");
            // to the pass, for whoever is waiting tables
            var slot = PassSlot();
            yield return Carry(n, plateKey, slot);
            Move(plateKey, slot);
            Over(); _plates.Remove(plateKey);
            if (d != null && d.phase == Diner.Phase.Waiting) _ready[id] = plateKey;
        }

        // ------------------------------------------------------------------ waiting tables

        IEnumerator Serve(Npc n, Diner d, string plateKey)
        {
            int id = d.id;
            _serving.Add(id); _plates.Add(plateKey);
            if (Placed.All.TryGetValue(plateKey, out var p) && p != null) yield return Go(n, p.transform.position);
            var seat = d != null && d.seatKey != null ? site.SeatOf(d.seatKey) : null;
            if (seat != null && n != null)
            {
                yield return Carry(n, plateKey, seat.stand, 0.9f);
                seat = d != null && d.seatKey != null ? site.SeatOf(d.seatKey) : null;
            }
            if (seat != null && d != null && d.phase == Diner.Phase.Waiting && n != null)
            {
                Move(plateKey, new Vector3(seat.place.x, seat.table.topY + 0.002f, seat.place.z));
                R.Carried(plateKey, n.Name);
                _servedAt[id] = Time.time;
                n.StaffLine("serve", d.dinerName);
                Served++;
                Debug.Log($"[Staff] {n.Name} puts the {d.dish} down in front of {d.dinerName} (table {d.tableNumber})");
            }
            else Move(plateKey, PassSlot());       // (they went, or their seat did: back on the pass)
            _ready.Remove(id); _serving.Remove(id); _plates.Remove(plateKey);
        }

        // ------------------------------------------------------------------ washing up

        IEnumerator Wash(Npc n, Vessel plate)
        {
            string key = plate.Key;
            _plates.Add(key);
            var sink = site.sinks.FirstOrDefault();
            if (sink != null)
            {
                // fetched, taken to the sink, washed there, and carried back to where it lives
                yield return Go(n, plate.transform.position);
                yield return Carry(n, key, sink.transform.position, 0.9f);
                if (n != null) { n.StaffFace(sink.Basin); Move(key, sink.Basin + Vector3.up * 0.01f); Kitchen.Fx("wash", key, null, n.who.num); }
            }
            else yield return Go(n, plate.transform.position);
            for (float t = 0; t < 2.5f; t += 0.5f) { if (n != null) n.StaffHold(6f); yield return new WaitForSeconds(0.5f); }
            Empty(key);
            var home = _plateHome.TryGetValue(key, out var h) ? h : PassSlot();
            if (sink != null && n != null) yield return Carry(n, key, home);
            Move(key, home);
            Washed++;
            _plates.Remove(key);
        }
    }
}
