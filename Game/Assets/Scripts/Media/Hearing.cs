using Together.Build;
using UnityEngine;

namespace Together.Media
{
    /// <summary>
    /// How well something said at one place is heard at another: the same reckoning as the sound itself (how a voice
    /// thins out with distance, and how much each wall or floor in the way takes off it). Words follow sound: what
    /// can't be heard is not shown, to a person or to an AI; what is only just heard is shown small; what is heard
    /// plainly is shown plainly. Typed words count as spoken ones.
    /// </summary>
    public static class Hearing
    {
        /// <summary>Below this nothing is made out; from here up to Clear it is only just heard.</summary>
        public const float Faint = 0.04f, Clear = 0.2f;

        static readonly RaycastHit[] Hits = new RaycastHit[48];

        /// <summary>How loud a voice at one spot is at another: 1 close by in the same room, down to nothing.</summary>
        public static float Level(Vector3 mouth, Vector3 ears)
        {
            float d = Vector3.Distance(mouth, ears);
            float g = Falloff.GainAt(d);
            if (g <= 0.001f) return 0f;
            return g * WallGain(Walls(mouth, ears));
        }

        public static bool Heard(Vector3 mouth, Vector3 ears) => Level(mouth, ears) >= Faint;
        public static bool HeardClearly(Vector3 mouth, Vector3 ears) => Level(mouth, ears) >= Clear;

        /// <summary>The spot a person hears and speaks from (their head), given where they stand.</summary>
        public static Vector3 Head(Transform person) => person.position + Vector3.up * 1.5f;

        /// <summary>One wall or floor: about an eighth as loud; two or more: barely there (as Muffle does to the sound).</summary>
        public static float WallGain(float walls) => walls <= 1f ? Mathf.Lerp(1f, 0.12f, walls) : Mathf.Lerp(0.12f, 0.03f, Mathf.Clamp01(walls - 1f));

        /// <summary>How many walls, floors or ceilings stand between two spots (0 to 3).</summary>
        public static int Walls(Vector3 from, Vector3 to, Transform notThis = null)
        {
            Vector3 d = to - from;
            float dist = d.magnitude;
            if (dist < 0.3f) return 0;
            // looked at from both ends (a one-sided surface only stops a ray one way), and every surface met is put
            // where it is along the line: surfaces close together are the two faces of one wall (or a floor and the
            // ceiling under it); a gap between them is the air of a room, or of the street between two buildings
            Along.Clear();
            Through(from, d / dist, dist - 0.15f, notThis, out _, 0f, 1f);
            Through(to - d / dist * 0.15f, -d / dist, dist - 0.15f, notThis, out _, dist - 0.15f, -1f);
            if (Along.Count == 0) return 0;
            Along.Sort();
            int walls = 1;
            for (int i = 1; i < Along.Count; i++) if (Along[i] - Along[i - 1] > 0.5f) walls++;
            return Mathf.Min(walls, 3);
        }

        static readonly System.Collections.Generic.List<float> Along = new System.Collections.Generic.List<float>();

        /// <summary>The surfaces of the building a line passes through. (start, way: where each is put along the whole
        /// line, for Walls; left at 0 by anyone who only wants the count.)</summary>
        public static int Through(Vector3 from, Vector3 dir, float dist, Transform notThis, out string seen, float start = 0f, float way = 0f)
        {
            seen = "";
            int n = Physics.RaycastNonAlloc(from, dir, Hits, dist, ~0, QueryTriggerInteraction.Ignore);
            int walls = 0;
            for (int i = 0; i < n; i++)
            {
                var c = Hits[i].collider;
                if (c is CharacterController || c.GetComponentInParent<Placed>() != null) continue;      // people and furniture don't block sound
                if (notThis != null && c.transform.IsChildOf(notThis)) continue;                           // the thing making the sound
                if (c.name.StartsWith("Jacket") || c.GetComponentInParent<Together.World.Jacket>() != null) continue;   // nor do coats on the rail
                // only the building itself: its walls, floors, ceilings, roof, doors and windows (not a bag on a hook)
                string what = c.name.ToLowerInvariant();
                if (!(what.Contains("wall") || what.Contains("floor") || what.Contains("ceiling") || what.Contains("roof") || what.Contains("door") || what.Contains("window") || what.Contains("glass") || what.Contains("stair") || what.Contains("facade"))) continue;
                walls++;
                if (way != 0f) Along.Add(start + way * Hits[i].distance);
                if (seen.Length < 80) seen += c.name + " ";
            }
            return walls;
        }
    }
}
