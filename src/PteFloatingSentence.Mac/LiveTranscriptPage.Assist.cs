using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;
using static PteFloatingSentence.Mac.SettingsUi;

namespace PteFloatingSentence.Mac;

/// <summary>AI help for a transcript: explain words, Vietnamese subtitles, summary and flashcards.</summary>
public sealed partial class LiveTranscriptPage
{
    private const int TranslationBatch = 12;
    private const int MaxPhrase = 120;
    private const string MeetingDeck = "Meeting words";

    private readonly Dictionary<string, string> _translations = [];
    private readonly SelectableTextBlock _assistText = new() { FontSize = 14, Foreground = Primary, TextWrapping = TextWrapping.Wrap };
    private Border _assist = null!;
    private Button _listen = null!, _flashcard = null!;
    private CancellationTokenSource _assistCancel = new(), _translateCancel = new();
    private ISentenceAudioPlayback? _playback;
    private TranscriptExplanation? _explanation;
    private string _selected = "", _selectedSentence = "", _explainedSentence = "";
    private bool _translating;

    private void BuildAssist()
    {
        _listen = Command("🔊 Listen", () => _ = ListenAsync());
        _flashcard = Command("+ Flashcard", AddFlashcard, "");
        var actions = Flow(_listen, _flashcard, Command("Copy", () => _ = MeetingUi.CopyAsync(this, _assistText.Text ?? "")),
            Command("Close", () => { _assist.IsVisible = false; _explanation = null; }));
        _assist = PanelCard(Column(new ScrollViewer { MaxHeight = 86, Content = _assistText }, actions));
        _assist.IsVisible = false;
    }

    private void CancelAssist()
    {
        _assistCancel.Cancel();
        _assistCancel = new CancellationTokenSource();
        _playback?.Dispose();
        _playback = null;
    }

    private void CancelTranslation()
    {
        _translateCancel.Cancel();
        _translateCancel = new CancellationTokenSource();
    }

    private AiTranscriptAssistant? ReadyAssistant()
    {
        if (_services.Assistant is { HasKey: true } assistant) return assistant;
        SetStatus("Set up an AI key on the AI page first.");
        return null;
    }

    private void ShowAssist(string text, TranscriptExplanation? explanation = null)
    {
        _explanation = explanation;
        _assistText.Text = text;
        _listen.IsVisible = _flashcard.IsVisible = explanation != null;
        _flashcard.IsEnabled = true;
        _assist.IsVisible = true;
    }

    // ---------- Explain ----------

    private void Select(string? text, string sentence)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        _selected = text.Trim();
        _selectedSentence = sentence;
    }

    private void ExplainWord(string? text, string sentence)
    {
        var word = (text ?? "").Trim().Trim('.', ',', '?', '!', ';', ':', '"', '\'');
        if (word.Length > 0) _ = ExplainAsync(word, sentence);
    }

    private void ExplainSelection()
    {
        if (_selected.Length == 0) SetStatus("Select a word or phrase in the transcript first (or double-click a word).");
        else _ = ExplainAsync(_selected, _selectedSentence);
    }

    private async Task ExplainAsync(string phrase, string sentence)
    {
        if (ReadyAssistant() is not { } assistant) return;
        if (phrase.Length > MaxPhrase) phrase = phrase[..MaxPhrase];
        // A newer request replaces the previous explanation or summary.
        CancelAssist();
        var token = _assistCancel.Token;
        ShowAssist($"Explaining “{phrase}”…");
        try
        {
            var result = await assistant.ExplainAsync(phrase, sentence, token);
            if (token.IsCancellationRequested) return;
            _explainedSentence = sentence;
            ShowAssist($"{result.Phrase}  {result.Ipa}\n\nEN: {result.MeaningEnglish}\nVI: {result.MeaningVietnamese}\n\nExample: {result.Example}"
                + (result.Note.Length > 0 ? $"\n\nNote: {result.Note}" : ""), result);
        }
        catch (Exception ex)
        {
            if (!token.IsCancellationRequested) ShowAssist($"Could not explain: {ex.Message}");
        }
    }

    private async Task ListenAsync()
    {
        if (_explanation is not { } explanation || _services.NewPlayback is not { } create) return;
        if (_playback == null)
        {
            var playback = _playback = create();
            playback.StateChanged += state => Dispatcher.UIThread.Post(() =>
            {
                if (_playback == playback && state.Error != null) SetStatus($"Could not play audio: {state.Error}");
            });
        }
        var (voice, speed) = _services.Voice();
        try { await _playback.ToggleAsync($"{explanation.Phrase}. {explanation.Example}", voice, speed); }
        catch (Exception ex) { SetStatus($"Could not play audio: {ex.Message}"); }
    }

    private void AddFlashcard()
    {
        if (_explanation is not { } card) return;
        try
        {
            var settings = _controller.Settings;
            if (settings.CustomFlashcardDecks.All(d => d.Name != MeetingDeck)) settings = FlashcardRules.CreateCustomDeck(settings, MeetingDeck);
            var deck = settings.CustomFlashcardDecks.First(d => d.Name == MeetingDeck);
            var meaning = $"{card.MeaningEnglish} — {card.MeaningVietnamese}";
            var example = string.IsNullOrWhiteSpace(_explainedSentence) ? card.Example : _explainedSentence.Trim();
            var validation = FlashcardRules.ValidateCustomCard(card.Phrase, card.Ipa, meaning, example, deck);
            if (!validation.IsValid)
            {
                SetStatus(validation.Error ?? "Could not add the card.");
                return;
            }
            _controller.Update(FlashcardRules.AddCustomCard(settings, deck.Id, card.Phrase, card.Ipa, meaning, example));
            _flashcard.IsEnabled = false;
            SetStatus($"Added “{card.Phrase}” to the “{MeetingDeck}” deck.");
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { SetStatus($"Could not add the card: {ex.Message}"); }
    }

    // ---------- Vietnamese subtitles ----------

    private static string KeyOf(TranscriptLine line) => $"{line.Source}|{line.Start:F2}|{line.Text}";

    private string? TranslationFor(TranscriptLine line) =>
        _vietnamese.IsChecked == true && line.IsFinal ? _translations.GetValueOrDefault(KeyOf(line)) : null;

    private void ShowTranslations()
    {
        foreach (var row in Rows) row.Show(row.Line);
    }

    /// <summary>Translates finished lines in batches until none is left. A failed batch is not retried.</summary>
    private async Task TranslateAsync()
    {
        if (_translating || _vietnamese.IsChecked != true || _services.Assistant is not { HasKey: true } assistant) return;
        _translating = true;
        var token = _translateCancel.Token;
        try
        {
            while (_vietnamese.IsChecked == true && !token.IsCancellationRequested)
            {
                var batch = Rows.Select(r => r.Line).Where(l => l.IsFinal && !_translations.ContainsKey(KeyOf(l))).Take(TranslationBatch).ToList();
                if (batch.Count == 0) return;
                IReadOnlyList<string> result;
                try { result = await assistant.TranslateToVietnameseAsync(batch.Select(l => l.Text).ToList(), token); }
                catch (Exception ex)
                {
                    if (token.IsCancellationRequested) return;
                    SetStatus($"Translation failed: {ex.Message}");
                    result = [];
                }
                for (var i = 0; i < batch.Count; i++) _translations[KeyOf(batch[i])] = i < result.Count ? result[i] : "";
                ShowTranslations();
                if (result.Count == 0) return;
                await Task.Delay(TimeSpan.FromSeconds(1));
            }
        }
        finally { _translating = false; }
    }

    // ---------- Summary ----------

    private async Task SummariseAsync()
    {
        if (Selected is not { } recording)
        {
            SetStatus("Select a saved recording in the library first.");
            return;
        }
        if (recording.Summary is { Length: > 0 } saved)
        {
            ShowAssist(saved);
            return;
        }
        if (ReadyAssistant() is not { } assistant) return;
        CancelAssist();
        var token = _assistCancel.Token;
        ShowAssist("Summarising…");
        _summarise.IsEnabled = false;
        try
        {
            var text = (await assistant.SummarizeAsync(recording, token)).ToPlainText();
            if (token.IsCancellationRequested) return;
            // The recording may have been renamed or deleted meanwhile.
            if (_services.Recordings.List().FirstOrDefault(r => r.Id == recording.Id) is not { } current) return;
            _services.Recordings.Save(current with { Summary = text });
            if (_session == null && Selected?.Id == recording.Id) LoadRecordings(recording.Id);
            ShowAssist(text);
        }
        catch (Exception ex)
        {
            if (!token.IsCancellationRequested) ShowAssist($"Could not summarise: {ex.Message}");
        }
        finally { _summarise.IsEnabled = true; }
    }
}
