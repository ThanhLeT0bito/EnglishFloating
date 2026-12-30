using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;
using PteFloatingSentence.Windows.LiveTranscript;
using static PteFloatingSentence.Mac.MeetingUi;
using static PteFloatingSentence.Mac.SettingsUi;

namespace PteFloatingSentence.Mac;

/// <summary>
/// Voice English practice with an AI partner that answers aloud, suggests a better way to say each message and saves
/// every conversation. The microphone only listens during a voice draft. The owner calls <see cref="StopAsync"/>
/// when Settings hides and <see cref="StopForExit"/> on quit.
/// </summary>
public sealed class ConversationPage : UserControl
{
    private const int HoldMilliseconds = 350;

    private readonly MeetingServices _services;
    private readonly ComboBox _topic = Named(new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch }, "Conversation topic");
    private readonly ComboBox _level = Named(new ComboBox { ItemsSource = ConversationRules.Levels, SelectedItem = "A1", HorizontalAlignment = HorizontalAlignment.Stretch }, "Level");
    private readonly ComboBox _microphone = Named(new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch }, "Microphone");
    private readonly TextBox _scenario = Named(new TextBox { Name = "ConversationScenario", PlaceholderText = "Describe your topic or role-play", TextWrapping = TextWrapping.Wrap, MaxLines = 2, IsVisible = false }, "Custom topic");
    private readonly CheckBox _showText = new() { Content = "Show AI text", IsChecked = true };
    private readonly TextBlock _status = Copy("Pick a topic or choose Custom topic to write your own.", 13, Brush.Parse("#B3C4DB"));
    private readonly StackPanel _chat = new() { Spacing = 10, Margin = new(12) };
    private readonly ScrollViewer _chatScroll;
    private readonly StackPanel _empty;
    private readonly TextBlock _live = Copy("", 13, Brush.Parse("#93C5FD"));
    private readonly Border _hintPanel;
    private readonly TextBlock _hintEnglish = Copy("", 14, Brush.Parse("#CCFBF1"));
    private readonly TextBlock _hintVietnamese = Copy("", 13, Brush.Parse("#B3C4DB"));
    private readonly TextBox _draft = Named(new TextBox { Name = "ConversationDraft", PlaceholderText = "Type a message…", TextWrapping = TextWrapping.Wrap, MaxLines = 3 }, "Message");
    private readonly Button _start, _end, _talk, _hintButton, _discardButton, _send, _export, _delete;
    private readonly ListBox _history;
    private readonly MeetingLayout _layout;

    private LiveTranscriptSession? _session;
    private ConversationRecord? _record;
    private CancellationTokenSource? _cts;
    private ISentenceAudioPlayback? _playback;
    private CancellationTokenSource? _localSpeech;
    private Bubble? _speaking;
    private CancellationTokenSource? _hintRequest;
    private ReplyHint? _hint;
    private bool _busy, _starting, _talking, _finishing, _discarding, _loading, _confirmed;
    private ulong? _pressed;

    public ConversationPage(MeetingServices services)
    {
        _services = services;
        _start = Command("Start conversation", () => _ = StartAsync(), "");
        _end = Command("End", () => _ = EndAsync(), "danger");
        _talk = Tip(Command("🎤 Talk", () => _ = ToggleTalkAsync(), ""), "Click to start or stop. Hold and release to draft. Send submits your message.");
        _hintButton = Tip(Command("Hint", () => _ = ToggleHintAsync()), "Gợi ý câu trả lời theo ngữ cảnh và trình độ hiện tại");
        _discardButton = Named(Tip(Command("×", () => _ = DiscardAsync(), "danger"), "Discard message"), "Discard message");
        _send = Command("Send", () => _ = SendFromBoxAsync());
        _export = Command("Export .txt", () => _ = ExportAsync());
        _delete = Command("Delete", Delete, "danger");
        _history = History<ConversationRecord>("Conversation history",
            r => (r.Name, $"{r.CreatedAt.LocalDateTime:dd/MM HH:mm} · {r.Turns.Count} turns"));

        _topic.ItemsSource = ConversationTopic.All;
        _topic.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<ConversationTopic>((topic, _) => topic is null
            ? new Panel() : new StackPanel { Children = { Copy(topic.Title), Muted(topic.Vietnamese) } });
        _topic.SelectionChanged += (_, _) => _scenario.IsVisible = _topic.SelectedItem is ConversationTopic { IsCustom: true };
        _topic.SelectedItem = ConversationTopic.All.First(t => !t.IsCustom);
        _microphone.SelectionChanged += (_, _) => SaveMicrophone();
        _showText.IsCheckedChanged += (_, _) => ShowText();
        _history.SelectionChanged += (_, _) => ViewSelected();
        _draft.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; _ = SendFromBoxAsync(); } };
        OnText(_draft, UpdateDiscard);
        HideWhenEmpty(_live);
        _talk.AddHandler(PointerPressedEvent, TalkPressed, RoutingStrategies.Tunnel);
        _talk.AddHandler(PointerReleasedEvent, TalkReleased, RoutingStrategies.Tunnel);
        _talk.PointerCaptureLost += (_, _) => { if (_pressed != null) _ = FinishVoiceAsync(false); };

        var setup = new Grid { ColumnDefinitions = new("3*,84,2*"), ColumnSpacing = 8 };
        void Field(int column, string label, Control box)
        {
            var field = new StackPanel { Spacing = 4, Children = { Muted(label), box } };
            Grid.SetColumn(field, column);
            setup.Children.Add(field);
        }
        Field(0, "Topic", _topic);
        Field(1, "Level", Tip(_level, "A1 · Beginner, A2 · Elementary, B1–C1 · Intermediate to advanced"));
        Field(2, "Microphone", _microphone);
        var jump = Command("History ↓", () => _layout!.ShowHistory());
        var top = PanelCard(Column(setup, _scenario,
            Pair(Flow(_start, _end), Flow(_showText, jump)), _status));

        _hintPanel = new Border
        {
            IsVisible = false, Background = Brush.Parse("#102C31"), BorderBrush = Brush.Parse("#24605A"), BorderThickness = new(1),
            CornerRadius = new(8), Padding = new(10, 7),
            Child = new ScrollViewer { MaxHeight = 76, Content = new StackPanel { Children = { _hintEnglish, _hintVietnamese } } }
        };
        var typing = new Grid { ColumnDefinitions = new("Auto,Auto,*,Auto,Auto"), ColumnSpacing = 8 };
        foreach (var (control, column) in new (Control, int)[] { (_talk, 0), (_hintButton, 1), (_draft, 2), (_discardButton, 3), (_send, 4) })
        {
            Grid.SetColumn(control, column);
            typing.Children.Add(control);
        }
        var bottom = new StackPanel { Spacing = 8, Children = { _hintPanel, new ScrollViewer { MaxHeight = 60, Content = _live }, typing } };

        _chatScroll = new ScrollViewer { Content = _chat };
        _empty = new StackPanel
        {
            IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new(14, 0), Spacing = 6,
            Children = { Centered(Copy("Practice a conversation", 17, Primary, true)),
                Centered(Copy("Your AI partner speaks first. Click Talk or type, then press Send.", 13, Subtle)) }
        };
        var chatCard = new Border
        {
            Background = Brush.Parse("#111827"), BorderBrush = Brush.Parse("#334155"), BorderThickness = new(1), CornerRadius = new(8),
            Child = new Panel { Children = { _chatScroll, _empty } }
        };
        var workspace = new Grid { RowDefinitions = new("Auto,*,Auto"), RowSpacing = 10, Children = { top, chatCard, bottom } };
        Grid.SetRow(chatCard, 1);
        Grid.SetRow(bottom, 2);

        _layout = new MeetingLayout(workspace, PanelCard(Column(Heading("Conversation history"), _history, Flow(_export, _delete))), jump, _history, 110);
        Content = _layout;
        _end.IsEnabled = false;
        SetTalkControls(false);
        UpdateDiscard();
        UpdateHistoryButtons();

        AttachedToVisualTree += (_, _) => Load();
        DetachedFromVisualTree += (_, _) =>
        {
            HideHint();
            if (_talking) _ = FinishVoiceAsync(false);
        };
    }

    /// <summary>True while a conversation is running.</summary>
    public bool IsActive => _session != null;

    private static TextBlock Centered(TextBlock block)
    {
        block.TextAlignment = TextAlignment.Center;
        return block;
    }

    private void SetStatus(string text) => _status.Text = text;

    private void Load()
    {
        _loading = true;
        try
        {
            var options = _services.Recordings.LoadOptions();
            LoadMicrophones(_microphone, _services.Microphones(), options.MicrophoneDeviceId);
            _showText.IsChecked = !options.HideConversationText;
        }
        finally { _loading = false; }
        if (_session == null) LoadHistory((_history.SelectedItem as ConversationRecord)?.Id);
    }

    private bool SaveOptions(Func<LiveTranscriptOptions, LiveTranscriptOptions> change)
    {
        try
        {
            _services.Recordings.SaveOptions(change(_services.Recordings.LoadOptions()));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetStatus($"The preference could not be saved: {ex.Message}");
            return false;
        }
    }

    private void SaveMicrophone()
    {
        if (_loading) return;
        if (SaveOptions(o => o with { MicrophoneDeviceId = SelectedMicrophone(_microphone) }) && _session != null)
            SetStatus("Mic changed — it is used from the next Start conversation.");
    }

    private void ShowText()
    {
        foreach (var bubble in _chat.Children.OfType<Bubble>()) bubble.ShowText(_showText.IsChecked == true);
        if (!_loading) SaveOptions(o => o with { HideConversationText = _showText.IsChecked != true });
    }

    // ---------- Start / End ----------

    private async Task StartAsync()
    {
        if (_session != null || _busy || _topic.SelectedItem is not ConversationTopic topic) return;
        var scenario = topic.Resolve(_scenario.Text ?? "");
        if (scenario.Length == 0)
        {
            SetStatus("Enter a custom topic or choose one from the list.");
            _scenario.Focus();
            return;
        }
        if (_services.Assistant is not { HasKey: true } assistant)
        {
            SetStatus("Set up an AI key on the AI page first.");
            return;
        }

        _busy = _starting = true;
        SetStarted(true);
        SetStatus("Starting…");
        LiveTranscriptSession? session = null;
        var cancellation = _cts = new CancellationTokenSource();
        var token = cancellation.Token;
        try
        {
            var problem = await _services.MicrophoneProblemAsync();
            if (_cts != cancellation) return;
            if (problem != null)
            {
                SetStatus(problem);
                return;
            }
            StopSpeaking();
            _history.SelectedItem = null;
            ClearChat();
            var level = ConversationRules.NormalizeLevel(_level.SelectedItem as string);
            var now = DateTimeOffset.Now;
            _record = new ConversationRecord(Guid.NewGuid(), ConversationRules.DefaultName(topic.IsCustom ? scenario : topic.Title, now),
                scenario, level, now, []);

            session = _services.NewSession(_services.NewCapture(), new LiveTranscriptOptions(IncludeMicrophone: true,
                IncludeSystemAudio: false, MicrophoneDeviceId: SelectedMicrophone(_microphone)), store: null);
            session.LinesChanged += OnLinesChanged;
            session.StatusChanged += OnStatusChanged;
            _session = session;
            session.SetPaused(true);
            _end.IsEnabled = true;
            await Task.Run(session.StartAsync);
            if (_session != session) return;

            SetStatus("Opening the conversation…");
            var opening = await assistant.OpenConversationAsync(scenario, level, token);
            if (_session != session) return;
            var greeting = AddTurn(new ConversationTurn(ConversationRole.Assistant, opening));
            SetTalkControls(true);
            SetStatus("Click Talk or type, then press Send.");
            _ = SpeakAsync(greeting);
        }
        catch (Exception ex)
        {
            // End and a hidden window have already cleaned up and shown their own message.
            if (session != null && _session != session) return;
            await StopSessionAsync();
            SetStatus(ex is OperationCanceledException ? "Conversation cancelled." : $"Could not start: {ex.Message}");
        }
        finally
        {
            if (session == null || _session == session || _session == null)
            {
                _busy = _starting = false;
                SetStarted(_session != null);
            }
        }
    }

    private void SetStarted(bool started)
    {
        Enable(!started, _start, _topic, _level, _microphone, _scenario, _history);
        UpdateHistoryButtons();
    }

    private async Task EndAsync()
    {
        if (_session == null) return;
        await StopSessionAsync();
        SetStatus("Conversation ended. Start another when you are ready.");
    }

    private Task StopSessionAsync()
    {
        var session = DetachSession();
        if (session == null) return Task.CompletedTask;
        SaveRecord();
        _busy = _starting = false;
        SetStarted(false);
        LoadHistory(_record?.Turns.Count > 0 ? _record.Id : null, view: false);
        return Task.Run(async () =>
        {
            try { await session.StopAsync(); }
            catch (Exception) { /* Teardown errors must not block ending the conversation. */ }
        });
    }

    /// <summary>Cancels everything on screen and hands back the session that still has to be stopped.</summary>
    private LiveTranscriptSession? DetachSession()
    {
        var session = _session;
        var cancellation = _cts;
        _session = null;
        _cts = null;
        StopSpeaking();
        cancellation?.Cancel();
        if (session == null) return null;
        session.LinesChanged -= OnLinesChanged;
        session.StatusChanged -= OnStatusChanged;
        session.SetPaused(true);
        _talking = _finishing = false;
        _pressed = null;
        _draft.Text = "";
        ResetVoiceControls();
        SetTalkControls(false);
        _end.IsEnabled = false;
        return session;
    }

    /// <summary>Ends the conversation and all sound, e.g. when Settings hides. The page can start again.</summary>
    public async Task StopAsync()
    {
        var active = _session != null;
        await StopSessionAsync();
        if (active) SetStatus("Conversation ended because Settings was closed.");
    }

    /// <summary>Quit: releases the microphone before the process ends. Never waits on the UI thread.</summary>
    public void StopForExit()
    {
        var session = DetachSession();
        SaveRecord();
        if (session != null) Task.Run(session.StopAsync).Wait(TimeSpan.FromSeconds(3));
    }

    // ---------- Talk ----------

    // A tap latches the mic. A longer press ends dictation on release, never submits.
    private void TalkPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(_talk).Properties.IsLeftButtonPressed) return;
        e.Handled = true;
        if (_talking)
        {
            _ = FinishVoiceAsync(false);
            return;
        }
        StartTalking();
        if (!_talking) return;
        e.Pointer.Capture(_talk);
        _pressed = e.Timestamp;
    }

    private void TalkReleased(object? sender, PointerReleasedEventArgs e)
    {
        var pressed = _pressed;
        _pressed = null;
        e.Pointer.Capture(null);
        e.Handled = true;
        if (pressed != null && e.Timestamp - pressed.Value >= HoldMilliseconds) _ = FinishVoiceAsync(false);
    }

    /// <summary>Keyboard and accessibility activation; the mouse is handled above.</summary>
    private Task ToggleTalkAsync()
    {
        if (_talking) return FinishVoiceAsync(false);
        StartTalking();
        return Task.CompletedTask;
    }

    private void StartTalking()
    {
        if (_session == null || _talking || _busy || _finishing) return;
        _talking = true;
        _discarding = false;
        StopSpeaking();
        _session.TakeText();
        _session.SetPaused(false);
        _talk.Content = "■ Stop";
        _live.Text = "";
        UpdateDiscard();
        SetStatus("Listening… Stop to edit, × to discard, or Send.");
    }

    private void UpdateDiscard() =>
        _discardButton.IsVisible = _talking || (_finishing && !_discarding) || !string.IsNullOrEmpty(_draft.Text);

    private void ResetVoiceControls()
    {
        _talk.Content = "🎤 Talk";
        _draft.IsReadOnly = false;
        _live.Text = "";
        UpdateDiscard();
    }

    private async Task DiscardAsync()
    {
        _discarding = true;
        _draft.Text = _live.Text = "";
        if (_talking) await FinishVoiceAsync(false);
        else UpdateDiscard();
        if (_session != null && !_talking) SetStatus("Draft discarded.");
    }

    private async Task FinishVoiceAsync(bool send)
    {
        var session = _session;
        if (!_talking || session == null) return;
        _pressed = null;
        _talking = false;
        _finishing = true;
        Enable(false, _talk, _send);
        _draft.IsReadOnly = true;
        _talk.Content = "Finishing…";
        SetStatus(_discarding ? "Draft discarded." : "Finishing speech recognition…");
        var token = _cts?.Token ?? CancellationToken.None;
        try
        {
            session.SetPaused(true);
            // Drain even discarded speech so its last words do not enter the next draft.
            session.FlushAudio(TimeSpan.FromSeconds(1));
            for (var i = 1; i <= 40; i++)
            {
                await Task.Delay(150, token);
                if (i >= 8 && !session.HasPartialText) break;
            }
            if (_session != session) return;
            var text = ConversationRules.CleanUtterance(session.TakeText());
            if (_discarding) return;
            if (text == null)
            {
                SetStatus("Didn't catch that — try again or send your typed draft.");
                return;
            }
            _draft.Text = $"{_draft.Text?.TrimEnd()} {text}".TrimStart();
            _draft.CaretIndex = _draft.Text.Length;
            SetStatus("Review your message, then press Send.");
        }
        catch (OperationCanceledException) { return; }
        finally
        {
            if (_session == session)
            {
                _finishing = false;
                ResetVoiceControls();
                SetTalkControls(true);
            }
        }
        if (send) await SubmitDraftAsync();
        else if (IsEffectivelyVisible) _draft.Focus();
    }

    // ---------- Send ----------

    private Task SendFromBoxAsync() => _busy || _finishing || _session == null ? Task.CompletedTask
        : _talking ? FinishVoiceAsync(true) : SubmitDraftAsync();

    private async Task SubmitDraftAsync()
    {
        if (ConversationRules.CleanUtterance(_draft.Text) is not { } text || _busy || _record is not { } record
            || _session is not { } session || _services.Assistant is not { } assistant || _cts is not { } cts) return;
        _draft.Text = "";
        _busy = true;
        SetTalkControls(false);
        SetStatus("Thinking…");
        var turn = new ConversationTurn(ConversationRole.User, text);
        var bubble = AddTurn(turn);
        try
        {
            var reply = await assistant.ReplyAsync(record.Scenario, record.Level, record.Turns, text, cts.Token);
            if (_session != session) return;
            var coached = turn with { BetterWay = reply.BetterWay, Note = reply.Note };
            bubble.ShowFeedback(coached);
            _record = record with { Turns = [.. record.Turns, coached] };
            var answer = AddTurn(new ConversationTurn(ConversationRole.Assistant, reply.Reply));
            SetStatus("Your turn — click Talk or type.");
            SaveRecord();
            _ = SpeakAsync(answer);
        }
        catch (Exception ex)
        {
            if (_session == session) SetStatus(ex is OperationCanceledException ? "Cancelled." : $"The AI could not reply: {ex.Message}");
        }
        finally
        {
            if (_session == session)
            {
                _busy = false;
                SetTalkControls(true);
            }
        }
    }

    private void SetTalkControls(bool enabled)
    {
        if (!enabled)
        {
            HideHint();
            _hint = null;
        }
        _hintButton.IsEnabled = enabled && _record?.Turns.LastOrDefault()?.Role == ConversationRole.Assistant;
        Enable(enabled, _talk, _draft, _send);
    }

    // ---------- Hint ----------

    private void HideHint()
    {
        var request = _hintRequest;
        _hintRequest = null;
        request?.Cancel();
        _hintButton.Content = "Hint";
        _hintPanel.IsVisible = false;
    }

    private async Task ToggleHintAsync()
    {
        if (_hintPanel.IsVisible) { HideHint(); return; }
        if (_busy || _record == null || _cts == null || _services.Assistant is not { } assistant) return;
        _hintButton.Content = "Hide";
        _hintPanel.IsVisible = true;
        if (_hint == null)
        {
            _hintEnglish.Text = "Finding a reply…";
            _hintVietnamese.Text = "";
            using var request = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
            _hintRequest = request;
            try
            {
                var hint = await assistant.SuggestReplyAsync(_record, request.Token);
                if (_hintRequest != request) return;
                _hint = hint;
            }
            catch (Exception)
            {
                if (_hintRequest != request) return;
                HideHint();
                SetStatus("Couldn't load a hint. Click Hint to retry.");
                return;
            }
            _hintRequest = null;
        }
        _hintEnglish.Text = _hint.English;
        _hintVietnamese.Text = _hint.Vietnamese;
    }

    // ---------- Chat ----------

    private Bubble AddTurn(ConversationTurn turn)
    {
        if (_record != null) _record = _record with { Turns = [.. _record.Turns, turn] };
        var bubble = AddBubble(turn);
        Dispatcher.UIThread.Post(_chatScroll.ScrollToEnd, DispatcherPriority.Background);
        return bubble;
    }

    private Bubble AddBubble(ConversationTurn turn)
    {
        var bubble = new Bubble(turn, b => { if (_speaking == b) StopSpeaking(); else _ = SpeakAsync(b); });
        bubble.ShowText(_showText.IsChecked == true);
        _chat.Children.Add(bubble);
        _empty.IsVisible = false;
        return bubble;
    }

    private void ClearChat()
    {
        _chat.Children.Clear();
        _empty.IsVisible = true;
    }

    private void SaveRecord()
    {
        if (_record is not { Turns.Count: > 0 }) return;
        try { _services.Conversations.Save(_record); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { SetStatus($"Could not save the conversation: {ex.Message}"); }
    }

    // ---------- Speaking ----------

    private void StopSpeaking()
    {
        var bubble = _speaking;
        var playback = _playback;
        _speaking = null;
        _playback = null;
        _localSpeech?.Cancel();
        _localSpeech = null;
        playback?.Dispose();
        bubble?.SetAudio("▶ Replay", "");
    }

    private async Task SpeakAsync(Bubble bubble)
    {
        if (_talking || string.IsNullOrWhiteSpace(bubble.Text)) return;
        StopSpeaking();
        _speaking = bubble;
        if (_services.NewPlayback is not { } create) { await SpeakLocallyAsync(bubble); return; }
        bubble.SetAudio("Cancel", "Preparing audio…", true);
        var playback = create();
        _playback = playback;
        playback.StateChanged += state => Dispatcher.UIThread.Post(() =>
        {
            // Runs after the player released its lock. Ignore states that were already replaced.
            if (_playback != playback || state != playback.State) return;
            if (state.Error != null) _ = SpeakLocallyAsync(bubble);
            else if (state.IsPlaying) bubble.SetAudio("■ Stop", "Playing");
            else if (!state.IsLoading) StopSpeaking();
        });
        try
        {
            var (voice, speed) = _services.Voice();
            await playback.ToggleAsync(bubble.Text, voice, speed);
        }
        catch (Exception)
        {
            if (_playback == playback) await SpeakLocallyAsync(bubble);
        }
    }

    private async Task SpeakLocallyAsync(Bubble bubble)
    {
        _playback?.Dispose();
        _playback = null;
        using var request = new CancellationTokenSource();
        _localSpeech = request;
        bubble.SetAudio("■ Stop", "Playing · macOS voice");
        try
        {
            await _services.LocalVoice(bubble.Text, request.Token);
            if (_localSpeech == request) StopSpeaking();
        }
        catch (Exception ex)
        {
            if (_localSpeech != request) return;
            StopSpeaking();
            bubble.SetAudio("▶ Retry", "Audio unavailable");
            SetStatus($"Could not play audio: {ex.Message}");
        }
    }

    // ---------- History ----------

    private void LoadHistory(Guid? select, bool view = true)
    {
        var records = _services.Conversations.List();
        var loading = _loading;
        _loading = !view;
        _history.ItemsSource = records;
        _history.SelectedItem = records.FirstOrDefault(r => r.Id == select);
        _loading = loading;
        UpdateHistoryButtons();
    }

    private void UpdateHistoryButtons()
    {
        _confirmed = false;
        _delete.Content = "Delete";
        Enable(_history.SelectedItem != null && _session == null && !_busy, _export, _delete);
    }

    private void ViewSelected()
    {
        UpdateHistoryButtons();
        if (_loading || _session != null || _busy || _history.SelectedItem is not ConversationRecord record) return;
        StopSpeaking();
        ClearChat();
        foreach (var turn in record.Turns) AddBubble(turn);
        _chatScroll.Offset = default;
        _layout.ShowWorkspace();
        SetStatus($"Viewing “{record.Name}” (read-only).");
    }

    private async Task ExportAsync()
    {
        if (_history.SelectedItem is ConversationRecord record && await MeetingUi.ExportAsync(this, record.Name, record.ToPlainText()) is { } message)
            SetStatus(message);
    }

    private void Delete()
    {
        if (_history.SelectedItem is not ConversationRecord record || _session != null) return;
        if (!_confirmed)
        {
            _confirmed = true;
            _delete.Content = "Confirm delete";
            SetStatus($"Click again to delete “{record.Name}” permanently.");
            return;
        }
        _services.Conversations.Delete(record.Id);
        StopSpeaking();
        ClearChat();
        LoadHistory(null);
        SetStatus("Deleted.");
    }

    // ---------- Session events (background threads) ----------

    private void OnLinesChanged(IReadOnlyList<TranscriptLine> lines) => Dispatcher.UIThread.Post(() =>
    {
        if (_talking) _live.Text = string.Join(' ', lines.Select(l => l.Text)).Trim();
    });

    private void OnStatusChanged(string status) => Dispatcher.UIThread.Post(() =>
    {
        // While starting, this shows the speech model download.
        if (_session != null && (_talking || _starting) && status != "Paused" && !status.StartsWith("Listening (", StringComparison.Ordinal))
            SetStatus(status);
    });

    /// <summary>One message. Coaching appears under the learner's own messages.</summary>
    private sealed class Bubble : StackPanel
    {
        private readonly bool _assistant;
        private readonly SelectableTextBlock _message;
        private readonly Button _replay;
        private readonly TextBlock _audio = Copy("", 12, Brush.Parse("#BAE6FD"));
        private readonly ProgressBar _progress = new() { IsIndeterminate = true, Height = 3, MinHeight = 3, IsVisible = false };
        private readonly TextBlock _better = Copy("", 13, Brush.Parse("#4ADE80")), _tip = Copy("", 13, Brush.Parse("#FBBF24"));

        public string Text { get; }

        public Bubble(ConversationTurn turn, Action<Bubble> replay)
        {
            Text = turn.Text;
            _assistant = turn.Role == ConversationRole.Assistant;
            _message = new SelectableTextBlock { Text = Text, FontSize = 15, Foreground = Primary, TextWrapping = TextWrapping.Wrap };
            _replay = Command("▶ Replay", () => replay(this));
            var body = new StackPanel { Spacing = 4, Children = { Copy(_assistant ? "AI partner" : "You", 11, Brush.Parse("#93C5FD"), true), _message } };
            if (_assistant)
            {
                body.Children.Add(Flow(_replay, _audio));
                body.Children.Add(_progress);
            }
            MaxWidth = 560;
            Spacing = 3;
            HorizontalAlignment = _assistant ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            Children.Add(new Border { Background = Brush.Parse(_assistant ? "#1E3A5F" : "#1E293B"), CornerRadius = new(10), Padding = new(10, 8), Child = body });
            Children.Add(_better);
            Children.Add(_tip);
            HideWhenEmpty(_better);
            HideWhenEmpty(_tip);
            ShowFeedback(turn);
        }

        public void ShowText(bool show) => _message.IsVisible = show || !_assistant;

        public void SetAudio(string action, string status, bool loading = false)
        {
            _replay.Content = action;
            _audio.Text = status;
            _progress.IsVisible = loading;
        }

        public void ShowFeedback(ConversationTurn turn)
        {
            _better.Text = string.IsNullOrWhiteSpace(turn.BetterWay) ? "" : $"Better: {turn.BetterWay.Trim()}";
            _tip.Text = string.IsNullOrWhiteSpace(turn.Note) ? "" : $"Tip: {turn.Note.Trim()}";
        }
    }
}
