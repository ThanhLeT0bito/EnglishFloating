using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;
using static PteFloatingSentence.Mac.FlashcardUi;

namespace PteFloatingSentence.Mac;

public sealed partial class FlashcardSettingsPage
{
    private FloatingFlashcardSession? _study;
    private IReadOnlyList<VocabularyCheckQuestion>? _quiz;
    private readonly List<FlashcardItem> _missed = [];
    private int _index;
    private int _firstTryCorrect;
    private bool _secondTry;
    private Action<bool>? _selfGrade;
    private Action? _nextQuestion;
    private CancellationTokenSource? _grading;

    private void HandleKey(object? sender, KeyEventArgs e)
    {
        if (_editor != null)
        {
            if (e.Key != Key.Escape) return;
            CloseDialog();
        }
        else if (e.Key == Key.Escape && (_study != null || _quiz != null)) ExitSession();
        else if (e.KeyModifiers != KeyModifiers.None) return;
        else if (e.Key == Key.A && _study?.CurrentCard is { } card) PlayCardSafe(card);
        else if (_quiz != null && _selfGrade != null && e.Key is Key.D1 or Key.NumPad1 or Key.D2 or Key.NumPad2)
            _selfGrade(e.Key is Key.D2 or Key.NumPad2);
        else if (_quiz != null && _nextQuestion != null && e.Key == Key.Enter) _nextQuestion();
        else if (_study != null && StudyKey(e.Key, _study)) ShowStudy();
        else return;
        e.Handled = true;
    }

    private void ExitSession()
    {
        if (_study == null && _quiz == null) return;
        _grading?.Cancel();
        _audio?.Stop();
        _study = null;
        _quiz = null;
        _selfGrade = null;
        _nextQuestion = null;
        Manage();
    }

    private Button Listen(FlashcardItem card) => Btn("🔊 Listen", () => PlayCardSafe(card));

    private async void PlayCardSafe(FlashcardItem card)
    {
        try { await PlayCard(card, Data, _audio); }
        catch { /* playback errors are surfaced via AudioPlaybackState */ }
    }

    private void StartStudy(bool scheduled)
    {
        if (_manager.SelectedDeck is not { } deck) return;
        _translation?.Cancel();
        _audio?.Stop();
        _manager.SelectDeck(deck.DeckKey);
        _notice.Text = "";
        var review = scheduled ? DueCards.Build(Data, _manager.Cards, DateOnly.FromDateTime(DateTime.Now)) : null;
        _study = new(_draft, review);
        ShowStudy();
    }

    private void ShowStudy()
    {
        _notice.Text = _study?.Feedback ?? "";
        if (_study is not { CurrentCard: { } card } session)
        {
            ExitSession();
            if (_dirty) _notice.Text += "  Select Save changes to keep your progress.";
            return;
        }
        var header = Layout("*,Auto", "Auto", 8, Wrap(Label(session.DeckName, 16, bold: true),
            Label($"Card {session.CurrentIndex + 1} / {session.CardCount}", 13, Muted), TagLabel(card.State.ToString())),
            Line(Listen(card), Btn("✓ Done", () => { session.MarkDone(); ShowStudy(); }), Btn("Exit Study (Esc)", ExitSession)));
        var face = Face(session, Data, false, () => { session.Flip(); ShowStudy(); });
        face.MaxWidth = 500;
        face.MaxHeight = 260;
        var nav = Navigation(session, false, ShowStudy);
        nav.MaxWidth = 490;
        _main.Child = Layout("*", "Auto,*,Auto", 12, header, face, nav);
        face.Focus();
    }

    private void StartCheck(IReadOnlyList<FlashcardItem> cards)
    {
        _quiz = VocabularyCheckRules.PickQuestions(cards, Data.VocabularyCheckDirection);
        _index = 0;
        _firstTryCorrect = 0;
        _notice.Text = "";
        _missed.Clear();
        ShowQuestion();
    }

    private void ShowQuestion()
    {
        _selfGrade = null;
        _nextQuestion = null;
        if (_quiz == null) return;
        if (_index == _quiz.Count)
        {
            var summary = Line(Label($"Correct   {_index - _missed.Count} / {_index} · First try {_firstTryCorrect}", 18, bold: true),
                Btn("Retry missed", () => StartCheck(_missed.ToArray()), Blue, _missed.Count > 0), Btn("Exit Check (Esc)", ExitSession));
            summary.HorizontalAlignment = HorizontalAlignment.Center;
            _main.Child = summary;
            return;
        }
        _secondTry = false;
        var question = _quiz[_index];
        var card = question.Card;
        var word = question.Direction == VocabularyCheckDirection.MeaningToWord;
        var meaning = Meaning(Data, card);
        var listen = Listen(card);
        listen.IsVisible = !word;
        listen.Focusable = false;
        var header = Layout("*,Auto", "Auto", 8, Wrap(Label("Check · " + _manager.SelectedDeck?.Name, 16, bold: true),
            Label($"Word {_index + 1} / {_quiz.Count}", 13, Muted), TagLabel($"✓ {_index - _missed.Count}   ✗ {_missed.Count}")),
            Line(listen, Btn("Exit Check (Esc)", ExitSession)));
        var answer = new TextBox { Name = "Answer", PlaceholderText = word ? "Type the word…" : "Type the meaning…",
            MaxLength = AiVocabularyChecker.MaxAnswerLength };
        var feedback = Label("", 13, "#FBBF24");
        var example = Label("“" + VocabularyCheckRules.MaskPhrase(card.Example, card.Phrase) + "”", 12, Muted);
        example.FontStyle = FontStyle.Italic;
        example.IsVisible = !string.IsNullOrWhiteSpace(card.Example);
        var check = Btn("Check (Enter)", () => { }, Blue, false);
        answer.TextChanged += (_, _) => check.IsEnabled = !answer.IsReadOnly && !string.IsNullOrWhiteSpace(answer.Text);
        var bottom = Line(check);
        bottom.HorizontalAlignment = HorizontalAlignment.Center;
        var reveal = Btn("◉", () => { });
        reveal.Click += (_, _) =>
        {
            Grade(false, "Answer shown · review again today.");
            answer.Focus();
        };
        ToolTip.SetTip(reveal, "Show answer");
        var prompt = Layout("*", "Auto,Auto,Auto,Auto,Auto", 10,
            Label(word ? "Which word means this?" : "What does this word mean?", 13, "#38BDF8", true),
            Label(word ? VocabularyCheckRules.MaskPhrase(meaning, card.Phrase) : card.Phrase, 20, bold: true),
            example, Layout("*,Auto", "Auto", 6, answer, reveal), feedback);
        prompt.VerticalAlignment = VerticalAlignment.Center;
        var surface = Box(new ScrollViewer { Content = prompt }, 26, "#161F30");
        surface.MaxWidth = 580;
        surface.MaxHeight = 280;
        _main.Child = Layout("*", "Auto,*,Auto", 12, header, surface, bottom);
        answer.Focus();
        answer.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter || !check.IsEnabled) return;
            e.Handled = true;
            _ = Submit();
        };
        check.Click += async (_, _) => await Submit();

        async Task Submit()
        {
            if (string.IsNullOrWhiteSpace(answer.Text)) { feedback.Text = "Enter an answer first."; return; }
            if (word)
            {
                var result = VocabularyCheckRules.CheckWord(card.Phrase, answer.Text);
                if (result == WordAnswerResult.Close && !_secondTry)
                {
                    _secondTry = true;
                    feedback.Text = "Almost! Try again.";
                    answer.Focus();
                    return;
                }
                Grade(result == WordAnswerResult.Correct);
                return;
            }
            if (_checker == null) { SelfGrade("Compare your answer"); return; }
            using var request = _grading = new();
            check.IsEnabled = reveal.IsEnabled = false;
            answer.IsReadOnly = true;
            feedback.Text = "Checking…";
            // This request is cancelled on the UI thread. Restore input before a retry can start,
            // even if the provider ignores cancellation or returns a result much later.
            using var resetInput = request.Token.Register(() =>
            {
                if (_grading != request) return;
                answer.IsReadOnly = false;
                reveal.IsEnabled = true;
                check.IsEnabled = !string.IsNullOrWhiteSpace(answer.Text);
                feedback.Text = "";
            });
            try
            {
                var result = await _checker.GradeMeaningAsync(card.Phrase, meaning, answer.Text.Trim(),
                    MeaningLanguages.Find(Data.FlashcardMeaningLanguage), request.Token);
                if (!request.IsCancellationRequested) Grade(result.IsCorrect, result.Feedback);
            }
            catch (Exception) when (request.IsCancellationRequested) { }
            catch (Exception) { SelfGrade("AI unavailable. Compare your answer"); }
            finally { if (_grading == request) _grading = null; }
        }

        void SelfGrade(string message)
        {
            feedback.Text = $"{message} · {card.Phrase} — {meaning}";
            listen.IsVisible = true;
            check.IsEnabled = reveal.IsEnabled = false;
            answer.IsReadOnly = true;
            bottom.Children.Clear();
            answer.Focus();
            _selfGrade = correct => Grade(correct);
            bottom.Children.Add(Btn("Incorrect", () => Grade(false), Red));
            bottom.Children.Add(Btn("Correct", () => Grade(true), Green));
        }

        void Grade(bool correct, string? note = null)
        {
            if (_nextQuestion != null) return;
            if (correct && !_secondTry && _selfGrade is null) _firstTryCorrect++;
            _selfGrade = null;
            if (!correct) _missed.Add(card);
            _draft.Update(FlashcardRules.ApplyRating(Data, card.CardKey, VocabularyCheckRules.RatingFor(correct, _secondTry), DateTimeOffset.UtcNow));
            _notice.Text = DueCards.NextReview(Data, card);
            feedback.Text = $"{(correct ? "Correct" : "Incorrect")} · {card.Phrase} — {meaning}  {note}";
            feedback.Foreground = Ink(correct ? "#34D399" : "#FCA5A5");
            listen.IsVisible = true;
            check.IsEnabled = reveal.IsEnabled = false;
            answer.IsReadOnly = true;
            bottom.Children.Clear();
            _nextQuestion = () => { _audio?.Stop(); _index++; ShowQuestion(); };
            var next = Btn(_index == _quiz.Count - 1 ? "See result (Enter)" : "Next (Enter)", _nextQuestion, Blue);
            bottom.Children.Add(next);
            next.Focus();
        }
    }
}
