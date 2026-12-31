using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Player;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>
    /// The kitchen's appliances that hold food (the microwave is a thing of its own: Microwave).
    ///
    /// The toaster: a slice of bread in each slot (hold the loaf, E on the toaster: a slice comes off), Use presses the
    /// lever down and it pops up done after half a minute; pressed down again it burns. Done toast is served onto the
    /// plate beside it.
    /// The rice cooker: rice (or any grain) and water from the tap, the lid shut, Use: it boils until the rice has drunk
    /// the water and clicks over to keep warm. Too little water and the rice is hard.
    /// The stand mixer: flour, eggs, sugar, butter, cream in its bowl, Use runs it for a few seconds: a batter, a dough,
    /// whipped cream. Use again pours it into the oven dish, tin or pan beside it (or serves it into a bowl).
    /// The pilão: things put in it are pounded with the pestle (six strokes): paçoca, alho socado, paçoca de carne seca.
    /// </summary>
    public partial class Vessel
    {
        readonly List<Vector3> _slots = new List<Vector3>();
        Transform _lever, _beater, _pestle;
        Vector3 _leverRest, _pestleRest;
        Quaternion _beaterRest = Quaternion.identity;
        float _leverAt, _beaterAngle, _spin, _poundAt = -10f, _poundTill = -10f, _microAt = -10f, _humAt;

        int Using(string what) { Kitchen.Used.TryGetValue(what + ":" + Key, out int n); return n; }
        public bool Toasting => kind == Kind.Toaster && Key != null && Using("toast") > 0;
        /// <summary>The rice cooker is cooking (1) or keeping warm (2).</summary>
        public bool RiceOn => kind == Kind.RiceCooker && Key != null && Using("rice") == 1;
        public bool KeepWarm => kind == Kind.RiceCooker && Key != null && Using("rice") == 2;
        public bool Mixing => kind == Kind.Mixer && Key != null && Using("mix") > 0;
        /// <summary>Had a moment in a running microwave just now.</summary>
        public bool InMicrowave => Time.time - _microAt < 0.6f;

        /// <summary>How many bowls of its own a set has (the rice bowls: four), 0 for a single plate or bowl.</summary>
        public int Hollows { get { if (!_measured) Measure(); return _cups.Count; } }

        /// <summary>All of it mixed (or pounded) together: a batter, a cream, a paste.</summary>
        public static bool Blended(VesselState s) => s.bits.Count > 0 && (s.method == "mix" || s.method == "pound") && s.bits.All(b => b.Blended);

        /// <summary>What goes in a toaster: a slice of bread (a loaf gives a slice at a time).</summary>
        public static bool Toasts(Ingredient i) => i != null && Dishes.InGroup("bread", i.id);

        bool LidOpen
        {
            get
            {
                var o = GetComponent<Openable>();
                var lid = o != null ? o.Parts.Find(p => p.kind == "lid") : null;
                return lid != null && lid.at > 0.05f;
            }
        }

        /// <summary>The top of it (where a rice cooker's steam comes out, and the toaster's).</summary>
        Vector3 TopPoint()
        {
            var b = _placed != null ? _placed.Bounds : new Bounds(transform.position, Vector3.one * 0.2f);
            return new Vector3(b.center.x, b.max.y, b.center.z);
        }

        /// <summary>The oven dish, tin or pan beside the mixer or the pilão to pour what was made into.</summary>
        Vessel PourTarget()
        {
            Vessel best = null;
            float bestD = 1.2f * 1.2f;
            foreach (var v in All)
            {
                if (v == null || v == this || !v.gameObject.activeInHierarchy || v.Key == null) continue;
                if (v.kind != Kind.Dish && v.kind != Kind.Tin && v.kind != Kind.Pan && v.kind != Kind.Pot) continue;
                if (v.S.dirty || v.Full >= v.Room) continue;
                float d = (v.transform.position - transform.position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = v; }
            }
            return best;
        }


        // ------------------------------------------------------------------ what Use does

        string ApplianceWord(FirstPersonController me)
        {
            var s = S;
            var held = HeldFood();
            if (held != null && held.Ing != null)
            {
                if (kind == Kind.Toaster) return Toasts(held.Ing) && !Toasting ? "add" : null;
                return held.Ing.form == "liquid" ? "pour" : "add";
            }
            var carried = CarriedFull(out _);
            if (carried != null && carried != this) return kind == Kind.Toaster || carried.ForDrink ? null : "tip";
            switch (kind)
            {
                case Kind.Toaster:
                    if (Toasting) return "pop";
                    if (s.bits.Count == 0) return null;
                    return s.bits.All(b => b.cook >= 0.5f) && PlateNear() != null ? "serve" : "toast";
                case Kind.RiceCooker:
                    if (RiceOn) return null;
                    if (s.bits.Count == 0)
                    {
                        if (s.water > 0.02f && AtSink(out _)) return "empty";
                        return s.dirty && AtSink(out _) ? "scrub" : null;
                    }
                    if (KeepWarm || Food.Doneness(s) >= 1) return "serve";
                    return "cook";
                default:
                    if (Mixing) return null;
                    if (s.bits.Count == 0) return s.dirty && AtSink(out _) ? "scrub" : null;
                    if (!Blended(s)) return kind == Kind.Mixer ? "mix" : "pound";
                    return PourTarget() != null ? "pour" : PlateNear() != null ? "serve" : null;
            }
        }

        void ApplianceUse(FirstPersonController by)
        {
            var s = S;
            string key = Key;
            if (key == null) return;
            var held = HeldFood();
            if (held != null && held.Ing != null)
            {
                if (kind == Kind.Toaster && !Toasts(held.Ing)) { Hint("Only bread goes in the toaster, a slice at a time: hold the loaf and press E on the toaster."); return; }
                if (kind == Kind.Toaster && Toasting) { Hint("It's toasting.", 2f); return; }
                Kitchen.Do("add", new JObject { ["f"] = held.GetComponent<Placed>().key, ["k"] = key });
                return;
            }
            var carried = CarriedFull(out _);
            if (carried != null && carried != this)
            {
                if (kind != Kind.Toaster && !carried.ForDrink) Kitchen.Do("tipin", new JObject { ["k"] = carried.Key, ["to"] = key });
                return;
            }
            switch (kind)
            {
                case Kind.Toaster:
                {
                    if (Toasting) { Kitchen.Do("toast", new JObject { ["k"] = key, ["do"] = "pop" }); return; }
                    if (s.bits.Count == 0) { Hint("Put a slice of bread in it: hold the bread and press E on the toaster."); return; }
                    var plate = s.bits.All(b => b.cook >= 0.5f) ? PlateNear() : null;
                    if (plate != null) Kitchen.Do("serve", new JObject { ["k"] = key, ["to"] = plate.Key });
                    else Kitchen.Do("toast", new JObject { ["k"] = key, ["do"] = "on" });
                    return;
                }
                case Kind.RiceCooker:
                {
                    if (RiceOn) { Hint("It's cooking: it clicks over to keep warm when the rice has drunk up the water."); return; }
                    if (s.bits.Count == 0)
                    {
                        if (s.water > 0.02f && AtSink(out var basin)) { Kitchen.Do("tip", new JObject { ["k"] = key, ["to"] = basin.Key }); return; }
                        if (s.dirty) { if (AtSink(out var sink)) { Kitchen.Do("scrub", new JObject { ["k"] = key }); sink.Splash(); } else Hint("It's dirty. Take it to the sink to wash it.", 3f); return; }
                        Hint("Put rice in it, then water from the faucet (about as much water as rice), shut the lid and press E.");
                        return;
                    }
                    if (KeepWarm || Food.Doneness(s) >= 1)
                    {
                        var plate = PlateNear();
                        if (plate == null) Hint("Put a plate or a bowl beside it to serve.", 3f);
                        else Kitchen.Do("serve", new JObject { ["k"] = key, ["to"] = plate.Key });
                        return;
                    }
                    if (s.water <= 0.02f) { Hint("It needs water: take it to the sink and run the faucet (about as much water as rice)."); return; }
                    if (LidOpen) { Hint("Shut the lid first.", 2.5f); return; }
                    Kitchen.Do("ricecook", new JObject { ["k"] = key });
                    return;
                }
                default:
                {
                    if (Mixing) return;
                    if (s.bits.Count == 0)
                    {
                        if (s.dirty) { if (AtSink(out var sink)) { Kitchen.Do("scrub", new JObject { ["k"] = key }); sink.Splash(); } else Hint("It's dirty. Take it to the sink to wash it.", 3f); }
                        else Hint(kind == Kind.Mixer ? "Put what you want mixed in its bowl (flour, eggs, sugar, butter, cream...), then press E to run it."
                                                     : "Put what you want pounded in it (carne seca and farinha, peanut butter and sugar, garlic and salt...), then press E to pound it.");
                        return;
                    }
                    if (!Blended(s)) { Kitchen.Do(kind == Kind.Mixer ? "mix" : "pound", new JObject { ["k"] = key }); return; }
                    var into = PourTarget();
                    if (into != null) { Kitchen.Do("tipin", new JObject { ["k"] = key, ["to"] = into.Key }); return; }
                    var dish = PlateNear();
                    if (dish != null) { Kitchen.Do("serve", new JObject { ["k"] = key, ["to"] = dish.Key }); return; }
                    Hint(kind == Kind.Mixer ? "Put an oven dish, a tin or a pan beside it to pour it in (or a bowl or a plate to serve it)." : "Put a plate or a bowl beside it to serve it (or a pan to cook it in).");
                    return;
                }
            }
        }

        // ------------------------------------------------------------------ the microwave (the game that decides calls this)

        /// <summary>A moment in a running microwave: a drink warms through, what is raw cooks (boiled if there is water
        /// or milk in it, else steamed), what was cooked already is only warmed (it stays what it was).</summary>
        public void Microwave(float dt)
        {
            _microAt = Time.time;
            var s = S;
            if (Key == null || (s.bits.Count == 0 && s.water <= 0.02f)) return;
            bool liquid = s.bits.Any(b => { var i = Food.Get(b.id); return i != null && i.form == "liquid" && !i.Brews; });
            if (ForDrink)
            {
                // (it stays hot for as long as a cup does, warmed right through in fifteen seconds)
                if (s.water > 0.05f || liquid) s.warm = Mathf.Min(kind == Kind.Cup ? Drinks.CupWarm : Drinks.PotWarm, s.warm + dt * 40f);
                foreach (var b in s.bits)
                {
                    var i = Food.Get(b.id);
                    if (i == null) continue;
                    b.rest = 0;
                    // milk comes up hot; tea and cocoa brew in what is hot round them (the water's soaking does the rest)
                    if ((i.form == "liquid" && !i.Brews) || (i.Brews && liquid && s.water <= 0.05f))
                    {
                        if (b.m != "B") { if (!string.IsNullOrEmpty(b.m) && b.cook >= 0.8f) b.how = (b.how ?? "") + b.m; b.m = "B"; b.cook = Mathf.Min(b.cook, 0.55f); }
                        b.cook = Mathf.Min(1.1f, b.cook + dt / 18f);
                    }
                }
                Kitchen.Heated(Key);
                return;
            }
            bool wet = s.water > 0.03f || liquid;
            if (s.water > 0.02f) s.warm = Mathf.Max(s.warm, Mathf.Min(150f, s.warm + dt * 10f));      // a bowl of water comes up hot (noodles soften in it)
            string method = wet ? "boil" : "steam";
            string way = Way(method).ToString();
            int before = Food.Doneness(s);
            bool any = false;
            foreach (var b in s.bits)
            {
                var ing = Food.Get(b.id);
                if (ing == null) continue;
                b.rest = 0;
                if (!string.IsNullOrEmpty(b.m) && b.cook >= 0.8f) continue;            // cooked already: only warmed through
                if (ing.Soaks && s.water > 0.02f) continue;                            // softens in the hot water
                if (b.m != way)
                {
                    if (!string.IsNullOrEmpty(b.m) && b.cook >= 0.8f) { b.how = (b.how ?? "") + b.m; b.cook = Mathf.Min(b.cook, 0.55f); }
                    b.m = way;
                }
                float t = ing.seconds * (b.cut ? 1f : 1.6f) * 0.8f;                     // (quicker than a pan)
                if (ing.Seasoning) t = Mathf.Max(t, 8f);
                b.cook = Mathf.Min(1.3f, b.cook + dt / Mathf.Max(3f, t));
                any = true;
            }
            if (any) s.method = method;
            if (wet) s.water = Mathf.Max(0f, s.water - dt / 400f);
            Kitchen.Heated(Key);
            if (any && !s.rang && Food.Doneness(s) == 1 && before != 1 && Food.Body(s).All(b => b.cook >= 0.95f)) s.rang = true;      // (the microwave pings when its time is up)
        }

        // ------------------------------------------------------------------ looks

        void RebuildToaster(VesselState s)
        {
            bool down = Toasting;
            int n = Mathf.Min(s.bits.Count, Mathf.Max(2, _slots.Count));
            for (int i = 0; i < n; i++)
            {
                Vector3 top = _slots.Count > i ? _slots[i] : _floor + new Vector3((i - 0.5f) * 0.09f, 0, 0);
                // (the slice stands in its slot: well down while it toasts, popped up after)
                float proud = down ? 0.014f : 0.055f;
                Piece("toastslice", top + Vector3.up * (proud - 0.1f), Vector3.one, 0, i);
            }
        }

        /// <summary>Someone pounded once with the pestle (everyone sees it).</summary>
        public bool PoundShow(Avatars.AvatarBody by = null)
        {
            if (!_measured) Measure();
            if (_pestle == null) return false;
            float now = Time.time; bool going = now < _poundTill && by == _pounds;
            if (!going)
            {
                _pounds = null; _poundMore = 0;
                if (by != null && by.CanReach(_pestle.position)) { var free = by.FreeHand(true); if (free != null) { _pounds = by; _poundRight = free.Value; } }
                if (_pestleSkin == null) { _pestleSkin = _pestle.GetComponentInChildren<Renderer>(); if (_pestleSkin != null) { var b = _pestleSkin.bounds; _pestleGrip = _pestle.InverseTransformPoint(b.center + transform.up * (b.extents.y * 0.34f)); _pestleLow = _pestle.InverseTransformPoint(b.center - transform.up * (b.extents.y * 0.02f)); } }
                _poundAt = now + (_pounds != null ? 0.2f : 0f); _poundHit = false;      // (once the hands are on it)
            }
            else if (now < _poundAt + PoundTime) _poundMore = Mathf.Min(_poundMore + 1, 2);
            else { _poundAt = now; _poundHit = false; }
            _poundTill = Mathf.Max(now, _poundAt) + PoundTime * (1 + _poundMore) + 0.6f;
            return true;
        }
        const float PoundTime = 0.45f;
        Avatars.AvatarBody _pounds; bool _poundRight, _poundHit = true; int _poundMore; Renderer _pestleSkin; Vector3 _pestleGrip, _pestleLow;

        void Animate(VesselState s)
        {
            if (!_measured) Measure();
            if (_lever != null)
            {
                float want = Toasting ? 1f : 0f;
                if (!Mathf.Approximately(_leverAt, want) || want > 0)
                {
                    _leverAt = Mathf.MoveTowards(_leverAt, want, Time.deltaTime * (want > _leverAt ? 6f : 12f));
                    _lever.localPosition = _leverRest + _lever.parent.InverseTransformVector(-transform.up * 0.075f * _leverAt);
                }
            }
            if (_beater != null && (Mixing || _spin > 0f))
            {
                _spin = Mathf.MoveTowards(_spin, Mixing ? 900f : 0f, Time.deltaTime * 1600f);      // (it runs up and down)
                _beaterAngle = Mathf.Repeat(_beaterAngle + Time.deltaTime * _spin, 360f);
                _beater.localRotation = Quaternion.AngleAxis(_beaterAngle, _beater.parent.InverseTransformDirection(transform.up)) * _beaterRest;
                if (Mixing && Time.time > _humAt) { _humAt = Time.time + 0.9f; Games.Sounds.Play("whirr", TopPoint(), 0.3f, 1.4f); }
            }
            if (_pestle != null)
            {
                float t = (Time.time - _poundAt) / PoundTime;
                if (t >= 1f && !_poundHit)
                {
                    _poundHit = true; Games.Sounds.Play("thud", FloorPoint, 0.6f, 0.8f);
                    if (_poundMore > 0) { _poundMore--; _poundAt = Time.time; _poundHit = false; t = 0f; }
                }
                // up, and then it falls: slow at the top, quick at the bottom
                float fall = Mathf.InverseLerp(0.6f, 1f, t), lift = t < 0f || t > 1f ? 0f : t < 0.6f ? Mathf.SmoothStep(0f, 1f, t / 0.6f) : 1f - fall * fall;
                _pestle.localPosition = _pestleRest + _pestle.parent.InverseTransformVector(transform.up * 0.16f * lift);
                if (_pounds != null)
                {
                    if (Time.time > _poundTill || _pounds.HandsBusy || !_pounds.CanReach(_pestle.position)) _pounds = null;
                    else
                    {
                        _pounds.Send(_poundRight, _pestle.TransformPoint(_pestleGrip), 0.95f, null, transform.up);
                        if (!_pounds.Holding(!_poundRight)) _pounds.Send(!_poundRight, _pestle.TransformPoint(_pestleLow), 0.95f, null, transform.up);
                        _pounds.Watch(FloorPoint);
                    }
                }
            }
        }
    }
}
