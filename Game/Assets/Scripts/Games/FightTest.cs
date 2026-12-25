using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Games
{
    /// <summary>-tg-fighttest: paint guns and paint fights, in game copies with no window and no sound; nothing saved.
    /// Alone: the guns' numbers, a sniper shot over 600 m, the scope, loading from the pouch, target practice from the
    /// lobby to the result (put down on the field, armed, targets, a crate, the field's edge, back where I was), places
    /// to stand in every field, looking like a thing. A host and a guest (test_fight.sh): the lobby, starting far apart
    /// with no names, a tag and coming back somewhere else, winning, and each of the other games played through.</summary>
    public class FightTest : MonoBehaviour
    {
        public static bool Asked() => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-fighttest") >= 0;
        int _bad; NetGame _net; FirstPersonController _me;
        readonly List<string> _heard = new List<string>();
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[FightTest] {(ok ? "ok" : "WRONG")}: {s}"); }
        static void Note(string s) => Debug.Log("[FightTest] " + s);
        static bool Roomed => System.Environment.GetCommandLineArgs().Any(a => a == "-tg-host" || a == "-tg-join");

        IEnumerator Until(System.Func<bool> done, float most) { for (float t = 0; t < most && !done(); t += Time.unscaledDeltaTime) yield return null; }

        IEnumerator Start()
        {
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 240f && (NetGame.Instance == null || Hands.Instance == null || !World.Ground.Ready)) yield return null;
            _net = NetGame.Instance; _me = Hands.Instance != null ? Hands.Instance.GetComponent<FirstPersonController>() : null;
            if (_net == null || _me == null) { Say(false, "the game never got going"); Debug.Log("[FightTest] done: 1 wrong"); yield break; }
            NetGame.AutoWalkPaused = true;
            UI.Toasts.Quiet = true;
            while (!Together.Town.Town.Off && !Together.Town.Town.Ready && Time.realtimeSinceStartup - t0 < 240f) yield return null;      // (the island: the far fields are on it)
            Say(Together.Town.Town.Off || Together.Town.Town.Ready, $"the island stands {Time.realtimeSinceStartup - t0:0} s after the test began");
            Fight.CountFor = 2f; Fight.OverFor = 3f; Fight.HideFor = 4f;
            if (Roomed)
            {
                yield return Until(() => _net.InRoom, 60f);
                if (!_net.InRoom) { Say(false, "never got into a room"); Debug.Log("[FightTest] done: 1 wrong"); yield break; }
                _net.EnvelopeReceived += (from, kind, header, data) => { if (kind == "fighttest" && from != _net.MyId) _heard.Add(header); };
                yield return new WaitForSeconds(3f);
                if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-fightbot") >= 0) yield return WithCompanion();
                else if (_net.IsHost) yield return Host(); else yield return Guest();
            }
            else { yield return new WaitForSeconds(3f); yield return Alone(); }
            Debug.Log($"[FightTest] done: {_bad} wrong");
        }

        // ================================================================================================ alone

        Vector3 Aimed(GunSpec g, Vector3 from, Vector3 at)
        {
            // where to point so the paint comes down on it: up by its fall over that distance (twice round, for the longer path)
            float d = Vector3.Distance(from, at); var up = at + Vector3.up * Aim.Fall(g, d);
            d = Vector3.Distance(from, up); return at + Vector3.up * Aim.Fall(g, d);
        }

        IEnumerator Alone()
        {
            // ---- the guns
            var sn = GunSpec.For("paint_sniper"); var rf = GunSpec.For("paint_rifle");
            Say(sn != null && sn.Scoped && sn.reach >= 1000 && sn.speed * sn.life >= 1000, $"the sniper rifle: {sn?.speed} m/s for {sn?.life} s ({sn?.speed * sn?.life:0} m of flight), pointed at things up to {sn?.reach} m off, scope {string.Join("/", sn?.scope ?? new float[0])}");
            Say(rf != null && rf.Scoped && rf.reach >= 300, $"the rifle's scope works too: {string.Join("/", rf?.scope ?? new float[0])}, reach {rf?.reach} m");
            var noModel = GunSpec.All.Keys.Where(id => Resources.Load<GameObject>("Catalogue/" + id) == null).ToList();
            Say(noModel.Count == 0, noModel.Count == 0 ? $"every gun has its model ({GunSpec.All.Count} guns)" : "guns with no model: " + string.Join(", ", noModel));
            foreach (string thing in new[] { "paint_crate", "fight_target", "fight_flag" }) Say(Resources.Load<GameObject>("Catalogue/" + thing) != null, $"the model {thing} is there");
            Say(GunSpec.All.Values.All(g => g.reload > 0.5f && g.reload < 4f && g.pods >= 1), "every gun can be loaded again from the pouch (between half a second and four)");
            Say(Fight.Modes.Length == 10 && Fight.Modes.Any(m => m.id == "props"), $"{Fight.Modes.Length} games: {string.Join(", ", Fight.Modes.Select(m => m.name))}");

            // ---- places to stand in every field
            foreach (var a in Fight.Arenas)
            {
                var spots = Fight.TestSpots(a.id, 40, out var mid, out float reach);
                float far = 0; foreach (var s in spots) foreach (var q in spots) far = Mathf.Max(far, Vector3.Distance(s, q));
                bool allIn = spots.All(s => { var d = s - mid; d.y = 0; return d.magnitude <= reach; });
                Say(spots.Count >= 12 && far > Mathf.Min(reach * 0.9f, 1200f) && allIn, $"{a.name}: {spots.Count} places to stand, the two furthest {far:0} m apart (the field reaches {reach:0} m), all inside it: {allIn}");
            }

            // ---- target practice, from the lobby to the result
            var home = _me.transform.position;
            var rules = new FightRules { mode = "range", arena = "home", minutes = 5, crates = true };
            Fight.Open(rules);
            yield return null;
            Say(Fight.Now == Fight.Phase.Lobby && Fight.In.Count == 1 && Fight.Organizer == Fight.MyId, $"opened a lobby: {Fight.Now}, {Fight.In.Count} in it; said: {Fight.LastSaid}");
            Say(!Fight.Fighting && !Fight.HidesName(0), "waiting in the lobby is not fighting");
            Fight.PickGun("paint_sniper");
            yield return null;
            Say(Fight.Me != null && Fight.Me.gun == "paint_sniper", $"target practice with 'each picks their own': my gun can be chosen ({Fight.Me?.gun}; the sniper is on the list: {Fight.GunsNow.choice.Contains("paint_sniper")})");
            Fight.Start();
            yield return Until(() => Fight.Now == Fight.Phase.Countdown, 3f);
            yield return new WaitForSeconds(0.3f);
            var meF = Fight.Me;
            Say(Fight.Now == Fight.Phase.Countdown && meF != null, $"started: {Fight.Now}");
            if (meF == null) yield break;
            Say(Vector3.Distance(_me.transform.position, meF.spawn) < 1.5f && Vector3.Distance(home, meF.spawn) > 3f, $"put down on the field at {meF.spawn} ({Vector3.Distance(_me.transform.position, meF.spawn):0.0} m from where the referee said; {Vector3.Distance(home, meF.spawn):0} m from where I was)");
            var held = Holder.Current;
            Say(held != null && held.gun != null && held.placed.key.StartsWith(Fight.GunKey), $"a gun of the fight's in my hand: {held?.gun?.name} ({held?.placed?.key})");
            Say(PaintGuns.Locked, "no shooting during the count");
            Say(!PaintGuns.Fire(_me, _me.transform.position + _me.transform.forward * 10f), "and the trigger does nothing then");
            yield return Until(() => Fight.Now == Fight.Phase.Playing, 5f);
            yield return null;
            Say(Fight.Now == Fight.Phase.Playing && !PaintGuns.Locked && PaintGuns.Limited, $"playing: shooting allowed {!PaintGuns.Locked}, the pouch counts {PaintGuns.Limited}");
            Say(Fight.Crates.Count >= 4 && Fight.Things.CratesUp == Fight.Crates.Count, $"{Fight.Crates.Count} paint crates on the field ({Fight.Things.CratesUp} standing)");
            yield return Until(() => Fight.Targets.Count >= 3, 12f);
            yield return null;
            Say(Fight.Targets.Count >= 3 && Fight.Things.TargetsUp == Fight.Targets.Count, $"{Fight.Targets.Count} targets up ({Fight.Things.TargetsUp} standing)");

            // the sniper rifle at the furthest target I can see
            var gun = Holder.Current != null ? Holder.Current.gun : null;
            if (gun != null && Fight.Targets.Count > 0)
            {
                var eye = Holder.Current.MuzzleWorld;
                var pick = Fight.Targets.OrderByDescending(kv => Vector3.Distance(kv.Value, eye)).First();
                var bull = pick.Value + Vector3.up * 1.3f;
                // (turn to face it: the gun is held where I look)
                var to = bull - _me.transform.position; _me.Face(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                yield return new WaitForSeconds(0.5f);
                eye = Holder.Current.MuzzleWorld; float d = Vector3.Distance(eye, bull);
                int before = Fight.Me.points;
                bool fired = PaintGuns.Fire(_me, Aimed(gun, eye, bull));
                yield return Until(() => Fight.Me.points > before, d / gun.speed + 2f);
                Say(fired && Fight.Me.points > before && !Fight.Targets.ContainsKey(pick.Key), $"a {gun.name} shot at a target {d:0} m off: fired {fired}, points {before} to {Fight.Me.points} (worth {1 + Mathf.FloorToInt(d / 50f)}), the target is down: {!Fight.Targets.ContainsKey(pick.Key)}; said: {Fight.LastSaid}");
            }
            else Say(false, "no gun or no target to shoot at");

            // ---- a sniper shot over 600 m (a wall put up in the sky for it)
            {
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube); wall.name = "FightTest wall";
                var from = _me.transform.position + Vector3.up * 60f;
                var dir = Quaternion.Euler(0, _me.Yaw, 0) * Vector3.forward;
                wall.transform.position = from + dir * 600f; wall.transform.rotation = Quaternion.LookRotation(dir); wall.transform.localScale = new Vector3(30, 30, 0.5f);
                _me.Warp(_me.transform.position + Vector3.up * 60f);      // (up in the air, so nothing is in the way; I fall, the shot is off at once)
                yield return null; yield return null;
                var muzzle = Holder.Current.MuzzleWorld; var mark = wall.transform.position - dir * 0.25f;
                PaintGuns.Ammo.Remove(Holder.Current.placed.key);
                PaintGuns.LastSplat = (Vector3.zero, 0);
                float d = Vector3.Distance(muzzle, mark);
                PaintGuns.Fire(_me, Aimed(gun, muzzle, mark));
                float tFly = Time.time;
                yield return Until(() => PaintGuns.LastSplat.metres > 500f, 6f);
                float took = Time.time - tFly; var hit = PaintGuns.LastSplat;
                float off = (hit.at - mark).magnitude;
                Say(hit.metres > 590f && off < 1.2f, $"a sniper shot at a mark {d:0} m away: the paint landed {hit.metres:0} m off, {off:0.00} m from the mark, after {took:0.00} s (it falls {Aim.Fall(gun, 600f):0.0} m on the way: the scope's 600 m mark is {Aim.FallAngle(gun, 600f):0.00} degrees under the middle)");
                Destroy(wall);
                yield return Until(() => _me.GetComponent<CharacterController>().isGrounded, 8f);
            }

            // ---- the scope
            {
                Aim.Force = true;
                yield return new WaitForSeconds(0.6f);
                var cam = Camera.main;
                float baseFov = Aim.BaseFov;
                float want = 2f * Mathf.Atan(Mathf.Tan(baseFov * 0.5f * Mathf.Deg2Rad) / gun.scope[0]) * Mathf.Rad2Deg;
                Say(Aim.ScopeUp && cam != null && Mathf.Abs(cam.fieldOfView - want) < 0.3f && Mathf.Abs(FirstPersonController.LookScale - 1f / gun.scope[0]) < 0.02f,
                    $"scope up: the view {baseFov:0.0} to {(cam != null ? cam.fieldOfView : 0):0.00} degrees (x{gun.scope[0]} should be {want:0.00}), the mouse turns {FirstPersonController.LookScale:0.000} as much; the scope reads '{GunHud.ScopeSays}'");
                Aim.Step(1); Aim.Step(1);
                yield return new WaitForSeconds(0.5f);
                float most = gun.scope[gun.scope.Length - 1];
                want = 2f * Mathf.Atan(Mathf.Tan(baseFov * 0.5f * Mathf.Deg2Rad) / most) * Mathf.Rad2Deg;
                Say(cam != null && Mathf.Abs(cam.fieldOfView - want) < 0.2f && GunHud.ScopeSays.Contains("×" + most.ToString("0.#")), $"the wheel twice: x{most}, the view {(cam != null ? cam.fieldOfView : 0):0.00} degrees (should be {want:0.00}); the scope reads '{GunHud.ScopeSays}'");
                float yaw0 = _me.Yaw, pitch0 = _me.Pitch; float sway = 0;
                for (float t = 0; t < 2f; t += Time.deltaTime) { sway = Mathf.Max(sway, Mathf.Abs(Mathf.DeltaAngle(yaw0, _me.Yaw)) + Mathf.Abs(_me.Pitch - pitch0)); yield return null; }
                Say(sway > 0.005f && sway < 0.6f, $"the view drifts with breathing: at most {sway:0.000} degrees in two seconds");
                Aim.Force = false;
                yield return new WaitForSeconds(0.5f);
                Say(!Aim.ScopeUp && cam != null && Mathf.Abs(cam.fieldOfView - baseFov) < 0.05f && FirstPersonController.LookScale == 1f, $"scope down: the view is {(cam != null ? cam.fieldOfView : 0):0.0} degrees again and the mouse as ever");
            }

            // ---- loading from the pouch
            {
                var t = Holder.Current; string key = t.placed.key;
                PaintGuns.Ammo[key] = 1; PaintGuns.Pouch[gun.id] = 2;
                PaintGuns.Fire(_me, _me.transform.position + _me.transform.forward * 30f + Vector3.up * 5f);
                Say(PaintGuns.Left(t) == 0, $"shot it empty: {PaintGuns.Left(t)} left");
                bool began = PaintGuns.StartReload(t);
                yield return null;
                // (the game's own every-frame code finishes the loading; the test holds no keys)
                float t1 = Time.time;
                yield return Until(() => !PaintGuns.Reloading, gun.reload + 2f);
                Say(began && PaintGuns.Left(t) == gun.shots && PaintGuns.Pods(gun) == 1 && Mathf.Abs(Time.time - t1 - gun.reload) < 0.4f, $"loaded again: began {began}, {PaintGuns.Left(t)}/{gun.shots} after {Time.time - t1:0.00} s (it takes {gun.reload}), {PaintGuns.Pods(gun)} load left in the pouch of 2; the panel reads '{GunHud.Shown}'");
                PaintGuns.Ammo[key] = 0; PaintGuns.Pouch[gun.id] = 0;
                Say(!PaintGuns.StartReload(t) && !PaintGuns.Reloading, "with nothing in the pouch it can't be loaded");
                // a crate fills it
                var crate = Fight.Crates[0];
                _me.Warp(crate + new Vector3(0.9f, 0.1f, 0));
                yield return Until(() => PaintGuns.Pods(gun) > 0, 3f);
                Say(PaintGuns.Pods(gun) >= 2 && PaintGuns.Left(t) == gun.shots, $"standing at a paint crate: {PaintGuns.Pods(gun)} loads in the pouch, the gun {PaintGuns.Left(t)}/{gun.shots}");
            }

            // ---- the field's edge
            {
                int outs = Fight.Me.outs; int seq = Fight.Me.spawnSeq;
                var outside = Fight.FieldMid + new Vector3(Fight.FieldReach + 25f, 0, 0);
                outside.y = (Physics.Raycast(outside + Vector3.up * 200f, Vector3.down, out var gh, 400f, ~0, QueryTriggerInteraction.Ignore) ? gh.point.y : outside.y) + 0.2f;
                _me.Warp(outside);
                yield return new WaitForSeconds(1.5f);
                Say(Fight.Mine.Warning.Contains("left the field"), $"outside the field: warned '{Fight.Mine.Warning}' ({Fight.Mine.WarningLeft:0.0} s left)");
                yield return Until(() => Fight.Me.outs > outs, 7f);
                Say(Fight.Me.outs == outs + 1 && !Fight.Me.Alive, $"after six seconds out there: tagged out by the field (outs {Fight.Me.outs}); the screen says '{Fight.Mine.OutLine}'");
                yield return Until(() => Fight.Me.spawnSeq > seq && Fight.Me.Alive, 6f);
                yield return new WaitForSeconds(0.3f);
                var d = _me.transform.position - Fight.FieldMid; d.y = 0;
                Say(Fight.Me.Alive && d.magnitude < Fight.FieldReach, $"and back in it three seconds later: {d.magnitude:0} m from the middle of the field");
            }

            // ---- looking like a thing
            {
                bool became = Disguise.Become("wheelie_bin");
                yield return new WaitForSeconds(0.3f);
                bool isThing = Disguise.Of((byte)Fight.MyId, out var size);
                int drawn = _me.GetComponentsInChildren<Renderer>(true).Count(r => !r.forceRenderingOff);
                Say(became && isThing && size.y > 0.8f && size.y < 1.3f && drawn == 0, $"became a wheelie bin: {became}, {size.x:0.00} x {size.z:0.00} m and {size.y:0.00} m tall, my own body's parts still drawn: {drawn}");
                Disguise.Off();
                yield return null;
                drawn = _me.GetComponentsInChildren<Renderer>(true).Count(r => r.forceRenderingOff);
                Say(!Disguise.On && !Disguise.Of((byte)Fight.MyId, out _) && drawn == 0, $"and myself again (parts of me still hidden: {drawn})");
                Say(!Disguise.Become("no_such_thing"), "there is no becoming a thing that isn't in the catalog");
            }

            // ---- stopping: the result, and back where I was
            Fight.Stop();
            yield return null;
            Say(Fight.Now == Fight.Phase.Over && Fight.Result.Contains("points"), $"stopped: {Fight.Now}, '{Fight.Result}'");
            yield return Until(() => Fight.Now == Fight.Phase.None, Fight.OverFor + 3f);
            yield return new WaitForSeconds(3.2f);
            int guns = Placed.All.Keys.Count(k => k.StartsWith(Fight.GunKey));
            Say(Fight.Now == Fight.Phase.None && Vector3.Distance(_me.transform.position, home) < 1.5f && guns == 0 && !PaintGuns.Locked && !PaintGuns.Limited && PaintGuns.ForcedColour < 0 && Holder.Current == null,
                $"over: back {Vector3.Distance(_me.transform.position, home):0.0} m from where I was, {guns} of the fight's guns left lying, hands empty: {Holder.Current == null}, shooting as ever: {!PaintGuns.Locked}");
            Say(Fight.Things.CratesUp == 0 && Fight.Things.TargetsUp == 0, "the crates and targets are gone");

            // ---- the host console's words for fights, guns and things to wear
            Together.Console.Run("fight open hill home"); yield return Until(() => Fight.Now == Fight.Phase.Lobby, 3f);
            bool opened = Fight.Now == Fight.Phase.Lobby && Fight.R.mode == "hill";
            Together.Console.Run("fight set minutes 3; fight set powers on"); yield return new WaitForSeconds(0.6f);
            bool ruled = Fight.R.minutes == 3 && Fight.R.powers;
            Together.Console.Run("fight stop"); yield return Until(() => Fight.Now == Fight.Phase.None, 4f);
            Say(opened && ruled && Fight.Now == Fight.Phase.None, $"console: 'fight open hill home' opened a lobby ({opened}), 'fight set' changed its rules ({ruled}), 'fight stop' closed it ({Fight.Now})");
            var csn = GunSpec.All["paint_sniper"]; int shots0 = csn.shots; float speed0 = csn.speed;
            Together.Console.Run("set gun.sniper.shots 9; set gun.sniper.speed 300"); yield return null;
            bool set = csn.shots == 9 && Mathf.Abs(csn.speed - 300f) < 0.01f;
            Together.Console.Run("reset gun.sniper.shots; reset gun.sniper.speed"); yield return null;
            Say(set && csn.shots == shots0 && Mathf.Abs(csn.speed - speed0) < 0.01f, $"console: the sniper rifle's shots and speed set ({set}) and put back ({csn.shots}, {csn.speed:0})");
            int worn0 = Placed.All.Values.Count(p => p != null && p.catalogueId != null && p.catalogueId.StartsWith("wear_"));
            Together.Console.Run("wearable me feather cloak"); yield return new WaitForSeconds(0.6f);
            var gave = Placed.All.Values.Where(p => p != null && p.catalogueId != null && p.catalogueId.StartsWith("wear_")).ToList();
            Say(gave.Count == worn0 + 1, $"console: 'wearable me feather cloak' put {gave.Count - worn0} thing to wear down ({(gave.Count > 0 ? gave[gave.Count - 1].catalogueId : "none")})");
        }

        // ================================================================================================ a host and a guest

        void Send(string step, JObject more = null)
        {
            var h = more ?? new JObject(); h["s"] = step;
            _net.SendEnvelope(NetGame.Everyone, "fighttest", h.ToString(Newtonsoft.Json.Formatting.None));
        }
        IEnumerator Heard(string step, float most = 40f)
        {
            yield return Until(() => _heard.Any(h => (string)JObject.Parse(h)["s"] == step), most);
            if (!_heard.Any(h => (string)JObject.Parse(h)["s"] == step)) Say(false, $"never heard '{step}' from the other game");
            _heard.RemoveAll(h => (string)JObject.Parse(h)["s"] == step);
        }
        byte Other => _net.Others.Select(o => o.id).FirstOrDefault();
        Vector3 PosOf(byte id) { var t = _net.TransformOfPlayer(id); return t != null ? t.position : Vector3.zero; }
        bool NameShown(byte id) { var rp = _net.Others.FirstOrDefault(o => o.id == id); var label = rp != null ? rp.transform.Find("Name") : null; return label != null && label.gameObject.activeSelf; }

        /// <summary>Stands a little way from the other player on open ground, faces them and shoots until the referee counts a tag (or gives up).</summary>
        IEnumerator Tag(byte whom, System.Func<bool> tagged, float metres = 14f)
        {
            for (int tries = 0; tries < 4 && !tagged(); tries++)
            {
                var them = PosOf(whom);
                Vector3 stand = them; bool found = false;
                for (int k = 0; k < 16 && !found; k++)
                {
                    var dir = Quaternion.Euler(0, k * 22.5f + tries * 11f, 0) * Vector3.forward;
                    var p = them + dir * metres;
                    if (!Fight.Standable(PlanDoc.Plan(p), out var at)) continue;
                    if (Physics.Linecast(at + Vector3.up * 1.4f, them + Vector3.up * (Disguise.Of(whom, out var sh) ? Mathf.Max(0.12f, sh.y * 0.5f) : 1.1f), ~0, QueryTriggerInteraction.Ignore)) continue;
                    stand = at; found = true;
                }
                if (!found) { Note("no clear place to shoot from; trying from where they stand"); stand = them + Vector3.forward * 3f; }
                _me.Warp(stand + Vector3.up * 0.1f);
                var to = them - stand; _me.Face(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                yield return new WaitForSeconds(0.8f);
                for (int shot = 0; shot < 3 && !tagged(); shot++)
                {
                    var t = Holder.Current; if (t == null || t.gun == null) break;
                    if (PaintGuns.Left(t) == 0) PaintGuns.Ammo.Remove(t.placed.key);
                    var chest = PosOf(whom) + Vector3.up * (Disguise.Of(whom, out var shape) ? Mathf.Max(0.12f, shape.y * 0.5f) : 1.0f);      // (the middle of them: a hider may be a garden gnome)
                    PaintGuns.Fire(_me, Aimed(t.gun, t.MuzzleWorld, chest));
                    yield return Until(tagged, 1.2f);
                }
            }
        }

        IEnumerator Lobby(FightRules r)
        {
            _heard.Clear();
            Fight.Open(r);
            yield return Until(() => Fight.Now == Fight.Phase.Lobby && Fight.In.Count == 2, 20f);
            Say(Fight.Now == Fight.Phase.Lobby && Fight.In.Count == 2, $"{Fight.ModeOf(r.mode).name}: the lobby has {Fight.In.Count} waiting ({string.Join(", ", Fight.In.Select(f => f.name))})");
            Fight.Start();
            yield return Until(() => Fight.Now == Fight.Phase.Playing, Fight.CountFor + 6f);
            yield return new WaitForSeconds(1.2f);
        }

        IEnumerator Ended(string mustSay)
        {
            yield return Until(() => Fight.Now == Fight.Phase.Over || Fight.Now == Fight.Phase.None, 20f);
            Say(Fight.Result.Contains(mustSay), $"over: '{Fight.Result}'");
            yield return Until(() => Fight.Now == Fight.Phase.None, Fight.OverFor + 4f);
            yield return new WaitForSeconds(3.5f);
        }

        IEnumerator Host()
        {
            yield return Until(() => _net.Others.Any(), 60f);
            if (!_net.Others.Any()) { Say(false, "the guest never came"); yield break; }
            yield return new WaitForSeconds(4f);
            byte guest = Other; var home = _me.transform.position;
            Say(NameShown(guest), "before any fight the guest's name is over their head");

            // ---------------- free for all
            yield return Lobby(new FightRules { mode = "ffa", arena = "home", goal = 2, minutes = 3, guns = "rifle" });
            var me = Fight.Me; var them = Fight.Of(guest);
            if (me == null || them == null) { Say(false, "we are not both in the fight"); yield break; }
            float apart = Vector3.Distance(me.spawn, them.spawn);
            Say(apart > Fight.FieldReach * 0.8f, $"put down {apart:0} m apart (the field reaches {Fight.FieldReach:0} m)");
            Say(Vector3.Distance(PosOf(guest), them.spawn) < 3f, $"the guest is where they were put ({Vector3.Distance(PosOf(guest), them.spawn):0.0} m off, as my game sees them)");
            Say(Fight.HidesName(guest) && !NameShown(guest), $"no name over the guest's head now (hidden: {Fight.HidesName(guest)}, the label shown: {NameShown(guest)})");
            Say(me.colour != them.colour, $"each has their own color ({PaintGuns.ColourNames[me.colour]}, {PaintGuns.ColourNames[them.colour]})");
            var firstSpawn = them.spawn; int seq = them.spawnSeq;
            yield return Tag(guest, () => Fight.Of(guest).outs >= 1);
            them = Fight.Of(guest); me = Fight.Me;
            Say(them.outs == 1 && me.tags == 1 && !them.Alive, $"tagged the guest: my tags {me.tags}, their outs {them.outs}, in the fight: {them.Alive}; said: {Fight.LastSaid}");
            var shotFrom = _me.transform.position;
            yield return Until(() => Fight.Of(guest).spawnSeq > seq && Fight.Of(guest).Alive, 6f);
            yield return new WaitForSeconds(1.0f);
            them = Fight.Of(guest);
            Say(them.Alive && Vector3.Distance(them.spawn, shotFrom) > Fight.FieldReach * 0.5f && Vector3.Distance(PosOf(guest), them.spawn) < 3f,
                $"three seconds on they are back somewhere else: {Vector3.Distance(them.spawn, shotFrom):0} m from me, {Vector3.Distance(them.spawn, firstSpawn):0} m from where they began");
            // (paint doesn't count for a moment after coming back)
            yield return new WaitForSeconds(2.6f);
            yield return Tag(guest, () => Fight.Of(guest) == null || Fight.Of(guest).outs >= 2 || Fight.Now != Fight.Phase.Playing);
            yield return Ended("wins with 2 tags");
            int guns = Placed.All.Keys.Count(k => k.StartsWith(Fight.GunKey));
            Say(Vector3.Distance(_me.transform.position, home) < 1.5f && NameShown(guest) && guns == 0, $"after it: I am {Vector3.Distance(_me.transform.position, home):0.0} m from where I was, the guest's name is back: {NameShown(guest)}, guns of the fight's left: {guns}");
            Send("report"); yield return Heard("reported");

            // ---------------- capture the flag
            yield return Lobby(new FightRules { mode = "flag", arena = "home", goal = 1, minutes = 3, guns = "pistols" });
            me = Fight.Me; them = Fight.Of(guest);
            Say(me.team >= 0 && them.team >= 0 && me.team != them.team && me.colour == Fight.TeamColours[me.team], $"teams: I am {Fight.TeamNames[me.team & 1]}, the guest {Fight.TeamNames[them.team & 1]}");
            Say(Vector3.Distance(me.spawn, Fight.Flags[me.team].home) < 12f, $"each team starts at its own flag ({Vector3.Distance(me.spawn, Fight.Flags[me.team].home):0.0} m from mine); the flags stand {Vector3.Distance(Fight.Flags[0].home, Fight.Flags[1].home):0} m apart");
            var theirs = Fight.Flags[them.team];
            yield return new WaitForSeconds(2.6f);
            _me.Warp(theirs.at + new Vector3(0.6f, 0.1f, 0));
            yield return Until(() => theirs.carrier == me.id, 4f);
            Say(theirs.carrier == me.id, $"walked onto their flag: I carry it ({theirs.carrier == me.id}); said: {Fight.LastSaid}");
            _me.Warp(Fight.Flags[me.team].home + new Vector3(0.8f, 0.1f, 0));
            yield return Ended("wins, 1 to 0");
            Send("report"); yield return Heard("reported");

            // ---------------- hold the hill
            yield return Lobby(new FightRules { mode = "hill", arena = "home", goal = 4, minutes = 3, guns = "pistols" });
            yield return Until(() => Fight.HillUntil > 0, 4f);
            Say(Fight.HillUntil > 0 && Fight.Things.HillUp, $"a hill at {Fight.Hill}, {Vector3.Distance(Fight.Hill, Fight.FieldMid):0} m from the middle");
            _me.Warp(Fight.Hill + new Vector3(1f, 0.1f, 0));
            yield return new WaitForSeconds(2.6f);
            int pts = Fight.Me.points;
            Say(pts >= 1 && pts <= 3, $"alone on the hill for 2.6 s: {pts} points");
            Send("warp", new JObject { ["x"] = Fight.Hill.x - 1.5f, ["y"] = Fight.Hill.y + 0.1f, ["z"] = Fight.Hill.z });
            yield return Heard("warped");
            yield return new WaitForSeconds(1.2f);
            pts = Fight.Me.points;
            yield return new WaitForSeconds(2.5f);
            Say(Fight.Me.points == pts && Fight.Of(guest).points == 0, $"both on it for 2.5 s: nobody scores (mine {pts} to {Fight.Me.points}, the guest's {Fight.Of(guest).points})");
            Send("warp", new JObject { ["x"] = Fight.Hill.x - 30f, ["y"] = Fight.Hill.y + 30f, ["z"] = Fight.Hill.z });
            yield return Ended("seconds on the hill");
            Send("report"); yield return Heard("reported");

            // ---------------- paint tag
            yield return Lobby(new FightRules { mode = "tag", arena = "home", minutes = 3 });
            me = Fight.Me; them = Fight.Of(guest);
            Say(me.team + them.team == 1, $"paint tag: one painter and one clean (me {(me.team == 1 ? "painter" : "clean")}, the guest {(them.team == 1 ? "painter" : "clean")})");
            if (me.team == 1)
            {
                Say(Holder.Current != null && Holder.Current.gun != null, "the painter has a gun");
                yield return Tag(guest, () => Fight.Now != Fight.Phase.Playing || Fight.Of(guest).team == 1);
            }
            else
            {
                Say(Holder.Current == null && PaintGuns.Locked, $"clean: no gun (hands empty: {Holder.Current == null})");
                Send("tagme");
            }
            yield return Ended("Everyone was painted");
            Send("report"); yield return Heard("reported");

            // ---------------- up the rack
            yield return Lobby(new FightRules { mode = "rack", arena = "home", minutes = 3 });
            Say(Holder.Current != null && Holder.Current.gun != null && Holder.Current.gun.id == Fight.Rack[0], $"up the rack: everyone starts with the {Holder.Current?.gun?.name}");
            yield return Tag(guest, () => Fight.Me.rung >= 1, 20f);
            yield return new WaitForSeconds(0.5f);
            Say(Fight.Me.rung == 1 && Holder.Current != null && Holder.Current.gun != null && Holder.Current.gun.id == Fight.Rack[1], $"one tag: gun {Fight.Me.rung + 1} of {Fight.Rack.Length}, the {Holder.Current?.gun?.name} is in my hand; guns of the fight's lying about: {Placed.All.Keys.Count(k => k.StartsWith(Fight.GunKey))} (two fighters)");
            Fight.Stop();
            yield return Ended("");
            Send("report"); yield return Heard("reported");

            // ---------------- last one standing
            yield return Lobby(new FightRules { mode = "last", arena = "home", lives = 1, minutes = 3, guns = "rifle" });
            yield return Tag(guest, () => Fight.Now != Fight.Phase.Playing || Fight.Of(guest).gone);
            yield return Ended("is the last one standing");
            Send("report"); yield return Heard("reported");

            // ---------------- prop hunt
            yield return Lobby(new FightRules { mode = "props", arena = "home", minutes = 2 });
            me = Fight.Me; them = Fight.Of(guest);
            Say(me.team + them.team == 1, $"prop hunt: one hunter and one hider (me {(me.team == 1 ? "hunting" : "hiding")})");
            if (me.team == 1)
            {
                bool wasBlind = Fight.Mine.Blind || Fight.Clock >= Fight.SeekAt;
                yield return Until(() => Fight.Clock >= Fight.SeekAt, Fight.HideFor + 3f);
                yield return new WaitForSeconds(0.5f);
                bool isThing = Disguise.Of(guest, out var size);
                var rp = _net.Others.FirstOrDefault(o => o.id == guest);
                int drawn = rp != null ? rp.GetComponentsInChildren<Renderer>(true).Count(r => !r.forceRenderingOff) : -1;
                Say(wasBlind && isThing && drawn == 0, $"hunting: I waited in the dark ({wasBlind}); the hider is {Disguise.Name(Disguise.IdOf(guest))} in my game ({size.x:0.00} x {size.z:0.00} x {size.y:0.00} m), parts of their own body drawn: {drawn}");
                Say(Holder.Current != null && Holder.Current.gun != null && PaintGuns.Pods(Holder.Current.gun) == 2, $"a hunter has a pistol and 2 spare loads ({PaintGuns.Pods(Holder.Current?.gun)})");
                yield return Tag(guest, () => Fight.Now != Fight.Phase.Playing || Fight.Of(guest).gone, 9f);
                yield return Ended("The hunters found everyone");
            }
            else
            {
                yield return new WaitForSeconds(0.5f);
                Say(Disguise.On && Holder.Current == null, $"hiding: I am {Disguise.Name(Disguise.Mine)}, with no gun");
                Send("tagme");
                yield return Ended("The hunters found everyone");
            }
            Send("report"); yield return Heard("reported");

            // ---------------- somebody leaves in the middle
            yield return Lobby(new FightRules { mode = "teams", arena = "home", minutes = 3, guns = "smg" });
            Send("leave");
            yield return Ended("Not enough fighters left");
            Say(Vector3.Distance(_me.transform.position, home) < 1.5f, $"and I am back where I was ({Vector3.Distance(_me.transform.position, home):0.0} m)");
            Send("finish");
            yield return new WaitForSeconds(1f);
        }

        // ================================================================================================ a host and a companion

        /// <summary>The other game is a companion's (no mind behind it: only what she does by herself). She is asked into the
        /// lobby, finds me and tags me, takes the hill, hides as a thing, and is put back afterwards.</summary>
        IEnumerator WithCompanion()
        {
            yield return Until(() => _net.Others.Any(), 90f);
            if (!_net.Others.Any()) { Say(false, "the companion never came"); yield break; }
            yield return new WaitForSeconds(8f);
            byte bot = Other; var botHome = PosOf(bot); var home = _me.transform.position;

            // ---------------- free for all: she comes in when asked, finds me and tags me
            Fight.Open(new FightRules { mode = "ffa", arena = "home", goal = 3, minutes = 4, guns = "rifle", crates = false });
            yield return Until(() => Fight.Now == Fight.Phase.Lobby, 5f);
            Say(Fight.In.Count == 1, $"the lobby is open with me in it; the companion is not in it until she is asked ({Fight.In.Count})");
            Fight.CallCompanions();
            yield return Until(() => Fight.In.Count == 2, 10f);
            Say(Fight.In.Count == 2, $"asked in, she joined the lobby by herself ({string.Join(", ", Fight.In.Select(f => f.name))})");
            Fight.Start();
            yield return Until(() => Fight.Now == Fight.Phase.Playing, Fight.CountFor + 6f);
            yield return new WaitForSeconds(1.5f);
            var her = Fight.Of(bot);
            if (her == null) { Say(false, "she is not in the fight"); yield break; }
            Say(Vector3.Distance(PosOf(bot), her.spawn) < 16f, $"she was put down on the field ({Vector3.Distance(PosOf(bot), her.spawn):0.0} m from her place, {Vector3.Distance(PosOf(bot), _me.transform.position):0} m from me)");
            // I stand in the open some way off and wait for her
            {
                var them = PosOf(bot); bool found = false;
                for (int k = 0; k < 24 && !found; k++)
                {
                    var p = them + Quaternion.Euler(0, k * 15f, 0) * Vector3.forward * 45f;
                    if (!Fight.Standable(PlanDoc.Plan(p), out var at)) continue;
                    if (Physics.Linecast(at + Vector3.up * 1.4f, them + Vector3.up * 1.1f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    _me.Warp(at + Vector3.up * 0.1f); found = true;
                }
                Note(found ? "standing in the open 45 m from her, in her sight" : "no open place in her sight: standing where I am");
            }
            var began = PosOf(bot); float t0 = Time.time, went = 0; var last = began; int outs = Fight.Me.outs;
            while (Time.time - t0 < 60f && Fight.Me.outs == outs && Fight.Now == Fight.Phase.Playing) { went += Vector3.Distance(PosOf(bot), last); last = PosOf(bot); yield return null; }
            Say(Fight.Me.outs > outs, $"she tagged me {Time.time - t0:0.0} s after I stood there (she moved {went:0} m meanwhile; her tags: {Fight.Of(bot)?.tags}); the screen says '{Fight.Mine.OutLine}'");
            // and when I am somewhere she cannot see, she comes looking
            yield return Until(() => Fight.Me.Alive, 6f);
            yield return new WaitForSeconds(0.5f);
            float d0 = Vector3.Distance(PosOf(bot), _me.transform.position); t0 = Time.time; float nearest = d0;
            while (Time.time - t0 < 45f && Fight.Now == Fight.Phase.Playing && nearest > d0 * 0.5f && Fight.Me.Alive) { nearest = Mathf.Min(nearest, Vector3.Distance(PosOf(bot), _me.transform.position)); yield return null; }
            Say(nearest <= d0 * 0.5f || !Fight.Me.Alive || Fight.Now != Fight.Phase.Playing, $"put down {d0:0} m away, she came looking: {nearest:0} m at the nearest after {Time.time - t0:0} s{(!Fight.Me.Alive ? " (and tagged me again)" : "")}");
            Fight.Stop();
            yield return Until(() => Fight.Now == Fight.Phase.None, Fight.OverFor + 4f);
            yield return new WaitForSeconds(3.5f);
            Say(Vector3.Distance(PosOf(bot), botHome) < 2.5f, $"afterwards she is back where she was ({Vector3.Distance(PosOf(bot), botHome):0.0} m off)");

            // ---------------- hold the hill: she goes and stands on it
            Fight.Open(new FightRules { mode = "hill", arena = "home", goal = 5, minutes = 4, guns = "pistols", crates = false });
            yield return Until(() => Fight.Now == Fight.Phase.Lobby, 5f);
            Fight.CallCompanions();
            yield return Until(() => Fight.In.Count == 2, 10f);
            Fight.Start();
            yield return Until(() => Fight.Now == Fight.Phase.Playing, Fight.CountFor + 6f);
            yield return Until(() => Fight.HillUntil > 0, 4f);
            float hd = Vector3.Distance(PosOf(bot), Fight.Hill); t0 = Time.time;
            // (out of her sight, so she is not busy with me: up in the air over my place, looking on)
            yield return Until(() => Fight.Now != Fight.Phase.Playing || (Fight.Of(bot)?.points ?? 0) >= 1, 110f);
            Say((Fight.Of(bot)?.points ?? 0) >= 1 || Fight.Result.Contains("Bee"), $"hold the hill: the hill was {hd:0} m from her; {Time.time - t0:0} s later she has {(Fight.Of(bot)?.points ?? 0)} points on it ({Vector3.Distance(PosOf(bot), Fight.Hill):0.0} m from its middle); result so far '{Fight.Result}'");
            if (Fight.Now == Fight.Phase.Playing) Fight.Stop();
            yield return Until(() => Fight.Now == Fight.Phase.None, Fight.OverFor + 24f);
            yield return new WaitForSeconds(3.5f);

            // ---------------- prop hunt: hiding, she is a thing that keeps still; hunting, she waits in the dark
            Fight.HideFor = 12f;
            Fight.Open(new FightRules { mode = "props", arena = "home", minutes = 2 });
            yield return Until(() => Fight.Now == Fight.Phase.Lobby, 5f);
            Fight.CallCompanions();
            yield return Until(() => Fight.In.Count == 2, 10f);
            Fight.Start();
            yield return Until(() => Fight.Now == Fight.Phase.Playing, Fight.CountFor + 6f);
            yield return new WaitForSeconds(0.5f);
            her = Fight.Of(bot);
            if (her != null && her.team == 0)
            {
                yield return Until(() => Disguise.Of(bot, out _), 8f);
                bool thing = Disguise.Of(bot, out var size);
                yield return Until(() => Fight.Clock >= Fight.SeekAt, Fight.HideFor + 3f);
                var a0 = PosOf(bot); yield return new WaitForSeconds(2f); float moved = Vector3.Distance(a0, PosOf(bot));
                Say(thing && moved < 0.1f && Vector3.Distance(PosOf(bot), her.spawn) > 3f, $"prop hunt, she hides: she is {Disguise.Name(Disguise.IdOf(bot))} ({size.x:0.00} x {size.z:0.00} x {size.y:0.00} m), {Vector3.Distance(PosOf(bot), her.spawn):0} m from where she was put, and keeps still when the hunt begins (moved {moved:0.00} m in two seconds)");
            }
            else if (her != null)
            {
                var a0 = PosOf(bot); yield return new WaitForSeconds(4f); float moved = Vector3.Distance(a0, PosOf(bot));
                Say(moved < 0.3f, $"prop hunt, she hunts: she waits where she was put while I hide (moved {moved:0.00} m in four seconds of the dark)");
                yield return Until(() => Fight.Clock >= Fight.SeekAt, Fight.HideFor + 3f);
                a0 = PosOf(bot); yield return new WaitForSeconds(6f); moved = Vector3.Distance(a0, PosOf(bot));
                Say(moved > 3f, $"and then comes looking (moved {moved:0.0} m in six seconds)");
            }
            Fight.Stop();
            yield return Until(() => Fight.Now == Fight.Phase.None, Fight.OverFor + 4f);
            yield return new WaitForSeconds(3.5f);
            Say(Vector3.Distance(PosOf(bot), botHome) < 2.5f && !Disguise.Of(bot, out _), $"after it all she is back where she was ({Vector3.Distance(PosOf(bot), botHome):0.0} m off) and herself");
            Say(Vector3.Distance(_me.transform.position, home) < 1.5f, "and so am I");
        }

        IEnumerator Guest()
        {
            var home = _me.transform.position;
            byte host = RelayProtocol.HostId;
            bool done = false; int fights = 0;
            Fight.Phase was = Fight.Phase.None;
            while (!done)
            {
                // join whatever lobby is open
                if (Fight.Now == Fight.Phase.Lobby && Fight.Me == null)
                {
                    if (fights == 0) Say(Fight.LastSaid.Contains("opened a paint fight"), $"told of the lobby: '{Fight.LastSaid}'");
                    Fight.Join();
                    yield return Until(() => Fight.Me != null, 5f);
                    if (fights == 0) Say(Fight.Me != null, "joined it");
                }
                if (Fight.Now == Fight.Phase.Playing && was != Fight.Phase.Playing)
                {
                    fights++;
                    yield return new WaitForSeconds(0.6f);
                    var me = Fight.Me;
                    if (me != null)
                    {
                        bool armed = Holder.Current != null && Holder.Current.gun != null && Holder.Current.placed.key.StartsWith(Fight.GunKey);
                        bool shouldBe = !((Fight.R.mode == "tag" || Fight.R.mode == "props") && me.team == 0);
                        Say(Vector3.Distance(_me.transform.position, me.spawn) < 2f && armed == shouldBe && Fight.HidesName(host) == !(Fight.TeamsNow && Fight.Of(host).team == me.team),
                            $"{Fight.ModeNow.name}: I am where I was put ({Vector3.Distance(_me.transform.position, me.spawn):0.0} m off), armed: {armed} (should be {shouldBe}), the host's name hidden: {Fight.HidesName(host)} (label shown: {NameShown(host)})");
                    }
                }
                was = Fight.Now;
                if (_heard.Count > 0)
                {
                    var h = JObject.Parse(_heard[0]); _heard.RemoveAt(0);
                    switch ((string)h["s"])
                    {
                        case "report":
                            yield return Until(() => Fight.Now == Fight.Phase.None, 10f);
                            yield return new WaitForSeconds(0.5f);
                            Say(Fight.Now == Fight.Phase.None && Vector3.Distance(_me.transform.position, home) < 1.5f && Holder.Current == null && !PaintGuns.Locked && NameShown(host) && !Disguise.On,
                                $"after fight {fights}: {Fight.Now}, {Vector3.Distance(_me.transform.position, home):0.0} m from where I was, hands empty: {Holder.Current == null}, the host's name back: {NameShown(host)}; heard last: '{Fight.LastSaid}'; guns of the fight's here: {Placed.All.Keys.Count(k => k.StartsWith(Fight.GunKey))}");
                            Send("reported");
                            break;
                        case "warp":
                            _me.Warp(new Vector3((float)h["x"], (float)h["y"], (float)h["z"]));
                            yield return new WaitForSeconds(0.3f);
                            Send("warped");
                            break;
                        case "tagme":
                            // the host is the clean one / the hider: I am the painter / the hunter, and go and tag them
                            if (Fight.R.mode == "props") yield return Until(() => Fight.Clock >= Fight.SeekAt, Fight.HideFor + 3f);
                            yield return new WaitForSeconds(0.4f);
                            yield return Tag(host, () => Fight.Now != Fight.Phase.Playing || Fight.Of(host) == null || Fight.Of(host).gone || (Fight.R.mode == "tag" && Fight.Of(host).team == 1), 9f);
                            break;
                        case "leave":
                            Fight.Leave();
                            yield return Until(() => Fight.Me == null, 5f);
                            yield return new WaitForSeconds(0.5f);
                            Say(Fight.Me == null && Vector3.Distance(_me.transform.position, home) < 1.5f && !Fight.HidesName(host), $"left in the middle: out of it ({Fight.Me == null}), back {Vector3.Distance(_me.transform.position, home):0.0} m from where I was");
                            break;
                        case "finish": done = true; break;
                    }
                }
                yield return null;
            }
        }
    }
}
