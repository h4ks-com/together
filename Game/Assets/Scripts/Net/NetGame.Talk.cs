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
            _partsOf.Remove(id);
            _heardUntil.Remove(id);
            _aheadAt.Remove(id);
        }

        // ------------------------------------------------------------------ typing

        /// <summary>This player pressed Enter on a line.</summary>
        void SendTyped(string text, int turn = 0)
        {
            text = Emoji.ForSending(text, 300).Trim();
            if (text.Length == 0) return;
            if (IAmMuted) { Together.UI.Toasts.Say("person", "The host has muted you: nobody can hear or read you just now.", "muted"); return; }
            Say($"{playerName}: {text}");
            var a = Accessibility.Instance;
            bool aloud = a != null && a.voiceMyTyping && a.Aloud(text).Length > 0;
            if (!aloud) MySpeech()?.Say(text);      // (said aloud, the words float when the voice says them: see SayPart)
            Spoke?.Invoke((byte)MyId, text, true);
            if (aloud)      // (a voice says the words, not the pictures; Drama 3 acts the faces)
            {
                // (a companion's line can still be taken back until it is spoken)
                var line = new Unspoken { text = text, id = Guid.NewGuid().ToString("N") };
                _unsaid.Add(line);
                if (!Headless) SendAhead(text);
                // a sentence at a time: the first is heard while the next is being made
                a.SpeakParts(text, (samples, words, i, n) => { if (!line.dropped) StartCoroutine(SayPart(line, samples, words, i, n)); }, turn, line.id);
            }
            else SendChat(text, 0f);
        }

        const byte MsgAhead = 40;
        readonly Dictionary<byte, List<string>> _ahead = new Dictionary<byte, List<string>>();

        class Unspoken { public string text, id; public bool ready, dropped; public int next; public float at; }
        readonly List<Unspoken> _unsaid = new List<Unspoken>();
        float _holdLinesUntil;
        Unspoken _speaking;      // the line whose sentences are going out now: no other line cuts in between them
        /// <summary>(A line whose next sentence hasn't come for a minute and a half is taken for lost: it holds nobody up.)</summary>
        Unspoken SpeakingNow => _speaking != null && Time.unscaledTime - _speaking.at < 90f ? _speaking : null;
        readonly Dictionary<byte, float> _heardUntil = new Dictionary<byte, float>();      // whose typed voice is heard here now, and until when
        readonly Dictionary<byte, float> _aheadAt = new Dictionary<byte, float>();          // when somebody last said what they are about to say

        /// <summary>Is somebody else's typed line still being spoken within earshot, or its voice still being made?</summary>
        bool OthersStillSaying
        {
            get
            {
                float now = Time.unscaledTime;
                foreach (var kv in _heardUntil) if (now < kv.Value) return true;
                foreach (var kv in _ahead) if (kv.Value.Count > 0 && _aheadAt.TryGetValue(kv.Key, out var at) && now - at < 45f) return true;
                return false;
            }
        }

        /// <summary>Is a typed line still on its way to being heard: this player's own (its voice being made, or going
        /// out), or somebody's heard here? Whoever answers waits for this to be over: nobody talks into a line that
        /// is still being said.</summary>
        public bool StillSaying => _unsaid.Count > 0 || SpeakingNow != null || _ttsOut.Count > 0 || Time.unscaledTime < _hearFreeAt || OthersStillSaying;

        /// <summary>The breath between two sentences of one line, in seconds.</summary>
        const float Breath = 0.25f;
        readonly Dictionary<byte, System.Text.StringBuilder> _partsOf = new Dictionary<byte, System.Text.StringBuilder>();      // somebody's line so far, of which more is coming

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

        /// <summary>One sentence of a line (i of n) has its voice (null: none could be made, and words is all that is
        /// left of the line). It is said when its turn comes: lines one at a time in the order they were thought of, a
        /// line's sentences one after another with a breath between, and nothing of another line in between them.</summary>
        System.Collections.IEnumerator SayPart(Unspoken line, float[] samples, string words, int i, int n)
        {
            if (i == 0)
            {
                line.ready = true;
                // (and not while a companion is making up her mind about them)
                float since = Time.time;
                while (!line.dropped && ((Time.time < _holdLinesUntil && Time.time - since < 10f) || (OthersStillSaying && Time.time - since < 30f) || _ttsOut.Count > 0 || SpeakingNow != null || _unsaid.Find(x => x.ready) != line)) yield return null;
                if (line.dropped) yield break;
                _unsaid.Remove(line);
                _speaking = line;
            }
            else while (line.next != i || _ttsOut.Count > 0) yield return null;
            line.next = i + 1;
            line.at = Time.unscaledTime;
            bool last = samples == null || i >= n - 1;
            if (last && _speaking == line) _speaking = null;
            byte part = (byte)(n <= 1 ? 0 : last ? 2 : 1);
            if (samples == null) { MySpeech()?.Say(words); SendChat(words, 0f, part); Say(Accessibility.Instance != null ? Accessibility.Instance.Status : ""); yield break; }
            int breath = i > 0 ? Mathf.RoundToInt(Breath * VoiceRate) : 0;
            // my own words float in front of me a word at a time, in step with my voice as I hear it
            MySpeech()?.SayTimed(words, samples.Length / (float)VoiceRate, false, Mathf.Max(0f, _hearFreeAt - Time.unscaledTime) + breath / (float)VoiceRate);
            for (int k = 0; k < breath; k++) _ttsOut.Enqueue(0f);
            foreach (var s in samples) _ttsOut.Enqueue(s);
            if (!Headless) HearMyself(samples, breath / (float)VoiceRate);
            SendChat(words, (samples.Length + breath) / (float)VoiceRate, part);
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
            _aheadAt[from] = Time.unscaledTime;
            if (list.Count > 8) list.RemoveAt(0);
            Debug.Log($"[Talk] {from} is about to say \"{text}\"; heard here at {level:0.00}");
            AiHeard(from, text, true);
            return true;
        }

        /// <summary>part: 0 a whole line; 1 a sentence of a line with more to come; 2 the last of such a line.</summary>
        void SendChat(string text, float voicedSeconds, byte part = 0)
        {
            if (!InRoom) return;
            _w.Reset();
            _w.Put(MsgChat);
            _w.Put(text, 300);
            _w.Put(voicedSeconds);
            _w.Put(part);
            _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered);
        }

        float _hearFreeAt;      // when what I am hearing of my own voice ends

        void HearMyself(float[] samples, float after = 0f) => StartCoroutine(HearMyselfRoutine(samples, after));

        /// <summary>My own typed voice, as the others get it: one sentence after another, never two at once.</summary>
        System.Collections.IEnumerator HearMyselfRoutine(float[] samples, float after)
        {
            float start = Mathf.Max(Time.unscaledTime, _hearFreeAt) + after;
            _hearFreeAt = start + samples.Length / (float)VoiceRate;
            while (Time.unscaledTime < start) yield return null;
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
            byte part = r.AvailableBytes >= 1 ? r.GetByte() : (byte)0;      // (a sentence of a line: see SendChat)
            // words go as far as sound does: not heard, not shown; only just heard, shown small
            float level = _players.TryGetValue(from, out var speaker) && speaker != null ? HearingOf(speaker.HeadAnchor.position) : 1f;
            // on a phone call with them their voice is in my ear, wherever they are: so are their words
            if (Together.Phone.PhoneHub.Instance != null && _names.TryGetValue(from, out var onPhone) && Together.Phone.PhoneHub.Instance.InCallWith(onPhone)) level = 1f;
            if (level >= Together.Media.Hearing.Faint && !Headless)
            {
                bool faint = level < Together.Media.Hearing.Clear;
                Say($"{(_names.TryGetValue(from, out var who) ? who : "Player")}: {text}", faint);
                // said aloud: a word at a time, in step with the voice (a later sentence of a line starts with a breath)
                bool later = part != 0 && _partsOf.TryGetValue(from, out var had) && had.Length > 0;
                if (voiced > 0) SpeechOf(from)?.SayTimed(text, voiced - (later ? Breath : 0f), faint, later ? Breath : 0f);
                else SpeechOf(from)?.Say(text, faint);
            }
            // (heard here until it is over; after a sentence with more to come, a while longer: the next is still being made)
            if (voiced > 0 && level >= Together.Media.Hearing.Faint) _heardUntil[from] = Time.unscaledTime + voiced + (part == 1 ? 6f : 0.7f);
            if (voiced > 0)      // their voice is about to say this line: don't caption it a second time
                _typedVoiceUntil[from] = Time.unscaledTime + voiced + 1.5f;
            Debug.Log($"[Talk] {from} typed \"{text}\"{(voiced > 0 ? $" (voiced, {voiced:0.0}s)" : "")}; heard here at {level:0.00}{(level < Together.Media.Hearing.Faint ? " (not heard: not shown)" : level < Together.Media.Hearing.Clear ? " (faint)" : "")}");
            // People read and hear a line sentence by sentence; a companion is given it whole, once, with its last one
            // (answering the first sentence of three would be answering half a thought)
            if (part != 0)
            {
                if (!_partsOf.TryGetValue(from, out var sofar)) _partsOf[from] = sofar = new System.Text.StringBuilder();
                if (sofar.Length > 0) sofar.Append(' ');
                sofar.Append(text);
                if (part == 1) return;
                text = sofar.ToString();
                _partsOf.Remove(from);
            }
            string plain = OneSpaced(text);
            if (!_ahead.TryGetValue(from, out var known) || known.RemoveAll(k => OneSpaced(k) == plain) == 0) AiHeard(from, text, true);      // (she has it already)
            Spoke?.Invoke(from, text, true);
        }

        static string OneSpaced(string s) => System.Text.RegularExpressions.Regex.Replace(s ?? "", @"\s+", " ").Trim();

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
