namespace CollectionViewPageLeakRepro.Pages;

/// <summary>
/// A CollectionView page built in C#: no XAML name scope, and by default nothing in the CollectionView references the
/// page. The scenarios add such references explicitly (tap handlers declared on the page).
/// </summary>
public class CodePage : TestPage
{
	readonly CollectionView _list;

	public CodePage(Action<CodePage, CollectionView>? configure = null)
	{
		Title = "C# page";
		_list = new CollectionView { ItemsSource = CreateItems(), ItemTemplate = CreateItemTemplate(tappedByPage: false) };
		configure?.Invoke(this, _list);
		Content = _list;
	}

	public override CollectionView CollectionView => _list;

	/// <summary>A StackLayout for a Header or Footer; with <paramref name="tappedByPage"/>, its tap is handled by the page.</summary>
	public View CreateHeaderOrFooter(string text, bool tappedByPage = false)
	{
		var view = new StackLayout { Padding = 16, BackgroundColor = Colors.LightGray, Children = { new Label { Text = text } } };
		if (tappedByPage) AddTapHandledByPage(view);
		return view;
	}

	/// <summary>The item template; with <paramref name="tappedByPage"/>, item taps are handled by the page.</summary>
	public DataTemplate CreateItemTemplate(bool tappedByPage) => tappedByPage
		? new DataTemplate(() =>
		{
			var label = CreateItemLabel();
			AddTapHandledByPage(label);
			return label;
		})
		: new DataTemplate(CreateItemLabel); // no reference to the page

	static Label CreateItemLabel()
	{
		var label = new Label { Padding = new Thickness(16, 12) };
		label.SetBinding(Label.TextProperty, static (string s) => s);
		return label;
	}

	void AddTapHandledByPage(View view)
	{
		var tap = new TapGestureRecognizer();
		tap.Tapped += OnTapped;
		view.GestureRecognizers.Add(tap);
	}

	void OnTapped(object? sender, TappedEventArgs e) => Title = "Tapped";
}
