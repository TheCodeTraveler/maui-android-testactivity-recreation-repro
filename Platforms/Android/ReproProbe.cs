using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Android.OS;
using Android.Util;

namespace Microsoft.Maui.TestUtils.DeviceTests.Runners.HeadlessRunner
{
	// Shared by the stand-in HeadlessTestRunner of each runner version. It counts how often a pass starts and runs the one probe that sets the font scale.
	static class ReproProbe
	{
		public const string LogTag = "TestActivityRecreationRepro";

		static readonly TimeSpan executionContextTimeout = TimeSpan.FromSeconds(30);
		static readonly TimeSpan recreationTimeout = TimeSpan.FromSeconds(30);
		static readonly TimeSpan strayPassGracePeriod = TimeSpan.FromSeconds(8);

		static int passesStarted;

		public static int StartPass()
		{
			var passNumber = Interlocked.Increment(ref passesStarted);
			Log.Info(LogTag, $"PASS_STARTED number={passNumber} pid={Process.MyPid()} thread={System.Environment.CurrentManagedThreadId}");
			return passNumber;
		}

		public static async Task<string> RunAsync()
		{
			var result = await RunProbeAsync();
			Log.Info(LogTag, "REPRO_RESULT " + result);
			return result;
		}

		static async Task<string> RunProbeAsync()
		{
			var fontScaleValue = MauiTestInstrumentation.Current.Arguments?.GetString("font_scale") ?? "1.0";
			try
			{
				// 11.0.10 assigns CurrentExecutionContext only after StartActivitySync returns, which can be after this code starts.
				await WaitUntilAsync(() => MauiTestInstrumentation.Current.CurrentExecutionContext is not null, executionContextTimeout);
				if (MauiTestInstrumentation.Current.CurrentExecutionContext is null)
					throw new TimeoutException("MauiTestInstrumentation.CurrentExecutionContext was not set within 30 s.");

				var windowBefore = TestWindow.PlatformWindow;

				// The bug and control cases take this same path; the control passes the font scale that is already set, so nothing changes.
				await Task.Run(() => RunShellCommand($"settings put system font_scale {fontScaleValue}"));
				await WaitUntilAsync(() => windowBefore.IsDestroyed, recreationTimeout);

				await Task.Delay(strayPassGracePeriod);

				var windowAfter = TestWindow.PlatformWindow;
				var fontScale = global::Android.App.Application.Context.Resources?.Configuration?.FontScale ?? 0f;

				return string.Create(CultureInfo.InvariantCulture,
					$"{{\"runner\":\"{RunnerVariant}\",\"fontScaleValue\":\"{fontScaleValue}\"," +
					$"\"passesStarted\":{Volatile.Read(ref passesStarted)}," +
					$"\"firstActivityDestroyed\":{Json(windowBefore.IsDestroyed)}," +
					$"\"testWindowIsDestroyed\":{Json(windowAfter.IsDestroyed)}," +
					$"\"testWindowIsFirstActivity\":{Json(ReferenceEquals(windowBefore, windowAfter))}," +
					$"\"applicationFontScale\":{fontScale},\"pid\":{Process.MyPid()}}}");
			}
			catch (Exception exception)
			{
				var message = exception.Message.Replace("\\", "\\\\").Replace("\"", "'").Replace("\n", " ").Replace("\r", " ");
				return string.Create(CultureInfo.InvariantCulture,
					$"{{\"runner\":\"{RunnerVariant}\",\"fontScaleValue\":\"{fontScaleValue}\",\"passesStarted\":{Volatile.Read(ref passesStarted)}," +
					$"\"error\":\"{exception.GetType().Name}: {message}\",\"pid\":{Process.MyPid()}}}");
			}
		}

		static string RunnerVariant =>
#if MAIN_RUNNER && PATCHED_RUNNER
			"main-patched";
#elif MAIN_RUNNER
			"main";
#elif PATCHED_RUNNER
			"patched";
#else
			"upstream";
#endif

		static string Json(bool value) => value ? "true" : "false";

		// The shell command needs the shell uid, which only the instrumentation's UiAutomation has.
		static void RunShellCommand(string command)
		{
			var uiAutomation = MauiTestInstrumentation.Current.UiAutomation
				?? throw new InvalidOperationException("The instrumentation has no UiAutomation.");
			var output = uiAutomation.ExecuteShellCommand(command);
			using var input = new ParcelFileDescriptor.AutoCloseInputStream(output);
			while (input.Read() != -1)
			{
			}
		}

		static async Task WaitUntilAsync(Func<bool> condition, TimeSpan timeout)
		{
			var deadline = DateTime.UtcNow + timeout;
			while (!condition() && DateTime.UtcNow < deadline)
				await Task.Delay(250);
		}
	}
}
