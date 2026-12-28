'use strict';
// Only remove the scratch files we made, within one verified private temp folder.
const path=require('node:path'),fs=require('node:fs'),os=require('node:os');
function clearScratch(dir,mode){
  if(!fs.existsSync(dir))return;
  const base=fs.realpathSync(os.tmpdir()),real=fs.realpathSync(dir);
  const build=mode==='build';
  const pattern=build?/^tswb-build-[A-Za-z0-9]{6}$/u:/^teamsilver-test-[a-f0-9]{32}$/u;
  if(fs.lstatSync(dir).isSymbolicLink()||path.dirname(real)!==base||!pattern.test(path.basename(real)))
    throw Error('Unexpected scratch location. Left it alone.');
  const files=build?['ImportUI.exe','NativeBridge.dll','WindowBridge.Agent.exe','WindowBridge.Board.exe','BridgeLab.exe','Timing.exe','BoardCheck.exe','FormLab.exe','WpfLab.exe']:['status.txt'];
  const remove=(folder,file)=>{
    const p=path.join(folder,file);
    if(fs.existsSync(p)&&fs.lstatSync(p).isFile())fs.unlinkSync(p);
  };
  if(!build){
    const folder=path.join(real,'coordination');
    if(fs.existsSync(folder)&&!fs.lstatSync(folder).isSymbolicLink()&&fs.realpathSync(folder)===folder){
      for(const f of fs.readdirSync(folder))if(/^[a-f0-9]{24}\.(?:lock|view)$/u.test(f))remove(folder,f);
      if(fs.readdirSync(folder).length===0)fs.rmdirSync(folder);
    }
  }
  for(const f of files)remove(real,f);
  if(fs.readdirSync(real).length===0)fs.rmdirSync(real);
}
module.exports={clearScratch};
