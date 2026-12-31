using System;
using System.Linq;
using UnityEngine;

namespace Together.UI
{
    /// <summary>
    /// All there is in the start menu's scene. It puts the menu up and nothing else: no house, no street, no island, nobody. The game's scene is
    /// opened when somebody presses Play, Host or Join (GameScene.Play), behind the loading screen. A copy started with settings of its own
    /// (a companion's, a test, a shortcut into a room) has no use for a menu and goes straight in.
    /// </summary>
    public class Front : MonoBehaviour
    {
        void Awake()
        {
            var args = Environment.GetCommandLineArgs(); bool test = Array.IndexOf(args, "-tg-fronttest") >= 0;
            if (!test && args.Any(a => a.StartsWith("-tg-"))) { GameScene.Straight(); return; }
            var menu = MainMenu.Create(); DontDestroyOnLoad(menu.gameObject);
            Settings.Apply(); if (test) AudioListener.volume = 0f;
            menu.Open(false);
            if (test) { var g = new GameObject("Front test"); DontDestroyOnLoad(g); g.AddComponent<FrontTest>(); }
        }
    }
}
