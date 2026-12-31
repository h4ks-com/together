using System.Collections.Generic;
using System.Linq;
using Together.Cooking;
using Together.Player;
using UnityEngine;

namespace Together.Town
{
    /// <summary>What sells something by itself along a village's lanes: a soda machine, a chest of ice, a farm's eggs with a tin for the money.
    /// Use buys one, for the price painted on it (nothing painted: what it costs in any shop); where there are several kinds, the next one after that.</summary>
    public sealed class StreetSeller : MonoBehaviour, IUsable, IWorded
    {
        static readonly Dictionary<string, (string[] goods, float price, string from, string noise)> Of = new Dictionary<string, (string[], float, string, string)>
        {
            ["shore_gum_1905"] = (new[] { "chocolate" }, 1f, "the chocolate machine", "clang"),
            ["shore_sodachest_1955"] = (new[] { "cola", "lemonade" }, 2f, "the soda chest", "clink"),
            ["shore_icefreezer_1975"] = (new[] { "ice_cream" }, 0, "the ice-cream freezer", "soft"),
            ["shore_vending_1995"] = (new[] { "cola", "lemonade", "sparkling_water" }, 0, "the soda machine", "tock"),
            ["shore_eggbox"] = (new[] { "egg" }, 0, "the farm's egg stall", "tock"),
            ["shore_fruitstand"] = (new[] { "apple", "pear" }, 0, "the fruit stand", "soft"),
        };
        public static IEnumerable<string> Kinds => Of.Keys;
        public static bool Is(string kind) => kind != null && Of.ContainsKey(kind);
        /// <summary>What comes out of one the nth time, what it costs there, and what the place is called.</summary>
        public static (Ware ware, float price, string from) Next(string kind, int n) { if (!Is(kind)) return (null, 0, null); var s = Of[kind]; var w = Wares.Get(s.goods[Mathf.Abs(n) % s.goods.Length]); return (w, s.price > 0 ? s.price : w?.price ?? 0, s.from); }

        public string kind; int _n; float _next;
        public string Word(FirstPersonController me) { var (w, price, _) = Next(kind, _n); return w == null ? null : $"buy {w.name} \u00b7 {Food.Money(price)}"; }
        public void Use(FirstPersonController me)
        {
            var (w, price, _) = Next(kind, _n); if (w == null || Time.unscaledTime < _next) return; _next = Time.unscaledTime + 0.8f;
            if (Wallet.Mine < price - 0.001f) { UI.Toasts.Say("coin", $"The {w.name} is {Food.Money(price)}, and you have {Food.Money(Wallet.Mine)}.", "shop"); return; }
            var way = me.transform.position - transform.position; way.y = 0; way = way.sqrMagnitude > 0.04f ? way.normalized : me.transform.forward;
            Shop.StreetMine(kind, _n++, me.transform.position - way * 0.5f + Vector3.up * 0.02f, Quaternion.LookRotation(way)); Games.Sounds.Play(Of[kind].noise, transform.position, 0.6f, 0.9f);
        }
    }
}
