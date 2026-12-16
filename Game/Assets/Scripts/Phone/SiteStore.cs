using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Together.Phone
{
    /// <summary>
    /// The house's apps, served by the host. Every app is a folder of files (see AppCatalog): nothing an app contains
    /// ever runs outside the phone's frame. What people do in an app (posts, likes, scores, uploads) is kept here by the
    /// host in a small per-app store, and every page can use it:
    ///
    ///   GET  /{app}/api/me                         who I am, and who is in the room
    ///   GET  /{app}/api/list/{name}?since=N        the items of a list (newer than N)
    ///   POST /{app}/api/list/{name}                add an item (JSON body, or an ordinary form; a form is sent back
    ///                                              to the page it came from, or to its _back field)
    ///   POST /{app}/api/list/{name}/{id}/update    change an item (its author, or the host)
    ///   POST /{app}/api/list/{name}/{id}/delete    remove it (its author, or the host)
    ///   POST /{app}/api/list/{name}/{id}/react     toggle a reaction ({"emoji": "..."})
    ///   GET|POST /{app}/api/kv/{key}               a shared value anyone can read and set
    ///   GET  /{app}/api/wait?since=N               waits (up to 25 s) until something in the app changes
    ///   POST /{app}/api/upload                     a file (raw body); answers {"url": ...}
    ///   POST /{app}/api/notify                     a notification to people who have the app ({"text", "to"})
    ///   GET  /{app}/files/{name}                   an uploaded file
    ///
    /// and the App Store's own calls, for the person asking:
    ///   GET  /api/apps                             every app the house offers, with what I have of each
    ///   POST /api/apps/{app}/install|remove|opened get it (or update it), take it off my phone, I've just looked
    ///   GET  /api/apps/{app}/package               the app's files in one piece (a guest keeps a copy)
    ///   GET  /api/sites                            every app with its pages' words, for the search app and the AI
    /// </summary>
    public class SiteStore
    {
        static string DataFolder => AppCatalog.DataFolder;
        public const long MaxUpload = 60L * 1024 * 1024;

        /// <summary>A notification for some people (app, names, title, words): the hub delivers it.</summary>
        public Action<string, List<string>, string, string> Notify;

        class Item
        {
            public string id;
            public long seq;
            public long made;      // the seq it was added at (seq moves on when it changes; made doesn't)
            public string by;
            public double time;
            public JObject data;
            public Dictionary<string, List<string>> reactions = new Dictionary<string, List<string>>();
        }

        class SiteData
        {
            public long seq;
            public Dictionary<string, List<Item>> lists = new Dictionary<string, List<Item>>();
            public Dictionary<string, JToken> kv = new Dictionary<string, JToken>();
        }

        readonly Dictionary<string, SiteData> _data = new Dictionary<string, SiteData>();
        readonly Dictionary<string, TaskCompletionSource<bool>> _waiters = new Dictionary<string, TaskCompletionSource<bool>>();
        readonly HashSet<string> _dirty = new HashSet<string>();
        readonly object _lock = new object();
        DateTime _savedAt = DateTime.UtcNow;

        public static bool SafeName(string s) => !string.IsNullOrEmpty(s) && s.Length <= 64 && s.All(c => char.IsLetterOrDigit(c) || c == '-' || c == '_');

        /// <summary>Answers one request for an app, made by player <paramref name="who"/>.</summary>
        public async Task<HttpResponse> Handle(HttpRequest req, string who, bool whoIsHost, Func<IEnumerable<string>> players)
        {
            var parts = req.Path.Trim('/').Split('/');
            if (req.Path == "/api/sites") return HttpResponse.Json(SitesJson());
            if (parts.Length >= 2 && parts[0] == "api" && parts[1] == "apps") return AppsApi(parts.Skip(2).ToArray(), req, who, whoIsHost);
            if (parts.Length == 0 || !SafeName(parts[0])) return HttpResponse.NotFound();
            string site = parts[0];
            string folder = AppCatalog.FolderOf(site);
            if (folder == null) return HttpResponse.Text(NotHere(site), 404, "text/html; charset=utf-8");

            if (parts.Length >= 2 && parts[1] == "api") return await Api(site, parts.Skip(2).ToArray(), req, who, whoIsHost, players);
            if (parts.Length == 3 && parts[1] == "files") return File(Path.Combine(DataFolder, site, "files"), parts[2]);

            // a file of the app
            return StaticFile(folder, site, parts, req.Path);
        }

        /// <summary>A file from an app's folder (the host's, or a guest's own copy): its start page for the bare name.</summary>
        public static HttpResponse StaticFile(string folder, string site, string[] parts, string path)
        {
            string rel = string.Join("/", parts.Skip(1));
            if (rel.Length == 0 || path.EndsWith("/")) rel = (rel.Length > 0 ? rel.TrimEnd('/') + "/" : "") + "index.html";
            var full = Path.GetFullPath(Path.Combine(folder, rel));
            if (!AppCatalog.Inside(folder, full)) return HttpResponse.Forbidden();
            if (Directory.Exists(full)) full = Path.Combine(full, "index.html");
            if (!System.IO.File.Exists(full)) return HttpResponse.Text(NotHere(site + "/" + rel), 404, "text/html; charset=utf-8");
            return HttpResponse.Bytes(System.IO.File.ReadAllBytes(full), HttpServer.MimeOf(full));
        }

        static HttpResponse File(string folder, string name)
        {
            if (!SafeName(Path.GetFileNameWithoutExtension(name)) || name.Contains("..")) return HttpResponse.NotFound();
            var p = Together.Media.Playable.For(Path.Combine(folder, name));
            return System.IO.File.Exists(p) ? HttpResponse.Bytes(System.IO.File.ReadAllBytes(p), HttpServer.MimeOf(p)) : HttpResponse.NotFound();
        }

        static string NotHere(string what) =>
            "<!doctype html><meta charset=utf-8><body style='font:16px system-ui;padding:2em;color:#555'><h2>Nothing here</h2><p>There's nothing at <b>" +
            System.Net.WebUtility.HtmlEncode(what) + "</b>. The app may have been taken out of the house.</p>";

        // ------------------------------------------------------------------ the apps with their pages (search, AI)

        string SitesJson()
        {
            var arr = new JArray();
            foreach (var a in AppCatalog.All())
            {
                var meta = new JObject
                {
                    ["site"] = a.id, ["app"] = a.id, ["title"] = a.name, ["name"] = a.name, ["description"] = a.description, ["icon"] = a.icon, ["iconFile"] = a.iconFile, ["colour"] = a.colour,
                    ["keywords"] = a.keywords, ["hidden"] = a.hidden || a.system, ["category"] = a.category,
                };
                if (a.ai != null) meta["ai"] = a.ai;
                // page titles and some text, so searches find things inside apps too
                var pages = new JArray();
                foreach (var f in Directory.GetFiles(a.folder, "*.html", SearchOption.AllDirectories).Take(40))
                {
                    try
                    {
                        string html = System.IO.File.ReadAllText(f);
                        var title = System.Text.RegularExpressions.Regex.Match(html, "<title>(.*?)</title>", System.Text.RegularExpressions.RegexOptions.Singleline | System.Text.RegularExpressions.RegexOptions.IgnoreCase).Groups[1].Value;
                        string text = System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(html, "<(script|style)[^>]*>.*?</\\1>", " ", System.Text.RegularExpressions.RegexOptions.Singleline | System.Text.RegularExpressions.RegexOptions.IgnoreCase), "<[^>]+>", " ");
                        text = System.Text.RegularExpressions.Regex.Replace(text, "\\s+", " ").Trim();
                        pages.Add(new JObject { ["path"] = "/" + a.id + "/" + f.Substring(a.folder.Length + 1).Replace('\\', '/'), ["title"] = title, ["text"] = text.Length > 600 ? text.Substring(0, 600) : text });
                    }
                    catch (Exception) { }
                }
                meta["pages"] = pages;
                arr.Add(meta);
            }
            return arr.ToString(Formatting.None);
        }

        // ------------------------------------------------------------------ the App Store's calls

        /// <summary>How far an app's data has got (0 if nothing was ever done in it).</summary>
        public long SeqOf(string app) { var d = Data(app); lock (_lock) return d.seq; }

        /// <summary>Things others added to the app since this person last opened it (in its badge lists, or all).</summary>
        int NewFor(AppCatalog.App a, string who, long seen)
        {
            var d = Data(a.id);
            var only = a.badgeLists?.Select(x => (string)x).ToHashSet();
            lock (_lock)
                return d.lists.Where(l => only == null || only.Contains(l.Key)).Sum(l => l.Value.Count(i => i.made > seen && i.by != who));
        }

        HttpResponse AppsApi(string[] p, HttpRequest req, string who, bool host)
        {
            if (p.Length == 0 && req.Method == "GET")
            {
                var mine = AppCatalog.InstalledOf(who, SeqOf);
                var arr = new JArray();
                foreach (var a in AppCatalog.All().Where(x => !x.hidden && !x.system))
                {
                    mine.TryGetValue(a.id, out var m);
                    bool inst = m != null && m.installed;
                    if (inst && host && m.build != a.build) { AppCatalog.UpToDate(who, a.id, a.build); m.build = a.build; }
                    arr.Add(new JObject
                    {
                        ["id"] = a.id, ["name"] = a.name, ["icon"] = a.icon, ["iconFile"] = a.iconFile, ["colour"] = a.colour,
                        ["description"] = a.description, ["about"] = a.about, ["category"] = a.category, ["author"] = a.author,
                        ["version"] = a.version, ["build"] = a.build, ["size"] = a.size, ["files"] = a.files, ["origin"] = a.origin,
                        ["added"] = a.added, ["start"] = a.start, ["starter"] = AppCatalog.Starter(a),
                        ["installed"] = inst, ["installedBuild"] = inst ? m.build : null, ["update"] = inst && m.build != a.build,
                        ["badge"] = inst ? NewFor(a, who, m.seen) : 0,
                    });
                }
                return HttpResponse.Json(new JObject { ["host"] = host, ["me"] = who, ["house"] = Together.Net.Identity.Print ?? "", ["apps"] = arr }.ToString(Formatting.None));
            }
            if (p.Length < 2 || !SafeName(p[0])) return HttpResponse.NotFound();
            var app = AppCatalog.Get(p[0]);
            if (app == null || app.system) return HttpResponse.Text("There's no such app in the house.", 404);
            switch (p[1])
            {
                case "package" when req.Method == "GET":
                {
                    var pkg = AppCatalog.Package(app);
                    return pkg == null ? HttpResponse.Text("That app is too big to send.", 413) : HttpResponse.Bytes(pkg, "application/json");
                }
                case "install" when req.Method == "POST":
                {
                    string build = null;
                    try { build = (string)JObject.Parse(req.Body.Length == 0 ? "{}" : req.Text)["build"]; } catch (Exception) { }
                    AppCatalog.Install(who, app.id, string.IsNullOrEmpty(build) ? app.build : build, SeqOf(app.id));
                    Debug.Log($"[Apps] {who} installed {app.id} ({app.build})");
                    return HttpResponse.Json("true");
                }
                case "remove" when req.Method == "POST":
                    AppCatalog.Uninstall(who, app.id);
                    Debug.Log($"[Apps] {who} took {app.id} off their phone");
                    return HttpResponse.Json("true");
                case "opened" when req.Method == "POST":
                    AppCatalog.Opened(who, app.id, SeqOf(app.id));
                    return HttpResponse.Json("true");
            }
            return HttpResponse.NotFound();
        }

        // ------------------------------------------------------------------ notifications

        readonly Dictionary<string, DateTime> _lastNote = new Dictionary<string, DateTime>();

        /// <summary>Sends a notification from an app to these people (not the one who caused it), if they have it.</summary>
        void Tell(string site, IEnumerable<string> to, string who, string text)
        {
            if (Notify == null || string.IsNullOrWhiteSpace(text)) return;
            var app = AppCatalog.Get(site);
            if (app == null) return;
            var names = to.Where(n => !string.IsNullOrEmpty(n) && n != who).Distinct().Where(n => AppCatalog.HasInstalled(n, site)).ToList();
            if (names.Count == 0) return;
            text = text.Trim();
            if (text.Length > 160) text = text.Substring(0, 157) + "…";
            Notify(site, names, app.name, text);
        }

        /// <summary>The app's own rules (its app.json's "notify") for something just added or reacted to.</summary>
        void NotifyRules(string site, SiteData d, string list, Item item, string who, string emoji, Func<IEnumerable<string>> players)
        {
            var app = AppCatalog.Get(site);
            if (!(app?.notify is JArray rules)) return;
            foreach (var r in rules.OfType<JObject>())
            {
                try
                {
                    string say = (string)r["say"];
                    if (string.IsNullOrEmpty(say)) continue;
                    if (emoji != null)
                    {
                        // a reaction: its author hears of it
                        if ((string)r["react"] != list) continue;
                        Tell(site, new[] { item.by }, who, Fill(say, item, null, who, emoji));
                        continue;
                    }
                    if ((string)r["list"] != list) continue;
                    string to = (string)r["to"] ?? "";
                    if (to == "everyone") { Tell(site, players(), who, Fill(say, item, null, who, null)); continue; }
                    // "to": another list, "field": the field naming one of its items: that item's author hears of it
                    string field = (string)r["field"];
                    string parentId = field != null ? (string)item.data?[field] : null;
                    Item parent;
                    lock (_lock) parent = parentId != null && d.lists.TryGetValue(to, out var pl) ? pl.FirstOrDefault(x => x.id == parentId) : null;
                    if (parent == null) continue;
                    var also = new List<string> { parent.by };
                    // "others": everyone else who added to the same thing hears too (a forum thread's other repliers)
                    if ((bool?)r["others"] == true) lock (_lock) also.AddRange(d.lists[list].Where(x => (string)x.data?[field] == parentId).Select(x => x.by));
                    Tell(site, also, who, Fill(say, item, parent, who, null));
                }
                catch (Exception e) { Debug.LogWarning($"[Apps] {site}'s notify rule: {e.Message}"); }
            }
        }

        /// <summary>"{by} replied to {parent.title}: {body}" with the item's (and its parent's) fields filled in.</summary>
        static string Fill(string say, Item item, Item parent, string who, string emoji)
        {
            return System.Text.RegularExpressions.Regex.Replace(say, "\\{([a-zA-Z0-9_.]+)\\}", m =>
            {
                string k = m.Groups[1].Value;
                if (k == "by") return who;
                if (k == "emoji") return emoji ?? "";
                var src = item;
                if (k.StartsWith("parent.")) { src = parent; k = k.Substring(7); }
                var v = src?.data?[k];
                string s = v == null ? "" : v.Type == JTokenType.String ? (string)v : v.ToString(Formatting.None);
                return s.Length > 80 ? s.Substring(0, 77) + "…" : s;
            });
        }

        // ------------------------------------------------------------------ the data API

        SiteData Data(string site)
        {
            lock (_lock)
            {
                if (_data.TryGetValue(site, out var d)) return d;
                d = new SiteData();
                try
                {
                    var p = Path.Combine(DataFolder, site, "data.json");
                    if (System.IO.File.Exists(p)) d = JsonConvert.DeserializeObject<SiteData>(System.IO.File.ReadAllText(p)) ?? new SiteData();
                }
                catch (Exception e) { Debug.LogWarning($"[Sites] {site}'s data couldn't be read: {e.Message}"); }
                _data[site] = d;
                return d;
            }
        }

        void Changed(string site, SiteData d)
        {
            TaskCompletionSource<bool> w;
            lock (_lock)
            {
                d.seq++;
                _dirty.Add(site);
                _waiters.TryGetValue(site, out w);
                _waiters.Remove(site);
            }
            w?.TrySetResult(true);
        }

        /// <summary>Writes changed apps' data to disk (called now and then by the hub).</summary>
        public void SaveSoon(bool now = false)
        {
            if (!now && (DateTime.UtcNow - _savedAt).TotalSeconds < 2) return;
            _savedAt = DateTime.UtcNow;
            List<string> sites;
            lock (_lock) { sites = _dirty.ToList(); _dirty.Clear(); }
            foreach (var s in sites)
            {
                try
                {
                    string json;
                    lock (_lock) json = JsonConvert.SerializeObject(_data[s]);
                    Directory.CreateDirectory(Path.Combine(DataFolder, s));
                    System.IO.File.WriteAllText(Path.Combine(DataFolder, s, "data.json"), json);
                }
                catch (Exception e) { Debug.LogWarning($"[Sites] {s}'s data couldn't be saved: {e.Message}"); }
            }
        }

        static JObject ItemJson(Item i)
        {
            var o = new JObject { ["id"] = i.id, ["seq"] = i.seq, ["by"] = i.by, ["time"] = i.time };
            if (i.data != null) foreach (var p in i.data.Properties()) if (!o.ContainsKey(p.Name)) o[p.Name] = p.Value;
            var r = new JObject();
            foreach (var kv in i.reactions) r[kv.Key] = new JArray(kv.Value);
            o["reactions"] = r;
            return o;
        }

        static JObject Body(HttpRequest req, out bool isForm)
        {
            isForm = false;
            string type = req.Header("Content-Type") ?? "";
            if (type.StartsWith("application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase))
            {
                isForm = true;
                var o = new JObject();
                foreach (var part in req.Text.Split('&'))
                {
                    if (part.Length == 0) continue;
                    int eq = part.IndexOf('=');
                    string k = Uri.UnescapeDataString((eq < 0 ? part : part.Substring(0, eq)).Replace('+', ' '));
                    string v = eq < 0 ? "" : Uri.UnescapeDataString(part.Substring(eq + 1).Replace('+', ' '));
                    o[k] = v;
                }
                return o;
            }
            try { return req.Body.Length == 0 ? new JObject() : JObject.Parse(req.Text); }
            catch (Exception) { return null; }
        }

        async Task<HttpResponse> Api(string site, string[] p, HttpRequest req, string who, bool host, Func<IEnumerable<string>> players)
        {
            var d = Data(site);
            string op = p.Length > 0 ? p[0] : "";
            switch (op)
            {
                case "me":
                    return HttpResponse.Json(new JObject { ["name"] = who, ["host"] = host, ["players"] = new JArray(players().ToArray()) }.ToString(Formatting.None));

                case "wait":
                {
                    long since = long.TryParse(req.Param("since"), out var s) ? s : -1;
                    Task wait;
                    lock (_lock)
                    {
                        if (d.seq > since) return HttpResponse.Json($"{{\"seq\":{d.seq}}}");
                        if (!_waiters.TryGetValue(site, out var tcs)) _waiters[site] = tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                        wait = tcs.Task;
                    }
                    await Task.WhenAny(wait, Task.Delay(25000));
                    lock (_lock) return HttpResponse.Json($"{{\"seq\":{d.seq}}}");
                }

                case "notify":
                {
                    // an app's own notification: to some people in the room (or everyone), at most one every few seconds
                    if (req.Method != "POST") return HttpResponse.NotFound();
                    var body = Body(req, out _);
                    string text = (string)body?["text"];
                    if (string.IsNullOrWhiteSpace(text)) return HttpResponse.Text("Say something", 400);
                    lock (_lock)
                    {
                        string key = site + "|" + who;
                        if (_lastNote.TryGetValue(key, out var last) && (DateTime.UtcNow - last).TotalSeconds < 4) return HttpResponse.Text("Too many notifications", 429);
                        _lastNote[key] = DateTime.UtcNow;
                    }
                    var to = body["to"] is JArray ta ? ta.Select(x => (string)x).ToList() : players().ToList();
                    Tell(site, to.Where(n => players().Contains(n)), who, text);
                    return HttpResponse.Json("true");
                }

                case "kv":
                {
                    if (p.Length < 2 || !SafeName(p[1])) return HttpResponse.NotFound();
                    if (req.Method == "GET")
                        lock (_lock) return HttpResponse.Json(d.kv.TryGetValue(p[1], out var v) ? v.ToString(Formatting.None) : "null");
                    JToken val;
                    try { val = req.Body.Length == 0 ? JValue.CreateNull() : JToken.Parse(req.Text); } catch (Exception) { return HttpResponse.Text("Not JSON", 400); }
                    if (req.Body.Length > 256 * 1024) return HttpResponse.Text("Too big", 413);
                    lock (_lock) d.kv[p[1]] = val;
                    Changed(site, d);
                    return HttpResponse.Json("true");
                }

                case "upload":
                {
                    if (req.Method != "POST" || req.Body.Length == 0) return HttpResponse.Text("Send the file as the body", 400);
                    if (req.Body.Length > MaxUpload) return HttpResponse.Text("Too big", 413);
                    string ext = (req.Header("Content-Type") ?? "") switch
                    {
                        var t when t.StartsWith("image/png") => ".png",
                        var t when t.StartsWith("image/jpeg") => ".jpg",
                        var t when t.StartsWith("image/gif") => ".gif",
                        var t when t.StartsWith("image/webp") => ".webp",
                        var t when t.StartsWith("video/mp4") => ".mp4",
                        var t when t.StartsWith("video/webm") => ".webm",
                        var t when t.StartsWith("audio/wav") => ".wav",
                        var t when t.StartsWith("audio/mpeg") => ".mp3",
                        var t when t.StartsWith("audio/ogg") => ".ogg",
                        _ => null,
                    };
                    if (ext == null) return HttpResponse.Text("Pictures, videos and sound only", 400);
                    string name = Guid.NewGuid().ToString("N") + ext;
                    var folder = Path.Combine(DataFolder, site, "files");
                    Directory.CreateDirectory(folder);
                    System.IO.File.WriteAllBytes(Path.Combine(folder, name), req.Body);
                    return HttpResponse.Json(new JObject { ["url"] = $"/{site}/files/{name}" }.ToString(Formatting.None));
                }

                case "list":
                {
                    if (p.Length < 2 || !SafeName(p[1])) return HttpResponse.NotFound();
                    string list = p[1];
                    if (p.Length == 2 && req.Method == "GET")
                    {
                        long since = long.TryParse(req.Param("since"), out var s) ? s : -1;
                        int limit = int.TryParse(req.Param("limit"), out var l) ? Mathf.Clamp(l, 1, 1000) : 500;
                        lock (_lock)
                        {
                            var items = d.lists.TryGetValue(list, out var li) ? li : new List<Item>();
                            var arr = new JArray(items.Where(i => i.seq > since).Reverse().Take(limit).Reverse().Select(ItemJson));
                            return HttpResponse.Json(new JObject { ["seq"] = d.seq, ["items"] = arr }.ToString(Formatting.None));
                        }
                    }
                    if (p.Length == 2 && req.Method == "POST")
                    {
                        var body = Body(req, out bool form);
                        if (body == null) return HttpResponse.Text("Not JSON", 400);
                        if (req.Body.Length > 256 * 1024) return HttpResponse.Text("Too big", 413);
                        string back = (string)body["_back"];
                        body.Remove("_back");
                        Item item;
                        lock (_lock)
                        {
                            if (!d.lists.TryGetValue(list, out var li)) d.lists[list] = li = new List<Item>();
                            item = new Item { id = Guid.NewGuid().ToString("N").Substring(0, 12), seq = d.seq + 1, made = d.seq + 1, by = who, time = PhoneData.Now, data = body };
                            li.Add(item);
                            if (li.Count > 5000) li.RemoveRange(0, li.Count - 5000);
                        }
                        Changed(site, d);
                        NotifyRules(site, d, list, item, who, null, players);
                        if (form) return HttpResponse.Redirect(SafeBack(back, req, site));
                        lock (_lock) return HttpResponse.Json(ItemJson(item).ToString(Formatting.None));
                    }
                    if (p.Length == 4 && req.Method == "POST")
                    {
                        string id = p[2], action = p[3];
                        var body = Body(req, out bool form) ?? new JObject();
                        Item item;
                        string reacted = null;
                        lock (_lock)
                        {
                            if (!d.lists.TryGetValue(list, out var li)) return HttpResponse.NotFound();
                            item = li.FirstOrDefault(x => x.id == id);
                            if (item == null) return HttpResponse.NotFound();
                            switch (action)
                            {
                                case "update":
                                    if (item.by != who && !host) return HttpResponse.Forbidden();
                                    body.Remove("_back");
                                    item.data ??= new JObject();
                                    item.data.Merge(body);
                                    item.seq = d.seq + 1;
                                    break;
                                case "delete":
                                    if (item.by != who && !host) return HttpResponse.Forbidden();
                                    li.Remove(item);
                                    break;
                                case "react":
                                {
                                    string emoji = ((string)body["emoji"] ?? "♥").Trim();
                                    if (emoji.Length == 0 || emoji.Length > 16) return HttpResponse.Text("Bad reaction", 400);
                                    if (!item.reactions.TryGetValue(emoji, out var whoList)) item.reactions[emoji] = whoList = new List<string>();
                                    if (whoList.Contains(who)) whoList.Remove(who); else { whoList.Add(who); reacted = emoji; }
                                    if (whoList.Count == 0) item.reactions.Remove(emoji);
                                    item.seq = d.seq + 1;
                                    break;
                                }
                                default: return HttpResponse.NotFound();
                            }
                        }
                        Changed(site, d);
                        if (reacted != null) NotifyRules(site, d, list, item, who, reacted, players);
                        if (form) return HttpResponse.Redirect(SafeBack((string)body["_back"], req, site));
                        return HttpResponse.Json("true");
                    }
                    return HttpResponse.NotFound();
                }
            }
            return HttpResponse.NotFound();
        }

        static string SafeBack(string back, HttpRequest req, string site)
        {
            // only ever back to a page of the same app
            if (!string.IsNullOrEmpty(back) && back.StartsWith("/" + site + "/")) return back;
            var refr = req.Header("X-Page") ?? req.Header("Referer");
            if (!string.IsNullOrEmpty(refr) && Uri.TryCreate(refr, UriKind.Absolute, out var u) && u.AbsolutePath.StartsWith("/" + site + "/")) return u.PathAndQuery;
            return "/" + site + "/";
        }
    }
}
