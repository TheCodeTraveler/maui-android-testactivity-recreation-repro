using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Controls.Hosting;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.TestUtils.DeviceTests.Runners;
using Microsoft.Maui.TestUtils.DeviceTests.Runners.HeadlessRunner;

namespace TestActivityRecreationRepro;

public static class MauiProgram
{
	// Mirrors UseVisualRunner (which supplies the IApplication that MauiApplication.OnCreate requires) plus UseHeadlessRunner in dotnet/maui.
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder.UseMauiApp<App>();
		builder.Services.AddSingleton(new TestOptions());
		builder.Services.AddSingleton(new HeadlessRunnerOptions());
#if MAIN_RUNNER
		builder.Services.AddSingleton<HeadlessTestRunner>();
#else
		builder.Services.AddTransient(services => new HeadlessTestRunner(
			services.GetRequiredService<HeadlessRunnerOptions>(),
			services.GetRequiredService<TestOptions>()));
#endif
		return builder.Build();
	}
}
