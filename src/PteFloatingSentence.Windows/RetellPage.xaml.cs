using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using PteFloatingSentence.Core.Pte;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows;

public partial class RetellPage : System.Windows.Controls.UserControl
{
    private enum Phase { Ready, Playing, Preparing, Speaking, ListeningComplete, Transcribing, Review, Replay }
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private Phase _phase;
    private Passage _passage = null!;
    private PteStore _store = null!;
    private RetellTake? _take;
    private CancellationTokenSource? _pending;
    private IRetellRecorder? _recorder;
    private IAudioPlayer? _player;
    private long _started;
    private bool _confirmed;
    private bool _cued;
    internal Action Cue { get; set; } = () => System.Media.SystemSounds.Beep.Play();
    private int Number => Level.SelectedIndex + 1;
    private bool Short => Number is 1 or 3;
    private bool Timed => Number == 5;
    private bool Busy => _phase is Phase.Playing or Phase.Preparing or Phase.Speaking or Phase.Transcribing or Phase.Replay;
    internal Func<IRetellRecorder> NewRecorder { get; set; } = () => new RetellRecorder();
    internal Func<IAudioPlayer> NewPlayer { get; set; } = () => new WpfAudioPlayer();
    internal Func<string, CancellationToken, Task> Speak { get; set; } = WindowsConversationVoice.ReadEnglishAsync;
    internal Func<byte[], CancellationToken, Task<string>> Recognize { get; set; } = RetellTranscriber.TranscribeAsync;
    internal TimeProvider Clock { get; set; } = TimeProvider.System;
    internal Func<bool> MicBusy { get; set; } = () => false;
    public event Action? BackRequested;

    public RetellPage()
    {
        InitializeComponent();
        Level.ItemsSource = new[] { "1   Catch keywords", "2   Take notes", "3   Speak from keywords",
            "4   Guided retell", "5   Timed retell" };
        Support.ItemsSource = new[] { "Sentence starters", "Keywords only", "No hints" };
        Support.SelectedIndex = 0;
        Level.SelectedIndex = 0;
        _tick.Tick += (_, _) => Tick();
        Unloaded += (_, _) => Suspend();
    }

    public void Begin(Passage passage, PteStore store)
    {
        Suspend();
        _passage = passage;
        _store = store;
        Heading.Text = passage.Title;
        Shortcuts.Text = "";
        Level.SelectedIndex = 0;
        Support.SelectedIndex = 0;
        Reset();
        Access(() => Shortcuts.Text = store.Shorthand());
        LoadHistory();
        Heading.BringIntoView();
    }

    private static Visibility Show(bool value) => value ? Visibility.Visible : Visibility.Collapsed;

    private bool Access(Action action)
    {
        try { action(); return true; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
        {
            Notice.Text = "Could not access local practice files. Check storage and try again.";
            return false;
        }
    }

    private void LoadHistory(Guid? select = null)
    {
        Takes.ItemsSource = null;
        Access(() => Takes.ItemsSource = _store.Takes(_passage));
        Takes.SelectedItem = Takes.Items.OfType<RetellTake>().FirstOrDefault(t => t.Id == select)
            ?? Takes.Items.OfType<RetellTake>().FirstOrDefault();
        History.Visibility = Show(!Busy && Takes.Items.Count > 0);
    }

    private void Reset()
    {
        _take = null;
        Notes.Text = Transcript.Text = Script.Text = Feedback.Text = Notice.Text = "";
        Instructions.Text = Number switch
        {
            1 => "Listen to two sentences and write the key phrases. No microphone.",
            2 => "Take short notes while listening. Use your own shorthand. No microphone.",
            3 => "Listen to two sentences. Use the keywords to say the ideas in your own words.",
            4 => "Listen, take notes and retell the lecture. Reduce the hints on each try.",
            _ => "Listen once. After 10 seconds of preparation the microphone opens automatically for up to 40 seconds. Leaving cancels the active recording."
        };
        if (Number is 3 or 4) Instructions.Text += " Record answer opens the microphone for up to 40 seconds.";
        if (Number >= 3) Instructions.Text += " Uses the Meeting mic or Windows default if unavailable. Saves your voice locally without system audio.";
        DictionaryPanel.Visibility = Show(Number == 2);
        NotesLabel.Text = Number == 1 ? "Keywords" : "Your notes";
        Render(Phase.Ready, "Ready");
    }

    private void Render(Phase phase, string status)
    {
        _phase = phase;
        Status.Text = status;
        Level.IsEnabled = !Busy;
        var review = phase is Phase.Review or Phase.Transcribing or Phase.Replay;
        Listen.Content = Timed ? "Start timed retell" : phase == Phase.ListeningComplete ? "Listen again" : "Listen";
        Listen.Visibility = Show(!Busy && !review);
        Support.Visibility = Show(Number == 4 && !review);
        Cancel.Content = phase == Phase.Replay ? "Stop playback" : phase == Phase.Transcribing ? "Skip transcript" : "Cancel";
        Cancel.Visibility = Show(Busy);
        Record.Visibility = Show(phase == Phase.ListeningComplete && Number is 3 or 4);
        Check.Visibility = Show(phase == Phase.ListeningComplete && Number <= 2);
        Stop.Visibility = Show(phase == Phase.Speaking);
        Back.IsEnabled = phase != Phase.Speaking;
        History.Visibility = Show(!Busy && Takes.Items.Count > 0);
        ReviewPanel.Visibility = Show(review);
        AudioActions.Visibility = TranscriptPanel.Visibility = Show(review && _take != null);
        TranscriptPanel.IsEnabled = AudioActions.IsEnabled = Retry.IsEnabled = !Busy;
        Notes.IsReadOnly = review;
        Hints.Text = Number == 3 && phase is Phase.ListeningComplete or Phase.Speaking
            ? RetellRules.Hint(_passage with { Ideas = _passage.Ideas.Where(i =>
                _passage.Sentences.Take(2).Any(s => s.Id == i.SentenceId)).ToArray() }, 1)
            : Number == 4 && phase is Phase.ListeningComplete or Phase.Speaking
                ? RetellRules.Hint(_passage, 2 - Support.SelectedIndex) : "";
        Hints.Visibility = Show(Hints.Text.Length != 0);
        _confirmed = false;
        Delete.Content = "Delete recording";
    }

    private void LevelChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_passage != null && !Busy) Reset();
    }

    private void HintChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_passage != null && Number == 4) Render(_phase, Status.Text);
    }

    private async void PlayLecture(object sender, RoutedEventArgs e)
    {
        if (Busy) return;
        if (Number >= 3 && MicBusy()) { Notice.Text = "End the active Meeting or Conversation first."; return; }
        using var request = new CancellationTokenSource();
        _pending = request;
        _cued = false;
        Notice.Text = "";
        Render(Phase.Playing, "Listening…");
        _started = Clock.GetTimestamp();
        _tick.Start();
        try
        {
            await Speak(RetellRules.Script(_passage, Short), request.Token);
            if (_pending != request) return;
            _tick.Stop();
            _pending = null;
            if (Timed && Clock.GetElapsedTime(_started).TotalSeconds > 90)
            {
                TooLong();
                return;
            }
            if (Timed)
            {
                _started = Clock.GetTimestamp();
                Render(Phase.Preparing, "Prepare   ·   10 s");
                _tick.Start();
            }
            else Render(Phase.ListeningComplete, Number <= 2 ? "Check your notes" : "Ready to speak");
            Access(() => _store.Save(new Attempt(Guid.NewGuid(), _passage.Id, _passage.Revision, "retell-listen",
                Clock.GetUtcNow(), Clock.GetUtcNow(), "", [], "", null, false)));
        }
        catch (Exception)
        {
            if (_pending != request) return;
            _pending = null;
            _tick.Stop();
            Render(Phase.Ready, "Playback failed. Check the Windows speech voice and audio output.");
        }
    }

    private void TooLong()
    {
        _tick.Stop();
        CancelPending();
        Render(Phase.Ready, "Lecture exceeds 90 seconds at this voice speed. Try Guided retell or a shorter lecture.");
    }

    internal void Tick()
    {
        var elapsed = Clock.GetElapsedTime(_started).TotalSeconds;
        if (_phase == Phase.Playing)
        {
            if (Timed && elapsed >= 90) TooLong();
            return;
        }
        if (_phase is not (Phase.Preparing or Phase.Speaking)) return;
        bool preparing = _phase == Phase.Preparing;
        var left = (int)Math.Ceiling((preparing ? 10 : 40) - elapsed);
        if (preparing && !_cued && elapsed is >= 9.5 and < 10)
        {
            _cued = true;
            Cue();
        }
        if (left > 0) Status.Text = $"{(preparing ? "Prepare" : "● Recording")}   ·   {left} s";
        else if (preparing)
        {
            if (elapsed > 12) { Suspend(); Status.Text = "Preparation interrupted. Start again."; }
            else StartRecording();
        }
        else FinishRecording(false);
    }

    private void RecordClick(object sender, RoutedEventArgs e) => StartRecording();

    private void StartRecording()
    {
        _tick.Stop();
        if (MicBusy()) { Render(Phase.Ready, "End the active Meeting or Conversation first."); return; }
        try
        {
            var recorder = NewRecorder();
            _recorder = recorder;
            recorder.Interrupted += () => Dispatcher.InvokeAsync(() =>
            {
                if (_recorder == recorder) FinishRecording(true);
            });
            recorder.Start();
            _started = Clock.GetTimestamp();
            Render(Phase.Speaking, "● Recording   ·   40 s");
            _tick.Start();
        }
        catch (Exception)
        {
            ReleaseRecorder();
            Render(Timed ? Phase.Ready : Phase.ListeningComplete, "Microphone unavailable. Check Live Transcript device and Windows permissions.");
        }
    }

    private void ReleaseRecorder()
    {
        var recorder = _recorder;
        _recorder = null;
        try { recorder?.Dispose(); }
        catch (Exception ex) { System.Diagnostics.Trace.TraceWarning(ex.Message); }
    }

    private void StopClick(object sender, RoutedEventArgs e) => FinishRecording(false);

    private async void FinishRecording(bool interrupted)
    {
        if (_recorder == null) return;
        _tick.Stop();
        byte[] pcm;
        try { pcm = _recorder.Stop(); }
        catch (Exception) { Render(Phase.Ready, "Recording stopped unexpectedly. Please try again."); return; }
        finally { ReleaseRecorder(); }
        if (pcm.Length == 0)
        {
            Render(Phase.Ready, "No microphone audio. Check the input device and try again.");
            return;
        }
        var take = new RetellTake(Guid.NewGuid(), _passage.Id, _passage.Revision, Number, Clock.GetUtcNow(),
            Notes.Text, "", pcm.Length / 32000d, RetellRules.LongPauses(pcm));
        if (!Access(() => _store.SaveTake(take, pcm))) { Render(Phase.Ready, "Recording could not be saved."); return; }
        LoadHistory();
        ShowTake(take);
        if (interrupted) Notice.Text = "Microphone disconnected. Partial answer saved.";
        using var request = new CancellationTokenSource();
        _pending = request;
        Render(Phase.Transcribing, "Saved   ·   Transcribing locally…");
        try
        {
            var text = await Recognize(pcm, request.Token);
            if (_pending != request) return;
            var updated = take with { Transcript = text };
            if (Access(() => _store.UpdateTake(updated))) LoadHistory(updated.Id);
            ShowTake(updated);
        }
        catch (Exception)
        {
            if (_pending != request) return;
            Render(Phase.Review, "Audio saved. Local recognition unavailable. Type your transcript below.");
        }
        finally { if (_pending == request) _pending = null; }
    }

    private void ShowTake(RetellTake take)
    {
        _take = take;
        Stats.Text = $"{take.Label}   ·   Estimated pauses ≥ 1 s: {take.Pauses}";
        TakeNotes.Text = take.Notes.Length == 0 ? "" : $"Notes   ·   {take.Notes}";
        Transcript.Text = take.Transcript;
        var shortClip = take.Level == 3;
        Script.Text = RetellRules.Script(_passage, shortClip);
        Feedback.Text = Describe(take.Transcript, shortClip);
        Render(Phase.Review, string.IsNullOrWhiteSpace(take.Transcript) ? "Audio saved. Enter your transcript below." : "Compare your retell");
        Stats.BringIntoView();
    }

    private string Describe(string text, bool shortClip) =>
        RetellRules.Feedback(_passage, text, shortClip)
        + "\nExact phrase matches only. Other wording may be correct. This is not a pronunciation score.";

    private void CompareClick(object sender, RoutedEventArgs e)
    {
        if (_take == null) return;
        var updated = _take with { Transcript = Transcript.Text };
        if (!Access(() => _store.UpdateTake(updated))) return;
        Notice.Text = "Transcript saved locally.";
        LoadHistory(updated.Id);
        ShowTake(updated);
    }

    private void ViewClick(object sender, RoutedEventArgs e)
    {
        if (Takes.SelectedItem is not RetellTake take) return;
        Level.SelectedIndex = take.Level - 1;
        Notes.Text = take.Notes;
        Notice.Text = "";
        ShowTake(take);
    }

    private async void ReplayClick(object sender, RoutedEventArgs e)
    {
        if (_take == null || Busy) return;
        var player = NewPlayer();
        _player = player;
        Render(Phase.Replay, "Playing your recording…");
        void End(string status)
        {
            if (_player != player) return;
            _player = null;
            player.Dispose();
            Render(Phase.Review, status);
        }
        try
        {
            await player.PlayFileAsync(_store.AudioPath(_take.Id), () => End("Playback complete"),
                _ => End("Cannot play this recording."));
        }
        catch (Exception) { End("Cannot play this recording."); }
    }

    private void DeleteClick(object sender, RoutedEventArgs e)
    {
        if (_take == null || Busy) return;
        if (!_confirmed)
        {
            _confirmed = true;
            Delete.Content = "Confirm delete";
            Notice.Text = "Click again to delete this WAV and transcript permanently.";
            return;
        }
        if (!Access(() => _store.DeleteTake(_take.Id))) return;
        Reset();
        LoadHistory();
    }

    private void SaveShortcuts(object sender, RoutedEventArgs e)
    {
        if (Access(() => _store.SaveShorthand(Shortcuts.Text))) Notice.Text = "Shorthand saved on this device.";
    }

    private void CheckClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(Notes.Text)) { Notice.Text = "Write your notes first."; return; }
        var expanded = Notes.Text;
        if (Number == 2)
        {
            foreach (var line in Shortcuts.Text.Split('\n'))
            {
                var pair = line.Split('=', 2, StringSplitOptions.TrimEntries);
                if (pair.Length != 2 || pair[0].Length == 0 || pair[1].Length == 0) continue;
                if (System.Text.RegularExpressions.Regex.IsMatch(Notes.Text,
                    @"(?<!\w)" + System.Text.RegularExpressions.Regex.Escape(pair[0]) + @"(?!\w)",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase)) expanded += " " + pair[1];
            }
        }
        Stats.Text = "Review your notes";
        TakeNotes.Text = "";
        Script.Text = RetellRules.Script(_passage, Short);
        Feedback.Text = Describe(expanded, Short);
        Notice.Text = "";
        Render(Phase.Review, "Compare your notes with the source");
        Stats.BringIntoView();
    }

    private void CancelPending()
    {
        var pending = _pending;
        _pending = null;
        pending?.Cancel();
    }

    public void Suspend()
    {
        _tick.Stop();
        CancelPending();
        ReleaseRecorder();
        var player = _player;
        _player = null;
        player?.Dispose();
        if (Busy) Render(_take == null ? Phase.Ready : Phase.Review, "Stopped");
    }

    private void CancelClick(object sender, RoutedEventArgs e) => Suspend();

    private void Leave(object sender, RoutedEventArgs e)
    {
        Suspend();
        BackRequested?.Invoke();
    }

    private void RetryClick(object sender, RoutedEventArgs e)
    {
        if (Number == 4 && Support.SelectedIndex < 2) Support.SelectedIndex++;
        Reset();
        Heading.BringIntoView();
    }
}
