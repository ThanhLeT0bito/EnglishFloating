using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;
using PteFloatingSentence.Windows.LiveTranscript;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MessageBox = System.Windows.MessageBox;
using UserControl = System.Windows.Controls.UserControl;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using MouseButtonEventArgs = System.Windows.Input.MouseButtonEventArgs;
using HorizontalAlignment = System.Windows.HorizontalAlignment;

namespace PteFloatingSentence.Windows;

/// <summary>
/// Voice English practice: talk (or type) to an AI conversation partner that answers aloud, gives a
/// "better way" to say your message and a tip, and saves every conversation. The mic is gated: it only
/// listens during a voice draft. Owner (SettingsWindow) must await <see cref="ShutdownAsync"/>.
/// </summary>
public partial class ConversationPage : UserControl
{
    private readonly ConversationStore _store = new();
    private readonly ObservableCollection<BubbleView> _bubbles = [];
    private readonly ObservableCollection<ConversationView> _conversations = [];

    private LiveTranscriptSession? _session;
    private SentenceAudioPlayback? _playback;
    private BubbleView? _speaking;
    private CancellationTokenSource? _localSpeech;
    private CancellationTokenSource? _cts;
    private ConversationRecord? _record;
    private CancellationTokenSource? _hintRequest;
    private ReplyHint? _hint;
    private string _hintNative = MeaningLanguages.Vietnamese; // language of _hint or of the request for it
    private Func<string>? _nativeLanguage;

    private bool _busy;       // guards Start / Send / End overlap
    private bool _talking;
    private int? _pressStarted;
    private bool _finishing;
    private bool _discard;
    private const int HoldMilliseconds = 350;
    private bool _shutdown;   // ShutdownAsync already ran

    public ConversationPage()
    {
        InitializeComponent();
        IsVisibleChanged += async (_, _) =>
        {
            if (!IsVisible) HideHint();
            if (!IsVisible && _talking) await FinishVoiceAsync(false);
        };
        ShowAiTextCheck.IsChecked = !new TranscriptRecordingStore().LoadOptions().HideConversationText;
        BubbleList.ItemsSource = _bubbles;
        ConversationsList.ItemsSource = _conversations;
        TopicCombo.ItemsSource = ConversationTopic.All;
        TopicCombo.SelectedItem = ConversationTopic.All.First(topic => !topic.IsCustom);
        LevelCombo.ItemsSource = ConversationRules.Levels;
        LevelCombo.SelectedItem = "A1";
        LoadMicrophones();
        ReloadConversations();
    }

    private bool _loadingMics;

    private void ShowAiText_Click(object sender, RoutedEventArgs e)
    {
        if (ChatScroll.ScrollableHeight - ChatScroll.VerticalOffset < 2)
            Dispatcher.InvokeAsync(ScrollChatToEnd, System.Windows.Threading.DispatcherPriority.Loaded);
        try
        {
            var store = new TranscriptRecordingStore();
            store.SaveOptions(store.LoadOptions() with { HideConversationText = ShowAiTextCheck.IsChecked != true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetStatus("Text visibility changed for this session, but the preference could not be saved.");
        }
    }

    /// <summary>Fills the mic list; the choice is shared with the Live Transcript page (same options file).</summary>
    private void LoadMicrophones()
    {
        _loadingMics = true;
        try
        {
            var defaultItem = new AudioDeviceInfo(string.Empty, "Windows default");
            IReadOnlyList<AudioDeviceInfo> inputs;
            try
            {
                inputs = AudioCaptureService.ListInputDevices();
            }
            catch (Exception)
            {
                inputs = [];
            }
            var items = new[] { defaultItem }.Concat(inputs).ToList();
            var saved = new TranscriptRecordingStore().LoadOptions().MicrophoneDeviceId ?? string.Empty;
            MicCombo.ItemsSource = items;
            MicCombo.SelectedItem = items.FirstOrDefault(d => d.Id == saved) ?? defaultItem;
        }
        finally
        {
            _loadingMics = false;
        }
    }

    private void MicCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingMics || MicCombo.SelectedItem is not AudioDeviceInfo mic)
        {
            return;
        }
        var store = new TranscriptRecordingStore();
        var id = mic.Id.Length == 0 ? null : mic.Id;
        store.SaveOptions(store.LoadOptions() with { MicrophoneDeviceId = id });
        if (_session is not null)
        {
            SetStatus("Mic changed — it is used from the next Start conversation.");
        }
    }

    /// <summary>The app's selected AI provider. Set by the owner before use.</summary>
    public AiTranscriptAssistant? Assistant { get; set; }

    /// <summary>Supplies the spoken voice and speed; falls back to Jenny at normal speed.</summary>
    public Func<(string Voice, double Speed)>? TtsPreferences { get; set; }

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

    /// <summary>Called by the owner when the learner's language may have changed. The conversation stays as it is.</summary>
    public void RefreshNativeLanguage()
    {
        // Topic translations exist in Vietnamese only.
        var vietnamese = Native == MeaningLanguages.Vietnamese;
        TopicCombo.Tag = vietnamese;
        ToolTipService.SetIsEnabled(TopicCombo, vietnamese);
        DropStaleHint();
    }

    /// <summary>True while a conversation session is running.</summary>
    public bool IsActive => _session is not null;

    // ---------- Start / End ----------

    private async void StartButton_Click(object sender, RoutedEventArgs e)
    {
        if (_session is not null || _busy)
        {
            return;
        }
        if (TopicCombo.SelectedItem is not ConversationTopic topic) return;
        var scenario = topic.Resolve(ScenarioBox.Text);
        if (scenario.Length == 0)
        {
            SetStatus("Enter a custom topic or choose one from the list.");
            ScenarioBox.Focus();
            return;
        }
        if (Assistant is not { HasKey: true })
        {
            SetStatus("Set up an AI key on the AI page first.");
            return;
        }

        _busy = true;
        StartButton.IsEnabled = false;
        try
        {
            var level = ConversationRules.NormalizeLevel(LevelCombo.SelectedItem as string);
            var now = DateTimeOffset.Now;

            StopSpeaking();
            _bubbles.Clear();
            ConversationsList.SelectedItem = null;
            var title = ConversationRules.DefaultName(topic.IsCustom ? scenario : topic.Title, now);
            _record = new ConversationRecord(Guid.NewGuid(), title, scenario, level, now, []);
            _cts = new CancellationTokenSource();

            var options = new LiveTranscriptOptions(
                IncludeMicrophone: true,
                IncludeSystemAudio: false,
                MicrophoneDeviceId: new TranscriptRecordingStore().LoadOptions().MicrophoneDeviceId);
            var deepgramKey = new ProtectedApiKeyStore(fileName: "deepgram.dpapi").Load();
            var session = new LiveTranscriptSession(options, deepgramKey, store: null);
            session.LinesChanged += OnSessionLinesChanged;
            session.StatusChanged += OnSessionStatusChanged;
            _session = session;

            SetStatus("Starting…");
            session.SetPaused(true);
            await Task.Run(session.StartAsync).ConfigureAwait(true);

            EndButton.IsEnabled = true;

            SetStatus("Opening the conversation…");
            var opening = await Assistant.OpenConversationAsync(scenario, level, _cts.Token, Native).ConfigureAwait(true);
            var greeting = AddAssistantTurn(opening);
            SetTalkControlsEnabled(true);
            Speak(greeting);
            SetStatus("Click Talk or type, then press Send.");
        }
        catch (OperationCanceledException)
        {
            SetStatus("Conversation cancelled.");
        }
        catch (Exception ex)
        {
            SetStatus($"Could not start: {ex.Message}");
            await StopSessionAsync().ConfigureAwait(true);
        }
        finally
        {
            _busy = false;
            StartButton.IsEnabled = _session is null;
        }
    }

    private async void EndButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy)
        {
            return;
        }
        _busy = true;
        try
        {
            await StopSessionAsync().ConfigureAwait(true);
            SetStatus("Conversation ended. Start another when you are ready.");
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>Stops talking/listening, cancels the AI call, stops audio, saves, and resets for a new Start. Idempotent.</summary>
    private async Task StopSessionAsync()
    {
        ResetHint();
        _talking = _finishing = false;
        _session?.SetPaused(true);
        _pressStarted = null;
        TalkButton.ReleaseMouseCapture();
        TypeBox.Clear();
        ResetVoiceControls();

        _cts?.Cancel();

        StopSpeaking();

        var session = _session;
        _session = null;
        if (session is not null)
        {
            session.LinesChanged -= OnSessionLinesChanged;
            session.StatusChanged -= OnSessionStatusChanged;
            try
            {
                await session.StopAsync().ConfigureAwait(true);
            }
            catch (Exception)
            {
                // Teardown errors must not block ending the conversation.
            }
        }

        SaveRecord();

        _cts?.Dispose();
        _cts = null;

        EndButton.IsEnabled = false;
        TalkButton.IsEnabled = false;
        TypeBox.IsEnabled = false;
        SendButton.IsEnabled = false;
        StartButton.IsEnabled = true;

        ReloadConversations(_record?.Id);
    }

    /// <summary>Full teardown for the owner window closing. Also disposes the playback. Idempotent.</summary>
    public async Task ShutdownAsync()
    {
        if (_shutdown)
        {
            return;
        }
        _shutdown = true;
        await StopSessionAsync().ConfigureAwait(true);
        StopSpeaking();
    }

    // A tap latches the mic. A longer press ends dictation on release, never submits.
    private async void TalkButton_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (_talking)
        {
            await FinishVoiceAsync(false);
            return;
        }
        if (!TalkButton.CaptureMouse()) return;
        _pressStarted = e.Timestamp;
        StartTalking();
    }

    private async void TalkButton_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        var started = _pressStarted;
        _pressStarted = null;
        TalkButton.ReleaseMouseCapture();
        if (started.HasValue && unchecked(e.Timestamp - started.Value) >= HoldMilliseconds)
            await FinishVoiceAsync(false);
    }

    private async void TalkButton_LostMouseCapture(object sender, MouseEventArgs e)
    {
        if (_pressStarted.HasValue) await FinishVoiceAsync(false);
    }

    private async void TalkButton_Click(object sender, RoutedEventArgs e)
    {
        // Keyboard / accessibility activation.
        if (_talking) await FinishVoiceAsync(false);
        else StartTalking();
    }

    private void StartTalking()
    {
        if (_session is null || _talking || _busy || _finishing || _shutdown) return;
        _talking = true;
        _discard = false;
        StopSpeaking();
        _session.TakeText();
        _session.SetPaused(false);
        TalkButton.Content = "■ Stop";
        LiveText.Text = string.Empty;
        LiveText.Visibility = Visibility.Visible;
        UpdateDiscardButton();
        SetStatus("Listening… Stop to edit, × to discard, or Send.");
    }

    private void TypeBox_TextChanged(object sender, TextChangedEventArgs e) => UpdateDiscardButton();

    private void UpdateDiscardButton()
    {
        DiscardButton.Visibility = _talking || (_finishing && !_discard) || TypeBox.Text.Length > 0
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ResetVoiceControls()
    {
        TalkButton.Content = "🎤 Talk";
        TypeBox.IsReadOnly = false;
        LiveText.Text = string.Empty;
        LiveText.Visibility = Visibility.Collapsed;
        UpdateDiscardButton();
    }

    private async void DiscardButton_Click(object sender, RoutedEventArgs e)
    {
        _discard = true;
        TypeBox.Clear();
        LiveText.Text = string.Empty;
        if (_talking) await FinishVoiceAsync(false);
        else UpdateDiscardButton();
        if (!_shutdown && _session is not null && !_talking) SetStatus("Draft discarded.");
    }

    private async Task FinishVoiceAsync(bool send)
    {
        var session = _session;
        if (!_talking || session is null) return;
        _pressStarted = null;
        _talking = false;
        _finishing = true;
        TalkButton.ReleaseMouseCapture();
        TalkButton.IsEnabled = SendButton.IsEnabled = false;
        TypeBox.IsReadOnly = true;
        TalkButton.Content = "Finishing…";
        SetStatus(_discard ? "Draft discarded." : "Finishing speech recognition…");
        var token = _cts?.Token ?? CancellationToken.None;
        try
        {
            session.SetPaused(true);
            // Drain even discarded utterances so their last words don't enter the next draft.
            session.FlushAudio(TimeSpan.FromSeconds(1));
            for (int i = 1; i <= 40; i++)
            {
                await Task.Delay(150, token);
                if (i >= 8 && !session.HasPartialText) break;
            }
            if (_session != session || token.IsCancellationRequested) return;
            var text = ConversationRules.CleanUtterance(session.TakeText());
            if (_discard) return;
            if (text == null)
            {
                SetStatus("Didn't catch that — try again or send your typed draft.");
                return;
            }
            TypeBox.Text = (TypeBox.Text.TrimEnd() + " " + text).TrimStart();
            TypeBox.CaretIndex = TypeBox.Text.Length;
            SetStatus("Review your message, then press Send.");
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
        catch (Exception ex)
        {
            SetStatus($"Could not finish dictation: {ex.Message}");
            return;
        }
        finally
        {
            if (_session == session)
            {
                _finishing = false;
                ResetVoiceControls();
                SetTalkControlsEnabled(true);
            }
        }
        if (send) await SubmitDraftAsync();
        else if (IsVisible) TypeBox.Focus();
    }

    // ---------- Send (type) ----------

    private async void SendButton_Click(object sender, RoutedEventArgs e) => await SendFromBoxAsync().ConfigureAwait(true);

    private async void TypeBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await SendFromBoxAsync().ConfigureAwait(true);
        }
    }

    private Task SendFromBoxAsync()
    {
        if (_busy || _finishing || _shutdown) return Task.CompletedTask;
        return _talking ? FinishVoiceAsync(true) : SubmitDraftAsync();
    }

    private async Task SubmitDraftAsync()
    {
        var text = ConversationRules.CleanUtterance(TypeBox.Text);
        if (text is null || _session is null)
        {
            return;
        }
        TypeBox.Text = string.Empty;
        try
        {
            await SendAsync(text).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            SetStatus($"Could not send: {ex.Message}");
        }
    }

    /// <summary>Adds the user's turn, asks the AI, records feedback + reply, saves after each turn, and speaks the reply.</summary>
    private async Task SendAsync(string text)
    {
        if (_busy || _session is null || _record is null || Assistant is null || _cts is null)
        {
            return;
        }
        _busy = true;
        SetTalkControlsEnabled(false);
        SetStatus("Thinking…");

        var history = _record.Turns; // turns before this one
        var userTurn = new ConversationTurn(ConversationRole.User, text);
        var userBubble = AddUserTurn(userTurn);

        try
        {
            var native = Native;
            var reply = await Assistant.ReplyAsync(_record.Scenario, _record.Level, history, text, _cts.Token, native).ConfigureAwait(true);
            if (native != Native) reply = reply with { Note = "" }; // the tip is in the previous language

            // Attach feedback to the user's turn.
            var improvedUser = userTurn with { BetterWay = reply.BetterWay, Note = reply.Note };
            userBubble.ApplyFeedback(reply.BetterWay, reply.Note);
            ReplaceLastUserTurn(improvedUser);

            var answer = AddAssistantTurn(reply.Reply);
            SaveRecord();
            Speak(answer);
            SetStatus("Your turn — click Talk or type.");
        }
        catch (OperationCanceledException)
        {
            SetStatus("Cancelled.");
        }
        catch (Exception ex)
        {
            SetStatus($"The AI could not reply: {ex.Message}");
        }
        finally
        {
            _busy = false;
            if (_session is not null)
            {
                SetTalkControlsEnabled(true);
            }
        }
    }

    private void HideHint()
    {
        var request = _hintRequest;
        _hintRequest = null;
        request?.Cancel();
        HintButton.Content = "Hint";
        HintPanel.Visibility = Visibility.Collapsed;
    }

    private void ResetHint()
    {
        HideHint();
        _hint = null;
        HintEnglish.Text = HintVietnamese.Text = string.Empty;
        HintButton.IsEnabled = false;
    }

    /// <summary>Forgets a hint written, or being written, in another language.</summary>
    private void DropStaleHint()
    {
        if ((_hint is null && _hintRequest is null) || _hintNative == Native) return;
        var enabled = HintButton.IsEnabled;
        ResetHint();
        HintButton.IsEnabled = enabled;
    }

    private async void HintButton_Click(object sender, RoutedEventArgs e)
    {
        DropStaleHint();
        if (HintPanel.Visibility == Visibility.Visible)
        {
            HideHint();
            return;
        }
        if (_shutdown || _busy || _session is null || _record is null || _cts is null || Assistant is null)
            return;

        HintButton.Content = "Hide";
        HintPanel.Visibility = Visibility.Visible;
        if (_hint is null)
        {
            HintEnglish.Text = "Finding a reply…";
            HintVietnamese.Text = string.Empty;
            using var request = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
            _hintRequest = request;
            _hintNative = Native;
            try
            {
                var hint = await Assistant.SuggestReplyAsync(_record, request.Token, _hintNative);
                if (_hintRequest != request) return;
                if (_hintNative != Native)
                {
                    DropStaleHint();
                    return;
                }
                _hint = hint;
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested) { return; }
            catch (Exception)
            {
                if (_hintRequest == request)
                {
                    HideHint();
                    SetStatus("Couldn't load a hint. Click Hint to retry.");
                }
                return;
            }
            finally
            {
                if (_hintRequest == request) _hintRequest = null;
            }
        }
        HintEnglish.Text = _hint.English;
        HintVietnamese.Text = _hint.Vietnamese;
    }

    private void SetTalkControlsEnabled(bool enabled)
    {
        if (!enabled) ResetHint();
        else HintButton.IsEnabled = _record?.Turns.LastOrDefault()?.Role == ConversationRole.Assistant;
        TalkButton.IsEnabled = enabled;
        TypeBox.IsEnabled = enabled;
        SendButton.IsEnabled = enabled;
    }

    // ---------- Record / bubbles ----------

    private BubbleView AddAssistantTurn(string text)
    {
        AppendTurn(new ConversationTurn(ConversationRole.Assistant, text));
        var bubble = BubbleView.Assistant(text);
        _bubbles.Add(bubble);
        ScrollChatToEnd();
        return bubble;
    }

    private BubbleView AddUserTurn(ConversationTurn turn)
    {
        AppendTurn(turn);
        var bubble = BubbleView.User(turn.Text);
        _bubbles.Add(bubble);
        ScrollChatToEnd();
        return bubble;
    }

    private void AppendTurn(ConversationTurn turn)
    {
        if (_record is null)
        {
            return;
        }
        _record = _record with { Turns = [.. _record.Turns, turn] };
    }

    private void ReplaceLastUserTurn(ConversationTurn improved)
    {
        if (_record is null || _record.Turns.Count == 0)
        {
            return;
        }
        var turns = _record.Turns.ToList();
        for (var i = turns.Count - 1; i >= 0; i--)
        {
            if (turns[i].Role == ConversationRole.User)
            {
                turns[i] = improved;
                break;
            }
        }
        _record = _record with { Turns = turns };
    }

    private void SaveRecord()
    {
        if (_record is null || _record.Turns.Count == 0)
        {
            return;
        }
        try
        {
            _store.Save(_record);
        }
        catch (Exception ex)
        {
            SetStatus($"Could not save the conversation: {ex.Message}");
        }
    }

    private void ScrollChatToEnd() => ChatScroll.ScrollToEnd();

    // ---------- Speaking ----------

    private void StopSpeaking()
    {
        var bubble = _speaking;
        _speaking = null;
        _localSpeech?.Cancel();
        _localSpeech = null;
        _playback?.Dispose();
        _playback = null;
        bubble?.SetAudio("▶ Replay", "");
    }

    private async void Speak(BubbleView bubble)
    {
        if (_shutdown || _talking || string.IsNullOrWhiteSpace(bubble.Text)) return;
        StopSpeaking();
        _speaking = bubble;
        bubble.SetAudio("Cancel", "Preparing audio…", true);
        try
        {
            var player = new SentenceAudioPlayback(new NAudioPlayer(), new EdgeNeuralTtsService(), new AudioCacheManager());
            _playback = player;
            player.StateChanged += state =>
            {
                // StateChanged runs under the player's lock. Dispose or switch voices after it returns.
                _ = Dispatcher.InvokeAsync(() =>
                {
                    if (!ReferenceEquals(player, _playback) || state != player.State) return;
                    if (state.Error != null)
                        SpeakLocally(bubble);
                    else if (state.IsPlaying)
                        bubble.SetAudio("■ Stop", "Playing");
                    else if (!state.IsLoading)
                        StopSpeaking();
                });
            };
            var (voice, speed) = TtsPreferences?.Invoke() ?? (EdgeNeuralTtsService.DefaultVoice, 1.0);
            await player.ToggleAsync(bubble.Text, voice, speed);
        }
        catch (Exception)
        {
            if (ReferenceEquals(_speaking, bubble)) SpeakLocally(bubble);
        }
    }

    private async void SpeakLocally(BubbleView bubble)
    {
        _playback?.Dispose();
        _playback = null;
        using var request = new CancellationTokenSource();
        _localSpeech = request;
        try
        {
            bubble.SetAudio("■ Stop", "Playing · Windows voice");
            await WindowsConversationVoice.ReadAsync(bubble.Text, request.Token);
            if (ReferenceEquals(_localSpeech, request)) StopSpeaking();
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (!ReferenceEquals(_localSpeech, request)) return;
            StopSpeaking();
            bubble.SetAudio("▶ Retry", "Audio unavailable");
            SetStatus($"Could not play audio: {ex.Message}");
        }
    }

    private void ReplayButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: BubbleView bubble }) return;
        if (ReferenceEquals(_speaking, bubble)) StopSpeaking();
        else Speak(bubble);
    }
    // ---------- Conversations list ----------

    private void ReloadConversations(Guid? select = null)
    {
        _conversations.Clear();
        foreach (var record in _store.List())
        {
            _conversations.Add(new ConversationView(record));
        }
        if (select is Guid id)
        {
            ConversationsList.SelectedItem = _conversations.FirstOrDefault(c => c.Record.Id == id);
        }
    }

    private ConversationView? SelectedConversation => ConversationsList.SelectedItem as ConversationView;

    private void ShowHistory_Click(object sender, RoutedEventArgs e) => HistoryPanel.BringIntoView();

    private void ConversationsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SelectedConversation is not { } selected || _session is not null)
        {
            return; // never replace a live conversation
        }
        StopSpeaking();
        _bubbles.Clear();
        foreach (var turn in selected.Record.Turns)
        {
            if (turn.Role == ConversationRole.Assistant)
            {
                _bubbles.Add(BubbleView.Assistant(turn.Text));
            }
            else
            {
                var bubble = BubbleView.User(turn.Text);
                bubble.ApplyFeedback(turn.BetterWay, turn.Note);
                _bubbles.Add(bubble);
            }
        }
        ChatScroll.ScrollToTop();
        Workspace.BringIntoView();
        SetStatus($"Viewing “{selected.Record.Name}” (read-only).");
    }

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedConversation is not { } selected)
        {
            return;
        }
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            FileName = TranscriptRecordingRules.ToFileName(selected.Record.Name),
            Filter = "Text file (*.txt)|*.txt",
        };
        if (dialog.ShowDialog() == true)
        {
            File.WriteAllText(dialog.FileName, selected.Record.ToPlainText());
            SetStatus($"Exported to {dialog.FileName}");
        }
    }

    private void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedConversation is not { } selected || (_session is not null && _record?.Id == selected.Record.Id))
        {
            return;
        }
        if (MessageBox.Show($"Delete “{selected.Record.Name}”? This cannot be undone.", "Delete conversation",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
        {
            _store.Delete(selected.Record.Id);
            StopSpeaking();
            _bubbles.Clear();
            ReloadConversations();
            SetStatus("Deleted.");
        }
    }

    // ---------- Session events (background threads → UI) ----------

    private void OnSessionLinesChanged(IReadOnlyList<TranscriptLine> lines) =>
        Dispatcher.BeginInvoke(() =>
        {
            if (_session is null || !_talking)
            {
                return;
            }
            LiveText.Text = string.Join(' ', lines.Select(l => l.Text)).Trim();
        });

    private void OnSessionStatusChanged(string status) =>
        Dispatcher.BeginInvoke(() =>
        {
            if (_session is not null && _talking && status != "Paused" && !status.StartsWith("Listening (", StringComparison.Ordinal))
            {
                SetStatus(status);
            }
        });

    private void SetStatus(string text) => StatusText.Text = text;

    // ---------- View models ----------

    /// <summary>One chat bubble. Alignment/colours depend on the role; feedback shows under a user bubble.</summary>
    private sealed class BubbleView : System.ComponentModel.INotifyPropertyChanged
    {
        private string _better = string.Empty;
        private string _tip = string.Empty;

        private BubbleView(HorizontalAlignment alignment, string bubbleBrush, string text, bool isAssistant)
        {
            Alignment = alignment;
            BubbleBrush = bubbleBrush;
            Text = text;
            IsAssistant = isAssistant;
        }

        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

        public HorizontalAlignment Alignment { get; }
        public string BubbleBrush { get; }
        public string Text { get; }
        public bool IsAssistant { get; }
        public string Speaker => IsAssistant ? "AI partner" : "You";

        public string AudioAction { get; private set; } = "▶ Replay";
        public string AudioStatus { get; private set; } = "";
        public Visibility LoadingVisibility { get; private set; } = Visibility.Collapsed;

        public void SetAudio(string action, string status, bool loading = false)
        {
            AudioAction = action;
            AudioStatus = status;
            LoadingVisibility = loading ? Visibility.Visible : Visibility.Collapsed;
            Raise(nameof(AudioAction));
            Raise(nameof(AudioStatus));
            Raise(nameof(LoadingVisibility));
        }
        public Visibility ReplayVisibility => IsAssistant ? Visibility.Visible : Visibility.Collapsed;

        public string Better => _better;
        public string Tip => _tip;
        public Visibility BetterVisibility => string.IsNullOrWhiteSpace(_better) ? Visibility.Collapsed : Visibility.Visible;
        public Visibility TipVisibility => string.IsNullOrWhiteSpace(_tip) ? Visibility.Collapsed : Visibility.Visible;

        public static BubbleView Assistant(string text) =>
            new(HorizontalAlignment.Left, "#FF1E3A5F", text, isAssistant: true);

        public static BubbleView User(string text) =>
            new(HorizontalAlignment.Right, "#FF1E293B", text, isAssistant: false);

        public void ApplyFeedback(string? betterWay, string? note)
        {
            _better = string.IsNullOrWhiteSpace(betterWay) ? string.Empty : $"Better: {betterWay.Trim()}";
            _tip = string.IsNullOrWhiteSpace(note) ? string.Empty : $"Tip: {note.Trim()}";
            Raise(nameof(Better));
            Raise(nameof(Tip));
            Raise(nameof(BetterVisibility));
            Raise(nameof(TipVisibility));
        }

        private void Raise(string name) =>
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(name));
    }

    private sealed class ConversationView(ConversationRecord record)
    {
        public ConversationRecord Record { get; } = record;

        public string Title => Record.Name;
        public string Detail =>
            $"{Record.CreatedAt.LocalDateTime:dd/MM HH:mm} · {Record.Turns.Count} turns";
    }
}
