namespace PteFloatingSentence.Core.Tests;

[TestClass]
public sealed class PteTaskRulesTests
{
    private static readonly DateTimeOffset Base = new(2026, 11, 4, 8, 0, 0, TimeSpan.Zero);

    private static WritingIssue Issue(WritingSkillTag tag, string? topicKey = null, WritingIssueType type = WritingIssueType.Grammar) =>
        new(type, "x", "y", "why") { Tag = tag, TopicKey = topicKey };

    private static PteAttempt Attempt(DateTimeOffset at, int score, params WritingIssue[] issues) =>
        new()
        {
            At = at,
            OverallScore = score,
            Review = new PteReview { SentenceReviews = [new PteSentenceReview("s", "c") { Issues = issues }] }
        };

    private static PteTask Task(Guid id, DateTimeOffset created, params PteAttempt[] attempts) =>
        new() { Id = id, CreatedAt = created, Level = WritingLevel.Easy, Attempts = attempts };

    // ----- Format -----

    [TestMethod]
    public void Format_EasyHasTargetRangeFormBandMinutesAndWeights()
    {
        var easy = PteTaskRules.Format(WritingLevel.Easy);

        Assert.AreEqual(WritingLevel.Easy, easy.Level);
        Assert.AreEqual(40, easy.MinWords);
        Assert.AreEqual(80, easy.MaxWords);
        Assert.AreEqual(40, easy.FormMinWords);
        Assert.AreEqual(80, easy.FormMaxWords);
        Assert.AreEqual(10, easy.Minutes);
        CollectionAssert.AreEqual(
            new[]
            {
                (PteCriterion.GrammarTense, 50),
                (PteCriterion.Vocabulary, 20),
                (PteCriterion.Spelling, 15),
                (PteCriterion.CoversPoints, 15)
            },
            easy.Criteria.ToArray());
        Assert.AreEqual(100, easy.Criteria.Sum(c => c.Weight));
    }

    [TestMethod]
    public void Format_EmailTargetRangeDiffersFromNoPenaltyFormBand()
    {
        var email = PteTaskRules.Format(WritingLevel.Medium);

        Assert.AreEqual(80, email.MinWords);
        Assert.AreEqual(120, email.MaxWords);
        Assert.AreEqual(50, email.FormMinWords);
        Assert.AreEqual(120, email.FormMaxWords);
        Assert.AreEqual(9, email.Minutes);
        CollectionAssert.AreEqual(
            new[]
            {
                (PteCriterion.CoversPoints, 25),
                (PteCriterion.FormatTone, 15),
                (PteCriterion.Grammar, 30),
                (PteCriterion.Vocabulary, 15),
                (PteCriterion.Spelling, 15)
            },
            email.Criteria.ToArray());
        Assert.AreEqual(100, email.Criteria.Sum(c => c.Weight));
    }

    [TestMethod]
    public void Format_EssayTargetRangeEqualsFormBandAndWeights()
    {
        var essay = PteTaskRules.Format(WritingLevel.Hard);

        Assert.AreEqual(200, essay.MinWords);
        Assert.AreEqual(300, essay.MaxWords);
        Assert.AreEqual(200, essay.FormMinWords);
        Assert.AreEqual(300, essay.FormMaxWords);
        Assert.AreEqual(20, essay.Minutes);
        CollectionAssert.AreEqual(
            new[]
            {
                (PteCriterion.Content, 6),
                (PteCriterion.Form, 2),
                (PteCriterion.StructureCoherence, 6),
                (PteCriterion.Grammar, 2),
                (PteCriterion.GeneralLinguisticRange, 6),
                (PteCriterion.VocabularyRange, 2),
                (PteCriterion.Spelling, 2)
            },
            essay.Criteria.ToArray());
        Assert.AreEqual(26, essay.Criteria.Sum(c => c.Weight), "Pearson's maximum essay points");
    }

    // ----- CountWords -----

    [TestMethod]
    public void CountWords_EmptyAndWhitespaceAreZero()
    {
        Assert.AreEqual(0, PteTaskRules.CountWords(null));
        Assert.AreEqual(0, PteTaskRules.CountWords(""));
        Assert.AreEqual(0, PteTaskRules.CountWords("   \t\r\n "));
        Assert.AreEqual(0, PteTaskRules.CountWords("-- , . !"));
    }

    [TestMethod]
    public void CountWords_ContractionsHyphensAndNumbersAreOneWord()
    {
        Assert.AreEqual(1, PteTaskRules.CountWords("don't"));
        Assert.AreEqual(1, PteTaskRules.CountWords("don’t"));
        Assert.AreEqual(1, PteTaskRules.CountWords("well-known"));
        Assert.AreEqual(1, PteTaskRules.CountWords("2025"));
    }

    [TestMethod]
    public void CountWords_CountsRunsInASentence()
    {
        Assert.AreEqual(6, PteTaskRules.CountWords("I don't like well-known 2025 cars."));
    }

    // ----- RangeState -----

    [TestMethod]
    public void RangeState_UsesTargetRangeBoundaries()
    {
        Assert.AreEqual(PteRangeState.Below, PteTaskRules.RangeState(39, WritingLevel.Easy));
        Assert.AreEqual(PteRangeState.Inside, PteTaskRules.RangeState(40, WritingLevel.Easy));
        Assert.AreEqual(PteRangeState.Inside, PteTaskRules.RangeState(80, WritingLevel.Easy));
        Assert.AreEqual(PteRangeState.Above, PteTaskRules.RangeState(81, WritingLevel.Easy));
    }

    [TestMethod]
    public void RangeState_EmailUsesTargetRangeNotFormBand()
    {
        // 60 words is below the 80-120 target even though it is inside the 50-120 form band.
        Assert.AreEqual(PteRangeState.Below, PteTaskRules.RangeState(60, WritingLevel.Medium));
    }

    // ----- OverallScore -----

    [TestMethod]
    public void OverallScore_IsTheWeightedAverageOverTheLevelCriteria()
    {
        IReadOnlyList<PteCriterionScore> scores =
        [
            new(PteCriterion.GrammarTense, 80),
            new(PteCriterion.Vocabulary, 60),
            new(PteCriterion.Spelling, 40),
            new(PteCriterion.CoversPoints, 100)
        ];

        // (80*50 + 60*20 + 40*15 + 100*15) / 100 = 73
        Assert.AreEqual(73, PteTaskRules.OverallScore(scores, 50, WritingLevel.Easy));
    }

    [TestMethod]
    public void OverallScore_RoundsAwayFromZero()
    {
        // 75*50/100 = 37.5 -> 38
        IReadOnlyList<PteCriterionScore> scores = [new(PteCriterion.GrammarTense, 75)];
        Assert.AreEqual(38, PteTaskRules.OverallScore(scores, 50, WritingLevel.Easy));
    }

    [TestMethod]
    public void OverallScore_MissingCriterionCountsZero()
    {
        // Only GrammarTense scored; the other 50 weight contributes 0 -> 100*50/100 = 50.
        IReadOnlyList<PteCriterionScore> scores = [new(PteCriterion.GrammarTense, 100)];
        Assert.AreEqual(50, PteTaskRules.OverallScore(scores, 50, WritingLevel.Easy));
    }

    [TestMethod]
    public void OverallScore_CappedAtFormCapOutsideFormBand()
    {
        IReadOnlyList<PteCriterionScore> perfect =
        [
            new(PteCriterion.GrammarTense, 100),
            new(PteCriterion.Vocabulary, 100),
            new(PteCriterion.Spelling, 100),
            new(PteCriterion.CoversPoints, 100)
        ];

        Assert.AreEqual(100, PteTaskRules.OverallScore(perfect, 40, WritingLevel.Easy), "at MinWords");
        Assert.AreEqual(100, PteTaskRules.OverallScore(perfect, 80, WritingLevel.Easy), "at MaxWords");
        Assert.AreEqual(PteTaskRules.FormCap, PteTaskRules.OverallScore(perfect, 39, WritingLevel.Easy), "below MinWords");
        Assert.AreEqual(PteTaskRules.FormCap, PteTaskRules.OverallScore(perfect, 81, WritingLevel.Easy), "above MaxWords");
    }

    [TestMethod]
    public void OverallScore_EmailNotCappedInsideFormBandButBelowTarget()
    {
        IReadOnlyList<PteCriterionScore> perfect =
        [
            new(PteCriterion.CoversPoints, 100),
            new(PteCriterion.FormatTone, 100),
            new(PteCriterion.Grammar, 100),
            new(PteCriterion.Vocabulary, 100),
            new(PteCriterion.Spelling, 100)
        ];

        // 60 words: below the 80-120 target, but inside the 50-120 form band -> no cap.
        Assert.AreEqual(100, PteTaskRules.OverallScore(perfect, 60, WritingLevel.Medium));
        // 49 words: below the form band -> capped.
        Assert.AreEqual(PteTaskRules.FormCap, PteTaskRules.OverallScore(perfect, 49, WritingLevel.Medium));
    }

    private static readonly PteCriterionScore[] PerfectEssay =
    [
        new(PteCriterion.Content, 100),
        new(PteCriterion.StructureCoherence, 100),
        new(PteCriterion.Grammar, 100),
        new(PteCriterion.GeneralLinguisticRange, 100),
        new(PteCriterion.VocabularyRange, 100),
        new(PteCriterion.Spelling, 100)
    ];

    [DataTestMethod]
    [DataRow(119, 0, 0)]
    [DataRow(120, 50, 96)]
    [DataRow(199, 50, 96)]
    [DataRow(200, 100, 100)]
    [DataRow(300, 100, 100)]
    [DataRow(301, 50, 96)]
    [DataRow(380, 50, 96)]
    [DataRow(381, 0, 0)]
    public void OverallScore_EssayLengthGivesFormPointsOrZeroesTheEssay(int words, int form, int overall)
    {
        Assert.AreEqual(form, PteTaskRules.EssayFormScore(words));
        Assert.AreEqual(overall, PteTaskRules.OverallScore(PerfectEssay, words, WritingLevel.Hard));
    }

    [TestMethod]
    public void OverallScore_EssayUsesPearsonPoints()
    {
        PteCriterionScore[] scores =
        [
            new(PteCriterion.Content, 67),
            new(PteCriterion.StructureCoherence, 50),
            new(PteCriterion.Grammar, 0),
            new(PteCriterion.GeneralLinguisticRange, 50),
            new(PteCriterion.VocabularyRange, 50),
            new(PteCriterion.Spelling, 0)
        ];

        // 4 + 2 (Form) + 3 + 0 + 3 + 1 + 0 = 13 of 26.
        Assert.AreEqual(50, PteTaskRules.OverallScore(scores, 250, WritingLevel.Hard));
    }

    [TestMethod]
    public void OverallScore_EssayWithoutContentPointsIsZero()
    {
        var offTopic = PerfectEssay.Select(score => score.Criterion == PteCriterion.Content ? score with { Score = 0 } : score).ToArray();
        Assert.AreEqual(0, PteTaskRules.OverallScore(offTopic, 250, WritingLevel.Hard));
    }

    [TestMethod]
    public void WithForm_ScoresTheEssayTextAndLeavesOtherLevelsAlone()
    {
        static int Form(string text) =>
            PteTaskRules.WithForm(PerfectEssay, text, WritingLevel.Hard).Single(score => score.Criterion == PteCriterion.Form).Score;
        var words = string.Join(" ", Enumerable.Repeat("word", 250));

        Assert.AreEqual(100, Form(words + "."));
        Assert.AreEqual(0, Form(words), "no punctuation");
        Assert.AreEqual(0, Form(words.ToUpperInvariant() + "."), "capital letters only");
        Assert.AreEqual(50, Form(string.Join(" ", Enumerable.Repeat("word", 150)) + "."));
        Assert.AreEqual(0, PteTaskRules.OverallScore(PteTaskRules.WithForm(PerfectEssay, words, WritingLevel.Hard), 250, WritingLevel.Hard));
        Assert.AreSame(PerfectEssay, PteTaskRules.WithForm(PerfectEssay, words, WritingLevel.Medium));
    }

    [TestMethod]
    public void OverallScore_EmptyScoresAreZero()
    {
        Assert.AreEqual(0, PteTaskRules.OverallScore([], 50, WritingLevel.Easy));
        Assert.AreEqual(0, PteTaskRules.OverallScore(null, 50, WritingLevel.Easy));
    }

    // ----- Best / Latest / IsPassed / TrendText -----

    [TestMethod]
    public void BestLatestAndPassed()
    {
        var task = Task(Guid.NewGuid(), Base,
            Attempt(Base, 55),
            Attempt(Base.AddMinutes(10), 85),
            Attempt(Base.AddMinutes(20), 72));

        Assert.AreEqual(85, PteTaskRules.Best(task));
        Assert.AreEqual(72, PteTaskRules.Latest(task));
        Assert.IsTrue(PteTaskRules.IsPassed(task));
    }

    [TestMethod]
    public void NotPassedBelowPassScoreAndEmptyTaskIsZero()
    {
        var below = Task(Guid.NewGuid(), Base, Attempt(Base, 74));
        Assert.IsFalse(PteTaskRules.IsPassed(below));

        var empty = Task(Guid.NewGuid(), Base);
        Assert.AreEqual(0, PteTaskRules.Best(empty));
        Assert.AreEqual(0, PteTaskRules.Latest(empty));
        Assert.AreEqual(string.Empty, PteTaskRules.TrendText(empty));
    }

    [TestMethod]
    public void TrendText_ShowsLastFiveOldestToNewest()
    {
        var task = Task(Guid.NewGuid(), Base,
            Attempt(Base.AddMinutes(1), 40),
            Attempt(Base.AddMinutes(2), 55),
            Attempt(Base.AddMinutes(3), 60),
            Attempt(Base.AddMinutes(4), 72),
            Attempt(Base.AddMinutes(5), 80),
            Attempt(Base.AddMinutes(6), 85));

        Assert.AreEqual("55 → 60 → 72 → 80 → 85", PteTaskRules.TrendText(task));
    }

    // ----- RepeatedMistakes -----

    [TestMethod]
    public void RepeatedMistakes_TagsAndTopicsInBothOfTheLastTwoAttempts()
    {
        var task = Task(Guid.NewGuid(), Base,
            Attempt(Base.AddMinutes(1), 50, Issue(WritingSkillTag.WordChoice)), // oldest, ignored
            Attempt(Base.AddMinutes(2), 55,
                Issue(WritingSkillTag.Tense, "past-simple"),
                Issue(WritingSkillTag.Article)),
            Attempt(Base.AddMinutes(3), 60,
                Issue(WritingSkillTag.Tense, "past-simple"),
                Issue(WritingSkillTag.Spelling)));

        var repeated = PteTaskRules.RepeatedMistakes(task);

        // Tense and Past simple appear in both last two; Article only in the prev, Spelling only in the last.
        CollectionAssert.AreEqual(new[] { "Tense", "Past simple" }, repeated.ToArray());
    }

    [TestMethod]
    public void RepeatedMistakes_ExcludePunctuationAndNeedTwoAttempts()
    {
        var single = Task(Guid.NewGuid(), Base, Attempt(Base, 50, Issue(WritingSkillTag.Tense)));
        Assert.AreEqual(0, PteTaskRules.RepeatedMistakes(single).Count);

        var task = Task(Guid.NewGuid(), Base,
            Attempt(Base.AddMinutes(1), 50, Issue(WritingSkillTag.Other, type: WritingIssueType.Punctuation)),
            Attempt(Base.AddMinutes(2), 55, Issue(WritingSkillTag.Other, type: WritingIssueType.Punctuation)));
        Assert.AreEqual(0, PteTaskRules.RepeatedMistakes(task).Count);
    }

    // ----- AddAttempt -----

    [TestMethod]
    public void AddAttempt_AppendsToTheMatchingTaskOnly()
    {
        var a = Task(Guid.NewGuid(), Base);
        var b = Task(Guid.NewGuid(), Base);
        var book = new PteWritingBook { Tasks = [a, b] };

        var updated = PteTaskRules.AddAttempt(book, b.Id, Attempt(Base.AddMinutes(1), 70));

        Assert.AreEqual(0, updated.Tasks.Single(t => t.Id == a.Id).Attempts.Count);
        Assert.AreEqual(1, updated.Tasks.Single(t => t.Id == b.Id).Attempts.Count);
    }

    [TestMethod]
    public void AddAttempt_UnknownTaskLeavesBookUnchanged()
    {
        var book = new PteWritingBook { Tasks = [Task(Guid.NewGuid(), Base)] };
        var updated = PteTaskRules.AddAttempt(book, Guid.NewGuid(), Attempt(Base, 70));
        Assert.AreEqual(0, updated.Tasks[0].Attempts.Count);
    }

    // ----- Trim -----

    [TestMethod]
    public void Trim_KeepsTwentyNewestAttemptsPerTask()
    {
        var attempts = Enumerable.Range(0, 25).Select(i => Attempt(Base.AddMinutes(i), i)).ToArray();
        var book = new PteWritingBook { Tasks = [Task(Guid.NewGuid(), Base, attempts)] };

        var trimmed = PteTaskRules.Trim(book).Tasks[0].Attempts;

        Assert.AreEqual(PteTaskRules.MaxAttemptsPerTask, trimmed.Count);
        Assert.IsFalse(trimmed.Any(a => a.At == Base), "oldest attempt dropped");
        Assert.IsTrue(trimmed.Any(a => a.At == Base.AddMinutes(24)), "newest attempt kept");
    }

    [TestMethod]
    public void Trim_KeepsThreeHundredTasksByLatestActivityDroppingOldest()
    {
        var oldest = Task(Guid.NewGuid(), Base); // no attempts -> activity is CreatedAt (earliest)
        var tasks = new List<PteTask> { oldest };
        for (var i = 1; i <= 300; i++)
            tasks.Add(Task(Guid.NewGuid(), Base.AddMinutes(i)));
        var book = new PteWritingBook { Tasks = tasks };

        var trimmed = PteTaskRules.Trim(book);

        Assert.AreEqual(PteTaskRules.MaxTasks, trimmed.Tasks.Count);
        Assert.IsFalse(trimmed.Tasks.Any(t => t.Id == oldest.Id), "task with the oldest activity dropped");
    }

    [TestMethod]
    public void Trim_LatestActivityUsesNewestAttemptNotCreatedTime()
    {
        // A task created long ago but written to recently must outrank a newer, untouched task.
        var oldCreatedActiveTask = Task(Guid.NewGuid(), Base, Attempt(Base.AddDays(10), 80));
        var tasks = new List<PteTask> { oldCreatedActiveTask };
        for (var i = 1; i <= 300; i++)
            tasks.Add(Task(Guid.NewGuid(), Base.AddMinutes(i)));
        var book = new PteWritingBook { Tasks = tasks };

        var trimmed = PteTaskRules.Trim(book);

        Assert.IsTrue(trimmed.Tasks.Any(t => t.Id == oldCreatedActiveTask.Id), "recently written task kept");
    }

    [TestMethod]
    public void Trim_CutsTextAtMaxTextLength()
    {
        var longText = new string('a', PteTaskRules.MaxTextLength + 500);
        var attempt = Attempt(Base, 70) with { Text = longText };
        var book = new PteWritingBook { Tasks = [Task(Guid.NewGuid(), Base, attempt)] };

        var trimmed = PteTaskRules.Trim(book).Tasks[0].Attempts[0];

        Assert.AreEqual(PteTaskRules.MaxTextLength, trimmed.Text.Length);
    }

    // ----- IsOutsideForm -----

    [TestMethod]
    public void IsOutsideForm_UsesEachLevelsFormBandIncludingEasy()
    {
        Assert.IsTrue(PteTaskRules.IsOutsideForm(39, WritingLevel.Easy));
        Assert.IsFalse(PteTaskRules.IsOutsideForm(40, WritingLevel.Easy));
        Assert.IsFalse(PteTaskRules.IsOutsideForm(80, WritingLevel.Easy));
        Assert.IsTrue(PteTaskRules.IsOutsideForm(81, WritingLevel.Easy));
        Assert.IsTrue(PteTaskRules.IsOutsideForm(49, WritingLevel.Medium));
        Assert.IsFalse(PteTaskRules.IsOutsideForm(50, WritingLevel.Medium));
        Assert.IsTrue(PteTaskRules.IsOutsideForm(301, WritingLevel.Hard));
        Assert.IsFalse(PteTaskRules.IsOutsideForm(200, WritingLevel.Hard));
    }

    [TestMethod]
    public void OverallScore_CapsExactlyWhenIsOutsideFormSaysSo()
    {
        var perfect = new[]
        {
            new PteCriterionScore(PteCriterion.GrammarTense, 100),
            new PteCriterionScore(PteCriterion.Vocabulary, 100),
            new PteCriterionScore(PteCriterion.Spelling, 100),
            new PteCriterionScore(PteCriterion.CoversPoints, 100)
        };
        foreach (var words in new[] { 0, 30, 39, 40, 60, 80, 81, 200 })
        {
            var expected = PteTaskRules.IsOutsideForm(words, WritingLevel.Easy) ? PteTaskRules.FormCap : 100;
            Assert.AreEqual(expected, PteTaskRules.OverallScore(perfect, words, WritingLevel.Easy), $"{words} words");
        }
    }

    // ----- Normalize -----

    [TestMethod]
    public void Normalize_NullBookOrNullTaskListIsEmpty()
    {
        Assert.AreEqual(0, PteTaskRules.Normalize(null).Tasks.Count);
        Assert.AreEqual(0, PteTaskRules.Normalize(new PteWritingBook { Tasks = null! }).Tasks.Count);
    }

    [TestMethod]
    public void Normalize_DefaultsTheReviewV2FieldsForOldOrNullData()
    {
        PteAttempt With(PteReview review) => new() { At = Base, Text = "t", Review = review };
        var book = new PteWritingBook
        {
            Tasks =
            [
                new PteTask
                {
                    Id = Guid.NewGuid(),
                    Attempts =
                    [
                        With(new PteReview
                        {
                            Plan = null!,
                            StructureComment = null!,
                            ImprovedText = null!,
                            TenseParts = [new PteTensePart("1", "Past simple", "why", false) { Used = null! }]
                        }),
                        With(new PteReview
                        {
                            Plan =
                            [
                                null!,
                                new PtePlanStep(null!, null!, null!, null!, null!, PtePlanStatus.Missing, null!),
                                new PtePlanStep("Opening", "Say when", "Past simple", "Last Sunday I ...", "1", PtePlanStatus.Good, "")
                            ]
                        })
                    ]
                }
            ]
        };

        var attempts = PteTaskRules.Normalize(book).Tasks.Single().Attempts;

        var old = attempts[0].Review;
        Assert.AreEqual(0, old.Plan.Count);
        Assert.AreEqual(string.Empty, old.StructureComment);
        Assert.AreEqual(string.Empty, old.ImprovedText);
        Assert.AreEqual(string.Empty, old.TenseParts.Single().Used);
        Assert.AreEqual(string.Empty, new PteTensePart("1", "Past simple", "why", true).Used, "Used defaults to empty");
        var plan = attempts[1].Review.Plan;
        Assert.AreEqual(2, plan.Count, "the null step is dropped");
        Assert.AreEqual(string.Empty, plan[0].Step);
        Assert.AreEqual(string.Empty, plan[0].Says);
        Assert.AreEqual(string.Empty, plan[0].Tense);
        Assert.AreEqual(string.Empty, plan[0].Example);
        Assert.AreEqual(string.Empty, plan[0].LearnerSentences);
        Assert.AreEqual(string.Empty, plan[0].Note);
        Assert.AreEqual(PtePlanStatus.Missing, plan[0].Status);
        Assert.AreEqual("Opening", plan[1].Step);
    }

    [TestMethod]
    public void Normalize_DropsNullTasksAndAttemptsAndDefaultsNullMembers()
    {
        var keptId = Guid.NewGuid();
        var book = new PteWritingBook
        {
            Tasks =
            [
                null!,
                new PteTask
                {
                    Id = keptId,
                    TopicKey = null!,
                    TopicName = null!,
                    Title = null!,
                    Situation = null!,
                    VietnameseTranslation = null!,
                    ModelAnswer = null!,
                    Points = [null!, "Say why"],
                    Tips = null!,
                    Attempts =
                    [
                        null!,
                        new PteAttempt { At = Base, Text = null!, CriterionScores = null!, Review = null! },
                        new PteAttempt
                        {
                            At = Base.AddMinutes(1),
                            Text = "Second",
                            CriterionScores = [null!, new PteCriterionScore(PteCriterion.Spelling, 70)],
                            Review = new PteReview
                            {
                                OverallComment = null!,
                                ModelAnswer = null!,
                                CriterionScores = null!,
                                SentenceReviews =
                                [
                                    null!,
                                    new PteSentenceReview(null!, null!)
                                    {
                                        Issues = [null!, new WritingIssue(WritingIssueType.Grammar, null!, null!, null!)]
                                    }
                                ],
                                TenseParts = [null!, new PteTensePart(null!, null!, null!, true)],
                                NotReviewed = null!
                            }
                        }
                    ]
                },
                new PteTask { Id = Guid.NewGuid(), Attempts = null!, Points = null!, Tips = new WritingTips(null!, null!, null!) }
            ]
        };

        var normalized = PteTaskRules.Normalize(book);

        Assert.AreEqual(2, normalized.Tasks.Count, "the null situation is dropped");
        var task = normalized.Tasks[0];
        Assert.AreEqual(keptId, task.Id);
        Assert.AreEqual(string.Empty, task.TopicKey);
        Assert.AreEqual(string.Empty, task.TopicName);
        Assert.AreEqual(string.Empty, task.Title);
        Assert.AreEqual(string.Empty, task.Situation);
        Assert.AreEqual(string.Empty, task.VietnameseTranslation);
        Assert.AreEqual(string.Empty, task.ModelAnswer);
        CollectionAssert.AreEqual(new[] { "Say why" }, task.Points.ToArray());
        Assert.AreSame(WritingTips.Empty, task.Tips);
        Assert.AreEqual(2, task.Attempts.Count, "the null attempt is dropped");
        var first = task.Attempts[0];
        Assert.AreEqual(string.Empty, first.Text);
        Assert.AreEqual(0, first.CriterionScores.Count);
        Assert.AreSame(PteReview.Empty, first.Review);
        var second = task.Attempts[1];
        Assert.AreEqual(1, second.CriterionScores.Count);
        Assert.AreEqual(string.Empty, second.Review.OverallComment);
        Assert.AreEqual(string.Empty, second.Review.ModelAnswer);
        Assert.AreEqual(0, second.Review.CriterionScores.Count);
        Assert.AreEqual(0, second.Review.NotReviewed.Count);
        var sentence = second.Review.SentenceReviews.Single();
        Assert.AreEqual(string.Empty, sentence.Sentence);
        Assert.AreEqual(string.Empty, sentence.Corrected);
        var issue = sentence.Issues.Single();
        Assert.AreEqual(string.Empty, issue.Original);
        Assert.AreEqual(string.Empty, issue.Suggestion);
        Assert.AreEqual(string.Empty, issue.Explanation);
        var tense = second.Review.TenseParts.Single();
        Assert.AreEqual(string.Empty, tense.SentenceRange);
        Assert.AreEqual(string.Empty, tense.Tense);
        Assert.AreEqual(string.Empty, tense.Reason);
        var other = normalized.Tasks[1];
        Assert.AreEqual(0, other.Attempts.Count);
        Assert.AreEqual(0, other.Points.Count);
        Assert.AreEqual(0, other.Tips.Vocabulary.Count);
        Assert.AreEqual(string.Empty, other.Tips.Grammar);
        Assert.AreEqual(string.Empty, other.Tips.Starter);

        // The normalized book is safe for every rule that walks it.
        Assert.AreEqual(2, PteTaskRules.Trim(normalized).Tasks.Single(t => t.Id == keptId).Attempts.Count);
        Assert.AreEqual(0, PteTaskRules.RepeatedMistakes(task).Count);
    }
}
