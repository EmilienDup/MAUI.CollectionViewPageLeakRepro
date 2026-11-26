namespace CollectionViewPageLeakRepro;

public enum ReproMode
{
	/// <summary>Stock MAUI.</summary>
	Stock,

	/// <summary>iOS: LeakFreeCollectionViewHandler.</summary>
	HandlerFix,

	/// <summary><c>IHotReloadableView.ReloadHandler</c> is cleared when a page is popped.</summary>
	ReloadFix,
}

/// <summary>
/// Options, read from REPRO_* environment variables: set through SIMCTL_CHILD_REPRO_* by run-ios.sh, and from the
/// debug.cvleak.* system properties set by run-android.sh (see MainApplication).
/// </summary>
public static class ReproOptions
{
	/// <summary>REPRO_MODE: stock (default), handlerfix or reloadfix.</summary>
	public static ReproMode Mode => Environment.GetEnvironmentVariable("REPRO_MODE")?.ToLowerInvariant() switch
	{
		"handlerfix" => ReproMode.HandlerFix,
		"reloadfix" => ReproMode.ReloadFix,
		_ => ReproMode.Stock,
	};

	/// <summary>REPRO_AUTORUN=1: run the scenarios at startup, then re-check at <see cref="IdleChecks"/>.</summary>
	public static bool AutoRun => Environment.GetEnvironmentVariable("REPRO_AUTORUN") == "1";

	/// <summary>REPRO_SCENARIOS: comma-separated scenario indices for the auto-run (default: all).</summary>
	public static IReadOnlyList<int>? ScenarioIndices => ParseList("REPRO_SCENARIOS");

	/// <summary>REPRO_IDLE: comma-separated delays (s) of the re-checks after the auto-run.</summary>
	public static IReadOnlyList<int> IdleChecks => ParseList("REPRO_IDLE") ?? [15, 30, 60, 120];

	public static string ModeDescription => Mode switch
	{
#if IOS
		ReproMode.HandlerFix => "LeakFreeCollectionViewHandler",
#else
		ReproMode.HandlerFix => "handlerfix (iOS only: stock MAUI here)",
#endif
		ReproMode.ReloadFix => "stock handler, ReloadHandler cleared on pop",
		_ => "stock MAUI",
	};

	static IReadOnlyList<int>? ParseList(string name) =>
		Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value.Split(',').Select(int.Parse).ToList() : null;
}
