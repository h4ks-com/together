using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using Together.Player;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Together.Media
{
    /// <summary>
    /// A radio in the house. Press Use on it to switch to the next station on the host's list (and, after the last one,
    /// off). Looking at it, the mouse wheel or + and - turn it up or down (or the phone's Music app, standing near it). Everyone hears the same station from it, in 3D; each player's game fetches the station's stream itself.
    /// </summary>
    public class Radio : MonoBehaviour, IUsable
    {
        public static readonly List<Radio> All = new List<Radio>();

        [Tooltip("What players call it (shown when it changes station).")]
        public string label = "Radio";

        public int Station { get; private set; } = -1;
        public int Index => All.IndexOf(this);
        /// <summary>How loud it's turned up (0..1), the same for everyone; anyone next to it can change it.</summary>
        public float Level { get; private set; } = 0.6f;

        AudioSource _audio;
        RadioStream _stream;
        TextMesh _sign;
        float _signUntil;
        Vector3 _signFrom;

        void Awake()
        {
            All.Add(this);
            All.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            var holder = new GameObject("Radio sound");
            holder.transform.SetParent(transform, false);
            holder.transform.localPosition = new Vector3(0, 0.15f, 0);
            _audio = holder.AddComponent<AudioSource>(); Together.World.DeepEcho.Dry(_audio);
            _audio.spatialBlend = 1f;
            Falloff.Music(_audio);      // a fair level up close, carrying gently across the house
            _audio.dopplerLevel = 0;
            _audio.loop = true;
            holder.AddComponent<Muffle>();      // walls and floors dampen it
            _audio.clip = AudioClip.Create("radio", Ffmpeg.Rate * 10, 2, Ffmpeg.Rate, true, ReadSound);

            var signGo = new GameObject("Station sign");
            signGo.transform.SetParent(transform, false);
            _sign = signGo.AddComponent<TextMesh>();
            _sign.anchor = TextAnchor.MiddleCenter;
            _sign.alignment = TextAlignment.Center;
            _sign.fontSize = 64;
            _sign.characterSize = 0.012f;
            var font = Resources.Load<Font>("Fredoka") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _sign.font = font;
            signGo.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            signGo.SetActive(false);
        }

        void OnDestroy()
        {
            All.Remove(this);
            _stream?.Dispose();
        }

        public void Use(FirstPersonController by) => Net.NetGame.Instance?.RequestNextStation(this);

        /// <summary>Its volume, as the host's game says (shown on its sign when someone turns it).</summary>
        /// <summary>The address of the station it's on (null when off): what the house remembers it by.</summary>
        public string Url { get; private set; }
        /// <summary>What the house remembers a radio by: where it is built, or its name for the house's own radios.</summary>
        public string SaveKey { get { var p = GetComponentInParent<Together.Build.Placed>(); return p != null && !string.IsNullOrEmpty(p.key) ? p.key : name; } }

        /// <summary>What each radio was left on when the house was last saved (the host's, or mine alone).</summary>
        public static readonly Dictionary<string, (string url, float level)> Saved = new Dictionary<string, (string, float)>();

        System.Collections.IEnumerator Start()
        {
            // once the game is up: back to the volume it was left at. (Every radio starts switched off, whatever it was
            // playing when the world was last left.)
            for (float t = 0; t < 10f && Net.NetGame.Instance == null; t += Time.deltaTime) yield return null;
            yield return new WaitForSeconds(1.5f);
            ApplySaved();
        }

        public void ApplySaved()
        {
            var net = Net.NetGame.Instance;
            if (net == null || (net.InRoom && !net.IsHost)) return;      // a guest hears what the host's radios are doing
            if (!Saved.TryGetValue(SaveKey, out var was)) return;
            if (Mathf.Abs(was.level - Level) > 0.001f) net.RequestRadioLevel(this, was.level);
        }

        public void SetLevel(float level, bool show)
        {
            Level = Mathf.Clamp01(level);
            Together.Games.GamesHub.SaveSoon();
            if (show) ShowSign($"Volume {Mathf.RoundToInt(Level * 100)}%");
            Together.Phone.PhoneHub.Instance?.Changed();
        }

        /// <summary>Close enough to turn it up or down: within a few metres, or in the same room.</summary>
        public bool Near(Vector3 p)
        {
            var at = transform.position + Vector3.up * 0.2f;
            if ((at - p).sqrMagnitude < 4.5f * 4.5f) return true;
            var room = Together.Build.HousePlan.At(at);
            return room != null && room == Together.Build.HousePlan.At(p + Vector3.up * 0.5f);
        }

        /// <summary>Whether this spot is near enough to a TV to turn it up or down (within a few metres or in its room).</summary>
        public static bool NearATv(Vector3 p)
        {
            var room = Together.Build.HousePlan.At(p + Vector3.up * 0.5f);
            foreach (var tv in TvScreen.All)
            {
                if (tv == null) continue;
                if ((tv.transform.position - p).sqrMagnitude < 4.5f * 4.5f) return true;
                if (room != null && room == Together.Build.HousePlan.At(tv.transform.position)) return true;
            }
            return false;
        }

        /// <summary>The player this game belongs to (the AI's own body, in her game).</summary>
        public static FirstPersonController LocalPlayer()
        {
            if (_me != null) return _me;
            // in a companion's copy of the game the only player is her. That is remembered too: looking through everything
            // there is, for every tram and bicycle in every frame, brought her game down to one frame a second
            if (Time.unscaledTime < _anyUntil && _any != null) return _any;
            _any = null;
            foreach (var f in FindObjectsByType<FirstPersonController>(FindObjectsSortMode.None)) { _any = f; if (!f.aiDriven) { _me = f; return f; } }
            _anyUntil = Time.unscaledTime + 2f;
            return _any;
        }
        static FirstPersonController _any; static float _anyUntil;
        static FirstPersonController _me;
        static float _heldSince, _repeatAt;

        static float _nearAt;
        static string _nearWas = "";

        /// <summary>The phone's Music app lets me turn only the radios I'm near: tell it when that changes as I walk about.</summary>
        static void NearWatch()
        {
            if (Time.unscaledTime < _nearAt) return;
            _nearAt = Time.unscaledTime + 0.5f;
            var me = LocalPlayer();
            if (me == null) return;
            var sb = new System.Text.StringBuilder();
            foreach (var r in All) sb.Append(r.Near(me.transform.position) ? '1' : '0');
            sb.Append(NearATv(me.transform.position) ? 'T' : 't');
            var now = sb.ToString();
            if (now == _nearWas) return;
            _nearWas = now;
            Together.Phone.PhoneHub.Instance?.Changed();
        }

        /// <summary>Looking at a radio: the mouse wheel or + and - turn it up and down (E still changes the station).</summary>
        public static int WheelFrame = -9;
        /// <summary>For checking: how loud this radio is in my ears' mix right now (0: silent for me).</summary>
        public float HeardLevel => _audio != null ? _audio.volume : 0f;
        static void LookControls()
        {
            if (Net.NetGame.Headless) return;
            var me = LocalPlayer();
            if (me == null || me.aiDriven || me.inputCaptured || Together.Build.BuildMode.Active || Together.Phone.PhoneHub.KeyboardTaken) return;
            if (Cursor.lockState != CursorLockMode.Locked) return;
            if (Together.Games.Holder.Current != null) return;      // (the wheel picks a gun's paint colour)
            if (!me.LookingAt(out var hit)) return;
            var radio = hit.collider.GetComponentInParent<Radio>();
            var tv = radio != null ? null : hit.collider.GetComponentInParent<TvScreen>() ?? hit.collider.GetComponentInParent<Together.Build.Placed>()?.GetComponentInChildren<TvScreen>();
            if (radio == null && tv == null) return;
            WheelFrame = Time.frameCount;      // (the wheel is the radio's or the TV's while I look at one: it doesn't move my camera)
            float step = 0;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null)
            {
                float w = mouse.scroll.ReadValue().y;
                if (w > 0.1f) step = 0.05f; else if (w < -0.1f) step = -0.05f;
            }
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                bool up = kb.equalsKey.isPressed || kb.numpadPlusKey.isPressed, down = kb.minusKey.isPressed || kb.numpadMinusKey.isPressed;
                bool pressed = kb.equalsKey.wasPressedThisFrame || kb.numpadPlusKey.wasPressedThisFrame || kb.minusKey.wasPressedThisFrame || kb.numpadMinusKey.wasPressedThisFrame;
                if (pressed) { _heldSince = Time.unscaledTime; _repeatAt = Time.unscaledTime + 0.4f; step = up ? 0.05f : -0.05f; }
                else if ((up || down) && Time.unscaledTime >= _repeatAt) { _repeatAt = Time.unscaledTime + 0.12f; step = up ? 0.05f : -0.05f; }
            }
            var net = Net.NetGame.Instance;
            if (step == 0 || net == null) return;
            if (radio != null) net.RequestRadioLevel(radio, radio.Level + step);
            else
            {
                net.SetTvVolume(Mathf.Round((net.TvVolume + step) * 20f) / 20f, true);
                Together.Games.GamesHub.Hint($"TV volume {Mathf.RoundToInt(net.TvVolume * 100)}%", 1.5f);
            }
        }

        /// <summary>Tunes to a station (-1 = off). Called for everyone when anyone changes it.</summary>
        public void Tune(int station, string name, string url, bool announce)
        {
            if (station == Station && (_stream != null || station < 0)) return;
            Station = station;
            Url = station >= 0 ? url : null;
            Together.Games.GamesHub.SaveSoon();
            _stream?.Dispose();
            _stream = null;
            if (station >= 0 && !string.IsNullOrWhiteSpace(url) && Ffmpeg.Available && !Net.NetGame.Headless)
            {
                _stream = new RadioStream(url);
                _audio.Play();
            }
            else _audio.Stop();
            if (announce) ShowSign(station >= 0 ? name : "Off");
        }

        void ShowSign(string text)
        {
            _sign.text = text;
            _sign.color = new Color(1f, 0.86f, 0.95f, 1f);
            var top = GetComponentInChildren<Renderer>() != null ? GetComponentInChildren<Renderer>().bounds.max.y : transform.position.y + 0.3f;
            _signFrom = new Vector3(transform.position.x, top + 0.15f, transform.position.z);
            _sign.transform.position = _signFrom;
            _sign.gameObject.SetActive(true);
            _signUntil = Time.time + 3f;
        }

        float _logAt;

        Muffle _muffle;

        void Update()
        {
            using var tookHere = Hitches.Took("sounds");
            if (All.Count > 0 && All[0] == this) { LookControls(); NearWatch(); }
            if (_muffle == null) _muffle = _audio.GetComponent<Muffle>();
            _audio.volume = Level * UI.Settings.Volume * (_muffle != null ? _muffle.Gain : 1f) * PocketRadio.OthersGain;      // (my own radio playing: the world's are silent for me)      // (60% to start: a fair level standing next to it)
            if (_stream != null && Time.unscaledTime > _logAt)
            {
                _logAt = Time.unscaledTime + 5f;
                Debug.Log($"[Radio] {label}: station {Station}, {_stream.Received / (double)Ffmpeg.Rate:0.0} s of sound received, {_stream.Buffered / 2.0 / Ffmpeg.Rate:0.0} s waiting");
            }
            if (!_sign.gameObject.activeSelf) return;
            float left = _signUntil - Time.time;
            if (left <= 0) { _sign.gameObject.SetActive(false); return; }
            float t = 1f - left / 3f;
            _sign.transform.position = _signFrom + Vector3.up * (t * 0.25f);
            var c = _sign.color;
            c.a = Mathf.Clamp01(left / 0.8f);
            _sign.color = c;
            var cam = Camera.main;
            if (cam != null) _sign.transform.rotation = Quaternion.LookRotation(_sign.transform.position - cam.transform.position);
        }

        void ReadSound(float[] data)
        {
            var s = _stream;
            if (s == null) { Array.Clear(data, 0, data.Length); return; }
            s.Read(data);
        }
    }

    /// <summary>Plays an internet radio stream (MP3, AAC, Ogg, HLS; .m3u and .pls links are followed) into a sound
    /// buffer, reconnecting if the stream drops.</summary>
    public class RadioStream : IDisposable
    {
        readonly float[] _ring = new float[Ffmpeg.Rate * 2 * 6];
        int _write, _read, _count;
        bool _primed;
        readonly object _lock = new object();
        Process _p;
        volatile bool _stop;
        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };

        public RadioStream(string url)
        {
            new Thread(() => Run(url)) { IsBackground = true, Name = "radio" }.Start();
        }

        static string Resolve(string url)
        {
            var path = url.Split('?')[0].ToLowerInvariant();
            if (!(path.EndsWith(".pls") || path.EndsWith(".m3u"))) return url;
            try
            {
                var text = Http.GetStringAsync(url).Result;
                var m = Regex.Match(text, @"(https?://[^\s""]+)");
                return m.Success ? m.Groups[1].Value : url;
            }
            catch (Exception) { return url; }
        }

        void Run(string url)
        {
            url = Resolve(url);
            int failures = 0;
            while (!_stop && failures < 20)
            {
                try
                {
                    _p = Process.Start(new ProcessStartInfo
                    {
                        FileName = Ffmpeg.Path,
                        Arguments = $"-hide_banner -loglevel error -reconnect 1 -reconnect_streamed 1 -reconnect_delay_max 5 -i \"{url}\" -vn -f s16le -ar {Ffmpeg.Rate} -ac 2 pipe:1",
                        RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
                    });
                    _p.ErrorDataReceived += (s, e) => { if (!string.IsNullOrEmpty(e.Data)) Debug.Log("[Radio] ffmpeg: " + e.Data); };
                    _p.BeginErrorReadLine();
                    var s = _p.StandardOutput.BaseStream;
                    var buf = new byte[8192];
                    int n;
                    while (!_stop && (n = s.Read(buf, 0, buf.Length)) > 0)
                    {
                        failures = 0;
                        lock (_lock)
                        {
                            for (int i = 0; i + 1 < n; i += 2)
                            {
                                if (_count == _ring.Length) { _read = (_read + 1) % _ring.Length; _count--; }
                                _ring[_write] = (short)(buf[i] | (buf[i + 1] << 8)) / 32768f;
                                _write = (_write + 1) % _ring.Length;
                                _count++;
                            }
                            Received += n / 4;
                        }
                    }
                }
                catch (Exception e) { Debug.Log("[Radio] stream problem: " + e.Message); }
                Ffmpeg.Kill(_p);
                if (_stop) return;
                failures++;
                Thread.Sleep(2000);      // the station dropped: try again shortly
            }
        }

        public long Received;
        public int Buffered { get { lock (_lock) return _count; } }

        public void Read(float[] data)
        {
            lock (_lock)
            {
                if (!_primed && _count < Ffmpeg.Rate) { Array.Clear(data, 0, data.Length); return; }      // half a second buffered first
                _primed = true;
                for (int i = 0; i < data.Length; i++)
                {
                    if (_count == 0) { data[i] = 0; _primed = false; continue; }
                    data[i] = _ring[_read];
                    _read = (_read + 1) % _ring.Length;
                    _count--;
                }
            }
        }

        public void Dispose()
        {
            _stop = true;
            Ffmpeg.Kill(_p);
        }
    }
}
