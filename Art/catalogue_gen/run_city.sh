#!/bin/bash
# run_city.sh id... : model each city item (one Blender at a time, with the shared lock)
cd "$(dirname "$0")"
B="/c/Program Files/Blender Foundation/Blender 5.1/blender.exe"
while ! mkdir .blender_lock 2>/dev/null; do
  if [ -n "$(find .blender_lock -mmin +20 2>/dev/null)" ]; then rmdir .blender_lock; fi; sleep 10; done
for id in "$@"; do KIT_NOSCALE=1 "$B" -b --factory-startup -P items/city/$id.py 2>&1 | grep -E "\[kit\] DONE|Error|Traceback|line [0-9]+|error" | head -12; done
rmdir .blender_lock
