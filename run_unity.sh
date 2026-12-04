#!/bin/bash
# usage: run_unity.sh <Method>   e.g. TogetherBuild.Batch
# Unity runs at low priority on half the CPU cores, so the rest of the computer keeps room to work.
# Set UNITY to the Unity.exe to use if yours isn't the default Hub install of 6000.3.29f1.
cd "$(dirname "$0")"
ROOT_W="$(cygpath -w "$PWD")"
UNITY="${UNITY:-/c/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe}"
"$UNITY" -batchmode -quit -projectPath "$ROOT_W\\Game" -executeMethod "$1" -logFile "$ROOT_W\\unity_build.log" > /dev/null 2>&1 &
UPID=$!
sleep 3
powershell.exe -NoProfile -Command "\$n=[Environment]::ProcessorCount; \$mask=[int64]((1 -shl \$n) - 1) -bxor [int64]((1 -shl [int](\$n/2)) - 1); Get-Process Unity -ErrorAction SilentlyContinue | ForEach-Object { \$_.PriorityClass='BelowNormal'; \$_.ProcessorAffinity=[IntPtr]\$mask }" > /dev/null 2>&1
wait $UPID
echo "exit $?"
grep -E "\[Together\]|error CS|Shader error|Exception" unity_build.log | sort | uniq | head -30 | cut -c1-300
