// Vietnamese | English. Action labels match the desktop app where applicable.
// Each step contains the preview, target, instruction and optional exercise.
const IDX = {
 floating: 0, ai: 1, sentences: 2, display: 3, practice: 4, flashcards: 5,
 roadmap: 6, writing: 7, pteWriting: 8, grammar: 9,
 liveTranscript: 10, conversation: 11,
 pteLibrary: 12, foundation: 13, swt: 14, retell: 15, planned: 16, phaseOne: 17,
 smartFlashcards: 18, mistakeTrainer: 19, englishReflex: 20, guidedShadowing: 21, shadowingPronunciation: 22, shadowingHistory: 23
}
const lessonIds = Object.keys(IDX)

const updateExample = 'Yesterday our team finished testing the new login page. We fixed two small bugs in the morning and shared the report with our manager. Tomorrow we will deploy the update before lunch and check that users can sign in on both desktop and mobile devices without any problems.'

// The same offline drill is available in Daily Plan and Practise mistakes.
const ratingOptions = ['Again','Hard','Remembered']
const durationOptions = ['5 min','10 min','20 min','30 min']
const listeningOptions = ['Listen','Text hints','Check','Skip','Pause']
const correctionSteps = [
 ['Yesterday we ___ the fix. (deploy)','Check','Điền dạng quá khứ của deploy.|Enter the past tense of deploy.',{answer:'deployed',other:'Show correction'}],
 ['Yesterday we deployed the fix.\nYesterday → Past simple','Try a new sentence','Đã sửa deploy thành deployed. Bây giờ thử một động từ khác.|You changed deploy to deployed. Try the same rule with a different verb.'],
 ['Yesterday we ___ the update. (test)','Check','Gõ dạng quá khứ của test rồi chọn Check.|Type the past tense of test and choose Check.',{answer:'tested'}],
 ['Yesterday we tested the update.','Next','Đọc lại cả câu rồi chọn Next.|Read the whole sentence and choose Next.']
]

// A fixed round lets learners replay the same prompts in either language.
const reflexSteps = [
 ["Clarify a request", "Could you handle this today?", "Hỏi lại phần nào cần làm trước.|Ask which part to do first.",
  "What should I do first?", ["Could you clarify","which part","I should tackle first?"], "Which part should I start with?",
  "Bạn đã hỏi rõ thứ tự ưu tiên chưa? Dùng Try again để nói lại hoặc Next để chuyển câu.|Did you ask what takes priority? Use Try again to repeat or Next to continue."],
 ["Move a meeting", "Can we meet at two?", "Bạn bận lúc hai giờ. Đề xuất ba giờ.|Say you are busy at two and suggest three.",
  "I'm busy at two. How about three?", ["I'm afraid","I have a conflict at two.","Would three work for you?"], "I can’t make two. Could we meet at three?",
  "Nêu cả giờ bận và giờ thay thế. Thử nói câu lịch sự rồi bấm Next.|Mention both the conflict and the alternative. Repeat the polite model, then choose Next."],
 ["Give an update", "How is the release going?", "Đã thử xong. Báo là chiều nay sẽ phát hành.|Confirm testing is done and give this afternoon's release time.",
  "Testing is done. We'll release at four.", ["We've finished testing","and plan to release","at four this afternoon."], "Testing is complete. We plan to release at 4 pm today.",
  "Kiểm tra xem bạn đã nói đủ hai ý, kết quả kiểm thử và giờ phát hành. Bấm Next để kết thúc.|Check that you mentioned both testing and the release time. Select Next to finish."]
].flatMap(([topic,cue,goal,short,phrases,sample,tip],i)=>{
 const polite = phrases.join(' ')
 const header = 'English Reflex · '+(i+1)+' of 3 · '+topic
 return [
  ['“'+cue+'”\n'+goal.replace('|','\n')+'\nSay your reply aloud or type it. Compare when ready. No recording or automatic scoring.','Compare',goal,{header,goal,sample,open:true,spoken:true}],
  ['Short · '+short+'\nPolite · '+polite+'\n'+goal.split('|')[1],'Next',tip,{header,sample,polite,phrases}]
 ]
})

const lessons = [
['Cửa sổ nổi|Floating sentence','Thanh nổi 3 chế độ ngay trên Windows: đọc & tra từ, luyện điền từ (Start Practice) và luyện viết AI (Start Writing / nút bút ✎).|Three modes right on your Windows desktop: read & look up words, gap-fill practice (Start Practice) and inline AI writing (Start Writing / pen ✎).','FloatingWindow',[
['Small steps lead to <mark>lasting</mark> change.','lasting','Bôi đen một từ để xem nghĩa. Trong mô phỏng, bấm vào từ “lasting”. App thật cần có khóa AI và bật highlight trong Display.|Select a word for its meaning. In this demo, click “lasting”. The app needs an AI key and highlighting enabled in Display.'],
['lasting  ·  /ˈlæstɪŋ/\nKéo dài, bền vững · a lasting change|lasting  ·  /ˈlæstɪŋ/\nContinuing for a long time · a lasting change','Hide','Bấm Hide để đóng thẻ nghĩa. Nếu tra từ bị lỗi, dùng Retry để thử lại hoặc Delete để xóa mục từ.|Use Hide to dismiss the definition. Retry a failed lookup or use Delete to remove the entry.'],
['Small steps lead to lasting change.','→','Bấm mũi tên phải để chuyển câu (nút loa ◖)) nghe phát âm, nút cây bút ✎ mở nhanh luyện viết hoặc điền từ ngay trên thanh nổi).|Use the right arrow to change sentences (speaker ◖)) plays audio, pen ✎ opens inline writing or gap-fill practice right on the bar).'],
['Practice makes progress.','Settings','Nhấp chuột phải lên cửa sổ nổi để chuyển nhanh giữa 3 chế độ: Start Practice (điền từ), Daily Plan (ôn mỗi ngày), Start Writing (luyện viết), Settings hoặc Exit.|Right-click the floating bar to switch modes: Start Practice (inline gap-fill), Daily Plan, Start Writing (inline AI writing), Settings or Exit.']
],'Settings → Sentences'],

['Thiết lập AI|Set up AI','Chọn dịch vụ AI cho tra từ, tạo câu và nhận xét bài viết (không bắt buộc nếu chỉ tự nhập câu).|Choose an AI service for definitions, sentence generation and writing feedback (optional for manual study).','GeminiPage',[
['Settings  /  AI\nSingle Provider   ·   Hybrid','Gemini','Chọn một dịch vụ trong Single Provider hoặc chọn Hybrid để đặt provider và model riêng cho từng tính năng. App chỉ hiện CLI đã cài. Bấm Rescan CLIs sau khi cài thêm. Claude Code CLI dùng tài khoản đăng nhập trên máy.|Pick a service under Single Provider or choose Hybrid for per-feature providers and models. Only installed CLIs appear. Use Rescan CLIs after installation. Claude Code CLI uses your local login.'],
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

['Lộ trình viết|Writing roadmap','Đi từng bước từ câu đơn (A1–A2) đến viết đoạn / PTE Writing qua 6 chặng.|Move step by step from simple sentences to PTE Writing across six stages.','RoadmapPage',[
['Roadmap  /  Your path\n1 Simple sentences → 2 Getting tenses right → 3 Linking ideas\n4 Academic sentences → 5 Flexible expression → 6 Paragraphs & PTE tasks','Start today’s session','Bấm Start today’s session để bắt đầu buổi học ngắn trong ngày (gồm học lý thuyết, luyện tập và áp dụng).|Start today’s short daily plan (learning a rule, focused drills and applying it).'],
['Learn  /  Present simple\n✓ Quick check (kiểm tra nhanh)|Learn  /  Present simple\n✓ Quick check','Next step','Sau bài học và Quick check (kiểm tra nhanh), bấm Next step để đi tiếp. Nếu chuyển sớm khi chưa xong, bước đó sẽ bị bỏ qua.|Continue after the lesson and quick check. Moving on early skips the unfinished step.'],
['Drill (luyện nhanh)  /  Present simple  ·  4/5|Drill  /  Present simple  ·  4/5','End','Bấm End để kết thúc buổi hôm nay và xem tổng kết. Để qua chặng: đạt mọi Quick check, qua Drill ít nhất 2/3 chủ điểm và đạt điểm viết.|End to see today’s summary. To finish a stage: pass every quick check, drills for at least two thirds of topics and the writing goal.']
],'15 câu gần nhất của chặng cần trung bình ≥75 và không còn ngữ pháp cần ôn. Chặng 6 có Practice SWT và PTE Writing (Đoạn văn / Write Email / Write Essay) ngay cả khi chưa xong chặng 5.|The last 15 sentences in a stage need a mean ≥75 with no grammar due for review. Stage 6 offers Practice SWT and PTE Writing (Paragraph / Write Email / Write Essay) even before finishing stage 5.'],

['Luyện viết câu|Writing','Dịch câu tiếng Việt sang tiếng Anh, xem lỗi chi tiết và lưu câu đúng để ôn lại.|Translate Vietnamese sentences into English, inspect errors and save corrections for review.','WritingPage',[
['Practice options  /  Easy  ·  Translate\nExplain in  ·  Tiếng Việt','Generate sentence','Chọn chủ đề, độ khó, ngôn ngữ giải thích (Tiếng Việt / English) và chế độ luyện (Translate, Dictation, Paraphrase, Combine, EN → VI), rồi bấm Generate sentence.|Choose topics, level, explanation language and mode, then click Generate sentence.'],
['Cô ấy đi bộ mỗi ngày.','Tip','Bấm Tip (hoặc nhấn Ctrl+H) nhiều lần để mở dần 3 mức gợi ý: từ khóa, ngữ pháp và đầu câu.|Click Tip (or press Ctrl+H) successively for key words, grammar and a sentence starter.'],
['Cô ấy đi bộ mỗi ngày.\nTip  ·  walk, every day','Check','Thử gõ cố ý thiếu -s: “She walk every day” rồi bấm Check (hoặc Enter) để xem cách AI chỉ lỗi ngôi thứ ba.|Enter “She walk every day” (deliberately missing -s) and click Check to see how AI explains a third-person mistake.',{answer:'She walk every day'}],
['Your answer · She walk every day','Save to study list','Corrected sentence áp dụng mọi lỗi ở Mistakes. Suggestions là cách viết khác, không trừ điểm. Bấm Save to study list để lưu câu đã sửa.|Corrected sentence applies every fix in Mistakes. Suggestions are optional and cost no points. Click Save to study list to save the correction.']
],'My mistakes → Grammar to review\nXem lại lỗi trong 30 ngày gần nhất và mở thẳng bài ngữ pháp tương ứng.|My mistakes → Grammar to review\nReview mistakes from the last 30 days and jump straight to the matching grammar lesson.'],

['Luyện viết PTE|PTE Writing','Viết đoạn văn, Email hoặc Essay theo tình huống AI tạo — chấm theo tiêu chí, bảng thì và lưu lịch sử viết lại.|Write a paragraph, Email or Essay for an AI situation — scored by criteria with a tense guide and rewrite history.','PteWritingPage',[
['Topics and level  /  Easy (40–80 words)  ·  Medium (Email)  ·  Hard (Essay)','New situation','Chọn chủ đề (hoặc để trống để trộn tất cả) và mức độ: Easy (đoạn văn 40–80 từ), Medium (Write Email 80–120 từ, 9 phút) hoặc Hard (Write Essay 200–300 từ, 20 phút). Bấm New situation để AI tạo đề.|Pick topics and a level: Easy (40–80 words), Medium (Write Email 80–120 words, 9 min) or Hard (Write Essay 200–300 words, 20 min). Click New situation to generate a prompt.'],
['Situation  ·  Team update email\nVietnamese translation (tùy chọn mở rộng)|Situation  ·  Team update email\nVietnamese translation (optional expander)','Tip 0/3','Đọc tình huống và các ý cần nêu (có thể mở Vietnamese translation nếu cần). Bấm Tip 0/3 (hoặc Ctrl+H) để xem gợi ý cấu trúc và từ vựng.|Read the situation and required points (expand Vietnamese translation if needed). Click Tip 0/3 (or Ctrl+H) for structure and vocabulary hints.'],
['48 / 40–80 words  ·  Đúng khoảng từ|48 / 40–80 words  ·  Inside target range','Check','Viết bài vào ô bên dưới (bộ đếm đổi màu xanh khi đúng khoảng từ; Easy và Email viết ngoài khoảng cho phép bị giới hạn tối đa 50 điểm; Essay 120–199 hoặc 301–380 từ mất một nửa điểm Form, ngoài 120–380 từ thì cả bài 0 điểm). Bấm Check để xem điểm theo tiêu chí, bảng thì từng phần và bài mẫu.|Write in the box below (the counter turns green inside the word range; Easy and Email are capped at 50 outside their form range; an essay loses half its Form points at 120–199 or 301–380 words and scores 0 outside 120–380). Click Check for criterion scores, a tense guide and a model answer.',{answer:updateExample}],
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

['Thư viện chủ đề|Topic Library','Trong Windows, nhấp phải lên câu nổi rồi chọn Settings → PTE Skills. Thư viện mở ngay. Thử tìm Urban trees và lưu hai ý chính.|In Windows, right-click the floating sentence and choose Settings → PTE Skills. The library opens here. Find Urban trees and save two key ideas.','PtePage',[
['','topic','Mở All topics và chọn Environment (môi trường). Danh sách 6 bài sẽ thu gọn còn 2 bài. Cả 6 bài đều đọc được khi ngoại tuyến.|Open All topics and choose Environment. The list narrows from six passages to two. All six work offline.'],
['','level','Mở All levels và chọn B1 (trung cấp). Cả hai bài về môi trường đều ở B1 nên bạn vẫn thấy hai bài.|Open All levels and choose B1 (intermediate). Both Environment passages are B1, so both stay visible.'],
['','urban-trees','Bấm Urban trees để đọc. Tìm nguyên nhân đường phố mát hơn và điều cây non cần khi trời khô. Seen chỉ có nghĩa là đã mở bài.|Open Urban trees. Look for why streets stay cooler and what young trees need in dry weather. Seen means you opened the passage.'],
['','saveNotes','Trong My notes, nối nguyên nhân với kết quả và ghi điều kiện cần tưới cây. Chọn Làm mẫu hoặc tự viết, rồi bấm Save notes.|In My notes, link the cause to the result and note when trees need watering. Use Fill example or write your own notes, then select Save notes.'],
['','return','Bấm Back to library. Urban trees sẽ có nhãn Seen. Mở lại để kiểm tra ghi chú hoặc tiếp tục xem cách tạo bài mới.|Select Back to library. Urban trees now shows Seen. Reopen it to check your notes or continue to the optional AI example.'],
['','create','Bạn đã hoàn thành phần đọc ngoại tuyến. Trong app, tạo bài AI là tùy chọn. Bấm + AI passage để thử hai bước cuối bằng dữ liệu mẫu.|You have finished the offline reading task. AI generation is optional in the app. Choose + AI passage to try the last two steps with sample data.'],
['','savePassage','Đây là bản xem trước. Đọc ý chính (Main) và câu mẫu (Model answer). Save passage lưu và mở bài. Discard bỏ bản xem trước.|This is a preview. Review the main idea (Main) and Model answer. Save passage adds and opens the passage. Discard drops the preview.']
],'Đã lưu Library discussion groups (Education / B1) trong mô phỏng. Bấm Back to library để tìm nhãn AI. Tải lại trang sẽ xóa bài và ghi chú mẫu.|Library discussion groups (Education / B1) is saved in the simulation. Choose Back to library to find the AI label. Reloading clears the sample passage and notes.'],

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
],'Mở rộng dự kiến · Read Aloud, Repeat Sentence, Describe Image, Respond to a Situation và PTE Write From Dictation.|Future expansion · Read Aloud, Repeat Sentence, Describe Image, Respond to a Situation and PTE Write From Dictation.'],

['Ôn tập mỗi ngày|Daily Plan','Windows & macOS','DailyPlanPage',[
 ["Today's practice · 5 min",'5 min','Chọn 5 phút. Đây là thời lượng ước tính.|Choose five minutes. The duration is an estimate.',{options:durationOptions}],
 ["Today's practice · 5 min\nCards 1 / Corrections 1 / Listening 1",'Start','Chỉ có 3 bài phù hợp nên buổi này có thể ngắn hơn. Chọn Start.|Only three activities are available, so this session may be shorter. Choose Start.'],
 ['Smart Flashcards · 1 of 3\nlasting','Show answer','Thử nhớ nghĩa của lasting trước khi xem đáp án.|Recall the meaning of lasting before showing the answer.',{options:['Show answer','Skip','Pause']}],
 ['Smart Flashcards · 1 of 3\nlasting — continuing for a long time','Hard','Bạn nhớ từ nhưng còn phân vân. Chọn Hard để ôn lại ngày mai.|You recalled the word with difficulty. Choose Hard to review tomorrow.',{options:[...ratingOptions,'Skip','Pause']}],
 ['My Mistakes Trainer · 2 of 3\nYesterday we ___ the fix. (deploy)','Pause','Thử tạm dừng trước khi gõ. App giữ vị trí nhưng bỏ phần đang gõ.|Pause before typing. The app keeps your place and discards unfinished text.'],
 ['Paused · 5 min\n1 of 3 finished. Unsubmitted text is not saved.','Resume','Chọn Resume để tiếp tục ngay. Sang ngày mới, chọn Resume yesterday để học tiếp hoặc Start today để bắt đầu buổi mới.|Choose Resume to continue now. On a new day, use Resume yesterday to finish or Start today for a fresh session.'],
 ...correctionSteps.map(([prompt,...rest])=>['My Mistakes Trainer · 2 of 3\n'+prompt,...rest]),
 ['Listening · 3 of 3\nListen and type the sentence.','Text hints','Trong app, bấm Listen để nghe. Ở đây giả sử loa không hoạt động nên hãy mở gợi ý chữ.|In the app, choose Listen to hear the sentence. Imagine your speakers are off and use Text hints here.',{options:listeningOptions}],
 ['Listening · 3 of 3\nP_______ m____ p_______.','Check','Gõ cả câu Practice makes progress.|Type the full sentence Practice makes progress.',{answer:'Practice makes progress.',options:listeningOptions}],
 ['Correct\nAnswer   Practice makes progress.\n3 of 3 words correct','Next','Đối chiếu từng từ rồi chọn Next để xem tổng kết.|Compare each word and choose Next to see the summary.']
],'Summary · 3 tasks completed\nCards rated 1 · Due tomorrow 1\nCorrections 1 · New sentences correct 1 · Self-checked 0\nListening 0 correct without hints · With hints 1 · Try again 0\nSkipped 0'],

['Ôn thẻ đến hạn|Smart Flashcards','Windows & macOS','FlashcardsPage',[
 ['Daily · 2026-12-30\nDue today 2 · Unscheduled 0\nlasting · progress · change (Done)','Review today','Chọn Review today để chỉ ôn các thẻ đến hạn trong bộ mẫu này. Thẻ change đã Done.|Select Review today for the due cards in this deck. You marked change as Done.',{other:'Start Studying'}],
 ['lasting','Flip','Thử nhớ nghĩa rồi bấm vào thẻ để lật.|Recall the meaning, then click the card to flip it.'],
 ['lasting — continuing for a long time','Hard','Bạn nhớ từ sau khi suy nghĩ khá lâu. Chọn Hard.|You needed time to remember this word. Choose Hard.',{options:ratingOptions}],
 ['lasting · Next review 2026-12-31\nprogress','Flip','Ngày ôn lasting là ngày mai. Lật thẻ progress.|Lasting is due tomorrow. Flip progress.'],
 ['progress — improvement over time','Again','Bạn quên từ này. Chọn Again để thử lại cuối lượt.|You forgot this word. Choose Again for another try at the end.',{options:ratingOptions}],
 ['progress · Next review 2026-12-30\nprogress','Flip','Thẻ progress trở lại một lần. Hãy nhớ nghĩa trước khi lật.|Progress is back for one more try. Recall its meaning before flipping.'],
 ['progress — improvement over time','Remembered','Bạn đã nhớ. Chọn Remembered. Nếu vẫn quên, Again giữ hạn hôm nay để ôn trong phiên khác.|You recalled it. Choose Remembered. If you still forget, Again keeps it due today for another session.',{options:ratingOptions}],
 ['All caught up · Next review 2026-12-31','Save changes','Bấm Save changes để lưu lịch ôn trước khi qua Daily Plan hoặc đóng Settings. Cancel sẽ bỏ thay đổi chưa lưu.|Choose Save changes to keep your schedule before opening Daily Plan or closing Settings. Cancel discards unsaved changes.']
],'All caught up · Next review 2026-12-31'],

['Luyện lại lỗi viết|My Mistakes Trainer','Windows & macOS','MistakeTrainerView',[
 ['Yesterday we deploy the fix.','Practise mistakes','Mở bài luyện từ lỗi đã lưu. Bài này dùng được khi ngoại tuyến.|Practise a saved mistake offline.'],
 ['Yesterday we ___ the fix. (deploy)','Show correction','Giả sử bạn chưa biết đáp án. Bấm Show correction để xem cách sửa.|Imagine you are stuck. Choose Show correction to reveal the fix.'],
 ...correctionSteps.slice(1),
 ['Rewrite this sentence.\nI am agree with you.','Show correction','Xem cách sửa câu thứ hai.|Reveal the correction for the second sentence.'],
 ['I am agree with you.\nI agree with you.','Try a new sentence','Với lỗi chưa có câu mẫu phù hợp, thử viết một câu mới dùng agree.|When no matching exercise is available, write a new sentence using agree.'],
 ['Write a different sentence practising Extra words.','Compare','Tự viết một câu với agree rồi đối chiếu.|Write a sentence with agree and compare it yourself.',{open:true}],
 ['I agree with you.\nUse agree without am.','Next','Đối chiếu câu bạn viết với cách dùng agree. Chọn Next để kết thúc.|Compare your sentence with this use of agree. Choose Next to finish.']
],'Tự đối chiếu xong. Khi không còn lỗi phù hợp, app hiện No mistakes to practise.|Self-check complete. When no eligible mistakes remain, the app shows No mistakes to practise.'],

['Phản xạ công việc|English Reflex','Windows & macOS','DailyPlanPage',reflexSteps,'Round complete'],

['Nghe nhại từng cụm|Guided Shadowing','Windows & macOS','DailyPlanPage',[
 ['','Next phrase','Trong app, bấm Listen hoặc Slow 0.8× rồi nhắc lại cụm đầu. Guide chỉ hiện chữ. Khi sẵn sàng, bấm Next phrase.|In the app, choose Listen or Slow 0.8× and repeat the first phrase. This guide shows text only. Select Next phrase when ready.'],
 ['','Next phrase','Nói cụm thứ hai rồi nối với cụm đầu. Bấm Next phrase.|Say the second phrase, then join it to the first. Select Next phrase.'],
 ['','Full sentence','Nhắc lại cụm cuối rồi bấm Full sentence để ghép cả câu.|Repeat the final phrase, then select Full sentence to join all three.'],
 ['','Hide text','Đọc cả câu thành tiếng rồi bấm Hide text.|Read the whole sentence aloud, then select Hide text.'],
 ['Say the whole sentence from memory.','Show text','Tự nói cả câu rồi bấm Show text để đối chiếu.|Say the sentence from memory, then select Show text to check.']
],'Guided Shadowing · Full sentence'],

['Ghi âm và chấm phát âm|Record and score pronunciation','Windows & macOS','DailyPlanPage',[
 ['Could you clarify','Record','Trong app, chọn Record trên một cụm hoặc cả câu và cho phép dùng mic. Trên Windows, hãy dừng Meeting hoặc Conversation trước khi thu hoặc nghe lại. Guide không mở mic.|In the app, choose Record on a phrase or the whole sentence and allow microphone access. On Windows, stop Meeting or Conversation before recording or replaying. This guide never opens the mic.',{stage:'ready'}],
 ['Could you clarify','Stop','Đọc cụm từ rồi bấm Stop. App chỉ thu mic và tự dừng sau 20 giây. Cancel hủy lượt đang thu.|Say the phrase and choose Stop. The app records only your microphone for up to 20 seconds. Cancel discards the current recording.',{stage:'recording'}],
 ['Could you clarify','Play mine','Bấm Play mine để nghe lại trong app. Không cần khóa Azure. Guide không phát âm thanh.|Choose Play mine to hear your take in the app. No Azure key is needed. The guide uses text only.',{stage:'take'}],
 ['Could you clarify','Stop playback','Dừng nghe rồi so sánh cách bạn đọc clarify với mẫu.|Stop playback and compare how you said clarify with the model.',{stage:'playing'}],
 ['Could you clarify','Score pronunciation','Thử chấm phát âm. Nếu chưa có khóa, Score pronunciation mở Azure setup. Bạn cũng có thể mở trực tiếp Azure setup.|Try scoring. Without credentials, Score pronunciation opens Azure setup. You can also choose Azure setup directly.',{stage:'unconfigured'}],
 ['Azure setup','Save','Ví dụ dùng Resource name là my-speech. Save lưu cấu hình trên máy. Bước này không gửi bản thu. Không dán khóa thật vào guide.|The example uses my-speech as the Resource name. Save stores the configuration locally without sending audio. Never paste real keys in the guide.',{stage:'setup'}],
 ['Could you clarify','Score pronunciation','Bấm lại Score pronunciation để xem nội dung cần gửi và chi phí có thể phát sinh.|Select Score pronunciation again to review the data to be sent and possible charges.',{stage:'configured'}],
 ['Azure Speech · en-US','Send to Azure','Trong app, chỉ chọn Send to Azure nếu đồng ý gửi bản thu và câu mẫu để chấm. Chọn Cancel trước khi gửi để giữ bản thu trên máy. Hủy sau đó không thu hồi dữ liệu đã gửi. Guide không gửi dữ liệu.|In the app, choose Send to Azure only if you agree to send this take and reference text for scoring. Cancel before sending to keep it local. Cancelling later cannot retract data already sent. This guide sends nothing.',{stage:'confirm'}],
 ['Could you clarify','Record again','Đây là điểm mẫu. Xem từ cần luyện rồi thử Record again. Thu lại thành công sẽ thay bản cũ.|These scores are examples. Check the word to practise and choose Record again. A successful recording replaces the old take.',{stage:'score'}],
 ['Could you clarify','Cancel','Thử Cancel trong lúc thu lại. Bản trước và điểm cũ vẫn còn.|Cancel the new recording to keep the previous take and its scores.',{stage:'retry'}],
 ['Could you clarify','Delete take','Delete take xóa bản thu nhưng vẫn giữ điểm trong Score history. Đổi cụm hoặc rời bài cũng xóa bản thu.|Delete take removes the recording. Scores stay in Score history. Changing phrases or leaving also discards the take.',{stage:'delete'}]
],'Đã xóa bản thu mẫu. Lịch sử điểm vẫn còn.|Sample take deleted. Score history is unchanged.'],

['Lịch sử điểm và luyện từng từ|Score history and word practice','Windows & macOS','DailyPlanPage',[
 ['Could you clarify','Score history','Khi thấy câu mẫu, chọn Score history. Nếu đang ẩn chữ, chọn Show text trước. Xem lịch sử vẫn giữ bản thu hiện tại.|Choose Score history while the reference is visible. If hidden, select Show text first. Browsing history keeps your current take.',{stage:'start'}],
 ['Score history','Older','Mỗi trang có tối đa 5 lượt, mới nhất ở trên. Chọn Older để tìm lần trước bạn đọc cùng cụm.|Each page shows up to five takes, newest first. Choose Older to find an earlier attempt at the same phrase.',{stage:'recent'}],
 ['Score history','Newer','Ở lượt cũ, Overall là 72. Chọn Newer để so với lần gần nhất.|The earlier Overall score was 72. Select Newer to compare it with the latest take.',{stage:'older'}],
 ['Score history','Clear history','Điểm mới là 86. Thử mở hộp xác nhận Clear history trong mô phỏng. Bước sau ta sẽ chọn Cancel.|The latest score is 86. Try opening the Clear history prompt in this simulation. Next we’ll choose Cancel.',{stage:'compare'}],
 ['Clear history','Cancel','Confirm clear xóa toàn bộ lịch sử điểm Shadowing và danh sách từ cần luyện. Chọn Cancel để giữ ví dụ.|Confirm clear removes all Shadowing scores from history and clears the weak word list. Choose Cancel to keep the examples.',{stage:'clear'}],
 ['Score history','Weak words','Chọn Weak words để xem từ nào thường cần luyện lại nhất.|Choose Weak words to see which words most often need another try.',{stage:'review'}],
 ['Weak words','Practice clarify','Bạn đọc chưa rõ clarify trong 2 lượt. Practice clarify chuyển sang luyện riêng từ này và bỏ bản thu hiện tại.|You had trouble with clarify in two takes. Practice clarify switches to that word and discards the current take.',{stage:'weak'}],
 ['Word practice','Listen','Trong app, bấm Listen để nghe riêng từ clarify. Guide chỉ hiện chữ.|Choose Listen to hear clarify on its own in the app. This guide uses text only.',{stage:'listen'}],
 ['Word practice','Slow 0.8×','Chọn Slow 0.8× rồi nhắc lại, nhấn âm đầu của clarify.|Select Slow 0.8× and repeat clarify, stressing the first syllable.',{stage:'slow'}],
 ['Word practice','Record','Chọn Record để thu riêng từ clarify. Guide không mở mic.|Select Record to record just clarify. This guide never opens your microphone.',{stage:'ready'}],
 ['Word practice','Stop','Nói clarify rồi chọn Stop.|Say clarify and select Stop.',{stage:'recording'}],
 ['Word practice','Score pronunciation','Có thể nghe lại bằng Play mine. Ví dụ đã thiết lập Azure. Chọn Score pronunciation để xem yêu cầu xác nhận.|Use Play mine to listen locally. Azure is already set up in this example. Select Score pronunciation to review the confirmation.',{stage:'take'}],
 ['Word practice','Send to Azure','Trong app, chỉ chọn Send to Azure nếu đồng ý gửi bản thu và từ mẫu để chấm, có thể tính phí. Guide không gửi gì.|In the app, choose Send to Azure only if you agree to send the recording and reference word for potentially billable scoring. This guide sends nothing.',{stage:'confirm'}],
 ['Word practice','Back to Shadowing','Điểm mẫu của từ là 88. Chọn Back to Shadowing để đọc lại từ trong cụm ban đầu.|The sample word score is 88. Select Back to Shadowing to say the word in the original phrase again.',{stage:'score'}]
],'Thử nói lại cả cụm.|Try saying the whole phrase again.']
]
