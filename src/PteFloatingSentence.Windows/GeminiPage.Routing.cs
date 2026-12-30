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
    private static readonly string[] ProviderLabels = ["Gemini API", "Groq API", "Claude API", "Claude CLI", "Kiro CLI"];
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
            var provider = new ComboBox { ItemsSource = ProviderLabels, SelectedIndex = (int)route.Provider };
            var model = new ComboBox { ItemsSource = AiRouting.Models(route.Provider), SelectedItem = route.Model };
            model.SelectionChanged += (_, _) =>
            {
                if (provider.SelectedIndex >= 0 && model.SelectedItem is string selected)
                    ChangeRoute(feature, new AiRoute((AiProvider)provider.SelectedIndex, selected));
            };
            provider.SelectionChanged += (_, _) =>
            {
                if (provider.SelectedIndex < 0) return;
                model.ItemsSource = AiRouting.Models((AiProvider)provider.SelectedIndex);
                model.SelectedIndex = 0;
                if (model.SelectedItem is string selected)
                    ChangeRoute(feature, new AiRoute((AiProvider)provider.SelectedIndex, selected));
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
            _ => CliExecutable.Find(p) == null
        });
        RouteWarning.Text = string.Join("  ", missing.Select(p => p is AiProvider.ClaudeCli or AiProvider.KiroCli
            ? $"Install {p} and sign in." : $"Add a {p} key below."));
        if (routes.Any(r => !AiRouting.Models(r.Provider).Contains(r.Model)))
            RouteWarning.Text += " Select a supported model for each feature.";
    }
}
