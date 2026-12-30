using PteFloatingSentence.Core;

namespace PteFloatingSentence.Core.Tests;

[TestClass]
public sealed class StudyListRulesTests
{
    [TestMethod]
    public void CreateDefault_UsesLegacySentenceInMyFirstList()
    {
        var settings = StudyListRules.CreateDefault("A useful practice sentence.");

        Assert.AreEqual(2, settings.Version);
        Assert.AreEqual("My first list", settings.StudyLists.Single().Name);
        Assert.AreEqual("A useful practice sentence.", settings.StudyLists.Single().Sentences.Single().Text);
        Assert.IsTrue(settings.ShowSentenceOverlay);
        Assert.IsTrue(settings.ShowVocabularyCards);
    }

    [TestMethod]
    public void DisplayPreferences_DefaultToTrue()
    {
        var settings = new AppSettings();

        Assert.IsTrue(settings.ShowSentenceOverlay);
        Assert.IsTrue(settings.ShowVocabularyCards);
    }

    [TestMethod]
    public void ActiveList_InvalidActiveId_UsesFirstList()
    {
        var first = CreateList("First");
        var second = CreateList("Second");
        var settings = new AppSettings { StudyLists = [first, second], ActiveListId = Guid.NewGuid() };

        var active = StudyListRules.ActiveList(settings);

        Assert.AreEqual(first.Id, active.Id);
    }

    [TestMethod]
    public void Normalize_ClampsSentenceIndexes()
    {
        var tooHigh = CreateList("High", currentSentenceIndex: 8, sentences: [Sentence("one"), Sentence("two")]);
        var tooLow = CreateList("Low", currentSentenceIndex: -1, sentences: [Sentence("three")]);

        var normalized = StudyListRules.Normalize(new AppSettings { StudyLists = [tooHigh, tooLow], ActiveListId = tooHigh.Id });

        Assert.AreEqual(1, normalized.StudyLists[0].CurrentSentenceIndex);
        Assert.AreEqual(0, normalized.StudyLists[1].CurrentSentenceIndex);
    }

    [TestMethod]
    public void Normalize_PreservesPreviouslySavedPunctuationOnlySentence()
    {
        var list = CreateList("Legacy", sentences: [Sentence("!!!")]);
        var settings = new AppSettings { Sentence = "!!!", StudyLists = [list], ActiveListId = list.Id };

        var normalized = StudyListRules.Normalize(settings);

        Assert.AreEqual("!!!", normalized.StudyLists.Single().Sentences.Single().Text);
    }

    [TestMethod]
    public void MoveCurrentSentence_EmptyActiveList_ReturnsUnchangedSettings()
    {
        var emptyList = CreateList("Empty", currentSentenceIndex: 0, sentences: []);
        var settings = new AppSettings { StudyLists = [emptyList], ActiveListId = emptyList.Id };

        var moved = StudyListRules.MoveCurrentSentence(settings, 1);

        Assert.AreSame(settings, moved);
    }

    [TestMethod]
    public void ValidateList_InvalidSentence_ReturnsSentenceValidationError()
    {
        var result = StudyListRules.ValidateList(CreateList("Practice", sentences: [Sentence("")]));

        Assert.IsFalse(result.IsValid);
        Assert.AreEqual("Enter a sentence.", result.Error);
    }

    [TestMethod]
    public void ValidateList_PreviouslyStoredPunctuationOnlySentence_ReturnsValid()
    {
        var result = StudyListRules.ValidateList(CreateList("Legacy", sentences: [Sentence("!!!")]));

        Assert.IsTrue(result.IsValid);
    }

    [TestMethod]
    public void ValidateList_ThirtyOneWords_ReturnsWordLimitError()
    {
        var text = string.Join(' ', Enumerable.Repeat("word", 31));
        var result = StudyListRules.ValidateList(CreateList("Practice", sentences: [Sentence(text)]));

        Assert.IsFalse(result.IsValid);
        Assert.AreEqual("Use 30 words or fewer.", result.Error);
    }

    [TestMethod]
    public void Normalize_KeepsAStoredThirtyWordSentence()
    {
        var text = string.Join(' ', Enumerable.Repeat("word", 30));
        var list = CreateList("Practice", sentences: [Sentence(text)]);
        var settings = AppSettings.Default with { ActiveListId = list.Id, StudyLists = [list] };

        Assert.AreEqual(text, StudyListRules.ActiveList(StudyListRules.Normalize(settings)).Sentences.Single().Text);
    }

    [TestMethod]
    public void Normalize_RepairsMissingAndDuplicateIds()
    {
        var duplicateId = Guid.NewGuid();
        var duplicatedSentenceId = Guid.NewGuid();
        var first = new StudyList(duplicateId, "One", 0, [new StudySentence(duplicatedSentenceId, "one")]);
        var second = new StudyList(duplicateId, "Two", 0, [new StudySentence(duplicatedSentenceId, "two"), new StudySentence(Guid.Empty, "three")]);

        var normalized = StudyListRules.Normalize(new AppSettings { StudyLists = [first, second], ActiveListId = duplicateId });
        var lists = normalized.StudyLists;
        var sentenceIds = lists.SelectMany(list => list.Sentences).Select(sentence => sentence.Id).ToList();

        Assert.AreEqual(2, lists.Select(list => list.Id).Distinct().Count());
        Assert.IsTrue(lists.All(list => list.Id != Guid.Empty));
        Assert.AreEqual(sentenceIds.Count, sentenceIds.Distinct().Count());
        Assert.IsTrue(sentenceIds.All(id => id != Guid.Empty));
    }

    [TestMethod]
    public void MoveCurrentSentence_WrapsWithoutChangingCompletion()
    {
        var moved = StudyListRules.MoveCurrentSentence(SettingsWith("one", "two"), -1);
        var list = StudyListRules.ActiveList(moved);

        Assert.AreEqual(1, list.CurrentSentenceIndex);
        Assert.IsFalse(list.Sentences[1].IsCompleted);
    }

    [TestMethod]
    public void MarkSentenceCompleted_UpdatesSpecifiedSentenceWithoutAlteringOthersOrIndex()
    {
        var sentence1 = Sentence("one");
        var sentence2 = Sentence("two");
        var list = CreateList("Practice", currentSentenceIndex: 1, sentences: [sentence1, sentence2]);
        var settings = new AppSettings { StudyLists = [list], ActiveListId = list.Id };

        var updated = StudyListRules.MarkSentenceCompleted(settings, list.Id, sentence1.Id, true);
        var updatedList = updated.StudyLists.Single(l => l.Id == list.Id);

        Assert.AreEqual(1, updatedList.CurrentSentenceIndex);
        Assert.IsTrue(updatedList.Sentences.Single(s => s.Id == sentence1.Id).IsCompleted);
        Assert.IsFalse(updatedList.Sentences.Single(s => s.Id == sentence2.Id).IsCompleted);
    }


    private static AppSettings SettingsWith(params string[] sentenceTexts)
    {
        var list = CreateList("Practice", sentences: sentenceTexts.Select(Sentence).ToList());
        return new AppSettings { StudyLists = [list], ActiveListId = list.Id };
    }

    private static StudyList CreateList(
        string name,
        int currentSentenceIndex = 0,
        IReadOnlyList<StudySentence>? sentences = null) =>
        new(Guid.NewGuid(), name, currentSentenceIndex, sentences ?? []);

    private static StudySentence Sentence(string text) => new(Guid.NewGuid(), text);
}
