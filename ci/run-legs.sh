#!/usr/bin/env bash
# Runs the control, bug and fix legs on the booted emulator and collects logs per leg.
set -u -o pipefail

api="${1:?usage: run-legs.sh <api-level>}"
package="com.example.testactivityrecreationrepro"
instrumentation="$package/$package.TestInstrumentation"
out="artifacts/api-$api"
mkdir -p "$out"

adb logcat -G 16M
adb shell getprop ro.build.version.sdk | tr -d '\r' > "$out/sdk.txt"
{
    echo "dotnet: $(dotnet --version)"
    echo "maui-controls: $(python3 -I -c "import json; print(next((k.split('/')[1] for k in json.load(open('obj/project.assets.json'))['libraries'] if k.lower().startswith('microsoft.maui.controls/')), '?'))")"
    echo "fingerprint: $(adb shell getprop ro.build.fingerprint | tr -d '\r')"
} > "$out/versions.txt" 2>&1 || true

adb shell input keyevent KEYCODE_WAKEUP
adb shell wm dismiss-keyguard

install_apk() {
    local apk="$1" log="$2"
    adb uninstall "$package" > /dev/null 2>&1 || true
    timeout 300 adb install -r "$apk" > "$log" 2>&1 || { sleep 10; timeout 300 adb install -r "$apk" > "$log" 2>&1; } || { cat "$log"; return 1; }
}

run_leg() {
    local leg="$1" font_scale="$2"
    local dir="$out/$leg"
    mkdir -p "$dir"
    adb shell settings put system font_scale 1.0
    adb shell am force-stop "$package"
    sleep 2
    adb logcat -c
    echo "leg=$leg font_scale=$font_scale"
    timeout 240 adb shell am instrument -w -r -e trigger "font-scale" -e font_scale "$font_scale" "$instrumentation" > "$dir/instrument.txt" 2>&1
    echo "$?" > "$dir/instrument-exit.txt"
    adb logcat -d > "$dir/logcat.txt"
    adb logcat -d -s TestActivityRecreationRepro:I > "$dir/repro.txt"
    adb logcat -d -b crash > "$dir/crash.txt"
    adb shell settings put system font_scale 1.0
}

status=0
install_apk apks/upstream.apk "$out/install-upstream.txt" || status=1
if [ "$status" -eq 0 ]; then
    run_leg control 1.0
    run_leg bug 1.15
fi

install_apk apks/patched.apk "$out/install-patched.txt" || status=1
if [ "$status" -eq 0 ]; then
    run_leg fix 1.15
fi
exit "$status"
