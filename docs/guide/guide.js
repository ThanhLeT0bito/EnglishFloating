const $ = s => document.querySelector(s)
let lang = 'vi', done = new Set(), step = 0, index = 0
let provider = 'Gemini', sentence = 'Small steps lead to lasting change.'
// Migrate legacy numeric progress indices to stable lesson IDs once.
const legacyIds = ['floating','ai','sentences','display','practice','flashcards','review','roadmap','writing','grammar','liveTranscript','conversation','pteLibrary','foundation','swt','retell','planned']
try {
 lang = localStorage.efLanguage === 'en' ? 'en' : 'vi'
 const raw = JSON.parse(localStorage.efLessons || '[]')
 if (Array.isArray(raw)) {
  for (const item of raw) {
   if (typeof item === 'string' && lessonIds.includes(item)) done.add(item)
   else if (typeof item === 'number' && lessonIds.includes(legacyIds[item])) done.add(legacyIds[item])
  }
  localStorage.efLessons = JSON.stringify([...done])
 }
} catch {}
const isDone = i => done.has(lessonIds[i])
const t = s => s.split('|')[lang === 'vi' ? 0 : 1] ?? s
const groups = {
 [IDX.floating]: 'Bắt đầu|Getting started',
 [IDX.practice]: 'Câu và từ vựng|Sentences and vocabulary',
 [IDX.roadmap]: 'Viết và ngữ pháp|Writing and grammar',
 [IDX.liveTranscript]: 'Giao tiếp|Communication',
 [IDX.pteLibrary]: 'PTE Skills',
 [IDX.phaseOne]: 'Học hằng ngày (Xem trước)|Everyday English (Preview)'
}
const names = [
 'Floating','AI','Sentences','Display','Practice','Flashcards',
 'Roadmap','Writing','PTE Writing','Grammar',
 'Live Transcript','Conversation',
 'Topic Library','Foundation','SWT','Retell Lecture','PTE','Daily Plan',
 'Smart Flashcards','My Mistakes Trainer','English Reflex','Guided Shadowing',
 'Pronunciation','Score history'
]
// 0 = Available on main, 1 = Preview (feature branch), 2 = Planned
const status = i => i === IDX.planned ? 2 : [IDX.phaseOne, IDX.smartFlashcards, IDX.mistakeTrainer, IDX.englishReflex, IDX.guidedShadowing, IDX.shadowingPronunciation, IDX.shadowingHistory].includes(i) ? 1 : 0
const labels = ['Hiện có|Available','Xem trước|Preview','Dự kiến|Planned']
const paths = [
'M3 4h18v13H3z M8 21h8m-4-4v4',
'M10 3Q10 12 2 12Q10 12 10 21Q10 12 18 12Q10 12 10 3M19 3v5m-2.5-2.5h5',
'M8 6h13M8 12h13M8 18h13M3 6h1M3 12h1M3 18h1',
'M3 7h5m4 0h9M3 17h10m4 0h4M8 5h4v4H8zM13 15h4v4h-4z',
'M4 10v4m4-8v12m4-15v18m4-14v10m4-7v4',
'M7 8h14v12H7zM3 16V4h14',
'M3 5l6-2 6 3 6-2v15l-6 2-6-3-6 2zM9 3v15m6-12v15',
'M4 16L17 3l4 4-13 13-5 1zM14 6l4 4',
'M6 3h9l4 4v14H6zM15 3v4h4M9 12h6M9 16h6M9 8h3',
'M12 6Q8 3 2 5v14q6-2 10 1 4-3 10-1V5q-6-2-10 1v14',
'M3 4h18v16H3zM7 9h10M7 14h6',
'M4 4h16v13H9l-5 4zM8 10h8',
'M3 5v15M8 5v15m5-16 7 15',
'M2 8l10-5 10 5-10 5zM3 13l9 5 9-5M3 17l9 5 9-5',
'M5 3h14v18H5zM9 8h6M9 12h6M9 16h3',
'M12 2a3 3 0 013 3v7a3 3 0 01-6 0V5a3 3 0 013-3M5 10v2a7 7 0 0014 0v-2M12 19v3',
'M2 15v-3a10 10 0 0120 0v3M2 13h5v7H2zM17 13h5v7h-5z',
'M4 5h16v16H4z M8 3v4m8-4v4M4 10h16M8 15l3 3 5-5',
'M3 15V4h15M7 8h14v12H7zM11 14l2 2 4-4',
'M4 4h16v16H4zM8 9h8M8 14l2 2 5-5',
'M3 4h18v13H9l-5 4v-4H3zM8 9h8M8 12h5',
'M3 10v4m4-8v12m5-15v18m5-14v10m4-7v4',
'M3 12h3l3-8 5 16 3-8h4M18 4h3v3',
'M3 12a9 9 0 1 0 3-7L3 8m0-5v5h5M12 7v5l4 2'
]
const icon = d => '<svg aria-hidden="true" viewBox="0 0 24 24"><path d="'+d+'"/></svg>'
let opening = false

function render(){
 $('#scene .tourCard audio')?.pause()
 $('#scene > .tourCard')?.remove()
 const home = index === -1
 const keyPage = home && /^#api-keys(?:-|$)/.test(location.hash)
 const keyName = Object.keys(services).find(n => location.hash === '#api-keys-'+n) || 'Gemini'
 $('#keysNav').textContent = t('Lấy API key|Get API keys')
 if (keyPage) $('#keysNav').setAttribute('aria-current','page')
 else $('#keysNav').removeAttribute('aria-current')
 for (const el of document.querySelectorAll('main > *')) el.hidden = home !== (el.id === 'welcome')
 $('#home').textContent = t('Bắt đầu tại đây|Start here')
 if (home && !keyPage) $('#home').setAttribute('aria-current','page')
 else $('#home').removeAttribute('aria-current')
 const typingNotes = index === IDX.retell && document.activeElement?.id === 'rlNotes'
 const caret = typingNotes ? [$('#rlNotes').selectionStart, $('#rlNotes').selectionEnd] : null
 document.documentElement.lang = lang
 $('#brand').textContent = t('Hướng dẫn tương tác|Interactive guide')
 $('#menu').ariaLabel = t('Mục lục|Contents')
 for (const b of document.querySelectorAll('#langs button')) b.ariaPressed = b.lang === lang
 $('#progress').innerHTML = t('Tiến độ học|Guide progress')+' <b>'+done.size+' / '+lessons.length+'</b><progress max="'+lessons.length+'" value="'+done.size+'"></progress>'
 $('nav').innerHTML = lessons.map(([title],i)=>
  (groups[i] ? '<h3>'+t(groups[i])+'</h3>' : '')+
  '<a href="#'+(i+1)+'" '+(index===i?'aria-current="page"':'')+'>'+icon(paths[i])+t(title)+(isDone(i)?' ✓':'')+
  (status(i)?'<i class="s'+status(i)+'" title="'+t(labels[status(i)])+'"></i>':'')+'</a>').join('')
 if (home) { if (keyPage) renderKeys(keyName); else renderStart(); return }
 const [title,subtitle,file,steps,result] = lessons[index]
 const complete = step === steps.length
 let [screen,action,hint,exercise] = steps[step] || [result]
 if (!watching && index === IDX.pteLibrary && !complete) hint = libraryHint(hint)
 $('#heading').innerHTML = '<div class="row"><h1>'+t(title)+'</h1><small class="badge s'+status(index)+'">'+t(labels[status(index)])+'</small></div>'+([IDX.pteLibrary,IDX.swt,IDX.retell].includes(index)?'<p>'+t(subtitle)+'</p>':'')
 $('#sim').textContent = t('Mô phỏng|Simulation')+'   /   '+names[index]
 $('#reset').title = $('#reset').ariaLabel = t('Làm lại bài này|Restart lesson')
 renderMode()
 if (watching) {
  lessonIntro(false)
  renderTour()
 } else {
 renderSimulator({screen:t(screen),action,exercise,complete})
 if (caret && $('#rlNotes') && !$('#rlNotes').readOnly) {
  $('#rlNotes').focus({preventScroll:true})
  $('#rlNotes').setSelectionRange(...caret)
 }
 const end = index === lessons.length - 1
 $('#coach').innerHTML = '<div><div class="row"><b>'+(complete?t('Đã hoàn thành|Completed'):t('Bước |Step ')+(step+1)+' / '+steps.length)+'</b><div class="dots">'+steps.map((_,n)=>'<em class="'+(n<=step?'on':'')+'"></em>').join('')+'</div></div><p>'+
  (complete?t('Bạn có thể làm lại hoặc chuyển sang bài khác.|Repeat this lesson or explore another one.'):t(hint))+'</p>'+
  '</div>'+
  (step?'<button id="back">← '+t('Quay lại|Back')+'</button>':'')
 if (index === IDX.foundation) foundationCoach()
 if (index === IDX.swt) swtCoach()
 if (index === IDX.retell) retellCoach()
 lessonIntro(complete)
 markTarget()
 $('footer').innerHTML = '<button id="previous" '+(index?'':'disabled')+'>← '+t('Bài trước|Previous lesson')+'</button><span>'+t('Bài |Lesson ')+(index+1)+' / '+lessons.length+'</span><button id="next">'+(end?t('Về đầu|Start over'):complete||isDone(index)?t('Bài tiếp|Next lesson'):t('Bỏ qua bài|Skip lesson'))+' →</button>'
 if (complete && index === IDX.flashcards) $('#next').textContent = t('Chọn mục tiêu|Choose a goal')+' →'
 }
 $('main > details > summary').textContent = t('Giới hạn mô phỏng và nguồn|Simulation limits and sources')
 const root = '../../src/PteFloatingSentence.Windows/'
 const offline = new URLSearchParams(location.search).has('offline')
 const link = (url,label) => offline ? label : '<a href="'+url+'">'+label+'</a>'
 $('#source').innerHTML = t('Dữ liệu mẫu. Guide lưu ngôn ngữ, tiến độ và bài SWT mẫu trong phiên trình duyệt nếu được phép. Không ghi âm, không gọi AI thật và không thay đổi app Windows hay macOS. Mốc đối chiếu df17171 (PTE Skills, Hybrid AI và macOS).|Sample data. The guide stores language, progress and demo SWT attempts in this browser when allowed. No microphone recording, live AI calls or changes to the Windows or macOS app. Reference df17171 (PTE Skills, Hybrid AI and macOS).')+'<br>'+
  (index >= IDX.pteLibrary && index <= IDX.retell ?
   'df17171 · RetellPage · SwtPage · FoundationPage · PtePage' :
   status(index) === 2 ? link('../specs/2026-12-15-pte-skills-roadmap.md','PTE roadmap')+' · '+link('../plans/2026-12-15-pte-library-foundation-swt.md','Plan A–C') :
   [file,'SettingsWindow',...({[IDX.sentences]:['SentencePhrasingReviewWindow'],[IDX.flashcards]:['FloatingFlashcardWindow'],[IDX.writing]:['FloatingWritingPanel'],[IDX.pteWriting]:['PteReviewPanel']}[index]||[])].map(f=>link(root+f+'.xaml',f)+' '+link(root+f+'.xaml.cs','C#')).join(' · '))
}

function finishLesson(){
 done.add(lessonIds[index])
 try { localStorage.efLessons = JSON.stringify([...done]) } catch {}
}

let comparisonDraft = '', dailyReturnStep = 0, reflexReturnStep = 1, shadowReturnStep = 0
function advance(target){
 if (index === IDX.ai && step === 0) provider = target?.dataset?.provider || target?.textContent || provider
 if (index === IDX.sentences && step === 1) {
  if (!$('#answer').value.trim()) {
   $('#error').textContent = t('Chọn Làm mẫu để dùng câu có sẵn hoặc tự viết một câu.|Choose Fill example to use the sample, or write a sentence.')
   return
  }
  sentence = $('#answer').value.trim()
 }
 const ex = lessons[index][3][step]?.[3]
 if (index === IDX.englishReflex && !ex?.open) comparisonDraft = ''
 if (ex?.open) {
  comparisonDraft = $('#answer').value.trim()
  if (!comparisonDraft && !ex.spoken) {
   $('#error').textContent = t('Viết một câu hoặc bấm Làm mẫu.|Write a sentence or choose Fill example.')
   return
  }
 }
 if (ex?.answer) {
  const clean = v => v.trim().toLowerCase().replace(/[.!?]$/,'')
  if (index === IDX.pteWriting) {
   const words = $('#answer').value.trim().split(/\s+/).filter(Boolean).length
   if (words < 10) {
    $('#error').textContent = t('Hãy gõ ít nhất 10 từ hoặc bấm nút Làm mẫu ở thanh hướng dẫn phía trên để điền đoạn văn mẫu.|Write at least 10 words or click Fill example in the guide bar above.')
    return
   }
  } else if (clean($('#answer').value) !== clean(ex.answer)) {
   $('#error').textContent = t('Bài mô phỏng dùng đáp án mẫu. Bạn có thể chọn Thay bằng mẫu để xem kết quả.|This demo uses a fixed answer. Choose Use example instead to see the result.')
   return
  }
 }
 if (++step === lessons[index][3].length) {
  finishLesson()
 }
 render()
 const focusTarget = $('.spot input, .spot textarea') || $('.spot')
 if (focusTarget) focusTarget.focus({preventScroll:true})
 else $('.success,.openApp')?.scrollIntoView({block:'center'})
}

function navigate(mode=watching){
 if (!watching && index === IDX.foundation) flushFoundation()
 if (!watching && index === IDX.swt) { saveSwt(); stopSwtClock() }
 if (!watching && index === IDX.retell) suspendRetell()
 const previous = index
 index = lessons[Number(location.hash.slice(1)) - 1] ? Number(location.hash.slice(1)) - 1 : -1
 const voicePages = [IDX.shadowingPronunciation, IDX.shadowingHistory]
 const shadowPages = [IDX.guidedShadowing, ...voicePages]
 if (previous === IDX.phaseOne && !watching && index === IDX.englishReflex) dailyReturnStep = step
 else if (previous !== IDX.englishReflex && !shadowPages.includes(previous)) dailyReturnStep = 0
 if (previous === IDX.guidedShadowing && !watching && voicePages.includes(index)) shadowReturnStep = step
 else if (!voicePages.includes(previous)) shadowReturnStep = 0
 const enteringShadow = previous === IDX.englishReflex && !watching && index === IDX.guidedShadowing && reflexSteps[step]?.[3].polite
 const returning = previous === IDX.guidedShadowing && index === IDX.englishReflex && !mode
 if (enteringShadow) reflexReturnStep = step
 else if (!shadowPages.includes(previous)) reflexReturnStep = 1
 if (!enteringShadow && !returning && !(shadowPages.includes(previous) && shadowPages.includes(index))) comparisonDraft = ''
 watching=mode
 step = 0
 if (returning) step = reflexReturnStep
 if (!mode && index === IDX.phaseOne && previous === IDX.englishReflex) step = dailyReturnStep
 if (!mode && index === IDX.guidedShadowing && voicePages.includes(previous)) step = shadowReturnStep
 if (index === IDX.display) resetDemo()
 if (!watching && index === IDX.pteLibrary) step = pte.resume
 if (!watching && index === IDX.foundation) enterFoundation()
 if (!watching && index === IDX.swt) enterSwt()
 opening = true
 render()
 opening = false
 if (index < 0) $('#sidebar').scrollTop = 0
 else $('nav [aria-current]')?.scrollIntoView({block:'nearest'})
 window.scrollTo(0,0)
}

window.onhashchange = () => navigate(index < 0 ? true : watching)
document.onclick = e => {
 const b = e.target.closest('button,a')
 if (!b) return
 if (b.tagName==='A') starterTour=b.hasAttribute('data-starter')
 if (b.id === 'compare') return $('#viewer').showModal()
 if (b.id === 'menu') return document.body.classList.toggle('open')
 document.body.classList.remove('open')
 if (b.id==='watch' || b.id==='try') {
  if (watching !== (b.id==='watch')) navigate(b.id==='watch')
  return
 }
 if (b.dataset.preview && b.dataset.preview !== 'Deepgram') provider = b.dataset.preview
 if (b.lang) {
  const draft = $('#answer')?.value
  lang = b.lang
  try { localStorage.efLanguage = lang } catch {}
  opening = true
  render()
  opening = false
  if ($('#answer') && draft !== undefined) $('#answer').value = draft
  if (!watching && index >= 0) markTarget()
 }
 if (watching && index>=0 && b.id!=='previous') return tourClick(b)
 if (b.hasAttribute('data-action')) advance(b)
 if (b.hasAttribute('data-wrong')) $('#error').textContent = t('Chưa đúng rồi — đọc lại gợi ý ở thanh màu xanh phía trên rồi thử lại nhé.|Not quite — read the green hint bar above and try again.')
 if (b.id === 'reset') { resetDemo(); step = 0; render() }
 if (b.id === 'back') {
  if (index === IDX.pteLibrary) return pteBack()
  if (index === IDX.englishReflex) comparisonDraft = ''
  step--
  if (index === IDX.display && step === 0) prefs.flash = false
  if (index === IDX.display && step === 2) prefs.pen = 0
  if (index === IDX.display && step === 1) delayPicked = false
  render()
 }
 if (b.id === 'next') location.hash = $('.continue')?.hash || (index === lessons.length - 1 ? 'start' : index + 2)
 if (b.id === 'previous') location.hash = index
}
document.onkeydown = e => {
 if (e.key === 'Escape') document.body.classList.remove('open')
 if (watching) return
 if (e.key === 'Enter' && !e.isComposing && e.target.id === 'answer' && e.target.tagName !== 'TEXTAREA') {
  e.preventDefault()
  if (!e.repeat) advance()
 }
 if (e.target === document.body && e.code === 'Space' && $('.flip[data-action]') && !e.repeat) { e.preventDefault(); advance() }
}
navigate()
