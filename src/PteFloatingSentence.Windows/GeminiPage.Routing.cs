using System.Windows;
using System.Windows.Controls;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;
using ComboBox = System.Windows.Controls.ComboBox;
using TextBlock = System.Windows.Controls.TextBlock;

namespace PteFloatingSentence.Windows;

public partial class GeminiPage
{
    private AiRouting _routing = new();
    private bool _loadingRoutes;
    private readonly Func<AiProvider, string?> _findCli;
    private sealed record ProviderChoice(AiProvider Id, string Name);
    private ProviderChoice[] _providers = [];

    private void Rescan_Click(object sender, RoutedEventArgs e) => RefreshProviders();

    internal void RefreshProviders()
    {
        var choices = new List<ProviderChoice>
        {
            new(AiProvider.Gemini, "Gemini API"), new(AiProvider.Groq, "Groq API"), new(AiProvider.Claude, "Claude API")
        };
        void AddCli(AiProvider id, System.Windows.Controls.RadioButton button)
        {
            var installed = _findCli(id) != null;
            button.Visibility = installed ? Visibility.Visible : Visibility.Collapsed;
            if (installed) choices.Add(new(id, button.Content.ToString()!));
        }
        AddCli(AiProvider.ClaudeCli, ClaudeCliProviderButton);
        AddCli(AiProvider.KiroCli, KiroCliProviderButton);
        _providers = choices.ToArray();
        var hasCli = Available(AiProvider.ClaudeCli) || Available(AiProvider.KiroCli);
        CliOptions.Visibility = hasCli ? Visibility.Visible : Visibility.Collapsed;
        FallbackEnabled.Content = hasCli ? "Allow one fallback using an installed CLI" : "Allow one fallback";
        PaidFallback.Content = hasCli ? "Prefer Groq API fallback when possible (may incur charges)"
            : "Allow Groq API fallback (may incur charges)";
        BuildRows();
        UpdateProviderWarning();
    }

    private bool Available(AiProvider provider) => _providers.Any(p => p.Id == provider);
    private static readonly string[] PresetLabels = ["Balanced", "Economy", "Subscription First", "Quality First", "Custom"];

    internal AiRouting Routing => _routing with
    {
        Hybrid = HybridMode.IsChecked == true,
        AllowFallback = FallbackEnabled.IsChecked == true,
        AllowApiFallback = PaidFallback.IsChecked == true
    };

    internal void LoadRouting(AiRouting routing)
    {
        _routing = routing;
        _loadingRoutes = true;
        PresetPicker.ItemsSource = PresetLabels;
        PresetPicker.SelectedIndex = (int)routing.Preset;
        FallbackEnabled.IsChecked = routing.AllowFallback;
        PaidFallback.IsChecked = routing.AllowApiFallback;
        if (routing.Hybrid) HybridMode.IsChecked = true;
        else SingleMode.IsChecked = true;
        _loadingRoutes = false;
        BuildRows();
        UsageText.Text = AiUsage.Summary();
    }

    private void RefreshUsage(object sender, RoutedEventArgs e) => UsageText.Text = AiUsage.Summary();

    private void ModeChanged(object sender, RoutedEventArgs e)
    {
        var hybrid = HybridMode.IsChecked == true;
        HybridPanel.Visibility = hybrid ? Visibility.Visible : Visibility.Collapsed;
        SinglePanel.Visibility = hybrid ? Visibility.Collapsed : Visibility.Visible;
    }

    private void PresetChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingRoutes || PresetPicker.SelectedIndex < 0)
            return;
        var preset = (AiPreset)PresetPicker.SelectedIndex;
        if (preset == AiPreset.Custom && _routing.Custom == null)
            _routing = _routing with { Custom = Enum.GetValues<AiFeature>().ToDictionary(f => f, _routing.Route) };
        _routing = _routing with { Preset = preset };
        BuildRows();
    }

    private void ChangeRoute(AiFeature feature, AiRoute route)
    {
        var routes = Enum.GetValues<AiFeature>().ToDictionary(f => f, _routing.Route);
        routes[feature] = route;
        _routing = _routing with { Preset = AiPreset.Custom, Custom = routes };
        _loadingRoutes = true;
        PresetPicker.SelectedIndex = (int)AiPreset.Custom;
        _loadingRoutes = false;
        UpdateRouteWarning();
    }

    private void BuildRows()
    {
        RouteRows.Children.Clear();
        AddRow("Feature", new TextBlock { Text = "Provider" }, new TextBlock { Text = "Model" });
        foreach (var feature in Enum.GetValues<AiFeature>())
        {
            var route = _routing.Route(feature);
            var available = Available(route.Provider);
            var provider = new ComboBox
            {
                ItemsSource = _providers, DisplayMemberPath = nameof(ProviderChoice.Name),
                SelectedValuePath = nameof(ProviderChoice.Id), SelectedValue = available ? route.Provider : null,
                MinWidth = 0
            };
            var model = new ComboBox
            {
                ItemsSource = available ? AiRouting.Models(route.Provider) : new[] { "Select provider" },
                SelectedItem = available ? route.Model : "Select provider", IsEnabled = available, MinWidth = 0
            };
            model.SelectionChanged += (_, _) =>
            {
                if (provider.SelectedValue is AiProvider id && model.SelectedItem is string selected)
                    ChangeRoute(feature, new AiRoute(id, selected));
            };
            provider.SelectionChanged += (_, _) =>
            {
                if (provider.SelectedValue is not AiProvider id) return;
                model.IsEnabled = true;
                model.ItemsSource = AiRouting.Models(id);
                model.SelectedIndex = 0;
            };
            var name = System.Text.RegularExpressions.Regex.Replace(feature.ToString(), "(?<!^)[A-Z]", " $0");
            AddRow(name, provider, model);
        }
        UpdateRouteWarning();
    }

    private void AddRow(string name, FrameworkElement provider, FrameworkElement model)
    {
        var row = new Grid { Margin = new Thickness(0, 3, 0, 3) };
        foreach (var weight in new[] { 1.25, 1, 1.45 })
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(weight, GridUnitType.Star) });
        row.Children.Add(new TextBlock { Text = name, FontSize = 12, TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(provider, 1);
        Grid.SetColumn(model, 2);
        provider.Margin = new Thickness(0, 0, 6, 0);
        row.Children.Add(provider);
        row.Children.Add(model);
        RouteRows.Children.Add(row);
    }

    private void UpdateRouteWarning()
    {
        var routes = Enum.GetValues<AiFeature>().Select(_routing.Route).ToList();
        var missing = routes.Select(r => r.Provider).Distinct().Where(p => p switch
        {
            AiProvider.Gemini => !_isKeyConfigured && string.IsNullOrWhiteSpace(CurrentKey),
            AiProvider.Groq => !_groqConfigured && string.IsNullOrWhiteSpace(CurrentGroqKey),
            AiProvider.Claude => !_claudeConfigured && string.IsNullOrWhiteSpace(CurrentClaudeKey),
            _ => false
        });
        RouteWarning.Text = string.Join("  ", missing.Select(p => $"Add a {p} key below."));
        if (routes.Any(r => !Available(r.Provider)))
            RouteWarning.Text += " Choose a provider for each blank row, select Economy for Groq, or rescan after installing a CLI.";
        if (routes.Any(r => !AiRouting.Models(r.Provider).Contains(r.Model)))
            RouteWarning.Text += " Select a supported model for each feature.";
    }
}
