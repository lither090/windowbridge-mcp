'use strict';
const {spawn}=require('node:child_process');
const {once}=require('node:events');
const {createInterface}=require('node:readline');
const path=require('node:path');
const assert=require('node:assert/strict');

function launch(file,args){
  const p=spawn(file,args,{stdio:['pipe','pipe','inherit'],windowsHide:true,shell:false});
  p.stdin.on('error',()=>{});
  return p;
}
async function stop(p){
  if(p.exitCode!==null||p.signalCode!==null)return;
  const timer=setTimeout(()=>{if(p.exitCode===null&&p.signalCode===null)p.kill();},1600);
  try{const exit=once(p,'close');p.stdin.end();await exit;}finally{clearTimeout(timer);}
}
function client(key,args){
  const file=key?path.join(__dirname,'isolated.cjs'):path.join(__dirname,'..','server.cjs');
  const child=launch(process.execPath,[file,...(key?[key]:[]),...args]);
  const stream=createInterface({input:child.stdout});
  const waiting=new Map();let seq=0;
  function done(id,error,result){
    const x=waiting.get(id);if(!x)return;
    clearTimeout(x.timer);waiting.delete(id);
    if(error)x.reject(error);else x.resolve(result);
  }
  function fail(e){for(const id of waiting.keys())done(id,e);}
  child.on('error',fail);
  child.on('exit',()=>fail(Error('Child exited')));
  stream.on('line',s=>{
    let m;
    try{m=JSON.parse(s);assert.equal(m.jsonrpc,'2.0');assert(waiting.has(m.id));}
    catch{return fail(Error('Unexpected stdio data'));}
    done(m.id,null,m);
  });
  function notify(method,params={}){child.stdin.write(JSON.stringify({jsonrpc:'2.0',method,params})+'\n');}
  function raw(method,params={}){
    return new Promise((resolve,reject)=>{
      const id=++seq;
      waiting.set(id,{resolve,reject,timer:setTimeout(()=>done(id,Error('RPC timeout '+method)),22500)});
      child.stdin.write(JSON.stringify({jsonrpc:'2.0',id,method,params})+'\n');
    });
  }
  async function init(){
    const r=await raw('initialize',{protocolVersion:'2025-11-25',capabilities:{},clientInfo:{name:'fixture',version:'1'}});
    assert.equal(r.result.serverInfo.version,require('../package.json').version);
    notify('notifications/initialized');
    return (await raw('tools/list')).result.tools;
  }
  async function call(name,op,args={}){
    const r=await raw('tools/call',{name,arguments:{op,...args}});
    if(r.error)throw Error(r.error.message);
    const payload=r.result.content;
    const v=JSON.parse(payload[0].text);
    assert.equal(r.result.isError,!v.ok);
    if(v.focusChanged)throw Error('The foreground window changed during a check. Re-run when the desktop is idle.');
    if(payload.length>1){assert.equal(payload[1].type,'image');v.png=Buffer.from(payload[1].data,'base64');}
    if(v.columns){
      for(const group of ['windows','items'])if(v[group])v[group]=v[group].map(row=>Object.fromEntries(v.columns.map((k,i)=>[k,row[i]])));
    }
    return v;
  }
  return {init,raw,notify,get lastId(){return seq;},
    cancel(id){notify('notifications/cancelled',{requestId:id});done(id,null,null);},
    read:(op,args)=>call('window_read',op,args),act:(op,args)=>call('window_act',op,args),close:()=>stop(child)};
}
module.exports={client,launch,stop};
