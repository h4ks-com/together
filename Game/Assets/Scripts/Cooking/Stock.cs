using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>
    /// What the kitchen starts with, put where it belongs the first time the house is played: food in the fridge and
    /// the pantry, pans in the cupboards by the cooker, plates and bowls in the wall cupboard, the chopping board on
    /// the worktop. Everything is an ordinary thing afterwards (moved, eaten, bought again).
    /// </summary>
    public static class Stock
    {
        /// <summary>The game that decides, once per saved house.</summary>
        public static void IfNew()
        {
            if (!Kitchen.Decides) return;
            var net = NetGame.Instance;
            if (net != null) Wallet.Daily(net.playerName);
            Basics();
            if (Kitchen.Stocked) Tableware();
            if (Kitchen.Stocked) Appliances();
        }

        /// <summary>A toaster by the kettle and a microwave at the other end of the worktop, for a kitchen that has
        /// neither (once per house; one moved away or sold afterwards isn't put back).</summary>
        static void Appliances()
        {
            if (Kitchen.StockedAppliances) return;
            var run = Find("kitchen_run_long");
            if (run == null) return;
            Vector3 anchor = run.transform.position;
            bool Has(string id) => Placed.All.Values.Any(p => p != null && p.gameObject.activeInHierarchy && p.catalogueId == id
                && (p.transform.position - anchor).sqrMagnitude < 8f * 8f && Mathf.Abs(p.transform.position.y - anchor.y) < 2.5f);
            var sink = Sink.All.Where(s => s != null && s.isActiveAndEnabled).OrderBy(s => (s.transform.position - anchor).sqrMagnitude).FirstOrDefault();
            Vector3 sinkAt = sink != null ? sink.Spout : anchor;
            var kettle = Placed.All.Values.Where(p => p != null && p.gameObject.activeInHierarchy && (p.catalogueId == "kettle" || p.catalogueId == "samovar")
                && (p.transform.position - anchor).sqrMagnitude < 8f * 8f).OrderBy(p => (p.transform.position - sinkAt).sqrMagnitude).FirstOrDefault();
            int n = 0;
            if (!Has("toaster"))
            {
                Physics.SyncTransforms();
                Vector3 near = kettle != null ? kettle.transform.position : sinkAt;
                if (kettle != null && BesideOnWorktop(kettle, "toaster", out var at)) { Put("toaster", at, run.transform.rotation); n++; }
                else foreach (var counter in Counters(run, near))
                    if (FreeWorktopSpot(counter, "toaster", near, out at)) { Put("toaster", at, counter.transform.rotation); n++; break; }
            }
            if (!Has("microwave"))
            {
                Physics.SyncTransforms();
                // as far along the run from the sink as there's room (the corner end, away from the water)
                var b = Bounds(run.gameObject);
                Vector3 along = b.size.x > b.size.z ? Vector3.right : Vector3.forward;
                Vector3 far = Vector3.Dot(sinkAt - b.center, along) > 0 ? b.center - along * (b.size.x > b.size.z ? b.extents.x : b.extents.z) : b.center + along * (b.size.x > b.size.z ? b.extents.x : b.extents.z);
                foreach (var counter in Counters(run, far))
                    if (FreeWorktopSpot(counter, "microwave", far, out var at)) { Put("microwave", at, counter.transform.rotation); n++; break; }
            }
            Kitchen.StockedAppliances = true;
            Kitchen.SaveSoon();
            Debug.Log($"[Cook] a toaster and a microwave for the worktop: {n} put out");
        }

        static void Basics()
        {
            if (Kitchen.Stocked) return;
            if (Placed.All.Values.Any(p => p != null && p.catalogueId != null && (p.catalogueId.StartsWith("food_") || p.catalogueId.StartsWith("cook_")))) { Kitchen.Stocked = true; Kitchen.SaveSoon(); return; }
            var fridge = Find("fridge");
            var pantry = Find("pantry");
            var run = Find("kitchen_run_long");
            var wall = Find("kitchen_wall_double");
            if (fridge == null && run == null) { Debug.Log("[Cook] no kitchen to stock in this house"); return; }
            int n = 0;
            if (fridge != null)
            {
                n += Fill(fridge, s => s.name.StartsWith("shelf_1"), "milk", "butter", "cheese", "egg", "egg", "egg");
                n += Fill(fridge, s => s.name.StartsWith("shelf_2"), "chicken", "bacon", "sausage", "egg", "egg", "egg");
                n += Fill(fridge, s => s.name.StartsWith("shelf_3"), "fish", "steak", "strawberry", "tomato", "tomato");
                n += Fill(fridge, s => s.name.Contains("crisper"), "carrot", "carrot", "pepper", "broccoli", "mushroom", "mushroom");
            }
            var dry = pantry ?? run;
            if (dry != null)
            {
                n += Fill(dry, s => s.name == "shelf_3" || pantry == null, "pasta", "rice", "flour", "sugar");
                n += Fill(dry, s => s.name == "shelf_4" || pantry == null, "bread", "chocolate", "banana", "banana", "apple", "apple");
                n += Fill(dry, s => s.name == "shelf_2" || pantry == null, "potato", "potato", "potato", "onion", "onion");
            }
            if (run != null)
            {
                n += FillIds(run, s => s.name == "cupboard_2_floor", "cook_pot", "cook_dish");
                n += FillIds(run, s => s.name == "cupboard_2_shelf", "cook_bowl", "cook_bowl");
            }
            var plates = wall ?? run;
            if (plates != null) n += FillIds(plates, s => s.name.EndsWith("_floor") || s.name.EndsWith("_shelf"), "cook_plate", "cook_plate", "cook_plate", "cook_plate");
            // the pan on the cooker, the board on the worktop
            var cooker = Cooker.All.FirstOrDefault(c => c != null && c.GetComponent<HouseOpenable>() != null) ?? Cooker.All.FirstOrDefault(c => c != null);
            if (cooker != null) { Put("cook_pan", cooker.RingPoint(0), cooker.transform.rotation); n++; }
            var spot = GameObject.Find("Spot_ChoppingBoard");
            if (spot != null) { Put("cook_board", spot.transform.position, spot.transform.rotation); n++; }
            else if (run != null)
            {
                var b = Bounds(run.gameObject);
                Put("cook_board", new Vector3(b.center.x, b.max.y, b.center.z) + run.transform.right * (b.size.x > b.size.z ? b.extents.x : b.extents.z) * 0.55f, run.transform.rotation); n++;
            }
            Kitchen.Stocked = true;
            Kitchen.SaveSoon();
            Debug.Log($"[Cook] the kitchen is stocked: {n} things");
        }

        /// <summary>Mugs, a teacup, glasses and the cutlery: in the wall cupboard beside the plates, the cutlery tray in the
        /// top drawer, two mugs out by the kettle, the tea towel in the next drawer. Once per house (a house stocked before
        /// they were made gets them the first time this runs).</summary>
        static void Tableware()
        {
            if (Kitchen.StockedTable) return;
            if (Placed.All.Values.Any(p => p != null && p.catalogueId != null && (Drinks.Cups.Contains(p.catalogueId) || p.catalogueId == "cutlery_tray"))) { Kitchen.StockedTable = true; Kitchen.SaveSoon(); return; }
            var run = Find("kitchen_run_long");
            var wall = Find("kitchen_wall_double");
            var cups = wall ?? run;
            if (cups == null) return;
            int n = FillIds(cups, s => s.name.StartsWith("cupboard_2"), "teacup", "teacup", "mug_tall", "glass_tumbler", "glass_tumbler", "glass_tall", "glass_tall");
            if (run != null)
            {
                n += FillIds(run, s => s.name == "drawer_1_1", "cutlery_tray");
                n += FillIds(run, s => s.name == "drawer_1_2", "tea_towel");
            }
            int out_ = 0;
            // the kitchen's own kettle (not one on a shop shelf down the street); a kitchen without one gets one by the sink
            Vector3 anchor = (run ?? wall).transform.position;
            var sink = Sink.All.Where(s => s != null && s.isActiveAndEnabled).OrderBy(s => (s.transform.position - anchor).sqrMagnitude).FirstOrDefault();
            Vector3 sinkAt = sink != null ? sink.Spout : anchor;
            Placed KettleHere() => Placed.All.Values.Where(p => p != null && p.gameObject.activeInHierarchy && (p.catalogueId == "kettle" || p.catalogueId == "samovar")
                    && (p.transform.position - anchor).sqrMagnitude < 6f * 6f && Mathf.Abs(p.transform.position.y - anchor.y) < 2f)
                .OrderBy(p => (p.transform.position - sinkAt).sqrMagnitude).FirstOrDefault();
            var kettle = KettleHere();
            if (kettle == null && run != null && FreeWorktopSpot(run, "kettle", sinkAt, out var kat))
            {
                Put("kettle", kat, run.transform.rotation); n++;
                Physics.SyncTransforms();
                kettle = KettleHere();
                Debug.Log("[Cook] the kitchen had no kettle: one is on the worktop by the sink");
            }
            if (kettle != null)
                foreach (var id in new[] { "mug_hearts", "mug" })
                {
                    Physics.SyncTransforms();      // (the mug just put down is in the way of the next)
                    if (BesideOnWorktop(kettle, id, out var at)) { Put(id, at, kettle.transform.rotation); out_++; n++; }
                }
            if (out_ < 2) n += FillIds(cups, s => s.name.StartsWith("cupboard_2"), out_ == 0 ? new[] { "mug_hearts", "mug" } : new[] { "mug" });
            Kitchen.StockedTable = true;
            Kitchen.SaveSoon();
            Debug.Log($"[Cook] mugs, cups, glasses and cutlery put in the kitchen: {n} things ({out_} out by the kettle)");
        }

        /// <summary>The kitchen's counters (the run first, then the other runs, base units and islands of the same kitchen,
        /// nearest a point first): where an appliance could stand when the run's worktop is full.</summary>
        static List<Openable> Counters(Openable run, Vector3 near)
        {
            var list = Openable.All.Where(o => o != null && o != run && o.gameObject.activeInHierarchy && o.Model != null
                    && (o.Model.StartsWith("kitchen_run") || o.Model.StartsWith("kitchen_base") || o.Model.StartsWith("kitchen_island"))
                    && (o.transform.position - run.transform.position).sqrMagnitude < 9f * 9f && Mathf.Abs(o.transform.position.y - run.transform.position.y) < 1f)
                .OrderBy(o => (Bounds(o.gameObject).ClosestPoint(near) - near).sqrMagnitude).ToList();
            list.Insert(0, run);
            return list;
        }

        /// <summary>A free spot on the worktop beside this thing, for a mug: on the same surface, with nothing in the way.</summary>
        static bool BesideOnWorktop(Placed by, string id, out Vector3 at)
        {
            at = Vector3.zero;
            var b = by.Bounds;
            float baseY = b.min.y;
            var prefab = Resources.Load<GameObject>("Catalogue/" + id);
            var box = prefab != null ? prefab.GetComponent<BoxCollider>() : null;
            Vector3 size = box != null ? box.size : new Vector3(0.1f, 0.1f, 0.1f);
            foreach (float step in new[] { 0.06f, 0.16f, 0.26f })
                foreach (var dir in new[] { by.transform.right, -by.transform.right, -by.transform.forward })
                {
                    Vector3 p = new Vector3(b.center.x, baseY, b.center.z) + dir * (Mathf.Max(b.extents.x, b.extents.z) + size.x * 0.5f + step);
                    if (!Physics.Raycast(p + Vector3.up * 0.4f, Vector3.down, out var hit, 0.8f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (Mathf.Abs(hit.point.y - baseY) > 0.03f) continue;                      // the worktop, not the floor or a shelf
                    if (!Worktop(hit.collider)) continue;                                        // not the sink's rim, the dish rack, a chopping board
                    if (Physics.CheckBox(hit.point + Vector3.up * (size.y * 0.5f + 0.01f), size * 0.5f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
                    at = hit.point;
                    return true;
                }
            return false;
        }

        /// <summary>A free spot on top of a kitchen run for this thing, as near as can be to a point (the sink): on the
        /// worktop itself (not in the sink, not on the hob), with nothing in the way.</summary>
        static bool FreeWorktopSpot(Openable run, string id, Vector3 near, out Vector3 at)
        {
            at = Vector3.zero;
            var b = Bounds(run.gameObject);
            var prefab = Resources.Load<GameObject>("Catalogue/" + id);
            var box = prefab != null ? prefab.GetComponent<BoxCollider>() : null;
            Vector3 size = box != null ? box.size : new Vector3(0.2f, 0.25f, 0.2f);
            float best = float.MaxValue;
            bool found = false;
            // the worktop's height: what most of the run's top is (not a tap, a splashback or the bottom of the sink)
            var heights = new List<float>();
            for (float x = b.min.x + 0.1f; x < b.max.x - 0.1f; x += 0.08f)
                for (float z = b.min.z + 0.1f; z < b.max.z - 0.1f; z += 0.08f)
                    if (Physics.Raycast(new Vector3(x, b.max.y + 0.02f, z), Vector3.down, out var h, b.size.y + 0.02f, ~0, QueryTriggerInteraction.Ignore) && h.point.y > b.min.y + 0.5f)
                        heights.Add(Mathf.Round(h.point.y * 100f) / 100f);
            if (heights.Count == 0) return false;
            float top = heights.GroupBy(y => y).OrderByDescending(g => g.Count()).First().Key;
            int low = 0, notTop = 0, onHob = 0, bySink = 0, inWay = 0;
            var blockers = new Dictionary<string, int>();
            for (float x = b.min.x + 0.1f; x < b.max.x - 0.1f; x += 0.08f)
                for (float z = b.min.z + 0.1f; z < b.max.z - 0.1f; z += 0.08f)
                {
                    if (!Physics.Raycast(new Vector3(x, b.max.y + 0.02f, z), Vector3.down, out var hit, b.size.y + 0.02f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (Mathf.Abs(hit.point.y - top) > 0.02f) { low++; continue; }                // the worktop, not down in the sink
                    if (!Worktop(hit.collider)) { notTop++; continue; }
                    if (Cooker.All.Any(c => c != null && c.RingNear(hit.point, 0.3f) >= 0)) { onHob++; continue; }      // not on the hob
                    if (Sink.All.Any(s => s != null && s.isActiveAndEnabled && new Vector2(s.Basin.x - hit.point.x, s.Basin.z - hit.point.z).magnitude < 0.5f)) { bySink++; continue; }      // nor on the drainer
                    var hits = Physics.OverlapBox(hit.point + Vector3.up * (size.y * 0.5f + 0.012f), new Vector3(size.x * 0.5f + 0.02f, size.y * 0.5f, size.z * 0.5f + 0.02f), run.transform.rotation, ~0, QueryTriggerInteraction.Ignore);
                    if (hits.Length > 0)
                    {
                        inWay++;
                        foreach (var h in hits.Take(2)) { string n = h.GetComponentInParent<Placed>()?.catalogueId; if (string.IsNullOrEmpty(n)) n = h.name.StartsWith("Win_") || h.transform.parent == null ? h.name : h.transform.parent.name + "/" + h.name; blockers[n] = blockers.GetValueOrDefault(n) + 1; }
                        continue;
                    }
                    float d = (hit.point - near).sqrMagnitude;
                    if (d < best) { best = d; at = hit.point; found = true; }
                }
            if (!found) Debug.Log($"[Cook] no free spot on the worktop for a {id} (worktop at {top:0.00} m, {heights.Count} points: {low} lower, {notTop} not the worktop, {onHob} on the stovetop, {bySink} by the sink, {inWay} with something in the way: "
                + string.Join(", ", blockers.OrderByDescending(kv => kv.Value).Take(6).Select(kv => kv.Key + " " + kv.Value)) + ")");
            return found;
        }

        /// <summary>The worktop itself (a kitchen unit's top), not a sink, a dish rack or anything else standing on it.</summary>
        static bool Worktop(Collider c)
        {
            if (c == null || c.GetComponentInParent<Sink>() != null || c.GetComponentInParent<Vessel>() != null || c.GetComponentInParent<ChopBoard>() != null) return false;
            if (c.name.Contains("Sink") || c.name.Contains("Basin") || c.name.Contains("DishRack") || c.name.Contains("Hob")) return false;
            var placed = c.GetComponentInParent<Placed>();
            return placed == null || c.GetComponentInParent<Openable>() != null;
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs.Length > 0 ? rs[0].bounds : new Bounds(go.transform.position, Vector3.one * 0.3f);
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>The house's own piece of this sort if it has one (the fitted fridge), else any.</summary>
        internal static Openable Find(string model)
        {
            Openable any = null;
            foreach (var o in Openable.All)
            {
                if (o == null || !o.gameObject.activeInHierarchy || o.Model == null || !o.Model.Contains(model)) continue;
                if (o.GetComponent<HouseOpenable>() != null) return o;
                any = any ?? o;
            }
            return any;
        }

        static void Put(string id, Vector3 pos, Quaternion rot)
            => HouseLayout.Apply(new HouseLayout.State { key = HouseLayout.NewKey(), id = id, present = true, pos = pos, rot = rot }, true);

        static int Fill(Openable o, System.Func<Openable.Space, bool> which, params string[] ingredients)
            => FillIds(o, which, ingredients.Select(i => "food_" + i).ToArray());

        /// <summary>Stands these things in a row (then another row behind) on the floors of the chosen spaces.</summary>
        static int FillIds(Openable o, System.Func<Openable.Space, bool> which, params string[] ids)
        {
            var spaces = o.Spaces.Where(which).ToList();
            if (spaces.Count == 0) spaces = o.Spaces.ToList();
            if (spaces.Count == 0) return 0;
            int si = 0, done = 0;
            float x = 0, z = 0, rowDepth = 0;
            bool started = false;
            foreach (string id in ids)
            {
                var prefab = Resources.Load<GameObject>("Catalogue/" + id);
                if (prefab == null) { Debug.LogWarning("[Cook] nothing in the catalog called " + id); continue; }
                var box = prefab.GetComponent<BoxCollider>();
                Vector3 size = box != null ? box.size : Vector3.one * 0.1f;
                for (int tries = 0; tries < spaces.Count * 80 + 1; tries++)
                {
                    var sp = spaces[si % spaces.Count];
                    var b = sp.box;
                    if (!started) { x = b.min.x + 0.015f; z = b.max.z - 0.02f; rowDepth = 0; started = true; }      // (models face -z: the back of a space is its +z side... the front row goes nearest the door)
                    if (x + size.x > b.max.x - 0.01f && x > b.min.x + 0.02f) { x = b.min.x + 0.015f; z -= rowDepth + 0.015f; rowDepth = 0; }
                    if (z - size.z < b.min.z || size.y > b.size.y + 0.02f && spaces.Count > 1 && tries < spaces.Count)
                    {
                        si++; started = false;
                        continue;
                    }
                    Vector3 local = new Vector3(x + size.x / 2f, b.min.y + 0.002f, z - size.z / 2f);
                    Transform space = sp.part != null ? sp.part.t : o.transform;
                    Vector3 world = space.TransformPoint(local);
                    // on the shelf's own surface (a space's box can start a little below the shelf's top)
                    float look = Mathf.Min(0.1f, b.size.y * 0.5f);
                    // (only the cupboard's own shelf counts: not a packet put down beside this one a moment ago)
                    float top = float.NegativeInfinity;
                    foreach (var hit in Physics.RaycastAll(world + Vector3.up * look, Vector3.down, look + 0.03f, ~0, QueryTriggerInteraction.Ignore))
                        if (hit.collider.transform.IsChildOf(o.transform) && hit.collider.GetComponentInParent<Placed>() == o.GetComponentInParent<Placed>())
                            top = Mathf.Max(top, hit.point.y);
                    if (top > world.y) world.y = top + 0.001f;
                    // not into something already on this shelf (the plates put in before the cups): a little further along
                    Physics.SyncTransforms();
                    var own = o.GetComponentInParent<Placed>();
                    bool taken = Physics.OverlapBox(world + o.transform.up * (size.y * 0.5f + 0.006f), size * 0.48f, o.transform.rotation, ~0, QueryTriggerInteraction.Ignore)
                        .Any(c => c.GetComponentInParent<Placed>() is Placed p && p != own && !c.transform.IsChildOf(o.transform));
                    if (taken) { x += 0.03f; continue; }
                    Put(id, world, o.transform.rotation);
                    x += size.x + 0.015f;
                    rowDepth = Mathf.Max(rowDepth, size.z);
                    done++;
                    break;
                }
            }
            return done;
        }

        /// <summary>Just inside the front door, facing in: where a delivery is left.</summary>
        public static void DoorSpot(out Vector3 at, out Quaternion rot)
        {
            // the door with the outside on one side of it that is nearest the kitchen (or the first one found)
            Vector3 kitchen = Vector3.zero;
            var fridge = Find("fridge");
            if (fridge != null) kitchen = fridge.transform.position;
            float best = float.MaxValue;
            at = kitchen + Vector3.forward; rot = Quaternion.identity;
            bool found = false;
            foreach (var d in World.Door.All)
            {
                if (d == null || d.secret || d.Along == Vector3.zero) continue;
                Vector3 across = Vector3.Cross(Vector3.up, d.Along).normalized;
                Vector3 mid = d.Doorway + Vector3.up * 0.3f;
                var a = HousePlan.At(mid + across * 0.9f); var b = HousePlan.At(mid - across * 0.9f);
                if ((a == null) == (b == null)) continue;      // both inside, or both out
                Vector3 inward = a != null ? across : -across;
                float dist = (d.Doorway - kitchen).sqrMagnitude + (Mathf.Abs(d.Doorway.y - kitchen.y) > 1.5f ? 1e6f : 0f);
                if (dist >= best) continue;
                best = dist; found = true;
                var room = a ?? b;
                at = d.Doorway + inward * 0.9f + d.Along * 0.0f;
                at.y = room.Floor;
                rot = Quaternion.LookRotation(inward, Vector3.up);
            }
            if (!found)
            {
                var me = Together.Media.Radio.LocalPlayer();
                if (me != null) { at = me.transform.position + me.transform.forward * 0.9f; rot = me.transform.rotation; }
            }
            if (Physics.Raycast(at + Vector3.up * 1.0f, Vector3.down, out var hit, 2.5f, ~0, QueryTriggerInteraction.Ignore)) at.y = hit.point.y;
        }
    }
}
