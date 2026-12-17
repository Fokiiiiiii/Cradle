#!/usr/bin/env bash
# Launcher smoke test on an emulator: first start, rotation, and the process being killed in the background. There is no
# Termux here, so the launcher stays on its first setup screen; what this checks is that it never crashes or loses its state.
set -euo pipefail
apk=$1 out=$2 termux=${3:-}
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
# Taps the middle of the element whose text is $1 (or, failing that, starts with it) in a UI dump, buttons first.
tap_text() {
    local point
    point=$(python3 - "$1" "$2" <<'PY'
import re, sys
import xml.etree.ElementTree as ET
want, dump = sys.argv[1], sys.argv[2]
try:
    tree = ET.parse(dump)
except (OSError, ET.ParseError):
    raise SystemExit(1)
parent = {child: node for node in tree.iter() for child in node}
def clickable(node):
    while node is not None:
        if node.get("clickable") == "true":
            return True
        node = parent.get(node)
    return False
nodes = list(tree.iter("node"))
# A button can share its words with the screen's title, so a match inside something clickable comes first.
for match in (lambda t: t == want, lambda t: t.startswith(want)):
    for node in sorted(nodes, key=lambda n: not clickable(n)):
        if match(node.get("text", "")):
            x1, y1, x2, y2 = map(int, re.findall(r"\d+", node.get("bounds", "")))
            print((x1 + x2) // 2, (y1 + y2) // 2)
            raise SystemExit(0)
raise SystemExit(1)
PY
    ) || return 1
    adb shell input tap $point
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

# With Termux (its x86_64 build, as this emulator runs x86_64): the setup steps a player takes, up to installing the
# server, which then stops because the server needs a 64-bit ARM phone. This checks the launcher and Termux talk.
screen_has() { grep -qF "$1" "$out/$2.xml" 2>/dev/null; }
wait_for_text() {
    local text=$1 name=$2 until=$((SECONDS + $3))
    # A screen dump takes a few seconds itself, so the limit is on the clock, not on the number of looks.
    while ((SECONDS < until)); do
        shot "$name" >/dev/null
        screen_has "$text" "$name" && { shot "$name"; return 0; }
        sleep 2
    done
    shot "$name"
    return 1
}
if [[ -n $termux ]]; then
    adb install -r "$termux"
    # Termux asks for storage itself in the pasted command; granting it here keeps the test to the launcher's steps.
    adb shell pm grant com.termux android.permission.READ_EXTERNAL_STORAGE || true
    adb shell pm grant com.termux android.permission.WRITE_EXTERNAL_STORAGE || true
    launch
    wait_for_text "Allow Termux control" 6-termux-installed 20 || { echo "the launcher did not see Termux"; exit 1; }
    tap_text "Allow Termux control" "$out/6-termux-installed.xml"
    wait_for_text "Allow" 7-permission-question 15 || { echo "no permission question for Termux control"; exit 1; }
    tap_text "Allow" "$out/7-permission-question.xml"
    wait_for_text "Copy command and open Termux" 8-permission-given 20 || { echo "the launcher did not move on after Allow"; exit 1; }
    tap_text "Copy command and open Termux" "$out/8-permission-given.xml"
    # Termux unpacks its own system on first start.
    sleep 90
    shot 9-termux
    # Termux asks for notifications on its first start; a player taps Allow, as the step's hint says.
    if screen_has "Allow" 9-termux; then
        tap_text "Allow" "$out/9-termux.xml"
        sleep 3
        shot 9-termux-answered
    fi
    adb shell input keycombination KEYCODE_CTRL_LEFT KEYCODE_ALT_LEFT KEYCODE_V
    sleep 2
    adb shell input keyevent KEYCODE_ENTER
    sleep 15
    adb exec-out screencap -p > "$out/10-pasted.png"
    launch
    shot 11-back-in-launcher
    if screen_has "I pasted it" 11-back-in-launcher; then
        tap_text "I pasted it" "$out/11-back-in-launcher.xml"
    fi
    # The launcher now asks Termux, installs the server, and is told this phone cannot run it.
    if ! wait_for_text "64-bit ARM" 12-install-result 600; then
        echo "the launcher did not reach the server install through Termux"
        exit 1
    fi
    # Nothing to retry on a phone that cannot run the server.
    ! screen_has "Try again" 12-install-result || { echo "a retry that can only fail is offered"; exit 1; }
fi

adb logcat -d > "$out/logcat.txt"
if grep -nE "FATAL EXCEPTION|ANR in $package|Process: $package" "$out/logcat.txt"; then
    grep -A40 "FATAL EXCEPTION" "$out/logcat.txt" || true
    echo "the launcher crashed or stopped responding"
    exit 1
fi
echo "launcher emulator smoke passed"
