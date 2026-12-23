using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using PteFloatingSentence.Core.Pte;
using PteFloatingSentence.Windows.Infrastructure;
using Button = System.Windows.Controls.Button;
using ComboBox = System.Windows.Controls.ComboBox;
using RadioButton = System.Windows.Controls.RadioButton;
using UserControl = System.Windows.Controls.UserControl;

namespace PteFloatingSentence.Windows;

public partial class FoundationPage : UserControl
{
    private static readonly string[] Names = ["Main ideas", "Keywords", "Notes", "Paraphrase", "Combine"];
    private static readonly string[] Connectors =
        ["Choose a connection", "Cause  ·  because", "Result  ·  so", "Contrast  ·  although", "Addition  ·  and"];
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly Dictionary<string, ComboBox> _labels = [];
    private Passage _passage = null!;
    private FoundationSession _session = null!;
    private PteStore _store = null!;
    private Attempt _attempt = null!;
    private string[] _order = [];
    private int _selected;
    private bool _rendering;
    private bool _dirty;
    public event EventHandler? Finished;

    public FoundationPage()
    {
        InitializeComponent();
        Linker.ItemsSource = Connectors;
        _timer.Tick += (_, _) => Flush();
        foreach (var box in new[] { Meaning, Subject, Connection })
        {
            box.Checked += Edited;
            box.Unchecked += Edited;
        }
        Unloaded += (_, _) => Flush();
    }

    public void Begin(Passage passage, IEnumerable<Attempt> history, PteStore store)
    {
        _passage = passage;
        _store = store;
        _session = new FoundationSession(passage, history);
        Present(_session.Draft(_session.ResumeMode));
    }

    private static Visibility Show(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;
    private bool Checked => _attempt.SubmittedUtc != null;
    private string Mode => _attempt.Mode;
    private Sentence MainIdea => FoundationFeedback.MainIdea(_passage);

    private void Present(Attempt attempt)
    {
        _rendering = true;
        _attempt = attempt;
        _dirty = false;
        Notice.Text = "";
        var count = FoundationSession.Modes.Count(m => _session.Latest(m)?.SubmittedUtc != null);
        TitleLine.Text = $"{_passage.Title}   /   Foundation Skills   ·   {count}/5 checked";
        Steps.Children.Clear();
        for (int i = 0; i < FoundationSession.Modes.Count; i++)
        {
            var step = FoundationSession.Modes[i];
            var marker = _session.Latest(step)?.SubmittedUtc != null ? "✓" : (i + 1).ToString();
            var button = new Button { Content = $"{marker}  {Names[i]}", Margin = new Thickness(0,0,6,5) };
            if (step != Mode) button.Style = (Style)FindResource("SecondaryButton");
            button.Click += (_, _) => { if (Flush()) Present(_session.Draft(step)); };
            Steps.Children.Add(button);
        }

        Instruction.Text = Mode switch
        {
            "main" => "Label the main idea, supporting points and examples.",
            "keywords" => "Recall key phrases. Separate them with commas or line breaks.",
            "notes" => "Capture the main idea and supporting points in short notes.",
            "paraphrase" => "Rewrite the main sentence in your own words. Keep its meaning.",
            _ => "Join the ideas into one sentence. Choose a link that fits their relationship."
        };
        ShowText.Visibility = Show(Mode is "notes" or "keywords");
        ShowText.IsChecked = Mode == "notes";
        SourceText.Text = Mode == "paraphrase" ? MainIdea.Text : _passage.Text;
        ToggleSource(null, null);
        RenderLabels();
        CombinePanel.Visibility = Show(Mode == "combine");
        if (Mode == "combine")
        {
            var notes = _session.Latest("notes")?.Notes;
            var rewrite = _session.Latest("paraphrase")?.Answer;
            PreviousWork.Text = string.Join("\n", new[]
            {
                string.IsNullOrWhiteSpace(notes) ? null : $"Your notes   ·   {notes}",
                string.IsNullOrWhiteSpace(rewrite) ? null : $"Your paraphrase   ·   {rewrite}"
            }.Where(x => x != null));
            _order = attempt.SelectedIds.Length > 0 ? [..attempt.SelectedIds] : _session.IdeaOrder();
            _selected = 0;
            RenderOrder();
            Linker.SelectedIndex = Math.Max(0, Array.IndexOf(Connectors, attempt.Connector));
            Linker.IsEnabled = !Checked;
        }

        Answer.Visibility = Show(Mode != "main");
        Answer.IsReadOnly = Checked;
        Answer.Text = Mode == "notes" ? attempt.Notes : attempt.Answer;
        AutomationProperties.SetName(Answer, Instruction.Text);
        Check.Visibility = Save.Visibility = Show(!Checked);
        Retry.Visibility = Show(Checked);
        Next.Content = Mode == "combine" ? (Checked ? "Finish" : "Save and exit") : Checked ? "Next" : "Skip for now";
        Feedback.Text = Checked ? FoundationFeedback.Describe(_passage, attempt) : "";
        Reflection.Visibility = Show(Checked && Mode is "notes" or "paraphrase" or "combine");
        Meaning.IsChecked = attempt.SelfChecks.Contains("meaning");
        Subject.IsChecked = attempt.SelfChecks.Contains("subject");
        Connection.IsChecked = attempt.SelfChecks.Contains("connection");
        _rendering = false;
        TitleLine.BringIntoView();
    }

    private void ToggleSource(object? sender, RoutedEventArgs? e)
    {
        if (_attempt != null)
            SourceText.Visibility = Show(Mode == "paraphrase" || ShowText.IsChecked == true);
    }

    private void RenderLabels()
    {
        Labels.Children.Clear();
        _labels.Clear();
        if (Mode != "main") return;
        foreach (var s in _passage.Sentences)
        {
            var row = new DockPanel { Margin = new Thickness(0,10,0,0) };
            var options = new[] { "—", "Main", "Support", "Example" };
            var box = new ComboBox
            {
                Width = 110, ItemsSource = options, IsEnabled = !Checked,
                VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0,0,10,0),
                SelectedItem = options.FirstOrDefault(role => _attempt.SelectedIds.Contains($"{s.Id}:{role}")) ?? "—"
            };
            AutomationProperties.SetName(box, $"{s.Id} {s.Text}");
            box.SelectionChanged += Edited;
            _labels.Add(s.Id, box);
            row.Children.Add(box);
            row.Children.Add(new TextBlock { Text = $"{s.Id}   {s.Text}", TextWrapping = TextWrapping.Wrap });
            Labels.Children.Add(row);
        }
    }

    private void RenderOrder()
    {
        OrderRows.Children.Clear();
        for (int i = 0; i < _order.Length; i++)
        {
            var index = i;
            var meanings = _passage.Ideas.Where(x => x.SentenceId == _order[index]).Select(x => x.Meaning);
            var row = new RadioButton
            {
                IsChecked = i == _selected, Margin = new Thickness(0,4,0,4), Foreground = Foreground,
                Content = new TextBlock { Text = $"{i+1}.  {string.Join(" · ", meanings)}", TextWrapping = TextWrapping.Wrap }
            };
            row.Checked += (_, _) => { _selected = index; UpdateMoves(); };
            OrderRows.Children.Add(row);
        }
        UpdateMoves();
    }

    private void UpdateMoves()
    {
        MoveUp.IsEnabled = !Checked && _selected > 0;
        MoveDown.IsEnabled = !Checked && _selected + 1 < _order.Length;
    }

    private void Move(object sender, RoutedEventArgs e)
    {
        int target = _selected + (sender == MoveUp ? -1 : 1);
        (_order[target], _order[_selected]) = (_order[_selected], _order[target]);
        _selected = target;
        RenderOrder();
        Edited(sender, e);
    }

    private void Edited(object sender, RoutedEventArgs e)
    {
        if (_rendering || _attempt == null) return;
        _dirty = true;
        Notice.Text = "";
        _timer.Stop();
        _timer.Start();
    }

    private Attempt Capture()
    {
        if (Checked)
        {
            var checks = new List<string>();
            if (Meaning.IsChecked == true) checks.Add("meaning");
            if (Subject.IsChecked == true) checks.Add("subject");
            if (Connection.IsChecked == true) checks.Add("connection");
            return _attempt with { SelfChecks = checks.ToArray() };
        }
        var ids = Mode switch
        {
            "main" => _labels.Where(kv => kv.Value.SelectedIndex > 0)
                .Select(kv => $"{kv.Key}:{kv.Value.SelectedItem}").ToArray(),
            "combine" => _order.ToArray(),
            _ => Array.Empty<string>()
        };
        return _attempt with
        {
            Answer = Mode == "notes" ? "" : Answer.Text,
            Notes = Mode == "notes" ? Answer.Text : "",
            SelectedIds = ids,
            Connector = Mode == "combine" && Linker.SelectedIndex > 0 ? (string)Linker.SelectedItem : "",
            UpdatedUtc = DateTimeOffset.UtcNow
        };
    }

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
            Notice.Text = "Saved on this device.";
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException)
        {
            Notice.Text = "Could not save. Your work is still here. Check storage and try again.";
            return false;
        }
    }

    private void SaveNow(object sender, RoutedEventArgs e) => Persist(Capture());

    private void Submit(object sender, RoutedEventArgs e)
    {
        var current = Capture();
        if (Mode == "main" ? current.SelectedIds.Length == 0 : string.IsNullOrWhiteSpace(Answer.Text))
        {
            Notice.Text = "Add your response first, or skip this step.";
            return;
        }
        if (Persist(current with { SubmittedUtc = DateTimeOffset.UtcNow }))
        {
            Present(_attempt);
            Feedback.BringIntoView();
        }
    }

    private void Restart(object sender, RoutedEventArgs e)
    {
        if (!Flush()) return;
        Present(_session.Retry(Mode));
        Persist(Capture());
    }

    private void Leave(object sender, RoutedEventArgs e)
    {
        if (Flush()) Finished?.Invoke(this, EventArgs.Empty);
    }

    private void Advance(object sender, RoutedEventArgs e)
    {
        if (Mode == "combine") Leave(sender, e);
        else if (Flush()) Present(_session.Draft(_session.Next(Mode)));
    }
}
