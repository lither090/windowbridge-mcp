'use strict';
const {spawn}=require('node:child_process');

// Reuse the local reader, never its answers. Shared.Run and the separate
// --worker still perform each lookup. No input actions, pause, images or drafts.
function createReader(exe,{idleMs=30000,timeoutMs=17000,launch=spawn}={}) {
  let session, seq=0;
  const failure=code=>({ok:false,code,paused:null,focusChanged:null,message:
    code==='TIMEOUT'?'읽기 응답 시간이 초과되었습니다.':
    code==='AGENT_UNAVAILABLE'?'WindowBridge.Agent.exe를 시작할 수 없습니다.':
    '현재 상태를 확인하지 못했습니다. 조작하지 않고 중단했습니다.'});
  const invalid=()=>failure('UNCERTAIN');
  function close(s,reply){
    if(!s || s.closed)return;
    s.closed=true;
    if(session===s)session=null;
    clearTimeout(s.idle);
    const pending=s.pending;s.pending=null;s.parts=[];
    if(pending){clearTimeout(pending.timer);pending.resolve(reply||invalid());}
    if(reply) s.child.kill();
    else s.child.stdin.end();
  }
  function receive(s,b){
    if(s.closed)return;
    const job=s.pending,end=b.indexOf(10);
    if(!job || (s.bytes+=b.length)>40*1024*1024 || (end>=0&&end!==b.length-1))
      return close(s,invalid());
    s.parts.push(b);
    if(end<0)return;
    let r;
    try{
      const msg=JSON.parse(Buffer.concat(s.parts,s.bytes).toString('utf8'));
      if(msg.id!==job.id)return close(s,invalid());
      r=msg.reply;
      if(typeof r?.ok!=='boolean'||typeof r.code!=='string'||typeof r.paused!=='boolean'||
         typeof r.focusChanged!=='boolean'||
         (r.ok && job.op==='list' && !Array.isArray(r.windows))||
         (r.ok && job.op==='inspect' && !Array.isArray(r.items)))return close(s,invalid());
    }catch{return close(s,invalid());}
    clearTimeout(job.timer);s.pending=null;s.bytes=0;s.parts=[];
    s.idle=setTimeout(()=>close(s),idleMs);s.idle.unref();
    job.resolve(r);
  }
  function start(){
    const child=launch(exe,['--read'],{windowsHide:true,shell:false,stdio:['pipe','pipe','ignore']});
    const s={child,parts:[],bytes:0};
    const lost=()=>close(s,invalid());
    child.once('error',e=>close(s,['ENOENT','EACCES'].includes(e.code)?failure('AGENT_UNAVAILABLE'):invalid()));
    child.once('close',lost);
    child.stdin.on('error',lost);child.stdout.on('error',lost);
    child.stdout.on('end',lost);child.stdout.on('data',b=>receive(s,b));
    // An idle reader cannot keep CLI callers open. Parent exit also closes stdin.
    child.unref();child.stdin.unref?.();child.stdout.unref?.();
    return s;
  }
  function read(request){
    if(!['status','list','inspect'].includes(request.op)||request.id!=null||request.text!=null)
      return Promise.resolve(invalid());
    if(session?.pending)return null; // Concurrent read uses its own original process.
    let s;
    try{s=session??=start();}catch{return Promise.resolve(failure('AGENT_UNAVAILABLE'));}
    clearTimeout(s.idle);
    return new Promise(resolve=>{
      const id=++seq;
      const timer=setTimeout(()=>close(s,failure('TIMEOUT')),timeoutMs);
      s.pending={id,op:request.op,timer,resolve};
      try{s.child.stdin.write(JSON.stringify({id,request})+'\n');}
      catch{close(s,invalid());}
    });
  }
  return {read,close:()=>close(session)};
}
module.exports={createReader};
