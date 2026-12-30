// Retell Lecture uses local, pre-rendered Windows voices. No recording or recognition.
const rl={phase:'list',topic:'',level:'',number:1,support:0,takes:[],completed:new Set(),saved:'',shortcut:'',note:'',message:''}
let rlAudio,rlTimer,rlCue
const supports=['Sentence starters','Keywords only','No hints']
const rlBusy=()=>['listening','prepare','speaking','transcribing','replay'].includes(rl.phase)
const rlReview=()=>['review','transcribing','replay'].includes(rl.phase)
const rlShort=()=>[1,3].includes(rl.number)
const rlIdeas=()=>sourceIdeas(rl.p).filter(i=>!rlShort()||['s1','s2'].includes(i.id))
const rlScript=()=>rlShort()?sentences(rl.p).slice(0,2).join(' '):rl.p.text
const rlHistory=()=>rl.takes.filter(take=>take.p===rl.p)
const audioFile=type=>'lecture-'+(rl.p.ai?'example':rl.p.id)+type+'.mp3'
function stopRetellMedia(){
 clearInterval(rlTimer)
 if(rlCue){
  rlCue.onended=rlCue.onerror=null
  rlCue.pause()
  rlCue=null
 }
 if(rlAudio){
  rlAudio.onended=rlAudio.onerror=null
  rlAudio.pause()
  rlAudio=null
 }
}
function suspendRetell(){
 stopRetellMedia()
 if(rlBusy()){
  rl.phase=rl.take?'review':'ready'
  rl.message='Stopped'
 }
}
window.addEventListener('pagehide',suspendRetell)
function resetRetell(number=1){
 stopRetellMedia()
 Object.assign(rl,{number,phase:rl.p?'ready':'list',note:'',take:null,transcript:'',notice:'',message:'',
  confirm:false,played:false,compared:false,selected:null,dictOpen:false,skipModel:false})
}
function openRetell(p){
 Object.assign(rl,{p,support:0,shortcut:rl.saved})
 resetRetell()
}
function retellShot(){
 if(rl.phase==='list')return 'Lectures'
 if(rlReview())return rl.take?'Take':'NoteReview'
 if(rl.phase==='prepare')return 'Prepare'
 if(rl.phase==='speaking')return 'Recording'
 return 'Retell'+rl.number
}
function retellFeedback(){
 let answer=rl.take?rl.take.transcript:rl.note
 if(rl.number===2){
  for(const line of rl.shortcut.split('\n')){
   const pos=line.indexOf('=')
   if(pos<1)continue
   const key=line.slice(0,pos).trim(),phrase=line.slice(pos+1).trim()
   if(!key||!phrase)continue
   const escaped=key.replace(/[.*+?^${}()|[\]\\]/g,'\\$&')
   if(new RegExp('(?<![\\p{L}\\p{N}_])'+escaped+'(?![\\p{L}\\p{N}_])','iu').test(rl.note))answer+=' '+phrase
  }
 }
 const ideas=rlIdeas(),hits=ideas.filter(i=>i.aliases.some(alias=>matchesAlias(answer,alias)))
 return ['Keyword matches '+hits.length+'/'+ideas.length,...ideas.map(i=>(hits.includes(i)?'Matched':'Review')+' — '+i.meaning),
 'Exact phrase matches only. Other wording may be correct. This is not a pronunciation score.'].join('\n')
}
function markRetell(){
 rl.completed.add(rl.number)
 if(rl.completed.size===5)finishLesson()
}
function playRetell(replay=false){
 stopRetellMedia()
 rl.phase=replay?'replay':'listening'
 rl.confirm=false
 rl.message=rl.notice=''
 rl.started=Date.now()
 const audio=rlAudio=new Audio(audioFile(replay?'-answer':rlShort()?'-short':''))
 const ended=()=>{if(rlAudio===audio)endSample()}
 const failed=()=>{
  if(rlAudio!==audio)return
  stopRetellMedia()
  rl.phase=replay?'review':'ready'
  rl.notice=t('Không phát được âm thanh mẫu. Hãy kiểm tra file MP3 rồi thử lại.|Sample unavailable. Check the MP3 file and retry.')
  render()
 }
 audio.onended=ended
 audio.onerror=failed
 render()
 rlTimer=setInterval(retellTick,100)
 audio.play().catch(failed)
}
function endSample(){
 const replay=rl.phase==='replay'
 stopRetellMedia()
 if(replay){
  rl.played=true
  rl.phase='review'
  rl.message='Playback complete'
 }else if(rl.number===5&&Date.now()-rl.started>90000){
  rl.phase='ready'
  rl.message='Lecture exceeds 90 seconds at this voice speed. Try Guided retell or a shorter lecture.'
 }else{
  pte.seen[rl.p.id]=new Date().toLocaleString()
  if(rl.number===5)return startCountdown('prepare')
  rl.phase='listened'
 }
 render()
}
function startCountdown(phase){
 stopRetellMedia()
 rl.phase=phase
 rl.cued=false
 rl.started=Date.now()
 rlTimer=setInterval(retellTick,100)
 render()
}
function retellStatus(){
 const elapsed=Date.now()-rl.started
 if(rl.phase==='prepare')return 'Prepare · '+Math.max(0,Math.ceil(10-elapsed/1000))+' s'+(elapsed>=9500?'　♪':'')
 if(rl.phase==='speaking')return '● Recording · '+Math.max(0,Math.ceil(40-elapsed/1000))+' s'
 return rl.message||({ready:'Ready',listening:'Listening…',listened:rl.number<=2?'Check your notes':'Ready to speak',
  transcribing:'Saved · Transcribing locally…',review:rl.take?'Compare your retell':'Compare your notes with the source',
  replay:'Playing your recording…'})[rl.phase]
}
function retellTick(){
 if(index!==IDX.retell)return suspendRetell()
 const elapsed=Date.now()-rl.started
 if(rl.phase==='listening'&&rl.number===5&&elapsed>90000)return endSample()
 if(rl.phase==='prepare'&&elapsed>=9500&&elapsed<10000&&!rl.cued){
  rl.cued=true
  const cue=rlCue=new Audio('lecture-cue.wav')
  cue.onended=cue.onerror=()=>{if(rlCue===cue){cue.onended=cue.onerror=null;rlCue=null}}
  cue.play().catch(()=>{}) // The visual cue remains available with blocked autoplay.
 }
 if(rl.phase==='prepare'&&elapsed>=10000){
  if(elapsed>12000){suspendRetell();rl.message='Preparation interrupted. Start again.';render();return}
  return startCountdown('speaking')
 }
 if(rl.phase==='speaking'&&elapsed>=40000)return saveTake()
 if(rl.phase==='transcribing'&&elapsed>=2500)return finishTranscript(false)
 if($('#rlStatus'))$('#rlStatus').textContent=retellStatus()
 if($('#rlProgress')&&rlAudio?.duration)$('#rlProgress').value=rlAudio.currentTime/rlAudio.duration
}
function saveTake(){
 stopRetellMedia()
 const seconds=Math.min(40,(Date.now()-rl.started)/1000)
 const label=new Date().toLocaleString()+' · Level '+rl.number+' · '+seconds.toFixed(1)+'s'
 rl.take={label,p:rl.p,number:rl.number,note:rl.note,transcript:'',pauses:seconds>=8?1:0}
 rl.takes.unshift(rl.take)
 rl.selected=rl.take
 rl.transcript=''
 startCountdown('transcribing')
}
function finishTranscript(skip){
 stopRetellMedia()
 if(!skip&&!rl.skipModel){
  rl.transcript=rl.take.transcript=rl.p.id==='urban-trees'?'Urban trees provide shade and reduce summer heat.':sentences(rl.p).slice(0,2).join(' ')
 }else rl.message=skip?'Audio saved. Enter your transcript below.':'Audio saved. Local recognition unavailable. Type your transcript below.'
 rl.phase='review'
 markRetell()
 render()
}
function rlButton(id,label,primary=false,disabled=false){
 return `<button data-rl="${id}" class="${primary?'primary':''}" ${disabled?'disabled':''}>${label}</button>`
}
function rlOptions(items,value){
 return items.map((text,i)=>`<option value="${i}" ${i===value?'selected':''}>${safe(text)}</option>`).join('')
}
function retellControls(){
 const n=rl.number,busy=rlBusy(),review=rlReview(),ready=rl.phase==='listened'
 const hint=(ready||rl.phase==='speaking')?(n===3?1:n===4?2-rl.support:0):0
 const instructions=['Listen to two sentences and write the key phrases. No microphone.',
 'Take short notes while listening. Use your own shorthand. No microphone.',
 'Listen to two sentences. Use the keywords to say the ideas in your own words.',
 'Listen, take notes and retell the lecture. Reduce the hints on each try.',
 'Listen once. After 10 seconds of preparation the microphone opens automatically for up to 40 seconds. Leaving cancels the active recording.']
 return `<div class="pane"><div class="inline">
 <select aria-label="Retell level" id="rlLevel" ${busy?'disabled':''}>${rlOptions(lessons[IDX.retell][3].map((r,i)=>(i+1)+'　'+r[1]),n-1)}</select>
 ${n===4&&!review?`<select id="rlSupport" aria-label="Speaking hints">${rlOptions(supports,rl.support)}</select>`:''}</div>
 <p>${instructions[n-1]} ${n===3||n===4?'Record answer opens the microphone for up to 40 seconds.':''}
 ${n>=3?'Uses the Meeting mic or Windows default if unavailable. Saves your voice locally without system audio.':''}</p>
 <div class="inline"><b id="rlStatus" role="status">${safe(retellStatus())}</b><span class="sampleTag">${t('Mô phỏng · Không dùng mic|Simulation · No microphone')}</span></div>
 <div class="inline">
 ${!busy&&!review?rlButton('listen',n===5?'Start timed retell':ready?'Listen again':'Listen',true):''}
 ${ready&&n>=3&&n<=4?rlButton('record','Record answer',true):''}
 ${rl.phase==='speaking'?rlButton('stop','Stop and save'):''}
 ${busy?rlButton('cancel',rl.phase==='replay'?'Stop playback':rl.phase==='transcribing'?'Skip transcript':'Cancel'):''}
 ${ready&&n<=2?rlButton('check','Check notes',true):''}</div>
 ${hint?`<div class="meta">${hint===2?'The speaker discussed … One key point was … Another detail was … Overall, …<br>':''}${safe(rlIdeas().map(i=>i.aliases[0]).join(' · '))}</div>`:''}
 <label for="rlNotes">${n===1?'Keywords':'Your notes'}</label>
 <textarea rows="3" id="rlNotes" ${review?'readonly':''}>${safe(rl.note)}</textarea>
 ${n===2?`<details id="shortcuts" ${rl.dictOpen?'open':''}><summary>My shorthand</summary>
 <p>One shortcut per line, e.g. temp = temperature. Used when checking notes.</p>
 <textarea id="rlShorthand" rows="2" aria-label="Personal abbreviations">${safe(rl.shortcut)}</textarea>
 ${rlButton('saveKey','Save shorthand',true)}</details>`:''}
 <div class="warning" role="status" id="rlNotice">${safe(rl.notice)}</div>
 ${busy&&rl.phase!=='transcribing'?`<div class="demoOptions"><small>${t('Chỉ trong guide|Guide only')}</small>
 ${rlAudio?'<progress id="rlProgress" max="1" value="0"></progress>':''}
 ${rlButton('fast',t('Tua đến cuối|Fast-forward'))}</div>`:''}
 </div>`
}
function retellResult(){
 const take=rl.take,busy=rlBusy()
 return `<div class="pane" id="rlResult"><b>${take?safe(take.label)+' · Estimated pauses ≥ 1 s: '+take.pauses:'Review your notes'}</b>
 ${take?`<div class="inline">${rlButton('play','Play my answer',true,busy)}${rlButton('delete',rl.confirm?'Confirm delete':'Delete recording',false,busy)}</div>
 ${take.note?'Notes · '+safe(take.note):''}
 <label for="rlTranscript">Transcript · Correct recognition errors before comparing.</label>
 <textarea id="rlTranscript" rows="3" ${busy?'disabled':''}>${safe(rl.transcript)}</textarea>
 ${rlButton('compare','Save and compare',true,busy)}`:''}
 <div class="feedback">${safe(retellFeedback())}</div>
 <b>Lecture script</b><div class="sourceText">${safe(rlScript())}</div>
 ${rlButton('retry','Try again',true,busy)}</div>`
}
function retellView(){
 if(rl.phase==='list')return `<div class="pte">${pteLibrary(rl,'retell')}</div>`
 const history=rlHistory()
 return `<div class="pte retell">
 <div class="inline"><h2 class="grow">${safe(rl.p.title)}</h2>${rlButton('back','Back to lectures',false,rl.phase==='speaking')}</div>
 <div class="meta">RETELL LECTURE　/　Windows voice · Local recording</div>
 ${retellControls()}
 ${history.length&&!rlBusy()?`<div class="inline"><select id="rlTakes" aria-label="Saved answers">${rlOptions(history.map(t=>t.label),Math.max(0,history.indexOf(rl.selected)))}</select>${rlButton('view','View answer')}</div>`:''}
 ${rlReview()?retellResult():''}
 <details><summary>${t('Micro, dữ liệu và lỗi trong app|Microphone, storage and errors in the app')}</summary>
 <p>${t('Trước khi nói, kết thúc Meeting hoặc Conversation. Chọn mic ở Live Transcript. Nếu mic đó không khả dụng, app có thể dùng mic mặc định của máy. Không thu âm thanh hệ thống, không dùng Deepgram, không lưu vào Meeting.|End Meeting or Conversation before speaking. Choose a microphone in Live Transcript. The app may use the system default if that device is unavailable. No system audio, Deepgram or Meeting storage is used.')}</p>
 <p>${t('App lưu WAV trước khi Whisper nhận dạng cục bộ. Nếu thiếu model hoặc nhận dạng lỗi, nghe lại rồi nhập lời thủ công. Khoảng lặng ≥ 1 giây chỉ ước tính từ biên độ, không phải điểm phát âm hoặc điểm Pearson.|The app saves WAV before local Whisper recognition. If the model is missing or recognition fails, replay the audio and type a transcript. Pauses ≥ 1 s are amplitude estimates, not pronunciation or Pearson scores.')}</p>
 <code>%LocalAppData%/EnglishFloating/Pte/v1/retell</code>
 <p>${t('Trong guide, thời lượng và khoảng lặng là mô phỏng. Lịch sử và viết tắt chỉ giữ đến khi tải lại trang.|Duration and pauses are simulated. Guide history and shorthand last until reload.')}</p>
 <label><input id="rlFail" type="checkbox" ${rl.skipModel?'checked':''}>${t('Mô phỏng thiếu model Whisper|Simulate missing Whisper model')}</label></details>
 </div>`
}
function retellCoach(){
 const n=rl.number,urban=rl.p?.id==='urban-trees'
 let hint=lessons[IDX.retell][3][n-1][2]
 if(rl.phase==='list')hint=!rl.topic?
  'Trong All topics, chọn Environment. Danh sách bên dưới sẽ chỉ còn các bài về môi trường.|Open All topics and choose Environment. The list below will show environmental lectures.':
  $('[data-pte=urban-trees]')?'Chọn Urban trees. Bạn sẽ thấy nút Listen và ô Keywords ở mức 1.|Choose Urban trees. Level 1 opens with a Listen button and a Keywords box.':
  $('.passage')?'Mở một bài trong danh sách hoặc chọn Clear filters để tìm Urban trees.|Open a listed lecture or use Clear filters to find Urban trees.':
  'Không có bài phù hợp. Chọn Clear filters để hiện lại tất cả.|No lectures match. Choose Clear filters to see all lectures.'
 else if(rl.phase==='listening')hint='Ghi chú khi nghe. Có thể tua nhanh trong guide. Timed chỉ phát một lần. Trong app, nếu phát quá 90 giây, chọn Guided hoặc bài ngắn hơn.|Take notes as you listen. Fast-forward is exclusive to the guide. Timed plays once. In the app, switch to Guided or a shorter passage if playback exceeds 90 seconds.'
 else if(rl.phase==='prepare')hint='Chuẩn bị 10 giây. Gần cuối sẽ có tín hiệu ♪. Đợi ● Recording rồi mới nói. Timed tự bắt đầu, không cần nhấn Record.|Prepare for ten seconds. A ♪ cue appears near the end. Wait for ● Recording. Timed starts automatically without a Record button.'
 else if(rl.phase==='speaking')hint='Guide đang mô phỏng 40 giây, không mở mic. Stop and save để kết thúc sớm. Cancel hoặc rời trang sẽ hủy lượt chưa lưu.|This is a simulated 40-second recording without microphone access. Stop and save ends early. Cancel or leaving discards this unsaved attempt.'
 else if(rl.phase==='transcribing')hint='App đã lưu WAV trước khi chạy Whisper. Skip transcript để tự nhập lời. Guide dùng bản mẫu, không nhận dạng âm thanh.|The app saves WAV before running Whisper. Skip transcript to type manually. This guide uses samples without speech recognition.'
 else if(rl.phase==='replay')hint='Bạn đang nghe câu trả lời mẫu. Stop playback dừng phát mà không xóa lượt.|You are hearing a sample answer. Stop playback stops audio without deleting the attempt.'
 else if(rl.confirm)hint='Confirm delete xóa WAV và transcript của riêng lượt này trong app. Guide chỉ xóa lượt mô phỏng.|Confirm delete permanently removes this take’s WAV and transcript in the app. Here it removes only a simulated take.'
 else if(rl.phase==='review'){
  if(!rl.take)hint='So sánh cụm từ với lời đọc bên dưới. Mở danh sách mức để thử bài tiếp theo hoặc chọn Try again.|Compare phrases with the lecture script below. Use the level menu to continue or select Try again.'
  else if(rl.compared)hint='Kết quả chỉ so khớp cụm từ, không chấm nghĩa hay phát âm. Chọn ngày giờ → View answer để xem lại. Try again giữ lượt trước và giảm gợi ý ở Guided.|Only phrases are matched, not meaning or pronunciation. Select a date → View answer to revisit. Try again keeps earlier takes and reduces Guided hints.'
  else if(!rl.played)hint='Play my answer phát bản mẫu. Có thể sửa lời, lưu và đối chiếu. Chọn Delete recording rồi Confirm delete để xóa riêng lượt này.|Play my answer plays sample audio. Correct the transcript, save and compare. Delete recording then Confirm delete removes only this take.'
  else hint=urban?'Thử “Urban trees provide shade and reduce summer heat.” rồi Save and compare. Mức 3 chỉ đối chiếu đoạn ngắn. Với cả bài, kiểm tra ý tưới nước.|Try “Urban trees provide shade and reduce summer heat.” then Save and compare. Level 3 checks just the excerpt. For the full lecture, check the watering idea.':'Sửa transcript rồi chọn Save and compare.|Correct the transcript, then Save and compare.'
 }else if(n===1)hint='Listen phát hai câu đầu. Trong lúc nghe, guide sẽ hiện ví dụ ghi từ khóa. Sau khi nghe xong bạn có thể xem kết quả bằng Check notes.|Listen plays the first two sentences. A keyword example appears during playback. When it ends, Check notes shows the result.'
 else if(n===2)hint=rl.saved?'Đã lưu chữ viết tắt. Listen phát toàn bài. Bạn có thể dùng ví dụ ghi chú khi nghe.|Shorthand saved. Listen plays the full lecture. A sample note is available during playback.':'My shorthand mở sổ viết tắt. Bạn sẽ thấy cách dùng hai chữ cái thay cho cả cụm từ khi nghe.|My shorthand opens your abbreviation list. See how two letters can stand for a whole phrase as you listen.'
 else if(n===3)hint='Listen → xem từ khóa của hai câu đầu → Record answer → Stop and save. Chỉ đối chiếu ý trong đoạn ngắn.|Listen → read the keywords from the first two sentences → Record answer → Stop and save. Only the excerpt is checked.'
 else if(n===4)hint='Nghe cả bài và ghi chú. Thử Sentence starters, Keywords only hoặc No hints. Record answer bắt đầu lượt. Try again giảm một mức gợi ý.|Listen and take notes. Try Sentence starters, Keywords only or No hints. Record answer starts the attempt. Try again reduces hints by one level.'
 else hint='Start timed retell phát một lần. Ghi chú trong lúc nghe, chuẩn bị 10 giây, sau đó tự chuyển sang 40 giây nói. Guide không mở mic.|Start timed retell plays once. Take notes, prepare for ten seconds, then the 40-second speaking phase starts automatically. No microphone is used here.'
 if(rl.phase==='listened'){
  if(n<=2)hint=rl.note.trim()?'Bấm Check notes. So sánh từ khóa của bạn với các cụm trong bài nghe.|Click Check notes and compare your keywords with phrases from the lecture.':
   urban?'Gõ “summer heat” vào ô ghi chú dưới nút Listen again. Bạn có thể nghe lại trước khi kiểm tra.|Type “summer heat” in the notes box below Listen again. You can replay the clip before checking.':
   'Nhập một cụm từ bạn vừa nghe vào ô ghi chú.|Type a phrase you heard in the notes box.'
  else hint='Dựa vào ghi chú, thử kể lại thành câu. Bấm Record answer để chạy thử đồng hồ 40 giây. Guide dùng câu trả lời mẫu.|Turn your notes into a sentence. Click Record answer to start a 40-second practice timer. The guide uses a sample response.'
 }
 if(rl.phase==='review'&&!rl.confirm&&(!rl.take||rl.compared)){
  const next=[1,2,3,4,5].find(i=>!rl.completed.has(i))
  hint=next? t('Xem các cụm còn thiếu bên dưới. Trong menu mức, chọn |Review missing phrases below. In the level menu, select ')+next+' · '+lessons[IDX.retell][3][next-1][1]+'.':
   'Đã thử cả 5 mức. Try again để luyện lại. Kết quả chỉ so khớp từ khóa, không chấm phát âm.|All five levels explored. Choose Try again to repeat. Results match keywords only and do not assess pronunciation.'
 }
 $('#coach').innerHTML=`<div><b>Retell Lecture · ${rl.completed.size}/5　${rl.p?lessons[IDX.retell][3][n-1][1]:''}</b><p>${t(hint)}</p></div>`
}
function retellTarget(){
 const btn=id=>$('[data-rl="'+id+'"]')
 if(rl.phase==='list')return !rl.topic?$('[data-pte=topic]'):$('[data-pte=urban-trees]')||$('.passage')||$('[data-pte=clear]')
 if(rl.confirm)return btn('delete')
 if(rl.phase==='transcribing'||rl.phase==='replay')return btn('cancel')
 if(rl.phase==='speaking')return btn('stop')
 if(rl.phase==='prepare')return btn('fast')
 if(rl.phase==='listening')return $('#rlNotes')
 if(rl.phase==='review'){
  if(rl.take&&!rl.compared)return !rl.played?btn('play'):rl.transcript.trim()?btn('compare'):$('#rlTranscript')
  return rl.completed.size===5?btn('retry'):$('#rlLevel')
 }
 if(rl.phase==='listened')return rl.number>=3?btn('record'):rl.note.trim()?btn('check'):$('#rlNotes')
 if(rl.number===2&&!rl.saved){
  if(!rl.dictOpen)return $('#shortcuts summary')
  return rl.shortcut.trim()?btn('saveKey'):$('#rlShorthand')
 }
 return btn('listen')
}
function retellAction(id){
 if(id==='list'||id==='reader'){
  const from=index===IDX.swt?swt:index===IDX.foundation?foundation:pte
  rl.topic=from.topic||''
  rl.level=from.level||''
  if(id==='list'){rl.p=null;resetRetell()}
  else openRetell(index===IDX.foundation?foundation.p:pte.read)
  location.hash=IDX.retell+1
  return
 }
 if(id==='home'){
  pte.view='library'
  pte.topic=rl.topic
  pte.level=rl.level
  location.hash=IDX.pteLibrary+1
  return
 }
 switch(id){
 case 'back':suspendRetell();rl.p=null;resetRetell();break
 case 'listen':return playRetell()
 case 'play':return playRetell(true)
 case 'record':return startCountdown('speaking')
 case 'stop':return saveTake()
 case 'fast':
  if(rlAudio)return endSample()
  rl.started=Math.min(rl.started,Date.now()-(rl.phase==='prepare'?9500:39800))
  return retellTick()
 case 'cancel':
  if(rl.phase==='transcribing')return finishTranscript(true)
  if(rl.phase==='replay')rl.played=true
  suspendRetell()
  break
 case 'retry':
  if(rl.number===4)rl.support=Math.min(2,rl.support+1)
  resetRetell(rl.number)
  break
 case 'saveKey':rl.saved=rl.shortcut;rl.notice='Shorthand saved on this device.';break
 case 'check':
  if(!rl.note.trim()){rl.notice='Write your notes first.';break}
  rl.notice=''
  rl.phase='review'
  markRetell()
  break
 case 'view':{
  const take=rl.selected||rlHistory()[0]
  resetRetell(take.number)
  Object.assign(rl,{phase:'review',take,note:take.note,transcript:take.transcript,selected:take})
  break
 }
 case 'compare':
  rl.take.transcript=rl.transcript
  rl.compared=true
  rl.confirm=false
  rl.message=rl.transcript.trim()?'Compare your retell':'Audio saved. Enter your transcript below.'
  rl.notice='Transcript saved locally.'
  break
 case 'delete':
  if(!rl.confirm){
   rl.confirm=true
   rl.notice='Click again to delete this WAV and transcript permanently.'
  }else{
   rl.takes=rl.takes.filter(t=>t!==rl.take)
   resetRetell(rl.number)
  }
  break
 }
 render()
 if(id==='check'||id==='compare')$('#rlResult')?.scrollIntoView({block:'center'})
}
document.addEventListener('click',e=>{
 const b=e.target.closest('button')
 if(!b||b.disabled)return
 if(b.dataset.rl)return retellAction(b.dataset.rl)
 if(index!==IDX.retell||!b.dataset.pte)return
 const id=b.dataset.pte
 if(id==='help'){pte.help=true;return retellAction('home')}
 if(id==='clear')rl.topic=rl.level=''
 else openRetell(libraryItems().find(p=>p.id===id))
 render()
})
document.addEventListener('toggle',e=>{
 if(e.target.id==='shortcuts'&&e.target.isConnected){
  rl.dictOpen=e.target.open
  markTarget()
 }
},true)
document.addEventListener('change',e=>{
 if(index!==IDX.retell)return
 const el=e.target
 if(el.dataset.pte)rl[el.dataset.pte]=el.value
 else if(el.id==='rlLevel')resetRetell(el.selectedIndex+1)
 else if(el.id==='rlSupport')rl.support=el.selectedIndex
 else if(el.id==='rlTakes'){rl.selected=rlHistory()[el.selectedIndex];return}
 else if(el.id==='rlFail'){rl.skipModel=el.checked;return}
 else return
 render()
})
document.addEventListener('input',e=>{
 if(index!==IDX.retell)return
 const el=e.target
 if(el.id==='rlNotes')rl.note=el.value
 else if(el.id==='rlShorthand')rl.shortcut=el.value
 else if(el.id==='rlTranscript'){
  rl.transcript=el.value
  rl.played=true
  rl.compared=false
 }else return
 retellCoach()
 markTarget()
})
