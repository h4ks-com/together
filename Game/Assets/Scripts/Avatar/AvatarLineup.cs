using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Together.Avatars
{
    /// <summary>
    /// Test only: -tg-lineup "a.vrm|b.vrm|..." -tg-shot out.png stands the avatars in a row in the living room, facing the
    /// camera, and photographs them three ways: standing, walking, and looking up then down.
    /// </summary>
    public class AvatarLineup : MonoBehaviour
    {
        public static bool Requested(out string[] files, out string shot)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-tg-lineup"), s = Array.IndexOf(args, "-tg-shot");
            files = i >= 0 && i + 1 < args.Length ? args[i + 1].Split('|') : null;
            shot = s >= 0 && s + 1 < args.Length ? args[s + 1] : null;
            return files != null && shot != null;
        }

        static float YawArg()
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, "-tg-yaw");
            return i >= 0 ? float.Parse(a[i + 1], System.Globalization.CultureInfo.InvariantCulture) : 90f;
        }

        IEnumerator Start()
        {
            AudioListener.volume = 0;
            Requested(out var files, out var shot);
            var bodies = new List<AvatarBody>();
            float spacing = 0.95f;
            // a plain studio well away from the flat, so walls never get in the way of the camera
            Vector3 origin = new Vector3(200f, 0f, 200f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.position = origin;
            floor.transform.localScale = Vector3.one * 2f;
            var lightGo = new GameObject("studio light");
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-nolight") >= 0) lightGo.SetActive(false);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = 1.2f;
            lightGo.transform.rotation = Quaternion.Euler(40, -60, 0);
            RenderSettings.ambientLight = new Color(0.55f, 0.5f, 0.55f);
            for (int i = 0; i < files.Length; i++)
            {
                if (!File.Exists(files[i])) continue;
                var task = AvatarBody.LoadAsync(File.ReadAllBytes(files[i]), Path.GetFileNameWithoutExtension(files[i]));
                while (!task.IsCompleted) yield return null;
                var b = task.Result;
                if (b == null) continue;
                var at = origin + Quaternion.Euler(0, YawArg(), 0) * new Vector3((i - (files.Length - 1) / 2f) * spacing, 0, 0);
                if (Environment.GetCommandLineArgs().Length > 0 && Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-asremote") >= 0)
                {
                    // exactly as another player is shown in a room: wrapped in a RemotePlayer, turned by a network yaw
                    var rp = Together.Net.RemotePlayer.Create((byte)(i % 4), "P" + i);
                    rp.SetTarget(at, YawArg(), 0f, false);
                    rp.SetAvatar(b);
                }
                else
                {
                    b.transform.position = at;
                    b.transform.rotation = Quaternion.LookRotation(Vector3.right);       // face the camera, which stands to +x
                }
                bodies.Add(b);
            }
            var cam = Camera.main;
            foreach (var c in Camera.allCameras) if (c != cam) c.enabled = false;
            var me = FindFirstObjectByType<Player.FirstPersonController>();
            if (me != null) me.enabled = false;
            cam.transform.SetParent(null);
            cam.transform.position = origin + Quaternion.Euler(0, YawArg(), 0) * new Vector3(0, 1.0f, 5.4f);
            cam.transform.LookAt(origin + new Vector3(0, 0.85f, 0));
            cam.fieldOfView = 50;

            yield return new WaitForSeconds(2f);
            ScreenCapture.CaptureScreenshot(shot.Replace(".png", "_t2.png"));
            yield return new WaitForSeconds(8f);
            ScreenCapture.CaptureScreenshot(shot.Replace(".png", "_t10.png"));
            yield return new WaitForSeconds(12f);
            ScreenCapture.CaptureScreenshot(shot.Replace(".png", "_stand.png"));
            yield return new WaitForSeconds(0.5f);
            foreach (var b in bodies) b.speed = 1.3f;
            yield return new WaitForSeconds(1.7f);
            ScreenCapture.CaptureScreenshot(shot.Replace(".png", "_walk.png"));
            yield return new WaitForSeconds(0.5f);
            for (int i = 0; i < bodies.Count; i++) { bodies[i].speed = 0; bodies[i].pitch = i % 2 == 0 ? -40f : 40f; }   // alternate: up (negative, as the camera reports), down
            yield return new WaitForSeconds(1.5f);
            ScreenCapture.CaptureScreenshot(shot.Replace(".png", "_look.png"));
            yield return new WaitForSeconds(0.5f);
            foreach (var b in bodies) { b.pitch = 0; b.seated = true; }
            yield return new WaitForSeconds(2.5f);
            ScreenCapture.CaptureScreenshot(shot.Replace(".png", "_sit.png"));
            yield return new WaitForSeconds(0.5f);
            Debug.Log("[Lineup] done, " + bodies.Count + " avatars");
            Application.Quit();
        }
    }
}
