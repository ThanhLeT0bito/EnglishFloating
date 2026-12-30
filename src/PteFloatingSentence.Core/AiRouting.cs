namespace PteFloatingSentence.Core;

public enum AiFeature
{
    VocabularyExplanation, VocabularyTranslation, VocabularyGrading, SentenceSplitter,
    SentencePhrasing, GrammarLesson, WritingGenerate, WritingCheck, DeepAnalysis
}

public enum AiPreset { Balanced, Economy, SubscriptionFirst, QualityFirst, Custom }

public sealed record AiRoute(AiProvider Provider, string Model);

public sealed record AiRouting
{
    public bool Hybrid { get; init; }
    public AiPreset Preset { get; init; } = AiPreset.Balanced;
    public Dictionary<AiFeature, AiRoute>? Custom { get; init; }
    public bool AllowFallback { get; init; }
    public bool AllowApiFallback { get; init; }

    public const string Groq = "openai/gpt-oss-120b";
    public const string KiroSonnet = "claude-sonnet-5.5";
    public const string KiroHaiku = "claude-haiku-5.5";
    public const string Haiku = "claude-haiku-5-5";
    public const string Sonnet = "claude-sonnet-5-5";

    public static IReadOnlyList<string> Models(AiProvider provider) => provider switch
    {
        AiProvider.Gemini => ["gemini-3.8-flash", "gemini-3.6-flash", "gemini-3.5-flash-lite"],
        AiProvider.Groq => [Groq, "llama-3.3-70b-versatile"],
        AiProvider.Claude => [Haiku, Sonnet, "claude-opus-5-5"],
        AiProvider.ClaudeCli => ["sonnet", "haiku", "opus"],
        AiProvider.KiroCli => [KiroSonnet, KiroHaiku, "claude-opus-5.5"],
        _ => []
    };

    public AiRoute Route(AiFeature feature)
    {
        if (Preset == AiPreset.Custom && Custom?.GetValueOrDefault(feature) is { } route)
            return route;
        var deep = feature == AiFeature.DeepAnalysis;
        var complex = feature is AiFeature.WritingCheck or AiFeature.GrammarLesson or AiFeature.WritingGenerate;
        return Preset switch
        {
            AiPreset.Economy => new(AiProvider.Groq, Groq),
            AiPreset.QualityFirst => new(AiProvider.Claude, complex || deep ? Sonnet : Haiku),
            _ when deep => new(AiProvider.ClaudeCli, "opus"),
            _ when feature == AiFeature.WritingGenerate => new(AiProvider.KiroCli, KiroSonnet),
            _ when complex => new(AiProvider.ClaudeCli, "sonnet"),
            AiPreset.SubscriptionFirst => new(AiProvider.KiroCli, KiroHaiku),
            _ when feature == AiFeature.SentencePhrasing => new(AiProvider.Claude, Haiku),
            _ => new(AiProvider.Groq, Groq)
        };
    }

    public AiRoute? Fallback(AiProvider primary, Func<AiProvider, bool>? installed = null)
    {
        if (!Hybrid || !AllowFallback)
            return null;
        if (AllowApiFallback && primary != AiProvider.Groq)
            return new(AiProvider.Groq, Groq);
        if (primary != AiProvider.KiroCli && installed?.Invoke(AiProvider.KiroCli) != false)
            return new(AiProvider.KiroCli, KiroHaiku);
        if (primary != AiProvider.ClaudeCli && installed?.Invoke(AiProvider.ClaudeCli) != false)
            return new(AiProvider.ClaudeCli, "haiku");
        return null;
    }
}
