using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace Together.Fireworks
{
    /// <summary>A picture as stars: where each one hangs (across and up, -1 to 1, the longer side fills it), its color and how big it is (1 is ordinary).</summary>
    public sealed class Stars
    {
        public Vector2[] at = Array.Empty<Vector2>(); public Color32[] color = Array.Empty<Color32>(); public float[] size = Array.Empty<float>();
        public int Count => at.Length;

        public byte[] Pack()
        {
            var m = new MemoryStream(); var w = new BinaryWriter(m); w.Write((byte)1); w.Write((ushort)Math.Min(at.Length, 65535));
            for (int i = 0; i < Math.Min(at.Length, 65535); i++) { w.Write((short)(Mathf.Clamp(at[i].x, -1f, 1f) * 32000)); w.Write((short)(Mathf.Clamp(at[i].y, -1f, 1f) * 32000)); w.Write(color[i].r); w.Write(color[i].g); w.Write(color[i].b); w.Write((byte)Mathf.Clamp(size[i] * 64f, 8, 255)); }
            return m.ToArray();
        }

        /// <summary>From what another game or a file says: anything odd in it gives a picture of no stars, never an error.</summary>
        public static Stars Unpack(byte[] b)
        {
            var s = new Stars(); if (b == null || b.Length < 3 || b[0] != 1) return s; int n = b[1] | b[2] << 8; if (n > Most || b.Length < 3 + n * 8) return s;
            s.at = new Vector2[n]; s.color = new Color32[n]; s.size = new float[n]; int p = 3;
            for (int i = 0; i < n; i++, p += 8) { s.at[i] = new Vector2(BitConverter.ToInt16(b, p) / 32000f, BitConverter.ToInt16(b, p + 2) / 32000f); s.color[i] = new Color32(b[p + 4], b[p + 5], b[p + 6], 255); s.size[i] = b[p + 7] / 64f; }
            return s;
        }
        public const int Most = 6000;
    }

    /// <summary>One frame of the library: a drawing or a picture (a PNG beside it), and the stars it becomes.</summary>
    public sealed class Frame
    {
        public string id = Guid.NewGuid().ToString("N").Substring(0, 12), name = "Picture";
        /// <summary>How many stars it is made of, whether its plain background is left out, and what becomes of its dark parts: gaps, or lit in a color.</summary>
        public int stars = 2600; public bool noBackground = true; public bool lightDark; public string dark = "#FFD696"; public long made = DateTime.UtcNow.Ticks;
        [JsonIgnore] public string Picture => Path.Combine(Library.Folder, "frames", id + ".png");
        [JsonIgnore] public string StarFile => Path.Combine(Library.Folder, "frames", id + ".stars");
        [JsonIgnore] Stars _s;
        [JsonIgnore] public Stars Stars { get { if (_s == null) { try { _s = File.Exists(StarFile) ? Stars.Unpack(File.ReadAllBytes(StarFile)) : new Stars(); } catch (Exception e) { Debug.LogWarning("[Fireworks] a frame would not open: " + e.Message); _s = new Stars(); } } return _s; } set => _s = value; }
    }

    /// <summary>One thing of a show: which firework, when it leaves its box, and how it is to be.</summary>
    public sealed class Item
    {
        public string id = Guid.NewGuid().ToString("N").Substring(0, 8);
        /// <summary>Seconds from the show's start to the moment it is lit.</summary>
        public float at;
        /// <summary>Which of the show's boxes it stands in (0 is the first).</summary>
        public int box;
        /// <summary>A kind's id (Kinds.All), "picture" for a frame.</summary>
        public string kind = "peony";
        /// <summary>The frame's id, when it is a picture; and whether its stars come gliding out of the picture before it instead of a rocket of their own.</summary>
        public string frame; public bool glide;
        /// <summary>How large it opens and how high it climbs (1 is the kind's own), how long it hangs there (seconds, for pictures).</summary>
        public float size = 1f, height = 1f, hold = 3f;
        /// <summary>Its colors, as #RRGGBB (empty: the kind's own).</summary>
        public string a = "", b = "", c = "";
        /// <summary>How many are sent up, and the seconds between them.</summary>
        public int count = 1; public float gap = 0.8f;
        /// <summary>Leaning over sideways, in degrees (0 is straight up), and which way round it leans (degrees, 0 is the box's front).</summary>
        public float lean, way;
        /// <summary>What a kind that writes says ("2027").</summary>
        public string words = "";
        /// <summary>For pictures, as a show tells it when it is made ready (Show.Told): seconds until the next picture glides out of this one (0: none does), and the one this glides out of.</summary>
        [JsonIgnore] public float until; [JsonIgnore] public Item from;
        public int seed = UnityEngine.Random.Range(1, 1000000);
        public Item Copy() { var i = JsonConvert.DeserializeObject<Item>(JsonConvert.SerializeObject(this)); i.id = Guid.NewGuid().ToString("N").Substring(0, 8); return i; }
    }

    /// <summary>A box of a show: which one of the world's (a placed thing's key), and what it is called on the timeline.</summary>
    public sealed class BoxOf
    {
        public string key = "", name = "Box";
        /// <summary>When it is no placed thing: how many meters to the right of where the show is started it stands (0: a few steps beside the first).</summary>
        public float aside;
    }

    public sealed class Show
    {
        public string id = Guid.NewGuid().ToString("N").Substring(0, 12), name = "My show"; public long made = DateTime.UtcNow.Ticks;
        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public List<BoxOf> boxes = new List<BoxOf> { new BoxOf { name = "Box 1" } };
        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public List<Item> items = new List<Item>();
        /// <summary>A sound file on this computer that plays along (empty: none), from which second of it, how loud.</summary>
        public string music = ""; public float musicFrom, musicLoud = 0.8f;
        /// <summary>Night comes while it plays.</summary>
        public bool night = true;
        /// <summary>The second of the show that falls on midnight, when it is set to start by itself (below 0: it isn't).</summary>
        public float midnight = -1f;
        /// <summary>All of it dimmer, 0.3 to 1.</summary>
        public float bright = 1f;
        [JsonIgnore] public float Length => items.Count == 0 ? 0f : items.Max(i => i.at + Kinds.Lasts(i));
        /// <summary>The picture a gliding one comes out of.</summary>
        public Item Before(Item i) => items.Where(x => x != i && x.at <= i.at && !string.IsNullOrEmpty(x.frame) && x.box == i.box).OrderByDescending(x => x.at).FirstOrDefault();
        /// <summary>The item as the kinds are to have it: a picture is told what it glides out of, and when the next one glides out of it.</summary>
        public Item Told(Item i)
        {
            if (string.IsNullOrEmpty(i.frame)) return i; var c = i.Copy(); if (i.glide) c.from = Before(i); var next = items.Where(x => x != i && x.glide && x.box == i.box && x.at >= i.at && !string.IsNullOrEmpty(x.frame) && Before(x) == i).OrderBy(x => x.at).FirstOrDefault(); if (next != null) c.until = Mathf.Max(0.01f, next.at - i.at); return c;
        }
        public Show Copy() { var s = JsonConvert.DeserializeObject<Show>(JsonConvert.SerializeObject(this)); s.id = Guid.NewGuid().ToString("N").Substring(0, 12); return s; }
    }

    /// <summary>
    /// My frames and shows, kept on this computer in a folder of their own beside the game's other things ("fireworks"), so they can be used
    /// again at any time and in anybody's world. Nothing is ever thrown away by itself: what is taken out goes to the folder "away" there.
    /// </summary>
    public static class Library
    {
        /// <summary>For tests: another folder.</summary>
        public static string TestFolder;
        static readonly bool Testing = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-autotest") >= 0;
        public static string Folder => TestFolder ?? Path.Combine(Testing ? Application.temporaryCachePath : Application.persistentDataPath, "fireworks");
        static List<Frame> _frames; static List<Show> _shows;
        public static event Action Changed;

        public static IReadOnlyList<Frame> Frames { get { Load(); return _frames; } }
        public static IReadOnlyList<Show> Shows { get { Load(); return _shows; } }
        public static Frame FrameOf(string id) { Load(); return _frames.Find(f => f.id == id) ?? OfReady(id); }
        /// <summary>One of mine, or one of the ready ones.</summary>
        public static Show ShowOf(string id) { Load(); return _shows.Find(s => s.id == id) ?? Ready.Of(id); }
        static readonly Dictionary<string, Frame> _ready = new Dictionary<string, Frame>();
        /// <summary>The pictures the ready shows have come with the game (Resources/Fireworks).</summary>
        static Frame OfReady(string id)
        {
            if (id == null || !id.StartsWith("ready_")) return null; if (_ready.TryGetValue(id, out var f)) return f; var t = Resources.Load<TextAsset>("Fireworks/" + id);
            return _ready[id] = t == null ? null : new Frame { id = id, name = char.ToUpperInvariant(id[6]) + id.Substring(7), made = 0, Stars = Stars.Unpack(t.bytes) };
        }

        /// <summary>Read again from the folder when it is next asked for (a companion's game: somebody may have made something since).</summary>
        public static void Fresh() { _frames = null; _shows = null; }
        static void Load()
        {
            if (_frames != null) return; _frames = new List<Frame>(); _shows = new List<Show>();
            try
            {
                Directory.CreateDirectory(Path.Combine(Folder, "frames")); Directory.CreateDirectory(Path.Combine(Folder, "shows"));
                foreach (var f in Directory.GetFiles(Path.Combine(Folder, "frames"), "*.json")) { try { _frames.Add(JsonConvert.DeserializeObject<Frame>(File.ReadAllText(f))); } catch (Exception e) { Debug.LogWarning("[Fireworks] " + Path.GetFileName(f) + ": " + e.Message); } }
                foreach (var f in Directory.GetFiles(Path.Combine(Folder, "shows"), "*.json")) { try { _shows.Add(JsonConvert.DeserializeObject<Show>(File.ReadAllText(f))); } catch (Exception e) { Debug.LogWarning("[Fireworks] " + Path.GetFileName(f) + ": " + e.Message); } }
            }
            catch (Exception e) { Debug.LogWarning("[Fireworks] the library would not open: " + e.Message); }
            _frames.RemoveAll(f => f == null); _shows.RemoveAll(s => s == null); _frames.Sort((x, y) => y.made.CompareTo(x.made)); _shows.Sort((x, y) => y.made.CompareTo(x.made));
        }

        static void Write(string path, byte[] what) { Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllBytes(path + ".new", what); if (File.Exists(path)) File.Replace(path + ".new", path, null); else File.Move(path + ".new", path); }

        /// <summary>Keeps a frame: its picture (PNG; null: as it was) and its stars.</summary>
        public static void Keep(Frame f, byte[] png, Stars stars)
        {
            Load(); if (png != null) Write(f.Picture, png); if (stars != null) { Write(f.StarFile, stars.Pack()); f.Stars = stars; }
            Write(Path.Combine(Folder, "frames", f.id + ".json"), System.Text.Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(f))); if (!_frames.Contains(f)) { _frames.RemoveAll(x => x.id == f.id); _frames.Insert(0, f); } Changed?.Invoke();
        }
        public static void Keep(Show s)
        {
            Load(); Write(Path.Combine(Folder, "shows", s.id + ".json"), System.Text.Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(s, Formatting.Indented))); if (!_shows.Contains(s)) { _shows.RemoveAll(x => x.id == s.id); _shows.Insert(0, s); } Changed?.Invoke();
        }
        /// <summary>Out of the library (asked first, by whoever calls this): its files go into "away", from where they can be brought back by hand.</summary>
        public static void TakeOut(Frame f) { Load(); _frames.Remove(f); foreach (var p in new[] { f.Picture, f.StarFile, Path.Combine(Folder, "frames", f.id + ".json") }) Away(p); Changed?.Invoke(); }
        public static void TakeOut(Show s) { Load(); _shows.Remove(s); Away(Path.Combine(Folder, "shows", s.id + ".json")); Changed?.Invoke(); }
        static void Away(string p) { try { if (!File.Exists(p)) return; var d = Path.Combine(Folder, "away"); Directory.CreateDirectory(d); var to = Path.Combine(d, Path.GetFileName(p)); if (File.Exists(to)) to += "." + DateTime.Now.Ticks; File.Move(p, to); } catch (Exception e) { Debug.LogWarning("[Fireworks] " + e.Message); } }
    }
}
