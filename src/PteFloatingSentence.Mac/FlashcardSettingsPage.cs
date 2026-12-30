using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;
using static PteFloatingSentence.Mac.FlashcardUi;

namespace PteFloatingSentence.Mac;

public sealed partial class FlashcardSettingsPage : UserControl
{
    private readonly MacAppController _controller;
    private readonly MacAppController _draft;
    private readonly MacFlashcardManager _manager;
    private readonly IVocabularyExplainer? _explainer;
    private readonly ISentenceAudioPlayback? _audio;
    private readonly IVocabularyChecker? _checker;
    private AppSettings _baseline;
    private readonly Grid _root = new();
    private readonly Border _main = new();
    private readonly TextBlock _notice = Label("", 12, Muted);
    private readonly StackPanel _entries = new() { Spacing = 8 };
    private readonly ScrollViewer _scroll = new();
    private readonly TextBox _search = new() { PlaceholderText = "Search cards by phrase..." };
    private readonly TextBox _phrase = new() { Name = "Phrase" }, _ipa = new() { Name = "Ipa" },
        _meaning = new() { Name = "Meaning", TextWrapping = TextWrapping.Wrap },
        _example = new() { Name = "Example", TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _status = Label("", 12, Muted);
    private readonly Button _autoFill;
    private int _filter;
    private CancellationTokenSource? _editor;
    private CancellationTokenSource? _translation;
    private bool _dirty;
    private bool _compact;
    private bool _narrow;
    private AppSettings Data => _draft.Settings;

    public FlashcardSettingsPage(MacAppController controller, IVocabularyExplainer? explainer = null,
        ISentenceAudioPlayback? audio = null, IVocabularyChecker? checker = null)
    {
        _controller = controller;
        _baseline = controller.Settings;
        _draft = new(_baseline, _ => _dirty = true);
        _manager = new(_draft);
        _audio = audio;
        _checker = checker;
        _explainer = explainer;
        _autoFill = Btn("✨ Auto-fill with AI", async () => await AutoFillWithAiAsync(_editor!.Token), "#473376");
        _scroll.Content = _entries;
        _search.TextChanged += (_, _) => { _scroll.Offset = default; Populate(); };
        var footer = Line(Btn("Save changes", Save, Blue), Btn("Cancel", Reset));
        footer.HorizontalAlignment = HorizontalAlignment.Right;
        _root.Children.Add(Layout("*", "*,Auto", 16, _main, Layout("*,Auto", "Auto", 10, _notice, footer)));
        Content = _root;
        SizeChanged += (_, e) =>
        {
            if (_compact == (e.NewSize.Width < 820) && _narrow == (e.NewSize.Width < 700)) return;
            _narrow = e.NewSize.Width < 700;
            _compact = e.NewSize.Width < 820;
            if (_study == null && _quiz == null) Manage();
        };
        AttachedToVisualTree += (_, _) => { controller.Changed += ExternalUpdate; ExternalUpdate(null, EventArgs.Empty); };
        DetachedFromVisualTree += (_, _) =>
        {
            controller.Changed -= ExternalUpdate;
            _translation?.Cancel();
            _grading?.Cancel();
            // Switching tabs suspends an open draft. Only Save, Cancel or Escape should close it.
            if (_editor != null && !_autoFill.IsEnabled)
            {
                _editor.Cancel();
                _editor.Dispose();
                _editor = new();
                _autoFill.IsEnabled = true;
                _status.Text = "";
            }
            _audio?.Stop();
        };
        // The newly focused card button would otherwise flip again on Space release.
        AddHandler(KeyUpEvent, (_, e) =>
        {
            if (_study != null && e.Key == Key.Space) e.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, HandleKey, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Manage();
    }

    private void ExternalUpdate(object? sender, EventArgs e)
    {
        if (_baseline == _controller.Settings) return;
        if (_dirty || _editor != null || _study != null || _quiz != null)
        {
            var merged = SettingsUpdateMerger.MergeProgress(_controller.Settings, Data);
            if (merged.SequenceEqual(Data.FlashcardProgress)) return;
            var dirty = _dirty;
            _draft.Update(Data with { FlashcardProgress = merged });
            _dirty = dirty;
            if (_study != null)
            {
                _study.Refresh();
                ShowStudy();
            }
            else if (_editor is null && _quiz is null) Manage();
            return;
        }
        _baseline = _controller.Settings;
        _draft.Update(_baseline);
        _dirty = false;
        Manage();
    }

    private void Save()
    {
        ExitSession();
        var latest = _controller.Settings;
        _controller.Update(latest with
        {
            CustomFlashcardDecks = Data.CustomFlashcardDecks, ActiveFlashcardDeckKey = Data.ActiveFlashcardDeckKey,
            FlashcardMeaningLanguage = Data.FlashcardMeaningLanguage, VocabularyCheckDirection = Data.VocabularyCheckDirection,
            MeaningTranslations = Data.MeaningTranslations, FlashcardProgress = SettingsUpdateMerger.MergeProgress(latest, Data)
        });
        Reset();
        _notice.Text = "Changes saved";
    }

    private void Reset()
    {
        _translation?.Cancel();
        ExitSession();
        _baseline = _controller.Settings;
        _draft.Update(_baseline);
        _dirty = false;
        _notice.Text = "";
        Manage();
    }

    private void Manage()
    {
        _main.Child = null;
        if (_search.Parent is Panel parent) parent.Children.Remove(_search);
        if (_scroll.Parent is Panel list) list.Children.Remove(_scroll);
        var decks = new StackPanel { Spacing = 7 };
        var selected = _manager.SelectedDeck;
        foreach (var d in _manager.Decks)
        {
            var active = selected?.DeckKey == d.DeckKey;
            var choose = Btn("", () =>
            {
                _manager.SelectDeck(d.DeckKey);
                _search.Text = "";
                _filter = 0;
                _scroll.Offset = default;
                Manage();
                Translate();
            }, active ? "#1E293B" : "#161F30");
            choose.Classes.Add("card");
            choose.HorizontalAlignment = HorizontalAlignment.Stretch;
            choose.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            choose.BorderBrush = Ink(active ? "#3B82F6" : "#334155");
            choose.BorderThickness = new(1);
            choose.Padding = new(10);
            var counts = $"{d.ReadyCount} cards · {d.RememberedCount} remembered" + (d.DoneCount > 0 ? $" · {d.DoneCount} done" : "");
            choose.Content = Layout("*", "Auto,Auto", 5, Label(d.Name, 13, bold: true),
                Wrap(TagLabel(d.IsCustom ? "Custom" : "Study List"), Label(counts, 11, Muted)));
            decks.Children.Add(choose);
        }
        var create = Btn("+ New Custom Deck", () => DeckDialog(false), Blue);
        create.HorizontalAlignment = HorizontalAlignment.Stretch;
        create.HorizontalContentAlignment = HorizontalAlignment.Center;
        var sidebar = Box(Layout("*", "Auto,*,Auto", 12,
            Layout("*", "Auto,Auto", 3, Label("Decks", 15, bold: true), Label("Study list and custom flashcards", 12, Muted)),
            new ScrollViewer { Content = decks }, create));
        Control details = selected == null ? Label("Create a deck to start studying.") : Details(selected);
        _main.Child = Layout(_narrow ? "166,*" : "260,*", "*", 14, sidebar, Box(details, 14));
        Populate();
    }

    private static WrapPanel Wrap(params Control[] children)
    {
        var wrap = new WrapPanel { ItemSpacing = 7, LineSpacing = 6 };
        foreach (var child in children) wrap.Children.Add(child);
        return wrap;
    }

    private Control Details(FlashcardDeckSummary d)
    {
        var name = Label(d.Name, 18, bold: true);
        if (d.IsCustom)
        {
            ToolTip.SetTip(name, "Double-click to rename");
            name.DoubleTapped += (_, _) => DeckDialog(true);
        }
        var cards = _manager.Cards;
        var review = DueCards.Build(Data, cards, DateOnly.FromDateTime(DateTime.Now));
        var heading = Layout("*", "Auto,Auto,Auto", 4, Wrap(name, TagLabel(d.IsCustom ? "Custom Deck" : "Study List Deck")),
            Label($"{d.ReadyCount} ready · {d.DoneCount} done · {d.RememberedCount} remembered · {d.UnavailableCount} unavailable", 12, Muted),
            Label(review.Summary, 12, "#38BDF8"));
        var active = cards.Any(c => c.IsReady && !c.IsMarkedDone);
        var actions = Wrap(Btn("Start Studying", () => StartStudy(false), Blue, active),
            Btn("Review today", () => StartStudy(true), Blue, active), Btn("✓ Check words", () => StartCheck(cards), Green, active));
        if (d.IsCustom)
        {
            actions.Children.Add(Btn("+ Add Card", () => CardDialog(null)));
            actions.Children.Add(Btn("Delete Deck", () => Confirm(d.Name, _manager.DeleteSelectedDeck), Red));
        }
        var language = new ComboBox { Width = _compact ? 145 : 170, ItemsSource = MeaningLanguages.All.Select(l => l.DisplayName).ToArray(),
            SelectedIndex = MeaningLanguages.All.ToList().FindIndex(l => l.Code == Data.FlashcardMeaningLanguage) };
        language.SelectionChanged += (_, _) =>
        {
            if (language.SelectedIndex < 0) return;
            _draft.Update(Data with { FlashcardMeaningLanguage = MeaningLanguages.All[language.SelectedIndex].Code });
            Populate();
            Translate();
        };
        var direction = new ComboBox { Width = _narrow ? 190 : 230,
            ItemsSource = new[] { "Meaning → type the word", "Word → type the meaning", "Both directions" },
            SelectedIndex = (int)Data.VocabularyCheckDirection };
        direction.SelectionChanged += (_, _) =>
        {
            if (direction.SelectedIndex >= 0) _draft.Update(Data with { VocabularyCheckDirection = (VocabularyCheckDirection)direction.SelectedIndex });
        };
        var prefs = Wrap(Line(Label("◎  Meaning in"), language), Line(Label("✓  Check asks"), direction));
        var done = cards.Count(c => c.IsMarkedDone);
        Button Filter(string text, int index) => Btn(text, () => { _filter = index; _scroll.Offset = default; Manage(); }, _filter == index ? Blue : Slate);
        var filters = Line(Filter($"All ({cards.Count})", 0), Filter($"Active ({cards.Count - done})", 1), Filter($"Done ({done})", 2));
        var search = _narrow ? Layout("*", "Auto,Auto", 6, _search, filters) : Layout("*,Auto", "Auto", 7, _search, filters);
        Control top = !d.IsCustom && !_compact ? Layout("*,Auto", "Auto", 7, heading, actions) : Wrap(heading, actions);
        if (_narrow)
            return new ScrollViewer { Content = Layout("*", "Auto,Auto,Auto,Auto", 10, top, prefs, search, _scroll) };
        return Layout("*", "Auto,Auto,Auto,*", 12, top, prefs, search, _scroll);
    }

    private void Populate()
    {
        _entries.Children.Clear();
        var cards = _manager.Cards;
        foreach (var c in cards)
        {
            if ((_filter == 1 && c.IsMarkedDone) || (_filter == 2 && !c.IsMarkedDone) ||
                !c.Phrase.Contains(_search.Text?.Trim() ?? "", StringComparison.OrdinalIgnoreCase)) continue;
            var body = new StackPanel { Spacing = 7 };
            body.Children.Add(Wrap(Label(c.Phrase, 14, bold: true), Label(c.PronunciationIpa, 12, Muted)));
            body.Children.Add(Label(c.IsReady ? Meaning(Data, c) : c.UnavailableReason, 13, "#60A5FA"));
            var example = Label(c.Example, 12, "#E2E8F0");
            example.FontStyle = FontStyle.Italic;
            body.Children.Add(example);
            if (c.SourceSentences.Count > 0)
            {
                var sources = Label(string.Join("\n", c.SourceSentences.Select(s => s.Text)), 12, Muted);
                sources.IsVisible = false;
                var toggle = Btn($"Sources ({c.SourceSentences.Count})", () => sources.IsVisible = !sources.IsVisible, "Transparent");
                toggle.Foreground = Ink(Muted);
                toggle.Padding = new(0);
                body.Children.Add(toggle);
                body.Children.Add(sources);
            }
            var done = Btn("✓ Done", () => { _manager.SetMarkedDone(c.CardKey, !c.IsMarkedDone); Manage(); },
                c.IsMarkedDone ? "#124338" : "#1E293B", c.IsReady);
            done.Foreground = Ink(c.IsMarkedDone ? "#34D399" : Muted);
            var side = new StackPanel { Spacing = 8 };
            side.Children.Add(Line(done, TagLabel(c.IsReady ? c.State.ToString() : "Unavailable")));
            if (c.CustomCardId is Guid id)
                side.Children.Add(Line(Btn("Edit", () => CardDialog(c)), Btn("Delete", () => Confirm(c.Phrase, () => _manager.DeleteCard(id)), Red)));
            foreach (var b in side.Children.OfType<StackPanel>().SelectMany(p => p.Children.OfType<Button>())) b.Padding = new(6, 3);
            _entries.Children.Add(Box(Layout("*,Auto", "Auto", 8, body, side), 12, "#161F30"));
        }
        if (_entries.Children.Count == 0)
            _entries.Children.Add(Label(cards.Count > 0 ? "No matching cards." : _manager.SelectedDeck?.IsCustom == true
                ? "This custom deck has no cards yet. Click '+ Add Card' to create one." : "No vocabulary cards in this list.", 13, Muted));
    }

    private async void Translate()
    {
        _translation?.Cancel();
        _notice.Text = "";
        var language = MeaningLanguages.Find(Data.FlashcardMeaningLanguage);
        var missing = VocabularyCheckRules.MissingTranslations(Data, _manager.Cards, language.Code);
        if (_checker == null || missing.Count == 0) return;
        using var request = _translation = new();
        using var resetNotice = request.Token.Register(() =>
        {
            if (_translation == request) _notice.Text = "";
        });
        _notice.Text = "Translating meanings…";
        try
        {
            foreach (var batch in missing.Chunk(AiVocabularyChecker.MaxBatch))
            {
                var texts = await _checker.TranslateMeaningsAsync(batch.Select(c => new MeaningToTranslate(c.Phrase, c.Meaning)).ToArray(), language, request.Token);
                if (request.IsCancellationRequested) return;
                _draft.Update(VocabularyCheckRules.AddTranslations(Data, language.Code, batch.Zip(texts, (c, t) => (c, t))));
                Populate();
            }
            _notice.Text = "";
        }
        catch (Exception) when (request.IsCancellationRequested) { }
        catch (Exception) { _notice.Text = "Translation unavailable. Showing English."; }
        finally { if (_translation == request) _translation = null; }
    }

    private void DeckDialog(bool rename)
    {
        var name = new TextBox { Name = "DeckName", Text = rename ? _manager.SelectedDeck?.Name : "", PlaceholderText = "Deck name" };
        Dialog(rename ? "Rename Deck" : "New Custom Deck", [name], () =>
        {
            if (rename) _manager.RenameSelectedDeck(name.Text ?? "");
            else _manager.CreateDeck(name.Text ?? "");
        });
        name.Focus();
    }

    private void Confirm(string name, Action remove) => Dialog("Confirm deletion", [Label($"Delete “{name}”?")], remove, true);

    private void CardDialog(FlashcardItem? card)
    {
        _phrase.Text = card?.Phrase;
        _ipa.Text = card?.PronunciationIpa;
        _meaning.Text = card?.Meaning;
        _example.Text = card?.Example;
        _autoFill.IsEnabled = true;
        Dialog(card == null ? "Add Custom Card" : "Edit Custom Card",
            [Layout("*,Auto", "Auto", 8, Label("Phrase"), _autoFill), _phrase, Label("Pronunciation (IPA, optional)"), _ipa,
             Label("Simple English Meaning"), _meaning, Label("Example Sentence"), _example], () =>
        {
            if (card?.CustomCardId is Guid id)
                _manager.UpdateCard(id, _phrase.Text ?? "", _ipa.Text, _meaning.Text ?? "", _example.Text ?? "");
            else _manager.AddCard(_phrase.Text ?? "", _ipa.Text, _meaning.Text ?? "", _example.Text ?? "");
        });
        _phrase.Focus();
    }

    private void Dialog(string title, Control[] fields, Action accept, bool delete = false)
    {
        _editor = new();
        _status.Text = "";
        var form = new StackPanel { Spacing = 9 };
        form.Children.Add(Label(title, 18, bold: true));
        foreach (var field in fields) form.Children.Add(field);
        form.Children.Add(_status);
        var buttons = Line(Btn(delete ? "Delete" : "Save", () =>
        {
            try { accept(); }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { _status.Text = ex.Message; return; }
            CloseDialog();
            Manage();
        }, delete ? Red : Blue), Btn("Cancel", CloseDialog));
        buttons.HorizontalAlignment = HorizontalAlignment.Right;
        form.Children.Add(buttons);
        var dialog = Box(new ScrollViewer { Content = form }, 18);
        dialog.Width = 420;
        dialog.VerticalAlignment = VerticalAlignment.Center;
        _root.Children[0].IsEnabled = false;
        _root.Children.Add(new Border { Background = Ink("#99000000"), Child = dialog });
    }

    private void CloseDialog()
    {
        _editor?.Cancel();
        _editor?.Dispose();
        _editor = null;
        _root.Children.RemoveAt(1);
        _root.Children[0].IsEnabled = true;
        foreach (var field in new Control[] { _autoFill, _phrase, _ipa, _meaning, _example, _status })
            if (field.Parent is Panel panel) panel.Children.Remove(field);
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
            _status.Text = "Configure an AI key in Settings first.";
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
            if (!cancellationToken.IsCancellationRequested) _status.Text = "AI auto-fill failed: " + error.Message;
            return false;
        }
        finally { if (!cancellationToken.IsCancellationRequested) _autoFill.IsEnabled = true; }
    }
}
