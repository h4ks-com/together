using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace Together.AI
{
    /// <summary>
    /// The models an Ollama has, and what each can do: see pictures ("vision"), use tools (act), think. Ollama says so
    /// itself (/api/show "capabilities"); an older Ollama that doesn't is read from the model's details instead.
    /// </summary>
    public static class OllamaModels
    {
        public class Model
        {
            public string name;
            public HashSet<string> caps = new HashSet<string>();
            public bool Sees => caps.Contains("vision");
            public bool Acts => caps.Contains("tools");
            public string Tags
            {
                get
                {
                    var t = new List<string>();
                    if (Sees) t.Add("sees pictures");
                    if (Acts) t.Add("uses tools");
                    if (caps.Contains("thinking")) t.Add("thinks");
                    return t.Count > 0 ? string.Join(" · ", t) : "text only";
                }
            }
        }

        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(6) };
        static readonly Dictionary<string, (DateTime at, List<Model> list)> _cache = new Dictionary<string, (DateTime, List<Model>)>();

        /// <summary>Every model this Ollama has (null if it can't be reached). Kept for a minute.</summary>
        public static async Task<List<Model>> List(string url)
        {
            url = (url ?? "").TrimEnd('/');
            lock (_cache) if (_cache.TryGetValue(url, out var c) && (DateTime.UtcNow - c.at).TotalSeconds < 60) return c.list;
            try
            {
                var tags = JObject.Parse(await Http.GetStringAsync(url + "/api/tags"));
                var names = ((JArray)tags["models"] ?? new JArray()).Select(m => (string)m["name"]).Where(n => !string.IsNullOrEmpty(n)).OrderBy(n => n).ToList();
                var list = (await Task.WhenAll(names.Select(n => Describe(url, n)))).ToList();
                lock (_cache) _cache[url] = (DateTime.UtcNow, list);
                return list;
            }
            catch (Exception) { return null; }
        }

        /// <summary>What one model can do (an empty set if Ollama can't say).</summary>
        public static async Task<Model> Describe(string url, string name)
        {
            var m = new Model { name = name };
            try
            {
                var resp = await Http.PostAsync(url.TrimEnd('/') + "/api/show", new StringContent(new JObject { ["model"] = name }.ToString(), Encoding.UTF8, "application/json"));
                var j = JObject.Parse(await resp.Content.ReadAsStringAsync());
                if (j["capabilities"] is JArray caps) foreach (var c in caps) m.caps.Add((string)c);
                else
                {
                    // an older Ollama: a picture-reading part, or a family known for it, means it sees; a template with tools, that it acts
                    var fams = j["details"]?["families"] as JArray;
                    if (j["projector_info"] != null || (fams != null && fams.Any(f => (string)f == "clip" || (string)f == "mllama"))) m.caps.Add("vision");
                    if (((string)j["template"] ?? "").Contains(".Tools")) m.caps.Add("tools");
                }
            }
            catch (Exception) { }
            return m;
        }
    }
}
