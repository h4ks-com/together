using System.Collections.Generic;
using Together.Build;
using Together.Cooking;
using Together.Player;
using UnityEngine;

namespace Together.World
{
    /// <summary>A thing in one of the sky town's shops: Use buys it, there and then. What is bought stands at the buyer's feet; the one on show stays.</summary>
    public class SkyGood : MonoBehaviour, IUsable, IWorded
    {
        public string id; float _next;
        /// <summary>Set where nothing can stand at anybody's feet (the market under the sea): what is bought goes into the buyer's inventory. What the place is called.</summary>
        public string bag;
        /// <summary>The ware a model of the catalogue is sold as, if it is sold at all.</summary>
        public static string WareOf(string model) { string id = model.StartsWith("food_") ? model.Substring(5) : "home:" + model; return Wares.Get(id) != null ? id : null; }
        public string Word(FirstPersonController me) { var w = Wares.Get(id); return w == null ? null : $"buy {w.name} · {Food.Money(w.price)}"; }
        public void Use(FirstPersonController me)
        {
            var w = Wares.Get(id); if (w == null || Time.unscaledTime < _next) return; _next = Time.unscaledTime + 0.6f;
            if (Wallet.Mine < w.price - 0.001f) { UI.Toasts.Say("coin", $"The {w.name} is {Food.Money(w.price)}, and you have {Food.Money(Wallet.Mine)}.", "shop"); return; }
            if (bag != null) { if (Inventory.Full) { UI.Toasts.Say("hand", "Your inventory is full: there is nowhere to put it down here.", "shop"); return; } Shop.BagMine(id, bag); Games.Sounds.Play("ding", transform.position, 0.5f, 1.1f); return; }
            var way = me.transform.position - transform.position; way.y = 0; way = way.sqrMagnitude > 0.04f ? way.normalized : me.transform.forward; var at = me.transform.position - way * 0.55f + Vector3.up * 0.02f; var turn = Quaternion.LookRotation(way);
            Shop.BuyMine(new List<string> { id }, at + Vector3.up * 0.02f, turn, at); Games.Sounds.Play("ding", transform.position, 0.5f, 1.1f);
        }
    }
}
