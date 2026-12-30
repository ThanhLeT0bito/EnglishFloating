using System.Windows;
using System.Windows.Controls;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

[TestClass]
[DoNotParallelize]
public class PhaseOneTrainerUiTests
{
    [STATestMethod]
    public void EmptyNotebookReturnsToDraftWithoutRecordingAnything()
    {
        using var page = new WritingPage();
        page.Initialize(new StudyListDraft(AppSettings.Default, _ => { }), null);
        var draft = (TextBox)page.FindName("AnswerBox");
        draft.Text = "Still writing";
        void Click(string name) => ((Button)page.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Click("MistakesToggleButton");
        Click("PractiseMistakesButton");
        var trainer = (MistakeTrainerView)((ContentControl)page.FindName("TrainerHost")).Content;
        StringAssert.Contains(((TextBlock)trainer.FindName("PromptText")).Text, "No mistakes to practise");
        ((Button)trainer.FindName("CloseButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.AreEqual("Still writing", draft.Text);
        Assert.AreEqual(0, page.History.Current.TrainerReviews.Count);
    }
}
