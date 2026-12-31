using System;
using Together.Net;
using UnityEngine;

namespace Together.Media
{
    /// <summary>The radio on my phone (asked for on 2026-12-21: "tune into a radio station via my phone via an app and that makes
    /// a personal background noise for me that blocks out all other radios"). Only I hear it: it plays in my ears, not
    /// in the world, and nobody else's game is told. While it plays, every radio in the world is silent for me (the
    /// others still hear them). Tuned from the phone's Radio app.</summary>
    public class PocketRadio : MonoBehaviour
    {
        static PocketRadio _i;
        AudioSource _audio;
        RadioStream _stream;
        float _in;

        /// <summary>The station it is on (null: off).</summary>
        public static string Url { get; private set; }
        public static string Station { get; private set; }
        public static bool On => Url != null;
        /// <summary>How loud I have it (0..1).</summary>
        public static float Level { get; private set; } = 0.6f;
        /// <summary>How much of the world's radios I hear: all of them, or (mine playing) none. Eased, so they fade.</summary>
        public static float OthersGain { get; private set; } = 1f;
        /// <summary>Seconds of sound that have come in from the station since it was tuned.</summary>
        public static double Received => _i != null && _i._stream != null ? _i._stream.Received / (double)Ffmpeg.Rate : 0;
        public static string Status => !On ? "Off" : !Ffmpeg.Available ? "This computer has no player for radio streams" : Received < 0.5 ? "Tuning in…" : "Playing";

        static PocketRadio Ensure()
        {
            if (_i != null) return _i;
            var go = new GameObject("Pocket radio");
            DontDestroyOnLoad(go);
            _i = go.AddComponent<PocketRadio>();
            _i._audio = go.AddComponent<AudioSource>(); Together.World.DeepEcho.Dry(_i._audio);
            _i._audio.spatialBlend = 0f;      // in my ears, not at a place in the world
            _i._audio.loop = true; _i._audio.dopplerLevel = 0; _i._audio.playOnAwake = false;
            _i._audio.clip = AudioClip.Create("pocket radio", Ffmpeg.Rate * 10, 2, Ffmpeg.Rate, true, _i.ReadSound);
            return _i;
        }

        /// <summary>Tunes it (a null address: off).</summary>
        public static void Tune(string name, string url)
        {
            if (string.IsNullOrWhiteSpace(url)) url = null;
            if (url == Url) return;
            var r = Ensure();
            r._stream?.Dispose(); r._stream = null; r._in = 0f;
            Url = url; Station = url != null ? name : null;
            if (url != null && Ffmpeg.Available && !NetGame.Headless) { r._stream = new RadioStream(url); r._audio.Play(); }
            else r._audio.Stop();
            Debug.Log(url != null ? $"[Radio] my own radio: {name}" : "[Radio] my own radio: off");
        }

        public static void SetLevel(float level) { Level = Mathf.Clamp01(level); }

        void Update()
        {
            using var tookHere = Hitches.Took("sounds");
            float dt = Time.unscaledDeltaTime;
            OthersGain = Mathf.MoveTowards(OthersGain, On ? 0f : 1f, dt * 2.5f);
            _in = Mathf.MoveTowards(_in, On ? 1f : 0f, dt * 2f);
            _audio.volume = Level * UI.Settings.Volume * _in;
        }

        void ReadSound(float[] data)
        {
            var s = _stream;
            if (s == null) { Array.Clear(data, 0, data.Length); return; }
            s.Read(data);
        }

        void OnDestroy() { _stream?.Dispose(); if (_i == this) { _i = null; Url = Station = null; OthersGain = 1f; } }
    }
}
