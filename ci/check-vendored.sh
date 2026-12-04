#!/usr/bin/env bash
# Proves vendor/upstream is dotnet/maui 11.0.10 verbatim and prints the fix as a diff.
set -u -o pipefail

tag="11.0.10"
base="https://raw.githubusercontent.com/dotnet/maui/$tag/src/TestUtils/src/DeviceTests.Runners"
status=0
check() {
    local remote="$1" local_name="$2"
    curl -fsSL "$base/$remote" -o "$RUNNER_TEMP/$local_name" || { echo "::error::could not download $remote"; status=1; return; }
    if diff -q "$RUNNER_TEMP/$local_name" "vendor/upstream/$local_name" > /dev/null; then
        echo "verbatim: $remote"
    else
        echo "::error::vendor/upstream/$local_name differs from dotnet/maui $tag"
        diff -u "$RUNNER_TEMP/$local_name" "vendor/upstream/$local_name" | head -40
        status=1
    fi
}

check HeadlessRunner/Android/MauiTestActivity.cs MauiTestActivity.cs
check HeadlessRunner/Android/MauiTestInstrumentation.cs MauiTestInstrumentation.cs
check TestWindow.cs TestWindow.cs
check TestServices.cs TestServices.cs
check TestOptions.cs TestOptions.cs
check HeadlessRunnerOptions.cs HeadlessRunnerOptions.cs

{
    echo "### The fix (vendor/patched against dotnet/maui $tag)"
    echo
    echo '```diff'
    for file in MauiTestActivity MauiTestInstrumentation TestWindow; do
        diff -u "vendor/upstream/$file.cs" "vendor/patched/$file.cs"
    done
    echo '```'
} >> "$GITHUB_STEP_SUMMARY"
exit "$status"
