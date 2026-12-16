# EnglishFloating

A lightweight Windows desktop floating widget application designed for practicing English and PTE (Pearson Test of English) sentences, vocabulary cards, and interactive review practice modes.

## Features

- **Floating Overlay Widget**: Always-on-top, draggable, minimalist floating bar displaying target sentences and vocabulary cards.
- **Review Practice Mode**:
  - Masked input / fill-in-the-blank practice directly on the floating widget or in Settings Center.
  - Automatic focus advancement (typing or Space key).
  - Immediate visual feedback on answer correctness and progress tracking.
- **Vocabulary & Explanations**: Rich card popups with IPA, word definitions, and Vietnamese translations.
- **PTE Writing**: pick a topic and a level, and the AI writes a situation to write about.
  - Easy: a short paragraph (40–80 words) focused on grammar and tense. Medium: Write Email (80–120 words, 9 min). Hard: Write Essay (200–300 words, 20 min).
  - Tip 0/3 button (Ctrl+H), live word counter, optional countdown.
  - Review: practice score per criterion (capped at 50 outside the word range), a tense guide part by part, sentence-by-sentence corrections and a model answer.
  - Every attempt is saved per situation in `writing-essays.json`. "Bài đã làm" shows the score trend and repeated mistakes, and "Viết lại" writes the same situation again.
  - Mistakes go to the writing notebook, and roadmap stage 6 uses these situations.
- **Settings Center**: Comprehensive management for study lists, display modes, font sizes, opacity, and practice options.

## Tech Stack

- **Framework**: .NET 9.0 / WPF (Windows Presentation Foundation)
- **Testing**: xUnit, FluentAssertions, Moq
- **Design System**: Modern dark theme with customizable transparency and borderless styling

## Interactive Guide (VI / EN)

Open [docs/guide/index.html](docs/guide/index.html) in any browser for an offline, bilingual (Vietnamese & English) interactive walkthrough — including a 3-step beginner tour, API key setup instructions, and interactive feature simulations.

## Getting Started

### Prerequisites

- Windows 10/11
- [.NET 9.0 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)

### Build & Run

```powershell
# Restore dependencies and build
dotnet build

# Run unit tests
dotnet test

# Launch the application
dotnet run --project src/PteFloatingSentence.Windows
```
