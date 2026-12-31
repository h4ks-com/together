using System.Collections;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Wear
{
    /// <summary>-tg-weartest host|guest: the twenty things to wear, silent, nothing saved. The host puts each on, measures what
    /// it does, takes it off and measures that it is gone. A guest stands in front of the house and says what it sees of
    /// the host: not drawn in the fox ring, small in the pixie brooch, lit by the lantern, and itself knocked over by the
    /// thunder torc.</summary>
    public class WearTest : MonoBehaviour
    {
        public static string Role() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-weartest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        int _bad, _ok; string _role; FirstPersonController me; NetGame net; Vector3 spot; Wearable _w;
        void Say(bool ok, string s) { if (ok) _ok++; else _bad++; Debug.Log($"[WearTest] {_role} {(ok ? "ok" : "WRONG")}: {s}"); }
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        /// <summary>A new one beside me, put on. _w is it (null: it never came).</summary>
        IEnumerator Put(string id)
        {
            _w = null; string key = Wearables.Give(id, me.transform.position + me.transform.right * 1.1f);
            if (key == null) { Say(false, $"{id}: none could be made (is its model in the catalogue?)"); yield break; }
            for (float t = 0; t < 3f && Wearables.ByKey(key) == null; t += Time.deltaTime) yield return null;
            _w = Wearables.ByKey(key); if (_w == null) { Say(false, $"{id}: it never came into the house"); yield break; }
            bool seen = _w.GetComponentsInChildren<Renderer>().Any(r => r.enabled); _w.Use(me); yield return new WaitForSeconds(0.4f);
            Say(me.HasOn(id) && seen && _w.Taken && _w.Unseen, $"{_w.kind.name} ({_w.kind.place}): lay there to see, put on with Use, and is not seen while worn");
        }
        /// <summary>Taken off, and taken out of the house again (so the spot stays clear).</summary>
        IEnumerator Off(bool check = true)
        {
            if (_w == null) yield break; var w = _w; string id = w.kind.id; string why = me.TakeOff(w); yield return new WaitForSeconds(1.8f);
            if (check) Say(why == null && !me.HasOn(id) && !w.Taken && w.GetComponentsInChildren<Renderer>().Any(r => r.enabled) && Flat(w.transform.position - me.transform.position).magnitude < 2.5f, $"{w.kind.name}: taken off, lies in front of me to see{(why != null ? " (" + why + ")" : "")}");
            Away(w); _w = null; yield return new WaitForSeconds(0.3f);
        }
        void Away(Wearable w) { if (w != null && w.placed != null) net.SendHandPlace(new HouseLayout.State { key = w.placed.key, id = w.placed.catalogueId, present = false, pos = w.transform.position, rot = Quaternion.identity }); }
        IEnumerator Home(float yaw = 90f) { me.aiMove = Vector3.zero; me.aiRise = 0; me.Warp(spot + Vector3.up * 0.05f); me.SetLook(yaw, 0); yield return new WaitForSeconds(0.8f); }

        float _top;
        /// <summary>A jump: how high my feet got over where they stood (in _top).</summary>
        IEnumerator Jump(float secs, int again = 0)
        {
            float y0 = me.transform.position.y; _top = 0; me.JumpNow(0.12f); float t0 = Time.time; bool rising = true; float last = y0; int more = again;
            while (Time.time - t0 < secs)
            {
                yield return null; float y = me.transform.position.y; _top = Mathf.Max(_top, y - y0);
                if (more > 0 && Time.time - t0 > 0.25f && y < last - 0.001f && rising) { rising = false; me.JumpNow(0.12f); more--; }      // at the top: again, off the air
                if (y > last + 0.001f) rising = true; last = y;
            }
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; _role = Role(); yield return new WaitForSeconds(9f);
            me = Media.Radio.LocalPlayer(); net = NetGame.Instance; NetGame.AutoWalkPaused = true; me.GetComponent<CharacterController>().enabled = true; me.aiDriven = true;
            float wait = Time.time + 200f; while (!Town.Town.Ready && Time.time < wait) yield return null;
            spot = Fly.ShoesTest.Spot(); var hub = WearHub.One;
            if (hub == null) { Say(false, "the wearables' hub isn't there"); Debug.Log("[WearTest] done: could not start"); yield break; }
            if (_role == "guest") { yield return Guest(); yield break; }
            wait = Time.time + 45f; while (!net.Others.Any() && Time.time < wait) yield return null; yield return new WaitForSeconds(2f);
            bool friend = net.Others.Any(); Debug.Log($"[WearTest] host: {(friend ? "a second game is watching" : "alone (what others see isn't checked)")}; at {spot}");

            // ---- the list
            var all = Wearables.All; var places = new[] { "ring", "back", "feet", "ankle", "hands", "neck", "head", "face", "wrist", "chest", "waist" };
            Say(all.Length == 20 && Wearables.Ids.Distinct().Count() == 20 && all.Select(k => k.name).Distinct().Count() == 20, $"there are {all.Length} things to wear, {Wearables.Ids.Distinct().Count()} different");
            Say(all.All(k => places.Contains(k.place) && k.price > 0 && !string.IsNullOrEmpty(k.about) && !string.IsNullOrEmpty(k.how)), "each has a place of the body, a price and its words");
            var missing = all.Where(k => Resources.Load<GameObject>("Catalogue/" + k.id) == null).Select(k => k.id).ToList();
            Say(missing.Count == 0, missing.Count == 0 ? "each has its model in the catalogue" : "no model in the catalogue for: " + string.Join(", ", missing));
            var unpriced = all.Where(k => Mathf.Abs(Cooking.Wares.PriceOf(k.id) - k.price) > 0.5f).Select(k => k.id).ToList();
            Say(unpriced.Count == 0, unpriced.Count == 0 ? "the store has each at its price" : "the store's price is not ours for: " + string.Join(", ", unpriced));
            Say(all.Count(k => k.keyed) == 7 && Controls.Get("power") != null && Controls.Get("next_power") != null, $"{all.Count(k => k.keyed)} are used with the power key; both keys are there");

            // ---- springheel boots
            yield return Home(); yield return Jump(1.6f); float plain = _top;
            yield return Put(Wearables.Boots);
            if (_w != null)
            {
                yield return Jump(3.2f); float high = _top; Say(high > plain * 3.5f && high < plain * 7f && !me.Down, $"springheel boots: a jump of {high:0.00} m where it was {plain:0.00} m ({high / Mathf.Max(plain, 0.01f):0.0} times), landed {me.LastLanding}");
                Wearables.Banned = true; yield return new WaitForSeconds(0.2f); yield return Jump(1.6f); Say(_top < plain * 1.3f, $"with powers banned (a paint fight) the boots do nothing: {_top:0.00} m"); Wearables.Banned = false;
                yield return Off(); yield return Jump(1.6f); Say(_top < plain * 1.3f, $"boots off: a jump is {_top:0.00} m again");
            }

            // ---- cloudstep anklets
            yield return Home(); yield return Put(Wearables.Anklets);
            if (_w != null)
            {
                yield return Jump(3.5f, 3); Say(me.AirJumped == 0 && _top > plain * 2.2f && _top < plain * 4.2f, $"cloudstep anklets: three presses in the air gave two jumps off it, {_top:0.00} m up where one jump is {plain:0.00} m");
                yield return Off(); yield return Jump(2f, 2); Say(_top < plain * 1.3f, $"anklets off: pressing again in the air does nothing ({_top:0.00} m)");
            }

            // ---- featherfall cloak
            yield return Home(); yield return Put(Wearables.Cloak);
            if (_w != null)
            {
                var from = spot + Vector3.up * 30f; me.Warp(from); me.SetLook(90, 0); yield return new WaitForSeconds(1.5f);
                float y1 = me.transform.position.y, t1 = Time.time; me.aiMove = new Vector3(0, 0, 3f); yield return new WaitForSeconds(3f);
                float speed = (y1 - me.transform.position.y) / (Time.time - t1), across = Flat(me.transform.position - from).magnitude; bool feathered = me.Feathered;
                me.aiMove = Vector3.zero; float t2 = Time.time; while (!me.GetComponent<CharacterController>().isGrounded && Time.time - t2 < 20f) yield return null; yield return new WaitForSeconds(0.5f);
                Say(feathered && Mathf.Abs(speed - Wearables.FallSpeed) < 0.35f && across > 3f && !me.Down, $"featherfall cloak: from 30 m up I came down at {speed:0.00} m/s, steered {across:0.0} m across on the way, and landed {me.LastLanding}");
                yield return Off(); me.Warp(spot + Vector3.up * 14f); yield return new WaitForSeconds(1.0f); float ya = me.transform.position.y; yield return new WaitForSeconds(0.25f); float fast = (ya - me.transform.position.y) / 0.25f;
                me.Warp(spot + Vector3.up * 0.05f); Say(fast > 6f && !me.Feathered, $"cloak off: a second into a fall I am going down at {fast:0.0} m/s");
            }

            // ---- gecko gloves
            yield return Home(); Vector3 wallAt = Vector3.zero, wallN = Vector3.zero; bool wall = false;
            {
                var big = StreetDoc.Home; var mid = PlanDoc.World((big.x0 + big.x1) / 2, (big.y0 + big.y1) / 2, 0); var to = Flat(mid - spot).normalized; var side = Vector3.Cross(Vector3.up, to);
                for (int i = -12; i <= 12 && !wall; i++)
                {
                    var p = spot + side * (i * 0.7f);
                    if (!Physics.Raycast(p + Vector3.up * 1.0f, to, out var a, 30f, ~0, QueryTriggerInteraction.Ignore) || !Physics.Raycast(p + Vector3.up * 1.5f, to, out var b, 30f, ~0, QueryTriggerInteraction.Ignore) || !Physics.Raycast(p + Vector3.up * 2.6f, to, out var c, 30f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (Mathf.Abs(a.distance - b.distance) > 0.05f || Mathf.Abs(a.distance - c.distance) > 0.05f || Mathf.Abs(a.normal.y) > 0.2f || a.collider.GetComponentInParent<World.Door>() != null || a.collider.GetComponentInParent<Placed>() != null) continue;
                    var foot = a.point + a.normal * 0.7f; if (!Physics.Raycast(foot, Vector3.down, out var g, 3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (Physics.SphereCast(a.point + a.normal * 0.35f + Vector3.up * 0.4f, 0.3f, Vector3.up, out _, 2.8f, ~0, QueryTriggerInteraction.Ignore)) continue;      // (a porch, a sill: measured below, on a wall of its own)
                    wall = true; wallAt = g.point; wallN = Flat(a.normal).normalized;
                }
            }
            if (!wall) Say(false, "gecko gloves: found no plain wall on the front of the house to climb (not measured)");
            else
            {
                float yawToWall = Quaternion.LookRotation(-wallN).eulerAngles.y;
                me.Warp(wallAt + Vector3.up * 0.05f); me.SetLook(yawToWall, 0); yield return new WaitForSeconds(0.5f); float y0 = me.transform.position.y;
                me.aiMove = new Vector3(0, 0, 1.5f); yield return new WaitForSeconds(2.5f); float bare = me.transform.position.y - y0; me.aiMove = Vector3.zero;
                me.Warp(wallAt + Vector3.up * 0.05f); yield return Put(Wearables.Gecko);
                if (_w != null)
                {
                    me.SetLook(yawToWall, 0); me.aiMove = new Vector3(0, 0, me.walkSpeed); yield return new WaitForSeconds(0.7f); bool on = me.WallClimbing; float ya = me.transform.position.y, ta = Time.time; yield return new WaitForSeconds(0.4f);      // (a short stretch low on the wall: the eaves are 3 m up)

                    float rate = (me.transform.position.y - ya) / (Time.time - ta), up = me.transform.position.y - y0; yield return new WaitForSeconds(0.4f); me.aiMove = Vector3.zero; yield return new WaitForSeconds(0.5f); float yh = me.transform.position.y; yield return new WaitForSeconds(1.2f); float slid = Mathf.Abs(me.transform.position.y - yh); bool hung = me.WallClimbing;
                    Say(bare < 0.3f && on && up > 1.2f && Mathf.Abs(rate - Wearables.ClimbSpeed) < 0.5f && hung && slid < 0.05f, $"gecko gloves: walking into the wall without them took me {bare:0.00} m up; with them {up:0.0} m up at {rate:0.0} m/s, and letting go of the keys I hung there (moved {slid:0.00} m)");
                    me.aiMove = new Vector3(0, 0, -1.5f); yield return new WaitForSeconds(0.6f); float down = yh - me.transform.position.y; me.aiMove = Vector3.zero;
                    me.JumpNow(); yield return new WaitForSeconds(0.3f); bool off = !me.WallClimbing; float away = Vector3.Dot(me.transform.position - wallAt, wallN); yield return new WaitForSeconds(2f);
                    Say(down > 0.5f && off && away > 0.05f, $"back climbs down ({down:0.0} m), Jump pushes off the wall ({away:0.0} m out from where I began)");
                    me.Warp(wallAt + Vector3.up * 0.05f); yield return Off(); me.Warp(wallAt + Vector3.up * 0.05f); me.SetLook(yawToWall, 0); yield return new WaitForSeconds(0.3f); y0 = me.transform.position.y;
                    me.aiMove = new Vector3(0, 0, 1.5f); yield return new WaitForSeconds(2f); me.aiMove = Vector3.zero; Say(me.transform.position.y - y0 < 0.3f && !me.WallClimbing, $"gloves off: the wall is a wall again ({me.transform.position.y - y0:0.00} m up)");
                }
            }

            // over what sticks out of a wall: a sill, a gutter; and not through a roof (a wall of my own for it, 5 m high, far from everything)
            yield return Home();
            foreach (var (deep, over) in new[] { (0.08f, true), (0.25f, true), (0.6f, true), (2.4f, false) })
            {
                var mine = new GameObject("a wall to climb"); var foot = spot + Vector3.up * 60f; void Box(Vector3 at, Vector3 size) { var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.transform.SetParent(mine.transform, false); g.transform.position = foot + at; g.transform.localScale = size; }
                Box(new Vector3(0, -0.1f, 0), new Vector3(6, 0.2f, 6)); Box(new Vector3(0, 2.5f, 1.2f), new Vector3(4, 5, 0.4f)); Box(new Vector3(0, 2.3f, 1f - deep / 2), new Vector3(4, 0.14f, deep)); Physics.SyncTransforms();
                me.Warp(foot + new Vector3(0, 0.05f, 0.5f - (deep > 1 ? 0 : 0.1f))); yield return Put(Wearables.Gecko);
                if (_w != null)
                {
                    me.Warp(foot + new Vector3(0, 0.05f, 0.4f)); me.SetLook(0, 0); float best = 0, t1 = Time.time; me.aiMove = new Vector3(0, 0, me.walkSpeed); while (Time.time - t1 < 7f && best < 4.6f) { best = Mathf.Max(best, me.transform.position.y - foot.y); yield return null; } me.aiMove = Vector3.zero;
                    Say(over ? best > 4.5f : best < 1.2f, $"{deep:0.00} m sticks out of the wall over my head: {(over ? "I climb past it" : "that is a roof, I stay under it")} ({best:0.0} m up in {Time.time - t1:0.0} s)"); me.Warp(foot + new Vector3(0, 0.05f, -1f)); yield return Off();
                }
                Destroy(mine); yield return Home();
            }

            // ---- water: pond-skater sandals, mermaid's pearl
            yield return Home(); Vector3 water = Vector3.zero; float top = 0; bool wet = false;
            for (int round = 1; round <= 220 && !wet; round++)
                for (int k = 0; k < 16 && !wet; k++)
                {
                    float a = k * Mathf.PI / 8f; var p = spot + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (round * 8f);
                    foreach (float dy in new[] { 0f, -3f, 3f, -6f, 6f })
                    {
                        if (!World.Water.Over(p + Vector3.up * dy, out float s, out float bed) || s - bed < 2.2f) continue; bool wide = true;
                        for (int j = 0; j < 4 && wide; j++) { var q = p + new Vector3(j == 0 ? 7 : j == 1 ? -7 : 0, 0, j == 2 ? 7 : j == 3 ? -7 : 0); q.y = s; wide = World.Water.Over(q, out float s2, out float b2) && s2 - b2 > 2.2f && Mathf.Abs(s2 - s) < 0.1f; }
                        if (!wide || Physics.Raycast(new Vector3(p.x, s + 3f, p.z), Vector3.down, out var over, 3.5f, ~0, QueryTriggerInteraction.Ignore) && over.point.y > s) continue;
                        wet = true; water = new Vector3(p.x, s, p.z); top = s; break;
                    }
                }
            if (!wet) Say(false, "found no open water 2 m deep within 1760 m: the sandals and the pearl are not measured");
            else
            {
                Debug.Log($"[WearTest] host: water at {water}, {Flat(water - spot).magnitude:0} m from the house");
                // swimming as anybody: how fast
                me.Warp(water + Vector3.down * 0.3f); me.SetLook(0, 0); yield return new WaitForSeconds(2.5f); bool swam = me.Swimming; var s0 = me.transform.position; float ts = Time.time; me.aiMove = new Vector3(0, 0, 2f); yield return new WaitForSeconds(3f);
                float slow = Flat(me.transform.position - s0).magnitude / (Time.time - ts); me.aiMove = Vector3.zero;
                me.Warp(water + Vector3.down * 0.3f); yield return new WaitForSeconds(1f); yield return Put(Wearables.Pearl);
                if (_w != null)
                {
                    yield return new WaitForSeconds(1.5f); s0 = me.transform.position; ts = Time.time; me.aiMove = new Vector3(0, 0, 2f); yield return new WaitForSeconds(3f); float quick = Flat(me.transform.position - s0).magnitude / (Time.time - ts); me.aiMove = Vector3.zero;
                    Say(swam && me.Swimming && quick > slow * 2.2f && quick < slow * 3.6f && hub.ClearWater, $"mermaid's pearl: swimming at {quick:0.00} m/s where it was {slow:0.00} m/s ({quick / Mathf.Max(slow, 0.01f):0.0} times); the water is clear to my eyes: {hub.ClearWater}");
                    me.Warp(water + Vector3.down * 0.3f); yield return Off(false); yield return new WaitForSeconds(0.3f); Say(!hub.ClearWater && !me.HasOn(Wearables.Pearl), "pearl off: the water is as it was");
                }
                me.Warp(spot + Vector3.up * 0.05f); yield return new WaitForSeconds(0.5f); yield return Put(Wearables.Sandals);
                if (_w != null)
                {
                    me.Warp(water + Vector3.up * 1.2f); me.SetLook(0, 0); yield return new WaitForSeconds(2f); bool stood = me.OnWater && !me.Swimming; float dy = me.transform.position.y - top;
                    var w0 = me.transform.position; me.aiMove = new Vector3(0, 0, 1.5f); yield return new WaitForSeconds(2.5f); me.aiMove = Vector3.zero; float walked = Flat(me.transform.position - w0).magnitude; bool still = me.OnWater && Mathf.Abs(me.transform.position.y - top) < 0.15f;      // (the water has waves: its top is not one height)
                    Say(stood && Mathf.Abs(dy) < 0.15f && walked > 2.5f && still, $"pond-skater sandals: dropped onto the water I stand on it ({dy:0.00} m from its surface: {stood}) and walked {walked:0.0} m across it (still on it: {still})");
                    yield return Jump(1.6f); Say(_top > plain * 0.7f && me.OnWater, $"a jump off the water goes {_top:0.00} m up and comes down onto it again");
                    me.aiRise = -1f; yield return new WaitForSeconds(2.5f); bool sank = me.Swimming && !me.OnWater; me.aiRise = 1f; yield return new WaitForSeconds(3f); bool upAgain = me.OnWater && !me.Swimming; me.aiRise = 0;
                    Say(sank && upAgain, $"holding Swim down I sank in and swam ({sank}); Jump at the surface stood me up on it again ({upAgain})");
                    var w = _w; string why = me.TakeOff(w); yield return new WaitForSeconds(2.5f); Say(why == null && me.Swimming && !me.OnWater, "sandals off over the water: in I go"); Away(w); _w = null;
                }
            }

            // ---- lantern circlet, moon hood, hawk-eye goggles, seer's monocle
            yield return Home(); yield return Put(Wearables.Circlet);
            if (_w != null) { yield return new WaitForSeconds(friend ? 3f : 0.3f); bool lit = hub.LanternOn(-1); yield return Off(); Say(lit && !hub.LanternOn(-1), $"lantern circlet: a light burns on me while it is on ({lit}), and not after"); }
            yield return Put(Wearables.Hood);
            if (_w != null) { yield return new WaitForSeconds(0.3f); float m = hub.MoonLight; yield return Off(); Say(m >= 0.15f && hub.MoonLight == 0f, $"moon hood: the dark is lit for me at {m:0.00} of its full strength (it is {(NetGame.Instance.MoodNow ?? "day")} now), and not after"); }
            yield return Put(Wearables.Goggles);
            if (_w != null)
            {
                var cam = Camera.main;
                if (cam == null) Say(false, "hawk-eye goggles: no camera in this game to look through (not measured)");
                else { float fov = cam.fieldOfView; for (float t = 0; t < 0.8f; t += Time.deltaTime) { me.TestZoom(true); yield return null; } float near = cam.fieldOfView; bool zooming = me.WearZooming; me.TestZoom(false); yield return null; Say(zooming && near < fov / 3f && Mathf.Abs(cam.fieldOfView - fov) < 0.01f, $"hawk-eye goggles: the view narrows from {fov:0} to {near:0.0} degrees ({me.ZoomTimes:0} times nearer) while the key is held, and is {cam.fieldOfView:0} again after"); }
                Say(me.UsePower(Wearables.Goggles) != null, "the goggles used by a companion say they are for eyes behind a screen"); yield return Off();
            }
            yield return Put(Wearables.Monocle);
            if (_w != null)
            {
                yield return new WaitForSeconds(0.3f); int people = hub.SeerPeople, shapes = hub.SeerCount; int near = net.Others.Count(o => o != null && Vector3.Distance(o.transform.position, me.EyePoint) < Wearables.SeerFar) + Npc.Bodies.Count(p => Vector3.Distance(p.transform.position, me.EyePoint) < Wearables.SeerFar);
                yield return Off(); yield return null; Say(people >= near && shapes >= people && hub.SeerCount == 0, $"seer's monocle: {people} people (of {near} within {Wearables.SeerFar:0} m) and {shapes - people} animals shown as shapes; none after");
            }

            // ---- blink ring
            yield return Home(90f); yield return Put(Wearables.Blink);
            if (_w != null)
            {
                me.SetLook(90, 10); yield return new WaitForSeconds(0.4f); var b0 = me.transform.position; string no = me.UsePower(Wearables.Blink); yield return new WaitForSeconds(0.3f); float went = Flat(me.transform.position - b0).magnitude;
                string again = me.UsePower(Wearables.Blink); Say(no == null && went > 4f && went < 14f && again != null && me.PowerRest(Wearables.Blink) > 3f, $"blink ring: looking at the ground ahead, I was there at once, {went:0.0} m on; at once again it says: {again}");
                yield return new WaitForSeconds(Wearables.BlinkRest + 0.3f);
                if (wall)
                {
                    var start = wallAt + wallN * 9f; me.Warp(start + Vector3.up * 0.05f); me.SetLook(Quaternion.LookRotation(-wallN).eulerAngles.y, 0); yield return new WaitForSeconds(0.5f); no = me.UsePower(Wearables.Blink); yield return new WaitForSeconds(0.3f);
                    float left = Vector3.Dot(me.transform.position - wallAt, wallN) + 0.7f; Say(no == null && left > 0.2f && left < 2f, $"looking at the wall of the house from 9.7 m: I stand {left:0.00} m in front of it, not behind it{(no != null ? " (" + no + ")" : "")}");
                    yield return new WaitForSeconds(Wearables.BlinkRest + 0.3f);
                }
                me.Warp(spot + Vector3.up * 0.05f); me.SetLook(90, -30); yield return new WaitForSeconds(0.4f); b0 = me.transform.position; no = me.UsePower(Wearables.Blink); yield return new WaitForSeconds(0.2f); float far = Vector3.Distance(me.transform.position, b0);
                Say(no == null && far > 3f && far < Wearables.BlinkFar + 0.5f, $"looking up at the sky: {far:0.0} m and no further (it reaches {Wearables.BlinkFar:0} m){(no != null ? " (" + no + ")" : "")}"); me.Warp(spot + Vector3.up * 0.05f);
                yield return Off(); Say(me.UsePower(Wearables.Blink) != null, "ring off: no blinking");
            }

            // ---- recall locket
            yield return Home(); yield return Put(Wearables.Locket);
            if (_w != null)
            {
                string no = me.UsePower(Wearables.Locket); var mark = me.Marked; me.Warp(spot + Vector3.right * 30f + Vector3.up * 3f); yield return new WaitForSeconds(1.5f); float off = Vector3.Distance(me.transform.position, spot);
                string back = me.UsePower(Wearables.Locket); yield return new WaitForSeconds(0.5f); float d = mark.HasValue ? Vector3.Distance(me.transform.position, mark.Value) : 99f;
                Say(no == null && mark.HasValue && back == null && off > 20f && d < 0.4f && me.PowerRest(Wearables.Locket) > 4f, $"recall locket: marked where I stood, went {off:0} m away, and it put me back {d:0.00} m from the mark{(back != null ? " (" + back + ")" : "")}");
                yield return Off(); Say(me.UsePower(Wearables.Locket) != null, "locket off: no going back");
            }

            // ---- magnet bracelet (the hand of a test is a companion's: the thing is in it at once)
            yield return Home(); yield return Put(Wearables.Magnet);
            if (_w != null)
            {
                string key = Wearables.Give(Wearables.Charm, spot + Vector3.right * 8f); yield return new WaitForSeconds(1.2f); var thing = Wearables.ByKey(key);
                if (thing == null) Say(false, "magnet bracelet: no loose thing to pull");
                else
                {
                    string no = me.UsePower(Wearables.Magnet, thing.placed.Bounds.center); yield return new WaitForSeconds(1.5f); var hands = Hands.Instance; bool got = hands != null && hands.Held == thing.placed;
                    Say(no == null && got, $"magnet bracelet: a charm lying 8 m off is in my hand{(no != null ? " (" + no + ")" : "")}");
                    string far = me.UsePower(Wearables.Magnet, spot + Vector3.right * 30f); Say(far != null, "with a full hand, or at 30 m, it says: " + far);
                    if (got) { yield return hands.AiDrop(); yield return new WaitForSeconds(1f); } Away(thing);
                }
                yield return Off();
            }

            // ---- thunder torc
            yield return Home(90f); yield return Put(Wearables.Torc);
            if (_w != null)
            {
                string key = Wearables.Give(Wearables.Charm, spot + Vector3.right * 3f); yield return new WaitForSeconds(1.2f); var thing = Wearables.ByKey(key); var p0 = thing != null ? thing.transform.position : Vector3.zero;
                var guest = net.Others.FirstOrDefault(); if (guest != null) { var to = Flat(guest.transform.position - me.transform.position); if (to.magnitude > 0.5f && to.magnitude < Wearables.ThunderFar) me.SetLook(Quaternion.LookRotation(to).eulerAngles.y, 0); }
                yield return new WaitForSeconds(0.4f); int heard = WearHub.ThunderHeard; string no = me.UsePower(Wearables.Torc); string again = me.UsePower(Wearables.Torc); yield return new WaitForSeconds(3f);
                float moved = thing != null ? Vector3.Distance(thing.transform.position, p0) : 0f;
                Say(no == null && WearHub.ThunderHeard == heard + 1 && again != null && !me.Down, $"thunder torc: one shout, and it doesn't knock me over; at once again it says: {again}");
                if (guest == null || Vector3.Angle(me.transform.forward, Vector3.right) < Wearables.ThunderHalfAngle) Say(moved > 0.4f, $"a loose thing 3 m in front of me was pushed {moved:0.0} m");
                Away(thing); yield return Off();
            }

            // ---- chameleon scarf
            yield return Home(); yield return Put(Wearables.Scarf);
            if (_w != null)
            {
                var some = Placed.All.Values.FirstOrDefault(p => p != null && p.isActiveAndEnabled && Wearables.KindOf(p.catalogueId) == null && !string.IsNullOrEmpty(p.catalogueId) && !p.catalogueId.StartsWith("clone:") && !Hands.IsHeavy(p.Bounds));
                if (some == null) Say(false, "chameleon scarf: nothing in the house to become");
                else
                {
                    string no = me.UsePower(Wearables.Scarf, null, some.catalogueId); yield return new WaitForSeconds(0.5f); bool on = Games.Disguise.On; string was = Games.Disguise.Mine;
                    string back = me.UsePower(Wearables.Scarf); yield return new WaitForSeconds(0.3f);
                    Say(no == null && on && back == null && !Games.Disguise.On, $"chameleon scarf: I became a {was} ({some.label}), and myself again{(no != null ? " (" + no + ")" : "")}");
                    me.UsePower(Wearables.Scarf, null, some.catalogueId); yield return new WaitForSeconds(0.3f);
                }
                yield return Off(); Say(!Games.Disguise.On, "scarf taken off while I was a thing: I am myself");
            }

            // ---- beastfriend charm, titan belt
            yield return Home(); yield return Put(Wearables.Charm);
            if (_w != null) { bool on = Wearables.Beastfriend(net.playerName); yield return Off(); Say(on && !Wearables.Beastfriend(net.playerName), "beastfriend charm: the animals' minds are told I am a friend while it is on, and not after (what they then do is not watched here)"); }
            yield return Put(Wearables.Belt);
            if (_w != null) { bool on = Wearables.Strong; float t = Wearables.Throw; yield return Off(); Say(on && Mathf.Abs(t - 2f) < 0.01f && !Wearables.Strong && Wearables.Throw == 1f, $"titan belt: what is dragged is lifted, and a throw leaves the hand {t:0.0} times as fast (four times as far); not after (no furniture was carried here)"); }

            // ---- pixie brooch
            yield return Home(); yield return Put(Wearables.Brooch);
            if (_w != null)
            {
                yield return new WaitForSeconds(3f); float small = me.Size; yield return new WaitForSeconds(friend ? 4f : 0.1f); yield return Off(false); yield return new WaitForSeconds(3f);
                Say(Mathf.Abs(small - Wearables.PixieSize) < 0.01f && Mathf.Abs(me.Size - 1f) < 0.01f, $"pixie brooch: {small:0.00} of my size while it is on, {me.Size:0.00} after");
            }

            // ---- pathfinder's compass
            yield return Home(); yield return Put(Wearables.Compass);
            if (_w != null)
            {
                me.Warp(spot + Vector3.right * 25f + Vector3.up * 0.3f); yield return new WaitForSeconds(1f);
                string no = me.UsePower(Wearables.Compass, null, "home"); yield return new WaitForSeconds(0.8f); var to = me.TrailTo; int pts = hub.TrailPoints; float gap = to.HasValue ? Flat(hub.TrailEnd - to.Value).magnitude : 99f;
                Say(no == null && to.HasValue && pts > 5 && gap < 2f, $"pathfinder's compass: a trail of {pts} points on the ground to {me.TrailName}, ending {gap:0.0} m from it{(no != null ? " (" + no + ")" : "")}");
                string next = me.UsePower(Wearables.Compass); string place = me.TrailName; string off = me.UsePower(Wearables.Compass, null, "off"); yield return new WaitForSeconds(0.5f);
                Say(next == null && place != null && off == null && !me.TrailTo.HasValue && hub.TrailPoints == 0, $"the key again leads somewhere else ({place}); 'off' puts the trail out");
                me.Warp(spot + Vector3.up * 0.05f); yield return Off();
            }

            // ---- one in each place; the hang key's order; the fox ring last (the guest watches it)
            yield return Home(); yield return Put(Wearables.Blink); var ring = _w; yield return Put(Wearables.Fox);
            if (_w != null && ring != null)
            {
                Say(!me.HasOn(ring) && me.HasOn(Wearables.Fox) && !ring.Taken && me.Wearing.Count == 1, "fox ring put on over the blink ring: the blink ring came off (one ring at a time)"); Away(ring);
                yield return new WaitForSeconds(friend ? 7f : 0.5f);
                me.aiMove = new Vector3(0, 0, 1.5f); yield return new WaitForSeconds(friend ? 3f : 0.2f); me.aiMove = Vector3.zero;
                yield return Off(); yield return new WaitForSeconds(friend ? 4f : 0.2f);
            }
            Say(me.Wearing.Count == 0 && Wearable.All.Count(w => w != null && w.Taken) == 0, $"nothing is on me at the end, and nothing lies about worn");
            Debug.Log($"[WearTest] done: {(_bad == 0 ? "everything right" : _bad + " wrong")} ({_ok} right)");
        }

        // what a second game sees of the first
        IEnumerator Guest()
        {
            var hub = WearHub.One; me.Warp(spot + Vector3.right * 5f + Vector3.up * 0.05f); me.SetLook(270, 0);
            float until = Time.time + 900f; bool lantern = false, small = false, big = false, hid = false, shown = false, struck = false, worn = false, unseenThing = false; float hiddenAt = -1;
            WearHub.Struck += who => struck = true;
            while (Time.time < until)
            {
                yield return null; var o = net.Others.FirstOrDefault(); if (o == null) continue;
                if (Vector3.Distance(me.transform.position, spot + Vector3.right * 5f) > 1.5f && !me.Down && !me.Hurled && !me.GettingUp) { me.Warp(spot + Vector3.right * 5f + Vector3.up * 0.05f); me.SetLook(270, 0); }
                if (Wearables.Others.TryGetValue(o.id, out var w) && w.ids.Count > 0)
                {
                    if (!worn) { worn = true; Say(true, "is told what the host wears: " + string.Join(", ", w.ids)); }
                    if (!unseenThing && w.keys.Select(Wearables.ByKey).Any(x => x != null && x.Unseen)) { unseenThing = true; Say(true, "the thing the host has on is not drawn here either"); }
                }
                if (!lantern && Wearables.Wears(o.id, Wearables.Circlet) && hub.LanternOn(o.id)) { lantern = true; Say(true, "a lantern burns on the host"); }
                if (!small && Wearables.Wears(o.id, Wearables.Brooch) && o.size < 0.3f) { small = true; Say(true, $"the host is {o.size:0.00} of their size"); }
                if (small && !big && !Wearables.Wears(o.id, Wearables.Brooch) && o.size > 0.95f) { big = true; Say(true, "and their own size again"); }
                if (!hid && hub.Hidden(o.id) && hub.Undrawn(o.id)) { hid = true; hiddenAt = Time.time; Say(Wearables.Unseen(o.id), $"the host has the fox ring on: nothing of them is drawn here ({o.GetComponentsInChildren<Renderer>(true).Count(r => r.forceRenderingOff)} parts)"); }
                if (hid && !shown && !hub.Hidden(o.id) && o.GetComponentsInChildren<Renderer>(true).All(r => !r.forceRenderingOff)) { shown = true; Say(Time.time - hiddenAt > 3f, $"ring off: they are drawn again ({Time.time - hiddenAt:0} s later)"); break; }
            }
            Say(struck, $"the host's thunder knocked me over: {struck}"); Say(worn && unseenThing && lantern && small && big && hid && shown, $"saw: what is worn {worn}, not drawn {unseenThing}, lantern {lantern}, small {small}, big again {big}, hidden {hid}, shown again {shown}");
            Debug.Log($"[WearTest] guest done: {(_bad == 0 ? "everything right" : _bad + " wrong")} ({_ok} right)");
        }
    }
}
