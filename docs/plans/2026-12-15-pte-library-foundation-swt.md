# Topic Library, Foundation Skills & SWT Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use subagent-driven-development (recommended) or executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Người học mở một chủ đề, luyện từng kỹ năng với cùng passage, viết SWT có hoặc không có gợi ý, xem lỗi và thử lại trên đề mới.

**Architecture:** Core chứa dữ liệu và quy tắc thuần. WPF điều phối phiên, lưu JSON cục bộ và gọi AI qua client hiện có. Ba mốc phát hành độc lập dùng chung ID đề và lịch sử.

**Tech Stack:** .NET 9, WPF net9.0-windows, System.Text.Json, MSTest, FluentAssertions cho Windows.

## Global Constraints

- [Roadmap tổng thể](../specs/2026-12-15-pte-skills-roadmap.md). Phạm vi là giai đoạn 1–3. Thiết kế đề xuất cho PTE Academic.
- [Pearson – Summarize Written Text](https://www.pearsonpte.com/pte-academic/test-format/speaking-writing/) quy định passage tối đa 300 từ, trả lời một câu hoàn chỉnh, 5–75 từ, 10 phút. Các giới hạn luyện riêng và cách tách từ bên dưới là lựa chọn của app.
- Không khóa SWT sau Foundation. Không gọi mic, loopback hoặc AI ngầm. Đề cài sẵn, bài tập, đồng hồ, lưu bài và tự đối chiếu dùng được offline. Không chấm điểm Pearson.
- Dùng nhánh local feature/live-transcript-assist tại 1a07019 làm mốc. Khi bắt đầu code, tạo nhánh codex/pte-library-foundation-swt từ mốc này trong checkout dành cho PTE. Kiểm tra lại HEAD nếu meeting đã tiến thêm. Không gộp lịch sử PTE vào Writing hay Meeting.

---

## Cơ sở chọn nhánh

feature/live-transcript-assist chứa bb805a6 của feature/live-transcript và thêm 14 commit tại thời điểm khảo sát. Dẫn chiếu dưới đây tính từ gốc worktree assist.

- src/PteFloatingSentence.Windows/ConversationPage.xaml.cs dòng 169–181 tạo LiveTranscriptOptions với IncludeMicrophone=true, IncludeSystemAudio=false, lấy device đã chọn và tạo LiveTranscriptSession với store: null. LiveTranscript/LiveTranscriptSession.cs dòng 55 chọn nguồn theo hai cờ. Đây là điểm tái sử dụng cho speaking.
- src/PteFloatingSentence.Core/LiveTranscript.cs dòng 268–279 lưu Lines, Summary và thời lượng trong TranscriptRecording. Kiểu này không chứa PCM hay đường dẫn WAV. Trước RL cần thử phát đề → dừng phát → thu mic → stop/dispose → nghe lại file nếu đã bổ sung lưu audio riêng. Kiểm tra không lẫn tiếng hệ thống, không ghi vào lịch sử meeting, thiết bị bận và huỷ giữa chừng.
- src/PteFloatingSentence.Windows/App.xaml.cs dòng 72–82 khởi tạo SwitchingJsonClient. Infrastructure/IJsonLlmClient.cs có HasKey và GenerateJsonAsync. Dùng client này cho hai yêu cầu độc lập tạo passage và review. Infrastructure/IWritingCoach.cs dòng 24–36 dành cho dịch câu, giữ nguyên contract.
- src/PteFloatingSentence.Core/WritingRoadmap.cs dòng 51–54 để trống Stage 6. Thêm lối tắt đến SWT ở RoadmapPage, giữ quy tắc mở khóa và tiến độ stage cũ. Essay vẫn chưa triển khai.

## Hành trình và dữ liệu mẫu

Settings → PTE Skills → Library → Environment B1 → Urban trees → Foundation hoặc SWT. Trang chi tiết cho xem tiêu đề, độ khó, số từ, trạng thái và lần gần nhất. Ở Timed chỉ hiện passage sau Start. Đề đã mở ở Foundation phải mang nhãn đã xem.

| ID câu | Passage mẫu ngắn dùng cho test | Nhãn và ý |
|---|---|---|
| s1 | Urban trees can reduce summer heat in cities. | Main, heat |
| s2 | Their shade limits the amount of sunlight reaching pavements. | Support, shade |
| s3 | For example, a shaded bus stop can feel cooler at noon. | Example |
| s4 | However, young trees need regular watering during dry periods. | Support, water |

Ghi chú mẫu “trees ↓ heat / shade / young trees need water”. Một câu tham khảo “Urban trees reduce summer heat by shading pavements, although young trees require regular watering in dry weather.” Nếu thiếu water, chỉ ra s4 và mời thử lại với although. Nếu viết “trees require no water”, báo mâu thuẫn. Không dùng trùng keyword để suy ra hiểu đúng.

## Bản đồ file và quy trình

C = src/PteFloatingSentence.Core, W = src/PteFloatingSentence.Windows, TC = tests/PteFloatingSentence.Core.Tests, TW = tests/PteFloatingSentence.Windows.Tests. Các đường dẫn C/, W/, TC/, TW/ bên dưới dùng đúng bốn thư mục này. Tên mới là thiết kế đề xuất. Test đặt theo tên lớp trong lệnh lọc, đuôi .cs. Mỗi task chạy từ gốc solution. Khi test đỏ, kiểm tra đúng nguyên nhân thiếu hành vi. Khi xanh phải thấy số test chạy lớn hơn 0. Chỉ stage file của task.

### Hợp đồng Core đề xuất

```csharp
public enum Role { Main, Support, Example }
public record Sentence(string Id, string Text, Role Role);
public record Idea(string Id, string SentenceId, string Meaning, string[] Aliases);
public record Passage(string Id, int Revision, string Topic, string Level, string Title,
    Sentence[] Sentences, Idea[] Ideas, string[] Collocations, string ModelAnswer);
public record Attempt(Guid Id, string PassageId, int Revision, string Mode,
    DateTimeOffset StartedUtc, DateTimeOffset? SubmittedUtc, string Answer,
    string[] SelectedIds, string Notes, Guid? RetryOf, bool TimedOut);
public record FormResult(int Words, int Sentences, bool HasTerminal, bool NeedsReview);
public record Finding(string IdeaId, string Status, string Evidence, string HintVi);
public record Review(Finding[] Ideas, string[] Grammar, string[] Vocabulary, string Rewrite);
```

Đặt trong namespace PteFloatingSentence.Core.Pte. Passage bất biến sau khi lưu, chỉnh sửa tạo revision mới. Mode lưu mã ổn định keywords, main, notes, paraphrase, combine, guided, timed. Lưu nhãn từng câu vào SelectedIds dạng s1:Main, tách ID trước khi gọi Missing. Lưu Seen riêng theo ID/revision. Lưu review riêng theo Attempt.Id. Dùng một draft đang mở cho mỗi bộ passage/revision/mode. Không lưu secret, thiết lập meeting hay nội dung clipboard.

## A · Topic Library — chọn, xem và lưu đề

### Task 1 — Kho đề offline

**Files** C/Pte/Passage.cs, C/Pte/Catalog.cs, C/Pte/SeedPassages.cs. Test `TC/CatalogTests.cs`.

**Interfaces** Catalog.Validate(Passage p) → string[] và Catalog.Seeds → IReadOnlyList<Passage>.

- [ ] Dùng mẫu Urban trees. Đảo ID s4 thành s2 phải báo trùng. Thay SentenceId của water thành s9 phải báo nguồn không tồn tại. Test 300/301 từ.

```csharp
Assert.IsTrue(Catalog.Seeds.All(p => Catalog.Validate(p).Length == 0));
```

- [ ] Chạy `dotnet test tests/PteFloatingSentence.Core.Tests --filter "FullyQualifiedName~CatalogTests"` và xác nhận test đỏ.
- [ ] Tạo Sentence, Role, Idea, Passage. Ghép Text theo thứ tự bằng một dấu cách. Chặn ID rỗng/trùng, level ngoài B1/B2/C1, thiếu Main, alias rỗng, thiếu đáp án, nguồn sai hoặc vượt 300 từ.
- [ ] Soạn 6 passage gốc 120–220 từ, mỗi đề có 1 ý chính, 2 ý hỗ trợ, ví dụ, 3 collocation và câu mẫu. Education B1 gồm peer tutoring, spaced practice. Environment B1 gồm urban trees, food waste. Technology B2 gồm remote work, automated translation. Review thủ công ý và câu mẫu.
- [ ] Chạy lại `dotnet test tests/PteFloatingSentence.Core.Tests --filter "FullyQualifiedName~CatalogTests"` và xác nhận toàn bộ test đã chọn đều xanh.
- [ ] Kiểm tra `git diff --cached --stat` sau khi stage đúng phạm vi, rồi `git commit -m "feat(pte): seed validated PTE passages"`.

### Task 2 — Lưu tiến độ và đề riêng

**Files** C/Pte/Attempt.cs, W/Infrastructure/PteStore.cs. Test `TW/PteStoreTests.cs`.

**Interfaces** PteStore(string directory), Save(Passage p), Save(Attempt a), Passages(), Attempts() trả về mảng tương ứng.

- [ ] Dùng thư mục tạm. Lưu nháp rồi nộp hai lần cùng GUID, mở lại chỉ thấy một lần nộp. Thêm file hỏng vẫn đọc được bài khác.

```csharp
store.Attempts().Count(a => a.Id == submitted.Id).Should().Be(1);
```

- [ ] Chạy `dotnet test tests/PteFloatingSentence.Windows.Tests --filter "FullyQualifiedName~PteStoreTests"` và xác nhận test đỏ.
- [ ] Lưu dưới LocalApplicationData/EnglishFloating/Pte/v1, tách passages và attempts. Tên file dùng GUID do app tạo. Ghi file tạm cùng thư mục rồi thay thế. Giữ file hỏng và báo tên file.
- [ ] Upsert theo ID, chặn nháp ghi đè bài đã nộp. Giữ revision cũ để xem lại. Nếu lỗi ghi, giữ dữ liệu trong bộ nhớ và cho Retry Save.
- [ ] Chạy lại `dotnet test tests/PteFloatingSentence.Windows.Tests --filter "FullyQualifiedName~PteStoreTests"` và xác nhận toàn bộ test đã chọn đều xanh.
- [ ] Kiểm tra `git diff --cached --stat` sau khi stage đúng phạm vi, rồi `git commit -m "feat(pte): persist versioned PTE work"`.

### Task 3 — Library trong Settings

**Files** W/SettingsPageId.cs, W/SettingsWindow.xaml:417–435 và 516–534, W/SettingsWindow.xaml.cs:128–129 và 193, W/PtePage.xaml, W/PtePage.xaml.cs, W/PteLibrary.cs. Test `TW/PteLibraryTests.cs`.

**Interfaces** PteLibrary.Filter(IEnumerable<Passage> items, string topic, string level) → Passage[] và PtePage.Open(Passage p).

- [ ] Kiểm tra Environment/B1 có hai đề, Technology/B1 rỗng, Clear filters khôi phục sáu đề. Test mở trang và quay lại giữ bộ lọc.

```csharp
PteLibrary.Filter(Catalog.Seeds, "Environment", "B1").Should().HaveCount(2);
```

- [ ] Chạy `dotnet test tests/PteFloatingSentence.Windows.Tests --filter "FullyQualifiedName~PteLibraryTests"` và xác nhận test đỏ.
- [ ] Thêm PteSkills cuối enum, nav, section, visibility và title. Dùng ListBox chọn topic/level, danh sách đề, khung chi tiết. Chỉ hiển thị hành động đã làm xong.
- [ ] Gộp seed và đề người dùng theo ID/revision mới nhất. Hiển thị New, Seen, In progress, Submitted. Lưu Seen khi lộ passage. Đếm số đề khác nhau đã nộp SWT trên tổng đề, không tăng vì retry.
- [ ] Chạy lại `dotnet test tests/PteFloatingSentence.Windows.Tests --filter "FullyQualifiedName~PteLibraryTests"` và xác nhận toàn bộ test đã chọn đều xanh.
- [ ] Kiểm tra `git diff --cached --stat` sau khi stage đúng phạm vi, rồi `git commit -m "feat(pte): browse PTE topics in settings"`.

### Task 4 — AI tạo đề có xem trước

**Files** W/Infrastructure/AiPteAuthor.cs, W/App.xaml.cs:72–82, W/SettingsWindow.xaml.cs, W/PtePage.xaml và .xaml.cs. Test `TW/AiPteAuthorTests.cs`.

**Interfaces** AiPteAuthor(IJsonLlmClient client).GenerateAsync(string topic, string level, CancellationToken ct) → Task<Passage>.

- [ ] Fake client trả JSON đúng, thiếu ý, ID sai và huỷ request. Generate xong chưa có file. Save một lần tạo một đề, Cancel giữ nguyên số đề.

```csharp
Catalog.Validate(await author.GenerateAsync("Health", "B2", CancellationToken.None)).Should().BeEmpty();
```

- [ ] Chạy `dotnet test tests/PteFloatingSentence.Windows.Tests --filter "FullyQualifiedName~AiPteAuthorTests"` và xác nhận test đỏ.
- [ ] Yêu cầu JSON theo Passage trừ Id và Revision. Prompt tạo đoạn tiếng Anh nguyên bản 120–220 từ theo level, kèm nhãn từng câu, ý có dẫn chứng, aliases, collocations và một câu mẫu. App cấp GUID và revision 1. Validate trước Preview.
- [ ] Hiện provider và dữ liệu gửi trước Generate. Không có key vẫn duyệt seed. Cho xem passage, nhãn, câu mẫu, Regenerate/Discard/Save. Gắn nhãn AI và đã xem sau Preview. Không dùng kết quả cũ sau đổi topic.
- [ ] Chạy lại `dotnet test tests/PteFloatingSentence.Windows.Tests --filter "FullyQualifiedName~AiPteAuthorTests"` và xác nhận toàn bộ test đã chọn đều xanh.
- [ ] Kiểm tra `git diff --cached --stat` sau khi stage đúng phạm vi, rồi `git commit -m "feat(pte): preview AI authored passages"`.

## B · Foundation Skills — luyện trọn một passage offline

### Task 5 — Tìm ý và keyword

**Files** C/Pte/FoundationRules.cs, W/FoundationPage.xaml, W/FoundationPage.xaml.cs, W/PtePage.xaml.cs. Test `TC/FoundationRulesTests.cs`.

**Interfaces** FoundationRules.Missing(Passage p, string[] selectedIds) → string[] và Match(Idea idea, string text) → bool.

- [ ] Chọn s1,s2,s3 phải chỉ ra s4 còn thiếu và s3 là ví dụ. Kiểm tra heat không khớp theater, chữ hoa và dấu câu không đổi kết quả.

```csharp
CollectionAssert.AreEqual(new[] { "s4" }, FoundationRules.Missing(trees, ["s1","s2","s3"]));
```

- [ ] Chạy `dotnet test tests/PteFloatingSentence.Core.Tests --filter "FullyQualifiedName~FoundationRulesTests"` và xác nhận test đỏ.
- [ ] Render câu thành vùng chọn bằng bàn phím hoặc chuột. Người học đánh dấu Main/Support/Example, sau đó gõ keyword. Ẩn nhãn đúng đến Check.
- [ ] So ID và nhãn độc lập. Match alias nguyên cụm theo ranh giới từ, bỏ khác biệt hoa thường và khoảng trắng. Hiện số ý có từ khóa trùng trên tổng ý, cho tự đối chiếu paraphrase. Lưu hai lượt main và keywords.
- [ ] Chạy lại `dotnet test tests/PteFloatingSentence.Core.Tests --filter "FullyQualifiedName~FoundationRulesTests"` và xác nhận toàn bộ test đã chọn đều xanh.
- [ ] Kiểm tra `git diff --cached --stat` sau khi stage đúng phạm vi, rồi `git commit -m "feat(pte): practice ideas and keyword recall"`.

### Task 6 — Ghi chú, paraphrase và ghép câu

**Files** W/FoundationPage.xaml, W/FoundationPage.xaml.cs, W/FoundationSession.cs, W/PtePage.xaml.cs. Test `TW/FoundationSessionTests.cs`.

**Interfaces** FoundationSession(Passage passage).Next(string mode) → string và BuildDraft() → string.

- [ ] Nhập notes, paraphrase, combine rồi Back. Kiểm tra nội dung từng bước còn nguyên, BuildDraft lấy câu ghép và không lộ ModelAnswer.

```csharp
session.Next("notes").Should().Be("paraphrase");
```

- [ ] Chạy `dotnet test tests/PteFloatingSentence.Windows.Tests --filter "FullyQualifiedName~FoundationSessionTests"` và xác nhận test đỏ.
- [ ] Notes cho ghi tự do và bật/tắt passage. Paraphrase hiển thị câu chính, cho viết lại rồi đối chiếu aliases. Combine cho sắp xếp các ý đã chọn, chọn liên từ theo quan hệ nguyên nhân, tương phản hoặc bổ sung và nhập một câu.
- [ ] Sau Check hiển thị ý nguồn, câu mẫu và checklist giữ nghĩa, chủ ngữ, liên từ. Lưu từng lượt riêng, hiển thị tự đánh giá tách khỏi kết quả tự động. Cho bỏ qua, làm lại và phục hồi sau khởi động.
- [ ] Chạy lại `dotnet test tests/PteFloatingSentence.Windows.Tests --filter "FullyQualifiedName~FoundationSessionTests"` và xác nhận toàn bộ test đã chọn đều xanh.
- [ ] Kiểm tra `git diff --cached --stat` sau khi stage đúng phạm vi, rồi `git commit -m "feat(pte): practice notes paraphrase and combining"`.

## C · SWT — tự luyện, thi thử và sửa bài

### Task 7 — Bộ kiểm tra hình thức SWT

**Files** C/Pte/SwtForm.cs, TC/CatalogTests.cs. Test `TC/SwtFormTests.cs`.

**Interfaces** SwtForm.Check(string answer) → FormResult.

- [ ] Test rỗng, 4/5/75/76 từ, hai câu, thiếu dấu kết, dấu chấm thập phân, Dr., e.g., U.S., don’t, well-being, dấu ngoặc kép cuối câu và xuống dòng.

```csharp
Assert.AreEqual(5, SwtForm.Check("Young trees require regular watering.").Words);
```

- [ ] Chạy `dotnet test tests/PteFloatingSentence.Core.Tests --filter "FullyQualifiedName~SwtFormTests"` và xác nhận test đỏ.
- [ ] Đếm cụm chữ/số có apostrophe hoặc hyphen nội bộ là một từ, số thập phân là một. Chuẩn hóa khoảng trắng. Bỏ dấu chấm nội bộ của số và viết tắt khi tìm ranh giới câu.
- [ ] Kiểm tra một câu có dấu kết, đánh dấu NeedsReview khi viết tắt cuối câu gây mơ hồ. Hiện cảnh báo riêng cho số từ và câu. Không suy ra câu đủ ngữ pháp từ dấu câu. Kiểm tra toàn bộ model answer của seed.
- [ ] Chạy lại `dotnet test tests/PteFloatingSentence.Core.Tests --filter "FullyQualifiedName~SwtFormTests"` và xác nhận toàn bộ test đã chọn đều xanh.
- [ ] Kiểm tra `git diff --cached --stat` sau khi stage đúng phạm vi, rồi `git commit -m "feat(pte): check SWT form locally"`.

### Task 8 — Guided và Timed

**Files** W/SwtPage.xaml, W/SwtPage.xaml.cs, W/SwtSession.cs, W/PtePage.xaml.cs, W/Infrastructure/PteStore.cs. Test `TW/SwtSessionTests.cs`.

**Interfaces** SwtSession(Attempt draft, TimeProvider clock).Remaining → TimeSpan và Submit() → Attempt.

- [ ] Fake clock tại 09:59 còn 1 giây, 10:00 tự nộp, double click cùng tick chỉ có một bản ghi. Đóng mở sau 11 phút phải nộp nháp cuối.

```csharp
session.Remaining.Should().Be(TimeSpan.Zero);
```

- [ ] Chạy `dotnet test tests/PteFloatingSentence.Windows.Tests --filter "FullyQualifiedName~SwtSessionTests"` và xác nhận test đỏ.
- [ ] Guided cho xem ghi chú, bỏ ví dụ, rút còn ý chính và chỉnh câu từ BuildDraft nếu chọn chuyển. Timed mở trắng sau Start, không hints, không mang nháp Guided, hiện thời gian và số từ.
- [ ] Tính hạn từ StartedUtc + 10 phút, clamp về 0. Lưu khi Start, debounce 500 ms, flush khi rời trang. Huỷ pending save lúc Submit. Kiểm tra lại deadline khi mở app. Nộp kể cả rỗng, khóa editor, lưu trước khi review.
- [ ] Chạy lại `dotnet test tests/PteFloatingSentence.Windows.Tests --filter "FullyQualifiedName~SwtSessionTests"` và xác nhận toàn bộ test đã chọn đều xanh.
- [ ] Kiểm tra `git diff --cached --stat` sau khi stage đúng phạm vi, rồi `git commit -m "feat(pte): run guided and timed SWT sessions"`.

### Task 9 — Feedback và viết lại

**Files** C/Pte/Review.cs, W/Infrastructure/AiSwtReviewer.cs, W/Infrastructure/PteStore.cs, W/SwtPage.xaml và .xaml.cs, W/App.xaml.cs, W/SettingsWindow.xaml.cs. Test `TW/AiSwtReviewerTests.cs`.

**Interfaces** AiSwtReviewer(IJsonLlmClient client).ReviewAsync(Passage p, Attempt a, CancellationToken ct) → Task<Review>.

- [ ] Fake response đảo nghĩa water, thiếu ID, lặp ID, quote không tồn tại, timeout và trả về sau khi đổi bài. Không ghi nhầm review hoặc tạo lại attempt.

```csharp
review.Ideas.Single(i => i.IdeaId == "water").Status.Should().Be("contradicted");
```

- [ ] Chạy `dotnet test tests/PteFloatingSentence.Windows.Tests --filter "FullyQualifiedName~AiSwtReviewerTests"` và xác nhận test đỏ.
- [ ] Sau nộp luôn cho xem form, đáp án và dẫn chứng từng ý. Nút AI Review gửi duy nhất passage, ý và bài làm. Coi nội dung là dữ liệu. Yêu cầu mỗi ID đúng một lần, status covered/partial/missing/contradicted, trích nguyên văn bài làm hoặc rỗng nếu missing, giải thích tiếng Việt, grammar, vocabulary và rewrite tiếng Anh.
- [ ] Kiểm tra schema, ID, trích dẫn và form rewrite. Lưu review theo GUID, báo lỗi và cho thử lại khi sai. Không key vẫn tự so sánh được. Retry tạo GUID mới với RetryOf. Hiện hai bản cạnh nhau và ý đã sửa.
- [ ] Chạy lại `dotnet test tests/PteFloatingSentence.Windows.Tests --filter "FullyQualifiedName~AiSwtReviewerTests"` và xác nhận toàn bộ test đã chọn đều xanh.
- [ ] Kiểm tra `git diff --cached --stat` sau khi stage đúng phạm vi, rồi `git commit -m "feat(pte): review SWT evidence and retries"`.

### Task 10 — Lối vào Roadmap và kiểm thử tích hợp

**Files** W/RoadmapPage.xaml.cs:167–181, W/SettingsWindow.xaml.cs, C/WritingRoadmap.cs:51–54, W/PtePage.xaml.cs, README.md. Test `TW/PteFlowTests.cs`.

**Interfaces** RoadmapPage.SwtRequested là event Action, PtePage.OpenSwtLibrary() mở bộ chọn đề.

- [ ] Dựa vào harness RoadmapUiTests. Stage 6 mở PTE Skills dù chưa hoàn thành stage 5. Không đổi CurrentStage, WritingHistory hay danh sách meeting.

```csharp
window.SelectedPage.Should().Be(SettingsPageId.PteSkills);
```

- [ ] Chạy `dotnet test tests/PteFloatingSentence.Windows.Tests --filter "FullyQualifiedName~PteFlowTests"` và xác nhận test đỏ.
- [ ] Thêm nút Practice SWT riêng bên cạnh Stage 6. Sửa mô tả để chỉ Essay còn Coming soon. Hiển thị Last attempt, Retry và Unseen passage cùng topic. Khi hết đề mới, gợi ý đổi topic.
- [ ] Chạy checklist cuối, cập nhật README với đường dẫn UI, dữ liệu cục bộ, offline, nội dung gửi AI, giới hạn bộ đếm và cách luyện lại.
- [ ] Chạy lại `dotnet test tests/PteFloatingSentence.Windows.Tests --filter "FullyQualifiedName~PteFlowTests"` và xác nhận toàn bộ test đã chọn đều xanh.
- [ ] Kiểm tra `git diff --cached --stat` sau khi stage đúng phạm vi, rồi `git commit -m "feat(pte): connect roadmap and verify PTE flow"`.

## Nghiệm thu

- [ ] Mốc A. Không cấu hình key, chọn và lọc đủ sáu đề, khởi động lại vẫn còn trạng thái. Fake client sinh thêm một đề sau khi Save, huỷ không tạo đề. Không đưa câu mẫu lên trang chọn đề.
- [ ] Mốc B. Làm Urban trees, chọn nhầm ví dụ thay s4, kiểm tra giải thích. Ghi chú, đổi thứ tự, ghép câu, đóng và mở lại. Thử chỉ dùng bàn phím. Kiểm tra cả 5 kỹ năng có lượt riêng.
- [ ] Mốc C. Chuyển câu ghép sang Guided, nộp, sửa theo feedback và so sánh hai lượt. Chọn đề chưa thấy, chạy Timed, thử sleep/resume và mở lại sau hạn. Không cộng hai lần tiến độ. Không thay đổi stage hay bật mic.
- [ ] Kiểm tra mất mạng khi review, đổi đề khi request đang chạy, thư mục chỉ đọc và JSON hỏng. Bài cũ vẫn đọc được, lỗi có hành động phục hồi, không gửi lại tự động.
- [ ] Trên Windows chạy `dotnet test PteFloatingSentence.sln -c Release` và `dotnet build PteFloatingSentence.sln -c Release`. So với baseline trước Task 1, yêu cầu không thêm lỗi build hoặc test. Smoke test Settings, Writing, Roadmap, Conversation và Live Transcript.
- [ ] Với 6 đề, mỗi đề thử câu đúng, bản paraphrase, thiếu ý và đảo nghĩa. Ghi lại false positive/negative theo provider trước khi bật nhận xét AI cho người dùng. Nếu AI chưa ổn định, vẫn phát hành phần tự đối chiếu.

**Thứ tự thực hiện** 1 → 2 → 3 → 4 → 5 → 6 → 7 → 8 → 9 → 10. Khi cần bản dùng thử sớm, có thể hoãn 4 và phần AI của 9. Ưu tiên hoàn thành một vòng tự học offline trước khi mở rộng kho đề.
