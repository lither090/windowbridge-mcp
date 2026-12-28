'use strict';
// Local synthetic windows only. The launcher never targets an existing app.
const assert=require('node:assert/strict');
const {spawnSync}=require('node:child_process');
const {setTimeout:delay}=require('node:timers/promises');
const {randomBytes}=require('node:crypto');
const fs=require('node:fs'),os=require('node:os'),path=require('node:path');
const {client,launch}=require('./transport.cjs');
const bin=file=>path.join(__dirname,'..','build',file+'.exe');
const key=randomBytes(16).toString('hex');
const sandbox=path.join(os.tmpdir(),'teamsilver-test-'+key);
const active=new Set(),opened=new Set();
function ok(r){assert.equal(r.ok,true,r.code);return r;}
async function app(name,fn){
  const exe=bin(name);
  if(!fs.existsSync(exe))throw Error('Run node build.cjs first.');
  const p=launch(exe,['--test-only']);
  active.add(p);
  try{
    if(!p.pid)throw Error('Could not open test fixture.');
    await delay(900);
    assert.equal(p.exitCode,null);
    await fn(String(p.pid));
  }finally{if(p.exitCode===null&&p.signalCode===null)p.kill();active.delete(p);}
}
async function connection(pid,flags=[],label='same',production=false){
  const c=client(production?null:key,['--allow',pid,'--client',label,...flags]);
  opened.add(c);c.tools=await c.init();return c;
}
async function close(...clients){
  for(const c of clients){await c.close();opened.delete(c);}
}
async function windows(c,pid,n) {
  for(let i=0;i<8;i++){
    const r=ok(await c.read('list',{filter:pid}));
    if(r.total===n&&r.windows.every(w=>String(w.pid)===pid))return Object.fromEntries(r.windows.map(w=>[w.title,w.token]));
    await delay(180);
  }
  throw Error('Fixture window count mismatch.');
}
async function inspect(c,target,q='',extra={}){return ok(await c.read('inspect',{target,q,...extra}));}
async function control(c,target,label,op){
  const r=await inspect(c,target,label,{actionsOnly:true});
  const x=r.items.filter(e=>e.label===label&&e.actions.includes(op));
  assert.equal(x.length,1,'Expected one '+label+' supporting '+op);
  return x[0].id;
}
async function act(c,target,label,op,extra={}) {
  return c.act(op,{target,id:await control(c,target,label,op),...extra});
}
async function lab(pid) {
  const [a,b,c,view]=await Promise.all([
    connection(pid,['--actions','--images']),connection(pid,['--actions']),
    connection(pid,['--actions'],'other'),connection(pid,['--title','BridgeLab A'],'reader')
  ]);
  assert.deepEqual(view.tools.map(t=>t.name),['window_read']);
  assert.equal(a.tools.length,2);
  assert.equal((await view.raw('tools/call',{name:'window_act',arguments:{op:'pause'}})).error.code,-32602);
  assert.equal(ok(await view.read('list',{filter:'notepad'})).total,0);
  assert.equal(ok(await view.read('list',{filter:String(process.pid)})).total,0);
  const [wa,wb,wc,v]=await Promise.all([windows(a,pid,3),windows(b,pid,3),windows(c,pid,3),windows(view,pid,1)]);
  const A=wa['BridgeLab A'],B=wb['BridgeLab B'],a2=wb['BridgeLab A'],a3=wc['BridgeLab A'];
  assert(A&&B&&a2&&a3&&v['BridgeLab A']);assert.equal(new Set([A,a2,a3]).size,3);
  assert.equal((await b.read('inspect',{target:A})).code,'READ_FIRST');
  assert.equal((await b.read('preview',{target:B,crop:[0,0,20,20]})).code,'NO_PREVIEW');
  const readonly=await inspect(view,v['BridgeLab A'],'',{values:true});
  assert(readonly.items.every(i=>!i.actions.length));assert(!JSON.stringify(readonly).includes('DO_NOT_DISPLAY_DUMMY'));
  const blank=await inspect(a,A,'wb:any Count|Preview option');
  assert(blank.items.length>=2);
  const same=await inspect(a,A,'wb:any Count|Preview option',{diff:true});
  assert.equal(same.diff,'unchanged');assert.equal(same.items.length,0);
  const pic=ok(await a.read('preview',{target:A,crop:[0,0,180,60]}));
  assert.equal(pic.png.readUInt32BE(16),180);assert.equal(pic.png.readUInt32BE(20),60);
  console.log('PASS  Read-only profile, process and title scope, filtered diff and 180x60 crop');
  const x=await control(a,A,'Count','invoke');
  const y=await control(b,B,'Count','invoke');
  assert.equal((await b.act('invoke',{target:B,id:x})).code,'READ_FIRST');
  const x2=await control(b,B,'Count','invoke');assert.equal(y,x2);
  const pair=await Promise.all([a.act('invoke',{target:A,id:x}),b.act('invoke',{target:B,id:y})]);
  pair.forEach(ok);
  assert.equal((await a.act('invoke',{target:A,id:x})).code,'READ_FIRST');
  assert.equal((await inspect(a,A,'A COUNT 1')).total,1);
  assert.equal((await inspect(b,B,'B COUNT 1')).total,1);
  assert.equal((await inspect(a,wa['BridgeLab COVER'],'COVER READY')).total,1);
  for(const [conn,target] of [[b,a2],[c,a3]]){
    const held=await act(conn,target,'Count','invoke');
    assert.deepEqual([held.code,held.phase],['OTHER_CLIENT_BUSY','before']);
  }
  assert.equal((await inspect(a,A,'A COUNT 1')).total,1);
  console.log('PASS  Two clients with the same name, a third with another name, independent windows and a guarded handoff');
  assert.equal(ok(await a.act('pause')).paused,true);
  assert.equal((await b.read('list',{filter:pid})).code,'PAUSED');
  const stopped=ok(await view.read('status'));
  assert.equal(stopped.paused,true);
  assert.equal(stopped.client,'reader');
  assert.equal(stopped.version,require('../package.json').version);
  const resume=spawnSync(bin('WindowBridge.Agent'),['resume'],{env:{...process.env,TSWB_TEST:key,TMP:os.tmpdir()},windowsHide:true,encoding:'utf8'});
  assert.equal(resume.status,0);assert.equal(ok(await b.read('status')).paused,false);
  assert.equal((await a.read('inspect',{target:A})).code,'READ_FIRST');
  const again=(await windows(a,pid,3))['BridgeLab A'];
  assert.notEqual(again,A);
  assert.equal((await act(a,again,'Preview option','toggle')).code,'VERIFIED');
  console.log('PASS  Isolated pause, local resume and toggle read-back');
  await close(a,b,c,view);
}
async function forms(pid) {
  const c=await connection(pid,['--actions']);
  const m=await windows(c,pid,2),a=m['FormLab A'],b=m['FormLab B'];
  const edit='Public draft',send='Send draft',view='Preview draft',draft='우리의 창 · Shared PC ✓';
  const check=async(target,field,button,text,expected,state)=>{
    const q='wb:form '+field+'\n'+button+'\n'+text;
    const r=await c.read('inspect',{target,q});
    for(const secret of [draft,'SYNTHETIC_DO_NOT_PRINT','row 1',edit,'Initial A','Initial B',view,send,'"items"','"id"'])
      assert(!JSON.stringify(r).includes(secret),'A comparison leaked data.');
    if(!state)assert.equal(r.code,expected);
    else assert.deepEqual([ok(r).comparison,r.button],[expected,state]);
  };
  await check(a,edit,send,'Initial A','MATCH','DISABLED');
  await check(b,edit,view,'Initial A','DIFFERENT','ENABLED');
  const refusal=await act(c,a,edit,'set',{text:draft});
  assert.equal(refusal.code,'DRAFT_PRESENT');assert.equal(refusal.phase,'before');
  await check(a,edit,send,'Initial A','MATCH','DISABLED');
  const set=ok(await act(c,a,edit,'set',{text:draft,replace:true}));
  assert.equal(set.verified,'VALUE_ONLY');
  const id=await control(c,a,edit,'set');
  const byId=await inspect(c,a,'wb:form-id '+id+'\n'+send+'\n'+draft);
  assert.deepEqual([byId.comparison,byId.button],['MATCH','DISABLED']);
  await check(b,edit,send,'Initial B','MATCH','DISABLED');
  await check(a,edit,'Duplicate',draft,'MATCH','AMBIGUOUS');
  await check(a,edit,'No button',draft,'MATCH','MISSING');
  await check(a,'Lines',view,'row 1\nrow 2','LINEBREAKS','ENABLED');
  await check(a,'Large',view,'o'.repeat(8192),'MATCH','ENABLED');
  await check(a,'Large',view,'o'.repeat(2000),'DIFFERENT','ENABLED');
  await check(a,'Large',view,'o'.repeat(8191)+'p','DIFFERENT','ENABLED');
  for(const [name,code] of [['Private input','NO_MATCH'],['Maybe','AMBIGUOUS'],['Read only','STALE_ELEMENT']])
    await check(a,name,send,draft,code);
  const observer=await connection(pid,['--actions'],'context');
  const w=(await windows(observer,pid,2))['FormLab B'];
  // No draft was edited in B. Only the name next to the button changes.
  const saved=await control(observer,w,'Preview recipient','invoke');
  ok(await act(c,b,'Change recipient','invoke'));
  assert.equal((await inspect(c,b,'Second recipient')).total,1);
  const stale=await observer.act('invoke',{target:w,id:saved});
  assert.equal(stale.code,'STALE_ELEMENT');
  assert.equal((await inspect(observer,w,'B UNTOUCHED')).total,1);
  await close(observer);
  console.log('PASS  A changed adjacent label invalidates a previously inspected button');
  assert.equal((await inspect(c,a,'A UNTOUCHED')).total,1);
  assert.equal((await inspect(c,b,'B UNTOUCHED')).total,1);
  console.log('PASS  Draft preservation, SET value-only, form states, duplicate labels, long edits, password exclusion and no submission');
  await close(c);
}
async function wpf(pid){
  const c=await connection(pid,['--actions']);
  const names=await windows(c,pid,2);
  const w=names['BridgeLab WPF'],dialog=names['BridgeLab Dialog'];assert(w&&dialog);
  const parent=await inspect(c,w,'Only in dialog',{values:true});
  assert.equal(parent.total,0,'Owned dialog content must not appear inside the owner');
  assert.equal((await inspect(c,dialog,'Only in dialog')).total,1);
  const scoped=await connection(pid,['--title','BridgeLab WPF'],'one');
  const root=(await windows(scoped,pid,1))['BridgeLab WPF'];
  assert.equal((await inspect(scoped,root,'Only in dialog')).total,0);
  await close(scoped);
  console.log('PASS  Owned window content is accessible only through the separate window');
  const page=await inspect(c,w,'',{values:true,limit:60});
  assert(!JSON.stringify(page).includes('DO_NOT_DISPLAY_DUMMY'));
  for(const [op,label] of [['set','WPF Test'],['invoke','WPF button'],['toggle','WPF check'],['select','Item 2']]){
    const r=ok(await act(c,w,label,op,op==='set'?{text:'안녕 WPF',replace:true}:{}));
    if(op!=='invoke')assert.equal(r.code,'VERIFIED');
  }
  assert.equal((await inspect(c,w,'WPF clicked')).total,1);
  const row=(await inspect(c,w,'',{limit:60})).items.find(i=>i.actions.includes('down'));
  assert.equal((await c.act('down',{target:w,id:row.id})).code,'VERIFIED');
  console.log('PASS  WPF value, invoke, toggle, selection and scroll');
  await close(c);
}
async function main(){
  await require('./unit.cjs').run();
  assert(!fs.existsSync(sandbox));
  const timing=spawnSync(bin('Timing'),[],{windowsHide:true,stdio:'inherit'});
  assert.equal(timing.status,0,'Run node build.cjs first.');
  // Check the release entry point in status-only mode, without modifying its pause file.
  const status=await connection(String(process.pid),[],'probe',true);
  assert.equal(ok(await status.read('status')).client,'probe');await close(status);
  if(process.argv.includes('--wpf-only'))return app('WpfLab',wpf);
  if(process.argv.includes('--form-only'))return app('FormLab',forms);
  const sharing=require('./sharing.cjs');
  const helpers={ok,connection,windows,inspect,control,act,close,key,bin};
  const quick=process.argv.includes('--sharing-only');
  if(!quick)await app('BridgeLab',lab);
  await app('BridgeLab',pid=>sharing.sharing(pid,helpers));
  await app('BridgeLab',pid=>sharing.drafts(pid,helpers));
  if(quick)return;
  await app('FormLab',forms);
  await app('WpfLab',wpf);
  console.log('PASS  Windows stdio integration tests completed');
}
main().catch(e=>{console.error(e.stack);process.exitCode=1;}).finally(async()=>{
  for(const p of active)if(p.exitCode===null&&p.signalCode===null)p.kill();
  await close(...opened);
  require('../scratch.cjs').clearScratch(sandbox,'test');
});
