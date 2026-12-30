// The same account and console URLs are used in the Windows simulator.
const services = {
 Gemini:['https://accounts.google.com/signup','https://aistudio.google.com/apikey'],
 Groq:['https://console.groq.com/login','https://console.groq.com/keys'],
 Claude:['https://platform.claude.com/login','https://platform.claude.com/keys/api-keys'],
 Azure:['https://azure.microsoft.com/en-us/pricing/details/cognitive-services/speech-services/','https://portal.azure.com/'],
 Deepgram:['https://console.deepgram.com/signup','https://console.deepgram.com/']
}
const providerHints = {
 Gemini:'Miễn phí bằng Gmail có sẵn · Ổn định cho bài dài (PTE Writing, Grammar) nhờ 4 model dự phòng.|Free with any Google account · Steady for long reviews (PTE Writing, Grammar) with 4 fallback models.',
 Groq:'Miễn phí & phản hồi nhanh nhất · Rất hợp tra từ nhanh và luyện viết câu ngắn (bản free giới hạn ~8.000 token/phút).|Free & fastest · Great for instant word lookups and short sentences (free tier ~8k tokens/min).',
 Claude:'Trả phí theo API · Cần nạp tiền trước trên Claude Platform.|Paid API · Requires billing setup on Claude Platform.'
}
const keyInstructions = {
 Gemini:['Google AI Studio','https://ai.google.dev/gemini-api/docs/api-key',
  'Dùng tài khoản Google. Nếu đã có Gmail, bạn có thể mở thẳng Google AI Studio ở bước 2.|Use a Google account. Already have Gmail? Go straight to Google AI Studio in step 2.',
  'Trong Google AI Studio, chọn Create API key. Chọn dự án hoặc tạo một dự án nếu được hỏi. Sao chép khóa vừa tạo.|In Google AI Studio, choose Create API key. Select or create a project if prompted. Copy the new key.'],
 Groq:['GroqCloud','https://console.groq.com/docs/quickstart',
  'Mở GroqCloud và làm theo hướng dẫn đăng nhập hoặc tạo tài khoản. Dùng cùng tài khoản khi mở trang API Keys.|Open GroqCloud and follow the prompts to sign in or create an account. Use the same account on the API Keys page.',
  'Trong API Keys, chọn Create API Key. Đặt tên dễ nhớ như EnglishFloating rồi tạo và sao chép khóa.|Under API Keys, choose Create API Key. Give it a name such as EnglishFloating, create it and copy the key.'],
 Claude:['Claude Platform','https://platform.claude.com/docs/en/get-started',
  'Đăng nhập hoặc tạo tài khoản trên Claude Platform. Kiểm tra chi phí sử dụng API trong tài khoản trước khi dùng.|Sign in or create an account on Claude Platform. Check API billing in your account before using it.',
  'Mở API keys và chọn tạo khóa. Chọn workspace nếu được hỏi, đặt tên EnglishFloating rồi sao chép khóa.|Open API keys and create a key. Choose a workspace if prompted, name it EnglishFloating and copy the key.'],
 Azure:['Azure Speech','https://learn.microsoft.com/en-us/azure/ai-services/speech-service/rest-speech-to-text-short',
  'Để chấm phát âm en-US, đăng nhập Azure Portal và mở hoặc tạo tài nguyên Speech trong gói đăng ký của bạn. Kiểm tra giá và hạn mức trước khi dùng.|For en-US pronunciation scoring, sign in to the Azure portal and open or create a Speech resource in your subscription. Check pricing and usage limits first.',
  'Trong Resource Management → Keys and Endpoint, sao chép một khóa và tìm phần tên riêng của endpoint. Với https://my-speech.cognitiveservices.azure.com/ chỉ nhập my-speech vào Resource name. Nếu chỉ có địa chỉ theo vùng, kiểm tra tên miền riêng với quản trị viên.|In Resource Management → Keys and Endpoint, copy one key and find the custom endpoint name. For https://my-speech.cognitiveservices.azure.com/ enter just my-speech as Resource name. If you only see a regional address, ask your administrator about a custom domain.'],
 Deepgram:['Deepgram Console','https://developers.deepgram.com/docs/create-additional-api-keys',
  'Tạo tài khoản Deepgram hoặc mở Console ở bước 2 để đăng nhập. Khóa này dùng cho nhận dạng giọng nói.|Create a Deepgram account or sign in through the console in step 2. This key is for speech recognition.',
  'Chọn dự án trong Deepgram Console, mở Settings → API Keys rồi tạo và sao chép khóa. Đây là Settings của Deepgram.|Select your project in Deepgram Console, open Settings → API Keys, create a key and copy it. These settings belong to Deepgram.']
}

let keyStep = 0
function renderKeys(name){
 const audio = name === 'Deepgram', azure = name === 'Azure'
 const [account,keys] = services[name]
 const [site,docs,signup,create] = keyInstructions[name]
 const external = (href,label)=>`<a class="external" href="${href}" target="_blank" rel="noopener noreferrer">${label} ↗</a>`
 const pick = n=>`<a href="#api-keys-${n}" ${name===n?'aria-current="page"':''}>${n}${n==='Groq'?t(' · Nhanh| · Fast'):n==='Gemini'?t(' · Dễ tạo| · Easy setup'):''}</a>`
 const path = azure ? 'Settings → Daily Plan → English Reflex → Compare → Shadowing → Azure setup'
  : audio ? 'Settings → Live Transcript → Audio settings → Deepgram API key'
  : 'Settings → AI → '+(name==='Gemini'?'Gemini API integration':name+' API key')+' → API Key'
 $('#welcome').innerHTML = `<div id="keysPage">
  <a href="#start">← ${t('Bắt đầu|Start here')}</a>
  <h1>${t('Lấy API key và lưu vào app|Get an API key and save it in the app')}</h1>
  <div id="keyTour"></div>
  <p>${t('API key là mã riêng để EnglishFloating kết nối với dịch vụ AI bạn chọn. Nếu bạn chỉ tự nhập câu, luyện điền từ và Flashcards thì không cần API key.|An API key connects EnglishFloating to your chosen AI service. Manual sentences, gap-fill and Flashcards work without a key.')}</p>
  <div class="keyChoices">
   <div><b>${t('Tra từ, luyện viết & PTE Writing|Definitions, Writing & PTE Writing')}</b>
   <p>${t('Chọn Groq (nhanh nhất) hoặc Gemini (dễ tạo bằng Gmail, ổn định bài dài) — bạn có thể lưu sẵn cả 2 khóa để đổi nhanh khi cần:|Choose Groq (fastest) or Gemini (easy with Gmail, steady for long tasks) — you can save both keys and switch anytime:')}</p>
   <p>${t('Trong PTE Skills, Hybrid dùng cấu hình tạo bài Writing cho AI passage và cấu hình chấm Writing cho AI Review. Kiểm tra nhà cung cấp chính và dự phòng trước khi gửi. Các bài có sẵn dùng được ngoại tuyến.|In PTE Skills, Hybrid uses Writing generation for AI passages and Writing checks for AI Review. Check the primary and fallback providers before sending. Built-in exercises work offline.')}</p>
   <p>${t('Claude Code CLI và Kiro CLI chỉ hiện khi app tìm thấy tệp chạy. Sau khi cài, bấm Rescan CLIs và đăng nhập CLI trên máy. Trong Hybrid, chỉ các dòng API cần nhập khóa. Kiểm tra hạn mức của từng dịch vụ.|Claude Code CLI and Kiro CLI appear only when detected. After installation, select Rescan CLIs and sign in locally. In Hybrid, only API rows need app keys. Check each service’s usage limits.')}</p>
   <p>${t('Với Claude Code CLI, đăng nhập một lần bằng claude auth login rồi mở app như bình thường. Cả Single Provider và Hybrid đều dùng hạn mức của tài khoản này. Cài đặt gateway của cửa sổ lệnh không áp dụng cho Claude Code CLI trong app.|For Claude Code CLI, sign in once with claude auth login and open the app normally. Both Single Provider and Hybrid use this account’s quota. Shell gateway overrides do not apply to Claude Code CLI in the app.')}</p>
   <ul class="providerList">${['Gemini','Groq','Claude'].map(p=>`<li><b>${p}</b> — ${t(providerHints[p])}</li>`).join('')}</ul>
   <div>${['Gemini','Groq','Claude'].map(pick).join('')}</div></div>
   <div><b>${t('Chuyển giọng nói thành chữ (Tùy chọn)|Speech to text (Optional)')}</b>
   <p>${t('Dùng cho Live Transcript & Conversation. Nếu không có khóa Deepgram, app vẫn tự dùng Whisper ngoại tuyến.|Optional for Live Transcript & Conversation. Without Deepgram, the app uses offline Whisper.')}</p>
   <div>${pick('Deepgram')}</div>
   <h2>${t('Chấm phát âm (Tùy chọn)|Pronunciation scoring (Optional)')}</h2>
   <p>${t('Guided Shadowing dùng Azure Speech khi bạn chọn gửi để chấm. Ghi âm và nghe lại không cần khóa.|Guided Shadowing uses Azure Speech when you opt into scoring. Recording and playback work without a key.')}</p>
   <div>${pick('Azure')}</div></div>
  </div>
  <h2>${site}</h2>
  <p class="privateKey">${t('Chỉ dán khóa thật trong ứng dụng Windows hoặc macOS. Trang hướng dẫn này không bao giờ yêu cầu khóa của bạn. Liên kết ↗ mở trang chính thức trong tab mới.|Paste real keys only in the Windows or macOS app. This guide never asks for your key. Links marked ↗ open official sites in new tabs.')}</p>
  <ol>
   <li><div><b>${t('Đăng ký hoặc đăng nhập|Sign up or sign in')}</b><p>${t(signup)}</p></div>
   ${external(account,azure?t('Xem giá Azure|Azure pricing'):name==='Gemini'?t('Tạo tài khoản Google|Create Google account'):audio?t('Đăng ký Deepgram|Sign up for Deepgram'):t('Đăng ký / Đăng nhập|Sign up / Sign in'))}</li>
   <li><div><b>${t('Tạo và sao chép khóa|Create and copy the key')}</b><p>${t(create)}</p></div>
   ${external(keys,azure?t('Mở Azure Portal|Open Azure portal'):audio?t('Mở Deepgram Console|Open Deepgram Console'):t('Mở trang API Keys|Open API Keys'))}</li>
   ${azure ? `<li><div><b>EnglishFloating · Windows & macOS</b>
   <div class="keyPath">${path}</div>
   <p>${t('Điền Resource name và Speech key rồi bấm Save. App bảo vệ khóa bằng DPAPI trên Windows hoặc Keychain trên macOS. Clear xóa thông tin đã lưu trên máy.|Enter Resource name and Speech key, then choose Save. The app protects the key with Windows DPAPI or macOS Keychain. Clear removes the saved details on this device.')}</p>
   </div><a class="previewKey" href="#${IDX.shadowingPronunciation+1}">${t('Xem mô phỏng|View simulation')} →</a></li>` : `<li><div><b>${t('Quay lại EnglishFloating trên Windows|Return to EnglishFloating on Windows')}</b>
   <p>${t('Nhấp chuột phải lên câu nổi và chọn Settings.|Right-click the floating sentence and choose Settings.')} ${audio?'':t('Mở AI rồi chọn |Open AI and select ')+name+t(' trong AI provider.| under AI provider.')}</p>
   <div class="keyPath">${path}</div>
   <p>${t('Bấm vào ô khóa, nhấn Ctrl + V rồi chọn |Click the key field, press Ctrl + V and choose ')}<b>${audio?'Save key':'Save changes'}</b>.</p>
   </div><a class="previewKey" href="#${audio?IDX.liveTranscript+1:IDX.ai+1}" data-preview="${name}">${t('Xem mô phỏng|View simulation')} →</a></li>`}
  </ol>
  <details><summary>${t('Làm sao biết khóa hoạt động?|How do I check the key?')}</summary>
   <p>${azure?t('Ghi một câu ngắn bằng Record → Stop. Chọn Score pronunciation và đọc thông báo. Chỉ khi bạn chọn Send to Azure thì bản thu và câu mẫu mới được gửi để chấm, có thể tính phí. Chọn Cancel để giữ bản thu trên máy. Nếu lỗi, kiểm tra mạng, hạn mức và khóa thuộc đúng tài nguyên.|Record a short sample with Record → Stop. Choose Score pronunciation and read the notice. Only Send to Azure submits the take and reference text for potentially billable scoring. Cancel keeps the take local. If scoring fails, check connectivity, quota and that the key belongs to this resource.'):audio?t('Trong Live Transcript, chọn đúng đầu ra âm thanh Windows rồi thử Record với đoạn tiếng Anh của bạn. Nếu app chuyển sang Whisper, kiểm tra lại khóa và dự án Deepgram.|In Live Transcript, select your Windows audio output and try Record with your own English clip. If the app switches to Whisper, check your key and Deepgram project.'):t('Trong Writing hoặc PTE Writing, thử tạo câu / đề mới. Nếu báo lỗi, kiểm tra đúng nhà cung cấp đã chọn, mã khóa vừa dán và hạn mức tài khoản.|In Writing or PTE Writing, try generating a sentence or situation. If it fails, check the selected provider, pasted key and account limits.')}</p>
  </details>
  ${azure ? external('https://learn.microsoft.com/en-us/azure/ai-services/speech-service/how-to-configure-azure-ad-auth',t('Tên miền riêng cho Azure Speech|Custom domains for Azure Speech')) : ''}
  <p>${external(docs,t('Tài liệu chính thức của |Official documentation for ')+site)}</p>
 </div>`
 const frames = azure ? [
  [path,t('Đây là ví dụ. Không nhập khóa thật trong guide.|This is a simulation. Keep real credentials out of the guide.')],
  ['Resource name · my-speech / Speech key · ••••••••',t('Save lưu cấu hình trên máy. Không gửi bản thu.|Save stores the configuration on your device without sending a take.')],
  ['Score pronunciation → Send to Azure',t('Chỉ xác nhận khi bạn đồng ý gửi âm thanh và câu mẫu đến Azure. Có thể tính phí.|Confirm only if you agree to send audio and reference text to Azure. Charges may apply.')]
 ] : [
  [name,t('Đây là ví dụ, không cần tài khoản hay khóa thật. Trong Windows, chọn đúng dịch vụ mình dùng.|This example requires no account or real key. In Windows, select the service you use.')],
  [path+' → ••••••••••••',t('Khóa mẫu được điền vào ô của nhà cung cấp. Chỉ dán khóa thật trong app Windows.|A sample key appears in the provider field. Only paste a real key in the Windows app.')],
  [audio?'Save key → Record':'Save changes → lasting',audio?t('Trong app, thử nghe một đoạn và kiểm tra phụ đề cùng dịch vụ đang dùng.|In the app, play a short clip and check the captions and active service.'):t('Trong app, thử tra một từ. Nếu không thấy nghĩa, kiểm tra dịch vụ đã chọn và hạn mức.|In the app, look up one word. If the definition is missing, check the selected service and quota.')]
 ]
 const draw=()=>{
  const [answer,reason]=frames[keyStep]
  $('#keyTour').innerHTML=`<b>${t('Xem mẫu|Walkthrough')} · ${keyStep+1}/3</b>
   <output>${safe(answer)}</output><p>${reason}</p>
   <button ${keyStep?'':'disabled'}>← ${t('Quay lại|Back')}</button>
   <button>${keyStep===frames.length-1?t('Xem lại|Replay'):t('Tiếp|Next')} →</button>`
  $('#keyTour button').onclick=()=>{keyStep--;draw()}
  $('#keyTour button:last-child').onclick=()=>{keyStep=(keyStep+1)%frames.length;draw()}
 }
 draw()
}
window.addEventListener('hashchange',()=>{keyStep=0})
