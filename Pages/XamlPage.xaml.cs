namespace CollectionViewPageLeakRepro.Pages;

/// <summary>The same XAML page without a Header.</summary>
public partial class XamlPage : TestPage
{
	public XamlPage()
	{
		InitializeComponent();
		List.ItemsSource = CreateItems();
	}

	public override CollectionView CollectionView => List;

	public bool CanReorderItems { init => List.CanReorderItems = value; }
}
