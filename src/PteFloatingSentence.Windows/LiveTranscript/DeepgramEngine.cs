using System.Net.WebSockets;
using System.Text;
using PteFloatingSentence.Core;

namespace PteFloatingSentence.Windows.LiveTranscript;

/// <summary>
/// Deepgram live streaming over WebSocket. 1 source → mono; 2 sources → interleaved stereo with
/// multichannel=true (channel 0 = meeting, 1 = microphone). Diarization gives speaker numbers.
/// </summary>
public sealed class DeepgramEngine : ITranscriptionEngine
{
    private const int SampleRate = 16000;
    private const int MaxReconnects = 3;
    private static readonly TimeSpan SendInterval = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan KeepAliveInterval = TimeSpan.FromSeconds(5);

    private readonly string _apiKey;
    private readonly object _bufferGate = new();
    private readonly Dictionary<TranscriptSource, List<byte>> _buffers = [];
    private IReadOnlyList<TranscriptSource> _sources = [];
    private CancellationTokenSource? _cts;
    private Task? _runTask;
    private ClientWebSocket? _socket;

    public DeepgramEngine(string apiKey)
    {
        _apiKey = apiKey;
    }

    public string Name => "Deepgram";

    public event Action<TranscriptResult>? ResultReceived;
    public event Action<string>? StatusChanged;
    public event Action<Exception>? Faulted;

    public static Uri BuildUri(int channels)
    {
        var query = new StringBuilder("model=nova-3&language=en&encoding=linear16")
            .Append("&sample_rate=").Append(SampleRate)
            .Append("&channels=").Append(channels)
            .Append("&diarize=true&interim_results=true&smart_format=true&punctuate=true&endpointing=300");
        if (channels > 1)
        {
            query.Append("&multichannel=true");
        }
        return new Uri("wss://api.deepgram.com/v1/listen?" + query);
    }

    public async Task StartAsync(IReadOnlyList<TranscriptSource> sources, CancellationToken cancellationToken)
    {
        if (_runTask is not null)
        {
            return;
        }
        _sources = sources.Count == 0 ? [TranscriptSource.Meeting] : sources.OrderBy(s => s).ToList();
        lock (_bufferGate)
        {
            _buffers.Clear();
            foreach (var s in _sources)
            {
                _buffers[s] = [];
            }
        }
        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        // First connect inline so a bad key fails StartAsync (caller falls back to Whisper).
        await ConnectAsync(_cts.Token).ConfigureAwait(false);
        _runTask = Task.Run(() => RunAsync(_cts.Token));
    }

    public void PushAudio(TranscriptSource source, ReadOnlySpan<byte> pcm16)
    {
        lock (_bufferGate)
        {
            if (_buffers.TryGetValue(source, out var buffer))
            {
                // PCM16 → keep whole samples only, so a channel never holds half a sample.
                buffer.AddRange(pcm16[..(pcm16.Length & ~1)].ToArray());
                // Cap ~10 s per source if the socket is stalled.
                var max = SampleRate * 2 * 10;
                if (buffer.Count > max)
                {
                    buffer.RemoveRange(0, buffer.Count - max);
                }
            }
        }
    }

    public async Task StopAsync()
    {
        var cts = _cts;
        var run = _runTask;
        _cts = null;
        _runTask = null;
        if (cts is null)
        {
            return;
        }

        var socket = _socket;
        if (socket is { State: WebSocketState.Open })
        {
            try
            {
                using var closeTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                await SendTextAsync(socket, """{"type":"CloseStream"}""", closeTimeout.Token).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Best effort.
            }
        }

        cts.Cancel();
        if (run is not null)
        {
            try
            {
                await run.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }
        DisposeSocket();
        cts.Dispose();
    }

    public async ValueTask DisposeAsync() => await StopAsync().ConfigureAwait(false);

    private async Task ConnectAsync(CancellationToken token)
    {
        DisposeSocket();
        StatusChanged?.Invoke("Connecting to Deepgram…");
        var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("Authorization", "Token " + _apiKey);
        try
        {
            await socket.ConnectAsync(BuildUri(_sources.Count), token).ConfigureAwait(false);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
        _socket = socket;
        StatusChanged?.Invoke("Listening (Deepgram)");
    }

    private async Task RunAsync(CancellationToken token)
    {
        var failures = 0;
        while (!token.IsCancellationRequested)
        {
            var socket = _socket;
            try
            {
                if (socket is null || socket.State != WebSocketState.Open)
                {
                    await ConnectAsync(token).ConfigureAwait(false);
                    socket = _socket!;
                }

                using var sessionCts = CancellationTokenSource.CreateLinkedTokenSource(token);
                var receive = ReceiveLoopAsync(socket, sessionCts.Token);
                var send = SendLoopAsync(socket, sessionCts.Token);
                var first = await Task.WhenAny(receive, send).ConfigureAwait(false);
                sessionCts.Cancel();
                try
                {
                    await Task.WhenAll(receive, send).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                }
                await first.ConfigureAwait(false); // surface error of the loop that ended first
                failures = 0;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                failures++;
                if (failures > MaxReconnects)
                {
                    Faulted?.Invoke(ex);
                    return;
                }
                StatusChanged?.Invoke($"Reconnecting to Deepgram ({failures}/{MaxReconnects})…");
                await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, failures)), token).ConfigureAwait(false);
            }
            finally
            {
                if (!token.IsCancellationRequested)
                {
                    DisposeSocket();
                }
            }
        }
    }

    private async Task SendLoopAsync(ClientWebSocket socket, CancellationToken token)
    {
        var sinceAudio = TimeSpan.Zero;
        using var timer = new PeriodicTimer(SendInterval);
        while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
        {
            var chunk = TakeInterleaved();
            if (chunk.Length > 0)
            {
                await socket.SendAsync(chunk, WebSocketMessageType.Binary, true, token).ConfigureAwait(false);
                sinceAudio = TimeSpan.Zero;
            }
            else
            {
                sinceAudio += SendInterval;
                if (sinceAudio >= KeepAliveInterval)
                {
                    await SendTextAsync(socket, """{"type":"KeepAlive"}""", token).ConfigureAwait(false);
                    sinceAudio = TimeSpan.Zero;
                }
            }
        }
    }

    /// <summary>Mono: take all. Stereo: take what the meeting source has, pad the mic with silence.</summary>
    private byte[] TakeInterleaved()
    {
        lock (_bufferGate)
        {
            if (_sources.Count == 1)
            {
                var only = _buffers[_sources[0]];
                var data = only.ToArray();
                only.Clear();
                return data;
            }

            var a = _buffers[_sources[0]];
            var b = _buffers[_sources[1]];
            // Normally consume only what both sources have, so the channels stay time-aligned.
            // If one source lags by more than MaxLagBytes (device silent/stalled), pad it with silence.
            const int MaxLagBytes = SampleRate * 2 / 2; // 0.5 s
            var samples = Math.Min(a.Count, b.Count) / 2;
            if (Math.Abs(a.Count - b.Count) > MaxLagBytes)
            {
                samples = Math.Max(a.Count, b.Count) / 2;
            }
            if (samples == 0)
            {
                return [];
            }
            var output = new byte[samples * 4];
            for (var i = 0; i < samples; i++)
            {
                var ai = i * 2;
                output[i * 4] = ai + 1 < a.Count ? a[ai] : (byte)0;
                output[i * 4 + 1] = ai + 1 < a.Count ? a[ai + 1] : (byte)0;
                output[i * 4 + 2] = ai + 1 < b.Count ? b[ai] : (byte)0;
                output[i * 4 + 3] = ai + 1 < b.Count ? b[ai + 1] : (byte)0;
            }
            a.RemoveRange(0, Math.Min(a.Count, samples * 2));
            b.RemoveRange(0, Math.Min(b.Count, samples * 2));
            return output;
        }
    }

    private async Task ReceiveLoopAsync(ClientWebSocket socket, CancellationToken token)
    {
        var buffer = new byte[16 * 1024];
        var message = new StringBuilder();
        while (!token.IsCancellationRequested)
        {
            var result = await socket.ReceiveAsync(buffer, token).ConfigureAwait(false);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                throw new WebSocketException($"Deepgram closed: {result.CloseStatus} {result.CloseStatusDescription}");
            }
            message.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
            if (!result.EndOfMessage)
            {
                continue;
            }
            var parsed = DeepgramResponseParser.Parse(message.ToString());
            message.Clear();
            if (parsed is not null)
            {
                // Without multichannel Deepgram reports channel 0; map it to the single source.
                if (_sources.Count == 1)
                {
                    parsed = parsed with { Source = _sources[0] };
                }
                ResultReceived?.Invoke(parsed);
            }
        }
    }

    private static Task SendTextAsync(ClientWebSocket socket, string text, CancellationToken token) =>
        socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, token);

    private void DisposeSocket()
    {
        var socket = Interlocked.Exchange(ref _socket, null);
        socket?.Abort();
        socket?.Dispose();
    }
}
