using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Cooking;
using Together.Net;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// What the host has given friends: a room of the house and/or one of the street's houses, each tied to the friend's
    /// computer (as names are). The owner has build mode there: they move, add, take away and recolour things, and paper
    /// and paint its walls and floors; things they add from the catalogue are paid from their bank at the shop's
    /// prices. They can't change its size or shape (the plan and street editors stay the host's), or anything outside
    /// it. Their Home store deliveries go to their own house's door. The host's building stays free and unlimited.
    /// Kept beside the house (property.json) by the host; everyone in the room is sent the table.
    /// </summary>
    public static class Property
    {
        [Serializable]
        public class Owner { public string print, name; public List<string> rooms = new List<string>(), plots = new List<string>(), towns = new List<string>(); }

        static List<Owner> _owners;
        public static event Action Changed;
        static string FilePath => Path.Combine(Application.persistentDataPath, "property.json");

        static List<Owner> Owners
        {
            get
            {
                if (_owners != null) return _owners;
                _owners = new List<Owner>();
                try { if (HouseLayout.SaveEnabled && File.Exists(FilePath)) _owners = JsonConvert.DeserializeObject<List<Owner>>(File.ReadAllText(FilePath)) ?? new List<Owner>(); }
                catch (Exception e) { Debug.LogWarning("[Property] couldn't read: " + e.Message); }
                return _owners;
            }
        }

        static void Save()
        {
            if (!HouseLayout.SaveEnabled) return;
            using var savingHere = Hitches.Took("saving", "the houses' owners"); try { File.WriteAllText(FilePath, JsonConvert.SerializeObject(Owners, Formatting.Indented)); }
            catch (Exception e) { Debug.LogWarning("[Property] couldn't save: " + e.Message); }
        }

        static bool InRoomAsGuest { get { var net = NetGame.Instance; return net != null && net.InRoom && !net.IsHost; } }
        static bool Decides { get { var net = NetGame.Instance; return net == null || !net.InRoom || net.IsHost; } }

        public static Owner Of(string print) => print == null ? null : Owners.FirstOrDefault(o => o.print == print);
        /// <summary>Has this room of the house been given to somebody?</summary>
        public static bool RoomGiven(string id) => id != null && Owners.Any(o => o.rooms.Contains(id));
        public static bool HasAny(string print)
        {
            if (HasOwn(print)) return true;
            // two who are married and live together: each one's places are the other's too (Love.Hearts)
            try { string other = Together.Love.Hearts.HomePartner(print, out bool host); return host || (other != null && HasOwn(other)); } catch (Exception) { return false; }
        }
        static bool HasOwn(string print) { var o = Of(print); return o != null && (o.rooms.Count > 0 || o.plots.Count > 0 || o.towns.Count > 0); }
        public static bool Mine => HasAny(Identity.Print);

        /// <summary>The places the host can give, under a heading each: every room of the house, every house on the street but
        /// the shop, and every town building that has been opened up (all of it, or a room of it).</summary>
        public static List<(string id, string name, string group)> Places()
        {
            var l = new List<(string, string, string)>();
            foreach (var r in HousePlan.Rooms) l.Add(("room:" + r.id, r.FullName, "The house"));
            if (Street.Doc != null) foreach (var p in Street.Doc.plots.Where(p => !p.shop && p.house != null)) l.Add(("plot:" + p.id, p.name + " (a house on the street)", "The street"));
            foreach (var b in TownOpen())
            {
                string what = Together.Town.Opened.NameOf(b);
                l.Add(("town:" + b.id, "All of " + what, what));
                foreach (var r in HousePlan.RoomsOf("town:" + b.id)) l.Add(("room:" + r.id, $"{r.name} ({StoreyOf(r)})", what));
            }
            // (the homes in the clouds, for whoever has been there)
            var sky = World.Finds.All.Find(q => q.name == World.SkyTown.Name); if (sky != null && World.Finds.Has(sky)) foreach (var h in World.SkyTown.Homes()) l.Add((SkyMark + h.n, h.name.StartsWith("Could") ? $"Home {h.n}, empty" : $"Home {h.n}, \"{h.name}\"", World.SkyTown.Name));
            // (and the shells under the sea that have a door one can get in by)
            var sea = World.Finds.All.Find(q => q.name == World.SeaTown.Name); if (sea != null && World.Finds.Has(sea)) foreach (var h in World.SeaTown.Homes) if (h.wide >= 0.45f) l.Add((SeaMark + h.n, h.empty ? $"\"{h.Called}\", empty" : h.name != null ? $"\"{h.name}\"" : h.at, World.SeaTown.Name));
            return l;
        }
        const string SkyMark = "town:sky-", SeaMark = "town:sea-";
        static IEnumerable<Together.Town.TownPlan.Building> TownOpen() { var t = Together.Town.Town.One; return t != null && t.Plan != null ? t.Plan.buildings.Where(b => b.Open) : Enumerable.Empty<Together.Town.TownPlan.Building>(); }
        static string StoreyOf(HousePlan.Room r) { var t = Together.Town.Town.One; foreach (var b in TownOpen()) if (r.house == "town:" + b.id) { var d = Together.Town.Opened.SiteDoc("town:" + b.id); var s = d?.StoreyOf(r.storey); if (s != null) return s.name.ToLowerInvariant(); } return r.storey; }

        /// <summary>The host gives or takes back a place.</summary>
        public static string Set(string print, string name, string place, bool on)
        {
            if (!Decides) return "Only the host can give rooms.";
            if (print == null || place == null) return "Nobody to give it to.";
            if (print == Identity.Print) return "It's your house already.";
            var o = Of(print);
            if (o == null) { o = new Owner { print = print, name = name }; Owners.Add(o); }
            if (name != null) o.name = name;
            if (o.towns == null) o.towns = new List<string>();
            var list = place.StartsWith("plot:") ? o.plots : place.StartsWith("town:") ? o.towns : o.rooms;
            string id = place.Substring(place.IndexOf(':') + 1);
            if (on)
            {
                // a place has one owner
                foreach (var other in Owners) if (other != o) { other.rooms.Remove(id); other.plots.Remove(id); other.towns?.Remove(id); }
                if (!list.Contains(id)) list.Add(id);
            }
            else list.Remove(id);
            Owners.RemoveAll(x => x.rooms.Count == 0 && x.plots.Count == 0 && (x.towns == null || x.towns.Count == 0));
            Save();
            Share();
            string where = Places().FirstOrDefault(p => p.id == place).name ?? id;
            Debug.Log($"[Property] {(on ? "gave" : "took back")} {where} {(on ? "to" : "from")} {name ?? print}");
            var net = NetGame.Instance;
            if (on && net != null && net.InRoom)
                foreach (var pl in net.Players)
                    if (net.PrintOfPlayer(pl.Key) == print)
                        net.SendEnvelope(pl.Key, "wallet", new JObject { ["said"] = $"{net.playerName} gave you {where}. Press B there to change what's in it; new things from the catalog are paid from your bank." }.ToString(Formatting.None));
            return null;
        }

        public static JArray Table() => JArray.FromObject(Owners);

        /// <summary>The host tells everyone (or someone who has just come in) who owns what.</summary>
        public static void Share(byte to = RelayProtocol.Everyone)
        {
            var net = NetGame.Instance;
            Changed?.Invoke();
            if (net == null || !net.InRoom || !net.IsHost) return;
            net.SendEnvelope(to, "wallet", new JObject { ["property"] = Table() }.ToString(Formatting.None));
        }

        public static void Heard(JArray t)
        {
            _owners = t.ToObject<List<Owner>>() ?? new List<Owner>();
            foreach (var o in _owners) if (o.towns == null) o.towns = new List<string>();
            Changed?.Invoke();
        }

        /// <summary>Is this spot in something this computer owns?</summary>
        public static bool Owns(string print, Vector3 at)
        {
            if (OwnsOwn(print, at)) return true;
            // two who are married and live together: each one's places are the other's too; married to the host, everything nobody else was given
            try
            {
                string other = Together.Love.Hearts.HomePartner(print, out bool host);
                if (host) return !Owners.Any(x => x.print != print && OwnsOwn(x.print, at));
                return other != null && OwnsOwn(other, at);
            }
            catch (Exception) { return false; }
        }
        static bool OwnsOwn(string print, Vector3 at)
        {
            var o = Of(print);
            if (o == null) return false;
            if (o.towns != null && o.towns.Any(x => x.StartsWith("sky-"))) { int h = World.SkyTown.HomeAt(at); if (h > 0) return o.towns.Contains("sky-" + h); }
            if (o.towns != null && o.towns.Any(x => x.StartsWith("sea-"))) { var h = World.SeaTown.HomeAt(at); if (h != null) return o.towns.Contains("sea-" + h.n); }
            var room = HousePlan.At(at);
            if (room != null && o.rooms.Contains(room.id)) return true;
            // all of a town building: any room of it
            if (room != null && room.house != null && room.house.StartsWith("town:") && o.towns != null)
            {
                string bid = room.house.Substring(5); int slash = bid.IndexOf('/'); if (slash >= 0) bid = bid.Substring(0, slash);
                if (o.towns.Contains(bid)) return true;
            }
            var plot = Street.PlotAt(new Vector2(-at.x, -at.z));
            return plot != null && !plot.shop && o.plots.Contains(plot.id);
        }

        /// <summary>The door of the buyer's own house on the street, just inside the gate.</summary>
        public static bool DeliveryDoor(string print, out Vector3 at, out Quaternion rot)
        {
            at = default; rot = Quaternion.identity;
            var o = Of(print);
            var plot = o != null && Street.Doc != null ? Street.Doc.plots.FirstOrDefault(p => o.plots.Contains(p.id) && p.house != null) : null;
            if (plot == null)
            {
                // else their town building: on the step before its front
                var b = o != null && o.towns != null ? TownOpen().FirstOrDefault(x => o.towns.Contains(x.id)) : null;
                if (b == null)
                {
                    // else their home in the clouds: on its floor
                    foreach (var q in World.SkyTown.Homes()) if (o != null && o.towns != null && o.towns.Contains("sky-" + q.n)) { at = q.at; return true; }
                    foreach (var q in World.SeaTown.Homes) if (o != null && o.towns != null && o.towns.Contains("sea-" + q.n)) { at = Physics.Raycast(q.Room, Vector3.down, out var bottom, q.size, 1, QueryTriggerInteraction.Ignore) ? bottom.point + Vector3.up * 0.02f : q.Room; return true; }
                    return false;
                }
                var step = b.Centre + b.Out * (b.D / 2 + 1.1f); var w = PlanDoc.World(step.x, step.y, 0); w.y = 400f;
                at = Physics.Raycast(w, Vector3.down, out var th, 900f, ~0, QueryTriggerInteraction.Ignore) ? th.point : new Vector3(w.x, b.z, w.z);
                rot = Quaternion.LookRotation(new Vector3(b.Out.x, 0, b.Out.y), Vector3.up);      // (facing in: the map's way out, turned round, in the world)
                return true;
            }
            var g = plot.Gate; var outward = plot.Out;
            var inward = new Vector3(outward.x, 0, outward.y);      // (the plan's way out, in the world, turned round)
            var p0 = new Vector3(-g.x, 40f, -g.y) + inward * 1.6f;
            at = Physics.Raycast(p0, Vector3.down, out var h, 80f, ~0, QueryTriggerInteraction.Ignore) ? h.point : new Vector3(p0.x, 0, p0.z);
            rot = Quaternion.LookRotation(inward, Vector3.up);
            return true;
        }

        // ------------------------------------------------------------------ an owner building

        /// <summary>A guest's build-mode change goes to the host to be checked; true if it was sent (not done here).</summary>
        public static bool AskHost(HouseLayout.State s)
        {
            if (Together.Ships.ShipRooms.Take(s)) return true;      // (the builder is at work aboard a ship)
            if (!InRoomAsGuest) return false;
            var j = new JObject { ["k"] = s.key, ["id"] = s.id ?? "", ["on"] = s.present, ["p"] = Flatpack.V(s.pos), ["r"] = new JArray(s.rot.x, s.rot.y, s.rot.z, s.rot.w) };
            NetGame.Instance.SendEnvelope(RelayProtocol.HostId, "wallet", new JObject { ["builddo"] = j }.ToString(Formatting.None));
            return true;
        }

        static string Model(string id)
        {
            string m = Together.Phone.PhotoPrints.Split(id ?? "", out _);
            int at = m.IndexOf('@'); if (at >= 0) m = m.Substring(0, at);
            return m;
        }

        /// <summary>The host: an owner's change is done if it is all within what they own (and paid for if it is new).</summary>
        public static void Request(byte from, JObject j)
        {
            var net = NetGame.Instance;
            if (net == null || !net.IsHost) return;
            string print = net.PrintOfPlayer(from), name = net.NameOf(from) ?? "Someone";
            var pp = ((string)j["p"] ?? "0,0,0").Split(',');
            var r = j["r"] as JArray;
            var s = new HouseLayout.State
            {
                key = (string)j["k"], id = (string)j["id"], present = (bool?)j["on"] ?? false,
                pos = new Vector3(float.Parse(pp[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(pp[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(pp[2], System.Globalization.CultureInfo.InvariantCulture)),
                rot = r != null && r.Count == 4 ? new Quaternion((float)r[0], (float)r[1], (float)r[2], (float)r[3]) : Quaternion.identity,
            };
            string no = null;
            Placed.All.TryGetValue(s.key ?? "", out var p);
            bool exists = p != null && p.gameObject.activeSelf;
            if (string.IsNullOrEmpty(s.key)) no = "That can't be changed.";
            else if (!HasAny(print)) no = "Only the host can change the house.";
            else if (exists && !Owns(print, p.Bounds.center) && !Owns(print, p.transform.position)) no = "That isn't in your rooms.";
            else if (s.present && !Owns(print, s.pos + Vector3.up * 0.3f)) no = "You can only put things in your own rooms.";
            else if (!exists && s.present)
            {
                string model = Model(s.id);
                if (s.id.StartsWith("clone:") || (!Wares.Sold(model) && !Together.Items.UserItems.Is(model))) no = "That isn't for sale.";      // (things made in Blender are free)
                else
                {
                    float price = Wares.PriceOf(model);
                    if (!Wallet.Spend(name, price, "the builder: " + (Wares.NameOf(model) ?? model))) no = $"Not enough money: the {Wares.NameOf(model)} is {Food.Money(price)}.";
                }
            }
            if (no == null) { HouseLayout.ApplyBy(from, s, true); Debug.Log($"[Property] {name} {(s.present ? "put" : "took away")} {s.id} ({s.key})"); return; }
            // not allowed: put it back as it is, for them
            net.SendBuildTo(exists ? HouseLayout.Current(s.key) : new HouseLayout.State { key = s.key, id = s.id, present = false }, from);
            net.SendEnvelope(from, "wallet", new JObject { ["said"] = no }.ToString(Formatting.None));
            Debug.Log($"[Property] {name}'s change to {s.key} turned down: {no}");
        }

        /// <summary>A guest papers or paints in their own rooms: the host checks each surface is theirs.</summary>
        public static bool AskPaint(IEnumerable<string> surfaces, string id)
        {
            if (!InRoomAsGuest) return false;
            NetGame.Instance.SendEnvelope(RelayProtocol.HostId, "wallet", new JObject { ["paintdo"] = new JObject { ["s"] = new JArray(surfaces.ToArray()), ["id"] = id ?? "" } }.ToString(Formatting.None));
            return true;
        }

        public static void PaintRequest(byte from, JObject j)
        {
            var net = NetGame.Instance;
            if (net == null || !net.IsHost) return;
            string print = net.PrintOfPlayer(from);
            var names = (j["s"] as JArray)?.Select(x => (string)x).ToList() ?? new List<string>();
            var ok = names.Where(n => Coverings.Centre(n) is Vector3 c && new[] { Vector3.zero, Vector3.right, Vector3.left, Vector3.forward, Vector3.back }.Any(d => Owns(print, c + d * 0.3f))).ToList();
            if (ok.Count < names.Count) net.SendEnvelope(from, "wallet", new JObject { ["said"] = "Only your own rooms' walls and floors can be changed." }.ToString(Formatting.None));
            if (ok.Count > 0) Coverings.PaintNamed(ok, (string)j["id"]);
        }
    }
}
