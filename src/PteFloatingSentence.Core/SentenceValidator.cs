namespace PteFloatingSentence.Core;

public readonly record struct ValidationResult(bool IsValid, string? Error);

public static class SentenceValidator
{
    /// <summary>Longest study sentence; room for the longer English answers of non-Vietnamese learners.</summary>
    public const int MaxWords = 30;

    public static ValidationResult Validate(string? sentence)
    {
        if (string.IsNullOrWhiteSpace(sentence) || !sentence.Any(char.IsLetterOrDigit))
            return new(false, "Enter a sentence.");

        return ValidateStored(sentence);
    }

    public static ValidationResult ValidateStored(string? sentence)
    {
        if (string.IsNullOrWhiteSpace(sentence))
            return new(false, "Enter a sentence.");

        var words = sentence.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return words.Length <= MaxWords
            ? new(true, null)
            : new(false, $"Use {MaxWords} words or fewer.");
    }
}
