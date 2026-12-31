using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// The Makers' wayside shrines, and their seven great Seats. A shrine stands beside a road, a few steps off it, on
    /// level ground, and belongs to whichever Maker has that country (every fourth is the Wanderer's, who is on every
    /// road). Where they stand follows from the land itself, so it is the same on every computer. Use, with the right
    /// thing in your hand, leaves it there: it lies on the shrine's shelf for everybody to see until the day turns, and
    /// you carry that Maker's gift for a day (two from a Seat). What you left you may take back the same day; the gift
    /// goes with it. The one whose world it is keeps the book of what lies where (shrines.json).
    /// </summary>
    public sealed class Shrines : MonoBehaviour
    {
        public sealed class Shrine
        {
            public int id; public Makers.Maker maker; public Vector3 at; public float yaw; public string name; public bool seat, /* under the ground */ under, /* a sock tree of the Warm Way: the Wanderer's, with pegs for a shelf */ tree;
            /// <summary>Where one stands in front of its shelf (at a Seat that may be a good way below its place on the map).</summary>
            public Vector3 Foot => _foot ?? (_foot = seat ? SeatLand.Foot(this) : at).Value; Vector3? _foot;
        }

        // ------------------------------------------------------------------ where they are

        static Lazy<List<Shrine>> _all = new Lazy<List<Shrine>>(Place);
        public static List<Shrine> All => BigLand.There ? _all.Value : None; static readonly List<Shrine> None = new List<Shrine>();
        static readonly Lazy<List<Shrine>> _trees = new Lazy<List<Shrine>>(PlaceTrees);
        /// <summary>The sock trees along the Warm Way.</summary>
        public static List<Shrine> Trees => BigLand.There ? _trees.Value : None;
        /// <summary>From Kello down to the city and on to Mirra, by the roads, as Ilva and Tarin walked it: a tree every half kilometer or so.</summary>
        static List<Shrine> PlaceTrees()
        {
            var l = new List<Shrine>(); int n = 0; foreach (var (from, to) in new[] { ("Kello", WaySigns.City), (WaySigns.City, "Mirra") })
            {
                var way = WaySigns.RoadWay(from, to); float next = 260f, along = 0; for (int i = 1; i + 1 < way.Count; i++)
                {
                    along += (way[i] - way[i - 1]).magnitude; if (along < next) continue; var d = (way[i + 1] - way[i - 1]).normalized; foreach (float side in n % 2 == 0 ? new[] { 1f, -1f } : new[] { -1f, 1f })
                    {
                        var off = new Vector2(d.y, -d.x) * side; bool ok = false; for (float o = 5f; o < 9f && !ok; o += 0.8f)
                        {
                            float x = way[i].x + off.x * o, z = way[i].y + off.y * o; if (BigLand.Own(x, z) > 0.02f || BigLand.InTown(x, z, 20f) || BigLand.LakeAt(x, z) != null || BigLand.RoadOut(x, z) < 1.7f || BigLand.RiverOut(x, z) < 4f || BigLand.UnderBridge(x, z, 6f) || !Level(x, z, out float least) || All.Any(s => (new Vector2(s.at.x - x, s.at.z - z)).sqrMagnitude < 30f * 30f) || l.Any(s => (new Vector2(s.at.x - x, s.at.z - z)).sqrMagnitude < 350f * 350f)) continue;
                            n++; l.Add(new Shrine { id = 500 + n, maker = Makers.Wanderer, tree = true, at = new Vector3(x, least, z), yaw = Mathf.Atan2(-off.x, -off.y) * Mathf.Rad2Deg, name = $"the {Nth(n)} sock tree of the Warm Way" }); ok = true;
                        }
                        if (ok) { next = along + 560f; break; }
                    }
                    if (next <= along) next = along + 14f;
                }
            }
            return l;
        }
        /// <summary>On the ground one stands on: nothing grows there.</summary>
        public static bool On(float x, float z, float room = 0) { if (Deep.There && Deep.Slab(x, z, room) || Landmarks.On(x, z, room) || Together.Ships.IslesThings.On(x, z, room) || Vistas.Holds(x, z, room)) return true; if (!BigLand.There || !_cells.Value.Contains(Cell(x, z))) return false; foreach (var s in All) { if (s.seat) { if (SeatLand.On(s, x, z, room)) return true; continue; } float dx = x - s.at.x, dz = z - s.at.z, r = 1.7f + room; if (dx * dx + dz * dz < r * r) return true; } foreach (var s in Trees) { float dx = x - s.at.x, dz = z - s.at.z, r = 2.6f + room; if (dx * dx + dz * dz < r * r) return true; } return false; }

        // (the squares of 16 m any of them is in or next to: asked for every blade and every tree)
        static readonly Lazy<HashSet<long>> _cells = new Lazy<HashSet<long>>(() => { var h = new HashSet<long>(); foreach (var s in All.Concat(Trees)) { int m = s.seat ? 3 : 1; for (int i = -m; i <= m; i++) for (int j = -m; j <= m; j++) h.Add(Cell(s.at.x + i * 16f, s.at.z + j * 16f)); } return h; });
        static long Cell(float x, float z) => ((long)Mathf.FloorToInt(x / 16f) << 32) ^ (uint)Mathf.FloorToInt(z / 16f);

        static List<Shrine> Place()
        {
            BigLand.Warm(); var l = new List<Shrine>(); var said = new HashSet<string>();
            foreach (var s in BigLand.Seats) { var m = Makers.Called(s.name.Split('\'')[0]); if (m != null && said.Add(s.name)) l.Add(new Shrine { id = m.index, maker = m, at = s.at, yaw = s.yaw, name = s.name, seat = true, under = s.under }); }
            int n = 0; const float Apart = 620f;
            foreach (var road in BigLand.OldRoads)
            {
                float along = 0, next = 90f;
                for (int i = 1; i < road.x.Length - 1; i++)
                {
                    var step = new Vector2(road.x[i] - road.x[i - 1], road.z[i] - road.z[i - 1]); along += step.magnitude; if (along < next || step.sqrMagnitude < 1e-4f) continue; next = along + 12f; var way = step.normalized;
                    float px = road.x[i], pz = road.z[i]; if (BigLand.Own(px, pz) > 0.02f || BigLand.InTown(px, pz, 45f) || BigLand.UnderBridge(px, pz, 14f)) continue;
                    if (l.Any(s => (new Vector2(s.at.x - px, s.at.z - pz)).sqrMagnitude < (s.seat && !s.under ? 300f * 300f : s.seat ? 0 : Apart * Apart))) continue;
                    foreach (int side in new[] { 1, -1 })
                    {
                        var off = new Vector2(way.y, -way.x) * side; float x = px + off.x * (road.half + 3.1f), z = pz + off.y * (road.half + 3.1f), y = BigLand.At(x, z), least = y; bool ok = Mathf.Abs(y - road.y[i]) < 0.7f && y > Town.TownPlan.Sea + 0.8f && BigLand.LakeAt(x, z) == null;
                        if (!ok || !Level(x, z, out least) || BigLand.Lined(x, z) && (BigLand.RiverOut(x, z) < 3f || BigLand.RoadOut(x, z) < 1.6f)) continue;
                        n++; var m = n % 4 == 0 ? Makers.Wanderer : Whose(x, z, y); l.Add(new Shrine { id = 100 + n, maker = m, at = new Vector3(x, least + 0.04f, z), yaw = Mathf.Atan2(-off.x, -off.y) * Mathf.Rad2Deg, name = Name(m, x, z, road, said) }); break;
                    }
                }
            }
            // (a Maker whose country has hardly a road through it still has its three: a little way off the nearest one)
            var ways = new List<Vector2>(); foreach (var road in BigLand.OldRoads) { float since = 99; for (int i = 0; i < road.x.Length; i++) { if (i > 0) since += Mathf.Abs(road.x[i] - road.x[i - 1]) + Mathf.Abs(road.z[i] - road.z[i - 1]); if (since < 40f) continue; since = 0; ways.Add(new Vector2(road.x[i], road.z[i])); } }
            foreach (var m in Makers.All)
            {
                int has = l.Count(s => !s.seat && s.maker == m); if (has >= 3 || m == Makers.Wanderer) continue; var may = new List<(float far, Vector3 at, float yaw)>();
                for (float z = BigLand.OldZ + 60; z < BigLand.OldZ + BigLand.OldSize - 60; z += 48f) for (float x = BigLand.OldX + 60; x < BigLand.OldX + BigLand.OldSize - 60; x += 48f)
                {
                    if (BigLand.Own(x, z) > 0.02f) continue; float y = BigLand.At(x, z); if (y < Town.TownPlan.Sea + 0.8f || Whose(x, z, y) != m || BigLand.InTown(x, z, 45f) || BigLand.LakeAt(x, z) != null || BigLand.Lined(x, z) && (BigLand.RiverOut(x, z) < 4f || BigLand.RoadOut(x, z) < 1.6f) || !Level(x, z, out float least)) continue;
                    float near = 1e9f; var to = Vector2.zero; foreach (var w in ways) { float d = (w.x - x) * (w.x - x) + (w.y - z) * (w.y - z); if (d < near) { near = d; to = w; } } may.Add((Mathf.Sqrt(near), new Vector3(x, least + 0.04f, z), Mathf.Atan2(to.x - x, to.y - z) * Mathf.Rad2Deg));
                }
                foreach (var c in may.OrderBy(c => c.far)) { if (has >= 3) break; if (l.Any(s => !s.under && new Vector2(s.at.x - c.at.x, s.at.z - c.at.z).sqrMagnitude < 420f * 420f)) continue; has++; n++; l.Add(new Shrine { id = 100 + n, maker = m, at = c.at, yaw = c.yaw, name = Name(m, c.at.x, c.at.z, null, said) }); }
            }
            return l;
        }
        /// <summary>Is the ground level enough to stand a shrine on (and how low its lowest edge is)?</summary>
        static bool Level(float x, float z, out float least)
        {
            float most = least = BigLand.At(x, z); for (int a = 0; a < 8; a++) { float h = BigLand.At(x + Mathf.Cos(a * 0.785f) * 1.5f, z + Mathf.Sin(a * 0.785f) * 1.5f); least = Mathf.Min(least, h); most = Mathf.Max(most, h); } return most - least <= 0.5f;
        }
        static Makers.Maker Whose(float x, float z, float y)
        {
            switch (BigLand.KindOf(x, z))
            {
                case BigLand.Kind.frost: return Makers.Hoar; case BigLand.Kind.canyon: case BigLand.Kind.dunes: case BigLand.Kind.savanna: return Makers.Lamp; case BigLand.Kind.jungle: return Makers.Rain; case BigLand.Kind.fire: return Makers.Kiln;
                case BigLand.Kind.isle: return Makers.Tide; case BigLand.Kind.wood: return Makers.Root; case BigLand.Kind.marsh: return Makers.Deep; default: return y < Town.TownPlan.Sea + 14f ? Makers.Tide : Makers.Wanderer;
            }
        }
        static readonly string[] Winds = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };
        /// <summary>Which way something lies, in words.</summary>
        public static string Wind(float dx, float dz) => Winds[((int)Mathf.Round(Mathf.Atan2(dx, dz) * Mathf.Rad2Deg / 45f) % 8 + 8) % 8];
        static string Name(Makers.Maker m, float x, float z, BigLand.Road road, HashSet<string> said)
        {
            var near = BigLand.Towns.OrderBy(t => (new Vector2(t.at.x - x, t.at.z - z)).sqrMagnitude).FirstOrDefault(); string whose = m.Of + " shrine", a = near == null ? whose : $"{whose} {Wind(x - near.at.x, z - near.at.z)} of {near.name}"; if (said.Add(a)) return a;
            if (road != null && !string.IsNullOrEmpty(road.from) && !string.IsNullOrEmpty(road.to) && !road.from.StartsWith("road ") && !road.to.StartsWith("road ") && said.Add($"{whose} between {road.from} and {road.to}")) return $"{whose} between {road.from} and {road.to}"; for (int k = 2; ; k++) if (said.Add($"{a}, the {Nth(k)}")) return $"{a}, the {Nth(k)}";
        }
        static string Nth(int k) => k == 1 ? "first" : k == 2 ? "second" : k == 3 ? "third" : k == 4 ? "fourth" : k + "th";
        public static Shrine Get(int id) => (id >= 500 ? Trees : All).FirstOrDefault(s => s.id == id);
        public static Shrine Near(Vector3 p, float within, Makers.Maker of = null) { Shrine best = null; float d = within; foreach (var s in All) { if (of != null && s.maker != of) continue; float q = Vector3.Distance(s.Foot, p); if (q < d) { d = q; best = s; } } return best; }

        // ------------------------------------------------------------------ what lies there

        /// <summary>A thing somebody left: until the day turns.</summary>
        public sealed class Left { public int shrine, day; public string who, thing; public Inventory.Entry Entry => Inventory.Entry.Read(thing); }
        static readonly List<Left> _left = new List<Left>(); static bool _read, _testing; public static int Version { get; private set; }
        static string FilePath => Path.Combine(Application.persistentDataPath, "shrines.json"); static bool Kept => !_testing && !Application.isBatchMode && HouseLayout.SaveEnabled;
        public static void TestFresh() { _testing = true; _read = true; _left.Clear(); Version++; }
        static bool Guest => NetGame.Instance != null && NetGame.Instance.InRoom && !NetGame.Instance.IsHost;
        public static IEnumerable<Left> At(Shrine s) => _left.Where(l => l.shrine == s.id && Fresh(l));
        /// <summary>It still lies there: until its day turns, or, on a sock tree, for a whole week.</summary>
        static bool Fresh(Left l) => l.day == Makers.DayNow || l.shrine >= 500 && Makers.DayNow - l.day < 8 && l.day <= Makers.DayNow;
        static string Me => NetGame.Instance != null ? NetGame.Instance.playerName ?? "" : "";
        static void Read()
        {
            if (_read || Guest) return; _read = true; if (!Kept) return;
            try { if (File.Exists(FilePath)) Take((JArray)JObject.Parse(File.ReadAllText(FilePath))["left"]); } catch (Exception e) { Debug.LogWarning("[Shrines] couldn't read what lies there: " + e.Message); }
        }
        static JArray Out() { return new JArray(_left.Where(Fresh).Select(l => (object)new JObject { ["s"] = l.shrine, ["d"] = l.day, ["w"] = l.who, ["t"] = l.thing }).ToArray()); }
        static void Take(JArray a) { _left.Clear(); foreach (var o in a ?? new JArray()) _left.Add(new Left { shrine = (int)o["s"], day = (int)o["d"], who = (string)o["w"], thing = (string)o["t"] }); Version++; }
        static void Save()
        {
            if (Guest || !Kept) return; _left.RemoveAll(l => !Fresh(l));
            try { string tmp = FilePath + ".new"; File.WriteAllText(tmp, new JObject { ["left"] = Out() }.ToString(Newtonsoft.Json.Formatting.None)); if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath); } catch (Exception e) { Debug.LogWarning("[Shrines] couldn't write down what lies there: " + e.Message); }
        }

        const string GiveKind = "shrine.give", BackKind = "shrine.back", AskKind = "shrine.ask", AllKind = "shrine.all"; NetGame _heard; bool _wasGuest, _has; float _askAt;
        void Listen()
        {
            var net = NetGame.Instance; if (net != null && net != _heard) { _heard = net; net.EnvelopeReceived += Heard; NetGame.Spoke += Said; }
            bool guest = Guest; if (guest != _wasGuest) { _wasGuest = guest; _has = false; _askAt = 0; _left.Clear(); _read = _testing; Version++; } Read();
            if (guest && !_has && Time.unscaledTime > _askAt) { _askAt = Time.unscaledTime + 5f; net.SendEnvelope(RelayProtocol.HostId, AskKind, ""); }
        }
        void OnDestroy() { if (_heard != null) _heard.EnvelopeReceived -= Heard; NetGame.Spoke -= Said; if (One == this) One = null; }
        void Heard(byte from, string kind, string head, byte[] data)
        {
            var net = NetGame.Instance; if (net == null || from == net.MyId) return;
            switch (kind)
            {
                case GiveKind: { try { var o = JObject.Parse(head); if (Get((int)o["s"]) == null || ((string)o["t"] ?? "").Length > 400) return; _left.Add(new Left { shrine = (int)o["s"], day = Makers.DayNow, who = (string)o["w"], thing = (string)o["t"] }); Version++; Save(); Chime((int)o["s"]); } catch (Exception) { } break; }
                case BackKind: { try { var o = JObject.Parse(head); int i = _left.FindLastIndex(l => l.shrine == (int)o["s"] && l.who == (string)o["w"] && l.thing == (string)o["t"]); if (i >= 0) { _left.RemoveAt(i); Version++; Save(); } } catch (Exception) { } break; }
                case AskKind: if (net.IsHost) { Read(); net.SendEnvelope(from, AllKind, Out().ToString(Newtonsoft.Json.Formatting.None)); } break;
                case AllKind: if (from == RelayProtocol.HostId && Guest) { try { Take(JArray.Parse(head)); _has = true; } catch (Exception) { } } break;
            }
        }
        static string Line(Left l) => new JObject { ["s"] = l.shrine, ["w"] = l.who, ["t"] = l.thing }.ToString(Newtonsoft.Json.Formatting.None);

        // ------------------------------------------------------------------ leaving something

        /// <summary>"a shell" is "the shell" once it is this one.</summary>
        static string The(string name) { foreach (var a in new[] { "a ", "an ", "the ", "some " }) if (name.StartsWith(a, System.StringComparison.OrdinalIgnoreCase)) return "the " + name.Substring(a.Length); return "the " + name; }
        static string Thing(Placed p) => p == null ? "" : Inventory.NameOf(p.catalogueId, p.label);
        /// <summary>The thing in my hand, left at a shrine. What happened, in words; `did` says whether it was taken.</summary>
        public static string Leave(Shrine s, out bool did)
        {
            did = false; var m = s.maker; var held = Hands.Instance != null ? Hands.Instance.Held : null; if (held == null) return $"{Gifts.Cap(m.name)} likes {m.likes}. Bring it here in your hand and leave it.";
            string name = Thing(held); if (!m.takes(held.catalogueId ?? "")) return $"That isn't something for {m.name}: {m.name} likes {m.likes}.";
            var e = Inventory.Part(held, out string no); if (e == null) return Inventory.Cap(no) + ".";
            var left = new Left { shrine = s.id, day = Makers.DayNow, who = Me, thing = e.Write() }; _left.Add(left); Version++; Save(); NetGame.Instance?.SendEnvelope(NetGame.Everyone, GiveKind, Line(left)); did = true; Give(s); if (One != null) One._next = 0; Debug.Log($"[Shrines] {Me} left {name} ({e.id}) at {s.name}");
            if (s.tree) return $"You hung {The(name)} on the tree, for luck in love. The Wanderer sees it too: {char.ToLowerInvariant(m.does[0]) + m.does.Substring(1)}";
            return $"You left {The(name)} for {m.name}. {m.gift}: {char.ToLowerInvariant(m.does[0]) + m.does.Substring(1)}";
        }
        static void Give(Shrine s) { Gifts.Give(s.maker, s.seat ? 2 : 1); Chime(s.id); Finds.Came(s.name); if (!NetGame.Headless && !Application.isBatchMode) UI.Toasts.Tell("star", $"{Gifts.Cap(s.maker.Of)} gift: {s.maker.gift.ToLowerInvariant()}", s.maker.does + (s.seat ? " For two hours: this is a Seat." : " For an hour."), "gift", 8f); }
        static void Chime(int id) { var s = Get(id); if (s != null) Games.Sounds.Play("shrine_" + s.maker.id, s.at + Vector3.up, 0.7f, 1f, 45f); }
        /// <summary>What I left here today (the last of it).</summary>
        public static Left MineAt(Shrine s) => At(s).LastOrDefault(l => l.who == Me);
        /// <summary>Taken back: into my hand again, and the gift is over.</summary>
        public static string TakeBack(Shrine s, FirstPersonController by, out bool did)
        {
            did = false; var l = MineAt(s); if (l == null) return "Nothing of yours lies here."; if (Inventory.Full) return "Your inventory is full: there is no room to take it back.";
            var e = l.Entry; if (!Inventory.Add(e)) return "There is no room to take it back."; _left.Remove(l); Version++; Save(); NetGame.Instance?.SendEnvelope(NetGame.Everyone, BackKind, Line(l)); bool lost = Gifts.Mine(s.maker); if (lost) Gifts.Drop(); did = true; if (One != null) One._next = 0; Inventory.TakeOut(Inventory.Count - 1, by);
            return $"You took the {e.Name} back" + (lost ? $", and {s.maker.Of} gift went with it." : ".");
        }

        // ------------------------------------------------------------------ a song for Rain, a fish for Tide

        static float _sung; static double _lastSong;
        void Said(byte who, string text, bool typed)
        {
            var net = NetGame.Instance; if (net == null || who != net.MyId || !typed || text == null) return; string t = text.ToLowerInvariant(); if (text.IndexOf('♪') < 0 && text.IndexOf('♫') < 0 && !text.Contains("🎵") && !text.Contains("🎶") && !t.Contains("la la")) return; Song();
        }
        /// <summary>A companion has sung here.</summary>
        public static void Sing() => Song();
        static void Song()
        {
            var me = Media.Radio.LocalPlayer(); if (me == null) return; var s = Near(me.transform.position, 6f, Makers.Rain) ?? Near(me.transform.position, 30f, Makers.Rain); if (s == null || !s.seat && Vector3.Distance(s.Foot, me.transform.position) > 6f || Gather.Now - _lastSong < 60) return;
            _lastSong = Gather.Now; _sung = 0; Give(s); Debug.Log($"[Shrines] {Me} sang at {s.name}");
        }
        void Listening(Vector3 me, float dt)
        {
            var net = NetGame.Instance; if (net == null || Near(me, 6f, Makers.Rain) == null) { _sung = 0; return; } _sung = net.Talking ? _sung + dt : Mathf.Max(0, _sung - dt * 0.4f); if (_sung > 7f) Song();
        }
        /// <summary>A caught fish let go into the water: at one of Tide's shrines, that is a gift.</summary>
        public static void FishBack(Vector3 at) { var s = Near(at, 60f, Makers.Tide); if (s != null) { Give(s); Debug.Log($"[Shrines] {Me} gave a fish back at {s.name}"); } }

        // ------------------------------------------------------------------ standing there

        public static Shrines One { get; private set; }
        public static void Begin(Transform under) { if (One != null || !BigLand.There) return; var g = new GameObject("Shrines"); g.transform.SetParent(under, false); One = g.AddComponent<Shrines>(); }
        readonly Dictionary<int, ShrineSpot> _here = new Dictionary<int, ShrineSpot>(); float _next, _hum; int _saidDay = int.MinValue, _shown = -1, _shownDay;
        /// <summary>The way the Deep hums, while its gift is mine and something near is not found yet.</summary>
        public static Vector3? HumAt { get; private set; }

        void Update() { using (Hitches.Took("shrines")) Every(); }
        void Every()
        {
            Listen(); Gifts.Tick(); var body = Media.Radio.LocalPlayer(); if (body == null || !Town.Town.Ready) return; var me = body.transform.position; Listening(me, Time.deltaTime);
            if (Time.unscaledTime < _next) return; _next = Time.unscaledTime + 0.4f; int today = Makers.DayNow;
            foreach (var s in All.Concat(Trees)) { float d = (s.at - me).sqrMagnitude; bool has = _here.TryGetValue(s.id, out var spot); float far = s.under ? 150f : s.seat ? 3000f : 260f, off = s.under ? 200f : s.seat ? 3400f : 320f; if (!has && d < far * far) { if (s.seat && !StreetBuilder.Known(ShrineSpot.Model(s)) && d > 400f * 400f) continue; _here[s.id] = ShrineSpot.Make(s, transform); } else if (has && d > off * off) { Destroy(spot.gameObject); _here.Remove(s.id); } }
            if (_shown != Version || _shownDay != today) { _shown = Version; _shownDay = today; foreach (var q in _here.Values) q.Lay(); }
            bool wild = BigLand.Own(me.x, me.z) < 0.3f;
            // (the day's name, told quietly as it begins to somebody who is out in the land)
            if (_saidDay != today) { bool first = _saidDay == int.MinValue; if (!first && wild && !NetGame.Headless) UI.Toasts.Say("star", $"{Makers.Today.day}: the day of {Makers.Today.name}.", "makerday"); _saidDay = today; }
            Hum(me, wild);
        }
        /// <summary>Somebody is put down near a Seat from far away: it stands there before their feet touch it (two of them are holes in the ground without it).</summary>
        public static void StandNow(Vector3 at)
        {
            if (One == null || !BigLand.There) return; foreach (var s in All) if (s.seat && !One._here.ContainsKey(s.id) && (s.at - at).sqrMagnitude < 80f * 80f) { One._here[s.id] = ShrineSpot.Make(s, One.transform); Physics.SyncTransforms(); }
        }
        void Hum(Vector3 me, bool wild)
        {
            HumAt = null; if (!wild || !Gifts.Mine(Makers.Deep)) return; Finds.Place best = null; float far = 1100f; foreach (var p in Finds.All) if (p.kind != Finds.Kind.Country && !Finds.Has(p)) { float d = new Vector2(p.at.x - me.x, p.at.z - me.z).magnitude; if (d < far) { far = d; best = p; } }
            if (best == null) return; var to = DeepDoor.Toward(best.at, me); HumAt = to; if (Time.unscaledTime < _hum) return; _hum = Time.unscaledTime + Mathf.Lerp(3.5f, 11f, far / 1100f); var way = to - me; way.y = Mathf.Clamp(way.y, -8, 8); Games.Sounds.Play("deep_hum", me + Vector3.up * 1.4f + way.normalized * 9f, Mathf.Lerp(0.55f, 0.2f, far / 1100f), 1f, 40f);
        }
    }

    /// <summary>One shrine standing there: its model, and on its shelf what has been left today.</summary>
    public sealed class ShrineSpot : MonoBehaviour, IUsable, IWorded
    {
        public Shrines.Shrine shrine; GameObject _body; Transform _shelf; readonly List<Transform> _pegs = new List<Transform>(); readonly List<GameObject> _things = new List<GameObject>(); static readonly HashSet<string> _missing = new HashSet<string>();
        public int Shown => _things.Count;

        public static ShrineSpot Make(Shrines.Shrine s, Transform under)
        {
            var go = new GameObject(s.name); go.transform.SetParent(under, false); go.transform.SetPositionAndRotation(s.at, Quaternion.Euler(0, s.yaw, 0)); var q = go.AddComponent<ShrineSpot>(); q.shrine = s; string id = Model(s);
            var on = go.transform;
            // (a Seat is as big as a house: only its shelf is a thing to use, the rest is a place one walks about in)
            if (s.seat) { q._body = new GameObject(s.name + ", itself"); q._body.transform.SetParent(under, false); q._body.transform.SetPositionAndRotation(s.at, go.transform.rotation); on = q._body.transform; if (Standing.Has(id) && SeatLand.Shelf(s.maker.id) is (Vector3 at, float wide, float deep) sh) { var box = go.AddComponent<BoxCollider>(); box.center = new Vector3(-sh.at.x, sh.at.z - 0.42f, -sh.at.y); box.size = new Vector3(sh.wide, 0.90f, sh.deep); } }
            var m = Standing.Put(id, on, s.tree ? 0.13f : s.seat ? 0.42f : 0.10f, 0.004f); if (m == null) { if (_missing.Add(id)) Debug.LogWarning("[Shrines] no model yet: " + id); return q; }
            foreach (var t in m.GetComponentsInChildren<Transform>()) if (t.name.EndsWith("at_shelf")) { if (q._shelf == null) q._shelf = t; } else if (t.name.Contains("at_sock") && q._pegs.All(p => p.name != t.name)) q._pegs.Add(t);
            if (s.under) foreach (var r in m.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; if (s.seat) SeatLife.Begin(m, s); else if (!s.tree) ShrineLife.Begin(m, s.maker.id);
            q.Lay(); return q;
        }
        void OnDestroy() { if (_body != null) Destroy(_body); }
        /// <summary>The model a shrine stands there as.</summary>
        public static string Model(Shrines.Shrine s) => s.tree ? "sock_tree" : (s.seat ? "seat_" : "shrine_") + s.maker.id;

        /// <summary>What lies there today, side by side.</summary>
        public void Lay()
        {
            foreach (var t in _things) if (t != null) Destroy(t); _things.Clear(); if (Town.Town.Blind && !Application.isBatchMode) return; var l = Shrines.At(shrine).Reverse().Take(shrine.tree ? 6 : 5).Reverse().ToList();
            for (int k = 0; k < l.Count; k++)
            {
                var e = l[k].Entry; var model = StreetBuilder.Prefab((e.id ?? "").Split('@', '#', '~')[0]); if (model == null) continue; var g = Instantiate(model, _shelf != null ? _shelf : transform); g.name = "left: " + e.Name; foreach (var c in g.GetComponentsInChildren<Collider>()) Destroy(c); foreach (var c in g.GetComponentsInChildren<Rigidbody>()) Destroy(c);
                var b = new Bounds(); bool any = false; g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.Euler(0, (k * 47) % 30 - 15, 0); foreach (var r in g.GetComponentsInChildren<Renderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); } if (!any) { Destroy(g); continue; }
                float size = Mathf.Min(1f, 0.26f / Mathf.Max(0.05f, Mathf.Max(b.size.x, b.size.y, b.size.z))); g.transform.localScale *= size; var stand = (_shelf != null ? _shelf : transform); var at = stand.position + stand.right * ((k - (l.Count - 1) * 0.5f) * 0.19f) + (_shelf != null ? Vector3.zero : Vector3.up * 1.2f);
                if (shrine.tree && _pegs.Count > 0) { var peg = _pegs[k % _pegs.Count]; g.transform.SetParent(peg, true); g.transform.position += peg.position - (stand.position + (new Vector3(b.center.x, b.max.y, b.center.z) - stand.position) * size); _things.Add(g); continue; }      // (it hangs by its top)
                g.transform.position += at - (stand.position + (new Vector3(b.center.x, b.min.y, b.center.z) - stand.position) * size); _things.Add(g);
            }
        }

        public string Word(FirstPersonController me)
        {
            var h = Hands.Instance; if (h != null && h.Held != null) return shrine.maker.takes(h.Held.catalogueId ?? "") ? shrine.tree ? "hang it on the tree" : $"leave it for {shrine.maker.name}" : "read"; return Shrines.MineAt(shrine) != null ? "take back what you left" : "read";
        }
        public void Use(FirstPersonController by)
        {
            var h = Hands.Instance; bool did; bool back = h != null && h.Held == null && Shrines.MineAt(shrine) != null; string said = back ? Shrines.TakeBack(shrine, by, out did) : Shrines.Leave(shrine, out did), cut = !back && !did && (h == null || h.Held == null) ? Telling.Words(shrine) : null;
            if (cut != null && shrine.tree) said = cut; else if (cut != null) { said = "\u201c" + cut + "\u201d\n" + said; if (!by.aiDriven && Telling.Read(shrine)) { var (have, all) = Telling.Count(); said += $" (The Telling, in Help: {have} of {all}.)"; } } by.LastUseSaid = said;
            if (by.aiDriven || did && h != null && h.Held == null) return; UI.Toasts.Tell("star", Gifts.Cap(shrine.name), said, "shrine", 7f); Finds.Came(shrine.name);
        }
    }
}
