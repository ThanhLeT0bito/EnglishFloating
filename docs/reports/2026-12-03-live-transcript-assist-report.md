# Live Transcript Assist + Voice Conversation — Report & Manual Tests

Worktree `.worktrees/live-transcript-assist`, branch `feature/live-transcript-assist`
(based on `feature/live-transcript`). Local commits only — not pushed, no PR.
Plan: `docs/plans/2026-12-03-live-transcript-assist.md`

## What was built
### Live Transcript page (additions)
- Transcript text is selectable. **Double-click a word** → AI explanation panel under the frame:
  word + IPA, meaning **EN** and **VI**, example, note for idioms/phrasal verbs/jargon.
  **Select several words + "Explain selection"** does the same for a phrase.
- Panel buttons: **🔊 Listen** (Edge TTS, your Display voice/speed), **+ Flashcard**, Copy, Close.
- **+ Flashcard** adds the card to the custom deck **"Meeting words"** (created automatically),
  example = the meeting sentence. Like the Flashcards page, it is kept when you press **Save changes**.
- **Vietnamese subtitles** checkbox: final lines get a Vietnamese line under them (batched, 12 lines per AI call);
  works live and when viewing a saved recording.
- **Summarise** (select a saved recording): summary EN + VI, action items, decisions. Saved into
  the recording, so the second click is instant.

### Conversation page (new, Settings → MEETING → Conversation)
- Scenario (free text) + level B1/B2/C1 → **Start conversation**: the AI opens the role-play and reads it aloud.
- **🎤 Hold to talk** (or Space): your speech shows live in grey; release → sent to the AI.
  Push-to-talk on purpose so the AI's voice from the speakers is never transcribed as yours.
- AI reply appears as a bubble and is **read aloud**; under your bubble: **Better:** (more natural way to say it)
  and **Tip:** (short grammar/word tip). 🔊 replays any AI bubble. You can also type + Enter.
- Every turn is saved; list on the right (open, export .txt, delete). Only text is saved, no audio.
- Speech engine = same as Live Transcript (Deepgram key if set, else offline Whisper), mic only,
  using the mic chosen on the Live Transcript page.
- AI = the provider chosen on the AI page (Gemini/Groq/Claude).

## Who did what
- Main session: plan, Core models/rules, `AiTranscriptAssistant`, transcript assist UI, flashcard/summary,
  session changes (mic-only, push-to-talk helpers), wiring, fixes.
- Kiro CLI: wrote `ConversationPage.xaml(.cs)` from a brief (`.agents/kiro-conversation-task.md`), and reviewed all new code
  (`.agents/kiro-review2.log`).
- Fixed from the review: a closing-window crash path, untracked TTS task faults, a stopped conversation still reading
  recognised text, a wrong delete guard, translation loop/AI token surviving page shutdown.
  Also found myself: a scripted edit had put the page-shutdown cleanup into the Stop/Record-failure paths
  (Stop would have killed explain/audio) — removed.
- Not fixed (low): Deepgram→Whisper switch task can in a tiny window start after Stop (engine is still
  disposed by Stop in practice); `FlushAudio` allocates 32 KB on the UI thread per utterance.

## Verification
- Build OK. Tests: Core 261/261, Windows 545 pass / 1 skipped (pre-existing live TTS test). New tests:
  JSON parsing of all AI answers, conversation rules, record text export.
- **Not run in the real app** (no mic/audio/AI calls were exercised) — use the checklist below.

## Known limits
- Explain/translate/summary/conversation need an AI key (AI page). Each explain/translate batch = 1 AI call.
- Whisper fallback in Conversation is slower (2–5 s after you release).
- Summary of very long meetings uses the last ~60k characters.
- Flashcard is only stored after **Save changes** (same rule as the Flashcards page).

## Manual test list
**Live Transcript – assist** (Record a YouTube talk, or open a saved recording)
- [ ] A1 Double-click a word → panel shows IPA, EN, VI, example within a few seconds.
- [ ] A2 Select "circle back" / a phrasal verb → Explain selection → Note explains the idiom.
- [ ] A3 🔊 Listen plays the word + example in your voice setting.
- [ ] A4 + Flashcard → status says added to "Meeting words"; Save changes → Flashcards page shows the deck/card.
- [ ] A5 Add the same word again → "already exists" message.
- [ ] A6 Tick Vietnamese subtitles while recording → VI lines appear under final lines; untick → hidden.
- [ ] A7 Open a saved recording with VI ticked → old lines get translated batch by batch.
- [ ] A8 Select a saved recording → Summarise → EN/VI summary, action items, decisions; click again → instant.
- [ ] A9 No AI key → buttons say "Set up an AI key on the AI page first."

**Conversation**
- [ ] B1 Scenario "Job interview for a .NET developer", B2 → Start → AI greets you aloud.
- [ ] B2 Hold to talk, say a sentence with a small mistake, release → your bubble, then Better/Tip, AI answers aloud.
- [ ] B3 Space key works as push-to-talk (when not typing in a box).
- [ ] B4 Release without speaking → "Didn't catch that — try again."
- [ ] B5 Talk while the AI is speaking → AI audio stops, your speech is recognised (not the AI's).
- [ ] B6 Type a message + Enter → same flow.
- [ ] B7 🔊 on an older AI bubble replays it.
- [ ] B8 End → conversation in the list; Export .txt shows You/AI/Better/Note lines; Delete works.
- [ ] B9 Close Settings during a conversation → reopen → conversation saved.
- [ ] B10 Without Deepgram key (Whisper) → still works, slower.
- [ ] B11 Start/End 5× → no duplicate bubbles, no errors.
