using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Android.App;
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
		static readonly TimeSpan startActivityGracePeriod = TimeSpan.FromSeconds(6);
		static readonly TimeSpan strayPassGracePeriod = TimeSpan.FromSeconds(8);

		static int passesStarted;
		static int liveTestActivities;

		public static void TrackTestActivities(global::Android.App.Application application) =>
			application.RegisterActivityLifecycleCallbacks(new TestActivityTracker());

		sealed class TestActivityTracker : Java.Lang.Object, global::Android.App.Application.IActivityLifecycleCallbacks
		{
			public void OnActivityCreated(Activity activity, Bundle? savedInstanceState) => Record(activity, "CREATED", 1);
			public void OnActivityDestroyed(Activity activity) => Record(activity, "DESTROYED", -1);
			public void OnActivityPaused(Activity activity) { }
			public void OnActivityResumed(Activity activity) { }
			public void OnActivitySaveInstanceState(Activity activity, Bundle outState) { }
			public void OnActivityStarted(Activity activity) { }
			public void OnActivityStopped(Activity activity) { }

			static void Record(Activity activity, string lifecycleEvent, int change)
			{
				if (activity is not MauiTestActivity)
					return;

				var live = Interlocked.Add(ref liveTestActivities, change);
				Log.Info(LogTag, $"ACTIVITY_{lifecycleEvent} hash={activity.GetHashCode()} live={live}");
			}
		}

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
				// StartActivitySync must have returned before the font scale changes, or the recreated activity is handed back to the instrumentation. The 6 s is longer than Android's 5 s wait for the enter animation.
				await Task.Run(() => MauiTestInstrumentation.Current.WaitForIdleSync());
				await Task.Delay(startActivityGracePeriod);

				// 11.0.10 assigns CurrentExecutionContext only after StartActivitySync returns.
				await WaitUntilAsync(() => MauiTestInstrumentation.Current.CurrentExecutionContext is not null, executionContextTimeout);
				if (MauiTestInstrumentation.Current.CurrentExecutionContext is null)
					throw new TimeoutException("MauiTestInstrumentation.CurrentExecutionContext was not set within 30 s.");

				var windowBefore = TestWindow.PlatformWindow;

				// The bug and control cases take this same path; the control passes the font scale that is already set, so nothing changes.
				await Task.Run(() => RunShellCommand($"settings put system font_scale {fontScaleValue}"));
				await WaitUntilAsync(() => windowBefore.IsDestroyed, recreationTimeout);

				await Task.Delay(strayPassGracePeriod);

				var windowAfter = TestWindow.PlatformWindow;
				var executionContextIsAlive = MauiTestInstrumentation.Current.CurrentExecutionContext is not Activity executionActivity || !executionActivity.IsDestroyed;
				var fontScale = global::Android.App.Application.Context.Resources?.Configuration?.FontScale ?? 0f;

				return string.Create(CultureInfo.InvariantCulture,
					$"{{\"runner\":\"{RunnerVariant}\",\"fontScaleValue\":\"{fontScaleValue}\"," +
					$"\"passesStarted\":{Volatile.Read(ref passesStarted)}," +
					$"\"firstActivityDestroyed\":{Json(windowBefore.IsDestroyed)}," +
					$"\"testWindowIsDestroyed\":{Json(windowAfter.IsDestroyed)}," +
					$"\"testWindowIsFirstActivity\":{Json(ReferenceEquals(windowBefore, windowAfter))}," +
					$"\"executionContextIsAlive\":{Json(executionContextIsAlive)},\"liveTestActivities\":{Volatile.Read(ref liveTestActivities)}," +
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
