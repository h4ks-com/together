"""Chatterbox speech server for Together's "speak what I type".

Answers the same request the game sends to any speech service:

  POST /v1/audio/speech   {"input": "text to say", "voice": "name-or-path (optional)", "response_format": "wav"}
  -> WAV audio

The voice is copied from a reference clip (10-30 s of clear speech). "voice" may be a full path to a .wav, or the
name of a clip in the voices folder (with or without .wav). With no "voice", the default clip is used.

Run it with a Python that has chatterbox-tts installed (and a CUDA build of PyTorch for speed):

  python chatterbox_server.py --voice path\\to\\reference.wav [--voices folder] [--port 8004] [--exaggeration 0.75]

Uses only the Python standard library besides chatterbox itself.
"""
import argparse
import io
import json
import os
import sys
import threading
import time
import wave
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

import numpy as np
import torch
from chatterbox.tts import ChatterboxTTS

ARGS = None
MODEL = None


class Cancelled(Exception):
    """The line was taken back before its turn came."""


class Turns:
    """One line is voiced at a time. Among those waiting, the lowest turn goes first (0 a person's own words, 1 an
    answer to a person, 2 companions chatting), and within a turn, whoever asked first."""

    def __init__(self):
        self.cond = threading.Condition()
        self.waiting = []
        self.count = 0
        self.busy = False
        self.ids = {}         # line id -> its place among those waiting
        self.dropped = set()

    def take(self, turn, line=None):
        with self.cond:
            self.count += 1
            me = (turn, self.count)
            self.waiting.append(me)
            if line:
                self.ids[line] = me
            try:
                while True:
                    if me in self.dropped:
                        raise Cancelled()
                    if not self.busy and min(self.waiting) == me:
                        break
                    self.cond.wait()
                self.busy = True
            finally:
                self.waiting.remove(me)
                self.dropped.discard(me)
                self.ids.pop(line, None)
                self.cond.notify_all()

    def cancel(self, line):
        with self.cond:
            me = self.ids.get(line)
            if me is None:
                return False
            self.dropped.add(me)
            self.cond.notify_all()
            return True

    def give(self):
        with self.cond:
            self.busy = False
            self.cond.notify_all()


TURNS = Turns()
CURRENT = None  # (reference, exaggeration) the model is conditioned on
READY = {}      # (reference, exaggeration) -> the model's conditioning for that voice, kept once made


def log(msg):
    print(time.strftime("%H:%M:%S"), msg, flush=True)


def resolve_voice(name):
    """A reference clip for this request, or the default."""
    if name:
        candidates = [name, name + ".wav"]
        if ARGS.voices:
            candidates += [os.path.join(ARGS.voices, name), os.path.join(ARGS.voices, name + ".wav")]
        for c in candidates:
            if os.path.isfile(c):
                return os.path.abspath(c), True
        log(f"voice '{name}' not found (give a full path, or put the clip in {ARGS.voices}); using the default")
        return os.path.abspath(ARGS.voice), False
    return os.path.abspath(ARGS.voice), True


def speak(text, voice, exaggeration, turn=1, line=None):
    global CURRENT
    ref, found = resolve_voice(voice)
    asked = time.perf_counter()
    TURNS.take(turn, line)
    waited = time.perf_counter() - asked
    try:
        if CURRENT != (ref, exaggeration):
            # two voices taking turns (a player's and the AI companion's): each is worked out once, then swapped in
            key = (ref, exaggeration, os.path.getmtime(ref))
            if key in READY:
                MODEL.conds = READY[key]
            else:
                MODEL.prepare_conditionals(ref, exaggeration=exaggeration)
                READY[key] = MODEL.conds
            CURRENT = (ref, exaggeration)
        with torch.inference_mode():
            wav = MODEL.generate(text, audio_prompt_path=None, exaggeration=exaggeration, cfg_weight=ARGS.cfg)
    finally:
        TURNS.give()
    samples = np.clip(wav.squeeze(0).detach().cpu().numpy(), -1.0, 1.0)
    pcm = (samples * 32767.0).astype("<i2").tobytes()
    out = io.BytesIO()
    with wave.open(out, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(MODEL.sr)
        w.writeframes(pcm)
    return out.getvalue(), len(samples) / MODEL.sr, ref, found, waited


class Handler(BaseHTTPRequestHandler):
    def log_message(self, *a):
        pass

    def _send(self, code, body, kind="application/json", headers=None):
        self.send_response(code)
        self.send_header("Content-Type", kind)
        for k, v in (headers or {}).items():
            self.send_header(k, v)
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        self._send(200, json.dumps({"ok": True, "default_voice": os.path.basename(ARGS.voice), "device": ARGS.device}).encode())

    def do_POST(self):
        if self.path.rstrip("/").endswith("/audio/speech/cancel"):
            try:
                line = json.loads(self.rfile.read(int(self.headers.get("Content-Length", "0"))) or b"{}").get("id")
                self._send(200, json.dumps({"cancelled": TURNS.cancel(line)}).encode())
            except Exception as e:
                self._send(400, json.dumps({"error": f"{type(e).__name__}: {e}"}).encode())
            return
        if not self.path.rstrip("/").endswith("/audio/speech"):
            self._send(404, b'{"error":"use POST /v1/audio/speech"}')
            return
        try:
            req = json.loads(self.rfile.read(int(self.headers.get("Content-Length", "0"))) or b"{}")
            text = (req.get("input") or "").strip()
            if not text:
                self._send(400, b'{"error":"no input text"}')
                return
            t0 = time.perf_counter()
            data, seconds, ref, found, waited = speak(text[:600], req.get("voice"), float(req.get("exaggeration", ARGS.exaggeration)), int(req.get("turn", 1)), req.get("id"))
            log(f"spoke {len(text)} chars as {seconds:.1f}s of audio in {time.perf_counter() - t0 - waited:.1f}s, after waiting {waited:.1f}s ({os.path.basename(ref)})")
            self._send(200, data, "audio/wav", {"X-Voice-Used": os.path.basename(ref), "X-Voice-Found": "yes" if found else "no"})
        except Cancelled:
            log(f"taken back before its turn: {len(text)} chars")
            self._send(409, b'{"error":"taken back"}')
        except Exception as e:  # report and keep serving
            log(f"failed: {type(e).__name__}: {e}")
            self._send(500, json.dumps({"error": f"{type(e).__name__}: {e}"}).encode())


def main():
    global ARGS, MODEL
    p = argparse.ArgumentParser()
    p.add_argument("--voice", required=True, help="default reference clip (.wav)")
    p.add_argument("--voices", default=None, help="folder of reference clips that requests can name")
    p.add_argument("--port", type=int, default=8004)
    p.add_argument("--host", default="127.0.0.1")
    p.add_argument("--exaggeration", type=float, default=0.75)
    p.add_argument("--cfg", type=float, default=0.5)
    ARGS = p.parse_args()
    if not os.path.isfile(ARGS.voice):
        sys.exit(f"Reference clip not found: {ARGS.voice}")
    if not ARGS.voices:
        ARGS.voices = os.path.dirname(os.path.abspath(ARGS.voice))
    ARGS.device = "cuda" if torch.cuda.is_available() else "cpu"
    log(f"loading Chatterbox on {ARGS.device}...")
    MODEL = ChatterboxTTS.from_pretrained(device=ARGS.device)
    MODEL.prepare_conditionals(os.path.abspath(ARGS.voice), exaggeration=ARGS.exaggeration)
    global CURRENT
    CURRENT = (os.path.abspath(ARGS.voice), ARGS.exaggeration)
    server = ThreadingHTTPServer((ARGS.host, ARGS.port), Handler)
    log(f"ready: http://{ARGS.host}:{ARGS.port}/v1/audio/speech  default voice {os.path.basename(ARGS.voice)}")
    server.serve_forever()


if __name__ == "__main__":
    main()
