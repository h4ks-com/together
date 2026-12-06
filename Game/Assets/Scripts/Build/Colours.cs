using System.Collections.Generic;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// The colours a catalogue thing can be had in. A thing that comes with its own painted picture keeps the picture's
    /// light and dark (grain, folds, wear) and takes the new colour; its catalogue id becomes "thing@colour".
    /// </summary>
    public static class Colours
    {
        public static readonly (string id, string name, Color colour)[] All =
        {
            ("blush", "Blush pink", Hex("#F4B6C6")),
            ("rose", "Rose", Hex("#E0869F")),
            ("peach", "Peach", Hex("#F7C4A3")),
            ("butter", "Butter", Hex("#F6E3A1")),
            ("mint", "Mint", Hex("#B5E3CB")),
            ("sage", "Sage", Hex("#9DB89A")),
            ("sky", "Sky blue", Hex("#AFD3F0")),
            ("lavender", "Lavender", Hex("#C9B7EA")),
            ("cream", "Cream", Hex("#F5EDDD")),
            ("cocoa", "Cocoa", Hex("#8A6250")),
            ("slate", "Slate", Hex("#6E7689")),
        };

        static readonly int RecolourTo = Shader.PropertyToID("_RecolourTo"), Recolour = Shader.PropertyToID("_Recolour"), BaseMap = Shader.PropertyToID("_BaseMap"), BaseColor = Shader.PropertyToID("_BaseColor");

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        public static bool Find(string id, out Color colour)
        {
            foreach (var c in All) if (c.id == id) { colour = c.colour; return true; }
            colour = Color.white;
            return false;
        }

        /// <summary>Whether this thing can be recoloured (it has a painted picture).</summary>
        public static bool Can(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (m != null && m.HasProperty(BaseMap) && m.GetTexture(BaseMap) != null) return true;
            return false;
        }

        public static void Apply(GameObject go, string id)
        {
            if (!Find(id, out var colour)) return;
            var block = new MaterialPropertyBlock();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    bool pictured = mats[i].HasProperty(BaseMap) && mats[i].GetTexture(BaseMap) != null;
                    bool cloth = mats[i].name.StartsWith("fabric_");      // plain cloth (curtains) simply takes the colour
                    if (!pictured && !cloth) continue;
                    r.GetPropertyBlock(block, i);
                    if (pictured)
                    {
                        block.SetColor(RecolourTo, colour);
                        block.SetFloat(Recolour, 1f);
                    }
                    else block.SetColor(BaseColor, colour);
                    r.SetPropertyBlock(block, i);
                }
            }
        }
    }
}
