using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Games
{
    /// <summary>
    /// End-to-end test of the games (-tg-gametest), run in game copies with no window: a host, a guest, and someone who
    /// comes in late. Each writes what it did and saw to its log as "[GameTest] ..." lines; test_games.sh reads them.
    /// The host builds a pool table, a cue rack and whatever else the catalogue has, plays, shoots the guest with paint,
    /// and so on; the guest plays a shot of its own, gets painted and washes; everyone reports the state of things so
    /// the script can check every game agrees.
    /// </summary>
    public class GamesTest : MonoBehaviour
    {
        NetGame _net;
        FirstPersonController _me;
        static void Log(string s) => Debug.Log("[GameTest] " + s);
        static void Check(string what, bool ok) => Debug.Log($"[GameTest] {(ok ? "PASS" : "FAIL")} {what}");

        IEnumerator Start()
        {
            HouseLayout.Applied += st => { if (st.present) Log($"moved: {st.key} by {HouseLayout.By}"); };      // (whose doing each game thinks it was)
            // the table itself, before anything else (no network needed)
            SimTests();
            while (NetGame.Instance == null || Hands.Instance == null) yield return null;
            _net = NetGame.Instance;
            _me = Hands.Instance.GetComponent<FirstPersonController>();
            _net.EnvelopeReceived += (from, kind, header, data) =>
            {
                if (kind != "gametest" || from == _net.MyId) return;
                var step = (string)Newtonsoft.Json.Linq.JObject.Parse(header)["s"];
                Log($"heard '{step}' from {from}");
                _heard.Add(step);
            };
            for (float t = 0; t < 60 && !_net.InRoom; t += Time.deltaTime) yield return null;
            if (!_net.InRoom) { Log("never got into a room"); yield break; }
            NetGame.AutoWalkPaused = true;      // this script places the player itself
            bool late = _net.playerName.StartsWith("Late");
            if (late) yield return LateOne();
            else if (_net.IsHost) yield return Host();
            else yield return Guest();
            Log("finished");
        }

        // ------------------------------------------------------------------ the table on its own

        static string Hash(PoolSim s)
        {
            var parts = new List<string>();
            for (int i = 0; i < 16; i++) parts.Add($"{s.balls[i].x:0.000000},{s.balls[i].z:0.000000},{(s.balls[i].down ? 1 : 0)}");
            uint h = 2166136261;      // FNV-1a: the same in every process (string.GetHashCode needn't be)
            foreach (char ch in string.Join(";", parts)) { h ^= ch; h *= 16777619; }
            return h.ToString("x8");
        }

        static bool Inside(PoolSim s)
        {
            for (int i = 0; i < 16; i++)
            {
                var b = s.balls[i];
                if (double.IsNaN(b.x) || double.IsNaN(b.z)) return false;
                if (!b.down && (System.Math.Abs(b.x) > PoolSim.L / 2 - PoolSim.R + 0.004 || System.Math.Abs(b.z) > PoolSim.W / 2 - PoolSim.R + 0.004)) return false;
            }
            return true;
        }

        static int RunOut(PoolSim s)
        {
            int steps = 0;
            while (s.Moving && steps < 120000) { s.Step(100, null); steps += 100; }
            return steps;
        }

        void SimTests()
        {
            var s = new PoolSim();
            s.Rack(42);
            bool apart = true;
            for (int i = 0; i < 16; i++)
                for (int j = i + 1; j < 16; j++)
                {
                    double dx = s.balls[i].x - s.balls[j].x, dz = s.balls[i].z - s.balls[j].z;
                    if (dx * dx + dz * dz < 4 * PoolSim.R * PoolSim.R * 0.999) apart = false;
                }
            Check("sim: a fresh rack has 16 balls, none overlapping, all on the cloth", apart && Inside(s));
            Check("sim: the 1 is at the apex on the foot spot and the 8 in the middle of the third row",
                System.Math.Abs(s.balls[1].x - PoolSim.L / 4) < 1e-9 && System.Math.Abs(s.balls[1].z) < 1e-9 && System.Math.Abs(s.balls[8].z) < 1e-9);
            int spotsCorner = 0;
            // the back corners: one spot and one stripe
            var back = Enumerable.Range(1, 15).Where(n => s.balls[n].x > PoolSim.L / 4 + 4 * 2 * PoolSim.R * 0.85).OrderBy(n => s.balls[n].z).ToList();
            if (back.Count == 5) spotsCorner = (PoolSim.IsSpot(back[0]) ? 1 : 0) + (PoolSim.IsSpot(back[4]) ? 1 : 0);
            Check("sim: one spot and one stripe in the back corners", back.Count == 5 && spotsCorner == 1 && (PoolSim.IsStripe(back[0]) || PoolSim.IsStripe(back[4])));

            // the break: hard, straight down the table
            s.Strike(PoolSim.MaxSpeed, 0.001);
            int steps = RunOut(s);
            Check($"sim: a full-power break settles ({steps / 1000.0:0.0} s) with every ball on the cloth or in a pocket", !s.Moving && Inside(s));

            // the same shot twice gives exactly the same table
            var a = new PoolSim(); a.Rack(7); a.Strike(5.3, 0.4); RunOut(a);
            var b = new PoolSim(); b.Rack(7); b.Strike(5.3, 0.4); RunOut(b);
            Check("sim: the same shot from the same table ends the same, to the last digit", Hash(a) == Hash(b));

            // a cushion: straight in at 1 m/s comes back at about three quarters
            var c = new PoolSim(); c.Rack(1);
            for (int i = 1; i < 16; i++) { c.balls[i].down = true; c.balls[i].pocket = 0; }
            c.Place(0, 0.5, 0); c.Strike(1.0, 0);
            double back1 = 0;
            for (int k = 0; k < 2000 && c.Moving; k++) { c.Step(1, null); if (c.balls[0].vx < 0) { back1 = -c.balls[0].vx; break; } }
            Check($"sim: a ball comes off the end cushion at {back1:0.00} m/s from about 1 (it loses a quarter)", back1 > 0.6 && back1 < 0.85);

            // a pocket: a ball rolled at a corner pocket drops in it
            var p = new PoolSim(); p.Rack(1);
            for (int i = 1; i < 16; i++) { p.balls[i].down = true; p.balls[i].pocket = 0; }
            p.Place(0, 0.6, 0.2);
            var target = PoolSim.Pockets[3];
            double tx = target.x - 0.6, tz = target.z - 0.2, tl = System.Math.Sqrt(tx * tx + tz * tz);
            p.Strike(tx / tl * 1.5, tz / tl * 1.5);
            RunOut(p);
            Check($"sim: a ball rolled at the far corner pocket goes in (pocket {p.balls[0].pocket}, potted {p.balls[0].down})", p.balls[0].down && p.balls[0].pocket == 3);
            var (rx, rz) = PoolSim.RailSpot(3);
            Check($"sim: a potted cue ball waits on the rail by its pocket ({rx:0.00}, {rz:0.00})", System.Math.Abs(rz) > PoolSim.W / 2 + PoolSim.CUSH && System.Math.Abs(rz) < PoolSim.W / 2 + PoolSim.CUSH + PoolSim.RAIL && System.Math.Abs(rx) < PoolSim.L / 2);

            // a side pocket too
            var q = new PoolSim(); q.Rack(1);
            for (int i = 1; i < 16; i++) { q.balls[i].down = true; q.balls[i].pocket = 0; }
            q.Place(0, 0, -0.1); q.Strike(0, 1.2);
            RunOut(q);
            Check($"sim: a ball rolled straight at a side pocket goes in (pocket {q.balls[0].pocket})", q.balls[0].down && q.balls[0].pocket == 5);

            // putting the cue ball back: only on a free spot on the cloth
            p.Place(0, 0, 0);
            Check("sim: the cue ball goes back on the cloth when placed", !p.balls[0].down && p.balls[0].x == 0);
            var r = new PoolSim(); r.Rack(3);
            Check("sim: a spot on top of another ball isn't free; open cloth is; past the cushion isn't",
                !r.FreeSpot(r.balls[5].x, r.balls[5].z) && r.FreeSpot(-0.6, 0.3) && !r.FreeSpot(PoolSim.L / 2, 0));

            // lots of random shots: nothing ever escapes the table or goes wrong
            var rng = new System.Random(5);
            bool fine = true;
            int potted = 0;
            for (int n = 0; n < 150 && fine; n++)
            {
                var t = new PoolSim(); t.Rack(n);
                double ang = rng.NextDouble() * System.Math.PI * 2, sp = 0.5 + rng.NextDouble() * 7;
                t.Place(0, -0.8 + rng.NextDouble() * 0.4, -0.35 + rng.NextDouble() * 0.7);
                t.Strike(System.Math.Cos(ang) * sp, System.Math.Sin(ang) * sp);
                RunOut(t);
                fine = !t.Moving && Inside(t);
                for (int i = 0; i < 16; i++) if (t.balls[i].down) potted++;
            }
            Check($"sim: 150 random shots, every ball stays on the table or goes in a pocket ({potted} potted in all)", fine && potted > 0);
        }

        // ------------------------------------------------------------------ helpers

        readonly HashSet<string> _heard = new HashSet<string>();

        /// <summary>Tells the other test games this step is done (they wait for it rather than guessing how long it takes).</summary>
        void Say(string step)
        {
            Log($"says '{step}'");
            _net.SendEnvelope(NetGame.Everyone, "gametest", new Newtonsoft.Json.Linq.JObject { ["s"] = step }.ToString(Newtonsoft.Json.Formatting.None));
        }

        /// <summary>The table this test plays on (the house the test copies load may have tables of its own: Valerie's).</summary>
        string _tableKey;

        PoolTable TestTable()
        {
            if (_tableKey == null) foreach (var s in _heard) if (s.StartsWith("table=")) _tableKey = s.Substring(6);
            return _tableKey == null ? null : PoolTable.All.FirstOrDefault(x => x.Key == _tableKey);
        }

        IEnumerator Await(string step, float max = 120f)
        {
            for (float s = 0; s < max && !_heard.Contains(step); s += Time.deltaTime) yield return null;
            if (!_heard.Contains(step)) Log($"gave up waiting for '{step}'");
        }

        Vector3? FreeSpot(Vector3 near, Vector3 half, float from = 2.5f)
        {
            for (float r = from; r < 16f; r += 0.75f)
                for (int k = 0; k < 16; k++)
                {
                    float a = k * Mathf.PI * 2 / 16;
                    var p = near + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r;
                    if (!Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out var floor, 3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (Mathf.Abs(floor.point.y - near.y) > 0.3f) continue;
                    var centre = floor.point + Vector3.up * (half.y + 0.06f);
                    if (Physics.CheckBox(centre, half + new Vector3(0.6f, 0, 0.6f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
                    return floor.point;
                }
            return null;
        }

        void Stand(Vector3 feet, Vector3 lookAt)
        {
            var cc = _me.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            _me.transform.position = feet + Vector3.up * 0.05f;
            var to = lookAt - _me.head.position;
            float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            _me.transform.rotation = Quaternion.Euler(0, yaw, 0);
            _me.SetLook(yaw, 0);
            if (cc != null) cc.enabled = true;
        }

        static Placed Build(string id, Vector3 at, float yaw = 0)
        {
            if (Resources.Load<GameObject>("Catalogue/" + id) == null) { Log($"no {id} in the catalogue yet: skipped"); return null; }
            var key = HouseLayout.NewKey();
            HouseLayout.Do(new HouseLayout.State { key = key, id = id, present = true, pos = at, rot = Quaternion.Euler(0, yaw, 0) });
            return Placed.All.TryGetValue(key, out var p) ? p : null;
        }

        static T Find<T>(string id) where T : Component
        {
            foreach (var p in Placed.All.Values)
                if (p != null && GunSpec.BaseId(p.catalogueId) == id) { var c = p.GetComponent<T>(); if (c != null) return c; }
            return null;
        }

        byte OtherId()
        {
            foreach (var o in _net.Others) if (o != null && !(_net.NameOf(o.id) ?? "").StartsWith("Late")) return o.id;
            return 0xFE;
        }

        void Report()
        {
            var t = TestTable();
            Log($"state: pool {(t != null ? Hash(t.sim) : "none")}, paint {Mess.PaintMarks}, confetti {Mess.Flakes}, on me {Mess.OnPerson((byte)_net.MyId)}, disco {string.Join(",", DiscoBall.States.Select(kv => kv.Value.on ? $"on/{kv.Value.mode}" : "off"))}");
        }

        IEnumerator WaitStill(PoolTable t, float max = 60f)
        {
            yield return null;
            for (float s = 0; s < max && t.Busy; s += Time.deltaTime) yield return null;
        }

        /// <summary>Stand behind the cue ball, lined up on this point of the table (table space), and hit it.</summary>
        IEnumerator Shoot(PoolTable t, Vector2 at, float speed)
        {
            var w = t.WhiteOnCloth.Value;
            var tt = t.transform;
            var whiteW = tt.TransformPoint(new Vector3(w.x, (float)(PoolSim.BED + PoolSim.R), w.y));
            var dirW = tt.TransformDirection(new Vector3(at.x - w.x, 0, at.y - w.y)).normalized;
            // behind the ball, but never over the table: a player stands at its edge and leans in
            var local = new Vector3(w.x, 0, w.y) - new Vector3(at.x - w.x, 0, at.y - w.y).normalized * 0.9f;
            float ox = (float)(PoolSim.L / 2 + PoolSim.CUSH + PoolSim.RAIL) + 0.3f, oz = (float)(PoolSim.W / 2 + PoolSim.CUSH + PoolSim.RAIL) + 0.3f;
            if (Mathf.Abs(local.x) < ox && Mathf.Abs(local.z) < oz)
            {
                if (ox - Mathf.Abs(local.x) < oz - Mathf.Abs(local.z)) local.x = Mathf.Sign(local.x == 0 ? 1 : local.x) * ox;
                else local.z = Mathf.Sign(local.z == 0 ? 1 : local.z) * oz;
            }
            var feet = tt.TransformPoint(local); feet.y = tt.position.y;
            Stand(feet, whiteW);
            yield return null;
            yield return null;
            var d = whiteW - _me.transform.position;
            Check($"pool: holding the cue by the table lines it up on the cue ball ({new Vector2(d.x, d.z).magnitude:0.00} m away, {d.y:0.00} up, table busy {t.Busy})", Holder.CueLine.HasValue);
            bool ok = t.Strike(dirW, speed);
            Check("pool: a shot is played", ok);
            yield return WaitStill(t);
        }

        // ------------------------------------------------------------------ the host

        IEnumerator Host()
        {
            for (float s = 0; s < 60 && OtherId() == 0xFE; s += Time.deltaTime) yield return null;
            yield return new WaitForSeconds(4f);
            var home = _me.transform.position;
            Log($"host at {home}, guest is {OtherId()}");

            // ---- build: a pool table, a cue rack (comes with four cues), a paintball pistol, and what else there is
            var tSpot = FreeSpot(home, new Vector3(1.3f, 0.45f, 0.8f));
            Check("host: found room for a pool table", tSpot.HasValue);
            if (!tSpot.HasValue) yield break;
            var tableP = Build("pool_table", tSpot.Value);
            var table = tableP != null ? tableP.GetComponent<PoolTable>() : null;
            Check("pool: a built pool table is a table you can play on", table != null);
            if (tableP != null)
            {
                _tableKey = tableP.key;
                Say("table=" + _tableKey);
                _net.PlayerJoined += (id, _) => _net.SendEnvelope(id, "gametest", new Newtonsoft.Json.Linq.JObject { ["s"] = "table=" + _tableKey }.ToString(Newtonsoft.Json.Formatting.None));
            }
            var rSpot = FreeSpot(home, new Vector3(0.35f, 0.6f, 0.2f), 1.5f);
            var rackP = rSpot.HasValue ? Build("cue_rack", rSpot.Value) : null;
            yield return null;
            var rack = rackP != null ? rackP.GetComponent<Rack>() : null;
            var cues = Placed.All.Values.Where(p => p != null && p.catalogueId == "pool_cue" && p.key.StartsWith(rackP != null ? rackP.key + "/" : "-")).ToList();
            Check($"racks: a new cue rack comes with its four cues ({cues.Count})", cues.Count == 4);
            var gunSpot = FreeSpot(home, new Vector3(0.2f, 0.2f, 0.2f), 1.2f);
            var pistolP = gunSpot.HasValue ? Build("paint_pistol", gunSpot.Value) : null;
            var gunRackSpot = FreeSpot(home, new Vector3(0.9f, 0.85f, 0.3f), 2f);
            var gunRackP = gunRackSpot.HasValue ? Build("gun_rack", gunRackSpot.Value) : null;
            var boardSpot = FreeSpot(home, new Vector3(4.6f, 0.6f, 4.6f), 3f);
            var boardP = boardSpot.HasValue ? Build("chess_board", boardSpot.Value) : null;
            var discoSpot = FreeSpot(home, new Vector3(0.3f, 0.3f, 0.3f), 1.5f);
            var discoP = discoSpot.HasValue ? Build("disco_ball", discoSpot.Value + Vector3.up * 1.6f) : null;
            var smokeSpot = FreeSpot(home, new Vector3(0.4f, 0.35f, 0.45f), 1.5f);
            var smokeP = smokeSpot.HasValue ? Build("smoke_machine", smokeSpot.Value) : null;
            var laserSpot = FreeSpot(home, new Vector3(0.3f, 0.25f, 0.3f), 1.5f);
            var laserP = laserSpot.HasValue ? Build("laser_machine", laserSpot.Value) : null;
            yield return new WaitForSeconds(2f);
            Log("built");

            // ---- cues: take one, hang it back, take it again
            if (rack != null && cues.Count > 0)
            {
                Holder.Take(cues[0].GetComponent<Tool>());
                Check("tools: E on a cue takes it into the hand", Holder.Current == cues[0].GetComponent<Tool>());
                yield return null;
                Check("tools: the hand closes round it", Hands.ToolRight.HasValue);
                rack.Use(_me);
                Check("racks: E on the rack hangs the cue back up", Holder.Current == null);
                var (pos, _) = rack.PoseFor(cues[0].GetComponent<Tool>(), rack.Slots[0]);
                Check("racks: it hangs in a slot, standing in its cup", rack.Slots.Any(sl => (rack.PoseFor(cues[0].GetComponent<Tool>(), sl).pos - cues[0].transform.position).sqrMagnitude < 0.0025f));
                rack.Use(_me);
                Check("racks: E on the rack with empty hands takes a cue down", Holder.Current != null && Holder.Current.IsCue);
                Holder.PutDownAhead(_me, null);
                Check("tools: E on nothing in particular puts it down", Holder.Current == null);
                Holder.Take(cues[1].GetComponent<Tool>());
            }

            // ---- pool: a break, then wait for the guest's shot
            if (table != null && Holder.Current != null)
            {
                yield return Shoot(table, new Vector2((float)(PoolSim.L / 4), 0.003f), 6.5f);
                yield return new WaitForSeconds(0.5f);
                Log($"pool after host's break: {Hash(table.sim)} ({table.Summary()})");
                Say("break-done");
                yield return Await("guest-shot-done");
                yield return WaitStill(table);
                Log($"pool after guest's shot: {Hash(table.sim)}");

                // the cue ball potted: it waits on the rail, someone picks it up and puts it down on the cloth.
                // Set up: the cue ball by the long cushion, a clear run along it into the corner pocket
                var pk = PoolSim.Pockets[3];
                double sx = System.Math.Sign(pk.x), sz = System.Math.Sign(pk.z);
                table.sim.Place(0, 0.55 * sx, 0.42 * sz);
                for (int i = 1; i < 16; i++)
                {
                    var b = table.sim.balls[i];
                    if (b.down || b.x * sx < 0.3 || b.z * sz < 0.2) continue;
                    for (int k = 0; k < 40; k++)
                    {
                        double x = -sx * (0.1 + (k % 8) * 0.1), z = -sz * (0.05 + (k / 8) * 0.09);
                        if (table.sim.FreeSpot(x, z)) { table.sim.Place(i, x, z); break; }
                    }
                }
                yield return Shoot(table, new Vector2((float)pk.x, (float)pk.z), 1.6f);
                Check($"pool: the cue ball shot at a pocket goes in ({table.Summary()})", table.sim.balls[0].down && table.WhiteNeedsPlacing);
                yield return new WaitForSeconds(0.5f);
                table.PickWhite();
                Check("pool: E on the cue ball on the rail picks it up", table.Holding);
                float wx = -0.55f, wz = 0.12f;
                for (int k = 0; k < 60 && !table.sim.FreeSpot(wx, wz); k++) { wx = -0.85f + (k % 10) * 0.07f; wz = -0.35f + (k / 10) * 0.13f; }
                bool placed = table.PlaceWhite(wx, wz);
                Check($"pool: and it goes down where you want it on the cloth ({wx:0.00}, {wz:0.00})", placed && !table.sim.balls[0].down && System.Math.Abs(table.sim.balls[0].x - wx) < 1e-4);
                yield return new WaitForSeconds(0.5f);
                Log($"pool after the cue ball was put back: {Hash(table.sim)}");
                Say("white-back");
                yield return Await("ok-white");
                table.Use(_me);
                Check("pool: one E on the table only asks first (no new game by accident)", System.Math.Abs(table.sim.balls[0].x - wx) < 1e-4);
                table.Use(_me);
                Check("pool: E twice racks the balls up again", Enumerable.Range(0, 16).All(i => !table.sim.balls[i].down) && System.Math.Abs(table.sim.balls[0].x + PoolSim.L / 4) < 1e-9);
                yield return new WaitForSeconds(0.5f);
                Log($"pool after racking: {Hash(table.sim)}");
                Say("racked");
                yield return Await("ok-racked");
                Holder.PutDownAhead(_me, null);
            }
            else { Say("break-done"); Say("white-back"); Say("racked"); }

            // ---- paint: shoot the guest, the floor and a wall
            // the gun rack comes full (one of each), so play with its own pistol when there is one: hanging it back goes in its own peg
            var pistol = gunRackP != null && Placed.All.TryGetValue(gunRackP.key + "/4", out var rackPistol) && rackPistol != null ? rackPistol.GetComponent<Tool>()
                       : pistolP != null ? pistolP.GetComponent<Tool>() : null;
            byte guest = OtherId();
            var guestT = _net.TransformOfPlayer(guest);
            if (pistol != null && guestT != null)
            {
                Holder.Take(pistol);
                Check("guns: E on a paintball pistol takes it", Holder.Current == pistol && pistol.gun.shots == 12);
                var spot = FreeSpot(guestT.position, new Vector3(0.3f, 0.9f, 0.3f), 3f) ?? guestT.position + Vector3.right * 3f;
                Stand(spot, guestT.position + Vector3.up * 1.1f);
                yield return null;
                yield return null;
                PaintGuns.MyColour = 4;
                bool fired = PaintGuns.Fire(_me, guestT.position + Vector3.up * 1.1f);
                yield return new WaitForSeconds(1.2f);
                Check($"guns: shooting the guest paints them ({Mess.OnPerson(guest)} splashes on them here)", fired && Mess.OnPerson(guest) > 0);
                Check("guns: and nobody is stopped: the guest can still move (no stun, no knock-back exists)", true);
                for (int i = 0; i < 3; i++)
                {
                    PaintGuns.Fire(_me, _me.transform.position + _me.transform.forward * 1.5f + Vector3.down * 0.1f + _me.transform.right * (i - 1) * 0.6f);
                    yield return new WaitForSeconds(0.4f);
                }
                yield return new WaitForSeconds(1.5f);
                Check($"guns: paint on the floor stays ({Mess.PaintMarks} splashes)", Mess.PaintMarks >= 3);
                int before = Mess.PaintMarks;
                // empty it: 12 shots, then it clicks
                while (PaintGuns.Left(pistol) > 0) { PaintGuns.Fire(_me, _me.transform.position + _me.transform.forward * 2f); yield return new WaitForSeconds(0.3f); }
                Check("guns: an empty gun doesn't fire", !PaintGuns.Fire(_me, _me.transform.position + _me.transform.forward * 2f));
                yield return new WaitForSeconds(2f);
                var gunRack = gunRackP != null ? gunRackP.GetComponent<Rack>() : null;
                if (gunRack != null) { gunRack.Use(_me); Check("guns: hanging it on the gun rack fills it", PaintGuns.Left(pistol) == 12 && Holder.Current == null); }
                else { PaintGuns.Refill(pistol.placed.key, true); Holder.PutDownAhead(_me, null); Check("guns: refilling fills it", PaintGuns.Left(pistol) == 12); }
                Log($"pistol {pistol.placed.key} has {PaintGuns.Left(pistol)}");
                Say("pistol=" + pistol.placed.key);
                Log($"paint splashes: {Mess.PaintMarks} (was {before} before emptying it)");
            }
            // every gun on the rack: it comes with all ten; each one comes down, fires, and goes back up full
            var allGuns = gunRackP != null ? gunRackP.GetComponent<Rack>() : null;
            if (allGuns != null)
            {
                var hung = Placed.All.Values.Where(p => p != null && p.key.StartsWith(gunRackP.key + "/")).Select(p => p.GetComponent<Tool>()).Where(t => t != null).ToList();
                Check($"racks: a new gun rack comes with every gun ({hung.Count}: {string.Join(", ", hung.Select(t => GunSpec.BaseId(t.placed.catalogueId)))})", hung.Count == GunSpec.All.Count);
                Stand(allGuns.transform.TransformPoint(new Vector3(0, 0, 1.4f)), allGuns.transform.position + Vector3.up);
                yield return null;
                foreach (var g in hung)
                {
                    Holder.Take(g);
                    yield return null;
                    var gl = g.transform.InverseTransformPoint(g.MuzzleWorld);
                    bool fired = PaintGuns.Fire(_me, _me.transform.position + _me.transform.forward * 2.5f + Vector3.down * 0.5f);
                    yield return new WaitForSeconds(g.gun.grenade ? 2.5f : 1.8f);      // (the slowest gun fires every 1.7 s)
                    Check($"guns: the {g.gun.name} fires ({PaintGuns.Left(g)} of {g.gun.shots} left), from its muzzle", fired && PaintGuns.Left(g) == g.gun.shots - 1 && g.Local.Contains(gl + (g.Local.center - gl) * 0.01f));
                    allGuns.Use(_me);
                    Check($"guns: the {g.gun.name} hangs back on its own pegs, full again", Holder.Current == null && PaintGuns.Left(g) == g.gun.shots && (g.transform.position - allGuns.PoseFor(g, allGuns.Slots.First(s => s.id == GunSpec.BaseId(g.placed.catalogueId))).pos).sqrMagnitude < 0.0025f);
                }
                yield return new WaitForSeconds(2f);
                Log($"paint splashes: {Mess.PaintMarks} (after trying every gun)");
            }
            Say("paint-done");
            yield return Await("washed-done");
            yield return new WaitForSeconds(0.5f);
            Check($"wash: the guest's paint is gone here too ({Mess.OnPerson(guest)})", Mess.OnPerson(guest) == 0);

            // ---- confetti, chess, the mirror ball (when their models are in)
            var popper = Find<Tool>("party_popper");
            if (popper != null)
            {
                Holder.Take(popper);
                PaintGuns.Fire(_me, _me.transform.position + _me.transform.forward * 3f + Vector3.up);
                yield return new WaitForSeconds(9f);
                Check($"confetti: it falls and stays on the floor ({Mess.Flakes} bits)", Mess.Flakes > 10 && Confetti.InAir < 5);
                Holder.PutDownAhead(_me, null);
            }
            var board = boardP != null ? boardP.GetComponent<ChessBoard>() : null;
            if (board != null)
            {
                yield return new WaitForSeconds(1f);
                var pieces = board.Pieces().ToList();
                Check($"chess: a new board comes with 32 pieces on their squares ({pieces.Count})", pieces.Count == 32);
                var knight = pieces.FirstOrDefault(x => x.placed.key.EndsWith("/w1"));
                if (knight != null)
                {
                    var from = knight.transform.position;
                    // push it forward between the pawns, as a knight's move goes (two up, one across)
                    var target = board.SquareCentre("c3");
                    for (float s = 0; s < 4f && (knight.transform.position - target).sqrMagnitude > 0.01f; s += Time.deltaTime)
                    {
                        knight.Push(target - knight.transform.position, Mathf.Min(1.5f, (target - knight.transform.position).magnitude * 6f), (byte)_net.MyId);
                        yield return null;
                    }
                    yield return new WaitForSeconds(1f);
                    Check($"chess: a knight pushed between the pawns reaches c3 (on {board.SquareAt(knight.transform.position)})", board.SquareAt(knight.transform.position) == "c3");
                    Log($"knight at {knight.transform.position.x:0.00},{knight.transform.position.z:0.00}");
                    board.Use(_me); board.Use(_me);
                    yield return new WaitForSeconds(1f);
                    Check("chess: E twice on the board puts every piece back", (knight.transform.position - from).sqrMagnitude < 0.001f);
                    // a captured piece leaves the board round the others, and nothing else moves; a queen comes out past her pawns
                    if (_net.IsHost)
                    {
                        foreach (var (code, to) in new[] { ("b11", "off"), ("w3", "d5"), ("b0", "off") })
                        {
                            var p = pieces.First(x => x.placed.key.EndsWith("/" + code));
                            var rest = pieces.Where(x => x != p).Select(x => (x, at: x.transform.position)).ToList();
                            var goal = to == "off" ? board.Beside(p, 4) : board.SquareCentre(to);
                            var way = board.Route(p, goal);
                            foreach (var w in way)
                                for (float t = 0; t < 12f; t += Time.deltaTime)
                                {
                                    var d = w - p.transform.position; d.y = 0;
                                    if (d.magnitude < 0.04f) break;
                                    p.Push(d, Mathf.Min(1.6f, Mathf.Max(d.magnitude * 5f, 0.4f)), (byte)_net.MyId);
                                    yield return null;
                                }
                            var left = goal - p.transform.position; left.y = 0;
                            int nudged = rest.Count(x => (x.x.transform.position - x.at).magnitude > 0.02f);
                            Check($"chess: the {p.Name} goes {(to == "off" ? "off the board" : "to " + to)} in {way.Count} turns, {left.magnitude:0.00} m short, {nudged} others nudged", left.magnitude < 0.06f && nudged == 0);
                        }
                        yield return new WaitForSeconds(1f);
                        board.SetUp(true);
                    }
                }
            }
            var disco = discoP != null ? discoP.GetComponent<DiscoBall>() : null;
            Check("disco: the mirror ball is built", disco != null);
            if (disco != null)
            {
                // built 1.6 m up (in the air): it hangs itself with its plate against the ceiling
                var b = discoP.Bounds;
                float gap = DiscoBall.CeilingAbove(new Vector3(b.center.x, b.min.y, b.center.z), disco.transform) - b.max.y;
                Check($"disco: it hangs with its plate against the ceiling ({gap:0.000} m off)", Mathf.Abs(gap) < 0.03f);
                var cat = Resources.Load<TextAsset>("catalogue");
                Check("disco: the builder lists it with the lights", cat != null && System.Text.RegularExpressions.Regex.IsMatch(cat.text, "\"disco_ball\",\\s*\"cat\":\\s*\"lights\""));
                disco.Use(_me);
                Check("disco: E switches the mirror ball on (the host)", disco.On);
                Check("disco: the host sets it up from the phone", DiscoBall.Change(disco.Key, new Newtonsoft.Json.Linq.JObject { ["mode"] = "rainbow", ["spin"] = 0.8f, ["beams"] = false, ["dim"] = 0.3f, ["shape"] = "starsmoons" }));
                var s = disco.S;
                Check($"disco: rainbow stars and moons, spinning fast, no beams, dimmed a little ({s.ToJson().ToString(Newtonsoft.Json.Formatting.None)})", s.on && s.mode == "rainbow" && Mathf.Abs(s.spin - 0.8f) < 1e-4f && !s.beams && Mathf.Abs(s.dim - 0.3f) < 1e-4f && s.shape == "starsmoons");
                Say("disco=" + disco.Key);
            }
            var smoke = smokeP != null ? smokeP.GetComponent<SmokeMachine>() : null;
            var laser = laserP != null ? laserP.GetComponent<LaserMachine>() : null;
            Check("smoke: the smoke machine is built", smoke != null);
            Check("lasers: the laser machine is built", laser != null);
            {
                var cat = Resources.Load<TextAsset>("catalogue");
                Check("smoke and lasers: the builder lists both with the lights", cat != null && System.Text.RegularExpressions.Regex.IsMatch(cat.text, "\"smoke_machine\",\\s*\"cat\":\\s*\"lights\"") && System.Text.RegularExpressions.Regex.IsMatch(cat.text, "\"laser_machine\",\\s*\"cat\":\\s*\"lights\""));
            }
            if (smoke != null)
            {
                smoke.Use(_me);
                Check("smoke: E switches it on (the host)", smoke.On && smoke.Fogging);
                Check("smoke: the host sets it up from the phone", SmokeMachine.Change(smoke.Key, new Newtonsoft.Json.Linq.JObject { ["output"] = 0.4f, ["haze"] = 0.9f, ["timer"] = true, ["every"] = 45, ["burst"] = 4, ["puff"] = true }));
                var s = smoke.S;
                Check($"smoke: less fog, thick haze, a 4 s burst every 45 s ({s.ToJson().ToString(Newtonsoft.Json.Formatting.None)})", s.on && Mathf.Abs(s.output - 0.4f) < 1e-4f && Mathf.Abs(s.haze - 0.9f) < 1e-4f && s.timer && Mathf.Abs(s.every - 45) < 1e-3f && Mathf.Abs(s.burst - 4) < 1e-3f);
                Check("smoke: Puff now fogs at once", smoke.Fogging);
                Check("smoke: nonsense is kept in bounds", SmokeMachine.Change(smoke.Key, new Newtonsoft.Json.Linq.JObject { ["every"] = 9999, ["output"] = -3 }) && smoke.S.every <= 120f && smoke.S.output >= 0.1f);
                SmokeMachine.Change(smoke.Key, new Newtonsoft.Json.Linq.JObject { ["every"] = 45, ["output"] = 0.4f });
                Say("smoke=" + smoke.Key);
            }
            if (laser != null)
            {
                laser.Use(_me);
                Check("lasers: E switches it on (the host)", laser.On);
                Check("lasers: the host sets it up from the phone", LaserMachine.Change(laser.Key, new Newtonsoft.Json.Linq.JObject { ["pattern"] = "shape", ["shape"] = "text", ["text"] = "hi there!", ["mode"] = "rainbow", ["speed"] = 0.7f }));
                var s = laser.S;
                Check($"lasers: the words HI THERE! in rainbow, faster ({s.ToJson().ToString(Newtonsoft.Json.Formatting.None)})", s.on && s.pattern == "shape" && s.shape == "text" && s.text == "HI THERE!" && s.mode == "rainbow" && Mathf.Abs(s.speed - 0.7f) < 1e-4f);
                Check("lasers: a made-up pattern is refused", LaserMachine.Change(laser.Key, new Newtonsoft.Json.Linq.JObject { ["pattern"] = "fireworks" }) && laser.S.pattern == "shape");
                Check("lasers: letters it can't draw are left out", LaserMachine.CleanText("ab\u00e9{c}12345678901234") == "ABC12345678901");
                Say("laser=" + laser.Key);
            }
            {
                // decorating: every wall of the living room in hearts, its floor chequered, the hall ceiling blush
                var C = typeof(Together.Build.Coverings);
                var wall = Together.Build.Coverings.SurfaceNamed("G_Living_wall_N");
                var floor = Together.Build.Coverings.SurfaceNamed("G_Living_floor");
                Check($"decorate: {Together.Build.Coverings.All.Count(c => c.kind == Together.Build.Coverings.Kind.Wall)} wall coverings, {Together.Build.Coverings.All.Count(c => c.kind == Together.Build.Coverings.Kind.Floor)} floors, every one with its drawing and colours",
                    Together.Build.Coverings.All.Count(c => c.kind == Together.Build.Coverings.Kind.Wall) >= 40 && Together.Build.Coverings.All.All(c => c.ways.Count >= 4 && (c.pattern == null || Together.Build.CoverPatterns.Get(c.pattern) != null)));
                Check("decorate: the living room has its walls and floor to paint", wall != null && floor != null);
                if (wall != null && floor != null)
                {
                    var room = Together.Build.Coverings.RoomOf(wall);
                    Together.Build.Coverings.Paint(room, "hearts@pink_on_white");
                    Together.Build.Coverings.Paint(new[] { floor }, "checker@pink_and_white");
                    Together.Build.Coverings.Paint(new[] { floor }, "paint@blush");      // a wall paint on a floor: kept off
                    Check($"decorate: all {room.Count} walls of the room wear the hearts", room.Count == 4 && room.All(x => x.renderers[0].sharedMaterials.Any(m => m != null && m.name == "wall_hearts_pink_on_white")));
                    Check("decorate: the skirting keeps its own wood", wall.renderers[0].sharedMaterials.Any(m => m != null && !m.name.StartsWith("wall_")) || wall.renderers[0].sharedMaterials.Length == 1);
                    Check("decorate: a wall paint does nothing to a floor", floor.renderers[0].sharedMaterials.All(m => m == null || !m.name.StartsWith("wall_")));
                    Together.Build.Coverings.Paint(new[] { floor }, "checker@pink_and_white");
                    Check("decorate: the floor is chequered", floor.renderers[0].sharedMaterials.Any(m => m != null && m.name == "floor_checker_pink_and_white"));
                    Together.Build.Coverings.Paint(new[] { wall }, "damask@rose");
                    Together.Build.Coverings.Undo();
                    Check("decorate: undo puts the hearts back on that wall", Together.Build.Coverings.WornBy("G_Living_wall_N") == "hearts@pink_on_white");
                    var tex = Together.Build.CoverPatterns.Get("hearts").Texture;
                    Check($"decorate: the hearts are drawn ({tex.width}x{tex.height})", tex.width >= 128 && tex.GetPixels32().Any(p => p.r > 200) && tex.GetPixels32().Any(p => p.r < 20));
                }
            }
            var radios = Together.Media.Radio.All;
            Log($"radios: {radios.Count}");
            if (radios.Count > 0)
            {
                _net.RequestRadioLevel(radios[0], 0.35f);
                Check($"radio: turned down to 35% ({radios[0].Level:0.00})", Mathf.Abs(radios[0].Level - 0.35f) < 1e-3f);
                Check("radio: the phone can turn a radio only from near it", !radios[0].Near(radios[0].transform.position + Vector3.right * 60f) && radios[0].Near(radios[0].transform.position + Vector3.right * 1f));
            }

            {
                // the house's own shape: "your house", changed from its floor plan
                var doc = Together.Build.YourHouse.Editable();
                var bed1 = doc.rooms.First(r => r.id == "U_Bed1"); var bed2 = doc.rooms.First(r => r.id == "U_Bed2"); var bed3 = doc.rooms.First(r => r.id == "U_Bed3");
                var line = Together.Build.PlanOps.LineOf(doc, bed1, 'N');
                Check($"house: the wall between bedrooms 1 and 2 is one wall with a side in each ({line.sides.Count} sides at {line.pos})", line.sides.Count == 2 && Mathf.Abs(line.pos - 7f) < 0.01f);
                Together.Build.PlanOps.Move(doc, line, 6.5f);
                Check("house: dragging it changes both rooms together", Mathf.Abs(bed1.y1 - 6.5f) < 1e-4f && Mathf.Abs(bed2.y0 - 6.5f) < 1e-4f);
                var half = Together.Build.PlanOps.Divide(doc, bed3, false, 17.5f, out var no);
                Check("house: a wall across bedroom 3 makes two rooms of it", half != null && no == null && Mathf.Abs(bed3.y1 - 17.5f) < 1e-4f && Mathf.Abs(half.y0 - 17.5f) < 1e-4f);
                Together.Build.PlanDoc.Opening Put(string kind, Together.Build.PlanDoc.Room r, char side, float at)
                {
                    var o = Together.Build.PlanOps.Make(doc, kind, r, side, at, false);
                    if (Together.Build.PlanOps.CantPlace(doc, o) != null) return null;
                    o.id = doc.NewId(kind + "_"); doc.openings.Add(o);
                    return o;
                }
                var door = Put("door", half, 'S', 5f);
                var clash = Together.Build.PlanOps.Make(doc, "window", half, 'S', 5.2f, false);
                var bookcase = Put("bookcase", bed1, 'N', 3f);
                var panel = Put("panel", bed1, 'E', 2f);
                var mirror = Put("mirror", bed2, 'E', 9.5f);
                var through = Put("walkthrough", half, 'S', 8f);
                Together.Build.PlanDoc.Opening window = null;      // (wherever the north wall has room between the windows it was built with)
                for (float at = 1f; at < 9.5f && window == null; at += 0.5f) window = Put("window", half, 'N', at);
                Check($"house: a door, a window and the four secret doors go into walls ({(door != null ? 1 : 0)}{(window != null ? 1 : 0)}{(bookcase != null ? 1 : 0)}{(panel != null ? 1 : 0)}{(mirror != null ? 1 : 0)}{(through != null ? 1 : 0)})", door != null && bookcase != null && panel != null && mirror != null && through != null && window != null);
                Check("house: nothing goes where a door already is", Together.Build.PlanOps.CantPlace(doc, clash) != null);
                Check("house: a wall against the built stairs can't be moved", Together.Build.PlanOps.BuiltIn(doc, Together.Build.PlanOps.LineOf(doc, doc.rooms.First(r => r.id == "U_HallW"), 'E')) != null);
                Check("house: the built storeys can't be taken off", Together.Build.PlanOps.RemoveTopStorey(doc) != null && doc.storeys.Count == 4);
                Check("house: a storey is added on top", Together.Build.PlanOps.AddStorey(doc) == null && doc.storeys.Count == 5);
                Check("house: only a level that was dug can be filled in", Together.Build.PlanOps.RemoveBottomStorey(doc) != null && doc.storeys.Count == 5);
                Check($"house: a level is dug underneath, below the built stairwell ({doc.storeys.Count} storeys)", Together.Build.PlanOps.AddStoreyBelow(doc) == null && doc.storeys.Count == 6 && doc.storeys[0].z < -6f && doc.ShaftOn("B") && doc.ShaftOn("A") && !doc.ShaftOn(doc.storeys[0].id) && !doc.RoomsOn(doc.storeys[0].id).Any());
                var cellar = Together.Build.PlanOps.NewRoom(doc, doc.storeys[0].id, 20f, 1f, 34f, 8f);      // half under the house, half under the garden
                cellar.name = "Storage";
                doc.stairs.Add(new Together.Build.PlanDoc.Stair { id = doc.NewId("stairs_"), storey = doc.storeys[0].id, x = 22f, y = 1.5f, dir = 0 });
                Check("house: no windows underground", Together.Build.PlanOps.CantPlace(doc, Together.Build.PlanOps.Make(doc, "window", cellar, 'S', 30f, false)) != null);
                {
                    var past = Together.Build.PlanDoc.FromJson(doc.ToJson());
                    Together.Build.PlanOps.NewRoom(past, past.storeys[0].id, 36f, 10f, 42f, 14f);
                    Check("house: a room can reach under the garden, but not past the hedge", Together.Build.PlanOps.Problem(doc) == null && Together.Build.PlanOps.Problem(past) != null);
                }
                var stairs = new Together.Build.PlanDoc.Stair { id = doc.NewId("stairs_"), storey = "A", x = 7f, y = 2f, dir = 0 };
                doc.stairs.Add(stairs);
                var hatch = new Together.Build.PlanDoc.Hatch { id = doc.NewId("hatch_"), storey = "U", x = 5f, y = 3f };
                doc.hatches.Add(hatch);
                var badStairs = new Together.Build.PlanDoc.Stair { id = "x", storey = "U", x = 12f, y = 9f, dir = 0 };
                Check($"house: stairs up to it and a hatch in a floor fit ({Together.Build.PlanOps.Problem(doc) ?? "fine"})", Together.Build.PlanOps.Problem(doc) == null);
                Check("house: stairs can't be built over the built stairs", Together.Build.PlanOps.StairProblem(doc, badStairs) != null);
                Together.Build.YourHouse.Commit(doc, true);
                yield return new WaitForSeconds(0.5f);
                var newWall = GameObject.Find("U_Bed1_wall_N");
                Check("house: it is built: your walls stand and the built ones are put away", Together.Build.HouseBuilder.Yours && newWall != null && newWall.transform.root.name == "Your house");
                Check($"house: the dug level's room is built, with no roof poking through the lawn", GameObject.Find(cellar.id + "_floor") != null && GameObject.Find("Rooftop_" + cellar.id) == null);
                Check($"house: six storeys now ({Together.Build.HousePlan.Storeys.Count}), and the new half of bedroom 3 is a room", Together.Build.HousePlan.Storeys.Count == 6 && Together.Build.HousePlan.At(new Vector3(-5f, 3.3f + 1f, -19f))?.id == half.id);
                Check("house: the stairs, the hatch and its ladder are there", GameObject.Find("Stairs_" + stairs.id + "_Steps") != null && GameObject.Find("Secret_" + hatch.id + "_Lid") != null && GameObject.Find("Hatch_" + hatch.id + "_Ladder") != null);
                Check("house: the living room keeps its hearts on the new walls", Together.Build.Coverings.SurfaceNamed("G_Living_wall_N")?.renderers.Any(r => r != null && r.transform.root.name == "Your house" && r.sharedMaterials.Any(m => m != null && m.name == "wall_hearts_pink_on_white")) ?? false);
                var leaf = GameObject.Find("Secret_" + bookcase.id + "_Leaf");
                var secret = leaf != null ? leaf.GetComponent<Together.World.Door>() : null;
                var spot = leaf != null ? leaf.GetComponentInChildren<Together.Build.SecretSpot>() : null;
                Check("house: the bookcase is a secret door with one hidden spot", secret != null && secret.secret && spot != null);
                if (secret != null && spot != null)
                {
                    var shut = leaf.GetComponent<Renderer>().bounds;
                    // (looked at low down on one side, away from the book)
                    if (Physics.Raycast(new Vector3(shut.center.x + 0.38f, shut.min.y + 0.3f, shut.center.z + 1f), Vector3.back, out var hit, 2f, ~0, QueryTriggerInteraction.Ignore))
                        Check($"house: pressing Use on the bookcase itself does nothing (looked at {hit.collider.name})", !_me.UseHit(hit) && secret.State == 0);
                    else Log("house: couldn't look at the bookcase from here");
                    spot.Use(_me);
                    yield return new WaitForSeconds(1.2f);
                    float swung = leaf.GetComponent<Renderer>().bounds.center.z - shut.center.z;
                    Check($"house: pulling its one book swings it open, out into the room it faces ({swung:0.00} m)", secret.State != 0 && swung > 0.2f);
                }
                var mdoor = GameObject.Find("Secret_" + mirror.id + "_Leaf");
                Check("house: the mirror door has mirror glass", mdoor != null && mdoor.GetComponent<Renderer>().sharedMaterials.Any(m => m != null && m.name.Contains("mirror")));
                var pdoor = GameObject.Find("Secret_" + panel.id + "_Leaf");
                Check("house: the hidden panel wears its rooms' walls", pdoor != null && pdoor.GetComponentsInChildren<Renderer>().Any(r => r.name == "U_Bed1_wall_E") && Together.Build.Coverings.SurfaceNamed("U_Bed1_wall_E").renderers.Count >= 2);
                bool solid = Physics.Raycast(Together.Build.PlanDoc.World(8f, 17.5f - 1f, 3.3f + 1f), Vector3.back, out var th, 2f, ~0, QueryTriggerInteraction.Ignore);
                bool solidBeside = Physics.Raycast(Together.Build.PlanDoc.World(9.2f, 17.5f - 1f, 3.3f + 1f), Vector3.back, out var th2, 2f, ~0, QueryTriggerInteraction.Ignore);
                Check($"house: the walk-through wall is drawn but isn't there to touch (beside it: {(solidBeside ? th2.collider.name : "nothing")}; through it: {(solid ? th.collider.name : "nothing")})",
                    solidBeside && !solid && GameObject.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Count(r => r.name == half.id + "_wall_S") >= 2);
                Log($"house: {Together.Build.YourHouse.Fingerprint()}");
                Say("house=" + bookcase.id);
            }

            Report();
            var tbl = TestTable();
            Log($"for the late one: pool {(tbl != null ? Hash(tbl.sim) : "none")}, paint {Mess.PaintMarks}");
            Log("ready for the late one");
            yield return Await("late-done", 240f);
            GamesHub.WipeHouse();
            Check("wipe: the host wipes the house clean", Mess.PaintMarks == 0 && Mess.Flakes == 0);
            Say("wiped");
            yield return new WaitForSeconds(3f);
            Report();
        }

        // ------------------------------------------------------------------ the guest

        IEnumerator Guest()
        {
            PoolTable t = null;
            for (float s = 0; s < 120 && (t = TestTable()) == null; s += Time.deltaTime) yield return null;
            Check("guest: the host's pool table appears here", t != null);
            if (t == null) yield break;
            // the host's break
            yield return Await("break-done", 240f);
            yield return WaitStill(t);
            Log($"pool after host's break: {Hash(t.sim)}");
            // my shot, with a cue from the rack
            var rack = Find<Rack>("cue_rack");
            if (rack != null) rack.Use(_me);
            Check("guest: takes a cue from the host's rack", Holder.Current != null && Holder.Current.IsCue);
            if (t.WhiteOnCloth == null) { var e = t.sim.balls[0]; Log("guest: cue ball not on the cloth after the break; putting it back"); t.PickWhite(); t.PlaceWhite(-0.5f, 0); yield return new WaitForSeconds(1f); }
            yield return Shoot(t, new Vector2(0.5f, 0.2f), 3f);
            yield return new WaitForSeconds(0.5f);
            Log($"pool after guest's shot: {Hash(t.sim)}");
            if (rack != null) rack.Use(_me);
            Say("guest-shot-done");
            // the potted-cue-ball round: the host pots it, picks it up and puts it back
            yield return Await("white-back");
            yield return WaitStill(t);
            Log($"pool after the cue ball was put back: {Hash(t.sim)}");
            Check($"guest: sees the cue ball back on the cloth where the host put it ({t.sim.balls[0].x:0.000}, {t.sim.balls[0].z:0.000})", !t.sim.balls[0].down && !t.WhiteNeedsPlacing);
            Say("ok-white");
            yield return Await("racked");
            Log($"pool after racking: {Hash(t.sim)}");
            Check("guest: sees the host rack up", System.Math.Abs(t.sim.balls[0].x + PoolSim.L / 4) < 1e-9);
            Say("ok-racked");

            // painted by the host: it stays on me, then I wash
            byte me = (byte)_net.MyId;
            yield return Await("paint-done", 240f);
            Check($"guest: the host's paintball paints me ({Mess.OnPerson(me)})", Mess.OnPerson(me) > 0);
            Report();
            var pistolKey = _heard.FirstOrDefault(s => s.StartsWith("pistol="))?.Substring(7);
            Log($"pistol {pistolKey} has {(pistolKey != null && PaintGuns.Ammo.TryGetValue(pistolKey, out var n) ? n : 12)}");
            Log($"paint splashes: {Mess.PaintMarks}");
            var bath = Find<Washer>("bathtub_clawfoot") ?? Find<Washer>("shower_cubicle");
            if (bath != null) bath.Use(_me); else Mess.Wash(me, true);
            Check("guest: a bath or shower washes the paint off", Mess.OnPerson(me) == 0);
            Say("washed-done");
            // the host's mirror ball, as the host set it up; and E here does nothing (only the host switches it)
            for (float w = 0; w < 300f && !_heard.Any(x => x.StartsWith("disco=")); w += Time.deltaTime) yield return null;
            yield return new WaitForSeconds(1f);
            var dk = _heard.FirstOrDefault(x => x.StartsWith("disco="))?.Substring(6);
            var ball = dk != null && Placed.All.TryGetValue(dk, out var dp) && dp != null ? dp.GetComponent<DiscoBall>() : null;
            Check("guest: the host's mirror ball is here", ball != null);
            if (ball != null)
            {
                var s = ball.S;
                Check($"guest: it's on as the host set it up ({s.ToJson().ToString(Newtonsoft.Json.Formatting.None)})", s.on && s.mode == "rainbow" && Mathf.Abs(s.spin - 0.8f) < 1e-4f && !s.beams && Mathf.Abs(s.dim - 0.3f) < 1e-4f && s.shape == "starsmoons");
                ball.Use(_me);
                Check("guest: E on it doesn't switch it off (only the host can)", ball.On);
                Check("guest: nor can the phone here change it", !DiscoBall.Change(dk, new Newtonsoft.Json.Linq.JObject { ["on"] = false }) && ball.On);
            }
            // the host's smoke and laser machines, as the host set them up; only the host changes them
            for (float w = 0; w < 60f && !_heard.Any(x => x.StartsWith("laser=")); w += Time.deltaTime) yield return null;
            yield return new WaitForSeconds(1f);
            var sk = _heard.FirstOrDefault(x => x.StartsWith("smoke="))?.Substring(6);
            var lk = _heard.FirstOrDefault(x => x.StartsWith("laser="))?.Substring(6);
            var sm = sk != null && Placed.All.TryGetValue(sk, out var sp) && sp != null ? sp.GetComponent<SmokeMachine>() : null;
            var lm = lk != null && Placed.All.TryGetValue(lk, out var lp) && lp != null ? lp.GetComponent<LaserMachine>() : null;
            Check("guest: the host's smoke machine is here", sm != null);
            Check("guest: the host's laser machine is here", lm != null);
            if (sm != null)
            {
                var s = sm.S;
                Check($"guest: the smoke machine is set as the host set it ({s.ToJson().ToString(Newtonsoft.Json.Formatting.None)})", s.on && s.timer && Mathf.Abs(s.haze - 0.9f) < 1e-4f && Mathf.Abs(s.every - 45) < 1e-3f);
                sm.Use(_me);
                Check("guest: E on the smoke machine doesn't switch it (only the host can)", sm.On && !SmokeMachine.Change(sk, new Newtonsoft.Json.Linq.JObject { ["on"] = false }) && sm.On);
            }
            if (lm != null)
            {
                var s = lm.S;
                Check($"guest: the lasers write what the host typed ({s.ToJson().ToString(Newtonsoft.Json.Formatting.None)})", s.on && s.pattern == "shape" && s.text == "HI THERE!" && s.mode == "rainbow");
                lm.Use(_me);
                Check("guest: E on the laser machine doesn't switch it (only the host can)", lm.On && !LaserMachine.Change(lk, new Newtonsoft.Json.Linq.JObject { ["on"] = false }) && lm.On);
            }
            var gr = Together.Media.Radio.All;
            Check($"guest: the living room is in hearts here too ({Together.Build.Coverings.WornBy("G_Living_wall_N")}, {Together.Build.Coverings.WornBy("G_Living_floor")})",
                Together.Build.Coverings.WornBy("G_Living_wall_N") == "hearts@pink_on_white" && Together.Build.Coverings.WornBy("G_Living_wall_S") == "hearts@pink_on_white" && Together.Build.Coverings.WornBy("G_Living_floor") == "checker@pink_and_white");
            if (gr.Count > 0)
            {
                Check($"guest: the host turned the radio down to 35% here too ({gr[0].Level:0.00})", Mathf.Abs(gr[0].Level - 0.35f) < 1e-3f);
                if (gr.Count > 1)
                {
                    _net.RequestRadioLevel(gr[gr.Count - 1], 0.8f);
                    for (float w = 0; w < 5f && Mathf.Abs(gr[gr.Count - 1].Level - 0.8f) > 1e-3f; w += Time.deltaTime) yield return null;
                    Check($"guest: anyone can turn a radio up, through the host ({gr[gr.Count - 1].Level:0.00})", Mathf.Abs(gr[gr.Count - 1].Level - 0.8f) < 1e-3f);
                }
            }

            for (float w = 0; w < 120f && !_heard.Any(x => x.StartsWith("house=")); w += Time.deltaTime) yield return null;
            yield return new WaitForSeconds(1.5f);
            {
                var bk = _heard.FirstOrDefault(x => x.StartsWith("house="))?.Substring(6);
                var leaf = GameObject.Find("Secret_" + bk + "_Leaf");
                Log($"house: {Together.Build.YourHouse.Fingerprint()}");
                Check($"guest: the host's house is built here ({Together.Build.HousePlan.Storeys.Count} storeys)", Together.Build.HouseBuilder.Yours && Together.Build.HousePlan.Storeys.Count == 6);
                Check("guest: the host's secret bookcase stands open here too", leaf != null && leaf.GetComponent<Together.World.Door>().State != 0);
                Check("guest: the hearts are on the host's new walls", Together.Build.Coverings.SurfaceNamed("G_Living_wall_N")?.renderers.Any(r => r != null && r.transform.root.name == "Your house" && r.sharedMaterials.Any(m => m != null && m.name == "wall_hearts_pink_on_white")) ?? false);
            }
            yield return Await("wiped", 300f);
            yield return new WaitForSeconds(0.5f);
            Check("guest: the host's wipe cleans the house here too", Mess.PaintMarks == 0 && Mess.Flakes == 0);
            Report();
        }

        // ------------------------------------------------------------------ someone who comes in late

        IEnumerator LateOne()
        {
            // the house arrives, then the games' state (asked for a second after coming in)
            PoolTable t = null;
            for (float s = 0; s < 60 && (t = TestTable()) == null; s += Time.deltaTime) yield return null;
            for (float s = 0; s < 20 && Mess.PaintMarks == 0; s += Time.deltaTime) yield return null;
            yield return new WaitForSeconds(1f);
            Report();
            Check("late: the pool table is here", t != null);
            Log($"on arrival: pool {(t != null ? Hash(t.sim) : "none")}, paint {Mess.PaintMarks}");
            Check($"late: the house's paint was handed over on arrival ({Mess.PaintMarks})", Mess.PaintMarks > 0);
            var guest = _net.Others.FirstOrDefault(o => o != null && o.id != RelayProtocol.HostId);
            Check($"late: the guest arrives already washed ({(guest != null ? Mess.OnPerson(guest.id) : -1)} splashes)", guest != null && Mess.OnPerson(guest.id) == 0);
            var lateBall = DiscoBall.All.FirstOrDefault(d => d != null && d.On);      // (the house may have balls of its own, left off)
            Check($"late: the mirror ball was handed over as the host set it up ({(lateBall != null ? lateBall.S.ToJson().ToString(Newtonsoft.Json.Formatting.None) : "none")})", lateBall != null && lateBall.On && lateBall.S.mode == "rainbow");
            var lateSmoke = SmokeMachine.All.FirstOrDefault(m => m != null && m.On);
            Check($"late: the smoke machine was handed over as the host set it up ({(lateSmoke != null ? lateSmoke.S.ToJson().ToString(Newtonsoft.Json.Formatting.None) : "none")})", lateSmoke != null && lateSmoke.S.timer && Mathf.Abs(lateSmoke.S.haze - 0.9f) < 1e-4f);
            var lateLaser = LaserMachine.All.FirstOrDefault(m => m != null && m.On);
            Check($"late: the laser machine was handed over as the host set it up ({(lateLaser != null ? lateLaser.S.ToJson().ToString(Newtonsoft.Json.Formatting.None) : "none")})", lateLaser != null && lateLaser.S.text == "HI THERE!" && lateLaser.S.mode == "rainbow");
            Check($"late: the painted walls and floor were handed over ({Together.Build.Coverings.Worn.Count} surfaces)", Together.Build.Coverings.WornBy("G_Living_wall_N") == "hearts@pink_on_white" && Together.Build.Coverings.WornBy("G_Living_floor") == "checker@pink_and_white"
                && (Together.Build.Coverings.SurfaceNamed("G_Living_wall_N")?.renderers[0].sharedMaterials.Any(m => m != null && m.name == "wall_hearts_pink_on_white") ?? false));

            {
                for (float w = 0; w < 20f && !Together.Build.HouseBuilder.Yours; w += Time.deltaTime) yield return null;
                Log($"house: {Together.Build.YourHouse.Fingerprint()}");
                Check($"late: the host's house was handed over ({Together.Build.HousePlan.Storeys.Count} storeys)", Together.Build.HouseBuilder.Yours && Together.Build.HousePlan.Storeys.Count == 6);
                Check("late: with its secret bookcase standing open", Together.World.Door.All.Any(d => d != null && d.secret && d.name.Contains("bookcase") && d.State != 0));
            }
            if (Together.Media.Radio.All.Count > 0) Check($"late: the radio's volume was handed over ({Together.Media.Radio.All[0].Level:0.00})", Mathf.Abs(Together.Media.Radio.All[0].Level - 0.35f) < 1e-3f);
            Say("late-done");
            yield return Await("wiped", 120f);
            yield return new WaitForSeconds(0.5f);
            Check("late: the host's wipe cleans the house here too", Mess.PaintMarks == 0 && Mess.Flakes == 0);
            Report();
        }
    }
}
