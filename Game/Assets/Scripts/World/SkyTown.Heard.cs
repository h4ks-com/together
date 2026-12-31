using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Together.World
{
    /// <summary>What there is to hear in the sky town (World/LandSounds.cs plays it): the cloth of the umbrellas over the lane, the
    /// streams of air going by, the garden's brook and its thin fall into the white, the birches, the ball of water. All of it belongs
    /// to the town: from outside its cloud there is nothing to hear.</summary>
    public sealed partial class SkyTown
    {
        static Vector3[] _cloth, _brookAt, _birchAt; static Vector3 _fallAt; static JObject _heardOf;

        public static void Hear(Vector3 ear, ref LandSounds.Heard h)
        {
            if (!There || _one == null) return; bool inside = Holds(ear);
            // ---- the streams: the nearest of those that blow today (on the long way down, only by whoever is in it)
            float best = inside ? 45f * 45f : 9f; foreach (var s in Streams) { if (s.day != null && !WindDay) continue; foreach (var p in s.at) { var at = p + At; float d2 = (at - ear).sqrMagnitude; if (d2 < best) { best = d2; h.stream = s.socks ? 0.45f : 0.85f; h.streamAt = at; } } }
            if (!inside) return;
            if (_heardOf != _told)
            {
                _heardOf = _told; _cloth = _told["drift"] is JArray drift ? drift.Where(q => (int)q[0] == 0).Select(q => At + new Vector3((float)q[2], (float)q[3], (float)q[4])).ToArray() : new Vector3[0];
                _birchAt = _told["birches"] is JArray trees ? trees.Select(q => At + V(q["at"]) + Vector3.up * 5f).ToArray() : new Vector3[0]; var w = _told["water"] as JObject; _brookAt = w != null ? w["brook"].Select(q => At + V(q)).ToArray() : new Vector3[0]; _fallAt = w != null ? At + V(w["fall"]) : default;
            }
            bool glass = InHall(ear, out _, out _, out _); float sum = 0; foreach (var p in _cloth) sum += 1f / (1f + (p - ear).sqrMagnitude / 30f); h.cloth = glass ? 0 : Mathf.Clamp01(sum / 14f);
            sum = 0; foreach (var p in _birchAt) sum += 1f / (1f + (p - ear).sqrMagnitude / 40f); h.leaves = glass ? 0 : Mathf.Min(0.6f, sum / 3f); if (glass) { h.air *= 0.25f; h.stream *= 0.3f; }
            float near = glass ? 0 : 80f * 80f; foreach (var p in _brookAt) { float d2 = (p - ear).sqrMagnitude; if (d2 < near) { near = d2; h.brook = 0.34f; h.brookAt = p; } }
            if (_brookAt.Length > 0) { var at = _fallAt + Vector3.down * Mathf.Clamp(_fallAt.y - ear.y, 1f, 40f); float d = (at - ear).magnitude, loud = 0.32f * Mathf.Pow(Mathf.Clamp01(1f - d / 85f), 1.6f); if (loud > h.fall) { h.fall = loud; h.fallAt = at; } }
            if (_swum != null) h.lap = Mathf.Max(h.lap, 0.5f * Mathf.Clamp01(1f - ((ear - _swum.mid).magnitude - _swum.r) / 9f));
        }
    }
}
