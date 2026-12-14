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
/// listens while the Hold-to-talk button is held. Owner (SettingsWindow) must await <see cref="ShutdownAsync"/>.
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

    private bool _busy;       // guards Start / Send / End overlap
    private bool _talking;    // mic currently open (button held)
    private bool _shutdown;   // ShutdownAsync already ran

    public ConversationPage()
    {
        InitializeComponent();
        ShowAiTextCheck.IsChecked = !new TranscriptRecordingStore().LoadOptions().HideConversationText;
        BubbleList.ItemsSource = _bubbles;
        ConversationsList.ItemsSource = _conversations;
        LevelCombo.ItemsSource = ConversationRules.Levels;
        LevelCombo.SelectedItem = ConversationRules.NormalizeLevel("B2");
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

    /// <summary>True while a conversation session is running.</summary>
    public bool IsActive => _session is not null;

    // ---------- Start / End ----------

    private async void StartButton_Click(object sender, RoutedEventArgs e)
    {
        if (_session is not null || _busy)
        {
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
            var scenario = ScenarioBox.Text.Trim();
            var level = ConversationRules.NormalizeLevel(LevelCombo.SelectedItem as string);
            var now = DateTimeOffset.Now;

            StopSpeaking();
            _bubbles.Clear();
            ConversationsList.SelectedItem = null;
            _record = new ConversationRecord(Guid.NewGuid(), ConversationRules.DefaultName(scenario, now), scenario, level, now, []);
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
            await Task.Run(session.StartAsync).ConfigureAwait(true);
            session.SetPaused(true); // mic stays gated until the user holds to talk

            EndButton.IsEnabled = true;
            TalkButton.IsEnabled = true;
            TypeBox.IsEnabled = true;
            SendButton.IsEnabled = true;

            SetStatus("Opening the conversation…");
            var opening = await Assistant.OpenConversationAsync(scenario, level, _cts.Token).ConfigureAwait(true);
            var greeting = AddAssistantTurn(opening);
            Speak(greeting);
            SetStatus("Hold the button to talk, or type a message.");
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
        _talking = false;
        TalkButton.Content = "🎤 Hold to talk";
        LiveText.Visibility = Visibility.Collapsed;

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

    // ---------- Talk (hold to speak) ----------

    private void TalkButton_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e) => StartTalking();

    private void TalkButton_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e) => StopTalkingAndSend();

    private void TalkButton_MouseLeave(object sender, MouseEventArgs e)
    {
        if (_talking)
        {
            StopTalkingAndSend();
        }
    }

    private void StartTalking()
    {
        if (_session is null || _talking || _busy)
        {
            return;
        }
        _talking = true;
        StopSpeaking();          // stop AI audio so it is not heard as speech
        _session.TakeText();        // discard anything left from before
        _session.SetPaused(false);  // open the mic
        TalkButton.Content = "Release to send";
        LiveText.Text = string.Empty;
        LiveText.Visibility = Visibility.Visible;
        SetStatus("Listening… release to send.");
    }

    private async void StopTalkingAndSend()
    {
        var session = _session;
        if (session is null || !_talking)
        {
            return;
        }
        _talking = false;
        TalkButton.Content = "🎤 Hold to talk";

        // SetPaused gates only captured mic audio; FlushAudio pushes silence straight to the engine to
        // close the utterance. Pause first so no further mic audio is captured, then flush.
        session.SetPaused(true);
        session.FlushAudio(TimeSpan.FromSeconds(1));

        var token = _cts?.Token ?? CancellationToken.None;
        try
        {
            var start = DateTime.UtcNow;
            while (true)
            {
                await Task.Delay(150, token).ConfigureAwait(true);
                var elapsed = DateTime.UtcNow - start;
                if (elapsed >= TimeSpan.FromSeconds(6))
                {
                    break;
                }
                if (!session.HasPartialText && elapsed >= TimeSpan.FromSeconds(1.2))
                {
                    break;
                }
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }

        LiveText.Visibility = Visibility.Collapsed;
        if (!ReferenceEquals(_session, session))
        {
            return; // conversation ended while we were waiting for the last words
        }
        var raw = session.TakeText();
        LiveTranscriptSession.Log($"Conversation release: partial={session.HasPartialText} text=\"{raw}\"");
        var text = ConversationRules.CleanUtterance(raw);
        if (text is null)
        {
            SetStatus("Didn't catch that — try again.");
            return;
        }
        try
        {
            await SendAsync(text).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            SetStatus($"Could not send: {ex.Message}");
        }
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

    private async Task SendFromBoxAsync()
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
            var reply = await Assistant.ReplyAsync(_record.Scenario, _record.Level, history, text, _cts.Token).ConfigureAwait(true);

            // Attach feedback to the user's turn.
            var improvedUser = userTurn with { BetterWay = reply.BetterWay, Note = reply.Note };
            userBubble.ApplyFeedback(reply.BetterWay, reply.Note);
            ReplaceLastUserTurn(improvedUser);

            var answer = AddAssistantTurn(reply.Reply);
            SaveRecord();
            Speak(answer);
            SetStatus("Your turn — hold to talk or type.");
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

    private void SetTalkControlsEnabled(bool enabled)
    {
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
            var player = new SentenceAudioPlayback(new WpfAudioPlayer(), new EdgeNeuralTtsService(), new AudioCacheManager());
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
            if (_session is not null && _talking)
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
