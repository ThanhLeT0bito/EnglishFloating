// Offline exercise attempts are isolated from the Windows store and live in this tab.
const foundationWork = new Map()
const trees = passages.find(p=>p.id==='urban-trees')
const instructions = [
 'Label the main idea, supporting points and examples.',
 'Recall key phrases. Separate them with commas or line breaks.',
 'Capture the main idea and supporting points in short notes.',
 'Rewrite the main sentence in your own words. Keep its meaning.',
 'Join the ideas into one sentence. Choose a link that fits their relationship.'
]
const connections = ['Choose a connection','Cause · because','Result · so','Contrast · although','Addition · and']
const reflections = ['Meaning preserved','Clear subject','Ideas connected']
let foundation, pendingPassage, saveTimer, revision = 0
let pendingCombine = false
const historyFor = p => foundationWork.get(p) || []
function latest(p,mode){ return historyFor(p).findLast(a=>a.mode===mode) }
function foundationCount(p){ return instructions.filter((_,i)=>latest(p,i)?.checked).length }
function foundationStatus(p){ return historyFor(p).length ? 'Foundation '+foundationCount(p)+'/5' : '' }
function resume(p){
 const attempts = instructions.map((_,i)=>latest(p,i))
 const draft = attempts.filter(a=>a&&!a.checked).sort((a,b)=>b.updated-a.updated)[0]
 const missing = attempts.indexOf(undefined)
 return draft?.mode ?? (missing < 0 ? 4 : missing)
}
function launchFoundation(p){
 pendingPassage = p
 location.hash = IDX.foundation + 1
}
function enterFoundation(){
 const p = pendingPassage || trees
 const auto = !!pendingPassage
 pendingPassage = null
 foundation = {p,view:'reader',message:'',restored:false}
 pte.seen[p.id] = new Date().toLocaleString()
 if (auto) present(pendingCombine ? 4 : resume(p))
 pendingCombine = false
}
function resetFoundation(){
 clearTimeout(saveTimer)
 foundationWork.delete(foundation.p)
 foundation = {p:foundation.p,view:'reader',message:'',restored:false}
}
function foundationShot(){
 return foundation.view==='reader'?'Reader':foundation.view==='library'?'Pte':'Foundation'+step
}
function sourceIdeas(p){
 if (!p.ai) return p.ideas
 return [0,1,4].map((n,i)=>({id:'s'+(n+1),meaning:p.sentences[n][1],aliases:[p.phrases[i]]}))
}
function sentences(p){ return p.ai ? p.sentences.map(s=>s[1]) : p.text.split(/(?<=\.)\s+/) }
function roles(p){ return p.ai ? p.sentences.map(s=>s[0]) : p.roles }
function ideaOrder(p){
 const source = sourceIdeas(p).map(i=>i.id)
 const labels = latest(p,0)?.labels || {}
 const chosen = source.filter(id=>['Main','Support'].includes(labels[id]))
 return chosen.length >= 2 ? chosen : source
}
function present(mode,retry=false){
 const f = foundation
 const saved = latest(f.p,mode)
 f.view = 'practice'
 step = mode
 f.current = (!retry&&saved) ? structuredClone(saved) : {
  mode,labels:{},text:'',order:mode===4?ideaOrder(f.p):[],connector:0,checks:[],checked:false,
  id:++revision,retryOf:saved?.id
 }
 f.restored = !!saved && !retry
 f.dirty = false
 f.selected = 0
 f.show = mode === 2
 f.moved = false
 f.notice = ''
 f.justSaved = false
}
function editFoundation(){
 clearTimeout(saveTimer)
 foundation.dirty = true
 foundation.notice = ''
 foundation.justSaved = false
 $('#notice').textContent = ''
 saveTimer = setTimeout(()=>flushFoundation(),500)
}
function flushFoundation(force=false){
 clearTimeout(saveTimer)
 const f = foundation
 if (!f || f.view!=='practice' || (!force&&!f.dirty)) return true
 if (f.fail) {
  f.fail = false
  f.notice = 'Could not save. Your work is still here. Check storage and try again.'
  if ($('#failSave')) $('#failSave').checked = false
  if ($('#notice')) $('#notice').textContent = f.notice
  return false
 }
 const attempts = historyFor(f.p)
 const a = f.current
 a.updated = ++revision
 const pos = attempts.findIndex(row=>row.id===a.id)
 if (pos < 0) attempts.push(structuredClone(a))
 else attempts[pos] = structuredClone(a)
 foundationWork.set(f.p,attempts)
 f.dirty = false
 f.notice = 'Saved on this device.'
 if ($('#notice')) $('#notice').textContent = f.notice
 return true
}
function matchesAlias(text,alias){
 const normalize = s => s.replace(/[\s\p{P}]+/gu,' ').trim().toLowerCase()
 return (' '+normalize(text)+' ').includes(' '+normalize(alias)+' ')
}
function describe(p,a){
 const ideas = sourceIdeas(p)
 if (a.mode === 0) {
  const corrections = roles(p).flatMap((r,i)=>a.labels['s'+(i+1)]===r?[]:['s'+(i+1)+' → '+r])
  const missing = ideas.filter(i=>!['Main','Support'].includes(a.labels[i.id])).map(i=>i.id)
  return ['Labels matched: '+(roles(p).length-corrections.length)+'/'+roles(p).length,
   missing.length?'Missing ideas: '+missing.join(', '):'',
   corrections.length?'Review labels: '+corrections.join(' · '):''].filter(Boolean).join('\n')
 }
 const relevant = a.mode===3 ? ideas.filter(i=>roles(p)[Number(i.id.slice(1))-1]==='Main') : ideas
 const hits = relevant.filter(i=>i.aliases.some(s=>matchesAlias(a.text,s)))
 const lines = ['Keyword matches: '+hits.length+'/'+relevant.length+' ideas. Other wording can be valid.',
  ...relevant.map(i=>(hits.includes(i)?'✓ ':'– ')+i.id+'  '+i.aliases.join(' / ')+' · '+i.meaning)]
 if (a.mode !== 1) lines.push('','Sample summary of the full passage',p.model||'Library discussion groups can help residents assess evidence and understand complex topics, especially when readers receive materials in advance.')
 return lines.join('\n')
}
const fb = (id,text,primary=false,disabled=false)=>`<button data-f="${id}" class="${primary?'primary':''}" ${disabled?'disabled':''}>${text}</button>`
function labelRows(p,a){
 return sentences(p).map((line,i)=>{
  const id = 's'+(i+1)
  return `<label class="labelRow"><select data-label="${id}" ${a.checked?'disabled':''}>${['—','Main','Support','Example'].map(r=>`<option ${a.labels[id]===r?'selected':''}>${r}</option>`).join('')}</select><span>${id}　${safe(line)}</span></label>`
 }).join('')
}
function orderPanel(p,a){
 const ideas = sourceIdeas(p)
 const selected = foundation.selected
 const previous = [2,3].map((m,i)=>latest(p,m)?.text?'<div>'+['Your notes','Your paraphrase'][i]+' · '+safe(latest(p,m).text)+'</div>':'').join('')
 return `<div class="previousWork">${previous}</div><h5>Arrange your ideas</h5>
 ${a.order.map((id,i)=>`<label><input type="radio" name="order" value="${i}" ${selected===i?'checked':''}>${i+1}. ${safe(ideas.find(x=>x.id===id).meaning)}</label>`).join('')}
 <div class="inline">${fb('up','Move up',false,a.checked||!selected)}${fb('down','Move down',false,a.checked||selected===a.order.length-1)}
 <select id="connector" aria-label="Relationship and connector" ${a.checked?'disabled':''}>${connections.map((c,i)=>`<option ${a.connector===i?'selected':''}>${c}</option>`).join('')}</select></div>`
}
function foundationView(){
 const f = foundation, p = f.p, a = f.current
 if (f.view === 'reader') return `<div class="pte"><div class="warning">${f.message}</div>${pteReader(p,false)}</div>`
 if (f.view === 'library') return `<div class="pte">${pteLibrary(f)}</div>`
 const show = step===1 || step===2
 const source = step===3 ? sentences(p)[roles(p).indexOf('Main')] : p.text
 return `<div class="pte foundation"><div class="inline"><div class="meta grow">${safe(p.title)}　/　Foundation Skills　·　${foundationCount(p)}/5 checked</div>${fb('leave','Back to passage')}</div>
 <div class="inline">${lessons[IDX.foundation][3].map((r,i)=>fb('mode'+i,(latest(p,i)?.checked?'✓':i+1)+'　'+r[1],step===i)).join('')}</div>
 <div class="pane"><b>${instructions[step]}</b>
 ${show?`<label><input type="checkbox" id="showText" ${f.show?'checked':''}>Show passage</label>`:''}
 ${(show&&f.show)||step===3?'<div class="sourceText">'+safe(source)+'</div>':''}
 ${step===4?orderPanel(p,a):''}
 ${step===0?labelRows(p,a):`<textarea id="response" aria-label="${instructions[step]}" rows="4" ${a.checked?'readonly':''}>${safe(a.text)}</textarea>`}
 <div id="notice" role="status" class="warning">${f.notice}</div>
 <div class="inline">${a.checked?fb('retry','Try again',true):fb('check','Check',true)}
 ${fb('continue',step===4?(a.checked?'Finish':'Save and exit'):a.checked?'Next':'Skip for now')}
 ${a.checked?'':fb('save','Save draft')}</div>
 ${a.checked?'<div class="feedback">'+safe(describe(p,a))+'</div>':''}
 ${a.checked&&step>=2?`<h5>Self-review · your own assessment</h5><div class="inline">${reflections.map((label,i)=>`<label><input type="checkbox" data-reflect="${i}" ${a.checks.includes(i)?'checked':''}>${label}</label>`).join('')}</div>`:''}</div>
 <details><summary>${t('Lưu và khôi phục bài|Saving and resuming')}</summary><p>${t('App tự lưu sau khoảng 500 ms và khi chuyển bước. Khi mở lại, app ưu tiên nháp sửa gần nhất, rồi bước chưa làm, cuối cùng là Combine. Try again tạo lượt mới cho bước hiện tại. Mô phỏng chỉ giữ bài đến khi tải lại trang.|The app autosaves after about 500 ms and on step changes. Reopening prioritises the latest draft, then the first unattempted step, then Combine. Try again creates a new attempt only for this step. The simulation keeps work until page reload.')}</p>
 <code>%LocalAppData%/EnglishFloating/Pte/v1/attempts</code>
 <label><input type="checkbox" id="failSave" ${f.fail?'checked':''}>${t('Mô phỏng một lần lưu lỗi|Simulate one failed save')}</label></details></div>`
}

// Suggestions adapt to direct step changes, a resumed draft and a retry.
function foundationTarget(){
 const f = foundation, a = f.current
 const control = id => $('[data-f="'+id+'"]')
 if (f.view === 'reader') return $(foundationCount(f.p)===5?'[data-pte=return]':'[data-pte=startFoundation]')
 if (f.view === 'library') return $('.passage') || $('[data-pte=clear]')
 if (a.checked) {
  if (step >= 2 && !a.checks.length) return $('[data-reflect]').parentElement
  return control('continue')
 }
 if (step === 0) {
  const empty = ['s1','s2','s3'].find(id=>!a.labels[id])
  return empty ? $('[data-label="'+empty+'"]') : control('check')
 }
 if (step === 2 && f.justSaved) return control('leave')
 if (step === 4 && !a.connector && !a.text.trim()) {
  if (!f.moved) return control(f.selected?'up':'down')
  return $('#connector')
 }
 if (!a.text.trim()) return $('#response')
 if (step === 2 && !f.restored) return control('save')
 return control('check')
}
function foundationCoach(){
 const f = foundation, p = f.p, a = f.current
 const count = foundationCount(p)
 const sample = p.id === 'urban-trees'
 let hint = lessons[IDX.foundation][3][step][2]
 if (f.view === 'library') {
  hint = count===5 ? 'Đã Check đủ năm bước. Mở lại bài để xem kết quả hoặc làm lại từng bước. Practice SWT mở bài tóm tắt.|All five steps checked. Reopen the passage to review or retry a step. Practice SWT opens the summary exercise.' : 'Chọn bài để xem lại tiến độ. Check đủ năm bước để hiện Foundation 5/5.|Select a passage to resume. Check all five steps for Foundation 5/5.'
 } else if (f.view === 'reader') {
  hint = count===5 ? 'Chọn Back to library để xem Foundation 5/5. Try again chỉ đặt lại bước vừa chọn.|Choose Back to library to see Foundation 5/5. Try again resets only the selected step.' :
   foundationStatus(p) ? 'Mở lại Foundation Skills. App ưu tiên nháp sửa gần nhất, sau đó đến bước chưa làm, cuối cùng là Combine.|Reopen Foundation Skills. The latest draft takes priority, followed by the first untouched step, then Combine.' :
   'Trong bài đọc, chọn Foundation Skills bên cạnh Save notes. My notes và Notes của Foundation lưu riêng. Không cần API key, mic hay Internet.|In the reader, select Foundation Skills beside Save notes. My notes and Foundation Notes are separate. No API key, microphone or internet is needed.'
 } else if (a.checked) {
  if (step === 0) hint = sample&&a.labels.s3==='Support'&&!a.labels.s6 ? 's3 là ví dụ, s6 là ý hỗ trợ về tưới nước. Try again để thử lại riêng bước này hoặc Next để tiếp tục.|s3 is an example. s6 supports the point about watering. Try again retries this step only, or select Next.' : 'Đối chiếu nhãn và ý còn thiếu. Try again tạo lượt mới chỉ cho bước này, Next đi tiếp.|Review corrections and missing ideas. Try again starts a fresh attempt for this step alone. Next moves on.'
  else if (step === 1) hint = 'Bật Show passage để đối chiếu. App bỏ qua hoa thường, dấu câu và khoảng trắng. Từ đồng nghĩa có thể không khớp dù đúng nghĩa.|Toggle Show passage to compare. Matching ignores case, punctuation and whitespace. Synonyms may be valid even if unmatched.'
  else hint = 'Mẫu tóm tắt cả bài. Tự đánh giá nghĩa, chủ ngữ và liên kết ý (không ảnh hưởng kết quả khớp từ). Chọn '+(step===4?'Finish':'Next')+' khi xong.|The sample summarises the whole passage. Assess meaning, subject and connections. Choose '+(step===4?'Finish':'Next')+' when ready.'
 } else if (step === 0 && sample) hint = 'Ba câu đầu đã có nhãn. Bấm Check để so sánh với bài mẫu. Các câu chưa chọn sẽ hiện là còn thiếu.|The first three sentences now have labels. Check compares your choices to the sample.'
 else if (step === 1) hint = sample ? 'Nhập “summer heat / provide shade” rồi Check. Thử nhớ trước khi bật Show passage.|Enter “summer heat / provide shade” and Check. Try recalling before enabling Show passage.' : hint
 else if (step === 2) hint = f.justSaved ? 'Chọn Back to passage rồi mở lại Foundation Skills để kiểm tra bản nháp.|Select Back to passage and reopen Foundation Skills to verify the draft.' : f.restored ? 'Kiểm tra nháp vừa khôi phục rồi chọn Check để xem các ý nguồn và Self-review.|Review your restored draft and select Check for source ideas and Self-review.' : sample ? 'Thử tắt Show passage. Nhập “trees ↓ heat / shade / young trees need water”, rồi chọn Save draft.|Try turning off Show passage. Enter “trees ↓ heat / shade / young trees need water”, then Save draft.' : 'Ghi chú ngắn rồi Save draft. Ghi chú ở đây độc lập với My notes.|Write brief notes and Save draft.'
 else if (step === 3 && sample) hint = 'Thử “Trees help keep busy city streets cool in summer.” Check chỉ xét cụm từ của câu chính.|Try “Trees help keep busy city streets cool in summer.” Check looks only at phrases from the main sentence.'
 else if (step === 4) hint = !a.connector&&!a.text ? 'Chọn ý, dùng Move up hoặc Move down, rồi chọn từ nối phù hợp.|Select an idea, Move up or Move down, then choose a connector.' : sample ? 'Với Result · so, thử “Trees provide shade, so city streets stay cooler.” Chọn Check rồi tự đối chiếu.|For Result · so, try “Trees provide shade, so city streets stay cooler.” Check and review.' : hint
 $('#coach').innerHTML = `<div><b>Foundation ${count}/5　·　${f.view==='practice'?lessons[IDX.foundation][3][step][1]:safe(p.title)}</b><p>${t(hint)}</p></div>`
}
function refreshFoundationGuide(){
 if (index !== IDX.foundation) return
 foundationCoach()
 markTarget()
}
function foundationAction(id){
 const f = foundation, a = f.current
 if (id === 'check') {
  if (step===0 ? !Object.keys(a.labels).length : !a.text.trim()) {
   $('#notice').textContent = 'Add your response first, or skip this step.'
   return
  }
  a.checked = true
  if (!flushFoundation(true)) { a.checked = false; return }
  f.notice = ''
  if (foundationCount(f.p) === 5) finishLesson()
 } else if (id === 'save') {
  if (!flushFoundation(true)) return
  f.justSaved = true
 } else if (id === 'up' || id === 'down') {
  const j = f.selected + (id==='up' ? -1 : 1)
  const order = a.order
  ;[order[f.selected],order[j]] = [order[j],order[f.selected]]
  f.selected = j
  f.moved = true
  editFoundation()
 } else {
  if (!flushFoundation()) return
  if (id === 'leave' || (id === 'continue' && step === 4)) {
   f.view = 'reader'
   f.message = ''
  } else if (id === 'retry') {
   present(step,true)
   f.dirty = true
   flushFoundation()
  } else if (id === 'continue') present(step+1)
  else if (id.startsWith('mode')) present(Number(id.slice(4)))
 }
 render()
 if (id === 'check') $('.feedback').scrollIntoView({block:'nearest'})
}
document.addEventListener('click',e=>{
 if (index !== IDX.foundation) return
 const b = e.target.closest('button')
 if (!b) return
 if (b.dataset.f) return foundationAction(b.dataset.f)
 const id = b.dataset.pte
 if (!id) return
 if (id === 'startFoundation') present(resume(foundation.p))
 else if (id === 'return') {
  foundation.view = 'library'
  foundation.topic = foundation.p.topic
  foundation.level = foundation.p.level
 } else if (id === 'saveNotes') foundation.message = 'Notes saved on this device.'
 else if (id === 'clear') foundation.topic = foundation.level = ''
 else if (id === 'create' || id === 'help') {
  pte.view = 'library'
  pte.help = id === 'help'
  if (id === 'create') {
   pte.view = 'generator'
   pte.subject = pte.topic || 'Education'
   pte.difficulty = pte.level || 'B1'
   pte.key = true
  }
  location.hash = IDX.pteLibrary + 1
  return
 } else {
  const p = libraryItems().find(item=>item.id===id)
  if (!p) return
  foundation = {p,view:'reader',message:''}
  pte.seen[p.id] = new Date().toLocaleString()
 }
 render()
})
document.addEventListener('input',e=>{
 if (index !== IDX.foundation || e.target.id !== 'response') return
 foundation.current.text = e.target.value
 editFoundation()
 refreshFoundationGuide()
})
document.addEventListener('change',e=>{
 if (index !== IDX.foundation) return
 const el = e.target, f = foundation, a = f.current
 if (el.dataset.pte) { f[el.dataset.pte] = el.value; render(); return }
 if (el.id === 'failSave') { f.fail = el.checked; return }
 if (el.id === 'showText') { f.show = el.checked; render(); return }
 if (el.name === 'order') { f.selected = Number(el.value); render(); return }
 if (el.dataset.label) {
  if (!el.selectedIndex) delete a.labels[el.dataset.label]
  else a.labels[el.dataset.label] = el.value
 } else if (el.id === 'connector') a.connector = el.selectedIndex
 else if (el.dataset.reflect !== undefined) {
  a.checks = Array.from(document.querySelectorAll('[data-reflect]:checked'),x=>Number(x.dataset.reflect))
 } else return
 editFoundation()
 refreshFoundationGuide()
})
window.addEventListener('pagehide',()=>{ if (index === IDX.foundation) flushFoundation() })
