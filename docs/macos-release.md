# macOS test builds

The Avalonia edition targets macOS 14 or newer on Apple Silicon and Intel. It reuses the Windows app's Core study rules and phrase-break schema. These bundles are development candidates; runtime behavior and signing must be checked on a Mac before a public release.

## Build from Windows or macOS

Install .NET SDK 10 or newer and PowerShell 7.4 or newer, then run from the repository root. The app still targets .NET 9; SDK 10 is required here because its macOS app-host generation supports ad-hoc signing when cross-building from Windows. That signature is required for Apple Silicon execution and is separate from Developer ID distribution signing.

```powershell
pwsh -File scripts/Publish-MacRelease.ps1
```

Each run creates a new directory under `release-macos/` containing:

- `osx-arm64/EnglishFloating.app` and `EnglishFloating-osx-arm64.tar.gz` for Apple Silicon.
- `osx-x64/EnglishFloating.app` and `EnglishFloating-osx-x64.tar.gz` for Intel.

The self-contained app includes its .NET runtime. The `.tar.gz` archives preserve executable permissions even when built on Windows. Keep the complete `.app` bundle together; copying only its app host is insufficient. Existing outputs are retained. The script stops if the selected SDK is older than 10.

To build one architecture or change the version:

```powershell
pwsh -File scripts/Publish-MacRelease.ps1 -RuntimeIdentifiers osx-arm64 -Version 0.1.1
```

## Run on a Mac

Extract the matching archive and move `EnglishFloating.app` into Applications before enabling launch at login. Open it through Finder. This test build has an ad-hoc apphost signature, but is not Developer ID signed or notarized, so macOS may require a per-app approval through Privacy & Security after the first attempt to open it. Do not disable Gatekeeper globally.

If macOS says the app "is damaged and can't be opened" (common for archives downloaded through a browser), remove the download quarantine from this one app instead:

```sh
xattr -dr com.apple.quarantine /Applications/EnglishFloating.app
```

The bundle currently uses the generic app icon. For a build copied directly as a folder instead of extracted from the archive, restore the app host's execute bit if needed:

```sh
chmod +x /Applications/EnglishFloating.app/Contents/MacOS/EnglishFloating
```

The app keeps sentence/list state in `~/.config/EnglishFloating/settings.json` (.NET's per-user ApplicationData folder on macOS) and the Gemini key in Keychain. Use Settings → Display to control overlays and launch at login. Closing Settings hides it; click the Dock icon to reopen it. Quit with Cmd+Q, Dock → Quit or “Quit EnglishFloating” in Settings. When both floating overlays are hidden, the small launcher reopens Settings.

## PTE Skills, microphone and AI command-line tools

PTE Skills stores passages, drafts and Retell Lecture recordings under `Pte/v1` next to `settings.json`. Lectures use the online speech voice and the shared audio cache. Retell levels 3–5 record the default input and need microphone permission; the bundle must contain `NSMicrophoneUsageDescription`, otherwise macOS terminates the app. The Windows speech recognition model belongs to Live Transcript, which is not ported, so learners type their transcript on macOS.

The AI page can use Claude Code or Kiro CLI. Because Finder starts apps with a minimal PATH, the app also searches `~/.local/bin`, `~/.claude/local`, `/opt/homebrew/bin` and `/usr/local/bin`. Only installed CLIs appear. The app looks for them each time the AI page or the Settings window opens, and when you press **Rescan CLIs**. A saved CLI that is missing stays saved until you choose another provider. Cached AI lookups are stored in `ai-cache`, readable only by the current user but not encrypted as on Windows.

## Mac acceptance

Verify Settings, list editing and persistence, sentence dragging and hover navigation, vocabulary selection/AI/retry/hide/delete, practice answer progression, custom/list flashcards, floating flip/rating and show/hide. Test Add with AI with both confirmation and cancellation, and select a phrase across a wide reading gap. Check that hiding both overlays leaves the launcher accessible and reopening the app preserves settings. Verify launch at login and ensure a second launch does not open duplicate widgets.

Overlays are set to join all desktop Spaces and to sit beside full-screen apps. Always-on-top behavior must be checked with normal windows, full-screen apps and multiple desktop spaces on the actual Mac. Keychain prompts and Login Items cannot be validated on Windows. Test the Intel build on Intel hardware or a matching runner as well as the Apple Silicon build.

Public distribution requires Developer ID signing, hardened runtime entitlements appropriate for .NET, and notarization on macOS. Follow [Avalonia's macOS deployment guide](https://docs.avaloniaui.net/docs/deployment/macos); building a bundle on Windows alone does not prove it launches correctly on macOS.
