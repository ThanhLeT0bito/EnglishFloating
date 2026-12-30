using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

[TestClass]
[DoNotParallelize]
public sealed class AiProviderSettingsTests
{
    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    [DataRow(true, true)]
    public void DetectedClis_FilterSingleAndHybridByProviderId(bool claude, bool kiro)
    {
        RunOnSta(() =>
        {
            var page = new GeminiPage(id => id switch
            {
                AiProvider.ClaudeCli when claude => "claude.exe",
                AiProvider.KiroCli when kiro => "kiro-cli.exe",
                _ => null
            });
            page.LoadRouting(new AiRouting { Hybrid = true });
            Assert.AreEqual(claude, page.ClaudeCliProviderButton.Visibility == Visibility.Visible);
            Assert.AreEqual(kiro, page.KiroCliProviderButton.Visibility == Visibility.Visible);
            Assert.AreEqual(claude || kiro, page.CliOptions.Visibility == Visibility.Visible);
            var row = (Grid)page.RouteRows.Children[1];
            var picker = (ComboBox)row.Children[1];
            Assert.AreEqual(3 + (claude ? 1 : 0) + (kiro ? 1 : 0), picker.Items.Count);
            Assert.AreEqual(AiProvider.Groq, picker.SelectedValue);
            if (kiro)
            {
                picker.SelectedIndex = picker.Items.Count - 1;
                Assert.AreEqual(new AiRoute(AiProvider.KiroCli, AiRouting.KiroSonnet),
                    page.Routing.Route(AiFeature.VocabularyExplanation));
            }
            else
            {
                picker.SelectedIndex = 2;
                Assert.AreEqual(AiProvider.Claude, page.Routing.Route(AiFeature.VocabularyExplanation).Provider);
            }
        });
    }

    [TestMethod]
    public void Rescan_RestoresMissingSelectionsWithoutChangingKeysOrRoutes()
    {
        RunOnSta(() =>
        {
            bool installed = false;
            var page = new GeminiPage(id => installed && id == AiProvider.ClaudeCli ? "claude.exe" : null);
            page.LoadProviderState(AiProvider.ClaudeCli, true, false);
            page.ClaudeModelInput.Text = "sonnet";
            page.LoadRouting(new AiRouting { Hybrid = true });
            Grid CheckRow() => (Grid)page.RouteRows.Children[(int)AiFeature.WritingCheck + 1];
            Assert.IsNull(((ComboBox)CheckRow().Children[1]).SelectedValue);
            Assert.IsFalse(CheckRow().Children[2].IsEnabled);
            Assert.AreEqual(Visibility.Collapsed, page.ClaudeModelPanel.Visibility);
            Assert.AreEqual(AiProvider.ClaudeCli, page.SelectedProvider);
            installed = true;
            page.RefreshProviders();
            Assert.AreEqual(AiProvider.ClaudeCli, ((ComboBox)CheckRow().Children[1]).SelectedValue);
            Assert.AreEqual("sonnet", ((ComboBox)CheckRow().Children[2]).SelectedItem);
            Assert.AreEqual(AiPreset.Balanced, page.Routing.Preset);
            Assert.AreEqual("sonnet", page.ClaudeModelInput.Text);
            Assert.AreEqual(Visibility.Visible, page.ClaudeModelPanel.Visibility);
        });
    }

    [TestMethod]
    public void SavingBeforeOpeningAiPage_PreservesHybridAndSingleProviderSettings()
    {
        WithStores((gemini, groq, claude) =>
        {
            var initial = AppSettings.Default with
            {
                AiProvider = AiProvider.ClaudeCli, ClaudeCliModel = "sonnet",
                AiRouting = new AiRouting { Hybrid = true, Preset = AiPreset.SubscriptionFirst }
            };
            AppSettings? saved = null;
            var window = new SettingsWindow(initial, s => saved = s, gemini, groqKeyStore: groq, claudeKeyStore: claude);
            Save(window);
            Assert.AreEqual(initial.AiRouting, saved!.AiRouting);
            Assert.AreEqual(initial.ClaudeCliModel, saved.ClaudeCliModel);
            Assert.AreEqual(initial.AiProvider, saved.AiProvider);
            var reopened = new SettingsWindow(saved, _ => { }, gemini, groqKeyStore: groq, claudeKeyStore: claude);
            var page = (GeminiPage)reopened.FindName("GeminiPageControl");
            Assert.AreEqual(initial.AiRouting, page.Routing);
            Assert.AreEqual(initial.ClaudeCliModel, page.ClaudeModelInput.Text);
            reopened.Close();
        });
    }

    [TestMethod]
    public void Hybrid_ChangingOneRowSurvivesModeAndPresetSwitches()
    {
        WithStores((gemini, groq, claude) =>
        {
            AppSettings? saved = null;
            var initial = AppSettings.Default with { AiProvider = AiProvider.Groq };
            var window = new SettingsWindow(initial, s => saved = s, gemini, groqKeyStore: groq, claudeKeyStore: claude);
            var page = (GeminiPage)window.FindName("GeminiPageControl");
            Assert.IsTrue(page.SingleMode.IsChecked == true);
            page.HybridMode.IsChecked = true;
            Assert.AreEqual(10, page.RouteRows.Children.Count);
            var row = (Grid)page.RouteRows.Children[1];
            ((ComboBox)row.Children[1]).SelectedIndex = (int)AiProvider.Gemini;
            ((ComboBox)row.Children[2]).SelectedIndex = 1;
            Assert.AreEqual(AiPreset.Custom, page.Routing.Preset);
            page.PresetPicker.SelectedIndex = (int)AiPreset.Economy;
            page.PresetPicker.SelectedIndex = (int)AiPreset.Custom;
            page.SingleMode.IsChecked = true;
            page.HybridMode.IsChecked = true;
            Save(window);
            Assert.IsTrue(saved!.AiRouting.Hybrid);
            Assert.AreEqual(AiProvider.Groq, saved.AiProvider);
            Assert.AreEqual(new AiRoute(AiProvider.Gemini, "gemini-3.6-flash"),
                saved.AiRouting.Route(AiFeature.VocabularyExplanation));
            Assert.AreEqual(AiProvider.KiroCli, saved.AiRouting.Route(AiFeature.WritingGenerate).Provider);
        });
    }

    [TestMethod]
    [DataRow(AiProvider.ClaudeCli)]
    [DataRow(AiProvider.KiroCli)]
    public void SelectingCli_KeepsApiKeysAndNeedsNoAppKey(AiProvider provider)
    {
        WithStores((gemini, groq, claude) =>
        {
            claude.Save("saved-key");
            AppSettings? saved = null;
            var window = new SettingsWindow(AppSettings.Default with { ClaudeApiKeyConfigured = true },
                s => saved = s, gemini, groqKeyStore: groq, claudeKeyStore: claude);
            var page = (GeminiPage)window.FindName("GeminiPageControl");
            page.ClaudeModelInput.Text = " sonnet ";
            ((RadioButton)page.FindName(provider + "ProviderButton")).IsChecked = true;
            Assert.AreEqual(Visibility.Collapsed, ((TextBlock)page.FindName("ProviderKeyWarningText")).Visibility);
            Assert.AreEqual(Visibility.Visible, ((TextBlock)page.FindName("CliStatus")).Visibility);
            Save(window);
            Assert.AreEqual(provider, saved!.AiProvider);
            Assert.AreEqual("sonnet", saved.ClaudeCliModel);
            Assert.AreEqual("saved-key", claude.Load());
            Assert.AreEqual(saved, AiProviderRules.WithKeyConfigured(saved, provider, true));
        });
    }

    [TestMethod]
    public void SelectingGroqAndSaving_StoresKeyAndProvider()
    {
        WithStores((gemini, groq, claude) =>
        {
            AppSettings? saved = null;
            var window = new SettingsWindow(AppSettings.Default, s => saved = s, gemini, groqKeyStore: groq, claudeKeyStore: claude);
            var page = (GeminiPage)window.FindName("GeminiPageControl");

            ((RadioButton)page.FindName("GroqProviderButton")).IsChecked = true;
            ((PasswordBox)page.FindName("GroqKeyInput")).Password = "gsk-test-key";
            Save(window);

            Assert.IsNotNull(saved);
            Assert.AreEqual(AiProvider.Groq, saved!.AiProvider);
            Assert.IsTrue(saved.GroqApiKeyConfigured);
            Assert.IsFalse(saved.ClaudeApiKeyConfigured);
            Assert.AreEqual("gsk-test-key", groq.Load());
            Assert.IsNull(claude.Load());
        });
    }

    [TestMethod]
    public void ClearingClaudeKey_RemovesItOnSave()
    {
        WithStores((gemini, groq, claude) =>
        {
            claude.Save("sk-ant-old");
            AppSettings? saved = null;
            var initial = AppSettings.Default with { AiProvider = AiProvider.Claude, ClaudeApiKeyConfigured = true };
            var window = new SettingsWindow(initial, s => saved = s, gemini, groqKeyStore: groq, claudeKeyStore: claude);
            var page = (GeminiPage)window.FindName("GeminiPageControl");
            Assert.IsTrue(((RadioButton)page.FindName("ClaudeProviderButton")).IsChecked == true);
            Assert.AreEqual("Key configured", ((TextBlock)page.FindName("ClaudeKeyStatusLabel")).Text);

            ((Button)page.FindName("ClearClaudeKeyButton")).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Save(window);

            Assert.IsFalse(saved!.ClaudeApiKeyConfigured);
            Assert.IsNull(claude.Load());
        });
    }

    [TestMethod]
    public void ProviderWithoutKey_ShowsWarning()
    {
        WithStores((gemini, groq, claude) =>
        {
            var window = new SettingsWindow(AppSettings.Default, _ => { }, gemini, groqKeyStore: groq, claudeKeyStore: claude);
            var page = (GeminiPage)window.FindName("GeminiPageControl");
            var warning = (TextBlock)page.FindName("ProviderKeyWarningText");

            ((RadioButton)page.FindName("ClaudeProviderButton")).IsChecked = true;
            Assert.AreEqual(Visibility.Visible, warning.Visibility);

            ((PasswordBox)page.FindName("ClaudeKeyInput")).Password = "sk-ant-new";
            Assert.AreEqual(Visibility.Collapsed, warning.Visibility);
        });
    }

    [TestMethod]
    public void KeyStores_UseSeparateFiles()
    {
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var paths = new[]
        {
            new ProtectedApiKeyStore("PteFloatingSentence", dir).FilePath,
            new ProtectedApiKeyStore("PteFloatingSentence", dir, ProtectedApiKeyStore.GroqFileName).FilePath,
            new ProtectedApiKeyStore("PteFloatingSentence", dir, ProtectedApiKeyStore.ClaudeFileName).FilePath
        };

        Assert.AreEqual(3, paths.Distinct().Count());
        Assert.IsTrue(paths[0].EndsWith("gemini.dpapi"));
    }

    private static void Save(SettingsWindow window) =>
        typeof(SettingsWindow).GetMethod("SaveButton_Click", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(window, [window, new RoutedEventArgs()]);

    private static void WithStores(Action<ProtectedApiKeyStore, ProtectedApiKeyStore, ProtectedApiKeyStore> action)
    {
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            RunOnSta(() => action(
                new ProtectedApiKeyStore("PteFloatingSentence", dir),
                new ProtectedApiKeyStore("PteFloatingSentence", dir, ProtectedApiKeyStore.GroqFileName),
                new ProtectedApiKeyStore("PteFloatingSentence", dir, ProtectedApiKeyStore.ClaudeFileName)));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    private static void RunOnSta(Action action)
    {
        Exception? exception = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (exception is not null)
            ExceptionDispatchInfo.Capture(exception).Throw();
    }
}
