using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Fly;
using Together.Ships;
using UnityEngine;

namespace Together.AI
{
    /// <summary>What a companion does aboard in a fight or a leak: works a cannon, holds planks to a hole, pumps, calls orders to the crew, steps across to a ship alongside
    /// and helps herself. She walks there on her own feet, down the real stairs.</summary>
    public partial class AiAgent
    {
        static IEnumerable<JObject> GunnerTools() => new[]
        {
            Fn("ship_cannon", "Aboard a sailing ship with cannons: go to a cannon, load it and fire it at the ship you are fighting, a few times. Only smoke and a boom; nobody is ever hurt, only ships can be damaged, and only when it is fair (black flags up, not in a harbor).", ("side", "port, starboard, bow or stern; empty: wherever the target is"), ("shots", "how many times to fire, 1 to 6; 0 only loads"), ("shot", "round (hull), chain (sails) or salute (just smoke, a greeting)")),
            Fn("ship_repair", "Aboard a ship that is damaged: hold planks to the holes, or work the pumps to get the water out.", ("do", "patch or pump"), ("seconds", "how long at most, 10 to 90")),
            Fn("ship_order", "Aboard a ship with a hired crew: call an order.", ("order", "fire port, fire starboard, hold fire, load round, load chain, load salute, patch, pump, ports open, ports shut, flag black, flag own, grapple, plunder, cast hooks")),
            Fn("ship_board", "When a beaten merchant ship is held alongside: step across to her, take a kind of cargo over or open her strongbox, or step back.", ("do", "across, take, strongbox or back"), ("what", "for take: which goods; empty: the best there is")),
        };
        static readonly HashSet<string> GunnerToolNames = new HashSet<string> { "ship_cannon", "ship_repair", "ship_order", "ship_board" };
        List<Vector3> _shipWay; float _shipWayTill; Ship.Gun _gunJob; int _gunShots; string _gunSide; byte _gunWas; static bool _gunHears;

        async Task<bool> WalkShip(Ship s, Vector3 to, float close = 0.6f)
        {
            if (_me.AboardSpot >= 0) _me.LeaveSpot(); if ((_me.AboardAt - to).magnitude < close) return true; _shipWay = ShipPath.Find(s, _me.AboardAt, to); if (_shipWay == null) return false; _shipWayTill = Time.time + 60;
            while (_shipWay != null && _me.Aboard == s && Time.time < _shipWayTill) await Wait(0.2f); _shipWay = null; return _me.Aboard == s && (_me.AboardAt - to).magnitude < close + 1.2f;
        }

        /// <summary>Each frame aboard a ship: along the way she is walking, and her hands at a gun. True: seen to.</summary>
        bool GunnerSteps(Ship s)
        {
            if (!_gunHears) { _gunHears = true; ShipFights.AiHears += w => Observe(w, 2); }
            if (_shipWay != null)
            {
                if (_shipWay.Count == 0) { _shipWay = null; return true; } var d = _shipWay[0] - _me.AboardAt; d.y = 0; if (d.magnitude < 0.22f) { _shipWay.RemoveAt(0); return true; } var w = s.transform.TransformDirection(d); w.y = 0; float want = Quaternion.LookRotation(w).eulerAngles.y; _yaw = Mathf.MoveTowardsAngle(_yaw, want, 400 * Time.deltaTime); if (Mathf.Abs(Mathf.DeltaAngle(_yaw, want)) < 35) _me.aiMove = new Vector3(0, 0, Mathf.Min(_me.walkSpeed, d.magnitude * 6 + 0.4f)); return true;
            }
            var g = _gunJob; if (g == null) return false; if (Ship.ManGun != g) { Ship.AiHand.hold = false; return false; }
            var h = Ship.AiHand; var at = ShipFights.Target(s, g.Side); s.Muzzle(g, out var m, out _); var dir = s.transform.TransformDirection(Quaternion.Euler(-2, g.c.yaw, 0) * Vector3.forward); bool can = ShipGuns.Shot(g.shot).ball == false; if (at != null) { var k = ShipGuns.Shot(g.shot); can = ShipGuns.Solve(m, at.AimSpot(_gunShots * 3 + 1, k), at.Velocity - s.Velocity, g.K.speed * k.speed, out dir, out _) && s.Point(g, dir, out _, out _); }
            h.look = dir; _yaw = Quaternion.LookRotation(new Vector3(dir.x, 0, dir.z)).eulerAngles.y; if (g.stage != _gunWas) { if (g.stage == 0 && _gunWas == 3) _gunShots--; _gunWas = g.stage; h.hold = false; return true; }
            if (g.stage < 3) h.hold = true; else h.hold = _gunShots > 0 && can && g.Ready && Mathf.Abs(g.yaw - g.wantYaw) < 0.5f && Mathf.Abs(g.pitch - g.wantPitch) < 0.4f && !h.hold; return true;
        }

        async Task<string> DoGunner(string name, JObject a)
        {
            if (!(_me.Aboard is Ship s)) return "you aren't aboard a ship"; string A(string k) => ((string)a[k] ?? "").Trim().ToLowerInvariant(); float N(string k, float or) => float.TryParse(A(k), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : or;
            switch (name)
            {
                case "ship_order": { string o = A("order"); ShipFights.Said = null; string r = s.GunOrder(o); if (r == null) return "nobody aboard knows that order"; if (r.Length == 0) { await Wait(1.2f); r = ShipFights.Said ?? "aye"; } return r; }
                case "ship_repair":
                {
                    float till = Time.time + Mathf.Clamp(N("seconds", 45), 10, 90); if (A("do").StartsWith("pump"))
                    {
                        if (s.Pumps == 0) return "she has no pumps"; int i = -1; float bd = 1e9f; for (int k = 0; k < s.Pumps; k++) if (!s.Taken(s.PumpSpot(k))) { float d = (s.spots[s.PumpSpot(k)].at - _me.AboardAt).sqrMagnitude; if (d < bd) { bd = d; i = s.PumpSpot(k); } } if (i < 0) return "somebody is at the pumps already"; if (s.state.water <= 0.002f) return "she is dry, there's nothing to pump";
                        if (!await WalkShip(s, s.spots[i].at)) return "you couldn't get to the pumps"; float was = s.state.water; _me.TakeSpot(i); Ship.AiPump = true; while (Time.time < till && _me.Aboard == s && s.state.water > 0.001f && !s.Sinking) await Wait(0.3f); Ship.AiPump = false; if (_me.AboardSpot >= 0) _me.LeaveSpot(); return $"you pumped: the water in her went from {was * 100:0}% to {s.state.water * 100:0}%";
                    }
                    int done = 0; while (Time.time < till && _me.Aboard == s && s.state.holes.Count > 0)
                    {
                        string h = s.state.holes.OrderBy(q => (s.HoleIn(q) - _me.AboardAt).sqrMagnitude).First(); var to = s.HoleIn(h); if (!await WalkShip(s, to, 1.4f)) return done > 0 ? $"you patched {done}, and couldn't get to the next one" : "you couldn't get to the hole"; if (!s.state.holes.Contains(h)) continue; s.BeginPatch(h); Ship.AiPatch = true; float t = Time.time + 15; while (Time.time < t && Ship.PatchHole == h) await Wait(0.2f); Ship.AiPatch = false; if (s.state.holes.Contains(h)) await Wait(0.6f); if (!s.state.holes.Contains(h)) done++;
                    }
                    return s.state.holes.Count == 0 ? done > 0 ? $"you patched {done}: she has no open hole left" : "there's no hole in her" : $"you patched {done}, {s.state.holes.Count} left";
                }
                case "ship_cannon":
                {
                    string side = A("side"); if (side.Length == 0) side = new[] { "port", "starboard", "bow", "stern" }.FirstOrDefault(q => ShipFights.Target(s, q) != null) ?? "port"; var g = s.guns.Where(q => !q.None && q.Side == side && !s.Taken(q.spot)).OrderBy(q => (s.spots[q.spot].at - _me.AboardAt).sqrMagnitude + (q.stage < 3 ? 4 : 0)).FirstOrDefault(); if (g == null) return $"there's no free cannon to {side}";
                    if (!await WalkShip(s, s.spots[g.spot].at)) return "you couldn't get to the cannon"; if (s.Taken(g.spot)) return "somebody else took that cannon"; string shot = A("shot"); if (g.stage < 2 && shot.Length > 0) g.shot = (ShipGuns.Shots.FirstOrDefault(q => shot.StartsWith(q.id)) ?? ShipGuns.Shots[0]).id; int want = Mathf.Clamp((int)N("shots", 1), 0, 6);
                    _me.TakeSpot(g.spot); _gunShots = want; _gunWas = g.stage; _gunJob = g; float till = Time.time + 20 + want * 16; while (Time.time < till && _me.Aboard == s && Ship.ManGun != g) await Wait(0.1f); while (Time.time < till && _me.Aboard == s && Ship.ManGun == g && (_gunShots > 0 || want == 0 && g.stage < 3)) await Wait(0.2f);
                    _gunJob = null; Ship.AiHand.hold = false; if (_me.AboardSpot >= 0) _me.LeaveSpot(); int fired = want - Mathf.Max(0, _gunShots); if (want == 0) return "she is loaded and ready"; var at = ShipFights.Target(s, side); return fired == 0 ? at == null ? "you loaded her, but there's no ship on that side you may fire on" : "you loaded her, but couldn't get her to bear" : $"you fired {fired} time{(fired == 1 ? "" : "s")}" + (ShipFights.Said != null ? ". " + ShipFights.Said : "");
                }
                case "ship_board":
                {
                    string what = A("do"); var o = s.Grappled; if (what.StartsWith("across") || what.StartsWith("back")) { if (o == null) return "there's no ship held alongside"; if (!ShipLoot.Crossing(s, o, out var la, out var lb)) return "there's nowhere to step across"; if (!await WalkShip(s, la)) return "you couldn't get to the plank"; _me.StepOver(o, lb); return $"you stepped across to {ShipFights.NameOf(o)}"; }
                    if (!s.Merchant) return "step across to the merchant first"; var said = new TaskCompletionSource<string>(); if (what.StartsWith("strong")) ShipAsk.Send("strongbox", new JObject { ["ship"] = s.key }, (ok, w) => said.TrySetResult(w));
                    else { string q = A("what"); var c = s.state.cargo.Where(x => x.n > 0).OrderByDescending(x => ShipTrade.Good(x.id)?.price ?? 0).ToList(); var pick = c.FirstOrDefault(x => q.Length > 0 && (ShipTrade.Name(x.id).ToLowerInvariant().Contains(q) || q.Contains(x.id))) ?? c.FirstOrDefault(); if (pick == null) return "her hold is empty"; ShipAsk.Send("unload", new JObject { ["ship"] = s.key, ["good"] = pick.id }, (ok, w) => said.TrySetResult(w)); }
                    await Task.WhenAny(said.Task, Wait(11)); return said.Task.IsCompleted ? said.Task.Result : "nothing came of it";
                }
            }
            return "there is no such action";
        }
    }
}
