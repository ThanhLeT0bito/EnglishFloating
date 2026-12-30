using FluentAssertions;
using PteFloatingSentence.Core.Pte;

namespace PteFloatingSentence.Windows.Tests;

[TestClass]
public class FoundationSessionTests
{
    private static readonly Passage Passage = Catalog.Seeds.Single(p => p.Id == "peer-tutoring");

    [TestMethod]
    public void BackAndRestore_PreserveEachStepAndBuildOnlyTheLearnersCombination()
    {
        var session = new FoundationSession(Passage);
        FoundationSession.Modes.Should().Equal("main", "keywords", "notes", "paraphrase", "combine");
        session.Next("notes").Should().Be("paraphrase");
        session.Next("combine").Should().Be("combine");
        var notes = session.Draft("notes") with { Notes = "ask questions" };
        var rewrite = session.Draft("paraphrase") with { Answer = "Students teach each other." };
        session.Remember(notes);
        session.Remember(rewrite);
        session.BuildDraft().Should().BeEmpty();
        var combined = session.Draft("combine") with { Answer = "Partners can ask questions to learn." };
        session.Remember(combined);
        session.Draft("notes").Should().Be(notes);
        session.Draft("paraphrase").Should().Be(rewrite);
        var restored = new FoundationSession(Passage, [combined, rewrite, notes]);
        restored.BuildDraft().Should().Be(combined.Answer);
    }

    [TestMethod]
    public void Retry_OnlyReplacesSubmittedWorkOnceRemembered()
    {
        var session = new FoundationSession(Passage);
        var submitted = session.Draft("combine") with
        {
            Answer = "First answer", Notes = "notes", SelectedIds = ["s1"], SubmittedUtc = DateTimeOffset.UtcNow
        };
        session.Remember(submitted);
        var retry = session.Retry("combine");
        retry.Id.Should().NotBe(submitted.Id);
        retry.RetryOf.Should().Be(submitted.Id);
        retry.Answer.Should().BeEmpty();
        retry.Notes.Should().BeEmpty();
        retry.SelectedIds.Should().BeEmpty();
        retry.SubmittedUtc.Should().BeNull();
        session.Draft("combine").Should().Be(submitted);
        session.Remember(retry);
        session.Draft("combine").Should().Be(retry);
        session.BuildDraft().Should().BeEmpty();
    }

    [TestMethod]
    public void Resume_UsesNewestOpenStepForThisRevisionThenFirstUncheckedThenCombine()
    {
        var session = new FoundationSession(Passage);
        session.ResumeMode.Should().Be("main");
        var now = DateTimeOffset.UtcNow;
        var notes = session.Draft("notes") with { StartedUtc = now.AddMinutes(-2) };
        var rewrite = session.Draft("paraphrase") with { StartedUtc = now.AddMinutes(-1) };
        var other = session.Draft("combine") with { StartedUtc = now };
        session = new FoundationSession(Passage, [rewrite, notes, other with { PassageId = "other" },
            other with { Revision = Passage.Revision + 1 }, other with { Mode = "guided" }]);
        session.ResumeMode.Should().Be("paraphrase");
        session.Latest("combine").Should().BeNull();
        session.Remember(rewrite with { SubmittedUtc = now });
        session.ResumeMode.Should().Be("notes");
        session.Remember(notes with { SubmittedUtc = now });
        session.Remember(session.Draft("main") with { SubmittedUtc = now });
        session.ResumeMode.Should().Be("keywords");
        foreach (var mode in new[] { "keywords", "combine" })
            session.Remember(session.Draft(mode) with { SubmittedUtc = now });
        session.ResumeMode.Should().Be("combine");
    }

    [TestMethod]
    public void IdeaOrder_UsesLatestLabelsAndFallsBackWhenTooFewSourceIdeasAreChosen()
    {
        var session = new FoundationSession(Passage);
        var main = session.Draft("main") with { SelectedIds = ["s1:Main", "s2:Example", "s6:Support"] };
        var older = main with { Id = Guid.NewGuid(), StartedUtc = main.StartedUtc.AddMinutes(-1), SelectedIds = [] };
        session = new FoundationSession(Passage, [main, older]);
        session.IdeaOrder().Should().Equal("s1", "s6");
        session.Remember(main with { SelectedIds = ["s1:Main", "unknown:Support", "s1:Support"] });
        session.IdeaOrder().Should().Equal("s1", "s2", "s6");
    }
}
