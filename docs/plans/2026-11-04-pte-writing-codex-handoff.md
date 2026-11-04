# PTE Writing: handoff for Tasks 7–8 (Codex)

Branch: `feature/pte-writing`. Work on this branch; do not switch branches or touch `.worktrees/`.

Read first:
- Design: `docs/specs/2026-11-04-pte-writing-design.md` (the source of truth for behaviour and wording).
- Plan: `docs/plans/2026-11-04-pte-writing.md`, sections **Global Constraints**, **Task 7** and **Task 8**.
- Personal rule (`~/.codex/AGENTS.md` §3, Memory Leak & Event Lifecycle): every `+=`, timer and
  `CancellationTokenSource` you add needs its cleanup in the same commit. Answer the 5-question checklist in each
  commit body.

## Already done (Tasks 0–6, all reviewed, suite green)

| Commit | What |
| --- | --- |
| 4fb9d6f | Spec: PTE formats verified on pearsonpte.com (Email 80–120 target, Form band 50–120, 9 min; Essay 200–300, 20 min) |
| 411e371 | Core `PteWritingModels.cs`, `PteTaskRules.cs` |
| d046f4d | `Infrastructure/PteWritingStore.cs`: `JsonPteWritingStore`, `PteWritingLibrary` |
| 3c81bbf | `Infrastructure/IPteWritingCoach.cs`, `AiPteWritingCoach.cs`, shared `WritingIssueJson` |
| e35d9f9 | `WritingPracticeMode.PteWriting = 5`, `WritingHistoryBook.RecordPteAttempt` |
| 9dd0302 | Roadmap stage 6 available (`RoadmapStage.RequiredSentences/PassScore/IsPteWriting`), PTE guard in `WritingPage.StartGuidedAsync` |
| 55e1cdc | `PteWritingSession.cs`, `PteWritingPresentation.cs` |

## Interfaces you build on (read the files for details)

- `PteWritingSession(IPteWritingCoach coach, PteWritingLibrary library, WritingHistoryBook? history, Func<DateTimeOffset>? clock = null)` — `IDisposable`.
  - State: `Idle → Generating → Writing → Reviewing → Reviewed`, plus `Error` (keeps `Text`, `CheckAsync` can be re-run from it).
  - Properties: `State`, `Task`, `Review`, `LastAttempt`, `PreviousAttempt`, `Error`, `Text`, `TipsRevealed`, `AvailableTips`, `IsBusy`, `Language` (set from settings), `TimerOn`.
  - Methods: `NewSituationAsync(WritingTopic, WritingLevel)`, `CheckAsync(string?)`, `Retry(Guid taskId)` ("Viết lại"), `RevealTip()`, `NoteTyping()` (call on the first text change), `Cancel()`.
  - `event Action? Changed`. The session holds no subscriptions and no timer; **the page owns the countdown timer**.
  - A check saves the attempt in the library and records it in the notebook (first attempt only counts for the roadmap). Do not call `RecordPteAttempt` from the page.
- `PteWritingLibrary`: `Current`, `Changed`, `Find`, `DeleteTask`, `Grouped(WritingLevel? level, bool onlyNotPassed) -> IReadOnlyList<PteTopicGroup(TopicKey, TopicName, Tasks)>`.
- `PteTaskRules` (Core): `Format(level)` (MinWords/MaxWords target, FormMinWords/FormMaxWords, Minutes, Criteria), `CountWords`, `RangeState`, `Best`, `Latest`, `IsPassed`, `TrendText`, `RepeatedMistakes`.
- `PteWritingPresentation`: `CounterText`, `RangeColor(PteRangeState)`, `TimerText(secondsRemaining)` (`Hết giờ` at 0), `CriterionLabel`, `TrendText`, `TipButtonText`, `TensePartLine`.
- Tips: `PteTask.Tips` is a `WritingTips` (Vocabulary, Grammar, Starter), revealed in that order like `WritingPage`'s `TipButton`.
- Patterns to copy: `WritingPage.xaml(.cs)` (layout styles, `Initialize`/`Dispose`, `TipButton`, review rendering) and how `SettingsWindow.xaml.cs` hosts `WritingPageControl` (lines ~238–252 initialize, ~340–363 dispose, `NavigateTo`, `UpdatePageHeader`, key handler ~76–92, `OnRoadmapPracticeRequested` ~513).

## Task 7: PTE Writing page

As in the plan, plus:
- Topics: built-in `WritingTopics.BuiltIn` plus the custom topics from settings (`WritingTopicRules.AllTopics(draft.Settings)`).
- Situation card shows the format line from `PteTaskRules.Format(level)` ("Write Email · 80–120 words · 9 min").
- Review order: score and criteria (`NotReviewed` criteria shown as "not reviewed"), tense guide (`TensePartLine`),
  sentences (original → corrected, issues with explanations), model answer. Show a warning when the word count is
  outside the Form band ("Score capped at 50: write 50–120 words").
- "Bài đã làm": `Grouped(...)`, row = title, level, attempts, best, latest, `TrendText`, last date, "Tip n/3" of the
  latest attempt. Detail = situation, attempts newest first (expandable), "Lặp lại: …" from `RepeatedMistakes`
  (map grammar topic keys to names with `GrammarTopics.Find`), **Viết lại** → `session.Retry(id)` and switch to the
  Viết tab with a folded "Bài trước" box, **Delete** needs two clicks.
- Timer: one `DispatcherTimer` created in `Initialize`, one `Tick` handler, 1 s interval; start on first typing when
  the timer toggle is on; stop on check, on leaving the task, when `IsVisibleChanged` hides the page, and in
  `Dispose()` (also `-=` the Tick, `IsVisibleChanged`, session/library/history `Changed`, then `session.Dispose()`).
- Tests: as in the plan's Task 7 Step 3 (Initialize twice throws, Dispose leaves no subscribers on the library,
  counter colour follows text, timer stops when hidden).

## Task 8: Settings wiring and roadmap routing

As in the plan, plus these leftovers from earlier tasks:
- `RoadmapPresentation.PracticeTooltip` says "Practice 8 sentences of PTE Writing · Easy" for a PTE chip. Make it
  "Write 1 situation: PTE Writing · Easy" (or similar), and fix the minutes estimate for a PTE step (use
  `PteTaskRules.Format(level).Minutes`).
- `WritingPage.StartGuidedAsync` has a no-op guard for `PteWriting` with a comment "Task 8 routes PTE practice to
  the PTE Writing page". Route `OnRoadmapPracticeRequested` and the session's Apply step (`SettingsWindow.RunCurrentStep`) for a
  `PteWriting` practice to the new page with the level preset, then remove or update that comment.
- Complete the roadmap Apply step when the page raises `AttemptChecked` (subscribe in the window's initialize,
  unsubscribe in its dispose path).

## Small fixes found in review (do them in Task 8's commit or a separate `fix:` commit)

1. `AiPteWritingCoach` criteria parsing casts `(int)Math.Round(d)` before clamping, so a huge score overflows to 0.
   Clamp the double first.
2. `AiPteWritingCoach`: "Keep your text under 4000 characters." is wrong at exactly 4000 (accepted). Say "at most
   4000" and make it a public constant like `EmptyTextMessage`.
3. `AiPteWritingCoach.LevelRules(Medium)`: ask for a named recipient (e.g. "Ms Lan, the building manager"), not just a role.
4. Missing coach tests: Hard situation with 1 or 4 points is invalid; a non-Easy review without a tense guide
   makes a single call; invalid JSON on the first Easy attempt fails without retry.
5. `PteTaskRules.RepeatedMistakes`: the ordering test uses `AreEquivalent`; assert order with `AreEqual`.
6. `WritingHistoryBook.RecordPteAttempt` builds a `WritingFeedback` with `WritingVerdict.NeedsWork` always; use
   `WritingFeedbackRules.VerdictFor(score)`.
7. `PteWritingSession.MessageFor`: add a one-line comment that only `InvalidOperationException` messages from the
   coach are shown, everything else is the generic message.

## Done means

- `dotnet test PteFloatingSentence.sln` green, `dotnet build -c Release` with 0 warnings.
- Commits: `feat(pte-writing): PTE Writing page`, `feat(pte-writing): Settings page and roadmap routing`, and the fixes.
- Then tell Claude: it runs the whole-branch review and Task 9 (run the app for all three levels).
