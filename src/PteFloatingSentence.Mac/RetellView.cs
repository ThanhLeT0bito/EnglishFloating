using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PteFloatingSentence.Core.Pte;
using PteFloatingSentence.Mac.Infrastructure;
using PteFloatingSentence.Windows.Infrastructure;
using static PteFloatingSentence.Mac.SettingsUi;

namespace PteFloatingSentence.Mac;

/// <summary>
/// Five Retell Lecture drills, from catching keywords to a timed retell. Recordings stay on this Mac and are
/// transcribed by the offline speech model when Live Transcript or Conversation has installed it.
/// </summary>
public sealed class RetellView : UserControl, IScrollsToTop
{
    private enum Phase { Ready, Loading, Playing, Preparing, Speaking, ListeningComplete, Transcribing, Review, Replay }
    internal const string NoAccess = "Microphone access is off. Allow EnglishFloating in System Settings → Privacy & Security → Microphone.";

    private const string MicInUse = "End the active Live Transcript or Conversation first.";
    private const string NoMicrophone = "Microphone unavailable. Check the input device in System Settings → Sound.";

    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private readonly TextBlock _heading = Copy("", 20, Primary, true);
    private readonly ComboBox _level = new() { Width = 220 };
    private readonly ComboBox _support = new() { Width = 180 };
    private readonly TextBlock _instructions = Copy("");
    private readonly TextBlock _status = Copy("", 16, Success, true);
    private readonly Button _back, _listen, _record, _stop, _cancel, _check, _replay, _delete, _compare, _retry;
    private readonly TextBlock _hints = Copy("", 13, Sky);
    private readonly TextBlock _notesLabel = Copy("Your notes", 13, Primary, true);
    private readonly TextBox _notes = Area("RetellNotes", 64, 130);
    private readonly Expander _dictionary = new() { Header = "My shorthand", HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly TextBox _shortcuts = Area("RetellShortcuts", 52, 125);
    private readonly TextBlock _notice = Copy("", 12, Warning);
    private readonly ComboBox _takes = new() { Width = 290 };
    private readonly WrapPanel _history;
    private readonly Border _review;
    private readonly TextBlock _stats = Copy("", 14, Primary, true);
    private readonly WrapPanel _audioActions;
    private readonly TextBlock _takeNotes = Copy("");
    private readonly StackPanel _transcriptPanel;
    private readonly TextBox _transcript = Area("RetellTranscript", 78, 180);
    private readonly TextBlock _feedback = Copy("", 13, Success);
    private readonly TextBlock _script = Copy("", 14);

    private Phase _phase;
    private Passage? _passage;
    private PteStore _store = null!;
    private RetellTake? _take;
    private CancellationTokenSource? _pending;
    private IRetellRecorder? _recorder;
    private IAudioPlayer? _player;
    private long _started;
    private bool _confirmed;
    private bool _cued;

    private int Number => _level.SelectedIndex + 1;
    private bool Short => Number is 1 or 3;
    private bool Timed => Number == 5;
    private bool Busy => _phase is Phase.Loading or Phase.Playing or Phase.Preparing or Phase.Speaking or Phase.Transcribing or Phase.Replay;

    /// <summary>Reads text aloud. Calls the action when the sound starts and completes when it ends.</summary>
    public Func<string, Action, CancellationToken, Task> Speak { get; init; } = (_, _, _) => throw new InvalidOperationException("Speech is unavailable.");
    public Func<IRetellRecorder> NewRecorder { get; init; } = () => new MacRetellRecorder();
    public Func<IAudioPlayer> NewPlayer { get; init; } = () => new MacAudioPlayer();
    public Func<CancellationToken, Task<bool>> MicrophoneAccess { get; init; } = MacMicrophoneAccess.EnsureAsync;
    /// <summary>Turns a 16 kHz mono PCM16 answer into text on this Mac. Null: the learner types the transcript.</summary>
    public Func<byte[], CancellationToken, Task<string>>? Recognize { get; init; }
    /// <summary>True while a meeting or conversation uses the microphone.</summary>
    public Func<bool> MicBusy { get; init; } = () => false;
    public Action Cue { get; init; } = PlayCue;
    public TimeProvider Clock { get; init; } = TimeProvider.System;

    public event Action? BackRequested;
    public event Action? ScrollToTopRequested;

    public RetellView()
    {
        _back = Command("Back to lectures", () => { Suspend(); if (SaveTranscript()) BackRequested?.Invoke(); });
        _listen = Command("Listen", () => _ = PlayLectureAsync(), "");
        _record = Command("Record answer", StartRecording, "");
        _stop = Command("Stop and save", () => FinishRecording(false), "danger");
        _cancel = Command("Cancel", Suspend);
        _check = Command("Check notes", CheckNotes, "");
        _replay = Command("Play my answer", () => _ = ReplayAsync(), "");
        _delete = Command("Delete recording", Delete, "danger");
        _compare = Command("Save and compare", Compare, "");
        _retry = Command("Try again", () =>
        {
            if (!SaveTranscript()) return;
            if (Number == 4 && _support.SelectedIndex < 2) _support.SelectedIndex++;
            Reset();
            ScrollToTopRequested?.Invoke();
        }, "");
        _level.ItemsSource = new[] { "1   Catch keywords", "2   Take notes", "3   Speak from keywords", "4   Guided retell", "5   Timed retell" };
        _support.ItemsSource = new[] { "Sentence starters", "Keywords only", "No hints" };
        _level.SelectedIndex = _support.SelectedIndex = 0;
        _takes.DisplayMemberBinding = new Avalonia.Data.Binding(nameof(RetellTake.Label));
        foreach (var (control, name) in new (Control, string)[] { (_level, "Retell level"), (_support, "Speaking hints"),
            (_notes, "Lecture notes"), (_shortcuts, "Personal abbreviations"), (_takes, "Saved answers"), (_transcript, "Retell transcript") })
            AutomationProperties.SetName(control, name);
        _feedback.LineHeight = _script.LineHeight = 22;
        foreach (var block in new[] { _hints, _notice, _takeNotes }) HideWhenEmpty(block);
        _dictionary.Content = Column(Hint("One shortcut per line, e.g. temp = temperature. Used when checking notes."), _shortcuts,
            Left(Command("Save shorthand", () =>
            {
                if (Access(() => _store.SaveShorthand(_shortcuts.Text ?? ""))) _notice.Text = "Shorthand saved on this device.";
            })));
        _history = Flow(_takes, Command("View answer", ViewTake));
        _audioActions = Flow(_replay, _delete);
        _transcriptPanel = Column(Hint("Transcript   ·   Correct recognition errors, or type what you said, then compare."), _transcript, Left(_compare));
        _review = PanelCard(Column(_stats, _audioActions, _takeNotes, _transcriptPanel, _feedback, Heading("Lecture script"), _script, Left(_retry)));
        var root = Column(Pair(Copy("RETELL LECTURE   ·   Online voice   ·   Local recording", 12, Sky, true), _back), _heading,
            PanelCard(Column(Flow(_level, _support), _instructions, _status, Flow(_listen, _record, _stop, _cancel, _check),
                _hints, _notesLabel, _notes, _dictionary, _notice)), _history, _review);
        root.Spacing = 12;
        Content = root;

        _tick.Tick += (_, _) => Tick();
        _level.SelectionChanged += (_, _) => { if (_passage != null && !Busy) { SaveTranscript(); Reset(); } };
        _support.SelectionChanged += (_, _) => { if (_passage != null && Number == 4) Render(_phase, _status.Text ?? ""); };
    }

    private static TextBox Area(string name, double min, double max) => new()
    {
        Name = name, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = min, MaxHeight = max,
        VerticalContentAlignment = VerticalAlignment.Top
    };

    private static void PlayCue()
    {
        try { using var _ = System.Diagnostics.Process.Start("/usr/bin/afplay", "/System/Library/Sounds/Tink.aiff"); }
        catch (System.ComponentModel.Win32Exception) { }
    }

    public void Begin(Passage passage, PteStore store)
    {
        Suspend();
        _passage = passage;
        _store = store;
        _heading.Text = passage.Title;
        _shortcuts.Text = "";
        _level.SelectedIndex = _support.SelectedIndex = 0;
        Reset();
        Access(() => _shortcuts.Text = store.Shorthand());
        LoadHistory();
        ScrollToTopRequested?.Invoke();
    }

    private bool Access(Action action)
    {
        try { action(); return true; }
        catch (Exception ex) when (PteSkillsPage.IsStorageError(ex))
        {
            _notice.Text = "Could not access local practice files. Check storage and try again.";
            return false;
        }
    }

    private void LoadHistory(Guid? select = null)
    {
        RetellTake[] takes = [];
        Access(() => takes = _store.Takes(_passage!));
        _takes.ItemsSource = takes;
        _takes.SelectedItem = takes.FirstOrDefault(t => t.Id == select) ?? takes.FirstOrDefault();
        _history.IsVisible = !Busy && takes.Length > 0;
    }

    /// <summary>Typing the transcript is real work here, so it is kept even when "Save and compare" was not pressed.</summary>
    private bool SaveTranscript()
    {
        var text = _transcript.Text ?? "";
        if (_take is not { } take || text == take.Transcript) return true;
        var updated = take with { Transcript = text };
        if (!Access(() => _store.UpdateTake(updated))) return false;
        _take = updated;
        LoadHistory(updated.Id);
        return true;
    }

    private void Reset()
    {
        _take = null;
        _notes.Text = _transcript.Text = _script.Text = _feedback.Text = _notice.Text = "";
        _instructions.Text = Number switch
        {
            1 => "Listen to two sentences and write the key phrases. No microphone.",
            2 => "Take short notes while listening. Use your own shorthand. No microphone.",
            3 => "Listen to two sentences. Use the keywords to say the ideas in your own words.",
            4 => "Listen, take notes and retell the lecture. Reduce the hints on each try.",
            _ => "Listen once. After 10 seconds of preparation the microphone opens automatically for up to 40 seconds. Leaving cancels the active recording."
        } + (Number is 3 or 4 ? " Record answer opens the microphone for up to 40 seconds." : "")
          + (Number >= 3 ? " Uses the Live Transcript microphone, or the macOS default, and saves your voice only on this Mac." : "");
        _dictionary.IsVisible = Number == 2;
        _notesLabel.Text = Number == 1 ? "Keywords" : "Your notes";
        Render(Phase.Ready, "Ready");
    }

    private void Render(Phase phase, string status)
    {
        _phase = phase;
        _status.Text = status;
        _status.Foreground = phase == Phase.Speaking ? Error : Success;
        _level.IsEnabled = !Busy;
        var review = phase is Phase.Review or Phase.Transcribing or Phase.Replay;
        _listen.Content = Timed ? "Start timed retell" : phase == Phase.ListeningComplete ? "Listen again" : "Listen";
        _listen.IsVisible = !Busy && !review;
        _support.IsVisible = Number == 4 && !review;
        _cancel.Content = phase == Phase.Replay ? "Stop playback" : phase == Phase.Transcribing ? "Skip transcript" : "Cancel";
        _cancel.IsVisible = Busy;
        _record.IsVisible = phase == Phase.ListeningComplete && Number is 3 or 4;
        _check.IsVisible = phase == Phase.ListeningComplete && Number <= 2;
        _stop.IsVisible = phase == Phase.Speaking;
        _back.IsEnabled = phase != Phase.Speaking;
        _history.IsVisible = !Busy && _takes.ItemCount > 0;
        _review.IsVisible = review;
        _audioActions.IsVisible = _transcriptPanel.IsVisible = review && _take != null;
        _transcriptPanel.IsEnabled = _audioActions.IsEnabled = _retry.IsEnabled = !Busy;
        _notes.IsReadOnly = review;
        var speaking = phase is Phase.ListeningComplete or Phase.Speaking;
        _hints.Text = !speaking ? "" : Number switch
        {
            3 => RetellRules.Hint(_passage! with { Ideas = _passage.Ideas.Where(i => _passage.Sentences.Take(2).Any(s => s.Id == i.SentenceId)).ToArray() }, 1),
            4 => RetellRules.Hint(_passage!, 2 - _support.SelectedIndex),
            _ => ""
        };
        _confirmed = false;
        _delete.Content = "Delete recording";
    }

    private async Task PlayLectureAsync()
    {
        if (Busy) return;
        if (Number >= 3 && MicBusy()) { _notice.Text = MicInUse; return; }
        using var request = new CancellationTokenSource();
        _pending = request;
        _cued = false;
        _notice.Text = "";
        Render(Phase.Loading, "Preparing the lecture…");
        try
        {
            // Settle the permission before listening, so the prompt never interrupts a timed answer.
            if (Number >= 3)
            {
                string? problem = null;
                try { if (!await MicrophoneAccess(request.Token)) problem = NoAccess; }
                catch (Exception ex) when (ex is not OperationCanceledException) { problem = NoMicrophone; }
                if (_pending != request) return;
                if (problem != null)
                {
                    _pending = null;
                    Render(Phase.Ready, "Ready");
                    _notice.Text = problem;
                    return;
                }
            }
            await Speak(RetellRules.Script(_passage!, Short), () => Dispatcher.UIThread.Post(() =>
            {
                if (_pending == request && _phase == Phase.Loading) BeginListening();
            }), request.Token);
            // The sound may end before the posted start runs.
            if (_pending != request) return;
            _tick.Stop();
            _pending = null;
            if (Timed)
            {
                _started = Clock.GetTimestamp();
                Render(Phase.Preparing, "Prepare   ·   10 s");
                _tick.Start();
            }
            else Render(Phase.ListeningComplete, Number <= 2 ? "Check your notes" : "Ready to speak");
            Access(() => _store.Save(new Attempt(Guid.NewGuid(), _passage!.Id, _passage.Revision, "retell-listen",
                Clock.GetUtcNow(), Clock.GetUtcNow(), "", [], "", null, false)));
        }
        catch (Exception)
        {
            if (_pending != request) return;
            _pending = null;
            _tick.Stop();
            Render(Phase.Ready, "Ready");
            _notice.Text = "Playback failed. Check your internet connection and audio output, then try again.";
        }
    }

    private void BeginListening()
    {
        _started = Clock.GetTimestamp();
        Render(Phase.Playing, "Listening…");
        _tick.Start();
    }

    internal void Tick()
    {
        var elapsed = Clock.GetElapsedTime(_started).TotalSeconds;
        if (_phase == Phase.Playing)
        {
            if (!Timed || elapsed < 90) return;
            _tick.Stop();
            CancelPending();
            Render(Phase.Ready, "Ready");
            _notice.Text = "Lecture exceeds 90 seconds at this voice speed. Try Guided retell or a shorter lecture.";
            return;
        }
        if (_phase is not (Phase.Preparing or Phase.Speaking)) return;
        var preparing = _phase == Phase.Preparing;
        var left = (int)Math.Ceiling((preparing ? 10 : 40) - elapsed);
        if (preparing && !_cued && elapsed is >= 9.5 and < 10)
        {
            _cued = true;
            Cue();
        }
        if (left > 0) _status.Text = $"{(preparing ? "Prepare" : "● Recording")}   ·   {left} s";
        else if (!preparing) FinishRecording(false);
        else if (elapsed > 12)
        {
            // The Mac slept or the app stalled: do not open the microphone unexpectedly.
            Suspend();
            _notice.Text = "Preparation interrupted. Start again.";
        }
        else StartRecording();
    }

    private void StartRecording()
    {
        _tick.Stop();
        if (MicBusy())
        {
            Render(Timed ? Phase.Ready : Phase.ListeningComplete, Timed ? "Ready" : "Ready to speak");
            _notice.Text = MicInUse;
            return;
        }
        try
        {
            var recorder = NewRecorder();
            _recorder = recorder;
            recorder.Interrupted += () => Dispatcher.UIThread.Post(() => { if (_recorder == recorder) FinishRecording(true); });
            recorder.Start();
            _started = Clock.GetTimestamp();
            Render(Phase.Speaking, "● Recording   ·   40 s");
            _tick.Start();
        }
        catch (Exception)
        {
            ReleaseRecorder();
            Render(Timed ? Phase.Ready : Phase.ListeningComplete, Timed ? "Ready" : "Ready to speak");
            _notice.Text = NoMicrophone;
        }
    }

    private void ReleaseRecorder()
    {
        var recorder = _recorder;
        _recorder = null;
        recorder?.Dispose();
    }

    private void FinishRecording(bool interrupted)
    {
        if (_recorder == null) return;
        _tick.Stop();
        var pcm = _recorder.Stop();
        ReleaseRecorder();
        // macOS delivers zeros instead of an error when the input is muted or blocked.
        if (pcm.AsSpan().IndexOfAnyExcept((byte)0) < 0)
        {
            Render(Timed ? Phase.Ready : Phase.ListeningComplete, Timed ? "Ready" : "Ready to speak");
            _notice.Text = "No microphone audio. Check the input device and try again.";
            return;
        }
        var take = new RetellTake(Guid.NewGuid(), _passage!.Id, _passage.Revision, Number, Clock.GetUtcNow(),
            _notes.Text ?? "", "", pcm.Length / 32000d, RetellRules.LongPauses(pcm));
        if (!Access(() => _store.SaveTake(take, pcm))) { Render(Phase.Ready, "Recording could not be saved."); return; }
        LoadHistory(take.Id);
        ShowTake(take);
        if (interrupted) _notice.Text = "Microphone disconnected. Partial answer saved.";
        if (Recognize != null) _ = TranscribeAsync(take, pcm);
    }

    private async Task TranscribeAsync(RetellTake take, byte[] pcm)
    {
        using var request = new CancellationTokenSource();
        _pending = request;
        Render(Phase.Transcribing, "Saved   ·   Transcribing on this Mac…");
        try
        {
            var text = await Recognize!(pcm, request.Token);
            if (_pending != request) return;
            _pending = null;
            var updated = take with { Transcript = text };
            if (Access(() => _store.UpdateTake(updated))) LoadHistory(updated.Id);
            ShowTake(updated);
        }
        catch (Exception)
        {
            if (_pending != request) return;
            _pending = null;
            Render(Phase.Review, "Audio saved. Speech recognition is not available yet. Type your transcript below.");
        }
    }

    private void ShowTake(RetellTake take)
    {
        _take = take;
        _stats.Text = $"{take.Label}   ·   Estimated pauses ≥ 1 s: {take.Pauses}";
        _takeNotes.Text = take.Notes.Length == 0 ? "" : $"Notes   ·   {take.Notes}";
        _transcript.Text = take.Transcript;
        var shortClip = take.Level == 3;
        _script.Text = RetellRules.Script(_passage!, shortClip);
        var typed = !string.IsNullOrWhiteSpace(take.Transcript);
        _feedback.IsVisible = typed;
        _feedback.Text = typed ? Describe(take.Transcript, shortClip) : "";
        Render(Phase.Review, typed ? "Compare your retell" : "Audio saved. Enter your transcript below.");
        BringReviewIntoView();
    }

    private void BringReviewIntoView() => Dispatcher.UIThread.Post(_stats.BringIntoView, DispatcherPriority.Background);

    private string Describe(string text, bool shortClip) => RetellRules.Feedback(_passage!, text, shortClip)
        + "\nExact phrase matches only. Other wording may be correct. This is not a pronunciation score.";

    private void Compare()
    {
        if (_take == null) return;
        var updated = _take with { Transcript = _transcript.Text ?? "" };
        if (!Access(() => _store.UpdateTake(updated))) return;
        _notice.Text = "Transcript saved locally.";
        LoadHistory(updated.Id);
        ShowTake(updated);
    }

    private void ViewTake()
    {
        if (_takes.SelectedItem is not RetellTake { Id: var id } || !SaveTranscript()) return;
        // Saving reloads the list, so take the chosen answer from it again.
        LoadHistory(id);
        if (_takes.SelectedItem is not RetellTake take) return;
        _level.SelectedIndex = take.Level - 1;
        _notes.Text = take.Notes;
        _notice.Text = "";
        ShowTake(take);
    }

    private async Task ReplayAsync()
    {
        if (_take == null || Busy) return;
        var player = NewPlayer();
        _player = player;
        Render(Phase.Replay, "Playing your recording…");
        void End(string status) => Dispatcher.UIThread.Post(() =>
        {
            if (_player != player) return;
            _player = null;
            player.Dispose();
            Render(Phase.Review, status);
        });
        try { await player.PlayFileAsync(_store.AudioPath(_take.Id), () => End("Playback complete"), _ => End("Cannot play this recording.")); }
        catch (Exception) { End("Cannot play this recording."); }
    }

    private void Delete()
    {
        if (_take == null || Busy) return;
        if (!_confirmed)
        {
            _confirmed = true;
            _delete.Content = "Confirm delete";
            _notice.Text = "Click again to delete this recording and transcript permanently.";
            return;
        }
        if (!Access(() => _store.DeleteTake(_take.Id))) return;
        _take = null;
        Reset();
        LoadHistory();
    }

    private void CheckNotes()
    {
        var notes = _notes.Text ?? "";
        if (string.IsNullOrWhiteSpace(notes)) { _notice.Text = "Write your notes first."; return; }
        _stats.Text = "Review your notes";
        _takeNotes.Text = "";
        _script.Text = RetellRules.Script(_passage!, Short);
        _feedback.IsVisible = true;
        _feedback.Text = Describe(Number == 2 ? Expand(notes, _shortcuts.Text ?? "") : notes, Short);
        _notice.Text = "";
        Render(Phase.Review, "Compare your notes with the source");
        BringReviewIntoView();
    }

    /// <summary>Adds the meaning of each personal abbreviation used in the notes, so its keywords can match.</summary>
    internal static string Expand(string notes, string shortcuts)
    {
        var expanded = notes;
        foreach (var line in shortcuts.Split('\n'))
        {
            var pair = line.Split('=', 2, StringSplitOptions.TrimEntries);
            if (pair.Length != 2 || pair[0].Length == 0 || pair[1].Length == 0) continue;
            if (System.Text.RegularExpressions.Regex.IsMatch(notes, @"(?<!\w)" + System.Text.RegularExpressions.Regex.Escape(pair[0]) + @"(?!\w)",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase)) expanded += " " + pair[1];
        }
        return expanded;
    }

    private void CancelPending()
    {
        var pending = _pending;
        _pending = null;
        pending?.Cancel();
    }

    /// <summary>Stops sound and discards an unfinished recording.</summary>
    public void Suspend()
    {
        _tick.Stop();
        CancelPending();
        ReleaseRecorder();
        var player = _player;
        _player = null;
        player?.Dispose();
        SaveTranscript();
        if (Busy) Render(_take == null ? Phase.Ready : Phase.Review, "Stopped");
    }
}
