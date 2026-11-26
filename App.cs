using Microsoft.Maui.HotReload;

namespace CollectionViewPageLeakRepro;

public class App : Application
{
	protected override Window CreateWindow(IActivationState? activationState)
	{
		var navigationPage = new NavigationPage(new MainPage());
		if (ReproOptions.Mode == ReproMode.ReloadFix)
		{
			// Breaks the page -> native view controller edge: ContainerViewController (iOS) / ContainerView (Android)
			// set IHotReloadableView.ReloadHandler = this and never clear it.
			navigationPage.Popped += (_, e) =>
			{
				if (e.Page is IHotReloadableView view) view.ReloadHandler = null!;
			};
		}
		return new Window(navigationPage);
	}
}
