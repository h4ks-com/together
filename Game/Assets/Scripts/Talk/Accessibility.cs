using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using Debug = UnityEngine.Debug;

namespace Together.Talk
{
    /// <summary>
    /// This player's own accessibility, run on this computer only:
    ///  - Captions: other players' incoming voices are transcribed here (local Whisper) and shown as floating text.
    ///  - Voice my typing: what this player types is spoken here (Chatterbox, or another speech service) and sent out as
    ///    their voice, alongside the text.
    /// Nothing is transcribed or voiced on anyone else's behalf.
    /// </summary>
    public class Accessibility : MonoBehaviour
    {
        public static Accessibility Instance { get; private set; }

        public enum TtsKind { Chatterbox, OpenAI, Custom, Drama3 }      // (saved by number: new kinds go on the end)

        /// <summary>The voice services in the order the settings step through them.</summary>
        public static readonly TtsKind[] TtsOrder = { TtsKind.Chatterbox, TtsKind.Drama3, TtsKind.OpenAI, TtsKind.Custom };

        /// <summary>A service's name as the player sees it.</summary>
        public static string TtsName(TtsKind k) => k == TtsKind.Drama3 ? "Drama 3" : k == TtsKind.Custom ? "Other" : k.ToString();

        /// <summary>Is this a service that copies a voice from a recording on this computer?</summary>
        public bool TtsCopiesVoice => ttsKind == TtsKind.Chatterbox || ttsKind == TtsKind.Drama3;

        // settings (saved per player)
        public bool captions;
        public bool voiceMyTyping;
        public string whisperUrl = "http://127.0.0.1:47920";
        public string captionLanguage = "auto";
        public TtsKind ttsKind = TtsKind.Chatterbox;
        public string ttsUrl = "http://127.0.0.1:8004/v1/audio/speech";
        public string ttsKey = "";
        public string ttsModel = "chatterbox";
        public string ttsVoice = "";
        /// <summary>A line of several sentences is voiced a sentence at a time: the first is heard while the next is
        /// being made, so a long line starts as soon as a short one. Off: the whole line is made first.</summary>
        public bool ttsParts = true;
        /// <summary>How much the spoken voice is warmed up after it is made (0 as it comes, 3 warmest): more low end,
        /// less treble. For voices copied from thin-sounding recordings (a phone's or a camera's microphone).</summary>
        [NonSerialized] public int ttsWarmth;

        public string Status { get; private set; } = "";

        Process _whisper;
        public static string BundledFolder => Path.Combine(Together.Platform.GameFolder, "Accessibility");

        void Awake()
        {
            Instance = this;
            captions = PlayerPrefs.GetInt("tg.a11y.captions", 0) == 1;
            voiceMyTyping = PlayerPrefs.GetInt("tg.a11y.voicetyping", 0) == 1;
            whisperUrl = PlayerPrefs.GetString("tg.a11y.whisper", whisperUrl);
            captionLanguage = PlayerPrefs.GetString("tg.a11y.lang", captionLanguage);
            ttsKind = (TtsKind)PlayerPrefs.GetInt("tg.a11y.ttskind", 0);
            ttsUrl = PlayerPrefs.GetString("tg.a11y.ttsurl", ttsUrl);
            ttsKey = PlayerPrefs.GetString("tg.a11y.ttskey", "");
            ttsModel = PlayerPrefs.GetString("tg.a11y.ttsmodel", ttsModel);
            ttsVoice = PlayerPrefs.GetString("tg.a11y.ttsvoice", "");
            ttsParts = PlayerPrefs.GetInt("tg.a11y.ttsparts", 1) == 1;
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-tg-captions") >= 0) captions = true;
            if (Array.IndexOf(args, "-tg-voicetyping") >= 0) voiceMyTyping = true;
            int u = Array.IndexOf(args, "-tg-ttsurl");
            if (u >= 0 && u + 1 < args.Length) { ttsKind = TtsKind.Custom; ttsUrl = args[u + 1]; }
            int tv = Array.IndexOf(args, "-tg-ttsvoice");      // this run's own voice (the AI companion's), not saved
            if (tv >= 0 && tv + 1 < args.Length) ttsVoice = args[tv + 1];
            int tw = Array.IndexOf(args, "-tg-ttswarmth");      // this run's voice made warmer (0 to 3), not saved
            if (tw >= 0 && tw + 1 < args.Length) int.TryParse(args[tw + 1], out ttsWarmth);
            int w = Array.IndexOf(args, "-tg-whisperport");
            if (w >= 0 && w + 1 < args.Length) whisperUrl = "http://127.0.0.1:" + args[w + 1];
            int tk = Array.IndexOf(args, "-tg-ttskind");      // this run's voice service (chatterbox, drama3, openai), not saved
            if (tk >= 0 && tk + 1 < args.Length && Enum.TryParse(args[tk + 1], true, out TtsKind kind)) { ChooseTts(kind); if (u >= 0 && u + 1 < args.Length) ttsUrl = args[u + 1]; }      // (that kind of service, at the address given)
            // test: -tg-ttstest asks the voice service for a few lines (nothing is played) and says what came back
            if (Array.IndexOf(args, "-tg-ttstest") >= 0) StartCoroutine(TtsTest());
        }

        IEnumerator TtsTest()
        {
            yield return new WaitForSeconds(3f);
            string[] lines = { "Hi! Are you coming down for dinner?", "[sighs] Fine. If we miss the bus, it's on you. [laughs] Well, maybe that's fair." };
            int bad = 0;
            foreach (var line in lines)
            {
                float[] got = null; bool back = false;
                float t0 = Time.realtimeSinceStartup;
                Speak(line, s => { got = s; back = true; });
                while (!back) yield return null;
                float took = Time.realtimeSinceStartup - t0, secs = got != null ? got.Length / 16000f : 0;
                bool ok = got != null && secs > 0.8f && string.IsNullOrEmpty(Status);
                if (!ok) bad++;
                Debug.Log($"[TtsTest] {(ok ? "ok" : "WRONG")}: {TtsName(ttsKind)} at {ttsUrl}, voice \"{ttsVoice}\": {secs:0.0} s of speech in {took:0.0} s for \"{line}\"{(string.IsNullOrEmpty(Status) ? "" : " (" + Status + ")")}");
            }
            Debug.Log($"[TtsTest] {(bad == 0 ? "ALL PASS" : bad + " WRONG")}");
        }

        public void Save()
        {
            PlayerPrefs.SetInt("tg.a11y.captions", captions ? 1 : 0);
            PlayerPrefs.SetInt("tg.a11y.voicetyping", voiceMyTyping ? 1 : 0);
            PlayerPrefs.SetString("tg.a11y.whisper", whisperUrl);
            PlayerPrefs.SetString("tg.a11y.lang", captionLanguage);
            PlayerPrefs.SetInt("tg.a11y.ttskind", (int)ttsKind);
            PlayerPrefs.SetString("tg.a11y.ttsurl", ttsUrl);
            PlayerPrefs.SetString("tg.a11y.ttskey", ttsKey);
            PlayerPrefs.SetString("tg.a11y.ttsmodel", ttsModel);
            PlayerPrefs.SetString("tg.a11y.ttsvoice", ttsVoice);
            PlayerPrefs.SetInt("tg.a11y.ttsparts", ttsParts ? 1 : 0);
            PlayerPrefs.Save();
        }

        public void ChooseTts(TtsKind kind)
        {
            ttsKind = kind;
            if (kind == TtsKind.Chatterbox) { ttsUrl = "http://127.0.0.1:8004/v1/audio/speech"; ttsModel = "chatterbox"; }
            if (kind == TtsKind.Drama3) { ttsUrl = "http://127.0.0.1:8005/v1/audio/speech"; ttsModel = "drama-3"; }
            if (kind == TtsKind.OpenAI) { ttsUrl = "https://api.openai.com/v1/audio/speech"; ttsModel = "gpt-4o-mini-tts"; if (string.IsNullOrEmpty(ttsVoice)) ttsVoice = "alloy"; }
        }

        void OnApplicationQuit() => StopWhisper();
        void OnDestroy() => StopWhisper();

        // ------------------------------------------------------------------ captions (speech to text)

        /// <summary>Starts the Whisper that ships with the game, if the address is local and it isn't running yet.</summary>
        void EnsureWhisper()
        {
            if (_whisper != null && !_whisper.HasExited) return;
            if (!whisperUrl.Contains("127.0.0.1") && !whisperUrl.Contains("localhost")) return;
            string exe = Together.Platform.FindTool(Path.Combine("Accessibility", "whisper"), "whisper-server");      // on a Mac: Homebrew 'whisper-cpp' works too
            string model = Path.Combine(BundledFolder, "whisper", "ggml-base.bin");
            if (exe == null || !File.Exists(model)) { Status = Together.Platform.IsMac ? "Captions: install Whisper (brew install whisper-cpp) or put whisper-server in Accessibility/whisper/mac." : "Captions: Whisper isn't in the Accessibility folder."; return; }
            var port = new Uri(whisperUrl).Port;
            try
            {
                _whisper = Process.Start(new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = $"-m \"{model}\" --host 127.0.0.1 --port {port} -t {Mathf.Clamp(SystemInfo.processorCount / 2, 2, 8)}",
                    WorkingDirectory = Path.GetDirectoryName(exe),
                    CreateNoWindow = true,
                    UseShellExecute = false,
                });
                Status = "Captions: speech recognition starting…";
            }
            catch (Exception e)
            {
                Status = "Captions: couldn't start Whisper: " + e.Message;
            }
        }

        void StopWhisper()
        {
            try { if (_whisper != null && !_whisper.HasExited) _whisper.Kill(); } catch (Exception) { }
            _whisper = null;
        }

        /// <summary>Transcribes one stretch of someone's speech (16 kHz mono). Calls back with the text (maybe empty).</summary>
        public void Transcribe(float[] samples, Action<string> done, bool evenWithoutCaptions = false)
        {
            if (!captions && !evenWithoutCaptions) return;
            EnsureWhisper();
            StartCoroutine(TranscribeRoutine(Wav.Encode(samples, 16000), done, 0));
        }

        IEnumerator TranscribeRoutine(byte[] wav, Action<string> done, int attempt)
        {
            var form = new List<IMultipartFormSection>
            {
                new MultipartFormFileSection("file", wav, "speech.wav", "audio/wav"),
                new MultipartFormDataSection("response_format", "json"),
                new MultipartFormDataSection("temperature", "0.0"),
                new MultipartFormDataSection("language", string.IsNullOrWhiteSpace(captionLanguage) ? "auto" : captionLanguage),
            };
            using (var req = UnityWebRequest.Post(whisperUrl.TrimEnd('/') + "/inference", form))
            {
                req.timeout = 30;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    if (attempt < 6)      // Whisper may still be loading its model
                    {
                        yield return new WaitForSecondsRealtime(1.5f);
                        yield return TranscribeRoutine(wav, done, attempt + 1);
                    }
                    else Status = "Captions: speech recognition isn't answering (" + req.error + ").";
                    yield break;
                }
                Status = "";
                string text = JsonText(req.downloadHandler.text, "text");
                done?.Invoke(Clean(text));
            }
        }

        /// <summary>Whisper writes these for silence and noise; they are not speech.</summary>
        static readonly string[] NotSpeech = { "[BLANK_AUDIO]", "(silence)", "[ Silence ]", "[MUSIC]", "(music)", "[Music]", "[NOISE]" };

        static string Clean(string text)
        {
            text = (text ?? "").Trim();
            foreach (var n in NotSpeech) text = text.Replace(n, "");
            return text.Trim();
        }

        // ------------------------------------------------------------------ voicing my typing (text to speech)

        /// <summary>What the voice is given of a typed line: Drama 3 acts the faces out, any other says the words alone. Empty: nothing to say.</summary>
        public string Aloud(string text)
        {
            if (ttsKind == TtsKind.Drama3) return EmojiActing.Line(text);
            text = Emoji.Without(text);
            foreach (char c in text) if (char.IsLetterOrDigit(c)) return text;
            return "";
        }

        /// <summary>Speaks this player's typed line. Calls back with 16 kHz mono samples, or null if it failed.</summary>
        /// <summary>turn: whose voice is made first when several are waiting (0 a person's, 1 an answer to a person, 2 the rest).</summary>
        public void Speak(string text, Action<float[]> done, int turn = 0, string id = null)
        {
            StartCoroutine(SpeakRoutine(text, done, null, turn, id));
        }

        /// <summary>A line asked for with this id isn't wanted after all: if its turn hasn't come yet, the server skips it.</summary>
        public void ForgetLine(string id)
        {
            if (id == null) return;
            // of a line made in sentences: the sentence being made now is the one to skip, and no more are asked for
            if (_partNow.TryGetValue(id, out var part)) { _forgotten.Add(id); id = part; }
            if (ttsKind == TtsKind.Chatterbox) StartCoroutine(ForgetRoutine(id));
        }

        // ------------------------------------------------------------------ a line, a sentence at a time

        static readonly HashSet<string> Shortenings = new HashSet<string> { "mr", "mrs", "ms", "dr", "st", "vs", "etc", "e.g", "i.e", "no", "approx", "prof", "sr", "jr" };

        /// <summary>A line cut where its sentences end ("Hey there, I'm alright. What have you been up to?" is two).
        /// Not cut: after "Mr." and the like, inside "1.49", where the words trail on ("Well... maybe"), and a single
        /// word alone ("Oh."), which goes with what follows it. Nothing is lost or changed: joined by spaces, the
        /// pieces are the line.</summary>
        public static List<string> Sentences(string text)
        {
            var parts = new List<string>();
            text = (text ?? "").Trim();
            int from = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                bool newLine = c == '\n';
                if (!newLine && c != '.' && c != '!' && c != '?' && c != '\u2026') continue;
                int end = i;
                if (!newLine)
                {
                    while (end + 1 < text.Length && ".!?\u2026\"')]\u201d\u2019".IndexOf(text[end + 1]) >= 0) end++;
                    if (end + 1 >= text.Length) break;                          // the line's own end
                    if (!char.IsWhiteSpace(text[end + 1])) { i = end; continue; }      // 1.49, file.txt, e.g.
                    int next = end + 1;
                    while (next < text.Length && char.IsWhiteSpace(text[next])) next++;
                    if (next >= text.Length) break;
                    bool trailing = end > i || c == '\u2026';
                    if (trailing && char.IsLower(text[next]) && text.IndexOf('?', i, end - i + 1) < 0 && text.IndexOf('!', i, end - i + 1) < 0) { i = end; continue; }      // "Well... maybe"
                    if (c == '.' && end == i)
                    {
                        int w = i;
                        while (w > from && !char.IsWhiteSpace(text[w - 1])) w--;
                        string word = text.Substring(w, i - w).ToLowerInvariant();
                        if (Shortenings.Contains(word) || (word.Length == 1 && char.IsLetter(word[0]) && word != "i" && word != "a")) continue;      // "Mr. Fox", "J. Smith"
                    }
                }
                string piece = text.Substring(from, end - from + 1).Trim();
                if (piece.Length > 0) parts.Add(piece);
                from = end + 1;
                i = end;
            }
            string rest = from < text.Length ? text.Substring(from).Trim() : "";
            if (rest.Length > 0) parts.Add(rest);
            // a word alone is no sentence to make a voice for by itself: it goes with its neighbour
            for (int k = 0; k < parts.Count && parts.Count > 1; k++)
            {
                if (parts[k].IndexOf(' ') >= 0) continue;
                if (k + 1 < parts.Count) { parts[k + 1] = parts[k] + " " + parts[k + 1]; parts.RemoveAt(k); k--; }
                else { parts[k - 1] = parts[k - 1] + " " + parts[k]; parts.RemoveAt(k); }
            }
            if (parts.Count == 0 && text.Length > 0) parts.Add(text);
            return parts;
        }

        readonly Dictionary<string, string> _partNow = new Dictionary<string, string>();      // a line's id -> the sentence of it being made now
        readonly HashSet<string> _forgotten = new HashSet<string>();

        /// <summary>Speaks a line a sentence at a time (this player's own voice, or with otherVoice somebody else's
        /// recording, "" the service's usual voice). Each sentence is handed over the moment it is made, in order, while
        /// the next is already being made: (samples at 16 kHz, its words, which one from 0, how many). Samples null: no
        /// voice could be made from here on, and the words given are all that is left of the line.</summary>
        public void SpeakParts(string text, Action<float[], string, int, int> part, int turn = 0, string id = null, string otherVoice = null)
        {
            StartCoroutine(PartsRoutine(text, part, otherVoice, turn, id));
        }

        IEnumerator PartsRoutine(string text, Action<float[], string, int, int> part, string otherVoice, int turn, string id)
        {
            // (Drama 3 acts a line out as a whole: its faces and tags belong to the line, not to one sentence of it)
            var said = ttsParts && ttsKind != TtsKind.Drama3 ? Sentences(text) : new List<string> { (text ?? "").Trim() };
            // a piece with nothing to say aloud (a face alone) is shown with its neighbour
            for (int i = said.Count - 1; i >= 0 && said.Count > 1; i--)
            {
                if (Aloud(said[i]).Length > 0) continue;
                if (i > 0) said[i - 1] += " " + said[i]; else said[1] = said[0] + " " + said[1];
                said.RemoveAt(i);
            }
            for (int i = 0; i < said.Count; i++)
            {
                float[] got = null;
                if (id == null || !_forgotten.Contains(id))
                {
                    // the sentences after the first go ahead of every other line waiting: a pause in the middle of
                    // what somebody is saying is worse than a wait before somebody else starts
                    string pid = id == null ? null : i == 0 ? id : id + "." + i;
                    if (id != null) _partNow[id] = pid;
                    yield return SpeakRoutine(said[i], s => got = s, otherVoice, i == 0 ? turn : -1, pid);
                    if (id != null) _partNow.Remove(id);
                }
                if (got == null)
                {
                    if (id != null) _forgotten.Remove(id);
                    part?.Invoke(null, string.Join(" ", said.GetRange(i, said.Count - i)), i, said.Count);
                    yield break;
                }
                part?.Invoke(got, said[i], i, said.Count);
            }
            if (id != null) _forgotten.Remove(id);
        }

        IEnumerator ForgetRoutine(string id)
        {
            using (var req = new UnityWebRequest(ttsUrl.TrimEnd('/') + "/cancel", "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes("{\"id\":" + Json(id) + "}"));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = 10;
                yield return req.SendWebRequest();      // (a server from before this was made doesn't know it: the line is made for nothing, and not said)
            }
        }

        /// <summary>Speaks a line in someone else's voice (the shopkeeper's): a recording for the service to copy, or
        /// empty for the service's usual voice. Never this player's own chosen voice.</summary>
        public void SpeakAs(string text, string voice, Action<float[]> done)
        {
            StartCoroutine(SpeakRoutine(text, done, voice ?? "", 1));
        }

        IEnumerator SpeakRoutine(string text, Action<float[]> done, string otherVoice, int turn, string id = null)
        {
            string ttsVoice = otherVoice ?? this.ttsVoice;
            int ttsWarmth = otherVoice != null ? 0 : this.ttsWarmth;
            text = Aloud(text);
            if (text.Length == 0) { done?.Invoke(null); yield break; }
            // Drama 3 acts out [laughs], [sighs] and the like; any other service would read the tag out, so it goes
            if (ttsKind != TtsKind.Drama3)
            {
                text = System.Text.RegularExpressions.Regex.Replace(text, @"\[[^\]\n]{1,24}\]", " ");
                text = System.Text.RegularExpressions.Regex.Replace(text, @"\s{2,}", " ").Trim();
                if (text.Length == 0) { done?.Invoke(null); yield break; }
            }
            var sb = new StringBuilder();
            sb.Append("{\"model\":").Append(Json(ttsModel)).Append(",\"input\":").Append(Json(text)).Append(",\"response_format\":\"wav\"");
            if (!string.IsNullOrWhiteSpace(ttsVoice)) sb.Append(",\"voice\":").Append(Json(ttsVoice));
            if (TtsCopiesVoice && id != null) sb.Append(",\"id\":").Append(Json(id));
            if (TtsCopiesVoice) sb.Append(",\"turn\":").Append(turn);      // (our own speech servers; others may refuse what they don't know)
            sb.Append('}');
            using (var req = new UnityWebRequest(ttsUrl, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(sb.ToString()));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                if (!string.IsNullOrWhiteSpace(ttsKey)) req.SetRequestHeader("Authorization", "Bearer " + ttsKey.Trim());
                req.timeout = ttsKind == TtsKind.Drama3 ? 180 : 60;      // (Drama 3 on a home graphics card takes a while over a long line)
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    Status = TtsCopiesVoice && req.responseCode == 0
                        ? "Voice: " + TtsName(ttsKind) + " isn't answering at " + ttsUrl + ". Is it running? (" + (ttsKind == TtsKind.Drama3 ? "Drama3\\start-drama3.bat" : "Chatterbox\\start-chatterbox.bat") + ")"
                        : "Voice: the speech service said no (" + req.error + ").";
                    done?.Invoke(null);
                    yield break;
                }
                if (!string.IsNullOrWhiteSpace(ttsVoice) && req.GetResponseHeader("X-Voice-Found") == "cannot-copy")
                {
                    Status = "Voice: " + TtsName(ttsKind) + " can't copy a voice with the files it was started with, so it used its own voice (see Drama3\\README.md).";
                    Debug.LogWarning("[Voice] " + Status);
                }
                else if (!string.IsNullOrWhiteSpace(ttsVoice) && req.GetResponseHeader("X-Voice-Found") == "no")
                {
                    Status = "Voice: " + TtsName(ttsKind) + " couldn't find \"" + ttsVoice + "\", so it used its usual voice. Choose the recording again (a full path always works).";
                    Debug.LogWarning("[Voice] " + Status);
                }
                var samples = Wav.Decode(req.downloadHandler.data, 16000);
                if (samples != null && ttsWarmth > 0) Wav.Warm(samples, 16000, ttsWarmth);
                if (samples == null) Status = "Voice: the speech service didn't send back WAV audio.";
                else Status = "";
                done?.Invoke(samples);
            }
        }

        // ------------------------------------------------------------------ tiny JSON helpers (no library needed)

        static string Json(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s ?? "")
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }

        static string JsonText(string json, string key)
        {
            int k = json.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
            if (k < 0) return "";
            int q = json.IndexOf('"', json.IndexOf(':', k) + 1);
            var sb = new StringBuilder();
            for (int i = q + 1; i < json.Length; i++)
            {
                char c = json[i];
                if (c == '"') break;
                if (c == '\\' && i + 1 < json.Length)
                {
                    char n = json[++i];
                    if (n == 'n') sb.Append(' ');
                    else if (n == 't') sb.Append(' ');
                    else if (n == 'u' && i + 4 < json.Length) { sb.Append((char)Convert.ToInt32(json.Substring(i + 1, 4), 16)); i += 4; }
                    else sb.Append(n);
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }
    }

    /// <summary>WAV reading and writing, mono 16-bit, with simple resampling.</summary>
    public static class Wav
    {
        public static byte[] Encode(float[] samples, int rate)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("RIFF"));
                w.Write(36 + samples.Length * 2);
                w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16);
                w.Write((short)1);
                w.Write((short)1);
                w.Write(rate);
                w.Write(rate * 2);
                w.Write((short)2);
                w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data"));
                w.Write(samples.Length * 2);
                foreach (var s in samples) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(s * 32767f), -32768, 32767));
                return ms.ToArray();
            }
        }

        /// <summary>Warms a voice up in place: lifts the low end, eases the treble (by more, the higher the amount, 1 to 3),
        /// and keeps it from clipping.</summary>
        public static void Warm(float[] s, int rate, int amount)
        {
            amount = Mathf.Clamp(amount, 1, 3);
            Shelf(s, rate, 260f, new[] { 3f, 6f, 8.5f }[amount - 1], false);
            Shelf(s, rate, 3200f, new[] { -3.5f, -7f, -10f }[amount - 1], true);
            Shelf(s, rate, 900f, new[] { 1f, 2f, 3f }[amount - 1], false);      // a little body
            float peak = 0f;
            foreach (var v in s) peak = Mathf.Max(peak, Mathf.Abs(v));
            if (peak > 0.98f) { float k = 0.98f / peak; for (int i = 0; i < s.Length; i++) s[i] *= k; }
        }

        /// <summary>A shelving tone control (the standard "cookbook" one): everything below (or, with high, above) the
        /// corner is turned up or down by so many decibels.</summary>
        static void Shelf(float[] s, int rate, float corner, float db, bool high)
        {
            float A = Mathf.Pow(10f, db / 40f), w0 = 2f * Mathf.PI * corner / rate, cos = Mathf.Cos(w0), sin = Mathf.Sin(w0);
            float alpha = sin / 2f * Mathf.Sqrt(2f), sq = 2f * Mathf.Sqrt(A) * alpha;
            float b0, b1, b2, a0, a1, a2;
            if (!high)
            {
                b0 = A * ((A + 1) - (A - 1) * cos + sq); b1 = 2 * A * ((A - 1) - (A + 1) * cos); b2 = A * ((A + 1) - (A - 1) * cos - sq);
                a0 = (A + 1) + (A - 1) * cos + sq; a1 = -2 * ((A - 1) + (A + 1) * cos); a2 = (A + 1) + (A - 1) * cos - sq;
            }
            else
            {
                b0 = A * ((A + 1) + (A - 1) * cos + sq); b1 = -2 * A * ((A - 1) + (A + 1) * cos); b2 = A * ((A + 1) + (A - 1) * cos - sq);
                a0 = (A + 1) - (A - 1) * cos + sq; a1 = 2 * ((A - 1) - (A + 1) * cos); a2 = (A + 1) - (A - 1) * cos - sq;
            }
            float x1 = 0, x2 = 0, y1 = 0, y2 = 0;
            for (int i = 0; i < s.Length; i++)
            {
                float x = s[i];
                float y = (b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2) / a0;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                s[i] = y;
            }
        }

        /// <summary>PCM 16-bit or float WAV, any rate and channel count, to mono at `rate`. Null if it isn't a WAV.</summary>
        public static float[] Decode(byte[] data, int rate)
        {
            if (data == null || data.Length < 44 || Encoding.ASCII.GetString(data, 0, 4) != "RIFF") return null;
            int pos = 12, channels = 1, srcRate = rate, bits = 16, format = 1;
            int dataStart = -1, dataLen = 0;
            while (pos + 8 <= data.Length)
            {
                string id = Encoding.ASCII.GetString(data, pos, 4);
                int len = BitConverter.ToInt32(data, pos + 4);
                if (id == "fmt ")
                {
                    format = BitConverter.ToInt16(data, pos + 8);
                    channels = BitConverter.ToInt16(data, pos + 10);
                    srcRate = BitConverter.ToInt32(data, pos + 12);
                    bits = BitConverter.ToInt16(data, pos + 22);
                }
                else if (id == "data")
                {
                    dataStart = pos + 8;
                    dataLen = (len <= 0 || dataStart + len > data.Length) ? data.Length - dataStart : len;     // streamed WAVs may leave the length unset
                    break;
                }
                pos += 8 + len + (len & 1);
            }
            if (dataStart < 0 || channels < 1) return null;
            int bytesPer = bits / 8;
            int frames = dataLen / (bytesPer * channels);
            var mono = new float[frames];
            for (int f = 0; f < frames; f++)
            {
                float sum = 0;
                for (int ch = 0; ch < channels; ch++)
                {
                    int at = dataStart + (f * channels + ch) * bytesPer;
                    if (format == 3 && bits == 32) sum += BitConverter.ToSingle(data, at);
                    else if (bits == 16) sum += BitConverter.ToInt16(data, at) / 32768f;
                    else if (bits == 8) sum += (data[at] - 128) / 128f;
                    else if (bits == 24) sum += ((data[at + 2] << 24 | data[at + 1] << 16 | data[at] << 8) >> 8) / 8388608f;
                    else if (bits == 32) sum += BitConverter.ToInt32(data, at) / 2147483648f;
                }
                mono[f] = sum / channels;
            }
            if (srcRate == rate) return mono;
            if (srcRate > rate)
            {
                // (two passes of a gentle low-pass just under half the new rate: without it, the top of the sound folds
                // back down as a thin, metallic edge)
                float k = 1f - Mathf.Exp(-2f * Mathf.PI * (rate * 0.45f) / srcRate);
                for (int pass = 0; pass < 2; pass++)
                {
                    float y = 0f;
                    for (int i = 0; i < frames; i++) { y += (mono[i] - y) * k; mono[i] = y; }
                    y = 0f;
                    for (int i = frames - 1; i >= 0; i--) { y += (mono[i] - y) * k; mono[i] = y; }      // and back, so nothing is shifted in time
                }
            }
            int outLen = (int)((long)frames * rate / srcRate);
            var res = new float[outLen];
            for (int i = 0; i < outLen; i++)
            {
                double src = (double)i * srcRate / rate;
                int a = (int)src;
                float t = (float)(src - a);
                res[i] = a + 1 < frames ? Mathf.Lerp(mono[a], mono[a + 1], t) : mono[Math.Min(a, frames - 1)];
            }
            return res;
        }
    }
}
