# Live Transcript — Report & Manual Test List

Branch: `feature/live-transcript` (local commit only, not pushed, no PR).
Plan: `docs/plans/2026-12-03-live-meeting-transcript.md`

## What was built
Settings → nav group **MEETING** → **Live Transcript** page:
- **Record** → captures Windows system audio (loopback, default device, works with headphones) and
  shows live English text in the frame. Grey = still being recognised, white = final.
  New line when the speaker changes (Deepgram) or after a 1.2 s pause (Whisper).
- **Pause / Resume**, **Stop & save**, **Copy**, font **A− / A+**, auto-scroll with **Jump to latest**.
- **Recordings list** (right): each Stop saves a recording (default name "Meeting yyyy-MM-dd HH:mm").
  Select → view it, **Rename** (Enter or button; also works on the recording in progress),
  **Export .txt**, **Delete** (with confirm).
- **Settings** (right): Deepgram key (DPAPI-encrypted), output device, "Also capture microphone"
  (off by default) + mic device, echo warning when mic is on.
- Engine: Deepgram if a key is saved; no key / Deepgram fails to connect / connection lost after
  3 retries → switches to **offline Whisper base.en** (downloads ~140 MB once to
  `%LocalAppData%\PteFloatingSentence\whisper`).
- Recordings are saved every 10 s while recording, and on Stop. Closing Settings while recording
  stops and saves first. Files: `%AppData%\PteFloatingSentence\transcripts\*.json`.

## Files
- Core: `src/PteFloatingSentence.Core/LiveTranscript.cs` (+ `tests/.../LiveTranscriptTests.cs`, 12 tests)
- Windows: `src/PteFloatingSentence.Windows/LiveTranscript/` — `AudioCaptureService`, `DeepgramEngine`,
  `WhisperEngine` (written by Kiro CLI, reviewed), `LiveTranscriptSession`, `TranscriptRecordingStore`,
  `ITranscriptionEngine`; `LiveTranscriptPage.xaml(.cs)`; wiring in `SettingsWindow`, `SettingsPageId`.
- Packages: `NAudio.Wasapi` 3.3.0, `Whisper.net` + `Whisper.net.Runtime` 1.9.1.

## Verification done
- Build OK. Tests: Core 257/257 pass, Windows 540 pass / 1 skipped (pre-existing live TTS test).
- Kiro CLI review (`.agents/kiro-review.log`) — fixed: stereo channel drift with mic on,
  engine-switch task outliving Stop, unsynchronised `_engine/_paused/_clock`, closing Settings
  while recording could lose the last 10 s. Not fixed (low): Deepgram reconnect does not
  distinguish a revoked key from a network drop (just retries 3× then Whisper); audio during a
  long reconnect is capped at 10 s buffer.
- **Not verified**: nothing was run against real audio or a real Deepgram key — needs the manual tests below.

## Known limits
- Whisper: no speaker labels (breaks on pause), few seconds delay, energy VAD threshold fixed
  (RMS 500) — very quiet meetings may be missed.
- Device change applies on next Record; device list refreshes when the page is created (reopen Settings).
- Deepgram word times restart after a reconnect (only affects timestamps in exported .txt).

## Manual test list
Setup: run the app → open Settings → **Live Transcript**.

**A. Offline (no key)**
- [ ] A1 Key status says "No key — offline Whisper…".
- [ ] A2 Play an English YouTube video → Record. Status shows downloading model % the first time, then "Listening (offline)".
- [ ] A3 Text appears within a few seconds; new line after pauses.
- [ ] A4 Same with headphones plugged in (sound only in headphones) → still transcribes.

**B. Deepgram**
- [ ] B1 Paste key → Save key → status "Key saved…".
- [ ] B2 Record with a video of 2+ speakers (podcast/interview) → grey text updates live, turns white; lines labelled Speaker 1/2 change when the speaker changes.
- [ ] B3 Fast speaker → text keeps up (~<1 s delay).
- [ ] B4 Wrong key → Record → status says Deepgram unavailable → switches to Whisper.
- [ ] B5 Turn Wi‑Fi off during recording → "Reconnecting (1/3)…" → after retries switches to Whisper; text continues.

**C. Microphone**
- [ ] C1 Tick "Also capture microphone" → warning shows. Record with headphones, talk → lines "Room/Me"; meeting lines still "Speaker N".
- [ ] C2 Untick → only system audio next Record.

**D. Controls**
- [ ] D1 Pause → no new text; Resume → continues.
- [ ] D2 Scroll up during recording → auto-scroll stops, "Jump to latest" appears; click → back to bottom.
- [ ] D3 A−/A+ change text size and are remembered after reopening Settings.
- [ ] D4 Copy → paste in Notepad.

**E. Recordings**
- [ ] E1 Stop & save → recording appears at top of list with time, duration, line count.
- [ ] E2 Rename during recording (type name + Enter) → saved with that name on Stop.
- [ ] E3 Select a recording → its text shows; rename it → list updates.
- [ ] E4 Export .txt → file has name, date, `[hh:mm:ss] Label: text` lines.
- [ ] E5 Delete → confirm → gone (file removed from `%AppData%\PteFloatingSentence\transcripts`).
- [ ] E6 Stop with nothing recognised → message "nothing was saved", no empty item.

**F. Lifecycle**
- [ ] F1 Close Settings while recording → recording saved (reopen → in list).
- [ ] F2 Record/Stop 5× quickly → no duplicate text, no error, memory steady (Task Manager).
- [ ] F3 Kill app (Task Manager) after 30 s recording → reopen → recording exists with text up to ~10 s before kill.
- [ ] F4 Unplug headphones while recording → status shows device stopped (no crash).
