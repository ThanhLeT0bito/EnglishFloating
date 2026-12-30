# Bàn giao website · Phase B — Foundation Skills

Nhánh app `codex/pte-library-foundation-swt`. Foundation Skills đã có trong bản build của nhánh này. Giữ Phase C (SWT) ở trạng thái dự kiến. Dùng nhãn nút tiếng Anh của WPF, thuyết minh EN/VI theo ngôn ngữ website.

## Kịch bản mô phỏng với Urban trees

Settings → PTE Skills → Environment → B1 → Urban trees → Foundation Skills (bên cạnh Save notes). Đây là nút trong màn hình đọc. My notes của thư viện và Notes của Foundation là hai vùng lưu riêng. Có thể chọn trực tiếp từng bước trên thanh năm nút.

1. **Main ideas**. Dùng Tab và phím mũi tên hoặc chuột để chọn Main, Support, Example cho từng câu. Chọn s1 Main, s2 Support, s3 Support và để trống các câu sau. Bấm Check. Có 2/7 nhãn đúng, s3 là Example, ý còn thiếu là s6 về tưới nước. Đáp án đầy đủ theo thứ tự là Main, Support, Example, Example, Example, Support, Example. Chọn Try again để thử lại hoặc Next.
2. **Keywords**. Passage ẩn mặc định. Nhập “summer heat / provide shade” → Check. Có 2/3 ý khớp cụm từ, thiếu “regular watering”. Show passage để đối chiếu. App bỏ qua khác biệt chữ hoa, khoảng trắng và dấu câu. Dùng từ đồng nghĩa có thể không khớp. Chỉ báo mức khớp cụm từ, không kết luận sai nghĩa.
3. **Notes**. Show passage mặc định bật. Thử tắt, ghi “trees ↓ heat / shade / young trees need water”, Save draft, Back to passage, mở lại Foundation Skills. Nháp được khôi phục. Check hiện ý nguồn, câu tóm tắt mẫu và Self-review.
4. **Paraphrase**. Đọc câu chính và nhập “Trees help keep busy city streets cool in summer.” Check đối chiếu cụm từ của câu chính. Mẫu phía dưới là tóm tắt cả bài. Tự đánh giá bằng Meaning preserved, Clear subject, Ideas connected. Không gộp các ô tự đánh giá vào điểm tự động.
5. **Combine**. Xem lại ghi chú và paraphrase nếu có. Chọn một ý, Move up hoặc Move down. App lấy các ý nguồn được gắn Main hoặc Support, nếu dưới hai ý thì dùng toàn bộ ý nguồn. Chọn Cause · because, Result · so, Contrast · although hoặc Addition · and. Tự nhập một câu, ví dụ “Trees provide shade, so city streets stay cooler.” Check → tự đối chiếu → Finish để về bài đọc. Back to library hiển thị Foundation 5/5 nếu đã Check đủ năm bước.

## Hành vi chung

- Skip for now để chuyển bước chưa Check. Ở Combine chưa Check, nút cuối là Save and exit. Nhập hoặc chọn ít nhất một nội dung trước Check.
- Tự lưu sau khoảng 500 ms và khi chuyển bước. Mở lại ưu tiên nháp vừa sửa, sau đó bước chưa làm, rồi Combine. Try again tạo lượt mới chỉ cho bước hiện tại. Tiến độ đếm các bước có lượt mới nhất đã Check.
- Khi lưu lỗi, giữ nội dung để thử lại. Dữ liệu cục bộ ở `%LocalAppData%/EnglishFloating/Pte/v1/attempts`. Không cần API key, mic hay Internet. Không chấm điểm Pearson, không có đồng hồ SWT ở Phase B.
- Đối chiếu `src/PteFloatingSentence.Windows/{PtePage.xaml,FoundationPage.xaml,FoundationPage.xaml.cs,FoundationSession.cs,FoundationFeedback.cs,PteLibrary.cs}`, `src/PteFloatingSentence.Core/Pte/{FoundationRules.cs,SeedPassages.cs}` và `tests/PteFloatingSentence.Windows.Tests/FoundationFlowTests.cs`. Guide chỉ mô phỏng, không ghi đè dữ liệu thực của app.
