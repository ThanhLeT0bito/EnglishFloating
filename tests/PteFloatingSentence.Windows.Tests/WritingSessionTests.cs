using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

[TestClass]
public sealed class WritingSessionTests
{
    private static readonly string[] Topics = ["Traffic & transport"];

    private static WritingPrompt PromptFor(string vietnamese, WritingTips? tips = null) =>
        new(vietnamese, "There was a traffic jam this morning.", "Traffic & transport", WritingLevel.Medium,
            tips ?? new WritingTips([new("kẹt xe", "traffic jam", "noun")], "Use the past simple.", "There was"));

    private static WritingFeedback FeedbackWith(int score) =>
        new(score, WritingFeedbackRules.VerdictFor(score), "There was a traffic jam this morning.", null, "Nice.", []);

    [TestMethod]
    public async Task Generate_ThenCheck_MovesThroughStates()
    {
        var coach = new FakeCoach();
        using var session = new WritingSession(coach);
        var states = new List<WritingSessionState>();
        session.StateChanged += () => states.Add(session.State);

        await session.GenerateAsync(Topics, WritingLevel.Medium, WritingExplanationLanguage.English);
        await session.CheckAsync("  There was traffic jam.  ", WritingExplanationLanguage.Native);

        CollectionAssert.AreEqual(
            new[] { WritingSessionState.Generating, WritingSessionState.Answering, WritingSessionState.Checking, WritingSessionState.Reviewed },
            states.ToArray());
        Assert.AreEqual("There was traffic jam.", session.LastAnswer);
        Assert.AreEqual("There was traffic jam.", coach.LastAnswer);
        Assert.AreEqual(WritingExplanationLanguage.Native, coach.LastLanguage);
        Assert.AreEqual(85, session.Feedback!.Score);
        Assert.IsNull(session.Error);
    }

    [TestMethod]
    public async Task Generate_PassesTopicsLevelLanguageAndRecentSentences()
    {
        var coach = new FakeCoach();
        using var session = new WritingSession(coach);

        await session.GenerateAsync(Topics, WritingLevel.Hard, WritingExplanationLanguage.Native);
        await session.GenerateAsync(Topics, WritingLevel.Hard, WritingExplanationLanguage.Native);

        var request = coach.Requests[1];
        CollectionAssert.AreEqual(Topics, request.TopicNames.ToArray());
        Assert.AreEqual(WritingLevel.Hard, request.Level);
        Assert.AreEqual(WritingExplanationLanguage.Native, request.Language);
        CollectionAssert.AreEqual(new[] { "Câu 1" }, request.RecentVietnamese.ToArray());
    }

    [TestMethod]
    public async Task RecentVietnamese_KeepsLastTwentyNewestLast()
    {
        var coach = new FakeCoach();
        using var session = new WritingSession(coach);

        for (var i = 0; i < 25; i++)
            await session.GenerateAsync(Topics, WritingLevel.Easy, WritingExplanationLanguage.English);

        Assert.AreEqual(WritingSession.RecentCapacity, session.RecentVietnamese.Count);
        Assert.AreEqual("Câu 6", session.RecentVietnamese[0]);
        Assert.AreEqual("Câu 25", session.RecentVietnamese[^1]);
    }

    [TestMethod]
    public async Task NewGenerate_SupersedesPendingOneAndIgnoresItsLateResult()
    {
        var coach = new FakeCoach { HoldGenerate = true };
        using var session = new WritingSession(coach);

        var first = session.GenerateAsync(Topics, WritingLevel.Medium, WritingExplanationLanguage.English);
        var second = session.GenerateAsync(Topics, WritingLevel.Medium, WritingExplanationLanguage.English);
        Assert.IsTrue(coach.GenerateTokens[0].IsCancellationRequested);

        coach.CompleteGenerate(1, PromptFor("Câu mới"));
        coach.CompleteGenerate(0, PromptFor("Câu cũ"));
        await Task.WhenAll(first, second);

        Assert.AreEqual("Câu mới", session.Prompt!.Vietnamese);
        Assert.AreEqual(WritingSessionState.Answering, session.State);
        CollectionAssert.AreEqual(new[] { "Câu mới" }, session.RecentVietnamese.ToArray());
    }

    [TestMethod]
    public async Task Check_RefusesEmptyAnswerWithoutCallingCoach()
    {
        var coach = new FakeCoach();
        using var session = new WritingSession(coach);
        await session.GenerateAsync(Topics, WritingLevel.Medium, WritingExplanationLanguage.English);

        await session.CheckAsync("   ", WritingExplanationLanguage.English);

        Assert.AreEqual(0, coach.CheckCalls);
        Assert.AreEqual(AiWritingCoach.EmptyAnswerMessage, session.Error);
        Assert.AreEqual(WritingSessionState.Answering, session.State);
        Assert.IsFalse(session.CanRetry);
    }

    [TestMethod]
    public async Task Check_BeforeAnyPrompt_DoesNothing()
    {
        var coach = new FakeCoach();
        using var session = new WritingSession(coach);

        await session.CheckAsync("Hello", WritingExplanationLanguage.English);

        Assert.AreEqual(0, coach.CheckCalls);
        Assert.AreEqual(WritingSessionState.Idle, session.State);
    }

    [TestMethod]
    public async Task CheckError_KeepsAnswerAndRetryRepeatsCheck()
    {
        var coach = new FakeCoach { CheckFailure = new InvalidOperationException("Gemini took too long to respond. Please try again.") };
        using var session = new WritingSession(coach);
        await session.GenerateAsync(Topics, WritingLevel.Medium, WritingExplanationLanguage.English);

        await session.CheckAsync("There was traffic jam.", WritingExplanationLanguage.English);

        Assert.AreEqual(WritingSessionState.Answering, session.State);
        Assert.AreEqual("Gemini took too long to respond. Please try again.", session.Error);
        Assert.AreEqual("There was traffic jam.", session.LastAnswer);
        Assert.IsTrue(session.CanRetry);

        coach.CheckFailure = null;
        await session.RetryAsync();

        Assert.AreEqual(WritingSessionState.Reviewed, session.State);
        Assert.AreEqual(2, coach.CheckCalls);
        Assert.AreEqual("There was traffic jam.", coach.LastAnswer);
        Assert.IsFalse(session.CanRetry);
    }

    [TestMethod]
    public async Task GenerateError_ShowsMessageAndRetryRepeatsGenerate()
    {
        var coach = new FakeCoach { GenerateFailure = new HttpRequestException("boom") };
        using var session = new WritingSession(coach);

        await session.GenerateAsync(Topics, WritingLevel.Easy, WritingExplanationLanguage.English);

        Assert.AreEqual(WritingSessionState.Idle, session.State);
        Assert.AreEqual(WritingSession.UnexpectedErrorMessage, session.Error);
        Assert.IsNull(session.Prompt);

        coach.GenerateFailure = null;
        await session.RetryAsync();

        Assert.AreEqual(WritingSessionState.Answering, session.State);
        Assert.AreEqual(WritingLevel.Easy, coach.Requests[^1].Level);
    }

    [TestMethod]
    public async Task Cancel_PendingCheckReturnsToAnsweringAndIgnoresLateFeedback()
    {
        var coach = new FakeCoach { HoldCheck = true };
        using var session = new WritingSession(coach);
        await session.GenerateAsync(Topics, WritingLevel.Medium, WritingExplanationLanguage.English);
        var check = session.CheckAsync("There was traffic jam.", WritingExplanationLanguage.English);

        session.Cancel();
        coach.CompleteCheck(FeedbackWith(50));
        await check;

        Assert.AreEqual(WritingSessionState.Answering, session.State);
        Assert.IsNull(session.Feedback);
        Assert.IsNull(session.Error);
    }

    [TestMethod]
    public async Task Tips_RevealInOrderAndResetOnNewPrompt()
    {
        var coach = new FakeCoach();
        using var session = new WritingSession(coach);
        Assert.IsFalse(session.RevealNextTip());

        await session.GenerateAsync(Topics, WritingLevel.Medium, WritingExplanationLanguage.English);
        Assert.AreEqual(3, session.AvailableTipTiers.Count);
        Assert.IsTrue(session.RevealNextTip());
        Assert.IsTrue(session.RevealNextTip());
        CollectionAssert.AreEqual(new[] { WritingTipTier.Vocabulary, WritingTipTier.Grammar }, session.RevealedTipTiers.ToArray());

        await session.CheckAsync("There was traffic jam.", WritingExplanationLanguage.English);
        Assert.AreEqual(2, session.TipsUsedForFeedback);
        Assert.IsTrue(session.RevealNextTip());
        Assert.IsFalse(session.RevealNextTip());
        Assert.AreEqual(3, session.TipsRevealed);

        await session.GenerateAsync(Topics, WritingLevel.Medium, WritingExplanationLanguage.English);
        Assert.AreEqual(0, session.TipsRevealed);
        Assert.AreEqual(0, session.TipsUsedForFeedback);
    }

    [TestMethod]
    public async Task Tips_SkipEmptyTiers()
    {
        var coach = new FakeCoach { NextPrompt = PromptFor("Câu", new WritingTips([], "", "There was")) };
        using var session = new WritingSession(coach);

        await session.GenerateAsync(Topics, WritingLevel.Medium, WritingExplanationLanguage.English);

        CollectionAssert.AreEqual(new[] { WritingTipTier.Starter }, session.AvailableTipTiers.ToArray());
        Assert.IsTrue(session.RevealNextTip());
        Assert.IsFalse(session.CanRevealTip);
    }

    [TestMethod]
    public async Task Recheck_AfterReviewIsAllowed()
    {
        var coach = new FakeCoach();
        using var session = new WritingSession(coach);
        await session.GenerateAsync(Topics, WritingLevel.Medium, WritingExplanationLanguage.English);
        await session.CheckAsync("There was traffic jam.", WritingExplanationLanguage.English);

        await session.CheckAsync("There was a traffic jam.", WritingExplanationLanguage.English);

        Assert.AreEqual(2, coach.CheckCalls);
        Assert.AreEqual("There was a traffic jam.", session.LastAnswer);
    }

    [TestMethod]
    public async Task Dispose_CancelsPendingWorkAndStopsEvents()
    {
        var coach = new FakeCoach { HoldGenerate = true };
        var session = new WritingSession(coach);
        var events = 0;
        session.StateChanged += () => events++;
        var pending = session.GenerateAsync(Topics, WritingLevel.Medium, WritingExplanationLanguage.English);
        var before = events;

        session.Dispose();
        coach.CompleteGenerate(0, PromptFor("Muộn"));
        await pending;

        Assert.IsTrue(coach.GenerateTokens[0].IsCancellationRequested);
        Assert.AreEqual(before, events);
        Assert.IsNull(session.Prompt);
        await Assert.ThrowsExceptionAsync<ObjectDisposedException>(() =>
            session.GenerateAsync(Topics, WritingLevel.Medium, WritingExplanationLanguage.English));
    }

    [TestMethod]
    public async Task Prefetch_PreparesNextSentenceAndUsesItInstantly()
    {
        var coach = new FakeCoach();
        using var session = new WritingSession(coach, prefetchNext: true);

        await session.GenerateAsync(Topics, WritingLevel.Medium, WritingExplanationLanguage.English);
        Assert.AreEqual(2, coach.Requests.Count, "the next sentence is requested right after the first is shown");
        Assert.IsTrue(session.HasPrefetch);
        CollectionAssert.AreEqual(new[] { "Câu 1" }, coach.Requests[1].RecentVietnamese.ToArray(), "the prefetch avoids the shown sentence");
        Assert.IsFalse(session.PromptWasPrefetched);

        await session.GenerateAsync(Topics, WritingLevel.Medium, WritingExplanationLanguage.English);

        Assert.AreEqual("Câu 2", session.Prompt!.Vietnamese);
        Assert.IsTrue(session.PromptWasPrefetched);
        Assert.AreEqual(3, coach.Requests.Count, "using the prefetch starts the next one");
    }

    [TestMethod]
    public async Task Prefetch_ChangedOptionsCancelItAndAskAgain()
    {
        var coach = new FakeCoach { HoldGenerate = true };
        using var session = new WritingSession(coach, prefetchNext: true);
        var first = session.GenerateAsync(Topics, WritingLevel.Medium, WritingExplanationLanguage.English);
        coach.CompleteGenerate(0, PromptFor("Câu đầu"));
        await first;
        Assert.AreEqual(2, coach.Requests.Count);

        var second = session.GenerateAsync(Topics, WritingLevel.Hard, WritingExplanationLanguage.English);

        Assert.IsTrue(coach.GenerateTokens[1].IsCancellationRequested, "the Medium prefetch is dropped");
        Assert.AreEqual(WritingLevel.Hard, coach.Requests[2].Level);
        coach.CompleteGenerate(2, PromptFor("Câu khó"));
        await second;
        Assert.AreEqual("Câu khó", session.Prompt!.Vietnamese);
        Assert.IsFalse(session.PromptWasPrefetched);
    }

    [TestMethod]
    public async Task Prefetch_FailureFallsBackToForegroundRequest()
    {
        var coach = new FakeCoach { FailOnCalls = [2] };
        using var session = new WritingSession(coach, prefetchNext: true);
        await session.GenerateAsync(Topics, WritingLevel.Medium, WritingExplanationLanguage.English);

        await session.GenerateAsync(Topics, WritingLevel.Medium, WritingExplanationLanguage.English);

        Assert.AreEqual(WritingSessionState.Answering, session.State);
        Assert.IsNull(session.Error);
        Assert.IsFalse(session.PromptWasPrefetched);
        Assert.AreEqual("Câu 2", session.Prompt!.Vietnamese);
        Assert.AreEqual(4, coach.Requests.Count, "failed prefetch, foreground retry, then a new prefetch");
    }

    [TestMethod]
    public async Task Prefetch_IsCancelledOnDispose()
    {
        var coach = new FakeCoach { HoldGenerate = true };
        var session = new WritingSession(coach, prefetchNext: true);
        var first = session.GenerateAsync(Topics, WritingLevel.Medium, WritingExplanationLanguage.English);
        coach.CompleteGenerate(0, PromptFor("Câu"));
        await first;

        session.Dispose();

        Assert.IsTrue(coach.GenerateTokens[1].IsCancellationRequested);
    }

    [TestMethod]
    public async Task WithoutPrefetch_OnlyOneRequestPerSentence()
    {
        var coach = new FakeCoach();
        using var session = new WritingSession(coach);

        await session.GenerateAsync(Topics, WritingLevel.Medium, WritingExplanationLanguage.English);

        Assert.AreEqual(1, coach.Requests.Count);
        Assert.IsFalse(session.HasPrefetch);
    }

    [TestMethod]
    public async Task ChangedNativeLanguage_DropsThePrefetchAndTheRecentSentences()
    {
        var coach = new FakeCoach { HoldGenerate = true };
        using var session = new WritingSession(coach, prefetchNext: true) { NativeLanguage = "vi" };
        var first = session.GenerateAsync(Topics, WritingLevel.Medium, WritingExplanationLanguage.Native);
        coach.CompleteGenerate(0, PromptFor("Câu đầu"));
        await first;

        session.NativeLanguage = "ko";
        var second = session.GenerateAsync(Topics, WritingLevel.Medium, WritingExplanationLanguage.Native);

        Assert.IsTrue(coach.GenerateTokens[1].IsCancellationRequested, "the Vietnamese prefetch is dropped");
        Assert.AreEqual("ko", coach.Requests[2].NativeLanguage);
        Assert.AreEqual(0, coach.Requests[2].RecentVietnamese.Count);

        coach.CompleteGenerate(1, PromptFor("Câu muộn"));
        coach.CompleteGenerate(2, PromptFor("새 문장") with { NativeLanguage = "ko" });
        await second;

        Assert.AreEqual("새 문장", session.Prompt!.Vietnamese);
        Assert.IsFalse(session.PromptWasPrefetched);
        CollectionAssert.AreEqual(new[] { "새 문장" }, session.RecentVietnamese.ToArray());
    }

    [TestMethod]
    public async Task ExerciseInProgress_KeepsItsNativeLanguage()
    {
        var coach = new FakeCoach { NextPrompt = PromptFor("문장") with { NativeLanguage = "ko" } };
        using var session = new WritingSession(coach) { NativeLanguage = "ko", Mode = WritingPracticeMode.Dictation };
        await session.GenerateAsync(Topics, WritingLevel.Medium, WritingExplanationLanguage.Native);

        session.NativeLanguage = "vi";
        await session.CheckAsync("There was traffic jam this morning.", WritingExplanationLanguage.Native);

        Assert.AreEqual("6 of 7 words correct.", session.Feedback!.Summary);
        Assert.AreEqual("This word is missing.", session.Feedback.Issues.Single().Explanation);
    }

    private sealed class FakeCoach : IWritingCoach
    {
        private readonly List<TaskCompletionSource<WritingPrompt>> _pendingGenerates = [];
        private TaskCompletionSource<WritingFeedback>? _pendingCheck;
        private int _counter;

        public bool HoldGenerate { get; set; }
        public bool HoldCheck { get; set; }
        public Exception? GenerateFailure { get; set; }
        public Exception? CheckFailure { get; set; }
        public HashSet<int> FailOnCalls { get; set; } = [];
        public WritingPrompt? NextPrompt { get; set; }
        public List<WritingRequest> Requests { get; } = [];
        public List<CancellationToken> GenerateTokens { get; } = [];
        public int CheckCalls { get; private set; }
        public string? LastAnswer { get; private set; }
        public WritingExplanationLanguage LastLanguage { get; private set; }

        public Task<WritingPrompt> GenerateAsync(WritingRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            GenerateTokens.Add(cancellationToken);
            if (GenerateFailure is not null)
                return Task.FromException<WritingPrompt>(GenerateFailure);
            if (FailOnCalls.Contains(Requests.Count))
                return Task.FromException<WritingPrompt>(new InvalidOperationException("request failed"));
            if (HoldGenerate)
            {
                var completion = new TaskCompletionSource<WritingPrompt>(TaskCreationOptions.RunContinuationsAsynchronously);
                _pendingGenerates.Add(completion);
                return completion.Task;
            }

            _counter++;
            return Task.FromResult(NextPrompt ?? PromptFor($"Câu {_counter}"));
        }

        public void CompleteGenerate(int index, WritingPrompt prompt) => _pendingGenerates[index].TrySetResult(prompt);

        public Task<WritingFeedback> CheckAsync(WritingPrompt prompt, string translation, WritingExplanationLanguage language, CancellationToken cancellationToken = default)
        {
            CheckCalls++;
            LastAnswer = translation;
            LastLanguage = language;
            if (CheckFailure is not null)
                return Task.FromException<WritingFeedback>(CheckFailure);
            if (HoldCheck)
            {
                _pendingCheck = new TaskCompletionSource<WritingFeedback>(TaskCreationOptions.RunContinuationsAsynchronously);
                return _pendingCheck.Task;
            }

            return Task.FromResult(FeedbackWith(85));
        }

        public void CompleteCheck(WritingFeedback feedback) => _pendingCheck!.TrySetResult(feedback);
    }
}
