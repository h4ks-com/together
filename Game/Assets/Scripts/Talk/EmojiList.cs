using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Together.Talk
{
    /// <summary>
    /// What the chat's emoji picker shows: every emoji in its usual order, by category, with the words it is found by and
    /// its skin tones (Resources/Emoji/emoji_picker.txt, written by tools/emoji_picker_index.js), and which ones this
    /// player uses most. Emoji are held as the one private character Emoji.Pack makes of each.
    /// </summary>
    public static class EmojiList
    {
        public class One
        {
            public char c;
            public int category, order;
            public string name;
            public string[] shorts, nameWords, words;
            public char[] tones;      // light to dark; null if it has none
        }

        public static readonly string[] Categories = { "Faces and feelings", "People", "Animals and nature", "Food and drink", "Activities", "Travel and places", "Things", "Symbols", "Flags" };

        static List<One> _all;
        static readonly Dictionary<char, One> _of = new Dictionary<char, One>();

        public static List<One> All { get { Load(); return _all; } }

        static void Load()
        {
            if (_all != null) return;
            _all = new List<One>();
            var text = Resources.Load<TextAsset>("Emoji/emoji_picker");
            if (text == null) { Debug.LogWarning("[Emoji] no list for the picker"); return; }
            foreach (var row in text.text.Split('\n'))
            {
                var p = row.TrimEnd('\r').Split('\t');
                if (p.Length < 6 || !Packed(p[0], out char c)) continue;
                var one = new One { c = c, category = int.Parse(p[1]), order = _all.Count, name = p[2], shorts = p[3].Split(' '), nameWords = p[2].Split(' ', '-'), words = p[4].Split(' ') };
                _of[c] = one;
                if (p[5] != "")
                {
                    one.tones = p[5].Split(' ').Select(t => Packed(t, out char tc) ? tc : c).ToArray();
                    foreach (char t in one.tones) _of[t] = one;
                }
                _all.Add(one);
            }
        }

        static bool Packed(string hex, out char c)
        {
            var sb = new StringBuilder();
            foreach (var h in hex.Split('-')) sb.Append(char.ConvertFromUtf32(System.Convert.ToInt32(h, 16)));
            string p = Emoji.Pack(sb.ToString());
            c = p.Length > 0 ? p[0] : '\0';
            return p.Length == 1 && Emoji.Is(c);
        }

        /// <summary>The emoji a packed character is (a toned one gives the plain one).</summary>
        public static One Of(char c) { Load(); return _of.TryGetValue(c, out var o) ? o : null; }

        // ---------------------------------------------------------------- finding

        /// <summary>Those that match every word typed, the likeliest first.</summary>
        public static List<One> Find(string typed, int most = 400)
        {
            var q = (typed ?? "").ToLowerInvariant().Split(new[] { ' ', '_', ':' }, System.StringSplitOptions.RemoveEmptyEntries);
            string whole = string.Join("_", q);
            if (q.Length == 0) return new List<One>();
            var found = new List<(One o, float score)>();
            foreach (var o in All)
            {
                float score = 0;
                if (System.Array.IndexOf(o.shorts, whole) < 0)
                    foreach (var w in q) { float s = Match(o, w); if (s < 0) { score = -1; break; } score += 1 + s; }
                if (score >= 0) found.Add((o, score - Mathf.Min(0.9f, Uses(o) * 0.1f)));
            }
            return found.OrderBy(f => f.score).ThenBy(f => f.o.order).Take(most).Select(f => f.o).ToList();
        }

        static float Match(One o, string w)
        {
            foreach (var s in o.shorts) if (s == w) return 1;
            foreach (var s in o.nameWords) if (s == w) return 1;
            foreach (var s in o.words) if (s == w) return 1.5f;
            foreach (var s in o.shorts) if (s.StartsWith(w, System.StringComparison.Ordinal)) return 2;
            foreach (var s in o.nameWords) if (s.StartsWith(w, System.StringComparison.Ordinal)) return 3;
            foreach (var s in o.words) if (s.StartsWith(w, System.StringComparison.Ordinal)) return 4;
            return -1;
        }

        // ---------------------------------------------------------------- skin tones

        static int _tone = -2;
        /// <summary>The skin tone hands and people are shown in: -1 the plain yellow, 0 to 4 light to dark.</summary>
        public static int Tone
        {
            get => _tone != -2 ? _tone : _tone = Keeps ? Mathf.Clamp(PlayerPrefs.GetInt("tg.emoji.tone", -1), -1, 4) : -1;
            set { _tone = Mathf.Clamp(value, -1, 4); if (Keeps) PlayerPrefs.SetInt("tg.emoji.tone", _tone); }
        }

        public static char Toned(One o) => Toned(o, Tone);
        public static char Toned(One o, int tone) => tone < 0 || o.tones == null ? o.c : o.tones[tone];

        // ---------------------------------------------------------------- most used

        static Dictionary<One, float> _uses;
        // what the row shows until enough have been used
        static readonly string[] Start = { "joy", "heart", "sob", "pleading_face", "smiling_face_with_3_hearts", "sparkles", "tada", "thumbsup", "hugging_face", "eyes", "flushed", "skull", "wave", "fire", "pray", "cat", "star", "rolling_on_the_floor_laughing" };

        // (test copies and companions never touch what this player has saved)
        static readonly bool Keeps = !System.Environment.GetCommandLineArgs().Any(a => a.StartsWith("-tg-", System.StringComparison.Ordinal));

        static Dictionary<One, float> UsesOf()
        {
            if (_uses != null) return _uses;
            _uses = new Dictionary<One, float>();
            if (Keeps)
                foreach (var part in PlayerPrefs.GetString("tg.emoji.used", "").Split(';'))
                {
                    var p = part.Split('=');
                    if (p.Length != 2 || !float.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float n)) continue;
                    var packed = Emoji.Pack(p[0]);
                    var o = packed.Length == 1 ? Of(packed[0]) : null;
                    if (o != null) _uses[o] = n;
                }
            return _uses;
        }

        static float Uses(One o) => UsesOf().TryGetValue(o, out float n) ? n : 0f;

        /// <summary>A line was sent: each emoji in it counts, however it was typed. Old habits fade as new ones come.</summary>
        public static void Sent(string text)
        {
            var uses = UsesOf();
            var sent = Emoji.In(text).Select(Of).Where(o => o != null).Distinct().ToList();
            if (sent.Count == 0) return;
            foreach (var o in uses.Keys.ToList()) uses[o] *= 0.98f;
            foreach (var o in sent) uses[o] = Uses(o) + 1f;
            foreach (var o in uses.OrderByDescending(u => u.Value).Skip(80).Select(u => u.Key).ToList()) uses.Remove(o);
            if (Keeps) PlayerPrefs.SetString("tg.emoji.used", string.Join(";", uses.Select(u => Emoji.Unpack(u.Key.c.ToString()) + "=" + u.Value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture))));
        }

        /// <summary>The ones used most, filled up with well-liked ones.</summary>
        public static List<One> MostUsed(int n)
        {
            var l = UsesOf().OrderByDescending(u => u.Value).ThenBy(u => u.Key.order).Select(u => u.Key).Take(n).ToList();
            foreach (var s in Start)
            {
                if (l.Count >= n) break;
                var packed = Emoji.Pack(":" + s + ":");
                var o = packed.Length == 1 ? Of(packed[0]) : null;
                if (o != null && !l.Contains(o)) l.Add(o);
            }
            return l;
        }
    }
}
