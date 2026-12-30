using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

/// <summary>
/// The UI-free flow of one PTE Writing practice: write a situation, reveal tips, check the text, save the attempt and
/// record its mistakes once, start the situation again, cancel or recover from an error without losing the text.
/// </summary>
[TestClass]
public sealed class PteWritingSessionTests
{
    private static readonly WritingTopic Daily = new("daily-life", "Daily life");
    private static readonly DateTimeOffset Start = new(2026, 11, 4, 9, 0, 0, TimeSpan.FromHours(7));

    private sealed class Clock
    {
        public DateTimeOffset Now = Start;
        public DateTimeOffset Read() => Now;
    }

    private static (PteWritingSession Session, FakeCoach Coach, PteWritingLibrary Library, WritingHistoryBook History, Clock Clock) Build(
        FakeCoach? coach = null)
    {
        var c = coach ?? new FakeCoach();
        var library = PteWritingLibrary.InMemory();
        var history = WritingHistoryBook.InMemory();
        var clock = new Clock();
        var session = new PteWritingSession(c, library, history, clock.Read);
        return (session, c, library, history, clock);
    }

    [TestMethod]
    public async Task NewSituation_ThenCheck_MovesThroughStatesAndSaves()
    {
        var (session, coach, library, _, _) = Build();
        var states = new List<PteWritingState>();
        session.Changed += () => states.Add(session.State);

        await session.NewSituationAsync(Daily, WritingLevel.Easy);
        Assert.AreEqual(PteWritingState.Writing, session.State);
        Assert.IsNotNull(session.Task);
        Assert.AreEqual(1, library.Current.Tasks.Count, "the situation is saved on generation");

        await session.CheckAsync("Last weekend I went to the park with my sister and we had a lot of fun together.");

        CollectionAssert.AreEqual(
            new[] { PteWritingState.Generating, PteWritingState.Writing, PteWritingState.Reviewing, PteWritingState.Reviewed },
            states.ToArray());
        Assert.IsNotNull(session.Review);
        var task = library.Current.Tasks.Single();
        Assert.AreEqual(1, task.Attempts.Count, "the attempt is saved under the situation");
        Assert.AreEqual(coach.LastText, task.Attempts[0].Text);
    }

    [TestMethod]
    public async Task NewSituation_PassesTopicLevelLanguageAndRecentTitles()
    {
        var (session, coach, _, _, _) = Build();
        session.Language = WritingExplanationLanguage.Native;

        await session.NewSituationAsync(Daily, WritingLevel.Hard);
        await session.NewSituationAsync(Daily, WritingLevel.Hard);

        var request = coach.Requests[1];
        Assert.AreEqual(Daily, request.Topic);
        Assert.AreEqual(WritingLevel.Hard, request.Level);
        Assert.AreEqual(WritingExplanationLanguage.Native, request.Language);
        CollectionAssert.AreEqual(new[] { "Situation 1" }, request.RecentTitles.ToArray(), "the shown title is not repeated");
    }

    [TestMethod]
    public async Task SecondNewSituation_SupersedesFirstAndIgnoresItsLateResult()
    {
        var coach = new FakeCoach { HoldGenerate = true };
        var (session, _, library, _, _) = Build(coach);

        var first = session.NewSituationAsync(Daily, WritingLevel.Easy);
        var second = session.NewSituationAsync(Daily, WritingLevel.Easy);
        Assert.IsTrue(coach.GenerateTokens[0].IsCancellationRequested, "the first request is cancelled");

        coach.CompleteGenerate(1, coach.TaskFor("Newer", WritingLevel.Easy, Daily));
        coach.CompleteGenerate(0, coach.TaskFor("Older", WritingLevel.Easy, Daily));
        await System.Threading.Tasks.Task.WhenAll(first, second);

        Assert.AreEqual("Newer", session.Task!.Title);
        Assert.AreEqual(PteWritingState.Writing, session.State);
        Assert.AreEqual(1, library.Current.Tasks.Count, "the stale situation is never saved");
        Assert.AreEqual("Newer", library.Current.Tasks.Single().Title);
    }

    [TestMethod]
    public async Task Check_SavesTheEssayFormScoreAndZeroesAShortEssay()
    {
        var (session, _, library, _, _) = Build();
        await session.NewSituationAsync(Daily, WritingLevel.Hard);

        await session.CheckAsync("This essay is far too short.");

        var attempt = library.Current.Tasks.Single().Attempts.Single();
        Assert.AreEqual(0, attempt.CriterionScores.Single(score => score.Criterion == PteCriterion.Form).Score);
        Assert.AreEqual(0, attempt.OverallScore);
    }

    [TestMethod]
    public async Task FailedReview_KeepsTheTypedTextAndSavesNothing()
    {
        var coach = new FakeCoach { ReviewFailure = new InvalidOperationException("The AI returned an invalid review. Please try again.") };
        var (session, _, library, history, _) = Build(coach);
        await session.NewSituationAsync(Daily, WritingLevel.Easy);

        await session.CheckAsync("My essay text that failed to review.");

        Assert.AreEqual(PteWritingState.Error, session.State);
        Assert.AreEqual("The AI returned an invalid review. Please try again.", session.Error);
        Assert.AreEqual("My essay text that failed to review.", session.Text, "the text is never lost on error");
        Assert.AreEqual(0, library.Current.Tasks.Single().Attempts.Count, "a failed review saves no attempt");
        Assert.AreEqual(0, history.ChecksToday, "a failed review records nothing in history");
    }

    [TestMethod]
    public async Task FailedGenerate_GoesToErrorWithAMessage()
    {
        var coach = new FakeCoach { GenerateFailure = new HttpRequestException("boom") };
        var (session, _, library, _, _) = Build(coach);

        await session.NewSituationAsync(Daily, WritingLevel.Easy);

        Assert.AreEqual(PteWritingState.Error, session.State);
        Assert.AreEqual(PteWritingSession.UnexpectedErrorMessage, session.Error);
        Assert.IsNull(session.Task);
        Assert.AreEqual(0, library.Current.Tasks.Count);
    }

    [TestMethod]
    public async Task Check_RecordsHistoryOnceAndFirstAttemptFlagIsCorrectOnRetry()
    {
        var (session, coach, library, history, _) = Build();
        await session.NewSituationAsync(Daily, WritingLevel.Easy);
        var taskId = session.Task!.Id;

        await session.CheckAsync("Last weekend I went to the park and I had a good time with all of my old friends.");
        Assert.AreEqual(1, history.ChecksToday, "the first attempt counts as a check");

        session.Retry(taskId);
        Assert.AreEqual(PteWritingState.Writing, session.State);
        Assert.IsNull(session.Text, "writing the situation again starts with an empty box");
        Assert.AreEqual(1, session.Task!.Attempts.Count, "the previous attempt is kept with the situation");

        await session.CheckAsync("This time I stayed home and I read a long book about the history of my city.");

        Assert.AreEqual(2, library.Current.Tasks.Single().Attempts.Count, "both attempts are saved");
        Assert.AreEqual(1, history.ChecksToday, "only the first attempt counts for the streak");
        Assert.AreEqual(2, coach.ReviewCalls);
    }

    [TestMethod]
    public async Task Check_AfterAReview_DoesNothing()
    {
        var (session, coach, library, history, _) = Build();
        await session.NewSituationAsync(Daily, WritingLevel.Easy);
        const string text = "Last weekend I went to the park and I had a good time with all of my old friends.";
        await session.CheckAsync(text);
        var changes = 0;
        session.Changed += () => changes++;

        await session.CheckAsync(text);

        Assert.AreEqual(PteWritingState.Reviewed, session.State);
        Assert.AreEqual(1, coach.ReviewCalls, "the reviewed text is not sent again");
        Assert.AreEqual(1, library.Current.Tasks.Single().Attempts.Count, "no duplicate attempt is saved");
        Assert.AreEqual(1, history.ChecksToday);
        Assert.AreEqual(0, changes);
    }

    [TestMethod]
    public async Task Reset_DropsTheSituationAndIgnoresTheInFlightReview()
    {
        var coach = new FakeCoach { HoldReview = true };
        var (session, _, library, _, _) = Build(coach);
        await session.NewSituationAsync(Daily, WritingLevel.Easy);
        var check = session.CheckAsync("Last weekend I went to the park with my sister.");

        session.Reset();
        coach.CompleteReview(coach.ReviewWith(90));
        await check;

        Assert.AreEqual(PteWritingState.Idle, session.State);
        Assert.IsNull(session.Task);
        Assert.IsNull(session.Review);
        Assert.IsNull(session.LastAttempt);
        Assert.AreEqual(0, session.TipsRevealed);
        Assert.AreEqual(0, library.Current.Tasks.Single().Attempts.Count, "the late review saves nothing");
        await session.CheckAsync("Another text");
        Assert.AreEqual(1, coach.ReviewCalls, "nothing is checked without a situation");
    }

    [TestMethod]
    public async Task Check_RecordsSecondsSpentSinceTheBoxFirstGotTextWhenTheTimerIsOn()
    {
        var (session, _, library, _, clock) = Build();
        session.TimerOn = true;
        await session.NewSituationAsync(Daily, WritingLevel.Easy);

        clock.Now = Start.AddSeconds(10);
        session.NoteTyping();
        clock.Now = Start.AddSeconds(100);
        await session.CheckAsync("Last weekend I went to the beach with my family and we swam in the sea all day.");

        Assert.AreEqual(90, library.Current.Tasks.Single().Attempts[0].SecondsSpent);
    }

    [TestMethod]
    public async Task Check_SecondsSpentIsNullWhenTheTimerIsOff()
    {
        var (session, _, library, _, clock) = Build();
        session.TimerOn = false;
        await session.NewSituationAsync(Daily, WritingLevel.Easy);
        session.NoteTyping();
        clock.Now = Start.AddSeconds(50);

        await session.CheckAsync("Last weekend I went to the market and bought some fresh fruit for my whole family.");

        Assert.IsNull(library.Current.Tasks.Single().Attempts[0].SecondsSpent);
    }

    [TestMethod]
    public async Task Check_RefusesEmptyTextWithoutCallingTheCoach()
    {
        var (session, coach, library, _, _) = Build();
        await session.NewSituationAsync(Daily, WritingLevel.Easy);

        await session.CheckAsync("   ");

        Assert.AreEqual(0, coach.ReviewCalls);
        Assert.AreEqual(AiPteWritingCoach.EmptyTextMessage, session.Error);
        Assert.AreEqual(0, library.Current.Tasks.Single().Attempts.Count);
    }

    [TestMethod]
    public async Task RevealTip_OpensInOrderAndStopsAtThreeThenResetsOnNewSituation()
    {
        var (session, _, _, _, _) = Build();
        Assert.IsFalse(session.RevealTip(), "no situation yet");

        await session.NewSituationAsync(Daily, WritingLevel.Easy);
        Assert.AreEqual(3, session.AvailableTips);
        Assert.IsTrue(session.RevealTip());
        Assert.IsTrue(session.RevealTip());
        Assert.IsTrue(session.RevealTip());
        Assert.IsFalse(session.RevealTip(), "there is no fourth tip");
        Assert.AreEqual(3, session.TipsRevealed);

        await session.CheckAsync("Last weekend I visited my grandmother in the countryside and helped her in the garden.");
        Assert.AreEqual(3, session.Task!.Attempts[0].TipsOpened, "the tips opened are saved with the attempt");

        await session.NewSituationAsync(Daily, WritingLevel.Easy);
        Assert.AreEqual(0, session.TipsRevealed, "a new situation starts with no tips open");
    }

    [TestMethod]
    public async Task Cancel_PendingCheckReturnsToWritingAndIgnoresLateReview()
    {
        var coach = new FakeCoach { HoldReview = true };
        var (session, _, library, _, _) = Build(coach);
        await session.NewSituationAsync(Daily, WritingLevel.Easy);
        var check = session.CheckAsync("Last weekend I went hiking in the hills with two of my closest school friends.");

        session.Cancel();
        coach.CompleteReview(coach.ReviewWith(80));
        await check;

        Assert.AreEqual(PteWritingState.Writing, session.State, "cancel returns to the previous stable state");
        Assert.IsNull(session.Review);
        Assert.AreEqual(0, library.Current.Tasks.Single().Attempts.Count, "a cancelled check saves nothing");
    }

    [TestMethod]
    public async Task Dispose_CancelsInFlightWorkAndStopsEvents()
    {
        var coach = new FakeCoach { HoldGenerate = true };
        var (session, _, _, _, _) = Build(coach);
        var events = 0;
        session.Changed += () => events++;
        var pending = session.NewSituationAsync(Daily, WritingLevel.Easy);
        var before = events;

        session.Dispose();
        coach.CompleteGenerate(0, coach.TaskFor("Late", WritingLevel.Easy, Daily));
        await pending;

        Assert.IsTrue(coach.GenerateTokens[0].IsCancellationRequested);
        Assert.AreEqual(before, events, "no events fire after dispose");
        Assert.IsNull(session.Task);
        await Assert.ThrowsExceptionAsync<ObjectDisposedException>(() => session.NewSituationAsync(Daily, WritingLevel.Easy));
    }

    [TestMethod]
    public async Task NativeLanguage_GoesWithEachRequestAndALaterChangeKeepsTheSituationUsable()
    {
        var (session, coach, _, _, _) = Build();
        session.NativeLanguage = "ko";
        await session.NewSituationAsync(Daily, WritingLevel.Easy);
        Assert.AreEqual("ko", coach.Requests.Single().NativeLanguage);

        session.NativeLanguage = "ja";
        await session.CheckAsync("I went home.");

        Assert.AreEqual("ja", coach.LastNativeLanguage);
        Assert.AreEqual(PteWritingState.Reviewed, session.State);
    }

    private sealed class FakeCoach : IPteWritingCoach
    {
        private readonly List<TaskCompletionSource<PteTask>> _pendingGenerates = [];
        private TaskCompletionSource<PteReview>? _pendingReview;
        private int _counter;

        public bool HoldGenerate { get; set; }
        public bool HoldReview { get; set; }
        public Exception? GenerateFailure { get; set; }
        public Exception? ReviewFailure { get; set; }
        public PteReview? NextReview { get; set; }
        public List<PteGenerateRequest> Requests { get; } = [];
        public List<CancellationToken> GenerateTokens { get; } = [];
        public int ReviewCalls { get; private set; }
        public string? LastText { get; private set; }
        public WritingExplanationLanguage LastLanguage { get; private set; }
        public string? LastNativeLanguage { get; private set; }

        public System.Threading.Tasks.Task<PteTask> GenerateAsync(PteGenerateRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            GenerateTokens.Add(cancellationToken);
            if (GenerateFailure is not null)
                return System.Threading.Tasks.Task.FromException<PteTask>(GenerateFailure);
            if (HoldGenerate)
            {
                var completion = new TaskCompletionSource<PteTask>(TaskCreationOptions.RunContinuationsAsynchronously);
                _pendingGenerates.Add(completion);
                return completion.Task;
            }

            return System.Threading.Tasks.Task.FromResult(TaskFor($"Situation {++_counter}", request.Level, request.Topic));
        }

        public void CompleteGenerate(int index, PteTask task) => _pendingGenerates[index].TrySetResult(task);

        public System.Threading.Tasks.Task<PteReview> ReviewAsync(PteTask task, string text, WritingExplanationLanguage language, CancellationToken cancellationToken = default,
            string nativeLanguage = MeaningLanguages.Vietnamese)
        {
            LastNativeLanguage = nativeLanguage;
            ReviewCalls++;
            LastText = text;
            LastLanguage = language;
            if (ReviewFailure is not null)
                return System.Threading.Tasks.Task.FromException<PteReview>(ReviewFailure);
            if (HoldReview)
            {
                _pendingReview = new TaskCompletionSource<PteReview>(TaskCreationOptions.RunContinuationsAsynchronously);
                return _pendingReview.Task;
            }

            return System.Threading.Tasks.Task.FromResult(NextReview ?? ReviewWith(80));
        }

        public void CompleteReview(PteReview review) => _pendingReview!.TrySetResult(review);

        public PteTask TaskFor(string title, WritingLevel level, WritingTopic topic) =>
            new()
            {
                Id = Guid.NewGuid(),
                CreatedAt = Start,
                TopicKey = topic.Key,
                TopicName = topic.Name,
                Level = level,
                Title = title,
                Situation = "About " + title,
                Points = ["Point 1", "Point 2"],
                Tips = new WritingTips(
                    [new WritingVocabularyHint("đi", "go", "verb")],
                    "Use the past simple.",
                    "Last weekend")
            };

        public PteReview ReviewWith(int score) =>
            new()
            {
                OverallComment = "Nice work.",
                CriterionScores =
                [
                    new PteCriterionScore(PteCriterion.GrammarTense, score),
                    new PteCriterionScore(PteCriterion.Vocabulary, score),
                    new PteCriterionScore(PteCriterion.Spelling, score),
                    new PteCriterionScore(PteCriterion.CoversPoints, score)
                ],
                SentenceReviews =
                [
                    new PteSentenceReview("I go there.", "I went there.")
                    {
                        Issues = [new WritingIssue(WritingIssueType.Grammar, "go", "went", "Use the past simple.") { TopicKey = "past-simple" }]
                    }
                ],
                TenseParts = [new PteTensePart("1", "Past simple", "A finished action.", false)],
                ModelAnswer = "I went there."
            };
    }
}
