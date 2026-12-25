using System;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.World;
using UnityEngine;
using UnityEngine.AI;

namespace Together.AI
{
    /// <summary>
    /// She keeps up with the house as it changes. When the host rebuilds it from the floor plan (or goes back to the
    /// house as built) she learns the rooms as they now are, is told in plain words what changed, and her map of
    /// where feet can go is drawn again from the walls that really stand. When walls, floors or ceilings are
    /// redecorated she is told that too, and she knows how the room she is in is decorated.
    /// </summary>
    public partial class AiAgent
    {
        PlanDoc _houseWas;
        bool _houseHooked, _navStale = true, _navIsYours, _haveBakedTri;
        NavMeshTriangulation _bakedTri;
        readonly Dictionary<string, string> _repainted = new Dictionary<string, string>();
        float _repaintedAt = -1;

        static PlanDoc HouseNow() => HouseBuilder.Yours && HouseBuilder.Doc != null ? PlanDoc.FromJson(HouseBuilder.Doc.ToJson()) : PlanDoc.Built();

        void LoadRooms()
        {
            _rooms.Clear();
            _storeyNames.Clear();
            foreach (var r in HousePlan.Rooms)
            {
                if (r.storey != null && r.storeyName != null) _storeyNames[r.storey] = r.storeyName;
                _rooms.Add(new Room
                {
                    id = r.id, name = r.name, storey = r.storey, kind = r.kind,
                    x0 = -r.box.max.x, x1 = -r.box.min.x, y0 = -r.box.max.z, y1 = -r.box.min.z, z = r.box.min.y, h = r.box.size.y,
                });
            }
            if (_houseHooked) return;
            _houseHooked = true;
            _houseWas = HouseNow();
            HouseBuilder.Changed += HouseChanged;
            Coverings.Painted += (surface, id) => { if (this != null) { _repainted[surface] = id ?? ""; _repaintedAt = Time.time + 4f; } };
        }

        bool _houseWasYours;
        PlanDoc _houseTold;          // the house as she last heard about it (changes are told once things settle)
        float _houseTellAt = -1f;

        void HouseChanged()
        {
            if (this == null) return;
            var now = HouseNow();
            // the host's own house taking the place of the house as built (on arriving, or on loading it) is the
            // house she lives in, not a change to it: it becomes what later changes are measured against
            bool baseline = HouseBuilder.Yours != _houseWasYours || !_arrived || Time.time - _joinedAt < 30f;
            _houseWasYours = HouseBuilder.Yours;
            _houseWas = now;
            LoadRooms();
            _named.Clear();
            _navStale = true;
            _navDirtyAt = Time.time + 0.5f;
            Debug.Log($"[AI] the house changed: {_rooms.Count} rooms now ({(HouseBuilder.Yours ? "the host's own house" : "the house as built")})");
            if (baseline || _houseTold == null) { _houseTold = now; _houseTellAt = -1f; return; }
            // the host may be in the middle of rebuilding: she is told once, about the whole of it, when it has been
            // still for a while (her map follows every change straight away)
            _houseTellAt = Time.time + 20f;
        }

        void HouseTellTick()
        {
            if (_houseTellAt < 0 || Time.time < _houseTellAt || _houseTold == null || _houseWas == null) return;
            _houseTellAt = -1f;
            string told = HouseDiff(_houseTold, _houseWas);
            _houseTold = _houseWas;
            if (told != null) Observe(told, 1);
        }

        string Host() => (_net != null ? _net.NameOf(RelayProtocol.HostId) : null) ?? "The host";

        static string Where(PlanDoc d, PlanDoc.Room r)
        {
            var st = d.StoreyOf(r.storey);
            return st != null ? $"{r.name} ({st.name.ToLowerInvariant()})" : r.name;
        }

        /// <summary>What is different about the house, in words she can use (the secret doors are left out: they are secrets).</summary>
        string HouseDiff(PlanDoc was, PlanDoc now)
        {
            var parts = new List<string>();
            float wasLow = was.storeys.Count > 0 ? was.storeys.Min(s => s.z) : 0, nowLow = now.storeys.Count > 0 ? now.storeys.Min(s => s.z) : 0;
            foreach (var s in now.storeys.Where(s => was.storeys.All(x => x.id != s.id)))
                parts.Add(s.z < wasLow ? $"a new level has been dug underneath the house, the {s.name.ToLowerInvariant()} (underground: no windows)" : $"there is a new story on top, the {s.name.ToLowerInvariant()}");
            foreach (var s in was.storeys.Where(s => now.storeys.All(x => x.id != s.id)))
                parts.Add(s.z < nowLow ? $"the {s.name.ToLowerInvariant()} has been filled in" : $"the {s.name.ToLowerInvariant()} has been taken off");
            if (now.storeys.Count != was.storeys.Count) parts.Add($"the house has {now.storeys.Count} stories now");
            var before = was.rooms.ToDictionary(r => r.id, r => r);
            var after = now.rooms.ToDictionary(r => r.id, r => r);
            var added = now.rooms.Where(r => !before.ContainsKey(r.id)).ToList();
            var gone = was.rooms.Where(r => !after.ContainsKey(r.id)).ToList();
            if (added.Count > 0) parts.Add((added.Count == 1 ? "a new room: " : "new rooms: ") + string.Join(", ", added.Take(6).Select(r => $"the {Where(now, r)}, {r.W:0.#} by {r.D:0.#} m")) + (added.Count > 6 ? $" and {added.Count - 6} more" : ""));
            if (gone.Count > 0) parts.Add((gone.Count == 1 ? "a room is gone: " : "rooms are gone: ") + string.Join(", ", gone.Take(6).Select(r => "the " + Where(was, r))) + (gone.Count > 6 ? $" and {gone.Count - 6} more" : ""));
            int changed = 0;
            foreach (var r in now.rooms)
            {
                if (!before.TryGetValue(r.id, out var o)) continue;
                if (o.name != r.name) parts.Add($"the {Where(was, o)} is now called the {r.name}");
                if (o.Outdoor != r.Outdoor) parts.Add(r.Outdoor ? $"the {Where(now, r)} is outdoors now (no walls or ceiling)" : $"the {Where(now, r)} is an indoor room now");
                bool sized = Mathf.Abs(o.W - r.W) > 0.1f || Mathf.Abs(o.D - r.D) > 0.1f;
                bool moved = Mathf.Abs(o.x0 - r.x0) > 0.1f || Mathf.Abs(o.y0 - r.y0) > 0.1f;
                if (!sized && !moved) continue;
                if (++changed > 6) continue;
                parts.Add(sized ? $"the {Where(now, r)} is {r.W:0.#} by {r.D:0.#} m now (it was {o.W:0.#} by {o.D:0.#})" : $"the {Where(now, r)} has moved over a little");
            }
            if (changed > 6) parts.Add($"{changed - 6} more rooms changed size");
            // ordinary doors, archways and windows
            var opBefore = new HashSet<string>(was.openings.Where(o => !o.Secret).Select(o => o.id));
            var opAfter = new HashSet<string>(now.openings.Where(o => !o.Secret).Select(o => o.id));
            string Kind(PlanDoc.Opening o) => o.kind == "window" ? "window" : o.kind == "door" ? "door" : "archway";
            string In(PlanDoc d, PlanDoc.Opening o)
            {
                var names = new List<string>();
                foreach (var r in d.RoomsOn(o.storey))
                    foreach (char side in o.axis == 'x' ? "EW" : "NS")
                    {
                        if (Mathf.Abs(r.Side(side) - o.pos) > 0.02f) continue;
                        var (a, b) = r.Span(side);
                        if (o.at > a && o.at < b && !names.Contains(Where(d, r))) names.Add(Where(d, r));
                    }
                return names.Count >= 2 && o.kind != "window" ? $"between the {names[0]} and the {names[1]}" : names.Count >= 1 ? $"in the {names[0]}" : "";
            }
            var newOps = now.openings.Where(o => !o.Secret && !opBefore.Contains(o.id)).ToList();
            var goneOps = was.openings.Where(o => !o.Secret && !opAfter.Contains(o.id)).ToList();
            foreach (var o in newOps.Take(5)) parts.Add($"a new {Kind(o)} {In(now, o)}".TrimEnd());
            if (newOps.Count > 5) parts.Add($"{newOps.Count - 5} more new doors or windows");
            foreach (var o in goneOps.Take(5)) parts.Add($"a {Kind(o)} {In(was, o)} is gone".Replace("  ", " "));
            if (goneOps.Count > 5) parts.Add($"{goneOps.Count - 5} more doors or windows are gone");
            foreach (var s in now.stairs.Where(s => was.stairs.All(x => x.id != s.id)))
            {
                int at = now.IndexOf(s.storey);
                if (at >= 0 && at + 1 < now.storeys.Count) parts.Add($"new stairs from the {now.storeys[at].name.ToLowerInvariant()} up to the {now.storeys[at + 1].name.ToLowerInvariant()}" + (now.RoomAt(s.storey, s.x, s.y) is PlanDoc.Room r ? $", in the {r.name}" : ""));
            }
            int stairsGone = was.stairs.Count(s => now.stairs.All(x => x.id != s.id));
            if (stairsGone > 0) parts.Add(stairsGone == 1 ? "a flight of stairs is gone" : $"{stairsGone} flights of stairs are gone");
            foreach (var l in now.lifts.Where(l => was.lifts.All(x => x.id != l.id)))
            {
                var served = now.Served(l);
                if (served.Count < 2) continue;
                parts.Add($"a new elevator ({PlanDoc.Lift.ANameOf(l.kind)}) from the {served[0].name.ToLowerInvariant()} up to the {served[served.Count - 1].name.ToLowerInvariant()}" + (now.RoomAt(l.from, l.x, l.y) is PlanDoc.Room lr ? $", in the {lr.name}" : ", outside against the wall") + " (you can call it, ride it and press for your floor)");
            }
            int liftsGone = was.lifts.Count(l => now.lifts.All(x => x.id != l.id));
            if (liftsGone > 0) parts.Add(liftsGone == 1 ? "an elevator is gone" : $"{liftsGone} elevators are gone");
            if (parts.Count == 0) return null;
            return $"{Host()} has just rebuilt part of the house (the walls really are different now, and you know your way around it as it is): " + string.Join("; ", parts) + ".";
        }

        /// <summary>The floor she stood on is gone (its storey was taken off, or its room): she is set down in the
        /// nearest room that can be walked out of.</summary>
        void Rescue()
        {
            var me = _me.transform.position;
            int hall = _rooms.FindIndex(r => r.id == "G_HallS");
            var refRoom = _rooms[hall >= 0 ? hall : 0];
            if (!NavMesh.SamplePosition(ToWorld((refRoom.x0 + refRoom.x1) / 2, (refRoom.y0 + refRoom.y1) / 2, refRoom.z + 0.1f), out var home, 4f, NavMesh.AllAreas)) return;
            var path = new NavMeshPath();
            Vector3 best = home.position; float bestD = float.MaxValue; string bestName = refRoom.name;
            foreach (var r in _rooms)
            {
                if (r.storey == "*") continue;
                var c = ToWorld((r.x0 + r.x1) / 2, (r.y0 + r.y1) / 2, r.z + 0.1f);
                float d = Vector3.Distance(c, me);
                if (d >= bestD || !NavMesh.SamplePosition(c, out var z, 1.5f, NavMesh.AllAreas) || Mathf.Abs(z.position.y - c.y) > 1f) continue;
                if (!NavMesh.CalculatePath(z.position, home.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                best = z.position; bestD = d; bestName = r.name;
            }
            var w = _walk; _walk = null; _corners = null; _me.aiMove = Vector3.zero; w?.TrySetResult("the floor you were on is gone");
            _me.Warp(best + Vector3.up * 0.05f);
            Debug.Log($"[AI] the floor she stood on is gone: set down in {bestName}");
            Observe($"The floor you were standing on is no longer there: you find yourself in the {RoomNameWithStorey(bestName)}.", 2);
        }

        // ------------------------------------------------------------------ decorating

        Room? RoomStruct(Vector3 world)
        {
            var p = ToHouse(world);
            foreach (var r in _rooms)
                if (r.storey != "*" && p.x >= r.x0 && p.x <= r.x1 && p.y >= r.y0 && p.y <= r.y1 && p.z >= r.z - 0.4f && p.z < r.z + r.h - 0.2f) return r;
            return null;
        }

        static string CoverWords(string id)
        {
            if (string.IsNullOrEmpty(id) || !Coverings.Split(id, out var c, out var w)) return "back to how it was built";
            return $"{c.name.ToLowerInvariant()} ({w.name.ToLowerInvariant()})";
        }

        /// <summary>How a room is decorated, where it has been changed from how it was built ("" if it hasn't).</summary>
        string DecorOf(string roomId)
        {
            var walls = new List<string>(); string floor = null, ceiling = null;
            foreach (var kv in Coverings.Worn)
            {
                if (!kv.Key.StartsWith(roomId + "_", StringComparison.Ordinal) || string.IsNullOrEmpty(kv.Value)) continue;
                string rest = kv.Key.Substring(roomId.Length + 1);
                if (rest.StartsWith("wall_")) { string w = CoverWords(kv.Value); if (!walls.Contains(w)) walls.Add(w); }
                else if (rest == "floor") floor = CoverWords(kv.Value);
                else if (rest == "ceiling") ceiling = CoverWords(kv.Value);
            }
            var parts = new List<string>();
            if (walls.Count > 0) parts.Add("walls in " + string.Join(" and ", walls));
            if (floor != null) parts.Add("floor of " + floor);
            if (ceiling != null) parts.Add("ceiling in " + ceiling);
            return string.Join(", ", parts);
        }

        /// <summary>Each frame: once the host has stopped painting for a few seconds, she is told what was redecorated.</summary>
        void HouseTick()
        {
            if (_repaintedAt < 0 || Time.time < _repaintedAt) return;
            _repaintedAt = -1;
            var rooms = new List<string>();
            foreach (var name in _repainted.Keys)
            {
                int cut = name.IndexOf("_wall_", StringComparison.Ordinal);
                if (cut < 0) cut = name.EndsWith("_floor") ? name.Length - 6 : name.EndsWith("_ceiling") ? name.Length - 8 : -1;
                if (cut <= 0) continue;
                string id = name.Substring(0, cut);
                if (!rooms.Contains(id)) rooms.Add(id);
            }
            _repainted.Clear();
            if (!_arrived || rooms.Count == 0) return;
            var said = new List<string>();
            foreach (var id in rooms.Take(5))
            {
                int at = _rooms.FindIndex(r => r.id == id);
                if (at < 0) continue;
                string decor = DecorOf(id);
                said.Add($"the {RoomNameWithStorey(_rooms[at].name)} now has {(decor.Length > 0 ? decor : "its walls, floor and ceiling back as they were built")}");
            }
            if (said.Count > 0) Observe($"{Host()} has been redecorating: " + string.Join("; ", said) + (rooms.Count > 5 ? $"; and {rooms.Count - 5} more rooms" : "") + ".", 3);
        }

        // ------------------------------------------------------------------ the map of the host's own house

        /// <summary>The map for a house rebuilt from its plan: drawn from the walls and floors that now stand, with the
        /// built-in stairs and the garden taken from the map the game came with.</summary>
        NavMeshData BuildYourNav()
        {
            var root = GameObject.Find("Your house");
            var doc = HouseBuilder.Doc;
            bool yours = HouseBuilder.Yours && root != null && doc != null;
            if (!yours && Street.Root == null) return null;
            var sources = new List<NavMeshBuildSource>();
            Bounds b = default; bool any = false;
            foreach (var c in yours ? root.GetComponentsInChildren<Collider>() : new Collider[0])
            {
                if (c == null || !c.enabled || c.isTrigger) continue;
                if (c.GetComponentInParent<Door>() != null || c.name.StartsWith("Hatch_", StringComparison.Ordinal)) continue;      // doors open; nobody walks on a ladder
                if (c.GetComponentInParent<LiftCar>() != null && !c.name.StartsWith("Lift_shaft_wall", StringComparison.Ordinal)) continue;      // a lift's car moves and its doors open: only its shaft stands still
                var s = new NavMeshBuildSource { transform = c.transform.localToWorldMatrix, area = 0, component = c };
                if (c is MeshCollider mc && mc.sharedMesh != null && mc.sharedMesh.isReadable) { s.shape = NavMeshBuildSourceShape.Mesh; s.sourceObject = mc.sharedMesh; }
                else if (c is BoxCollider bc) { s.shape = NavMeshBuildSourceShape.Box; s.size = bc.size; s.transform = Matrix4x4.TRS(c.transform.TransformPoint(bc.center), c.transform.rotation, c.transform.lossyScale); }
                else continue;
                sources.Add(s);
                if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
            }
            // what the plan doesn't rebuild: the stairwell and everything outside the house as it was built
            var built = PlanDoc.Built();
            float fx0 = float.MaxValue, fy0 = float.MaxValue, fx1 = float.MinValue, fy1 = float.MinValue;
            foreach (var r in built.rooms) { if (r.Outdoor) continue; fx0 = Mathf.Min(fx0, r.x0); fy0 = Mathf.Min(fy0, r.y0); fx1 = Mathf.Max(fx1, r.x1); fy1 = Mathf.Max(fy1, r.y1); }
            var sh = yours ? doc.Shaft : default(PlanDoc.Rect4);
            var v = _bakedTri.vertices; var idx = _bakedTri.indices;
            var keep = new List<int>();
            var verts = new List<Vector3>(v ?? new Vector3[0]);
            // The old map already stops a foot's width short of every edge, and the new one will again: so each kept
            // piece is first widened by that much at its outer edges (an edge that only one triangle has).
            (long, long) Key(Vector3 a, Vector3 b)
            {
                long ka = ((long)Mathf.RoundToInt(a.x * 50) * 73856093L) ^ ((long)Mathf.RoundToInt(a.y * 50) * 19349663L) ^ ((long)Mathf.RoundToInt(a.z * 50) * 83492791L);
                long kb = ((long)Mathf.RoundToInt(b.x * 50) * 73856093L) ^ ((long)Mathf.RoundToInt(b.y * 50) * 19349663L) ^ ((long)Mathf.RoundToInt(b.z * 50) * 83492791L);
                return ka < kb ? (ka, kb) : (kb, ka);
            }
            var edges = new Dictionary<(long, long), int>();
            for (int i = 0; v != null && idx != null && i + 2 < idx.Length; i += 3)
                for (int e = 0; e < 3; e++)
                {
                    var k = Key(v[idx[i + e]], v[idx[i + (e + 1) % 3]]);
                    edges.TryGetValue(k, out int n); edges[k] = n + 1;
                }
            int widened = 0;
            for (int i = 0; v != null && idx != null && i + 2 < idx.Length; i += 3)
            {
                var c = (v[idx[i]] + v[idx[i + 1]] + v[idx[i + 2]]) / 3f;
                float px = -c.x, py = -c.z;
                bool inShaft = !yours || px > sh.x0 - 0.3f && px < sh.x1 + 0.3f && py > sh.y0 - 0.3f && py < sh.y1 + 0.3f;
                bool inHouse = px > fx0 && px < fx1 && py > fy0 && py < fy1;
                if (yours && !inShaft && inHouse) continue;
                keep.Add(idx[i]); keep.Add(idx[i + 1]); keep.Add(idx[i + 2]);
                for (int e = 0; e < 3; e++)
                {
                    Vector3 a = v[idx[i + e]], b2 = v[idx[i + (e + 1) % 3]], third = v[idx[i + (e + 2) % 3]];
                    if (edges[Key(a, b2)] != 1) continue;
                    var along = b2 - a; along.y = 0;
                    var outward = new Vector3(along.z, 0, -along.x).normalized;
                    var toThird = third - a; toThird.y = 0;
                    if (Vector3.Dot(outward, toThird) > 0) outward = -outward;
                    int at = verts.Count;
                    // (a little past each end too, so the strips meet round a corner)
                    var ext = along.normalized * 0.12f;
                    verts.Add(a - ext); verts.Add(b2 + ext); verts.Add(b2 + ext + outward * 0.24f); verts.Add(a - ext + outward * 0.24f);
                    keep.Add(at); keep.Add(at + 1); keep.Add(at + 2); keep.Add(at); keep.Add(at + 2); keep.Add(at + 3);
                    keep.Add(at); keep.Add(at + 2); keep.Add(at + 1); keep.Add(at); keep.Add(at + 3); keep.Add(at + 2);      // (seen from above whichever way it was wound)
                    widened++;
                }
            }
            if (keep.Count > 0)
            {
                var mesh = new Mesh { name = "Stairs and garden", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(verts);
                mesh.SetTriangles(keep, 0);
                mesh.RecalculateBounds();
                sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Mesh, sourceObject = mesh, transform = Matrix4x4.identity, area = 0 });
                if (!any) { b = mesh.bounds; any = true; } else b.Encapsulate(mesh.bounds);
            }
            // the street: out of the front door and the gate, along the pavements, to the shop and the neighbours' gates
            int streetShapes = 0;
            void Take(GameObject sroot)
            {
                if (sroot == null) return;
                foreach (var c in sroot.GetComponentsInChildren<Collider>(true))
                {
                    if (c == null || c.isTrigger || !c.enabled) continue;
                    if (c.GetComponentInParent<Door>() != null || c.GetComponentInParent<ShopGood>() != null) continue;      // doors open; goods are on shelves
                    if (c.GetComponentInParent<LiftCar>() != null && !c.name.StartsWith("Lift_shaft_wall", StringComparison.Ordinal)) continue;      // (a lift's car and doors)
                    var s = new NavMeshBuildSource { area = 0, component = c, transform = c.transform.localToWorldMatrix };
                    if (c is MeshCollider mc && mc.sharedMesh != null)
                    {
                        if (mc.sharedMesh.isReadable) { s.shape = NavMeshBuildSourceShape.Mesh; s.sourceObject = mc.sharedMesh; }
                        else { var mb = mc.sharedMesh.bounds; s.shape = NavMeshBuildSourceShape.Box; s.size = mb.size; s.transform = c.transform.localToWorldMatrix * Matrix4x4.Translate(mb.center); }
                    }
                    else if (c is BoxCollider bc) { s.shape = NavMeshBuildSourceShape.Box; s.size = bc.size; s.transform = c.transform.localToWorldMatrix * Matrix4x4.Translate(bc.center); }
                    else continue;
                    sources.Add(s); streetShapes++;      // (the land beyond runs to the hills: the map stops at the street's own edge)
                }
            }
            // the garden round the house (its lawn, the step down from the front door, the path to the gate): part of the
            // scene, neither the house's own nor the street's
            var outside = GameObject.Find("House_Outside");
            if (outside != null)
            {
                int before = sources.Count;
                Take(outside);
                foreach (var c in outside.GetComponentsInChildren<Collider>())
                    if (c != null && c.enabled && !c.isTrigger && c.bounds.size.x < 200f && c.bounds.size.z < 200f) { if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds); }
                Debug.Log($"[AI] the yard around the house: {sources.Count - before} shapes");
            }
            // the terrace's railing (jumped over, not walked through: see FindHops): its collider's own shape, or its three sides if that can't be read
            foreach (var c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                if (c.name != "Balcony_Railing" || !c.enabled || c.isTrigger) continue;
                if (c is MeshCollider rm && rm.sharedMesh != null && rm.sharedMesh.isReadable) { sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Mesh, sourceObject = rm.sharedMesh, transform = c.transform.localToWorldMatrix, area = 0 }); Debug.Log("[AI] in the map too: " + c.name); continue; }
                var r = c.bounds; void Side(Vector3 at, Vector3 size) => sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, size = size, transform = Matrix4x4.Translate(at), area = 0 });
                if (c.name != "Balcony_Railing") { Side(r.center, r.size); continue; }      // (the sliding door's glass)
                Side(new Vector3(r.center.x, r.center.y, r.min.z + 0.05f), new Vector3(r.size.x, r.size.y, 0.1f));      // (the house is on the +z side)
                Side(new Vector3(r.min.x + 0.05f, r.center.y, r.center.z), new Vector3(0.1f, r.size.y, r.size.z)); Side(new Vector3(r.max.x - 0.05f, r.center.y, r.center.z), new Vector3(0.1f, r.size.y, r.size.z));
                Debug.Log("[AI] the terrace's railing is in the map, as three sides");
            }
            if (Street.Root != null && Street.Doc != null)
            {
                Take(Street.Root);
                foreach (var p in Street.Doc.plots) Take(Street.HouseOf(p.id));
                var e = Street.Doc.Extent(4f);
                var sb = new Bounds(PlanDoc.World((e.x0 + e.x1) / 2, (e.y0 + e.y1) / 2, 2f), new Vector3(e.x1 - e.x0, 14f, e.y1 - e.y0));
                Together.World.Ground.NavSources(sources, sb);      // (the lawns: the ground's own, World/Ground.cs)
                if (!any) { b = sb; any = true; } else b.Encapsulate(sb);
            }
            if (!any) return null;
            b.Expand(2f);
            var settings = NavMesh.GetSettingsByID(0);      // (the same as the map the game came with: see TogetherAiNav)
            settings.agentRadius = 0.22f;
            settings.agentHeight = 1.5f;
            settings.agentClimb = 0.38f;
            settings.agentSlope = 60f;      // (two pieces of the old map's stairs lean a little past 50; everything new is flat or a proper flight)
            float t0 = Time.realtimeSinceStartup;
            var data = NavMeshBuilder.BuildNavMeshData(settings, sources, b, Vector3.zero, Quaternion.identity);
            Debug.Log($"[AI] drew a new map ({(yours ? "the host's own house" : "the house as built")}{(streetShapes > 0 ? $", and the street: {streetShapes} shapes" : "")}): {sources.Count} shapes, {keep.Count / 3} pieces kept of the stairs and garden, {(Time.realtimeSinceStartup - t0) * 1000f:0} ms");
            return data;
        }

        /// <summary>Puts the right map in place: the one the game came with for the house as built, or a fresh one for
        /// the host's own house. False if there is no map at all.</summary>
        bool PlaceNavMap()
        {
            var baked = Resources.Load<NavMeshData>("HouseNav");
            if (baked == null) { Debug.LogWarning("[AI] the game came without a map of the house: walking straight at things"); return false; }
            if (!_haveBakedTri)
            {
                if (_nav.valid) NavMesh.RemoveNavMeshData(_nav);
                _nav = NavMesh.AddNavMeshData(baked);
                _bakedTri = NavMesh.CalculateTriangulation();      // (before any furniture is cut out of it)
                _haveBakedTri = true;
                _navIsYours = false;
                _navBuilt = true;
                Debug.Log($"[AI] map of the house: {_bakedTri.vertices.Length} points");
            }
            if ((HouseBuilder.Yours || Street.Root != null) && (_navStale || !_navIsYours))
            {
                var data = BuildYourNav();
                if (data != null)
                {
                    if (_nav.valid) NavMesh.RemoveNavMeshData(_nav);
                    _nav = NavMesh.AddNavMeshData(data);
                    _navIsYours = true;
                    StartCoroutine(ReachableRooms());
                }
            }
            else if (!HouseBuilder.Yours && Street.Root == null && _navIsYours)
            {
                if (_nav.valid) NavMesh.RemoveNavMeshData(_nav);
                _nav = NavMesh.AddNavMeshData(baked);
                _navIsYours = false;
                Debug.Log("[AI] back to the map of the house as built");
                StartCoroutine(ReachableRooms());
            }
            _navStale = false;
            SecretsRemap();
            LinkLifts();
            OpenedNav();
            foreach (var d in _doorWalls.Keys.Where(k => k == null).ToList()) _doorWalls.Remove(d);
            return true;
        }
    }
}
