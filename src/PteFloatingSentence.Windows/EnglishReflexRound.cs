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
    public string Model => Current.Polite;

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
        var reply = string.IsNullOrWhiteSpace(_draft) ? "" : $"Your reply\n{_draft}\n\n";
        var tip = error ?? "Try saying the polite version, then hide it with Try again.";
        return new(Title, $"{reply}Short\n{Current.Short}\n\nPolite\n{Current.Polite}\n\n{Current.Goal}\n{tip}",
            canListen ? ["Listen", "Try again", "Next", "Back to Daily Plan"] : ["Try again", "Next", "Back to Daily Plan"]);
    }

    public DailyScreen Choose(string action, string answer, bool canListen)
    {
        switch (action)
        {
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
