# Website EN/VI · Retell Lecture

Trạng thái đã triển khai trên app nhánh `codex/pte-library-foundation-swt`. Website mô phỏng bằng dữ liệu giả, không yêu cầu quyền mic, không ghi âm thật, không gọi dịch vụ nhận dạng. Phân biệt rõ nút tua nhanh chỉ có trong guide. Giữ nguyên Foundation và SWT. SST, SGD còn dự kiến.

## Đường vào và bài mẫu

Settings → PTE Skills → Retell Lecture → Environment → Urban trees. Chọn Retell Lecture trên thanh lọc trước khi mở bài để không nhìn lời. Nếu đã đọc passage, có nút Retell Lecture ngay cạnh Practice SWT. Quay lại bằng Back to lectures → Topic Library. Giọng Windows đọc chính bài Topic Library. Đây là bài luyện tổng hợp từ văn bản, không phải audio đề thi chính thức.

## Năm mức có thể chọn trực tiếp

1. **Catch keywords** → Listen. Nghe hai câu đầu, nhập “summer heat”, Check notes. Hiện Keyword matches 1/2 với Urban trees, thiếu “provide shade”. Listen again cho phép nghe lại trước khi kiểm tra. Không mở mic.
2. **Take notes** → My shorthand. Nhập “rw = regular watering”, Save shorthand. Listen toàn bài, ghi “summer heat / provide shade / rw”, Check notes. Viết tắt lưu theo người dùng, một dòng mỗi cặp, dùng khi kiểm tra ghi chú. Không mở mic.
3. **Speak from keywords** → Listen hai câu đầu → nhìn từ khóa → Record answer → Stop and save. Kết quả chỉ đối chiếu ý của đoạn ngắn.
4. **Guided retell** → Listen → ghi chú → Record answer. Thử Sentence starters, Keywords only, No hints. Sau mỗi Try again gợi ý giảm một mức. Thu tối đa 40 giây, Stop and save để kết thúc sớm.
5. **Timed retell** → Start timed retell. Phát một lần, ghi chú trong lúc nghe, Prepare 10 giây, có tín hiệu gần cuối rồi đợi ● Recording mới nói. Mic tự mở sau chuẩn bị, tự dừng sau 40 giây. Không gợi ý. Nếu phát vượt 90 giây, chọn Guided hoặc bài ngắn hơn. Rời trang hoặc Cancel khi đang thu sẽ hủy lượt chưa lưu. Không mô phỏng nút Record ở Timed.

## Xem lại

- WAV được lưu trước khi Whisper nhận dạng cục bộ. Skip transcript để tự nhập lời. Nếu thiếu model hoặc nhận dạng lỗi, vẫn có bản thu để nghe lại. Play my answer → Stop playback. Sửa transcript rồi Save and compare. Ví dụ “Urban trees provide shade and reduce summer heat.” → 2/3 cụm trùng, tự kiểm tra ý tưới nước. Chỉ là đối chiếu từ/cụm, không thể kết luận đúng sai về nghĩa. Khoảng lặng ≥ 1 giây là ước lượng từ biên độ âm thanh, không phải điểm Pearson hoặc điểm phát âm.
- Chọn ngày giờ trong danh sách → View answer. Delete recording → Confirm delete xóa WAV và transcript của riêng lượt đó. Try again không xóa lượt trước.
- Chọn thiết bị ở Live Transcript. Khi mic đã chọn không khả dụng, Meeting có thể dùng mic mặc định Windows. Kết thúc phiên Meeting/Conversation đang hoạt động trước khi luyện nói. Không thu tiếng hệ thống, không dùng Deepgram hay lưu vào Meeting. Nơi lưu là %LocalAppData%/EnglishFloating/Pte/v1/retell.
- Đối chiếu `src/PteFloatingSentence.Windows/RetellPage.xaml`, `RetellPage.xaml.cs`, `PtePage.xaml`, `Infrastructure/RetellRecorder.cs`, `Infrastructure/RetellStore.cs`, `Infrastructure/RetellTranscriber.cs`, `src/PteFloatingSentence.Core/Pte/RetellRules.cs` và `tests/PteFloatingSentence.Windows.Tests/RetellFlowTests.cs`.
