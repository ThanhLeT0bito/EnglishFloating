// Explain a real field before offering to fill it. Samples stay inside the simulator.
function fieldExample(target){
 const answer = $('#answer')
 if (answer) {
  const samples = {
   [IDX.sentences]: ['Small steps lead to lasting change.',
    'Ô dưới Sentences dùng để thêm câu bạn muốn học. Mỗi dòng là một câu tiếng Anh.|Use the box under Sentences for the English you want to learn. Put one sentence on each line.',
    'Add sentence đưa câu vào danh sách Daily. Sau đó chọn Make active để hiện danh sách trên màn hình.|Add sentence puts it in Daily. Make active then selects that list for the desktop.'],
   [IDX.practice]: ['lasting',
    'Trong “Small steps lead to ___ change”, cần một từ bổ nghĩa cho change. “Lasting change” nghĩa là thay đổi bền lâu. Chỉ gõ từ còn thiếu.|In “Small steps lead to ___ change”, the gap describes the change. “Lasting change” means a change that continues over time. Only the missing word goes in the box.',
    'Check answer kiểm tra từ vừa điền. Nếu đúng, bạn sẽ thấy Sentence completed!|Check answer checks the word. A correct answer shows Sentence completed!'],
   [IDX.flashcards]: ['lasting',
    'Thẻ đưa ra nghĩa “Continuing for a long time” (kéo dài). Gõ từ tiếng Anh khớp với nghĩa đó.|The card gives the definition “Continuing for a long time”. Type the matching English word.',
    'Check đối chiếu từ với mặt trước của thẻ. Cuối lượt có thể ôn lại các từ sai.|Check compares your answer with the front of the card. Review missed words at the end.'],
   [IDX.writing]: ['She walk every day',
    'Ô dịch nhận cả câu tiếng Anh. Ví dụ cố ý bỏ đuôi -s để minh họa cách AI giải thích lỗi thường gặp.|The translation box takes a full English sentence. This example intentionally drops -s to show how AI explains a common mistake.',
    'Check hiện mẫu sửa “She walks every day.” Chủ ngữ “she” ở hiện tại đơn cần “walks”. Muốn luyện thêm, bấm Deep Analysis sau khi chấm.|Check shows “She walks every day.” In the simple present, “she” takes “walks”. Select Deep Analysis after checking for further practice.'],
   [IDX.pteWriting]: ['Yesterday our team finished testing the new login page. We fixed two small bugs in the morning and shared the report with our manager. Tomorrow we will deploy the update before lunch.',
    'Ô viết nhận đoạn văn, Email hoặc Essay theo đề. Chú ý dùng đúng thì (quá khứ cho hôm qua, tương lai cho ngày mai) và giữ số từ trong khoảng chuẩn.|Write your paragraph, Email or Essay here. Match tenses to the timeline and stay inside the target word range.',
    'Check mở bảng điểm từng tiêu chí, bảng hướng dẫn thì từng câu và bài mẫu để đối chiếu.|Check opens criterion scores, a sentence-by-sentence tense guide and a model answer.']
  }
  if (!samples[index]) return
  return [answer,...samples[index]]
 }
 if (index === IDX.pteLibrary && goal() === 'saveNotes' && $('#notes')) return [$('#notes'),'shade / water',
  'My notes là sổ tay riêng của bài đọc. Ghi vài từ ngắn để nhớ ý chính (dấu / tách các ý).|My notes belongs to this passage. Jot a few words for the main ideas (a slash separates ideas).',
  'Save notes giữ ghi chú trên máy. Mở lại Urban trees sẽ thấy ngay ghi chú này.|Save notes keeps your notes locally. Reopen Urban trees to see them again.']
 if (index === IDX.pteLibrary && pte.key && !pte.preview && $('#subject')) return [$('#subject'),'Reading groups',
  'Ô chủ đề nhận một cụm từ về nội dung muốn đọc. B1 là độ khó của bài.|The topic box takes a short phrase about what you want to read. B1 is the difficulty level.',
  'Ở chế độ Hybrid, Generate dùng cấu hình tạo bài Writing. Bạn có thể xem trước đề. Chỉ khi bấm Save passage bài mới được lưu vào thư viện.|In Hybrid mode, Generate uses the Writing generation route and opens a preview. Only Save passage adds it to the library.']
 if (index === IDX.foundation && $('#response') && !foundation.current.checked && !foundation.justSaved) {
  const p = foundation.p, urban = p.id==='urban-trees', phrases = p.phrases
  const examples = [
   null,
   [phrases.join(', '),'Keywords giúp nhớ cụm từ quan trọng. Ngăn cách cụm bằng dấu phẩy hoặc xuống dòng.|Keywords tests recall of key phrases. Separate phrases with commas or line breaks.',
   'Check cho thấy cụm nào đã nhớ và cụm nào bị thiếu.|Check shows recalled and missed phrases.'],
   [urban?'trees ↓ heat / shade / young trees need water':phrases.join(' / '),
    'Notes giữ ý chính bằng từ ngắn (↓ = giảm, / = tách ý). Bạn có thể dùng ký hiệu riêng.|Notes captures main points briefly (↓ = decrease, / = separate ideas). Your own shorthand works too.',
    foundation.restored?'Check mở phần so sánh để bạn tự đánh giá các ý.|Check opens comparison for self-review.':'Save draft giữ bản nháp để quay lại viết tiếp sau.|Save draft lets you leave and continue later.'],
   [urban?'Trees help keep busy city streets cool in summer.':p.model||sentences(p)[0],
    'Paraphrase giữ nguyên nghĩa nhưng đổi cách diễn đạt (ví dụ “reduce summer heat” → “keep streets cool in summer”).|Paraphrase preserves meaning with different wording.',
    'Check đối chiếu các cụm từ. Tự đọc lại hai câu để xem nghĩa có giữ nguyên không.|Check matches phrases. Read both sentences to confirm the meaning stayed intact.'],
   [urban?'Trees provide shade, so city streets stay cooler.':p.model||sentences(p).slice(0,2).join(' ').replace('. ',' and '),
    urban?'Combine ghép hai ý thành một câu. Result · so đặt nguyên nhân (bóng mát) trước kết quả (đường mát hơn).|Combine joins two ideas. Result · so places cause before result.':'Combine nối hai ý liên quan thành một câu theo từ nối phù hợp.|Combine joins related ideas using the chosen connector.',
    'Check mở phần so sánh. Kiểm tra câu có chủ ngữ rõ ràng và đủ ý không.|Check opens comparison. Verify a clear subject and both ideas.']
  ]
  if (step===4 && !foundation.current.connector && !foundation.current.text) return
  if (step===4 && urban && foundation.current.connector !== 2) {
   const pair = [
    ['Trees provide shade, so streets stay cooler.','so'],
    ['Streets stay cooler because trees provide shade.','because'],
    null,
    ['Although trees cool streets, young trees need regular watering.','although'],
    ['Trees provide shade and they help keep streets cool.','and']
   ][foundation.current.connector]
   examples[4][0] = pair[0]
   examples[4][1] = 'Từ nối '+pair[1]+' liên kết hai ý thành một câu. Đọc lại xem hai vế có khớp quan hệ đã chọn không.|The connector '+pair[1]+' links two ideas. Check that both clauses match the chosen relationship.'
  }
  return [$('#response'),...examples[step]]
 }
 if (index === IDX.swt && swt.view === 'work' && $('#summaryText') && (target?.id==='summaryText' || swt.a.text || swt.a.mode==='Timed')) {
  return [$('#summaryText'),swt.p.model||'Library discussion groups help residents assess evidence, especially when reading materials are provided in advance.',
   'Ô tóm tắt nhận đúng 1 câu tiếng Anh từ 5 đến 75 từ. Nêu ý chính trước, nối thêm 1 ý bổ trợ và kết bằng dấu chấm.|Write one English sentence of 5–75 words. Start with the main idea, link a supporting point and end with a full stop.',
   'Bộ đếm cập nhật khi bạn gõ. Submit mở phần đối chiếu với câu mẫu và các ý nguồn.|The counter updates as you type. Submit compares your sentence with the reference and source ideas.']
 }
 if (index !== IDX.retell || !rl.p) return
 if (rl.number===2 && rl.dictOpen && !rl.saved && $('#rlShorthand')) return [$('#rlShorthand'),'rw = regular watering',
  'My shorthand định nghĩa từ viết tắt để ghi nhanh khi nghe (mỗi dòng: ký hiệu = cụm từ đầy đủ).|My shorthand defines abbreviations for faster notes (one per line: shortcut = full phrase).',
  'Save shorthand lưu cặp này để khi ghi “rw”, app tự hiểu là “regular watering”.|Save shorthand stores the pair so “rw” matches “regular watering” during review.']
 if (rl.phase==='review' && rl.take && rl.played && !rl.compared && !rl.confirm && $('#rlTranscript')) return [$('#rlTranscript'),rl.p.id==='urban-trees'?'Urban trees provide shade and reduce summer heat.':sentences(rl.p).slice(0,2).join(' '),
  'Transcript là phần chữ nhận dạng từ câu vừa nói. Nghe lại và sửa từ nhận sai trước khi đối chiếu.|Transcript is the written text of your recording. Replay and fix misheard words before comparing.',
  'Save and compare lưu lời chép và đối chiếu cụm từ với bài nghe (không chấm phát âm).|Save and compare saves the transcript and matches phrases against the lecture.']
 if ((rl.phase==='listening' || rl.phase==='listened' && rl.number<=2) && $('#rlNotes')) {
  const words = rlIdeas().map(i=>i.aliases[0])
  const value = rl.number===1 ? words[0] : words.map(w=>rl.saved&&w==='regular watering'&&rl.saved.includes('rw = regular watering')?'rw':w).join(' / ')
  return [$('#rlNotes'),value,
   rl.number===1?'Keywords dùng để ghi cụm từ ngắn vừa nghe, không cần chép nguyên câu.|Keywords is for short phrases you hear, without transcribing full sentences.':'Ghi lại từ khóa theo thứ tự nghe được, tách ý bằng dấu / để nhớ mạch kể.|Capture keywords in order separated by / instead of full sentences.',
   rl.number<=2?'Nghe xong, bấm Check notes để xem cụm nào khớp và ý nào thiếu.|After playback, Check notes shows matches and missing ideas.':rl.number===5?'Nghe xong có 10 giây chuẩn bị rồi 40 giây kể lại (bản ghi mẫu).|After playback you have 10s to prepare and 40s to retell.':'Nghe xong, bấm Record answer để chạy thử lượt kể mẫu.|After playback, click Record answer for a simulated retell.']
 }
}

function explainField(target){
 const sample = fieldExample(target)
 const old = $('#example')
 if (!sample) {
  old?.remove()
  explainSelection(target)
  return
 }
 const [field,value,purpose,result] = sample
 const coach = $('#coach p')
 const match = field.value.trim() === value
 if (index === IDX.swt && swt.a.mode === 'Timed' && swt.saved) { old?.remove(); return }
 // On pre-filled Sentences step 2, keep the concise step hint instead of replacing it with a redundant block.
 if (index === IDX.sentences && match) {
  old?.remove()
  return
 }
 const note = t('Bạn có thể sửa mẫu hoặc tự nhập.|You can edit the example or enter your own.')
 coach.innerHTML = `<span class="purpose">${t(purpose)}</span>
  <span class="worked"><b>${t('Ví dụ|Example')}</b> <samp>${safe(value)}</samp></span>
  <span class="outcome">→ ${t(result)}</span>`
 const demo = old || document.createElement('button')
 demo.id = 'example'
 demo.textContent = match ? t('Xem trong ô|See in field') : field.value.trim() ? t('Thay bằng mẫu|Use example instead') : t('Làm mẫu|Fill example')
 demo.title = note
 demo.onclick = () => {
  if (!field.isConnected || field.disabled || field.readOnly) return
  field.value = value
  field.dispatchEvent(new Event('input',{bubbles:true}))
  field.scrollIntoView({block:'center',inline:'nearest'})
  if (field.isConnected) {
   if (!matchMedia('(pointer: coarse)').matches) field.select()
   field.animate([{boxShadow:'0 0 0 5px #ffca59'},{boxShadow:'0 0 0 2px #ffca59'}],{duration:900})
  }
 }
 $('#coach .tools').prepend(demo)
}

function explainSelection(target){
 if (index !== IDX.foundation || !target?.matches('select')) return
 const id = target.dataset.label
 const urban = foundation.p.id === 'urban-trees'
 let value, reason
 if (id) {
  value = roles(foundation.p)[Number(id.slice(1))-1]
  reason = urban ? {
   s1:'Câu đầu nêu thông điệp chính của cả đoạn (cây xanh giảm nóng) → chọn Main (ý chính).|The first sentence gives the central point → choose Main.',
   s2:'Cành cây tạo bóng mát, giải thích vì sao đường mát hơn → chọn Support (ý hỗ trợ).|Branches provide shade, explaining why streets stay cooler → choose Support.',
   s3:'Trạm xe buýt dưới tán cây là trường hợp cụ thể → chọn Example (ví dụ).|A bus stop under a tree is a concrete case → choose Example.'
  }[id] : {
   Main:'Main là ý bao quát thông điệp chính của bài.|Main identifies the central point of the passage.',
   Support:'Support là lý do hoặc chi tiết giải thích cho ý chính.|Support gives a reason or detail behind the central idea.',
   Example:'Example là trường hợp cụ thể minh họa cho ý đã nêu.|Example shows a specific instance of an idea.'
  }[value]
 } else if (target.id === 'connector') {
  value = connections[2]
  reason = 'Menu này chọn quan hệ giữa 2 ý. Khi ý sau là kết quả của ý trước, chọn “so” (vì vậy).|This menu describes how two ideas connect. When the second follows from the first, choose “so”.'
 }
 if (!value || !reason) return
 const demo = document.createElement('button')
 demo.id = 'example'
 demo.textContent = t('Làm mẫu|Show example')
 demo.onclick = () => {
  target.value = value
  target.dispatchEvent(new Event('change',{bubbles:true}))
  target.scrollIntoView({block:'center'})
 }
 $('#coach p').innerHTML = t(reason)+`<span class="worked"><b>${id||t('Từ nối|Connector')}</b> <samp>${safe(value)}</samp></span>`+
  (id ? t('Lựa chọn hiện cạnh câu. Bấm Check để đối chiếu nhãn.|Your choice appears beside the sentence. Click Check to compare labels.') : t('Ô viết bên dưới dùng để nối hai ý thành một câu.|The box below is for joining both ideas in one sentence.'))
 $('#coach .tools').prepend(demo)
}
