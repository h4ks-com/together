using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Together.Cooking;
using Together.Net;
using Together.World;
using UnityEngine;
using UnityEngine.AI;

namespace Together.Build
{
    /// <summary>
    /// The shopkeeper on foot. They live in a house on the street and keep the shop: the game that does their thinking
    /// (the host's) draws itself a map of the street, the shop and the houses from what stands there, and walks them
    /// along it, doors opening ahead of them as they do for anyone. Everyone else's game is told where they are.
    /// </summary>
    public partial class Shopkeeper
    {
        // ------------------------------------------------------------------ where they live

        /// <summary>The house they live in: the one chosen (World Settings), else the house nearest the shop.</summary>
        public static StreetDoc.Plot HomePlot()
        {
            var doc = Street.Doc;
            if (doc == null) return null;
            var houses = doc.plots.Where(p => !p.shop && p.Doc != null && p.Doc.rooms.Count > 0).ToList();
            var chosen = houses.FirstOrDefault(p => p.id == ShopkeeperSettings.Current.home);
            if (chosen != null) return chosen;
            var shop = doc.plots.FirstOrDefault(p => p.shop);
            return houses.OrderBy(p => shop != null ? (p.Centre - shop.Centre).sqrMagnitude : 0f).FirstOrDefault();
        }

        public static string HomeName()
        {
            var p = HomePlot();
            return p != null ? p.name : "No house on the street yet";
        }

        /// <summary>World Settings: the next house along becomes theirs.</summary>
        public static void NextHome()
        {
            var doc = Street.Doc;
            if (doc == null) return;
            var houses = doc.plots.Where(p => !p.shop && p.Doc != null && p.Doc.rooms.Count > 0).ToList();
            if (houses.Count == 0) return;
            int at = houses.IndexOf(HomePlot());
            ShopkeeperSettings.Current.home = houses[(at + 1) % houses.Count].id;
            ShopkeeperSettings.Save();
            if (Instance != null && Decides && Instance.Present) Instance.Notice($"You live at {HomeName()} now: that house on the street is your home.", false);
        }

        static PlanDoc.Room RoomOf(StreetDoc.Plot plot, Vector2 m)
        {
            var doc = plot?.Doc;
            if (doc == null || doc.storeys.Count == 0) return null;
            var ground = doc.storeys.OrderBy(s => Mathf.Abs(s.z)).First();
            var r = doc.RoomAt(ground.id, m.x, m.y);
            return r != null && !r.Outdoor ? r : null;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
        static float FlatDistance(Vector3 a, Vector3 b) => Vector3.Distance(Flat(a), Flat(b));

        /// <summary>A spot, said as the shopkeeper would say it.</summary>
        string WhereIs(Vector3 world)
        {
            if (floor != null && InShopAt(world)) return FlatDistance(world, floor.keeperAt) < 1.2f ? "behind the counter of your shop" : "on the floor of your shop";
            var doc = Street.Doc;
            if (doc == null) return "somewhere";
            var m = PlanDoc.Plan(world);
            var plot = doc.plots.FirstOrDefault(p => p.Contains(m));
            var home = HomePlot();
            if (plot != null && plot == home)
            {
                var room = RoomOf(plot, m);
                return room != null ? "at home, in your " + room.name.ToLowerInvariant() : "in your own front garden";
            }
            if (plot != null && plot.shop) return "just outside your shop";
            if (plot != null) return RoomOf(plot, m) != null ? "inside " + plot.name : "in the garden of " + plot.name;
            var big = StreetDoc.Home;
            if (m.x > big.x0 && m.x < big.x1 && m.y > big.y0 && m.y < big.y1) return "at the big house, where " + Net.playerName + " lives";
            var near = doc.plots.OrderBy(p => (p.Centre - m).sqrMagnitude).FirstOrDefault();
            return near != null ? "out on the street, near " + (near.shop ? "your shop" : near == home ? "your own house" : near.name) : "out on the street";
        }

        string WhereAmI() => _placed ? WhereIs(_pos) : "nowhere yet";

        // ------------------------------------------------------------------ the map they walk by

        static NavMeshData _mapData;
        static NavMeshDataInstance _mapInst;
        static AsyncOperation _mapOp;
        static bool _mapReady;
        static float _mapDirtyAt = -1f, _mapAsked;

        /// <summary>The street, the shop or a house has changed: the map is drawn again shortly.</summary>
        public static void MapDirty() { _mapDirtyAt = Time.time + 1.5f; }

        void MapUpdate()
        {
            if (_mapOp != null)
            {
                if (!_mapOp.isDone) return;
                _mapOp = null;
                _mapReady = true;
                Debug.Log($"[Shop] the shopkeeper's map of the street is drawn ({(Time.realtimeSinceStartup - _mapAsked) * 1000f:0} ms)");
                if (!_placed) PlaceAtStart();
                return;
            }
            if (_mapDirtyAt < 0 || Time.time < _mapDirtyAt || Street.Doc == null || Street.Root == null) return;
            _mapDirtyAt = -1f;
            DrawMap();
        }

        void DrawMap()
        {
            var sources = new List<NavMeshBuildSource>();
            void Take(GameObject root)
            {
                if (root == null) return;
                foreach (var c in root.GetComponentsInChildren<Collider>(true))
                {
                    if (c == null || c.isTrigger) continue;
                    if (c.GetComponentInParent<Door>() != null || c.GetComponentInParent<ShopGood>() != null) continue;      // doors open; goods are on shelves
                    var s = new NavMeshBuildSource { area = 0, component = c, transform = c.transform.localToWorldMatrix };
                    if (c is MeshCollider mc && mc.sharedMesh != null)
                    {
                        if (mc.sharedMesh.isReadable) { s.shape = NavMeshBuildSourceShape.Mesh; s.sourceObject = mc.sharedMesh; }
                        else
                        {
                            // (a model whose shape can't be read: the box round it)
                            var b = mc.sharedMesh.bounds;
                            s.shape = NavMeshBuildSourceShape.Box; s.size = b.size;
                            s.transform = c.transform.localToWorldMatrix * Matrix4x4.Translate(b.center);
                        }
                    }
                    else if (c is BoxCollider bc) { s.shape = NavMeshBuildSourceShape.Box; s.size = bc.size; s.transform = c.transform.localToWorldMatrix * Matrix4x4.Translate(bc.center); }
                    else if (c is SphereCollider sc) { s.shape = NavMeshBuildSourceShape.Box; s.size = Vector3.one * sc.radius * 2f; s.transform = c.transform.localToWorldMatrix * Matrix4x4.Translate(sc.center); }
                    else if (c is CapsuleCollider cc)
                    {
                        var size = Vector3.one * cc.radius * 2f; size[cc.direction] = Mathf.Max(cc.height, cc.radius * 2f);
                        s.shape = NavMeshBuildSourceShape.Box; s.size = size; s.transform = c.transform.localToWorldMatrix * Matrix4x4.Translate(cc.center);
                    }
                    else continue;
                    sources.Add(s);
                }
            }
            Take(Street.Root);
            foreach (var p in Street.Doc.plots) Take(Street.HouseOf(p.id));
            var e = Street.Doc.Extent(4f);
            var bounds = new Bounds(PlanDoc.World((e.x0 + e.x1) / 2, (e.y0 + e.y1) / 2, 2f), new Vector3(e.x1 - e.x0, 14f, e.y1 - e.y0));
            var settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.22f;
            settings.agentHeight = 1.5f;
            settings.agentClimb = 0.38f;
            settings.agentSlope = 50f;
            if (_mapData == null) _mapData = new NavMeshData(settings.agentTypeID);
            if (!_mapInst.valid) _mapInst = NavMesh.AddNavMeshData(_mapData);
            _mapAsked = Time.realtimeSinceStartup;
            _mapOp = NavMeshBuilder.UpdateNavMeshDataAsync(_mapData, settings, sources, bounds);
            Debug.Log($"[Shop] drawing the shopkeeper's map of the street: {sources.Count} shapes over {e.x1 - e.x0:0} by {e.y1 - e.y0:0} m");
        }

        // ------------------------------------------------------------------ places they know

        class Place { public string name, also = ""; public Vector3 at; public Vector3? look; public bool exact, listed = true; }

        Vector3 OnGround(Vector2 m) => PlanDoc.World(m.x, m.y, 0.05f);

        List<Place> Places()
        {
            var list = new List<Place>();
            // people: up to them, an arm's length short
            foreach (var b in Everybody())
            {
                if (b.at == null) continue;
                var from = Flat(_pos - b.at.position);
                var stand = b.at.position + (from.sqrMagnitude > 0.01f ? from.normalized : Vector3.forward) * 1.2f;
                list.Add(new Place { name = b.name, at = stand, look = b.at.position, listed = false });
            }
            if (floor != null)
            {
                var front = floor.keeperFaces;
                list.Add(new Place { name = "behind the counter", also = "counter till the till my till shop the shop work", at = floor.keeperAt, look = floor.keeperAt + front, exact = true });
                list.Add(new Place { name = "the shop floor", also = "floor middle of the shop", at = new Vector3(floor.centre.x, floor.keeperAt.y, floor.centre.z) });
                list.Add(new Place { name = "the shop doorway", also = "shop door doorway", at = new Vector3(floor.door.x, floor.keeperAt.y, floor.door.z) - front * 0.9f, look = floor.door + front * 3f });
                list.Add(new Place { name = "outside the shop", also = "outside out front pavement sidewalk", at = new Vector3(floor.door.x, floor.keeperAt.y, floor.door.z) + front * 1.8f, look = floor.door + front * 6f });
                var seen = new HashSet<string>();
                foreach (var g in floor.GetComponentsInChildren<ShopGood>())
                {
                    var item = Food.Get(g.id);
                    if (item == null || !seen.Add(g.id)) continue;
                    var to = Flat(floor.centre - g.transform.position);
                    // (in front of its shelf, a step back from it)
                    var stand = g.transform.position + (to.sqrMagnitude > 0.01f ? to.normalized : Vector3.forward) * 0.85f;
                    stand.y = floor.keeperAt.y;
                    list.Add(new Place { name = "the " + item.name, also = "shelf " + item.id, at = stand, look = g.transform.position, listed = false });
                }
            }
            var doc = Street.Doc;
            var home = HomePlot();
            if (doc != null)
            {
                if (home != null)
                {
                    var hd = home.Doc;
                    var ground = hd.storeys.OrderBy(s => Mathf.Abs(s.z)).First();
                    bool first = true;
                    foreach (var r in hd.RoomsOn(ground.id).Where(r => !r.Outdoor).OrderBy(r => r.kind == "hall" ? 1 : 0))
                    {
                        var c = PlanDoc.World((r.x0 + r.x1) / 2, (r.y0 + r.y1) / 2, ground.z + 0.05f);
                        list.Add(new Place { name = "your " + r.name.ToLowerInvariant() + " at home", also = first ? "home my house my home indoors" : "", at = c });
                        first = false;
                    }
                    var fd = home.Front();
                    if (fd.HasValue) list.Add(new Place { name = "your own front door", also = "front door doorstep", at = OnGround(fd.Value + home.Out * 1.1f), look = OnGround(fd.Value + home.Out * 6f) });
                    list.Add(new Place { name = "your own front gate", also = "my gate front gate", at = OnGround(home.Gate + home.Out * 0.9f), look = OnGround(home.Gate + home.Out * 6f) });
                }
                foreach (var p in doc.plots)
                {
                    if (p.shop || p == home) continue;
                    list.Add(new Place { name = "the gate of " + p.name, also = p.name, at = OnGround(p.Gate + p.Out * 0.9f), look = OnGround(p.Centre) });
                }
                var big = StreetDoc.Home;
                var gate = StreetBuilder.HomeGate + Vector2.down * 1.0f;
                list.Add(new Place { name = "the gate of the big house", also = "big house " + Net.playerName + " house their house next door neighbours", at = OnGround(gate), look = OnGround(new Vector2(gate.x, big.y0 + 6f)) });
            }
            return list;
        }

        Place FindPlace(string what)
        {
            what = (what ?? "").Trim().ToLowerInvariant();
            if (what.Length == 0) return null;
            var places = Places();
            var exact = places.FirstOrDefault(p => p.name.ToLowerInvariant() == what);
            if (exact != null) return exact;
            var words = what.Split(new[] { ' ', ',', '.', '\'', ':' }, StringSplitOptions.RemoveEmptyEntries).Where(w => w.Length >= 3 && w != "the" && w != "your" && w != "own").ToList();
            Place best = null; float bestScore = 0;
            foreach (var p in places)
            {
                string n = p.name.ToLowerInvariant(), a = (p.also ?? "").ToLowerInvariant();
                float score = 0;
                if (n.Contains(what) || what.Contains(n)) score += 3;
                foreach (var w in words) { if (n.Contains(w)) score += 1f; else if (a.Contains(w)) score += 0.8f; }
                if (score > bestScore) { bestScore = score; best = p; }
            }
            return bestScore >= 0.8f ? best : null;
        }

        // ------------------------------------------------------------------ walking

        static Vector3 _pos;
        static float _yaw;
        static bool _placed;
        /// <summary>Where she stands (as this game last heard).</summary>
        public static Vector3 Position => _pos;
        List<Vector3> _route;
        int _routeAt;
        string _goingTo, _station;
        Vector3? _lookAfter;
        Transform _following; string _followingName; float _followUntil, _followCheck;
        int _doorsOpened;
        const float WalkSpeed = 1.35f;
        float Pace => Testing ? WalkSpeed * 6f : WalkSpeed;
        bool Walking => _route != null;
        bool AtCounter => floor != null && _placed && FlatDistance(_pos, floor.keeperAt) < 0.6f;

        /// <summary>Where they are when the world starts: where they were last (at home, or at work).</summary>
        void PlaceAtStart()
        {
            if (_placed || floor == null || !_mapReady) return;
            string start = StartPlace();
            var p = start != null ? Places().FirstOrDefault(x => x.name == start) : null;
            if (p != null && NavMesh.SamplePosition(p.at, out var hit, 3f, NavMesh.AllAreas)) { _pos = hit.position; _yaw = 0; _placed = true; _station = "home"; }
            if (!_placed)
            {
                _pos = floor.keeperAt;
                _yaw = Quaternion.LookRotation(floor.keeperFaces, Vector3.up).eulerAngles.y;
                _placed = true; _station = "counter";
            }
            if (_body != null) _body.gameObject.SetActive(true);
            Debug.Log($"[Shop] the shopkeeper starts {WhereAmI()}; home is {HomeName()}");
        }

        bool Route(Vector3 target, bool exact, out float length, out bool part)
        {
            length = 0; part = false;
            if (!_mapReady) return false;
            if (!NavMesh.SamplePosition(_pos, out var a, 3f, NavMesh.AllAreas)) return false;
            if (!NavMesh.SamplePosition(target, out var b, 3f, NavMesh.AllAreas)) return false;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.status == NavMeshPathStatus.PathInvalid || path.corners.Length == 0) return false;
            part = path.status == NavMeshPathStatus.PathPartial;
            var corners = path.corners.ToList();
            // (the last step to the very spot: behind the counter is a tight place)
            if (exact && !part && FlatDistance(corners[corners.Count - 1], target) < 1.5f) corners.Add(target);
            for (int i = 1; i < corners.Count; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
            length += Vector3.Distance(_pos, corners[0]);
            _route = corners; _routeAt = 0;
            return true;
        }

        /// <summary>Sets off for a place they know by name (or a person). The answer is what they are told.</summary>
        string GoToPlace(string what)
        {
            if (!_placed) return "you aren't anywhere yet";
            if (!_mapReady) return "you can't find your way just now (your map of the street is still being drawn); try again in a moment";
            var p = FindPlace(what);
            if (p == null) return "you don't know anywhere called that. Places you know: " + string.Join("; ", Places().Where(x => x.listed).Select(x => x.name)) + "; anything the shop sells (its shelf); anyone near you by name";
            _following = null;
            if (FlatDistance(_pos, p.at) < 0.45f && Mathf.Abs(_pos.y - p.at.y) < 1f) { _lookAfter = p.look; return "you are already there"; }
            if (!Route(p.at, p.exact, out float len, out bool part)) return "there is no way to walk there from where you are";
            _goingTo = p.name; _lookAfter = p.look; _station = null;
            Debug.Log($"[Shop] keeper sets off for {p.name}: {len:0.0} m{(part ? " (part of the way)" : "")}");
            return $"you set off for {p.name}: about {len:0} m, {Mathf.Max(1, Mathf.RoundToInt(len / WalkSpeed))} seconds' walk{(part ? " (you can only get part of the way there)" : "")}. You will be told when you arrive; you can talk as you walk.";
        }

        string Follow(string who)
        {
            var b = Everybody().FirstOrDefault(x => string.Equals(x.name, (who ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
            if (b.at == null) return (who ?? "they") + " isn't anywhere you can see";
            if (!_mapReady) return "you can't find your way just now; try again in a moment";
            _following = b.at; _followingName = b.name; _followUntil = Time.time + 180f; _followCheck = 0; _station = null;
            return $"you walk along with {b.name} (for a few minutes, or until you go somewhere else or stop)";
        }

        string StopWalking()
        {
            bool was = Walking || _following != null;
            _route = null; _goingTo = null; _following = null;
            return was ? $"you stop where you are ({WhereAmI()})" : "you were already standing still";
        }

        void Arrived()
        {
            string where = _goingTo;
            _route = null; _goingTo = null;
            if (floor != null && FlatDistance(_pos, floor.keeperAt) < 0.3f) _station = "counter";
            string kind = InShopAt(_pos) ? "shop" : WhereAmI().StartsWith("at home", StringComparison.Ordinal) ? "home" : "out";
            if ((string)_memory["where"] != kind) { _memory["where"] = kind; SaveMemory(); }
            if (where == null) return;       // (keeping up with someone: nothing to report)
            Debug.Log($"[Shop] keeper arrived at {where}: {WhereAmI()}; {_doorsOpened} doors opened so far");
            bool quiet = _quietArrival; _quietArrival = false;
            Notice($"You have arrived at {where}: you are now {WhereAmI()}.", !quiet);
        }

        void Walk()
        {
            if (!_placed)
            {
                PlaceAtStart();
                if (!_placed) { if (_body.gameObject.activeSelf) _body.gameObject.SetActive(false); return; }
            }
            float dt = Time.deltaTime;
            // (the shop was built again a little way off: whoever is at the counter is at the counter)
            if (_station == "counter" && floor != null && !Walking && FlatDistance(_pos, floor.keeperAt) > 0.02f) _pos = floor.keeperAt;

            if (_following != null)
            {
                if (Time.time > _followUntil) { _following = null; Notice($"You have stopped walking along with {_followingName}.", false); }
                else if (Time.time > _followCheck)
                {
                    _followCheck = Time.time + 0.7f;
                    float d = FlatDistance(_pos, _following.position);
                    if (d > 2.2f)
                    {
                        var from = Flat(_pos - _following.position).normalized;
                        Route(_following.position + from * 1.3f, false, out _, out _);
                        _goingTo = null; _lookAfter = null;
                    }
                }
            }

            float speed = 0f;
            if (_route != null)
            {
                var target = _route[_routeAt];
                var flat = Flat(target - _pos);
                if (flat.magnitude < 0.06f)
                {
                    _pos.y = target.y;
                    if (++_routeAt >= _route.Count) Arrived();
                }
                else
                {
                    var dir = flat.normalized;
                    var want = dir * WalkSpeed;
                    bool hold = false;
                    foreach (var d in Door.All)
                    {
                        if (d == null || d.worksAnother != null || !d.InTheWay(_pos, want)) continue;
                        if (d.State != 0) { if (d.Moving) hold = true; continue; }
                        if (d.locked && IsHers(d)) Net.SetDoorLock(d, false);      // their own door: they have the key
                        if (d.locked || !d.WalkThrough)
                        {
                            _route = null; _goingTo = null; _following = null;
                            Notice($"A locked door is in your way: you have stopped, {WhereAmI()}.", true);
                            break;
                        }
                        if (Time.time - d.askedAt > 0.6f) { Net.RequestDoor(d, d.StateWanted(_pos)); _doorsOpened++; }
                        hold = true;
                    }
                    if (_route != null && !hold)
                    {
                        float step = Mathf.Min(Pace * dt, flat.magnitude);
                        _pos += dir * step;
                        _pos.y = Mathf.MoveTowards(_pos.y, target.y, Pace * dt);
                        speed = WalkSpeed;
                        _yaw = Mathf.LerpAngle(_yaw, Quaternion.LookRotation(dir).eulerAngles.y, 1f - Mathf.Exp(-10f * dt));
                    }
                }
            }
            if (_route == null)
            {
                // standing: turned to whoever they are talking with, else whoever is close, else the way the place faces
                Transform to = null; float best = 99f;
                foreach (var t in Everybody())
                {
                    if (t.at == null) continue;
                    float d = FlatDistance(t.at.position, _pos);
                    bool with = t.name == _talkingWith && Time.time < _talkingUntil;
                    if (d > (with ? 9f : InShopAt(_pos) && InShop(t.at) ? 7f : 3.5f)) continue;
                    if (with) d -= 50f;
                    if (d < best) { best = d; to = t.at; }
                }
                Vector3? look = to != null ? to.position : _lookAfter;
                if (look.HasValue)
                {
                    var d = Flat(look.Value - _pos);
                    if (d.sqrMagnitude > 0.04f) _yaw = Mathf.LerpAngle(_yaw, Quaternion.LookRotation(d).eulerAngles.y, 1f - Mathf.Exp(-3f * dt));
                }
            }
            _speedNow = Mathf.Lerp(_speedNow, speed, 1f - Mathf.Exp(-12f * dt));
            _body.speed = _speedNow;
            _body.transform.SetPositionAndRotation(_pos, Quaternion.Euler(0, _yaw, 0));
        }

        float _speedNow;

        // ------------------------------------------------------------------ everyone else's game is told where they are

        Vector3 _sentPos; float _sentYaw, _sentAt = -9f, _sentSure = -9f;
        static Vector3 _tPos; static float _tYaw, _tSpeed; static bool _tHave;

        void SendWhere()
        {
            if (!_placed || Net == null || !Net.InRoom) return;
            bool moved = (_pos - _sentPos).sqrMagnitude > 0.0001f || Mathf.Abs(Mathf.DeltaAngle(_yaw, _sentYaw)) > 0.5f;
            bool sure = Time.time - _sentSure > 1.5f;      // (now and then for certain: someone may have just come in)
            if (!(moved && Time.time - _sentAt > 0.1f) && !sure) return;
            _sentPos = _pos; _sentYaw = _yaw; _sentAt = Time.time;
            if (sure) _sentSure = Time.time;
            var c = CultureInfo.InvariantCulture;
            Net.SendEnvelope(NetGame.Everyone, "shop.at", string.Join(",", _pos.x.ToString("0.00", c), _pos.y.ToString("0.00", c), _pos.z.ToString("0.00", c), _yaw.ToString("0", c), _speedNow.ToString("0.0", c)), null, !sure);
        }

        static void HeardWhere(string header)
        {
            var p = (header ?? "").Split(',');
            var c = CultureInfo.InvariantCulture;
            if (p.Length < 5 || !float.TryParse(p[0], NumberStyles.Float, c, out float x) || !float.TryParse(p[1], NumberStyles.Float, c, out float y) || !float.TryParse(p[2], NumberStyles.Float, c, out float z)
                || !float.TryParse(p[3], NumberStyles.Float, c, out float yaw) || !float.TryParse(p[4], NumberStyles.Float, c, out float speed)) return;
            _tPos = new Vector3(x, y, z); _tYaw = yaw; _tSpeed = Mathf.Clamp(speed, 0f, 3f);
            if (!_tHave) { _tHave = true; _pos = _tPos; _yaw = _tYaw; }
        }

        /// <summary>In a guest's game: they are where the host's game says, moving smoothly between tellings.</summary>
        void FollowHost()
        {
            if (_body.gameObject.activeSelf != _tHave) _body.gameObject.SetActive(_tHave);
            if (!_tHave) return;
            float dt = Time.deltaTime;
            _placed = true;
            _pos = (_tPos - _pos).sqrMagnitude > 25f ? _tPos : Vector3.Lerp(_pos, _tPos, 1f - Mathf.Exp(-10f * dt));
            _yaw = Mathf.LerpAngle(_yaw, _tYaw, 1f - Mathf.Exp(-10f * dt));
            _body.speed = Mathf.Lerp(_body.speed, _tSpeed, 1f - Mathf.Exp(-12f * dt));
            _body.transform.SetPositionAndRotation(_pos, Quaternion.Euler(0, _yaw, 0));
        }
    }
}
