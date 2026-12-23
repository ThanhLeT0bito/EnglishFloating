using System.Text.Json;
using PteFloatingSentence.Core;

namespace PteFloatingSentence.Windows.Infrastructure;

/// <summary>
/// Reads <see cref="WritingIssue"/>s (and the small string helpers they need) from an AI's JSON answer, shared by the
/// sentence coach and the PTE Writing coach so both map types, tags and grammar topics the same way.
/// </summary>
internal static class WritingIssueJson
{
    /// <summary>Gemini-style schema of one issue object.</summary>
    public static readonly object IssueSchema = new
    {
        type = "OBJECT",
        properties = new
        {
            type = new { type = "STRING" },
            tag = new { type = "STRING" },
            grammarTopic = new { type = "STRING" },
            original = new { type = "STRING" },
            suggestion = new { type = "STRING" },
            explanation = new { type = "STRING" }
        },
        required = new[] { "type", "tag", "grammarTopic", "original", "suggestion", "explanation" }
    };

    /// <summary>
    /// Parses the issue objects in <paramref name="array"/>. An issue with no original, suggestion or explanation is
    /// dropped; unknown types become grammar, unknown tags fall back to the type's default, and an unknown grammar
    /// topic becomes null.
    /// </summary>
    /// <param name="extraTopicKey">A custom topic key accepted besides the built-in ones.</param>
    public static List<WritingIssue> ParseIssues(JsonElement array, string? extraTopicKey)
    {
        var issues = new List<WritingIssue>();
        if (array.ValueKind != JsonValueKind.Array)
            return issues;

        foreach (var item in array.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object))
        {
            var original = GetString(item, "original").Trim();
            var suggestion = Collapse(GetString(item, "suggestion"));
            var explanation = Collapse(GetString(item, "explanation"));
            if (original.Length == 0 && suggestion.Length == 0 && explanation.Length == 0)
                continue;
            var type = WritingFeedbackRules.ParseIssueType(GetString(item, "type"));
            var topicKey = GetString(item, "grammarTopic").Trim();
            issues.Add(new WritingIssue(type, original, suggestion, explanation)
            {
                Tag = WritingSkillTags.Parse(GetString(item, "tag"), type),
                TopicKey = GrammarTopics.Find(topicKey)?.Key
                    ?? (extraTopicKey is not null && string.Equals(topicKey, extraTopicKey, StringComparison.Ordinal) ? extraTopicKey : null)
            });
        }

        return issues;
    }

    /// <summary>The string property <paramref name="name"/>, or empty when it is missing or not a string.</summary>
    public static string GetString(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    /// <summary>Collapses runs of whitespace (including line breaks) to single spaces and trims.</summary>
    public static string Collapse(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
