using PteFloatingSentence.Core;

namespace PteFloatingSentence.Windows.Tests;

[TestClass]
public class StudyListDraftWritingTests
{
    [TestMethod]
    public void WritingPreferences_AreEditedAndSaved()
    {
        AppSettings? saved = null;
        var draft = new StudyListDraft(AppSettings.Default, settings => saved = settings);

        var added = draft.AddWritingTopic("Job interviews");
        var key = draft.Settings.CustomWritingTopics.Single().Key;
        draft.ToggleWritingTopic(key);
        draft.ToggleWritingTopic("it-work");
        draft.SetWritingLevel(WritingLevel.Hard);
        draft.SetWritingExplanationLanguage(WritingExplanationLanguage.Native);
        draft.Save();

        Assert.IsTrue(added.IsValid);
        Assert.IsNotNull(saved);
        CollectionAssert.AreEqual(new[] { key, "it-work" }, saved!.SelectedWritingTopicKeys.ToArray());
        Assert.AreEqual(WritingLevel.Hard, saved.WritingLevel);
        Assert.AreEqual(WritingExplanationLanguage.Native, saved.WritingExplanationLanguage);
    }

    [TestMethod]
    public void SavingATwentyFiveWordWritingAnswer_AddsItToTheStudyList()
    {
        AppSettings? saved = null;
        var draft = new StudyListDraft(AppSettings.Default, settings => saved = settings);
        var answer = string.Join(' ', Enumerable.Range(1, 25).Select(i => $"word{i}")) + ".";
        var listId = draft.Settings.ActiveListId;

        var result = draft.AddSentenceToList(listId, answer);

        Assert.IsTrue(result.IsValid, result.Error);
        Assert.IsTrue(draft.Save().IsValid);
        Assert.AreEqual(answer, saved!.StudyLists.Single(list => list.Id == listId).Sentences[^1].Text);
    }

    [TestMethod]
    public void AddWritingTopic_InvalidNameLeavesDraftUnchanged()
    {
        var draft = new StudyListDraft(AppSettings.Default, _ => { });

        var result = draft.AddWritingTopic("Working in IT");

        Assert.IsFalse(result.IsValid);
        Assert.AreEqual(0, draft.Settings.CustomWritingTopics.Count);
    }

    [TestMethod]
    public void RemoveWritingTopic_ClearsSelection()
    {
        var draft = new StudyListDraft(AppSettings.Default, _ => { });
        draft.AddWritingTopic("Job interviews");
        var key = draft.Settings.CustomWritingTopics.Single().Key;
        draft.ToggleWritingTopic(key);

        draft.RemoveWritingTopic(key);

        Assert.AreEqual(0, draft.Settings.CustomWritingTopics.Count);
        Assert.AreEqual(0, draft.Settings.SelectedWritingTopicKeys.Count);
    }

    [TestMethod]
    public void UpdateSettingsFromApp_CopiesWritingPreferences()
    {
        var draft = new StudyListDraft(AppSettings.Default, _ => { });
        var app = WritingTopicRules.ToggleSelection(AppSettings.Default, "travel") with { WritingLevel = WritingLevel.Easy };

        draft.UpdateSettingsFromApp(app);

        CollectionAssert.AreEqual(new[] { "travel" }, draft.Settings.SelectedWritingTopicKeys.ToArray());
        Assert.AreEqual(WritingLevel.Easy, draft.Settings.WritingLevel);
    }
    [TestMethod]
    public void AddSentenceToList_AppendsWithoutChangingSelection()
    {
        var draft = new StudyListDraft(AppSettings.Default, _ => { });
        var other = draft.CreateList();
        var first = draft.Settings.StudyLists[0];
        draft.SelectList(first.Id);

        var result = draft.AddSentenceToList(other.Id, "  There was a traffic jam this morning.  ");

        Assert.IsTrue(result.IsValid);
        Assert.AreEqual(first.Id, draft.SelectedListId);
        var saved = draft.Settings.StudyLists.Single(list => list.Id == other.Id).Sentences.Single();
        Assert.AreEqual("There was a traffic jam this morning.", saved.Text);
    }

    [TestMethod]
    public void AddSentenceToList_RejectsDuplicateTooLongAndUnknownList()
    {
        var draft = new StudyListDraft(AppSettings.Default, _ => { });
        var listId = draft.Settings.StudyLists[0].Id;
        draft.AddSentenceToList(listId, "I got to the office late.");

        var duplicate = draft.AddSentenceToList(listId, "i got to the office   late.");
        var tooLong = draft.AddSentenceToList(listId, string.Join(' ', Enumerable.Repeat("word", 31)));
        var unknown = draft.AddSentenceToList(Guid.NewGuid(), "Hello there.");

        Assert.AreEqual("This sentence is already in the list.", duplicate.Error);
        Assert.IsFalse(tooLong.IsValid);
        Assert.AreEqual("Choose a study list.", unknown.Error);
        Assert.AreEqual(2, draft.Settings.StudyLists[0].Sentences.Count);
    }

    [TestMethod]
    public void AiProviderAndKeyFlags_AreEditedInDraft()
    {
        var draft = new StudyListDraft(AppSettings.Default, _ => { });

        draft.SetAiProvider(AiProvider.Claude);
        draft.SetProviderKeyConfigured(AiProvider.Claude, true);
        draft.SetAiProvider((AiProvider)99);

        Assert.AreEqual(AiProvider.Gemini, draft.Settings.AiProvider);
        Assert.IsTrue(draft.Settings.ClaudeApiKeyConfigured);
    }

    [TestMethod]
    public void NativeLanguage_SurvivesAnOpenSettingsWindow()
    {
        var draft = new StudyListDraft(AppSettings.Default, _ => { });
        draft.SetNativeLanguage("ko");

        draft.UpdateSettingsFromApp(AppSettings.Default with { WritingLevel = WritingLevel.Easy });
        Assert.AreEqual("ko", draft.Settings.NativeLanguage, "an unsaved choice is kept");

        draft.UpdateSettingsFromApp(AppSettings.Default with { NativeLanguage = "ja" });
        Assert.AreEqual("ja", draft.Settings.NativeLanguage, "a change made in the app is taken in");
    }
}
