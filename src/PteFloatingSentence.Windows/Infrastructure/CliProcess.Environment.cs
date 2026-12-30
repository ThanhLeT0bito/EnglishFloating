using PteFloatingSentence.Core;

namespace PteFloatingSentence.Windows.Infrastructure;

/// <summary>Shared with the macOS app, which has its own process launcher.</summary>
internal sealed partial class CliProcess
{
    // ProcessStartInfo owns a copy. Never change the app's environment or Kiro's credentials.
    internal static void ConfigureEnvironment(AiProvider provider, IDictionary<string, string?> environment)
    {
        if (provider != AiProvider.ClaudeCli) return;
        string[] overrides =
        [
            "ANTHROPIC_BASE_URL", "ANTHROPIC_AUTH_TOKEN", "ANTHROPIC_API_KEY", "ANTHROPIC_CUSTOM_HEADERS",
            "ANTHROPIC_MODEL", "ANTHROPIC_DEFAULT_SONNET_MODEL", "ANTHROPIC_DEFAULT_OPUS_MODEL",
            "ANTHROPIC_DEFAULT_HAIKU_MODEL", "CLAUDE_CODE_SUBAGENT_MODEL", "CLAUDE_CODE_OAUTH_TOKEN",
            "CLAUDE_CODE_OAUTH_TOKEN_FD", "CLAUDE_CODE_API_KEY_FILE_DESCRIPTOR",
            "CLAUDE_CODE_USE_BEDROCK", "CLAUDE_CODE_USE_VERTEX", "CLAUDE_CODE_USE_FOUNDRY"
        ];
        foreach (var key in overrides)
            environment.Remove(key);
    }
}
