using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;

namespace PteFloatingSentence.Mac.Tests;

[TestClass]
public sealed class PracticeDisplayProjectionTests
{
    [TestMethod]
    public void CorrectAnswerRevealsHiddenWord()
    {
        var sentence = new StudySentence(Guid.NewGuid(), "Hello world.");
        var list = new StudyList(Guid.NewGuid(), "Day 1", 10, 0, [sentence]);
        var session = new ReviewPracticeSession(list, seed: 7);
        Assert.AreEqual("_ world.", PracticeDisplayProjection.GetDisplayText(session));
        Assert.IsTrue(session.Submit("Hello").IsCorrect);
        Assert.AreEqual("Hello world.", PracticeDisplayProjection.GetDisplayText(session));
    }
}
