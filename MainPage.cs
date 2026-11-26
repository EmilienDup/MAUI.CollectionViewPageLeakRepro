using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CollectionViewPageLeakRepro.Harness;

namespace CollectionViewPageLeakRepro;

/// <summary>
/// For each scenario: pushes and pops a page <see cref="Cycles"/> times, forces full GCs, then counts the tracked
/// objects that are still alive. Results are shown as cards and logged as [REPRO] lines on the console.
/// </summary>
public class MainPage : ContentPage
{
	const int Cycles = 5;

	readonly ScrollView _scroll;
	readonly VerticalStackLayout _runs = new() { Spacing = 12 };
	readonly List<Button> _buttons = [];
	readonly List<ScenarioCard> _cards = [];
	bool _autoRunStarted;
	int _runCount;

	static string EnvironmentDescription =>
#if DEBUG
		"Debug build · " +
#else
		"Release build · " +
#endif
		$"{RuntimeInformation.FrameworkDescription} · {DeviceInfo.Current.Platform} {DeviceInfo.Current.VersionString}";

	public MainPage()
	{
		Title = $"Leak repro · {ReproOptions.Mode}";
		var stack = new VerticalStackLayout { Padding = 16, Spacing = 12 };

		stack.Add(Ui.Card(new VerticalStackLayout
		{
			Spacing = 4,
			Children =
			{
				Ui.SectionTitle("Configuration"),
				Ui.Caption($"Mode: {ReproOptions.ModeDescription}\n{EnvironmentDescription}"),
				Ui.Caption($"Each scenario: {Cycles} × push / pop, then forced full GCs. " +
				           "✅ all collected · ❌ pages leak · ⚠️ pages collected, native objects still alive"),
			},
		}));

		var runAll = NewButton("Run all scenarios", () => Run(Scenarios.All));
		var recheck = NewButton("GC + re-check", () => RecheckAll("manual"));
		var actions = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star)], ColumnSpacing = 8 };
		actions.Add(runAll, 0, 0);
		actions.Add(recheck, 1, 0);
		stack.Add(actions);

		stack.Add(_runs);

		var scenarioButtons = new VerticalStackLayout { Spacing = 6, Children = { Ui.SectionTitle("Run one scenario") } };
		foreach (var scenario in Scenarios.All)
		{
			var button = NewButton(scenario.Name, () => Run([scenario]));
			button.FontSize = 13;
			button.LineBreakMode = LineBreakMode.WordWrap;
			scenarioButtons.Add(button);
		}
		stack.Add(Ui.Card(scenarioButtons));

		Content = _scroll = new ScrollView { Content = stack };
	}

	protected override async void OnAppearing()
	{
		base.OnAppearing();
		if (_autoRunStarted || !ReproOptions.AutoRun) return;
		_autoRunStarted = true;

		await Task.Delay(1000);
		await Run(Scenarios.Selected);

		// Stay idle: does anything release the leaked objects later?
		var start = DateTime.UtcNow;
		foreach (var seconds in ReproOptions.IdleChecks)
		{
			var delay = start.AddSeconds(seconds) - DateTime.UtcNow;
			if (delay > TimeSpan.Zero) await Task.Delay(delay);
			await RecheckAll($"idle +{seconds}s");
		}
		Log("DONE");
	}

	Button NewButton(string text, Func<Task> action)
	{
		var button = new Button { Text = text };
		button.Clicked += async (_, _) => await Exclusive(action);
		_buttons.Add(button);
		return button;
	}

	async Task Exclusive(Func<Task> action)
	{
		foreach (var button in _buttons) button.IsEnabled = false;
		try
		{
			await action();
		}
		catch (Exception ex)
		{
			Log("ERROR " + ex);
			_runs.Insert(0, Ui.Card(Ui.Caption("ERROR " + ex)));
		}
		finally
		{
			foreach (var button in _buttons) button.IsEnabled = true;
		}
	}

	async Task Run(IReadOnlyList<Scenario> scenarios)
	{
		_runCount++;
		Log($"run #{_runCount}: mode {ReproOptions.ModeDescription}, {EnvironmentDescription.Replace(" · ", ", ")}");
		var run = new VerticalStackLayout
		{
			Spacing = 8,
			Children = { Ui.SectionTitle($"Run #{_runCount} · {scenarios.Count} scenario{(scenarios.Count > 1 ? "s" : "")} · {DateTime.Now:HH:mm:ss}") },
		};
		_runs.Insert(0, run); // newest run first

		foreach (var scenario in scenarios)
		{
			var card = new ScenarioCard(scenario);
			_cards.Add(card);
			run.Add(card);
			await _scroll.ScrollToAsync(card, ScrollToPosition.MakeVisible, animated: false);
			await Run(card);
		}
	}

	async Task Run(ScenarioCard card)
	{
		for (var i = 0; i < Cycles; i++)
		{
			card.SetRunning($"push / pop {i + 1} of {Cycles}…");
			await PushAndTrack(card.Scenario, card.Tracker);
			await Task.Delay(700);
			await Navigation.PopAsync(animated: true);
			await Task.Delay(700);
		}

		card.SetRunning("forcing GCs…");
		await FullGc();
		Check(card, "after GC");

		await Task.Delay(5000);
		await FullGc();
		Check(card, "+5s");
	}

	// Kept out of the state machine of Run, so that no local of Run keeps a page alive.
	[MethodImpl(MethodImplOptions.NoInlining)]
	async Task PushAndTrack(Scenario scenario, LeakTracker tracker)
	{
		var page = scenario.CreatePage();
		await Navigation.PushAsync(page, animated: true);
		await page.WhenLoaded;
		await Task.Delay(300); // let the CollectionView realize its cells
		if (scenario.ScrollBeforePop && page.CollectionView is { } cv)
		{
			cv.ScrollTo(19, position: ScrollToPosition.End, animate: true);
			await Task.Delay(600);
		}
		tracker.Track(page);
	}

	async Task RecheckAll(string label)
	{
		if (_cards.Count == 0) return;
		await FullGc();
		foreach (var card in _cards) Check(card, label);
	}

	static void Check(ScenarioCard card, string label)
	{
		var snapshot = card.Tracker.Snapshot();
		card.AddCheck(label, snapshot);
		Log($"{snapshot.Icon} {snapshot.Label,-11} [{card.Scenario.Name}] {label}: " +
		    string.Join("; ", snapshot.Counts.Select(c => $"{c.Kind} {c.Alive}/{c.Total} alive")) +
		    string.Concat(snapshot.Details.Select(d => " | " + d)));
	}

	static async Task FullGc()
	{
		for (var i = 0; i < 4; i++)
		{
			GC.Collect();
			GC.WaitForPendingFinalizers();
			GC.Collect();
			await Task.Delay(100); // let the main thread run: native objects are released there
		}
	}

	static void Log(string message) => Console.WriteLine("[REPRO] " + message);
}
