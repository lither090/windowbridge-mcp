'use strict';
const assert=require('node:assert/strict');
const {parse}=require('../options.cjs');
const {bridge,compact}=require('../bridge.cjs');
const {rpc}=require('../server.cjs');
async function run(){
  for(const args of [[],['--unknown'],['--allow','*'],['--allow','bad/path'],['--allow','a|b'],
      ['--allow','123','--title',''],['--allow','0'],['--allow','123','--client','a/'],['--allow','app','--actions','--actions'],['--allow','app','--client','north.east']])
    assert.throws(()=>parse(args));
  const cfg=parse(['--allow','Notepad.exe','--allow','4321','--client','example','--actions','--images']);
  assert.deepEqual(cfg.allowed,['Notepad','4321']);
  let calls=0;
  const target='B-200-'+'a'.repeat(24),id='c'.repeat(24);
  const api=bridge(cfg,async a=>{
    calls++;
    if(a.op==='list')return {ok:true,windows:[{token:target}]};
    if(a.op==='inspect')return {ok:true,items:[{id,actions:['invoke']}]};
    return {ok:true};
  });
  const handle=rpc(api);
  const request=(method,params={})=>handle({jsonrpc:'2.0',id:0,method,params});
  assert.equal((await request('tools/list')).error.code,-32600);
  assert.equal((await request('initialize',{protocolVersion:'2099-01-01'})).result.protocolVersion,'2025-11-25');
  assert.equal((await request('tools/list')).result.tools.length,2);
  assert.equal((await request('tools/call',{name:'shell'})).error.code,-32602);
  assert.equal(await handle({jsonrpc:'2.0',method:'tools/call',params:{name:'window_act',arguments:{op:'pause'}}}),null);
  for(const bad of [{op:'set',id,target,text:'x'},{op:'list',filter:20},{op:'preview',target},
      {op:'preview',target,crop:[-1,1,1,1]},{op:'preview',target,crop:[1,1,1025,1025]},
      {op:'inspect',target,values:'yes'},{op:'list',limit:0},{op:'list',limit:61},{op:'inspect',target,q:'Q'.repeat(400)},
      {op:'status',allow:'evil'},JSON.parse('{"op":"status","__proto__":{}}'),{op:'constructor'},null,{}])
    assert.equal((await api.call('window_read',bad)).code,'ARGUMENTS');
  const inspect=()=>api.call('window_read',{op:'inspect',target});
  const act=()=>api.call('window_act',{op:'invoke',target,id});
  assert.equal((await act()).code,'READ_FIRST');
  assert.equal((await inspect()).code,'READ_FIRST');
  assert.equal(calls,0);
  await api.call('window_read',{op:'list'});
  await inspect();
  assert.equal((await api.call('window_act',{op:'press',target,id})).code,'READ_FIRST');
  await inspect();assert((await act()).ok);assert.equal((await act()).code,'READ_FIRST');
  assert.equal(calls,4);
  const rows=Array.from({length:8},(_,n)=>({id:n,label:'item',enabled:false,actions:[]}));
  const table=compact({items:rows},'items');
  assert(table.columns);assert.equal(table.items[0][table.columns.indexOf('enabled')],false);
  api.close();
  console.log('PASS  Options, tool arguments, notification safety and one-use action grants');
}
module.exports={run};
if(require.main===module)run().catch(e=>{console.error(e.message);process.exitCode=1;});
