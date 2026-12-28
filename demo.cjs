'use strict';
// A small, reproducible demo. Only the new FormLab PID is in scope.
const path=require('node:path'),fs=require('node:fs'),os=require('node:os');
const {randomBytes}=require('node:crypto');
const {performance}=require('node:perf_hooks');
const {setTimeout:delay}=require('node:timers/promises');
const {launch,client}=require('./test/transport.cjs');
const assert=require('node:assert/strict');
const program=path.join(__dirname,'build','FormLab.exe');
const ok=r=>{if(!r.ok)throw Error(r.code);return r;};
const key=randomBytes(16).toString('hex');
const sandbox=path.join(os.tmpdir(),'teamsilver-test-'+key);
async function run(){
  if(!fs.existsSync(program)||!fs.existsSync(path.join(__dirname,'build','WindowBridge.Agent.exe')))
    throw Error('Run node build.cjs first.');
  if(fs.existsSync(sandbox))throw Error('Test folder collision.');
  const p=launch(program,['--test-only']);const clients=[];
  try{
    if(!p.pid)throw Error('Could not start the test windows.');
    await delay(850);
    const pid=String(p.pid);
    for(const label of ['north','south']){
      const c=client(key,['--client',label,'--allow',pid,'--actions']);
      clients.push(c);await c.init();
      for(let tries=0;tries<10;tries++){
        const items=ok(await c.read('list',{filter:pid})).windows;
        if(items.length===2&&items.every(w=>String(w.pid)===pid)){
          c.a=items.find(w=>w.title==='FormLab A')?.token;
          c.b=items.find(w=>w.title==='FormLab B')?.token;
          if(c.a&&c.b)break;
        }
        await delay(200);
      }
      if(!c.a||!c.b)throw Error('Test fixtures not ready.');
    }
    const [north,south]=clients;
    assert.notEqual(north.a,south.a);
    const find=async(c,target,q)=>{
      const rows=ok(await c.read('inspect',{target,q,actionsOnly:true})).items;
      assert.equal(rows.length,1);
      assert.equal(rows[0].label,q);
      assert(rows[0].actions.includes('set'));
      return {target,id:rows[0].id};
    };
    const edit=async(c,target,text)=>c.act('set',{...await find(c,target,'Public draft'),text,replace:true});
    const draft='One more sentence.',note='Check the last line.';
    const [field,other]=await Promise.all([find(north,north.a,'Public draft'),find(south,south.a,'Partner note')]);
    async function write(c,args){
      const start=performance.now();
      const reply=ok(await c.act('set',args));
      const end=performance.now();
      assert.equal(reply.verified,'VALUE_ONLY');
      return {start,end};
    }
    const [one,two]=await Promise.all([
      write(north,{...field,text:draft,replace:true}),write(south,{...other,text:note})
    ]);
    const overlap=Math.max(0,Math.min(one.end,two.end)-Math.max(one.start,two.start));
    console.log('A Window of One’s Own  /  TeamSilver');
    console.log('A  ·  Same window, different fields. Request overlap (ms): '+Math.round(overlap));
    const conflict=await edit(south,south.a,'This must wait.');
    assert.equal(conflict.code,'OTHER_CLIENT_BUSY');
    const b=ok(await edit(south,south.b,'Still working in B.'));
    assert.equal(b.verified,'VALUE_ONLY');
    const proof=async(c,target,text)=>ok(await c.read('inspect',{target,q:'wb:form Public draft\nSend draft\n'+text}));
    const state=await proof(north,north.a,draft);
    assert.deepEqual([state.comparison,state.button],['MATCH','DISABLED']);
    assert.equal((await proof(south,south.b,'Still working in B.')).comparison,'MATCH');
    for(const c of clients){
      for(const [label,text] of [['Public draft',draft],['Partner note',note]]){
        const result=ok(await c.read('inspect',{target:c.a,q:'wb:check '+label+'\n'+text}));
        assert.equal(result.comparison,'MATCH');
      }
    }
    console.log('A  ·  Both clients checked both fields. All four checks MATCH.');
    console.log('A  ·  South saw North on the same field ('+conflict.code+').');
    console.log('B  ·  South continued in B. Both drafts still match.');
    console.log('A  ·  text = '+state.comparison+'   button = '+state.button+'   delivery = NOT ATTEMPTED');
    if(process.argv.includes('--measure')){
      const measure=async single=>{
        const t=performance.now();
        let rows;
        if(single){
          const r=await proof(north,north.a,draft);
          assert.deepEqual([r.comparison,r.button],['MATCH','DISABLED']);rows=[r];
        }else{
          const r=ok(await north.read('inspect',{target:north.a,q:'wb:check Public draft\n'+draft}));
          const view=ok(await north.read('inspect',{target:north.a,q:'Send draft'}));
          assert.equal(view.items.length,1);assert.equal(view.items[0].enabled,false);assert.equal(r.comparison,'MATCH');
          rows=[r,view];
        }
        return {ms:performance.now()-t,bytes:rows.reduce((n,r)=>n+Buffer.byteLength(JSON.stringify(r)),0)};
      };
      await measure(false);await measure(true);
      const data=[[],[]];
      for(let i=0;i<10;i++)for(const single of i%2?[1,0]:[0,1])data[single].push(await measure(single));
      const median=nums=>{nums.sort((a,b)=>a-b);return (nums[4]+nums[5])/2;};
      console.log('10 alternating pairs, same two observations. Inner JSON only. This does not estimate a bill.');
      for(const [i,rows] of data.entries()){
        const ms=median(rows.map(r=>r.ms));
        console.log((i?'Combined':'Separate')+'  calls '+(2-i)+'  median ms '+ms.toFixed(1)+'  median bytes '+median(rows.map(r=>r.bytes)));
      }
    }
  }finally{
    await Promise.all(clients.map(c=>c.close()));
    if(p.exitCode===null&&p.signalCode===null)p.kill();
    require('./scratch.cjs').clearScratch(sandbox,'test');
  }
}
run().catch(e=>{console.error('Demo stopped:',e.message);process.exitCode=1;});
