using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Phone;
using UnityEngine;

namespace Together.AI
{
    /// <summary>
    /// What she sees. Her game draws nothing, so pictures come to her: photos people send her, the other side of a video
    /// call, photos on the sites, and what's in front of her eyes when she looks round, examines or looks at something
    /// (drawn for her by a game that can draw, the host's). They go to her mind with what's happening: Claude sees them;
    /// an Ollama model that can see sees them; one that can't is told what's in them by her "eyes" model, if she has one.
    /// </summary>
    public partial class AiAgent
    {
        readonly List<(string label, byte[] jpg)> _pics = new List<(string, byte[])>();
        bool? _canSee;
        string _eyes = "";
        float _lastEyesAt = -99f;

        /// <summary>A picture for her to see the next time she thinks (with a few words on what it is).</summary>
        public void SeePicture(string label, byte[] jpg)
        {
            if (jpg == null || jpg.Length < 100 || jpg.Length > 4_500_000) return;
            _pics.Add((label, jpg));
            if (_pics.Count > 4) _pics.RemoveAt(0);
            Debug.Log($"[AI] sees: {label} ({jpg.Length / 1024} KB)");
        }

        static string MimeOf(byte[] b) => b.Length > 3 && b[0] == 0x89 && b[1] == 0x50 ? "image/png" : "image/jpeg";

        /// <summary>Adds the waiting pictures to a message for her mind (as Ollama has them: "images", base64).</summary>
        JObject WithPictures(JObject msg)
        {
            if (_pics.Count == 0) return msg;
            var sb = new StringBuilder((string)msg["content"] ?? "");
            sb.Append("\n(With this, ").Append(_pics.Count == 1 ? "a picture you can see: " : "pictures you can see, in order: ");
            sb.Append(string.Join("; ", _pics.Select((p, i) => (_pics.Count > 1 ? (i + 1) + ". " : "") + p.label))).Append(". Look at what's really in them: don't guess.)");
            msg["content"] = sb.ToString();
            msg["images"] = new JArray(_pics.Select(p => Convert.ToBase64String(p.jpg)));
            _pics.Clear();
            return msg;
        }

        /// <summary>After a turn: the pictures go (resending them every turn would cost dear); she remembers seeing them.</summary>
        void ForgetPictures()
        {
            foreach (var m in _history.OfType<JObject>())
                if (m["images"] != null) { m.Remove("images"); m["content"] = (string)m["content"] + " (You saw them then; they're gone now.)"; }
        }

        /// <summary>The other side of a video call, as it is right now, each time she thinks on one.</summary>
        void SeeTheCall()
        {
            var hub = PhoneHub.Instance;
            if (hub == null || hub.Call.state != "talking" || !hub.Call.theirVideo) return;
            var f = hub.RemoteFrame;
            if (f != null) SeePicture($"{hub.Call.with} on your video call, right now ({(hub.Call.theirRear ? "showing you what's in front of them" : "their face")})", f);
        }

        /// <summary>A photo has come to her phone: she sees it.</summary>
        void SeeMessage(PhoneData.Thread t, PhoneData.Message m)
        {
            var hub = PhoneHub.Instance;
            if (hub == null || m == null || m.kind != "photo" || m.from == hub.Me || string.IsNullOrEmpty(m.media)) return;
            try
            {
                var path = hub.Data.MediaPath(m.media);
                if (path != null && File.Exists(path)) SeePicture($"the photo {m.from} sent you{(m.text.Length > 0 ? " (\"" + m.text + "\")" : "")}", File.ReadAllBytes(path));
            }
            catch (Exception e) { Debug.LogWarning("[AI] couldn't open a photo: " + e.Message); }
        }

        /// <summary>What's in front of her eyes, drawn by a game that can draw. Once in a while (pictures cost), and only
        /// when someone's there to draw it.</summary>
        async Task SeeThroughMyEyes(string label, Vector3? at)
        {
            var hub = PhoneHub.Instance;
            if (hub == null || Time.time - _lastEyesAt < 8f) return;
            _lastEyesAt = Time.time;
            await Wait(0.5f);      // (her head turned first)
            var jpg = await hub.LookThroughMyEyes(at);
            if (jpg != null) SeePicture(label, jpg);
            else Debug.Log("[AI] nobody could draw what she sees just now");
        }

        /// <summary>For a tool's answer: a picture of it is on its way to her.</summary>
        string PictureComing() => _pics.Count > 0 ? " (You also see it: the picture comes next.)" : "";

        // ------------------------------------------------------------------ for an Ollama mind

        /// <summary>Messages as her Ollama model should get them: with the pictures if it can see; otherwise each picture
        /// described in words by her eyes model, or a note that she can't see it.</summary>
        async Task<JArray> PicturesForOllama(JArray messages)
        {
            if (!messages.Any(m => m["images"] != null)) return messages;
            if (!_canSee.HasValue) _canSee = (await OllamaModels.Describe(_url, _model)).Sees;
            if (_canSee == true) return messages;
            var copy = (JArray)messages.DeepClone();
            foreach (var m in copy.OfType<JObject>())
            {
                if (!(m["images"] is JArray imgs)) continue;
                m.Remove("images");
                var sb = new StringBuilder((string)m["content"] ?? "");
                if (string.IsNullOrWhiteSpace(_eyes)) { sb.Append("\n[Your mind can't see pictures, so you don't know what's in them: say so, or ask.]"); m["content"] = sb.ToString(); continue; }
                int n = 1;
                foreach (var img in imgs)
                {
                    string said = await Describe(img.ToString());
                    sb.Append($"\n[Picture {n++}, as your eyes see it: {said}]");
                }
                m["content"] = sb.ToString();
            }
            return copy;
        }

        static readonly HttpClient EyesHttp = new HttpClient { Timeout = TimeSpan.FromSeconds(90) };

        /// <summary>Her eyes model says what's in a picture.</summary>
        async Task<string> Describe(string base64)
        {
            try
            {
                var body = new JObject
                {
                    ["model"] = _eyes, ["stream"] = false, ["keep_alive"] = "30m",
                    ["messages"] = new JArray(new JObject
                    {
                        ["role"] = "user",
                        ["content"] = "Describe this picture for someone who can't see it, in two to four plain sentences: who and what is in it, where, colours, anything written, what's happening. Only what you can really see.",
                        ["images"] = new JArray(base64),
                    }),
                };
                var resp = await EyesHttp.PostAsync(_url + "/api/chat", new StringContent(body.ToString(Formatting.None), Encoding.UTF8, "application/json"));
                var text = await resp.Content.ReadAsStringAsync();
                if (!resp.IsSuccessStatusCode) return "(your eyes couldn't make it out)";
                return Clean((string)JObject.Parse(text)["message"]?["content"] ?? "(nothing)");
            }
            catch (Exception e) { Debug.LogWarning("[AI] her eyes failed: " + e.Message); return "(your eyes couldn't make it out)"; }
        }
    }
}
