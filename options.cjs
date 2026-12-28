'use strict';
const { randomBytes }=require('node:crypto');

function parse(argv) {
  const cfg={client:'default',allowed:[],title:'',images:false,actions:false};
  const flags=new Set();
  for(let i=0;i<argv.length;i++){
    const key=argv[i];
    if(key!=='--allow'&&flags.has(key))throw Error('Duplicate option.');
    flags.add(key);
    if(key==='--actions'){cfg.actions=true;continue;}
    if(key==='--images'){cfg.images=true;continue;}
    if(!['--client','--allow','--title'].includes(key))throw Error('Unknown option. See node config.cjs --help.');
    const v=argv[++i];
    if(!v||!v.trim()||v.startsWith('--')||/[\0\r\n]/u.test(v))throw Error('Missing or invalid option value.');
    if(key==='--client'){
      if(!/^[A-Za-z0-9_-]{1,48}$/u.test(v))throw Error('Choose a short client label using letters, digits, hyphen or underscore.');
      cfg.client=v;
    }else if(key==='--allow'){
      const app=v.trim().replace(/\.exe$/iu,'');
      if(!app||/[\\/:*?"<>|]/u.test(app)||app.length>180||cfg.allowed.length>=64)
        throw Error('Specify a process name or PID, not a path or wildcard.');
      if(/^\d+$/u.test(app)&&(!/^[1-9]\d{0,9}$/u.test(app)||+app>4294967295))throw Error('Invalid PID.');
      if(!cfg.allowed.includes(app))cfg.allowed.push(app);
    }else{
      if(v.length>399)throw Error('Title too long.');
      cfg.title=v;
    }
  }
  if(!cfg.allowed.length)throw Error('Choose an app with --allow NAME or --allow PID.');
  return cfg;
}
function configure(cfg){
  // Unique per connection, even for two conversations bearing the same label.
  // This is coordination between cooperating clients, not OS access control.
  process.env.TSWB_SESSION=randomBytes(16).toString('hex');
  process.env.TSWB_LABEL=cfg.client;
  process.env.TSWB_ALLOW=cfg.allowed.join('|');
  process.env.TSWB_TITLE=cfg.title;
  process.env.TSWB_IMAGES=cfg.images?'1':'0';
  process.env.TSWB_ACTIONS=cfg.actions?'1':'0';
  delete process.env.TSWB_TEST;
}
module.exports={parse,configure};
