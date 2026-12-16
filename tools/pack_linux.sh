#!/bin/bash
# Packs Build_Linux/Together into dist/Together-linux-x64.tar.gz, with the programs in it marked as programs.
set -euo pipefail
cd "$(dirname "$0")/../Build_Linux"; OUT="../dist/Together-linux-x64.tar"; mkdir -p ../dist; T=$(mktemp -d)
find Together -type d -not -name "*DoNotShip*" -not -path "*DoNotShip*" > "$T/dirs"
find Together -type f -not -path "*DoNotShip*" > "$T/all"
grep -E '/(play\.sh|Together\.x86_64|UnityWebBrowser\.Engine\.Cef|chrome-sandbox|chrome_crashpad_handler|ffmpeg|node|whisper-server|[^/]*\.so(\.[0-9]+)*)$' "$T/all" | grep -v "/node_modules/" > "$T/run"
grep -vxFf "$T/run" "$T/all" > "$T/plain"
tar cf "$OUT" --owner=0 --group=0 --mode=755 --no-recursion -T "$T/dirs"
tar rf "$OUT" --owner=0 --group=0 --mode=755 -T "$T/run"
tar rf "$OUT" --owner=0 --group=0 --mode=644 -T "$T/plain"
gzip -f -6 "$OUT"; rm -r "$T"; ls -la "$OUT.gz"
