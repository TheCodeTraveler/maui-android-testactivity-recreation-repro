using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.TestUtils.DeviceTests.Runners;
using Microsoft.Maui.TestUtils.DeviceTests.Runners.HeadlessRunner;

namespace TestActivityRecreationRepro;

public static class MauiProgram
{
	// Mirrors what AppHostBuilderExtensions.UseHeadlessRunner registers in dotnet/maui.
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder.Services.AddSingleton(new TestOptions());
		builder.Services.AddSingleton(new HeadlessRunnerOptions());
		builder.Services.AddTransient(services => new HeadlessTestRunner(
			services.GetRequiredService<HeadlessRunnerOptions>(),
			services.GetRequiredService<TestOptions>()));
		return builder.Build();
	}
}
