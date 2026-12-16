#!/bin/bash
# ship_city.sh id... : to_unity for those ids (one Blender at a time), then the Unity import of what is newer
cd "$(dirname "$0")"
B="/c/Program Files/Blender Foundation/Blender 5.1/blender.exe"
while ! mkdir .blender_lock 2>/dev/null; do
  if [ -n "$(find .blender_lock -mmin +20 2>/dev/null)" ]; then rmdir .blender_lock; fi; sleep 10; done
"$B" -b --factory-startup -P to_unity.py -- "$@" 2>&1 | tail -2
rmdir .blender_lock
