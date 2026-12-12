"""Benchmarks the speech services Together can use, on this computer, with the same lines and the same voice.

For each service it measures, per line: how long the whole line took, how long the speech is, the real-time factor
(time taken / length of speech; below 1 is faster than speaking), and for Drama 3 also the time to the first sound
when streamed. Each clip is written to bench/<service>/ to listen to, and transcribed back with the game's Whisper to
count words that came out wrong (word error rate). Graphics memory is read with nvidia-smi before and while running.

  python bench.py --service drama3 [--url http://127.0.0.1:8005/v1/audio/speech] [--stream-url http://127.0.0.1:8095/tts]
  python bench.py --service chatterbox [--url http://127.0.0.1:8004/v1/audio/speech]
  python bench.py --report        (writes bench/results.md from what has been measured)

Standard library only.
"""
import argparse
import base64
import io
import json
import os
import re
import subprocess
import sys
import time
import urllib.request
import wave

HERE = os.path.dirname(os.path.abspath(__file__))
REF_SECONDS = 10       # (the streaming test cuts the voice as the server does; set from --ref-seconds)
OUT = os.path.join(HERE, "bench")
sys.path.insert(0, HERE)
import drama3_server as D  # noqa: E402  (for its Whisper and WAV helpers)

LINES = [
    ("short", "Hi! Are you coming down for dinner?"),
    ("question", "Did you remember to buy the bread, or do I need to pop out to Robin's shop before it shuts?"),
    ("medium", "I moved the sofa over by the window this morning, and honestly the whole room feels twice as big. "
               "Come and have a look when you get a minute."),
    ("long", "So here's the plan for tonight. We finish the washing up, put the kettle on, and then we sit down and "
             "play a proper game of mahjong, no phones, no cheating, and whoever loses does the bins on Thursday. "
             "Deal? Good. I'll get the tiles out."),
    ("tags", "[sighs] Fine. If we miss the bus, it's on you. [laughs] Well, maybe that's fair."),
]


def gpu_used():
    try:
        out = subprocess.run(["nvidia-smi", "--query-gpu=memory.used,memory.total", "--format=csv,noheader,nounits"],
                             capture_output=True, text=True, timeout=10).stdout.strip().split(",")
        return int(out[0]), int(out[1])
    except Exception:
        return None, None


def secs(audio):
    try:
        with wave.open(io.BytesIO(audio), "rb") as w:
            return w.getnframes() / float(w.getframerate())
    except Exception:
        return 0.0


def words(s):
    s = re.sub(r"\[[^\]]*\]", " ", s.lower())
    return re.findall(r"[a-z0-9']+", s)


def wer(ref, hyp):
    r, h = words(ref), words(hyp)
    d = [[0] * (len(h) + 1) for _ in range(len(r) + 1)]
    for i in range(len(r) + 1):
        d[i][0] = i
    for j in range(len(h) + 1):
        d[0][j] = j
    for i in range(1, len(r) + 1):
        for j in range(1, len(h) + 1):
            d[i][j] = min(d[i - 1][j] + 1, d[i][j - 1] + 1, d[i - 1][j - 1] + (r[i - 1] != h[j - 1]))
    return d[len(r)][len(h)] / max(1, len(r))


def post(url, body, timeout=600):
    req = urllib.request.Request(url, data=json.dumps(body).encode("utf-8"), headers={"Content-Type": "application/json"})
    return urllib.request.urlopen(req, timeout=timeout)


def stream_ttfa(url, text, voice):
    """Time to the first audio bytes past the WAV header, streaming straight from llama-server."""
    body = {"input": text, "response_format": "pcm16", "stream": True}
    if voice:
        b64, words_ = D.reference(voice)
        body["speaker_ref_b64"] = b64
        if words_:
            body["speaker_ref_text"] = words_
    t0 = time.time()
    first = None
    total = 0
    with post(url, body) as r:
        rate = 44100
        ct = r.headers.get("Content-Type", "")
        m = re.search(r"rate=(\d+)", ct)
        if m:
            rate = int(m.group(1))
        while True:
            chunk = r.read(4096)
            if not chunk:
                break
            if first is None:
                first = time.time() - t0
            total += len(chunk)
    return first, time.time() - t0, total / 2.0 / rate


def run(service, url, stream_url, voice, repeats, tag=None):
    tag = tag or service
    os.makedirs(os.path.join(OUT, tag), exist_ok=True)
    D.ARGS = argparse.Namespace(whisper=os.path.normpath(os.path.join(HERE, "..", "Build", "Accessibility", "whisper", "whisper-server.exe")),
                                whisper_port=47932, cache=os.path.join(HERE, "cache"), voice=voice, voices="", ref_seconds=REF_SECONDS)
    idle, total = gpu_used()
    res = {"service": tag, "url": url, "voice": voice, "gpu_mib_while_loaded": idle, "gpu_mib_total": total, "lines": []}
    # one line first to warm up (not counted)
    with post(url, {"input": "Warming up.", "voice": voice, "response_format": "wav"}) as r:
        r.read()
    for name, text in LINES:
        if service == "chatterbox" and "[" in text:
            text_used = re.sub(r"\[[^\]]*\]\s*", "", text)      # (Chatterbox would read the tags out)
        else:
            text_used = text
        runs = []
        for k in range(repeats):
            g0 = gpu_used()[0]
            t0 = time.time()
            with post(url, {"input": text_used, "voice": voice, "response_format": "wav"}) as r:
                audio = r.read()
            took = time.time() - t0
            length = secs(audio)
            runs.append({"took_s": round(took, 2), "audio_s": round(length, 2), "rtf": round(took / max(0.01, length), 3), "gpu_mib": g0})
            path = os.path.join(OUT, tag, f"{name}-{k + 1}.wav")
            with open(path, "wb") as f:
                f.write(audio)
        heard = D.whisper_once(D.read_wav_16k(path)) or ""
        row = {"name": name, "text": text_used, "runs": runs, "heard": heard, "wer": round(wer(text_used, heard), 3),
               "took_s": round(sum(r_["took_s"] for r_ in runs) / len(runs), 2),
               "audio_s": round(sum(r_["audio_s"] for r_ in runs) / len(runs), 2)}
        row["rtf"] = round(row["took_s"] / max(0.01, row["audio_s"]), 3)
        if stream_url:
            ttfa, full, slen = stream_ttfa(stream_url, text_used, voice)
            row["ttfa_s"] = round(ttfa or 0, 2)
            row["stream_took_s"] = round(full, 2)
        print(f"{tag:10} {name:9} {row['audio_s']:5.1f} s of speech in {row['took_s']:6.1f} s  RTF {row['rtf']:.2f}"
              + (f"  first sound {row['ttfa_s']:.2f} s" if stream_url else "") + f"  WER {row['wer']:.0%}  heard: {heard[:70]}", flush=True)
        res["lines"].append(row)
    res["gpu_mib_peak"] = max((r_["gpu_mib"] or 0) for l in res["lines"] for r_ in l["runs"])
    with open(os.path.join(OUT, tag + ".json"), "w", encoding="utf-8") as f:
        json.dump(res, f, indent=1)
    return res


def report():
    rows = []
    for f in sorted(os.listdir(OUT)):
        if f.endswith(".json"):
            rows.append(json.load(open(os.path.join(OUT, f), encoding="utf-8")))
    md = ["# Speech services on this computer", ""]
    for r in rows:
        md.append(f"## {r['service']}")
        if r.get("load_s"):
            md.append(f"Loaded in {r['load_s']} s.")
        md.append(f"Graphics memory in use with it loaded: {r['gpu_mib_while_loaded']} of {r['gpu_mib_total']} MiB (peak while speaking {r['gpu_mib_peak']}).")
        md.append("")
        md.append("| line | speech (s) | took (s) | RTF | first sound (s) | words wrong |")
        md.append("|---|---:|---:|---:|---:|---:|")
        for l in r["lines"]:
            md.append(f"| {l['name']} | {l['audio_s']} | {l['took_s']} | {l['rtf']} | {l.get('ttfa_s', '')} | {l['wer']:.0%} |")
        tot_a = sum(l["audio_s"] for l in r["lines"]); tot_t = sum(l["took_s"] for l in r["lines"])
        md.append(f"| **all** | {tot_a:.1f} | {tot_t:.1f} | {tot_t / max(0.01, tot_a):.2f} | | {sum(l['wer'] for l in r['lines']) / len(r['lines']):.0%} |")
        md.append("")
    with open(os.path.join(OUT, "results.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(md))
    print("\n".join(md))


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--service", choices=["drama3", "chatterbox"])
    ap.add_argument("--url")
    ap.add_argument("--stream-url")
    ap.add_argument("--voice", default=r"C:\Users\Valerie\Downloads\PersonalNews\local\voices\hamnet-reference.wav")
    ap.add_argument("--repeats", type=int, default=2)
    ap.add_argument("--load-s", type=float)
    ap.add_argument("--ref-seconds", type=int, default=10)
    ap.add_argument("--name", help="save under this name instead of the service's")
    ap.add_argument("--report", action="store_true")
    a = ap.parse_args()
    REF_SECONDS = a.ref_seconds
    if a.report:
        report()
    else:
        url = a.url or ("http://127.0.0.1:8005/v1/audio/speech" if a.service == "drama3" else "http://127.0.0.1:8004/v1/audio/speech")
        res = run(a.service, url, a.stream_url, a.voice, a.repeats, a.name)
        if a.load_s:
            res["load_s"] = a.load_s
            with open(os.path.join(OUT, (a.name or a.service) + ".json"), "w", encoding="utf-8") as f:
                json.dump(res, f, indent=1)
