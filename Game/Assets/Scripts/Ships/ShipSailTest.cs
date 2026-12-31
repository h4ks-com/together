using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Ships
{
    /// <summary>-tg-shiptest host|guest [only=sail,walk,ladder,plank,rail,pool,meet,fly,shoal,berth,far,guest]: sailing, silent, nothing saved. The wind and the sails, a tack, the anchor, every deck walked while she leans, ladder, plank and over the
    /// side, the pool and its boat, two hulls that meet, the ground, the autopilot round an island and into a harbor, flying and coming down. A second game (guest) goes along
    /// and watches how smoothly she moves. Lines "[Ships] ok:" and "[Ships] WRONG:", then "[Ships] done".</summary>
    public class ShipSailTest : MonoBehaviour
    {
        static string Role() { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-tg-shiptest"); return i < 0 ? null : i + 1 < a.Length && !a[i + 1].StartsWith("-") ? a[i + 1] : "host"; }
        public static bool On => Role() != null;
        /// <summary>The parts asked for (all of them, if none is named).</summary>
        static readonly string[] Parts = { "view", "land", "sail", "walk", "ladder", "plank", "rail", "pool", "meet", "fly", "shoal", "berth", "far", "guest" };
        static HashSet<string> _only; static bool Part(string p) { if (_only == null) { var a = Environment.GetCommandLineArgs().FirstOrDefault(q => q.StartsWith("only=")); _only = new HashSet<string>(a == null ? new string[0] : a.Substring(5).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)); foreach (var q in _only) if (!Parts.Contains(q)) Log($"WRONG: there is no part \"{q}\" (there are {string.Join(", ", Parts)})"); } return _only.Count == 0 || _only.Contains(p); }
        static void Log(string s) => Debug.Log("[Ships] " + s); int _wrong; void Check(bool ok, string what) { if (!ok) _wrong++; Log((ok ? "ok: " : "WRONG: ") + what); }
        FirstPersonController _me; Vector3 _open;
        static IEnumerator Until(Func<bool> yes, float most) { float t = Time.time + most; while (!yes() && Time.time < t) yield return null; }
        static IEnumerator Hold(float seconds, params string[] keys) { float t = Time.time + seconds; while (Time.time < t) { foreach (var k in keys) Controls.Press(k); yield return null; } }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; Merchants.Off = true; bool guest = Role() == "guest"; yield return new WaitForSeconds(guest ? 6 : 10); float t = Time.time + 240; while (Time.time < t && (!Town.Town.Ready || Media.Radio.LocalPlayer() == null || !ShipChart.Draw())) yield return new WaitForSeconds(0.5f);
            _me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true; if (Mouse.current == null) InputSystem.AddDevice<Mouse>(); if (_me == null || !ShipChart.Ready) { Log("WRONG: no player, or the chart of the sea was never drawn"); Log("done, 1 wrong"); yield break; } _me.scripted = true; if (ShipPlan.Get("galleon") == null || ShipPlan.Get("brig") == null) { Log("WRONG: no plan of the galleon or the brig"); Log("done, 1 wrong"); yield break; }
            if (!guest) Time.maximumDeltaTime = 0.05f; var stack = new Stack<IEnumerator>(); stack.Push(guest ? Guest() : Host());      // (a step that breaks is told and ends that part, not the test)
            while (stack.Count > 0) { object now = null; bool more = false; try { more = stack.Peek().MoveNext(); now = more ? stack.Peek().Current : null; } catch (Exception e) { _wrong++; Log("WRONG: it broke: " + e.Message + " " + e.StackTrace?.Split('\n').FirstOrDefault()); stack.Pop(); continue; } if (!more) { stack.Pop(); continue; } if (now is IEnumerator deeper) stack.Push(deeper); else yield return now; }
            Time.timeScale = 1; ShipWind.Fixed = null; Log(guest ? $"guest done, {_wrong} wrong" : $"done, {_wrong} wrong");
        }

        // ------------------------------------------------------------------ helpers

        static Vector3 OpenSea() { Vector3 best = Vector3.zero; float bs = -1; for (float x = -7000; x <= 7000; x += 500) for (float z = -7000; z <= 7000; z += 500) { float least = 60; for (int k = 0; k < 12 && least > bs; k++) { var o = Quaternion.Euler(0, k * 30, 0) * Vector3.forward * (k % 2 == 0 ? 1000 : 500); least = Mathf.Min(least, ShipChart.Depth(x + o.x, z + o.z)); } least -= new Vector2(x, z).magnitude * 0.0005f; if (least > bs) { bs = least; best = new Vector3(x, 0, z); } } return best; }
        static Ship New(string plan, string who, Vector3 at, float yaw) { var s = ShipBook.New(plan, who, ShipHarbor.All.Count > 0 ? ShipHarbor.All[0].id : null); if (s == null) return null; s.harbor = null; s.anchored = false; s.x = at.x; s.z = at.z; s.yaw = yaw; ShipBook.Remake(s); var ship = Ship.Of(s.key); ship?.PutAt(at, yaw); return ship; }
        IEnumerator Aboard(Ship s, bool wheel) { if (_me.Aboard != null && _me.Aboard != s) { _me.StepOver(s, s.plan.Of("capstan").First().At); _me.PlaceAboard(_me.AboardAt); } if (_me.Aboard == null) { _me.Warp(s.ToWorld(s.plan.Of("gangway").First().At) + Vector3.up * 0.2f); yield return null; if (_me.Aboard == null) _me.Board(s, -1); } if (wheel) { if (_me.AboardSpot >= 0 && !_me.AtHelm) _me.LeaveSpot(); if (!_me.AtHelm) _me.TakeSpot(s.HelmSpot); } else if (_me.AboardSpot >= 0) _me.LeaveSpot(); yield return null; yield return null; }
        /// <summary>There on foot, with the keys, along the way over the decks.</summary>
        bool _got; IEnumerator Walk(Ship s, Vector3 to, float close = 0.8f, float most = 70)
        {
            _got = false; if (_me.AboardSpot >= 0) { _me.LeaveSpot(); yield return null; } var way = ShipPath.Find(s, _me.AboardAt, to); if (way == null) { Log($"no way on foot from {_me.AboardAt} to {to}"); yield break; } float till = Time.time + most; int i = 0; while (i < way.Count && Time.time < till && _me.Aboard == s) { var d = way[i] - _me.AboardAt; d.y = 0; if (d.magnitude < 0.25f) { i++; continue; } var w = s.transform.TransformDirection(d); _me.SetLook(Mathf.Atan2(w.x, w.z) * Mathf.Rad2Deg, 0); Controls.Press("forward"); yield return null; }
            var e = _me.AboardAt - to; _got = _me.Aboard == s && new Vector2(e.x, e.z).magnitude < close + 0.5f && Mathf.Abs(e.y) < 1.2f;
        }
        static float Off(Ship s, float heading) => Mathf.Abs(Mathf.DeltaAngle(s.Yaw, heading));

        // ------------------------------------------------------------------ all of it

        IEnumerator Host()
        {
            _open = OpenSea(); Log($"open sea at {_open}, {ShipHarbor.All.Count} harbors"); ShipWind.Fixed = new Vector3(0, 0, -9);      // (out of the north, a good sailing breeze)
            var a = New("galleon", ShipBook.Me, _open, 90); Check(a != null, "a galleon put to sea"); if (a == null) yield break; yield return Aboard(a, true); Check(_me.Aboard == a && _me.AtHelm, "aboard her and at the wheel");
            // (do the keys get through to the player at all? without them nothing below means anything)
            { a.Order("stop"); bool got = false; for (float t = Time.time + 3; Time.time < t && !got;) { Controls.Press("right"); yield return null; got = a.Keys.x > 0.5f; } Check(got, "the keys reach the wheel"); if (!got) yield break; }
            if (Part("guest") && NetGame.Instance != null) { yield return Until(() => NetGame.Instance.Others.Any(o => o != null), 45); if (NetGame.Instance.Others.Any(o => o != null)) { a.Order("sails", "full"); a.Order("heading", "100"); Log("a guest is here: 90 seconds at the usual pace"); yield return Hold(90); } else Log("nobody else here: the part with a guest is left out"); }
            if (Part("view")) yield return View(a); if (Part("land")) yield return Landing(a); Time.timeScale = 4; if (Part("sail")) yield return Sailing(a); if (Part("walk")) yield return Decks(a); if (Part("ladder")) yield return Nest(a); if (Part("plank")) yield return Plank(a); if (Part("rail")) yield return Rail(a); if (Part("pool")) yield return Pool(a); if (Part("meet")) yield return Meet(a); if (Part("fly")) yield return Flying(a); if (Part("shoal")) yield return Shoal(a); if (Part("berth")) yield return Berths(a); if (Part("far")) yield return Far(a);
        }

        /// <summary>The camera at the wheel: how often it goes in and out of my eyes and how far it jumps in a frame, behind my head as it was and on the ship as it is, while she sails, turns and leans and I look about.</summary>
        IEnumerator View(Ship first)
        {
            foreach (var s in new[] { first, New("brig", ShipBook.Me, _open + new Vector3(0, 0, 500), 90) })
            {
                yield return Aboard(s, true); s.Order("sails", "full"); s.Order("heading", "70"); _me.SetThirdPerson(true); yield return Hold(25);
                foreach (bool old in new[] { true, false })
                {
                    FirstPersonController.HeadViewForTest = old; yield return Hold(2); int slid = _me.SlidForTest, big = 0, inside = 0, n = 0; float worst = 0, low = 99, near = 1e9f; var h = _me.head; var was = h.position - s.transform.position; float t0 = Time.time; s.Order("heading", "110"); var q = h.rotation;
                    while (Time.time < t0 + 40)
                    {
                        float t = Time.time - t0; _me.SetLook(s.Yaw + (t < 20 ? Mathf.Sin(t * 0.4f) * 35 : (t - 20) * 18), 8 + 10 * Mathf.Sin(t * 0.3f)); yield return null; var c = h.position - s.transform.position; float turned = Quaternion.Angle(q, h.rotation) * Mathf.Deg2Rad * c.magnitude, jump = (c - was).magnitude - turned; was = c; q = h.rotation; n++; worst = Mathf.Max(worst, jump); if (jump > 0.5f) big++;
                        var l = s.transform.InverseTransformPoint(h.position); if (Mathf.Abs(l.x) < s.plan.beam / 2 && Mathf.Abs(l.z) < s.plan.length / 2 && l.y < 12) inside++; low = Mathf.Min(low, h.position.y - Ship.World_Sea); near = Mathf.Min(near, c.magnitude);
                    }
                    slid = _me.SlidForTest - slid; string said = $"{s.plan.id}, the camera {(old ? "behind my head, as it was" : "on the ship")}: in and out of my eyes {slid} times in 40 s, {big} jumps of more than half a meter, the worst {worst:0.00} m, {inside * 100 / Mathf.Max(1, n)}% of the time within her hull, never nearer than {near:0} m, {low:0.0} m over the sea at least";
                    if (old) Log(said); else Check(big == 0 && inside == 0 && low > 1 && _me.SeesHerShip, said);
                }
                for (int i = 0; i < 30; i++) { _me.ZoomStep(1); yield return null; } yield return Hold(0.5f); float far = (_me.head.position - s.transform.position).magnitude; int notches = 0; while (_me.ThirdPerson && notches < 60) { _me.ZoomStep(-1); notches++; yield return null; } yield return null; Check(far > s.plan.length * 1.9f && far < 125 && !_me.ThirdPerson && (_me.head.position - _me.EyePoint).magnitude < 0.5f, $"the wheel all the way out: {far:0} m; all the way in ({notches} notches): my own eyes at the wheel");
                _me.SetThirdPerson(true); yield return Hold(2); bool there = _me.SeesHerShip; _me.LeaveSpot(); yield return Hold(1.5f); Check(there && !_me.SeesHerShip && (_me.head.position - _me.EyePoint).magnitude < 8, $"letting go of the wheel: the camera is with me again, {(_me.head.position - _me.EyePoint).magnitude:0.0} m from my eyes"); s.Order("stop"); _me.SetThirdPerson(false);
            }
            yield return Aboard(first, true);
        }

        /// <summary>Down out of the air in the flying shoes, steeply and fast, onto every part of her while she sails: one stands on a deck, and never comes out underneath. Then out of the sea by swimming at her; and in the eye of the wind she doesn't go backwards.</summary>
        IEnumerator Landing(Ship first)
        {
            var net = FindAnyObjectByType<NetGame>(); string key = HouseLayout.NewKey(); net.SendHandPlace(new HouseLayout.State { key = key, id = "shoes_comet", present = true, pos = _me.transform.position + Vector3.right, rot = Quaternion.identity }); yield return new WaitForSeconds(1.5f); var shoes = Fly.Shoes.ByKey(key); if (shoes == null) { Check(false, "no flying shoes to land in"); yield break; } if (_me.Feet != shoes) shoes.Use(_me); yield return new WaitForSeconds(1);
            foreach (var s in new[] { first, New("brig", ShipBook.Me, _open + new Vector3(0, 0, 700), 90) })
            {
                yield return Aboard(s, true); s.Order("sails", "full"); s.Order("heading", "100"); yield return Hold(15); if (_me.Aboard != null) _me.Overboard(s.ToWorld(new Vector3(0, 60, 0))); yield return null; int ok = 0, n = 0; string first_ = "";
                foreach (float speed in new[] { 12f, 25f, 40f }) foreach (float z in new[] { -0.42f, -0.25f, -0.1f, 0.08f, 0.25f, 0.4f }) foreach (float x in new[] { -0.3f, 0f, 0.36f })
                {
                    if (_me.Aboard != null) _me.Overboard(s.ToWorld(new Vector3(0, 60, 0))); yield return null; var aim = s.ToWorld(new Vector3(x * s.plan.beam, 7, z * s.plan.length)); var from = aim + new Vector3(-9, 24, 6); _me.Warp(from); _me.aiDriven = true; yield return null; float till = Time.time + 6, low = 99; _me.SoarForTest((aim - from).normalized * speed + s.Velocity);
                    while (Time.time < till && _me.Aboard == null && !_me.Swimming) { _me.SoarForTest(((s.ToWorld(new Vector3(x * s.plan.beam, 5, z * s.plan.length)) - _me.transform.position).normalized * speed) + s.Velocity); yield return null; low = Mathf.Min(low, s.ToLocal(_me.transform.position).y); }
                    _me.aiDriven = false; for (float t = Time.time + 0.7f; Time.time < t;) yield return null; n++; bool good = _me.Aboard == s && _me.AboardAt.y > 3 && low > 2; if (good) ok++; else if (first_ == "") first_ = $"; first at {x:0.00} across, {z:0.00} along, {speed} m/s: aboard {_me.Aboard != null}, at {(_me.Aboard != null ? _me.AboardAt : s.ToLocal(_me.transform.position))}, lowest {low:0.0}";
                }
                Check(ok == n, $"{s.plan.id}: {ok} of {n} landings out of the air end on a deck{first_}");
                if (_me.Aboard == s) _me.Overboard(s.ToWorld(new Vector3(s.plan.beam / 2 + 5, 2, 0))); s.Order("stop"); s.Order("sails", "furled"); yield return Hold(12); _me.Warp(s.ToWorld(new Vector3(s.plan.beam / 2 + 5, 1, 0))); yield return Until(() => _me.Swimming, 8); float t0 = Time.time; bool swam = _me.Swimming; while (Time.time < t0 + 15 && _me.Aboard == null) { var d = s.transform.position - _me.transform.position; _me.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0); Controls.Press("forward"); yield return null; } Check(swam && _me.Aboard == s, $"{s.plan.id}: swimming at her side brings one aboard, no key ({Time.time - t0:0.0} s)");
                s.PutAt(_open + new Vector3(0, 0, s == first ? 0 : 700), 0); s.Order("sails", "full"); float back = 0; for (float t = Time.time + 40; Time.time < t;) { back = Mathf.Min(back, s.Ahead); yield return null; } yield return Aboard(s, true); float y0 = s.Yaw; yield return Hold(25, "right"); float turned = Mathf.DeltaAngle(y0, s.Yaw); s.Order("heading", "80"); yield return Hold(35); Check(back > -0.05f && Mathf.Abs(turned) > 25 && s.Ahead > 3, $"{s.plan.id}: bow in the wind with all sail she never goes backwards ({back:0.00} m/s); the wheel turns her out of it ({turned:0} degrees in 25 s), and off she goes, {s.Ahead:0.0} m/s");
            }
            yield return Aboard(first, true);
        }

        IEnumerator Sailing(Ship a)
        {
            a.Order("stop"); a.PutAt(_open, 90); a.Order("sails", "full"); yield return Hold(100); Check(a.Ahead > 4 && a.Ahead < 12, $"wind abeam, all sail: {a.Ahead:0.0} m/s, leaning {a.Heel:0.0} degrees, {Mathf.Abs(a.Drift):0.00} m/s of leeway"); Check(a.Heel < 14 && a.Heel > -14 && Mathf.Abs(a.Air.lean) > 1, $"the wind leans her {a.Air.lean:0.0} degrees");
            float worst = 0, tip = 0; for (float t = Time.time + 40; Time.time < t;) { worst = Mathf.Max(worst, Mathf.Abs(a.Heel)); tip = Mathf.Max(tip, Mathf.Abs(a.Pitch)); yield return null; } Check(worst < 14 && tip < 4, $"never past {worst:0.0} degrees of lean or {tip:0.0} of pitch");
            float y = a.Yaw; yield return Hold(12, "right"); Check(Mathf.DeltaAngle(y, a.Yaw) > 12, $"the wheel to starboard turns her that way: {Mathf.DeltaAngle(y, a.Yaw):0} degrees in 12 seconds"); a.PutAt(_open, 0); a.Order("sails", "full"); yield return Hold(40); Check(a.Ahead < 1f, $"straight into the wind she doesn't go: {a.Ahead:0.0} m/s");
            a.PutAt(_open, 70); a.Order("heading", "70"); yield return Hold(70); float v = a.Ahead; float t0 = Time.time; a.Order("heading", "290"); float slow = v; while (Time.time < t0 + 200 && (Off(a, 290) > 12 || a.Ahead < 1)) { slow = Mathf.Min(slow, a.Ahead); yield return null; } Check(Off(a, 290) < 14 && a.Ahead > 0.9f, $"from one tack to the other in {Time.time - t0:0} seconds, {v:0.0} m/s before, slowest {slow:0.0}, {a.Ahead:0.0} after");
            a.Order("stop"); a.Order("sails", "furled"); yield return Hold(60); a.Order("anchor", "down"); yield return Hold(25); var at = a.transform.position; bool deep = ShipChart.Depth(at.x, at.z) > 75; if (!deep) { yield return Hold(120); float d = ShipHarbor.Flat(at, a.transform.position); Check(a.state.anchored && d < a.plan.length * 2.2f && Mathf.Abs(a.Ahead) < 0.8f, $"at anchor she swings about, {d:0} m in two minutes, {a.Ahead:0.00} m/s"); a.Order("anchor", "up"); yield return Until(() => a.Cable <= 0.01f, 90); Check(a.Cable <= 0.01f, "the anchor comes up again"); }
            else Log("the sea is too deep here for the anchor"); a.Order("yards", "30"); yield return Hold(8); Check(!a.AutoTrim && a.rigs.Where(r => r.square).All(r => Mathf.Abs(r.brace - 30) < 25), "the yards are hauled round by order"); a.Order("trim"); Check(a.AutoTrim, "and trimmed for the wind again");
            Check(Ship.Dry(a.transform.TransformPoint(new Vector3(0, -1.2f, 0))) && !Ship.Dry(a.transform.TransformPoint(new Vector3(a.plan.beam, -1.2f, 0))) && !Ship.Dry(a.transform.TransformPoint(new Vector3(0, -1.2f, a.plan.length))), "the hold is dry, and the sea beside her is not");
        }

        IEnumerator Decks(Ship a)
        {
            foreach (var s in new[] { a, New("brig", ShipBook.Me, _open + new Vector3(0, 0, 400), 90) })
            {
                if (s == null) { Check(false, "no brig"); yield break; } s.PutAt(s == a ? _open : _open + new Vector3(0, 0, 400), 90); s.Order("sails", "full"); s.Order("heading", "90"); yield return Aboard(s, false); yield return Hold(20); var done = new HashSet<string>(); int far = 0;
                foreach (var p in s.plan.places.Where(p => p.kind == "pump" || p.kind == "galley" || p.kind == "bell" || p.kind == "helm" || p.kind == "capstan" || p.kind == "gate_lever" || p.kind == "map_table" || p.kind == "gangway").GroupBy(p => p.kind + Mathf.RoundToInt(p.At.y)).Select(g => g.First())) { var to = s.Floor(p.At); yield return Walk(s, to); if (_got) { far++; done.Add(p.kind); } else Check(false, $"{s.label}: walked for {p.id} at {to}, came to {_me.AboardAt}{(_me.Aboard == s ? "" : ", and is off her")}"); if (_me.Aboard != s) yield return Aboard(s, false); }
                Check(far >= 6, $"{s.label}: walked to {far} places on every deck while she sails at {s.Ahead:0.0} m/s: {string.Join(", ", done)}");
                var top = s.plan.levels.Where(l => !l.id.StartsWith("stair") && !l.id.StartsWith("nest")).ToList(); int lost = 0; foreach (var l in top) { int n = 0; for (int j = 0; j < l.nz; j += 3) for (int i = 0; i < l.nx; i += 3) { short h = l.h[j * l.nx + i]; if (h == ShipPlan.Level.None) continue; var q = new Vector3(l.x0 + (i + 0.5f) * l.cell, h / 100f, l.z0 + (j + 0.5f) * l.cell); if (s.Room(s.ToWorld(q + Vector3.up * 1.5f), Vector3.up, 0.24f) < 0.2f) n++; } lost += n; } Check(lost < 40, $"{s.label}: room for the eyes over the floors ({lost} spots without)");
                if (s != a) { yield return Aboard(a, true); ShipBook.Remove(s.state); }
            }
        }

        IEnumerator Calm(Ship a) { a.Order("stop"); a.Order("sails", "furled"); a.PutAt(_open, 90); yield return Aboard(a, false); }
        IEnumerator Nest(Ship a)
        {
            yield return Calm(a); var ladder = a.plan.Of("ladder").FirstOrDefault(); if (ladder != null) { yield return Walk(a, a.Floor(ladder.At)); Ship.Uses["ladder"](a, ladder, _me); yield return Hold(22, "forward", "run"); float up = _me.AboardAt.y; Check(up > a.plan.height * 0.6f, $"up the ladder into the nest, {up:0} m over the water"); Ship.Uses["nest"](a, a.plan.Of("nest").First(), _me); yield return Hold(22, "back", "run"); Check(_me.AboardAt.y < 12 && _me.Aboard == a, $"and down again ({_me.AboardAt.y:0.0} m)"); }
        }

        IEnumerator Plank(Ship a)
        {
            yield return Calm(a); var plank = a.plan.Of("plank").First(); a.Order("plank", "out"); yield return Hold(5); yield return Walk(a, a.Floor(plank.At)); float yaw = a.Yaw + plank.yaw; _me.SetLook(yaw, 0); float t = Time.time + 14; while (Time.time < t && _me.Aboard == a) { Controls.Press("forward"); yield return null; } Check(_me.Aboard == null && Time.time - a.WalkedPlankAt < 3, "out along the plank and off its end"); yield return Until(() => _me.Swimming, 12); Check(_me.Swimming, "into the sea"); a.Order("plank", "in");
        }

        IEnumerator Rail(Ship a)
        {
            yield return Calm(a); yield return Walk(a, a.Floor(a.plan.Of("gangway").First().At)); Check(_got, "walked to the rail"); float till = Time.time + 6; while (Time.time < till && _me.Aboard == a) { Controls.Press("jump"); yield return null; yield return null; } Check(_me.Aboard == null, "over the rail with a jump"); yield return Until(() => _me.Swimming, 10); Check(_me.Swimming, "and into the sea");
            if (_me.Aboard == null) { string word = a.Word(_me); a.Use(_me); yield return null; yield return null; Check(_me.Aboard == a && _me.AboardAt.y > 1 && _me.AboardSpot < 0, $"out of the water by her side (\"{word}\"), on her deck at {_me.AboardAt}"); yield return Hold(2); }
        }

        IEnumerator Pool(Ship a)
        {
            foreach (var kind in SmallCraft.AllKinds)
            {
                a.PutAt(_open, 90); a.Order("sails", "furled"); a.state.boat = kind; yield return Until(() => a.Boat != null && a.Boat.kind == kind, 3); var b = a.Boat; Check(b != null && b.docked, $"a {kind} lies in the pool"); if (b == null) continue; yield return Aboard(a, false); yield return Walk(a, a.PoolSide(Vector3.right)); Check(_got, "walked to the pool"); _me.StepOver(b, b.spots[0].at); _me.TakeSpot(b.HelmSpot); yield return Hold(12, "forward"); Check(!b.docked && a.GateAt > 0.5f, "the gate opened and the boat goes out"); yield return Hold(14, "forward"); float d = ShipHarbor.Flat(b.transform.position, a.transform.position); Check(!b.docked && !b.Between && d > a.plan.length * 0.5f, $"out on the sea, {d:0} m from the middle of her");
                yield return Hold(8, "forward", "run"); d = ShipHarbor.Flat(b.transform.position, a.transform.position); Check(d > 30, $"and away, {d:0} m, {b.Velocity.magnitude:0.0} m/s"); float till = Time.time + 150; while (Time.time < till && !b.docked) { var o = a.ToWorld(a.PoolOut + new Vector3(0, 0, -6)); var to = o - b.transform.position; to.y = 0; if (to.magnitude < 7) { o = a.ToWorld(a.PoolOut); to = o - b.transform.position; to.y = 0; } float off = Mathf.DeltaAngle(b.transform.eulerAngles.y, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg); if (off > 6) Controls.Press("right"); else if (off < -6) Controls.Press("left"); if (Mathf.Abs(off) < 50 && b.Velocity.magnitude < Mathf.Clamp(to.magnitude * 0.25f, 1.2f, 6) && (to.magnitude > 22 || a.GateAt > 0.9f || to.magnitude > 12)) Controls.Press("forward"); yield return null; }
                Check(b.docked, "back into the pool"); yield return Until(() => a.GateAt < 0.05f, 25); Check(a.GateAt < 0.05f, "and the gate shut behind it"); if (_me.AboardSpot >= 0) _me.LeaveSpot(); _me.SetLook(a.Yaw + 90, 10); yield return null; bool used = b.UseIn(_me); yield return null; Check(used && _me.Aboard == a, "out of it into the ship"); if (_me.Aboard != a) yield return Aboard(a, false);
            }
            a.state.boat = null;
        }

        IEnumerator Meet(Ship a)
        {
            var b = New("brig", ShipBook.Me, _open + new Vector3(170, 0, 6), 0); yield return Aboard(a, true); a.PutAt(_open, 90); a.Order("sails", "full"); float least = 999; for (float t = Time.time + 110; Time.time < t;) { Ship.Nearest(a.transform.position - a.transform.forward * 18.7f, a.transform.position + a.transform.forward * 18.7f, b.transform.position - b.transform.forward * 10.8f, b.transform.position + b.transform.forward * 10.8f, out var p, out var q); p.y = q.y = 0; least = Mathf.Min(least, (p - q).magnitude); yield return null; }
            float room = (a.plan.beam + b.plan.beam) / 2; Check(least > room - 1.6f, $"sailed at a brig that lies across her way: the hulls never went into each other ({least:0.0} m between their middles, {room:0.0} is side by side)"); a.Order("heading", "180"); yield return Hold(80); Check(a.Ahead > 2, $"and she isn't held by it: {a.Ahead:0.0} m/s"); a.Order("stop"); yield return Aboard(a, true); ShipBook.Remove(b.state);
        }

        IEnumerator Flying(Ship a)
        {
            yield return Aboard(a, true); a.PutAt(_open, 90); a.Order("sails", "full"); a.state.dust.Clear(); a.state.dust.Add("fairy_dust"); a.state.dust.Add("fairy_dust"); a.state.dustLeft = 0; yield return Hold(2); Check(Mathf.Abs(a.DustLeft - 600) < 2, $"two canisters: {a.DustLeft:0} seconds"); float before = a.DustLeft; yield return Hold(20); Check(Mathf.Abs(a.DustLeft - before) < 0.5f, "nothing used on the water");
            float till = Time.time + 60; while (Time.time < till && !a.Flying) { Controls.Press("jump"); yield return null; } Check(a.Flying, $"up from a run at {a.Ahead:0.0} m/s"); if (!a.Flying) yield break; float left = a.DustLeft, real = Time.unscaledTime; yield return Hold(14, "forward", "run", "jump"); Check(a.High > 15, $"climbing: {a.High:0} m up at {a.Ahead:0.0} m/s"); float y = a.Yaw; yield return Hold(8, "forward", "right"); Check(Mathf.DeltaAngle(y, a.Yaw) > 20 && a.Heel > 8, $"banks round to starboard: {Mathf.DeltaAngle(y, a.Yaw):0} degrees, banked {a.Heel:0}");
            Check(Mathf.Abs(left - a.DustLeft - (Time.unscaledTime - real)) < 1.5f, $"dust by the clock: {left - a.DustLeft:0.0} seconds of it in {Time.unscaledTime - real:0.0}"); a.Order("hold"); float h = a.High; yield return Hold(1, "forward"); Check(a.PilotOn, "a key still held doesn't take the wheel back from the autopilot"); yield return Hold(29); Check(Mathf.Abs(a.High - h) < 14 && a.Flying && a.PilotOn, $"the autopilot holds her at {a.High:0} m ({h:0})"); yield return Hold(0.5f, "forward"); yield return null; Check(!a.PilotOn, "a key pressed afresh does"); a.Order("stop"); a.state.dust.Clear(); a.state.dustLeft = 0; till = Time.time + 160; float fast = 0; while (Time.time < till && a.Flying) { if (a.High < 2) fast = Mathf.Max(fast, -a.Climb); yield return null; } Check(!a.Flying && a.High < 0.1f && ShipChart.Depth(a.transform.position.x, a.transform.position.z) > a.plan.draft, $"with no dust she glides down to the sea, the last of it at {fast:0.0} m/s");
            // over land with the last of the dust: never down on it
            var (sea, way) = Coast(); if (way == Vector3.zero) { Log("no coast found to fly over"); yield break; } a.PutAt(sea, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg); a.state.dust.Add("fairy_dust"); a.state.dustLeft = 300; a.Order("sails", "full"); till = Time.time + 60; while (Time.time < till && !a.Flying) { Controls.Press("jump"); yield return null; } if (!a.Flying) { Check(false, "no run to be had off the coast"); yield break; }
            till = Time.time + 80; while (Time.time < till && ShipChart.Depth(a.transform.position.x, a.transform.position.z) > -1) { Controls.Press("forward"); Controls.Press("jump"); yield return null; } bool over = ShipChart.Depth(a.transform.position.x, a.transform.position.z) <= 0; a.state.dust.Clear(); a.state.dustLeft = 0; float low = 999; till = Time.time + 400; while (Time.time < till && a.Flying) { var p = a.transform.position; float d = ShipChart.Depth(p.x, p.z); if (d < 0) low = Mathf.Min(low, a.High - a.plan.draft + d); yield return null; } var e = a.transform.position; Check(over && !a.Flying && low > 0 && ShipChart.Depth(e.x, e.z) > a.plan.draft, $"out of dust over land: over it all ({low:0} m clear at the least) and down on the sea, {ShipChart.Depth(e.x, e.z):0} m deep there");
        }
        // open water with land straight ahead of it, a good run off
        static (Vector3, Vector3) Coast() { foreach (var h in ShipHarbor.All) for (int k = 0; k < 16; k++) { var d = Quaternion.Euler(0, k * 22.5f, 0) * Vector3.forward; var p = h.At + d * 900; if (ShipChart.Open(p.x, p.z, 8) && ShipChart.Clear(p, p - d * 450, 7)) { bool land = false; for (float s = 500; s < 1100; s += 40) if (ShipChart.Depth(p.x - d.x * s, p.z - d.z * s) < -2) land = true; if (land) return (p, -d); } } return (default, Vector3.zero); }

        IEnumerator Shoal(Ship a)
        {
            var (sea, way) = Coast(); if (way == Vector3.zero) yield break; yield return Aboard(a, true); a.Order("stop"); a.PutAt(sea, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg); ShipWind.Fixed = way * 9; a.Order("sails", "full"); float least = 99; for (float t = Time.time + 190; Time.time < t;) { var p = a.transform.position; least = Mathf.Min(least, ShipChart.Depth(p.x, p.z)); yield return null; } Check(least > 0.5f, $"run at the shore under all sail: she stops where it gets shallow, never on land ({least:0.0} m of water at the least), aground: {a.Aground}, {a.Ahead:0.0} m/s");
            ShipWind.Fixed = -way * 9; var from = a.transform.position; a.Order("sails", "full"); a.Order("heading", Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(-way.x, -way.z) * Mathf.Rad2Deg, 360)).ToString()); yield return Hold(240); Check(ShipHarbor.Flat(from, a.transform.position) > 60, $"and off again, {ShipHarbor.Flat(from, a.transform.position):0} m in four minutes");
            // and left alone on the shore, nobody doing anything: afloat again within a minute or so of running up
            a.Order("stop"); a.PutAt(sea, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg); ShipWind.Fixed = way * 9; a.Order("sails", "full"); yield return Until(() => a.Aground, 200); float t1 = Time.time; Check(a.Aground, "on the ground again"); yield return Until(() => a.HauledOff, 60); float t2 = Time.time; yield return Until(() => !a.HauledOff, 100); var e = a.transform.position; Check(!a.Aground && a.UnderKeel() > 0.5f && Time.time - t1 < 100, $"left alone she lies fast for {t2 - t1:0} s, is hauled off in {Time.time - t2:0} s, and floats with {a.UnderKeel():0.0} m under her keel"); ShipWind.Fixed = new Vector3(0, 0, -9);
        }

        // a brig in to a berth beside a pier, from the open side and from across the pier: water under her all the way; then down the gangway and ashore, on foot
        IEnumerator Berths(Ship a)
        {
            int tried = 0; foreach (var id in new[] { "tamsal", "goosegreen", "tessel" })
            {
                var h = ShipHarbor.Of(id); int k = h == null ? -1 : h.berths.FindIndex(q => q.size == "brig"); if (k < 0) { Log($"{id}: no brig's berth there"); continue; } tried++; var (spot, _) = h.BerthAt(k); spot.y = 0; Vector2 foot = default, head = default; float bd = 1e9f; foreach (var (f, e, _, _) in IslesHarbor.Ways()) { float d = (e - new Vector2(spot.x, spot.z)).magnitude; if (d < bd) { bd = d; foot = f; head = e; } } var o = new Vector3(head.x - foot.x, 0, head.y - foot.y).normalized; var side = Vector3.Cross(Vector3.up, o); float on = Mathf.Sign(Vector3.Dot(spot - new Vector3(head.x, 0, head.y), side)); var s = New("brig", ShipBook.Me, spot + o * 100, 0); if (s == null) { Check(false, "no brig"); yield break; }
                foreach (int way in new[] { 1, -1 })
                {
                    if (s.Tied) s.Order("cast off"); var from = spot + o * 95 + side * (on * way * 55); s.PutAt(from, Mathf.Atan2(o.x, o.z) * Mathf.Rad2Deg); yield return Aboard(s, false); s.Order("sails", "furled"); yield return Hold(8); float start = s.UnderKeel(), least = 99, t0 = Time.time; Vector3 at = from; string said = s.TieUp(k); while (Time.time < t0 + 360 && !s.Tied) { float u = s.UnderKeel(); if (u < least) { least = u; at = s.transform.position; } yield return null; }
                    Check(s.Tied && least > 0.2f, $"{h.name}, a brig from {(way > 0 ? "her own" : "the other")} side of the pier: \"{said}\" {(s.Tied ? "Tied up" : "NOT tied up")} after {Time.time - t0:0} s, {start:0.0} m under the keel at first, never less than {least:0.0} (at {at.x:0}, {at.z:0}), {s.UnderKeel():0.0} at the berth");
                }
                if (s.Tied)
                {
                    yield return new WaitForSecondsRealtime(4); yield return Hold(6); bool down = s.GangwayDown(out var inner, out var outer); Check(down, $"{h.name}: the gangway is down on the pier (I am {(_me.transform.position - s.transform.position).magnitude:0} m from her middle)"); if (down)
                    {
                        yield return Walk(s, s.Floor(s.plan.Of("gangway").OrderBy(g => (s.ToWorld(g.At) - outer).sqrMagnitude).First().At)); float till = Time.time + 25; while (Time.time < till && _me.Aboard == s) { To(outer + (outer - inner).normalized); yield return null; } var p = _me.transform.position; Check(_me.Aboard == null && !_me.Swimming && Mathf.Abs(p.y - outer.y) < 0.6f, $"{h.name}: on foot down the gangway, {inner.y - outer.y:0.0} m down, onto the pier at {p}");
                        var axis = new Vector3(foot.x, p.y, foot.y) + o * Mathf.Max(0, Vector3.Dot(p - new Vector3(foot.x, p.y, foot.y), o)); foreach (var goal in new[] { axis, new Vector3(foot.x, 0, foot.y), new Vector3(foot.x, 0, foot.y) - o * 6 }) { till = Time.time + 90; while (Time.time < till && _me.Aboard == null && ShipHarbor.Flat(_me.transform.position, goal) > 0.6f) { To(goal); Controls.Press("run"); yield return null; } }
                        p = _me.transform.position; Check(_me.Aboard == null && !_me.Swimming && ShipChart.Depth(p.x, p.z) < 0 && ShipHarbor.Flat(p, new Vector3(foot.x, 0, foot.y)) < 9, $"{h.name}: and along it ashore, at {p}, {ShipHarbor.Flat(p, new Vector3(foot.x, 0, foot.y)):0} m past the pier's foot, {-ShipChart.Depth(p.x, p.z):0.0} m over the sea");
                    }
                }
                yield return Aboard(a, false); ShipBook.Remove(s.state);
            }
            Check(tried > 0, $"brigs' berths tried in {tried} harbors");
        }
        void To(Vector3 at) { var d = at - _me.transform.position; _me.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0); Controls.Press("forward"); }

        IEnumerator Far(Ship a)
        {
            // two places with land between them
            Vector3 from = default, to = default; List<Vector3> way = null; foreach (var h in ShipHarbor.All.OrderBy(q => ShipHarbor.Flat(q.At, _open))) { for (int k = 0; k < 12 && way == null; k++) { var d = Quaternion.Euler(0, k * 30, 0) * Vector3.forward; var p = h.At + d * 700; var q = h.At - d * 700; if (!ShipChart.Open(p.x, p.z, 7) || !ShipChart.Open(q.x, q.z, 7) || ShipChart.Clear(p, q, 5)) continue; var job = ShipChart.Way(p, q, 6); yield return Until(() => job.IsCompleted, 20); if (job.IsCompleted && !job.IsFaulted && job.Result != null && job.Result.Count > 2) { float len = 0; for (int i = 1; i < job.Result.Count; i++) len += (job.Result[i] - job.Result[i - 1]).magnitude; if (len < 4500) { from = p; to = q; way = job.Result; } } } if (way != null) break; }
            if (way == null) { Check(false, "found no island to sail round"); yield break; } yield return Aboard(a, true); a.Order("stop"); a.PutAt(from, 0); var c = System.Globalization.CultureInfo.InvariantCulture; string said = a.Order("waypoint", to.x.ToString(c) + "," + to.z.ToString(c)); _me.LeaveSpot(); yield return Walk(a, a.Floor(a.plan.Of("bell").First().At)); float miles = 0; for (int i = 1; i < way.Count; i++) miles += (way[i] - way[i - 1]).magnitude; float t0 = Time.time, least = 99, towed = 0; while (Time.time < t0 + 2400 && (a.PilotOn || Time.time < t0 + 5)) { if (a.InTow) towed += Time.deltaTime; var p = a.transform.position; least = Mathf.Min(least, ShipChart.Depth(p.x, p.z)); yield return null; }
            float rest = ShipHarbor.Flat(a.transform.position, to); Check(rest < 180 && least > a.plan.draft && Time.time - t0 < 180 + miles / 7f * 2.5f, $"\"{said}\" By herself round an island in {(Time.time - t0) / 60:0.0} minutes ({miles:0} m of way, {towed:0} s of it in tow), {rest:0} m from the place at the end, never less than {least:0.0} m of water, with nobody at the wheel");
            var harbor = ShipHarbor.All.OrderBy(h => ShipHarbor.Flat(h.At, a.transform.position)).First(); said = a.Order("harbor", harbor.id); t0 = Time.time; while (Time.time < t0 + 2400 && (a.PilotOn || Time.time < t0 + 5) && !a.Tied) yield return null; yield return Hold(6); Check(a.Tied, $"\"{said}\" Tied up there after {(Time.time - t0) / 60:0.0} minutes ({a.Whereabouts()})");
            if (a.Tied) { yield return Hold(6); bool down = a.GangwayDown(out _, out var outer); Check(down, "the gangway is down on the pier"); if (down) { if (_me.AboardSpot >= 0) _me.LeaveSpot(); yield return Walk(a, a.Floor(a.plan.Of("gangway").OrderBy(g => (a.ToWorld(g.At) - outer).sqrMagnitude).First().At)); bool off = _me.Disembark(out var why); yield return Hold(2); Check(off && _me.Aboard == null && !_me.Swimming, $"off her onto it ({why}) at {_me.transform.position}"); } a.Order("cast off"); Check(!a.Tied, "and cast off again"); }
        }

        // ------------------------------------------------------------------ the second game: along for the ride

        IEnumerator Guest()
        {
            yield return Until(() => Ship.All.Any(q => !q.Merchant), 120); var s = Ship.All.FirstOrDefault(q => !q.Merchant); Check(s != null, "the guest sees the ship"); if (s == null) yield break; _me.Warp(s.ToWorld(s.plan.Of("gangway").First().At) + Vector3.up * 0.3f); yield return null; if (_me.Aboard == null) _me.Board(s, -1); yield return Hold(12); Check(_me.Aboard == s, "and is aboard"); float worst = 0, sum = 0, turn = 0; int n = 0; var was = s.transform.position; float wy = s.Yaw; Vector3 v = Vector3.zero;
            for (float t = Time.time + 40; Time.time < t;) { yield return null; float dt = Mathf.Max(Time.deltaTime, 1e-4f); var p = s.transform.position; var now = (p - was) / dt; if (n > 5) { float jump = (now - v).magnitude * dt; worst = Mathf.Max(worst, jump); sum += jump; turn = Mathf.Max(turn, Mathf.Abs(Mathf.DeltaAngle(wy, s.Yaw)) / dt); } v = now; was = p; wy = s.Yaw; n++; }
            Check(worst < 0.12f, $"she moves smoothly here too: {s.Ahead:0.0} m/s, the worst frame {worst * 100:0.0} cm off an even pace, {sum / Mathf.Max(1, n) * 1000:0.0} mm as a rule, turning {turn:0.0} degrees a second at most"); yield return Walk(s, s.Floor(s.plan.Of("bell").First().At)); Check(_got, "the guest walks her decks while the other one steers"); s.Order("bell"); string r = s.Order("trim"); yield return Hold(2); Check(s.AutoTrim, "an order from the guest is carried out by the one who has her");
        }
    }
}
