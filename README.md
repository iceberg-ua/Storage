# Komora

A local-first mobile inventory app that helps you photograph, tag, and organize your belongings across any storage space - from cellars to closets.

The name is Ukrainian: *комора* is a pantry or storeroom. The app shows it as **Komora**, and as **Комора** in Ukrainian. Under the launcher icon, the Ukrainian name shows on Android when the phone itself is in Ukrainian; iOS shows Komora there in every language for now. The repo, solution and code still use the working name **Storage** (`Storage.App`, `Storage.Core`). The package id is `com.vmdev.komora`; changing it again would make Android treat it as a new app, without the old one's data.

## Overview

Komora helps you catalog and find items in your home by combining photos, tags, and nested locations. Everything works offline - no cloud, no accounts.

What is in scope and what is not is in [PROJECT.md](PROJECT.md). The roadmap and what is built live in [Linear](https://linear.app/melnyk/project/storage-25af39369510) (`VOL-*` issues), not in this repo.

## Tech Stack

- **.NET MAUI 11** - Cross-platform mobile framework (Android-first, iOS second)
- **SQLite + EF Core** - Local database for offline-first storage
- **CommunityToolkit.Mvvm** - Source-generated observable properties and commands for the view models
- **CommunityToolkit.Maui.Camera** - In-app camera. This is the only MAUI toolkit package referenced; the main `CommunityToolkit.Maui` package is not used
- **ML.NET / ONNX Runtime** - On-device AI for image recognition (post-MVP, not referenced yet)
- **C# 15** - The .NET 11 default (records, pattern matching, file-scoped namespaces)

## Architecture

- **MVVM pattern** - Standard MAUI architecture
- **Repository pattern** - Data access layer abstraction
- **Dependency injection** - Built-in MAUI container
- **Local-first** - All data stored on device, no cloud sync

## Features

- 🏠 **Home** - how much is stored, the items added lately, and the top-level locations as cards
- 🗂️ **Locations**, nested to any depth, each with an optional description and photo. A location's page shows the locations inside it as tiles, then its items
- 📦 **Items** with a name, description, quantity, up to five tags and up to ten photos, one of them the primary. The item page swipes through the photos and has Move and Edit
- 📸 **Snap** - the camera button in the tab bar takes photos first and makes a new item from them. Photos can also come from the gallery. **Android only for now**; iOS is deferred
- ✏️ **One create screen** for items and locations, with a switch between the two
- 🏷️ **Tags** as shared, reusable entities, each with its own colour, managed on the Tags tab
- 🔍 **Find** - one search box over names, descriptions and tags, narrowed by `in:` a location (and everything inside it) and `tag:` filters. Results come as Items and Locations, and recent searches are remembered
- 🌍 **English, Ukrainian and German**, following the phone's language or Android 13's per-app language setting
- 🌗 **Light and dark**, following the phone's setting

Planned (see [PROJECT.md](PROJECT.md)): on-device AI category suggestions from photos, and export/import for backup.

### Photo capture is Android-only

The in-app camera uses `CommunityToolkit.Maui.Camera`, and only the Android side has been
wired up and tested: the `CAMERA` permission is declared in the Android manifest, and no
`Info.plist` usage strings or iOS-specific handling have been added. Photo capture will not
work on an iOS build until that is done.

## Getting Started

### Prerequisites

- .NET 11 SDK
- The MAUI workload (`dotnet workload install maui`)
- Visual Studio 2026, JetBrains Rider, or VS Code with the C# Dev Kit and .NET MAUI extensions
- Android SDK (for Android development)
- Xcode (for iOS development, macOS only)

### Running the App

```bash
# Clone the repository
git clone <repository-url>
cd Storage

# Restore dependencies
dotnet restore

# Run on Android (Debug)
dotnet build src/Storage.App/Storage.App.csproj -t:Run -f net11.0-android

# Run on iOS (macOS only)
dotnet build src/Storage.App/Storage.App.csproj -t:Run -f net11.0-ios

# Run the tests
dotnet test tests/Storage.Tests/Storage.Tests.csproj
```

To build a signed release for Google Play, see [docs/publishing.md](docs/publishing.md).

The app also declares `net11.0-maccatalyst`, and `net11.0-windows10.0.19041.0` when building on Windows.

### Installing on a phone

A Debug build runs on the interpreter (for Hot Reload) without AOT, so on a real phone every
tap lags. To try the app on a phone, install a Release build instead. `install -r` keeps
the app's data, since Debug and Release are signed with the same debug key:

```bash
dotnet publish src/Storage.App/Storage.App.csproj -f net11.0-android -c Release -p:AndroidPackageFormat=apk
adb install -r src/Storage.App/bin/Release/net11.0-android/publish/com.vmdev.komora-Signed.apk
```

Don't switch a phone between Debug and Release with `dotnet build -t:Run`: its install
step uninstalls the app first, and that deletes the app's data (the database and every
photo). Use `adb install -r` as above.

Android Auto Backup is on (`android:allowBackup="true"`), so Android backs up the app's
data to the phone's Google account about once a day, while the phone is idle, charging and
on Wi-Fi. To back it up right away, before a risky install for example:

```bash
adb shell bmgr backupnow com.vmdev.komora
```

After changing only a translation (`AppResources.<lang>.resx`), run
`dotnet build src/Storage.App/Storage.App.csproj -f net11.0-android -c Release --no-incremental`
before publishing: an incremental Release build can keep the old text in the APK.

## Project Structure

```
Storage/
├── docs/
│   └── design/            # The visual reference: HTML mockups, colour tokens, design rules
├── src/
│   ├── Storage.App/       # MAUI app - UI, ViewModels, platform-bound services
│   │   ├── Controls/      # Custom controls and layouts (icons, stepper, wrap/columns)
│   │   ├── Converters/    # XAML value converters
│   │   ├── Platforms/     # Android, iOS, MacCatalyst, Windows heads
│   │   ├── Properties/    # Launch settings
│   │   ├── Resources/     # Fonts, styles, strings (AppResources.*.resx), app icon, splash
│   │   ├── Services/      # Platform implementations of the Core interfaces, navigation, shared dialogs
│   │   ├── ViewModels/    # MVVM view models
│   │   └── Views/         # MAUI pages and the views they share
│   └── Storage.Core/      # Platform-agnostic domain - no MAUI dependency
│       ├── Data/          # EF Core DbContext and change notifications
│       ├── Localization/  # Plural forms for counted phrases
│       ├── Migrations/    # EF Core migrations
│       ├── Models/        # Item, ItemPhoto, Location, Tag, and read models for cards and counts
│       ├── Repositories/  # Repository-pattern data access
│       └── Services/      # PhotoService and its platform seams
└── tests/
    └── Storage.Tests/     # xUnit tests for Storage.Core, plus checks of the design tokens and translations
```

## Contributing

This is a personal learning project exploring mobile development. Feel free to fork and experiment.

## License

[GPL-3.0](LICENSE). The fonts, Plus Jakarta Sans and Manrope, are under the SIL Open Font
License; their licence files sit beside them in `src/Storage.App/Resources/Fonts/`.
