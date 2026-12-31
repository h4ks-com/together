using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.World
{
    /// <summary>-tg-skytest: the town in the sky. It comes when one is near; one stands on its Landing; every footway is walked from end to end; every
    /// stream takes one along to where it says without going through anything, and lets one out at every door, from which one walks into the home;
    /// the Hall lifts and sets down; whoever falls is brought back; the mountain's wind blows on its own day only. All of it takes a quarter of an hour:
    /// -tg-skytest ways|streams|homes|falls|hall|wind does one part (several with commas). Silent; nothing of hers read or saved.</summary>
    public class SkyTest : MonoBehaviour
    {
        public static bool Asked => Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-skytest") >= 0;
        static readonly string Part = ((Func<string>)(() => { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-tg-skytest"); return i >= 0 && i + 1 < a.Length && !a[i + 1].StartsWith("-") ? a[i + 1] : ""; }))(); static bool Does(string part) => Part == "" || Part.Split(',').Contains(part);
        int _bad; void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[SkyTest] {(ok ? "ok" : "WRONG")}: {s}"); }
        FirstPersonController _me; Transform T => _me.transform; Vector3 L(Vector3 p) => p - SkyTown.At;
        static string S(Vector3 p) => $"({p.x:0.0}, {p.y:0.0}, {p.z:0.0})";

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; Finds.TestFresh(); while ((_me = Media.Radio.LocalPlayer()) == null) yield return null; Net.NetGame.AutoWalkPaused = true; _me.aiDriven = true; _me.scripted = true; float t0 = Time.time; while ((!Town.Town.Ready || SkyTown.Streams.Count == 0) && Time.time - t0 < 240) yield return null; if (SkyTown.Streams.Count == 0) { Say(false, "no sky town in this game"); Done(); yield break; }
            var peak = BigLand.Tops.OrderByDescending(t => t.at.y).First(); Say(Mathf.Abs(peak.at.x - SkyTown.At.x) < 60 && SkyTown.At.y - peak.at.y > 700, $"it hangs {SkyTown.At.y - peak.at.y:0} m over {peak.name}, {SkyTown.At.y:0} m up");
            // ---- somebody comes: it is there within seconds, and holds them
            Makers.TestDay = (Makers.Wanderer.index + 3) % 8; _me.ConsoleFrozen = true; _me.Warp(SkyTown.LandingAt + Vector3.up * 1.2f); float t1 = Time.realtimeSinceStartup; while (!SkyTown.Up && Time.realtimeSinceStartup - t1 < 60) yield return null; Say(SkyTown.Up, $"it stood {Time.realtimeSinceStartup - t1:0.0} s after somebody came"); if (!SkyTown.Up) { Done(); yield break; }
            yield return new WaitForSeconds(0.5f); _me.ConsoleFrozen = false; yield return new WaitForSeconds(2f); Say(Mathf.Abs(T.position.y - SkyTown.LandingAt.y) < 0.35f && !_me.Carried, $"standing on the Landing at {S(L(T.position))} (its floor: {SkyTown.LandingAt.y - SkyTown.At.y:0.0})");
            { var f = Finds.At(T.position).Select(p => p.name).ToList(); Say(f.Contains(SkyTown.Name), "come to: " + string.Join(", ", f)); }
            // ---- the footways
            var told = SkyTown.Told; if (Does("ways")) foreach (var w in told["ways"]) { var pts = w["pts"].Select(p => SkyTown.At + new Vector3((float)p[0], (float)p[1], (float)p[2])).ToList(); yield return Walk((string)w["name"], pts, false); pts.Reverse(); _pace = 4.4f; yield return Walk((string)w["name"] + ", back, running", pts, false); _pace = 2.2f; }
            // ---- the streams, to their ends
            if (Does("streams")) foreach (var s in SkyTown.Streams.Where(s => !s.socks && s.day == null)) yield return Along(s, null);
            // ---- and out at every door of them, and in
            if (Does("homes")) foreach (var s in SkyTown.Streams.Where(s => !s.socks && s.day == null)) foreach (var stop in s.stops.Where(p => p.name.StartsWith("Home"))) yield return Along(s, stop);
            // ---- falling
            if (Does("falls")) foreach (var at in new[] { new Vector3(-20, -8, -40), new Vector3(70, -12, 30), new Vector3(-90, -20, 0), new Vector3(20, 10, -160) })
            {
                _me.Warp(SkyTown.At + at); float t = Time.time; while (!_me.Carried && Time.time - t < 12) yield return null; string got = _me.Carried ? $"caught after {Time.time - t:0.0} s at {S(L(T.position))}" : "never caught"; while (_me.Carried && Time.time - t < 60) yield return null; yield return new WaitForSeconds(1.2f); Say(Vector3.Distance(T.position, SkyTown.LandingAt) < 3f, $"fell from {S(at)}: {got}, {Time.time - t:0} s later at {S(L(T.position))}");
            }
            // ---- the Hall: off its floor into the ring, up; to the middle, down
            if (Does("hall"))
            {
                var floor = new Vector3(SkyTown.HallAt.x, SkyTown.HallFloor + 0.15f, SkyTown.HallAt.z); _me.Warp(floor); yield return new WaitForSeconds(1f); Say(!_me.Carried && Mathf.Abs(T.position.y - SkyTown.HallFloor) < 0.4f, $"standing on the Hall's floor at {S(L(T.position))}"); float top = -999, t = Time.time;
                while (Time.time - t < 45 && !(SkyTown.InHall(T.position, out _, out _, out float h) && h > 0.80f)) { var d = T.position - SkyTown.HallAt; d.y = 0; Go(d.magnitude < SkyTown.HallDisc + 0.7f ? (d.sqrMagnitude < 0.01f ? new Vector3(-0.17f, 0, 0.98f) : d.normalized) : Vector3.zero); top = Mathf.Max(top, T.position.y); yield return null; }
                Say(top > SkyTown.HallFloor + 30f, $"up along the glass to {top - SkyTown.HallFloor:0} m over its floor in {Time.time - t:0} s"); t = Time.time; while (Time.time - t < 60 && (_me.Carried || T.position.y > SkyTown.HallFloor + 0.5f))
                {   // past the perches, on the side where the next one down is not
                    var under = told["perches"].Select(p => SkyTown.At + new Vector3((float)p[0], (float)p[1], (float)p[2])).Where(p => p.y < T.position.y + 0.4f).OrderByDescending(p => p.y).Select(p => p - SkyTown.HallAt).FirstOrDefault(); under.y = 0; var d = SkyTown.HallAt - under.normalized * 1.9f - T.position; d.y = 0; Go(d.magnitude > 0.5f ? d.normalized : Vector3.zero); yield return null; }
                Go(Vector3.zero); yield return new WaitForSeconds(0.5f); Say(!_me.Carried && Mathf.Abs(T.position.y - SkyTown.HallFloor) < 0.5f, $"and down in the middle, on its floor again after {Time.time - t:0} s, at {S(L(T.position))}" + (T.position.y > SkyTown.HallFloor + 0.5f ? "; in the way: " + string.Join(", ", Physics.OverlapSphere(T.position + Vector3.up * 0.6f, 1.4f, ~0, QueryTriggerInteraction.Ignore).Where(c => !c.transform.IsChildOf(T)).Select(c => $"{c.name} of {c.transform.root.name} ({c.GetType().Name}, {S(L(c.ClosestPointOnBounds(T.position)))})").Take(8)) + $"; carried {_me.Carried}, off the ground {!_me.GetComponent<CharacterController>().isGrounded}" : ""));
            }
            // ---- the mountain's wind: today not, on Wanderday up it goes
            if (Does("balloon"))      // where the hot-air balloon with its big envelope gets to from outside, and how near that is to something one can step out onto
            {
                const float G = 8f; var lo = new Vector3(-136, -40, -216); int nx = 35, ny = 16, nz = 47; bool Free(Vector3 q) => !Physics.CheckSphere(q + Vector3.up * 12f, 7.4f, ~0, QueryTriggerInteraction.Ignore) && !Physics.CheckSphere(q + Vector3.up * 1.25f, 1.1f, ~0, QueryTriggerInteraction.Ignore);
                var free = new bool[nx, ny, nz]; var seen = new bool[nx, ny, nz]; var line = new Queue<(int, int, int)>(); Vector3 P(int x, int y, int z) => SkyTown.At + lo + new Vector3(x, y, z) * G; int open = 0;
                for (int x = 0; x < nx; x++) { for (int y = 0; y < ny; y++) for (int z = 0; z < nz; z++) if (free[x, y, z] = Free(P(x, y, z))) { open++; if (x == 0 || z == 0 || x == nx - 1 || z == nz - 1 || y == ny - 1) { seen[x, y, z] = true; line.Enqueue((x, y, z)); } } if (x % 6 == 0) yield return null; }
                int got = 0; while (line.Count > 0) { var (x, y, z) = line.Dequeue(); got++; foreach (var (i, j, k) in new[] { (x + 1, y, z), (x - 1, y, z), (x, y + 1, z), (x, y - 1, z), (x, y, z + 1), (x, y, z - 1) }) if (i >= 0 && j >= 0 && k >= 0 && i < nx && j < ny && k < nz && free[i, j, k] && !seen[i, j, k]) { seen[i, j, k] = true; line.Enqueue((i, j, k)); } }
                Say(got > open * 0.8f, $"the balloon gets to {got} of {open} open places, a place every {G:0} m, of {nx * ny * nz}"); int near = 0; foreach (var w in told["ways"]) { float best = 99; Vector3 at = default; foreach (var q in w["pts"]) { var f = SkyTown.At + new Vector3((float)q[0], (float)q[1], (float)q[2]); for (int x = 0; x < nx; x++) for (int y = 0; y < ny; y++) for (int z = 0; z < nz; z++) if (seen[x, y, z]) { float d = (P(x, y, z) - f).magnitude; if (d < best) { best = d; at = P(x, y, z) - SkyTown.At; } } } if (best < 7f) near++; Debug.Log($"[SkyTest]     {(string)w["name"]}: the basket comes within {best:0.0} m of it, at {at:0}"); yield return null; }
                Say(near > 0, $"beside {near} footways one can step out"); var m = told["mooring"]; var ma = m is JArray ? m : m["at"]; if (ma != null) { var mo = SkyTown.At + new Vector3((float)ma[0], (float)ma[1], (float)ma[2]); var hit = Physics.OverlapSphere(mo + Vector3.up * 12f, 7.4f, ~0, QueryTriggerInteraction.Ignore).Select(h => h.name).Distinct().Take(6).ToArray(); Debug.Log($"[SkyTest]     at the mooring its envelope touches: {(hit.Length == 0 ? "nothing" : string.Join(", ", hit))}"); }
            }
            if (Does("build"))      // homes furnished, through the wall that opens before the camera
            {
                BuildMode.Ensure(); var bm = BuildMode.Instance; foreach (var h in SkyTown.Homes().Where(q => q.n % 6 == 1).ToList())
                {
                    _me.Warp(h.at + Vector3.up * 0.25f); yield return new WaitForSeconds(1.5f); int stood = 0; var stay = new System.Collections.Generic.List<Placed>(); void Away(Placed p) => HouseLayout.Do(new HouseLayout.State { key = p.key, id = p.catalogueId, present = false, pos = p.transform.position, rot = p.transform.rotation }); var said = new System.Collections.Generic.List<string>(); foreach (var (id, dx, dz) in new[] { ("sea_sheep_plush", 0.6f, 0f), ("armchair_velvet", -0.6f, 0.2f), ("lamp_floor_paper", 0.2f, 0.8f) })
                    {
                        string no = "?"; Placed got = null; yield return bm.TestPlace(id, h.at + new Vector3(dx, 0, dz), (a, b) => { no = a; got = b; }, 1.8f, b => SkyTown.HomeAt(b.center) == h.n); if (got != null && SkyTown.HomeAt(got.Bounds.center) == h.n) { stood++; if (TestLook.On) stay.Add(got); else Away(got); yield return null; } else said.Add($"{id}: {no ?? "not in it"}");
                    }
                    yield return TestLook.Take("home_" + h.n, bm.TestStand); foreach (var p in stay) Away(p); bm.TestLeave(); yield return null; Say(stood >= 2, $"Home {h.n}, {h.name}: {stood} of 3 things stand in it{(said.Count > 0 ? "; " + string.Join("; ", said) : "")}");
                }
                yield return new WaitForSeconds(0.5f); Say(!BuildMode.Active && Shader.GetGlobalVector("_TgOpen").w == 0, "and the homes are whole again");
            }
            if (Does("counter"))      // what was lost comes back over the counter, and the shops sell
            {
                var c = FindFirstObjectByType<LostCounter>(); Say(c != null, "the counter stands"); if (c != null)
                {
                    int All(string id) => Placed.All.Values.Count(p => p != null && p.catalogueId == id); var item = Wild.All[0].item; int n = All(item); Gather.Lose(item); c.Use(_me); yield return new WaitForSeconds(1f); var back = Placed.All.Values.Where(p => p != null && p.catalogueId == item).OrderBy(p => (p.transform.position - c.desk).sqrMagnitude).FirstOrDefault();
                    Say(All(item) == n + 1 && back != null && (back.transform.position - c.desk).magnitude < 1.5f, $"a lost {Wild.All[0].name} lies on the desk ({(back != null ? (back.transform.position - c.desk).magnitude : 99):0.0} m from its middle)"); int m = Placed.All.Count; yield return new WaitForSeconds(0.8f); c.Use(_me); yield return new WaitForSeconds(0.5f); Say(Placed.All.Count == m, "with nothing lost there is nothing to give back");
                }
                var goods = FindObjectsByType<SkyGood>(FindObjectsSortMode.None); Say(goods.Length > 30 && goods.All(g => g.Word(_me) != null && g.GetComponentInChildren<Collider>() != null), $"{goods.Length} things for sale, all with a name, a price and something to point at");
                foreach (var g in goods.GroupBy(g => g.id).Select(g => g.First()).OrderBy(g => g.id.StartsWith("home:") ? 0 : 1).Take(3)) { Wallet.Earn(NetGame.Instance != null ? NetGame.Instance.playerName : "Player", 200, "test"); _me.Warp(g.transform.position + Vector3.up * 0.3f - (g.transform.position - SkyTown.At).normalized * 0.1f); yield return null; int k = Placed.All.Count; double had = Wallet.Mine; g.Use(_me); yield return new WaitForSeconds(2f); Say(Placed.All.Count > k && Wallet.Mine < had, $"{g.Word(_me)}: {Placed.All.Count - k} thing(s) more, {had - Wallet.Mine:0.00} paid"); }
            }
            if (Does("ball"))      // the ball of water, and a home's window
            {
                var w = told["pool"]; var mid = SkyTown.At + new Vector3((float)w["at"][0], (float)w["at"][1], (float)w["at"][2]); float r = (float)w["r"]; bool was = _me.aiDriven; _me.Warp(mid + Vector3.up * (r + 1.5f)); yield return new WaitForSeconds(3f); Say(_me.Swimming, $"jumped into the ball of water: {(_me.Swimming ? "swimming" : "not swimming")}, {_me.transform.position.y - mid.y:0.0} m over its middle");
                _me.aiDriven = true; _me.aiRise = -1; _me.aiDive = true; float low = 9; for (float q = 0; q < 6; q += Time.deltaTime) { low = Mathf.Min(low, _me.transform.position.y - mid.y); yield return null; } Say(low < 0 && _me.Swimming, $"dived down to {low:0.0} m from its middle, still in it"); _me.aiDive = false; _me.aiRise = 1; float high = -9; for (float q = 0; q < 9; q += Time.deltaTime) { high = Mathf.Max(high, _me.transform.position.y - mid.y); yield return null; }
                Say(high > r + 2.5f, $"a jump at its skin throws one {high - r:0.0} m over it (the leaf hangs {(float)w["leaf"][1] - (float)w["at"][1] - r:0.0} m over it)"); _me.aiRise = 0; _me.aiDriven = was; var m = FindFirstObjectByType<SkyMist>(); Say(m != null && FindObjectsByType<SkyMist>(FindObjectsSortMode.None).Length == SkyTown.Homes().Count(), "every home has its small cloud"); if (m != null) { m.Use(_me); yield return new WaitForSeconds(3f); Say(m.Misted && m.transform.GetChild(0).gameObject.activeSelf, "the window mists over"); m.Use(_me); yield return new WaitForSeconds(3f); Say(!m.Misted && !m.transform.GetChild(0).gameObject.activeSelf, "and clears"); }
            }
            if (Does("sounds"))      // what there is to hear, and where
            {
                LandSounds.Heard At(Vector3 p) { return LandSounds.At(p, 0, 0); } Vector3 W(JToken q) => SkyTown.At + new Vector3((float)q[0], (float)q[1], (float)q[2]); string All(LandSounds.Heard h) => $"cloth {h.cloth:0.00}, stream {h.stream:0.00}, leaves {h.leaves:0.00}, air {h.air:0.00}, brook {h.brook:0.00}, fall {h.fall:0.00}, lap {h.lap:0.00}";
                var lane = told["ways"][0]["pts"]; var h1 = At(W(lane[lane.Count() / 2]) + Vector3.up * 1.5f); Say(h1.cloth > 0.4f, "on the lane: " + All(h1));
                var h2 = At(W(told["water"]["brook"][8]) + Vector3.up * 1.6f); Say(h2.brook > 0.2f && h2.leaves > 0.25f && (h2.brookAt - W(told["water"]["brook"][8])).magnitude < 3f, "by the garden's brook: " + All(h2));
                var str = SkyTown.Streams.First(s => !s.socks && s.day == null); var h3 = At(str.at[str.at.Length / 2] + SkyTown.At); Say(h3.stream > 0.8f, "in a stream: " + All(h3));
                var h4 = At(W(told["pool"]["at"])); Say(h4.lap > 0.4f, "in the ball of water: " + All(h4)); var h5 = At(new Vector3(SkyTown.HallAt.x, SkyTown.HallFloor + 1.6f, SkyTown.HallAt.z)); Say(h5.cloth == 0 && h5.leaves == 0 && h5.air < h1.air * 0.5f, "in the Hall: " + All(h5));
                var h6 = At(SkyTown.At + new Vector3(0, -330, 0)); Say(h6.cloth == 0 && h6.stream == 0 && h6.leaves == 0, "330 m under it: " + All(h6));
                LandSounds.TestOn = true; LandSounds.Begin(transform); _me.Warp(SkyTown.LandingAt + Vector3.up * 0.5f); float t = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t < 25 && (LandSounds.One == null || LandSounds.One.LoudOf("cloth", out _) < 0.02f)) yield return null; Say(LandSounds.One != null && LandSounds.One.LoudOf("cloth", out _) > 0.01f, $"it plays (muted here): cloth at {(LandSounds.One != null ? LandSounds.One.LoudOf("cloth", out _) : 0):0.000} on the Landing");
            }
            if (Does("bounce"))      // the bank of cloud throws up whoever comes down on it
            {
                float best = -999; Vector3 spot = default; foreach (var c in Physics.OverlapSphere(SkyTown.At + new Vector3(-10, -20, 40), 130f, ~0, QueryTriggerInteraction.Ignore)) if (c.name.StartsWith("puff_") && Physics.Raycast(new Vector3(c.bounds.center.x, c.bounds.max.y + 9f, c.bounds.center.z), Vector3.down, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore) && hit.collider == c && hit.normal.y > 0.93f && c.bounds.size.x > best) { best = c.bounds.size.x; spot = hit.point; }
                Say(best > 0, $"a cushion of cloud {best:0.0} m wide at {S(L(spot))}"); if (best > 0) { _me.Warp(spot + Vector3.up * 5f); float t = Time.time, low = 99, up = 0; bool down = false; while (Time.time - t < 5f) { float y = _me.transform.position.y - spot.y; if (y < 0.6f) down = true; if (!down) low = Mathf.Min(low, y); else up = Mathf.Max(up, y); yield return null; } Say(down && up > 1.2f, $"came down on it from 5 m, was thrown {up:0.0} m up again; now at {S(L(T.position))}"); }
            }
            if (Does("stray"))      // one single sock slips off a washing line and floats up to the town
            {
                var pegs = TownLays.Props().Where(p => (p.kind ?? "").StartsWith("shore_washing")).Select(p => new Vector3(-p.x, 0, -p.y)).OrderBy(p => (p - SkyTown.At).sqrMagnitude).ToList(); Say(pegs.Count > 0, $"{pegs.Count} washing lines in the villages"); var peg = pegs[0]; Vector3? Sock() => SkyTown.One != null ? SkyTown.One.Stray : null;
                _me.ConsoleFrozen = true; _me.Warp(new Vector3(peg.x + 12f, Ground.Field.At(peg.x + 12f, peg.z) + 1f, peg.z)); SkyTown.TestStray = SkyTown.StrayNow = true; float t = Time.time; while (Sock() == null && Time.time - t < 90) yield return null; Say(Sock() != null, $"a sock slips off a line {(Sock() != null ? (Sock().Value - T.position).magnitude : 0):0} m away, after {Time.time - t:0} s");
                if (Sock() != null)
                {
                    float up0 = Sock().Value.y; yield return new WaitForSeconds(16f); var a = Sock() ?? default; yield return new WaitForSeconds(5f); var b = Sock() ?? default; Say(a.y > up0 + 8f && (b - a).magnitude < 14f, $"it is {a.y - up0:0} m up after 16 s, {(a - T.position).magnitude:0} m ahead, and waits for whoever stays behind ({(b - a).magnitude:0.0} m in 5 s)");
                    Time.timeScale = 5; t = Time.time; float way = (SkyTown.At - b).magnitude; var last = b; while (Sock() != null && Time.time - t < 900) { last = Sock().Value; var d = last - T.position; if (d.magnitude > 10f) _me.Warp(last - d.normalized * 10f); yield return null; }
                    Time.timeScale = 1; Say(SkyTown.Holds(last) && Sock() == null, $"followed, it leads {way:0} m in {Time.time - t:0} s to {(last - SkyTown.At).magnitude:0} m from the town's middle; the town stands: {SkyTown.Up}");
                }
                SkyTown.TestStray = false; _me.ConsoleFrozen = false; _me.Warp(SkyTown.LandingAt + Vector3.up * 0.5f); yield return new WaitForSeconds(2f);
            }
            if (Does("flight"))      // the hot-air balloon, really flown in from outside and brought beside the lane
            {
                var b = Fly.Balloon.Make("test:skyballoon", SkyTown.At + new Vector3(330, -60, -60), 0, 1, null); yield return null; yield return null; _me.Warp(b.transform.position + Vector3.up * 0.4f); yield return null; bool on = _me.Board(b, b.HelmSpot); Say(on && b.Steered, "standing at the balloon's burner");
                var goal = SkyTown.At + new Vector3(48, 8, -64); float began = Time.time, best = 999, said = 0; bool was = _me.aiDriven; _me.aiDriven = true;
                while (Time.time - began < 200f) { var d = goal - b.transform.position; best = Mathf.Min(best, d.magnitude); if (d.magnitude < 4f) break; var f = new Vector3(d.x, 0, d.z); var h = Vector3.ClampMagnitude(f / 18f, 1f); _me.aiHelm = new Vector3(h.x, Mathf.Clamp(d.y / 7f + 0.12f, -1f, 1f), h.z); _me.aiHelmFast = f.magnitude > 70f; if (Time.time - said > 8f) { said = Time.time; Debug.Log($"[SkyTest]     the balloon is at {b.transform.position - SkyTown.At:0}, {d.magnitude:0} m to go"); } yield return null; }
                Say(best < 5f, $"flown from 330 m outside the balloon gets within {best:0.0} m of the lane, in {Time.time - began:0} s; it is at {b.transform.position - SkyTown.At:0}"); _me.aiHelm = Vector3.zero; _me.aiDriven = was; _me.JumpOut(); yield return null; Destroy(b.gameObject);
            }
            if (Does("wind"))
            {
                var s = SkyTown.Streams.First(q => q.day != null); Say(!s.Blows, $"{s.name}: still today ({Makers.Today.day})"); _me.Warp(s.way.at[0] + Vector3.up * 0.3f); yield return new WaitForSeconds(3f); Say(!_me.Carried, "on the mountain's top nobody is taken up today"); Makers.TestDay = Makers.Wanderer.index; float t = Time.time; while (!_me.Carried && Time.time - t < 8) yield return null; Say(_me.Carried, $"on {Makers.Today.day} the wind takes one up"); float top = 0; while (_me.Carried && Time.time - t < 120) { top = Mathf.Max(top, _me.CarriedV.magnitude); yield return null; }
                yield return new WaitForSeconds(1.2f); Say(Vector3.Distance(T.position, SkyTown.LandingAt) < 3f, $"from the mountain to the Landing in {Time.time - t:0} s, at most {top:0} m/s; standing at {S(L(T.position))}"); Makers.TestDay = -1;
            }
            Done();
        }
        void Done() { Debug.Log($"[SkyTest] done: {_bad} wrong"); }

        void Go(Vector3 way) { way.y = 0; if (way.sqrMagnitude < 1e-4f) { _me.aiMove = Vector3.zero; return; } _me.Face(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg); _me.aiMove = new Vector3(0, 0, _pace); }
        float _pace = 2.2f;

        /// <summary>On foot along these points; never off them, never stuck.</summary>
        IEnumerator Walk(string name, List<Vector3> pts, bool quiet)
        {
            _me.Warp(pts[0] + Vector3.up * 0.25f); yield return new WaitForSeconds(0.6f); int i = 1; float last = Time.time, t0 = Time.time, low = 0; string bad = null;
            while (i < pts.Count)
            {
                var d = pts[i] - T.position; float up = d.y; d.y = 0; if (d.magnitude < 0.8f && Mathf.Abs(up) < 1.3f) { i++; last = Time.time; continue; } if (_me.Carried) { bad = "fell off it"; break; } if (Time.time - last > 6f) { bad = $"stuck (the next point is {S(L(pts[i]))})"; break; } low = Mathf.Max(low, Mathf.Abs(up)); Go(d.normalized); yield return null;
            }
            Go(Vector3.zero); if (!quiet || bad != null) Say(bad == null, $"{name}: {(bad == null ? $"walked in {Time.time - t0:0} s" : bad + $" at {S(L(T.position))}, point {i} of {pts.Count}")}"); _walked = bad == null; yield return null;
        }
        bool _walked;

        /// <summary>Along a stream to its end, or out at a stop and into the home there.</summary>
        IEnumerator Along(SkyTown.Stream s, SkyTown.Stop stop)
        {
            if (stop != null && stop != s.stops[0]) { float from = Mathf.Max(0, stop.along - 30f); _me.Warp(s.way.At(from)); _me.Board(s, from); }      // (the way there was looked at already: from a little before each door)
            else _me.Warp(s.way.at[0] + Vector3.up * 0.2f + new Vector3(0.4f, 0, 0.3f)); float t = Time.time; while (!_me.Carried && Time.time - t < 6) yield return null; if (!_me.Carried) { Say(false, $"{s.name}: doesn't take one along from {S(L(T.position))}"); yield break; }
            var hits = new Dictionary<string, int>(); float worst = 0, top = 0; Vector3 was = T.position, wasV = Vector3.zero, wasAt = default; bool asked = false; float t0 = Time.time, since = 0; string bendAt = ""; while (_me.Carried && Time.time - t0 < 260)
            {
                if (stop != null && !asked && s.way.stream.stops.Count > 0) { var next = _me.WayNext; if (next == stop) { _me.aiStepOut = true; asked = true; } }
                since += Time.deltaTime; if (since > 0.1f) { var v = (T.position - was) / since; top = Mathf.Max(top, v.magnitude); if (wasV.sqrMagnitude > 9 && v.sqrMagnitude > 9 && Vector3.Angle(v, wasV) / since > worst) { worst = Vector3.Angle(v, wasV) / since; bendAt = $" at {S(L(T.position))}, {_me.WayGone:0} m along"; } wasV = v; was = T.position; since = 0; }
                if (stop == null) foreach (var c in Physics.OverlapSphere(T.position + Vector3.up * 0.9f, 0.45f, ~0, QueryTriggerInteraction.Ignore)) if (!c.transform.IsChildOf(T) && _me.WayLeft > 3f && _me.WayGone > 4f) { hits.TryGetValue(c.name, out int n); hits[c.name] = n + 1; if (n == 0) wasAt = L(T.position); }
                yield return null;
            }
            if (stop == null) { yield return new WaitForSeconds(1.2f); var end = s.stops.Count > 0 ? s.stops[s.stops.Count - 1].at : s.way.at[s.way.at.Length - 1]; Say(Vector3.Distance(T.position, end) < 2.5f && hits.Count == 0 && worst < 190, $"{s.name}: {s.length:0} m in {Time.time - t0:0} s, at most {top:0} m/s, turning at most {worst:0} degrees a second{bendAt}; set down {Vector3.Distance(T.position, end):0.0} m from {(s.stops.Count > 0 ? s.stops[s.stops.Count - 1].name : "its end")}{(hits.Count > 0 ? $"; WENT THROUGH {string.Join(", ", hits.Select(h => $"{h.Key} {h.Value}x"))}, first or last at {S(wasAt)}" : "")}"); yield break; }
            yield return new WaitForSeconds(0.8f); float off = Vector3.Distance(T.position, stop.at); if (off > 1.6f) { Say(false, $"{stop.name}: stepped out {off:0.0} m from its ledge, at {S(L(T.position))}"); yield break; }
            var home = SkyTown.Told["homes"].First(h => (string)h["name"] == stop.name); var stand = SkyTown.At + new Vector3((float)home["stand"][0], (float)home["stand"][1], (float)home["stand"][2]); var doorAt = SkyTown.At + new Vector3((float)home["door"][0], (float)home["door"][1], (float)home["door"][2]); doorAt.y = stand.y; var inside = Vector3.MoveTowards(doorAt, stand, Vector3.Distance(new Vector3(doorAt.x, stand.y, doorAt.z), stand) - (float)home["r"] + 0.9f); yield return Walk($"{stop.name}: from its ledge in at its door", new List<Vector3> { T.position, doorAt, inside }, true); if (_walked) Say(true, $"{stop.name}: out of the stream onto its ledge and in at its door");
        }
    }
}
