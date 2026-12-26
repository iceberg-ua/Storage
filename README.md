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

- .NET 11 SDK (`global.json` takes any 11.0 one; MAUI's own version is `MauiVersion` in `Storage.App.csproj`)
- The MAUI workload (`dotnet workload install maui`)
- Visual Studio 2026, JetBrains Rider, or VS Code with the C# Dev Kit and .NET MAUI extensions
- Android SDK with the Android 37 platform, and a JDK (the Android tooling here uses OpenJDK 21)
- Xcode (for iOS development, macOS only)

The app runs on Android 7.0 (API 24) and later, and on iOS 15 and later.

### Running the App

```bash
# Clone the repository
git clone https://github.com/iceberg-ua/Storage.git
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

GitHub Actions runs the tests and builds the Android app on every pull request
(`.github/workflows/ci.yml`).

To build a signed release for Google Play, see [docs/publishing.md](docs/publishing.md).

The app also declares `net11.0-maccatalyst`, and `net11.0-windows10.0.19041.0` when building on Windows.

### Connecting an Android phone

1. On the phone, turn on Developer options: Settings → About phone → tap **Build number**
   seven times.
2. In Settings → System → Developer options, turn on **USB debugging**.
3. Connect the phone by USB and accept the "Allow USB debugging?" prompt on it.
4. Check that `adb` sees it. `adb` is in the Android SDK's `platform-tools` folder
   (`%LOCALAPPDATA%\Android\Sdk\platform-tools` on Windows):

   ```bash
   adb devices
   ```

   The phone should be listed as `device`. `unauthorized` means the prompt in step 3 is
   still waiting on the phone.

### Installing on a phone

A Debug build runs on the interpreter (for Hot Reload) without AOT, so on a real phone every
tap lags. To try the app on a phone, install a Release build instead. `install -r` keeps
the app's data, since Debug and Release are signed with the same debug key:

```bash
dotnet publish src/Storage.App/Storage.App.csproj -f net11.0-android -c Release -p:AndroidPackageFormat=apk
adb install -r src/Storage.App/bin/Release/net11.0-android/publish/com.vmdev.komora-Signed.apk
```

> [!WARNING]
> Don't install a Release build with `dotnet build -t:Run -c Release`. Release builds are
> packaged as an Android App Bundle (AAB) by default, and the install step for a bundle
> uninstalls the app first. On recent Android that deletes the app's data, the database and
> every photo. A Debug `-t:Run` doesn't do this. For Release, use `adb install -r` as above.

### The app's data

Everything the app stores is in its private data folder (`FileSystem.AppDataDirectory`):

- `storage.db`: the SQLite database. The app applies any pending EF Core migrations when it
  starts.
- `photos/`: item and location photos as compressed JPEGs, with a small copy of each under
  `photos/thumbs/` for the lists.

Uninstalling the app deletes all of it. There is no export yet.

### The log file

The app writes its own messages, every warning and any exception that closes it to a small
file (two of about 256 KB at most). It never leaves the phone by itself: Android's backup
skips it (`data_extraction_rules.xml` and `backup_rules.xml`). On Android it is on the
phone's shared storage, so `adb` can read it from a Release build too:

```bash
adb pull /sdcard/Android/data/com.vmdev.komora/files/logs/komora.log
```

An older part, if there is one, is beside it as `komora.log.old`.

### Backup

Android Auto Backup is on (`android:allowBackup="true"`), so Android backs up the app's
data to the phone's Google account about once a day, while the phone is idle, charging and
on Wi-Fi. To back it up right away, before a risky install for example:

```bash
adb shell bmgr backupnow com.vmdev.komora
```

It should end with `Backup finished with result: Success`. A newly installed app is backed up
only after it has been opened once.

### Changing the database

The model and migrations live in `Storage.Core`. To add a migration, install the EF Core
tools once, then run from the repo root:

```bash
dotnet tool install --global dotnet-ef
dotnet ef migrations add <Name> --project src/Storage.Core/Storage.Core.csproj
```

`StorageDbContextFactory` gives the tools a context at design time. The app applies the new
migration the next time it starts.

### Translations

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
