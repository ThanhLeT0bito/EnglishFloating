using System.Diagnostics;
using PteFloatingSentence.Core;

namespace PteFloatingSentence.Windows.Infrastructure;

internal static class AiRequests
{
    public static async Task<T> RequestAsync<T>(this IJsonLlmClient client, AiFeature feature, string system,
        string input, object schema, double temperature, Func<JsonLlmResult, T> parse, CancellationToken token, bool refresh = false)
    {
        if (client is SwitchingJsonClient router)
            return await router.RouteAsync(feature, system, input, schema, temperature, parse, token, refresh);
        return parse(await client.GenerateJsonWithInfoAsync(system, input, schema, temperature, token));
    }
}

public sealed partial class SwitchingJsonClient
{
    private readonly Func<AppSettings>? _settings;
    internal CliResponseCache Cache { get; init; } = new();

    private bool HasInstalledCli(AiProvider provider) =>
        _clients.TryGetValue(provider, out var client) && client.HasKey;

    internal (bool Available, string Provider) DescribeRoute(AiFeature feature)
    {
        var settings = _settings?.Invoke();
        var primary = Resolve(feature, settings);
        var fallback = settings?.AiRouting.Fallback(primary.Provider, HasInstalledCli);
        var client = _clients.GetValueOrDefault(primary.Provider);
        var backup = fallback == null ? null : _clients.GetValueOrDefault(fallback.Provider);
        var label = client?.ProviderName ?? primary.Provider.ToString();
        if (backup != null) label += $" (fallback: {backup.ProviderName})";
        return (client?.HasKey == true || backup?.HasKey == true, label);
    }

    internal Task PrepareWritingAsync()
    {
        var route = SelectedRoute(AiFeature.WritingGenerate);
        return route.Provider == AiProvider.KiroCli && _clients.TryGetValue(route.Provider, out var client)
            && client is CliJsonClient cli ? cli.PrepareWritingAsync(route.Model) : Task.CompletedTask;
    }

    internal AiRoute SelectedRoute(AiFeature feature) => Resolve(feature, _settings?.Invoke());

    private AiRoute Resolve(AiFeature feature, AppSettings? settings)
    {
        var single = settings?.AiProvider ?? _currentProvider();
        return settings?.AiRouting.Hybrid == true ? settings.AiRouting.Route(feature)
            : new AiRoute(single, single == AiProvider.ClaudeCli ? settings?.ClaudeCliModel ?? "" : "");
    }

    internal async Task<T> RouteAsync<T>(AiFeature feature, string system, string input, object schema,
        double temperature, Func<JsonLlmResult, T> parse, CancellationToken token, bool refresh = false)
    {
        var settings = _settings?.Invoke();
        var routing = settings?.AiRouting ?? new AiRouting();
        var route = Resolve(feature, settings);

        try
        {
            return await RunAsync(route);
        }
        catch (InvalidOperationException primary) when (routing.Hybrid && routing.AllowFallback && !token.IsCancellationRequested)
        {
            token.ThrowIfCancellationRequested();
            var fallback = routing.Fallback(route.Provider, HasInstalledCli);
            if (fallback == null) throw;
            try { return await RunAsync(fallback); }
            catch (InvalidOperationException secondary)
            {
                throw new InvalidOperationException($"{primary.Message} Fallback also failed. {secondary.Message}", secondary);
            }
        }

        async Task<T> RunAsync(AiRoute target)
        {
            token.ThrowIfCancellationRequested();
            if (!_clients.TryGetValue(target.Provider, out var client) ||
                routing.Hybrid && !AiRouting.Models(target.Provider).Contains(target.Model))
                throw new InvalidOperationException($"Unsupported {target.Provider} model for {feature}. Check AI settings.");

            var model = target.Model ?? "";
            var label = model.Length > 0 ? model : client is JsonLlmClientBase api
                ? string.Join(",", api.Models) : "default";
            var watch = Stopwatch.StartNew();
            JsonLlmResult? result = null;
            async Task<string> Generate()
            {
                token.ThrowIfCancellationRequested();
                AiUsage.Start();
                result = client switch
                {
                    JsonLlmClientBase http => await http.GenerateModelAsync(routing.Hybrid ? model : null,
                        system, input, schema, temperature, token),
                    CliJsonClient cli => await cli.GenerateAsync(system, input, schema, model, token),
                    _ => await client.GenerateJsonWithInfoAsync(system, input, schema, temperature, token)
                };
                AiUsage.Record(feature, result.Info, result.Usage);
                return result.Text;
            }

            T Parse(string json)
            {
                var info = new AiCallInfo(client.ProviderName, label, watch.Elapsed, 0);
                var parsed = parse(result ?? new JsonLlmResult(json, info));
                if (result == null)
                    AiUsage.Record(feature, info, null);
                return parsed;
            }

            try
            {
                if (feature is AiFeature.VocabularyExplanation or AiFeature.VocabularyTranslation
                    or AiFeature.SentencePhrasing or AiFeature.SentenceSplitter or AiFeature.GrammarLesson)
                    return await Cache.GetAsync(new { feature, target.Provider, label, system, input, schema, temperature },
                        Generate, Parse, token, refresh);
                return Parse(await Generate());
            }
            catch (InvalidOperationException e) when (routing.Hybrid)
            {
                throw new InvalidOperationException($"{feature} ({client.ProviderName}, {model}) — {e.Message}", e);
            }
        }
    }
}
