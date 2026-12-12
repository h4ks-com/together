"""Fish Audio Drama 3 speech server for Together's "speak what I type".

Answers the same request the game sends to Chatterbox (or any OpenAI-style speech service):

  POST /v1/audio/speech   {"input": "text to say", "voice": "name-or-path (optional)", "response_format": "wav"}
  -> WAV audio (44.1 kHz), header X-Voice-Found: yes | no

Drama 3 itself runs in llama.cpp's llama-server (started here, on a port of its own, and stopped with this one). The
voice is copied from a reference clip (up to 30 s of clear speech) and its transcript: the transcript is read from
<clip>.txt if there is one, otherwise the clip is transcribed once with the Whisper that ships with the game and kept
in the cache folder. The text may carry Drama 3's tags: [laughs], [sighs], [whispers] and the like, written where they
should happen.

  python drama3_server.py --llama C:\\AI\\llama.cpp --model drama-3-Q4_K_M.gguf --mmproj mmproj-drama-3-BF16.gguf
                          [--voice clip.wav] [--voices folder] [--port 8005]

Standard library only (any Python 3.8+).
"""
import argparse
import array
import base64
import hashlib
import io
import json
import os
import subprocess
import sys
import threading
import time
import urllib.error
import urllib.request
import uuid
import wave
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

HERE = os.path.dirname(os.path.abspath(__file__))
ARGS = None
LLAMA = None          # the llama-server process
LOCK = threading.Lock()
CAN_CLONE = True      # False once llama-server says its mmproj has no codec encoder


def log(msg):
    print(time.strftime("%H:%M:%S"), msg, flush=True)


# ------------------------------------------------------------------ the voice: a clip and what is said in it

def resolve_voice(name):
    """A reference clip for this request (path, found?), or the default (None if there is none)."""
    default = os.path.abspath(ARGS.voice) if ARGS.voice else None
    if name:
        cands = [name, name + ".wav"]
        if ARGS.voices:
            cands += [os.path.join(ARGS.voices, name), os.path.join(ARGS.voices, name + ".wav")]
        for c in cands:
            if os.path.isfile(c):
                return os.path.abspath(c), True
        log(f"voice '{name}' not found (give a full path, or put the clip in {ARGS.voices}); using the default")
        return default, False
    return default, True


def read_wav_16k(path):
    """The clip as 16 kHz mono 16-bit WAV bytes (what Whisper wants), first 30 s only."""
    with wave.open(path, "rb") as w:
        ch, sw, rate, n = w.getnchannels(), w.getsampwidth(), w.getframerate(), w.getnframes()
        raw = w.readframes(min(n, rate * 30))
    if sw == 2:
        s = array.array("h", raw)
        vals = [s[i] / 32768.0 for i in range(len(s))]
    elif sw == 4:
        s = array.array("i", raw)
        vals = [s[i] / 2147483648.0 for i in range(len(s))]
    elif sw == 1:
        vals = [(b - 128) / 128.0 for b in raw]
    else:
        raise ValueError("unsupported WAV sample width %d" % sw)
    if ch > 1:
        vals = [sum(vals[i:i + ch]) / ch for i in range(0, len(vals) - ch + 1, ch)]
    if rate != 16000:
        out_n = int(len(vals) * 16000 / rate)
        step = rate / 16000.0
        res = []
        for i in range(out_n):
            x = i * step
            j = int(x)
            f = x - j
            a = vals[j] if j < len(vals) else 0.0
            b = vals[j + 1] if j + 1 < len(vals) else a
            res.append(a + (b - a) * f)
        vals = res
    pcm = array.array("h", [max(-32768, min(32767, int(v * 32767))) for v in vals])
    buf = io.BytesIO()
    with wave.open(buf, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(16000)
        w.writeframes(pcm.tobytes())
    return buf.getvalue()


def whisper_once(wav16):
    """Transcribes a clip with the game's Whisper (whisper-server, started for the moment and stopped again)."""
    exe = ARGS.whisper
    model = os.path.join(os.path.dirname(exe), "ggml-base.bin") if exe else None
    if not exe or not os.path.isfile(exe) or not os.path.isfile(model):
        return None
    port = ARGS.whisper_port
    p = subprocess.Popen([exe, "-m", model, "--host", "127.0.0.1", "--port", str(port), "-t", "4"],
                         cwd=os.path.dirname(exe), stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
                         creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
    try:
        boundary = uuid.uuid4().hex
        body = (f"--{boundary}\r\nContent-Disposition: form-data; name=\"file\"; filename=\"ref.wav\"\r\nContent-Type: audio/wav\r\n\r\n").encode() + wav16 + \
               (f"\r\n--{boundary}\r\nContent-Disposition: form-data; name=\"response_format\"\r\n\r\njson\r\n--{boundary}--\r\n").encode()
        for _ in range(60):
            try:
                req = urllib.request.Request(f"http://127.0.0.1:{port}/inference", data=body, headers={"Content-Type": "multipart/form-data; boundary=" + boundary})
                with urllib.request.urlopen(req, timeout=120) as r:
                    return json.loads(r.read().decode("utf-8")).get("text", "").strip()
            except (urllib.error.URLError, ConnectionError):
                time.sleep(0.5)
        return None
    finally:
        p.kill()


def transcript_of(clip):
    """What is said in the clip: <clip>.txt, else the cache, else Whisper (then cached)."""
    side = os.path.splitext(clip)[0] + ".txt"
    if os.path.isfile(side):
        return open(side, encoding="utf-8").read().strip()
    os.makedirs(ARGS.cache, exist_ok=True)
    h = hashlib.sha1(open(clip, "rb").read()).hexdigest()[:16]
    cached = os.path.join(ARGS.cache, h + ".txt")
    if os.path.isfile(cached):
        return open(cached, encoding="utf-8").read().strip()
    log(f"transcribing {os.path.basename(clip)} once with Whisper (kept in {ARGS.cache})")
    t = whisper_once(read_wav_16k(clip))
    if t:
        with open(cached, "w", encoding="utf-8") as f:
            f.write(t)
        log(f"  \"{t}\"")
    else:
        log("  Whisper isn't there; the voice is copied from the sound alone (put the words in " + side + " for a closer copy)")
    return t or ""


REFS = {}   # clip -> (base64 audio, transcript)


def shorter(clip):
    """Drama 3 reads the whole reference again for every line (up to 30 s of it), which costs about as long as the
    clip on a home graphics card. So a long clip is cut to about --ref-seconds, at the quietest moment near there (between
    words), and the cut copy kept in the cache. Returns the clip to use."""
    want = getattr(ARGS, "ref_seconds", 0) or 0
    if want <= 0:
        return clip
    try:
        with wave.open(clip, "rb") as w:
            ch, sw, rate, n = w.getnchannels(), w.getsampwidth(), w.getframerate(), w.getnframes()
            if n <= rate * (want + 2) or sw != 2:
                return clip
            raw = w.readframes(min(n, int(rate * (want + 4))))
    except Exception:
        return clip
    s = array.array("h", raw)
    hop = int(rate * 0.02)
    best, cut = None, int(rate * want)
    for start in range(int(rate * (want - 3)), int(rate * (want + 3)) - hop, hop):
        a = start * ch
        seg = s[a:a + hop * ch]
        if not seg:
            break
        e = sum(abs(v) for v in seg) / len(seg)
        if best is None or e < best:
            best, cut = e, start + hop // 2
    os.makedirs(ARGS.cache, exist_ok=True)
    h = hashlib.sha1(open(clip, "rb").read()).hexdigest()[:16]
    out = os.path.join(ARGS.cache, f"{h}-{want}s.wav")
    if not os.path.isfile(out):
        with wave.open(out, "wb") as w:
            w.setnchannels(ch); w.setsampwidth(sw); w.setframerate(rate)
            w.writeframes(s[:cut * ch].tobytes())
        log(f"using the first {cut / rate:.1f} s of {os.path.basename(clip)} as the voice (cut at a pause; --ref-seconds 0 uses all of it)")
    return out


def reference(clip):
    if clip not in REFS:
        use = shorter(clip)
        REFS[clip] = (base64.b64encode(open(use, "rb").read()).decode("ascii"), transcript_of(use))
    return REFS[clip]


# ------------------------------------------------------------------ Drama 3 in llama-server

def start_llama():
    global LLAMA
    exe = os.path.join(ARGS.llama, "llama-server.exe" if os.name == "nt" else "llama-server")
    cmd = [exe, "-m", ARGS.model, "-mm", ARGS.mmproj, "--host", "127.0.0.1", "--port", str(ARGS.llama_port),
           "-c", "4096", "-np", "1", "--fit-target", str(ARGS.leave_vram)]
    if ARGS.cpu_moe is not None:
        cmd += ["-ngl", "99", "--n-cpu-moe", str(ARGS.cpu_moe)]
    log("starting Drama 3: " + " ".join(cmd))
    logf = open(os.path.join(HERE, "llama-server.log"), "w", encoding="utf-8")
    LLAMA = subprocess.Popen(cmd, stdout=logf, stderr=subprocess.STDOUT, cwd=ARGS.llama)
    t0 = time.time()
    while True:
        if LLAMA.poll() is not None:
            raise SystemExit("llama-server stopped while loading: see " + os.path.join(HERE, "llama-server.log"))
        try:
            with urllib.request.urlopen(f"http://127.0.0.1:{ARGS.llama_port}/health", timeout=2) as r:
                if r.status == 200:
                    break
        except Exception:
            pass
        time.sleep(1)
    log(f"Drama 3 is loaded ({time.time() - t0:.0f} s)")


def drama(text, clip, stream=False):
    body = {"input": text, "response_format": "wav"}
    if clip and CAN_CLONE:
        b64, words = reference(clip)
        body["speaker_ref_b64"] = b64
        if words:
            body["speaker_ref_text"] = words
    if stream:
        body["stream"] = True
    req = urllib.request.Request(f"http://127.0.0.1:{ARGS.llama_port}/tts", data=json.dumps(body).encode("utf-8"), headers={"Content-Type": "application/json"})
    return urllib.request.urlopen(req, timeout=600)


def wav_seconds(audio):
    try:
        with wave.open(io.BytesIO(audio), "rb") as w:
            return w.getnframes() / float(w.getframerate())
    except Exception:
        return 0.0


class Handler(BaseHTTPRequestHandler):
    def log_message(self, fmt, *a):
        pass

    def do_GET(self):
        if self.path.startswith("/health"):
            self.send_response(200); self.send_header("Content-Type", "application/json"); self.end_headers()
            self.wfile.write(b'{"status":"ok","model":"drama-3"}')
        else:
            self.send_error(404)

    def do_POST(self):
        if not self.path.startswith("/v1/audio/speech"):
            self.send_error(404); return
        try:
            n = int(self.headers.get("Content-Length", 0))
            req = json.loads(self.rfile.read(n).decode("utf-8"))
            text = (req.get("input") or "").strip()
            if not text:
                self.send_error(400, "no input"); return
            clip, found = resolve_voice(req.get("voice"))
            t0 = time.time()
            global CAN_CLONE
            with LOCK:
                try:
                    with drama(text, clip) as r:
                        audio = r.read()
                except urllib.error.HTTPError as e:
                    msg = e.read().decode("utf-8", "replace")
                    if "no voice encoder" not in msg or not CAN_CLONE:
                        raise urllib.error.HTTPError(e.url, e.code, msg, e.headers, io.BytesIO(msg.encode()))
                    CAN_CLONE = False
                    log("this mmproj has no codec encoder, so Drama 3 can't copy a voice: speaking in its own voice. "
                        "Convert the mmproj from fishaudio/drama-3 with convert_hf_to_gguf.py --mmproj to copy voices.")
                    with drama(text, clip) as r:
                        audio = r.read()
            secs = wav_seconds(audio)
            log(f"said {len(text)} characters: {secs:.1f} s of speech in {time.time() - t0:.1f} s ({'voice ' + os.path.basename(clip) if clip else 'its own voice'})")
            self.send_response(200)
            self.send_header("Content-Type", "audio/wav")
            self.send_header("Content-Length", str(len(audio)))
            self.send_header("X-Voice-Found", ("yes" if found else "no") if (CAN_CLONE or not clip) else "cannot-copy")
            self.end_headers()
            self.wfile.write(audio)
        except urllib.error.HTTPError as e:
            msg = e.read().decode("utf-8", "replace")[:300]
            log("Drama 3 said no: " + msg)
            self.send_error(502, "Drama 3: " + msg)
        except Exception as e:
            log("failed: %r" % e)
            self.send_error(500, str(e))


def main():
    global ARGS
    ap = argparse.ArgumentParser()
    ap.add_argument("--llama", default=r"C:\AI\llama.cpp", help="folder with llama-server")
    ap.add_argument("--model", default=r"C:\AI\Drama3\models\drama-3-Q4_K_M.gguf")
    ap.add_argument("--mmproj", default=None, help="the codec and codebook tower (default: the one with the voice encoder, if it is there)")
    ap.add_argument("--voice", default="", help="default reference clip")
    ap.add_argument("--voices", default="", help="folder of clips that may be named by voice")
    ap.add_argument("--port", type=int, default=8005)
    ap.add_argument("--llama-port", type=int, default=8095)
    ap.add_argument("--leave-vram", type=int, default=3072, help="MiB of graphics memory to leave free (for the game)")
    ap.add_argument("--cpu-moe", type=int, default=None, help="keep the experts of this many layers in RAM (default: fit automatically)")
    ap.add_argument("--whisper", default=os.path.normpath(os.path.join(HERE, "..", "Build", "Accessibility", "whisper", "whisper-server.exe")))
    ap.add_argument("--whisper-port", type=int, default=47931)
    ap.add_argument("--cache", default=os.path.join(HERE, "cache"))
    ap.add_argument("--ref-seconds", type=int, default=10, help="cut longer voice recordings to about this long (0: use up to 30 s)")
    ARGS = ap.parse_args()
    if not ARGS.mmproj:
        d = os.path.dirname(ARGS.model)
        clone = os.path.join(d, "mmproj-drama-3-BF16-clone.gguf")
        ARGS.mmproj = clone if os.path.isfile(clone) else os.path.join(d, "mmproj-drama-3-BF16.gguf")
    start_llama()
    if ARGS.voice:
        reference(os.path.abspath(ARGS.voice))
    srv = ThreadingHTTPServer(("127.0.0.1", ARGS.port), Handler)
    log(f"ready: POST http://127.0.0.1:{ARGS.port}/v1/audio/speech")
    try:
        srv.serve_forever()
    except KeyboardInterrupt:
        pass
    finally:
        if LLAMA and LLAMA.poll() is None:
            LLAMA.kill()


if __name__ == "__main__":
    main()
