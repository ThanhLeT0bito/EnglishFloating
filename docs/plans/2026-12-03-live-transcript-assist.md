# Live Transcript Assist + Voice Conversation — Plan

Worktree: `C:\Dev\PteFloatingSentence\.worktrees\live-transcript-assist`
Branch: `feature/live-transcript-assist` (from `feature/live-transcript`). Local commits only, no push, no PR.

## A. Transcript assist (Live Transcript page)
1. Lines become selectable: each line's text is a read-only borderless TextBox (selection + double-click selects a word).
2. **Double-click a word** or **select text + "Explain"** → assist panel under the frame:
   IPA, meaning EN, meaning VI, example, note on idiom/phrasal verb; buttons 🔊 (Edge TTS), **+ Flashcard**.
3. **Vietnamese subtitles** checkbox: final lines are translated in batches (every ~3 s, only new lines),
   shown under each line in muted colour; cached per line.
4. **+ Flashcard** → adds to custom deck "Meeting words" (created if missing) in the Settings draft;
   status tells the user to press Save changes (same as Flashcards page behaviour).
5. **Summary** button for a selected recording → AI: summary EN + VI, action items, decisions;
   shown in assist panel, copyable; saved into the recording JSON (`Summary` field).

AI: new `AiTranscriptAssistant` (Infrastructure) on the app's `IJsonLlmClient` (Gemini/Groq/Claude switch).
SettingsWindow gets optional `IJsonLlmClient aiClient` from App and passes it to the pages.

## B. Voice conversation (new page "Conversation", nav group MEETING)
Realistic design:
- **Scenario** box (e.g. "Job interview for a .NET developer", "Daily standup") + level (B1/B2/C1) + voice from TTS settings.
- **Push-to-talk** (button or Space): mic → same STT engine (Deepgram if key, else Whisper), live words shown.
  Push-to-talk (not open mic) so the AI's voice from the speakers is never re-transcribed.
- Release/Stop talk → text sent to AI with the last 12 turns → JSON `{ reply, betterWay, note }`.
  AI reply shown as a chat bubble and **read aloud** (Edge TTS); "better way to say it" shown under the user's bubble.
- Type box as an alternative to speaking. Replay 🔊 on any AI bubble. "New conversation".
- **Saved**: every turn saved to `%AppData%\PteFloatingSentence\conversations\{id}.json`; list on the right
  (open, rename, export .txt, delete) — same pattern as recordings. Audio of the user's voice is not stored (text only).
- Capture: `LiveTranscriptOptions` gets `IncludeSystemAudio` (default true) so Conversation can capture mic only.

## Lifecycle
- Pages own sessions; SettingsWindow `OnClosing` awaits both pages' shutdown; all `+=` have `-=`;
  AI calls use a page-level CancellationTokenSource cancelled on shutdown; translation timer stopped on stop/close;
  audio player disposed on shutdown.

## Steps
1. Core: models (`TranscriptExplanation`, `MeetingSummary`, `ConversationTurn/Record`, rules) + tests.
2. Infrastructure: `AiTranscriptAssistant` (explain, translate batch, summarize, converse) + JSON parsing tests.
3. Live Transcript page: selectable lines, assist panel, VI subtitles, flashcard, summary.
4. Conversation page + store + nav + wiring in SettingsWindow/App.
5. Build, all tests, Kiro review, fix.
6. Report `docs/reports/2026-12-03-live-transcript-assist-report.md` with manual test list; local commit.
