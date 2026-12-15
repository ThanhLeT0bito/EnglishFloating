using System.Text.RegularExpressions;

namespace PteFloatingSentence.Core.Pte;

public sealed record FormResult(int Words, int Sentences, bool HasTerminal, bool NeedsReview)
{
    public bool Valid => Words is >= 5 and <= 75 && Sentences == 1 && HasTerminal;
}

public static class SwtForm
{
    private static readonly Regex Tokens = new(
        @"(?<abbreviation>(?<initialism>(?:[a-z]\.){2,})|(?:Dr|Mr|Mrs|Ms|Prof|etc)\.)" +
        @"|\d+\.\d+|[\p{L}\p{N}]+(?:['’-][\p{L}\p{N}]+)*|(?<stop>[.!?]+)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static FormResult Check(string answer)
    {
        var text = answer.TrimEnd().TrimEnd('"', '\'', '”', '’', ')', ']');
        int words = 0, sentences = 0;
        bool startsSentence = true, terminal = false, needsReview = false;
        foreach (Match token in Tokens.Matches(text))
        {
            bool last = token.Index + token.Length == text.Length;
            if (token.Groups["stop"].Success)
            {
                startsSentence = true;
                terminal = last;
                continue;
            }

            if (startsSentence)
                sentences++;
            startsSentence = false;
            words++;
            terminal = last && token.Groups["abbreviation"].Success;
            needsReview |= terminal;
            if (token.Groups["initialism"].Success)
            {
                var rest = text.AsSpan(token.Index + token.Length).TrimStart();
                needsReview |= !rest.IsEmpty && char.IsUpper(rest[0]);
            }
        }

        return new(words, sentences, terminal, needsReview);
    }
}
