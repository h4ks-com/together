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

# get <file> <url> [more urls...]: each address in turn, a few quick tries each (never the long waits a busy server asks for:
# gyan.dev answered GitHub's build machines with 503 and "come back in 10 minutes" three times over, 2026-12-17)
get() {
  local out="$1"; shift
  for url in "$@"; do
    echo "downloading $url"
    if curl -fL --retry 2 --retry-delay 5 --retry-max-time 120 --connect-timeout 20 -o "$out" "$url"; then return 0; fi
    echo "  (not got from there)"
  done
  echo "could not download $(basename "$out") from any of: $*"; return 1
}

if [ ! -f Tools_src/ffmpeg/ffmpeg.exe ]; then
  mkdir -p "$DL/ffmpeg" Tools_src/ffmpeg
  # the same build, from gyan's own GitHub mirror first (GitHub's build machines reach it reliably), then gyan.dev
  get "$DL/ffmpeg/ffmpeg.zip" \
    "https://github.com/GyanD/codexffmpeg/releases/download/${FFMPEG_VER}/ffmpeg-${FFMPEG_VER}-essentials_build.zip" \
    "https://www.gyan.dev/ffmpeg/builds/packages/ffmpeg-${FFMPEG_VER}-essentials_build.zip"
  # checked against gyan.dev's published checksum when it answers (a busy gyan.dev does not stop the build)
  if curl -fsL --max-time 30 -o "$DL/ffmpeg/sha256" "https://www.gyan.dev/ffmpeg/builds/packages/ffmpeg-${FFMPEG_VER}-essentials_build.zip.sha256"; then
    want=$(tr -d ' \r\n' < "$DL/ffmpeg/sha256" | cut -c1-64); have=$(sha256sum "$DL/ffmpeg/ffmpeg.zip" | cut -d' ' -f1)
    [ "$want" = "$have" ] || { echo "ffmpeg download checksum mismatch"; exit 1; }
    echo "  ffmpeg checksum matches gyan.dev's"
  else
    echo "  (gyan.dev's checksum not reachable just now; not checked)"
  fi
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
