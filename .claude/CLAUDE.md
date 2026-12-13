# Claude Instructions for Komora (repo: Storage)

## Project Context

Komora (Ukrainian «Комора», a pantry or storeroom) is a local-first mobile inventory app built with .NET MAUI. Its working name, Storage, stays in the repo, solution and namespaces; the package id is `com.vmdev.komora`; the name users see is Komora (Комора in Ukrainian), from `App_Name` in the `.resx` files inside the app, and from `app_name` in `Platforms/Android/Resources/values*/strings.xml` under the Android launcher icon, where it follows the phone's language rather than the per-app one. On iOS the launcher name is `ApplicationTitle` (Komora) in every language, as there is no `InfoPlist.strings` yet. The user is an experienced C# developer but new to mobile development and ML integration.

## Communication Style

- Be direct and concise — skip unnecessary preambles
- Explain mobile-specific concepts when they appear (lifecycle, permissions, platform differences)
- Don't over-explain C# basics — the user knows the language
- When introducing new concepts, give a one-sentence explanation, then show code

## Important
- Phases, scope and build status all live in Linear (project "Storage", `VOL-*` issues) — there is no phases or status document in the repo
- `docs/design/` is the visual reference: one HTML mockup per screen, mapped to its XAML in `docs/design/README.md`. A UI change is not done until its mockup (and its `-dark` mockup, if it has one) matches the code, and it follows the "Dark mode" rules there, or the difference is listed under "Known differences" there. That list records decided differences; an open design question goes to Linear like any other status. Colours live in `docs/design/tokens.json`, and `DesignTokenTests` checks them against `Colors.xaml` and the mockups

## Code Guidelines

- Provide complete, working code snippets - not pseudocode
- Use modern C# features (records, pattern matching, null-coalescing, file-scoped namespaces)
- Follow .NET naming conventions (PascalCase for public members, _camelCase for private fields)
- Keep classes focused and small
- Prefer composition over inheritance
- Include relevant using statements in examples

## Architecture Preferences

- Keep it simple - no unnecessary abstractions for an MVP
- Use MVVM pattern (standard for MAUI)
- Repository pattern for data access
- Dependency injection via MAUI's built-in container
- Avoid premature optimization

## When Suggesting Solutions

- Start with the simplest approach that works
- Flag if something is overengineered for current needs
- Mention trade-offs briefly, then recommend one path
- If multiple valid approaches exist, pick one and explain why

## Technical Constraints to Remember

- Everything must work offline — no cloud dependencies
- SQLite is the database — use EF Core
- Target Android first, iOS second
- AI features use ML.NET or ONNX Runtime
- Camera handling via MAUI Community Toolkit

## Package APIs — verified, do not guess

These were wrong in an earlier phase prompt and cost a round of rework. Use these names.

**CommunityToolkit.Maui.Camera 8.0.0**
- Register with `.UseMauiCommunityToolkitCamera()` — *not* `.UseMauiCameraView()`
- `CameraView` has no `Cameras` property. Get hardware with `await GetAvailableCameras(token)`
- Events are `MediaCaptured` (`MediaCapturedEventArgs.Media`) and `MediaCaptureFailed`
  (`MediaCaptureFailedEventArgs.FailureReason`)
- Preview control is `StartCameraPreview(token)` / `StopCameraPreview()`
- The package is self-contained. It does **not** need the main `CommunityToolkit.Maui`
  package — its only dependencies are Microsoft.Maui.Controls and AndroidX

**MAUI Essentials (10 and later)**
- `MediaPicker.PickPhotoAsync()` is obsolete. Use `PickPhotosAsync` with
  `MediaPickerOptions { SelectionLimit = 1 }` — same picker, one result

**Microsoft.Maui.Graphics**
- `PlatformImage` exists only in the platform-specific builds. It is unreachable from a
  plain `net11.0` library, which is why image work sits behind `IImageCompressor`

Always check an installed package's actual surface before writing against it, and say so
if it differs from what a prompt assumed rather than working around it silently.

## What to Avoid

- Don't suggest cloud-based AI services (Google Vision, Azure AI, etc.)
- Don't recommend switching frameworks mid-project
- Don't add features not in PROJECT.md without asking
- Don't create overly complex folder structures for a small app
- Don't use third-party libraries when built-in options work fine

## When Stuck or Unclear

- Ask one clarifying question, then proceed with reasonable assumptions
- If a MAUI limitation exists, say so directly and offer workarounds
- If something is experimental or poorly documented, warn about it

## File Organization

- Keep related code together
- Match typical MAUI project structure (Models, ViewModels, Views, Services)
- One class per file unless tightly coupled (e.g., DTO + enum)

## Testing Approach

- Suggest unit tests for business logic and services
- Don't over-test ViewModels or UI code in MVP phase
- Use xUnit (standard for .NET)