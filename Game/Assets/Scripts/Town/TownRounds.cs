using UnityEngine;

namespace Together.Town
{
    /// <summary>What goes round the island by itself: balloons waiting on their field, trams, boats and cable cars.</summary>
    public class TownRounds : MonoBehaviour
    {
        public void Begin(Town t)
        {
            for (int i = 0; i < 3; i++) { var p = t.Plan.field + new Vector2((i - 1) * 26f, i == 1 ? 6 : -2); Fly.Balloon.Make("town:balloon" + (i + 1), t.Land.On(p, 0.15f), i * 40, i + 1, transform); }
        }
    }
}
