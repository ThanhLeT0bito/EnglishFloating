const $ = s => document.querySelector(s)
let lang = 'vi', done = new Set(), step = 0, index = 0
let provider = 'Gemini', sentence = 'Small steps lead to lasting change.'
try {
  lang = localStorage.efLanguage === 'en' ? 'en' : 'vi'
  done = new Set(JSON.parse(localStorage.efLessons || '[]'))
} catch {}
const t = s => s.split('|')[lang === 'vi' ? 0 : 1] ?? s
const groups = {0:'Bắt đầu|Getting started',4:'Câu và từ vựng|Sentences and vocabulary',7:'Viết và ngữ pháp|Writing and grammar',10:'Giao tiếp|Communication',12:'PTE Skills'}
const names = ['Floating','AI','Sentences','Display','Practice','Flashcards','Review','Roadmap','Writing','Grammar','Live Transcript','Conversation','Topic Library','Foundation','SWT','PTE']
const status = i => i<=12?0:2
const labels = ['Hiện có|Available','Đang làm|In progress','Dự kiến|Planned']
const paths = [
'M3 4h18v13H3z M8 21h8m-4-4v4',
'M10 3Q10 12 2 12Q10 12 10 21Q10 12 18 12Q10 12 10 3M19 3v5m-2.5-2.5h5',
'M8 6h13M8 12h13M8 18h13M3 6h1M3 12h1M3 18h1',
'M3 7h5m4 0h9M3 17h10m4 0h4M8 5h4v4H8zM13 15h4v4h-4z',
'M4 10v4m4-8v12m4-15v18m4-14v10m4-7v4',
'M7 8h14v12H7zM3 16V4h14',
'M4 20v-6m7 6V4m7 16V9',
'M3 5l6-2 6 3 6-2v15l-6 2-6-3-6 2zM9 3v15m6-12v15',
'M4 16L17 3l4 4-13 13-5 1zM14 6l4 4',
'M12 6Q8 3 2 5v14q6-2 10 1 4-3 10-1V5q-6-2-10 1v14',
'M3 4h18v16H3zM7 9h10M7 14h6',
'M4 4h16v13H9l-5 4zM8 10h8',
'M3 5v15M8 5v15m5-16 7 15',
'M2 8l10-5 10 5-10 5zM3 13l9 5 9-5M3 17l9 5 9-5',
'M5 3h14v18H5zM9 8h6M9 12h6M9 16h3',
'M2 15v-3a10 10 0 0120 0v3M2 13h5v7H2zM17 13h5v7h-5z'
]
const icon = d => '<svg aria-hidden="true" viewBox="0 0 24 24"><path d="'+d+'"/></svg>'
function render(){
 document.documentElement.lang = lang
 $('#brand').textContent = t('Hướng dẫn tương tác|Interactive guide')
 $('#menu').ariaLabel = t('Mục lục|Contents')
 for(const b of document.querySelectorAll('#langs button')) b.ariaPressed = b.lang === lang
 $('#progress').innerHTML = t('Tiến độ học|Guide progress')+' <b>'+done.size+' / '+lessons.length+'</b><progress max="'+lessons.length+'" value="'+done.size+'"></progress>'
 $('nav').innerHTML = lessons.map(([title],i)=>
 (groups[i]?'<h3>'+t(groups[i])+'</h3>':'')+
 '<a href="#'+(i+1)+'" '+(index===i?'aria-current="page"':'')+'>'+icon(paths[i])+t(title)+(done.has(i)?' ✓':'')+
 (status(i)?'<i class="s'+status(i)+'" title="'+t(labels[status(i)])+'"></i>':'')+'</a>').join('')
 const [title,subtitle,file,steps,result] = lessons[index]
 const complete = step === steps.length
 let [screen,action,hint,exercise] = steps[step] || [result]
 const editing = index===2 && step===1
 if(index===1 && step===1) screen=provider+' API key    ••••••••••'
 if(editing) screen='List editor  /  Daily'
 $('#heading').innerHTML = '<div class="row"><h1>'+t(title)+'</h1><small class="badge s'+status(index)+'">'+t(labels[status(index)])+'</small></div><p>'+t(subtitle)+'</p>'
 $('#sim').textContent = t('Mô phỏng|Simulation')+'   /   '+names[index]
 $('#reset').title = $('#reset').ariaLabel = t('Làm lại bài này|Restart lesson')
 const first = index===0 && step===0
 const button = label => '<button class="target" data-action>'+label+'</button>'
 let controls = action ? button(action) : ''
 if(index===1 && step===0) controls=['Gemini','Groq','Claude'].map(button).join('')
 if(exercise?.other){
  const wrong = '<button data-wrong>'+exercise.other+'</button>'
  controls = (step+index)%2 ? wrong+controls : controls+wrong
 }
 if(first) controls = ''
 $('#panel').innerHTML = (complete?'<b class="tick">✓</b>':'')+
 '<div class="screen">'+t(screen).replace('<mark>lasting</mark>',button('lasting')).replaceAll('\n','<br>')+'</div>'+
 (editing?'<input maxlength="160" aria-label="'+t('Câu mẫu|Sample sentence')+'">':exercise?.answer?'<input autocomplete="off" aria-label="'+t('Câu trả lời|Answer')+'" placeholder="'+t('Nhập câu trả lời…|Enter your answer…')+'">':'')+
 (controls?'<div class="controls">'+controls+'</div>':'')+'<div id="error" role="alert"></div>'
 if(editing) $('input').value=sentence
 if(index===2 && step>=2) $('.screen').textContent=(step===2?'Daily · 1 sentence':'Daily · Active')+'\n'+sentence
 const end = index === lessons.length-1
 $('#coach').innerHTML = '<div><div class="row"><b>'+(complete?t('Đã hoàn thành|Completed'):t('Bước |Step ')+(step+1)+' / '+steps.length)+'</b><div class="dots">'+steps.map((_,n)=>'<em class="'+(n<=step?'on':'')+'"></em>').join('')+'</div></div><p>'+
 (complete?t('Bạn có thể làm lại hoặc chuyển sang bài khác.|Repeat this lesson or explore another one.'):t(hint))+'</p>'+
 (index===12?'<a href="../topic-library.html?offline">'+t('Hướng dẫn Phase A|Phase A guide')+' ↗</a>':'')+'</div>'+
 (step?'<button id="back">← '+t('Quay lại|Back')+'</button>':'')
 $('footer').innerHTML = '<button id="previous" '+(index?'':'disabled')+'>← '+t('Bài trước|Previous lesson')+'</button><span>'+t('Bài |Lesson ')+(index+1)+' / '+lessons.length+'</span><button id="next">'+(end?t('Về đầu|Start over'):t('Bài tiếp|Next lesson'))+' →</button>'
 $('summary').textContent = t('Giới hạn mô phỏng và nguồn|Simulation limits and sources')
 const root = '../../src/PteFloatingSentence.Windows/'
 const link = (url,label) => new URLSearchParams(location.search).has("offline") ? label : '<a href="'+url+'">'+label+'</a>'
 $('#source').innerHTML = t('Dữ liệu mẫu. Guide chỉ lưu ngôn ngữ và bài đã xong trên trình duyệt nếu được phép. Không phát hoặc ghi âm, gọi AI hay thay đổi app. Nhãn nút theo giao diện Windows. Mốc đối chiếu d9bf6eb, 15/12/2026.|Sample data. The guide stores only language and completed lessons in this browser when allowed. No audio playback, recording, AI requests or app changes. Buttons follow Windows labels. Reference d9bf6eb, 15 Dec 2026.')+'<br>'+
 (status(index)?link('../specs/2026-12-15-pte-skills-roadmap.md','PTE roadmap')+' · '+link('../plans/2026-12-15-pte-library-foundation-swt.md','Plan A–C'):
 [file,'SettingsWindow',...({2:['SentencePhrasingReviewWindow'],5:['FloatingFlashcardWindow'],8:['FloatingWritingPanel']}[index]||[])].map(f=>link(root+f+'.xaml',f)+' '+link(root+f+'.xaml.cs','C#')).join(' · '))
}
function advance(target){
 if(index===1 && step===0) provider=target.textContent
 if(index===2 && step===1){
  if(!$('input').value.trim()){
   $('#error').textContent=t('Hãy nhập một câu.|Enter a sentence.')
   return
  }
  sentence=$('input').value.trim()
 }
 const ex = lessons[index][3][step][3]
 if(ex?.answer){
  const clean = v => v.trim().toLowerCase().replace(/[.!?]$/,'')
  if(clean($('input').value)!==clean(ex.answer)){
   $('#error').textContent=t('Thử lại với mẫu |Try the sample ')+ex.answer
   return
  }
 }
 if(++step===lessons[index][3].length){
  done.add(index)
  try{localStorage.efLessons=JSON.stringify([...done])}catch{}
 }
 render()
 const focusTarget = $('input') || $('[data-action]') || $('#next')
 focusTarget.focus({preventScroll:true})
}
function navigate(){
 index = lessons[Number(location.hash.slice(1))-1] ? Number(location.hash.slice(1))-1 : 0
 step=0
 render()
 window.scrollTo(0,0)
 $('nav [aria-current]').scrollIntoView({block:'nearest'})
}
window.onhashchange=navigate
document.onclick=e=>{
 const b=e.target.closest('button,a')
 if(!b) return
 if(b.id==='menu') return document.body.classList.toggle('open')
 document.body.classList.remove('open')
 if(b.lang){
  const draft=$('input')?.value
  lang=b.lang
  try{localStorage.efLanguage=lang}catch{}
  render()
  if($('input')) $('input').value=draft
 }
 if(b.hasAttribute('data-action')) advance(b)
 if(b.hasAttribute('data-wrong')) $('#error').textContent=t('Đọc lại gợi ý rồi thử lại.|Review the hint and try again.')
 if(b.id==='reset'){step=0;render()}
 if(b.id==='back'){step--;render()}
 if(b.id==='next') location.hash=index===lessons.length-1?1:index+2
 if(b.id==='previous') location.hash=index
}
document.onkeydown=e=>{
 if(e.key==='Escape')document.body.classList.remove('open')
 if(e.key==='Enter'&&e.target.matches('input'))advance()
 if(e.code==='Space'&&index===5&&step===1&&!e.repeat){e.preventDefault();advance()}
}
navigate()
