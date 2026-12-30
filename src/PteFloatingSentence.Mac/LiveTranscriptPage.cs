using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PteFloatingSentence.Core;
using PteFloatingSentence.Mac.Infrastructure;
using PteFloatingSentence.Windows.LiveTranscript;
using static PteFloatingSentence.Mac.MeetingUi;
using static PteFloatingSentence.Mac.SettingsUi;

namespace PteFloatingSentence.Mac;

/// <summary>
/// Live meeting captions: Record → words appear → Stop saves to the recordings list (rename / export / delete).
/// The owner calls <see cref="StopAsync"/> when Settings hides and <see cref="StopForExit"/> on quit.
/// </summary>
public sealed partial class LiveTranscriptPage : UserControl
{
    internal const string NoSound = "No sound from other apps yet. Play something, or allow EnglishFloating in System Settings → Privacy & Security → Screen & System Audio Recording, then record again.";

    private readonly MacAppController _controller;
    private readonly MeetingServices _services;
    private readonly Button _record, _pause, _mic, _stop, _summarise, _jump, _rename, _export, _delete;
    private readonly CheckBox _vietnamese = new() { Content = "Vietnamese subtitles" };
    private readonly TextBlock _status = Copy("Record captures the sound of other apps on this Mac. The microphone starts muted.", 13, Brush.Parse("#B3C4DB"));
    private readonly StackPanel _lines = new() { Spacing = 8, Margin = new(12) };
    private readonly ScrollViewer _scroll;
    private readonly StackPanel _empty;
    private readonly ListBox _recordings;
    private readonly TextBox _name = Named(new TextBox { Name = "RecordingName" }, "Recording name");
    private readonly TextBox _key = Named(new TextBox { Name = "DeepgramKey", PasswordChar = '•' }, "Deepgram API key");
    private readonly TextBlock _keyStatus = Muted("");
    private readonly CheckBox _useMicrophone = new() { Content = "Also capture microphone" };
    private readonly ComboBox _microphone = Named(new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch }, "Microphone");
    private readonly TextBlock _micWarning = Copy("Use headphones when the microphone is on — with speakers the mic hears the meeting and text is duplicated.", 12, Warning);
    private readonly MeetingLayout _layout;

    private LiveTranscriptOptions _options = LiveTranscriptOptions.Default;
    private LiveTranscriptSession? _session;
    private IReadOnlyList<TranscriptLine>? _pendingLines;
    private readonly object _pendingGate = new();
    private bool _busy, _loading, _confirmed;
    private bool _autoScroll = true;
    private int _attempt;

    public LiveTranscriptPage(MacAppController controller, MeetingServices services)
    {
        _controller = controller;
        _services = services;
        _record = Command("● Record", () => _ = RecordAsync(), "");
        _pause = Command("Pause", TogglePause);
        _mic = Tip(Command("🎤 Mic off", ToggleMic), "Mic is muted until you turn it on — click to talk, click again to mute");
        _stop = Command("■ Stop & save", () => _ = StopSessionAsync(), "danger");
        _summarise = Tip(Command("Summarise", () => _ = SummariseAsync()), "AI summary, action items and decisions of the selected recording");
        _jump = Command("↓ Jump to latest", JumpToLatest, "");
        _rename = Command("Rename", Rename);
        _export = Command("Export .txt", () => _ = ExportAsync());
        _delete = Command("Delete", Delete, "danger");
        _recordings = History<TranscriptRecording>("Recordings", r => (r.Name,
            $"{r.CreatedAt.LocalDateTime:dd/MM HH:mm} · {TimeSpan.FromSeconds(r.DurationSeconds):hh\\:mm\\:ss} · {r.Lines.Count} lines"));

        var jump = Command("Library ↓", () => _layout!.ShowHistory());
        var top = PanelCard(Column(
            Flow(_record, _pause, _mic, _stop, Command("Copy", () => _ = CopyAsync()),
                Tip(Command("A−", () => ChangeFont(-2)), "Smaller transcript text"), Tip(Command("A+", () => ChangeFont(2)), "Larger transcript text")),
            Pair(Flow(Tip(Command("Explain selection", ExplainSelection), "Select words in the transcript (or double-click one word) to explain them"),
                _vietnamese, _summarise), jump), _status));

        _scroll = new ScrollViewer { Content = _lines };
        _scroll.ScrollChanged += (_, e) =>
        {
            if (e.ExtentDelta.Y != 0) return; // the content grew; keep the current mode
            _autoScroll = _scroll.Offset.Y >= _scroll.Extent.Height - _scroll.Viewport.Height - 4;
            _jump.IsVisible = !_autoScroll;
        };
        _jump.IsVisible = false;
        _jump.HorizontalAlignment = HorizontalAlignment.Right;
        _jump.VerticalAlignment = VerticalAlignment.Bottom;
        _jump.Margin = new(0, 0, 16, 12);
        _empty = new StackPanel
        {
            IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(14, 0), Spacing = 6,
            Children = { Copy("Live captions", 17, Primary, true), Copy("Double-click a word for its meaning or select a phrase to explain it.", 13, Subtle) }
        };
        _empty.Children[0].HorizontalAlignment = HorizontalAlignment.Center;
        var captions = new Border
        {
            Background = Brush.Parse("#111827"), BorderBrush = Brush.Parse("#334155"), BorderThickness = new(1), CornerRadius = new(8),
            Child = new Panel { Children = { _scroll, _empty, _jump } }
        };
        BuildAssist();
        var workspace = new Grid { RowDefinitions = new("Auto,*,Auto"), RowSpacing = 10, Children = { top, captions, _assist } };
        Grid.SetRow(captions, 1);
        Grid.SetRow(_assist, 2);

        _name.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Rename(); } };
        _recordings.SelectionChanged += (_, _) => ViewSelected();
        _useMicrophone.IsCheckedChanged += (_, _) => OptionsChanged();
        _microphone.SelectionChanged += (_, _) => OptionsChanged();
        _vietnamese.IsCheckedChanged += (_, _) => { ShowTranslations(); _ = TranslateAsync(); };
        var side = Column(Heading("Recordings"), _recordings, Muted("Recording name"), _name, Flow(_rename, _export, _delete),
            new Separator { Background = Brush.Parse("#334155") }, Heading("Audio settings"),
            Muted("Deepgram API key"), _key, Flow(Command("Save key", () => ChangeKey(_key.Text), ""), Command("Clear", () => ChangeKey(null))), _keyStatus,
            Muted("Meeting audio is the sound of all apps on this Mac, on any output device."),
            _useMicrophone, _microphone, _micWarning, Muted("Device changes apply on the next Record."));
        side.Margin = new(0, 0, 14, 0); // room for the scroll bar
        _layout = new MeetingLayout(workspace, PanelCard(new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = side }), jump, _recordings, 560);
        Content = _layout;
        ShowControls();
        AttachedToVisualTree += (_, _) => Load();
    }

    public bool IsRecording => _session != null;

    private void SetStatus(string text) => _status.Text = text;

    private void Load()
    {
        _loading = true;
        try
        {
            _options = _services.Recordings.LoadOptions();
            LoadMicrophones(_microphone, _services.Microphones(), _options.MicrophoneDeviceId);
            _useMicrophone.IsChecked = _options.IncludeMicrophone;
        }
        finally { _loading = false; }
        ShowMicrophone();
        ShowKeyStatus();
        if (_session == null) LoadRecordings((_recordings.SelectedItem as TranscriptRecording)?.Id);
    }

    // ---------- Record / Pause / Stop ----------

    private async Task RecordAsync()
    {
        if (_session != null || _busy) return;
        _busy = true;
        var attempt = ++_attempt;
        ShowControls();
        SetStatus("Starting…");
        LiveTranscriptSession? session = null;
        string? error = null;
        try
        {
            if (_options.IncludeMicrophone)
            {
                error = await _services.MicrophoneProblemAsync();
                if (error != null || attempt != _attempt) return;
            }
            _recordings.SelectedItem = null;
            ClearLines();
            JumpToLatest();
            var capture = _services.NewCapture();
            if (capture is MacAudioCapture mac)
                mac.NoSystemSound += () => Dispatcher.UIThread.Post(() => { if (session != null && _session == session && !session.IsPaused) SetStatus(NoSound); });
            session = _services.NewSession(capture, _options, _services.Recordings);
            session.IsMicMuted = true; // the Mic button turns it on while recording
            session.LinesChanged += OnLinesChanged;
            session.StatusChanged += OnStatusChanged;
            _session = session;
            _name.Text = session.Recording.Name;
            ShowControls();
            await Task.Run(session.StartAsync);
        }
        catch (Exception ex)
        {
            // Stop and a hidden window have already cleaned up and shown their own message.
            if (session != null && _session != session) return;
            LiveTranscriptSession.Log("Start failed: " + ex);
            await StopSessionAsync();
            SetStatus($"Could not start: {ex.Message}");
        }
        finally
        {
            if (attempt == _attempt)
            {
                _busy = false;
                ShowControls();
                if (error != null) SetStatus(error);
            }
        }
    }

    private void TogglePause()
    {
        if (_session == null) return;
        _session.SetPaused(!_session.IsPaused);
        ShowControls();
    }

    private void ToggleMic()
    {
        if (_session == null) return;
        if (!_session.CapturesMicrophone)
        {
            SetStatus("The mic was not on when this recording started — press Stop & save, then Record again to use it.");
            return;
        }
        _session.IsMicMuted = !_session.IsMicMuted;
        ShowControls();
    }

    private void ShowControls()
    {
        var recording = _session != null;
        Enable(!recording && !_busy, _record, _recordings);
        Enable(recording && !_busy, _pause);
        _stop.IsEnabled = recording;
        _pause.Content = _session?.IsPaused == true ? "Resume" : "Pause";
        _mic.IsVisible = recording && (_options.IncludeMicrophone || _session!.CapturesMicrophone);
        var live = _mic.IsVisible && !_session!.IsMicMuted;
        _mic.Content = live ? "🎤 Mic ON" : "🎤 Mic off";
        _mic.Foreground = live ? Brushes.LimeGreen : Primary;
        ShowRecordingButtons();
    }

    private async Task StopSessionAsync()
    {
        if (DetachSession() is not { } session) return;
        SetStatus("Saving…");
        TranscriptRecording recording;
        try { recording = await Task.Run(session.StopAsync); }
        catch (Exception ex)
        {
            SetStatus($"Could not save the transcript: {ex.Message}");
            return;
        }
        if (_session != null) return;
        LoadRecordings(recording.Lines.Count == 0 ? null : recording.Id);
        SetStatus(recording.Lines.Count == 0
            ? "Stopped — nothing was recognised, so nothing was saved."
            : $"Saved “{recording.Name}” ({recording.Lines.Count} lines).");
    }

    private LiveTranscriptSession? DetachSession()
    {
        _attempt++;
        _busy = false;
        var session = _session;
        _session = null;
        if (session != null)
        {
            session.LinesChanged -= OnLinesChanged;
            session.StatusChanged -= OnStatusChanged;
        }
        ShowControls();
        return session;
    }

    /// <summary>Stops and saves the recording, e.g. when Settings hides. The page can record again.</summary>
    public async Task StopAsync()
    {
        CancelAssist();
        CancelTranslation();
        await StopSessionAsync();
    }

    /// <summary>Quit: releases the devices and saves before the process ends. Never waits on the UI thread.</summary>
    public void StopForExit()
    {
        CancelAssist();
        CancelTranslation();
        if (DetachSession() is { } session) Task.Run(session.StopAsync).Wait(TimeSpan.FromSeconds(3));
    }

    // ---------- Session events (background threads) ----------

    private void OnLinesChanged(IReadOnlyList<TranscriptLine> lines)
    {
        // Merge bursts of interim results into one update.
        lock (_pendingGate)
        {
            var queued = _pendingLines != null;
            _pendingLines = lines;
            if (queued) return;
        }
        Dispatcher.UIThread.Post(() =>
        {
            IReadOnlyList<TranscriptLine> latest;
            lock (_pendingGate)
            {
                latest = _pendingLines!;
                _pendingLines = null;
            }
            if (_session == null) return;
            if (_status.Text == NoSound) SetStatus($"Listening  ·  engine: {_session.EngineName}");
            ShowLines(latest);
            _ = TranslateAsync();
        });
    }

    private void OnStatusChanged(string status) => Dispatcher.UIThread.Post(() =>
    {
        if (_session != null) SetStatus($"{status}  ·  engine: {_session.EngineName}");
    });

    // ---------- Captions ----------

    private IEnumerable<LineRow> Rows => _lines.Children.Cast<LineRow>();

    private void ShowLines(IReadOnlyList<TranscriptLine> lines)
    {
        for (var i = 0; i < lines.Count; i++)
        {
            if (i == _lines.Children.Count) _lines.Children.Add(new LineRow(this));
            ((LineRow)_lines.Children[i]).Show(lines[i]);
        }
        while (_lines.Children.Count > lines.Count) _lines.Children.RemoveAt(_lines.Children.Count - 1);
        _empty.IsVisible = lines.Count == 0;
        if (_autoScroll) Dispatcher.UIThread.Post(() => { if (_autoScroll) _scroll.ScrollToEnd(); }, DispatcherPriority.Background);
    }

    private void ClearLines()
    {
        _lines.Children.Clear();
        _empty.IsVisible = true;
        _selected = _selectedSentence = "";
    }

    private void JumpToLatest()
    {
        _autoScroll = true;
        _jump.IsVisible = false;
        _scroll.ScrollToEnd();
    }

    private async Task CopyAsync()
    {
        var text = string.Join(Environment.NewLine, Rows.Select(r => $"{r.Line.Label}: {r.Line.Text}"));
        if (text.Length == 0) return;
        await MeetingUi.CopyAsync(this, text);
        SetStatus("Copied to clipboard.");
    }

    private void ChangeFont(double delta)
    {
        _options = (_options with { FontSize = _options.FontSize + delta }).Normalize();
        SaveOptions();
        foreach (var row in Rows) row.Show(row.Line);
    }

    // ---------- Recordings ----------

    private TranscriptRecording? Selected => _recordings.SelectedItem as TranscriptRecording;

    private void LoadRecordings(Guid? select)
    {
        var all = _services.Recordings.List();
        _recordings.ItemsSource = all;
        _recordings.SelectedItem = all.FirstOrDefault(r => r.Id == select);
        ShowRecordingButtons();
    }

    private void ShowRecordingButtons()
    {
        _confirmed = false;
        _delete.Content = "Delete";
        Enable(Selected != null && _session == null, _export, _delete);
        _rename.IsEnabled = Selected != null || _session != null;
    }

    private void ViewSelected()
    {
        ShowRecordingButtons();
        if (Selected is not { } recording || _session != null || _busy) return;
        _name.Text = recording.Name;
        _autoScroll = false;
        ClearLines();
        ShowLines(recording.Lines);
        _scroll.Offset = default;
        _jump.IsVisible = false;
        _layout.ShowWorkspace();
        SetStatus($"Viewing “{recording.Name}”.");
        _ = TranslateAsync();
    }

    private void Rename()
    {
        try
        {
            if (_session is { } session)
            {
                session.Rename(_name.Text ?? "");
                SetStatus($"This recording will be saved as “{session.Recording.Name}”.");
            }
            else if (Selected is { } recording) LoadRecordings(_services.Recordings.Rename(recording.Id, _name.Text ?? "")?.Id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { SetStatus($"Could not rename: {ex.Message}"); }
    }

    private async Task ExportAsync()
    {
        if (Selected is { } recording && await MeetingUi.ExportAsync(this, recording.Name, TranscriptRecordingRules.ToPlainText(recording)) is { } message)
            SetStatus(message);
    }

    private void Delete()
    {
        if (Selected is not { } recording || _session != null) return;
        if (!_confirmed)
        {
            _confirmed = true;
            _delete.Content = "Confirm delete";
            SetStatus($"Click again to delete “{recording.Name}” permanently.");
            return;
        }
        _services.Recordings.Delete(recording.Id);
        ClearLines();
        LoadRecordings(null);
        SetStatus("Deleted.");
    }

    // ---------- Audio settings ----------

    private void OptionsChanged()
    {
        if (_loading) return;
        _options = (_options with { IncludeMicrophone = _useMicrophone.IsChecked == true, MicrophoneDeviceId = SelectedMicrophone(_microphone) }).Normalize();
        SaveOptions();
        ShowMicrophone();
        ShowControls();
    }

    private void ShowMicrophone() =>
        _microphone.IsEnabled = _micWarning.IsVisible = _useMicrophone.IsChecked == true;

    private void SaveOptions()
    {
        try
        {
            // Conversation can change its own preference while this page is open.
            _services.Recordings.SaveOptions(_options with { HideConversationText = _services.Recordings.LoadOptions().HideConversationText });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { SetStatus($"Could not save settings: {ex.Message}"); }
    }

    private void ChangeKey(string? key)
    {
        if (key != null && string.IsNullOrWhiteSpace(key)) return;
        try
        {
            if (key == null) _services.DeepgramKey.Clear();
            else _services.DeepgramKey.Save(key);
            _key.Text = "";
            ShowKeyStatus();
        }
        catch (InvalidOperationException ex) { _keyStatus.Text = ex.Message; }
    }

    private void ShowKeyStatus() => _keyStatus.Text = string.IsNullOrEmpty(_services.LoadDeepgramKey())
        ? "No key — offline Whisper will be used (downloads ~140 MB once)."
        : "Key saved in Keychain — Deepgram is used, Whisper if it fails.";

    /// <summary>One caption with its speaker and optional translation. The text can be selected.</summary>
    private sealed class LineRow : StackPanel
    {
        private static readonly IBrush[] Speakers = [Brush.Parse("#60A5FA"), Brush.Parse("#34D399"), Brush.Parse("#F472B6"), Brush.Parse("#FBBF24"), Brush.Parse("#A78BFA")];
        private static readonly IBrush Microphone = Brush.Parse("#F97316");

        private readonly LiveTranscriptPage _page;
        private readonly TextBlock _label = Copy("", 12, null, true);
        private readonly SelectableTextBlock _text = new() { TextWrapping = TextWrapping.Wrap };
        private readonly TextBlock _translation = Copy("", 12, Subtle);

        public TranscriptLine Line { get; private set; } = new(TranscriptSource.Meeting, -1, "", 0, 0, true);

        public LineRow(LiveTranscriptPage page)
        {
            _page = page;
            _translation.FontStyle = FontStyle.Italic;
            HideWhenEmpty(_translation);
            Children.AddRange([_label, _text, _translation]);
            _text.AddHandler(PointerReleasedEvent, (_, _) => page.Select(_text.SelectedText, Line.Text), RoutingStrategies.Bubble, true);
            _text.DoubleTapped += (_, _) => page.ExplainWord(_text.SelectedText, Line.Text);
        }

        public void Show(TranscriptLine line)
        {
            Line = line;
            _label.Text = line.Label;
            _label.Foreground = line.Source == TranscriptSource.Microphone ? Microphone : Speakers[Math.Max(0, line.Speaker) % Speakers.Length];
            if (_text.Text != line.Text) _text.Text = line.Text;
            _text.Foreground = line.IsFinal ? Primary : Subtle;
            _text.FontSize = _page._options.FontSize;
            _translation.FontSize = Math.Max(11, _page._options.FontSize - 2);
            _translation.Text = _page.TranslationFor(line) ?? "";
        }
    }
}
