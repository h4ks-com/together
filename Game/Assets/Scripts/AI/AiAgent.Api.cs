using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Together.AI
{
    /// <summary>
    /// A third place to think: Claude through Anthropic's own API (the Messages API, straight over HTTPS as the game
    /// already talks to Ollama), paid for with the host's API key. The key is the host's secret: it lives in one file in
    /// the game's data folder (ai/anthropic-key.txt), or in ANTHROPIC_API_KEY, is sent nowhere but to Anthropic, and is
    /// never written to a log or put on a command line.
    ///
    /// Unlike the Claude Code way, her actions go as real tools here, and what came of each goes back as its result.
    /// </summary>
    public partial class AiAgent
    {
        public const string ApiDefaultModel = "claude-opus-5-6";
        string _effort = "low";
        static readonly HttpClient ApiHttp = new HttpClient { Timeout = TimeSpan.FromSeconds(170) };

        public static string ApiKeyPath => Path.Combine(AiSpawner.Folder, "anthropic-key.txt");

        /// <summary>The host's key: the file first, then ANTHROPIC_API_KEY. Null: none.</summary>
        public static string ApiKey()
        {
            if (ApiTestKey != null) return ApiTestKey;
            try { if (File.Exists(ApiKeyPath)) { var k = File.ReadAllText(ApiKeyPath).Trim(); if (k.Length > 0) return k; } }
            catch (Exception) { }
            var env = (Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY") ?? "").Trim();
            return env.Length > 0 ? env : null;
        }

        public static void SetApiKey(string key)
        {
            Directory.CreateDirectory(AiSpawner.Folder);
            key = (key ?? "").Trim();
            if (key.Length == 0) { if (File.Exists(ApiKeyPath)) File.Delete(ApiKeyPath); }
            else File.WriteAllText(ApiKeyPath, key);
        }

        /// <summary>The key as it may be shown: its last four characters only.</summary>
        public static string ApiKeyShown()
        {
            var k = ApiKey();
            return k == null ? "None yet" : "…" + (k.Length > 4 ? k.Substring(k.Length - 4) : k);
        }

        /// <summary>For the test only (ApiTest): a made-up key and a stand-in server on this computer, so the host's real
        /// key is never read and nothing is asked of Anthropic.</summary>
        internal static string ApiTestKey, ApiTestBase;

        static string ApiBase() => (ApiTestBase ?? Environment.GetEnvironmentVariable("ANTHROPIC_BASE_URL") ?? "https://api.anthropic.com").TrimEnd('/');

        static string ApiModel(string model) => string.IsNullOrWhiteSpace(model) || model.Contains(':') || !model.StartsWith("claude") ? ApiDefaultModel : model.Trim();

        static string ApiEffort(string effort)
        {
            effort = (effort ?? "").Trim().ToLowerInvariant();
            return effort == "medium" || effort == "high" || effort == "xhigh" || effort == "max" ? effort : "low";
        }

        // (the models that can hand a declined turn to another model on Anthropic's side)
        static readonly string[] ApiFallbackModels = { "claude-fable-5-2", "claude-fable-5-1", "claude-opus-5-6", "claude-opus-5-5", "claude-opus-5", "claude-sonnet-5-6", "claude-sonnet-5-5" };

        /// <summary>The request as it goes out: the game's Ollama-shaped talk (system, user with pictures, assistant with
        /// tool_calls, tool) turned into Anthropic's (tool_use blocks with ids, their results first in the next user
        /// message, never two halves without the other).</summary>
        public static JObject ApiBody(JArray messages, JArray tools, string model, string effort)
        {
            model = ApiModel(model);
            string system = messages.Count > 0 && (string)messages[0]["role"] == "system" ? (string)messages[0]["content"] ?? "" : "";
            var outp = new JArray();
            var waiting = new List<KeyValuePair<string, string>>();      // tool_use ids still owed a result, with their names
            int made = 0;

            JArray UserBlocks()
            {
                if (outp.Count > 0 && (string)outp[outp.Count - 1]["role"] == "user") return (JArray)outp[outp.Count - 1]["content"];
                var blocks = new JArray();
                outp.Add(new JObject { ["role"] = "user", ["content"] = blocks });
                return blocks;
            }
            void Settle()
            {
                if (waiting.Count == 0) return;
                var blocks = UserBlocks();
                foreach (var w in waiting) blocks.Add(new JObject { ["type"] = "tool_result", ["tool_use_id"] = w.Key, ["content"] = "(no word came back about this)" });
                waiting.Clear();
            }

            for (int i = messages.Count > 0 && (string)messages[0]["role"] == "system" ? 1 : 0; i < messages.Count; i++)
            {
                var m = messages[i];
                string role = (string)m["role"], content = (string)m["content"] ?? "";
                if (role == "tool")
                {
                    string name = (string)m["tool_name"] ?? "";
                    int at = waiting.FindIndex(w => w.Value == name);
                    if (at < 0 && waiting.Count > 0 && name.Length == 0) at = 0;
                    if (at >= 0)
                    {
                        // (results stand first in the message after the one that asked: nothing else has been put there yet)
                        UserBlocks().Add(new JObject { ["type"] = "tool_result", ["tool_use_id"] = waiting[at].Key, ["content"] = content.Length > 0 ? content : "(done)" });
                        waiting.RemoveAt(at);
                    }
                    else { Settle(); UserBlocks().Add(new JObject { ["type"] = "text", ["text"] = $"(what came of {(name.Length > 0 ? name : "that")}: {content})" }); }
                }
                else if (role == "assistant")
                {
                    Settle();
                    var blocks = new JArray();
                    if (content.Trim().Length > 0) blocks.Add(new JObject { ["type"] = "text", ["text"] = content.Trim() });
                    if (m["tool_calls"] is JArray calls)
                        foreach (var c in calls)
                        {
                            string name = (string)c["function"]?["name"];
                            if (string.IsNullOrEmpty(name)) continue;
                            string id = "toolu_tg" + (++made).ToString("D4");
                            var args = c["function"]?["arguments"];
                            if (args is JValue v && v.Type == JTokenType.String) { try { args = JObject.Parse((string)v); } catch (Exception) { args = null; } }
                            blocks.Add(new JObject { ["type"] = "tool_use", ["id"] = id, ["name"] = name, ["input"] = args as JObject ?? new JObject() });
                            waiting.Add(new KeyValuePair<string, string>(id, name));
                        }
                    if (blocks.Count == 0) continue;
                    if (outp.Count == 0) outp.Add(new JObject { ["role"] = "user", ["content"] = new JArray { new JObject { ["type"] = "text", ["text"] = "(earlier)" } } });
                    outp.Add(new JObject { ["role"] = "assistant", ["content"] = blocks });
                }
                else      // user, or a note from the game part-way through
                {
                    Settle();
                    var blocks = UserBlocks();
                    if (m["images"] is JArray imgs)
                        foreach (var img in imgs)
                        {
                            string data = img.ToString();
                            byte[] bytes; try { bytes = Convert.FromBase64String(data); } catch (Exception) { continue; }
                            blocks.Add(new JObject { ["type"] = "image", ["source"] = new JObject { ["type"] = "base64", ["media_type"] = MimeOf(bytes), ["data"] = data } });
                        }
                    string text = role == "system" ? "(From the game: " + content + ")" : content;
                    if (text.Trim().Length > 0 || blocks.Count == 0) blocks.Add(new JObject { ["type"] = "text", ["text"] = text.Trim().Length > 0 ? text : "(nothing new)" });
                }
            }
            Settle();
            if (outp.Count == 0 || (string)outp[outp.Count - 1]["role"] != "user")
                UserBlocks().Add(new JObject { ["type"] = "text", ["text"] = tools != null ? "What do you do now?" : "(go on)" });

            var body = new JObject
            {
                ["model"] = model,
                ["max_tokens"] = 16000,
                ["messages"] = outp,
                ["cache_control"] = new JObject { ["type"] = "ephemeral" },
            };
            if (system.Length > 0) body["system"] = system;
            // (the two oldest models still served take no effort setting)
            if (!model.Contains("haiku-4-5") && !model.Contains("sonnet-4-5")) body["output_config"] = new JObject { ["effort"] = ApiEffort(effort) };
            if (ApiFallbackModels.Contains(model)) body["fallbacks"] = "default";
            if (tools != null)
            {
                var list = new JArray();
                foreach (var t in tools)
                {
                    var f = t["function"];
                    string name = (string)f?["name"];
                    if (string.IsNullOrEmpty(name)) continue;
                    var schema = f["parameters"] as JObject != null ? (JObject)f["parameters"].DeepClone() : new JObject();
                    if (schema["type"] == null) schema["type"] = "object";
                    if (schema["properties"] == null) schema["properties"] = new JObject();
                    list.Add(new JObject { ["name"] = name, ["description"] = (string)f["description"] ?? "", ["input_schema"] = schema });
                }
                if (list.Count > 0) body["tools"] = list;
            }
            return body;
        }

        /// <summary>Anthropic's answer in the shape the rest of her mind knows: { content, tool_calls, usage }.</summary>
        public static JObject ApiAnswer(JObject j)
        {
            string stop = (string)j["stop_reason"];
            if (stop == "refusal") throw new MindException("Claude declined to answer this (" + ((string)j["stop_details"]?["category"] ?? "no reason given") + ")", false);
            var answer = new JObject { ["role"] = "assistant", ["content"] = "" };
            var text = new StringBuilder();
            var calls = new JArray();
            if (j["content"] is JArray blocks)
                foreach (var b in blocks)
                {
                    string type = (string)b["type"];
                    if (type == "text") { if (text.Length > 0) text.Append('\n'); text.Append((string)b["text"] ?? ""); }
                    else if (type == "tool_use" && stop == "tool_use")
                        calls.Add(new JObject { ["function"] = new JObject { ["name"] = (string)b["name"], ["arguments"] = b["input"] as JObject ?? new JObject() } });
                }
            answer["content"] = text.ToString().Trim();
            if (calls.Count > 0) answer["tool_calls"] = calls;
            if (j["usage"] is JObject usage) answer["usage"] = usage;
            if (stop == "max_tokens" && calls.Count == 0 && text.Length == 0) throw new MindException("Claude ran out of room before answering", true);
            return answer;
        }

        static async Task<JObject> AskApi(JArray messages, JArray tools, string model, string effort)
        {
            string key = ApiKey();
            if (key == null) throw new MindException("there is no Anthropic API key yet (Menu, AI companions, her mind)", false);
            var body = ApiBody(messages, tools, model, effort);
            using (var req = new HttpRequestMessage(HttpMethod.Post, ApiBase() + "/v1/messages"))
            {
                req.Headers.TryAddWithoutValidation("x-api-key", key);
                req.Headers.TryAddWithoutValidation("anthropic-version", "2026-10-21");
                if (body["fallbacks"] != null) req.Headers.TryAddWithoutValidation("anthropic-beta", "server-side-fallback-2026-07-01");
                req.Content = new StringContent(body.ToString(Formatting.None), Encoding.UTF8, "application/json");
                HttpResponseMessage resp;
                try { resp = await ApiHttp.SendAsync(req); }
                catch (TaskCanceledException) { throw new MindException("Anthropic took too long to answer", true); }
                catch (HttpRequestException e) { throw new MindException("couldn't reach Anthropic (" + e.Message + ")", true); }
                string text = await resp.Content.ReadAsStringAsync();
                int code = (int)resp.StatusCode;
                if (!resp.IsSuccessStatusCode)
                {
                    string said = text;
                    try { said = (string)JObject.Parse(text)["error"]?["message"] ?? text; } catch (Exception) { }
                    if (code == 401) throw new MindException("Anthropic doesn't accept this API key", false);
                    if (code == 403) throw new MindException("this API key may not do that: " + Short(said, 200), false);
                    if (code == 404) throw new MindException("Anthropic knows no model called " + (string)body["model"], false);
                    if (code == 400 || code == 413 || code == 422) throw new MindException("Anthropic couldn't take the request: " + Short(said, 300), false);
                    throw new MindException($"Anthropic said {code}: {Short(said, 200)}", true);      // 429, 5xx, 529: worth another go later
                }
                JObject j;
                try { j = JObject.Parse(text); }
                catch (Exception) { throw new MindException("Anthropic answered with something that isn't JSON: " + Short(text, 200), true); }
                return ApiAnswer(j);
            }
        }
    }
}
