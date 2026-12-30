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
    public void LocalClaudeLogin_IgnoresGatewayCredentialsAndAliasesOnlyForClaude()
    {
        var inherited = new Dictionary<string, string?>
        {
            ["ANTHROPIC_BASE_URL"] = "https://gateway.invalid",
            ["ANTHROPIC_AUTH_TOKEN"] = "dummy",
            ["ANTHROPIC_API_KEY"] = "dummy",
            ["CLAUDE_CODE_OAUTH_TOKEN"] = "dummy",
            ["ANTHROPIC_DEFAULT_SONNET_MODEL"] = "opus",
            ["CLAUDE_CODE_USE_BEDROCK"] = "1",
            ["USERPROFILE"] = "profile",
            ["PATH"] = "bin"
        };
        var claude = new Dictionary<string, string?>(inherited);
        CliProcess.ConfigureEnvironment(AiProvider.ClaudeCli, claude);
        CollectionAssert.AreEquivalent(new[] { "USERPROFILE", "PATH" }, claude.Keys.ToArray());

        var kiro = new Dictionary<string, string?>(inherited);
        CliProcess.ConfigureEnvironment(AiProvider.KiroCli, kiro);
        CollectionAssert.AreEquivalent(inherited.ToArray(), kiro.ToArray());
    }

    [TestMethod]
    public void Detection_FindsNativeExecutablesWithoutRunningThem()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var local = root.CreateSubdirectory("local").FullName;
            var kiro = root.CreateSubdirectory("kiro").FullName;
            var bin = root.CreateSubdirectory("bin").FullName;
            string? Find(AiProvider id) => CliExecutable.Find(id, local, kiro, [".", bin]);
            Assert.IsNull(Find(AiProvider.ClaudeCli));
            Assert.IsNull(Find(AiProvider.KiroCli));
            File.WriteAllText(Path.Combine(bin, "kiro-cli.exe"), "");
            Assert.AreEqual(Path.Combine(bin, "kiro-cli.exe"), Find(AiProvider.KiroCli));
            File.WriteAllText(Path.Combine(kiro, "kiro-cli.exe"), "");
            File.WriteAllText(Path.Combine(local, "claude.exe"), "");
            Assert.AreEqual(Path.Combine(kiro, "kiro-cli.exe"), Find(AiProvider.KiroCli));
            Assert.AreEqual(Path.Combine(local, "claude.exe"), Find(AiProvider.ClaudeCli));
            Assert.IsNull(Find(AiProvider.Claude));
        }
        finally { root.Delete(true); }
    }

    [TestMethod]
    public void Fallback_SkipsUnavailableClisWithoutEnablingPaidApis()
    {
        var routing = new AiRouting { Hybrid = true, AllowFallback = true };
        Assert.IsNull(routing.Fallback(AiProvider.Gemini, _ => false));
        Assert.IsNull(routing.Fallback(AiProvider.KiroCli, id => id == AiProvider.KiroCli));
        Assert.AreEqual(AiProvider.ClaudeCli, routing.Fallback(AiProvider.Gemini, id => id == AiProvider.ClaudeCli)!.Provider);
    }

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
