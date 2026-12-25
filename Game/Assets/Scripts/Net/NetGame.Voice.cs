using System;
using System.Collections.Generic;
using LiteNetLib;
using LiteNetLib.Utils;
using UnityEngine;
using UnityEngine.InputSystem;
using UniVRM10;

namespace Together.Net
{
    /// <summary>
    /// Proximity voice. Your microphone is sent to the others in small frames; each player's voice comes out of their
    /// avatar's head in 3D, so people nearby are loud and people in another room are faint. Hold V to talk, or switch
    /// to open microphone in the session panel. Speaking also moves the avatar's mouth.
    /// </summary>
    public partial class NetGame
    {
        const byte MsgVoice = 11;
        const int VoiceRate = 16000, FrameSamples = 320;      // 20 ms frames

        public bool openMic;
        public float micGate = 0.012f;                        // quieter than this is treated as silence on open mic

        AudioClip _mic;
        string _micDevice;
        int _micRead;
        ushort _voiceSeq;
        bool _voiceTone;
        float _tonePhase, _toneClock;
        readonly float[] _frame = new float[FrameSamples];
        readonly Dictionary<byte, VoiceOut> _voices = new Dictionary<byte, VoiceOut>();
        float _myLevel;

        public bool Talking { get; private set; }
        /// <summary>Every 20 ms of microphone sound, whether or not it is being sent (voice notes record from this).</summary>
        public static event Action<float[]> MicFrame;
        /// <summary>While MicFrame is told: is this piece being said to the others (and not only heard by the microphone)?</summary>
        public static bool MicSaid { get; private set; }

        void VoiceStart()
        {
            _voiceTone = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-voicetone") >= 0;
            openMic = PlayerPrefs.GetInt("tg.openmic", 0) == 1;
            if (Headless) return;      // an AI's copy never opens this computer's microphone
            if (_voiceTone || Microphone.devices.Length == 0) return;
            try
            {
                _micDevice = Microphone.devices[0];
                _mic = Microphone.Start(_micDevice, true, 1, VoiceRate);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Voice] microphone not available: " + e.Message);
                _mic = null;
            }
        }

        void VoiceStop()
        {
            if (_mic != null && _micDevice != null) Microphone.End(_micDevice);
            _mic = null;
        }

        void VoiceUpdate()
        {
            bool key = Together.Player.Controls.HeldEvenInMenu("talk") && !Together.Console.HasKeys && !_typing && !_menu;
            Talking = false;

            if (SendTypedVoice()) { }       // my typed line, spoken, goes out first
            else if (_voiceTone)        // a test tone in place of a microphone
            {
                _toneClock += Time.unscaledDeltaTime;
                while (_toneClock >= 0.02f)
                {
                    _toneClock -= 0.02f;
                    for (int i = 0; i < FrameSamples; i++)
                    {
                        _frame[i] = Mathf.Sin(_tonePhase) * 0.4f;
                        _tonePhase += 2 * Mathf.PI * 440f / VoiceRate;
                    }
                    SendVoiceFrame();
                }
            }
            else if (_mic != null)
            {
                int pos = Microphone.GetPosition(_micDevice);
                int available = (pos - _micRead + _mic.samples) % _mic.samples;
                while (available >= FrameSamples)
                {
                    _mic.GetData(_frame, _micRead);
                    _micRead = (_micRead + FrameSamples) % _mic.samples;
                    available -= FrameSamples;
                    float sum = 0;
                    for (int i = 0; i < FrameSamples; i++) sum += _frame[i] * _frame[i];
                    float rms = Mathf.Sqrt(sum / FrameSamples);
                    // on a phone call the microphone is open (unless the call is muted)
                    var phone = Together.Phone.PhoneHub.Instance;
                    bool onCall = phone != null && phone.InCall && !phone.Call.muted;
                    MicSaid = key || ((openMic || onCall) && rms > micGate);
                    MicFrame?.Invoke(_frame);
                    if (MicSaid) SendVoiceFrame();
                    else _myLevel = Mathf.Lerp(_myLevel, 0, 0.3f);
                }
            }

            // my own mouth moves when I talk
            if (_myBody != null && _myBody.Vrm != null && _myBody.Vrm.Runtime != null)
                _myBody.Mouth(_myLevel * 9f);
        }

        void SendVoiceFrame()
        {
            if (IAmMuted) return;      // (the host has muted me: nothing of my voice goes out)
            float sum = 0;
            for (int i = 0; i < FrameSamples; i++) sum += _frame[i] * _frame[i];
            _myLevel = Mathf.Lerp(_myLevel, Mathf.Sqrt(sum / FrameSamples), 0.5f);
            Talking = true;
            if (!InRoom) return;
            _w.Reset();
            _w.Put(MsgVoice);
            _w.Put(_voiceSeq++);
            for (int i = 0; i < FrameSamples; i++) _w.Put(MuLaw.Encode(_frame[i]));
            _client.SendToOthers(_w, DeliveryMethod.Unreliable, 2);
        }

        bool VoiceData(byte type, byte from, NetDataReader r)
        {
            if (type != MsgVoice) return false;
            if (r.AvailableBytes < 2 + FrameSamples) return true;
            ushort seq = r.GetUShort();
            if (!_players.TryGetValue(from, out var p) || p == null) return true;
            if (!_voices.TryGetValue(from, out var v) || v == null)
            {
                v = p.gameObject.AddComponent<VoiceOut>();
                v.Setup(VoiceRate, p.body != null ? p.body.EyeHeight : 1.42f);
                _voices[from] = v;
            }
            HeardFrame(from, v.Push(seq, r));
            return true;
        }

        void VoiceForget(byte id) => _voices.Remove(id);

        /// <summary>How loud each other player is right now (0 to about 0.5), for the test log and mouth movement.</summary>
        string VoiceLevels()
        {
            var parts = new List<string>();
            foreach (var kv in _voices)
                if (kv.Value != null) parts.Add($"{kv.Key}:{kv.Value.TakePeak():0.00}");
            return string.Join(",", parts);
        }
    }

    /// <summary>Telephone-style 8-bit companding: half the size of raw audio and plenty for speech.</summary>
    public static class MuLaw
    {
        const float Mu = 255f;

        public static byte Encode(float sample)
        {
            sample = Mathf.Clamp(sample, -1f, 1f);
            float mag = Mathf.Log(1f + Mu * Mathf.Abs(sample)) / Mathf.Log(1f + Mu);
            return (byte)Mathf.Clamp(Mathf.RoundToInt((Mathf.Sign(sample) * mag * 0.5f + 0.5f) * 255f), 0, 255);
        }

        public static float Decode(byte b)
        {
            float y = (b / 255f - 0.5f) * 2f;
            return Mathf.Sign(y) * (Mathf.Pow(1f + Mu, Mathf.Abs(y)) - 1f) / Mu;
        }
    }
}
