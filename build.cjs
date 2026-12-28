'use strict';
// Build with locally installed Windows components. No npm or network calls.
const fs=require('node:fs'), path=require('node:path'), os=require('node:os');
const {spawnSync}=require('node:child_process');
const out=path.join(__dirname,'build');
function run(file,args,cwd) {
  const r=spawnSync(file,args,{cwd,windowsHide:true,shell:false,encoding:'utf8'});
  if(r.status!==0)throw new Error([path.basename(file)+' failed',r.error?.message,r.stdout,r.stderr].filter(Boolean).join('\n'));
}
function build({tests=true}={}) {
  if(process.platform!=='win32'||process.arch!=='x64'||Number(process.versions.node.split('.')[0])<22)
    throw new Error('Use Windows x64 and Node.js x64 22 or newer.');
  const fw=path.join(process.env.SystemRoot,'Microsoft.NET','Framework64','v4.0.30319');
  const csc=path.join(fw,'csc.exe');
  if(!fs.existsSync(csc))throw new Error('The .NET Framework 4.x x64 compiler was not found.');
  const dir=fs.mkdtempSync(path.join(os.tmpdir(),'tswb-build-'));
  const src=(file,where='native')=>path.join(__dirname,where,file);
  const common=['/nologo','/utf8output','/noconfig','/nostdlib+','/platform:x64','/optimize+','/codepage:65001',
    ...['mscorlib','System','System.Core','Microsoft.CSharp'].map(n=>'/reference:'+path.join(fw,n+'.dll'))];
  const ui=['System.Drawing','System.Windows.Forms','System.Web.Extensions','WPF/UIAutomationClient','WPF/UIAutomationTypes','WPF/WindowsBase']
    .map(n=>'/reference:'+path.join(fw,n+'.dll'));
  const compile=(exe,files,args=[])=>run(csc,[...common,...args,'/out:'+exe,...files],dir);
  try{
    compile('ImportUI.exe',[src('ImportUI.cs')]);
    run(path.join(dir,'ImportUI.exe'),[],dir);
    compile('WindowBridge.Agent.exe',['Core.cs','Agent.cs','NoFocus.cs','Coordination.cs'].map(f=>src(f)),
      [...ui,'/link:NativeBridge.dll']);
    const desktop=['WPF/PresentationCore','WPF/PresentationFramework','System.Xaml']
      .map(d=>'/reference:'+path.join(fw,d+'.dll'));
    compile('WindowBridge.Board.exe',['Core.cs','NoFocus.cs','Coordination.cs','Board.cs'].map(f=>src(f)),
      [...ui,...desktop,'/target:winexe','/link:NativeBridge.dll']);
    const outputs=['WindowBridge.Agent.exe','WindowBridge.Board.exe'];
    if(tests){
      compile('Timing.exe',[src('Timing.cs','test')]);
      compile('BoardCheck.exe',[src('BoardCheck.cs','test')]);
      outputs.push('Timing.exe','BoardCheck.exe');
      for(const [name,file] of [['BridgeLab','Lab'],['FormLab','FormLab'],['WpfLab','WpfLab']]){
        const extra=name==='WpfLab'?desktop:[];
        compile(name+'.exe',[src(file+'.cs','test')],[...ui,...extra,'/target:winexe']);
        outputs.push(name+'.exe');
      }
    }
    fs.mkdirSync(out,{recursive:true});
    if(fs.lstatSync(out).isSymbolicLink())throw new Error('Choose a regular build directory.');
    for(const item of outputs){
      const dest=path.join(out,item);
      if(fs.existsSync(dest)&&(!fs.lstatSync(dest).isFile()||fs.statSync(dest).nlink!==1))
        throw new Error('Expected a regular output file.');
      fs.copyFileSync(path.join(dir,item),dest);
    }
    return outputs;
  }finally{require('./scratch.cjs').clearScratch(dir,'build');}
}
module.exports={build};
if(require.main===module){
  try{
    const files=build({tests:!process.argv.includes('--runtime-only')});
    console.log('Built locally in build/  '+files.join(', '));
  }catch(e){console.error(e.message);process.exitCode=1;}
}
