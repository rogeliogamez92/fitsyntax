# FitSyntax — Agent Guidelines

## Target Platform & Local Preview Workflow

- **FitSyntax is an Android-exclusive app.** All UI, layout, navigation, and interaction decisions should be designed for Android mobile (portrait).
- **Windows is used purely as a fast Android-layout preview** so we can iterate and take screenshots locally without running an Android emulator:
  - In `src/App.xaml.cs`, the Windows window opens at portrait Android phone dimensions (`412 × 915`).
  - In `src/AppShell.xaml.cs` and `src/Pages/Base/BasePage.cs`, the WinUI top tab bar is hidden on Windows and replaced with a bottom tab bar that mirrors Android's bottom `TabBar` 1:1.
  - Keep `#if WINDOWS` preview code isolated and minimal; never let desktop-specific layout conventions leak into the Android design.
  - Build/run the Windows preview with: `dotnet build src\FitSyntax.csproj -c Debug -f net10.0-windows10.0.19041.0`

## Code Organization & File Size

- **Keep every source file at or under 1,000 lines of code (LOC).** If a `.cs` or `.xaml` file approaches 1,000 LOC, split it by responsibility (e.g., extract reusable controls, base classes, helper services, or focused XAML resource dictionaries) rather than letting it grow past the limit.

## Architecture, Theming & Verification

- **Base classes & lifecycle:** New pages must inherit `BasePage` (handles headers/footers, Windows preview tab bar, and lifecycle forwarding). ViewModels inherit `BaseViewModel` (or `SearchableCatalogViewModel<T>` for searchable/filterable lists). Attach/detach store event subscriptions and cancel timers in `OnAppearing()` / `OnDisappearing()` rather than in constructors.
- **Theming (Dark-only):** FitSyntax is dark-only (`src/Resources/Themes/DarkTheme.xaml` is the single canonical theme; Light Mode is removed). Bind theme colors via `{DynamicResource ...}` in XAML or `SetDynamicResource(...)` in C# so tokens stay centralized; if a control ever had a local color set, call `ClearValue(...)` before `SetDynamicResource(...)` so the local value doesn't shadow it.
- **XAML, MVVM & Android UI guardrails:**
  - `MauiXamlInflator=SourceGen` is enabled—always declare `x:DataType` on pages and `DataTemplate`s, and use `CommunityToolkit.Mvvm` (`[ObservableProperty]` on `partial` properties, `[RelayCommand]`) instead of manual `INotifyPropertyChanged` boilerplate.
  - Never use `{RelativeSource AncestorType=...}` on a `Behavior<T>` (not an `Element`); bind via `{x:Reference PageRoot}` and a typed `ViewModel` property on the page.
  - Never bind `x:Double` spacing tokens (`SpaceSm`) to `Thickness` properties (`Padding`/`Margin`), and return `SolidColorBrush` from converters when `targetType` is `Brush`.
  - Give wrapped `FlexLayout` (`Wrap="Wrap"`) children an explicit `HeightRequest` so Android doesn't collapse wrapped rows inside a `ScrollView`.
  - Keep Android Edge-to-Edge system-bar/cutout insets handled once at the persistent `MainActivity` root (not per-Fragment) and keep `BasePage` header rows at a fixed height to prevent tab-switch flicker.
- **Zero warnings policy & build verification:** After **all** changes, there must be **0 warnings and 0 errors** across both targets. Verify with `dotnet build src\FitSyntax.csproj -c Debug -f net10.0-android` (canonical target) and `dotnet build src\FitSyntax.csproj -c Debug -f net10.0-windows10.0.19041.0` (Windows preview). Never leave compiler, analyzer, or XAML warnings behind.

## Icons

- **Use custom Filled / Solid icons only.** Do not use pre-existing third-party icon fonts or packs (such as Material Symbols, FontAwesome, or Lucide).
- **Source & font pipeline:**
  - Author all custom icons as 24×24 Filled/Solid SVGs in `src/Resources/CustomIcons/*.svg` (clockwise outer contours, counter-clockwise cutouts).
  - Compile them into `src/Resources/Fonts/FitSyntaxIcons.ttf` (registered as `"FitSyntaxIcons"` in `src/MauiProgram.cs`) and expose their Unicode codepoints in `src/Resources/Icons.cs`.
  - Always reference icons via `Icons.*` with `FontFamily="FitSyntaxIcons"` (or the `IconLabel` style) so they tint dynamically with theme resources.
- **Fitness-first metaphors:** Use workout/training concepts and names (e.g., `Flame`, `Dumbbell`, `Trophy`, `Bolt`) rather than media/music metaphors (avoid "Play").
