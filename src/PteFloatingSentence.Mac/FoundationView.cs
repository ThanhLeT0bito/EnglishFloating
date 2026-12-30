using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PteFloatingSentence.Core.Pte;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;
using static PteFloatingSentence.Mac.SettingsUi;

namespace PteFloatingSentence.Mac;

/// <summary>The five offline reading exercises on one passage. Drafts save themselves shortly after each edit.</summary>
public sealed class FoundationView : UserControl, IScrollsToTop
{
    private static readonly string[] Names = ["Main ideas", "Keywords", "Notes", "Paraphrase", "Combine"];
    private static readonly string[] Connectors =
        ["Choose a connection", "Cause  ·  because", "Result  ·  so", "Contrast  ·  although", "Addition  ·  and"];
    private static readonly string[] RoleOptions = ["—", "Main", "Support", "Example"];

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly Dictionary<string, ComboBox> _labels = [];
    private readonly TextBlock _title = Copy("", 13, Sky, true);
    private readonly WrapPanel _steps = Flow();
    private readonly TextBlock _instruction = Copy("", 16, Primary, true);
    private readonly CheckBox _showText = new() { Content = "Show passage" };
    private readonly TextBlock _source = Copy("", 14);
    private readonly StackPanel _labelRows = Column();
    private readonly StackPanel _combine = Column();
    private readonly TextBlock _previous = Copy("", 13, Subtle);
    private readonly StackPanel _orderRows = new() { Spacing = 2 };
    private readonly Button _up, _down, _check, _retry, _next, _save;
    private readonly ComboBox _linker = new() { Width = 230, ItemsSource = Connectors };
    private readonly TextBox _answer = new() { Name = "FoundationAnswer", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 82, MaxHeight = 190, FontSize = 14, VerticalContentAlignment = VerticalAlignment.Top };
    private readonly TextBlock _notice = Copy("", 12, Warning);
    private readonly TextBlock _feedback = Copy("", 13, Success);
    private readonly StackPanel _reflection = Column();
    private readonly CheckBox _meaning = new() { Content = "Meaning preserved" };
    private readonly CheckBox _subject = new() { Content = "Clear subject" };
    private readonly CheckBox _connection = new() { Content = "Ideas connected" };

    private Passage _passage = null!;
    private FoundationSession _session = null!;
    private PteStore _store = null!;
    private Attempt? _attempt;
    private string[] _order = [];
    private int _selected;
    private bool _rendering;
    private bool _dirty;

    public event Action? Finished;
    public event Action? ScrollToTopRequested;

    public FoundationView()
    {
        _up = Command("Move up", () => Move(-1));
        _down = Command("Move down", () => Move(1));
        _check = Command("Check", Submit, "");
        _retry = Command("Try again", Restart, "");
        _next = Command("", Advance);
        _save = Command("Save draft", () => Persist(Capture()));
        _source.LineHeight = 23;
        _feedback.LineHeight = 21;
        AutomationProperties.SetName(_linker, "Relationship and connector");
        foreach (var block in new[] { _notice, _feedback, _previous }) HideWhenEmpty(block);
        _combine.Children.Add(_previous);
        _combine.Children.Add(Copy("Arrange your ideas", 13, Sky, true));
        _combine.Children.Add(_orderRows);
        _combine.Children.Add(Flow(_up, _down, _linker));
        _reflection.Children.Add(Copy("Self-review  ·  your own assessment", 13, Sky, true));
        _reflection.Children.Add(Flow(_meaning, _subject, _connection));
        var card = Column(_instruction, _showText, _source, _labelRows, _combine, _answer, _notice,
            Flow(_check, _retry, _next, _save), _feedback, _reflection);
        card.Spacing = 11;
        var root = Column(Pair(_title, Command("Back to passage", Leave)), _steps, PanelCard(card));
        root.Spacing = 12;
        Content = root;

        _timer.Tick += (_, _) => Flush();
        _showText.IsCheckedChanged += (_, _) => ToggleSource();
        _linker.SelectionChanged += (_, _) => Edited();
        OnText(_answer, Edited);
        foreach (var box in new[] { _meaning, _subject, _connection }) box.IsCheckedChanged += (_, _) => Edited();
    }

    public void Begin(Passage passage, IEnumerable<Attempt> history, PteStore store)
    {
        _passage = passage;
        _store = store;
        _session = new FoundationSession(passage, history);
        Present(_session.Draft(_session.ResumeMode));
    }

    private bool Checked => _attempt?.SubmittedUtc != null;
    private string Mode => _attempt?.Mode ?? "";

    private void Present(Attempt attempt)
    {
        _rendering = true;
        _attempt = attempt;
        _dirty = false;
        _notice.Text = "";
        var count = FoundationSession.Modes.Count(m => _session.Latest(m)?.SubmittedUtc != null);
        _title.Text = $"{_passage.Title}   ·   Foundation Skills   ·   {count}/5 checked";
        _steps.Children.Clear();
        for (var i = 0; i < FoundationSession.Modes.Count; i++)
        {
            var step = FoundationSession.Modes[i];
            var marker = _session.Latest(step)?.SubmittedUtc != null ? "✓" : (i + 1).ToString();
            _steps.Children.Add(Command($"{marker}  {Names[i]}", () => { if (Flush()) Present(_session.Draft(step)); },
                step == Mode ? "" : "secondary"));
        }
        _instruction.Text = Mode switch
        {
            "main" => "Label the main idea, supporting points and examples.",
            "keywords" => "Recall key phrases. Separate them with commas or line breaks.",
            "notes" => "Capture the main idea and supporting points in short notes.",
            "paraphrase" => "Rewrite the main sentence in your own words. Keep its meaning.",
            _ => "Join the ideas into one sentence. Choose a link that fits their relationship."
        };
        _showText.IsVisible = Mode is "notes" or "keywords";
        _showText.IsChecked = Mode == "notes";
        _source.Text = Mode == "paraphrase" ? FoundationFeedback.MainIdea(_passage).Text : _passage.Text;
        ToggleSource();
        RenderLabels(attempt);
        _combine.IsVisible = Mode == "combine";
        if (Mode == "combine")
        {
            var notes = _session.Latest("notes")?.Notes;
            var rewrite = _session.Latest("paraphrase")?.Answer;
            _previous.Text = string.Join("\n", new[]
            {
                string.IsNullOrWhiteSpace(notes) ? null : $"Your notes   ·   {notes}",
                string.IsNullOrWhiteSpace(rewrite) ? null : $"Your paraphrase   ·   {rewrite}"
            }.Where(line => line != null));
            _order = attempt.SelectedIds.Length > 0 ? [.. attempt.SelectedIds] : _session.IdeaOrder();
            _selected = 0;
            RenderOrder();
            _linker.SelectedIndex = Math.Max(0, Array.IndexOf(Connectors, attempt.Connector));
            _linker.IsEnabled = !Checked;
        }
        _answer.IsVisible = Mode != "main";
        _answer.IsReadOnly = Checked;
        _answer.Text = Mode == "notes" ? attempt.Notes : attempt.Answer;
        AutomationProperties.SetName(_answer, _instruction.Text);
        _check.IsVisible = _save.IsVisible = !Checked;
        _retry.IsVisible = Checked;
        _next.Content = Mode == "combine" ? (Checked ? "Finish" : "Save and exit") : Checked ? "Next" : "Skip for now";
        _feedback.Text = Checked ? FoundationFeedback.Describe(_passage, attempt) : "";
        _reflection.IsVisible = Checked && Mode is "notes" or "paraphrase" or "combine";
        _meaning.IsChecked = attempt.SelfChecks.Contains("meaning");
        _subject.IsChecked = attempt.SelfChecks.Contains("subject");
        _connection.IsChecked = attempt.SelfChecks.Contains("connection");
        _rendering = false;
        ScrollToTopRequested?.Invoke();
    }

    private void ToggleSource() => _source.IsVisible = Mode == "paraphrase" || (Mode is "notes" or "keywords" && _showText.IsChecked == true);

    private void RenderLabels(Attempt attempt)
    {
        _labelRows.Children.Clear();
        _labels.Clear();
        _labelRows.IsVisible = Mode == "main";
        if (Mode != "main") return;
        foreach (var sentence in _passage.Sentences)
        {
            var box = new ComboBox
            {
                Width = 116, ItemsSource = RoleOptions, IsEnabled = !Checked, VerticalAlignment = VerticalAlignment.Top,
                SelectedItem = RoleOptions.FirstOrDefault(role => attempt.SelectedIds.Contains($"{sentence.Id}:{role}")) ?? RoleOptions[0]
            };
            AutomationProperties.SetName(box, $"{sentence.Id} {sentence.Text}");
            box.SelectionChanged += (_, _) => Edited();
            _labels.Add(sentence.Id, box);
            _labelRows.Children.Add(Pair(box, Copy($"{sentence.Id}   {sentence.Text}"), "Auto,*"));
        }
    }

    private void RenderOrder()
    {
        _orderRows.Children.Clear();
        for (var i = 0; i < _order.Length; i++)
        {
            var index = i;
            var meanings = _passage.Ideas.Where(x => x.SentenceId == _order[index]).Select(x => x.Meaning);
            var row = new RadioButton
            {
                GroupName = "foundation-order", IsChecked = i == _selected,
                Content = Copy($"{i + 1}.  {string.Join(" · ", meanings)}")
            };
            row.IsCheckedChanged += (_, _) =>
            {
                if (row.IsChecked != true) return;
                _selected = index;
                UpdateMoves();
            };
            _orderRows.Children.Add(row);
        }
        UpdateMoves();
    }

    private void UpdateMoves()
    {
        _up.IsEnabled = !Checked && _selected > 0;
        _down.IsEnabled = !Checked && _selected + 1 < _order.Length;
    }

    private void Move(int direction)
    {
        var target = _selected + direction;
        (_order[target], _order[_selected]) = (_order[_selected], _order[target]);
        _selected = target;
        RenderOrder();
        Edited();
    }

    private void Edited()
    {
        if (_rendering || _attempt == null) return;
        _dirty = true;
        _notice.Text = "";
        _timer.Stop();
        _timer.Start();
    }

    private Attempt Capture()
    {
        var attempt = _attempt!;
        if (Checked)
        {
            var checks = new List<string>();
            if (_meaning.IsChecked == true) checks.Add("meaning");
            if (_subject.IsChecked == true) checks.Add("subject");
            if (_connection.IsChecked == true) checks.Add("connection");
            return attempt with { SelfChecks = checks.ToArray() };
        }
        var text = _answer.Text ?? "";
        return attempt with
        {
            Answer = Mode == "notes" ? "" : text,
            Notes = Mode == "notes" ? text : "",
            SelectedIds = Mode switch
            {
                "main" => _labels.Where(kv => kv.Value.SelectedIndex > 0).Select(kv => $"{kv.Key}:{kv.Value.SelectedItem}").ToArray(),
                "combine" => _order.ToArray(),
                _ => []
            },
            Connector = Mode == "combine" && _linker.SelectedIndex > 0 ? (string)_linker.SelectedItem! : "",
            UpdatedUtc = DateTimeOffset.UtcNow
        };
    }

    /// <summary>Saves unsaved edits. False when they could not be written; they stay on screen.</summary>
    public bool Flush()
    {
        _timer.Stop();
        return !_dirty || Persist(Capture());
    }

    private bool Persist(Attempt updated)
    {
        _timer.Stop();
        try
        {
            if (Checked) _store.SaveSelfChecks(updated.Id, updated.SelfChecks);
            else _store.Save(updated);
            _attempt = updated;
            _session.Remember(updated);
            _dirty = false;
            _notice.Text = "Saved on this device.";
            return true;
        }
        catch (Exception ex) when (PteSkillsPage.IsStorageError(ex))
        {
            _notice.Text = "Could not save. Your work is still here. Check storage and try again.";
            return false;
        }
    }

    private void Submit()
    {
        var current = Capture();
        if (Mode == "main" ? current.SelectedIds.Length == 0 : string.IsNullOrWhiteSpace(_answer.Text))
        {
            _notice.Text = "Add your response first, or skip this step.";
            return;
        }
        if (!Persist(current with { SubmittedUtc = DateTimeOffset.UtcNow })) return;
        Present(_attempt!);
        Dispatcher.UIThread.Post(_feedback.BringIntoView, DispatcherPriority.Background);
    }

    private void Restart()
    {
        if (!Flush()) return;
        Present(_session.Retry(Mode));
        Persist(Capture());
    }

    private void Leave()
    {
        if (Flush()) Finished?.Invoke();
    }

    private void Advance()
    {
        if (Mode == "combine") Leave();
        else if (Flush()) Present(_session.Draft(_session.Next(Mode)));
    }
}
