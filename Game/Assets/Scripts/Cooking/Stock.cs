using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>
    /// What the kitchen starts with, put where it belongs the first time the house is played: food in the fridge and
    /// the pantry, pans in the cupboards by the cooker, plates and bowls in the wall cupboard, the chopping board on
    /// the worktop. Everything is an ordinary thing afterwards (moved, eaten, bought again).
    /// </summary>
    public static class Stock
    {
        /// <summary>The game that decides, once per saved house.</summary>
        public static void IfNew()
        {
            if (!Kitchen.Decides) return;
            var net = NetGame.Instance;
            if (net != null) Wallet.Daily(net.playerName);
            if (Kitchen.Stocked) return;
            if (Placed.All.Values.Any(p => p != null && p.catalogueId != null && (p.catalogueId.StartsWith("food_") || p.catalogueId.StartsWith("cook_")))) { Kitchen.Stocked = true; Kitchen.SaveSoon(); return; }
            var fridge = Find("fridge");
            var pantry = Find("pantry");
            var run = Find("kitchen_run_long");
            var wall = Find("kitchen_wall_double");
            if (fridge == null && run == null) { Debug.Log("[Cook] no kitchen to stock in this house"); return; }
            int n = 0;
            if (fridge != null)
            {
                n += Fill(fridge, s => s.name.StartsWith("shelf_1"), "milk", "butter", "cheese", "egg", "egg", "egg");
                n += Fill(fridge, s => s.name.StartsWith("shelf_2"), "chicken", "bacon", "sausage", "egg", "egg", "egg");
                n += Fill(fridge, s => s.name.StartsWith("shelf_3"), "fish", "steak", "strawberry", "tomato", "tomato");
                n += Fill(fridge, s => s.name.Contains("crisper"), "carrot", "carrot", "pepper", "broccoli", "mushroom", "mushroom");
            }
            var dry = pantry ?? run;
            if (dry != null)
            {
                n += Fill(dry, s => s.name == "shelf_3" || pantry == null, "pasta", "rice", "flour", "sugar");
                n += Fill(dry, s => s.name == "shelf_4" || pantry == null, "bread", "chocolate", "banana", "banana", "apple", "apple");
                n += Fill(dry, s => s.name == "shelf_2" || pantry == null, "potato", "potato", "potato", "onion", "onion");
            }
            if (run != null)
            {
                n += FillIds(run, s => s.name == "cupboard_2_floor", "cook_pot", "cook_dish");
                n += FillIds(run, s => s.name == "cupboard_2_shelf", "cook_bowl", "cook_bowl");
            }
            var plates = wall ?? run;
            if (plates != null) n += FillIds(plates, s => s.name.EndsWith("_floor") || s.name.EndsWith("_shelf"), "cook_plate", "cook_plate", "cook_plate", "cook_plate");
            // the pan on the cooker, the board on the worktop
            var cooker = Cooker.All.FirstOrDefault(c => c != null && c.GetComponent<HouseOpenable>() != null) ?? Cooker.All.FirstOrDefault(c => c != null);
            if (cooker != null) { Put("cook_pan", cooker.RingPoint(0), cooker.transform.rotation); n++; }
            var spot = GameObject.Find("Spot_ChoppingBoard");
            if (spot != null) { Put("cook_board", spot.transform.position, spot.transform.rotation); n++; }
            else if (run != null)
            {
                var b = Bounds(run.gameObject);
                Put("cook_board", new Vector3(b.center.x, b.max.y, b.center.z) + run.transform.right * (b.size.x > b.size.z ? b.extents.x : b.extents.z) * 0.55f, run.transform.rotation); n++;
            }
            Kitchen.Stocked = true;
            Kitchen.SaveSoon();
            Debug.Log($"[Cook] the kitchen is stocked: {n} things");
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs.Length > 0 ? rs[0].bounds : new Bounds(go.transform.position, Vector3.one * 0.3f);
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>The house's own piece of this sort if it has one (the fitted fridge), else any.</summary>
        static Openable Find(string model)
        {
            Openable any = null;
            foreach (var o in Openable.All)
            {
                if (o == null || !o.gameObject.activeInHierarchy || o.Model == null || !o.Model.Contains(model)) continue;
                if (o.GetComponent<HouseOpenable>() != null) return o;
                any = any ?? o;
            }
            return any;
        }

        static void Put(string id, Vector3 pos, Quaternion rot)
            => HouseLayout.Apply(new HouseLayout.State { key = HouseLayout.NewKey(), id = id, present = true, pos = pos, rot = rot }, true);

        static int Fill(Openable o, System.Func<Openable.Space, bool> which, params string[] ingredients)
            => FillIds(o, which, ingredients.Select(i => "food_" + i).ToArray());

        /// <summary>Stands these things in a row (then another row behind) on the floors of the chosen spaces.</summary>
        static int FillIds(Openable o, System.Func<Openable.Space, bool> which, params string[] ids)
        {
            var spaces = o.Spaces.Where(which).ToList();
            if (spaces.Count == 0) spaces = o.Spaces.ToList();
            if (spaces.Count == 0) return 0;
            int si = 0, done = 0;
            float x = 0, z = 0, rowDepth = 0;
            bool started = false;
            foreach (string id in ids)
            {
                var prefab = Resources.Load<GameObject>("Catalogue/" + id);
                if (prefab == null) { Debug.LogWarning("[Cook] nothing in the catalogue called " + id); continue; }
                var box = prefab.GetComponent<BoxCollider>();
                Vector3 size = box != null ? box.size : Vector3.one * 0.1f;
                for (int tries = 0; tries < spaces.Count * 2 + 1; tries++)
                {
                    var sp = spaces[si % spaces.Count];
                    var b = sp.box;
                    if (!started) { x = b.min.x + 0.015f; z = b.max.z - 0.02f; rowDepth = 0; started = true; }      // (models face -z: the back of a space is its +z side... the front row goes nearest the door)
                    if (x + size.x > b.max.x - 0.01f && x > b.min.x + 0.02f) { x = b.min.x + 0.015f; z -= rowDepth + 0.015f; rowDepth = 0; }
                    if (z - size.z < b.min.z || size.y > b.size.y + 0.02f && spaces.Count > 1 && tries < spaces.Count)
                    {
                        si++; started = false;
                        continue;
                    }
                    Vector3 local = new Vector3(x + size.x / 2f, b.min.y + 0.002f, z - size.z / 2f);
                    Transform space = sp.part != null ? sp.part.t : o.transform;
                    Put(id, space.TransformPoint(local), o.transform.rotation);
                    x += size.x + 0.015f;
                    rowDepth = Mathf.Max(rowDepth, size.z);
                    done++;
                    break;
                }
            }
            return done;
        }

        /// <summary>Just inside the front door, facing in: where a delivery is left.</summary>
        public static void DoorSpot(out Vector3 at, out Quaternion rot)
        {
            // the door with the outside on one side of it that is nearest the kitchen (or the first one found)
            Vector3 kitchen = Vector3.zero;
            var fridge = Find("fridge");
            if (fridge != null) kitchen = fridge.transform.position;
            float best = float.MaxValue;
            at = kitchen + Vector3.forward; rot = Quaternion.identity;
            bool found = false;
            foreach (var d in World.Door.All)
            {
                if (d == null || d.secret || d.Along == Vector3.zero) continue;
                Vector3 across = Vector3.Cross(Vector3.up, d.Along).normalized;
                Vector3 mid = d.Doorway + Vector3.up * 0.3f;
                var a = HousePlan.At(mid + across * 0.9f); var b = HousePlan.At(mid - across * 0.9f);
                if ((a == null) == (b == null)) continue;      // both inside, or both out
                Vector3 inward = a != null ? across : -across;
                float dist = (d.Doorway - kitchen).sqrMagnitude + (Mathf.Abs(d.Doorway.y - kitchen.y) > 1.5f ? 1e6f : 0f);
                if (dist >= best) continue;
                best = dist; found = true;
                var room = a ?? b;
                at = d.Doorway + inward * 0.9f + d.Along * 0.0f;
                at.y = room.Floor;
                rot = Quaternion.LookRotation(inward, Vector3.up);
            }
            if (!found)
            {
                var me = Together.Media.Radio.LocalPlayer();
                if (me != null) { at = me.transform.position + me.transform.forward * 0.9f; rot = me.transform.rotation; }
            }
            if (Physics.Raycast(at + Vector3.up * 1.0f, Vector3.down, out var hit, 2.5f, ~0, QueryTriggerInteraction.Ignore)) at.y = hit.point.y;
        }
    }
}
