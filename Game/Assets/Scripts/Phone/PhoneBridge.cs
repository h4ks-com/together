using System;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Net;
using Together.World;
using UnityEngine;

namespace Together.Phone
{
    /// <summary>
    /// What the phone's screens (a web page) can ask of the game, on the phone's own address with its secret key:
    /// the state to draw, chats, calls, the cameras, the gallery, the TV, printing, settings, the house remote, and (for
    /// the host) sending people out. Everything runs on the game's main thread.
    /// </summary>
    public static class PhoneBridge
    {
        public static async Task<HttpResponse> Handle(PhoneHub hub, string op, HttpRequest req)
        {
            if (op == "wait")
            {
                long since = long.TryParse(req.Param("since"), out var s) ? s : -1;
                if (hub.Version <= since) await Task.WhenAny(hub.WaitChange(), Task.Delay(25000));
                return HttpResponse.Json($"{{\"version\":{hub.Version}}}");
            }
            JObject a;
            try { a = req.Body.Length == 0 ? new JObject() : JObject.Parse(req.Text); } catch (Exception) { return HttpResponse.Text("Not JSON", 400); }
            try
            {
                // the App Store (its list comes from the host's game, so it waits for it)
                if (op.StartsWith("apps")) return await hub.AppsBridge(op, a);
                if (op == "sendmoney")
                {
                    // money to someone: a guest's game waits for the host's books to answer
                    var sending = await MainThread.Run(() => Together.Cooking.Wallet.SendMine((string)a["to"], (double?)a["amount"] ?? 0, (string)a["note"]));
                    var (ok, said) = await sending;
                    if (ok) await MainThread.Run(() => PhoneDevice.Tone("sent"));
                    return HttpResponse.Json(new JObject { ["ok"] = ok, ["said"] = said }.ToString(Formatting.None));
                }
                if (op == "hearts")
                {
                    // closeness, asking, answering, the wedding: a guest's game waits for the host's book to answer
                    var asking = await MainThread.Run(() => Together.Love.HeartsPhone.Do(a));
                    string said = await asking;
                    await MainThread.Run(() => hub.Changed());
                    return HttpResponse.Json(new JObject { ["ok"] = true, ["said"] = said }.ToString(Formatting.None));
                }
                if (op == "videostop")
                {
                    var stopping = await MainThread.Run(() => { var t = hub.StopVideo(); hub.Changed(); return t; });
                    return HttpResponse.Json(new JObject { ["file"] = await stopping }.ToString(Formatting.None));
                }
                var result = await MainThread.Run(() => Do(hub, op, a, req));
                return result == null ? HttpResponse.NotFound() : HttpResponse.Json(result.ToString(Formatting.None));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Phone] {op}: {e.Message}");
                return HttpResponse.Json(new JObject { ["error"] = e.Message }.ToString(Formatting.None), 500);
            }
        }

        static JToken Ok(string said = null) => new JObject { ["ok"] = true, ["said"] = said };

        /// <summary>For tests: what the phone's screen would ask for, and the state it would be given, without the screen.</summary>
        public static JToken TestDo(string op, JObject a) => Do(PhoneHub.Instance, op, a ?? new JObject(), null);
        public static JToken TestState() => State(PhoneHub.Instance);

        static JToken Do(PhoneHub hub, string op, JObject a, HttpRequest req)
        {
            var net = NetGame.Instance;
            var d = hub.Data;
            string S(string k) => (string)a[k] ?? req?.Param(k) ?? "";
            bool B(string k) => (bool?)a[k] ?? (req != null && (req.Param(k) == "1" || req.Param(k) == "true"));
            switch (op)
            {
                case "state": return State(hub);
                case "thread": return Thread(hub, S("id"));
                case "weblock": if (B("add")) WebSafety.Add(); else WebSafety.Check(); return Ok();
                case "keyboard": WebScreen.PageSaysTyping(S("screen") == "computer" ? "computer" : "phone", B("on")); return Ok();

                // ---- chats
                case "send": { var m = hub.SendText(S("thread"), S("text")); PhoneDevice.Tone("sent"); return new JObject { ["id"] = m?.id }; }
                case "sendmedia": { var m = hub.SendMedia(S("thread"), S("file"), S("caption")); return new JObject { ["id"] = m?.id }; }
                case "react": hub.React(S("id"), S("emoji")); return Ok();
                case "read": hub.MarkRead(S("thread")); return Ok();
                case "typing": hub.Typing(S("thread")); return Ok();
                case "group":
                {
                    var members = (a["members"] as JArray)?.Select(x => (string)x) ?? Enumerable.Empty<string>();
                    var t = hub.NewGroup(S("title"), members);
                    return new JObject { ["id"] = t.id };
                }
                case "deletethread":
                    d.S.threads.RemoveAll(t => t.id == S("id")); d.Dirty(); hub.Changed(); return Ok();

                // ---- calls
                case "call": return Ok(hub.StartCall(S("person"), B("video")));
                case "answer": hub.AnswerCall(); return Ok();
                case "decline": hub.DeclineCall(); return Ok();
                case "hangup": hub.HangUp(); return Ok();
                case "callvideo": hub.SetCallVideo(B("on")); return Ok();
                case "mute": hub.MuteCall(B("on")); return Ok();
                case "callflip": hub.FlipCallCamera(B("rear")); return Ok();

                // ---- cameras and recording
                case "camera":
                {
                    string mode = S("mode");
                    if (mode != "selfie" && mode != "rear" && PhoneCamera.FromDrone) return Ok();      // (the phone is lowered, the drone films on)
                    PhoneCamera.Use(mode == "selfie" ? PhoneCamera.Mode.Selfie : mode == "rear" ? PhoneCamera.Mode.Rear : PhoneCamera.Mode.Off, "preview");
                    return Ok();
                }
                case "drone":
                {
                    string saidDrone = Together.Fly.Drone.Do(S("act"), S("what"));
                    hub.Changed();
                    return new JObject { ["ok"] = true, ["said"] = saidDrone, ["drone"] = Together.Fly.Drone.Mine?.ToJson() };
                }
                case "streak":      // how it looks now (and, given a new look, that)
                {
                    if (!string.IsNullOrEmpty(S("look"))) { Together.Fly.StreakLook.Mine = S("look"); hub.Changed(); }
                    var lk = Together.Fly.StreakLook.Of(Together.Fly.StreakLook.Mine); var pl = Media.Radio.LocalPlayer();
                    return new JObject { ["look"] = lk.code, ["words"] = lk.Words(), ["wearing"] = pl != null && pl.Feet != null && pl.Feet.kind.flies, ["flying"] = pl != null && pl.Soaring };
                }
                case "guide":      // the game's guide (the pause menu's Help pages), with the keys as they are set now
                    return Together.UI.HelpBook.ForPhone();

                case "wings":      // how my wings are designed (and, given a new design, that)
                {
                    if (S("set") == "1") { Together.Fly.WingLook.Mine = S("look"); hub.Changed(); }
                    var wl = Together.Fly.WingLook.Of(Together.Fly.WingLook.Mine); var pw = Media.Radio.LocalPlayer(); var on = pw != null ? pw.Worn : null;
                    string kindId = on != null && on.kind != null ? on.kind.id : "wings_angel"; var shape = Together.Fly.WingRig.Of(kindId);
                    return new JObject { ["look"] = wl.code, ["words"] = wl.Words(), ["wearing"] = on != null, ["kind"] = on != null && on.kind != null ? on.kind.name : "", ["id"] = kindId, ["flying"] = pw != null && pw.Winging, ["shape"] = shape?.Flat() };
                }
                case "emojis":      // what to put on it: what is searched for, or the ones used most
                {
                    string q = S("find") ?? ""; var found = q.Trim().Length > 0 ? Together.Talk.EmojiList.Find(q, 60) : Together.Talk.EmojiList.MostUsed(30);
                    return new JObject { ["list"] = new JArray(found.Select(o => new JObject { ["e"] = Together.Talk.Emoji.Plain(Together.Talk.EmojiList.Toned(o)), ["n"] = o.name })) };
                }
                case "dronenow":
                    if (Together.Fly.Drone.Mine != null && Together.Fly.Drone.Mine.State != Together.Fly.Drone.Doing.Off) PhoneCamera.Use(PhoneCamera.Mode.Drone, "preview");
                    return Together.Fly.Drone.Mine?.ToJson() ?? new JObject { ["up"] = false };
                case "photo": return new JObject { ["file"] = hub.TakePhoto(B("selfie")) };
                case "videostart": hub.StartVideo(B("selfie")); hub.Changed(); return Ok();
                case "voicestart": hub.StartVoiceNote(); return Ok();
                case "voicestop": return new JObject { ["file"] = hub.StopVoiceNote(), ["seconds"] = VoiceNotes.Seconds };
                case "voicecancel": VoiceNotes.Cancel(); return Ok();

                // ---- gallery
                case "gallery":
                    return new JArray(d.S.gallery.OrderByDescending(g => g.time).Select(g => new JObject
                    {
                        ["file"] = g.file, ["kind"] = g.kind, ["time"] = g.time, ["from"] = g.from, ["seconds"] = g.seconds, ["favourite"] = g.favourite,
                    }));
                case "deletemedia": d.DeleteMedia(S("file")); hub.Changed(); return Ok();
                case "favourite":
                {
                    var g = d.S.gallery.FirstOrDefault(x => x.file == S("file"));
                    if (g != null) { g.favourite = !g.favourite; d.Dirty(); hub.Changed(); }
                    return Ok();
                }

                // ---- the TV
                case "cast": return Ok(hub.Cast(S("file")));
                case "slideshow":
                    return Ok(hub.Slideshow((a["files"] as JArray)?.Select(x => (string)x) ?? Enumerable.Empty<string>(), (float?)a["seconds"] ?? 5f));
                case "live": return Ok(hub.LiveToTv(B("on")));
                case "tvstop": net?.StopTv(); net?.SetTvWeb(null); return Ok("the TV is off");
                case "tvweb":
                {
                    string url = S("url");
                    // only pages of the in-game sites go on the TV (as a path: each game opens it on its own site address)
                    int at = url.IndexOf("/", url.IndexOf("//", StringComparison.Ordinal) + 2, StringComparison.Ordinal);
                    string path = url.StartsWith("/") ? url : at > 0 && url.StartsWith(hub.SitesBase) ? url.Substring(at) : null;
                    if (path == null) return Ok("only in-game pages can go on the TV");
                    net?.SetTvWeb(path);
                    return Ok("on the TV");
                }
                case "castsite":
                {
                    // a video from an in-game site on the TV, as one stream for everyone (a watch party)
                    string path = S("path");
                    if (!path.StartsWith("/") || path.Contains("..") || net == null) return Ok("that isn't an in-game video");
                    net.PlayOnTv(hub.SitesBase + path);
                    return Ok("playing on the TV for everyone");
                }
                case "tvvolume":
                {
                    var me = Together.Media.Radio.LocalPlayer();
                    if (me == null || !Together.Media.Radio.NearATv(me.transform.position)) return Ok("go over to a TV to turn it up or down");
                    net?.SetTvVolume(Mathf.Clamp01((float?)a["volume"] ?? 0.6f), true);
                    return Ok();
                }

                // ---- printing
                case "print": return Ok(hub.Print(S("file"), string.IsNullOrEmpty(S("frame")) ? "frame_wall_portrait" : S("frame")));

                // ---- me and my phone
                case "profile":
                    if (a["status"] != null) d.S.profile.status = S("status");
                    if (a["picture"] != null) d.S.profile.picture = S("picture");
                    d.Dirty(); hub.Changed(); return Ok();
                case "settings":
                {
                    var st = d.S.settings;
                    if (a["theme"] != null) st.theme = S("theme");
                    if (a["wallpaper"] != null) st.wallpaper = S("wallpaper");
                    if (a["ringtone"] != null) st.ringtone = S("ringtone");
                    if (a["caseColour"] != null) { st.caseColour = S("caseColour"); PhoneDevice.Local?.SetColour(st.caseColour); net?.ShowPhone(PhoneDevice.Local != null && PhoneDevice.Local.Up, st.caseColour); }
                    if (a["widgets"] is JArray w) st.widgets = w.Select(x => (string)x).ToList();
                    if (a["doNotDisturb"] != null) st.doNotDisturb = B("doNotDisturb");
                    d.Dirty(); hub.Changed(); return Ok();
                }
                case "previewring": PhoneDevice.Tone("ring"); return Ok();
                case "stopring": if (hub.Call.state == "idle") PhoneDevice.Tone(null); return Ok();

                // ---- the radio on my phone: only I hear it, and the world's radios are silent for me while it plays
                case "myradio":
                {
                    if (a["volume"] != null) { d.S.settings.radioVolume = Mathf.Clamp01((float?)a["volume"] ?? 0.6f); Together.Media.PocketRadio.SetLevel(d.S.settings.radioVolume); d.Dirty(); }
                    if (a["add"] != null)
                    {
                        string why = net != null ? net.AddMyStation(S("add"), S("url")) : "The game isn't up yet.";
                        hub.Changed();
                        return Ok(why ?? "Added to your stations");
                    }
                    if (a["station"] != null && net != null)
                    {
                        var list = net.PocketStations(); int i = (int?)a["station"] ?? -1;
                        Together.Media.PocketRadio.SetLevel(d.S.settings.radioVolume);
                        if (i < 0 || i >= list.Count) Together.Media.PocketRadio.Tune(null, null); else Together.Media.PocketRadio.Tune(list[i].name, list[i].url);
                    }
                    hub.Changed(); return Ok();
                }

                // ---- my pets: orders for any number of them at once (come to me, go home, wait here), sending them to
                //      find somebody and what they do then, calling them back; and for one: a new name, set free
                case "ships": return Ok(Together.Ships.ShipPhone.Do(a));
                case "fireworks": { string fire = Together.Fireworks.FirePhone.Do(a); hub.Changed(); return Ok(fire); }
                case "pets":
                {
                    var pets = Together.Animals.Pets.One; int i = (int?)a["index"] ?? -1;
                    if (pets == null) return Ok("The game isn't up yet.");
                    var which = (a["which"] as JArray)?.Select(x => (int)x).ToList();
                    // (Animals/Pets.Orders.cs)
                    if (a["order"] != null)
                    {
                        string o = S("order"), done = o == "come" ? pets.Come(which) : o == "home" ? pets.GoHome(which) : o == "wait" ? pets.WaitHere(which) : "";
                        hub.Changed(); return Ok(done);
                    }
                    // (sent out to find somebody, told something else to do when they have, and called back: Animals/Pets.Find.cs)
                    if (a["find"] != null) { string found = pets.Find(which, (int?)a["find"] ?? -1, (int?)a["after"] ?? Together.Animals.Pets.AfterStalk, (bool?)a["keep"] ?? true, (bool?)a["noise"] ?? false); hub.Changed(); return Ok(found); }
                    if (a["hunt"] != null) { string set = pets.SetHunt((int?)a["hunt"] ?? -1, (int?)a["after"], (bool?)a["keep"], (bool?)a["noise"]); hub.Changed(); return Ok(set); }
                    if (a["callback"] != null) { string back = pets.CallBack((int?)a["callback"] ?? -1, which); hub.Changed(); return Ok(back); }
                    if (i < 0 || i >= Together.Animals.Pets.Mine.Count) return Ok("no such pet");
                    var p = Together.Animals.Pets.Mine[i]; string was = p.name;
                    if (a["name"] != null) { string n = (S("name") ?? "").Trim(); if (n.Length == 0) return Ok("Give it a name first"); pets.Rename(i, n); hub.Changed(); return Ok($"{was} is {Together.Animals.Pets.Mine[i].name} now"); }
                    // (the old one-pet switch: the same as the orders now)
                    if (a["stay"] != null) { bool stay = (bool?)a["stay"] ?? false; string done = stay ? pets.WaitHere(new[] { i }) : pets.Come(new[] { i }); hub.Changed(); return Ok(done); }
                    if (a["free"] != null) { pets.Free(i); hub.Changed(); return Ok($"{was} is free again"); }
                    return Ok();
                }

                // ---- the house remote
                case "radiovolume":
                {
                    // the Music app: anyone standing near a radio can turn it up or down, for everyone
                    int i = (int?)a["index"] ?? -1;
                    if (i < 0 || i >= Together.Media.Radio.All.Count || net == null) return Ok("no such radio");
                    var radio = Together.Media.Radio.All[i];
                    var me = Together.Media.Radio.LocalPlayer();
                    if (me == null || !radio.Near(me.transform.position)) return Ok("go over to that radio to turn it up or down");
                    net.RequestRadioLevel(radio, Mathf.Clamp01((float?)a["volume"] ?? radio.Level));
                    hub.Changed();
                    return Ok();
                }
                case "radio":
                {
                    int i = (int?)a["index"] ?? -1, station = (int?)a["station"] ?? -1;
                    if (i < 0 || i >= Together.Media.Radio.All.Count || net == null) return Ok("no such radio");
                    net.RequestStation(Together.Media.Radio.All[i], station);
                    return Ok();
                }
                case "room":
                    // the Smart home app: everything in one room (or "*", the whole house) switched off, or back on
                    return Ok(RoomSwitch(net, hub, S("room"), B("on")));
                case "door":
                {
                    int id = (int?)a["id"] ?? -1;
                    var door = Door.All.FirstOrDefault(x => x.Id == id);
                    if (door == null || net == null) return Ok("no such door");
                    if (B("lock")) { net.RequestLock(door); return Ok(); }
                    net.RequestDoor(door, B("open") ? 1 : 0, true);      // opened from the phone, it stays open
                    return Ok(door.locked ? "it's locked" : null);
                }
                case "wipe":
                {
                    // the Home app: every splash of paint and bit of confetti off the house (people wash themselves)
                    int mess = Together.Games.Mess.PaintMarks + Together.Games.Mess.Flakes;
                    if (!Together.Games.GamesHub.WipeHouse()) return Ok("only the host can wipe the house");
                    if (mess > 0) Together.Cooking.Wallet.Earn(hub.Me, Mathf.Min(3f, 0.5f * Mathf.Ceil(mess / 40f)), "tidying up the house");
                    return Ok("the house is clean");
                }
                case "disco":
                {
                    // the Smart home app: a mirror ball switched or set up (only the host)
                    var patch = new JObject();
                    foreach (var f in new[] { "on", "mode", "colour", "spin", "beams", "dim", "shape" }) if (a[f] != null) patch[f] = a[f];
                    if (!Together.Games.DiscoBall.Change(S("key"), patch)) return Ok("only the host can set the disco ball");
                    hub.Changed();
                    return Ok();
                }
                case "smoke":
                {
                    // the Smart home app: a smoke machine switched, set up, or puffed once (only the host)
                    var patch = new JObject();
                    foreach (var f in new[] { "on", "output", "haze", "timer", "every", "burst", "puff" }) if (a[f] != null) patch[f] = a[f];
                    if (!Together.Games.SmokeMachine.Change(S("key"), patch)) return Ok("only the host can set the smoke machine");
                    hub.Changed();
                    return Ok();
                }
                case "laser":
                {
                    var patch = new JObject();
                    foreach (var f in new[] { "on", "pattern", "shape", "text", "mode", "colour", "speed" }) if (a[f] != null) patch[f] = a[f];
                    if (!Together.Games.LaserMachine.Change(S("key"), patch)) return Ok("only the host can set the laser machine");
                    hub.Changed();
                    return Ok();
                }
                case "mood":
                {
                    if (net != null && net.InRoom && !net.IsHost) return Ok("only the host sets the lights");
                    var moods = UnityEngine.Object.FindFirstObjectByType<MoodController>();
                    moods?.Pick(S("mood"));
                    return Ok();
                }

                // ---- the host's tools
                case "kick":
                {
                    if (net == null || !net.IsHost) return Ok("only the host can do that");
                    byte id = net.IdOf(S("name"));
                    return Ok(id != 0xFE && net.Kick(id, B("ban")) ? null : "they aren't here");
                }
                case "unban": if (net != null && net.IsHost) net.Unban(S("name")); hub.Changed(); return Ok();
                case "muteperson":
                {
                    if (net == null || !net.IsHost) return Ok("only the host can do that");
                    byte id = net.IdOf(S("name"));
                    bool done = id != 0xFE && net.Mute(id, B("on")); hub.Changed();
                    return Ok(done ? null : "they aren't here");
                }
                case "forgetperson":
                {
                    if (net != null && net.InRoom && !net.IsHost) return Ok("only the host can do that");
                    if (S("print") == Together.Net.Identity.Print) return Ok("that's this computer");
                    bool gone = Together.Net.People.Forget(S("print"));
                    hub.Changed();
                    return Ok(gone ? null : "the house doesn't know that computer");
                }

                // ---- groceries
                case "order":
                {
                    var ids = a["ids"] is JArray arr ? arr.Select(x => (string)x).ToList() : new System.Collections.Generic.List<string>();
                    string answer = Together.Cooking.Shop.OrderMine(ids);
                    hub.Changed();
                    return new JObject { ["ok"] = answer != null && (answer.StartsWith("Paid") || answer.StartsWith("Ordered")), ["said"] = answer };
                }

                // ---- the Home store: everything in the builder's catalogue, delivered in boxes
                case "store":
                    return new JObject
                    {
                        ["delivery"] = Together.Cooking.Flatpack.Delivery, ["max"] = Together.Cooking.Flatpack.MaxOrder,
                        ["items"] = new JArray(Together.Cooking.Wares.AllSold().Select(c => Together.Cooking.Wares.Get(Together.Cooking.Wares.Home + c)).Where(w => w != null)
                            .OrderBy(w => w.cat).ThenBy(w => w.name)
                            .Select(w => new JObject { ["id"] = w.id, ["m"] = w.model, ["name"] = w.name, ["price"] = w.price, ["cat"] = w.cat, ["box"] = Together.Cooking.Flatpack.Word(w.model) })),
                    };
                case "storeorder":
                {
                    var ids = a["ids"] is JArray arr ? arr.Select(x => (string)x).ToList() : new System.Collections.Generic.List<string>();
                    string answer = Together.Cooking.Flatpack.OrderMine(ids);
                    hub.Changed();
                    return new JObject { ["ok"] = answer != null && (answer.StartsWith("Paid") || answer.StartsWith("Ordered")), ["said"] = answer };
                }

                // ---- property: the host gives friends rooms and houses of their own
                case "places":
                {
                    var owners = Together.Build.Property.Table();
                    return new JObject { ["places"] = new JArray(Together.Build.Property.Places().Select(p => new JObject { ["id"] = p.id, ["name"] = p.name, ["group"] = p.group })), ["owners"] = owners };
                }
                case "setplace":
                {
                    if (net != null && net.InRoom && !net.IsHost) return Ok("only the host can do that");
                    string no = Together.Build.Property.Set(S("print"), S("name"), S("place"), (bool?)a["on"] ?? false);
                    hub.Changed();
                    return Ok(no);
                }
            }
            return null;
        }

        static string Url(PhoneHub hub, string file) => string.IsNullOrEmpty(file) ? null : $"/media/{file}?t={hub.Token}";

        static JObject State(PhoneHub hub)
        {
            var net = NetGame.Instance;
            var d = hub.Data;
            var players = new JArray();
            if (net != null)
                foreach (var p in net.Players.OrderBy(x => x.Value))
                    players.Add(new JObject { ["name"] = p.Value, ["me"] = p.Value == hub.Me, ["host"] = p.Key == RelayProtocol.HostId, ["phone"] = net.PhoneUpOf(p.Key, out _) });
            var threads = new JArray(d.S.threads
                .OrderByDescending(t => t.messages.Count > 0 ? t.messages[t.messages.Count - 1].time : 0)
                .Select(t =>
                {
                    var last = t.messages.LastOrDefault();
                    return new JObject
                    {
                        ["id"] = t.id, ["title"] = t.title, ["group"] = t.IsGroup, ["members"] = new JArray(t.members),
                        ["unread"] = t.messages.Count(m => !m.read && m.from != hub.Me),
                        ["last"] = last == null ? null : new JObject { ["from"] = last.from, ["kind"] = last.kind, ["text"] = last.text, ["time"] = last.time },
                        ["typing"] = new JArray(hub.TypingIn(t.id)),
                    };
                }));
            var mePos = Together.Media.Radio.LocalPlayer() is var lp && lp != null ? lp.transform.position : Vector3.positiveInfinity;
            var radios = new JArray(Together.Media.Radio.All.Select((r, i) => new JObject { ["index"] = i, ["label"] = r.label, ["station"] = r.Station, ["volume"] = Mathf.Round(r.Level * 100f) / 100f, ["near"] = r.Near(mePos), ["room"] = RoomOf(r.transform.position, 0.3f) }));
            var stations = new JArray((net != null ? net.Stations : new System.Collections.Generic.List<NetGame.Station>()).Select(s => s.name));
            var pocket = net != null ? net.PocketStations() : new System.Collections.Generic.List<NetGame.Station>();
            var myRadio = new JObject
            {
                ["stations"] = new JArray(pocket.Select(s => s.name)), ["on"] = Together.Media.PocketRadio.On ? pocket.FindIndex(s => s.url == Together.Media.PocketRadio.Url) : -1,
                ["name"] = Together.Media.PocketRadio.Station, ["volume"] = Mathf.Round(d.S.settings.radioVolume * 100f) / 100f, ["status"] = Together.Media.PocketRadio.Status,
            };
            var myPets = new JObject
            {
                // (each with its picture (its own coat's), where it is in a word and in a few, and the search it is on)
                ["mine"] = new JArray(Together.Animals.Pets.Mine.Select(p => { var sp = Together.Animals.Species.Get(p.species); return new JObject { ["name"] = p.name, ["kind"] = sp?.name ?? p.species, ["since"] = p.since, ["stay"] = p.stay, ["home"] = p.home, ["task"] = Together.Animals.Pets.TaskOf(p),
                    ["pic"] = sp != null ? sp.ModelFor(p.seed) : "", ["state"] = Together.Animals.Pets.StateOf(p), ["line"] = Together.Animals.Pets.ShortOf(p), ["tone"] = Together.Animals.Pets.ToneOf(p), ["who"] = p.hunt != null ? p.hunt.who : -1 }; })),
                // (what the app's buttons are: all made here, from the pets there are and what the game can do)
                ["groups"] = new JArray(Together.Animals.Pets.Groups().Select(g => new JObject { ["key"] = g.key, ["label"] = g.label, ["row"] = g.row, ["which"] = new JArray(g.which) })),
                ["orders"] = new JArray(Together.Animals.Pets.Orders.Select(o => new JObject { ["id"] = o.id, ["name"] = o.name })),
                ["ways"] = new JArray(Together.Animals.Pets.Afters.Select(w => new JObject { ["v"] = w.v, ["name"] = w.name, ["line"] = w.line, ["once"] = w.v == Together.Animals.Pets.AfterBack })),
                ["world"] = Together.Animals.Pets.WorldNow,
                ["people"] = new JArray(Together.Animals.Pets.People().Select(x => new JObject { ["num"] = x.num, ["name"] = x.name, ["kind"] = x.kind })),
                ["hunts"] = Together.Animals.Pets.One != null ? new JArray(Together.Animals.Pets.One.Hunts.Select(h => new JObject { ["who"] = h.who, ["name"] = h.name, ["found"] = h.found, ["said"] = Together.Animals.Pets.Said(h), ["after"] = h.after, ["keep"] = h.keep, ["noise"] = h.noise,
                    ["pets"] = new JArray(Together.Animals.Pets.Mine.Where(p => p.hunt == h).Select(p => p.name)),
                    ["on"] = new JArray(Together.Animals.Pets.Mine.Select((p, k) => (p, k)).Where(x => x.p.hunt == h).Select(x => new JObject { ["i"] = x.k, ["name"] = x.p.name, ["shut"] = x.p.scout != null && (x.p.scout.waiting || x.p.scout.shutTold) })) })) : new JArray(),
                ["knows"] = Together.Cooking.Kitchen.Decides && net != null ? new JArray(Together.Animals.Wildlife.KnownBy(net.playerName).Take(12).Select(k => new JObject { ["kind"] = k.sp.name, ["trust"] = Mathf.RoundToInt(k.trust * 100f), ["feeds"] = k.feeds })) : null,
                ["fish"] = new JArray(Together.Animals.FishKeep.Kept(false).Select(k => new JObject { ["home"] = k.what, ["fish"] = k.fish, ["room"] = RoomOf(k.at, 0.2f) })),
                ["kinds"] = new JArray(Together.Animals.Species.All.Where(s => s.Fed).Select(s => new JObject { ["kind"] = s.name, ["plural"] = s.plural, ["likes"] = new JArray(s.eats), ["feeds"] = s.Feeds, ["days"] = s.Days })),
            };
            var doors = new JArray(Door.All.Where(x => x != null && !x.secret).Select(x => new JObject { ["id"] = x.Id, ["name"] = Nice(x.name), ["open"] = x.State != 0, ["propped"] = x.Propped, ["locked"] = x.locked, ["room"] = RoomOf(x.transform.position, 0.5f) }));
            var discos = new JArray(Together.Games.DiscoBall.All.Where(x => x != null && x.Key != null && x.gameObject.activeInHierarchy).Select(x =>
            {
                var o = x.S.ToJson();
                o["key"] = x.Key;
                o["room"] = RoomOf(x.transform.position, 0.3f);
                return o;
            }));
            var smokes = new JArray(Together.Games.SmokeMachine.All.Where(x => x != null && x.Key != null && x.gameObject.activeInHierarchy).Select(x =>
            {
                var o = x.S.ToJson();
                o["key"] = x.Key;
                o["room"] = RoomOf(x.transform.position, 0.2f);
                o["fogging"] = x.Fogging;
                o["haze"] = x.S.haze;
                o["hazeNow"] = Mathf.Round(Together.Games.SmokeMachine.HazeAt(x.transform.position + Vector3.up * 0.2f) * 100f) / 100f;
                return o;
            }));
            var lasers = new JArray(Together.Games.LaserMachine.All.Where(x => x != null && x.Key != null && x.gameObject.activeInHierarchy).Select(x =>
            {
                var o = x.S.ToJson();
                o["key"] = x.Key;
                o["room"] = RoomOf(x.transform.position, 0.2f);
                return o;
            }));
            var moods = UnityEngine.Object.FindFirstObjectByType<MoodController>();
            return new JObject
            {
                ["version"] = hub.Version,
                ["me"] = hub.Me, ["inRoom"] = net != null && net.InRoom, ["host"] = net == null || !net.InRoom || net.IsHost,
                ["profile"] = JObject.FromObject(d.S.profile), ["settings"] = JObject.FromObject(d.S.settings),
                ["profileUrl"] = Url(hub, d.S.profile.picture),
                ["players"] = players, ["threads"] = threads, ["unread"] = d.Unread,
                ["call"] = new JObject
                {
                    ["with"] = hub.Call.with, ["state"] = hub.Call.state, ["video"] = hub.Call.video, ["theirVideo"] = hub.Call.theirVideo, ["drawThem"] = hub.Call.drawThem, ["rear"] = hub.Call.rear, ["theirRear"] = hub.Call.theirRear,
                    ["muted"] = hub.Call.muted, ["seconds"] = hub.Call.state == "talking" ? Time.unscaledTime - hub.Call.since : 0,
                },
                ["notes"] = hub.TakeNotes(), ["openAt"] = hub.TakeOpenAt(),
                ["radios"] = radios, ["stations"] = stations, ["myradio"] = myRadio, ["pets"] = myPets, ["ships"] = Together.Ships.ShipPhone.State(), ["fire"] = Together.Fireworks.FirePhone.State(), ["hearts"] = Together.Love.HeartsPhone.State(), ["doors"] = doors, ["discos"] = discos, ["smokes"] = smokes, ["lasers"] = lasers, ["mood"] = moods != null ? moods.Current : null, ["moodHeld"] = moods != null ? moods.Held : null, ["dayNight"] = Together.World.DayCycle.On || (moods != null && moods.Cycling), ["dayWord"] = moods != null && moods.Cycling ? Together.World.DayCycle.Said(Together.World.DayCycle.Minute, out _) : null,
                ["mess"] = new JObject { ["paint"] = Together.Games.Mess.PaintMarks, ["confetti"] = Together.Games.Mess.Flakes },
                ["tv"] = new JObject { ["playing"] = net != null && net.TvPlaying, ["status"] = net?.TvStatus, ["web"] = net?.TvWebUrl, ["volume"] = net != null ? Mathf.Round(net.TvVolume * 100f) / 100f : 0.6f, ["near"] = Together.Media.Radio.NearATv(mePos) },
                ["sites"] = hub.SitesBase, ["token"] = hub.Token,
                ["webSafe"] = WebSafety.Safe, ["webState"] = WebSafety.Now.ToString(), ["webWhy"] = WebSafety.Why,
                ["drone"] = Together.Fly.Drone.Mine?.ToJson(),
                ["recording"] = new JObject { ["video"] = PhoneCamera.Recording, ["voice"] = VoiceNotes.Recording, ["voiceSeconds"] = VoiceNotes.Seconds },
                ["banned"] = new JArray(net != null ? net.Banned.ToArray() : new string[0]),
                ["muted"] = new JArray(net != null ? net.MutedNames.ToArray() : new string[0]),
                ["known"] = net == null || !net.InRoom || net.IsHost ? KnownPeople(net) : new JArray(),
                ["ringtones"] = new JArray(PhoneDevice.Ringtones),
                ["callLog"] = new JArray(d.S.callLog.AsEnumerable().Reverse().Take(30)),
                ["time"] = PhoneData.Now,
                ["wallet"] = new JObject
                {
                    ["balance"] = Together.Cooking.Wallet.Mine, ["today"] = System.DateTime.Now.ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture), ["pocket"] = Together.Cooking.Wallet.PocketMoney, ["delivery"] = Together.Cooking.Shop.Delivery,
                    ["log"] = new JArray(Together.Cooking.Wallet.MyLog.Select(e => new JObject { ["why"] = e.why, ["amount"] = e.amount, ["when"] = e.when })),
                    ["people"] = new JArray(Together.Cooking.Wallet.People().Select(p => new JObject { ["name"] = p.name, ["here"] = p.here, ["ai"] = p.ai })),
                },
                ["shop"] = new JArray(Together.Cooking.Food.All.Select(i => new JObject { ["id"] = i.id, ["name"] = i.name, ["kind"] = i.kind, ["price"] = i.price, ["uses"] = i.uses, ["colour"] = "#" + ColorUtility.ToHtmlStringRGB(i.raw), ["aisle"] = i.aisle, ["xmas"] = i.Christmassy })),
                ["aisles"] = new JArray(Together.Cooking.Food.Aisles.Select(a => new JObject { ["id"] = a.id, ["name"] = a.name, ["where"] = ShopWhere(a.id) })),
            };
        }

        /// <summary>Where a section of the goods is in the supermarket, in a few words (for the phone's shop).</summary>
        /// <summary>The host's book of who is who: each computer that has been in this house, with its names.</summary>
        static JArray KnownPeople(NetGame net)
        {
            var here = new System.Collections.Generic.HashSet<string>();
            if (net != null && net.InRoom) foreach (var p in net.Players) { var pr = net.PrintOfPlayer(p.Key); if (pr != null) here.Add(pr); }
            return new JArray(Together.Net.People.All.OrderBy(p => p.print == Together.Net.Identity.Print ? 0 : 1).ThenBy(p => p.name, System.StringComparer.OrdinalIgnoreCase).Select(p => new JObject
            {
                ["name"] = p.name, ["also"] = new JArray(p.names.Where(n => n != p.name).ToArray()), ["print"] = p.print,
                ["first"] = p.first, ["last"] = p.last, ["ai"] = p.ai, ["here"] = here.Contains(p.print), ["me"] = p.print == Together.Net.Identity.Print,
            }));
        }

        static string ShopWhere(string aisle)
        {
            int k = System.Array.IndexOf(Together.Build.Supermarket.AisleIds, aisle);
            if (k >= 0) return "aisle " + (k + 1);
            switch (aisle)
            {
                case "fresh": return "crates by the door";
                case "bakery": return "racks on the right";
                case "drinks": return "fridges on the right";
                case "snacks": return "end of aisle 1";
                case "xmas": return "Christmas displays";
                case "meat": case "dairy": case "chill": return "chillers at the back";
                case "frozen": return "freezers at the back";
                default: return "";
            }
        }

        /// <summary>What a room's switch turned off, so that switching it back on brings back the same things.</summary>
        static readonly System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<string>> RoomWas = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<string>>();

        /// <summary>One room's switch (or the whole house's, "*"): off turns off every mirror ball, smoke machine, laser
        /// and radio in it and remembers which were on; on brings those back (or, with nothing remembered, the lights:
        /// mirror balls and lasers). Returns what to tell the player, or null.</summary>
        static string RoomSwitch(NetGame net, PhoneHub hub, string room, bool on)
        {
            if (string.IsNullOrEmpty(room)) return "no such room";
            bool all = room == "*";
            bool In(Vector3 p, float up) => all || RoomOf(p, up) == room;
            var onPatch = new JObject { ["on"] = on };
            int done = 0, refused = 0;
            if (!RoomWas.TryGetValue(room, out var was)) was = null;
            var now = new System.Collections.Generic.List<string>();
            bool Wanted(string id, bool isOn, bool light) => on ? !isOn && (was != null && was.Count > 0 ? was.Contains(id) : light) : isOn;
            foreach (var x in Together.Games.DiscoBall.All.Where(x => x != null && x.Key != null && x.gameObject.activeInHierarchy && In(x.transform.position, 0.3f)))
                if (Wanted("disco:" + x.Key, x.S.on, true)) { if (Together.Games.DiscoBall.Change(x.Key, onPatch)) { done++; now.Add("disco:" + x.Key); } else refused++; }
            foreach (var x in Together.Games.LaserMachine.All.Where(x => x != null && x.Key != null && x.gameObject.activeInHierarchy && In(x.transform.position, 0.2f)))
                if (Wanted("laser:" + x.Key, x.S.on, true)) { if (Together.Games.LaserMachine.Change(x.Key, onPatch)) { done++; now.Add("laser:" + x.Key); } else refused++; }
            foreach (var x in Together.Games.SmokeMachine.All.Where(x => x != null && x.Key != null && x.gameObject.activeInHierarchy && In(x.transform.position, 0.2f)))
                if (Wanted("smoke:" + x.Key, x.S.on, false)) { if (Together.Games.SmokeMachine.Change(x.Key, onPatch)) { done++; now.Add("smoke:" + x.Key); } else refused++; }
            if (net != null)
                for (int i = 0; i < Together.Media.Radio.All.Count; i++)
                {
                    var r = Together.Media.Radio.All[i];
                    if (r == null || !In(r.transform.position, 0.3f)) continue;
                    if (!on && r.Station >= 0) { now.Add("radio:" + i + ":" + r.Station); net.RequestStation(r, -1); done++; }
                    else if (on && r.Station < 0 && was != null)
                    {
                        var rec = was.FirstOrDefault(w => w.StartsWith("radio:" + i + ":"));
                        if (rec != null && int.TryParse(rec.Substring(rec.LastIndexOf(':') + 1), out int st)) { net.RequestStation(r, st); done++; }
                    }
                }
            if (!on && all && net != null && (net.TvPlaying || net.TvWebUrl != null)) { net.StopTv(); net.SetTvWeb(null); done++; }
            if (!on && now.Count > 0) RoomWas[room] = now;
            if (on) RoomWas.Remove(room);
            hub.Changed();
            string where = all ? "the house" : room;
            if (done == 0 && refused > 0) return "only the host can switch the lights and machines";
            if (done == 0) return on ? "nothing to switch on in " + where : "everything in " + where + " is off already";
            return on ? where + ": back on" : where + ": everything off";
        }

        /// <summary>The room a thing is in. Things hung from a ceiling or fixed high on a wall sit at the very top of
        /// their room, where a point just above them is already outside it, so lower points are tried too.</summary>
        static string RoomOf(Vector3 p, float up)
        {
            foreach (float dy in new[] { up, -0.3f, -1f, 1f })
            {
                var name = Together.Build.HousePlan.NameAt(p + Vector3.up * dy);
                if (name != "Outside") return name;
            }
            return "Outside";
        }

        static string Nice(string n) => System.Text.RegularExpressions.Regex.Replace(n ?? "door", "[_\\d]+", " ").Trim();

        static JObject Thread(PhoneHub hub, string id)
        {
            var t = hub.Data.Find(id);
            if (t == null) return new JObject { ["id"] = id, ["title"] = id, ["group"] = id.StartsWith("group:"), ["members"] = new JArray(hub.Me, id), ["typing"] = new JArray(), ["seen"] = 0, ["messages"] = new JArray() };
            return new JObject
            {
                ["id"] = t.id, ["title"] = t.title, ["group"] = t.IsGroup, ["members"] = new JArray(t.members),
                ["typing"] = new JArray(hub.TypingIn(t.id)),
                ["seen"] = t.IsGroup ? 0 : hub.SeenBy(t.id),
                ["messages"] = new JArray(t.messages.Skip(Math.Max(0, t.messages.Count - 300)).Select(m => new JObject
                {
                    ["id"] = m.id, ["from"] = m.from, ["kind"] = m.kind, ["text"] = m.text, ["time"] = m.time, ["seconds"] = m.seconds,
                    ["media"] = m.media, ["url"] = Url(hub, m.media), ["mine"] = m.from == hub.Me,
                    ["reactions"] = JObject.FromObject(m.reactions),
                })),
            };
        }
    }
}
