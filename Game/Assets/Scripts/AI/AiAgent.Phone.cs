using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Phone;
using UnityEngine;

namespace Together.AI
{
    /// <summary>
    /// Her phone: she texts, sends selfies and photos of what she sees, leaves voice notes in her own voice, calls and
    /// answers calls; and she reads and joins in on the house's apps (posts, comments, likes, her selfies on the
    /// photo feed). Texts and calls reach her as things that happened. When someone has been away from her for a while
    /// she may get in touch, as a friend would, if she has something to say.
    /// </summary>
    public partial class AiAgent
    {
        static IEnumerable<JObject> PhoneTools() => new[]
        {
            Fn("phone_text", "Text someone on your phone (they can be anywhere in the house). Use it when they're not with you, or to send something you'd rather write.", ("person", "their name, or a group chat's name"), ("message", "what you write")),
            Fn("phone_selfie", "Take a selfie and send it to someone, with a caption.", ("person", "their name"), ("caption", "a few words with it, or empty")),
            Fn("phone_photo", "Photograph what you're looking at and send it to someone.", ("person", "their name"), ("caption", "a few words with it, or empty")),
            Fn("phone_voice_note", "Record a voice note in your own voice and send it.", ("person", "their name"), ("words", "what you say in it")),
            Fn("phone_call", "Ring someone. If they pick up, you talk with your voice (say things aloud) wherever they are.", ("person", "their name")),
            Fn("phone_answer", "Pick up the call that's ringing."),
            Fn("phone_decline", "Don't take the call that's ringing."),
            Fn("phone_hang_up", "End the call you're on."),
            Fn("phone_flip_camera", "On a video call: turn your phone round to show them what's in front of you (back), or back to your face (front).", ("to", "back or front")),
            Fn("phone_react", "React to the last thing someone sent you, with an emoji.", ("person", "their name"), ("emoji", "one emoji, e.g. ❤️ 😂 😮 😢 🔥 👍")),
            Fn("phone_read", "Read your recent texts with someone (or a group).", ("person", "their name, or a group chat's name")),
            Fn("send_money", "Send money from your bank account (your phone's bank) to someone: they can be anywhere, even away from the house. For when you mean it: a gift, paying someone back, your share of something, sending back what you were given.", ("person", "their name"), ("amount", "how much, in coins (e.g. 5 or 12.50; money is written ¢12.50)"), ("note", "a few words with it (what it's for), or empty")),
            Fn("phone_apps", "See the apps in the house's App Store, on your phone (the house's own feed, forum, newspaper, videos and more)."),
            Fn("phone_app_read", "Open an app on your phone and read it: what it is and its latest posts, stories, threads or videos (with their ids).", ("app", "the app's name (e.g. forum, news, feed, videos)")),
            Fn("phone_app_post", "Add something in an app: a thread, a reply, a story, a comment. Fields are given as JSON, as phone_app_read describes.", ("app", "the app's name"), ("list", "which list (e.g. threads, posts, stories, comments)"), ("fields", "a JSON object of the fields")),
            Fn("phone_app_react", "Like (or react to) something in an app.", ("app", "the app's name"), ("list", "which list"), ("id", "the item's id"), ("emoji", "❤️ or 👍 usually")),
            Fn("phone_app_selfie", "Post a selfie (or a photo of what you see) on Glimpse, the photo feed app, with a caption.", ("caption", "the caption"), ("kind", "selfie or view")),
        };

        float _lastPhoneAt = -9999f;
        readonly Dictionary<string, float> _apartSince = new Dictionary<string, float>();
        bool _phoneHooked;

        void PhoneHook()
        {
            if (_phoneHooked) return;
            var hub = PhoneHub.Instance;
            if (hub == null) return;
            _phoneHooked = true;
            // a ringing phone can't wait (it rings off after 35 s); texts can
            hub.Notice += what => { ToldInWriting(what); Observe(what, what.Contains("is calling you") ? 3 : 2); };
            hub.MessageArrived += SeeMessage;      // photos: she sees them
        }

        async Task<string> DoPhone(string name, JObject a)
        {
            PhoneHook();
            string Arg(string k) => ((string)a[k] ?? "").Trim();
            var hub = PhoneHub.Instance;
            if (hub == null) return "your phone isn't working";
            _lastPhoneAt = Time.time;
            switch (name)
            {
                case "phone_text":
                {
                    var t = ThreadByName(hub, Arg("person"));
                    if (t == null) return $"you don't have a chat with \"{Arg("person")}\"";
                    if (Arg("message").Length == 0) return "say what you want to write";
                    hub.SendText(t, Arg("message"));
                    _net?.Face("happy", 1.5f);
                    return $"you texted {Arg("person")}: \"{Arg("message")}\"";
                }
                case "phone_selfie":
                case "phone_photo":
                {
                    string who = Person(hub, Arg("person"));
                    if (who == null) return $"\"{Arg("person")}\" isn't in the house";
                    _net?.Face("happy", 2f);
                    var r = hub.SnapFor(who, name == "phone_selfie" ? "selfie" : "view", Arg("caption"));
                    return r == "sent" ? $"you sent {who} {(name == "phone_selfie" ? "a selfie" : "a photo of what you see")}" : r;
                }
                case "phone_voice_note":
                {
                    var t = ThreadByName(hub, Arg("person"));
                    if (t == null) return $"you don't have a chat with \"{Arg("person")}\"";
                    var acc = Together.Talk.Accessibility.Instance;
                    if (acc == null) return "your voice isn't working (no speech)";
                    var tcs = new TaskCompletionSource<float[]>();
                    acc.Speak(Arg("words"), s => tcs.TrySetResult(s));
                    var samples = await Task.WhenAny(tcs.Task, Task.Delay(60000)) == tcs.Task ? tcs.Task.Result : null;
                    if (samples == null || samples.Length == 0) return "the voice note didn't record";
                    var file = hub.StoreVoice(VoiceNotes.Wav(samples, 16000), samples.Length / 16000f);
                    hub.SendMedia(t, file);
                    return $"you sent {Arg("person")} a voice note";
                }
                case "phone_call": return hub.StartCall(Person(hub, Arg("person")) ?? Arg("person"), false);
                case "phone_answer": if (hub.Call.state != "ringing-in") return "nothing's ringing"; hub.AnswerCall(); return $"you picked up; you're talking with {hub.Call.with} now (say things aloud and they hear you wherever they are{(hub.Call.video ? "; it's a video call, so they can see you holding your phone up" : "")})";
                case "phone_decline": if (hub.Call.state != "ringing-in") return "nothing's ringing"; hub.DeclineCall(); return "you let it ring off";
                case "phone_hang_up": if (hub.Call.state == "idle") return "you aren't on a call"; hub.HangUp(); return "you hung up";
                case "phone_flip_camera":
                {
                    if (hub.Call.state != "talking" || !hub.Call.video) return "you aren't on a video call";
                    bool back = !string.Equals((Arg("to") ?? "").Trim(), "front", StringComparison.OrdinalIgnoreCase);
                    hub.FlipCallCamera(back);
                    return back ? $"your phone's turned around: {hub.Call.with} sees what's in front of you (turn to face what you want to show)" : $"{hub.Call.with} sees your face again";
                }
                case "phone_react":
                {
                    var t = ThreadByName(hub, Arg("person"));
                    var m = t == null ? null : hub.Data.Find(t)?.messages.LastOrDefault(x => x.from != hub.Me);
                    if (m == null) return "there's nothing from them to react to";
                    hub.React(m.id, Arg("emoji").Length > 0 ? Arg("emoji") : "❤️");
                    return $"you reacted {Arg("emoji")} to their message";
                }
                case "phone_read":
                {
                    var t = ThreadByName(hub, Arg("person"));
                    var th = t == null ? null : hub.Data.Find(t);
                    if (th == null || th.messages.Count == 0) return "no messages with them yet";
                    hub.MarkRead(t);
                    return string.Join("\n", th.messages.Skip(Math.Max(0, th.messages.Count - 12)).Select(m => $"{(m.from == hub.Me ? "you" : m.from)}: {(m.kind == "text" ? m.text : "[" + m.kind + "] " + m.text)}"));
                }
                case "send_money":
                {
                    // "¢12.50", "12.5", "twelve fifty" (only numbers are understood)
                    var m = Regex.Match(Arg("amount").Replace(",", ""), @"\d+(\.\d+)?");
                    if (!m.Success || !double.TryParse(m.Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var pounds) || pounds < 0.01)
                        return "say how much, in coins (e.g. 5 or 12.50)";
                    if (Arg("person").Length == 0) return "say who to send it to";
                    var (ok, said) = await Together.Cooking.Wallet.SendMine(Arg("person"), pounds, Arg("note"));
                    if (ok) _net?.Face("happy", 1.5f);
                    Debug.Log($"[AI] send_money {Arg("person")} {pounds:0.00}: {said}");
                    return ok ? said + $" You have {Together.Cooking.Food.Money(Together.Cooking.Wallet.Mine)} left." : "it didn't go: " + said;
                }

                // ---------------------------------------------------------- the house's apps (the web_* names are the older ones)
                case "phone_apps":
                case "web_sites":
                {
                    var sites = await SitesJson(hub);
                    if (sites == null) return "the house's App Store isn't answering";
                    return string.Join("\n", sites.Where(s => (bool?)s["hidden"] != true).Select(s => $"{s["site"]}: {s["title"]} — {s["description"]}"));
                }
                case "phone_app_read":
                case "web_read": return await WebRead(hub, AppArg(a));
                case "phone_app_post":
                case "web_post":
                {
                    string site = await AppId(hub, AppArg(a)), list = Arg("list");
                    var ai = site == null ? null : await SiteAi(hub, site);
                    if (ai == null) return $"you can't post in \"{AppArg(a)}\"";
                    if (!(ai["lists"] is JObject lists) || lists[list] == null) return $"{site} has no \"{list}\" you can add to; use phone_app_read to see what it has";
                    JObject fields;
                    try { fields = a["fields"] is JObject fo ? fo : JObject.Parse(Arg("fields")); } catch (Exception) { return "fields must be a JSON object"; }
                    var allowed = ((JObject)lists[list]["fields"])?.Properties().Select(p => p.Name).ToHashSet() ?? new HashSet<string>();
                    foreach (var p in fields.Properties().ToList()) if (!allowed.Contains(p.Name)) fields.Remove(p.Name);
                    var (status, _, body, _) = await hub.Fetch("POST", $"/{site}/api/list/{list}", "application/json", Encoding.UTF8.GetBytes(fields.ToString()));
                    if (status != 200) return "it didn't post: " + Encoding.UTF8.GetString(body);
                    _net?.Face("happy", 1.5f);
                    return $"posted in {site} ({list})";
                }
                case "phone_app_react":
                case "web_react":
                {
                    string site = await AppId(hub, AppArg(a)) ?? AppArg(a);
                    var (status, _, _, _) = await hub.Fetch("POST", $"/{site}/api/list/{Arg("list")}/{Arg("id")}/react", "application/json", Encoding.UTF8.GetBytes(new JObject { ["emoji"] = Arg("emoji").Length > 0 ? Arg("emoji") : "❤️" }.ToString()));
                    return status == 200 ? "done" : "that didn't work (check the id with phone_app_read)";
                }
                case "phone_app_selfie":
                case "web_post_selfie":
                {
                    var r = hub.SnapFor(null, Arg("kind") == "view" ? "view" : "selfie", Arg("caption"), "feed");
                    return r == "posted" ? "your photo is on Glimpse, the photo feed" : r;
                }
            }
            return "there is no such action";
        }

        /// <summary>The app she means: given as "app" (or "site", the older name).</summary>
        static string AppArg(JObject a) => ((string)a["app"] ?? (string)a["site"] ?? "").Trim();

        /// <summary>An app's name on the house's web, from its name or its title ("forum" or "The Hearth").</summary>
        static async Task<string> AppId(PhoneHub hub, string name)
        {
            var sites = await SitesJson(hub);
            var s = sites?.FirstOrDefault(x => string.Equals((string)x["site"], name, StringComparison.OrdinalIgnoreCase) || string.Equals((string)x["title"], name, StringComparison.OrdinalIgnoreCase));
            return (string)s?["site"];
        }

        static string ThreadByName(PhoneHub hub, string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            var group = hub.Data.S.threads.FirstOrDefault(t => t.IsGroup && string.Equals(t.title, name, StringComparison.OrdinalIgnoreCase));
            if (group != null) return group.id;
            return Person(hub, name);
        }

        static string Person(PhoneHub hub, string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            var room = hub.RoomNames();
            return room.FirstOrDefault(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase))
                ?? room.FirstOrDefault(n => n.StartsWith(name, StringComparison.OrdinalIgnoreCase))
                ?? hub.Data.S.threads.Where(t => !t.IsGroup).Select(t => t.id).FirstOrDefault(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
        }

        static async Task<JArray> SitesJson(PhoneHub hub)
        {
            var (status, _, body, _) = await hub.Fetch("GET", "/api/sites");
            if (status != 200) return null;
            try { return JArray.Parse(Encoding.UTF8.GetString(body)); } catch (Exception) { return null; }
        }

        static async Task<JObject> SiteAi(PhoneHub hub, string site)
        {
            var sites = await SitesJson(hub);
            var s = sites?.FirstOrDefault(x => (string)x["site"] == site) as JObject;
            return s?["ai"] as JObject;
        }

        async Task<string> WebRead(PhoneHub hub, string site)
        {
            var sites = await SitesJson(hub);
            var s = sites?.FirstOrDefault(x => string.Equals((string)x["site"], site, StringComparison.OrdinalIgnoreCase) || string.Equals((string)x["title"], site, StringComparison.OrdinalIgnoreCase)) as JObject;
            if (s == null) return $"there's no app called \"{site}\" in the house; phone_apps lists them";
            site = (string)s["site"];
            var sb = new StringBuilder($"{s["title"]}: {s["description"]}\n");
            var ai = s["ai"] as JObject;
            if (ai == null) { sb.Append("(an app to use with people on the TV and phones; nothing here for you to read)"); return sb.ToString(); }
            if (ai["about"] != null) sb.Append((string)ai["about"]).Append('\n');
            var names = new List<string>();
            var photos = new List<(string path, string label)>();
            if (ai["lists"] is JObject lists) names.AddRange(lists.Properties().Select(p => p.Name));
            if (ai["readOnly"] is JArray ro) names.AddRange(ro.Select(x => (string)x));
            foreach (var list in names.Distinct())
            {
                var (status, _, body, _) = await hub.Fetch("GET", $"/{site}/api/list/{list}?limit=12");
                if (status != 200) continue;
                var items = (JArray)JObject.Parse(Encoding.UTF8.GetString(body))["items"];
                sb.Append($"\n{list} (newest last):\n");
                if (items.Count == 0) sb.Append("  (none yet)\n");
                foreach (var it in items)
                {
                    var fields = ((JObject)it).Properties().Where(p => !new[] { "seq", "time", "reactions", "media", "url", "photo", "video" }.Contains(p.Name)).Select(p => $"{p.Name}={Short((string)p.Value ?? p.Value.ToString(), 160)}");
                    var r = it["reactions"] as JObject;
                    string likes = r != null && r.Count > 0 ? " [" + string.Join(" ", r.Properties().Select(p => p.Name + "×" + ((JArray)p.Value).Count)) + "]" : "";
                    string pic = it["media"] != null || it["photo"] != null || it["url"] != null ? " (with a photo/video)" : "";
                    var media = (it["media"] ?? it["photo"]) as JValue;
                    if (media != null && media.Type == JTokenType.String && ((string)media).StartsWith("/") && (bool?)it["video"] != true)
                        photos.Add(((string)media, $"the photo on {s["title"]}" + (it["caption"] != null ? $" captioned \"{Short((string)it["caption"], 80)}\"" : it["title"] != null ? $" with \"{Short((string)it["title"], 80)}\"" : "")));
                    sb.Append("  ").Append(string.Join(", ", fields)).Append(pic).Append(likes).Append('\n');
                }
            }
            if (ai["lists"] is JObject canAdd)
                sb.Append("\nYou can add with phone_app_post: ").Append(string.Join("; ", canAdd.Properties().Select(p => $"{p.Name} ({string.Join(", ", ((JObject)p.Value["fields"]).Properties().Select(f => f.Name + ": " + (string)f.Value))})")));
            if (ai["photoPosts"] != null) sb.Append("\nYou can post a selfie here with phone_app_selfie.");
            // the newest few photos: she sees them
            foreach (var (path, label) in photos.Skip(Math.Max(0, photos.Count - 3)))
            {
                var (st, _, img, _) = await hub.Fetch("GET", path);
                if (st == 200) SeePicture(label, img);
            }
            return sb.ToString() + PictureComing();
        }

        /// <summary>Someone sent her money (the bank tells her, as her phone would).</summary>
        void MoneyCame(string from, double pounds, string note, double now)
        {
            string with = string.IsNullOrWhiteSpace(note) ? "" : $", with a note: \"{note}\"";
            Observe($"Your phone's bank: {from} sent you {Together.Cooking.Food.Money(pounds)}{with}. You have {Together.Cooking.Food.Money(now)} now.", 2);
        }

        /// <summary>For her initiative: someone she likes has been elsewhere a while. A line to think about, or null.</summary>
        string PhoneInitiative(List<Target> people)
        {
            var hub = PhoneHub.Instance;
            if (hub == null || hub.InCall || Time.time - _lastPhoneAt < 600f) return null;
            foreach (var name in hub.RoomNames())
            {
                if (name == hub.Me) continue;
                bool near = people.Any(p => p.name == name && p.dist < 8f);
                if (near) { _apartSince.Remove(name); continue; }
                if (!_apartSince.TryGetValue(name, out var since)) { _apartSince[name] = Time.time; continue; }
                if (Time.time - since > 300f)
                {
                    _apartSince[name] = Time.time;      // at most one nudge per person every five minutes
                    return $"{name} has been somewhere else in the house for a while. If you have something real to say or share (not just to fill silence), you could text them, send a selfie or a voice note, or call. Or leave them be.";
                }
            }
            return null;
        }
    }
}
