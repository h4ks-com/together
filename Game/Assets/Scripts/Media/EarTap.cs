using System.Collections.Concurrent;
using System.IO;
using System.Text;
using UnityEngine;

namespace Together.Media
{
    /// <summary>Keeps what this player hears, for the sound of a video being filmed (it sits where the ears are, and
    /// writes 16-bit WAV).</summary>
    public class EarTap : MonoBehaviour
    {
        readonly ConcurrentQueue<byte[]> _pieces = new ConcurrentQueue<byte[]>();
        volatile bool _on;
        volatile int _channels;
        FileStream _file;
        int _rate;

        public static EarTap Begin(string file)
        {
            var ear = FindFirstObjectByType<AudioListener>();
            if (ear == null) return null;
            var t = ear.gameObject.AddComponent<EarTap>();
            t._rate = AudioSettings.outputSampleRate;
            t._file = new FileStream(file, FileMode.Create);
            t._file.Write(new byte[44], 0, 44);
            t._on = true;
            return t;
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (!_on) return;
            _channels = channels;
            var b = new byte[data.Length * 2];
            for (int i = 0; i < data.Length; i++)
            {
                float f = data[i];
                int v = (int)((f > 1f ? 1f : f < -1f ? -1f : f) * 32767f);
                b[2 * i] = (byte)v; b[2 * i + 1] = (byte)(v >> 8);
            }
            _pieces.Enqueue(b);
        }

        void Update() => Drain();
        void Drain() { while (_file != null && _pieces.TryDequeue(out var b)) _file.Write(b, 0, b.Length); }

        /// <summary>Stops, and finishes the file. False if nothing was heard at all.</summary>
        public bool End()
        {
            _on = false;
            Drain();
            if (_file == null) return false;
            int bytes = (int)(_file.Length - 44), ch = Mathf.Max(1, _channels);
            _file.Position = 0;
            var w = new BinaryWriter(_file);
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)ch); w.Write(_rate); w.Write(_rate * ch * 2); w.Write((short)(ch * 2)); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            w.Flush(); _file.Dispose(); _file = null;
            Destroy(this);
            return bytes > 0;
        }

        void OnDestroy() { _on = false; _file?.Dispose(); _file = null; }
    }
}
