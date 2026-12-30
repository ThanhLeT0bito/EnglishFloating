---
name: cross-platform-feature
description: Use for every feature, user-facing UI change, setting, AI behavior change or bug fix in EnglishFloating, so that both the Windows (WPF) and macOS (Avalonia) apps are handled in the same branch. Triggers on "làm feature", "thêm tính năng", "sửa UI", "thêm setting", "add a feature", "implement", even when only one platform is mentioned.
---

# Build features for Windows and macOS together

A feature is done when both apps have it, or when the user has agreed that one of them will not.
If the user explicitly limits the task to one platform, follow that and name the gap in the report.

## Where code goes

| Code | Location |
| --- | --- |
| Rules, models, prompts, scoring with no UI or OS dependency | `src/PteFloatingSentence.Core/` |
| Windows UI and OS services | `src/PteFloatingSentence.Windows/` (`*.xaml` + `*.xaml.cs`, `Infrastructure/`) |
| macOS UI and OS services | `src/PteFloatingSentence.Mac/` (UI built in C#, no XAML pages; `Infrastructure/`) |
| UI-free sessions and services already in the Windows project | Linked into `PteFloatingSentence.Mac.csproj` as `<Compile Include="../PteFloatingSentence.Windows/…" Link="Shared/…" />` |

- Put new shared logic in Core. Never copy a class into the Mac project just to make it compile.
- A linked file is Mac code too: it must not use WPF, DPAPI, NAudio playback/capture, the registry or Win32.
  When it starts to need a new type, link that type's file as well, or the Mac build breaks with CS0246.
- OS features (secrets, audio, microphone, startup, CLI processes) sit behind an interface or a class
  with one implementation per platform, e.g. DPAPI on Windows and Keychain on macOS.

## Steps

1. **Check both sides first.** Find the matching page on each platform and note differences that already exist.
   As of the macOS merge, Live Transcript and Conversation exist only on Windows, and Retell on macOS uses
   a typed transcript. Check the code, since this list can go out of date.
2. **Decide what macOS gets.** If the feature needs an API that has no reasonable macOS equivalent (or the reverse),
   tell the user what would differ and ask before leaving it out.
3. **Write shared logic and its Core tests**, then both UIs. Keep labels, page order, defaults and
   validation messages the same. Follow the native style of each app for layout.
4. **Wire both apps**: `App.xaml.cs` and `App.axaml.cs`, both `SettingsWindow`s, and `SettingsPageId` for a new page.
   New `AppSettings` fields must load, normalize and save in both settings stores, with old settings files still valid.
5. **Test both**: `tests/PteFloatingSentence.Windows.Tests` and `tests/PteFloatingSentence.Mac.Tests`
   (Avalonia.Headless). Use fakes: no real keys, user data, microphone or AI calls.
6. **Update `docs/guide/`** as `AGENTS.md` requires, and mention any platform difference there.
   Update `docs/macos-release.md` and `scripts/Publish-MacRelease.ps1` when permissions or packaging change.

## Verify

The solution compiles on either OS; `EnableWindowsTargeting` allows the WPF projects to build on a Mac:

```bash
dotnet build PteFloatingSentence.sln -p:EnableWindowsTargeting=true
dotnet test tests/PteFloatingSentence.Core.Tests --no-build
dotnet test tests/PteFloatingSentence.Mac.Tests --no-build
```

On a machine without the .NET 9 runtime, set `DOTNET_ROLL_FORWARD=Major`.
Windows tests run only on Windows. On a Mac, compile them and say they were not run.

## Report

Give the status of each platform separately: what was built, what was tested, what was not, and any
difference in behavior. Never write "done" for a platform that was only compiled.
