using System;
using UnityEngine;

namespace Together.Net
{
    /// <summary>
    /// The AI companion's own copy of the game. Started (with no window) by whoever invites her, it joins the room
    /// through the relay like any player: a real body in the real house. Here it hands her what she hears (players'
    /// speech, transcribed; typed lines) and what happens, and lets her speak (her lines are voiced and sent as her
    /// voice, as anyone's voiced typing is). Nothing in the relay knows or cares that she is an AI.
    /// </summary>
    public partial class NetGame
    {
        /// <summary>This copy of the game is an AI's (no window, no sound, no microphone, saves nothing).</summary>
        public static bool Headless { get; private set; }

        /// <summary>A player's name as the room knows it (their body may have arrived before their name did).</summary>
        public string NameOf(byte id) => Together.Build.NpcDoc.IsPerson(id) ? Together.Build.Npc.ByNum(id)?.Name : _names.TryGetValue(id, out var n) ? n : null;

        public string MoodNow => _moods != null ? _moods.Current : null;

        Vector4? _scriptPose;
        float _scriptY = 0.05f;

        /// <summary>Test: -tg-script <file> makes this player act out a script, one line per step:
        /// "seconds | say | text", "seconds | pos | x,z,yaw[,y]", "seconds | emote | name", "seconds | radio | n,station".</summary>
        System.Collections.IEnumerator RunScript(string path)
        {
            var steps = new System.Collections.Generic.List<(float at, string what, string arg)>();
            foreach (var line in System.IO.File.ReadAllLines(path))
            {
                var parts = line.Split('|');
                if (parts.Length < 3 || !float.TryParse(parts[0].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var at)) continue;
                steps.Add((at, parts[1].Trim(), parts[2].Trim()));
            }
            float start = Time.time;
            foreach (var (at, what, arg) in steps)
            {
                while (Time.time - start < at) yield return null;
                Debug.Log($"[Script] {at:0}s {what} {arg}");
                float F(string v) => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture);
                switch (what)
                {
                    case "say": SendTyped(arg); break;
                    case "emote": Emote(arg); break;
                    case "mood": if (_moods != null) { _moods.Set(arg); OnMoodChangedHere(arg); } break;
                    case "pos": { var v = arg.Split(','); _scriptPose = new Vector4(F(v[0]), F(v[1]), v.Length > 2 ? F(v[2]) : 0, 0); _scriptY = v.Length > 3 ? F(v[3]) : 0.05f; break; }
                    case "radio": { var v = arg.Split(','); int n = int.Parse(v[0]); if (n < Together.Media.Radio.All.Count) RequestStation(Together.Media.Radio.All[n], int.Parse(v[1])); break; }
                }
            }
        }

        void AiStart()
        {
            var scriptArgs = Environment.GetCommandLineArgs();
            int si = Array.IndexOf(scriptArgs, "-tg-script");
            if (si >= 0 && si + 1 < scriptArgs.Length && System.IO.File.Exists(scriptArgs[si + 1])) StartCoroutine(RunScript(scriptArgs[si + 1]));
            if (!Headless) return;
            AudioListener.volume = 0f;      // she makes no sound on the computer she runs on
            if (_me != null) gameObject.AddComponent<Together.AI.AiAgent>();
            // watch the game that brought her in: if it goes, so does she
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-tg-ai-parent");
            if (i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out var pid)) StartCoroutine(WatchParent(pid));
        }

        System.Collections.IEnumerator WatchParent(int pid)
        {
            while (true)
            {
                yield return new WaitForSecondsRealtime(3f);
                bool alive;
                try { var p = System.Diagnostics.Process.GetProcessById(pid); alive = !p.HasExited; }
                catch (Exception) { alive = false; }
                if (!alive) { Debug.Log("[AI] the game that brought me in has closed: leaving"); Application.Quit(); yield break; }
            }
        }

        void AiHeard(byte from, string text, bool typed)
        {
            if (!Headless || Together.AI.AiAgent.Instance == null) return;
            _players.TryGetValue(from, out var p);
            Together.AI.AiAgent.Instance.Heard(_names.TryGetValue(from, out var n) ? n : "Someone", p != null ? p.transform : null, text, typed);
        }

        // ------------------------------------------------------------------ faces, shown to everyone

        const byte MsgFace = 30;

        /// <summary>The video someone is playing from YouTube (its id), and who started it. Null: nothing.</summary>
        public string YtNow { get; private set; }
        public string YtFrom { get; private set; }

        /// <summary>My avatar shows a feeling on its face for a while, and everyone sees it.</summary>
        public void Face(string name, float seconds)
        {
            if (_myBody != null) _myBody.SetFace(name, seconds);
            if (!InRoom) return;
            _w.Reset();
            _w.Put(MsgFace);
            _w.Put(name ?? "neutral");
            _w.Put(seconds);
            _client.SendToOthers(_w, LiteNetLib.DeliveryMethod.ReliableOrdered);
        }

        bool AiData(byte type, byte from, LiteNetLib.Utils.NetDataReader r)
        {
            if (type != MsgFace) return false;
            string name = r.GetString();
            float seconds = r.GetFloat();
            if (_players.TryGetValue(from, out var p) && p != null && p.body != null) p.body.SetFace(name, seconds);
            return true;
        }

        /// <summary>Something a player did, for the AI to notice if she can see it (how much it matters: 1 to 3).</summary>
        void AiSaw(byte from, string what, int matters)
        {
            if (!Headless || Together.AI.AiAgent.Instance == null) return;
            _players.TryGetValue(from, out var p);
            Together.AI.AiAgent.Instance.Saw(_names.TryGetValue(from, out var n) ? n : "Someone", p != null ? p.transform : null, what, matters);
        }

        public byte IdOfName(string name)
        {
            foreach (var kv in _names) if (string.Equals(kv.Value, name, StringComparison.OrdinalIgnoreCase)) return kv.Key;
            return 255;
        }

        void AiNotice(string what)
        {
            if (Headless && Together.AI.AiAgent.Instance != null) Together.AI.AiAgent.Instance.Notice(what);
        }

        /// <summary>Brings the AI companion in: opens a room first if there isn't one, then starts her copy of the game.</summary>
        public void InviteAi(int slot = 0)
        {
            if (Together.AI.AiSpawner.RunningSlot(slot)) return;
            if (!InRoom) Host();
            StartCoroutine(InviteWhenOpen(slot));
        }

        System.Collections.IEnumerator InviteWhenOpen(int slot)
        {
            for (float t = 0; t < 20f && (!InRoom || string.IsNullOrEmpty(InviteCode)); t += Time.unscaledDeltaTime) yield return null;
            Together.AI.AiSpawner.Start(this, slot);
            if (!string.IsNullOrEmpty(Together.AI.AiSpawner.StatusOf(slot))) Together.UI.Toasts.Say("heart", Together.AI.AiSpawner.StatusOf(slot), "ai" + slot);
        }

        /// <summary>Someone said something (typed, or spoken and written down): who, what, and whether it was typed.</summary>
        public static event Action<byte, string, bool> Spoke;
        /// <summary>Whether a player's voice should be written down for somebody who isn't reading captions (the shopkeeper).</summary>
        public static Func<byte, bool> VoiceWanted;

        /// <summary>The AI says a line: it floats beside her, and is voiced and sent as her voice.</summary>
        /// <summary>turn: 1 answering a person, 2 anything else (a voice for a person's own words is made before either).</summary>
        public void SpeakAloud(string text, int turn = 1) => SendTyped(text, turn);
    }
}
