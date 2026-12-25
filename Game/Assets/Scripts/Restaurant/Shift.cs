using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Cooking;
using UnityEngine;

namespace Together.Restaurant
{
    /// <summary>
    /// One shift at a restaurant, from the Open sign being turned to it being closed: its kind (Rush or Relaxed), the
    /// clock, the money taken, the streak of right dishes, who worked. Kept by the host's game.
    /// </summary>
    public class Shift
    {
        public const string Rush = "rush", Relaxed = "relaxed";

        public string mode = Rush;
        public string signKey, place, openedBy;
        public float started, length;            // length 0: open until someone closes it
        public bool closing, paidOut;
        /// <summary>Opened by the restaurant's own cook in its hours, not by a player at the sign.</summary>
        public bool byStaff;
        public float closingAt = -1;
        public string closeWhy;
        public float takings, tips, costs;
        public int served, poor, sentBack, walkedOut, sentAway, streak, best, nextId = 1, arrived;
        public float nextDinerAt;
        public List<Menu.Dish> menu = new List<Menu.Dish>();
        public readonly Dictionary<string, float> present = new Dictionary<string, float>();
        public readonly HashSet<string> jobs = new HashSet<string>();
        public float sampled;
        public readonly Dictionary<string, float> paid = new Dictionary<string, float>();      // what each worker was paid at the end
        public float restockAt;

        public bool IsRush => mode == Rush;
        public float Pot => takings + tips;
        public float Left => length > 0 ? Mathf.Max(0f, started + length - Time.time) : -1f;
        public float Elapsed => Time.time - started;

        // how the two kinds of shift go
        public float CookSpeed => IsRush ? 3f : 1f;
        public float SeatPatience => IsRush ? 70f : 360f;
        public float FoodPatience => IsRush ? 150f : 900f;
        public float Reading => IsRush ? 5f : 18f;
        public float BiteEvery => IsRush ? 2.2f : 5f;
        public int Servings => IsRush ? 4 : 3;

        /// <summary>Seconds until the next diner comes: about every 25 s in a rush (sooner with more hands), every two to four
        /// minutes when relaxed.</summary>
        public float Gap(int workers, System.Random rnd)
        {
            if (IsRush) return 25f / (1f + 0.35f * Mathf.Max(0, workers - 1)) * (0.75f + (float)rnd.NextDouble() * 0.5f);
            return 120f + (float)rnd.NextDouble() * 120f;
        }

        /// <summary>The tip on a right plate: more the less they waited, the better it was cooked, and (in a rush) the
        /// longer the run of right dishes. To 10p.</summary>
        public float Tip(float price, float patienceLeft, float quality)
        {
            float pct = 0.05f + 0.15f * Mathf.Clamp01(patienceLeft) + (IsRush ? 0.04f * Mathf.Min(streak, 5) : 0f);
            if (quality < 0.85f) pct *= 0.6f;
            return Mathf.Round(price * pct * 10f) / 10f;
        }

        /// <summary>Who worked: did a job (cooked or served a plate that was eaten, or washed up there), or was in the
        /// restaurant for a fifth of the shift.</summary>
        public List<string> Workers()
        {
            float need = Mathf.Max(1f, sampled * 0.2f);
            var w = present.Where(kv => kv.Value >= need).Select(kv => kv.Key).Concat(jobs).Where(n => !string.IsNullOrEmpty(n)).Distinct().OrderBy(n => n).ToList();
            return w;
        }

        public string Kind => IsRush ? "Rush" : "Relaxed";
    }

    /// <summary>The restaurant's larder: what the menu needs, put in the fridge (and the cupboards when it is full).</summary>
    public static class Larder
    {
        /// <summary>Food of this kind on the restaurant's land (in the fridge, the cupboards, on the worktop).</summary>
        static int Have(Site site, string ingredient)
        {
            string id = "food_" + ingredient;
            int n = 0;
            foreach (var p in Placed.All.Values)
                if (p != null && p.gameObject.activeInHierarchy && p.catalogueId == id && site.OnLand(p.transform.position) && site.Inside(p.transform.position + Vector3.up * 0.05f)) n++;
            return n;
        }

        /// <summary>Tops the kitchen up with what the menu needs for this many of each dish. Returns how many things went in.</summary>
        public static int TopUp(Site site, List<Menu.Dish> menu, int servings)
        {
            var need = Menu.Needs(menu, servings);
            var want = new List<string>();
            foreach (var kv in need.OrderBy(k => k.Key))
            {
                int have = Have(site, kv.Key);
                for (int i = have; i < kv.Value; i++) want.Add("food_" + kv.Key);
            }
            if (want.Count == 0) return 0;
            int done = 0;
            var places = site.fridges.Concat(site.cupboards).ToList();
            foreach (var o in places)
            {
                if (done >= want.Count) break;
                done += Fill(o, want.Skip(done).ToList());
            }
            if (done < want.Count) Debug.Log($"[Restaurant] the fridge and cupboards are full: {want.Count - done} things left out");
            return done;
        }

        static void Put(string id, Vector3 pos, Quaternion rot)
            => HouseLayout.Apply(new HouseLayout.State { key = HouseLayout.NewKey(), id = id, present = true, pos = pos, rot = rot }, true);

        /// <summary>Stands things in rows on the shelves of a fridge or cupboard, where there is room. (As the house's own
        /// kitchen is stocked.)</summary>
        static int Fill(Openable o, List<string> ids)
        {
            var spaces = o.Spaces.ToList();
            if (spaces.Count == 0) return 0;
            var own = o.GetComponentInParent<Placed>();
            int done = 0;
            foreach (string id in ids)
            {
                var prefab = Resources.Load<GameObject>("Catalogue/" + id);
                if (prefab == null) continue;
                var box = prefab.GetComponent<BoxCollider>();
                Vector3 size = box != null ? box.size : Vector3.one * 0.1f;
                bool put = false;
                foreach (var sp in spaces)
                {
                    var b = sp.box;
                    if (size.y > b.size.y + 0.02f) continue;
                    Transform space = sp.part != null ? sp.part.t : o.transform;
                    for (float z = b.max.z - 0.02f - size.z / 2; z > b.min.z + size.z / 2 && !put; z -= size.z + 0.015f)
                        for (float x = b.min.x + 0.015f + size.x / 2; x < b.max.x - 0.01f - size.x / 2 && !put; x += 0.03f)
                        {
                            Vector3 world = space.TransformPoint(new Vector3(x, b.min.y + 0.002f, z));
                            float look = Mathf.Min(0.1f, b.size.y * 0.5f);
                            float top = float.NegativeInfinity;
                            foreach (var hit in Physics.RaycastAll(world + Vector3.up * look, Vector3.down, look + 0.03f, ~0, QueryTriggerInteraction.Ignore))
                                if (hit.collider.transform.IsChildOf(o.transform) && hit.collider.GetComponentInParent<Placed>() == own) top = Mathf.Max(top, hit.point.y);
                            if (top > world.y) world.y = top + 0.001f;
                            Physics.SyncTransforms();
                            bool taken = Physics.OverlapBox(world + o.transform.up * (size.y * 0.5f + 0.006f), size * 0.48f, o.transform.rotation, ~0, QueryTriggerInteraction.Ignore)
                                .Any(c => c.GetComponentInParent<Placed>() is Placed p && p != own && !c.transform.IsChildOf(o.transform));
                            if (taken) continue;
                            Put(id, world, o.transform.rotation);
                            put = true;
                        }
                    if (put) break;
                }
                if (put) done++;
                else break;      // (full)
            }
            return done;
        }
    }
}
