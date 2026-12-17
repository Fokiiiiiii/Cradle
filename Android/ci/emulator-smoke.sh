#!/usr/bin/env bash
# Launcher smoke test on an emulator: first start, rotation, and the process being killed in the background. There is no
# Termux here, so the launcher stays on its first setup screen; what this checks is that it never crashes or loses its state.
set -euo pipefail
apk=$1 out=$2
package=jp.cradle.link
mkdir -p "$out"
adb install -r "$apk"
adb logcat -c
launch() { adb shell am start -W -n "$package/.MainActivity" >/dev/null; sleep 5; }
shot() {
    adb exec-out screencap -p > "$out/$1.png"
    adb shell uiautomator dump /sdcard/ui.xml >/dev/null 2>&1 && adb pull /sdcard/ui.xml "$out/$1.xml" >/dev/null 2>&1 || true
    # What the screen says, in the job log: the words a player would read.
    echo "--- $1"
    [[ -s $out/$1.xml ]] && grep -o 'text="[^"]\+"' "$out/$1.xml" | sed 's/^text="//; s/"$//' || true
}
alive() { adb shell pidof "$package" >/dev/null; }
# Taps the middle of the element whose text is exactly $1 in a UI dump.
tap_text() {
    local bounds
    bounds=$(grep -o "text=\"$1\"[^>]*bounds=\"\[[0-9]*,[0-9]*\]\[[0-9]*,[0-9]*\]\"" "$2" 2>/dev/null | head -n 1 \
        | sed 's/.*bounds="\[\([0-9]*\),\([0-9]*\)\]\[\([0-9]*\),\([0-9]*\)\]"/\1 \2 \3 \4/') || return 1
    [[ -n $bounds ]] || return 1
    set -- $bounds
    adb shell input tap $((($1 + $3) / 2)) $((($2 + $4) / 2))
}

launch
shot 0-notification-question
# The player answers Allow; the rest of the test looks at the launcher itself.
tap_text "Allow" "$out/0-notification-question.xml" || adb shell pm grant "$package" android.permission.POST_NOTIFICATIONS
sleep 3
shot 1-first-start
alive || { echo "the launcher is not running after it was opened"; exit 1; }
first_pid=$(adb shell pidof "$package")

adb shell settings put system accelerometer_rotation 0
adb shell settings put system user_rotation 1
sleep 4
shot 2-landscape
adb shell settings put system user_rotation 0
sleep 4
shot 3-portrait
[[ $(adb shell pidof "$package") == "$first_pid" ]] || { echo "turning the phone restarted the launcher"; exit 1; }

# Android kills a launcher in the background when it needs memory; coming back must restore it, not crash.
adb shell input keyevent KEYCODE_HOME
sleep 2
adb shell am kill "$package"
sleep 2
! alive || { echo "the background launcher was not killed"; exit 1; }
launch
shot 4-after-process-death
alive || { echo "the launcher did not come back after being killed"; exit 1; }

# A rotation right after coming back, while the restored screen is still settling.
adb shell settings put system user_rotation 1
sleep 3
adb shell settings put system user_rotation 0
sleep 3
shot 5-rotated-after-restore
alive || { echo "the launcher died when turned after a restore"; exit 1; }

adb logcat -d > "$out/logcat.txt"
if grep -nE "FATAL EXCEPTION|ANR in $package|Process: $package" "$out/logcat.txt"; then
    grep -A40 "FATAL EXCEPTION" "$out/logcat.txt" || true
    echo "the launcher crashed or stopped responding"
    exit 1
fi
echo "launcher emulator smoke passed"
