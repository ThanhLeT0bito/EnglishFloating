using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Mac.Tests;

public sealed partial class SentenceWindowRenderTests
{
    private static readonly WritingMistake TrainerMistake = new(DateTimeOffset.Now, WritingPracticeMode.Translate,
        WritingIssueType.Grammar, WritingSkillTag.Tense, "deploy", "deployed", "Use past tense", "Source",
        "Yesterday we deploy the fix.", "Yesterday we deployed the fix.");

    [TestMethod]
    public void PhaseOneTrainerLaunchesOfflineAndSkipsWithoutSaving()
    {
        var history = new WritingHistoryBook(new InMemoryWritingHistoryStore(new() { Mistakes = [TrainerMistake] }));
        var page = new ReviewSettingsPage(history);
        void Click(string label) => page.GetLogicalDescendants().OfType<Button>().Single(b => Equals(b.Content, label))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Click("Practise mistakes");
        Click("Skip");
        Assert.AreEqual(0, history.Current.TrainerReviews.Count);
        Click("Back to Writing");
        Click("Practise mistakes");
        var answer = page.GetLogicalDescendants().OfType<TextBox>().Single();
        answer.Text = "deployed";
        Click("Check");
        Click("Try a new sentence");
        answer.Text = "tested";
        Click("Check");
        Click("Next");
        Assert.AreEqual(TrainerOutcome.Transferred, history.Current.TrainerReviews.Single().Outcome);
        Assert.AreEqual(1, history.Current.Mistakes.Count);
        Assert.AreEqual(0, history.Current.Reviews.Count);
        Assert.AreEqual(0, history.Current.Checks.Count);
    }

    [TestMethod]
    public void PhaseOneTrainerRejectsDuplicateWritesAndClearedMistakes()
    {
        var store = new InMemoryWritingHistoryStore(new() { Mistakes = [TrainerMistake] });
        var history = new WritingHistoryBook(store);
        var id = Guid.NewGuid();
        var key = MistakeTrainer.Key(TrainerMistake);
        Assert.IsNotNull(history.TryRecordTrainer(id, key, TrainerOutcome.Recalled));
        Assert.IsNotNull(history.TryRecordTrainer(id, key, TrainerOutcome.Missed));
        Assert.AreEqual(1, store.SaveCount);
        history.Clear();
        Assert.IsNull(history.TryRecordTrainer(Guid.NewGuid(), key, TrainerOutcome.Missed));
        Assert.AreEqual(0, history.Current.TrainerReviews.Count);
    }

    [TestMethod]
    public void PhaseOneTrainerDoesNotAdvanceWhenStoreFails()
    {
        var history = new WritingHistoryBook(new UnwritableTrainerStore());
        Assert.IsNull(history.TryRecordTrainer(Guid.NewGuid(), MistakeTrainer.Key(TrainerMistake), TrainerOutcome.Missed));
        Assert.AreEqual(0, history.Current.TrainerReviews.Count);
    }

    [TestMethod]
    public void PhaseOneTrainerNeverSendsHistoryAndKeepsDraftOnOfflineFailure()
    {
        var history = new WritingHistoryBook(new InMemoryWritingHistoryStore(new() { Mistakes = [TrainerMistake] }));
        var coach = new OfflineTrainerCoach();
        var view = new MistakeTrainerView(history, new(TrainerMistake, 1), Guid.NewGuid(), _ => Assert.Fail(), coach,
            AppSettings.Default with { WritingExplanationLanguage = WritingExplanationLanguage.Vietnamese });
        void Click(string label) => view.GetLogicalDescendants().OfType<Button>().Single(b => Equals(b.Content, label))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Click("Show correction");
        Click("Try a new sentence");
        var answer = view.GetLogicalDescendants().OfType<TextBox>().Single();
        answer.Text = "testing";
        Assert.IsNull(coach.Request);
        Click("Generate with Gemini");
        Assert.AreEqual("testing", answer.Text);
        Assert.IsNotNull(coach.Request);
        Assert.AreEqual(0, coach.Request.TopicNames.Count);
        Assert.AreEqual(0, coach.Request.RecentVietnamese.Count);
        Assert.AreEqual(WritingSkillTag.Tense, coach.Request.FocusTags.Single());
        Assert.AreEqual(WritingExplanationLanguage.Vietnamese, coach.Request.Language);
        Assert.AreEqual(0, history.Current.TrainerReviews.Count);
    }

    [TestMethod]
    public void PhaseOneTrainerIgnoresLateReplies()
    {
        var history = new WritingHistoryBook(new InMemoryWritingHistoryStore(new() { Mistakes = [TrainerMistake] }));
        var coach = new OfflineTrainerCoach { Pending = new() };
        var session = new MistakeTrainerSession(history, coach, null);
        session.Advance("", reveal: true);
        session.Advance("");
        var request = session.GenerateAsync();
        session.Cancel();
        Assert.IsTrue(coach.Token.IsCancellationRequested);
        coach.Pending.SetResult(new WritingPrompt("Late", "Answer", "", WritingLevel.Easy, WritingTips.Empty));
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.IsTrue(request.IsCompletedSuccessfully);
        Assert.IsFalse(request.Result);
        Assert.AreEqual(TransferExamples.PastSimple.Prompt, session.Prompt);
    }

    private sealed class OfflineTrainerCoach : IWritingCoach
    {
        public WritingRequest? Request { get; private set; }
        public TaskCompletionSource<WritingPrompt>? Pending { get; init; }
        public CancellationToken Token { get; private set; }

        public Task<WritingPrompt> GenerateAsync(WritingRequest request, CancellationToken cancellationToken = default)
        {
            Request = request;
            Token = cancellationToken;
            return Pending?.Task ?? Task.FromException<WritingPrompt>(new IOException());
        }

        public Task<WritingFeedback> CheckAsync(WritingPrompt prompt, string translation,
            WritingExplanationLanguage language, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    }

    private sealed class UnwritableTrainerStore : IWritingHistoryStore
    {
        public WritingHistory Load() => new() { Mistakes = [TrainerMistake] };
        public void Save(WritingHistory history) => throw new IOException();
    }
}
