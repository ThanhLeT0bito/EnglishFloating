using System.Security.Cryptography;
using System.Text.Json;

namespace PteFloatingSentence.Windows.Infrastructure;

/// <summary>
/// macOS counterpart of the Windows lookup cache. DPAPI does not exist here, so answers are files only the current
/// user can read, next to the settings file that already holds the same sentences.
/// </summary>
internal sealed class CliResponseCache
{
    private const UnixFileMode OwnerOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    private readonly string _directory;

    public CliResponseCache(string? directory = null) =>
        _directory = directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "EnglishFloating", "ai-cache");

    internal async Task<T> GetAsync<T>(object request, Func<Task<string>> generate, Func<string, T> parse, CancellationToken token, bool refresh = false)
    {
        token.ThrowIfCancellationRequested();
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(request)));
        var path = Path.Combine(_directory, hash + ".json");
        try
        {
            if (!refresh && File.GetLastWriteTimeUtc(path) > DateTime.UtcNow.AddDays(-30))
                return parse(await File.ReadAllTextAsync(path, token));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or JsonException) { }

        var json = await generate();
        var result = parse(json);
        var temp = Path.Combine(_directory, $"{Guid.NewGuid():N}.tmp");
        try
        {
            var directory = Directory.CreateDirectory(_directory);
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = OwnerOnly;
            await using (var writer = new StreamWriter(temp, options))
                await writer.WriteAsync(json.AsMemory(), token);
            File.Move(temp, path, overwrite: true);
            foreach (var old in directory.EnumerateFiles("*.json").OrderByDescending(f => f.LastWriteTimeUtc).Skip(256))
                old.Delete();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        finally
        {
            try { File.Delete(temp); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        return result;
    }
}
