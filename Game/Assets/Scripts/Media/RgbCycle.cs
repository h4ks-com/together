using System.Collections.Generic;
using UnityEngine;

namespace Together.Media
{
    /// <summary>
    /// RGB lighting (the glowing parts of keyboards, mice, PCs and monitor light bars): drifts slowly round the colours,
    /// all in step, the way a matched desk set does. Works on the shared "rgb_glow" material, so it costs the same
    /// however many RGB things are in the house.
    /// </summary>
    public class RgbCycle : MonoBehaviour
    {
        static RgbCycle _instance;
        readonly HashSet<Material> _materials = new HashSet<Material>();
        static readonly int Base = Shader.PropertyToID("_BaseColor"), Emission = Shader.PropertyToID("_EmissionColor");
        public float cyclesPerSecond = 0.12f;

        public static void Watch(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || !m.name.StartsWith("rgb_")) continue;
                    if (_instance == null) _instance = new GameObject("RGB lighting").AddComponent<RgbCycle>();
                    _instance._materials.Add(m);
                }
        }

        void Update()
        {
            using var tookHere = Hitches.Took("screens");
            var c = Color.HSVToRGB(Mathf.Repeat(Time.time * cyclesPerSecond, 1f), 0.75f, 1f);
            foreach (var m in _materials)
            {
                if (m == null) continue;
                m.SetColor(Base, c);
                m.SetColor(Emission, c.linear * 1.4f);
            }
        }
    }
}
