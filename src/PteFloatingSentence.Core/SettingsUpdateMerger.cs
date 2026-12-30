namespace PteFloatingSentence.Core;

public static class SettingsUpdateMerger
{
    public static IReadOnlyList<FlashcardProgress> MergeProgress(AppSettings latest, AppSettings submitted)
    {
        var removed = latest.CustomFlashcardDecks.SelectMany(deck =>
            deck.Cards.Select(card => FlashcardRules.CustomCardKey(deck.Id, card.Id))).ToHashSet();
        foreach (var deck in submitted.CustomFlashcardDecks)
            foreach (var card in deck.Cards)
                removed.Remove(FlashcardRules.CustomCardKey(deck.Id, card.Id));

        return FlashcardRules.NormalizeProgress(submitted.FlashcardProgress.Concat(latest.FlashcardProgress)
            .Where(p => !removed.Contains(p.CardKey)));
    }

    public static AppSettings MergeEditableFields(AppSettings latest, AppSettings submitted) => VocabularyCheckRules.Normalize(WritingTopicRules.CopyPreferences(latest with
    {
        Sentence = submitted.Sentence,
        ActiveListId = submitted.ActiveListId,
        StudyLists = submitted.StudyLists,
        FontSize = submitted.FontSize,
        TextColor = submitted.TextColor,
        BackgroundOpacity = submitted.BackgroundOpacity,
        GeminiApiKeyConfigured = submitted.GeminiApiKeyConfigured,
        GroqApiKeyConfigured = submitted.GroqApiKeyConfigured,
        ClaudeApiKeyConfigured = submitted.ClaudeApiKeyConfigured,
        AiRouting = submitted.AiRouting,
        ClaudeCliModel = submitted.ClaudeCliModel,
        AiProvider = AiProviderRules.Normalize(submitted.AiProvider),
        ShowSentenceOverlay = submitted.ShowSentenceOverlay,
        ShowVocabularyCards = submitted.ShowVocabularyCards,
        ShowFloatingFlashcard = submitted.ShowFloatingFlashcard,
        ActiveFlashcardDeckKey = submitted.ActiveFlashcardDeckKey,
        LaunchAtWindowsSignIn = submitted.LaunchAtWindowsSignIn,
        CustomFlashcardDecks = submitted.CustomFlashcardDecks,
        FlashcardProgress = MergeProgress(latest, submitted),
        TtsVoice = submitted.TtsVoice,
        TtsSpeed = submitted.TtsSpeed,
        PracticeMode = submitted.PracticeMode,
        PracticeAudioDelaySeconds = PracticeAudioDelay.Normalize(submitted.PracticeAudioDelaySeconds),
        PenAction = Enum.IsDefined(submitted.PenAction) ? submitted.PenAction : FloatingPenAction.Writing,
        FlashcardMeaningLanguage = submitted.FlashcardMeaningLanguage,
        VocabularyCheckDirection = submitted.VocabularyCheckDirection,
        // Both sides only add translations; keep all of them.
        MeaningTranslations = [.. latest.MeaningTranslations ?? [], .. submitted.MeaningTranslations ?? []]
    }, submitted));
}
