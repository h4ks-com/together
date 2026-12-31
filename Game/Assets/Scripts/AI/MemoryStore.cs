using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Together.AI
{
    /// <summary>
    /// A character's long memory: everything they have chosen to remember and every part of their story, kept for good
    /// in a small vector database of their own (a file beside their other files: one memory to a line, each with its
    /// embedding). Nothing is ever dropped for being old. What comes back is what is nearest in meaning to what is
    /// happening now: the text is turned into a vector by an embedding model in Ollama and compared with every memory's
    /// vector. Without the model (it has to be fetched once) memories still come back, matched by their words.
    /// </summary>
    public class MemoryStore
    {
        public class Item
        {
            public string id, t, kind, text, m;
            [JsonIgnore] public float[] v;
            public string e;      // the vector, as it is kept in the file
        }

        // ------------------------------------------------------------------ which model, and whether it is there

        [Serializable] class Settings { public string model = "embeddinggemma"; }
        static Settings _settings;
        static string SettingsPath => Path.Combine(AiSpawner.Folder, "memory.json");

        public static string Model
        {
            get
            {
                if (_settings == null)
                {
                    try { _settings = File.Exists(SettingsPath) ? JsonUtility.FromJson<Settings>(File.ReadAllText(SettingsPath)) : null; } catch (Exception) { }
                    _settings ??= new Settings();
                }
                return string.IsNullOrWhiteSpace(_settings.model) ? "embeddinggemma" : _settings.model.Trim();
            }
            set
            {
                _ = Model;
                _settings.model = (value ?? "").Trim();
                try { Directory.CreateDirectory(AiSpawner.Folder); File.WriteAllText(SettingsPath, JsonUtility.ToJson(_settings, true)); } catch (Exception) { }
                _ready = null; _readyAt = -999f;
            }
        }

        static string Url => (AiSpawner.Current.ollama ?? "http://127.0.0.1:11434").TrimEnd('/');
        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        static readonly HttpClient Slow = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
        static bool? _ready; static float _readyAt = -999f; static string _readyFor;
        static bool _told;
        public static bool Fetching { get; private set; }

        /// <summary>What is known so far of whether the embedding model is there (null: not asked yet).</summary>
        public static bool? ReadyKnown => _readyFor == Model ? _ready : null;

        /// <summary>Is the embedding model in Ollama? (Asked again now and then: it may be fetched meanwhile.)</summary>
        public static async Task<bool> Ready()
        {
            string model = Model;
            if (_ready.HasValue && _readyFor == model && Time.realtimeSinceStartup - _readyAt < (_ready.Value ? 600f : 45f)) return _ready.Value;
            _readyAt = Time.realtimeSinceStartup; _readyFor = model;
            try
            {
                var text = await (await Http.GetAsync(Url + "/api/tags")).Content.ReadAsStringAsync();
                var names = (JObject.Parse(text)["models"] as JArray ?? new JArray()).Select(x => (string)x["name"] ?? "").ToList();
                _ready = names.Any(n => n == model || n == model + ":latest" || n.StartsWith(model + ":", StringComparison.Ordinal) && !model.Contains(':'));
            }
            catch (Exception) { _ready = false; }
            if (_ready == false && !_told && !Application.isBatchMode)
            {
                _told = true;
                Debug.Log($"[Memory] the embedding model '{model}' is not in Ollama: memories come back by their words only");
            }
            return _ready.Value;
        }

        /// <summary>Fetches the embedding model into Ollama (once; a few hundred megabytes). The answer is what to tell whoever asked.</summary>
        public static async Task<string> Fetch()
        {
            if (Fetching) return "Already fetching it.";
            Fetching = true;
            try
            {
                var body = new JObject { ["model"] = Model, ["stream"] = false };
                var resp = await Slow.PostAsync(Url + "/api/pull", new StringContent(body.ToString(Formatting.None), Encoding.UTF8, "application/json"));
                var text = await resp.Content.ReadAsStringAsync();
                _ready = null; _readyAt = -999f;
                bool ok = resp.IsSuccessStatusCode && text.Contains("success") && await Ready();
                return ok ? $"The memory model ({Model}) is here: memories now come back by meaning." : $"Couldn't fetch {Model}: {(text.Length > 160 ? text.Substring(0, 160) : text)}";
            }
            catch (Exception e) { return $"Couldn't fetch {Model}: is Ollama running? ({e.Message})"; }
            finally { Fetching = false; }
        }

        /// <summary>How vectors made now are marked: the model, and the way the text was put to it (a change in either
        /// means the old vectors are made again).</summary>
        static string Mark => Model + (Model.Contains("embeddinggemma") ? "|asked" : "");

        /// <summary>Some models want to be told what a text is for: a thing to be found, or the question that finds it.</summary>
        static async Task<List<float[]>> Embed(List<string> texts, bool question = false)
        {
            if (Model.Contains("embeddinggemma")) texts = texts.Select(t => (question ? "task: search result | query: " : "title: none | text: ") + t).ToList();
            var body = new JObject { ["model"] = Model, ["input"] = new JArray(texts), ["keep_alive"] = "30m" };
            var resp = await Http.PostAsync(Url + "/api/embed", new StringContent(body.ToString(Formatting.None), Encoding.UTF8, "application/json"));
            var text = await resp.Content.ReadAsStringAsync();
            if (!resp.IsSuccessStatusCode) throw new Exception("Ollama said " + (int)resp.StatusCode);
            var list = new List<float[]>();
            foreach (var row in JObject.Parse(text)["embeddings"] as JArray ?? new JArray())
            {
                var v = row.Select(x => (float)x).ToArray();
                float len = Mathf.Sqrt(v.Sum(x => x * x));
                if (len > 1e-6f) for (int i = 0; i < v.Length; i++) v[i] /= len;      // (kept at length one: nearness is then a plain dot product)
                list.Add(v);
            }
            if (list.Count != texts.Count) throw new Exception("Ollama sent back the wrong number of vectors");
            return list;
        }

        static string Pack(float[] v) { var b = new byte[v.Length * 4]; Buffer.BlockCopy(v, 0, b, 0, b.Length); return Convert.ToBase64String(b); }
        static float[] Unpack(string e) { var b = Convert.FromBase64String(e); var v = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, v, 0, v.Length * 4); return v; }

        // ------------------------------------------------------------------ one character's memories

        static readonly Dictionary<string, MemoryStore> _stores = new Dictionary<string, MemoryStore>();
        readonly string _path;
        readonly List<Item> _items = new List<Item>();
        readonly HashSet<string> _texts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool _embedding;
        public int Count => _items.Count;
        public int WithVectors => _items.Count(i => i.v != null && i.m == Mark);

        /// <summary>The memories kept under a name ("cappie", "shopkeeper"), in the game's ai folder (or a folder given).</summary>
        public static MemoryStore For(string who, string folder = null)
        {
            string key = new string((who ?? "someone").Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
            string path = Path.Combine(folder ?? AiSpawner.Folder, key + "-memories.jsonl");
            if (!_stores.TryGetValue(path, out var s)) _stores[path] = s = new MemoryStore(path);
            return s;
        }

        MemoryStore(string path)
        {
            _path = path;
            try
            {
                if (File.Exists(path))
                    foreach (var line in File.ReadAllLines(path))
                    {
                        if (string.IsNullOrWhiteSpace(line)) continue;
                        Item it;
                        try { it = JsonConvert.DeserializeObject<Item>(line); } catch (Exception) { continue; }
                        if (it == null || string.IsNullOrWhiteSpace(it.text) || !_texts.Add(it.text)) continue;
                        if (!string.IsNullOrEmpty(it.e)) { try { it.v = Unpack(it.e); } catch (Exception) { it.v = null; } it.e = null; }
                        _items.Add(it);
                    }
                Debug.Log($"[Memory] {Path.GetFileName(path)}: {_items.Count} memories, {_items.Count(i => i.v != null)} with their vectors");
            }
            catch (Exception e) { Debug.LogWarning("[Memory] couldn't read " + path + ": " + e.Message); }
        }

        static string Line(Item it)
        {
            var o = new JObject { ["id"] = it.id, ["t"] = it.t, ["kind"] = it.kind, ["text"] = it.text };
            if (it.v != null) { o["m"] = it.m; o["e"] = Pack(it.v); }
            return o.ToString(Formatting.None);
        }

        /// <summary>Everything kept here goes, for good: the memories and their file.</summary>
        public void Clear()
        {
            int had = _items.Count;
            _items.Clear(); _texts.Clear();
            try { if (File.Exists(_path)) File.Delete(_path); }
            catch (Exception e) { Debug.LogWarning("[Memory] couldn't remove " + _path + ": " + e.Message); }
            Debug.Log($"[Memory] {Path.GetFileName(_path)}: wiped ({had} memories gone)");
        }

        void SaveAll()
        {
            using var savingHere = Hitches.Took("saving", "a long memory"); try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                string tmp = _path + ".tmp";
                File.WriteAllLines(tmp, _items.Select(Line));
                if (File.Exists(_path)) File.Delete(_path);
                File.Move(tmp, _path);
            }
            catch (Exception e) { Debug.LogWarning("[Memory] couldn't save " + _path + ": " + e.Message); }
        }

        /// <summary>Keeps something for good. kind: "note" (chosen to be remembered), "story" (what happened, in a few sentences).</summary>
        public void Add(string kind, string text, string when = null)
        {
            text = (text ?? "").Trim();
            if (text.Length < 3 || !_texts.Add(text)) return;
            var it = new Item { id = Guid.NewGuid().ToString("N").Substring(0, 12), t = when ?? DateTime.Now.ToString("yyyy-MM-dd HH:mm"), kind = kind, text = text };
            _items.Add(it);
            try { Directory.CreateDirectory(Path.GetDirectoryName(_path)); File.AppendAllText(_path, Line(it) + "\n"); }
            catch (Exception e) { Debug.LogWarning("[Memory] couldn't write " + _path + ": " + e.Message); }
            Fill();
        }

        /// <summary>What was in the older memory file (notes and story) is taken in, once: nothing there is changed.</summary>
        public void Import(JObject old)
        {
            if (old == null) return;
            int before = _items.Count;
            foreach (var kind in new[] { "story", "notes" })
                foreach (var n in old[kind] as JArray ?? new JArray())
                    Add(kind == "notes" ? "note" : "story", (string)n["text"], (string)n["t"]);
            if (_items.Count > before) Debug.Log($"[Memory] {Path.GetFileName(_path)}: took in {_items.Count - before} memories from the older file");
            Fill();
        }

        /// <summary>Gives every memory that lacks one its vector (in the background; again if the model has changed).</summary>
        async void Fill()
        {
            if (_embedding) return;
            _embedding = true;
            try
            {
                if (!await Ready()) return;
                string model = Mark;
                bool any = false;
                while (true)
                {
                    var batch = _items.Where(i => i.v == null || i.m != model).Take(16).ToList();
                    if (batch.Count == 0) break;
                    var vecs = await Embed(batch.Select(i => i.text).ToList());
                    for (int i = 0; i < batch.Count; i++) { batch[i].v = vecs[i]; batch[i].m = model; }
                    any = true;
                }
                if (any) { SaveAll(); Debug.Log($"[Memory] {Path.GetFileName(_path)}: every memory has its vector ({model}, {_items.Count} in all)"); }
            }
            catch (Exception e) { Debug.LogWarning("[Memory] couldn't embed: " + e.Message); _ready = null; _readyAt = Time.realtimeSinceStartup; _ready = false; }
            finally { _embedding = false; }
        }

        static readonly HashSet<string> Small = new HashSet<string> { "the", "and", "you", "your", "that", "this", "with", "for", "was", "are", "has", "have", "had", "her", "his", "they", "them", "but", "not", "from", "what", "when", "who", "how", "says", "said", "now", "into", "about", "there", "then", "than", "were", "been", "their", "she", "him", "its", "it's", "just", "some", "can", "will", "would" };
        static List<string> Words(string s) => Regex.Split((s ?? "").ToLowerInvariant(), @"[^\p{L}\p{Nd}]+").Where(w => w.Length >= 3 && !Small.Contains(w)).Select(w => w.Length > 4 && w.EndsWith("s") ? w.Substring(0, w.Length - 1) : w).ToList();

        /// <summary>The memories nearest in meaning to this (by their vectors; by their words when there is no model).
        /// byMeaning says which it was.</summary>
        public async Task<(List<(Item item, float score)> found, bool byMeaning)> Recall(string about, int most = 6, ICollection<string> leaveOut = null)
        {
            var found = new List<(Item, float)>();
            about = (about ?? "").Trim();
            if (about.Length < 3 || _items.Count == 0) return (found, false);
            if (about.Length > 1500) about = about.Substring(about.Length - 1500);
            // asked two ways: as it happened (who said it matters), and what was said by itself (so the speaker's name
            // doesn't outweigh the words); a memory is as near as the nearer of the two makes it
            string said = string.Join(" ", about.Split('\n').Select(l => Regex.Replace(l, @"^\s*\[?[\p{L}' ]{1,30}\b(says|asks|said)\b[^:]{0,60}:\s*", "").Trim('[', ']', '"', ' ')).Where(l => l.Length > 0 && !l.StartsWith("("))).Trim();
            float[] q = null, q2 = null;
            try
            {
                if (await Ready())
                {
                    var ask = new List<string> { about };
                    if (said.Length >= 3 && said != about) ask.Add(said);
                    var asked = Embed(ask, true);
                    if (await Task.WhenAny(asked, Task.Delay(4000)) == asked) { q = asked.Result[0]; if (asked.Result.Count > 1) q2 = asked.Result[1]; }
                }
            }
            catch (Exception e) { Debug.LogWarning("[Memory] couldn't embed what is happening: " + e.Message); }
            string model = Mark;
            if (q != null)
            {
                foreach (var it in _items)
                {
                    if (it.v == null || it.m != model || it.v.Length != q.Length || (leaveOut != null && leaveOut.Contains(it.text))) continue;
                    float dot = 0, dot2 = 0; var v = it.v;
                    for (int i = 0; i < q.Length; i++) dot += q[i] * v[i];
                    if (q2 != null && q2.Length == v.Length) for (int i = 0; i < q2.Length; i++) dot2 += q2[i] * v[i];
                    found.Add((it, Mathf.Max(dot, dot2)));
                }
                // only what is really near: a memory that has nothing to do with now should not come back. "Near" is
                // judged against the rest: clearly nearer than memories in general are, and not far behind the nearest
                if (found.Count > 0)
                {
                    float best = found.Max(f => f.Item2), mean = found.Average(f => f.Item2);
                    float spread = Mathf.Sqrt(found.Average(f => (f.Item2 - mean) * (f.Item2 - mean)));
                    float bar = Mathf.Max(0.2f, best - 0.15f);
                    if (found.Count >= 6) bar = Mathf.Max(bar, mean + 0.75f * spread);
                    found = found.Where(f => f.Item2 >= bar).OrderByDescending(f => f.Item2).Take(most).ToList();
                }
                Fill();
                return (found, true);
            }
            // by words: each word counts for more the fewer memories have it
            var qw = Words(about).Distinct().ToList();
            if (qw.Count == 0) return (found, false);
            var perItem = _items.Select(i => new HashSet<string>(Words(i.text))).ToList();
            var weight = qw.ToDictionary(w => w, w => Mathf.Log(1f + _items.Count / (1f + perItem.Count(p => p.Contains(w)))));
            for (int i = 0; i < _items.Count; i++)
            {
                if (leaveOut != null && leaveOut.Contains(_items[i].text)) continue;
                float s = qw.Where(perItem[i].Contains).Sum(w => weight[w]);
                if (s > 0) found.Add((_items[i], s / Mathf.Sqrt(3f + perItem[i].Count)));
            }
            found = found.OrderByDescending(f => f.Item2).Take(Mathf.Min(most, 4)).ToList();
            return (found, false);
        }

        static string Ago(string t)
        {
            if (!DateTime.TryParse(t, out var d)) return t ?? "";
            int days = (int)(DateTime.Now.Date - d.Date).TotalDays;
            return days <= 0 ? "today" : days == 1 ? "yesterday" : days < 14 ? days + " days ago" : days < 70 ? (days / 7) + " weeks ago" : d.ToString("d MMM yyyy");
        }

        /// <summary>The same, as lines to be read: for what comes back to someone unasked, or the answer to a search of their own.</summary>
        public async Task<string> RecallText(string about, int most = 6, ICollection<string> leaveOut = null)
        {
            var (found, _) = await Recall(about, most, leaveOut);
            return string.Join("\n", found.Select(f => $"- ({Ago(f.item.t)}) {f.item.text}"));
        }

        // ------------------------------------------------------------------ test (-tg-memorytest: no sound, files of its own)

        public static async void Test()
        {
            int wrong = 0;
            void Check(bool ok, string what) { if (!ok) wrong++; Debug.Log($"[MemoryTest] {(ok ? "ok" : "WRONG")}: {what}"); }
            try
            {
                string folder = Path.Combine(Application.temporaryCachePath, "memorytest");
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
                bool ready = await Ready();
                Debug.Log($"[MemoryTest] the embedding model {Model} is {(ready ? "in Ollama: memories come back by meaning" : "NOT in Ollama: memories come back by their words")}");
                var s = For("tester", folder);
                string[] kept =
                {
                    "Val told you she is allergic to peanuts.",
                    "You loved the mushroom risotto that Val cooked.",
                    "Bob beat you at pool three times in a row and was smug about it.",
                    "Val's birthday is on the fourteenth of March.",
                    "You promised to keep back a loaf of bread for Bob on Saturday.",
                    "The radio in the kitchen was playing jazz and you danced with Val.",
                    "Bob is frightened of spiders.",
                    "You painted the living room walls green with Val and got paint in your hair.",
                };
                foreach (var k in kept) s.Add("note", k);
                for (int i = 0; i < 100 && ready && s.WithVectors < kept.Length; i++) await Task.Delay(100);
                Check(s.Count == kept.Length && (!ready || s.WithVectors == kept.Length), $"{s.Count} memories kept{(ready ? $", {s.WithVectors} with a vector" : "")}");
                async Task Ask(string q, string want, bool reach = false)
                {
                    // (several memories come back at a time: the one wanted must be among them; where it came is said)
                    var (found, meaning) = await s.Recall(q, 4);
                    int at = found.FindIndex(f => f.item.text.Contains(want));
                    // (a reach: a link a person would make but that is a long way off in words. Logged, not counted: the
                    // embedding model in use does not make it, and the test says so rather than pretending)
                    if (reach && at < 0) { Debug.Log($"[MemoryTest] beyond it: \"{q}\" did not bring back the memory about {want}"); return; }
                    Check(at >= 0, $"\"{q}\" brings back ({(meaning ? "by meaning" : "by words")}, {(at < 0 ? "NOT among them" : at == 0 ? "first" : "number " + (at + 1))}): {string.Join(" | ", found.Select(f => f.item.text + $" [{f.score:0.00}]"))}");
                }
                await Ask("Val asks: can I have a snack with nuts in it?", "peanuts");
                await Ask("Bob says: fancy a game on the table with the cues?", "pool");
                if (ready) await Ask("Val says: there is a huge creepy crawly with eight legs in the bath", "spiders", true);
                await Ask("Bob has come into the store on Saturday morning", "loaf");
                // read again from the file, as on another day
                _stores.Clear();
                var again = For("tester", folder);
                Check(again.Count == kept.Length && (!ready || again.WithVectors == kept.Length), $"all there when read again from the file ({again.Count}, {again.WithVectors} with a vector)");
                var back = await again.RecallText("what should we cook for dinner tonight?", 2);
                Check(back.Contains("risotto"), "and they still come back: " + back.Replace("\n", " | "));
            }
            catch (Exception e) { wrong++; Debug.Log("[MemoryTest] WRONG: " + e); }
            Debug.Log($"[MemoryTest] done: {wrong} wrong");
        }
    }
}
