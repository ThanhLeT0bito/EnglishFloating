# EnglishFloating

A desktop floating widget for practicing English and PTE sentences, vocabulary, and review exercises. Windows uses WPF; macOS uses Avalonia and shares the same study rules.

## Features

- **Floating Overlay Widget**: Always-on-top, draggable, minimalist floating bar displaying target sentences and vocabulary cards.
- **Review Practice Mode**:
  - Masked input / fill-in-the-blank practice directly on the floating widget or in Settings Center.
  - Automatic focus advancement (typing or Space key).
  - Immediate visual feedback on answer correctness and progress tracking.
- **Vocabulary & Explanations**: English meaning, example, and IPA for saved words and phrases.
- **Add with AI**: Gemini proposes spelling corrections and reading groups for review before adding. Reading groups appear as wider spaces in the floating sentence.
- **PTE Writing**: pick a topic and a level, and the AI writes a situation to write about.
  - Easy: a short paragraph (40–80 words) focused on grammar and tense. Medium: Write Email (80–120 words, 9 min). Hard: Write Essay (200–300 words, 20 min).
  - Tip 0/3 button (Ctrl+H), live word counter, optional countdown.
  - Review: practice score per criterion (capped at 50 outside the word range), a tense guide part by part, sentence-by-sentence corrections and a model answer.
  - Every attempt is saved per situation in `writing-essays.json`. "Bài đã làm" shows the score trend and repeated mistakes, and "Viết lại" writes the same situation again.
  - Mistakes go to the writing notebook, and roadmap stage 6 uses these situations.
- **Settings Center**: Comprehensive management for study lists, display modes, font sizes, opacity, and practice options.

## Tech Stack

- **Framework**: .NET 9.0, WPF on Windows, Avalonia on macOS
- **Testing**: MSTest
- **Design System**: Modern dark theme with customizable transparency and borderless styling

## Getting Started

### Prerequisites

- Windows 10/11
- [.NET 9.0 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)

### Build & Run

```powershell
# Restore dependencies and build the Windows edition
dotnet build src/PteFloatingSentence.Windows

# Run unit tests
dotnet test

# Launch the application
dotnet run --project src/PteFloatingSentence.Windows
```

### macOS development builds

Run `pwsh -File scripts/Publish-MacRelease.ps1` with .NET SDK 10 and PowerShell 7.4 or newer. This creates separate self-contained `.app` archives for Apple Silicon and Intel. See [macOS test build instructions](docs/macos-release.md). Cross-built bundles still need runtime acceptance on a Mac before public distribution.

For development on a Mac, use `dotnet run --project src/PteFloatingSentence.Mac`.
