using System.Net;
using System.Text.Json;

namespace PteFloatingSentence.Core.Tests;

[TestClass]
public sealed class AzurePronunciationTests
{
    private const string Reference = "Hello \"world\" café";
    private const string Response = """
        {"RecognitionStatus":"Success","NBest":[{
          "PronScore":71.5,"AccuracyScore":72,"FluencyScore":83,"CompletenessScore":67,
          "Words":[{"Word":"hello","AccuracyScore":92,"ErrorType":"None"},
                   {"Word":"world","AccuracyScore":52,"ErrorType":"Mispronunciation"},
                   {"Word":"café","ErrorType":"Omission"},
                   {"Word":"extra","AccuracyScore":90,"ErrorType":"Insertion"}]}]}
        """;

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            => send(request, token);
    }

    private static async Task<PronunciationReport> Assess(Handler handler, CancellationToken token = default)
    {
        using var client = new HttpClient(handler);
        return await new AzurePronunciation(client).AssessAsync("speech-1", "secret", Reference, [1, 2], token);
    }

    private static Handler Reply(string body, HttpStatusCode status = HttpStatusCode.OK)
        => new((_, _) => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) }));

    [TestMethod]
    public async Task InvalidInputNeverLeavesDevice()
    {
        using var client = new HttpClient(new Handler((_, _) => throw new AssertFailedException()));
        var service = new AzurePronunciation(client);
        Assert.IsTrue(AzurePronunciation.IsValidResource("Speech-42"));
        foreach (var name in new[] { "", "a", "-ab", "ab-", "ab.cd", "https://foo", "foo@evil", "foo/x", "café", "foo\n", new string('a', 64) })
        {
            Assert.IsFalse(AzurePronunciation.IsValidResource(name), name);
            await Assert.ThrowsExceptionAsync<PronunciationException>(() =>
                service.AssessAsync(name, "key", Reference, [1, 2], default));
        }
        foreach (var key in new[] { " ", "key\r\nOther: injected", "☃" })
            await Assert.ThrowsExceptionAsync<PronunciationException>(() =>
                service.AssessAsync("speech", key, Reference, [1, 2], default));
        await Assert.ThrowsExceptionAsync<PronunciationException>(() =>
            service.AssessAsync("speech", "key", " ", [1, 2], default));
        foreach (byte[] pcm in new byte[][] { [], [1], new byte[960002] })
            await Assert.ThrowsExceptionAsync<PronunciationException>(() =>
                service.AssessAsync("speech", "key", Reference, pcm, default));
    }

    [TestMethod]
    public async Task SendsShortAudioWithScriptedAssessmentAndWaveHeader()
    {
        await Assess(new Handler(async (request, token) =>
        {
            Assert.AreEqual(HttpMethod.Post, request.Method);
            Assert.AreEqual("https://speech-1.cognitiveservices.azure.com/stt/speech/recognition/conversation/cognitiveservices/v1?language=en-US&format=detailed", request.RequestUri!.AbsoluteUri);
            Assert.AreEqual("secret", request.Headers.GetValues("Ocp-Apim-Subscription-Key").Single());
            var header = request.Headers.GetValues("Pronunciation-Assessment").Single();
            using var json = JsonDocument.Parse(Convert.FromBase64String(header));
            var options = json.RootElement;
            Assert.AreEqual(Reference, options.GetProperty("ReferenceText").GetString());
            Assert.AreEqual("HundredMark", options.GetProperty("GradingSystem").GetString());
            Assert.AreEqual("Comprehensive", options.GetProperty("Dimension").GetString());
            Assert.AreEqual("Word", options.GetProperty("Granularity").GetString());
            Assert.AreEqual("True", options.GetProperty("EnableMiscue").ToString());
            Assert.AreEqual("audio/wav; codecs=audio/pcm; samplerate=16000", request.Content!.Headers.GetValues("Content-Type").Single());
            var wave = await request.Content.ReadAsByteArrayAsync(token);
            CollectionAssert.AreEqual(Convert.FromHexString("524946462600000057415645666D74201000000001000100803E0000007D00000200100064617461020000000102"), wave);
            return new HttpResponseMessage { Content = new StringContent(Response) };
        }));
    }

    [TestMethod]
    public async Task FormatsOnlyVisibleWordsAndKeepsActualScores()
    {
        var report = await Assess(Reply(Response));
        var hidden = report.Format(false);
        foreach (var part in new[] { "71.5/100", "Accuracy 72", "Fluency 83", "Completeness 67", "practice" })
            StringAssert.Contains(hidden, part);
        foreach (var word in report.Words)
            Assert.IsFalse(hidden.Contains(word.Word, StringComparison.OrdinalIgnoreCase));
        var full = report.Format(true);
        foreach (var part in new[] { "hello 92", "world 52", "café (missed)", "extra (added)", "Repeat" })
            StringAssert.Contains(full, part);
    }

    [TestMethod]
    public async Task MissingOrInvalidResultsNeverBecomeScores()
    {
        foreach (var body in new[] { "secret", "null", "{}", """{"RecognitionStatus":"NoMatch"}""",
            Response.Replace("PronScore", "Confidence"), Response.Replace("AccuracyScore", "Other"),
            Response.Replace("83", "101"), Response.Replace("67", "-1"), Response.Replace("Words", "Tokens"),
            Response.Replace("52", "null"), Response.Replace("71.5", "\"71\"") })
        {
            var error = await Assert.ThrowsExceptionAsync<PronunciationException>(() => Assess(Reply(body)));
            Assert.IsFalse(error.ToString().Contains("secret"));
        }
    }

    [DataTestMethod]
    [DataRow(401, "key")]
    [DataRow(403, "key")]
    [DataRow(429, "quota")]
    [DataRow(307, "Azure")]
    [DataRow(503, "Azure")]
    public async Task SafeHttpFailures(int status, string hint)
    {
        var error = await Assert.ThrowsExceptionAsync<PronunciationException>(() =>
            Assess(Reply("secret", (HttpStatusCode)status)));
        StringAssert.Contains(error.Message, hint);
        Assert.IsFalse(error.ToString().Contains("secret"));
    }

    [TestMethod]
    public async Task DistinguishesCancellationTimeoutAndNetworkFailure()
    {
        using var source = new CancellationTokenSource();
        try
        {
            await Assess(new Handler((_, token) =>
            {
                source.Cancel();
                token.ThrowIfCancellationRequested();
                throw new AssertFailedException();
            }), source.Token);
            Assert.Fail();
        }
        catch (OperationCanceledException) when (source.IsCancellationRequested) { }

        var timeout = await Assert.ThrowsExceptionAsync<PronunciationException>(() =>
            Assess(new Handler((_, _) => throw new TaskCanceledException("secret"))));
        StringAssert.Contains(timeout.Message, "timed out");
        var network = await Assert.ThrowsExceptionAsync<PronunciationException>(() =>
            Assess(new Handler((_, _) => throw new HttpRequestException("secret"))));
        Assert.IsFalse(network.ToString().Contains("secret"));
    }
}
