using System.Globalization;

namespace PteFloatingSentence.Core;

/// <summary>
/// Sentence length per level, counted in words, or in characters when the language does not use spaces.
/// </summary>
public sealed record SentenceLengths((int Min, int Max) Easy, (int Min, int Max) Medium, (int Min, int Max) Hard)
{
    /// <summary>For English, which is never the language a sentence is written in for the learner.</summary>
    public static SentenceLengths None { get; } = new(default, default, default);

    public (int Min, int Max) For(WritingLevel level) => level switch
    {
        WritingLevel.Easy => Easy,
        WritingLevel.Hard => Hard,
        _ => Medium
    };
}

/// <summary>A language meanings and explanations can be shown in.</summary>
public sealed record MeaningLanguage(string Code, string Name, string NativeName, string ShortLabel, SentenceLengths Sentences)
{
    /// <summary>Most words of the English model answer in a translation exercise, either direction.</summary>
    public int MaxReferenceWords { get; init; } = 30;

    /// <summary>Extra rule for writing it, added to prompts; empty when none.</summary>
    public string ScriptRule { get; init; } = string.Empty;

    /// <summary>False when words are not separated by spaces, so words cannot be counted.</summary>
    public bool UsesSpaces { get; init; } = true;

    public string DisplayName => string.Equals(Name, NativeName, StringComparison.Ordinal) ? Name : $"{Name} ({NativeName})";
    public string PickerName => string.Equals(Name, NativeName, StringComparison.Ordinal) ? Name : $"{NativeName} ({Name})";

    /// <summary>End of a JSON field name, e.g. "SimplifiedChinese".</summary>
    public string JsonSuffix => Name.Replace(" ", string.Empty, StringComparison.Ordinal);
    public string JsonField => char.ToLowerInvariant(JsonSuffix[0]) + JsonSuffix[1..];

    /// <summary>Describes the learner. "a Korean learner of English" could be misread, "a Korean-speaking learner" cannot.</summary>
    public string Speaker => Code == MeaningLanguages.Vietnamese ? Name : $"{Name}-speaking";
    public string SpeakerWithArticle => $"{Article} {Speaker}";
    public string NameWithArticle => $"{Article} {Name}";
    private string Article => "AEIOU".Contains(Name[0]) ? "an" : "a";
}

/// <summary>The languages the app can explain English in. Add a line to <see cref="Native"/> to offer another one.</summary>
public static class MeaningLanguages
{
    public const string English = "en";
    public const string Vietnamese = "vi";

    // Sentence lengths (Easy, Medium, Hard) are estimates from typical length ratios to English; tune them here.
    public static IReadOnlyList<MeaningLanguage> Native { get; } =
    [
        new(Vietnamese, "Vietnamese", "Tiếng Việt", "VI", new((5, 10), (10, 16), (14, 24))) { ScriptRule = "with full diacritics", MaxReferenceWords = 20 },
        new("zh-Hans", "Simplified Chinese", "简体中文", "ZH", new((8, 14), (14, 24), (24, 38))) { UsesSpaces = false },
        new("zh-Hant", "Traditional Chinese", "繁體中文", "ZH", new((8, 14), (14, 24), (24, 38))) { UsesSpaces = false },
        new("ko", "Korean", "한국어", "KO", new((3, 6), (6, 10), (10, 15))),
        new("ja", "Japanese", "日本語", "JA", new((12, 22), (22, 36), (36, 55))) { UsesSpaces = false },
        new("th", "Thai", "ไทย", "TH", new((20, 38), (38, 65), (65, 100))) { UsesSpaces = false },
        new("id", "Indonesian", "Bahasa Indonesia", "ID", new((4, 8), (8, 13), (13, 20))),
        new("hi", "Hindi", "हिन्दी", "HI", new((5, 9), (9, 16), (16, 24))),
        new("ne", "Nepali", "नेपाली", "NE", new((4, 7), (7, 12), (12, 18))),
        new("es", "Spanish", "Español", "ES", new((5, 9), (9, 15), (15, 23))),
        new("pt", "Portuguese", "Português", "PT", new((5, 9), (9, 15), (15, 23))),
        new("fr", "French", "Français", "FR", new((5, 9), (9, 15), (15, 23))),
        new("ru", "Russian", "Русский", "RU", new((4, 7), (7, 12), (12, 18)))
    ];

    public static IReadOnlyList<MeaningLanguage> All { get; } = [new(English, "English", "English", "EN", SentenceLengths.None), .. Native];

    public static MeaningLanguage Find(string? code) => Match(All, code) ?? All[0];
    public static string Normalize(string? code) => Find(code).Code;
    public static MeaningLanguage FindNative(string? code) => Match(Native, code) ?? Native[0];
    public static string NormalizeNative(string? code) => FindNative(code).Code;

    /// <summary>The flashcard meaning choices: English and the learner's own language.</summary>
    public static IReadOnlyList<MeaningLanguage> ForFlashcards(string? native) => [All[0], FindNative(native)];

    /// <summary>The system language when it is offered ("zh-TW" matches its parent "zh-Hant"), otherwise Vietnamese.</summary>
    public static string FromCulture(CultureInfo culture)
    {
        for (var current = culture; current.Name.Length > 0; current = current.Parent)
        {
            if (Match(Native, current.Name) is { } language)
                return language.Code;
        }

        return Vietnamese;
    }

    /// <summary>Which built-in text to show: it exists in English and Vietnamese only, so other languages get English.</summary>
    public static WritingExplanationLanguage BuiltInText(WritingExplanationLanguage language, string? native) =>
        NormalizeNative(native) == Vietnamese ? language : WritingExplanationLanguage.English;

    private static MeaningLanguage? Match(IReadOnlyList<MeaningLanguage> languages, string? code) =>
        languages.FirstOrDefault(language => string.Equals(language.Code, code?.Trim(), StringComparison.OrdinalIgnoreCase));
}
