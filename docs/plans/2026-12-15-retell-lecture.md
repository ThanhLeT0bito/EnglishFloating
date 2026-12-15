# Retell Lecture Implementation Plan

> **For agentic workers:** Use subagent-driven-development or executing-plans to implement task by task.

**Goal** Từ PTE Skills, nghe một bài mà chưa nhìn lời, ghi chú, kể lại, nghe bản thu và so ý với nguồn. Có thể thử lại ngay cả khi không có AI key.

**Architecture** Dùng nội dung gốc của Topic Library và giọng Windows của Conversation. Tách capture, lưu WAV, nhận dạng sau thu và hiển thị kết quả. Mỗi lượt dùng GUID, tách dữ liệu Meeting và PTE.

**Tech Stack** .NET 9 WPF, NAudio, Whisper.net, MSTest.

## Global Constraints

- [Pearson PTE Academic](https://www.pearsonpte.com/pte-academic/test-format/speaking-writing/) có đề tối đa 90 giây, chuẩn bị 10 giây, nói 40 giây. Timed là mô phỏng luyện tập. Dùng các passage gốc làm script, âm thanh do máy đọc. Không chấm điểm Pearson.
- Meeting AudioCaptureService.cs dòng 45–85 có hai cờ độc lập. Chỉ bật IncludeMicrophone và lấy MicrophoneDeviceId như ConversationPage.xaml.cs dòng 169–174. Không dùng loopback. LiveTranscriptSession có thể chuyển engine, vì vậy không khởi tạo phiên cloud hay ghi vào lịch sử Meeting.
- ConversationPage.xaml.cs dòng 679–689 dùng WindowsConversationVoice.ReadAsync có cancellation. WhisperEngine.cs dòng 63–89 dùng ggml-base.en. Dùng lại model local, xử lý PCM trọn bài sau khi stop để tránh mất đoạn cuối. Không suy ra độ trôi chảy từ timestamp từng từ chia đều ở WhisperEngine.cs dòng 309–350.
- Tách thư mục Retell trong %LocalAppData%/EnglishFloating/Pte/v1. Có thể xóa bản ghi. Không mở mic khi khởi động, điều hướng, nghe lại hoặc khi phát đề lỗi.

## Công việc

1. [x] Core/Pte/RetellRules.cs và tests Core. Tạo script ngắn từ hai câu đầu, gợi ý từ khóa, khung kể lại giảm dần và so alias bằng FoundationRules. Đo khoảng lặng dài bằng năng lượng PCM, bỏ khoảng đầu/cuối. Test cả im lặng, nhiễu ngắn và cụm từ trùng một phần.
2. [x] Windows/Infrastructure/RetellRecorder.cs. Bọc AudioCaptureService với mic-only, buffer giới hạn 40 giây, nhận biết lỗi thiết bị và hủy. Test callback giả gồm loopback, giới hạn 1.280.000 byte PCM, dừng hai lần. Lưu WAV chuẩn 16-bit, mono, 16 kHz.
3. [x] Windows/Infrastructure/RetellTranscriber.cs. Tái sử dụng model Whisper của meeting nếu có, không tải ngầm. Chạy ngoài UI, hỗ trợ hủy. Kiểm thử với giọng máy tổng hợp nếu có model. Luôn cho nghe lại và tự nhập lời khi nhận dạng lỗi.
4. [x] PtePage, RetellPage, RetellStore. Chọn bài chưa xem → Keywords / Notes / Sentence / Guided / Timed. Lưu từ điển viết tắt riêng. Hiện trạng thái nghe, chuẩn bị, thu và xem lại. Timed phát một lần, chuyển mic sau đếm ngược, dừng đúng hạn. Stop sớm, đổi trang và đóng cửa sổ giải phóng tài nguyên. Không lấy dữ liệu trả về muộn của bài trước.
5. [x] Kiểm tra trên WPF bằng fake voice, fake recorder và clock. Dùng WAV tổng hợp xác nhận lưu, đọc, xóa, đổi đề, khôi phục và retry. Chạy dotnet test PteFloatingSentence.sln -c Release và dotnet build PteFloatingSentence.sln -c Release, so với baseline 879 pass, 1 skip. Ghi README, commit và gửi handoff thực tế cho session website EN/VI. Nêu rõ mức kiểm thử phần cứng.
