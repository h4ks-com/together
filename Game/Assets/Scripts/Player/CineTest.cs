using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Player
{
    /// <summary>-tg-cinetest solo: the cinematic camera. On by its key, standing, running and in a room: every camera
    /// stands still (looked at every frame, last thing before the picture would be drawn), keeps me in its picture and
    /// can see me; the next one takes over by itself. The mouse, the camera key and its own key give my own camera back
    /// just as it was; jumping and an emote do not; the phone keeps it off. Then in the air: it comes on by itself when
    /// the autopilot has held a course for a while, comes back later after the mouse took it, stays off after its own
    /// key, and never comes when the setting is off. Silent, nothing saved.</summary>
    [DefaultExecutionOrder(25000)]
    public class CineTest : MonoBehaviour
    {
        public static string Role() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-cinetest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        static void Log(string s) => Debug.Log("[Cine test] " + s);
        int _wrong;
        void Check(bool ok, string what) { if (!ok) _wrong++; Log((ok ? "ok: " : "WRONG: ") + what); }

        FirstPersonController _me; Camera _cam; AudioListener _ear;

        // ---- what is looked at every frame while it is on (in LateUpdate, after everything else)
        int _shots; Vector3 _camWas; bool _has;
        float _moved, _offShot, _offAim, _blind, _blindMost, _fovOut, _least = 9f, _most, _earOff, _cutAt, _heldMost;
        /// <summary>The cameras that took over while I was going somewhere out of doors, and how many of them stood ahead of me.</summary>
        int _onTheGo, _ahead;
        readonly List<string> _cuts = new List<string>(); readonly HashSet<int> _kinds = new HashSet<int>();
        void Forget() { _has = false; _moved = _offShot = _offAim = _blind = _blindMost = _fovOut = _most = _earOff = _heldMost = 0; _least = 9f; _onTheGo = _ahead = 0; _cutAt = Time.time; _cuts.Clear(); _kinds.Clear(); }
        Vector3 Chest => _me.HeadPoint - Vector3.up * (0.2f * Mathf.Max(0.25f, _me.eyeHeight * _me.Size * 1.1f));

        bool Sees(Vector3 from, Vector3 to)
        {
            var d = to - from; float far = d.magnitude; if (far < 0.25f) return true;
            foreach (var h in Physics.RaycastAll(from, d / far, far - 0.12f, ~0, QueryTriggerInteraction.Ignore))
                if (!h.collider.transform.IsChildOf(_me.transform) && h.collider.GetComponentInParent<Together.Fly.Shoes>() == null && h.collider.GetComponentInParent<Together.Fly.Wings>() == null) return false;
            return true;
        }

        void LateUpdate()
        {
            if (_me == null || !_me.Cine || _cam == null) { _has = false; return; }
            var shot = _me.CineNow; var at = _cam.transform.position;
            if (_has && _shots == _me.CineShots) _moved = Mathf.Max(_moved, Vector3.Distance(at, _camWas));
            if (!_has || _shots != _me.CineShots)
            {
                _cuts.Add($"{FirstPersonController.CineNames[shot.kind]} ({_me.CineWhy})"); _kinds.Add(shot.kind);
                // (one that takes over while I am going somewhere stands ahead of me: I come to it, as round a racetrack)
                var v = _me.CineVelocity; var flat = new Vector3(v.x, 0, v.z);
                if (_has && flat.magnitude > 2f && shot.kind != FirstPersonController.CineRoom && shot.kind != FirstPersonController.CineBehind)
                { _onTheGo++; if (Vector3.Dot(flat.normalized, shot.at - _me.transform.position) > 0f) _ahead++; }
                _cutAt = Time.time;
            }
            _heldMost = Mathf.Max(_heldMost, Time.time - _cutAt);
            _has = true; _shots = _me.CineShots; _camWas = at;
            _offShot = Mathf.Max(_offShot, Vector3.Distance(at, shot.at));
            var to = Chest - at; float dist = to.magnitude;
            _offAim = Mathf.Max(_offAim, Vector3.Angle(_cam.transform.forward, to) / Mathf.Max(1f, _cam.fieldOfView));
            _blind = Sees(at, Chest) ? 0f : _blind + Time.deltaTime; _blindMost = Mathf.Max(_blindMost, _blind);
            if (_cam.fieldOfView < shot.fovMin - 0.5f || _cam.fieldOfView > shot.fovMax + 0.5f) _fovOut += Time.deltaTime;
            float share = Mathf.Max(0.25f, _me.eyeHeight * _me.Size * 1.1f) / (2f * Mathf.Max(0.1f, dist) * Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
            _least = Mathf.Min(_least, share); _most = Mathf.Max(_most, share);
            if (_ear != null) _earOff = Mathf.Max(_earOff, Vector3.Distance(_ear.transform.position, _me.HeadPoint));
        }

        IEnumerator Hold(float seconds, params string[] keys)
        {
            float until = Time.time + seconds;
            while (Time.time < until) { foreach (var k in keys) Controls.Press(k); yield return null; }
        }
        IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            yield return new WaitForSeconds(12f);
            _me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true; var net = NetGame.Instance;
            if (_me == null || _me.head == null) { Check(false, "no player"); Log("done: 1 wrong"); yield break; }
            if (Mouse.current == null) InputSystem.AddDevice<Mouse>();
            if (Keyboard.current == null) InputSystem.AddDevice<Keyboard>();      // (the line to type is opened and sent by a key)
            _me.scripted = true; FirstPersonController.CineTrace = true;
            _cam = _me.head.GetComponent<Camera>(); _ear = _me.head.GetComponentInChildren<AudioListener>();
            if (Animals.Wildlife.One != null) { Animals.Wildlife.OnlyPut = true; Animals.Wildlife.One.Clear(); }

            // out on the lawn in front of the house, looking along the street
            var cc = _me.GetComponent<CharacterController>();
            var open = PlanDoc.World(13f, -7f, 0); float gy = World.Ground.Ready ? World.Ground.Height(new Vector2(13f, -7f)) : float.NaN;
            var lawn = new Vector3(open.x, (float.IsNaN(gy) ? open.y : gy) + 0.3f, open.z);
            cc.enabled = false; _me.transform.position = lawn; cc.enabled = true;
            _me.SetThirdPerson(false); _me.SetLook(90f, 0f); yield return new WaitForSeconds(1.5f);
            float baseFov = _cam != null ? _cam.fieldOfView : 0f; bool hud0 = Together.Console.HudShown;
            Check(_cam != null && !_me.Cine && !_me.ThirdPerson && hud0, $"standing on the lawn at {_me.transform.position:0.0}, through my own eyes, the lens at {baseFov:0.0}°");

            // ---- on, by its key
            Forget(); Controls.Press("cine"); yield return Frames(4);
            var s0 = _me.CineNow; float d0 = Vector3.Distance(_cam.transform.position, Chest);
            Check(_me.Cine && _me.ThirdPerson && UI.CineBars.Wanted && !Together.Console.HudShown && UI.CineBars.Said.Contains("gives your own camera back"),
                $"its key: it has the picture; my own head is drawn (I am seen from outside), the black bars are asked for, the rest of the screen is put away, and the lower bar says '{UI.CineBars.Said}'");
            Check(_offShot < 0.01f && d0 > 1.3f && Sees(_cam.transform.position, Chest) && _offAim < 0.2f && _cam.fieldOfView >= s0.fovMin - 0.5f && _cam.fieldOfView <= s0.fovMax + 0.5f,
                $"the first camera stands {FirstPersonController.CineNames[s0.kind]}, {d0:0.0} m from me, sees me, and looks at me (I am {_offAim * 100f:0}% of the picture's height off its middle); its lens is at {_cam.fieldOfView:0.0}° (it goes from {s0.fovMin:0} to {s0.fovMax:0})");
            float bar = UI.CineBars.BarHeight(1920f, 1080f), wideBar = UI.CineBars.BarHeight(3440f, 1440f);
            Check(Mathf.Abs((1080f - 2f * bar) - 1920f / 2.39f) < 1f && wideBar >= 1440f * 0.0625f - 0.01f, $"the bars: on a 1920 by 1080 screen {bar:0} dots each (the picture between them is 2.39 to 1); on a 3440 by 1440 one {wideBar:0} dots each (never less than a sixteenth of the height)");

            // ---- standing still: it changes camera by itself, and each one stands still
            yield return new WaitForSeconds(24f);
            Check(_me.Cine && _cuts.Count >= 3 && _moved < 0.001f && _offShot < 0.01f && _blindMost < 1.2f && _offAim < 0.3f && _fovOut < 0.1f,
                $"standing still for 24 s: {_cuts.Count} cameras, each standing still (the most one moved between cuts: {_moved * 1000f:0.0} mm), none blind to me for more than {_blindMost:0.0} s, I am never further than {_offAim * 100f:0}% of the picture's height off its middle: {string.Join("; ", _cuts)}");
            Check(_earOff < 0.02f, $"my ears are on my own head while it films me ({_earOff * 100f:0.0} cm off at the most)");

            // ---- running along the street: I go on as normal, the cameras stand ahead of me and turn as I pass
            // (down the middle of the street's longest straight road: the lawn ends at the garden hedge after 26 m.
            // I am put there with the camera on: it has to cut, and that is looked at too)
            Vector2 ra = default, rb = default; float rl = 0f; var street = Together.Build.Street.Doc;
            if (street != null) foreach (var road in street.roads) for (int i = 1; i < road.pts.Count; i++) { float l = Vector2.Distance(road.pts[i - 1], road.pts[i]); if (l > rl) { rl = l; ra = road.pts[i - 1]; rb = road.pts[i]; } }
            bool onRoad = rl > 100f; int before = _me.CineShots; string putWhy = "";
            if (onRoad)
            {
                var along = (rb - ra) / rl; var at = ra + along * 5f; float ry = World.Ground.Ready ? World.Ground.Height(at) : float.NaN;
                var w = PlanDoc.World(at.x, at.y, 0); var wd = PlanDoc.World(along.x, along.y, 0) - PlanDoc.World(0, 0, 0);
                _me.Warp(new Vector3(w.x, (float.IsNaN(ry) ? w.y : ry) + 0.3f, w.z)); _me.SetLook(Mathf.Atan2(wd.x, wd.z) * Mathf.Rad2Deg, 0f);
                yield return Frames(4); putWhy = _me.CineWhy; bool cutAtOnce = _me.CineShots > before, seesMe = Sees(_cam.transform.position, Chest);
                yield return new WaitForSeconds(1.2f);
                Check(_me.Cine && cutAtOnce && seesMe && putWhy == "I was put somewhere else", $"put down {Vector3.Distance(lawn, _me.transform.position):0} m away on the road with it on: another camera has the picture at once ({(cutAtOnce ? putWhy : "NO CUT")}), and sees me");
            }
            else Check(false, $"no straight road of 100 m to run along (the longest is {rl:0} m)");
            Forget(); var from = _me.transform.position; float yaw0 = _me.Yaw, r0 = Time.time;
            while (Time.time - r0 < 14f && Vector3.Distance(from, _me.transform.position) < 90f) { Controls.Press("forward"); Controls.Press("run"); yield return null; }
            float ran = Vector3.Distance(from, _me.transform.position), ranFor = Time.time - r0;
            Check(_me.Cine && ran > 50f && Mathf.Abs(Mathf.DeltaAngle(yaw0, _me.Yaw)) < 0.5f, $"running with it on: I ran {ran:0} m in {ranFor:0.0} s the way I was looking, and my own view was not turned ({Mathf.DeltaAngle(yaw0, _me.Yaw):0.0}°)");
            // (as round a racetrack: the one I have run past hands over to one that stands ahead of me. How many there
            // are in 90 m is chance: one far off with a long lens may keep the picture for up to 11 s)
            Check(_cuts.Count >= 2 && _onTheGo >= 1 && _ahead == _onTheGo && _heldMost < 11.6f && !_kinds.Contains(FirstPersonController.CineBehind) && _moved < 0.001f && _offShot < 0.01f && _blindMost < 1.2f && _offAim < 0.45f && _fovOut < 0.2f,
                $"{_cuts.Count} cameras of {_kinds.Count} kinds on the way, each standing still ({_moved * 1000f:0.0} mm); {_ahead} of the {_onTheGo} that took over as I ran stood ahead of me; none had the picture for more than {_heldMost:0.0} s, none was blind to me for more than {_blindMost:0.0} s, me in the picture all the time (at the most {_offAim * 100f:0}% of its height off the middle), filling {_least * 100f:0}% to {_most * 100f:0}% of its height: {string.Join("; ", _cuts)}");
            yield return new WaitForSeconds(1f);

            // ---- the mouse gives my own camera back, as it was
            _me.CineMouseForTest(8f); yield return Frames(5);
            Check(_me.Cine, "the mouse nudged a hair: it keeps the picture");
            _me.CineMouseForTest(60f); yield return Frames(3);
            Check(!_me.Cine && !_me.ThirdPerson && Vector3.Distance(_cam.transform.position, _me.HeadPoint) < 0.4f && Mathf.Abs(_cam.fieldOfView - baseFov) < 0.01f && !UI.CineBars.Wanted && Together.Console.HudShown,
                $"the mouse moved: my own camera at once, through my own eyes as before ({Vector3.Distance(_cam.transform.position, _me.HeadPoint) * 100f:0} cm from my head), the lens at {_cam.fieldOfView:0.0}° again, the bars going, the screen's things back");

            // ---- keys: moving ones keep it, the camera key and its own key give my camera back
            Controls.Press("cine"); yield return Frames(4); bool on1 = _me.Cine;
            Controls.Press("jump"); yield return new WaitForSeconds(1.5f); Controls.Press("emote_0"); yield return new WaitForSeconds(0.6f);
            Check(on1 && _me.Cine, "a jump and an emote with it on: it keeps the picture");
            // typing a line (she types to talk): the picture stays, and could stay with the keys taken for the line
            Controls.Press("chat"); yield return Frames(4); bool typing = NetGame.ChatHasKeys, kept = _me.Cine, could = _me.CineCantForTest(false) == null;
            Controls.Press("chat"); yield return Frames(4); bool shut = !NetGame.ChatHasKeys, kept2 = _me.Cine, couldNot = _me.CineCantForTest(false) != null;
            Check(typing && kept && could && shut && kept2 && couldNot, $"typing a line with it on: the line is open ({(typing ? "yes" : "NO")}), it keeps the picture ({(kept ? "yes" : "NO")}) and would with the keys taken by the line ({(could ? "yes" : "NO")}); the line sent ({(shut ? "shut" : "STILL OPEN")}): still on ({(kept2 ? "yes" : "NO")}), and with the keys taken by something else it would not be ({(couldNot ? "right" : "WRONG")})");
            Controls.Press("camera"); yield return Frames(3);
            Check(!_me.Cine && !_me.ThirdPerson, "the camera key: my own camera back, and through my own eyes as it was (the press did not also change my view)");
            Controls.Press("cine"); yield return Frames(4); bool on2 = _me.Cine; Controls.Press("cine"); yield return Frames(3);
            Check(on2 && !_me.Cine, "its own key again: off");
            _me.SetThirdPerson(true); yield return Frames(3); Controls.Press("cine"); yield return Frames(4); bool on3 = _me.Cine; _me.CineForTest(false); yield return Frames(3);
            Check(on3 && !_me.Cine && _me.ThirdPerson, "from behind my head: on, and given back behind my head");
            _me.SetThirdPerson(false); yield return Frames(3);

            // ---- the phone: it does not come on with it up, and goes when it comes up
            FirstPersonController.PointerMode = true; yield return Frames(2); Controls.Press("cine"); yield return Frames(4); bool withPhone = _me.Cine;
            FirstPersonController.PointerMode = false; yield return Frames(2); Controls.Press("cine"); yield return Frames(4); bool on4 = _me.Cine;
            FirstPersonController.PointerMode = true; yield return Frames(3); bool gone = !_me.Cine; FirstPersonController.PointerMode = false; yield return Frames(2);
            Check(!withPhone && on4 && gone && !_me.ThirdPerson, "with the phone up it does not come on; on, and the phone raised: my own camera back");

            // ---- in a room: the cameras are in there with me
            var hall = HousePlan.Rooms.FirstOrDefault(r => r.house == null && r.kind == "hall") ?? HousePlan.Rooms.FirstOrDefault(r => r.house == null && r.kind == "room");
            if (hall == null) Check(false, "no room to stand in");
            else
            {
                var mid = new Vector3(hall.box.center.x, hall.box.min.y + 1.2f, hall.box.center.z);
                var floor = Physics.Raycast(mid, Vector3.down, out var fl, 3f, ~0, QueryTriggerInteraction.Ignore) ? fl.point : mid - Vector3.up * 1.2f;
                _me.Warp(floor + Vector3.up * 0.05f); yield return new WaitForSeconds(1.5f);
                Forget(); Controls.Press("cine"); yield return Frames(4);
                bool roofOver = Physics.Raycast(_cam.transform.position, Vector3.up, 30f, ~0, QueryTriggerInteraction.Ignore);
                var k0 = _me.CineNow.kind; float dr = Vector3.Distance(_cam.transform.position, Chest);
                yield return new WaitForSeconds(13f);
                Check(_me.Cine && roofOver && _cuts.Count >= 2 && _moved < 0.001f && _blindMost < 1.2f && _offAim < 0.35f,
                    $"in {hall.name}: the first camera is {FirstPersonController.CineNames[k0]}, {dr:0.0} m from me, under the roof with me; in 13 s {_cuts.Count} cameras, each still, none blind to me for more than {_blindMost:0.0} s: {string.Join("; ", _cuts)}");
                _me.CineForTest(false); yield return Frames(3);
            }

            // ---- in the air: it comes on by itself when the autopilot has held a course for a while
            _me.Warp(lawn); _me.SetLook(90f, 0f); yield return new WaitForSeconds(0.8f);
            string key = HouseLayout.NewKey();
            net.SendHandPlace(new HouseLayout.State { key = key, id = "shoes_comet", present = true, pos = lawn + Vector3.right * 1.2f, rot = Quaternion.identity }); yield return new WaitForSeconds(1f);
            var shoes = Together.Fly.Shoes.ByKey(key);
            if (shoes == null) Check(false, "no flying shoes to put on");
            else
            {
                shoes.Use(_me); yield return new WaitForSeconds(1f);
                _me.aiDriven = true; _me.aiFly = true; _me.aiClimb = 4f; _me.aiMove = new Vector3(0, 0, 8f); yield return new WaitForSeconds(6f);
                _me.aiClimb = 0f; yield return new WaitForSeconds(2.5f);
                FirstPersonController.CineAutoForTest = true; FirstPersonController.CineAutoAfter = 3f; FirstPersonController.CineAutoQuiet = 1f; FirstPersonController.CineAutoAgain = 5f;
                bool auto = _me.AutopilotForTest(true); _me.aiMove = Vector3.zero; float t0 = Time.time, body0 = _me.transform.eulerAngles.y; var a0 = _me.transform.position;
                Forget(); float cameAt = -1f;
                while (Time.time - t0 < 9f && cameAt < 0f) { if (_me.Cine) cameAt = Time.time - t0; yield return null; }
                Check(auto && _me.InFlight && cameAt > 2.5f && cameAt < 5f && UI.CineBars.Said.Contains("gives your own camera back"), $"in the flying shoes, the autopilot holding my course: the cinematic camera came on by itself after {cameAt:0.0} s (asked for after 3), and says how to get out of it");
                yield return new WaitForSeconds(15f);
                float flew = Vector3.Distance(a0, _me.transform.position);
                Check(_me.Cine && _me.Autopilot && flew > 40f && Mathf.Abs(Mathf.DeltaAngle(body0, _me.transform.eulerAngles.y)) < 1f && _cuts.Count >= 2 && _onTheGo >= 1 && _ahead == _onTheGo && _heldMost < 11.6f && !_kinds.Contains(FirstPersonController.CineBehind) && _moved < 0.001f && _blindMost < 1.2f && _offAim < 0.45f,
                    $"15 s of it in the air: the autopilot still holds ({flew:0} m flown, my body as it was), {_cuts.Count} cameras of {_kinds.Count} kinds, each still; {_ahead} of the {_onTheGo} that took over in flight stood ahead of me; none had the picture for more than {_heldMost:0.0} s; me in the picture (at the most {_offAim * 100f:0}% off its middle, {_least * 100f:0}% to {_most * 100f:0}% of its height): {string.Join("; ", _cuts)}");
                // the mouse takes it: it comes again, but only after the mouse has been left alone a good while longer
                _me.CineMouseForTest(60f); yield return Frames(3); bool took = !_me.Cine; float t1 = Time.time; float again = -1f;
                while (Time.time - t1 < 12f && again < 0f) { if (_me.Cine) again = Time.time - t1; yield return null; }
                Check(took && again > 4.5f && again < 8f, $"the mouse took my camera back; left alone, the cinematic camera came on again after {again:0.0} s (asked for after 5)");
                // its own key: off for as long as this course is held
                Controls.Press("cine"); yield return Frames(3); bool off = !_me.Cine; yield return new WaitForSeconds(8f);
                Check(off && !_me.Cine && _me.Autopilot, "its own key in the air: off, and it does not come on by itself again while this course is held (8 s)");
                // the setting off: never by itself
                _me.AutopilotForTest(false); yield return Frames(3); _me.aiDriven = true; FirstPersonController.CineAutoForTest = false;
                bool auto2 = _me.AutopilotForTest(true); yield return new WaitForSeconds(6f);
                Check(auto2 && !_me.Cine, "with the setting at 'only with its key': 6 s of autopilot, and it did not come on");
                Controls.Press("cine"); yield return Frames(4);
                Check(_me.Cine, "and its key still brings it on in the air");
                // brought on by its key it is mine: it stays when the autopilot lets go
                _me.aiDriven = false; yield return Frames(2); _me.AutopilotForTest(false); yield return Frames(4);
                Check(_me.Cine && !_me.Autopilot, "brought on by its key: it stays when the autopilot lets go");
                _me.CineForTest(false); yield return Frames(2);
                // the one the autopilot brought goes with the autopilot
                FirstPersonController.CineAutoForTest = true; _me.aiDriven = true; bool auto3 = _me.AutopilotForTest(true); float t3 = Time.time;
                while (Time.time - t3 < 8f && !_me.Cine) yield return null; bool came3 = _me.Cine;
                _me.aiDriven = false; yield return Frames(2); bool held3 = _me.Cine && _me.Autopilot; _me.AutopilotForTest(false); yield return Frames(4);
                Check(auto3 && came3 && held3 && !_me.Cine, $"on by itself again ({(came3 ? "yes" : "NO")}), still on with the autopilot holding ({(held3 ? "yes" : "NO")}); the autopilot let go: my own camera is back at once");
                _me.CineForTest(false); _me.AutopilotForTest(false); FirstPersonController.CineAutoForTest = null;
                _me.aiDriven = true; _me.aiFly = false; _me.aiClimb = 0; yield return new WaitForSeconds(1f);
                _me.ShoesOff(); _me.aiDriven = false; yield return new WaitForSeconds(0.5f);
            }
            Check(!_me.Cine && !UI.CineBars.Wanted && Together.Console.HudShown && Mathf.Abs(_cam.fieldOfView - baseFov) < 0.01f, $"at the end: my own camera, the screen's things shown, the lens at {_cam.fieldOfView:0.0}°");
            Log($"done: {_wrong} wrong");
        }
    }
}
