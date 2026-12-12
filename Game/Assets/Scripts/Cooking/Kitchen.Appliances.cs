using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>
    /// The appliances, decided by one game for the room: the toaster's half minute, the rice cooker's boil until the
    /// water is drunk up, the mixer's run, the pilão's strokes, the microwave's thirty seconds a press (sparks if metal
    /// is in it). What each one is doing is kept in Used ("toast:key", "rice:key", "mix:key", "pound:key",
    /// "micro:key"), which every game is told.
    /// </summary>
    public partial class Kitchen
    {
        public const float ToastSeconds = 30f, MixSeconds = 6f, MicroSeconds = 30f, MicroMost = 300f;
        public const int PoundStrokes = 6;

        readonly Dictionary<string, float> _toastLeft = new Dictionary<string, float>(), _mixLeft = new Dictionary<string, float>(), _microLeft = new Dictionary<string, float>();
        readonly Dictionary<string, (int by, string who)> _startedBy = new Dictionary<string, (int, string)>();
        float _microCheckAt, _cleanAt;

        static Vessel VesselOf(string key)
        {
            if (key == null || !Placed.All.TryGetValue(key, out var p) || p == null) return null;
            return p.GetComponent<Vessel>();
        }

        /// <summary>What sparks in a microwave: pans, metal cups, cutlery, tins, the kettle.</summary>
        public static bool Metal(string id)
        {
            if (id == null) return false;
            switch (id)
            {
                case "cook_pan": case "cook_pot": case "wok": case "chugunok": case "cuscuzeira": case "cook_roasting_tin": case "podstakannik":
                case "garrafa_termica": case "fork": case "table_knife": case "spoon": case "teaspoon": case "cutlery_tray": case "kettle":
                case "samovar": case "cook_board": case "coffee_machine": case "toaster":
                    return true;
            }
            var i = id.StartsWith("food_") ? Food.Get(id) : null;
            return i != null && i.pack == "tin" && !Food.IsChopped(id);
        }

        /// <summary>The toaster's crumbs fall in its tray and the pilão is wiped out: neither goes to the sink.</summary>
        static bool Crumbless(string k) { var v = VesselOf(k); return v != null && (v.kind == Vessel.Kind.Toaster || v.kind == Vessel.Kind.Mortar); }

        // ------------------------------------------------------------------ the toaster

        void ToastDo(JObject a, int by, string who)
        {
            string k = (string)a["k"];
            var v = VesselOf(k);
            if (v == null || v.kind != Vessel.Kind.Toaster) return;
            switch ((string)a["do"])
            {
                case "on":
                    if (_toastLeft.ContainsKey(k) || Of(k).bits.Count == 0) return;
                    _toastLeft[k] = ToastSeconds;
                    _startedBy[k] = (by, who);
                    Used["toast:" + k] = 1;
                    var s = Of(k);
                    s.cookId = by; s.cookName = who; s.dish = null;
                    OthersChanged(); Changed(k);
                    Fx("toast", k, "on", by);
                    break;
                case "pop":
                    if (!_toastLeft.ContainsKey(k)) return;
                    PopUp(k, false);
                    break;
            }
        }

        void PopUp(string k, bool timeUp)
        {
            _toastLeft.Remove(k);
            Used.Remove("toast:" + k);
            var s = Of(k);
            s.dish = null;
            OthersChanged(); Changed(k);
            Fx("toast", k, "pop");
            if (!timeUp || s.bits.Count == 0) return;
            bool burnt = Food.Doneness(s) == 2;
            Moment(burnt ? "burning" : "ready", k, burnt ? "The toast is burnt!" : "The toast has popped up.");
        }

        // ------------------------------------------------------------------ the rice cooker

        void RiceDo(string k, int by, string who)
        {
            var v = VesselOf(k);
            if (v == null || v.kind != Vessel.Kind.RiceCooker) return;
            var s = Of(k);
            if (s.bits.Count == 0 || s.water <= 0.02f) return;
            Used["rice:" + k] = 1;
            s.cookId = by; s.cookName = who; s.rang = false; s.dish = null;
            OthersChanged(); Changed(k);
            Fx("rice", k, "on", by);
            Happened?.Invoke("add", k, who + " switched the rice cooker on");
        }

        // ------------------------------------------------------------------ the mixer and the pilão

        void MixDo(string k, int by, string who)
        {
            var v = VesselOf(k);
            if (v == null || v.kind != Vessel.Kind.Mixer || _mixLeft.ContainsKey(k) || Of(k).bits.Count == 0) return;
            _mixLeft[k] = MixSeconds;
            _startedBy[k] = (by, who);
            Used["mix:" + k] = 1;
            OthersChanged();
            Fx("mix", k, "on", by);
        }

        void PoundDo(string k, int by, string who)
        {
            var v = VesselOf(k);
            if (v == null || v.kind != Vessel.Kind.Mortar || Of(k).bits.Count == 0) return;
            Used.TryGetValue("pound:" + k, out int n);
            n++;
            Fx("pound", k, null, by);
            if (n < PoundStrokes) { Used["pound:" + k] = n; OthersChanged(); return; }
            Used.Remove("pound:" + k);
            OthersChanged();
            Blend(k, 'P', "pound", by, who);
        }

        /// <summary>Everything in the mixer or the pilão is one thing now: a batter, a dough, a cream, a paste.</summary>
        void Blend(string k, char letter, string method, int by, string who)
        {
            var s = Of(k);
            if (s.bits.Count == 0) return;
            foreach (var b in s.bits)
            {
                if (b.how == null) b.how = "";
                if (b.how.IndexOf(letter) < 0) b.how += letter;
                b.cut = true;
            }
            s.method = method; s.stirs++; s.dish = null; s.rang = false; s.dirty = false;
            s.cookId = by; s.cookName = who;
            Changed(k);
            string name = Food.DishName(s);
            Fx(method == "mix" ? "mixed" : "pounded", k, (method == "mix" ? "Mixed: " : "Pounded: ") + name + ".", by);
            Happened?.Invoke("add", k, who + (method == "mix" ? " mixed " : " pounded ") + name);
        }

        // ------------------------------------------------------------------ the microwave

        void MicroDo(JObject a, int by, string who)
        {
            string k = (string)a["k"];
            var m = Microwave.ByKey(k);
            if (m == null) return;
            switch ((string)a["do"])
            {
                case "start":
                {
                    if (m.DoorOpen) { Fx("hint", k, "Shut the door first.", by); return; }
                    _microLeft.TryGetValue(k, out float left);
                    _microLeft[k] = Mathf.Min(MicroMost, left + MicroSeconds);
                    _startedBy[k] = (by, who);
                    Used["micro:" + k] = 1;
                    _microCheckAt = 0;
                    OthersChanged();
                    Fx("micro", k, left > 0 ? "more" : "on", by);
                    if (left > 0) Fx("hint", k, Mathf.CeilToInt(_microLeft[k]) + " seconds.", by);
                    break;
                }
                case "stop": if (_microLeft.ContainsKey(k)) MicroStop(k, "stop"); break;
            }
        }

        void MicroStop(string k, string how)
        {
            _microLeft.Remove(k);
            Used.Remove("micro:" + k);
            OthersChanged();
            Fx("micro", k, how);
        }

        // ------------------------------------------------------------------ every frame

        void AppliancesTick(float dt)
        {
            // the toaster: heat until its time is up, then up it pops
            if (_toastLeft.Count > 0)
                foreach (var k in _toastLeft.Keys.ToList())
                {
                    var v = VesselOf(k);
                    if (v == null || !v.gameObject.activeInHierarchy || Of(k).bits.Count == 0) { PopUp(k, false); continue; }
                    v.HeatAs(dt, "bake");
                    _toastLeft[k] -= dt;
                    if (_toastLeft[k] <= 0) PopUp(k, true);
                }
            // the mixer runs for a few seconds
            if (_mixLeft.Count > 0)
                foreach (var k in _mixLeft.Keys.ToList())
                {
                    _mixLeft[k] -= dt;
                    if (_mixLeft[k] > 0) continue;
                    _mixLeft.Remove(k);
                    Used.Remove("mix:" + k);
                    OthersChanged();
                    _startedBy.TryGetValue(k, out var who);
                    Blend(k, 'X', "mix", who.by, who.who ?? "Someone");
                }
            // the rice cooker boils until the rice has drunk the water, then keeps it warm
            foreach (var v in Vessel.All)
            {
                if (v == null || v.kind != Vessel.Kind.RiceCooker || v.Key == null || !v.gameObject.activeInHierarchy) continue;
                string k = v.Key;
                if (!Used.TryGetValue("rice:" + k, out int st) || st == 0) continue;
                var s = Of(k);
                if (s.bits.Count == 0) { Used.Remove("rice:" + k); OthersChanged(); continue; }
                if (st != 1) continue;
                v.HeatAs(dt, "boil");
                s.water = Mathf.Max(0f, s.water - dt / 250f);
                bool done = Food.Body(s).All(b => b.cook >= 1.05f);
                if (s.water > 0.02f && !done) continue;
                s.water = 0f;
                Used["rice:" + k] = 2;
                OthersChanged(); Changed(k);
                Fx("rice", k, "done");
                if (!s.rang) { s.rang = true; Moment(Food.Doneness(s) >= 1 ? "ready" : "burning", k, Food.Doneness(s) >= 1 ? "The rice cooker has clicked over to keep warm: the " + Food.DishName(s) + " is ready." : "The rice cooker clicked off, but the water ran out first: the rice is hard."); }
            }
            // microwaves
            if (_microLeft.Count > 0)
            {
                bool check = Time.time > _microCheckAt;
                if (check) _microCheckAt = Time.time + 0.5f;
                foreach (var k in _microLeft.Keys.ToList())
                {
                    var m = Microwave.ByKey(k);
                    if (m == null) { _microLeft.Remove(k); Used.Remove("micro:" + k); OthersChanged(); continue; }
                    if (m.DoorOpen) { MicroStop(k, "stop"); continue; }
                    if (check)
                    {
                        string metal = m.MetalInside();
                        if (metal != null)
                        {
                            MicroStop(k, "spark");
                            _startedBy.TryGetValue(k, out var who);
                            Fx("hint", k, "Sparks! Metal doesn't go in the microwave: take the " + metal + " out.", who.by);
                            Happened?.Invoke("burning", k, "Sparks flew in the microwave: there was a " + metal + " in it");
                            continue;
                        }
                    }
                    foreach (var v in m.VesselsInside()) v.Microwave(dt);
                    _microLeft[k] -= dt;
                    if (_microLeft[k] > 0) continue;
                    MicroStop(k, "done");
                    Happened?.Invoke("ready", k, "The microwave pinged");
                }
            }
            // the toaster's crumbs fall in its tray and the pilão is wiped: neither waits to be washed
            if (Time.unscaledTime > _cleanAt)
            {
                _cleanAt = Time.unscaledTime + 1f;
                // one left running when the house was saved (or by a game that has gone): it carries on here
                foreach (var key in Used.Keys.ToList())
                {
                    int c = key.IndexOf(':');
                    if (c < 0) continue;
                    string what = key.Substring(0, c), k = key.Substring(c + 1);
                    if (what == "toast" && !_toastLeft.ContainsKey(k)) _toastLeft[k] = ToastSeconds * 0.25f;
                    else if (what == "mix" && !_mixLeft.ContainsKey(k)) _mixLeft[k] = 1f;
                    else if (what == "micro" && !_microLeft.ContainsKey(k)) { Used.Remove(key); OthersChanged(); }
                }
                foreach (var v in Vessel.All)
                {
                    if (v == null || v.Key == null || (v.kind != Vessel.Kind.Toaster && v.kind != Vessel.Kind.Mortar)) continue;
                    var s = Of(v.Key);
                    if (s.dirty && s.bits.Count == 0) { s.dirty = false; s.scrubs = 0; Changed(v.Key); }
                }
            }
        }
    }
}
