# Native Language Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use subagent-driven-development (recommended) or executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Người học tiếng Anh chọn được tiếng mẹ đẻ; đề dịch, nghĩa, giải thích và lỗi thường gặp theo ngôn ngữ đó, trên Windows và macOS.

**Architecture:** Core giữ danh sách ngôn ngữ và mã `NativeLanguage` trong settings. Mã này đi theo từng yêu cầu AI (request, prompt, task), các lớp AI đổi mã thành `MeaningLanguage` để ghép prompt và schema. Prompt `vi` được khóa bằng golden test trước khi sửa.

**Tech Stack:** .NET 9, C#, WPF, Avalonia, System.Text.Json, MSTest.

**Spec:** [2026-12-31-native-language-design.md](../specs/2026-12-31-native-language-design.md)

## Global Constraints

- Nhánh: `feature/native-language`, tách từ `main`. Không tạo PR/MR hay push khi chưa được yêu cầu.
- Với `vi`, system prompt, user data và schema phải giống hệt từng ký tự so với `main`.
- Danh sách: `vi`, `zh-Hans`, `zh-Hant`, `ko`, `ja`, `th`, `id`, `hi`, `ne`, `es`, `pt`, `fr`, `ru`. Mã lạ, trống hoặc `en` làm tiếng mẹ đẻ → `vi`.
- Settings cũ thiếu trường → `vi`. Chỉ cài mới (không có file) mới đoán theo hệ điều hành.
- Tên trường JSON đã lưu trên đĩa giữ nguyên. Giao diện vẫn là tiếng Anh.
- Mỗi tính năng làm cho cả Windows và Mac trong cùng nhánh. File Windows được link sang Mac không được dùng WPF.
- Không thêm timer hoặc static event. Mọi `+=` mới trên đối tượng sống lâu hơn trang phải có `-=` khi đóng.
- Test dùng client giả, không gọi AI thật, không đọc key hay dữ liệu người dùng.
- Commit message kết thúc bằng `Co-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>`.

## Bẫy đã thấy trong code

1. `AiWritingCoach.AnalyzeAsync` ghép thẳng `{language}` (tên enum) vào prompt. Đổi tên enum `Vietnamese` thành `Native` mà không sửa chỗ này sẽ gửi "in Native".
2. `AiGrammarTutor.RequestHash` serialize anonymous object có thuộc tính tên `LessonSchema`. Đổi tên thuộc tính là mọi hash đổi và mọi bài đã lưu bị tạo lại.
3. `GrammarPresentation.Pick` và `WritingTextMatch.DictationFeedback` coi enum khác English là tiếng Việt. Người Hàn sẽ thấy chữ Việt nếu không qua `MeaningLanguages.BuiltInText`.
4. `StudyListDraft.UpdateSettingsFromApp` chép từng trường. Quên `NativeLanguage` thì cửa sổ Settings đang mở sẽ ghi đè lựa chọn mới.
5. `GrammarPage_IsVisibleChanged` chỉ so `lesson.Language`. Phải so thêm tiếng mẹ đẻ.

## File Structure

| File | Trách nhiệm |
| --- | --- |
| Tạo `src/PteFloatingSentence.Core/MeaningLanguages.cs` | Danh sách ngôn ngữ, tên trường JSON, quy tắc chữ viết, chuẩn hóa, đoán theo hệ điều hành |
| Tạo `src/PteFloatingSentence.Windows/Infrastructure/LanguageSchema.cs` | Dựng schema có tên trường theo ngôn ngữ; link sang Mac |
| Tạo `tests/PteFloatingSentence.Windows.Tests/VietnamesePromptGoldenTests.cs` và `Goldens/vi-prompts.json` | Khóa prompt `vi` |
| Tạo `tests/PteFloatingSentence.Core.Tests/NativeLanguageTests.cs`, `tests/PteFloatingSentence.Windows.Tests/NativeLanguageAiTests.cs` | Test mới |
| Sửa các file nêu ở từng task | |

---

### Task 1: Khóa prompt tiếng Việt

Làm trước mọi thay đổi production code.

**Files:** Create `VietnamesePromptGoldenTests.cs`, `Goldens/vi-prompts.json`; Modify `PteFloatingSentence.Windows.Tests.csproj`.

**Produces:** `RecordingClient` (internal, dùng lại ở các task AI) với `List<(string System, string Data, string Schema)> Calls`.

- [ ] **Step 1: Viết client ghi lại yêu cầu và test**

```csharp
using System.Runtime.CompilerServices;
using System.Text.Json;
using PteFloatingSentence.Core;
using PteFloatingSentence.Core.Pte;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

/// <summary>Records what would be sent to the AI, then fails so no answer has to be faked.</summary>
internal sealed class RecordingClient : IJsonLlmClient
{
    public List<(string System, string Data, string Schema)> Calls { get; } = [];
    public string ProviderName => "Recorder";
    public bool HasKey => true;

    public Task<string> GenerateJsonAsync(string systemInstruction, string userText, object responseSchema,
        double? temperature = null, CancellationToken cancellationToken = default)
    {
        Calls.Add((systemInstruction, userText, JsonSerializer.Serialize(responseSchema)));
        throw new InvalidOperationException("recorded");
    }

    public static async Task<(string System, string Data, string Schema)> Capture(Func<RecordingClient, Task> call)
    {
        var client = new RecordingClient();
        try { await call(client); }
        catch (InvalidOperationException error) when (error.Message == "recorded") { }
        return client.Calls.Single();
    }
}

[TestClass]
public sealed class VietnamesePromptGoldenTests
{
    private const WritingExplanationLanguage En = WritingExplanationLanguage.English;
    private const WritingExplanationLanguage Vi = (WritingExplanationLanguage)1; // the number survives the rename

    [TestMethod]
    public async Task VietnamesePromptsAreUnchanged()
    {
        var actual = new SortedDictionary<string, string[]>(StringComparer.Ordinal);
        async Task Add(string name, Func<RecordingClient, Task> call)
        {
            var (system, data, schema) = await RecordingClient.Capture(call);
            actual.Add(name, [system.ReplaceLineEndings("\n"), data.ReplaceLineEndings("\n"), schema]);
        }

        foreach (var language in new[] { En, Vi })
        foreach (var level in Enum.GetValues<WritingLevel>())
        {
            var key = $"{(int)language}/{level}";
            foreach (var mode in WritingModes.All.Where(m => m != WritingPracticeMode.Dictation))
            {
                var prompt = new WritingPrompt("Tôi đi làm.", "I go to work.", "Daily life", level, WritingTips.Empty)
                {
                    Mode = mode, SourceEnglish = "I work.\nI am busy.", Instruction = "because"
                };
                await Add($"generate/{mode}/{key}", c => new AiWritingCoach(c).GenerateAsync(
                    new WritingRequest(["Daily life"], level, language, ["Câu cũ."]) { Mode = mode }));
                await Add($"check/{mode}/{key}", c => new AiWritingCoach(c).CheckAsync(prompt, "My answer here.", language));
            }

            var topic = new WritingTopic("daily-life", "Daily life");
            await Add($"pte-generate/{key}", c => new AiPteWritingCoach(c).GenerateAsync(new PteGenerateRequest(topic, level, language, ["Old"])));
            await Add($"pte-review/{key}", c => new AiPteWritingCoach(c).ReviewAsync(
                new PteTask { Level = level, Title = "T", Situation = "S", Points = ["P"] }, "I go home.", language));
        }

        var analysed = new WritingPrompt("Tôi đi làm.", "I go to work.", "Daily life", WritingLevel.Easy, WritingTips.Empty);
        var feedback = new WritingFeedback(80, WritingVerdict.Almost, "I go to work.", null, "Ok.", []);
        var passage = Catalog.Seeds[0];
        var attempt = new Attempt(Guid.Empty, passage.Id, passage.Revision, "swt", default, null, "An answer.", [], "", null, false);
        var meeting = new TranscriptRecording(Guid.Empty, "Standup", default, 5,
            [new TranscriptLine(TranscriptSource.Microphone, 0, "We ship on Friday.", 0, 2, true)]);
        var talk = new ConversationRecord(Guid.Empty, "n", "Cafe", "A2", default,
            [new ConversationTurn(ConversationRole.Assistant, "Tea or coffee?")]);
        foreach (var language in new[] { En, Vi })
        {
            await Add($"analysis/{(int)language}", c => new AiWritingCoach(c).AnalyzeAsync(analysed, "I go work.", feedback, language, default));
            await Add($"grammar/{(int)language}", c => new AiGrammarTutor(c).CreateLessonAsync(GrammarTopics.Find("present-simple")!, language));
        }

        await Add("swt", c => new AiSwtReviewer(c).ReviewAsync(passage, attempt, default));
        await Add("meeting/explain", c => new AiTranscriptAssistant(c).ExplainAsync("touch base", "Let's touch base.", default));
        await Add("meeting/translate", c => new AiTranscriptAssistant(c).TranslateToVietnameseAsync(["Hello."], default));
        await Add("meeting/hint", c => new AiTranscriptAssistant(c).SuggestReplyAsync(talk, default));
        await Add("meeting/reply", c => new AiTranscriptAssistant(c).ReplyAsync("Cafe", "A2", talk.Turns, "Tea please", default));
        await Add("meeting/open", c => new AiTranscriptAssistant(c).OpenConversationAsync("Cafe", "A2", default));
        await Add("meeting/summary", c => new AiTranscriptAssistant(c).SummarizeAsync(meeting, default));
        actual.Add("grammar/hash", [GrammarHash(En), GrammarHash(Vi)]);

        var json = JsonSerializer.Serialize(actual, new JsonSerializerOptions { WriteIndented = true });
        if (Environment.GetEnvironmentVariable("UPDATE_GOLDENS") == "1")
        {
            File.WriteAllText(SourcePath(), json);
            Assert.Inconclusive("Goldens written. Unset UPDATE_GOLDENS and run again.");
        }

        var expected = JsonSerializer.Deserialize<Dictionary<string, string[]>>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Goldens", "vi-prompts.json")))!;
        CollectionAssert.AreEquivalent(expected.Keys.ToArray(), actual.Keys.ToArray());
        foreach (var (name, parts) in expected)
            CollectionAssert.AreEqual(parts, actual[name], name);
    }

    private static string GrammarHash(WritingExplanationLanguage language)
    {
        var router = new SwitchingJsonClient(() => AiProvider.Gemini,
            new Dictionary<AiProvider, IJsonLlmClient> { [AiProvider.Gemini] = new RecordingClient() }, () => AppSettings.Default);
        return new AiGrammarTutor(router).RequestHash(GrammarTopics.Find("present-simple")!, language)!;
    }

    private static string SourcePath([CallerFilePath] string file = "") =>
        Path.Combine(Path.GetDirectoryName(file)!, "Goldens", "vi-prompts.json");
}
```

- [ ] **Step 2: Copy golden ra output**

```xml
<ItemGroup>
  <None Include="Goldens\**" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

- [ ] **Step 3: Tạo golden rồi chạy lại hai lần**

```powershell
New-Item -ItemType Directory -Force tests/PteFloatingSentence.Windows.Tests/Goldens
$env:UPDATE_GOLDENS='1'; dotnet test tests/PteFloatingSentence.Windows.Tests --filter VietnamesePromptGoldenTests; Remove-Item Env:UPDATE_GOLDENS
dotnet test tests/PteFloatingSentence.Windows.Tests --filter VietnamesePromptGoldenTests
```

  Expected: lần đầu Inconclusive và có file golden; lần sau PASS. Nếu golden chứa ngày giờ hoặc GUID ngẫu nhiên thì cố định fixture. `git diff --stat src` phải trống.

- [ ] **Step 4: Commit** `test: lock the Vietnamese AI prompts`

---

### Task 2: Ngôn ngữ và settings trong Core

**Files:** Create `MeaningLanguages.cs`, `NativeLanguageTests.cs`. Modify `VocabularyCheck.cs`, `AppSettings.cs`, `SettingsUpdateMerger.cs`, `WritingModels.cs`, `JsonSettingsStore.cs`, `MacSettingsStore.cs`, `StudyListDraft.cs`, mọi chỗ dùng `WritingExplanationLanguage.Vietnamese`.

**Produces:**
- `MeaningLanguage`: `Code`, `Name`, `NativeName`, `DisplayName`, `ShortLabel`, `ScriptRule`, `UsesSpaces`, `JsonField`, `JsonSuffix`, `Speaker`, `SpeakerWithArticle`, `NameWithArticle`, `PickerName`.
- `MeaningLanguages`: `Native`, `FindNative(string?)`, `NormalizeNative(string?)`, `FromCulture(CultureInfo)`, `ForFlashcards(string?)`, `BuiltInText(WritingExplanationLanguage, string?)`.
- `AppSettings.NativeLanguage`; `StudyListDraft.SetNativeLanguage(string)`; enum `WritingExplanationLanguage.Native = 1`.

- [ ] **Step 1: Viết test thất bại**

```csharp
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
```

- [ ] **Step 2: Chạy, thấy lỗi biên dịch** `dotnet test tests/PteFloatingSentence.Core.Tests --filter NativeLanguageTests`

- [ ] **Step 3: Chuyển record và class khỏi `VocabularyCheck.cs` sang file mới**

```csharp
using System.Globalization;

namespace PteFloatingSentence.Core;

/// <summary>A language meanings and explanations can be shown in.</summary>
public sealed record MeaningLanguage(string Code, string Name, string NativeName, string ShortLabel)
{
    /// <summary>Extra rule for writing it, added to prompts; empty when none.</summary>
    public string ScriptRule { get; init; } = string.Empty;

    /// <summary>False when words are not separated by spaces, so words cannot be counted.</summary>
    public bool UsesSpaces { get; init; } = true;

    public string DisplayName => string.Equals(Name, NativeName, StringComparison.Ordinal) ? Name : $"{Name} ({NativeName})";
    public string PickerName => string.Equals(Name, NativeName, StringComparison.Ordinal) ? Name : $"{NativeName} ({Name})";

    /// <summary>End of a JSON field name, e.g. "SimplifiedChinese".</summary>
    public string JsonSuffix => Name.Replace(" ", string.Empty, StringComparison.Ordinal);
    public string JsonField => char.ToLowerInvariant(JsonSuffix[0]) + JsonSuffix[1..];

    /// <summary>Describes the learner. "a Korean learner of English" could be misread, "a Korean-speaking learner" cannot.</summary>
    public string Speaker => Code == MeaningLanguages.Vietnamese ? Name : $"{Name}-speaking";
    public string SpeakerWithArticle => $"{Article} {Speaker}";
    public string NameWithArticle => $"{Article} {Name}";
    private string Article => "AEIOU".Contains(Name[0]) ? "an" : "a";
}

/// <summary>The languages the app can explain English in. Add a line to <see cref="Native"/> to offer another one.</summary>
public static class MeaningLanguages
{
    public const string English = "en";
    public const string Vietnamese = "vi";

    public static IReadOnlyList<MeaningLanguage> Native { get; } =
    [
        new(Vietnamese, "Vietnamese", "Tiếng Việt", "VI") { ScriptRule = "with full diacritics" },
        new("zh-Hans", "Simplified Chinese", "简体中文", "ZH") { UsesSpaces = false },
        new("zh-Hant", "Traditional Chinese", "繁體中文", "ZH") { UsesSpaces = false },
        new("ko", "Korean", "한국어", "KO"),
        new("ja", "Japanese", "日本語", "JA") { UsesSpaces = false },
        new("th", "Thai", "ไทย", "TH") { UsesSpaces = false },
        new("id", "Indonesian", "Bahasa Indonesia", "ID"),
        new("hi", "Hindi", "हिन्दी", "HI"),
        new("ne", "Nepali", "नेपाली", "NE"),
        new("es", "Spanish", "Español", "ES"),
        new("pt", "Portuguese", "Português", "PT"),
        new("fr", "French", "Français", "FR"),
        new("ru", "Russian", "Русский", "RU")
    ];

    public static IReadOnlyList<MeaningLanguage> All { get; } = [new(English, "English", "English", "EN"), .. Native];

    public static MeaningLanguage Find(string? code) => Match(All, code) ?? All[0];
    public static string Normalize(string? code) => Find(code).Code;
    public static MeaningLanguage FindNative(string? code) => Match(Native, code) ?? Native[0];
    public static string NormalizeNative(string? code) => FindNative(code).Code;

    /// <summary>The flashcard meaning choices: English and the learner's own language.</summary>
    public static IReadOnlyList<MeaningLanguage> ForFlashcards(string? native) => [All[0], FindNative(native)];

    /// <summary>The system language when it is offered ("zh-TW" matches its parent "zh-Hant"), otherwise Vietnamese.</summary>
    public static string FromCulture(CultureInfo culture)
    {
        for (var current = culture; current.Name.Length > 0; current = current.Parent)
        {
            if (Match(Native, current.Name) is { } language)
                return language.Code;
        }

        return Vietnamese;
    }

    /// <summary>Which built-in text to show: it exists in English and Vietnamese only, so other languages get English.</summary>
    public static WritingExplanationLanguage BuiltInText(WritingExplanationLanguage language, string? native) =>
        NormalizeNative(native) == Vietnamese ? language : WritingExplanationLanguage.English;

    private static MeaningLanguage? Match(IReadOnlyList<MeaningLanguage> languages, string? code) =>
        languages.FirstOrDefault(language => string.Equals(language.Code, code?.Trim(), StringComparison.OrdinalIgnoreCase));
}
```

- [ ] **Step 4: Nối vào settings**

  - `AppSettings`: `public string NativeLanguage { get; init; } = MeaningLanguages.Vietnamese;`
  - `SettingsUpdateMerger`: thêm `NativeLanguage = submitted.NativeLanguage,`
  - `VocabularyCheckRules.Normalize`, được cả hai store và merger gọi:

```csharp
var native = MeaningLanguages.NormalizeNative(settings.NativeLanguage);
// in the returned settings:
NativeLanguage = native,
FlashcardMeaningLanguage = MeaningLanguages.Normalize(settings.FlashcardMeaningLanguage) == MeaningLanguages.English
    ? MeaningLanguages.English : native,
```

  - `StudyListDraft`: thêm hàm dưới đây, và `NativeLanguage = Take(s => s.NativeLanguage),` trong khối `merged` của `UpdateSettingsFromApp`.

```csharp
public void SetNativeLanguage(string code) =>
    _settings = VocabularyCheckRules.Normalize(_settings with { NativeLanguage = code });
```

  - Đổi enum thành `Native = 1` và đổi mọi tham chiếu `WritingExplanationLanguage.Vietnamese` trong `src` và `tests` thành `.Native`.
  - `AnalyzeAsync`: đổi `{language}` thành `{LanguageName(language)}`; `LanguageName` tạm trả `"Vietnamese"` cho `Native`.

- [ ] **Step 5: Cài mới đoán theo hệ điều hành.** Trong mỗi hàm `Load`/`LoadAsync`, thêm `catch` này **trước** `catch (IOException)`. Mac dùng `NewDefault()` thay cho `AppSettings.Default`.

```csharp
catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
{
    return AppSettings.Default with { NativeLanguage = MeaningLanguages.FromCulture(CultureInfo.CurrentUICulture) };
}
```

  Thêm test cho `JsonSettingsStore` và `MacSettingsStore`: đặt `CultureInfo.CurrentUICulture` là `ko-KR` (khôi phục trong `finally`); thiếu file → `ko`; file chứa `{` → `vi`; lưu `ko` rồi đọc lại → `ko`.

- [ ] **Step 6: Chạy toàn bộ** `dotnet test PteFloatingSentence.sln`. Expected: PASS, golden không đổi.
- [ ] **Step 7: Commit** `feat: add the native language setting`

---

### Task 3: Writing

**Files:** Create `LanguageSchema.cs`. Modify `WritingModels.cs`, `WritingTipRules.cs`, `IWritingCoach.cs`, `AiWritingCoach.cs`, `WritingSession.cs`, `PteFloatingSentence.Mac.csproj`. Test `NativeLanguageAiTests.cs`, `WritingTipRulesTests.cs`, `WritingSessionTests.cs`.

**Consumes:** Task 2. **Produces:** `WritingRequest.NativeLanguage`, `WritingPrompt.NativeLanguage` (string, mặc định `vi`), `WritingSession.NativeLanguage { get; set; }`, `AiWritingCoach.LanguageName(WritingExplanationLanguage, MeaningLanguage)`, `LanguageSchema.Text`, `LanguageSchema.Object(params (string, object)[])`.

- [ ] **Step 1: Test thất bại**

```csharp
[TestClass]
public sealed class NativeLanguageAiTests
{
    [DataTestMethod]
    [DataRow("ko", "Korean", "korean")]
    [DataRow("zh-Hans", "Simplified Chinese", "simplifiedChinese")]
    public async Task Writing_UsesTheNativeLanguageInEveryMode(string code, string name, string field)
    {
        foreach (var mode in WritingModes.All)
        {
            var made = await RecordingClient.Capture(c => new AiWritingCoach(c).GenerateAsync(
                new WritingRequest(["Travel"], WritingLevel.Medium, WritingExplanationLanguage.Native, []) { Mode = mode, NativeLanguage = code }));
            AssertLanguage(made, name);
            StringAssert.Contains(made.Schema, $"\"{field}\"");

            var prompt = new WritingPrompt("原文", "I travel.", "Travel", WritingLevel.Medium, WritingTips.Empty)
            { Mode = WritingModes.GenerationMode(mode), SourceEnglish = "I go.\nI rest.", NativeLanguage = code };
            AssertLanguage(await RecordingClient.Capture(c => new AiWritingCoach(c).CheckAsync(prompt, "I go.", WritingExplanationLanguage.Native)), name);
        }
    }

    private static void AssertLanguage((string System, string Data, string Schema) call, string name)
    {
        StringAssert.Contains(call.System, name);
        Assert.IsFalse((call.System + call.Data + call.Schema).Contains("vietnamese", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(call.System.Contains("in Native", StringComparison.Ordinal));
    }
}
```

  Trong `WritingTipRulesTests`:

```csharp
[TestMethod]
public void Sanitize_CutsAStarterWithoutSpacesByCharacters()
{
    var tips = new WritingTips([], "", "今天早上路上堵车");
    Assert.AreEqual("今天早上路上", WritingTipRules.Sanitize(tips, "今天早上路上堵车所以我迟到了", usesSpaces: false).Starter);
    Assert.AreEqual("", WritingTipRules.Sanitize(tips, "今天早上", usesSpaces: false).Starter);
}
```

  Trong `WritingSessionTests`, dùng `FakeCoach` sẵn có: tạo câu với `NativeLanguage = "vi"` và prefetch bật; đổi thành `"ko"`; tạo tiếp. Kiểm tra token của prefetch cũ bị hủy, request cuối có `NativeLanguage == "ko"`, `RecentVietnamese` gửi đi trống.

- [ ] **Step 2: Chạy, thấy FAIL** `dotnet test tests/PteFloatingSentence.Windows.Tests --filter "NativeLanguageAiTests|WritingSessionTests"`

- [ ] **Step 3: Tạo helper schema** và link vào `PteFloatingSentence.Mac.csproj` như các file Infrastructure khác.

```csharp
namespace PteFloatingSentence.Windows.Infrastructure;

/// <summary>Response schemas whose field names depend on the learner's language. Fields keep the order given.</summary>
internal static class LanguageSchema
{
    public static readonly object Text = new { type = "STRING" };

    public static object Object(params (string Name, object Schema)[] fields) =>
        Object(fields, fields.Select(field => field.Name).ToArray());

    public static object Object((string Name, object Schema)[] fields, string[] required)
    {
        var properties = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var (name, schema) in fields)
            properties.Add(name, schema);
        return new { type = "OBJECT", properties, required };
    }

    public static object List(object items) => new { type = "ARRAY", items };
}
```

  Bốn schema của Writing thành hàm. Mẫu, giữ đúng thứ tự trường cũ (`partOfSpeech` có trong `properties` nhưng không có trong `required`):

```csharp
private static object TipsSchema(string native) => LanguageSchema.Object(
    ("vocabulary", LanguageSchema.List(LanguageSchema.Object(
        [(native, LanguageSchema.Text), ("english", LanguageSchema.Text), ("partOfSpeech", LanguageSchema.Text)],
        [native, "english"]))),
    ("grammar", LanguageSchema.Text), ("starter", LanguageSchema.Text));

private static object GenerateSchema(string native) => LanguageSchema.Object(
    (native, LanguageSchema.Text), ("english", LanguageSchema.Text), ("topic", LanguageSchema.Text), ("tips", TipsSchema(native)));

private static object ParaphraseSchema(string native) => LanguageSchema.Object(
    ("source", LanguageSchema.Text), ("english", LanguageSchema.Text), (native, LanguageSchema.Text),
    ("topic", LanguageSchema.Text), ("tips", TipsSchema(native)));

private static object CombineSchema(string native) => LanguageSchema.Object(
    ("sentences", LanguageSchema.List(LanguageSchema.Text)), ("connector", LanguageSchema.Text), ("english", LanguageSchema.Text),
    (native, LanguageSchema.Text), ("topic", LanguageSchema.Text), ("tips", TipsSchema(native)));
```

- [ ] **Step 4: Ghép prompt.** Trong `GenerateAsync` và `CheckAsync`: `var native = MeaningLanguages.FindNative(request.NativeLanguage)` (hoặc `prompt.NativeLanguage`), `var script = native.ScriptRule.Length == 0 ? "" : " " + native.ScriptRule;`. Thay trong các chuỗi hiện có:

| Chuỗi cũ | Chuỗi mới |
| --- | --- |
| `a Vietnamese learner` | `{native.SpeakerWithArticle} learner` |
| `natural Vietnamese with full diacritics` | `natural {native.Name}{script}` |
| `realistic Vietnamese sentence with full diacritics` | `realistic {native.Name} sentence{script}` |
| `Vietnamese reference translation with full diacritics` | `{native.Name} reference translation{script}` |
| `the field vietnamese`, `vietnamese is` | `the field {native.JsonField}`, `{native.JsonField} is` |
| `referenceVietnamese` (prompt và data) | `reference{native.JsonSuffix}` |
| `Vietnamese-to-English`, `English-to-Vietnamese`, các chữ `Vietnamese` còn lại | `{native.Name}` |

  Object `data` có khóa theo ngôn ngữ (`vietnamese`, `referenceVietnamese`, và `Vietnamese` trong `AnalyzeAsync`) đổi sang `Dictionary<string, object?>`, thêm khóa đúng thứ tự cũ. Trong `AnalyzeAsync` khóa là `native.JsonSuffix`.

  Quy tắc bỏ dấu ở chấm dịch ngược:

```csharp
var typingRule = native.Code == MeaningLanguages.Vietnamese
    ? "Do not count missing Vietnamese diacritics or Vietnamese punctuation as mistakes. "
    : $"Do not count {native.Name} punctuation or small typing slips that keep the meaning as mistakes. ";
```

  Độ dài câu; phần còn lại của `LevelRules` giữ nguyên:

```csharp
// Độ dài và đơn vị lấy từ ngôn ngữ (bảng trong spec).
private static string SentenceOf(MeaningLanguage native, WritingLevel level)
{
    var (min, max) = native.Sentences.For(level);
    return $"{native.NameWithArticle} sentence of {min}-{max} {(native.UsesSpaces ? "words" : "characters")}";
}

public static string LanguageName(WritingExplanationLanguage language, MeaningLanguage native) =>
    language == WritingExplanationLanguage.Native ? native.Name : "English";
```

  Đáp án tiếng Anh khi dịch tối đa `native.MaxReferenceWords` từ (`vi` 20, khác 30), dùng chung cho prompt và `ParsePrompt`.

  `LevelRules(WritingLevel level, MeaningLanguage? native = null)` dùng `native ?? MeaningLanguages.Native[0]` để test cũ vẫn gọi được.

- [ ] **Step 5: Parse và gợi ý.** `ParsePrompt` nhận thêm `MeaningLanguage native`, giữ overload cũ dùng `vi`; đọc `native.JsonField` ở câu và từ vựng; gán `NativeLanguage = native.Code`.

```csharp
var tooLong = native.UsesSpaces
    ? WritingTipRules.WordCount(nativeText) > MaxVietnameseWords
    : new StringInfo(nativeText).LengthInTextElements > MaxNativeCharacters; // 200
```

  `Sanitize(tips, reference, bool usesSpaces = true)`; chỉ truyền `native.UsesSpaces` khi `mode == Reverse`, vì ở chế độ khác đáp án là tiếng Anh. Phần gợi ý mở đầu:

```csharp
string starter;
if (usesSpaces)
{
    var words = Words(tips.Starter).Take(MaxStarterWords).ToArray();
    starter = reference.Length > 0 && words.Length >= reference.Length ? string.Empty : string.Join(' ', words);
}
else
{
    var text = Collapse(tips.Starter);
    starter = text.Length <= MaxStarterCharacters ? text : text[..MaxStarterCharacters]; // 6
    if (starter.Length >= Collapse(referenceEnglish).Length)
        starter = string.Empty;
}
```

- [ ] **Step 6: Session.** Thêm `public string NativeLanguage { get; set; } = MeaningLanguages.Vietnamese;`. Đọc vào biến cục bộ `native` ở đầu `GenerateAsync`, truyền vào `PrefetchKey` (thêm `|{native}`), `NewRequest` và `StartPrefetch`. Khi `native` khác lần tạo trước, xóa `_recent`. `DictationFeedback` nhận `MeaningLanguages.BuiltInText(language, prompt.NativeLanguage)`.
- [ ] **Step 7: Chạy test Windows, Core và golden.** Expected: PASS, golden không đổi.
- [ ] **Step 8: Commit** `feat: write and check exercises in the learner's language`

---

### Task 4: PTE Writing

**Files:** Modify `PteWritingModels.cs`, `PteTaskRules.cs`, `IPteWritingCoach.cs`, `AiPteWritingCoach.cs`, `PteWritingSession.cs`, `SettingsWindow.xaml.cs` (`UnavailablePteWritingCoach`), các fake `IPteWritingCoach`.

**Produces:** `PteGenerateRequest.NativeLanguage`, `PteTask.TranslationLanguage`, `PteWritingSession.NativeLanguage` (đều là string, mặc định `vi`); `ReviewAsync(PteTask, string, WritingExplanationLanguage, CancellationToken = default, string nativeLanguage = MeaningLanguages.Vietnamese)`.

- [ ] **Step 1: Test thất bại** trong `NativeLanguageAiTests`

```csharp
[TestMethod]
public async Task PteWriting_UsesTheNativeLanguage()
{
    foreach (var level in Enum.GetValues<WritingLevel>())
    {
        var made = await RecordingClient.Capture(c => new AiPteWritingCoach(c).GenerateAsync(
            new PteGenerateRequest(new WritingTopic("t", "Travel"), level, WritingExplanationLanguage.Native, []) { NativeLanguage = "ko" }));
        AssertLanguage(made, "Korean");
        StringAssert.Contains(made.Schema, "\"korean\"");

        // An old situation translated into Vietnamese is still reviewed in the learner's current language.
        var task = new PteTask { Level = level, Title = "T", Situation = "S", Points = ["P"] };
        AssertLanguage(await RecordingClient.Capture(c => new AiPteWritingCoach(c)
            .ReviewAsync(task, "I go.", WritingExplanationLanguage.Native, default, "ko")), "Korean");
    }
}
```

  Trong `PteWritingStoreTests`: JSON tình huống thiếu `TranslationLanguage` đọc ra `vi`; lưu `ko` rồi đọc lại vẫn `ko`.

- [ ] **Step 2: Chạy, thấy FAIL.**
- [ ] **Step 3: Sửa coach.** Dùng cùng `native` và `script` như Task 3. Hai câu có dạng riêng:

```csharp
var translationRule = level == WritingLevel.Hard
    ? $"{native.JsonField} is an empty string. "
    : $"{native.JsonField} is a natural {native.Name} translation of the situation and the points" +
      (native.ScriptRule.Length == 0 ? ". " : $", {native.ScriptRule}. ");
```

  `LevelRules(level, native)`: `a young Vietnamese adult` thành `a young {native.Speaker} adult`. `tips.vocabulary`: `their {native.Name} meaning ({native.JsonField})`. `a Vietnamese learner of English` thành `{native.SpeakerWithArticle} learner of English`. `SituationSchema(native.JsonField)` dựng bằng `LanguageSchema`, thứ tự `title, situation, <native>, points, tips`; mục từ vựng theo thứ tự `english, <native>, partOfSpeech`, bắt buộc `english, <native>`. `ParseTips` nhận tên trường. `ParseSituation` gán `TranslationLanguage = native.Code`.

- [ ] **Step 4:** Chuẩn hóa `TranslationLanguage` bằng `NormalizeNative` cạnh `VietnameseTranslation` trong `PteTaskRules`. `PteWritingSession` truyền `NativeLanguage` vào cả tạo và chấm. Thêm tham số vào các lớp triển khai interface.
- [ ] **Step 5: Chạy** `dotnet test PteFloatingSentence.sln`. Expected: PASS.
- [ ] **Step 6: Commit** `feat: translate PTE situations into the learner's language`

---

### Task 5: Grammar và cache bài học

**Files:** Modify `GrammarLesson.cs`, `AiGrammarTutor.cs`, `GrammarLessonLibrary.cs`, `GrammarPresentation.cs`, `GrammarPage.xaml.cs`, `Mac/GrammarSettingsPage.cs`, `WritingPage.xaml.cs`, các fake `IGrammarTutor`.

**Produces:**
- `GrammarLesson.NativeLanguage` (mặc định `vi`), `GrammarLesson.BuiltInText` (`[JsonIgnore]`, trả `MeaningLanguages.BuiltInText(Language, NativeLanguage)`)
- `CacheKey(string topicKey, WritingExplanationLanguage language, string native)`
- `IGrammarTutor.CreateLessonAsync(topic, language, CancellationToken = default, string nativeLanguage = "vi")`
- `GrammarLessonLibrary.Cached(topic, language, string native = "vi")`, `GetAsync(topic, language, refresh, ct, string native = "vi")`
- `TopicTitle(GrammarTopic topic, string? native = "vi")`

- [ ] **Step 1: Test thất bại** trong `GrammarAiTests`

```csharp
[TestMethod]
public async Task Library_KeepsOneLessonPerNativeLanguage()
{
    var store = new InMemoryGrammarLessonStore();
    var old = AiGrammarTutor.ParseLesson(LessonJson, PresentSimple, WritingExplanationLanguage.Native, Now);
    var legacy = System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(old))!.AsObject();
    legacy.Remove("NativeLanguage");
    store.Save([legacy.Deserialize<GrammarLesson>()!]);

    var tutor = new CountingTutor();
    var library = new GrammarLessonLibrary(tutor, store);
    await library.GetAsync(PresentSimple, WritingExplanationLanguage.Native);
    Assert.AreEqual(0, tutor.Calls, "an old lesson is Vietnamese and must be reused");

    await library.GetAsync(PresentSimple, WritingExplanationLanguage.Native, native: "ko");
    await library.GetAsync(PresentSimple, WritingExplanationLanguage.English, native: "ko");
    Assert.AreEqual(2, tutor.Calls);
    Assert.IsNull(library.Cached(PresentSimple, WritingExplanationLanguage.English, "vi"));
}

[TestMethod]
public void Headings_AreEnglishForOtherLanguages()
{
    var lesson = AiGrammarTutor.ParseLesson(LessonJson, PresentSimple, WritingExplanationLanguage.Native, Now) with { NativeLanguage = "ko" };
    Assert.AreEqual("Examples", GrammarPresentation.ExamplesHeading(lesson.BuiltInText));
    Assert.AreEqual(PresentSimple.Name, GrammarPresentation.TopicTitle(PresentSimple, "ko"));
}
```

  `CountingTutor.CreateLessonAsync` nhận thêm `string nativeLanguage = "vi"` và trả bài `with { NativeLanguage = nativeLanguage }`. Thêm vào `NativeLanguageAiTests`: prompt bài học với `ko` qua `AssertLanguage`, schema có `"korean"`.

- [ ] **Step 2: Chạy, thấy FAIL.**
- [ ] **Step 3: Tutor.** Thay `Vietnamese` trong `BuildPrompt` theo bảng ở Task 3: `for {native.SpeakerWithArticle} learner`, `say how {native.Name} expresses`, `mistakes that {native.Speaker} learners typically make`, `a natural {native.Name} translation`. `vietnameseName` chỉ gửi khi `native.Code == "vi"`, đứng giữa `topic` và `focus`. Giữ tên thuộc tính trong hash:

```csharp
var bytes = JsonSerializer.SerializeToUtf8Bytes(new
{
    system, data, LessonSchema = LessonSchema(native.JsonField), route = router.SelectedRoute(AiFeature.GrammarLesson)
});
```

  `ParseLesson` nhận `MeaningLanguage? native = null`, đọc `native.JsonField` và gán `NativeLanguage`.

- [ ] **Step 4: Library và khóa cache.** Khóa là `$"{topicKey}|{language}|{MeaningLanguages.NormalizeNative(native)}"`, dùng ở cả ba chỗ trong `GrammarLessonLibrary`, kể cả constructor (`lesson.NativeLanguage`).
- [ ] **Step 5: Hai trang Grammar.** Truyền `settings.NativeLanguage` vào `Cached`, `GetAsync`, `TopicTitle` và tooltip dùng `VietnameseName`. Mọi heading và chữ quiz dùng `lesson.BuiltInText`. Khi trang hiện lại, nạp lại nếu ngôn ngữ đổi **và đã có bản lưu**; nếu chưa có thì giữ bài cũ và để nút Rewrite tạo bài mới, không tự gọi AI:

```csharp
var changed = _lesson is not null &&
    (_lesson.Language != ExplanationLanguage || _lesson.NativeLanguage != NativeLanguage);
if (_topic is not null && IsLessonOpen && changed && _library.Cached(_topic, ExplanationLanguage, NativeLanguage) is not null)
    _ = OpenTopicAsync(_topic);
```

  Giữ hành vi hiện tại cho riêng trường hợp đổi English/tiếng mẹ đẻ mà `NativeLanguage` không đổi: vẫn gọi `OpenTopicAsync` như trước.

- [ ] **Step 6: Chạy** `dotnet test PteFloatingSentence.sln`. Expected: PASS, `grammar/hash` không đổi.
- [ ] **Step 7: Commit** `feat: write grammar lessons for the learner's language`

---

### Task 6: SWT, Live Transcript, Conversation

**Files:** Modify `AiSwtReviewer.cs`, `AiTranscriptAssistant.cs`, `TranscriptAssist.cs`, `PtePage.xaml.cs`, `SwtPage.xaml.cs`, `LiveTranscriptPage.xaml(.cs)`, `LiveTranscriptPage.Assist.cs`, `ConversationPage.xaml(.cs)`, `SettingsWindow.xaml.cs`, `Mac/SwtView.cs`, `Mac/PteSkillsPage.cs`.

**Produces:** tham số cuối `string nativeLanguage = "vi"` cho `AiSwtReviewer.ReviewAsync`, `ExplainAsync`, `TranslateAsync` (đổi tên từ `TranslateToVietnameseAsync`), `SummarizeAsync`, `SuggestReplyAsync`, `ReplyAsync`, `OpenConversationAsync`; `MeetingSummary.NativeLanguage`; thuộc tính `Func<string>? NativeLanguage` trên `LiveTranscriptPage`, `ConversationPage`, `PtePage`, `SwtPage`.

- [ ] **Step 1: Test thất bại.** Trong `NativeLanguageAiTests`, gọi cả bảy hàm với `"ko"`, kiểm tra không còn "vietnamese" và "tiếng Việt". Riêng `hintVi` là tên trường cố định của SWT nên không kiểm tra schema của SWT. Thêm:

```csharp
[TestMethod]
public void Summary_NamesTheLanguage()
{
    var summary = new MeetingSummary("Done.", "완료.", [], []) { NativeLanguage = "ko" };
    StringAssert.Contains(summary.ToPlainText(), "Summary (Korean)");
    StringAssert.Contains((summary with { NativeLanguage = "vi" }).ToPlainText(), "Tóm tắt");
}
```

- [ ] **Step 2: Chạy, thấy FAIL.**
- [ ] **Step 3: Assistant.** `ExplainSchema`, `SummarySchema`, `ReplySchema`, `TranslateSchema` thành hàm nhận `MeaningLanguage`, trường `meaning{JsonSuffix}` và `summary{JsonSuffix}`. Mô tả nghĩa giữ câu tiếng Việt cũ cho `vi`, ngôn ngữ khác là `$"Short {native.Name} meaning in this context."`. Các hàm `Parse*` nhận `native` (mặc định `vi`). `PartnerInstruction(level, native)` thay `a Vietnamese learner`; `mix Vietnamese and English`, `briefly in Vietnamese`, `polite everyday Vietnamese` thay bằng `native.Name`. `SWT`: `in Vietnamese` thành `in {native.Name}`; raw string cần thêm `$`.
- [ ] **Step 4: Phụ đề.** Mã ngôn ngữ nằm trong khóa, nên đổi ngôn ngữ tự dịch lại và kết quả về muộn không hiện nhầm:

```csharp
private string Native => MeaningLanguages.NormalizeNative(NativeLanguage?.Invoke());
private static string KeyOf(TranscriptLine line, string native) => $"{native}|{line.Source}|{line.Start:F2}|{line.Text}";
```

  Trong `QueueTranslations`, đọc `var native = Native;` một lần và dùng cho cả khóa lẫn yêu cầu. Thêm `public void RefreshNativeLanguage()`: cập nhật nhãn `"{Name} subtitles"`, gọi `RefreshTranslationsInView()` và `QueueTranslations()`. Nhãn `VI:` thành `{ShortLabel}:`.

- [ ] **Step 5: Conversation.** Khi gửi yêu cầu gợi ý, giữ `native`; nếu khác lúc mở lại hint thì `ResetHint()` rồi bật lại nút theo lượt cuối. Danh sách chủ đề chỉ hiện `Vietnamese` khi `vi`. Tooltip của nút Hint thành "Suggest a reply for this conversation and level".
- [ ] **Step 6: Nối nguồn settings.** Windows: `page.NativeLanguage = () => _draft.Settings.NativeLanguage;` lúc mount. Mac: đọc `_controller.Settings.NativeLanguage` khi bấm AI Review.
- [ ] **Step 7: Chạy** `dotnet test PteFloatingSentence.sln`. Expected: PASS.
- [ ] **Step 8: Commit** `feat: use the learner's language in SWT and meetings`

---

### Task 7: Ô chọn và nhãn trên Windows

**Files:** Modify `DisplayPage.xaml(.cs)`, `SettingsWindow.xaml.cs`, `WritingPresentation.cs`, `WritingPage.xaml(.cs)`, `FloatingWritingPanel.xaml(.cs)`, `FloatingWindow.xaml.cs`, `PteWritingPage.xaml(.cs)`, `RoadmapPage.xaml.cs`, `FlashcardsPage.Check.cs`. Test `SettingsWorkflowTests.cs`, `WritingPageTests.cs`, `FlashcardUiTests.cs`.

**Produces:** `WritingPresentation.ModeLabel(mode, string? native = "vi")`, `SetupSummary(..., string? native = "vi")`, `WritingSubtitle(string? native)`, `PenTooltip(string? native)`.

- [ ] **Step 1: Test thất bại**

```csharp
[TestMethod]
public void Labels_FollowTheNativeLanguage()
{
    Assert.AreEqual("EN → KO", WritingPresentation.ModeLabel(WritingPracticeMode.Reverse, "ko"));
    Assert.AreEqual("Translate Korean sentences into English and get AI feedback", WritingPresentation.WritingSubtitle("ko"));
    StringAssert.Contains(WritingPresentation.SetupSummary([], WritingLevel.Easy, WritingExplanationLanguage.Native, native: "ko"), "Explain in 한국어");
}
```

  Trong `SettingsWorkflowTests`, theo mẫu test Display hiện có: mở trang Display, chọn `ko`, Save → settings lưu có `ko`; Cancel → vẫn `vi`; app đổi sang `ko` khi Settings đang mở rồi Save → vẫn `ko`. Trong `FlashcardUiTests`: ô nghĩa có đúng `en` và `ko`.

- [ ] **Step 2: Chạy, thấy FAIL.**
- [ ] **Step 3: Thẻ đầu trang Display**, dùng style của các thẻ và ComboBox có sẵn trong file:

```xml
<TextBlock FontSize="15" FontWeight="SemiBold" Foreground="{StaticResource TextPrimaryBrush}" Text="My language" />
<TextBlock FontSize="12" Foreground="{StaticResource TextMutedBrush}" Margin="0,4,0,12" TextWrapping="Wrap"
           Text="AI translates and explains English in this language." />
<ComboBox x:Name="NativeLanguageComboBox" DisplayMemberPath="PickerName" Width="310" HorizontalAlignment="Left"
          SelectionChanged="NativeLanguageComboBox_SelectionChanged" />
```

```csharp
public event Action<string>? NativeLanguageChanged;

public string NativeLanguage
{
    get => (NativeLanguageComboBox.SelectedItem as MeaningLanguage)?.Code ?? MeaningLanguages.Vietnamese;
    set => NativeLanguageComboBox.SelectedItem = MeaningLanguages.FindNative(value);
}

private void NativeLanguageComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
{
    if (!_isRendering) NativeLanguageChanged?.Invoke(NativeLanguage);
}
```

  Gán `ItemsSource = MeaningLanguages.Native` trong constructor; đặt giá trị trong khối `_isRendering` của `LoadSettings`; thêm vào `ApplySettings`.

- [ ] **Step 4: `SettingsWindow`.** Đăng ký `NativeLanguageChanged` lúc mount và gỡ cạnh `PenActionChanged -=` khi đóng. Handler gọi `_draft.SetNativeLanguage(code)`, rồi `WritingPageControl?.RefreshFromDraft()`, `FlashcardsPageControl?.LoadSettings(...)`, `LiveTranscriptPageControl?.RefreshNativeLanguage()` và cập nhật tiêu đề trang. Gọi `SetNativeLanguage` trong khối lưu Display. `RefreshUi` gọi thêm `LiveTranscriptPageControl?.RefreshNativeLanguage()`.
- [ ] **Step 5: Nhãn.** Hai trang Writing: `VietnameseExplanationButton.Content = native.NativeName`, `ReverseModeButton.Content = ModeLabel(Reverse, native)`, tooltip theo `native.Name`; gán `_session.NativeLanguage` ngay trước mỗi `GenerateAsync`. `PteWritingPage`: gán session trong `ApplyLanguageSetting`, tiêu đề `$"{MeaningLanguages.FindNative(task.TranslationLanguage).Name} translation"`. `RoadmapPage`: chỉ hiện `VietnameseTitle` khi `vi`. Flashcards: `ItemsSource = MeaningLanguages.ForFlashcards(_settings.NativeLanguage)`, đặt lại mỗi lần render. `DeepAnalysisPanel` không cần đổi: `AnalyzeAsync` lấy ngôn ngữ từ prompt.
- [ ] **Step 6: Quét chữ còn sót**

```powershell
git grep -n -E "Vietnamese|Tiếng Việt|EN → VI" -- "src/PteFloatingSentence.Windows/*.xaml" "src/PteFloatingSentence.Windows/*Page*.cs" "src/PteFloatingSentence.Windows/Floating*.cs"
```

  Expected: chỉ còn tên biến, tên control, thuộc tính dữ liệu và chữ mặc định trong XAML được code thay lúc load.

- [ ] **Step 7: Chạy test Windows**, rồi **commit** `feat(windows): choose my language in Display`

---

### Task 8: Ô chọn và nhãn trên macOS

**Files:** Modify `Mac/SettingsWindow.cs`, `WritingPracticeView.cs`, `WritingPracticeView.Layout.cs`, `PteWritingSettingsPage.cs`, `FlashcardSettingsPage.cs`, `SentenceWindow.cs`. Test `LearningPageTests.cs`, `FlashcardTabTests.cs`.

- [ ] **Step 1: Test thất bại**, theo mẫu test Settings trong `SentenceWindowRenderTests`: chọn `ko` ở Display, bấm nút lưu Display → `controller.Settings.NativeLanguage == "ko"`; trang Writing có nút `한국어` và `EN → KO`; ô nghĩa Flashcards có hai mục.
- [ ] **Step 2: Chạy, thấy FAIL** `dotnet test tests/PteFloatingSentence.Mac.Tests`
- [ ] **Step 3: Thẻ đầu trang**

```csharp
private readonly ComboBox _nativeLanguage = new()
{
    Width = 310, HorizontalAlignment = HorizontalAlignment.Left,
    ItemsSource = MeaningLanguages.Native.Select(l => new ComboBoxItem { Content = l.PickerName, Tag = l.Code }).ToArray()
};

// BuildDisplayPage, first card:
_nativeLanguage.SelectionChanged += (_, _) => { if (!_refreshing) _displayEditsDirty = true; };
var language = PanelCard(Column(Heading("My language"),
    Hint("AI translates and explains English in this language."), _nativeLanguage));

// SaveDisplay:
NativeLanguage = (_nativeLanguage.SelectedItem as ComboBoxItem)?.Tag as string ?? settings.NativeLanguage,

// Refresh, inside if (!_displayEditsDirty):
_nativeLanguage.SelectedItem = _nativeLanguage.Items.OfType<ComboBoxItem>()
    .First(i => (string)i.Tag! == MeaningLanguages.NormalizeNative(settings.NativeLanguage));
```

  Cửa sổ sở hữu control nên handler này không cần gỡ. `SaveDisplay` gọi `VocabularyCheckRules.Normalize` trước `_controller.Update`, để `FlashcardMeaningLanguage` đổi theo ngay.

- [ ] **Step 4: Nhãn.** Nút giải thích dùng `FindNative(Settings.NativeLanguage).NativeName`; `ModeLabel` và `SetupSummary` truyền mã; gán `_session.NativeLanguage` trước khi tạo và chấm ở Writing và PTE Writing; tiêu đề `_translated.Header` theo `TranslationLanguage`; tooltip dùng `PenTooltip`; subtitle Writing dùng `WritingSubtitle` và cập nhật trong `Refresh`; Flashcards dùng `ForFlashcards` ở cả danh sách, chỉ số và chỗ lưu.
- [ ] **Step 5: Chạy test Mac**, rồi **commit** `feat(mac): choose my language in Display`

---

### Task 9: Guide và kiểm tra cuối

**Files:** Modify `docs/guide/lessons.js`, `simulator.js`, `beginner.js`, `examples.js`, `guide.js`; `README.md`.

- [ ] **Step 1:** Thêm bài "Chọn tiếng mẹ đẻ | Choose my language" với ID ổn định trong `lessonIds`, dùng `IDX`, trạng thái `1` (Preview). Có mục đích, khi nào dùng, các bước Display → My language → Save. Simulator Display có thẻ mới. Ghi rõ Live Transcript và Conversation chỉ có trên Windows.
- [ ] **Step 2:** Mở `docs/guide/index.html`, xem mọi bài bằng VI và EN, `#start` và `#api-keys-*`. Expected: không lỗi JS, `swtInterval === null` khi mới tải.
- [ ] **Step 3: Kiểm tra toàn bộ**

```powershell
dotnet build PteFloatingSentence.sln -p:EnableWindowsTargeting=true
dotnet test PteFloatingSentence.sln
git diff main -- tests/PteFloatingSentence.Windows.Tests/Goldens
```

  Expected: build sạch, test PASS. File golden chỉ có một commit, ở Task 1: `git log --oneline -- tests/PteFloatingSentence.Windows.Tests/Goldens` ra đúng một dòng.

- [ ] **Step 4: Chạy app thật trên Windows.** Sao lưu `%LOCALAPPDATA%\PteFloatingSentence` trước. Kiểm tra: bài Grammar tiếng Việt đã lưu mở ngay; đổi sang `ko`, `zh-Hans`, `th` và tạo Writing, Grammar; chữ Hindi hiển thị đúng; đổi về `vi` vẫn thấy dữ liệu cũ. Bước này dùng lượt AI thật nên hỏi người dùng trước.
- [ ] **Step 5: macOS.** Nếu không có máy Mac, ghi rõ "chỉ build và test headless, chưa chạy trên Mac".
- [ ] **Step 6: Review lifecycle:** mọi `+=` mới, `CancellationTokenSource` và callback muộn đều có đường dọn dẹp.
- [ ] **Step 7: Commit** `docs: add the native language guide`. Báo kết quả riêng từng nền tảng và hỏi trước khi merge hoặc mở PR.

## Đối chiếu spec

| Mục spec | Task |
| --- | --- |
| 3 Chọn ngôn ngữ, nhãn | 7, 8 |
| 4 Danh sách, settings | 2 |
| 4 Nội dung đã lưu | 4 (PTE), 5 (Grammar) |
| 5 AI, prompt `vi` không đổi | 1, 3–6 |
| 5 Độ dài câu, dịch ngược | 3 |
| 6 Đổi giữa chừng | 3 (Writing), 5 (Grammar), 6 (phụ đề, hint) |
| 7 Lỗi, font | 3–5 giữ thông báo lỗi cũ; 9 xem font |
| 8 Kiểm thử | mọi task |
| 9 Guide | 9 |
