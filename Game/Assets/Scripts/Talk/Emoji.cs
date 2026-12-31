using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Together.Talk
{
    /// <summary>
    /// Emoji in the game's own writing. The game's letters have no emoji, so each is drawn from one big picture sheet
    /// (Google's Noto emoji). Text is held "packed" while it is measured and drawn: every emoji, however many code points
    /// it is made of, becomes one private character, so cutting, counting, the caret and Backspace all treat it as one.
    /// </summary>
    public static class Emoji
    {
        const char First = '\uE000';
        const int Cells = 62;
        const float CellPx = 66f, SheetPx = 4092f;

        static Dictionary<string, int> _at;                 // every way of writing it -> its line in the index
        static Dictionary<string, int> _names;              // heart -> its line
        static readonly HashSet<char> _starts = new HashSet<char>();
        static readonly List<string> _plain = new List<string>();
        static readonly List<Vector2Int> _cell = new List<Vector2Int>();
        static int _longest;
        static Texture2D _sheet;
        static Material _over, _world;

        public static Texture2D Sheet => _sheet != null ? _sheet : _sheet = Resources.Load<Texture2D>("Emoji/emoji_sheet");

        /// <summary>Draws over everything, as the floating letters do.</summary>
        public static Material Over => _over != null ? _over : _over = Make(UnityEngine.Rendering.CompareFunction.Always);
        /// <summary>Hidden behind whatever stands in front of it.</summary>
        public static Material World => _world != null ? _world : _world = Make(UnityEngine.Rendering.CompareFunction.LessEqual);

        static Material Make(UnityEngine.Rendering.CompareFunction test)
        {
            var m = new Material(Resources.Load<Shader>("Shaders/Emoji")) { mainTexture = Sheet };
            m.SetFloat("_ZTest", (float)test);
            return m;
        }

        static void Load()
        {
            if (_at != null) return;
            _at = new Dictionary<string, int>(System.StringComparer.Ordinal);
            _names = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase);
            var index = Resources.Load<TextAsset>("Emoji/emoji_index");
            if (index == null) { Debug.LogWarning("[Emoji] no index"); return; }
            foreach (var row in index.text.Split('\n'))
            {
                var p = row.Trim().Split(' ');
                if (p.Length < 3) continue;
                var sb = new StringBuilder();
                int first = 0;
                foreach (var hex in p[0].Split('-'))
                {
                    int cp = System.Convert.ToInt32(hex, 16);
                    if (sb.Length == 0) first = cp;
                    sb.Append(char.ConvertFromUtf32(cp));
                }
                int n = _plain.Count;
                string s = sb.ToString();
                _plain.Add(s);
                _cell.Add(new Vector2Int(int.Parse(p[1]), int.Parse(p[2])));
                Add(s, n);
                // some keyboards leave out the "draw me as a picture" mark; digits, (c) and (tm) without it are plain writing
                if (first >= 0x2300) Add(s.Replace("\uFE0F", ""), n);
                for (int i = 3; i < p.Length; i++) if (!_names.ContainsKey(p[i])) _names[p[i]] = n;
            }
        }

        static void Add(string s, int n)
        {
            if (_at.ContainsKey(s)) return;
            _at[s] = n;
            _starts.Add(s[0]);
            _longest = Mathf.Max(_longest, s.Length);
        }

        /// <summary>Is this character (or half of one) a piece of an emoji, as a keyboard types it?</summary>
        public static bool PieceOf(char c)
        {
            Load();
            return char.IsSurrogate(c) || c == '\uFE0F' || c == '\u200D' || (c >= 0x2300 && c < First && _starts.Contains(c));
        }

        /// <summary>One packed character as it is ordinarily written.</summary>
        public static string Plain(char c) => Is(c) ? _plain[c - First] : c.ToString();

        public static bool Is(char c) => c >= First && c < First + _plain.Count;

        /// <summary>Each emoji (and each :name: of one) becomes one private character. Half-characters are left alone.</summary>
        public static string Pack(string text)
        {
            Load();
            if (string.IsNullOrEmpty(text)) return "";
            var sb = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length;)
            {
                char c = text[i];
                if (c >= First && c <= '\uF8FF') { i++; continue; }      // nobody's writing: it would pass for one of ours
                if (_starts.Contains(c))
                {
                    int found = -1, len = 0;
                    for (int l = Mathf.Min(_longest, text.Length - i); l > 0; l--)
                        if (_at.TryGetValue(text.Substring(i, l), out found)) { len = l; break; }
                    if (len > 0)
                    {
                        sb.Append((char)(First + found));
                        i += len;
                        if (i < text.Length && text[i] == '\uFE0F') i++;
                        continue;
                    }
                }
                if (c == ':')
                {
                    int end = text.IndexOf(':', i + 1);
                    if (end > i + 1 && end - i < 48 && _names.TryGetValue(text.Substring(i + 1, end - i - 1), out int n))
                    {
                        sb.Append((char)(First + n));
                        i = end + 1;
                        continue;
                    }
                }
                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }

        /// <summary>Packed for showing: leftovers of pictures this sheet doesn't have are dropped, not drawn as boxes.</summary>
        public static string ForShowing(string text)
        {
            var p = Pack(text);
            bool clean = true;
            foreach (char c in p) if (Leftover(c)) { clean = false; break; }
            if (clean) return p;
            var sb = new StringBuilder(p.Length);
            foreach (char c in p) if (!Leftover(c)) sb.Append(c);
            return sb.ToString();
        }
        internal static bool Leftover(char c) => char.IsSurrogate(c) || c == '\uFE0F' || c == '\u200D';

        /// <summary>Back to ordinary writing, as it is sent to others.</summary>
        public static string Unpack(string packed)
        {
            if (string.IsNullOrEmpty(packed)) return "";
            var sb = new StringBuilder(packed.Length + 8);
            foreach (char c in packed) if (Is(c)) sb.Append(_plain[c - First]); else sb.Append(c);
            return sb.ToString();
        }

        /// <summary>Ready to send: whole characters only, and no longer than the limit, never cut inside an emoji.</summary>
        public static string ForSending(string text, int max)
        {
            var sb = new StringBuilder();
            foreach (char c in Pack(text))
            {
                string s = Is(c) ? _plain[c - First] : c.ToString();
                if (sb.Length + s.Length > max) break;
                sb.Append(s);
            }
            return Whole(sb.ToString());
        }

        static string Whole(string s)
        {
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1])) { sb.Append(s[i]).Append(s[i + 1]); i++; }
                else if (!char.IsSurrogate(s[i])) sb.Append(s[i]);
            }
            return sb.ToString();
        }

        /// <summary>The words alone, for a voice to say.</summary>
        public static string Without(string text)
        {
            var sb = new StringBuilder();
            foreach (char c in Pack(text)) sb.Append(Is(c) || Leftover(c) ? ' ' : c);
            var s = System.Text.RegularExpressions.Regex.Replace(sb.ToString(), @"\s{2,}", " ");
            return System.Text.RegularExpressions.Regex.Replace(s, @"\s+([,.!?;:])", "$1").Trim();
        }

        /// <summary>The emoji in a line, in order (packed characters).</summary>
        public static List<char> In(string text)
        {
            var l = new List<char>();
            foreach (char c in Pack(text)) if (Is(c)) l.Add(c);
            return l;
        }

        /// <summary>Where its picture is on the sheet.</summary>
        public static Rect Uv(char c)
        {
            var at = _cell[c - First];
            const float inset = 1.5f;
            return new Rect((at.x * CellPx + inset) / SheetPx, 1f - ((at.y + 1) * CellPx - inset) / SheetPx,
                (CellPx - 2 * inset) / SheetPx, (CellPx - 2 * inset) / SheetPx);
        }

        static readonly Dictionary<char, Mesh> _quads = new Dictionary<char, Mesh>();
        /// <summary>A unit square with its picture: left edge at 0, centred up and down (as a floating letter sits).</summary>
        public static Mesh Quad(char c)
        {
            if (_quads.TryGetValue(c, out var m) && m != null) return m;
            var r = Uv(c);
            m = new Mesh { name = "emoji" };
            m.vertices = new[] { new Vector3(0, -.5f), new Vector3(0, .5f), new Vector3(1, .5f), new Vector3(1, -.5f) };
            m.uv = new[] { new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax), new Vector2(r.xMax, r.yMin) };
            m.uv2 = new Vector2[4];
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            return _quads[c] = m;
        }
    }

    /// <summary>
    /// An emoji someone said, coming out of them: a handful of it pops out above their head, scatters outwards and
    /// floats up, swaying, then fades. Turned to whichever camera looks (mirrors too) by the shader.
    /// </summary>
    public class EmojiBurst : MonoBehaviour
    {
        const int Count = 16, MostAtOnce = 24;
        public const float Apart = 0.25f;

        struct Bit { public Vector3 at, v; public float born, life, size, sway, phase, spin, angle; }

        Transform _from;
        bool _own;
        char _c;
        float _start;
        EmojiBurst _before;     // the one ahead of it in the line: the wait is counted from when that really began
        bool _going;
        Vector3 _origin;
        Bit[] _bits;
        Mesh _mesh;
        Vector3[] _pos; Vector2[] _corner; Color[] _col;
        AudioSource _sound;

        public static readonly List<(char c, float at)> Began = new List<(char, float)>();

        /// <summary>Every emoji of a line, each beginning a quarter of a second after the one before. Returns when the
        /// next may begin, so a second line waits its turn.</summary>
        public static float Play(Transform from, string text, bool own, float notBefore, AudioSource sound)
        {
            float at = Mathf.Max(Time.time, notBefore);
            int n = 0;
            EmojiBurst last = null;
            foreach (char c in Emoji.In(text))
            {
                if (n++ >= MostAtOnce) break;
                var b = new GameObject("Emoji burst").AddComponent<EmojiBurst>();
                b._from = from; b._own = own; b._c = c; b._start = at; b._sound = sound;
                b._before = last; last = b;
                at += Apart;
            }
            return at;
        }

        void Begin()
        {
            _going = true;
            if (Began.Count > 100) Began.Clear();
            Began.Add((_c, Time.time));
            Debug.Log($"[Emoji] {Emoji.Plain(_c)} bursts out of {(_own ? "me" : _from.name)} at {_from.position}");
            var self = _own ? Together.Media.Radio.LocalPlayer() : null;
            // (seen from behind my head they come out of my own head, as everybody else sees them, not out of the camera)
            if (_own && self != null && self.ThirdPerson) _origin = self.HeadPoint + Vector3.up * 0.2f;
            else if (_own)
            {
                // their own: out in front and low, so they drift up through the view
                var f = _from.forward; f.y = 0;
                f = f.sqrMagnitude < 1e-3f ? _from.up : f.normalized;
                _origin = _from.position + f * 0.85f + Vector3.down * 0.3f;
            }
            else _origin = _from.position + Vector3.up * 0.2f;
            _bits = new Bit[Count];
            for (int i = 0; i < Count; i++)
            {
                float a = (i + Random.value) / Count * Mathf.PI * 2f, outward = Random.Range(0.25f, 0.95f);
                _bits[i] = new Bit
                {
                    at = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.06f,
                    v = new Vector3(Mathf.Cos(a) * outward, Random.Range(0.9f, 1.9f), Mathf.Sin(a) * outward),
                    born = i == 0 ? 0 : Random.Range(0f, 0.3f), life = Random.Range(1.3f, 2.1f),
                    size = i == 0 ? 0.17f : Random.Range(0.06f, 0.12f),
                    sway = Random.Range(0.05f, 0.18f), phase = Random.value * 6.28f,
                    angle = Random.Range(-0.35f, 0.35f), spin = Random.Range(-0.9f, 0.9f),
                };
            }
            _mesh = new Mesh { name = "emoji burst" };
            _mesh.MarkDynamic();
            _pos = new Vector3[Count * 4]; _corner = new Vector2[Count * 4]; _col = new Color[Count * 4];
            var uv = new Vector2[Count * 4]; var tri = new int[Count * 6];
            var r = Emoji.Uv(_c);
            for (int i = 0; i < Count; i++)
            {
                uv[i * 4] = new Vector2(r.xMin, r.yMin); uv[i * 4 + 1] = new Vector2(r.xMin, r.yMax);
                uv[i * 4 + 2] = new Vector2(r.xMax, r.yMax); uv[i * 4 + 3] = new Vector2(r.xMax, r.yMin);
                int t = i * 6, v = i * 4;
                tri[t] = v; tri[t + 1] = v + 1; tri[t + 2] = v + 2; tri[t + 3] = v; tri[t + 4] = v + 2; tri[t + 5] = v + 3;
            }
            _mesh.vertices = _pos; _mesh.uv = uv; _mesh.uv2 = _corner; _mesh.colors = _col; _mesh.triangles = tri;
            _mesh.bounds = new Bounds(Vector3.up, Vector3.one * 6f);
            transform.position = _origin;
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var mr = gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Emoji.World;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            if (_sound != null && SpeechText.Pop != null) _sound.PlayOneShot(SpeechText.Pop, 3f);
        }

        void Update()
        {
            using var tookHere = Hitches.Took("words over heads");
            if (!_going)
            {
                if (_from == null) { Destroy(gameObject); return; }
                if (_before != null)
                {
                    if (!_before._going) return;
                    _start = Mathf.Max(_start, _before._start + Apart);
                }
                if (Time.time < _start) return;
                _start = Time.time;
                _before = null;
                Begin();
            }
            float age = Time.time - _start, dt = Mathf.Min(Time.deltaTime, 0.05f);
            bool any = false;
            for (int i = 0; i < Count; i++)
            {
                ref var b = ref _bits[i];
                float t = age - b.born;
                float show = 0, alpha = 0;
                if (t < b.life) any = true;
                if (t >= 0 && t < b.life)
                {
                    b.v.x *= Mathf.Exp(-1.6f * dt); b.v.z *= Mathf.Exp(-1.6f * dt);
                    b.v.y = Mathf.Lerp(b.v.y, 0.45f, 1 - Mathf.Exp(-2.2f * dt));
                    b.at += b.v * dt;
                    b.angle += b.spin * dt;
                    // pops a little past its size, then settles
                    float k = Mathf.Clamp01(t / 0.18f);
                    show = k < 1 ? 1.25f * Mathf.Sin(k * Mathf.PI * 0.5f) : Mathf.Lerp(1.25f, 1f, Mathf.Clamp01((t - 0.18f) / 0.12f));
                    alpha = Mathf.Clamp01((b.life - t) / (b.life * 0.35f));
                }
                var p = b.at + new Vector3(Mathf.Sin(age * 3.1f + b.phase), 0, Mathf.Cos(age * 2.7f + b.phase)) * (b.sway * Mathf.Clamp01(t));
                float h = b.size * show * 0.5f, cs = Mathf.Cos(b.angle) * h, sn = Mathf.Sin(b.angle) * h;
                for (int q = 0; q < 4; q++) { _pos[i * 4 + q] = p; _col[i * 4 + q] = new Color(1, 1, 1, alpha); }
                _corner[i * 4] = new Vector2(-cs + sn, -sn - cs);
                _corner[i * 4 + 1] = new Vector2(-cs - sn, -sn + cs);
                _corner[i * 4 + 2] = new Vector2(cs - sn, sn + cs);
                _corner[i * 4 + 3] = new Vector2(cs + sn, sn - cs);
            }
            if (!any) { Destroy(gameObject); return; }
            _mesh.vertices = _pos; _mesh.uv2 = _corner; _mesh.colors = _col;
        }

        void OnDestroy() { if (_mesh != null) Destroy(_mesh); }
    }
}
