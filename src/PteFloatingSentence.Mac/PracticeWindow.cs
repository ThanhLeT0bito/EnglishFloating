using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Mac;

public sealed class PracticeWindow : Window
{
    private static readonly IBrush CorrectBrush = new SolidColorBrush(Color.Parse("#FF34D399"));
    private static readonly IBrush SkippedBrush = new SolidColorBrush(Color.Parse("#FFF59E0B"));
    private static readonly IBrush WrongBrush = new SolidColorBrush(Color.Parse("#FFEF4444"));
    private static readonly IBrush ActiveBrush = new SolidColorBrush(Color.Parse("#FF38BDF8"));
    private IBrush _textBrush = Brushes.White;
    private static readonly IBrush FeedbackBrush = new SolidColorBrush(Color.Parse("#FFFCA5A5"));

    private readonly MacAppController _controller;
    private readonly Action<bool> _activeChanged;
    private readonly ISentenceAudioPlayback? _audio;
    private bool _active;

    private readonly TextBlock _title = new()
    {
        FontSize = 11,
        FontWeight = FontWeight.SemiBold,
        Foreground = ActiveBrush,
        VerticalAlignment = VerticalAlignment.Center
    };
    private readonly Button _audioBtn = new() { Content = "🔊", Focusable = false, Classes = { "icon" } };
    private readonly TextBlock _countdownText = new()
    {
        FontSize = 11,
        FontWeight = FontWeight.SemiBold,
        Foreground = CorrectBrush
    };
    private readonly Border _countdownBadge;
    private readonly DispatcherTimer _countdownTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private int _countdownRemaining;

    private readonly WrapPanel _sentencePanel = new()
    {
        Orientation = Orientation.Horizontal,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(0, 4)
    };
    private readonly TextBox _answer = new()
    {
        Classes = { "inline" },
        PlaceholderText = "_",
        MinWidth = 6,
        MinHeight = 28,
        FontSize = 24,
        Padding = new Thickness(2, 0),
        HorizontalAlignment = HorizontalAlignment.Center,
        TextAlignment = TextAlignment.Center,
        HorizontalContentAlignment = HorizontalAlignment.Center,
        Foreground = ActiveBrush,
        CaretBrush = Brushes.White,
        VerticalAlignment = VerticalAlignment.Center
    };

    private readonly Border _answerSlot = new() { Margin = new Thickness(2, 2, 4, 2) };
    private readonly TextBlock _feedback = new()
    {
        Foreground = FeedbackBrush,
        FontSize = 12,
        VerticalAlignment = VerticalAlignment.Center,
        IsVisible = false
    };
    private readonly Button _revealBtn = new()
    {
        Content = "👁",
        Classes = { "icon" },
        IsVisible = false
    };
    private readonly Border _completionPanel;

    private ReviewPracticeSession? _session;
    private readonly HashSet<int> _skippedPositions = [];
    private string? _practiceAnswer;
    private bool _practiceAnswerShown;

    public PracticeWindow(
        MacAppController controller,
        Action openSettings,
        Action<bool> activeChanged,
        ISentenceAudioPlayback? audio = null, Action? startWriting = null, Action? quit = null)
    {
        _controller = controller;
        _activeChanged = activeChanged;
        _audio = audio;

        Title = "EnglishFloating practice";
        Topmost = true;
        ShowInTaskbar = false;
        Width = 904; // A 780px card with a 62px navigation gutter on each side.
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowDecorations = Avalonia.Controls.WindowDecorations.None;
        Background = Brushes.Transparent;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        MacWindowSpaces.Attach(this);

        _countdownBadge = new Border
        {
            Padding = new Thickness(7, 1),
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(Color.Parse("#2634D399")),
            BorderBrush = CorrectBrush,
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = false,
            Child = _countdownText
        };
        ToolTip.SetTip(_countdownBadge, "The sentence audio plays automatically when the countdown ends");

        _countdownTimer.Tick += (_, _) =>
        {
            if (!_active || _session is null) { CancelAudioCountdown(); return; }
            _countdownRemaining--;
            if (_countdownRemaining > 0)
            {
                _countdownText.Text = $"Audio in {_countdownRemaining}s";
                return;
            }
            CancelAudioCountdown();
            _ = AutoPlayCurrentAsync();
        };

        Action<AudioPlaybackState>? audioStateChanged = null;
        if (_audio is not null)
        {
            ToolTip.SetTip(_audioBtn, "Play audio (TTS)");
            _audioBtn.Click += async (_, _) =>
            {
                try
                {
                    if (_answer.IsEnabled) _answer.Focus();
                    CancelAudioCountdown();
                    await ToggleAudioAsync();
                }
                catch { /* playback errors are surfaced via AudioPlaybackState */ }
            };
            audioStateChanged = state => Dispatcher.UIThread.Post(() =>
            {
                _audioBtn.Content = state.IsLoading ? "…" : state.IsPlaying ? "⏹" : "🔊";
                ToolTip.SetTip(_audioBtn, state.Error ?? "Play audio (TTS)");
            });
            _audio.StateChanged += audioStateChanged;
        }

        var back = new Button { Content = "‹", Classes = { "circle" }, VerticalAlignment = VerticalAlignment.Center };
        var next = new Button { Content = "›", Classes = { "circle" }, VerticalAlignment = VerticalAlignment.Center };
        back.Margin = new Thickness(6, 0, 8, 0);
        next.Margin = new Thickness(8, 0, 6, 0);
        var skip = new Button { Content = "Skip", Classes = { "card" } };
        var exit = new Button { Content = "✕ Exit", Classes = { "card" } };
        ToolTip.SetTip(skip, "Skip word (Tab)");

        back.Click += (_, _) => { if (_session is not null) ShowPracticeSentence(_session.RetestPreviousSentence); };
        next.Click += (_, _) => { if (_session is not null) ShowPracticeSentence(_session.MoveNextSentence); };
        skip.Click += (_, _) => SkipCurrentWord();
        exit.Click += (_, _) => Stop();

        var leftHeader = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        leftHeader.Children.Add(_title);
        if (_audio is not null)
        {
            leftHeader.Children.Add(_audioBtn);
            leftHeader.Children.Add(_countdownBadge);
        }

        var rightHeader = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        rightHeader.Children.Add(skip);
        rightHeader.Children.Add(exit);

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 4) };
        header.Children.Add(leftHeader);
        Grid.SetColumn(rightHeader, 1);
        header.Children.Add(rightHeader);

        _revealBtn.Click += (_, _) => TogglePracticeAnswer();
        var feedbackRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            Spacing = 6,
            Margin = new Thickness(0, 4, 0, 0)
        };
        feedbackRow.Children.Add(_feedback);
        feedbackRow.Children.Add(_revealBtn);

        var restartBtn = new Button { Content = "Restart", Classes = { "card" }, Margin = new Thickness(10, 0, 0, 0) };
        restartBtn.Click += (_, _) => Restart();
        var completionRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        completionRow.Children.Add(new TextBlock
        {
            Text = "All sentences completed!",
            FontWeight = FontWeight.SemiBold,
            FontSize = 12,
            Foreground = CorrectBrush,
            VerticalAlignment = VerticalAlignment.Center
        });
        completionRow.Children.Add(restartBtn);
        _completionPanel = new Border
        {
            Margin = new Thickness(0, 6, 0, 0),
            Background = new SolidColorBrush(Color.Parse("#26059669")),
            BorderBrush = new SolidColorBrush(Color.Parse("#FF10B981")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 6),
            IsVisible = false,
            Child = completionRow
        };

        var body = new StackPanel { Spacing = 6 };
        body.Children.Add(header);
        body.Children.Add(_sentencePanel);
        body.Children.Add(feedbackRow);
        body.Children.Add(_completionPanel);

        _answerSlot.Child = _answer;
        _answer.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Tab)
            {
                e.Handled = true;
                SkipCurrentWord();
                return;
            }
            if (e.Key is Key.Enter or Key.Space)
            {
                e.Handled = true;
                Submit();
            }
        };
        _answer.TextChanged += (_, _) =>
        {
            if (_answer.Foreground == WrongBrush) _answer.Foreground = _textBrush;
        };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Stop();
            }
        };

        var card = new Border
        {
            Padding = new Thickness(18, 10),
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(2),
            Background = new SolidColorBrush(Color.Parse("#E6121722")),
            BorderBrush = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.Parse("#FF3B82F6"), 0),
                    new GradientStop(Color.Parse("#FF5EEAD4"), 1)
                }
            },
            Child = body
        };
        card.PointerPressed += (_, e) =>
        {
            if (e.Source is Visual v && v.GetSelfAndVisualAncestors().Any(a => a is TextBox or Button)) return;
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                BeginMoveDrag(e);
        };
        var layout = new Grid { ColumnDefinitions = new ColumnDefinitions("62,*,62"), Background = Brushes.Transparent };
        layout.ContextMenu = OverlayMenu.Create(("Exit Practice", Stop), ("Start Writing", startWriting),
            ("Settings", openSettings), ("Exit", quit));
        Grid.SetColumn(card, 1);
        Grid.SetColumn(next, 2);
        layout.Children.Add(back);
        layout.Children.Add(card);
        layout.Children.Add(next);
        void Navigation(bool hover) =>
            back.IsVisible = next.IsVisible = hover && _session?.List.Sentences.Count > 1;
        Navigation(false);
        PointerEntered += (_, _) => Navigation(true);
        PointerExited += (_, _) => Navigation(false);
        Opened += (_, _) => Navigation(IsPointerOver);
        Content = layout;

        void OnControllerChanged(object? _, EventArgs __)
        {
            if (!_active || _session is null) return;
            var list = _controller.Settings.StudyLists.FirstOrDefault(l => l.Id == _session.List.Id);
            if (list is null || list.Sentences.Count == 0) { Stop(); return; }
            if (!list.Sentences.Select(s => (s.Id, s.Text, s.IsCompleted)).SequenceEqual(
                    _session.List.Sentences.Select(s => (s.Id, s.Text, s.IsCompleted))))
            {
                _session = CreateSession(list);
                Navigation(IsPointerOver);
                ShowPracticeSentence(() => { });
            }
            else if (_session.Mode != _controller.Settings.PracticeMode)
            {
                ShowPracticeSentence(() => _session.SetMode(_controller.Settings.PracticeMode));
            }
        }
        _controller.Changed += OnControllerChanged;
        Closing += (_, e) =>
        {
            if (e.CloseReason != WindowCloseReason.WindowClosing) return;
            e.Cancel = true;
            Stop();
        };
        Closed += (_, _) =>
        {
            CancelAudioCountdown();
            _controller.Changed -= OnControllerChanged;
            if (_audio is not null && audioStateChanged is not null) _audio.StateChanged -= audioStateChanged;
        };
    }

    private ReviewPracticeSession CreateSession(StudyList list) => new(list,
        onSentenceCompleted: (sentenceId, completed) =>
        {
            var updated = StudyListRules.MarkSentenceCompleted(_controller.Settings, list.Id, sentenceId, completed);
            // Keep this session in sync before the controller notifies both practice views.
            var current = updated.StudyLists.FirstOrDefault(l => l.Id == list.Id);
            if (current != null) _session?.RefreshList(current);
            _controller.Update(updated);
        }, mode: _controller.Settings.PracticeMode);

    public void Start(StudyList list)
    {
        _session = CreateSession(list);
        _active = true;
        _activeChanged(true);
        ShowPracticeSentence(() => { });
        Show();
        Activate();
        if (_answer.IsEnabled) _answer.Focus();
    }

    public void Stop()
    {
        if (!_active) return;
        CancelAudioCountdown();
        _audio?.Stop();
        _active = false;
        Hide();
        _activeChanged(false);
    }

    private void Restart()
    {
        if (_session is null) return;
        var listId = _session.List.Id;
        var current = _controller.Settings.StudyLists.FirstOrDefault(l => l.Id == listId);
        if (current is null) { Stop(); return; }
        var reset = current with
        {
            Sentences = current.Sentences.Select(s => s with { IsCompleted = false }).ToArray()
        };
        _session.RefreshList(reset);
        _controller.Update(_controller.Settings with
        {
            StudyLists = _controller.Settings.StudyLists.Select(l => l.Id == listId ? reset : l).ToArray()
        });
        ShowPracticeSentence(_session.RestartList);
    }

    private void ShowPracticeSentence(Action move)
    {
        CancelAudioCountdown();
        _audio?.Stop();
        _skippedPositions.Clear();
        HidePracticeFeedback();
        _answer.Text = string.Empty;
        _answer.Foreground = _textBrush;
        move();
        Refresh();
        if (_session is { IsComplete: false })
            StartAudioCountdown();
    }

    private void Submit()
    {
        if (_session is null || _session.IsComplete || _session.CurrentHiddenPosition >= _session.CurrentReview.HiddenTokenIndexes.Count) return;
        var hiddenPos = _session.CurrentHiddenPosition;
        var result = _session.Submit(_answer.Text ?? string.Empty);
        if (result.IsCorrect)
        {
            _answer.Text = string.Empty;
            _answer.Foreground = _textBrush;
            HidePracticeFeedback();
            if (result.IsComplete)
                OnPracticeSentenceCompleted();
            else
                Refresh();
        }
        else
        {
            var tokenIndex = _session.CurrentReview.HiddenTokenIndexes[hiddenPos];
            var expected = _session.CurrentReview.Tokens[tokenIndex].SourceText;
            _answer.Foreground = WrongBrush;
            _answer.SelectAll();
            ShowPracticeMistake(expected);
        }
    }

    private void SkipCurrentWord()
    {
        if (_session is null || _session.IsComplete) return;
        var currentPos = _session.CurrentHiddenPosition;
        _skippedPositions.Add(currentPos);
        _answer.Text = string.Empty;
        _answer.Foreground = _textBrush;
        HidePracticeFeedback();
        var result = _session.SkipCurrentWord();
        if (result.IsComplete)
            OnPracticeSentenceCompleted();
        else
            Refresh();
    }

    private void OnPracticeSentenceCompleted()
    {
        if (_session is null) return;
        CancelAudioCountdown();
        if (_session.IsAllSentencesCompleted)
        {
            Refresh();
            return;
        }
        ShowPracticeSentence(_session.MoveNextSentence);
    }

    private void ShowPracticeMistake(string answer)
    {
        if (!string.Equals(_practiceAnswer, answer, StringComparison.Ordinal))
            _practiceAnswerShown = false;
        _practiceAnswer = answer;
        RenderPracticeFeedback();
    }

    private void HidePracticeFeedback()
    {
        _practiceAnswer = null;
        _practiceAnswerShown = false;
        RenderPracticeFeedback();
    }

    private void TogglePracticeAnswer()
    {
        if (_practiceAnswer is null) return;
        _practiceAnswerShown = !_practiceAnswerShown;
        RenderPracticeFeedback();
    }

    private void RenderPracticeFeedback()
    {
        if (_practiceAnswer is null)
        {
            _feedback.Text = string.Empty;
            _feedback.IsVisible = false;
            _revealBtn.IsVisible = false;
            return;
        }
        _feedback.Text = _practiceAnswerShown ? $"Try again. Answer: {_practiceAnswer}" : "Try again.";
        _feedback.IsVisible = true;
        _revealBtn.IsVisible = true;
        ToolTip.SetTip(_revealBtn, _practiceAnswerShown ? "Hide the answer" : "Show the answer");
    }

    private void StartAudioCountdown()
    {
        CancelAudioCountdown();
        if (_audio is null || _session is null) return;
        var text = _session.CurrentReview.OriginalText;
        if (string.IsNullOrWhiteSpace(text)) return;

        _countdownRemaining = PracticeAudioDelay.Normalize(_controller.Settings.PracticeAudioDelaySeconds);
        _countdownText.Text = $"Audio in {_countdownRemaining}s";
        _countdownBadge.IsVisible = true;
        _countdownTimer.Start();

        var (voice, speed) = PracticeVoiceAndSpeed();
        _ = _audio.PrefetchAsync(text, voice, speed);
    }

    private void CancelAudioCountdown()
    {
        _countdownTimer.Stop();
        _countdownRemaining = 0;
        _countdownBadge.IsVisible = false;
    }

    private async Task AutoPlayCurrentAsync()
    {
        try
        {
            if (_audio is null || !_active || _session is null) return;
            var state = _audio.State;
            if (state.IsLoading || state.IsPlaying) return;
            await ToggleAudioAsync();
        }
        catch { /* playback errors are surfaced via AudioPlaybackState */ }
    }

    private async Task ToggleAudioAsync()
    {
        if (_audio is null || _session is null) return;
        var text = _session.CurrentReview.OriginalText;
        if (string.IsNullOrWhiteSpace(text)) return;
        var (voice, speed) = PracticeVoiceAndSpeed();
        await _audio.ToggleAsync(text, voice, speed);
    }

    private (string Voice, double Speed) PracticeVoiceAndSpeed()
    {
        var st = _controller.Settings;
        var voice = string.IsNullOrWhiteSpace(st.TtsVoice) ? EdgeNeuralTtsService.DefaultVoice : st.TtsVoice;
        var speed = st.TtsSpeed is >= 0.8 and <= 1.2 ? st.TtsSpeed : 1.0;
        return (voice, speed);
    }

    private void Refresh()
    {
        if (_session is null) return;
        if (_session.List.Sentences.Count == 0)
        {
            _title.Text = "Practice · No sentences";
            _completionPanel.IsVisible = false;
            _sentencePanel.Children.Clear();
            _audioBtn.IsEnabled = false;
            return;
        }

        _title.Text = $"Practice · Sentence {_session.SentenceIndex + 1} of {_session.List.Sentences.Count}";
        _audioBtn.IsEnabled = !string.IsNullOrWhiteSpace(_session.CurrentReview.OriginalText);
        _completionPanel.IsVisible = _session.IsComplete && _session.IsAllSentencesCompleted;

        _sentencePanel.Children.Clear();
        var review = _session.CurrentReview;
        var fontSize = _controller.Settings.FontSize is >= 12 and <= 96 ? _controller.Settings.FontSize : AppSettings.Default.FontSize;
        _textBrush = ParseColor(_controller.Settings.TextColor, Brushes.White);
        _answer.Foreground = _answer.CaretBrush = _textBrush;
        _answer.FontSize = fontSize;

        var placedInput = false;
        for (var i = 0; i < review.Tokens.Count; i++)
        {
            var token = review.Tokens[i];
            if (!token.IsHidden)
            {
                _sentencePanel.Children.Add(new TextBlock
                {
                    Text = token.SourceText,
                    FontSize = fontSize,
                    Foreground = _textBrush,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(2, 2, 4, 2)
                });
                continue;
            }

            var hiddenPos = -1;
            for (var h = 0; h < review.HiddenTokenIndexes.Count; h++)
            {
                if (review.HiddenTokenIndexes[h] == i) { hiddenPos = h; break; }
            }

            var completed = _session.IsComplete || hiddenPos < _session.CurrentHiddenPosition;
            if (completed)
            {
                _sentencePanel.Children.Add(new TextBlock
                {
                    Text = token.SourceText,
                    FontSize = fontSize,
                    Foreground = _skippedPositions.Contains(hiddenPos) ? SkippedBrush : CorrectBrush,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(2, 2, 4, 2)
                });
            }
            else if (hiddenPos == _session.CurrentHiddenPosition)
            {
                placedInput = true;
                _answer.IsEnabled = true;
                _answerSlot.MinWidth = Math.Clamp(token.SourceText.Length * (fontSize * 0.58), 20, 720);
                _sentencePanel.Children.Add(_answerSlot);
            }
            else
            {
                _sentencePanel.Children.Add(new TextBlock
                {
                    Text = "_",
                    FontSize = fontSize,
                    Foreground = _textBrush,
                    TextAlignment = TextAlignment.Center,
                    MinWidth = Math.Max(20, token.SourceText.Length * (fontSize * 0.58)),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(2, 2, 4, 2)
                });
            }
        }

        _answer.IsEnabled = placedInput;
        if (placedInput) _answer.Focus();
    }

    private static IBrush ParseColor(string value, IBrush fallback)
    {
        try { return new SolidColorBrush(Color.Parse(value)); }
        catch { return fallback; }
    }
}
