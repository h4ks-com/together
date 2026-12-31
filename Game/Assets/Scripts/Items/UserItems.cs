using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Together.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.Items
{
    /// <summary>
    /// Things people make themselves (in Blender, with the Together items add-on: Tools/blender_addon) and drop into
    /// the Items folder beside the game, while it runs. Each is one .glb file, known by a hash of its bytes:
    /// its catalogue id is "item:&lt;hash&gt;~&lt;w&gt;x&lt;h&gt;x&lt;d&gt;" (its size in centimetres, so a game that hasn't got the file yet
    /// can stand a crate of the right size in its place), with "@colour" and "#photo=" as for anything else.
    ///
    /// The file's marks become the game's own features through the code the catalogue already uses: its screen
    /// material is called tv_screen (Media/ScreenMirror), its mirror glass mirror (World/Mirrors), its picture
    /// photo_slot (Phone/PhotoPrints), its glowing parts lamp_* (Games/Glow), its moving parts and spaces are named as
    /// Art/catalogue_gen/cat_kit.py names them (Build/Openable), its seat and grip are empties '__at_seat' and
    /// '__at_grip' (World/Seats, Player/Hands). Friends in the room are sent the file when they need it (ItemShare).
    /// </summary>
    public class UserItems : MonoBehaviour
    {
        public const string Prefix = "item:";
        public const string OwnCategory = "your own";

        public class Entry
        {
            public string hash, path, fileName;
            public bool own;                         // in my Items folder (else: received from someone, in the cache)
            public GlbCheck.Facts facts;
            public GameObject template;              // loaded and ready to copy (inactive, kept for the session)
            public bool loading, failed;
            public Texture2D thumb;
            public Bounds bounds;                    // in its own space
            public string Id => Prefix + hash + "~" + Cm(facts.size != Vector3.zero ? facts.size : bounds.size);      // (the same in every game, loaded or not)
        }

        static UserItems _i;
        static readonly Dictionary<string, Entry> ByHash = new Dictionary<string, Entry>();
        static readonly Dictionary<string, string> _seen = new Dictionary<string, string>();      // file path: "length|time|hash or why"
        static readonly Dictionary<string, List<GameObject>> Waiting = new Dictionary<string, List<GameObject>>();
        static readonly HashSet<Material> RecolourMats = new HashSet<Material>();
        static float _scanAt;

        /// <summary>The list of things changed (one added, loaded or gone): build mode's drawer fills again.</summary>
        public static event Action Changed;
        /// <summary>A file was refused: (its file name or hash, why). Tests and build mode read it.</summary>
        public static event Action<string, string> Refused;

        public static string Folder { get; private set; }
        public static string CacheFolder { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void AheadOfBoot() => Together.GameScene.WhenIn(Boot);
        static void Boot()
        {
            if (_i != null) return;
            var go = new GameObject("Items");
            DontDestroyOnLoad(go);
            _i = go.AddComponent<UserItems>();
            // a test copy keeps to folders of its own (-tg-items, -tg-itemscache), never the player's
            Folder = Arg("-tg-items") ?? Path.Combine(Together.Platform.GameFolder, "Items");
            CacheFolder = Arg("-tg-itemscache") ?? Path.Combine(Application.persistentDataPath, "items");
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-itemstest") >= 0) go.AddComponent<ItemsTest>();
            SayWhereIAm();
            Scan();
        }

        /// <summary>Leaves a note of where this game is, so the Blender add-on finds it without being told (test copies don't).</summary>
        static void SayWhereIAm()
        {
            if (Application.isEditor || Environment.GetCommandLineArgs().Any(a => a.StartsWith("-tg-", StringComparison.Ordinal))) return;
            try { File.WriteAllText(Path.Combine(Application.persistentDataPath, "game_folder.txt"), Path.GetFullPath(Together.Platform.GameFolder)); }
            catch (Exception e) { Debug.LogWarning("[Items] couldn't leave a note of where the game is: " + e.Message); }
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        void Update()
        {
            using var tookHere = Hitches.Took("own items");
            ItemShare.Tick();
            if (Time.unscaledTime >= _scanAt)
            {
                _scanAt = Time.unscaledTime + 2f;
                Scan();
                // stand-ins still waiting for a file nobody has sent: ask again (ItemShare waits between asks)
                foreach (var kv in Waiting)
                    if (!ByHash.ContainsKey(kv.Key) && kv.Value.Exists(g => g != null)) ItemShare.Want(kv.Key);
            }
        }

        // ---------------------------------------------------------------- ids

        public static bool Is(string catalogueId) => catalogueId != null && catalogueId.StartsWith(Prefix, StringComparison.Ordinal);

        static string Cm(Vector3 metres) => $"{Mathf.Clamp(Mathf.RoundToInt(metres.x * 100), 1, 2000)}x{Mathf.Clamp(Mathf.RoundToInt(metres.y * 100), 1, 2000)}x{Mathf.Clamp(Mathf.RoundToInt(metres.z * 100), 1, 2000)}";

        public static bool IsHash(string h)
        {
            if (h == null || h.Length != 40) return false;
            foreach (char c in h) if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
            return true;
        }

        public static string Hash(byte[] bytes)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").Substring(0, 40).ToLowerInvariant();
        }

        /// <summary>Takes an id apart: the file's hash, the size it says, and its colour and photo (null if none).</summary>
        public static bool Parse(string id, out string hash, out Vector3 size, out string colour, out string photo)
        {
            hash = colour = null; size = new Vector3(0.5f, 0.5f, 0.5f);
            string rest = Together.Phone.PhotoPrints.Split(id ?? "", out photo);
            int at = rest.IndexOf('@');
            if (at >= 0) { colour = rest.Substring(at + 1); rest = rest.Substring(0, at); }
            if (!rest.StartsWith(Prefix, StringComparison.Ordinal)) return false;
            rest = rest.Substring(Prefix.Length);
            int tilde = rest.IndexOf('~');
            hash = tilde >= 0 ? rest.Substring(0, tilde) : rest;
            if (tilde >= 0)
            {
                var p = rest.Substring(tilde + 1).Split('x');
                if (p.Length == 3 && int.TryParse(p[0], out int w) && int.TryParse(p[1], out int h) && int.TryParse(p[2], out int d))
                    size = new Vector3(Mathf.Clamp(w, 5, 600), Mathf.Clamp(h, 5, 400), Mathf.Clamp(d, 5, 600)) / 100f;
            }
            return IsHash(hash);
        }

        public static Entry Find(string id) => Parse(id, out var h, out _, out _, out _) && ByHash.TryGetValue(h, out var e) ? e : null;
        public static Entry ByHashOf(string hash) => hash != null && ByHash.TryGetValue(hash, out var e) ? e : null;

        /// <summary>Everything that can be placed now (loaded, or loading), for build mode's drawer.</summary>
        public static IEnumerable<Entry> Listed => ByHash.Values.Where(e => !e.failed).OrderBy(e => e.facts.name);

        public static string Label(string id)
        {
            var e = Find(id);
            return e != null ? e.facts.name : "something on its way";
        }

        public static string CategoryOf(Entry e) => e.facts.category == "your own" ? OwnCategory : e.facts.category;
        public static string Placement(string id) => Find(id)?.facts.placement ?? "floor";
        public static bool IsSeat(string id) { var e = Find(id); return e != null && (e.facts.seats > 0 || e.facts.category == "seating"); }
        public static bool CanRecolour(string id) { var e = Find(id); return e != null && e.facts.recolour.Count > 0; }
        public static Texture Thumb(string id) => Find(id)?.thumb;

        /// <summary>Where a hand holds a thing, if its model says ('__at_grip'): world position.</summary>
        public static Vector3? Grip(Placed p)
        {
            if (p == null) return null;
            foreach (var t in p.GetComponentsInChildren<Transform>())
                if (t.name.EndsWith("__at_grip", StringComparison.Ordinal)) return t.position;
            return null;
        }

        /// <summary>Where to sit on one, if its maker marked seats ('__at_seat'): the mark nearest where they looked, on
        /// the seat's surface, facing the way the mark faces.</summary>
        public static bool SeatMark(Placed p, Vector3 looked, out Vector3 point, out float yaw)
        {
            point = looked; yaw = 0f;
            if (p == null || !Is(p.catalogueId)) return false;
            Transform best = null;
            foreach (var t in p.GetComponentsInChildren<Transform>())
                if (t.name.Contains("__at_seat") && (best == null || (t.position - looked).sqrMagnitude < (best.position - looked).sqrMagnitude)) best = t;
            if (best == null) return false;
            point = best.position;
            var f = Vector3.ProjectOnPlane(best.forward, Vector3.up);
            if (f.sqrMagnitude < 1e-4f) f = p.transform.forward;
            yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            return true;
        }

        /// <summary>Opens the Items folder on the computer, to drop files in.</summary>
        public static void OpenFolder()
        {
            try { Directory.CreateDirectory(Folder); } catch (Exception) { }
            Application.OpenURL("file:///" + Folder.Replace('\\', '/'));
        }

        // ---------------------------------------------------------------- adding one by choosing its file

        static bool _picking;

        /// <summary>Asks for a .glb file with the computer's own "open" window and adds it. added: called once the thing
        /// is loaded and can be placed. What went wrong, if anything did, is said on a card.</summary>
        public static void Pick(Action<Entry> added)
        {
            if (_picking || _i == null) return;
            _i.StartCoroutine(_i.Picking(added));
        }

        System.Collections.IEnumerator Picking(Action<Entry> added)
        {
            _picking = true;
            string start = PlayerPrefs.GetString("items.from", "");
            if (start == "" || !Directory.Exists(start)) start = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            Together.UI.FilePicker.Owner = !Together.Platform.IsWindows ? IntPtr.Zero : Together.UI.FilePicker.GameWindow();
            string picked = null;
            bool done = false;
            // on its own thread: the game (and everyone's connection) carries on behind it
            var th = new Thread(() =>
            {
                string got = null;
                try { got = Together.Platform.PickFile("Choose a thing to add to the game", "3D models (.glb)\0*.glb\0\0", "glb", start); }
                catch (Exception) { }
                picked = got; Volatile.Write(ref done, true);
            }) { IsBackground = true };
            if (Together.Platform.IsWindows) th.SetApartmentState(ApartmentState.STA);
            th.Start();
            while (!Volatile.Read(ref done)) yield return null;
            _picking = false;
            if (string.IsNullOrEmpty(picked)) yield break;
            string from = null;
            try { from = Path.GetDirectoryName(picked); } catch (Exception) { }
            if (!string.IsNullOrEmpty(from)) PlayerPrefs.SetString("items.from", from);
            yield return Adding(picked, added);
        }

        /// <summary>Adds a file and waits for it to load, then says how it went.</summary>
        public static System.Collections.IEnumerator Adding(string path, Action<Entry> added)
        {
            string name = GlbCheck.Clean(Path.GetFileName(path), 80);
            if (!Add(path, out var e, out string why)) { Together.UI.Toasts.Tell("box", "Can't use " + name, char.ToUpper(why[0]) + why.Substring(1) + ".", "items", 10f); yield break; }
            float until = Time.unscaledTime + 30f;
            while (e.template == null && !e.failed && Time.unscaledTime < until) yield return null;
            if (e.template == null) { Together.UI.Toasts.Tell("box", "Can't use " + name, "The model didn't load.", "items", 10f); yield break; }
            string cat = CategoryOf(e);
            Together.UI.Toasts.Tell("box", e.facts.name + " is in the game", "Click to set it down. It is under Your own" + (cat != OwnCategory ? " and " + char.ToUpper(cat[0]) + cat.Substring(1) : "") + " from now on.", "items", 8f);
            added?.Invoke(e);
        }

        /// <summary>Copies a file into the Items folder, if the game can use it. A file already there is never written
        /// over: the same thing again is the one already there, a different one by the same name gets a number.</summary>
        public static bool Add(string path, out Entry entry, out string why)
        {
            entry = null;
            byte[] bytes;
            try
            {
                if (new FileInfo(path).Length > GlbCheck.MaxBytes) { why = $"it is {new FileInfo(path).Length / (1024 * 1024)} MB (at most {GlbCheck.MaxBytes / (1024 * 1024)} MB)"; return false; }
                bytes = File.ReadAllBytes(path);
            }
            catch (Exception e) { why = "the file wouldn't open (" + GlbCheck.Clean(e.Message, 120) + ")"; return false; }
            if (!GlbCheck.Check(bytes, out _, out why)) return false;
            string hash = Hash(bytes);
            if (!(ByHash.TryGetValue(hash, out var known) && known.own && File.Exists(known.path)))
                try
                {
                    Directory.CreateDirectory(Folder);
                    string stem = Path.GetFileNameWithoutExtension(path), to = Path.Combine(Folder, stem + ".glb");
                    for (int n = 2; File.Exists(to) && Hash(File.ReadAllBytes(to)) != hash; n++) to = Path.Combine(Folder, stem + " " + n + ".glb");
                    if (!File.Exists(to)) File.WriteAllBytes(to, bytes);
                    File.SetLastWriteTimeUtc(to, DateTime.UtcNow.AddSeconds(-5));      // (whole already: the next look needn't wait for it)
                }
                catch (Exception e) { why = "it couldn't be copied into the Items folder (" + GlbCheck.Clean(e.Message, 120) + ")"; return false; }
            Scan();
            if (ByHash.TryGetValue(hash, out entry) && !entry.failed) { why = null; return true; }
            why = "the model didn't load";
            return false;
        }

        // ---------------------------------------------------------------- the folders

        static void Scan()
        {
            var present = new HashSet<string>();
            ScanFolder(Folder, true, present);
            ScanFolder(CacheFolder, false, present);
            // a file taken out of the Items folder leaves the list (what is already placed stays as it is)
            bool changed = false;
            foreach (var e in ByHash.Values.ToList())
                if (e.own && !present.Contains(e.path)) { ByHash.Remove(e.hash); changed = true; Debug.Log($"[Items] {e.fileName} was taken out of the Items folder"); }
            if (changed) Changed?.Invoke();
        }

        static void ScanFolder(string folder, bool own, HashSet<string> present)
        {
            string[] files;
            try
            {
                if (own) Directory.CreateDirectory(folder);
                if (!Directory.Exists(folder)) return;
                files = Directory.GetFiles(folder, "*.glb", SearchOption.TopDirectoryOnly);
            }
            catch (Exception e) { Debug.LogWarning("[Items] can't look in " + folder + ": " + e.Message); return; }
            foreach (var path in files.Take(500))
            {
                FileInfo fi;
                try { fi = new FileInfo(path); } catch (Exception) { continue; }
                string stamp = fi.Length + "|" + fi.LastWriteTimeUtc.Ticks;
                if (_seen.TryGetValue(path, out var was) && was.StartsWith(stamp + "|"))
                {
                    string h = was.Substring(stamp.Length + 1);
                    if (IsHash(h)) present.Add(path);
                    continue;
                }
                string name = GlbCheck.Clean(Path.GetFileName(path), 80);
                if (fi.Length > GlbCheck.MaxBytes) { Refuse(path, stamp, name, $"it is {fi.Length / (1024 * 1024)} MB (at most {GlbCheck.MaxBytes / (1024 * 1024)} MB)"); continue; }
                if (DateTime.UtcNow - fi.LastWriteTimeUtc < TimeSpan.FromSeconds(1)) continue;      // (still being written: next time)
                byte[] bytes;
                try { bytes = File.ReadAllBytes(path); } catch (Exception) { continue; }
                string hash = Hash(bytes);
                if (!own && Path.GetFileNameWithoutExtension(path) != hash) { Refuse(path, stamp, name, "its contents don't match its name (a damaged copy)"); continue; }
                if (!GlbCheck.Check(bytes, out var facts, out string why)) { Refuse(path, stamp, name, why); continue; }
                _seen[path] = stamp + "|" + hash;
                present.Add(path);
                if (ByHash.TryGetValue(hash, out var known)) { if (own && !known.own) { known.own = true; known.path = path; known.fileName = name; } continue; }
                var e = new Entry { hash = hash, path = path, fileName = name, own = own, facts = facts };
                ByHash[hash] = e;
                Debug.Log($"[Items] {name}: \"{facts.name}\" ({facts.category}, {facts.placement}, {facts.tris} triangles, {bytes.Length / 1024} KB) is {Prefix}{hash}");
                Load(e, bytes);
            }
        }

        static void Refuse(string path, string stamp, string name, string why)
        {
            _seen[path] = stamp + "|" + why;
            Debug.Log($"[Items] refused {name}: {why}");
            Refused?.Invoke(name, why);
            if (BuildMode.Active) Together.UI.Toasts.Tell("box", "Can't use " + name, why, "items", 8f);
        }

        /// <summary>The file's bytes, to send to someone who needs it (null if I haven't got it).</summary>
        public static byte[] BytesOf(string hash)
        {
            if (!ByHash.TryGetValue(hash ?? "", out var e) || e.failed) return null;
            try
            {
                var b = File.ReadAllBytes(e.path);
                return b.Length <= GlbCheck.MaxBytes && Hash(b) == hash ? b : null;
            }
            catch (Exception) { return null; }
        }

        /// <summary>A file someone sent: checked, kept in the cache under its hash, loaded, and every stand-in waiting
        /// for it becomes the real thing.</summary>
        public static bool Receive(string hash, byte[] bytes, out string why)
        {
            if (!IsHash(hash)) { why = "not a proper name"; return false; }
            if (bytes == null || bytes.Length > GlbCheck.MaxBytes) { why = "too big"; return false; }
            if (Hash(bytes) != hash) { why = "its contents don't match its hash"; return false; }
            if (ByHash.ContainsKey(hash)) { why = null; return true; }
            if (!GlbCheck.Check(bytes, out var facts, out why)) return false;
            string path = Path.Combine(CacheFolder, hash + ".glb");      // (named by its hash only: nothing from the file becomes a path)
            try
            {
                Directory.CreateDirectory(CacheFolder);
                File.WriteAllBytes(path, bytes);
                var fi = new FileInfo(path);
                _seen[path] = fi.Length + "|" + fi.LastWriteTimeUtc.Ticks + "|" + hash;
            }
            catch (Exception e) { why = "couldn't keep it: " + e.Message; return false; }
            var entry = new Entry { hash = hash, path = path, fileName = hash, own = false, facts = facts };
            ByHash[hash] = entry;
            Debug.Log($"[Items] received \"{facts.name}\" ({bytes.Length / 1024} KB) as {Prefix}{hash}");
            Load(entry, bytes);
            return true;
        }

        // ---------------------------------------------------------------- loading

        static Shader _painted;
        static Shader Painted => _painted != null ? _painted : (_painted = Shader.Find("Together/Painted") ?? Shader.Find("Universal Render Pipeline/Lit"));

        /// <summary>How many item files are being made into things just now (the loading screen waits for them).</summary>
        public static int Loading { get; private set; }

        static async void Load(Entry e, byte[] bytes)
        {
            if (e.loading || e.template != null) return;
            e.loading = true; Loading++;
            float t0 = Time.realtimeSinceStartup;
            UniGLTF.GltfData data = null;
            try
            {
                var copy = (byte[])bytes.Clone();
                data = await Task.Run(() => UniGLTF.GlbLowLevelParser.Parse("", copy));
                var keep = new List<UnityEngine.Object>();
                GameObject root;
                using (var ctx = new UniGLTF.ImporterContext(data, settings: new UniGLTF.ImporterContextSettings(loadAnimation: false, invertAxis: UniGLTF.Axes.X,
                           importedTexturesAccessibility: UniGLTF.ImportedTexturesAccessibility.Readable)))
                {
                    var inst = await ctx.LoadAsync(new UniGLTF.RuntimeOnlyAwaitCaller());
                    inst.TransferOwnership((k, o) => { if (o != null) keep.Add(o); });
                    root = inst.gameObject;
                    DestroyImmediate(inst);
                }
                var holder = new GameObject("Item " + e.hash);
                holder.SetActive(false);
                DontDestroyOnLoad(holder);
                root.transform.SetParent(holder.transform, false);
                root.name = "Model";
                Paint(e, root, keep);
                e.bounds = LocalBounds(holder.transform, root);
                e.template = holder;
                e.thumb = Thumbnail(e);
                Debug.Log($"[Items] \"{e.facts.name}\" loaded in {Time.realtimeSinceStartup - t0:0.00} s: {e.bounds.size.x:0.00} x {e.bounds.size.y:0.00} x {e.bounds.size.z:0.00} m, {holder.GetComponentsInChildren<MeshFilter>(true).Length} meshes");
            }
            catch (Exception ex)
            {
                e.failed = true;
                Debug.Log($"[Items] refused {e.fileName}: it didn't load ({ex.GetType().Name}: {GlbCheck.Clean(ex.Message, 120)})");
                Refused?.Invoke(e.fileName, "it didn't load");
            }
            finally
            {
                data?.Dispose();
                e.loading = false;
            }
            try
            {
                Changed?.Invoke();
                if (e.template != null && Waiting.TryGetValue(e.hash, out var list))
                {
                    Waiting.Remove(e.hash);
                    foreach (var go in list) if (go != null) Upgrade(go, e);
                }
            }
            finally { Loading--; }
        }

        /// <summary>Its materials made the house's way (painted, lit like everything else), named for what they do.</summary>
        static void Paint(Entry e, GameObject root, List<UnityEngine.Object> keep)
        {
            var made = new Dictionary<Material, Material>();
            int lamps = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer)) { Destroy(r); continue; }
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (src == null) continue;
                    if (!made.TryGetValue(src, out var m))
                    {
                        string name = src.name;
                        int dup = name.IndexOf(UniGLTF.GlbLowLevelParser.UniqueFixResourceSuffix, StringComparison.Ordinal);
                        if (dup >= 0) name = name.Substring(0, dup);
                        e.facts.roles.TryGetValue(name, out string role);
                        m = new Material(Painted);
                        Color col = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white;
                        var tex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") as Texture2D : src.mainTexture as Texture2D;
                        m.SetColor("_BaseColor", new Color(col.r, col.g, col.b, 1f));
                        m.SetFloat("_Paint", tex != null ? 0f : 0.04f);
                        if (tex != null) { m.SetTexture("_BaseMap", tex); m.SetFloat("_TexLum", Lum(tex)); }
                        m.SetFloat("_Recolour", 0f);
                        switch (role)
                        {
                            case "screen": m.name = "tv_screen"; Glow(m, col); break;
                            case "mirror": m.name = "mirror"; break;
                            case "picture": m.name = "photo_slot"; break;
                            case "light": m.name = "lamp_" + (lamps++); Glow(m, col); break;
                            default: m.name = name; break;
                        }
                        if (e.facts.recolour.Contains(name)) RecolourMats.Add(m);
                        made[src] = m;
                    }
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
                r.enabled = true;
            }
            foreach (var src in made.Keys) Destroy(src);
            // a picture is laid across its faces as seen from the front (+z), like a screen's
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = mf.GetComponent<MeshRenderer>();
                if (r == null || mf.sharedMesh == null) continue;
                var mats = r.sharedMaterials;
                int sub = Array.FindIndex(mats, x => x != null && x.name == "photo_slot");
                if (sub < 0 || sub >= mf.sharedMesh.subMeshCount) continue;
                var mesh = Instantiate(mf.sharedMesh);
                mesh.name = mf.sharedMesh.name + "_picture";
                var v = mesh.vertices;
                var uv = mesh.uv != null && mesh.uv.Length == v.Length ? mesh.uv : new Vector2[v.Length];
                var tris = mesh.GetTriangles(sub);
                var toRoot = root.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
                foreach (int k in tris) { var p = toRoot.MultiplyPoint3x4(v[k]); x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y); }
                foreach (int k in tris) { var p = toRoot.MultiplyPoint3x4(v[k]); uv[k] = new Vector2((x1 - p.x) / Mathf.Max(1e-4f, x1 - x0), (p.y - y0) / Mathf.Max(1e-4f, y1 - y0)); }
                mesh.uv = uv;
                mf.sharedMesh = mesh;
            }
        }

        static void Glow(Material m, Color c)
        {
            var e = c.linear * 0.6f;
            m.SetColor("_EmissionColor", new Color(e.r, e.g, e.b, 1f));
        }

        static float Lum(Texture2D tex)
        {
            try
            {
                int mip = Mathf.Max(0, tex.mipmapCount - 6);
                var px = tex.GetPixels32(mip);
                if (px.Length == 0) return 0.5f;
                double sum = 0;
                foreach (var p in px) sum += (0.2126 * Mathf.GammaToLinearSpace(p.r / 255f) + 0.7152 * Mathf.GammaToLinearSpace(p.g / 255f) + 0.0722 * Mathf.GammaToLinearSpace(p.b / 255f));
                return Mathf.Clamp((float)(sum / px.Length), 0.02f, 1f);
            }
            catch (Exception) { return 0.5f; }
        }

        static Bounds LocalBounds(Transform space, GameObject root)
        {
            bool any = false;
            var b = new Bounds();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                var m = space.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var c = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (!any) { b = new Bounds(c, Vector3.zero); any = true; } else b.Encapsulate(c);
                }
            }
            return b;
        }

        /// <summary>Its picture for build mode's drawer, drawn once and kept (none in a game without graphics).</summary>
        static Texture2D Thumbnail(Entry e)
        {
            string file = Path.Combine(CacheFolder, "thumbs", e.hash + ".png");
            try
            {
                if (File.Exists(file))
                {
                    var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (t.LoadImage(File.ReadAllBytes(file))) return t;
                }
            }
            catch (Exception) { }
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            GameObject copy = null; Camera cam = null; RenderTexture rt = null;
            try
            {
                copy = Instantiate(e.template.transform.GetChild(0).gameObject);
                copy.SetActive(true);
                copy.transform.position = new Vector3(0, -800, 0);
                var b = e.bounds; b.center += copy.transform.position;
                cam = new GameObject("Item picture camera").AddComponent<Camera>();
                cam.enabled = false;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0, 0, 0, 0);
                cam.fieldOfView = 28f;
                float dist = b.extents.magnitude / Mathf.Sin(14f * Mathf.Deg2Rad);
                cam.transform.position = b.center + new Vector3(0.55f, 0.45f, 1f).normalized * dist;
                cam.transform.LookAt(b.center);
                cam.nearClipPlane = Mathf.Max(0.01f, dist - b.extents.magnitude * 2f);
                cam.farClipPlane = dist + b.extents.magnitude * 2f;
                rt = RenderTexture.GetTemporary(256, 256, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                cam.Render();
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(256, 256, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, 256, 256), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllBytes(file, tex.EncodeToPNG());
                return tex;
            }
            catch (Exception ex) { Debug.LogWarning("[Items] no picture for " + e.facts.name + ": " + ex.Message); return null; }
            finally
            {
                if (cam != null) { cam.targetTexture = null; Destroy(cam.gameObject); }
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (copy != null) Destroy(copy);
            }
        }

        // ---------------------------------------------------------------- making one in the house

        /// <summary>A placed thing's model, for HouseLayout.Spawn: the real thing if its file is here and loaded, or a
        /// crate of its size standing in until it is (its file is asked for from the room).</summary>
        public static GameObject Make(string catalogueId)
        {
            Parse(catalogueId, out string hash, out var size, out _, out _);
            var go = new GameObject("Item");
            go.AddComponent<ItemState>().id = catalogueId;
            var e = hash != null && ByHash.TryGetValue(hash, out var found) ? found : null;
            if (e != null && e.template != null) { Fill(go, e); return go; }
            StandIn(go, size);
            if (hash != null)
            {
                if (!Waiting.TryGetValue(hash, out var list)) Waiting[hash] = list = new List<GameObject>();
                list.Add(go);
                if (e == null) ItemShare.Want(hash);
            }
            return go;
        }

        /// <summary>Is this one still a stand-in, waiting for its file?</summary>
        public static bool IsStandIn(GameObject go) => go != null && go.transform.Find("Stand-in") != null;

        static void Fill(GameObject go, Entry e)
        {
            var model = Instantiate(e.template.transform.GetChild(0).gameObject, go.transform, false);
            model.name = "Model";
            model.SetActive(true);
            var state = go.GetComponent<ItemState>();
            Parse(state != null ? state.id : "", out _, out _, out string colour, out string photo);
            // its shape: one box, like the catalogue's things; the real shape where things go in or on it, or where it
            // has parts that open (Openable gives those their own)
            bool spaces = model.GetComponentsInChildren<Transform>(true).Any(t => t.name.Contains("__in_"));
            bool parts = model.GetComponentsInChildren<Transform>(true).Any(t => t.name.EndsWith("__open", StringComparison.Ordinal));
            if (spaces && !parts)
            {
                foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh != null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                AddSpaces(go);
            }
            else
            {
                var box = go.AddComponent<BoxCollider>();
                box.center = e.bounds.center;
                box.size = Vector3.Max(e.bounds.size, Vector3.one * 0.01f);
            }
            if (e.facts.hasLight) Together.Games.Glow.AttachLight(go, e.facts.lightColour, e.facts.lightRange, e.facts.lightStrength, e.facts.lightFlicker, "the " + e.facts.name.ToLowerInvariant());
            if (colour != null) Recolour(go, colour);
            if (photo != null) Together.Phone.PhotoPrints.Apply(go, photo);
        }

        /// <summary>Spaces in a thing with no moving parts (a shelf's bays): Openable keeps them, as it does a cupboard's.</summary>
        static void AddSpaces(GameObject go)
        {
            if (go.GetComponent<Openable>() != null) return;
            var all = go.GetComponentsInChildren<Transform>(true);
            var byName = new Dictionary<string, Transform>();
            foreach (var t in all) byName[t.name] = t;
            Openable o = null;
            foreach (var t in all)
            {
                int cut = t.name.IndexOf("__in_", StringComparison.Ordinal);
                if (cut < 0 || !t.name.EndsWith("__lo", StringComparison.Ordinal)) continue;
                if (!byName.TryGetValue(t.name.Substring(0, t.name.Length - 4) + "__hi", out var hi)) continue;
                if (o == null) o = go.AddComponent<Openable>();
                Vector3 a = go.transform.InverseTransformPoint(t.position), b = go.transform.InverseTransformPoint(hi.position);
                var box = new Bounds((a + b) / 2f, new Vector3(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y), Mathf.Abs(a.z - b.z)));
                o.Insides.Add(box);
                string name = t.name.Substring(cut + 5); name = name.Substring(0, name.Length - 4);
                o.Spaces.Add(new Openable.Space { name = name, box = box });
            }
        }

        /// <summary>The colour chosen in build mode, on the parts its maker marked as recolourable.</summary>
        public static void Recolour(GameObject go, string colourId)
        {
            if (!Colours.Find(colourId, out var colour)) return;
            var block = new MaterialPropertyBlock();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !RecolourMats.Contains(mats[i])) continue;
                    r.GetPropertyBlock(block, i);
                    if (mats[i].GetTexture("_BaseMap") != null) { block.SetColor("_RecolourTo", colour); block.SetFloat("_Recolour", 1f); }
                    else block.SetColor("_BaseColor", colour);
                    r.SetPropertyBlock(block, i);
                }
            }
        }

        static Mesh _crate;
        static Material _crateMat;

        /// <summary>A soft, rounded crate the size the thing will be, until its file arrives.</summary>
        static void StandIn(GameObject go, Vector3 size)
        {
            if (_crate == null) _crate = RoundedBox(0.12f, 6);
            if (_crateMat == null)
            {
                _crateMat = new Material(Painted) { name = "item_on_its_way" };
                _crateMat.SetColor("_BaseColor", new Color(0.86f, 0.8f, 0.91f));
                _crateMat.SetFloat("_Paint", 0.05f);
            }
            var s = new GameObject("Stand-in");
            s.transform.SetParent(go.transform, false);
            s.transform.localPosition = new Vector3(0, size.y / 2f, 0);
            s.transform.localScale = size;
            s.AddComponent<MeshFilter>().sharedMesh = _crate;
            s.AddComponent<MeshRenderer>().sharedMaterial = _crateMat;
            s.AddComponent<BoxCollider>();
        }

        /// <summary>A unit box (-0.5..0.5) with rounded edges (radius r of its size), made from a subdivided cube.</summary>
        static Mesh RoundedBox(float r, int n)
        {
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var tris = new List<int>();
            Vector3[] faces = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var f in faces)
            {
                Vector3 u = Mathf.Abs(f.y) > 0.5f ? Vector3.right : Vector3.up, v = Vector3.Cross(f, u);
                int start = verts.Count;
                for (int i = 0; i <= n; i++)
                    for (int k = 0; k <= n; k++)
                    {
                        var p = f * 0.5f + u * (i / (float)n - 0.5f) + v * (k / (float)n - 0.5f);
                        var inner = new Vector3(Mathf.Clamp(p.x, -0.5f + r, 0.5f - r), Mathf.Clamp(p.y, -0.5f + r, 0.5f - r), Mathf.Clamp(p.z, -0.5f + r, 0.5f - r));
                        var nrm = (p - inner).normalized;
                        verts.Add(inner + nrm * r); norms.Add(nrm);
                    }
                for (int i = 0; i < n; i++)
                    for (int k = 0; k < n; k++)
                    {
                        int a = start + i * (n + 1) + k, b = a + 1, c = a + n + 1, d = c + 1;
                        tris.AddRange(new[] { a, b, d, a, d, c });
                    }
            }
            var mesh = new Mesh { name = "item stand-in" };
            mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetTriangles(tris, 0);
            // (which way round each face's triangles go depends on the axes chosen: make them all face outwards)
            var t = mesh.triangles; var vs = mesh.vertices;
            for (int i = 0; i < t.Length; i += 3)
            {
                var nrm = Vector3.Cross(vs[t[i + 1]] - vs[t[i]], vs[t[i + 2]] - vs[t[i]]);
                if (Vector3.Dot(nrm, vs[t[i]]) < 0) { int x = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = x; }
            }
            mesh.triangles = t;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Its file has arrived: the stand-in becomes the real thing where it stands, working like any other.</summary>
        static void Upgrade(GameObject go, Entry e)
        {
            var s = go.transform.Find("Stand-in");
            if (s != null) { s.gameObject.SetActive(false); DestroyImmediate(s.gameObject); }
            Fill(go, e);
            var state = go.GetComponent<ItemState>();
            string model = state != null ? Together.Phone.PhotoPrints.Split(state.id, out _).Split('@')[0] : "";
            var p = go.GetComponent<Placed>();
            if (p != null) p.label = e.facts.name;
            Together.Media.ScreenMirror.AddIfScreen(go);
            Together.World.Mirrors.Look(go);
            Openable.Attach(go, model);
            OpenShapes.Fit(go, model);
            // build mode turns a carried thing's colliders off: one being carried stays so
            var bm = BuildMode.Instance;
            if (bm != null && BuildMode.Active && bm.IsCarrying(p)) foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            Debug.Log($"[Items] {(p != null ? p.key : go.name)} is \"{e.facts.name}\" now (its file arrived)");
        }
    }

    /// <summary>On each placed thing made from a file: its full id (colour and photo too), for when its file arrives.</summary>
    public class ItemState : MonoBehaviour
    {
        public string id;
    }
}
