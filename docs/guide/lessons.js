// Vietnamese | English. Action labels match the desktop app where applicable.
// Each step contains the preview, target, instruction and optional exercise.
const IDX = {
 floating: 0, ai: 1, sentences: 2, display: 3, practice: 4, flashcards: 5, review: 6,
 roadmap: 7, writing: 8, pteWriting: 9, grammar: 10,
 liveTranscript: 11, conversation: 12,
 pteLibrary: 13, foundation: 14, swt: 15, retell: 16, planned: 17
}
const lessonIds = Object.keys(IDX)

const updateExample = 'Yesterday our team finished testing the new login page. We fixed two small bugs in the morning and shared the report with our manager. Tomorrow we will deploy the update before lunch and check that users can sign in on both desktop and mobile devices without any problems.'

const lessons = [
['Cửa sổ nổi|Floating sentence','Thanh nổi 3 chế độ ngay trên Windows: đọc & tra từ, luyện điền từ (Start Practice) và luyện viết AI (Start Writing / nút bút ✎).|Three modes right on your Windows desktop: read & look up words, gap-fill practice (Start Practice) and inline AI writing (Start Writing / pen ✎).','FloatingWindow',[
['Small steps lead to <mark>lasting</mark> change.','lasting','Bôi đen một từ để xem nghĩa. Trong mô phỏng, bấm vào từ “lasting”. App thật cần có khóa AI và bật highlight trong Display.|Select a word for its meaning. In this demo, click “lasting”. The app needs an AI key and highlighting enabled in Display.'],
['lasting  ·  /ˈlæstɪŋ/\nKéo dài, bền vững · a lasting change|lasting  ·  /ˈlæstɪŋ/\nContinuing for a long time · a lasting change','Hide','Bấm Hide để đóng thẻ nghĩa. Nếu tra từ bị lỗi, dùng Retry để thử lại hoặc Delete để xóa mục từ.|Use Hide to dismiss the definition. Retry a failed lookup or use Delete to remove the entry.'],
['Small steps lead to lasting change.','→','Bấm mũi tên phải để chuyển câu (nút loa ◖)) nghe phát âm, nút cây bút ✎ mở nhanh luyện viết hoặc điền từ ngay trên thanh nổi).|Use the right arrow to change sentences (speaker ◖)) plays audio, pen ✎ opens inline writing or gap-fill practice right on the bar).'],
['Practice makes progress.','Settings','Nhấp chuột phải lên cửa sổ nổi để chuyển nhanh giữa 3 chế độ: Start Practice (điền từ ngay trên thanh nổi), Start Writing (luyện viết ngay trên thanh nổi), Settings hoặc Exit.|Right-click the floating bar to switch modes: Start Practice (inline gap-fill), Start Writing (inline AI writing), Settings or Exit.']
],'Settings → Sentences'],

['Thiết lập AI|Set up AI','Chọn dịch vụ AI cho tra từ, tạo câu và nhận xét bài viết (không bắt buộc nếu chỉ tự nhập câu).|Choose an AI service for definitions, sentence generation and writing feedback (optional for manual study).','GeminiPage',[
['Settings  /  AI\nSingle Provider   ·   Hybrid','Gemini','Chọn một dịch vụ trong Single Provider hoặc chọn Hybrid để đặt provider và model riêng cho từng tính năng. Balanced là cấu hình Hybrid ban đầu.|Pick a service under Single Provider or choose Hybrid for per-feature providers and models. Hybrid starts with Balanced.'],
['AI provider','Save changes','Với API, nhập khóa trong app Windows. Với CLI, cài và đăng nhập trên máy. Với Hybrid, kiểm tra các dịch vụ trong bảng rồi lưu. Bản mô phỏng chỉ dùng dữ liệu mẫu.|For APIs, enter keys in the Windows app. For CLI, install and sign in locally. For Hybrid, check the services listed before saving. This simulation uses sample data only.']
],'Khóa trong app được mã hóa bằng Windows DPAPI, hoặc lưu trong Keychain trên macOS. Deepgram có khóa riêng ở Live Transcript.|The app encrypts keys with Windows DPAPI, or stores them in Keychain on macOS. Deepgram has its own key under Live Transcript.'],

['Danh sách câu|Study lists','Tạo danh sách câu để hiển thị trên cửa sổ nổi và dùng cho phiên luyện tập.|Build a study list for the floating bar and practice sessions.','SetupPage',[
['Sentences  /  Study lists','New study list','Trong Study lists, bấm New study list. Một danh sách trống tên Daily sẽ mở bên cạnh trong List editor.|In Study lists, click New study list. An empty list called Daily opens in List editor.'],
['List editor  /  Daily\nSmall steps lead to lasting change.','Add sentence','Guide đã điền sẵn tên Daily và 1 câu mẫu. Bấm + Add sentence dưới ô nhập để thêm câu vào danh sách Sentences (in order).|The guide has filled in Daily and a sample sentence. Click + Add sentence to add it under Sentences (in order).'],
['Daily  ·  1 sentence','Make active','Đã có 1 câu trong Daily. Bấm Make active ở đầu List editor để app biết cần hiển thị danh sách này lên màn hình.|You now have one sentence. Click Make active at the top of List editor so the app displays this list on your desktop.'],
['Daily  ·  Active','Save changes','Kiểm tra nhãn Active đã hiện cạnh Daily. Bấm Save changes ở cuối cửa sổ để lưu lại.|Check for Active beside Daily. Click Save changes at the bottom of the window to save.']
],'Daily  ·  Active\nSmall steps lead to lasting change.'],

['Hiển thị và âm thanh|Display and audio','Chọn lớp nổi trên màn hình, giọng đọc TTS và tác dụng của nút bút.|Set floating overlays, TTS voice and pen button behaviour.','DisplayPage',[
['Display  /  Overlay visibility\n✓ Show sentence overlay','Show floating flashcard','Bật thêm thẻ từ vựng nổi (Flashcard Overlay) rồi chọn Deck to display. Nếu tắt cả 2 lớp nổi, vẫn còn biểu tượng launcher để mở lại Settings.|Enable the flashcard overlay and choose Deck to display. With both overlays off, the launcher still opens Settings.'],
['Speech Audio  /  TTS\nPlayback Speed  1.00×','3s','Kéo thanh đếm ngược (Practice Audio Countdown) để chọn thời gian chờ trước khi đọc câu tiếp theo, rồi bấm Xác nhận. Bạn cũng có thể chỉnh giọng đọc, tốc độ và Clear Cache tại đây.|Set the countdown before the next floating practice sentence plays, then Confirm. Adjust Voice & Accent, speed or Clear Cache here.'],
['Pen button  /  Writing practice','Practice my list','Đổi tác dụng nút cây bút trên thanh nổi sang nghe và điền từ trong danh sách hiện tại (Practice my list), hoặc giữ Writing practice để mở luyện viết AI.|Switch the pen button to listening and filling gaps in your active list, or keep Writing practice for AI writing.']
],'✓ Practice my list\nDisplay cũng có tùy chọn tự mở app khi đăng nhập Windows.|✓ Practice my list\nDisplay can also launch the app at Windows sign-in.'],

['Điền từ|Sentence practice','Luyện nhớ từng từ trong danh sách bằng gợi ý chữ hoặc nghe âm thanh.|Recall list words with text hints or audio cues.','ReviewPracticePage',[
['Practice  /  Daily\nText hints   ·   Listen & write','Text hints','Daily đã được chọn ở Study list. Bấm Text hints để luyện điền từ còn thiếu bằng gợi ý chữ cái (không cần loa).|Daily is selected under Study list. Click Text hints to practise recalling the missing word without audio.'],
['Small steps lead to l_____g change.','Check answer','Gõ lasting vào chỗ trống sau “lead to”, rồi bấm Check answer. Khi đúng, bạn sẽ thấy Sentence completed!|Type lasting in the gap after “lead to”, then click Check answer. Look for Sentence completed! when it is correct.',{answer:'lasting'}],
['Sentence completed!\nSmall steps lead to lasting change.','Restart list','Bạn đã hoàn thành câu duy nhất trong Daily. Bấm Restart list để luyện lại từ câu đầu tiên.|You have completed the only sentence in Daily. Click Restart list to return to the first sentence.']
],'Daily  ·  Sentence 1 / 1'],

['Thẻ từ vựng|Flashcards','Ôn hai mặt thẻ (từ ↔ nghĩa) rồi tự kiểm tra bằng cách gõ đáp án.|Study both sides of a card, then type an answer to test recall.','FlashcardsPage',[
['Decks  /  Daily  ·  1 card','Start Studying','Chọn bộ thẻ từ danh sách câu hoặc tạo bộ riêng (New Custom Deck → Add Card → Save). Bấm Start Studying để học bộ Daily.|Pick a study list deck or use New Custom Deck → Add Card → Save. Start the Daily deck.'],
['lasting','Flip','Bấm lên thẻ hoặc nhấn Space để lật xem nghĩa. Phím A phát âm, phím D đánh dấu Done (đã thuộc) để ngừng lặp lại.|Click the card or press Space to flip. A plays audio, D marks Done to stop repetition.'],
['lasting\nContinuing for a long time','Remembered','Đánh giá mức nhớ: Again (lặp sớm), Hard (hơi khó) hoặc Remembered (đã nhớ), rồi Esc để về bộ thẻ.|Rate Again, Hard or Remembered, then Esc to return to the deck.'],
['Daily  /  Meaning → type the word','Check words','Chọn ngôn ngữ hiển thị nghĩa và chiều hỏi. Bấm Check words để thử chế độ nhìn nghĩa, gõ từ.|Choose the meaning language and check direction. Try typing the word from its meaning.'],
['Continuing for a long time','Check','Gõ lasting rồi bấm Check. Nếu mở xem đáp án sẽ tính là sai để cuối lượt ôn lại bằng Check missed words again.|Type lasting. Revealing the answer counts as missed. Choose Check missed words again at the end to review errors.',{answer:'lasting'}]
],'✓ 1    × 0   ·   Back to deck'],

['Tổng quan ôn tập|Review','Đọc nhanh tiến độ từng danh sách và phát hiện từ vựng tra bị lỗi.|Read each list’s totals and spot word lookups that need attention.','ReviewPage',[
['Review  /  Daily (mẫu 5 câu)\nSentences  2 / 5   ·   Vocabulary  8   (1 pending/failed)|Review  /  Daily (5-sentence sample)\nSentences  2 / 5   ·   Vocabulary  8   (1 pending/failed)','2','Trong bảng mẫu 5 câu bên dưới, số trước dấu / là số câu đã học xong, số sau là tổng số câu. Hãy bấm vào số câu đã hoàn thành.|In this five-sentence sample, the number before the slash is completed sentences and the second is the total. Click the completed count.',{other:'5'}],
['Daily  /  Vocabulary  8   (1 pending/failed)','1','Nhãn “pending/failed” đếm số từ đang chờ hoặc tra bị lỗi (mở lại từ đó trên cửa sổ nổi để bấm Retry). Có bao nhiêu từ đang cần kiểm tra?|“Pending/failed” counts lookups waiting or failed (reopen that word on the floating bar to Retry). How many words need attention?',{other:'8'}]
],'Mục Quiz riêng của Review đang dự kiến. Bạn có thể tự kiểm tra từ ngay bằng Check words trong Flashcards.|The Review quiz is planned. Use Check words in Flashcards to test vocabulary today.'],

['Lộ trình viết|Writing roadmap','Đi từng bước từ câu đơn (A1–A2) đến viết đoạn / PTE Writing qua 6 chặng.|Move step by step from simple sentences to PTE Writing across six stages.','RoadmapPage',[
['Roadmap  /  Your path\n1 Simple sentences → 2 Tenses → 3 Linking ideas\n4 Academic sentences → 5 Flexible expression → 6 PTE Writing','Start today’s session','Bấm Start today’s session để bắt đầu buổi học ngắn trong ngày (gồm học lý thuyết, luyện tập và áp dụng).|Start today’s short daily plan (learning a rule, focused drills and applying it).'],
['Learn  /  Present simple\n✓ Quick check (kiểm tra nhanh)|Learn  /  Present simple\n✓ Quick check','Next step','Sau bài học và Quick check (kiểm tra nhanh), bấm Next step để đi tiếp. Nếu chuyển sớm khi chưa xong, bước đó sẽ bị bỏ qua.|Continue after the lesson and quick check. Moving on early skips the unfinished step.'],
['Drill (luyện nhanh)  /  Present simple  ·  4/5|Drill  /  Present simple  ·  4/5','End','Bấm End để kết thúc buổi hôm nay và xem tổng kết. Để qua chặng: đạt mọi Quick check, qua Drill ít nhất 2/3 chủ điểm và đạt điểm viết.|End to see today’s summary. To finish a stage: pass every quick check, drills for at least two thirds of topics and the writing goal.']
],'15 câu gần nhất của chặng cần trung bình ≥75 và không còn ngữ pháp cần ôn. Chặng 6 có Practice SWT và PTE Writing (Đoạn văn / Write Email / Write Essay) ngay cả khi chưa xong chặng 5.|The last 15 sentences in a stage need a mean ≥75 with no grammar due for review. Stage 6 offers Practice SWT and PTE Writing (Paragraph / Write Email / Write Essay) even before finishing stage 5.'],

['Luyện viết câu|Writing','Dịch câu tiếng Việt sang tiếng Anh, xem lỗi chi tiết và lưu câu đúng để ôn lại.|Translate Vietnamese sentences into English, inspect errors and save corrections for review.','WritingPage',[
['Practice options  /  Easy  ·  Translate\nExplain in  ·  Tiếng Việt','Generate sentence','Chọn chủ đề, độ khó, ngôn ngữ giải thích (Tiếng Việt / English) và chế độ luyện (Translate, Dictation, Paraphrase, Combine, EN → VI), rồi bấm Generate sentence.|Choose topics, level, explanation language and mode, then click Generate sentence.'],
['Cô ấy đi bộ mỗi ngày.','Tip','Bấm Tip (hoặc nhấn Ctrl+H) nhiều lần để mở dần 3 mức gợi ý: từ khóa, ngữ pháp và đầu câu.|Click Tip (or press Ctrl+H) successively for key words, grammar and a sentence starter.'],
['Cô ấy đi bộ mỗi ngày.\nTip  ·  walk, every day','Check','Thử gõ cố ý thiếu -s: “She walk every day” rồi bấm Check (hoặc Enter) để xem cách AI chỉ lỗi ngôi thứ ba.|Enter “She walk every day” (deliberately missing -s) and click Check to see how AI explains a third-person mistake.',{answer:'She walk every day'}],
['She walk → She walks every day.','Save to study list','Chọn danh sách câu rồi bấm Save to study list để đưa câu đã sửa lên cửa sổ nổi ôn lại. Nút cây bút nổi cũng mở nhanh trang này.|Select a study list and save the correction for review. The floating pen also opens writing practice.']
],'My mistakes → Grammar to review\nXem lại lỗi trong 30 ngày gần nhất và mở thẳng bài ngữ pháp tương ứng.|My mistakes → Grammar to review\nReview mistakes from the last 30 days and jump straight to the matching grammar lesson.'],

['Luyện viết PTE|PTE Writing','Viết đoạn văn, Email hoặc Essay theo tình huống AI tạo — chấm theo tiêu chí, bảng thì và lưu lịch sử viết lại.|Write a paragraph, Email or Essay for an AI situation — scored by criteria with a tense guide and rewrite history.','PteWritingPage',[
['Topics and level  /  Easy (40–80 words)  ·  Medium (Email)  ·  Hard (Essay)','New situation','Chọn chủ đề (hoặc để trống để trộn tất cả) và mức độ: Easy (đoạn văn 40–80 từ), Medium (Write Email 80–120 từ, 9 phút) hoặc Hard (Write Essay 200–300 từ, 20 phút). Bấm New situation để AI tạo đề.|Pick topics and a level: Easy (40–80 words), Medium (Write Email 80–120 words, 9 min) or Hard (Write Essay 200–300 words, 20 min). Click New situation to generate a prompt.'],
['Situation  ·  Team update email\nVietnamese translation (tùy chọn mở rộng)|Situation  ·  Team update email\nVietnamese translation (optional expander)','Tip 0/3','Đọc tình huống và các ý cần nêu (có thể mở Vietnamese translation nếu cần). Bấm Tip 0/3 (hoặc Ctrl+H) để xem gợi ý cấu trúc và từ vựng.|Read the situation and required points (expand Vietnamese translation if needed). Click Tip 0/3 (or Ctrl+H) for structure and vocabulary hints.'],
['48 / 40–80 words  ·  Đúng khoảng từ|48 / 40–80 words  ·  Inside target range','Check','Viết bài vào ô bên dưới (bộ đếm đổi màu xanh khi đúng khoảng từ; viết ngoài khoảng chuẩn sẽ bị giới hạn tối đa 50 điểm). Bấm Check để xem điểm theo tiêu chí, bảng thì từng phần và bài mẫu.|Write in the box below (the counter turns green inside the word range; writing outside the form range caps the score at 50). Click Check for criterion scores, a tense guide and a model answer.',{answer:updateExample}],
['Practice score 84/100  ·  Grammar & tense  ·  Tense guide  ·  Model answer','History','Xem điểm từng tiêu chí, bảng thì theo từng câu và bài cải thiện. Bấm tab History để xem xu hướng điểm (ví dụ 55 → 72 → 85), lỗi lặp lại và bấm Write again để viết lại cùng đề.|Inspect criterion scores, the part-by-part tense guide and the improved text. Open History to track your score trend, repeated mistakes and click Write again on the same prompt.']
],'Mọi lượt nộp được lưu trong writing-essays.json. Lỗi sai tự động đưa vào sổ tay lỗi (My mistakes) để ôn ở Grammar.|Every attempt is saved in writing-essays.json. Mistakes also feed into your writing notebook for Grammar review.'],

['Ngữ pháp|Grammar','Biến lỗi viết thực tế thành bài học ngắn và bài luyện tập tập trung.|Turn a writing mistake into a concise lesson and a focused drill.','GrammarPage',[
['Grammar  /  Your weak grammar','Present simple','Chọn chủ điểm yếu trong Your weak grammar, tìm bằng từ khóa (tiếng Việt hoặc tiếng Anh) hoặc duyệt All topics. Thử chọn Present simple.|Select a weak point, search by keyword (Vietnamese or English) or browse All topics. Try Present simple.'],
['Quick check (kiểm tra nhanh)\nShe ___ every day.|Quick check\nShe ___ every day.','walks','Chọn động từ đúng cho chủ ngữ “she” ở thì hiện tại đơn. Trong app, Rewrite lesson nhờ AI viết lại bài học dễ hiểu hơn.|Choose the present simple verb for “she”. Rewrite lesson asks AI for a fresh explanation.',{other:'walk'}],
['✓ She walks every day.','Practice','Bấm Practice để chuyển sang Writing luyện riêng 5 câu về chủ điểm này. Dùng Lesson để quay lại bài học hoặc End drill để luyện tự do.|Switch to Writing for a focused 5-sentence drill. Use Lesson to return or End drill for free practice.']
],'Writing  /  Present simple  ·  1 / 5'],

['Ghi lời trực tiếp|Live Transcript','Chuyển âm thanh đang phát trên Windows thành phụ đề, tra cụm từ và tóm tắt cuộc họp.|Turn Windows audio into live captions, explain phrases and summarise meetings.','LiveTranscriptPage',[
['Audio settings  /  Deepgram API key\n••••••••   ·   Windows audio output','Save key','Chọn đúng loa/đầu ra Windows đang phát tiếng. Khóa Deepgram là tùy chọn: nếu không có khóa hoặc lỗi mạng, app tự dùng Whisper ngoại tuyến (tải ~140 MB lần đầu).|Choose your active Windows audio output. Deepgram is optional: without a key, the app uses offline Whisper (~140 MB first download).'],
['Live captions  ·  Mic off','Record','Chỉ ghi khi có sự đồng ý. Mặc định app thu âm thanh máy tính và tắt mic. Nếu muốn thu thêm giọng mình, bật mic và đeo tai nghe để tránh vọng.|Record with consent. Windows audio is captured with mic off by default. Enable the mic if needed and wear headphones.'],
['We need a lasting solution.','Explain selection','Bôi đen cụm “lasting solution” hoặc nhấp đúp một từ rồi bấm Explain selection để xem nghĩa. Có thể bật Vietnamese subtitles để dịch phụ đề.|Select “lasting solution” or double-click a word, then click Explain selection. You can also toggle Vietnamese subtitles.'],
['lasting solution\nGiải pháp lâu dài','+ Flashcard','Bấm + Flashcard để lưu cụm từ vào thẻ ôn tập sau. Nút Listen đọc mẫu phát âm.|Add the phrase to flashcards for later study. Listen plays its pronunciation.'],
['Live captions  ·  Mic off\nWe need a lasting solution.','Stop & save','Dùng Pause để tạm dừng, hoặc Stop & save để lưu bản ghi vào mục Recordings (có thể đổi tên, Export .txt hoặc xóa).|Pause temporarily or Stop & save. Use Recordings to rename, Export .txt or delete.'],
['Recordings  /  Team meeting','Summarise','Chọn bản ghi đã lưu rồi bấm Summarise để AI tóm tắt nội dung chính, việc cần làm và các quyết định.|Select a saved recording and click Summarise for an AI summary, actions and decisions.']
],'Team meeting\nNhóm cần một giải pháp lâu dài.|Team meeting\nThe team needs a lasting solution.'],

['Hội thoại|Conversation','Tập nói theo tình huống bằng giọng nói hoặc gõ tin nhắn với đối tác AI.|Practise role-play conversations by voice or text with an AI partner.','ConversationPage',[
['Topic  /  Custom topic\nOrdering coffee  ·  A2','Start conversation','Cấu hình khóa AI, chọn tình huống (hoặc Custom topic), trình độ và micro. Nhận giọng nói qua Deepgram hoặc Whisper. Bấm Start conversation để AI mở lời trước.|Configure AI and choose a topic, level and mic. Voice input uses Deepgram or Whisper. The AI speaks first.'],
['What would you like to order?','Talk','Bấm Talk để bắt đầu nói rồi bấm lại để dừng (hoặc giữ và thả) để tạo bản nháp. Bạn cũng có thể gõ tay hoặc bấm Hint xem gợi ý trả lời.|Click Talk to start and again to stop (or hold and release) to create a draft. You can also type or click Hint.'],
['Draft\nA small coffee, please.','Send','Kiểm tra lại bản nháp trước khi bấm Send (dùng × để xóa nháp). Tắt Show AI text nếu muốn luyện nghe thuần và dùng Replay.|Review the draft before sending (× discards it). Turn off Show AI text for listening-only practice with Replay.'],
['Would you like milk with that?','End','Bấm End để kết thúc. Hội thoại được lưu ở Conversation history để xem lại, xuất .txt hoặc xóa.|End and open Conversation history to revisit, export .txt or delete a conversation.']
],'Conversation history  /  Ordering coffee'],

['Thư viện chủ đề|Topic Library','6 bài đọc ngoại tuyến theo chủ đề PTE và tùy chọn tạo bài đọc mới bằng AI.|Six offline PTE passages plus optional AI passage generation.','PtePage',[
['','topic','Chọn chủ đề Environment trong All topics để lọc các bài về môi trường (mỗi chủ đề có sẵn 2 bài ngoại tuyến).|Choose Environment under All topics to filter environmental passages (each built-in topic has two offline passages).'],
['','level','Chọn trình độ B1. Các bài đọc sẵn trong thư viện hoạt động hoàn toàn ngoại tuyến, không cần API key.|Choose B1. Built-in library passages work completely offline without an API key.'],
['','urban-trees','Mở bài Urban trees. Chỉ cần mở đọc là trạng thái tự đổi từ New sang Seen (đã xem).|Open Urban trees. Opening a passage changes its status from New to Seen.'],
['','saveNotes','Đọc bài và các cụm từ màu xanh bên dưới, nhập ghi chú ngắn “shade / water” vào My notes rồi bấm Save notes.|Read the passage and highlighted phrases, enter “shade / water” in My notes and click Save notes.'],
['','return','Bấm Back to library để quay về thư viện. App tự giữ ghi chú trên máy và giữ nguyên bộ lọc đang chọn.|Select Back to library. The app keeps your notes locally and preserves your filters.'],
['','create','Thử tạo bài mới bằng AI: bấm + AI passage. Bạn sẽ thấy ô nhập chủ đề, nút bật khóa mẫu và nút Generate (bạn cũng có thể thử mô phỏng lỗi hoặc Discard tự do).|Try creating a passage with AI: click + AI passage. Enable the sample key and click Generate (you can also test Discard or failure simulation freely).'],
['','savePassage','Xem trước cấu trúc từng câu (Main/Support/Example) và câu mẫu, rồi bấm Save passage để lưu bài mới có nhãn AI vào thư viện.|Review the sentence labels and model answer, then click Save passage to add the new AI-marked passage to your library.']
],'Đã lưu bài mẫu vào thư viện. Từ màn hình đọc bài, bạn có thể mở thẳng Foundation Skills, Practice SWT hoặc Retell Lecture.|Sample passage saved. From any passage reader, jump straight into Foundation Skills, Practice SWT or Retell Lecture.'],

['Kỹ năng nền|Foundation Skills','5 bước rèn kỹ năng đọc hiểu trước khi tóm tắt: Ý chính, Từ khóa, Ghi chú, Paraphrase và Ghép câu.|Five steps to build summary skills: Main ideas, Keywords, Notes, Paraphrase and Combine.','FoundationPage',[
['','Main ideas','Phân loại từng câu thành Main (ý chính), Support (ý hỗ trợ) hoặc Example (ví dụ).|Label each sentence as Main, Support or Example.'],
['','Keywords','Thử nhớ lại các cụm từ quan trọng khi bài đọc đang tạm ẩn.|Recall key phrases while the passage is hidden.'],
['','Notes','Ghi ý ngắn bằng ký hiệu (ví dụ ↓, /). Notes ở đây lưu tách biệt với My notes ở thư viện.|Take short notes with symbols. These are saved separately from My notes in the library.'],
['','Paraphrase','Diễn đạt lại câu ý chính bằng cách nói khác nhưng giữ nguyên nghĩa.|Rewrite the main sentence in your own words while keeping its meaning.'],
['','Combine','Sắp xếp thứ tự ý, chọn từ nối (because, so, although, and) và ghép thành một câu hoàn chỉnh.|Order ideas, choose a connector and write one complete sentence.']
],'Foundation 5/5'],

['Tóm tắt bài đọc|Summarize Written Text','SWT (Summarize Written Text): đọc cả bài rồi tóm tắt trong đúng 1 câu từ 5–75 từ. Có chế độ Guided (có gợi ý) và Timed (10 phút).|SWT (Summarize Written Text): summarise the whole passage in one sentence of 5–75 words. Supports Guided and Timed (10 min).','SwtPage',[
['','Guided','Luyện có gợi ý (dùng lại ghi chú và câu Combine, không giới hạn giờ).|Practise with hints and notes at your own pace.'],
['','Timed','Thi thử 10 phút không gợi ý; hết giờ tự nộp bản nháp cuối cùng.|Write in ten minutes without hints; auto-submits when time runs out.']
],'SWT'],

['Kể lại bài giảng|Retell Lecture','5 mức luyện nghe và kể lại bài giảng tăng dần (từ bắt từ khóa đến thi bấm giờ 10s chuẩn bị + 40s nói).|Five progressive levels from catching keywords to timed retelling (10s prepare + 40s speak).','RetellPage',[
['','Catch keywords','Mức 1: Nghe hai câu đầu rồi ghi lại cụm từ chính (chưa cần nói).|Level 1: Listen to two sentences and write key phrases (no mic).'],
['','Take notes','Mức 2: Tạo bộ viết tắt (Shorthand) rồi ghi chú nhanh toàn bài.|Level 2: Define personal shorthand and take notes on the full lecture.'],
['','Speak from keywords','Mức 3: Kể lại hai câu đầu dựa trên các từ khóa vừa nghe.|Level 3: Retell the first two sentences from keywords.'],
['','Guided retell','Mức 4: Kể lại cả bài với gợi ý giảm dần qua mỗi lượt thử.|Level 4: Retell the full lecture with gradually reduced hints.'],
['','Timed retell','Mức 5: Nghe 1 lần, chuẩn bị 10 giây rồi nói tối đa 40 giây như thi thật.|Level 5: Listen once, prepare for 10s and speak for up to 40s.']
],'Retell Lecture'],

['Nghe, nói và thi thử|Listening, speaking and mocks','Giai đoạn 5–8 · Xem trước các bài tập PTE đang ở mức đề xuất.|Stages 5–8 · Preview proposed PTE exercises.','5–8',[
['5  /  Summarize Spoken Text\nNotes · heat ↓ / shade / water\nDraft · Shade reduces heat.','water','Dùng lại bài nghe để viết tóm tắt. Ý nào đã ghi chú nhưng bị quên đưa vào bản nháp?|Use the lecture again for a written summary. Which note was left out of the draft?',{other:'shade'}],
['6  /  Summarize Group Discussion\nA · flexibility    B · isolation    C · hybrid','C','Ghi chú theo từng người nói. Ai đề xuất giải pháp kết hợp (hybrid)?|Keep speaker notes. Who suggested the hybrid solution?',{other:'A'}],
['7  /  Adaptive Daily Plan\nVocabulary 3′ · Keywords 3′ · Speakers 4′ · RL 5′ · SWT 5′','20 min','Tính tổng thời lượng kế hoạch học mẫu trong ngày.|Total the sample daily plan duration.',{other:'15 min'}],
['8  /  Floating + Mock\nMini retell  ·  30–90s','Mock Test','Widget ngắn có thể bỏ qua hoặc phát lại. Chọn phiên thi thử riêng để ẩn gợi ý và xem tổng kết cuối phiên.|Short widgets can be skipped or replayed. Choose a separate mock test to hide hints and review at the end.']
],'Mở rộng dự kiến · Read Aloud, Repeat Sentence, Describe Image, Respond to a Situation và PTE Write From Dictation.|Future expansion · Read Aloud, Repeat Sentence, Describe Image, Respond to a Situation and PTE Write From Dictation.']
]
