using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Together.Phone
{
    /// <summary>
    /// The house's apps, on the host's computer. An app is a folder of files (HTML, CSS, JavaScript, pictures) with an
    /// app.json saying what it is; nothing in it ever runs outside the phone's (or a computer's) boxed-in frame. Apps come
    /// from three places, the first one winning when two have the same name:
    ///   - the house's own apps folder (the host drops app folders in it, or adds them from the App Store),
    ///   - the apps that come with the game (Web/Apps),
    ///   - the old in-game sites (Web/Sites, with a site.json): they still load, as apps.
    /// The host also keeps here, for each person, which apps they have installed and when they last opened each one
    /// (for the badges), and can take apps out of the house (kept aside, so they can be put back).
    /// </summary>
    public static class AppCatalog
    {
        public class App
        {
            public string id, name, icon, iconFile, colour, description, about, category, author, version, start, origin, folder, build;
            public long size;
            public int files;
            public bool hidden, system;
            public double added;
            public JArray keywords = new JArray();
            public JObject ai;
            public JToken notify;
            public JArray badgeLists;
        }

        // ------------------------------------------------------------------ where things are

        /// <summary>Tests point everything about apps at a folder of their own (-tg-appsdir), never at the player's.</summary>
        static string Root
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(args, "-tg-appsdir");
                if (i >= 0 && i + 1 < args.Length) { Directory.CreateDirectory(args[i + 1]); return args[i + 1]; }
                return Application.persistentDataPath;
            }
        }
        public static bool TestFolder => Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-appsdir") >= 0;

        static string _root;
        static string RootNow => _root ??= Root;
        /// <summary>The house's own apps: the host drops app folders in here.</summary>
        public static string HouseFolder => Path.Combine(RootNow, "apps");
        /// <summary>Apps the host took out of the house, kept so they can be put back.</summary>
        public static string RemovedFolder => Path.Combine(RootNow, "apps-removed");
        /// <summary>What people do in apps (posts, likes, uploads): the same place the in-game sites kept it.</summary>
        public static string DataFolder => Path.Combine(RootNow, "sites-data");
        /// <summary>A guest's copies of the apps they got from a house.</summary>
        public static string CacheFolder => Path.Combine(RootNow, "apps-cache");
        static string StateFile => Path.Combine(RootNow, "apps.json");

        static string WebFolder(string name)
        {
            var built = Path.Combine(Together.Platform.GameFolder, "Web", name);
            if (Directory.Exists(built)) return built;
            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Web_src", name));      // in the editor
        }
        public static string GameFolder => WebFolder("Apps");
        static string LegacyFolder => WebFolder("Sites");
        /// <summary>The guide for app makers and the example app (the template for new apps).</summary>
        public static string KitFolder => WebFolder("AppKit");

        static readonly object _lock = new object();

        // ------------------------------------------------------------------ the catalogue

        // each folder's app is read again only when its files change (count, size or newest time)
        static readonly Dictionary<string, (string sig, App app)> _read = new Dictionary<string, (string, App)>();

        public static bool SafeName(string s) => SiteStore.SafeName(s);

        /// <summary>Every app the house offers (the ones the host took out are left out unless asked for).</summary>
        public static List<App> All(bool withRemoved = false)
        {
            var removed = Removed();
            var seen = new HashSet<string>();
            var list = new List<App>();
            foreach (var (dir, origin) in new[] { (HouseFolder, "house"), (GameFolder, "game"), (LegacyFolder, "site") })
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var sub in Directory.GetDirectories(dir).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                {
                    string id = Path.GetFileName(sub);
                    if (!SafeName(id) || id.StartsWith("_") || seen.Contains(id)) continue;
                    var app = Read(sub, id, origin);
                    if (app == null) continue;
                    seen.Add(id);
                    if (!withRemoved && origin != "house" && removed.Contains(id) && !app.system) continue;
                    list.Add(app);
                }
            }
            return list;
        }

        public static App Get(string id) => SafeName(id) ? All().FirstOrDefault(a => a.id == id) : null;
        public static string FolderOf(string id) => Get(id)?.folder;

        static App Read(string dir, string id, string origin)
        {
            string manifest = Path.Combine(dir, "app.json"), legacy = Path.Combine(dir, "site.json");
            bool isApp = File.Exists(manifest);
            if (!isApp && !File.Exists(legacy)) return null;
            string sig;
            FileInfo[] files;
            try
            {
                files = new DirectoryInfo(dir).GetFiles("*", SearchOption.AllDirectories).Where(f => !Skip(dir, f.FullName)).ToArray();
                sig = files.Length + "|" + files.Sum(f => f.Length) + "|" + (files.Length > 0 ? files.Max(f => f.LastWriteTimeUtc.Ticks) : 0) + "|" + origin;
            }
            catch (Exception) { return null; }
            lock (_lock) if (_read.TryGetValue(dir, out var had) && had.sig == sig) return had.app;
            JObject m;
            try { m = JObject.Parse(File.ReadAllText(isApp ? manifest : legacy)); }
            catch (Exception e) { Debug.LogWarning($"[Apps] {id}'s {(isApp ? "app.json" : "site.json")} couldn't be read: {e.Message}"); return null; }
            string S(string k, string or = "") => m[k] != null && m[k].Type == JTokenType.String ? ((string)m[k]).Trim() : or;
            var app = new App
            {
                id = id, folder = dir, origin = origin,
                name = S("name", S("title", id)),
                description = S("description"), about = S("about"),
                category = S("category", "Other"), author = S("author", origin == "game" ? "Together" : "Made for this house"),
                version = S("version", "1.0"), colour = S("colour", S("color")), start = S("start", "index.html"),
                hidden = (bool?)m["hidden"] ?? false, system = (bool?)m["system"] ?? false,
                keywords = m["keywords"] as JArray ?? new JArray(), ai = m["ai"] as JObject, notify = m["notify"], badgeLists = m["badge"] as JArray,
                size = files.Sum(f => f.Length), files = files.Length,
                added = files.Length > 0 ? (files.Min(f => f.CreationTimeUtc) - DateTime.UnixEpoch).TotalSeconds : 0,
            };
            // the icon: a picture in the folder, or a few characters (an emoji)
            string icon = S("icon");
            if (icon.Length > 0 && IsPicture(icon) && File.Exists(Path.Combine(dir, icon)) && Inside(dir, Path.Combine(dir, icon))) app.iconFile = icon.Replace('\\', '/');
            else
            {
                if (icon.Length > 0 && !IsPicture(icon)) app.icon = icon.Length > 8 ? icon.Substring(0, 8) : icon;
                foreach (var f in new[] { "icon.svg", "icon.png", "icon.webp", "icon.jpg" }) if (File.Exists(Path.Combine(dir, f))) { app.iconFile = f; break; }
            }
            app.build = Build(dir, files);
            lock (_lock) _read[dir] = (sig, app);
            return app;
        }

        static bool IsPicture(string f) => f.EndsWith(".svg", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
            || f.EndsWith(".webp", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase);

        /// <summary>Files an app doesn't ship: hidden ones (.git, .DS_Store) and editors' leftovers.</summary>
        static bool Skip(string dir, string full)
        {
            var rel = full.Substring(dir.Length + 1);
            return rel.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(p => p.StartsWith(".")) || rel.EndsWith("~") || rel.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase);
        }

        public static bool Inside(string dir, string full) => Path.GetFullPath(full).StartsWith(Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

        /// <summary>A short fingerprint of everything in the app: it changes whenever any file does.</summary>
        static string Build(string dir, FileInfo[] files)
        {
            using (var sha = SHA1.Create())
            {
                foreach (var f in files.OrderBy(f => f.FullName, StringComparer.Ordinal))
                {
                    var name = Encoding.UTF8.GetBytes(f.FullName.Substring(dir.Length + 1).Replace('\\', '/') + "\n");
                    sha.TransformBlock(name, 0, name.Length, null, 0);
                    try { var b = File.ReadAllBytes(f.FullName); sha.TransformBlock(b, 0, b.Length, null, 0); } catch (Exception) { }
                }
                sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                return BitConverter.ToString(sha.Hash).Replace("-", "").Substring(0, 12).ToLowerInvariant();
            }
        }

        /// <summary>The apps every new person has to begin with: the ones that come with the game.</summary>
        public static bool Starter(App a) => a.origin == "game" && !a.hidden && !a.system;

        // ------------------------------------------------------------------ who has what (kept by the host)

        class Rec { public string build; public double at; public long seen; }
        class Person { public Dictionary<string, Rec> apps = new Dictionary<string, Rec>(); public List<string> gone = new List<string>(); }
        class State
        {
            public List<string> removed = new List<string>();
            public Dictionary<string, Person> people = new Dictionary<string, Person>();
        }
        static State _state;

        static State St
        {
            get
            {
                if (_state != null) return _state;
                try { _state = File.Exists(StateFile) ? JsonConvert.DeserializeObject<State>(File.ReadAllText(StateFile)) : null; }
                catch (Exception e) { Debug.LogWarning("[Apps] apps.json couldn't be read: " + e.Message); }
                return _state ??= new State();
            }
        }

        static void Save()
        {
            using var savingHere = Hitches.Took("saving", "the apps"); try
            {
                Directory.CreateDirectory(RootNow);
                var tmp = StateFile + ".tmp";
                File.WriteAllText(tmp, JsonConvert.SerializeObject(St, Formatting.Indented));
                if (File.Exists(StateFile)) File.Delete(StateFile);
                File.Move(tmp, StateFile);
            }
            catch (Exception e) { Debug.LogWarning("[Apps] apps.json couldn't be saved: " + e.Message); }
        }

        static HashSet<string> Removed() { lock (_lock) return new HashSet<string>(St.removed); }

        /// <summary>This person's installed apps. Someone new to the house begins with the starter apps; a starter app
        /// that came later (a new game version) is added for everyone who hasn't taken it off themselves.</summary>
        static Person PersonOf(string who, Func<string, long> seqOf)
        {
            if (!St.people.TryGetValue(who, out var p)) St.people[who] = p = new Person();
            bool changed = false;
            foreach (var a in All().Where(Starter))
                if (!p.apps.ContainsKey(a.id) && !p.gone.Contains(a.id)) { p.apps[a.id] = new Rec { build = a.build, at = PhoneData.Now, seen = seqOf(a.id) }; changed = true; }
            if (changed) Save();
            return p;
        }

        public class Mine { public bool installed; public string build; public long seen; }

        /// <summary>What this person has of each app.</summary>
        public static Dictionary<string, Mine> InstalledOf(string who, Func<string, long> seqOf)
        {
            lock (_lock)
            {
                var p = PersonOf(who, seqOf);
                return p.apps.ToDictionary(kv => kv.Key, kv => new Mine { installed = true, build = kv.Value.build, seen = kv.Value.seen });
            }
        }

        public static bool HasInstalled(string who, string id)
        {
            lock (_lock)
            {
                if (!St.people.TryGetValue(who, out var p)) { var a = Get(id); return a != null && Starter(a); }
                return p.apps.ContainsKey(id) || (!p.gone.Contains(id) && Get(id) is App s && Starter(s));
            }
        }

        public static void Install(string who, string id, string build, long seq)
        {
            lock (_lock)
            {
                var p = PersonOf(who, _ => seq);
                p.gone.Remove(id);
                if (p.apps.TryGetValue(id, out var r)) { r.build = build; r.at = PhoneData.Now; }
                else p.apps[id] = new Rec { build = build, at = PhoneData.Now, seen = seq };
                Save();
            }
        }

        public static void Uninstall(string who, string id)
        {
            lock (_lock)
            {
                var p = PersonOf(who, _ => 0);
                p.apps.Remove(id);
                if (!p.gone.Contains(id)) p.gone.Add(id);
                Save();
            }
        }

        public static void Opened(string who, string id, long seq)
        {
            lock (_lock)
            {
                var p = PersonOf(who, _ => seq);
                if (!p.apps.TryGetValue(id, out var r) || r.seen == seq) return;
                r.seen = seq;
                Save();
            }
        }

        /// <summary>The host's own phone always runs the house's files: what it has is always the newest.</summary>
        public static void UpToDate(string who, string id, string build)
        {
            lock (_lock)
            {
                if (!St.people.TryGetValue(who, out var p) || !p.apps.TryGetValue(id, out var r) || r.build == build) return;
                r.build = build;
                Save();
            }
        }

        // ------------------------------------------------------------------ one app's files, for a guest to keep

        public const long MaxPackage = 40L * 1024 * 1024;

        /// <summary>The app's files in one piece: {"id", "build", "files": {path: base64}}. Null if too big.</summary>
        public static byte[] Package(App a)
        {
            if (a == null || a.size > MaxPackage) return null;
            var files = new JObject();
            foreach (var f in new DirectoryInfo(a.folder).GetFiles("*", SearchOption.AllDirectories))
            {
                if (Skip(a.folder, f.FullName)) continue;
                files[f.FullName.Substring(a.folder.Length + 1).Replace('\\', '/')] = Convert.ToBase64String(File.ReadAllBytes(f.FullName));
            }
            return Encoding.UTF8.GetBytes(new JObject { ["id"] = a.id, ["build"] = a.build, ["files"] = files }.ToString(Formatting.None));
        }

        // ------------------------------------------------------------------ the host's tools

        /// <summary>The house's apps folder, with the guide for app makers in it.</summary>
        public static string EnsureHouseFolder()
        {
            Directory.CreateDirectory(HouseFolder);
            try
            {
                var guide = Path.Combine(KitFolder, "GUIDE.md");
                var to = Path.Combine(HouseFolder, "How to make an app.md");
                if (File.Exists(guide) && (!File.Exists(to) || File.GetLastWriteTimeUtc(to) < File.GetLastWriteTimeUtc(guide))) File.Copy(guide, to, true);
            }
            catch (Exception) { }
            return HouseFolder;
        }

        /// <summary>Opens the house's apps folder on this computer's desktop (not in a test copy).</summary>
        public static string OpenFolder()
        {
            var dir = EnsureHouseFolder();
            if (!Application.isBatchMode) Application.OpenURL("file:///" + dir.Replace('\\', '/'));
            return "the apps folder is open on your computer: drop an app's folder in it";
        }

        /// <summary>App folders on this computer that could be added: in Downloads, on the Desktop and in Documents (a
        /// few folders deep), not already in the house as they are.</summary>
        public static List<(string path, App app)> Candidates()
        {
            var roots = new List<string>();
            if (TestFolder) roots.Add(Path.Combine(RootNow, "inbox"));
            else
            {
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                roots.Add(Path.Combine(home, "Downloads"));
                roots.Add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
                roots.Add(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            }
            var house = All(true).ToDictionary(a => a.id, a => a);
            var found = new List<(string, App)>();
            int looked = 0;
            void Look(string dir, int depth)
            {
                if (looked++ > 6000 || found.Count >= 60) return;
                string name = Path.GetFileName(dir);
                if (name.StartsWith(".") || name == "node_modules" || name == "Library" || name == "Temp" || name == "obj") return;
                if (File.Exists(Path.Combine(dir, "app.json")) || File.Exists(Path.Combine(dir, "site.json")))
                {
                    if (Inside(HouseFolder, dir) || Inside(GameFolder, dir) || Inside(KitFolder, dir)) return;
                    var app = Read(dir, IdFor(name), "found");
                    if (app != null && File.Exists(Path.Combine(dir, app.start)) && !(house.TryGetValue(app.id, out var have) && have.build == app.build)) found.Add((dir, app));
                    return;
                }
                if (depth >= 3) return;
                string[] subs;
                try { subs = Directory.GetDirectories(dir); } catch (Exception) { return; }
                foreach (var s in subs) Look(s, depth + 1);
            }
            foreach (var r in roots.Distinct()) if (!string.IsNullOrEmpty(r) && Directory.Exists(r)) Look(r, 0);
            return found;
        }

        /// <summary>A folder name made into an app's name on the house's web: small letters, digits and dashes.</summary>
        public static string IdFor(string name)
        {
            var sb = new StringBuilder();
            foreach (char c in (name ?? "").ToLowerInvariant()) sb.Append(char.IsLetterOrDigit(c) && c < 128 ? c : '-');
            var id = System.Text.RegularExpressions.Regex.Replace(sb.ToString(), "-+", "-").Trim('-');
            if (id.Length > 40) id = id.Substring(0, 40).Trim('-');
            return id.Length == 0 ? "app" : id;
        }

        /// <summary>Copies an app folder from this computer into the house. One already there with that name is kept
        /// aside first (with the apps taken out), so it can be put back.</summary>
        public static string Add(string path)
        {
            var c = Candidates().FirstOrDefault(x => string.Equals(Path.GetFullPath(x.path), Path.GetFullPath(path ?? "."), StringComparison.OrdinalIgnoreCase));
            if (c.app == null) return "that folder isn't an app that can be added";
            if (c.app.size > 200L * 1024 * 1024 || c.app.files > 3000) return "that app is too big (200 MB and 3,000 files at most)";
            string id = c.app.id;
            EnsureHouseFolder();
            var to = Path.Combine(HouseFolder, id);
            if (Directory.Exists(to)) PutAside(id);
            CopyDir(c.path, to);
            lock (_lock) { St.removed.Remove(id); Save(); }
            Debug.Log($"[Apps] the host added {id} ({c.app.name}) from {c.path}");
            return $"{c.app.name} is in the house's App Store";
        }

        /// <summary>A new app, copied from the example, ready to be changed in the house's apps folder.</summary>
        public static string NewApp(string name, out string id)
        {
            id = null;
            name = (name ?? "").Trim();
            if (name.Length == 0) return "give it a name";
            if (name.Length > 40) name = name.Substring(0, 40);
            var example = Path.Combine(KitFolder, "example");
            if (!Directory.Exists(example)) return "the example app is missing from the game";
            EnsureHouseFolder();
            string baseId = IdFor(name), nid = baseId;
            for (int n = 2; Directory.Exists(Path.Combine(HouseFolder, nid)) || All(true).Any(a => a.id == nid); n++) nid = baseId + "-" + n;
            CopyDir(example, Path.Combine(HouseFolder, nid));
            try
            {
                var mf = Path.Combine(HouseFolder, nid, "app.json");
                var m = JObject.Parse(File.ReadAllText(mf));
                m["name"] = name;
                m["author"] = Together.Net.NetGame.Instance != null ? Together.Net.NetGame.Instance.playerName : "the host";
                File.WriteAllText(mf, m.ToString(Formatting.Indented));
            }
            catch (Exception e) { Debug.LogWarning("[Apps] the new app's app.json: " + e.Message); }
            id = nid;
            Debug.Log($"[Apps] the host started a new app: {nid}");
            return $"{name} is in the house's apps folder, ready to change";
        }

        /// <summary>Takes an app out of the house: its folder is kept aside (an app the game came with is only hidden).
        /// What people did in it is kept too, for if it comes back.</summary>
        public static string Drop(string id)
        {
            var a = All(true).FirstOrDefault(x => x.id == id);
            if (a == null) return "there's no such app";
            if (a.system) return "the house needs that one";
            if (a.origin == "house") PutAside(id);
            else lock (_lock) { if (!St.removed.Contains(id)) St.removed.Add(id); Save(); }
            Debug.Log($"[Apps] the host took {id} out of the house");
            return $"{a.name} is out of the house's App Store";
        }

        static void PutAside(string id)
        {
            Directory.CreateDirectory(RemovedFolder);
            var to = Path.Combine(RemovedFolder, id + "@" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.Move(Path.Combine(HouseFolder, id), to);
            lock (_lock) _read.Remove(Path.Combine(HouseFolder, id));
        }

        /// <summary>Apps the host took out, newest first: (id, name, where it is kept).</summary>
        public static List<App> TakenOut()
        {
            var list = new List<App>();
            var live = All().Select(a => a.id).ToHashSet();
            foreach (var a in All(true)) if (!live.Contains(a.id)) list.Add(a);
            if (Directory.Exists(RemovedFolder))
                foreach (var d in Directory.GetDirectories(RemovedFolder).OrderByDescending(Directory.GetLastWriteTimeUtc))
                {
                    string id = Path.GetFileName(d).Split('@')[0];
                    if (live.Contains(id) || list.Any(x => x.id == id) || !SafeName(id)) continue;
                    var a = Read(d, id, "removed");
                    if (a != null) list.Add(a);
                }
            return list;
        }

        public static string Restore(string id)
        {
            lock (_lock)
                if (St.removed.Remove(id)) { Save(); return "it's back in the App Store"; }
            if (Directory.Exists(Path.Combine(HouseFolder, id))) return "there's already an app of that name in the house";
            var kept = Directory.Exists(RemovedFolder) ? Directory.GetDirectories(RemovedFolder, id + "@*").OrderByDescending(Directory.GetLastWriteTimeUtc).FirstOrDefault() : null;
            if (kept == null) return "it isn't kept any more";
            EnsureHouseFolder();
            Directory.Move(kept, Path.Combine(HouseFolder, id));
            return "it's back in the App Store";
        }

        static void CopyDir(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (var f in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                if (Skip(from, f)) continue;
                var dest = Path.Combine(to, f.Substring(from.Length + 1));
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                File.Copy(f, dest, true);
            }
        }
    }
}
