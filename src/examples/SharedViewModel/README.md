# Shared view model

A feedback form that shares one view model, `FeedbackViewModel`, across several UI frameworks. The view model uses
`ReactiveUI.Reactive`, the ReactiveUI packages built on System.Reactive, and gets its properties from
`ReactiveUI.SourceGenerators`.

| Project | What it holds |
|---------|---------------|
| `SharedViewModel` | The view model, the services it needs and their interfaces. It has no UI code. |
| `SharedViewModel.Blazor` | The Razor components that both Blazor apps share. |
| `SharedViewModel.Blazor.Server` | The Blazor Server app. |
| `SharedViewModel.Blazor.Wasm` | The Blazor WebAssembly app. |
| `SharedViewModel.Maui` | The .NET MAUI app for Android, iOS, Mac Catalyst and Windows. |
| `SharedViewModel.Terminal` | The console app, built with [Terminal.Gui](https://github.com/gui-cs/Terminal.Gui). |
| `SharedViewModel.WinForms` | The Windows Forms app. |
| `SharedViewModel.Wpf` | The WPF app. |
| `SharedViewModel.Tests` | Tests for the view model and services. |

## Run it

Run these from the repository root. The Terminal and Blazor apps run on Windows, Linux and macOS.

```bash
dotnet run --project src/examples/SharedViewModel/SharedViewModel.Terminal -f net11.0
dotnet run --project src/examples/SharedViewModel/SharedViewModel.Blazor.Server -f net11.0
dotnet run --project src/examples/SharedViewModel/SharedViewModel.Blazor.Wasm -f net11.0
```

The WPF and Windows Forms apps need Windows:

```bash
dotnet run --project src/examples/SharedViewModel/SharedViewModel.Wpf -f net11.0-windows10.0.19041.0
dotnet run --project src/examples/SharedViewModel/SharedViewModel.WinForms -f net11.0-windows10.0.19041.0
```

Run the tests from `src`:

```bash
dotnet test --project examples/SharedViewModel/SharedViewModel.Tests/SharedViewModel.Tests.csproj
```
