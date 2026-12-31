using System.Collections;
using Together.Build;
using Together.Phone;
using UnityEngine;

namespace Together.Fly
{
    /// <summary>-tg-dronetest: the camera drone, silent: sent up, flown at a wall (it must stop), brought home, set to
    /// follow, flipped and crashed in sport mode; a photo from it, and what the room would hear of it.</summary>
    public class DroneTest : MonoBehaviour
    {
        int _bad;
        void Say(bool ok, string what) { if (!ok) _bad++; Debug.Log("[DroneTest] " + (ok ? "ok: " : "WRONG: ") + what); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void AheadOfBegin() => Together.GameScene.WhenIn(Begin);
        static void Begin()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-dronetest") >= 0) new GameObject("Drone test").AddComponent<DroneTest>();
        }

        static float Clear(Vector3 at, Vector3 dir) => Physics.SphereCast(at, 0.2f, dir, out var h, 60f, ~0, QueryTriggerInteraction.Ignore) ? h.distance : 60f;

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            yield return new WaitForSeconds(12f);
            var me = Media.Radio.LocalPlayer(); Net.NetGame.AutoWalkPaused = true;
            me.GetComponent<CharacterController>().enabled = true; me.aiDriven = true;
            // out on the street, with the sky over me
            var big = StreetDoc.Home;
            var spot = PlanDoc.World((big.x0 + big.x1) / 2, Mathf.Min(big.y0, big.y1) - 4f, 0.2f);
            if (Physics.Raycast(spot + Vector3.up * 4, Vector3.down, out var gh, 9f)) spot = gh.point + Vector3.up * 0.05f;
            me.Warp(spot); me.SetLook(0, 0); yield return new WaitForSeconds(0.5f);

            Debug.Log("[DroneTest] " + Drone.Do("launch", null));
            var d = Drone.Mine;
            Say(d != null && Drone.Steering, "it is up and I have the sticks");
            if (d == null) yield break;
            IEnumerator Fly(Vector2 keys, float lift, float seconds, Vector2 mouse = default) { for (float t = 0; t < seconds; t += Time.deltaTime) { d.Hands(keys, lift, mouse * Time.deltaTime, false); yield return null; } }
            yield return Fly(Vector2.zero, 1, 2f);
            float up = d.transform.position.y - spot.y;
            yield return new WaitForSeconds(1.5f);
            var still = d.transform.position; yield return new WaitForSeconds(1f);
            Say(up > 5f && (d.transform.position - still).magnitude < 0.05f, $"rose to {up:0.0} m and hovers there (moved {(d.transform.position - still).magnitude * 100:0} cm in a second)");
            // down low and at the house: it must stop by itself
            yield return Fly(Vector2.zero, -1, 2.2f);
            var home = PlanDoc.World((big.x0 + big.x1) / 2, (big.y0 + big.y1) / 2, 0);
            float best = 99; float heading = 0;
            for (int a = 0; a < 360; a += 10) { var dir = Quaternion.Euler(0, a, 0) * Vector3.forward; float c = Clear(d.transform.position, dir); if (c > 4f && c < best) { best = c; heading = a; } }
            yield return Fly(Vector2.zero, 0, 1f, new Vector2(Mathf.DeltaAngle((float)d.transform.eulerAngles.y, heading), 0));
            float nearest = 99;
            for (float t = 0; t < 6; t += Time.deltaTime) { d.Hands(new Vector2(0, 1), 0, Vector2.zero, true); nearest = Mathf.Min(nearest, Clear(d.transform.position, Quaternion.Euler(0, heading, 0) * Vector3.forward)); yield return null; }
            Say(d.State == Drone.Doing.Flying && nearest > 0.2f && nearest < 1.5f, $"flown flat out at something {best:0.0} m ahead: stopped {nearest:0.00} m short");
            // home
            yield return Fly(new Vector2(0, -1), 1, 4f);
            float away = Vector3.Distance(d.transform.position, me.transform.position);
            Drone.Do("return", null);
            float t0 = Time.time; while (d.State != Drone.Doing.Off && Time.time - t0 < 40f) yield return null;
            Say(d.State == Drone.Doing.Off, $"came back by itself from {away:0} m in {Time.time - t0:0} s");
            // following
            Drone.Do("launch", null); yield return Fly(Vector2.zero, 1, 1f);
            Drone.Do("follow", null); yield return new WaitForSeconds(3f);
            me.SetLook(90, 0); me.aiMove = new Vector3(0, 0, 3.5f); yield return new WaitForSeconds(5f); me.aiMove = Vector3.zero; yield return new WaitForSeconds(2.5f);
            d.Lens(out var at, out var way);
            float off = Vector3.Angle(way * Vector3.forward, me.EyePoint - at), far = Vector3.Distance(at, me.EyePoint);
            Say(d.State == Drone.Doing.Following && off < 8f && far < 7f, $"follows me: {far:0.0} m off, looking {off:0} degrees from my face");
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                var jpg = PhoneCamera.Photo(false);
                Say(PhoneCamera.FromDrone && jpg != null && jpg.Length > 20000, $"a photo from it: {jpg?.Length / 1024} KB");
                Drone.Do("full", "1"); yield return null; yield return null;
                var main = Camera.main;
                Say(Drone.Full && main != null && main.rect.width < 0.01f, "its picture fills the screen, and my own view rests");
                var cam = GameObject.Find("Drone view")?.GetComponent<Camera>();
                Say(cam != null && cam.enabled && (cam.transform.position - d.transform.position).magnitude < 0.4f, "the screen's camera is at its lens");
                Drone.Do("full", "0"); yield return null;
                Say(!Drone.Full && Camera.main.rect.width > 0.9f && Camera.main.farClipPlane > 100f, $"and back to my own eyes ({Camera.main.farClipPlane:0} m far)");
            }
            // sport: up high, a flip, then into the ground
            Drone.Do("stop", null); yield return Fly(Vector2.zero, 1, 3.5f);
            Drone.Do("sport", "1");
            float turned = 0; var last = d.transform.GetChild(0).rotation; bool over = false;
            for (float t = 0; t < 1.4f; t += Mathf.Min(Time.deltaTime, 0.05f)) { d.Hands(new Vector2(0, 0.6f), 0, new Vector2(0, -190f * Mathf.Min(Time.deltaTime, 0.05f)), false); yield return null; var q = d.transform.GetChild(0).rotation; turned += Quaternion.Angle(last, q); last = q; over |= (q * Vector3.up).y < -0.8f; }
            Say(over && turned > 300f, $"sport: turned over {turned:0} degrees in 1.4 s");
            Say(d.State == Drone.Doing.Flying, "and is still flying");
            bool crashed = false; for (float t = 0; t < 8f && !crashed; t += Time.deltaTime) { d.Hands(new Vector2(0, -1), -1, Vector2.zero, false); crashed = d.State == Drone.Doing.Crashed; yield return null; }
            Say(crashed, "power off: it crashed");
            yield return new WaitForSeconds(4f);
            Say(d.State == Drone.Doing.Flying && !d.Sport, "picked itself up, steady again");
            Drone.Do("land", null);
            t0 = Time.time; while (d.State != Drone.Doing.Off && Time.time - t0 < 25f) yield return null;
            Say(d.State == Drone.Doing.Off, $"landed where it was in {Time.time - t0:0} s");
            // somebody else's, as it is heard
            Drone.Hear(77, "Robin", 1 + (int)Drone.Doing.Flying, me.transform.position + Vector3.up * 3, Quaternion.identity, 10, 0);
            yield return new WaitForSeconds(0.5f);
            Say(Drone.About(me.transform.position).Contains("Robin"), "somebody else's: " + Drone.About(me.transform.position).Trim());
            Drone.Hear(77, "Robin", 0, Vector3.zero, Quaternion.identity, 0, 0); yield return null;
            Say(Drone.About(me.transform.position) == "", "and gone when it is put away");
            Debug.Log(_bad == 0 ? "[DroneTest] done: everything as it should be" : $"[DroneTest] done: {_bad} wrong");
        }
    }
}
