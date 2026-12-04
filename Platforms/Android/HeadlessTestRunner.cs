using System.Threading.Tasks;
using Android.OS;

namespace Microsoft.Maui.TestUtils.DeviceTests.Runners.HeadlessRunner
{
	// Stand-in for dotnet/maui 11.0.10's HeadlessTestRunner, which runs xUnit through XHarness. The bug is in MauiTestActivity,
	// MauiTestInstrumentation and TestWindow, so this runner only counts passes and runs the probe.
	class HeadlessTestRunner
	{
		readonly HeadlessRunnerOptions runnerOptions;
		readonly TestOptions testOptions;

		public HeadlessTestRunner(HeadlessRunnerOptions runnerOptions, TestOptions testOptions)
		{
			this.runnerOptions = runnerOptions;
			this.testOptions = testOptions;
		}

		public async Task<Bundle> RunTestsAsync()
		{
			var passNumber = ReproProbe.StartPass();

			var bundle = new Bundle();
			bundle.PutLong("return-code", 0);

			if (passNumber > 1)
			{
				bundle.PutString("test-execution-summary", "stray second pass, not run");
				return bundle;
			}

			bundle.PutString("repro-result", await ReproProbe.RunAsync());
			bundle.PutString("test-execution-summary", "probe finished");
			return bundle;
		}
	}
}
