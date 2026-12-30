using System.Globalization;

namespace PteFloatingSentence.Core;

/// <summary>A language meanings and explanations can be shown in.</summary>
public sealed record MeaningLanguage(string Code, string Name, string NativeName, string ShortLabel)
{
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

    public static IReadOnlyList<MeaningLanguage> Native { get; } =
    [
        new(Vietnamese, "Vietnamese", "Tiếng Việt", "VI") { ScriptRule = "with full diacritics" },
        new("zh-Hans", "Simplified Chinese", "简体中文", "ZH") { UsesSpaces = false },
        new("zh-Hant", "Traditional Chinese", "繁體中文", "ZH") { UsesSpaces = false },
        new("ko", "Korean", "한국어", "KO"),
        new("ja", "Japanese", "日本語", "JA") { UsesSpaces = false },
        new("th", "Thai", "ไทย", "TH") { UsesSpaces = false },
        new("id", "Indonesian", "Bahasa Indonesia", "ID"),
        new("hi", "Hindi", "हिन्दी", "HI"),
        new("ne", "Nepali", "नेपाली", "NE"),
        new("es", "Spanish", "Español", "ES"),
        new("pt", "Portuguese", "Português", "PT"),
        new("fr", "French", "Français", "FR"),
        new("ru", "Russian", "Русский", "RU")
    ];

    public static IReadOnlyList<MeaningLanguage> All { get; } = [new(English, "English", "English", "EN"), .. Native];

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
