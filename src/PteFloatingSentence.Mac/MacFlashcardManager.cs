using PteFloatingSentence.Core;

namespace PteFloatingSentence.Mac;

public sealed class MacFlashcardManager
{
    private readonly MacAppController _controller;

    public MacFlashcardManager(MacAppController controller) => _controller = controller;

    public IReadOnlyList<FlashcardDeckSummary> Decks =>
        FlashcardDeckProjection.GetDeckSummaries(_controller.Settings);

    public string? SelectedDeckKey => _controller.Settings.ActiveFlashcardDeckKey;

    public FlashcardDeckSummary? SelectedDeck =>
        Decks.FirstOrDefault(deck => deck.DeckKey == SelectedDeckKey) ?? Decks.FirstOrDefault();

    public IReadOnlyList<FlashcardItem> Cards => SelectedDeck is { } deck
        ? FlashcardDeckProjection.GetDeckCards(_controller.Settings, deck.DeckKey, includeUnavailable: true)
        : [];

    public void SelectDeck(string deckKey)
    {
        if (!Decks.Any(deck => deck.DeckKey == deckKey))
            throw new InvalidOperationException("Deck not found.");
        _controller.Update(_controller.Settings with { ActiveFlashcardDeckKey = deckKey });
    }

    public void CreateDeck(string name)
    {
        var updated = FlashcardRules.CreateCustomDeck(_controller.Settings, name);
        var deck = updated.CustomFlashcardDecks.Last();
        _controller.Update(updated with { ActiveFlashcardDeckKey = FlashcardRules.CustomDeckKey(deck.Id) });
    }

    public void RenameSelectedDeck(string name) =>
        _controller.Update(FlashcardRules.RenameCustomDeck(_controller.Settings, CustomDeckId(), name));

    public void DeleteSelectedDeck() =>
        _controller.Update(FlashcardRules.DeleteCustomDeck(_controller.Settings, CustomDeckId()));

    public void AddCard(string phrase, string? pronunciation, string meaning, string example) =>
        _controller.Update(FlashcardRules.AddCustomCard(_controller.Settings, CustomDeckId(), phrase, pronunciation, meaning, example));

    public void UpdateCard(Guid cardId, string phrase, string? pronunciation, string meaning, string example) =>
        _controller.Update(FlashcardRules.UpdateCustomCard(_controller.Settings, CustomDeckId(), cardId, phrase, pronunciation, meaning, example));

    public void DeleteCard(Guid cardId) =>
        _controller.Update(FlashcardRules.DeleteCustomCard(_controller.Settings, CustomDeckId(), cardId));

    public void SetMarkedDone(string cardKey, bool markedDone) =>
        _controller.Update(FlashcardRules.SetMarkedDone(_controller.Settings, cardKey, markedDone, DateTimeOffset.UtcNow));

    private Guid CustomDeckId() => SelectedDeck is { IsCustom: true, SourceId: { } id }
        ? id
        : throw new InvalidOperationException("Select a custom deck first.");
}
