using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Together.Media;
using Together.Net;
using Debug = UnityEngine.Debug;

namespace Together.Phone
{
    /// <summary>
    /// The phone's cameras. The back one looks where the phone points; the front one (selfies, video calls) looks back
    /// at whoever holds it, and shows their face (which their own first-person view otherwise hides). Photos are taken
    /// at full size; live pictures (the camera app's viewfinder, a video call, the TV) are made a few times a second only
    /// while something is watching; videos are recorded through the game's ffmpeg.
    /// </summary>
    public class PhoneCamera : MonoBehaviour
    {
        public enum Mode { Off, Rear, Selfie, Drone }      // (Drone: seen from my camera drone, Fly/Drone.cs)
        public const int PhoneLayer = 30;      // the phone itself: never in its own pictures (31 is the menu's preview layer, hidden from every other camera)

        static PhoneCamera _i;
        Camera _cam;
        RenderTexture _rt;
        readonly Dictionary<string, Mode> _users = new Dictionary<string, Mode>();
        Mode _mode = Mode.Off;

        // the latest picture for each live use (read by the streaming threads)
        static readonly Dictionary<string, byte[]> Latest = new Dictionary<string, byte[]>();
        static readonly Dictionary<string, DateTime> Watched = new Dictionary<string, DateTime>();
        float _liveClock;

        // recording
        Process _rec;
        string _recFile;
        float _recStart, _recClock;
        bool _recSelfie;

        static PhoneCamera I
        {
            get
            {
                if (_i != null) return _i;
                var go = new GameObject("Phone camera");
                DontDestroyOnLoad(go);
                return _i = go.AddComponent<PhoneCamera>();
            }
        }

        void Awake()
        {
            _cam = gameObject.AddComponent<Camera>();
            _cam.enabled = false;                 // drawn by hand, only when a picture is wanted
            _cam.fieldOfView = 62f;
            _cam.nearClipPlane = 0.02f;
            _cam.farClipPlane = 120f;
            _cam.cullingMask = Together.Avatars.AvatarBody.Mask(~(1 << PhoneLayer), false);      // (my whole body, head and all)
            _cam.clearFlags = CameraClearFlags.Skybox;
            _rt = new RenderTexture(960, 720, 24, RenderTextureFormat.ARGB32) { name = "phone camera" };
            _cam.targetTexture = _rt;
        }

        // ------------------------------------------------------------------ who needs the camera

        /// <summary>Asks for (or, with Off, lets go of) the camera for one use ("call", "live", "preview", "record").</summary>
        public static void Use(Mode mode, string user)
        {
            if (mode == Mode.Off) { if (_i != null) _i._users.Remove(user); }
            else I._users[user] = mode;
        }

        /// <summary>Lets go of one use, if it was this mode's.</summary>
        public static void Drop(Mode mode, string user) { if (_i != null && _i._users.TryGetValue(user, out var m) && m == mode) _i._users.Remove(user); }

        /// <summary>The camera in use is the drone's.</summary>
        public static bool FromDrone => _i != null && _i.Wanted() == Mode.Drone;

        Mode Wanted()
        {
            Mode m = Mode.Off;
            foreach (var kv in _users) if (kv.Value == Mode.Selfie) return Mode.Selfie; else if (kv.Value == Mode.Drone) m = Mode.Drone; else if (m == Mode.Off) m = kv.Value;
            return m;
        }

        // ------------------------------------------------------------------ where it looks from

        bool Aim(bool selfie)
        {
            var phone = PhoneDevice.Local != null ? PhoneDevice.Local.transform : null;
            var main = Camera.main;
            _cam.farClipPlane = 120f;
            if (!selfie && Wanted() == Mode.Drone && Together.Fly.Drone.Mine != null)
            {
                Together.Fly.Drone.Mine.Lens(out var lens, out var way);
                transform.SetPositionAndRotation(lens, way);
                _cam.farClipPlane = 5000f;      // (from up there you see a long way)
                return true;
            }
            if (phone != null && PhoneDevice.Local.Up)
            {
                // the phone's screen faces the holder (its -forward); the back camera looks the other way
                var t = phone;
                if (selfie)
                {
                    transform.position = t.position + t.up * 0.06f - t.forward * 0.01f;
                    var face = Net.NetGame.Instance != null && Net.NetGame.Instance.MyBody != null ? Net.NetGame.Instance.MyBody.EyesWorld : (main != null ? main.transform.position : t.position - t.forward);
                    transform.rotation = Quaternion.LookRotation(face - transform.position + Vector3.up * 0.02f, Vector3.up);
                }
                else
                {
                    transform.position = t.position + t.up * 0.06f + t.forward * 0.01f;
                    // the back camera looks where the holder looks (steadier than following the hand): the game's camera
                    // through their own eyes; with that camera behind their head, the way their face is turned
                    var holder = Radio.LocalPlayer();
                    transform.rotation = holder != null ? holder.LookFrame : main != null ? main.transform.rotation : t.rotation;
                }
                return true;
            }
            if (main == null) return false;
            // no phone in hand (an AI's game): from the eyes; a selfie from arm's length in front
            var eye = Net.NetGame.Instance != null && Net.NetGame.Instance.MyBody != null ? Net.NetGame.Instance.MyBody.EyesWorld : main.transform.position;
            var fwd = main.transform.forward; fwd.y = 0; fwd = fwd.sqrMagnitude < 1e-4f ? Vector3.forward : fwd.normalized;
            if (selfie)
            {
                transform.position = eye + fwd * 0.55f + Vector3.up * 0.06f;
                transform.rotation = Quaternion.LookRotation(eye - transform.position, Vector3.up);
            }
            else transform.SetPositionAndRotation(main.transform.position, main.transform.rotation);
            return true;
        }

        void Draw(bool selfie)
        {
            if (!Aim(selfie)) return;
            var body = Net.NetGame.Instance != null ? Net.NetGame.Instance.MyBody : null;
            if (selfie && body != null) body.HeadVisibleForNow(true);
            try { _cam.Render(); }
            finally { if (selfie && body != null) body.HeadVisibleForNow(false); }
        }

        static byte[] Grab(RenderTexture src, int w, int h, int quality)
        {
            var rt = RenderTexture.GetTemporary(w, h, 0);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            var jpg = tex.EncodeToJPG(quality);
            Destroy(tex);
            return jpg;
        }

        // ------------------------------------------------------------------ photos and frames

        /// <summary>Takes a photo now (back camera, or a selfie), full size, as JPEG.</summary>
        public static byte[] Photo(bool selfie)
        {
            var c = I;
            var big = RenderTexture.GetTemporary(selfie ? 1080 : 1440, selfie ? 1440 : 1080, 24);
            c._cam.targetTexture = big;
            c._cam.fieldOfView = selfie ? 70f : 62f;
            c.Draw(selfie);
            c._cam.targetTexture = c._rt;
            var jpg = Grab(big, big.width, big.height, 92);
            RenderTexture.ReleaseTemporary(big);
            return jpg;
        }

        /// <summary>A photo from any point (someone else's selfie, taken by this game for them).</summary>
        public static byte[] PhotoAt(Vector3 pos, Quaternion rot, bool portrait)
        {
            var c = I;
            var big = RenderTexture.GetTemporary(portrait ? 1080 : 1440, portrait ? 1440 : 1080, 24);
            c._cam.targetTexture = big;
            c._cam.fieldOfView = portrait ? 70f : 62f;
            c.transform.SetPositionAndRotation(pos, rot);
            c._cam.cullingMask = Together.Avatars.AvatarBody.Mask(~0 & ~(1 << PhoneLayer), false);
            c._cam.Render();
            c._cam.targetTexture = c._rt;
            var jpg = Grab(big, big.width, big.height, 90);
            RenderTexture.ReleaseTemporary(big);
            return jpg;
        }

        /// <summary>A small live picture from any point (someone else's side of a video call, filmed by this game).</summary>
        public static byte[] FrameAt(Vector3 pos, Quaternion rot, int w, int h, int quality)
        {
            var c = I;
            var rt = RenderTexture.GetTemporary(w * 2, h * 2, 24);
            var keepPos = c.transform.position; var keepRot = c.transform.rotation;
            float keepFov = c._cam.fieldOfView; int keepMask = c._cam.cullingMask;
            c._cam.targetTexture = rt;
            c._cam.fieldOfView = 62f;
            c.transform.SetPositionAndRotation(pos, rot);
            c._cam.cullingMask = Together.Avatars.AvatarBody.Mask(~0 & ~(1 << PhoneLayer), false);
            Together.World.FarOff.For(pos, 62f, h * 2);      // (walls and furniture too small to see from where I am, but not from there)
            try { c._cam.Render(); } finally { Together.World.FarOff.Again(); }
            c._cam.targetTexture = c._rt;
            c.transform.SetPositionAndRotation(keepPos, keepRot);
            c._cam.fieldOfView = keepFov; c._cam.cullingMask = keepMask;
            var jpg = Grab(rt, w, h, quality);
            RenderTexture.ReleaseTemporary(rt);
            return jpg;
        }

        /// <summary>The current live picture, small (for a video call).</summary>
        public static byte[] Frame(int w, int h, int quality)
        {
            var c = I;
            c.Draw(c.Wanted() == Mode.Selfie);
            return Grab(c._rt, w, h, quality);
        }

        // while the selfie camera is on, my head is shown whole (so it's in the picture), and my own view starts just in
        // front of my face instead of inside it
        static bool _keepHead;
        /// <summary>A mirror has me in it: my head stays whole, as for a selfie.</summary>
        public static void KeepHead(bool on)
        {
            if (on == _keepHead) return;
            _keepHead = on;
            if (on) { var touch = I; }      // (the camera object does the showing and hiding, so it has to exist)
        }

        float _normalNear = -1f;
        Camera _nearCam;
        void SelfieHead(bool on)
        {
            var body = Net.NetGame.Instance != null ? Net.NetGame.Instance.MyBody : null;
            if (body != null) body.showHeadForSelfie = on;
            // (a body in two copies needs none of this: its head is never in my own view)
            bool firstPerson = body != null && body.hideHeadForOwner && !body.Split;
            var main = Camera.main;
            // a body that couldn't be split: the view is only let back to its usual nearness once the head has really
            // been shrunk away again (a frame later), or the whole head shows for that frame
            if (!on && firstPerson && _nearCam != null && !body.HeadShrunk) return;
            if (on && firstPerson && main != null)
            {
                if (_nearCam != main) { if (_nearCam != null && _normalNear > 0) _nearCam.nearClipPlane = _normalNear; _nearCam = main; _normalNear = main.nearClipPlane; }
                main.nearClipPlane = Mathf.Max(_normalNear, 0.24f);
            }
            else if (_nearCam != null)
            {
                if (_normalNear > 0) _nearCam.nearClipPlane = _normalNear;
                _nearCam = null; _normalNear = -1f;
            }
        }

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("phone");
            _mode = Wanted();
            SelfieHead(_mode == Mode.Selfie || (_rec != null && _recSelfie) || _keepHead);
            bool anyWatching = false;
            lock (Watched)
            {
                foreach (var kv in Watched) if ((DateTime.UtcNow - kv.Value).TotalSeconds < 2) { anyWatching = true; break; }
            }
            if (_rec != null) RecordFrame();
            if (!anyWatching || _mode == Mode.Off) return;
            _liveClock += Time.unscaledDeltaTime;
            if (_liveClock < 1f / 15f) return;
            _liveClock = 0;
            Draw(_mode == Mode.Selfie);
            var jpg = Grab(_rt, 640, 480, 70);
            lock (Latest) { Latest["live"] = jpg; Latest["preview"] = jpg; }
        }

        /// <summary>The camera's latest picture (and it's being watched, so keep making them).</summary>
        public static byte[] Snapshot(string kind)
        {
            lock (Watched) Watched[kind] = DateTime.UtcNow;
            lock (Latest) return Latest.TryGetValue(kind, out var f) ? f : null;
        }

        /// <summary>A never-ending stream of the camera's pictures (multipart JPEG), for the TV and the camera app.</summary>
        public static HttpResponse MjpegResponse(string kind, int fps)
        {
            return new HttpResponse
            {
                Type = "multipart/x-mixed-replace; boundary=frame",
                Stream = s =>
                {
                    byte[] last = null;
                    int wait = Math.Max(20, 1000 / Math.Max(1, fps));
                    var until = DateTime.UtcNow.AddHours(3);
                    try
                    {
                        while (DateTime.UtcNow < until)
                        {
                            lock (Watched) Watched[kind] = DateTime.UtcNow;
                            byte[] f;
                            lock (Latest) Latest.TryGetValue(kind, out f);
                            if (f != null && f != last)
                            {
                                last = f;
                                var head = Encoding.ASCII.GetBytes($"--frame\r\nContent-Type: image/jpeg\r\nContent-Length: {f.Length}\r\n\r\n");
                                s.Write(head, 0, head.Length); s.Write(f, 0, f.Length);
                                s.Write(new byte[] { 13, 10 }, 0, 2);
                                s.Flush();
                            }
                            Thread.Sleep(wait);
                        }
                    }
                    catch (Exception) { }      // the watcher went away
                },
            };
        }

        // ------------------------------------------------------------------ recording a video

        static EarTap _ears;
        static readonly List<float> _myWords = new List<float>();

        static void MyWords(float[] frame)
        {
            // (kept in step with the film: silence where I said nothing)
            if (NetGame.MicSaid) _myWords.AddRange(frame); else for (int k = 0; k < frame.Length; k++) _myWords.Add(0f);
        }

        public static void StartRecording(bool selfie)
        {
            var c = I;
            if (c._rec != null || !Ffmpeg.Available) return;
            c._recFile = Path.Combine(Application.temporaryCachePath, "phone-video-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".webm");
            c._recSelfie = selfie;
            Use(selfie ? Mode.Selfie : FromDrone ? Mode.Drone : Mode.Rear, "record");
            try
            {
                c._rec = Process.Start(new ProcessStartInfo
                {
                    FileName = Ffmpeg.Path,
                    // (each picture keeps the moment it was taken: a slow spell in the game doesn't speed the film up)
                    Arguments = $"-hide_banner -loglevel error -y -use_wallclock_as_timestamps 1 -f image2pipe -c:v mjpeg -i - -vf fps=15 {Playable.Video} -an \"{c._recFile}\"",
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true,
                });
                c._recStart = Time.unscaledTime;
                c._recClock = 1f;
                _ears = EarTap.Begin(c._recFile + ".ears.wav");
                _myWords.Clear();
                NetGame.MicFrame += MyWords;
            }
            catch (Exception e) { Debug.LogWarning("[Phone] couldn't start recording: " + e.Message); c._rec = null; }
        }

        void RecordFrame()
        {
            _recClock += Time.unscaledDeltaTime;
            if (_recClock < 1f / 15f) return;
            _recClock = 0;
            Draw(_recSelfie);
            var jpg = Grab(_rt, 960, 720, 85);
            try { _rec.StandardInput.BaseStream.Write(jpg, 0, jpg.Length); _rec.StandardInput.BaseStream.Flush(); }
            catch (Exception) { }
            if (Time.unscaledTime - _recStart > 180f) _ = PhoneHub.Instance?.StopVideo();      // three minutes at most
        }

        /// <summary>Stops filming and finishes the video (off the main thread): the pictures, what I heard, what I said.</summary>
        public static Task<(byte[] bytes, float seconds)> StopRecording()
        {
            var c = _i;
            if (c == null || c._rec == null) return Task.FromResult<(byte[], float)>((null, 0));
            float seconds = Time.unscaledTime - c._recStart;
            var rec = c._rec; var file = c._recFile;
            c._rec = null;
            Use(Mode.Off, "record");
            NetGame.MicFrame -= MyWords;
            string ears = file + ".ears.wav", mine = file + ".mine.wav", whole = file + ".whole.webm";
            bool heard = _ears != null && _ears.End();
            _ears = null;
            byte[] words = _myWords.Exists(x => x != 0f) ? VoiceNotes.Wav(_myWords.ToArray(), VoiceNotes.Rate) : null;
            _myWords.Clear();
            return Task.Run(() =>
            {
                byte[] bytes = null;
                try
                {
                    try { rec.StandardInput.Close(); } catch (Exception) { }
                    if (!rec.WaitForExit(30000)) Ffmpeg.Kill(rec);
                    if (words != null) File.WriteAllBytes(mine, words);
                    string sound = heard && words != null ? $"-i \"{ears}\" -i \"{mine}\" -filter_complex \"[1:a]aformat=channel_layouts=stereo[a];[2:a]aresample=48000,aformat=channel_layouts=stereo[b];[a][b]amix=inputs=2:duration=longest:normalize=0[s]\" -map 0:v -map [s]"
                        : heard ? $"-i \"{ears}\" -map 0:v -map 1:a" : words != null ? $"-i \"{mine}\" -map 0:v -map 1:a" : null;
                    if (sound != null && File.Exists(file) && Playable.Run($"-i \"{file}\" {sound} -c:v copy {Playable.Sound} -shortest \"{whole}\"", 60000)) bytes = File.ReadAllBytes(whole);
                    else if (File.Exists(file) && new FileInfo(file).Length > 0) bytes = File.ReadAllBytes(file);
                }
                catch (Exception e) { Debug.LogWarning("[Phone] couldn't finish the video: " + e.Message); }
                foreach (var f in new[] { file, ears, mine, whole }) try { if (File.Exists(f)) File.Delete(f); } catch (Exception) { }
                return (bytes, seconds);
            });
        }

        public static bool Recording => _i != null && _i._rec != null;
    }
}
