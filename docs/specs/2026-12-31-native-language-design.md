# Tiếng mẹ đẻ cho người học tiếng Anh (giai đoạn 1)

Trạng thái: chờ duyệt. Ngày: 2026-12-31. Nền tảng: Windows và macOS.

## 1. Mục tiêu

Người nói tiếng Hàn, Trung, Nhật, Thái... học tiếng Anh bằng app này như người Việt đang học: đề dịch, nghĩa,
giải thích và lỗi thường gặp đều theo tiếng mẹ đẻ của họ.

Xong khi:

1. Chọn `한국어` trong Settings thì mọi nội dung AI mới tạo dùng tiếng Hàn ở những chỗ hiện nay dùng tiếng Việt.
2. Người đang dùng app không phải làm gì: tiếng mẹ đẻ là tiếng Việt, dữ liệu và lựa chọn cũ giữ nguyên,
   prompt AI không đổi và bài Grammar đã lưu không phải tạo lại.

## 2. Ngoài phạm vi

- Học tiếng Trung, tiếng Hàn hay ngôn ngữ khác ngoài tiếng Anh (giai đoạn 2).
- Dịch menu, nút bấm và thông báo của app. Giao diện vẫn là tiếng Anh.
- Ngôn ngữ viết từ phải sang trái (Ả Rập, Urdu, Do Thái), vì cần sửa bố cục riêng.
- Dịch lại nội dung đã lưu. Nội dung cũ giữ ngôn ngữ lúc tạo.
- Dịch `docs/guide/` sang ngôn ngữ khác ngoài Việt và Anh.

## 3. Trải nghiệm người dùng

### Chọn ngôn ngữ

- Thẻ **My language** nằm đầu trang Settings → APP → **Display**, trên cả hai app. Không đặt ở `SetupPage`,
  vì trang đó là "Sentences", dùng quản lý study list.
- Một ô chọn hiện tên bản ngữ kèm tên tiếng Anh, ví dụ `한국어 (Korean)`.
- Dòng mô tả: "AI translates and explains English in this language."
- Đổi là áp dụng cho yêu cầu AI kế tiếp, không cần khởi động lại.

Danh sách ban đầu:

| Mã | Ngôn ngữ | Mã | Ngôn ngữ |
| --- | --- | --- | --- |
| `vi` | Tiếng Việt | `hi` | हिन्दी |
| `zh-Hans` | 简体中文 | `ne` | नेपाली |
| `zh-Hant` | 繁體中文 | `es` | Español |
| `ko` | 한국어 | `pt` | Português |
| `ja` | 日本語 | `fr` | Français |
| `th` | ไทย | `ru` | Русский |
| `id` | Bahasa Indonesia | | |

### Giải thích bằng tiếng Anh hay tiếng mẹ đẻ

Nút hai lựa chọn hiện có vẫn giữ. Nút `Tiếng Việt` đổi nhãn theo tiếng mẹ đẻ, ví dụ `English | 한국어`.

### Thay đổi theo từng trang

| Trang | Khi tiếng mẹ đẻ là X |
| --- | --- |
| Writing (trang và bảng nổi) | Đề, nghĩa và gợi ý từ vựng bằng X. Chế độ `EN → VI` thành `EN → KO`, `EN → ZH`... |
| PTE Writing | Bản dịch tình huống và nghĩa từ vựng bằng X. Tiêu đề khung thành "Korean translation". |
| PTE Skills (SWT) | Nhận xét bằng X. Hiện luôn là tiếng Việt, không có lựa chọn tiếng Anh; giữ hành vi đó với X. |
| Grammar | Bản dịch ví dụ bằng X; lỗi thường gặp và phần so sánh theo người nói X. |
| Flashcards | Ô chọn nghĩa còn hai mục: English và X. |
| Live Transcript, Conversation (Windows) | Phụ đề, nghĩa, tóm tắt, gợi ý và ghi chú bằng X. macOS chưa có hai trang này. |

Chữ viết sẵn trong app:

- Tên chủ đề Grammar, tên chặng Roadmap và chủ đề Conversation có sẵn bản tiếng Việt. Chỉ hiện bản đó khi X là
  tiếng Việt; ngôn ngữ khác chỉ hiện tên tiếng Anh. Tìm Grammar bằng từ khóa tiếng Việt vẫn chạy với mọi người.
- Tiêu đề mục trong bài Grammar và nhận xét nghe-chép có sẵn tiếng Việt và tiếng Anh. Ngôn ngữ khác dùng bản tiếng Anh.
  Nội dung bài do AI viết vẫn theo X.
- Bản tóm tắt cuộc họp dạng chữ có tiêu đề "Tóm tắt" với tiếng Việt, và "Summary (Korean)" với ngôn ngữ khác.
- Tooltip và mô tả có chữ "Vietnamese" đổi thành tên của X, ví dụ "Translate Korean sentences into English".

## 4. Dữ liệu

### Danh sách ngôn ngữ

Mở rộng `MeaningLanguage` / `MeaningLanguages` trong `VocabularyCheck.cs`, không tạo danh sách thứ hai. Tách ra file
`MeaningLanguages.cs` trong Core. Mỗi ngôn ngữ thêm:

- `PromptName`: tên dùng trong prompt, ví dụ `Vietnamese`, `Simplified Chinese`.
- `JsonField`: tên trường AI trả về, ví dụ `vietnamese`, `korean`, `simplifiedChinese`.
- `ScriptRule`: yêu cầu về chữ viết, ví dụ `with full diacritics` cho tiếng Việt; trống nếu không cần.
- `ShortLabel`: nhãn ngắn như `VI`, `KO`, `ZH`.
- `UsesSpaces`: `false` cho Trung, Nhật, Thái.

`MeaningLanguages.Native` là danh sách trên không có English. Mã lạ hoặc English làm tiếng mẹ đẻ được đưa về `vi`.

### Cài đặt

Thêm `AppSettings.NativeLanguage` (mã ngôn ngữ), mặc định `vi`.

- **File cũ không có trường này:** đọc thành `vi`.
- **Cài mới (chưa có file settings):** lấy ngôn ngữ của hệ điều hành nếu có trong danh sách, không thì `vi`.
  File hỏng hoặc không đọc được không tính là cài mới và dùng `vi`.
- Cả `JsonSettingsStore` và `MacSettingsStore` chuẩn hóa trường này. `SettingsUpdateMerger` phải chép nó,
  nếu không lần lưu từ Settings sẽ làm mất lựa chọn.

`WritingExplanationLanguage.Vietnamese = 1` đổi tên thành `Native = 1`. Settings và bài Grammar lưu enum bằng số,
nên file cũ vẫn đọc đúng.

`FlashcardMeaningLanguage` vẫn lưu mã. Khi đổi tiếng mẹ đẻ: đang là `en` thì giữ, còn lại chuyển sang mã mới.
Bản dịch nghĩa của ngôn ngữ cũ vẫn được giữ, đổi lại thì dùng tiếp.

### Nội dung đã lưu

| Dữ liệu | Cách xử lý |
| --- | --- |
| Bài Grammar | Thêm `NativeLanguage`; bài cũ thiếu trường là `vi`. Khóa cache gồm chủ đề, ngôn ngữ giải thích và tiếng mẹ đẻ. Bài giải thích bằng tiếng Anh cũng cần tiếng mẹ đẻ trong khóa, vì vẫn có bản dịch và lỗi theo người nói X. |
| Tình huống PTE Writing | Thêm `TranslationLanguage`, thiếu là `vi`. Tiêu đề khung dịch theo ngôn ngữ của tình huống, không theo cài đặt hiện tại. |
| Sổ lỗi Writing, nhận xét SWT, hội thoại đã lưu | Giữ nguyên, hiện như lúc lưu. |

Tên trường JSON đã có trên đĩa (`VietnameseTranslation`, `Vietnamese`, `HintVi`...) giữ nguyên để đọc được file cũ
và để bản app cũ không mất dữ liệu. Không đổi tên hàng loạt trong C# ở đợt này; chỗ nào tên gây hiểu sai thì sửa chú thích.

## 5. AI

Các lớp cần nhận tiếng mẹ đẻ: `AiWritingCoach`, `AiPteWritingCoach`, `AiGrammarTutor`, `AiSwtReviewer`,
`AiTranscriptAssistant`. `AiVocabularyChecker` đã nhận `MeaningLanguage`. `AiVocabularyExplainer` không đổi:
nghĩa gốc vẫn là tiếng Anh, rồi được dịch như hiện nay.

- Truyền `MeaningLanguage` trong yêu cầu hoặc tham số, không để lớp AI tự đọc settings. Mỗi yêu cầu giữ một ngôn ngữ
  từ đầu đến cuối, kể cả khi người dùng đổi giữa chừng.
- Chữ `Vietnamese` trong prompt thay bằng `PromptName`, tên trường trong schema thay bằng `JsonField`.
- **Với `vi`, prompt và schema phải giống hệt từng ký tự so với hiện tại.** `RequestHash` của bài Grammar tính trên
  prompt và schema; lệch một ký tự là mọi bài đã lưu bị tạo lại và tốn lượt AI.
- Schema hiện là anonymous type có trường cố định. Chuyển những chỗ cần sang dictionary, giữ nguyên thứ tự trường.

### Độ dài câu

Mỗi ngôn ngữ có độ dài câu riêng (`SentenceLengths` trong `MeaningLanguages.cs`), tính theo từ, hoặc theo ký tự nếu
không có `UsesSpaces`. Số liệu ước lượng theo tỉ lệ độ dài so với tiếng Anh, có thể chỉnh. Người dùng không có cài đặt này.

| Ngôn ngữ | Easy | Medium | Hard | Đơn vị |
|---|---|---|---|---|
| vi | 5–10 | 10–16 | 14–24 | từ |
| zh-Hans, zh-Hant | 8–14 | 14–24 | 24–38 | ký tự |
| ja | 12–22 | 22–36 | 36–55 | ký tự |
| th | 20–38 | 38–65 | 65–100 | ký tự |
| ko | 3–6 | 6–10 | 10–15 | từ |
| ru, ne | 4–7 | 7–12 | 12–18 | từ |
| id | 4–8 | 8–13 | 13–20 | từ |
| hi | 5–9 | 9–16 | 16–24 | từ |
| es, pt, fr | 5–9 | 9–15 | 15–23 | từ |

- Đáp án tiếng Anh mẫu khi dịch (cả hai chiều): tối đa 20 từ với `vi`, 30 từ với ngôn ngữ khác.
- App loại câu tiếng mẹ đẻ dài quá 40 từ; ngôn ngữ không có dấu cách thì quá 200 ký tự (đếm theo text element).
- `WritingTipRules.Sanitize` cắt gợi ý mở đầu còn 3 từ và bỏ nó khi dài bằng đáp án. Trong chế độ dịch ngược, cả câu
  tiếng Trung chỉ tính là một từ nên gợi ý luôn bị bỏ. Với các ngôn ngữ này, cắt còn tối đa 6 ký tự và chỉ bỏ khi
  gợi ý dài bằng hoặc hơn đáp án tính theo ký tự.

### Chấm bài dịch ngược

Câu "bỏ qua lỗi thiếu dấu tiếng Việt" chỉ dùng cho `vi`. Ngôn ngữ khác dùng quy tắc chung: không trừ điểm dấu câu
hoặc lỗi gõ nhỏ không làm đổi nghĩa.

## 6. Khi đổi ngôn ngữ giữa chừng

- Bài Writing đang làm được giữ và chấm theo ngôn ngữ của đề. `WritingPrompt` mang mã ngôn ngữ.
- Câu chuẩn bị sẵn ở nền bị hủy; thêm mã ngôn ngữ vào `PrefetchKey`.
- Bài Grammar đang mở được nạp lại: có bản lưu thì hiện ngay, chưa có thì chỉ tạo khi người dùng mở hoặc bấm.
- Phụ đề Live Transcript của ngôn ngữ cũ bị xóa; nếu phụ đề đang bật, hàng đợi hiện có dịch lại các dòng trong cuộc họp
  đang mở. Kết quả về muộn của ngôn ngữ cũ bị bỏ.
- Không thêm timer hay static event. Các trang nhận thay đổi qua luồng cập nhật settings hiện có. Nếu buộc phải thêm
  đăng ký sự kiện, phải gỡ khi trang hoặc cửa sổ đóng.

## 7. Lỗi

- AI thiếu trường ngôn ngữ mẹ đẻ: dùng thông báo "invalid answer" và nút thử lại hiện có. Không âm thầm hiện tiếng Anh thay thế.
- Chưa có API key hoặc mất mạng: đổi ngôn ngữ vẫn lưu được; nội dung đã lưu vẫn mở được.
- Font: dùng font fallback của hệ điều hành. Phải nhìn tận mắt chữ Hàn, Trung, Thái, Hindi trên cả hai app.

## 8. Kiểm thử

**Core**
- Mã lạ, trống, `en` về `vi`; settings cũ không có trường vẫn đọc đúng; `SettingsUpdateMerger` giữ lựa chọn.
- Đổi tiếng mẹ đẻ cập nhật `FlashcardMeaningLanguage` đúng và không mất bản dịch cũ.
- Giới hạn độ dài và lọc gợi ý với câu tiếng Trung và tiếng Thái.

**AI (client giả, không gọi AI thật)**
- Ảnh chụp prompt và schema của `vi` được ghi **trước khi** sửa code và phải khớp tuyệt đối sau đó.
- Với `ko` và `zh-Hans`: prompt không còn chữ "Vietnamese"; đọc đúng trường `korean` và `simplifiedChinese`.
- Bài Grammar cũ (không có `NativeLanguage`) vẫn được dùng cho `vi`, không gọi AI.

**UI (Windows và Mac)**
- Chọn ngôn ngữ, lưu, mở lại; nhãn nút và tiêu đề đổi đúng ở trang Writing, bảng nổi, PTE Writing, Flashcards.
- Đổi ngôn ngữ khi đang có câu chuẩn bị sẵn: câu tiếp theo dùng ngôn ngữ mới.

**Kiểm tra bằng AI thật**
- Thử `ko`, `zh-Hans`, `th` ở Writing và Grammar. Test tự động không đánh giá được chất lượng ngôn ngữ, nên trước khi
  quảng bá một ngôn ngữ cần người bản ngữ xem qua.

## 9. Thứ tự làm

1. Ghi ảnh chụp prompt `vi`, rồi thêm danh sách ngôn ngữ, settings và test Core.
2. Writing và PTE Writing.
3. Grammar và cache bài học.
4. SWT, Flashcards, Live Transcript, Conversation.
5. Ô chọn ngôn ngữ và nhãn trên Windows và Mac.
6. Cập nhật `docs/guide/` với trạng thái `Preview`, theo `AGENTS.md`.

Ô chọn làm sau cùng để không có lúc nào người dùng chọn được ngôn ngữ mà một số trang vẫn trả tiếng Việt.

## 10. Quyết định cần xem khi duyệt

1. Danh sách 13 ngôn ngữ ở mục 3.
2. Cài mới đoán theo ngôn ngữ hệ điều hành, không hiện màn hình hỏi. Máy dùng Windows tiếng Anh sẽ mặc định là tiếng Việt.
3. Tiêu đề mục trong bài Grammar là tiếng Anh với ngôn ngữ ngoài tiếng Việt.
