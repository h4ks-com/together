using System.Linq;
using Together.Build;
using Together.Cooking;
using Together.Player;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// "What have you lost?" The counter by the Landing of the sky town. What was left lying out in the land and tidied itself away (World/Gather.cs)
    /// comes back here over its desk, a thing at a time, the longest lost first.
    /// </summary>
    public class LostCounter : MonoBehaviour, IUsable, IWorded
    {
        public Vector3 desk; public float yaw; float _next; int _said; bool _asked;
        static readonly string[] Lines =
        {
            "Nothing of yours has blown in yet. Lose something, then come back the day after tomorrow.",
            "One glove, was it? Left or right? The two are kept well apart.",
            "The word you had on the tip of your tongue: second row, behind the hats.",
            "Balloons aren't handed back. They came here on purpose.",
            "Umbrellas: take the long way down the lane and look up.",
            "Socks are in the Hall. Pairs it cannot do.",
            "A Tuesday afternoon, slightly used, never collected. Not yours either?",
        };
        public string Word(FirstPersonController me) => "ask for something you lost";
        void OnEnable() => Gather.Back += Came;
        void OnDisable() => Gather.Back -= Came;
        public void Use(FirstPersonController me)
        {
            if (Time.unscaledTime < _next) return; _next = Time.unscaledTime + 0.7f; _asked = true;
            // (each thing a little beside the last one, so that they don't lie in one another)
            Gather.AskBack(desk + Quaternion.Euler(0, yaw, 0) * new Vector3((_said % 5 - 2) * 0.42f, 0.02f, 0.1f), yaw + _said * 37f % 60f - 30f);
        }
        void Came(string id, int left)
        {
            if (!_asked) return; _asked = false; int n = _said++;
            if (id == "") { UI.Toasts.Say("sparkle", Lines[n % Lines.Length], "lost"); return; }
            Games.Sounds.Play("tap", desk, 0.4f, 1.2f); string name = Wild.All.FirstOrDefault(s => s.item == id)?.name ?? id.Replace('_', ' ');
            UI.Toasts.Say("sparkle", $"There it is, on the desk: {name}, left lying out in the land." + (left == 0 ? " That was the last of it." : left == 1 ? " One more thing waits here." : $" {left} more things wait here."), "lost");
        }
    }
}
