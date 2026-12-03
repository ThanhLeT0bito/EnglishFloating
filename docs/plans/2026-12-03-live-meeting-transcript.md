# Live Meeting Transcript — Plan (to completion)

Branch: `feature/live-transcript` (from `main`)

## Goal
Open the Live Transcript window → it immediately captures the meeting audio and shows English
text live, line by line. A new line starts when the speaker changes (Deepgram diarization) or
after a pause (Whisper fallback).

## Confirmed decisions
- Engines: **Deepgram streaming (main) + Whisper.net (offline fallback)**.
- Audio source default: **Windows system audio only (loopback)**. Mic is opt-in in settings.
  Loopback also works with headphones/Bluetooth (captures the stream sent to the device).
- Mic + system together → 2 channels to Deepgram (`multichannel=true`), labels
  "Speaker N" / "Room/Me"; warning when output is speakers (echo → duplicate text).
- Deepgram key stored with DPAPI via existing `ProtectedApiKeyStore` (own file name).

## Steps
1. ✅ Core: `TranscriptBuilder`, `TranscriptLine/Word/Result`, `DeepgramResponseParser` + tests.
2. Core: `LiveTranscriptSettings` (engine, source, devices, font size, opacity, topmost, auto-save)
   in `AppSettings` + normalization + tests. Deepgram URL builder (query params) + tests.
3. Windows `AudioCaptureService`: `WasapiLoopbackCapture` (chosen/default render device) and
   optional `WasapiCapture` (mic); convert float/any format → 16 kHz mono PCM16 per source;
   device list + plug/unplug notifications. Package: `NAudio.Wasapi`.
4. `DeepgramEngine`: `ClientWebSocket` to `wss://api.deepgram.com/v1/listen`
   (`model=nova-3, language=en, encoding=linear16, sample_rate=16000, channels=1|2,
   multichannel, diarize, interim_results, smart_format, punctuate, endpointing=300`);
   interleave 2 sources when mic on; KeepAlive every 5 s when silent; reconnect with backoff;
   `CloseStream` on stop.
5. `WhisperEngine`: Whisper.net + model download on first use (progress shown); energy VAD,
   chunks of speech ≤ 8 s per source, `IsFinal` per chunk.
6. Engine selection: Deepgram if key set; else / on repeated connection failure → Whisper
   (per decision D4). Status bar shows active engine.
7. `LiveTranscriptWindow` (WPF, dark, topmost, resizable, remembers position):
   - starts listening on open; status: Listening / Reconnecting / Offline (Whisper) / Paused / Error
   - list of lines `Label: text`, partial line grey, final white, speaker colours
   - auto-scroll; pauses when user scrolls up; "Jump to latest"
   - Pause/Resume, Clear, Copy all, Save .txt, font size +/-, opacity
   - single instance; closing stops capture
8. Entry points: launcher right-click menu "Live Transcript", tray/hotkey per decision D1;
   Settings page "Live Transcript" (key, test key, engine, source, devices, Whisper model, auto-save).
9. Auto-save transcripts per decision D3.
10. Full build + all tests, publish release build, write report + manual test list.

## Lifecycle / leak checks (must do)
- Capture `DataAvailable` / `RecordingStopped` `+=` → `-=` + `Dispose()` on stop and window `Closed`.
- `MMDeviceEnumerator` notification client unregistered on stop.
- WebSocket send/receive loops share a `CancellationTokenSource` cancelled on stop; socket disposed in `finally`.
- KeepAlive / auto-save timers stopped & disposed on stop.
- Window unsubscribes from engine events on `Closed`; single-instance guard → no duplicate capture.
- Whisper processor/factory disposed on stop.

## Decisions (user, 2026-12-03)
- D1 UI lives **inside the Settings window as its own page "Live Transcript"** (nav item),
  not a separate floating window. Live words scroll in a frame on that page.
- D2 Whisper model **base.en**, downloaded on first use.
- D3 **Recordings library**: Record → live words run in the frame; Stop → recording saved to
  a list. User can rename, open/view, copy, export .txt, delete. Default name = date/time.
  Stored as JSON under %AppData%\PteFloatingSentence\transcripts, flushed periodically while
  recording so a crash does not lose text.
- D4 **Auto-switch to Whisper** when no key / Deepgram fails; back to Deepgram when it recovers.
- Child tasks may be delegated to Kiro CLI; main session reviews and integrates.

Steps 7–9 above are replaced by: `LiveTranscriptPage` (UserControl in Settings) with
Record/Stop/Pause, live frame, recordings list (rename/open/copy/export/delete), and a
settings expander (key, source, devices, font size).
