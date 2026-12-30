using PteFloatingSentence.Core;

namespace PteFloatingSentence.Mac.Tests;

[TestClass]
public sealed class MacAppControllerTests
{
    [TestMethod]
    public void MoveCurrentSentence_AdvancesAndPersists()
    {
        var first = new StudySentence(Guid.NewGuid(), "First sentence.");
        var second = new StudySentence(Guid.NewGuid(), "Second sentence.");
        var list = new StudyList(Guid.NewGuid(), "Day 1", 2, 0, [first, second]);
        var initial = AppSettings.Default with { ActiveListId = list.Id, StudyLists = [list] };
        AppSettings? saved = null;
        var controller = new MacAppController(initial, value => saved = value);

        controller.MoveCurrentSentence(1);

        Assert.AreEqual(second.Id, controller.CurrentSentence?.Id);
        Assert.AreEqual(1, saved?.StudyLists[0].CurrentSentenceIndex);
    }

    [TestMethod]
    public void HideBothOverlays_KeepsSettingsAccessible()
    {
        var controller = new MacAppController(AppSettings.Default, _ => { });

        controller.SetDisplayPreferences(false, false, false);

        Assert.IsTrue(controller.ShowLauncher);
        Assert.IsFalse(controller.Settings.ShowSentenceOverlay);
        Assert.IsFalse(controller.Settings.ShowFloatingFlashcard);
    }
}
