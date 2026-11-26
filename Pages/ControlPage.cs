namespace CollectionViewPageLeakRepro.Pages;

/// <summary>Control: a page without CollectionView. It must always be collected, otherwise the harness is wrong.</summary>
public class ControlPage : TestPage
{
	public ControlPage()
	{
		Title = "Control page";
		var stack = new VerticalStackLayout();
		foreach (var item in CreateItems())
			stack.Add(new Label { Text = item, Padding = new Thickness(16, 12) });
		Content = new ScrollView { Content = stack };
	}
}
