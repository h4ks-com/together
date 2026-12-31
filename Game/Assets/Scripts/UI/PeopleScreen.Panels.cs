using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Together.Build;
using Together.Net;
using UnityEngine;
using UnityEngine.UI;

namespace Together.UI
{
    // What is on the right of the People screen: one panel for each of the picture tiles.
    public partial class PeopleScreen
    {
        const float Wide = 730f;

        void Panel()
        {
            Clear(_panel);
            if (_draft == null) return;
            switch (_tab)
            {
                case "who": Who(); break;
                case "looks": Looks(); break;
                case "voice": Voice(); break;
                case "home": Home(); break;
                case "work": Work(); break;
                case "day": Day(); break;
                case "lines": Lines(); break;
            }
        }

        /// <summary>Pills one after another, wrapping at the panel's edge. Returns where the next thing can go.</summary>
        float Flow<T>(IEnumerable<T> things, float top, Func<T, string> word, Func<T, bool> on, Action<T> pick, int mostRows = 9)
        {
            float x = 0, y = top; int row = 0;
            foreach (var thing in things)
            {
                var it = thing;
                var probe = Look.Words(_panel, "Probe", 20, Ink); probe.text = word(it); float w = Mathf.Ceil(probe.preferredWidth) + 30; DestroyImmediate(probe.gameObject);
                if (x > 0 && x + w > Wide) { x = 0; y += 46; if (++row >= mostRows) break; }
                Chip(_panel, word(it), on(it), x, y, () => pick(it));
                x += w + 8;
            }
            return y + 52;
        }

        /// <summary>One of a list of places or choices: its name, and a quieter word about it at the right.</summary>
        static void Row(Transform p, float top, float w, string name, string about, bool on, Action act)
        {
            var plate = Plate(p, name, on ? Hot : Look.Row, 0, top, w, 56, true);
            var tap = plate.gameObject.AddComponent<Tap>(); tap.plate = plate; tap.rest = plate.color; tap.act = act;
            var n = Look.Words(plate.transform, "Name", 24, on ? Color.white : Ink, TextAnchor.MiddleLeft); n.text = name; Place(n.rectTransform, 20, 0, w * 0.5f, 56); n.resizeTextForBestFit = true; n.resizeTextMaxSize = 24; n.resizeTextMinSize = 14; n.verticalOverflow = VerticalWrapMode.Truncate;
            var a = Look.Words(plate.transform, "About", 18, on ? Color.white : Faint, TextAnchor.MiddleRight); a.text = about ?? ""; Place(a.rectTransform, w * 0.5f + 20, 0, w * 0.5f - 40, 56); a.resizeTextForBestFit = true; a.resizeTextMaxSize = 18; a.resizeTextMinSize = 12; a.verticalOverflow = VerticalWrapMode.Truncate;
        }

        static string Names(IEnumerable<NpcData> people, string nobody)
        {
            var n = people.Select(p => p.name).ToList();
            return n.Count == 0 ? nobody : n.Count <= 3 ? string.Join(", ", n) : string.Join(", ", n.Take(3)) + " and " + (n.Count - 3) + " more";
        }

        // ------------------------------------------------------------------ who they are

        void Who()
        {
            Head(_panel, "NAME", 0, 0);
            Field(_panel, _draft.name, "Their name", 0, 30, 440, 58, 24, false, v => { _draft.name = v; _name.text = string.IsNullOrWhiteSpace(v) ? "Somebody" : v; Bar(); }, v => Titles());
            Head(_panel, "WHAT THEY ARE LIKE   (up to five)", 0, 104);
            var traits = _draft.traits ??= new List<string>();
            float y = Flow(NpcDoc.Traits, 136, t => t, t => traits.Contains(t), t =>
            {
                if (!traits.Remove(t)) { if (traits.Count >= 5) { Note("Five is the most: take one away first."); return; } traits.Add(t); }
                Panel(); Bar();
            });
            Head(_panel, "IN YOUR OWN WORDS", 0, y + 6);
            Field(_panel, _draft.about, "Who they are, how they talk, what they care about. Left empty, they are simply what the words above say.", 0, y + 38, Wide, 170, 1500, true, v => { _draft.about = v; Bar(); }, null);
            var why = Say(_panel, "This is what their mind is told when someone talks to them. It never runs otherwise.", 19, Faint, TextAnchor.UpperLeft, 0, y + 216, Wide, 30);
            if (_new) return;
            var body = Npc.Of(_draft.id);
            string mem = "";
            try { mem = body != null ? "What they remember: " + body.MemorySaid() + "." : ""; } catch (Exception) { }
            Say(_panel, mem, 20, Ink, TextAnchor.MiddleLeft, 0, 618, Wide, 30);
            bool wipe = _sure == "wipe", away = _sure == "away";
            Press(_panel, wipe ? "CLICK AGAIN: ALL FORGOTTEN" : "WIPE THEIR MEMORY", 0, 660, 350, 56, wipe ? Gold : Soft, () =>
            {
                if (!Sure("wipe")) { Panel(); return; }
                if (body != null) body.ForgetEverything();
                Note($"{_draft.name} remembers nothing now."); Panel();
            }, 21, body == null).GetComponentInChildren<Text>().color = wipe ? Look.Shade : body == null ? Faint : Ink;
            Press(_panel, away ? "CLICK AGAIN: GONE FOR GOOD" : "MOVE AWAY FOR GOOD", 380, 660, 350, 56, away ? Gold : Soft, () =>
            {
                if (!Sure("away")) { Panel(); return; }
                MoveAway();
            }, 21).GetComponentInChildren<Text>().color = away ? Look.Shade : Ink;
        }

        // ------------------------------------------------------------------ their looks

        static readonly string[] Washes = { "", "FFC9DE", "FFB3BA", "FFD9B0", "FFF3B0", "C8F2C2", "B5E3F5", "BFC8FF", "DEC0FF", "F2B6E6", "D9B99B", "A98A78", "BFC9D1", "8FA3B8" };

        /// <summary>Bodies there are to choose from without going looking: the game's Avatars folder, the folder the
        /// one on the stand came from, and whatever the other people wear.</summary>
        List<string> Bodies()
        {
            var got = new List<string>();
            void From(string dir) { try { if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) got.AddRange(Directory.GetFiles(dir, "*.vrm")); } catch (Exception) { } }
            From(NetGame.AvatarFolder);
            if (!string.IsNullOrEmpty(_draft.avatar)) From(Path.GetDirectoryName(_draft.avatar));
            foreach (var p in NpcDoc.All) if (!string.IsNullOrEmpty(p.avatar) && File.Exists(p.avatar)) { got.Add(p.avatar); From(Path.GetDirectoryName(p.avatar)); }
            return got.GroupBy(f => Path.GetFullPath(f).ToLowerInvariant()).Select(g => g.First()).OrderBy(f => Path.GetFileName(f)).Take(60).ToList();
        }

        static string Short(string file) { string n = Path.GetFileNameWithoutExtension(file ?? ""); return n.Length > 20 ? n.Substring(0, 19) + "…" : n; }

        void Looks()
        {
            Head(_panel, "THEIR BODY", 0, 0);
            Say(_panel, string.IsNullOrEmpty(_draft.avatar) ? "None chosen yet" : Path.GetFileName(_draft.avatar), 26, Ink, TextAnchor.MiddleLeft, 0, 30, Wide, 38);
            Press(_panel, "CHOOSE A .VRM FILE", 0, 76, 320, 56, Hot, () =>
            {
                string start = !string.IsNullOrEmpty(_draft.avatar) && File.Exists(_draft.avatar) ? Path.GetDirectoryName(_draft.avatar) : NetGame.AvatarFolder;
                string f = null;
                try { f = Platform.PickFile("A body for " + _draft.name, "VRM avatar (*.vrm)\0*.vrm\0\0", "vrm", start); } catch (Exception) { }
                if (!string.IsNullOrEmpty(f)) { _draft.avatar = f.Trim(); Touched(); }
            });
            var have = Bodies();
            float y = 150;
            if (have.Count > 0)
            {
                Head(_panel, "BODIES YOU HAVE", 0, y);
                y = Flow(have, y + 32, Short, f => string.Equals(f, _draft.avatar, StringComparison.OrdinalIgnoreCase), f => { _draft.avatar = f; Touched(); }, 4);
            }
            Head(_panel, "A WASH OF COLOR", 0, y + 8);
            for (int i = 0; i < Washes.Length; i++) { string hex = Washes[i]; Swatch(_panel, hex, (_draft.tint ?? "") == hex, 4 + i * 52, y + 46, 40, () => { _draft.tint = hex; Dress(); Panel(); Bar(); }); }
            Head(_panel, "HOW TALL", 0, y + 108);
            var pct = Say(_panel, Mathf.RoundToInt(_draft.size * 100) + "%", 26, Ink, TextAnchor.MiddleRight, 590, y + 132, 140, 40);
            Slider(_panel, 8, y + 144, 560, Mathf.InverseLerp(0.6f, 1.4f, _draft.size), t =>
            {
                _draft.size = Mathf.Round(Mathf.Lerp(0.6f, 1.4f, t) * 100f) / 100f; pct.text = Mathf.RoundToInt(_draft.size * 100) + "%"; Dress(); Bar();
            });
            var why = Say(_panel, "A body is a .vrm file, made in VRoid Studio or any VRM maker. Here you choose it, give it a wash of color and set how tall it stands. Drag them to turn them around; the wheel comes closer.", 19, Faint, TextAnchor.UpperLeft, 0, y + 196, Wide, 90);
            why.verticalOverflow = VerticalWrapMode.Overflow;
        }

        // ------------------------------------------------------------------ their voice, and whether they can be talked with

        string _hearing;

        void Voice()
        {
            Head(_panel, "THEIR VOICE", 0, 0);
            bool own = !string.IsNullOrEmpty(_draft.voice);
            Say(_panel, own ? Path.GetFileName(_draft.voice) : "The usual voice", 26, Ink, TextAnchor.MiddleLeft, 0, 30, Wide, 38);
            Press(_panel, "CHOOSE A RECORDING", 0, 76, 320, 56, Hot, () =>
            {
                string start = own && File.Exists(_draft.voice) ? Path.GetDirectoryName(_draft.voice) : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                string f = null;
                try { f = Platform.PickFile("A recording of " + _draft.name + "'s voice", "Sound (*.wav;*.mp3;*.m4a;*.flac;*.ogg)\0*.wav;*.mp3;*.m4a;*.flac;*.ogg\0\0", "public.audio", start); } catch (Exception) { }
                if (!string.IsNullOrEmpty(f)) { _draft.voice = f.Trim(); Touched(); }
            });
            Press(_panel, "THE USUAL VOICE", 334, 76, 260, 56, Soft, () => { _draft.voice = ""; Touched(); }, 22, !own);
            float y = 150;
            var others = NpcDoc.All.Select(p => p.voice).Where(v => !string.IsNullOrEmpty(v) && File.Exists(v)).GroupBy(v => v.ToLowerInvariant()).Select(g => g.First()).ToList();
            if (others.Count > 0)
            {
                Head(_panel, "VOICES ALREADY ON THE STREET", 0, y);
                y = Flow(others, y + 32, Short, v => string.Equals(v, _draft.voice, StringComparison.OrdinalIgnoreCase), v => { _draft.voice = v; Touched(); }, 2);
            }
            Press(_panel, "HEAR THEM", 0, y + 10, 240, 56, Soft, Hear, 22, _hearing == "making");
            Say(_panel, _hearing == "making" ? "Making their voice…" : _hearing == "none" ? "No speech service is running, so nobody has a voice just now." : "A short recording of someone speaking (ten seconds or more) is enough to copy a voice from.", 19, _hearing == "none" ? Gold : Faint, TextAnchor.MiddleLeft, 256, y + 10, 474, 56);

            Head(_panel, "TALKING WITH THEM", 0, y + 96);
            float w = Chip(_panel, "CAN BE TALKED WITH", _draft.talks, 0, y + 128, () => { _draft.talks = true; Panel(); Bar(); });
            Chip(_panel, "THEIR OWN LINES ONLY", !_draft.talks, w + 8, y + 128, () => { _draft.talks = false; Panel(); Bar(); });
            var why = Say(_panel, _draft.talks
                ? "When someone speaks to them, their mind wakes for that talk and goes back to sleep when it is over: they say goodbye and get on with their day. Until then they cost nothing. Their day runs by itself, and what they say comes from their own lines."
                : "Their mind never wakes. Whoever speaks to them gets one of their own lines back, and they never cost anything at all.", 20, Faint, TextAnchor.UpperLeft, 0, y + 182, Wide, 130);
            why.verticalOverflow = VerticalWrapMode.Overflow;
            if (!_draft.talks) return;
            // where their mind is, when it wakes: as the first companion's, or Claude with the host's own API key (model and effort theirs)
            Head(_panel, "WHERE THEY THINK", 0, y + 300);
            bool api = _draft.mind == "api";
            float m = Chip(_panel, "AS YOUR FIRST COMPANION DOES", !api, 0, y + 332, () => { _draft.mind = ""; _draft.model = ""; _draft.effort = ""; Panel(); Bar(); });
            Chip(_panel, "CLAUDE, WITH YOUR API KEY", api, m + 8, y + 332, () => { _draft.mind = "api"; if (string.IsNullOrWhiteSpace(_draft.model)) _draft.model = Together.AI.AiAgent.ApiDefaultModel; if (string.IsNullOrWhiteSpace(_draft.effort)) _draft.effort = "low"; Panel(); Bar(); });
            if (!api) return;
            Field(_panel, _draft.model, "The model (" + Together.AI.AiAgent.ApiDefaultModel + ")", 0, y + 384, 400, 52, 60, false, v => { _draft.model = v.Trim(); Bar(); }, null);
            float e = 416;
            foreach (var (key, word) in new[] { ("low", "LIGHTLY"), ("medium", "SOME"), ("high", "HARD") })
            { string k = key; e += 8 + Chip(_panel, word, (_draft.effort == "" ? "low" : _draft.effort) == k, e, y + 390, () => { _draft.effort = k; Panel(); Bar(); }); }
            Say(_panel, Together.AI.AiAgent.ApiKey() == null ? "There is no API key yet: Menu, World settings, AI companions, Her mind." : "How hard they think: lighter is quicker and costs less. The key is the one under AI companions.", 19, Together.AI.AiAgent.ApiKey() == null ? Gold : Faint, TextAnchor.UpperLeft, 0, y + 444, Wide, 30);
        }

        void Hear()
        {
            var d = _draft; _hearing = "making"; if (_tab == "voice") Panel();
            List<string> set = null; d.lines?.TryGetValue("hello", out set);
            string line = (set != null && set.Count > 0 ? set[UnityEngine.Random.Range(0, set.Count)] : "Hello!").Replace("{name}", "").Replace(" ,", ",").Replace("  ", " ").Trim();
            Npc.Sample(d, line + " I'm " + d.name + ".", (samples, rate) =>
            {
                if (this == null) return;
                _hearing = samples == null || samples.Length == 0 ? "none" : null;
                if (_hearing == null) { var clip = AudioClip.Create("sample", samples.Length, 1, rate, false); clip.SetData(samples, 0); _ear.Stop(); _ear.clip = clip; _ear.volume = Settings.VoiceVolume; _ear.Play(); }
                if (_tab == "voice" && _draft == d) Panel();
            });
        }

        // ------------------------------------------------------------------ where they live

        /// <summary>Everywhere somebody can live or work: the street's houses, and the town's buildings that can be gone into.</summary>
        static List<(string place, string name, string kind)> Places(bool homes)
        {
            var got = new List<(string, string, string)>();
            var doc = Street.Doc;
            if (doc != null) foreach (var p in doc.plots)
                {
                    if (p.shop) continue;
                    bool house = p.Doc != null && p.Doc.rooms.Count > 0;
                    if (homes && !house) continue;
                    got.Add(("plot:" + p.id, p.name, house ? "on the street" : "on the street, nothing built"));
                }
            var town = Together.Town.Town.One;
            if (town != null && town.Plan != null) foreach (var b in town.Plan.buildings) if (b.Open) got.Add(("town:" + b.id, Together.Town.Opened.NameOf(b), "in the town"));
            return got;
        }

        void Home()
        {
            Head(_panel, "WHERE THEY LIVE", 0, 0);
            var win = Window(_panel, 0, 34, 716, 690);
            float y = 0;
            void One(string place, string name, string about) { Row(win.inside, y, 716, name, about, (_draft.home ?? "") == place, () => { _draft.home = place; Touched(); }); y += 62; }
            One(NpcDoc.Nearest, "The free house nearest the store", "wherever that is");
            One("", "Out of town", "comes and goes along the street");
            One(NpcDoc.Big, "The big house, with you", Names(NpcDoc.LivingAt(NpcDoc.Big).Where(p => p.id != _draft.id), "a spare bedroom and a key of their own"));
            foreach (var (place, name, kind) in Places(true))
                One(place, name, Names(NpcDoc.LivingAt(place).Where(p => p.id != _draft.id), kind == "in the town" ? "in the town" : "nobody lives here yet"));
            win.tall = y; win.Go(0);
        }

        // ------------------------------------------------------------------ what they do

        void Work()
        {
            Head(_panel, "WHAT THEY DO", 0, 0);
            float y = Flow(NpcDoc.Jobs.All, 32, j => NpcDoc.Jobs.Said(j).ToUpperInvariant(), j => (_draft.job ?? "") == j, j =>
            {
                _draft.job = j;
                if (NpcDoc.Jobs.AtStore(j)) _draft.work = NpcDoc.Store;
                else if (j == NpcDoc.Jobs.None || j == NpcDoc.Jobs.Rounds || _draft.work == NpcDoc.Store) _draft.work = "";
                if (j == NpcDoc.Jobs.Conductor) { if (_draft.work != NpcDoc.TheSwift) _draft.work = NpcDoc.TheValeyard; } else if (_draft.work == NpcDoc.TheSwift || _draft.work == NpcDoc.TheValeyard) _draft.work = "";
                Touched();
            });
            string job = _draft.job ?? "";
            if (job == NpcDoc.Jobs.None)
            {
                Say(_panel, "Their days are their own: at home, pottering about, and out for a walk now and then.", 22, Faint, TextAnchor.UpperLeft, 0, y + 10, Wide, 80);
                return;
            }
            Head(_panel, "WHAT THEY CALL IT", 0, y + 4);
            Field(_panel, _draft.title, Cap(NpcDoc.Jobs.Title(job)), 0, y + 36, 440, 54, 30, false, v => { _draft.title = v; Bar(); }, v => Titles());
            Head(_panel, "WHERE", 0, y + 106);
            if (NpcDoc.Jobs.AtStore(job)) { Say(_panel, "At " + NpcDoc.PlaceName(NpcDoc.Store) + ": the register, the shelves, the deli counter and the carts, shared out between whoever is in.", 22, Faint, TextAnchor.UpperLeft, 0, y + 140, Wide, 90); return; }
            if (job == NpcDoc.Jobs.Rounds) { Say(_panel, "Up and down the street, from gate to gate.", 22, Faint, TextAnchor.UpperLeft, 0, y + 140, Wide, 60); return; }
            if (job == NpcDoc.Jobs.Conductor)
            {
                float down = Flow(new[] { NpcDoc.TheValeyard, NpcDoc.TheSwift }, y + 140, p => NpcDoc.PlaceName(p).ToUpperInvariant(), p => _draft.work == p, p => { _draft.work = p; Touched(); });
                Say(_panel, _draft.work == NpcDoc.TheSwift ? "Up and down The Swift, the bullet train: tickets, the doors, and the stops called out. They go to Valeyard Cross on foot or by the underground." : "Up and down The Valeyard, the steam train: tickets, the doors, and the stops called out. They go to Valeyard Cross on foot or by the underground.", 22, Faint, TextAnchor.UpperLeft, 0, down + 6, Wide, 100); return;
            }
            float top = y + 140, high = 724 - top;
            var win = Window(_panel, 0, top, 716, high);
            float at = 0;
            foreach (var (place, name, kind) in Places(false))
            {
                string p = place;
                Row(win.inside, at, 716, name, Names(NpcDoc.WorkingAt(place).Where(q => q.id != _draft.id), kind), _draft.work == place, () => { _draft.work = p; Touched(); });
                at += 62;
            }
            if (at == 0) Say(win.inside, "There is nowhere on the street to work yet: build a house in the house editor first.", 22, Faint, TextAnchor.UpperLeft, 0, 0, 700, 80);
            win.tall = at; win.Go(0);
        }

        // ------------------------------------------------------------------ their day

        static readonly string[] Week = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };

        PlaceHours HoursFor(string place)
        {
            if (_hours.TryGetValue(place, out var h)) return h;
            var live = NpcDoc.HoursOf(place);
            h = live != null ? Newtonsoft.Json.JsonConvert.DeserializeObject<PlaceHours>(Json(live)) : place == NpcDoc.Store ? new PlaceHours { place = place } : new PlaceHours { place = place, opens = "11:30", closes = "21:00" };
            _hours[place] = h; _hoursKept[place] = Json(h);
            return h;
        }

        /// <summary>A time to nudge by a quarter of an hour either way.</summary>
        void Stepper(float x, float top, string value, string fallback, Action<string> set)
        {
            int m = Npc.Minutes(value, Npc.Minutes(fallback, 9 * 60));
            Press(_panel, "–", x, top + 4, 44, 44, Soft, () => { set(Npc.Clock(m - 15)); Panel(); Bar(); }, 28);
            Say(_panel, Npc.Clock(m), 27, Ink, TextAnchor.MiddleCenter, x + 46, top, 96, 52);
            Press(_panel, "+", x + 144, top + 4, 44, 44, Soft, () => { set(Npc.Clock(m + 15)); Panel(); Bar(); }, 28);
        }

        void TimeRow(string label, float top, string value, string fallback, Action<string> set)
        {
            Say(_panel, label, 22, Ink, TextAnchor.MiddleLeft, 0, top, 230, 52);
            Stepper(240, top, value, fallback, set);
        }

        /// <summary>A break that may not be there at all: from and to, or one chip that says there is none.</summary>
        void BreakRow(string label, float top, string from, string to, Action<string, string> set, string from0, string to0)
        {
            Say(_panel, label, 22, Ink, TextAnchor.MiddleLeft, 0, top, 230, 52);
            bool has = !string.IsNullOrEmpty(from) && !string.IsNullOrEmpty(to);
            if (!has) { Chip(_panel, "NONE: ADD ONE", false, 240, top + 6, () => { set(from0, to0); Panel(); Bar(); }); return; }
            Stepper(240, top, from, from0, v => set(v, to));
            Say(_panel, "to", 20, Faint, TextAnchor.MiddleCenter, 428, top, 28, 52);
            Stepper(456, top, to, to0, v => set(from, v));
            Chip(_panel, "NONE", false, 654, top + 6, () => { set("", ""); Panel(); Bar(); }, 16);
        }

        void DayChips(float top, string value, Action<string> set)
        {
            var off = (value ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToList();
            float x = 0;
            foreach (var day in Week)
            {
                string d = day;
                x += 8 + Chip(_panel, d.Substring(0, 3).ToUpperInvariant(), off.Contains(d), x, top, () =>
                {
                    if (!off.Remove(d)) off.Add(d);
                    set(string.Join(",", Week.Where(off.Contains))); Panel(); Bar();
                });
            }
        }

        void Day()
        {
            string job = _draft.job ?? "";
            float y = 0;
            if (job == NpcDoc.Jobs.None)
            {
                Say(_panel, "With no job, their days are their own: up in the morning, about the house and the street, home by evening and to bed at night. Give them work under Work and its hours are set here.", 22, Faint, TextAnchor.UpperLeft, 0, 0, Wide, 130).verticalOverflow = VerticalWrapMode.Overflow;
                y = 150;
            }
            else
            {
                bool placeKeeps = NpcDoc.Jobs.KeepsHours(job) && !string.IsNullOrEmpty(_draft.work);
                if (placeKeeps)
                {
                    var h = HoursFor(_draft.work);
                    Head(_panel, (NpcDoc.PlaceName(_draft.work) + "'s hours").ToUpperInvariant() + "   (for everyone who works there)", 0, y); y += 32;
                    TimeRow("Opens", y, h.opens, "09:00", v => h.opens = v); y += 56;
                    TimeRow("Closes", y, h.closes, "17:30", v => h.closes = v); y += 56;
                    BreakRow("Shut for a break", y, h.breakFrom, h.breakTo, (a, b) => { h.breakFrom = a; h.breakTo = b; }, "13:00", "13:45"); y += 60;
                    Say(_panel, "Shut on", 22, Ink, TextAnchor.MiddleLeft, 0, y, 200, 40); y += 42;
                    DayChips(y, h.dayShut, v => h.dayShut = v); y += 62;
                }
                Head(_panel, "THEIR OWN DAY", 0, y); y += 32;
                TimeRow(placeKeeps ? "Comes in at" : "Starts work", y, _draft.start, "08:30", v => _draft.start = v); y += 56;
                TimeRow(placeKeeps ? "Goes home at" : "Finishes", y, _draft.end, "18:00", v => _draft.end = v); y += 56;
                if (!placeKeeps) { BreakRow("A break for lunch", y, _draft.breakFrom, _draft.breakTo, (a, b) => { _draft.breakFrom = a; _draft.breakTo = b; }, "13:00", "13:45"); y += 60; }
                Say(_panel, "A cup of tea at", 22, Ink, TextAnchor.MiddleLeft, 0, y, 230, 52);
                if (string.IsNullOrEmpty(_draft.tea)) Chip(_panel, "NONE: ADD ONE", false, 240, y + 6, () => { _draft.tea = "15:30"; Panel(); Bar(); });
                else { Stepper(240, y, _draft.tea, "15:30", v => _draft.tea = v); Chip(_panel, "NONE", false, 446, y + 6, () => { _draft.tea = ""; Panel(); Bar(); }, 16); }
                y += 60;
                Say(_panel, "Days off", 22, Ink, TextAnchor.MiddleLeft, 0, y, 200, 40); y += 42;
                DayChips(y, _draft.dayOff, v => _draft.dayOff = v); y += 62;
            }
            bool game = NpcDoc.Now.clock != "real";
            Say(_panel, game
                ? "People live by the game's day: a whole day in every real hour, sunrise at 06:00 and sunset at 20:00 by their clock. (To have them keep your computer's clock instead: Settings, World, People's day.)"
                : "People live by your computer's clock: 09:00 here is nine in the morning where you are. (To have them keep the game's day instead: Settings, World, People's day.)",
                19, Faint, TextAnchor.UpperLeft, 0, Mathf.Max(y + 6, 640), Wide, 86).verticalOverflow = VerticalWrapMode.Overflow;
        }

        // ------------------------------------------------------------------ what they say by themselves

        static readonly Dictionary<string, string> MomentWord = new Dictionary<string, string>
        {
            ["hello"] = "Hello", ["bye"] = "Goodbye", ["ouch"] = "Ouch", ["door"] = "At their door", ["next"] = "Next, please", ["sale"] = "After a sale", ["serve"] = "Serving a plate",
            ["order"] = "Ordering food", ["thanks"] = "Paying for a meal", ["deli"] = "At the deli", ["closing"] = "Closing time", ["off"] = "Off home", ["later"] = "Ending a talk",
        };
        bool _writing;

        void Lines()
        {
            _draft.lines ??= new Dictionary<string, List<string>>();
            float y = 0;
            foreach (var (key, what) in NpcDoc.Moments)
            {
                string k = key; bool on = k == _moment;
                var tap = Press(_panel, "", 0, y, 236, 42, on ? Hot : Look.Row, () => { _moment = k; Panel(); });
                var t = Look.Words(tap.transform, "Word", 21, on ? Color.white : Ink, TextAnchor.MiddleLeft); t.text = MomentWord.TryGetValue(k, out var w) ? w : Cap(k); Place(t.rectTransform, 16, 0, 170, 42);
                _draft.lines.TryGetValue(k, out var has);
                var n = Look.Words(tap.transform, "Count", 17, on ? Color.white : Faint, TextAnchor.MiddleRight); n.text = (has?.Count(l => !string.IsNullOrWhiteSpace(l)) ?? 0).ToString(); Place(n.rectTransform, 180, 0, 42, 42);
                y += 46;
            }
            string about = NpcDoc.Moments.FirstOrDefault(m => m.key == _moment).what ?? "";
            Say(_panel, about, 23, Ink, TextAnchor.MiddleLeft, 256, 0, 474, 38);
            if (!_draft.lines.TryGetValue(_moment, out var set) || set == null) _draft.lines[_moment] = set = new List<string>();
            for (int i = 0; i < 5; i++)
            {
                int at = i;
                Field(_panel, i < set.Count ? set[i] : "", i == set.Count ? "Another thing they might say" : "", 256, 46 + i * 60, 474, 52, 120, false, v =>
                {
                    while (set.Count <= at) set.Add("");
                    set[at] = v; Bar();
                }, null);
            }
            string hint = _moment == "order" ? "{dish} becomes what they are ordering."
                : new[] { "hello", "bye", "next", "sale", "door", "later" }.Contains(_moment) ? "{name} becomes the name of whoever they are talking to."
                : "";
            Say(_panel, hint + (hint.Length > 0 ? " " : "") + "They say one of these, in turn. With none, they say nothing then.", 19, Faint, TextAnchor.UpperLeft, 256, 352, 474, 80).verticalOverflow = VerticalWrapMode.Overflow;
            Press(_panel, _writing ? "WRITING…" : "WRITE THEIR LINES", 0, 612, 300, 56, Hot, Write, 22, _writing);
            Press(_panel, "THE PLAIN ONES", 312, 612, 220, 56, Soft, () => { _draft.lines = NpcDoc.StartingLines(); Panel(); Bar(); }, 21, _writing);
            Say(_panel, "Writing asks the AI once, now, for a whole set in their own way of talking (from who they are, under Who). Nothing is spent after that: these lines are all they say until someone talks to them.", 18, Faint, TextAnchor.UpperLeft, 0, 676, Wide, 50).verticalOverflow = VerticalWrapMode.Overflow;
        }

        async void Write()
        {
            if (_writing) return;
            var d = _draft; _writing = true; Panel();
            Dictionary<string, List<string>> got = null;
            try { got = await Npc.WriteLines(d.Clone()); } catch (Exception e) { Debug.LogWarning("[People] couldn't have their lines written: " + e.Message); }
            if (this == null) return;
            _writing = false;
            if (got == null) Note("The AI didn't come back with lines. Is it running? (Settings, AI friend)");
            else if (_draft == d) { foreach (var kv in got) d.lines[kv.Key] = kv.Value; Note($"{d.name}'s lines are written. Save to keep them."); }
            if (_tab == "lines") Panel();
            Bar();
        }

        // ------------------------------------------------------------------ somebody at random

        /// <summary>The dice: a new set of everything about the one on the stand except who they already are to the game
        /// (their place on the street's list, their memories) and their voice.</summary>
        void Roll()
        {
            var r = new System.Random();
            T Any<T>(IList<T> of) => of[r.Next(of.Count)];
            string[] names = { "Ada", "Tom", "Mina", "Leo", "Iris", "Nora", "Felix", "Ruth", "Otto", "Lena", "Hugo", "Wren", "Cal", "Juno", "Abel", "Dot", "Ezra", "Faye", "Gus", "Hana", "Ivo", "Kit", "Lou", "Mabel", "Ned", "Opal", "Pip", "Rosa", "Theo", "Uma", "Vera", "Walt", "Zoe", "Bea", "Cleo", "Dan", "Elsie", "Fred", "Greta", "Hal" };
            var free = names.Where(n => NpcDoc.All.All(p => p.id == _draft.id || !string.Equals(p.name, n, StringComparison.OrdinalIgnoreCase))).ToList();
            if (free.Count > 0) _draft.name = Any(free);
            _draft.traits = NpcDoc.Traits.OrderBy(_ => r.Next()).Take(3).ToList();
            _draft.about = "";
            _draft.size = Mathf.Round((0.90f + (float)r.NextDouble() * 0.20f) * 100f) / 100f;
            _draft.tint = r.Next(4) == 0 ? Washes[1 + r.Next(Washes.Length - 1)] : "";
            var bodies = Bodies(); if (bodies.Count > 0) _draft.avatar = Any(bodies);
            // work that needs no particular place, or a house on the street to work at; the store keeps who it has
            var houses = Places(false);
            if (!(_place != null && _draft.work == _place))
            {
                var jobs = new List<string> { NpcDoc.Jobs.None, NpcDoc.Jobs.None, NpcDoc.Jobs.Rounds, NpcDoc.Jobs.Conductor };
                if (houses.Count > 0) { jobs.Add(NpcDoc.Jobs.Indoors); jobs.Add(NpcDoc.Jobs.Outdoors); }
                _draft.job = Any(jobs); _draft.title = "";
                _draft.work = _draft.job == NpcDoc.Jobs.Indoors || _draft.job == NpcDoc.Jobs.Outdoors ? Any(houses).place : _draft.job == NpcDoc.Jobs.Conductor ? Any(new[] { NpcDoc.TheValeyard, NpcDoc.TheSwift }) : "";
                if (_draft.job == NpcDoc.Jobs.Rounds) _draft.title = Any(new[] { "mail carrier", "milk carrier", "paper carrier", "window cleaner" });
                if (_draft.job == NpcDoc.Jobs.Indoors) _draft.title = Any(new[] { "housekeeper", "painter", "piano teacher", "handyman", "babysitter" });
                if (_draft.job == NpcDoc.Jobs.Outdoors) _draft.title = Any(new[] { "gardener", "window cleaner", "fence painter" });
            }
            if (!(_place != null && _draft.home == _place))
            {
                var homes = Places(true).Where(h => h.kind != "in the town" && !NpcDoc.LivingAt(h.place).Any(p => p.id != _draft.id)).ToList();
                _draft.home = homes.Count > 0 && r.Next(4) > 0 ? Any(homes).place : r.Next(2) == 0 ? NpcDoc.Nearest : "";
            }
            int start = 7 * 60 + 30 + r.Next(0, 11) * 15, end = 16 * 60 + r.Next(0, 13) * 15;
            _draft.start = Npc.Clock(start); _draft.end = Npc.Clock(end);
            _draft.breakFrom = Npc.Clock(12 * 60 + r.Next(0, 5) * 15); _draft.breakTo = Npc.Clock(Npc.Minutes(_draft.breakFrom, 780) + 30 + r.Next(0, 3) * 15);
            _draft.tea = r.Next(2) == 0 ? "" : Npc.Clock(15 * 60 + r.Next(0, 5) * 15);
            _draft.dayOff = Any(new[] { "Sunday", "Saturday,Sunday", "Monday", "Wednesday", "Sunday,Monday", "" });
            _draft.lines = NpcDoc.StartingLines();
            Touched(); Tiles();
        }

        // ------------------------------------------------------------------ a screen about one place

        /// <summary>Under their name, when the screen was opened for a place: whether this one lives there, works there.</summary>
        void Here()
        {
            Clear(_here);
            if (_place == null || _draft == null) return;
            bool store = _place == NpcDoc.Store, works = _draft.work == _place && _draft.job != NpcDoc.Jobs.None, lives = _draft.home == _place;
            var probe = Look.Words(_here, "Probe", 20, Ink); probe.text = "WORKS HERE"; float w1 = Mathf.Ceil(probe.preferredWidth) + 30; probe.text = "LIVES HERE"; float w2 = store ? 0 : Mathf.Ceil(probe.preferredWidth) + 38; DestroyImmediate(probe.gameObject);
            float x = (800 - w1 - w2) / 2;
            Chip(_here, "WORKS HERE", works, x, 0, () =>
            {
                if (works) { _draft.job = NpcDoc.Jobs.None; _draft.work = ""; }
                else
                {
                    _draft.work = _place;
                    if (store) { if (!NpcDoc.Jobs.AtStore(_draft.job)) _draft.job = NpcDoc.Jobs.Clerk; }
                    else if (_draft.job == NpcDoc.Jobs.None || _draft.job == NpcDoc.Jobs.Rounds || NpcDoc.Jobs.AtStore(_draft.job)) _draft.job = NpcDoc.Jobs.Indoors;
                }
                Touched();
            });
            if (!store) Chip(_here, "LIVES HERE", lives, x + w1 + 8, 0, () => { _draft.home = lives ? NpcDoc.Nearest : _place; Touched(); });
        }
    }
}
