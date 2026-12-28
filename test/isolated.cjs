'use strict';
// Test-only state. The MCP entry point does not accept paths or a test flag.
const {parse,configure}=require('../options.cjs');
const {serve}=require('../server.cjs');
const {bridge}=require('../bridge.cjs');
const [key,...args]=process.argv.slice(2);
const cfg=parse(args);
if(!/^[a-f0-9]{32}$/u.test(key)||!cfg.allowed.every(a=>/^\d+$/u.test(a)))
  throw Error('Expected isolated fixture PIDs.');
configure(cfg);
process.env.TMP=require('node:os').tmpdir();
process.env.TEMP=process.env.TMP;
process.env.TSWB_TEST=key;
serve(bridge(cfg)).catch(()=>{process.exitCode=1;});
