using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PteFloatingSentence.Windows.Infrastructure;

/// <summary>One ACP transport. The caller serializes requests and discards it on any interrupted exchange.</summary>
internal sealed class KiroConnection : IDisposable
{
    private readonly CliProcess _process;
    private int _id;
    public bool Exited => _process.Exited;

    public KiroConnection(string executable) =>
        _process = new CliProcess(Core.AiProvider.KiroCli, executable, "acp", "--agent-engine", "v3", "--workspace-trust", "untrusted");

    // Only empty sessions can be reserved. The first prompt takes exclusive ownership.
    private (string Requested, string Selected, string Id)? _ready;

    public async Task PrepareAsync(string model, CancellationToken token)
    {
        if (_ready?.Requested == model) return;
        using var cancellation = token.Register(_process.Stop);
        if (_id == 0)
            await CallAsync("initialize", new
            {
                protocolVersion = 1,
                clientCapabilities = new { },
                clientInfo = new { name = "EnglishFloating", version = "1.0" }
            }, token);

        if (_ready is { } previous)
        {
            _ready = null;
            await CallAsync("session/close", new { sessionId = previous.Id }, token);
        }
        var parameters = new JsonObject { ["cwd"] = _process.DirectoryPath, ["mcpServers"] = new JsonArray() };
        if (model.Length > 0)
            parameters["_meta"] = new JsonObject { ["kiro"] = new JsonObject { ["modelId"] = model } };
        var session = await CallAsync("session/new", parameters, token);
        var sessionId = session["sessionId"]?.GetValue<string>() ?? throw new InvalidDataException();
        var config = session["configOptions"]?.AsArray().FirstOrDefault(c => (string?)c?["category"] == "model");
        var selected = (string?)config?["currentValue"] ?? "default";
        if (model.Length > 0 && selected != model)
        {
            // The initial options list can still be loading. Verify the acknowledged selection instead.
            var change = await CallAsync("session/set_config_option", new
            {
                sessionId, configId = (string?)config?["id"] ?? "model", value = model
            }, token);
            var updated = change["configOptions"]?.AsArray().FirstOrDefault(c => (string?)c?["category"] == "model");
            if ((string?)updated?["currentValue"] != model)
                throw new InvalidOperationException($"Kiro CLI could not select {model}.");
            selected = model;
        }
        _ready = (model, selected, sessionId);
    }

    public async Task<(string Text, string Model)> AskAsync(string prompt, string model, CancellationToken token)
    {
        await PrepareAsync(model, token);
        using var cancellation = token.Register(_process.Stop);
        var (_, selected, sessionId) = _ready!.Value;
        _ready = null;
        var answer = new StringBuilder();
        var result = await CallAsync("session/prompt", new
        {
            sessionId,
            prompt = new[] { new { type = "text", text = prompt } }
        }, token, sessionId, answer);
        if ((string?)result["stopReason"] != "end_turn")
            throw new InvalidOperationException("Kiro CLI stopped before completing the response.");
        await CallAsync("session/close", new { sessionId }, token);
        return (answer.ToString(), selected);
    }

    private async Task<JsonNode> CallAsync(string method, object parameters, CancellationToken token,
        string? sessionId = null, StringBuilder? answer = null)
    {
        var id = ++_id;
        await SendAsync(new { jsonrpc = "2.0", id, method, @params = parameters }, token);
        while (true)
        {
            var line = await _process.Output.ReadLineAsync(token) ?? throw new EndOfStreamException();
            var message = JsonNode.Parse(line) ?? throw new InvalidDataException();
            if (message["method"] is not null)
            {
                // Never grant access to the filesystem, terminal or tools.
                if (message["id"] is { } requestId)
                    await SendAsync(new { jsonrpc = "2.0", id = requestId,
                        error = new { code = -32601, message = "Unsupported client method" } }, token);
                else if (answer != null)
                    AppendChunk(message, sessionId!, answer);
                continue;
            }
            if ((int?)message["id"] != id)
                continue;
            return message["result"] ?? throw new InvalidOperationException(
                $"Kiro CLI failed during {method}. Check your CLI version, login and usage limits.");
        }
    }

    internal static void AppendChunk(JsonNode message, string sessionId, StringBuilder answer)
    {
        if ((string?)message["method"] != "session/update" ||
            (string?)message["params"]?["sessionId"] != sessionId)
            return;
        var update = message["params"]?["update"];
        if ((string?)update?["sessionUpdate"] == "agent_message_chunk" &&
            (string?)update?["content"]?["type"] == "text")
            answer.Append((string?)update?["content"]?["text"]);
    }

    private Task SendAsync(object message, CancellationToken token) =>
        _process.Input.WriteLineAsync(JsonSerializer.Serialize(message).AsMemory(), token);

    public void Dispose() => _process.Dispose();
}
