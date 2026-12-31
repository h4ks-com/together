using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Together
{
    /// <summary>
    /// The two scenes of the game: the start menu, alone in a scene of its own, and the game's (the house, the street, the island, everyone in
    /// it), which is not opened before somebody plays. What the game needs but no scene holds (the kitchen, the wearables, the mirrors and so on)
    /// asks here to be made when the game's scene comes, so that nothing of it stirs behind the menu.
    /// </summary>
    public static class GameScene
    {
        public const string Name = "Apartment", MenuName = "Menu";
        /// <summary>The game's scene is open.</summary>
        public static bool In { get; private set; }
        static readonly List<Action> _wait = new List<Action>(); static bool _heard;

        /// <summary>Do this as soon as the game's scene is there (its things awake, not yet started); at once if it is.</summary>
        public static void WhenIn(Action what)
        {
            if (!_heard) { _heard = true; SceneManager.sceneLoaded += Loaded; }
            if (In) Do(what); else _wait.Add(what);
        }
        static void Loaded(Scene s, LoadSceneMode how)
        {
            if (In || s.name != Name) return; In = true; var all = _wait.ToArray(); _wait.Clear(); foreach (var a in all) Do(a);
        }
        static void Do(Action a) { try { a(); } catch (Exception e) { Debug.LogException(e); } }

        /// <summary>What was asked for at the start menu, for the game to do as soon as it stands: "" (play alone), "host" or "join".</summary>
        public static string Asked { get; private set; }
        /// <summary>The code of the room to go into.</summary>
        public static string Code { get; private set; } = "";
        /// <summary>How far the game's scene has come in, 0 to 1.</summary>
        public static float Coming => In ? 1f : _op != null ? Mathf.Clamp01(_op.progress / 0.9f) : 0f;
        static AsyncOperation _op;

        /// <summary>From the start menu into the game: the loading screen comes up first, and only once it is on the screen does anything load.</summary>
        public static void Play(string what, string code = "")
        {
            if (In || Asked != null) return; Asked = what; Code = code ?? "";
            UI.LoadingScreen.Begin(what == "join" ? "join" : "start");
            var by = new GameObject("Into the game"); UnityEngine.Object.DontDestroyOnLoad(by); by.AddComponent<Door>().StartCoroutine(Go(by));
        }
        sealed class Door : MonoBehaviour { }
        static System.Collections.IEnumerator Go(GameObject by)
        {
            for (int i = 0; i < 3; i++) yield return null;      // (the loading screen is drawn)
            var menu = UI.MainMenu.Instance; float t = Time.realtimeSinceStartup; while (menu != null && menu.PreviewBusy && Time.realtimeSinceStartup - t < 12f) yield return null;      // (my avatar beside the menu, if it was still coming: half made it would go with the menu's scene)
            menu?.Leaving(); yield return null;
            Application.backgroundLoadingPriority = ThreadPriority.High; _op = SceneManager.LoadSceneAsync(Name, LoadSceneMode.Single); yield return _op; UI.StartupClock.Mark("the game's scene is in"); UnityEngine.Object.Destroy(by);
        }
        /// <summary>Straight into the game, with no menu (a companion's copy, a test, a shortcut into a room).</summary>
        public static void Straight() => SceneManager.LoadScene(Name, LoadSceneMode.Single);
    }
}
