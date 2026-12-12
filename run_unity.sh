#!/bin/bash
# usage: run_unity.sh <Method>   e.g. TogetherBuild.Batch
# Unity runs at low priority on half the CPU cores, so the rest of the computer keeps room to work.
# Set UNITY to the Unity.exe to use if yours isn't the default Hub install of 6000.3.29f1.
cd "$(dirname "$0")"
# one Unity at a time on this project (another run waits its turn; a lock older than 40 minutes is stale)
LOCK="$PWD/.unity_lock"
while ! mkdir "$LOCK" 2>/dev/null; do
  if [ -n "$(find "$LOCK" -maxdepth 0 -mmin +40 2>/dev/null)" ]; then rmdir "$LOCK" 2>/dev/null; continue; fi
  echo "waiting for the other Unity run to finish..."; sleep 20
done
trap 'rmdir "$LOCK" 2>/dev/null' EXIT
ROOT_W="$(cygpath -w "$PWD")"
UNITY="${UNITY:-/c/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe}"
"$UNITY" -batchmode -quit -projectPath "$ROOT_W\\Game" -executeMethod "$1" -logFile "$ROOT_W\\unity_build.log" > /dev/null 2>&1 &
UPID=$!
sleep 3
powershell.exe -NoProfile -Command "\$n=[Environment]::ProcessorCount; \$mask=[int64]((1 -shl \$n) - 1) -bxor [int64]((1 -shl [int](\$n/2)) - 1); Get-Process Unity -ErrorAction SilentlyContinue | ForEach-Object { \$_.PriorityClass='BelowNormal'; \$_.ProcessorAffinity=[IntPtr]\$mask }" > /dev/null 2>&1
wait $UPID
echo "exit $?"
grep -E "\[Together\]|error CS|Shader error|Exception" unity_build.log | sort | uniq | head -30 | cut -c1-300
