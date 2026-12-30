using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;
using static PteFloatingSentence.Mac.SettingsUi;

namespace PteFloatingSentence.Mac;

/// <summary>Single provider or one provider and model per feature. Every change applies immediately.</summary>
public sealed partial class AiSettingsPage
{
    private static readonly AiFeature[] Features = Enum.GetValues<AiFeature>();
    private static readonly string[] ProviderLabels = ["Gemini API", "Groq API", "Claude API", "Claude CLI", "Kiro CLI"];
    private static readonly string[] PresetLabels = ["Balanced", "Economy", "Subscription First", "Quality First", "Custom"];

    private readonly RadioButton _single = new() { Name = "SingleMode", Content = "Single provider", GroupName = "ai-routing" };
    private readonly RadioButton _hybrid = new() { Name = "HybridMode", Content = "Hybrid", GroupName = "ai-routing" };
    private readonly StackPanel _singlePanel = Column();
    private readonly StackPanel _hybridPanel = Column();
    private readonly ComboBox _preset = new() { Name = "RoutingPreset", Width = 205, ItemsSource = PresetLabels };
    private readonly Dictionary<AiFeature, (ComboBox Provider, ComboBox Model)> _routes = [];
    private readonly TextBlock _routeWarning = Copy("", 12, Warning);
    private readonly CheckBox _fallback = new() { Content = "Allow one CLI fallback (Kiro or Claude Haiku)" };
    private readonly CheckBox _apiFallback = new() { Content = "Prefer Groq API fallback when possible (may incur charges)" };
    private readonly TextBlock _cliStatus = Hint("");
    private readonly TextBox _cliModel = new() { Name = "ClaudeCliModel", MaxLength = 128, Width = 260, PlaceholderText = "CLI default" };
    private readonly StackPanel _cliModelPanel;
    private readonly TextBlock _usage = Hint("");

    private static bool IsCli(AiProvider provider) => provider is AiProvider.ClaudeCli or AiProvider.KiroCli;

    /// <summary>Whether a CLI is installed. Tests replace it to be independent of the machine.</summary>
    internal Func<AiProvider, bool> CliInstalled { get; set; } = provider => CliExecutable.Find(provider) != null;

    private void UpdateRouting(Func<AiRouting, AiRouting> change)
    {
        if (!_loading) _controller.Update(_controller.Settings with { AiRouting = change(_controller.Settings.AiRouting) });
    }

    private Control BuildRoutingCard(Control providers)
    {
        _single.IsCheckedChanged += (_, _) => { if (_single.IsChecked == true) UpdateRouting(r => r with { Hybrid = false }); };
        _hybrid.IsCheckedChanged += (_, _) => { if (_hybrid.IsChecked == true) UpdateRouting(r => r with { Hybrid = true }); };
        _fallback.IsCheckedChanged += (_, _) => UpdateRouting(r => r with { AllowFallback = _fallback.IsChecked == true });
        _apiFallback.IsCheckedChanged += (_, _) => UpdateRouting(r => r with { AllowApiFallback = _apiFallback.IsChecked == true });
        _preset.SelectionChanged += (_, _) =>
        {
            if (_preset.SelectedIndex < 0) return;
            var preset = (AiPreset)_preset.SelectedIndex;
            UpdateRouting(r => r with
            {
                Preset = preset,
                Custom = preset == AiPreset.Custom && r.Custom == null ? Features.ToDictionary(f => f, r.Route) : r.Custom
            });
        };
        void SaveModel()
        {
            var model = _cliModel.Text?.Trim() ?? "";
            if (!_loading && model != _controller.Settings.ClaudeCliModel)
                _controller.Update(_controller.Settings with { ClaudeCliModel = model });
        }
        _cliModel.LostFocus += (_, _) => SaveModel();
        _cliModel.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) SaveModel(); };

        _singlePanel.Children.Add(Hint("Choose a provider for all AI features. CLI providers use your local CLI account and its quota."));
        _singlePanel.Children.Add(providers);
        _singlePanel.Children.Add(_cliStatus);
        _singlePanel.Children.Add(_cliModelPanel);
        _singlePanel.Children.Add(_warning);

        _hybridPanel.Children.Add(Hint("Choose a provider and model for each feature. Writing routes also apply to PTE Writing and PTE Skills."));
        _hybridPanel.Children.Add(Flow(Copy("Preset"), _preset));
        _hybridPanel.Children.Add(RouteRow(Hint("Feature"), Hint("Provider"), Hint("Model")));
        foreach (var feature in Features)
        {
            var name = Regex.Replace(feature.ToString(), "(?<!^)[A-Z]", " $0");
            var provider = new ComboBox { Name = feature + "Provider", ItemsSource = ProviderLabels, HorizontalAlignment = HorizontalAlignment.Stretch };
            var model = new ComboBox { Name = feature + "Model", HorizontalAlignment = HorizontalAlignment.Stretch };
            AutomationProperties.SetName(provider, name + " provider");
            AutomationProperties.SetName(model, name + " model");
            provider.SelectionChanged += (_, _) =>
            {
                if (_loading || provider.SelectedIndex < 0) return;
                var chosen = (AiProvider)provider.SelectedIndex;
                ChangeRoute(feature, new AiRoute(chosen, AiRouting.Models(chosen)[0]));
            };
            model.SelectionChanged += (_, _) =>
            {
                if (!_loading && model.SelectedItem is string chosen)
                    ChangeRoute(feature, new AiRoute((AiProvider)provider.SelectedIndex, chosen));
            };
            _routes[feature] = (provider, model);
            _hybridPanel.Children.Add(RouteRow(Copy(name), provider, model));
        }
        _hybridPanel.Children.Add(_routeWarning);
        _hybridPanel.Children.Add(_fallback);
        _hybridPanel.Children.Add(_apiFallback);
        return PanelCard(Column(Heading("AI provider"), Hint("Your selection applies immediately."),
            Flow(_single, _hybrid), _singlePanel, _hybridPanel), true);
    }

    private Control BuildUsageCard() => PanelCard(Column(
        Pair(Heading("AI usage   ·   this session"), Command("Refresh", () => _usage.Text = AiUsage.Summary())), _usage));

    private static Grid RouteRow(Control name, Control provider, Control model)
    {
        var row = new Grid { ColumnDefinitions = new("1.25*,1*,1.45*"), ColumnSpacing = 8 };
        Grid.SetColumn(provider, 1);
        Grid.SetColumn(model, 2);
        row.Children.Add(name);
        row.Children.Add(provider);
        row.Children.Add(model);
        return row;
    }

    private void ChangeRoute(AiFeature feature, AiRoute route) => UpdateRouting(r =>
    {
        var routes = Features.ToDictionary(f => f, r.Route);
        routes[feature] = route;
        return r with { Preset = AiPreset.Custom, Custom = routes };
    });

    private void RefreshRouting(AppSettings settings)
    {
        var routing = settings.AiRouting;
        _single.IsChecked = !routing.Hybrid;
        _hybrid.IsChecked = routing.Hybrid;
        _singlePanel.IsVisible = !routing.Hybrid;
        _hybridPanel.IsVisible = routing.Hybrid;
        _preset.SelectedIndex = (int)routing.Preset;
        _fallback.IsChecked = routing.AllowFallback;
        _apiFallback.IsChecked = routing.AllowApiFallback;
        _apiFallback.IsEnabled = routing.AllowFallback;
        foreach (var (feature, (provider, model)) in _routes)
        {
            var route = routing.Route(feature);
            provider.SelectedIndex = (int)route.Provider;
            var models = AiRouting.Models(route.Provider);
            if (!Equals(model.Tag, route.Provider))
            {
                model.ItemsSource = models;
                model.Tag = route.Provider;
            }
            model.SelectedItem = models.Contains(route.Model) ? route.Model : null;
        }
        var selected = AiProviderRules.Normalize(settings.AiProvider);
        _cliStatus.IsVisible = IsCli(selected);
        _cliModelPanel.IsVisible = selected == AiProvider.ClaudeCli;
        if (!_cliModel.IsFocused) _cliModel.Text = settings.ClaudeCliModel;
        var cliName = selected == AiProvider.ClaudeCli ? "Claude Code" : "Kiro CLI";
        _cliStatus.Text = !IsCli(selected) ? "" : CliInstalled(selected)
            ? selected == AiProvider.ClaudeCli
                ? "Claude Code detected. Uses your local Claude login and quota. Sign in with claude auth login."
                : "Kiro CLI detected. Uses CLI credentials and endpoint. CLI usage may incur charges."
            : $"Cannot find {cliName}. Install it and sign in before using AI.";
        _cliStatus.Foreground = IsCli(selected) && !CliInstalled(selected) ? Warning : Subtle;

        var routes = Features.Select(routing.Route).ToList();
        var problems = routes.Select(r => r.Provider).Distinct()
            .Where(p => IsCli(p) ? !CliInstalled(p) : !AiProviderRules.IsKeyConfigured(settings, p))
            .Select(p => p switch
            {
                AiProvider.ClaudeCli => "Install Claude Code and sign in.",
                AiProvider.KiroCli => "Install Kiro CLI and sign in.",
                _ => $"Add a {p} key below."
            }).ToList();
        if (routes.Any(r => !AiRouting.Models(r.Provider).Contains(r.Model))) problems.Add("Select a supported model for each feature.");
        _routeWarning.Text = string.Join("  ", problems);
        _routeWarning.IsVisible = problems.Count > 0;
        _usage.Text = AiUsage.Summary();
    }
}
