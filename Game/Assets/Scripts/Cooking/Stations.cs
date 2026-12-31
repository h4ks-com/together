using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>An ingredient: a tomato, a bag of pasta, a pile of chopped onion. Use puts it in the pan, pot, dish,
    /// plate or bowl beside it; on a chopping board, chops it; otherwise, if it can be eaten as it is, takes a bite.</summary>
    public class FoodItem : MonoBehaviour, IUsable, IWorded
    {
        Placed _p;
        public Ingredient Ing => _p != null ? Food.Get(_p.catalogueId) : null;
        public bool Chopped => _p != null && Food.IsChopped(_p.catalogueId);

        void Start()
        {
            _p = GetComponent<Placed>();
            var ing = Ing;
            if (_p == null || ing == null) return;
            _p.label = Kitchen.Label(_p.catalogueId) ?? _p.label;
            if (ing.id == Kitchen.Grower && !Chopped)      // a moonring's gills and rings glow
                foreach (var r in GetComponentsInChildren<Renderer>())
                    foreach (var m in r.materials)
                        if (m.name.Contains("gill") || m.name.Contains("ring_ring")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(1f, 0.74f, 0.28f) * (m.name.Contains("gill") ? 1.6f : 0.5f)); }
            if (Chopped)
            {
                // the pile takes the colour of what was chopped
                var block = new MaterialPropertyBlock();
                foreach (var r in GetComponentsInChildren<Renderer>()) { r.GetPropertyBlock(block); block.SetColor("_BaseColor", ing.raw); r.SetPropertyBlock(block); }
            }
        }

        /// <summary>The pan, plate, cup or teapot this would go in: drinks and what goes in them prefer a cup or a
        /// teapot; nothing else goes in one.</summary>
        Vessel VesselNear()
        {
            Vessel best = null;
            float bestD = 0.75f * 0.75f;
            Vector3 me = transform.position;
            var ing = Ing;
            bool cupThing = Drinks.GoesInCup(ing);
            foreach (var v in Vessel.All)
            {
                if (v == null || !v.gameObject.activeInHierarchy || v.Key == null) continue;
                if (v.ForDrink && !cupThing) continue;
                if (v.ForDrink && v.kind == Vessel.Kind.Brewer && Drinks.RefuseInBrewer(ing, v.Id) != null) continue;
                if (v.ForDrink && v.Id == Drinks.Gourd && (ing == null || ing.id != "mate_tea")) continue;
                Vector3 d = v.transform.position - me;
                if (Mathf.Abs(d.y) > 0.5f) continue;
                d.y = 0;
                float score = d.sqrMagnitude - (v.ForDrink && cupThing ? 0.15f : 0f);
                if (score < bestD) { bestD = score; best = v; }
            }
            return best;
        }

        /// <summary>What to do with something that isn't eaten as it is, said when Use finds nothing to put it in.</summary>
        static string HowTo(Ingredient ing)
        {
            switch (ing.id)
            {
                case "tea_bags": return "Tea bags make tea: put one in a mug (hold the box and press E on the mug), then pour on hot water from the kettle.";
                case "black_tea": return "Loose tea is made in a teapot: put some in (hold it and press E on the teapot), then pour on hot water from the kettle.";
                case "jasmine_tea": return "Jasmine tea is made in a teapot or a glass: put some leaves in, then pour on hot water from the kettle.";
                case "mate_tea": return "Erva-mate fills the chimarrão's gourd (or brews in a mug as chá mate) with hot water from the kettle.";
                case "coffee": return "Ground coffee goes in the coffee machine, or in the cloth filter (the coador) with hot water from the kettle.";
                case "instant_coffee": return "Instant coffee: a spoonful in a mug, then hot water from the kettle.";
                case "hot_chocolate": return "Hot chocolate: a spoonful in a mug, then hot water from the kettle (or warm milk in a pan).";
                case "double_cream": case "custard": return "Pour it over something: put a bowl or a plate of pudding or fruit beside it.";
                case "mayonnaise": return "Mayonnaise goes with something: on a plate of salad, potatoes, a sandwich.";
                case "golden_syrup": return "Golden syrup goes on or in something: pancakes, oatmeal, a sponge.";
                case "maple_syrup": return "Maple syrup goes on something: pancakes, oatmeal, a bagel.";
                case "ranch_dressing": return "Ranch goes with something: a salad, tater tots, a plate of vegetables.";
                case "yellow_mustard": case "bbq_sauce": return "It goes on something: a hot dog, a sandwich, meat on a plate (BBQ sauce in the pan with meat makes it BBQ).";
                case "pancake_mix": return "Pancake mix: pour some in the frying pan (or whisk it in the mixer first), with an egg or milk if you like.";
                case "cornbread_mix": return "Cornbread mix goes in the oven dish, with an egg and milk if you like.";
                case "grape_jelly": return "Grape jelly goes on something: bread with peanut butter, toast, a bagel.";
                case "pumpkin_pie_filling": return "Pumpkin pie filling goes in the oven dish with flour or graham crackers for the crust.";
                case "cranberry_sauce": return "Cranberry sauce goes on the plate with a roast dinner.";
                case "smetana": return "Smetana goes with something: on borscht, pelmeni, blini.";
                case "ready_icing": return "Ready-to-roll icing goes on a cake.";
            }
            if (ing.Seasoning) return "It's for cooking with: put it beside a pan, a pot or a plate to add it.";
            return ing.chops ? "Put it on the chopping board to chop it, or beside a pan to put it in." : "Put it beside a pan, a pot or a dish to add it.";
        }

        ChopBoard BoardUnder()
        {
            foreach (var b in ChopBoard.All) if (b != null && b.gameObject.activeInHierarchy && b.Holds(_p)) return b;
            return null;
        }

        string AddWords(Ingredient ing, Vessel v)
        {
            if (v.ForDrink) return v.Id == Drinks.Gourd ? "fill" : ing.form == "liquid" && !ing.Brews ? "pour" : "add";
            string into = Kitchen.Label(v.GetComponent<Placed>().catalogueId) ?? "pan";
            string prep = v.kind == Vessel.Kind.Plate ? " on the " : " in the ";
            if (ing.id == "egg" && !Chopped) return "crack";
            if (ing.Seasoning) return ing.form == "sauce" ? "splash" : ing.form == "herb" ? "sprinkle" : "add";
            if (ing.form == "liquid" || ing.form == "powder" || ing.form == "strand" || ing.form == "grain" || ing.form == "pea") return "pour";
            return "add";
        }

        public string Word(FirstPersonController me)
        {
            var ing = Ing;
            if (ing == null) return null;
            if (ing.id == "crackers") return "take";
            if (!Chopped && ing.chops && BoardUnder() != null) return "chop";
            if (ing.id == "coffee" && CoffeeMachine.Near(transform.position, 0.6f) != null) return "add";
            var v = VesselNear();
            if (v != null) return AddWords(ing, v);
            if (ing.rawOk) return ing.Drink ? "drink" : "eat";
            return null;
        }

        public void Use(FirstPersonController by)
        {
            var ing = Ing;
            if (ing == null || _p == null || _p.key == null) return;
            if (ing.id == "crackers") { Kitchen.Do("cracker", new JObject { ["f"] = _p.key }); return; }
            if (!Chopped && ing.chops && BoardUnder() != null) { Kitchen.Do("chop", new JObject { ["f"] = _p.key }); return; }
            var machine = ing.id == "coffee" ? CoffeeMachine.Near(transform.position, 0.6f) : null;
            if (machine != null) { Kitchen.Do("coffee", new JObject { ["k"] = machine.Key, ["do"] = "grounds", ["f"] = _p.key }); return; }
            var v = VesselNear();
            if (v != null) { Kitchen.Do("add", new JObject { ["f"] = _p.key, ["k"] = v.Key }); return; }
            if (ing.rawOk) { Kitchen.Do("eatraw", new JObject { ["f"] = _p.key }); return; }
            Games.GamesHub.Hint(HowTo(ing), 4.5f);
        }
    }

    /// <summary>The chopping board, with its knife. Use chops what lies on it, one stroke at a time.</summary>
    public class ChopBoard : MonoBehaviour, IUsable, IWorded
    {
        public static readonly List<ChopBoard> All = new List<ChopBoard>();
        Placed _p;
        Transform _knife;
        Vector3 _restPos, _strokeAt;
        Quaternion _restRot;
        float _top;

        void Awake() { All.Add(this); }
        void OnDestroy() { All.Remove(this); }

        void Start()
        {
            _p = GetComponent<Placed>();
            if (_p != null) _p.label = "chopping board";
            foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name.EndsWith("__knife")) _knife = t;
            if (_knife != null) { _restPos = _knife.localPosition; _restRot = _knife.localRotation; _top = transform.InverseTransformPoint(new Vector3(0, Top().max.y, 0)).y; }
        }

        Bounds Top()
        {
            // (the board itself: without the knife lying on it)
            var rs = GetComponentsInChildren<Renderer>().Where(r => _knife == null || r.transform != _knife).ToArray();
            if (rs.Length == 0) return new Bounds(transform.position, Vector3.one * 0.3f);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>Where a thing is put on it to be chopped.</summary>
        public Vector3 Middle { get { var b = Top(); return new Vector3(b.center.x, b.max.y + 0.002f, b.center.z); } }

        /// <summary>Is this thing lying on the board?</summary>
        public bool Holds(Placed food)
        {
            if (food == null || food.gameObject == gameObject) return false;
            var b = Top();
            var f = food.Bounds;
            return f.center.x > b.min.x - 0.02f && f.center.x < b.max.x + 0.02f && f.center.z > b.min.z - 0.02f && f.center.z < b.max.z + 0.02f
                && f.min.y > b.max.y - 0.06f && f.min.y < b.max.y + 0.08f;
        }

        Placed FoodOn()
        {
            foreach (var p in Placed.All.Values)
            {
                if (p == null || !p.gameObject.activeInHierarchy) continue;
                var f = p.GetComponent<FoodItem>();
                if (f == null || f.Chopped || f.Ing == null || !f.Ing.chops || !Holds(p)) continue;
                return p;
            }
            return null;
        }

        public string Word(FirstPersonController me)
        {
            var f = FoodOn();
            return f != null ? "chop" : null;
        }

        public void Use(FirstPersonController by)
        {
            var f = FoodOn();
            if (f != null) Kitchen.Do("chop", new JObject { ["f"] = f.key });
            else Games.GamesHub.Hint("Put something on the board to chop it.", 3f);
        }

        Avatars.AvatarBody _by; bool _right, _sounded = true; float _upAt, _hitAt = -10f, _until = -10f, _begun, _taken, _lift, _liftFrom, _haftSign = 1f, _yaw; int _more, _slice; Vector3 _haft; Together.Moving.Spring _along;

        /// <summary>The knife comes down there (everyone sees it): taken by the hand that chops, which keeps it between strokes and lays it back after the last.</summary>
        public void Stroke(Vector3 at, Avatars.AvatarBody by = null)
        {
            _strokeAt = at; float now = Time.time;
            if (now > _until && _taken <= 0.02f || by != _by)
            {
                _by = null; _more = 0; _begun = now;
                if (by != null && by.CanReach(at)) { var free = by.FreeHand(true); if (free != null) { _by = by; _right = free.Value; } }
                if (_knife != null) Haft();
                Down(now + (_by != null ? 0.36f : 0.21f));
            }
            else if (now < _hitAt) _more = Mathf.Min(_more + 1, 2);
            else Down(now + 0.17f);
            _until = Mathf.Max(_until, _hitAt + 0.17f * _more + 0.8f);
        }
        /// <summary>When the last cut asked for has come down (in the past: none is on its way).</summary>
        public float LandsAt => _sounded ? -1f : _hitAt + 0.17f * _more;
        /// <summary>Is this where it is cutting?</summary>
        public bool Near(Vector3 p) { var d = p - _strokeAt; return new Vector2(d.x, d.z).sqrMagnitude < 0.45f * 0.45f && Mathf.Abs(d.y) < 0.3f; }
        void Down(float hit) { _liftFrom = _lift; _upAt = Time.time; _hitAt = hit; _sounded = false; _slice++; }

        /// <summary>Where the handle is on it, and how it is turned in use: the point away from whoever chops, the handle by their hand.</summary>
        void Haft()
        {
            var mf = _knife.GetComponentInChildren<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                var b = mf.sharedMesh.bounds; _haftSign = b.center.x >= 0f ? 1f : -1f;
                _haft = _knife.InverseTransformPoint(mf.transform.TransformPoint(new Vector3(b.center.x + _haftSign * b.extents.x * 0.62f, b.center.y, b.center.z)));
            }
            _yaw = 0f; if (_by == null) return;
            var to = transform.InverseTransformDirection(_by.Stands * new Vector3(_right ? 0.55f : -0.55f, 0f, -1f)); to.y = 0f; if (to.sqrMagnitude < 1e-4f) return;
            _yaw = Vector3.SignedAngle(Vector3.right * _haftSign, to, Vector3.up);
        }

        void Update()
        {
            using var tookHere = Hitches.Took("kitchen");
            if (_knife == null) return;
            float now = Time.time, dt = Time.deltaTime;
            if (now >= _hitAt && !_sounded)
            {
                _sounded = true; Games.Sounds.Play("chop", _strokeAt, 0.5f);
                if (_more > 0) { _more--; Down(now + 0.17f); }
            }
            if (_by != null && (_by.HandsBusy || !_by.CanReach(_strokeAt))) _by = null;
            bool on = now < _until;
            _taken = Mathf.MoveTowards(_taken, on && (_by == null || _by.Sent(_right) > 0.8f || now > _begun + 0.24f) ? 1f : 0f, dt / (on ? 0.11f : 0.3f));
            if (_taken <= 0f && !on) { if (_by != null) { _by = null; } _knife.localPosition = _restPos; _knife.localRotation = _restRot; _lift = 0f; return; }
            // up over the food, down through it, and a little up again to wait for the next
            float u = Mathf.InverseLerp(_upAt, _hitAt, now), v = Mathf.InverseLerp(0.5f, 1f, u);
            _lift = now < _hitAt ? u < 0.5f ? Mathf.Lerp(_liftFrom, 0.08f, Mathf.SmoothStep(0f, 1f, u * 2f)) : 0.08f * (1f - v * v) : 0.045f * Mathf.SmoothStep(0f, 1f, (now - _hitAt - 0.05f) / 0.25f);
            _along.To((_slice % 4 - 1.5f) * 0.013f, 5f, 1f, dt);      // (each cut beside the last)
            // (the knife is modelled on its edge, the way it cuts, and lies on its side when put down: _restRot.
            // Picked up it turns onto its edge, rocks tip-down through the food, and is laid back.)
            var turned = Quaternion.Euler(0f, _yaw, 0f); var cutting = turned * Quaternion.Euler(0f, 0f, _haftSign * _lift * 200f);
            Vector3 over = transform.InverseTransformPoint(_strokeAt); over.y = _top + 0.003f + _lift; over += turned * new Vector3(0f, 0f, _along.x);
            float k = Mathf.SmoothStep(0f, 1f, _taken);
            _knife.localPosition = Vector3.Lerp(_restPos, over, k) + Vector3.up * (0.05f * 4f * k * (1f - k)); _knife.localRotation = Quaternion.Slerp(_restRot, cutting, k);
            if (_by == null) return;
            _by.Send(_right, _knife.TransformPoint(_haft), 0.95f, null, _knife.TransformDirection(Vector3.left * _haftSign));
            _by.Watch(_strokeAt);
            // the other hand keeps the food where it is, its fingers out of the way
            if (on && !_by.Holding(!_right)) _by.Send(!_right, _strokeAt + _by.Stands * new Vector3(_right ? -0.065f : 0.065f, 0.03f, 0.01f), 0.55f, Vector3.down);
        }
    }

    /// <summary>A cooker (or a barbecue): Use on it lights or puts out the ring you are pointing at. A pan or pot on a
    /// lit ring gets hot; a dish inside the oven with the door shut bakes.</summary>
    public class Cooker : MonoBehaviour, IUsable, IWorded
    {
        public static readonly List<Cooker> All = new List<Cooker>();
        /// <summary>When each ring was lit or last had a pan on it ("key/ring"): a ring left burning under nothing puts itself out.</summary>
        public static readonly Dictionary<string, float> LitAt = new Dictionary<string, float>();

        readonly List<Vector3> _rings = new List<Vector3>();      // in my own space
        readonly List<GameObject> _flames = new List<GameObject>();
        Openable _open;
        Light _ovenLight;
        float _ovenCheck;
        bool _baking;
        static Material _blue, _yellow;

        /// <summary>What a stove's heat looks like. Gas burns in a blue ring under the pan; over a wood fire the flames come up through the hole; a barbecue is one bed
        /// of fire. An electric coil, and the crack round an iron lid with a fire under it, are pieces of the model itself (their paint is called ..._heat_1 and up): they
        /// get hot, glow, and cool down slowly.</summary>
        public enum Heats { Gas, Wood, Coil, Lid }
        static readonly Dictionary<string, Heats> Kinds = new Dictionary<string, Heats> { ["cooker_house"] = Heats.Gas, ["stove_retro"] = Heats.Gas, ["bbq_grill"] = Heats.Wood, ["fogao_lenha"] = Heats.Wood, ["pechka"] = Heats.Wood, ["stove_electric"] = Heats.Coil, ["range_iron"] = Heats.Lid };
        public static bool Is(string id) => id != null && Kinds.ContainsKey(id);
        public static void Attach(GameObject go, string id) => (go.GetComponent<Cooker>() ?? go.AddComponent<Cooker>()).by = Kinds[id];
        public Heats by;
        readonly List<(Renderer r, int slot, int ring)> _hot = new List<(Renderer, int, int)>();
        float[] _heat; Light[] _shine; static MaterialPropertyBlock _block; static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        /// <summary>How hot a ring of the kind that glows is, 0 to 1 (for the test).</summary>
        public float HeatOf(int i) => _heat != null && i >= 0 && i < _heat.Length ? _heat[i] : 0; public int Glowing => _hot.Count;

        public string Key => Kitchen.KeyOf(this);
        int Mask { get { Kitchen.Rings.TryGetValue(Key ?? "", out int m); return m; } }
        public bool Lit(int i) => (Mask & (1 << i)) != 0;
        public int RingCount => _rings.Count;

        void Awake() { All.Add(this); }
        void OnDestroy() { All.Remove(this); }

        void Start()
        {
            _open = GetComponent<Openable>();
            var marks = GetComponentsInChildren<Transform>(true).Where(t => t.name.Contains("__at_burner_") || t.name.Contains("__at_hob_")).OrderBy(t => t.name, System.StringComparer.Ordinal).ToList();
            foreach (var m in marks) _rings.Add(transform.InverseTransformPoint(m.position));
            if (by == Heats.Coil || by == Heats.Lid)
            {
                foreach (var r in GetComponentsInChildren<Renderer>(true)) { var ms = r.sharedMaterials; for (int s = 0; s < ms.Length; s++) { if (ms[s] == null) continue; int k = ms[s].name.IndexOf("_heat_", System.StringComparison.Ordinal); if (k >= 0 && int.TryParse(ms[s].name.Substring(k + 6).Split(' ')[0], out int n) && n >= 1 && n <= _rings.Count) _hot.Add((r, s, n - 1)); } }
                _heat = new float[_rings.Count]; _shine = new Light[_rings.Count];
            }
            if (_rings.Count == 0)
            {
                // no rings marked on the model: one in the middle of its top (a barbecue's grate)
                var rs = GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    var b = rs[0].bounds;
                    foreach (var r in rs) b.Encapsulate(r.bounds);
                    Vector3 top = new Vector3(b.center.x, b.max.y, b.center.z);
                    if (_open != null && _open.Insides.Count > 0) { var box = _open.Insides[0]; top = transform.TransformPoint(new Vector3(box.center.x, box.min.y, box.center.z)); }
                    _rings.Add(transform.InverseTransformPoint(top));
                }
            }
        }

        public Vector3 RingPoint(int i) => transform.TransformPoint(_rings[i]);

        /// <summary>The ring a thing at this point would be standing on (within `reach` of its middle), or -1.</summary>
        public int RingNear(Vector3 world, float reach)
        {
            int best = -1;
            float bestD = reach * reach;
            for (int i = 0; i < _rings.Count; i++)
            {
                Vector3 d = RingPoint(i) - world;
                if (Mathf.Abs(d.y) > 0.12f) continue;
                d.y = 0;
                if (d.sqrMagnitude < bestD) { bestD = d.sqrMagnitude; best = i; }
            }
            return best;
        }

        int RingLookedAt(FirstPersonController me)
        {
            if (_rings.Count == 0) return -1;
            if (_rings.Count == 1 || me == null || !me.LookingAt(out var hit)) return 0;
            int best = 0;
            float bestD = float.MaxValue;
            for (int i = 0; i < _rings.Count; i++)
            {
                Vector3 d = RingPoint(i) - hit.point;
                // (pointing at a dial on the front: the dials stand in the rings' order across)
                float dist = new Vector2(Vector3.Dot(d, transform.right), Vector3.Dot(d, transform.forward) * (hit.point.y < RingPoint(i).y - 0.05f ? 0.15f : 1f)).sqrMagnitude;
                if (dist < bestD) { bestD = dist; best = i; }
            }
            return best;
        }

        public string Word(FirstPersonController me)
        {
            int i = RingLookedAt(me);
            if (i < 0) return null;
            return Lit(i) ? (by == Heats.Gas || by == Heats.Coil ? "off" : "put out") : by == Heats.Coil ? "on" : "light";
        }

        public void Use(FirstPersonController by)
        {
            int i = RingLookedAt(by);
            if (i < 0 || Key == null) return;
            Kitchen.Do("ring", new JObject { ["c"] = Key, ["i"] = i, ["on"] = !Lit(i) });
        }

        Openable.Part OvenDoor => _open != null ? _open.Parts.Find(p => p.name.Contains("oven")) ?? _open.Parts.Find(p => p.kind == "flap") ?? _open.Parts.Find(p => p.kind == "lid") : null;

        bool InOven(Vessel v)
        {
            if (_open == null || _rings.Count == 1) return false;      // (a barbecue has no oven)
            var door = OvenDoor; if (door == null || door.at >= 0.05f) return false; var at = v.FloorPoint + Vector3.up * 0.02f;
            // (a cookstove has more in it than its oven: the closet that keeps the bread warm, the drawer for the ash or the pans)
            return _open.Spaces.Exists(s => s.name.Contains("oven")) ? _open.HoldsIn("oven", at) : _open.Holds(at);
        }

        /// <summary>The game that decides: heat for what stands on a lit ring or sits in the shut oven.</summary>
        public void Heat(float dt)
        {
            string key = Key;
            if (key == null) return;
            int mask = Mask;
            foreach (var v in Vessel.All)
            {
                if (v == null || !v.gameObject.activeInHierarchy || v.Key == null) continue;
                if (v.OnHob)
                {
                    int i = mask != 0 ? RingNear(v.transform.position, v.kind == Vessel.Kind.Tin ? 0.2f : 0.12f) : -1;
                    if (i >= 0 && (mask & (1 << i)) != 0)
                    {
                        // (a barbecue's lid must be up for a pan to sit on it; its fire heats whatever is there)
                        v.Heat(dt, false);
                        LitAt[key + "/" + i] = Time.time;
                        continue;
                    }
                }
                if (v.Cooks && v.S.bits.Count > 0 && InOven(v)) v.Heat(dt, true);
            }
            // a ring left burning under nothing for three minutes puts itself out
            for (int i = 0; i < _rings.Count; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                if (!LitAt.TryGetValue(key + "/" + i, out float at)) { LitAt[key + "/" + i] = Time.time; continue; }
                if (Time.time - at > 180f) Kitchen.DoAs("ring", new JObject { ["c"] = key, ["i"] = i, ["on"] = false }, -1, "");      // (by itself: nobody's hand)
            }
        }

        void Update()
        {
            using var tookHere = Hitches.Took("kitchen");
            if (NetGame.Headless && _heat == null) return;
            int mask = Mask;
            while (_flames.Count < _rings.Count) _flames.Add(null);
            for (int i = 0; i < _rings.Count; i++)
            {
                bool on = (mask & (1 << i)) != 0;
                if (_heat != null) { Warm(i, on); continue; }
                if (on && _flames[i] == null) _flames[i] = MakeFlame(i);
                if (_flames[i] != null)
                {
                    if (_flames[i].activeSelf != on) _flames[i].SetActive(on);
                    if (on)
                    {
                        float f = 0.85f + 0.2f * Mathf.PerlinNoise(Time.time * 1.6f, i * 3.1f);
                        _flames[i].transform.localScale = new Vector3(1f, f, 1f);
                    }
                }
            }
            // the oven glows while something bakes in it
            if (_open != null && Time.time > _ovenCheck)
            {
                _ovenCheck = Time.time + 0.5f;
                _baking = false;
                foreach (var v in Vessel.All) if (v != null && v.Cooks && v.gameObject.activeInHierarchy && v.S.bits.Count > 0 && InOven(v)) { _baking = true; break; }
                if (_baking && _ovenLight == null && _open.Insides.Count > 0)
                {
                    var box = _open.Insides[0];
                    var go = new GameObject("Oven glow");
                    go.transform.SetParent(transform, false);
                    go.transform.localPosition = new Vector3(box.center.x, box.max.y - 0.03f, box.center.z);
                    _ovenLight = go.AddComponent<Light>();
                    _ovenLight.type = LightType.Point; _ovenLight.range = 0.9f; _ovenLight.intensity = 1.4f; _ovenLight.color = new Color(1f, 0.55f, 0.2f);
                    _ovenLight.shadows = LightShadows.None;
                }
                if (_ovenLight != null) _ovenLight.enabled = _baking;
            }
        }

        /// <summary>A coil or the crack round a lid gets hot (in a few seconds) and cools (slower): it glows from a dull red up to orange, and lights the pan from below.</summary>
        void Warm(int i, bool on)
        {
            float was = _heat[i]; if (!on && was <= 0) return; float h = _heat[i] = Mathf.MoveTowards(was, on ? 1 : 0, Time.deltaTime / (on ? 4.5f : 11f)); if (h == was && by == Heats.Coil) return;
            var c = by == Heats.Coil ? new Color(1f, 0.10f + 0.12f * h, 0.02f) * (h * h * 2.2f) : new Color(1f, 0.30f + 0.10f * h, 0.06f) * (h * 2.4f * (0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 0.5f, i * 7.7f)));
            _block ??= new MaterialPropertyBlock(); foreach (var (r, slot, ring) in _hot) { if (ring != i || r == null) continue; if (h <= 0) { r.SetPropertyBlock(null, slot); continue; } _block.Clear(); _block.SetVector(EmissionId, new Vector4(c.r, c.g, c.b, 1)); r.SetPropertyBlock(_block, slot); }
            if (_shine[i] == null) { var go = new GameObject("shine " + i); go.transform.SetParent(transform, false); go.transform.localPosition = _rings[i] + Vector3.up * 0.05f; var l = _shine[i] = go.AddComponent<Light>(); l.type = LightType.Point; l.range = 0.55f; l.color = new Color(1f, 0.42f, 0.16f); l.shadows = LightShadows.None; }
            _shine[i].enabled = h > 0.02f; _shine[i].intensity = 0.42f * h;
        }

        GameObject MakeFlame(int ring)
        {
            bool gas = by == Heats.Gas && _rings.Count > 1; if (_blue == null) _blue = Shapes.Glow(new Color(0.35f, 0.6f, 1f)); if (_yellow == null) _yellow = Shapes.Glow(new Color(1f, 0.55f, 0.15f));
            var root = new GameObject("Flame " + ring);
            root.transform.SetParent(transform, false);
            root.transform.localPosition = _rings[ring];
            bool fire = _rings.Count == 1;
            int n = fire ? 9 : gas ? 14 : 11;
            for (int k = 0; k < n; k++)
            {
                float a = k * Mathf.PI * 2f / n;
                var go = new GameObject("flame");
                go.transform.SetParent(root.transform, false);
                float rad = fire ? 0.05f + 0.07f * ((k * 7) % 3) / 2f : gas ? 0.062f : 0.040f + 0.022f * ((k * 7) % 3) / 2f;
                go.transform.localPosition = new Vector3(Mathf.Cos(a) * rad, fire ? 0f : -0.006f, Mathf.Sin(a) * rad);
                go.transform.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, fire ? 0 : gas ? -24f : -9f);
                go.transform.localScale = Vector3.one * (fire ? 2.4f : gas ? 0.8f : 1.35f);
                go.AddComponent<MeshFilter>().sharedMesh = Shapes.Mesh("flame");
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = gas ? _blue : _yellow;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var lg = new GameObject("light");
            lg.transform.SetParent(root.transform, false);
            lg.transform.localPosition = Vector3.up * 0.03f;
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.range = 0.6f; l.intensity = 0.5f; l.color = gas ? new Color(0.5f, 0.7f, 1f) : new Color(1f, 0.6f, 0.25f);
            l.shadows = LightShadows.None;
            return root;
        }
    }

    /// <summary>A sink. Use runs the tap or turns it off; while it runs, a saucepan in or beside the sink fills with
    /// water. Dirty plates and pans are scrubbed here (Use on them).</summary>
    public class Sink : MonoBehaviour, IUsable, IWorded
    {
        public static readonly List<Sink> All = new List<Sink>();
        public static readonly Dictionary<string, float> RunningSince = new Dictionary<string, float>();
        GameObject _stream;
        float _splashUntil, _soundAt;
        Bounds _box;
        bool _measured;

        public string Key => Kitchen.KeyOf(this);
        public bool Running => Key != null && Kitchen.Taps.Contains(Key);

        void Awake() { All.Add(this); }
        void OnDestroy() { All.Remove(this); }

        Bounds Box
        {
            get
            {
                if (_measured) return _box;
                var rs = GetComponentsInChildren<Renderer>();
                _box = rs.Length > 0 ? rs[0].bounds : new Bounds(transform.position, Vector3.one * 0.5f);
                foreach (var r in rs) _box.Encapsulate(r.bounds);
                _measured = true;
                return _box;
            }
        }

        Transform _spoutMark, _basinMark;
        bool _marksRead;

        /// <summary>A modelled sink says where its spout and the bottom of its bowl are (marks); an old one is measured.</summary>
        void ReadMarks()
        {
            if (_marksRead) return;
            _marksRead = true;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name.EndsWith("__at_spout")) _spoutMark = t;
                else if (t.name.EndsWith("__at_basin")) _basinMark = t;
            }
        }

        /// <summary>Where the water comes out.</summary>
        public Vector3 Spout
        {
            get
            {
                ReadMarks();
                if (_spoutMark != null) return _spoutMark.position;
                var b = Box; return new Vector3(b.center.x, b.max.y - 0.04f, b.center.z);
            }
        }

        /// <summary>Where the water lands: the bottom of the bowl.</summary>
        public Vector3 Basin
        {
            get
            {
                ReadMarks();
                if (_basinMark != null) return _basinMark.position;
                var b = Box; return new Vector3(b.center.x, b.min.y + 0.05f, b.center.z);
            }
        }

        /// <summary>Is a thing at this point in or right beside the sink?</summary>
        public bool Near(Vector3 world)
        {
            ReadMarks();
            if (_basinMark != null)
            {
                // a sink in a cupboard: the bowl and the worktop round it, not the cupboard under it
                Vector3 bp = _basinMark.position, sp = Spout;
                Vector3 c = new Vector3((bp.x + sp.x) / 2f, bp.y, (bp.z + sp.z) / 2f);
                return Mathf.Abs(world.x - c.x) < 0.42f && Mathf.Abs(world.z - c.z) < 0.42f && world.y > bp.y - 0.08f && world.y < sp.y + 0.15f;
            }
            var b = Box;
            Vector3 d = world - b.center;
            return Mathf.Abs(d.x) < b.extents.x + 0.3f && Mathf.Abs(d.z) < b.extents.z + 0.3f && world.y > b.min.y - 0.25f && world.y < b.max.y + 0.3f;
        }

        /// <summary>A pan, pot, plate or bowl in the hand, with water in it: tipping it here pours the water away
        /// (what else is in it stays: pasta is drained).</summary>
        static Vessel HeldWet(out bool food)
        {
            food = false;
            var held = Player.Hands.Instance != null ? Player.Hands.Instance.Held : null;
            var v = held != null ? held.GetComponent<Vessel>() : null;
            if (v == null || v.Key == null) return null;
            food = v.S.bits.Count > 0;
            return v;
        }

        public string Word(FirstPersonController me)
        {
            var v = HeldWet(out bool food);
            if (v != null && v.ForDrink && (food || v.S.water > 0.02f)) return "empty";
            if (v != null && v.kind == Vessel.Kind.Cup && v.Id != Drinks.Gourd && !v.S.dirty) return "fill";
            if (v != null && v.S.water > 0.02f) return food ? "drain" : "empty";
            if (v != null && food) return null;      // (Use says the food goes in the bin)
            return Running ? "off" : "run";
        }

        public void Use(FirstPersonController by)
        {
            if (Key == null) return;
            var v = HeldWet(out bool food);
            if (v != null && (v.S.water > 0.02f || food)) { Kitchen.Do("tip", new JObject { ["k"] = v.Key, ["to"] = Key }); return; }
            var cup = Player.Hands.Instance != null && Player.Hands.Instance.Held != null ? Player.Hands.Instance.Held.GetComponent<Vessel>() : null;
            if (cup != null && cup.kind == Vessel.Kind.Cup && cup.Id != Drinks.Gourd && cup.Key != null && !cup.S.dirty) { Kitchen.Do("tapfill", new JObject { ["k"] = cup.Key, ["s"] = Key }); return; }
            Kitchen.Do("tap", new JObject { ["s"] = Key, ["on"] = !Running });
        }

        /// <summary>Water for a moment (someone is scrubbing).</summary>
        public void Splash() { _splashUntil = Time.time + 0.8f; }

        /// <summary>The game that decides: pots fill while the tap runs, and it turns itself off after a while.</summary>
        public void Run(float dt)
        {
            if (!Running) return;
            string key = Key;
            foreach (var v in Vessel.All)
            {
                if (v == null || v.Key == null || !v.gameObject.activeInHierarchy) continue;
                if (v.kind != Vessel.Kind.Pot && v.kind != Vessel.Kind.Pan && v.kind != Vessel.Kind.Bowl && v.kind != Vessel.Kind.Cup && v.kind != Vessel.Kind.RiceCooker) continue;
                if (!Near(v.transform.position)) continue;
                var s = v.S;
                if (s.water >= 1f) continue;
                if (v.kind == Vessel.Kind.Cup && (s.dirty || v.Id == Drinks.Gourd)) continue;      // (dirty ones are washed; the gourd's thermos takes the kettle's water)
                if (v.kind == Vessel.Kind.Cup) { s.cup = v.Id; s.dish = null; s.bites = s.bitesOf = 0; }
                s.water = Mathf.Min(1f, s.water + dt / (v.kind == Vessel.Kind.Cup ? 1.2f : 3f));
                Kitchen.Heated(v.Key);
            }
            if (!RunningSince.TryGetValue(key, out float since)) RunningSince[key] = since = Time.time;
            if (Time.time - since > 25f) Kitchen.DoAs("tap", new JObject { ["s"] = key, ["on"] = false }, -1, "");
        }

        void Update()
        {
            using var tookHere = Hitches.Took("kitchen");
            if (NetGame.Headless) return;
            bool on = Running || Time.time < _splashUntil;
            if (on && _stream == null)
            {
                _stream = new GameObject("Water");
                _stream.transform.SetParent(transform, true);
                _stream.AddComponent<MeshFilter>().sharedMesh = Shapes.Mesh("stream");
                var r = _stream.AddComponent<MeshRenderer>();
                r.sharedMaterial = Shapes.Glow(new Color(0.72f, 0.88f, 0.98f));
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (_stream != null)
            {
                if (_stream.activeSelf != on) _stream.SetActive(on);
                if (on)
                {
                    float drop = Mathf.Max(0.08f, Spout.y - Basin.y);
                    _stream.transform.position = Spout;
                    _stream.transform.rotation = Quaternion.identity;
                    Vector3 ls = transform.lossyScale;
                    _stream.transform.localScale = new Vector3((0.97f + 0.03f * Mathf.Sin(Time.time * 1.7f)) / Mathf.Max(1e-4f, ls.x), drop / 0.5f / Mathf.Max(1e-4f, ls.y), 1f / Mathf.Max(1e-4f, ls.z));
                    if (Time.time > _soundAt) { _soundAt = Time.time + 0.45f; Games.Sounds.Play("tap", Spout, 0.18f); }
                }
            }
        }
    }

    /// <summary>The house's own kitchen sink (part of the house, not a placed thing) is a sink too.</summary>
    public static class HouseSink
    {
        public static void Find()
        {
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (r.name != "Sink" && r.name != "Vanity_Basin") continue;
                if (r.GetComponent<Sink>() != null) continue;
                r.gameObject.AddComponent<Sink>();
                if (r.GetComponent<Collider>() == null) r.gameObject.AddComponent<BoxCollider>();
            }
        }
    }
}
