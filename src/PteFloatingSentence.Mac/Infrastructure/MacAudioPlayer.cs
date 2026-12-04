using System.Diagnostics;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Mac.Infrastructure;

/// <summary>Plays an audio file with the macOS built-in <c>afplay</c> tool.</summary>
public sealed class MacAudioPlayer : IAudioPlayer
{
    private readonly object _gate = new();
    private Process? _process;
    private bool _disposed;

    public bool IsPlaying
    {
        get { lock (_gate) return _process is { HasExited: false }; }
    }

    public Task PlayFileAsync(string filePath, Action onEnded, Action<Exception> onError)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(onEnded);
        ArgumentNullException.ThrowIfNull(onError);
        Stop();

        var info = new ProcessStartInfo("/usr/bin/afplay") { UseShellExecute = false, CreateNoWindow = true };
        info.ArgumentList.Add(filePath);
        var process = new Process { StartInfo = info, EnableRaisingEvents = true };
        process.Exited += (_, _) =>
        {
            bool stoppedByUs;
            lock (_gate)
            {
                stoppedByUs = !ReferenceEquals(_process, process);
                if (!stoppedByUs) _process = null;
            }
            var exitCode = SafeExitCode(process);
            process.Dispose();
            if (stoppedByUs) return;
            if (exitCode == 0) onEnded();
            else onError(new InvalidOperationException($"Audio playback failed (afplay exit code {exitCode})."));
        };
        try
        {
            lock (_gate) _process = process;
            process.Start();
        }
        catch (Exception error)
        {
            lock (_gate) { if (ReferenceEquals(_process, process)) _process = null; }
            process.Dispose();
            onError(error);
        }
        return Task.CompletedTask;
    }

    public void Stop()
    {
        Process? process;
        lock (_gate)
        {
            process = _process;
            _process = null;
        }
        if (process is null) return;
        try { if (!process.HasExited) process.Kill(); }
        catch { /* already finished */ }
    }

    public void Dispose()
    {
        _disposed = true;
        Stop();
    }

    private static int SafeExitCode(Process process)
    {
        try { return process.ExitCode; }
        catch { return -1; }
    }
}
