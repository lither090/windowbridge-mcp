'use strict';
const {spawnSync}=require('node:child_process');
const {join}=require('node:path');
const command=process.argv[2];
if(command==='panel'&&process.argv.length===3){
  const env={...process.env};delete env.TSWB_TEST;
  const p=require('node:child_process').spawn(join(__dirname,'build','WindowBridge.Board.exe'),[],{env,detached:true,stdio:'ignore',shell:false});
  p.once('error',()=>{console.error('Could not open the local panel. Run node build.cjs first.');process.exitCode=2;});
  p.unref();
}else if(!['pause','resume','status'].includes(command)||process.argv.length!==3){
  console.error('Usage: node control.cjs panel | status | pause | resume');process.exitCode=1;
}else{
  const env={...process.env};
  delete env.TSWB_TEST;
  const r=spawnSync(join(__dirname,'build','WindowBridge.Agent.exe'),[command],{env,windowsHide:true,shell:false,encoding:'utf8'});
  try{
    if(r.status!==0)throw Error();
    const result=JSON.parse(r.stdout);
    if(typeof result.paused!=='boolean'||!result.ok)throw Error();
    console.log(result.paused?'PAUSED · New requests are blocked. Check any action already in flight.':'READY · New requests are allowed.');
  }catch{console.error('Could not confirm the pause state. Check the build and access to local state.');process.exitCode=2;}
}
