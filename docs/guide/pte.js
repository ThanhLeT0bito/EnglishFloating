// The walkthrough and practice use the same note and offline AI example.
const treeNote = 'trees → shade → less heat\nyoung trees → need regular watering in dry periods'
const demoPassage = {topic:'Education',level:'B1',title:'Library discussion groups'}
let pte
const pteHistory = []
function resetPte(){
 pte = {resume:0,view:'library',topic:'',level:'',read:null,notes:{},seen:{},extra:[],
  subject:'',difficulty:'B1',key:false,fail:false,preview:null,message:'',help:false}
 pteHistory.length = 0
}
resetPte()
const safe = value => String(value).replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;')
const levels = ['B1','B2','C1']
const pteButton = (id,text,primary=false)=>`<button data-pte="${id}" class="${primary?'primary':''}">${text}</button>`
function pteSelect(id,label,options,all='',filters=pte){
 return `<select aria-label="${label}" data-pte="${id}">${(all?['',...options]:options).map(v=>
  `<option value="${safe(v)}" ${v===filters[id]?'selected':''}>${safe(v||all)}</option>`).join('')}</select>`
}
const wordCount = p => p.text.trim().split(/\s+/).length
const libraryItems = () => [...passages,...pte.extra].sort((a,b)=>a.topic.localeCompare(b.topic)||a.title.localeCompare(b.title))

function pteLibrary(filters=pte,picker=false){
 const items = libraryItems()
 const filtered = items.filter(p=>(!filters.topic||p.topic===filters.topic)&&(!filters.level||p.level===filters.level))
 const seen = filtered.filter(p=>pte.seen[p.id]).length
 const topics = [...new Set(items.map(p=>p.topic))]
 return `<div class="inline">
 ${pteSelect('topic','Topic',topics,'All topics',filters)}${pteSelect('level','Level',levels,'All levels',filters)}
 ${pteButton('clear','Clear filters')}${picker===true?'<button data-swt="libraryHome">Topic Library</button>':'<button data-swt="library" class="primary">Practice SWT</button>'}
 ${picker==='retell'?'<button data-rl="home">Topic Library</button>':'<button data-rl="list" class="primary">Retell Lecture</button>'}
 ${picker?'':pteButton('create','+ AI passage',true)}${pteButton('help','Guide · EN / VI')}</div>
 <small>${picker==='retell'&&filtered.length?'Retell Lecture　·　Choose a title to listen　·　'+(filtered.length-seen)+' unseen':picker&&filtered.length?'Summarize Written Text　·　Choose a passage　·　'+filtered.filter(p=>lastSwt(p)).length+'/'+filtered.length+' submitted':filtered.length?seen+' of '+filtered.length+' seen　·　Foundation practice on '+filtered.filter(p=>foundationCount(p)>0).length+' passages':'No passages found. Try clearing the filters.'}</small>
 ${filtered.map(p=>{
  const date = pte.seen[p.id]
  return `<button class="passage" data-pte="${p.id}"><span>${safe(p.title)}　·　${swtStatus(p)||foundationStatus(p)||(date?'Seen':'New')}<br>
  ${p.ai?'AI　·　':''}${safe(p.topic)}　/　${p.level}　/　${wordCount(p)} words${date?'　/　'+date:''}</span></button>`
 }).join('')}`
}

function samplePassage(){
 const sentences = [
  ['Main','Local libraries can help residents understand complex topics by running small discussion groups that meet every week.'],
  ['Support','A librarian first selects two short articles that present different views and asks participants to identify the evidence behind each claim.'],
  ['Example','For example, one group might compare a newspaper report with a survey carried out by students from a nearby college.'],
  ['Example','During the meeting, each person explains one finding in plain language and invites questions from other members of the group.'],
  ['Support','However, these sessions work best when organisers provide reading materials in advance so that less confident readers have time to prepare.'],
  ['Example','Some libraries also offer audio versions of the articles, allowing people to listen on the way to work before joining the discussion.']
 ]
 return {...demoPassage,id:'ai-'+pte.extra.length,ai:true,
  sentences,text:sentences.map(s=>s[1]).join(' '),phrases:['discussion groups','identify the evidence','in advance']}
}

function pteReader(p,preview){
 const key = preview ? `<div class="pteKey">${p.sentences.map(([role,line],i)=>`s${i+1} · ${role}　${line}`).join('<br>')}
 <p>s1 · Groups help residents understand complex topics (discussion groups)<br>
 s2 · Readers evaluate claims (identify the evidence)<br>
 s5 · Readers need preparation time (in advance)</p>
 <b>Model answer</b><br>Library discussion groups can help residents assess evidence and understand complex topics, especially when readers receive materials in advance.</div>
 ${pteButton('savePassage','Save passage',true)}` :
 `<label for="notes">My notes</label><textarea id="notes" rows="4">${safe(pte.notes[p.id]||'')}</textarea>
 <div class="inline">${pteButton('startFoundation','Foundation Skills',true)}<button data-swt="reader" class="primary">Practice SWT</button><button data-rl="reader" class="primary">Retell Lecture</button>${pteButton('saveNotes','Save notes')}${pteButton('return','Back to library')}</div>`
 return `<article class="pane"><div class="meta">${preview?'AI preview　/　':''}${safe(p.topic)}　/　${p.level}　/　${wordCount(p)} words</div>
 <h2>${safe(p.title)}</h2><div class="passageText">${safe(p.text)}</div><div class="phrases">${p.phrases.join('　·　')}</div>${key}</article>`
}

function pteGenerator(){
 return `<div class="pane"><h2>Create an AI passage</h2>
 ${pte.key?t('Trong app Windows, Generate gửi chủ đề và trình độ cho dịch vụ AI đã chọn. Trong guide, nút này chỉ mở bài mẫu.|In Windows, Generate sends the topic and level to your AI provider. Here it only opens a sample.'):t('Trong guide, chọn Bật khóa mẫu để thử Generate. Trong app Windows, cấu hình dịch vụ AI ở Settings → AI.|In this guide, choose Enable sample key to try Generate. In Windows, configure your provider in Settings → AI.')}
 <div class="inline"><input id="subject" aria-label="New topic" maxlength="80" value="${safe(pte.subject)}">
 ${pteSelect('difficulty','New level',levels)}
 <button class="primary" data-pte="generate" ${pte.key?'':'disabled'}>Generate</button>${pteButton('discard','Discard')}</div>
 <div class="demoOptions"><a href="#${IDX.ai+1}">Settings → AI</a>
 ${!pte.key?pteButton('key',t('Bật khóa mẫu|Enable sample key')):`<label><input id="fail" type="checkbox" ${pte.fail?'checked':''}>${t('Mô phỏng lỗi một lần|Simulate one failure')}</label>`}</div>
 <small>${t('Mẫu cố định trong guide · Library discussion groups (Education / B1). Đổi chủ đề hoặc trình độ không thay đổi bài mẫu. Không có yêu cầu nào gửi tới AI.|Fixed guide example · Library discussion groups (Education / B1). Changing the topic or level does not change this sample. No AI request is sent.')}</small></div>
 ${pte.preview?pteReader(pte.preview,true):''}`
}

function pteView(){
 const help = `<details id="pteHelp" ${pte.help?'open':''}><summary>${t('Hướng dẫn Topic Library và nơi lưu dữ liệu|Topic Library guide and storage')}</summary>
 <p>${t('Lọc bài, mở Urban trees và lưu ghi chú. 6 bài đọc có sẵn chạy hoàn toàn ngoại tuyến. Tạo bài AI là tùy chọn. App lưu bài và lịch sử tại|Filter the library, open Urban trees and save notes. Six built-in passages work offline. AI generation is optional. The app stores passages and history in')} <code>%LocalAppData%/EnglishFloating/Pte/v1</code>.
 ${t('Mô phỏng chỉ giữ dữ liệu bài trong tab đến khi tải lại. Mở bài để chọn Foundation Skills, Practice SWT hoặc Retell Lecture.|Demo data lasts until reload. Open a passage for Foundation Skills, Practice SWT or Retell Lecture.')}</p></details>`
 return `<div class="pte">${pte.help?help:''}<div role="status" class="warning">${t(pte.message)}</div>${pte.view==='library'?pteLibrary():pte.view==='reader'?pteReader(pte.read,false):pteGenerator()}${pte.help?'':help}</div>`
}

// Streamlined 7-step flow: topic(0) -> level(1) -> urban-trees(2) -> saveNotes(3) -> return(4) -> create(5) -> savePassage(6)
function goal(){ return lessons[IDX.pteLibrary][3][step]?.[1] }

function libraryHint(hint){
 if (pte.view === 'generator' && !pte.key)
  return 'Trong mô phỏng, bấm Bật khóa mẫu để dùng thử Generate. Không nhập khóa thật. Trong app, hãy cấu hình AI trong Settings → AI.|In the simulation, choose Enable sample key to try Generate. No real key is needed here. In the app, configure AI in Settings → AI.'
 if (pte.view === 'reader' && !['saveNotes','return'].includes(goal()))
  return 'Bấm Back to library để tiếp tục. Bạn có thể đọc lại ghi chú ở My notes.|Select Back to library to continue. You can review your notes in My notes.'
 return hint
}

function pteTarget(){
 let id = goal()
 if (pte.view === 'reader') {
  if (id === 'saveNotes' && pte.read.id === 'urban-trees') return pte.notes[pte.read.id]?.trim() ? $('[data-pte=saveNotes]') : $('#notes')
  id = 'return'
 } else if (pte.view === 'generator') {
  if (!pte.key) id = 'key'
  else if (!pte.preview) return !pte.subject.trim() ? $('#subject') : $('[data-pte=generate]')
  else id = 'savePassage'
 } else {
  if (id === 'urban-trees' && !$('[data-pte=urban-trees]')) id = 'clear'
  if (id === 'level' && pte.topic !== 'Environment') id = 'topic'
  if (id === 'saveNotes' || id === 'return') id = $('[data-pte=urban-trees]') ? 'urban-trees' : 'clear'
  if (id === 'savePassage') id = 'create'
 }
 return document.querySelector('[data-pte="'+id+'"]')
}

function pteBack(){
 const last = pteHistory.pop()
 if (!last) return
 pte = last
 step = pte.resume
 render()
}

function openReading(p){
 pte.read = p
 pte.view = 'reader'
 pte.seen[p.id] = new Date().toLocaleString(lang==='vi'?'vi-VN':'en-US',{dateStyle:'short',timeStyle:'short'})
}

function pteAction(id,value){
 const before = structuredClone(pte)
 let matches = id === goal()
 pte.message = ''
 const item = libraryItems().find(p=>p.id===id)
 if (item) openReading(item)
 else switch(id){
 case 'startFoundation': return launchFoundation(pte.read)
 case 'topic':
 case 'level':
  pte[id] = value
  if (step === 0) matches = matches && value === 'Environment'
  if (step === 1) matches = matches && value === 'B1' && pte.topic === 'Environment'
  break
 case 'clear':
  pte.topic = pte.level = ''; break
 case 'saveNotes':
  if (matches && (!pte.notes[pte.read.id]?.trim() || pte.read.id !== 'urban-trees')) {
   matches = false
   pte.message = 'Mở Urban trees rồi chọn Làm mẫu hoặc viết ghi chú trước khi lưu.|Open Urban trees and choose Fill example or write a note before saving.'
  } else pte.message = 'Đã lưu ghi chú trong mô phỏng đến khi tải lại trang.|Notes saved in this simulation until you reload the page.'
  break
 case 'return':
  if (step === 4) matches = pte.read?.id === 'urban-trees'
  pte.view = 'library'; pte.read = null; break
 case 'create':
  pte.view = 'generator'; pte.subject = pte.topic || 'Education'; pte.difficulty = pte.level || 'B1'
  pte.fail = false
  // Wait for Generate before advancing step 5 -> 6 so the learner sees the AI preview cleanly.
  matches = false
  break
 case 'key': pte.key = true; matches = false; break
 case 'generate':
  if (!pte.key) return
  pte.preview = null
  if (!pte.subject.trim()) { matches = false; pte.message = 'Nhập chủ đề hoặc chọn Làm mẫu.|Enter a topic or choose Fill example.' }
  else if (pte.fail) { matches = false; pte.fail = false; pte.message = 'Lỗi mô phỏng. Bấm Generate để thử lại.|Simulated failure. Choose Generate to retry.' }
  else { pte.preview = samplePassage(); matches = step === 5 }
  break
 case 'discard':
  if (goal() === 'savePassage' && pte.preview) {
   pteHistory.pop()
   pte.resume = --step
  }
  pte.preview = null; pte.view = 'library'; break
 case 'savePassage':
  pte.extra.push(pte.preview)
  pte.topic = pte.level = ''
  openReading(pte.preview)
  pte.preview = null
  break
 case 'help': pte.help = !$('#pteHelp').open; break
 default: return
 }
 if (matches) {
  pteHistory.push(before)
  pte.resume = step + 1
  advance()
 } else render()
 if (id === 'help' && pte.help) $('#pteHelp').scrollIntoView({block:'center'})
}

document.addEventListener('click',e=>{
 const b = e.target.closest('button[data-pte]')
 if (b && index === IDX.pteLibrary) pteAction(b.dataset.pte)
})
document.addEventListener('change',e=>{
 const el = e.target
 if (el.id === 'fail') pte.fail = el.checked
 if (index !== IDX.pteLibrary) return
 if (el.dataset.pte === 'difficulty') pte.difficulty = el.value
 else if (el.matches('select[data-pte]')) pteAction(el.dataset.pte,el.value)
})
document.addEventListener('input',e=>{
 if (e.target.id === 'notes') pte.notes[index===IDX.foundation?foundation.p.id:pte.read.id] = e.target.value
 else if (e.target.id === 'subject') pte.subject = e.target.value
 else return
 markTarget()
})
