using System.Net;
using System.Text.Json;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("PteFloatingSentence.Core.Tests")]

namespace PteFloatingSentence.Core;

public sealed class PronunciationException(string message) : Exception(message);

public sealed record PronunciationWord(string Word, double? Accuracy, string ErrorType);

public sealed record PronunciationReport(double Overall, double Accuracy, double Fluency, double Completeness,
    IReadOnlyList<PronunciationWord> Words)
{
    public string Format(bool showWords)
    {
        var summary = FormattableString.Invariant(
            $"Overall {Overall:0.#}/100 · Accuracy {Accuracy:0.#} · Fluency {Fluency:0.#} · Completeness {Completeness:0.#}");
        const string note = "Azure estimate for practice only. This is not a PTE score.";
        if (!showWords)
            return $"{summary}\n{note}";

        var feedback = Words.Select(w => w.ErrorType switch
        {
            "Omission" => $"{w.Word} (missed)",
            "Insertion" => $"{w.Word} (added)",
            "Mispronunciation" => FormattableString.Invariant($"{w.Word} {w.Accuracy:0.#} (retry)"),
            _ => FormattableString.Invariant($"{w.Word} {w.Accuracy:0.#}")
        });
        var suggestion = Words.Any(w => w.ErrorType is "Omission" or "Insertion")
            ? "Repeat slowly with the model, matching each word."
            : "Repeat the lowest-scoring word slowly, then try the whole phrase.";
        return $"{summary}\n{string.Join(" · ", feedback)}\n{suggestion}\n{note}";
    }
}

public sealed class AzurePronunciation
{
    private static readonly HttpClient SharedClient = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(30)
    };

    private readonly HttpClient _client;

    public AzurePronunciation() : this(SharedClient) { }
    internal AzurePronunciation(HttpClient client) => _client = client;

    public static bool IsValidResource(string resource) =>
        resource is { Length: >= 2 and <= 63 } && resource[0] != '-' && resource[^1] != '-' &&
        resource.All(c => char.IsAsciiLetterOrDigit(c) || c == '-');

    public static byte[] ToWave(byte[] pcm)
    {
        if (pcm is not { Length: > 0 } || pcm.Length % 2 != 0)
            throw new PronunciationException("Record a new take before playing or scoring.");

        var wave = new byte[44 + pcm.Length];
        using var writer = new BinaryWriter(new MemoryStream(wave));
        writer.Write("RIFF"u8);
        writer.Write(36 + pcm.Length);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1); // PCM
        writer.Write((short)1); // mono
        writer.Write(16000);
        writer.Write(32000);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(pcm.Length);
        writer.Write(pcm);
        return wave;
    }

    public async Task<PronunciationReport> AssessAsync(string resource, string key, string reference, byte[] pcm,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!IsValidResource(resource) || string.IsNullOrEmpty(key) || key.Any(c => c < '!' || c > '~'))
            throw new PronunciationException("Check your Azure resource name and Speech key.");
        if (string.IsNullOrWhiteSpace(reference))
            throw new PronunciationException("Select a phrase or sentence to practice.");
        if (pcm is { Length: > 30 * 32000 })
            throw new PronunciationException("Record a shorter take for Azure.");

        var url = $"https://{resource}.cognitiveservices.azure.com/stt/speech/recognition/conversation/cognitiveservices/v1?language=en-US&format=detailed";
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new ByteArrayContent(ToWave(pcm))
        };
        request.Content.Headers.TryAddWithoutValidation("Content-Type", "audio/wav; codecs=audio/pcm; samplerate=16000");
        request.Headers.Add("Ocp-Apim-Subscription-Key", key);
        var options = JsonSerializer.SerializeToUtf8Bytes(new
        {
            ReferenceText = reference, GradingSystem = "HundredMark", Granularity = "Word",
            Dimension = "Comprehensive", EnableMiscue = "True"
        });
        request.Headers.Add("Pronunciation-Assessment", Convert.ToBase64String(options));

        try
        {
            using var response = await _client.SendAsync(request, token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                throw new PronunciationException(response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
                        "Check your Azure resource name, Speech key and access permissions.",
                    HttpStatusCode.TooManyRequests => "Azure rate or quota limit reached. Check your quota or try later.",
                    _ => "Azure could not score this take. Check your resource name or try again later."
                });

            var body = await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            return Parse(body);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new PronunciationException("Azure timed out. Try again.");
        }
        catch (HttpRequestException)
        {
            throw new PronunciationException("Could not reach Azure. Check your connection and try again.");
        }
        catch (JsonException)
        {
            throw MissingScores();
        }
    }

    private sealed record Recognition(string? RecognitionStatus, Assessment?[]? NBest);
    private sealed record Assessment(double? PronScore, double? AccuracyScore, double? FluencyScore,
        double? CompletenessScore, WordResult?[]? Words);
    private sealed record WordResult(string? Word, double? AccuracyScore, string? ErrorType);

    private static PronunciationException MissingScores() =>
        new("Azure returned incomplete scores. Try recording again in a quiet place.");

    private static double Score(double? value) => value is >= 0 and <= 100 ? value.Value : throw MissingScores();

    private static PronunciationReport Parse(byte[] body)
    {
        var result = JsonSerializer.Deserialize<Recognition>(body);
        if (result?.RecognitionStatus != "Success" || result.NBest?.FirstOrDefault() is not { Words.Length: > 0 } best)
            throw MissingScores();

        var words = new List<PronunciationWord>();
        foreach (var word in best.Words)
        {
            if (string.IsNullOrWhiteSpace(word?.Word) ||
                word.ErrorType is not ("None" or "Omission" or "Insertion" or "Mispronunciation"))
                throw MissingScores();
            double? accuracy = word.AccuracyScore is null && word.ErrorType is "Omission" or "Insertion"
                ? null : Score(word.AccuracyScore);
            words.Add(new PronunciationWord(word.Word, accuracy, word.ErrorType));
        }
        return new PronunciationReport(Score(best.PronScore), Score(best.AccuracyScore), Score(best.FluencyScore),
            Score(best.CompletenessScore), words);
    }
}
