using System.Windows;
using System.Windows.Controls;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

[TestClass, DoNotParallelize]
public class ShadowingVoiceUiTests
{
    [STATestMethod]
    public void ShadowingOffersLocalRecordingAndProtectedSetupWithoutTouchingCredentials()
    {
        var run = new DailySessionController(new(), () => new(), _ => Task.CompletedTask, WritingHistoryBook.InMemory());
        var voice = new ShadowingVoice(() => throw new InvalidOperationException(), () => throw new InvalidOperationException(),
            _ => Task.FromResult(false), new SpeechProfileStore(() => null, _ => Assert.Fail(), () => Assert.Fail()),
            (_, _, _, _, _) => throw new InvalidOperationException(), action => action());
        using var page = new DailyPlanPage(run, null, voice);
        page.Open();
        void Click(Panel panel, string label) => panel.Children.OfType<Button>().Single(b => Equals(b.Content, label))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        foreach (string command in new[] { "English Reflex", "Compare", "Shadowing" })
            Click(page.Actions, command);
        Click(page.Actions, "Score history");
        StringAssert.Contains(page.Prompt.Text, "No scores");
        Click(page.Actions, "Weak words");
        StringAssert.Contains(page.Prompt.Text, "No weak words");
        Click(page.Actions, "Back to Shadowing");
        var original = page.Prompt.Text;
        voice.History.Save(Guid.NewGuid(), "Could you clarify", new(81, 70, 85, 90, [new("clarify", 50, "None")]), DateTimeOffset.UtcNow);
        Click(page.Actions, "Score history");
        StringAssert.Contains(page.Prompt.Text, "81/100");
        Click(page.Actions, "Weak words");
        Click(page.Actions, "Practice clarify");
        Assert.AreEqual("Word practice", page.Heading.Text);
        StringAssert.Contains(page.Prompt.Text, "clarify");
        Click(page.Actions, "Back to Shadowing");
        Assert.AreEqual(original, page.Prompt.Text);
        Click(page.VoiceActions, "Record");
        StringAssert.Contains(page.VoiceStatus.Text, "Microphone access");
        Click(page.VoiceActions, "Azure setup");
        Assert.AreEqual(Visibility.Visible, page.SpeechSetup.Visibility);
        page.SpeechKey.Password = "not-a-real-key";
        Click(page.VoiceActions, "Cancel");
        Assert.AreEqual("", page.SpeechKey.Password);
        Click(page.Actions, "Back to comparison");
        Assert.AreEqual(Visibility.Collapsed, page.VoiceCard.Visibility);
    }
}
