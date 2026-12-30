# Shadowing pronunciation implementation plan

> **For agentic workers:** Use subagent-driven-development or executing-plans. Track verification separately for each platform.

**Goal:** Ghi âm từng cụm hoặc toàn câu, tự nghe, đối chiếu mẫu và xem điểm phát âm có phản hồi từng từ trong Guided Shadowing.

**Architecture:** Dùng lại IRetellRecorder và IAudioPlayer của từng nền tảng. Bộ điều khiển C# dùng chung quản lý lượt thu và hủy tác vụ. Chấm qua REST Azure Speech Pronunciation Assessment, en-US, không suy điểm từ độ khớp transcript.

**Tech Stack:** .NET 9, WPF, Avalonia, PCM16 mono 16 kHz, MSTest, Playwright.

## Global Constraints

Nhánh feature/shadowing-pronunciation, gốc eb0da24. Không ghi âm tự động. Giữ bản thu trong RAM, chỉ tạo WAV tạm khi nghe lại. Không ghi vào lịch sử, log hay Daily Plan. Tách riêng khóa khỏi appsettings. Chỉ gửi đúng lượt đã chọn khi bấm Send to Azure sau thông báo về dữ liệu và chi phí. Không gửi khi ghi, phát lại hoặc lưu khóa. Không dùng tài khoản thật khi chạy test.

### A. Chấm điểm

- [x] Thêm src/PteFloatingSentence.Core/AzurePronunciation.cs và tests/PteFloatingSentence.Core.Tests/AzurePronunciationTests.cs. Viết test trước với handler HTTP giả cho cấu hình, WAV, URL, header, hủy, timeout, lỗi khóa, lỗi hạn mức và phản hồi thiếu điểm.
- [x] Chỉ cho phép tên tài nguyên Azure hợp lệ. HTTPS cố định *.cognitiveservices.azure.com, không redirect. Điểm /100 gồm tổng, Accuracy, Fluency, Completeness và từ cần luyện. Không tự cho điểm khi thiếu kết quả.
- [x] Tham khảo [Microsoft Speech REST](https://learn.microsoft.com/en-us/azure/ai-services/speech-service/rest-speech-to-text-short).

### B. Vòng đời bản thu

- [x] Thêm ShadowingVoice.cs trong src/PteFloatingSentence.Windows, liên kết vào Mac csproj. Kiểm thử bằng mic, player và scorer giả. Chỉ xin quyền khi Record. Hủy chờ quyền, lỗi thiết bị, ngắt kết nối, tự dừng sau 20 giây và loại bỏ callback cũ.
- [x] Play mine dùng file WAV tạm, xóa khi kết thúc, lỗi, dừng hoặc rời bài. Dừng giọng mẫu trước khi thu. Thu lại thành công thay thế lượt cũ. Hủy thu giữ lượt cũ. Delete take xóa cả điểm. Đổi cụm, thoát hoặc đóng Settings giải phóng thiết bị, bản thu và yêu cầu đang chạy.
- [x] Giữ lượt hiện tại qua Hide text / Show text, không lộ từ khi ẩn chữ. Cho phép thử lại sau lỗi mạng. Không cập nhật điểm của lượt khác.

### C. Giao diện và hướng dẫn

- [x] Tích hợp WPF DailyPlanPage.xaml(.cs), Avalonia DailyPlanPage.cs, DailyPlanPresenter.cs và EnglishReflexRound.cs. Azure setup có Resource name, Speech key che chữ, Save, Clear và Cancel. Lưu cặp thông tin bằng DPAPI / Keychain chỉ sau Save. Không hiển thị lại khóa.
- [x] Bổ sung bài Preview VI/EN và #api-keys-Azure, cập nhật README. Mô phỏng không dùng mic hoặc gọi cloud. Cập nhật mô tả Shadowing cũ.
- [x] Test luồng từ Daily Plan qua English Reflex, ghi, nghe, lưu cấu hình, xác nhận gửi, nhận điểm, thử lại, hủy, chuyển bài. Chạy dotnet test Core/Mac, build Windows.Tests với EnableWindowsTargeting và thử solution. Kiểm tra Chrome offline + HTTP, VI/EN, toàn bộ bài, #start, #api-keys-*, tiến độ và SWT. Ghi rõ giới hạn thiết bị và tài khoản khi chưa thể kiểm thử thật.

## Kết quả kiểm thử trên macOS arm64

- Core đạt 391/391. macOS đạt 139/139, gồm kiểm thử giao diện Avalonia và vòng đời bản thu với thiết bị giả. Các dự án net9.0 chạy với DOTNET_ROLL_FORWARD=Major.
- Build Windows.Tests với EnableWindowsTargeting=true thành công, 0 lỗi và 0 cảnh báo. Khi chạy toàn solution, testhost WPF dừng vì máy Mac thiếu Microsoft.WindowsDesktop.App.
- Chrome qua HTTP và file cục bộ đạt cả VI và EN, 23 bài, trang bắt đầu, 5 trang thiết lập dịch vụ, luồng Shadowing và SWT. Không có lỗi JavaScript. Cả hai bản build chứa đủ 76 tệp guide khớp với nguồn.

### Kiểm tra còn lại trước khi phát hành

- [ ] Chạy dotnet test PteFloatingSentence.sln trên Windows và kiểm tra chặn thu, phát lại khi Meeting hoặc Conversation đang dùng âm thanh.
- [ ] Trên Windows và bản .app macOS, dùng mic và loa thật để thử cấp quyền, từ chối, thu lại, nghe và đóng Settings khi đang thu. Xác nhận Save và Clear với kho khóa hệ thống.
- [ ] Với tài khoản thử nghiệm được phép tính phí, gửi một bản thu en-US và đối chiếu điểm từng từ. Lần kiểm thử này chỉ dùng HTTP giả, không gửi âm thanh lên Azure.
