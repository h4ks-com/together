using System;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Together.AI
{
    /// <summary>-tg-apitest (address of a stand-in server on this computer): the Anthropic API mind, without Anthropic.
    /// A made-up key, never the host's. Checks the request as it is built (results paired with what asked for them,
    /// pictures, a history that begins or ends the wrong way round), then asks the stand-in (test_api.sh starts it; it
    /// checks every request it gets the way Anthropic would and says what was wrong) for an answer with actions, an
    /// answer in words, a declined turn, a bad key and a busy server.</summary>
    public class ApiTest : MonoBehaviour
    {
        static string Url() { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-tg-apitest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        public static bool Asked() => Url() != null;

        int _bad;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[ApiTest] {(ok ? "ok" : "WRONG")}: {s}"); }

        static JObject M(string role, string content) => new JObject { ["role"] = role, ["content"] = content };
        static JObject Call(string name, JObject args) => new JObject { ["function"] = new JObject { ["name"] = name, ["arguments"] = args } };
        static JObject Tool(string name, string what) => new JObject { ["type"] = "function", ["function"] = new JObject { ["name"] = name, ["description"] = what,
            ["parameters"] = new JObject { ["type"] = "object", ["properties"] = new JObject { ["text"] = new JObject { ["type"] = "string", ["description"] = "what" } } } } };

        async void Start()
        {
            try { await Run(); }
            catch (Exception e) { Say(false, "the test itself fell over: " + e); }
            Debug.Log($"[ApiTest] done: {_bad} wrong");
            Application.Quit(_bad == 0 ? 0 : 1);
        }

        async Task Run()
        {
            AiAgent.ApiTestKey = "sk-ant-test-0000"; AiAgent.ApiTestBase = Url();
            var tools = new JArray { Tool("say", "Say something"), Tool("walk_to", "Walk somewhere") };
            // a tiny picture (a 1x1 PNG)
            const string png = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGNgYGBgAAAABQABh6FO1AAAAABJRU5ErkJggg==";

            // --- the request as built
            var talk = new JArray
            {
                M("system", "You are Mika."),
                M("user", "Mila came in."),
                new JObject { ["role"] = "assistant", ["content"] = "", ["tool_calls"] = new JArray { Call("say", new JObject { ["text"] = "Hi!" }), Call("walk_to", new JObject { ["text"] = "sofa" }), Call("say", new JObject { ["text"] = "Sit?" }) } },
                new JObject { ["role"] = "tool", ["tool_name"] = "walk_to", ["content"] = "you are at the sofa" },
                new JObject { ["role"] = "tool", ["tool_name"] = "say", ["content"] = "said" },
                new JObject { ["role"] = "user", ["content"] = "She shows you a picture.", ["images"] = new JArray { png } },
                new JObject { ["role"] = "tool", ["tool_name"] = "say", ["content"] = "late" },
                new JObject { ["role"] = "assistant", ["content"] = "   " },
                new JObject { ["role"] = "assistant", ["content"] = "Nice.", ["tool_calls"] = new JArray { Call("say", new JObject { ["text"] = "Nice picture" }) } },
            };
            var body = AiAgent.ApiBody(talk, tools, "claude-fable-5-2", "low");
            var ms = (JArray)body["messages"];
            Say((string)body["system"] == "You are Mika." && (string)body["model"] == "claude-fable-5-2", "the system words and the model are where they belong");
            Say((string)body["output_config"]?["effort"] == "low" && (string)body["fallbacks"] == "default" && body["temperature"] == null && body["thinking"] == null, "effort low, a declined turn handed on, no temperature, thinking left alone");
            Say(ms.Count == 5 && string.Join(" ", ms.Select(m => (string)m["role"])) == "user assistant user assistant user", "five messages, turn about: " + string.Join(" ", ms.Select(m => (string)m["role"])));
            var uses = ms[1]["content"].Where(b => (string)b["type"] == "tool_use").Select(b => (string)b["id"]).ToList();
            var res = ms[2]["content"].Where(b => (string)b["type"] == "tool_result").Select(b => (string)b["tool_use_id"]).ToList();
            Say(uses.Count == 3 && uses.Distinct().Count() == 3 && res.Count == 3 && !uses.Except(res).Any(), "three actions, each with its result in the next message (one of them 'no word came back')");
            var third = (JArray)ms[2]["content"];
            int firstOther = third.Select((b, k) => (string)b["type"] != "tool_result" ? k : 99).Min();
            Say(firstOther == 3 && third.Any(b => (string)b["type"] == "image" && (string)b["source"]?["media_type"] == "image/png") && third.Any(b => (string)b["type"] == "text" && ((string)b["text"]).Contains("late")), "results first, then the picture, her words and the result that came too late as plain words");
            Say((string)ms[4]["role"] == "user" && ms[4]["content"].Count() == 1 && (string)ms[4]["content"][0]["type"] == "tool_result", "the last action is answered, and the talk ends on the game's side with that");
            var asks = (JArray)AiAgent.ApiBody(new JArray { M("user", "hi"), M("assistant", "Hello.") }, tools, "claude-fable-5-2", "low")["messages"];
            Say((string)asks.Last["role"] == "user" && ((string)asks.Last["content"][0]["text"]).Contains("What do you do now"), "a talk that ends on her own words is asked what she does now");
            var odd = AiAgent.ApiBody(new JArray { M("assistant", "Hello?") }, null, "qwen3.5:4b", "silly");
            Say((string)odd["model"] == AiAgent.ApiDefaultModel && (string)odd["messages"][0]["role"] == "user" && (string)odd["messages"].Last["role"] == "user" && odd["tools"] == null, "a talk that begins with her own words still begins and ends on the game's side; a model that isn't Claude's becomes the usual one");
            Say(AiAgent.ApiBody(new JArray { M("user", "x") }, null, "claude-haiku-4-5", "low")["output_config"] == null && AiAgent.ApiBody(new JArray { M("user", "x") }, null, "claude-haiku-5-5", "low")["fallbacks"] == null, "the old small model gets no effort setting, the new small one no hand-on");

            // --- against the stand-in
            var a = await AiAgent.AskAs("api", "claude-fable-5-2", null, talk, tools, 0.8, "x.txt");
            var calls = a["tool_calls"] as JArray;
            Say(calls != null && calls.Count == 2 && (string)calls[0]["function"]["name"] == "say" && (string)calls[0]["function"]["arguments"]["text"] == "Hello from the stand-in" && (string)calls[1]["function"]["name"] == "walk_to", "an answer with two actions comes back as two actions, in order: " + a.ToString(Newtonsoft.Json.Formatting.None));
            Say((int?)a["usage"]?["output_tokens"] == 7, "what it cost is passed on");
            var w = await AiAgent.AskAs("api", "claude-fable-5-2", null, new JArray { M("system", "s"), M("user", "WORDS please") }, null, 0.2, "x.txt", think: false);
            Say((string)w["content"] == "Just words." && w["tool_calls"] == null, "an answer in words comes back as words");
            await Fails(new JArray { M("user", "REFUSE this") }, "declined", "a declined turn is told as declined");
            await Fails(new JArray { M("user", "BUSY now") }, "529", "a busy server is told with its number");
            AiAgent.ApiTestKey = "sk-ant-wrong";
            await Fails(new JArray { M("user", "hi") }, "doesn't accept this API key", "a wrong key is told plainly");
            AiAgent.ApiTestKey = "sk-ant-test-0000";
            await Fails(new JArray { M("user", "BADREQ") }, "couldn't take the request", "a request the server found wrong is told with what it said");
        }

        async Task Fails(JArray talk, string has, string what)
        {
            string got = "(no error)";
            try { await AiAgent.AskAs("api", "claude-fable-5-2", null, talk, null, 0.2, "x.txt"); }
            catch (Exception e) { got = e.Message; }
            Say(got.Contains(has) && !got.Contains("sk-ant"), what + ": " + got);
        }
    }
}
