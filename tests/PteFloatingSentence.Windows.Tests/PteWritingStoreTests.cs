using System.IO;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

/// <summary>The saved PTE Writing library: that a saved book is never lost, trimming on save, and change events.</summary>
[TestClass]
public sealed class PteWritingStoreTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 16, 9, 0, 0, TimeSpan.FromHours(7));

    private static PteTask Task(
        WritingLevel level,
        string topicKey,
        string topicName,
        string title,
        DateTimeOffset createdAt,
        Guid? id = null,
        IReadOnlyList<PteAttempt>? attempts = null) =>
        new()
        {
            Id = id ?? Guid.NewGuid(),
            CreatedAt = createdAt,
            TopicKey = topicKey,
            TopicName = topicName,
            Level = level,
            Title = title,
            Situation = "Write about " + title,
            Attempts = attempts ?? []
        };

    private static PteAttempt Attempt(DateTimeOffset at, int score, string text = "Some answer text.") =>
        new()
        {
            At = at,
            Text = text,
            WordCount = PteTaskRules.CountWords(text),
            OverallScore = score,
            CriterionScores = [new PteCriterionScore(PteCriterion.GrammarTense, score)]
        };

    private static string TempDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "pte-essays-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    [TestMethod]
    public void JsonStore_RoundTripsEveryField()
    {
        var directory = TempDirectory();
        try
        {
            var path = Path.Combine(directory, "writing-essays.json");
            var id = Guid.NewGuid();
            var library = new PteWritingLibrary(new JsonPteWritingStore(path), () => Now);
            library.AddTask(Task(WritingLevel.Medium, "work-email", "Work email", "Ask for a day off", Now, id) with
            {
                VietnameseTranslation = "Xin nghỉ",
                TranslationLanguage = "ko",
                Points = ["Say why", "Suggest a date"],
                ModelAnswer = "Dear manager...",
            });
            library.AddAttempt(id, Attempt(Now.AddMinutes(5), 82, "Dear manager, I would like a day off.") with
            {
                SecondsSpent = 300,
                TipsOpened = 2,
                Review = new PteReview { OverallComment = "Good.", ModelAnswer = "Dear manager..." }
            });

            var loaded = new JsonPteWritingStore(path).Load();

            var task = loaded.Tasks.Single();
            Assert.AreEqual(id, task.Id);
            Assert.AreEqual(WritingLevel.Medium, task.Level);
            Assert.AreEqual("work-email", task.TopicKey);
            Assert.AreEqual("Ask for a day off", task.Title);
            Assert.AreEqual("Xin nghỉ", task.VietnameseTranslation);
            Assert.AreEqual("ko", task.TranslationLanguage);
            CollectionAssert.AreEqual(new[] { "Say why", "Suggest a date" }, task.Points.ToArray());
            var attempt = task.Attempts.Single();
            Assert.AreEqual(82, attempt.OverallScore);
            Assert.AreEqual(300, attempt.SecondsSpent);
            Assert.AreEqual(2, attempt.TipsOpened);
            Assert.AreEqual("Good.", attempt.Review.OverallComment);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [DataTestMethod]
    [DataRow("", "vi")]
    [DataRow(",\"TranslationLanguage\":null", "vi")]
    [DataRow(",\"TranslationLanguage\":\"ko\"", "ko")]
    [DataRow(",\"TranslationLanguage\":\"xx\"", "vi")]
    [DataRow(",\"TranslationLanguage\":\"en\"", "vi")]
    public void Library_ReadsTheTranslationLanguageOfSavedSituations(string field, string expected)
    {
        var directory = TempDirectory();
        try
        {
            var path = Path.Combine(directory, "writing-essays.json");
            File.WriteAllText(path, "{\"Version\":1,\"Tasks\":[{\"Title\":\"T\",\"VietnameseTranslation\":\"x\"" + field + "}]}");

            var library = new PteWritingLibrary(new JsonPteWritingStore(path), () => Now);

            Assert.AreEqual(expected, library.Current.Tasks.Single().TranslationLanguage);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void JsonStore_KeepsABrokenFileAsideInsteadOfOverwritingIt()
    {
        var directory = TempDirectory();
        try
        {
            var path = Path.Combine(directory, "writing-essays.json");
            const string broken = "{ \"Tasks\": [ { \"CreatedAt\": \"not a date\" } ] }";
            File.WriteAllText(path, broken);
            var store = new JsonPteWritingStore(path);

            var library = new PteWritingLibrary(store, () => Now);
            library.AddTask(Task(WritingLevel.Easy, "daily", "Daily life", "A busy morning", Now));

            Assert.IsNotNull(store.BackupPath);
            Assert.AreEqual(broken, File.ReadAllText(store.BackupPath!), "the learner's old book is kept");
            StringAssert.Contains(Path.GetFileName(store.BackupPath!), "writing-essays.bad-");
            Assert.AreEqual(1, new JsonPteWritingStore(path).Load().Tasks.Count, "new work is saved in a fresh file");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void JsonStore_ALockedFileMakesTheRunReadOnlyWithoutThrowing()
    {
        var directory = TempDirectory();
        try
        {
            var path = Path.Combine(directory, "writing-essays.json");
            File.WriteAllText(path, "{ \"Tasks\": [] }");

            using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                var store = new JsonPteWritingStore(path);
                var loaded = store.Load();

                Assert.AreEqual(0, loaded.Tasks.Count);
                Assert.IsTrue(store.IsReadOnly, "a locked file makes the run read-only");

                // Saving must not throw and must not touch the locked file.
                store.Save(PteWritingBook.Empty with { Tasks = [Task(WritingLevel.Easy, "k", "n", "t", Now)] });
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void JsonStore_RoundTripsTheReviewV2Fields()
    {
        var directory = TempDirectory();
        try
        {
            var path = Path.Combine(directory, "writing-essays.json");
            var id = Guid.NewGuid();
            var library = new PteWritingLibrary(new JsonPteWritingStore(path), () => Now);
            library.AddTask(Task(WritingLevel.Easy, "daily-life", "Daily life", "My weekend", Now, id));
            library.AddAttempt(id, Attempt(Now.AddMinutes(5), 70) with
            {
                Review = new PteReview
                {
                    StructureComment = "Start with when.",
                    ImprovedText = "Last weekend I went to the park.",
                    TenseParts = [new PteTensePart("1", "Past simple", "finished", false) { Used = "Present simple" }],
                    Plan = [new PtePlanStep("Opening", "Say when", "Past simple", "Last Sunday I ...", "1–2", PtePlanStatus.NeedsWork, "Add the place.")]
                }
            });

            var review = new JsonPteWritingStore(path).Load().Tasks.Single().Attempts.Single().Review;

            Assert.AreEqual("Start with when.", review.StructureComment);
            Assert.AreEqual("Last weekend I went to the park.", review.ImprovedText);
            Assert.AreEqual("Present simple", review.TenseParts.Single().Used);
            Assert.AreEqual(
                new PtePlanStep("Opening", "Say when", "Past simple", "Last Sunday I ...", "1–2", PtePlanStatus.NeedsWork, "Add the place."),
                review.Plan.Single());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void Library_LoadsAnOldReviewWithoutTheV2Fields()
    {
        var directory = TempDirectory();
        try
        {
            var path = Path.Combine(directory, "writing-essays.json");
            File.WriteAllText(path,
                "{ \"Version\": 1, \"Tasks\": [ { \"Id\": \"11111111-1111-1111-1111-111111111111\", \"Title\": \"Old\", \"Attempts\": ["
                + " { \"At\": \"2026-10-16T09:00:00+07:00\", \"Text\": \"Old text.\", \"Review\": { \"OverallComment\": \"Ok.\","
                + "   \"TenseParts\": [ { \"SentenceRange\": \"1\", \"Tense\": \"Past simple\", \"Reason\": \"done\", \"UsedCorrectly\": false } ] } },"
                + " { \"At\": \"2026-10-17T09:00:00+07:00\", \"Text\": \"Null fields.\", \"Review\": { \"Plan\": null, \"StructureComment\": null, \"ImprovedText\": null,"
                + "   \"TenseParts\": [ { \"SentenceRange\": \"1\", \"Tense\": \"Past simple\", \"Reason\": \"done\", \"UsedCorrectly\": false, \"Used\": null } ] } } ] } ] }");

            var attempts = new PteWritingLibrary(new JsonPteWritingStore(path), () => Now).Current.Tasks.Single().Attempts;

            Assert.AreEqual(2, attempts.Count);
            foreach (var review in attempts.Select(attempt => attempt.Review))
            {
                Assert.AreEqual(0, review.Plan.Count);
                Assert.AreEqual(string.Empty, review.StructureComment);
                Assert.AreEqual(string.Empty, review.ImprovedText);
                Assert.AreEqual(string.Empty, review.TenseParts.Single().Used);
            }
            Assert.AreEqual("Ok.", attempts[0].Review.OverallComment);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void JsonStore_IgnoresUnknownFields()
    {
        var directory = TempDirectory();
        try
        {
            var path = Path.Combine(directory, "writing-essays.json");
            File.WriteAllText(path,
                "{ \"Version\": \"1\", \"Unknown\": 7, \"Tasks\": [ { \"Id\": \"11111111-1111-1111-1111-111111111111\", \"Level\": 1, \"Title\": \"Kept\", \"Mystery\": true } ] }");

            var loaded = new JsonPteWritingStore(path).Load();

            Assert.AreEqual("Kept", loaded.Tasks.Single().Title);
            Assert.AreEqual(WritingLevel.Medium, loaded.Tasks.Single().Level);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void Library_LoadsAFileWithNullMembersWithoutThrowing()
    {
        var directory = TempDirectory();
        try
        {
            var path = Path.Combine(directory, "writing-essays.json");
            const string nullTasks = "{ \"Version\": 1, \"Tasks\": null }";
            File.WriteAllText(path, nullTasks);
            Assert.AreEqual(0, new PteWritingLibrary(new JsonPteWritingStore(path), () => Now).Current.Tasks.Count);

            File.WriteAllText(path,
                "{ \"Version\": 1, \"Tasks\": [ null,"
                + " { \"Id\": \"11111111-1111-1111-1111-111111111111\", \"Title\": \"No attempts\", \"Attempts\": null, \"Tips\": null, \"Points\": null },"
                + " { \"Id\": \"22222222-2222-2222-2222-222222222222\", \"Title\": null, \"Attempts\": [ null,"
                + "   { \"At\": \"2026-10-16T09:00:00+07:00\", \"Text\": null, \"Review\": null, \"CriterionScores\": null } ] } ] }");

            var library = new PteWritingLibrary(new JsonPteWritingStore(path), () => Now);

            Assert.AreEqual(2, library.Current.Tasks.Count);
            var empty = library.Find(Guid.Parse("11111111-1111-1111-1111-111111111111"))!;
            Assert.AreEqual(0, empty.Attempts.Count);
            Assert.AreSame(WritingTips.Empty, empty.Tips);
            Assert.AreEqual(0, empty.Points.Count);
            var withAttempt = library.Find(Guid.Parse("22222222-2222-2222-2222-222222222222"))!;
            Assert.AreEqual(string.Empty, withAttempt.Title);
            var attempt = withAttempt.Attempts.Single();
            Assert.AreEqual(string.Empty, attempt.Text);
            Assert.AreSame(PteReview.Empty, attempt.Review);
            Assert.AreEqual(0, PteTaskRules.RepeatedMistakes(withAttempt).Count);
            Assert.AreEqual(1, library.Grouped(null, onlyNotPassed: false).Sum(group => group.Tasks.Count(task => task.Attempts.Count == 1)));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void Library_AppliesTrimOnSave()
    {
        var store = new InMemoryPteWritingStore();
        var library = new PteWritingLibrary(store, () => Now);
        var id = Guid.NewGuid();

        var attempts = Enumerable.Range(0, PteTaskRules.MaxAttemptsPerTask + 1)
            .Select(i => Attempt(Now.AddMinutes(i), 50, new string('a', PteTaskRules.MaxTextLength + 500)))
            .ToList();
        library.AddTask(Task(WritingLevel.Hard, "society", "Society", "Technology", Now, id, attempts));

        var task = library.Find(id)!;
        Assert.AreEqual(PteTaskRules.MaxAttemptsPerTask, task.Attempts.Count, "only the newest attempts are kept");
        Assert.AreEqual(PteTaskRules.MaxTextLength, task.Attempts[0].Text.Length, "each text is clipped");
    }

    [TestMethod]
    public void Library_RaisesChangedOncePerChangeAndNotForANoOp()
    {
        var store = new InMemoryPteWritingStore();
        var library = new PteWritingLibrary(store, () => Now);
        var changes = 0;
        void Handler() => changes++;
        library.Changed += Handler;
        try
        {
            var id = Guid.NewGuid();

            library.AddTask(Task(WritingLevel.Easy, "daily", "Daily life", "Morning", Now, id));
            Assert.AreEqual(1, changes);

            library.AddAttempt(Guid.NewGuid(), Attempt(Now, 70));
            library.DeleteTask(Guid.NewGuid());
            Assert.AreEqual(1, changes, "an unknown id is a no-op");
            Assert.AreEqual(1, store.SaveCount, "a no-op does not save");

            library.AddAttempt(id, Attempt(Now, 70));
            library.DeleteTask(id);
            Assert.AreEqual(3, changes);
        }
        finally
        {
            library.Changed -= Handler;
        }
    }

    [TestMethod]
    public void Library_AddTaskWithExistingIdThrows()
    {
        var library = new PteWritingLibrary(new InMemoryPteWritingStore(), () => Now);
        var id = Guid.NewGuid();
        library.AddTask(Task(WritingLevel.Easy, "daily", "Daily life", "One", Now, id));

        Assert.ThrowsException<InvalidOperationException>(() =>
            library.AddTask(Task(WritingLevel.Easy, "daily", "Daily life", "Two", Now, id)));
    }

    [TestMethod]
    public void Library_GroupedOrdersGroupsAndTasksByNewestActivity()
    {
        var library = new PteWritingLibrary(new InMemoryPteWritingStore(), () => Now);

        // Daily: an old task, plus a newer-created one.
        var dailyOld = Guid.NewGuid();
        library.AddTask(Task(WritingLevel.Easy, "daily", "Daily life", "Old daily", Now.AddDays(-5), dailyOld));
        library.AddTask(Task(WritingLevel.Easy, "daily", "Daily life", "New daily", Now.AddDays(-1), Guid.NewGuid()));
        // Travel: created in the middle, but with a very recent attempt -> most recent activity.
        var travel = Guid.NewGuid();
        library.AddTask(Task(WritingLevel.Easy, "travel", "Travel", "A trip", Now.AddDays(-3), travel));
        library.AddAttempt(travel, Attempt(Now, 60));

        var groups = library.Grouped(WritingLevel.Easy, onlyNotPassed: false);

        Assert.AreEqual("travel", groups[0].TopicKey, "the group with the newest attempt is first");
        Assert.AreEqual("daily", groups[1].TopicKey);
        Assert.AreEqual("New daily", groups[1].Tasks[0].Title, "tasks within a group are newest-activity first");
        Assert.AreEqual("Old daily", groups[1].Tasks[1].Title);
    }

    [TestMethod]
    public void Library_GroupedFiltersByLevelAndNotPassed()
    {
        var library = new PteWritingLibrary(new InMemoryPteWritingStore(), () => Now);
        var passed = Guid.NewGuid();
        library.AddTask(Task(WritingLevel.Easy, "daily", "Daily life", "Passed one", Now, passed));
        library.AddAttempt(passed, Attempt(Now.AddMinutes(1), PteTaskRules.PassScore));
        library.AddTask(Task(WritingLevel.Easy, "daily", "Daily life", "Open one", Now));
        library.AddTask(Task(WritingLevel.Hard, "society", "Society", "Essay one", Now));

        var easyOpen = library.Grouped(WritingLevel.Easy, onlyNotPassed: true);
        Assert.AreEqual(1, easyOpen.Count);
        Assert.AreEqual("Open one", easyOpen.Single().Tasks.Single().Title);

        var allLevels = library.Grouped(null, onlyNotPassed: false);
        Assert.AreEqual(2, allLevels.Count, "both topics across levels appear when unfiltered");
    }

    [TestMethod]
    public void Library_RecentTitlesAreNewestFirstForTheTopicAndLevel()
    {
        var library = new PteWritingLibrary(new InMemoryPteWritingStore(), () => Now);
        library.AddTask(Task(WritingLevel.Easy, "daily", "Daily life", "First", Now.AddDays(-2)));
        library.AddTask(Task(WritingLevel.Easy, "daily", "Daily life", "Second", Now.AddDays(-1)));
        library.AddTask(Task(WritingLevel.Easy, "travel", "Travel", "Other topic", Now));
        library.AddTask(Task(WritingLevel.Hard, "daily", "Daily life", "Other level", Now));

        var titles = library.RecentTitles("daily", WritingLevel.Easy, count: 10);

        CollectionAssert.AreEqual(new[] { "Second", "First" }, titles.ToArray());
    }

    [TestMethod]
    public void Library_RecentTitlesRespectsCount()
    {
        var library = new PteWritingLibrary(new InMemoryPteWritingStore(), () => Now);
        for (var i = 0; i < 5; i++)
            library.AddTask(Task(WritingLevel.Easy, "daily", "Daily life", $"Title {i}", Now.AddMinutes(i)));

        var titles = library.RecentTitles("daily", WritingLevel.Easy, count: 2);

        CollectionAssert.AreEqual(new[] { "Title 4", "Title 3" }, titles.ToArray());
    }
}
