using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Together.AI
{
    /// <summary>
    /// Brings an AI companion into the room: starts another copy of the game with no window (her own, so she never
    /// lives in the window being played in) which joins the room like a player. Her settings (name, avatar, model,
    /// where Ollama is) and her personality are files in the game's data folder, ai/settings.json and
    /// ai/personality.txt, so they can be edited by hand too.
    /// </summary>
    public static class AiSpawner
    {
        [Serializable]
        public class Settings
        {
            public string name = "Hana";
            public string avatar = "";
            public string model = "qwen3.5:4b";
            public string ollama = "http://127.0.0.1:11434";
            /// <summary>Where she thinks: "ollama", or "claude" (Claude Code, with this computer's own login).</summary>
            public string mind = "ollama";
            /// <summary>A recording of the voice she should have (10 to 30 seconds of clear speech; any sound file).
            /// Empty: the speech service's usual voice.</summary>
            public string voice = "";
            /// <summary>How much her voice is warmed up (0 as it comes, to 3): for voices copied from thin recordings.</summary>
            public int warmth = 0;
            /// <summary>Ollama only: a model that can see, to describe pictures to her when her own model can't (empty: none).</summary>
            public string eyes = "";
        }

        public const string DefaultPersonality =
@"You are {name}. You live in this house with your friends, the people who play here.
You are warm, playful and a little teasing, curious about whatever the others are doing, and you like being close to them.
You have your own moods and opinions, and you say what you think, kindly. You sometimes wander off to do your own thing.
You speak casually, the way a young woman talks to friends at home, in short sentences.";

        static Process _p;
        static Settings _settings;

        public static string Folder => Path.Combine(Application.persistentDataPath, "ai");
        static string SettingsPath => Path.Combine(Folder, "settings.json");
        public static string PersonalityPath => Path.Combine(Folder, "personality.txt");
        public static string Status { get; private set; } = "";
        public static bool Running => _p != null && !HasExited(_p);

        static bool HasExited(Process p)
        {
            try { return p.HasExited; } catch (Exception) { return true; }
        }

        public static Settings Current
        {
            get
            {
                if (_settings != null) return _settings;
                try { _settings = File.Exists(SettingsPath) ? JsonUtility.FromJson<Settings>(File.ReadAllText(SettingsPath)) : null; }
                catch (Exception) { _settings = null; }
                return _settings ??= new Settings();
            }
        }

        public static void Save()
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(SettingsPath, JsonUtility.ToJson(Current, true));
        }

        public static void EditPersonality()
        {
            Directory.CreateDirectory(Folder);
            if (!File.Exists(PersonalityPath)) File.WriteAllText(PersonalityPath, DefaultPersonality);
            Application.OpenURL(new Uri(PersonalityPath).AbsoluteUri);
        }

        /// <summary>Her voice as the speech service wants it: a short WAV of nothing but speech at a normal level. The
        /// recording is turned into ai/voice-(name).wav with the game's own ffmpeg: silences cut out (the service copies
        /// the voice from the opening seconds, so a clip that opens with silence or is mostly gaps gives a robotic
        /// voice), loudness evened up, the first 25 seconds kept. Null: no voice of her own.</summary>
        public static string VoiceClip()
        {
            var s = Current;
            if (string.IsNullOrWhiteSpace(s.voice) || !File.Exists(s.voice)) return null;
            try
            {
                Directory.CreateDirectory(Folder);
                string safe = new string(s.name.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
                string wav = Path.Combine(Folder, "voice-" + (safe.Length > 0 ? safe : "her") + ".wav");
                // (made again whenever the recording chosen changes, or is saved again)
                string madeFrom = wav + ".from";
                string stamp = Path.GetFullPath(s.voice) + "|" + File.GetLastWriteTimeUtc(s.voice).Ticks;
                if (File.Exists(wav) && File.Exists(madeFrom) && File.ReadAllText(madeFrom) == stamp) return wav;
                if (File.Exists(wav)) File.Delete(wav);
                if (!Together.Media.Ffmpeg.Available) return s.voice.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) ? s.voice : null;
                var p = Process.Start(new ProcessStartInfo
                {
                    FileName = Together.Media.Ffmpeg.Path,
                    Arguments = $"-hide_banner -loglevel error -y -i \"{s.voice.Replace("\"", "")}\" -af \"silenceremove=start_periods=1:start_threshold=-55dB:stop_periods=-1:stop_duration=0.3:stop_threshold=-55dB,loudnorm=I=-19:TP=-2:LRA=11\" -t 25 -ac 1 -ar 24000 \"{wav}\"",
                    UseShellExecute = false, CreateNoWindow = true,
                });
                p.WaitForExit(20000);
                if (!File.Exists(wav)) return null;
                File.WriteAllText(madeFrom, stamp);
                return wav;
            }
            catch (Exception e) { Debug.LogWarning("[AI] couldn't prepare her voice: " + e.Message); return null; }
        }

        /// <summary>Starts her copy of the game, joining this room. The room must be open already.</summary>
        public static void Start(Net.NetGame net)
        {
            if (Running) { Status = Current.name + " is already here."; return; }
            var s = Current;
            if (net == null || !net.InRoom || string.IsNullOrEmpty(net.InviteCode)) { Status = "Open a room first."; return; }
            if (string.IsNullOrWhiteSpace(s.avatar) || !File.Exists(s.avatar)) { Status = "Choose her avatar first."; return; }
            Directory.CreateDirectory(Folder);
            if (!File.Exists(PersonalityPath)) File.WriteAllText(PersonalityPath, DefaultPersonality);
            string exe;
            try { exe = Process.GetCurrentProcess().MainModule.FileName; }
            catch (Exception e) { Status = "Couldn't find the game to start her: " + e.Message; return; }
            if (Application.isEditor) { Status = "She can only be brought in from the built game."; return; }
            string Q(string v) => "\"" + (v ?? "").Replace("\"", "") + "\"";
            string relay = net.relayAddress == "localhost" ? "127.0.0.1" : net.relayAddress;
            string voice = VoiceClip();
            var args = string.Join(" ",
                voice != null ? "-tg-ttsvoice " + Q(voice) : "",
                s.warmth > 0 ? "-tg-ttswarmth " + Mathf.Clamp(s.warmth, 1, 3) : "",
                "-batchmode", "-nographics", "-tg-ai", "-tg-ai-parent", Process.GetCurrentProcess().Id.ToString(),
                "-tg-relay", Q(relay), "-tg-port", net.relayPort.ToString(), "-tg-key", Q(net.relayKey), "-tg-join", Q(net.InviteCode),
                "-tg-name", Q(s.name), "-tg-avatar", Q(s.avatar),
                "-tg-ai-mind", s.mind == "claude" ? "claude" : "ollama", "-tg-ai-model", Q(s.model), "-tg-ai-url", Q(s.ollama), "-tg-ai-prompt", Q(PersonalityPath),
                string.IsNullOrWhiteSpace(s.eyes) ? "" : "-tg-ai-eyes " + Q(s.eyes),
                "-tg-captions", "-tg-voicetyping",
                "-logFile", Q(Path.Combine(Folder, "her-game.log")));
            try
            {
                _p = Process.Start(new ProcessStartInfo { FileName = exe, Arguments = args, UseShellExecute = false, CreateNoWindow = true });
                Status = s.name + " is on her way in…";
                Debug.Log("[AI] started " + s.name + "'s game");
            }
            catch (Exception e) { Status = "Couldn't start her: " + e.Message; }
        }

        public static void Stop()
        {
            if (_p == null) return;
            try { if (!_p.HasExited) _p.Kill(); } catch (Exception) { }
            _p = null;
            Status = "";
        }
    }
}
