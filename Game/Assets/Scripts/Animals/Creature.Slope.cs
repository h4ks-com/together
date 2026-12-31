using UnityEngine;

namespace Together.Animals
{
    /// <summary>
    /// The ground under an animal isn't always level. On a slope each foot stands on it where the foot is, and the body lies along it: one on four legs nearly all the
    /// way (its legs take up the rest), one on two hardly (a bird stands upright on a hill, one leg bent), and what goes on its belly quite. The ground is felt for
    /// a few times a second under those near enough to be seen moving, and what they do about it is eased, so a facet or a stone is not a jerk.
    /// </summary>
    public partial class Creature
    {
        float _slopeAt; bool _slopeSeen; Vector3 _slopeWant, _slopeV, _slope;      // (x and z: how much higher the ground is a meter that way, in the world)
        Quaternion _lies = Quaternion.identity, _bodyLies = Quaternion.identity;
        static readonly RaycastHit[] _under = new RaycastHit[8];
        /// <summary>For checking: how steep the ground under it is taken to be, along the way it faces (degrees, + uphill).</summary>
        public float Uphill => Mathf.Atan(Vector3.Dot(_slope, transform.forward)) * Mathf.Rad2Deg;

        void Slope(float dt)
        {
            if (Time.time > _slopeAt)
            {
                _slopeAt = Time.time + 0.09f + (seed & 7) * 0.006f; _slopeWant = Vector3.zero; float near = float.MaxValue, up = 0.25f + 0.5f * size * _long;
                if (_air < 0.9f && _swim < 0.5f)
                {
                    int n = Physics.RaycastNonAlloc(transform.position + Vector3.up * up, Vector3.down, _under, up + 0.35f, ~0, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < n; i++)
                    {
                        var h = _under[i]; if (h.distance >= near || h.collider is CharacterController || h.collider.attachedRigidbody != null || h.collider.GetComponentInParent<Creature>() != null) continue; near = h.distance; var u = h.normal;
                        _slopeWant = u.y > 0.72f ? new Vector3(-u.x / u.y, 0, -u.z / u.y) : Vector3.zero;      // (steeper than that is a wall or a rock's edge, not a slope)
                    }
                }
                if (!_slopeSeen) { _slopeSeen = true; _slope = _slopeWant; _slopeV = Vector3.zero; }
            }
            _slope = Moving.Springs.To(_slope, _slopeWant, ref _slopeV, 1.5f, 1f, dt); if (_slope.sqrMagnitude < 1e-5f && _slopeWant == Vector3.zero) { _slope = Vector3.zero; _lies = _bodyLies = Quaternion.identity; return; }
            float ahead = Vector3.Dot(_slope, transform.forward), side = Vector3.Dot(_slope, transform.right); bool belly = _legs == null && !species.bird, four = _legs != null && _legs.Length == 4;
            _lies = Lying(ahead, side); _bodyLies = belly ? _lies : four ? Lying(ahead * 0.9f, side * Mathf.Lerp(0.55f, 0.9f, Mathf.Max(_lie, _sit))) : Lying(ahead * Mathf.Lerp(0.22f, 0.8f, _lie), side * Mathf.Lerp(0.15f, 0.8f, _lie));
        }
        static Quaternion Lying(float ahead, float side) => Quaternion.FromToRotation(Vector3.up, new Vector3(-side, 1f, -ahead));
        /// <summary>How high the ground is there, by the slope it stands on.</summary>
        float Lay(Vector3 at) { var o = transform.position; return o.y + Mathf.Clamp(_slope.x * (at.x - o.x) + _slope.z * (at.z - o.z), -0.6f * _legL * size - 0.02f, 0.6f * _legL * size + 0.02f); }
    }
}
