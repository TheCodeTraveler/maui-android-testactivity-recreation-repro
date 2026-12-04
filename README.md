# [Android][TestUtils] A recreated `MauiTestActivity` starts a second test pass, and `TestWindow` keeps the destroyed activity

When Android recreates the headless test activity (any configuration change that the generated `TestActivity` does not declare, for example a font-scale change), `MauiTestActivity.OnCreate` starts a second device-test pass in the same process, and `TestWindow.PlatformWindow` keeps returning the destroyed first activity. This is MAUI test infrastructure (`src/TestUtils`), not shipped product code. It is not on nuget.org, so it affects repos that build or vendor it.

CI: https://github.com/TheCodeTraveler/maui-android-testactivity-recreation-repro/actions/workflows/repro.yml (green only when the bug cases show the bug and the control and fix cases are clean, on API 36 and 34)
Upstream issue: (to be filed)

## Reproduce locally

Needs an x86_64 emulator (API 34 or 36) visible to `adb`, and the `maui-android` workload. `RunnerVersion` is `upstream` (dotnet/maui 11.0.10, the default), `patched` (11.0.10 with the fix), `main` (dotnet/maui main at `0040fde`) or `main-patched`.

```bash
dotnet build TestActivityRecreationRepro.csproj -c Release -f net11.0-android -p:RunnerVersion=upstream
adb install -r bin/Release/net11.0-android/android-x64/*-Signed.apk
adb shell settings put system font_scale 1.0
adb shell am instrument -w -r -e font_scale 1.15 \
  com.example.testactivityrecreationrepro/com.example.testactivityrecreationrepro.TestInstrumentation
adb shell settings put system font_scale 1.0
adb logcat -d -s TestActivityRecreationRepro:I
```

With the bug, the log contains a `REPRO_RESULT` line with `"passesStarted":2` and `"testWindowIsDestroyed":true`. Use `-e font_scale 1.0` for the control. Rebuild with the other `RunnerVersion` values for the fix. CI does all six cases.

## Observed vs expected (font scale changed during the pass)

| | Observed | Expected |
|---|---|---|
| Test passes started | 2 (`PASS_STARTED number=1` and `number=2`, same pid) | 1 |
| `TestWindow.PlatformWindow` after the recreation | the destroyed first activity (`IsDestroyed == true`) | the live activity |

On 11.0.10 the recreated activity makes a second call of `HeadlessTestRunner.RunTestsAsync` (`MauiTestActivity.cs`, `OnCreate`). On main the real runner would throw "already started a test run" from `HeadlessTestRunner.RunTestsAsync` (`_started` check, singleton), so the recreated activity finishes at once and `TestWindow` still holds the first activity.

Pinned:
- .NET SDK 11.0.100, workload set 11.0.100.1, Microsoft.Maui.Controls 11.0.10, Release, `net11.0-android`, `android-x64`.
- Runner sources from dotnet/maui tag `11.0.10` (`5e4acac29f253a7e969c2bf0f6479eb110783be2`) and from main at commit `0040fde00201b6e4e16859f3022d58bbc9fa3f57`, both verbatim.
- Emulator images: google_apis x86_64 API 34 and API 36 on `ubuntu-24.04`; each job's `versions.txt` has the full fingerprint, `dotnet workload --info` and the Android runtime found in the APK.

## Cases

All six run the same probe app. The activity starts the pass. The probe waits for the instrumentation's execution context, caches `TestWindow.PlatformWindow`, runs `settings put system font_scale <value>` through its `UiAutomation`, waits up to 30 s for the first activity to be destroyed, waits 8 s for a stray pass, then logs `REPRO_RESULT`.

| Case | Runner | `font_scale` set | Asserted |
|---|---|---|---|
| control | 11.0.10 | 1.0 (unchanged) | 1 pass, activity not recreated, window alive |
| bug | 11.0.10 | 1.15 | activity recreated, 2 passes, `TestWindow` returns the destroyed activity |
| fix | 11.0.10 + fix | 1.15 | activity recreated, 1 pass, `TestWindow` returns the new activity |
| control-main | main | 1.0 | same as control |
| bug-main | main | 1.15 | same as bug (2 calls of the runner) |
| fix-main | main + fix | 1.15 | same as fix |

Control and bug take the same path, including the `UiAutomation` shell command and the destroy wait, and differ only by the font scale value (1.0 changes nothing). Every case fails when its result is missing, when the runner version does not match, when the probe reports an error, when the log disagrees with the app's own pass count, or when any check differs from its expected value. The workflow is green only when the bug cases show the bug and the other cases are clean, on API 36 and 34. Each job summary lists expected against observed per check, including the font scale the application observed.

`vendor/upstream` and `vendor/main` are dotnet/maui sources, verbatim; a CI step diffs them against GitHub. The runner's xUnit part is replaced by a stand-in (`Platforms/Android/HeadlessTestRunner.cs` for 11.0.10, `Platforms/Android/MainHeadlessTestRunner.cs` for main) that counts passes, because the defect is in the activity, instrumentation and `TestWindow` code. On main the stand-in is registered as a singleton, like `UseHeadlessRunner` does, and throws on its second call like the real runner. `RunnerGenerator` emits four Android types: `MainApplication`, `MainActivity` (the visual runner), `TestInstrumentation` and `TestActivity`. The three that the headless run uses are in `Platforms/Android/GeneratedEquivalents.cs`, under the names `TestApplication`, `TestInstrumentation` and `TestActivity` with the same `ConfigurationChanges`; `MainActivity` is left out.

## Root cause

- 11.0.10: `MauiTestActivity.OnCreate` unconditionally calls `Task.Run` to start a pass, and a recreated activity runs `OnCreate` again. On main the guard is a per-instance `_started` field checked in `OnPostResume`, and a recreated activity is a new instance with `_started == 0`.
- The generated `TestActivity` lists only `ScreenSize | Orientation | UiMode | ScreenLayout | SmallestScreenSize` in `ConfigurationChanges` (`RunnerGenerator.cs`, both versions), so font scale, locale, density and similar changes recreate it.
- `TestWindow` caches the first activity forever, on both versions. In 11.0.10 `MauiTestInstrumentation` also sets `CurrentExecutionContext` once; main updates it from the recreated activity, but `TestWindow` has already cached the first one.

## Recommended fix

`vendor/patched` (11.0.10) and `vendor/main-patched` (main) differ from their originals as CI prints in the job summary:
- One pass per process: a static guard and task that a recreated activity joins. On 11.0.10 the completion source uses `RunContinuationsAsynchronously` so continuations do not run inline on the thread that completes it.
- The recreated activity becomes `CurrentExecutionContext`.
- `TestWindow` drops a destroyed cached activity.

The 11.0.10 version is the same change CommunityToolkit.Maui ships. Declaring more `ConfigChanges` on the generated activity would not cover every case, because an overlay change cannot be declared.

## License

MIT, see `LICENSE`. `vendor/` holds .NET Foundation and Contributors code under its MIT license: `vendor/LICENSE-dotnet-maui.txt`.
