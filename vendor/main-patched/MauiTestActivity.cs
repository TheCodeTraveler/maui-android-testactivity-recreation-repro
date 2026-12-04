#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Microsoft.Maui.TestUtils.DeviceTests.Runners.HeadlessRunner;

public abstract class MauiTestActivity : MauiAppCompatActivity
{
	// One test pass per process: Android may recreate the activity, and the new instance must join the pass, not start another.
	static int s_started;
	static Task<NativeTestResult>? s_testPass;

	int _joined;
	public TaskCompletionSource<NativeTestResult> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

	protected override void OnPostResume()
	{
		base.OnPostResume();
		if (Interlocked.Exchange(ref _joined, 1) != 0)
			return;

		MauiTestInstrumentation.Current.CurrentExecutionContext = this;
		if (Interlocked.Exchange(ref s_started, 1) == 0)
			s_testPass = Task.Run(() => MauiTestInstrumentation.Current.RunTestsAsync());

		_ = CompleteWhenThePassEndsAsync(s_testPass!);
	}

	async Task CompleteWhenThePassEndsAsync(Task<NativeTestResult> testPass)
	{
		try
		{
			Completion.TrySetResult(await testPass);
		}
		catch (Exception exception)
		{
			Completion.TrySetException(exception);
		}
		finally
		{
			RunOnUiThread(Finish);
		}
	}
}
