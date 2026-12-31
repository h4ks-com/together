using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>
    /// Picking what grows and lies out in the land (Wild says what is where). The pick-up control takes it, as it takes
    /// anything; it is then a real thing in your hand like any other. What has been picked grows back in its own time: the
    /// bush stands there bare, then small fruit, then ripe. The one whose world it is keeps the book of what has been picked
    /// and when (wild.json), so it is the same for everybody there and goes on growing while the game is closed. And what was
    /// picked out here and then left lying about tidies itself away after a while when nobody is near: never what was
    /// bought, made or given, and nothing in a house, on anybody's own ground, or set down on something.
    /// </summary>
    [DefaultExecutionOrder(9002)]
    public sealed class Gather : MonoBehaviour
    {
        public static Gather One { get; private set; }
        public static void Begin(Transform under) { if (One != null || !BigLand.There) return; var go = new GameObject("Things to pick"); go.transform.SetParent(under, false); One = go.AddComponent<Gather>(); }

        const float Reach = 46f, LieReach = 34f, HandReach = 3.0f;

        /// <summary>What a sort looks like: what stays when it is picked, and what goes.</summary>
        sealed class Look { public Mesh stay, ripe; public GameObject lies; public Vector4 ball; public MaterialPropertyBlock near; public readonly List<Matrix4x4> a = new List<Matrix4x4>(), b = new List<Matrix4x4>(); }
        Look[] _looks; Material _mat; MaterialPropertyBlock _lit; readonly Matrix4x4[] _some = new Matrix4x4[500];
        readonly List<Wild.Spot> _near = new List<Wild.Spot>(); readonly Dictionary<int, GameObject> _lying = new Dictionary<int, GameObject>(); Vector3 _eye = Vector3.one * 1e7f; float _next; int _bookSeen;

        System.Collections.IEnumerator Start()
        {
            var here = new bool[Wild.All.Count]; _looks = new Look[here.Length];
            for (int k = 0; k < here.Length; k++)
            {
                var s = Wild.All[k]; var item = StreetBuilder.Prefab(s.item); if (item == null || s.look != null && StreetBuilder.Prefab(s.look) == null) continue; here[k] = true; var l = _looks[k] = new Look();
                if (s.Lies) { l.lies = item; var b = Measure(item); l.ball = new Vector4(b.center.x, b.center.y, b.center.z, Mathf.Clamp(b.extents.magnitude, 0.09f, 0.4f)); }
                else
                {
                    l.stay = Forest.Shape(s.look, false); l.ripe = Forest.Shape(s.look, true); if (l.ripe == null) { Debug.LogWarning($"[Gather] {s.look} has nothing on it to pick"); here[k] = false; continue; }
                    var b = l.ripe.bounds; l.ball = new Vector4(b.center.x, b.center.y, b.center.z, Mathf.Clamp(b.extents.magnitude, 0.12f, 0.5f)); float tall = l.stay != null ? l.stay.bounds.max.y : b.max.y;
                    l.near = new MaterialPropertyBlock(); l.near.SetVector("_Band", new Vector4(-2, -1, Reach - 5, Reach - 1)); l.near.SetFloat("_Sway", Mathf.Clamp(tall * 0.03f, 0f, 0.05f)); l.near.SetColor("_Lit", Color.clear);
                }
                if (!Town.Town.Blind && k % 4 == 3) yield return null;
            }
            Wild.Here = here; if (!Town.Town.Blind) { _mat = Town.Town.Instanced("Shaders/FloraInstanced", "Shaders/Flora"); _mat.name = "things to pick"; _lit = new MaterialPropertyBlock(); }
            Debug.Log($"[Gather] {here.Count(h => h)} of {here.Length} sorts of things to pick are in this build");
        }
        static Bounds Measure(GameObject prefab)
        {
            bool any = false; var b = new Bounds(); var root = prefab.transform.worldToLocalMatrix;
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>()) { if (mf.sharedMesh == null) continue; var m = root * mf.transform.localToWorldMatrix; var q = mf.sharedMesh.bounds; for (int i = 0; i < 8; i++) { var c = m.MultiplyPoint3x4(q.center + Vector3.Scale(q.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))); if (!any) { b = new Bounds(c, Vector3.zero); any = true; } else b.Encapsulate(c); } }
            return b;
        }

        // ------------------------------------------------------------------ the book of what has been picked

        static readonly Dictionary<int, double> _mine = new Dictionary<int, double>(), _theirs = new Dictionary<int, double>(); static bool _read; static float _saveAt = -1;
        static bool Guest => NetGame.Instance != null && NetGame.Instance.InRoom && !NetGame.Instance.IsHost;
        static Dictionary<int, double> Book { get { if (Guest) return _theirs; Read(); return _mine; } }
        /// <summary>For tests: this many seconds later than it is.</summary>
        public static double Skew; static bool _testing;
        /// <summary>For tests: nothing has been picked, and nothing is written down.</summary>
        public static void TestFresh() { _testing = true; _read = true; _mine.Clear(); _theirs.Clear(); Version++; }
        public static double Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0 + Skew;
        /// <summary>Goes up when something is picked or the book comes.</summary>
        public static int Version { get; private set; }
        const double Day = 3600;
        static string FilePath => Path.Combine(Application.persistentDataPath, "wild.json"); static bool Kept => !_testing && !Application.isBatchMode && HouseLayout.SaveEnabled;

        static void Read()
        {
            if (_read) return; _read = true; if (!Kept) return;
            try { if (File.Exists(FilePath)) { var all = JObject.Parse(File.ReadAllText(FilePath)); foreach (var p in ((JObject)all["picked"]).Properties()) _mine[int.Parse(p.Name)] = (double)p.Value; if (all["lost"] is JArray l) { _lost.Clear(); _lost.AddRange(l.Select(q => (string)q)); } } } catch (Exception e) { Debug.LogWarning("[Gather] couldn't read what was picked: " + e.Message); }
        }
        static void Save()
        {
            if (!Kept) return; Old(_mine);
            try { var o = new JObject(); foreach (var kv in _mine) o[kv.Key.ToString()] = Math.Round(kv.Value); string tmp = FilePath + ".new"; File.WriteAllText(tmp, new JObject { ["picked"] = o, ["lost"] = new JArray(_lost) }.ToString(Newtonsoft.Json.Formatting.None)); if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath); }
            catch (Exception e) { Debug.LogWarning("[Gather] couldn't write down what was picked: " + e.Message); }
        }
        static Wild.Sort SortOf(int id) { int k = id / 512 % 128; return k < Wild.All.Count ? Wild.All[k] : null; }
        /// <summary>What has grown back is not in the book any more.</summary>
        static void Old(Dictionary<int, double> book) { foreach (int id in book.Where(kv => SortOf(kv.Key) is var s && (s == null || Now - kv.Value > s.days * Day)).Select(kv => kv.Key).ToList()) book.Remove(id); }

        /// <summary>How far it has grown back: 1 ripe, 0 just picked.</summary>
        public static float Grown(in Wild.Spot s) => !Book.TryGetValue(s.id, out double when) ? 1f : Mathf.Clamp01((float)((Now - when) / (s.Sort.days * Day)));
        public static bool Ripe(in Wild.Spot s) => Grown(s) >= 1f;
        /// <summary>For the tests: this one is written down as picked.</summary>
        public static bool BookHas(int id) => Book.ContainsKey(id);

        static void Mark(int id, double when) { Book[id] = when; Version++; if (!Guest) _saveAt = Time.unscaledTime + 2f; }

        // ------------------------------------------------------------------ told to the others

        const string PickedKind = "wild.pick", AskKind = "wild.ask", BookKind = "wild.book", NoKind = "wild.no", LostKind = "wild.lost", BackKind = "wild.back";
        NetGame _heard; bool _wasGuest, _has; float _askAt;
        void Listen()
        {
            var net = NetGame.Instance; if (net != null && net != _heard) { _heard = net; net.EnvelopeReceived += Heard; }
            bool guest = Guest; if (guest != _wasGuest) { _wasGuest = guest; _has = false; _askAt = 0; if (guest) _theirs.Clear(); Version++; }
            if (guest && !_has && Time.unscaledTime > _askAt) { _askAt = Time.unscaledTime + 5f; net.SendEnvelope(RelayProtocol.HostId, AskKind, ""); }
        }
        void Heard(byte from, string kind, string head, byte[] data)
        {
            var net = NetGame.Instance; if (net == null || from == net.MyId) return;
            switch (kind)
            {
                case PickedKind:
                {
                    var p = (head ?? "").Split(' '); if (p.Length < 2 || !int.TryParse(p[0], out int id) || SortOf(id) == null) return; string key = p[1];
                    if (net.IsHost && Book.TryGetValue(id, out double when) && Now - when < SortOf(id).days * Day)
                    {
                        // (two hands at once: whoever's word came first has it)
                        var s = HouseLayout.Current(key); if (s.present) { s.present = false; HouseLayout.ApplyBy(HouseLayout.Nobody, s, true); } net.SendEnvelope(from, NoKind, key); return;
                    }
                    Mark(id, Now); break;
                }
                case LostKind:
                {
                    var q = (head ?? "").Split(' ').Select(v => float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float f) ? f : float.NaN).ToArray(); if (!net.IsHost || q.Length != 4 || q.Any(float.IsNaN)) return;
                    var (id, left) = HandOut(new Vector3(q[0], q[1], q[2]), q[3]); net.SendEnvelope(from, BackKind, left + " " + id); break;
                }
                case BackKind: { var q = (head ?? "").Split(new[] { ' ' }, 2); if (from == RelayProtocol.HostId && q.Length == 2 && int.TryParse(q[0], out int left)) Back?.Invoke(q[1], left); break; }
                case AskKind:
                    if (!net.IsHost) return; Read(); Old(_mine);
                    using (var m = new MemoryStream()) { using (var w = new BinaryWriter(m)) foreach (var kv in _mine) { w.Write(kv.Key); w.Write((float)(Now - kv.Value)); } net.SendEnvelope(from, BookKind, "", m.ToArray()); } break;
                case BookKind:
                    if (from != RelayProtocol.HostId || !Guest) return; for (int k = 0; data != null && k + 8 <= data.Length; k += 8) _theirs[BitConverter.ToInt32(data, k)] = Now - BitConverter.ToSingle(data, k + 4); _has = true; Version++; break;
                case NoKind:
                    if (from == RelayProtocol.HostId) UI.Toasts.Say("hand", "Somebody else had it first.", "wild"); break;
            }
        }

        // ------------------------------------------------------------------ picking

        /// <summary>The middle of what there is to take hold of, and how big a ball it fits in.</summary>
        internal static Vector3 Middle(in Wild.Spot s, out float round)
        {
            var l = One._looks[s.sort]; round = l.ball.w * s.size; return s.at + Quaternion.Euler(0, s.yaw, 0) * ((Vector3)l.ball * s.size);
        }
        /// <summary>What is ripe on the line somebody looks along, nearer than whatever else is in the way (null: nothing).</summary>
        public static Wild.Spot? Pointed(Vector3 from, Vector3 dir, Vector3 eye, float nearer)
        {
            if (One == null || One._looks == null || Wild.Here == null) return null; Wild.Spot? best = null; float d0 = 1e9f;
            foreach (var s in One._near)
            {
                if ((s.at - eye).sqrMagnitude > 16f) continue; var mid = Middle(s, out float r); if ((mid - eye).magnitude > HandReach + r) continue; var to = mid - from; float along = Vector3.Dot(to, dir); if (along < 0.1f || along > nearer + r + 0.12f) continue;
                float off = (to - dir * along).magnitude; if (off > Mathf.Max(r, 0.11f)) continue; float d = along + off * 2f; if (d < d0 && Ripe(s)) { d0 = d; best = s; }
            }
            return best;
        }
        /// <summary>What the pointer says for it.</summary>
        public static string Word(in Wild.Spot s) => (s.Sort.Lies ? "take " : "pick ") + s.Sort.name;
        /// <summary>The one the pointer is on (it is lit a little).</summary>
        public static Wild.Spot? Aimed;

        /// <summary>Picks it: a real thing where it hung or lay (or on the ground beside it), known to everybody. Null: it is not ripe, or can't be.</summary>
        public static Placed Pick(in Wild.Spot s, bool onGround = false)
        {
            if (One == null || !Ripe(s)) return null; var sort = s.Sort; string key = HouseLayout.NewKey(true); var rot = Quaternion.Euler(0, s.yaw, 0); var at = s.at;
            if (!sort.Lies) { at = Middle(s, out _); if (onGround) at = new Vector3(at.x, Ground.Field.At(at.x, at.z) + 0.01f, at.z); }
            var st = new HouseLayout.State { key = key, id = sort.item, present = true, pos = at, rot = rot }; var net = NetGame.Instance; Mark(s.id, Now);
            if (net != null) net.SendHandPlace(st); else HouseLayout.Apply(st, true); if (net != null && net.InRoom) net.SendEnvelope(NetGame.Everyone, PickedKind, s.id + " " + key);
            Games.Sounds.Play(sort.Lies ? "tap" : "rustle", at, 0.35f, sort.Lies ? 1.3f : 1.15f); One._next = 0;
            if (!NetGame.Headless && !Application.isBatchMode) UI.Hints.Once("wild", sort.Lies ? "Found out in the land" : "Picked out in the land", "Take what you like: it comes back by itself in a day or a few. Eat it, cook with it, keep it, give it to somebody. What you leave lying about out here tidies itself away.", "gather", 9f);
            // (with Rain's gift it comes double: the second goes straight into the inventory)
            if (Gifts.Mine(Makers.Rain) && Player.Inventory.Add(new Player.Inventory.Entry { id = sort.item, key = "", label = "", wild = true })) UI.Toasts.Say("hand", $"Rain's gift: as much again of the {sort.name}, in your inventory.", "raingift");
            Debug.Log($"[Gather] picked {sort.name} ({key})"); return Placed.All.TryGetValue(key, out var p) ? p : null;
        }

        /// <summary>The nearest ripe one of a sort (or of any).</summary>
        public static Wild.Spot? Nearest(Vector3 from, Wild.Sort sort, float reach)
        {
            Wild.Spot? best = null; float d0 = reach; if (Wild.Here == null) return null;
            for (float r = Mathf.Min(40, reach); ; r = Mathf.Min(r * 2f, reach)) { foreach (var s in Wild.Near(from, r)) { if (sort != null && s.sort != sort.index) continue; float d = (s.at - from).magnitude; if (d < d0 && Ripe(s)) { d0 = d; best = s; } } if (best != null || r >= reach) return best; }
        }
        /// <summary>What there is to pick round a spot, in words, the nearest first (null: nothing).</summary>
        public static string About(Vector3 at, float reach = 45f, int most = 6)
        {
            if (Wild.Here == null || !BigLand.There) return null; var l = Wild.Near(at, reach).Where(s => Ripe(s)).GroupBy(s => s.sort).Select(g => (g.First().Sort.name, d: g.Min(s => (s.at - at).magnitude))).OrderBy(g => g.d).Take(most).Select(g => $"{g.name} ({g.d:0} m)").ToList();
            return l.Count == 0 ? null : string.Join(", ", l);
        }

        // ------------------------------------------------------------------ to be seen

        void LateUpdate() { using (Hitches.Took("things to gather")) After(); }
        void After()
        {
            Listen(); if (_saveAt > 0 && Time.unscaledTime > _saveAt) { _saveAt = -1; Save(); } Tidy();
            if (Wild.Here == null || !Ground.HasBig || Ground.Field == null) return; var me = Media.Radio.LocalPlayer(); var eye = Town.Town.Blind ? me != null ? me.transform.position : Vector3.one * 1e7f : Fly.Drone.Eye;
            if ((eye - _eye).sqrMagnitude > 4f || Time.unscaledTime > _next || _bookSeen != Version) Look2(eye);
            if (Town.Town.Blind || _mat == null) return; var rp = new RenderParams(_mat) { worldBounds = new Bounds(eye, Vector3.one * 140f), shadowCastingMode = ShadowCastingMode.On, receiveShadows = true };
            for (int k = 0; k < _looks.Length; k++)
            {
                var l = _looks[k]; if (l == null || l.lies != null) continue; rp.matProps = l.near; Many(rp, l.stay, l.a); Many(rp, l.ripe, l.b);
            }
            // (the one the pointer is on, lit a little: drawn once more, brighter, a hair larger)
            if (Aimed is Wild.Spot on && _looks[on.sort] is Look q && q.lies == null && Ripe(on)) { _lit.SetVector("_Band", new Vector4(-2, -1, 90, 91)); _lit.SetFloat("_Sway", q.near.GetFloat("_Sway")); _lit.SetColor("_Lit", new Color(0.30f, 0.14f, 0.22f)); rp.matProps = _lit; rp.shadowCastingMode = ShadowCastingMode.Off; _some[0] = Matrix4x4.TRS(on.at, Quaternion.Euler(0, on.yaw, 0), Vector3.one * (on.size * 1.004f)); Graphics.RenderMeshInstanced(rp, q.ripe, 0, _some, 1); }
        }
        void Many(RenderParams rp, Mesh m, List<Matrix4x4> l) { if (m == null) return; for (int k = 0; k < l.Count; k += 500) { int n = Mathf.Min(500, l.Count - k); l.CopyTo(k, _some, 0, n); Graphics.RenderMeshInstanced(rp, m, 0, _some, n); } }

        static readonly List<int> _gone = new List<int>(); readonly HashSet<int> _keep = new HashSet<int>();
        void Look2(Vector3 eye)
        {
            _eye = eye; _next = Time.unscaledTime + 1.0f; _bookSeen = Version; _near.Clear(); _keep.Clear(); foreach (var l in _looks) if (l != null) { l.a.Clear(); l.b.Clear(); } bool blind = Town.Town.Blind; float reach = blind ? 6f : Reach; int coming = 0;
            int i0 = Flora.CellX(eye.x - reach), i1 = Flora.CellX(eye.x + reach), j0 = Flora.CellZ(eye.z - reach), j1 = Flora.CellZ(eye.z + reach); Wild.Trim(eye); float high = eye.y - Ground.Field.At(eye.x, eye.z);
            if (high < Reach) for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) foreach (var s in Wild.In(i, j))
            {
                float d2 = (s.at - eye).sqrMagnitude; if (d2 > Reach * Reach) continue; var l = _looks[s.sort]; if (l == null) continue; _near.Add(s); if (blind) continue; float f = Grown(s);
                if (l.lies != null)
                {
                    if (f < 1 || d2 > LieReach * LieReach) continue; _keep.Add(s.id); if (!_lying.TryGetValue(s.id, out var go) || go == null) { go = _lying[s.id] = Lay(s, l); coming++; }
                    // (from a little way off it comes up small, so nothing pops in)
                    float k = Mathf.Clamp01((LieReach - Mathf.Sqrt(d2)) / 7f); go.transform.localScale = Vector3.one * Mathf.Max(0.05f, k); continue;
                }
                var m = Matrix4x4.TRS(s.at, Quaternion.Euler(0, s.yaw, 0), Vector3.one * s.size); l.a.Add(m); if (f >= 1f) l.b.Add(m);
                else if (f > 0.45f && l.ripe != null) { float g = Mathf.Lerp(0.25f, 0.9f, (f - 0.45f) / 0.55f); var c = (Vector3)l.ball; l.b.Add(m * Matrix4x4.Translate(c) * Matrix4x4.Scale(new Vector3(1, g, 1)) * Matrix4x4.Translate(-c)); }
            }
            _gone.Clear(); foreach (var kv in _lying) if (!_keep.Contains(kv.Key)) _gone.Add(kv.Key); foreach (int id in _gone) { if (_lying[id] != null) Destroy(_lying[id]); _lying.Remove(id); } if (coming > 0 || _near.Count > 0) _next = Time.unscaledTime + 0.4f;
        }
        GameObject Lay(in Wild.Spot s, Look l)
        {
            var go = Instantiate(l.lies, transform); go.name = "Lying " + s.Sort.item; foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c); foreach (var c in go.GetComponentsInChildren<MonoBehaviour>()) Destroy(c);
            // (small things lie as the ground does)
            float e = 0.15f; var F = Ground.Field; var n = new Vector3(F.At(s.at.x - e, s.at.z) - F.At(s.at.x + e, s.at.z), 2 * e, F.At(s.at.x, s.at.z - e) - F.At(s.at.x, s.at.z + e)).normalized; go.transform.SetPositionAndRotation(s.at, Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0, s.yaw, 0)); return go;
        }

        /// <summary>For Hands: the renderers of the one the pointer is on, when it simply lies there.</summary>
        public static GameObject LyingOne(in Wild.Spot s) => One != null && One._lying.TryGetValue(s.id, out var go) ? go : null;

        // ------------------------------------------------------------------ what is left lying about

        /// <summary>How long it may lie about, in seconds; sooner when there is a great deal of it.</summary>
        public static float StayFor = 900f; public const int Plenty = 80;
        sealed class Lies { public Vector3 at; public float since; }
        readonly Dictionary<string, Lies> _left = new Dictionary<string, Lies>(); float _tidyNext;
        /// <summary>Was it picked in the wild? (Its key says so, for as long as it is that thing.)</summary>
        public static bool WildKey(string key) => key != null && key.StartsWith(HouseLayout.WildMark);

        void Tidy()
        {
            if (Time.unscaledTime < _tidyNext || Guest) return; _tidyNext = Time.unscaledTime + (StayFor < 60 ? 1f : 10f); var net = NetGame.Instance; float now = Time.unscaledTime; List<Placed> loose = null;
            foreach (var kv in Placed.All) if (WildKey(kv.Key) && kv.Value != null) (loose ??= new List<Placed>()).Add(kv.Value); if (loose == null) { if (_left.Count > 0) _left.Clear(); return; }
            foreach (var k in _left.Keys.Where(k => !Placed.All.ContainsKey(k)).ToList()) _left.Remove(k); List<Vector3> feet = null; var old = new List<(float age, Placed p)>();
            foreach (var p in loose)
            {
                var at = p.transform.position; if (!_left.TryGetValue(p.key, out var l)) { _left[p.key] = new Lies { at = at, since = now }; continue; }
                if ((l.at - at).sqrMagnitude > 0.0025f || net != null && net.HeldByOther(p.key) || Player.Hands.Instance != null && Player.Hands.Instance.Held == p || Meant(p, at)) { l.at = at; l.since = now; continue; }
                old.Add((now - l.since, p));
            }
            float stay = old.Count > Plenty ? StayFor * 0.2f : StayFor;
            foreach (var (age, p) in old.OrderByDescending(q => q.age))
            {
                if (age < stay) break; if (feet == null) { feet = new List<Vector3>(); People(feet); } var at = p.transform.position; if (feet.Any(f => (f - at).sqrMagnitude < 28f * 28f)) continue;
                var s = HouseLayout.Current(p.key); s.present = false; HouseLayout.ApplyBy(HouseLayout.Nobody, s, true); Lose(s.id); Tidied++; Debug.Log($"[Gather] tidied away: {s.id} ({s.key}), left lying for {age:0} s");
            }
        }
        public static int Tidied { get; private set; }
        /// <summary>What was tidied away waits at a counter, the longest there first. Whoever has the room keeps the list; a guest asks.</summary>
        static readonly List<string> _lost = new List<string>();
        /// <summary>The answer to AskBack: what lies there now ("": nothing waits), and how much more there is.</summary>
        public static event Action<string, int> Back;
        public static void Lose(string id) { _lost.Add(id); if (_lost.Count > 60) _lost.RemoveAt(0); _saveAt = Time.unscaledTime + 2f; }
        public static void AskBack(Vector3 at, float yaw)
        {
            if (Guest) { NetGame.Instance.SendEnvelope(RelayProtocol.HostId, LostKind, string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.###} {1:0.###} {2:0.###} {3:0.#}", at.x, at.y, at.z, yaw)); return; }
            var (id, left) = HandOut(at, yaw); Back?.Invoke(id, left);
        }
        static (string, int) HandOut(Vector3 at, float yaw)
        {
            if (_lost.Count == 0) return ("", 0); string id = _lost[0]; _lost.RemoveAt(0); _saveAt = Time.unscaledTime + 2f;
            var st = new HouseLayout.State { key = HouseLayout.NewKey(true), id = id, present = true, pos = at, rot = Quaternion.Euler(0, yaw, 0) }; var net = NetGame.Instance; if (net != null) net.SendHandPlace(st); else HouseLayout.Apply(st, true); return (id, _lost.Count);
        }
        static void People(List<Vector3> into)
        {
            var me = Media.Radio.LocalPlayer(); if (me != null && !NetGame.Headless) into.Add(me.transform.position); foreach (var r in FindObjectsByType<RemotePlayer>(FindObjectsSortMode.None)) into.Add(r.transform.position);
        }
        /// <summary>Somebody means it to be there: on their own ground, under a roof, on or in something.</summary>
        static bool Meant(Placed p, Vector3 at)
        {
            if (Street.PlotAt(at) != null) return true; var mid = p.Bounds.center;
            foreach (var h in Physics.RaycastAll(mid + Vector3.up * 0.1f, Vector3.down, 0.6f + p.Bounds.extents.y, ~0, QueryTriggerInteraction.Ignore)) { var on = h.collider.GetComponentInParent<Placed>(); if (on != null && on != p && !WildKey(on.key)) return true; }
            foreach (var h in Physics.RaycastAll(mid + Vector3.up * 0.1f, Vector3.up, 9f, ~0, QueryTriggerInteraction.Ignore)) if (h.collider.GetComponentInParent<Placed>() != p && h.collider.name != "Wild tree" && h.collider.name != "Wild rock" && !Ground.Is(h.collider) && h.collider.GetComponentInParent<RemotePlayer>() == null && h.collider.GetComponentInParent<Player.FirstPersonController>() == null) return true;
            return false;
        }
        /// <summary>For the tests.</summary>
        public string Shown() => $"{_near.Count} to pick within {Reach:0} m, {_lying.Count} lying; {Book.Count} in the book";
        void OnDestroy() { if (One == this) One = null; if (_heard != null) _heard.EnvelopeReceived -= Heard; }
    }
}
