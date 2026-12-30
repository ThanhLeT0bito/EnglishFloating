using Avalonia;
using static PteFloatingSentence.Mac.SettingsUi;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PteFloatingSentence.Core;
using PteFloatingSentence.Mac.Infrastructure;

namespace PteFloatingSentence.Mac;

/// <summary>Picks the AI provider for each feature and stores one API key per provider in the Keychain.</summary>
public sealed partial class AiSettingsPage : StackPanel
{
    private static readonly IBrush Muted = Brush.Parse("#FF94A3B8");

    private readonly MacAppController _controller;
    private readonly IReadOnlyDictionary<AiProvider, MacKeychainApiKeyStore> _stores;
    private readonly Dictionary<AiProvider, TextBlock> _status = [];
    private readonly Dictionary<AiProvider, RadioButton> _radios = [];
    private readonly TextBlock _warning = new() { Foreground = Brush.Parse("#FFFCA5A5"), TextWrapping = TextWrapping.Wrap };
    private bool _loading;

    public AiSettingsPage(MacAppController controller, IReadOnlyDictionary<AiProvider, MacKeychainApiKeyStore> stores)
    {
        _controller = controller;
        _stores = stores;
        Spacing = 14;
        var radios = Flow();
        foreach (var provider in new[] { AiProvider.Gemini, AiProvider.Groq, AiProvider.Claude, AiProvider.ClaudeCli, AiProvider.KiroCli })
        {
            var radio = new RadioButton { Content = provider switch { AiProvider.Groq => "Groq (free, fast)", AiProvider.Claude => "Claude (paid API)", AiProvider.ClaudeCli => "Claude Code CLI", AiProvider.KiroCli => "Kiro CLI", _ => "Gemini" }, GroupName = "ai-provider" };
            radio.IsCheckedChanged += (_, _) =>
            {
                if (_loading || radio.IsChecked != true) return;
                _controller.Update(_controller.Settings with { AiProvider = provider });
            };
            _radios[provider] = radio;
            radios.Children.Add(radio);
        }
        _cliModelPanel = Column(Hint("Claude CLI model (optional, blank uses the CLI default)"), Left(_cliModel));
        Children.Add(BuildRoutingCard(radios));
        foreach (var provider in new[] { AiProvider.Gemini, AiProvider.Groq, AiProvider.Claude })
            Children.Add(BuildKeySection(provider));
        Children.Add(BuildUsageCard());
        Children.Add(Hint("Keys are stored in macOS Keychain. The app requests the saved key when a feature needs it."));
        void OnControllerChanged(object? _, EventArgs __) => Refresh();
        // Look for CLIs whenever the page appears: on navigation, and when a hidden Settings window opens again.
        Window? window = null;
        void OnWindowOpened(object? _, EventArgs __) => RefreshProviders();
        AttachedToVisualTree += (_, _) =>
        {
            _controller.Changed += OnControllerChanged;
            window = TopLevel.GetTopLevel(this) as Window;
            if (window != null) window.Opened += OnWindowOpened;
            RefreshProviders();
        };
        DetachedFromVisualTree += (_, _) =>
        {
            _controller.Changed -= OnControllerChanged;
            if (window != null) window.Opened -= OnWindowOpened;
            window = null;
        };
        RefreshProviders();
    }

    private Control BuildKeySection(AiProvider provider)
    {
        var input = new TextBox { PasswordChar = '•', PlaceholderText = $"{provider} API key" };
        var status = new TextBlock { Foreground = Muted, TextWrapping = TextWrapping.Wrap };
        input.Name = provider + "Key";
        _status[provider] = status;
        var save = new Button { Content = "Save key", Margin = new Thickness(0, 0, 8, 0) };
        save.Click += (_, _) =>
        {
            try
            {
                var key = input.Text?.Trim() ?? string.Empty;
                if (key.Length == 0) { status.Text = "Enter a key before saving."; return; }
                _stores[provider].Save(key);
                _controller.Update(AiProviderRules.WithKeyConfigured(_controller.Settings, provider, true));
                input.Text = string.Empty;
                status.Text = "Key saved in Keychain.";
            }
            catch (Exception error) { status.Text = error.Message; }
        };
        var remove = new Button { Content = "Clear key", Classes = { "secondary" } };
        remove.Click += (_, _) =>
        {
            try
            {
                _stores[provider].Clear();
                input.Text = string.Empty;
                _controller.Update(AiProviderRules.WithKeyConfigured(_controller.Settings, provider, false));
                status.Text = "Key removed.";
            }
            catch (Exception error) { status.Text = error.Message; }
        };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        buttons.Children.Add(save);
        buttons.Children.Add(remove);
        var description = provider switch
        {
            AiProvider.Gemini => "Use an API key from Google AI Studio.",
            AiProvider.Groq => "Get a key from console.groq.com/keys. Free accounts have daily limits.",
            _ => "Use a key from the Claude Console. API usage is billed separately from a Claude subscription."
        };
        status.FontSize = 12;
        var title = provider == AiProvider.Gemini ? "Gemini API integration" : $"{provider} API key";
        return PanelCard(Column(Heading(title), Hint(description), Pair(input, buttons), status));
    }

    private void Refresh()
    {
        _loading = true;
        try
        {
            var settings = _controller.Settings;
            var selected = AiProviderRules.Normalize(settings.AiProvider);
            foreach (var (provider, radio) in _radios) radio.IsChecked = provider == selected;
            foreach (var (provider, status) in _status)
            {
                if (string.IsNullOrEmpty(status.Text) || status.Text is "Key configured." or "No key configured.")
                    status.Text = AiProviderRules.IsKeyConfigured(settings, provider) ? "Key configured." : "No key configured.";
            }
            RefreshRouting(settings);
            _warning.Text = IsCli(selected) || AiProviderRules.IsKeyConfigured(settings, selected)
                ? string.Empty
                : $"Add a {selected} API key below to use {selected}.";
            _warning.IsVisible = _warning.Text.Length > 0;
        }
        finally { _loading = false; }
    }
}
