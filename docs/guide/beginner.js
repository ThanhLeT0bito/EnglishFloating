const firstPath = [IDX.sentences, IDX.practice, IDX.flashcards]
const goals = [
 [IDX.phaseOne,'Ôn mỗi ngày (Xem trước)|Daily Plan (Preview)','Thử ôn thẻ và sửa lỗi trong phiên 5 phút|Try cards and corrections in a five-minute session'],
 [IDX.smartFlashcards,'Ôn thẻ đến hạn (Xem trước)|Smart Flashcards (Preview)','Xem ngày ôn tiếp và thử lại từ khó|Find your next review date and retry a difficult card'],
 [IDX.mistakeTrainer,'Sửa lỗi đã lưu (Xem trước)|Practise mistakes (Preview)','Viết câu mới dùng cùng quy tắc, kể cả khi ngoại tuyến|Apply a correction to a new sentence offline'],
 [IDX.englishReflex,'Phản xạ công việc (Xem trước)|English Reflex (Preview)','Tập trả lời đồng nghiệp bằng câu ngắn hoặc lịch sự|Practise short and polite replies to coworkers'],
 [IDX.guidedShadowing,'Nghe nhại từng cụm (Xem trước)|Guided Shadowing (Preview)','Nhắc lại từng cụm rồi nói cả câu khi đã ẩn chữ|Repeat each phrase, then say the whole sentence with the text hidden'],
 [IDX.shadowingPronunciation,'Ghi âm và chấm phát âm (Xem trước)|Record and score pronunciation (Preview)','Nghe lại trên máy, tùy chọn gửi Azure chấm điểm|Replay locally and optionally request an Azure score'],
 [IDX.shadowingHistory,'Lịch sử điểm và luyện từng từ (Xem trước)|Score history and word practice (Preview)','Tìm từ hay sai và tập nói lại trong câu|Find a recurring mistake and practise the word in context'],
 [IDX.floating,'Tra nghĩa khi đọc|Look up a word','Cửa sổ nổi, thẻ nghĩa và kiểm tra CLI đã cài|Floating sentences, word cards and installed CLI detection'],
 [IDX.roadmap,'Viết câu & sửa ngữ pháp|Write better sentences','Lộ trình 6 chặng, phân biệt lỗi và gợi ý|Six-stage roadmap, mistakes and suggestions'],
 [IDX.pteWriting,'Luyện viết PTE (Email & Essay)|Practise PTE Writing','Viết đoạn văn, Email, Essay có chấm điểm và bảng thì|Paragraphs, Emails and Essays with tense guide'],
 [IDX.liveTranscript,'Nghe & giao tiếp|Listen & speak','Phụ đề cuộc họp và hội thoại với AI|Meeting captions and AI role-play'],
 [IDX.pteLibrary,'Luyện thi PTE Skills|Practise PTE Skills','Thư viện đọc, ghi chú, SWT và Retell Lecture|Topic library, notes, SWT and Retell Lecture']
]

function renderStart(){
 const next = firstPath.find(i => !isDone(i))
 $('#welcome').innerHTML = `
 <div class="intro">
  <div><b>EnglishFloating　/　Windows</b>
  <h1>${t('Học tiếng Anh ngay trên màn hình của bạn|Learn English right on your desktop')}</h1>
  <p>${t('EnglishFloating giữ một thanh tiếng Anh nổi phía trên các cửa sổ khác với 3 chế độ ngay trên màn hình: đọc & tra từ nhanh, điền từ còn thiếu (Start Practice) và luyện viết AI trực tiếp (Start Writing / nút bút ✎).|EnglishFloating keeps a floating English bar above your other windows with 3 on-desktop modes: read & look up words, fill-in-the-blank practice (Start Practice), and inline AI writing (Start Writing / pen button ✎).')}</p>
  <a data-starter class="startLink" href="#${(next ?? IDX.sentences) + 1}">${next===undefined ? t('Luyện lại từ đầu|Practise again') : next===IDX.sentences ? t('Bắt đầu 3 bước đầu tiên|Start your 3-step tour') : t('Tiếp tục học|Continue learning')} →</a></div>
  <figure><div>‹　Small steps lead to <mark>lasting</mark> change.　›<small>Daily　 ·　 1 / 1</small></div>
  <figcaption>${t('Trong app Windows, nhấp chuột phải lên câu nổi rồi chọn Settings để mở toàn bộ công cụ học.|In the Windows app, right-click the floating sentence and choose Settings to open all learning tools.')}</figcaption></figure>
 </div>

 <h2>${t('Mở app lần đầu trên Windows (30 giây)|First time opening the Windows app (30s)')}</h2>
 <div class="quickstart">
  <div><b>1. ${t('Chạy EnglishFloating.exe|Launch EnglishFloating.exe')}</b><small>${t('Một thanh câu tiếng Anh sẽ nổi sẵn trên màn hình. Bạn có thể kéo đặt ở góc bất kỳ.|A floating English bar appears on top of your desktop. Drag it anywhere comfortable.')}</small></div>
  <div><b>2. ${t('Mở trung tâm Settings|Open Settings')}</b><small>${t('Nhấp chuột phải lên câu nổi → chọn Settings. Nếu lỡ ẩn cả câu lẫn thẻ, bấm vào biểu tượng launcher nổi để mở lại.|Right-click the floating sentence → Settings. If both overlays are hidden, click the floating launcher icon.')}</small></div>
  <div><b>3. ${t('Chưa cần API key ngay|No API key needed yet')}</b><small>${t('Tạo danh sách câu, điền từ, Flashcards và đọc câu mẫu đều dùng miễn phí không cần khóa. Chỉ cần khóa khi dùng AI.|Study lists, gap-fill, Flashcards and audio work without a key. Add a key later for AI features.')}</small></div>
 </div>

 <h2>${t('Thực hành nhanh trong 3 phút|Your first 3-minute session')} <small>${t('Không cần cài app hay đăng ký|No installation or account needed')}</small></h2>
 <p>${t('Mở một bài và bấm Tiếp để xem câu trả lời mẫu cùng lời giải thích. Không cần gõ, ghi âm hay nhập khóa. Dùng Quay lại để so sánh, ↻ để xem từ đầu hoặc Tự luyện để tự thao tác.|Open a lesson and press Next to see each answer and why it works. No typing, recording or keys needed. Use Back to compare, ↻ to replay or Try it yourself for hands-on practice.')}</p>
 <div class="path">${firstPath.map((i,k)=>`<a data-starter href="#${i+1}"><span>${isDone(i)?'✓':k+1}</span><div><b>${t(['Tạo danh sách Daily|Create the Daily list','Điền từ còn thiếu|Fill in the missing word','Ôn từ bằng thẻ|Review with a flashcard'][k])}</b>
 <small>${t(['Thêm một câu rồi lưu để hiện lên màn hình.|Add a sentence and save it for the overlay.','Nhớ lại từ “lasting” và kiểm tra đáp án.|Recall “lasting” and check your answer.','Lật thẻ “lasting” rồi tự gõ lại từ khi nhìn nghĩa.|Flip the “lasting” card, then type the word from its meaning.'][k])}</small></div></a>`).join('')}</div>

 <h2>${t('Buổi luyện PTE đầu tiên · 30 phút|Your first PTE session · 30 minutes')}</h2>
 <p>${t('Xem cách người học chọn 3 ý trong 7 câu, ghi chú rồi viết và kể lại cùng bài Urban trees. Bản mẫu bỏ qua thời gian chờ.|See how a learner picks three ideas from seven sentences, takes notes, writes a summary and retells Urban trees. The walkthrough skips the waiting time.')}</p>
 <a class="startLink" href="#${IDX.pteLibrary+1}">${t('Xem bài mẫu Urban trees|Follow Urban trees')} →</a>
 <h2>${t('Bạn muốn học gì tiếp?|What would you like to learn next?')}</h2>
 <div class="choices">${goals.map(([i,name,info])=>`<a href="#${i+1}">${icon(paths[i])}<div><b>${t(name)} →</b><small>${t(info)}</small></div></a>`).join('')}</div>
 <p>${t('Muốn bật tra từ tự động, luyện viết AI hoặc PTE Writing? Xem hướng dẫn từng bước cách|Want automatic definitions, AI writing or PTE Writing? Follow the step-by-step guide to')} <a href="#api-keys">${t('tạo và lưu API key miễn phí|create and save a free API key')}</a>.</p>`
}

// Outcome, a concrete example and a recovery tip for each screen.
const tips = [
 ['Tìm nghĩa của “lasting” rồi chuyển sang câu thứ hai.|Look up “lasting” and move to the second sentence.',
  'Không thấy thẻ nghĩa? Vào Display bật Enable vocabulary highlight & cards và kiểm tra khóa trong AI. Trong guide, menu chuột phải tự mở ở bước cuối.|No definition? Enable vocabulary highlight & cards in Display and check your key under AI. The guide opens the right-click menu on the last step.'],
 ['Chọn Single Provider cho một dịch vụ hoặc Hybrid để mỗi tính năng dùng model riêng.|Use Single Provider for one service or Hybrid for per-feature models.',
  'Rescan CLIs tìm Claude Code và Kiro trên máy. Claude Code CLI dùng tài khoản đăng nhập trên máy. Kiểm tra hạn mức trước khi lưu. Trên macOS, lựa chọn được áp dụng ngay, còn khóa API lưu bằng Save key.|Rescan CLIs checks for Claude Code and Kiro on this computer. Claude Code CLI uses your local login. Check your quota before saving. On macOS, selections apply immediately and Save key stores an API key.'],
 ['Danh sách là nhóm câu học cùng nhau. Tạo Daily, thêm 1 câu và đặt làm Active để hiện trên màn hình.|A study list groups sentences to study together. Create Daily, add a sentence and make it Active.',
  'Nếu không thấy câu sau khi lưu, kiểm tra nhãn Active bên cạnh Daily rồi bật Show sentence overlay trong Display.|If the sentence is missing after saving, check Active beside Daily and enable Show sentence overlay in Display.'],
 ['Chọn lớp nổi hiện trên màn hình và tác dụng của nút cây bút.|Choose what floats on your desktop and what the pen button opens.',
  'Thẻ từ và câu có công tắc riêng. Nếu chỉ thấy thẻ từ, bật lại Show sentence overlay rồi Save changes.|Cards and sentences have separate switches. If you see only cards, re-enable Show sentence overlay and save.'],
 ['Tự kiểm tra trí nhớ bằng cách điền vào chỗ trống. Bài mẫu dùng câu “Small steps lead to lasting change.”|Test recall by filling a gap in “Small steps lead to lasting change.”',
  'Nếu app không hiện câu, vào Sentences thêm câu vào Daily và lưu, rồi chọn Daily ở Study list trong Practice.|No sentence? Add one to Daily under Sentences, save, then choose Daily under Study list in Practice.'],
 ['Lật thẻ để xem nghĩa, sau đó tự kiểm tra bằng cách gõ lại từ khi chỉ nhìn nghĩa.|Flip a card for its meaning, then type the word from its definition.',
  'Chưa có thẻ? Trong app chọn New Custom Deck → Add Card. Nhập lasting và nghĩa “bền lâu”, rồi Save.|No cards yet? Choose New Custom Deck → Add Card, enter lasting and its meaning, then Save.'],
 ['Theo một buổi học mẫu trong lộ trình 6 chặng. Stage = chặng lớn, Step = 1 việc nhỏ trong ngày.|Follow a daily session across 6 stages. Stage = milestone, Step = one daily activity.',
  'Chưa qua chặng? Xem lại Quick check và điểm Drill trong bảng tổng kết. Chặng 6 có PTE Writing và nút Practice SWT.|Still on the same stage? Check quick checks and drill scores in the summary. Stage 6 offers PTE Writing and Practice SWT.'],
 ['Dịch một câu tiếng Việt sang tiếng Anh và xem AI sửa lỗi động từ. App thật cần khóa AI.|Translate a Vietnamese sentence and inspect AI verb feedback. Windows requires an AI key.',
  'Sửa các lỗi ở Mistakes trước. Suggestions (optional) không trừ điểm và không vào My mistakes. Trên macOS, xem lại lỗi viết ở Settings → Review.|Fix the items in Mistakes first. Suggestions (optional) cost no points and stay out of My mistakes. On macOS, revisit writing mistakes in Settings → Review.'],
 ['Viết đoạn văn ngắn (Easy), Write Email (Medium) hoặc Write Essay (Hard) theo đề AI tạo và xem chấm điểm chi tiết.|Write a short paragraph (Easy), Email (Medium) or Essay (Hard) for an AI prompt with detailed review.',
  'Chú ý bộ đếm từ màu xanh: Easy và Email viết ngoài khoảng từ bị giới hạn tối đa 50 điểm. Essay đủ điểm Form ở 200–300 từ, còn dưới 120 hoặc trên 380 từ thì 0 điểm. Mọi lượt nộp lưu ở tab History để bạn viết lại và so sánh điểm.|Watch the green word counter: outside the word range, Easy and Email are capped at 50. An essay gets full Form points at 200–300 words and scores 0 below 120 or above 380. All attempts save under History so you can rewrite and track progress.'],
 ['Học nhanh 1 chủ điểm ngữ pháp từ lỗi sai rồi chuyển sang luyện viết 5 câu tập trung.|Learn a grammar rule from your mistakes, then practise it in a 5-sentence drill.',
  'Your weak grammar sẽ trống nếu bạn chưa có lỗi viết. Mở All topics → Present simple để tự chọn bài.|If Your weak grammar is empty, open All topics → Present simple to pick a topic manually.'],
 ['Chuyển tiếng Anh đang phát trên máy Windows thành phụ đề trực tiếp rồi lưu và tóm tắt cuộc họp.|Turn Windows audio into live captions, then save and summarise the meeting.',
  'Không thấy chữ? Kiểm tra Windows audio output khớp với loa đang phát. Deepgram có khóa riêng (không có khóa vẫn dùng được Whisper ngoại tuyến). Trang này hiện chỉ có trên Windows, chưa có trên macOS.|No captions? Match Windows audio output to your active speakers. Deepgram is optional — Whisper works offline. This page is on Windows only, not on macOS yet.'],
 ['Tập gọi cà phê bằng tiếng Anh với đối tác AI. App thật cần khóa AI để đối tác trả lời.|Practise ordering coffee with an AI partner. Windows requires an AI key for AI replies.',
  'Nếu mic không hoạt động, bạn vẫn có thể gõ “A small coffee, please.” vào ô tin nhắn rồi bấm Send. Trang này hiện chỉ có trên Windows, chưa có trên macOS.|If your mic is unavailable, type “A small coffee, please.” into the message box and click Send. This page is on Windows only, not on macOS yet.'],
 ['Lọc bài đọc PTE theo chủ đề & trình độ (B1/B2), lưu ghi chú và thử tạo thêm bài đọc bằng AI.|Filter PTE passages by topic & level (B1/B2), save notes and try optional AI passage generation.',
  'Nếu danh sách trống, chọn Clear filters rồi chọn lại Environment và B1. Bấm vào tên bài để mở My notes.|If the list is empty, choose Clear filters and select Environment and B1 again. Open the title to find My notes.'],
 ['Tách ý chính, nhớ từ khóa, ghi chú, paraphrase và ghép thành 1 câu hoàn chỉnh.|Identify main ideas, recall keywords, take notes, paraphrase and combine into one sentence.',
  'Với Urban trees, thử ghi “shade → less heat”. Bấm Check ở từng phần để đạt 5/5. Save draft chỉ giữ nháp đang viết.|For Urban trees, try “shade → less heat”. Click Check in each step to reach 5/5. Save draft preserves work in progress.'],
 ['SWT (Summarize Written Text): đọc cả bài rồi tóm tắt trong đúng 1 câu từ 5 đến 75 từ.|SWT (Summarize Written Text): summarise the passage in one sentence of 5–75 words.',
  'Nên thử Guided trước để dùng lại ghi chú và câu Combine. Chế độ Timed đếm ngược 10 phút và tự nộp khi hết giờ.|Start with Guided to reuse notes and Combine drafts. Timed counts down 10 minutes and auto-submits.'],
 ['Nghe bài giảng và kể lại bằng lời của bạn qua 5 mức tăng dần (từ 2 câu ngắn đến bài đầy đủ bấm giờ).|Listen and retell in your own words across 5 progressive levels.',
  'Mức 1 bắt từ khóa, 2 viết tắt ghi chú, 3 kể 2 câu, 4 kể cả bài có gợi ý, 5 bấm giờ 10s + 40s. Guide chỉ phát audio mẫu, không mở mic. Trên macOS bạn tự gõ lại lời đã nói để so sánh.|Level 1 keywords, 2 shorthand notes, 3 short retell, 4 guided retell, 5 timed 10s+40s. This guide plays samples without microphone access. On macOS, type what you said to compare it.'],
 ['Xem trước 4 dạng bài PTE dự kiến sẽ bổ sung ở các giai đoạn tiếp theo.|Preview four proposed PTE exercise types planned for future releases.',
  'Các màn hình này chưa có trong app. Bạn có thể luyện ngay PTE Writing hoặc Topic Library / Retell Lecture.|These screens are planned. Try PTE Writing or Topic Library / Retell Lecture today.'],
 ['Hoàn thành phiên 5 phút.|Finish a five-minute session.',
  'Nhấp phải câu nổi → Daily Plan hoặc vào Settings. Chọn 5, 10, 20 hoặc 30 phút. Pause giữ vị trí trên máy, bỏ phần đang gõ. Hôm sau, Resume yesterday học tiếp phiên cũ, Start today mở phiên mới.|Right-click the floating sentence → Daily Plan or open Settings. Choose 5, 10, 20 or 30 minutes. Pause saves your place locally and discards unfinished text. The next day, Resume yesterday continues your session and Start today begins a new one.'],
 ['Ôn hai thẻ đến hạn.|Review two due cards.',
  'Review today ưu tiên thẻ đến hạn rồi thêm tối đa 3 thẻ chưa có lịch. Bỏ Done sẽ dùng lại lịch cũ. Chọn Start Studying để học tự do.|Review today takes due cards first, then up to three unscheduled cards. Removing Done restores the previous schedule. Use Start Studying for free study.'],
 ['Sửa một lỗi, rồi áp dụng vào câu mới.|Correct a mistake and apply the rule to a new sentence.',
  'Nếu thấy No mistakes to practise, quay lại Writing. Có thể dùng Skip để bỏ qua. Bài đã lưu dùng được ngoại tuyến. Generate với nhà cung cấp đã chọn là tùy chọn AI trong app.|If you see No mistakes to practise, return to Writing. Skip passes over an exercise. Saved mistakes work offline. Generate with your selected provider is an optional AI action in the app.'],
 ['Thử nói rồi đối chiếu hai cách trả lời.|Speak first, then compare two possible replies.',
  'Mở English Reflex ở màn hình chọn thời lượng, tạm dừng hoặc tổng kết Daily Plan. Compare không ghi âm hay lưu câu gõ. Khi bấm Listen, chỉ mẫu Polite được gửi đến dịch vụ đọc. Guide chỉ hiện chữ.|Choose English Reflex while setting up Daily Plan, while paused or at the summary. Compare does not record or save typed replies. Listen sends only the Polite model to the speech service. The guide displays text only.'],
 ['Luyện nhại câu Polite.|Shadow the Polite model.',
  'Trong English Reflex, chọn Compare → Shadowing. Listen đọc tốc độ thường, Slow 0.8× đọc chậm. Guide chỉ hiện chữ. Bạn tự chuyển cụm khi sẵn sàng. Back to comparison trở về đúng câu.|In English Reflex, select Compare → Shadowing. Listen plays at normal speed and Slow 0.8× slows it down. This guide uses text only. Move on at your own pace. Back to comparison returns to the same reply.'],
 ['Ghi một cụm và xem điểm mẫu.|Record a phrase and explore sample scores.',
  'App giữ bản thu trong bộ nhớ và dùng tệp tạm khi nghe lại. Hide text giữ bản thu. Đổi cụm, Delete take hoặc rời bài sẽ xóa bản thu. Điểm đã lưu vẫn còn trong Score history. Kiểm tra quyền mic nếu không thu được. Azure setup → Clear xóa cấu hình chấm điểm.|The app keeps the take in memory and uses a temporary file for playback. Hide text keeps it. Changing phrases, Delete take or leaving removes the recording. Saved scores stay in Score history. Check microphone permissions if recording fails. Azure setup → Clear removes scoring credentials.'],
 ['Từ nào cần luyện lại?|Which word should I practise?',
  'App lưu trên máy tối đa 100 lượt chấm thành công gần nhất, gồm thời gian, câu mẫu, điểm và từ cần luyện. Lịch sử không lưu âm thanh hay khóa. Chấm lại cùng bản thu sẽ cập nhật lượt đó. Nếu chưa có điểm, thử bài ghi âm trước.|The app keeps the latest 100 successfully scored takes locally with time, reference text, scores and weak words. History contains no audio or keys. Rescoring the same take updates its entry. If history is empty, try the recording lesson first.']
]

// Why this feature exists (purpose/benefit) and when a learner should use it.
const purposes = [
 ['Không chỉ hiện câu để đọc: cửa sổ nổi có đủ 3 chế độ ngay trên desktop — ① Đọc, nghe TTS & bôi đen tra nghĩa; ② Điền từ còn thiếu trực tiếp (Start Practice); ③ Luyện viết câu AI trực tiếp (Start Writing / nút bút ✎) mà không cần mở cửa sổ Settings lớn.|More than passive reading — the floating bar has 3 built-in desktop modes: ① Read, play TTS & highlight words; ② Inline gap-fill practice (Start Practice); ③ Inline AI writing practice (Start Writing / pen button ✎) without opening Settings.',
  'Mở suốt ngày trên Windows: đọc khi làm việc, nhấp phải chọn Start Practice / Start Writing hoặc bấm nút bút ✎ để luyện nhanh 1–2 phút ngay tại chỗ.|Keep open all day: read while working, then right-click for Start Practice / Start Writing or click the pen button ✎ for a quick 1–2 minute drill.'],
 ['Mở khóa toàn bộ tính năng thông minh của app: tra nghĩa tự động, tách cụm câu, sửa lỗi viết câu, chấm PTE Writing và hội thoại AI.|Unlock all AI features: instant word explanations, phrasing, writing corrections, PTE Writing review and AI conversation.',
  'Chọn Claude Code CLI để dùng tài khoản Claude trên máy. Nếu chưa cài CLI, chọn một API hoặc dùng Economy với khóa Groq.|Choose Claude Code CLI to use your local Claude login. Without a CLI, choose an API or use Economy with a Groq key.'],
 ['Gom các câu tiếng Anh bạn muốn nhớ theo từng chủ đề (ví dụ Daily, Work, PTE) để đưa lên cửa sổ nổi và dùng cho bài điền từ.|Organise the English sentences you want to remember by topic (e.g. Daily, Work, PTE) for the floating bar and gap-fill practice.',
  'Khi bạn vừa gặp một câu hay trong bài đọc, video hoặc công việc và muốn ôn lặp lại mỗi ngày.|Whenever you find useful sentences from reading, videos or work that you want to review daily.'],
 ['Tùy chỉnh giao diện nổi, giọng đọc TTS (US/UK/AU) và hành vi nút cây bút cho hợp mắt, không làm phiền khi làm việc.|Customise overlays, TTS voice/accent (US/UK/AU) and pen button behaviour so study fits comfortably into your workflow.',
  'Khi muốn bật/tắt thẻ từ nổi, chỉnh tốc độ đọc chậm lại, hoặc đổi nút bút sang điền từ nhanh.|When toggling overlays, slowing down speech audio, or switching the pen shortcut to gap-fill.'],
 ['Chuyển từ “nhìn quen mắt” sang “tự nhớ và viết lại được” bằng cách che từ và bắt bạn gõ lại theo gợi ý chữ hoặc âm thanh.|Move from passive recognition to active recall by masking words and having you type them from hints or audio.',
  'Cuối ngày hoặc sau vài lần đọc câu nổi — dành 2–3 phút kiểm tra xem mình đã thực sự thuộc câu chưa.|At the end of the day — spend 2–3 minutes verifying you can actively recall your active list.'],
 ['Ghi nhớ sâu từ vựng & cụm từ đã tra nhờ lặp lại hai chiều (Nhìn từ → nhớ nghĩa, Nhìn nghĩa → gõ lại từ) và đánh dấu độ khó.|Retain vocabulary deeply using two-way recall (Word ↔ Meaning) and spaced difficulty ratings.',
  'Khi bạn đã tích lũy nhiều từ mới từ cửa sổ nổi hoặc Live Transcript và muốn ôn nhanh trước khi quên.|When you have collected new words from the overlay or meetings and want quick review sessions.'],
 ['Tạo lộ trình học viết bài bản từ câu đơn (A1–A2) lên PTE Writing với kế hoạch ngắn mỗi ngày, tránh học lan man không biết bắt đầu từ đâu.|Provide a structured writing path from simple sentences (A1–A2) to PTE Writing with short daily plans so you never wonder what to study next.',
  'Khi muốn duy trì thói quen luyện viết 10–15 phút mỗi ngày theo đúng trình độ hiện tại.|When building a consistent 10–15 minute daily writing habit matched to your current level.'],
 ['Phân biệt lỗi cần sửa với gợi ý diễn đạt và lưu câu đã sửa để ôn lại.|Distinguish required fixes from optional wording changes and save your corrected sentence for review.',
  'Khi bạn muốn luyện viết câu ngắn theo chủ đề công việc/đời sống và nhận giải thích lỗi bằng tiếng Việt.|When practising short sentences by topic with immediate Vietnamese or English grammar explanations.'],
 ['Luyện viết bài dài đúng chuẩn đề thi PTE (Đoạn văn ngắn, Write Email, Write Essay) với điểm theo tiêu chí, bảng hướng dẫn dùng thì từng câu và lưu lịch sử viết lại để thấy rõ tiến bộ.|Practise full PTE-style tasks (Paragraph, Write Email, Write Essay) with criterion scores, a part-by-part tense guide and rewrite history to track improvement.',
  'Khi chuẩn bị thi PTE hoặc muốn luyện viết email/bài luận có cấu trúc, canh đúng số từ và thời gian.|When preparing for PTE Writing or practising structured emails/essays with word-count and time limits.'],
 ['Đánh đúng vào điểm yếu thực tế của bạn: gom lỗi sai 30 ngày gần nhất thành bài học ngắn gọn rồi luyện tập trung 5 câu cho tới khi hết sai.|Target your actual weak spots by turning your last 30 days of writing mistakes into short lessons and focused 5-sentence drills.',
  'Khi bạn hay lặp cùng một lỗi (ví dụ chia thì, mạo từ a/an/the) và muốn hiểu rõ gốc rễ rồi sửa dứt điểm.|Whenever you keep repeating the same grammar error and want to understand and fix it for good.'],
 ['Hiểu kịp nội dung cuộc họp/video tiếng Anh nhờ phụ đề trực tiếp, bôi đen tra cụm từ ngay lúc nghe, lưu thành Flashcard và nhờ AI tóm tắt lại biên bản.|Follow English meetings or videos in real time with live captions, instant phrase explanations, one-click flashcards and AI meeting summaries.',
  'Trong các buổi họp online, xem bài giảng hoặc podcast tiếng Anh (lưu ý chỉ ghi khi được sự đồng ý).|During online meetings, lectures or English podcasts (always record with consent).'],
 ['Tập phản xạ giao tiếp tiếng Anh không áp lực với đối tác AI có thể nói thành tiếng, gợi ý câu trả lời khi bí và sửa lỗi diễn đạt.|Build speaking confidence in low-pressure role-plays with an AI partner that speaks aloud, offers hints and corrects phrasing.',
  'Khi muốn luyện tình huống giao tiếp thực tế (gọi đồ, họp nhóm, phỏng vấn) mà không cần tìm người tập cùng.|When practising real-life dialogues (ordering coffee, meetings, interviews) anytime on your own.'],
 ['Dùng cùng một bài để đọc, ghi chú, luyện viết tóm tắt và kể lại. Sáu bài có sẵn không cần mạng hay khóa API.|Use one passage to read, take notes, write a summary and retell it. The six built-in passages need no internet or API key.',
  'Bắt đầu ở đây trước khi luyện Foundation Skills. App Windows lưu ghi chú trên máy. Ghi chú trong guide mất khi tải lại trang.|Start here before Foundation Skills. Windows saves notes on your device. Guide notes disappear when you reload the page.'],
 ['Rèn 5 kỹ năng lõi trước khi làm bài tóm tắt PTE: nhận diện ý chính, nhớ từ khóa, ghi chú nhanh, paraphrase và ghép nhiều ý thành 1 câu mượt.|Train the 5 core sub-skills needed before PTE summaries: main ideas, keywords, note-taking, paraphrasing and sentence combining.',
  'Khi bạn thấy viết tóm tắt SWT ngay còn khó — luyện từng bước nhỏ ở đây trước để nắm chắc phương pháp.|When full SWT summaries feel hard — master each sub-skill step by step here first.'],
 ['Luyện đúng dạng đề PTE Summarize Written Text: cô đọng cả đoạn văn dài thành đúng 1 câu 5–75 từ, từ chế độ có gợi ý (Guided) đến thi bấm giờ 10 phút (Timed).|Practise PTE Summarize Written Text: condense a full passage into one 5–75 word sentence, moving from Guided hints to 10-minute Timed exams.',
  'Sau khi đã đọc bài ở Topic Library hoặc làm xong Foundation Skills và muốn luyện nộp bài chuẩn format.|After reading a passage or finishing Foundation Skills and ready to practise exam-format summaries.'],
 ['Luyện nghe hiểu bài giảng và kể lại trôi chảy theo 5 bậc tăng dần (từ bắt từ khóa, viết tắt ghi chú đến thi thật 10s chuẩn bị + 40s nói).|Build lecture listening and retelling fluency across 5 progressive levels, from catching keywords and shorthand to 10s prep + 40s timed speaking.',
  'Khi muốn luyện PTE Retell Lecture từ cơ bản mà không bị ngợp khi phải nói ngay 40 giây.|When ramping up to PTE Retell Lecture gradually instead of jumping straight into 40-second recordings.'],
 ['Giúp bạn hình dung lộ trình mở rộng các kỹ năng PTE sắp tới (Summarize Spoken Text, Group Discussion, kế hoạch học thích ứng và Mock Test).|Preview the upcoming PTE roadmap (Summarize Spoken Text, Group Discussion, Adaptive Daily Plan and Mock Tests).',
  'Khi muốn xem trước định hướng phát triển của app và các dạng bài sẽ có trong các bản cập nhật sau.|When curious about upcoming exam modes planned for future releases.'],
 ['Ôn thẻ, sửa lỗi và nghe chép câu từ danh sách đang dùng. Nếu không có bài, thử câu mẫu.|Review cards, fix mistakes and transcribe a sentence from your active list. Try a sample when no activities are available.',
  'Khi có ít phút giữa hai công việc. Thời lượng chỉ là ước tính, có thể tạm dừng.|When you have a few minutes between tasks. The duration is an estimate and you can pause.'],
 ['Ưu tiên từ đến hạn. Tự đánh giá để biết ngày ôn tiếp theo.|Focus on due words and rate your recall to see the next review date.',
  'Khi muốn ôn nhanh một bộ thẻ. Ví dụ dùng ngày 30/12/2026 theo giờ địa phương.|For a quick review of one deck. This example uses 30 December 2026 as the local date.'],
 ['Sửa lỗi đã lưu rồi thử cùng quy tắc với động từ khác. Với câu mở, bạn tự đối chiếu.|Fix a saved mistake and apply the rule to another verb. Compare open answers yourself.',
  'Khi đã có lỗi trong Writing. Bạn có thể luyện ngoại tuyến mà không cần khóa API.|When Writing has saved a mistake. You can practise offline with no API key.'],
 ['Tập trả lời ngay khi đồng nghiệp đặt câu hỏi. So sánh câu của bạn với mẫu ngắn và mẫu lịch sự.|Practise answering a coworker on the spot. Compare your reply with a short model and a polite one.',
  'Trước cuộc họp hoặc lúc nghỉ. Mỗi lượt có ba tình huống, luân phiên theo ngày trong app. Phiên Daily Plan đang dở vẫn được giữ nguyên.|Before a meeting or during a break. Each round has three situations that rotate daily in the app. Your paused Daily Plan stays intact.'],
 ['Nghe và nhắc lại câu lịch sự theo cụm để tập nối từ. Bạn có thể chọn Record để tự nghe lại.|Repeat a polite reply phrase by phrase to practise linking words. Use Record if you want to hear yourself.','Khi đã hiểu câu nhưng chưa nói trôi chảy. Thử ẩn chữ sau khi ghép được cả câu.|When you understand the reply but hesitate while saying it. Hide the text once you can join the phrases.'],
 ['Nghe lại một cụm hoặc cả câu trên máy, không cần khóa. Nếu muốn chấm điểm, bạn chọn gửi bản thu và câu mẫu đến Azure Speech. Có thể tính phí.|Replay a phrase or sentence locally without a key. For optional scoring, choose to send the take and reference text to Azure Speech. Charges may apply.',
  'Khi muốn tìm từ cần luyện. Guide dùng bản thu và điểm giả lập, không mở mic, nhận khóa hay gọi Azure.|When you want to identify words to practise. This guide uses simulated takes and scores. It never opens your mic, accepts keys or contacts Azure.'],
 ['So sánh điểm qua từng lần đọc rồi luyện riêng từ hay sai trước khi ghép lại vào câu.|Compare scores across takes, practise a tricky word on its own and put it back into the sentence.',
  'Sau vài lượt chấm phát âm, khi bạn muốn biết nên tập trung vào từ nào. Guide dùng sáu lượt mẫu.|After a few scored takes, when you want to decide which word to focus on. The guide uses six sample takes.']
]

function lessonIntro(complete){
 const route = index === IDX.floating ? t('Cửa sổ nổi trên màn hình Windows|Floating sentence on your Windows desktop')
  : index === IDX.writing ? 'Settings → Writing → Check'
  : index === IDX.ai ? 'Settings → AI → Rescan CLIs → Single Provider / Hybrid'
  : index === IDX.shadowingHistory ? 'Settings → Daily Plan → English Reflex → Compare → Shadowing → Score history'
  : index === IDX.shadowingPronunciation ? 'Settings → Daily Plan → English Reflex → Compare → Shadowing → Record'
  : index === IDX.guidedShadowing ? 'Settings → Daily Plan → English Reflex → Compare → Shadowing'
  : index === IDX.englishReflex ? 'Settings → Daily Plan → English Reflex · Windows & macOS'
  : index === IDX.phaseOne ? 'Settings → Daily Plan · Windows & macOS'
  : index === IDX.smartFlashcards ? 'Settings → Flashcards → Review today · Windows & macOS'
  : index === IDX.mistakeTrainer ? 'Windows · Settings → Writing → My mistakes → Practise mistakes / macOS · Settings → Review → Writing Mistakes → Practise mistakes'
  : status(index) === 2 ? t('Xem trước trong guide|Guide preview')
  : 'Settings → ' + (index < IDX.pteLibrary ? names[index] : 'PTE Skills → ' + ['Topic Library','Topic Library → Urban trees → Foundation Skills','Practice SWT','Retell Lecture'][index - IDX.pteLibrary])
 const open = $('#help')?.open && $('#help').dataset.lesson === String(index)
 const next = {
  [IDX.sentences]: IDX.practice,
  [IDX.practice]: IDX.flashcards,
  [IDX.floating]: IDX.ai,
  [IDX.ai]: IDX.sentences,
  [IDX.display]: IDX.practice,
  [IDX.flashcards]: IDX.floating,
  [IDX.roadmap]: IDX.writing,
  [IDX.writing]: IDX.pteWriting,
  [IDX.pteWriting]: IDX.grammar,
  [IDX.grammar]: IDX.writing,
  [IDX.liveTranscript]: IDX.conversation,
  [IDX.conversation]: IDX.pteLibrary,
  [IDX.pteLibrary]: IDX.foundation,
  [IDX.foundation]: IDX.swt,
  [IDX.swt]: IDX.retell,
  [IDX.retell]: IDX.planned,
  [IDX.planned]: IDX.phaseOne,
  [IDX.phaseOne]: IDX.smartFlashcards,
  [IDX.smartFlashcards]: IDX.mistakeTrainer,
  [IDX.mistakeTrainer]: IDX.englishReflex,
  [IDX.englishReflex]: IDX.guidedShadowing,
  [IDX.guidedShadowing]: IDX.shadowingPronunciation,
  [IDX.shadowingPronunciation]: IDX.shadowingHistory,
  [IDX.shadowingHistory]: IDX.guidedShadowing
 }[index]
 $('#heading').insertAdjacentHTML('beforeend',`
 <div class="trail"><a href="#start">← ${t('Bắt đầu|Start here')}</a> / ${route}</div>
 <div class="purposeBox">
  <div><b>🎯 ${t('Tác dụng & mục đích|Purpose & benefit')}</b><span>${t(purposes[index][0])}</span></div>
  <div><b>🕒 ${t('Khi nào nên dùng|When to use')}</b><span>${t(purposes[index][1])}</span></div>
 </div>
 <details id="help" data-lesson="${index}" ${open?'open':''}><summary>${t('Cách mở trong app và mẹo thực hành|How to get here and what to try')}</summary>
 ${index > IDX.floating && index < IDX.planned ? t('Nhấp phải lên câu nổi, chọn |Right-click the floating sentence and choose ') + route + '. ' : ''}${t(tips[index][1])}
 ${index === IDX.sentences ? t('Chọn một câu rồi dùng Update selected để sửa hoặc Delete selected để xóa. AI split tách đoạn thành nhiều câu. AI phrased cho sửa nhóm đọc trước khi Confirm & add.|Select a sentence to edit with Update selected or remove with Delete selected. AI split breaks up a paragraph. AI phrased lets you edit reading groups before Confirm & add.') : ''}
 ${index === IDX.practice ? t('Để luyện nghe, chọn Listen & write rồi bấm loa. Nếu bí, dùng Skip word hoặc Show answer. Trong cửa sổ nổi, Tab bỏ qua từ.|For listening practice, choose Listen & write and press the speaker. Try Skip word or Show answer when stuck. Tab skips a word on the overlay.') : ''}
 </details>`)
 $('#heading').prepend($('.trail'))
 if (complete) {
  const text = status(index) === 2 ? t('Đã xem xong mô phỏng. Tính năng này đang được lên kế hoạch.|Demo complete. This feature is still planned.') : status(index) === 1 ? t('Hãy thử trong bản xem trước Windows hoặc macOS theo đường dẫn ở đầu bài.|Use the path above to try this in the Windows or macOS preview.') : t('Bạn có thể thực hành lại trong app Windows theo đường dẫn ở đầu bài.|Try it in Windows using the path at the top of the lesson.')
  $('#coach p').textContent = ({
   [IDX.sentences]: t('Daily đã có 1 câu và nhãn Active. Trong app, câu này sẽ hiện trên cửa sổ nổi nếu bật Show sentence overlay. Tiếp theo, thử điền từ còn thiếu.|Daily now has one sentence and the Active label. In Windows, it appears if Show sentence overlay is on. Next, try recalling a word.'),
   [IDX.practice]: t('Bạn đã điền đúng “lasting” (bền lâu). Restart list đưa bạn về câu đầu tiên. Tiếp theo, ôn lại từ này bằng thẻ.|You filled in “lasting” correctly. Restart list returns to the first sentence. Next, review the word with a flashcard.'),
   [IDX.flashcards]: t('Tuyệt vời! Bạn đã nắm xong 3 bước cơ bản nhất. Hãy chọn mục tiêu học tiếp theo bên dưới.|Great! You have completed the 3 starter steps. Choose your next learning goal below.')
  })[index] || text
  $('#coach p').insertAdjacentHTML('afterend',`<a class="continue" href="#${index===IDX.flashcards?'start':next+1}">${index===IDX.flashcards?t('Chọn mục tiêu|Choose a goal'):t(lessons[next][0])} →</a>`)
 }
}

function showTarget(target){
 if (!$('#locate')) {
  const tools = document.createElement('div')
  tools.className = 'tools'
  tools.innerHTML = '<button id="locate"></button>'
  if ($('#back')) tools.append($('#back'))
  $('#coach').append(tools)
 }
 explainField(target)
 const button = $('#locate')
 button.hidden = !target
 if (!target) return
 const field = target.matches('input,textarea,select')
 const label = field ? target.getAttribute('aria-label') : target.textContent.trim().replace(/\s+/g,' ')
 const caption = label && label.length <= 36 ? label : t('Vị trí thao tác|Current control')
 button.textContent = t('Tìm vị trí|Show me')+'  ◎'
 button.setAttribute('aria-label',button.textContent+' '+caption)
 button.title = t('Đưa vùng viền vàng vào tầm nhìn|Show the highlighted control')
 button.onclick = () => {
  target.scrollIntoView({block:'center',inline:'nearest'})
  target.focus({preventScroll:true})
 }
}
