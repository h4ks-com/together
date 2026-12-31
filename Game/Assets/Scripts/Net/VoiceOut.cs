using System.Collections.Generic;
using LiteNetLib.Utils;
using UnityEngine;
using UniVRM10;

namespace Together.Net
{
    /// <summary>
    /// One other player's voice, played from where their head is. Received audio is written into a short looping clip
    /// just ahead of the point being played (about a tenth of a second), so nothing is dropped and the delay stays
    /// small. What has been played is wiped behind the play point so it can never repeat.
    /// </summary>
    public class VoiceOut : MonoBehaviour
    {
        public float Level { get; private set; }
        /// <summary>Loudest it has been since this was last read (for the test log).</summary>
        public float TakePeak() { float p = _peak; _peak = 0; return p; }
        float _peak;

        readonly List<float> _incoming = new List<float>();
        readonly Together.Media.Leveller _leveller = new Together.Media.Leveller();
        AudioSource _source;
        AudioClip _clip;
        int _size, _lead, _writePos, _lastPlay, _ahead;      // _ahead = samples written and not yet played
        bool _active;
        float _level;
        RemotePlayer _player;

        public void Setup(int rate, float headHeight)
        {
            _player = GetComponent<RemotePlayer>();
            var holder = new GameObject("Voice");
            holder.transform.SetParent(transform, false);
            holder.transform.localPosition = new Vector3(0, headHeight, 0);
            _size = rate * 4;
            _lead = rate / 8;                                  // 125 ms cushion against network jitter
            _clip = AudioClip.Create("voice", _size, 1, rate, false);
            _clip.SetData(new float[_size], 0);
            _source = holder.AddComponent<AudioSource>(); Together.World.DeepEcho.Dry(_source);
            _source.clip = _clip;
            _source.loop = true;
            _source.spatialBlend = 1f;                         // fully 3D: this is what makes it proximity voice
            Together.Media.Falloff.Music(_source);             // fades gently with distance, like the music
            _source.dopplerLevel = 0;
            if (_muffle == null) _muffle = _source.GetComponent<Together.Media.Muffle>();
            _source.volume = Together.UI.Settings.VoiceVolume * (_muffle != null ? _muffle.Gain : 1f);
            holder.AddComponent<Together.Media.Muffle>();      // walls and floors dampen voices too
            _source.Play();
        }

        /// <summary>Takes one received frame for playing; returns its samples (for captions).</summary>
        public float[] Push(ushort seq, NetDataReader r)
        {
            float sum = 0;
            var frame = new float[320];
            for (int i = 0; i < 320; i++)
            {
                float s = MuLaw.Decode(r.GetByte());
                frame[i] = s;
                sum += s * s;
            }
            var heard = (float[])frame.Clone();
            _leveller.Process(heard);                          // up to a steady, full speaking level
            _incoming.AddRange(heard);
            _lastFrameAt = Time.unscaledTime;
            _frames++;
            _level = Mathf.Sqrt(sum / 320f);
            _peak = Mathf.Max(_peak, _level);
            return frame;
        }

        void Write(int at, float[] data)
        {
            at %= _size;
            int first = Mathf.Min(data.Length, _size - at);
            if (first == data.Length) { _clip.SetData(data, at); return; }
            var a = new float[first];
            var b = new float[data.Length - first];
            System.Array.Copy(data, 0, a, 0, first);
            System.Array.Copy(data, first, b, 0, b.Length);
            _clip.SetData(a, at);
            _clip.SetData(b, 0);
        }

        Together.Media.Muffle _muffle;
        float _lastFrameAt;
        int _frames, _gaps;

        void Update()
        {
            using var tookHere = Hitches.Took("voices");
            if (_source == null) return;
            if (_muffle == null) _muffle = _source.GetComponent<Together.Media.Muffle>();
            // on a phone call with them: their voice is in my ear, wherever they are
            var phone = Together.Phone.PhoneHub.Instance;
            bool onCall = phone != null && _player != null && phone.InCallWith(_player.playerName);
            _source.spatialBlend = onCall ? 0f : 1f;
            if (_muffle != null) _muffle.Bypass = onCall;
            _source.volume = Together.UI.Settings.VoiceVolume * (onCall ? 0.9f : (_muffle != null ? _muffle.Gain : 1f));
            int play = _source.timeSamples;
            int played = (play - _lastPlay + _size) % _size;
            if (played > 0)
            {
                Write(_lastPlay, new float[played]);           // wipe what has just been played
                _lastPlay = play;
                _ahead -= played;
                if (_ahead <= 0)
                {
                    _ahead = 0;
                    if (_active && Time.unscaledTime - _lastFrameAt < 0.25f) _gaps++;      // ran dry in the middle of speech
                    _active = false;
                }
            }

            if (_incoming.Count > 0)
            {
                if (!_active)
                {
                    // start a little ahead of the play point, once a couple of frames have arrived
                    if (_incoming.Count < 640) goto done;
                    _writePos = (play + _lead) % _size;
                    _ahead = _lead;
                    _active = true;
                }
                int room = _size - _lead - _ahead;             // never write round onto the play point
                int n = Mathf.Min(_incoming.Count, Mathf.Max(0, room));
                if (n > 0)
                {
                    var chunk = _incoming.GetRange(0, n).ToArray();
                    _incoming.RemoveRange(0, n);
                    Write(_writePos, chunk);
                    _writePos = (_writePos + n) % _size;
                    _ahead += n;
                }
            }
            done:
            if (_frames > 0 && Time.unscaledTime - _lastFrameAt > 1.5f)
            {
                Debug.Log($"[Voice] {(_player != null ? _player.playerName : "someone")} spoke for {_frames * 0.02f:0.0}s; the sound ran dry {_gaps} time{(_gaps == 1 ? "" : "s")} while they were speaking");
                _frames = 0; _gaps = 0;
            }
            Level = Mathf.Lerp(Level, _active ? _level : 0f, 1f - Mathf.Exp(-18f * Time.deltaTime));
            if (_player != null && _player.body != null && _player.body.Vrm != null && _player.body.Vrm.Runtime != null)
                _player.body.Mouth(Level * 9f);
        }
    }
}
