using System.IO;
using System.Text.Json;
using PteFloatingSentence.Core;

namespace PteFloatingSentence.Windows;

/// <summary>Local review overlays the current phrase. Only entering a drill changes the recording target.</summary>
internal sealed class ShadowingReview(ShadowingHistory history)
{
    private const int PageSize = 5;
    private int _page;
    private bool _words, _confirm;
    private string[] _choices = [];
    public string? Word { get; private set; }

    public DailyScreen Choose(string command, bool canListen)
    {
        Word = null;
        try
        {
            switch (command)
            {
                case "Clear history":
                    _confirm = true;
                    return new("Clear history", "Delete all saved Shadowing scores and weak words on this device? " +
                        "This cannot be undone. Your current recording and Azure settings stay unchanged.", ["Confirm clear", "Cancel"]);
                case "Confirm clear" when _confirm:
                    _confirm = false;
                    history.Clear();
                    _words = false;
                    _page = 0;
                    break;
                case "Score history": _words = false; _page = 0; break;
                case "Weak words":
                    if (!_words) _page = 0;
                    _words = true;
                    break;
                case "Older": case "More words": _page++; break;
                case "Newer": case "Previous words": _page = Math.Max(0, _page - 1); break;
                default:
                    if (_words && _choices.FirstOrDefault(w => command == $"Practice {w}") is { } word)
                    {
                        Word = word;
                        return Drill(canListen);
                    }
                    break;
            }
            _confirm = false;
            return _words ? Words() : Scores();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            return new("Score history", "Could not access local history. Check storage and permissions. " +
                "Clear history removes all saved results.", ["Score history", "Clear history", "Back to Shadowing"]);
        }
    }

    public DailyScreen Drill(bool canListen, bool error = false)
    {
        var tip = error ? "Audio unavailable. Read the word aloud." : "Repeat the word, then record and compare.";
        return new("Word practice", $"{Word}\n\n{tip}",
            canListen ? ["Listen", "Slow 0.8×", "Weak words", "Back to Shadowing"] : ["Weak words", "Back to Shadowing"]);
    }

    private void PageControls(int total, List<string> commands)
    {
        if (_page > 0) commands.Add(_words ? "Previous words" : "Newer");
        if ((_page + 1) * PageSize < total) commands.Add(_words ? "More words" : "Older");
    }

    private DailyScreen Scores()
    {
        var scores = history.Scores;
        _page = Math.Min(_page, (scores.Count - 1) / PageSize);
        var commands = new List<string> { "Weak words" };
        PageControls(scores.Count, commands);
        if (scores.Count > 0) commands.Add("Clear history");
        commands.Add("Back to Shadowing");
        var rows = scores.Skip(_page * PageSize).Take(PageSize).Select(s =>
            $"{s.At.ToLocalTime():g}   ·   {s.Reference}\nOverall {s.Overall:0.#}/100   ·   Accuracy {s.Accuracy:0.#}   ·   Fluency {s.Fluency:0.#}   ·   Completeness {s.Completeness:0.#}");
        var body = scores.Count == 0 ? "No scores yet. Record and score a take to start." :
            $"{scores.Count} saved   ·   Average {scores.Average(s => s.Overall):0.#}/100\n\n" + string.Join("\n\n", rows);
        return new("Score history", body + "\n\nLast 100 scored takes on this device. No audio saved in history.", [.. commands]);
    }

    private DailyScreen Words()
    {
        var words = history.WeakWords;
        _page = Math.Min(_page, (words.Count - 1) / PageSize);
        var visible = words.Skip(_page * PageSize).Take(PageSize).ToArray();
        _choices = visible.Select(w => w.Word).ToArray();
        var commands = _choices.Select(word => $"Practice {word}").ToList();
        PageControls(words.Count, commands);
        commands.AddRange(["Score history", "Back to Shadowing"]);
        var rows = visible.Select(w => $"{w.Word}   ·   {w.Count} {(w.Count == 1 ? "take" : "takes")}   ·   Last error {w.LastAt.ToLocalTime():g}");
        var body = words.Count == 0 ? "No weak words yet." : string.Join("\n", rows) +
            "\n\nStarting word practice discards your current recording.";
        return new("Weak words", "Words marked mispronounced or below 70 accuracy, counted once per take. " +
            "Missed and added words are excluded.\n\n" + body, [.. commands]);
    }
}
