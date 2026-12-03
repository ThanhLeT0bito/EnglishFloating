using System.Text;
using System.Text.Json;

namespace PteFloatingSentence.Core;

/// <summary>Audio source channel: 0 = meeting (system loopback), 1 = microphone.</summary>
public enum TranscriptSource
{
    Meeting = 0,
    Microphone = 1,
}

/// <summary>One recognised word. <paramref name="Speaker"/> is -1 when the engine has no diarization.</summary>
public sealed record TranscriptWord(string Text, double Start, double End, int Speaker = -1);

/// <summary>A recognition result from an engine for one source.</summary>
public sealed record TranscriptResult(TranscriptSource Source, bool IsFinal, IReadOnlyList<TranscriptWord> Words);

public sealed record TranscriptLine(TranscriptSource Source, int Speaker, string Text, double Start, double End, bool IsFinal)
{
    public string Label => Source == TranscriptSource.Microphone
        ? "Room/Me"
        : Speaker >= 0 ? $"Speaker {Speaker + 1}" : "Meeting";
}

/// <summary>
/// Turns streaming partial/final word results into display lines.
/// A new line starts when the source or speaker changes, or after a pause.
/// </summary>
public sealed class TranscriptBuilder
{
    private readonly List<LineDraft> _final = [];
    private readonly Dictionary<TranscriptSource, IReadOnlyList<TranscriptWord>> _partial = [];

    public TranscriptBuilder(double pauseBreakSeconds = 1.2)
    {
        PauseBreakSeconds = pauseBreakSeconds;
    }

    public double PauseBreakSeconds { get; }

    public void Apply(TranscriptResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (!result.IsFinal)
        {
            _partial[result.Source] = result.Words;
            return;
        }

        _partial.Remove(result.Source);
        Append(_final, result.Source, result.Words);
    }

    public void Clear()
    {
        _final.Clear();
        _partial.Clear();
    }

    /// <summary>Final lines followed by the in-progress (partial) lines.</summary>
    public IReadOnlyList<TranscriptLine> Lines
    {
        get
        {
            var lines = _final.Select(d => d.ToLine(isFinal: true)).ToList();
            foreach (var (source, words) in _partial.OrderBy(p => p.Key))
            {
                var drafts = new List<LineDraft>();
                Append(drafts, source, words);
                lines.AddRange(drafts.Select(d => d.ToLine(isFinal: false)));
            }
            return lines;
        }
    }

    public IReadOnlyList<TranscriptLine> FinalLines => _final.Select(d => d.ToLine(isFinal: true)).ToList();

    /// <summary>Plain text with optional timestamps, final lines only.</summary>
    public string ToPlainText(bool withTimestamps)
    {
        var sb = new StringBuilder();
        foreach (var line in _final.Select(d => d.ToLine(true)))
        {
            if (withTimestamps)
            {
                sb.Append('[').Append(TimeSpan.FromSeconds(line.Start).ToString(@"hh\:mm\:ss")).Append("] ");
            }
            sb.Append(line.Label).Append(": ").AppendLine(line.Text);
        }
        return sb.ToString();
    }

    private void Append(List<LineDraft> lines, TranscriptSource source, IReadOnlyList<TranscriptWord> words)
    {
        foreach (var word in words)
        {
            if (string.IsNullOrWhiteSpace(word.Text))
            {
                continue;
            }

            var last = lines.LastOrDefault(l => l.Source == source);
            var isLatest = lines.Count > 0 && ReferenceEquals(lines[^1], last);
            var sameSpeaker = last is not null && last.Speaker == word.Speaker;
            var noPause = last is not null && word.Start - last.End <= PauseBreakSeconds;

            if (last is not null && isLatest && sameSpeaker && noPause)
            {
                last.Add(word);
            }
            else
            {
                var draft = new LineDraft(source, word.Speaker, word.Start);
                draft.Add(word);
                lines.Add(draft);
            }
        }
    }

    private sealed class LineDraft(TranscriptSource source, int speaker, double start)
    {
        private readonly List<string> _words = [];

        public TranscriptSource Source { get; } = source;
        public int Speaker { get; } = speaker;
        public double Start { get; } = start;
        public double End { get; private set; } = start;

        public void Add(TranscriptWord word)
        {
            _words.Add(word.Text.Trim());
            End = Math.Max(End, word.End);
        }

        public TranscriptLine ToLine(bool isFinal) =>
            new(Source, Speaker, string.Join(' ', _words), Start, End, isFinal);
    }
}

/// <summary>Parses Deepgram live (WebSocket) "Results" messages.</summary>
public static class DeepgramResponseParser
{
    /// <summary>Returns null for non-result messages (Metadata, SpeechStarted, UtteranceEnd, …) or bad JSON.</summary>
    public static TranscriptResult? Parse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (!root.TryGetProperty("type", out var type) || type.GetString() != "Results")
            {
                return null;
            }

            var source = TranscriptSource.Meeting;
            if (root.TryGetProperty("channel_index", out var index)
                && index.ValueKind == JsonValueKind.Array
                && index.GetArrayLength() > 0
                && index[0].GetInt32() == (int)TranscriptSource.Microphone)
            {
                source = TranscriptSource.Microphone;
            }

            var isFinal = root.TryGetProperty("is_final", out var f) && f.ValueKind == JsonValueKind.True;

            var words = new List<TranscriptWord>();
            if (root.TryGetProperty("channel", out var channel)
                && channel.TryGetProperty("alternatives", out var alts)
                && alts.ValueKind == JsonValueKind.Array
                && alts.GetArrayLength() > 0
                && alts[0].TryGetProperty("words", out var wordArray))
            {
                foreach (var w in wordArray.EnumerateArray())
                {
                    var text = w.TryGetProperty("punctuated_word", out var pw) ? pw.GetString()
                        : w.TryGetProperty("word", out var ww) ? ww.GetString() : null;
                    if (string.IsNullOrWhiteSpace(text))
                    {
                        continue;
                    }

                    words.Add(new TranscriptWord(
                        text,
                        w.TryGetProperty("start", out var s) ? s.GetDouble() : 0,
                        w.TryGetProperty("end", out var e) ? e.GetDouble() : 0,
                        w.TryGetProperty("speaker", out var sp) ? sp.GetInt32() : -1));
                }
            }

            return new TranscriptResult(source, isFinal, words);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>A saved recording (one Record → Stop session).</summary>
public sealed record TranscriptRecording(
    Guid Id,
    string Name,
    DateTimeOffset CreatedAt,
    double DurationSeconds,
    IReadOnlyList<TranscriptLine> Lines,
    string? Summary = null);

/// <summary>User options for the Live Transcript page. Default: Windows system audio only.</summary>
public sealed record LiveTranscriptOptions(
    bool IncludeMicrophone = false,
    bool IncludeSystemAudio = true,
    string? MeetingDeviceId = null,
    string? MicrophoneDeviceId = null,
    double FontSize = 16)
{
    public static LiveTranscriptOptions Default { get; } = new();

    public LiveTranscriptOptions Normalize() => this with
    {
        FontSize = double.IsFinite(FontSize) ? Math.Clamp(FontSize, 10, 40) : 16,
        MeetingDeviceId = string.IsNullOrWhiteSpace(MeetingDeviceId) ? null : MeetingDeviceId,
        MicrophoneDeviceId = string.IsNullOrWhiteSpace(MicrophoneDeviceId) ? null : MicrophoneDeviceId,
    };
}

public static class TranscriptRecordingRules
{
    public const int MaxNameLength = 80;

    public static string DefaultName(DateTimeOffset createdAt) =>
        $"Meeting {createdAt.LocalDateTime:yyyy-MM-dd HH:mm}";

    /// <summary>Trims, collapses whitespace, caps length; empty → <paramref name="fallback"/>.</summary>
    public static string NormalizeName(string? name, string fallback)
    {
        var cleaned = string.Join(' ', (name ?? string.Empty)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        cleaned = new string(cleaned.Where(c => !char.IsControl(c)).ToArray());
        if (cleaned.Length == 0)
        {
            return fallback;
        }
        return cleaned.Length > MaxNameLength ? cleaned[..MaxNameLength].TrimEnd() : cleaned;
    }

    /// <summary>File-name safe version of a recording name for export.</summary>
    public static string ToFileName(string name)
    {
        var invalid = new HashSet<char>(Path.GetInvalidFileNameChars());
        var safe = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim(' ', '.');
        return (safe.Length == 0 ? "transcript" : safe) + ".txt";
    }

    public static string ToPlainText(TranscriptRecording recording, bool withTimestamps = true)
    {
        var sb = new StringBuilder();
        sb.AppendLine(recording.Name);
        sb.AppendLine($@"{recording.CreatedAt.LocalDateTime:yyyy-MM-dd HH:mm} · {TimeSpan.FromSeconds(recording.DurationSeconds):hh\:mm\:ss}");
        sb.AppendLine();
        foreach (var line in recording.Lines)
        {
            if (withTimestamps)
            {
                sb.Append('[').Append(TimeSpan.FromSeconds(line.Start).ToString(@"hh\:mm\:ss")).Append("] ");
            }
            sb.Append(line.Label).Append(": ").AppendLine(line.Text);
        }
        return sb.ToString();
    }
}
