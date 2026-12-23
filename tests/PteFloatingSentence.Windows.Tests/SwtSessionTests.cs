using FluentAssertions;
using PteFloatingSentence.Core.Pte;

namespace PteFloatingSentence.Windows.Tests;

[TestClass]
public class SwtSessionTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = Start;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static Attempt Draft(string mode = "timed") =>
        new(Guid.NewGuid(), "trees", 1, mode, Start, null, "", [], "", null, false);

    [TestMethod]
    public void Deadline_LocksLastEditAndSubmitsOnce()
    {
        var clock = new Clock();
        var session = new SwtSession(Draft(), clock);
        clock.Now = Start.AddSeconds(599);
        session.Remaining.Should().Be(TimeSpan.FromSeconds(1));
        session.Edit("last answer").Should().BeTrue();
        session.Current.UpdatedUtc.Should().Be(clock.Now);

        clock.Now = Start.AddMinutes(10);
        session.Remaining.Should().Be(TimeSpan.Zero);
        session.Expired.Should().BeTrue();
        session.Edit("too late").Should().BeFalse();
        var result = session.Submit();
        result.Answer.Should().Be("last answer");
        result.TimedOut.Should().BeTrue();
        result.SubmittedUtc.Should().Be(clock.Now);
        session.Submit().Should().BeSameAs(result);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("saved answer")]
    public void ResumeAfterDeadline_SubmitsSavedDraftEvenIfBlank(string answer)
    {
        var draft = Draft() with { Answer = answer };
        var session = new SwtSession(draft, new Clock { Now = Start.AddMinutes(11) });
        session.Remaining.Should().Be(TimeSpan.Zero);
        session.Expired.Should().BeTrue();
        session.Edit("late").Should().BeFalse();
        var result = session.Submit();
        result.Id.Should().Be(draft.Id);
        result.Answer.Should().Be(answer);
        result.TimedOut.Should().BeTrue();
        result.SubmittedUtc.Should().Be(Start.AddMinutes(10));
    }

    [TestMethod]
    public void EarlySubmit_RemainsFinalAfterDeadlineAndReload()
    {
        var clock = new Clock { Now = Start.AddMinutes(2) };
        var session = new SwtSession(Draft(), clock);
        var result = session.Submit();
        result.SubmittedUtc.Should().Be(clock.Now);
        result.TimedOut.Should().BeFalse();
        session.Edit("change").Should().BeFalse();
        clock.Now = Start.AddMinutes(20);
        session.Submit().Should().BeSameAs(result);
        new SwtSession(result, clock).Submit().Should().BeSameAs(result);
    }

    [TestMethod]
    public void Guided_HasNoDeadline()
    {
        var session = new SwtSession(Draft("guided"), new Clock { Now = Start.AddDays(1) });
        session.Expired.Should().BeFalse();
        session.Edit("guided answer").Should().BeTrue();
        session.Submit().TimedOut.Should().BeFalse();
        session.Edit("change").Should().BeFalse();
    }
}
