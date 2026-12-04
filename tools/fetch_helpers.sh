#!/bin/bash
# Downloads the third-party programs the Windows build ships with, which are not kept in git:
#   Tools_src/ffmpeg            ffmpeg 9.1 essentials (gyan.dev)          TV casts and radio streams
#   Tools_src/node              Node.js 26.14.0                           the YouTube cast receiver
#   Tools_src/ytcast/node_modules  (npm ci)                               the YouTube cast receiver
#   Accessibility_src/whisper   whisper.cpp (Windows build) + base model   captions
# Run once after cloning, from Git Bash:  ./tools/fetch_helpers.sh
# Each download is unpacked in its own fresh folder under Downloads_untrusted/ before the needed files are copied.
set -euo pipefail
cd "$(dirname "$0")/.."
ROOT="$PWD"
DL="$ROOT/Downloads_untrusted/fetch_$(date +%Y%m%d_%H%M%S)"
mkdir -p "$DL"

FFMPEG_VER=9.1
NODE_VER=26.14.0
WHISPER_TAG=b5907        # the newest whisper.cpp release that publishes a ready-built Windows zip

get() { echo "downloading $2"; curl -fL --retry 3 -o "$1" "$2"; }

if [ ! -f Tools_src/ffmpeg/ffmpeg.exe ]; then
  mkdir -p "$DL/ffmpeg" Tools_src/ffmpeg
  get "$DL/ffmpeg/ffmpeg.zip" "https://www.gyan.dev/ffmpeg/builds/packages/ffmpeg-${FFMPEG_VER}-essentials_build.zip"
  unzip -q "$DL/ffmpeg/ffmpeg.zip" -d "$DL/ffmpeg/x"
  cp "$(find "$DL/ffmpeg/x" -name ffmpeg.exe | head -1)" Tools_src/ffmpeg/
  cp "$(find "$DL/ffmpeg/x" -name LICENSE -o -name LICENSE.txt | head -1)" Tools_src/ffmpeg/LICENSE.txt
fi

if [ ! -f Tools_src/node/node.exe ]; then
  mkdir -p "$DL/node" Tools_src/node
  get "$DL/node/node.zip" "https://nodejs.org/dist/v${NODE_VER}/node-v${NODE_VER}-win-x64.zip"
  get "$DL/node/SHASUMS256.txt" "https://nodejs.org/dist/v${NODE_VER}/SHASUMS256.txt"
  want=$(grep " node-v${NODE_VER}-win-x64.zip" "$DL/node/SHASUMS256.txt" | cut -d' ' -f1)
  have=$(sha256sum "$DL/node/node.zip" | cut -d' ' -f1)
  [ "$want" = "$have" ] || { echo "node download checksum mismatch"; exit 1; }
  unzip -q "$DL/node/node.zip" -d "$DL/node/x"
  cp "$DL/node/x/node-v${NODE_VER}-win-x64/node.exe" "$DL/node/x/node-v${NODE_VER}-win-x64/LICENSE" Tools_src/node/
fi

if [ ! -d Tools_src/ytcast/node_modules ]; then
  echo "installing the YouTube receiver's packages"
  (cd Tools_src/ytcast && PATH="$ROOT/Tools_src/node:$PATH" "$ROOT/Tools_src/node/node.exe" \
     "$ROOT/Tools_src/node/node_modules/npm/bin/npm-cli.js" ci --omit=dev 2>/dev/null \
   || PATH="$ROOT/Tools_src/node:$PATH" npm ci --omit=dev)
fi

if [ ! -f Accessibility_src/whisper/whisper-server.exe ]; then
  mkdir -p "$DL/whisper" Accessibility_src/whisper
  get "$DL/whisper/whisper-bin-x64.zip" "https://github.com/ggml-org/whisper.cpp/releases/download/${WHISPER_TAG}/whisper-bin-x64.zip"
  unzip -q "$DL/whisper/whisper-bin-x64.zip" -d "$DL/whisper/x"
  find "$DL/whisper/x" \( -name "whisper-server.exe" -o -name "*.dll" \) -exec cp {} Accessibility_src/whisper/ \;
fi
if [ ! -f Accessibility_src/whisper/ggml-base.bin ]; then
  get Accessibility_src/whisper/ggml-base.bin "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-base.bin"
fi

echo "helpers ready"
