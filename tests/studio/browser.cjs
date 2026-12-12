const {chromium}=require('playwright'),fs=require('fs'),path=require('path'),{pathToFileURL}=require('url');
(async()=>{
 const browser=await chromium.launch({executablePath:process.env.CHROMIUM_EXECUTABLE||undefined,args:['--no-sandbox']});
 const p=await browser.newPage({viewport:{width:960,height:735}}), errors=[], requests=[];
 p.setDefaultTimeout(3500);
  p.setDefaultNavigationTimeout(30000);
  p.on('pageerror',e=>errors.push(e.message));p.on('request',r=>{if(!r.url().startsWith('file:'))requests.push(r.url())});p.on('dialog',d=>d.accept());
 let count=0;const check=(v,label)=>{if(!v)throw Error(label);console.log('PASS '+label);count++};
 const loc=s=>p.locator(s),act=a=>loc('[data-act="'+a+'"]').first().click(),field=k=>loc('[data-key="'+k+'"]');
 const url=pathToFileURL(path.resolve(__dirname,'../../src/Admin.Windows/Studio/index.html')).href;
 await p.goto(url);await act('new');await field('Title').fill('Algebra');await field('ClassName').fill('9-A');await field('Subject').fill('Matematika');await field('Text').fill('2+2?');
 for(let i=0;i<4;i++)await loc('[data-option="'+i+'"]').fill(String(i+2));
 await act('save');check((await loc('#toast').innerText()).includes('belgilang'),'no default correct option');
 await loc('[data-answer="2"]').check();await act('addQ');await act('delQ');await act('toggle');check(await loc('.preview label').count()===4,'student preview');await act('save');
 check(await loc('.tile').count()===1,'test creation');
 await act('edit');await field('Title').fill('Algebra II');await p.reload();await act('resume');check(await field('Title').inputValue()==='Algebra II','draft survives reload');await act('save');
 await act('import');const file=async(name,text)=>loc('#upload').setInputFiles({name,mimeType:'text/plain',buffer:Buffer.from(text)});
 await file('bad.csv','Savol,A,B,Javob\nTest,a,b,C');await loc('#uploadError:not(:empty)').waitFor();check((await loc('#uploadError').innerText()).includes('2-qator'),'bad CSV row identified');
 await file('Python.csv','Savol,A,B,Javob,Mavzu\n"Matn, qator\nikki",1,2,B,"Satrlar"');await act('accept');check(await loc('.tile').count()===2,'quoted CSV, newline and comma imported');
 await act('import');await loc('#upload').setInputFiles(path.resolve(__dirname,'../../examples/tests-rich.json'));await act('accept');
 check(await loc('.tile').count()>=3,'existing rich JSON file imported');await act('edit');await act('append');await file('append.tsv','Savol\tA\tB\tJavob\n2+3?\t4\t5\tB');await act('accept');check(await field('Text').inputValue()==='2+3?','TSV appended');await act('save');
 await loc('#query').fill('nothingmatching');check(await loc('.empty').count()===1,'search empty');await act('clear');await loc('#filter').selectOption({label:'9-A'});check(await loc('.tile').count()===1,'class filter');await loc('#filter').selectOption('');
 await act('more');await act('copy');await act('save');check(await loc('.tile').count()>=4,'duplicate');await act('more');await act('remove');check(await loc('.tile').count()>=3,'delete only requested test');
 await p.evaluate(()=>{const cloned=structuredClone(state);cloned.tests[0].Title='<img src=x onerror=alert(1)>';receive({...cloned,kind:'state'})});check(await loc('.tile img').count()===0,'HTML displayed literally');
 await p.reload();const tests=await p.evaluate(()=>state.tests);
 await p.addInitScript(items=>{window.chrome=window.chrome||{};window.calls=[];window.chrome.webview={addEventListener:(_,fn)=>window.deliver=fn,postMessage:m=>{window.calls.push(m);if(m.action==='ready')window.deliver({data:{kind:'state',tab:'bank',tests:items,selected:7,results:[],policy:[],reset:true}})}}},tests);
 await p.reload();await loc('.tile').first().waitFor();await p.screenshot({path:'studio-bank.png',fullPage:true});
 await act('assign');check(await p.evaluate(()=>calls.at(-1).action==='assign'&&calls.at(-1).id===state.tests[0].Id),'assignment uses selected test ID');
 for(let width of [390,535,880,1230]){
  await p.setViewportSize({width,height:760});check(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),'bank width '+width);
  await act('edit');check(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),'editor width '+width);if(width===880)await p.screenshot({path:'studio-editor.png',fullPage:true});await act('back')
 }
 await p.evaluate(()=>deliver({data:{kind:'state',tab:'results',tests:[],policy:[],selected:0,reset:true,dark:true,results:[{Id:'x',Name:'Test Student',Date:'2026-12-07 10:00',Score:3,Total:5,Pc:'PC-07',ClassName:'8-A',Title:'Python'}]}}));
 check((await loc('#stats').innerText()).includes('60.0%'),'filtered result average');await act('pdf');check(await p.evaluate(()=>calls.at(-1).id==='x'&&calls.at(-1).action==='pdf'),'opens report by id');
 check(!/NaN|Infinity|undefined/.test(await p.locator('body').innerText()),'incomplete report displays a dash');
 await p.screenshot({path:'studio-results.png' });check(!errors.length,'no runtime errors '+errors);check(!requests.length,'no external requests');console.log('ALL '+count+' STUDIO CHECKS PASSED');await browser.close()
})().catch(e=>{console.error(e);process.exit(1)})
