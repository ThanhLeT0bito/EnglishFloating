using PteFloatingSentence.Core;

namespace PteFloatingSentence.Mac;

public sealed record SentenceHighlightPart(string Text, Guid? VocabularyId);

public static class SentenceHighlightProjection
{
    public static IReadOnlyList<SentenceHighlightPart> Project(StudySentence sentence, bool showVocabulary)
    {
        var text = sentence.Text;
        if (!showVocabulary || sentence.Vocabulary.Count == 0)
            return [new SentenceHighlightPart(SentencePhrasing.GetDisplayText(text, sentence.PhraseBreakAfterWordIndices), null)];

        var matches = new List<(int Start, int Length, Guid Id)>();
        foreach (var item in sentence.Vocabulary.Where(item => !string.IsNullOrWhiteSpace(item.Phrase))
                     .OrderByDescending(item => item.Phrase.Length))
        {
            var cursor = 0;
            while (cursor < text.Length)
            {
                var start = text.IndexOf(item.Phrase, cursor, StringComparison.OrdinalIgnoreCase);
                if (start < 0) break;
                var end = start + item.Phrase.Length;
                var wholePhrase = (start == 0 || !char.IsLetterOrDigit(text[start - 1])) &&
                                  (end == text.Length || !char.IsLetterOrDigit(text[end]));
                if (wholePhrase && matches.All(existing => end <= existing.Start || start >= existing.Start + existing.Length))
                {
                    matches.Add((start, item.Phrase.Length, item.Id));
                    cursor = end;
                }
                else
                {
                    cursor = start + 1;
                }
            }
        }
        matches.Sort((left, right) => left.Start.CompareTo(right.Start));
        var parts = new List<SentenceHighlightPart>();
        var position = 0;
        foreach (var match in matches)
        {
            if (match.Start > position)
                parts.Add(new(SentencePhrasing.GetDisplayRange(text, position, match.Start - position,
                    sentence.PhraseBreakAfterWordIndices), null));
            parts.Add(new(SentencePhrasing.GetDisplayRange(text, match.Start, match.Length,
                sentence.PhraseBreakAfterWordIndices), match.Id));
            position = match.Start + match.Length;
        }
        if (position < text.Length)
            parts.Add(new(SentencePhrasing.GetDisplayRange(text, position, text.Length - position,
                sentence.PhraseBreakAfterWordIndices), null));
        return parts;
    }
}
