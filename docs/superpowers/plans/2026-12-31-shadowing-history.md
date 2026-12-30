# Shadowing history implementation plan

> **For agentic workers:** Use subagent-driven-development. Track each verification separately.

**Goal:** Xem lại điểm theo thời gian, nhận biết từ sai nhiều lần và luyện lại từng từ trong Shadowing trên Windows và macOS.

**Architecture:** Core quản lý tệp JSON cục bộ, tổng hợp lỗi và giới hạn dữ liệu. ShadowingVoice chỉ lưu kết quả còn hiệu lực. DailyPlanPresenter hiển thị cùng một luồng qua các nút WPF và Avalonia hiện có.

**Tech Stack:** .NET 9, System.Text.Json, MSTest, WPF, Avalonia, JavaScript, Playwright.

## Global Constraints

Nhánh feature/shadowing-history từ af4ba51. Giữ tối đa 100 bản thu được chấm thành công gần nhất. Không ghi âm thanh, bản nháp, thông tin tài khoản, từ Azure nhận dạng ngoài câu mẫu hoặc khóa vào lịch sử. Không tự gửi dữ liệu. Không sửa lịch sử Writing hay tiến độ Daily Plan.

### A. Kho điểm và thống kê

- [x] Viết tests/PteFloatingSentence.Core.Tests/ShadowingHistoryTests.cs trước, chạy dotnet test tests/PteFloatingSentence.Core.Tests --filter ShadowingHistory. Kiểm tra ghi lại cùng lượt, mở lại, giới hạn 100, xóa, lỗi tệp, dấu câu, từ lặp, thiếu và thừa.
- [x] Tạo src/PteFloatingSentence.Core/ShadowingHistory.cs. Append hoặc thay thế theo Guid lượt thu, lưu giờ UTC, câu mẫu, bốn điểm, từ cần luyện. Ghi tệp tạm rồi thay nguyên tử. Xếp từ theo số lượt sai rồi lần sai gần nhất. Mỗi từ tính tối đa một lần mỗi lượt nếu Mispronunciation hoặc Accuracy dưới 70, bỏ Omission và Insertion.
- [x] Chạy lại test Core và kiểm tra dữ liệu đọc lại.

### B. Tích hợp hai nền tảng

- [x] Mở rộng tests/PteFloatingSentence.{Mac,Windows}.Tests/ShadowingVoiceUiTests.cs và test hủy muộn. Chạy trước để thấy thiếu Score history.
- [x] Sửa src/PteFloatingSentence.Windows/{ShadowingVoice,DailyPlanPresenter,DailyPlanPage.xaml}.cs và src/PteFloatingSentence.Mac/DailyPlanPage.cs. Gắn tệp cạnh settings. Hiển thị Score history khi hiện chữ, 5 kết quả mỗi trang, Weak words và Practice <word>. Giữ bản thu gốc đến khi chuyển luyện từ. Dùng Listen, Slow 0.8×, Record và chấm lại qua xác nhận. Back to Shadowing trả đúng cụm. Clear history cần xác nhận.
- [x] Kiểm thử lưu thành công, lỗi lưu, hủy, không lộ từ khi Hide text, luyện lại đúng từ, xóa và trở về.

### C. Hướng dẫn và kiểm tra

- [x] Cập nhật docs/guide/{lessons,beginner,guide,simulator,walkthrough}.js và README.md. Bài Preview dùng ID ổn định, VI/EN, ví dụ giả lập, mô tả giới hạn và quyền riêng tư.
- [x] Kiểm tra Chrome HTTP và file, trang bắt đầu, mọi bài và trang khóa, SWT lúc nghỉ. Chạy dotnet test PteFloatingSentence.sln -p:EnableWindowsTargeting=true và build Windows.Tests. Ghi rõ phần chưa kiểm thử trên máy thật, kiểm tra git diff --check, commit riêng.

## Kết quả trên macOS arm64

- Core đạt 402/402, macOS đạt 142/142. Đã kiểm tra cả trường hợp hỏng tệp, trùng ID, mất quyền ghi, trả lời muộn, chuyển trang và quay lại sau khi luyện từ. ShadowingReview.cs trong dự án Windows được liên kết vào dự án Mac. Kiểm thử phân trang trong tests/PteFloatingSentence.Mac.Tests/ShadowingReviewTests.cs.
- Build Windows.Tests thành công, 0 cảnh báo và 0 lỗi. Lệnh test toàn solution trả về 1 vì máy Mac thiếu Microsoft.WindowsDesktop.App 9.0. Core và Mac chạy lại riêng với DOTNET_ROLL_FORWARD=Major đều đạt.
- Chrome qua HTTP và file cục bộ đạt cả VI và EN, 24 bài, trang bắt đầu, 5 trang thiết lập nhà cung cấp, lịch sử, xóa, hủy, luyện lại và SWT khi nghỉ. Không có lỗi JavaScript. Cả hai bản build có đủ 76 tệp guide giống nguồn. Ví dụ dùng 6 lượt và 1 từ, phân trang từ được mô tả trong guide và kiểm thử trong ứng dụng.

### Còn lại trước khi phát hành

- [ ] Chạy dotnet test PteFloatingSentence.sln trên Windows để kiểm tra WPF.
- [ ] Thử mic và Azure thật trên cả hai nền tảng với tài khoản cho phép tính phí. Chấm một cụm, mở lại app, luyện một từ, xác nhận xóa lịch sử. Kiểm thử tự động đã dùng mic và Azure giả.
