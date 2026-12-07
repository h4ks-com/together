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
    /// The in-game websites, on the host's computer. Every site is a folder of files under Web/Sites (HTML, CSS,
    /// JavaScript, pictures): nothing a site contains ever runs outside the browser. What people do on a site (posts,
    /// likes, scores, uploads) is kept here by the host in a small per-site store, and every page can use it:
    ///
    ///   GET  /{site}/api/me                         who I am, and who is in the room
    ///   GET  /{site}/api/list/{name}?since=N        the items of a list (newer than N)
    ///   POST /{site}/api/list/{name}                add an item (JSON body, or an ordinary form; a form is sent back
    ///                                               to the page it came from, or to its _back field)
    ///   POST /{site}/api/list/{name}/{id}/update    change an item (its author, or the host)
    ///   POST /{site}/api/list/{name}/{id}/delete    remove it (its author, or the host)
    ///   POST /{site}/api/list/{name}/{id}/react     toggle a reaction ({"emoji": "..."})
    ///   GET|POST /{site}/api/kv/{key}               a shared value anyone can read and set
    ///   GET  /{site}/api/wait?since=N               waits (up to 25 s) until something on the site changes
    ///   POST /{site}/api/upload                     a file (raw body); answers {"url": ...}
    ///   GET  /{site}/files/{name}                   an uploaded file
    ///   GET  /api/sites                             every site, for the search engine
    /// </summary>
    public class SiteStore
    {
        public static string SitesFolder
        {
            get
            {
                var built = Path.Combine(Together.Platform.GameFolder, "Web", "Sites");
                if (Directory.Exists(built)) return built;
                return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Web_src", "Sites"));      // in the editor
            }
        }

        static string DataFolder => Path.Combine(Application.persistentDataPath, "sites-data");
        public const long MaxUpload = 60L * 1024 * 1024;

        class Item
        {
            public string id;
            public long seq;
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

        /// <summary>Answers one request for an in-game site, made by player <paramref name="who"/>.</summary>
        public async Task<HttpResponse> Handle(HttpRequest req, string who, bool whoIsHost, Func<IEnumerable<string>> players)
        {
            var parts = req.Path.Trim('/').Split('/');
            if (req.Path == "/api/sites") return HttpResponse.Json(SitesJson());
            if (parts.Length == 0 || !SafeName(parts[0])) return HttpResponse.NotFound();
            string site = parts[0];
            string folder = Path.Combine(SitesFolder, site);
            if (!Directory.Exists(folder)) return HttpResponse.Text(NotHere(site), 404, "text/html; charset=utf-8");

            if (parts.Length >= 2 && parts[1] == "api") return await Api(site, parts.Skip(2).ToArray(), req, who, whoIsHost, players);
            if (parts.Length == 3 && parts[1] == "files") return File(Path.Combine(DataFolder, site, "files"), parts[2]);

            // a static file of the site
            string rel = string.Join("/", parts.Skip(1));
            if (rel.Length == 0 || req.Path.EndsWith("/")) rel = (rel.Length > 0 ? rel.TrimEnd('/') + "/" : "") + "index.html";
            var full = Path.GetFullPath(Path.Combine(folder, rel));
            if (!full.StartsWith(Path.GetFullPath(folder) + Path.DirectorySeparatorChar)) return HttpResponse.Forbidden();
            if (Directory.Exists(full)) full = Path.Combine(full, "index.html");
            if (!System.IO.File.Exists(full)) return HttpResponse.Text(NotHere(site + "/" + rel), 404, "text/html; charset=utf-8");
            return HttpResponse.Bytes(System.IO.File.ReadAllBytes(full), HttpServer.MimeOf(full));
        }

        static HttpResponse File(string folder, string name)
        {
            if (!SafeName(Path.GetFileNameWithoutExtension(name)) || name.Contains("..")) return HttpResponse.NotFound();
            var p = Path.Combine(folder, name);
            return System.IO.File.Exists(p) ? HttpResponse.Bytes(System.IO.File.ReadAllBytes(p), HttpServer.MimeOf(p)) : HttpResponse.NotFound();
        }

        static string NotHere(string what) =>
            "<!doctype html><meta charset=utf-8><body style='font:16px system-ui;padding:2em;color:#555'><h2>Nothing here</h2><p>There's no page at <b>" +
            System.Net.WebUtility.HtmlEncode(what) + "</b>.</p><p><a href='/search/'>Back to search</a></p>";

        // ------------------------------------------------------------------ the sites list (for the search engine)

        string SitesJson()
        {
            var arr = new JArray();
            if (!Directory.Exists(SitesFolder)) return arr.ToString();
            foreach (var dir in Directory.GetDirectories(SitesFolder))
            {
                string name = Path.GetFileName(dir);
                if (!SafeName(name)) continue;
                var meta = new JObject { ["site"] = name, ["title"] = name, ["description"] = "" };
                try
                {
                    var m = Path.Combine(dir, "site.json");
                    if (System.IO.File.Exists(m)) foreach (var p in JObject.Parse(System.IO.File.ReadAllText(m)).Properties()) meta[p.Name] = p.Value;
                }
                catch (Exception) { }
                // page titles and some text, so searches find things inside sites too
                var pages = new JArray();
                foreach (var f in Directory.GetFiles(dir, "*.html", SearchOption.AllDirectories).Take(40))
                {
                    try
                    {
                        string html = System.IO.File.ReadAllText(f);
                        var title = System.Text.RegularExpressions.Regex.Match(html, "<title>(.*?)</title>", System.Text.RegularExpressions.RegexOptions.Singleline | System.Text.RegularExpressions.RegexOptions.IgnoreCase).Groups[1].Value;
                        string text = System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(html, "<(script|style)[^>]*>.*?</\\1>", " ", System.Text.RegularExpressions.RegexOptions.Singleline | System.Text.RegularExpressions.RegexOptions.IgnoreCase), "<[^>]+>", " ");
                        text = System.Text.RegularExpressions.Regex.Replace(text, "\\s+", " ").Trim();
                        pages.Add(new JObject { ["path"] = "/" + name + "/" + f.Substring(dir.Length + 1).Replace('\\', '/'), ["title"] = title, ["text"] = text.Length > 600 ? text.Substring(0, 600) : text });
                    }
                    catch (Exception) { }
                }
                meta["pages"] = pages;
                arr.Add(meta);
            }
            return arr.ToString(Formatting.None);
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

        /// <summary>Writes changed sites to disk (called now and then by the hub).</summary>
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
                            item = new Item { id = Guid.NewGuid().ToString("N").Substring(0, 12), seq = d.seq + 1, by = who, time = PhoneData.Now, data = body };
                            li.Add(item);
                            if (li.Count > 5000) li.RemoveRange(0, li.Count - 5000);
                        }
                        Changed(site, d);
                        if (form) return HttpResponse.Redirect(SafeBack(back, req, site));
                        lock (_lock) return HttpResponse.Json(ItemJson(item).ToString(Formatting.None));
                    }
                    if (p.Length == 4 && req.Method == "POST")
                    {
                        string id = p[2], action = p[3];
                        var body = Body(req, out bool form) ?? new JObject();
                        lock (_lock)
                        {
                            if (!d.lists.TryGetValue(list, out var li)) return HttpResponse.NotFound();
                            var item = li.FirstOrDefault(x => x.id == id);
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
                                    if (whoList.Contains(who)) whoList.Remove(who); else whoList.Add(who);
                                    if (whoList.Count == 0) item.reactions.Remove(emoji);
                                    item.seq = d.seq + 1;
                                    break;
                                }
                                default: return HttpResponse.NotFound();
                            }
                        }
                        Changed(site, d);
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
            // only ever back to a page of the same site
            if (!string.IsNullOrEmpty(back) && back.StartsWith("/" + site + "/")) return back;
            var refr = req.Header("X-Page") ?? req.Header("Referer");
            if (!string.IsNullOrEmpty(refr) && Uri.TryCreate(refr, UriKind.Absolute, out var u) && u.AbsolutePath.StartsWith("/" + site + "/")) return u.PathAndQuery;
            return "/" + site + "/";
        }
    }
}
