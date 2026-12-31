using System;
using System.Collections.Generic;
using System.Diagnostics;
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
    /// Where her thinking happens. Either a model on Ollama (on this computer or another), or Claude through the Claude
    /// Code command line, signed in with the host's own Claude Code login. Both answer in the same shape (what she says,
    /// which tools she calls), so the rest of her mind doesn't care which it is.
    ///
    /// Claude Code is run as a plain answering machine: from an empty folder of its own, with no settings files, no
    /// instruction files, no MCP servers and none of its own tools, and a JSON schema that only lets it answer with her
    /// actions. Nothing it says can touch the computer.
    /// </summary>
    public partial class AiAgent
    {
        string _mind = "ollama";
        static string _claudeExe;

        public static string ClaudeExe()
        {
            if (_claudeExe != null) return _claudeExe.Length > 0 ? _claudeExe : null;
            var places = new List<string>();
            foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
                if (!string.IsNullOrWhiteSpace(dir)) places.Add(dir.Trim());
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            places.Add(Path.Combine(home, ".local", "bin"));
            places.Add(Path.Combine(home, ".claude", "local"));
            places.Add("/usr/local/bin"); places.Add("/opt/homebrew/bin");
            foreach (var dir in places)
                foreach (var name in new[] { "claude.exe", "claude" })
                {
                    try { var p = Path.Combine(dir, name); if (File.Exists(p)) { _claudeExe = p; return p; } }
                    catch (Exception) { }
                }
            _claudeExe = "";
            return null;
        }

        /// <summary>One turn of thinking. Returns her answer in Ollama's shape: { content, tool_calls: [ { function: { name,
        /// arguments } } ] }. Throws with a short reason if the mind couldn't be reached.</summary>
        async Task<JObject> AskMind(JArray messages, JArray tools, double temperature)
        {
            if (_mind == "api") return await AskApi(messages, tools, _model, _effort);
            if (_mind == "claude") return await AskClaude(messages, tools, _model, "her-mind-" + new string(Name.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant() + ".txt");
            messages = await PicturesForOllama(messages);
            return await AskOllama(_url, _model, messages, tools, temperature);
        }

        /// <summary>One turn of thinking for someone who is not the companion (the shopkeeper): the same two minds, the same
        /// answer shape, no pictures. promptFile: the name their instructions are kept under while Claude Code reads them.
        /// think: false asks Claude Code to answer straight away without thinking first (small, plain decisions: about half
        /// the tokens and a third of the time). Claude's answer carries "usage" (its token counts) when it says them.</summary>
        public static async Task<JObject> AskAs(string mind, string model, string url, JArray messages, JArray tools, double temperature, string promptFile, bool think = true, string effort = null)
        {
            if (mind == "api") return await AskApi(messages, tools, model, think ? effort ?? AiSpawner.Current.effort : "low");
            if (mind == "claude")
            {
                if (ClaudeExe() != null) return await AskClaude(messages, tools, model, promptFile, think);
                Debug.LogWarning("[AI] Claude Code was chosen, but there is no 'claude' command on this computer: thinking with Ollama instead");
            }
            return await AskOllama((url ?? "").TrimEnd('/'), model, messages, tools, temperature);
        }

        static async Task<JObject> AskOllama(string url, string model, JArray messages, JArray tools, double temperature)
        {
            var body = new JObject
            {
                ["model"] = model, ["stream"] = false, ["think"] = false, ["keep_alive"] = "30m",
                ["messages"] = messages,
                ["options"] = new JObject { ["temperature"] = temperature, ["num_ctx"] = 8192 },
            };
            if (tools != null) body["tools"] = tools;
            var resp = await Http.PostAsync(url + "/api/chat", new StringContent(body.ToString(Formatting.None), Encoding.UTF8, "application/json"));
            var text = await resp.Content.ReadAsStringAsync();
            if (!resp.IsSuccessStatusCode) throw new MindException($"Ollama said {(int)resp.StatusCode}: {Short(text, 300)}", true);
            return JObject.Parse(text)["message"] as JObject ?? throw new MindException("Ollama sent back nothing", true);
        }

        class MindException : Exception
        {
            public readonly bool worthRetrying;
            public MindException(string m, bool retry) : base(m) { worthRetrying = retry; }
        }

        static async Task<JObject> AskClaude(JArray messages, JArray tools, string model, string promptFile, bool think = true)
        {
            var exe = ClaudeExe();
            if (exe == null) throw new MindException("Claude Code isn't installed on this computer (no 'claude' command found)", false);
            string work = Path.Combine(AiSpawner.Folder, "claude");
            Directory.CreateDirectory(work);

            // the system prompt, and (with tools) what she can do and how to answer
            string system = messages.Count > 0 && (string)messages[0]["role"] == "system" ? (string)messages[0]["content"] : "";
            var sys = new StringBuilder(system);
            if (tools != null)
            {
                sys.Append("\n\nYOUR ACTIONS (the only way you can act or speak)\n");
                foreach (var t in tools)
                {
                    var f = t["function"];
                    var props = f?["parameters"]?["properties"] as JObject;
                    var args = props != null ? string.Join(", ", props.Properties().Select(p => $"{p.Name}: {(string)p.Value["description"]}")) : "";
                    sys.Append($"- {(string)f?["name"]}({args}): {(string)f?["description"]}\n");
                }
                sys.Append("\nAnswer only with the JSON object asked for: \"calls\" is the list of actions to take now, in order, each with its name and arguments. " +
                           "To speak, use the say action. An empty list means you do nothing for now. After actions that take time (walking, picking up, sitting...) " +
                           "you will be told how they went and can then act again.");
            }
            string sysPath = Path.Combine(work, promptFile);
            File.WriteAllText(sysPath, sys.ToString());

            // the conversation so far, as a plain account
            var said = new StringBuilder();
            var pictures = new List<string>();      // base64, in the order they come in the account
            for (int i = 1; i < messages.Count; i++)
            {
                var m = messages[i];
                string role = (string)m["role"], content = (string)m["content"] ?? "";
                if (role == "user")
                {
                    said.Append(content).Append('\n');
                    if (m["images"] is JArray imgs && imgs.Count > 0)
                    {
                        said.Append($"(picture{(imgs.Count > 1 ? "s" : "")} {string.Join(", ", imgs.Select((_, k) => "#" + (pictures.Count + k + 1)))} of those attached, below)\n");
                        pictures.AddRange(imgs.Select(x => x.ToString()));
                    }
                    said.Append('\n');
                }
                else if (role == "assistant")
                {
                    if (content.Trim().Length > 0) said.Append("(You: ").Append(content.Trim()).Append(")\n");
                    if (m["tool_calls"] is JArray calls)
                        foreach (var c in calls) said.Append($"> You did {(string)c["function"]?["name"]} {c["function"]?["arguments"]?.ToString(Formatting.None)}\n");
                }
                else if (role == "tool") said.Append($"  -> {(string)m["tool_name"]}: {content}\n");
            }
            said.Append(tools != null ? "\nWhat do you do now?" : "");

            var argv = new List<string>
            {
                "-p", "--output-format", pictures.Count > 0 ? "stream-json" : "json", "--no-session-persistence",
                "--tools", "", "--strict-mcp-config", "--setting-sources", "", "--disable-slash-commands",
                "--system-prompt-file", sysPath,
                "--model", string.IsNullOrWhiteSpace(model) || model.Contains(':') ? "sonnet" : model,
            };
            if (tools != null)
            {
                var names = new JArray(tools.Select(t => (string)t["function"]?["name"]));
                var schema = new JObject
                {
                    ["type"] = "object",
                    ["properties"] = new JObject
                    {
                        ["calls"] = new JObject
                        {
                            ["type"] = "array",
                            ["items"] = new JObject
                            {
                                ["type"] = "object",
                                ["properties"] = new JObject { ["name"] = new JObject { ["type"] = "string", ["enum"] = names }, ["arguments"] = new JObject { ["type"] = "object" } },
                                ["required"] = new JArray("name", "arguments"),
                            },
                        },
                    },
                    ["required"] = new JArray("calls"),
                };
                argv.Add("--json-schema");
                argv.Add(schema.ToString(Formatting.None));
            }

            string input = said.ToString();
            if (pictures.Count > 0)
            {
                // with pictures: the account and the pictures as one message (Claude Code's streamed input)
                argv.InsertRange(1, new[] { "--input-format", "stream-json", "--verbose" });
                var content = new JArray { new JObject { ["type"] = "text", ["text"] = input } };
                for (int k = 0; k < pictures.Count; k++)
                {
                    var bytes = Convert.FromBase64String(pictures[k]);
                    content.Add(new JObject { ["type"] = "text", ["text"] = "Picture #" + (k + 1) + ":" });
                    content.Add(new JObject { ["type"] = "image", ["source"] = new JObject { ["type"] = "base64", ["media_type"] = MimeOf(bytes), ["data"] = pictures[k] } });
                }
                input = new JObject { ["type"] = "user", ["message"] = new JObject { ["role"] = "user", ["content"] = content }, ["parent_tool_use_id"] = null }.ToString(Formatting.None) + "\n";
                Debug.Log($"[AI] thinking with {pictures.Count} picture(s)");
            }
            string output = await Task.Run(() => RunClaude(exe, work, argv, input, think));
            if (pictures.Count > 0)
            {
                // a line for each thing that happened; the last, the result, has the same shape as the plain answer
                var last = output.Split('\n').Select(l => l.Trim()).LastOrDefault(l => l.StartsWith("{") && l.Contains("\"type\":\"result\""));
                if (last != null) output = last;
            }
            JObject j;
            try { j = JObject.Parse(output); }
            catch (Exception) { throw new MindException("Claude Code answered with something that isn't JSON: " + Short(output, 200), true); }
            if ((bool?)j["is_error"] == true) throw new MindException("Claude Code: " + Short((string)j["result"] ?? (string)j["subtype"] ?? "an error", 300), true);
            var answer = new JObject { ["role"] = "assistant", ["content"] = "" };
            if (j["usage"] is JObject usage) answer["usage"] = usage;
            if (tools == null) { answer["content"] = (string)j["result"] ?? ""; return answer; }
            var structured = j["structured_output"] as JObject;
            if (structured == null)
                try { structured = JObject.Parse((string)j["result"] ?? ""); } catch (Exception) { }
            var list = new JArray();
            if (structured?["calls"] is JArray got)
                foreach (var c in got)
                    list.Add(new JObject { ["function"] = new JObject { ["name"] = (string)c["name"], ["arguments"] = c["arguments"] as JObject ?? new JObject() } });
            if (list.Count > 0) answer["tool_calls"] = list;
            return answer;
        }

        /// <summary>Runs the claude command once and returns what it printed (on a worker thread).</summary>
        static string RunClaude(string exe, string work, List<string> argv, string input, bool think = true)
        {
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = string.Join(" ", argv.Select(Quote)),
                WorkingDirectory = work,
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
            };
            if (!think) psi.EnvironmentVariables["MAX_THINKING_TOKENS"] = "0";      // answer straight away
            using (var p = Process.Start(psi))
            {
                var outTask = p.StandardOutput.ReadToEndAsync();
                var errTask = p.StandardError.ReadToEndAsync();
                var bytes = Encoding.UTF8.GetBytes(input);
                p.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
                p.StandardInput.Close();
                if (!p.WaitForExit(150000))
                {
                    try { p.Kill(); } catch (Exception) { }
                    throw new MindException("Claude Code took too long to answer", false);
                }
                string output = outTask.Result;
                if (string.IsNullOrWhiteSpace(output)) throw new MindException("Claude Code said nothing (" + Short(errTask.Result.Trim(), 300) + ")", true);
                return output;
            }
        }

        /// <summary>One argument for a Windows command line (quotes and the backslashes before them escaped).</summary>
        static string Quote(string a)
        {
            if (a.Length > 0 && a.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return a;
            var sb = new StringBuilder("\"");
            int slashes = 0;
            foreach (char c in a)
            {
                if (c == '\\') { slashes++; continue; }
                if (c == '"') { sb.Append('\\', slashes * 2 + 1); slashes = 0; sb.Append('"'); continue; }
                sb.Append('\\', slashes); slashes = 0;
                sb.Append(c);
            }
            sb.Append('\\', slashes * 2);
            return sb.Append('"').ToString();
        }
    }
}
