using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;

namespace PteFloatingSentence.Mac;

public sealed partial class SettingsWindow
{
    private readonly Grid _workspace = new() { RowDefinitions = new RowDefinitions("*,Auto") };
    private readonly TextBlock _activeLabel = Label("", 11);
    private readonly Button _practice = new() { Content = "▶ Start practice", Classes = { "success" } };
    private readonly Button _deleteList = new() { Content = "Delete list", Classes = { "danger" } };
    private readonly Button _updateSentence = new() { Content = "Update selected", Classes = { "secondary" } };
    private readonly Button _deleteSentence = new() { Content = "Delete selected", Classes = { "danger" } };

    // Only the study-list workspace is staged. Other settings can change while it is open.
    private StudyListDraft NewDraft() => new(_controller.Settings, saved =>
        _controller.Update(_controller.Settings with
        {
            StudyLists = saved.StudyLists,
            ActiveListId = saved.ActiveListId
        }));

    private static TextBlock Label(string text, double size, bool heading = false) => new()
    {
        Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap,
        Foreground = heading ? TextPrimary : TextMuted,
        FontWeight = heading ? FontWeight.SemiBold : FontWeight.Normal,
        VerticalAlignment = VerticalAlignment.Center
    };

    private static Border Panel(Control content, int padding, bool inset = false) => new()
    {
        Background = inset ? PanelBg : Brush.Parse("#161F30"), BorderBrush = PanelBorder,
        BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(inset ? 6 : 8),
        Padding = new Thickness(padding), Child = content
    };

    private static void Place(Grid grid, Control child, int row = 0, int column = 0)
    {
        Grid.SetRow(child, row);
        Grid.SetColumn(child, column);
        grid.Children.Add(child);
    }

    private static Button StudyButton(string label, Action action, string? styleClass = null)
    {
        var button = ActionButton(label, action, styleClass);
        button.Margin = new Thickness(0);
        return button;
    }

    private Control BuildStudyListsPage()
    {
        var columns = new Grid { ColumnDefinitions = new ColumnDefinitions("230,12,*"), Classes = { "study" } };
        Place(_workspace, columns);
        var lists = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto"), RowSpacing = 8 };
        Place(lists, new StackPanel { Spacing = 4, Children = { Label("Study lists", 14, true), Label("Organize daily practice", 11) } });
        Place(lists, _lists, 1);
        var create = StudyButton("＋ New study list", () =>
        {
            if (!CommitFields()) return;
            _draft.CreateList();
            SwitchList();
            _listName.Focus();
            _listName.SelectAll();
        });
        create.HorizontalAlignment = HorizontalAlignment.Stretch;
        Place(lists, create, 2);
        Place(columns, Panel(lists, 10));
        _lists.SelectionChanged += (_, _) =>
        {
            if (_refreshing || _lists.SelectedItem is not ListBoxItem { Tag: Guid id } || id == _draft.SelectedListId) return;
            if (!CommitFields()) { Refresh(); return; }
            _draft.SelectList(id);
            SwitchList();
        };

        var editor = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,*,Auto"), RowSpacing = 8 };
        Place(columns, Panel(editor, 12), column: 2);
        var header = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto"), ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 6 };
        var heading = new StackPanel { Spacing = 4, Children = { Label("List editor", 15, true), _activeLabel } };
        Place(header, heading);
        _practice.Click += (_, _) => StartSelectedPractice();
        ToolTip.SetTip(_practice, "Save list changes and start practice");
        _deleteList.Click += (_, _) =>
        {
            var result = _draft.DeleteSelectedList();
            if (!result.IsValid) { _message.Text = result.Error; return; }
            SwitchList();
        };
        var activate = StudyButton("Make active", () =>
        {
            if (!CommitFields()) return;
            _draft.MakeSelectedListActive();
            Refresh();
        });
        var commands = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center,
            Children = { _practice, activate, _deleteList }
        };
        Place(header, commands, column: 1);
        Place(editor, header);

        var fields = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,80"), ColumnSpacing = 8 };
        _target.TextAlignment = TextAlignment.Center;
        Place(fields, Label("List name:", 12));
        Place(fields, _listName, column: 1);
        Place(fields, Label("Target:", 12), column: 2);
        Place(fields, _target, column: 3);
        Place(editor, fields, 1);
        Place(editor, Label("Sentences (in order)", 12, true), 2);
        Place(editor, _sentences, 3);
        _sentences.SelectionChanged += (_, _) =>
        {
            if (_refreshing) return;
            if (_sentences.SelectedItem is ListBoxItem { Tag: Guid id })
            {
                _draft.SelectSentence(id);
                _sentenceInput.Text = _draft.SelectedList.Sentences.First(s => s.Id == id).Text;
            }
            else _draft.ClearSentenceSelection();
            UpdateSelectionButtons();
        };

        _addBtn = StudyButton("＋ Add sentence", () =>
        {
            var parts = SentenceSplitter.Split(_sentenceInput.Text);
            if (parts.Count == 0) { _message.Text = "Enter at least one sentence."; return; }
            var result = _draft.AddSentences(parts);
            ClearSentenceSelection();
            _sentenceInput.Text = string.Join(Environment.NewLine, result.Rejected);
            _message.Text = result.Message;
        });
        _addWithAiBtn = StudyButton("✨ AI phrased", async () => await AddWithAiAsync(), "ai");
        _aiSplitBtn = StudyButton("✨ AI split", async () => await SplitWithAiAsync(), "ai");
        _updateSentence.Click += (_, _) =>
        {
            var result = _draft.UpdateSelectedSentence(_sentenceInput.Text ?? "");
            if (!result.IsValid) { _message.Text = result.Error; return; }
            _message.Text = "Sentence updated. Save changes to apply.";
            Refresh();
        };
        _deleteSentence.Click += (_, _) =>
        {
            _draft.DeleteSelectedSentence();
            ClearSentenceSelection();
            _message.Text = "Sentence deleted. Save changes to apply.";
        };
        _sentenceInput.TextChanged += (_, _) => UpdateAddButtons();
        UpdateAddButtons();
        var add = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 6, LineSpacing = 4,
            Children = { _addBtn, _addWithAiBtn, _aiSplitBtn } };
        var edit = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6,
            HorizontalAlignment = HorizontalAlignment.Right, Children = { _updateSentence, _deleteSentence } };
        var toolbar = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto") };
        Place(toolbar, add);
        Place(toolbar, edit, column: 1);
        Place(editor, Panel(new StackPanel { Spacing = 6, Children = { _sentenceInput, toolbar } }, 8, true), 4);

        // Reflow the action groups together so labels stay readable on smaller screens.
        columns.SizeChanged += (_, e) =>
        {
            var width = e.NewSize.Width;
            columns.ColumnDefinitions[0].Width = new GridLength(Math.Clamp(width - 458, 150, 230));
            var narrow = width < 680;
            Grid.SetColumnSpan(heading, narrow ? 2 : 1);
            Grid.SetColumn(commands, narrow ? 0 : 1);
            Grid.SetColumnSpan(commands, narrow ? 2 : 1);
            Grid.SetRow(commands, narrow ? 1 : 0);
            header.RowSpacing = narrow ? 5 : 0;
        };
        toolbar.SizeChanged += (_, e) =>
        {
            var wrap = e.NewSize.Width < 560;
            Grid.SetColumnSpan(add, wrap ? 2 : 1);
            Grid.SetRow(edit, wrap ? 1 : 0);
            Grid.SetColumn(edit, wrap ? 0 : 1);
            Grid.SetColumnSpan(edit, wrap ? 2 : 1);
            toolbar.RowSpacing = wrap ? 6 : 0;
        };

        var footer = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 8,
            Margin = new Thickness(0, 16, 0, 0) };
        _message.VerticalAlignment = VerticalAlignment.Center;
        _message.MaxLines = 2;
        _message.TextTrimming = TextTrimming.CharacterEllipsis;
        Place(footer, _message);
        var save = StudyButton("Save changes", () => SaveLists());
        var cancel = StudyButton("Cancel", () =>
        {
            _draft = NewDraft();
            SwitchList();
        }, "secondary");
        Place(footer, save, column: 1);
        Place(footer, cancel, column: 2);
        Place(_workspace, footer, 1);
        return _workspace;
    }

    private void SwitchList()
    {
        _listEditsDirty = false;
        _sentenceInput.Text = _message.Text = "";
        Refresh();
    }

    private void ClearSentenceSelection()
    {
        _draft.ClearSentenceSelection();
        _sentenceInput.Text = "";
        Refresh();
    }

    private bool CommitFields()
    {
        if (!_listEditsDirty) return true;
        var name = _listName.Text?.Trim();
        if (string.IsNullOrEmpty(name)) { _message.Text = "Enter a list name."; return false; }
        if (!int.TryParse(_target.Text, out var target) || target < 1)
        {
            _message.Text = "Target must be a positive whole number.";
            return false;
        }
        _draft.UpdateSelectedList(name, target);
        _listEditsDirty = false;
        return true;
    }

    private bool SaveLists()
    {
        if (_aiBusy || !CommitFields()) return false;
        var selected = _draft.SelectedListId;
        var result = _draft.Save();
        if (!result.IsValid) { _message.Text = result.Error; return false; }
        _draft = NewDraft();
        _draft.SelectList(selected);
        _message.Text = "Changes saved.";
        Refresh();
        return true;
    }

    private void StartSelectedPractice()
    {
        if (_draft.SelectedList.Sentences.Count == 0 || !SaveLists())
        {
            SelectPage(SettingsPageId.Sentences);
            if (_draft.SelectedList.Sentences.Count == 0) _message.Text = "Add sentences to this list first.";
            return;
        }
        _startPractice(_draft.SelectedList);
        Hide();
    }

    private void UpdateSelectionButtons()
    {
        _updateSentence.IsEnabled = _deleteSentence.IsEnabled = _sentences.SelectedItem is not null;
    }

    private static TextBlock RowText(string text) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 12, VerticalAlignment = VerticalAlignment.Center
    };

    private void RenderStudyLists()
    {
        var selected = _draft.SelectedList;
        var settings = _draft.Settings;
        _lists.ItemsSource = settings.StudyLists.Select(list =>
        {
            var count = list.Sentences.Count;
            var active = list.Id == settings.ActiveListId ? " · Active" : "";
            return new ListBoxItem { Tag = list.Id, Content = RowText($"{list.Name} · {count} {(count == 1 ? "sentence" : "sentences")}{active}") };
        }).ToArray();
        _lists.SelectedItem = _lists.Items.OfType<ListBoxItem>().Single(i => Equals(i.Tag, selected.Id));
        _activeLabel.Text = selected.Id == settings.ActiveListId ? "This list is active" : "Make active to show in widget";
        _practice.IsEnabled = selected.Sentences.Count > 0;
        _deleteList.IsEnabled = settings.StudyLists.Count > 1;
        if (!_listEditsDirty)
        {
            _listName.Text = selected.Name;
            _target.Text = selected.TargetSentenceCount.ToString();
        }
        _sentences.ItemsSource = selected.Sentences.Select((sentence, index) => new ListBoxItem
        {
            Content = RowText($"{index + 1}. {SentencePhrasing.GetDisplayText(sentence.Text, sentence.PhraseBreakAfterWordIndices)}"),
            Tag = sentence.Id
        }).ToArray();
        _sentences.SelectedItem = _sentences.Items.OfType<ListBoxItem>().FirstOrDefault(i => Equals(i.Tag, _draft.SelectedSentenceId));
        UpdateSelectionButtons();
    }
}
