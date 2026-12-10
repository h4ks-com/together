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
    /// the street, to the corner shop and to the neighbours' gates, and come home again; she knows where she is out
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
                Add("the street", OnPlan(new Vector2((big.x0 + big.x1) / 2, Mathf.Min(big.y0, big.y1) - 4f)), "road pavement sidewalk out");
            }
            var keeper = ShopkeeperSettings.Current;
            string keeperName = Shopkeeper.NameNow;
            string keeperHome = Shopkeeper.HomeName();
            foreach (var p in doc.plots)
            {
                if (p.shop)
                {
                    Add(string.IsNullOrWhiteSpace(p.name) ? "the corner shop" : p.name, OnPlan(p.Centre), "the corner shop shop shopping " + keeperName.ToLowerInvariant());
                    Add("outside the shop", OnPlan(p.Gate + p.Out * 0.9f), "shop door shop front");
                    continue;
                }
                bool hers = p.name == keeperHome;
                Add("the gate of " + p.name, OnPlan(p.Gate + p.Out * 0.9f), (p.name ?? "").ToLowerInvariant() + (hers ? " " + keeperName.ToLowerInvariant() + "'s house " + keeperName.ToLowerInvariant() : " neighbour"));
            }
            return list;
        }

        /// <summary>Where a point out of doors is, in words: "on the street", "in the corner shop", "by Rose Cottage".</summary>
        static string StreetWhere(Vector3 world)
        {
            var doc = Street.Doc;
            if (doc == null) return "outside";
            var plot = Street.PlotAt(world);
            if (plot != null)
            {
                var inside = HousePlan.At(world);
                string name = plot.shop ? (string.IsNullOrWhiteSpace(plot.name) ? "the corner shop" : plot.name) : plot.name;
                if (plot.shop) return inside != null ? "in " + name : "outside " + name;
                return inside != null ? "inside " + name + " (someone else's home)" : "by " + name;
            }
            var big = StreetDoc.Home;
            var m = PlanDoc.Plan(world);
            if (m.x >= Mathf.Min(big.x0, big.x1) && m.x <= Mathf.Max(big.x0, big.x1) && m.y >= Mathf.Min(big.y0, big.y1) && m.y <= Mathf.Max(big.y0, big.y1)) return "in the garden of the house, outside";
            return "out on the street";
        }

        /// <summary>What she is told about the world beyond the front door.</summary>
        static string StreetSaid()
        {
            if (Street.Doc == null || Street.Root == null)
                return "This house is the whole world just now: there is no street outside to go out to.";
            var shop = Street.Doc.plots.FirstOrDefault(p => p.shop);
            string shopName = shop == null ? null : string.IsNullOrWhiteSpace(shop.name) ? "the corner shop" : shop.name;
            var others = Street.Doc.plots.Where(p => !p.shop).Select(p => p.name).Where(n => !string.IsNullOrWhiteSpace(n)).ToList();
            return "The house stands on a street. You can go out of the front door, through the front gate and along the street, and come home again, on foot (walk_to the front gate, the street"
                + (shopName != null ? $", {shopName}" : "") + (others.Count > 0 ? ", or a neighbour's gate" : "") + "). "
                + (shopName != null ? $"{shopName} is kept by {Shopkeeper.NameNow}, who lives on the street and keeps shop hours. " : "")
                + (others.Count > 0 ? "The other houses (" + string.Join(", ", others.Take(6)) + ") are other people's homes: knock and wait, and never go in uninvited. " : "")
                + "Go out when you have a reason or feel like it (a walk, the shop, to see someone), and say so to whoever you are with. Out of doors, only people near you hear you, and you hear only what is near.";
        }

        /// <summary>Arriving somewhere out of doors: where she is and who is about.</summary>
        string OutsideText()
        {
            var me = _me.transform.position;
            var sb = new StringBuilder("You are " + StreetWhere(me) + ".");
            var near = People().Where(p => p.transform != null && Vector3.Distance(p.transform.position, me) < 18f).Select(p => p.name).ToList();
            if (Shopkeeper.Instance != null && Shopkeeper.Instance.Present)
            {
                var at = Shopkeeper.Position;
                if (Vector3.Distance(at, me) < 18f && !near.Contains(Shopkeeper.NameNow)) near.Add(Shopkeeper.NameNow + " (who keeps the corner shop)");
            }
            sb.Append(near.Count > 0 ? " About: " + string.Join(", ", near) + "." : " Nobody is about.");
            return sb.ToString();
        }
    }
}
