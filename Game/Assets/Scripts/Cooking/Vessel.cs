using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>
    /// A frying pan, a saucepan, an oven dish, a plate or a bowl: it shows what is in it (each ingredient as its own
    /// pieces, changing colour as they cook, in water or batter where there is some), and Use does what makes sense
    /// just then: stir on the heat, serve a helping off it, eat a bite from a plate, scrub it at the sink.
    /// </summary>
    public partial class Vessel : MonoBehaviour, IUsable, IWorded
    {
        public enum Kind { Pan, Pot, Dish, Plate, Bowl, Tin, Steamer, Cup, Brewer, Toaster, RiceCooker, Mixer, Mortar }
        public Kind kind;
        public static readonly List<Vessel> All = new List<Vessel>();

        Placed _placed;
        public string Key => _placed != null ? _placed.key : null;
        public VesselState S => Kitchen.Of(Key);

        // its hollow, in its own space: the middle of its floor, how wide, how deep
        Vector3 _floor;
        float _radius = 0.1f, _depth = 0.04f, _cupRadius = 0.03f, _cupDepth = 0.05f;
        readonly List<Vector3> _cups = new List<Vector3>();
        bool _measured;

        Transform _food;
        string _shown = "";
        readonly List<(Renderer r, int bit, float melt)> _pieces = new List<(Renderer, int, float)>();
        readonly List<Renderer> _liquids = new List<Renderer>(), _cakes = new List<Renderer>(), _blends = new List<Renderer>();
        float _tintAt, _heatAt = -10, _stirUntil, _scrubUntil, _steamOwed, _sizzleAt;
        Transform _spoon;
        MaterialPropertyBlock _block;

        /// <summary>How many measures it takes.</summary>
        public int Room => kind == Kind.Pot ? 8 : kind == Kind.Dish ? 8 : kind == Kind.Tin ? 10 : kind == Kind.Pan ? 6 : kind == Kind.Steamer ? 6 : kind == Kind.Bowl ? 5 : kind == Kind.Cup ? 4 : kind == Kind.Brewer ? 3
            : kind == Kind.Toaster ? 2 : kind == Kind.RiceCooker ? 6 : kind == Kind.Mixer ? 6 : kind == Kind.Mortar ? 5 : 6;
        /// <summary>A cup, a glass, a teapot, the coffee filter, the gourd: what is in it is a drink.</summary>
        public bool ForDrink => kind == Kind.Cup || kind == Kind.Brewer;
        public string Id => _placed != null ? _placed.catalogueId : null;
        public bool Cooks => kind == Kind.Pan || kind == Kind.Pot || kind == Kind.Dish || kind == Kind.Tin || kind == Kind.Steamer || kind == Kind.RiceCooker;
        /// <summary>The toaster, the mixer, the pilão: they make something, which is then served or poured from them (not eaten from them).</summary>
        public bool Prepares => kind == Kind.Toaster || kind == Kind.Mixer || kind == Kind.Mortar;
        /// <summary>Works in its own way when used (the toaster, the rice cooker, the mixer, the pilão).</summary>
        public bool Appliance => Prepares || kind == Kind.RiceCooker;
        /// <summary>A plate or a bowl: what is on it is eaten.</summary>
        public bool Dishware => kind == Kind.Plate || kind == Kind.Bowl;
        /// <summary>Sits on a ring (a pan, a pot, a roasting tin for gravy).</summary>
        public bool OnHob => kind == Kind.Pan || kind == Kind.Pot || kind == Kind.Tin;
        /// <summary>How many of the things in it take room (a splash of soy sauce doesn't).</summary>
        public int Full => S.bits.Count(b => { var i = Food.Get(b.id); return i == null || !i.Seasoning; });
        /// <summary>Had heat in the last moment (a lit ring under it, or the oven shut on it).</summary>
        public bool Hot => Time.time - _heatAt < 0.6f;
        public int LastBy => S.cookId;
        public string LastWho => S.cookName ?? (NetGame.Instance != null ? NetGame.Instance.playerName : "Player");

        void Awake() { All.Add(this); _placed = GetComponent<Placed>(); }
        void OnDestroy() { All.Remove(this); }

        void Measure()
        {
            _measured = true;
            Transform floor = null, rim = null;
            Transform cupRim = null;
            var cups = new List<(string name, Transform t)>();
            var slots = new List<(string name, Transform t)>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name.EndsWith("__at_floor")) floor = t;
                else if (t.name.EndsWith("__at_rim")) rim = t;
                else if (t.name.EndsWith("__at_cuprim")) cupRim = t;
                else if (t.name.Contains("__at_cup_")) cups.Add((t.name, t));
                else if (t.name.Contains("__at_slot_")) slots.Add((t.name, t));
                else if (t.name.EndsWith("__lever")) _lever = t;
                else if (t.name.EndsWith("__beater")) _beater = t;
                else if (t.name.EndsWith("__pestle")) _pestle = t;
            }
            // the toaster's slots (the top middle of each)
            _slots.Clear();
            foreach (var sl in slots.OrderBy(x => x.name, System.StringComparer.Ordinal)) _slots.Add(transform.InverseTransformPoint(sl.t.position));
            if (_lever != null) _leverRest = _lever.localPosition;
            if (_pestle != null) _pestleRest = _pestle.localPosition;
            if (_beater != null) _beaterRest = _beater.localRotation;
            // a set's own cups (a tea set's, the tray of little glasses): more hollows, all alike
            _cups.Clear();
            foreach (var cup in cups.OrderBy(x => x.name, System.StringComparer.Ordinal)) _cups.Add(transform.InverseTransformPoint(cup.t.position));
            if (floor != null && rim != null)
            {
                _floor = transform.InverseTransformPoint(floor.position);
                Vector3 r = transform.InverseTransformPoint(rim.position);
                _radius = Mathf.Max(0.03f, new Vector2(r.x - _floor.x, r.z - _floor.z).magnitude);
                _depth = Mathf.Max(0.006f, r.y - _floor.y);
                _cupRadius = _radius; _cupDepth = _depth;
                if (cupRim != null && _cups.Count > 0)
                {
                    Vector3 cr = transform.InverseTransformPoint(cupRim.position);
                    Vector3 nearest = _cups.OrderBy(p => new Vector2(p.x - cr.x, p.z - cr.z).sqrMagnitude).First();
                    _cupRadius = Mathf.Max(0.012f, new Vector2(cr.x - nearest.x, cr.z - nearest.z).magnitude);
                    _cupDepth = Mathf.Max(0.006f, cr.y - nearest.y);
                }
                return;
            }
            // (no marks on the model: go by its size)
            var mf = GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            var b = mf.sharedMesh.bounds;
            var c = transform.InverseTransformPoint(mf.transform.TransformPoint(b.center));
            _radius = Mathf.Min(b.extents.x, b.extents.z) * 0.8f;
            _depth = Mathf.Max(0.006f, b.size.y * (kind == Kind.Plate ? 0.3f : 0.8f));
            _floor = new Vector3(c.x, c.y + b.extents.y - _depth, c.z);
        }

        public Vector3 FloorPoint { get { if (!_measured) Measure(); return transform.TransformPoint(_floor); } }
        public float Radius { get { if (!_measured) Measure(); return _radius; } }

        /// <summary>Would something let go here land in it?</summary>
        public bool Catches(Vector3 world)
        {
            if (!_measured) Measure();
            Vector3 l = transform.InverseTransformPoint(world) - _floor;
            return new Vector2(l.x, l.z).magnitude < _radius * 1.05f && l.y > -0.03f && l.y < _depth + 0.14f;
        }

        // ------------------------------------------------------------------ heat (the game that decides calls this)

        /// <summary>A moment of heat from a ring ("fry", or "boil" if there is water in it) or the oven ("bake").</summary>
        public void Heat(float dt, bool oven)
        {
            var s = S;
            string method = oven ? "bake" : s.water > 0.03f ? "boil" : "fry";
            HeatAs(dt, method);
            // a steamer sat on a pot of boiling water steams what is in it
            if (method == "boil" && kind == Kind.Pot)
                foreach (var v in All)
                {
                    if (v == null || v == this || v.kind != Kind.Steamer || !v.gameObject.activeInHierarchy || v.Key == null) continue;
                    Vector3 d = v.transform.position - transform.position;
                    if (d.y < -0.02f || d.y > 0.4f || new Vector2(d.x, d.z).magnitude > 0.18f) continue;
                    v.HeatAs(dt, "steam");
                }
        }

        public static char Way(string method) => method == "boil" ? 'B' : method == "fry" ? 'F' : method == "bake" ? 'R' : method == "steam" ? 'S' : method == "soak" ? 'K' : '?';

        /// <summary>Heat by one way of cooking. Each piece keeps how it was cooked before: rice boiled and then fried is
        /// done twice over (its frying starts half way, being cooked already), and is fried rice.</summary>
        public void HeatAs(float dt, string method)
        {
            _heatAt = Time.time;
            var s = S;
            if (s.bits.Count == 0 && s.water <= 0) return;
            s.method = method;
            bool wet = method == "boil" || method == "steam" || method == "soak";
            bool oven = method == "bake";
            string way = Way(method).ToString(); float fire = World.Gifts.Fire(transform.position);      // (the Kiln's gift, if somebody at the stove carries it)
            int before = Food.Doneness(s);
            foreach (var b in s.bits)
            {
                var ing = Food.Get(b.id);
                if (ing == null) continue;
                b.rest = 0;
                if (b.m != way)
                {
                    // done one way and now cooked another: it remembers the first, and is half way there already
                    if (!string.IsNullOrEmpty(b.m) && b.cook >= 0.8f) { b.how = (b.how ?? "") + b.m; b.cook = Mathf.Min(b.cook, 0.55f); }
                    b.m = way;
                }
                if (method == "soak" && !ing.Soaks && ing.kind != "drink") continue;      // only what softens in hot water does
                float t = ing.seconds * (b.cut ? 1f : 1.6f) * (oven ? 1.5f : 1f);
                if (ing.Joint && oven) t = ing.seconds;                                            // a joint is timed whole
                if (ing.Seasoning) t = Mathf.Max(t, 8f);
                if (ing.needsWater && !wet && !b.Had('B') && !b.Had('S')) t *= 2.5f;                // raw rice in a pan mostly scorches
                if (method == "steam") t *= 1.2f;
                float rate = 1f / Mathf.Max(3f, t); if (b.cook < 1f) rate *= fire;
                if (b.cook >= 1f) rate *= 0.6f * (method == "fry" && s.sinceStir > 25f ? 1.8f : 1f) * (ing.Joint && s.bastes > 0 ? 0.7f : 1f);      // past done it heads for burnt; faster left unstirred
                b.cook += dt * rate;
                if (wet) b.cook = Mathf.Min(b.cook, 1.35f);                                         // nothing burns under water
                if (oven && ing.Joint && b.cook > 0.4f) s.juice = Mathf.Min(1f, s.juice + dt * 0.004f);      // the roast gives its juices to the tin
            }
            if (method == "boil") s.water = Mathf.Max(0f, s.water - dt / 220f);                     // it boils away in the end
            if (method == "fry") s.sinceStir += dt;
            if (method == "boil" || method == "fry") s.juice = Mathf.Max(0f, s.juice - dt / 400f);
            if (method == "soak") Kitchen.Soaked(Key); else Kitchen.Heated(Key);
            if (ForDrink || kind == Kind.Toaster) return;      // (the toaster says so when it pops up)
            int now = Food.Doneness(s);
            if (now != before || (!s.rang && now == 1 && Food.Body(s).All(b => b.cook >= 0.95f)))
            {
                if (now == 1 && !s.rang && Food.Body(s).All(b => b.cook >= 0.95f)) { s.rang = true; Kitchen.Moment("ready", Key, "The " + Food.DishName(s) + " is ready."); }
                else if (now == 2 && before != 2) Kitchen.Moment("burning", Key, "The " + Food.DishName(s).Replace("burnt ", "") + " is burning!");
            }
        }

        // ------------------------------------------------------------------ Use

        bool AtSink(out Sink sink)
        {
            sink = null;
            foreach (var s in Sink.All) if (s != null && s.isActiveAndEnabled && s.Near(transform.position)) { sink = s; return true; }
            return false;
        }

        /// <summary>What I am carrying, if it is a pan or pot with something in it to tip.</summary>
        static Vessel CarriedFull(out VesselState st)
        {
            st = null;
            var held = Hands.Instance != null ? Hands.Instance.Held : null;
            var v = held != null ? held.GetComponent<Vessel>() : null;
            if (v == null || v.Key == null) return null;
            st = v.S;
            if (st.bits.Count == 0 && st.water <= 0.02f && st.juice <= 0.05f) return null;
            return v;
        }

        bool HasJoint(VesselState s, out Bit joint)
        {
            joint = s.bits.FirstOrDefault(b => Food.Get(b.id)?.Joint == true);
            return joint != null;
        }

        public string Word(FirstPersonController me)
        {
            if (ForDrink) return DrinkWord(me);
            if (Appliance) return ApplianceWord(me);
            var held = HeldFood();
            if (held != null && held.Ing != null && (!held.Ing.Seasoning || Cooks || S.bits.Count > 0)) return held.Ing.form == "liquid" ? "pour" : "add";
            var s = S;
            var carried = CarriedFull(out var cs);
            if (carried != null && carried != this && carried.kind == Kind.Brewer) return null;
            if (carried != null && carried != this)
            {
                if (!Cooks) return cs.bits.Count > 0 ? "serve" : null;
                return cs.bits.Count == 0 ? "pour" : "tip";
            }
            if (s.bits.Count == 0)
            {
                if (s.water > 0.02f && AtSink(out _)) return "empty";
                if (s.dirty && AtSink(out _)) return "scrub";
                return null;
            }
            if (s.water > 0.02f && Cooks && kind != Kind.Steamer && AtSink(out _) && !Hot) return "drain";
            if (!Cooks) return "eat";
            if (HasJoint(s, out var j))
            {
                if (Hot) return "baste";
                if (!s.carved && j.cook >= 0.8f) return "carve";
                if (!s.carved) return null;
            }
            if (Hot && kind != Kind.Dish && kind != Kind.Steamer) return "stir";
            if (Hot) return null;
            return "serve";
        }

        string Name => Kitchen.Label(_placed != null ? _placed.catalogueId : null) ?? "pan";

        void Start()
        {
            if (_placed == null) _placed = GetComponent<Placed>();
            if (_placed != null && Kitchen.Label(_placed.catalogueId) != null) _placed.label = Kitchen.Label(_placed.catalogueId);
            if (ForDrink && Key != null) S.cup = _placed.catalogueId;
        }

        public void Use(FirstPersonController by)
        {
            if (ForDrink) { DrinkUse(by); return; }
            if (Appliance) { ApplianceUse(by); return; }
            var s = S;
            string key = Key;
            if (key == null) return;
            var held = HeldFood();
            if (held != null && held.Ing != null) { Kitchen.Do("add", new JObject { ["f"] = held.GetComponent<Placed>().key, ["k"] = key }); return; }
            var carried = CarriedFull(out var cs);
            if (carried != null && carried != this && carried.kind == Kind.Brewer) return;
            if (carried != null && carried != this)
            {
                if (!Cooks) { if (cs.bits.Count > 0) Kitchen.Do("serve", new JObject { ["k"] = carried.Key, ["to"] = key }); return; }
                Kitchen.Do("tipin", new JObject { ["k"] = carried.Key, ["to"] = key });
                return;
            }
            if (s.bits.Count == 0 && s.water > 0.02f && AtSink(out var basin)) { Kitchen.Do("tip", new JObject { ["k"] = key, ["to"] = basin.Key }); return; }
            if (s.bits.Count == 0)
            {
                if (s.dirty)
                {
                    if (AtSink(out var sink)) { Kitchen.Do("scrub", new JObject { ["k"] = key }); sink.Splash(); }
                    else Games.GamesHub.Hint("It's dirty. Take it to the sink to scrub it.", 3f);
                }
                return;
            }
            if (s.water > 0.02f && Cooks && kind != Kind.Steamer && !Hot && AtSink(out var drainAt)) { Kitchen.Do("drain", new JObject { ["k"] = key, ["to"] = drainAt.Key }); return; }
            if (!Cooks) { Kitchen.Do("bite", new JObject { ["k"] = key }); return; }
            if (HasJoint(s, out var joint))
            {
                if (Hot) { Kitchen.Do("baste", new JObject { ["k"] = key }); return; }
                if (!s.carved)
                {
                    if (joint.cook >= 0.8f) Kitchen.Do("carve", new JObject { ["k"] = key });
                    else Games.GamesHub.Hint("It isn't cooked yet: it goes in the oven.", 3f);
                    return;
                }
            }
            if (Hot && kind != Kind.Dish && kind != Kind.Steamer) { Kitchen.Do("stir", new JObject { ["k"] = key }); return; }
            if (Hot) return;
            var plate = Drinks.IsDrinkPot(s) ? CupNear(1.6f) ?? PlateNear() : PlateNear();
            if (plate == null) { Games.GamesHub.Hint(Drinks.IsDrinkPot(s) ? "Put a mug or a cup beside it to pour some out." : "Put a plate or bowl beside it to serve (or carry it to another pan to tip it in).", 3f); return; }
            Kitchen.Do("serve", new JObject { ["k"] = key, ["to"] = plate.Key });
        }

        /// <summary>The nearest plate or bowl that has room for another helping (an empty one first).</summary>
        Vessel PlateNear()
        {
            Vessel best = null;
            float bestD = float.MaxValue;
            foreach (var v in All)
            {
                if (v == null || v == this || !v.gameObject.activeInHierarchy || v.Key == null) continue;
                if (v.kind != Kind.Plate && v.kind != Kind.Bowl) continue;
                var st = v.S;
                if (st.dirty) continue;
                int helpings = st.portions != null && st.portions.Count > 0 ? st.portions.Count : st.bits.Count > 0 ? 1 : 0;
                if (helpings >= 5 || st.bites < st.bitesOf && st.bitesOf > 0 && st.bits.Count > 0 && st.bites < 5) continue;      // (being eaten)
                float d = (v.transform.position - transform.position).sqrMagnitude + (helpings > 0 ? 0.25f : 0f);
                if (d < 1.6f * 1.6f && d < bestD) { bestD = d; best = v; }
            }
            return best;
        }

        Avatars.AvatarBody _stirs; bool _stirRight; float _stirUp, _stirAt, _slide, _slideAt; Together.Moving.Spring _stirGo;
        /// <summary>Somebody stirs it: the spoon comes with their hand, goes round unhurried, and goes away with it.</summary>
        public void StirShow(Avatars.AvatarBody by = null)
        {
            bool on = Time.time < _stirUntil && _stirs != null && by == _stirs;
            if (!on)
            {
                _stirs = null;
                if (by != null && by.CanReach(FloorPoint)) { var free = by.FreeHand(true); if (free != null) { _stirs = by; _stirRight = free.Value; } }
            }
            _stirUntil = Time.time + (on ? 1.2f : 1.5f);
        }
        public void ScrubShow() { _scrubUntil = Time.time + 0.7f; }

        void Stirring(float dt)
        {
            if (_stirs != null && (_stirs.HandsBusy || !_stirs.CanReach(FloorPoint))) _stirs = null;
            bool on = Time.time < _stirUntil, held = _stirs != null;
            _stirUp = Mathf.MoveTowards(_stirUp, on && (!held || _stirs.Sent(_stirRight) > 0.35f) ? 1f : 0f, dt / 0.2f);
            _stirGo.To(on && _stirUp > 0.6f ? 4.4f : 0f, 1.6f, 1f, dt); _stirAt += _stirGo.x * dt;
            if (_spoon == null) return;
            bool seen = _stirUp > 0.01f; if (_spoon.gameObject.activeSelf != seen) _spoon.gameObject.SetActive(seen);
            if (!on && !seen) { _stirs = null; return; }
            // its end goes round on the floor of the pan, its handle leans towards whoever stirs and goes round less
            var q = held ? _stirs.Stands : transform.rotation; float sg = !held || _stirRight ? 1f : -1f, r = _radius * Mathf.Abs(transform.lossyScale.x);
            var round = new Vector3(Mathf.Cos(_stirAt), 0f, Mathf.Sin(_stirAt)); float k = Mathf.SmoothStep(0f, 1f, _stirUp);
            Vector3 low = FloorPoint + Vector3.up * (0.004f + 0.05f * (1f - k)) + round * (r * 0.45f), top = FloorPoint + q * new Vector3(0.07f * sg, 0.225f, -0.09f) + round * (r * 0.16f);
            var dir = (top - low).normalized;
            _spoon.SetPositionAndRotation(low, Quaternion.FromToRotation(Vector3.up, dir)); _spoon.localScale = Vector3.one * Mathf.Max(0.01f, k);
            if (held) { _stirs.Send(_stirRight, low + dir * 0.215f, 0.85f, null, dir); _stirs.Watch(FloorPoint); }
        }

        // ------------------------------------------------------------------ what is in it, shown

        string Signature(VesselState s)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var b in s.bits) sb.Append(b.id).Append(b.cut ? '+' : '-').Append(b.m).Append(b.p);
            sb.Append(s.carved ? 'c' : '_').Append(s.portions != null ? s.portions.Count : 0);
            if (ForDrink) sb.Append('~').Append(Mathf.RoundToInt(s.water * 8f)).Append(s.warm > 0 ? 'h' : 'c');
            if (Appliance) sb.Append('^').Append(Toasting ? 't' : '_').Append(s.water > 0.02f ? Mathf.RoundToInt(s.water * 4f) : 0);
            if (Dishware && s.bits.Count > 0) sb.Append('=').Append(s.dish);
            sb.Append('|').Append(s.water > 0.02f ? 'w' : '_').Append(s.stirs > 0 ? 's' : '_').Append(s.dirty ? 'd' : '_').Append(s.method).Append(s.bitesOf).Append('/').Append(s.bites);
            return sb.ToString();
        }

        void Update()
        {
            using var tookHere = Hitches.Took("pots and cups");
            if (NetGame.Headless) return;
            var s = S;
            string sig = Signature(s);
            if (sig != _shown) { _shown = sig; Rebuild(s); _tintAt = 0; }
            if (_food != null && Time.time > _tintAt) { _tintAt = Time.time + 0.3f; Tint(s); }
            Stirring(Time.deltaTime);
            // what is on a plate being scrubbed slides about a little under the hand, slowly
            if (_food != null && (Time.time < _scrubUntil || _slide > 0f))
            {
                _slide = Mathf.MoveTowards(_slide, Time.time < _scrubUntil ? 1f : 0f, Time.deltaTime / 0.35f); _slideAt += Time.deltaTime * 5.2f;
                _food.localPosition = new Vector3(Mathf.Sin(_slideAt), 0f, Mathf.Cos(_slideAt) * 0.7f) * (0.005f * Mathf.SmoothStep(0f, 1f, _slide));
            }
            if (Appliance) Animate(s);
            // steam off what is hot, smoke off what burns, and the sound of the pan (not shut in the microwave)
            if (Hot && (s.bits.Count > 0 || s.water > 0.02f) && !InMicrowave)
            {
                bool burning = s.bits.Any(b => b.cook >= 1.6f);
                _steamOwed += Time.deltaTime * (burning ? 9f : s.method == "soak" ? (ForDrink ? 1.2f : 2.5f) : kind == Kind.Toaster ? 1.5f : s.water > 0.02f ? 6f : 3.5f);
                while (_steamOwed >= 1f)
                {
                    _steamOwed -= 1f;
                    // (the rice cooker lets its steam out of the vent on its lid; the toaster out of its slots)
                    Vector3 at = kind == Kind.RiceCooker || kind == Kind.Toaster ? TopPoint() + new Vector3(Random.Range(-0.02f, 0.02f), 0, Random.Range(-0.02f, 0.02f))
                        : FloorPoint + new Vector3(Random.Range(-1f, 1f), 0, Random.Range(-1f, 1f)) * _radius * 0.6f + Vector3.up * _depth * 0.6f;
                    Steam.Puff(at, burning);
                }
                if (Time.time > _sizzleAt && s.method != "soak" && kind != Kind.Toaster)
                {
                    _sizzleAt = Time.time + Random.Range(0.5f, 0.8f);
                    Games.Sounds.Play(s.method == "boil" ? "bubble" : "sizzle", FloorPoint, s.method == "bake" ? 0.05f : kind == Kind.RiceCooker ? 0.1f : 0.22f);
                }
            }
        }

        static float Hash(int seed, int n) { unchecked { uint h = (uint)(seed * 374761393 + n * 668265263); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0x1000000; } }

        Renderer Piece(string shape, Vector3 local, Vector3 scale, float yaw, int bit, float melt = 0, float tilt = 0)
        {
            var go = new GameObject(shape);
            go.transform.SetParent(_food, false);
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.Euler(tilt, yaw, 0);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = Shapes.Mesh(shape);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Shapes.Material();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (bit >= -1) _pieces.Add((r, bit, melt));
            return r;
        }

        void Rebuild(VesselState s)
        {
            if (!_measured) Measure();
            if (_food != null) Destroy(_food.gameObject);
            _pieces.Clear(); _liquids.Clear(); _cakes.Clear(); _blends.Clear(); _spoon = null; EatWith = null;
            var holder = new GameObject("Food");
            _food = holder.transform;
            _food.SetParent(transform, false);
            if (ForDrink) { RebuildDrink(s); return; }
            if (kind == Kind.Toaster) { RebuildToaster(s); return; }
            int seed = (Key ?? name).GetHashCode();
            float left = s.bitesOf > 0 ? Mathf.Clamp01(s.bites / (float)s.bitesOf) : 1f;
            // a set of bowls shows what was served in each of its bowls
            if (Dishware && _cups.Count > 0)
                for (int h = 0; h < _cups.Count; h++) Contents(s, _cups[h], _cupRadius, _cupDepth, seed + h * 7919, left);
            else Contents(s, _floor, _radius, _depth, seed, left);
            if (Dishware) LayCutlery(s);
            MakeSpoon();
        }

        /// <summary>What is in one hollow (a pan, a plate, one bowl of a set): its floor, its radius and depth.</summary>
        void Contents(VesselState s, Vector3 _floor, float _radius, float _depth, int seed, float left)
        {
            bool plate = !Cooks && !Prepares;
            float R = _radius * (plate ? 0.62f : 0.82f);

            if (s.bits.Count == 0)
            {
                if (s.dirty)
                {
                    // what is left on a dirty plate: smears and crumbs
                    for (int i = 0; i < 7; i++)
                    {
                        float a = Hash(seed, i) * Mathf.PI * 2f, d = Mathf.Sqrt(Hash(seed, i + 40)) * R;
                        var r = Piece("smear", _floor + new Vector3(Mathf.Cos(a) * d, 0.0015f, Mathf.Sin(a) * d), new Vector3(1, 1, 1) * Mathf.Lerp(0.6f, 1.3f, Hash(seed, i + 80)), Hash(seed, i + 9) * 360f, -2);
                        Paint(r, Color.Lerp(new Color(0.55f, 0.36f, 0.2f), new Color(0.85f, 0.7f, 0.45f), Hash(seed, i + 5)));
                    }
                }
                else if (s.water > 0.02f) Liquid(_floor, _radius, _depth, 0.55f);
                return;
            }

            // mixed in the mixer or pounded in the pilão: one batter, cream or paste
            if (Blended(s))
            {
                bool runny = s.bits.Any(b => { var i = Food.Get(b.id); return i != null && (i.form == "liquid" || i.form == "egg"); }) && s.bits.Any(b => Food.Get(b.id)?.form == "powder");
                if (runny || s.water > 0.05f) { Liquid(_floor, _radius, _depth, Mathf.Clamp(0.25f + 0.07f * s.bits.Count, 0.3f, 0.75f) * left); _blends.Add(_liquids[_liquids.Count - 1]); _liquids.RemoveAt(_liquids.Count - 1); }
                else _blends.Add(Piece("mound", _floor + Vector3.up * 0.002f, new Vector3(R * 0.85f / 0.05f, Mathf.Lerp(0.5f, 1.1f, Mathf.Clamp01(s.bits.Count / 5f)) * Mathf.Max(0.3f, left), R * 0.85f / 0.05f), 0, -1));
                return;
            }

            var ings = s.bits.Select(b => Food.Get(b.id)).ToList();
            bool anyWet = s.water > 0.02f || ings.Any(i => i != null && (i.form == "liquid" || i.form == "egg" && s.stirs > 0));
            bool batter = ings.Any(i => i != null && i.form == "powder") && (anyWet || ings.Any(i => i != null && (i.form == "egg" || i.id == "butter")));
            bool cake = batter && ings.Any(i => i != null && i.id == "flour") && (s.method == "bake" || kind == Kind.Dish);
            float top = 0.003f;      // where things sit, above the floor

            if (cake)
            {
                float mean = s.bits.Average(b => b.cook);
                bool rises = ings.Any(i => i != null && (i.id == "egg" || i.id == "sugar"));
                float h = Mathf.Max(0.012f, (plate ? 0.05f : _depth) * Mathf.Lerp(0.4f, 0.95f, Mathf.Clamp01(mean)) * (rises ? 1f : 0.4f));
                if (plate)
                {
                    // a slice (or what is left of it)
                    var r = Piece("wedge", _floor + new Vector3(0, 0.002f, 0), new Vector3(1, h / 0.05f, 1) * Mathf.Lerp(0.5f, 1f, left), Hash(seed, 3) * 360f, -1);
                    _cakes.Add(r);
                }
                else
                {
                    var r = Piece("cake", _floor + new Vector3(0, 0.002f, 0), new Vector3(_radius * 0.93f / 0.1f, h / 0.05f, _radius * 0.93f / 0.1f), 0, -1);
                    _cakes.Add(r);
                }
                top = h + 0.002f;
            }
            else if (anyWet || batter)
            {
                float fill = plate ? 0.45f : Mathf.Clamp(0.2f + 0.08f * s.bits.Count + s.water * 0.35f, 0.2f, 0.85f);
                Liquid(_floor, _radius, _depth, fill * left);
                top = Mathf.Max(0.002f, _depth * fill * left - 0.006f);
            }

            for (int bi = 0; bi < s.bits.Count; bi++)
            {
                var b = s.bits[bi];
                var ing = ings[bi];
                if (ing == null) continue;
                if (ing.form == "liquid") continue;                                   // in the liquid
                if ((cake || batter) && (ing.form == "powder" || ing.form == "egg" || ing.id == "butter" || ing.id == "sugar")) continue;      // in the batter
                int n; string shape; Vector3 size; float melt = 0;
                bool carvedJoint = ing.form == "whole" && (b.cut || s.carved);
                switch (ing.form)
                {
                    case "strand" when ing.kind == "noodle": shape = "nest"; n = plate ? 1 : 2; size = Vector3.one * Mathf.Clamp(R * 1.1f / 0.1f, 0.5f, 1.6f); break;
                    case "strand": shape = "strand"; n = plate ? 9 : 12; size = Vector3.one; break;
                    case "leaf": shape = b.cut || b.cook > 0.3f ? "leaf" : null; n = shape != null ? 6 : 1; size = Vector3.one; break;
                    case "pea": shape = "pea"; n = plate ? 7 : 10; size = Vector3.one; break;
                    case "herb": shape = "flecks"; n = 1; size = Vector3.one * Mathf.Clamp(R / 0.06f, 0.5f, 1.4f); break;
                    case "sauce": shape = "smear"; n = 3; size = Vector3.one * 1.6f; break;
                    case "dumpling": shape = ing.id == "bao_buns" ? "bun" : "dumpling"; n = plate ? 3 : 4; size = Vector3.one; break;
                    case "whole" when carvedJoint: shape = "carved"; n = plate ? 3 : 5; size = Vector3.one; break;
                    case "whole": shape = null; n = 1; size = Vector3.one; break;
                    case "grain": shape = "mound"; n = 1; size = new Vector3(R * 0.75f / 0.05f, 1f, R * 0.75f / 0.05f); break;
                    case "powder": shape = "mound"; n = 1; size = new Vector3(0.7f, 0.6f, 0.7f); break;
                    case "egg": shape = s.stirs > 0 ? "blob" : "egg_white"; n = s.stirs > 0 ? 5 : 1; size = Vector3.one; break;
                    case "melt": shape = "dice"; n = 5; size = Vector3.one * 1.1f; melt = 1; break;
                    case "slice": shape = b.cut ? "strip" : "slab"; n = b.cut ? 5 : 1; size = Vector3.one; break;
                    default: shape = b.cut ? (bi % 2 == 0 ? "dice" : "slice") : null; n = b.cut ? 7 : 1; size = Vector3.one; break;
                }
                if (ing.id == "prawns") { shape = "prawn"; n = plate ? 4 : 6; size = Vector3.one; }
                else if (ing.id == "christmas_pudding") { shape = "pudding"; n = 1; size = Vector3.one * (plate ? 0.7f : 1f); }
                else if (ing.form == "slice" && Dishes.InGroup("bread", ing.id)) { shape = "breadslice"; n = 1; size = Vector3.one * Mathf.Clamp(R / 0.07f, 0.6f, 1f); }      // (a slice of bread or toast, lying flat)
                else if ((ing.id == "potato" || ing.id == "roast_potatoes_frozen") && b.cut && b.m == "R") { shape = "roastie"; n = plate ? 4 : 6; size = Vector3.one; }
                if (plate) n = Mathf.Max(1, Mathf.CeilToInt(n * 0.7f));
                int show = Mathf.Max(left > 0 ? 1 : 0, Mathf.CeilToInt(n * left));
                int helpings = s.portions != null ? s.portions.Count : 0;
                for (int k = 0; k < show; k++)
                {
                    int h = bi * 31 + k * 7;
                    float a = Hash(seed, h) * Mathf.PI * 2f, d = Mathf.Sqrt(Hash(seed, h + 1)) * R * (n == 1 ? 0.45f : 1f);
                    if (plate && helpings > 1)
                    {
                        // each helping in its own part of the plate
                        int p = Mathf.Clamp(b.p, 0, helpings - 1);
                        a = (p + 0.15f + 0.7f * Hash(seed, h)) / helpings * Mathf.PI * 2f;
                        d = Mathf.Lerp(0.3f, 0.92f, Mathf.Sqrt(Hash(seed, h + 1))) * R;
                    }
                    var at = _floor + new Vector3(Mathf.Cos(a) * d, top + (k % 3) * 0.004f, Mathf.Sin(a) * d);
                    if (shape == null)
                    {
                        // a whole one, as it came
                        var whole = Shapes.Whole(ing.id, _food);
                        if (whole != null)
                        {
                            whole.transform.localPosition = at;
                            whole.transform.localRotation = Quaternion.Euler(0, Hash(seed, h + 2) * 360f, 0);
                            foreach (var r in whole.GetComponentsInChildren<Renderer>()) _pieces.Add((r, -10 - bi, 0));
                            continue;
                        }
                        shape = "dice"; size = Vector3.one * 3f;
                    }
                    var pr = Piece(shape, at, size * Mathf.Lerp(0.85f, 1.15f, Hash(seed, h + 3)), Hash(seed, h + 2) * 360f, bi, melt, shape == "strand" ? Hash(seed, h + 4) * 30f - 15f : 0);
                    if (shape == "egg_white")
                    {
                        Paint(pr, Color.Lerp(new Color(1f, 1f, 0.97f, 1f), new Color(0.98f, 0.95f, 0.85f), 0.2f));
                        _pieces[_pieces.Count - 1] = (pr, -3 - bi, 0);      // the white sets, then browns at the edge
                        var yolk = Piece("yolk", at + new Vector3(0.004f, 0.004f, 0.002f), Vector3.one, 0, -2);
                        Paint(yolk, new Color(1f, 0.72f, 0.12f));
                    }
                }
            }
        }

        void MakeSpoon()
        {
            if (kind != Kind.Pan && kind != Kind.Pot) return;
            var r = Piece("spoon", _floor, Vector3.one, 0, -2);
            Paint(r, new Color(0.78f, 0.6f, 0.4f));
            _spoon = r.transform;
            _spoon.gameObject.SetActive(false);
        }

        void Liquid(Vector3 floor, float radius, float depth, float fill)
        {
            float y = Mathf.Max(0.0015f, depth * fill);
            float rad = radius * Mathf.Lerp(Cooks || Prepares ? 0.9f : 0.6f, 0.98f, fill);
            _liquids.Add(Piece("liquid", floor + new Vector3(0, y, 0), new Vector3(rad / 0.1f, 1f, rad / 0.1f), 0, -1));
        }

        void Paint(Renderer r, Color c)
        {
            if (_block == null) _block = new MaterialPropertyBlock();
            r.GetPropertyBlock(_block);
            _block.SetColor("_BaseColor", c);
            r.SetPropertyBlock(_block);
        }

        void Tint(VesselState s)
        {
            if (ForDrink) { TintDrink(s); return; }
            Color mix = Color.black; int nMix = 0;
            foreach (var b in s.bits) { var i = Food.Get(b.id); if (i != null) { mix += Food.Shade(i, b.cook); nMix++; } }
            if (nMix > 0) mix /= nMix;
            foreach (var (r, bit, melt) in _pieces)
            {
                if (r == null) continue;
                if (bit <= -10)
                {
                    // a whole thing in the pan: its own colours, darkening as it cooks
                    int bi = -10 - bit;
                    if (bi >= s.bits.Count) continue;
                    float c = s.bits[bi].cook;
                    // (each of its materials keeps its own colour: a tomato's stalk stays green until it all goes black)
                    var mats = r.sharedMaterials;
                    if (_block == null) _block = new MaterialPropertyBlock();
                    for (int mi = 0; mi < mats.Length; mi++)
                    {
                        Color baseC = mats[mi] != null && mats[mi].HasProperty("_BaseColor") ? mats[mi].GetColor("_BaseColor") : Color.white;
                        r.GetPropertyBlock(_block, mi);
                        _block.SetColor("_BaseColor", Color.Lerp(Color.Lerp(baseC, baseC * 0.82f, Mathf.Clamp01(c)), Food.Burnt, Mathf.Clamp01((c - 1.1f) / 0.6f)));
                        r.SetPropertyBlock(_block, mi);
                    }
                    continue;
                }
                if (bit <= -3)
                {
                    int bi = -3 - bit;
                    if (bi >= s.bits.Count) continue;
                    float c = s.bits[bi].cook;
                    Paint(r, Color.Lerp(Color.Lerp(new Color(0.96f, 0.95f, 0.88f, 1f), Color.white, Mathf.Clamp01(c * 2f)), Food.Burnt, Mathf.Clamp01((c - 1.2f) / 0.6f)));
                    continue;
                }
                if (bit < 0 || bit >= s.bits.Count) continue;
                var ing = Food.Get(s.bits[bit].id);
                if (ing == null) continue;
                float cook = s.bits[bit].cook;
                Paint(r, Food.Shade(ing, cook));
                if (melt > 0)
                {
                    float m = Mathf.Clamp01(cook * 1.5f);
                    var sc = r.transform.localScale;
                    float w = Mathf.Lerp(1.1f, 2.2f, m);
                    r.transform.localScale = new Vector3(w, Mathf.Lerp(1.1f, 0.25f, m), w);
                }
            }
            if (_liquids.Count > 0)
            {
                Color baseC = new Color(0.78f, 0.89f, 0.95f);
                var wet = s.bits.Select(b => (b, i: Food.Get(b.id))).Where(x => x.i != null && (x.i.form == "liquid" || x.i.form == "powder" || x.i.form == "egg" || x.i.form == "melt")).ToList();
                if (wet.Count > 0 && s.water <= 0.02f) { baseC = Color.black; foreach (var x in wet) baseC += Food.Shade(x.i, x.b.cook); baseC /= wet.Count; }
                float mean = nMix > 0 ? s.bits.Average(b => b.cook) : 0;
                foreach (var l in _liquids) if (l != null) Paint(l, nMix > 0 ? Color.Lerp(baseC, mix, Mathf.Clamp01(mean) * (s.water > 0.02f ? 0.55f : 0.35f)) : baseC);
            }
            if (_cakes.Count > 0 && nMix > 0)
            {
                var inIt = s.bits.Select(b => (b, i: Food.Get(b.id))).Where(x => x.i != null && (x.i.form == "powder" || x.i.form == "melt" || x.i.form == "egg" || x.i.kind == "fruit")).ToList();
                Color c = Color.black; foreach (var x in inIt) c += x.i.id == "chocolate" ? x.i.raw * 2f : x.i.raw; c /= Mathf.Max(1, inIt.Count + inIt.Count(x => x.i.id == "chocolate"));
                float mean = s.bits.Average(b => b.cook);
                Color baked = Color.Lerp(c, c * new Color(0.86f, 0.66f, 0.42f), Mathf.Clamp01(mean));
                foreach (var k in _cakes) if (k != null) Paint(k, Color.Lerp(baked, Food.Burnt, Mathf.Clamp01((mean - 1.2f) / 0.6f)));
            }
            // a batter, a cream, a paste: the colour of what went into it (chocolate darkens it more than its share)
            if (_blends.Count > 0 && nMix > 0)
            {
                Color c = Color.black; float w = 0;
                foreach (var b in s.bits)
                {
                    var i = Food.Get(b.id);
                    if (i == null) continue;
                    float weight = i.id == "chocolate" || i.id == "cocoa" ? 2.5f : i.Seasoning && i.form == "herb" ? 0.3f : 1f;
                    c += Food.Shade(i, b.cook) * weight; w += weight;
                }
                if (w > 0) foreach (var r in _blends) if (r != null) Paint(r, c / w);
            }
        }
    }

    /// <summary>The little shapes food is shown with (modelled in Blender as the "cook_kit": dice, slices, strips,
    /// strands of pasta, a mound of rice, an egg, a spoon, a knife, a flame...), and one material they share.</summary>
    public static class Shapes
    {
        static readonly Dictionary<string, Mesh> _meshes = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, GameObject> _wholes = new Dictionary<string, GameObject>();
        static Material _mat, _glow;
        static bool _loaded;

        static void Load()
        {
            _loaded = true;
            var kit = Resources.Load<GameObject>("Catalogue/cook_kit");
            if (kit == null) { Debug.LogWarning("[Cook] the kit of food shapes isn't in the catalog: plain shapes stand in"); return; }
            foreach (var mf in kit.GetComponentsInChildren<MeshFilter>(true))
            {
                int cut = mf.name.IndexOf("__", System.StringComparison.Ordinal);
                if (cut >= 0 && mf.sharedMesh != null) _meshes[mf.name.Substring(cut + 2)] = mf.sharedMesh;
            }
        }

        static Mesh Primitive(PrimitiveType type, Vector3 scale, Vector3 offset)
        {
            var temp = GameObject.CreatePrimitive(type);
            var src = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(temp);
            var m = new Mesh { name = "stand-in" };
            m.vertices = src.vertices.Select(v => Vector3.Scale(v, scale) + offset).ToArray();
            m.normals = src.normals; m.triangles = src.triangles;
            m.RecalculateBounds();
            return m;
        }

        public static Mesh Mesh(string shape)
        {
            if (!_loaded) Load();
            if (_meshes.TryGetValue(shape, out var m)) return m;
            switch (shape)
            {
                case "dice": m = Primitive(PrimitiveType.Cube, Vector3.one * 0.013f, Vector3.up * 0.0065f); break;
                case "slice": m = Primitive(PrimitiveType.Cylinder, new Vector3(0.026f, 0.003f, 0.026f), Vector3.up * 0.003f); break;
                case "strip": m = Primitive(PrimitiveType.Cube, new Vector3(0.036f, 0.007f, 0.012f), Vector3.up * 0.0035f); break;
                case "slab": m = Primitive(PrimitiveType.Cube, new Vector3(0.09f, 0.012f, 0.07f), Vector3.up * 0.006f); break;
                case "strand": m = Primitive(PrimitiveType.Capsule, new Vector3(0.008f, 0.018f, 0.008f), Vector3.up * 0.004f); break;
                case "mound": m = Primitive(PrimitiveType.Sphere, new Vector3(0.1f, 0.04f, 0.1f), Vector3.zero); break;
                case "blob": m = Primitive(PrimitiveType.Sphere, new Vector3(0.022f, 0.012f, 0.018f), Vector3.up * 0.006f); break;
                case "egg_white": m = Primitive(PrimitiveType.Cylinder, new Vector3(0.085f, 0.002f, 0.075f), Vector3.up * 0.002f); break;
                case "yolk": m = Primitive(PrimitiveType.Sphere, new Vector3(0.03f, 0.014f, 0.03f), Vector3.up * 0.004f); break;
                case "liquid": m = Primitive(PrimitiveType.Cylinder, new Vector3(0.2f, 0.0005f, 0.2f), Vector3.zero); break;
                case "cake": m = Primitive(PrimitiveType.Cylinder, new Vector3(0.2f, 0.025f, 0.2f), Vector3.up * 0.025f); break;
                case "wedge": m = Primitive(PrimitiveType.Cube, new Vector3(0.06f, 0.05f, 0.09f), Vector3.up * 0.025f); break;
                case "smear": m = Primitive(PrimitiveType.Cylinder, new Vector3(0.02f, 0.0004f, 0.012f), Vector3.zero); break;
                case "spoon": m = Primitive(PrimitiveType.Cylinder, new Vector3(0.012f, 0.13f, 0.012f), Vector3.up * 0.13f); break;
                case "knife": m = Primitive(PrimitiveType.Cube, new Vector3(0.2f, 0.03f, 0.003f), Vector3.up * 0.015f); break;
                case "flame": m = Primitive(PrimitiveType.Sphere, new Vector3(0.012f, 0.03f, 0.012f), Vector3.up * 0.012f); break;
                case "stream": m = Primitive(PrimitiveType.Cylinder, new Vector3(0.012f, 0.5f, 0.012f), Vector3.down * 0.5f); break;
                case "leaf": m = Primitive(PrimitiveType.Cylinder, new Vector3(0.04f, 0.0012f, 0.03f), Vector3.up * 0.0012f); break;
                case "pea": m = Primitive(PrimitiveType.Sphere, Vector3.one * 0.012f, Vector3.up * 0.006f); break;
                case "dumpling": m = Primitive(PrimitiveType.Sphere, new Vector3(0.05f, 0.022f, 0.03f), Vector3.up * 0.011f); break;
                case "bun": m = Primitive(PrimitiveType.Sphere, new Vector3(0.06f, 0.04f, 0.06f), Vector3.up * 0.02f); break;
                case "flecks": m = Primitive(PrimitiveType.Cylinder, new Vector3(0.06f, 0.0004f, 0.06f), Vector3.up * 0.0004f); break;
                case "nest": m = Primitive(PrimitiveType.Sphere, new Vector3(0.1f, 0.03f, 0.1f), Vector3.up * 0.012f); break;
                case "carved": m = Primitive(PrimitiveType.Cube, new Vector3(0.09f, 0.008f, 0.06f), Vector3.up * 0.004f); break;
                case "prawn": m = Primitive(PrimitiveType.Capsule, new Vector3(0.015f, 0.025f, 0.015f), Vector3.up * 0.008f); break;
                case "roastie": m = Primitive(PrimitiveType.Cube, Vector3.one * 0.04f, Vector3.up * 0.02f); break;
                case "pudding": m = Primitive(PrimitiveType.Sphere, new Vector3(0.12f, 0.1f, 0.12f), Vector3.zero); break;
                case "teabag": m = Primitive(PrimitiveType.Cube, new Vector3(0.042f, 0.005f, 0.05f), Vector3.up * 0.0025f); break;
                case "toastslice": m = Primitive(PrimitiveType.Cube, new Vector3(0.012f, 0.1f, 0.112f), Vector3.up * 0.05f); break;
                case "breadslice": m = Primitive(PrimitiveType.Cube, new Vector3(0.1f, 0.012f, 0.112f), Vector3.up * 0.006f); break;
                default: m = Primitive(PrimitiveType.Cube, Vector3.one * 0.02f, Vector3.up * 0.01f); break;
            }
            _meshes[shape] = m;
            return m;
        }

        /// <summary>Opaque, plain, coloured per piece (set "_BaseColor" on the renderer).</summary>
        public static Material Material()
        {
            if (_mat != null) return _mat;
            _mat = new Material(Shader.Find("Together/Painted") ?? Shader.Find("Universal Render Pipeline/Lit")) { name = "Food" };
            if (_mat.HasProperty("_Paint")) _mat.SetFloat("_Paint", 0f);
            if (_mat.HasProperty("_Smoothness")) _mat.SetFloat("_Smoothness", 0.35f);
            _mat.enableInstancing = true;
            return _mat;
        }

        /// <summary>For flames and running water: lit from within.</summary>
        public static Material Glow(Color c)
        {
            var m = new Material(Shader.Find("Together/Painted") ?? Shader.Find("Universal Render Pipeline/Lit")) { name = "Glow" };
            if (m.HasProperty("_Paint")) m.SetFloat("_Paint", 0f);
            m.SetColor("_BaseColor", c);
            if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 2.2f); }
            return m;
        }

        /// <summary>A copy of an ingredient's own model, with nothing on it but its looks (to lie whole in a pan).</summary>
        public static GameObject Whole(string ingredient, Transform parent) => Copy("food_" + ingredient, parent);

        /// <summary>A copy of a catalogue thing's model with nothing on it but its looks (a whole tomato in a pan, the
        /// knife and fork laid by a plate).</summary>
        public static GameObject Copy(string catalogueId, Transform parent)
        {
            if (!_wholes.TryGetValue(catalogueId, out var prefab)) _wholes[catalogueId] = prefab = Resources.Load<GameObject>("Catalogue/" + catalogueId);
            if (prefab == null) return null;
            string ingredient = catalogueId;
            var go = Object.Instantiate(prefab, parent, false);
            go.name = "whole " + ingredient;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            foreach (var m in go.GetComponentsInChildren<MonoBehaviour>(true)) Object.Destroy(m);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }

    /// <summary>Steam off a hot pan, smoke off a burning one: a handful of soft puffs that rise and thin out (drawn with
    /// the smoke machine's own shader).</summary>
    public static class Steam
    {
        struct P { public Vector3 pos, vel; public float age, life, seed, size; public bool dark; }
        static readonly List<P> _puffs = new List<P>();
        static Mesh _mesh;
        static readonly List<Vector3> _v = new List<Vector3>();
        static readonly List<Color> _c = new List<Color>();
        static readonly List<Vector2> _uv = new List<Vector2>(), _uv1 = new List<Vector2>();
        static readonly List<int> _i = new List<int>();

        public static void Puff(Vector3 at, bool dark)
        {
            if (_puffs.Count > 160) return;
            _puffs.Add(new P { pos = at, vel = new Vector3(Random.Range(-0.03f, 0.03f), Random.Range(0.22f, 0.4f), Random.Range(-0.03f, 0.03f)), life = dark ? 3.2f : 1.8f, seed = Random.value * 10f, size = Random.Range(0.05f, 0.09f), dark = dark });
        }

        public static void Draw()
        {
            if (_puffs.Count == 0 || NetGame.Headless) return;
            var cam = Camera.main;
            var mat = Games.SmokeMachine.SmokeMaterial();
            float dt = Time.deltaTime;
            for (int i = _puffs.Count - 1; i >= 0; i--)
            {
                var p = _puffs[i];
                p.age += dt;
                if (p.age >= p.life) { _puffs.RemoveAt(i); continue; }
                p.pos += p.vel * dt;
                p.vel *= Mathf.Exp(-dt * 0.5f);
                _puffs[i] = p;
            }
            if (cam == null || mat == null || _puffs.Count == 0) return;
            if (_mesh == null) { _mesh = new Mesh { name = "Steam" }; _mesh.MarkDynamic(); }
            _v.Clear(); _c.Clear(); _uv.Clear(); _uv1.Clear(); _i.Clear();
            var right = cam.transform.right; var up = cam.transform.up;
            Vector3 mid = Vector3.zero;
            foreach (var p in _puffs)
            {
                float k = p.age / p.life;
                float size = p.size * Mathf.Lerp(0.7f, p.dark ? 3.2f : 2.2f, k);
                float a = Mathf.Clamp01(p.age / 0.25f) * (1f - k) * (p.dark ? 0.5f : 0.28f);
                var rx = right * size; var ry = up * size;
                int b = _v.Count;
                _v.Add(p.pos - rx - ry); _v.Add(p.pos + rx - ry); _v.Add(p.pos + rx + ry); _v.Add(p.pos - rx + ry);
                _uv.Add(new Vector2(-1, -1)); _uv.Add(new Vector2(1, -1)); _uv.Add(new Vector2(1, 1)); _uv.Add(new Vector2(-1, 1));
                var info = new Vector2(p.seed, size);
                _uv1.Add(info); _uv1.Add(info); _uv1.Add(info); _uv1.Add(info);
                var cc = p.dark ? new Color(0.16f, 0.15f, 0.15f, a) : new Color(0.96f, 0.96f, 0.96f, a);
                _c.Add(cc); _c.Add(cc); _c.Add(cc); _c.Add(cc);
                _i.Add(b); _i.Add(b + 1); _i.Add(b + 2); _i.Add(b); _i.Add(b + 2); _i.Add(b + 3);
                mid += p.pos;
            }
            mid /= _puffs.Count;
            _mesh.Clear();
            _mesh.SetVertices(_v); _mesh.SetColors(_c); _mesh.SetUVs(0, _uv); _mesh.SetUVs(1, _uv1); _mesh.SetTriangles(_i, 0, false);
            var big = new Bounds(mid, Vector3.one * 60f);
            _mesh.bounds = big;
            Graphics.RenderMesh(new RenderParams(mat) { worldBounds = big }, _mesh, 0, Matrix4x4.identity);
        }
    }
}
