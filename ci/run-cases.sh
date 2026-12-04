#!/usr/bin/env bash
set -u -o pipefail

api="${1:?usage: run-cases.sh <api-level>}"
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
    echo "android runtime in the APK: $(unzip -l apks/upstream.apk | grep -Eo 'libcoreclr[A-Za-z0-9_.-]*|libmonosgen[A-Za-z0-9_.-]*' | sort -u | tr '\n' ' ')"
    echo "--- dotnet workload --info"
    dotnet workload --info
} > "$out/versions.txt" 2>&1 || true

adb shell input keyevent KEYCODE_WAKEUP
adb shell wm dismiss-keyguard

install_apk() {
    local apk="$1" log="$2"
    adb uninstall "$package" > /dev/null 2>&1 || true
    timeout 300 adb install -r "$apk" > "$log" 2>&1 || { sleep 10; timeout 300 adb install -r "$apk" > "$log" 2>&1; } || { cat "$log"; return 1; }
}

run_case() {
    local case_name="$1" font_scale="$2"
    local dir="$out/$case_name"
    mkdir -p "$dir"
    adb shell settings put system font_scale 1.0
    adb shell am force-stop "$package"
    sleep 2
    adb logcat -c
    echo "case=$case_name font_scale=$font_scale"
    timeout 240 adb shell am instrument -w -r -e font_scale "$font_scale" "$instrumentation" > "$dir/instrument.txt" 2>&1
    echo "$?" > "$dir/instrument-exit.txt"
    adb logcat -d > "$dir/logcat.txt"
    adb logcat -d -s TestActivityRecreationRepro:I > "$dir/repro.txt"
    adb logcat -d -b crash > "$dir/crash.txt"
    adb shell settings put system font_scale 1.0
}

status=0
install_and_run() {
    local apk_name="$1"
    shift
    install_apk "apks/$apk_name.apk" "$out/install-$apk_name.txt" || { status=1; return; }
    while [ "$#" -gt 0 ]; do
        run_case "$1" "$2"
        shift 2
    done
}

install_and_run upstream control 1.0 bug 1.15
install_and_run patched fix 1.15
install_and_run main control-main 1.0 bug-main 1.15
install_and_run main-patched fix-main 1.15
exit "$status"
