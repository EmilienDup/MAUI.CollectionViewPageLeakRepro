using Microsoft.Maui.Controls.Handlers.Items2;
using ObjCRuntime;
using UIKit;

namespace CollectionViewPageLeakRepro;

/// <summary>
/// <see cref="CollectionViewHandler2"/> that detaches the native collection view from MAUI's managed objects when the
/// handler is disconnected.
/// </summary>
/// <remarks>
/// <see cref="ItemsViewHandler2{TItemsView}.DisconnectHandler"/> leaves the native <c>MauiCollectionView</c> attached to
/// objects whose managed peers reference MAUI state. While the native view is alive (for example kept by the page's
/// view controller, which the page itself keeps through <c>IHotReloadableView.ReloadHandler</c>), those peers are
/// pinned by strong GC handles and their references can never be collected:
/// <list type="bullet">
/// <item>the compositional layout references the <c>Header</c> / <c>Footer</c> views (<c>LayoutHeaderFooterInfo</c>);</item>
/// <item>the delegate (<c>ItemsViewDelegator2</c>) references that layout;</item>
/// <item>with <c>CanReorderItems</c>, a long-press recognizer whose action references the items view controller,
/// which owns the native collection view: a cycle that keeps the whole native view tree alive.</item>
/// </list>
/// The native view itself may survive the disconnection: only the edges back to managed objects are removed.
/// </remarks>
public class LeakFreeCollectionViewHandler : CollectionViewHandler2
{
	protected override void DisconnectHandler(UIView platformView)
	{
		var collectionView = Controller?.CollectionView;
		base.DisconnectHandler(platformView);
		if (collectionView is null) return;

		// First the delegate, so that it is not asked about the replacement layout.
		collectionView.Delegate = null!;
		collectionView.SetCollectionViewLayout(new UICollectionViewFlowLayout(), animated: false);

		// MAUI's reorder recognizer (ReorderableItemsViewController2) is a plain UILongPressGestureRecognizer created
		// from managed code. UIKit's own recognizers are private subclasses: leave them alone.
		foreach (var recognizer in collectionView.GestureRecognizers ?? [])
		{
			if (recognizer is UILongPressGestureRecognizer && recognizer.Class.Name == nameof(UILongPressGestureRecognizer))
				collectionView.RemoveGestureRecognizer(recognizer);
		}
	}
}
