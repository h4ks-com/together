using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Net;
using Together.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Together.UI
{
    /// <summary>Test (-tg-fronttest alone|host|join [code], silent, nothing kept): stays at the start menu for a while, says how long its pictures
    /// took and whether anything of the game stirred behind it, opens every page, then presses Play (or Host, or Join) and waits for the game.</summary>
    public class FrontTest : MonoBehaviour
    {
        int _bad; void Say(bool ok, string what) { if (!ok) _bad++; Debug.Log($"[FrontTest] {(ok ? "ok" : "WRONG")}: {what}"); }
        void Heard(string a, string b, LogType t) { if (t == LogType.Exception) { _bad++; Debug.Log("[FrontTest] WRONG: an exception: " + a); } }

        /// <summary>What there is of the game just now, in words ("" if nothing).</summary>
        static string Stirring()
        {
            var o = new List<string>(); if (GameScene.In) o.Add("the game's scene"); if (NetGame.Instance != null) o.Add("the room"); if (Together.Town.Town.One != null || Together.Town.Town.Ready || Together.Town.Town.Progress > 0) o.Add("the island");
            if (Together.Build.Street.Doc != null) o.Add("the street"); if (FindFirstObjectByType<FirstPersonController>() != null) o.Add("the player"); if (Together.Cooking.Kitchen.Instance != null) o.Add("the kitchen"); if (Together.Items.UserItems.Loading > 0) o.Add("item files");
            if (Together.Phone.PhoneDevice.Local != null) o.Add("the phone"); if (FindObjectsByType<Light>(FindObjectsSortMode.None).Length > 1) o.Add("lights"); int n = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Count(m => m.GetType().Namespace != null && m.GetType().Namespace.StartsWith("Together") && !(m is MainMenu || m is Front || m is FrontTest || m.GetType().Name == "Behind" || m is Updater || m is Toasts || m is Hints.Watcher || m is Together.Talk.Accessibility || m is Together.Avatars.AvatarBody || m is LoadingScreen || m.GetComponentInParent<MainMenu>() != null)); if (n > 0) o.Add(n + " parts: " + string.Join(", ", FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Select(m => m.GetType()).Where(t => t.Namespace != null && t.Namespace.StartsWith("Together")).Select(t => t.Name).Distinct().Take(20)));
            return string.Join(", ", o);
        }

        IEnumerator Start()
        {
            Application.logMessageReceived += Heard; var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, "-tg-fronttest"); string what = i + 1 < args.Length ? args[i + 1] : "alone"; float stay = what == "alone" ? 25f : 6f;
            Debug.Log($"[FrontTest] the menu is up {Time.realtimeSinceStartup:0.0} s after the start"); var menu = MainMenu.Instance; float t0 = Time.realtimeSinceStartup;
            yield return null; yield return null; string stirs = ""; float last = Time.realtimeSinceStartup, body = -1; var whole = new List<float>(); var loading = new List<float>();
            while (Time.realtimeSinceStartup - t0 < stay)
            {
                yield return null; float now = Time.realtimeSinceStartup, ms = (now - last) * 1000; last = now; (menu.PreviewBusy ? loading : whole).Add(ms); if (ms > 25f) Debug.Log($"[FrontTest] a picture of {ms:0} ms, {now - t0:0.00} s after the menu came up{(menu.PreviewBusy ? ", my avatar on its way" : "")}"); if (!menu.PreviewBusy && body < 0) body = now - t0;
                if (stirs == "" && Time.frameCount % 7 == 0) stirs = Stirring(); if (Time.frameCount % 7 == 0) last = Time.realtimeSinceStartup;
            }
            string Told(List<float> l) { if (l.Count == 0) return "none"; var s = l.OrderBy(x => x).ToList(); return $"{l.Count} pictures, usually {s[s.Count / 2]:0.0} ms, one in a hundred over {s[(int)(s.Count * 0.99f)]:0.0} ms, the longest {s[s.Count - 1]:0.0} ms"; }
            Say(stirs == "", stirs == "" ? "nothing of the game stirred behind the menu in " + stay + " s" : "behind the menu there was " + stirs);
            Debug.Log($"[FrontTest] while my avatar came in ({body:0.0} s): {Told(loading)}"); Debug.Log($"[FrontTest] after that: {Told(whole)}");
            Say(whole.Count > 0 && whole.OrderBy(x => x).ElementAt((int)(whole.Count * 0.99f)) < 25f, "the menu runs smoothly"); Say(loading.Count == 0 || loading.Max() < 60f, $"and nearly as smoothly while my avatar comes in (the longest {(loading.Count == 0 ? 0 : loading.Max()):0} ms)");
            foreach (string page in new[] { "join", "player", "access", "custom", "world", "ais", "ai", "settings", "controls", "relay", "update", "help", "main" }) { menu.TestShow(page); yield return null; yield return null; int rows = menu.RowsOf(page).Length; Say(page == "help" || rows > 0, $"the page {page} opens: {rows} rows"); }
            Say(Stirring() == "", "and no page brought anything of the game in"); int shot = Array.IndexOf(args, "-tg-frontshot"); if (shot >= 0) { ScreenCapture.CaptureScreenshot(args[shot + 1]); yield return new WaitForSecondsRealtime(1f); }

            Mine.Code = i + 2 < args.Length && !args[i + 2].StartsWith("-") ? args[i + 2] : ""; float t1 = Time.realtimeSinceStartup; menu.TestPlay(what); yield return null; Say(LoadingScreen.Up && !menu.IsOpen, "pressing it brings the loading screen up at once and the menu goes"); Say(!GameScene.In, "with nothing loaded yet");
            while (LoadingScreen.Up && Time.realtimeSinceStartup - t1 < 150) yield return null; Say(!LoadingScreen.Up, $"the game after {Time.realtimeSinceStartup - t1:0.0} s ({LoadingScreen.LastTold})");
            yield return new WaitForSecondsRealtime(1.5f); var net = NetGame.Instance; Say(net != null && FindFirstObjectByType<FirstPersonController>() != null && Together.Town.Town.Ready && SceneManager.GetActiveScene().name == GameScene.Name && SceneManager.sceneCount == 1, "it all stands: the room, the player, the island, in one scene");
            Say(net != null && net.MyBody != null == !string.IsNullOrEmpty(Mine.Avatar), "with my body"); Say(FindObjectsByType<MainMenu>(FindObjectsSortMode.None).Length == 1 && FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None).Length == 1 && FindObjectsByType<Together.Talk.Accessibility>(FindObjectsSortMode.None).Length == 1, "one menu, one pointer, one set of captions");
            if (what == "wrong") { Say(menu.IsOpen && !net.InRoom, $"a code nobody has: in my own house, the menu open and saying so ({menu.Said})"); } else { Say(!menu.IsOpen, "the menu is away"); Say(net != null && net.InRoom == (what != "alone"), what == "alone" ? "not in a room" : "in the room"); if (net != null && net.InRoom) Debug.Log("[FrontTest] code " + net.InviteCode); }
            if (!menu.IsOpen) { menu.Open(true); yield return null; Say(menu.IsOpen && menu.RowsOf("main").Contains("RESUME"), "Esc opens it over the game"); menu.TestShow("world"); yield return null; Say(menu.RowsOf("world").Length > 5, "with all of the world's settings"); menu.Close(); }
            Debug.Log($"[FrontTest] done: {_bad} wrong");
        }
    }
}
