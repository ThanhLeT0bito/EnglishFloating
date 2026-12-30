# Guided Shadowing Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Tập nhại theo ba cụm rồi nói cả câu từ sáu tình huống English Reflex.

**Architecture:** Đặt ranh giới cụm ngay trong câu mẫu và suy ra Polite từ ba cụm. Dùng luồng EnglishReflexRound và dịch vụ giọng đọc của từng hệ điều hành.

**Tech Stack:** .NET 9, WPF, Avalonia, MSTest và guide VI/EN.

## Global Constraints

Không tự phát âm thanh, không mở mic, không chấm phát âm. Chỉ dùng câu mẫu cho TTS. Không thay đổi tốc độ mặc định hoặc lưu bài luyện nhại vào lịch sử.

---

- [ ] Viết test trong EnglishReflexTests.cs của Core và Mac, PhaseOneDailyUiTests.cs của Windows. Xác nhận mỗi mẫu có ba cụm, không mất từ, tốc độ chậm 0.8, màn ẩn không lộ chữ, giữ câu gõ khi trở về.
- [ ] Sửa src/PteFloatingSentence.Core/EnglishReflex.cs, src/PteFloatingSentence.Windows/EnglishReflexRound.cs và DailyPlanPresenter.cs dùng chung cho hai bản. Sau Compare chọn Shadowing, Next phrase hai lần, Full sentence, Hide text, Show text, Restart phrases hoặc Back to comparison. Chủ động dừng âm thanh cũ khi đổi tốc độ hay rời màn hình. Khi lỗi audio vẫn cho xem và đọc cụm.
- [ ] Đồng bộ README và docs/guide, ID guidedShadowing, Preview. Kiểm thử bài mẫu cả VI/EN, không thêm bộ đếm chạy nền.
- [ ] Chạy dotnet test cho Core và Mac, build Windows.Tests với EnableWindowsTargeting, kiểm tra guide trên Chrome qua HTTP và file. Để riêng kiểm thử mic và ghi âm cho giai đoạn sau có thiết bị Windows/Mac.

## Kết quả thực hiện

- [x] Hoàn thành chia cụm, nghe chậm, chuyển toàn câu, ẩn/hiện và khôi phục bản nháp. Thêm chặn Enter/Escape trên Daily Plan để phím không vô tình kích hoạt Save changes/Cancel của cửa sổ WPF.
- [x] 381 test Core và 130 test macOS đạt khi chạy target .NET 9 bằng runtime 10 với DOTNET_ROLL_FORWARD=Major. Test audio dùng đối tượng giả. Biên dịch cả app và test Windows không lỗi, không cảnh báo.
- [x] Đã kiểm tra 22 bài VI/EN, toàn bộ walkthrough, #start, trang API, năm luồng tương tác mới, trạng thái thời gian SWT, quay lại đúng bài và giữ bản nháp. Đối chiếu 76 file guide trong cả hai build với docs/guide. Mô phỏng chỉ hiện chữ khi nghe.
- [ ] Chạy test Windows trên Microsoft.WindowsDesktop.App và nghe thử với loa thật trên cả hai hệ. Chưa phát hành hoặc merge.
