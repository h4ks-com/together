using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.Player;
using Together.World;
using UnityEngine;

namespace Together.Animals
{
    /// <summary>
    /// The wild animals of the street and the island: pigeons, crows, ravens, hedgehogs, foxes, chihuahuas and village
    /// dogs. None of them ever hurts anybody: a stranger coming too near makes them move off (a hedgehog curls up).
    ///
    /// Who lives where is fixed: the map is cut into 48 m squares and each square's animals are always the same ones, so
    /// the fox by the canal is the same fox tomorrow. They are only there while somebody is near.
    ///
    /// Food they like, left on the ground outdoors, they come and eat once strangers have stepped back. Each feed makes
    /// that animal trust whoever left it a little more (how fast depends on the animal: a pigeon or a chihuahua in an
    /// afternoon, a fox, a raven or a hedgehog over days of visits). As it trusts you it lets you nearer, comes to meet
    /// you, eats from your hand, lets itself be stroked; at full trust it goes with you for good (Pets).
    ///
    /// The host's game (or yours alone) runs them and remembers who they trust (animals.json); everyone else is told
    /// where they are a few times a second.
    /// </summary>
    public partial class Wildlife : MonoBehaviour
    {
        public static Wildlife One { get; private set; }
        public static void Ensure()
        {
            if (One != null || !Application.isPlaying) return;
            var go = new GameObject("Wildlife"); DontDestroyOnLoad(go);
            One = go.AddComponent<Wildlife>(); go.AddComponent<Pets>(); go.AddComponent<Flocks>();
        }

        const float Cell = 48f, Near = 110f, Far = 160f;
        /// <summary>Tests: no waiting between feeds, no limit a day; more or fewer animals; none at all but the ones put there.</summary>
        public static bool TestQuick; public static float Density = 1f; public static bool OnlyPut;
        public const byte AskFeed = 1, AskStroke = 2;
        public const float HandTrust = 0.5f, StrokeTrust = 0.7f, GreetTrust = 0.3f;

        public class Wild
        {
            public string id, slot; public int handle; public Species sp; public int seed;
            public Vector3 home, pos, target, flyFrom, flyTo; public float yaw, flyT, flyFor;
            public byte state; public bool hasTarget, air, run;
            /// <summary>How fast it is going on its feet just now, and how fast it is turning (it gathers speed and eases off; it comes round in a curve).</summary>
            public float speed, spin;
            public float until, think, greeted = -999f, stuck;
            /// <summary>Something is in its way: the place beside it that it goes by first, for which goal, and how many it has tried.</summary>
            public Vector3? via; public Vector3 viaFor; public int viaTries;
            /// <summary>On the water (one that swims); what the others are shown it doing (Swim, Dabble or Doze for its own state when afloat).</summary>
            public bool afloat; public byte shown;
            /// <summary>A young one: whose it is, and its place in the line behind her. A mother: how many follow her.</summary>
            public int mother, line, brood;
            /// <summary>It is kept: the lot it belongs to, whose ground it stays on (Wildlife.Kept.cs).</summary>
            public Lot kept;
            /// <summary>Where it is really going, when its target is only a corner on the way.</summary>
            public Vector2? then;
            public float nextCall;
            public Creature body; public Placed food; public string foodBy; public Vector3? look;
        }
        readonly Dictionary<int, Wild> _wild = new Dictionary<int, Wild>();
        readonly HashSet<long> _cells = new HashSet<long>();
        public IEnumerable<Wild> All => _wild.Values;
        public int Count => _wild.Count;
        /// <summary>Where each of them is, for the ground under their feet (Ground.Everyone).</summary>
        public static IEnumerable<Vector3> Places() { if (One != null) foreach (var w in One._wild.Values) if (!w.air) yield return w.pos; }

        // ------------------------------------------------------------------ who is about
        public struct Person { public string name; public Vector3 at; public byte id; public bool me; }
        readonly List<Person> _people = new List<Person>();
        void People()
        {
            _people.Clear();
            var net = NetGame.Instance; var me = Media.Radio.LocalPlayer();
            if (net == null || me == null) return;
            _people.Add(new Person { name = net.playerName, at = me.transform.position, id = (byte)net.MyId, me = true });
            foreach (var o in net.Others) if (o != null) _people.Add(new Person { name = o.playerName, at = o.transform.position, id = o.id });
        }

        // ------------------------------------------------------------------ what they remember
        [Serializable] public class Bond { public string who; public float trust; public string day = ""; public float today; public long last; public int feeds; }
        [Serializable] public class Known { public string id; public string species; public List<Bond> bonds = new List<Bond>(); }
        [Serializable] public class Gone { public string slot; public int gen; public long until; }
        [Serializable] public class Saved { public List<Known> animals = new List<Known>(); public List<Gone> gone = new List<Gone>(); }
        static Saved _saved;
        static string FilePath => Path.Combine(Application.persistentDataPath, "animals.json");
        public static Saved Memory
        {
            get
            {
                if (_saved != null) return _saved;
                _saved = new Saved();
                try { if (HouseLayout.SaveEnabled && !Testing && File.Exists(FilePath)) _saved = JsonUtility.FromJson<Saved>(File.ReadAllText(FilePath)) ?? new Saved(); }
                catch (Exception e) { Debug.LogWarning("[Animals] couldn't read what the animals remember: " + e.Message); }
                return _saved;
            }
        }
        /// <summary>A test run: nothing of hers is read or written.</summary>
        public static readonly bool Testing = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-autotest") >= 0;
        static void Save()
        {
            if (!HouseLayout.SaveEnabled || Testing) return;
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(Memory, true)); }
            catch (Exception e) { Debug.LogWarning("[Animals] couldn't save what the animals remember: " + e.Message); }
        }
        static Bond BondOf(string id, string species, string who, bool make)
        {
            var k = Memory.animals.Find(x => x.id == id);
            if (k == null) { if (!make) return null; k = new Known { id = id, species = species }; Memory.animals.Add(k); }
            var b = k.bonds.Find(x => x.who == who);
            if (b == null && make) { b = new Bond { who = who }; k.bonds.Add(b); }
            return b;
        }
        /// <summary>The wild animals this person has fed, the best known first (for the phone's Pets app).</summary>
        public static List<(Species sp, float trust, int feeds)> KnownBy(string who)
        {
            var list = new List<(Species, float, int)>();
            if (who == null) return list;
            foreach (var k in Memory.animals) { var b = k.bonds.Find(x => x.who == who); var sp = Species.Get(k.species); if (b != null && sp != null && b.trust > 0f) list.Add((sp, b.trust, b.feeds)); }
            list.Sort((a, b) => b.Item2.CompareTo(a.Item2));
            return list;
        }
        public static float Trust(Wild w, string who) => w == null || who == null ? 0f : BondOf(w.id, w.sp.id, who, false)?.trust ?? 0f;
        /// <summary>How near this person may come before it moves off.</summary>
        static float ShyOf(Wild w, string who) => w.kept != null ? Trust(w, who) >= GreetTrust ? 0f : Mathf.Min(w.sp.shy, 1.4f) : Together.Wear.Wearables.Beastfriend(who) ? 0f : w.sp.shy * Mathf.Clamp01(1f - Trust(w, who) / 0.7f);

        // ------------------------------------------------------------------ the squares of the map
        static long Key(int cx, int cy) => ((long)cx << 32) ^ (uint)cy;
        static int Hash(string s) { unchecked { uint h = 2166136261; foreach (char c in s) { h ^= c; h *= 16777619; } return (int)h; } }

        void Cells()
        {
            if (OnlyPut) return; Stock();
            var want = _want; want.Clear();
            foreach (var p in _people)
            {
                int cx = Mathf.FloorToInt(p.at.x / Cell), cy = Mathf.FloorToInt(p.at.z / Cell);
                for (int dx = -3; dx <= 3; dx++) for (int dy = -3; dy <= 3; dy++)
                {
                    // (how far off its ground is, however high somebody is above it: from the clouds nobody sees a rabbit. Once this went by the map
                    // alone, and under everybody who flew by up there whole herds were made and taken away again every second)
                    float x = (cx + dx + 0.5f) * Cell, z = (cy + dy + 0.5f) * Cell, u = x - p.at.x, w = z - p.at.z; if (u * u + w * w >= Near * Near) continue;
                    float ground = Ground.Height(PlanDoc.Plan(new Vector3(x, 0, z))), up = p.at.y - (float.IsNaN(ground) ? 0 : ground); if (u * u + w * w + up * up < Near * Near) want.Add(Key(cx + dx, cy + dy));
                }
            }
            foreach (long k in want)
            {
                if (_cells.Contains(k)) continue; int kx = (int)(k >> 32), ky = (int)(uint)(k & 0xffffffff);
                // (out on the big land: once the ground there stands at its full shape, or they would be put on its rough one)
                bool firm = true; for (int c = 0; c < 4; c++) { var corner = new Vector3((kx + (c & 1)) * Cell, 0, (ky + (c >> 1)) * Cell); if (!Ground.Firm(corner)) { firm = false; Ground.Need(corner, 1f); } }
                if (firm) { _cells.Add(k); _arriving.Enqueue(Populate(kx, ky)); }
            }
            // far from everybody: gone until somebody comes back
            foreach (var w in _wild.Values.ToList())
            {
                if (w.kept != null) continue;      // (they come and go with their lot: Stock)
                long home = Key(Mathf.FloorToInt(w.home.x / Cell), Mathf.FloorToInt(w.home.z / Cell)); bool near = want.Contains(home); if (!near) foreach (var p in _people) if ((p.at - w.pos).sqrMagnitude < Far * Far) { near = true; break; }
                if (!near) { Remove(w); _cells.Remove(home); continue; }
                // out at the wrong time of day: gone as soon as nobody is near enough to see it go
                if (w.sp.night && !Dark || w.sp.day && Dark)
                {
                    bool seen = false; foreach (var p in _people) if ((p.at - w.pos).sqrMagnitude < 30f * 30f) { seen = true; break; }
                    if (!seen) Remove(w);
                }
            }
        }

        // ------------------------------------------------------------------ they come a few at a time
        // One takes a millisecond or two to make, and a new square of the map can have twenty: they come one after another, as many in a frame as
        // there is time for. Each of these goes on with its square, or its lot of kept ones, whenever it is asked; false: it waits for a model to
        // come from the disk.
        readonly HashSet<long> _want = new HashSet<long>(); readonly Queue<IEnumerator<bool>> _arriving = new Queue<IEnumerator<bool>>(); int _madeAt = -1; long _madeFor;
        /// <summary>A millisecond and a half of a frame (behind the loading screen, forty).</summary>
        static long Share => System.Diagnostics.Stopwatch.Frequency * (UI.LoadingScreen.Up ? 80 : 3) / 2000;
        void Arrive()
        {
            long from = System.Diagnostics.Stopwatch.GetTimestamp(), share = Share;
            while (_arriving.Count > 0) { var w = _arriving.Peek(); if (!w.MoveNext()) { _arriving.Dequeue(); continue; } if (!w.Current || System.Diagnostics.Stopwatch.GetTimestamp() - from > share) break; }
        }
        /// <summary>How many squares and lots are still coming (for tests).</summary>
        public int Arriving => _arriving.Count;

        /// <summary>It is dark (the night and eerie moods): the night animals are out and the day birds are not.</summary>
        public static bool Dark { get { string m = NetGame.Instance != null ? NetGame.Instance.MoodNow : null; return m == "night" || m == "eerie"; } }
        bool _wasDark;

        /// <summary>What a square of the map has for animals to live on: points on fresh water (ponds, canals), on the
        /// sea just off the shore, on the ground beside fresh water, beside a pond, on the beach, in gardens, in the
        /// town's streets, out in the wild country. Looked at once for each square, the same every time.</summary>
        class Land { public List<Vector3> fresh = new List<Vector3>(), sea = new List<Vector3>(), bank = new List<Vector3>(), pond = new List<Vector3>(), beach = new List<Vector3>(), garden = new List<Vector3>(), town = new List<Vector3>(), woods = new List<Vector3>(); public bool hasPond; }

        /// <summary>The water at this spot of the map whatever the height: its surface, its bed, and whether it is fresh (a pond, a canal) or the sea. A swimming pool is not for them.</summary>
        static bool WaterHere(Vector3 p, out float surface, out float bed, out bool fresh, out bool pond)
        {
            surface = float.MinValue; bed = 0; fresh = pond = false; Water.IBody best = null;
            foreach (var b in Water.Bodies) if (b.At(p, out float s, out float d) && s > surface) { surface = s; bed = d; best = b; }
            if (best == null) return false;
            if (best is Pool pl) { if (pl.spec == null || !pl.spec.pond) return false; fresh = pond = true; return true; }
            fresh = !(best is Together.Town.Town town) || town.Calm(PlanDoc.Plan(p)) <= 0.5f;
            return true;
        }

        IEnumerable<bool> Survey(Land l, int cx, int cy)
        {
            var rnd = new System.Random(Hash("land:" + cx + ":" + cy));
            void Look(Vector3 p, bool byPond)
            {
                var map = PlanDoc.Plan(p);
                if (WaterHere(p, out float surface, out float bed, out bool fresh, out bool pond))
                {
                    if (surface - bed < 0.2f) return;
                    var at = new Vector3(p.x, surface, p.z);
                    // (not under a bridge or a boat)
                    if (Physics.Raycast(at + Vector3.up * 30f, Vector3.down, out var over, 30.2f, ~0, QueryTriggerInteraction.Ignore) && over.point.y > surface + 0.3f) return;
                    if (fresh) { l.fresh.Add(at); l.hasPond |= pond; }
                    else if (Lie.Shore(map) > -45f) l.sea.Add(at);
                    return;
                }
                if (!Spot(p, out var g)) return;
                if (byPond) { l.pond.Add(g); l.bank.Add(g); return; }
                float shore = Lie.Shore(map), country = Lie.Country(map);
                if (Lie.Beach(map) ? shore < 45f : shore < 7f) l.beach.Add(g);
                else if (Lie.Wild(map)) { l.woods.Add(g); l.garden.Add(g); }      // (which kinds keep to which country: Species.AtHome)
                else if (country > 0.72f) l.woods.Add(g);
                else if (country > 0.15f || Together.Town.TownPlan.Ours(map, -25f)) l.garden.Add(g);
                else l.town.Add(g);
            }
            for (int i = 0; i < 7; i++)
            {
                for (int j = 0; j < 7; j++) Look(new Vector3((cx + (i + (float)rnd.NextDouble()) / 7f) * Cell, 0, (cy + (j + (float)rnd.NextDouble()) / 7f) * Cell), false); yield return true;
            }
            // (a pond is small beside a square of the map: looked at by itself, and the ground round it)
            foreach (var pool in Pool.All)
            {
                if (pool == null || pool.spec == null || !pool.spec.pond) continue;
                var c = pool.transform.position;
                if (Mathf.FloorToInt(c.x / Cell) != cx || Mathf.FloorToInt(c.z / Cell) != cy) continue;
                for (int k = 0; k < 40; k++)
                {
                    float a = (float)rnd.NextDouble() * Mathf.PI * 2f, r = 0.3f + (float)rnd.NextDouble() * 9f;
                    Look(c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r, true);
                }
                yield return true;
            }
            // the ground within a few metres of fresh water is its bank
            foreach (var g in l.garden.Concat(l.town).Concat(l.woods).ToList())
                foreach (var f in l.fresh) if ((f.x - g.x) * (f.x - g.x) + (f.z - g.z) * (f.z - g.z) < 36f) { l.bank.Add(g); break; }
        }

        /// <summary>Somewhere one of this kind can be: open ground, or water for one that swims.</summary>
        static bool Landing(Species sp, Vector3 guess, out Vector3 at)
        {
            if (sp.swims && WaterHere(guess, out float surface, out float bed, out _, out _) && surface - bed > 0.12f) { at = new Vector3(guess.x, surface, guess.z); return true; }
            return Spot(guess, out at);
        }
        static bool Afloat(Vector3 p, out float surface) { if (Water.Over(p + Vector3.up * 0.3f, out surface, out float bed) && surface - bed > 0.04f) return true; surface = 0; return false; }

        IEnumerator<bool> Populate(int cx, int cy)
        {
            long key = Key(cx, cy); if (!_want.Contains(key)) { _cells.Remove(key); yield break; }      // (somebody came by fast, and is gone again)
            var rnd = new System.Random(Hash(cx + ":" + cy) ^ 7919);
            long now = DateTime.UtcNow.Ticks; Land land = null; bool dark = Dark; int was = _wild.Count;
            foreach (var sp in Species.All)
            {
                if (sp.little || sp.home == "kept") continue;      // (the young come with their mother; what people keep is Wildlife.Kept.cs)
                // (the seven kinds that live anywhere share one run of numbers, as they always did, so each is where it was;
                // every other kind has its own, so one kind staying away by night doesn't move the rest about)
                bool own = sp.home != "ground"; var shared = rnd;
                if (own) rnd = new System.Random(Hash(cx + ":" + cy + ":" + sp.id) ^ 7919);
                bool some = rnd.NextDouble() < sp.chance * Density; int n = 1 + rnd.Next(sp.most);
                var centre = new Vector3((cx + 0.15f + 0.7f * (float)rnd.NextDouble()) * Cell, 0, (cy + 0.15f + 0.7f * (float)rnd.NextDouble()) * Cell);
                List<Vector3> places = null; double pick = 0;
                if (sp.home != "ground")
                {
                    // where its kind lives in this square, if anywhere; all of a group near the same spot
                    pick = rnd.NextDouble(); double sea = rnd.NextDouble(), thin = rnd.NextDouble();
                    if (land == null) { land = new Land(); foreach (bool b in Survey(land, cx, cy)) yield return b; }
                    places = sp.home == "water" ? land.fresh : sp.home == "bank" ? (sp.frog || sp.shell ? land.pond : land.bank) : sp.home == "shore" ? (sp.seal && sea < 0.35 && land.sea.Count > 0 ? land.sea : land.beach)
                           : sp.home == "garden" ? land.garden : sp.home == "town" ? land.town : land.woods;
                    if (places.Count == 0) some = false;
                    // (a canal runs through many squares: not ducks in every one; the beach and the woods are wide: not every square of them either)
                    if ((sp.home == "water" || sp.home == "bank") && !land.hasPond && thin > 0.4) some = false;
                    if (some) centre = places[(int)(pick * places.Count) % places.Count];
                }
                if (some && !sp.AtHome(Lie.Kind(PlanDoc.Plan(centre)))) some = false;
                for (int i = 0; i < sp.most; i++)
                {
                    var off = new Vector3((float)rnd.NextDouble() - 0.5f, 0, (float)rnd.NextDouble() - 0.5f) * 5f;
                    int facing = own ? rnd.Next(360) : -1;
                    if (!some || i >= n) continue;
                    if (sp.night && !dark || sp.day && dark) continue; if (dark != Dark || !_cells.Contains(key)) yield break;      // (night has fallen meanwhile, or day has come: the square is looked at anew)
                    string slot = $"{sp.id}:{cx}:{cy}:{i}";
                    var g = Memory.gone.Find(x => x.slot == slot);
                    if (g != null && g.until > now) continue;      // it went home with somebody: another one turns up there in time
                    Vector3 at;
                    if (places != null) { if (!Landing(sp, centre + off * 0.6f, out at) && !Landing(sp, centre, out at)) continue; }
                    else if (!Spot(centre + off, out at)) continue;
                    bool crowded = false; foreach (var p in _people) if ((p.at - at).sqrMagnitude < Mathf.Pow(Mathf.Max(8f, sp.shy + 4f), 2)) crowded = true;
                    if (crowded) continue;
                    string id = slot + ":" + (g != null ? g.gen : 0); float yaw = own ? facing : rnd.Next(360); while (!StreetBuilder.Here(Model(sp, id))) yield return false;
                    var one = Add(sp, id, slot, at, yaw); yield return true; if (i == 0 && one != null) foreach (bool b in Brood(one)) yield return b;
                }
                rnd = shared;
            }
            if (Testing && land != null) Debug.Log($"[Animals] square {cx},{cy} at {Time.time:0} s: {land.fresh.Count} spots on fresh water, {land.sea.Count} sea, {land.bank.Count} bank, {land.pond.Count} by a pond, {land.beach.Count} beach, {land.garden.Count} garden, {land.town.Count} town, {land.woods.Count} woods; {_wild.Count - was} animals came");
        }

        /// <summary>Open ground under the sky here, not water and not inside anything: where an animal can stand.</summary>
        public static bool Spot(Vector3 guess, out Vector3 at)
        {
            at = guess;
            float gy = Ground.Height(PlanDoc.Plan(guess));
            if (float.IsNaN(gy)) return false;
            if (!Physics.Raycast(new Vector3(guess.x, gy + 60f, guess.z), Vector3.down, out var hit, 64f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (hit.point.y > gy + 0.45f || hit.point.y < gy - 0.4f || hit.normal.y < 0.8f) return false;      // a roof, a tree, a car; a hole; a bank
            if (hit.point.y < Together.Town.TownPlan.Sea + 0.3f) return false;      // (the shore: the sea rises and falls over it)
            if (Water.Over(hit.point + Vector3.up * 0.3f, out float surface, out _) && surface > hit.point.y - 0.3f) return false;
            if (!Ride.Outside(hit.point) || Together.World.RailSafe.On(hit.point)) return false;      // (indoors; on the railway)
            at = hit.point;
            return true;
        }

        /// <summary>Which model one of this name has.</summary>
        static string Model(Species sp, string id) => sp.ModelFor(Hash(id) & 0x7fffffff);
        Wild Add(Species sp, string id, string slot, Vector3 at, float yaw)
        {
            var w = new Wild { sp = sp, id = id, slot = slot, handle = Hash(id), seed = Hash(id) & 0x7fffffff, home = at, pos = at, yaw = yaw, think = Time.time + UnityEngine.Random.value };
            if (_wild.ContainsKey(w.handle)) return _wild[w.handle];
            w.body = Creature.Make(sp, w.seed);
            if (w.body == null) return null;
            w.body.called = id;
            w.body.word = me => WordFor(w, me); w.body.use = me => UseOn(w.handle, me);
            if (sp.swims && Afloat(at, out float surface)) { w.afloat = true; w.pos.y = w.home.y = surface; at = w.pos; }
            w.body.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            w.nextCall = Time.time + 3f + UnityEngine.Random.value * sp.callEvery;
            _wild[w.handle] = w;
            return w;
        }
        /// <summary>The first of a group, if it is a mother (the hen, the doe; two swans in three), has her young behind her: they come one after another.</summary>
        IEnumerable<bool> Brood(Wild w, bool now = false)
        {
            var sp = w.sp; var young = sp.young != null ? Species.Get(sp.young) : null; if (young == null || w.brood > 0 || w.body == null || w.body.model != sp.mother || sp.models == null && w.seed % 3 == 0) yield break;
            int many = sp.brood <= 1 ? 1 : 2 + (w.seed / 7) % (sp.brood - 1);
            for (int k = 0; k < many; k++)
            {
                string id = w.id + ":y" + k; if (!now) while (!StreetBuilder.Here(Model(young, id))) yield return false; if (!_wild.ContainsKey(w.handle)) yield break;
                var y = Add(young, id, w.slot + ":y" + k, w.pos + Quaternion.Euler(0, w.yaw, 0) * Vector3.back * (0.35f + 0.3f * k), w.yaw); if (y == null) continue; y.mother = w.handle; y.line = k; w.brood++; yield return true;
            }
        }
        /// <summary>The young following this one, in their order (for tests).</summary>
        public List<Wild> BroodOf(Wild m) => _wild.Values.Where(o => o.mother == m.handle && m.handle != 0).OrderBy(o => o.line).ToList();
        void Remove(Wild w) { if (w.body != null) Destroy(w.body.gameObject); _wild.Remove(w.handle); }
        /// <summary>Tests: nobody about (and nobody remembered).</summary>
        public void Clear() { Nobody(); _left.Clear(); }
        /// <summary>None of them is here, and whoever was on its way does not come.</summary>
        void Nobody()
        {
            foreach (var w in _wild.Values.ToList()) Remove(w); _cells.Clear(); _want.Clear(); _arriving.Clear(); if (_lots != null) foreach (var o in _lots) { o.up = o.coming = false; o.next = 0; }
        }

        /// <summary>Tests: one of these, here.</summary>
        public Wild Put(Species sp, Vector3 at, string id = null, bool mother = true) { var w = Add(sp, id ?? sp.id + ":test:" + _wild.Count, sp.id + ":test", at, 0); if (mother && w != null) foreach (bool _ in Brood(w, true)) { } return w; }
        public Wild Find(int handle) => _wild.TryGetValue(handle, out var w) ? w : null;
        /// <summary>Tests: it has eaten this, given by this person.</summary>
        public void TestFeed(Wild w, string who, string food) { People(); Fed(w, who, Food.Get(food), false); }

        // ------------------------------------------------------------------ food left out
        class Left { public Placed p; public Vector3 at; public float since; public string by; }
        readonly Dictionary<string, Left> _left = new Dictionary<string, Left>();
        void FoodScan()
        {
            var net = NetGame.Instance; var hands = Hands.Instance;
            var seen = new HashSet<string>();
            foreach (var p in Placed.All.Values)
            {
                if (p == null || p.catalogueId == null || !p.catalogueId.StartsWith("food_") || !p.gameObject.activeInHierarchy) continue;
                if (Food.Get(p.catalogueId) == null) continue;
                if (Together.Games.Fishing.IsFresh(p)) continue;      // (a catch lying where it was landed isn't left out for them)
                var at = p.transform.position;
                bool near = false; foreach (var w in _wild.Values) if ((w.pos - at).sqrMagnitude < 18f * 18f) { near = true; break; }
                if (!near || !Ride.Outside(at)) continue;
                if ((net != null && net.HeldByOther(p.key)) || (hands != null && (hands.Held == p || hands.Carried == p))) { _left.Remove(p.key); continue; }
                seen.Add(p.key);
                if (!_left.TryGetValue(p.key, out var l) || (l.at - at).sqrMagnitude > 0.01f)
                {
                    // just put down (or moved): by whoever is nearest it now
                    string by = null; float best = 8f * 8f;
                    foreach (var q in _people) { float d = (q.at - at).sqrMagnitude; if (d < best) { best = d; by = q.name; } }
                    _left[p.key] = new Left { p = p, at = at, since = Time.time, by = by };
                }
            }
            foreach (string k in _left.Keys.ToList()) if (!seen.Contains(k)) _left.Remove(k);
        }

        // ------------------------------------------------------------------ every frame
        float _nextCells, _nextFood, _nextSend;
        void Update() { using (Hitches.Took("wild animals")) Every(); }
        void Every()
        {
            var net = NetGame.Instance; var me = Media.Radio.LocalPlayer();
            if (net == null || me == null) { Nobody(); ClearSeen(); return; }
            if (!Kitchen.Decides) { if (_wild.Count > 0 || _cells.Count > 0) Nobody(); Shown(); return; }
            ClearSeen();
            People();
            bool dark = Dark;
            if (dark != _wasDark) { _wasDark = dark; _cells.Clear(); }      // (night has fallen, or day has come: who is about changes)
            if (Time.time > _nextCells) { _nextCells = Time.time + 1f; Cells(); }
            Arrive();
            if (Time.time > _nextFood) { _nextFood = Time.time + 0.7f; FoodScan(); }
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            foreach (var w in _wild.Values.ToList())
            {
                if (Time.time > w.think) { w.think = Time.time + 0.25f; if (w.sp.little) { if (w.kept != null) Young(w); else Follow(w); } else Think(w); }
                Move(w, dt);
                // (on the water, what it is doing shows as swimming, tipping up to feed, or dozing)
                w.shown = !w.afloat || w.air ? w.state : w.state == Creature.Eat && w.sp.bird ? Creature.Dabble : w.state == Creature.Sleep ? Creature.Doze : Creature.Swim;
                if (w.body != null)
                {
                    w.body.transform.SetPositionAndRotation(w.pos, Quaternion.Euler(0, w.yaw, 0));
                    w.body.state = w.shown; w.body.lookAt = w.look;
                }
            }
            if (net.InRoom && Time.time > _nextSend) { _nextSend = Time.time + 0.18f; net.SendWild(_wild.Values); }
        }

        void Think(Wild w)
        {
            var sp = w.sp;
            // ---- somebody it doesn't know, too near
            Person? scare = null; float worst = 0; Person? friend = null; float friendAt = 14f;
            foreach (var p in _people)
            {
                float d = Vector3.Distance(p.at, w.pos), shy = ShyOf(w, p.name);
                if (d < shy && shy - d > worst) { worst = shy - d; scare = p; }
                if ((Trust(w, p.name) >= GreetTrust || Together.Wear.Wearables.Beastfriend(p.name)) && d < friendAt) { friendAt = d; friend = p; }
            }
            if (scare.HasValue)
            {
                var away = w.pos - scare.Value.at; away.y = 0; away = away.sqrMagnitude > 0.001f ? away.normalized : UnityEngine.Random.insideUnitSphere;
                w.food = null; w.look = scare.Value.at + Vector3.up * 0.4f;
                if (sp.hog || sp.shell && !w.afloat) { w.state = Creature.Curl; w.hasTarget = false; w.until = Time.time + 2.5f; return; }
                if (w.air) return;
                // on the water it paddles off; a mother with young never flies and leaves them
                bool paddled = false;
                if (w.afloat)
                    foreach (float turn in new[] { 0f, 40f, -40f, 80f, -80f })
                    {
                        var to = w.pos + Quaternion.Euler(0, turn, 0) * away * (sp.shy * 0.6f + 2.5f);
                        if (!Afloat(to, out float s2)) continue;
                        if (!w.run || !w.hasTarget) { w.target = new Vector3(to.x, s2, to.z); w.hasTarget = true; w.run = true; w.state = Creature.Run; }
                        paddled = true; break;
                    }
                if (paddled) return;
                if (sp.bird && w.brood == 0 && sp.fly > 0 && w.kept == null) { FlyOff(w, away, 14f + UnityEngine.Random.value * 9f); return; }
                if (!w.run || !w.hasTarget)
                    foreach (float turn in new[] { 0f, 35f, -35f, 70f, -70f })
                    {
                        var to = w.kept != null ? Keep(w, w.pos + Quaternion.Euler(0, turn, 0) * away * 2.6f) : w.pos + Quaternion.Euler(0, turn, 0) * away * (sp.shy + 5f); if (w.kept != null && (to - w.pos).sqrMagnitude < 0.5f) continue;
                        if (!Landing(sp, to, out var at)) continue;
                        if (w.kept != null) { Go(w, Flat2(at), sp.bird); break; }
                        w.target = at; w.hasTarget = true; w.run = true; w.state = Creature.Run; break;
                    }
                return;
            }
            if (w.air) return;
            if (w.state == Creature.Curl && Time.time < w.until) return;
            if (w.run && w.hasTarget) return;      // still getting clear
            w.run = false;

            // ---- food it likes, left out
            if (w.food == null || !_left.ContainsKey(w.food.key))
            {
                w.food = null; float best = 16f * 16f;
                foreach (var l in _left.Values)
                {
                    if (l.p == null || Time.time - l.since < 1.2f || !sp.Likes(Food.Get(l.p.catalogueId)) || w.kept != null && (Flat2(l.at) - w.kept.Nearest(Flat2(l.at))).magnitude > 0.25f + w.body.Round) continue;
                    float d = (l.at - w.pos).sqrMagnitude;
                    if (d < best && !_wild.Values.Any(o => o != w && o.food == l.p)) { best = d; w.food = l.p; w.foodBy = l.by; }
                }
            }
            if (w.food != null)
            {
                var at = w.food.transform.position; w.look = at;
                // it won't come while somebody it doesn't trust stands over the food
                bool watched = false; foreach (var p in _people) if (Vector3.Distance(p.at, at) < ShyOf(w, p.name) * 0.75f) watched = true;
                float d = new Vector2(at.x - w.pos.x, at.z - w.pos.z).magnitude;
                if (watched) { if (w.state == Creature.Eat) w.state = Creature.Idle; w.hasTarget = false; return; }
                if (d > 0.35f + w.body.Round)
                {
                    if (w.state == Creature.Eat) w.state = Creature.Idle;
                    if (sp.bird && w.brood == 0 && d > 6f && sp.fly > 0 && w.kept == null) { FlyTo(w, at + (w.pos - at).normalized * 0.4f); return; }
                    if (w.kept != null) { Go(w, w.kept.Nearest(Flat2(at))); return; }
                    w.target = at; w.hasTarget = true; w.state = Creature.Walk; return;
                }
                w.hasTarget = false;
                if (w.state != Creature.Eat) { w.state = Creature.Eat; w.until = Time.time + 3f; return; }
                if (Time.time < w.until) return;
                var ing = Food.Get(w.food.catalogueId); string by = w.foodBy;
                Kitchen.Remove(w.food); _left.Remove(w.food.key); w.food = null; w.state = Creature.Idle;
                if (by != null) Fed(w, by, ing, false);
                return;
            }

            // ---- somebody it knows: go and say hello
            if (friend.HasValue)
            {
                var p = friend.Value; w.look = p.at + Vector3.up * 0.4f;
                float keep = Mathf.Max(ShyOf(w, p.name) + 0.6f, 0.9f + w.body.Round);
                var to = Keep(w, p.at + (w.pos - p.at).normalized * keep);
                // (it comes right up, to within arm's reach: one that stopped a step short could not be fed from the hand)
                if (friendAt > keep + 0.3f && (w.kept == null || (to - w.pos).sqrMagnitude > 0.3f) && (w.home - p.at).sqrMagnitude < 40f * 40f) { if (w.kept != null) { Go(w, Flat2(to)); return; } w.target = to; w.hasTarget = true; w.state = Creature.Walk; return; }
                if (Time.time - w.greeted > 45f) { w.greeted = Time.time; w.state = Creature.Happy; w.until = Time.time + 2.5f; w.hasTarget = false; if (Trust(w, p.name) >= StrokeTrust) Hearts(w); return; }
                if (w.state == Creature.Happy && Time.time < w.until) return;
                if (!w.hasTarget) w.state = sp.bird || sp.hog ? Creature.Idle : Creature.Sit;
                return;
            }

            if (w.kept != null) { Bide(w); return; }
            // ---- nothing in particular: wander about home
            w.look = null;
            if (w.hasTarget) return;
            if (Time.time < w.until) return;
            float roll = UnityEngine.Random.value;
            // (after dark the day's birds sleep where they are: one stirs now and then, none flies about unless somebody comes too near)
            if (Dark && sp.bird && !sp.night)
            {
                if (roll < 0.94f) { w.state = Creature.Sleep; w.until = Time.time + 8f + UnityEngine.Random.value * 14f; }
                else { w.state = Creature.Idle; w.until = Time.time + 1.5f + UnityEngine.Random.value * 2f; }
                return;
            }
            if (roll < 0.3f) { w.state = sp.bird || roll < 0.12f ? Creature.Eat : Creature.Idle; w.until = Time.time + 1.5f + UnityEngine.Random.value * 3f; return; }      // peck about, sniff
            if (roll < 0.36f && !sp.bird && !sp.hog) { w.state = Creature.Sit; w.until = Time.time + 4f + UnityEngine.Random.value * 6f; return; }
            // (a turtle basks, a seal lies about)
            if ((sp.shell || sp.seal) && roll < 0.7f) { w.state = w.afloat ? Creature.Idle : roll < 0.5f ? Creature.Sleep : Creature.Idle; w.until = Time.time + 5f + UnityEngine.Random.value * 9f; return; }
            if (sp.wader && roll < 0.75f) { w.state = Creature.Idle; w.until = Time.time + 4f + UnityEngine.Random.value * 9f; return; }      // (a heron stands)
            float far = sp.home == "water" || sp.home == "bank" ? 7f : sp.bird ? 6f : sp.hog || sp.frog || sp.shell || sp.crab ? 4f : 14f;
            var go = w.home + new Vector3(UnityEngine.Random.value - 0.5f, 0, UnityEngine.Random.value - 0.5f) * 2f * far;
            if (!Landing(sp, go, out var there)) { w.until = Time.time + 1f; w.state = Creature.Idle; return; }
            // (one that lives on the water comes out on the bank only now and then; one that lives beside it goes in as seldom)
            bool wet = sp.swims && Afloat(there, out _);
            // (and once out of where it lives it soon goes back: a pond's duck is on the pond most of the time, not walking round it)
            bool outOfPlace = w.afloat != (sp.home == "water");
            if (sp.swims && wet != (sp.home == "water") && UnityEngine.Random.value < (outOfPlace ? 0.92f : 0.85f)) { w.until = Time.time + 0.5f; return; }
            if (sp.bird && w.brood == 0 && roll > 0.88f) { FlyTo(w, there); return; }
            w.target = there; w.hasTarget = true; w.state = Creature.Walk; w.until = Time.time + 2f + UnityEngine.Random.value * 5f;
        }

        /// <summary>A young one keeps its place in the line behind its mother, on land and on the water, and does as she does.</summary>
        void Follow(Wild w)
        {
            var m = Find(w.mother); if (m == null) { Remove(w); return; }
            Wild lead = m;
            if (w.line > 0) foreach (var o in _wild.Values) if (o.mother == w.mother && o.line == w.line - 1) { lead = o; break; }
            float gap = (w.sp.body + lead.sp.body) * 0.5f + 0.1f;
            var to = lead.pos + Quaternion.Euler(0, lead.yaw, 0) * Vector3.back * gap;
            float d = new Vector2(to.x - w.pos.x, to.z - w.pos.z).magnitude;
            w.look = null;
            if (d > 16f) { w.pos = to; w.afloat = w.sp.swims && Afloat(to, out float s) && (w.pos.y = s) == s; w.hasTarget = false; return; }      // (left far behind: it is back with her)
            if (d > 0.14f) { w.target = to; w.hasTarget = true; w.run = d > 0.8f || m.run; w.state = w.run ? Creature.Run : Creature.Walk; return; }
            w.hasTarget = false; w.run = false;
            w.state = m.state == Creature.Eat && (w.line & 1) == 0 ? Creature.Eat : m.state == Creature.Sleep ? Creature.Sleep : Creature.Idle;
        }

        void FlyOff(Wild w, Vector3 away, float far)
        {
            foreach (float turn in new[] { 0f, 40f, -40f, 90f, -90f, 150f })
            {
                if (!Landing(w.sp, w.pos + Quaternion.Euler(0, turn, 0) * away * far, out var at)) continue;
                FlyTo(w, at); return;
            }
            w.until = Time.time + 1f;      // (nowhere to go: it stays, and looks again in a moment)
        }
        void FlyTo(Wild w, Vector3 to)
        {
            w.air = true; w.afloat = false; w.hasTarget = false; w.run = false; w.state = Creature.Fly;
            w.flyFrom = w.pos; w.flyTo = to; w.flyT = 0; w.flyFor = Mathf.Max(0.6f, Vector3.Distance(w.pos, to) / w.sp.fly + 0.5f);
        }

        /// <summary>It has changed its mind on its way: a step or so more, slowing, and it stands. (Only where it could walk.)</summary>
        void Coast(Wild w, float dt)
        {
            if (w.speed <= 0.02f && Mathf.Abs(w.spin) < 1f) { w.speed = 0; w.spin = 0; return; } float size = w.body != null ? w.body.size : 1f;
            w.spin = Mathf.MoveTowards(w.spin, 0, 900f * dt); w.yaw += w.spin * dt; w.speed = Mathf.MoveTowards(w.speed, 0, Mathf.Max(1.5f, (w.run ? w.sp.run : w.sp.walk) * size * 5f) * dt);
            var want = w.pos + Quaternion.Euler(0, w.yaw, 0) * Vector3.forward * (w.speed * dt); if (w.kept != null && !w.kept.Has(Flat2(want)) || Together.World.RailSafe.Waits(w.pos, want, w.sp.run * size)) { w.speed = 0; return; }
            if (w.afloat) { if (Afloat(want, out float top)) w.pos = new Vector3(want.x, top, want.z); else w.speed = 0; }
            else if (Walk(w.pos, want, w.body != null ? w.body.Round : 0.1f, out var floor, w.sp.wader ? 0.3f : w.sp.swims ? 0.06f : 0f, w.sp.run * size)) w.pos = floor; else w.speed = 0;
        }

        void Move(Wild w, float dt)
        {
            // (never on the railway: only over it at a crossing, while no train is due)
            if (!w.air && Together.World.RailSafe.Off(ref w.pos, dt, out float offYaw)) { w.yaw = offYaw; w.via = null; w.hasTarget = false; w.run = false; w.speed = 0; w.state = Creature.Run; w.until = Time.time + 1f; return; }
            if (w.air)
            {
                w.flyT += dt / w.flyFor; float k = Mathf.Clamp01(w.flyT), e = k * k * (3f - 2f * k);
                var flat = Vector3.Lerp(w.flyFrom, w.flyTo, e);
                // (up in a curve and down in one: neither the first beat nor the landing is a corner)
                float high = Mathf.Min(6f, 1.2f + Vector3.Distance(w.flyFrom, w.flyTo) * 0.22f) * Mathf.SmoothStep(0.25f, 1f, k / 0.2f) * Mathf.SmoothStep(0.1f, 1f, (1f - k) / 0.28f);
                var next = flat + Vector3.up * Mathf.Sin(k * Mathf.PI) * high; next.y += Together.World.RailSafe.Lift(next) * Mathf.Clamp01(Mathf.Sin(k * Mathf.PI) * 2.5f);      // (well over any train)
                var d = next - w.pos; d.y = 0;
                if (d.sqrMagnitude > 1e-6f) w.yaw = Mathf.SmoothDampAngle(w.yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, ref w.spin, 0.14f, 420f, dt);
                w.pos = next;
                if (k >= 1f)
                {
                    w.air = false; w.pos = w.flyTo; w.state = Creature.Idle; w.until = Time.time + 1f + UnityEngine.Random.value * 2f;
                    if (w.sp.swims && Afloat(w.pos, out float down)) { w.afloat = true; w.pos.y = down; if (w.body != null && !Application.isBatchMode) Water.Ring(w.pos, 0.5f); }
                }
                return;
            }
            if (!w.hasTarget) { w.via = null; w.viaTries = 0; Coast(w, dt); if (w.state == Creature.Walk || w.state == Creature.Run) w.state = Creature.Idle; return; }
            if (w.via.HasValue && (w.viaFor - w.target).sqrMagnitude > 0.25f) { w.via = null; w.viaTries = 0; }      // (it is going somewhere else now)
            var goal = w.via ?? w.target;
            var to = goal - w.pos; to.y = 0; float dist = to.magnitude;
            if (dist < 0.12f)
            {
                if (w.via.HasValue) { w.via = null; return; }      // round the corner of it: on to where it was going
                w.hasTarget = false; w.viaTries = 0; if (w.then.HasValue && w.kept != null) { Go(w, w.then.Value, w.run); if (w.hasTarget) return; }      // (a corner: on to where it was going)
                w.run = false; w.state = Creature.Idle; return;
            }
            bool deck = Together.World.RailSafe.On(w.pos); float size = w.body != null ? w.body.size : 1f, top = (w.run || deck ? w.sp.run : w.sp.walk) * size;      // (over a crossing at a run)
            var dir = to / dist;
            // it turns towards where it is going and goes the way it faces: round in a curve, slowly while it is still turning,
            // gathering speed as it straightens, and easing off as it comes to the place (the wish, 2026-12-24: animals
            // "turn unnaturally, speed up and slow down unnaturally")
            float err = Mathf.DeltaAngle(w.yaw, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg), most = (w.run ? 300f : 220f) / Mathf.Max(0.7f, Mathf.Sqrt(w.sp.body / 0.25f));
            w.spin = Mathf.MoveTowards(w.spin, Mathf.Clamp(err * 7f, -most, most), most * 7f * dt);
            w.yaw += w.spin * dt;
            float facing = Mathf.Clamp01(1f - Mathf.Abs(err) / 110f), quick = top * (w.sp.body < 0.3f ? 3.2f : 2f), slow = top * 3.5f;
            float aim = Mathf.Min(top * Mathf.Lerp(0.12f, 1f, facing * facing), Mathf.Sqrt(2f * slow * Mathf.Max(0f, dist - 0.05f)) + 0.08f);
            w.speed = Mathf.MoveTowards(w.speed, aim, (aim > w.speed ? quick : slow) * dt);
            var fwd = Quaternion.Euler(0, w.yaw, 0) * Vector3.forward;
            var way = dist < 0.35f || Mathf.Abs(err) < 6f ? dir : Vector3.Slerp(fwd, dir, 0.3f).normalized;
            var want = w.pos + way * Mathf.Min(dist, w.speed * dt);
            float round = w.body != null ? w.body.Round : 0.1f;
            if (w.sp.swims)
            {
                // one that swims: onto the water where there is any to float on (from a bank no higher than it could hop), else on its feet
                if (Afloat(want, out float surface) && (w.afloat || Mathf.Abs(surface - w.pos.y) < 0.6f)) { w.pos = new Vector3(want.x, surface, want.z); w.afloat = true; w.stuck = 0; return; }
                if (Walk(w.pos, want, round, out var bank, 0.06f)) { w.pos = bank; w.afloat = false; w.stuck = 0; return; }
            }
            else if (Walk(w.pos, want, round, out var floor, w.sp.wader ? 0.3f : 0f, w.sp.run * size)) { w.pos = floor; w.stuck = 0; if (w.state == Creature.Idle || w.state == Creature.Walk || w.state == Creature.Run) w.state = w.run || deck ? Creature.Run : Creature.Walk; return; }
            if (Together.World.RailSafe.Waits(w.pos, want + way * 0.3f, w.sp.run * size)) { w.stuck = 0; w.speed = 0; w.state = Creature.Idle; return; }
            if (w.kept == null && w.viaTries < 5 && Together.World.RailSafe.Round(w.pos, w.target) is Vector3 cross) { w.viaTries++; w.via = cross; w.viaFor = w.target; w.stuck = 0; return; }
            if ((w.stuck += dt) < 0.25f) return;
            w.stuck = 0;
            // something is in the way. A bird flutters over it; anything else looks for a way round, a few times, before it gives up
            var rest = w.target - w.pos; rest.y = 0;
            if (w.sp.bird && w.brood == 0 && !w.sp.little && w.sp.fly > 0 && w.kept == null && rest.magnitude > 0.9f && Landing(w.sp, w.target - rest.normalized * 0.4f, out var land)) { w.via = null; w.viaTries = 0; FlyTo(w, land); return; }
            if (w.viaTries++ < 5)
            {
                float first = (w.handle + w.viaTries) % 2 == 0 ? 1f : -1f, step = round * 2f + 0.7f;
                foreach (float turn in new[] { 55f * first, -55f * first, 90f * first, -90f * first, 130f * first, -130f * first })
                {
                    var side = Quaternion.Euler(0, turn, 0) * (rest.sqrMagnitude > 1e-6f ? rest.normalized : dir);
                    // the whole of the side step has to be clear, not only where it ends
                    var at = w.pos; bool clear = true;
                    for (int k = 0; k < 4 && clear; k++) clear = w.sp.swims && Afloat(at + side * (step / 4f), out _) ? (at += side * (step / 4f)) == at : Walk(at, at + side * (step / 4f), round, out at, w.sp.swims ? 0.06f : w.sp.wader ? 0.3f : 0f);
                    if (!clear || w.kept != null && !w.kept.Has(Flat2(at))) continue;
                    w.via = at; w.viaFor = w.target; return;
                }
            }
            w.via = null; w.viaTries = 0; w.hasTarget = false; w.run = false; w.state = Creature.Idle; w.until = Time.time + 0.5f;
        }

        /// <summary>One step on foot: is there floor there, about level with here, dry, outdoors, and nothing in the way?</summary>
        public static bool Walk(Vector3 from, Vector3 to, float round, out Vector3 floor, float wade = 0f, float pace = 0.7f)
        {
            floor = to;
            if (!Physics.Raycast(to + Vector3.up * 0.5f, Vector3.down, out var hit, 1.3f, ~0, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.6f) return false;
            if (Mathf.Abs(hit.point.y - from.y) > 0.4f) return false;
            if (hit.point.y < Together.Town.TownPlan.Sea + 0.25f) return false;
            // (water: not for most; one that wades goes in as deep as its legs, one that swims crosses the wet edge on foot)
            if (Water.Over(hit.point + Vector3.up * 0.3f, out float surface, out _) && surface > hit.point.y - 0.25f && (wade <= 0f || surface - hit.point.y > wade)) return false;
            if (!Ride.Outside(hit.point) || Together.World.RailSafe.Bars(from, hit.point, pace)) return false;
            var d = to - from; d.y = 0;
            if (d.sqrMagnitude > 1e-8f && Physics.SphereCast(from + Vector3.up * (round + 0.12f), round * 0.6f, d.normalized, out _, d.magnitude + round * 0.5f, ~0, QueryTriggerInteraction.Ignore)) return false;
            floor = hit.point;
            return true;
        }

        // ------------------------------------------------------------------ feeding, stroking, going home with somebody
        /// <summary>It has eaten something this person gave it.</summary>
        void Fed(Wild w, string who, Ingredient ing, bool hand)
        {
            var sp = w.sp; var b = BondOf(w.id, sp.id, who, true);
            string day = DateTime.Now.ToString("yyyy-MM-dd"); long now = DateTime.UtcNow.Ticks;
            if (b.day != day) { b.day = day; b.today = 0; }
            bool full = !TestQuick && b.last > 0 && now - b.last < TimeSpan.FromMinutes(sp.gapMin).Ticks, done = !TestQuick && b.today > sp.perDay - 0.001f;
            string food = ing != null ? ing.name : "food", line;
            if (!full && !done)
            {
                float g = TestQuick ? sp.gain : Mathf.Min(sp.gain, sp.perDay - b.today);
                b.trust = Mathf.Min(1f, b.trust + g * (World.Gifts.Has(who, World.Makers.Root) ? 2f : 1f)); b.today += g;      // (the Root's gift: twice as fast)
                b.last = now; b.feeds++;
                if (b.trust >= 0.999f && (sp.stays || w.brood > 0 || w.kept != null))
                {
                    // it will not leave where it lives (or its young): a friend for life, but not one that follows
                    b.trust = 1f; Save(); Hearts(w);
                    Tell(who, $"The {sp.name} ate the {food}{(hand ? " from your hand" : "")}. It will never leave {(w.kept != null ? "the people it belongs to" : w.brood > 0 ? "its little ones" : "where it lives")}, so it can't come home with you, but it is your friend for life: it comes to meet you, eats from your hand and likes to be stroked.");
                    Debug.Log($"[Animals] {w.id} is a friend for life of {who}, and stays where it lives");
                    return;
                }
                if (b.trust >= 0.999f) { Save(); Adopt(w, who, food); return; }
                string how = b.trust >= StrokeTrust ? "It is glad to see you now, and likes to be stroked." : b.trust >= HandTrust ? "It will eat from your hand now." : b.trust >= GreetTrust ? "It knows you now, and comes to meet you." : "It lets you a little nearer.";
                line = $"The {sp.name} ate the {food}{(hand ? " from your hand" : "")}. {how} ({Mathf.RoundToInt(b.trust * 100)}% of the way to a friend for life.)";
            }
            else if (done) line = $"The {sp.name} ate the {food}. That is as far as it warms to anyone in a day: come and see it again tomorrow. ({Mathf.RoundToInt(b.trust * 100)}%.)";
            else line = $"The {sp.name} ate the {food}. It is still full of the last one: in a few minutes another will count. ({Mathf.RoundToInt(b.trust * 100)}%.)";
            Save();
            if (hand || b.trust >= HandTrust) Hearts(w);
            Tell(who, line);
            Debug.Log($"[Animals] {w.id} fed by {who} ({food}{(hand ? ", by hand" : "")}): trust {b.trust:0.00}, {b.feeds} feeds, today {b.today:0.00}");
        }

        void Adopt(Wild w, string who, string food)
        {
            Memory.gone.RemoveAll(x => x.slot == w.slot);
            int gen = 0; int cut = w.id.LastIndexOf(':'); if (cut >= 0) int.TryParse(w.id.Substring(cut + 1), out gen);
            Memory.gone.Add(new Gone { slot = w.slot, gen = gen + 1, until = DateTime.UtcNow.AddDays(1).Ticks });
            Memory.animals.RemoveAll(x => x.id == w.id);
            Save();
            Debug.Log($"[Animals] {w.id} has gone home with {who}");
            var net = NetGame.Instance; var p = _people.FirstOrDefault(x => x.name == who);
            var at = w.pos; float yaw = w.yaw; var sp = w.sp; int seed = w.seed;
            Remove(w);
            string line = $"The {sp.name} ate the {food}, and has made up its mind: it is coming with you. It is your pet now, and will follow you everywhere. (Its name, and more, in the Pets app on your phone.)";
            if (p.name == null) return;      // (they have left: it stays wild after all, as a new one)
            if (p.me) { Told(line); Pets.One.Adopt(sp, seed, at, yaw); UI.Toasts.Tell("heart", "A friend for life", line, "pet:" + seed, 9f); }
            else if (net != null) net.AdoptTo(p.id, sp.code, seed, at, yaw, line);
        }

        /// <summary>What I was last told about an animal (it ate, it knows me now, it is my pet), and how many times I have been told anything.</summary>
        public static string ToldLine { get; private set; } = ""; public static int ToldCount { get; private set; }
        public static void Told(string line) { ToldLine = line ?? ""; ToldCount++; }

        void Hearts(Wild w) { if (w.body != null) w.body.Hearts(); var net = NetGame.Instance; if (net != null && net.InRoom) net.AnimalHearts(w.handle); }
        void Tell(string who, string line)
        {
            var net = NetGame.Instance; var p = _people.FirstOrDefault(x => x.name == who);
            if (p.name == null) return;
            if (p.me) { Told(line); UI.Toasts.Say("heart", line); } else if (net != null) net.TellAnimal(p.id, line);
        }

        string WordFor(Wild w, FirstPersonController me)
        {
            var held = Holding(); var ing = held != null ? Food.Get(held.catalogueId) : null;
            return ing != null && w.sp.Likes(ing) ? "feed" : "stroke";
        }
        static Placed Holding() { var h = Hands.Instance; return h == null ? null : h.Held != null ? h.Held : h.Carried; }

        /// <summary>Use on a wild animal (in whoever's game): feed it what is in my hand if it likes that, else stroke it.</summary>
        public void UseOn(int handle, FirstPersonController me)
        {
            var net = NetGame.Instance; if (net == null) return;
            var held = Holding(); var ing = held != null ? Food.Get(held.catalogueId) : null;
            var sp = Kitchen.Decides ? Find(handle)?.sp : _seen.TryGetValue(handle, out var s) ? s.body.species : null;
            bool feed = ing != null && sp != null && sp.Likes(ing);
            net.AskAnimal(handle, feed ? AskFeed : AskStroke, feed ? held.key : "");
        }

        /// <summary>The host's game: somebody pressed Use on one.</summary>
        public void Asked(byte from, int handle, byte what, string key)
        {
            var net = NetGame.Instance; var w = Find(handle); if (w == null || net == null) return;
            People();
            var p = _people.FirstOrDefault(x => x.id == from); if (p.name == null) return;
            float trust = Trust(w, p.name); var sp = w.sp;
            if (Vector3.Distance(p.at, w.pos) > 6f) return;
            if (sp.little) { var mum = Find(w.mother); Tell(p.name, $"The {sp.name} peeps and hurries after its mother. Make friends with her{(mum != null ? " (" + mum.sp.Eats + ")" : "")} and her little ones come too."); return; }
            if (what == AskStroke && w.kept != null && trust < StrokeTrust) { w.state = Creature.Happy; w.until = Time.time + 2.5f; w.hasTarget = false; w.look = p.at + Vector3.up * 0.4f; Tell(p.name, Patted(sp)); return; }
            if (!sp.Fed) { Tell(p.name, sp.frog ? "The frog looks at you and stays where it is. It eats flies: there is nothing to give it, and it doesn't care to be stroked." : $"The {sp.name} takes no notice of you."); return; }
            if (what == AskFeed)
            {
                if (!Kitchen.Thing(key, out var food)) return;
                var ing = Food.Get(food.catalogueId); if (!sp.Likes(ing)) return;
                if (trust < HandTrust) { Tell(p.name, $"The {sp.name} isn't sure enough of you to eat from your hand yet. Put the {ing.name} down and step back."); return; }
                if (p.me) Hands.Instance?.LeaveBe(food); else net.LetGoOf(p.id, key);
                Kitchen.Remove(food); _left.Remove(key);
                w.state = Creature.Eat; w.until = Time.time + 2f; w.hasTarget = false; w.look = p.at + Vector3.up * 0.3f;
                Fed(w, p.name, ing, true);
                return;
            }
            if (trust >= StrokeTrust) { w.state = Creature.Happy; w.until = Time.time + 3f; w.hasTarget = false; w.greeted = Time.time; w.look = p.at + Vector3.up * 0.4f; Hearts(w); Tell(p.name, sp.dog ? $"The {sp.name} wriggles all over and leans on you." : sp.bird ? $"The {sp.name} bows its head for your finger." : sp.hog ? $"The hedgehog lays its spines flat for you." : $"The {sp.name} pushes its head into your hand."); }
            else if (trust >= GreetTrust) Tell(p.name, $"The {sp.name} knows you, but steps back from your hand. A few more meals first.");
            else Tell(p.name, $"The {sp.name} doesn't know you yet. Leave it something it likes to eat ({sp.Eats}) on the ground and step well back.");
        }

        // ------------------------------------------------------------------ in a game that is only told about them
        class Seen { public readonly Moving.NetGlide glide = new Moving.NetGlide(0.18f); public Creature body; public Vector3 to; public float yaw, heard; }
        readonly Dictionary<int, Seen> _seen = new Dictionary<int, Seen>();
        public int SeenCount => _seen.Count;
        public Creature SeenBody(int handle) => _seen.TryGetValue(handle, out var s) ? s.body : null;
        public IEnumerable<Creature> SeenAll => _seen.Values.Select(s => s.body);
        void ClearSeen() { if (_seen.Count == 0) return; foreach (var s in _seen.Values) if (s.body != null) Destroy(s.body.gameObject); _seen.Clear(); }

        /// <summary>The host's game says where one is and what it is doing.</summary>
        public void Heard(int handle, byte code, Vector3 at, float yaw, byte state)
        {
            if (Kitchen.Decides) return;
            if (!_seen.TryGetValue(handle, out var s))
            {
                // (too far off to be seen from here; or its model is still coming from the disk; or there is no time left in this frame: the next word of it comes in a moment)
                var sp = Species.ByCode(code); if (sp == null || !Within(at, 260f) || !StreetBuilder.Here(sp.ModelFor(handle & 0x7fffffff))) return; if (_madeAt != Time.frameCount) { _madeAt = Time.frameCount; _madeFor = 0; } if (_madeFor > Share) return;
                long from = System.Diagnostics.Stopwatch.GetTimestamp(); var body = Creature.Make(sp, handle & 0x7fffffff); _madeFor += System.Diagnostics.Stopwatch.GetTimestamp() - from; if (body == null) return;
                body.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
                body.word = me => { var held = Holding(); var ing = held != null ? Food.Get(held.catalogueId) : null; return ing != null && sp.Likes(ing) ? "feed" : "stroke"; };
                body.use = me => UseOn(handle, me);
                _seen[handle] = s = new Seen { body = body };
            }
            s.glide.Hear(at, yaw, Time.time); s.to = at; s.yaw = yaw; s.heard = Time.time; s.body.state = state;
        }
        /// <summary>Somewhere I, or my eyes, are no further from than this.</summary>
        static bool Within(Vector3 at, float far) { var me = Media.Radio.LocalPlayer(); return me == null || (me.transform.position - at).sqrMagnitude < far * far || (Fly.Drone.Eye - at).sqrMagnitude < far * far; }
        public void HeardHearts(int handle) { if (_seen.TryGetValue(handle, out var s) && s.body != null) s.body.Hearts(); }

        void Shown()
        {
            float dt = Time.deltaTime;
            foreach (int h in _seen.Keys.ToList())
            {
                var s = _seen[h];
                if (s.body == null || Time.time - s.heard > 2.5f || !Within(s.to, 320f)) { if (s.body != null) Destroy(s.body.gameObject); _seen.Remove(h); continue; }
                var t = s.body.transform;
                s.glide.Behind(Time.time, dt, out var p, out float yaw); t.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0));      // (the way it really went, a moment later)
            }
        }

        /// <summary>For tests and the phone: one line about each animal near.</summary>
        /// <summary>For tests: where each one is and what it is about, and the food left out.</summary>
        public string ReportWhere() => string.Join("; ", _wild.Values.Select(w => $"{w.sp.name} at {w.pos.x:0.0},{w.pos.z:0.0} {(w.air ? "flying" : "state " + w.state)}{(w.food != null ? " going for food" : "")}")) + $"; {_left.Count} food left out ({string.Join(", ", _left.Values.Select(l => (l.by ?? "nobody") + $" at {l.at.x:0.0},{l.at.z:0.0}"))})";
        public string Report() => string.Join("; ", _wild.Values.GroupBy(w => w.sp.plural).Select(g => g.Count() + " " + g.Key));
    }
}
