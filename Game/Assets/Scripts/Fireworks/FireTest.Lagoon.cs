using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using Together.World;
using UnityEngine;

namespace Together.Fireworks
{
    /// <summary>The ten minutes over the lagoon as they will be: armed by its note, begun by the clock, seen from the landing (-tg-firelagoon 130: the nought is so many seconds off; -tg-firefor 60: and how long to watch after it).</summary>
    public sealed partial class FireTest
    {
        /// <summary>Every boom as it reaches the ear: which, and when on the computer's clock.</summary>
        internal static Action<Noise> Heard;
        IEnumerator Lagoon(string to)
        {
            float F(string n, float els) => float.TryParse(Arg(n), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : els; float off = F("-tg-firelagoon", 130), stay = F("-tg-firefor", 60);
            Library.TestFolder = Path.Combine(Application.temporaryCachePath, "firetest_lagoon_" + DateTime.Now.Ticks); Library.Fresh(); Display.TestNow = null; DayCycle.TestMinute = -1; yield return Until_(() => !UI.LoadingScreen.Up, 60);
            var plan = Town.Town.One.Plan; var pier = plan.places.First(p => p.name == "Long Bridge Landing"); var b = plan.bridges.OrderBy(x => Mathf.Min((x.a - pier.at).magnitude, (x.b - pier.at).magnitude)).First(); var head = (b.a - pier.at).magnitude > (b.b - pier.at).magnitude ? b.a : b.b;
            var spot = new Vector3(-head.x, Town.TownPlan.Street + 0.1f, -head.y); var eye = spot + Vector3.up * 1.6f; var from = new Vector3(705, Town.TownPlan.Sea + 0.15f, -1090); _hold = null; Ground.FirmNow(spot); Net.NetGame.AutoWalkPaused = true; yield return null; Media.Radio.LocalPlayer().ConsoleWarp(spot); _look = Quaternion.LookRotation(from + Vector3.up * 125f - eye);
            yield return Sec(6); var stands = Media.Radio.LocalPlayer().transform.position; Say((stands - spot).magnitude < 1.5f, $"one stands on the pier at {stands}"); Say(true, $"the landing's shore end at {-pier.at.x:0}, {-pier.at.y:0}; its head at {spot}; the front's middle {Vector3.Distance(eye, from):0} m from there"); yield return Sec(20);
            foreach (float z in new[] { -150f, -100f, -50f, 0f, 50f, 100f, 150f }) { var at = from + new Vector3(0, 0, z); float g = Rail.GroundAt(at.x, at.z); var up = at + Vector3.up * 60f; bool clear = !Physics.Linecast(eye, up, out var hit, ~0, QueryTriggerInteraction.Ignore); Say(g < Town.TownPlan.Sea - 0.3f && clear, $"at {z:0} m: {(g < Town.TownPlan.Sea ? $"water, {Town.TownPlan.Sea - g:0.0} m deep" : $"LAND, {g:0.0}")}, {(clear ? "seen free from 60 m up" : "behind " + hit.collider.name)}"); }
            var show = Ready.Of("ready-lagoon"); var mid = DateTime.Now.AddSeconds(off); Directory.CreateDirectory(Library.Folder);
            File.WriteAllText(Path.Combine(Library.Folder, "midnight.json"), "{\"show\":\"ready-lagoon\",\"midnight\":\"" + mid.ToString("yyyy-MM-ddTHH:mm:ss.fff") + "\",\"x\":705.0,\"y\":-0.85,\"z\":-1090.0,\"yaw\":270.0}"); StudioRunner.TestAgain(); Say(StudioRunner.Armed == "ready-lagoon", $"the note is read: {StudioRunner.Waits}; the nought is at {mid:HH:mm:ss.f}");
            int booms = 0; float worst = 0; int slow = 0, frames = 0, most = 0; Heard = n => { if (n.what == "boom") { booms++; double t = (DateTime.Now - mid).TotalSeconds; if (t < 8) Debug.Log($"[Fire] a great boom is heard {t:0.00} s after the nought, at {Camera.main.transform.position}"); } else if (n.what == "open" && (DateTime.Now - mid).TotalSeconds is > -11 and < 0) Debug.Log($"[Fire]   a drum {(DateTime.Now - mid).TotalSeconds:0.00} s"); };
            yield return Until_(() => Display.Playing != null, off + 5); Say(Display.Playing != null, $"it begins by itself, {(mid - DateTime.Now).TotalSeconds:0} s before the nought, second {Display.Into:0.0}, with {Display.Pictures.Count} pictures of {Display.Pictures.Sum(p => p.Value.Count)} stars, from {Display.Boxes.Count} places {Display.Boxes.Min(p => p.z):0} to {Display.Boxes.Max(p => p.z):0}"); if (Display.Playing == null) { Debug.Log("[Fire] done"); yield break; }
            bool told = false; int shot = -1; string into = Arg("-tg-firetest"); while (Display.Playing != null && Display.Into < 100 + stay)
            {
                frames++; if (Display.Into > 5) { float ms = Time.unscaledDeltaTime * 1000; if (ms > 50) slow++; worst = Mathf.Max(worst, ms); } most = Mathf.Max(most, Sky.Count);
                if (!told && Display.Into >= 100) { told = true; double miss = (DateTime.Now - mid).TotalSeconds - (Display.Into - 100); Say(Math.Abs(miss) < 0.15, $"THE NOUGHT missed the clock by {Num(miss)} s; the hour of the day is minute {Num(DayCycle.Minute)} of 60, the look is {FindFirstObjectByType<MoodController>()?.Current}"); Say(FindFirstObjectByType<MoodController>()?.Current == "night", "it is night"); }
                int k = Mathf.FloorToInt(Display.Into / 8f); if (k != shot && Display.Into > 3) { shot = k; yield return new WaitForEndOfFrame(); Picture_(Path.Combine(into, $"lagoon_{Display.Into:000}.jpg")); }
                yield return null;
            }
            Say(told && booms > 5, $"{booms} great booms, up to {most} things in the sky at once, {frames} pictures drawn, {slow} of them slower than 50 ms, the worst {worst:0} ms"); Heard = null; Display.Halt(false); yield return Sec(3); Debug.Log($"[Fire] done: {_wrong} wrong"); Application.Quit();
        }
        static void Picture_(string path) { var cam = Camera.main; if (cam == null) return; var had = cam.transform.rotation; cam.transform.rotation = Quaternion.LookRotation(new Vector3(705, 130, -1090) - cam.transform.position); var rt = RenderTexture.GetTemporary(960, 540, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var was = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = was; cam.transform.rotation = had; RenderTexture.active = rt; var t = new Texture2D(960, 540, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); RenderTexture.active = null; RenderTexture.ReleaseTemporary(rt); File.WriteAllBytes(path, ImageConversion.EncodeToJPG(t, 82)); Destroy(t); }
    }
}
