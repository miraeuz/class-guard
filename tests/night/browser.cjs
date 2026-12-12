const {chromium}=require('playwright'), path=require('path'), {pathToFileURL}=require('url');
const url=file=>pathToFileURL(path.resolve(__dirname,'../..',file)).href;
(async()=>{
 const b=await chromium.launch({executablePath:process.env.CHROMIUM_EXECUTABLE||undefined,args:['--no-sandbox']});
 try{
  const p=await b.newPage({viewport:{width:1152,height:800},colorScheme:'light'}),errors=[];
  p.setDefaultTimeout(4500);
  p.setDefaultNavigationTimeout(30000);
  p.on('pageerror',e=>errors.push(e.message));
  p.on('console',m=>{if(m.type()==='error')errors.push(m.text())});
  let n=0;
  const ok=(v,label)=>{if(!v)throw Error(label);console.log('PASS '+label);n++};
  const act=a=>p.locator('[data-act="'+a+'"]').first().click();
  const dark=()=>p.locator('html').evaluate(e=>e.classList.contains('dark'));
  const fits=()=>p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth);
  async function colors(selector,label){
   const ratios=await p.locator(selector).evaluateAll(nodes=>{
    const rgb=s=>s.match(/[.\d]+/g).map(Number);
    const lum=v=>v.slice(0,3).map(z=>z/255).map(c=>c<=.04045?c/12.92:((c+.055)/1.055)**2.4).reduce((s,c,i)=>s+c*[.2126,.7152,.0722][i],0);
    return nodes.filter(e=>e.getClientRects().length).map(e=>{
     let bg;
     for(let a=e;a;a=a.parentElement){bg=rgb(getComputedStyle(a).backgroundColor);if(bg.length===3||bg[3]===1)break}
     const fg=rgb(getComputedStyle(e).color);
     const [x,y]=[lum(fg),lum(bg)].sort((a,b)=>a-b);return (y+.05)/(x+.05)
    });
   });
   ok(ratios.length&&Math.min(...ratios)>=4.5,label+' '+Math.min(...ratios).toFixed(2));
  }
  const editor=process.argv[2]?pathToFileURL(path.resolve(process.argv[2])).href:url('src/Admin.Windows/Studio/index.html');
  await p.goto(editor);await act('theme');ok(await dark(),'night mode on');
  await p.reload();ok(await dark(),'theme preserved on reload');
  await act('sample');const name=p.locator('[data-key="Title"]');
  await name.fill('Informatika · 8-sinf');await act('theme');
  ok(!await dark()&&await name.inputValue()==='Informatika · 8-sinf','live draft preserved on day switch');
  await colors('[data-key="Title"],button.primary','day fields and actions');
  await act('theme');await colors('[data-key="Title"],button.primary,textarea','night fields and actions');
  await p.screenshot({path:'night-editor.png'});
  await act('toggle');const answer=p.locator('input[name=peek]').nth(1);await answer.check();
  await colors('.option:has(input:checked)','selected answer');await act('theme');await act('theme');
  ok(await answer.isChecked(),'answer preserved on two theme changes');
  await p.screenshot({path:'night-preview.png'});
  for(const w of [390,768,1280]){await p.setViewportSize({width:w,height:800});ok(await fits(),'preview fits '+w)}
  await act('toggle');await act('save');await p.locator('.tile').first().waitFor();
  await p.screenshot({path:'night-bank.png'});await act('import');
  await colors('dialog h2,dialog button.primary','night import dialog');
  await p.keyboard.press('Escape');ok(!await p.locator('dialog').isVisible(),'dialog closes');
  await p.addInitScript(()=>{window.chrome=window.chrome||{};window.chrome.webview={addEventListener:(_,fn)=>window.pushTheme=dark=>fn({data:{kind:'theme',dark}}),postMessage:()=>{}}});
  await p.goto(url('src/StudentShell.Windows/Learning/index.html')+'#lesson/1');
  await p.evaluate(()=>pushTheme(true));ok(await dark(),'student receives host theme');
  await act('start-practice');await colors('#c-dialog-confirm,#c-student','student dialog');
  await p.fill('#c-student','QA Test');await p.click('#c-dialog-confirm');await p.locator('#c-clock').waitFor();
  const choice=p.locator('input[name=q0]').first();await choice.check();await colors('.c-option:has(input:checked),.c-option','night student options');
  await p.screenshot({path:'night-student.png'});await p.evaluate(()=>pushTheme(false));
  ok(!await dark()&&await choice.isChecked(),'practice selection preserved');
  await colors('.c-option:has(input:checked),.c-option','day student options');
  await p.evaluate(()=>pushTheme(true));await act('finish');await p.click('#c-dialog-confirm');
  await p.locator('.c-result-score').waitFor();await colors('.c-result-score','practice result contrast');
  ok(!errors.length,'runtime and CSP errors: '+errors.join(' '));
  console.log('ALL '+n+' NIGHT CHECKS PASSED');
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
