# EnglishFloating nên giúp người học làm gì mỗi ngày?

Rà soát mã nguồn và hướng dẫn tại `cleanup/remove-unused-ui` (`e0e0648`), so với `main` cục bộ (`eacba08`). Chưa chạy thử giao diện desktop hay khảo sát người học. Thứ tự dưới đây ưu tiên tiếng Anh dùng hằng ngày trên Windows và macOS, sau đó tới luyện thi. Các tiêu chí đo là đề xuất cho thử nghiệm.

## Những điểm nên cập nhật

| Khu vực | Đã có | Cải tiến đề xuất |
|---|---|---|
| Floating và Practice | Danh sách câu, nhóm từ, che chữ, nghe rồi gõ | Sau một lần sai, cho nghe lại và thử câu đó cuối buổi. Hôm sau ẩn thêm gợi ý. Cho phép bỏ qua khi đang làm việc. |
| Flashcards | Bộ riêng và bộ từ danh sách câu, tự đánh giá, gõ từ, ôn lại từ sai trong lượt | Thêm ngày ôn tiếp theo và bộ lọc đến hạn. Tách tự đánh giá khỏi kết quả gõ đúng không gợi ý. |
| Writing, Grammar và Roadmap | Dịch hai chiều, nghe chép, viết lại, nối câu, sổ lỗi, quiz, drill và sáu chặng viết | Chọn một lỗi lặp để luyện bằng câu mới. Hiển thị lỗi nào đã sửa được trong lần viết tiếp theo. Giữ tiến độ chặng đã hoàn thành. |
| Live Transcript trên Windows | Tra cụm, lưu thẻ, phụ đề, tóm tắt | Từ câu tự chọn, tạo bài điền cụm hoặc diễn đạt lại. Cho xem và sửa câu trước khi lưu, tránh tự đưa cả cuộc họp vào bài học. |
| Conversation trên Windows | Hội thoại giọng nói hoặc chữ, gợi ý, phát lại, câu sửa và lịch sử | Thêm mục tiêu giao tiếp và nút nói lại sau góp ý. Khi kết thúc, chọn một câu để ôn hôm sau. |
| PTE Writing | Đoạn ngắn, email, essay, lịch sử và viết lại | Gắn nhãn bài nền tảng, Core và Academic. Hiển thị rõ thang điểm từng lần, tránh nối điểm essay cũ và mới thành một đường xu hướng thiếu chú thích. |
| PTE Skills | Topic Library, Foundation, Summarize Written Text, Retell Lecture | Dùng cùng đoạn nghe cho câu hỏi hiểu ý, tóm tắt miệng và tóm tắt viết. Trên Mac, Retell có bước nhập transcript thủ công. |

Căn cứ trong repo gồm [quy tắc thẻ](../../src/PteFloatingSentence.Core/FlashcardRules.cs), [chế độ viết](../../src/PteFloatingSentence.Core/WritingModes.cs), [tiến độ](../../src/PteFloatingSentence.Core/RoadmapRules.cs), [quy tắc PTE](../../src/PteFloatingSentence.Core/PteTaskRules.cs), [hội thoại Windows](../../src/PteFloatingSentence.Windows/ConversationPage.xaml), [Settings Mac](../../src/PteFloatingSentence.Mac/SettingsWindow.cs) và [Retell Mac](../../src/PteFloatingSentence.Mac/RetellView.cs).

### Hai điểm cần sửa trong hướng dẫn

1. [Simulator](../guide/simulator.js) cho đổi mức nhưng bộ đếm ban đầu và khi gõ vẫn cố định 40–80 từ. History mẫu luôn là Easy. Kiểm tra cả hai ngôn ngữ với Easy 40–80, Email 80–120, Essay 200–300 và bài mẫu tương ứng.
2. [Guide](../guide/guide.js) chỉ phân biệt Planned với Available. PTE Writing đã có trên main nhưng cách tính Essay 26 điểm thuộc nhánh đang xem. Đánh dấu riêng thay đổi này là Preview đến khi merge. Khi merge cập nhật mốc nguồn và đối chiếu hai nền tảng.

## Thứ tự triển khai đề xuất

### 1. Ôn đến hạn và phiên học 5 phút

Bắt đầu từ Flashcards. Thử lịch đơn giản với Again đưa về cuối lượt, Hard hẹn ngày mai, Remembered tăng dần 1, 3, 7 ngày. Đây là lịch thử nghiệm riêng. Giữ Done ngoài hàng ôn, tránh đưa toàn bộ thẻ cũ vào một ngày, và cho người dùng mở bộ tự do như trước. Tham khảo cách [Anki](https://docs.ankiweb.net/manual/deck-options) quản lý lịch và giới hạn hằng ngày.

Trên widget, nút “Học 5 phút” mở tối đa 3 thẻ đến hạn, 1 câu nghe chép từ danh sách và 1 câu vận dụng. Nếu chưa có dữ liệu, dùng một câu mẫu kèm nghĩa. Giữ luồng cơ bản dùng được với dữ liệu cục bộ và giọng đọc có sẵn. Kiểm tra đóng mở app, đổi ngày, bộ rỗng và thẻ Done.

### 2. Dùng lại lỗi trong tình huống mới

Ví dụ người học viết “Yesterday we deploy the fix.” Sau khi xem “Yesterday we deployed the fix”, họ đóng đáp án và tự viết lại. Ngày hôm sau, đưa yêu cầu “Hôm qua nhóm đã kiểm tra bản cập nhật” để kiểm tra cách dùng quá khứ với động từ khác. Chấp nhận nhiều cách diễn đạt hợp lý. Nếu chỉ so khớp chuỗi, hiển thị câu tham khảo và cho tự đối chiếu. [Cambridge Write & Improve](https://writeandimprove.com/) là ví dụ về viết, nhận phản hồi, sửa và kiểm tra lại.

### 3. Nghe hiểu, nhại câu và phản xạ

- **Nghe hiểu trước khi chép.** Nghe “Could we push the meeting back by half an hour?” rồi chọn họp sớm hay muộn hơn. Sau đó nghe chép, xem chỗ thiếu, đọc theo và thu lại. Tham khảo [British Council B1 Listening](https://learnenglish.britishcouncil.org/free-resources/listening/b1) và [DailyDictation](https://dailydictation.com/).
- **Phản xạ theo vai.** Người học cần từ chối giờ họp, giải thích và đề xuất giờ khác. Lượt hai thay đổi lịch đối tác và ẩn câu mẫu. Có thể bắt đầu bằng thẻ tình huống và tự nghe lại trên cả hai nền tảng. Tham khảo [British Council về đồng ý và phản đối](https://learnenglish.britishcouncil.org/free-resources/speaking/b1/agreeing-disagreeing).
- **Đọc để hành động.** Cho đọc email đổi lịch, ẩn văn bản rồi yêu cầu nêu giờ mới và viết một câu xác nhận. Dùng thư mẫu tự soạn theo ba mức gợi ý.

### 4. Nhánh luyện thi

[Danh sách dự kiến](../guide/lessons.js) đã có Adaptive Daily Plan, Summarize Spoken Text, Summarize Group Discussion, Respond to a Situation, Write From Dictation và mock. Nếu tập trung giao tiếp, triển khai Respond to a Situation trước bằng cùng thẻ tình huống, thêm 10 giây chuẩn bị và 40 giây nói theo [Pearson Academic](https://www.pearsonpte.com/pte-academic/test-format/speaking-writing/?tab=9.-write-essay). Với [Pearson Core](https://www.pearsonpte.com/pte-core/test-format/speaking-writing/?tab=6.-summarize-written-text), phân biệt mục tiêu Email 80–120 từ với khoảng đạt trọn điểm Form 50–120. Quy tắc hiện tại đã tách hai khoảng này.

## Đo hiệu quả

Theo dõi tại máy tỷ lệ trả lời đúng ngay lần đầu không gợi ý sau 7 ngày, số lần lặp lại cùng lỗi trên 10 câu có sử dụng cấu trúc đó và tỷ lệ hoàn thành phiên 5 phút. Hiển thị cả số mẫu. Không đồng nhất tự đánh giá Remembered với gõ đúng, hoặc độ khớp transcript với điểm phát âm.
