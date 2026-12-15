# EnglishFloating

A lightweight Windows desktop floating widget application designed for practicing English and PTE (Pearson Test of English) sentences, vocabulary cards, and interactive review practice modes.

## Features

- **Floating Overlay Widget**: Always-on-top, draggable, minimalist floating bar displaying target sentences and vocabulary cards.
- **Review Practice Mode**:
  - Masked input / fill-in-the-blank practice directly on the floating widget or in Settings Center.
  - Automatic focus advancement (typing or Space key).
  - Immediate visual feedback on answer correctness and progress tracking.
- **Vocabulary & Explanations**: Rich card popups with IPA, word definitions, and Vietnamese translations.
- **Settings Center**: Comprehensive management for study lists, display modes, font sizes, opacity, and practice options.

## PTE Skills and Summarize Written Text

Open **Settings → PTE Skills → Practice SWT** or **Roadmap → Stage 6 → Practice SWT**. Pick an unseen passage here to avoid reading it before the clock starts. The shortcut leaves your writing stage unchanged.

- **Guided** lets you hide examples and refer to saved notes. To bring in your own sentence, first complete **Foundation Skills → Combine** on the same passage, then select **Use Combine draft** in an empty Guided editor.
- **Timed** starts with a blank editor and a ten-minute deadline. Leaving the page does not pause it. Drafts autosave after 500 ms of inactivity and on navigation. The app checks expired drafts again on startup and when the library opens.
- **Submit** locks the answer even if it is empty. Review the source ideas and sample, then use **Retry** to compare versions. **Last attempt** reopens the most recent submission. **Unseen passage** selects another title in the same topic.

The local counter checks 5–75 words and one sentence. Abbreviations and punctuation can be ambiguous. The counter cannot assess grammar or predict a Pearson score. Drafts, submitted answers and optional feedback are stored as local JSON under `%LocalAppData%\EnglishFloating\Pte\v1`.

Practice works offline. With an AI key configured, you can opt in per answer and click **AI Review** to send the passage, source ideas and answer to the displayed provider. The experimental review can misinterpret meaning. Verify it against the passage. No microphone or meeting records are used.

## Retell Lecture

Choose **Settings → PTE Skills → Retell Lecture**, then pick a title before reading the passage. Windows speech reads the library text. Start with **Catch keywords** and **Take notes** without a microphone. In **My shorthand**, save one entry per line such as `rw = regular watering`. For **Speak from keywords** or **Guided retell**, listen first, then click **Record answer**. Try again with fewer hints.

**Start timed retell** plays the prompt once. After 10 seconds of preparation the microphone opens automatically for up to 40 seconds. Wait for **Recording**. Use **Stop and save** to finish early. Cancel or leave the page to discard an active take. A prompt exceeding 90 seconds requires a shorter passage or Guided mode.

The recorder uses Live Transcript's microphone selection, falling back to the Windows communications input if needed. It excludes system loopback. Close active Meeting and Conversation sessions first. Audio and corrected transcripts stay under `%LocalAppData%\EnglishFloating\Pte\v1\retell`. **View answer** reopens a take. **Delete recording → Confirm delete** removes its WAV and transcript.

The installed meeting Whisper model runs locally. Without it, replay and type your own transcript. **Save and compare** shows matching phrases and source ideas. Different wording may still be correct. Estimated quiet gaps are sensitive to background noise and do not measure pronunciation.

## Tech Stack

- **Framework**: .NET 9.0 / WPF (Windows Presentation Foundation)
- **Testing**: xUnit, FluentAssertions, Moq
- **Design System**: Modern dark theme with customizable transparency and borderless styling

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
