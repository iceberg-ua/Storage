# Design

The visual reference for the app: the "Snapshot" design, one static HTML mockup per screen.
**This folder is the source of truth for how a screen should look.** The design artifact on
claude.ai is a scratch space for trying ideas; whatever is chosen there is copied here.

## Viewing

Open any file in `screens/` in a browser. Each is a 390 × 844 phone screen with inline styles
and no scripts, except `app-icon.html`, an 880 × 560 board showing the icon at its sizes. Most buttons link to the screen they open, so `home.html` is a starting point;
a few lead nowhere (`href="#"`), such as "See all" on Home. The font
(Plus Jakarta Sans) loads from Google Fonts, so offline the text falls back to the system font.

## Screens

| Mockup | App code |
| --- | --- |
| `home.html` | `Views/HomePage.xaml` |
| `startup-error.html` | `Views/StartupErrorPage.xaml`, instead of the tabs when the database did not open or update |
| `home-empty.html` | the same on first run, with nothing stored |
| `locations.html` | `Views/LocationsPage.xaml` |
| `location.html` | `Views/PlacePage.xaml`, `Views/PlaceHeader.xaml` |
| `location-with-photo.html` | the same, for a location with a photo (`Views/PlaceCover.xaml`) |
| `location-gone.html` | the same, when the location was deleted while the page was open underneath |
| `item.html` | `Views/ItemDetailPage.xaml` |
| `item-form.html` | `Views/ItemForm.xaml` in `CreatePage.xaml` and `AddItemPage.xaml` |
| `location-form.html` | `Views/LocationForm.xaml` in `CreatePage.xaml` and `AddLocationPage.xaml` |
| `pick-location.html` | `Views/PickPlacePage.xaml` |
| `snap.html` | `Views/CameraPage.xaml` (snap mode) |
| `camera-review.html` | the same, a single photo for a form before it is used |
| `camera-no-access.html` | the same, without permission to use the camera |
| `camera-failed.html` | the same, when the camera did not open or take the photo |
| the tab bar in `home.html`, `locations.html`, `tags.html` | `Views/AppTabBar.xaml` |
| `find.html` | `Views/FindPage.xaml`, nothing typed |
| `find-results.html` | `Views/FindPage.xaml`, with a search |
| `find-locations.html` | the same, on Locations |
| `tags.html` | `Views/TagsPage.xaml` |
| `edit-tag.html` | `Views/EditTagPage.xaml` |
| `new-tag.html` | the same for a new tag, with the custom colour open |
| `app-icon.html` | `Resources/AppIcon/appicon.svg` (teal), `Resources/AppIcon/appiconfg.svg` (the mark), `Resources/AppIcon/appiconmono.svg` (themed icon), `Resources/Splash/splash.svg` (the same mark), `Platforms/Android/Resources/drawable/splash_animated.xml` (its animation) |

Three screens also have a dark-mode version, to review the dark theme against:
`home-dark.html`, `location-dark.html` and `item-form-dark.html`. The other screens follow the
same rules (see Dark mode below).

## Tokens

`tokens.json` lists the design's colours (light and dark), the tag palette, and the few
mockup-only shades (photo stand-ins, the camera screen, web-only states), each with what the
app uses instead. `tests/Storage.Tests/DesignTokenTests.cs` checks that:

- every light and dark token matches `src/Storage.App/Resources/Styles/Colors.xaml`, and
  every light token has a `…Dark` partner
- the `fixed` colours, the same in both themes (over photos, on tags, on the camera page),
  match `Colors.xaml` too
- the tag palette matches `TagPalette`
- no page in `Views/*.xaml` writes a colour directly: it is named in `Colors.xaml` first
- every colour in `screens/*.html` is one of the listed ones

So a colour change touches `tokens.json` and whichever side it starts on, in the same PR. The
test does not check that a mockup uses the *right* token in a given place; that is review.

| Token | Light | Dark | Used for |
| --- | --- | --- | --- |
| Canvas | `#F6F4EF` | `#141412` | page background |
| Surface | `#FFFFFF` | `#1F1E1B` | cards, fields, round icon buttons |
| SurfaceSunken | `#ECE8DF` | `#2A2925` | segment tracks, stepper minus (`#F0ECE4` in the mockups), photo placeholders |
| Hairline | `#E4DFD4` | `#34322D` | dividers, outlined buttons and chips (fields have no outline until focused) |
| Ink | `#1C1B19` | `#F3F1EC` | text, ink-filled buttons (Edit, New tag) |
| InkMuted | `#5F5B53` | `#ABA69C` | captions, counts, paths |
| Primary | `#0F6E6E` | `#6FC7C7` | main buttons, focus ring, links |
| on Primary | `#FFFFFF` | `#242424` (PrimaryDarkText) | text and icons on a Primary fill |
| PrimarySoft / OnPrimarySoft | `#DCEDEA` / `#0B5555` | `#173C3B` / `#A6E2DC` | location chips, soft buttons |
| Danger | `#B3261E` | `#F2B8B5` | Delete, field errors |

Icons are the mockups' own SVG paths, copied into `Controls/Icons.cs` and drawn by
`Controls/Icon` (or `Controls/IconButton` when they are tappable), so they take the theme's
colours. Shadows are the mockups' box-shadows, as the `…Shadow` resources in `Styles.xaml`.

Type is Plus Jakarta Sans: 30 ExtraBold for tab titles (`Display`), 22 ExtraBold for page
titles and the app's name on Home (`Title`), 18 Bold for sections, 13 Bold for field labels, 13 Regular for captions.
Jakarta has no Cyrillic, so Ukrainian text is drawn in Manrope at the same weight (Regular,
SemiBold, Bold, ExtraBold), letter by letter where Jakarta has no glyph
(`Platforms/Android/CyrillicFallbackFontManager.cs`, Android 10 and later). The mockups
show Latin text only.

The mockups are in English. The app's text is in `Resources/Strings/AppResources.resx`
(English), with a file per language beside it as each translation lands
(`AppResources.uk.resx`, `AppResources.de.resx`). A mockup is not redrawn per language, but a
screen is checked in each one, since German and Ukrainian run longer than English.

Corners: 16 for fields, 20–22 for cards, full pills for buttons and chips.

## Dark mode

The app follows the phone's light or dark setting. Dark mode is the light design with each
colour swapped for its dark partner in the table above, through `AppThemeBinding`; there are
no dark-only colours. On top of that swap:

- **The accent gets lighter, so the text on it gets dark.** On a Primary fill (Save, New item
  here, the stepper's +, the camera button) text and icons are PrimaryDarkText, not white.
  On an Ink fill (Edit, New tag) they are Ink.
- **Photos never change.** No dimming or tint. Neither do tag colours: they carry the same
  white text in both themes. Nine of them clear 4.5:1 with it; orange reaches 3.1:1, which is
  accepted for the bold chip labels (see `TagPalette`). A tag shown only as a small dot gets a
  1px InkMuted edge in dark mode, where indigo, brown and blue grey would nearly vanish.
- **The camera page is dark in both themes**, so its accent does not switch either: teal with
  white text, on Next and on every other accent button there.
- **Over a photo, the small white heart discs stay white** with Ink inside, as a photo can be
  any colour. Other badges on photos (×4, the remove button) follow the theme.
- **Shadows don't show on a dark background.** Cards on the page need nothing more: Surface
  on Canvas is enough contrast. A white surface floating over content (the Sub-location
  button) gets a 1px Hairline edge in dark mode instead, as `SurfacePill` does.
- **The accent glow** under the camera button and a floating primary button stays.
- **Mockup-only shades** follow the token the app uses for them (see `tokens.json`).

A new screen or component needs no dark mockup of its own as long as it uses the tokens. Add
one when it does something the rules above don't cover, and update a `…-dark.html` whenever
its light screen changes.

## App icon

**Lid and tiles**: a storage box reduced to its lid and what is in it. A white lid with a
handle, three coral items of different sizes, and one empty compartment, on plain Primary with
soft shadows. The box itself is not drawn.

- **App icon:** `appiconfg.svg` is the mark, `appicon.svg` the teal behind it. Both are drawn on
  the 108-unit Android adaptive canvas. A device shows only the central 72 units and masks them
  to a circle, squircle or square; the mockup's previews crop to the same 72 units. The mark
  stays inside the 66-unit safe circle, so no mask cuts it.
- **No SVG filters** (blur, drop shadow): MAUI's build turns the SVGs into PNGs with its own
  renderer, which may not draw them as a browser does. Shadows are stacked see-through shapes.
- **Splash screen:** the same mark (`splash.svg`, a copy of `appiconfg.svg`) on flat Primary, as
  a splash background can only be one colour. Android 12+ shows it in a circle.
- **Splash animation (Android 12+):** `Platforms/Android/Resources/drawable/splash_animated.xml`.
  It starts with the lid leaning on the side of the box and the compartments empty; the items
  drop in from above, then the lid lifts over and settles on top, in 1000 ms. The box starts at
  80% size, so that the lid beside it fits in the circle, and grows as the lid moves. It ends on the same drawing as `splash.svg`, so change the two
  together. `SplashExit.cs` keeps the splash up until it has run. Older Android versions and iOS
  show the still mark: they have no animated splash.
- **Themed icon (Android 13+):** `appiconmono.svg`, the mark as one flat shape. Android uses only
  a drawing's shape and tints it from the wallpaper, so the empty compartment is an outline here
  and the lid's handle is cut out. The csproj passes it as the icon's `MonochromeFile`.

The mockup loads the app's own SVG files, so it can't drift from them; only the themed previews
are drawn in it, as they need a tint. It shows the splash still, as it ends.

## Known differences

Where the app deliberately differs from the mockups. When one is settled, fix the mockup or the
code and delete the line. An open question (rather than a decided difference) belongs in a
`VOL-*` issue in Linear; link it from its line here.

**Everywhere**
- **Find keeps the tab bar.** The mockups open Find from the tab bar onto a screen with Back
  and no tab bar; in the app Find is a tab like the others, so it has the bar and no Back.
  Find pushed from a location's page or the Locations tab has Back and no bar, as drawn.
- **Confirmations are the system's dialogs.** Delete and discard questions, including the
  location delete with its "Delete everything inside it" checkbox (`Services/CheckboxAlert.cs`),
  are Android's native alert, which the mockups do not draw.

**Home** (`home.html`)
- No settings button (there is no settings page yet; planned in
  [VOL-98](https://linear.app/melnyk/issue/VOL-98)).

**Tags** (`tags.html`)
- Swiping a row left shows Delete, as on Locations. The rows share one card, so there the red
  block is square and fills the row's height.

**Locations** (`locations.html`)
- A search button in the header, and the button reads "New" rather than "New location".

**Location page** (`location.html`, `location-with-photo.html`)
- The header has ⋯ (edit, delete) where the mockup has a pencil.
- The path above the name is the whole way down ("Locations › Garage"), each step tappable;
  the mockup shows only the parent.
- The row of locations inside stops at the list's edge, 14 dp short of the screen's; the
  mockup runs it to the screen's edge. The list has that margin, and the row is its header.
- A tile names items and sub-locations on two lines ("3 items" over "2 sub-locations"),
  without the dot; the mockup's fits on one. Cut short, it would lose the second number,
  and joined by the dot a number could be left at the end of a line, or a long German word
  broken in the middle at large text.
- The main floating button reads "New item here", not "Snap into Garage". When both labels
  don't fit (under about 394 dp wide, or with large text), Sub-location shows only its icon,
  as a round button.
- "Items directly here" reads just "Items" when nothing is stored further down, as the count
  beside it is then the same as the one under the name.
- Item tiles hide ×1.
- With a photo, the app shows it as a rounded card under the header, not full-bleed under a
  sheet.

**Item** (`item.html`)
- Photos swipe with dots instead of the thumbnail strip and "1 / 3".
- No "+ Tag" chip; tags are added in the form.
- The text section is headed "Description", not "Notes".
- Without a photo there is no sheet: the buttons and details sit on the canvas.
- When Move or Edit would not fit in half the width (a longer language at large text),
  the two stack, Edit on top, each at full width.

**Item form** (`item-form.html`)
- Two dashed add tiles (camera, gallery) instead of one "+".
- The box for the next tag sits under the chips rather than after them on the same line.
- When the location's path would not fit beside the quantity stepper (a phone narrower than
  the mockups, or large text), the location field moves to a row of its own under it.

**Location form** (`location-form.html`)
- The photo row has camera, gallery and Remove buttons instead of Change and Remove.
- The edit page has "New item here" but not the "In this location" card with counts and
  Sub-location (the Sub-location button lives on the location's page).

**Pick location** (`pick-location.html`)
- No "New location in Garage" row.
- Rows count the items directly in a location and its sub-locations ("3 items · 2
  sub-locations"), where the mockup names them by kind ("2 drawers"); the current one
  says "Now here" rather than "Current location".
- A full page rather than a sheet over a dimmed page: a see-through modal page is
  unreliable in Shell on Android.

**Snap** (`snap.html`)
- No flash toggle.
- Tapping the shutter dims the preview for a moment and presses the button in, which the
  still mockup does not show.
- The main-photo badge's heart is the app's own heart glyph, drawn at 17 of the badge's 20 dp,
  so it is larger than the mockup's smaller heart (about 10 dp wide, against 7.5).
- Taking a single photo for a form (only its review is drawn, `camera-review.html`) uses the same dark panel, with Gallery, the
  shutter and Cancel.

**Find** (`find.html`)
- With nothing typed, "Everything stored" is listed under recent searches and tags.
- Tag filters in force sit in a row under the box (the mockup only shows a location filter,
  which sits inside the box as drawn).
- "tag: a tag" picks from a list of tags; the mockup does not say what it opens.
- Results hide ×1 (`find-results.html`), as the location page's tiles do.

**Tag page** (`edit-tag.html`)
- "Custom colour…" sits under the palette and opens RGB sliders; only `new-tag.html` draws it.
- When "Used by 7 items" would not fit beside Show items on one line (large text, or
  a longer language such as Ukrainian), the button moves under it.

## Changing the design

- A UI change updates the matching mockup in the same PR, and its `…-dark.html` too if it has
  one. The mockups are hand-written HTML
  with inline styles; edit them directly.
- If the code has to differ from the mockup (a MAUI limitation, say), update the mockup to
  what the code does, or add the difference to the list above.
- To explore something bigger, sketch it in the claude.ai design artifact first, then copy
  the chosen screens here.
- New text goes into `AppResources.resx`, never straight into XAML or C#, with a note for
  the translator; `ResourceTests` fails until every language file has it too. A counted
  phrase is one resource with a form per plural category (`one: {0} item | other: {0}
  items`), as `Storage.Core/Localization/Plural.cs` describes.
- The word is **location**, never "place", in the app and the mockups alike: "Locations",
  "New location", "Sub-location", "in: a location" (decided in
  [VOL-75](https://linear.app/melnyk/issue/VOL-75/decide-location-or-place)). Code names
  such as `PlacePage` are internal and stay as they are.
