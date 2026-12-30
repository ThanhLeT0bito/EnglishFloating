# English Reflex Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Thực hành trả lời ngắn trong các tình huống tiếng Anh công việc trên cả hai hệ.

**Architecture:** Core giữ sáu tình huống tự soạn, chia hai lượt ba câu luân phiên theo ngày. DailyPlanPresenter điều khiển hoạt động độc lập, dùng lại view, ô trả lời và audio của Daily Plan.

**Tech Stack:** .NET 9, WPF, Avalonia, MSTest, guide HTML/JS.

## Global Constraints

Không ghi âm. Không lưu câu gõ, không gửi câu gõ đến AI hoặc TTS. Chỉ nghe câu mẫu qua dịch vụ đọc sẵn có khi bấm Listen. Không sửa lịch, điểm hoặc phiên Daily Plan đang dở. Guide Preview đến khi merge.

---

### A. Luyện phản xạ và nghe nhại

- [ ] Tạo tests/PteFloatingSentence.Core.Tests/EnglishReflexTests.cs. Xác nhận EnglishReflex.Round(day, 0) có 3 chủ đề khác nhau, lượt 1 có 3 chủ đề khác, lượt 2 lặp lại lượt 0. Mỗi chủ đề có yêu cầu VI/EN, câu ngắn và câu lịch sự.
- [ ] Tạo src/PteFloatingSentence.Core/EnglishReflex.cs với record ReflexPrompt và Round(DateOnly day, int round). Cố định thứ tự chu kỳ trong một phiên.
- [ ] Thêm test trên Mac và Windows cho luồng Daily Plan → English Reflex → Compare → Listen / Try again → Next → Summary → Back to Daily Plan. Thử cả câu gõ và tự nói. Xác nhận Resume còn nguyên.
- [ ] Sửa src/PteFloatingSentence.Windows/DailyPlanPresenter.cs, DailyPlanPage.xaml.cs và src/PteFloatingSentence.Mac/DailyPlanPage.cs. Enter gọi Compare khi đang luyện phản xạ. Chỉ đọc mẫu lịch sự, dừng khi chuyển câu. Không có audio vẫn đọc được ví dụ. Người học tự đánh giá theo mục tiêu từng câu.
- [ ] Thêm bài riêng vào docs/guide với ID englishReflex, badge 1, mô phỏng tình huống đầu, mẫu gõ an toàn, chuyển ngôn ngữ và walkthrough. README mô tả cách mở.
- [ ] Chạy dotnet test tests/PteFloatingSentence.Core.Tests và dotnet test tests/PteFloatingSentence.Mac.Tests. Cross-build tests/PteFloatingSentence.Windows.Tests với EnableWindowsTargeting, chạy native trên Windows khi có máy. Kiểm tra toàn bộ guide VI/EN trước commit.

### B. Hướng tiếp theo

Sau khi thử luồng phản xạ, mở rộng Shadowing với nhịp nghỉ, lựa chọn tốc độ, ghi và phát lại riêng từng lượt khi người dùng chủ động bật mic. Kiểm tra thiết bị, quyền microphone, dọn audio tạm khi hủy và cơ chế nghe mẫu ngoại tuyến trước khi phát hành.

## Kiểm tra ngày 31/12

Mục A đã triển khai. 381 test Core, 130 test macOS đạt với DOTNET_ROLL_FORWARD=Major. Windows app và test build thành công. Native WPF còn cần Windows. Kiểm tra 21 bài guide trên Chrome qua file và HTTP bằng cả hai ngôn ngữ. Kiểm thử giả lập xác nhận chỉ câu mẫu được chuyển cho TTS và phiên Daily Plan giữ nguyên.
