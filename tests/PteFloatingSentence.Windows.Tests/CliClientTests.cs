using System.IO;
using System.Text;
using System.Text.Json;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

[TestClass]
public sealed class CliClientTests
{
    [TestMethod]
    public void Kiro_OnlyCollectsAssistantTextFromCurrentSession()
    {
        var buffer = new StringBuilder();
        void Send(string id, string kind, string text) =>
            KiroConnection.AppendChunk(JsonSerializer.SerializeToNode(new
            {
                method = "session/update",
                @params = new { sessionId = id, update = new { sessionUpdate = kind, content = new { type = "text", text } } }
            })!, "active", buffer);

        Send("old", "agent_message_chunk", "other");
        Send("active", "agent_thought_chunk", "thought");
        Send("active", "agent_message_chunk", "{");
        Send("active", "agent_message_chunk", "}");
        Assert.AreEqual("{}", buffer.ToString());
    }

    [TestMethod]
    public void Output_RequiresOneObject()
    {
        Assert.AreEqual("{}", CliJsonClient.ParseResponse("```json\n{}\n```"));
        Assert.ThrowsException<JsonException>(() => CliJsonClient.ParseResponse("[]"));
    }

    [TestMethod]
    public async Task Cache_OnlyStoresParsedResultsAndSeparatesRequests()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var cache = new CliResponseCache(directory.FullName);
            var calls = 0;
            Task<string> Lookup(string input) => cache.GetAsync(input, () => Task.FromResult((++calls).ToString()),
                value => value == "1" ? throw new InvalidOperationException() : value, default);
            await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => Lookup("word"));
            Assert.AreEqual("2", await Lookup("word"));
            Assert.AreEqual("2", await Lookup("word"));
            Assert.AreEqual("3", await Lookup("other"));
        }
        finally { directory.Delete(true); }
    }

    [TestMethod]
    public async Task CancelledRequest_DoesNotLaunchCli()
    {
        using var client = new CliJsonClient(AiProvider.KiroCli);
        await Assert.ThrowsExceptionAsync<TaskCanceledException>(() =>
            client.GenerateJsonAsync("", "", new { }, cancellationToken: new CancellationToken(true)));
    }
}
