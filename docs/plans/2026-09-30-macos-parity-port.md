# macOS Parity Port Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use subagent-driven-development (recommended) or executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ship `EnglishFloating.app` for Apple Silicon and Intel with the study, vocabulary, practice, flashcard, AI sentence, and display behavior of the Windows app.

**Architecture:** Add an Avalonia desktop front end that references `PteFloatingSentence.Core`; keep WPF unchanged. Mac-specific adapters provide Application Support storage, Keychain secrets, Login Items, windows, and bundle packaging. Shared `StudySentence` phrase boundaries are adopted from the Windows branch once committed.

**Tech Stack:** .NET 9, Avalonia 12.1.3, Core rules, macOS Keychain/ServiceManagement via platform adapters, self-contained `osx-arm64` and `osx-x64` publishes.

## Global Constraints

- Preserve the Windows WPF project and its behavior.
- Reuse Core list, vocabulary, review, and flashcard rules; do not fork them.
- Keep canonical sentence `Text` at single spaces; render optional word-boundary breaks as wider gaps without slash characters.
- AI suggestions require a visible confirmation step and do not mutate a list before acceptance.
- Store macOS settings in per-user Application Support and Gemini secrets in Keychain.
- A small launcher remains available when all floating overlays are hidden.
- macOS runtime acceptance, signing, and notarization require a Mac or macOS runner.

---

### Task 1: Avalonia shell and settings store

**Files:** Create `src/PteFloatingSentence.Mac/PteFloatingSentence.Mac.csproj`, `Program.cs`, `App.axaml`, `App.axaml.cs`, `Infrastructure/MacSettingsStore.cs`, `tests/PteFloatingSentence.Mac.Tests/PteFloatingSentence.Mac.Tests.csproj`, `MacSettingsStoreTests.cs`; modify `PteFloatingSentence.sln`.

**Interfaces:** `MacSettingsStore(string? filePath = null)` exposes `Task<AppSettings> LoadAsync()` and `Task SaveAsync(AppSettings settings)`. App bootstraps `ApplicationLifetime` and opens Settings and widget windows.

- [ ] Write failing store tests: loading a missing file returns `AppSettings.Default`; round-tripping a study list preserves its ID and sentence order; malformed JSON returns defaults.
- [ ] Run `dotnet test tests/PteFloatingSentence.Mac.Tests/PteFloatingSentence.Mac.Tests.csproj -c Release` and inspect expected missing-type failures.
- [ ] Implement Avalonia project and `MacSettingsStore` with `System.Text.Json`; make saves atomic with a temporary file in the same directory followed by `File.Move(..., overwrite: true)`.
- [ ] Run focused tests and `dotnet build src/PteFloatingSentence.Mac/PteFloatingSentence.Mac.csproj -c Release`; commit `feat(mac): add shell and settings persistence`.

### Task 2: Sentence widget and study list settings

**Files:** Create `SentenceWindow.axaml`, `SentenceWindow.axaml.cs`, `SettingsWindow.axaml`, `SettingsWindow.axaml.cs`, `StudyListEditor.cs`, `MacAppController.cs`; test `StudyListEditorTests.cs` and `MacAppControllerTests.cs`.

**Interfaces:** `StudyListEditor` accepts `AppSettings`, validates `StudyList` with `StudyListRules.ValidateList`, and returns a new `AppSettings`; `MacAppController` owns current settings, active windows, `MoveCurrentSentence(int direction)`, `ShowSettings()`, and `SetOverlayVisibility(...)`.

- [ ] Write failing tests for add/edit/remove list sentences, current-sentence navigation, and persistence after hiding both overlays.
- [ ] Run focused tests and verify RED.
- [ ] Build a topmost borderless draggable sentence window, hover navigation, active-list progress, a settings window with list CRUD and display preferences, and a topmost launcher for hidden overlays. Draw phrase breaks from the shared word-boundary indices, without changing canonical `Text`.
- [ ] Run tests and build; manually inspect widget on Windows as an Avalonia UI smoke test; commit `feat(mac): add sentence and list UI`.

### Task 3: Gemini and vocabulary parity

**Files:** Create `Infrastructure/GeminiVocabularyExplainer.cs`, `Infrastructure/MacKeychainApiKeyStore.cs`, `VocabularyPanel.axaml`, `VocabularyPanel.axaml.cs`, `VocabularyController.cs`; test `GeminiVocabularyExplainerTests.cs`, `VocabularyControllerTests.cs`.

**Interfaces:** Implement the existing vocabulary explanation contract (`ExplainAsync(string phrase, string sourceSentence, CancellationToken)`) and Core `VocabularyItem` state transitions. Keychain adapter exposes save/load/clear. `VocabularyController` adds a selected word or phrase, starts explanation, retries failures, hides and deletes items.

- [ ] Write failing tests for word/phrase selection, duplicate prevention via `VocabularyRules`, successful explanation, API failure, retry, and disabled vocabulary interactions.
- [ ] Run focused tests and verify RED.
- [ ] Reuse the Windows Gemini request/response contract through a portable HTTP service; keep the API key out of JSON/logs. Build selectable/highlighted vocabulary spans and explanation cards. Implement Keychain adapter behind an interface so controller tests use an in-memory secret store.
- [ ] Run tests/build and a Windows Avalonia smoke test; commit `feat(mac): add vocabulary explanations`.

### Task 4: Review practice and flashcards

**Files:** Create `PracticeWindow.axaml`, `PracticeWindow.axaml.cs`, `PracticeController.cs`, `FlashcardWindow.axaml`, `FlashcardWindow.axaml.cs`, `FlashcardController.cs`, `FlashcardsSettingsView.axaml`, `FlashcardsSettingsView.axaml.cs`; test `PracticeControllerTests.cs`, `FlashcardControllerTests.cs`.

**Interfaces:** `PracticeController` wraps `ReviewPractice.CreateProjection` and `CheckAnswer`; `FlashcardController` uses `FlashcardDeckProjection.GetDeckSummaries/GetDeckCards` and `FlashcardRules.ApplyRating/SetMarkedDone`.

- [ ] Write failing tests for masked sentence progression, incorrect answers, completed-list restart, list-derived/custom deck selection, flip/rating persistence, and unavailable vocabulary cards.
- [ ] Run focused tests and verify RED.
- [ ] Implement practice views in Settings and widget, flashcard settings CRUD, and topmost draggable flashcard with click/touch flip and rating actions.
- [ ] Run tests/build and smoke test interactions; commit `feat(mac): add practice and flashcards`.

### Task 5: AI sentence review and macOS lifecycle

**Files:** Create `AiSentenceReviewDialog.axaml`, `AiSentenceReviewDialog.axaml.cs`, `Infrastructure/GeminiSentenceAdvisor.cs`, `Infrastructure/MacLoginItemRegistration.cs`, `Infrastructure/MacSingleInstanceGuard.cs`; test `GeminiSentenceAdvisorTests.cs`, `MacLoginItemRegistrationTests.cs`.

**Interfaces:** Follow the Windows shared `StudySentence` boundary property. Advisor returns corrected canonical text and word-boundary indices; dialog accepts edits and commits only on explicit confirmation. Login adapter enables/disables launch at sign-in without reading Windows-only `LaunchAtWindowsSignIn` as the Mac setting.

- [ ] After the Windows AI schema lands, integrate it into this branch; write failing tests for correction proposal, unchanged saved state on cancel/failure, accepted boundary indices, and launch preference reconciliation.
- [ ] Run focused tests and verify RED.
- [ ] Implement Add and Add with AI, confirmation UI, Keychain-backed API access, Login Items, and one-instance behavior.
- [ ] Run tests/build and smoke test; commit `feat(mac): add AI sentence review and login lifecycle`.

### Task 6: Dual-architecture bundles and final verification

**Files:** Create `scripts/publish-macos.ps1`, `src/PteFloatingSentence.Mac/Info.plist`, update `.gitignore` and `README.md`.

**Interfaces:** Script publishes separate `osx-arm64` and `osx-x64` `EnglishFloating.app` bundles; each bundle contains `Contents/MacOS/EnglishFloating` and matching `Info.plist`.

- [ ] Verify script inputs and expected bundle paths with a read-only build plan; add a test that inspects both bundle manifests and executables after publishing.
- [ ] Publish self-contained with `UseAppHost=true`; package bundles with correct metadata and preserve executable permissions when transferred to macOS.
- [ ] Run full `dotnet test PteFloatingSentence.sln -c Release`, both publish commands, bundle inspection, and `git diff --check`; commit `build(mac): package arm64 and x64 bundles`.
- [ ] On a Mac, launch both bundles and run the acceptance list in the spec; sign/notarize only after runtime acceptance. Report this gate accurately if no Mac is available.
