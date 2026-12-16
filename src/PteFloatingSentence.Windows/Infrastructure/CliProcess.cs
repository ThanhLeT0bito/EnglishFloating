using System.Diagnostics;
using System.IO;
using System.Text;
using PteFloatingSentence.Core;

namespace PteFloatingSentence.Windows.Infrastructure;

internal static class CliExecutable
{
    public static string? Find(AiProvider provider)
    {
        var claude = provider == AiProvider.ClaudeCli;
        var name = claude ? "claude.exe" : "kiro-cli.exe";
        var directory = claude
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "bin")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kiro-Cli");
        return (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')
            .Prepend(directory).Select(path => path.Trim().Trim('"'))
            .Where(Path.IsPathFullyQualified)
            .Select(path => Path.Combine(path, name)).FirstOrDefault(File.Exists);
    }
}

internal sealed class CliProcess : IDisposable
{
    private readonly Process _process;
    public string DirectoryPath { get; }
    public bool Exited => _process.HasExited;
    public StreamReader Output => _process.StandardOutput;
    public StreamWriter Input => _process.StandardInput;

    public CliProcess(string executable, params string[] arguments)
    {
        DirectoryPath = Directory.CreateTempSubdirectory("EnglishFloating-").FullName;
        var encoding = new UTF8Encoding(false);
        var start = new ProcessStartInfo(executable)
        {
            WorkingDirectory = DirectoryPath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = encoding,
            StandardOutputEncoding = encoding,
            StandardErrorEncoding = encoding
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        // Inherit the same endpoint and credentials as the configured CLI.
        _process = new Process { StartInfo = start };
        try
        {
            _process.Start();
            _process.BeginErrorReadLine(); // Drain diagnostics without logging personal data.
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public async Task<string> RunOnceAsync(string prompt, CancellationToken token)
    {
        using var cancellation = token.Register(Stop);
        var output = Output.ReadToEndAsync(token);
        await Input.WriteAsync(prompt.AsMemory(), token);
        Input.Close();
        await _process.WaitForExitAsync(token);
        var text = await output;
        token.ThrowIfCancellationRequested();
        if (_process.ExitCode != 0 && text.Contains("403", StringComparison.Ordinal))
            throw new InvalidOperationException("Claude Code access denied (403). Check your account and model in AI settings.");
        if (_process.ExitCode != 0 && text.Contains("Failed to authenticate", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Sign in again with claude auth login, then retry.");
        if (_process.ExitCode != 0)
            throw new InvalidOperationException("Claude Code failed. Check your CLI login and usage limits.");
        return text;
    }

    public void Stop()
    {
        try { if (!Exited) _process.Kill(entireProcessTree: true); }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
    }

    public void Dispose()
    {
        Stop();
        _process.Dispose();
        try { Directory.Delete(DirectoryPath); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
