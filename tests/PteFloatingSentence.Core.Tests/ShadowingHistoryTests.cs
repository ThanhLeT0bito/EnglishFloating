using System.Text.Json;

namespace PteFloatingSentence.Core.Tests;

[TestClass]
public sealed class ShadowingHistoryTests
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();
    private string FilePath => Path.Combine(_directory.FullName, "history.json");
    private static readonly DateTimeOffset Start = new(2026, 12, 31, 9, 0, 0, TimeSpan.FromHours(7));
    private static PronunciationReport Report(params PronunciationWord[] words) => new(80.5, 72, 83, 91, words);

    [TestCleanup]
    public void Cleanup() => _directory.Delete(recursive: true);

    [TestMethod]
    public void RescoringReplacesTheTakeAndItsWeakWordsAcrossRestarts()
    {
        var id = Guid.NewGuid();
        new ShadowingHistory(FilePath).Save(id, "Try again.", Report(new PronunciationWord("try", 50, "None")), Start);
        var later = Start.AddMinutes(1);
        new ShadowingHistory(FilePath).Save(id, "Try again.", Report(new PronunciationWord("again", 60, "None")), later);

        var reopened = new ShadowingHistory(FilePath);
        var score = reopened.Scores.Single();
        Assert.AreEqual(new ShadowingScore(id, "Try again.", later, 80.5, 72, 83, 91), score);
        Assert.AreEqual(TimeSpan.Zero, score.At.Offset);
        Assert.AreEqual(new WeakWord("again", 1, later), reopened.WeakWords.Single());
        reopened.Clear();
        Assert.AreEqual(0, new ShadowingHistory(FilePath).Scores.Count);
        Assert.AreEqual(0, reopened.WeakWords.Count);
    }

    [TestMethod]
    public void CountsEachReferenceWordOncePerTakeAndRanksByCountThenRecency()
    {
        var history = new ShadowingHistory(FilePath);
        history.Save(Guid.NewGuid(), "Don’t stop, stop! Wait here or go.", Report(
            new("don't", 69.9, "None"), new("STOP!", 90, "Mispronunciation"), new("stop", 40, "None"),
            new("wait", 70, "None"), new("here", 0, "Omission"), new("or", 0, "Insertion"),
            new("private", 10, "None"), new("secret", 0, "Insertion")), Start);
        history.Save(Guid.NewGuid(), "Stop.", Report(new PronunciationWord("stop", 10, "None")), Start.AddMinutes(1));
        history.Save(Guid.NewGuid(), "Go!", Report(new PronunciationWord("go", 40, "None")), Start.AddMinutes(2));

        CollectionAssert.AreEqual(new[] {
            new WeakWord("stop", 2, Start.AddMinutes(1)), new WeakWord("go", 1, Start.AddMinutes(2)),
            new WeakWord("don't", 1, Start)
        }, new ShadowingHistory(FilePath).WeakWords.ToArray());
        var json = File.ReadAllText(FilePath);
        Assert.IsFalse(json.Contains("private") || json.Contains("secret") || json.Contains("Insertion"));
    }

    [TestMethod]
    public void KeepsOnlyNewestHundredByTimeIncludingTheirWordCounts()
    {
        var history = new ShadowingHistory();
        for (int i = 100; i >= 0; i--)
            history.Save(Guid.NewGuid(), "Go", Report(new PronunciationWord("go", 50, "None")), Start.AddMinutes(i));

        CollectionAssert.AreEqual(Enumerable.Range(1, 100).Reverse().Select(i => Start.AddMinutes(i)).ToArray(),
            history.Scores.Select(score => score.At).ToArray());
        Assert.AreEqual(100, history.WeakWords.Single().Count);
        history.Clear();
        Assert.AreEqual(0, history.Scores.Count);
    }

    [TestMethod]
    [DataRow("{")]
    [DataRow("null")]
    [DataRow("[null]")]
    [DataRow("[{}]")]
    public void InvalidFileIsPreservedUntilExplicitlyCleared(string json)
    {
        File.WriteAllText(FilePath, json);
        var history = new ShadowingHistory(FilePath);
        Assert.ThrowsException<JsonException>(() => _ = history.Scores);
        Assert.ThrowsException<JsonException>(() => history.Save(Guid.NewGuid(), "Go", Report(), Start));
        Assert.AreEqual(json, File.ReadAllText(FilePath));
        history.Clear();
        Assert.AreEqual(0, history.Scores.Count);
    }

    [TestMethod]
    public void RejectsOutOfRangeScoresAndUnrelatedWordsOnDisk()
    {
        var history = new ShadowingHistory(FilePath);
        history.Save(Guid.NewGuid(), "Go", Report(new PronunciationWord("go", 50, "None")), Start);
        var json = File.ReadAllText(FilePath);
        File.WriteAllText(FilePath, json.Replace("80.5", "101"));
        Assert.ThrowsException<JsonException>(() => _ = history.Scores);
        File.WriteAllText(FilePath, json.Replace("go", "private"));
        Assert.ThrowsException<JsonException>(() => _ = history.WeakWords);
    }

    [TestMethod]
    public void RejectsDuplicateTakeIdsInsteadOfInflatingCounts()
    {
        var history = new ShadowingHistory(FilePath);
        history.Save(Guid.NewGuid(), "Go", Report(new PronunciationWord("go", 50, "None")), Start);
        var item = File.ReadAllText(FilePath)[1..^1];
        File.WriteAllText(FilePath, $"[{item},{item}]");
        Assert.ThrowsException<JsonException>(() => _ = history.WeakWords);
    }

    [TestMethod]
    public void RejectsInvalidScoresBeforeWriting()
    {
        var history = new ShadowingHistory(FilePath);
        Assert.ThrowsException<JsonException>(() =>
            history.Save(Guid.NewGuid(), "Go", Report() with { Accuracy = double.NaN }, Start));
        Assert.IsFalse(File.Exists(FilePath));
    }

    [TestMethod]
    public void FailedWriteDoesNotAddAScore()
    {
        File.WriteAllText(FilePath, "blocked");
        var history = new ShadowingHistory(Path.Combine(FilePath, "scores.json"));
        Assert.ThrowsException<IOException>(() => history.Save(Guid.NewGuid(), "Go", Report(), Start));
        File.Delete(FilePath);
        Assert.AreEqual(0, history.Scores.Count);
    }
}
