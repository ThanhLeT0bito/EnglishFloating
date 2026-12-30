# PTE Writing: situations by level, grammar review, saved attempts

Date: 2026-11-04 · Branch: `feature/pte-writing` (from `main`)

## Goal

The Writing page trains single sentences. The learner now needs to write **connected text** and slowly get used
to the PTE writing tasks. A new **PTE Writing** page lets the learner pick a topic and a level. The AI then writes a
situation, the learner writes about it, and the AI reviews it. Easy is about **correct grammar and tense first**.
Every piece of writing is saved under its situation, so the learner can write it again and see the scores improve.

This fills roadmap stage 6 (`paragraphs-pte`), which is "coming soon" today.

## Levels

| Level | Task | Situation | Words | Suggested time | Focus |
| --- | --- | --- | --- | --- | --- |
| Easy | Short paragraph | Simple everyday situation with 2–3 guiding points ("Tell a friend about last weekend") | 40–80 (4–6 sentences) | 10 min | Grammar and tense |
| Medium | Write Email (PTE Core style) | Concrete situation, a recipient and 3 points the email must cover | 80–120 (Form scores full credit 50–120) | 9 min | Grammar, all points covered, email format and tone |
| Hard | Write Essay (PTE Academic style) | Essay prompt: agree/disagree, advantages/disadvantages, problem/solution, discuss both views | 200–300 | 20 min | Structure, argument, academic vocabulary, grammar |

Sources: PTE Core Write Email — https://www.pearsonpte.com/pte-core/test-format/speaking-writing/ · PTE Academic Write Essay — https://www.pearsonpte.com/pte-academic/test-format/speaking-writing/

- `WritingLevel` (existing Easy/Medium/Hard) picks the task; there is no separate task picker.
- The word ranges and times were verified against Pearson's official task-format pages (see Sources above, 2026-11-04):
  **confirmed** — Email 9 min; Essay 200–300 words, 20 min. Email word range is Pearson's task instruction
  "80 and 120 words", with Form scoring full credit for 50–120; the app keeps the 50–120 no-penalty band for its
  counter and caps the score only outside it. They live in one table (`PteTaskRules`) so a fix is one line.
- The scores are practice scores in a PTE-like style, never presented as official PTE scores.
- Summarize Written Text is out of scope here and can be added later as a fourth task.

## Flow

1. **Choose**: topic (the built-in `WritingTopics` or a custom topic, as on the Writing page) and level.
   **New situation** asks the AI for one.
2. **Read the situation**: title, situation text (English, with a folded Vietnamese translation for Easy and
   Medium), the points to cover, the word range and suggested time.
3. **Optional help** behind a **Tip 0/3** button (Ctrl+H), the same as the Writing page's `TipButton`. Nothing is
   shown until the learner clicks it, and each click reveals the next tier (Tip 1/3 → 2/3 → 3/3). The tips come with
   the situation, so revealing them needs no AI call. How many tips were opened is saved with the attempt and
   shown in "Bài đã làm" ("Tip 2/3").
   The tiers:
   - Easy: useful vocabulary → which tense fits each point → an opening sentence.
   - Medium: vocabulary → email outline (greeting, reason, 3 points, closing) → opening line.
   - Hard: vocabulary → 4-paragraph outline (introduction with position, two body paragraphs, conclusion) →
     thesis sentence.
4. **Write**: a large text box with a live word counter. The counter is grey below the range, green inside it,
   red above it. A timer counts down from the suggested time. It is off by default and never blocks submitting.
   When it reaches 0 it only shows "Hết giờ".
5. **Check**: the AI reviews the text (see below). The attempt is saved with the review.
6. **Afterwards**: **Viết lại** (write this situation again, empty box) or **New situation**.

## Review

One AI call returns:

- **Overall score** 0–100 and a 1–2 sentence comment.
- **Criteria scores** per task (each 0–100, the overall score is their weighted average, computed locally):

  | Task | Criteria (weight) |
  | --- | --- |
  | Easy | Grammar & tense (50), Vocabulary (20), Spelling (15), Covers the points (15) |
  | Email | Covers the 3 points (25), Format & tone (15), Grammar (30), Vocabulary (15), Spelling (15) |
  | Essay | Content (6), Form (2), Structure & coherence (6), Grammar (2), General linguistic range (6), Vocabulary range (2), Spelling (2) — Pearson's maximum points, updated 2026-12-30 |

  Our practice criteria map onto Pearson's scored traits (verified 2026-11-04): Email — Covers the 3 points→Content, Format & tone→Email conventions (+Organization), Grammar→Grammar usage and mechanics, Vocabulary→Vocabulary range, Spelling→Spelling; Essay — Content→Content, Structure & coherence→Development/structure and coherence, Grammar→Grammar usage and mechanics, General linguistic range→General linguistic range, Vocabulary range→Vocabulary range, Spelling→Spelling. Pearson's "Form" trait is scored locally: a word-count cap for Easy and Email, a criterion for Essay.
  The weights live in `PteTaskRules`, not in the prompt.
- **Form**: the word count is counted locally (the same counter as the box). A text outside the range gets a
  warning. Easy and Email are capped at 50. An essay gets Form 2/2 for 200–300 words, 1/2 for 120–199 or 301–380,
  and scores 0 outside 120–380 words or when Content is 0. The AI is told the count but does not count.
- **Sentence by sentence**: each sentence with its corrected version and its issues, using the existing
  `WritingIssue` shape (type, original, suggestion, explanation, skill tag, grammar topic). Explanations use the
  existing explanation language setting (English or Vietnamese). Punctuation and capitalization are shown but,
  as on the Writing page, never count as mistakes.
- **Tense guide** (all levels, required for Easy): the text split into parts. Each part names the tense that fits
  and why, and says whether the learner used it ("Câu 1–2: kể chuyện đã xảy ra → Past simple ✓",
  "Câu 4: thói quen → Present simple ✗ bạn dùng Past simple").
- **Model answer** for the same situation, at the same level and inside the word range.

The review is shown in that order: score and criteria, tense guide, sentences, model answer.

## Saved situations and attempts

- New file `%LOCALAPPDATA%\PteFloatingSentence\writing-essays.json`, next to `writing-history.json`. The text is
  long and does not belong in the notebook, which is capped and loaded often.
- Same safety as `JsonWritingHistoryStore`: a file that cannot be read is kept as `writing-essays.bad-<time>.json`
  and never overwritten, and a locked file makes the run read-only.
- **Task** (one situation): id, created time, topic key and name, level, title, situation text, Vietnamese
  translation, points, help tiers, model answer from the first review, attempts.
- **Attempt**: time, text, word count, seconds spent (when the timer was on), tips opened (0–3), overall score, criteria scores,
  the full review.
- Limits: 300 tasks (oldest without a newer attempt dropped first), 20 attempts per task, 4000 characters per text.

### "Bài đã làm" list

- Grouped by topic. Filters: level and "only situations I have not passed". A situation is passed when its best
  score is 75 or more.
- Each situation row shows the title, level, number of attempts, best and latest score, the score trend
  (`55 → 72 → 85`) and the last date.
- Opening a situation shows the situation, then its attempts newest first. Each attempt can be expanded to show the
  text and its review.
- **Mistakes that came back**: skill tags or grammar topics found in both the latest attempt and the one before it.
  These are listed on the situation ("Lặp lại: Past simple, Articles").
- **Viết lại** starts a new attempt on the same situation. The previous attempt stays visible in a folded
  "Bài trước" box, but the text box starts empty.
- **Delete situation** needs two clicks, like **Clear history**.

## Links to the existing notebook and roadmap

- Each attempt's issues (except punctuation/capitalization) are recorded in `writing-history.json` as mistakes,
  with a new `WritingPracticeMode.PteWriting`. The source is the situation title. So weak-point stats and grammar
  lessons see them.
- `PteWriting` is **not** added to `WritingModes.All`, so the Writing page mode switch does not change.
  Code that switches on the mode must handle it (`WritingModes` falls through to the translate case today,
  so check each switch).
- A check record (`WritingCheckRecord`) is added per attempt with the level and overall score. Only the first
  attempt of a situation counts for the streak and the stage average, matching "only the first check counts".
- Roadmap stage 6 drops "Coming soon". Its exercises become PTE Writing Easy, Medium and Hard. Its target is
  10 situations written and the last 10 first attempts averaging 70 or more, plus the stage's usual rules. The
  stage still has no grammar topics, so the lessons and drills parts count as complete.
  - `RoadmapStage.IsAvailable` changes to "has exercises" (it is "has topics and exercises" today), and each stage
    gets its own sentence count and pass score (15 / 75 for stages 1–5, unchanged).
  - Today's plan for stage 6: Review and Drill steps use Translate · Hard on the Writing page (they need single
    sentences). The Apply step is one PTE Writing situation at the day's rotating level and opens the PTE Writing
    page. It is done when that attempt is checked.

## Code layout

Core (no UI, no AI, fully unit-tested):

- `PteWritingModels.cs`: `PteTask`, `PteAttempt`, `PteReview`, `PteCriterionScore`, `PteSentenceReview`,
  `PteTensePart`, `PteWritingBook` (the file's root, with `Version = 1`).
- `PteTaskRules.cs`: word range, suggested minutes and criteria weights per level; word counter; overall score
  with the form cap; passed / trend / repeated-mistake helpers; limits and trimming.

Windows:

- `Infrastructure/IPteWritingCoach.cs` and `AiPteWritingCoach.cs`: `GenerateAsync(topic, level, language,
  recentTitles)` and `ReviewAsync(task, text, wordCount, language)` over the existing `IJsonLlmClient`, so Gemini,
  Groq and Claude all work. `recentTitles` holds the last 10 titles for the topic and level, so situations are not
  repeated.
- `Infrastructure/PteWritingStore.cs`: JSON store and an in-memory store for tests, like `WritingHistoryBook`.
- `PteWritingPage.xaml(.cs)` with `SettingsPageId.PteWriting`, in the Settings menu next to Writing. It has two
  tabs: **Viết** and **Bài đã làm**.
- Out of scope: the floating window. The text is too long for it.

## Lifetimes

Settings pages are hidden and shown, not unloaded, and the Settings window calls each page's `Dispose()` when it
closes (as with `WritingPage`). So the page owns its resources until `Dispose()`:

- The countdown `DispatcherTimer` is created once by the page. It is stopped on submit, on leaving the task, when
  the page is hidden, and in `Dispose()`, which also removes its `Tick` handler.
- Each AI call gets a `CancellationTokenSource`. It is cancelled and disposed when a new call starts and in
  `Dispose()`. A late result for a cancelled call is ignored.
- The page subscribes to the store's and `WritingHistoryBook`'s `Changed` once in `Initialize` (which throws if
  called twice) and unsubscribes in `Dispose()`. `SettingsWindow` removes its handlers for the page's events
  before calling `Dispose()`, as it does for the other pages.

## Tests

- Core: word counting (contractions, hyphens, numbers, curly apostrophes), range colours, weighted score and form
  cap, trend and best score, repeated mistakes between attempts, trimming limits, passed rule, stage 6 progress.
- Store: round trip, a broken file kept as `.bad`, a locked file read-only, older or unknown fields ignored.
- Coach: prompts carry the level rules, the word range and the explanation language. Parsing a sample response
  for each level. Missing or unknown criteria are scored 0 and listed as "not reviewed", never invented. An answer
  with no tense guide for Easy is rejected and retried once.
- History: an attempt records its mistakes under `PteWriting`, and only the first attempt counts for the stage.
