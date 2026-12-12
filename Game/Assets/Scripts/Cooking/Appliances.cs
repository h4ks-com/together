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
            if (NetGame.Headless || Key == null) return;
            bool on = Making || (_startedAt.TryGetValue(Key, out float at) && Time.time - at < Kitchen.CoffeeSeconds);
            if (!on) return;
            var b = _p.Bounds;
            _puffOwed += Time.deltaTime * 2.5f;
            while (_puffOwed >= 1f) { _puffOwed -= 1f; Steam.Puff(new Vector3(b.center.x, b.max.y, b.center.z), false); }
            if (Time.time > _soundAt) { _soundAt = Time.time + 1.15f; Games.Sounds.Play("hiss", b.center, 0.3f); }
        }
    }
}
