using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using Together.Town;
using Together.World;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Together.Ships
{
    /// <summary>
    /// Do the ships' smoke, spray, wake, dust, lamps and panels flash? Counted on real pictures. -tg-shipflash "folder" [only=a,c] [times=noon,dusk,night] [turnall]
    /// Thirty pictures to the second of the game's own time. Of every moment two pictures are taken from the same place, one with the effects and one without them, so that what an
    /// effect does is told from what a rope before the sky does. A picture is counted in 64 by 36 squares (each the mean of its light). A flash is a pair of opposite changes of a tenth
    /// of the brightest white or more, the darker below 0.8. WRONG: more than two such pairs within a second in an area of more than half a percent of the picture that aren't
    /// there without the effects; the same of the whole picture, or of saturated red; or a tenth in a single step where an effect lies. LOOK: the same is there without the effects too.
    /// The eye that turns goes four degrees a second, so that nothing thin passes a square faster than that. Silent; saves nothing but its pictures.
    /// </summary>
    [DefaultExecutionOrder(-9500)]
    public sealed class ShipFlashTest : MonoBehaviour
    {
        static readonly string[] Args = Environment.GetCommandLineArgs(); static string Arg(string n) { int i = Array.IndexOf(Args, n); return i >= 0 && i + 1 < Args.Length ? Args[i + 1] : null; }
        static readonly string Folder = Arg("-tg-shipflash"); public static readonly bool On = Folder != null;
        static HashSet<string> List(string key) { var a = Args.FirstOrDefault(q => q.StartsWith(key + "=")); return new HashSet<string>(a == null ? new string[0] : a.Substring(key.Length + 1).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)); }
        [RuntimeInitializeOnLoadMethod] static void Hook() { if (On) GameScene.WhenIn(() => new GameObject("Ships' flash test").AddComponent<ShipFlashTest>()); }
        static void Log(string s) => Debug.Log("[ShipFlash] " + s);

        const int W = 1024, H = 576, Mip = 4, BW = W >> Mip, BH = H >> Mip, N = BW * BH, Rate = 30, Ring = 10, FxLayer = 31;
        const float Change = 0.1f, Dark = 0.8f, RedChange = 20f, AreaLeast = 0.005f, Sweep = 4f;

        FirstPersonController _me; Camera _cam; RenderTexture _rt, _bare; readonly RenderTexture[] _even = new RenderTexture[4]; int _evenAt; readonly RenderTexture[][] _ring = new RenderTexture[2][]; readonly RenderTexture[,] _worst = new RenderTexture[2, 2]; Vector3 _mid; Ship _a, _b, _f; int _wrong, _look, _mask; string _broke;
        Func<(Vector3 at, Quaternion look)> _eye; int _shoot = -1; float _turn; Run[] _runs; readonly List<Light> _lamps = new List<Light>(), _lit = new List<Light>(); bool _lampsAreIt, _panels, _allOurs;

        // ------------------------------------------------------------------ the scenes

        sealed class View { public string name; public float secs = 8, warm = 1.5f; public Action set, start; public Action<float> each; public Func<(Vector3, Quaternion)> eye; public float before; public bool turns, passing, still, lamps, panels, fx = true; }
        static Quaternion Level(float yaw, float down) => Quaternion.Euler(down, yaw, 0);
        /// <summary>A place aboard, moving as she does; the look stays level, as a person's does.</summary>
        static (Vector3, Quaternion) Aboard(Ship s, Vector3 local, float yaw, float down) => (s.transform.TransformPoint(local), Level(s.Yaw + yaw, down));
        static (Vector3, Quaternion) Toward(Vector3 from, Vector3 to) => (from, Quaternion.LookRotation(to - from));
        float _said; void Every(float t, float each, Action what) { if (t < _said) return; _said = t + each; what(); }

        List<View> Views()
        {
            var l = new List<View>(); float deck = 5.5f + 1.65f; 
            // a, b: a whole side by the crew, at a ship 110 m off; the ports stand open and the order is given a little before the pictures begin
            void Side() { Place(_a, _mid, 0); Place(_b, _mid + new Vector3(110, 0, 0), 0); Away(_f); Flags(); _a.GunOrder("hold fire"); _a.state.crew = 14; foreach (var g in _a.guns) { g.stage = 3; g.work = 0; g.kicked = false; g.shot = "round"; } _a.GunOrder("ports open"); }
            void Fire() { foreach (var g in _a.guns) if (!g.None && g.stage < 3) g.stage = 3; string s = _a.GunOrder("fire starboard"); Log("  " + s); }
            l.Add(new View { name = "a_from_30m", turns = true, warm = 3, set = Side, start = Fire, eye = () => Toward(_mid + new Vector3(32, Ship.World_Sea + 5, -21), _mid + new Vector3(5, Ship.World_Sea + 4, 1)) });
            l.Add(new View { name = "a_own_deck", turns = true, warm = 3, set = Side, start = Fire, eye = () => Aboard(_a, new Vector3(-1.5f, deck, 3), 90, 6) });
            l.Add(new View { name = "a_gun_deck", turns = true, warm = 3, set = Side, start = Fire, eye = () => Aboard(_a, new Vector3(-2.1f, 4.55f, 2.4f), 90, 4) });
            l.Add(new View
            {
                name = "b_strikes_brig", turns = true, warm = 4.5f, set = () => { Side(); _said = 0; _fell = false; }, start = null, eye = () => Toward(_mid + new Vector3(110 - 24, Ship.World_Sea + 5, -20), _mid + new Vector3(110, Ship.World_Sea + 5, 1)),
                before = 1.5f, each = t => { if (t > 0.8f && !_fell) { _fell = true; _b.state.fallen.Add(_b.plan.masts[0].id); } if (t > 1 && t < 6) Every(t, 0.7f, () => { var r = new Vector3(110 - 6 - 5 * Mathf.Repeat(t * 1.7f, 1), 0, Mathf.Lerp(-10, 12, Mathf.Repeat(t * 0.61f, 1))); ShipShot.Splash(new Vector3(_mid.x + r.x, Ship.World_Sea, _mid.z + r.z)); }); }
            });
            // c: she runs before the pictures begin, so that the wake is laid
            void Sail(bool anew) { if (anew) { Place(_a, _mid, 0); _a.NewTrailsForTest(); } Away(_b); Away(_f); _a.state.anchored = false; _a.SailForTest(8.5f); }
            float Poop() => _a.plan.Floor(0, 10.6f, -22.6f, out float y, 1.2f) ? y : 10.3f;
            l.Add(new View { name = "c_stern_rail", warm = 11, set = () => Sail(true), each = _ => _a.SailForTest(8.5f), eye = () => Aboard(_a, new Vector3(1.4f, Poop() + 3.1f, -23.2f), 180, 24) });
            View wake = null; l.Add(wake = new View { name = "c_wake_40m", set = () => { bool anew = _a.Ahead < 5 || Flat(_a.transform.position - _mid).magnitude > 1200; wake.warm = anew ? 11 : 1.5f; Sail(anew); }, each = _ => _a.SailForTest(8.5f), eye = () => { var s = _a.transform; var from = Flat(s.position) + Flat(s.right) * 44 - Flat(s.forward) * 8 + Vector3.up * (Ship.World_Sea + 6); return Toward(from, Flat(s.position) + Flat(s.forward) * 4 + Vector3.up * (Ship.World_Sea + 2)); } });
            // d: in the air on Fairy Dust, level, the trail behind her
            float Up(bool anew) { Away(_a); Away(_b); if (!anew && _f.Flying) { Dust(); return 1.5f; } Place(_f, _mid - new Vector3(0, 0, 300), 0); _f.NewTrailsForTest(); Dust(); _f.LiftForTest(30, 17); return 9; }
            void Dust() { _f.state.dust.Clear(); _f.state.dust.Add("fairy_dust"); _f.state.dust.Add("fairy_dust"); _f.state.dustLeft = 300; }
            l.Add(new View { name = "d_behind", turns = true, warm = 9, set = () => Up(true), eye = () => { var s = _f.transform; return Toward(s.position + Flat(s.right) * 9 - Flat(s.forward) * 62 + Vector3.up * 1, s.position - Flat(s.forward) * 12); } });
            View deckView = null, over = null; l.Add(deckView = new View { name = "d_from_deck", turns = true, set = () => deckView.warm = Up(false), eye = () => Aboard(_f, new Vector3(1.4f, Poop() + 3.1f, -23.2f), 180, 24) });
            Vector3 under = default; void Ahead() => under = Flat(_f.transform.position) + Flat(_f.transform.forward) * 17 * 4.2f + Vector3.up * (Ship.World_Sea + 2.5f); l.Add(over = new View { name = "d_passing_over", turns = true, passing = true, set = () => { over.warm = Up(false); Ahead(); }, start = Ahead, eye = () => (under, Level(_f.Yaw + 180, -52)) });
            // e: below, by lamplight, while she rolls under sail. (Without the effects: without the lamps.)
            void Roll() { Place(_a, _mid, 0); _a.NewTrailsForTest(); Away(_b); Away(_f); _a.state.anchored = false; _a.SailForTest(7); }
            l.Add(new View { name = "e_hold", secs = 6, lamps = true, warm = 3, set = Roll, each = _ => _a.SailForTest(7), eye = () => Aboard(_a, new Vector3(0.6f, -0.45f, -7.5f), -4, 6) });
            l.Add(new View { name = "e_cabin", secs = 6, lamps = true, warm = 3, set = Roll, each = _ => _a.SailForTest(7), eye = () => Aboard(_a, new Vector3(0.6f, deck, -17.3f), 184, 6) });
            l.Add(new View { name = "e_gun_deck", secs = 6, lamps = true, warm = 3, set = Roll, each = _ => _a.SailForTest(7), eye = () => Aboard(_a, new Vector3(0.3f, 4.6f, -14.5f), 0, 4) });
            l.Add(new View { name = "f_pool", secs = 6, warm = 1, fx = false, set = () => { Place(_a, _mid, 0); Away(_b); Away(_f); _a.state.boat = SmallCraft.AllKinds.First(); }, start = () => Log("  " + _a.Order("gate", "open")), eye = () => Aboard(_a, new Vector3(2.7f, 0.5f + 1.55f, -15.9f), 206, 20) });
            // g: the panel and the list on the screen, the wind going round, sails ordered in and out while one looks
            Vector3 stand = default; float yaw = 0; int step = 0; l.Add(new View
            {
                name = "g_panel_and_orders", secs = 7.5f, warm = 1.5f, still = true, panels = true, set = () =>
                {
                    Place(_a, _mid, 0); Away(_b); Away(_f); step = 0; int helm = _a.spots.FindIndex(q => q.helm); stand = _a.transform.TransformPoint(_a.spots[helm].at) + Vector3.up * 1.65f; yaw = _a.Yaw; UI.Look.Testing = true; ShipHud.Ensure(); if (_me.Aboard == null) _me.Board(_a, helm); if (!_me.AtHelm) _me.TakeSpot(helm);
                },
                each = t => { ShipWind.Fixed = Quaternion.Euler(0, t * 20, 0) * new Vector3(8, 0, 0); if (step == 0 && t > 0.6f) { step = 1; ShipOrders.Open(_me, _a); Panels(true); } if (step == 1 && t > 2) { step = 2; _a.SetSails(1); } if (step == 2 && t > 3.5f) { step = 3; _a.SetSails(0); } if (step == 3 && t > 5) { step = 4; _a.Order("trim"); _a.SetSails(0.5f); } if (step == 4 && t > 6.2f) { step = 5; ShipOrders.Shut(); } }, eye = () => (stand, Level(yaw, 4))
            });
            // h: a mast goes over the side, all the way down (without the effects: without that mast)
            l.Add(new View { name = "h_mast_falls", passing = true, secs = 40, warm = 2, set = () => { Side(); _fell = false; _b.MastForTest(FxLayer); }, eye = () => Toward(_mid + new Vector3(110 - 24, Ship.World_Sea + 5, -20), _mid + new Vector3(110, Ship.World_Sea + 5, 1)), each = t => { if (t > 0.8f && !_fell) { _fell = true; _b.state.fallen.Add(_b.plan.masts[0].id); } } });
            return l;
        }
        bool _fell;
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
        void Flags() { foreach (var s in new[] { _a, _b }) { s.state.blackFlag = true; s.FlagForTest(); } }
        void Away(Ship s) { if (Flat(s.transform.position - _mid).sqrMagnitude > 1500f * 1500f && !s.Flying) return; var to = _mid + new Vector3(2200, 0, 300 * (s == _a ? 0 : s == _b ? 1 : 2)); Place(s, to, 0); s.NewTrailsForTest(); }
        static void Place(Ship s, Vector3 at, float yaw) { s.state.harbor = null; s.state.anchored = true; s.state.crew = 0; s.state.boat = null; s.Mend(); s.SailForTest(0); s.PutAt(at, yaw); }
        static Vector3 OpenSea()
        {
            Vector3 best = Vector3.zero; float bs = 1e9f; for (float x = -6300; x <= 6300; x += 700) for (float z = -6300; z <= 6300; z += 700) { float d = new Vector2(x, z).magnitude; if (d >= bs || ShipHarbor.Near(new Vector3(x, 0, z), 1200) != null) continue; float least = ShipChart.Least(x, z); for (int k = 0; k < 16 && least > 10; k++) { var o = Quaternion.Euler(0, k * 22.5f, 0) * Vector3.forward * (k % 2 == 0 ? 900 : 450); least = Mathf.Min(least, ShipChart.Least(x + o.x, z + o.z)); } if (least > 10) { bs = d; best = new Vector3(x, 0, z); } } return bs > 1e8f ? new Vector3(-7000, 0, -4860) : best;
        }

        // ------------------------------------------------------------------ the whole of it

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; Merchants.Off = true; AudioListener.volume = 0; Directory.CreateDirectory(Folder); float t0 = Time.realtimeSinceStartup;
            while ((!Town.Town.Ready || Media.Radio.LocalPlayer() == null || Camera.main == null || !ShipChart.Draw()) && Time.realtimeSinceStartup - t0 < 240) yield return new WaitForSeconds(0.5f); if (!ShipChart.Ready || Media.Radio.LocalPlayer() == null) { Log("WRONG: no sea or nobody to look"); Log("done: 1 wrong"); yield break; } yield return new WaitForSeconds(3);
            var body = Whole(); while (true) { object now; try { if (!Step(body)) break; now = _now; } catch (Exception e) { _broke = e.GetType().Name + " " + e.Message + " | " + string.Join(" | ", (e.StackTrace ?? "").Split('\n').Take(4).Select(q => q.Trim())); break; } yield return now; }
            if (_broke != null) { _wrong++; Log("WRONG: it broke: " + _broke); } Time.captureDeltaTime = 0; if (_cam != null) { _cam.enabled = true; _cam.targetTexture = null; } Log($"done: {_wrong} wrong, {_look} to look at, {Time.realtimeSinceStartup - t0:0} s in all");
        }
        // (nested parts are stepped here, so whatever breaks at any depth is caught above)
        readonly Stack<IEnumerator> _stack = new Stack<IEnumerator>(); object _now;
        bool Step(IEnumerator body)
        {
            if (_stack.Count == 0) _stack.Push(body); while (_stack.Count > 0) { var top = _stack.Peek(); if (!top.MoveNext()) { _stack.Pop(); continue; } if (top.Current is IEnumerator inner && !(inner is CustomYieldInstruction)) { _stack.Push(inner); continue; } _now = top.Current; return true; } return false;
        }

        IEnumerator Whole()
        {
            if (!Counts(out string counted)) { _wrong++; Log("WRONG: the counting itself is off: " + counted + " (6, 4, 1, 0, 0; 12)"); } _me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true; _me.aiDriven = true; _me.scripted = true; var cc = _me.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false; _me.enabled = false; _cam = Camera.main; _cam.transform.SetParent(null, true); _cam.fieldOfView = 60; _mask = _cam.cullingMask;
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; _rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = Mathf.Max(1, asset != null ? asset.msaaSampleCount : 4), name = "the picture" }; _cam.targetTexture = _rt;
            RenderTexture Pic(bool mips) { var r = new RenderTexture(new RenderTextureDescriptor(W, H, mips ? GraphicsFormat.R16G16B16A16_SFloat : GraphicsFormat.R8G8B8A8_SRGB, 0, mips ? Mip + 1 : 1) { useMipMap = mips, autoGenerateMips = false }) { filterMode = FilterMode.Bilinear }; r.Create(); return r; }
            _bare = Pic(false); for (int i = 0; i < _even.Length; i++) _even[i] = Pic(true); for (int e = 0; e < 2; e++) { _ring[e] = new RenderTexture[Ring]; for (int i = 0; i < Ring; i++) _ring[e][i] = Pic(false); _worst[e, 0] = Pic(false); _worst[e, 1] = Pic(false); }
            for (int k = 0; k < 3; k++) foreach (var r in _even) { Graphics.Blit(_rt, r); r.GenerateMips(); AsyncGPUReadback.Request(r, Mip).WaitForCompletion(); }      // (every page used once before anything is measured: the first look at a fresh one gave numbers that weren't in the picture)
            gameObject.AddComponent<Last>().test = this; DayCycle.On = true; Weather.Hold = 0; Makers.TestDay = Array.IndexOf(Makers.All, Makers.Wanderer); FindFirstObjectByType<MoodController>()?.Set("auto"); ShipWind.Fixed = new Vector3(8, 0, 0); ShipSmoke.Layer = FxLayer;
            _mid = OpenSea(); var over = _mid + new Vector3(60, Ship.World_Sea + 12, -60); _eye = () => Toward(over, _mid + Vector3.up * Ship.World_Sea); yield return Wait(1);
            _a = New("galleon", _mid); _b = New("brig", _mid + new Vector3(110, 0, 0)); _f = New("galleon", _mid + new Vector3(2200, 0, 600)); if (_a == null || _b == null || _f == null) throw new Exception("no plan of the galleon or the brig in this build"); Marked(true); _a.GetComponentsInChildren(true, _lamps); _lamps.RemoveAll(q => q.name != "lamp light");
            var only = List("only"); var times = List("times"); bool turnAll = Args.Contains("turnall"); var views = Views().Where(v => only.Count == 0 || only.Contains(v.name) || only.Contains(v.name.Substring(0, 1))).ToList(); Log($"{views.Count} places, {W} x {H}, {_rt.antiAliasing} samples a dot, sea at {_mid.x:0}, {_mid.z:0}, look {Looks.Now.name}, drawn by {SystemInfo.graphicsDeviceName}"); if (views.Count == 0) throw new Exception("no such place");
            foreach (var (time, minute) in new[] { ("noon", 20f), ("dusk", 42f), ("night", 50f) })
            {
                if (times.Count > 0 && !times.Contains(time)) continue; DayCycle.TestMinute = minute; Time.captureDeltaTime = 0; yield return Wait(5);
                foreach (var v in views) yield return Watch(v, time, v.turns || !v.still && (turnAll || time == "noon"));
            }
        }
        static Ship New(string plan, Vector3 at) { var s = ShipBook.New(plan, ShipBook.Me, ShipHarbor.All[0].id); if (s == null) return null; s.harbor = null; s.anchored = true; s.x = at.x; s.z = at.z; ShipBook.Remake(s); var ship = Ship.Of(s.key); ship.PutAt(at, 0); return ship; }
        IEnumerator Wait(float secs) { float t = Time.realtimeSinceStartup + secs; int n = 0; while (Time.realtimeSinceStartup < t) { _shoot = n++ % 3 == 0 ? -2 : -1; yield return null; } }

        /// <summary>Everything of the ships that only shows for a while goes on a layer of its own, so that a picture can be taken without it.</summary>
        void Marked(bool all)
        {
            foreach (var p in FindObjectsByType<ParticleSystemRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) if (p.gameObject.layer != FxLayer && (p.GetComponentInParent<Ship>() != null || p.GetComponentInParent<WaterEyes>() != null)) p.gameObject.layer = FxLayer; if (!all) return;
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { var m = r.sharedMaterial; if (m != null && m.shader != null && (m.shader.name == "Together/ShipFoam" || m.shader.name == "Together/ShipDust")) r.gameObject.layer = FxLayer; }
        }
        void Panels(bool on)
        {
            foreach (var c in new[] { FindFirstObjectByType<ShipHud>()?.GetComponent<Canvas>(), FindFirstObjectByType<ShipOrders>()?.GetComponent<Canvas>() }) if (c != null && on) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = _cam; c.planeDistance = _cam.nearClipPlane + 0.3f; foreach (var t in c.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = FxLayer; }
            if (on) return; ShipOrders.Shut(); if (_me.Aboard != null) _me.Overboard(_mid + Vector3.up * Ship.World_Sea); var cc = _me.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false;
        }

        IEnumerator Watch(View v, string time, bool turns)
        {
            Time.captureDeltaTime = 1f / Rate; ShipWind.Fixed = new Vector3(8, 0, 0); ShipSmoke.Clear(); _said = 0; _b.MastForTest(0); v.set(); int frames = Mathf.RoundToInt(v.secs * Rate), warm = Mathf.RoundToInt(v.warm * Rate), begin = Mathf.RoundToInt(v.before * Rate); _eye = v.eye; _lampsAreIt = v.lamps; _panels = v.panels; _allOurs = !v.fx; Marked(true); float r0 = Time.realtimeSinceStartup;
            // (what is near is made ready by the clock on the wall, so some of that too)
            for (int f = 0; f < warm || Time.realtimeSinceStartup - r0 < 1f; f++) { if (f >= warm - begin && f == Mathf.Max(warm - begin, 0) && v.before > 0) Volley(); if (v.each != null && !v.panels && v.before <= 0) v.each(0); if (v.panels && f == 2) Panels(true); _shoot = f % 4 == 0 ? -2 : -1; yield return null; }
            v.start?.Invoke(); _runs = new[] { new Run(frames), turns ? new Run(frames) : null }; _lit.Clear(); if (v.lamps) _lit.AddRange(_lamps.Where(q => q.enabled)); float r1 = Time.realtimeSinceStartup; int splashes = ShipShot.Splashes; float began = Time.time; bool guns = v.name[0] == 'a' || v.name[0] == 'b';
            for (int f = 0; f < frames; f++) { float t = f / (float)Rate; v.each?.Invoke(t); if (f % 5 == 0) Marked(false); _turn = Sweep * (t - v.secs / 2); if (_broke != null) throw new Exception(_broke); _shoot = f; yield return null; }
            _shoot = -1; while (_waiting.Count > 0) Settle(_waiting.Peek()); float took = Time.realtimeSinceStartup - r1; int fired = _a.guns.Count(g => g.puffed >= began - v.before); if (v.panels) Panels(false); _panels = false; _turn = 0;
            for (int e = 0; e < 2; e++) if (_runs[e] != null) Judge(v, $"{v.name} {time} {(e == 0 ? "still" : "turning")}", e, _runs[e]); Log($"  ({frames} pictures in {took:0.0} s{(guns ? $", {fired} guns fired, {ShipShot.Splashes - splashes} splashes, {_b.state.holes.Count} holes in the brig" : "")})"); if (guns && fired < 5) { _wrong++; Log($"WRONG: {v.name} {time}: only {fired} guns fired, so little was measured"); } yield return null;
        }
        void Volley() { foreach (var g in _a.guns) if (!g.None && g.stage < 3) g.stage = 3; Log("  " + _a.GunOrder("fire starboard")); }

        // ------------------------------------------------------------------ taking the pictures

        void LateUpdate()
        {
            if (_eye == null || _cam == null) return; _cam.enabled = true; var (at, look) = _eye(); _me.transform.position = at - Vector3.up * 1.6f; _cam.transform.SetPositionAndRotation(at, look);
        }
        void Update() { if (_cam != null) _cam.enabled = true; }      // (it is off in between, so that it draws only when asked, but whoever looks for the eye must find it)

        /// <summary>After everybody else has moved: the pictures of this moment.</summary>
        [DefaultExecutionOrder(32000)] sealed class Last : MonoBehaviour { public ShipFlashTest test; void LateUpdate() { try { test.Shoot(); } catch (Exception e) { test._broke = test._broke ?? e.GetType().Name + " " + e.Message + " " + e.StackTrace?.Split('\n').FirstOrDefault(); } } }
        void Shoot()
        {
            int f = _shoot; _shoot = -1; if (_cam == null || _eye == null) return; _cam.targetTexture = _rt; if (f == -1) { _cam.enabled = _panels; return; } var (at, look) = _eye(); if (f == -2) { _cam.cullingMask = _mask | 1 << FxLayer; _cam.Render(); _cam.enabled = _panels; return; }
            if (_panels) Canvas.ForceUpdateCanvases(); for (int e = 0; e < 2; e++)
            {
                if (_runs[e] == null) continue; var way = e == 0 ? look : Quaternion.AngleAxis(_turn, Vector3.up) * look; _cam.transform.SetPositionAndRotation(at, way);
                if (!_allOurs) { if (_lampsAreIt) foreach (var l in _lit) l.enabled = false; _cam.cullingMask = _mask & ~(1 << FxLayer); _cam.Render(); if (_lampsAreIt) foreach (var l in _lit) l.enabled = true; Ask(_bare, e, f, false); }      // (else the other picture stays black, and every change counts as the effect's own)
                _cam.cullingMask = _mask | 1 << FxLayer; _cam.Render(); Ask(_ring[e][f % Ring], e, f, true);
            }
            _cam.transform.SetPositionAndRotation(at, look); _cam.cullingMask = _mask | 1 << FxLayer; _cam.enabled = _panels; while (_waiting.Count > 0 && f - _waiting.Peek().f >= Ring - 3) Settle(_waiting.Peek());
        }
        sealed class Asked { public AsyncGPUReadbackRequest q; public Run run; public int e, f; public bool with, done; } readonly Queue<Asked> _waiting = new Queue<Asked>();
        void Ask(RenderTexture to, int e, int f, bool with)
        {
            // (the squares are averaged in a picture that holds plain light, never in the one with color values: the card averages those as they are written down, which made a square of light and dark up to 0.17 too dark)
            Graphics.Blit(_rt, to); var even = _even[_evenAt++ % _even.Length]; Graphics.Blit(_rt, even); even.GenerateMips(); var a = new Asked { run = _runs[e], e = e, f = f, with = with }; _waiting.Enqueue(a); a.q = AsyncGPUReadback.Request(even, Mip, q => { a.q = q; Take(a); while (_waiting.Count > 0 && _waiting.Peek().done) _waiting.Dequeue(); });
        }
        void Settle(Asked a) { a.q.WaitForCompletion(); Take(a); while (_waiting.Count > 0 && _waiting.Peek().done) _waiting.Dequeue(); }
        static readonly float[] Light_ = Enumerable.Range(0, 256).Select(i => Mathf.GammaToLinearSpace(i / 255f)).ToArray();
        void Take(Asked a)
        {
            if (a.done) return; a.done = true; if (a.q.hasError) { a.run.unread++; return; } var raw = a.q.GetData<ushort>(); if (raw.Length < N * 4) { a.run.unread++; return; } var l = a.with ? a.run.w : a.run.o; var r = a.with ? a.run.wr : a.run.or; int at = a.f * N; float sum = 0;
            for (int b = 0; b < N; b++) { float x = Mathf.HalfToFloat(raw[b * 4]), y = Mathf.HalfToFloat(raw[b * 4 + 1]), z = Mathf.HalfToFloat(raw[b * 4 + 2]), v = 0.2126f * x + 0.7152f * y + 0.0722f * z, s = x + y + z; l[at + b] = v; sum += v; r[at + b] = Mathf.Max(0, x - y - z) * 320f * (s > 1e-4f && x / s >= 0.8f ? 1 : -1); } (a.with ? a.run.wm : a.run.om)[a.f] = sum / N;
            if (!a.with || a.f == 0) return; a.run.Jump(a.f, out float own, out int where); if (own <= a.run.keptJump) return; a.run.keptJump = own; a.run.keptAt = a.f; a.run.keptWhere = where; Graphics.Blit(_ring[a.e][(a.f - 1) % Ring], _worst[a.e, 0]); Graphics.Blit(_ring[a.e][a.f % Ring], _worst[a.e, 1]);
        }

        // ------------------------------------------------------------------ counting

        sealed class Run
        {
            public readonly int n; public readonly float[] w, o, wr, or, wm, om; public int unread, keptAt, keptWhere; public float keptJump = -1;
            public Run(int frames) { n = frames; w = new float[n * N]; o = new float[n * N]; wr = new float[n * N]; or = new float[n * N]; wm = new float[n]; om = new float[n]; }
            public bool Fx(int f, int b) => Mathf.Abs(w[f * N + b] - o[f * N + b]) >= 0.01f || f > 0 && Mathf.Abs(w[(f - 1) * N + b] - o[(f - 1) * N + b]) >= 0.01f;
            /// <summary>How much of a square's change from the last picture is the effect's own. Something of the ship that passes before it, or behind it, changes the picture without the effects as well,
            /// by as much or in the same measure: whichever of these explains the most of it is taken off.</summary>
            public float Own(int f, int b)
            {
                float w1 = w[f * N + b], w0 = w[(f - 1) * N + b], o1 = o[f * N + b], o0 = o[(f - 1) * N + b], dw = w1 - w0, d = o1 - o0; if (!Fx(f, b)) return 0; if (dw * d > 0 && Mathf.Abs(dw) <= Mathf.Abs(d)) return 0; float own = dw; if (Mathf.Abs(dw - d) < Mathf.Abs(own)) own = dw - d; if (o0 > 0.01f && o1 > 0.01f) { float m = w1 - o1 * (w0 / o0); if (Mathf.Abs(m) < Mathf.Abs(own)) own = m; } return own;
            }
            /// <summary>The effect's own changes one after another, as if nothing else moved.</summary>
            public float[] Alone() { var a = new float[n * N]; for (int f = 1; f < n; f++) for (int b = 0; b < N; b++) a[f * N + b] = a[(f - 1) * N + b] + Own(f, b); return a; }
            /// <summary>The largest single step between two pictures that is there with the effects and not without.</summary>
            public void Jump(int f, out float most, out int where)
            {
                most = 0; where = 0; for (int b = 0; b < N; b++) { float j = Mathf.Abs(Own(f, b)); if (j > most) { most = j; where = b; } }
            }
            /// <summary>Something that went by, not something that lit up: what is here now was beside it a picture ago, or what was here is beside it now.</summary>
            public bool Moved(int f, int b)
            {
                bool In(float v, int fr) { float lo = 9, hi = -9; int x = b % BW, y = b / BW; for (int j = Mathf.Max(0, y - 1); j <= Mathf.Min(BH - 1, y + 1); j++) for (int i = Mathf.Max(0, x - 1); i <= Mathf.Min(BW - 1, x + 1); i++) { if (i == x && j == y) continue; float q = w[fr * N + j * BW + i]; lo = Mathf.Min(lo, q); hi = Mathf.Max(hi, q); } return v > lo - 0.03f && v < hi + 0.03f; } return In(w[f * N + b], f - 1) && In(w[(f - 1) * N + b], f);
            }
        }
        /// <summary>At which pictures a square (step apart in the list, from b on) has gone one way and now the other by at least so much.</summary>
        static void Turns(float[] v, int b, int step, int n, float least, float dark, byte[] marks)
        {
            if (least >= RedChange) { Reds(v, b, step, n, marks); return; } float lo = v[b], hi = lo; int dir = 0; for (int f = 0; f < n; f++)
            {
                int i = f * step + b; float x = v[i]; marks[i] = 0; if (dir == 0) { if (x - lo >= least && lo < dark) { marks[i] = 1; dir = 1; hi = x; } else if (hi - x >= least && x < dark) { marks[i] = 1; dir = -1; lo = x; } else { lo = Mathf.Min(lo, x); hi = Mathf.Max(hi, x); } }
                else if (dir > 0) { if (x > hi) hi = x; else if (hi - x >= least && x < dark) { marks[i] = 1; dir = -1; lo = x; } } else { if (x < lo) lo = x; else if (x - lo >= least && lo < dark) { marks[i] = 1; dir = 1; hi = x; } }
            }
        }
        /// <summary>The same for red: how red it is (below nothing: not saturated); a change counts when it is big enough and red is saturated at one end of it.</summary>
        static void Reds(float[] v, int b, int step, int n, byte[] marks)
        {
            float lo = Mathf.Abs(v[b]), hi = lo; bool los = v[b] > 0, his = los; int dir = 0; for (int f = 0; f < n; f++)
            {
                int i = f * step + b; float x = Mathf.Abs(v[i]); bool s = v[i] > 0; marks[i] = 0; bool up = dir <= 0 && x - lo >= RedChange && (s || los), down = dir >= 0 && hi - x >= RedChange && (s || his);
                if (up) { marks[i] = 1; dir = 1; hi = x; his = s; } else if (down) { marks[i] = 1; dir = -1; lo = x; los = s; } else { if (dir >= 0 && x > hi) { hi = x; his = s; } if (dir <= 0 && x < lo) { lo = x; los = s; } }
            }
        }
        /// <summary>The changes within the second that ends at each picture.</summary>
        static byte[] Counted(float[] v, int step, int n, float least, float dark) { var m = new byte[n * step]; var c = new byte[n * step]; for (int b = 0; b < step; b++) { Turns(v, b, step, n, least, dark, m); int s = 0; for (int f = 0; f < n; f++) { s += m[f * step + b]; if (f >= Rate) s -= m[(f - Rate) * step + b]; c[f * step + b] = (byte)s; } } return c; }
        const int Many = 5;      // (more than two pairs: five changes there and back)
        static readonly int[] _fill = new int[N]; static readonly bool[] _in = new bool[N];
        static int Largest(Func<int, bool> yes, out int where)
        {
            int best = 0; where = 0; for (int b = 0; b < N; b++) _in[b] = yes(b); for (int b = 0; b < N; b++) { if (!_in[b]) continue; int n = 0, h = 0; _fill[n++] = b; _in[b] = false; while (h < n) { int q = _fill[h++], x = q % BW, y = q / BW; void Add(int i, int j) { if (i < 0 || j < 0 || i >= BW || j >= BH || !_in[j * BW + i]) return; _in[j * BW + i] = false; _fill[n++] = j * BW + i; } for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) Add(x + i, y + j); } if (n > best) { best = n; where = b; } } return best;
        }

        /// <summary>Does the counting count? Made-up squares whose number is known: three blinks a second, two, one slow fade, three too faint, three where it is always very bright.</summary>
        static bool Counts(out string said)
        {
            int n = 90; var v = new float[n * 5]; for (int f = 0; f < n; f++) { bool three = f % 10 < 5, two = f % 15 < 7; v[f * 5] = three ? 0.3f : 0.1f; v[f * 5 + 1] = two ? 0.3f : 0.1f; v[f * 5 + 2] = Mathf.Clamp01(f / 60f); v[f * 5 + 3] = three ? 0.18f : 0.1f; v[f * 5 + 4] = three ? 1f : 0.85f; }
            var c = Counted(v, 5, n, Change, Dark); var most = new int[5]; for (int i = 0; i < c.Length; i++) most[i % 5] = Mathf.Max(most[i % 5], c[i]); int wide = Largest(b => b % BW < 4 && b / BW < 3 || b == N - 1, out _); said = string.Join(", ", most) + "; " + wide; return most[0] == 6 && most[1] == 4 && most[2] == 1 && most[3] == 0 && most[4] == 0 && wide == 12;
        }

        void Judge(View v, string name, int e, Run r)
        {
            string file = Path.Combine(Folder, name.Replace(' ', '_')); bool fromTop = false; _odd = 0; if (r.keptAt > 0) { fromTop = Save(_worst[e, 1], file + "_worst.jpg", r, r.keptAt); Save(_worst[e, 0], file + "_before.jpg", r, r.keptAt - 1); }
            string At(int b) { int y = b / BW; if (!fromTop) y = BH - 1 - y; return $"{(b % BW + 0.5f) * 100 / BW:0}% across, {(y + 0.5f) * 100 / BH:0}% down"; } int need = Mathf.FloorToInt(N * AreaLeast) + 1; var wrong = new List<string>(); var look = new List<string>(); bool passing = v.passing || e == 1;
            if (_odd > 0.02f) wrong.Add($"what was read isn't what the picture shows (off by {_odd:0.000})"); if (r.unread > 0) wrong.Add($"{r.unread} pictures couldn't be read");
            var alone = r.Alone(); var ac = Counted(alone, N, r.n, Change, 1e9f); int am = 0, amb = 0, aw = 0, awb = 0, awf = 0; for (int i = 0; i < ac.Length; i++) if (ac[i] > am) { am = ac[i]; amb = i % N; } if (am >= Many) for (int f = 0; f < r.n; f++) { int q = f * N, a = Largest(b => ac[q + b] >= Many, out int wa); if (a > aw) { aw = a; awb = wa; awf = f; } } if (aw >= need) wrong.Add($"the effect by itself: more than 2 pairs a second in {aw * 100f / N:0.0}% of the picture, at {awf / (float)Rate:0.0} s, {At(awb)}");
            // ---- there and back within a second
            string Pairs(float[] w, float[] o, float least, float dark, string what)
            {
                var cw = Counted(w, N, r.n, least, dark); var co = Counted(o, N, r.n, least, dark); int most = 0, mb = 0, mf = 0; for (int i = 0; i < cw.Length; i++) if (cw[i] > most) { most = cw[i]; mb = i % N; mf = i / N; }
                int own = 0, ob = 0, of = 0, any = 0, ab = 0, af = 0; if (most >= Many) for (int f = 0; f < r.n; f++) { int q = f * N; int a = Largest(b => cw[q + b] >= Many, out int wa); if (a > any) { any = a; ab = wa; af = f; } a = Largest(b => cw[q + b] >= Many && co[q + b] < Many, out wa); if (a > own) { own = a; ob = wa; of = f; } }
                if (own >= need && (aw >= need || what == "red")) wrong.Add($"{what}: more than 2 pairs a second in {own * 100f / N:0.0}% of the picture, at {of / (float)Rate:0.0} s, {At(ob)}"); else if (any >= need) look.Add($"{what}: more than 2 pairs a second in {any * 100f / N:0.0}% of the picture, at {af / (float)Rate:0.0} s, {At(ab)}, but it is there without the effects too");
                return $"{most / 2f:0.0} pairs a second{(most > 1 ? $" ({At(mb)}, at {mf / (float)Rate:0.0} s)" : "")}{(any > 0 ? $", more than 2 in {any * 100f / N:0.00}% at most" : "")}";
            }
            string light = Pairs(r.w, r.o, Change, Dark, "light"), red = Pairs(r.wr, r.or, RedChange, 1e9f, "red");
            // ---- the whole picture
            var wc = Counted(r.wm, 1, r.n, Change, Dark); var oc = Counted(r.om, 1, r.n, Change, Dark); int wp = wc.Max(q => q); float wj = 0, oj = 0; int wf = 0; for (int f = 1; f < r.n; f++) { float j = Mathf.Abs(r.wm[f] - r.wm[f - 1]); if (j > wj) { wj = j; wf = f; oj = Mathf.Abs(r.om[f] - r.om[f - 1]); } }
            if (wp >= Many) (oc.Max(q => q) >= Many ? look : wrong).Add($"the whole picture: {wp / 2f:0.0} pairs a second"); if (wj >= Change) (oj >= wj - 0.02f ? look : wrong).Add($"the whole picture: {wj:0.00} in one step at {wf / (float)Rate:0.0} s");
            // ---- a single step
            float jump = 0, any_ = 0; int anb = 0, anf = 0, jb = 0, jf = 0, by = 0, cover = 0; for (int f = 0; f < r.n; f++)
            {
                int c = 0, q = f * N; for (int b = 0; b < N; b++) { if (Mathf.Abs(r.w[q + b] - r.o[q + b]) >= 0.01f) c++; if (f == 0) continue; float j = Mathf.Abs(r.w[q + b] - r.w[q - N + b]); if (j > any_) { any_ = j; anb = b; anf = f; } if (j < 0.02f) continue; j = Mathf.Abs(r.Own(f, b)); if (j >= Change && passing && r.Moved(f, b)) { by++; continue; } if (j > jump) { jump = j; jb = b; jf = f; } } cover = Mathf.Max(cover, c);
            }
            if (jump >= Change) wrong.Add($"{jump:0.00} in one step at {jf / (float)Rate:0.0} s, {At(jb)}"); if (by > 0) look.Add($"{by} squares changed by a tenth or more in one step because an edge passed over them"); if (any_ >= Change && jump < Change && by == 0) look.Add($"{any_:0.00} in one step, but it is there without the effects too");
            if (v.lamps && _lit.Count == 0) look.Add("no lamp gives any light here"); else if (v.fx && cover == 0) (name.Contains(" night") ? look : wrong).Add("the effect isn't in the picture at all, so nothing was measured"); if (wrong.Count > 0) _wrong++; else if (look.Count > 0) _look++;
            Log($"{(wrong.Count > 0 ? "WRONG" : look.Count > 0 ? "LOOK" : "ok")}: {name}: worst square {light}; largest step {jump:0.000} the effect's own{(jump > 0 ? $" ({At(jb)}, at {jf / (float)Rate:0.0} s)" : "")}, {any_:0.000} of anything ({At(anb)}, at {anf / (float)Rate:0.0} s); the effect by itself {am / 2f:0.0} pairs{(am > 1 ? $" ({At(amb)})" : "")}; whole picture {wp / 2f:0.0} pairs, {wj:0.000} a step; red {red}; the effect covers {cover * 100f / N:0}% at most; read and picture differ by {_odd:0.000}{string.Concat(wrong.Select(q => " | WRONG: " + q))}{string.Concat(look.Select(q => " | look: " + q))}");
        }
        static float _odd;
        /// <summary>One picture as a jpg. True: the first row of what was read is the top of the picture (compared with the picture itself).</summary>
        static bool Save(RenderTexture from, string to, Run r, int f)
        {
            var t = new Texture2D(W, H, TextureFormat.RGB24, false); var was = RenderTexture.active; RenderTexture.active = from; t.ReadPixels(new Rect(0, 0, W, H), 0, 0, false); RenderTexture.active = was; File.WriteAllBytes(to, t.EncodeToJPG(90)); int k = 1 << Mip; var raw = t.GetRawTextureData(); var mean = new float[N]; for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { int i = (y * W + x) * 3; mean[y / k * BW + x / k] += (0.2126f * Light_[raw[i]] + 0.7152f * Light_[raw[i + 1]] + 0.0722f * Light_[raw[i + 2]]) / (k * k); } float up = 0, down = 0, upm = 0, downm = 0;
            for (int y = 0; y < BH; y++) for (int x = 0; x < BW; x++) { float v = mean[y * BW + x], u = Mathf.Abs(v - r.w[f * N + y * BW + x]), q = Mathf.Abs(v - r.w[f * N + (BH - 1 - y) * BW + x]); up += u; down += q; upm = Mathf.Max(upm, u); downm = Mathf.Max(downm, q); } Destroy(t); _odd = Mathf.Max(_odd, down < up ? downm : upm); return down < up;
        }
    }

    public partial class Ship
    {
        /// <summary>For the test with pictures: all sail and this speed at once (0: furled and still).</summary>
        internal void SailForTest(float v) { foreach (var r in rigs) r.set = r.want = v > 0 ? 1 : 0; if (v > 0) { if (state.anchored) state.anchored = false; Air.vF = v; } else Air.vF = 0; }
        /// <summary>For the test with pictures: her first mast, with all that hangs on it, on this layer (0: back where it was).</summary>
        internal void MastForTest(int layer)
        {
            foreach (var (t, was) in _mastWas) if (t != null) t.gameObject.layer = was; _mastWas.Clear(); if (layer == 0) return; var m = Node(plan.masts[0].node); if (m == null) return; foreach (var t in m.GetComponentsInChildren<Transform>(true)) { _mastWas.Add((t, t.gameObject.layer)); t.gameObject.layer = layer; }
        }
        readonly List<(Transform, int)> _mastWas = new List<(Transform, int)>();
        /// <summary>For the test with pictures: up in the air, level, at once.</summary>
        internal void LiftForTest(float high, float v) { state.anchored = false; SailForTest(v); Air.vF = v; Lifted(); High = high; _climb = 0; }
        /// <summary>For the test with pictures: no wake and no dust from where she was before she was set down here.</summary>
        internal void NewTrailsForTest() { if (_wake == null || _trail == null) return; _wake.Gone(); _trail.Gone(); _wake = new ShipWake(key, transform.parent, plan.length, plan.beam); _trail = new ShipDust(this); }
    }
}
