using System.Collections.Generic;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// Makes cushions behave like cushions. Anything that sits or leans calls Press every frame while it is there;
    /// the cushion sinks quickly under it, and when the weight goes the dent stays for a moment and then eases back
    /// to shape over a few seconds, as foam does. The Painted shader does the actual bending.
    /// </summary>
    public class SoftSeats : MonoBehaviour
    {
        public static SoftSeats Instance { get; private set; }

        [Tooltip("Seconds for a cushion to sink under new weight.")]
        public float sinkTime = 0.22f;
        [Tooltip("Seconds the dent holds after the weight leaves before it starts to recover.")]
        public float holdTime = 0.5f;
        [Tooltip("Seconds for the dent to ease back out.")]
        public float recoverTime = 2.6f;

        class Imprint
        {
            public int id;
            public Vector3 position;
            public float radius, target, depth, lastPressed;
        }

        const int Max = 8;
        readonly List<Imprint> _imprints = new List<Imprint>();
        readonly Vector4[] _points = new Vector4[Max];
        readonly Vector4[] _depths = new Vector4[Max];
        static readonly int PointsId = Shader.PropertyToID("_TgImprints");
        static readonly int DepthsId = Shader.PropertyToID("_TgImprintDepth");

        void Awake() => Instance = this;

        /// <summary>Call every frame while something rests on a cushion. id = who (so their dent follows them);
        /// position = where the weight sits, at the cushion's surface; depth in metres (a person: about 0.06).</summary>
        public void Press(int id, Vector3 position, float radius = 0.24f, float depth = 0.06f)
        {
            Imprint m = null;
            foreach (var x in _imprints)
                if (x.id == id && (x.position - position).sqrMagnitude < 0.09f) { m = x; break; }
            if (m == null)
            {
                // moved to a new spot: the old dent is left behind to recover on its own
                if (_imprints.Count >= Max) _imprints.RemoveAt(IndexOfShallowest());
                m = new Imprint { id = id };
                _imprints.Add(m);
            }
            m.position = position;
            m.radius = radius;
            m.target = depth;
            m.lastPressed = Time.time;
        }

        int IndexOfShallowest()
        {
            int best = 0;
            for (int i = 1; i < _imprints.Count; i++)
                if (_imprints[i].depth < _imprints[best].depth) best = i;
            return best;
        }

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("cloth and cushions");
            float dt = Time.deltaTime;
            for (int i = _imprints.Count - 1; i >= 0; i--)
            {
                var m = _imprints[i];
                bool pressed = Time.time - m.lastPressed < 0.1f;
                if (pressed)
                    m.depth = Mathf.Lerp(m.depth, m.target, 1f - Mathf.Exp(-dt * 3f / sinkTime));
                else if (Time.time - m.lastPressed > holdTime)
                    m.depth = Mathf.Lerp(m.depth, 0f, 1f - Mathf.Exp(-dt * 3f / recoverTime));   // slow, easing out
                if (!pressed && m.depth < 0.0006f) _imprints.RemoveAt(i);
            }
            for (int i = 0; i < Max; i++)
            {
                if (i < _imprints.Count)
                {
                    var m = _imprints[i];
                    _points[i] = new Vector4(m.position.x, m.position.y, m.position.z, m.radius);
                    _depths[i] = new Vector4(m.depth, 0, 0, 0);
                }
                else
                {
                    _points[i] = new Vector4(0, -1000, 0, 1);
                    _depths[i] = Vector4.zero;
                }
            }
            Shader.SetGlobalVectorArray(PointsId, _points);
            Shader.SetGlobalVectorArray(DepthsId, _depths);
        }
    }
}
