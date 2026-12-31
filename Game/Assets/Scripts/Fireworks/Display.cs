using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Fly;
using Together.Net;
using UnityEngine;

namespace Together.Fireworks
{
    /// <summary>
    /// Plays a show, the same for everybody in the room: whoever presses Go sends the show with its frames' stars, where its boxes stand and the
    /// moment it starts on the clock all games share; each game then works it out and draws it by itself. Somebody who comes in the middle gets it too
    /// and sees it from there on. Night comes over some forty seconds for it and goes again after.
    /// </summary>
    public sealed class Display : MonoBehaviour
    {
        /// <summary>What is playing, or null; the clock (Craft.Now) at its start; who started it.</summary>
        public static Show Playing { get; private set; } public static double Start { get; private set; } public static byte By { get; private set; }
        /// <summary>Seconds into it (below 0: the night is still coming).</summary>
        public static float Into => Playing == null ? 0f : (float)(Now - Start);
        public static event Action Changed;
        /// <summary>The clock all games share; or, for tests, one that goes picture by picture.</summary>
        public static double Now => TestNow ?? Craft.Now; public static double? TestNow;
        const float Coming = 42f, Going = 60f, Ahead = 5f;

        static Display _me; NetGame _net; static byte[] _sent; static string _head;
        static Vector3[] _at = Array.Empty<Vector3>(); static float[] _yaw = Array.Empty<float>(); static Dictionary<string, Stars> _pictures = new Dictionary<string, Stars>();
        static readonly List<Item> _next = new List<Item>(); static readonly List<(Task<List<Shot>> work, double zero, float bright)> _work = new List<(Task<List<Shot>>, double, float)>(); static readonly List<(Noise n, double zero)> _noise = new List<(Noise, double)>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void AheadOfBoot() => Together.GameScene.WhenIn(() => { if (_me != null) return; var g = new GameObject("Fireworks"); DontDestroyOnLoad(g); _me = g.AddComponent<Display>(); });

        // ------------------------------------------------------------------ starting and stopping

        /// <summary>Where a show's boxes stand: the placed things it names; one that isn't there is set beside the box it was started from.</summary>
        public static (Vector3 at, float yaw)[] Stand(Show s, Vector3 from, float yaw)
        {
            var r = new (Vector3, float)[Mathf.Max(1, s.boxes.Count)];
            for (int i = 0; i < r.Length; i++) { var k = i < s.boxes.Count ? s.boxes[i].key : null; if (!string.IsNullOrEmpty(k) && Placed.All.TryGetValue(k, out var p) && p != null) r[i] = (Mouth(p.transform), p.transform.eulerAngles.y); else { var side = Quaternion.Euler(0, yaw, 0) * Vector3.right * (i < s.boxes.Count && s.boxes[i].aside != 0 ? s.boxes[i].aside : i == 0 ? 0 : (i % 2 == 1 ? 1 : -1) * 5f * ((i + 1) / 2)); r[i] = (from + side, yaw); } }
            return r;
        }
        public static Vector3 Mouth(Transform t) { var box = t.GetComponent<FireBox>(); if (box != null) return box.Position; var r = t.GetComponentInChildren<Renderer>(); return r != null ? new Vector3(r.bounds.center.x, r.bounds.max.y, r.bounds.center.z) : t.position + Vector3.up * 0.6f; }

        /// <summary>Where the running show's boxes stood at its start, and its pictures.</summary>
        public static IReadOnlyList<Vector3> Boxes => _at; public static Dictionary<string, Stars> Pictures => _pictures;
        /// <summary>Where one of its boxes will be in so many seconds: a box on a ship that sails (or that somebody carries off) takes its fireworks along.</summary>
        static Vector3 PlaceOf(int b, float ahead, ref float yaw)
        {
            var box = b < Playing.boxes.Count ? FireBox.ByKey(Playing.boxes[b].key) : null; if (box == null || !box.gameObject.activeInHierarchy) return _at[b]; var p = box.PositionAt(ahead); if ((p - _at[b]).sqrMagnitude < 0.09f) return _at[b]; yaw = box.Yaw; return p;
        }

        /// <summary>Go. from: where it is started (its first box, or whoever starts it). at: the clock at which second 0 falls (0: as soon as it is night).</summary>
        public static bool Go(Show s, Vector3 from, float yaw, double at = 0, Dictionary<string, Stars> with = null)
        {
            if (s == null || s.items.Count == 0) return false; if (Playing != null) Halt(true); Craft.Tick(); double now = Now; bool dark = IsNight(now) || Share(now) > 0.96f; if (at <= 0) at = now + (s.night && !dark ? Coming + 2 : 9);      // (the fuse burns down first)
            var stand = Stand(s, from, yaw); var pics = new Dictionary<string, Stars>(); foreach (var id in s.items.Where(i => !string.IsNullOrEmpty(i.frame)).Select(i => i.frame).Distinct().Take(400)) { var f = Library.FrameOf(id); if (f != null) pics[id] = f.Stars; else if (with != null && with.TryGetValue(id, out var had)) pics[id] = had; }
            var sent = s.Copy(); sent.id = s.id; sent.music = ""; var o = new JObject { ["show"] = JObject.FromObject(sent), ["at"] = new JArray(stand.SelectMany(x => new[] { x.at.x, x.at.y, x.at.z, x.yaw }).Select(v => (JToken)v)) };
            var m = new MemoryStream(); using (var z = new GZipStream(m, System.IO.Compression.CompressionLevel.Fastest, true)) { var w = new BinaryWriter(z); w.Write(o.ToString(Formatting.None)); w.Write(pics.Count); foreach (var p in pics) { var b = p.Value.Pack(); w.Write(p.Key); w.Write(b.Length); w.Write(b); } w.Flush(); }
            _sent = m.ToArray(); _head = new JObject { ["op"] = "go", ["start"] = at }.ToString(Formatting.None);
            var net = NetGame.Instance; if (net != null && net.InRoom) net.SendEnvelope(RelayProtocol.Everyone, "fireworks", _head, _sent, false, true);
            Begin(s, stand.Select(x => x.at).ToArray(), stand.Select(x => x.yaw).ToArray(), pics, at, (byte)(net != null && net.InRoom ? net.MyId : 0)); return true;
        }

        /// <summary>What plays is a practice: only I see it, and nobody else is told of it.</summary>
        public static bool Alone { get; private set; }
        /// <summary>For the studio: the show from its second "into" on, in the real sky, for me alone. Not while a show for everybody is on.</summary>
        public static bool Practice(Show s, Vector3 from, float yaw, float into)
        {
            if (s == null || s.items.Count == 0 || Playing != null && !Alone) return false; if (Playing != null) Halt(false); Craft.Tick(); double now = Now; bool dark = IsNight(now); var stand = Stand(s, from, yaw); var pics = new Dictionary<string, Stars>(); foreach (var id in s.items.Where(i => !string.IsNullOrEmpty(i.frame)).Select(i => i.frame).Distinct()) { var f = Library.FrameOf(id); if (f != null) pics[id] = f.Stars; }
            if (s.night) Want(true, now); _sent = null; var net = NetGame.Instance; Begin(s, stand.Select(x => x.at).ToArray(), stand.Select(x => x.yaw).ToArray(), pics, now + (s.night && !dark ? Coming + 2 : 4) - into, (byte)(net != null && net.InRoom ? net.MyId : 0)); Alone = true;
            // (the night comes from this moment on, wherever in the show it begins; what comes before that place is left out)
            _next.RemoveAll(i => i.at < into); return true;
        }

        /// <summary>Ends it for everybody: nothing more goes up, and what is up fades.</summary>
        public static void Halt(bool tell = true) { if (Playing == null) return; if (tell && !Alone) { var net = NetGame.Instance; if (net != null && net.InRoom) { string stop = new JObject { ["op"] = "stop", ["start"] = Start }.ToString(Formatting.None); net.SendEnvelope(RelayProtocol.Everyone, "fireworks", stop); net.SendEnvelope(RelayProtocol.Everyone, "fireworks", stop, null, false, true); } } End(true); }      // (and once more behind the show itself, which may still be on its way to somebody)

        static void Begin(Show s, Vector3[] at, float[] yaw, Dictionary<string, Stars> pics, double start, byte by)
        {
            Alone = false; _next.Clear(); _next.AddRange(s.items.OrderBy(i => i.at)); _work.Clear(); _noise.Clear(); _at = at; _yaw = yaw; _pictures = pics; Start = start; By = by; double now = Now; Playing = s; _due = Math.Min(start - 1, Math.Max(now, start - Coming - 2)); if (_due <= now) Want(s.night || _hold, _due); Debug.Log($"[Fireworks] {s.name}: {s.items.Count} things from {at.Length} boxes, {pics.Count} pictures, starting in {start - now:0} s, {s.Length:0} s long"); Changed?.Invoke();
        }
        static void End(bool now) { if (now) Sky.Clear(); _next.Clear(); _work.Clear(); _noise.Clear(); Playing = null; Want(_hold, Now); _sent = null; Changed?.Invoke(); }

        // ------------------------------------------------------------------ the night for it

        // (how much of the show's night there is, 0 to 1: it always goes on from what it is, so a show after a show, or one stopped halfway, never jumps)
        static bool _want, _hold; static float _k0; static double _t0, _due;
        static float Share(double now) { float to = _want ? 1 : 0, d = Mathf.Abs(to - _k0); return d < 0.001f ? to : Mathf.Lerp(_k0, to, S((now - _t0) / ((_want ? Coming : Going) * Mathf.Max(0.3f, d)))); }
        static void Want(bool on, double at) { if (_want == on) return; _k0 = Share(at); _t0 = at; _want = on; }
        /// <summary>The night there is for the fireworks is here (coming, held, or going): the people's own clock goes on by the hour meanwhile (NpcClock).</summary>
        public static bool OwnNight => _want || Share(Now) > 0f;
        /// <summary>Night for everybody without a show, or before one, until it is let go.</summary>
        public static bool Held => _hold;
        public static void Night(bool on) { Hold(on); var net = NetGame.Instance; if (net != null && net.InRoom) net.SendEnvelope(RelayProtocol.Everyone, "fireworks", on ? "{\"op\":\"night\"}" : "{\"op\":\"day\"}"); }
        static void Hold(bool on) { if (_hold == on) return; _hold = on; Want(on || Playing != null && Playing.night, Now); Changed?.Invoke(); }
        // (a look of the day that somebody holds, "day" say, would keep the night away: it is let go for as long as the show has its night, and held again after. Whoever sets the room's time of day does it for all)
        static string _heldWas; static World.MoodController _moods; float _lookAt;
        void LetGo()
        {
            if (Time.unscaledTime < _lookAt) return; _lookAt = Time.unscaledTime + 0.5f; if (!OwnNight && _heldWas == null) return; if (_moods == null) _moods = FindFirstObjectByType<World.MoodController>(); if (_moods == null || !_moods.keysEnabled) return;
            if (_want) { if (_moods.Held != null && _moods.Held != "night") { _heldWas = _moods.Held; _moods.Set("auto"); } }
            else if (_heldWas != null && !OwnNight) { string was = _heldWas; _heldWas = null; if (_moods.Held == null) _moods.Set(was); }
        }
        static float Real(double now) => (float)(now % 3600.0 / 60.0);
        static bool IsNight(double now) { float m = Real(now); return m >= World.DayCycle.NightFull && m < World.DayCycle.DawnFrom - 0.7f; }
        static float S(double x) { float f = Mathf.Clamp01((float)x); return f * f * f * (f * (f * 6 - 15) + 10); }
        /// <summary>The minute of the day there is while a show wants its night (DayCycle.Minute asks this): the evening runs on quickly and smoothly, or the
        /// morning is held back; afterwards it goes on to the hour it really is.</summary>
        public static float Minute(float real)
        {
            const float Deep = 49.5f; if (!_want && _k0 <= 0f) return real; float k = Share(Now); if (k <= 0f) return real; float m = real < 12f ? real + 60f : real; return Mathf.Repeat(Mathf.Lerp(m, Deep, k), 60f);
        }

        // ------------------------------------------------------------------ every frame

        void Update()
        {
            if (_net == null && NetGame.Instance != null) { _net = NetGame.Instance; _net.EnvelopeReceived += Got; _net.PlayerJoined += (id, _) => { if (_hold && _net.IsHost) _net.SendEnvelope(id, "fireworks", "{\"op\":\"night\"}"); if (Playing != null && _sent != null && By == _net.MyId) _net.SendEnvelope(id, "fireworks", _head, _sent, false, true); }; }
            LetGo(); if (Playing == null && _work.Count == 0 && _noise.Count == 0) return; Craft.Tick(); double now = Now;
            if (Playing != null)
            {
                float t = (float)(now - Start); var s = Playing; if (s.night && !_want && now >= _due) Want(true, now);
                while (_next.Count > 0 && _next[0].at < t + Ahead)
                {
                    var i = _next[0]; _next.RemoveAt(0); if (i.at + Kinds.Lasts(i) < t) continue; int b = Mathf.Clamp(i.box, 0, _at.Length - 1); Stars pic = null, was = null; if (!string.IsNullOrEmpty(i.frame)) _pictures.TryGetValue(i.frame, out pic);
                    // (a picture the next one glides out of hands its stars over: it goes out in its place exactly as the next comes up there)
                    var mine = s.Told(i); if (mine.from != null) _pictures.TryGetValue(mine.from.frame, out was);
                    float y = _yaw[b]; var at = PlaceOf(b, i.at - t, ref y); if (Headless) continue; _work.Add((Task.Run(() => { var made = Kinds.Make(mine, at, y, pic, was); foreach (var x in made) foreach (var u in x.bursts) u.Work(); return made; }), Start, Mathf.Clamp(s.bright, 0.3f, 1f)));
                }
                if (_next.Count == 0 && t > s.Length + 1f) End(false);
            }
            int put = 0;
            for (int i = 0; i < _work.Count; i++)
            {
                var (w, zero, bright) = _work[i]; if (!w.IsCompleted) continue; if (w.IsFaulted) { Debug.LogException(w.Exception); _work.RemoveAt(i--); continue; }
                // (a few a frame go up to the graphics card, the soonest first; the rest wait for the next)
                var all = w.Result; bool left = false; foreach (var x in all) { foreach (var n in x.noises) _noise.Add((n, zero)); x.noises.Clear(); while (x.bursts.Count > 0) { if (put >= 3) { left = true; break; } var b = x.bursts[0]; x.bursts.RemoveAt(0); if (zero + b.start + b.Life > now) { Sky.Put(b, zero, bright); put++; } } if (left) break; }
                if (!left) _work.RemoveAt(i--);
            }
            for (int i = _noise.Count - 1; i >= 0; i--) { var (n, zero) = _noise[i]; var cam = Camera.main; float late = cam != null ? Vector3.Distance(cam.transform.position, n.at) / 340f : 0f; double due = zero + n.start + late; if (now < due) continue; _noise.RemoveAt(i); if (now < due + 0.5) { FireTest.Heard?.Invoke(n); FireSounds.Play(n); } }
        }
        static bool Headless => NetGame.Headless || Application.isBatchMode && !Sky.Drawn;

        void Got(byte from, string kind, string header, byte[] data)
        {
            if (kind != "fireworks" || _net != null && _net.InRoom && from == _net.MyId) return;
            try
            {
                var h = JObject.Parse(header); if ((string)h["op"] == "stop") { if (Playing != null && (h["start"] == null || Math.Abs((double)h["start"] - Start) < 0.5)) End(true); return; } if ((string)h["op"] == "night" || (string)h["op"] == "day") { Hold((string)h["op"] == "night"); return; } if ((string)h["op"] != "go" || data == null || data.Length > 20000000) return;
                using var z = new GZipStream(new MemoryStream(data), CompressionMode.Decompress); var r = new BinaryReader(new Whole(z, 24000000)); var o = JObject.Parse(r.ReadString()); var s = o["show"].ToObject<Show>(); if (s.items == null || s.items.Count > 4000 || s.boxes == null) return; var f = ((JArray)o["at"]).Select(x => (float)x).ToArray(); int nb = f.Length / 4; if (nb < 1 || nb > 200) return;
                var pics = new Dictionary<string, Stars>(); int n = r.ReadInt32(); if (n < 0 || n > 400) return; for (int i = 0; i < n; i++) { var id = r.ReadString(); int len = r.ReadInt32(); if (len < 0 || len > 3 + Stars.Most * 8) return; pics[id] = Stars.Unpack(r.ReadBytes(len)); }
                double start = (double)h["start"]; if (Math.Abs(start - Now) > 7200) return; if (Playing != null) End(true);
                Begin(s, Enumerable.Range(0, nb).Select(i => new Vector3(f[i * 4], f[i * 4 + 1], f[i * 4 + 2])).ToArray(), Enumerable.Range(0, nb).Select(i => f[i * 4 + 3]).ToArray(), pics, start, from);
            }
            catch (Exception e) { Debug.LogWarning($"[Fireworks] a show from {from} would not open: {e.Message}"); }
        }

        /// <summary>For tests: the running show as another game in the room gets it. How many bytes went over.</summary>
        internal static int TestHear() { var d = _sent; if (d == null || _me == null) return 0; _me.Got(200, "fireworks", _head, d); return d.Length; }
        /// <summary>No more than so much is read, however much somebody packed.</summary>
        sealed class Whole : Stream
        {
            readonly Stream _s; long _left; public Whole(Stream s, long most) { _s = s; _left = most; }
            public override int Read(byte[] b, int o, int c) { int n = _s.Read(b, o, (int)Math.Min(c, Math.Max(0, _left))); _left -= n; return n; }
            public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false; public override long Length => throw new NotSupportedException(); public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public override void Flush() { } public override long Seek(long o, SeekOrigin s) => throw new NotSupportedException(); public override void SetLength(long v) => throw new NotSupportedException(); public override void Write(byte[] b, int o, int c) => throw new NotSupportedException();
        }
    }
}
