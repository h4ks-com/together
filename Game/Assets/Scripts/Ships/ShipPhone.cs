using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Cooking;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>The phone's Ships app: what it shows (words and numbers of the game's own, nothing else), and the one thing it does: showing the way to a ship.</summary>
    public static class ShipPhone
    {
        public static JObject State()
        {
            var o = new JObject { ["mine"] = new JArray(), ["harbors"] = new JArray(), ["yards"] = new JArray() }; try
            {
                var me = Media.Radio.LocalPlayer(); foreach (var h in Marked.Where(q => q.shipyard))
                    ((JArray)o["yards"]).Add(new JObject { ["id"] = h.id, ["name"] = h.name, ["far"] = me == null ? null : FarSaid(me.transform.position, h.Shop), ["builds"] = string.Join(" or ", Shipyard.Hulls.Select(q => $"a {q.name.ToLowerInvariant()} for {Food.Money(q.price)} (or {Food.Money(Shipyard.Down(q))} now and the rest later)")) });
                foreach (var s in ShipBook.All.Where(q => ShipBook.May(q, ShipBook.Me)))
                {
                    var p = ShipTrade.PlaceOf(s); var harm = new List<string>(); if (s.holes.Count > 0) harm.Add(N(s.holes.Count, "hole")); if (s.patched.Count > 0) harm.Add(N(s.patched.Count, "patch", "patches")); if (s.torn.Count > 0) harm.Add(N(s.torn.Count, "torn sail")); if (s.fallen.Count > 0) harm.Add(N(s.fallen.Count, "mast") + " down");
                    var cargo = new JArray(s.cargo.OrderByDescending(c => c.n).Select(c => new JObject { ["name"] = ShipTrade.Name(c.id), ["n"] = c.n })); foreach (var g in s.stowed.GroupBy(q => q).Take(20)) cargo.Add(new JObject { ["name"] = Player.Inventory.Cap(ShipSmall.NameOf(g.Key)), ["n"] = g.Count() });
                    string spares = string.Join(", ", Shipyard.Spares.Where(q => s.spares.GetValueOrDefault(q.id) > 0).Select(q => $"{q.name} {s.spares[q.id]}"));
                    ((JArray)o["mine"]).Add(new JObject { ["key"] = s.key, ["name"] = string.IsNullOrEmpty(s.name) ? "No name yet" : s.name, ["kind"] = Shipyard.Of(s.plan)?.name ?? "Ship", ["where"] = s.sunk ? "under water" : ShipHarbor.Said(p), ["hull"] = R(s.hull), ["water"] = R(s.water), ["load"] = R(ShipTrade.Used(s) / (float)Mathf.Max(1, ShipTrade.Most(s))), ["harm"] = string.Join(", ", harm), ["crew"] = $"{s.crew} of {ShipTrade.CrewMost(s.plan)}", ["spares"] = spares.Length > 0 ? spares : "none", ["dust"] = s.dust.Count == 0 && s.dustLeft <= 0 ? "none" : N(s.dust.Count, "canister"), ["owed"] = s.owed > 0 ? Food.Money(s.owed) : null, ["cargo"] = cargo });
                }
                foreach (var l in ShipTrade.Last.OrderByDescending(q => q.Value.day))
                {
                    var h = ShipHarbor.Of(l.Key); if (h == null) continue; double ago = ShipTrade.Day - l.Value.day; JArray L(IEnumerable<KeyValuePair<string, float>> q) => new JArray(q.Take(6).Select(g => new JObject { ["name"] = ShipTrade.Name(g.Key), ["price"] = Food.Money(g.Value) }));
                    ((JArray)o["harbors"]).Add(new JObject { ["name"] = h.name, ["when"] = ago < 0.2 ? "just now" : ago < 1 ? "earlier today" : ago < 2 ? "yesterday" : $"{(int)ago} days ago", ["sells"] = L(l.Value.asks.Where(g => h.makes.Contains(g.Key)).OrderBy(g => g.Value)), ["pays"] = L(l.Value.pays.Where(g => h.wants.Contains(g.Key)).OrderByDescending(g => g.Value)) });
                }
            }
            catch (Exception e) { Debug.LogWarning("[Harbor] the phone's page: " + e.Message); } return o;
        }
        static double R(float f) => Math.Round(Mathf.Clamp01(f), 2); static string N(int n, string one, string many = null) => n == 1 ? "1 " + one : n + " " + (many ?? one + "s");
        /// <summary>The harbors that stand on the maps: the docks of the land that have a shipyard, from the start, and every other one once I have been there.</summary>
        public static IEnumerable<ShipHarbor> Marked => ShipHarbor.All.Where(h => h.kind == "town" && h.shipyard || ShipTrade.Last.ContainsKey(h.id));
        public static int Stamp => ShipHarbor.All.Count == 0 ? 0 : 1 + ShipTrade.Last.Count;
        /// <summary>"1.1 km northeast of you".</summary>
        static string FarSaid(Vector3 from, Vector3 to)
        {
            var d = to - from; d.y = 0; float m = d.magnitude; if (m < 40) return "right here"; string[] way = { "north", "northeast", "east", "southeast", "south", "southwest", "west", "northwest" };
            return (m < 950 ? $"{Mathf.RoundToInt(m / 10) * 10} m " : (m / 1000).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " km ") + way[Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 360f) / 45f) % 8] + " of you";
        }
        /// <summary>What the page asked for; the answer in words.</summary>
        public static string Do(JObject a)
        {
            var yard = a["yard"] == null ? null : ShipHarbor.Of(a.S("yard")); if (yard != null) return !Marked.Contains(yard) ? "That harbor isn't on your map yet." : UI.Waypoints.OnSpot(yard.Shop, yard.name) == null ? "There are too many waypoints already." : $"The way to {yard.name} is on your map.";
            var s = ShipBook.Of(a.S("go")); if (s == null || !ShipBook.May(s, ShipBook.Me)) return "She isn't in the book any more."; var ship = Ship.Of(s.key); var w = ship != null ? UI.Waypoints.On(ship.transform, ShipTrade.Called(s)) : UI.Waypoints.OnSpot(ShipTrade.PlaceOf(s), ShipTrade.Called(s)); return w == null ? "There are too many waypoints already." : $"The way to {ShipTrade.Called(s)} is on your map.";
        }
    }
}
