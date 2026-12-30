using System.IO;
using System.Windows;
using System.Windows.Controls;
using PteFloatingSentence.Core;
using PteFloatingSentence.Core.Pte;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

[TestClass, DoNotParallelize]
public class PteFlowTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly Clock _clock = new();
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();
    private readonly Passage _p = Catalog.Seeds.Single(p => p.Id == "urban-trees");
    private PteStore Store => new(_dir.FullName);

    [TestCleanup]
    public void Cleanup() => _dir.Delete(true);

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static void Click(SwtPage page, string name) => Click((Button)page.FindName(name));

    [STATestMethod]
    public void StageSixOpensSwtWithoutChangingStage()
    {
        var window = new SettingsWindow(AppSettings.Default, _ => { });
        var roadmap = (RoadmapPage)window.FindName("RoadmapPageControl");
        var before = roadmap.CurrentStage.Key;
        var stages = (Panel)roadmap.FindName("StagesPanel");
        var card = ((Grid)stages.Children[5]).Children.OfType<Border>().Single(b => b.Child is StackPanel);
        Click(((StackPanel)card.Child).Children.OfType<Button>().Single(b => Equals(b.Content, "Practice SWT")));
        Assert.AreEqual(SettingsPageId.PteSkills, window.SelectedPage);
        Assert.AreEqual(before, roadmap.CurrentStage.Key);
        var library = (PtePage)window.FindName("PtePageControl");
        Assert.AreEqual("Topic Library", ((Button)library.FindName("SwtPicker")).Content);
        window.Close();
    }

    [STATestMethod]
    public void TimerIsSeparateFromGuidedAndRestoresAtDeadline()
    {
        var store = Store;
        store.Save(new FoundationSession(_p).Draft("combine") with { Answer = "My combined sentence." });
        var page = new SwtPage();
        page.Begin(_p, store, null, _clock);
        var editor = (TextBox)page.FindName("Answer");
        Assert.AreEqual("", ((TextBlock)page.FindName("PassageText")).Text);
        Click(page,"Guided");
        Click(page,"Import");
        Assert.AreEqual("My combined sentence.", editor.Text);
        ((CheckBox)page.FindName("Shorten")).IsChecked = true;
        Assert.IsFalse(((TextBlock)page.FindName("PassageText")).Text.Contains("bus stop"));
        Click(page,"Back");
        page.Begin(_p, store, null, _clock);
        Click(page,"Timed");
        Assert.AreEqual("", editor.Text);
        Assert.AreEqual(Visibility.Collapsed, ((StackPanel)page.FindName("Hints")).Visibility);
        Assert.AreEqual("", ((TextBlock)page.FindName("Form")).Text);
        editor.Text = "Trees need water.";
        page.Suspend();
        _clock.Now = _clock.Now.AddMinutes(11);
        page.Resume();
        Assert.IsTrue(editor.IsReadOnly);
        var timed = Store.RecoverExpired(_clock).Single(a => a.Mode == "timed");
        Assert.IsTrue(timed.TimedOut);
        Assert.AreEqual("Trees need water.",timed.Answer);
        Assert.AreEqual(timed.StartedUtc.AddMinutes(10), timed.SubmittedUtc);
        Assert.IsNull(Store.Attempts().Single(a => a.Mode == "guided").SubmittedUtc);
        Click(page,"Back");
        page.Begin(_p, store, null, _clock);
        Click(page,"Last");
        Click(page,"Retry");
        Assert.AreEqual("", editor.Text);
        editor.Text = _p.ModelAnswer;
        Click(page,"SubmitButton");
        Click(page,"SubmitButton");
        Assert.AreEqual(2, Store.Attempts().Count(a => a.Mode == "timed"));
        Assert.AreEqual(_p.ModelAnswer, Store.Attempts().Single(a => a.RetryOf == timed.Id).Answer);
        Assert.AreEqual(Visibility.Visible, ((Grid)page.FindName("Comparison")).Visibility);
        Assert.IsFalse(((Button)page.FindName("Analyze")).IsEnabled);
    }

    [STATestMethod]
    public void ReopeningAfterTimeoutSubmitsEmptyAnswerOnlyOnce()
    {
        var page = new SwtPage();
        page.Begin(_p, Store, null, _clock);
        Click(page,"Timed");
        Click(page,"Back");
        _clock.Now = _clock.Now.AddMinutes(11);
        Assert.IsTrue(Store.RecoverExpired(_clock).Single().TimedOut);
        Assert.AreEqual("", Store.RecoverExpired(_clock).Single().Answer);
    }

    [TestMethod]
    public void LockedDraftDoesNotHideOtherSubmissions()
    {
        var store = Store;
        var timed = new Attempt(Guid.NewGuid(), _p.Id, 1, "timed", _clock.Now, null, "draft", [], "", null, false);
        store.Save(timed);
        store.Save(timed with { Id = Guid.NewGuid(), Mode = "guided", SubmittedUtc = _clock.Now });
        _clock.Now = _clock.Now.AddMinutes(15);
        var file = Path.Combine(_dir.FullName, "attempts", $"{timed.Id:N}.json");
        using (var readLock = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var history = store.RecoverExpired(_clock);
            Assert.AreEqual(2, history.Count(a => a.SubmittedUtc.HasValue));
            Assert.IsTrue(store.Warnings.Any());
        }
        Assert.IsTrue(Store.RecoverExpired(_clock).Single(a => a.Id == timed.Id).TimedOut);
    }

    [STATestMethod]
    public void UnseenOpensAnotherTitleWithoutStartingIt()
    {
        var page = new PtePage(Store);
        page.OpenSwtLibrary();
        var rows = (StackPanel)page.FindName("Rows");
        var swt = (SwtPage)page.FindName("Swt");
        Click((Button)rows.Children[0]);
        var heading = (TextBlock)swt.FindName("Heading");
        var title = heading.Text;
        Click(swt,"Guided");
        Click(swt,"SubmitButton");
        Click(swt,"Unseen");
        Assert.AreNotEqual(title,heading.Text);
        Assert.AreEqual("", ((TextBlock)swt.FindName("PassageText")).Text);
        Assert.AreEqual(1, Store.Attempts().Length);
    }

    [TestMethod]
    public void ReviewSurvivesReopeningByAttemptId()
    {
        var id = Guid.NewGuid();
        Store.SaveReview(id, new Review([new("water","missing","","Thiếu ý")], [], [], _p.ModelAnswer));
        Assert.AreEqual("missing", Store.ReadReview(id)!.Ideas.Single().Status);
        Assert.IsNull(Store.ReadReview(Guid.NewGuid()));
    }
}
