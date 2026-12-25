using System.Collections;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>-tg-storetest: the phone's Home store and property, silent. An order is paid for and its boxes come to the
    /// front door; each is built or unpacked where it is put (a chair stands, a rug lies, a frame hangs on a wall); a
    /// room given to a friend is theirs and nobody else's; their house on the street gets their deliveries.</summary>
    public class StoreTest : MonoBehaviour
    {
        int _bad;
        void Say(bool ok, string what) { if (!ok) _bad++; Debug.Log("[StoreTest] " + (ok ? "ok: " : "WRONG: ") + what); }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            yield return new WaitForSeconds(8f);
            var net = Net.NetGame.Instance;
            string me = net != null ? net.playerName : "Player";
            Wallet.Earn(me, 400f, "the test");
            yield return new WaitForSeconds(1f);

            // what things come in
            Flatpack.BoxSize("dining_chair_01", out var k1);
            var chair = Wares.AllSold().Select(c => Wares.Get(Wares.Home + c)).FirstOrDefault(w => w.cat == "seating" && Flatpack.Word(w.model) == "build" && w.size.y > 0.6f && w.size.x < 0.7f);
            var rug = Wares.AllSold().Select(c => Wares.Get(Wares.Home + c)).FirstOrDefault(w => w.size.y < 0.05f && Mathf.Max(w.size.x, w.size.z) > 1.2f);
            var frame = Wares.AllSold().FirstOrDefault(c => BuildMode.HangsOnWallId(c) && c.StartsWith("frame_wall"));
            Say(chair != null && rug != null && frame != null, $"wares to order: {chair?.model}, {rug?.model}, {frame}");
            if (chair == null || rug == null || frame == null) { Debug.Log("[StoreTest] done: missing wares"); yield break; }
            var cs = Flatpack.BoxSize(chair.model, out var ck); var rs = Flatpack.BoxSize(rug.model, out var rk);
            Say(ck == "flat" && cs.y < 0.43f, $"the {chair.name} comes flat-packed ({cs})");
            Say(rk == "roll", $"the {rug.name} comes rolled ({rs})");
            Say(Flatpack.Word(frame) == "unpack", "a frame is unpacked, not built");
            Say(Flatpack.Cost(new[] { chair.id }) > chair.price, $"delivery is added ({Food.Money(Flatpack.Cost(new[] { chair.id }))})");

            // an order: paid, and the boxes at the front door
            double before = Wallet.Mine;
            var ids = new System.Collections.Generic.List<string> { chair.id, rug.id, Wares.Home + frame };
            string said = Flatpack.OrderMine(ids);
            Say(said.StartsWith("Paid"), "ordered: " + said);
            yield return new WaitForSeconds(3f);
            Say(Wallet.Mine < before - 1, $"money went: {Food.Money(before)} → {Food.Money(Wallet.Mine)}");
            var boxes = Placed.All.Values.Where(p => p != null && p.catalogueId != null && p.catalogueId.StartsWith(Flatpack.Box + "~")).ToList();
            Say(boxes.Count == 3, $"{boxes.Count} boxes delivered: {string.Join(", ", boxes.Select(b => b.catalogueId + " at " + b.transform.position))}");
            Stock.DoorSpot(out var door, out _);
            Say(boxes.All(b => (b.transform.position - door).magnitude < 4.5f), "all at the front door");
            Say(boxes.All(b => b.GetComponent<FlatpackBox>() != null && b.GetComponent<BoxCollider>() != null), "each a box you can use");
            Say(boxes.All(b => Player.Hands.CanTake(b)), "each can be carried or dragged");

            // built where it is: each box goes and its thing is there
            foreach (var b in boxes)
            {
                string cid = Flatpack.Inside(b.catalogueId);
                if (BuildMode.HangsOnWallId(cid))
                {
                    // (delivered further out than a wall is looked for, 1.8 m: carried up beside the first box, near the house)
                    var near = b.transform.position; near.z = boxes.Max(x => x != null ? x.transform.position.z : near.z); near.z = Mathf.Max(near.z, door.z > near.z ? near.z + 1f : near.z);
                    HouseLayout.Apply(new HouseLayout.State { key = b.key, id = b.catalogueId, present = true, pos = near, rot = b.transform.rotation }, true);
                    yield return null;
                }
                var at = b.transform.position;
                string key = b.key;
                Kitchen.Do("build", new JObject { ["k"] = key, ["me"] = Flatpack.V(at + Vector3.forward * 1.5f) });
                yield return null; yield return null;
                var made = Placed.All.Values.Where(p => p != null && p.gameObject.activeInHierarchy && p.catalogueId == cid).OrderBy(p => (p.transform.position - at).sqrMagnitude).FirstOrDefault();
                bool boxGone = !Placed.All.TryGetValue(key, out var bx) || bx == null || !bx.gameObject.activeInHierarchy;
                Say(made != null && boxGone, $"{cid}: box gone {boxGone}, made at {(made != null ? made.transform.position.ToString() : "-")} ({(made != null ? (made.transform.position - at).magnitude : -1):0.00} m from the box)");
                if (made != null && BuildMode.HangsOnWallId(cid)) Say(made.Bounds.center.y - at.y > 1.0f, $"the frame hangs on a wall (its middle {made.Bounds.center.y - at.y:0.00} m up)");
                else if (made != null) Say(Mathf.Abs(made.Bounds.min.y - at.y) < 0.1f, $"the {cid} stands on the floor");
            }

            // too little money
            Wallet.Spend(me, (float)Wallet.Mine, "the test");
            yield return new WaitForSeconds(0.5f);
            said = Flatpack.OrderMine(new System.Collections.Generic.List<string> { chair.id });
            Say(said.StartsWith("Not enough"), "with nothing in the bank: " + said);

            // property: a room given to a friend's computer is theirs, and nobody else's
            var room = HousePlan.Rooms.FirstOrDefault(r => r.name.ToLowerInvariant().Contains("bedroom")) ?? HousePlan.Rooms.FirstOrDefault();
            Say(room != null, "a room to give: " + room?.FullName);
            if (room != null)
            {
                Say(Property.Set("friend-print", "Friend", "room:" + room.id, true) == null, "given to Friend");
                var inside = new Vector3(room.box.center.x, room.Floor + 0.5f, room.box.center.z);
                Say(Property.Owns("friend-print", inside), "Friend owns a spot in the middle of it");
                Say(!Property.Owns("someone-else", inside), "someone else doesn't");
                var other = HousePlan.Rooms.FirstOrDefault(r => r.id != room.id && r.storey == room.storey);
                if (other != null) Say(!Property.Owns("friend-print", new Vector3(other.box.center.x, other.Floor + 0.5f, other.box.center.z)), "nor the room next to it");
                Say(Property.Set("second-print", "Second", "room:" + room.id, true) == null && !Property.Owns("friend-print", inside) && Property.Owns("second-print", inside), "a room has one owner: given again, it moves");
                Property.Set("second-print", "Second", "room:" + room.id, false);
                Say(!Property.HasAny("second-print"), "taken back");
                Say(Property.Set(Net.Identity.Print, me, "room:" + room.id, true) != null, "the host can't be given their own house");
            }
            var plot = Street.Doc?.plots.FirstOrDefault(p => !p.shop && p.house != null);
            if (plot != null)
            {
                Property.Set("friend-print", "Friend", "plot:" + plot.id, true);
                Say(Property.DeliveryDoor("friend-print", out var fd, out _) && Street.PlotAt(new Vector2(-fd.x, -fd.z))?.id == plot.id, $"Friend's deliveries go to their own house ({plot.name}) at {fd}");
                Say(Property.Places().Any(p => p.id == "plot:" + plot.id), "the street's house is in the host's list to give");
            }
            else Debug.Log("[StoreTest] (no house on the street besides the store: plot checks skipped)");

            Debug.Log(_bad == 0 ? "[StoreTest] done: everything right" : $"[StoreTest] done: {_bad} wrong");
        }
    }
}
