using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PteFloatingSentence.Core.Pte;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;
using static PteFloatingSentence.Mac.SettingsUi;

namespace PteFloatingSentence.Mac;

/// <summary>The PTE topic library and the exercises that start from a passage: Foundation, SWT and Retell Lecture.</summary>
public sealed class PteSkillsPage : UserControl
{
    private enum Picker { Library, Swt, Retell }
    private static readonly string[] Levels = ["B1", "B2", "C1"];

    private readonly PteStore _store;
    private readonly AiPteAuthor? _author;
    private readonly AiSwtReviewer? _reviewer;
    private readonly TimeProvider _clock;
    private readonly ScrollViewer _scroll = new() { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };

    private readonly TextBlock _message = Copy("", 13, Warning);
    private readonly FoundationView _foundation = new() { IsVisible = false };
    private readonly SwtView _swt = new() { IsVisible = false };
    private readonly RetellView _retell;

    private readonly StackPanel _library = Column();
    private readonly ComboBox _topic = new() { Width = 176 };
    private readonly ComboBox _level = new() { Width = 116 };
    private readonly Button _libraryTab, _swtTab, _retellTab, _create;
    private readonly TextBlock _progress = Hint("");
    private readonly StackPanel _rows = new() { Spacing = 8 };

    private readonly Border _generator;
    private readonly TextBox _subject = new() { Width = 200, MaxLength = 80 };
    private readonly ComboBox _difficulty = new() { Width = 90, ItemsSource = Levels };
    private readonly TextBlock _disclosure = Hint("");
    private readonly Button _generate;

    private readonly Border _reader;
    private readonly TextBlock _meta = Copy("", 12, Sky);
    private readonly TextBlock _heading = Copy("", 21, Primary, true);
    private readonly TextBlock _body = Copy("", 15);
    private readonly TextBlock _phrases = Copy("", 13, Success);
    private readonly StackPanel _preview = Column();
    private readonly TextBlock _key = Copy("", 13);
    private readonly StackPanel _notebook = Column();
    private readonly TextBox _notes = new() { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 80, MaxHeight = 180, VerticalContentAlignment = VerticalAlignment.Top };

    private Passage[] _items = [];
    private Attempt[] _history = [];
    private Passage? _draft;
    private Passage? _current;
    private Attempt? _reading;
    private CancellationTokenSource? _request;
    private Picker _picker;
    private bool _loading;
    private bool _active;

    /// <summary>The learner's language for AI feedback, read when it is asked for.</summary>
    public Func<string>? NativeLanguage { get => _swt.NativeLanguage; set => _swt.NativeLanguage = value; }

    public PteSkillsPage(PteStore store, AiPteAuthor? author = null, AiSwtReviewer? reviewer = null, RetellView? retell = null, TimeProvider? clock = null)
    {
        _store = store;
        _author = author;
        _reviewer = reviewer;
        _clock = clock ?? TimeProvider.System;
        _retell = retell ?? new RetellView();
        _retell.IsVisible = false;
        AutomationProperties.SetName(_topic, "Topic");
        AutomationProperties.SetName(_level, "Level");
        AutomationProperties.SetName(_notes, "My notes");
        AutomationProperties.SetName(_subject, "New topic");
        AutomationProperties.SetName(_difficulty, "New level");
        _body.LineHeight = 25;

        _libraryTab = Command("Topic Library", () => SetPicker(Picker.Library));
        _swtTab = Command("Practice SWT", () => SetPicker(Picker.Swt));
        _retellTab = Command("Retell Lecture", () => SetPicker(Picker.Retell));
        _create = Command("+ AI passage", Create, "");
        _loading = true;
        _level.ItemsSource = Levels.Prepend("All levels").ToArray();
        _level.SelectedIndex = 0;
        _loading = false;
        _topic.SelectionChanged += (_, _) => { if (!_loading) Render(); };
        _level.SelectionChanged += (_, _) => { if (!_loading) Render(); };
        _library.Spacing = 12;
        _library.Children.Add(Pair(Flow(_libraryTab, _swtTab, _retellTab), Command("Guide · EN / VI", OpenGuide)));
        _library.Children.Add(Pair(Flow(_topic, _level, Command("Clear filters", ClearFilters)), _create));
        _library.Children.Add(_progress);
        _library.Children.Add(_rows);

        _generate = Command("Generate", () => _ = GenerateAsync(), "");
        _generator = PanelCard(Column(Heading("Create an AI passage"), _disclosure,
            Flow(_subject, _difficulty, _generate, Command("Discard", BackToLibrary))));
        _generator.IsVisible = false;

        _preview.Children.Add(_key);
        _preview.Children.Add(Left(Command("Save passage", SavePreview, "")));
        _notebook.Children.Add(Heading("My notes"));
        _notebook.Children.Add(_notes);
        _notebook.Children.Add(Flow(Command("Foundation Skills", StartFoundation, ""),
            Command("Practice SWT", () => { if (_current != null && SaveReading()) OpenSwt(_current); }, ""),
            Command("Retell Lecture", () => { if (_current != null && SaveReading()) OpenRetell(_current); }, ""),
            Command("Save notes", () => { if (SaveReading()) _message.Text = "Notes saved on this device."; }),
            Command("Back to library", BackToLibrary)));
        _reader = PanelCard(Column(_meta, _heading, _body, _phrases, _preview, _notebook));
        _reader.IsVisible = false;

        _message.Name = "PteMessage";
        HideWhenEmpty(_message);
        var root = Column(_message, _foundation, _swt, _retell, _library, _generator, _reader);
        root.Spacing = 12;
        _scroll.Content = root;
        Content = _scroll;

        _foundation.Finished += () => Show(_reader);
        _swt.BackRequested += () => SetPicker(Picker.Swt);
        _swt.UnseenRequested += topic =>
        {
            Reload();
            var next = PteLibrary.Filter(_items, topic, null).FirstOrDefault(p => History(p).Length == 0);
            if (next != null) OpenSwt(next);
            else _message.Text = "No unseen passages in this topic. Go back and choose another topic.";
        };
        _retell.BackRequested += () => SetPicker(Picker.Retell);
        foreach (var view in new IScrollsToTop[] { _foundation, _swt, _retell })
            view.ScrollToTopRequested += () => _scroll.Offset = default;
        SetPicker(Picker.Library);
        AttachedToVisualTree += (_, _) => Resume();
        DetachedFromVisualTree += (_, _) => Suspend();
    }

    /// <summary>Stops timers, sound and the microphone and saves drafts: the page or its window is no longer visible.</summary>
    public void Suspend()
    {
        if (!_active) return;
        _active = false;
        CancelGeneration();
        _retell.Suspend();
        if (_foundation.IsVisible) _foundation.Flush();
        if (_swt.IsVisible) _swt.Suspend();
        if (_reading != null && (_notes.Text ?? "") != _reading.Notes) SaveReading();
    }

    public void Resume()
    {
        if (_active) return;
        _active = true;
        if (_swt.IsVisible) _swt.Resume();
        else if (_library.IsVisible) Reload();
        else if (_generator.IsVisible) UpdateProvider();
    }

    /// <summary>Opens the SWT passage list, unless an SWT attempt is already open.</summary>
    public void OpenSwtLibrary()
    {
        if (_swt.IsVisible) return;
        _retell.Suspend();
        if (_foundation.IsVisible && !_foundation.Flush()) return;
        if (_reading != null && !SaveReading()) return;
        if (_generator.IsVisible)
        {
            _message.Text = "Save or discard the AI preview before opening SWT.";
            return;
        }
        _reading = null;
        ClearFilters();
        SetPicker(Picker.Swt);
    }

    private void Show(params Control[] visible)
    {
        foreach (var view in new Control[] { _foundation, _swt, _retell, _library, _generator, _reader })
            view.IsVisible = visible.Contains(view);
        _scroll.Offset = default;
    }

    private void SetPicker(Picker picker)
    {
        _picker = picker;
        foreach (var (tab, value) in new[] { (_libraryTab, Picker.Library), (_swtTab, Picker.Swt), (_retellTab, Picker.Retell) })
            tab.Classes.Set("secondary", value != picker);
        _create.IsVisible = picker == Picker.Library;
        Show(_library);
        Reload();
    }

    private void Reload()
    {
        var selected = _topic.SelectedItem as string;
        _store.Warnings.Clear();
        _items = Catalog.Seeds.ToArray();
        _history = [];
        TryStore(() =>
        {
            _items = [.. Catalog.Seeds, .. _store.Passages()];
            _history = _store.RecoverExpired(_clock);
            _message.Text = string.Join(" ", _store.Warnings.Distinct());
        });
        var topics = _items.Select(p => p.Topic).Distinct().Order().Prepend("All topics").ToList();
        _loading = true;
        _topic.ItemsSource = topics;
        _topic.SelectedIndex = Math.Max(0, topics.IndexOf(selected ?? ""));
        _loading = false;
        Render();
    }

    private bool TryStore(Action action)
    {
        try { action(); return true; }
        catch (Exception ex) when (IsStorageError(ex))
        {
            _message.Text = "Could not access local files. Check permissions and try again. " + ex.Message;
            return false;
        }
    }

    internal static bool IsStorageError(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException;

    private void ClearFilters()
    {
        _loading = true;
        _topic.SelectedIndex = _level.SelectedIndex = 0;
        _loading = false;
        Render();
    }

    private Attempt[] History(Passage p) => _history.Where(a => a.PassageId == p.Id && a.Revision == p.Revision).ToArray();

    private void Render()
    {
        var filtered = PteLibrary.Filter(_items, _topic.SelectedIndex > 0 ? _topic.SelectedItem as string : null,
            _level.SelectedIndex > 0 ? _level.SelectedItem as string : null);
        var seen = filtered.Count(p => History(p).Length > 0);
        _progress.Text = filtered.Length == 0 ? "No passages found. Try clearing the filters." : _picker switch
        {
            Picker.Swt => $"Summarize Written Text   ·   Choose a passage   ·   {filtered.Count(p => History(p).Any(a => a.Mode is "guided" or "timed" && a.SubmittedUtc != null))}/{filtered.Length} submitted",
            Picker.Retell => $"Retell Lecture   ·   Choose a title to listen   ·   {filtered.Length - seen} unseen",
            _ => $"{seen} of {filtered.Length} seen   ·   Foundation practice on {filtered.Count(p => History(p).Any(a => a.SubmittedUtc != null && FoundationSession.Modes.Contains(a.Mode)))} passages"
        };
        _rows.Children.Clear();
        foreach (var passage in filtered) _rows.Children.Add(Row(passage));
    }

    private Button Row(Passage p)
    {
        var history = History(p);
        var last = history.MaxBy(a => a.StartedUtc);
        var status = PteLibrary.Status(history);
        var meta = $"{(Guid.TryParse(p.Id, out _) ? "AI   ·   " : "")}{p.Topic}   ·   {p.Level}   ·   {p.WordCount} words"
            + (last == null ? "" : $"   ·   {last.StartedUtc.ToLocalTime():g}");
        var text = Column(Copy(p.Title, 14, Primary, true), Hint(meta));
        text.Spacing = 3;
        var row = Command("", () =>
        {
            if (_picker == Picker.Retell) OpenRetell(p);
            else if (_picker == Picker.Swt) OpenSwt(p);
            else Open(p);
        });
        row.Content = Pair(text, Copy(status, 12, status is "New" ? Subtle : status is "In progress" ? Warning : Success, true));
        row.Tag = p.Id;
        row.Padding = new Thickness(14, 10);
        row.HorizontalAlignment = HorizontalAlignment.Stretch;
        row.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        AutomationProperties.SetName(row, $"{p.Title}, {status}");
        return row;
    }

    private void OpenRetell(Passage passage)
    {
        _message.Text = "";
        _reading = null;
        Show(_retell);
        _retell.Begin(passage, _store);
    }

    private void OpenSwt(Passage passage)
    {
        _message.Text = "";
        _reading = null;
        Show(_swt);
        _swt.Begin(passage, _store, _reviewer, _clock);
    }

    private void ShowReader(Passage p, bool preview)
    {
        if (preview) Show(_generator, _reader);
        else Show(_reader);
        _preview.IsVisible = preview;
        _notebook.IsVisible = !preview;
        _meta.Text = $"{(preview ? "AI preview   ·   " : "")}{p.Topic}   ·   {p.Level}   ·   {p.WordCount} words";
        _heading.Text = p.Title;
        _body.Text = p.Text;
        _phrases.Text = string.Join("   ·   ", p.Collocations);
    }

    public void Open(Passage p)
    {
        _current = p;
        ShowReader(p, false);
        _reading = History(p).FirstOrDefault(a => a.Mode == "read") ??
            new Attempt(Guid.NewGuid(), p.Id, p.Revision, "read", _clock.GetUtcNow(), null, "", [], "", null, false);
        _notes.Text = _reading.Notes;
        _message.Text = "";
        SaveReading();
    }

    private void StartFoundation()
    {
        if (_current == null || !SaveReading() || !TryStore(() => _history = _store.Attempts())) return;
        _message.Text = "";
        Show(_foundation);
        _foundation.Begin(_current, History(_current), _store);
    }

    private bool SaveReading()
    {
        if (_reading == null) return true;
        var updated = _reading with { Notes = _notes.Text ?? "", StartedUtc = _clock.GetUtcNow() };
        if (!TryStore(() => _store.Save(updated))) return false;
        _reading = updated;
        return true;
    }

    private void OpenGuide()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "topic-library.html");
            if (!File.Exists(path)) throw new FileNotFoundException("Missing guide.", path);
            using var _ = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("/usr/bin/open") { ArgumentList = { path } });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            _message.Text = "Could not open topic-library.html. Check your browser settings.";
        }
    }

    private void Create()
    {
        _message.Text = "";
        Show(_generator);
        _subject.Text = _topic.SelectedIndex > 0 ? (string)_topic.SelectedItem! : "Education";
        _difficulty.SelectedIndex = Math.Max(0, _level.SelectedIndex - 1);
        UpdateProvider();
    }

    private void UpdateProvider()
    {
        _generate.IsEnabled = _request == null && _author?.Available == true;
        _disclosure.Text = _author?.Available == true
            ? $"Generate sends only the topic and level to {_author.Provider}. Review the result before saving."
            : "Configure a provider in AI settings to generate passages. The library works offline.";
    }

    private void CancelGeneration()
    {
        if (_request != null) _message.Text = "";
        _request?.Cancel();
        _request = null;
        _difficulty.IsEnabled = _subject.IsEnabled = true;
    }

    private async Task GenerateAsync()
    {
        var topic = _subject.Text?.Trim() ?? "";
        if (_author == null || topic.Length == 0) { _message.Text = "Enter a topic."; return; }
        using var request = new CancellationTokenSource();
        _request = request;
        _draft = null;
        Show(_generator);
        _difficulty.IsEnabled = _subject.IsEnabled = _generate.IsEnabled = false;
        _message.Text = "Generating passage…";
        try
        {
            var p = await _author.GenerateAsync(topic, (string)_difficulty.SelectedItem!, request.Token);
            if (_request != request) return;
            _draft = p;
            _message.Text = "";
            _key.Text = string.Join("\n", p.Sentences.Select(s => $"{s.Id} · {s.Role}   {s.Text}"))
                + "\n\n" + string.Join("\n", p.Ideas.Select(i => $"{i.SentenceId} · {i.Meaning} ({string.Join(", ", i.Aliases)})"))
                + $"\n\nModel answer\n{p.ModelAnswer}";
            ShowReader(p, true);
        }
        catch (Exception)
        {
            if (_request == request) _message.Text = "Could not generate a valid passage. Check the provider and try again.";
        }
        finally
        {
            if (_request == request)
            {
                _request = null;
                _difficulty.IsEnabled = _subject.IsEnabled = true;
                UpdateProvider();
            }
        }
    }

    private void SavePreview()
    {
        if (_draft is not { } p || !TryStore(() => _store.Save(p))) return;
        _draft = null;
        Reload();
        ClearFilters();
        Open(p);
    }

    private void BackToLibrary()
    {
        if (!SaveReading()) return;
        CancelGeneration();
        _draft = null;
        _reading = null;
        Show(_library);
        Reload();
    }
}

/// <summary>An exercise that replaces its content and wants the page scrolled back to its start.</summary>
internal interface IScrollsToTop
{
    event Action? ScrollToTopRequested;
}
