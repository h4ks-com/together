using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Cooking;
using Together.Player;
using UnityEngine;

namespace Together.AI
{
    /// <summary>
    /// Things that open, and rubbish, for her: she can open and shut the fridge, the cupboards, drawers, the oven, a
    /// wardrobe or a chest; look inside; put what she holds away on a shelf with room (opening it first and shutting it
    /// after, as anyone would) and take things back out; tip a pan out at the sink or into the bin; throw food away; and
    /// take the kitchen bin's bag out to the wheelie bin.
    /// </summary>
    public partial class AiAgent
    {
        static IEnumerable<JObject> StorageTools() => new[]
        {
            Fn("open", "Open something that opens: the fridge, a cupboard, a drawer, the oven, a wardrobe, a chest, a trash can's lid. You walk to it and open it (all its doors, or the one you name).", ("thing", "what to open, e.g. the fridge, the freezer, the cupboard under the sink")),
            Fn("shut", "Shut something you or someone left open.", ("thing", "what to shut")),
            Fn("look_inside", "See what is in the fridge, a cupboard, a drawer, a wardrobe...: you open it, look, and shut it again (unless you leave it open).", ("thing", "what to look in"), ("leave_open", "yes to leave it open")),
            Fn("put_in", "Put what you are holding inside something: in the fridge, a cupboard, a drawer, the pantry (you open it, set it on a shelf with room, and shut it after you). Food to be thrown away goes in 'the trash can'; a tied trash bag goes in 'the wheeled trash can'.", ("place", "where to put it")),
            Fn("take_out", "Take something out of the fridge, a cupboard or a drawer: you open it, take it in your hand, and shut it.", ("thing", "what to take"), ("from", "where it is, if you know")),
            Fn("tip_out", "Tip out the pan, pot, plate or bowl you are holding: at 'the sink' the water is poured away and the food stays in it (pasta drained); into 'the trash can' the food is thrown away.", ("where", "the sink or the trash can")),
            Fn("take_out_trash", "Take the bag out of the kitchen trash can, tie it, and carry it out to the wheeled trash can at the front of the house."),
        };

        static readonly HashSet<string> StorageToolNames = new HashSet<string> { "open", "shut", "look_inside", "put_in", "take_out", "tip_out", "take_out_trash" };

        // ------------------------------------------------------------------ what opens, and what is in it

        /// <summary>What she calls a piece that opens.</summary>
        static string PieceName(Openable o)
        {
            var p = o.GetComponent<Placed>();
            string raw = p != null ? (p.label ?? p.catalogueId) : (o.houseName ?? o.Model ?? o.name);
            string low = (raw ?? "").ToLowerInvariant().Replace('_', ' ');
            string model = (o.Model ?? "").ToLowerInvariant();
            if (Kitchen.IsBin(p != null ? p.catalogueId : null)) return p.catalogueId == "wheelie_bin" ? "wheeled trash can" : "kitchen trash can";
            if (model.Contains("fridge") || low.Contains("fridge")) return "fridge";
            if (model.Contains("icebox")) return "icebox";
            if (model.Contains("pantry") || low.Contains("pantry")) return "pantry";
            if (model.Contains("cooker") || model.Contains("oven") || model.Contains("stove") || model.Contains("range_iron")) return "oven";
            if (model.Contains("kitchen_wall") || low.Contains("kitchen wall")) return "wall cupboard";
            if (model.Contains("kitchen_run") || model.Contains("kitchen_base") || model.Contains("island") || low.Contains("kitchen run")) return "kitchen cupboards";
            if (model.Contains("wardrobe") || low.Contains("wardrobe")) return "wardrobe";
            if (model.Contains("chest") || low.Contains("chest")) return "chest";
            if (model.Contains("microwave")) return "microwave";
            return Nice(raw ?? "cupboard");
        }

        /// <summary>Every piece that opens and holds things, with the name she knows it by (and its room where two are alike).</summary>
        List<(Openable o, string name)> Storage()
        {
            var all = Openable.All.Where(o => o != null && o.gameObject.activeInHierarchy && o.Parts.Count > 0).Select(o => (o, name: PieceName(o))).ToList();
            var dup = all.GroupBy(x => x.name).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
            return all.Select(x => (x.o, dup.Contains(x.name) ? $"{x.name} in the {RoomOf(Middle(x.o))}" : x.name)).ToList();
        }

        static Vector3 Middle(Openable o)
        {
            var rs = o.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return o.transform.position;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            return b.center;
        }

        (Openable o, string name) FindPiece(string what)
        {
            var all = Storage();
            what = (what ?? "").Trim().ToLowerInvariant();
            if (what.StartsWith("the ")) what = what.Substring(4);
            if (what.Length == 0) return (null, null);
            var me = _me.transform.position;
            var near = all.OrderBy(x => (Middle(x.o) - me).sqrMagnitude).ToList();
            foreach (var x in near) if (x.name == what) return x;
            foreach (var x in near) if (what.Contains(x.name) || x.name.Contains(what)) return x;
            // "the freezer", "the cupboard under the sink": a piece by one of its parts, or by a word in its name
            foreach (var x in near) if (x.o.Parts.Any(p => what.Contains(p.name.Replace('_', ' ')) || p.name.Replace('_', ' ').Contains(what))) return x;
            if (what.Contains("freezer")) foreach (var x in near) if (x.name.StartsWith("fridge")) return x;
            if (what.Contains("fridge") || what.Contains("refrigerator") || what.Contains("freezer")) foreach (var x in near) if (x.name.StartsWith("icebox")) return x;      // (what kept the milk cold before there was one)
            if (what.Contains("cupboard") || what.Contains("drawer")) foreach (var x in near) if (x.name.Contains("cupboard")) return x;
            var words = what.Split(' ').Where(w => w.Length > 3).ToList();
            foreach (var x in near) if (words.Any(w => x.name.Contains(w))) return x;
            return (null, null);
        }

        /// <summary>What is in a piece: the things whose middle is in one of its spaces.</summary>
        static List<Placed> ContentsOf(Openable o)
        {
            var own = o.GetComponent<Placed>();
            return Placed.All.Values.Where(p => p != null && p != own && p.gameObject.activeInHierarchy && !p.transform.IsChildOf(o.transform) && o.Holds(p.Bounds.center)).ToList();
        }

        static string ListThings(IEnumerable<Placed> things)
        {
            var names = things.GroupBy(p => Nice(Kitchen.Label(p.catalogueId) ?? p.label ?? p.catalogueId))
                .Select(g => g.Count() > 1 ? $"{g.Count()} x {g.Key}" : g.Key).ToList();
            return names.Count == 0 ? "nothing" : string.Join(", ", names);
        }

        /// <summary>Which parts must be open to reach a space: its own part (a drawer, a door's rack), or for a shelf in
        /// the body, every door, flap and lid.</summary>
        static List<Openable.Part> PartsFor(Openable o, Openable.Space s)
        {
            if (s != null && s.part != null) return new List<Openable.Part> { s.part };
            return o.Parts.Where(p => p.kind != "drawer").ToList();
        }

        static Openable.Space SpaceHolding(Openable o, Vector3 world)
        {
            foreach (var s in o.Spaces)
            {
                var t = s.part != null ? s.part.t : o.transform;
                var b = s.box; b.Expand(0.04f);
                if (b.Contains(t.InverseTransformPoint(world))) return s;
            }
            return null;
        }

        Target PieceTarget(Openable o, string name)
        {
            var col = o.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger).OrderBy(c => (c.bounds.center - _me.transform.position).sqrMagnitude).FirstOrDefault();
            return new Target { name = name, kind = "thing", transform = o.transform, point = Middle(o), col = col, placed = o.GetComponent<Placed>() };
        }

        async Task<string> GoTo(Target t, float reach)
        {
            if (_me.Seated) _me.StandUp();
            var walked = await WalkTo(t, 0.6f);
            if (walked.StartsWith("you are")) await StepIn(t, reach);
            if (!walked.StartsWith("you are") || !Close(t, reach + 0.4f)) return walked.StartsWith("you are") ? "you couldn't get close enough to the " + t.name : walked;
            _lookAt = t.transform; _lookPoint = t.point;
            return null;
        }

        async Task<List<Openable.Part>> OpenUp(Openable o, IEnumerable<Openable.Part> parts)
        {
            var opened = new List<Openable.Part>();
            foreach (var p in parts) if (!p.open) { o.Toggle(p); opened.Add(p); }
            if (opened.Count > 0) await Wait(0.8f);
            return opened;
        }

        async Task ShutAgain(Openable o, List<Openable.Part> opened)
        {
            if (opened.Count == 0) return;
            await Wait(0.3f);
            foreach (var p in opened) if (p.open) o.Toggle(p);
        }

        /// <summary>A free spot on the floor of one of the piece's spaces, big enough for this thing, nearest her.</summary>
        bool FreeSpot(Openable o, Bounds size, out Vector3 spot, out Openable.Space where)
        {
            spot = Vector3.zero; where = null;
            var me = _me.transform.position;
            var inside = ContentsOf(o);
            float best = float.MaxValue;
            foreach (var s in o.Spaces)
            {
                var t = s.part != null ? s.part.t : o.transform;
                var b = s.box;
                // will it go in at all (height, and across)?
                Vector3 worldSize = Vector3.Scale(b.size, t.lossyScale);
                if (size.size.y > Mathf.Abs(worldSize.y) + 0.02f) continue;
                if (Mathf.Min(size.size.x, size.size.z) > Mathf.Max(Mathf.Abs(worldSize.x), Mathf.Abs(worldSize.z))) continue;
                float step = 0.09f;
                for (float x = b.min.x + 0.05f; x <= b.max.x - 0.05f + 1e-4f; x += step)
                    for (float z = b.min.z + 0.05f; z <= b.max.z - 0.05f + 1e-4f; z += step)
                    {
                        var w = t.TransformPoint(new Vector3(x, b.min.y, z));
                        bool taken = false;
                        foreach (var p in inside)
                        {
                            var pb = p.Bounds;
                            var d = pb.center - w; float ny = d.y; d.y = 0;
                            if (d.magnitude < Mathf.Max(pb.extents.x, pb.extents.z) + Mathf.Max(size.extents.x, size.extents.z) * 0.8f && Mathf.Abs(ny) < 0.3f) { taken = true; break; }
                        }
                        if (taken) continue;
                        float dist = (w - me).sqrMagnitude + (s.part != null ? 0.2f : 0f);      // a shelf before a door's rack
                        if (dist < best) { best = dist; spot = w; where = s; }
                    }
            }
            return where != null;
        }

        // ------------------------------------------------------------------ rubbish

        Placed NearestBin(bool wheelie)
        {
            var me = _me.transform.position;
            return Placed.All.Values.Where(p => p != null && p.gameObject.activeInHierarchy && (wheelie ? Kitchen.IsWheelie(p.catalogueId) : Kitchen.IsKitchenBin(p.catalogueId)))
                .OrderBy(p => (p.transform.position - me).sqrMagnitude).FirstOrDefault();
        }

        Target ThingTarget(Placed p, string name)
        {
            var col = p.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger).OrderBy(c => (c.bounds.center - _me.transform.position).sqrMagnitude).FirstOrDefault();
            return new Target { name = name, kind = "thing", transform = p.transform, point = p.Bounds.center, col = col, placed = p };
        }

        async Task<string> IntoBin(bool wheelie)
        {
            var hands = Hands.Instance;
            var held = hands != null ? hands.Held : null;
            if (held == null) return "you aren't holding anything";
            bool bag = Kitchen.IsBag(held.catalogueId);
            if (bag) wheelie = true;
            var bin = NearestBin(wheelie);
            if (bin == null) return wheelie ? "there is no wheeled trash can" : "there is no kitchen trash can";
            var vessel = held.GetComponent<Vessel>();
            if (vessel == null && held.GetComponent<FoodItem>() == null && !bag && !Kitchen.IsThrowaway(held.catalogueId)) return "only food and paper trash are thrown away: the " + Nice(hands.HeldLabel) + " is something to keep";
            if (Kitchen.IsThrowaway(held.catalogueId) && !Kitchen.Binnable(held, out _)) return "there is shopping in the " + Nice(hands.HeldLabel) + ": take it out and put it away first";
            if (bag && !wheelie) return "a tied bag goes in the wheeled trash can, not back in the kitchen trash can";
            if (Kitchen.Full(bin)) return wheelie ? "the wheeled trash can is full: it is emptied on trash day if it is out by the front gate" : "the kitchen trash can is full: take the trash out first (take_out_trash)";
            string binName = wheelie ? "wheeled trash can" : "trash can";
            var not = await GoTo(ThingTarget(bin, binName), 1.0f);
            if (not != null) return not + (wheelie ? " (it is outside the front of the house)" : "");
            var b = bin.Bounds;
            var mouth = new Vector3(b.center.x, b.max.y + 0.15f, b.center.z);
            if (vessel != null)
            {
                var s = vessel.S;
                if (s.water > 0.05f) return "there is water in it: pour that away at the sink first (tip_out at the sink)";
                if (s.bits.Count == 0) return "there is nothing in it to throw away";
                string what = s.dish ?? Food.DishName(s);
                Kitchen.Do("tip", new JObject { ["k"] = vessel.Key, ["to"] = bin.key });
                await Wait(0.6f);
                return $"you scraped the {what} into the trash can; the {Nice(hands.HeldLabel)} is empty and dirty now, for washing at the sink (you are still holding it)";
            }
            string name = Nice(hands.HeldLabel);
            var let = hands.LetGoOver(mouth);
            if (let == null) return "you aren't holding anything";
            Kitchen.Do(bag ? "bagin" : "binin", bag ? new JObject { ["g"] = let.key, ["b"] = bin.key } : new JObject { ["f"] = let.key, ["b"] = bin.key });
            await Wait(0.6f);
            return bag ? "you put the bag of trash in the wheeled trash can and the lid fell shut" : $"you threw the {name} in the trash can";
        }

        // ------------------------------------------------------------------ the actions

        async Task<string> DoStorage(string name, JObject a)
        {
            string Arg(string k) => ((string)a[k] ?? "").Trim();
            var hands = Hands.Instance;
            switch (name)
            {
                case "open":
                case "shut":
                {
                    string what = Arg("thing");
                    var (o, pname) = FindPiece(what);
                    if (o == null) return $"there is nothing that opens called \"{what}\"";
                    var not = await GoTo(PieceTarget(o, pname), 1.1f);
                    if (not != null) return not;
                    string low = what.ToLowerInvariant();
                    // one part if she named it ("the freezer", "the crisper drawer"), else every door (or for a drawer unit, the top drawer)
                    var named = o.Parts.Where(p => low.Contains(p.name.Replace('_', ' ')) || (low.Contains("freezer") && p.name.Contains("freezer")) || (low.Contains("drawer") && p.kind == "drawer")).ToList();
                    var parts = named.Count > 0 ? named : o.Parts.Where(p => p.kind != "drawer").ToList();
                    if (parts.Count == 0) parts = o.Parts.Take(1).ToList();
                    bool open = name == "open";
                    int changed = 0;
                    foreach (var p in parts) if (p.open != open) { o.Toggle(p); changed++; }
                    if (changed == 0) return $"the {pname} is already {(open ? "open" : "shut")}";
                    await Wait(0.7f);
                    if (!open) return $"you shut the {pname}";
                    var inside = ContentsOf(o);
                    return $"you opened the {pname}. In it: {ListThings(inside)}";
                }
                case "look_inside":
                {
                    var (o, pname) = FindPiece(Arg("thing"));
                    if (o == null) return $"there is nothing that opens called \"{Arg("thing")}\"";
                    var not = await GoTo(PieceTarget(o, pname), 1.1f);
                    if (not != null) return not;
                    var opened = await OpenUp(o, o.Parts);
                    var inside = ContentsOf(o);
                    await Wait(1.2f);
                    bool leave = Arg("leave_open").ToLowerInvariant().StartsWith("y");
                    if (!leave) await ShutAgain(o, opened);
                    return $"in the {pname}: {ListThings(inside)}{(leave ? " (you left it open)" : opened.Count > 0 ? " (you shut it again)" : "")}";
                }
                case "put_in":
                {
                    string place = Arg("place").ToLowerInvariant();
                    if (hands == null || hands.Held == null) return "you aren't holding anything";
                    if (place.Contains("wheel")) return await IntoBin(true);
                    if (place.Contains("bin") || place.Contains("rubbish") || place.Contains("trash") || place.Contains("garbage")) return await IntoBin(false);
                    var (o, pname) = FindPiece(place);
                    if (o == null) return $"there is nothing to put things in called \"{Arg("place")}\"";
                    if (o.Spaces.Count == 0) return $"the {pname} has no room inside for things";
                    var held = hands.Held;
                    string what = Nice(hands.HeldLabel);
                    if (Hands.IsHeavy(held.Bounds)) return $"the {what} is far too big to go in the {pname}";
                    var not = await GoTo(PieceTarget(o, pname), 0.9f);
                    if (not != null) return not + $" (you are still holding the {what})";
                    if (!FreeSpot(o, held.Bounds, out var spot, out var space)) return $"there is no room left in the {pname} for the {what} (you are still holding it)";
                    var opened = await OpenUp(o, PartsFor(o, space));
                    _lookAt = o.transform; _lookPoint = spot;
                    var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _myPlacedAt = Time.time;
                    StartCoroutine(hands.AiSetDown(spot + Vector3.up * 0.004f, () => done.TrySetResult(true)));
                    await done.Task;
                    _myPlacedAt = Time.time;
                    await ShutAgain(o, opened);
                    return $"you put the {what} in the {pname}{(opened.Count > 0 ? " and shut it" : "")}";
                }
                case "take_out":
                {
                    if (hands == null) return "your hands aren't working";
                    if (hands.Held != null) return "your hands are full: you are holding " + Nice(hands.HeldLabel);
                    string want = Arg("thing").ToLowerInvariant();
                    if (want.StartsWith("the ")) want = want.Substring(4);
                    if (want.StartsWith("a ")) want = want.Substring(2);
                    var places = Storage();
                    if (Arg("from").Length > 0) { var f = FindPiece(Arg("from")); if (f.o != null) places = places.Where(x => x.o == f.o).ToList(); }
                    Placed thing = null; Openable o = null; string pname = null;
                    var me = _me.transform.position;
                    foreach (var x in places.OrderBy(x => (Middle(x.o) - me).sqrMagnitude))
                    {
                        foreach (var p in ContentsOf(x.o))
                        {
                            string label = Nice(Kitchen.Label(p.catalogueId) ?? p.label ?? p.catalogueId).ToLowerInvariant();
                            if (label == want || label.Contains(want) || (want.Length > 3 && want.Contains(label))) { thing = p; o = x.o; pname = x.name; break; }
                        }
                        if (thing != null) break;
                    }
                    if (thing == null) return $"there is no {Arg("thing")} in {(Arg("from").Length > 0 ? "the " + Arg("from") : "anything that opens")}";
                    if (Hands.IsHeavy(thing.Bounds)) return $"the {want} is too big to carry";
                    var not = await GoTo(PieceTarget(o, pname), 0.9f);
                    if (not != null) return not;
                    var opened = await OpenUp(o, PartsFor(o, SpaceHolding(o, thing.Bounds.center)));
                    await Wait(0.4f);      // (a drawer's things ride out with it)
                    _lookAt = thing.transform; _lookPoint = thing.Bounds.center;
                    var got = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    StartCoroutine(hands.AiGrab(thing, ok => got.TrySetResult(ok)));
                    bool ok2 = await got.Task;
                    await ShutAgain(o, opened);
                    return ok2 ? $"you took the {Nice(hands.HeldLabel ?? want)} out of the {pname}{(opened.Count > 0 ? " and shut it" : "")}; you are holding it" : $"you couldn't get hold of the {want} in the {pname}";
                }
                case "tip_out":
                {
                    if (hands == null || hands.Held == null) return "you aren't holding anything";
                    var vessel = hands.Held.GetComponent<Vessel>();
                    if (vessel == null) return "you can only tip out a pan, pot, dish, plate or bowl";
                    string where = Arg("where").ToLowerInvariant();
                    if (where.Contains("bin") || where.Contains("rubbish") || where.Contains("trash")) return await IntoBin(where.Contains("wheel"));
                    var s = vessel.S;
                    if (s.water <= 0.02f) return s.bits.Count > 0 ? "there is no water in it to pour away; food goes in the trash can (tip_out into the trash can)" : "it is empty";
                    var sink = Sink.All.Where(x => x != null && x.isActiveAndEnabled && x.Key != null && x.name != "Vanity_Basin").OrderBy(x => (x.transform.position - _me.transform.position).sqrMagnitude).FirstOrDefault()
                               ?? Sink.All.Where(x => x != null && x.Key != null).OrderBy(x => (x.transform.position - _me.transform.position).sqrMagnitude).FirstOrDefault();
                    if (sink == null) return "there is no sink";
                    var col = sink.GetComponentInChildren<Collider>();
                    var t = new Target { name = "sink", kind = "thing", transform = sink.transform, point = sink.Spout, col = col };
                    var not = await GoTo(t, 0.9f);
                    if (not != null) return not;
                    bool food = s.bits.Count > 0;
                    string what = food ? (s.dish ?? Food.DishName(s)) : null;
                    Kitchen.Do("tip", new JObject { ["k"] = vessel.Key, ["to"] = sink.Key });
                    await Wait(0.8f);
                    return food ? $"you drained the {what} at the sink: the water is gone and the {what} is still in the {Nice(hands.HeldLabel)}" : "you poured the water away down the sink";
                }
                case "take_out_trash":
                {
                    if (hands == null) return "your hands aren't working";
                    if (hands.Held != null && !Kitchen.IsBag(hands.Held.catalogueId)) return "your hands are full: put the " + Nice(hands.HeldLabel) + " down first";
                    if (hands.Held == null)
                    {
                        var bin = Placed.All.Values.Where(p => p != null && p.gameObject.activeInHierarchy && Kitchen.IsKitchenBin(p.catalogueId) && Kitchen.FillOf(p.key) > 0)
                            .OrderBy(p => (p.transform.position - _me.transform.position).sqrMagnitude).FirstOrDefault();
                        if (bin == null) return "the kitchen trash can is empty: there's no trash to take out";
                        var not = await GoTo(ThingTarget(bin, "kitchen trash can"), 1.0f);
                        if (not != null) return not;
                        var before = new HashSet<string>(Placed.All.Values.Where(p => p != null && Kitchen.IsBag(p.catalogueId)).Select(p => p.key));
                        Kitchen.Do("bag", new JObject { ["b"] = bin.key });
                        Placed bag = null;
                        for (float t = 0; t < 4f && bag == null; t += 0.2f)
                        {
                            await Wait(0.2f);
                            bag = Placed.All.Values.FirstOrDefault(p => p != null && Kitchen.IsBag(p.catalogueId) && !before.Contains(p.key));
                        }
                        if (bag == null) return "you couldn't get the bag out of the trash can";
                        var bt = ThingTarget(bag, "trash bag");
                        var walked = await WalkTo(bt, 0.45f);
                        if (walked.StartsWith("you are")) await StepIn(bt, 0.55f, true);
                        var got = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                        StartCoroutine(hands.AiGrab(bag, ok => got.TrySetResult(ok)));
                        if (!await got.Task) return "you tied the bag and set it by the trash can, but couldn't pick it up";
                    }
                    var into = await IntoBin(true);
                    if (hands.Held != null && Kitchen.IsBag(hands.Held.catalogueId)) return into + "; you are still holding the bag of trash";
                    return "you took the trash out: " + into;
                }
            }
            return "there is no such action";
        }

        /// <summary>What is kept where (for kitchen_look): the fridge, the pantry, the cupboards; and the bins.</summary>
        string StorageText()
        {
            var lines = new List<string>();
            foreach (var (o, name) in Storage())
            {
                if (name.Contains("bin") || name.Contains("trash can")) continue;
                var inside = ContentsOf(o);
                if (inside.Count == 0) continue;
                bool kitchen = inside.Any(p => p.GetComponent<FoodItem>() != null || p.GetComponent<Vessel>() != null);
                if (!kitchen) continue;
                string open = o.Parts.Any(p => p.open) ? " (standing open)" : "";
                lines.Add($"in the {name}{open}: {ListThings(inside)}");
            }
            var kb = NearestBin(false);
            var wb = NearestBin(true);
            string bins = "";
            if (kb != null) bins += $"The kitchen trash can is {Kitchen.HowFull(kb)}{(Kitchen.Full(kb) ? " (take_out_trash)" : "")}. ";
            if (wb != null) bins += $"The wheeled trash can {(Kitchen.AtTheFront(wb.Bounds.center) ? "is out by the front gate" : "is outside the house")}, {Kitchen.HowFull(wb)}; the garbage collectors empty it {Kitchen.BinDaySaid} at {Kitchen.CollectHour}, if it is out by the front gate.";
            return (lines.Count > 0 ? "Put away: " + string.Join("; ", lines) + ". " : "") + bins;
        }
    }
}
