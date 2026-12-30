using System.Globalization;
using System.Text.Json;

namespace PteFloatingSentence.Core.Tests;

[TestClass]
public sealed class NativeLanguageTests
{
    [DataTestMethod]
    [DataRow(null, "vi")]
    [DataRow("", "vi")]
    [DataRow("en", "vi")]
    [DataRow("xx", "vi")]
    [DataRow(" KO ", "ko")]
    [DataRow("zh-hant", "zh-Hant")]
    public void NormalizeNative(string? code, string expected) =>
        Assert.AreEqual(expected, MeaningLanguages.NormalizeNative(code));

    [DataTestMethod]
    [DataRow("ko-KR", "ko")]
    [DataRow("zh-TW", "zh-Hant")]
    [DataRow("zh-CN", "zh-Hans")]
    [DataRow("pt-BR", "pt")]
    [DataRow("en-US", "vi")]
    public void FromCulture(string culture, string expected) =>
        Assert.AreEqual(expected, MeaningLanguages.FromCulture(CultureInfo.GetCultureInfo(culture)));

    [TestMethod]
    public void OldSettingsAreVietnamese() =>
        Assert.AreEqual("vi", JsonSerializer.Deserialize<AppSettings>("{\"Version\":2}")!.NativeLanguage);

    [TestMethod]
    public void PromptTermsFitEachLanguage()
    {
        var vi = MeaningLanguages.FindNative("vi");
        Assert.AreEqual("vietnamese", vi.JsonField);
        Assert.AreEqual("a Vietnamese", vi.SpeakerWithArticle);
        Assert.AreEqual("simplifiedChinese", MeaningLanguages.FindNative("zh-Hans").JsonField);
        Assert.AreEqual("an Indonesian-speaking", MeaningLanguages.FindNative("id").SpeakerWithArticle);
        Assert.AreEqual(13, MeaningLanguages.Native.Select(l => l.JsonField).Distinct().Count());
    }

    [TestMethod]
    public void MergeKeepsTheChoiceAndMovesFlashcardMeanings()
    {
        var latest = AppSettings.Default with
        {
            FlashcardMeaningLanguage = "vi",
            MeaningTranslations = [new MeaningTranslation("vi", "apply", "To ask for a job.", "Xin việc.")]
        };
        var merged = SettingsUpdateMerger.MergeEditableFields(latest, latest with { NativeLanguage = "ko" });
        Assert.AreEqual("ko", merged.NativeLanguage);
        Assert.AreEqual("ko", merged.FlashcardMeaningLanguage);
        Assert.AreEqual("vi", merged.MeaningTranslations.Single().Language);
    }

    [TestMethod]
    public void NormalizeKeepsMeaningsOfOtherLanguages()
    {
        MeaningTranslation[] meanings =
        [
            new("ko", "apply", "To ask for a job.", "지원하다"),
            new("zh-Hant", "apply", "To ask for a job.", "申請")
        ];
        var settings = VocabularyCheckRules.Normalize(AppSettings.Default with { NativeLanguage = "vi", MeaningTranslations = meanings });
        CollectionAssert.AreEqual(meanings, settings.MeaningTranslations.ToArray());
    }

    [TestMethod]
    public void EnglishFlashcardMeaningsStayEnglish()
    {
        var settings = VocabularyCheckRules.Normalize(AppSettings.Default with { NativeLanguage = "ko", FlashcardMeaningLanguage = "en" });
        Assert.AreEqual("en", settings.FlashcardMeaningLanguage);
    }

    [TestMethod]
    public void BuiltInTextIsVietnameseOnlyForVietnamese()
    {
        Assert.AreEqual(WritingExplanationLanguage.Native, MeaningLanguages.BuiltInText(WritingExplanationLanguage.Native, "vi"));
        Assert.AreEqual(WritingExplanationLanguage.English, MeaningLanguages.BuiltInText(WritingExplanationLanguage.Native, "ko"));
    }
}
