// Local Phase C simulation. A deadline is absolute even when the user leaves the page.
const swt = {p:trees,view:'picker',a:null,topic:'',level:'',message:'',key:true}
const swtKey = 'englishFloating.swt.demo.v1'
let swtAttempts = [], saveTimeout, swtInterval = null

try {
 const stored = JSON.parse(sessionStorage.getItem(swtKey) || '[]')
 if (Array.isArray(stored)) swtAttempts = stored.filter(a=>passages.some(p=>p.id===a.pid)&&
  ['Guided','Timed'].includes(a.mode)&&typeof a.text==='string'&&typeof a.started==='number')
} catch {}
for (const a of swtAttempts) pte.seen[a.pid] = new Date(a.started).toLocaleString()

function stopSwtClock(){
 if (swtInterval !== null) {
  clearInterval(swtInterval)
  swtInterval = null
 }
}
function hasActiveTimedSwt(){
 return swtAttempts.some(a=>a.mode==='Timed' && !a.submitted)
}
function syncSwtClock(){
 if (hasActiveTimedSwt()) {
  if (swtInterval === null) swtInterval = setInterval(swtClock, 250)
 } else {
  stopSwtClock()
 }
}
function saveSwt(){
 clearTimeout(saveTimeout)
 try {
  sessionStorage.setItem(swtKey,JSON.stringify(swtAttempts.filter(a=>!a.pid.startsWith('ai-'))))
  return true
 } catch { return false }
}
window.addEventListener('pagehide',()=>{ saveSwt(); stopSwtClock() })

const attemptsFor = p => swtAttempts.filter(a=>a.pid===p.id)
const draftSwt = (mode,p=swt.p) => attemptsFor(p).findLast(a=>a.mode===mode&&!a.submitted)
const lastSwt = p => attemptsFor(p).filter(a=>a.submitted).sort((a,b)=>b.submitted-a.submitted)[0]
const swtStatus = p => {
 if (!attemptsFor(p).length) return ''
 return attemptsFor(p).some(a=>!a.submitted)||historyFor(p).some(a=>!a.checked)?'In progress':'Submitted'
}
const prior = a => swtAttempts.find(prev=>prev.id===a.parent)

function recoverSwt(sync=true){
 let changed = false
 for (const a of swtAttempts) {
  if (a.mode==='Timed' && !a.submitted && a.deadline <= Date.now()) {
   a.expired = true
   a.submitted = a.deadline
   changed = true
  }
 }
 if (changed) saveSwt()
 if (sync) syncSwtClock()
 return changed
}
// Restore elapsed deadlines on load. Only the active SWT lesson needs a ticking display.
recoverSwt(false)

function pickSwt(p){
 saveSwt()
 Object.assign(swt,{view:p?'picker':'list',p:p||swt.p,a:null,message:'',consent:false,fail:false})
}
function enterSwt(){
 recoverSwt()
 if (swt.a?.submitted) swt.view = 'result'
}
function showSwt(a){
 Object.assign(swt,{a,view:a.submitted?'result':'work',short:false,saved:false,consent:false,fail:false,message:''})
 syncSwtClock()
 render()
}
function startSwt(mode,parent){
 const existing = draftSwt(mode)
 if (existing) return showSwt(existing)
 const started = Date.now()
 const a = {id:started+'-'+swtAttempts.length,pid:swt.p.id,mode,started,text:'',parent:parent?.id}
 if (mode === 'Timed') a.deadline = started + 600000
 swtAttempts.push(a)
 pte.seen[a.pid] = new Date(started).toLocaleString()
 saveSwt()
 showSwt(a)
}
function submitSwt(){
 const a = swt.a
 if (!a || swt.view !== 'work') return
 recoverSwt()
 a.submitted ??= Date.now()
 saveSwt()
 syncSwtClock()
 finishLesson()
 showSwt(a)
 $('#referenceText').scrollIntoView({block:'center'})
}
function swtShot(){
 if (swt.view === 'list') return 'SwtList'
 if (swt.view === 'picker') return 'Swt'
 if (swt.view === 'work') return swt.a.mode
 return prior(swt.a) ? 'Rewrite' : 'Result'
}
function formCheck(value){
 const text = value.trimEnd().replace(/["'”’)\]]+$/u,'')
 const tokens = /(?:[a-z]\.){2,}|(?:Dr|Mr|Mrs|Ms|Prof|etc)\.|\d+\.\d+|[\p{L}\p{N}]+(?:['’-][\p{L}\p{N}]+)*|[.!?]+/giu
 let words = 0, count = 0, start = true, terminal = false, review = false
 for (const m of text.matchAll(tokens)) {
  const token = m[0], end = m.index + token.length
  if (/^[.!?]/.test(token)) { start = true; terminal = end===text.length; continue }
  words++
  if (start) count++
  start = false
  terminal = token.endsWith('.') && end === text.length
  if (terminal || (/^(?:[a-z]\.){2,}$/i.test(token)&&/^\s*\p{Lu}/u.test(text.slice(end)))) review = true
 }
 const valid = words>=5 && words<=75 && count===1 && terminal
 return {words,count,valid,message:[
  words<5||words>75?'Use 5–75 words.':'',
  count!==1||!terminal?'Write one sentence with final punctuation.':'',
  review?'Check punctuation around abbreviations.':'',
  valid?'Form matches the local checks. Grammar is not assessed here.':''
 ].filter(Boolean).join(' ')}
}
function swtTime(a){
 const s = Math.max(0,Math.ceil((a.deadline-Date.now())/1000))
 return [Math.floor(s/60),s%60].map(n=>String(n).padStart(2,'0')).join(':')
}
function updateCounter(){
 const a = swt.a
 const form = formCheck(a.text)
 const timed = a.mode==='Timed' && !a.submitted
 $('#counter').textContent = timed ? swtTime(a)+'　·　'+form.words+' words' : form.words+' words　·　'+form.count+' sentence(s)'
 $('#formMessage').textContent = timed ? '' : form.message
 const importButton = $('[data-swt=import]')
 if (importButton) importButton.disabled = !!a.text.trim()
}
function swtClock(){
 const changed = recoverSwt()
 if (watching || index !== IDX.swt) return
 if (swt.view==='work' && swt.a.submitted) return submitSwt()
 if (changed) render()
 if (swt.view==='work' && swt.a.mode==='Timed') updateCounter()
}
const sb = (id,text,primary=false,disabled=false)=>`<button class="${primary?'primary':''}" data-swt="${id}" ${disabled?'disabled':''}>${text}</button>`
function swtPicker(p){
 const last = lastSwt(p)
 return `<div>${safe(p.topic)}　/　${p.level}　/　${wordCount(p)} words　/　${pte.seen[p.id]||attemptsFor(p).length?'Previously opened':'Unseen'}</div>
 <p>Guided　·　Use notes and Foundation work at your own pace.</p>
 ${sb('Guided',(draftSwt('Guided')?'Resume':'Start')+' Guided',true)}
 <p>Timed　·　10 minutes, no hints. The clock continues if you leave. When time runs out your last draft is submitted automatically.</p>
 ${sb('Timed',(draftSwt('Timed')?'Resume':'Start')+' Timed',true)}
 ${last?`<p>${last.mode.toLowerCase()} · ${new Date(last.submitted).toLocaleString()}</p>${sb('last','Last attempt')}`:''}`
}
function swtEditor(p,a){
 const active = !a.submitted, guided = active && a.mode === 'Guided'
 const combined = latest(p,4)?.text?.trim()
 const notes = [pte.notes[p.id],latest(p,2)?.text].filter(Boolean).join('\n')
 const passage = guided && swt.short ? sentences(p).filter((_,i)=>roles(p)[i]!=='Example').join(' ') : p.text
 return `<div class="passageText">${safe(passage)}</div>
 ${guided?`<label><input id="shorten" type="checkbox" ${swt.short?'checked':''}>Show key sentences only</label>
 <div class="feedback">${safe(notes)}</div>
 ${combined?sb('import','Use Combine draft',false,!!a.text.trim()):''}`:''}
 <div id="counter" class="meta"></div>
 <textarea aria-label="Your summary" id="summaryText" rows="4" ${active?'':'readonly'}>${safe(a.text)}</textarea>
 <div id="formMessage" class="warning"></div>
 ${active?`<div class="inline">${sb('submit','Submit',true)}${sb('save','Save draft')}</div>
 ${guided?'':`<div class="demoOptions">${t('Chỉ trong mô phỏng|Simulation only')}
 ${sb('fast',t('Tua đến 00:01|Jump to 00:01'))}${sb('expire',t('Hết giờ|Expire timer'))}</div>`}`:swtResult(p,a)}`
}
function swtResult(p,a){
 const previous = prior(a)
 const model = p.model || 'Library discussion groups help residents assess evidence, especially when reading materials are provided in advance.'
 const source = sourceIdeas(p).map(i=>i.id+'　'+sentences(p)[Number(i.id.slice(1))-1])
 const available = swt.key && !!a.text.trim()
 return `<div id="referenceText" class="feedback">${a.expired?'Time expired. Your last draft was submitted.\n':''}Sample summary\n${safe(model)}\n\nSource ideas\n${safe(source.join('\n'))}</div>
 ${previous?`<div class="comparison">${card('Previous','<p>'+safe(previous.text)+'</p>')}${card('Rewrite','<p>'+safe(a.text)+'</p>')}</div>`:''}
 <div class="demoOptions"><label><input id="sampleKey" type="checkbox" ${swt.key?'checked':''}>${t('Khóa giả lập|Simulated key')} · ${provider}</label>
 <small>${t('Ví dụ ngoại tuyến. Guide không gửi dữ liệu. Trong app, AI Review chỉ gửi bài đọc, ý nguồn và câu trả lời cho nhà cung cấp đã chọn.|Offline example. This guide sends nothing. The app sends only the passage, source ideas and answer to the selected provider.')}</small></div>
 ${!swt.key?'<small>Compare with the sample offline. Configure a key in Settings → AI for optional feedback.</small>':''}
 ${available?`<label><input type="checkbox" id="consent" ${swt.consent?'checked':''}>Try experimental AI feedback for this answer</label>`:''}
 <div class="inline">${sb('review','AI Review',true,!available||!swt.consent)}${sb('retry','Retry',false,!!draftSwt(a.mode))}${sb('unseen','Unseen passage')}</div>
 ${available?`<label><input id="failReview" type="checkbox" ${swt.fail?'checked':''}>${t('Mô phỏng lỗi AI một lần|Simulate one AI error')}</label>`:''}
 ${a.review?sampleReview(a,previous,model):''}`
}
function swtView(){
 const {view,p,a} = swt
 if (view === 'list') return `<div class="pte">${pteLibrary(swt,true)}</div>`
 return `<div class="pte swt"><div class="inline"><b class="meta grow">SUMMARIZE WRITTEN TEXT</b>${sb('back','Back to passages')}</div>
 <h2>${safe(p.title)}${a?'　/　'+a.mode:''}</h2>Write one complete sentence of 5–75 words.
 <div class="pane">${view==='picker'?swtPicker(p):swtEditor(p,a)}
 <div class="warning" role="status" id="swtNotice">${t(swt.message)}</div></div>
 <small>${t('Guide lưu bài SWT mẫu của đề có sẵn trong phiên tab nếu trình duyệt cho phép. App lưu tại|This guide keeps built-in passage attempts in this tab session when available. The app stores data in')} <code>%LocalAppData%/EnglishFloating/Pte/v1</code>.</small></div>`
}
function sampleReview(a,previous,model){
 const examples = [
  ['partial','covered','Ý chính đã có nhưng cần nêu rõ tác động.','Câu viết lại nêu đủ ý chính.'],
  ['covered','covered','Đã nêu một ý hỗ trợ.','Ý hỗ trợ vẫn được giữ.'],
  ['missing','covered','Thiếu điều kiện hoặc giới hạn.','Đã bổ sung ý trước đây còn thiếu.']
 ]
 const rewrite = !!previous
 const lines = sourceIdeas(swt.p).map((idea,i)=>{
  const [before,after,first,second] = examples[i]
  return idea.id+' · '+(rewrite&&previous.review&&before!==after?before+' → ':'')+(rewrite?after:before)+'\n'+(rewrite?second:first)
 })
 return `<div class="pane" id="analysisSample"><b>${t('Ví dụ AI Review · phản hồi cố định, không đánh giá bài bạn vừa nhập|AI Review example · fixed feedback, not an evaluation of your text')}</b>
 <div class="feedback">${safe(lines.join('\n\n'))}</div>
 <small>covered · đủ ý　 partial · một phần　 missing · thiếu ý　 contradicted · trái nghĩa với nguồn</small>
 <b>Grammar</b><p>${t('Kiểm tra chủ ngữ và động từ trong từng mệnh đề.|Check the subject and verb in each clause.')}</p>
 <b>Vocabulary</b><p>${safe(swt.p.phrases.join(' · '))}</p>
 <b>Suggested rewrite</b><p>${safe(model)}</p>
 <small>${t('Chưa hiệu chuẩn với nhà cung cấp thật. Không phải điểm Pearson.|Not calibrated with real providers. No Pearson score.')}</small></div>`
}
function swtCoach(){
 const {p,view,a} = swt
 let hint
 if (view === 'list') hint = 'Chọn thẻ đề. Bài đọc chỉ xuất hiện khi bắt đầu. Topic Library đưa bạn về chế độ đọc.|Choose a passage card. The text appears only when you start. Topic Library returns to reading mode.'
 else if (view === 'picker') hint = 'Chọn Guided để dùng ghi chú hoặc Timed để làm bài 10 phút. Bản nháp hai chế độ độc lập. Last attempt mở bài nộp gần nhất.|Choose Guided with notes or Timed for ten minutes. Drafts are independent. Last attempt opens the latest submission.'
 else if (view === 'work') {
  if (a.mode === 'Timed') hint = 'Đồng hồ chạy cả khi rời trang. Thử Save draft → Back to passages → chọn lại đề → Resume Timed. Tua đến 00:01 để xem tự nộp kể cả bài trống.|The clock keeps running off-page. Try Save draft → Back to passages → reopen → Resume Timed. Jump to 00:01 to see automatic submission.'
  else if (a.parent && p.id === 'urban-trees') hint = 'Thử viết lại rồi Submit để so sánh hai lượt. “Urban trees cool streets by providing shade, although young trees need regular watering in dry weather.”|Submit a rewrite to compare both attempts.'
  else if (!swt.short && !a.text) hint = 'Bật Show key sentences only để ẩn ví dụ. Ghi chú từ thư viện và Foundation sẽ hiện nếu có.|Enable Show key sentences only to hide examples. Library and Foundation notes appear when available.'
  else if (!a.text && latest(p,4)?.text?.trim()) hint = 'Dùng Use Combine draft khi ô còn trống. Chỉnh thành một câu rồi Submit.|Select Use Combine draft while the editor is empty. Refine the sentence and Submit.'
  else hint = 'Viết 1 câu hoàn chỉnh 5–75 từ có dấu kết (bộ đếm không chấm ngữ pháp). Submit khóa bài để đối chiếu.|Write one complete sentence of 5–75 words with final punctuation. Submit locks your attempt for review.'
 } else hint = 'Tự so sánh với ý nguồn. AI Review chỉ là ví dụ tùy chọn. Retry viết lại cùng chế độ. Unseen passage mở đề chưa gặp cùng chủ đề.|Compare your answer with the source ideas. AI Review is an optional example. Retry keeps the same mode. Unseen passage opens a fresh text.'
 $('#coach').innerHTML = `<div><b>SWT · ${t({list:'Chọn đề|Passages',picker:'Chọn chế độ|Choose mode',work:a?.mode,result:'Đối chiếu|Review'}[view])}</b><p>${t(hint)}</p>
 ${view==='picker'?`<small>${t('Lối vào|Entry points')}　<a href="#${IDX.roadmap+1}">Roadmap → Stage 6</a>　<a href="#${IDX.pteLibrary+1}">Topic Library</a>　<a href="#${IDX.foundation+1}" data-combine>Foundation Skills → Combine</a></small>`:''}</div>`
 if (a) updateCounter()
}
function swtTarget(){
 const {p,a,view} = swt
 const button = id => $('[data-swt="'+id+'"]')
 if (view === 'list') return $('[data-pte="'+p.id+'"]') || $('.passage') || $('[data-pte=clear]')
 if (view === 'picker') return button(draftSwt('Timed')?'Timed':draftSwt('Guided')?'Guided':lastSwt(p)?'last':swt.unseen?'Timed':'Guided')
 if (view === 'work') {
  if (a.mode==='Guided' && !a.text && !a.parent) {
   if (!swt.short) return $('#shorten').parentElement
   if (button('import')) return button('import')
  }
  if (a.mode==='Timed' && swt.saved) return button('fast')
  return a.text.trim() ? button('submit') : $('#summaryText')
 }
 if (swt.consent && !a.review) return button('review')
 if (swt.key && a.text.trim() && !a.review) return $('#consent').parentElement
 return button(a.parent||a.mode==='Timed'||draftSwt(a.mode)?'unseen':'retry')
}
function updateSwtGuidance(){
 swtCoach()
 markTarget()
}
function showNotice(message){
 swt.message = message
 $('#swtNotice').textContent = t(message)
}
function saveDraftNow(){
 swt.saved = true
 showNotice(saveSwt()?'Saved on this device.':'Chỉ giữ trong bộ nhớ tab.|Saved in tab memory only.')
 updateSwtGuidance()
}
function swtAction(id){
 const {a,p} = swt
 if (id === 'library' || id === 'reader') {
  const from = index===IDX.retell ? rl : index===IDX.foundation ? foundation : pte
  swt.topic = from.topic || ''
  swt.level = from.level || ''
  if (index === IDX.roadmap) swt.topic = swt.level = ''
  pickSwt(id==='reader' ? (index===IDX.foundation?foundation.p:pte.read) : null)
  swt.unseen = false
  location.hash = IDX.swt + 1
  return
 }
 if (id === 'libraryHome') {
  pte.view = 'library'
  pte.topic = swt.topic
  pte.level = swt.level
  location.hash = IDX.pteLibrary + 1
  return
 }
 if (id === 'back') pickSwt(null)
 else if (id === 'Guided' || id === 'Timed') return startSwt(id)
 else if (id === 'last') return showSwt(lastSwt(p))
 else if (id === 'submit') return submitSwt()
 else if (id === 'save') return saveDraftNow()
 else if (id === 'import') {
  if (!a.text.trim()) a.text = latest(p,4)?.text || ''
  saveSwt()
 } else if (id === 'fast' || id === 'expire') {
  a.deadline = Math.min(a.deadline,Date.now()+(id==='fast'?1000:0))
  saveSwt()
  swtClock()
  return
 } else if (id === 'retry') return startSwt(a.mode,a)
 else if (id === 'unseen') {
  const next = libraryItems().find(item=>item.topic===p.topic&&!pte.seen[item.id]&&!attemptsFor(item).length&&!historyFor(item).length)
  if (!next) return showNotice('No unseen passages in this topic. Go back and choose another topic.')
  pickSwt(next)
  swt.unseen = true
 } else if (id === 'review' && swt.consent && swt.key && a.text.trim()) {
  if (swt.fail) {
   swt.fail = false
   $('#failReview').checked = false
   return showNotice('Review unavailable. Your answer is saved. Try AI Review again.')
  }
  a.review = true
  swt.message = ''
  saveSwt()
 }
 render()
 if (id === 'review') $('#analysisSample')?.scrollIntoView({block:'center'})
}
document.addEventListener('click',e=>{
 if (e.target.closest('[data-combine]')) {
  pendingPassage = swt.p
  pendingCombine = true
  return
 }
 const button = e.target.closest('button')
 if (!button) return
 if (button.dataset.swt) return swtAction(button.dataset.swt)
 if (index !== IDX.swt || !button.dataset.pte) return
 const id = button.dataset.pte
 if (id === 'clear') swt.level = swt.topic = ''
 else if (id === 'help') {
  pte.help = true
  return swtAction('libraryHome')
 } else {
  const p = libraryItems().find(item=>item.id===id)
  if (!p) return
  pickSwt(p)
  swt.unseen = false
 }
 render()
})
document.addEventListener('change',e=>{
 const el = e.target
 if (index !== IDX.swt) return
 if (el.dataset.pte) swt[el.dataset.pte] = el.value
 else if (el.id === 'shorten') swt.short = el.checked
 else if (el.id === 'sampleKey') { swt.key = el.checked; swt.consent = false }
 else if (el.id === 'consent') swt.consent = el.checked
 else if (el.id === 'failReview') { swt.fail = el.checked; return }
 else return
 render()
})
document.addEventListener('input',e=>{
 if (e.target.id !== 'summaryText' || swt.view !== 'work') return
 if (swt.a.deadline <= Date.now()) return submitSwt()
 swt.a.text = e.target.value
 swt.saved = false
 showNotice('')
 clearTimeout(saveTimeout)
 saveTimeout = setTimeout(()=>{ if (index===IDX.swt && swt.view==='work') saveDraftNow() },500)
 updateSwtGuidance()
})
