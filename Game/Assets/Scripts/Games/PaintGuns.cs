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

        public static readonly Dictionary<string, GunSpec> All = new Dictionary<string, GunSpec>();
        static GunSpec()
        {
            // the grip, front hand and muzzle of each are measured off its model (the "marks" in Art/catalogue/final/games/<id>.json)
            void Add(GunSpec g) => All[g.id] = g;
            Add(new GunSpec { id = "paint_pistol", name = "paintball pistol", shots = 12, rate = 4f, speed = 42, spread = 1.0f, splat = 0.11f });
            Add(new GunSpec { id = "paint_revolver", name = "paint revolver", shots = 6, rate = 1.5f, speed = 48, spread = 0.6f, splat = 0.18f, gripUp = 0.35f, gripBack = 0.13f, muzzleUp = 0.74f });
            Add(new GunSpec { id = "paint_rifle", name = "paint rifle", shots = 20, rate = 2.5f, speed = 70, spread = 0.12f, splat = 0.11f, twoHanded = true, gripUp = 0.34f, gripBack = 0.39f, foreUp = 0.54f, foreBack = 0.74f, muzzleUp = 0.62f });
            Add(new GunSpec { id = "paint_smg", name = "paint SMG", shots = 50, auto = true, rate = 11f, speed = 40, spread = 2.8f, splat = 0.075f, twoHanded = true, gripUp = 0.24f, gripBack = 0.42f, foreUp = 0.27f, foreBack = 0.79f, muzzleUp = 0.5f });
            Add(new GunSpec { id = "paint_shotgun", name = "paint shotgun", shots = 8, rate = 1.1f, pellets = 6, speed = 34, spread = 6.5f, splat = 0.07f, twoHanded = true, gripUp = 0.34f, gripBack = 0.27f, foreUp = 0.62f, foreBack = 0.66f, muzzleUp = 0.85f });
            Add(new GunSpec { id = "paint_hose", name = "paint hose", shots = 200, auto = true, rate = 20f, speed = 13, spread = 2.2f, splat = 0.06f, twoHanded = true, gripUp = 0.21f, gripBack = 0.29f, foreUp = 0.51f, foreBack = 0.74f, muzzleUp = 0.51f });
            Add(new GunSpec { id = "paint_grenades", name = "paint grenades", shots = 3, rate = 0.8f, grenade = true, speed = 9, spread = 0, splat = 0.2f, gripUp = 0.9f, gripBack = 0.54f, muzzleUp = 0.59f });
            Add(new GunSpec { id = "party_popper", name = "party popper pistol", shots = 10, confetti = true, rate = 2f, speed = 7, spread = 22, flakes = 45, gripUp = 0.31f, gripBack = 0.2f, muzzleUp = 0.68f });
            Add(new GunSpec { id = "confetti_blaster", name = "confetti blaster", shots = 60, confetti = true, auto = true, rate = 7f, speed = 11, spread = 12, flakes = 16, twoHanded = true, gripUp = 0.16f, gripBack = 0.11f, foreUp = 0.9f, foreBack = 0.46f, muzzleUp = 0.52f });
            Add(new GunSpec { id = "confetti_cannon", name = "confetti cannon", shots = 3, confetti = true, rate = 0.6f, speed = 13, spread = 30, flakes = 260, twoHanded = true, gripUp = 0.18f, gripBack = 0.25f, foreUp = 0.24f, foreBack = 0.65f, muzzleUp = 0.69f });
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
    /// The wheel changes my paint colour. A gun that is empty clicks; hang it on the gun rack to fill it.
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

        public static int MyColour
        {
            get { if (_colour < 0) _colour = Mathf.Clamp(PlayerPrefs.GetInt("tg.paintcolour", 0), 0, Colours.Length - 1); return _colour; }
            set { _colour = ((value % Colours.Length) + Colours.Length) % Colours.Length; if (!NetGame.Headless) PlayerPrefs.SetInt("tg.paintcolour", _colour); }
        }

        public static int Left(Tool t) => t == null || t.gun == null ? 0 : Ammo.TryGetValue(t.placed.key, out var n) ? n : t.gun.shots;

        public static void Took(Tool t) => _nextShot = Time.time + 0.25f;      // (the E press isn't a shot)

        /// <summary>Where the middle of my view lands (what the gun points at).</summary>
        public static Vector3 AimPoint(FirstPersonController me)
        {
            var cam = me.head;
            var from = cam.position;
            var dir = cam.forward;
            float best = 60f;
            foreach (var h in Physics.RaycastAll(from, dir, 60f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(me.transform) || h.distance < 0.5f) continue;      // (not my own body, nor what's right at the lens behind my head)
                if (Holder.Current != null && h.collider.transform.IsChildOf(Holder.Current.transform)) continue;
                if (h.distance < best) best = h.distance;
            }
            return from + dir * best;
        }

        /// <summary>Every frame, for the local player: the shoot button and the wheel, with a gun in hand.</summary>
        public static void Tick()
        {
            var t = Holder.Current;
            if (t == null || t.gun == null) { _wasDown = false; return; }
            var me = Hands.Instance != null ? Hands.Instance.GetComponent<FirstPersonController>() : null;
            if (me == null || me.aiDriven) return;
            bool free = Cursor.lockState == CursorLockMode.Locked && !me.inputCaptured && !FirstPersonController.PointerMode && !Build.BuildMode.Active;
            if (!free) { _wasDown = false; return; }
            if (!t.gun.confetti && Controls.Down("paint_colour"))
            {
                float wheel = Mouse() ;
                MyColour += wheel < 0 ? -1 : 1;
                GamesHub.Hint($"Paint: {ColourNames[MyColour]}", 1.5f);
            }
            if (!t.gun.confetti) t.ShowLoad(MyColour);
            bool down = Controls.Held("fire");
            bool pressed = down && !_wasDown;
            _wasDown = down;
            if ((t.gun.auto ? down : pressed) && Time.time >= _nextShot) Fire(me);
        }

        static float Mouse() => UnityEngine.InputSystem.Mouse.current != null ? UnityEngine.InputSystem.Mouse.current.scroll.ReadValue().y : 1f;

        /// <summary>Pulls the trigger of the gun in my hand (the AI calls this too, aimed at a point).</summary>
        public static bool Fire(FirstPersonController me, Vector3? aimAt = null)
        {
            var t = Holder.Current;
            if (t == null || t.gun == null) return false;
            var g = t.gun;
            _nextShot = Time.time + 1f / g.rate;
            int left = Left(t);
            if (left <= 0)
            {
                Sounds.Play("click", t.MuzzleWorld, 0.5f);
                GamesHub.Hint(g.confetti ? "Out of confetti: hang it on the gun rack to fill it" : "Out of paint: hang it on the gun rack to fill it", 2.5f);
                return false;
            }
            left--;
            Ammo[t.placed.key] = left;
            var from = t.MuzzleWorld;
            var target = aimAt ?? AimPoint(me);
            var dir = (target - from).normalized;
            if (g.grenade) dir = (dir + Vector3.up * 0.35f).normalized;      // lobbed
            int seed = Random.Range(1, int.MaxValue);
            var net = NetGame.Instance;
            byte by = (byte)(net != null && net.InRoom ? net.MyId : 0);
            int colour = g.confetti ? -1 : MyColour;
            Shoot(by, g, from, dir, colour, seed, true);
            if (net != null && net.InRoom)
            {
                var h = new JObject
                {
                    ["k"] = t.placed.key, ["g"] = g.id, ["c"] = colour, ["s"] = seed, ["n"] = left,
                    ["o"] = new JArray(from.x, from.y, from.z), ["d"] = new JArray(dir.x, dir.y, dir.z),
                };
                net.SendEnvelope(NetGame.Everyone, "shot", h.ToString(Newtonsoft.Json.Formatting.None));
            }
            GamesHub.Hint($"{Cap(g.name)}: {left}/{g.shots}" + (g.confetti ? "" : $" · {ColourNames[MyColour]}"), 1.2f);
            return true;
        }

        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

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
            Shoot(from, g, origin, dir, Mathf.Clamp((int?)h["c"] ?? 0, -1, Colours.Length - 1), (int?)h["s"] ?? 1, false);
        }

        static bool Finite(Vector3 v) => !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z)) && v.sqrMagnitude < 1e8f;

        /// <summary>Fills a gun (hung back on the rack). Tells everyone.</summary>
        public static void Refill(string key, bool share)
        {
            Ammo.Remove(key);
            if (share)
            {
                var net = NetGame.Instance;
                if (net != null && net.InRoom) net.SendEnvelope(NetGame.Everyone, "refill", new JObject { ["k"] = key }.ToString(Newtonsoft.Json.Formatting.None));
                GamesHub.Hint("Filled up", 1.5f);
            }
            GamesHub.SaveSoon();
        }

        // ------------------------------------------------------------------ flying paint

        class Ball { public Vector3 pos, vel; public float life; public int colour; public float splat; public byte by; public bool mine; public bool grenade; public int seed; public Transform view; }
        static readonly List<Ball> _balls = new List<Ball>();
        static readonly Stack<Transform> _spare = new Stack<Transform>();
        static Mesh _ballMesh;

        static void Shoot(byte by, GunSpec g, Vector3 from, Vector3 dir, int colour, int seed, bool mine)
        {
            var rng = new System.Random(seed);
            Sounds.Play(g.confetti ? (g.flakes > 100 ? "boom" : "pop") : g.grenade ? "toss" : g.id == "paint_hose" ? "squirt" : "shot", from, 0.7f);
            if (g.confetti)
            {
                Confetti.Burst(from, dir, g.spread, g.speed, g.flakes, rng);
                return;
            }
            for (int i = 0; i < g.pellets; i++)
            {
                var d = Spread(dir, g.spread, rng);
                var b = new Ball { pos = from, vel = d * g.speed, colour = colour, splat = g.splat, by = by, mine = mine, grenade = g.grenade, seed = rng.Next() };
                b.life = g.grenade ? 1.8f : 4f;
                b.view = View(colour, g.grenade ? 0.075f : g.id == "paint_hose" ? 0.022f : 0.017f);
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
                var next = b.pos + b.vel * dt + Physics.gravity * (0.5f * dt * dt);
                b.vel += Physics.gravity * dt;
                bool done = false;
                var seg = next - b.pos;
                float len = seg.magnitude;
                // people first (only the shooter's game decides who is hit; everyone else's paintball just stops there)
                if (len > 0 && !b.grenade && PlayerHit(b.by, b.pos, next, out byte who, out var at))
                {
                    if (b.mine) Mess.PaintPlayer(who, at, -seg.normalized, b.splat * 1.1f, b.colour, b.seed, b.by, true);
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
                        Sounds.Play("splat", hit.point, 0.45f);
                        done = true;
                    }
                }
                b.pos = next;
                if (b.view != null) b.view.position = next;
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

        static Vector3 Random3(System.Random rng) => new Vector3((float)rng.NextDouble() * 2 - 1, (float)rng.NextDouble() * 2 - 1, (float)rng.NextDouble() * 2 - 1);

        /// <summary>Everyone in the house: (player id, their body's root). Me included.</summary>
        public static IEnumerable<(byte id, Transform t)> Players()
        {
            var net = NetGame.Instance;
            if (net == null) yield break;
            var me = Hands.Instance != null ? Hands.Instance.transform : null;
            if (me != null) yield return ((byte)net.MyId, me);
            foreach (var o in net.Others) if (o != null) yield return (o.id, o.transform);
            // the shopkeeper can be hit like anyone else
            if (Together.Build.Shopkeeper.RootNow != null) yield return (Together.Build.Shopkeeper.Id, Together.Build.Shopkeeper.RootNow);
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
                if (SegmentCapsule(a, b, lo, hi, 0.24f, out var p, out float along) && along < best)
                {
                    best = along; who = id; at = p;
                }
            }
            return best < float.MaxValue;
        }

        /// <summary>Where a line from a to b first comes within r of the segment lo-hi (checked in small steps; paintballs are fast but people are wide).</summary>
        static bool SegmentCapsule(Vector3 a, Vector3 b, Vector3 lo, Vector3 hi, float r, out Vector3 point, out float along)
        {
            point = default; along = 0;
            float len = Vector3.Distance(a, b);
            int n = Mathf.Clamp(Mathf.CeilToInt(len / 0.08f), 1, 40);
            for (int i = 0; i <= n; i++)
            {
                var p = Vector3.Lerp(a, b, i / (float)n);
                var axis = hi - lo;
                float t = Mathf.Clamp01(Vector3.Dot(p - lo, axis) / axis.sqrMagnitude);
                var c = lo + axis * t;
                if ((p - c).sqrMagnitude < r * r)
                {
                    var outward = p - c;
                    point = c + (outward.sqrMagnitude > 1e-6f ? outward.normalized : -(b - a).normalized) * r * 0.85f;
                    along = i / (float)n * len;
                    return true;
                }
            }
            return false;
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
