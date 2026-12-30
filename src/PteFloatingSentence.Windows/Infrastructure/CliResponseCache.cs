using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace PteFloatingSentence.Windows.Infrastructure;

/// <summary>Only independent lookups opt in. Cache parsed lookups and lessons, never exercises or grading.</summary>
internal sealed class CliResponseCache
{
    private readonly string _directory;
    public CliResponseCache(string? directory = null) =>
        _directory = directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PteFloatingSentence", "CliCache");

    internal async Task<T> GetAsync<T>(object request, Func<Task<string>> generate, Func<string, T> parse, CancellationToken token, bool refresh = false)
    {
        token.ThrowIfCancellationRequested();
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(request)));
        var path = Path.Combine(_directory, hash + ".bin");
        try
        {
            if (!refresh && File.GetLastWriteTimeUtc(path) > DateTime.UtcNow.AddDays(-30))
            {
                var encrypted = await File.ReadAllBytesAsync(path, token);
                var text = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
                return parse(System.Text.Encoding.UTF8.GetString(text));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or CryptographicException
            or InvalidOperationException or JsonException) { }

        var json = await generate();
        var result = parse(json);
        try
        {
            var directory = Directory.CreateDirectory(_directory);
            var bytes = ProtectedData.Protect(System.Text.Encoding.UTF8.GetBytes(json), null, DataProtectionScope.CurrentUser);
            await File.WriteAllBytesAsync(path, bytes, token);
            foreach (var old in directory.EnumerateFiles("*.bin").OrderByDescending(f => f.LastWriteTimeUtc).Skip(256))
                old.Delete();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or CryptographicException) { }
        return result;
    }
}
