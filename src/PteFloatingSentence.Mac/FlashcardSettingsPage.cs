using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Mac;

public sealed class FlashcardSettingsPage : UserControl
{
    private readonly MacAppController _controller;
    private readonly MacFlashcardManager _manager;
    private readonly IVocabularyExplainer? _explainer;
    private readonly ComboBox _decks = new() { MinWidth = 240 };
    private readonly ListBox _cards = new() { Height = 170 };
    private readonly TextBox _deckName = new() { PlaceholderText = "Deck name", Width = 210 };
    private readonly TextBox _phrase = new() { PlaceholderText = "Word or phrase", Width = 240 };
    private readonly TextBox _ipa = new() { PlaceholderText = "Pronunciation (optional)", Width = 240 };
    private readonly TextBox _meaning = new() { PlaceholderText = "Simple English meaning", Width = 350, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBox _example = new() { PlaceholderText = "English example sentence", Width = 350, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBlock _status = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly Button _rename;
    private readonly Button _deleteDeck;
    private readonly Button _addCard;
    private readonly Button _updateCard;
    private readonly Button _deleteCard;
    private readonly Button _toggleDone;
    private readonly Button _autoFill;
    private bool _refreshing;
    private bool _deckNameDirty;

    public FlashcardSettingsPage(MacAppController controller, IVocabularyExplainer? explainer = null)
    {
        _controller = controller;
        _manager = new MacFlashcardManager(controller);
        _explainer = explainer;
        _deckName.TextChanging += (_, _) => { if (!_refreshing) _deckNameDirty = true; };
        var body = new StackPanel { Margin = new Thickness(18), Spacing = 9 };
        body.Children.Add(new TextBlock { Text = "Flashcard decks", FontSize = 20 });
        body.Children.Add(new TextBlock { Text = "Words saved from each study list appear automatically. Create a custom deck for words you add yourself.", TextWrapping = Avalonia.Media.TextWrapping.Wrap });

        var deckRow = Row();
        _decks.SelectionChanged += (_, _) =>
        {
            if (_refreshing || _decks.SelectedItem is not ComboBoxItem { Tag: string key }) return;
            _deckNameDirty = false;
            _manager.SelectDeck(key);
        };
        deckRow.Children.Add(_decks);
        deckRow.Children.Add(_deckName);
        deckRow.Children.Add(Button("New deck", () => Run(() => _manager.CreateDeck(_deckName.Text ?? string.Empty), resetDeckName: true)));
        _rename = Button("Rename", () => Run(() => _manager.RenameSelectedDeck(_deckName.Text ?? string.Empty), resetDeckName: true));
        _deleteDeck = Button("Delete deck", () => Run(_manager.DeleteSelectedDeck, resetDeckName: true));
        deckRow.Children.Add(_rename);
        deckRow.Children.Add(_deleteDeck);
        body.Children.Add(deckRow);

        body.Children.Add(new TextBlock { Text = "Cards", FontSize = 17 });
        _cards.SelectionChanged += (_, _) =>
        {
            if (_refreshing || SelectedCard is not { } card) return;
            _phrase.Text = card.Phrase;
            _ipa.Text = card.PronunciationIpa;
            _meaning.Text = card.Meaning;
            _example.Text = card.Example;
            UpdateActions();
        };
        body.Children.Add(_cards);
        var editRow = Row();
        editRow.Children.Add(_phrase);
        editRow.Children.Add(_ipa);
        body.Children.Add(editRow);
        body.Children.Add(_meaning);
        body.Children.Add(_example);
        var actions = Row();
        _autoFill = new Button { Content = "✨ Auto-fill with AI", Margin = new Thickness(2) };
        _autoFill.Click += async (_, _) => await AutoFillWithAiAsync();
        _addCard = Button("Add card", () => Run(() => _manager.AddCard(_phrase.Text ?? string.Empty, _ipa.Text, _meaning.Text ?? string.Empty, _example.Text ?? string.Empty), clearEditor: true));
        _updateCard = Button("Update selected", () => Run(() =>
        {
            if (SelectedCard is { CustomCardId: { } id })
                _manager.UpdateCard(id, _phrase.Text ?? string.Empty, _ipa.Text, _meaning.Text ?? string.Empty, _example.Text ?? string.Empty);
        }));
        _deleteCard = Button("Delete selected", () => Run(() =>
        {
            if (SelectedCard is { CustomCardId: { } id }) _manager.DeleteCard(id);
        }, clearEditor: true));
        _toggleDone = Button("Mark done / reopen", () => Run(() =>
        {
            if (SelectedCard is { } card) _manager.SetMarkedDone(card.CardKey, !card.IsMarkedDone);
        }));
        actions.Children.Add(_autoFill);
        actions.Children.Add(_addCard);
        actions.Children.Add(_updateCard);
        actions.Children.Add(_deleteCard);
        actions.Children.Add(_toggleDone);
        body.Children.Add(actions);
        body.Children.Add(_status);
        Content = new ScrollViewer { Content = body };
        _controller.Changed += (_, _) => Refresh();
        Refresh();
    }

    public async Task<bool> AutoFillWithAiAsync(CancellationToken cancellationToken = default)
    {
        var requestedPhrase = _phrase.Text?.Trim();
        if (string.IsNullOrWhiteSpace(requestedPhrase))
        {
            _status.Text = "Enter a word or phrase first.";
            return false;
        }
        if (_explainer is null)
        {
            _status.Text = "Configure a Gemini key in Settings first.";
            return false;
        }
        _autoFill.IsEnabled = false;
        _status.Text = "Generating explanation…";
        try
        {
            var explanation = await _explainer.ExplainAsync(requestedPhrase, cancellationToken: cancellationToken);
            if (cancellationToken.IsCancellationRequested ||
                !string.Equals(_phrase.Text?.Trim(), requestedPhrase, StringComparison.Ordinal))
                return false;
            if (!string.IsNullOrWhiteSpace(explanation.CorrectedPhrase))
                _phrase.Text = explanation.CorrectedPhrase;
            _ipa.Text = explanation.PronunciationIpa;
            _meaning.Text = explanation.Meaning;
            _example.Text = explanation.Example;
            _status.Text = "Review the suggestion, then save the card.";
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { return false; }
        catch (Exception error)
        {
            _status.Text = "AI auto-fill failed: " + error.Message;
            return false;
        }
        finally { _autoFill.IsEnabled = true; }
    }

    private FlashcardItem? SelectedCard => _cards.SelectedItem is ListBoxItem { Tag: FlashcardItem card } ? card : null;

    private void Refresh()
    {
        var oldCardKey = SelectedCard?.CardKey;
        _refreshing = true;
        try
        {
            var decks = _manager.Decks;
            var selected = _manager.SelectedDeck;
            _decks.ItemsSource = decks.Select(deck => new ComboBoxItem
            {
                Content = $"{deck.Name}  ·  {deck.ReadyCount} ready / {deck.TotalCount} total",
                Tag = deck.DeckKey
            }).ToArray();
            _decks.SelectedItem = _decks.Items.OfType<ComboBoxItem>()
                .FirstOrDefault(item => item.Tag is string key && key == selected?.DeckKey);
            if (!_deckNameDirty)
                _deckName.Text = selected?.IsCustom == true ? selected.Name : string.Empty;
            _cards.ItemsSource = _manager.Cards.Select(card => new ListBoxItem
            {
                Content = card.Phrase + (card.IsMarkedDone ? "  ✓" : card.IsReady ? string.Empty : "  (explanation pending)"),
                Tag = card
            }).ToArray();
            _cards.SelectedItem = _cards.Items.OfType<ListBoxItem>()
                .FirstOrDefault(item => item.Tag is FlashcardItem card && card.CardKey == oldCardKey);
            UpdateActions();
        }
        finally { _refreshing = false; }
    }

    private void UpdateActions()
    {
        var custom = _manager.SelectedDeck?.IsCustom == true;
        _rename.IsEnabled = custom;
        _deleteDeck.IsEnabled = custom;
        _addCard.IsEnabled = custom;
        _updateCard.IsEnabled = custom && SelectedCard?.CustomCardId is not null;
        _deleteCard.IsEnabled = _updateCard.IsEnabled;
        _toggleDone.IsEnabled = SelectedCard is not null;
    }

    private void Run(Action action, bool clearEditor = false, bool resetDeckName = false)
    {
        try
        {
            action();
            _status.Text = "Saved.";
            if (resetDeckName) _deckNameDirty = false;
            if (clearEditor)
            {
                _phrase.Text = _ipa.Text = _meaning.Text = _example.Text = string.Empty;
            }
            Refresh();
        }
        catch (Exception error) { _status.Text = error.Message; }
    }

    private static WrapPanel Row() => new() { Orientation = Orientation.Horizontal };
    private static Button Button(string label, Action action)
    {
        var button = new Button { Content = label, Margin = new Thickness(2) };
        button.Click += (_, _) => action();
        return button;
    }
}
