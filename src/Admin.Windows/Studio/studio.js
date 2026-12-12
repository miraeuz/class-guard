'use strict';
const $=id=>document.getElementById(id), host=window.chrome?.webview, app=$('app'), modal=$('modal');
const esc=v=>String(v??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const uid=()=>crypto.randomUUID().replaceAll('-','');
const paths={add:'M12 4v16M4 12h16',upload:'M12 16V3m-5 5 5-5 5 5M4 14v6h16v-6',paper:'M5 3h10l4 4v14H5zM9 11h6M9 15h5M14 3v5h5',clock:'M12 7v5l3 2M21 12a9 9 0 1 1-18 0 9 9 0 1 1 18 0',edit:'M4 16 16 4l4 4L8 20H4zM14 6l4 4',more:'M4 12h1m6 0h1m6 0h1',back:'M20 12H4m7-7-7 7 7 7',send:'M3 11 21 3l-7 18-3-8zM11 13 21 3',folder:'M3 6h7l2 2h9v12H3z',check:'m4 12 5 5L20 6',eye:'M2 12Q12-2 22 12 12 26 2 12M15 12a3 3 0 1 1-6 0 3 3 0 1 1 6 0',close:'M6 6l12 12M6 18 18 6',copy:'M8 8h12v13H8zM4 16V3h12',refresh:'M20 5v6h-6M20 11a8 8 0 1 0-1 6'};
const icon=k=>`<svg aria-hidden="true" class="icon" viewBox="0 0 24 24"><path d="${paths[k]}"/></svg>`;
const btn=(act,text,kind='',glyph='',idx='',hint='')=>`<button type="button" data-act="${act}" data-i="${idx}" class="${kind}" ${hint?'aria-label="'+esc(hint)+'" title="'+esc(hint)+'"':''}>${glyph?icon(glyph):''}${esc(text)}</button>`;
const art=`<svg viewBox="0 0 235 180" class="art" aria-hidden="true"><g fill="none" stroke="#ffffff28"><circle cx="132" cy="94" r="86"/><circle cx="132" cy="94" r="68"/><path d="M29 59h12m-6-6v12M194 135h14m-7-7v14" stroke="#ae99ff" stroke-width="3"/></g><g transform="rotate(-12 120 90)"><rect x="74" y="37" width="89" height="116" rx="11" fill="#9585ff"/></g><g transform="rotate(9 124 90)"><rect x="79" y="26" width="86" height="116" rx="10" fill="#fff"/><rect x="93" y="42" width="41" height="6" rx="3" fill="#4e3eba"/><g stroke="#ddd9f6" stroke-linecap="round" stroke-width="5"><path d="M95 57h54M108 77h37M108 96h30M108 115h36"/></g><g fill="none" stroke="#644cdf" stroke-width="2"><circle cx="96" cy="77" r="5"/><circle cx="96" cy="96" r="5"/><circle cx="96" cy="115" r="5"/></g><circle cx="96" cy="96" r="3" fill="#644cdf"/></g><circle cx="165" cy="119" r="22" fill="#6de0c1"/><path d="m155 119 7 7 13-15" stroke="#164e4a" stroke-width="5" stroke-linecap="round" fill="none"/><path d="M185 30v16m-8-8h16" stroke="#e9c379" stroke-width="3" stroke-linecap="round"/></svg>`;
let state={tests:[],results:[],policy:[],selected:0,tab:'bank'},draft=null,at=0,preview=false,query='',filter='',timer,importMode='',pending=[],picked=-1;
const blank=()=>({Text:'',Options:['','','',''],CorrectIndex:-1,Topic:'',Explanation:'',Code:'',Latex:'',TextHtml:'',Difficulty:'',Language:''});
const fresh=()=>({Id:uid(),Title:'',Subject:'',ClassName:'',TimeLimitMinutes:20,SingleAttempt:true,ShowReviewAfterFinish:false,Questions:[blank()]});
const sample=()=>({...fresh(),Title:'Sanoq sistemalari',Subject:'Informatika',ClassName:'8-A',TimeLimitMinutes:10,Questions:[
 {...blank(),Text:'Ikkilik sanoq sistemasida 1011 soni o‘nlikda nechaga teng?',Options:['9','10','11','13'],CorrectIndex:2,Topic:'Ikki asosli sonlar',Explanation:'8 + 2 + 1 = 11.'},
 {...blank(),Text:'O‘nlikdagi 14 sonini ikkilik sanoq sistemasiga o‘tkazing.',Options:['1100','1110','1011','1001'],CorrectIndex:1,Topic:'O‘nlikdan ikkilikka'},
 {...blank(),Text:'Uchlik sanoq sistemasida qaysi raqam ishlatilmaydi?',Options:['0','1','2','3'],CorrectIndex:3,Topic:'Sanoq asoslari'}]});
function toast(message,error=false){
 if(!message)return;const el=$('toast');el.textContent=message;el.hidden=false;el.className=error?'error':'';clearTimeout(timer);timer=setTimeout(()=>el.hidden=true,error?7500:4000);
}
function show(html){$('dialogBody').innerHTML=html;if(!modal.open)modal.showModal()}
function remember(){if(draft)try{localStorage.setItem('draft1',JSON.stringify(draft))}catch{toast('Qoralama saqlanmadi. Xotirani tekshiring.',true)}}
function recover(){try{return JSON.parse(localStorage.getItem('draft1'))}catch{return null}}
function closeDraft(clear=false){if(clear)localStorage.removeItem('draft1');else remember();draft=null;preview=false;at=0}
const themeLabel=()=>state.dark?'☀  Kun':'☾  Tun';
const themeButton=()=>host?'':btn('theme',themeLabel(),'sm','','','Kun yoki tun rejimiga o‘tish');
function applyTheme(dark){
 state.dark=!!dark;
 document.documentElement.classList.toggle('dark',state.dark);
 document.querySelectorAll('[data-act="theme"]').forEach(b=>b.textContent=themeLabel());
}
function receive(m){
 if(m.kind==='theme')return applyTheme(m.dark);
 if(m.kind==='notice'||m.kind==='error')return toast(m.notice,m.kind==='error');
 if(m.kind==='reports'){state.results=m.results;if(state.tab==='results'&&!draft)list();if(m.error)toast(m.error,true);return}
 if(m.kind!=='state')return;
 if(m.reset){if(m.notice&&draft)closeDraft(true);else closeDraft();query=filter=''}
 state=m;applyTheme(m.dark);render();toast(m.notice)
}
function send(action,data={}){
 if(host)return host.postMessage({action,...data});
 if(action==='save'||action==='import'){
  const next=[...data.tests,...state.tests.filter(t=>!data.tests.some(x=>x.Id===t.Id))];
  localStorage.setItem('localBank',JSON.stringify(next));state.tests=next;if(draft)closeDraft(true);query=filter='';render();toast('Brauzerda saqlandi.')
 }else if(action==='remove'){state.tests=state.tests.filter(t=>t.Id!==data.id);localStorage.setItem('localBank',JSON.stringify(state.tests));render()}
 else if(action==='export'){let a=document.createElement('a');a.href=URL.createObjectURL(new Blob([data.csv?'\ufeff':'',data.text],{type:'text/plain'}));a.download=data.csv?'savollar.csv':'testlar.json';a.click();setTimeout(()=>URL.revokeObjectURL(a.href),1000)}
}
const match=(...parts)=>parts.join(' ').toLocaleLowerCase().includes(query.trim().toLocaleLowerCase());
function render(){
 if(draft)return editor();
 const bank=state.tab==='bank';
 const choices=[...new Set((bank?state.tests:state.results).map(t=>t.ClassName).filter(Boolean))].sort();
 if(!choices.includes(filter))filter='';
 app.innerHTML=`${!host?'<div class="tabs"><b>ClassroomGuard</b> · Mustaqil muharrir. Testlar faqat shu brauzerda saqlanadi.</div>':''}
 <header><div><h1>${bank?'Testlar bazasi':'Natijalar'}</h1><p>${bank?'Test tuzing, tekshiring va o‘quvchilarga biriktiring.':'Topshirilgan testlar va har bir urinish uchun PDF hisobot.'}</p></div>
 <div class="actions">${themeButton()}${bank?btn('import','Fayl yuklash','','upload')+btn('new','Yangi test','primary','add'):btn('reload','Yangilash','','refresh')+btn('folder','PDF papkasi','primary','folder')}</div></header>
 ${bank?`<section class="hero"><div><div class="eyebrow">${host?'SINF  /  '+state.selected+' TA KOMPYUTER TANLANGAN':'SAVOLLAR BILAN ISHLASH'}</div>
 <h2>${state.tests.length?state.tests.length+' ta test · '+state.tests.reduce((a,t)=>a+t.Questions.length,0)+' ta savol':'Birinchi testingizni yarating'}</h2>
 <p>${state.selected?'Kerakli testdagi “Biriktirish” tugmasini bosing.':host?'Test yuborish uchun avval Sinf sahifasida kompyuterlarni belgilang.':'CSV yoki JSON yuklang. Tayyor testni JSON sifatida saqlang.'}</p>
 ${btn('template','CSV namunasi','sm','paper')}${btn('sample','Namunani ochish','sm','eye')}${state.policy.length?btn('fromPolicy','Qoidalardan olish','sm'):''}</div>${art}</section>`:'<div id="stats" class="summary"></div>'}
 ${bank&&recover()?`<div class="panel head"><div><b>Saqlanmagan qoralama</b><p>${esc(recover().Title||'Yangi test')}</p></div><div class="actions">${btn('resume','Davom ettirish','subtle')+btn('discard','O‘chirish','quiet danger')}</div></div>`:''}
 <div class="bar"><h2 id="count"></h2><div class="actions"><input id="query" type="search" aria-label="Qidirish" placeholder="${bank?'Test nomi yoki fan':'Ism, sana, test yoki PC'}" value="${esc(query)}"><select aria-label="Sinf" id="filter"><option value="">Barcha sinflar</option>${choices.map(v=>`<option ${filter===v?'selected':''}>${esc(v)}</option>`).join('')}</select></div></div>
 <div id="items" class="${bank?'grid':''}"></div><footer>ClassroomGuard &nbsp; · &nbsp; Muhammadiev Jahongirxon</footer>`;
 $('query').oninput=e=>{query=e.target.value;list()};$('filter').onchange=e=>{filter=e.target.value;list()};list()
}
function list(){
 const bank=state.tab==='bank',source=bank?state.tests:state.results;
 const items=source.filter(t=>(!filter||filter===t.ClassName)&&match(t.Title,t.Subject,t.ClassName,t.Pc,t.Name,t.Date,...(t.Questions||[]).map(q=>q.Text)));
 $('count').textContent=(bank?'Testlar':'Urinishlar')+' ('+items.length+')';
 if(!bank){
  const graded=items.filter(t=>Number.isInteger(t.Total)&&t.Total>0&&Number.isInteger(t.Score));
  const avg=graded.reduce((s,t)=>s+t.Score/t.Total*100,0)/Math.max(1,graded.length);
  const skipped=items.every(t=>Number.isInteger(t.Skipped)&&t.Skipped>=0)?items.reduce((s,t)=>s+t.Skipped,0):'—';
  $('stats').innerHTML=[['Urinishlar',items.length],['O‘rtacha natija',graded.length?avg.toFixed(1)+'%':'—'],['Javobsiz savollar',skipped]].map(([k,v])=>`<div class="panel"><p>${k}</p><b>${v}</b></div>`).join('')
 }
 $('items').innerHTML=items.map(t=>{
  const i=source.indexOf(t);
  if(!bank)return `<section class="result"><div><b>${esc(t.Name)}</b><small>${esc(t.Pc)} · ${esc(t.ClassName)}</small></div><div><b>${esc(t.Title)}</b><small>${t.Legacy?'Boshlangan · ':''}${esc(t.Date)}</small></div><div class="score"><span class="chip mint">${t.Total>0&&Number.isInteger(t.Score)?Math.round(t.Score/t.Total*100)+'%':'—'}</span><small>${esc(t.Score??'—')} / ${esc(t.Total??'—')}</small></div>${btn('pdf','PDF','sm','paper',i)}</section>`;
  return `<article class="tile"><div class="head"><span class="chip ${i%2?'mint':''}">${esc(t.Subject||'Umumiy')} · ${esc(t.ClassName||'Barcha sinflar')}</span>${btn('more','','sm quiet','more',i,'Test amallari')}</div><h3>${esc(t.Title)}</h3>
  <div class="meta"><span>${icon('paper')}${t.Questions.length} savol</span><span>${icon('clock')}${t.TimeLimitMinutes?t.TimeLimitMinutes+' daq':'Cheksiz'}</span><span>${t.SingleAttempt?'1 urinish':'Qayta topshirish'}</span></div>
  <div class="actions">${btn('edit','Tahrirlash','sm','edit',i)}${btn('view','','sm','eye',i,'Ko‘rib chiqish')}${host?btn('assign','Biriktirish','subtle sm','send',i):btn('export','JSON','subtle sm','paper',i)}</div></article>`
 }).join('')||`<div class="empty">${icon('paper')}<h3>${query||filter?'Hech narsa topilmadi':bank?'Bazada test yo‘q':'Natijalar hali kelmadi'}</h3><p>${query||filter?'Qidiruv yoki sinf filtrini o‘zgartiring.':bank?'Savollarni qo‘lda kiriting yoki CSV va JSON faylidan yuklang.':'O‘quvchi testni topshirgach, kompyuterlar tarmoqqa ulanganda natija avtomatik keladi.'}</p>${query||filter?btn('clear','Filtrlarni tozalash'):bank?btn('new','Test yaratish','subtle','add'):''}</div>`
}
function qError(q){
 if(typeof q.Text!=='string'||!q.Text.trim()||q.Text.length>4000)return 'Savol matnini kiriting (1–4000 belgi).';
 if(!Array.isArray(q.Options)||q.Options.length<2||q.Options.length>8||q.Options.some(v=>typeof v!=='string'||!v.trim()||v.length>2000))return '2–8 ta javob variantini to‘ldiring. Bo‘sh variantni olib tashlang.';
 if(new Set(q.Options.map(v=>v.trim().toLowerCase())).size!==q.Options.length)return 'Variantlar bir xil bo‘lishi mumkin emas.';
 if(!Number.isInteger(q.CorrectIndex)||q.CorrectIndex<0||q.CorrectIndex>=q.Options.length)return 'To‘g‘ri javobni belgilang.';
 return ''
}
function validate(t){
 if(!t.Title?.trim()||t.Title.length>200)throw Error('Test nomini kiriting (1–200 belgi).');
 if(!Number.isInteger(t.TimeLimitMinutes)||t.TimeLimitMinutes<0||t.TimeLimitMinutes>180)throw Error('Vaqt 0–180 daqiqa bo‘lishi kerak.');
 if(!Array.isArray(t.Questions)||!t.Questions.length||t.Questions.length>200)throw Error('Testda 1–200 ta savol bo‘lsin.');
 t.Questions.forEach((q,i)=>{let reason=qError(q);if(reason)throw Error((i+1)+'-savol. '+reason)})
}
function openDraft(t,look=false){
 if(recover()&&!confirm('Oldingi qoralama almashtirilsinmi?'))return;
 draft=structuredClone(t);at=0;preview=look;editor();window.scrollTo(0,0)
}
const field=(obj,key,label,max,area=false)=>`<label>${label}${area?`<textarea rows="2" data-key="${key}" maxlength="${max}">${esc(obj[key])}</textarea>`:`<input data-key="${key}" maxlength="${max}" value="${esc(obj[key])}">`}</label>`;
function editor(){
 const t=draft,q=t.Questions[at],n=t.Questions.length;
 const nav=`<div class="question-nav">${t.Questions.map((v,i)=>btn('jump',i+1,i===at?'primary':qError(v)?'':'done','',i)).join('')}${!preview&&n<200?btn('addQ','Savol','subtle','add'):''}</div>`;
 app.innerHTML=`<header><div class="row">${btn('back','','','back','','Bazaga qaytish')}<h2>${preview?'O‘quvchi ko‘rinishi':'Test muharriri'}</h2></div><div class="actions">${themeButton()}${btn('toggle',preview?'Tahrirlash':'Ko‘rish','',preview?'edit':'eye')}${btn('save','Saqlash','primary','check')}</div></header>
 ${preview?`<div class="panel"><h2>${esc(t.Title)}</h2><p>${esc(t.ClassName)} · ${esc(t.Subject)} · ${n} savol · ${t.TimeLimitMinutes?t.TimeLimitMinutes+' daqiqa':'Vaqt cheklanmagan'}</p></div>${nav}<div class="paper"><b class="chip">${at+1} / ${n}</b><div class="preview">${esc(q.Text)}${q.Code?'<pre>'+esc(q.Code)+'</pre>':''}${q.Latex?'<pre>'+esc(q.Latex)+'</pre>':''}${q.Options.map((v,i)=>`<label class="option"><input type="radio" name="peek">${String.fromCharCode(65+i)}. ${esc(v)}</label>`).join('')}</div><p>Sinov ko‘rinishi · javoblar hisoblanmaydi. Formula va formatlangan matn o‘quvchi ilovasida to‘liq ko‘rinadi.</p></div>`:`
 <div class="panel" id="test"><div class="fields">${field(t,'Title','Test nomi',200)}${field(t,'Subject','Fan',120)}${field(t,'ClassName','Sinf',80)}<label>Daqiqa (0 = ∞)<input type="number" data-key="TimeLimitMinutes" min="0" max="180" value="${t.TimeLimitMinutes}"></label></div>
 <div class="checks row"><label><input data-key="SingleAttempt" type="checkbox" ${t.SingleAttempt?'checked':''}>Bitta urinish</label><label><input type="checkbox" data-key="ShowReviewAfterFinish" ${t.ShowReviewAfterFinish?'checked':''}>Yakunida javoblarni ko‘rsatish</label>${btn('append','Savollar yuklash','sm subtle','upload')}</div></div>
 ${nav}<section class="paper"><div class="head"><h2>${at+1}-savol <small>/ ${n}</small></h2><div class="actions">${at?btn('left','←','sm','','','Oldinga surish'):''}${at<n-1?btn('right','→','sm','','','Orqaga surish'):''}${btn('dupQ','Nusxa','sm','copy')}${n>1?btn('delQ','O‘chirish','sm quiet danger'):''}</div></div>
 ${field(q,'Text','Savol matni',4000,true)}
 <p>To‘g‘ri javob yonidagi doirani belgilang.</p>
 ${q.Options.map((v,i)=>`<div class="option"><input name="answer" type="radio" aria-label="${i+1}-variant to‘g‘ri" data-answer="${i}" ${i===q.CorrectIndex?'checked':''}><b>${String.fromCharCode(65+i)}</b><input type="text" aria-label="${i+1}-variant" maxlength="2000" data-option="${i}" value="${esc(v)}">${q.Options.length>2?btn('delOpt','','quiet sm','close',i,'Variantni o‘chirish'):''}</div>`).join('')}
 ${q.Options.length<8?btn('addOpt','Variant qo‘shish','sm quiet','add'):''}
 <details><summary>Mavzu, izoh, kod va formula</summary>${field(q,'Topic','Mavzu',120)+field(q,'Difficulty','Qiyinlik',40)+field(q,'Explanation','Javob izohi',8000,true)+field(q,'Language','Dasturlash tili',40)+field(q,'Code','Kod',12000,true)+field(q,'Latex','LaTeX formulasi',4000,true)+field(q,'TextHtml','Formatlangan matn (HTML, ixtiyoriy)',12000,true)}</details>
 <div class="bottom head"><small>O‘zgarishlar qoralamada saqlanadi</small>${at===n-1&&n<200?btn('addQ','Keyingi savol','subtle','add'):at<n-1?btn('jump','Keyingi →','subtle','',at+1):''}</div></section>`}`;
 app.oninput=e=>{
  const el=e.target,d=el.dataset;
  if(d.key)(el.closest('#test')?t:q)[d.key]=el.type==='checkbox'?el.checked:el.type==='number'?el.valueAsNumber:el.value;
  else if(d.option!=null)q.Options[+d.option]=el.value;
  else if(d.answer!=null)q.CorrectIndex=+d.answer;else return;
  remember()
 }
}
const csvDemo='Savol,A,B,C,D,Javob,Mavzu,Izoh\r\n"1011 ikkilik soni o‘nlikda nechaga teng?",9,10,11,13,C,Sanoq sistemalari,8 + 2 + 1 = 11\r\n"Bir bayt necha bit?",2,4,8,16,C,Axborot hajmi,1 bayt = 8 bit\r\n';
function csvQuestions(text){
 const sep=['\t',';',','].sort((a,b)=>text.split(/\r?\n/)[0].split(b).length-text.split(/\r?\n/)[0].split(a).length)[0];
 let rows=[],row=[],cell='',quoted=false;
 for(let i=0;i<=text.length;i++){
  let c=text[i]??'\n';
  if(c==='"'){if(quoted&&text[i+1]==='"'){cell+='"';i++}else quoted=!quoted}
  else if(!quoted&&(c===sep||c==='\n'||c==='\r')){
   row.push(cell.trim());cell='';
   if(c!==sep){if(row.some(Boolean))rows.push(row);row=[];if(c==='\r'&&text[i+1]==='\n')i++}
  }else cell+=c
 }
 if(quoted)throw Error('CSV ichida qo‘shtirnoq yopilmagan.');
 const keys=(rows.shift()||[]).map(k=>k.toLowerCase());
 if(!['savol','a','b','javob'].every(k=>keys.includes(k))||new Set(keys).size!==keys.length)throw Error('CSV sarlavhalarini tekshiring. Namuna faylidan foydalaning.');
 return rows.map((r,index)=>{
  if(r.length!==keys.length)throw Error((index+2)+'-qatordagi ustunlar sonini tekshiring.');
  const v=k=>r[keys.indexOf(k)]??'',options=[...'abcdefgh'].map(v);
  while(options.length&&!options.at(-1))options.pop();
  const key=v('javob').toUpperCase(),q={...blank(),Text:v('savol'),Options:options,CorrectIndex:/^[A-H]$/.test(key)?key.charCodeAt(0)-65:-1,Topic:v('mavzu'),Explanation:v('izoh')};
  if(qError(q))throw Error((index+2)+'-qator. '+qError(q));return q
 })
}
function canonical(o,base){
 if(!o||typeof o!=='object'||Array.isArray(o))throw Error('JSON obyektini tekshiring.');
 const keys=Object.keys(base);
 for(const [k,v] of Object.entries(o)){
  const target=keys.find(x=>x.toLowerCase()===k.toLowerCase());
  if(target)base[target]=v
 }
 return base
}
function parseUpload(raw,name){
 raw=raw.replace(/^\ufeff/,'');
 let arr=/\.json$/i.test(name)?JSON.parse(raw):csvQuestions(raw);
 if(!Array.isArray(arr))arr=[arr];
 if(!arr.length)throw Error('Faylda savol yo‘q.');
 const packages=arr[0]&&Object.keys(arr[0]).some(k=>k.toLowerCase()==='questions');
 if(!packages)arr=[{Title:name.replace(/\.[^.]+$/,''),Questions:arr}];
 if(arr.length>100)throw Error('Bir marta 100 tagacha test yuklang.');
 const tests=arr.map((item,i)=>{
  const t=canonical(item,{...fresh(),SingleAttempt:!packages,Questions:[]});
  if(!Array.isArray(t.Questions))throw Error('Questions ro‘yxati kerak.');
  t.Questions=t.Questions.map(q=>canonical(q,blank()));
  try{validate(t)}catch(err){throw Error((i+1)+'-test. '+err.message)}
  if(!t.Id||typeof t.Id!=='string'||t.Id.length>128)throw Error('Test ID xatosi.');
  return t
 });
 return tests
}
function importDialog(mode){
 importMode=mode;
 show(`<div class="head"><h2>${mode==='append'?'Savollar qo‘shish':'Testlarni yuklash'}</h2>${btn('cancel','','quiet','close','','Yopish')}</div><p>CSV, TSV yoki JSON faylini tanlang. CSV uchun birinchi qatorga ustun nomlarini yozing. Javobni A–H harfi bilan belgilang.</p><div class="hint">Savol, A, B, C, D, Javob, Mavzu, Izoh</div><p>UTF-8 · 2 MB gacha · har bir testda 1–200 savol</p><div class="actions">${btn('file','Faylni tanlash','primary','upload')+btn('template','CSV namunasi','','paper')}</div><p class="errorText" id="uploadError" role="alert"></p>`)
}
function propose(data){
 pending=structuredClone(data);
 if(importMode!=='append'){
  const used=new Set(state.tests.map(t=>t.Id));if(recover())used.add(recover().Id);
  pending.forEach(t=>{if(used.has(t.Id)){t.Id=uid();t.Title=t.Title.slice(0,190)+' (nusxa)'}used.add(t.Id)})
 }
 const count=pending.reduce((a,t)=>a+t.Questions.length,0);
 if(importMode==='append'&&draft.Questions.length+count-(isEmpty()?1:0)>200)throw Error('Jami 200 tadan ko‘p savol bo‘ladi.');
 show(`<h2>${count} ta savol topildi</h2>${pending.map(t=>`<p><b>${esc(t.Title)}</b> · ${t.Questions.length} savol</p>`).join('')}
 <p>${importMode==='append'?'Savollar joriy testga qo‘shiladi.':'Bir xil ID topilsa, alohida nusxa yaratiladi.'}</p><div class="actions">${btn('accept',importMode==='append'?'Savollarni qo‘shish':'Bazaga saqlash','primary','check')+btn('cancel','Bekor qilish')}</div>`)
}
function isEmpty(){return draft.Questions.length===1&&JSON.stringify(draft.Questions[0])===JSON.stringify(blank())}
$('upload').onchange=async e=>{
 const f=e.target.files[0];if(!f)return;
 try{
  if(f.size>2_000_000)throw Error('Fayl 2 MB dan katta.');
  const text=new TextDecoder('utf-8',{fatal:true}).decode(await f.arrayBuffer());
  propose(parseUpload(text,f.name))
 }catch(err){if($('uploadError'))$('uploadError').textContent=err.message;else toast(err.message,true)}
 finally{e.target.value=''}
};
function action(a,i){
 const t=state.tests[i],q=draft?.Questions[at],qs=draft?.Questions;
 if(modal.open&&!['template','file'].includes(a))modal.close();
 switch(a){
  case 'theme':
   applyTheme(!state.dark);
   try{localStorage.setItem('cgTheme',state.dark?'dark':'light')}catch{toast('Rejim faqat ushbu oynada amal qiladi.')}
   return;
  case 'cancel':return;
  case 'clear':query=filter='';return render();
  case 'new':return openDraft(fresh());
  case 'sample':return openDraft(sample());
  case 'resume':draft=recover();at=0;return editor();
  case 'discard':if(confirm('Qoralama o‘chirilsinmi?')){closeDraft(true);render()}return;
  case 'edit':case 'view':return openDraft(t,a==='view');
  case 'back':closeDraft();return render();
  case 'toggle':preview=!preview;return editor();
  case 'save':
   try{validate(draft)}catch(err){let ix=qs.findIndex(q=>qError(q));if(ix>=0)at=ix;preview=false;editor();throw err}
   return send('save',{tests:[draft]});
  case 'jump':at=i;editor();window.scrollTo(0,0);return;
  case 'addQ':case 'dupQ':
   if(qs.length>=200)throw Error('Ko‘pi bilan 200 ta savol.');
   qs.splice(++at,0,a==='addQ'?blank():structuredClone(q));break;
  case 'left':case 'right':{let next=at+(a==='left'?-1:1);[qs[at],qs[next]]=[qs[next],qs[at]];at=next;break}
  case 'delQ':if(!confirm('Savol olib tashlansinmi?'))return;qs.splice(at,1);at=Math.min(at,qs.length-1);break;
  case 'addOpt':q.Options.push('');break;
  case 'delOpt':q.Options.splice(i,1);if(q.CorrectIndex===i)q.CorrectIndex=-1;else if(q.CorrectIndex>i)q.CorrectIndex--;break;
  case 'template':return send('export',{csv:true,text:csvDemo});
  case 'export':return send('export',{csv:false,text:JSON.stringify([t],null,2)});
  case 'append':case 'import':return importDialog(a);
  case 'fromPolicy':importMode='import';return propose(state.policy);
  case 'file':return $('upload').click();
  case 'accept':
   if(importMode!=='append')return send('import',{tests:pending});
   if(isEmpty())qs.pop();at=qs.length;qs.push(...pending.flatMap(t=>t.Questions));break;
  case 'more':return show(`<div class="head"><h2>Test amallari</h2>${btn('cancel','','quiet','close','','Yopish')}</div><p>${esc(t.Title)}</p><div class="actions">${btn('copy','Nusxa olish','','copy',i)+btn('export','JSON saqlash','','paper',i)+(host?btn('stage','Qoidalarga qo‘shish','','add',i):'')+btn('remove','Bazadan o‘chirish','danger','close',i)}</div>`);
  case 'copy':return openDraft({...t,Id:uid(),Title:t.Title.slice(0,190)+' (nusxa)'});
  case 'remove':if(confirm('«'+t.Title+'» bazadan o‘chirilsinmi? Biriktirilgan test va natijalar saqlanadi.'))send(a,{id:t.Id});return;
  case 'stage':case 'assign':return send(a,{id:t.Id});
  case 'pdf':return send(a,{id:state.results[i].Id});
  case 'reload':case 'folder':return send(a);
  default:return
 }
 remember();editor()
}
document.addEventListener('click',e=>{const b=e.target.closest('button[data-act]');if(!b)return;try{action(b.dataset.act,Number(b.dataset.i))}catch(err){toast(err.message,true)}});
document.addEventListener('keydown',e=>{
 if(modal.open||!draft)return;
 if(e.key==='Escape'){if(preview){preview=false;editor()}else{closeDraft();render()}}
 if((e.ctrlKey||e.metaKey)&&e.key.toLowerCase()==='s'){e.preventDefault();try{action('save')}catch(err){toast(err.message,true)}}
});
if(host){document.body.classList.add('native');host.addEventListener('message',e=>receive(e.data));send('ready')}
else{
 try{
  const preference=localStorage.getItem('cgTheme');
  applyTheme(preference?preference==='dark':matchMedia('(prefers-color-scheme: dark)').matches);
  const bank=JSON.parse(localStorage.getItem('localBank')||'[]');
  if(!Array.isArray(bank)||bank.some(t=>!t||!Array.isArray(t.Questions)))throw Error();
  state.tests=bank;
 }catch{toast('Mahalliy baza ochilmadi. Brauzer saqlash sozlamalarini tekshiring.',true)}
 render()
}
