# Teacups UI

A (hopefully) growing collection of small, narrow-focused, **reusable UI building blocks and helpers for .NET apps**, initially focusing on Avalonia and WPF; other platforms (maybe even outside .NET might come).

- Core services are supported on both WPF and Avalonia through a shared contract
- Behaviors exist on both platforms as well, with identical, well, behavior 😄
- Controls are all platform-specific and currently there's no aim for future parity
- Some useful hacks for **making WPF faster** live under the [Fastr.WPF](src/Okisioli.Teacups.UI.Fastr.WPF) package.

👉 A sibling repository, focused on various non-UI functionality and helpers, can be found at [Teacups](https://github.com/okisioli/teacups).<br/>

## Packages

| Package | Purpose |
| --- | --- |
| [Okisioli.Teacups.UI.Core](src/Okisioli.Teacups.UI.Core) | Framework-neutral UI service contracts. |
| [Okisioli.Teacups.UI.Core.WPF](src/Okisioli.Teacups.UI.Core.WPF) | WPF implementations of the Core dialog and UI dispatcher services. |
| [Okisioli.Teacups.UI.Core.Avalonia](src/Okisioli.Teacups.UI.Core.Avalonia) | Avalonia implementations of the Core dialog, popup, and UI dispatcher services. |
| [Okisioli.Teacups.UI.Themes.Avalonia](src/Okisioli.Teacups.UI.Themes.Avalonia) | Optional shared styling for Avalonia Fluent applications. |
| [Okisioli.Teacups.UI.Controls.Avalonia](src/Okisioli.Teacups.UI.Controls.Avalonia) | Avalonia controls and styles.<ul><li>Expandable drawer sheet for dialogs and bottom sheets</li><li>Root view with toast and snackbar layers</li><li>Three-state floating action button</li><li>Circular progress bar</li><li>Configurable star rating bar</li></ul> |
| [Okisioli.Teacups.UI.Behaviors.Avalonia](src/Okisioli.Teacups.UI.Behaviors.Avalonia)<br>[Okisioli.Teacups.UI.Behaviors.WPF](src/Okisioli.Teacups.UI.Behaviors.WPF) | XAML interaction behaviors.<ul><li>Long press on any element</li><li>List item double-click commands</li><li>Text box submission and tag entry</li></ul> |
| [Okisioli.Teacups.UI.Fastr.WPF](src/Okisioli.Teacups.UI.Fastr.WPF) | Buffered item sources, incremental collection updates, and optional scroll resets for WPF item controls. |

See the [Wiki](https://github.com/okisioli/teacups-ui/wiki) for package documentation and usage examples.

Avalonia uses drawer sheets for standard dialogs by default. Pass `DialogPresentation.Platform` as the third argument to its `DialogService` constructor to use an owned desktop window or a full-screen page in a single-view app.

## Demos

- [WPF Controls](demo/Okisioli.Teacups.UI.Demo.WPF)
- [WPF Fastr](demo/Okisioli.Teacups.UI.Fastr.Demo.WPF) · Run the project on Windows with the .NET 10 SDK.
- [Avalonia](demo/Okisioli.Teacups.UI.Demo.Avalonia) · [View in browser](https://okisioli.github.io/teacups-ui/)

To run the Avalonia browser demo locally, install the .NET 10 SDK and run
`./start.ps1` in PowerShell. The script restores the required WebAssembly workload,
builds the demo, and prints the local URL. The [desktop host](demo/Okisioli.Teacups.UI.Demo.Avalonia.Desktop)
can be run from the solution.

## Why build this?

- This is the kind of stuff that I (and many of us) wrote many times over and over again
- Even if today it's matter of seconds for an agent to write things like this, I don't want to keep repeating the same prompts
- Even though there's lots of OSS or paid "control packs" for both WPF and Avalonia, they're overkill for most of what I'm building
- I'd rather build my own foundation, with my own opinionated choices, and let it evolve over time

### A rant about XAML behaviors

This was the final straw that convinced me that I need my own mini library.

Want simple MVVM -friendly XAML interactions? Take your pick...

| NuGet package | CLR namespace(s) |
|---|---|
| `Microsoft.Xaml.Behaviors.Wpf` | `Microsoft.Xaml.Behaviors.*` |
| `Avalonia.Xaml.Interactivity` *(deprecated)* | `Avalonia.Xaml.Interactivity` |
| `Avalonia.Xaml.Behaviors` *(deprecated)* | `Avalonia.Xaml.Interactivity`, `Avalonia.Xaml.Interactions.*` |
| `Xaml.Behaviors.Interactivity` | `Avalonia.Xaml.Interactivity` |
| `Xaml.Behaviors.Interactions` | `Avalonia.Xaml.Interactions.Core`, among others |
| `Xaml.Behaviors.Avalonia` | None of its own — meta-package |
| `Xaml.Behaviors` | `Avalonia.Xaml.Interactivity`, `Avalonia.Xaml.Interactions.*` |

I know naming things is one of the 2 hardest problems in computer science, but come on...

📢 Shout-out to [this extensive library](https://github.com/wieslawsoltes/Xaml.Behaviors) though, truly impressive work, but I need to stay sane.
