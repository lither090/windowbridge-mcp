'use strict';
const {parse}=require('./options.cjs'),path=require('node:path');
const args=process.argv.slice(2);
const codex=args[0]==='--codex';
if(codex)args.shift();
if(args.includes('--help')||!args.length){
  console.log([
    'WindowBridge · TeamSilver',
    'node config.cjs --client writer --allow Notepad',
    'node config.cjs --client reviewer --allow Notepad --title "Demo" --actions',
    'Use names for saved settings. PIDs can be reused. Repeat --allow for more apps. --title pins one exact title across these apps.',
    'Optional --actions allows changes. Optional --images allows cropped previews.',
    'Add --codex as the first argument to print TOML. Default output is JSON.',
    'Prints config only. No client settings are changed. Use separate entries per assistant.'
  ].join('\n'));
}else{
  try{
    const cfg=parse(args);
    const entry={command:process.execPath,args:[path.join(__dirname,'server.cjs'),...args]};
    const name='windowbridge-'+cfg.client;
    if(codex)console.log('[mcp_servers.'+JSON.stringify(name)+']\ncommand = '+JSON.stringify(entry.command)+'\nargs = '+JSON.stringify(entry.args));
    else console.log(JSON.stringify({mcpServers:{[name]:entry}},null,2));
  }catch(e){console.error(e.message);process.exitCode=1;}
}
