using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;
using PteFloatingSentence.Windows.LiveTranscript;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using Clipboard = System.Windows.Clipboard;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MessageBox = System.Windows.MessageBox;
using UserControl = System.Windows.Controls.UserControl;

namespace PteFloatingSentence.Windows;

/// <summary>
/// Live meeting transcript inside Settings: Record → live words in the frame → Stop saves to the
/// recordings list (rename / export / delete). Owner (SettingsWindow) must await <see cref="ShutdownAsync"/>.
/// </summary>
public partial class LiveTranscriptPage : UserControl
{
    private static readonly Brush[] SpeakerBrushes =
    [
        new SolidColorBrush(Color.FromRgb(0x60, 0xA5, 0xFA)),
        new SolidColorBrush(Color.FromRgb(0x34, 0xD3, 0x99)),
        new SolidColorBrush(Color.FromRgb(0xF4, 0x72, 0xB6)),
        new SolidColorBrush(Color.FromRgb(0xFB, 0xBF, 0x24)),
        new SolidColorBrush(Color.FromRgb(0xA7, 0x8B, 0xFA)),
    ];
    private static readonly Brush MicBrush = new SolidColorBrush(Color.FromRgb(0xF9, 0x73, 0x16));
    private static readonly Brush FinalTextBrush = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC));
    private static readonly Brush PartialTextBrush = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));

    private readonly TranscriptRecordingStore _store = new();
    private readonly ProtectedApiKeyStore _keyStore = new(fileName: "deepgram.dpapi");
    private readonly ObservableCollection<LineView> _lines = [];
    private readonly ObservableCollection<RecordingView> _recordings = [];
    private LiveTranscriptOptions _options;
    private LiveTranscriptSession? _session;
    private IReadOnlyList<TranscriptLine>? _pendingLines;
    private bool _renderQueued;
    private bool _autoScroll = true;
    private bool _loadingOptions;
    private bool _busy;

    public LiveTranscriptPage()
    {
        InitializeComponent();
        _options = _store.LoadOptions();
        LinesList.ItemsSource = _lines;
        RecordingsList.ItemsSource = _recordings;
        LoadOptionsIntoUi();
        RefreshKeyStatus();
        ReloadRecordings();
    }

    public bool IsRecording => _session is not null;

    /// <summary>Called by the owner window on close: stops capture and saves.</summary>
    public async Task ShutdownAsync()
    {
        await StopSessionAsync().ConfigureAwait(true);
        _assistShutDown = true;
        CancelAssist();
        _playback?.Dispose();
        _playback = null;
    }

    // ---------- Record / Pause / Stop ----------

    private async void RecordButton_Click(object sender, RoutedEventArgs e)
    {
        if (_session is not null || _busy)
        {
            return;
        }
        _busy = true;
        RecordButton.IsEnabled = false;
        _lines.Clear();
        _autoScroll = true;
        var session = new LiveTranscriptSession(new AudioCaptureService(), _options, _keyStore.Load(), _store);
        session.LinesChanged += OnSessionLinesChanged;
        session.StatusChanged += OnSessionStatusChanged;
        session.IsMicMuted = true; // mic starts muted; the Mic button turns it on/off while recording
        _session = session;
        UpdateMicButton();
        SetStatus("Starting…");
        try
        {
            await Task.Run(session.StartAsync).ConfigureAwait(true);
            PauseButton.IsEnabled = true;
            StopButton.IsEnabled = true;
            RenameBox.Text = session.Recording.Name;
            RecordingsList.SelectedItem = null;
        }
        catch (Exception ex)
        {
            LiveTranscriptSession.Log("Start failed: " + ex);
            await StopSessionAsync().ConfigureAwait(true);
            SetStatus($"Could not start: {ex.Message}"); // after Stop, so its "nothing saved" text does not hide the error
        }
        finally
        {
            _busy = false;
            RecordButton.IsEnabled = _session is null;
        }
    }

    private void PauseButton_Click(object sender, RoutedEventArgs e)
    {
        if (_session is null)
        {
            return;
        }
        _session.SetPaused(!_session.IsPaused);
        PauseButton.Content = _session.IsPaused ? "Resume" : "Pause";
    }

    private void MicButton_Click(object sender, RoutedEventArgs e)
    {
        if (_session is null)
        {
            return;
        }
        if (!_session.CapturesMicrophone)
        {
            SetStatus("The mic was not on when this recording started — press Stop & save, then Record again to use it.");
            return;
        }
        _session.IsMicMuted = !_session.IsMicMuted;
        UpdateMicButton();
    }

    /// <summary>Mic button is shown while recording when the mic checkbox is ticked.</summary>
    private void UpdateMicButton()
    {
        var show = _session is not null && (_options.IncludeMicrophone || _session.CapturesMicrophone);
        MicButton.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        var on = show && !_session!.IsMicMuted;
        MicButton.Content = on ? "🎤 Mic ON" : "🎤 Mic off";
        if (on)
        {
            MicButton.Foreground = System.Windows.Media.Brushes.LimeGreen;
        }
        else
        {
            MicButton.ClearValue(ForegroundProperty); // back to the button style's colour
        }
    }

    private async void StopButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy)
        {
            return;
        }
        _busy = true;
        try
        {
            await StopSessionAsync().ConfigureAwait(true);
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task StopSessionAsync()
    {
        var session = _session;
        _session = null;
        if (session is null)
        {
            return;
        }
        session.LinesChanged -= OnSessionLinesChanged;
        session.StatusChanged -= OnSessionStatusChanged;
        UpdateMicButton();
        StopButton.IsEnabled = false;
        PauseButton.IsEnabled = false;
        PauseButton.Content = "Pause";
        SetStatus("Saving…");
        var recording = await session.StopAsync().ConfigureAwait(true);
        RecordButton.IsEnabled = true;
        SetStatus(recording.Lines.Count == 0
            ? "Stopped — nothing was recognised, so nothing was saved."
            : $"Saved “{recording.Name}” ({recording.Lines.Count} lines).");
        ReloadRecordings(recording.Lines.Count == 0 ? null : recording.Id);
    }

    // ---------- Session events (background threads → UI) ----------

    private void OnSessionLinesChanged(IReadOnlyList<TranscriptLine> lines)
    {
        // Coalesce bursts of interim results into one render per dispatcher pass.
        lock (_lines)
        {
            _pendingLines = lines;
            if (_renderQueued)
            {
                return;
            }
            _renderQueued = true;
        }
        Dispatcher.BeginInvoke(RenderPendingLines);
    }

    private void RenderPendingLines()
    {
        IReadOnlyList<TranscriptLine>? lines;
        lock (_lines)
        {
            lines = _pendingLines;
            _pendingLines = null;
            _renderQueued = false;
        }
        if (lines is not null && _session is not null)
        {
            ShowLines(lines);
            QueueTranslations();
        }
    }

    private void OnSessionStatusChanged(string status) =>
        Dispatcher.BeginInvoke(() =>
        {
            if (_session is not null)
            {
                SetStatus($"{status}  ·  engine: {_session.EngineName}");
            }
        });

    private void ShowLines(IReadOnlyList<TranscriptLine> lines)
    {
        for (var i = 0; i < lines.Count; i++)
        {
            var view = new LineView(lines[i], _options.FontSize, TranslationFor(lines[i]));
            if (i < _lines.Count)
            {
                if (!_lines[i].SameAs(view))
                {
                    _lines[i] = view;
                }
            }
            else
            {
                _lines.Add(view);
            }
        }
        while (_lines.Count > lines.Count)
        {
            _lines.RemoveAt(_lines.Count - 1);
        }
        if (_autoScroll)
        {
            LinesScroll.ScrollToEnd();
        }
    }

    private void LinesScroll_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (e.ExtentHeightChange != 0)
        {
            return; // content grew; keep current mode
        }
        _autoScroll = LinesScroll.VerticalOffset >= LinesScroll.ScrollableHeight - 4;
        JumpLatestButton.Visibility = _autoScroll ? Visibility.Collapsed : Visibility.Visible;
    }

    private void JumpLatestButton_Click(object sender, RoutedEventArgs e)
    {
        _autoScroll = true;
        JumpLatestButton.Visibility = Visibility.Collapsed;
        LinesScroll.ScrollToEnd();
    }

    private void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        var text = string.Join(Environment.NewLine, _lines.Select(l => $"{l.Label}: {l.Text}"));
        if (text.Length > 0)
        {
            Clipboard.SetText(text);
            SetStatus("Copied to clipboard.");
        }
    }

    private void FontSmallerButton_Click(object sender, RoutedEventArgs e) => ChangeFont(-2);

    private void FontLargerButton_Click(object sender, RoutedEventArgs e) => ChangeFont(2);

    private void ChangeFont(double delta)
    {
        _options = (_options with { FontSize = _options.FontSize + delta }).Normalize();
        SaveOptions();
        for (var i = 0; i < _lines.Count; i++)
        {
            _lines[i] = _lines[i] with { FontSize = _options.FontSize };
        }
    }

    // ---------- Recordings ----------

    private void ReloadRecordings(Guid? select = null)
    {
        _recordings.Clear();
        foreach (var r in _store.List())
        {
            _recordings.Add(new RecordingView(r));
        }
        if (select is Guid id)
        {
            RecordingsList.SelectedItem = _recordings.FirstOrDefault(r => r.Recording.Id == id);
        }
    }

    private RecordingView? Selected => RecordingsList.SelectedItem as RecordingView;

    private void ShowHistory_Click(object sender, RoutedEventArgs e) => HistoryPanel.BringIntoView();

    private void RecordingsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Selected is not { } selected)
        {
            return;
        }
        RenameBox.Text = selected.Recording.Name;
        if (_session is null)
        {
            _lines.Clear();
            foreach (var line in selected.Recording.Lines)
            {
                _lines.Add(new LineView(line, _options.FontSize, TranslationFor(line)));
            }
            LinesScroll.ScrollToTop();
            Workspace.BringIntoView();
            SetStatus($"Viewing “{selected.Recording.Name}”.");
        }
    }

    private void RenameBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Rename();
            e.Handled = true;
        }
    }

    private void RenameButton_Click(object sender, RoutedEventArgs e) => Rename();

    private void Rename()
    {
        if (Selected is { } selected)
        {
            var renamed = _store.Rename(selected.Recording.Id, RenameBox.Text);
            if (_session?.Recording.Id == selected.Recording.Id)
            {
                _session.Rename(RenameBox.Text);
            }
            ReloadRecordings(renamed?.Id);
        }
        else if (_session is not null)
        {
            _session.Rename(RenameBox.Text);
            SetStatus($"This recording will be saved as “{_session.Recording.Name}”.");
        }
    }

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } selected)
        {
            return;
        }
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            FileName = TranscriptRecordingRules.ToFileName(selected.Recording.Name),
            Filter = "Text file (*.txt)|*.txt",
        };
        if (dialog.ShowDialog() == true)
        {
            File.WriteAllText(dialog.FileName, TranscriptRecordingRules.ToPlainText(selected.Recording));
            SetStatus($"Exported to {dialog.FileName}");
        }
    }

    private void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } selected || _session?.Recording.Id == selected.Recording.Id)
        {
            return;
        }
        if (MessageBox.Show($"Delete “{selected.Recording.Name}”? This cannot be undone.", "Delete recording",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
        {
            _store.Delete(selected.Recording.Id);
            _lines.Clear();
            ReloadRecordings();
        }
    }

    // ---------- Settings ----------

    private void LoadOptionsIntoUi()
    {
        _loadingOptions = true;
        try
        {
            var outputs = SafeList(AudioCaptureService.ListOutputDevices);
            var inputs = SafeList(AudioCaptureService.ListInputDevices);
            var defaultItem = new AudioDeviceInfo(string.Empty, "Windows default");
            OutputDeviceCombo.ItemsSource = new[] { defaultItem }.Concat(outputs).ToList();
            InputDeviceCombo.ItemsSource = new[] { defaultItem }.Concat(inputs).ToList();
            OutputDeviceCombo.SelectedItem = ((IEnumerable<AudioDeviceInfo>)OutputDeviceCombo.ItemsSource)
                .FirstOrDefault(d => d.Id == (_options.MeetingDeviceId ?? string.Empty)) ?? defaultItem;
            InputDeviceCombo.SelectedItem = ((IEnumerable<AudioDeviceInfo>)InputDeviceCombo.ItemsSource)
                .FirstOrDefault(d => d.Id == (_options.MicrophoneDeviceId ?? string.Empty)) ?? defaultItem;
            IncludeMicCheck.IsChecked = _options.IncludeMicrophone;
            UpdateMicUi();
        }
        finally
        {
            _loadingOptions = false;
        }
    }

    private static IReadOnlyList<AudioDeviceInfo> SafeList(Func<IReadOnlyList<AudioDeviceInfo>> list)
    {
        try
        {
            return list();
        }
        catch (Exception)
        {
            return [];
        }
    }

    private void OptionsChanged(object sender, RoutedEventArgs e)
    {
        if (_loadingOptions)
        {
            return;
        }
        _options = _options with
        {
            IncludeMicrophone = IncludeMicCheck.IsChecked == true,
            MeetingDeviceId = (OutputDeviceCombo.SelectedItem as AudioDeviceInfo)?.Id,
            MicrophoneDeviceId = (InputDeviceCombo.SelectedItem as AudioDeviceInfo)?.Id,
        };
        _options = _options.Normalize();
        SaveOptions();
        UpdateMicUi();
    }

    private void UpdateMicUi()
    {
        var on = IncludeMicCheck.IsChecked == true;
        InputDeviceCombo.IsEnabled = on;
        MicWarningText.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        UpdateMicButton();
    }

    private void SaveOptions()
    {
        try
        {
            // Conversation can change its listening preference while Settings stays open.
            _store.SaveOptions(_options with { HideConversationText = _store.LoadOptions().HideConversationText });
        }
        catch (Exception ex)
        {
            SetStatus($"Could not save settings: {ex.Message}");
        }
    }

    private void SaveKeyButton_Click(object sender, RoutedEventArgs e)
    {
        _keyStore.Save(DeepgramKeyInput.Password);
        DeepgramKeyInput.Password = string.Empty;
        RefreshKeyStatus();
    }

    private void ClearKeyButton_Click(object sender, RoutedEventArgs e)
    {
        _keyStore.Clear();
        RefreshKeyStatus();
    }

    private void RefreshKeyStatus() =>
        KeyStatusText.Text = string.IsNullOrEmpty(_keyStore.Load())
            ? "No key — offline Whisper will be used (downloads ~140 MB once)."
            : "Key saved — Deepgram is used, Whisper if it fails.";

    private void SetStatus(string text) => StatusText.Text = text;

    // ---------- View models ----------

    private sealed record LineView(string Label, string Text, Brush LabelBrush, Brush TextBrush, double Opacity, double FontSize,
        TranscriptLine Source, string? Translation)
    {
        public LineView(TranscriptLine line, double fontSize, string? translation = null)
            : this(
                line.Label,
                line.Text,
                line.Source == TranscriptSource.Microphone ? MicBrush : SpeakerBrushes[Math.Max(0, line.Speaker) % SpeakerBrushes.Length],
                line.IsFinal ? FinalTextBrush : PartialTextBrush,
                line.IsFinal ? 1.0 : 0.85,
                fontSize,
                line,
                translation)
        {
        }

        public Visibility TranslationVisibility => string.IsNullOrEmpty(Translation) ? Visibility.Collapsed : Visibility.Visible;

        public double TranslationFontSize => Math.Max(11, FontSize - 2);

        public bool SameAs(LineView other) =>
            Label == other.Label && Text == other.Text && ReferenceEquals(TextBrush, other.TextBrush)
            && FontSize == other.FontSize && Translation == other.Translation;
    }

    private sealed class RecordingView(TranscriptRecording recording)
    {
        public TranscriptRecording Recording { get; } = recording;

        public string Title => Recording.Name;
        public string Detail =>
            $"{Recording.CreatedAt.LocalDateTime:dd/MM HH:mm} · {TimeSpan.FromSeconds(Recording.DurationSeconds):hh\\:mm\\:ss} · {Recording.Lines.Count} lines";
    }
}
