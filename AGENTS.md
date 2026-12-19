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

## UI & Style Conventions

- **Phone-height fit (`360 × 780 dp`):** Minimize unnecessary scrolling where content can fit comfortably (e.g., compact 2-column grids or paired secondary CTAs), without artificially stretching sparse screens like Settings.
- **CTA hierarchy & standardization:** Keep one clear primary blue CTA (`Primary` fill / `OnPrimary` text) per screen, with secondary actions using `KineticCard` / `SecondaryButton`. Make typography and spacing changes through shared tokens/styles (`src/Resources/Styles/Tokens.xaml` and `Styles.xaml`) rather than one-off per-button overrides.
- **Typography & legibility:** Use `Space Grotesk` for headings, titles, and buttons, and `JetBrains Mono` for numbers, dates, PRs, and set tables; keep micro-labels ≥ `11–12sp` for arm's-length gym legibility.
- **Canonical shared UI primitives:** Always reuse these 4 controls instead of hand-rolling per-screen equivalents:
  - `KineticButton` (`IsPrimary`, `IconGlyph`, `Text`, `Command`, `CommandParameter`) — single standard `44dp` rounded-10 icon+text CTA button (primary blue fill / `OnPrimary` text vs. `KineticCard` secondary).
  - `PageTitleBar` (`Title`, `TitleCommand`, `TitleIconGlyph`, `TrailingContent`) — standardized `38dp` root page header row using `HeadlineMd` with top body padding `6` (`PageBodyPadding` / `16,6,16,...`), so titles sit at the exact same Y position and size across all tabs and states.
  - `EmptyStateCard` (`IconGlyph`, `Title`, `Subtitle`) — centered `SubtleCard` (`Padding="20,24"`, `28sp` `TextMuted` icon, `HeadlineSm` title, optional `CardSubtitle`).
  - `KineticListCard` (`MinimumHeightRequest="64"`, canonical `42dp` header row, `Padding="12,10"`, `1dp` `BorderDefault`, `SpaceSm` = `8dp` between items) — all list items across Start (including the Recommended hero card via `ExtraContent`), Live Log (including the Swap sheet), History, Library, and Exercise Picker.
- **Overlays on dark surfaces:** Give floating menus, popups, dialogs, and bottom sheets a dark backdrop scrim (`#66000000` / `#99000000`), elevated surface (`SurfaceElevated`), and soft shadow with `StrokeThickness="0"` (no bright `BorderFocus` border).

## Subagent Delegation

- When delegating subtasks to a subagent, always use T3 Code's `delegate_task` tool (after calling `orchestrator_capabilities` once per thread) instead of `invoke_subagent`.
- Target configuration:
  - `providerInstanceId`: `"antigravity"`
  - `model`: `"gemini-helium"`
  - `options`: `{ "thought_level": "medium" }`
- Do not override to `high` or another model unless the user explicitly asks.
