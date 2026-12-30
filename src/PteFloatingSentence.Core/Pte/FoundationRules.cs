using System.Text.RegularExpressions;

namespace PteFloatingSentence.Core.Pte;

public static class FoundationRules
{
    public static string[] Missing(Passage p, string[] selectedIds) =>
        p.Ideas.Select(idea => idea.SentenceId).Except(selectedIds).ToArray();

    public static bool Match(Idea idea, string text)
    {
        var words = $" {Normalize(text)} ";
        foreach (var alias in idea.Aliases)
        {
            var phrase = Normalize(alias);
            if (phrase.Length > 0 && words.Contains($" {phrase} ", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static string Normalize(string value) =>
        Regex.Replace(value, @"[\s\p{P}]+", " ").Trim();
}
