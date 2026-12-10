# Teacups UI

A (hopefully) growing collection of small, narrow-focused, **reusable UI building blocks and helpers for .NET apps**, initially focusing on Avalonia and WPF; other platforms (maybe even outside .NET might come).

👉 A sibling repository, focused on various non-UI functionality and helpers, can be found at [Teacups](https://github.com/okisioli/teacups).<br/>
🚀 Some useful hacks for **making WPF faster** live under the [Fastr.WPF](src/Okisioli.Teacups.UI.Fastr.WPF) package.

## Why build this?

- This is the kind of stuff that I (and many of us) wrote many times over and over again
- Even if today it's matter of seconds for an agent to write things like this, I don't want to keep repeating the same prompts
- Even though there's lots of OSS or paid "control packs" for both WPF and Avalonia, they're overkill for most of what I'm building
- I'd rather build my own foundation, with my own opinionated choices, and let it evolve over time

## Packages

| Package | Purpose |
| --- | --- |
| [Okisioli.Teacups.UI.Core](src/Okisioli.Teacups.UI.Core) | Framework-neutral UI service contracts. |
| [Okisioli.Teacups.UI.Core.WPF](src/Okisioli.Teacups.UI.Core.WPF) | WPF implementations of the Core dialog and UI dispatcher services. |
| [Okisioli.Teacups.UI.Core.Avalonia](src/Okisioli.Teacups.UI.Core.Avalonia) | Avalonia implementations of the Core dialog, popup, and UI dispatcher services. |
| [Okisioli.Teacups.UI.Controls.Avalonia](src/Okisioli.Teacups.UI.Controls.Avalonia) | Avalonia controls and styles.<ul><li>Expandable drawer sheet for dialogs and bottom sheets</li><li>Root view with toast and snackbar layers</li><li>Three-state floating action button</li><li>Circular progress bar</li></ul> |
| [Okisioli.Teacups.UI.Behaviors.Avalonia](src/Okisioli.Teacups.UI.Behaviors.Avalonia)<br>[Okisioli.Teacups.UI.Behaviors.WPF](src/Okisioli.Teacups.UI.Behaviors.WPF) | XAML interaction behaviors.<ul><li>Long press on any element</li><li>List item double-click commands</li><li>Text box submission and tag entry</li></ul> |
| [Okisioli.Teacups.UI.Fastr.WPF](src/Okisioli.Teacups.UI.Fastr.WPF) | Buffered item sources, incremental collection updates, and optional scroll resets for WPF item controls. |

## Usage

Use [`RootView`](src/Okisioli.Teacups.UI.Controls.Avalonia/README.md#root-view) as your Avalonia app shell. It supplies the dialog host beneath the snackbar and toast layers, and your app view can still use its own drawers.

```csharp
var root = new RootView { MainContent = appView };
var dialogs = new DialogService(
    root.DialogNavigationPage, root.DialogSheet, confirmOnBackNavigation: false);
var popups = new PopupService(root);
```

See the [Avalonia demo startup](demo/Okisioli.Teacups.UI.Demo.Avalonia/App.axaml.cs) for the complete setup.

To build your own shell, layer the app content (or its dialog sheet), an interactive snackbar presenter, and a toast presenter with hit testing disabled in a `Grid`, in that order. A custom shell supplies its own popup wiring because `PopupService` takes a `RootView`.

Both WPF and Avalonia provide `IDispatcherService` for queuing work on the UI thread and `IDialogService` for showing dialogs. Use `ShowDialogAsync` for a message or embedded view with standard buttons. Avalonia also provides `ShowFullScreenDialogAsync` for a page whose view owns its actions.

Avalonia uses drawer sheets for standard dialogs by default. Pass `DialogPresentation.Platform` as the fourth argument to its `DialogService` constructor to use an owned desktop window or a full-screen page in a single-view app.

## Demos

- [WPF Controls](demo/Okisioli.Teacups.UI.Demo.WPF)
- [WPF Fastr](demo/Okisioli.Teacups.UI.Fastr.Demo.WPF) · Run the project on Windows with the .NET 10 SDK.
- [Avalonia](demo/Okisioli.Teacups.UI.Demo.Avalonia) · [View in browser](https://okisioli.github.io/teacups-ui/)

To run the Avalonia browser demo locally, install the .NET 10 SDK and run
`./start.ps1` in PowerShell. The script restores the required WebAssembly workload,
builds the demo, and prints the local URL. The [desktop host](demo/Okisioli.Teacups.UI.Demo.Avalonia.Desktop)
can be run from the solution.
