# Drama 3 against Chatterbox on this PC (2026-12-12)

Ryzen 7 8700F (8 cores), 31 GB RAM, RTX 5060 Ti 16 GB, with VRoid Studio, browsers and the rest open (several GB of
graphics memory already in use before either service loaded). Drama 3: ggml-org Q4_K_M (20.6 GB) in llama.cpp b13171,
CUDA 13.5; llama.cpp fitted 13 of 40 layers' experts on the card (3 GB left free) and the rest in RAM. Chatterbox:
the usual C:\AI\Chatterbox install. Same voice (hamnet-reference.wav), same five lines, two takes each; RTF = time
taken / length of speech (below 1 is faster than it plays). Words wrong = Whisper (base) hearing the clip back.

**In short**
- Chatterbox: faster than speech (RTF 0.77 overall), about 2 s for a short line.
- Drama 3 copying a voice, with the recording cut to ~12 s (the default now): RTF 2.2 overall; a short line takes
  ~11 s and the first sound comes after ~7.5 s when streamed. Long lines get better (RTF 1.8) because the ~7 s spent
  reading the voice each time is shared over more speech.
- Drama 3 with the whole 30 s recording: ~24 s before any sound on every line (RTF 4.6). Hence the cut.
- Drama 3 in its own voice (no copying): RTF 3.3, first sound in 2.3 to 4.8 s.
- Both are understood about equally well (1 to 3% of words heard wrong). Drama 3 speaks more slowly and acts:
  `[sighs]` comes out as a sigh ("Ugh..."), `[laughs]` as a laugh Whisper marks as one. Chatterbox drops the tags.
- Drama 3 takes ~7 GB more graphics memory and ~9 GB of RAM, and 20 to 80 s to load.

Judge the voices by ear: the clips are in drama3-voice10s\, drama3-voice30s\, drama3-ownvoice\ and chatterbox\.

# Speech services on this computer

## chatterbox
Graphics memory in use with it loaded: 7141 of 16311 MiB (peak while speaking 10917).

| line | speech (s) | took (s) | RTF | first sound (s) | words wrong |
|---|---:|---:|---:|---:|---:|
| short | 2.24 | 2.18 | 0.973 |  | 0% |
| question | 4.36 | 4.05 | 0.929 |  | 10% |
| medium | 6.28 | 4.67 | 0.744 |  | 0% |
| long | 11.72 | 8.13 | 0.694 |  | 4% |
| tags | 4.2 | 3.16 | 0.752 |  | 0% |
| **all** | 28.8 | 22.2 | 0.77 | | 3% |

## drama3-ownvoice
Loaded in 84.0 s.
Graphics memory in use with it loaded: 14417 of 16311 MiB (peak while speaking 14457).

| line | speech (s) | took (s) | RTF | first sound (s) | words wrong |
|---|---:|---:|---:|---:|---:|
| short | 2.23 | 8.74 | 3.919 | 2.33 | 0% |
| question | 5.39 | 20.91 | 3.879 | 2.89 | 0% |
| medium | 8.96 | 29.31 | 3.271 | 3.34 | 0% |
| long | 21.18 | 67.13 | 3.169 | 4.83 | 2% |
| tags | 9.71 | 31.12 | 3.205 | 3.04 | 8% |
| **all** | 47.5 | 157.2 | 3.31 | | 2% |

## drama3-voice10s
Graphics memory in use with it loaded: 14489 of 16311 MiB (peak while speaking 14575).

| line | speech (s) | took (s) | RTF | first sound (s) | words wrong |
|---|---:|---:|---:|---:|---:|
| short | 2.6 | 10.8 | 4.154 | 7.4 | 0% |
| question | 5.13 | 13.63 | 2.657 | 7.96 | 5% |
| medium | 8.78 | 19.48 | 2.219 | 8.12 | 0% |
| long | 17.11 | 30.2 | 1.765 | 8.54 | 2% |
| tags | 7.27 | 16.73 | 2.301 | 7.94 | 0% |
| **all** | 40.9 | 90.8 | 2.22 | | 1% |

## drama3-voice30s
Loaded in 21.0 s.
Graphics memory in use with it loaded: 14539 of 16311 MiB (peak while speaking 14584).

| line | speech (s) | took (s) | RTF | first sound (s) | words wrong |
|---|---:|---:|---:|---:|---:|
| short | 2.28 | 27.09 | 11.882 | 24.24 | 0% |
| question | 4.95 | 31.23 | 6.309 | 24.83 | 0% |
| medium | 8.75 | 38.1 | 4.354 | 25.27 | 0% |
| long | 16.62 | 50.16 | 3.018 | 25.5 | 2% |
| tags | 7.43 | 35.81 | 4.82 | 24.77 | 0% |
| **all** | 40.0 | 182.4 | 4.56 | | 0% |
