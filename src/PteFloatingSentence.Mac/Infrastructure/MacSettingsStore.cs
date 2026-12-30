using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using PteFloatingSentence.Core;

namespace PteFloatingSentence.Mac.Infrastructure;

public sealed class MacSettingsStore
{
    private static readonly Regex Color8Pattern = new("^#[0-9A-Fa-f]{8}$", RegexOptions.Compiled);
    private static readonly Regex Color6Pattern = new("^#[0-9A-Fa-f]{6}$", RegexOptions.Compiled);
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    private static AppSettings NewDefault() => StudyListRules.CreateDefault("Open Settings to add your first sentence.");

    // Only a new install guesses: an unreadable or corrupt file belongs to someone who already had Vietnamese.
    private static AppSettings NewInstall() =>
        NewDefault() with { NativeLanguage = MeaningLanguages.FromCulture(CultureInfo.CurrentUICulture) };

    public MacSettingsStore(string? filePath = null)
    {
        FilePath = filePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "EnglishFloating",
            "settings.json");
    }

    public string FilePath { get; }

    public AppSettings Load()
    {
        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath));
            return settings is null ? NewDefault() : Normalize(settings);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return NewInstall();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return NewDefault();
        }
    }

    public async Task<AppSettings> LoadAsync()
    {
        try
        {
            var json = await File.ReadAllTextAsync(FilePath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json);
            return settings is null ? NewDefault() : Normalize(settings);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return NewInstall();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return NewDefault();
        }
    }

    public async Task SaveAsync(AppSettings settings)
    {
        var fullPath = Path.GetFullPath(FilePath);
        var directory = Path.GetDirectoryName(fullPath)
            ?? throw new InvalidOperationException("Settings file must have a directory.");
        Directory.CreateDirectory(directory);
        var temporaryPath = Path.Combine(directory, $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            await File.WriteAllTextAsync(temporaryPath, JsonSerializer.Serialize(Normalize(settings), WriteOptions));
            File.Move(temporaryPath, fullPath, overwrite: true);
        }
        finally
        {
            try { if (File.Exists(temporaryPath)) File.Delete(temporaryPath); }
            catch { /* best-effort cleanup */ }
        }
    }

    private static AppSettings Normalize(AppSettings settings)
    {
        var defaults = AppSettings.Default;
        var normalized = StudyListRules.Normalize(settings);
        normalized = normalized with
        {
            Sentence = StudyListRules.NormalizeSentence(normalized.Sentence),
            FontSize = normalized.FontSize is >= 12 and <= 96 ? normalized.FontSize : defaults.FontSize,
            AiRouting = normalized.AiRouting ?? new(),
            ClaudeCliModel = normalized.ClaudeCliModel?.Trim() ?? string.Empty,
            AiProvider = AiProviderRules.Normalize(normalized.AiProvider),
            PracticeAudioDelaySeconds = PracticeAudioDelay.Normalize(normalized.PracticeAudioDelaySeconds),
            BackgroundOpacity = normalized.BackgroundOpacity is >= 0 and <= 1 ? normalized.BackgroundOpacity : defaults.BackgroundOpacity,
            TextColor = NormalizeColor(normalized.TextColor, defaults.TextColor)
        };
        return VocabularyCheckRules.Normalize(WritingTopicRules.Normalize(normalized));
    }

    private static string NormalizeColor(string? value, string fallback)
    {
        if (string.IsNullOrWhiteSpace(value)) return fallback;
        var trimmed = value.Trim();
        if (Color8Pattern.IsMatch(trimmed)) return trimmed.ToUpperInvariant();
        if (Color6Pattern.IsMatch(trimmed)) return "#FF" + trimmed[1..].ToUpperInvariant();
        return fallback;
    }
}
