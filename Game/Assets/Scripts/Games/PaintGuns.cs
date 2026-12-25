using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Games
{
    /// <summary>What a paint or confetti gun does.</summary>
    public class GunSpec
    {
        public string id, name;
        public int shots;                 // a full load
        public bool confetti, auto, grenade;
        public float rate;                // shots a second at most
        public int pellets = 1;           // paintballs per shot (the shotgun's spray)
        public float speed, spread;       // metres a second; degrees either way
        public float splat = 0.1f;        // how big the splash is (metres across)
        public int flakes;                // confetti per shot
        public bool twoHanded;
        public float gripUp = 0.3f, gripBack = 0.35f, muzzleUp = 0.8f;      // where it is held and where it fires from, as parts of its box
        public float foreUp = -1, foreBack = -1;      // where the other hand goes on a two-handed gun (parts of its box; -1: in front of the grip)
        public float drop = 1f;           // how much of gravity its paint feels (a sniper rifle's flies flatter)
        public float life = 4f;           // seconds its paint flies before it is gone
        public float reach = 60f;         // how far off the gun can be pointed at something (metres)
        public float reload = 1.6f;       // seconds to load it again from the pouch
        public float aimZoom = 1.25f;     // aiming without a scope: the view this many times nearer
        public float[] scope;             // a scope's settings, how many times nearer, least first (null: no scope)
        public float aimSpread = 0.5f;    // aimed: this part of its spread
        public float kick = 0.5f;         // degrees the view jumps at a shot
        public int pods = 4;              // spare loads carried into a paint fight
        public bool Scoped => scope != null && scope.Length > 0;

        public static readonly Dictionary<string, GunSpec> All = new Dictionary<string, GunSpec>();
        static GunSpec()
        {
            // the grip, front hand and muzzle of each are measured off its model (the "marks" in Art/catalogue/final/games/<id>.json)
            void Add(GunSpec g) => All[g.id] = g;
            Add(new GunSpec { id = "paint_pistol", name = "paintball pistol", shots = 12, rate = 4f, speed = 55, spread = 1.0f, splat = 0.11f, reach = 120, reload = 1.2f, kick = 0.7f, pods = 5 });
            Add(new GunSpec { id = "paint_revolver", name = "paint revolver", shots = 6, rate = 1.5f, speed = 65, spread = 0.6f, splat = 0.18f, reach = 150, reload = 2.2f, kick = 1.5f, pods = 5, gripUp = 0.35f, gripBack = 0.13f, muzzleUp = 0.74f });
            Add(new GunSpec { id = "paint_rifle", name = "paint rifle", shots = 20, rate = 2.5f, speed = 120, spread = 0.5f, splat = 0.11f, drop = 0.6f, life = 5f, reach = 500, scope = new[] { 2.5f, 5f }, aimSpread = 0.08f, reload = 1.8f, kick = 0.9f, twoHanded = true, gripUp = 0.34f, gripBack = 0.39f, foreUp = 0.54f, foreBack = 0.74f, muzzleUp = 0.62f });
            // (the sniper rifle: a long way, flat and slow to load; from the hip it is a poor gun)
            Add(new GunSpec { id = "paint_sniper", name = "paint sniper rifle", shots = 5, rate = 0.8f, speed = 260, spread = 1.6f, splat = 0.17f, drop = 0.3f, life = 6f, reach = 1500, scope = new[] { 4f, 8f, 16f }, aimSpread = 0.008f, reload = 2.6f, kick = 2.2f, pods = 4, twoHanded = true, gripUp = 0.285f, gripBack = 0.305f, foreUp = 0.467f, foreBack = 0.588f, muzzleUp = 0.569f });
            Add(new GunSpec { id = "paint_smg", name = "paint SMG", shots = 50, auto = true, rate = 11f, speed = 60, spread = 2.8f, splat = 0.075f, reach = 120, aimZoom = 1.35f, aimSpread = 0.55f, reload = 2.0f, kick = 0.3f, twoHanded = true, gripUp = 0.24f, gripBack = 0.42f, foreUp = 0.27f, foreBack = 0.79f, muzzleUp = 0.5f });
            Add(new GunSpec { id = "paint_shotgun", name = "paint shotgun", shots = 8, rate = 1.1f, pellets = 6, speed = 45, spread = 6.5f, splat = 0.07f, aimSpread = 0.75f, reload = 2.4f, kick = 2.4f, twoHanded = true, gripUp = 0.34f, gripBack = 0.27f, foreUp = 0.62f, foreBack = 0.66f, muzzleUp = 0.85f });
            Add(new GunSpec { id = "paint_hose", name = "paint hose", shots = 200, auto = true, rate = 20f, speed = 13, spread = 2.2f, splat = 0.06f, reload = 3f, kick = 0f, pods = 2, aimZoom = 1.1f, twoHanded = true, gripUp = 0.21f, gripBack = 0.29f, foreUp = 0.51f, foreBack = 0.74f, muzzleUp = 0.51f });
            Add(new GunSpec { id = "paint_grenades", name = "paint grenades", shots = 3, rate = 0.8f, grenade = true, speed = 11, spread = 0, splat = 0.2f, reload = 1.5f, kick = 0f, pods = 2, gripUp = 0.9f, gripBack = 0.54f, muzzleUp = 0.59f });
            Add(new GunSpec { id = "party_popper", name = "party popper pistol", shots = 10, confetti = true, rate = 2f, speed = 7, spread = 22, flakes = 45, reload = 1.2f, kick = 0.3f, gripUp = 0.31f, gripBack = 0.2f, muzzleUp = 0.68f });
            Add(new GunSpec { id = "confetti_blaster", name = "confetti blaster", shots = 60, confetti = true, auto = true, rate = 7f, speed = 11, spread = 12, flakes = 16, reload = 2f, kick = 0.1f, twoHanded = true, gripUp = 0.16f, gripBack = 0.11f, foreUp = 0.9f, foreBack = 0.46f, muzzleUp = 0.52f });
            Add(new GunSpec { id = "confetti_cannon", name = "confetti cannon", shots = 3, confetti = true, rate = 0.6f, speed = 13, spread = 30, flakes = 260, reload = 2.5f, kick = 1.2f, twoHanded = true, gripUp = 0.18f, gripBack = 0.25f, foreUp = 0.24f, foreBack = 0.65f, muzzleUp = 0.69f });
        }

        /// <summary>"paint_pistol@mint" → "paint_pistol".</summary>
        public static string BaseId(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            int at = id.IndexOfAny(new[] { '@', '#' });
            return at < 0 ? id : id.Substring(0, at);
        }

        public static GunSpec For(string catalogueId) => All.TryGetValue(BaseId(catalogueId), out var g) ? g : null;
    }

    /// <summary>
    /// Paint and confetti guns. The shooter's game sends each shot (where from, which way, the colour, a seed); every
    /// game flies the same paintballs and confetti from it, so the splashes land in the same places for everyone without
    /// sending them. Only the shooter's game decides who was hit, and tells everyone (paint on a person stays until they
    /// have a bath or a shower). Nobody is ever stopped, slowed or knocked about: it's only paint.
    /// The wheel changes my paint colour. Aim (hold) brings the gun up: steadier, and a scope comes to the eye (Aim.cs).
    /// A gun that is empty is loaded again from the pouch of paint I carry (Reload, or by itself when I shoot it
    /// empty); at home the pouch never runs out, in a paint fight it holds a few loads and is filled at paint crates.
    /// Hanging a gun on the gun rack fills it too.
    /// </summary>
    public static class PaintGuns
    {
        public static readonly Color[] Colours =
        {
            Hex("FF6FAE"), Hex("E8424F"), Hex("FF9A3C"), Hex("FFD84A"), Hex("9BE15D"), Hex("3FBF7F"),
            Hex("2EC4B6"), Hex("4CB7F5"), Hex("4A6CF7"), Hex("9B6CF2"), Hex("F4F4F4"), Hex("2A2A30"),
        };
        public static readonly string[] ColourNames = { "pink", "red", "orange", "yellow", "lime", "green", "teal", "sky blue", "blue", "purple", "white", "black" };
        public static readonly Color[] ConfettiColours = { Hex("FF6FAE"), Hex("FFD84A"), Hex("4CB7F5"), Hex("9BE15D"), Hex("9B6CF2"), Hex("FF9A3C"), Hex("F4F4F4"), Hex("2EC4B6") };

        public static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }

        /// <summary>Shots left in each gun (by its key); a gun not in here is full.</summary>
        public static readonly Dictionary<string, int> Ammo = new Dictionary<string, int>();
        static int _colour = -1;
        static float _nextShot;
        static bool _wasDown;

        /// <summary>No shooting just now (a paint fight: counting down, tagged out, hiding as a prop).</summary>
        public static bool Locked;
        /// <summary>A paint fight gives me my color (-1: my own choice).</summary>
        public static int ForcedColour = -1;
        /// <summary>The pouch can run out (a paint fight); otherwise there is always another load in it.</summary>
        public static bool Limited;
        /// <summary>Spare loads left in my pouch for each kind of gun, while Limited (a kind not in here has what it starts with).</summary>
        public static readonly Dictionary<string, int> Pouch = new Dictionary<string, int>();
        public static int Pods(GunSpec g) => g == null ? 0 : !Limited ? 99 : Pouch.TryGetValue(g.id, out var n) ? n : g.pods;
        /// <summary>Every shot of mine as it is fired (the gun, where from, which way): a paint fight counts them.</summary>
        public static event System.Action<GunSpec, Vector3, Vector3> Fired;

        static string _reloadKey;
        static float _reloadAt, _reloadFor;
        /// <summary>Loading the gun in my hand right now.</summary>
        public static bool Reloading => _reloadKey != null;
        /// <summary>How far through loading it: 0 just begun, 1 done (0 when not loading).</summary>
        public static float ReloadPart => Reloading ? Mathf.Clamp01(1f - (_reloadAt - Time.time) / Mathf.Max(0.05f, _reloadFor)) : 0f;

        /// <summary>Begins loading the gun in my hand from the pouch.</summary>
        public static bool StartReload(Tool t, bool say = true)
        {
            if (t == null || t.gun == null || Reloading) return false;
            var g = t.gun;
            if (Left(t) >= g.shots) { if (say) GamesHub.Hint("It's full", 1.2f); return false; }
            if (Pods(g) <= 0) { GamesHub.Hint(g.confetti ? "No confetti left in your pouch" : "No paint left in your pouch: find a paint crate", 2.5f); return false; }
            _reloadKey = t.placed.key; _reloadFor = g.reload; _reloadAt = Time.time + g.reload;
            Sounds.Play("click", t.MuzzleWorld, 0.5f, 0.8f);
            return true;
        }

        static void ReloadTick(Tool t)
        {
            if (!Reloading) return;
            if (t == null || t.placed == null || t.placed.key != _reloadKey) { _reloadKey = null; return; }      // (put down half way: nothing was loaded)
            if (Time.time < _reloadAt) return;
            _reloadKey = null;
            if (Limited) Pouch[t.gun.id] = Mathf.Max(0, Pods(t.gun) - 1);
            Refill(t.placed.key, true, false);
            Sounds.Play("tock", t.MuzzleWorld, 0.6f, 0.9f);
            _nextShot = Mathf.Max(_nextShot, Time.time + 0.1f);
        }

        /// <summary>A paint crate, a pod picked up: this many more loads for every gun (and the gun in my hand is filled).</summary>
        public static void Restock(int loads, bool fillHeld = true)
        {
            foreach (var g in GunSpec.All.Values) Pouch[g.id] = Mathf.Min(Pods(g) + loads, g.pods + 4);
            var t = Holder.Current;
            if (fillHeld && t != null && t.gun != null && Left(t) < t.gun.shots) Refill(t.placed.key, true, false);
        }

        public static int MyColour
        {
            get { if (ForcedColour >= 0) return Mathf.Clamp(ForcedColour, 0, Colours.Length - 1); if (_colour < 0) _colour = Mathf.Clamp(PlayerPrefs.GetInt("tg.paintcolour", 0), 0, Colours.Length - 1); return _colour; }
            set { _colour = ((value % Colours.Length) + Colours.Length) % Colours.Length; if (!NetGame.Headless) PlayerPrefs.SetInt("tg.paintcolour", _colour); }
        }

        public static int Left(Tool t) => t == null || t.gun == null ? 0 : Ammo.TryGetValue(t.placed.key, out var n) ? n : t.gun.shots;

        public static void Took(Tool t) => _nextShot = Time.time + 0.25f;      // (the E press isn't a shot)

        /// <summary>Where the middle of my view lands (what the gun points at).</summary>
        public static Vector3 AimPoint(FirstPersonController me) => AimPoint(me, out _);

        /// <summary>The same; hit: there is something there (not the open sky as far as the gun reaches).</summary>
        public static Vector3 AimPoint(FirstPersonController me, out bool hit)
        {
            var cam = me.head;
            var from = cam.position;
            var dir = cam.forward;
            float far = Holder.Current != null && Holder.Current.gun != null ? Holder.Current.gun.reach : 60f;
            float best = far;
            hit = false;
            foreach (var h in Physics.RaycastAll(from, dir, far, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(me.transform) || h.distance < 0.5f) continue;      // (not my own body, nor what's right at the lens behind my head)
                if (Holder.Current != null && h.collider.transform.IsChildOf(Holder.Current.transform)) continue;
                if (h.distance < best) { best = h.distance; hit = true; }
            }
            // somebody out in the open is something to point at too (people have no colliders of their own in my game)
            foreach (var (id, t) in Players())
            {
                if (t == null || t == me.transform) continue;
                var mid = t.position + Vector3.up * 0.95f;
                float along = Vector3.Dot(mid - from, dir);
                if (along < 0.5f || along > best) continue;
                if ((mid - (from + dir * along)).sqrMagnitude < 0.45f * 0.45f) { best = along; hit = true; }
            }
            return from + dir * best;
        }

        /// <summary>Every frame, for the local player: the shoot button and the wheel, with a gun in hand.</summary>
        static float _crateLook, _crateNext;
        /// <summary>A paint crate somebody has put down (in a house, in the yard): standing at it fills the gun in my hand,
        /// and in a paint fight my pouch too. Each time again after twenty seconds.</summary>
        static void CrateNear(FirstPersonController me, Tool t)
        {
            if (Time.time < _crateLook) return;
            _crateLook = Time.time + 0.5f;
            if (Time.time < _crateNext || t.gun.confetti) return;
            if (Left(t) >= t.gun.shots && (!Limited || Pods(t.gun) >= t.gun.pods)) return;
            var at = me.transform.position;
            foreach (var pl in Placed.All.Values)
            {
                if (pl == null || pl.catalogueId != "paint_crate" || !pl.gameObject.activeInHierarchy) continue;
                var d = pl.transform.position - at;
                if (d.x * d.x + d.z * d.z > 1.6f * 1.6f || Mathf.Abs(d.y) > 2f) continue;
                _crateNext = Time.time + 20f;
                Restock(2);
                Sounds.Play("pour", pl.transform.position + Vector3.up * 0.4f, 0.6f);
                GamesHub.Hint(Limited ? "Paint from the crate: your gun is full and your pouch has more" : "Paint from the crate: your gun is full", 2.5f);
                return;
            }
        }

        public static void Tick()
        {
            var t = Holder.Current;
            var me = Hands.Instance != null ? Hands.Instance.GetComponent<FirstPersonController>() : null;
            if (t == null || t.gun == null) { _wasDown = false; _reloadKey = null; if (me != null && !me.aiDriven) Aim.Tick(me, null, false); return; }
            if (me == null || me.aiDriven) return;
            CrateNear(me, t);
            bool free = Cursor.lockState == CursorLockMode.Locked && !me.inputCaptured && !FirstPersonController.PointerMode && !Build.BuildMode.Active;
            if (!free) { _wasDown = false; Aim.Tick(me, t, false); ReloadTick(t); return; }
            Aim.Tick(me, t, Controls.Held("aim") && !Reloading && !t.gun.grenade);
            if (Controls.Down("paint_colour"))
            {
                float wheel = Mouse();
                if (Aim.ScopeUp) Aim.Step(wheel < 0 ? -1 : 1);      // (through a scope the wheel is the scope's)
                else if (!t.gun.confetti && ForcedColour < 0)
                {
                    MyColour += wheel < 0 ? -1 : 1;
                    GamesHub.Hint($"Paint: {ColourNames[MyColour]}", 1.5f);
                }
            }
            if (!t.gun.confetti) t.ShowLoad(MyColour);
            if (Controls.Down("reload")) StartReload(t);
            ReloadTick(t);
            bool down = Controls.Held("fire");
            bool pressed = down && !_wasDown;
            _wasDown = down;
            if ((t.gun.auto ? down : pressed) && Time.time >= _nextShot && !Reloading && !Locked) Fire(me);
        }

        static float Mouse() => UnityEngine.InputSystem.Mouse.current != null ? UnityEngine.InputSystem.Mouse.current.scroll.ReadValue().y : 1f;

        /// <summary>Pulls the trigger of the gun in my hand (the AI calls this too, aimed at a point).</summary>
        public static bool Fire(FirstPersonController me, Vector3? aimAt = null)
        {
            var t = Holder.Current;
            if (t == null || t.gun == null || Locked) return false;
            var g = t.gun;
            _nextShot = Time.time + 1f / g.rate;
            int left = Left(t);
            if (left <= 0)
            {
                Sounds.Play("click", t.MuzzleWorld, 0.5f);
                if (me != null && me.aiDriven)
                {
                    // a companion loads it again herself (it takes her as long as it takes anyone)
                    if (Pods(g) <= 0) return false;
                    if (Limited) Pouch[g.id] = Pods(g) - 1;
                    Refill(t.placed.key, true, false);
                    _nextShot = Time.time + g.reload;
                    return false;
                }
                if (!StartReload(t, false) && !Reloading) GamesHub.Hint(g.confetti ? "Out of confetti" : "Out of paint: find a paint crate, or hang it on a gun rack", 2.5f);
                return false;
            }
            left--;
            Ammo[t.placed.key] = left;
            var from = t.MuzzleWorld;
            bool aimed = aimAt == null && Aim.Part > 0.9f;
            if (aimed && me.head != null)
            {
                // aimed, the paint leaves along the line of sight: what the scope's middle is on is what it flies at
                // (unless something is right in front of my face: then from the muzzle as ever, not from the far side of it)
                var ahead = me.head.position + me.head.forward * 0.6f - me.head.up * 0.06f;
                if (!Physics.Linecast(me.head.position, ahead, out var close, ~0, QueryTriggerInteraction.Ignore) || close.collider.transform.IsChildOf(me.transform) || close.collider.transform.IsChildOf(t.transform)) from = ahead;
            }
            var target = aimAt ?? AimPoint(me);
            var dir = (target - from).normalized;
            if (g.grenade) dir = (dir + Vector3.up * 0.35f).normalized;      // lobbed
            int seed = Random.Range(1, int.MaxValue);
            var net = NetGame.Instance;
            byte by = (byte)(net != null && net.InRoom ? net.MyId : 0);
            int colour = g.confetti ? -1 : MyColour;
            float wide = aimAt != null ? Mathf.Min(1f, g.aimSpread * 3f) : Mathf.Lerp(1f, g.aimSpread, Aim.Part) * (me.GroundSpeed > 2.5f && !g.confetti ? 1.6f : 1f);
            Shoot(by, g, from, dir, colour, seed, true, wide);
            if (net != null && net.InRoom)
            {
                var h = new JObject
                {
                    ["k"] = t.placed.key, ["g"] = g.id, ["c"] = colour, ["s"] = seed, ["n"] = left, ["w"] = wide,
                    ["o"] = new JArray(from.x, from.y, from.z), ["d"] = new JArray(dir.x, dir.y, dir.z),
                };
                net.SendEnvelope(NetGame.Everyone, "shot", h.ToString(Newtonsoft.Json.Formatting.None));
            }
            if (aimAt == null) Aim.Kick(g.kick * (Aim.Part > 0.5f ? 0.7f : 1f));
            Fired?.Invoke(g, from, dir);
            return true;
        }

        public static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        /// <summary>Someone else's shot arrived.</summary>
        public static void OnShot(byte from, JObject h)
        {
            var g = GunSpec.For((string)h["g"]);
            if (g == null) return;
            var o = (JArray)h["o"]; var d = (JArray)h["d"];
            var origin = new Vector3((float)o[0], (float)o[1], (float)o[2]);
            var dir = new Vector3((float)d[0], (float)d[1], (float)d[2]).normalized;
            if (!Finite(origin) || !Finite(dir)) return;
            string key = (string)h["k"];
            if (!string.IsNullOrEmpty(key)) Ammo[key] = Mathf.Clamp((int?)h["n"] ?? g.shots, 0, g.shots);
            Shoot(from, g, origin, dir, Mathf.Clamp((int?)h["c"] ?? 0, -1, Colours.Length - 1), (int?)h["s"] ?? 1, false, Mathf.Clamp((float?)h["w"] ?? 1f, 0f, 2f));
        }

        static bool Finite(Vector3 v) => !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z)) && v.sqrMagnitude < 1e8f;

        /// <summary>Fills a gun (hung back on the rack). Tells everyone.</summary>
        public static void Refill(string key, bool share, bool say = true)
        {
            Ammo.Remove(key);
            if (share)
            {
                var net = NetGame.Instance;
                if (net != null && net.InRoom) net.SendEnvelope(NetGame.Everyone, "refill", new JObject { ["k"] = key }.ToString(Newtonsoft.Json.Formatting.None));
                if (say) GamesHub.Hint("Filled up", 1.5f);
            }
            GamesHub.SaveSoon();
        }

        // ------------------------------------------------------------------ flying paint

        class Ball { public Vector3 pos, vel, from; public float life, drop = 1f, size; public int colour; public float splat; public byte by; public bool mine; public bool grenade; public int seed; public Transform view; public GunSpec gun; }
        static readonly List<Ball> _balls = new List<Ball>();
        static readonly Stack<Transform> _spare = new Stack<Transform>();
        static Mesh _ballMesh;

        static void Shoot(byte by, GunSpec g, Vector3 from, Vector3 dir, int colour, int seed, bool mine, float wide = 1f)
        {
            var rng = new System.Random(seed);
            // (a long gun's shot is deeper and carries further)
            Sounds.Play(g.confetti ? (g.flakes > 100 ? "boom" : "pop") : g.grenade ? "toss" : g.id == "paint_hose" ? "squirt" : "shot", from, g.speed > 200 ? 1f : 0.7f,
                        g.speed > 200 ? 0.55f : g.speed > 100 ? 0.8f : 1f, g.speed > 200 ? 160f : g.speed > 100 ? 80f : 30f);
            if (g.confetti)
            {
                Confetti.Burst(from, dir, g.spread, g.speed, g.flakes, rng);
                return;
            }
            for (int i = 0; i < g.pellets; i++)
            {
                var d = Spread(dir, g.spread * wide, rng);
                var b = new Ball { pos = from, from = from, vel = d * g.speed, colour = colour, splat = g.splat, by = by, mine = mine, grenade = g.grenade, seed = rng.Next(), drop = g.drop, gun = g };
                b.life = g.grenade ? 1.8f : g.life;
                b.size = g.grenade ? 0.075f : g.id == "paint_hose" ? 0.022f : 0.017f;
                b.view = View(colour, b.size);
                if (b.view != null) b.view.position = from;      // (a companion's game draws nothing)
                _balls.Add(b);
            }
        }

        static Vector3 Spread(Vector3 dir, float degrees, System.Random rng)
        {
            if (degrees <= 0) return dir;
            float a = (float)rng.NextDouble() * Mathf.PI * 2, r = Mathf.Sqrt((float)rng.NextDouble()) * degrees;
            var side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.95f ? Vector3.right : Vector3.up).normalized;
            var up = Vector3.Cross(side, dir);
            return Quaternion.AngleAxis(r, side * Mathf.Cos(a) + up * Mathf.Sin(a)) * dir;
        }

        static Transform View(int colour, float size)
        {
            if (NetGame.Headless) return null;
            Transform v = _spare.Count > 0 ? _spare.Pop() : null;
            if (v == null)
            {
                if (_ballMesh == null)
                {
                    var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    _ballMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                    Object.Destroy(tmp);
                }
                var go = new GameObject("Paintball");
                go.AddComponent<MeshFilter>().sharedMesh = _ballMesh;
                go.AddComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                v = go.transform;
            }
            v.gameObject.SetActive(true);
            v.localScale = Vector3.one * size;
            v.GetComponent<MeshRenderer>().sharedMaterial = Mess.PaintMaterial(colour);
            return v;
        }

        /// <summary>Every frame: paintballs fly (falling a little), and splash on whatever or whoever they reach.</summary>
        public static void Fly(float dt)
        {
            var net = NetGame.Instance;
            for (int i = _balls.Count - 1; i >= 0; i--)
            {
                var b = _balls[i];
                b.life -= dt;
                var pull = Physics.gravity * b.drop;
                var next = b.pos + b.vel * dt + pull * (0.5f * dt * dt);
                b.vel += pull * dt;
                bool done = false;
                var seg = next - b.pos;
                float len = seg.magnitude;
                // people first (only the shooter's game decides who is hit; everyone else's paintball just stops there)
                if (len > 0 && !b.grenade && PlayerHit(b.by, b.pos, next, out byte who, out var at))
                {
                    if (b.mine) { LastHit = (b.gun, Vector3.Distance(b.from, at)); Mess.PaintPlayer(who, at, -seg.normalized, b.splat * 1.1f, b.colour, b.seed, b.by, true); }
                    Sounds.Play("splat", at, 0.6f);
                    done = true;
                }
                else if (len > 0 && Physics.Raycast(b.pos, seg / len, out var hit, len, ~0, QueryTriggerInteraction.Ignore) && !IsShootersOwn(hit.collider, b.by))
                {
                    if (b.grenade)
                    {
                        // a grenade bounces until it bursts
                        b.vel = Vector3.Reflect(b.vel, hit.normal) * 0.45f;
                        next = hit.point + hit.normal * 0.04f;
                    }
                    else
                    {
                        Mess.SplatWorld(hit, b.colour, b.splat, b.seed, b.mine);
                        if (b.mine) { LastSplat = (hit.point, Vector3.Distance(b.from, hit.point)); Fight.WorldHit(hit.collider, b.from, hit.point); }
                        Sounds.Play("splat", hit.point, 0.45f);
                        done = true;
                    }
                }
                b.pos = next;
                if (b.view != null)
                {
                    b.view.position = next;
                    // (fast paint is drawn as a streak the length of a fortieth of a second's flight, or it could not be seen at all)
                    float v = b.vel.magnitude;
                    if (v > 90f) { b.view.rotation = Quaternion.LookRotation(b.vel); b.view.localScale = new Vector3(b.size * 1.6f, b.size * 1.6f, Mathf.Max(b.size, v * 0.025f)); }
                }
                if (b.grenade && b.life <= 0) { Burst(b); done = true; }
                if (!done && (b.life <= 0 || b.pos.y < -20f)) done = true;
                if (done)
                {
                    if (b.view != null) { b.view.gameObject.SetActive(false); _spare.Push(b.view); }
                    _balls.RemoveAt(i);
                }
            }
            Mess.SendSplats();
        }

        /// <summary>A paint grenade bursts: paint flies out all round, and anyone close is splashed (the thrower too).</summary>
        static void Burst(Ball g)
        {
            Sounds.Play("burst", g.pos, 1f);
            var rng = new System.Random(g.seed);
            for (int i = 0; i < 48; i++)
            {
                var d = Random3(rng);
                if (d.y < -0.2f) d.y = -d.y * 0.5f;
                if (Physics.Raycast(g.pos, d.normalized, out var hit, 2.6f, ~0, QueryTriggerInteraction.Ignore))
                    Mess.SplatWorld(hit, g.colour, 0.08f + (float)rng.NextDouble() * 0.12f, rng.Next(), g.mine);
            }
            if (!g.mine) return;
            foreach (var (id, t) in Players())
            {
                var chest = t.position + Vector3.up * 1.1f;
                float d = Vector3.Distance(chest, g.pos);
                if (d > 2.4f) continue;
                if (Physics.Linecast(g.pos, chest, out var block, ~0, QueryTriggerInteraction.Ignore) && block.collider.GetComponentInParent<CharacterController>() == null && !block.collider.transform.IsChildOf(t)) continue;
                int n = d < 1.2f ? 4 : 2;
                for (int k = 0; k < n; k++)
                {
                    var at = chest + new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() * 0.9f - 0.5f, (float)rng.NextDouble() - 0.5f) * 0.5f;
                    Mess.PaintPlayer(id, at, (g.pos - at).normalized, 0.12f, g.colour, rng.Next(), g.by, true);
                }
            }
        }

        /// <summary>The last time my own paint reached somebody: which gun, and from how far (a paint fight says so).</summary>
        public static (GunSpec gun, float metres) LastHit;
        /// <summary>Where my own paint last landed on something that is not a person, and how far it had flown.</summary>
        public static (Vector3 at, float metres) LastSplat;

        static Vector3 Random3(System.Random rng) => new Vector3((float)rng.NextDouble() * 2 - 1, (float)rng.NextDouble() * 2 - 1, (float)rng.NextDouble() * 2 - 1);

        /// <summary>Everyone in the house: (player id, their body's root). Me included.</summary>
        public static IEnumerable<(byte id, Transform t)> Players()
        {
            var net = NetGame.Instance;
            if (net == null) yield break;
            var me = Hands.Instance != null ? Hands.Instance.transform : null;
            if (me != null) yield return ((byte)net.MyId, me);
            foreach (var o in net.Others) if (o != null) yield return (o.id, o.transform);
            // the street's people can be hit like anyone else
            foreach (var n in Together.Build.Npc.Bodies) yield return (n.Id, n.transform);
        }

        /// <summary>Does this stretch of flight pass through someone (other than the shooter)? A person is a capsule from the knees to the top of the head.</summary>
        static bool PlayerHit(byte shooter, Vector3 a, Vector3 b, out byte who, out Vector3 at)
        {
            who = 0; at = default;
            float best = float.MaxValue;
            foreach (var (id, t) in Players())
            {
                if (id == shooter) continue;
                var body = NetGame.Instance.BodyOfPlayer(id);
                float top = body != null ? body.EyeHeight + 0.15f : 1.65f;
                var lo = t.position + Vector3.up * 0.25f;
                var hi = t.position + Vector3.up * (top - 0.15f);
                float wide = 0.24f;
                if (Disguise.Of(id, out var thing))
                {
                    // somebody who is a thing just now is hit where the thing is, not where their own body would be
                    wide = Mathf.Clamp(Mathf.Max(thing.x, thing.z) * 0.42f, 0.14f, 0.8f);
                    float reach = Mathf.Min(wide, thing.y * 0.5f);
                    lo = t.position + Vector3.up * reach; hi = t.position + Vector3.up * Mathf.Max(reach + 0.02f, thing.y - reach);
                    wide = Mathf.Max(reach, Mathf.Min(wide, thing.y));
                }
                if (SegmentCapsule(a, b, lo, hi, wide, out var p, out float along) && along < best)
                {
                    best = along; who = id; at = p;
                }
            }
            return best < float.MaxValue;
        }

        /// <summary>Where a line from a to b first comes within r of the segment lo-hi (worked out exactly: fast paint
        /// covers metres in one frame, and stepping along it could step over a person).</summary>
        static bool SegmentCapsule(Vector3 a, Vector3 b, Vector3 lo, Vector3 hi, float r, out Vector3 point, out float along)
        {
            point = default; along = 0;
            Vector3 d1 = b - a, d2 = hi - lo, w = a - lo;
            float A = Vector3.Dot(d1, d1), E = Vector3.Dot(d2, d2), F = Vector3.Dot(d2, w);
            if (A < 1e-10f || E < 1e-10f) return false;
            float C = Vector3.Dot(d1, w), B = Vector3.Dot(d1, d2), den = A * E - B * B;
            float s = den > 1e-8f ? Mathf.Clamp01((B * F - C * E) / den) : 0f;
            float t = Mathf.Clamp01((B * s + F) / E);
            s = Mathf.Clamp01((B * t - C) / A);
            var p = a + d1 * s; var c = lo + d2 * t;
            if ((p - c).sqrMagnitude >= r * r) return false;
            // back along the flight to where it first came within reach
            float len = Mathf.Sqrt(A);
            float back = Mathf.Sqrt(Mathf.Max(0f, r * r - (p - c).sqrMagnitude));
            float at = Mathf.Max(0f, s * len - back);
            var q = a + d1 * (at / len);
            float t2 = Mathf.Clamp01(Vector3.Dot(q - lo, d2) / E);
            var c2 = lo + d2 * t2;
            var outward = q - c2;
            point = c2 + (outward.sqrMagnitude > 1e-6f ? outward.normalized : -d1.normalized) * r * 0.85f;
            along = at;
            return true;
        }

        /// <summary>The shooter's own body and gun don't stop their paint.</summary>
        static bool IsShootersOwn(Collider c, byte by)
        {
            var net = NetGame.Instance;
            if (net == null) return false;
            var t = net.TransformOfPlayer(by);
            if (t != null && c.transform.IsChildOf(t)) return true;
            var tool = c.GetComponentInParent<Tool>();
            return tool != null && tool == Holder.Current;
        }

        public static int Flying => _balls.Count;
    }
}
