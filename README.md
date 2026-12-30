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
  - Review: practice score per criterion, a tense guide part by part, sentence-by-sentence corrections and a model answer.
  - Easy and Email scores are capped at 50 outside the form range. Essay follows the points in Pearson's [PTE Academic score guide](https://www.pearsonpte.com/score-guide): Content 6, Structure 6, Linguistic range 6, Form 2, Grammar 2, Vocabulary 2, Spelling 2. Form is 2 for 200–300 words, 1 for 120–199 or 301–380. The essay scores 0 outside 120–380 words, in capital letters only, without punctuation, or when Content is 0. The AI judges the other criteria, so this is a practice score, not a predicted PTE score. Essays checked before this change keep their old score.
  - Every attempt is saved per situation in `writing-essays.json`. "History" shows the score trend and repeated mistakes, and "Write again" writes the same situation again.
  - Mistakes go to the writing notebook, and roadmap stage 6 uses these situations.
- **Settings Center**: Comprehensive management for study lists, overlays, voice, the pen button and practice options.

## Daily practice on Windows and macOS (Preview)

- **Daily Plan** opens from the floating sentence menu or Settings. Choose 5, 10, 20 or 30 minutes and select **Start**. Times are estimates. The plan draws on saved cards, writing mistakes and the active list. With no eligible tasks, try the built-in sample.
- **Flashcards → Review today** shows due cards first, then up to three unscheduled cards. Again repeats once, Hard schedules tomorrow and Remembered advances through 1, 3, 7, 14 and 30 days. Done cards stay out of scheduled practice. Use **Save changes** in Flashcards before switching to Daily Plan or closing Settings.
- **Practise mistakes** opens from Writing → My mistakes on Windows or Review → Writing Mistakes on macOS. Correct a sentence and try another one. Open responses are for self-comparison. Optional AI generation uses your Writing provider.
- **Daily Plan** saves completed activities locally. Pause and resume at the current activity. Unsubmitted text is discarded. An unfinished session from another day is replaced only when you start a new one. Listening uses the app's existing voice service when audio is not cached. **Text hints** works offline.

**English Reflex (Preview)** is a separate three-prompt exercise under Daily Plan. Say your reply aloud or type it, then choose **Compare** for a short answer and a more polite version. **Listen** plays the polite example through the existing voice service. Try saying it again without reading. The Compare step does not record your voice, send your draft to AI or store your reply. **Back to Daily Plan** keeps your previous session in place.

**Guided Shadowing (Preview)** opens from **English Reflex → Compare → Shadowing**. Repeat each phrase at your usual speed or choose **Slow 0.8×**. Use **Full sentence → Hide text** to practise from memory. **Back to comparison** restores the typed reply. Recording and pronunciation scoring are optional.

### Record and score pronunciation (Preview)

1. In **Daily Plan → English Reflex → Compare → Shadowing**, select a phrase or the full sentence. **Record** opens the microphone. Allow microphone access on first use. Windows uses the Live Transcript microphone selection and macOS uses the default input. End any active Meeting or Conversation in the Windows app first.
2. Choose **Stop** or wait up to 20 seconds. **Play mine** plays the take locally without a key. **Record again** replaces it after a successful recording. **Cancel** during recording keeps the previous take. **Delete take**, changing the phrase or leaving practice discards the local recording. Playback uses a temporary WAV file. Saved scores stay in **Score history**.
3. For optional US English scoring, open **Azure setup**. Find your Speech resource in the [Azure portal](https://portal.azure.com/). Under Keys and Endpoint, for an endpoint like `https://my-speech.cognitiveservices.azure.com/`, enter `my-speech` as **Resource name** and paste the **Speech key**. **Save** protects both fields with Windows DPAPI or macOS Keychain. **Clear** removes the local credentials. See the [bilingual setup guide](docs/guide/index.html#api-keys-Azure).
4. **Score pronunciation → Send to Azure** sends this take and the reference text to [Microsoft Azure Speech](https://learn.microsoft.com/en-us/azure/ai-services/speech-service/rest-speech-to-text-short) for assessment. [Azure charges](https://azure.microsoft.com/en-us/pricing/details/cognitive-services/speech-services/) may apply. Cancelling after sending cannot retract an upload.
5. Review your overall practice score out of 100, accuracy, fluency, completeness and individual words. **Hide text** hides word details until you choose **Show text**. These estimates are for practice and do not predict an exam result.

### Score history and word practice (Preview)

1. In **Shadowing**, choose **Show text** if needed, then **Score history**. Each page shows up to five takes, newest first. Compare the date, reference and four scores with **Older** and **Newer**. The average includes all retained takes.
2. Choose **Weak words** to see which words to revisit. A reference word counts once per take if Azure marks it mispronounced or its accuracy is below 70. Missed and added words are excluded. Words with the most errors come first, with the most recent error breaking ties.
3. Choose a button such as **Practice clarify**. This discards the current recording. Use **Listen** or **Slow 0.8×**, record the word and optionally score it. **Back to Shadowing** returns to the original phrase or sentence.
4. The app keeps the latest 100 successfully scored takes in `shadowing-history.json` beside settings on this device. Rescoring a take replaces its entry. History contains the reference, time, scores, weak words and a take ID. It excludes audio, drafts and credentials. **Clear history → Confirm clear** deletes the saved results and word counts. Your current recording and Azure setup stay in place.

## PTE Skills and Summarize Written Text

Open **Settings → PTE Skills → Practice SWT** or **Roadmap → Stage 6 → Practice SWT**. Pick an unseen passage here to avoid reading it before the clock starts. The shortcut leaves your writing stage unchanged.

- **Guided** lets you hide examples and refer to saved notes. To bring in your own sentence, first complete **Foundation Skills → Combine** on the same passage, then select **Use Combine draft** in an empty Guided editor.
- **Timed** starts with a blank editor and a ten-minute deadline. Leaving the page does not pause it. Drafts autosave after 500 ms of inactivity and on navigation. The app checks expired drafts again on startup and when the library opens.
- **Submit** locks the answer even if it is empty. Review the source ideas and sample, then use **Retry** to compare versions. **Last attempt** reopens the most recent submission. **Unseen passage** selects another title in the same topic.

The local counter checks 5–75 words and one sentence. Abbreviations and punctuation can be ambiguous. The counter cannot assess grammar or predict a Pearson score. Drafts, submitted answers and optional feedback are stored as local JSON under `%LocalAppData%\EnglishFloating\Pte\v1`.

Practice works offline. With an AI provider configured, you can opt in per answer and click **AI Review** to send the passage, source ideas and answer to the displayed provider. In Hybrid mode generation and review follow the Writing routes, including configured fallbacks. The experimental review can misinterpret meaning. Verify it against the passage. No microphone or meeting records are used.

## Retell Lecture

Choose **Settings → PTE Skills → Retell Lecture**, then pick a title before reading the passage. Windows speech reads the library text. Start with **Catch keywords** and **Take notes** without a microphone. In **My shorthand**, save one entry per line such as `rw = regular watering`. For **Speak from keywords** or **Guided retell**, listen first, then click **Record answer**. Try again with fewer hints.

**Start timed retell** plays the prompt once. After 10 seconds of preparation the microphone opens automatically for up to 40 seconds. Wait for **Recording**. Use **Stop and save** to finish early. Cancel or leave the page to discard an active take. A prompt exceeding 90 seconds requires a shorter passage or Guided mode.

The recorder uses Live Transcript's microphone selection, falling back to the Windows communications input if needed. It excludes system loopback. Close active Meeting and Conversation sessions first. Audio and corrected transcripts stay under `%LocalAppData%\EnglishFloating\Pte\v1\retell`. **View answer** reopens a take. **Delete recording → Confirm delete** removes its WAV and transcript.

The installed meeting Whisper model runs locally. Without it, replay and type your own transcript. **Save and compare** shows matching phrases and source ideas. Different wording may still be correct. Estimated quiet gaps are sensitive to background noise and do not measure pronunciation.
## AI providers

Open **Settings > AI** and save changes. **Single Provider** keeps the existing provider and keys. Gemini, Groq and Claude API use app keys. Claude Code CLI uses your local Claude login. Kiro CLI keeps its configured credentials and endpoint. Check the CLI account and plan first. Single Provider and Hybrid show Claude Code CLI and Kiro CLI only when their executables are found in the standard install folders or on PATH. Use **Rescan CLIs** after installing a CLI. Missing selections stay saved until you choose another provider. Detection does not verify login.

**Hybrid** starts with Balanced. Writing generation and checking also apply to PTE Writing. Live Transcript and Conversation keep the Single Provider selection. Each feature has a provider and model. Editing a row selects Custom. Changing modes preserves both configurations. Presets choose these routes.

| Feature | Balanced | Economy | Subscription First | Quality First |
| --- | --- | --- | --- | --- |
| Vocabulary explanation, translation, grading and sentence splitting | Groq GPT-OSS 120B | Groq GPT-OSS 120B | Kiro Haiku | Claude API Haiku |
| Sentence phrasing | Claude API Haiku | Groq GPT-OSS 120B | Kiro Haiku | Claude API Haiku |
| Grammar lesson and writing check | Claude CLI Sonnet | Groq GPT-OSS 120B | Claude CLI Sonnet | Claude API Sonnet |
| Writing generation | Kiro Sonnet | Groq GPT-OSS 120B | Kiro Sonnet | Claude API Sonnet |
| Deep Analysis | Claude CLI Opus | Groq GPT-OSS 120B | Claude CLI Opus | Claude API Sonnet |

- After a writing check, press **Deep Analysis** for a separate request about the reviewed answer. This works in both Writing views. The app never starts this analysis automatically.
- Sign in once with `claude auth login` and launch EnglishFloating normally. Both Single Provider and Hybrid use the local Claude Code account and quota. Each request starts a separate process without session persistence, shell gateway overrides, or user and project settings files. If the model field is blank, Single Provider uses the CLI default. Hybrid passes the selected model alias directly.
- Kiro requires ACP v3 with untrusted workspace support. It starts on demand, opens a new session per request and releases the process after ten idle minutes. When Kiro is selected for writing generation, opening the idle Writing page prepares an empty session in the background without submitting an exercise. Closing a session does not guarantee deletion of CLI history.
- Hybrid fallback is off by default. Enabling it allows one additional provider, Kiro Haiku or Claude CLI Haiku. The separate Groq option permits Groq API as the first fallback when the primary provider is different. Cancellation stops the operation.
- Vocabulary explanations, translations, sentence splitting, phrasing and lessons use a cache of up to 256 Windows-encrypted entries for up to 30 days in `%LOCALAPPDATA%\PteFloatingSentence\CliCache`. Clear these files after changing the CLI account or default model. The existing grammar library also saves lessons. Refresh requests a new lesson. Grading, writing generation and deep analysis bypass this cache.
- **AI Usage** reports requests, cache hits, reported tokens, latest results by feature and partial USD estimates for the current app session. A provider request can include HTTP retries. Estimates use [Groq GPT-OSS 120B](https://console.groq.com/docs/model/openai/gpt-oss-120b) and [Claude API](https://platform.claude.com/docs/en/about-claude/pricing) standard rates checked on 2026-12-16. Models without a known rate, CLI quota and plan discounts are excluded.
- Optional live tests consume quota. Set `PTE_LIVE_CLI=1` and run `dotnet test tests/PteFloatingSentence.Windows.Tests --filter FullyQualifiedName~CliIntegrationTests` to test both CLIs. Set `PTE_BENCHMARK=1` and filter on `KiroBenchmark` for a separate one-request language sample.

## Tech Stack

- **Framework**: .NET 9.0, WPF on Windows, Avalonia on macOS
- **Testing**: MSTest
- **Design System**: Modern dark theme with customizable transparency and borderless styling

## Interactive Guide (VI / EN)

Open [docs/guide/index.html](docs/guide/index.html) in any browser for an offline, bilingual (Vietnamese & English) interactive walkthrough — including a 3-step beginner tour, API key setup instructions, and interactive feature simulations.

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
