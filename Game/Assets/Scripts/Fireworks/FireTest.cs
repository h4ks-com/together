using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Together.Net;
using Together.World;
using UnityEngine;

namespace Together.Fireworks
{
    /// <summary>
    /// Plays shows without a sound and measures the picture (-tg-firetest "folder", -tg-fireshow "name;name", empty: every ready one and its own).
    /// Counted is, for every little square of the picture, how often in any one second it goes from dark to bright and back (a change of a tenth of the
    /// brightest white where the darker is below 0.8, the rule for web pages; and once more by half that), and how large a part of the picture does so at
    /// the same time; and how quickly the light of the whole picture swings. Nothing is saved but one small picture for every two seconds.
    /// </summary>
    [DefaultExecutionOrder(-9500)]
    public sealed partial class FireTest : MonoBehaviour
    {
        static string Arg(string n) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        [RuntimeInitializeOnLoadMethod] static void Hook() { if (Arg("-tg-firetest") == null) return; Sky.Drawn = true; GameScene.WhenIn(() => new GameObject("FireTest").AddComponent<FireTest>()); }

        int _drawn; void Drew(UnityEngine.Rendering.ScriptableRenderContext _, Camera c) { if (c == Camera.main) _drawn = Time.frameCount; }
        void OnEnable() => UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += Drew;
        void OnDisable() => UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= Drew;
        const int W = 960, H = 540, B = 6, Fps = 30; Vector3? _hold; Quaternion _look;
        void LateUpdate()
        {
            if (_hold == null) return; var me = Media.Radio.LocalPlayer(); var cam = Camera.main; if (me == null || cam == null) return;
            me.transform.position = _hold.Value - (cam.transform.position - me.transform.position); cam.transform.SetPositionAndRotation(_hold.Value, _look);
        }

        /// <summary>A show of the test's own: pictures that glide into one another, and a finale with everything at once.</summary>
        static Show Own()
        {
            Library.TestFolder = Path.Combine(Application.temporaryCachePath, "firetest"); var ids = new List<string>();
            foreach (var name in new[] { "heart", "star", "ring" })
            {
                var s = new Stars(); int n = 2400; s.at = new Vector2[n]; s.color = new Color32[n]; s.size = new float[n];
                for (int i = 0; i < n; i++) { float t = i * 2.3999632f, r = Mathf.Sqrt((i + 0.5f) / n); if (name == "heart") { float x = 16 * Mathf.Pow(Mathf.Sin(t), 3), y = 13 * Mathf.Cos(t) - 5 * Mathf.Cos(2 * t) - 2 * Mathf.Cos(3 * t) - Mathf.Cos(4 * t); s.at[i] = new Vector2(x, y) / 17f * r; s.color[i] = Color.HSVToRGB(0.95f, 0.8f, 1); } else if (name == "star") { float k = Mathf.Repeat(t / (Mathf.PI * 2) * 5, 1), e = Mathf.Lerp(1, 0.42f, 1 - Mathf.Abs(k * 2 - 1)); s.at[i] = new Vector2(Mathf.Sin(t), Mathf.Cos(t)) * (r * e); s.color[i] = Color.HSVToRGB(0.13f, 0.7f, 1); } else { s.at[i] = new Vector2(Mathf.Sin(t), Mathf.Cos(t)) * (0.7f + 0.3f * r); s.color[i] = Color.HSVToRGB(Mathf.Repeat(t / 6.2831f, 1), 0.7f, 1); } s.size[i] = 1; }
                var f = new Frame { name = name }; Library.Keep(f, null, s); ids.Add(f.id);
            }
            var show = new Show { name = "own" }; show.items.Add(new Item { kind = "picture", frame = ids[0], at = 0, hold = 3 }); show.items.Add(new Item { kind = "picture", frame = ids[1], glide = true, at = 6.5f, hold = 3 }); show.items.Add(new Item { kind = "picture", frame = ids[2], glide = true, at = 11, hold = 3 });
            for (int i = 0; i < 26; i++) show.items.Add(new Item { kind = new[] { "peony", "chrysanthemum", "willow" }[i % 3], a = new[] { "", "#FFFFFF", "#8FE3FF", "#FF5E7A" }[i % 4], at = 20 + i * 0.45f, size = 1.3f, lean = 12, way = i * 77, seed = i + 1 }); return show;
        }

        IEnumerator Start()
        {
            string to = Arg("-tg-firetest"); Directory.CreateDirectory(to); float t0 = Time.realtimeSinceStartup; while ((!Town.Town.Ready || Media.Radio.LocalPlayer() == null) && Time.realtimeSinceStartup - t0 < 300) yield return null; yield return new WaitForSecondsRealtime(12);
            if (Arg("-tg-firelagoon") != null) { yield return Lagoon(to); yield break; }
            if (Arg("-tg-firemidnight") != null) { yield return WholeWay(); yield break; }
            var shows = new List<Show> { Own() }; var ready = Type.GetType("Together.Fireworks.Ready"); if (ready != null) { var p = ready.GetProperty("All"); object all = p != null ? p.GetValue(null) : ready.GetField("All")?.GetValue(null); if (all is IEnumerable<Show> q) shows.AddRange(q); }
            var want = (Arg("-tg-fireshow") ?? "").Split(';').Where(x => x.Trim() != "").ToArray(); if (want.Length > 0) shows = shows.Where(s => want.Any(x => s.name.IndexOf(x.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            var eye = new Vector3(0, 0, -150); eye.y = Mathf.Max(BigLand.At(eye.x, eye.z), -1f) + 1.7f; var box = eye + new Vector3(-60, 0, -230); box.y = Mathf.Max(BigLand.At(box.x, box.z), -1f) + 0.6f; _hold = eye; _look = Quaternion.LookRotation(box + Vector3.up * 135f - eye); DayCycle.TestMinute = 49; Weather.Hold = 0; FindFirstObjectByType<MoodController>()?.Set("auto"); yield return new WaitForSecondsRealtime(8);
            int wrong = 0; if (Arg("-tg-firestudio") != null) { yield return Studio_(eye); if (_bad) wrong++; }
            foreach (var s in shows) { yield return One(s, box, to); if (_bad) wrong++; }
            Debug.Log($"[Fire] done: {wrong} wrong"); Application.Quit(wrong > 0 ? 1 : 0);
        }

        bool _bad;

        /// <summary>Opens the studio on a real box and presses what there is to press, one thing after another and at random, as a child would: nothing may break. (Its shows and
        /// pictures are the test's own; windows of the computer's own, the clipboard, and the player's settings are left alone.)</summary>
        IEnumerator Studio_(Vector3 eye)
        {
            var faults = new Dictionary<string, int>(); void Heard(string what, string where, LogType t) { if (t == LogType.Exception || t == LogType.Error && what.Contains("irework")) { var k = what + " | " + (where ?? "").Split('\n').FirstOrDefault(); faults[k] = faults.TryGetValue(k, out var n) ? n + 1 : 1; } }
            Application.logMessageReceived += Heard; const string key = "firetest_box"; string colors = PlayerPrefs.HasKey("tg.fireworks.colors") ? PlayerPrefs.GetString("tg.fireworks.colors") : null; Build.Placed box = null; try { box = Build.HouseLayout.Spawn("fireworks_box", key); if (box != null) box.transform.position = eye + new Vector3(0, -1.6f, 2.5f); } catch (Exception e) { Debug.LogException(e); }
            yield return null; yield return null; var fb = box != null ? box.GetComponent<FireBox>() : null; if (fb == null) { _bad = true; Debug.Log("[Fire] WRONG: no box of fireworks came"); yield break; }
            var never = new[] { "Close", "Paste", "File", "Open a file from a friend", "Save it as a file for a friend", "Calm and loud", "Stop", "From this computer", "Choose a song", "Another song" }; var rng = new System.Random(7); var pressed = new Dictionary<string, int>(); int shut = 0; Fireworks.Studio.Open(box); yield return new WaitForSecondsRealtime(1);
            for (int i = 0; i < 700; i++)
            {
                if (!Fireworks.Studio.IsOpen) { shut++; if (Display.Playing != null) Display.Halt(false); yield return null; yield return null; Fireworks.Studio.Open(box); yield return null; yield return null; }
                var taps = FindObjectsByType<Tap>(FindObjectsSortMode.InstanceID).Where(t => t.isActiveAndEnabled && t.act != null && !never.Any(n => t.name.StartsWith(n))).ToList(); if (taps.Count == 0) { yield return null; continue; }
                int least = taps.Min(t => pressed.TryGetValue(t.name, out var n) ? n : 0); var some = rng.Next(3) == 0 ? taps : taps.Where(t => (pressed.TryGetValue(t.name, out var n) ? n : 0) == least).ToList(); var tap = some[rng.Next(some.Count)]; string name = tap.name; pressed[name] = pressed.TryGetValue(name, out var had) ? had + 1 : 1;
                try { tap.act(); } catch (Exception e) { Debug.LogWarning("[Fire] pressing \"" + name + "\""); Debug.LogException(e); } for (int k = 0; k < 3; k++) yield return null;
            }
            Fireworks.Studio.Shut(); yield return null; yield return null; var me = Media.Radio.LocalPlayer(); bool keys = me != null && !me.inputCaptured; StudioRunner.Disarm(); if (colors == null) PlayerPrefs.DeleteKey("tg.fireworks.colors"); else PlayerPrefs.SetString("tg.fireworks.colors", colors); PlayerPrefs.Save(); if (Display.Playing != null) Display.Halt(false); PlayerPrefs.DeleteKey("tg.fireworks.box." + key); Destroy(box.gameObject); Application.logMessageReceived -= Heard; _bad = faults.Count > 0 || !keys;
            Debug.Log($"[Fire] {(_bad ? "WRONG: " : "")}the studio: {pressed.Values.Sum()} presses on {pressed.Count} different things, closed by itself {shut} times, keys given back: {keys}, {Library.Frames.Count} pictures and {Library.Shows.Count} shows kept, {faults.Count} faults"); foreach (var f in faults) Debug.Log($"[Fire]    {f.Value} times: {f.Key}"); Debug.Log("[Fire]    pressed: " + string.Join(", ", pressed.Keys.Take(120)));
        }
        IEnumerator One(Show s, Vector3 box, string to)
        {
            var cam = Camera.main; var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var read = new Texture2D(W, H, TextureFormat.RGBA32, false); int bw = W / B, bh = H / B, nb = bw * bh; var lin = new float[256]; for (int i = 0; i < 256; i++) lin[i] = Mathf.GammaToLinearSpace(i / 255f);
            // for each square and each of the two measures: the last turning point, which way it goes, and when it turned
            var measures = new[] { 0.1f, 0.05f }; var low = new float[2, nb]; var high = new float[2, nb]; var way = new sbyte[2, nb]; var turns = new Queue<int>[2, nb]; var area = new int[2]; var worst = new int[2]; var worstAt = new float[2]; var mean = new List<float>(); int odd = 0; float top = 0, put = 0;
            Display.TestNow = 100000; s = s.Copy(); s.night = false; Display.Go(s, box, 0, Display.Now + 1); cam.targetTexture = rt; int frames = Mathf.CeilToInt((s.Length + 3) * Fps); double cost = 0, most = 0; int most_ = 0; var clock = new System.Diagnostics.Stopwatch();
            for (int f = -10; f < frames; f++)
            {
                if (f > 0) Display.TestNow += 1.0 / Fps; else for (int k = 0; k < 2; k++) yield return null; clock.Restart(); yield return new WaitForEndOfFrame(); double ms = clock.Elapsed.TotalMilliseconds; if (f > 0) { cost += ms; most = Math.Max(most, ms); } most_ = Math.Max(most_, Sky.Count); if (_drawn != Time.frameCount) cam.Render(); RenderTexture.active = rt; read.ReadPixels(new Rect(0, 0, W, H), 0, 0, false); RenderTexture.active = null; var raw = read.GetRawTextureData<Color32>();
                if (f < 0) continue; float all = 0; var now = new int[2]; float when = (float)f / Fps;
                for (int b = 0; b < nb; b++)
                {
                    int bx = b % bw * B, by = b / bw * B; float l = 0; for (int y = 0; y < B; y++) for (int x = 0; x < B; x++) { var c = raw[(by + y) * W + bx + x]; l += 0.2126f * lin[c.r] + 0.7152f * lin[c.g] + 0.0722f * lin[c.b]; } l /= B * B; all += l; if (l > top) top = l;
                    for (int m = 0; m < 2; m++)
                    {
                        if (f == 0) { low[m, b] = high[m, b] = l; turns[m, b] = new Queue<int>(); continue; } float d = measures[m];
                        if (way[m, b] >= 0) { if (l > high[m, b]) high[m, b] = l; else if (high[m, b] - l >= d && l < 0.8f) { if (way[m, b] > 0) turns[m, b].Enqueue(f); way[m, b] = -1; low[m, b] = l; } }
                        if (way[m, b] <= 0) { if (l < low[m, b]) low[m, b] = l; else if (l - low[m, b] >= d && low[m, b] < 0.8f) { if (way[m, b] < 0) turns[m, b].Enqueue(f); way[m, b] = 1; high[m, b] = l; } }
                        var q = turns[m, b]; while (q.Count > 0 && q.Peek() <= f - Fps) q.Dequeue(); if (q.Count >= 6) now[m]++; if (q.Count > worst[m]) { worst[m] = q.Count; worstAt[m] = when; }
                    }
                }
                for (int m = 0; m < 2; m++) area[m] = Math.Max(area[m], now[m]); mean.Add(all / nb); put = Mathf.Max(put, all / nb); if (f % (Fps * 2) == 0) File.WriteAllBytes(Path.Combine(to, $"{s.name.Replace(' ', '_')}_{when:000}.jpg"), ImageConversion.EncodeToJPG(read, 80));
            }
            // the whole picture's light: the largest change within a third of a second, and how often in a second it turns by a hundredth of white
            float jump = 0; for (int i = Fps / 3; i < mean.Count; i++) jump = Mathf.Max(jump, Mathf.Abs(mean[i] - mean[i - Fps / 3])); int swings = 0; { float lo = mean[0], hi = mean[0]; int w = 0; var q = new Queue<int>(); for (int i = 1; i < mean.Count; i++) { float l = mean[i]; hi = Mathf.Max(hi, l); lo = Mathf.Min(lo, l); if (w >= 0 && hi - l > 0.01f) { w = -1; lo = l; q.Enqueue(i); } else if (w <= 0 && l - lo > 0.01f) { w = 1; hi = l; q.Enqueue(i); } while (q.Count > 0 && q.Peek() <= i - Fps) q.Dequeue(); swings = Math.Max(swings, q.Count); } }
            cam.targetTexture = null; Destroy(rt); Destroy(read); Display.Halt(false); bool black = top < 0.02f; _bad = area[0] > 0 || swings > 2 || black; if (black) Debug.Log("[Fire] the picture is black: nothing was measured"); if (Sky.Count > 0 && most_ == 0) odd++;
            Debug.Log(string.Format(CultureInfo.InvariantCulture, "[Fire] {0}{1}: {2:0} s, up to {3} at once; more than three flashes a second in {4:0.00}% of the picture at most (by half the measure {5:0.00}%); the most a square turned in a second {6} times at {7:0.0} s ({8} at {9:0.0} s); brightest square {10:0.00}, whole picture up to {11:0.000}, changes by {12:0.000} in a third of a second at most, turns {13} times in a second; a frame {14:0.0} ms, worst {15:0}",
                _bad ? "WRONG: " : "", s.name, s.Length, most_, area[0] * 100f / nb, area[1] * 100f / nb, worst[0], worstAt[0], worst[1], worstAt[1], top, put, jump, swings, cost / Math.Max(1, frames), most));
        }
    }
}
