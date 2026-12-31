using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Together.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Together.Fireworks
{
    /// <summary>The studio's third page: every picture and every show there is, to be used again, and shows that come ready. A show goes to a friend as one file with its
    /// pictures in it, and comes from one the same way.</summary>
    public sealed partial class Studio
    {
        int _shelf; string _seek = ""; Roll _books; SkyView _lit; RawImage _litOn; Frame _litOf; bool _litOver; RectTransform _tools;

        void LibraryPage()
        {
            _waits.Clear(); _lit = null; _litOn = null; _litOver = false; var bar = Kit.Plate(_page, "Shelves", Kit.Panel, 24, 104, 1872, 78); Kit.Choose(bar.transform, new[] { "Pictures", "Shows", "Ready shows" }, _shelf, 14, 11, 560, 56, i => { _shelf = i; Shelf(); }, new[] { "Everything you drew or brought in", "Every show you made", "Shows that are ready to go up, or to be changed" }, 24);
            var look = Kit.Img(bar.transform, "Seek", Kit.Dim, Icons.Of("search")); Kit.Place(look.rectTransform, 604, 22, 34, 34); Kit.Field(bar.transform, _seek, "Find by name", 650, 11, 460, 56, 40, null, v => { if (v == _seek) return; _seek = v; Shelf(); }); _tools = Kit.Box(bar.transform, "Tools", 1130, 11, 728, 56); var under = Kit.Plate(_page, "Books", Kit.Panel, 24, 194, 1872, 868); _books = Kit.Scroll(under.transform, 20, 18, 1838, 832); Shelf();
        }

        bool Fits(string s) => string.IsNullOrWhiteSpace(_seek) || (s ?? "").IndexOf(_seek.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;
        void Shelf()
        {
            _lit = null; _litOn = null; _litOver = false; _waits.Clear(); _load.Clear(); Kit.Empty(_books.inside); _books.To(0, true); var t = _books.inside; Kit.Empty(_tools); if (_shelf == 1) { Kit.Press(_tools, "A new show", "plus", 0, 0, 220, 56, Kit.Hot, () => { Load(Fresh()); Turn(0); Note("A new show. The one before is kept here."); }, "Begins an empty show at this box; the one before is kept", 23); } if (_shelf != 2) Kit.Press(_tools, "Open a file from a friend", "bring", 388, 0, 340, 56, Kit.Idle, Bring, "A .fireworks file: a show with its pictures in it", 23);
            if (_shelf == 0)
            {
                var l = Library.Frames.Where(f => Fits(f.name)).ToList(); const float w = 214, h = 252, g = 14; for (int i = 0; i < l.Count; i++)
                {
                    var f = l[i]; var c = Kit.Press(t, null, null, i % 8 * (w + g), i / 8 * (h + g), w, h, Kit.Well, () => PictureCard(f)); var pic = Kit.Pic(c.transform, "Picture", null, 8, 8, w - 16, w - 16); Thumb(pic, f); Kit.Fit(Kit.Say(c.transform, f.name, 22, 8, w - 4, w - 16, 34, Kit.Ink, TextAnchor.MiddleCenter));
                    var p = c.gameObject.AddComponent<Pull>(); p.enter = _ => Light(pic, f); p.exit = _ => { if (_litOf == f) _litOver = false; };
                }
                _books.Tall((l.Count + 7) / 8 * (h + g)); if (l.Count == 0) Nothing(Library.Frames.Count == 0 ? "Nothing here yet. Everything you draw or bring in is kept here by itself." : "No picture has that in its name."); return;
            }
            var s = (_shelf == 1 ? Library.Shows : FireThings.Ready.Where(x => !x.name.StartsWith("Test"))).Where(x => Fits(x.name) || x.items.Any(i => !string.IsNullOrEmpty(i.words) && Fits(i.words))).ToList(); if (_shelf == 1) s = s.OrderByDescending(x => x == _show).ToList(); const float sw = 596, sh = 236, sg = 18; for (int n = 0; n < s.Count; n++)
            {
                var o = s[n]; bool mine = _shelf == 1; var c = Kit.Press(t, null, null, n % 3 * (sw + sg), n / 3 * (sh + sg), sw, sh, o == _show ? new Color(0.40f, 0.16f, 0.40f) : Kit.Well, () => ShowCard(o, mine), null); Kit.Fit(Kit.Say(c.transform, o.name, 27, 20, 12, sw - 200, 44, Kit.Ink)); Kit.Say(c.transform, o == _show ? "open now" : Kit.Clock(o.Length), 22, sw - 170, 12, 150, 44, Kit.Gold, TextAnchor.MiddleRight);
                float x = 20; foreach (var (kind, frame) in Faces(o)) { var pic = Kit.Pic(c.transform, "Looks", null, x, 62, 132, 110); Face(pic, kind, frame); x += 142; } Kit.Say(c.transform, About(o), 21, 20, 184, sw - 40, 36, Kit.Dim);
            }
            _books.Tall((s.Count + 2) / 3 * (sh + sg)); if (s.Count == 0) Nothing(_shelf == 1 ? (Library.Shows.Count == 0 ? "No shows yet. The one you are making is kept here by itself." : "No show has that in its name.") : "No ready show has that in its name.");
        }
        void Nothing(string s) => Kit.Say(_books.inside, s, 27, 300, 300, 1240, 120, Kit.Soft, TextAnchor.MiddleCenter);

        static string About(Show o) { int pics = o.items.Count(i => !string.IsNullOrEmpty(i.frame)), rest = o.items.Count - pics; var l = new List<string>(); if (pics > 0) l.Add(pics == 1 ? "1 picture" : pics + " pictures"); if (rest > 0) l.Add(rest == 1 ? "1 firework" : rest + " fireworks"); l.Add(o.boxes.Count == 1 ? "1 box" : o.boxes.Count + " boxes"); if (!string.IsNullOrEmpty(o.music)) l.Add("with music"); return string.Join(", ", l); }
        /// <summary>Four things a show is known by: its pictures first, then its kinds, the rarest first.</summary>
        static List<(string kind, string frame)> Faces(Show o)
        {
            var r = o.items.OrderBy(i => i.at).Where(i => !string.IsNullOrEmpty(i.frame) && Library.FrameOf(i.frame) != null).Select(i => ("picture", i.frame)).Distinct().Take(4).ToList(); foreach (var g in o.items.Where(i => string.IsNullOrEmpty(i.frame)).GroupBy(i => Kinds.Of(i.kind).id).OrderBy(g => g.Count())) { if (r.Count >= 4) break; r.Add((g.Key, null)); } return r;
        }
        void Face(RawImage pic, string kind, string frame) { if (frame != null) { pic.uvRect = new Rect(0, 0.08f, 1, 0.84f); Thumb(pic, Library.FrameOf(frame)); return; } var had = Looked(kind); if (had?.tex != null) { pic.texture = had.tex; pic.color = Color.white; } else _waits.Add((kind, pic)); }

        /// <summary>The picture under the pointer shows itself as stars.</summary>
        void Light(RawImage on, Frame f) { if (_lit == null) { _lit = SkyView.Make(Kit.Pic(on.transform, "As stars", null, 0, 0, 198, 198), 256, 256, false); _views.Add(_lit); } _lit.transform.SetParent(on.transform, false); Kit.Fill((RectTransform)_lit.transform); Still(_lit, f.Stars); _lit.image.color = new Color(1, 1, 1, 0); _litOn = on; _litOf = f; _litOver = true; }
        void LibraryTick() { _again = false; Looking(); if (_lit != null && _litOn != null) { var c = _lit.image.color; float a = Mathf.MoveTowards(c.a, _litOver ? 1 : 0, Time.unscaledDeltaTime * 3.5f); if (a != c.a) { c.a = a; _lit.image.color = c; } } }

        // ------------------------------------------------------------------ one picture, one show

        void PictureCard(Frame f)
        {
            var c = Pop(1000, 620); var t = c.transform; var pic = Kit.Pic(t, "Picture", null, 30, 30, 460, 460); Thumb(pic, f); var stars = Kit.Pic(t, "Stars", null, 510, 30, 460, 460); var v = SkyView.Make(stars, 460, 460, false); Still(v, f.Stars);
            Kit.Field(t, f.name, "Its name", 30, 516, 300, 64, 40, x => { if (x.Trim().Length == 0 || x.Trim() == f.name) return; f.name = x.Trim(); Library.Keep(f, null, null); Shelf(); }); int used = Library.Shows.Count(s => s.items.Any(i => i.frame == f.id));
            Kit.Press(t, "Use it in this show", "plus", 346, 516, 290, 64, Kit.Hot, () => { Popped(null); AddPicture(f); Turn(0); Note("It is on the pile."); }, "It goes on the pile of the show that is open", 24); Kit.Press(t, "Take out", "clear", 650, 516, 170, 64, Kit.Idle, () => Ask("Take \"" + f.name + "\" out of your library?", used == 0 ? "No show uses it. Its files go to a folder named away, beside the library." : (used == 1 ? "One show uses it" : used + " shows use it") + " and will miss it. Its files go to a folder named away, beside the library.", "Take it out", "Keep it", () => { Library.TakeOut(f); _small.Remove(f.Picture); Shelf(); }), null, 24); Kit.Press(t, "Close", null, 834, 516, 136, 64, Kit.Idle, () => Popped(null));
        }

        void ShowCard(Show o, bool mine)
        {
            var c = Pop(860, 560); var t = c.transform; if (mine) Kit.Field(t, o.name, "Its name", 40, 30, 600, 60, 40, x => { if (x.Trim().Length == 0 || x.Trim() == o.name) return; if (o == _show) { Edit(() => o.name = x.Trim()); _name.SetTextWithoutNotify(o.name); } else { o.name = x.Trim(); Library.Keep(o); } Shelf(); }); else Kit.Say(t, o.name, 34, 40, 30, 600, 60, Kit.Ink); Kit.Press(t, "Close", "close", 670, 30, 150, 60, Kit.Idle, () => Popped(null), null, 23);
            float x0 = 40; foreach (var (kind, frame) in Faces(o)) { Face(Kit.Pic(t, "Looks", null, x0, 116, 186, 155), kind, frame); x0 += 198; } Kit.Say(t, About(o) + ", " + Kit.Clock(o.Length) + " long.", 24, 40, 284, 780, 44, Kit.Gold);
            if (!mine) { Kit.Press(t, "Use it at this box", "check", 40, 356, 780, 78, Kit.Hot, () => { Popped(null); var s = o.Copy(); s.made = DateTime.UtcNow.Ticks; Stand_(s, true); s.boxes = s.boxes.Select(b => new BoxOf { key = b.key, name = b.name, aside = b.aside }).ToList(); Opened(s); Note("It is yours now: change whatever you like, or press Go."); }, "You get a copy to change as you like", 28); Kit.Say(t, "It becomes one of your shows. The ready one stays as it is.", 23, 40, 450, 780, 40, Kit.Dim, TextAnchor.MiddleCenter); return; }
            var open = Kit.Press(t, o == _show ? "It is open now" : "Open it here", "check", 40, 346, 384, 74, Kit.Hot, () => { Popped(null); Stand_(o, false); Opened(o); }, "To change it, or to send it up from this box", 26); open.Off = o == _show; Kit.Press(t, "Make a copy", "copy", 436, 346, 384, 74, Kit.Idle, () => { Popped(null); var s = o.Copy(); s.name = Short(o.name, 34) + " copy"; s.made = DateTime.UtcNow.Ticks; Library.Keep(s); Shelf(); }, "The same show once more, to change a little", 26);
            Kit.Press(t, "Save it as a file for a friend", "send", 40, 432, 520, 74, Kit.Idle, () => { Popped(null); SendOut(o); }, "One file with the show and all its pictures in it. You choose where it goes.", 26); var no = Kit.Press(t, "Take out", "clear", 572, 432, 248, 74, Kit.Idle, () => Ask("Take \"" + o.name + "\" out of your library?", "Its file goes to a folder named away, beside the library. Its pictures stay.", "Take it out", "Keep it", () => { if (StudioRunner.Armed == o.id) StudioRunner.Disarm(); Library.TakeOut(o); Shelf(); }), o == _show ? "Open another show first" : null, 26); no.Off = o == _show;
        }
        /// <summary>A show that has never stood here gets this box: in place of its first one that isn't in the world (or of the first, if all of them are to be new).</summary>
        void Stand_(Show s, bool anew) { if (s.boxes.Count == 0) s.boxes.Add(new BoxOf { name = "Box 1" }); if (string.IsNullOrEmpty(_box.key) || s.boxes.Any(b => b.key == _box.key)) return; var b0 = anew ? s.boxes[0] : s.boxes.Find(b => FireBox.ByKey(b.key) == null); if (b0 != null) b0.key = _box.key; else s.boxes.Add(new BoxOf { key = _box.key, name = "Box " + (s.boxes.Count + 1) }); }
        void Opened(Show s) { Load(s); _dirty = true; _firstLook = true; _cursor = 0; Turn(s.items.Count > 0 && s.items.All(i => !string.IsNullOrEmpty(i.frame)) ? 0 : 1); }

        // ------------------------------------------------------------------ one file

        const long MostFile = 200L << 20, MostAll = 300L << 20; const int MostFrames = 400;

        void SendOut(Show s)
        {
            if (s == _show) { _dirty = true; Save(); } var o = s.Copy(); var ids = o.items.Where(i => !string.IsNullOrEmpty(i.frame)).Select(i => i.frame).Distinct().Take(MostFrames).ToList(); var frames = ids.Select(Library.FrameOf).Where(f => f != null).ToList(); o.music = ""; foreach (var b in o.boxes) b.key = "";
            Files.Save("Save the show as a file", Safe(s.name) + ".fireworks", path =>
            {
                Task.Run(() =>
                {
                    string no = null; try
                    {
                        string part = path + ".part"; using (var file = File.Create(part)) using (var z = new ZipArchive(file, ZipArchiveMode.Create)) { void Put(string name, byte[] b, bool pack) { using var w = z.CreateEntry(name, pack ? System.IO.Compression.CompressionLevel.Optimal : System.IO.Compression.CompressionLevel.NoCompression).Open(); w.Write(b, 0, b.Length); } Put("show.json", Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(o, Formatting.Indented)), true); foreach (var f in frames) { Put("frames/" + f.id + ".json", Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(f)), true); if (File.Exists(f.Picture)) Put("frames/" + f.id + ".png", File.ReadAllBytes(f.Picture), false); if (File.Exists(f.StarFile)) Put("frames/" + f.id + ".stars", File.ReadAllBytes(f.StarFile), true); } }
                        if (File.Exists(path)) File.Replace(part, path, null); else File.Move(part, path);
                    }
                    catch (Exception e) { no = e.Message; } Files.Later(() => { if (this != null) Note(no == null ? "Saved as " + Path.GetFileName(path) + "." : "It could not be saved: " + no); });
                });
            });
        }
        static string Safe(string s) { var bad = Path.GetInvalidFileNameChars(); var r = new string((s ?? "").Where(c => !bad.Contains(c) && c != '.').ToArray()).Trim(); return r.Length == 0 ? "My show" : r; }

        /// <summary>What was in a file: a show and its pictures, all with new names of their own.</summary>
        internal sealed class Parcel { public Show show; public List<(Frame f, byte[] png, Stars stars)> frames = new List<(Frame, byte[], Stars)>(); }

        void Bring() => Files.Open("Open a show", Files.ShowKinds, "public.data", Environment.SpecialFolder.MyDocuments, p =>
        {
            Note("Opening it..."); Task.Run(() =>
            {
                Parcel got = null; string no = null; try { if (new FileInfo(p).Length > MostFile) no = "That file is too large to be a show."; else using (var s = File.OpenRead(p)) got = Unpacked(s); } catch (Exception e) { Debug.LogWarning("[Fireworks] a file from a friend: " + e.Message); no = "That file isn't a fireworks show, or something in it is broken."; }
                Files.Later(() => { if (no == null) try { foreach (var (f, png, stars) in got.frames) Library.Keep(f, png, stars); foreach (var i in got.show.items) i.seed = i.seed == 0 ? 1 : i.seed; Library.Keep(got.show); } catch (Exception e) { no = "It could not be kept: " + e.Message; } if (this == null) return; if (no != null) { Note(no); return; } _shelf = 1; Turn(2); Note("\"" + got.show.name + "\" is among your shows now, with " + (got.frames.Count == 1 ? "1 picture." : got.frames.Count + " pictures.")); });
            });
        });

        /// <summary>Reads such a file and believes nothing in it: only the names it should have are looked for, nothing is written by a name from the file, everything has a most it
        /// may be, and every number is put within what it can be.</summary>
        internal static Parcel Unpacked(Stream from)
        {
            using var z = new ZipArchive(from, ZipArchiveMode.Read); if (z.Entries.Count > MostFrames * 3 + 8) throw new InvalidDataException("too much in it"); long all = 0;
            byte[] Read(string name, long most) { var e = z.GetEntry(name); if (e == null) return null; if (e.Length > most) throw new InvalidDataException(name.Length > 60 ? "too large" : name + " is too large"); using var s = e.Open(); var m = new MemoryStream(); var b = new byte[65536]; int n; while ((n = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); all += n; if (m.Length > most || all > MostAll) throw new InvalidDataException("too large"); } return m.ToArray(); }
            var js = Read("show.json", 8 << 20) ?? throw new InvalidDataException("no show in it"); var show = JsonConvert.DeserializeObject<Show>(Encoding.UTF8.GetString(js)) ?? throw new InvalidDataException("an empty show"); show.items ??= new List<Item>(); show.items.RemoveAll(i => i == null); if (show.items.Count > 4000) throw new InvalidDataException("too many things"); var p = new Parcel { show = show }; var names = new Dictionary<string, string>();
            foreach (var id in show.items.Select(i => i.frame).Where(f => !string.IsNullOrEmpty(f)).Distinct().Take(MostFrames).ToList())
            {
                if (id.Length > 40 || !id.All(c => c < 128 && char.IsLetterOrDigit(c))) continue; var png = Read("frames/" + id + ".png", 40 << 20); var sb = Read("frames/" + id + ".stars", 3 + Together.Fireworks.Stars.Most * 8); var fj = Read("frames/" + id + ".json", 65536); if (png == null || !Pictures.Size(png, out int w, out int h, out bool native, out _) || !native || w > 4096 || h > 4096) continue;
                Frame old = null; try { if (fj != null) old = JsonConvert.DeserializeObject<Frame>(Encoding.UTF8.GetString(fj)); } catch (JsonException) { } var f = new Frame { name = Clean(old?.name, 40, "Picture"), stars = Mathf.Clamp(old?.stars ?? 2600, 200, 5000), noBackground = old?.noBackground ?? true, lightDark = old?.lightDark ?? false, dark = Hue(old?.dark, "#FFD696") }; var stars = Together.Fireworks.Stars.Unpack(sb); for (int i = 0; i < stars.Count; i++) stars.at[i] = new Vector2(Mathf.Clamp(stars.at[i].x, -1, 1), Mathf.Clamp(stars.at[i].y, -1, 1)); names[id] = f.id; p.frames.Add((f, png, stars));
            }
            show.id = Guid.NewGuid().ToString("N").Substring(0, 12); show.name = Clean(show.name, 40, "A show"); show.made = DateTime.UtcNow.Ticks; show.music = ""; show.musicFrom = 0; show.musicLoud = 0.8f; show.midnight = F(show.midnight, -1, 7200, -1); show.bright = F(show.bright, 0.3f, 1, 1); show.boxes = (show.boxes ?? new List<BoxOf>()).Where(b => b != null).Take(60).Select((b, n) => new BoxOf { key = "", name = Clean(b.name, 24, "Box " + (n + 1)), aside = float.IsFinite(b.aside) ? Mathf.Clamp(b.aside, -400f, 400f) : 0f }).ToList(); if (show.boxes.Count == 0) show.boxes.Add(new BoxOf { name = "Box 1" });
            show.items.RemoveAll(i => !string.IsNullOrEmpty(i.frame) && !names.ContainsKey(i.frame) || string.IsNullOrEmpty(i.frame) && Kinds.Of(i.kind).picture); foreach (var i in show.items)
            {
                i.id = Guid.NewGuid().ToString("N").Substring(0, 8); i.frame = string.IsNullOrEmpty(i.frame) ? null : names[i.frame]; i.kind = i.frame != null ? "picture" : Kinds.Of(i.kind).id; i.glide &= i.frame != null; i.at = F(i.at, 0, 7200, 0); i.box = Mathf.Clamp(i.box, 0, show.boxes.Count - 1); i.size = F(i.size, 0.3f, 3, 1); i.height = F(i.height, 0.3f, 2, 1); i.hold = F(i.hold, 0.5f, 30, 3); i.count = Mathf.Clamp(i.count, 1, 60); i.gap = F(i.gap, 0.15f, 30, 0.8f); i.lean = F(i.lean, -60, 60, 0); i.way = F(i.way, -360, 360, 0); i.a = Hue(i.a, ""); i.b = Hue(i.b, ""); i.c = Hue(i.c, ""); i.words = Clean(i.words, 90, "");
            }
            return p;
        }
        static float F(float v, float lo, float hi, float els) => float.IsNaN(v) || float.IsInfinity(v) ? els : Mathf.Clamp(v, lo, hi);
        static string Clean(string s, int most, string els) { s = new string((s ?? "").Where(c => !char.IsControl(c)).Take(most).ToArray()).Trim(); return s.Length == 0 ? els : s; }
        static string Hue(string s, string els) => s != null && s.Length == 7 && s[0] == '#' && s.Skip(1).All(Uri.IsHexDigit) ? s : els;
    }
}
