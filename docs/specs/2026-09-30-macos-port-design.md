# EnglishFloating macOS port — design draft

Status: approved direction; implementation uses an isolated macOS branch.

## Goal and scope

Deliver a macOS desktop edition with feature parity to the Windows release: floating sentence and vocabulary overlays, study list editing and navigation, Gemini vocabulary explanations, review practice, custom and study list flashcard decks, floating flashcards, display preferences, and launch at sign-in. The macOS edition must support Apple Silicon and Intel. The pending AI-assisted sentence entry and reading-chunk feature is included in parity once its shared data contract is finalized on the Windows branch.

## Approach

Create a separate Avalonia desktop front end targeting `net9.0` and referencing `PteFloatingSentence.Core`. Keep the Windows WPF project intact. Reuse Core models and rules directly; do not fork business logic. Move or duplicate only platform-neutral infrastructure after comparing behavior and tests, including JSON settings persistence and Gemini HTTP explanation. Keep platform-specific implementations separate: Windows DPAPI and Startup shortcut on Windows, macOS Keychain and Login Items on macOS. The macOS shell owns windows, pointer/focus interaction, screen placement, and application lifecycle.

SwiftUI was considered but would require reimplementing C# Core behavior and data parsing. Converting WPF with Avalonia XPF was considered but adds a separate compatibility dependency. Avalonia provides the clearest path to shared Core with a native macOS app bundle.

## Windows parity contract

The Settings window exposes the same sections and actions as the Windows app: study lists, display, Gemini configuration, review practice, and flashcards. The sentence widget stays above ordinary application windows, can be dragged, supports previous/next on hover, opens Settings, highlights and selects vocabulary when vocabulary display is enabled, and hides vocabulary interactions when it is disabled. The vocabulary explanation cards show meaning, example, IPA, pending and failed states, retry, hide, and remove. Practice mode uses the same masking and answer/progression rules from Core. Flashcards support list-derived and custom decks, card flipping, ratings, progress, and floating display. Changes persist between launches. If all floating overlays are hidden, a small launcher remains available to reopen Settings.

Full parity is defined against the Windows branch at implementation freeze. The AI sentence flow has two entry actions, manual Add and Add with AI. The AI path proposes spelling corrections and reading-chunk breaks, displays a review step, and writes nothing until the user confirms. Canonical sentence `Text` retains single spaces; optional phrase-break boundaries are stored as word-boundary indices on `StudySentence` using the Windows branch's shared property. The macOS floating widget renders those boundaries as wider visual gaps without displaying slash characters. UI layout may use macOS-appropriate controls while preserving actions and outcomes.

## Data and secrets

Use the existing `AppSettings` JSON schema and Core normalization rules. Store macOS settings under the per-user Application Support directory for EnglishFloating. Import Windows JSON only if the user explicitly supplies the file; no automatic migration from a Windows installation is possible. Store the Gemini key in macOS Keychain and never in settings JSON or logs. A missing key disables only AI-backed actions and displays an actionable Settings message. Existing vocabulary explanations remain visible offline. Saving is serialized so rapid navigation and editing cannot overwrite newer settings.

`LaunchAtWindowsSignIn` is Windows-specific and has no effect on macOS. The macOS app exposes its own launch-at-login preference backed by macOS Login Items. This setting must not be overloaded onto the Windows field. Any shared model addition is coordinated with the Windows branch before editing Core.

## macOS windows and input

The sentence and flashcard widgets use topmost borderless windows, with explicit drag handles rather than stealing clicks from buttons or text. Selection for vocabulary must not focus a text editor or open unwanted input tools. Settings is a normal resizable window and appears above widgets when opened. Coordinate conversion and clamping use the available display work areas so saved positions recover after monitor changes. The launcher is always reachable when other overlays are hidden. One process instance is allowed per user session.

Always-on-top is scoped to normal macOS desktop spaces. Full-screen apps, Stage Manager, and system surfaces may impose platform behavior; these require real-device acceptance tests rather than a stronger promise from cross-platform UI code.

## Build and release

Publish separate `osx-arm64` and `osx-x64` self-contained outputs and package each as `EnglishFloating.app` with the correct `Info.plist`, icon, bundle identifier, and executable permissions. Windows can produce candidate bundles. On a Mac, launch and test both architectures (Intel on an Intel Mac or an appropriate runner), verify window level/focus behavior, then sign and notarize for normal distribution. No release is called validated until Mac runtime tests pass.

## Verification

Run existing Core tests and new platform-neutral service tests on Windows. Test macOS view models and serialization without a display server. On macOS, manually verify launch, widget positioning and drag, cross-app topmost behavior, all Settings actions, Gemini success/failure, list and vocabulary persistence, review practice, flashcard flip/rating, Login Items, and relaunch after sign-in. Test both CPU architecture bundles before distribution.

## Implementation sequence

1. Adopt the Windows branch's shared phrase-break contract after its property name and commit are confirmed. Establish portable persistence/Gemini services without conflicting edits to Core.
2. Build macOS app shell, Settings and sentence widget, including the launcher and persistence.
3. Port vocabulary interaction/explanations, practice, and flashcards to reach Windows parity.
4. Add Keychain, Login Items, one-instance handling, and packaging for both architectures.
5. Run Windows-side automated checks, then macOS acceptance and signing/notarization on a Mac.

## Release dependency

A Mac or macOS CI runner is required to validate the final `.app` behavior and distribute a signed build.
