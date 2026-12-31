using System.Collections.Generic;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// A lamp standing, lying or hanging in a room lights that room: a small warm pool of light round every table lamp, floor
    /// lamp, pendant, candle and lantern once the day goes, on its own spot and in its own color. Of all the lamps there are
    /// only the nearest few really shine at a time (the rest only look lit), and each comes up and goes down slowly, so
    /// nobody sees one start. They burn steadily. (Lamps one lights and puts out by hand are Games/Glow.)
    /// </summary>
    public sealed class LampLights : MonoBehaviour
    {
        const int Shine = 7, Slots = 10; const float Far = 17f;

        sealed class Lamp { public Transform t; public Placed placed; public Vector3 at; public Color color; public float range, power; public RoomLamp room; public float asked, own; public bool town, known; }
        sealed class Slot { public Light l; public Lamp of; public float now; public bool keep; }

        static LampLights _one; readonly List<Lamp> _all = new List<Lamp>(); readonly List<Slot> _slots = new List<Slot>(); readonly List<(float d, Lamp l)> _near = new List<(float, Lamp)>();
        MoodController _moods; float _next;

        static readonly Color Amber = new Color(1f, 0.765f, 0.478f), Candle = new Color(1f, 0.66f, 0.36f), Cream = new Color(1f, 0.84f, 0.64f);
        static readonly Dictionary<string, (Color c, float range, float power)> Kinds = new Dictionary<string, (Color, float, float)>
        {
            ["lamp_floor_arc"] = (Amber, 5f, 0.95f), ["lamp_floor_paper"] = (Amber, 4.6f, 0.85f), ["lamp_table_ceramic"] = (Amber, 4f, 0.75f), ["lamp_table_mushroom"] = (Amber, 3.6f, 0.7f), ["lamp_desk"] = (Amber, 3.4f, 0.65f), ["desk_lamp_arm_01"] = (Amber, 3.4f, 0.65f),
            ["lamp_moon"] = (new Color(1f, 0.90f, 0.70f), 3.2f, 0.55f), ["lamp_lava"] = (new Color(1f, 0.50f, 0.42f), 2.6f, 0.5f), ["lamp_neon_heart"] = (new Color(1f, 0.45f, 0.62f), 3f, 0.55f),
            ["lamp_pendant_glass"] = (Cream, 5f, 0.95f), ["lamp_pendant_rattan"] = (Amber, 5f, 0.95f), ["modern_ceiling_lamp_01"] = (Cream, 5.5f, 1f), ["hanging_industrial_lamp"] = (Amber, 5f, 0.95f), ["caged_hanging_light"] = (Amber, 4.5f, 0.85f),
            ["chandelier_01"] = (Cream, 6f, 1.15f), ["chandelier_02"] = (Cream, 6f, 1.15f), ["chandelier_03"] = (Cream, 6f, 1.15f), ["chinese_chandelier"] = (Amber, 5.5f, 1.05f), ["lantern_chandelier_01"] = (Amber, 5.5f, 1.05f),
            ["industrial_pipe_lamp"] = (Amber, 3.6f, 0.7f), ["industrial_wall_lamp"] = (Amber, 4f, 0.8f), ["industrial_wall_sconce"] = (Amber, 4f, 0.8f),
            ["vintage_oil_lamp"] = (Candle, 3.4f, 0.65f), ["lantern_01"] = (Candle, 3.4f, 0.65f), ["wooden_lantern_01"] = (Candle, 3.4f, 0.65f), ["lantern_garden"] = (Candle, 3.6f, 0.7f),
            ["candles_set"] = (Candle, 2.8f, 0.5f), ["brass_candleholders"] = (Candle, 2.8f, 0.5f), ["brass_diya_lantern"] = (Candle, 2.8f, 0.5f), ["wooden_candlestick"] = (Candle, 2.6f, 0.45f), ["fairy_light_jar"] = (new Color(1f, 0.78f, 0.40f), 2.6f, 0.45f),
            ["sea_lamp_jar"] = (new Color(0.45f, 0.86f, 1f), 3f, 0.5f), ["sea_lamp_shell"] = (new Color(1f, 0.74f, 0.68f), 3.2f, 0.55f),
        };

        /// <summary>For checking: how many lamps there are, and how many of them shine now.</summary>
        public static int Count => _one == null ? 0 : _one._all.Count; public static int Shining { get { int n = 0; if (_one != null) foreach (var s in _one._slots) if (s.now > 0.01f) n++; return n; } }

        public static void Attach(GameObject go, string id)
        {
            if (NetGame.Headless || id == null || !Kinds.TryGetValue(id, out var k)) return;
            if (_one == null) _one = new GameObject("Lamp lights").AddComponent<LampLights>();
            foreach (var l in _one._all) if (l.t == go.transform) return;
            _one._all.Add(new Lamp { t = go.transform, color = k.c, range = k.range, power = k.power, asked = Random.value, own = Random.value });
        }

        /// <summary>Where its light comes from: the middle of what glows on it (else a little under its top).</summary>
        static Vector3 Heart(Transform t)
        {
            Bounds b = default; bool any = false;
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true))
            {
                var f = r.GetComponent<MeshFilter>(); if (f == null || f.sharedMesh == null) continue; var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length && i < f.sharedMesh.subMeshCount; i++)
                {
                    if (ms[i] == null || !(ms[i].name.StartsWith("lamp_") || ms[i].name.StartsWith("fairy_"))) continue;
                    var q = f.sharedMesh.GetSubMesh(i).bounds; for (int c = 0; c < 8; c++) { var p = t.InverseTransformPoint(r.transform.TransformPoint(q.center + Vector3.Scale(q.extents, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c >> 1 & 2) - 1)))); if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p); }
                }
            }
            if (any) return b.center; var whole = Games.Tool.LocalBounds(t); return new Vector3(whole.center.x, Mathf.Lerp(whole.min.y, whole.max.y, 0.8f), whole.center.z);
        }

        float Evening() { if (_moods == null) _moods = FindFirstObjectByType<MoodController>(); return _moods == null ? 0f : Mathf.Clamp01(_moods.Blend(m => m == "night" ? 1f : m == "dusk" ? 0.9f : 0f)); }

        static bool Burns(Lamp l)
        {
            if (!l.known) { l.known = true; l.at = Heart(l.t); l.placed = l.t.GetComponent<Placed>(); l.town = l.placed != null && l.placed.key != null && l.placed.key.StartsWith(Together.Town.Town.Fitted, System.StringComparison.Ordinal); }
            if (!l.town) return true;      // (in a town's house a lamp goes out with the rest of its room, when they go to bed)
            if (l.room == null && Time.time > l.asked) { l.asked = Time.time + 2f; l.room = Together.Town.Town.LampOver(l.t.position); }
            return l.room == null || l.room.share > 0.5f;
        }

        void Update()
        {
            using var tookHere = Hitches.Took("air and rays");
            if (Time.unscaledTime > _next)
            {
                _next = Time.unscaledTime + 0.3f; float share = Evening(); _near.Clear(); var eye = Fly.Drone.Eye;
                for (int i = _all.Count - 1; i >= 0; i--)
                {
                    var l = _all[i]; if (l.t == null) { _all[i] = _all[_all.Count - 1]; _all.RemoveAt(_all.Count - 1); continue; }
                    if (share < 0.02f) continue; float d = (l.t.position - eye).magnitude; if (d > Far || !l.t.gameObject.activeInHierarchy || !Burns(l)) continue;
                    foreach (var s in _slots) if (s.of == l) { d -= 2.5f; break; }      // (one that shines keeps shining till another is clearly nearer)
                    _near.Add((d, l));
                }
                _near.Sort((a, b) => a.d.CompareTo(b.d)); int n = Mathf.Min(Shine, _near.Count); foreach (var s in _slots) s.keep = false;
                for (int i = 0; i < n; i++)
                {
                    Slot free = null, has = null; foreach (var s in _slots) { if (s.of == _near[i].l) { has = s; break; } if (s.of == null && free == null) free = s; }
                    if (has != null) { has.keep = true; continue; }
                    if (free == null) { if (_slots.Count >= Slots) continue; var g = new GameObject("Lamp light"); g.transform.SetParent(transform, false); free = new Slot { l = g.AddComponent<Light>() }; free.l.type = LightType.Point; free.l.shadows = LightShadows.None; free.l.enabled = false; _slots.Add(free); }
                    free.of = _near[i].l; free.keep = true; free.now = 0; free.l.color = free.of.color; free.l.range = free.of.range;
                }
                _share = share;
            }
            foreach (var s in _slots)
            {
                if (s.of == null) continue; bool there = s.of.t != null && s.of.t.gameObject.activeInHierarchy;
                s.now = Mathf.MoveTowards(s.now, s.keep && there ? _share * Own(s.of) : 0f, Time.deltaTime * 0.42f); if (there) s.l.transform.position = s.of.t.TransformPoint(s.of.at);
                bool on = s.now > 0.005f; if (s.l.enabled != on) s.l.enabled = on; if (!on && !s.keep) { s.of = null; continue; }
                // (in a room it is the lamps that light it: stronger and further than for eyes out of doors)
                var L = Looks.Now; s.l.intensity = s.of.power * Mathf.SmoothStep(0, 1, s.now) * Mathf.Lerp(1f, L.lampPower, Looks.InRoom); s.l.range = s.of.range * Mathf.Lerp(1f, L.lampReach, Looks.InRoom);
            }
        }
        float _share;
        /// <summary>People do not light their lamps all at once: as the evening comes each lamp has its own moment in it, and burns a little brighter or softer than the next.</summary>
        float Own(Lamp l) { float mine = l.own * 0.55f; return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(mine, mine + 0.35f, _share)); }
    }
}
