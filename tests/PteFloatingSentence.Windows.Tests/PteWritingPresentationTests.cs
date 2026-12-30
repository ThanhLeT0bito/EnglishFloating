using PteFloatingSentence.Core;

namespace PteFloatingSentence.Windows.Tests;

/// <summary>The WPF-free text and colour choices for the PTE Writing page.</summary>
[TestClass]
public sealed class PteWritingPresentationTests
{
    [TestMethod]
    public void CounterText_ShowsCountAndTheLevelsRange()
    {
        Assert.AreEqual("62 / 40–80 words", PteWritingPresentation.CounterText(62, WritingLevel.Easy));
        Assert.AreEqual("0 / 80–120 words", PteWritingPresentation.CounterText(0, WritingLevel.Medium));
        Assert.AreEqual("250 / 200–300 words", PteWritingPresentation.CounterText(250, WritingLevel.Hard));
    }

    [TestMethod]
    public void RangeColor_IsGreyBelowGreenInsideRedAbove()
    {
        var below = PteWritingPresentation.RangeColor(PteRangeState.Below);
        var inside = PteWritingPresentation.RangeColor(PteRangeState.Inside);
        var above = PteWritingPresentation.RangeColor(PteRangeState.Above);

        Assert.AreNotEqual(below, inside);
        Assert.AreNotEqual(inside, above);
        Assert.AreNotEqual(below, above);
        // Each is an ARGB hex the page can turn into a brush.
        foreach (var colour in new[] { below, inside, above })
            StringAssert.Matches(colour, new System.Text.RegularExpressions.Regex("^#FF[0-9A-Fa-f]{6}$"));
    }

    [TestMethod]
    public void TimerText_IsMinutesAndSecondsUntilZeroThenHetGio()
    {
        Assert.AreEqual("08:41", PteWritingPresentation.TimerText(521));
        Assert.AreEqual("10:00", PteWritingPresentation.TimerText(600));
        Assert.AreEqual("00:05", PteWritingPresentation.TimerText(5));
        Assert.AreEqual("Time's up", PteWritingPresentation.TimerText(0));
        Assert.AreEqual("Time's up", PteWritingPresentation.TimerText(-30));
    }

    [TestMethod]
    public void CriterionLabel_IsTheShortEnglishName()
    {
        Assert.AreEqual("Grammar & tense", PteWritingPresentation.CriterionLabel(PteCriterion.GrammarTense));
        Assert.AreEqual("Vocabulary", PteWritingPresentation.CriterionLabel(PteCriterion.Vocabulary));
        Assert.AreEqual("Spelling", PteWritingPresentation.CriterionLabel(PteCriterion.Spelling));
        Assert.AreEqual("Covers the points", PteWritingPresentation.CriterionLabel(PteCriterion.CoversPoints));
        Assert.AreEqual("Format & tone", PteWritingPresentation.CriterionLabel(PteCriterion.FormatTone));
        Assert.AreEqual("Grammar", PteWritingPresentation.CriterionLabel(PteCriterion.Grammar));
        Assert.AreEqual("Content", PteWritingPresentation.CriterionLabel(PteCriterion.Content));
        Assert.AreEqual("Structure & coherence", PteWritingPresentation.CriterionLabel(PteCriterion.StructureCoherence));
        Assert.AreEqual("Vocabulary range", PteWritingPresentation.CriterionLabel(PteCriterion.VocabularyRange));
    }

    [TestMethod]
    public void TipButtonText_IsTipNOverTotal()
    {
        Assert.AreEqual("Tip 0/3", PteWritingPresentation.TipButtonText(0, 3));
        Assert.AreEqual("Tip 2/3", PteWritingPresentation.TipButtonText(2, 3));
        Assert.AreEqual("Tip 3/3", PteWritingPresentation.TipButtonText(5, 3), "the shown number never passes the total");
    }

    [TestMethod]
    public void TrendText_DelegatesToTaskRules()
    {
        var task = new PteTask
        {
            Attempts =
            [
                new PteAttempt { At = new DateTimeOffset(2026, 11, 1, 9, 0, 0, TimeSpan.Zero), OverallScore = 55 },
                new PteAttempt { At = new DateTimeOffset(2026, 11, 2, 9, 0, 0, TimeSpan.Zero), OverallScore = 72 },
                new PteAttempt { At = new DateTimeOffset(2026, 11, 3, 9, 0, 0, TimeSpan.Zero), OverallScore = 85 }
            ]
        };

        Assert.AreEqual(PteTaskRules.TrendText(task), PteWritingPresentation.TrendText(task));
        Assert.AreEqual("55 → 72 → 85", PteWritingPresentation.TrendText(task));
    }


    [TestMethod]
    public void TenseRow_ShowsRangeTenseReasonAndWhatWasUsedWhenWrong()
    {
        var ok = PteWritingPresentation.TenseRow(new PteTensePart("1–2", "Past simple", "kể chuyện đã xảy ra", true) { Used = "Past simple" });
        var wrong = PteWritingPresentation.TenseRow(new PteTensePart("4", "Present simple", "thói quen", false) { Used = "Past simple" });
        var wrongUnknown = PteWritingPresentation.TenseRow(new PteTensePart("3", "Past simple", "", false));

        Assert.AreEqual(new PteTenseRow(true, "Sentences 1–2 · Past simple · kể chuyện đã xảy ra", string.Empty), ok);
        Assert.AreEqual(new PteTenseRow(false, "Sentence 4 · Present simple · thói quen", "you used Past simple"), wrong);
        Assert.AreEqual(new PteTenseRow(false, "Sentence 3 · Past simple", string.Empty), wrongUnknown);
    }

    private static readonly DateTimeOffset At = new(2026, 11, 4, 9, 0, 0, TimeSpan.FromHours(7));

    private static PteAttempt ReviewedAttempt(DateTimeOffset at, int score, int words, string text = "My answer.") => new()
    {
        At = at,
        Text = text,
        WordCount = words,
        OverallScore = score,
        Review = new PteReview
        {
            OverallComment = "Good start.",
            CriterionScores = [new PteCriterionScore(PteCriterion.GrammarTense, 70), new PteCriterionScore(PteCriterion.Vocabulary, 60)],
            NotReviewed = [PteCriterion.Spelling],
            TenseParts = [new PteTensePart("1", "Past simple", "kể chuyện", true)],
            SentenceReviews =
            [
                new PteSentenceReview("I go there.", "I went there.")
                {
                    Issues = [new WritingIssue(WritingIssueType.Grammar, "go", "went", "Use the past simple.")]
                },
                new PteSentenceReview("It was fun.", "It was fun.")
            ],
            ModelAnswer = "Last weekend I went to the park."
        }
    };

    [TestMethod]
    public void ReviewView_ScoreHeaderHasScoreCommentCriteriaAndModelAnswer()
    {
        var view = PteWritingPresentation.ReviewView(WritingLevel.Easy, ReviewedAttempt(At, 64, 60));

        Assert.AreEqual("Practice score 64/100", view.Score);
        Assert.AreEqual("Good start.", view.Comment);
        Assert.AreEqual(string.Empty, view.CapWarning);
        CollectionAssert.AreEqual(
            new[]
            {
                new PteCriterionChip("Grammar & tense", "70"),
                new PteCriterionChip("Vocabulary", "60"),
                new PteCriterionChip("Spelling", "not reviewed"),
                new PteCriterionChip("Covers the points", "not reviewed")
            },
            view.Criteria.ToArray());
        CollectionAssert.AreEqual(new[] { new PteTenseRow(true, "Sentence 1 · Past simple · kể chuyện", string.Empty) }, view.Tenses.ToArray());
        Assert.AreEqual("Last weekend I went to the park.", view.ModelAnswer);
    }

    [TestMethod]
    public void ReviewView_WarnsAboutTheCapOutsideTheFormBandOnEveryLevel()
    {
        Assert.AreEqual("Score capped at 50: write 40–80 words", PteWritingPresentation.ReviewView(WritingLevel.Easy, ReviewedAttempt(At, 50, 30)).CapWarning);
        Assert.AreEqual("Score capped at 50: write 50–120 words", PteWritingPresentation.ReviewView(WritingLevel.Medium, ReviewedAttempt(At, 50, 40)).CapWarning);
        Assert.AreEqual(string.Empty, PteWritingPresentation.ReviewView(WritingLevel.Easy, ReviewedAttempt(At, 64, 60)).CapWarning);
    }

    [DataTestMethod]
    [DataRow(250, 100, 67, "")]
    [DataRow(150, 50, 67, "Form 1/2: write 200–300 words for full points")]
    [DataRow(90, 0, 67, "Score 0: an essay needs 120–380 words. Aim for 200–300 words")]
    [DataRow(250, 0, 67, "Score 0: use normal capital letters and punctuation")]
    [DataRow(250, 100, 0, "Score 0: the essay does not answer the question")]
    public void ReviewView_EssayShowsFormAndExplainsLostPoints(int words, int form, int content, string warning)
    {
        PteCriterionScore[] ai = [new(PteCriterion.Content, content)];
        var attempt = new PteAttempt
        {
            At = At,
            WordCount = words,
            CriterionScores = [.. ai, new(PteCriterion.Form, form)],
            Review = new PteReview { CriterionScores = ai }
        };

        var view = PteWritingPresentation.ReviewView(WritingLevel.Hard, attempt);

        Assert.AreEqual(warning, view.CapWarning);
        CollectionAssert.Contains(view.Criteria.ToArray(), new PteCriterionChip("Form", form.ToString()));
        Assert.AreEqual(7, view.Criteria.Count);
    }

    [TestMethod]
    public void ReviewView_EssaySavedBeforeFormKeepsItsOldCriteriaAndWarning()
    {
        PteCriterionScore[] old = [new(PteCriterion.Content, 80)];
        var attempt = new PteAttempt { At = At, WordCount = 150, OverallScore = 50, CriterionScores = old, Review = new PteReview { CriterionScores = old } };

        var view = PteWritingPresentation.ReviewView(WritingLevel.Hard, attempt);

        Assert.AreEqual("Score capped at 50: write 200–300 words", view.CapWarning);
        Assert.AreEqual(5, view.Criteria.Count);
        Assert.IsFalse(view.Criteria.Any(chip => chip.Label is "Form" or "Linguistic range"));
    }

    private static WritingIssue Issue(WritingIssueType type, string original, string suggestion, WritingSkillTag? tag = null) =>
        new(type, original, suggestion, "why " + original) { Tag = tag ?? WritingSkillTags.DefaultFor(type) };

    [TestMethod]
    public void ReviewView_MistakesAreGroupedByTypeInTeachingOrder_TenseFirst_PunctuationLastAndMuted()
    {
        var attempt = ReviewedAttempt(At, 60, 60) with
        {
            Review = new PteReview
            {
                SentenceReviews =
                [
                    new PteSentenceReview("Yesterday i go shoping, it was fun", "Yesterday I went shopping. It was fun.")
                    {
                        Issues =
                        [
                            Issue(WritingIssueType.Punctuation, "i", "I"),
                            Issue(WritingIssueType.Spelling, "shoping", "shopping"),
                            Issue(WritingIssueType.Grammar, "go", "went", WritingSkillTag.Tense)
                        ]
                    },
                    new PteSentenceReview("Where you went?", "Where did you go?")
                    {
                        Issues =
                        [
                            Issue(WritingIssueType.WordOrder, "you went", "did you go"),
                            Issue(WritingIssueType.Grammar, "a", "the", WritingSkillTag.Article),
                            Issue(WritingIssueType.Vocabulary, "do", "make"),
                            Issue(WritingIssueType.MissingMeaning, "", "with my mum"),
                            Issue(WritingIssueType.ExtraMeaning, "very very", "very"),
                            Issue(WritingIssueType.Grammar, "is", "was", WritingSkillTag.Tense)
                        ]
                    }
                ]
            }
        };

        var view = PteWritingPresentation.ReviewView(WritingLevel.Easy, attempt);

        Assert.AreEqual("Mistakes to fix (8)", view.MistakesHeader, "punctuation is listed but not counted");
        CollectionAssert.AreEqual(
            new[] { "Tense & grammar", "Word order", "Vocabulary", "Spelling", "Missing or extra meaning", "Punctuation (does not lower the score)" },
            view.MistakeGroups.Select(group => group.Label).ToArray());
        CollectionAssert.AreEqual(new[] { false, false, false, false, false, true }, view.MistakeGroups.Select(group => group.Muted).ToArray());
        var grammar = view.MistakeGroups[0].Items;
        CollectionAssert.AreEqual(new[] { "go", "is", "a" }, grammar.Select(item => item.Original).ToArray(), "tense first, then by sentence");
        Assert.AreEqual(new PteMistakeRow("go", "went", "why go", "Sentence 1"), grammar[0]);
        Assert.AreEqual("Sentence 2", grammar[1].SentenceLabel);
        CollectionAssert.AreEqual(new[] { "", "very very" }, view.MistakeGroups[4].Items.Select(item => item.Original).ToArray());
    }

    [TestMethod]
    public void ReviewView_SentencesHaveHighlightedMistakesTheCorrectionWhenDifferentAndATickWhenCorrect()
    {
        var attempt = ReviewedAttempt(At, 60, 60) with
        {
            Review = new PteReview
            {
                SentenceReviews =
                [
                    new PteSentenceReview("I go to the park, it was fun", "I went to the park. It was fun.")
                    {
                        Issues = [Issue(WritingIssueType.Grammar, "go", "went"), Issue(WritingIssueType.Punctuation, ",", ".")]
                    },
                    new PteSentenceReview("It was fun.", "It was fun.")
                ]
            }
        };

        var view = PteWritingPresentation.ReviewView(WritingLevel.Easy, attempt);

        Assert.AreEqual(2, view.Sentences.Count);
        var first = view.Sentences[0];
        Assert.AreEqual(1, first.Number);
        Assert.IsFalse(first.IsCorrect);
        Assert.AreEqual("I went to the park. It was fun.", first.Corrected);
        CollectionAssert.AreEqual(
            new[]
            {
                new PteSentenceSegment("I ", false, false, string.Empty),
                new PteSentenceSegment("go", true, false, "Grammar: \"go\" → \"went\""),
                new PteSentenceSegment(" to the park", false, false, string.Empty),
                new PteSentenceSegment(",", true, true, "Punctuation: \",\" → \".\""),
                new PteSentenceSegment(" it was fun", false, false, string.Empty)
            },
            first.Segments.ToArray());
        var second = view.Sentences[1];
        Assert.AreEqual(2, second.Number);
        Assert.IsTrue(second.IsCorrect);
        Assert.AreEqual(string.Empty, second.Corrected, "an unchanged sentence shows no correction");
        CollectionAssert.AreEqual(new[] { new PteSentenceSegment("It was fun.", false, false, string.Empty) }, second.Segments.ToArray());
    }

    [TestMethod]
    public void ReviewView_PlanRowsShowTheLearnersSideColouredByStatus()
    {
        var attempt = ReviewedAttempt(At, 60, 60) with
        {
            Review = new PteReview
            {
                StructureComment = "Start with when.",
                ImprovedText = "Last weekend I went to the park.",
                Plan =
                [
                    new PtePlanStep("Opening", "Say when.", "Past simple", "Last Sunday I ...", "2", PtePlanStatus.Good, ""),
                    new PtePlanStep("Who", "Name them.", "Past simple", "I went with Lan.", "3–4", PtePlanStatus.NeedsWork, "Split sentence 3."),
                    new PtePlanStep("Habit", "Say what you usually do.", "Present simple", "I usually rest.", "", PtePlanStatus.Missing, "Add one sentence."),
                    new PtePlanStep("End", "Say how it felt.", "Past simple", "", "", PtePlanStatus.NeedsWork, "")
                ]
            }
        };

        var view = PteWritingPresentation.ReviewView(WritingLevel.Easy, attempt);

        Assert.AreEqual("Start with when.", view.StructureComment);
        Assert.AreEqual("Last weekend I went to the park.", view.ImprovedText);
        CollectionAssert.AreEqual(
            new[]
            {
                new PtePlanRow(1, "Opening", "Say when.", "Past simple", "Last Sunday I ...", PtePlanStatus.Good, "your sentence 2 · good"),
                new PtePlanRow(2, "Who", "Name them.", "Past simple", "I went with Lan.", PtePlanStatus.NeedsWork, "your sentences 3–4 · needs work: Split sentence 3."),
                new PtePlanRow(3, "Habit", "Say what you usually do.", "Present simple", "I usually rest.", PtePlanStatus.Missing, "missing: Add one sentence."),
                new PtePlanRow(4, "End", "Say how it felt.", "Past simple", "", PtePlanStatus.NeedsWork, "needs work")
            },
            view.Plan.ToArray());
    }

    [TestMethod]
    public void PlanStatusColor_IsGreenAmberRed()
    {
        Assert.AreEqual("#FF4ADE80", PteWritingPresentation.PlanStatusColor(PtePlanStatus.Good));
        Assert.AreEqual("#FFFBBF24", PteWritingPresentation.PlanStatusColor(PtePlanStatus.NeedsWork));
        Assert.AreEqual("#FFF87171", PteWritingPresentation.PlanStatusColor(PtePlanStatus.Missing));
    }

    [TestMethod]
    public void ReviewView_AnOldReviewHasNoPlanImprovedTextOrMistakes()
    {
        var attempt = new PteAttempt { At = At, WordCount = 60, OverallScore = 40, Review = new PteReview { OverallComment = "Ok.", ModelAnswer = "Model." } };

        var view = PteWritingPresentation.ReviewView(WritingLevel.Easy, attempt);

        Assert.AreEqual(0, view.MistakeGroups.Count);
        Assert.AreEqual(0, view.Sentences.Count);
        Assert.AreEqual(0, view.Tenses.Count);
        Assert.AreEqual(0, view.Plan.Count);
        Assert.AreEqual(string.Empty, view.StructureComment);
        Assert.AreEqual(string.Empty, view.ImprovedText);
        Assert.AreEqual("Model.", view.ModelAnswer);
    }

    [TestMethod]
    public void AttemptRows_AreNewestFirstNumberedInWritingOrderWithTheirReview()
    {
        var task = new PteTask
        {
            Level = WritingLevel.Easy,
            Attempts = [ReviewedAttempt(At.AddDays(1), 70, 60, "second"), ReviewedAttempt(At, 55, 60, "first")]
        };

        var rows = PteWritingPresentation.AttemptRows(task);

        Assert.AreEqual(2, rows.Count);
        Assert.AreEqual("second", rows[0].Text);
        StringAssert.StartsWith(rows[0].Label, "Attempt 2 · ");
        StringAssert.Contains(rows[0].Label, "70/100");
        StringAssert.StartsWith(rows[1].Label, "Attempt 1 · ");
        Assert.AreEqual("Practice score 70/100", rows[0].Review.Score);
        Assert.AreEqual("Last weekend I went to the park.", rows[1].Review.ModelAnswer);
    }

    [TestMethod]
    public void RevealedTips_FollowTheAvailableTiers()
    {
        var noVocabulary = new WritingTips([], "Use the past simple.", "Last weekend");

        CollectionAssert.AreEqual(new[] { "Guide: Use the past simple." }, PteWritingPresentation.RevealedTips(noVocabulary, 1).ToArray());
        CollectionAssert.AreEqual(
            new[] { "Guide: Use the past simple.", "Starter: Last weekend" },
            PteWritingPresentation.RevealedTips(noVocabulary, 2).ToArray());
        var all = new WritingTips([new WritingVocabularyHint("bà", "grandmother", "noun")], "Use the past simple.", "Last weekend");
        CollectionAssert.AreEqual(
            new[] { "Vocabulary: grandmother — bà", "Guide: Use the past simple.", "Starter: Last weekend" },
            PteWritingPresentation.RevealedTips(all, 3).ToArray());
        Assert.AreEqual(0, PteWritingPresentation.RevealedTips(all, 0).Count);
    }

    [TestMethod]
    public void RepeatedText_IsEmptyWhenNothingRepeats()
    {
        Assert.AreEqual(string.Empty, PteWritingPresentation.RepeatedText(new PteTask()));
        var issue = new WritingIssue(WritingIssueType.Grammar, "go", "went", "why") { Tag = WritingSkillTag.Tense, TopicKey = "past-simple" };
        PteAttempt With(DateTimeOffset at) => new()
        {
            At = at,
            Review = new PteReview { SentenceReviews = [new PteSentenceReview("s", "c") { Issues = [issue] }] }
        };
        var task = new PteTask { Attempts = [With(At), With(At.AddDays(1))] };
        var expected = "Repeated: " + string.Join(", ", PteTaskRules.RepeatedMistakes(task));
        Assert.AreEqual(expected, PteWritingPresentation.RepeatedText(task));
        Assert.AreNotEqual("Repeated: ", expected);
    }

    [TestMethod]
    public void NextTopic_UsesOnlySelectedTopics_AndSkipsTheLastOne()
    {
        var a = WritingTopics.BuiltIn[0].Key;
        var b = WritingTopics.BuiltIn[1].Key;
        var settings = AppSettings.Default with { SelectedWritingTopicKeys = [a, b] };
        for (var seed = 0; seed < 20; seed++)
        {
            Assert.AreEqual(b, PteWritingPresentation.NextTopic(settings, a, new Random(seed)).Key);
            Assert.AreEqual(a, PteWritingPresentation.NextTopic(settings, b, new Random(seed)).Key);
        }
    }

    [TestMethod]
    public void NextTopic_OneSelected_IsAlwaysThatTopic()
    {
        var a = WritingTopics.BuiltIn[2].Key;
        var settings = AppSettings.Default with { SelectedWritingTopicKeys = [a] };
        Assert.AreEqual(a, PteWritingPresentation.NextTopic(settings, a, new Random(1)).Key);
    }

    [TestMethod]
    public void NextTopic_NoneSelected_UsesBuiltInTopics()
    {
        var settings = AppSettings.Default with { SelectedWritingTopicKeys = [] };
        var keys = WritingTopics.BuiltIn.Select(topic => topic.Key).ToHashSet();
        for (var seed = 0; seed < 20; seed++)
            Assert.IsTrue(keys.Contains(PteWritingPresentation.NextTopic(settings, null, new Random(seed)).Key));
    }
}
