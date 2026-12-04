#!/usr/bin/env bash
set -u -o pipefail

# 11.0.10 is the tag the repro app compiles against; main is pinned to the commit that was checked.
tag="11.0.10"
main_commit="0040fde00201b6e4e16859f3022d58bbc9fa3f57"
status=0

check() {
    local ref="$1" folder="$2" remote="$3" local_name="$4"
    local base="https://raw.githubusercontent.com/dotnet/maui/$ref/src/TestUtils/src/DeviceTests.Runners"
    curl -fsSL "$base/$remote" -o "$RUNNER_TEMP/$folder-$local_name" || { echo "::error::could not download $remote at $ref"; status=1; return; }
    if diff -q "$RUNNER_TEMP/$folder-$local_name" "vendor/$folder/$local_name" > /dev/null; then
        echo "verbatim: $folder/$local_name = $remote at $ref"
    else
        echo "::error::vendor/$folder/$local_name differs from dotnet/maui $ref"
        diff -u "$RUNNER_TEMP/$folder-$local_name" "vendor/$folder/$local_name" | head -40
        status=1
    fi
}

check_all() {
    local ref="$1" folder="$2"
    check "$ref" "$folder" HeadlessRunner/Android/MauiTestActivity.cs MauiTestActivity.cs
    check "$ref" "$folder" HeadlessRunner/Android/MauiTestInstrumentation.cs MauiTestInstrumentation.cs
    check "$ref" "$folder" TestWindow.cs TestWindow.cs
    check "$ref" "$folder" TestServices.cs TestServices.cs
    check "$ref" "$folder" TestOptions.cs TestOptions.cs
    check "$ref" "$folder" HeadlessRunnerOptions.cs HeadlessRunnerOptions.cs
}

check_all "$tag" upstream
check_all "$main_commit" main

print_fix() {
    local original="$1" patched="$2" title="$3"
    {
        echo "### $title"
        echo
        echo '```diff'
        for file in MauiTestActivity MauiTestInstrumentation TestWindow; do
            diff -u "vendor/$original/$file.cs" "vendor/$patched/$file.cs"
        done
        echo '```'
    } >> "$GITHUB_STEP_SUMMARY"
}

print_fix upstream patched "The fix against dotnet/maui $tag (vendor/patched)"
print_fix main main-patched "The fix against dotnet/maui main at ${main_commit:0:7} (vendor/main-patched)"
exit "$status"
