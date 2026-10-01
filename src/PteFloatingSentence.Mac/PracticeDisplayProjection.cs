using PteFloatingSentence.Windows;

namespace PteFloatingSentence.Mac;

public static class PracticeDisplayProjection
{
    public static string GetDisplayText(ReviewPracticeSession session)
    {
        var completed = session.IsComplete
            ? session.CurrentReview.HiddenTokenIndexes.Count
            : session.CurrentHiddenPosition;
        var hiddenPosition = 0;
        var words = new List<string>(session.CurrentReview.Tokens.Count);
        foreach (var token in session.CurrentReview.Tokens)
        {
            if (!token.IsHidden)
            {
                words.Add(token.SourceText);
                continue;
            }
            words.Add(hiddenPosition++ < completed ? token.SourceText : token.DisplayText);
        }
        return string.Join(" ", words);
    }
}
