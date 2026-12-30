using System.Windows;
using System.Windows.Controls;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

[TestClass, DoNotParallelize]
public class PhaseOneDailyUiTests
{
    [STATestMethod]
    public void ReflexSupportsSpokenAndTypedPracticeWithoutStartingDailySession()
    {
        var run = new DailySessionController(new(), () => new(), _ => Task.CompletedTask, WritingHistoryBook.InMemory());
        using var page = new DailyPlanPage(run, null);
        page.Open();
        void Click(string label) => page.Actions.Children.OfType<Button>().Single(b => Equals(b.Content, label))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Click("English Reflex");
        Click("Compare");
        Click("Next");
        page.Answer.Text = "My own reply";
        Click("Compare");
        StringAssert.Contains(page.Prompt.Text, "My own reply");
        Click("Back to Daily Plan");
        Assert.IsNull(run.Session);
        Assert.IsTrue(string.IsNullOrEmpty(page.Answer.Text));
    }

    [STATestMethod]
    public void SampleIsAvailableWithoutCredentialsAndDoesNotWriteHistory()
    {
        var history = WritingHistoryBook.InMemory();
        var run = new DailySessionController(new(), () => new(), _ => Task.CompletedTask, history);
        using var page = new DailyPlanPage(run, null);
        page.Open();
        void Click(string label) => page.Actions.Children.OfType<Button>().Single(b => Equals(b.Content, label))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Click("Start");
        Click("Pause");
        Click("Resume");
        page.Answer.Text = "tested";
        Click("Check");
        Click("Next");
        Assert.AreEqual("Summary", page.Heading.Text);
        Assert.AreEqual(DailyResult.Sample, run.Session!.Results.Single());
        Assert.AreEqual(0, history.Current.Checks.Count);
    }
}
