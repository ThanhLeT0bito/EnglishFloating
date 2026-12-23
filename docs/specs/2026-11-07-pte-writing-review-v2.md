# PTE Writing: a review that teaches (v2)

Date: 2026-11-07 · Branch: `feature/pte-writing` · Extends `2026-11-04-pte-writing-design.md` (section "Review").

## Why

The first review shows a score, criteria, a tense guide and sentence corrections as plain text lines. The learner
asked for a review that explains:

- how this paragraph should be written: the order of ideas and the tense for each idea;
- how the learner's own text is organized against that plan, and what to move, add or cut;
- every mistake listed and highlighted, with how to fix it;
- a corrected version of the learner's own text, not just a model answer;
- strictness by level: Easy is strict about tense and sentence structure in every sentence.

## New review fields (AI JSON, all optional when loading old attempts)

| Field | Shape | Meaning |
| --- | --- | --- |
| `plan` | list of `{ step, says, tense, example, learnerSentences, status, note }` | The ideal order of ideas for this situation (3–6 steps). `step` is a short name ("Opening: when and where"), `says` what to write, `tense` the tense that fits, `example` one short example sentence. Then the learner's side: `learnerSentences` is the 1-based sentence range of the learner's text that does this step ("2", "3–4", or "" when missing), `status` is `good`, `needs_work` or `missing`, and `note` says what to change in the learner's language (move, add, split, cut). |
| `structureComment` | string | 1–2 sentences on the learner's order of ideas, in the explanation language ("You start with the plan but the situation asks about the last meeting first: …"). |
| `improvedText` | string | The learner's own text corrected and reorganized to follow `plan`, keeping the learner's ideas and words where possible. Not the model answer. |
| `tenseGuide[].used` | string | The tense the learner actually used in that part when `usedCorrectly` is false ("Present simple"), else "". |

Sentence issues stay as they are (`WritingIssue`). Punctuation and capitalization are still shown but never lower a
score.

### Level strictness (prompt)

- **Easy**: check every sentence for tense, subject–verb agreement, missing verbs/subjects, word order in questions
  and indirect questions, and run-on sentences. Every such problem is an issue; do not skip small ones. The tense guide
  covers every sentence and `used` is required when wrong. Plan has 3–4 steps, one per point plus an opening.
- **Medium (email)**: same grammar checks; the plan follows greeting → reason → each point → closing → sign-off.
- **Hard (essay)**: plan follows introduction with position → body 1 → body 2 → conclusion; issues focus on grammar
  that changes meaning, coherence and academic word choice, plus every tense error.

## Review layout (Write tab and History expander, same renderer)

1. **Score header**: "Practice score 64/100" (large), the comment on its own line (normal size), criteria as a row of
   small labelled scores. Form-band warning under it when outside the range.
2. **Mistakes to fix (n)**: every issue except punctuation, grouped by type (tense/grammar first, then word order,
   vocabulary, spelling, missing/extra meaning, punctuation last and muted). Each row: the original text in red with
   strikethrough → the suggestion in green, the explanation below in muted text, the sentence number.
3. **Your sentences**: each sentence with its mistake spans highlighted (red background, using
   `WritingFeedbackRules.MapHighlights` like the Writing page) and, when different, the corrected sentence below in
   green. Correct sentences get a ✓.
4. **Tense guide**: one row per part, ✓ green / ✗ red, "Sentences 1–2 · Past simple · reason", and when wrong "you used
   Present simple".
5. **How to organize it**: `structureComment`, then the plan as numbered steps: step name, what to say, tense,
   example (italic), and the learner's side: "your sentence 2 · good" / "needs work: note" / "missing: note", coloured
   by status.
6. **Your text, improved**: `improvedText` in a card, with a short label "Your ideas, corrected and reorganized".
7. **Model answer** (folded by default; it is the reference, the improved text is the lesson).

Old attempts without the new fields show only the sections they have.

## Data and limits

- New properties on `PteReview`: `Plan` (`PtePlanStep` list), `StructureComment`, `ImprovedText`; `PteTensePart`
  gains `Used` (init, default ""). `PteTaskRules.Normalize` defaults them for old/null data.
- Parsing: missing new fields are allowed (old behaviour); a `plan` step without `step` or `says` is dropped; unknown
  `status` becomes `needs_work`; `improvedText` is trimmed to `PteTaskRules.MaxTextLength`.
- The Easy retry rule is unchanged (retry once only when the tense guide is missing).
- Token use grows (plan + improved text). Keep each `note`/`example`/`reason` to one short sentence in the prompt.
