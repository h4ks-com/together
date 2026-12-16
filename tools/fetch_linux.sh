#!/bin/bash
# Downloads what the Linux version ships with, which is not kept in git (the same things the Windows one has):
#   Tools_linux/ffmpeg    ffmpeg, static (BtbN builds, GPL)       TV casts and radio streams
#   Tools_linux/node      Node.js, linux-x64                      the YouTube cast receiver
#   Tools_linux/whisper   whisper-server, built static in Docker  captions
# Run once, from Git Bash, with Docker running:  ./tools/fetch_linux.sh
set -euo pipefail
cd "$(dirname "$0")/.."
ROOT="$PWD"; DL="$ROOT/Downloads_untrusted/linux_$(date +%Y%m%d_%H%M%S)"; mkdir -p "$DL" Tools_linux
NODE_VER=26.14.0; WHISPER_TAG=b5907
get() { echo "downloading $2"; curl -fsSL --retry 3 -o "$1" "$2"; }
if [ ! -f Tools_linux/ffmpeg/ffmpeg ]; then
  mkdir -p "$DL/ffmpeg" Tools_linux/ffmpeg; B=https://github.com/BtbN/FFmpeg-Builds/releases/download/latest
  get "$DL/ffmpeg/ffmpeg-master-latest-linux64-gpl.tar.xz" "$B/ffmpeg-master-latest-linux64-gpl.tar.xz"; get "$DL/ffmpeg/sums" "$B/checksums.sha256"
  (cd "$DL/ffmpeg" && grep " ffmpeg-master-latest-linux64-gpl.tar.xz$" sums | sha256sum -c -)
  (cd "$DL/ffmpeg" && tar xf ffmpeg-master-latest-linux64-gpl.tar.xz); cp "$DL"/ffmpeg/*/bin/ffmpeg "$DL"/ffmpeg/*/LICENSE.txt Tools_linux/ffmpeg/
fi
if [ ! -f Tools_linux/node/node ]; then
  mkdir -p "$DL/node" Tools_linux/node; N="node-v${NODE_VER}-linux-x64"
  get "$DL/node/$N.tar.xz" "https://nodejs.org/dist/v${NODE_VER}/$N.tar.xz"; get "$DL/node/sums" "https://nodejs.org/dist/v${NODE_VER}/SHASUMS256.txt"
  (cd "$DL/node" && grep " $N.tar.xz$" sums | sha256sum -c - && tar xf "$N.tar.xz" "$N/bin/node" "$N/LICENSE"); cp "$DL/node/$N/bin/node" "$DL/node/$N/LICENSE" Tools_linux/node/
fi
if [ ! -f Tools_linux/whisper/whisper-server ]; then
  mkdir -p Tools_linux/whisper; OUT="$(cygpath -w "$ROOT/Tools_linux/whisper" 2>/dev/null || echo "$ROOT/Tools_linux/whisper")"
  MSYS_NO_PATHCONV=1 docker run --rm -v "$OUT:/out" ubuntu:22.04 bash -c "set -e; apt-get update -qq; apt-get install -y -qq git cmake g++ ca-certificates >/dev/null; git clone -q --depth 1 -b $WHISPER_TAG https://github.com/ggml-org/whisper.cpp /w; cd /w
    cmake -B b -DCMAKE_BUILD_TYPE=Release -DBUILD_SHARED_LIBS=OFF -DGGML_NATIVE=OFF -DGGML_AVX2=ON -DGGML_FMA=ON -DGGML_F16C=ON -DGGML_OPENMP=OFF -DCMAKE_EXE_LINKER_FLAGS=-static > /dev/null
    cmake --build b -j 6 --target whisper-server > /dev/null; strip b/bin/whisper-server; cp b/bin/whisper-server LICENSE /out/"
fi
ls -la Tools_linux/*
