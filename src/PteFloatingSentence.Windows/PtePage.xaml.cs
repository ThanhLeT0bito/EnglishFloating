using System.IO;
using Button = System.Windows.Controls.Button;
using UserControl = System.Windows.Controls.UserControl;
using System.Windows;
using System.Windows.Controls;
using PteFloatingSentence.Core.Pte;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows;

public partial class PtePage : UserControl
{
    public AiPteAuthor? Author { get; set; }
    private readonly PteStore _store;
    private Passage[] _items = [];
    private Attempt[] _history = [];
    private Passage? _preview;
    private Passage? _current;
    private Attempt? _reading;
    private CancellationTokenSource? _request;
    private static readonly string[] Levels = ["B1", "B2", "C1"];

    private bool _swtPicker;
    private bool _retellPicker;
    internal void StopRetell() => Retell.Suspend();
    internal Func<bool> MicBusy { set => Retell.MicBusy = value; }
    public AiSwtReviewer? Reviewer { get; set; }
    public Func<string>? NativeLanguage { get => Swt.NativeLanguage; set => Swt.NativeLanguage = value; }

    public PtePage() : this(PteStore.Default()) { }

    public PtePage(PteStore store)
    {
        _store = store;
        InitializeComponent();
        Retell.BackRequested += () =>
        {
            Retell.Visibility = Visibility.Collapsed;
            SetPicker(false, true);
        };
        Swt.BackRequested += () =>
        {
            Swt.Visibility = Visibility.Collapsed;
            SetPicker(true);
        };
        Swt.UnseenRequested += topic =>
        {
            Reload();
            var next = PteLibrary.Filter(_items, topic, null).FirstOrDefault(p => History(p).Length == 0);
            if (next != null) ChooseSwt(next);
            else Message.Text = "No unseen passages in this topic. Go back and choose another topic.";
        };
        Difficulty.ItemsSource = Levels;
        Level.ItemsSource = new[] { "All levels" }.Concat(Levels);
        Level.SelectedIndex = 0;
    }

    private void VisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (!IsVisible)
        {
            CancelGeneration();
            StopRetell();
            if (Practice.Visibility == Visibility.Visible) Practice.Flush();
            if (Swt.Visibility == Visibility.Visible) Swt.Suspend();
            if (_reading != null && Notes.Text != _reading.Notes) SaveReading();
        }
        else if (Swt.Visibility == Visibility.Visible) Swt.Resume();
        else if (Library.Visibility == Visibility.Visible) Reload();
        else if (Generator.Visibility == Visibility.Visible) UpdateProvider();
    }

    private void Reload()
    {
        var selected = Topic.SelectedItem as string;
        _store.Warnings.Clear();
        _items = Catalog.Seeds.ToArray();
        _history = [];
        TryStore(() =>
        {
            _items = [..Catalog.Seeds, .._store.Passages()];
            _history = _store.RecoverExpired(TimeProvider.System);
            Message.Text = string.Join(" ", _store.Warnings.Distinct());
        });
        var topics = _items.Select(p => p.Topic).Distinct().Order().ToList();
        topics.Insert(0, "All topics");
        Topic.ItemsSource = topics;
        Topic.SelectedIndex = Math.Max(0, topics.IndexOf(selected ?? ""));
        Render();
    }

    private bool TryStore(Action action)
    {
        try { action(); return true; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException)
        {
            Message.Text = "Could not access local files. Check permissions and try again. " + ex.Message;
            return false;
        }
    }

    private void FilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Rows != null) Render();
    }

    private void Clear(object sender, RoutedEventArgs e) => Topic.SelectedIndex = Level.SelectedIndex = 0;

    private Attempt[] History(Passage p) => _history.Where(a => a.PassageId == p.Id && a.Revision == p.Revision).ToArray();

    private void Render()
    {
        Rows.Children.Clear();
        var filtered = PteLibrary.Filter(_items, Topic.SelectedIndex > 0 ? Topic.SelectedItem as string : null,
            Level.SelectedIndex > 0 ? Level.SelectedItem as string : null);
        int seen = filtered.Count(p => History(p).Length > 0);
        int practiced = filtered.Count(p => History(p).Any(a => a.SubmittedUtc != null && FoundationSession.Modes.Contains(a.Mode)));
        Progress.Text = filtered.Length == 0 ? "No passages found. Try clearing the filters."
            : $"{seen} of {filtered.Length} seen   ·   Foundation practice on {practiced} passages";
        if (_swtPicker && filtered.Length > 0)
        {
            var completed = filtered.Count(p => History(p).Any(a => a.Mode is "guided" or "timed" && a.SubmittedUtc != null));
            Progress.Text = $"Summarize Written Text   ·   Choose a passage   ·   {completed}/{filtered.Length} submitted";
        }
        if (_retellPicker && filtered.Length > 0)
            Progress.Text = $"Retell Lecture   ·   Choose a title to listen   ·   {filtered.Length - seen} unseen";
        foreach (var p in filtered)
        {
            var history = History(p);
            var last = history.MaxBy(a => a.StartedUtc);
            var source = Guid.TryParse(p.Id, out _) ? "AI  ·  " : "";
            var row = new Button
            {
                Style = (Style)FindResource("SecondaryButton"),
                Margin = new Thickness(0,0,0,8), Padding = new Thickness(14,10,14,10),
                HorizontalContentAlignment = System.Windows.HorizontalAlignment.Left,
                Content = new TextBlock
                {
                    TextWrapping = TextWrapping.Wrap,
                    Text = $"{p.Title}   ·   {PteLibrary.Status(history)}\n{source}{p.Topic}   /   {p.Level}   /   {p.WordCount} words"
                        + (last == null ? "" : $"   /   {last.StartedUtc.ToLocalTime():g}")
                }
            };
            row.Click += (_,_) =>
            {
                if (_retellPicker) ChooseRetell(p);
                else if (_swtPicker) ChooseSwt(p);
                else Open(p);
            };
            Rows.Children.Add(row);
        }
    }

    private void ChooseRetell(Passage passage)
    {
        Message.Text = "";
        _reading = null;
        Reader.Visibility = Library.Visibility = Visibility.Collapsed;
        Retell.Visibility = Visibility.Visible;
        Retell.Begin(passage, _store);
    }

    private void RetellFromReader(object sender, RoutedEventArgs e)
    {
        if (_current != null && SaveReading()) ChooseRetell(_current);
    }

    private void ToggleRetell(object sender, RoutedEventArgs e) => SetPicker(false, !_retellPicker);

    private void SetPicker(bool swt, bool retell = false)
    {
        _swtPicker = swt;
        SwtPicker.Content = swt ? "Topic Library" : "Practice SWT";
        _retellPicker = retell;
        RetellPicker.Content = retell ? "Topic Library" : "Retell Lecture";
        CreateButton.Visibility = swt || retell ? Visibility.Collapsed : Visibility.Visible;
        Library.Visibility = Visibility.Visible;
        Reload();
        SwtPicker.BringIntoView();
    }

    private void ToggleSwt(object sender, RoutedEventArgs e) => SetPicker(!_swtPicker);

    public void OpenSwtLibrary()
    {
        if (Swt.Visibility == Visibility.Visible) return;
        StopRetell();
        Retell.Visibility = Visibility.Collapsed;
        if (Practice.Visibility == Visibility.Visible && !Practice.Flush()) return;
        if (_reading != null && !SaveReading()) return;
        if (Generator.Visibility == Visibility.Visible)
        {
            Message.Text = "Save or discard the AI preview before opening SWT.";
            return;
        }
        _reading = null;
        Reader.Visibility = Practice.Visibility = Visibility.Collapsed;
        Clear(this, new RoutedEventArgs());
        SetPicker(true);
    }

    private void FromReader(object sender, RoutedEventArgs e)
    {
        if (_current == null || !SaveReading()) return;
        ChooseSwt(_current);
    }

    private void ChooseSwt(Passage passage)
    {
        Message.Text = "";
        if (!TryStore(() => _history = _store.RecoverExpired(TimeProvider.System))) return;
        _reading = null;
        Reader.Visibility = Library.Visibility = Visibility.Collapsed;
        Swt.Visibility = Visibility.Visible;
        Swt.Begin(passage, _store, Reviewer, TimeProvider.System);
    }

    private void ShowReader(Passage p, bool preview)
    {
        Library.Visibility = Visibility.Collapsed;
        Reader.Visibility = Visibility.Visible;
        Preview.Visibility = preview ? Visibility.Visible : Visibility.Collapsed;
        Notebook.Visibility = preview ? Visibility.Collapsed : Visibility.Visible;
        Meta.Text = $"{(preview ? "AI preview   /   " : "")}{p.Topic}   /   {p.Level}   /   {p.WordCount} words";
        Heading.Text = p.Title;
        Body.Text = p.Text;
        Phrases.Text = string.Join("   ·   ", p.Collocations);
        Heading.BringIntoView();
    }

    public void Open(Passage p)
    {
        _current = p;
        ShowReader(p, false);
        _reading = History(p).FirstOrDefault(a => a.Mode == "read") ??
            new Attempt(Guid.NewGuid(),p.Id,p.Revision,"read",DateTimeOffset.UtcNow,null,"",[],"",null,false);
        Notes.Text = _reading.Notes;
        Message.Text = "";
        SaveReading();
    }

    private void StartPractice(object sender, RoutedEventArgs e)
    {
        if (_current == null || !SaveReading()) return;
        if (!TryStore(() => _history = _store.Attempts())) return;
        Message.Text = "";
        Reader.Visibility = Visibility.Collapsed;
        Practice.Visibility = Visibility.Visible;
        Practice.Begin(_current, History(_current), _store);
    }

    private void FinishPractice(object? sender, EventArgs e)
    {
        Practice.Visibility = Visibility.Collapsed;
        Reader.Visibility = Visibility.Visible;
        PracticeButton.BringIntoView();
    }

    private bool SaveReading()
    {
        if (_reading == null) return true;
        var updated = _reading with { Notes = Notes.Text, StartedUtc = DateTimeOffset.UtcNow };
        if (!TryStore(() => _store.Save(updated))) return false;
        _reading = updated;
        return true;
    }

    private void SaveNotes(object sender, RoutedEventArgs e)
    {
        if (SaveReading()) Message.Text = "Notes saved on this device.";
    }

    private void OpenGuide(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "topic-library.html");
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Message.Text = "Could not open topic-library.html. Check your browser settings.";
        }
    }

    private void Create(object sender, RoutedEventArgs e)
    {
        Message.Text = "";
        Library.Visibility = Visibility.Collapsed;
        Generator.Visibility = Visibility.Visible;
        Subject.Text = Topic.SelectedIndex > 0 ? (string)Topic.SelectedItem : "Education";
        Difficulty.SelectedIndex = Math.Max(0, Level.SelectedIndex - 1);
        UpdateProvider();
    }

    private void UpdateProvider()
    {
        Generate.IsEnabled = Author?.Available == true;
        Disclosure.Text = Generate.IsEnabled
            ? $"Generate sends only the topic and level to {Author!.Provider}. Review the result before saving."
            : "Configure a provider in AI settings to generate passages. The library works offline.";
    }

    private void CancelGeneration()
    {
        _request?.Cancel();
        _request = null;
        Difficulty.IsEnabled = Subject.IsEnabled = true;
        if (_reading == null && _preview == null) Message.Text = "";
    }

    private async void GenerateClick(object sender, RoutedEventArgs e)
    {
        var topic = Subject.Text.Trim();
        if (Author == null || topic.Length == 0) { Message.Text = "Enter a topic."; return; }
        using var request = new CancellationTokenSource();
        _request = request;
        _preview = null;
        Reader.Visibility = Visibility.Collapsed;
        Difficulty.IsEnabled = Subject.IsEnabled = Generate.IsEnabled = false;
        Message.Text = "Generating passage…";
        try
        {
            var p = await Author.GenerateAsync(topic, (string)Difficulty.SelectedItem, request.Token);
            if (_request != request) return;
            _preview = p;
            Message.Text = "";
            ShowReader(p, true);
            Key.Text = string.Join("\n", p.Sentences.Select(s => $"{s.Id} · {s.Role}   {s.Text}"))
                + "\n\n" + string.Join("\n", p.Ideas.Select(i => $"{i.SentenceId} · {i.Meaning} ({string.Join(", ", i.Aliases)})"))
                + $"\n\nModel answer\n{p.ModelAnswer}";
        }
        catch (Exception) when (_request != request) { }
        catch (Exception) { Message.Text = "Could not generate a valid passage. Check the provider and try again."; }
        finally
        {
            if (_request == request)
            {
                _request = null;
                Difficulty.IsEnabled = Subject.IsEnabled = true;
                UpdateProvider();
            }
        }
    }

    private void SavePreview(object sender, RoutedEventArgs e)
    {
        if (_preview is not { } p || !TryStore(() => _store.Save(p))) return;
        Generator.Visibility = Visibility.Collapsed;
        _preview = null;
        Clear(sender,e);
        Open(p);
    }

    private void Back(object sender, RoutedEventArgs e)
    {
        if (!SaveReading()) return;
        CancelGeneration();
        _preview = null;
        _reading = null;
        Reader.Visibility = Generator.Visibility = Visibility.Collapsed;
        Library.Visibility = Visibility.Visible;

        Reload();
    }
}
