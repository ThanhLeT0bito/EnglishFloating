using System.IO;
using System.Windows;
using System.Windows.Controls;
using PteFloatingSentence.Core.Pte;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

[TestClass, DoNotParallelize]
public class FoundationFlowTests
{
    [TestMethod]
    public void ParaphraseUsesOnlyTheDisplayedMainSentence()
    {
        var p = Catalog.Seeds[0];
        var extra = new Sentence("second", "A different point.", Role.Main);
        p = p with { Sentences = [extra, ..p.Sentences] };
        Assert.AreEqual("s1", FoundationFeedback.MainIdea(p).Id);
        p = p with { Ideas = [..p.Ideas, new Idea("more","second","Another point",["different"])] };
        var answer = new FoundationSession(p).Draft("paraphrase") with { Answer = "different" };
        StringAssert.Contains(FoundationFeedback.Describe(p, answer), "1/1");
    }

    [STATestMethod]
    public void FiveSkillsSaveRestoreAndRetryWithoutShowingTheAnswerEarly()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var store = new PteStore(dir.FullName);
            var trees = Catalog.Seeds.Single(p => p.Id == "urban-trees");
            FoundationPage Start()
            {
                var library = new PtePage(store);
                library.Open(trees);
                ((Button)library.FindName("PracticeButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                return (FoundationPage)library.FindName("Practice");
            }
            var page = Start();
            T Get<T>(string name) => (T)page.FindName(name);
            void Click(string name) => Get<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            void Write(string answer) => Get<TextBox>("Answer").Text = answer;
            string Feedback() => Get<TextBlock>("Feedback").Text;
            var labels = Get<StackPanel>("Labels").Children.Cast<DockPanel>()
                .Select(row => row.Children.OfType<ComboBox>().Single()).ToArray();
            Assert.AreEqual(7, labels.Length);
            labels[0].SelectedItem = "Main";
            labels[1].SelectedItem = "Support";
            labels[2].SelectedItem = "Support";
            Assert.AreEqual("", Feedback());
            Click("Check");
            StringAssert.Contains(Feedback(), "s6");
            StringAssert.Contains(Feedback(), "Example");
            Click("Next");
            Write("summer heat / provide shade");
            Click("Check");
            StringAssert.Contains(Feedback(), "2/3");
            Click("Next");
            Get<CheckBox>("ShowText").IsChecked = false;
            Assert.AreEqual(Visibility.Collapsed, Get<TextBlock>("SourceText").Visibility);
            Write("shade and water");
            Click("Exit");
            page = Start();
            Assert.AreEqual("shade and water", Get<TextBox>("Answer").Text);
            Click("Check");
            Click("Next");
            Write("Trees cool cities.");
            Click("Check");
            Click("Next");
            StringAssert.Contains(Get<TextBlock>("PreviousWork").Text, "Trees cool cities.");
            Click("MoveDown");
            Get<ComboBox>("Linker").SelectedIndex = 2;
            Write("Trees provide shade, so city streets stay cooler.");
            Click("Exit");
            page = Start();
            Assert.AreEqual(2, Get<ComboBox>("Linker").SelectedIndex);
            Assert.AreEqual("", Feedback());
            Click("Check");
            StringAssert.Contains(Feedback(), trees.ModelAnswer);
            Get<CheckBox>("Meaning").IsChecked = true;
            Click("Exit");
            var attempts = store.Attempts().Where(a => a.Mode != "read").ToArray();
            Assert.AreEqual(5, attempts.Count(a => a.SubmittedUtc != null));
            Assert.AreEqual("Foundation 5/5", PteLibrary.Status(attempts));
            var combine = attempts.Single(a => a.Mode == "combine");
            Assert.AreEqual("s2", combine.SelectedIds.First());
            CollectionAssert.Contains(combine.SelfChecks, "meaning");
            page = Start();
            Click("Retry");
            Assert.AreEqual("", Get<TextBox>("Answer").Text);
            Assert.AreEqual("", Feedback());
            Write("A new draft");
            Click("Exit");
            Assert.AreEqual("A new draft", store.Attempts().Single(a => a.RetryOf == combine.Id).Answer);
            Assert.AreEqual("Foundation 4/5", PteLibrary.Status(store.Attempts()));
        }
        finally { dir.Delete(true); }
    }
}
