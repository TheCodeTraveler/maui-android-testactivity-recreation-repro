#nullable enable
using System;
using System.Threading.Tasks;
using Android.OS;
using AndroidX.AppCompat.App;
using Microsoft.Extensions.DependencyInjection;

namespace Microsoft.Maui.TestUtils.DeviceTests.Runners.HeadlessRunner
{
	public abstract class MauiTestActivity : AppCompatActivity
	{
		// One test pass per process. OnCreate runs on the main thread, so this needs no lock.
		static Task<Bundle>? testPass;

		public TaskCompletionSource<Bundle> TaskCompletionSource { get; } = new TaskCompletionSource<Bundle>(TaskCreationOptions.RunContinuationsAsynchronously);

		protected override void OnCreate(Bundle? savedInstanceState)
		{
			base.OnCreate(savedInstanceState);

			if (testPass is not null)
			{
				MauiTestInstrumentation.Current.OnTestActivityRecreated(this);
			}
			else
			{
				// Do the work on the background thread to avoid a keyDispatchingTimedOut ANR
				testPass = Task.Run(async () => await MauiTestInstrumentation.Current.Services.GetRequiredService<HeadlessTestRunner>().RunTestsAsync());
			}

			_ = CompleteWhenThePassEndsAsync(testPass);
		}

		async Task CompleteWhenThePassEndsAsync(Task<Bundle> pass)
		{
			try
			{
				TaskCompletionSource.TrySetResult(await pass);
			}
			catch (Exception ex)
			{
				TaskCompletionSource.TrySetException(ex);
			}

			Finish();
		}
	}
}
