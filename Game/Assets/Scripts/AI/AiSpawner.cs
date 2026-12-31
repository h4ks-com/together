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
            /// <summary>"api" only (Claude through the Anthropic API, with the host's key): how hard she thinks, low, medium or high.</summary>
            public string effort = "low";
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

        /// <summary>How many companions there can be at once (the shopkeeper is not one of them).</summary>
        public const int Slots = 3;

        static readonly Process[] _p = new Process[Slots];
        static readonly Settings[] _settings = new Settings[Slots];
        static readonly string[] _status = new string[Slots];

        public static string Folder => Path.Combine(Application.persistentDataPath, "ai");
        // (the first companion keeps the files she always had: settings.json and personality.txt)
        static string Tail(int slot) => slot <= 0 ? "" : "-" + (slot + 1);
        static string SettingsPath(int slot) => Path.Combine(Folder, "settings" + Tail(slot) + ".json");
        public static string PersonalityPathOf(int slot) => Path.Combine(Folder, "personality" + Tail(slot) + ".txt");
        public static string PersonalityPath => PersonalityPathOf(0);
        public static string StatusOf(int slot) => _status[Mathf.Clamp(slot, 0, Slots - 1)] ?? "";
        public static string Status => StatusOf(0);
        public static bool RunningSlot(int slot) => slot >= 0 && slot < Slots && _p[slot] != null && !HasExited(_p[slot]);
        /// <summary>Did this game bring in a companion of this name (she is running now)? The host knows her by the key
        /// it keeps for her (Identity.CompanionFile).</summary>
        public static bool Brought(string name)
        {
            for (int i = 0; i < Slots; i++)
                if (RunningSlot(i) && string.Equals((Slot(i).name ?? "").Trim(), (name ?? "").Trim(), StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>Is any companion here?</summary>
        public static bool Running { get { for (int i = 0; i < Slots; i++) if (RunningSlot(i)) return true; return false; } }
        public static int RunningCount { get { int n = 0; for (int i = 0; i < Slots; i++) if (RunningSlot(i)) n++; return n; } }

        static bool HasExited(Process p)
        {
            try { return p.HasExited; } catch (Exception) { return true; }
        }

        static readonly string[] FirstNames = { "Hana", "Mika", "Rin" };

        public static Settings Slot(int slot)
        {
            slot = Mathf.Clamp(slot, 0, Slots - 1);
            if (_settings[slot] != null) return _settings[slot];
            Settings got = null;
            try { got = File.Exists(SettingsPath(slot)) ? JsonUtility.FromJson<Settings>(File.ReadAllText(SettingsPath(slot))) : null; }
            catch (Exception) { got = null; }
            if (got == null)
            {
                // a new companion thinks where the first one does, until told otherwise
                got = new Settings { name = FirstNames[slot] };
                if (slot > 0) { var first = Slot(0); got.mind = first.mind; got.effort = first.effort; got.model = first.model; got.ollama = first.ollama; got.eyes = first.eyes; }
            }
            return _settings[slot] = got;
        }

        /// <summary>The first companion (and where the shopkeeper thinks).</summary>
        public static Settings Current => Slot(0);

        public static void Save()
        {
            Directory.CreateDirectory(Folder);
            for (int i = 0; i < Slots; i++) if (_settings[i] != null) File.WriteAllText(SettingsPath(i), JsonUtility.ToJson(_settings[i], true));
        }

        public static void EditPersonality(int slot = 0)
        {
            Directory.CreateDirectory(Folder);
            if (!File.Exists(PersonalityPathOf(slot))) File.WriteAllText(PersonalityPathOf(slot), DefaultPersonality);
            Application.OpenURL(new Uri(PersonalityPathOf(slot)).AbsoluteUri);
        }

        /// <summary>The names of every companion set up (for one to know another is an AI like her).</summary>
        /// <summary>Wipes a companion's memory and the conversation so far, for good. If she is here her own game does it
        /// (and forgets what it has in its head); her files go either way.</summary>
        public static void Forget(Together.Net.NetGame net, int slot)
        {
            string name = Slot(slot).name;
            if (net != null && net.InRoom && RunningSlot(slot)) net.SendEnvelope(Together.Net.NetGame.Everyone, "ai.forget", name);
            string key = new string((name ?? "").Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
            try
            {
                string old = Path.Combine(Folder, key + "-memory.json");
                if (File.Exists(old)) File.Delete(old);
                MemoryStore.For(name).Clear();
                UnityEngine.Debug.Log($"[AI] {name}'s memory has been wiped");
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("[AI] couldn't wipe " + name + "'s memory: " + e.Message); }
        }

        public static System.Collections.Generic.IEnumerable<string> Names()
        {
            for (int i = 0; i < Slots; i++) if (File.Exists(SettingsPath(i)) || i == 0) yield return Slot(i).name;
        }

        public static string VoiceClip(int slot = 0) { var s = Slot(slot); return VoiceClipOf(s.voice, s.name); }

        /// <summary>A voice as the speech service wants it: a short WAV of nothing but speech at a normal level. The
        /// recording is turned into ai/voice-(name).wav with the game's own ffmpeg: silences cut out (the service copies
        /// the voice from the opening seconds, so a clip that opens with silence or is mostly gaps gives a robotic
        /// voice), loudness evened up, the first 25 seconds kept. Null: no voice of their own.</summary>
        public static string VoiceClipOf(string voice, string name)
        {
            if (string.IsNullOrWhiteSpace(voice) || !File.Exists(voice)) return null;
            try
            {
                Directory.CreateDirectory(Folder);
                string safe = new string((name ?? "").Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
                string wav = Path.Combine(Folder, "voice-" + (safe.Length > 0 ? safe : "her") + ".wav");
                // (made again whenever the recording chosen changes, or is saved again)
                string madeFrom = wav + ".from";
                string stamp = Path.GetFullPath(voice) + "|" + File.GetLastWriteTimeUtc(voice).Ticks;
                if (File.Exists(wav) && File.Exists(madeFrom) && File.ReadAllText(madeFrom) == stamp) return wav;
                if (File.Exists(wav)) File.Delete(wav);
                if (!Together.Media.Ffmpeg.Available) return voice.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) ? voice : null;
                var p = Process.Start(new ProcessStartInfo
                {
                    FileName = Together.Media.Ffmpeg.Path,
                    Arguments = $"-hide_banner -loglevel error -y -i \"{voice.Replace("\"", "")}\" -af \"silenceremove=start_periods=1:start_threshold=-55dB:stop_periods=-1:stop_duration=0.3:stop_threshold=-55dB,loudnorm=I=-19:TP=-2:LRA=11\" -t 25 -ac 1 -ar 24000 \"{wav}\"",
                    UseShellExecute = false, CreateNoWindow = true,
                });
                p.WaitForExit(20000);
                if (!File.Exists(wav)) return null;
                File.WriteAllText(madeFrom, stamp);
                return wav;
            }
            catch (Exception e) { Debug.LogWarning("[AI] couldn't prepare a voice: " + e.Message); return null; }
        }

        /// <summary>Starts a companion's own copy of the game, joining this room. The room must be open already.</summary>
        public static void Start(Net.NetGame net, int slot = 0)
        {
            slot = Mathf.Clamp(slot, 0, Slots - 1);
            var s = Slot(slot);
            if (RunningSlot(slot)) { _status[slot] = s.name + " is already here."; return; }
            if (net == null || !net.InRoom || string.IsNullOrEmpty(net.InviteCode)) { _status[slot] = "Open a room first."; return; }
            if (string.IsNullOrWhiteSpace(s.avatar) || !File.Exists(s.avatar)) { _status[slot] = "Choose her avatar first."; return; }
            for (int i = 0; i < Slots; i++)
                if (i != slot && RunningSlot(i) && string.Equals(Slot(i).name.Trim(), s.name.Trim(), StringComparison.OrdinalIgnoreCase)) { _status[slot] = "Someone called " + s.name + " is already here: give her a name of her own."; return; }
            Directory.CreateDirectory(Folder);
            if (!File.Exists(PersonalityPathOf(slot))) File.WriteAllText(PersonalityPathOf(slot), DefaultPersonality);
            string exe;
            try { exe = Process.GetCurrentProcess().MainModule.FileName; }
            catch (Exception e) { _status[slot] = "Couldn't find the game to start her: " + e.Message; return; }
            if (Application.isEditor) { _status[slot] = "She can only be brought in from the built game."; return; }
            string Q(string v) => "\"" + (v ?? "").Replace("\"", "") + "\"";
            string relay = net.relayAddress == "localhost" ? "127.0.0.1" : net.relayAddress;
            string voice = VoiceClip(slot);
            var args = string.Join(" ",
                voice != null ? "-tg-ttsvoice " + Q(voice) : "",
                s.warmth > 0 ? "-tg-ttswarmth " + Mathf.Clamp(s.warmth, 1, 3) : "",
                "-batchmode", "-nographics", "-tg-ai", "-tg-ai-parent", Process.GetCurrentProcess().Id.ToString(),
                "-tg-relay", Q(relay), "-tg-port", net.relayPort.ToString(), "-tg-key", Q(net.relayKey), "-tg-join", Q(net.InviteCode),
                "-tg-name", Q(s.name), "-tg-avatar", Q(s.avatar),
                // her own key, made and kept here: the host knows her by it, and nobody else can come in as her
                "-tg-idfile", Q(Together.Net.Identity.CompanionFile(s.name)),
                "-tg-ai-mind", s.mind == "claude" ? "claude" : s.mind == "api" ? "api" : "ollama", "-tg-ai-effort", string.IsNullOrWhiteSpace(s.effort) ? "low" : s.effort.Trim(), "-tg-ai-model", Q(s.model), "-tg-ai-url", Q(s.ollama), "-tg-ai-prompt", Q(PersonalityPathOf(slot)),
                string.IsNullOrWhiteSpace(s.eyes) ? "" : "-tg-ai-eyes " + Q(s.eyes),
                "-tg-captions", "-tg-voicetyping",
                "-logFile", Q(Path.Combine(Folder, "her-game" + Tail(slot) + ".log")));
            try
            {
                _p[slot] = Process.Start(new ProcessStartInfo { FileName = exe, Arguments = args, UseShellExecute = false, CreateNoWindow = true });
                _status[slot] = s.name + " is on her way in…";
                Debug.Log("[AI] started " + s.name + "'s game");
            }
            catch (Exception e) { _status[slot] = "Couldn't start her: " + e.Message; }
        }

        /// <summary>Sends one companion away, or (no slot given) all of them.</summary>
        public static void Stop(int slot = -1)
        {
            for (int i = 0; i < Slots; i++)
            {
                if (slot >= 0 && i != slot) continue;
                if (_p[i] == null) continue;
                try { if (!_p[i].HasExited) _p[i].Kill(); } catch (Exception) { }
                _p[i] = null;
                _status[i] = "";
            }
        }
    }
}
