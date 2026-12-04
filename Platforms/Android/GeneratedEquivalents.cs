using System;
using Android.App;
using Android.Content.PM;
using Android.Runtime;
using Microsoft.Maui;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.TestUtils.DeviceTests.Runners.HeadlessRunner;

namespace com.example.testactivityrecreationrepro;

// dotnet/maui's RunnerGenerator emits four Android types (MainApplication, MainActivity, TestInstrumentation, TestActivity). These are the three the headless run uses; MainActivity (the visual runner) is left out.
// (src/TestUtils/src/DeviceTests.Runners.SourceGen/RunnerGenerator.cs, GenerateAndroidSource).
[Application]
public partial class TestApplication : MauiApplication
{
	public TestApplication(IntPtr handle, JniHandleOwnership ownership)
		: base(handle, ownership)
	{
	}

	public override void OnCreate()
	{
		base.OnCreate();
		ReproProbe.TrackTestActivities(this);
	}

	protected override MauiApp CreateMauiApp() => TestActivityRecreationRepro.MauiProgram.CreateMauiApp();
}

[Instrumentation(Name = "com.example.testactivityrecreationrepro.TestInstrumentation")]
public partial class TestInstrumentation : MauiTestInstrumentation
{
	protected TestInstrumentation(IntPtr handle, JniHandleOwnership transfer)
		: base(handle, transfer)
	{
	}
}

[Activity(
	Name = "com.example.testactivityrecreationrepro.TestActivity",
	Theme = "@style/Maui.MainTheme.NoActionBar",
	ConfigurationChanges =
		ConfigChanges.ScreenSize |
		ConfigChanges.Orientation |
		ConfigChanges.UiMode |
		ConfigChanges.ScreenLayout |
		ConfigChanges.SmallestScreenSize)]
public partial class TestActivity : MauiTestActivity
{
}
