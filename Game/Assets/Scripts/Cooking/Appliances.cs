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
    /// The espresso machine: ground coffee goes in its basket (hold the coffee and press E on it, or Use the coffee
    /// beside it), its water tank is filled at the sink, and with a mug or a cup beside it, Use makes an espresso into
    /// it (twelve seconds of hissing). Milk in after makes it a latte. A basket of grounds makes two cups; a tank, six.
    /// </summary>
    public class CoffeeMachine : MonoBehaviour, IUsable, IWorded
    {
        public static readonly List<CoffeeMachine> All = new List<CoffeeMachine>();
        static readonly Dictionary<string, float> _startedAt = new Dictionary<string, float>();
        Placed _p;
        float _puffOwed, _soundAt;

        public string Key => _p != null ? _p.key : null;
        int Count(string what) { Kitchen.Used.TryGetValue(what + Key, out int n); return n; }
        public int Water => Count("coffeew:");
        public int Grounds => Count("coffeeg:");
        public bool Making => Count("coffee:") > 0;

        /// <summary>Every game hears the machine start (for its steam and its noise).</summary>
        public static void Started(string key) { if (key != null) _startedAt[key] = Time.time; }

        void Awake() { All.Add(this); }
        void OnDestroy() { All.Remove(this); }
        void Start() { _p = GetComponent<Placed>(); if (_p != null) _p.label = "coffee machine"; }

        /// <summary>A coffee machine within reach of this point (for the packet of coffee lying beside it).</summary>
        public static CoffeeMachine Near(Vector3 at, float reach)
        {
            CoffeeMachine best = null; float bestD = reach * reach;
            foreach (var m in All)
            {
                if (m == null || !m.isActiveAndEnabled || m.Key == null) continue;
                Vector3 d = m.transform.position - at;
                if (Mathf.Abs(d.y) > 0.5f) continue;
                d.y = 0;
                if (d.sqrMagnitude < bestD) { bestD = d.sqrMagnitude; best = m; }
            }
            return best;
        }

        bool AtSink()
        {
            foreach (var s in Sink.All) if (s != null && s.isActiveAndEnabled && s.Near(transform.position)) return true;
            return false;
        }

        /// <summary>The clean, empty mug or cup standing beside (or under) it.</summary>
        public Vessel CupBeside()
        {
            Vessel best = null; float bestD = 0.5f * 0.5f;
            foreach (var v in Vessel.All)
            {
                if (v == null || v.Key == null || !v.gameObject.activeInHierarchy || v.kind != Vessel.Kind.Cup || v.Id == Drinks.Gourd) continue;
                var st = v.S;
                if (st.dirty || st.water > 0.05f || st.bits.Any(b => { var i = Food.Get(b.id); return i == null || i.Brews || i.kind == "drink"; })) continue;
                Vector3 d = v.transform.position - transform.position;
                if (Mathf.Abs(d.y) > 0.4f) continue;
                d.y = 0;
                if (d.sqrMagnitude < bestD) { bestD = d.sqrMagnitude; best = v; }
            }
            return best;
        }

        static FoodItem HeldFood()
        {
            var held = Hands.Instance != null ? Hands.Instance.Held : null;
            return held != null ? held.GetComponent<FoodItem>() : null;
        }

        public string Word(FirstPersonController me)
        {
            var held = HeldFood();
            if (held != null) return held.Ing != null && held.Ing.id == "coffee" ? "add" : null;
            if (Making) return null;
            if (Water == 0) return AtSink() ? "fill" : null;
            if (Grounds == 0) return null;
            return CupBeside() != null ? "make" : null;
        }

        public void Use(FirstPersonController by)
        {
            if (Key == null) return;
            var held = HeldFood();
            if (held != null)
            {
                if (held.Ing != null && held.Ing.id == "coffee") Kitchen.Do("coffee", new JObject { ["k"] = Key, ["do"] = "grounds", ["f"] = held.GetComponent<Placed>().key });
                else Games.GamesHub.Hint("Only ground coffee goes in the coffee machine.", 3f);
                return;
            }
            if (Making) { Games.GamesHub.Hint("It's making coffee.", 2f); return; }
            if (Water == 0)
            {
                if (AtSink()) Kitchen.Do("coffee", new JObject { ["k"] = Key, ["do"] = "fill" });
                else Games.GamesHub.Hint("Its water tank is empty: take it to the sink to fill it.", 3.5f);
                return;
            }
            if (Grounds == 0) { Games.GamesHub.Hint("Put ground coffee in it: hold the coffee and press E on the machine.", 3.5f); return; }
            var cup = CupBeside();
            if (cup == null) { Games.GamesHub.Hint("Put a mug or a cup beside it first.", 3f); return; }
            Kitchen.Do("coffee", new JObject { ["k"] = Key, ["do"] = "make", ["to"] = cup.Key });
        }

        void Update()
        {
            using var tookHere = Hitches.Took("kitchen");
            if (NetGame.Headless || Key == null) return;
            bool on = Making || (_startedAt.TryGetValue(Key, out float at) && Time.time - at < Kitchen.CoffeeSeconds);
            if (!on) return;
            var b = _p.Bounds;
            _puffOwed += Time.deltaTime * 2.5f;
            while (_puffOwed >= 1f) { _puffOwed -= 1f; Steam.Puff(new Vector3(b.center.x, b.max.y, b.center.z), false); }
            if (Time.time > _soundAt) { _soundAt = Time.time + 1.15f; Games.Sounds.Play("hiss", b.center, 0.3f); }
        }
    }

    /// <summary>
    /// The microwave: a mug, a bowl or a plate goes in on its turntable (open the door: point at it), the door is shut,
    /// and Use runs it for thirty seconds (again while it runs: thirty more). It lights up, turns and hums, and beeps
    /// three times when it's done. Milk comes up hot, cold tea is hot again, porridge cooks, leftovers warm through
    /// without turning into something else. Opening the door stops it. Metal in it sparks, and it stops.
    /// </summary>
    public class Microwave : MonoBehaviour, IUsable, IWorded
    {
        public static readonly List<Microwave> All = new List<Microwave>();
        Placed _p;
        Openable _open;
        Transform _turntable;
        Quaternion _turnRest = Quaternion.identity;
        Light _light;
        float _humAt, _angle, _sparkUntil;

        public string Key => _p != null ? _p.key : null;
        public bool Running => Key != null && Kitchen.Used.ContainsKey("micro:" + Key);
        Openable.Part Door => _open != null ? _open.Parts.Find(p => p.kind == "door" || p.kind == "flap") : null;
        public bool DoorOpen { get { var d = Door; return d != null && (d.open || d.at > 0.05f); } }

        public static Microwave ByKey(string key) => key == null ? null : All.Find(m => m != null && m.Key == key);

        void Awake() { All.Add(this); }
        void OnDestroy() { All.Remove(this); }

        void Start()
        {
            _p = GetComponent<Placed>();
            if (_p != null) _p.label = "microwave";
            _open = GetComponent<Openable>();
            foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name.EndsWith("__turntable")) _turntable = t;
            if (_turntable != null) _turnRest = _turntable.localRotation;
        }

        /// <summary>Is this point inside it (on the turntable, behind the door)?</summary>
        public bool Holds(Vector3 world) => _open != null && _open.Holds(world);

        public IEnumerable<Vessel> VesselsInside()
        {
            foreach (var v in Vessel.All)
                if (v != null && v.Key != null && v.gameObject.activeInHierarchy && Holds(v.FloorPoint + Vector3.up * 0.02f)) yield return v;
        }

        /// <summary>What metal is in it, by name (null: none).</summary>
        public string MetalInside()
        {
            foreach (var p in Placed.All.Values)
            {
                if (p == null || p == _p || !p.gameObject.activeInHierarchy || !Kitchen.Metal(p.catalogueId)) continue;
                if (Holds(p.Bounds.center)) return Kitchen.Label(p.catalogueId) ?? p.label ?? "metal thing";
            }
            return null;
        }

        public void Spark() { _sparkUntil = Time.time + 1.1f; }

        public string Word(FirstPersonController me)
        {
            if (Hands.Instance != null && Hands.Instance.Held != null) return null;
            if (Running) return "stop";
            return DoorOpen ? null : "start";
        }

        public void Use(FirstPersonController by)
        {
            if (Key == null) return;
            if (Running) { Kitchen.Do("micro", new JObject { ["k"] = Key, ["do"] = "stop" }); return; }
            if (DoorOpen) { Games.GamesHub.Hint("Shut the door first.", 2.5f); return; }
            if (!VesselsInside().Any())
            {
                bool loose = Placed.All.Values.Any(p => p != null && p.gameObject.activeInHierarchy && p.GetComponent<FoodItem>() != null && Holds(p.Bounds.center));
                Games.GamesHub.Hint(loose ? "Put it on a plate or in a bowl first." : "Put a mug, a bowl or a plate in it first (point at the door to open it).", 3.5f);
                return;
            }
            Kitchen.Do("micro", new JObject { ["k"] = Key, ["do"] = "start" });
        }

        void Update()
        {
            using var tookHere = Hitches.Took("kitchen");
            if (NetGame.Headless || Key == null) return;
            bool on = Running, spark = Time.time < _sparkUntil;
            // the light inside (a cold blue glow that comes and goes softly when it sparks: never a flash), the turntable going round, the hum
            if ((on || spark) && _light == null && _open != null && _open.Insides.Count > 0)
            {
                var box = _open.Insides[0];
                var go = new GameObject("Microwave light");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(box.center.x, box.max.y - 0.02f, box.center.z);
                _light = go.AddComponent<Light>();
                _light.type = LightType.Point; _light.range = 0.45f; _light.shadows = LightShadows.None; _light.intensity = 0;
            }
            if (_light != null)
            {
                _light.enabled = on || spark || _light.intensity > 0.02f;
                _light.color = Color.Lerp(_light.color, spark ? new Color(0.75f, 0.85f, 1f) : new Color(1f, 0.92f, 0.7f), 1f - Mathf.Exp(-Time.deltaTime * 3f));
                _light.intensity = Mathf.MoveTowards(_light.intensity, on || spark ? 0.9f : 0f, Time.deltaTime * 1.8f);
            }
            if (on)
            {
                _angle += Time.deltaTime * 36f;
                if (_turntable != null) _turntable.localRotation = Quaternion.AngleAxis(_angle, _turntable.parent.InverseTransformDirection(transform.up)) * _turnRest;
                if (Time.time > _humAt) { _humAt = Time.time + 1.1f; Games.Sounds.Play("whirr", transform.position, 0.12f, 0.6f); }
            }
        }
    }
}
