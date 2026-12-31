using System.Collections.Generic;
using System.Linq;
using Together.Cooking;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>
    /// Who may be fired on. A friend's ship only while both fly the black flag, a merchant only by a ship that flies it, nobody in a harbor, and nothing but ships can be
    /// harmed at all. The flag counts a few seconds after it goes up and three quarters of a minute after it comes down (said in words), so nobody shoots and hides behind it.
    /// </summary>
    public static class ShipFights
    {
        public static bool Fair(Ship by, Ship at) => WhyNot(by, at) == null;
        /// <summary>Why she may not be fired on (null: she may).</summary>
        public static string WhyNot(Ship by, Ship at)
        {
            if (by == null || at == null || by == at) return "There's nobody there."; if (by.Sinking || at.Sinking) return "She is going down already."; if (InHarbor(by)) return "Not in a harbor."; if (InHarbor(at)) return $"{Cap(NameOf(at))} is in a harbor. No shooting there.";
            if (by.Merchant) return at.Merchant ? "They are friends." : FiredFirst(at, by) ? null : "She has done nothing to us.";
            if (!by.BlackNow) return by.state.blackFlag ? "The black flag has only just gone up. Give them a moment to see it." : "You don't fly the black flag.";
            if (at.Merchant) return null; return at.BlackNow ? null : $"{Cap(NameOf(at))} doesn't fly the black flag: they aren't playing pirates just now.";
        }
        /// <summary>Tied up, or within a harbor's waters.</summary>
        public static bool InHarbor(Ship s) => s != null && (!string.IsNullOrEmpty(s.state.harbor) || ShipHarbor.Near(s.transform.position, 60) != null);

        // ------------------------------------------------------------------ who fired on whom (the game that decides)

        static readonly Dictionary<(string by, string at), float> _shotAt = new Dictionary<(string, string), float>();
        public static void Provoked(Ship by, Ship at) { _shotAt[(by.key, at.key)] = Time.time; if (at.Merchant) Merchants.Attacked(at, by); }
        static bool FiredFirst(Ship who, Ship at) => _shotAt.TryGetValue((who.key, at.key), out float t) && Time.time - t < 420;
        static float _toldNot = -99; public static void NotFair(Ship by, Ship at) { if (Time.time < _toldNot + 6) return; _toldNot = Time.time; by.SayAboard($"That did {NameOf(at)} no harm. {WhyNot(by, at)}"); }

        /// <summary>The nearest ship on this side that may be fired on (null: none in reach).</summary>
        public static Ship Target(Ship by, string side, float within = 650)
        {
            Ship best = null; float bd = within; foreach (var s in Ship.All)
            {
                if (s == null || s == by || !Fair(by, s)) continue; var l = by.transform.InverseTransformPoint(s.transform.position); l.y = 0; float d = l.magnitude; if (d > bd) continue; float a = Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg, want = side == "starboard" ? 90 : side == "port" ? -90 : side == "stern" ? 180 : 0; if (Mathf.Abs(Mathf.DeltaAngle(a, want)) > 48) continue; bd = d; best = s;
            }
            return best;
        }
        public static string NameOf(Ship s) => s == null ? "nobody" : !string.IsNullOrEmpty(s.state.name) ? "the " + (s.state.name.StartsWith("The ") ? s.state.name.Substring(4) : s.state.name) : s.Merchant ? "the merchant" : string.IsNullOrEmpty(s.state.owner) ? "the ship" : s.state.owner + "'s ship";
        public static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        // ------------------------------------------------------------------ odds and ends the parts share

        /// <summary>Something said to whoever plays this game.</summary>
        public static void Words(string s) { if (string.IsNullOrEmpty(s)) return; Said = s; Log("[Ships] said: " + s); var me = Media.Radio.LocalPlayer(); if (me != null && me.aiDriven) { me.LastUseSaid = s; AiHears?.Invoke(s); return; } if (!NetGame.Headless) UI.Toasts.Say("star", s, "ship" + (s.Length % 3)); }
        public static string Said; public static System.Action<string> AiHears; static void Log(string s) { if (NetGame.Headless || Application.isBatchMode) Debug.Log(s); }
        public static Vector3 Wind(Vector3 p) => ShipWind.At(p);
        /// <summary>Her state goes into the book (written down soon).</summary>
        public static void Keep(ShipState s) => ShipBook.SaveSoon();
        /// <summary>She went down: whole again at her dock, only the cargo gone.</summary>
        public static void Home(Ship s) => ShipBook.Home(s.state);
        public static bool FromHost(byte from) => from == RelayProtocol.HostId;
        /// <summary>May this player's game give her crew orders: they are aboard her, or she is theirs.</summary>
        public static bool AboardOrOwner(byte who, Ship s)
        {
            var n = NetGame.Instance; if (n == null) return false; foreach (var o in n.Others) if (o != null && o.id == who) return o.aboard == s.key || ShipBook.May(s.state, o.playerName); return false;
        }

        // ------------------------------------------------------------------ what runs all along

        sealed class Sea : MonoBehaviour
        {
            float _hello; int _knew = -1; string _room;
            void Update() { using (Hitches.Took("ships: shots and merchants")) using (ShipCost.Took(ShipCost.Of.Sea)) Now(); }
            void Now()
            {
                if (Ship.All.Count == 0 && ShipShot.Flying.Count == 0 && ShipSmoke.Count == 0 && ShipFolk.Swimmers.Count == 0) { Merchants.Tick(); return; } float dt = Mathf.Min(Time.deltaTime, 0.05f);
                ShipShot.Tick(dt); ShipSmoke.Tick(dt); GunSounds.Tick(); Merchants.Tick(); ShipLoot.Tick(dt); ShipFolk.Swimmers.Tick(dt); GunHud.Tick();
                // (come into somebody's room: how the ships there fare, and how their guns stand)
                if (!Kitchen.Decides && Time.time > _hello) { _hello = Time.time + 4f; if (_knew != Ship.All.Count && Ship.All.Count > 0) { _knew = Ship.All.Count; Ship.Say(41, ""); } } else if (Kitchen.Decides) _knew = -1;
            }
            void LateUpdate() { using (Hitches.Took("ships: shots and merchants")) using (ShipCost.Took(ShipCost.Of.Draw)) Late(); }
            static void Late() { Ship.SightLate(); ShipSmoke.Draw(); GunHud.Late(); }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void Ahead() => Together.GameScene.WhenIn(Begin);
        static void Begin()
        {
            var go = new GameObject("Ships at sea"); Object.DontDestroyOnLoad(go); go.AddComponent<Sea>(); Ship.DeckEars(); Ship.Ears[41] = (from, k, r) => { if (Kitchen.Decides) foreach (var s in Ship.All) { s.TellGuns(); s.TellHarm(); ShipLoot.TellHold(s); } ShipLoot.TellAfloat(); }; ShipLoot.Ears(); if (ShipFightTest.On) go.AddComponent<ShipFightTest>();
        }
    }
}
