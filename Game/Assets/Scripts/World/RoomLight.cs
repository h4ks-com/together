using System.Collections.Generic;
using Together.Build;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// The light in the rooms of any house one can go into. Every window near by is a wide soft lamp of the color of the sky outside it, and where
    /// the sun falls in, the patch it makes on the floor or the wall throws its warm light back into the room. So a room is bright by its
    /// windows and deep in its corners, golden in the late afternoon, blue under the moon, and it all moves with the day. The shaders do the
    /// sums (LookCommon.hlsl, RoomSun.hlsl); this only tells them where the nearest rooms, windows and pieces of furniture are: rooms for the
    /// shade in their corners and under their ceilings, furniture for the soft dark it throws on the floor and the wall it stands at. What is
    /// further off fades out before another takes its place, so nothing ever changes at once.
    /// </summary>
    public static class RoomLight
    {
        const int Most = 16, MostRooms = 12, MostThings = 40, Nearest = 30; const float Reach = 13f, RoomReach = 18f, ThingReach = 9f;
        static Vector4[] V(int n) => new Vector4[n]; static int P(string s) => Shader.PropertyToID(s);
        static readonly Vector4[] _at = V(Most), _in = V(Most), _color = V(Most), _sunAt = V(Most), _sun = V(Most), _mid = V(MostRooms), _half = V(MostRooms), _turn = V(MostRooms), _wall = V(MostRooms), _more = V(MostRooms), _thing = V(MostThings), _thingHalf = V(MostThings);
        static readonly int N = P("_TgWinN"), At = P("_TgWinAt"), In = P("_TgWinIn"), Col = P("_TgWinColor"), SunAt = P("_TgSunAt"), Sun = P("_TgSunColor"), RoomN = P("_TgRmN"), Mid = P("_TgRmMid"), Half = P("_TgRmHalf"), Turn = P("_TgRmTurn"), Wall = P("_TgRmWall"), More = P("_TgRmMore"), ThingN = P("_TgOcN"), Thing = P("_TgOcAt"), ThingHalf = P("_TgOcHalf"), WinRoom = P("_TgWinRoom");
        static readonly float[] _winRoom = new float[Most];
        static float[] _far = new float[64], _farR = new float[64]; static readonly int[] _pick = new int[Most + 1], _pickR = new int[MostRooms + 1]; static bool _off = true;
        /// <summary>How much the rooms round the eyes are lit by windows at all (0 out of doors and in rooms without any): there the flat fill may go down.</summary>
        public static float Share { get; private set; }
        /// <summary>The flat fill in a room without a window, times that in one with (LookRig).</summary>
        public static float Blind = 1f;

        /// <summary>Each frame: the sky's color as it comes in at a window, the sun's (or moon's) as it lies on a floor, and the way to it.</summary>
        public static void Tick(Vector3 eye, Color sky, Color sun, Vector3 toSun, float how)
        {
            Share = 0; if (how <= 0.001f) { if (_off) return; _off = true; Shader.SetGlobalFloat(N, 0); Shader.SetGlobalFloat(RoomN, 0); Shader.SetGlobalFloat(ThingN, 0); return; }
            // (a room's own light is warm: what comes in has been over curtains, sill and boards before it lies on a wall. By night it stays the sky's)
            { float l = 0.2126f * sky.r + 0.7152f * sky.g + 0.0722f * sky.b, day = Mathf.Clamp01(l * 0.6f - 0.15f); sky = Color.Lerp(sky, new Color(l * 1.10f, l * 0.99f, l * 0.86f, sky.a), 0.7f * day); }
            _off = false; var rooms = HousePlan.RoomsNow; _ = HousePlan.WindowsNow;      // (which also tells each room how well it is lit)
            int r = Rooms(eye, rooms), n = Windows(eye, sky, sun, toSun, rooms, r), t = Things(eye);
            Shader.SetGlobalFloat(N, n); Shader.SetGlobalFloat(RoomN, r); Shader.SetGlobalFloat(ThingN, t);
            if (r > 0) { Shader.SetGlobalVectorArray(Mid, _mid); Shader.SetGlobalVectorArray(Half, _half); Shader.SetGlobalVectorArray(Turn, _turn); Shader.SetGlobalVectorArray(Wall, _wall); Shader.SetGlobalVectorArray(More, _more); }
            if (n > 0) { Shader.SetGlobalVectorArray(At, _at); Shader.SetGlobalVectorArray(In, _in); Shader.SetGlobalVectorArray(Col, _color); Shader.SetGlobalVectorArray(SunAt, _sunAt); Shader.SetGlobalVectorArray(Sun, _sun); Shader.SetGlobalFloatArray(WinRoom, _winRoom); }
            if (t > 0) { Shader.SetGlobalVectorArray(Thing, _thing); Shader.SetGlobalVectorArray(ThingHalf, _thingHalf); }
        }

        /// <summary>How far the eyes are from a room; the storeys over and under count as further off than the room next door.</summary>
        static float Off(in Bounds b, Vector3 eye)
        {
            var a = b.min; var c = b.max; float x = Mathf.Max(0, Mathf.Max(a.x - eye.x, eye.x - c.x)), y = Mathf.Max(0, Mathf.Max(a.y - eye.y, eye.y - c.y)) * 4f, z = Mathf.Max(0, Mathf.Max(a.z - eye.z, eye.z - c.z)); return Mathf.Sqrt(x * x + y * y + z * z);
        }
        /// <summary>One more of the nearest, in its place among them (one more is kept than there is room for: by it the last ones fade).</summary>
        static void Put(int[] pick, float[] far, int most, ref int n, int i)
        {
            float d = far[i]; int k = n; while (k > 0 && far[pick[k - 1]] > d) k--; if (k > most) return;
            for (int q = Mathf.Min(n, most); q > k; q--) pick[q] = pick[q - 1]; pick[k] = i; if (n <= most) n++;
        }
        static float Fades(float end, float d) => Mathf.SmoothStep(1, 0, Mathf.InverseLerp(end * 0.6f, end, d));

        static int Rooms(Vector3 eye, List<HousePlan.Room> all)
        {
            if (_farR.Length < all.Count) _farR = new float[all.Count + 64]; int n = 0;
            for (int i = 0; i < all.Count; i++) { var r = all[i]; if (r.kind == "outdoor") continue; float d = _farR[i] = Off(r.box, eye); if (d < RoomReach) Put(_pickR, _farR, MostRooms, ref n, i); }
            float end = n > MostRooms ? Mathf.Min(RoomReach, _farR[_pickR[MostRooms]]) : RoomReach; n = Mathf.Min(n, MostRooms);
            for (int k = 0; k < n; k++)
            {
                var r = all[_pickR[k]]; var b = r.turned ? r.local : r.box; var m = r.toLocal; var c = r.turned ? m.inverse.MultiplyPoint3x4(b.center) : b.center; var e = b.extents;
                _mid[k] = new Vector4(c.x, c.y, c.z, Fades(end, _farR[_pickR[k]])); _half[k] = new Vector4(e.x, e.y, e.z, r.lid ? 1 : 0); _turn[k] = r.turned ? new Vector4(m.m00, m.m02, m.m20, m.m22) : new Vector4(1, 0, 0, 1); _wall[k] = r.walls;
                // (a room without a window keeps most of the flat fill, by day; in the dark all rooms are alike)
                _more[k] = new Vector4(Mathf.Lerp(Blind, 1f, r.glass), 0, 0, 0);
            }
            return n;
        }

        static int Windows(Vector3 eye, Color sky, Color sun, Vector3 toSun, List<HousePlan.Room> rooms, int known)
        {
            var all = HousePlan.WindowsNow; if (all.Count == 0) return 0; if (_far.Length < all.Count) _far = new float[all.Count + 64]; int n = 0;
            for (int i = 0; i < all.Count; i++) { if (all[i].room == null) continue; float d = _far[i] = Off(all[i].room.box, eye); if (d < Reach) Put(_pick, _far, Most, ref n, i); }
            float end = n > Most ? Mathf.Min(Reach, _far[_pick[Most]]) : Reach; n = Mathf.Min(n, Most); int put = 0;
            for (int k = 0; k < n; k++)
            {
                var w = all[_pick[k]]; int of = -1; for (int q = 0; q < known; q++) if (rooms[_pickR[q]] == w.room) { of = q; break; } if (of < 0) continue;
                // (a room with so many windows that they are not all told still fades them by how far each is itself)
                float d = _far[_pick[k]], s = Fades(end + 0.01f, d); if (d < 0.01f) s = 1; Share = Mathf.Max(Share, Mathf.SmoothStep(1, 0, d / 4f));
                var room = w.room; var c = w.centre + w.inward * 0.05f; float area = w.w * w.h; int p = put++;
                _at[p] = new Vector4(c.x, c.y, c.z, area); _in[p] = new Vector4(w.inward.x, w.inward.y, w.inward.z, w.w * 0.5f); _color[p] = new Vector4(sky.r * s, sky.g * s, sky.b * s, w.h * 0.5f); _winRoom[p] = of;
                // where the sun through the middle of it lands: on the floor, or on the wall it meets first
                var go = -toSun; float facing = Vector3.Dot(go, w.inward), t = go.y < -0.02f ? (c.y - room.Floor) / -go.y : 99f; var box = room.turned ? room.local : room.box;
                Vector3 g = room.turned ? room.toLocal.MultiplyVector(go) : go, a = room.turned ? room.toLocal.MultiplyPoint3x4(c) : c;
                if (Mathf.Abs(g.x) > 1e-3f) t = Mathf.Min(t, ((g.x > 0 ? box.max.x : box.min.x) - a.x) / g.x); if (Mathf.Abs(g.z) > 1e-3f) t = Mathf.Min(t, ((g.z > 0 ? box.max.z : box.min.z) - a.z) / g.z);
                var land = c + go * Mathf.Max(0.3f, t - 0.15f); float comes = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.05f, 0.4f, facing));
                _sunAt[p] = new Vector4(land.x, land.y, land.z, area); _sun[p] = sun * (s * comes);
            }
            return put;
        }

        // ---------------------------------------------------------------- the furniture

        sealed class Piece { public Placed p; public Transform t; public Vector3 mid, half; public float open, now; public bool measured, keep; }
        static readonly Dictionary<Placed, Piece> _known = new Dictionary<Placed, Piece>(); static readonly List<Placed> _all = new List<Placed>(); static readonly List<Piece> _shown = new List<Piece>(); static readonly Piece[] _best = new Piece[Nearest]; static readonly float[] _bestAt = new float[Nearest];
        static int _next, _found, _count; static float _again;

        /// <summary>Goes through all that stands anywhere, some of it each frame; once round, the nearest are the ones that count. Each comes and goes over a second.</summary>
        static int Things(Vector3 eye)
        {
            if (_next >= _all.Count)
            {
                if (_found >= 0) { for (int i = 0; i < _shown.Count; i++) _shown[i].keep = false; for (int i = 0; i < _found; i++) { var b = _best[i]; b.keep = true; if (!_shown.Contains(b)) _shown.Add(b); } _found = -1; }
                if (Time.unscaledTime > _again)
                {
                    _again = Time.unscaledTime + 0.35f; _next = 0; _found = 0;
                    if (_count != Placed.All.Count || _all.Count == 0) { _count = Placed.All.Count; _all.Clear(); foreach (var p in Placed.All.Values) _all.Add(p); if (_known.Count > 6000) _known.Clear(); }
                }
            }
            int measure = 3;
            for (int k = 0; k < 160 && _next < _all.Count; k++)
            {
                var p = _all[_next++]; if (p == null) { _count = -1; continue; } var at = p.transform.position; float d = (at - eye).sqrMagnitude; if (d > ThingReach * ThingReach * 1.4f || Mathf.Abs(at.y - eye.y) > 3.6f || !p.gameObject.activeInHierarchy) continue;
                if (!_known.TryGetValue(p, out var q)) _known[p] = q = new Piece { p = p, t = p.transform };
                if (!q.measured) { if (measure-- <= 0) continue; Measure(q); }
                if (q.half.x <= 0) continue;
                int i = _found; if (i == Nearest) { if (_bestAt[i - 1] <= d) continue; i--; } else _found++;
                while (i > 0 && _bestAt[i - 1] > d) { _best[i] = _best[i - 1]; _bestAt[i] = _bestAt[i - 1]; i--; } _best[i] = q; _bestAt[i] = d;
            }
            int n = 0; float step = Time.unscaledDeltaTime * 1.2f;
            for (int i = _shown.Count - 1; i >= 0; i--)
            {
                var q = _shown[i]; bool there = q.p != null && q.t.gameObject.activeInHierarchy; q.now = there ? Mathf.MoveTowards(q.now, q.keep ? 1 : 0, step) : 0;
                if (!there || q.now <= 0 && !q.keep) { q.now = 0; _shown[i] = _shown[_shown.Count - 1]; _shown.RemoveAt(_shown.Count - 1); continue; }
                if (n == MostThings) continue; var up = q.t.up; if (up.y < 0.95f) continue;      // (tipped over, or carried aslant)
                var c = q.t.TransformPoint(q.mid); var right = q.t.right; var size = q.t.lossyScale; float s = Mathf.SmoothStep(0, 1, q.now) * q.open;
                s *= Mathf.SmoothStep(1, 0, Mathf.InverseLerp(ThingReach * 0.7f, ThingReach, (c - eye).magnitude)); if (s <= 0.002f) continue;
                _thing[n] = new Vector4(c.x, c.y, c.z, s); _thingHalf[n++] = new Vector4(q.half.x * Mathf.Abs(size.x), q.half.y * Mathf.Abs(size.y), q.half.z * Mathf.Abs(size.z), Mathf.Atan2(-right.z, right.x));
            }
            return n;
        }

        /// <summary>How large a thing is, once; and how closed underneath: under a table or a chair it is less dark than under a cupboard.</summary>
        static void Measure(Piece q)
        {
            q.measured = true; var b = Games.Tool.LocalBounds(q.t); var s = q.t.lossyScale; float x = b.size.x * Mathf.Abs(s.x), y = b.size.y * Mathf.Abs(s.y), z = b.size.z * Mathf.Abs(s.z); q.mid = b.center;
            // (rugs, papers and cups are no matter; and what is as large as a room is not a thing in it)
            if (y < 0.09f || Mathf.Max(x, z) < 0.22f || Mathf.Min(x, z) < 0.02f || Mathf.Max(x, z) > 5.5f) { q.half = Vector3.zero; return; }
            q.half = b.extents; string id = ((q.p.catalogueId ?? "") + " " + (q.p.key ?? "")).ToLowerInvariant(); bool Is(string w) => id.Contains(w);
            q.open = Is("lamp") || Is("plant") || Is("easel") || Is("stand") || Is("bike") || Is("bicycle") ? 0.4f : Is("table") || Is("chair") || Is("stool") || Is("bench") || Is("cot") || Is("rack") ? 0.62f : Is("curtain") || Is("poster") || Is("frame") || Is("mirror") ? 0.5f : 1f;
        }
    }
}
