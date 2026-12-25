using System;
using System.Collections.Generic;
using System.IO;
using LiteNetLib;
using LiteNetLib.Utils;
using Together.Talk;
using UnityEngine;

namespace Together.Net
{
    /// <summary>
    /// Talk as floating text, and this player's accessibility.
    ///  - Typed lines travel as text and float beside the speaker. If I've turned on "voice my typing", my own game also
    ///    speaks my line and sends it as my voice.
    ///  - If I've turned on captions, my own game transcribes the other players' voices as they arrive and floats the
    ///    words beside them. A line that someone typed and had voiced is already shown as text, so it isn't captioned again.
    /// </summary>
    public partial class NetGame
    {
        readonly Dictionary<byte, SpeechText> _speech = new Dictionary<byte, SpeechText>();
        readonly Dictionary<byte, Captioner> _captioners = new Dictionary<byte, Captioner>();
        readonly Dictionary<byte, float> _typedVoiceUntil = new Dictionary<byte, float>();
        SpeechText _mySpeech;
        readonly Queue<float> _ttsOut = new Queue<float>();
        float _ttsClock;
        AudioSource _ttsHear;
        bool _a11yOpen;
        float[] _testSpeech;

        void TalkStart()
        {
            if (SpeechText.Font == null)
            {
                SpeechText.Font = Resources.Load<Font>("Oswald");
                if (SpeechText.Font == null) SpeechText.Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            if (SpeechText.Pop == null) SpeechText.Pop = MakePop();
            if (Accessibility.Instance == null) gameObject.AddComponent<Accessibility>();
            Together.Build.Npc.Hook();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-memorytest") >= 0) Together.AI.MemoryStore.Test();

            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-tg-voicewav");      // test: speak a recorded file instead of a microphone
            if (i >= 0 && i + 1 < args.Length && File.Exists(args[i + 1])) _testSpeech = Wav.Decode(File.ReadAllBytes(args[i + 1]), VoiceRate);
        }

        static AudioClip MakePop()
        {
            const int rate = 22050;
            var data = new float[rate / 30];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Exp(-t * 90f);
                data[i] = Mathf.Sin(2 * Mathf.PI * (900f - 4000f * t) * t) * env * 0.6f;
            }
            var clip = AudioClip.Create("pop", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        SpeechText SpeechOf(byte id)
        {
            if (_speech.TryGetValue(id, out var s) && s != null) return s;
            if (!_players.TryGetValue(id, out var p) || p == null) return null;
            s = SpeechText.For(p.transform, p.playerName, SpeechText.PlayerStyles[id % SpeechText.PlayerStyles.Length], false);
            _speech[id] = s;
            return s;
        }

        /// <summary>Keeps each floating line at its speaker's head (the head moves when their avatar arrives).</summary>
        void TalkUpdate()
        {
            foreach (var kv in _speech)
                if (kv.Value != null && _players.TryGetValue(kv.Key, out var p) && p != null) kv.Value.SetAnchor(p.HeadAnchor);
        }

        SpeechText MySpeech()
        {
            if (_mySpeech != null) return _mySpeech;
            var cam = Camera.main;
            if (cam == null) return null;
            _mySpeech = SpeechText.For(cam.transform, playerName, SpeechText.PlayerStyles[(InRoom ? MyId : 0) % SpeechText.PlayerStyles.Length], true);
            return _mySpeech;
        }

        void TalkForget(byte id)
        {
            if (_speech.TryGetValue(id, out var s) && s != null) Destroy(s.gameObject);
            _speech.Remove(id);
            _captioners.Remove(id);
            _typedVoiceUntil.Remove(id);
        }

        // ------------------------------------------------------------------ typing

        /// <summary>This player pressed Enter on a line.</summary>
        void SendTyped(string text, int turn = 0)
        {
            text = Emoji.ForSending(text, 300).Trim();
            if (text.Length == 0) return;
            if (IAmMuted) { Together.UI.Toasts.Say("person", "The host has muted you: nobody can hear or read you just now.", "muted"); return; }
            Say($"{playerName}: {text}");
            MySpeech()?.Say(text);
            Spoke?.Invoke((byte)MyId, text, true);
            var a = Accessibility.Instance;
            if (a != null && a.voiceMyTyping && a.Aloud(text).Length > 0)      // (a voice says the words, not the pictures; Drama 3 acts the faces)
            {
                if (Headless)
                {
                    // a companion's line can still be taken back until it is spoken
                    var line = new Unspoken { text = text, id = Guid.NewGuid().ToString("N") };
                    _unsaid.Add(line);
                    a.Speak(text, samples => { if (!line.dropped) StartCoroutine(SayWhenReady(line, samples)); }, turn, line.id);
                    return;
                }
                SendAhead(text);
                a.Speak(text, samples =>
                {
                    if (samples == null) { SendChat(text, 0f); Say(a.Status); return; }
                    foreach (var s in samples) _ttsOut.Enqueue(s);
                    HearMyself(samples);
                    SendChat(text, samples.Length / (float)VoiceRate);
                }, turn);
            }
            else SendChat(text, 0f);
        }

        const byte MsgAhead = 40;
        readonly Dictionary<byte, List<string>> _ahead = new Dictionary<byte, List<string>>();

        class Unspoken { public string text, id; public bool ready, dropped; }
        readonly List<Unspoken> _unsaid = new List<Unspoken>();
        float _holdLinesUntil;

        /// <summary>My lines that nobody has heard yet (their voice is being made, or another line is being spoken).</summary>
        public List<string> Unsaid => _unsaid.ConvertAll(x => x.text);

        /// <summary>Holds lines that are ready a moment, while their speaker decides whether they still want to say them.</summary>
        public void HoldLines(float seconds) => _holdLinesUntil = seconds <= 0f ? 0f : Time.time + seconds;

        /// <summary>Takes back a line nobody has heard yet. False: it has been said already.</summary>
        public bool TakeBack(string text)
        {
            var line = _unsaid.Find(x => x.text == text);
            if (line == null) return false;
            line.dropped = true;
            _unsaid.Remove(line);
            if (!line.ready) Accessibility.Instance?.ForgetLine(line.id);      // (its voice needn't be made any more)
            Debug.Log($"[Talk] taken back before it was spoken: \"{text}\"");
            return true;
        }

        System.Collections.IEnumerator SayWhenReady(Unspoken line, float[] samples)
        {
            line.ready = true;
            // one at a time, in the order they were thought of, and not while she is making up her mind about them
            float since = Time.time;
            while (!line.dropped && ((Time.time < _holdLinesUntil && Time.time - since < 10f) || _ttsOut.Count > 0 || _unsaid.Find(x => x.ready) != line)) yield return null;
            if (line.dropped) yield break;
            _unsaid.Remove(line);
            if (samples == null) { SendChat(line.text, 0f); Say(Accessibility.Instance != null ? Accessibility.Instance.Status : ""); yield break; }
            foreach (var s in samples) _ttsOut.Enqueue(s);
            SendChat(line.text, samples.Length / (float)VoiceRate);
        }

        /// <summary>A voice can take many seconds to make. The companions are told what a person typed straight away, so
        /// they are thinking of their answer meanwhile; people get the words with the voice, as ever.</summary>
        void SendAhead(string text)
        {
            if (!InRoom) return;
            _w.Reset();
            _w.Put(MsgAhead);
            _w.Put(text, 300);
            _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered);
        }

        bool AheadData(byte type, byte from, NetDataReader r)
        {
            if (type != MsgAhead) return false;
            string text = r.GetString(300);
            if (!Headless || !_players.TryGetValue(from, out var p) || p == null) return true;
            // as far as the voice will carry and no further (not near enough now: it may still be heard when it is spoken)
            float level = HearingOf(p.HeadAnchor.position);
            if (level < Together.Media.Hearing.Faint) return true;
            if (!_ahead.TryGetValue(from, out var list)) _ahead[from] = list = new List<string>();
            list.Add(text);
            if (list.Count > 8) list.RemoveAt(0);
            Debug.Log($"[Talk] {from} is about to say \"{text}\"; heard here at {level:0.00}");
            AiHeard(from, text, true);
            return true;
        }

        void SendChat(string text, float voicedSeconds)
        {
            if (!InRoom) return;
            _w.Reset();
            _w.Put(MsgChat);
            _w.Put(text, 300);
            _w.Put(voicedSeconds);
            _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered);
        }

        void HearMyself(float[] samples)
        {
            if (_ttsHear == null)
            {
                _ttsHear = gameObject.AddComponent<AudioSource>(); Together.World.DeepEcho.Dry(_ttsHear);
                _ttsHear.spatialBlend = 0f;
            }
            _ttsHear.volume = Together.UI.Settings.VoiceVolume;
            samples = Together.Media.Leveller.Whole(samples);      // as loud as everyone else hears it
            var clip = AudioClip.Create("my voice", samples.Length, 1, VoiceRate, false);
            clip.SetData(samples, 0);
            _ttsHear.PlayOneShot(clip);
        }

        void ChatReceived(byte from, NetDataReader r)
        {
            string text = r.GetString(300);
            float voiced = r.AvailableBytes >= 4 ? r.GetFloat() : 0f;
            // words go as far as sound does: not heard, not shown; only just heard, shown small
            float level = _players.TryGetValue(from, out var speaker) && speaker != null ? HearingOf(speaker.HeadAnchor.position) : 1f;
            if (level >= Together.Media.Hearing.Faint && !Headless)
            {
                bool faint = level < Together.Media.Hearing.Clear;
                Say($"{(_names.TryGetValue(from, out var who) ? who : "Player")}: {text}", faint);
                SpeechOf(from)?.Say(text, faint);
            }
            if (voiced > 0)      // their voice is about to say this line: don't caption it a second time
                _typedVoiceUntil[from] = Time.unscaledTime + voiced + 1.5f;
            Debug.Log($"[Talk] {from} typed \"{text}\"{(voiced > 0 ? $" (voiced, {voiced:0.0}s)" : "")}; heard here at {level:0.00}{(level < Together.Media.Hearing.Faint ? " (not heard: not shown)" : level < Together.Media.Hearing.Clear ? " (faint)" : "")}");
            if (!_ahead.TryGetValue(from, out var known) || !known.Remove(text)) AiHeard(from, text, true);      // (she has it already)
            Spoke?.Invoke(from, text, true);
        }

        // ------------------------------------------------------------------ voice frames in and out

        /// <summary>Called by the voice code for every frame of someone's voice that arrives.</summary>
        void HeardFrame(byte from, float[] frame)
        {
            var a = Accessibility.Instance;
            bool forSomeone = VoiceWanted != null && VoiceWanted(from);
            if (a == null || (!a.captions && !forSomeone)) return;
            // a voice too far off (or behind too much of the building) to be heard here is not written down here either
            float level = _players.TryGetValue(from, out var speaker) && speaker != null ? HearingOf(speaker.HeadAnchor.position) : 1f;
            bool onCall = Together.Phone.PhoneHub.Instance != null && _names.TryGetValue(from, out var caller) && Together.Phone.PhoneHub.Instance.InCallWith(caller);
            if (onCall) level = 1f;
            if (level < Together.Media.Hearing.Faint && !forSomeone) return;
            if (_typedVoiceUntil.TryGetValue(from, out var until) && Time.unscaledTime < until) return;
            if (!_captioners.TryGetValue(from, out var c))
            {
                c = new Captioner(VoiceRate);
                _captioners[from] = c;
            }
            var said = c.Feed(frame);
            if (said == null) return;
            byte who = from;
            a.Transcribe(said, text =>
            {
                if (string.IsNullOrWhiteSpace(text)) return;
                Debug.Log($"[Talk] caption {who}: \"{text}\"");
                if (a.captions && level >= Together.Media.Hearing.Faint) SpeechOf(who)?.Say(text, level < Together.Media.Hearing.Clear);
                AiHeard(who, text, false);
                Spoke?.Invoke(who, text, false);
            }, true);
        }

        /// <summary>Called from the voice update: send any of my typed-and-voiced speech that is waiting, in real time.</summary>
        bool SendTypedVoice()
        {
            if (_testSpeech != null && InRoom)      // test: say the recording every 12 seconds, as if into a microphone
            {
                _testClockSpeech += Time.unscaledDeltaTime;
                if (_testClockSpeech > 12f && _ttsOut.Count == 0)
                {
                    _testClockSpeech = 0;
                    foreach (var x in _testSpeech) _ttsOut.Enqueue(x);
                }
            }
            if (_ttsOut.Count == 0) { _ttsClock = 0; _ttsRunning = false; return false; }
            // A line that is already whole (typed and voiced) needn't trickle out exactly as fast as it plays: it gets a
            // head start of 0.4 s. A game running slowly or unevenly (an AI's windowless copy, a busy moment) then never
            // leaves the listener's player with nothing to play, which sounded like talking through a fan.
            if (!_ttsRunning) { _ttsRunning = true; _ttsClock = 0.4f; }
            _ttsClock += Time.unscaledDeltaTime;
            while (_ttsClock >= 0.02f && _ttsOut.Count > 0)
            {
                _ttsClock -= 0.02f;
                for (int i = 0; i < FrameSamples; i++) _frame[i] = _ttsOut.Count > 0 ? _ttsOut.Dequeue() : 0f;
                SendVoiceFrame();
            }
            return true;
        }

        float _testClockSpeech;
        bool _ttsRunning;

    }

    /// <summary>
    /// Cuts one person's incoming voice into utterances for transcription: it waits for speech, gathers it, and hands
    /// it over once they pause (or after a long run), with a little lead-in so first syllables aren't clipped.
    /// </summary>
    public class Captioner
    {
        readonly int _rate;
        readonly List<float> _buf = new List<float>();
        readonly Queue<float[]> _lead = new Queue<float[]>();
        bool _speaking;
        float _silence, _voiced;
        const float Threshold = 0.012f;

        public Captioner(int rate) { _rate = rate; }

        public float[] Feed(float[] frame)
        {
            float sum = 0;
            foreach (var s in frame) sum += s * s;
            float rms = Mathf.Sqrt(sum / frame.Length);
            float dur = frame.Length / (float)_rate;
            if (!_speaking)
            {
                _lead.Enqueue((float[])frame.Clone());
                if (_lead.Count > 10) _lead.Dequeue();
                if (rms < Threshold) return null;
                _speaking = true;
                _silence = 0;
                _voiced = 0;
                _buf.Clear();
                while (_lead.Count > 0) _buf.AddRange(_lead.Dequeue());
                return null;
            }
            _buf.AddRange(frame);
            if (rms < Threshold) _silence += dur; else { _silence = 0; _voiced += dur; }
            bool pause = _silence > 0.6f;
            bool tooLong = _buf.Count > _rate * 12;
            if (!pause && !tooLong) return null;
            _speaking = false;
            _lead.Clear();
            if (_voiced < 0.25f) return null;      // a cough or a click
            var said = _buf.ToArray();
            _buf.Clear();
            return said;
        }
    }
}
