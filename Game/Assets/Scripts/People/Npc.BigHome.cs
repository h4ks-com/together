using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Love;
using Together.Net;
using Together.World;
using UnityEngine;
using UnityEngine.AI;

namespace Together.Build
{
    /// <summary>
    /// The big house as somebody's home. One of the street's people who marries someone living there, and lives with
    /// them (Love/Hearts.cs), moves in: their home is "big". The host can also have anyone live in (the People
    /// screen, Where they live): a lodger, with a spare bedroom. The map they walk by then takes in the house itself (its
    /// walls, floors, stairs and furniture, as they stand), they know its downstairs rooms and a bedroom, they have a
    /// key to its outside doors and lock them again behind them, and they keep none of it as their own to guard:
    /// it is the players' house, and nobody is a visitor in it.
    /// </summary>
    public partial class Npc
    {
        static StreetDoc.Plot _bigPlot;
        static PlanDoc _builtDoc;

        /// <summary>The plan of the big house as it stands: the host's own, or the house as built.</summary>
        internal static PlanDoc BigDoc
        {
            get
            {
                var d = HouseBuilder.Doc;
                if (d != null && d.storeys.Count > 0) return d;
                return _builtDoc ??= PlanDoc.Built();
            }
        }

        /// <summary>The big house, as the plot somebody lives on (it is no plot of the street's own).</summary>
        internal static StreetDoc.Plot BigPlot
        {
            get
            {
                if (_bigPlot == null)
                {
                    var h = StreetDoc.Home;
                    _bigPlot = new StreetDoc.Plot { id = NpcDoc.Big, name = "the big house", x0 = h.x0, y0 = h.y0, x1 = h.x1, y1 = h.y1, face = 'S', edge = "none" };
                }
                _bigPlot.given = BigDoc;
                _bigPlot.gateGiven = StreetBuilder.HomeGate;
                return _bigPlot;
            }
        }
        internal static bool IsBig(StreetDoc.Plot p) => p != null && p.id == NpcDoc.Big;
        /// <summary>Does anybody live in the big house (so the map takes it in)?</summary>
        static bool BigInUse => NpcDoc.All.Any(p => p.home == NpcDoc.Big);
        bool LivesBig => who != null && who.home == NpcDoc.Big;

        static PlanDoc.Storey BigStoreyAt(float y)
        {
            var doc = BigDoc; PlanDoc.Storey best = null; float bd = 1e9f;
            if (doc == null) return null;
            foreach (var s in doc.storeys)
            {
                if (y < s.z - 0.7f || y > s.z + s.h - 0.4f) continue;
                float d = Mathf.Abs(y - s.z);
                if (d < bd) { bd = d; best = s; }
            }
            return best;
        }
        /// <summary>The room of the big house a spot is in, on whichever floor (null: out of doors, or not in it).</summary>
        internal static PlanDoc.Room BigRoomAt(Vector3 world)
        {
            var s = BigStoreyAt(world.y);
            if (s == null) return null;
            var m = PlanDoc.Plan(world);
            var r = BigDoc.RoomAt(s.id, m.x, m.y);
            return r != null && !r.Outdoor ? r : null;
        }

        // ------------------------------------------------------------------ its rooms, as places to walk to

        struct BigSpot { public PlanDoc.Room room; public Vector3 at; public bool ground, sure; }
        static readonly List<BigSpot> _bigSpots = new List<BigSpot>();
        static int _bigSpotsFor = -2, _mapVersion;
        static bool _mapHasBig, _mapWantsBig;      // (in the map as drawn; in the one being drawn)
        static PlanDoc _bigSpotsDoc;

        /// <summary>A spot to stand at in each room of the big house, from the first basement up: on the floor, clear of
        /// the furniture, and with a way to it from the front gate (found once each time the map is drawn). Until the
        /// map has the house in it, the middle of each room stands in.</summary>
        static List<BigSpot> BigSpots()
        {
            var doc = BigDoc;
            bool mapped = _mapReady && _mapHasBig;
            int key = mapped ? _mapVersion : -1;
            if (_bigSpotsFor == key && _bigSpotsDoc == doc) return _bigSpots;
            if (_spotsWork == null || _spotsKey != key || _spotsDoc != doc)
            {
                _spotsKey = key; _spotsDoc = doc; _spotsWork = FindSpots(doc, mapped, _spotsNew = new List<BigSpot>());
                // (not in the map: no ways to look for, done at once. In it: some fifty ways through the whole house, a few a frame; till then
                // they go by the places they knew, or by the middle of each room when it is another house)
                if (!mapped) SpotsGo(1e9f); else if (_bigSpotsDoc != doc) { _bigSpots.Clear(); var w = FindSpots(doc, false, _bigSpots); while (w.MoveNext()) { } _bigSpotsDoc = doc; _bigSpotsFor = -3; }
            }
            return _bigSpots;
        }
        static IEnumerator _spotsWork; static int _spotsKey; static PlanDoc _spotsDoc; static List<BigSpot> _spotsNew;
        /// <summary>Goes on looking for them for so many milliseconds (each frame, from the one that stands for them all).</summary>
        static void SpotsGo(float ms)
        {
            if (_spotsWork == null) return; var sw = System.Diagnostics.Stopwatch.StartNew(); do if (!_spotsWork.MoveNext()) { _spotsWork = null; _bigSpots.Clear(); _bigSpots.AddRange(_spotsNew); _bigSpotsFor = _spotsKey; _bigSpotsDoc = _spotsDoc; return; } while (sw.Elapsed.TotalMilliseconds < ms);
        }
        static IEnumerator FindSpots(PlanDoc doc, bool mapped, List<BigSpot> _bigSpots)
        {
            if (doc == null || doc.storeys.Count == 0) yield break;
            var groundS = doc.storeys.OrderBy(s => Mathf.Abs(s.z)).First();
            Vector3 from = OnGround(StreetBuilder.HomeGate + Vector2.down * 1.0f);
            NavMeshHit fromHit = default;
            bool haveFrom = mapped && NavMesh.SamplePosition(from, out fromHit, 3f, NavMesh.AllAreas);
            var path = new NavMeshPath();
            int found = 0, missed = 0;
            // (the floors the map reaches: from the first basement up)
            foreach (var s in doc.storeys.Where(x => x.z > -4.4f && x.z < 7.2f).OrderBy(x => x.z < groundS.z - 0.1f ? 1 : 0).ThenBy(x => x.z))
            {
                // (a room drawn as several pieces under one name is one room: its biggest piece that can be reached)
                foreach (var g in doc.RoomsOn(s.id).Where(r => !r.Outdoor && r.kind != "locked").GroupBy(r => (r.name ?? "").Trim().ToLowerInvariant()))
                {
                    bool got = false;
                    foreach (var r in g.OrderByDescending(r => r.W * r.D))
                    {
                        if (!mapped) { _bigSpots.Add(new BigSpot { room = r, at = PlanDoc.World((r.x0 + r.x1) / 2, (r.y0 + r.y1) / 2, s.z + 0.05f), ground = s == groundS }); got = true; break; }
                        float cx = (r.x0 + r.x1) / 2, cy = (r.y0 + r.y1) / 2, hx = r.W / 2, hy = r.D / 2;
                        foreach (var (fx, fy) in SpotTries)
                        {
                            yield return null;
                            var w = PlanDoc.World(cx + fx * hx, cy + fy * hy, s.z + 0.1f);
                            if (!NavMesh.SamplePosition(w, out var hit, 0.45f, NavMesh.AllAreas) || Mathf.Abs(hit.position.y - s.z) > 0.3f) continue;
                            if (BigRoomAt(hit.position) != r) continue;
                            if (haveFrom && (!NavMesh.CalculatePath(fromHit.position, hit.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)) continue;
                            _bigSpots.Add(new BigSpot { room = r, at = hit.position, ground = s == groundS, sure = haveFrom });
                            got = true; break;
                        }
                        if (got) break;
                    }
                    if (got) found++; else missed++;
                }
            }
            if (mapped) Debug.Log($"[People] the big house: a way from the gate to {found} room(s){(missed > 0 ? $", none to {missed}" : "")}{(haveFrom ? "" : " (the gate itself isn't on the map)")}");
        }
        static readonly (float, float)[] SpotTries =
        {
            (0f, 0f), (0.35f, 0f), (-0.35f, 0f), (0f, 0.35f), (0f, -0.35f), (0.35f, 0.35f), (-0.35f, 0.35f), (0.35f, -0.35f), (-0.35f, -0.35f),
            (0.7f, 0f), (-0.7f, 0f), (0f, 0.7f), (0f, -0.7f), (0.7f, 0.7f), (-0.7f, 0.7f), (0.7f, -0.7f), (-0.7f, -0.7f),
        };

        /// <summary>The room they sleep in: married to the host, the main bedroom; married to a guest, the room that
        /// guest was given; failing those, and for a lodger, a bedroom that is nobody's (never one given to somebody,
        /// nor a companion's own).</summary>
        PlanDoc.Room BigBedroom()
        {
            var spots = BigSpots();
            string mate = HouseMate;
            // (someone who lives in without being married to anyone here, a lodger: a spare bedroom, never the main one)
            bool withHost = mate != null && (Net == null || Hearts.Same(mate, Net.playerName));
            if (mate != null && !withHost)
            {
                byte id = Net.IdOf(mate);
                string print = id != 0xFE ? Net.PrintOfPlayer(id) : Together.Net.People.Owner(mate)?.print;
                var o = print != null ? Property.Of(print) : null;
                if (o != null) foreach (var rid in o.rooms) { var s = spots.FirstOrDefault(x => x.room.id == rid); if (s.room != null) return s.room; }
            }
            bool companions = false; try { companions = AI.AiSpawner.Names().Any(); } catch (Exception) { }
            bool Free(BigSpot x)
            {
                string n = (x.room.name ?? "").Trim().ToLowerInvariant();
                return n.Contains("bedroom") && !Property.RoomGiven(x.room.id) && !(companions && n == AI.AiAgent.OwnRoom.ToLowerInvariant());
            }
            bool Main(BigSpot x) => (x.room.name ?? "").ToLowerInvariant().Contains("main bedroom");
            if (withHost) { var main = spots.FirstOrDefault(x => Main(x) && Free(x)).room; if (main != null) return main; }
            return spots.FirstOrDefault(x => Free(x) && !Main(x)).room;
        }

        /// <summary>The big house as their home: its downstairs rooms (but none given to somebody else), their
        /// bedroom, the front door and the gate.</summary>
        void BigPlaces(List<Place> list)
        {
            var home = BigPlot;
            var bedRoom = BigBedroom();
            bool first = true;
            foreach (var s in BigSpots().OrderBy(x => x.room.kind == "hall" ? 1 : 0))
            {
                bool bed = bedRoom != null && s.room == bedRoom;
                if (!s.ground && !bed) continue;
                if (!bed && Property.RoomGiven(s.room.id)) continue;
                string room = (s.room.name ?? "room").Trim().ToLowerInvariant();
                string name = bed && !room.Contains("bedroom") ? "your bedroom (the " + room + ") at home" : "your " + room + " at home";
                if (list.Any(p => p.name == name)) continue;
                list.Add(new Place { name = name, also = (first ? "home my house my home indoors the big house " : "") + (bed ? "bed my room our room" : ""), at = s.at });
                first = false;
            }
            var fd = home.Front();
            if (fd.HasValue) list.Add(new Place { name = "your own front door", also = "front door doorstep", at = OnGround(fd.Value + home.Out * 1.1f), look = OnGround(fd.Value + home.Out * 6f) });
            list.Add(new Place { name = "your own front gate", also = "my gate front gate", at = OnGround(home.Gate + home.Out * 0.9f), look = OnGround(home.Gate + home.Out * 6f) });
        }

        // ------------------------------------------------------------------ the map takes the house in

        /// <summary>The big house as it stands, for the map: everything solid in and around it (its shell, its stairs,
        /// the furniture, the yard), but nothing that moves or opens.</summary>
        static IEnumerator TakeBig(List<NavMeshBuildSource> sources)
        {
            var doc = BigDoc;
            if (doc == null || doc.rooms.Count == 0) yield break;
            float x0 = 1e9f, y0 = 1e9f, x1 = -1e9f, y1 = -1e9f;
            foreach (var r in doc.rooms) { x0 = Mathf.Min(x0, r.x0); y0 = Mathf.Min(y0, r.y0); x1 = Mathf.Max(x1, r.x1); y1 = Mathf.Max(y1, r.y1); }
            var big = StreetDoc.Home;
            x0 = Mathf.Max(x0 - 1.5f, big.x0); y0 = Mathf.Max(y0 - 1.5f, big.y0); x1 = Mathf.Min(x1 + 1.5f, big.x1); y1 = Mathf.Min(y1 + 1.5f, big.y1);
            var streetRoot = Street.Root != null ? Street.Root.transform : null;
            var outside = GameObject.Find("House_Outside");
            int looked = 0, skipped = 0;
            var cols = Physics.OverlapBox(PlanDoc.World((x0 + x1) / 2, (y0 + y1) / 2, 2.25f), new Vector3((x1 - x0) / 2, 6.75f, (y1 - y0) / 2), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            yield return null;
            foreach (var c in cols)
            {
                if (++looked % 8 == 0) yield return null;
                if (c == null || c.isTrigger || !c.enabled) continue;
                if (!(c is MeshCollider) && !(c is BoxCollider)) continue;                                       // (people, balls and the like)
                if (streetRoot != null && c.transform.IsChildOf(streetRoot)) continue;                            // (the street's own: taken already)
                if (outside != null && c.transform.IsChildOf(outside.transform)) continue;                        // (the yard: taken below)
                if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) continue;                    // (loose things)
                if (c.GetComponentInParent<Door>() != null || c.GetComponentInParent<ShopGood>() != null) continue;      // doors open
                if (c.GetComponentInParent<LiftCar>() != null && !c.name.StartsWith("Lift_shaft_wall", StringComparison.Ordinal)) continue;
                if (c.name.StartsWith("Hatch_", StringComparison.Ordinal)) continue;
                if (c.GetComponentInParent<Animator>() != null || c.GetComponentInParent<CharacterController>() != null) continue;   // (anyone and anything alive)
                var s = new NavMeshBuildSource { area = 0, component = c, transform = c.transform.localToWorldMatrix };
                if (c is MeshCollider mc)
                {
                    if (mc.sharedMesh == null) continue;
                    if (mc.sharedMesh.isReadable) { s.shape = NavMeshBuildSourceShape.Mesh; s.sourceObject = mc.sharedMesh; }
                    else
                    {
                        // (a shape that can't be read stands in as its box, if it is a small thing; a big one would wall off a room)
                        var b = mc.sharedMesh.bounds;
                        if (c.bounds.size.x > 2.5f || c.bounds.size.z > 2.5f) { skipped++; continue; }
                        s.shape = NavMeshBuildSourceShape.Box; s.size = b.size; s.transform = c.transform.localToWorldMatrix * Matrix4x4.Translate(b.center);
                    }
                }
                else { var bc = (BoxCollider)c; s.shape = NavMeshBuildSourceShape.Box; s.size = bc.size; s.transform = c.transform.localToWorldMatrix * Matrix4x4.Translate(bc.center); }
                sources.Add(s);
            }
            if (skipped > 0) Debug.Log($"[People] the big house: {skipped} big shape(s) that can't be read are left out of the map");
        }

        static bool _bigHooked;
        /// <summary>While somebody lives there, the map follows the house: rebuilt or switched (at once), and things
        /// put down, moved or taken away in it (once it has been quiet for a few seconds).</summary>
        static void BigHook()
        {
            if (_bigHooked) return;
            _bigHooked = true;
            HouseBuilder.Changed += () => { if (BigInUse) MapDirty(); };
            HouseLayout.Applied += _ => { if (BigInUse && Decides) _mapDirtyAt = Mathf.Max(_mapDirtyAt, Time.time + 6f); };
        }

        // ------------------------------------------------------------------ its doors: their key, and locked again behind them

        readonly List<Door> _bigUnlocked = new List<Door>();
        float _bigWarnedAt = -999f;

        void BigTick()
        {
            for (int i = _bigUnlocked.Count - 1; i >= 0; i--)
            {
                var d = _bigUnlocked[i];
                if (d == null || d.locked) { _bigUnlocked.RemoveAt(i); continue; }
                if (d.State != 0 || d.Moving || FlatDistance(_pos, d.Doorway) < 1.6f) continue;
                Net.SetDoorLock(d, true);
                _bigUnlocked.RemoveAt(i);
            }
            if (LivesBig && _mapReady && _mapHasBig && Time.time - _bigWarnedAt > 600f && !BigSpots().Any(s => s.sure) && _spotsWork == null)
            {
                _bigWarnedAt = Time.time;
                Debug.LogWarning($"[People] {Name} lives at the big house but there is no way on foot from its gate to any room of it");
            }
        }

        /// <summary>For a test: how the map of the big house came out.</summary>
        internal static (int rooms, int sure) BigMapped { get { BigSpots(); SpotsGo(1e9f); var s = BigSpots(); return (s.Count, s.Count(x => x.sure)); } }
    }
}
