using CollectionViewPageLeakRepro.Pages;

namespace CollectionViewPageLeakRepro.Harness;

public sealed record Scenario(string Name, Func<TestPage> CreatePage, bool ScrollBeforePop = false);

public static class Scenarios
{
	/// <summary>All scenarios. REPRO_SCENARIOS refers to them by index.</summary>
	public static readonly IReadOnlyList<Scenario> All =
	[
		/*  0 */ new("Control page, no CollectionView", () => new ControlPage()),
		/*  1 */ new("XAML page, Header", () => new XamlHeaderPage()),
		/*  2 */ new("XAML page, Header, scrolled before pop", () => new XamlHeaderPage(), ScrollBeforePop: true),
		/*  3 */ new("XAML page, no Header", () => new XamlPage()),
		/*  4 */ new("C# page, Header = View", () => new CodePage((p, cv) => cv.Header = p.CreateHeaderOrFooter("Header"))),
		/*  5 */ new("C# page, Header = string", () => new CodePage((_, cv) => cv.Header = "Header")),
		/*  6 */ new("C# page, HeaderTemplate (its closure captures the page)", () => new CodePage((p, cv) =>
		         {
			         cv.Header = "Header";
			         cv.HeaderTemplate = new DataTemplate(() => p.CreateHeaderOrFooter("Header"));
		         })),
		/*  7 */ new("C# page, Header = View, tap handled by the page", () => new CodePage((p, cv) => cv.Header = p.CreateHeaderOrFooter("Header", tappedByPage: true))),
		/*  8 */ new("C# page, Footer = View, tap handled by the page", () => new CodePage((p, cv) => cv.Footer = p.CreateHeaderOrFooter("Footer", tappedByPage: true))),
		/*  9 */ new("C# page, item taps handled by the page", () => new CodePage((p, cv) => cv.ItemTemplate = p.CreateItemTemplate(tappedByPage: true))),
		/* 10 */ new("C# page, CanReorderItems", () => new CodePage((_, cv) => cv.CanReorderItems = true)),
		/* 11 */ new("XAML page, CanReorderItems", () => new XamlPage { CanReorderItems = true }),
	];

	public static IReadOnlyList<Scenario> Selected =>
		ReproOptions.ScenarioIndices is { } indices ? indices.Select(i => All[i]).ToList() : All;
}
