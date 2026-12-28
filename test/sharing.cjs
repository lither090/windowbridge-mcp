'use strict';
const assert=require('node:assert/strict');
const {setTimeout:delay}=require('node:timers/promises');
async function sharing(pid,h){
  const {ok,connection,windows,inspect,control,act,close}=h;
  const [n,s]=await Promise.all([connection(pid,['--actions'],'north'),connection(pid,['--actions'],'south')]);
  const [wn,ws]=await Promise.all([windows(n,pid,3),windows(s,pid,3)]);
  const a=wn['BridgeLab A'],b=wn['BridgeLab B'],other=ws['BridgeLab A'];
  const slow=await control(n,a,'Delay','invoke');
  const count=await control(n,b,'Count','invoke');
  const dispatched=n.act('invoke',{target:a,id:slow});
  const withdrawn=n.raw('tools/call',{name:'window_act',arguments:{op:'invoke',target:b,id:count}});
  const secondId=n.lastId;
  await delay(45);
  n.cancel(secondId);
  ok(await dispatched);await withdrawn;
  assert.equal((await inspect(n,b,'B READY')).total,1);
  assert.equal((await inspect(n,b,'B COUNT 1')).total,0);
  console.log('PASS  Cancelled queued click left the next window untouched');
  const blocked=await act(n,a,'Test input','set',{text:'overwrite'});
  assert.equal(blocked.code,'DRAFT_PRESENT');
  // A refused write must not block the other connection's change.
  const edit=await control(s,other,'Test input','set');
  const edit2=await control(n,a,'Second edit','set');
  const results=await Promise.all([
    s.act('set',{target:other,id:edit,text:'south note',replace:true}),
    n.act('set',{target:a,id:edit2,text:'north note'})
  ]);
  for(const r of results)assert.equal(ok(r).verified,'VALUE_ONLY');
  const probe=require('node:child_process').spawnSync(h.bin('BoardCheck'),[],{
    windowsHide:true,stdio:'inherit',env:{...process.env,TSWB_TEST:h.key,TMP:require('node:os').tmpdir()}
  });
  assert.equal(probe.status,0,'Could not verify live board data');
  const seen=ok(await n.read('activity',{target:a}));
  assert(seen.activity.some(x=>x.includes('south#')&&x.includes('set')));
  assert(!JSON.stringify(seen).includes('south note'));
  const p=await inspect(n,a,'Test input');
  assert.equal(p.total,1);assert(p.items[0].busy?.startsWith('south#'));
  const conflict=await n.act('set',{target:a,id:p.items[0].id,text:'new text',replace:true});
  assert.equal(conflict.code,'OTHER_CLIENT_BUSY');
  assert.match(conflict.handoff,/^[0-9a-f]{24}$/u);
  const stale=await n.act('set',{target:a,id:p.items[0].id,text:'new text',replace:true,handoff:conflict.handoff});
  assert.equal(stale.code,'READ_FIRST');
  const q=await inspect(n,a,'Test input',{values:true});
  assert.equal(q.items[0].value,'south note');
  const take=await n.act('set',{target:a,id:q.items[0].id,text:'new text',replace:true,handoff:conflict.handoff});
  assert.equal(ok(take).verified,'VALUE_ONLY');
  const verify=await inspect(s,other,'wb:check Second edit\nnorth note');
  assert.equal(verify.comparison,'MATCH');
  assert.equal((await inspect(n,a,'wb:check Test input\nnew text')).comparison,'MATCH');
  const expired=await act(n,a,'Test input','set',{text:'accidental',replace:true,handoff:conflict.handoff});
  assert.equal(expired.code,'HANDOFF_STALE');
  console.log('PASS  Different edits in the same window, named activity, rejected draft, same-edit conflict and deliberate handoff');
  const rename=ok(await act(n,b,'Rename','invoke'));
  assert.equal(rename.now?.title,'BridgeLab Renamed B');
  assert.equal((await inspect(n,rename.now.token,'B READY')).total,1);
  assert.equal((await n.read('inspect',{target:b})).code,'READ_FIRST');
  assert.match((await n.read('list',{actionsOnly:true})).message,/actionsOnly/u);
  console.log('PASS  Updated window token, stale-token rejection and field-specific argument error');
  await close(n,s);
}
async function drafts(pid,h){
  const {ok,connection,windows,inspect,control,act,close}=h;
  const [n,s]=await Promise.all([connection(pid,['--actions'],'reader'),connection(pid,['--actions'],'writer')]);
  const [wn,ws]=await Promise.all([windows(n,pid,3),windows(s,pid,3)]);
  const a=wn['BridgeLab A'], other=ws['BridgeLab A'];
  const oldButton=await control(n,a,'Count','invoke');
  const edit=await act(s,other,'Second edit','set',{text:'writer sample'});
  assert.equal(ok(edit).verified,'VALUE_ONLY');
  const old=await n.act('invoke',{target:a,id:oldButton});
  assert.equal(old.code,'STALE_ELEMENT');
  const review=await act(n,a,'Count','invoke');
  assert.equal(review.code,'REVIEW_DRAFT');
  assert.match(review.handoff,/^[0-9a-f]{24}$/u);
  assert.equal((await inspect(n,a,'A READY')).total,1);
  console.log('PASS  Changed draft invalidates an old button. A fresh button reports the other writer');
  const follow=await act(n,a,'Count','invoke',{handoff:review.handoff});
  ok(follow);
  const repeated=await act(n,a,'Count','invoke',{handoff:review.handoff});
  assert.equal(repeated.code,'REVIEW_DRAFT');
  assert.notEqual(repeated.handoff,review.handoff);
  assert.equal((await inspect(n,a,'A COUNT 1')).total,1);
  console.log('PASS  Intentional handoff delivered once. Reuse could not submit a second time');
  await close(n,s);
}
module.exports={sharing,drafts};
