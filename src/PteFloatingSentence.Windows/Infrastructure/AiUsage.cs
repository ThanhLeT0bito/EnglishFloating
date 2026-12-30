using System.Text.Json;
using PteFloatingSentence.Core;

namespace PteFloatingSentence.Windows.Infrastructure;

internal sealed record TokenUsage(int Input, int Output, int Cached)
{
    public static TokenUsage? Read(JsonElement root)
    {
        static int? Number(JsonElement parent, string field) =>
            parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(field, out var n) &&
            n.ValueKind == JsonValueKind.Number && n.TryGetInt32(out var value) ? value : null;
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("usage", out var u) && !root.TryGetProperty("usageMetadata", out u))
            return null;
        var input = Number(u, "input_tokens") ?? Number(u, "prompt_tokens") ?? Number(u, "promptTokenCount");
        var output = Number(u, "output_tokens") ?? Number(u, "completion_tokens") ?? Number(u, "candidatesTokenCount");
        if (input == null || output == null)
            return null;
        u.TryGetProperty("prompt_tokens_details", out var details);
        return new(input.Value, output.Value + (Number(u, "thoughtsTokenCount") ?? 0), Number(details, "cached_tokens") ?? 0);
    }

    // Standard list rates in USD per million tokens. Unknown prices remain unestimated.
    public decimal? Estimate(string model) => model switch
    {
        AiRouting.Groq => ((Input - Cached) * 0.33m + Cached * 0.17m + Output * 0.71m) / 1_000_000,
        AiRouting.Haiku when Input <= 100_000 => (Input * 0.10m + Output * 0.50m) / 1_000_000,
        AiRouting.Sonnet => (Input * 2m + Output * 10m) / 1_000_000,
        "claude-opus-5-5" => (Input * 4m + Output * 20m) / 1_000_000,
        _ => null
    };
}

internal static class AiUsage
{
    private static readonly object Sync = new();
    private static int _requests, _hits, _priced;
    private static long _tokens;
    private static decimal _estimate;
    private static readonly Dictionary<AiFeature, string> LastCalls = new();

    public static void Start() { lock (Sync) _requests++; }

    public static void Record(AiFeature feature, AiCallInfo info, TokenUsage? usage)
    {
        lock (Sync)
        {
            if (info.Attempts == 0)
                _hits++;
            if (usage != null)
            {
                _tokens += usage.Input + usage.Output;
                if (info.Provider is "Groq" or "Claude" && usage.Estimate(info.Model) is decimal cost)
                {
                    _priced++;
                    _estimate += cost;
                }
            }
            var source = info.Attempts == 0 ? "cache" : $"{info.Elapsed.TotalSeconds:0.0}s";
            LastCalls[feature] = $"{feature} · {info.Provider} / {info.Model} · {source}";
        }
    }

    public static string Summary()
    {
        lock (Sync)
        {
            var cost = _priced == 0 ? "unavailable" : $"~${_estimate:0.000000} ({_priced} priced calls)";
            return $"{_requests} requests · {_hits} cache hits · {_tokens:N0} reported tokens\nAPI estimate {cost}\n{string.Join("\n", LastCalls.Values)}".TrimEnd();
        }
    }
}
