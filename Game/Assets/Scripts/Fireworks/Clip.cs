using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Together.UI;
using UnityEngine;

namespace Together.Fireworks
{
    /// <summary>What lies on the computer's clipboard, if it is a picture (or a picture file somebody copied). Looked at only in the moment the player asks for it, on a thread of its own. Windows only.</summary>
    public static class Clip
    {
        public static bool Can => Platform.IsWindows;
        public static bool Busy { get; private set; }

        [DllImport("user32.dll", SetLastError = true)] static extern bool OpenClipboard(IntPtr w);
        [DllImport("user32.dll")] static extern bool CloseClipboard();
        [DllImport("user32.dll")] static extern bool IsClipboardFormatAvailable(uint f);
        [DllImport("user32.dll")] static extern IntPtr GetClipboardData(uint f);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterClipboardFormatW(string n);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr h);
        [DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr h);
        [DllImport("kernel32.dll")] static extern UIntPtr GlobalSize(IntPtr h);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern uint DragQueryFileW(IntPtr h, uint i, StringBuilder s, uint n);
        const uint Dib = 8, Drop = 15, DibV5 = 17; const long Most = 260L * 1024 * 1024;

        /// <summary>then: on the main thread (through Studio): a file's bytes, or a picture already opened, or why there is none.</summary>
        public static void Read(Action<byte[], Sheet, string> then)
        {
            if (!Can || Busy) return; Busy = true; var th = new Thread(() =>
            {
                byte[] file = null; Sheet open = null; string no = null; try { Look(ref file, ref open); if (file == null && open == null) no = "There is no picture to paste. Copy one first, then try again."; } catch (Exception e) { UnityEngine.Debug.LogWarning("[Fireworks] clipboard: " + e.Message); no = "The copied picture would not open."; }
                Files.Later(() => { Busy = false; then(file, open, no); });
            }) { IsBackground = true, Name = "clipboard" }; th.SetApartmentState(ApartmentState.STA); th.Start();
        }

        static void Look(ref byte[] file, ref Sheet open)
        {
            bool in_ = false; for (int i = 0; i < 12 && !(in_ = OpenClipboard(IntPtr.Zero)); i++) Thread.Sleep(25); if (!in_) return; byte[] dib = null; string path = null; try
            {
                uint png = RegisterClipboardFormatW("PNG"); if (png != 0 && IsClipboardFormatAvailable(png)) file = Bytes(png); if (file != null) return;
                if (IsClipboardFormatAvailable(Drop)) { var h = GetClipboardData(Drop); if (h != IntPtr.Zero && DragQueryFileW(h, 0xFFFFFFFF, null, 0) > 0) { var sb = new StringBuilder(1024); if (DragQueryFileW(h, 0, sb, 1024) > 0) path = sb.ToString(); } }
                if (path == null) dib = IsClipboardFormatAvailable(DibV5) ? Bytes(DibV5) : IsClipboardFormatAvailable(Dib) ? Bytes(Dib) : null;
            }
            finally { CloseClipboard(); }
            if (path != null) { if (Pictures.Named(path) && File.Exists(path) && new FileInfo(path).Length <= Pictures.MostBytes) file = File.ReadAllBytes(path); } else if (dib != null) open = FromDib(dib);
        }
        static byte[] Bytes(uint f) { var h = GetClipboardData(f); if (h == IntPtr.Zero) return null; long n = (long)GlobalSize(h).ToUInt64(); if (n < 40 || n > Most) return null; var p = GlobalLock(h); if (p == IntPtr.Zero) return null; try { var b = new byte[n]; Marshal.Copy(p, b, 0, (int)n); return b; } finally { GlobalUnlock(h); } }

        /// <summary>A Windows bitmap as it lies in memory (24 or 32 bits a dot, right way up or upside down). Anything else, or anything odd: null.</summary>
        public static Sheet FromDib(byte[] b)
        {
            if (b == null || b.Length < 40) return null; int I(int o) => BitConverter.ToInt32(b, o); int head = I(0), w = I(4), h = I(8), bits = BitConverter.ToInt16(b, 14), how = I(16), used = I(32); bool down = h < 0; if (down) h = -h; if (head < 40 || head > 1024 || w <= 0 || h <= 0 || w > Pictures.MostSide || h > Pictures.MostSide || (long)w * h > Pictures.MostDots || bits != 24 && bits != 32 || how != 0 && how != 3) return null;
            uint mr = 0xFF0000, mg = 0xFF00, mb = 0xFF, ma = 0xFF000000; int at = head; if (how == 3) { if (bits != 32 || b.Length < 52) return null; mr = (uint)I(40); mg = (uint)I(44); mb = (uint)I(48); ma = head >= 56 ? (uint)I(52) : 0; if (head == 40) at += 12; } else if (used > 0 && used <= 256) at += used * 4;
            int row = (w * bits / 8 + 3) / 4 * 4; if ((long)at + (long)row * h > b.Length) { if (how == 3 && head > 40 && (long)at + (long)row * h > b.Length) return null; return null; } int Shift(uint m) { if (m == 0) return 0; int s = 0; while ((m & 1) == 0) { m >>= 1; s++; } return s; } int sr = Shift(mr), sg = Shift(mg), sb = Shift(mb), sa = Shift(ma); if (bits == 32 && (mr >> sr != 255 || mg >> sg != 255 || mb >> sb != 255)) return null;
            var px = new Color32[w * h]; bool any = false; for (int y = 0; y < h; y++) { int o = at + (down ? h - 1 - y : y) * row; for (int x = 0; x < w; x++) { if (bits == 24) { px[y * w + x] = new Color32(b[o + 2], b[o + 1], b[o], 255); o += 3; } else { uint v = BitConverter.ToUInt32(b, o); byte a = ma != 0 ? (byte)((v & ma) >> sa) : (byte)255; any |= a != 0; px[y * w + x] = new Color32((byte)((v & mr) >> sr), (byte)((v & mg) >> sg), (byte)((v & mb) >> sb), a); o += 4; } } }
            if (bits == 32 && !any) for (int i = 0; i < px.Length; i++) px[i].a = 255; return new Sheet { px = px, w = w, h = h };
        }
    }

    /// <summary>An opened picture: its dots, rows from the bottom up.</summary>
    public sealed class Sheet { public Color32[] px; public int w, h; }

    /// <summary>Opening pictures that come from anywhere: looked at before they are opened, turned the way a camera meant them, never larger than is of use.</summary>
    public static class Pictures
    {
        public const long MostBytes = 60L * 1024 * 1024; public const int MostSide = 16000; public const long MostDots = 90L * 1000 * 1000; const int Useful = 2048;
        public static bool Named(string p) { var e = Path.GetExtension(p ?? "").ToLowerInvariant(); return e == ".png" || e == ".jpg" || e == ".jpeg" || e == ".webp" || e == ".bmp" || e == ".gif"; }

        /// <summary>How large it says it is, and what it is; false: not a picture we can open.</summary>
        public static bool Size(byte[] b, out int w, out int h, out bool native, out int turned)
        {
            w = h = 0; native = false; turned = 1; if (b == null || b.Length < 24) return false;
            if (b[0] == 0x89 && b[1] == 'P' && b[2] == 'N' && b[3] == 'G') { w = b[16] << 24 | b[17] << 16 | b[18] << 8 | b[19]; h = b[20] << 24 | b[21] << 16 | b[22] << 8 | b[23]; native = true; return w > 0 && h > 0; }
            if (b[0] == 0xFF && b[1] == 0xD8)
            {
                native = true; int i = 2; while (i + 9 < b.Length) { if (b[i] != 0xFF) { i++; continue; } int m = b[i + 1]; if (m == 0xFF) { i++; continue; } if (m == 0x01 || m >= 0xD0 && m <= 0xD9) { i += 2; continue; } int len = b[i + 2] << 8 | b[i + 3]; if (len < 2) return false; if (m == 0xE1) turned = Turned(b, i + 4, Math.Min(b.Length, i + 2 + len)); if (m >= 0xC0 && m <= 0xCF && m != 0xC4 && m != 0xC8 && m != 0xCC) { h = b[i + 5] << 8 | b[i + 6]; w = b[i + 7] << 8 | b[i + 8]; return w > 0 && h > 0; } i += 2 + len; } return false;
            }
            if (b[0] == 'G' && b[1] == 'I' && b[2] == 'F') { w = b[6] | b[7] << 8; h = b[8] | b[9] << 8; return w > 0 && h > 0; }
            if (b[0] == 'B' && b[1] == 'M' && b.Length > 26) { w = BitConverter.ToInt32(b, 18); h = Math.Abs(BitConverter.ToInt32(b, 22)); return w > 0 && h > 0; }
            if (b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[8] == 'W' && b[9] == 'E' && b[10] == 'B') { w = h = 1; return true; }
            return false;
        }
        // which way up a camera held it (the number 0x0112 in what it writes along)
        static int Turned(byte[] b, int at, int end)
        {
            if (end - at < 20 || b[at] != 'E' || b[at + 1] != 'x' || b[at + 2] != 'i' || b[at + 3] != 'f') return 1; int t = at + 6; bool small = b[t] == 'I'; int U2(int o) => o + 1 >= end ? 0 : small ? b[o] | b[o + 1] << 8 : b[o] << 8 | b[o + 1]; int U4(int o) => o + 3 >= end ? 0 : small ? b[o] | b[o + 1] << 8 | b[o + 2] << 16 | b[o + 3] << 24 : b[o] << 24 | b[o + 1] << 16 | b[o + 2] << 8 | b[o + 3];
            int dir = U4(t + 4); if (dir < 8 || dir > end - t - 2) return 1; int n = Math.Min(U2(t + dir), 200); for (int i = 0; i < n; i++) { int e = t + dir + 2 + i * 12; if (e + 12 > end) break; if (U2(e) == 0x0112) { int v = U2(e + 8); return v >= 1 && v <= 8 ? v : 1; } } return 1;
        }

        /// <summary>On the main thread. no: what to tell the player when it can't be opened.</summary>
        public static Sheet Open(byte[] b, out string no)
        {
            no = null; if (b == null || b.Length == 0) { no = "That file is empty."; return null; } if (b.Length > MostBytes) { no = "That file is too large. Pictures up to 60 MB work."; return null; }
            if (!Size(b, out int w, out int h, out bool native, out int turned)) { no = "That isn't a picture this can open. JPG and PNG work best."; return null; } if (w > MostSide || h > MostSide || (long)w * h > MostDots) { no = $"That picture is too large ({w} by {h}). Make it smaller first."; return null; } if (w < 4 && w != 1 || h < 4 && h != 1) { no = "That picture is too small."; return null; }
            if (!native) { b = Other(b); if (b == null || !Size(b, out w, out h, out _, out _) || (long)w * h > MostDots) { no = "That kind of picture would not open. JPG and PNG work best."; return null; } }
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false); try { if (!t.LoadImage(b, false) || t.width < 4 || t.height < 4) { no = "That picture would not open. It may be damaged."; return null; } var s = new Sheet { px = t.GetPixels32(), w = t.width, h = t.height }; while (Math.Max(s.w, s.h) >= Useful * 2) s.px = Drawing.Half(s.px, ref s.w, ref s.h); return turned > 1 ? Right(s, turned) : s; }
            catch (Exception e) { UnityEngine.Debug.LogWarning("[Fireworks] picture: " + e.Message); no = "That picture would not open."; return null; } finally { UnityEngine.Object.Destroy(t); }
        }
        /// <summary>The other kinds through the game's own ffmpeg, from and to files of our own naming.</summary>
        static byte[] Other(byte[] b)
        {
            if (!Media.Ffmpeg.Available) return null; string a = Path.Combine(Library.Folder, "work", Guid.NewGuid().ToString("N")), c = a + ".png"; try { Directory.CreateDirectory(Path.GetDirectoryName(a)); string kind = b[0] == 'G' ? "gif" : b[0] == 'B' ? "bmp_pipe" : "webp_pipe"; File.WriteAllBytes(a, b); return Media.Playable.Run($"-protocol_whitelist file,pipe -f {kind} -i \"{a}\" -frames:v 1 -vf \"scale='min(2048,iw)':-1\" -pix_fmt rgba \"{c}\"", 15000) && File.Exists(c) ? File.ReadAllBytes(c) : null; }
            catch (Exception e) { UnityEngine.Debug.LogWarning("[Fireworks] picture: " + e.Message); return null; } finally { try { File.Delete(a); File.Delete(c); } catch (Exception) { } }
        }
        static Sheet Right(Sheet s, int t)
        {
            int w = s.w, h = s.h; bool side = t >= 5; int W = side ? h : w, H = side ? w : h; var r = new Color32[W * H]; for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                int top = H - 1 - y, u, v; switch (t) { case 2: u = w - 1 - x; v = top; break; case 3: u = w - 1 - x; v = h - 1 - top; break; case 4: u = x; v = h - 1 - top; break; case 5: u = top; v = x; break; case 6: u = top; v = h - 1 - x; break; case 7: u = w - 1 - top; v = h - 1 - x; break; default: u = w - 1 - top; v = x; break; }
                r[y * W + x] = s.px[(h - 1 - v) * w + u];
            }
            return new Sheet { px = r, w = W, h = H };
        }
    }

    /// <summary>The computer's own windows for choosing a file, on a thread, so that the game goes on behind them; and a way back to the main thread for whatever works elsewhere.</summary>
    public static class Files
    {
        static readonly Queue<Action> _later = new Queue<Action>();
        public static void Later(Action a) { lock (_later) _later.Enqueue(a); }
        /// <summary>Every frame, on the main thread.</summary>
        public static void Tick() { while (true) { Action a; lock (_later) { if (_later.Count == 0) return; a = _later.Dequeue(); } try { a(); } catch (Exception e) { UnityEngine.Debug.LogException(e); } } }

        /// <summary>One of the computer's windows is open: the keys are its.</summary>
        public static bool Asking { get; private set; }
        public const string PictureKinds = "Pictures\0*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.gif\0\0", MusicKinds = "Music\0*.mp3;*.ogg;*.wav;*.flac;*.m4a;*.opus\0\0", ShowKinds = "Fireworks shows\0*.fireworks\0\0";

        public static void Open(string title, string kinds, string mac, Environment.SpecialFolder start, Action<string> then) { if (Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-autotest") >= 0) return; string from = Environment.GetFolderPath(start); Ask(() => Platform.PickFile(title, kinds, mac, from), then); }
        public static void Save(string title, string name, Action<string> then) { if (Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-autotest") >= 0) return; string from = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); Ask(() => Platform.IsWindows ? SaveWindows(title, name, from) : Platform.IsMac ? SaveMac(title, name) : SaveLinux(title, name, from), then); }
        static void Ask(Func<string> how, Action<string> then)
        {
            if (Asking) return; Asking = true; FilePicker.Owner = !Platform.IsWindows ? IntPtr.Zero : FilePicker.GameWindow(); _owner = FilePicker.Owner; var th = new Thread(() => { string got = null; try { got = how(); } catch (Exception e) { UnityEngine.Debug.LogWarning("[Fireworks] choosing a file: " + e.Message); } Later(() => { Asking = false; if (!string.IsNullOrEmpty(got)) then(got); }); }) { IsBackground = true, Name = "choosing a file" }; if (Platform.IsWindows) th.SetApartmentState(ApartmentState.STA); th.Start();
        }
        static IntPtr _owner;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        class SaveName { public int size = Marshal.SizeOf(typeof(SaveName)); public IntPtr owner, instance; public string filter, custom; public int maxCustom, index; public string file; public int maxFile; public string fileTitle; public int maxTitle; public string dir, title; public int flags; public short offset, ext; public string defExt; public IntPtr data, hook; public string template; public IntPtr reserved; public int reserved2, flagsEx; }
        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetSaveFileNameW")] static extern bool GetSaveFileName([In, Out] SaveName n);
        static string SaveWindows(string title, string name, string from)
        {
            var n = new SaveName { owner = _owner, filter = ShowKinds, file = name.PadRight(1024, '\0'), maxFile = 1024, fileTitle = new string('\0', 256), maxTitle = 256, dir = from, title = title, defExt = "fireworks", flags = 0x00080000 | 0x00000800 | 0x00000002 | 0x00000008 }; if (!GetSaveFileName(n)) return null; int z = n.file.IndexOf('\0'); return z >= 0 ? n.file.Substring(0, z) : n.file;
        }
        static string Run(string exe, params string[] args) { var i = new ProcessStartInfo { FileName = exe, RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true }; foreach (var a in args) i.ArgumentList.Add(a); using var p = Process.Start(i); string s = p.StandardOutput.ReadToEnd().Trim(); p.WaitForExit(); return string.IsNullOrEmpty(s) ? null : s; }
        static string Quoted(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        static string Ended(string p) => p == null || p.EndsWith(".fireworks", StringComparison.OrdinalIgnoreCase) ? p : p + ".fireworks";
        static string SaveMac(string title, string name) => Ended(Run("/usr/bin/osascript", "-e", $"POSIX path of (choose file name with prompt {Quoted(title)} default name {Quoted(name)})"));
        static string SaveLinux(string title, string name, string from) { var z = Platform.FindTool("Tools", "zenity"); if (z != null) return Ended(Run(z, "--file-selection", "--save", "--confirm-overwrite", "--title=" + title, "--filename=" + Path.Combine(from, name))); var k = Platform.FindTool("Tools", "kdialog"); return k != null ? Ended(Run(k, "--title", title, "--getsavefilename", Path.Combine(from, name))) : null; }
    }
}
