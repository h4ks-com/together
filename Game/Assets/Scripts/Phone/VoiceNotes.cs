using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Together.Phone
{
    /// <summary>
    /// Recording a voice note. The microphone is already open for voice chat (a device can only be opened once), so this
    /// listens to the same 20 ms pieces of sound the voice chat reads, and keeps them while recording. Up to two minutes.
    /// </summary>
    public static class VoiceNotes
    {
        public const int Rate = 16000;
        static List<float> _samples;
        static float _started;

        public static bool Recording => _samples != null;
        public static float Seconds => _samples == null ? 0 : _samples.Count / (float)Rate;

        public static void Start()
        {
            if (_samples != null) return;
            _samples = new List<float>(Rate * 30);
            _started = Time.unscaledTime;
            Net.NetGame.MicFrame += OnFrame;
        }

        static void OnFrame(float[] frame)
        {
            if (_samples == null) return;
            if (_samples.Count < Rate * 120) _samples.AddRange(frame);
        }

        public static (byte[] wav, float seconds) Stop()
        {
            Net.NetGame.MicFrame -= OnFrame;
            var s = _samples;
            _samples = null;
            if (s == null || s.Count < Rate / 3) return (null, 0);      // under a third of a second: nothing said
            return (Wav(s.ToArray(), Rate), s.Count / (float)Rate);
        }

        public static void Cancel() { Net.NetGame.MicFrame -= OnFrame; _samples = null; }

        /// <summary>16-bit mono WAV.</summary>
        public static byte[] Wav(float[] samples, int rate)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                int bytes = samples.Length * 2;
                w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + bytes); w.Write(new[] { 'W', 'A', 'V', 'E' });
                w.Write(new[] { 'f', 'm', 't', ' ' }); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(bytes);
                foreach (var f in samples) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(f * 32767f), -32768, 32767));
                return ms.ToArray();
            }
        }
    }
}
