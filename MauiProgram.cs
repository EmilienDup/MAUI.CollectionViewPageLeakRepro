namespace CollectionViewPageLeakRepro;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder.UseMauiApp<App>();
#if IOS
		if (ReproOptions.Mode == ReproMode.HandlerFix)
			builder.ConfigureMauiHandlers(h => h.AddHandler<CollectionView, LeakFreeCollectionViewHandler>());
#endif
		return builder.Build();
	}
}
