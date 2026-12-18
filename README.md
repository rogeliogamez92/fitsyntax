<p align="center">
  <img src="docs/banner.svg" alt="FitSyntax — Fast, dark-first workout tracking for Android" width="100%" />
</p>

<p align="center">
  <img src="https://img.shields.io/badge/.NET-10-512BD4?style=flat-square&logo=dotnet&logoColor=white" alt=".NET 10" />
  <img src="https://img.shields.io/badge/.NET_MAUI-Android-3DDC84?style=flat-square&logo=android&logoColor=white" alt=".NET MAUI Android" />
  <img src="https://img.shields.io/badge/License-MIT-blue?style=flat-square" alt="MIT License" />
</p>

<p align="center">
  No clutter, no account walls, no squinting in the gym. Open the app, start your recommended split, log sets with big thumb-friendly steppers, and track personal records offline.
</p>

---

## Screenshots

| Start | Live Log | Exercise Focus |
| :---: | :---: | :---: |
| <img src="docs/screenshots/start.png" width="230" alt="Start screen" /> | <img src="docs/screenshots/live-log.png" width="230" alt="Live Log screen" /> | <img src="docs/screenshots/exercise-focus.png" width="230" alt="Exercise Focus screen" /> |

| History (List) | History (Calendar) | Library |
| :---: | :---: | :---: |
| <img src="docs/screenshots/history.png" width="230" alt="History List screen" /> | <img src="docs/screenshots/history-calendar.png" width="230" alt="History Calendar screen" /> | <img src="docs/screenshots/library.png" width="230" alt="Library screen" /> |

---

## Highlights

- **Recommended Start Flow:** Suggests your next split based on recency, with quick switching between *By Split*, *By Muscle*, and an empty session.
- **Built for One-Handed Logging:** Focused set view with previous performance, PR badges, large weight/rep steppers, and quick *Next Set* / *Next Exercise* flow.
- **History & Calendar View:** Browse past sessions grouped by week or inspect training consistency on a color-coded monthly calendar.
- **Custom Routine & Exercise Library:** Search, filter by muscle/split, and manage reusable routines offline.
- **Dark-Only Design System:** High-contrast theme pairing `Space Grotesk` (headings & actions) with `JetBrains Mono` (weights, reps, dates & PRs) plus a custom `FitSyntaxIcons` filled icon font.
- **Offline-First & Fast:** Local JSON persistence with FitNotes CSV seeding, XAML Source Generation, and Release builds configured for Profiled AOT + R8.

---

## Tech Stack

- **Framework:** .NET 10 MAUI (Android primary target, `minSdk 21`)
- **Architecture:** MVVM with `CommunityToolkit.Mvvm` & `MauiXamlInflator=SourceGen`
- **Performance:** Profiled AOT + R8 shrinking on Android Release builds
- **Logging:** Serilog (async file & debug sinks)
- **Icons & Fonts:** Custom SVG-to-TTF icon font (`FitSyntaxIcons.ttf`), Space Grotesk, JetBrains Mono

---

## Build & Run

**Prerequisites:** .NET 10 SDK with the `maui-android` workload.

```bash
# Build Android (Debug)
dotnet build src/FitSyntax.csproj -c Debug -f net10.0-android

# Publish signed Android APK (Release — Profiled AOT + R8)
dotnet publish src/FitSyntax.csproj -f net10.0-android -c Release -p:AndroidPackageFormat=apk
```

On Windows, a fast portrait preview (`412 × 915`) is also available for local UI iteration:

```bash
dotnet build src/FitSyntax.csproj -c Debug -f net10.0-windows10.0.19041.0
```

---

## License

Released under the [MIT License](LICENSE).
