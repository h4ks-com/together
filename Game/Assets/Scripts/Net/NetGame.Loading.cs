using System.Collections.Generic;
using UnityEngine;

namespace Together.Net
{
    /// <summary>What the loading screen (UI/LoadingScreen.cs) waits for from the room: the host's things all come over, and
    /// everyone in it with a body to see.</summary>
    public partial class NetGame
    {
        /// <summary>How many times the host has started telling me how their house is arranged.</summary>
        public int LayoutResets { get; private set; }
        float _layoutAt; int _layoutComing = -1, _layoutGot, _streetWas;
        /// <summary>Going into a room: whatever came from an earlier one doesn't count.</summary>
        void HouseComingReset() { LayoutResets = 0; _layoutComing = -1; _layoutGot = 0; _streetWas = Together.Build.Street.HeardCount; }
        /// <summary>The host's house is all here, since I went into their room (it may come before the loading screen is up): their
        /// street, and their arrangement, as many things as they said would come (an older host doesn't say: then when nothing
        /// more of it has come for a moment).</summary>
        public bool HostsHouseIn => Together.Build.Street.HeardCount > _streetWas && LayoutResets > 0 && (_layoutComing >= 0 ? _layoutGot >= _layoutComing : Time.unscaledTime - _layoutAt > 0.5f);
        /// <summary>For checking: how much of it has come.</summary>
        public string LayoutWords => $"street {(Together.Build.Street.HeardCount > _streetWas ? "come" : "not come")}, {_layoutGot} of {(_layoutComing >= 0 ? _layoutComing.ToString() : "?")} things after {LayoutResets} start(s), the last {Time.unscaledTime - _layoutAt:0.0} s ago";

        /// <summary>The name of whoever is in the room, or still coming in, whose body isn't here yet; null when everyone's is.</summary>
        public string Arriving()
        {
            foreach (var kv in _players)
            {
                var p = kv.Value; if (p == null || p.body != null) continue;
                // their file is on its way, or being made into a body; or they came in a moment ago and haven't said what they look like
                if (_incoming.ContainsKey(kv.Key) || _showing.Contains(kv.Key) || Time.unscaledTime - p.since < 4f) return _names.TryGetValue(kv.Key, out var name) && !string.IsNullOrEmpty(name) ? name : string.IsNullOrEmpty(p.playerName) ? "Someone" : p.playerName;
            }
            return null;
        }
        readonly HashSet<byte> _showing = new HashSet<byte>();

        /// <summary>On the way into the room that was asked for at the start menu: not in it yet, not turned away either.</summary>
        public bool Going { get; private set; }
        /// <summary>Why that came to nothing, or null.</summary>
        public string Refused { get; private set; }
        string _goneWhy;
        /// <summary>Host or Join was pressed at the start menu, where there is no game yet: done now, as soon as my avatar is in.</summary>
        System.Collections.IEnumerator AskedFor(string what, string code)
        {
            if (what != "host" && what != "join") yield break; Going = true;
            while (AvatarLoading) yield return null;
            _goneWhy = null; if (what == "join") { joinCode = code; Join(); } else Host(); float t = Time.unscaledTime;
            while (!InRoom && _goneWhy == null && Time.unscaledTime - t < 40f) yield return null;
            Going = false; if (!InRoom) { Refused = _goneWhy ?? "The relay doesn't answer."; Debug.Log("[Net] not in: " + Refused); }
        }

        /// <summary>For checking (-tg-loading, silent): the loading screen as Play brings it up, or as coming into someone's house
        /// does (and then, with -tg-loading-home, going back home from it), each timed, and what stood when it went.</summary>
        System.Collections.IEnumerator LoadingForTest()
        {
            bool join = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-join") >= 0; float t = Time.unscaledTime;
            if (join) while (!InRoom && Time.unscaledTime - t < 90) yield return null;
            Together.UI.LoadingScreen.Begin(join ? "join" : "start");
            while (Together.UI.LoadingScreen.Up) yield return null;
            if (!join || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-loading-home") < 0) { Debug.Log("[Loading] test done"); yield break; }
            yield return new WaitForSecondsRealtime(6); Leave(); Together.UI.LoadingScreen.Begin("home");
            while (Together.UI.LoadingScreen.Up) yield return null; Debug.Log("[Loading] test done");
        }
    }
}
