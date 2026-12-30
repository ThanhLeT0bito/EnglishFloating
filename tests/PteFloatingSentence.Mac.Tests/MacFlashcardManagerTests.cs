using PteFloatingSentence.Core;

namespace PteFloatingSentence.Mac.Tests;

[TestClass]
public sealed class MacFlashcardManagerTests
{
    [TestMethod]
    public void CustomDeckAndCard_CanBeCreatedSelectedEditedAndDeleted()
    {
        var controller = new MacAppController(AppSettings.Default, _ => { });
        var manager = new MacFlashcardManager(controller);
        manager.CreateDeck("Travel");
        var deck = controller.Settings.CustomFlashcardDecks.Single();
        Assert.AreEqual(FlashcardRules.CustomDeckKey(deck.Id), controller.Settings.ActiveFlashcardDeckKey);
        manager.AddCard("boarding pass", "/ˈbɔːrdɪŋ pæs/", "A document for getting on a plane.", "Show your boarding pass at the gate.");
        var card = controller.Settings.CustomFlashcardDecks.Single().Cards.Single();
        manager.UpdateCard(card.Id, "ticket", null, "Proof that a fare was paid.", "I bought a ticket.");
        Assert.AreEqual("ticket", controller.Settings.CustomFlashcardDecks.Single().Cards.Single().Phrase);
        manager.DeleteCard(card.Id);
        Assert.AreEqual(0, controller.Settings.CustomFlashcardDecks.Single().Cards.Count);
        manager.DeleteSelectedDeck();
        Assert.AreEqual(0, controller.Settings.CustomFlashcardDecks.Count);
    }

    [TestMethod]
    public void StudyListDeck_IsSelectableButCannotBeEditedAsCustom()
    {
        var controller = new MacAppController(AppSettings.Default, _ => { });
        var manager = new MacFlashcardManager(controller);
        manager.SelectDeck(FlashcardRules.StudyListDeckKey(controller.ActiveList.Id));
        Assert.IsFalse(manager.SelectedDeck!.IsCustom);
        Assert.ThrowsException<InvalidOperationException>(() => manager.AddCard("word", null, "Meaning", "Example."));
    }
}
