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
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(onEnded);
        ArgumentNullException.ThrowIfNull(onError);
        lock (_gate) ObjectDisposedException.ThrowIf(_disposed, this);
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
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                process.Start();
                _process = process;
            }
        }
        catch (Exception error)
        {
            lock (_gate) { if (ReferenceEquals(_process, process)) _process = null; }
            process.Dispose();
            if (error is ObjectDisposedException) throw;
            onError(error);
        }
        return Task.CompletedTask;
    }

    public void Stop()
    {
        lock (_gate) StopLocked();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            StopLocked();
        }
    }

    private void StopLocked()
    {
        var process = _process;
        _process = null;
        if (process is null) return;
        try { if (!process.HasExited) process.Kill(); }
        catch { /* already finished */ }
    }

    private static int SafeExitCode(Process process)
    {
        try { return process.ExitCode; }
        catch { return -1; }
    }
}
