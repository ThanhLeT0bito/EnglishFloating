// Keep the Windows labels in the mock window so learners can locate each control.
const subtitles = [
 '',
 'Choose the AI provider and manage API keys',
 'Manage study lists and sentence practice order',
 'Configure floating sentence and flashcard overlay preferences',
 'Practice sentences with masked hidden words',
 'Study sentence vocabulary and custom decks',
 'Your writing and grammar path, one stage at a time, with a short session each day',
 'Translate Vietnamese sentences into English and get AI feedback',
 'Write about a situation, get a grammar and tense review, and write it again',
 'Understand the grammar you get wrong, then practice it',
 'Live English captions for meetings — record, then rename or export',
 'Speak English with an AI partner that answers aloud and corrects you',
 'Topic Library   /   Read a passage and capture the key ideas'
]
const settingsGroups = [
 ['SENTENCES & VOCABULARY', IDX.sentences, IDX.practice, IDX.phaseOne, IDX.flashcards],
 ['WRITING & GRAMMAR', IDX.roadmap, IDX.pteLibrary, IDX.writing, IDX.pteWriting, IDX.grammar],
 ['MEETING', IDX.liveTranscript, IDX.conversation],
 ['APP', IDX.display, IDX.ai]
]
const initial = {overlay:true,highlight:true,flash:false,startup:false,voice:0,speed:1,delay:3,pen:0,deck:0}
let prefs = {...initial}
let delayPicked = false
let pteLevel = 'Easy'

function resetDemo(){
 if (index === IDX.foundation) resetFoundation()
 if (index === IDX.swt) pickSwt(swt.p)
 if (index === IDX.retell) resetRetell()
 if (index === IDX.pteLibrary) resetPte()
 if (index === IDX.display) { prefs = {...initial}; delayPicked = false }
 if (index === IDX.ai) provider = 'Gemini'
 if (index === IDX.sentences) sentence = 'Small steps lead to lasting change.'
 if (index === IDX.pteWriting) pteLevel = 'Easy'
}

// Standalone drills live inside existing Settings pages on Windows.
function settingsPage(){
 if ([IDX.englishReflex, IDX.guidedShadowing, IDX.shadowingPronunciation, IDX.shadowingHistory].includes(index)) return IDX.phaseOne
 if (index === IDX.smartFlashcards) return IDX.flashcards
 if (index === IDX.mistakeTrainer) return IDX.writing
 if (index >= IDX.foundation && index <= IDX.planned) return IDX.pteLibrary
 return index
}

function rail(){
 return `<div class="settingsRail"><b>Settings</b><small>PTE Floating Sentence</small>${settingsGroups.map(([group,...ids])=>
  `<h4>${group}</h4>`+ids.map(i=>`<a href="#${i+1}" ${settingsPage()===i?'aria-current="page"':''}>${i===IDX.pteLibrary?'PTE Skills':names[i]}</a>`).join('')
 ).join('')}</div>`
}
function keyLinks(name){
 const [account,keys] = services[name]
 const external = (href,text)=>`<a href="${href}" target="_blank" rel="noopener noreferrer">${text} ↗</a>`
 return `<div class="keyLinks"><a href="#api-keys-${name}">${t('Cách lấy khóa|Key setup')} · ${name}</a>
 ${external(account,t('Đăng ký / Đăng nhập|Sign up / Sign in'))}
 ${external(keys,name==='Deepgram'?'Console → API Keys':t('Tạo API key|Create API key'))}</div>`
}
function keyBox(name){
 return `<div class="keyField"><span>${name} API key</span><div class="mockField">••••••••••••</div>
 <small>${t('Khóa mẫu. Chỉ dán khóa thật vào ứng dụng Windows.|Sample only. Paste real keys only into the Windows app.')}</small></div>`
}
const card = (title,body)=>`<div class="pane"><b>${title}</b>${body}</div>`
const tags = (...items)=>`<div class="tags">${items.map(item=>`<span>${item}</span>`).join('')}</div>`
const actionButton = label=>`<button data-action>${label}</button>`

function displayPage(){
 const check = (key,label)=>`<label><input type="checkbox" data-pref="${key}" ${prefs[key]?'checked':''}>${label}</label>`
 const select = (key,options)=>`<select aria-label="${key}" data-pref="${key}">${options.map((o,i)=>`<option ${prefs[key]===i?'selected':''}>${o}</option>`).join('')}</select>`
 const slider = (key,min,max,tick)=>`<div class="inline"><input aria-label="${key}" type="range" data-pref="${key}" min="${min}" max="${max}" step="${tick}" value="${prefs[key]}"><output>${key==='speed'?prefs.speed.toFixed(2)+'x':prefs.delay+'s'}</output></div>`
 return card('Overlay visibility',`
 <small>Control which study layers float over your desktop during practice.</small>
 <h5>Sentence Overlay</h5>${check('overlay','Show sentence overlay')}${check('highlight','Enable vocabulary highlight & cards')}
 <h5>Flashcard Overlay</h5><div class="inline ${step===0?'callout':''}">${check('flash','Show floating flashcard')}
 <span id="deck">Deck to display: ${select('deck',['Daily','Custom'])}</span></div>
 ${check('startup','Launch EnglishFloating when I sign in to Windows')}
 <small>ⓘ  Hiding both overlays leaves the launcher visible.</small>`)+
 card('Speech Audio (TTS)',`
 <h5>Voice & Accent</h5>${select('voice',['US - Jenny - Female','US - Guy - Male','AU - Natasha - Female - PTE','AU - William - Male - PTE','UK - Sonia - Female','Random (Shuffle voices & accents)'])}
 <h5>Playback Speed</h5>${slider('speed',.8,1.2,.05)}
 <h5>Practice Audio Countdown</h5><div class="inline ${step===1?'callout':''}">${slider('delay',1,5,1)}
 ${step===1?actionButton(t('Xác nhận|Confirm')):''}</div>
 <h5>Pen button on the floating sentence</h5>
 <div class="inline ${step===2?'callout':''}">${['Writing practice','Practice my list'].map((s,i)=>`<label><input type="radio" name="pen" data-pref="pen" value="${i}" ${prefs.pen===i?'checked':''}>${s}</label>`).join('')}</div>
 <h5>Audio Cache</h5><small>Cache size: 0.0 MB / 100 MB</small>`)
}

function floating(screen,action,complete){
 if (complete) return `<a class="openApp" href="#${IDX.sentences+1}">${screen} ↗</a>`
 const next = step===2 ? actionButton('→') : '<button data-next-sentence aria-label="Next sentence">›</button>'
 return `<div class="floating"><div class="inline">
 <button data-prev aria-label="Previous sentence">‹</button>
 <div class="sentence">${step===3?'Practice makes progress.':step===0?screen.replace('<mark>lasting</mark>',actionButton('lasting')):'Small steps lead to lasting change.'}
 <div class="inline">Daily · ${step===3?'2':'1'} / 2 <button data-audio title="Play audio (TTS)">◖))</button><a href="#${IDX.writing+1}" title="Writing practice">✎</a></div></div>${next}</div>
 ${step===1?card('lasting  /ˈlæstɪŋ/',`<div>${screen.split('\n')[1]}</div>${actionButton(action)}`):''}
 <div id="context" ${step===3?'':'hidden'}><a href="#${IDX.practice+1}">Start Practice</a><a href="#${IDX.phaseOne+1}">Daily Plan</a><a href="#${IDX.writing+1}">Start Writing</a>${step===3?actionButton('Settings'):`<a href="#${IDX.sentences+1}">Settings</a>`}<small>Exit</small></div>
 </div>`
}

function pteWritingView(right,complete){
 const meta = {
  Easy: 'Short paragraph · 40–80 words · Focus on grammar & tense',
  Medium: 'Write Email · 80–120 words · 9 min countdown',
  Hard: 'Write Essay · 200–300 words · 20 min countdown · 26 points: Content 6, Structure 6, Linguistic range 6, Form 2, Grammar 2, Vocabulary 2, Spelling 2'
 }
 const tabs = `<div class="inline"><span>Write</span>${step===3?right:'<span>History</span>'}</div>`
 if (complete) {
  return tabs + `<div class="split lists">${card('Saved situations',`<small>All levels · Not passed</small><div class="selected">Team update · Easy<br>Score trend: 55 → 84</div>`)}
  ${card('Team update · Easy',`<small>Repeated mistakes: Past simple verb endings</small>
  <div class="inline"><span>Write again</span><span class="danger">Delete</span></div>
  <div class="feedback">Attempt 2 · Practice score 84/100\n✓ Grammar & tense: 86 · Vocabulary: 82 · Spelling: 90 · Covers the points: 80</div>`)}</div>`
 }
 if (step === 0) {
  return tabs + card('Topics and level',`<small>Pick one or more topics. With none selected, any built-in topic is used.</small>
  ${tags('Working in IT','Work & meetings','Daily life','Travel','Education','Environment')}
  <div class="inline providers">${['Easy','Medium','Hard'].map(l=>`<button role="radio" aria-checked="${pteLevel===l}" data-ptew-level="${l}">${l}</button>`).join('')}${right}</div>
  <small>${meta[pteLevel]}</small>`)
 }
 const situation = card('Situation · Team update ('+pteLevel+')',`
  <small>${meta[pteLevel]}</small>
  <p>Write a short update to your manager explaining what your team finished yesterday and what you will deploy tomorrow.</p>
  <details><summary>Vietnamese translation</summary><p>Viết một cập nhật ngắn gửi quản lý, nêu rõ nhóm bạn đã hoàn thành gì hôm qua và sẽ triển khai gì vào ngày mai.</p></details>
  <div class="inline">${step===1?right:'<span>Tip 1/3</span>'}<label><input type="checkbox">Countdown timer</label></div>
  ${step>=2?'<small>Tip 1: Use Past simple for yesterday (finished, fixed) and Future (will deploy) for tomorrow.</small>':''}`)
 if (step === 1) return tabs + situation
 if (step === 2) {
  return tabs + situation + card('Your writing',`
   <textarea id="answer" rows="4" aria-label="${t('Bài viết của bạn|Your writing')}" placeholder="${t('Viết đoạn tiếng Anh tại đây hoặc bấm Làm mẫu…|Write your English response here or click Fill example…')}"></textarea>
   <div class="inline"><small id="ptewCounter" class="grow">0 / 40–80 words</small>${right}<span>Write again</span></div>`)
 }
 return tabs + card('Practice score 84/100',`
  <small>Clear structure and accurate tense transitions between past and future.</small>
  ${tags('Grammar & tense: 86','Vocabulary: 82','Spelling: 90','Covers the points: 80')}
  <h5>Tense guide</h5>
  <small>✓ Sentences 1–2 · Past simple · Completed actions yesterday<br>✓ Sentence 3 · Future (will) · Planned deployment tomorrow</small>
  <h5>Model answer</h5>
  <p>${updateExample}</p>`)
}

// Text-only snapshots. Neither a live recorder nor an editable credentials form.
function pronunciationView(stage, right){
 const back = `<a href="#${IDX.guidedShadowing+1}">Guided Shadowing</a> <a href="#${IDX.shadowingHistory+1}">Score history</a>`
 if (!stage) return back
 const go = (label,id)=>`<button data-voice="${id}">${label}</button>`
 const setup = go('Azure setup','setup')
 const cancel = id=>go('Cancel',id)
 const remove = go('Delete take','ready')
 const retry = go('Record again','retry')
 const keys = `<a href="#api-keys-Azure">${t('Hướng dẫn thiết lập Azure|Azure setup guide')}</a>`
 let panel = right
 const controls = (...buttons)=>`<div class="inline">${buttons.join('')}</div>`
 const note = message=>`<p>${t(message)}</p>`
 const title = t('Mô phỏng · Không dùng mic hoặc Azure|Simulation · No mic or Azure access')
 switch(stage){
 case 'ready':
  panel = controls(right,`<a href="#api-keys-Azure">Azure setup</a>`)
  break
 case 'recording':
 case 'retry':
  panel = note('Đang thu mẫu · tối đa 20 giây|Simulated recording · 20 seconds maximum') +
   controls(...(stage==='recording' ? [right,cancel('ready')] : [go('Stop','configured'),right]))
  break
 case 'take':
 case 'unconfigured':
 case 'configured':
  panel = note('Bản thu mẫu · 2 giây · Chưa gửi|Sample take · 2 seconds · Not sent') +
   controls(stage==='take'?right:'<button data-local-demo="play">Play mine</button>','<button data-local-demo="retry">Record again</button>',
    stage==='take'?go('Score pronunciation','setup'):right,remove,setup)
  break
 case 'playing':
  panel = note('Đang nghe lại trên máy (mô phỏng)|Local playback (simulation)') + controls(right)
  break
 case 'setup':
  panel = card('Azure setup',`<small>Resource name</small><div class="mockField">my-speech</div>
   <small>Speech key</small><div class="mockField">••••••••••••</div>`+
   note('Chỉ là ví dụ. Nhập khóa thật trong app.|Sample only. Enter real credentials only in the app.')+
   controls(right,go('Clear','unconfigured'),cancel('unconfigured')))
  break
 case 'confirm':
  panel = card('Azure Speech · en-US · my-speech',note('Gửi bản thu hiện tại và câu mẫu đến Azure Speech để chấm phát âm? Có thể tính phí. Mô phỏng này không gửi dữ liệu.|Send the current take and reference text to Azure Speech for scoring? Charges may apply. This simulation sends nothing.')+
   controls(right,cancel('configured')))
  break
 case 'score':
 case 'delete':
  panel = card(t('Điểm mẫu|Sample scores'),'<p>Overall 86/100</p>'+tags('Accuracy 81','Fluency 88','Completeness 100')+
   '<p>Could 92 · you 90 · clarify 61 (retry)</p>'+note('Điểm ước tính để luyện tập, không phải điểm PTE. Accuracy phản ánh độ chính xác, Fluency là độ trôi chảy, Completeness cho biết bạn đã đọc đủ câu đến đâu.|This practice estimate is separate from PTE scores. Accuracy reflects sound precision, Fluency describes the flow of speech, and Completeness indicates how much of the reference you said.'))+
   controls(stage==='score'?right:retry,stage==='score'?remove:right)
  break
 }
 return card(title,'<div class="prompt">Could you clarify</div>'+panel)+controls(stage==='ready'?'':keys,back)
}

function historyView(stage, action, right){
 const back = `<a href="#${IDX.guidedShadowing+1}">Back to Shadowing</a>`
 const controls = (...buttons)=>`<div class="inline">${buttons.join('')}</div>`
 const go = (label,id)=>label===action ? right : `<button data-voice="${id}">${label}</button>`
 const weak = go('Weak words','weak')
 if (!stage) return controls(back)
 if (stage==='start') return card('Guided Shadowing','<div class="prompt">Could you clarify</div>'+controls(right))
 if (stage==='clear') return card('Clear history',t('Xóa mọi điểm Shadowing đã lưu và danh sách từ cần luyện trên máy? Không thể hoàn tác. Bản thu hiện tại và cấu hình Azure vẫn được giữ.|Clear all saved Shadowing scores and weak words on this device? This cannot be undone. The current recording and Azure settings stay unchanged.')+
  controls('<button data-clear-sample>Confirm clear</button>',right))
 if (['recent','older','compare','review'].includes(stage)){
  const older = stage==='older'
  const rows = older ? shadowingSamples.slice(5) : shadowingSamples.slice(0,5)
  const average = shadowingSamples.reduce((sum,row)=>sum+row[2],0)/shadowingSamples.length
  return card('Score history',`${shadowingSamples.length} saved · Average ${average.toFixed(1)}/100`+rows.map(([time,text,total,accuracy,fluency,complete])=>
   `<p><small>${time}</small> · <b>${text}</b><br>Overall ${total}/100 · Accuracy ${accuracy} · Fluency ${fluency} · Completeness ${complete}</p>`).join('')+
   '<small>Last 100 scored takes on this device. No audio saved in history.</small>'+
   controls(weak,older ? right : go('Older','older'),go('Clear history','clear'),back))
 }
 if (stage==='weak') return card('Weak words',
  '<p>clarify · 2 takes · Last error '+shadowingSamples[0][0]+'</p>'+
  controls(right,go('Score history','recent'),back)+
  '<p>'+t('Xếp theo số lượt sai, nếu bằng nhau thì ưu tiên lỗi gần đây. Mỗi từ tính một lần mỗi lượt nếu bị đánh dấu Mispronunciation hoặc có Accuracy dưới 70. Bỏ qua từ thiếu và từ thêm. Nếu có hơn 5 từ, dùng More words và Previous words để chuyển trang.|Words are ranked by number of affected takes, then by most recent mistake. A word counts once per take for Mispronunciation or Accuracy below 70. Omitted and inserted words are excluded. For more than five words, use More words and Previous words to change pages.')+'</p>')
 const listen = label=>label===action ? right : `<button data-shadow>${label}</button>`
 let body = controls(listen('Listen'),listen('Slow 0.8×'),go('Record','recording'))
 if (stage==='recording') body = controls(right,go('Cancel','ready'))
 if (stage==='take') body = controls('<button data-local-demo="play">Play mine</button>','<button data-local-demo="retry">Record again</button>',right,go('Delete take','ready'))
 if (stage==='confirm') body = card('Azure Speech · en-US',t('Gửi bản thu và từ mẫu để chấm? Có thể tính phí.|Send the recording and reference word for scoring? Charges may apply.')+controls(right,go('Cancel','take')))
 if (stage==='score') body = tags('Overall 88','Accuracy 88','Fluency 88','Completeness 100')+controls(weak,right)
 else if (!['recording','confirm'].includes(stage)) body += controls(weak,back)
 return card('Word practice','<div class="prompt">clarify</div>'+body)
}

function renderSimulator({screen,action,exercise,complete}){
 const shot = index===IDX.retell ? retellShot()
  : index===IDX.swt ? swtShot()
  : index===IDX.foundation ? foundationShot()
  : index===IDX.pteLibrary && pte.view==='reader' ? 'Reader'
  : lessons[index][2].replace(/(Page|Window)$/,'')
 const hasShot = status(index) !== 2 && ![IDX.pteWriting, IDX.phaseOne, IDX.smartFlashcards, IDX.mistakeTrainer, IDX.englishReflex, IDX.guidedShadowing, IDX.shadowingPronunciation, IDX.shadowingHistory].includes(index)
 $('#compare').hidden = !hasShot
 $('#compare').textContent = t('Xem ảnh app thật|View app screenshot')
 if (!hasShot) $('#reference').removeAttribute('src')
 else $('#reference').src = 'reference-'+shot+'.png'
 $('#reference').alt = names[index]
 $('#closeRef').ariaLabel = t('Đóng|Close')
 const scene = $('#scene')
 scene.className = index===IDX.floating ? 'desktop' : 'windows'
 const error = '<div id="error" role="alert"></div>'
 if (index === IDX.floating) {
  $('#panel').innerHTML = floating(screen,action,complete)+error
  return
 }
 const lines = screen.split('\n').join('<br>')
 const entry = '<input id="answer" maxlength="160" autocomplete="off" aria-label="'+t('Nhập câu|Enter sentence')+'" placeholder="'+t('Nhập câu trả lời…|Enter your answer…')+'">'
 const wrong = exercise?.other ? `<button data-wrong>${exercise.other}</button>` : ''
 const right = action ? actionButton(action) : ''
 const choices = exercise?.options
  ? exercise.options.map(label=>label===action ? right : `<button data-wrong>${label}</button>`).join('')
  : (index+step)%2 ? wrong+right : right+wrong
 const body = `<div class="prompt">${lines}</div>${exercise?.answer||exercise?.open?entry:''}<div class="inline">${choices}</div>`
 const success = complete ? `<div class="success">✓ ${lines}</div>` : ''
 let content = '', save = '<button data-save>Save changes</button>'
 switch(index){
 case IDX.phaseOne:
  content = complete ? '<div><button data-cancel>New session</button></div>' : card('',body+
   (action==='Resume'?`<details><summary>${t('Nếu quay lại ngày hôm sau|If you return tomorrow')}</summary>
    <p>Starting today replaces this session.</p>${tags('Resume yesterday','Start today')}</details>`:''))
  if (complete || ['5 min','Start','Resume'].includes(action))
   content += `<a class="pane" href="#${IDX.englishReflex+1}">English Reflex</a>`
  break
 case IDX.englishReflex: {
  const back = `<a href="#${IDX.phaseOne+1}">Back to Daily Plan</a>`
  if (complete) {
   content = `<div class="inline"><button data-cancel>Another round</button>${back}</div>
    <small>${t('Guide lặp lại ba ví dụ. App có thêm một bộ ba tình huống.|The guide repeats these examples. The app offers another set of three situations.')}</small>`
  } else if (action === 'Compare') {
   content = card(exercise.header, body + back)
  } else {
   const reply = watching ? exercise.sample : comparisonDraft
   content = card(exercise.header, (reply ? `<div class="selected">Your reply<br>${safe(reply)}</div>` : '') +
    `<div class="prompt">${lines}</div><div class="inline"><button data-reflex-listen>Listen</button>
     <a href="#${IDX.guidedShadowing+1}">Shadowing</a><button data-reflex-retry>Try again</button>${right}${back}</div>`)
  }
  break
 }
 case IDX.shadowingHistory:
  content = historyView(exercise?.stage, action, right)
  break
 case IDX.shadowingPronunciation:
  content = pronunciationView(exercise?.stage, right)
  break
 case IDX.guidedShadowing: {
  const {phrases,polite} = reflexSteps[watching ? 1 : reflexReturnStep][3]
  const full = step >= phrases.length
  const title = full ? 'Guided Shadowing · Full sentence' : 'Guided Shadowing · '+(step+1)+' of '+phrases.length
  const text = full ? (action==='Show text' ? lines : polite) : phrases[step]
  content = card(complete?'':title,`<div class="prompt">${text}</div>
   <div class="inline"><button data-shadow>Listen</button><button data-shadow>Slow 0.8×</button>
   ${complete?'<button data-shadow-hide>Hide text</button>':right}
   ${full?'<button data-cancel>Restart phrases</button>':''}
   <a href="#${IDX.englishReflex+1}">Back to comparison</a></div>
   <div class="inline"><a href="#${IDX.shadowingPronunciation+1}">Record · ${t('Thử ghi âm và chấm điểm mẫu|Try recording and scoring')}</a>
   ${action==='Show text'?'':`<a href="#${IDX.shadowingHistory+1}">Score history</a>`}
   <a href="#api-keys-Azure">Azure setup</a></div>`)
  break
 }
 case IDX.smartFlashcards: {
  if (action==='Save changes') { save=right; content=card('Daily',lines); break }
  const [front,phrase] = screen.split('\n')
  content = complete ? '' : card(step===0?'Decks':'Studying Deck',action==='Flip'
   ? (phrase ? `<small>${front}</small>` : '') +
     `<button class="flip" data-action aria-label="Flip">${phrase||front}<small>Click or press Space to flip</small></button>`
   : body)
  break
 }
 case IDX.mistakeTrainer:
  content = complete ? `<a href="#${IDX.writing+1}">Back to Writing</a>` : card('My mistakes', (action==='Next' && lessons[index][3][step-1][3]?.open
   ? `<div class="selected">${safe(watching?'I agree with my team.':comparisonDraft)}</div>` : '') + body)
  break
 case IDX.ai:{
  const providers = ['Gemini','Groq','Claude']
  const clis = demoCliSets[demoCliIndex]
  const choices = [...providers,...clis,'Hybrid']
  const scan = '<button data-rescan>Rescan CLIs</button> <small>'+t('Mô phỏng máy khác sau mỗi lần bấm.|Each click simulates a different laptop.')+' '+cliSetupExample()+'</small>'
  const hybrid = provider === 'Hybrid'
  const rows = [['Vocabulary Explanation','Groq API'],['Vocabulary Translation','Groq API'],['Vocabulary Grading','Groq API'],['Sentence Splitter','Groq API'],['Sentence Phrasing','Claude API'],['Grammar Lesson','Claude Code CLI'],['Writing Generate','Kiro CLI'],['Writing Check','Claude Code CLI'],['Deep Analysis','Claude Code CLI']]
  const details = hybrid ? '<h5>Balanced · Economy · Subscription First · Quality First · Custom</h5><b>Feature / Provider / Model</b>'+
   rows.map(([f,p])=>p.endsWith(' CLI') && !clis.includes(p) ? '<div>'+f+' · Select provider</div>' : '<div>'+f+' · '+p+' · '+(p==='Groq API'?'openai/gpt-oss-120b':p==='Claude API'?'claude-haiku-5-5':p==='Kiro CLI'?'claude-sonnet-5.5':f==='Deep Analysis'?'opus':'sonnet')+'</div>').join('')+
   '<small>'+t('Đổi một dòng để tạo Custom. Fallback mặc định tắt.|Edit a row in Windows to create Custom. Fallback starts off.')+'</small>' :
   providers.includes(provider) ? 'Add a '+provider+' API key below.' : provider === 'Claude Code CLI' ? 'Claude Code detected. Uses your local Claude login and quota. Sign in with claude auth login.' : t('Đăng nhập CLI trên máy. Kiểm tra hạn mức trước khi dùng.|Sign in to your CLI locally. Check usage limits first.')
  content = card('AI provider',scan+'<h5>Single Provider · Hybrid</h5><div class="inline providers">'+choices.map(p=>'<button role="radio" aria-checked="'+(provider===p)+'" data-provider="'+p+'" '+(step===0?'data-action':'')+'>'+p+'</button>').join('')+'</div>'+details+'<h5>AI Usage · this session</h5>')+
   providers.map((p,i)=>card(i?p+' API key':'Gemini API integration',
    `<small>${['Provide your Google Gemini API key for automated sentence vocabulary lookup and explanations.','Free key from console.groq.com/keys.','Key from platform.claude.com. API usage is billed separately.'][i]}</small>
    <div class="inline">API Key<div class="mockField grow">${step&&provider===p?'••••••••••••':' '}</div><small>${step&&provider===p?'Sample key':'No key configured'}</small><span class="danger">Clear key</span></div>`+keyLinks(p))).join('')+
   `<a href="#${IDX.liveTranscript+1}">Deepgram API key → Live Transcript</a>`
  if (step===1) save = right
  break
 }
 case IDX.sentences:
  content = `<div class="split lists">${card('Study lists',`<small>Organize daily practice</small><div class="selected">${step?'Daily':'My first list'} · ${step===1?'0 sentences':'1 sentence'} ${step===0||step>=3?'· Active':''}</div><div class="bottom">${step===0?right:'+ New study list'}</div>`)}
  ${card('',`<div class="inline"><b class="grow">List editor</b><a class="green" href="#${IDX.practice+1}">▶ Start practice</a>${step===2?right:'<span>Make active</span>'}<span class="danger">Delete list</span></div>
  <div class="inline">List name <div class="mockField grow">${step?'Daily':'My first list'}</div></div>
  <h5>Sentences (in order)</h5>
  <div id="sample">${step?'':'1. Small steps lead to lasting change.'}</div>
  <div class="bottom">${step===1?entry:'<div class="mockField">Type a sentence — or paste many…</div>'}
  <div class="inline">${step===1?right:'+ Add sentence'}<span class="purple">✧ AI phrased</span><span class="purple">✧ AI split</span><span>Update selected</span><span class="danger">Delete selected</span></div></div>`)}</div>`
  if (step===3) save = right
  break
 case IDX.display: content = displayPage(); break
 case IDX.practice:
  content = `<div class="inline">Study list <span class="mockField">Daily　　 ⌄</span> Mode ${step===0?right:'<span class="mockField">Text hints　　 ⌄</span>'}<b class="push">${step>=2?'✓ Sentence completed!':'Sentence 1 of 1'}</b></div>
  <div class="pane practice">Small steps lead to ${step===1?entry:step===0?'_______':'lasting'} change.</div>
  <div class="inline">${step===1||step===2?right:'Check answer'}<span>Skip word</span><span>Show answer</span><span class="push">Previous sentence</span><span>Next sentence</span></div>`
  break
 case IDX.flashcards:
  content = step===0||step===3 ? `<div class="split lists">${card('Decks','<small>Study list and custom flashcards</small><div class="selected">Daily<br>1 card · Study List</div><div class="bottom">+ New Custom Deck</div>')}
  ${card('',`<div class="inline"><b class="grow">Daily</b>${step===0?right:'Start Studying'}<a href="#${IDX.smartFlashcards+1}">Review today</a>${step===3?right:'Check words'}</div>
  <small>1 ready · 0 done · 0 remembered</small>${tags('Meaning in　 English ⌄','Check asks　 Meaning → type the word ⌄')}
  <div class="mockField">Search cards by phrase…</div>${tags('All','Active','Done')}<div class="selected">lasting<br>Continuing for a long time</div>`)}</div>` :
  card(step===4?'Check words':'Studying Deck',complete?'':step===1?'<button class="flip" data-action aria-label="Flip">lasting<small>Click or press Space to flip</small></button>':body)
  break
 case IDX.roadmap:
  content = card('Today · Stage 1 · Simple sentences',step===0?`<div class="inline"><small class="grow">Start your streak today</small>${right}</div>①　Learn: Present simple · lesson + quick check<br>②　Drill: Present simple · 5 sentences<br>③　Apply: Translate · Easy · 8 sentences`:complete?'':body)+
  '<b>Your path</b>'+card('①　Stage 1 · Simple sentences　 Current　 A1–A2','<small>Write short, correct sentences with the verb be, articles and basic prepositions.</small><h5>Exercises</h5>'+tags('Translate · Easy','Dictation · Easy')+'<h5>Grammar</h5>'+tags('Present simple','Articles: a / an / the','Countable and uncountable nouns','Prepositions','Subject–verb agreement'))+
  tags('2 Getting tenses right','3 Linking ideas','4 Academic sentences','5 Flexible expression')+
  card('Stage 6 · Paragraphs & PTE tasks',`<small>Easy paragraph · Medium Write Email · Hard Write Essay</small><div class="inline"><a class="green" href="#${IDX.pteWriting+1}">Open PTE Writing</a><button data-swt="library">Practice SWT</button></div>`)
  break
 case IDX.writing:
  content = card('',`<div class="inline"><b class="grow">⌄　Practice options</b>${step===0?right:''}</div>`+
  (step===0?'<h5>Topics</h5><small>Pick one or more topics. With none selected, sentences mix all built-in topics.</small>'+tags('Working in IT','Traffic & transport','Daily life','Work & meetings','Travel','Health','Education','Shopping','Food & cooking','Family & friends','Environment','Technology','Weather','Housing')+
  '<div class="inline"><div class="mockField">　　　　　　　</div>+ Add topic</div><h5>Level　　　　　　　　 Explain in</h5>'+tags('Easy','Medium','Hard','English','Tiếng Việt')+'<h5>Mode</h5>'+tags('Translate','Dictation','Paraphrase','Combine','EN → VI')+'<p>☑ Retype the corrected sentence<br>☐ Play the corrected sentence after checking</p>':''))+
  (step&&!complete?card('Translate into English',action==='Save to study list'
    ? '<div>Your answer · She walk every day</div><h5>Mistakes</h5>walk → walks<br>day → day.<h5>Suggestions (optional)</h5>every day → daily<h5>Corrected sentence</h5><div class="green">She walks every day.</div><h5>Natural alternative</h5>She walks daily.'+right
    : body):'')+(complete?card('Deep Analysis',t('Bấm sau khi chấm để xem cách diễn đạt B1, B2 và C1. Lượt này dùng thêm AI.|Request B1, B2 and C1 alternatives after checking. This uses an extra AI request.')):'')+`<a class="pane" href="#${IDX.grammar+1}">›　My mistakes → Grammar to review</a><a class="pane" href="#${IDX.mistakeTrainer+1}">Practise mistakes</a>`
  break
 case IDX.pteWriting:
  content = pteWritingView(right,complete)
  break
 case IDX.grammar:
  content = step===0 ? card('Search a grammar topic','<div class="inline"><div class="mockField grow">e.g. hiện tại đơn, passive voice, used to…</div>Learn</div>')+
  card('Your weak grammar','<small>From the mistakes in your Writing & PTE Writing notebook in the last 30 days.</small>')+
  `<b>All topics</b><small>Tenses · Thì</small><div class="inline">${right}${tags('Present continuous','Present perfect','Past simple','Past continuous','Past perfect')}</div><small>Verbs · Động từ</small>${tags('Passive voice','Modal verbs','Gerund and infinitive','Subject–verb agreement','Phrasal verbs')}<small>Sentence structures · Cấu trúc câu</small>${tags('Conditionals','Relative clauses','Reported speech','Questions','Comparatives')}` : card('Present simple',complete?'':body)
  break
 case IDX.liveTranscript:{
  const tool = (n,label)=>step===n?right:'<span>'+label+'</span>'
  content = `<div class="meeting"><div>
   <div class="pane"><div class="inline">${tool(1,'● Record')}<span>Pause</span>${tool(4,'■ Stop & save')}<span>Copy</span><span>A−</span><span>A+</span></div>
   <div class="inline">${tool(2,'Explain selection')}<label><input type="checkbox">Vietnamese subtitles</label>${tool(5,'Summarise')}</div>
   <small>Record captures Windows audio. The microphone starts muted.</small></div>
   <div class="pane transcript">${step>=2?'We need a <mark>lasting solution</mark>.':'Live captions<small>Double-click a word for its meaning or select a phrase to explain it.</small>'}</div>
   ${step===3?card('lasting solution','Giải pháp lâu dài<div class="inline">Listen '+right+' Copy</div>'):''}</div>
   <div class="pane"><b>Recordings</b><div class="history">${step>=5?'Team meeting':''}</div>
   Recording name<div class="mockField"></div>${tags('Rename','Export .txt','Delete')}
   <h5>Audio settings</h5>${keyBox('Deepgram')}<div class="inline">${tool(0,'Save key')} Clear</div>${keyLinks('Deepgram')}
   <small>Windows audio output</small><div class="mockField">Windows default　　 ⌄</div>☐ Also capture microphone</div></div>`
  break
 }
 case IDX.conversation:
  content = `<div class="meeting"><div><div class="pane">Topic　　　　　 Level　　　 Microphone
   ${tags('Ordering coffee ⌄','A2 ⌄','Default ⌄')}
   <div class="inline">${step===0?right:'Start conversation'}${step===3?right:'End'}<label class="push"><input id="showAI" type="checkbox" checked>Show AI text</label></div>
   <small>Pick a topic or choose Custom topic to write your own.</small></div>
   <div class="pane transcript"><div id="chat">${step===0?'Practice a conversation':step===3?'Would you like milk with that?':'What would you like to order?'}</div></div>
   <div class="inline">${step===1?right:'Talk'} Hint <div class="mockField grow">${step===2?'A small coffee, please.':'Type a message…'}</div>${step===2?right:'Send'}</div></div>
   ${card('Conversation history','<div class="history grow">Ordering coffee</div><div class="bottom">Export .txt　 Delete</div>')}</div>`
  break
 case IDX.pteLibrary: content = pteView(); break
 case IDX.foundation: content = foundationView(); break
 case IDX.swt: content = swtView(); break
 case IDX.retell: content = retellView(); break
 default: content = card(t(labels[status(index)])+' · '+names[index],complete?'':body)
 }
 const page = settingsPage()
 const title = page === IDX.pteLibrary ? 'PTE Skills' : names[page]
 const subtitle = page === IDX.phaseOne ? 'Review cards, fix mistakes and practise listening' : subtitles[page]
 $('#panel').innerHTML = `${rail()}<div class="settingsPage"><div class="pageTitle">${title}</div>
 <small>${subtitle}</small>${success}${content}${error}
 <div class="appFooter">${save}<button data-cancel>Cancel</button></div></div>`
 if (index === IDX.sentences && step === 1) $('#answer').value = sentence
 if (index === IDX.sentences && step >= 2) {
  $('#sample').textContent = sentence
  if (complete) $('.success').textContent = '✓ Daily · Active — '+sentence
 }
 const active = $('.settingsRail [aria-current]')
 if (active) active.parentElement.scrollLeft = active.offsetLeft - active.parentElement.offsetLeft - 10
}

document.addEventListener('input',e=>{
 const el = e.target, key = el.dataset.pref
 if (el.id === 'showAI') $('#chat').hidden = !el.checked
 if (el.id === 'answer' && index === IDX.pteWriting && $('#ptewCounter')) {
  const words = el.value.trim().split(/\s+/).filter(Boolean).length
  $('#ptewCounter').textContent = words + ' / 40–80 words'
 }
 if (!key) return
 if (key === 'delay' && step === 1) { delayPicked = true; markTarget() }
 prefs[key] = el.type==='checkbox' ? el.checked : el.tagName==='SELECT' ? el.selectedIndex : Number(el.value)
 if (el.type === 'range') el.nextElementSibling.textContent = key==='speed' ? prefs.speed.toFixed(2)+'x' : prefs.delay+'s'
 if ((key==='flash' && step===0 && prefs.flash) || (key==='pen' && step===2 && prefs.pen===1)) advance()
})
document.addEventListener('contextmenu',e=>{
 if (e.target.closest('.floating')) {
  e.preventDefault()
  $('#context').hidden = false
 }
})
const demoCliSets = [['Claude Code CLI','Kiro CLI'],['Kiro CLI'],[],['Claude Code CLI']]
let demoCliIndex = 0
document.addEventListener('click',e=>{
 const b = e.target.closest('button')
 if (!b) return
 if (b.dataset.localDemo && [IDX.shadowingPronunciation, IDX.shadowingHistory].includes(index)) {
  // Optional playback and retakes before the scripted score return to the same setup state.
  const row = b.parentElement
  row.innerHTML = b.dataset.localDemo==='play'
   ? '<button data-local-done>Stop playback</button>'
   : '<button data-local-done>Stop</button><button data-local-done>Cancel</button>'
  row.querySelector('button').focus()
  return
 }
 if (b.hasAttribute('data-local-done')) { render(); return }
 if (b.hasAttribute('data-clear-sample') && index === IDX.shadowingHistory) {
  $('#panel .settingsPage').innerHTML = card('Score history',t('Đã xóa lịch sử mẫu.|Sample history cleared.')+
   `<div class="inline"><a href="#${IDX.guidedShadowing+1}">Back to Shadowing</a></div>`)
  $('#coach p').textContent = t('Bấm Quay lại để xem lại ví dụ.|Select Back to revisit the example.')
  return
 }
 if (b.dataset.voice && [IDX.shadowingPronunciation, IDX.shadowingHistory].includes(index)) {
  step = lessons[index][3].findIndex(row=>row[3].stage===b.dataset.voice)
  render()
  $('.spot')?.focus()
  return
 }
 if (b.hasAttribute('data-shadow')) {
  $('#error').textContent = b.textContent+' · '+t('Guide chỉ hiện chữ. Trong app, nút này phát mẫu để bạn nhắc lại.|Text-only guide. In the app this plays the model for you to repeat.')
 }
 if (b.hasAttribute('data-shadow-hide')) { step--; render() }
 if (b.hasAttribute('data-reflex-listen')) {
  $('#error').textContent = t('Trong app, Listen đọc câu Polite. Hãy đọc theo mẫu này.|In the app, Listen reads the Polite model. Repeat this sentence aloud.') + ' ' + lessons[index][3][step][3].polite
 }
 if (b.hasAttribute('data-reflex-retry')) {
  comparisonDraft = ''
  step--
  render()
  $('#answer').focus()
 }
 if (b.hasAttribute('data-rescan')) {
  demoCliIndex = (demoCliIndex + 1) % demoCliSets.length
  if (provider.endsWith(' CLI') && !demoCliSets[demoCliIndex].includes(provider)) provider = 'Hybrid'
  render()
  return
 }
 if (b.dataset.provider && !b.hasAttribute('data-action')) {
  provider = b.dataset.provider
  step = 1
  render()
 }
 if (b.dataset.ptewLevel) {
  pteLevel = b.dataset.ptewLevel
  render()
 }
 if (b.hasAttribute('data-save')) $('#error').textContent = t('Đã lưu mẫu trong mô phỏng.|Saved in this simulation.')
 if (b.hasAttribute('data-cancel')) { resetDemo(); step = 0; render() }
 if (b.hasAttribute('data-prev')) { step = step===3 ? 2 : 0; render() }
 if (b.hasAttribute('data-next-sentence')) { step = step===3 ? 0 : 3; render() }
 if (b.hasAttribute('data-audio')) $('#error').textContent = t('Trong app, nút này đọc câu bằng giọng đã chọn ở Display.|In the app this reads the sentence with your Display voice.')
})

// Anchor guidance to the rendered control, including after wrapping and zoom.
function markTarget(){
 if (watching || index < 0) return
 document.querySelectorAll('.spot').forEach(el=>{
  el.classList.remove('spot')
  el.removeAttribute('aria-describedby')
 })
 if (step === lessons[index][3].length) return
 let target = $('[data-action]')
 if (index === IDX.ai && step === 0) target = $('[data-provider][aria-checked=true]')
 if (index === IDX.pteLibrary) target = pteTarget()
 if (index === IDX.foundation) target = foundationTarget()
 if (index === IDX.swt) target = swtTarget()
 if (index === IDX.retell) target = retellTarget()
 if (index === IDX.display) {
  if (step === 0) target = $('[data-pref=flash]').parentElement
  if (step === 1 && !delayPicked) target = $('[data-pref=delay]')
  if (step === 2) target = $('[data-pref=pen][value="1"]').parentElement
 }
 if ($('#answer') && !$('#answer').value.trim()) target = $('#answer')
 showTarget(target)
 if (target) {
  target.classList.add('spot')
  target.setAttribute('aria-describedby','coach')
  if (opening) return
  requestAnimationFrame(()=>{
   if (!target.isConnected || !target.classList.contains('spot') || document.activeElement?.matches('#answer,#notes,#subject,#response,#summaryText,#rlNotes,#rlTranscript,#rlShorthand')) return
   const box = target.getBoundingClientRect()
   if (box.bottom > innerHeight - 30 || box.top < $('header').offsetHeight + $('#coach').offsetHeight + 35)
    target.scrollIntoView({block:'center',inline:'nearest'})
  })
 }
}
document.addEventListener('input',e=>{
 if (e.target.id === 'answer') markTarget()
})
