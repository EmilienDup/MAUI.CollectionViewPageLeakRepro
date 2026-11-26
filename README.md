# iOS: popped pages with a CollectionView leak (Header / Footer, CanReorderItems)

.NET MAUI 11.0.10, .NET SDK 11.0.100 (CoreCLR), Microsoft.iOS 27.2, Xcode 27.2, iOS 27.2 simulator (iPhone 17).
Default iOS handler (`Items2.CollectionViewHandler2`), stock `NavigationPage`.

Two leaks, both iOS only. The same app on Android (Pixel 9a, Android 17) collects every page.

1. **Header / Footer: the whole page leaks.** A popped page is never collected if its CollectionView has a Header
   or Footer, and the header, the footer or a header/footer template references the page. Examples of such a
   reference: a tap handler or command on the page, a template closure capturing the page, or a Debug XAML page
   (where any `x:Name`d header does). The page leaks with everything it references (view models, items).
2. **`CanReorderItems`: the native view tree leaks.** The page is collected, but every visit leaks its native
   collection view, layout, delegate, items view controller and cells.

## Minimal repro

```csharp
public class LeakingPage : ContentPage
{
    public LeakingPage()
    {
        var header = new StackLayout { Children = { new Label { Text = "Header" } } };
        var tap = new TapGestureRecognizer();
        tap.Tapped += OnHeaderTapped;          // header -> page
        header.GestureRecognizers.Add(tap);

        Content = new CollectionView { Header = header, ItemsSource = new[] { "a", "b", "c" } };
    }

    void OnHeaderTapped(object? sender, TappedEventArgs e) { }
}

// await Navigation.PushAsync(new LeakingPage()); await Navigation.PopAsync();
// -> the page is never collected, whatever the number of GCs.
```

This snippet mirrors scenario 7 below (`Pages/CodePage.cs`). This app automates it: each scenario pushes and pops a page 5 times, forces full GCs, and tracks the page, its
CollectionView, its header and the native objects through weak references (see [Running](#running)).

## Leak 1: Header / Footer

The cycle crosses the managed/native boundary, so neither the .NET GC nor ARC can collect it:

```
popped page (managed)
  └─ IHotReloadableView.ReloadHandler ──► PageViewController (managed peer, owns a native reference)
       native PageViewController ─► views ─► … ─► MauiCollectionView (native)
            native MauiCollectionView ─retains─► CustomUICollectionViewCompositionalLayout
                 (native retain count > 1 ⇒ its managed peer is pinned by a strong GC handle)
                 layout._headerFooterInfo (LayoutHeaderFooterInfo) ─► HeaderView / FooterView / HeaderTemplate / FooterTemplate
                      ─► … ─► the page (tap handler, template closure, XAML name scope + ItemTemplate closure)
```

The cycle needs two MAUI-side edges:

1. **`ContainerViewController.SetView` sets `IHotReloadableView.ReloadHandler = this` on the page and never clears
   it.** `ContainerViewController` is the base class of `PageViewController`. The assignment is unconditional (Release
   builds too, no Hot Reload session needed), and nothing in MAUI resets it. The controller keeps a `WeakReference` to
   its view, but this reverse edge is strong. A popped page therefore keeps its native view controller and the whole
   native view tree.
2. **`ItemsViewHandler2.DisconnectHandler` leaves the native collection view attached to MAUI objects.** It does not
   dispose the `ItemsViewController2`, and it does not detach the layout or the delegate.
   - The layout keeps the Header / Footer views and templates.
   - The delegate (`ItemsViewDelegator2`) keeps the layout. The collection view's managed peer holds the delegate
     through its `Delegate` property.

Only Header / Footer views and templates leak this way. Item views don't: the cells release them when their handlers
are disconnected, so an item template with tap handlers on the page does not leak.

How it was found:
- **gcdump:** the shortest path from the GC roots to a leaked page is `[strong Handles] →
  CustomUICollectionViewCompositionalLayout → LayoutHeaderFooterInfo → StackLayout → NameScope → … → page`.
- **Native heap:** `heap` counts one extra native `PageViewController` per leaked page.
- **Reflection:** on a leaked page, the only field holding a native object is
  `ContentPage.IHotReloadableView.ReloadHandler = PageViewController`.

## Leak 2: `CanReorderItems`

`ReorderableItemsViewController2` adds a `UILongPressGestureRecognizer` to the collection view. Its action is a
delegate on the controller:

```
native MauiCollectionView ─retains─► UILongPressGestureRecognizer (managed peer pinned)
   ─► Action<…> HandleLongPress ─► ReorderableItemsViewController2 (managed) ─► native controller ─► view ─► MauiCollectionView
```

`DisconnectHandler` does not remove the recognizer, so the native collection view, its layout, delegate, controller
and cells are never released. The page itself is collected.

## Results

5 push / pop cycles per scenario, then 4 × (`GC.Collect` + `WaitForPendingFinalizers`), re-checked 10 s later.
❌ pages leak, ⚠️ pages collected but native objects alive, ✅ everything collected.
(In earlier, longer runs, leaked pages were still alive after more than 2 minutes and about 20 forced full GCs.)

| #  | Scenario                                          | iOS Debug stock | iOS Release stock | iOS + `LeakFreeCollectionViewHandler` (Debug & Release) | iOS + ReloadHandler cleared | Android stock |
|----|---------------------------------------------------|:---:|:---:|:---:|:---:|:---:|
| 0  | Control page, no CollectionView                   | ✅ | ✅ | ✅ | ✅ | ✅ |
| 1  | XAML page, Header                                 | ❌ | ✅¹ | ✅ | ✅ | ✅ |
| 2  | XAML page, Header, scrolled before pop            | ❌ |    | ✅ | ✅ | ✅ |
| 3  | XAML page, no Header                              | ✅ |    | ✅ | ✅ | ✅ |
| 4  | C# page, Header = View                            | ✅ |    | ✅ | ✅ | ✅ |
| 5  | C# page, Header = string                          | ✅ |    | ✅ | ✅ | ✅ |
| 6  | C# page, HeaderTemplate (its closure captures the page) | ❌ | ❌ | ✅ | ✅ | ✅ |
| 7  | C# page, Header = View, tap handled by the page   | ❌ | ❌ | ✅ | ✅ | ✅ |
| 8  | C# page, Footer = View, tap handled by the page   | ❌ | ❌ | ✅ | ✅ | ✅ |
| 9  | C# page, item taps handled by the page            | ✅ |    | ✅ | ✅ | ✅ |
| 10 | C# page, CanReorderItems                          | ⚠️ | ⚠️ | ✅ | ⚠️ | ✅ |
| 11 | XAML page, CanReorderItems                        | ⚠️ | ⚠️ | ✅ | ⚠️ | ✅ |

Empty cell: not run. The Release run covered scenarios 0, 1, 6, 7, 8, 10 and 11.

¹ In Release, the XAML compilation does not create the `ItemTemplate` closure that captures the page, so a plain XAML
header no longer reaches the page. Any other header → page reference still leaks (scenarios 6–8).

The ReloadHandler column is Debug only. The Android column is a Debug build on a physical Pixel 9a (Android 17,
CoreCLR).

## Workarounds

### `LeakFreeCollectionViewHandler` (iOS)

[`Platforms/iOS/LeakFreeCollectionViewHandler.cs`](Platforms/iOS/LeakFreeCollectionViewHandler.cs) is a
`CollectionViewHandler2` subclass. After `base.DisconnectHandler` it:

1. sets `Delegate` to null, so the delegator stops pinning the MAUI layout;
2. replaces the layout with a plain `UICollectionViewFlowLayout`, which drops the Header / Footer views and templates;
3. removes MAUI's reorder `UILongPressGestureRecognizer`, which breaks the controller cycle.

```csharp
builder.ConfigureMauiHandlers(h => h.AddHandler<CollectionView, LeakFreeCollectionViewHandler>());
```

It fixes every scenario above, in Debug and Release.

Each step was checked separately:
- Without step 1 or without step 2, the Header leak remains.
- Without step 3, the `CanReorderItems` leak remains. An earlier version without it (which also set `DataSource` to
  null) fixed the Header / Footer leak but not `CanReorderItems`.
- Setting `DataSource` to null is not needed.

It does not dispose the controller or the native views (which `ItemsViewController2.Dispose` would do). Disposing the
managed peers of native objects that UIKit may still call (layout overrides, `MauiCollectionView.LayoutSubviews` /
`MovedToWindow`) risks a crash on a native callback.

### Clearing `ReloadHandler` on pop

Set `((IHotReloadableView)page).ReloadHandler = null` when a page is popped (see `App.cs`). This breaks leak 1 at
its root. It also covers other "native view kept alive" leaks that reach the page through its view controller, not
only CollectionView ones. It does not fix leak 2, which does not involve the page.

### Suggested fixes in MAUI

- **`ContainerViewController`:** don't keep a strong page → view controller edge. Clear `ReloadHandler` when the view
  changes or the handler is disconnected, or only set it when Hot Reload is enabled.
- **`ItemsViewHandler2.DisconnectHandler` (iOS):** detach the native collection view from the delegate and the MAUI
  layout, and remove the reorder recognizer (or release the controller safely).

## Running

```sh
./run-ios.sh [stock|handlerfix|reloadfix] [simulator udid]   # default: first booted simulator
./run-android.sh [stock|reloadfix] [adb serial]               # default: first adb device
# options (env): SCENARIOS=7,10 (indices, Harness/Scenarios.cs)  IDLE=10,30  CONFIG=Debug|Release  LOG=path  SKIP_BUILD=1
# iOS only: DIAG=127.0.0.1:9100,nosuspend,listen (diagnostic port, for dotnet-gcdump through dotnet-dsrouter)
```

The scripts build and install the app, run the selected scenarios automatically, and print the `[REPRO]` lines. On
iOS the lines come from the console; on Android they come from logcat (tag `DOTNET`). The app stays alive afterwards,
so `heap`, `leaks` or `dotnet-gcdump` can be pointed at it. Run manually, the app shows one button per scenario and
a "GC + re-check" button. Results appear as cards: one per scenario, grouped by run.

Notes:
- **dotnet-gcdump port:** if another .NET app on a simulator already listens on the default port 9000,
  `dotnet-dsrouter ios-sim` connects to that app instead. Use another port, for example
  `DIAG=127.0.0.1:9100,nosuspend,listen` with `dotnet-dsrouter server-client -tcpc 127.0.0.1:9100`.
- **Android options:** `run-android.sh` passes the options as `debug.cvleak.*` system properties, which the app
  reads at startup. Intent extras were not reliable: right after an install, System UI relaunched the activity
  without them. A plain `adb install` of a Debug fast-deployment APK cannot start (CoreCLR doesn't find
  `System.Private.CoreLib.dll`), so the script embeds the assemblies in the APK.

## Project layout

| Path                                    | Content                                                               |
|-----------------------------------------|-----------------------------------------------------------------------|
| `Pages/`                                | The pages pushed and popped by the scenarios                          |
| `Harness/Scenarios.cs`                  | The scenario list                                                     |
| `Harness/LeakTracker.cs`                | Weak-reference tracking, verdict, leak details                        |
| `Harness/ScenarioCard.cs`               | Result card UI                                                        |
| `MainPage.cs`                           | Push / pop / GC loop, auto-run, logging                               |
| `ReproOptions.cs`                       | `REPRO_*` options (environment variables; system properties on Android) |
| `App.cs`                                | `ReloadHandler` fix (`reloadfix` mode)                                |
| `Platforms/iOS/LeakFreeCollectionViewHandler.cs` | The handler workaround (`handlerfix` mode)                   |

## Not tested

Physical iOS device, Mono runtime, Shell navigation, other MAUI or iOS versions, Android Release build.
