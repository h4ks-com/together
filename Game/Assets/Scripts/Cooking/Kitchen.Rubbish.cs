using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>
    /// Rubbish. The kitchen bin takes food that is thrown away and what is tipped out of pans and plates; when it is
    /// full its bag is taken out, tied, and carried out to the wheelie bin at the front of the house. Water is poured
    /// away down the sink (a pan of pasta is drained there, the pasta staying in the pan).
    ///
    /// Bin day: on the morning of a collection (every morning unless World Settings say one day of the week), at seven,
    /// the bin men empty a wheelie bin that has been put out by the front gate, and take the empty shopping crates and
    /// any bags left out there. One that was not put out is not emptied. It is decided by the game that decides for
    /// the room, saved with the kitchen, and if nobody was playing at seven it has happened by the time they come back.
    /// </summary>
    public partial class Kitchen
    {
        /// <summary>A kitchen bin's bag holds this much (a measure is a thing thrown away, or a pan's leftovers).</summary>
        public const int BinFull = 12;
        /// <summary>A wheelie bin holds this many full bags.</summary>
        public const int WheelieBags = 5;
        public const int CollectHour = 7;

        public static bool IsKitchenBin(string id) => id == "trash_can" || (id != null && (id.Contains("pedal_bin") || id.Contains("kitchen_bin")));
        public static bool IsWheelie(string id) => id == "wheelie_bin";
        public static bool IsBag(string id) => id == "bin_bag";
        public static bool IsBin(string id) => IsKitchenBin(id) || IsWheelie(id);
        /// <summary>Paper rubbish that isn't food but is thrown away like it: an empty paper shopping bag, a pulled
        /// cracker's halves, a paper crown. (Anything else is kept: letting go of it over a bin doesn't bin it.)</summary>
        public static bool IsThrowaway(string id) => id == "paper_bag" || id == "cracker_half" || id == "paper_crown";
        /// <summary>Can this go in a bin just now? Food can; paper rubbish can when nothing is in it (a bag with shopping
        /// in it is unpacked first). why: what to say when it can't.</summary>
        public static bool Binnable(Placed p, out string why)
        {
            why = null;
            if (p == null) return false;
            if (p.GetComponent<FoodItem>() != null) return true;
            if (!IsThrowaway(p.catalogueId)) return false;
            if (Player.Hands.Inside(p).Count > 0) { why = "Take the shopping out of the bag first."; return false; }
            return true;
        }

        /// <summary>How full a bin is, in measures (a wheelie bin counts a full bag as BinFull).</summary>
        public static int FillOf(string key) { Used.TryGetValue("bin:" + key, out int n); return n; }
        public static int RoomFor(string id) => IsWheelie(id) ? BinFull * WheelieBags : BinFull;
        public static bool Full(Placed bin) => bin != null && FillOf(bin.key) >= RoomFor(bin.catalogueId);

        /// <summary>The day the bin men come: -1 every morning, else 0 (Sunday) .. 6 (Saturday).</summary>
        public static int BinDay
        {
            get { return Used.TryGetValue("binday:day", out int d) ? d : -1; }
            set { if (value < 0) Used.Remove("binday:day"); else Used["binday:day"] = Mathf.Clamp(value, 0, 6); OthersChanged(); }
        }
        public static string BinDaySaid => BinDay < 0 ? "every morning" : "on " + ((DayOfWeek)BinDay) + " mornings";

        /// <summary>How full, in words: "empty", "a third full", "full".</summary>
        public static string HowFull(Placed bin)
        {
            if (bin == null) return "";
            int n = FillOf(bin.key), room = RoomFor(bin.catalogueId);
            if (IsWheelie(bin.catalogueId))
            {
                int bags = Mathf.CeilToInt(n / (float)BinFull);
                return n == 0 ? "empty" : n >= room ? "full" : bags == 1 ? "one bag in it" : bags + " bags in it";
            }
            float f = n / (float)room;
            return n == 0 ? "empty" : f >= 1f ? "full" : f > 0.7f ? "nearly full" : f > 0.4f ? "half full" : "a little in it";
        }

        /// <summary>The bin (kitchen or wheelie) that something let go of at this point would fall into.</summary>
        public static Placed BinCatching(Vector3 at)
        {
            foreach (var p in Placed.All.Values)
            {
                if (p == null || !p.gameObject.activeInHierarchy || !IsBin(p.catalogueId)) continue;
                var b = p.Bounds;
                if (at.x < b.min.x - 0.08f || at.x > b.max.x + 0.08f || at.z < b.min.z - 0.08f || at.z > b.max.z + 0.08f) continue;
                if (at.y < b.min.y - 0.05f || at.y > b.max.y + 0.6f) continue;
                return p;
            }
            return null;
        }

        static string NameOfBin(Placed bin) => bin == null ? "bin" : IsWheelie(bin.catalogueId) ? "wheeled trash can" : "bin";

        // ------------------------------------------------------------------ what people do (the game that decides runs these)

        void Rubbish(string act, JObject a, int by, string who)
        {
            string k = (string)a["k"], f = (string)a["f"], b = (string)a["b"], g = (string)a["g"];
            switch (act)
            {
                case "binin":       // a thing thrown away
                {
                    if (!Thing(f, out var thing) || !Thing(b, out var bin)) break;
                    if (Full(bin)) { Fx("hint", b, IsWheelie(bin.catalogueId) ? "The wheeled trash can is full. It's emptied on trash day if it's out by the front gate." : "The trash can is full. Take the bag out first (Use on the trash can).", by); Bounce(thing, bin); break; }
                    var ing = Food.Get(thing.catalogueId);
                    int measures = ing != null && ing.uses > 1 ? 2 : 1;
                    Remove(thing);
                    Add(bin, measures);
                    Fx("binin", b, null, by);
                    Happened?.Invoke("binned", b, who + " threw the " + (Label(thing.catalogueId) ?? "thing") + " in the " + NameOfBin(bin));
                    break;
                }
                case "tip":         // a pan, plate or bowl tipped out over the sink or a bin
                {
                    var s = Of(k);
                    string to = (string)a["to"];
                    if (DrinkVessel(k, out var dv)) { TipDrink(k, s, dv, to, by, who); break; }
                    Sink sink = Sink.All.FirstOrDefault(x => x != null && x.Key == to);
                    if (sink != null)
                    {
                        if (s.water <= 0.02f) { Fx("hint", k, s.bits.Count > 0 ? "Food goes in the trash can, not down the sink." : "There's nothing in it to pour away.", by); break; }
                        bool drained = s.bits.Count > 0;
                        s.water = 0f;
                        if (drained && s.method == "boil") s.method = "drained";
                        if (!drained && !s.dirty && s.bits.Count == 0) { s.method = ""; }
                        Changed(k);
                        Fx("pour", to, drained ? "Drained." : null, by);
                        Happened?.Invoke("poured", k, who + (drained ? " drained the " + (s.dish ?? Food.DishName(s)) + " at the sink" : " poured water away down the sink"));
                        break;
                    }
                    if (!Thing(to, out var bin) || !IsBin(bin.catalogueId)) break;
                    if (s.water > 0.05f) { Fx("hint", k, "Pour the water away at the sink first.", by); break; }
                    if (s.bits.Count == 0) { Fx("hint", k, "There's nothing in it to tip out.", by); break; }
                    if (Full(bin)) { Fx("hint", to, IsWheelie(bin.catalogueId) ? "The wheeled trash can is full." : "The trash can is full. Take the bag out first (Use on the trash can).", by); break; }
                    string what = s.dish ?? Food.DishName(s);
                    int measures = Mathf.Clamp((s.bits.Count + 1) / 2, 1, 4);
                    Empty(s);
                    Changed(k);
                    Add(bin, measures);
                    Fx("binin", to, null, by);
                    Happened?.Invoke("binned", to, who + " tipped the " + what + " into the " + NameOfBin(bin));
                    break;
                }
                case "bag":         // the kitchen bin's bag, tied and lifted out
                {
                    if (!Thing(b, out var bin) || !IsKitchenBin(bin.catalogueId)) break;
                    int n = FillOf(b);
                    if (n <= 0) { Fx("hint", b, "The trash can is empty.", by); break; }
                    Used.Remove("bin:" + b);
                    var bb = bin.Bounds;
                    Vector3 at = bb.center;
                    // beside the bin, on the side nearest whoever took it out
                    var net = NetGame.Instance;
                    var them = net != null ? net.TransformOfPlayer((byte)by) : null;
                    Vector3 toward = them != null ? them.position - at : bin.transform.forward;
                    toward.y = 0;
                    toward = toward.sqrMagnitude > 1e-4f ? toward.normalized : Vector3.forward;
                    at += toward * (Mathf.Max(bb.extents.x, bb.extents.z) + 0.25f);
                    at.y = bb.min.y + 0.003f;
                    string key = HouseLayout.NewKey();
                    HouseLayout.Apply(new HouseLayout.State { key = key, id = "bin_bag", present = true, pos = at, rot = Quaternion.Euler(0, UnityEngine.Random.Range(0f, 360f), 0) }, true);
                    Used["bag:" + key] = n;
                    OthersChanged();
                    Fx("bag", b, null, by);
                    Happened?.Invoke("bagged", b, who + " took the bag out of the kitchen trash can and tied it: it is by the trash can, to go out to the wheeled trash can");
                    break;
                }
                case "bagin":       // a bag put in the wheelie bin
                {
                    if (!Thing(g, out var bag) || !Thing(b, out var bin) || !IsWheelie(bin.catalogueId)) break;
                    if (Full(bin)) { Fx("hint", b, "The wheeled trash can is full. It's emptied on trash day if it's out by the front gate.", by); Bounce(bag, bin); break; }
                    Used.TryGetValue("bag:" + g, out int n);
                    Used.Remove("bag:" + g);
                    Remove(bag);
                    Add(bin, Mathf.Max(n, BinFull / 2));
                    Fx("binin", b, null, by);
                    Happened?.Invoke("binned", b, who + " put a bag of trash in the wheeled trash can");
                    break;
                }
            }
        }

        static void Add(Placed bin, int measures)
        {
            Used["bin:" + bin.key] = Mathf.Min(RoomFor(bin.catalogueId), FillOf(bin.key) + measures);
            OthersChanged();
        }

        /// <summary>Something let go of over a full bin lands beside it instead.</summary>
        static void Bounce(Placed thing, Placed bin)
        {
            var b = bin.Bounds;
            Vector3 side = thing.transform.position - b.center; side.y = 0;
            side = side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.right;
            Vector3 at = b.center + side * (Mathf.Max(b.extents.x, b.extents.z) + 0.2f);
            at.y = b.min.y + 0.01f;
            HouseLayout.Apply(new HouseLayout.State { key = thing.key, id = thing.catalogueId, present = true, pos = at, rot = thing.transform.rotation }, true);
        }

        /// <summary>A thing let go of: does it go in a bin? (Called where a let-go thing is looked at.)</summary>
        bool IntoBin(Placed p, HouseLayout.State st)
        {
            if (IsBin(p.catalogueId) || p.GetComponent<Vessel>() != null) return false;
            var bin = BinCatching(p.Bounds.center);
            if (bin == null) return false;
            if (IsBag(p.catalogueId))
            {
                if (!IsWheelie(bin.catalogueId)) return false;      // (a tied bag doesn't go back in the kitchen bin)
                string g = st.key, b = bin.key;
                StartCoroutine(Later(() => Rubbish("bagin", new JObject { ["g"] = g, ["b"] = b }, LastBy, LastWho)));
                return true;
            }
            if (!Binnable(p, out var why))      // only food and paper rubbish are thrown away (anything else is kept)
            {
                if (why != null) Fx("hint", bin.key, why, LastBy);
                return false;
            }
            string f = st.key, bk = bin.key;
            StartCoroutine(Later(() => Rubbish("binin", new JObject { ["f"] = f, ["b"] = bk }, LastBy, LastWho)));
            return true;
        }

        // who last let go of something (for the hint if it doesn't fit): the decider's own player, unless a guest asked
        static int LastBy => NetGame.Instance != null ? NetGame.Instance.MyId : 0;
        static string LastWho => NetGame.Instance != null ? NetGame.Instance.playerName : "Player";

        /// <summary>A bin's lid lifts as something goes in, and drops again (unless someone had it open).</summary>
        static void LidFlap(string key)
        {
            if (key == null || Instance == null || !Placed.All.TryGetValue(key, out var p) || p == null) return;
            var o = p.GetComponent<Openable>();
            var lid = o != null ? o.Parts.FirstOrDefault(x => x.kind == "lid") ?? o.Parts.FirstOrDefault() : null;
            if (lid == null || lid.open) return;
            o.Set(lid, true);
            Instance.StartCoroutine(LidDown(o, lid));
        }

        static System.Collections.IEnumerator LidDown(Openable o, Openable.Part lid)
        {
            yield return new WaitForSeconds(0.9f);
            if (o != null && lid.open) o.Set(lid, false);
        }

        // ------------------------------------------------------------------ the front of the house

        /// <summary>The front gate of the big house, on the ground (where bins are put out); false if there is no street.</summary>
        public static bool FrontGate(out Vector3 at)
        {
            at = Vector3.zero;
            if (Street.Doc == null) return false;
            var g = StreetBuilder.HomeGate;      // (the gap in the hedge, in line with the garden path)
            at = PlanDoc.World(g.x, g.y - 0.6f, 0f);
            at.y = Ground(at);
            return true;
        }

        static float Ground(Vector3 at)
        {
            var hits = Physics.RaycastAll(at + Vector3.up * 6f, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore);
            float best = at.y; float bestD = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.collider.GetComponentInParent<Placed>() != null && h.collider.GetComponentInParent<Placed>().catalogueId != null && !h.collider.GetComponentInParent<Placed>().IsHouseFurniture) continue;
                float d = Mathf.Abs(h.point.y - at.y);
                if (d < bestD) { bestD = d; best = h.point.y; }
            }
            return best;
        }

        /// <summary>Out at the front, where the bin men will see it: outdoors and near the front gate.</summary>
        public static bool AtTheFront(Vector3 world)
        {
            var room = HousePlan.At(world);
            if (room != null && room.kind != "outdoor") return false;
            if (FrontGate(out var gate)) { var d = world - gate; d.y = 0; return d.magnitude < 5f; }
            // no street: anywhere outdoors within a few steps of the front door
            if (!FrontDoor(out var door, out var outward)) return false;
            var e = world - (door + outward * 2f); e.y = 0;
            return e.magnitude < 4f;
        }

        /// <summary>The house's front door (the door with outdoors on one side nearest the gate, or nearest the kitchen):
        /// where its doorway is, and which way is out.</summary>
        public static bool FrontDoor(out Vector3 doorway, out Vector3 outward)
        {
            doorway = Vector3.zero; outward = Vector3.forward;
            bool street = FrontGate(out var gate);
            Vector3 near = street ? gate : Vector3.zero;
            if (!street) { Stock.DoorSpot(out var spot, out var rot); near = spot; }
            float best = float.MaxValue; bool found = false;
            foreach (var d in World.Door.All)
            {
                if (d == null || d.secret || d.Along == Vector3.zero) continue;
                Vector3 across = Vector3.Cross(Vector3.up, d.Along).normalized;
                Vector3 mid = d.Doorway + Vector3.up * 0.3f;
                var a = HousePlan.At(mid + across * 0.9f); var b = HousePlan.At(mid - across * 0.9f);
                bool aIn = a != null && a.kind != "outdoor", bIn = b != null && b.kind != "outdoor";
                if (aIn == bIn) continue;
                float dist = (d.Doorway - near).sqrMagnitude;
                if (dist >= best) continue;
                best = dist; found = true;
                doorway = d.Doorway; outward = aIn ? -across : across;
            }
            return found;
        }

        /// <summary>Where the wheelie bin lives: outside, beside the front door.</summary>
        static bool WheelieHome(out Vector3 at, out Quaternion rot)
        {
            at = Vector3.zero; rot = Quaternion.identity;
            if (!FrontDoor(out var door, out var outward)) return false;
            Vector3 side = Vector3.Cross(Vector3.up, outward).normalized;
            at = door + outward * 1.2f + side * 1.3f;
            at.y = Ground(at + Vector3.up * 0.5f);
            rot = Quaternion.LookRotation(outward, Vector3.up);       // its front (with the lid's grip) to the path
            return true;
        }

        // ------------------------------------------------------------------ the bin men

        float _binCheckAt;

        void BinTick()
        {
            if (Time.unscaledTime < _binCheckAt) return;
            _binCheckAt = Time.unscaledTime + 5f;
            if (!_houseReady) return;
            // a house that has never had a wheelie bin is given one, outside its front door
            if (!Used.ContainsKey("given:wheelie"))
            {
                if (Placed.All.Values.Any(p => p != null && IsWheelie(p.catalogueId))) Used["given:wheelie"] = 1;
                else if (WheelieHome(out var at, out var rot))
                {
                    HouseLayout.Apply(new HouseLayout.State { key = HouseLayout.NewKey(), id = "wheelie_bin", present = true, pos = at, rot = rot }, true);
                    Used["given:wheelie"] = 1;
                    OthersChanged();
                    Debug.Log("[Bins] a wheeled trash can is put by the front door at " + at);
                }
            }
            // the last collection that should have happened by now
            var now = DateTime.Now;
            DateTime? due = null;
            for (int back = 0; back < 8 && due == null; back++)
            {
                var day = now.Date.AddDays(-back);
                if (BinDay >= 0 && (int)day.DayOfWeek != BinDay) continue;
                var at = day.AddHours(CollectHour);
                if (at <= now) due = at;
            }
            if (due == null) return;
            int stamp = due.Value.Year * 10000 + due.Value.Month * 100 + due.Value.Day;
            Used.TryGetValue("binday:last", out int last);
            if (stamp <= last) return;
            Used["binday:last"] = stamp;
            OthersChanged();
            if (last == 0) { Debug.Log("[Bins] first look: collections are counted from " + stamp); return; }      // (a house's very first run)
            Collect();
        }

        bool _houseReady => Time.unscaledTime > 12f && Placed.All.Count > 0 && (Street.Doc != null || Time.unscaledTime > 30f);

        /// <summary>The bin men have been.</summary>
        public void Collect()
        {
            int emptied = 0, crates = 0, bags = 0;
            bool missed = false;
            foreach (var p in Placed.All.Values.ToList())
            {
                if (p == null || !p.gameObject.activeInHierarchy) continue;
                bool front = AtTheFront(p.Bounds.center);
                if (IsWheelie(p.catalogueId))
                {
                    if (FillOf(p.key) == 0) continue;
                    if (front) { Used.Remove("bin:" + p.key); emptied++; }
                    else missed = true;
                }
                else if (front && IsBag(p.catalogueId)) { Used.Remove("bag:" + p.key); Remove(p); bags++; }
                else if (front && (p.catalogueId ?? "").StartsWith("delivery_crate") && !HasThingsIn(p)) { Remove(p); crates++; }
            }
            OthersChanged();
            var took = new List<string>();
            if (emptied > 0) took.Add("emptied the wheeled trash can");
            if (crates > 0) took.Add(crates == 1 ? "took the empty crate" : $"took {crates} empty crates");
            if (bags > 0) took.Add(bags == 1 ? "took the bag left out" : $"took {bags} bags left out");
            string words = took.Count > 0 ? "Trash day: the garbage collectors " + Join(took) + "." : null;
            if (missed) words = (words != null ? words + " " : "Trash day: ") + "The wheeled trash can wasn't out by the front gate, so it wasn't emptied.";
            Debug.Log("[Bins] collection: " + (words ?? "nothing out"));
            if (words != null) Fx("news", null, words);
        }

        static string Join(List<string> parts) => parts.Count == 1 ? parts[0] : string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[parts.Count - 1];

        static bool HasThingsIn(Placed crate)
        {
            var b = crate.Bounds; b.Expand(new Vector3(-0.02f, 0.3f, -0.02f));
            foreach (var p in Placed.All.Values)
                if (p != null && p != crate && p.gameObject.activeInHierarchy && b.Contains(p.Bounds.center) && p.Bounds.size.magnitude < crate.Bounds.size.magnitude) return true;
            return false;
        }
    }

    /// <summary>On a kitchen bin and a wheelie bin: Use throws away what you hold (food, or a pan's or plate's
    /// leftovers), puts a bag in the wheelie bin, or takes a kitchen bin's bag out; with nothing to do, it opens or
    /// shuts the lid.</summary>
    public class Bin : MonoBehaviour, Player.IUsable, IWorded
    {
        Placed _p;
        void Awake() { _p = GetComponent<Placed>(); }
        string Key => _p != null ? _p.key : null;
        bool Wheelie => _p != null && Kitchen.IsWheelie(_p.catalogueId);

        public string Word(Player.FirstPersonController me)
        {
            if (_p == null) return null;
            var held = Player.Hands.Instance != null ? Player.Hands.Instance.Held : null;
            if (held != null)
            {
                var v = held.GetComponent<Vessel>();
                if (v != null) return v.S.bits.Count > 0 ? "tip" : null;
                if (held.GetComponent<FoodItem>() != null) return "bin";
                if (Kitchen.IsThrowaway(held.catalogueId)) return Kitchen.Binnable(held, out _) ? "bin" : null;
                if (Kitchen.IsBag(held.catalogueId)) return Wheelie ? "bin" : null;
                return null;
            }
            if (!Wheelie && Kitchen.FillOf(Key) > 0) return "empty";
            var lid = Lid(out var o);
            return lid != null ? (lid.open ? "shut" : "open") : null;
        }

        Openable.Part Lid(out Openable o)
        {
            o = GetComponent<Openable>();
            return o != null ? o.Parts.FirstOrDefault(x => x.kind == "lid") ?? o.Parts.FirstOrDefault() : null;
        }

        public void Use(Player.FirstPersonController by)
        {
            if (_p == null || Key == null) return;
            var held = Player.Hands.Instance != null ? Player.Hands.Instance.Held : null;
            if (held != null)
            {
                var v = held.GetComponent<Vessel>();
                if (v != null) { Kitchen.Do("tip", new JObject { ["k"] = v.Key, ["to"] = Key }); return; }
                if (held.GetComponent<FoodItem>() != null) { var f = Player.Hands.Instance.LetGoOver(Mouth); if (f != null) Kitchen.Do("binin", new JObject { ["f"] = f.key, ["b"] = Key }); return; }
                if (Kitchen.IsThrowaway(held.catalogueId))
                {
                    if (!Kitchen.Binnable(held, out var why)) { Games.GamesHub.Hint(why ?? "That isn't trash.", 3f); return; }
                    var f = Player.Hands.Instance.LetGoOver(Mouth);
                    if (f != null) Kitchen.Do("binin", new JObject { ["f"] = f.key, ["b"] = Key });
                    return;
                }
                if (Kitchen.IsBag(held.catalogueId))
                {
                    if (Wheelie) { var g = Player.Hands.Instance.LetGoOver(Mouth); if (g != null) Kitchen.Do("bagin", new JObject { ["g"] = g.key, ["b"] = Key }); }
                    else Games.GamesHub.Hint("The bag goes out to the wheeled trash can at the front.", 3f);
                    return;
                }
                return;
            }
            if (!Wheelie && Kitchen.FillOf(Key) > 0) { Kitchen.Do("bag", new JObject { ["b"] = Key }); return; }
            var lid = Lid(out var o);
            if (lid != null) o.Toggle(lid);
        }

        /// <summary>Just over the opening: where a thing let go of falls in.</summary>
        public Vector3 Mouth { get { var b = _p.Bounds; return new Vector3(b.center.x, b.max.y + 0.15f, b.center.z); } }
    }
}
