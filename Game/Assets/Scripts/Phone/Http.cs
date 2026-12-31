using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Together.Phone
{
    /// <summary>One request to the game's little web server.</summary>
    public class HttpRequest
    {
        public string Method = "GET", Path = "/", Query = "";
        public Dictionary<string, string> Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public byte[] Body = Array.Empty<byte>();
        public string Text => Encoding.UTF8.GetString(Body);
        public string Header(string k) => Headers.TryGetValue(k, out var v) ? v : null;

        public string Param(string name)
        {
            foreach (var part in Query.Split('&'))
            {
                int eq = part.IndexOf('=');
                string k = eq < 0 ? part : part.Substring(0, eq);
                if (Uri.UnescapeDataString(k.Replace('+', ' ')) == name)
                    return eq < 0 ? "" : Uri.UnescapeDataString(part.Substring(eq + 1).Replace('+', ' '));
            }
            return null;
        }
    }

    /// <summary>The answer to one request. Streamed answers (a live camera) write to the connection themselves.</summary>
    public class HttpResponse
    {
        public int Status = 200;
        public string Type = "text/plain; charset=utf-8";
        public byte[] Body = Array.Empty<byte>();
        public Dictionary<string, string> Headers = new Dictionary<string, string>();
        /// <summary>When set, the server hands the open connection to this instead of sending Body.</summary>
        public Action<Stream> Stream;

        public static HttpResponse Text(string s, int status = 200, string type = "text/plain; charset=utf-8")
            => new HttpResponse { Status = status, Type = type, Body = Encoding.UTF8.GetBytes(s ?? "") };
        public static HttpResponse Json(string json, int status = 200) => Text(json, status, "application/json; charset=utf-8");
        public static HttpResponse Bytes(byte[] b, string type) => new HttpResponse { Type = type, Body = b ?? Array.Empty<byte>() };
        public static HttpResponse NotFound() => Text("Not found", 404);
        public static HttpResponse Forbidden() => Text("Not allowed", 403);
        public static HttpResponse Redirect(string to) { var r = Text("", 303); r.Headers["Location"] = to; return r; }
    }

    /// <summary>
    /// A small HTTP/1.1 server on the computer's loopback address only (nothing outside this computer can reach it),
    /// used by the phone's screen and the in-game websites. One thread per connection; handlers may be async.
    /// </summary>
    public class HttpServer
    {
        public int Port { get; private set; }
        readonly Func<HttpRequest, Task<HttpResponse>> _handle;
        readonly string _name;
        TcpListener _listener;
        volatile bool _running;
        public const int MaxBody = 64 * 1024 * 1024;

        public HttpServer(string name, Func<HttpRequest, Task<HttpResponse>> handle) { _name = name; _handle = handle; }

        public void Start()
        {
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _running = true;
            new Thread(Accept) { IsBackground = true, Name = _name }.Start();
        }

        public void Stop()
        {
            _running = false;
            try { _listener?.Stop(); } catch (Exception) { }
        }

        void Accept()
        {
            while (_running)
            {
                TcpClient c;
                try { c = _listener.AcceptTcpClient(); } catch (Exception) { return; }
                new Thread(() => Serve(c)) { IsBackground = true, Name = _name + " request" }.Start();
            }
        }

        void Serve(TcpClient c)
        {
            try
            {
                using (c)
                using (var s = c.GetStream())
                {
                    c.ReceiveTimeout = 30000;
                    var req = Read(s);
                    if (req == null) return;
                    HttpResponse res;
                    try { res = _handle(req).GetAwaiter().GetResult() ?? HttpResponse.NotFound(); }
                    catch (Exception e) { Debug.LogWarning($"[{_name}] {req.Method} {req.Path}: {e.Message}"); res = HttpResponse.Text("Something went wrong", 500); }
                    Range(req, res);
                    Write(s, res);
                }
            }
            catch (Exception) { }
        }

        static HttpRequest Read(Stream s)
        {
            // headers, byte by byte up to the blank line (requests here are small; bodies are read whole after)
            var head = new MemoryStream();
            int matched = 0;
            while (true)
            {
                int b = s.ReadByte();
                if (b < 0) return null;
                head.WriteByte((byte)b);
                matched = (b == '\r' || b == '\n') ? (matched + 1) : 0;
                if (matched >= 4 || head.Length > 64 * 1024) break;
            }
            var lines = Encoding.UTF8.GetString(head.ToArray()).Split(new[] { "\r\n" }, StringSplitOptions.None);
            var first = lines[0].Split(' ');
            if (first.Length < 2) return null;
            var req = new HttpRequest { Method = first[0].ToUpperInvariant() };
            string target = first[1];
            int q = target.IndexOf('?');
            req.Path = Uri.UnescapeDataString(q < 0 ? target : target.Substring(0, q));
            req.Query = q < 0 ? "" : target.Substring(q + 1);
            for (int i = 1; i < lines.Length; i++)
            {
                int colon = lines[i].IndexOf(':');
                if (colon > 0) req.Headers[lines[i].Substring(0, colon).Trim()] = lines[i].Substring(colon + 1).Trim();
            }
            if (req.Headers.TryGetValue("Content-Length", out var lenText) && int.TryParse(lenText, out int len) && len > 0)
            {
                if (len > MaxBody) return null;
                req.Body = new byte[len];
                int got = 0;
                while (got < len) { int n = s.Read(req.Body, got, len - got); if (n <= 0) return null; got += n; }
            }
            return req;
        }

        /// <summary>A page that asks for a part of a video or sound (to jump about in it) gets that part.</summary>
        static void Range(HttpRequest req, HttpResponse r)
        {
            if (r.Status != 200 || r.Stream != null || r.Body.Length == 0 || !(r.Type.StartsWith("video/") || r.Type.StartsWith("audio/"))) return;
            r.Headers["Accept-Ranges"] = "bytes";
            var m = System.Text.RegularExpressions.Regex.Match(req.Header("Range") ?? "", @"^bytes=(\d*)-(\d*)$");
            if (!m.Success) return;
            long all = r.Body.Length, from, to;
            if (m.Groups[1].Length == 0) { if (!long.TryParse(m.Groups[2].Value, out var last)) return; from = Math.Max(0, all - last); to = all - 1; }
            else { from = long.Parse(m.Groups[1].Value); to = long.TryParse(m.Groups[2].Value, out var t) ? Math.Min(t, all - 1) : all - 1; }
            if (from >= all || from > to) { r.Status = 416; r.Body = Array.Empty<byte>(); r.Headers["Content-Range"] = $"bytes */{all}"; return; }
            var part = new byte[to - from + 1];
            Buffer.BlockCopy(r.Body, (int)from, part, 0, part.Length);
            r.Body = part; r.Status = 206; r.Headers["Content-Range"] = $"bytes {from}-{to}/{all}";
        }

        static void Write(Stream s, HttpResponse r)
        {
            var sb = new StringBuilder();
            sb.Append("HTTP/1.1 ").Append(r.Status).Append(' ').Append(Reason(r.Status)).Append("\r\n");
            sb.Append("Content-Type: ").Append(r.Type).Append("\r\n");
            if (r.Stream == null) sb.Append("Content-Length: ").Append(r.Body.Length).Append("\r\n");
            sb.Append("Cache-Control: no-store\r\nConnection: close\r\n");
            foreach (var kv in r.Headers) sb.Append(kv.Key).Append(": ").Append(kv.Value).Append("\r\n");
            sb.Append("\r\n");
            var h = Encoding.ASCII.GetBytes(sb.ToString());
            s.Write(h, 0, h.Length);
            if (r.Stream != null) { r.Stream(s); return; }
            s.Write(r.Body, 0, r.Body.Length);
        }

        static string Reason(int status) => status switch
        {
            200 => "OK", 206 => "Partial Content", 416 => "Range Not Satisfiable", 204 => "No Content", 303 => "See Other", 304 => "Not Modified", 400 => "Bad Request",
            403 => "Forbidden", 404 => "Not Found", 413 => "Too Large", 500 => "Server Error", 503 => "Unavailable", _ => "OK",
        };

        public static string MimeOf(string path)
        {
            switch (System.IO.Path.GetExtension(path).ToLowerInvariant())
            {
                case ".html": case ".htm": return "text/html; charset=utf-8";
                case ".css": return "text/css; charset=utf-8";
                case ".js": case ".mjs": return "text/javascript; charset=utf-8";
                case ".json": return "application/json; charset=utf-8";
                case ".svg": return "image/svg+xml";
                case ".png": return "image/png";
                case ".jpg": case ".jpeg": return "image/jpeg";
                case ".gif": return "image/gif";
                case ".webp": return "image/webp";
                case ".mp4": return "video/mp4";
                case ".webm": return "video/webm";
                case ".mp3": return "audio/mpeg";
                case ".wav": return "audio/wav";
                case ".ogg": return "audio/ogg";
                case ".woff2": return "font/woff2";
                case ".txt": return "text/plain; charset=utf-8";
                default: return "application/octet-stream";
            }
        }
    }

    /// <summary>Runs work on Unity's main thread from the server threads, and waits for the answer.</summary>
    public static class MainThread
    {
        static readonly System.Collections.Concurrent.ConcurrentQueue<Action> Queue = new System.Collections.Concurrent.ConcurrentQueue<Action>();
        static int _mainId = -1;

        public static void Init() => _mainId = Thread.CurrentThread.ManagedThreadId;

        public static Task<T> Run<T>(Func<T> f)
        {
            if (Thread.CurrentThread.ManagedThreadId == _mainId) return Task.FromResult(f());
            var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            Queue.Enqueue(() => { try { tcs.SetResult(f()); } catch (Exception e) { tcs.SetException(e); } });
            return tcs.Task;
        }

        public static Task Run(Action f) => Run(() => { f(); return true; });

        /// <summary>Called once a frame by the phone (on the main thread).</summary>
        public static void Pump()
        {
            // (what the pages ask for in one breath, a shop's fifty pictures, goes over as many frames as it takes: always one, and more while there is time)
            int n = 0; long until = System.Diagnostics.Stopwatch.GetTimestamp() + System.Diagnostics.Stopwatch.Frequency / 500;
            while (n++ < 200 && (n == 1 || System.Diagnostics.Stopwatch.GetTimestamp() < until) && Queue.TryDequeue(out var a))
            {
                try { a(); } catch (Exception e) { Debug.LogException(e); }
            }
        }
    }
}
