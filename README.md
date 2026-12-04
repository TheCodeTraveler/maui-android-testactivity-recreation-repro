# [Android][TestUtils] A recreated `MauiTestActivity` starts a second test pass, and `TestWindow` keeps the destroyed activity

When Android recreates the headless test activity (any configuration change that the generated `TestActivity` does not declare, for example a font-scale change), `MauiTestActivity.OnCreate` starts a second device-test pass in the same process, and `TestWindow.PlatformWindow` keeps returning the destroyed first activity. This is MAUI test infrastructure (`src/TestUtils`), not shipped product code. It is not on nuget.org, so it affects repos that build or vendor it.

CI: (run link added after the first run)
Upstream issue: (to be filed)

## Reproduce locally

Needs an x86_64 emulator (API 34 or 36) visible to `adb`, and the `maui-android` workload.

```bash
dotnet build TestActivityRecreationRepro.csproj -c Release -f net11.0-android
adb install -r bin/Release/net11.0-android/android-x64/*-Signed.apk
adb shell settings put system font_scale 1.0
adb shell am instrument -w -r -e font_scale 1.15 \
  com.example.testactivityrecreationrepro/com.example.testactivityrecreationrepro.TestInstrumentation
adb shell settings put system font_scale 1.0
```

With the bug, the output contains `INSTRUMENTATION_RESULT: repro-result=` with `"passesStarted":2` and `"testWindowIsDestroyed":true`.

Use `-e font_scale 1.0` for the control. Build with `-p:PatchedRunner=true` for the fix. CI does all three.

## Observed vs expected (upstream runner, font scale changed during the pass)

| | Observed | Expected |
|---|---|---|
| Test passes started | 2 (`PASS_STARTED number=1` and `number=2`, same pid) | 1 |
| `TestWindow.PlatformWindow` after the recreation | the destroyed first activity (`IsDestroyed == true`) | the live activity |

Pinned: .NET SDK 11.0.100, Microsoft.Maui.Controls 11.0.10, runner sources from dotnet/maui tag `11.0.10` (`5e4acac29f253a7e969c2bf0f6479eb110783be2`); `main` has the same code.

## Cases

All three run the same probe app. The activity's `OnCreate` starts the pass. The probe waits for the instrumentation's execution context, caches `TestWindow.PlatformWindow`, runs `settings put system font_scale <value>` through its `UiAutomation`, waits up to 30 s for the first activity to be destroyed, waits 8 s for a stray pass, then reports.

| Case | Runner | `font_scale` set | Asserted |
|---|---|---|---|
| control | upstream | 1.0 (unchanged) | 1 pass, activity not recreated, window alive |
| bug | upstream | 1.15 | activity recreated, 2 passes, `TestWindow` returns the destroyed activity |
| fix | patched | 1.15 | activity recreated, 1 pass, `TestWindow` returns the new activity |

Control and bug take the same path, including the `UiAutomation` shell command and the destroy wait, and differ only by the font scale value (1.0 changes nothing). Every case fails when its probe result is missing, when the runner variant does not match, when the probe reports an error, when logcat disagrees with the app's own pass count, or when any check differs from its expected value. The workflow is green only when the bug case shows the bug and the control and fix cases are clean, on API 36 and 34. Each job summary lists expected against observed per check.

`vendor/upstream` is the dotnet/maui `11.0.10` source, verbatim; a CI step diffs it against GitHub. The runner's xUnit part is replaced by `Platforms/Android/HeadlessTestRunner.cs`, a stand-in that counts passes, because the defect is in the activity, instrumentation and `TestWindow` code. `RunnerGenerator` emits four Android types: `MainApplication`, `MainActivity` (the visual runner), `TestInstrumentation` and `TestActivity`. The three that the headless run uses are in `Platforms/Android/GeneratedEquivalents.cs`, under the names `TestApplication`, `TestInstrumentation` and `TestActivity` with the same `ConfigurationChanges`; `MainActivity` is left out.

## Root cause

- `MauiTestActivity.OnCreate` unconditionally calls `Task.Run(RunTestsAsync)`. A recreated activity runs `OnCreate` again, so a second pass starts next to the first. Both write the same results file.
- The generated `TestActivity` lists only `ScreenSize | Orientation | UiMode | ScreenLayout | SmallestScreenSize` in `ConfigurationChanges`, so font scale, locale, density and similar changes recreate it.
- `MauiTestInstrumentation` sets `CurrentExecutionContext` once, and `TestWindow` caches the first activity forever.

## Recommended fix

`vendor/patched` (the same change CommunityToolkit.Maui ships): one pass per process (a static task that a recreated activity joins; its completion source uses `RunContinuationsAsynchronously` so continuations do not run inline on the thread that completes it), the recreated activity becomes `CurrentExecutionContext`, and `TestWindow` drops a destroyed cached activity. CI prints the diff in the job summary. Declaring more `ConfigChanges` on the generated activity would not cover every case, because an overlay change cannot be declared.

## License

MIT, see `LICENSE`. `vendor/` holds .NET Foundation and Contributors code under its MIT license: `vendor/LICENSE-dotnet-maui.txt`.
