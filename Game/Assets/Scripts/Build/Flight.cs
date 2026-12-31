using System.Collections.Generic;
using UnityEngine;

namespace Together.Build
{
    /// <summary>A flight of stairs, as feet need to know it: one walks up a smooth slope under it, but a foot goes on a tread.</summary>
    public sealed class Flight : MonoBehaviour
    {
        public static readonly List<Flight> All = new List<Flight>();
        Vector3 _foot, _along, _across; float _half, _tread, _riser; int _steps;

        /// <summary>foot: the middle of the first step's front edge, on the floor below it; along: the way up (all in this thing's own space).</summary>
        public static void On(GameObject go, Vector3 foot, Vector3 along, float half, int steps, float tread, float riser)
        {
            var f = go.AddComponent<Flight>(); f._foot = foot; f._along = along.normalized; f._across = Vector3.Cross(Vector3.up, f._along); f._half = half; f._steps = steps; f._tread = tread; f._riser = riser;
        }
        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>Is this spot on it, or this close to it?</summary>
        public bool Near(Vector3 at, float by)
        {
            var d = transform.InverseTransformPoint(at) - _foot; float u = Vector3.Dot(d, _along), v = Vector3.Dot(d, _across); return u > -by && u < _steps * _tread + by && Mathf.Abs(v) < _half + by && d.y > -by && d.y < _steps * _riser + by;
        }
        /// <summary>The tread under this spot (its height in the world), if the spot is over the flight.</summary>
        public bool Tread(Vector3 at, out float y)
        {
            var d = transform.InverseTransformPoint(at) - _foot; float u = Vector3.Dot(d, _along); y = 0f; if (u < 0f || u > _steps * _tread || Mathf.Abs(Vector3.Dot(d, _across)) > _half + 0.02f) return false;
            float top = Mathf.Min(_steps, Mathf.FloorToInt(u / _tread) + 1) * _riser; if (d.y < top - _riser * 2.6f || d.y > top + 1.2f) return false; y = transform.TransformPoint(_foot + _along * u + Vector3.up * top).y; return true;
        }
    }
}
