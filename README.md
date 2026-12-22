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

## AI providers

Open **Settings > AI** and save changes. **Single Provider** keeps the existing provider and keys. Gemini, Groq and Claude API use app keys. Claude Code CLI and Kiro CLI inherit their local credentials and endpoint. Check the CLI account and plan first. Detecting the executable does not verify login.

**Hybrid** starts with Balanced. Writing generation and checking also apply to PTE Writing. Live Transcript and Conversation keep the Single Provider selection. Each feature has a provider and model. Editing a row selects Custom. Changing modes preserves both configurations. Presets choose these routes.

| Feature | Balanced | Economy | Subscription First | Quality First |
| --- | --- | --- | --- | --- |
| Vocabulary explanation, translation, grading and sentence splitting | Groq GPT-OSS 120B | Groq GPT-OSS 120B | Kiro Haiku | Claude API Haiku |
| Sentence phrasing | Claude API Haiku | Groq GPT-OSS 120B | Kiro Haiku | Claude API Haiku |
| Grammar lesson and writing check | Claude CLI Sonnet | Groq GPT-OSS 120B | Claude CLI Sonnet | Claude API Sonnet |
| Writing generation | Kiro Sonnet | Groq GPT-OSS 120B | Kiro Sonnet | Claude API Sonnet |
| Deep Analysis | Claude CLI Opus | Groq GPT-OSS 120B | Claude CLI Opus | Claude API Sonnet |

- After a writing check, press **Deep Analysis** for a separate request about the reviewed answer. This works in both Writing views. The app never starts this analysis automatically.
- Claude Code starts a fresh process per request with session persistence disabled. In Single Provider, leave its model field blank for the CLI default. Hybrid uses Claude CLI aliases, which your CLI settings may map to different models.
- Kiro requires ACP v3 with untrusted workspace support. It starts on demand, opens a new session per request and releases the process after ten idle minutes. When Kiro is selected for writing generation, opening the idle Writing page prepares an empty session in the background without submitting an exercise. Closing a session does not guarantee deletion of CLI history.
- Hybrid fallback is off by default. Enabling it allows one additional provider, Kiro Haiku or Claude CLI Haiku. The separate Groq option permits Groq API as the first fallback when the primary provider is different. Cancellation stops the operation.
- Vocabulary explanations, translations, sentence splitting, phrasing and lessons use a cache of up to 256 Windows-encrypted entries for up to 30 days in `%LOCALAPPDATA%\PteFloatingSentence\CliCache`. Clear these files after changing the CLI account or default model. The existing grammar library also saves lessons. Refresh requests a new lesson. Grading, writing generation and deep analysis bypass this cache.
- **AI Usage** reports requests, cache hits, reported tokens, latest results by feature and partial USD estimates for the current app session. A provider request can include HTTP retries. Estimates use [Groq GPT-OSS 120B](https://console.groq.com/docs/model/openai/gpt-oss-120b) and [Claude API](https://platform.claude.com/docs/en/about-claude/pricing) standard rates checked on 2026-12-16. Models without a known rate, CLI quota and plan discounts are excluded.
- Optional live tests consume quota. Set `PTE_LIVE_CLI=1` and run `dotnet test tests/PteFloatingSentence.Windows.Tests --filter FullyQualifiedName~CliIntegrationTests` to test both CLIs. Set `PTE_BENCHMARK=1` and filter on `KiroBenchmark` for a separate one-request language sample.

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
