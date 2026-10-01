using PteFloatingSentence.Core;

namespace PteFloatingSentence.Mac;

public sealed class MacAppController
{
    private readonly Action<AppSettings> _persist;

    public MacAppController(AppSettings initial, Action<AppSettings> persist)
    {
        _persist = persist ?? throw new ArgumentNullException(nameof(persist));
        Settings = StudyListRules.Normalize(initial);
    }

    public AppSettings Settings { get; private set; }

    public StudyList ActiveList => StudyListRules.ActiveList(Settings);

    public StudySentence? CurrentSentence =>
        ActiveList.Sentences.Count == 0 ? null : ActiveList.Sentences[ActiveList.CurrentSentenceIndex];

    public bool ShowLauncher => !Settings.ShowSentenceOverlay && !Settings.ShowFloatingFlashcard;

    public event EventHandler? Changed;

    public void Update(AppSettings settings)
    {
        Settings = StudyListRules.Normalize(settings);
        _persist(Settings);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void MoveCurrentSentence(int direction) =>
        Update(StudyListRules.MoveCurrentSentence(Settings, direction));

    public void SetDisplayPreferences(bool sentence, bool vocabulary, bool flashcard) =>
        Update(Settings with
        {
            ShowSentenceOverlay = sentence,
            ShowVocabularyCards = vocabulary,
            ShowFloatingFlashcard = flashcard
        });
}
