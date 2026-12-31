using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Together.Build;
using Together.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.Town
{
    /// <summary>
    /// The insides of the big land's houses. A town has eighty of them, so a house's rooms stand only while somebody is near: thought out and
    /// cut on other threads as one comes up the lane, set in place a piece a frame, and taken down again behind one. While they stand, the
    /// house is hollow: its windows are windows, its doors open, one bumps into its real walls. Nothing about it depends on who comes first
    /// or when: the same house has the same rooms in every game (ShoreHouse.Rooms.cs).
    /// </summary>
    public partial class Town
    {
        public static float ComeAt = 24f, GoAt = 40f;
        /// <summary>What a house has while one can go into it.</summary>
        internal sealed class Indoor
        {
            public ShoreHouse.Within w; public Mason full, plain; public ShoreHouse.Timbers t; public Mesh fullMesh, plainMesh, wood, bump, tread; public List<Spot> spots;
            public List<(PlanDoc.Opening o, int half, Mason m, Bounds box, Vector3 hinge)> leaves = new List<(PlanDoc.Opening, int, Mason, Bounds, Vector3)>();
            public readonly List<(RoomLamp lamp, bool up)> lamps = new List<(RoomLamp, bool)>(); public readonly List<HearthFire> fires = new List<HearthFire>(); public MeshCollider walls; public List<Door> doors = new List<Door>(); public List<Mesh> made = new List<Mesh>();
        }
        /// <summary>A house's rooms have been put up, or taken down (its id). These come and go all the time: nothing that is dear to work out again hangs on it.</summary>
        public static event Action<string> RoomsCame, RoomsWent;
        int _coming; float _indoorAt; Vector3 _eyeWas; float _eyeWasAt; readonly List<(House h, float d)> _wanted = new List<(House, float)>();
        /// <summary>How many houses' rooms stand just now, and how many are on their way.</summary>
        public (int up, int coming) RoomsUp { get { int n = 0; foreach (var h in _list) if (h.indoor != null) n++; return (n, _coming); } }
        /// <summary>For the test: how long each step of the last ones took in the game's own time (milliseconds).</summary>
        public static readonly List<float> IndoorCost = new List<float>();

        readonly List<Vector3> _who = new List<Vector3>();
        void Indoors()
        {
            Redraw(); if (Time.unscaledTime < _indoorAt) return; float gone = Time.unscaledTime - _eyeWasAt; _indoorAt = Time.unscaledTime + 0.25f;
            bool eyed = !Blind; var eye = eyed ? Together.Fly.Drone.Eye : default; float speed = gone > 0.01f && gone < 2 ? (eye - _eyeWas).magnitude / gone : 0; _eyeWas = eye; _eyeWasAt = Time.unscaledTime;
            float come = speed > 16f ? 6f : ComeAt; _wanted.Clear(); _who.Clear(); foreach (var p in Door.Bodies) if (p.at != null) _who.Add(p.at.position);      // (asked once, not once for every house)
            foreach (var h in _list)
            {
                if (h.b.style != TownPlan.Style.shore) continue; float d = 1e9f; if (eyed) d = Distance(h, eye); for (int i = 0; i < _who.Count; i++) d = Mathf.Min(d, Distance(h, _who[i]));
                if (h.indoor == null && d >= come || h.go == null || !ShoreHouse.Roomy(h.b)) continue;
                if (h.indoor != null)
                {
                    Furniture(h, d, eye, eyed);
                    if (d < GoAt || h.coming || YourHouse.Site != null && YourHouse.Site.StartsWith("town:" + h.b.id, StringComparison.Ordinal)) { h.nearAt = Time.unscaledTime; continue; }
                    if (Time.unscaledTime - h.nearAt > 4f) RoomsDown(h);
                }
                else if (d < come && !h.coming && !h.noRooms) _wanted.Add((h, d));
            }
            if (_wanted.Count == 0 || _coming >= 2) return; _wanted.Sort((a, b) => a.d.CompareTo(b.d));
            for (int i = 0; i < _wanted.Count && _coming < 2; i++) RoomsUpFor(_wanted[i].h, false);
        }

        /// <summary>Works a house's inside out and puts it up (atOnce: in one go, taking the place of the one that stands: it was changed).</summary>
        async void RoomsUpFor(House h, bool atOnce)
        {
            h.coming = true; _coming++; var b = h.b; b.cold = !Lived(b.id); var hid = Hidden(b); bool blind = Blind; var n = new Indoor();
            try
            {
                await Task.Run(() =>
                {
                    n.w = ShoreHouse.Inside(b, hid); foreach (var r in n.w.plan.rooms) { Coverings.Ahead(r.wall); Coverings.Ahead(r.floor); Coverings.Ahead(r.ceil); }
                    if (!blind) { n.full = new Mason(); n.spots = ShoreHouse.Make(b, 3, hid, n.full, false, n.w.real).spots; n.full.Pack(); n.plain = new Mason(); ShoreHouse.Make(b, 2, hid, n.plain, false, n.w.real); n.plain.Pack(); }
                    n.t = ShoreHouse.Carpentry(b, n.w); if (!blind) n.t.m.Pack();
                    foreach (var o in n.w.plan.openings.Concat(n.w.more)) if (o.kind == "door") foreach (int half in o.w > 1.45f ? new[] { -1, 1 } : new[] { 0 }) { var (m, hinge) = ShoreHouse.LeafOf(b, n.w.plan, o, half); if (!blind) m.Pack(); n.leaves.Add((o, half, m, m.Bounds(), hinge)); }
                });
                n.bump = await Bump(() => { var m = new Mason(); ShoreHouse.Make(b, 1, hid, m, false, n.w.real); return m; }); if (ShoreHouse.Round(b)) n.tread = await Bump(() => ShoreHouse.Treads(b));
            }
            catch (Exception e) { Debug.LogError($"[Town] the inside of {b.id}: {e}"); h.noRooms = true; n = null; }
            _coming--; h.coming = false;
            if (this == null || n == null || n.bump == null || h.go == null || h.b != b) { if (n?.bump != null) Destroy(n.bump); if (n?.tread != null) Destroy(n.tread); if (this != null && h.go != null && h.b != b && atOnce) RoomsUpFor(h, true); return; }
            h.coming = true; _coming++; var up = PutUp(h, n, atOnce); if (atOnce) while (up.MoveNext()) { } else StartCoroutine(Hitches.Each("a house's rooms", up, h.b.id));
        }

        IEnumerator PutUp(House h, Indoor n, bool atOnce)
        {
            var b = h.b; bool blind = Blind; string key = "town:" + b.id; var clock = System.Diagnostics.Stopwatch.StartNew(); int part = 0; void Took() { float ms = (float)clock.Elapsed.TotalMilliseconds; if (IndoorCost.Count < 4000) IndoorCost.Add(ms); if (ms > 25 && !atOnce) Debug.Log($"[Town] the inside of {b.id}: step {part} took {ms:0} ms"); part++; clock.Restart(); }
            if (h.indoor != null) RoomsDown(h, true);
            // the rooms themselves, asleep; what one bumps into in them made ready on other threads
            var made = new Opened.Made { root = new GameObject("Opened up") }; made.root.SetActive(false); made.root.transform.SetParent(h.go.transform, false); bool round = ShoreHouse.Round(b); var slow = round ? null : new HouseBuilder.Slowly(n.w.plan, "Inside " + key, n.w.over);
            while (!round && !slow.Go(atOnce ? 1e9f : 1.8f)) { Took(); yield return null; clock.Restart(); if (h.go == null || h.b != b) { if (slow.Root != null) Destroy(slow.Root); Dropped(); yield break; } }
            var house = round ? RoundHouse(h, n, blind) : slow.Root; if (house == null) { Destroy(made.root); Destroy(n.bump); h.noRooms = true; h.coming = false; _coming--; yield break; }
            house.transform.SetParent(made.root.transform, true); house.SetActive(true); made.houses.Add(house); made.plans.Add(n.w.plan); made.keys.Add(key); var shapes = new List<Mesh>(); foreach (var c in house.GetComponentsInChildren<MeshCollider>(true)) if (c.sharedMesh != null && c.sharedMesh != n.tread) shapes.Add(c.sharedMesh); Took();
            var bake = Together.World.Solids.Ready(shapes); if (atOnce) bake.Wait(); else while (!bake.IsCompleted) { yield return null; clock.Restart(); if (h.go == null || h.b != b) { bake.Wait(); Dropped(); yield break; } }

            // (a room's own light keeps clear of its chimney)
            foreach (var l in house.GetComponentsInChildren<RoomLamp>(true))
            {
                var r = n.w.plan.rooms.Find(q => l.name == "Light_" + q.id); if (r == null) continue; float z = n.w.plan.StoreyOf(r.storey).z, x = (r.x0 + r.x1) / 2, y = (r.y0 + r.y1) / 2; float Off(float u, float v) { float o = 9; foreach (var q in n.w.hearths) { if (q.z > z + 1.5f || q.top < z + 1f) continue; var f = q.Foot; o = Mathf.Min(o, new Vector2(Mathf.Max(0, Mathf.Max(f.x0 - u, u - f.x1)), Mathf.Max(0, Mathf.Max(f.y0 - v, v - f.y1))).magnitude); } return o; }
                if (Off(x, y) > 1.1f) continue; float best = Off(x, y); foreach (float t in new[] { 0.2f, 0.35f, 0.65f, 0.8f }) foreach (bool wide in new[] { true, false }) { float u = wide ? Mathf.Lerp(r.x0, r.x1, t) : (r.x0 + r.x1) / 2, v = wide ? (r.y0 + r.y1) / 2 : Mathf.Lerp(r.y0, r.y1, t), o = Mathf.Min(1.6f, Off(u, v)); if (o > best + 0.05f) { best = o; x = u; y = v; } }
                var p = l.transform.position; var w = PlanDoc.World(x, y, 0); var w0 = PlanDoc.World((r.x0 + r.x1) / 2, (r.y0 + r.y1) / 2, 0); l.transform.position = p + l.transform.parent.TransformVector(w - w0);
            }

            // its doors, as a joiner makes them; its beams and hearths
            var named = new Dictionary<string, Transform>(); foreach (var d in house.GetComponentsInChildren<Door>(true)) named[d.name] = d.transform; var at = n.w.plan.frame;
            foreach (var (o, half, m, box, hinge) in n.leaves)
            {
                string name = (o.id.StartsWith("Door_") ? "" : "Door_") + o.id + "_Leaf2"; if (!named.TryGetValue(name, out var leaf)) continue; var door = leaf.GetComponent<Door>();
                if (half > 0)
                {
                    var g = new GameObject(name + "b"); g.transform.SetParent(leaf.parent, false); g.transform.SetPositionAndRotation(leaf.position, leaf.rotation); g.AddComponent<MeshFilter>(); g.AddComponent<MeshRenderer>(); g.AddComponent<BoxCollider>();
                    door = g.AddComponent<Door>(); door.kind = Door.Kind.Swing; leaf = g.transform;
                }
                var mr = leaf.GetComponent<MeshRenderer>(); if (!blind) { var me = m.Make("door"); n.made.Add(me); leaf.GetComponent<MeshFilter>().sharedMesh = me; mr.sharedMaterials = me.subMeshCount > 1 ? _both : new[] { _house }; } var bc = leaf.GetComponent<BoxCollider>(); bc.center = box.center; bc.size = box.size;
                door.hinge = at.MultiplyPoint3x4(hinge); door.openAngle = o.facade ? 88f : 92f; door.locked = o.locked; n.doors.Add(door);
            }
            foreach (var d in house.GetComponentsInChildren<Door>(true)) if (!n.doors.Contains(d)) n.doors.Add(d);
            var wood = new GameObject("Beams and hearths"); wood.transform.SetParent(made.root.transform, false);
            if (!blind) { n.wood = n.t.m.Make("beams and hearths"); wood.AddComponent<MeshFilter>().sharedMesh = n.wood; var r = wood.AddComponent<MeshRenderer>(); r.sharedMaterial = _house; r.shadowCastingMode = ShadowCastingMode.Off; }
            foreach (var s in n.t.solid) { var c = wood.AddComponent<BoxCollider>(); c.center = s.center; c.size = s.size; }
            if (!blind) foreach (var f in n.t.fires) n.fires.Add(HearthFire.Begin(made.root.transform, f, _house));
            foreach (var l in house.GetComponentsInChildren<RoomLamp>(true)) { var r = n.w.plan.rooms.Find(q => l.name == "Light_" + q.id); n.lamps.Add((l, r != null && r.storey != n.w.plan.storeys[0].id)); }
            Took(); if (!atOnce) { yield return null; clock.Restart(); if (h.go == null || h.b != b) { Dropped(); yield break; } }

            // its walls and roof as they are when it is hollow
            if (!blind) n.fullMesh = n.full.Make("house, open"); Took(); if (!atOnce) { yield return null; clock.Restart(); if (h.go == null || h.b != b) { Dropped(); yield break; } }
            if (!blind) n.plainMesh = n.plain.Make("house, open, plainer"); Took(); if (!atOnce) { yield return null; clock.Restart(); if (h.go == null || h.b != b) { Dropped(); yield break; } } var walls = new GameObject("Its walls and roof"); walls.transform.SetParent(made.root.transform, false); n.walls = walls.AddComponent<MeshCollider>(); n.walls.sharedMesh = n.bump; foreach (var c in h.go.GetComponents<MeshCollider>()) c.enabled = false;
            Door.Streaming = true; try { made.root.SetActive(true); } finally { Door.Streaming = false; } Took();
            made.shown = made.root.GetComponentsInChildren<Renderer>(true); made.lights = made.root.GetComponentsInChildren<Light>(true); foreach (var r in made.shown) Coverings.Register(r);
            HousePlan.Also(key, n.w.plan, Opened.NameOf(b)); n.full = n.plain = null; n.t = null; h.indoor = n; h.open = made; h.nearAt = Time.unscaledTime; h.coming = false; _coming--; if (!blind) House4(h, Distance(h, Together.Fly.Drone.Eye));
            Net.NetGame.Instance?.DoorsCame(n.doors); Took(); RoomsCame?.Invoke(b.id);

            void Dropped() { if (made.root != null) Destroy(made.root); foreach (var m in n.made) Destroy(m); if (n.wood != null) Destroy(n.wood); if (n.fullMesh != null) Destroy(n.fullMesh); Destroy(n.bump); if (n.tread != null) Destroy(n.tread); h.coming = false; _coming--; }
        }

        /// <summary>The rooms of a round building: what one walks on and bumps into, its lamps, its ladders, its doors (dressed later, like any other's),
        /// and in a mill the wheels. (What one sees of it comes with its beams: ShoreHouse.Round.cs.)</summary>
        GameObject RoundHouse(House h, Indoor n, bool blind)
        {
            var b = h.b; var g = new GameObject("Inside town:" + b.id); g.SetActive(false); g.transform.SetParent(h.go.transform, false); if (n.tread != null) { var f = new GameObject("Floors and stairs"); f.transform.SetParent(g.transform, false); f.AddComponent<MeshCollider>().sharedMesh = n.tread; }
            foreach (var q in n.t.lamps) { var r = n.w.plan.rooms.Find(x => x.name == q.room); var l = new GameObject("Light_" + r?.id).AddComponent<Light>(); l.transform.SetParent(g.transform, false); l.transform.localPosition = q.at; l.type = LightType.Point; l.range = q.far; l.color = new Color(1f, 0.87f, 0.72f); l.shadows = LightShadows.None; l.gameObject.AddComponent<RoomLamp>(); }
            foreach (var c in n.t.climbs)
            {
                var l = new GameObject("Hatch_" + n.w.plan.tag + c.id + "_Ladder"); l.transform.SetParent(g.transform, false); var d = c.head - c.foot; l.transform.localPosition = (c.foot + c.head) / 2; l.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(d, Vector3.Cross(Vector3.up, d)).normalized, d.normalized);
                l.AddComponent<BoxCollider>().size = new Vector3(0.50f, d.magnitude, 0.09f); var use = l.AddComponent<Ladder>(); use.bottom = h.go.transform.TransformPoint(c.bottom); use.top = h.go.transform.TransformPoint(c.top);
            }
            foreach (var (o, half, _, _, _) in n.leaves) { var l = new GameObject("Door_" + o.id + "_Leaf2" + (half > 0 ? "b" : "")); if (half > 0) { Destroy(l); continue; } l.transform.SetParent(g.transform, false); l.AddComponent<MeshFilter>(); l.AddComponent<MeshRenderer>(); l.AddComponent<BoxCollider>(); l.AddComponent<Door>().kind = Door.Kind.Swing; }
            if (!blind && b.kind == "windmill") MillWorks.Begin(b, g.transform, h.go.GetComponentInChildren<MillSails>(true), _house, n.made); return g;
        }

        /// <summary>Takes a house's rooms down again: it stands closed, as from afar.</summary>
        void RoomsDown(House h, bool atOnce = false)
        {
            var n = h.indoor; var m = h.open; if (n == null) return; Clear(h.b.id); h.indoor = null; h.open = null; string key = "town:" + h.b.id;
            Net.NetGame.Instance?.DoorsGo(n.doors); HousePlan.Also(key, null, null); if (m.shown != null) Coverings.Forget(m.shown);
            if (h.go != null) foreach (var c in h.go.GetComponents<MeshCollider>()) c.enabled = true;
            if (m.root != null) { if (atOnce) DestroyImmediate(m.root); else Destroy(m.root); }
            foreach (var me in n.made) Destroy(me); foreach (var me in new[] { n.wood, n.fullMesh, n.plainMesh, n.bump, n.tread }) if (me != null) Destroy(me);
            if (!Blind && h.mf != null) House4(h, Distance(h, Together.Fly.Drone.Eye)); RoomsWent?.Invoke(h.b.id);
        }
        /// <summary>A house of the towns was changed inside (or outside): what stands of it is made again.</summary>
        void RoomsAgain(House h) { h.noRooms = false; if (h.indoor != null && !h.coming) RoomsUpFor(h, true); }
        /// <summary>The plan of a house's inside as it stands, or null while it doesn't.</summary>
        public PlanDoc RoomsOf(string id) => _houses.TryGetValue(id, out var h) && h.indoor != null ? h.indoor.w.plan : null;
    }

    /// <summary>A fire in a hearth: tongues of flame that move, the light they throw into the room, and its crackle for whoever sits by it.</summary>
    public sealed class HearthFire : MonoBehaviour
    {
        const int Frames = 48; static Mesh[] _frames; static AudioClip _crackle; MeshFilter _f; Light _l; AudioSource _s; float _t, _seed; int _shown = -1; float _bright;
        /// <summary>How high it burns: 1 a good fire, a fifth of that banked for the night, 0 a cold hearth.</summary>
        public float Burn = 1f; float _burn = 1f; Vector3 _full; MeshRenderer _r;
        public static HearthFire Begin(Transform house, ShoreHouse.Fire f, Material mat)
        {
            if (_frames == null || _frames[0] == null) { _frames = new Mesh[Frames]; for (int i = 0; i < Frames; i++) _frames[i] = ShoreHouse.Flame(i, Frames).Pack().Make("flames"); }
            var g = new GameObject("Fire"); g.transform.SetParent(house, false); g.transform.localPosition = f.at; g.transform.localRotation = Quaternion.LookRotation(f.look, Vector3.up); g.transform.localScale = new Vector3(f.wide, Mathf.Min(0.42f, f.wide * 0.55f), f.wide);
            var me = g.AddComponent<HearthFire>(); me._f = g.AddComponent<MeshFilter>(); var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; me._seed = f.at.x * 3.1f + f.at.z * 7.7f; me._t = me._seed;
            var lg = new GameObject("Its light"); lg.transform.SetParent(house, false); lg.transform.localPosition = f.at + f.look * 0.45f + Vector3.up * 0.35f; me._l = lg.AddComponent<Light>(); me._l.type = LightType.Point; me._l.color = new Color(1f, 0.64f, 0.36f); me._l.range = 5.2f; me._l.shadows = LightShadows.None; me._bright = 1.5f * Mathf.Clamp(f.wide, 0.5f, 1f); me._l.intensity = me._bright; me._r = r; me._full = g.transform.localScale; return me;
        }
        void Update()
        {
            using var tookHere = Hitches.Took("towns");
            if (_burn != Burn) { _burn = Mathf.MoveTowards(_burn, Burn, Time.deltaTime * 0.7f); float b = Mathf.Sqrt(_burn); transform.localScale = new Vector3(_full.x * Mathf.Lerp(0.55f, 1f, b), _full.y * Mathf.Lerp(0.25f, 1f, b), _full.z * Mathf.Lerp(0.6f, 1f, b)); bool on = _burn > 0.02f; if (_r.enabled != on) { _r.enabled = on; _l.enabled = on; } }
            _t += Time.deltaTime; int k = (int)(_t * 20f) % Frames;      /* (many small steps, one round in two and a half seconds: the tongues sway, they don't jump) */ if (k < 0) k += Frames; if (k != _shown) { _shown = k; _f.sharedMesh = _frames[k]; }
            _l.intensity = _bright * Mathf.Lerp(0.3f, 1f, _burn) * (0.90f + 0.03f * Mathf.Sin(_t * 0.7f + _seed));
            if (Application.isBatchMode) return; float d = (Together.Fly.Drone.Eye - transform.position).magnitude;
            if (d < 9f && _burn > 0.02f) { if (_s == null) { _s = gameObject.AddComponent<AudioSource>(); _s.playOnAwake = false; _s.loop = true; _s.spatialBlend = 1; _s.dopplerLevel = 0; _s.rolloffMode = AudioRolloffMode.Linear; _s.minDistance = 0.8f; _s.maxDistance = 8f; _s.clip = _crackle != null ? _crackle : _crackle = Crackle(); _s.time = Mathf.Repeat(Mathf.Abs(_seed), 5f); } if (!_s.isPlaying) _s.Play(); _s.volume = 0.20f * Mathf.Lerp(0.35f, 1f, _burn) * Together.UI.Settings.Volume; } else if (_s != null && _s.isPlaying) _s.Stop();
        }
        static AudioClip Crackle()
        {
            const int R = 24000; int n = R * 7; var a = new float[n]; var r = new System.Random(19); float l1 = 0, l2 = 0; float N() => (float)r.NextDouble() * 2 - 1;
            for (int i = 0; i < n; i++) { float w = N(); l1 += (w - l1) * 0.045f; l2 += (l1 - l2) * 0.045f; a[i] = l2 * (0.9f + 0.4f * Mathf.Sin(i / (float)n * Mathf.PI * 6)); }
            for (int c = 0; c < 58; c++) { int at = r.Next(n - 2400); float v = 0.10f + 0.45f * Mathf.Pow((float)r.NextDouble(), 3), k = 0.90f + 0.09f * (float)r.NextDouble(), b = 0; int len = 240 + r.Next(1600); for (int i = 0; i < len; i++) { b += (N() - b) * (1 - k * 0.55f); a[at + i] += b * v * Mathf.Exp(-i / (len * 0.16f)); } }
            for (int i = 0; i < 2400; i++) { float t = i / 2400f; a[i] = Mathf.Lerp(a[n - 2400 + i], a[i], t); } var q = AudioClip.Create("fire", n - 2400, 1, R, false); var cut = new float[n - 2400]; Array.Copy(a, cut, cut.Length); q.SetData(cut, 0); return q;
        }
    }
}
