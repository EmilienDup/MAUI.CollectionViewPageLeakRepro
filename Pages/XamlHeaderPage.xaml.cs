namespace CollectionViewPageLeakRepro.Pages;

/// <summary>
/// The typical page: a CollectionView with a Header declared in XAML. In Debug builds, the header reaches the page
/// through the page name scope and the XAML-generated ItemTemplate closure, which captures the page.
/// </summary>
public partial class XamlHeaderPage : TestPage
{
	public XamlHeaderPage()
	{
		InitializeComponent();
		List.ItemsSource = CreateItems();
	}

	public override CollectionView CollectionView => List;
}
