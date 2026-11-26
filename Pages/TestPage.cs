namespace CollectionViewPageLeakRepro.Pages;

/// <summary>Base class of the pages pushed and popped by the scenarios.</summary>
public abstract class TestPage : ContentPage
{
	readonly TaskCompletionSource _loaded = new();

	protected TestPage() => Loaded += (_, _) => _loaded.TrySetResult();

	/// <summary>Completes once the page is loaded (handlers connected, in the window).</summary>
	public Task WhenLoaded => _loaded.Task;

	public virtual CollectionView? CollectionView => null;

	/// <summary>The Header or Footer view of <see cref="CollectionView"/>, if any.</summary>
	public View? HeaderOrFooter => CollectionView?.Header as View ?? CollectionView?.Footer as View;

	public static List<string> CreateItems() => Enumerable.Range(1, 20).Select(i => $"Item {i}").ToList();
}
