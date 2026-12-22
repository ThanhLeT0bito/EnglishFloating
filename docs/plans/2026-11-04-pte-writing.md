# PTE Writing Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use subagent-driven-development (recommended) or executing-plans to implement this plan task-by-task. Steps use checkbox (- [ ]) syntax for tracking.

**Goal:** A PTE Writing page in Settings. The learner picks a topic and a level (Easy short paragraph, Medium email,
Hard essay), writes about an AI-generated situation with optional Tip 0/3 help, and gets a review with criteria
scores, a tense guide, sentence corrections and a model answer. Every attempt is saved under its situation and can be
written again, and a "Bài đã làm" list shows the progress. Roadmap stage 6 becomes available.
Design: docs/specs/2026-11-04-pte-writing-design.md.

**Architecture:** Core owns the models and all rules: word counting, ranges, weights, the form cap, trends, repeated
mistakes, limits and roadmap progress. It stays pure and unit-tested. Windows owns the JSON store, the AI coach over the
existing `IJsonLlmClient`, a UI-free `PteWritingSession` state machine, presentation helpers and the WPF page hosted in
`SettingsWindow`.

**Tech Stack:** .NET 9, WPF, MSTest in Core.Tests; MSTest/xUnit + FluentAssertions in Windows.Tests (match the file
you add to). No new NuGet package.

## Global Constraints

- Branch `feature/pte-writing` from `main`. Do not touch the `.worktrees` folders.
- All three AI providers must work: only use `IJsonLlmClient.GenerateJsonWithInfoAsync` with a Gemini-style schema.
- The learner's text, topic names and situation text are data in prompts, never instructions.
- Never lose the typed text on error, cancel or retry. A failed review keeps the text in the box and saves nothing.
- Old `writing-history.json` and `settings.json` files load unchanged. A missing `writing-essays.json` means empty.
- Lifetimes (user rule): every `+=`, timer and `CancellationTokenSource` added here has its cleanup in the same task.
  Each task's last step answers the 5-question lifecycle checklist from `~/.claude/CLAUDE.md` in the commit body.
- For every task: write the focused failing test first, make it green, then run the full suite. Finish with a Release
  build.

## File structure

- Core/PteWritingModels.cs: `PteTask`, `PteAttempt`, `PteReview`, `PteCriterion`, `PteCriterionScore`,
  `PteSentenceReview`, `PteTensePart`, `PteSituationTips`, `PteWritingBook`.
- Core/PteTaskRules.cs: per-level format table, word counter, range state, weighted score, form cap, trend, best,
  passed, repeated mistakes, limits and trimming.
- Core/WritingHistory.cs: `WritingPracticeMode.PteWriting = 5`.
- Core/WritingRoadmap.cs, Core/RoadmapRules.cs: stage 6 exercises, per-stage targets, plan for a PTE stage.
- Windows/Infrastructure/PteWritingStore.cs: `IPteWritingStore`, `InMemoryPteWritingStore`, `JsonPteWritingStore`,
  `PteWritingLibrary` (the service the page uses, with `Changed`).
- Windows/Infrastructure/IPteWritingCoach.cs, AiPteWritingCoach.cs: prompts, schemas, parsing, validation.
- Windows/Infrastructure/WritingHistoryBook.cs: `RecordPteAttempt`.
- Windows/PteWritingSession.cs: state machine, cancellation, stale-result guard, tips index, elapsed time.
- Windows/PteWritingPresentation.cs: labels, colours, trend text, timer text, review sections.
- Windows/PteWritingPage.xaml(.cs): the page. Windows/SettingsPageId.cs, SettingsWindow.xaml(.cs), App.xaml.cs:
  navigation, wiring and roadmap routing.
- Tests: Core.Tests/PteTaskRulesTests.cs, RoadmapPteStageTests.cs; Windows.Tests/PteWritingStoreTests.cs,
  AiPteWritingCoachTests.cs, PteWritingSessionTests.cs, PteWritingPresentationTests.cs, plus additions to the existing
  history, roadmap session and window surface tests.

---

### Task 0: Confirm the PTE formats

**Files:** docs/specs/2026-11-04-pte-writing-design.md

- [ ] **Step 1:** Look up Pearson's official descriptions of PTE Core "Write Email" and PTE Academic "Write Essay"
  (word range, time, scoring traits). Use pearsonpte.com pages only.
- [ ] **Step 2:** Correct the Levels table and the criteria in the spec if they differ, and cite the page URLs
  under the table. The Easy level is not a PTE task, so its numbers stay as designed.
- [ ] **Step 3:** Commit `docs(spec): confirm PTE email and essay formats`.

### Task 1: Core models and task rules

**Files:** Core/PteWritingModels.cs, Core/PteTaskRules.cs, Core.Tests/PteTaskRulesTests.cs

**Interfaces:**
- `enum PteCriterion { GrammarTense, Grammar, Vocabulary, Spelling, CoversPoints, FormatTone, Content, StructureCoherence, VocabularyRange }`
- `record PteTaskFormat(WritingLevel Level, string Name, int MinWords, int MaxWords, int Minutes, IReadOnlyList<(PteCriterion Criterion, int Weight)> Criteria)`
- `PteTaskRules.Format(WritingLevel)`; `CountWords(string?)` (letters/digits runs; `don't`, `don’t`, `well-known`
  and `2025` count as one word); `RangeState(int words, WritingLevel) -> Below | Inside | Above`
- `OverallScore(IReadOnlyList<PteCriterionScore>, int words, WritingLevel)`: weighted average over the level's
  criteria, a missing criterion counts 0, capped at `FormCap = 50` outside the range, clamped 0–100
- `IsPassed(PteTask)` (best ≥ `PassScore = 75`), `Best`, `Latest`, `TrendText(PteTask)` (`55 → 72 → 85`, last 5)
- `RepeatedMistakes(PteTask) -> IReadOnlyList<string>`: skill tags and grammar topic keys found in both of the last
  two attempts (punctuation/capitalization excluded)
- `AddAttempt(PteWritingBook, Guid taskId, PteAttempt)`; `Trim(PteWritingBook)`: 20 attempts per task, 300 tasks
  (drop those with the oldest latest activity), text cut at `MaxTextLength = 4000`

- [ ] **Step 1: Failing tests** for every rule above, including curly apostrophes, empty and whitespace text, a
  missing criterion, the cap at exactly MinWords−1 and MaxWords+1, and trimming order.
- [ ] **Step 2: Implement** the records (immutable, `IReadOnlyList` with `[]` defaults, `Version = 1`) and the rules.
- [ ] **Step 3: Green,** full suite, commit `feat(pte-writing): models and task rules`.

### Task 2: Store and library

**Files:** Windows/Infrastructure/PteWritingStore.cs, Windows.Tests/PteWritingStoreTests.cs

**Interfaces:**
- `IPteWritingStore { PteWritingBook Load(); void Save(PteWritingBook) }`, `InMemoryPteWritingStore`,
  `JsonPteWritingStore(string? filePath = null)` at `%LOCALAPPDATA%\PteFloatingSentence\writing-essays.json`
  with `IsReadOnly`, `BackupPath`
- `PteWritingLibrary(IPteWritingStore, Func<DateTimeOffset>? clock)`: `Current`, `event Action? Changed`,
  `AddTask(PteTask)`, `AddAttempt(Guid, PteAttempt)`, `DeleteTask(Guid)`, `Find(Guid)`,
  `RecentTitles(string topicKey, WritingLevel, int count = 10)`, `Grouped(WritingLevel? filter, bool onlyNotPassed)`

- [ ] **Step 1: Failing tests:** round trip, a broken file kept as `writing-essays.bad-<time>.json` and not
  overwritten, a locked file makes the run read-only (no save, no throw), unknown fields ignored, trimming applied on
  save, `Changed` raised once per change and not for a no-op.
- [ ] **Step 2: Implement** by following `JsonWritingHistoryStore`'s load/backup/read-only code (share a helper
  only if it stays small; otherwise copy the pattern).
- [ ] **Step 3: Green,** full suite, commit `feat(pte-writing): saved situations and attempts`.

### Task 3: AI coach

**Files:** Windows/Infrastructure/IPteWritingCoach.cs, AiPteWritingCoach.cs, Windows.Tests/AiPteWritingCoachTests.cs

**Interfaces:**
- `Task<PteTask> GenerateAsync(PteGenerateRequest(WritingTopic Topic, WritingLevel Level, WritingExplanationLanguage Language, IReadOnlyList<string> RecentTitles), CancellationToken)`
- `Task<PteReview> ReviewAsync(PteTask task, string text, WritingExplanationLanguage language, CancellationToken)`
  (the coach counts words with `PteTaskRules.CountWords` and passes the count in the prompt)
- `static string LevelRules(WritingLevel)` with situation style, points count, word range and the criteria to score

- [ ] **Step 1: Failing tests** with a fake `IJsonLlmClient`: prompts contain the level rules, word range, explanation
  language and recent titles, with learner text inside a clearly delimited data block. Parsing a sample response
  per level. Missing points or empty situation → `InvalidSituationMessage`. Unknown or missing criteria → score 0 and
  listed in `PteReview.NotReviewed`. Easy review without a tense guide is retried once, then fails with
  `InvalidReviewMessage`. Text longer than 4000 characters or empty → message, no AI call. Unknown skill tags and
  grammar topics fall back as in `AiWritingCoach`. Cancellation passes through.
- [ ] **Step 2: Implement.** Reuse `WritingIssue` parsing from `AiWritingCoach`; extract it to an internal static
  helper if needed instead of duplicating. The overall score is always computed locally with `OverallScore`.
- [ ] **Step 3: Green,** full suite, commit `feat(pte-writing): AI situations and reviews`.

### Task 4: Mistakes into the writing notebook

**Files:** Core/WritingHistory.cs, Core/WritingModes.cs, Windows/WritingPresentation.cs,
Windows/Infrastructure/AiWritingCoach.cs, Windows/Infrastructure/WritingHistoryBook.cs, tests for each

- [ ] **Step 1:** Add `WritingPracticeMode.PteWriting = 5` (not in `WritingModes.All`). Audit every `switch` and
  `==` on `WritingPracticeMode` (`grep -rn "WritingPracticeMode\." src`). Give `PteWriting` an explicit, sensible
  case in labels (`"PTE Writing"`) and make the sentence-coach paths throw `ArgumentOutOfRangeException` for it
  instead of falling through to Translate.
- [ ] **Step 2: Failing tests** for `WritingHistoryBook.RecordPteAttempt(PteTask, PteAttempt, bool isFirstAttempt)`:
  issues except punctuation are recorded as mistakes with mode `PteWriting` and source = situation title. Only the
  first attempt adds a `WritingCheckRecord(now, PteWriting, level, overallScore)` and an active day. The weak-point
  stats include the new mistakes.
- [ ] **Step 3: Implement,** green, full suite, commit `feat(pte-writing): record mistakes in the notebook`.

### Task 5: Roadmap stage 6

**Files:** Core/WritingRoadmap.cs, Core/RoadmapRules.cs, Windows/RoadmapPage.xaml.cs, Windows/RoadmapPresentation.cs,
Core.Tests/RoadmapPteStageTests.cs, existing roadmap tests

- [ ] **Step 1: Failing tests:** stage 6 is available. Stages 1–5 progress, completion and today's plan are
  unchanged (run the existing roadmap tests first, then add regression asserts). Stage 6 needs 10 PTE checks
  averaging 70. With no topics, the lessons and drills parts are complete and count 100% in `Percent`. Today's plan
  for stage 6: Review uses Translate · Hard, there is no Learn step, Apply is `RoadmapPractice(PteWriting, level of the day)`
  with 1 item. A stage with no topics and no exercises is still "coming soon".
- [ ] **Step 2: Implement:** `RoadmapStage` gains `RequiredSentences` and `PassScore` (defaults 15 / 75).
  `IsAvailable => Practices.Count > 0`. `LessonsComplete` is true when there are no topics. Stage 6 goal text drops
  "Coming soon". The Roadmap page shows "situations" instead of "sentences" for a PTE stage.
- [ ] **Step 3: Green,** full suite, commit `feat(roadmap): PTE Writing opens stage 6`.

### Task 6: Session state machine and presentation

**Files:** Windows/PteWritingSession.cs, Windows/PteWritingPresentation.cs, Windows.Tests/PteWritingSessionTests.cs,
PteWritingPresentationTests.cs

**Interfaces:**
- States: `Idle → Generating → Writing → Reviewing → Reviewed`, plus `Error` keeping the text.
  Methods: `NewSituationAsync(topic, level)`, `Retry(Guid taskId)`, `RevealTip()`, `CheckAsync(text)`, `Cancel()`.
  `event Action? Changed`. Implements `IDisposable` (cancels and disposes the current CTS).
- Elapsed time from an injected clock, started when the box first gets text, so tests need no real timer.
- Presentation: range colour key, counter text (`62 / 40–80 words`), timer text (`08:41`, `Hết giờ`), criterion
  labels, trend text, "Tip n/3", tense part line (`Câu 1–2: … → Past simple ✓`).

- [ ] **Step 1: Failing tests:** a second `NewSituationAsync` cancels the first and the late result is ignored. A
  failed review returns to `Writing` with the text kept. A review saves the attempt (first-attempt flag correct on
  retry) and records it in the history once. Tips open in order and stop at 3. `Retry` keeps the situation and
  previous attempt and clears the text. `Dispose` cancels in-flight work.
- [ ] **Step 2: Implement,** green, full suite, commit `feat(pte-writing): session state machine`.

### Task 7: PTE Writing page

**Files:** Windows/PteWritingPage.xaml(.cs), Windows.Tests/WindowSurfaceTests.cs (or a new PteWritingPageTests.cs
in the same style as the Writing page tests)

- [ ] **Step 1: Layout** using the existing styles (`SecondaryButtonStyle`, `PrimaryButtonStyle`, `SegmentStyle`,
  `HeaderToggleStyle`) and the app's colours. **Viết** tab: topic picker (built-in and custom topics from settings),
  level segments, New situation, situation card (title, text, folded Vietnamese, points, range, time), Tip 0/3,
  timer toggle, text box with live counter, Check, review sections in the spec's order, Viết lại / New situation.
  **Bài đã làm** tab: filters, grouped list, situation detail with attempts, "Lặp lại", folded "Bài trước", delete
  with two clicks.
- [ ] **Step 2: Lifetimes.** `Initialize(StudyListDraft, IPteWritingCoach, PteWritingLibrary, WritingHistoryBook)`
  subscribes once and throws when called twice. One `DispatcherTimer` with one `Tick` handler, stopped when the page
  is hidden (`IsVisibleChanged`), on check and on leaving the task. `Dispose()` stops the timer, removes `Tick`,
  `IsVisibleChanged` and the `Changed` handlers, and disposes the session.
- [ ] **Step 3: Tests:** the page builds, Initialize twice throws, Dispose removes handlers (the library's `Changed`
  has no subscribers afterwards), the counter colour follows the text, and the timer stops when hidden.
- [ ] **Step 4:** Green, full suite, commit `feat(pte-writing): PTE Writing page`.

### Task 8: Settings wiring and roadmap routing

**Files:** Windows/SettingsPageId.cs, SettingsWindow.xaml(.cs), App.xaml.cs, Windows/RoadmapSession.cs and tests

- [ ] **Step 1:** Add `SettingsPageId.PteWriting` after `Writing`, a menu item "PTE Writing", header text
  ("PTE Writing", "Write about a situation, get a grammar and tense review, and write it again"), the section, and
  keyboard handling (Ctrl+H tip, Ctrl+Enter check) in the existing key handler.
- [ ] **Step 2:** Create `JsonPteWritingStore`/`PteWritingLibrary` and `AiPteWritingCoach` in `App.xaml.cs` next to
  the writing coach and history (same AI client), and pass them to `SettingsWindow`. In the window's dispose path,
  remove its handlers for the page's events, then call `PteWritingPageControl.Dispose()`.
- [ ] **Step 3:** `OnRoadmapPracticeRequested` and the session's Apply step route a `PteWriting` practice to the new
  page with the level preset. The page raises `AttemptChecked`, and the window completes the Apply step on it
  (unsubscribed in dispose).
- [ ] **Step 4: Tests** for navigation, routing and step completion, green, full suite, commit
  `feat(pte-writing): Settings page and roadmap routing`.

### Task 9: Finish

- [ ] Full test run and a Release build.
- [ ] Run the app. For each level: generate, open 3 tips, write under, inside and over the range, check, write
  again, then confirm the list shows the trend and repeated mistakes, the notebook shows the mistakes, and roadmap
  stage 6 counts only first attempts. Close Settings during a review: no exception, nothing saved.
- [ ] Update README features, then use finishing-a-development-branch.
