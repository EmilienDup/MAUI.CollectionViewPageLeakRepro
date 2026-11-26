using Microsoft.Maui.Controls.Shapes;

namespace CollectionViewPageLeakRepro.Harness;

/// <summary>Result of one scenario: status icon, alive counts, history of the checks and leak details.</summary>
public sealed class ScenarioCard : Border
{
	readonly Label _icon = new() { Text = "⏳", FontSize = 22, VerticalOptions = LayoutOptions.Start };
	readonly Label _status = new() { FontSize = 13, FontAttributes = FontAttributes.Bold };
	readonly Grid _counts = new() { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], RowSpacing = 2, IsVisible = false };
	readonly Label _checks = Ui.Caption("");
	readonly Label _details = Ui.Caption("");
	readonly List<string> _history = [];

	public ScenarioCard(Scenario scenario)
	{
		Scenario = scenario;
		Ui.StyleCard(this);
		_checks.IsVisible = _details.IsVisible = false;
		_details.FontFamily = "Menlo";
		_details.FontSize = 10;

		var title = new Label { Text = scenario.Name, FontSize = 15, FontAttributes = FontAttributes.Bold, LineBreakMode = LineBreakMode.WordWrap };
		var body = new VerticalStackLayout { Spacing = 6, Children = { title, _status, _counts, _checks, _details } };
		var layout = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)], ColumnSpacing = 10 };
		layout.Add(_icon, 0, 0);
		layout.Add(body, 1, 0);
		Content = layout;
	}

	public Scenario Scenario { get; }

	public LeakTracker Tracker { get; } = new();

	public void SetRunning(string text)
	{
		_icon.Text = "⏳";
		_status.Text = text;
		_status.TextColor = Ui.Secondary;
	}

	public void AddCheck(string label, Snapshot snapshot)
	{
		_icon.Text = snapshot.Icon;
		_status.Text = snapshot.Summary;
		_status.TextColor = snapshot.Verdict switch { Verdict.Leak => Ui.Bad, Verdict.NativeLeak => Ui.Warn, _ => Ui.Good };

		_counts.Children.Clear();
		_counts.RowDefinitions.Clear();
		for (var row = 0; row < snapshot.Counts.Count; row++)
		{
			var count = snapshot.Counts[row];
			_counts.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
			_counts.Add(Ui.Caption(count.Kind), 0, row);
			_counts.Add(new Label
			{
				Text = $"{count.Alive} / {count.Total} alive",
				FontSize = 12,
				FontFamily = "Menlo",
				TextColor = count.Alive > 0 ? Ui.Bad : Ui.Good,
			}, 1, row);
		}
		_counts.IsVisible = true;

		_history.Add($"{snapshot.Icon} {label}");
		_checks.Text = "Checks: " + string.Join("   ", _history);
		_checks.IsVisible = true;

		_details.Text = string.Join("\n", snapshot.Details);
		_details.IsVisible = snapshot.Details.Count > 0;
	}
}

public static class Ui
{
	public static readonly Color Good = Color.FromArgb("#1E8E3E");
	public static readonly Color Bad = Color.FromArgb("#D93025");
	public static readonly Color Warn = Color.FromArgb("#E37400");
	public static readonly Color Secondary = Colors.Gray;

	public static Label SectionTitle(string text) =>
		new() { Text = text, FontSize = 17, FontAttributes = FontAttributes.Bold, LineBreakMode = LineBreakMode.WordWrap };

	public static Label Caption(string text) =>
		new() { Text = text, FontSize = 12, TextColor = Secondary, LineBreakMode = LineBreakMode.WordWrap };

	public static Border Card(View content)
	{
		var border = new Border { Content = content };
		StyleCard(border);
		return border;
	}

	public static void StyleCard(Border border)
	{
		border.Padding = 12;
		border.StrokeThickness = 1;
		border.StrokeShape = new RoundRectangle { CornerRadius = 10 };
		border.SetAppThemeColor(Border.StrokeProperty, Color.FromArgb("#DADCE0"), Color.FromArgb("#3C4043"));
		border.SetAppThemeColor(VisualElement.BackgroundColorProperty, Colors.White, Color.FromArgb("#202124"));
	}
}
