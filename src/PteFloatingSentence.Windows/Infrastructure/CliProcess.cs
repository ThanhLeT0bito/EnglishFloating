using System.Diagnostics;
using System.IO;
using System.Text;
using PteFloatingSentence.Core;

namespace PteFloatingSentence.Windows.Infrastructure;

internal static class CliExecutable
{
    public static string? Find(AiProvider provider)
    {
        var localBin = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "bin");
        var kiroBin = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kiro-Cli");
        return Find(provider, localBin, kiroBin, SearchPaths());
    }

    // The running app's PATH may predate an install. Also check the latest Windows PATH on a rescan.
    private static IEnumerable<string> SearchPaths()
    {
        foreach (var scope in new[] { EnvironmentVariableTarget.Process, EnvironmentVariableTarget.User, EnvironmentVariableTarget.Machine })
        {
            var paths = Environment.GetEnvironmentVariable("PATH", scope) ?? "";
            foreach (var entry in paths.Split(';', StringSplitOptions.RemoveEmptyEntries))
                yield return Environment.ExpandEnvironmentVariables(entry.Trim().Trim('"'));
        }
    }

    internal static string? Find(AiProvider provider, string localBin, string kiroBin, IEnumerable<string> paths)
    {
        if (provider is not (AiProvider.ClaudeCli or AiProvider.KiroCli)) return null;
        var claude = provider == AiProvider.ClaudeCli;
        var name = claude ? "claude.exe" : "kiro-cli.exe";
        return paths.Prepend(claude ? localBin : kiroBin)
            .Where(Path.IsPathFullyQualified)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(dir => Path.Combine(dir, name)).FirstOrDefault(File.Exists);
    }
}

internal sealed partial class CliProcess : IDisposable
{
    private readonly Process _process;
    public string DirectoryPath { get; }
    public bool Exited => _process.HasExited;
    public StreamReader Output => _process.StandardOutput;
    public StreamWriter Input => _process.StandardInput;

    public CliProcess(AiProvider provider, string executable, params string[] arguments)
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
        ConfigureEnvironment(provider, start.Environment);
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
