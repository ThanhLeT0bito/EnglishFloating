namespace PteFloatingSentence.Core;

public sealed record TransferExamples(string Prompt, string Answer)
{
    public static readonly TransferExamples PastSimple = new("Yesterday we ___ the update. (test)", "tested");
    public static readonly TransferExamples Article = new("I ate ___ apple. (a/an)", "an");
    public static readonly TransferExamples Agreement = new("She ___ here every day. (work)", "works");
    public static readonly TransferExamples Plural = new("We fixed two ___. (bug)", "bugs");

    public string CompletedSentence => Prompt.Split(" (")[0].Replace("___", Answer);

    public static TransferExamples? For(WritingMistake mistake)
    {
        var before = mistake.Original.Trim().ToLowerInvariant();
        var after = mistake.Suggestion.Trim().ToLowerInvariant();
        var example = mistake.TopicKey switch
        {
            "past-simple" => PastSimple,
            "articles" => Article,
            "subject-verb-agreement" => Agreement,
            null or "" => mistake.Tag switch
            {
                WritingSkillTag.Tense when before == "deploy" && after == "deployed" => PastSimple,
                WritingSkillTag.Article when (before, after) is ("a", "an") or ("an", "a") => Article,
                WritingSkillTag.SubjectVerbAgreement when AddsS(before, after) => Agreement,
                WritingSkillTag.Plural when AddsS(before, after) => Plural,
                _ => null
            },
            _ => null
        };
        return example is not null && WritingTextMatch.SameWords(mistake.Corrected, example.CompletedSentence) ? null : example;
    }

    private static bool AddsS(string before, string after) =>
        before.Length > 0 && (after == before + "s" || after == before + "es");
}
