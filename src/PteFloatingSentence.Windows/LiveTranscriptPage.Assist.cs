using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;
using Clipboard = System.Windows.Clipboard;
using TextBox = System.Windows.Controls.TextBox;

namespace PteFloatingSentence.Windows;

/// <summary>Explain words, subtitles in the learner's language, summary, flashcards — AI helpers for the transcript.</summary>
public partial class LiveTranscriptPage
{
    private const int TranslationBatchSize = 12;

    private readonly Dictionary<string, string> _translations = [];
    private readonly HashSet<string> _translating = [];
    private CancellationTokenSource? _assistCts;
    private SentenceAudioPlayback? _playback;
    private string _selectedText = string.Empty;
    private string _selectedSentence = string.Empty;
    private TranscriptExplanation? _explanation;
    private bool _translationRunning;
    private Func<string>? _nativeLanguage;
    private string? _appliedNative;

    /// <summary>The learner's language, read from settings by the owner.</summary>
    public Func<string>? NativeLanguage
    {
        get => _nativeLanguage;
        set
        {
            _nativeLanguage = value;
            RefreshNativeLanguage();
        }
    }

    private string Native => MeaningLanguages.NormalizeNative(NativeLanguage?.Invoke());

    /// <summary>App AI provider. Null → AI buttons explain that a key is needed.</summary>
    public AiTranscriptAssistant? Assistant { get; set; }

    /// <summary>Voice and speed from Display settings.</summary>
    public Func<(string Voice, double Speed)>? TtsPreferences { get; set; }

    /// <summary>User wants an explained word saved as a flashcard (owner adds it to a deck).</summary>
    public event Action<TranscriptExplanation, string>? AddFlashcardRequested;

    private bool _assistShutDown;

    private CancellationToken AssistToken => _assistShutDown
        ? new CancellationToken(canceled: true)
        : (_assistCts ??= new CancellationTokenSource()).Token;

    private void CancelAssist()
    {
        _assistCts?.Cancel();
        _assistCts?.Dispose();
        _assistCts = null;
        _translating.Clear();
        _translationRunning = false;
    }

    private bool EnsureAssistant()
    {
        if (Assistant is { HasKey: true })
        {
            return true;
        }
        SetStatus("Set up an AI key on the AI page first.");
        return false;
    }

    // ---------- Selection & explain ----------

    private void LineText_SelectionChanged(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox box && box.SelectionLength > 0)
        {
            _selectedText = box.SelectedText.Trim();
            _selectedSentence = box.Text;
        }
    }

    private void LineText_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        // TextBox selects the word itself; read it once WPF has finished updating the selection.
        if (sender is TextBox box)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                var word = box.SelectedText.Trim().Trim('.', ',', '?', '!', ';', ':', '"', '\'');
                if (word.Length > 0)
                {
                    _ = ExplainAsync(word, box.Text);
                }
            });
        }
    }

    private void ExplainButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedText.Length == 0)
        {
            SetStatus("Select a word or phrase in the transcript first (or double-click a word).");
            return;
        }
        _ = ExplainAsync(_selectedText, _selectedSentence);
    }

    private async Task ExplainAsync(string phrase, string sentence)
    {
        if (!EnsureAssistant())
        {
            return;
        }
        if (phrase.Length > 120)
        {
            phrase = phrase[..120];
        }
        ShowAssist($"Explaining “{phrase}”…", canSpeak: false, canFlashcard: false);
        var native = Native; // the answer is labelled with the language that was asked for
        try
        {
            var explanation = await Assistant!.ExplainAsync(phrase, sentence, AssistToken, native).ConfigureAwait(true);
            _explanation = explanation;
            var text = $"{explanation.Phrase}  {explanation.Ipa}\n\n" +
                       $"EN: {explanation.MeaningEnglish}\n" +
                       $"{MeaningLanguages.FindNative(native).ShortLabel}: {explanation.MeaningVietnamese}\n\n" +
                       $"Example: {explanation.Example}";
            if (explanation.Note.Length > 0)
            {
                text += $"\n\nNote: {explanation.Note}";
            }
            ShowAssist(text, canSpeak: true, canFlashcard: true);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            ShowAssist($"Could not explain: {ex.Message}", canSpeak: false, canFlashcard: false);
        }
    }

    private void ShowAssist(string text, bool canSpeak, bool canFlashcard)
    {
        AssistText.Text = text;
        SpeakAssistButton.IsEnabled = canSpeak;
        FlashcardAssistButton.IsEnabled = canFlashcard;
        FlashcardAssistButton.Visibility = canFlashcard || _explanation is not null ? Visibility.Visible : Visibility.Collapsed;
        AssistPanel.Visibility = Visibility.Visible;
    }

    private void CloseAssistButton_Click(object sender, RoutedEventArgs e)
    {
        AssistPanel.Visibility = Visibility.Collapsed;
        _explanation = null;
    }

    private void CopyAssistButton_Click(object sender, RoutedEventArgs e)
    {
        if (AssistText.Text.Length > 0)
        {
            Clipboard.SetText(AssistText.Text);
        }
    }

    private async void SpeakAssistButton_Click(object sender, RoutedEventArgs e)
    {
        var text = _explanation is { } ex ? $"{ex.Phrase}. {ex.Example}" : AssistText.Text;
        var (voice, speed) = TtsPreferences?.Invoke() ?? ("en-US-JennyNeural", 1.0);
        try
        {
            _playback ??= new SentenceAudioPlayback(new NAudioPlayer(), new EdgeNeuralTtsService(), new AudioCacheManager());
            await _playback.ToggleAsync(text, voice, speed).ConfigureAwait(true);
        }
        catch (Exception error)
        {
            SetStatus($"Could not play audio: {error.Message}");
        }
    }

    private void FlashcardAssistButton_Click(object sender, RoutedEventArgs e)
    {
        if (_explanation is null)
        {
            return;
        }
        if (AddFlashcardRequested is null)
        {
            SetStatus("Flashcards are not available here.");
            return;
        }
        AddFlashcardRequested.Invoke(_explanation, _selectedSentence);
        FlashcardAssistButton.IsEnabled = false;
    }

    /// <summary>Owner reports the result of adding a flashcard.</summary>
    public void ShowFlashcardResult(string message) => SetStatus(message);

    // ---------- Subtitles ----------

    // The language is part of the key, so a change hides the old subtitles and translates the lines again.
    private static string KeyOf(TranscriptLine line, string native) => $"{native}|{line.Source}|{line.Start:F2}|{line.Text}";

    private string? TranslationFor(TranscriptLine line) =>
        VietnameseCheck?.IsChecked == true && line.IsFinal && _translations.TryGetValue(KeyOf(line, Native), out var translation)
            ? translation
            : null;

    /// <summary>Called by the owner when the learner's language may have changed.</summary>
    public void RefreshNativeLanguage()
    {
        var native = Native;
        // The owner calls this after every settings change; only a new language may start translating.
        if (native == _appliedNative) return;
        _appliedNative = native;
        VietnameseCheck.Content = $"{MeaningLanguages.FindNative(native).Name} subtitles";
        RefreshTranslationsInView();
        QueueTranslations();
    }

    private void VietnameseCheck_Changed(object sender, RoutedEventArgs e)
    {
        RefreshTranslationsInView();
        QueueTranslations();
    }

    private void RefreshTranslationsInView()
    {
        for (var i = 0; i < _lines.Count; i++)
        {
            var updated = _lines[i] with { Translation = TranslationFor(_lines[i].Source) };
            if (!_lines[i].SameAs(updated))
            {
                _lines[i] = updated;
            }
        }
    }

    /// <summary>Translates final lines that have no translation yet, one batch at a time.</summary>
    private async void QueueTranslations()
    {
        if (_assistShutDown || VietnameseCheck.IsChecked != true || _translationRunning || Assistant is not { HasKey: true })
        {
            return;
        }
        var native = Native;
        var pending = _lines.Select(l => l.Source)
            .Where(l => l.IsFinal && !_translations.ContainsKey(KeyOf(l, native)) && !_translating.Contains(KeyOf(l, native)))
            .Take(TranslationBatchSize)
            .ToList();
        if (pending.Count == 0)
        {
            return;
        }

        _translationRunning = true;
        var keys = pending.Select(l => KeyOf(l, native)).ToList();
        foreach (var key in keys) _translating.Add(key);
        try
        {
            var result = await Assistant.TranslateAsync(pending.Select(l => l.Text).ToList(), AssistToken, native).ConfigureAwait(true);
            // Kept even if the language changed meanwhile: the key says which language it is.
            for (var i = 0; i < keys.Count; i++)
            {
                _translations[keys[i]] = result[i];
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            if (native == Native)
            {
                SetStatus($"Translation failed: {ex.Message}");
                foreach (var key in keys) _translations[key] = string.Empty; // don't retry forever
            }
        }
        finally
        {
            foreach (var key in keys) _translating.Remove(key);
            _translationRunning = false;
        }
        RefreshTranslationsInView();
        if (native != Native)
        {
            QueueTranslations(); // the language changed while this batch was running
            return;
        }
        // More lines may have arrived meanwhile (or older lines when viewing a long recording).
        if (_lines.Any(l => l.Source.IsFinal && !_translations.ContainsKey(KeyOf(l.Source, native))))
        {
            await Task.Delay(TimeSpan.FromSeconds(2)).ConfigureAwait(true);
            QueueTranslations();
        }
    }

    // ---------- Summary ----------

    private async void SummaryButton_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } selected)
        {
            SetStatus("Select a saved recording on the right first.");
            return;
        }
        if (selected.Recording.Summary is { Length: > 0 } saved)
        {
            _explanation = null;
            ShowAssist(saved, canSpeak: false, canFlashcard: false);
            return;
        }
        if (!EnsureAssistant())
        {
            return;
        }
        _explanation = null;
        ShowAssist("Summarising…", canSpeak: false, canFlashcard: false);
        SummaryButton.IsEnabled = false;
        try
        {
            var summary = await Assistant!.SummarizeAsync(selected.Recording, AssistToken, Native).ConfigureAwait(true);
            var text = summary.ToPlainText();
            _store.Save(selected.Recording with { Summary = text });
            ShowAssist(text, canSpeak: false, canFlashcard: false);
            ReloadRecordings(selected.Recording.Id);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            ShowAssist($"Could not summarise: {ex.Message}", canSpeak: false, canFlashcard: false);
        }
        finally
        {
            SummaryButton.IsEnabled = true;
        }
    }
}
