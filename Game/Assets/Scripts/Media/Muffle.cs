using Together.Build;
using UnityEngine;

namespace Together.Media
{
    /// <summary>
    /// Walls, floors and ceilings dampen sound. Sits beside a sound in the house (a radio, the TV, someone's voice)
    /// and, a few times a second, counts how much of the building stands between it and the listener's ears. Each
    /// wall or floor in the way makes it quieter and duller (the highs go first, as through a real wall); an open
    /// doorway or a clear line leaves it untouched. Furniture and people don't count.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class Muffle : MonoBehaviour
    {
        static readonly RaycastHit[] Hits = new RaycastHit[32];
        static Transform _ears;

        float _nextLook, _walls, _nextSay;
        string _seen = "";
        AudioLowPassFilter _dull;
        /// <summary>How loud it should be after the walls in the way (1 = nothing in the way). Whoever sets the
        /// sound's volume multiplies by this.</summary>
        public float Gain { get; private set; } = 1f;
        public int WallsBetween { get; private set; }
        /// <summary>Heard without the walls (a voice on a phone call): no dulling.</summary>
        public bool Bypass;

        void Awake()
        {
            _dull = gameObject.AddComponent<AudioLowPassFilter>();
            _dull.cutoffFrequency = 22000f;
            _dull.enabled = false;
        }

        void Update()
        {
            if (Time.unscaledTime >= _nextLook)
            {
                _nextLook = Time.unscaledTime + 0.12f;
                int before = WallsBetween;
                WallsBetween = Count();
                if (WallsBetween != before && Time.unscaledTime > _nextSay)
                {
                    _nextSay = Time.unscaledTime + 2f;
                    Debug.Log($"[Sound] {(transform.parent != null ? transform.parent.name : name)}: {WallsBetween} walls or floors between it and the listener ({_seen})");
                }
            }
            _walls = Mathf.MoveTowards(_walls, WallsBetween, Time.unscaledDeltaTime * 5f);
            // one wall or floor: about an eighth as loud and only the low thump left; two or more: barely there
            float gain = _walls <= 1f ? Mathf.Lerp(1f, 0.12f, _walls) : Mathf.Lerp(0.12f, 0.03f, Mathf.Clamp01(_walls - 1f));
            float cutoff = _walls <= 1f ? Mathf.Lerp(20000f, 450f, Mathf.Pow(_walls, 0.5f)) : Mathf.Lerp(450f, 220f, Mathf.Clamp01(_walls - 1f));
            Gain = gain;
            _dull.enabled = _walls > 0.01f && !Bypass;
            _dull.cutoffFrequency = cutoff;
        }

        int Count()
        {
            if (_ears == null)
            {
                var l = FindFirstObjectByType<AudioListener>();
                if (l == null) return 0;
                _ears = l.transform;
            }
            Vector3 from = _ears.position, to = transform.position;
            Vector3 d = to - from;
            float dist = d.magnitude;
            if (dist < 0.3f) return 0;
            // looked at from both ends: a one-sided surface (or one big piece of the building) only stops a ray one way
            _seen = "";
            var mine = transform.parent != null ? transform.parent : transform;
            Hearing.Through(from, d / dist, dist - 0.15f, mine, out _seen);
            // (the same count as decides whether words said here are heard there: sound and words agree)
            return Hearing.Walls(from, to, mine);
        }

        int Through(Vector3 from, Vector3 dir, float dist)
        {
            int n = Physics.RaycastNonAlloc(from, dir, Hits, dist, ~0, QueryTriggerInteraction.Ignore);
            int walls = 0;
            for (int i = 0; i < n; i++)
            {
                var c = Hits[i].collider;
                if (c is CharacterController || c.GetComponentInParent<Placed>() != null) continue;      // people and furniture don't block sound
                if (c.transform.IsChildOf(transform.parent != null ? transform.parent : transform)) continue;   // the thing making the sound
                if (c.name.StartsWith("Jacket") || c.GetComponentInParent<Together.World.Jacket>() != null) continue;   // nor do coats on the rail
                // only the building itself: its walls, floors, ceilings, roof, doors and windows (not a bag on a hook)
                string what = c.name.ToLowerInvariant();
                if (!(what.Contains("wall") || what.Contains("floor") || what.Contains("ceiling") || what.Contains("roof") || what.Contains("door") || what.Contains("window") || what.Contains("glass") || what.Contains("stair"))) continue;
                walls++;
                if (_seen.Length < 80) _seen += c.name + " ";
            }
            return walls;
        }
    }
}
