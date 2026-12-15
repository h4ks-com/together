#!/bin/bash
# Emoji typed into the chat box as a keyboard types them: they get into the box, are sent whole, and burst out of the one
# who said them (silent: no window, graphics or sound; saving off). Then, in a real window kept off the screen, letters and
# emoji sent as Windows sends them come out in the order typed. About a minute.
# usage: test_emoji.sh [game folder]
cd "$(dirname "$0")"
GAME="${1:-Build}"; LOG="$(mktemp)"
"$GAME/Together.exe" -batchmode -nographics -tg-autotest -tg-name T -tg-avatar none -tg-relay 127.0.0.1 -tg-port 47999 -tg-key emojitest -tg-emojitype -logFile "$(cygpath -w "$LOG")" > /dev/null 2>&1 &
for i in $(seq 1 60); do grep -aq "EmojiType\] box open" "$LOG" 2>/dev/null && break; sleep 1; done
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'emojitest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
grep -a "^\[EmojiType\]\|^\[Emoji\]\|Exception" "$LOG"
[ "$(grep -ac "^\[EmojiType\] ok" "$LOG")" = 2 ] || exit 1
LOG="$(mktemp)"
PS="powershell.exe -NoProfile -ExecutionPolicy Bypass -File test_emoji_window.ps1"
"$GAME/Together.exe" -screen-fullscreen 0 -screen-width 480 -screen-height 270 -tg-autotest -tg-name T -tg-avatar none -tg-relay 127.0.0.1 -tg-port 47999 -tg-key emojiwin -tg-emojitype -logFile "$(cygpath -w "$LOG")" > /dev/null 2>&1 &
$PS
for i in $(seq 1 90); do grep -aq "EmojiType\] box open" "$LOG" 2>/dev/null && break; sleep 1; done; sleep 1
$PS -Type; sleep 2
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'emojiwin' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
grep -a "^\[EmojiType\] the box\|Exception" "$LOG"
grep -a "^\[EmojiType\] the box" "$LOG" | tail -n 1 | grep -q '"hi 🎉❤️ yo"' || exit 1
# the picker: pressed, searched, scrolled; then a line put away unsent is typed on with the caret at its end
LOG="$(mktemp)"
"$GAME/Together.exe" -screen-fullscreen 0 -screen-width 960 -screen-height 540 -tg-autotest -tg-name T -tg-avatar none -tg-relay 127.0.0.1 -tg-port 47999 -tg-key emojiwin -tg-emojipick -logFile "$(cygpath -w "$LOG")" > /dev/null 2>&1 &
$PS
for i in $(seq 1 120); do grep -aq "EmojiType\] box open" "$LOG" 2>/dev/null && break; sleep 1; done; sleep 1
$PS -Type; sleep 2
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'emojiwin' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
grep -a "^\[EmojiPick\]\|Exception" "$LOG"; grep -a "^\[EmojiType\] the box" "$LOG" | tail -n 1
grep -aq "^\[EmojiPick\] done: 0 wrong" "$LOG" && grep -a "^\[EmojiType\] the box" "$LOG" | tail -n 1 | grep -q '"kept hi 🎉❤️ yo"'
