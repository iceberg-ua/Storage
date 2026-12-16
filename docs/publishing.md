# Publishing Komora on Google Play

How to build the file Google Play takes (an Android App Bundle, `.aab`) for
`com.vmdev.komora`, sign it, and send it to Play. Where a release stands goes in Linear, not here.

## How signing works on Play

Play uses two keys:

- **The app signing key** belongs to Google (Play App Signing). Google signs what users install
  with it. You never hold it.
- **The upload key** is yours. You sign each `.aab` with it, and Play checks that each upload
  was signed with the same key. If you lose it, Play support can reset it, which takes a few days.
  Nobody can recover it, so keep a backup, and keep its password in a password manager.

The package id `com.vmdev.komora` is fixed once the first build is uploaded. Play never accepts a
different id for this listing.

## 1. Make the upload key (once)

`keytool` comes with every JDK, including the one the Android workload installs. Keep the
keystore **outside the repo** (`.gitignore` also ignores `*.keystore` and `*.jks`, in case one ends up inside it).

```bash
keytool -genkeypair -v -keystore ~/keys/komora-upload.keystore -alias komora-upload -keyalg RSA -keysize 2048 -validity 10000
```

It asks for a password and a name. Use one password for the keystore and the key, because the
build reads one variable for both. The alias must be `komora-upload`, the name the csproj uses.

## 2. Build the signed bundle

The csproj signs a Release Android build when `KOMORA_KEYSTORE` is set. It reads the password
from `KOMORA_KEYSTORE_PASSWORD` at build time, so the password never goes into a file.

Windows (PowerShell):

```powershell
$env:KOMORA_KEYSTORE = "$HOME\keys\komora-upload.keystore"
$env:KOMORA_KEYSTORE_PASSWORD = Read-Host "Keystore password"
dotnet publish src/Storage.App/Storage.App.csproj -f net11.0-android -c Release
```

macOS / Linux:

```bash
export KOMORA_KEYSTORE=~/keys/komora-upload.keystore
```

```bash
read -rs -p "Keystore password: " KOMORA_KEYSTORE_PASSWORD && export KOMORA_KEYSTORE_PASSWORD
```

```bash
dotnet publish src/Storage.App/Storage.App.csproj -f net11.0-android -c Release
```

The output is in `src/Storage.App/bin/Release/net11.0-android/publish/`:

- `com.vmdev.komora-Signed.aab` goes to Play
- `com.vmdev.komora-Signed.apk` is for installing on your own phone

To check that the bundle is signed with the upload key and not the debug key:

```bash
keytool -printcert -jarfile src/Storage.App/bin/Release/net11.0-android/publish/com.vmdev.komora-Signed.aab
```

The owner must be the name you gave in step 1, not `CN=Android Debug`.

## 3. Try the Release build on a phone first

A Release build is not the build you run every day. The linker removes code it thinks is unused,
and the code is compiled ahead of time. Something that works in Debug can fail only in Release.
The usual suspect here is EF Core, which finds its migrations by reflection. Install the `.apk`
on a phone with no earlier Komora on it, so the database is new and every migration runs, and go
through the main paths: create a location and an item, take a photo with the camera, pick one
from the gallery, search, and switch the language. Then install it over a phone that has data
from a Debug build to check that nothing is lost on update.

```bash
adb install -r src/Storage.App/bin/Release/net11.0-android/publish/com.vmdev.komora-Signed.apk
```

The `.apk` is signed with the upload key and Play's copy with Google's key. A phone can't update
one with the other: uninstall the `.apk` before installing Komora from Play.

## 4. Each new build: raise the version

In `Storage.App.csproj`:

- `ApplicationVersion` (Android's `versionCode`): a whole number. Play refuses one it has already
  had. Raise it by one for every upload, test builds included.
- `ApplicationDisplayVersion` (`versionName`): what the store and Settings show, e.g. `1.0`, `1.1`.

You can also set the version for one build only, without editing the file:
`-p:ApplicationVersion=2 -p:ApplicationDisplayVersion=1.0.1`.

## 5. Google Play Console

### Create the app

Play Console › Create app: name **Komora**, default language, *App*, *Free*. Free cannot later
become paid.

### Testing before production

A **personal** developer account made after November 2023 must run a **closed test with at least
12 testers who stay opted in for 14 days in a row** before it can apply for production access. An
organisation account does not have this rule. Start the closed test early: it is the longest step.

1. Testing › Internal testing: upload the first `.aab` for yourself. It is ready in minutes,
   and it is the quickest way to check that Play accepts the bundle.
2. Testing › Closed testing: the same bundle (or a newer one), a list of tester emails, and
   14 days.
3. Dashboard › Apply for production. Then Production › Create new release.

Each release asks for release notes: they are in [store/release-notes.md](store/release-notes.md),
with a section per version. Add the next one there before you upload it.

On the first upload Play asks to turn on **Play App Signing**. Accept the default (Google makes the
app signing key).

### App content (Policy › App content)

These must be answered before any release, testing included:

- **Privacy policy**: a public URL. The page is a Google Site, like TeamBalancer's: a blank
  page with [store/privacy-policy.html](store/privacy-policy.html) pasted in through Insert ›
  Embed › Embed code, published for anyone on the web. It is in English, Ukrainian and German.
  [store/privacy-policy.md](store/privacy-policy.md) has the same text for reading on GitHub:
  change both together, and paste the HTML into the site again.
- **Ads**: no ads.
- **App access**: all functionality is available without special access (no login).
- **Content rating**: the questionnaire. The category is *Utility, Productivity, Communication, or
  Other*. The answers are all *no*.
- **Target audience**: 18 and over, or 13 and over. Choosing ages under 13 brings the Families
  policy and its extra rules.
- **Data safety**: *No* to "Does your app collect or share any of the required user data types?".
  This is accurate: no data leaves the phone through the app. The manifest has no `INTERNET`
  permission, so the app cannot send any.
- **Government apps**, **Financial features**, **Health**, **News**: not applicable.

### Store listing (Grow › Store presence › Main store listing)

| What | Limit |
|---|---|
| App name | 30 characters |
| Short description | 80 characters |
| Full description | 4000 characters |
| App icon | 512 × 512 PNG, 32-bit, under 1 MB |
| Feature graphic | 1024 × 500 PNG or JPEG, no transparency |
| Phone screenshots | 2–8, 16:9 or 9:16, each side 320–3840 px |

The text, in English, Ukrainian and German, is in [store/listing.md](store/listing.md).

### Graphics

`docs/store/make-graphics.js` makes them all into `docs/store/graphics/`, from the app's own
icon, so they change with the app. The feature graphic is set in Comfortaa
(`docs/store/fonts/`), the screenshot captions in the app's own fonts:

- `icon-512.png`: the store icon, the launcher icon's mark and ring on its teal, full square
  (Play rounds the corners itself)
- `feature-en.png`, `feature-uk.png`, `feature-de.png`: the 1024 × 500 feature graphic per language
- `screenshots/<lang>/…`: each phone screenshot framed at 1080 × 1920 under a caption

Screenshots come from the app itself, not the mockups: Play wants the app as it is, and the
mockups have grey stand-ins for photos. To make them:

1. Fill the app with real things and real photos, a few locations deep (the mockups' Garage,
   Shelf 2, Winter tyres are a good model). For the Ukrainian and German sets, switch the app's
   language (Settings › Apps › Komora › Language) and name things in that language.
2. Take each screen on the phone (power + volume down), or from the laptop:
   `adb exec-out screencap -p > 1-home.png`. Any phone size works.
3. Save them as `docs/store/screenshots/<lang>/<n>-<name>.png`: `<n>` orders them in the
   store, and `<name>` picks the caption from `docs/store/captions.json` (`home`, `snap`,
   `location`, `item`, `find`, `tags`, `dark`). Add a name there for a new screen.
4. Run `node docs/store/make-graphics.js` from the repo root. It needs Playwright
   (`npm install playwright`, then `npx playwright install chromium`).

Play takes 2–8 phone screenshots per language; with at least 4 at 1080 px or more, the app can
also be featured. A language with no screenshots of its own shows the default language's.

## What the build already does for Play

- **Target API**: .NET 11 for Android targets the latest Android API by default, which meets Play's
  target API rule. After a build, `obj/Release/net11.0-android/AndroidManifest.xml` shows
  `targetSdkVersion`. Play's rule is in Play Console › Policy status if it changes.
- **16 KB memory pages**: Play requires native libraries aligned for 16 KB pages on Android 15
  and later. .NET for Android builds them that way. Play Console › App bundle explorer flags it
  if not.
- **Minimum Android**: 7.0 (API 24), from `SupportedOSPlatformVersion`.
- **Camera not required**: `android.hardware.camera` is `required="false"`, so Play also offers
  the app to devices without a camera.
