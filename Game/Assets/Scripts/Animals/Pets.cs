using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Animals
{
    /// <summary>
    /// My pets: wild animals that came to trust me completely. They are mine wherever I play (pets.json, on this
    /// computer), all of them follow me at once, along the very way I went (so through doors, up stairs, into lifts),
    /// and they wear what I wear: with flying shoes or wings on they fly beside me (a bird on its own wings: it wears none of the flying gear), on a bike they ride in the basket
    /// and behind the saddle. Use on one strokes it. The Pets app on the phone names them, can ask one to wait, and
    /// sends them out to find somebody (Pets.Find.cs).
    /// My game moves mine and tells everyone else where they are.
    /// </summary>
    [DefaultExecutionOrder(5)]      // (after I have moved: what flies with me goes by where I am this very frame)
    public partial class Pets : MonoBehaviour
    {
        public static Pets One { get; private set; }
        void Awake() { One = this; }

        [Serializable]
        public class Pet
        {
            public string species, name; public int seed; public string since = ""; public bool stay;
            /// <summary>Where it was told to wait, and whose world that spot is in ("mine", or "room:" and the host's name):
            /// kept in the file with it, so it is waiting where it was left when the game is opened again. (Her report of
            /// 2026-12-24: "why are my dogs stuck in the corner of my house? I can't get them out": the spot was never
            /// written down, so after the game had been shut a waiting pet stood at the middle of the world, which is the
            /// outside corner of the house.) Empty in a file from before the spot was kept.</summary>
            public Vector3 stayAt; public string stayIn = "";
            /// <summary>Sent home (Pets.Orders.cs): it lives in and round my own house as it pleases until I call it
            /// (Pets.Home.cs). Kept in the file with it: it is at home when the game is opened again.</summary>
            public bool home;
            /// <summary>It waits in another world than the one I am in: it is there, not here.</summary>
            [NonSerialized] public bool away;
            [NonSerialized] public Creature body; [NonSerialized] public Vector3 pos; [NonSerialized] public float yaw, still, happy; [NonSerialized] public byte state; [NonSerialized] public bool put; [NonSerialized] public Bird bird; [NonSerialized] public Crossing sea; [NonSerialized] public Below below; [NonSerialized] public float spin, go, hop; [NonSerialized] public Vector3 hopFrom; [NonSerialized] public byte place, placed;      // (0 on its own feet, 1 on a seat of my ride, 2 on its deck, 3 in what carries me)
           
            /// <summary>Sent out to find somebody (Pets.Find.cs): the search it is on, and how it is getting on.</summary>
            [NonSerialized] public Hunt hunt; [NonSerialized] public Scout scout;
            /// <summary>At home: where it is wandering to, or how it is resting (Pets.Home.cs).</summary>
            [NonSerialized] public Roam roam;
            /// <summary>Told to make all the noise it can, and near enough to the one it was sent after to do it.</summary>
            [NonSerialized] public bool rowdy;
            /// <summary>How much of my own way it is taken along as I fly (0 to 1).</summary>
            [NonSerialized] public float with;
        }
        [Serializable] class Saved { public List<Pet> pets = new List<Pet>(); }
        static Saved _saved;
        /// <summary>The player's pets; a companion's are in a file of her own (her copy of the game runs on the same computer).</summary>
        static string FilePath
        {
            get
            {
                if (!NetGame.Headless) return Path.Combine(Application.persistentDataPath, "pets.json");
                string name = NetGame.Instance != null ? NetGame.Instance.playerName : null; if (string.IsNullOrWhiteSpace(name)) return null;
                var safe = new string(name.Trim().ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());
                return Path.Combine(Application.persistentDataPath, "ai", "pets-" + safe + ".json");
            }
        }
        static Saved Data
        {
            get
            {
                if (_saved != null) return _saved;
                _saved = new Saved();
                try { string f = FilePath; if (f == null) { var none = _saved; _saved = null; return none; } if (HouseLayout.SaveEnabled && !Wildlife.Testing && File.Exists(f)) _saved = JsonUtility.FromJson<Saved>(File.ReadAllText(f)) ?? new Saved(); }
                catch (Exception e) { Debug.LogWarning("[Pets] couldn't read my pets: " + e.Message); }
                foreach (var p in _saved.pets) Mend(p);
                return _saved;
            }
        }
        static void Save()
        {
            if (!HouseLayout.SaveEnabled || Wildlife.Testing) return;
            try { string f = FilePath; if (f == null) return; Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllText(f, JsonUtility.ToJson(Data, true)); }
            catch (Exception e) { Debug.LogWarning("[Pets] couldn't save my pets: " + e.Message); }
        }
        /// <summary>One read from a file written before a waiting pet's spot was kept: nobody knows any more where it
        /// was told to wait, so it stops waiting and is with me again (it is not left standing at the middle of the world).</summary>
        public static bool Mend(Pet p)
        {
            if (p == null || !p.stay || !string.IsNullOrEmpty(p.stayIn)) return false;
            p.stay = false; p.stayAt = Vector3.zero;
            Debug.Log($"[Pets] {p.name} was told to wait before the game kept where: it is with me again");
            return true;
        }
        /// <summary>Whose world I am in: "mine" (alone, or hosting), or "room:" and the name of the one I am a guest of
        /// (the key my worn things are kept by too: Player/WornSave.cs). Null in the moment between joining and
        /// hearing whose room it is.</summary>
        static string World(NetGame n) => n == null || !n.InRoom || n.IsHost ? "mine" : n.HostName != null ? "room:" + n.HostName.Trim().ToLowerInvariant() : null;
        static string _world = "mine";
        public static string WorldNow => _world;
        /// <summary>For the test: as if I were in this world ("mine", "room:somebody"); null lets it go by the room again.</summary>
        public static string TestWorld;
        public static List<Pet> Mine => Data.pets;
        public List<Pet> Mine_ => Data.pets;
        public static event Action Changed;
        int _version = 1;
        void Touch() { _version++; Save(); Changed?.Invoke(); var hub = Together.Phone.PhoneHub.Instance; if (hub != null) hub.Changed(); }

        static readonly Dictionary<string, string[]> Names = new Dictionary<string, string[]>
        {
            ["pigeon"] = new[] { "Pip", "Crumb", "Dove", "Biscuit", "Pebble" }, ["crow"] = new[] { "Inky", "Soot", "Jet", "Corvo", "Pepper" }, ["raven"] = new[] { "Nevermore", "Onyx", "Midnight", "Rook", "Sable" },
            ["hedgehog"] = new[] { "Bramble", "Conker", "Thistle", "Prickle", "Hazel" }, ["fox"] = new[] { "Maple", "Ember", "Russet", "Fern", "Saffron" },
            ["chihuahua"] = new[] { "Peanut", "Taco", "Bean", "Chico", "Nacho" }, ["village_dog"] = new[] { "Dahuang", "Wangcai", "Doudou", "Laifu", "Xiaohei" },
        };

        /// <summary>A wild animal has decided I am its person.</summary>
        public Pet Adopt(Species sp, int seed, Vector3 at, float yaw)
        {
            var pool = Names.TryGetValue(sp.id, out var n) ? n : new[] { sp.name };
            string name = pool[(seed & 0x7fffffff) % pool.Length]; int k = 2; string basis = name;
            while (Mine.Any(p => p.name == name)) name = basis + " " + k++;
            var pet = new Pet { species = sp.id, name = name, seed = seed, since = DateTime.Now.ToString("yyyy-MM-dd"), pos = at, yaw = yaw, put = true };
            Mine.Add(pet); Touch();
            Debug.Log($"[Pets] {name} the {sp.name} is mine now ({Mine.Count} in all)");
            return pet;
        }
        public void Rename(int i, string name) { if (i < 0 || i >= Mine.Count || string.IsNullOrWhiteSpace(name)) return; Mine[i].name = name.Trim().Substring(0, Mathf.Min(24, name.Trim().Length)); Touch(); }
        public void Stay(int i, bool stay)
        {
            if (i < 0 || i >= Mine.Count) return; var p = Mine[i]; if (p.away) return;
            Unbusy(p); if (stay) p.home = false;
            p.stay = stay; p.stayAt = stay ? p.pos : Vector3.zero; p.stayIn = stay ? _world : ""; Touch();
        }
        /// <summary>Set free: it goes back to being a wild animal somewhere (asked for, and confirmed, in the Pets app).</summary>
        public void Free(int i) { if (i < 0 || i >= Mine.Count) return; var p = Mine[i]; Unbusy(p); _freedNew.Remove(p); if (p.body != null) Destroy(p.body.gameObject); Debug.Log($"[Pets] {p.name} set free"); Mine.RemoveAt(i); Touch(); }

        // ------------------------------------------------------------------ the way I went
        readonly List<Vector3> _trail = new List<Vector3>();
        Vector3 _lastMe; float _mySpeed, _aloft, _myUp; Vector3 _myStep;
        static bool InLift(FirstPersonController me)
        {
            var at = me.transform.position;
            foreach (var c in Together.Build.LiftCar.All)
            {
                if (c == null || c.Car == null) continue;
                var d = at - c.Car.position;
                if (d.y > -0.4f && d.y < 2.4f && d.x * d.x + d.z * d.z < 1.3f * 1.3f) return true;
            }
            return false;
        }
        void Trail(FirstPersonController me, float dt)
        {
            var at = me.transform.position;
            // (by the time that has really gone by: when the game stops for a moment I am as much further on as that took,
            // and going by a shorter time made that look like a leap and forgot how fast I was)
            float real = Mathf.Max(Time.deltaTime, 1e-4f); var step = at - _lastMe; float gone = step.magnitude; _lastMe = at;
            bool put = gone > 3f && gone > Mathf.Max(60f, _mySpeed * 3f) * real + 1f;      // (I was put somewhere else: nobody flies that fast)
            _myStep = put ? Vector3.zero : step; var went = _myStep / real;
            _mySpeed = Mathf.Lerp(_mySpeed, went.magnitude, 1f - Mathf.Exp(-6f * real)); _myVel = Vector3.Lerp(_myVel, went, 1f - Mathf.Exp(-6f * real));
            if (_trail.Count == 0 || (_trail[_trail.Count - 1] - at).sqrMagnitude > 0.3f * 0.3f) { _trail.Add(at); if (_trail.Count > 500) _trail.RemoveRange(0, 100); }
            if (_trail.Count > 0 && (_trail[_trail.Count - 1] - at).sqrMagnitude > 30f * 30f) { _trail.Clear(); _trail.Add(at); }      // (I was put somewhere else)
            bool floor = FloorBelow(at + Vector3.up * 0.3f, 1.1f, me.transform, out _);
            _aloft = floor ? 0f : _aloft + dt;
            _myUp = me.OnPogo && FloorBelow(at + Vector3.up * 0.3f, 14f, me.transform, out var ground) ? Mathf.Max(0f, at.y - ground.point.y) : 0f;
        }
        static readonly RaycastHit[] _hits = new RaycastHit[24];
        /// <summary>The nearest floor under a point that isn't part of this person (their own body has things a ray can hit).</summary>
        static bool FloorBelow(Vector3 from, float far, Transform skip, out RaycastHit best)
        {
            best = default; float d0 = float.MaxValue;
            int n = Physics.RaycastNonAlloc(from, Vector3.down, _hits, far, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (skip != null && _hits[i].collider.transform.IsChildOf(skip)) continue;
                if (_hits[i].distance < d0) { d0 = _hits[i].distance; best = _hits[i]; }
            }
            return d0 < float.MaxValue;
        }

        /// <summary>The point this far back along the way I came, and which way I was going there.</summary>
        Vector3 Back(FirstPersonController me, float far, out Vector3 along)
        {
            var at = me.transform.position; along = me.transform.forward; float gone = 0;
            for (int i = _trail.Count - 1; i >= 0; i--)
            {
                float d = Vector3.Distance(at, _trail[i]);
                if (gone + d >= far) { var p = Vector3.Lerp(at, _trail[i], (far - gone) / Mathf.Max(d, 1e-4f)); var a = at - _trail[i]; a.y = 0; if (a.sqrMagnitude > 1e-6f) along = a.normalized; return p; }
                gone += d; var b = at - _trail[i]; b.y = 0; if (b.sqrMagnitude > 1e-6f) along = b.normalized; at = _trail[i];
            }
            var f = me.transform.forward; f.y = 0; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward; along = f;
            return at - f * (far - gone);
        }

        // ------------------------------------------------------------------ every frame
        float _nextSend, _nextRoster; int _sentVersion; string _shoes = "", _wings = "", _gloves = "";
        public string GlovesWorn => _gloves;
        /// <summary>For tests: how the first pet is travelling with me ("carried", "seat", "deck", "hop", "paddle", "fly", "foot").</summary>
        public string How { get; private set; } = "";
        public string Shoes => _shoes; public string Wings => _wings;
        /// <summary>How long I have been off the ground (for tests).</summary>
        public float Aloft => _aloft;

        static string Model(Placed p) { if (p == null || p.catalogueId == null) return ""; int cut = p.catalogueId.IndexOfAny(new[] { '@', '#', '~' }); return cut < 0 ? p.catalogueId : p.catalogueId.Substring(0, cut); }

        void Update() { using (Hitches.Took("pets")) Every(); }
        void Every()
        {
            var net = NetGame.Instance; var me = Media.Radio.LocalPlayer();
            if (net == null || me == null) { foreach (var p in Mine) if (p.body != null) { Destroy(p.body.gameObject); p.body = null; p.put = false; } ClearOthers(); _trail.Clear(); ForgetHunts(); _homeFrom = -1f; return; }
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            string world = TestWorld ?? World(net) ?? _world;
            if (world != _world) { string was = _world; _world = world; WorldChanged(was); }
            if (_homeFrom < 0f) _homeFrom = Time.time + HomeAfter;
            Trail(me, dt); ShipLook(me, dt); BirdsLook(me, dt); HuntsTick(me, net, dt); HomeTick(dt); ErrandsTick();
            string shoes = me.Feet != null ? Model(me.Feet.placed) : "", wings = me.Worn != null ? Model(me.Worn.placed) : "";
            string gloves = me.Gloved != null ? Model(me.Gloved.placed) : "";
            if (shoes != _shoes || wings != _wings || gloves != _gloves) { _shoes = shoes; _wings = wings; _gloves = gloves; _version++; }
            var ride = me.Riding; int seat = 0;
            for (int i = 0; i < Mine.Count; i++)
            {
                var p = Mine[i]; var sp = Species.Get(p.species); if (sp == null) continue;
                // (told to wait in another world, my own or a friend's: it is there, not here. And one that is at home
                // is in my own world, not in a friend's)
                bool away = (p.stay && p.stayIn != _world) || (p.home && p.scout == null && _world != "mine");
                if (away != p.away) { p.away = away; var hub = Together.Phone.PhoneHub.Instance; if (hub != null) hub.Changed(); }
                if (away) { if (p.body != null) { Destroy(p.body.gameObject); p.body = null; } p.put = false; p.bird = null; p.state = Creature.Gone; continue; }
                if (p.body == null)
                {
                    // (one that is at home is put in or round the house, once the house has had a moment to be there)
                    if (p.home && p.scout == null && !p.put && (Time.time < _homeFrom || !HomePlace(p, sp))) continue;
                    p.body = Creature.Make(sp, p.seed); if (p.body == null) continue;
                    var pet = p; p.body.petName = () => pet.name; p.body.owner = () => NetGame.Instance != null ? NetGame.Instance.playerName : "someone"; p.body.word = _ => "stroke " + pet.name; p.body.use = _ => Stroke(pet);
                    // (one that waits is where it was left; the others are behind me)
                    if (!p.put) { p.pos = p.stay ? p.stayAt : Back(me, 0.8f + 0.6f * i, out _); p.yaw = me.transform.eulerAngles.y; p.put = true; }
                }
                p.body.called = p.name; p.body.Wear(_shoes, _wings, _gloves);
                p.rowdy = false;
                var was = p.pos; float yawWas = p.yaw; Step(me, p, sp, i, ride, ref seat, dt);
                // (off the railway: it waits at the side while a train is due, and gets off the rails when one comes. World/RailSafe.cs)
                if (me.Aboard == null || p.stay || p.home)
                {
                    p.pos = Together.World.RailSafe.Keep(was, p.pos, dt, p.stay || p.home, out bool held);
                    if (held) { var go = p.pos - was; go.y = 0; bool moves = go.sqrMagnitude > 1e-6f; if (p.state != Creature.Fly && p.state != Creature.Float) p.state = moves ? Creature.Run : sp.bird || sp.hog ? Creature.Idle : Creature.Sit; p.yaw = moves ? Mathf.Atan2(go.x, go.z) * Mathf.Rad2Deg : yawWas; }
                }
                p.body.rowdy = p.rowdy;
                // (into the basket, onto the deck, off again: it hops there, it isn't simply there)
                var leap = p.pos - was - _myStep; float leapt = leap.magnitude; bool other = p.place != p.placed; p.placed = p.place; if (other && leapt > 0.08f && leapt < 3f) { p.hopFrom = p.hopFrom * p.hop - leap; p.hop = 1f; }
                var seen = p.pos; if (p.hop > 0f) { p.hop = Mathf.Max(0f, p.hop - dt / 0.34f); float left = p.hop * p.hop * (3f - 2f * p.hop); seen += p.hopFrom * left + Vector3.up * (Mathf.Sin(p.hop * Mathf.PI) * Mathf.Min(0.22f, p.hopFrom.magnitude * 0.3f)); if (p.hop <= 0f) p.hopFrom = Vector3.zero; }
                p.body.transform.SetPositionAndRotation(seen, Quaternion.Euler(0, p.yaw, 0));
                p.body.state = p.state; p.body.aloft = p.state == Creature.Fly || p.state == Creature.Float;
            }
            if (net.InRoom)
            {
                if (_sentVersion != _version || Time.time > _nextRoster) { _sentVersion = _version; _nextRoster = Time.time + 4f; net.SendPetRoster(Mine, _shoes, _wings, _gloves); }
                if (Time.time > _nextSend && Mine.Count > 0) { _nextSend = Time.time + 0.12f; net.SendPets(Mine); }
            }
            ShowOthers(dt);
        }

        /// <summary>When the ones that are at home may be put there (a moment after the game is up: the house I play in
        /// is built as it starts).</summary>
        float _homeFrom = -1f;
        /// <summary>For tests: how long after the game is up that is (seconds).</summary>
        public static float HomeAfter = 2.5f;

        /// <summary>I am in another world than a moment ago (into a friend's game, or out of it again): whatever was on
        /// its way somewhere in the world I left is where it was going. One on its way home is at home; one on its way
        /// to where it is to wait is waiting there; one coming to me is with me.</summary>
        void WorldChanged(string was)
        {
            foreach (var p in Mine)
            {
                var s = p.scout; if (s == null || p.hunt != null) continue;
                p.scout = null; p.roam = null; _shutNew.Remove(p);
                if (s.mode != GoingHome && s.mode != ToWait) continue;
                if (p.body != null) { Destroy(p.body.gameObject); p.body = null; }
                p.put = false; p.bird = null;
            }
            _homeHas = false; _homeFrom = Time.time + HomeAfter;
            Debug.Log($"[Pets] I am in another world now ({was} -> {_world})");
            PhoneChanged();
        }

        void Step(FirstPersonController me, Pet p, Species sp, int i, Ride ride, ref int seat, float dt)
        {
            var owner = me.transform.position; var body = p.body;
            // (my own head, wherever the camera is: her report of 2026-12-24, "the dogs and crows etc always looking and
            // reacting to the camera not my character". Everything below goes by me.HeadPoint and my body, never me.head.)
            body.lookAt = me.HeadPoint; p.place = 0;
            // ---- sent out to find somebody: looking, watching them, or on its way home (Pets.Find.cs)
            // (one that is shut in with no way out is simply with me, as below, until there is a way: Pets.Find.cs, ShutIn)
            if (p.scout != null && !p.scout.waiting) { HuntStep(me, p, sp, i, dt); if (i == 0) How = "out"; return; }
            // (shut in on an errand that is no search, it waits where it is: Pets.Orders.cs)
            if (p.scout != null && p.hunt == null) { ErrandWait(p, sp, dt); if (i == 0) How = "out"; return; }
            if (p.scout != null && p.hunt != null && NetGame.Instance != null) HuntLook(p.hunt, p, sp, p.scout, i, Target(p.hunt, NetGame.Instance));
            // ---- sent home: in and round the house as it pleases (Pets.Home.cs)
            if (p.home) { HomeStep(me, p, sp, i, dt); if (i == 0) How = "home"; return; }
            // ---- a bird that perches: in the air round me or up on something high, never on the floor (Pets.Perch.cs)
            if (Perches(sp))
            {
                // ---- I am on a sailing ship: round the whole of her, or up on her rails and masts while I am inside (Pets.Ship.cs)
                if (!p.stay && ShipStep(me, p, sp, i, dt)) return;
                if (Time.time < p.happy && p.bird != null && p.bird.mode == Perched) { p.state = Creature.Happy; return; }
                if (!p.stay && InLift(me))
                {
                    // (in a lift's car there is nowhere to fly to: it hovers by my head)
                    var head = me.HeadPoint;
                    var by = head + Quaternion.Euler(0, i * 67f + Time.time * 40f, 0) * Vector3.forward * (0.35f + 0.07f * (i % 3)) + Vector3.up * (0.1f + 0.1f * (i % 3));
                    by.y = Mathf.Min(by.y, _near.ceil - 0.3f);
                    // (left far behind, it is simply there, as it is everywhere else: Pets.Perch.cs)
                    if ((p.pos - head).sqrMagnitude > 35f * 35f) p.pos = by;
                    p.pos = Vector3.Lerp(p.pos, by, 1f - Mathf.Exp(-9f * dt)); p.yaw = Mathf.MoveTowardsAngle(p.yaw, i * 67f + Time.time * 40f + 90f, 300f * dt); p.state = Creature.Fly; p.still = 0;
                    if (p.bird != null) { p.bird.mode = Following; p.bird.vel = Vector3.zero; }
                    if (i == 0) How = "carried";
                    return;
                }
                if (!p.stay && ride != null && RideSeat(ride, sp, seat, out var bars, out float byaw))
                {
                    p.place = 1; seat++; p.pos = bars; p.yaw = byaw; p.state = Creature.Idle; p.still = 0; body.lookAt = null;
                    if (p.bird != null) { p.bird.mode = Following; p.bird.vel = Vector3.zero; }
                    if (i == 0) How = "seat";
                    return;
                }
                BirdStep(_near, p, sp, i, dt); return;
            }
            if (Time.time < p.happy) { p.state = Creature.Happy; return; }
            if (p.stay)
            {
                p.pos = p.stayAt; p.state = sp.bird || sp.hog ? Creature.Idle : Creature.Sit;
                if ((owner - p.pos).sqrMagnitude > 10f * 10f) body.lookAt = null;
                return;
            }
            // ---- in whatever carries me (the wish: 'join my bike, or whatever'): a balloon's basket, a tram, a boat,
            //      a cable car, a cabin of the big wheel, a lift: beside my feet, on its floor, going where it goes
            if (me.Aboard != null || InLift(me))
            {
                float facing = me.transform.eulerAngles.y;      // (the way my body faces, not the way the camera looks)
                var turn = Quaternion.Euler(0, facing, 0); float side = (i % 2 == 0 ? 1f : -1f) * (0.3f + 0.22f * (i / 2));
                var by = me.transform.position + turn * new Vector3(side, 0, 0.05f);
                if (FloorBelow(by + Vector3.up * 0.5f, 1.8f, me.transform, out var deck)) by.y = deck.point.y;
                p.place = 3; p.pos = by; p.yaw = facing; p.state = sp.bird || sp.hog ? Creature.Idle : Creature.Sit; p.still = 0; body.lookAt = null;
                if (i == 0) How = "carried";
                return;
            }
            // ---- on my bike: in the basket, behind the saddle, on the bars
            if (ride != null && RideSeat(ride, sp, seat, out var at, out float ryaw))
            {
                p.place = 1; seat++; p.pos = at; p.yaw = ryaw; p.state = sp.bird || sp.hog ? Creature.Idle : Creature.Sit; p.still = 0; body.lookAt = null;
                if (i == 0) How = "seat";
                return;
            }
            // ---- on my board or scooter: on the deck in front of my feet (two small ones side by side, or one bigger)
            if (ride != null && ride.kind != null && ride.kind.Foot && me.OnRide)
            {
                bool little = sp.bird || sp.hog || sp.id == "chihuahua"; int need = little ? 1 : 2;
                if (seat + need <= 2)
                {
                    float sideways = little ? (seat == 0 ? -0.07f : 0.07f) : 0f; seat += need;
                    p.place = 2; p.pos = me.transform.position + ride.transform.forward * 0.32f + ride.transform.right * sideways;
                    p.yaw = ride.transform.eulerAngles.y; p.state = sp.bird || sp.hog ? Creature.Idle : Creature.Sit; p.still = 0; body.lookAt = null;
                    if (i == 0) How = "deck";
                    return;
                }
            }
            // ---- behind me, along the way I came
            float far = (0.9f + 0.55f * i) * Mathf.Max(0.6f, Mathf.Min(1.2f, me.BodyHeight));
            var want = Back(me, far, out var along);
            // (in the air it keeps level with me: the way I came may be straight up or down, and a place "behind me" on it
            // would be under my feet as I hover, or over my head when I have come down)
            if (_aloft > 0.35f && !me.Swimming && !me.OnPogo) want.y = me.transform.position.y;
            else if (_aloft <= 0f && want.y > me.transform.position.y + 1.2f && !FloorBelow(want + Vector3.up * 0.3f, 1.2f, me.transform, out _)) want.y = me.transform.position.y;
            // (a little to one side of my own way, unless a wall or a table leg is there)
            var aside = Vector3.Cross(Vector3.up, along) * ((i % 2 == 0 ? 1f : -1f) * 0.22f * (1 + i / 2));
            // (and only where there is something to stand on at about the height of my way: beside a stairwell or along
            // a gallery's edge the place to one side is thin air, and it sank down it to the storey below)
            if (!Physics.Raycast(want + Vector3.up * 0.12f, aside.normalized, aside.magnitude + 0.12f, ~0, QueryTriggerInteraction.Ignore)
                && (_aloft > 0.35f || FloorBelow(want + aside + Vector3.up * 0.4f, 1.5f, me.transform, out _))) want += aside;
            bool pogo = me.OnPogo && !sp.bird;      // (it bounces along with me, it doesn't drift up after me)
            bool aloft = !pogo && !me.Swimming && _aloft > 0.35f && !FloorBelow(want + Vector3.up * 0.3f, 1.2f, me.transform, out _);
            // (through the air at speed it goes with me, and only has its own place beside me to keep)
            p.with = Mathf.MoveTowards(p.with, aloft ? With(_mySpeed) : 0f, 2.5f * dt); p.pos += _myStep * p.with;
            var d = want - p.pos; var flat = new Vector3(d.x, 0, d.z); float dist = flat.magnitude;
            if (d.magnitude > 35f) { p.pos = want; return; }
            // (one that is well behind hurries: with me put somewhere else and standing there, a hedgehog came at its own pace, a quarter of a minute later)
            float top = Mathf.Max(sp.run, _mySpeed * 1.3f + 1.5f, dist > 3f ? Mathf.Min(17f, 2.5f + dist * 0.95f) : 0f), aim = Mathf.Min(top, dist * 4f), speed = p.go = Mathf.MoveTowards(p.go, aim, (aim > p.go ? Mathf.Max(5f, top * 2.5f) * (1f + 2f * Mathf.Clamp01((dist - 2f) / 6f)) : Mathf.Max(12f, top * 5f)) * dt);      // (it gathers speed and loses it; well behind, it is off at once, and with me as soon as it ever was)
            if (dist > 0.05f) { p.pos += flat / dist * Mathf.Min(dist, speed * dt); p.yaw = Mathf.SmoothDampAngle(p.yaw, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg, ref p.spin, 0.11f, 700f, dt); }
            // ---- I am swimming: it paddles after me at the top of the water (a bird flies low over it)
            if (me.Swimming && !FloorBelow(want + Vector3.up * 0.3f, 0.9f, me.transform, out _))
            {
                // (one that lives on the water swims as it always did)
                if (sp.swims && Together.World.Water.Over(p.pos + Vector3.up * 0.3f, out float top2, out _)) { p.pos.y = Mathf.Lerp(p.pos.y, top2, 1f - Mathf.Exp(-8f * dt)); p.state = Creature.Swim; p.still = 0; if (i == 0) How = "swim"; return; }
                float surface = me.HeadPoint.y + (sp.bird ? 0.5f : -0.1f - sp.body * 0.15f);
                p.pos.y = Mathf.Lerp(p.pos.y, surface, 1f - Mathf.Exp(-5f * dt));
                p.state = sp.bird ? Creature.Fly : Creature.Walk; p.still = 0;
                if (i == 0) How = sp.bird ? "fly" : "paddle";
                return;
            }
            bool wing = sp.bird && (aloft || dist > 4f || _mySpeed > sp.run * 1.5f);
            if (aloft || wing)
            {
                if (i == 0) How = "fly";
                float y = want.y + (sp.bird ? 0.35f : 0.05f) + (wing && !aloft ? 0.8f : 0f);
                p.pos.y = Mathf.Lerp(p.pos.y, y, 1f - Mathf.Exp(-5f * dt));
                if (p.with > 0.5f) p.yaw = Mathf.MoveTowardsAngle(p.yaw, Mathf.Atan2(_myVel.x, _myVel.z) * Mathf.Rad2Deg, 260f * dt);      // (facing where we are going, not the little way it has to its place)
                p.state = sp.bird ? Creature.Fly : Creature.Float; p.still = 0;
                return;
            }
            // the floor at about the height I walked at there (not the top of a table, a bike, a bed beside my way)
            if (FloorBelow(new Vector3(p.pos.x, want.y + 0.5f, p.pos.z), 4f, me.transform, out var hit))
                p.pos.y = Mathf.Abs(hit.point.y - p.pos.y) < 0.02f ? hit.point.y : Mathf.MoveTowards(p.pos.y, hit.point.y, Mathf.Max(3f, speed * 2f) * dt);
            else p.pos.y = Mathf.Lerp(p.pos.y, want.y, 1f - Mathf.Exp(-6f * dt));
            if (pogo && FloorBelow(new Vector3(p.pos.x, want.y + 0.5f, p.pos.z), 12f, me.transform, out var under)) p.pos.y = under.point.y + 0.55f * _myUp;      // (hop for hop, a little lower than me)
            if (i == 0) How = pogo && _myUp > 0.05f ? "hop" : "foot";
            float moving = dist > 0.05f ? speed : 0f;
            if (moving > 0.08f) { p.still = 0; p.state = moving > sp.walk * 1.7f ? Creature.Run : Creature.Walk; }
            else
            {
                p.still += dt;
                var to = owner - p.pos; to.y = 0;
                if (to.sqrMagnitude > 0.01f) p.yaw = Mathf.SmoothDampAngle(p.yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, ref p.spin, 0.25f, 220f, dt);
                p.state = p.still > 1.5f && !sp.bird && !sp.hog ? Creature.Sit : Creature.Idle;
            }
        }

        // ------------------------------------------------------------------ on a bike
        Ride _marksOf; readonly List<(Transform t, bool small)> _seats = new List<(Transform, bool)>(); readonly List<Transform> _bars = new List<Transform>();
        public int RideSeats => _seats.Count;
        bool RideSeat(Ride ride, Species sp, int n, out Vector3 at, out float yaw)
        {
            if (_marksOf != ride)
            {
                _marksOf = ride; _seats.Clear(); _bars.Clear();
                foreach (var t in ride.GetComponentsInChildren<Transform>(true))
                {
                    int cut = t.name.IndexOf("__at_", StringComparison.Ordinal); if (cut < 0) continue;
                    string m = t.name.Substring(cut + 5);
                    if (m.Contains("basket") || m.Contains("box") || m == "ride") _seats.Insert(0, (t, true));
                    else if (m.Contains("second") || m.Contains("behind") || m.Contains("pillion") || m.Contains("seat2") || m.Contains("rack")) _seats.Add((t, false));
                    else if (m.StartsWith("grip")) _bars.Add(t);
                }
                Debug.Log($"[Pets] on the {ride.kind?.name}: {_seats.Count} places to sit, {_bars.Count} to perch");
            }
            at = default; yaw = ride.transform.eulerAngles.y;
            // two small ones share a place, side by side
            bool small = sp.bird || sp.hog || sp.id == "chihuahua";
            int place = n / 2, half = n % 2;
            if (sp.bird && _bars.Count > 0 && n < _bars.Count + _seats.Count * 2) { if (n < _bars.Count) { at = _bars[n].position + Vector3.up * 0.02f; return true; } place = (n - _bars.Count) / 2; half = (n - _bars.Count) % 2; }
            if (place >= _seats.Count) return false;
            var s = _seats[place];
            at = s.t.position + ride.transform.right * ((half == 0 ? -1f : 1f) * (small ? 0.07f : 0.1f));
            return true;
        }

        void Stroke(Pet p)
        {
            var sp = Species.Get(p.species); if (p.body == null || sp == null) return;
            p.happy = Time.time + 2.5f; p.body.Hearts();
            var net = NetGame.Instance; if (net != null && net.InRoom) net.PetHearts(Mine.IndexOf(p));
            UI.Toasts.Say("heart", sp.dog ? $"{p.name} wriggles all over." : sp.bird ? $"{p.name} bows for your finger and fluffs up." : sp.hog ? $"{p.name} lays its spines flat and snuffles your hand." : $"{p.name} pushes its head into your hand.", "pet:" + p.seed);
        }

        // ------------------------------------------------------------------ other people's
        class Theirs { public readonly Moving.NetGlide glide = new Moving.NetGlide(0.12f); public Creature body; public Vector3 to, off, local, shown, shownV; public bool onShip; public Together.Ships.Ship shownOn; public float yaw, still = 1f; public string name; }
        class Owner { public readonly List<Theirs> pets = new List<Theirs>(); public string shoes = "", wings = "", gloves = ""; public float heard, speed; public Vector3 at; public bool has; }
        readonly Dictionary<byte, Owner> _others = new Dictionary<byte, Owner>();
        public int OthersCount(byte id) => _others.TryGetValue(id, out var o) ? o.pets.Count : 0;
        public Creature OthersBody(byte id, int i) => _others.TryGetValue(id, out var o) && i < o.pets.Count ? o.pets[i].body : null;
        public string OthersName(byte id, int i) => _others.TryGetValue(id, out var o) && i < o.pets.Count ? o.pets[i].name : null;
        void ClearOthers() { foreach (var o in _others.Values) foreach (var t in o.pets) if (t.body != null) Destroy(t.body.gameObject); _others.Clear(); }

        public void HeardRoster(byte from, List<(byte code, int seed, string name)> list, string shoes, string wings, string gloves = "")
        {
            if (!_others.TryGetValue(from, out var o)) _others[from] = o = new Owner();
            o.shoes = shoes; o.wings = wings; o.gloves = gloves ?? ""; o.heard = Time.time;
            bool same = o.pets.Count == list.Count; for (int i = 0; same && i < list.Count; i++) same = o.pets[i].body != null && o.pets[i].body.species.code == list[i].code && o.pets[i].body.seed == list[i].seed;
            if (!same)
            {
                foreach (var t in o.pets) if (t.body != null) Destroy(t.body.gameObject);
                o.pets.Clear();
                foreach (var (code, seed, name) in list)
                {
                    var sp = Species.ByCode(code); var body = sp != null ? Creature.Make(sp, seed) : null;
                    var t = new Theirs { body = body, name = name };
                    if (body != null) { body.gameObject.SetActive(false); body.petName = () => t.name; body.owner = () => NetGame.Instance?.Others.FirstOrDefault(x => x != null && x.id == from)?.playerName ?? "someone"; body.word = _ => "stroke " + t.name; body.use = _ => { body.Hearts(); UI.Toasts.Say("heart", $"{t.name} lets you stroke it, and looks around for its own person.", "pet:" + seed); }; }
                    o.pets.Add(t);
                }
            }
            for (int i = 0; i < list.Count; i++) { o.pets[i].name = list[i].name; if (o.pets[i].body != null) { o.pets[i].body.called = list[i].name; o.pets[i].body.Wear(shoes, wings, gloves); } }
        }
        public void HeardPet(byte from, int i, Vector3 at, float yaw, byte state)
        {
            if (!_others.TryGetValue(from, out var o) || i >= o.pets.Count || o.pets[i].body == null) return;
            var t = o.pets[i]; o.heard = Time.time; t.onShip = false;
            if (state == Creature.Gone) { if (t.body.gameObject.activeSelf) t.body.gameObject.SetActive(false); return; }      // (it waits in another world)
            if (!t.body.gameObject.activeSelf) { t.body.gameObject.SetActive(true); t.body.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0)); t.glide.Forget(); }
            t.glide.Hear(at, yaw, Time.time, 10f); t.to = at; t.off = at - (Person(from) is RemotePlayer who ? who.HeardAt : at); t.yaw = yaw; t.body.state = state; t.body.aloft = state == Creature.Fly || state == Creature.Float;
        }
        /// <summary>What else is known of somebody's pet: 1, it has been told to make all the noise it can.</summary>
        public void HeardPetFlags(byte from, int i, bool rowdy)
        {
            if (_others.TryGetValue(from, out var o) && i >= 0 && i < o.pets.Count && o.pets[i].body != null) o.pets[i].body.rowdy = rowdy;
        }
        public void HeardPetHearts(byte from, int i) { if (_others.TryGetValue(from, out var o) && i >= 0 && i < o.pets.Count && o.pets[i].body != null) o.pets[i].body.Hearts(); }
        public void Left(byte id) { if (!_others.TryGetValue(id, out var o)) return; foreach (var t in o.pets) if (t.body != null) Destroy(t.body.gameObject); _others.Remove(id); }

        static RemotePlayer Person(byte id) { var net = NetGame.Instance; if (net == null) return null; foreach (var x in net.Others) if (x != null && x.id == id) return x; return null; }
        void ShowOthers(float dt)
        {
            foreach (byte id in _others.Keys.ToList())
            {
                var o = _others[id];
                if (Time.time - o.heard > 12f) { Left(id); continue; }
                // (whoever they belong to is flying fast: they go with them as they are drawn here, or they would trail
                // behind by however long word of them takes)
                var who = Person(id); Vector3 step = Vector3.zero; float with = 0f;
                if (who != null)
                {
                    var here = who.transform.position; float real = Mathf.Max(Time.deltaTime, 1e-4f); if (o.has) step = here - o.at; o.at = here; o.has = true;
                    if (step.magnitude > 3f && step.magnitude > Mathf.Max(60f, o.speed * 3f) * real + 1f) step = Vector3.zero;
                    o.speed = Mathf.Lerp(o.speed, step.magnitude / real, 1f - Mathf.Exp(-6f * real)); with = who.soaring || who.winging || who.rideKey != null ? With(o.speed) : 0f;
                }
                foreach (var t in o.pets)
                {
                    if (t.body == null || !t.body.gameObject.activeSelf) continue;
                    if (ShowOnShip(who, t, dt)) continue;
                    var tr = t.body.transform;
                    var to = with > 0f && t.off.sqrMagnitude < 45f * 45f ? Vector3.Lerp(t.to, o.at + t.off, with) : t.to; var from = tr.position + step * with;
                    var p = (to - from).sqrMagnitude > 100f * (1f + 8f * with) ? to : Vector3.Lerp(from, to, 1f - Mathf.Exp(-Mathf.Lerp(10f, 3.5f, with) * dt));
                    float turned = Mathf.LerpAngle(tr.eulerAngles.y, t.yaw, 1f - Mathf.Exp(-10f * dt));
                    // (on foot, or about by itself: along the way it really went, a moment later)
                    if (with < 1f) { t.glide.Behind(Time.time, dt, out var gone, out float faced); t.still = with > 0f ? 0f : Mathf.Min(1f, t.still + dt / 0.4f); float s = t.still * (1f - with); if ((gone - tr.position).sqrMagnitude > 100f) { p = gone; turned = faced; } else { p = Vector3.Lerp(p, gone, s); turned = Mathf.LerpAngle(turned, faced, s); } }
                    tr.SetPositionAndRotation(p, Quaternion.Euler(0, turned, 0));
                }
            }
        }
    }
}
