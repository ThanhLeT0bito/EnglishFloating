using PteFloatingSentence.Core;

namespace PteFloatingSentence.Windows;

/// <summary>Short, ungraded speaking practice. A typed reply lives only until the next prompt.</summary>
internal sealed class EnglishReflexRound(DateOnly day)
{
    private int _round;
    private int _index;
    private string _draft = "";
    private IReadOnlyList<ReflexPrompt> _prompts = EnglishReflex.Round(day, 0);
    private ReflexPrompt Current => _prompts[_index];
    private string Title => $"English Reflex · {_index + 1} of {_prompts.Count} · {Current.Topic}";
    private int? _phrase;
    private bool _hidden;
    public bool IsShadowing => _phrase != null;
    public bool ShowWords => !_hidden;
    public string Model => _phrase is int i && i < Current.Phrases.Count ? Current.Phrases[i] : Current.Polite;

    private DailyScreen Shadowing(bool canListen, string? error = null)
    {
        int n = Current.Phrases.Count;
        bool full = _phrase == n;
        string part = full ? "Full sentence" : $"{_phrase + 1} of {n}";
        string instruction = full ? "Repeat the whole sentence, then try without the text." : "Listen and repeat this phrase aloud.";
        string body = _hidden ? "Say the whole sentence from memory." : $"{Model}\n\n{instruction}";
        var controls = new List<string>();
        if (canListen) controls.AddRange(["Listen", "Slow 0.8×"]);
        if (full)
        {
            controls.Add(_hidden ? "Show text" : "Hide text");
            controls.Add("Restart phrases");
        }
        else controls.Add(_phrase == n - 1 ? "Full sentence" : "Next phrase");
        controls.Add("Back to comparison");
        return new($"Guided Shadowing · {part}", body + (error == null ? "" : $"\n{error}"), controls.ToArray());
    }

    public DailyScreen Prompt()
    {
        _draft = "";
        if (_index == _prompts.Count)
            return new("Round complete", "Three conversations practised. Try another set or return to your plan.",
                ["Another round", "Back to Daily Plan"]);
        return new(Title, $"“{Current.Cue}”\n\n{Current.Vietnamese}\n{Current.Goal}\n\n" +
            "Say your reply aloud or type it. Compare when ready. No recording or automatic scoring.",
            ["Compare", "Back to Daily Plan"], "");
    }

    public DailyScreen Compare(bool canListen, string? error = null)
    {
        if (_phrase != null) return Shadowing(canListen, error);
        var reply = string.IsNullOrWhiteSpace(_draft) ? "" : $"Your reply\n{_draft}\n\n";
        var tip = error ?? "Try saying the polite version, then hide it with Try again.";
        return new(Title, $"{reply}Short\n{Current.Short}\n\nPolite\n{Current.Polite}\n\n{Current.Goal}\n{tip}",
            canListen ? ["Listen", "Shadowing", "Try again", "Next", "Back to Daily Plan"] : ["Shadowing", "Try again", "Next", "Back to Daily Plan"]);
    }

    public DailyScreen Choose(string action, string answer, bool canListen)
    {
        switch (action)
        {
            case "Shadowing": case "Restart phrases":
                _phrase = 0;
                _hidden = false;
                return Shadowing(canListen);
            case "Next phrase": case "Full sentence":
                _phrase++;
                return Shadowing(canListen);
            case "Hide text": case "Show text":
                _hidden = action == "Hide text";
                return Shadowing(canListen);
            case "Back to comparison":
                _phrase = null;
                return Compare(canListen);
            case "Compare":
                _draft = answer.Trim();
                return Compare(canListen);
            case "Next": _index++; break;
            case "Another round":
                _prompts = EnglishReflex.Round(day, ++_round);
                _index = 0;
                break;
        }
        return Prompt();
    }
}
