using System;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.Player;
using Together.World;
using UnityEngine;

namespace Together.Games
{
    /// <summary>The fish there are to catch: where each lives, how big it grows, how hard it fights, and what it is in a pan.</summary>
    public class Fish
    {
        public string id, name; public byte code;
        public string water;          // "sea", "fresh" (canals, the lagoon), "pond", or several
        public float min, max;        // centimetres
        public float fight;           // 0 a tiddler .. 1 a brute
        public float window;          // seconds the float stays under: the time there is to hook it
        public float weight;          // how common
        public float price, seconds; public string raw, cooked;
        public string Item => "food_" + id;
        public string A => "aeiou".IndexOf(name[0]) >= 0 ? "an " + name : "a " + name;

        public static readonly Fish[] All =
        {
            new Fish { id = "sardine", name = "sardine", code = 1, water = "sea", min = 14, max = 22, fight = 0.15f, window = 1.5f, weight = 5, price = 1.2f, seconds = 22, raw = "#B9C4CC", cooked = "#E9E2D2" },
            new Fish { id = "mackerel", name = "mackerel", code = 2, water = "sea", min = 25, max = 40, fight = 0.45f, window = 1.2f, weight = 4, price = 2.8f, seconds = 30, raw = "#9FB3BD", cooked = "#E6DCC6" },
            new Fish { id = "sea_bass", name = "sea bass", code = 3, water = "sea", min = 40, max = 75, fight = 0.8f, window = 0.95f, weight = 2, price = 7.5f, seconds = 40, raw = "#DDE2E3", cooked = "#F7F3EA" },
            new Fish { id = "perch", name = "perch", code = 4, water = "fresh", min = 15, max = 35, fight = 0.3f, window = 1.4f, weight = 5, price = 2.4f, seconds = 28, raw = "#E3DCCB", cooked = "#F6F1E4" },
            new Fish { id = "trout", name = "trout", code = 5, water = "fresh", min = 25, max = 55, fight = 0.55f, window = 1.1f, weight = 3, price = 4.8f, seconds = 32, raw = "#F2B8A0", cooked = "#F7D8C6" },
            new Fish { id = "carp", name = "carp", code = 6, water = "fresh pond", min = 35, max = 80, fight = 0.9f, window = 1.0f, weight = 2, price = 6f, seconds = 42, raw = "#E0D2BF", cooked = "#F2E9DA" },
            new Fish { id = "goldfish", name = "goldfish", code = 7, water = "pond", min = 8, max = 20, fight = 0.1f, window = 1.6f, weight = 5, price = 3f, seconds = 18, raw = "#F0C9A8", cooked = "#F6E6D4" },
            new Fish { id = "koi", name = "koi", code = 8, water = "pond", min = 30, max = 70, fight = 0.6f, window = 1.1f, weight = 2, price = 25f, seconds = 40, raw = "#F1D9C8", cooked = "#F7EEE2" },
        };
        public static Fish Get(string id) { foreach (var f in All) if (f.id == id) return f; return null; }
        public static Fish ByCode(byte c) { foreach (var f in All) if (f.code == c) return f; return null; }
        /// <summary>"food_perch" (or "food_bits~perch"): the fish, or null for anything else.</summary>
        public static Fish OfItem(string catalogueId)
        {
            if (catalogueId == null || !catalogueId.StartsWith("food_") || catalogueId.IndexOf('~') >= 0) return null;
            return Get(catalogueId.Substring(5));
        }

        static Dictionary<string, Ingredient> _food;
        /// <summary>What a caught fish is to the kitchen (never on the supermarket's shelves: it isn't in Food.All).</summary>
        public static Ingredient AsFood(string id)
        {
            if (_food == null)
            {
                _food = new Dictionary<string, Ingredient>();
                foreach (var f in All)
                {
                    ColorUtility.TryParseHtmlString(f.raw, out var raw); ColorUtility.TryParseHtmlString(f.cooked, out var cooked);
                    _food[f.id] = new Ingredient { id = f.id, name = f.name, kind = "fish", form = "slice", raw = raw, cooked = cooked, seconds = f.seconds, chops = true, uses = 1, price = f.price, flags = "ct", tag = f.name };
                }
            }
            return _food.TryGetValue(id, out var i) ? i : null;
        }
    }

    /// <summary>
    /// Fishing with the rod in my hand. Look at water and press the shoot button: the float is cast there. It sits and
    /// bobs; a nibble dips it a little (pull then and whatever it was has gone); a bite takes it right under, and the
    /// button within a moment hooks the fish. Then it is reeled in by holding the button: the line takes the strain,
    /// more when the fish runs, and snaps if it is held too hard for too long, so ease off while it runs and reel when
    /// it tires. Landed, it lies beside me: something to cook, or to keep alive in a tank or a pond.
    /// Others see my line and float (told a few times a second); the rod itself travels as anything held does.
    /// </summary>
    [DefaultExecutionOrder(900)]
    public class Fishing : MonoBehaviour
    {
        public static Fishing One { get; private set; }
        public static void Ensure() { if (One == null) { One = new GameObject("Fishing").AddComponent<Fishing>(); DontDestroyOnLoad(One.gameObject); } }

        public const float Reach = 25f;
        public const byte None = 0, Cast = 1, Wait = 2, Bite = 3, Fight = 4;
        public static readonly string[] StateNames = { "none", "casting", "waiting", "a bite", "reeling" };
        /// <summary>For tests: short waits, and which fish takes the bait.</summary>
        public static bool TestQuick; public static string TestFish;
        /// <summary>A companion's finger on the button (she has no keys).</summary>
        public static bool AiFire;
        /// <summary>Fish kept in a pool or a pond (their ids), for the water there: set by whoever keeps them.</summary>
        public static Func<Pool, Vector3, List<string>> InPool;
        /// <summary>A fish has been taken out of a pool by the rod.</summary>
        public static Action<Pool, string> TakenFromPool;
        /// <summary>Fresh catches lying where they were landed (key, where): the wild animals leave these alone.</summary>
        public static readonly Dictionary<string, Vector3> Fresh = new Dictionary<string, Vector3>();
        public static bool IsFresh(Placed p) => p != null && Fresh.TryGetValue(p.key, out var at) && (p.transform.position - at).sqrMagnitude < 0.04f;

        // ------------------------------------------------------------------ the rod's own parts
        public class Parts
        {
            public Tool tool; public Transform floatT, crank;
            public Vector3 grip, tip, fore, up, floatHome, floatScale; public Quaternion floatHomeRot, floatUpright;
            public LineRenderer line; public bool out_;
            public Vector3 Axis => (tip - grip).normalized;
            public Vector3 TipWorld => tool.transform.TransformPoint(tip);
        }
        static readonly Dictionary<Tool, Parts> _parts = new Dictionary<Tool, Parts>();
        public static Parts Of(Tool t)
        {
            if (t == null) return null;
            if (_parts.TryGetValue(t, out var p)) return p;
            p = new Parts { tool = t };
            var root = t.transform;
            Vector3 At(string n, Vector3 or) { foreach (var c in root.GetComponentsInChildren<Transform>(true)) if (c.name.EndsWith("__at_" + n)) return root.InverseTransformPoint(c.position); return or; }
            var b = t.Local;
            p.grip = At("grip", new Vector3(b.center.x, b.center.y, b.max.z)); p.tip = At("tip", new Vector3(b.center.x, b.center.y, b.min.z));
            p.fore = At("fore", Vector3.Lerp(p.grip, p.tip, 0.2f)); p.up = At("up", p.grip + Vector3.up * 0.3f);
            foreach (var c in root.GetComponentsInChildren<Transform>(true))
            {
                if (c.name.EndsWith("__float")) p.floatT = c;
                else if (c.name.EndsWith("__crank")) p.crank = c;
            }
            if (p.floatT != null) { p.floatHome = p.floatT.localPosition; p.floatHomeRot = p.floatT.localRotation; p.floatScale = p.floatT.localScale; p.floatUpright = Quaternion.Inverse(root.rotation) * p.floatT.rotation; }
            _parts[t] = p;
            return p;
        }

        // ------------------------------------------------------------------ what I am doing
        public byte State { get; private set; }
        public Vector3 Float { get; private set; }
        public Fish Hooked { get; private set; }
        public float Tension { get; private set; }
        public float Line { get; private set; }
        public bool Running { get; private set; }
        public float Cm { get; private set; }
        public string WaterKind { get; private set; } = "";
        public string LastLine { get; private set; } = "";      // what was last said about how it went
        public int Caught { get; private set; }
        public string LastKey { get; private set; }
        public float Dip { get; private set; }

        Tool _rod; Fish _fish; Pool _pool;
        Vector3 _from, _to; float _t, _castFor, _biteAt, _until, _nibbleAt = -1, _nibbleUntil, _nextRun, _slack, _bear, _side = 1, _strength, _elev = 35f, _elevV, _reelW, _reelAt, _nextSend, _nextTick, _nextRing;
        Vector3 _hold = new Vector3(0.14f, -0.42f, 0.3f);
        bool _was, _hinted, _noFish, _reeling;
        readonly List<float> _nibbles = new List<float>();

        static FirstPersonController Me => Hands.Instance != null ? Hands.Instance.GetComponent<FirstPersonController>() : null;

        /// <summary>Every frame, from the games' hub.</summary>
        public static void Tick() { Ensure(); One.Run(); if (One._others.Count > 0 && !NetGame.Headless) One.Others(); }

        void Run()
        {
            var t = Holder.Current; var me = Me;
            if (t == null || !t.rod || me == null) { if (State != None) End(null); _rod = null; _hinted = false; return; }
            if (_rod != t) { _rod = t; _was = true; if (!_hinted && !me.aiDriven) { GamesHub.Hint("Look at water and press the shoot button to cast", 4f); _hinted = true; } }
            bool free = (Cursor.lockState == CursorLockMode.Locked || me.scripted) && !me.inputCaptured && !FirstPersonController.PointerMode && !BuildMode.Active;
            bool down = me.aiDriven ? AiFire : free && Controls.Held("fire"), pressed = down && !_was;
            _was = down; _reeling = down && State == Fight;
            float now = Time.time, dt = Time.deltaTime;
            if (State != None && (me.Swimming || me.Winging || me.OnRide || Plan(me.transform.position, Float) > Reach + 12f)) { End("You reel in."); return; }

            switch (State)
            {
                case None:
                    if (!pressed) break;
                    if (me.Swimming) { GamesHub.Hint("Not while swimming.", 2f); break; }
                    if (AimWater(me, out var at, out string why)) StartCast(at); else { GamesHub.Hint(why, 2.5f); LastLine = why; }
                    break;

                case Cast:
                {
                    _t += dt;
                    float u = Mathf.Clamp01((_t - 0.35f) / (_castFor - 0.35f));
                    Float = _t < 0.35f ? Of(_rod).TipWorld : Vector3.Lerp(_from, _to, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * (1.2f + Plan(_from, _to) * 0.14f);
                    if (_t >= _castFor) { Float = _to; State = Wait; Water.Splash(_to, 0.25f); Sounds.Play("plash", _to, 0.5f); Settle(); }
                    break;
                }

                case Wait:
                    Bob();
                    if (_noFish && now > _until) { _until = float.MaxValue; GamesHub.Hint("Nothing seems to live in this water.", 4f); }
                    if (_nibbles.Count > 0 && now >= _nibbles[0]) { _nibbles.RemoveAt(0); _nibbleAt = now; _nibbleUntil = now + 0.5f; Water.Ring(Float, 0.25f); Sounds.Play("plash", Float, 0.16f, 1.5f); }
                    if (pressed)
                    {
                        if (now < _nibbleUntil) End("Too early: that was only a nibble, and it has gone."); else End(null);
                        break;
                    }
                    if (!_noFish && now >= _biteAt) { State = Bite; _until = now + _fish.window; Water.Splash(Float, 0.4f); Sounds.Play("plop", Float, 0.8f); }
                    break;

                case Bite:
                    Bob();
                    UI.Readout.Say("A bite!", "Press the shoot button now to hook it", true);
                    if (pressed) { Hook(me); break; }
                    if (now > _until) { Say("It took the bait and got away."); State = Wait; Water.Ring(Float, 0.3f); Settle(); }
                    break;

                case Fight:
                    Reel(me, down, dt);
                    break;
            }
            if (State != None && now >= _nextSend) { _nextSend = now + 0.1f; NetGame.Instance?.SendFishing(State, Float, false); }
        }

        static float Plan(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// <summary>The water the middle of my view lands on, if it is within the line's reach and deep enough.</summary>
        public static bool AimWater(FirstPersonController me, out Vector3 at, out string why)
        {
            at = default;
            var cam = me.head; Vector3 from = cam.position, dir = cam.forward;
            float block = 45f;
            foreach (var h in Physics.RaycastAll(from, dir, 45f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(me.transform) || h.distance < 0.3f) continue;
                if (Holder.Current != null && h.collider.transform.IsChildOf(Holder.Current.transform)) continue;
                if (h.distance < block) block = h.distance;
            }
            for (float d = 0.3f; d <= block + 0.3f; d += 0.15f)
            {
                var q = from + dir * d;
                if (!Water.Over(q, out float s, out float bed) || q.y > s + 0.02f) continue;
                if (s - bed < 0.25f) { why = "Too shallow there."; return false; }
                at = new Vector3(q.x, s, q.z);
                float plan = Plan(me.transform.position, at);
                if (plan > Reach) { why = $"Too far: the line reaches {Reach:0} m."; return false; }
                if (plan < 1.5f) { why = "Cast a little further out."; return false; }
                why = null; return true;
            }
            why = "Look at water to cast.";
            return false;
        }

        /// <summary>Which water this is: "sea", "fresh" (a canal, the lagoon), "pool" (and which pool).</summary>
        public static string KindAt(Vector3 p, out Pool pool)
        {
            pool = null; Water.IBody best = null; float top = float.MinValue;
            foreach (var b in Water.Bodies) if (b.At(p, out float s, out _) && s > top && Mathf.Abs(s - p.y) < 4f) { top = s; best = b; }
            if (best is Pool pl) { pool = pl; return "pool"; }
            if (best is Together.Town.Town town) return town.Calm(PlanDoc.Plan(p)) > 0.5f ? "sea" : "fresh";
            return best != null ? "fresh" : "";
        }

        Fish Pick(Vector3 at)
        {
            WaterKind = KindAt(at, out _pool);
            List<Fish> can;
            if (WaterKind == "pool") { var ids = InPool != null ? InPool(_pool, at) : null; can = ids == null ? new List<Fish>() : ids.Select(Fish.Get).Where(f => f != null).ToList(); }
            else can = Fish.All.Where(f => f.water.Contains(WaterKind)).ToList();
            if (TestFish != null) { var f = Fish.Get(TestFish); if (f != null && (WaterKind != "pool" || can.Contains(f))) return f; }
            if (can.Count == 0) return null;
            if (WaterKind == "pool") return can[UnityEngine.Random.Range(0, can.Count)];      // (as many chances as there are of each in there)
            float sum = can.Sum(f => f.weight), r = UnityEngine.Random.value * sum;
            foreach (var f in can) { r -= f.weight; if (r <= 0) return f; }
            return can[can.Count - 1];
        }

        void StartCast(Vector3 at)
        {
            var p = Of(_rod);
            _from = p.TipWorld; _to = at; _t = 0; _castFor = 0.35f + 0.3f + Plan(_from, at) * 0.035f;
            Float = _from; State = Cast; Hooked = null; Tension = 0; Running = false; Dip = 0;
            Sounds.Play("toss", _from, 0.5f);
            Debug.Log($"[Fishing] cast {Plan(Me.transform.position, at):0.0} m out");
        }

        /// <summary>The float is on the water: who is down there, and when it comes.</summary>
        void Settle()
        {
            _fish = Pick(Float); _noFish = _fish == null; _nibbles.Clear(); _nibbleUntil = -1; _nibbleAt = -1;
            float now = Time.time;
            if (_noFish) { _until = now + 2.5f; Debug.Log($"[Fishing] on the water ({WaterKind}): nothing lives here"); return; }
            float wait = TestQuick ? 2.4f : UnityEngine.Random.Range(5f, 14f) * (World.Gifts.Mine(World.Makers.Tide) ? 0.5f : 1f);      // (Tide's gift: they bite sooner)
            _biteAt = now + wait;
            int n = TestQuick ? 1 : UnityEngine.Random.Range(0, 3);
            for (int i = 0; i < n; i++) _nibbles.Add(now + wait * (TestQuick ? 0.4f : UnityEngine.Random.Range(0.2f, 0.8f)));
            _nibbles.Sort();
            for (int i = _nibbles.Count - 1; i >= 0; i--) if (_biteAt - _nibbles[i] < 0.9f) _nibbles.RemoveAt(i);      // (a nibble never runs into the bite)
            Debug.Log($"[Fishing] on the water ({WaterKind}): {_nibbles.Count} nibble(s), a bite in {wait:0.0} s");
        }

        /// <summary>The float rides the water where it lies: dipped by a nibble, right under on a bite.</summary>
        void Bob()
        {
            float now = Time.time;
            if (!Water.Over(new Vector3(Float.x, Float.y, Float.z), out float s, out _)) s = Float.y;
            float want = State == Bite ? 0.16f : now < _nibbleUntil ? 0.045f * Mathf.Sin((now - _nibbleAt) / 0.5f * Mathf.PI) : 0f;
            Dip = Mathf.MoveTowards(Dip, want, Time.deltaTime * (State == Bite ? 1.6f : 0.5f));
            Float = new Vector3(Float.x, s + Mathf.Sin(now * 2.1f) * 0.006f - Dip, Float.z);
        }

        void Hook(FirstPersonController me)
        {
            Hooked = _fish; State = Fight;
            float u = UnityEngine.Random.value; u *= u;      // (big ones are rarer)
            Cm = Mathf.Round(Mathf.Lerp(_fish.min, _fish.max, u));
            _strength = Mathf.Clamp01(_fish.fight * Mathf.Lerp(0.75f, 1.2f, u));
            Line = Plan(me.transform.position, Float); Tension = 0.3f; Running = false; _slack = 0;
            var d = Float - me.transform.position; _bear = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            _nextRun = Time.time + (TestQuick ? 1.2f : UnityEngine.Random.Range(1.2f, 2.4f));
            Sounds.Play("splash", Float, 0.35f, 1.3f); Water.Splash(Float, 0.5f);
            if (!me.aiDriven) GamesHub.Hint("Hooked! Hold the button to reel. Ease off while it runs.", 4f);
            Debug.Log($"[Fishing] hooked {_fish.A}, {Cm:0} cm, strength {_strength:0.00}, {Line:0.0} m out");
        }

        void Reel(FirstPersonController me, bool reel, float dt)
        {
            float now = Time.time;
            if (now >= _nextRun)
            {
                Running = !Running;
                _nextRun = now + (Running ? UnityEngine.Random.Range(1.0f, 1.9f) * (0.55f + _strength) : UnityEngine.Random.Range(1.6f, 3.0f) * (1.25f - _strength * 0.5f));
                if (Running) { _side = UnityEngine.Random.value < 0.5f ? -1 : 1; Water.Splash(Float, 0.35f + _strength * 0.3f); Sounds.Play("plash", Float, 0.5f); }
            }
            // the strain: reeling a tired fish it settles where the line can take it; reeling against a run it climbs
            if (reel)
            {
                if (Running) Tension += dt * (0.4f + 0.75f * _strength);
                else Tension = Mathf.MoveTowards(Tension, 0.38f + 0.2f * _strength, dt * 0.9f);
                _slack = 0;
            }
            else { Tension = Mathf.MoveTowards(Tension, Running ? 0.22f : 0f, dt * 0.9f); if (!Running) _slack += dt; }
            // the line: in while I reel (hardly at all against a run), out while it runs free
            if (reel) Line -= dt * (Running ? 0.35f : 2.5f * (1f - 0.45f * _strength));
            else if (Running) Line += dt * (0.5f + 1.5f * _strength);
            if (reel && now >= _nextTick) { _nextTick = now + 0.11f; Sounds.Play("tock", _rod.transform.position, 0.1f, 1.7f); }
            // where it is: out on the line, swimming to one side and the other
            float bear = _bear + _side * (Running ? 22f : 7f) * dt * (0.5f + 0.5f * Mathf.Sin(now * 1.3f) + 0.5f);
            var foot = me.transform.position;
            Vector3 Out(float b, float l) => foot + Quaternion.Euler(0, b, 0) * Vector3.forward * l;
            var q = Out(bear, Line);
            if (Wet(q, out float s)) _bear = bear;
            else { q = Out(_bear, Line); if (!Wet(q, out s)) { if (Line < Plan(foot, Float)) { Land(me); return; } Line = Plan(foot, Float); q = Float; _side = -_side; } }
            Float = new Vector3(q.x, s - 0.12f, q.z);
            if (now >= _nextRing) { _nextRing = now + (Running ? 0.25f : 0.6f); Water.Ring(Float, Running ? 0.5f : 0.25f); }

            if (Tension >= 1f) { Sounds.Play("crack", _rod.transform.position, 0.6f); End("The line snapped! Ease off while it runs."); return; }
            if (Line > Reach + 8f) { End("It ran out all your line and got off."); return; }
            if (_slack > 4f) { End("With the line slack it shook the hook loose."); return; }
            if (Line <= 1.8f) { Land(me); return; }
            int bars = Mathf.Clamp(Mathf.RoundToInt(Tension * 10f), 0, 10);
            UI.Readout.Say($"On the line: {Line:0.0} m out", $"Line strain {new string('▮', bars)}{new string('▯', 10 - bars)}  " + (Running ? "It is running: ease off!" : reel ? "Reeling it in" : "It is tired: reel!"), Tension > 0.72f);
        }

        static bool Wet(Vector3 p, out float surface)
        {
            if (Water.Over(new Vector3(p.x, p.y, p.z), out surface, out float bed) && surface - bed > 0.12f) return true;
            // (my feet may be well above or below the water I am fishing: look for it at the float's own height too)
            if (One != null && Water.Over(new Vector3(p.x, One.Float.y, p.z), out surface, out bed) && surface - bed > 0.12f) return true;
            return false;
        }

        /// <summary>It is at my feet: out of the water, and laid on the ground beside me.</summary>
        void Land(FirstPersonController me)
        {
            var f = Hooked; if (f == null) { End(null); return; }
            Water.Splash(Float, 0.6f); Sounds.Play("splash", Float, 0.4f, 1.4f);
            var yaw = Quaternion.Euler(0, me.Yaw, 0);
            var spot = me.transform.position + yaw * new Vector3(0.35f, 0, 0.45f) * Mathf.Clamp(me.Size, 0.3f, 1f);
            if (Physics.Raycast(spot + Vector3.up * 0.8f, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(me.transform) && !Water.At(hit.point + Vector3.up * 0.05f, out _, out _)) spot = hit.point;
            else spot = me.transform.position;
            string key = HouseLayout.NewKey();
            var st = new HouseLayout.State { key = key, id = f.Item, present = true, pos = spot + Vector3.up * 0.01f, rot = Quaternion.Euler(0, me.Yaw + 90f, 0) };
            var net = NetGame.Instance;
            if (net != null) net.SendHandPlace(st); else HouseLayout.Apply(st, true);
            Fresh[key] = st.pos; LastKey = key; Caught++;
            if (_pool != null) TakenFromPool?.Invoke(_pool, f.id);
            string line = $"{Cm:0} cm. It is at your feet: cook it, or keep it alive in a fish tank or a pond.";
            UI.Toasts.Tell("star", $"You caught {f.A}!", line, "fishing", 7f);
            LastLine = $"caught {f.A}, {Cm:0} cm";
            net?.SendCaught(f.code, (int)Cm, key, st.pos);
            Debug.Log($"[Fishing] landed {f.A}, {Cm:0} cm ({key})");
            Stop();
        }

        void Say(string line) { LastLine = line; UI.Toasts.Say("hand", line, "fishing"); Debug.Log("[Fishing] " + line); }

        /// <summary>The line comes in (with a word about why, if there is one).</summary>
        public void End(string why)
        {
            if (why != null) Say(why);
            Stop();
        }

        void Stop()
        {
            bool was = State != None;
            State = None; Hooked = null; Tension = 0; Running = false; Dip = 0; _nibbles.Clear();
            if (_rod != null) Home(Of(_rod));
            if (was) NetGame.Instance?.SendFishing(None, Vector3.zero, true);
        }

        /// <summary>The rod has been put down or hung up.</summary>
        public static void Dropped(Tool t) { if (One != null && One._rod == t) { One.End(null); One._rod = null; } else if (t != null && _parts.TryGetValue(t, out var p)) Home(p); }

        // ------------------------------------------------------------------ how the rod is held (from Holder.Tick)
        public static void Pose(Tool t, FirstPersonController me, Vector3 eyes, float eyeUp, Quaternion yawRot, out Vector3 right, out Vector3 rightAlong, out Vector3? left, out Vector3 leftAlong)
        {
            Ensure();
            var p = Of(t); var it = One; bool busy = it.State != None && it._rod == t;
            float k = Mathf.Clamp(eyeUp / 1.5f, 0.15f, 1.2f);
            Vector3 hand, dir; Quaternion face = yawRot;
            if (!busy)
            {
                // carried upright at my side, like a staff
                hand = eyes + Vector3.up * -0.58f * k + yawRot * new Vector3(0.22f, 0, 0.16f) * k;
                dir = (Vector3.up * 0.95f + yawRot * Vector3.forward * 0.3f).normalized;
                it._elev = 72f;
                left = null;
            }
            else
            {
                var to = it.Float - me.transform.position; to.y = 0;
                if (it.State != Cast && to.sqrMagnitude > 0.04f) { float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg; face = Quaternion.Euler(0, me.Yaw + Mathf.Clamp(Mathf.DeltaAngle(me.Yaw, want), -70f, 70f), 0); }
                // the cast: back over the shoulder, then forward; waiting: out over the water; a fish on: up, and further back the harder it pulls
                // (struck, it goes up at once and a little past; and it follows the fish's pull like something that bends)
                float c = it.State == Cast ? it._t : 9f, over = Mathf.SmoothStep(0, 1, Mathf.Clamp01(c / 0.2f)) * (1f - Mathf.SmoothStep(0, 1, Mathf.Clamp01((c - 0.2f) / 0.2f)));
                float e = it.State == Cast ? (c < 0.2f ? Mathf.Lerp(40f, 115f, Mathf.SmoothStep(0, 1, c / 0.2f)) : Mathf.Lerp(115f, 22f, Mathf.SmoothStep(0, 1, Mathf.Clamp01((c - 0.2f) / 0.2f))))
                    : it.State == Fight ? 48f + 34f * Mathf.Clamp01(it.Tension) : it.State == Bite ? 28f : 35f;
                if (it.State == Cast) { it._elevV = (e - it._elev) / Mathf.Max(1e-3f, Time.deltaTime) * 0.2f; it._elev = e; } else it._elev = Moving.Springs.To(it._elev, e, ref it._elevV, it.State == Fight ? 2.6f : 1.6f, 0.62f, Time.deltaTime);
                float pulled = it.State == Fight ? Mathf.Clamp01(it.Tension) : 0; it._hold = Vector3.Lerp(it._hold, new Vector3(0.14f, -0.42f - 0.05f * pulled, 0.3f - 0.07f * pulled), 1f - Mathf.Exp(-8f * Time.deltaTime));
                hand = eyes + (Vector3.up * it._hold.y + face * new Vector3(it._hold.x + 0.05f * over, 0, it._hold.z - 0.16f * over) + Vector3.up * (0.2f * over)) * k;
                dir = face * (Quaternion.Euler(-it._elev, 0, 0) * Vector3.forward);
                left = null;
            }
            var upRef = Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.97f ? -(face * Vector3.forward) : Vector3.up;
            var upL = Vector3.ProjectOnPlane(p.up - p.grip, p.Axis); if (upL.sqrMagnitude < 1e-6f) upL = Vector3.up;
            var rot = Quaternion.LookRotation(dir, upRef) * Quaternion.Inverse(Quaternion.LookRotation(p.Axis, upL.normalized));
            t.transform.SetPositionAndRotation(hand - rot * p.grip, rot);
            if (busy) left = t.transform.TransformPoint(p.fore);
            // (reeling, that hand is on the reel's handle and goes round with it)
            it._reelW = Mathf.MoveTowards(it._reelW, busy && it.State == Fight && it._reeling && p.crank != null ? 1f : 0f, Time.deltaTime * 5f);
            if (busy && it._reelW > 0 && p.crank != null) { var ax = Vector3.Cross(rot * p.Axis, rot * upL.normalized).normalized; it._reelAt = (it._reelAt + 720f * Time.deltaTime) % 360f; left = Vector3.Lerp(left.Value, p.crank.position + Quaternion.AngleAxis(it._reelAt, ax) * (rot * p.Axis) * 0.04f - ax * 0.02f, Mathf.SmoothStep(0, 1, it._reelW)); }
            if (busy && NetGame.Instance != null && NetGame.Instance.MyBody != null) NetGame.Instance.MyBody.Angle(it.State, it.Tension, it._reeling);
            right = hand; rightAlong = dir; leftAlong = dir;
            // the reel's handle goes round while the line comes in
            if (busy && it.State == Fight && p.crank != null && it._reeling) p.crank.Rotate(Vector3.Cross(rot * p.Axis, rot * upL.normalized).normalized, 720f * Time.deltaTime, Space.World);
        }

        // ------------------------------------------------------------------ the line and the float, mine and other people's
        class Theirs { public byte state; public Vector3 at, shown; public float heard; public Tool rod; public bool has; public RemotePlayer by; public float far, pulls; }
        readonly Dictionary<byte, Theirs> _others = new Dictionary<byte, Theirs>();
        public byte OthersState(byte id) => _others.TryGetValue(id, out var o) ? o.state : None;
        public Vector3 OthersFloat(byte id) => _others.TryGetValue(id, out var o) ? o.shown : Vector3.zero;
        public bool OthersRod(byte id) => _others.TryGetValue(id, out var o) && o.rod != null && Of(o.rod).out_;

        public void Heard(byte from, byte state, Vector3 at)
        {
            if (!_others.TryGetValue(from, out var o)) _others[from] = o = new Theirs();
            if (state == None) { if (o.rod != null) Home(Of(o.rod)); o.state = None; o.rod = null; o.has = false; return; }
            o.state = state; o.at = at; o.heard = Time.time;
            if (!o.has) { o.shown = at; o.has = true; }
        }
        public void HeardCatch(byte from, byte code, int cm, string key, Vector3 at)
        {
            var f = Fish.ByCode(code); if (f == null) return;
            Fresh[key] = at;
            var who = NetGame.Instance?.Others.FirstOrDefault(x => x != null && x.id == from);
            if (who != null) UI.Toasts.Say("star", $"{who.playerName} caught {f.A}, {cm} cm", "fishing:" + from);
        }
        public void Left(byte id) { if (_others.TryGetValue(id, out var o)) { if (o.rod != null) Home(Of(o.rod)); _others.Remove(id); } }

        static void Home(Parts p)
        {
            if (p == null) return;
            if (p.floatT != null) { p.floatT.localPosition = p.floatHome; p.floatT.localRotation = p.floatHomeRot; p.floatT.localScale = p.floatScale; }
            if (p.line != null) p.line.enabled = false;
            p.out_ = false;
        }

        static readonly Vector3[] _pts = new Vector3[12];
        static Material _lineMat;
        /// <summary>The float where it is, three times its size so it can be seen out there, and the line from the tip to it.</summary>
        static void Draw(Parts p, Vector3 at, float sag)
        {
            if (p == null || p.tool == null) return;
            p.out_ = true;
            if (p.floatT != null) { p.floatT.position = at; p.floatT.rotation = p.floatUpright; p.floatT.localScale = p.floatScale * 3f; }
            if (NetGame.Headless || Application.isBatchMode) return;
            if (p.line == null)
            {
                p.line = new GameObject("Fishing line").AddComponent<LineRenderer>();
                p.line.transform.SetParent(p.tool.transform, false);
                p.line.useWorldSpace = true; p.line.positionCount = _pts.Length; p.line.widthMultiplier = 0.006f; p.line.numCapVertices = 0;
                if (_lineMat == null) { _lineMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); _lineMat.SetColor("_BaseColor", new Color(0.93f, 0.96f, 0.98f)); }
                p.line.sharedMaterial = _lineMat; p.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; p.line.receiveShadows = false;
            }
            p.line.enabled = true;
            var a = p.TipWorld; var top = at + Vector3.up * 0.09f;
            for (int i = 0; i < _pts.Length; i++) { float u = i / (float)(_pts.Length - 1); _pts[i] = Vector3.Lerp(a, top, u) + Vector3.down * (sag * 4f * u * (1f - u)); }
            p.line.SetPositions(_pts);
        }

        /// <summary>What other people's bodies do as they fish (from Tick: before the bodies are posed). How hard their fish pulls is seen by whether the float goes out or comes in.</summary>
        void Others()
        {
            foreach (var kv in _others)
            {
                var o = kv.Value; if (o.state == None || o.by == null || o.by.body == null) continue; float far = Plan(o.by.transform.position, o.shown), v = (far - o.far) / Mathf.Max(1e-3f, Time.deltaTime); o.far = far; if (Mathf.Abs(v) > 12f) v = 0;
                o.pulls = Mathf.MoveTowards(o.pulls, o.state == Fight ? v > 0.2f ? 0.85f : 0.42f : 0f, Time.deltaTime * 0.9f); o.by.body.Angle(o.state, o.pulls, o.state == Fight && v < -0.2f);
            }
        }

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("games");
            // (after the hub has put the rod in my hands: its script runs before this one, see GamesHub.LateUpdate)
            if (State != None && _rod != null)
            {
                var p = Of(_rod); float len = Vector3.Distance(p.TipWorld, Float);
                Draw(p, Float, State == Fight ? len * 0.02f * (1f - Tension) : State == Cast ? 0.05f * len : len * 0.1f);
            }
            if (_others.Count == 0) return;
            var net = NetGame.Instance; float now = Time.time;
            foreach (var kv in _others)
            {
                var o = kv.Value; if (o.state == None) continue;
                if (now - o.heard > 1.5f) { if (o.rod != null) Home(Of(o.rod)); o.state = None; o.rod = null; o.has = false; continue; }
                o.shown = Vector3.Lerp(o.shown, o.at, 1f - Mathf.Exp(-14f * Time.deltaTime));
                if (o.rod == null || !o.rod.gameObject.activeInHierarchy)
                {
                    // the rod in their hands: the one nearest them (it travels with them, as anything held does)
                    var who = net?.Others.FirstOrDefault(x => x != null && x.id == kv.Key); if (who == null) continue;
                    float best = 3.5f * 3.5f; o.rod = null;
                    foreach (var pl in Placed.All.Values)
                    {
                        if (pl == null || !pl.gameObject.activeInHierarchy || pl.catalogueId != "fishing_rod") continue;
                        var tool = pl.GetComponent<Tool>(); if (tool == null || tool == Holder.Current) continue;
                        float d = (pl.transform.position - who.transform.position).sqrMagnitude;
                        if (d < best) { best = d; o.rod = tool; }
                    }
                    if (o.rod == null) continue;
                }
                if (o.by == null || o.by.id != kv.Key) o.by = net?.Others.FirstOrDefault(x => x != null && x.id == kv.Key);
                var parts = Of(o.rod); float len = Vector3.Distance(parts.TipWorld, o.shown);
                Draw(parts, o.shown, o.state == Fight ? len * 0.01f : len * 0.1f);
            }
        }

        // ------------------------------------------------------------------ for tests
        public bool TestCast(Vector3 at) { if (_rod == null || State != None) return false; StartCast(at); return true; }
        public float BiteIn => State == Wait && !_noFish ? _biteAt - Time.time : -1f;
        public bool Nibbling => State == Wait && Time.time < _nibbleUntil;
        public float Elevation => _elev;
        public bool NoFish => _noFish;
    }
}
