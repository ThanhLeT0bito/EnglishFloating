// The walkthrough never submits a practice attempt. Each frame can be replayed in either language.
let watching = true
const dailyExample = 'Small steps lead to lasting change.'
let starterTour = false
const quickNotes = 'Urban trees → ↓ summer heat\nBranches provide shade → less sunlight\nBUT young trees → regular watering in dry weather'
const spokenExample = 'The lecture explains how urban trees help people stay cool in summer. Branches provide shade, so less sunlight reaches the street. For example, a bus stop under a tree can feel cooler. However, young trees need regular watering in dry weather.'
const combined = 'Urban trees can reduce summer heat by providing shade, although young trees need regular watering in dry weather.'
// Non-PTE screens use the existing simulator steps, with a learner response and a reason.
const correctionDemo = [
 ['Yesterday we deployed the fix.','Yesterday cần động từ ở quá khứ. Hãy thử giữ nguyên thì và đổi động từ.|Yesterday calls for the past tense. Try the same tense with another verb.'],
 ['tested','Đổi động từ nhưng vẫn dùng quá khứ đơn.|The verb changes but the tense remains simple past.'],
 ['Yesterday we tested the update.','Đọc cả câu để nhớ cách dùng từ trong tình huống mới.|Read the full sentence to remember how the word fits the new context.']
]
const demonstrations = {
 floating:[
 ['lasting','Từ đứng trước “change” mô tả sự thay đổi. Xem nghĩa trong cả cụm.|The word before “change” describes the change. Look at the whole phrase.'],
 ['a lasting change = a change that continues','Thẻ nghĩa giúp hiểu “lasting”. Sau khi ẩn thẻ, thử nhớ cả cụm.|The card explains “lasting”. After hiding it, recall the whole phrase.'],
 ['Practice makes progress.','Mũi tên chuyển câu. Nếu chưa nhớ cụm cũ, có thể quay lại bằng ‹.|The arrow changes the sentence. Use ‹ to revisit the previous phrase.'],
 ['Right-click → Settings','Menu chuột phải mở Settings. Start Practice dùng để ôn, còn Start Writing để luyện viết.|The context menu opens Settings. Start Practice reviews words and Start Writing opens writing practice.']
 ],
 ai:[
 ['Single Provider','Một dịch vụ là đủ để bắt đầu. Rescan CLIs tìm công cụ cài trên máy. Hybrid cho phép chọn dịch vụ theo tác vụ.|One service is enough to start. Rescan CLIs finds installed tools. Hybrid lets you choose a service for each task.'],
 ['API Key   ••••••••••••   →   Save changes','Đây là khóa giả. Chỉ nhập khóa thật trong app Windows. Sau khi lưu, thử tra một từ để kiểm tra kết nối.|This is a dummy key. Enter real keys only in Windows. After saving, test the connection with one word.']
 ],
 sentences:[
 ['New study list → Daily','Một danh sách ngắn giúp ôn hết trong ngày. Người học đặt tên theo thói quen muốn tạo.|A short list fits a daily routine. The learner names it after that routine.'],
 [dailyExample,'Câu ngắn có cụm “lasting change” để ôn. Add sentence đưa cả câu vào Daily.|This short sentence gives “lasting change” context. Add sentence puts it in Daily.'],
 ['Daily · 1 sentence → Make active','Danh sách có thể đã lưu nhưng chưa được chọn. Make active chọn Daily cho thanh nổi.|A saved list may be inactive. Make active selects Daily for the floating bar.'],
 ['Daily · Active → Save changes','Kiểm tra đúng tên và nhãn Active trước khi lưu. Thanh nổi cần bật Show sentence overlay.|Check the name and Active label before saving. The floating bar needs Show sentence overlay enabled.']
 ],
 display:[
 ['☑ Show floating flashcard · Daily','Bật thẻ để ôn từ trong Daily. Nếu thẻ che màn hình, chỉ giữ thanh câu.|The card reviews Daily vocabulary. Keep just the sentence bar if space is tight.'],
 ['Practice Audio Countdown → 3s','Ba giây cho người học thời gian đoán trước khi nghe. Có thể tăng nếu chưa kịp nghĩ.|Three seconds gives time to predict before listening. Allow more time if needed.'],
 ['✎ → Practice my list','Chọn chế độ này để nút bút mở bài điền từ của danh sách hiện tại.|This makes the pen open gap practice for the current list.']
 ],
 practice:[
 ['Small steps lead to _______ change.','Text hints giúp nhớ chính tả. Cần một từ mô tả “change” có nghĩa là bền lâu.|Text hints help with spelling. The missing word describes a change that continues.'],
 ['lasting','“Last” là động từ trong “changes last”. Ở đây “lasting” đứng trước danh từ “change”.|“Last” is a verb in “changes last”. Here “lasting” describes the noun “change”.'],
 [dailyExample,'Sentence completed! Lần sau thử Listen & write để tự nhớ từ qua âm thanh.|Sentence completed! Next time, try Listen & write to recall the word from sound.']
 ],
 flashcards:[
 ['Daily → Start Studying','Ôn thẻ của chính câu đã đọc để gặp lại từ trong ngữ cảnh quen thuộc.|Use the deck from the sentence you read to revisit the word in context.'],
 ['lasting → a lasting change','Trước khi lật, người học nhớ lại cụm từ thay vì chỉ nhận mặt chữ.|Before flipping, the learner recalls a phrase to check more than recognition.'],
 ['Continuing for a long time → Remembered','Nhớ đúng trước khi lật thì chọn Remembered. Nếu cần xem nghĩa mới nhớ, chọn Again.|Use Remembered for unaided recall. Use Again if you needed the definition.'],
 ['Meaning → type the word','Đổi chiều câu hỏi để kiểm tra khả năng tự viết từ.|Reversing the question checks whether you can produce the word.'],
 ['lasting','Đúng nghĩa và đúng chính tả. Từ đã xem đáp án có thể ôn lại bằng Check missed words again.|The meaning and spelling match. Review revealed answers with Check missed words again.']
 ],
 roadmap:[
 ['Stage 1 → Learn → Drill → Apply','Học quy tắc trước, luyện nhanh rồi áp dụng khi viết.|Learn a rule, practise it briefly, then use it in writing.'],
 ['She walks every day. ✓','“She” đi với “walks”. Hoàn thành Quick check trước khi chuyển để không bỏ qua bước.|“She” takes “walks”. Finishing Quick check before moving on avoids skipping the step.'],
 ['Drill · 4/5 → End','Còn một câu cần xem lại. End kết thúc buổi học, còn qua chặng phụ thuộc các mục tiêu trong Roadmap.|One item needs review. End closes the session. Stage progress depends on the Roadmap goals.']
 ],
 writing:[
 ['Easy · Translate → Generate sentence','Bắt đầu bằng một câu về thói quen để tập trung vào thì hiện tại đơn.|Start with one habit to focus on the present simple.'],
 ['Cô ấy đi bộ mỗi ngày. → she / walk / every day','“Mỗi ngày” chỉ thói quen. Tip giúp tìm chủ ngữ, động từ và thời gian.|“Every day” signals a habit. Tip identifies the subject, verb and time.'],
 ['She walk every day','Đây là bản nháp có lỗi. “She” cần động từ thêm -s và câu cần dấu chấm.|This first draft has a mistake. “She” needs an -s on the verb and the sentence needs a full stop.'],
 ['She walks every day.','“Walks” là sửa lỗi bắt buộc. “Daily” thay cho “every day” chỉ là gợi ý. Lưu câu đúng để ôn.|“Walks” fixes an error. “Daily” instead of “every day” is optional. Save the corrected sentence for review.']
 ],
 pteWriting:[
 ['Easy · Short paragraph · 40–80 words','Bắt đầu bằng đoạn ngắn. Medium luyện email, Hard luyện bài luận.|Start with a paragraph. Medium practises email and Hard practises essays.'],
 ['Yesterday → finished testing + fixed bugs\nTomorrow → deploy + check sign-in','Nhóm ý theo thời gian để trả lời đủ hai phần yêu cầu của quản lý.|Group ideas by time to cover both parts of the manager’s request.'],
 [updateExample,'“Finished” và “fixed” kể việc đã làm. “Will deploy” nêu kế hoạch. Đoạn này nằm trong giới hạn 40–80 từ.|“Finished” and “fixed” report completed work. “Will deploy” gives the plan. This fits the 40–80 word target.'],
 ['History · 55 → 84 / 100','Điểm luyện tập mẫu. So hai lần viết cùng đề và tìm lỗi thì lặp lại trước khi viết lại.|These are sample practice scores. Compare two attempts at the same prompt and look for repeated tense errors.']
 ],
 grammar:[
 ['Present simple · habits','Lỗi “She walk” cho biết cần ôn sự hòa hợp chủ ngữ và động từ.|“She walk” signals a need to review subject–verb agreement.'],
 ['She walks every day.','I walk, they walk, nhưng she walks. Với she, động từ walk thêm -s ở hiện tại đơn.|I walk, they walk, but she walks. With she, add -s to walk in the present simple.'],
 ['He works from home.','Đổi chủ ngữ và động từ để kiểm tra xem đã hiểu quy tắc chưa.|A new subject and verb test whether the rule transfers.']
 ],
 liveTranscript:[
 ['Deepgram · •••••••• → Save key','Khóa mẫu cho dịch vụ tùy chọn. Trong app có thể dùng Whisper ngoại tuyến.|This optional service uses a dummy key here. The app can also use offline Whisper.'],
 ['Record · Windows audio · Mic off','Chọn đúng đầu ra âm thanh. Guide chỉ mô phỏng, không thu âm.|Match the Windows output device. This guide only simulates recording.'],
 ['We need a lasting solution.','Chọn “lasting solution” để xem ý nghĩa trong cuộc họp.|Selecting “lasting solution” gives the meaning in this meeting.'],
 ['lasting solution → a solution that works for a long time','Lưu cả cụm vào thẻ để biết từ nào thường đi với “lasting”.|Save the phrase to learn which words go with “lasting”.'],
 ['Stop & save → Team meeting','Bản ghi đã xuất hiện trong danh sách mẫu để xem lại sau.|The sample recording appears in the list for later review.'],
 ['Summary · The team needs a long-term solution.','So với lời gốc để kiểm tra ý chính. Chưa có người nhận việc hay hạn chót nên không thêm vào.|Compare with the original. It names no owner or deadline, so the summary adds neither.']
 ],
 conversation:[
 ['Ordering coffee · A2','Chọn tình huống quen thuộc với mục tiêu cụ thể là gọi một ly cà phê.|Choose a familiar situation with one goal, ordering a coffee.'],
 ['What would you like to order? → size + drink','Người học nghe câu hỏi và xác định hai thông tin cần trả lời.|The learner listens for what to order and plans two details.'],
 ['A small coffee, please.','“Small” chỉ cỡ ly, “coffee” chỉ đồ uống. Xem lại bản nháp trước khi gửi.|“Small” gives the size and “coffee” the drink. Review the draft before sending.'],
 ['Would you like milk with that? → Yes, please.','Đây là câu hỏi có hoặc không. Sau khi kết thúc có thể xem lại ở Conversation history.|This is a yes/no question. After ending the chat, revisit it in Conversation history.']
 ],
 phaseOne:[
 ['5 min','Chọn thời lượng phù hợp với thời gian bạn có.|Choose a duration that fits your day.'],
 ['Start','Bài mẫu có 3 mục. Thời lượng chỉ là ước tính.|This example has three activities. The duration is an estimate.'],
 ['lasting','Tự nhớ nghĩa trước khi mở đáp án.|Try to recall the meaning before revealing the answer.'],
 ['Hard','Thẻ khó sẽ trở lại ngày mai.|The difficult card returns tomorrow.'],
 ['Pause','Tạm dừng giữ vị trí nhưng không giữ phần đang gõ.|Pausing saves your place and discards unfinished text.'],
 ['Resume · 2 of 3','Sang ngày mới, có thể tiếp tục buổi hôm qua hoặc bắt đầu buổi hôm nay.|On a new day you can resume yesterday’s session or start today’s.'],
 ['deployed','Yesterday cho biết hành động đã diễn ra.|Yesterday tells you the action happened in the past.'],
 ...correctionDemo,
 ['Text hints','Không nghe được? Xem chữ cái đầu của từng từ hoặc chọn Skip.|Can’t hear the audio? Reveal each initial or choose Skip.'],
 ['Practice makes progress.','Mỗi dấu gạch dưới thay một chữ cái.|Each underscore stands for one letter.'],
 ['Practice makes progress.','Câu này tính vào With hints vì đã dùng gợi ý.|The summary counts this under With hints because you used Text hints.']
 ],
 smartFlashcards:[
 ['Due today 2 · Unscheduled 0','Hai thẻ đến hạn. Thẻ change đã được đánh dấu Done nên được bỏ qua.|Two cards are due. The deck skips change because it is marked Done.'],
 ['lasting','Tự nhớ nghĩa rồi mới lật thẻ.|Recall its meaning before flipping.'],
 ['Hard → 2026-12-31','Hôm nay là 30/12 trong ví dụ. Hard hẹn ôn ngày mai.|Today is 30 December in this example. Hard schedules a review for tomorrow.'],
 ['progress','Đọc từ mới và thử nói nghĩa của nó.|Read the next word and say its meaning.'],
 ['Again','Quên nghĩa? Thẻ sẽ quay lại cuối lượt.|Forgot the meaning? This card comes back at the end.'],
 ['progress','Nếu lại chọn Again, thẻ vẫn đến hạn hôm nay nhưng không lặp mãi.|Another Again keeps the card due today without looping.'],
 ['Remembered','Đã nhớ sau lần thử lại. Kiểm tra ngày ôn kế tiếp.|You remembered it on the retry. Check the next review date.'],
 ['Save changes','Trong Flashcards, lưu lịch trước khi chuyển trang. Daily Plan tự lưu sau mỗi bài.|Save the Flashcards schedule before switching pages. Daily Plan saves after each task.']
 ],
 mistakeTrainer:[
 ['Practise mistakes','Luyện từ lỗi đã lưu trong Writing, kể cả khi ngoại tuyến.|Practise saved Writing mistakes even when offline.'],
 ['Show correction','Dùng khi bạn chưa nhớ dạng quá khứ của deploy.|Use this when you cannot recall the past tense of deploy.'],
 ...correctionDemo,
 ['Show correction','Xem lại cách dùng agree.|Check how to use agree.'],
 ['I agree with you.','Với lỗi chưa có mẫu phù hợp, hãy tự viết câu khác.|Write your own sentence when no matching drill is available.'],
 ['I agree with my team.','Câu mở có nhiều đáp án. Bấm Compare để tự so sánh.|Open questions have many valid answers. Choose Compare to check yours.'],
 ['I agree with my team.','Dùng agree trực tiếp sau I. Không thêm am.|Use agree directly after I. Leave out am.']
 ],
 englishReflex:reflexSteps.map(([,action,tip,ex])=>action==='Compare'
  ? [ex.sample,ex.goal]
  : [ex.polite,tip]),
 guidedShadowing:[
 ['Could you clarify','Đọc ba từ liền nhau. Trong app, chọn Slow 0.8× nếu cần nghe chậm.|Link these three words. In the app, choose Slow 0.8× to slow down the model.'],
 ['which part','Nhấn vào part để hỏi rõ phần việc.|Stress part to focus on the task.'],
 ['I should tackle first?','Nối cụm cuối với hai cụm trước.|Link the last phrase to the previous two.'],
 ['Could you clarify which part I should tackle first?','Đọc liền câu rồi ẩn chữ.|Say the whole question and hide the text.'],
 ['Show text','Nói lại câu hỏi từ trí nhớ rồi so với mẫu.|Repeat the question from memory, then compare with the model.']
 ],
 shadowingPronunciation:[
 ['Record · Could you clarify','Luyện một cụm ngắn trước khi thu cả câu. Trong app, Record mới yêu cầu mic.|Practise a short phrase before recording a sentence. The app requests the microphone when you select Record.'],
 ['Stop · 20 s max','Dừng ngay khi nói xong. Chỉ thu tiếng từ mic.|Stop as soon as you finish speaking. Only microphone input is captured.'],
 ['Play mine','Nghe lại trên máy trước khi quyết định có cần chấm điểm.|Listen locally before deciding whether to request a score.'],
 ['Stop playback','Tập trung vào âm đầu của clarify.|Focus on the beginning of clarify.'],
 ['Score pronunciation → Azure setup','Chưa lưu khóa nên app mở phần thiết lập. Bạn vẫn có thể chỉ nghe lại.|The app opens setup because no key is saved. Playback alone is always an option.'],
 ['my-speech · •••••••• → Save','Chỉ cần phần tên riêng trong địa chỉ dịch vụ và khóa cùng tài nguyên. Save không gửi âm thanh.|Use the custom name from the endpoint and a key from that resource. Save sends no audio.'],
 ['Score pronunciation','Đọc thông báo trước khi quyết định.|Read the confirmation before deciding.'],
 ['Send to Azure','Trong app, Azure sẽ nhận bản thu và câu mẫu, có thể tính phí. Guide không gửi gì.|In the app Azure receives the take and reference text. Charges may apply. This guide sends nothing.'],
 ['86/100 · clarify','Điểm mẫu giúp bạn chọn từ cần luyện. Thử nói lại clarify.|This sample score points to a word to practise. Try saying clarify again.'],
 ['Cancel','Hủy thu lại để giữ bản thu trước.|Cancel the retry to keep the previous take.'],
 ['Delete take','Xóa bản thu. Điểm trong Score history vẫn còn.|Remove the recording. Scores stay in Score history.']
 ],
 shadowingHistory:[
 ['Show text → Score history','Xem lịch sử vẫn giữ bản thu. Lịch sử chỉ lưu dữ liệu luyện tập trên máy, không có âm thanh.|Opening history keeps your take. History stores practice data locally without audio.'],
 ['31 Dec · Could you clarify · 86','Mỗi trang tối đa 5 lượt, mới nhất trước. Tìm cùng câu ở trang cũ.|Each page shows up to five takes, newest first. Find the same phrase on the older page.'],
 ['29 Dec · Could you clarify · 72','So sánh hai lượt đọc cùng một cụm để theo dõi tiến bộ.|Compare takes of the same phrase to track progress.'],
 ['72 → 86','App giữ 100 lượt chấm thành công gần nhất. Chấm lại cùng bản thu sẽ cập nhật điểm.|The app keeps the last 100 successfully scored takes. Rescoring a take updates its scores.'],
 ['Cancel','Confirm clear xóa cả điểm trong lịch sử và danh sách từ. Chọn Cancel để giữ lại.|Confirm clear erases the score history and weak word list. Cancel keeps both.'],
 ['Weak words','Tìm từ hay sai ngay cả khi điểm cả cụm đã tăng.|Look for a recurring mistake even when the overall score improves.'],
 ['clarify · 2 takes','Chuyển sang luyện một từ sẽ bỏ bản thu hiện tại.|Switching to a word discards your current recording.'],
 ['Listen · clarify','Nghe cả từ trước khi nhắc lại.|Listen to the whole word before repeating it.'],
 ['Slow 0.8×','Nhấn âm đầu khi đọc clarify.|Stress the first syllable of clarify.'],
 ['Record','Trong app, thu một từ bằng mic. Guide chỉ hiện chữ.|In the app, record a single word with the microphone. This guide uses text only.'],
 ['Stop','Dừng ngay khi nói xong.|Stop when you finish speaking.'],
 ['Play mine → Score pronunciation','Nghe lại trên máy trước khi chọn chấm điểm.|Listen locally before requesting a score.'],
 ['Send to Azure','Chỉ gửi bản thu và từ mẫu nếu bạn đồng ý. Có thể tính phí. Guide không gửi gì.|Only send the recording and reference word if you agree. Charges may apply. This guide sends nothing.'],
 ['clarify · 88 → Could you clarify','Trở về cụm ban đầu và nói lại liền mạch.|Return to the original phrase and say it in one breath.']
 ],
 planned:[
 ['water → Young trees also need water.','Bản nháp chỉ nhắc bóng mát. Đối chiếu từng dòng ghi chú giúp tìm ý còn thiếu.|The draft only mentions shade. Matching each note to the draft reveals the missing point.'],
 ['A · flexibility / B · isolation / C · hybrid','Ghi riêng từng người. C đề xuất kết hợp hai cách làm, A và B nêu lợi ích và khó khăn.|Keep speakers separate. C proposes hybrid work while A and B name a benefit and a concern.'],
 ['3 + 3 + 4 + 5 + 5 = 20 min','Chia thời gian cho từ vựng, từ khóa, người nói, kể lại và tóm tắt.|Split the time across vocabulary, keywords, speakers, retelling and summarising.'],
 ['Mock Test','Đây là ý tưởng tương lai. Thi thử sẽ ẩn gợi ý để kiểm tra khả năng tự làm.|This is a future concept. A mock would hide hints to test independent recall.']
 ]
}

// Each PTE frame shows a Windows control, a worked response, reasoning and a matching reference image.
const pteWalk = {
 pteLibrary:[
 ['Topic Library','All topics → Environment\nAll levels → B1\nUrban trees','Trong thư viện, chọn chủ đề Environment (môi trường) rồi chọn B1 (trung cấp). Mở Urban trees trong hai bài hiện ra. Không cần khóa API.|Choose Environment as the topic and B1 (intermediate) as the level. Open Urban trees from the two results. No API key is needed.','Pte'],
 ['Urban trees',trees.text,'Đọc để trả lời ba câu. Bài nói về gì? Cây giúp bằng cách nào? “However” báo hiệu điều kiện gì? Chú ý câu đầu, câu giải thích và câu có “However”.|Read for three things. What is the topic? How do trees help? What condition follows “However”? Notice the opening, the explanation and the contrast.','Reader'],
 ['My notes · 1','trees / summer / water','Bản đầu quá mơ hồ. Ngày mai liệu bạn còn biết cây cần nước hay cây tiết kiệm nước? Giữ động từ để nhớ mối quan hệ.|This first try is vague. Tomorrow, will you remember whether trees need water or save it? Keep a verb to show the relationship.','Reader'],
 ['My notes · 2',treeNote,'Dòng đầu nối bóng mát với tác dụng giảm nóng. Dòng sau cho biết cây nào cần nước và khi nào. Trong app, bạn có thể viết bằng tiếng Việt hoặc tiếng Anh.|The first line connects shade to cooling. The second shows which trees need water and when. In the app you can write in English or Vietnamese.','Reader'],
 ['Save notes → Back to library','✓ Urban trees · Seen','Save notes lưu ghi chú trên máy trong app Windows. Back to library giữ bộ lọc. Seen nghĩa là bạn đã mở bài. Mở lại để xem My notes. Ghi chú Foundation là bài tập riêng.|In Windows, Save notes stores notes on your device. Back to library keeps the filters. Seen means you opened the passage. Reopen it to see My notes. Foundation notes are a separate exercise.','Reader'],
 ['+ AI passage · Generate','Education · B1 → Library discussion groups','Bước tùy chọn. App điền sẵn Environment và B1 theo bộ lọc. Đổi chủ đề thành Education rồi bấm Generate để xem trước. App dùng dịch vụ AI đã cấu hình. Guide dùng một bài cố định, không gọi AI.|Optional step. The app starts with your Environment and B1 filters. Change the topic to Education and select Generate to preview. The app uses your configured AI provider. The guide uses a fixed sample without calling AI.','Pte'],
 ['Save passage','Library discussion groups · Education / B1','Đọc ý chính và câu mẫu. Save passage mở bài vừa lưu và xóa bộ lọc. Bấm Back to library để tìm bài có nhãn AI. Trong guide, tải lại trang sẽ xóa dữ liệu mẫu.|Review the main ideas and model answer. Save passage opens the saved text and clears the filters. Use Back to library to find its AI label. Reloading this guide clears the demo data.','Pte']
 ],
 foundation:[
 ['Main ideas',sentences(trees).map((s,i)=>(i+1)+'. '+trees.roles[i]+'   ·   '+s).join('\n\n'),'Câu 1 nêu lợi ích, câu 2 giải thích cơ chế, câu 6 nêu điều kiện. Các câu khác minh họa. Khi cần viết ngắn, giữ 1, 2, 6.|Sentence 1 gives the benefit, 2 explains how and 6 gives a condition. The others illustrate these ideas. Keep 1, 2 and 6 for a short summary.','Foundation0'],
 ['Keywords · Show passage ☐',trees.phrases.join('\n'),'Khi ẩn bài, người học nhớ lại ba cụm theo thứ tự vấn đề, cách giải quyết và điều kiện. “Provide shade” giúp dựng câu dễ hơn “shade”.|With the text hidden, recall the problem, mechanism and condition. “Provide shade” is easier to turn into a sentence than “shade” alone.','Foundation1'],
 ['Notes · 1',sentences(trees)[0],'Chép cả câu này sẽ chậm khi nghe. Chỉ ghi “trees / heat” lại mất ý tăng hay giảm. Giữ chủ thể và chiều thay đổi.|Copying this sentence takes too long while listening. “Trees / heat” loses the direction of change. Keep the subject and the direction.','Foundation2'],
 ['Notes · 2',quickNotes,'↓ là giảm, ↑ là tăng, → nối nguyên nhân với kết quả, BUT báo ý trái chiều. Đây là bài luyện ghi nhanh, lưu riêng với My notes.|↓ means decrease, ↑ means increase, → connects cause and effect, and BUT signals contrast. These quick notes are separate from My notes.','Foundation2'],
 ['Notes · Check','trees → ↓ summer heat\nshade → ↓ sunlight\nBUT young trees → regular watering','Thử đọc lại dòng cuối thành “Young trees need regular watering.” Nếu chỉ nhớ “water”, lần sau giữ thêm “need”.|The last line becomes “Young trees need regular watering.” If you only remember “water”, keep “need” next time.','Foundation2'],
 ['Paraphrase','Urban trees can reduce summer heat.\n↓\nTrees in cities can help lower temperatures in summer.','Đổi urban thành in cities và reduce thành lower. Giữ “can” để không biến khả năng thành điều chắc chắn.|Change urban to in cities and reduce to lower. Keep “can” so a possibility stays a possibility.','Foundation3'],
 ['Combine · Contrast · although',combined,'“By providing shade” giải thích cách cây làm mát. “Although” nối lợi ích với nhu cầu chăm sóc. Kiểm tra chủ ngữ, nghĩa và liên kết trước khi sang SWT.|“By providing shade” explains how trees cool streets. “Although” connects the benefit to the need for care. Check the subject, meaning and connection before SWT.','Foundation4']
 ],
 swt:[
 ['Practice SWT → Guided',quickNotes,'Summarize Written Text là tóm tắt bài đọc bằng một câu từ 5 đến 75 từ. Guided cho phép xem lại ghi chú và câu Combine.|Summarize Written Text asks for one sentence of 5–75 words. Guided lets you revisit notes and the Combine sentence.','Guided'],
 ['Guided · 1','Trees provide shade. They reduce summer heat.','Bản nháp có hai câu và thiếu điều kiện tưới nước. Đếm câu rồi đối chiếu ba ý trước khi sửa.|This draft has two sentences and misses watering. Count sentences and check all three ideas before editing.','Guided'],
 ['Guided · 2',combined,'Người học gộp hai ý bằng “by” rồi thêm “although”. Còn một dấu chấm cuối câu và đủ ba ý.|The learner joins two points with “by” and adds “although”. There is one final full stop and all three ideas are present.','Guided'],
 ['Submit → Review',trees.model,'Đây là câu tham khảo. “Shading busy streets” diễn đạt lại “providing shade”. So ý nghĩa thay vì cố khớp từng chữ.|This is the model. “Shading busy streets” rephrases “providing shade”. Compare meaning instead of matching every word.','Result'],
 ['Timed · 10 min','2 min → Read\n6 min → Write\n2 min → Check','Gợi ý chia thời gian khi đã tự viết được một câu. Trong app, Timed ẩn gợi ý và tự nộp khi hết giờ. Guide không chờ 10 phút.|Try this split once you can form one sentence on your own. Timed hides hints and submits at the deadline in the app. This walkthrough skips the wait.','Timed'],
 ['Timed · Submit','By shading roads and pavements, urban trees can reduce summer heat, although young trees need regular watering during dry periods.','Tự kiểm tra một câu, đủ giới hạn từ, đúng quan hệ giữa các ý và không thêm thông tin ngoài bài.|Check for one sentence, the word limit, the right connections and no invented facts.','Timed']
 ],
 retell:[
 ['1 · Catch keywords',sentences(trees).slice(0,2).join(' '),'Đây là hai câu đầu. Khi nghe, chú ý chủ đề, lợi ích và cách thực hiện. Chưa cần nói. Âm thanh mẫu là tùy chọn.|These are the opening two sentences. Listen for the topic, benefit and mechanism. No speaking yet. Audio is optional.','Retell1','short'],
 ['1 · Check notes','urban trees / summer heat / provide shade','Bản nghe ngắn chưa nói đến tưới nước. Chỉ ghi thông tin đã nghe.|The short clip has not mentioned watering. Keep only what was heard.','NoteReview'],
 ['2 · Save shorthand','temp = temperature\nreg = regular\nb/c = because','Mỗi dòng một cách viết tắt cá nhân để kiểm tra ghi chú. Chỉ chọn ký hiệu bạn nhận ra ngay.|Each line defines one personal shortcut for checking notes. Choose shortcuts you recognise instantly.','Retell2'],
 ['2 · Take notes','trees → ↓ summer heat\nprovide shade → ↓ sunlight\ne.g. bus stop\nBUT young trees → reg watering (dry)','Lần này nghe cả bài. Giữ ví dụ trạm xe để có chi tiết khi nói và nhớ điều kiện sau “However”.|This time the full lecture includes a bus stop example for speaking and a condition after “However”.','Retell2','full'],
 ['3 · Speak from keywords','Urban trees can reduce summer heat. Their branches provide shade, so less sunlight reaches the road.','Dùng lại hai câu đầu. Thêm chủ ngữ và động từ cho mỗi cụm. “So” nối nguyên nhân với kết quả.|Return to the short clip. Give each phrase a subject and verb. “So” links the cause and result.','Retell3'],
 ['4 · Guided retell','The lecture explains … → urban trees\nFor example, … → bus stop\nHowever, … → watering','Giảm gợi ý qua từng lượt từ đầu câu sang từ khóa rồi tự nói. Chuyển mức khi không cần đọc cả câu.|Fade the hints from sentence starters to keywords to no hints. Move on once you can speak without reading whole sentences.','Guided'],
 ['5 · Timed retell · 10s','trees → heat ↓ / shade / bus stop / BUT water','Sau một lần nghe, dùng 10 giây chuẩn bị để xếp ý. Guide bỏ qua thời gian chờ và không dùng mic.|After one listen, use the 10 seconds of preparation to order ideas. This guide skips the wait and uses no microphone.','Prepare'],
 ['Record answer → Stop and save',spokenExample,'Đây là lời kể mẫu trong giới hạn 40 giây. Mở bằng chủ đề, giải thích, thêm ví dụ rồi kết bằng điều kiện.|Here is a sample response for the 40-second limit. Start with the topic, explain, give an example and close with the condition.','Recording'],
 ['Play my answer','✓ Topic · urban trees\n✓ How · shade\n✓ Example · bus stop\n✓ Condition · regular watering\n↻ Next try · fewer pauses before “However”','Khi nghe lại bản ghi thật, kiểm tra ý bị thiếu và chỗ ngập ngừng. Ghi một mục cần sửa vào My notes rồi thử lại.|When replaying your own recording, listen for missing ideas and pauses. Write one change in My notes and try again.','Take']
 ]
}

function tourFrames(){
 const id = lessonIds[index]
 return pteWalk[id] || demonstrations[id]
}

function renderMode(){
 $('#guideMode').innerHTML = '<button id="watch" aria-pressed="'+watching+'">'+t('Xem mẫu|Walkthrough')+'</button>'+
  '<button id="try" aria-pressed="'+!watching+'">'+t('Tự luyện|Try it yourself')+'</button><span>'+
  (index === IDX.pteLibrary
   ? (watching?t('Bấm Tiếp để xem ví dụ. Bạn không cần nhập hay lưu gì.|Choose Next to follow the example. No typing or saving is needed.'):t('Thử trong vùng viền vàng. Làm mẫu điền ghi chú để bạn sửa. Mô phỏng không thay đổi app.|Follow the gold outline. Fill example adds notes you can edit. This simulation does not change the app.'))
   : (watching?t('Chỉ cần bấm Tiếp. Guide tự điền câu trả lời mẫu.|Just press Next. Sample answers appear automatically.'):t('Bạn có thể tự thao tác trong mô phỏng.|You control the simulation.')))+'</span>'
 $('#panel').inert = watching && !pteWalk[lessonIds[index]]
 $('#coach').classList.toggle('tour',watching)
}

function tourDestination(){
 if (starterTour && firstPath.includes(index)){
  const following = firstPath[firstPath.indexOf(index)+1]
  return following === undefined ? 'start' : following+1
 }
 return index===lessons.length-1 ? 'start' : index+2
}

// Render a snapshot without replacing a learner's custom list, provider or writing level.
function tourSimulator(options){
 const saved={sentence,pteLevel,provider,prefs}
 try {
  sentence=dailyExample
  pteLevel='Easy'
  if (!['Groq','Claude','Gemini'].includes(provider)) provider='Gemini'
  if (index===IDX.display) prefs={...initial,flash:true,pen:step>=2?1:0}
  renderSimulator(options)
  return provider
 } finally {
  ;({sentence,pteLevel,provider,prefs}=saved)
 }
}

const milestones = {
 foundation:'Khi chỉ nhìn ba dòng ghi chú mà vẫn giải thích được lợi ích, cách làm mát và điều kiện tưới nước, bạn đã sẵn sàng viết SWT.|When three lines of notes let you explain the benefit, how cooling works and the watering condition, you are ready for SWT.',
 pteLibrary:'Ngày mai, dùng My notes để nhắc lại ý trước khi mở bài. Bây giờ hãy xem cách chọn ba câu cần giữ.|Tomorrow, recall the ideas from My notes before rereading. Next, see how to choose the three sentences to keep.',
 swt:'Thử Timed khi bạn đã tự viết được một câu 5–75 từ đủ ba ý. Tiếp theo, xem cách kể lại cùng nội dung bằng lời nói.|Try Timed when you can cover all three ideas in one sentence of 5–75 words. Next, see how to retell the same content aloud.',
 retell:'Lượt sau, thử kể lại không cần đọc cả câu. Dành 4 phút cuối để nghe lại và ghi một lỗi vào My notes. Bài tiếp là các tính năng dự kiến.|Next time, try retelling without reading full sentences. Spend the final four minutes listening back and adding one mistake to My notes. The next lesson previews planned features.'
}

function renderTour(){
 const id = lessonIds[index], frames = tourFrames(), last = step === frames.length
 const pteFrame = pteWalk[id]?.[step]
 const [screen,action,,exercise] = lessons[index][3][step] || [lessons[index][4]]
 const [label,response,why,shot,clip] = pteFrame || (last ? [] : [action,...frames[step]])
 const exampleProvider = !pteWalk[id] && tourSimulator({screen:t(screen),action,exercise,complete:last})
 const next = tourDestination()
 const nextText = next==='start' ? t('Về đầu|Start over') : t('Bài tiếp|Next lesson')
 $('#coach').innerHTML = `<div class="tourNav">
 <b aria-live="polite">${last?t('Đã xem xong|Walkthrough complete'):t('Bước |Step ')+(step+1)+' / '+frames.length}</b>
 <button id="tourBack" ${step?'':'disabled'}>← ${t('Quay lại|Back')}</button>
 <button id="tourNext">${last?nextText:t('Tiếp|Next')} →</button></div>
 <progress max="${frames.length}" value="${Math.min(step+1,frames.length)}"></progress>`
 const sample = last ? '' : `<div class="tourCard" aria-live="polite">
 <small>${t('Ví dụ|Example')}　/　${safe(index===IDX.ai && !step ? exampleProvider : label)}</small>
 <div class="tourAnswer" dir="auto">${safe(t(response))}</div>
 ${clip?`<audio controls preload="none" aria-label="${t('Bài nghe mẫu|Sample audio')}" src="lecture-urban-trees${clip==='short'?'-short':''}.mp3"></audio>`:''}
 <p>${safe(t(why))}</p></div>`
 if (pteWalk[id]){
  $('#scene').className='windows'
  $('#compare').hidden=last
  $('#compare').textContent=t('Xem ảnh app thật|View app screenshot')
  $('#closeRef').ariaLabel=t('Đóng|Close')
  if (!last) $('#reference').src='reference-'+shot+'.png'
  $('#reference').alt=names[index]
  const labels = index === IDX.pteLibrary && step >= 5 && !last
   ? tags(demoPassage.topic,demoPassage.level,demoPassage.title)
   : tags('Environment','B1','Urban trees')
  $('#panel').innerHTML=rail()+'<div class="settingsPage"><div class="pageTitle">PTE Skills　/　'+names[index]+'</div>'+labels+
   (last?'<div class="success">✓ '+t(lessons[index][0])+'</div><div class="tourCard">'+t(milestones[id])+'</div>':sample)+'</div>'
 } else {
  if (!last){
   const input = $('#answer')
   if (input){
    input.value=response
    input.readOnly=true
    if ($('#ptewCounter')) $('#ptewCounter').textContent=response.split(/\s+/).length+' / 40–80 words'
   }
   const target = index===IDX.ai && !step ? $('[data-provider][aria-checked=true]') : $('.callout') || $('[data-action]')
   target?.classList.add('tourChoice')
   $('#panel').insertAdjacentHTML('beforebegin',sample)
  }
 }
 const active = $('.settingsRail [aria-current]')
 if (active) active.parentElement.scrollLeft=active.offsetLeft-active.parentElement.offsetLeft-10
 if (last) $('#coach').insertAdjacentHTML('beforeend','<p>'+t('Xem lại bằng ↻ hoặc chọn Tự luyện để thử trong mô phỏng.|Replay with ↻ or choose Try it yourself to practise in the simulation.')+'</p>')
 $('footer').innerHTML='<button id="previous" '+(index?'':'disabled')+'>← '+t('Bài trước|Previous lesson')+'</button><button id="tourSkip">'+(last?nextText:t('Bỏ qua bài|Skip lesson'))+' →</button>'
}

function tourClick(button){
 if (button.id==='tourSkip' || (button.id==='tourNext' && step===tourFrames().length)){
  location.hash=tourDestination()
  return
 }
 if (button.id==='reset') step=0
 else if (button.id==='tourBack') step=Math.max(0,step-1)
 else if (button.id==='tourNext'){
  step++
  if (step===tourFrames().length) finishLesson()
 } else return
 render()
 $('#coach').scrollIntoView({block:'start'})
 $('#tourNext').focus({preventScroll:true})
}
