using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Controls;
using PteFloatingSentence.Core;
using PteFloatingSentence.Core.Pte;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

[TestClass, DoNotParallelize]
public class PteLibraryTests
{
    private readonly string _dir = Directory.CreateTempSubdirectory("pte-tests-").FullName;

    [TestCleanup]
    public void Cleanup() => Directory.Delete(_dir, true);

    [TestMethod]
    public void FiltersNewestRevisionsOnly()
    {
        var newer = Catalog.Seeds[0] with { Revision = 2 };
        Assert.AreEqual(2, PteLibrary.Filter(Catalog.Seeds, "Environment", "B1").Length);
        Assert.AreEqual(0, PteLibrary.Filter(Catalog.Seeds, "Technology", "B1").Length);
        var all = PteLibrary.Filter([..Catalog.Seeds, newer], null, null);
        Assert.AreEqual(6, all.Length);
        Assert.IsTrue(all.Contains(newer));
    }

    [TestMethod]
    public void PersistsOneSubmissionDespiteRetriesAndCorruption()
    {
        var store = new PteStore(_dir);
        var a = new Attempt(Guid.NewGuid(), "trees", 1, "timed", DateTimeOffset.UtcNow, null, "", [], "draft", null, false);
        store.Save(a);
        Assert.AreEqual("In progress", PteLibrary.Status(store.Attempts()));
        var final = a with { SubmittedUtc = DateTimeOffset.UtcNow, Answer = "Final" };
        store.Save(final);
        store.Save(final);
        store.Save(a);
        File.WriteAllText(Path.Combine(_dir,"attempts","broken.json"), "{");
        store = new PteStore(_dir);
        var items = store.Attempts();
        Assert.AreEqual("Final", items.Single().Answer);
        Assert.AreEqual("Submitted", PteLibrary.Status(items));
        Assert.IsTrue(store.Warnings.Single().Contains("broken.json"));
    }

    private class Client(Passage passage) : IJsonLlmClient
    {
        public string ProviderName => "Test";
        public bool HasKey => true;
        public Task<string> GenerateJsonAsync(string systemInstruction, string userText, object responseSchema,
            double? temperature = null, CancellationToken cancellationToken = default)
        {
            Assert.IsTrue(JsonSchemaConverter.ToStrict(responseSchema).ContainsKey("properties"));
            return Task.FromResult(JsonSerializer.Serialize(passage,
                new JsonSerializerOptions { Converters = { new JsonStringEnumConverter() } }));
        }
    }

    [TestMethod]
    public async Task ValidatesAuthorBeforeExplicitSave()
    {
        var seed = Catalog.Seeds[0];
        var author = new AiPteAuthor(new Client(seed));
        var store = new PteStore(_dir);
        var p = await author.GenerateAsync("Health","B2",default);
        Assert.AreEqual("Health", p.Topic);
        Assert.AreEqual(0, store.Passages().Length);
        store.Save(p);
        Assert.AreEqual(p.Text, store.Passages().Single().Text);
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() =>
            author.GenerateAsync("Health","B2",new CancellationToken(true)));
        foreach (var bad in new[] { seed with { Ideas = [] },
            seed with { Ideas = [seed.Ideas[0] with { SentenceId = "missing" }, ..seed.Ideas.Skip(1)] } })
            await Assert.ThrowsExceptionAsync<InvalidDataException>(() =>
                new AiPteAuthor(new Client(bad)).GenerateAsync("Health","B2",default));
    }

    [TestMethod]
    public void SettingsNavigationAndReadingWorkOffline()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var window = new SettingsWindow(AppSettings.Default, _ => { });
                window.NavigateTo(SettingsPageId.PteSkills);
                Assert.AreEqual(Visibility.Visible, ((PtePage)window.FindName("PtePageControl")).Visibility);
                window.Close();
                var store = new PteStore(_dir);
                var page = new PtePage(store);
                page.Open(Catalog.Seeds[2]);
                var notes = (TextBox)page.FindName("Notes");
                notes.Text = "trees need water";
                var back = (Button)page.FindName("BackButton");
                back.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var topic = (ComboBox)page.FindName("Topic");
                topic.SelectedItem = "Environment";
                var rows = (StackPanel)page.FindName("Rows");
                Assert.AreEqual(2, rows.Children.Count);
                page.Open(Catalog.Seeds[2]);
                Assert.AreEqual("trees need water", notes.Text);
                back.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.AreEqual("Environment", topic.SelectedItem);
                Assert.AreEqual("Seen", PteLibrary.Status(store.Attempts()));
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure != null) throw new AssertFailedException(failure.ToString());
    }
}
