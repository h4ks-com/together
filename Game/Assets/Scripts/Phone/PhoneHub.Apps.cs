using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Net;
using UnityEngine;

namespace Together.Phone
{
    /// <summary>
    /// The phone's apps: the App Store's side of the phone. The host's game keeps the house's apps and who has which
    /// (AppCatalog, SiteStore); this player's phone asks for the list, gets and removes apps, and opens them. A guest
    /// keeps a copy of each app they get (its files, from the host), so its pages come from their own computer; what
    /// they do in it still goes to the host. Apps' notifications arrive here too.
    /// </summary>
    public partial class PhoneHub
    {
        void AppsStart()
        {
            // the host's apps tell people things (a reply to their thread, a like): delivered from the main thread
            _store.Notify = (app, names, title, body) => MainThread.Run(() => SendAppNotes(app, names, title, body));
        }

        bool AmHost => _net == null || !_net.InRoom || _net.IsHost;

        /// <summary>An App Store call (the list, getting or removing an app) for this player: answered here when this game
        /// is the host, otherwise by the host's. These carry no app code, so they don't need the web safety lock.</summary>
        async Task<HttpResponse> AppsCall(string method, string path, byte[] body = null)
        {
            var req = new HttpRequest { Method = method, Path = path, Body = body ?? Array.Empty<byte>() };
            if (body != null) req.Headers["Content-Type"] = "application/json";
            if (AmHost) return await Task.Run(() => _store.Handle(req, Me, true, () => RoomNames()));
            return await AskHost(req);
        }

        // ------------------------------------------------------------------ a guest's own copies of the house's apps

        /// <summary>The house's computer (its host's), told with the App Store's list: a guest's copies are kept per house.</summary>
        string _housePrint;

        /// <summary>Where this guest keeps its copies of this house's apps (one folder per house, by the host's computer).</summary>
        string CacheDir(string app)
        {
            if (AmHost) { _housePrint = null; return null; }      // (out of the room: the next house tells its own)
            if (!SiteStore.SafeName(app)) return null;
            string print = _housePrint;
            if (string.IsNullOrEmpty(print)) return null;
            return Path.Combine(AppCatalog.CacheFolder, AppCatalog.IdFor(print), app);
        }

        string CachedBuild(string app)
        {
            var dir = CacheDir(app);
            try { return dir != null && File.Exists(Path.Combine(dir, ".build")) ? File.ReadAllText(Path.Combine(dir, ".build")).Trim() : null; }
            catch (Exception) { return null; }
        }

        /// <summary>A guest's request for a file of an app it has a copy of: from the copy (null: ask the host).</summary>
        HttpResponse ServeCached(HttpRequest req)
        {
            if (req.Method != "GET") return null;
            var parts = req.Path.Trim('/').Split('/');
            if (parts.Length == 0 || (parts.Length >= 2 && (parts[1] == "api" || parts[1] == "files")) || parts[0] == "api") return null;
            var dir = CacheDir(parts[0]);
            if (dir == null || !File.Exists(Path.Combine(dir, ".build"))) return null;
            var res = SiteStore.StaticFile(dir, parts[0], parts, req.Path);
            return res.Status == 200 ? res : null;
        }

        /// <summary>Gets (or updates) an app: the host just notes it; a guest first fetches its files from the host.</summary>
        async Task<(bool ok, string said)> GetApp(string id)
        {
            if (!SiteStore.SafeName(id)) return (false, "there's no such app");
            string build = null;
            if (!AmHost)
            {
                var dir = CacheDir(id);
                if (dir == null) return (false, "the host's game isn't answering");
                var res = await AskHost(new HttpRequest { Method = "GET", Path = $"/api/apps/{id}/package" });
                if (res.Status != 200) return (false, res.Status == 413 ? "that app is too big to send" : "the host's game didn't send it");
                try
                {
                    var pkg = JObject.Parse(Encoding.UTF8.GetString(res.Body));
                    build = (string)pkg["build"];
                    string tmp = dir + ".new";
                    if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
                    Directory.CreateDirectory(tmp);
                    foreach (var f in ((JObject)pkg["files"]).Properties())
                    {
                        var full = Path.GetFullPath(Path.Combine(tmp, f.Name));
                        if (f.Name.Contains("..") || !AppCatalog.Inside(tmp, full)) continue;
                        Directory.CreateDirectory(Path.GetDirectoryName(full));
                        File.WriteAllBytes(full, Convert.FromBase64String((string)f.Value));
                    }
                    File.WriteAllText(Path.Combine(tmp, ".build"), build ?? "");
                    if (Directory.Exists(dir)) Directory.Delete(dir, true);
                    Directory.Move(tmp, dir);
                    Debug.Log($"[Apps] got {id} from the host ({res.Body.Length / 1024} KB, build {build})");
                }
                catch (Exception e) { Debug.LogWarning($"[Apps] {id} couldn't be kept: {e.Message}"); return (false, "it couldn't be saved on this computer"); }
            }
            var r = await AppsCall("POST", $"/api/apps/{id}/install", Encoding.UTF8.GetBytes(new JObject { ["build"] = build }.ToString(Formatting.None)));
            return r.Status == 200 ? (true, null) : (false, Encoding.UTF8.GetString(r.Body));
        }

        async Task<(bool ok, string said)> RemoveApp(string id)
        {
            if (!SiteStore.SafeName(id)) return (false, "there's no such app");
            var r = await AppsCall("POST", $"/api/apps/{id}/remove", Array.Empty<byte>());
            var dir = CacheDir(id);
            try { if (dir != null && Directory.Exists(dir)) Directory.Delete(dir, true); } catch (Exception) { }
            return r.Status == 200 ? (true, null) : (false, Encoding.UTF8.GetString(r.Body));
        }

        /// <summary>The App Store's list for this player, with what this computer keeps of each.</summary>
        async Task<JObject> AppsList()
        {
            var r = await AppsCall("GET", "/api/apps");
            if (r.Status != 200) return new JObject { ["error"] = "The house's App Store isn't answering.", ["apps"] = new JArray() };
            var o = JObject.Parse(Encoding.UTF8.GetString(r.Body));
            KeepIconNames(o);
            if (!AmHost && !string.IsNullOrEmpty((string)o["house"])) _housePrint = (string)o["house"];
            foreach (var a in (JArray)o["apps"])
            {
                var cached = CachedBuild((string)a["id"]);
                if (cached != null) a["cached"] = cached;
            }
            o["manage"] = AmHost;
            o["test"] = AppCatalog.TestFolder;
            return o;
        }

        /// <summary>The phone's App Store calls (from the phone's screen or a computer's desktop).</summary>
        public async Task<HttpResponse> AppsBridge(string op, JObject a)
        {
            string S(string k) => ((string)a[k] ?? "").Trim();
            JObject Said(bool ok, string said) => new JObject { ["ok"] = ok, ["said"] = said };
            async Task<HttpResponse> Host(Func<JObject> f)
            {
                if (!AmHost) return HttpResponse.Json(Said(false, "only the host can change the house's apps").ToString(Formatting.None));
                var o = await Task.Run(f);
                if ((bool?)o["ok"] == true) await MainThread.Run(AppsChanged);
                return HttpResponse.Json(o.ToString(Formatting.None));
            }
            switch (op)
            {
                case "apps": return HttpResponse.Json((await AppsList()).ToString(Formatting.None));
                case "appsget":
                {
                    var (ok, said) = await GetApp(S("id"));
                    if (ok) await MainThread.Run(Changed);
                    return HttpResponse.Json(Said(ok, said).ToString(Formatting.None));
                }
                case "appsremove":
                {
                    var (ok, said) = await RemoveApp(S("id"));
                    if (ok) await MainThread.Run(Changed);
                    return HttpResponse.Json(Said(ok, said).ToString(Formatting.None));
                }
                case "appsopened":
                    await AppsCall("POST", $"/api/apps/{S("id")}/opened", Array.Empty<byte>());
                    return HttpResponse.Json("true");

                // ---- the host's tools: the house's apps folder, on the host's own computer
                case "appsfolder": return await Host(() => Said(true, AppCatalog.OpenFolder()));
                case "appsfind":
                    if (!AmHost) return HttpResponse.Json(Said(false, "only the host can change the house's apps").ToString(Formatting.None));
                    return HttpResponse.Json(await Task.Run(() => new JObject
                    {
                        ["found"] = new JArray(AppCatalog.Candidates().Select(c => new JObject
                        {
                            ["path"] = c.path, ["id"] = c.app.id, ["name"] = c.app.name, ["description"] = c.app.description, ["icon"] = c.app.icon,
                            ["author"] = c.app.author, ["version"] = c.app.version, ["size"] = c.app.size, ["replaces"] = AppCatalog.All(true).Any(x => x.id == c.app.id),
                        })),
                        ["folder"] = AppCatalog.HouseFolder,
                    }.ToString(Formatting.None)));
                case "appsadd": return await Host(() => { var said = AppCatalog.Add(S("path")); return Said(said.EndsWith("App Store"), said); });
                case "appsnew":
                    return await Host(() =>
                    {
                        var said = AppCatalog.NewApp(S("name"), out var id);
                        if (id != null) AppCatalog.OpenFolder();
                        return new JObject { ["ok"] = id != null, ["said"] = said, ["id"] = id };
                    });
                case "appsdrop": return await Host(() => { var said = AppCatalog.Drop(S("id")); return Said(said.EndsWith("App Store"), said); });
                case "appsrestore": return await Host(() => { var said = AppCatalog.Restore(S("id")); return Said(said.StartsWith("it's back"), said); });
                case "appstakenout":
                    if (!AmHost) return HttpResponse.Json("{\"apps\":[]}");
                    return HttpResponse.Json(await Task.Run(() => new JObject
                    {
                        ["apps"] = new JArray(AppCatalog.TakenOut().Select(x => new JObject { ["id"] = x.id, ["name"] = x.name, ["icon"] = x.icon, ["author"] = x.author, ["version"] = x.version })),
                    }.ToString(Formatting.None)));
            }
            return HttpResponse.NotFound();
        }

        /// <summary>An app's icon (a picture in its folder), for the phone's home screen and the App Store.</summary>
        async Task<HttpResponse> AppIcon(string id)
        {
            int q = id.IndexOf('?');
            if (q >= 0) id = id.Substring(0, q);
            if (!SiteStore.SafeName(id)) return HttpResponse.NotFound();
            HttpResponse res = null;
            string file = null;
            if (AmHost) { var app = AppCatalog.Get(id); file = app?.iconFile; if (file != null) res = SiteStore.StaticFile(app.folder, id, new[] { id }.Concat(file.Split('/')).ToArray(), "/" + id + "/" + file); }
            else
            {
                // the icon's name comes with the list; a guest asks for it as for any file of the app (its own copy first)
                file = _iconNames.TryGetValue(id, out var f) ? f : null;
                if (file != null)
                {
                    var req = new HttpRequest { Method = "GET", Path = "/" + id + "/" + file };
                    res = ServeCached(req) ?? await AskHost(req);
                }
            }
            if (res == null || res.Status != 200 || !(res.Type ?? "").StartsWith("image/")) return HttpResponse.NotFound();
            res.Headers["Content-Security-Policy"] = "default-src 'none'; style-src 'unsafe-inline'; sandbox";
            res.Headers["X-Content-Type-Options"] = "nosniff";
            res.Headers["Cache-Control"] = "max-age=60";
            return res;
        }

        readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> _iconNames = new System.Collections.Concurrent.ConcurrentDictionary<string, string>();

        /// <summary>The house's apps changed (added, taken out): everyone's phone looks again.</summary>
        void AppsChanged()
        {
            if (_net != null && _net.InRoom) _net.SendEnvelope(NetGame.Everyone, "appschanged", "{}");
            AppsNote();
        }

        /// <summary>Tells the phone's screen (quietly) to look at the App Store's list again.</summary>
        void AppsNote()
        {
            lock (_notes) _notes.Add(new JObject { ["kind"] = "apps", ["time"] = PhoneData.Now });
            Changed();
        }

        // ------------------------------------------------------------------ apps' notifications

        void SendAppNotes(string app, List<string> names, string title, string body)
        {
            foreach (var name in names)
            {
                if (name == Me) { AppNote(app, title, body); continue; }
                byte id = _net != null && _net.InRoom ? _net.IdOf(name) : (byte)0xFE;
                if (id != 0xFE) _net.SendEnvelope(id, "appnote", new JObject { ["app"] = app, ["title"] = title, ["body"] = body }.ToString(Formatting.None));
            }
        }

        /// <summary>A notification from an app: on the phone (and the game's screen, unless the phone is up), opening the app.</summary>
        void AppNote(string app, string title, string body)
        {
            if (!SiteStore.SafeName(app ?? "") || string.IsNullOrEmpty(title)) return;
            if (title.Length > 60) title = title.Substring(0, 60);
            if ((body ?? "").Length > 200) body = body.Substring(0, 200);
            Debug.Log($"[Apps] notification from {app}: {title}: {body}");
            if (!(PhoneDevice.Local != null && PhoneDevice.Local.Up) && !(Data != null && Data.S.settings.doNotDisturb))
                Together.UI.Toasts.Show(new Together.UI.Toasts.Toast
                {
                    icon = "sparkle", title = title, body = body, group = "app:" + app, phone = true, seconds = 7f,
                    phoneAt = new JObject { ["app"] = app },
                });
            lock (_notes)
            {
                _notes.Add(new JObject { ["kind"] = "app", ["app"] = app, ["title"] = title, ["body"] = body, ["time"] = PhoneData.Now });
                if (_notes.Count > 20) _notes.RemoveAt(0);
            }
            if (Data == null || !Data.S.settings.doNotDisturb) PhoneDevice.Buzz();
            Notice?.Invoke($"Your phone: {title}: {body}");
            Changed();
        }

        /// <summary>The apps' envelopes: a notification for me, or the house's apps changed.</summary>
        void AppEnvelope(string kind, JObject h)
        {
            if (kind == "appnote" && h != null) AppNote((string)h["app"], (string)h["title"], (string)h["body"]);
            if (kind == "appschanged") AppsNote();
        }

        /// <summary>Remembers each app's icon file from a list (a guest asks the host for icons by these names).</summary>
        internal void KeepIconNames(JObject list)
        {
            foreach (var a in (list["apps"] as JArray) ?? new JArray())
            {
                string id = (string)a["id"], f = (string)a["iconFile"];
                if (id != null && !string.IsNullOrEmpty(f)) _iconNames[id] = f;
            }
        }
    }
}
