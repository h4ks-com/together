using System.Collections.Generic;
using System.Linq;
using System.Text;
using Together.Build;
using Together.Cooking;
using UnityEngine;
using UnityEngine.AI;

namespace Together.AI
{
    /// <summary>
    /// Out of the house: the street the house stands on. She can go out of the front door and through the gate, along
    /// the street, to the supermarket and to the neighbours' gates, and come home again; she knows where she is out
    /// there, and who is about.
    /// </summary>
    public partial class AiAgent
    {
        bool _streetHooked;

        void StreetHook()
        {
            if (_streetHooked) return;
            _streetHooked = true;
            Street.Changed += () =>
            {
                if (this == null) return;
                _named.Clear();
                _navStale = true;
                _navDirtyAt = Time.time + 1f;
                Debug.Log("[AI] the street changed: her map is drawn again to take it in");
            };
            if (Street.Root != null) { _navStale = true; _navDirtyAt = Mathf.Max(_navDirtyAt, Time.time + 1f); }
        }

        static Vector3 Grounded(Vector3 w)
        {
            if (Physics.Raycast(w + Vector3.up * 4f, Vector3.down, out var h, 10f, ~0, QueryTriggerInteraction.Ignore)) w.y = h.point.y;
            if (NavMesh.SamplePosition(w, out var n, 1.5f, NavMesh.AllAreas)) return n.position;
            return w;
        }

        static Vector3 OnPlan(Vector2 m) => Grounded(PlanDoc.World(m.x, m.y, 0.05f));

        /// <summary>The places out of doors she knows by name.</summary>
        List<Target> StreetPlaces()
        {
            var list = new List<Target>();
            var doc = Street.Doc;
            if (doc == null || Street.Root == null) return list;
            void Add(string name, Vector3 at, string alias = "") => list.Add(new Target { name = name, kind = "place", point = at, alias = alias });
            if (Kitchen.FrontDoor(out var door, out var outward)) Add("outside the front door", Grounded(door + outward * 1.3f), "front door doorstep outside");
            if (Kitchen.FrontGate(out var gate))
            {
                Add("the front gate", Grounded(gate), "gate garden gate");
                var big = StreetDoc.Home;
                Add("the street", OnPlan(new Vector2((big.x0 + big.x1) / 2, Mathf.Min(big.y0, big.y1) - 4f)), "road sidewalk sidewalk out");
            }
            string keeperName = Npc.Keeper != null ? Npc.Keeper.Name : "shopkeeper";
            foreach (var p in doc.plots)
            {
                if (p.shop)
                {
                    Add(string.IsNullOrWhiteSpace(p.name) ? "the supermarket" : p.name, OnPlan(p.Centre), "the supermarket shop shopping " + keeperName.ToLowerInvariant());
                    Add("outside the store", OnPlan(p.Gate + p.Out * 0.9f), "store door storefront");
                    // inside the supermarket: its aisles and counters
                    var floor = ShopFloor.Current;
                    if (floor != null)
                    {
                        foreach (var a in floor.aisles) Add($"aisle {a.number} ({a.name})", Grounded(Vector3.Lerp(a.start, a.end, 0.15f)), $"aisle {a.number} {a.name.ToLowerInvariant()}");
                        if (floor.tills.Count > 0) Add("the registers", Grounded(floor.tills[0].customer), "register registers checkout pay");
                        if (floor.counterCustomer != Vector3.zero) Add("the deli counter", Grounded(floor.counterCustomer), "deli counter");
                        Add("the fruit and veg", Grounded(floor.door + floor.inward * 4.5f), "fruit veg vegetables produce");
                        // (asked for by name they were not to be found, and "the drinks fridge" was taken for the fridge in the kitchen at home)
                        if (floor.drinksAt != Vector3.zero) Add("the drinks fridges", Grounded(floor.drinksAt), "drinks fridge fridges cold drinks cooler soda pop juice chilled");
                        if (floor.freezersAt != Vector3.zero) Add("the freezers", Grounded(floor.freezersAt), "freezer freezers frozen ice cream");
                    }
                    continue;
                }
                // (whoever lives there: their house, by their names)
                var living = Npc.All.Where(n => n != null && n.Here && n.HomePlot() == p).Select(n => n.Name.ToLowerInvariant()).ToList();
                Add("the gate of " + p.name, OnPlan(p.Gate + p.Out * 0.9f), (p.name ?? "").ToLowerInvariant()
                    + (living.Count > 0 ? " " + string.Join(" ", living.Select(n => n + "'s house " + n)) : " neighbour"));
            }
            return list;
        }

        /// <summary>Where a point out of doors is, in words: "on the street", "in the supermarket", "by Rose Cottage".</summary>
        static string StreetWhere(Vector3 world)
        {
            if (Together.World.SkyTown.There && Together.World.SkyTown.Holds(world)) return SkyWhere(world); var under = Together.World.SeaTown.Where(world); if (under != null) return under;
            var doc = Street.Doc;
            if (doc == null) return "outside";
            var plot = Street.PlotAt(world);
            if (plot != null)
            {
                var inside = HousePlan.At(world);
                string name = plot.shop ? (string.IsNullOrWhiteSpace(plot.name) ? "the supermarket" : plot.name) : plot.name;
                if (plot.shop) return inside != null ? "in " + name : "outside " + name;
                return inside != null ? "inside " + name + " (someone else's home)" : "by " + name;
            }
            var town = TownWhere(world); if (town != null) return town;
            var big = StreetDoc.Home;
            var m = PlanDoc.Plan(world);
            if (m.x >= Mathf.Min(big.x0, big.x1) && m.x <= Mathf.Max(big.x0, big.x1) && m.y >= Mathf.Min(big.y0, big.y1) && m.y <= Mathf.Max(big.y0, big.y1)) return "in the yard of the house, outside";
            return "out on the street";
        }

        /// <summary>For checking the map (-tg-ai-doorprobe): the way through the front door, measured; then again with
        /// each door near it no longer cut out of the map.</summary>
        System.Collections.IEnumerator DoorProbe()
        {
            if (!Kitchen.FrontDoor(out var door, out var outward)) { Debug.Log("[Probe] no front door found"); yield break; }
            door.y = Physics.Raycast(door + outward * 0.3f + Vector3.up * 0.5f, Vector3.down, out var dh, 3f, ~0, QueryTriggerInteraction.Ignore) ? dh.point.y : 0f;
            Debug.Log($"[Probe] front door at {door}, out is {outward}");
            void Measure(string label)
            {
                var side = Vector3.Cross(Vector3.up, outward).normalized;
                var line = new System.Text.StringBuilder();
                for (float o = -1.5f; o <= 2.01f; o += 0.25f)
                {
                    var row = new System.Text.StringBuilder();
                    for (float s = -1.2f; s <= 1.21f; s += 0.2f)
                    {
                        var p = door + outward * o + side * s;
                        float floor = Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, out var fh, 2f, ~0, QueryTriggerInteraction.Ignore) ? fh.point.y : p.y;
                        bool on = NavMesh.SamplePosition(new Vector3(p.x, floor, p.z), out var hit, 0.12f, NavMesh.AllAreas);
                        row.Append(on ? '#' : '.');
                    }
                    line.Append($"\n[Probe]   {o:+0.00;-0.00} {row}");
                }
                NavMesh.SamplePosition(door - outward * 1.4f, out var a, 1f, NavMesh.AllAreas);
                NavMesh.SamplePosition(door + outward * 1.8f, out var b, 1f, NavMesh.AllAreas);
                var path = new NavMeshPath();
                NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path);
                float len = 0; for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                Debug.Log($"[Probe] {label}: from {a.position:0.00} to {b.position:0.00}: {path.status}, {path.corners.Length} corners, {len:0.0} m. Map across the doorway (rows: meters out; columns: side to side, # = walkable):{line}");
            }
            Measure("as it is");
            foreach (float o in new[] { 0.5f, 0.75f, 1.0f })
            {
                var p = door + outward * o;
                var hits = Physics.RaycastAll(p + Vector3.up * 2.5f, Vector3.down, 4f, ~0, QueryTriggerInteraction.Collide).OrderBy(h => -h.point.y);
                Debug.Log($"[Probe] what stands at {o:0.00} m out: " + string.Join("; ", hits.Select(h => $"{h.collider.name} ({h.collider.GetType().Name}{(h.collider.isTrigger ? ", trigger" : "")}) top {h.point.y:0.00}, box {h.collider.bounds.min.y:0.00}..{h.collider.bounds.max.y:0.00}, under {(h.collider.transform.parent != null ? h.collider.transform.parent.name : "-")}")));
                foreach (var c in Physics.OverlapSphere(p + Vector3.up * 0.9f, 0.3f, ~0, QueryTriggerInteraction.Collide))
                    Debug.Log($"[Probe]   near it at waist height: {c.name} ({c.GetType().Name}) {c.bounds.center:0.00} size {c.bounds.size:0.00}, obstacle {(c.GetComponent<NavMeshObstacle>() != null)}");
            }
            var near = Together.World.Door.All.Where(d => d != null && Vector3.Distance(new Vector3(d.Doorway.x, door.y, d.Doorway.z), door) < 2.5f).ToList();
            foreach (var d in near) Debug.Log($"[Probe] door {d.name}: locked {d.locked}, state {d.State}, at {d.Doorway:0.00}, cut out {(_doorWalls.TryGetValue(d, out var w) && w != null ? w.enabled.ToString() : "none")}");
            foreach (var d in near) if (_doorWalls.TryGetValue(d, out var w) && w != null) w.enabled = false;
            yield return null; yield return null; yield return new WaitForSeconds(0.5f);
            Measure("with no door cut out");
        }

        /// <summary>What she is told about the world beyond the front door.</summary>
        static string StreetSaid()
        {
            if (Street.Doc == null || Street.Root == null)
                return "This house is the whole world just now: there is no street outside to go out to.";
            var shop = Street.Doc.plots.FirstOrDefault(p => p.shop);
            string shopName = shop == null ? null : string.IsNullOrWhiteSpace(shop.name) ? "the supermarket" : shop.name;
            var others = Street.Doc.plots.Where(p => !p.shop).Select(p => p.name).Where(n => !string.IsNullOrWhiteSpace(n)).ToList();
            return "The house stands on a street. You can go out of the front door, through the front gate and along the street, and come home again, on foot (walk_to the front gate, the street"
                + (shopName != null ? $", {shopName}" : "") + (others.Count > 0 ? ", or a neighbor's gate" : "") + "). "
                + Npc.StreetPeopleSaid(shopName)
                + (shopName != null && ShopFloor.Current != null ? "Its layout: " + ShopFloor.Current.Guide().Replace("\n", "; ") + ". " : "")
                + (others.Count > 0 ? "The other houses (" + string.Join(", ", others.Take(6)) + ") are other people's homes: knock and wait, and never go in uninvited. " : "")
                + "Go out when you have a reason or feel like it (a walk, the store, to see someone), and say so to whoever you are with. Out of doors, only people near you hear you, and you hear only what is near.";
        }

        /// <summary>Arriving somewhere out of doors: where she is and who is about.</summary>
        string OutsideText()
        {
            var me = _me.transform.position;
            var sb = new StringBuilder("You are " + StreetWhere(me) + ".");
            LookAbout(); var near = People().Where(InSight).Select(p => p.name).ToList();
            foreach (var n in Npc.All)
            {
                if (n == null || !n.Present || Vector3.Distance(n.Position, me) > 18f || near.Contains(n.Name)) continue;
                near.Add(n.Name + (n.who.job == NpcDoc.Jobs.Keeper ? " (who keeps the supermarket)" : n.who.job == NpcDoc.Jobs.Clerk ? " (who works at the store)" : n.Title.Length > 0 ? " (the " + n.Title + ")" : " (who lives around here)"));
            }
            sb.Append(near.Count > 0 ? " About: " + string.Join(", ", near) + "." : " Nobody is about.");
            return sb.ToString();
        }
    }
}
