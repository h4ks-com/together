# Fish Audio Drama 3 for "speak what I type"

[Drama 3](https://huggingface.co/fishaudio/drama-3) is Fish Audio's acting text-to-speech model (35B, 3B active per
word). In Together it is a second choice beside Chatterbox: Settings → Player → Accessibility → Speak my typing →
**Voice service: Drama 3**. It copies your voice from a recording, like Chatterbox, and it acts out tags typed into a
line where they should happen: `[laughs]`, `[sighs]`, `[whispers]`, `[excited]`.

Its weights are under the Fish Audio Research License: free for personal and research use, not for selling.

Face emoji are turned into these tags by the game (`Game/Assets/Scripts/Talk/EmojiActing.cs`): a face that makes a noise
(😂 😭 🥱) becomes it where it stands, and a face that is a mood (😡 🥺) goes in front of its sentence. Other emoji are
left out.

## What runs

`drama3_server.py` answers the game's usual request (`POST /v1/audio/speech`, as Chatterbox does, on port 8005) and
runs Drama 3 in llama.cpp's `llama-server` (port 8095, started and stopped with it). The transcript of the voice
recording, which Drama 3 needs to copy a voice closely, is read from `<recording>.txt` if there is one, otherwise made
once with the Whisper in the game's `Accessibility\whisper` folder and kept in `cache\`.

## On this PC

Double-click `start-drama3.bat` and leave the window open. It uses:

- llama.cpp b13171 (CUDA 13.5) in `C:\AI\llama.cpp`
- `C:\AI\Drama3\models\drama-3-Q4_K_M.gguf` (20.6 GB, from ggml-org/drama-3-GGUF)
- `C:\AI\Drama3\models\mmproj-drama-3-BF16-clone.gguf` (3.4 GB): the codec and codebook tower **with the codec
  encoder**, made here. The `mmproj-drama-3-BF16.gguf` from ggml-org has no encoder, so with it Drama 3 can only speak
  in its own voice (the server says so, and the game shows it).
- the voice in `local-settings.bat` (not in git): the same hamnet-reference.wav Chatterbox uses.

llama.cpp fits what it can on the graphics card (leaving 3 GB free for the game) and keeps the rest of the experts in
memory. It takes about 20 to 80 s to load.

## Making the mmproj with the voice encoder

Only 3 of the 15 weight files are needed (the audio decoder and the token table) plus `codec.pth`:

```
cd C:\AI\Drama3\hf
(download from fishaudio/drama-3: config.json, tokenizer*.json, special_tokens_map.json, chat_template.jinja,
 codec.pth, model.safetensors.index.json, model-00001/00014/00015-of-00015.safetensors)
```

Cut `model.safetensors.index.json` down to the tensors in those three files (keep the full one as
`model.safetensors.index.full.json`), then with llama.cpp's source at the same build and a Python that has torch,
transformers and numpy (the Chatterbox venv does):

```
set PYTHONPATH=C:\AI\llama.cpp-src\gguf-py
python C:\AI\llama.cpp-src\convert_hf_to_gguf.py C:\AI\Drama3\hf --mmproj --outtype bf16 --outfile C:\AI\Drama3\models\mmproj-drama-3-BF16-clone.gguf
```

## Benchmark

`bench.py` sends the same five lines (short, question, medium, long, and one with tags) to a running service, twice
each, and measures the time taken, the length of the speech, the real-time factor (time taken / length; below 1 is
faster than speaking), the time to the first sound when streamed (Drama 3), graphics memory, and words Whisper hears
wrong. Clips go to `bench\<service>\` to listen to; `python bench.py --report` writes `bench\results.md`.

```
python bench.py --service drama3 --stream-url http://127.0.0.1:8095/tts
python bench.py --service chatterbox
python bench.py --report
```
