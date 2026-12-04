using Microsoft.Maui;
using Microsoft.Maui.Controls;

namespace TestActivityRecreationRepro;

public class App : Application
{
	protected override Window CreateWindow(IActivationState? activationState) => new(new ContentPage());
}
