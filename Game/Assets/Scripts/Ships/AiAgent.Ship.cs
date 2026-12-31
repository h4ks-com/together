using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Fly;
using Together.Net;
using Together.Ships;
using UnityEngine;

namespace Together.AI
{
    /// <summary>A companion aboard a sailing ship: comes aboard by the gangway, goes after her friend over all the decks and into the pool's boat, takes the wheel, calls the
    /// orders of sailing, has the ship sail to a harbor, and gets off again where there is a pier. (Fighting and mending: AiAgent's gunner part.)</summary>
    public partial class AiAgent
    {
        static IEnumerable<JObject> ShipTools() => new[]
        {
            Fn("ship_sail", "Aboard a sailing ship: do one thing to sail her. You are told what came of it.", ("order", "take wheel, let go of wheel, full sail, half sail, furl sails, trim yards, anchor up, anchor down, hold course, autopilot off, heading (with a direction or degrees), tie up, cast off, open pool, shut pool, plank out, plank in, ring bell, take off (fly on Fairy Dust), land"), ("arg", "for heading: north, southwest, or degrees 0 to 359; for sails: one mast (fore, main, mizzen); else empty")),
            Fn("ship_go", "Aboard a sailing ship: have her sail by herself all the way to a harbor (or to where a person or a place is, over the sea). She finds the way round the land, tacks, and ties up or anchors at the end.", ("to", "a harbor's name, a person or a place")),
            Fn("ship_walk", "Aboard a sailing ship: walk to a place in her, over her decks and stairs.", ("to", "wheel, bow, main deck, cabin, galley, hold, guns, pool, gangway, pumps, bell, or a person aboard")),
        };
        static readonly HashSet<string> ShipToolNames = new HashSet<string> { "ship_sail", "ship_go", "ship_walk" };
        float _shipPlanAt, _shipLift, _shipLiftTill; bool _shipComing; Target _shipFor;

        async Task<string> DoShip(string name, JObject a)
        {
            if (!(_me.Aboard is Ship s)) return "you aren't aboard a ship (get_aboard one that lies at a pier)"; string A(string k) => ((string)a[k] ?? "").Trim(); if (name == "ship_walk") return await ShipWalk(s, A("to"));
            if (name == "ship_go")
            {
                string to = A("to"); if (to.Length == 0) return "say where to. Harbors: " + string.Join(", ", ShipHarbor.All.Select(x => x.name)); var h = ShipHarbor.Of(to) ?? ShipHarbor.All.FirstOrDefault(x => to.Length > 2 && (x.name.ToLowerInvariant().Contains(to.ToLowerInvariant()) || to.ToLowerInvariant().Contains(x.name.ToLowerInvariant()))); if (h != null) return await ShipSay(s, "harbor", h.id);
                var t = Find(to); if (t == null) return $"there's no harbor called {to}, and you don't know a place of that name. Harbors: " + string.Join(", ", ShipHarbor.All.Select(x => x.name)); var p = ShipChart.Out(t.transform != null ? t.transform.position : t.point); var c = System.Globalization.CultureInfo.InvariantCulture; return await ShipSay(s, "waypoint", p.x.ToString("0.0", c) + "," + p.z.ToString("0.0", c));
            }
            string o = A("order").ToLowerInvariant(), arg = A("arg"); bool Has(params string[] w) => w.Any(o.Contains);
            if (Has("let go of", "leave the wheel", "let go wheel")) { if (_me.AtHelm) _me.LeaveSpot(); return "you let go of the wheel" + (s.PilotOn ? "; the autopilot has her" : ""); }
            if (Has("wheel", "helm") || o.StartsWith("steer")) { if (_me.AtHelm) return "you have the wheel already"; if (s.Steered) return "somebody else has the wheel"; int k = s.HelmSpot; if (k < 0 || !await WalkShip(s, s.spots[k].at)) return "you couldn't get to the wheel"; if (s.Steered) return "somebody else took the wheel"; _me.TakeSpot(k); return "you have the wheel. ship_sail with heading, hold course and sails sails her; ship_go takes her to a harbor"; }
            if (Has("take off", "fly")) { if (s.Flying) return "she is flying already"; if (s.DustLeft <= 0) return "there is no Fairy Dust in her sockets: she can't fly"; string no = await ToWheel(s); if (no != null) return no; if (s.Tied) s.Order("cast off"); if (s.state.anchored) s.Order("anchor", "up"); s.Order("sails", "full"); _shipLift = 1; _shipLiftTill = Time.time + 45; while (Time.time < _shipLiftTill && !s.Flying && _me.AtHelm) await Wait(0.5f); if (s.Flying) { _shipLiftTill = Time.time + 9; await Wait(9); s.Order("hold"); } else _shipLift = 0; return s.Flying ? $"she is flying, {s.High:0} m up, with {s.DustLeft:0} seconds of dust. The autopilot holds her; land brings her down" : "she didn't get up: she needs open water ahead for a run"; }
            if (o.StartsWith("land") || Has("come down")) { if (!s.Flying) return "she is on the water"; string no = await ToWheel(s); if (no != null) return no; if (s.PilotOn) s.Order("stop"); _shipLift = -1; _shipLiftTill = Time.time + 90; while (Time.time < _shipLiftTill && s.Flying && _me.AtHelm) await Wait(0.5f); _shipLift = 0; return s.Flying ? $"she is still {s.High:0} m up: there may be land below, she only comes down on the sea" : "she is down on the water"; }
            if (Has("heading", "course to")) return await ShipSay(s, "heading", arg.Length > 0 ? arg : o.Replace("heading", "")); if (Has("autopilot off", "stop")) return await ShipSay(s, "stop", ""); if (Has("hold", "autopilot")) return await ShipSay(s, "hold", ""); if (Has("tie", "moor", "berth")) return await ShipSay(s, "tie up", ""); if (Has("cast off")) return await ShipSay(s, "cast off", "");
            if (Has("anchor")) return await ShipSay(s, "anchor", Has("up", "weigh", "raise") ? "up" : "down"); if (Has("pool", "gate")) return await ShipSay(s, "gate", Has("shut", "close") ? "shut" : "open"); if (Has("plank")) return await ShipSay(s, "plank", Has("plank in", "back") ? "in" : "out"); if (Has("bell")) { s.Order("bell"); return "you rang the bell"; } if (Has("trim")) return await ShipSay(s, "trim", "");
            if (Has("sail", "furl")) return await ShipSay(s, "sails", (Has("furl", "in all", "no sail") ? "furled " : Has("half") ? "half " : "full ") + arg); return "nobody aboard knows that order";
        }
        async Task<string> ToWheel(Ship s) { if (_me.AtHelm) return null; if (s.Steered) return "somebody else has the wheel: ask them"; int k = s.HelmSpot; if (k < 0 || !await WalkShip(s, s.spots[k].at) || s.Steered) return "you couldn't get to the wheel"; _me.TakeSpot(k); return null; }
        /// <summary>An order called out, and what comes back (from another game it takes a moment).</summary>
        async Task<string> ShipSay(Ship s, string what, string arg) { _me.LastUseSaid = null; string r = s.Order(what, arg); if (!string.IsNullOrEmpty(r)) return r; for (int i = 0; i < 12 && string.IsNullOrEmpty(_me.LastUseSaid); i++) await Wait(0.2f); return string.IsNullOrEmpty(_me.LastUseSaid) ? "aye" : _me.LastUseSaid; }

        async Task<string> ShipWalk(Ship s, string to)
        {
            string low = to.ToLowerInvariant(); if (low.Length == 0) return "say where to"; var who = People().FirstOrDefault(p => p.name.ToLowerInvariant().Contains(low) || low.Contains(p.name.ToLowerInvariant())); var rp = who?.transform != null ? who.transform.GetComponent<RemotePlayer>() : null; if (rp != null) { if (rp.aboard != s.key) return $"{who.name} isn't aboard"; return await WalkShip(s, rp.aboardAt, 1.4f) ? $"you are with {who.name}" : $"you couldn't get to {who.name}"; }
            Vector3? at = null; string name = to; void Kind(string kind, string say) { var p = s.plan.places.FirstOrDefault(x => x.kind == kind); if (p != null) { at = p.At; name = say; } }
            if (low.Contains("wheel") || low.Contains("helm") || low.Contains("quarter")) Kind("helm", "the wheel"); else if (low.Contains("gangway") || low.Contains("rail")) Kind("gangway", "the gangway"); else if (low.Contains("bell") || low.Contains("bow")) Kind("bell", "the bow"); else if (low.Contains("pump")) Kind("pump", "the pumps"); else if (low.Contains("pool") || low.Contains("boat")) { if (s.HasPool) { at = s.PoolSide(Vector3.right); name = "the boat pool"; } } else if (low.Contains("plank")) Kind("plank", "the plank"); else if (low.Contains("capstan") || low.Contains("main deck") || low == "deck") Kind("capstan", "the main deck"); else if (low.Contains("map") || low.Contains("chart")) Kind("map_table", "the map table"); else if (low.Contains("gun") || low.Contains("cannon")) Kind("cannon_crew", "the guns");
            if (at == null) { var r = s.plan.rooms.FirstOrDefault(x => x.name != null && (x.name.ToLowerInvariant().Contains(low) || low.Contains(x.id) || low.Split(' ').Any(w => w.Length > 3 && x.name.ToLowerInvariant().Contains(w)))); if (r != null) { var a = ShipPlan.V(r.min); var b = ShipPlan.V(r.max); at = new Vector3((a.x + b.x) / 2, a.y, (a.z + b.z) / 2); name = "the " + r.name.ToLowerInvariant().Replace("the ", ""); } } if (at == null) return $"there's no {to} in her. Rooms: " + string.Join(", ", s.plan.rooms.Select(x => x.name).Distinct());
            return await WalkShip(s, s.Floor(at.Value), 0.9f) ? $"you are at {name}" : $"you couldn't get to {name}";
        }

        // ------------------------------------------------------------------ aboard, and off again

        /// <summary>To the gangway of a ship that lies at a pier, and up it.</summary>
        async Task<string> ShipAboard(Ship s)
        {
            var keep = _follow; if (InWater && FlatTo(s, _me.transform.position) < 9f) return _me.Board(s, -1) ? $"you climbed up the side of the {s.label}, out of the water" : "you couldn't get aboard"; if (!s.GangwayDown(out _, out var outer)) return s.Tied || s.Speed < 0.3f && FlatTo(s, _me.transform.position) < 60 ? $"the {s.label}'s gangway isn't out here" : $"the {s.label} isn't at a pier: {s.Whereabouts()}";
            if (Vector3.Distance(Flat(outer), Flat(_me.transform.position)) > 1.6f) { var went = await WalkTo(new Target { name = $"the {s.label}'s gangway", kind = "place", point = outer }, 1.2f); if (!went.StartsWith("you are") && Vector3.Distance(Flat(outer), Flat(_me.transform.position)) > 3f) { _follow = keep; return went; } } string no = s.Wait(); if (no != null) return no; if (_me.Aboard != null) return $"you are aboard the {s.label}"; if (_me.Seated) _me.StandUp(); _follow = keep; return _me.Board(s, -1) ? $"you are aboard the {s.label}, {s.Whereabouts()}. ship_walk, ship_sail and ship_go are for her" : $"you couldn't get aboard the {s.label}";
        }
        async Task ShipToGangway(Ship s) { if (_me.AboardSpot >= 0) _me.LeaveSpot(); if (s.GangwayDown(out var inner, out _)) await WalkShip(s, s.ToLocal(inner), 0.8f); }

        bool ShipStep(Ship s) { _me.aiMove = Vector3.zero; _me.aiHelm = Vector3.zero; GunnerSteps(s); return true; }
        /// <summary>Told to walk somewhere while aboard: over the decks if it is aboard too, else to the gangway first. True: seen to this frame.</summary>
        bool ShipOut(Ship s)
        {
            if (_corners == null) { _shipFor = null; return false; } var t = _walkTarget; if (t == null) return false; var rp = t.transform != null ? t.transform.GetComponent<RemotePlayer>() : null; bool here = rp != null && rp.aboard == s.key; if (_me.AboardSpot >= 0) _me.LeaveSpot();
            if (here)
            {
                if ((rp.aboardAt - _me.AboardAt).magnitude < 1.6f) { _shipWay = null; Finish(Arrived(t)); return true; } if (_shipFor != t || Time.time > _shipPlanAt) { _shipFor = t; _shipPlanAt = Time.time + 1.2f; _shipWay = ShipPath.Find(s, _me.AboardAt, rp.aboardAt); if (_shipWay == null) { Finish($"you couldn't find the way to {t.name} through the ship"); return true; } } return ShipStep(s);
            }
            if (ShipThing(s, t)) return true;
            if (!s.GangwayDown(out var inner, out _)) { _shipFor = null; Finish($"you are aboard the {s.label}, {s.Whereabouts()}: there's no way off her here"); return true; } var g = s.ToLocal(inner); var d = g - _me.AboardAt; if (new Vector2(d.x, d.z).magnitude < 0.9f && Mathf.Abs(d.y) < 1f) { _shipFor = null; _shipWay = null; return false; }      // (from here the usual way: off her, and on)
            if (_shipFor != t || _shipWay == null && Time.time > _shipPlanAt) { _shipFor = t; _shipPlanAt = Time.time + 2; _shipWay = ShipPath.Find(s, _me.AboardAt, g); if (_shipWay == null) { Finish("you couldn't find the way to the gangway"); return true; } } return ShipStep(s);
        }
        /// <summary>At the wheel: up or down when she was told to fly or land.</summary>
        void ShipHelm(Ship s) { if (_shipLift == 0) return; if (Time.time > _shipLiftTill || !_me.AtHelm) { _shipLift = 0; return; } _me.aiHelm = new Vector3(0, _shipLift, 0); }

        /// <summary>Whoever she follows is aboard a ship, or she is. True: nothing else to do about it.</summary>
        bool ShipFollow(RemotePlayer rp, Craft theirs)
        {
            if (_me.Aboard is SmallCraft boat && boat.docked && theirs == boat.home) { if (_me.AboardSpot >= 0) _me.LeaveSpot(); _me.StepOver(boat.home, boat.home.PoolSide(Vector3.right)); return true; }
            if (_me.Aboard is Ship s)
            {
                _lookAt = _follow.transform; if (_me.AtHelm || _gunJob != null || Ship.AiPump || Ship.AiPatch || Ship.PatchHole != null || s.LadderAt >= 0 || Time.time < _shipPlanAt) return true; _shipPlanAt = Time.time + 0.7f; Vector3 goal; float near = 2.4f;
                if (theirs == s) { if (rp.aboardAt.y > s.plan.height * 0.6f) { _shipWay = null; return true; } goal = rp.aboardAt; }      // (up in the nest there is room for one)
                else if (theirs is SmallCraft b && b.home == s && b.docked) { goal = s.PoolSide(_me.AboardAt); near = 0.8f; int free = b.First(_me.transform.position); if (free < 0) return true; if ((goal - _me.AboardAt).magnitude < 1.2f) { _shipWay = null; _me.StepOver(b, b.spots[free].at); _me.TakeSpot(free); Observe($"You got into the {b.label} with {_follow.name}", 1); return true; } }
                else if (theirs is Ship o && s.Grappled == o && ShipLoot.Crossing(s, o, out var la, out var lb)) { goal = la; near = 0.8f; if ((goal - _me.AboardAt).magnitude < 1.2f) { _shipWay = null; _me.StepOver(o, lb); return true; } }
                else if (theirs == null && s.GangwayDown(out var inner, out _) && Vector3.Distance(rp.transform.position, _me.transform.position) < 90f) { goal = s.ToLocal(inner); near = 0.7f; if ((goal - _me.AboardAt).magnitude < 1f) { _shipWay = null; _followPlanAt = Time.time + 1f; if (_me.Disembark(out _)) _yaw = _me.Yaw; return true; } }
                else { _shipWay = null; return true; }
                if ((goal - _me.AboardAt).magnitude < near) { _shipWay = null; return true; } if (_me.AboardSpot >= 0) _me.LeaveSpot(); _shipWay = ShipPath.Find(s, _me.AboardAt, goal); if (_shipWay != null && near > 2 && _shipWay.Count > 1 && theirs == s) { var last = _shipWay[_shipWay.Count - 1]; var back = _shipWay[_shipWay.Count - 2] - last; back.y = 0; if (back.magnitude > 1.4f) _shipWay[_shipWay.Count - 1] = last + back.normalized * 1.1f; } return true;
            }
            if (!(theirs is Ship t) || _me.Aboard != null) return false; if (_shipComing) return true; _lookAt = _follow.transform; float d = FlatTo(t, _me.transform.position); if (d > 220f) return false; if (InWater) { if (d < 7f) _me.Board(t, -1); return d < 7f; }
            if (!t.GangwayDown(out _, out _)) return d < 60f; ShipCome(t); return true;
        }
        async void ShipCome(Ship t) { _shipComing = true; try { var f = _follow; string r = await ShipAboard(t); if (_me.Aboard == t && f != null) Observe($"You went aboard the {t.label} with {f.name}", 1); else { _followPlanAt = Time.time + 4f; Debug.Log("[AI] not aboard the ship: " + r); } } catch (System.Exception e) { Debug.LogException(e); } finally { _shipComing = false; } }

        /// <summary>What she knows of the ship she is in.</summary>
        string ShipLine()
        {
            if (!(_me.Aboard is Ship s)) return ""; var at = _me.AboardAt; string room = s.plan.rooms.Where(r => r.min != null && at.x > r.min[0] && at.x < r.max[0] && at.z > r.min[2] && at.z < r.max[2] && at.y > r.min[1] - 0.6f && at.y < r.max[1]).OrderBy(r => (r.max[0] - r.min[0]) * (r.max[2] - r.min[2])).FirstOrDefault()?.name; string own = string.IsNullOrEmpty(s.state.name) ? "the " + s.label : $"\"{s.state.name}\", a {s.label}"; int set = Mathf.RoundToInt(s.SailSet * 100), kn = Mathf.RoundToInt(Mathf.Abs(s.Speed) * 1.944f); var w = s.Wind;
            return $"You are aboard {own}{(room != null ? $", in the {room.ToLowerInvariant().Replace("the ", "")}" : ", on deck")}: {s.Whereabouts()}, {kn} knots, {(set < 3 ? "sails furled" : $"{set}% of her sails set")}, the wind {Mathf.RoundToInt(w.magnitude * 1.944f)} knots out of the {Player.FirstPersonController.Heading(-w)}{(s.PilotOn ? ", the autopilot " + s.PilotWords : "")}{(s.Steered ? "" : ", nobody at the wheel")}{(s.DustLeft > 0 ? $", Fairy Dust for {s.DustLeft:0} seconds of flight" : "")}. Nearest harbors: {string.Join(", ", ShipHarbor.All.OrderBy(h => ShipHarbor.Flat(h.At, s.transform.position)).Take(4).Select(h => $"{h.name} {ShipHarbor.Flat(h.At, s.transform.position) / 1000f:0.0} km"))}.\n";
        }
    }
}
