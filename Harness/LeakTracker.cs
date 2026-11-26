using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using CollectionViewPageLeakRepro.Pages;

namespace CollectionViewPageLeakRepro.Harness;

public enum Verdict { Collected, Leak, NativeLeak }

public sealed record AliveCount(string Kind, int Alive, int Total);

public sealed record Snapshot(IReadOnlyList<AliveCount> Counts, IReadOnlyList<string> Details)
{
	public int PagesAlive => Counts.FirstOrDefault(c => c.Kind == LeakTracker.PageKind)?.Alive ?? 0;

	public int PagesTotal => Counts.FirstOrDefault(c => c.Kind == LeakTracker.PageKind)?.Total ?? 0;

	/// <summary>Leak: pages alive. Native leak: pages collected, but some native objects still alive.</summary>
	public Verdict Verdict => PagesAlive > 0 ? Verdict.Leak
		: Counts.Any(c => c.Alive > 0) ? Verdict.NativeLeak
		: Verdict.Collected;

	public string Icon => Verdict switch { Verdict.Leak => "❌", Verdict.NativeLeak => "⚠️", _ => "✅" };

	public string Label => Verdict switch { Verdict.Leak => "LEAK", Verdict.NativeLeak => "NATIVE LEAK", _ => "OK" };

	public string Summary => Verdict switch
	{
		Verdict.Leak => $"Leak: {PagesAlive} of {PagesTotal} pages still alive",
		Verdict.NativeLeak => "Pages collected, but native objects still alive",
		_ => $"OK: all {PagesTotal} pages collected",
	};
}

/// <summary>
/// Tracks the pages of a scenario and their CollectionView objects with weak references only, so that the harness
/// itself never keeps anything alive.
/// </summary>
public sealed class LeakTracker
{
	public const string PageKind = "Page";

	readonly List<(string Kind, WeakReference Ref)> _refs = [];
	readonly List<string> _kinds = [];

	[MethodImpl(MethodImplOptions.NoInlining)]
	public void Track(TestPage page)
	{
		Add(PageKind, page);
		if (page.CollectionView is not { } cv) return;
		Add("CollectionView", cv);
		if (page.HeaderOrFooter is { } headerOrFooter) Add("Header / Footer", headerOrFooter);
#if IOS
		if (FindCollectionView(cv.Handler?.PlatformView as UIKit.UIView) is { } collectionView)
		{
			Add("native MauiCollectionView", collectionView);
			Add("native layout", collectionView.CollectionViewLayout);
			if (collectionView.Delegate is Foundation.NSObject @delegate) Add("native delegate", @delegate);
			UIKit.UIResponder? responder = collectionView;
			while (responder is not null and not UIKit.UIViewController) responder = responder.NextResponder;
			if (responder is not null) Add("native items view controller", responder);
		}
#elif ANDROID
		if (cv.Handler?.PlatformView is Android.Views.View recyclerView) Add("native RecyclerView", recyclerView);
#endif
	}

	public Snapshot Snapshot()
	{
		var counts = _kinds.Select(kind =>
		{
			var refs = _refs.Where(r => r.Kind == kind).ToList();
			return new AliveCount(kind, refs.Count(r => r.Ref.IsAlive), refs.Count);
		}).ToList();
		return new Snapshot(counts, LeakDetails());
	}

	void Add(string kind, object o)
	{
		if (!_kinds.Contains(kind)) _kinds.Add(kind);
		_refs.Add((kind, new WeakReference(o)));
	}

	IEnumerable<T> Alive<T>(string kind) => _refs.Where(r => r.Kind == kind).Select(r => r.Ref.Target).OfType<T>();

	/// <summary>
	/// For a leak: a surviving native collection view (handle and retain count, for heap / leaks --traceTree), and the
	/// fields of a surviving page that hold native objects.
	/// </summary>
	List<string> LeakDetails()
	{
		var details = new List<string>();
#if IOS
		var views = Alive<UIKit.UIView>("native MauiCollectionView").ToList();
		if (views.Count > 0)
			details.Add($"surviving MauiCollectionView: {views.Count}, e.g. 0x{views[0].Handle.Handle:x} " +
			            $"(retainCount {views[0].RetainCount}, in a window: {(views[0].Window is null ? "no" : "yes")})");
#elif ANDROID
		var views = Alive<Android.Views.View>("native RecyclerView").ToList();
		if (views.Count > 0)
			details.Add($"surviving RecyclerView: {views.Count} (attached to a window: {(views[0].IsAttachedToWindow ? "yes" : "no")})");
#endif
		if (Alive<Page>(PageKind).FirstOrDefault() is { } page)
			details.AddRange(NativeFields(page).Select(f => "page field → " + f));
		return details;
	}

	/// <summary>Fields of the page (whole type hierarchy) whose value is a native object.</summary>
	static IEnumerable<string> NativeFields(object o)
	{
		for (var type = o.GetType(); type is not null; type = type.BaseType)
		{
			const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public |
			                                             System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly;
			foreach (var field in type.GetFields(flags))
			{
				var value = field.GetValue(o);
#if IOS
				if (value is Foundation.NSObject native)
					yield return $"{type.Name}.{FieldName(field.Name)} = {native.GetType().Name} (retainCount {native.RetainCount})";
#elif ANDROID
				if (value is Java.Lang.Object native)
					yield return $"{type.Name}.{FieldName(field.Name)} = {native.GetType().Name}";
#endif
			}
		}
	}

	// "<Microsoft.Maui.HotReload.IHotReloadableView.ReloadHandler>k__BackingField" -> "IHotReloadableView.ReloadHandler"
	static string FieldName(string name)
	{
		var match = Regex.Match(name, @"^<(.+)>k__BackingField$");
		if (!match.Success) return name;
		var parts = match.Groups[1].Value.Split('.');
		return parts.Length >= 2 ? $"{parts[^2]}.{parts[^1]}" : parts[^1];
	}

#if IOS
	static UIKit.UICollectionView? FindCollectionView(UIKit.UIView? view)
	{
		if (view is null) return null;
		if (view is UIKit.UICollectionView collectionView) return collectionView;
		foreach (var subview in view.Subviews)
			if (FindCollectionView(subview) is { } found) return found;
		return null;
	}
#endif
}
