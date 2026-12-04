using System;
using System.Threading.Tasks;

namespace Microsoft.Maui.TestUtils.DeviceTests.Runners.HeadlessRunner
{
	// Stand-in for dotnet/maui main's HeadlessTestRunner, which runs xUnit through Microsoft.Testing.Platform. The bug is in
	// MauiTestActivity, MauiTestInstrumentation and TestWindow, so this runner only counts calls and runs the probe.
	public sealed class HeadlessTestRunner
	{
		public async Task<NativeTestResult> RunAsync(string resultsDirectory, string[] arguments)
		{
			var passNumber = ReproProbe.StartPass();

			// The real runner throws this on its second call, so a recreated activity ends up with a faulted Completion and finishes.
			if (passNumber > 1)
				throw new InvalidOperationException("The native test application has already started a test run.");

			await ReproProbe.RunAsync();
			return new NativeTestResult(0, resultsDirectory, 0, 0, 0);
		}
	}

	// Same shape as the public record in dotnet/maui main's HeadlessTestRunner.cs.
	public sealed record NativeTestResult(int ExitCode, string ResultsPath, int Passed, int Failed, int Skipped);
}
