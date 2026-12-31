using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>The cargo as one sees it: crates, barrels, sacks and bales stacked at the hold's places, by what and how much is aboard; and the sockets the Fairy Dust goes in.</summary>
    public partial class Ship
    {
        readonly List<GameObject> _stacks = new List<GameObject>(); string _stacked; Transform _hold; float _cargoLook; readonly List<GameObject> _canisters = new List<GameObject>(); string _dusted;
        /// <summary>How full the hold is, 0..1 (she lies deeper and turns slower).</summary>
        public float Laden => state == null ? 0 : Mathf.Clamp01(ShipTrade.Used(state) / (float)Mathf.Max(1, ShipTrade.Most(state)));

        /// <summary>The host: puts loot or goods in the hold; how many fitted.</summary>
        public int AddCargo(string good, int n) { var g = ShipTrade.Good(good); if (g == null || !Kitchen.Decides) return 0; n = Mathf.Min(n, ShipTrade.Room(state) / g.size); if (n <= 0) return 0; ShipTrade.Put(state, good, n, 0); ShipBook.Changed(state); return n; }
        /// <summary>The host: takes goods out; how many there were.</summary>
        public int TakeCargo(string good, int n) { if (!Kitchen.Decides) return 0; int k = ShipTrade.Take(state, good, n); if (k > 0) ShipBook.Changed(state); return k; }

        /// <summary>Is a spot (in the ship's space) in the hold, where what is set down becomes cargo?</summary>
        public bool InHold(Vector3 p)
        {
            foreach (var r in plan.rooms) if ((r.id ?? "").Contains("hold") || (r.name ?? "").ToLowerInvariant().Contains("hold")) if (p.x > r.min[0] - 0.2f && p.x < r.max[0] + 0.2f && p.z > r.min[2] - 0.2f && p.z < r.max[2] + 0.2f && p.y > r.min[1] - 0.4f && p.y < r.max[1]) return true;
            foreach (var c in plan.places) if (c.kind == "cargo" && (c.At - p).sqrMagnitude < 4f) return true; return false;
        }

        partial void TradeMade() { _hold = new GameObject("cargo").transform; _hold.SetParent(transform, false); CargoTold(); DustPorts(); }
        partial void TradeTick(float dt)
        {
            if (Time.unscaledTime < _cargoLook) return; _cargoLook = Time.unscaledTime + 0.7f; var me = Media.Radio.LocalPlayer(); bool near = me != null && (me.Aboard == this || (me.transform.position - transform.position).sqrMagnitude < 60f * 60f); if (_hold != null && _hold.gameObject.activeSelf != near) _hold.gameObject.SetActive(near);
        }

        internal void CargoTold()
        {
            string now = string.Join(";", state.cargo.Select(c => c.id + "x" + c.n)) + "|" + string.Join(";", state.stowed) + "|" + string.Join(";", state.spares.Select(q => q.Key + q.Value)); if (now != _stacked) { _stacked = now; Stack(); } string d = state.dust.Count + ":"; if (d != _dusted) { _dusted = d; Dust(); }
        }
        void Stack()
        {
            foreach (var o in _stacks) if (o != null) Destroy(o); _stacks.Clear(); if (_hold == null) return; var at = plan.Of("cargo").ToList(); if (at.Count == 0) return; bool draw = !Town.Town.Blind && !NetGame.Headless; int slot = 0; int most = ShipTrade.Most(state);
            // each good has places of its own, as many as its share of the hold; a place shows up to eight pieces
            var l = state.cargo.Where(c => c.n > 0).Select(c => (id: c.id, n: c.n, good: true)).ToList(); for (int i = 0; i < state.stowed.Count; i++) l.Add((state.stowed[i], 1, false));
            float per = most / (float)at.Count; int stow = 0;
            foreach (var c in l)
            {
                int left = c.n, size = c.good ? ShipTrade.Good(c.id)?.size ?? 1 : 2; int fits = Mathf.Max(1, Mathf.RoundToInt(per / size)); int mine = c.good ? 0 : stow++;
                while (left > 0 && slot < at.Count)
                {
                    int n = Mathf.Min(left, fits); left -= n; var pl = at[slot++]; var go = new GameObject("stack " + c.id); go.transform.SetParent(_hold, false); go.transform.localPosition = pl.At; go.transform.localRotation = Quaternion.Euler(0, pl.yaw, 0); _stacks.Add(go);
                    var st = go.AddComponent<HoldStack>(); st.ship = this; st.good = c.good ? c.id : null; st.i = mine; st.what = c.good ? ShipTrade.Name(c.id) : ShipSmall.NameOf(c.id); st.n = c.n; float side = Mathf.Clamp(Mathf.Pow(Mathf.Max(0.3f, pl.size), 1f / 3f), 0.6f, 1.6f); int show = Mathf.Clamp(Mathf.CeilToInt(n * 8f / fits), 1, 8); float high = 0.5f;
                    if (draw)
                    {
                        string kind = c.good ? ShipTrade.Good(c.id).kind : "crate"; var one = ShipSmall.Model(kind); var b = ShipSmall.BoxOf(kind); float w = Mathf.Max(0.3f, Mathf.Max(b.size.x, 0.3f) + 0.02f), d2 = Mathf.Max(b.size.z, 0.3f) + 0.02f, h = Mathf.Max(0.12f, b.size.y); int across = Mathf.Max(1, Mathf.FloorToInt(side / w)), deep = Mathf.Max(1, Mathf.FloorToInt(side / d2)), layer = across * deep;
                        for (int k = 0; k < show; k++)
                        {
                            var o = k == 0 ? one : ShipSmall.Model(kind); if (o == null) break; int y = k / layer, q = k % layer; if ((y + 1) * h > 1.9f) { Destroy(o); break; } o.transform.SetParent(go.transform, false); uint r = (uint)(slot * 31 + k * 17) * 2654435761u;
                            o.transform.localPosition = new Vector3((q % across - (across - 1) / 2f) * w, y * h, (q / across - (deep - 1) / 2f) * d2); o.transform.localRotation = Quaternion.Euler(0, (r >> 24) / 255f * 8f - 4f + ((r >> 8) % 2 == 0 ? 180 : 0), 0); high = Mathf.Max(high, (y + 1) * h);
                        }
                    }
                    var box = go.AddComponent<BoxCollider>(); box.size = new Vector3(side, high, side); box.center = new Vector3(0, high / 2, 0);
                }
            }
        }

        // ------------------------------------------------------------------ Fairy Dust

        void DustPorts()
        {
            int i = 0; foreach (var p in plan.Of("dustport")) { var go = new GameObject("dustport " + i++); go.transform.SetParent(transform, false); go.transform.localPosition = p.At; go.transform.localRotation = Quaternion.Euler(0, p.yaw, 0); var d = go.AddComponent<DustPort>(); d.ship = this; var b = go.AddComponent<BoxCollider>(); b.size = new Vector3(0.5f, 0.6f, 0.5f); b.center = new Vector3(0, 0.3f, 0); }
            _dusted = null; CargoTold();
        }
        void Dust()
        {
            foreach (var o in _canisters) if (o != null) Destroy(o); _canisters.Clear(); if (Town.Town.Blind || NetGame.Headless) return; var at = plan.Of("dustport").ToList(); if (at.Count == 0) return;
            for (int k = 0; k < state.dust.Count; k++) { var pl = at[Mathf.Min(k, at.Count - 1)]; var o = ShipSmall.Model("fairy_dust"); if (o == null) return; o.transform.SetParent(transform, false); o.transform.localPosition = pl.At + (k >= at.Count || at.Count == 1 ? Quaternion.Euler(0, pl.yaw, 0) * new Vector3((k - 1) * 0.24f, 0, 0) : Vector3.zero); o.transform.localRotation = Quaternion.Euler(0, pl.yaw, 0); _canisters.Add(o); }
        }
    }

    /// <summary>A stack in the hold: Use takes one out, onto the floor beside it (then carry it).</summary>
    public class HoldStack : MonoBehaviour, IUsable, IWorded
    {
        public Ship ship; public string good, what; public int i, n;
        public string Word(FirstPersonController me) => $"take one out ({what}{(n > 1 ? ", " + n : "")})";
        public void Use(FirstPersonController by)
        {
            var p = by.Aboard == ship ? by.AboardAt : ship.ToLocal(by.transform.position); var to = p + Quaternion.Euler(0, by.transform.eulerAngles.y - ship.TurnAt(p), 0) * new Vector3(0.45f, 0, 0.35f); if (!ship.plan.Floor(to.x, p.y, to.z, out float f)) { to = p; f = p.y; } to.y = f;
            var a = new JObject { ["ship"] = ship.key, ["i"] = i, ["at"] = new JArray(to.x, to.y, to.z) }; if (good != null) a["good"] = good; ShipAsk.Send("unload", a);
        }
    }

    /// <summary>Where the canisters go in: one from my hand, else one from the hold.</summary>
    public class DustPort : MonoBehaviour, IUsable, IWorded
    {
        public Ship ship;
        public string Word(FirstPersonController me) => "plug in Fairy Dust";
        public void Use(FirstPersonController by) { var a = new JObject { ["ship"] = ship.key }; var h = Hands.Instance != null ? Hands.Instance.Held : null; if (h != null && h.catalogueId == ShipSmall.Dust) { a["key"] = h.key; Hands.Instance.Unhand(); } else h = null; ShipAsk.Send("plug", a, (ok, said) => { ShipAsk.Say(said); if (!ok && h != null) Hands.Instance?.ComeToHand(h); }); }      // (no room for it: it stays in my hand)
    }
}
