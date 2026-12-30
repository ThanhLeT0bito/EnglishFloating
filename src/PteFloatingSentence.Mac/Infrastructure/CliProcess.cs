using System.Diagnostics;
using System.Text;
using PteFloatingSentence.Core;

// The shared CLI clients look these types up in the Windows namespace. This is the macOS counterpart of
// PteFloatingSentence.Windows/Infrastructure/CliProcess.cs, which only knows Windows paths and .exe names.
namespace PteFloatingSentence.Windows.Infrastructure;

internal static class CliExecutable
{
    /// <summary>
    /// Folders the CLIs install to. An app opened from Finder gets a minimal PATH without Homebrew or ~/.local/bin.
    /// </summary>
    internal static IEnumerable<string> SearchPath()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return new[] { Path.Combine(home, ".local", "bin"), Path.Combine(home, ".claude", "local"), "/opt/homebrew/bin", "/usr/local/bin" }
            .Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(':'))
            .Where(Path.IsPathFullyQualified)
            .Distinct();
    }

    public static string? Find(AiProvider provider) =>
        Find(provider == AiProvider.ClaudeCli ? "claude" : "kiro-cli", SearchPath());

    internal static string? Find(string name, IEnumerable<string> folders) =>
        folders.Select(folder => Path.Combine(folder, name)).FirstOrDefault(IsExecutable);

    private static bool IsExecutable(string path)
    {
        const UnixFileMode execute = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
        try { return File.Exists(path) && (OperatingSystem.IsWindows() || (File.GetUnixFileMode(path) & execute) != 0); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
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
        // npm installs of the CLIs are scripts that need to find node themselves.
        start.Environment["PATH"] = string.Join(':', SearchPathWith(Path.GetDirectoryName(executable)));
        _process = new Process { StartInfo = start };
        try
        {
            _process.Start();
            _process.BeginErrorReadLine(); // Drain diagnostics without logging personal data.
        }
        catch
        {
            _process.Dispose();
            DeleteDirectory();
            throw;
        }
    }

    private static IEnumerable<string> SearchPathWith(string? first) =>
        (first is null ? CliExecutable.SearchPath() : CliExecutable.SearchPath().Prepend(first)).Distinct();

    public async Task<string> RunOnceAsync(string prompt, CancellationToken token)
    {
        using var cancellation = token.Register(Stop);
        var output = Output.ReadToEndAsync(token);
        await Input.WriteAsync(prompt.AsMemory(), token);
        Input.Close();
        await _process.WaitForExitAsync(token);
        var text = await output;
        token.ThrowIfCancellationRequested();
        if (_process.ExitCode == 0) return text;
        if (text.Contains("403", StringComparison.Ordinal))
            throw new InvalidOperationException("Claude Code access denied (403). Check your account and model in AI settings.");
        if (text.Contains("Failed to authenticate", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Sign in again with claude auth login, then retry.");
        throw new InvalidOperationException("Claude Code failed. Check your CLI login and usage limits.");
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
        DeleteDirectory();
    }

    private void DeleteDirectory()
    {
        try { Directory.Delete(DirectoryPath, recursive: true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
