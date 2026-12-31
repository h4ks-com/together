using System;
using System.Collections.Generic;
using Together.Net;
using UnityEngine;

namespace Together
{
    /// <summary>
    /// What this computer's player has set about themselves and where rooms are found. While they play it is the game's own (NetGame); at the
    /// start menu, where there is no game yet, it is what is kept on this computer, and what is changed there is kept at once.
    /// </summary>
    public static class Mine
    {
        static NetGame Net => NetGame.Instance;
        static readonly string[] Args = Environment.GetCommandLineArgs();
        static string Arg(string flag) { int i = Array.IndexOf(Args, flag); return i >= 0 && i + 1 < Args.Length ? Args[i + 1] : null; }
        static bool Has(string flag) => Array.IndexOf(Args, flag) >= 0;
        /// <summary>(A test never keeps anything as this computer's player's own.)</summary>
        static bool Kept => !Has("-tg-autotest");
        static readonly Dictionary<string, string> _held = new Dictionary<string, string>();
        static string Get(string key, string flag, string usual) => _held.TryGetValue(key, out var v) ? v : Arg(flag) ?? PlayerPrefs.GetString(key, usual);
        static void Set(string key, string v) { _held[key] = v ?? ""; if (!Kept) return; PlayerPrefs.SetString(key, v ?? ""); PlayerPrefs.Save(); }

        public static string Name { get => Net != null ? Net.playerName : Get("tg.name", "-tg-name", Environment.UserName); set { if (Net != null) Net.playerName = value; else Set("tg.name", value); } }
        public static string Relay { get => Net != null ? Net.relayAddress : Get("tg.relay", "-tg-relay", "127.0.0.1"); set { if (Net != null) Net.relayAddress = value; else Set("tg.relay", value); } }
        public static string Key { get => Net != null ? Net.relayKey : Get("tg.key", "-tg-key", ""); set { if (Net != null) Net.relayKey = value; else Set("tg.key", value); } }
        static int _port = -1;
        public static int Port
        {
            get { if (Net != null) return Net.relayPort; if (_port < 0 && !int.TryParse(Arg("-tg-port"), out _port)) _port = PlayerPrefs.GetInt("tg.port", RelayProtocol.DefaultPort); return _port; }
            set { if (Net != null) { Net.relayPort = value; return; } _port = value; if (Kept) { PlayerPrefs.SetInt("tg.port", value); PlayerPrefs.Save(); } }
        }
        static string _code = "";
        /// <summary>The invite code typed in, for the room to go into (kept nowhere).</summary>
        public static string Code { get => Net != null ? Net.joinCode : _code; set { if (Net != null) Net.joinCode = value; else _code = value ?? ""; } }
        public static bool OpenMic
        {
            get => Net != null ? Net.openMic : PlayerPrefs.GetInt("tg.openmic", 0) == 1;
            set { if (Net != null) Net.openMic = value; if (Kept) PlayerPrefs.SetInt("tg.openmic", value ? 1 : 0); }
        }
        public static string Avatar
        {
            get { if (Net != null) return Net.avatarPath; string a = Get("tg.avatar", "-tg-avatar", ""); return a == "none" ? "" : a; }
            set { if (Net != null) { Net.avatarPath = value; Net.LoadMyAvatar(); } else Set("tg.avatar", value); }
        }
        /// <summary>Behind the head, or out of one's own eyes.</summary>
        public static bool ThirdPerson
        {
            get => PlayerPrefs.GetInt("tg.thirdperson", 0) == 1;
            set { if (Kept) PlayerPrefs.SetInt("tg.thirdperson", value ? 1 : 0); }
        }
    }
}
