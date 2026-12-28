'use strict';

// The local agent owns window matching, locks, pause, and input.
// This wrapper only reduces replies and remembers hashes for page comparisons.
const { execFile } = require('node:child_process');
const { createHash } = require('node:crypto');
const path = require('node:path');

const agent = path.join(__dirname, 'build', 'WindowBridge.Agent.exe');
const reader = require('./agent-reader.cjs').createReader(agent);
const actions = new Set(['invoke', 'toggle', 'set', 'select', 'expand', 'collapse', 'up', 'down', 'press']);
const reads = new Set(['activity','list', 'inspect', 'preview', 'status', 'pause']);
const pages = new Map();
const hash = value => createHash('sha256').update(JSON.stringify(value)).digest('hex');

function fail(code, message) {
  return { ok: false, code, paused: null, focusChanged: null, message };
}

// The same window under a new title. The caller checks that title before using the token.
const renamed = r => r.now ? { now: { token: r.now.token, title: r.now.title } } : {};

function callAgent(request) {
  if (['list','inspect','status'].includes(request.op) && request.id == null && request.text == null) {
    const result = reader.read(request);
    if (result) return result;
  }
  // 'json' keeps user text off the command line, supports UTF-8 and multiline fields.
  return new Promise(resolve => {
    const child = execFile(agent, ['json'], {
      windowsHide: true, shell: false, encoding: 'utf8',
      timeout: 17000, maxBuffer: 40 * 1024 * 1024,
    }, (error, stdout) => {
      if (error?.code === 'ENOENT' || error?.code === 'EACCES') {
        return resolve(fail('AGENT_UNAVAILABLE', 'WindowBridge.Agent.exe를 시작할 수 없습니다.'));
      }
      if (error?.killed) {
        return resolve(fail('TIMEOUT', '응답 시간 초과. 재실행 전에 대상 상태를 확인하세요.'));
      }
      try {
        // Native errors (including PAUSED, BUSY and STALE_*) use exit code 2.
        const reply = JSON.parse(stdout);
        if (typeof reply?.ok === 'boolean' && typeof reply.code === 'string' &&
            (!error || (error.code === 2 && !reply.ok))) return resolve(reply);
      } catch { /* no raw stdout or stderr in the model response */ }
      resolve(fail('UNCERTAIN', '응답을 확인하지 못했습니다. 작업을 반복하기 전에 대상을 다시 읽으세요.'));
    });
    child.stdin.on('error', () => {}); // A failed start/exit is handled by the callback.
    child.stdin.end(JSON.stringify(request), 'utf8');
  });
}

// Hash the query and each returned row. Keep no previous images, field values or labels.
// Compare identical views only. A changed native control ID is a removal + an addition.
function comparePage(reply, key, diff) {
  const before = pages.get(key);
  const rows = reply.items;
  const now = rows.map(row => [row.id, hash(row)]);
  pages.delete(key);
  pages.set(key, now);
  if (pages.size > 48) pages.delete(pages.keys().next().value);
  if (!diff) return;
  if (!before) { reply.diff = 'baseline'; return; }
  // Track duplicates as a multiset. The native agent refuses non-unique IDs on input.
  const remaining = new Map();
  for (const [,digest] of before) remaining.set(digest,(remaining.get(digest)||0)+1);
  reply.items = rows.filter((_,i) => {
    const digest = now[i][1], count = remaining.get(digest);
    if (!count) return true;
    remaining.set(digest,count-1);
    return false;
  });
  const left = before.filter(([,digest]) => {
    const count = remaining.get(digest);
    if (!count) return false;
    remaining.set(digest,count-1);
    return true;
  });
  const ids = new Set(now.map(([id])=>id));
  const missing = left.filter(([id]) => !ids.has(id));
  if (missing.length) reply.removed = missing.map(([id]) => id);
  if (reply.items.length || left.length) reply.diff = 'changed';
  else if (before.some(([id],i) => id !== now[i][0])) {
    reply.diff = 'changed';
    reply.order = now.map(([id]) => id);
  } else reply.diff = 'unchanged';
}

// Pause uses a separate process. Close the small gap between requesting pause
// and the agent updating its cross-client flag, even with a warm reader.
let pausing=0;
async function windows(args) {
  if(args?.op==='pause'){
    pausing++;
    try{return await executeWindows(args);}
    finally{pausing--;}
  }
  const blocked=()=>fail('PAUSE_PENDING','일시 중지 요청을 처리하고 있습니다.');
  if(pausing)return blocked();
  const r=await executeWindows(args);
  return pausing&&args?.op==='status'?blocked():r;
}
async function executeWindows(args) {
  const op = args?.op;
  if (!reads.has(op) && !actions.has(op)) return fail('OP', '지원하지 않는 동작입니다.');
  const request = { op };
  if (op === 'list' && args.filter != null) {
    const f = args.filter;
    if (typeof f !== 'string' && !(Number.isSafeInteger(f) && f > 0)) {
      return fail('FILTER', '프로세스 이름 또는 PID가 필요합니다.');
    }
    request.filter = String(f).trim();
  }
  if (op === 'inspect' || op === 'activity' || op === 'preview' || actions.has(op)) {
    if (typeof args.target !== 'string' || !/^[A-F0-9]{1,16}-[1-9]\d{0,9}-[a-f0-9]{24}$/.test(args.target))
      return fail('TARGET', 'list에서 받은 정확한 창 토큰을 지정하세요.');
    request.target = args.target;
  }
  if (actions.has(op)) {
    if (typeof args.id !== 'string' || !/^[a-f0-9]{24}$/.test(args.id))
      return fail('ELEMENT', 'inspect에서 받은 정확한 요소 ID를 지정하세요.');
    request.id = args.id;
    if(args.handoff!==undefined){
      if(typeof args.handoff!=='string'||!/^[0-9a-f]{24}$/.test(args.handoff))return fail('HANDOFF','Check the handoff from the conflict.');
      request.handoff=args.handoff;
    }
    if (op === 'set') {
      if (typeof args.text !== 'string' || args.text.length > 8192 || args.text.includes('\0'))
        return fail('TEXT', '입력 문구는 8,192자 이하이며 NUL을 포함할 수 없습니다.');
      request.text = args.text;
      request.replace = args.replace === true;
    }
  }
  const offset = args.offset ?? 0, requested = args.limit ?? 16;
  if (op === 'list' || op === 'inspect') {
    if (!Number.isSafeInteger(offset) || offset < 0 || !Number.isSafeInteger(requested) || requested < 1 ||
        (args.q != null && typeof args.q !== 'string')) return fail('QUERY', '검색어나 페이지 범위를 확인하세요.');
  }
  // Optional read-only comparison of a known draft in exactly one edit.
  if (op === 'inspect' && /^wb:(?:check|form(?:-id)?)(?:\s|$)/iu.test(args.q || '')) {
    const byId = /^wb:form-id(?:\s|$)/iu.test(args.q);
    const form = byId || /^wb:form(?:\s|$)/iu.test(args.q);
    const parsed = (form ? /^wb:form(?:-id)? ([^\r\n\0]{1,144})\r?\n([^\r\n\0]{1,144})\r?\n([\s\S]*)$/u :
                           /^wb:check ([^\r\n\0]{1,144})\r?\n([\s\S]*)$/u).exec(args.q);
    const draft = parsed?.[form ? 3 : 2];
    if (!parsed || !parsed[1].trim() || parsed[1].length > 144 || (byId && !/^[a-f0-9]{24}$/.test(parsed[1])) ||
        (form && (!parsed[2].trim() || parsed[2].length > 144)) ||
        draft.length > 8192 || draft.includes('\0') || args.diff || args.actionsOnly || args.values || offset !== 0)
      return fail('CHECK_QUERY',form?'wb:form 뒤에 입력란 이름, 다음 줄에 버튼 이름, 그다음 줄부터 확인할 문구를 넣으세요.':
                                    'wb:check 뒤에 편집란의 이름을 쓰고 다음 줄에 확인할 문구를 넣으세요.');
    const r = await callAgent({ ...request, filter: byId ? 'wb-check-form-id-v1' : form ? 'wb-check-form-v1' : 'wb-check-edit-v1',
        id: parsed[1], text: draft, ...(form?{button:parsed[2]}:{}) });
    if (!r.ok) return {ok:false, code:r.code, paused:r.paused, focusChanged:r.focusChanged, message:r.message, ...renamed(r)};
    if (r.focusChanged || r.paused) return {...fail('CHECK_INTERRUPTED','전경 창이나 중지 상태가 바뀌었습니다. 결과를 다시 확인하세요.'),focusChanged:r.focusChanged,paused:r.paused};
    const comparison = r.items?.[0]?.value;
    const button = r.items?.[0]?.state;
    if (r.method !== (form ? 'FormCheck.v1' : 'EditCheck.v1') || r.items?.length !== 1 ||
        (form && !['DISABLED','ENABLED','UNAVAILABLE','MISSING','AMBIGUOUS'].includes(button)) ||
        !['MATCH','LINEBREAKS','TERMINAL_EOL','EMPTY','DIFFERENT'].includes(comparison))
      return fail('CHECK_VERSION','전체 문구 확인에는 새 WindowBridge 에이전트가 필요합니다.');
    return {ok:true,code:'OK',method:r.method,paused:false,focusChanged:false,comparison,...(form?{button}:{})};
  }

  // Only opt-in requests use the longer static labels. No controls, edit values
  // or actionable IDs are exposed. Pagination and differential reads stay shared.
  const mode = op === 'inspect' && (/^wb:(text|after|page) (.+)$/iu.exec(args.q || '') ||
    (/^wb:page$/iu.test(args.q || '') ? [null,'page',''] : null));
  const documentMode = mode && mode[1].toLowerCase() === 'page';
  const address = op === 'inspect' && /^wb:address$/iu.test(args.q || '');
  if (address) request.filter='wb-edge-address-v1';
  const multi = op === 'inspect' && /^wb:any(?:\s|$)/iu.test(args.q || '');
  const alternatives = multi && [...new Set(args.q.slice(6).split('|').map(s=>s.trim().toLowerCase()))];
  if (multi && (alternatives.length<2 || alternatives.length>12 || alternatives.includes('')))
    return fail('ANY_QUERY', 'wb:any 뒤에 |로 구분한 검색어 2~12개를 넣으세요.');
  if (mode) {
    if (args.values || args.actionsOnly || (!documentMode && !mode[2].trim())) return fail('TEXT_QUERY', '본문 조회는 검색어만 받습니다.');
    request.filter = documentMode ? 'wb-document-text-v1' : 'wb-static-text-v1';
  }
  // Only the native target window may supply the crop. Older agents return the whole frame.
  if (op === 'preview' && args.crop != null) {
    if (!Array.isArray(args.crop) || args.crop.length !== 4 ||
        !args.crop.every(v => Number.isSafeInteger(v) && v >= 0 && v <= 8192) ||
        args.crop[2] === 0 || args.crop[3] === 0) return fail('CROP','미리 보기 범위를 확인하세요.');
    request.crop = args.crop;
  }
  const r = await callAgent(request);
  if (address && r.ok && r.method !== 'EdgeAddress.v1')
    return fail('ADDRESS_VERSION','주소 표시줄 전용 조회에는 새 에이전트가 필요합니다.');
  if (mode && r.ok && r.method !== (documentMode ? 'DocumentText.v1' : 'StaticText.v1')) return fail('TEXT_VERSION', '본문 조회에는 새 WindowBridge 에이전트가 필요합니다.');
  const out = { ok: r.ok, code: r.code, paused: r.paused, focusChanged: r.focusChanged };
  if (r.focusChanged && r.focusBefore && r.focusAfter) {
    out.focusBefore=r.focusBefore;out.focusAfter=r.focusAfter;
  }
  if ((address || op === 'set') && typeof r.targetForeground === 'boolean') out.targetForeground=r.targetForeground;
  if (r.method) out.method = r.method;
  if (r.handoff)out.handoff=r.handoff;
  if (r.holder)out.holder=r.holder;
  if (r.activity?.length||op==='activity')out.activity=r.activity||[];
  if (r.slot)out.slot=r.slot;
  if (op === 'set' && r.code === 'VERIFIED' && r.ok) out.verified = 'VALUE_ONLY';
  if (r.phase) out.phase = r.phase;
  if (r.hresult) out.hresult = r.hresult;
  Object.assign(out, renamed(r));
  if (!r.ok || r.focusChanged || r.truncated || actions.has(op) || op === 'status' || op === 'pause')
    out.message = r.message;
  if (!r.ok) return out;
  if (op === 'preview') {
    if (!r.image) return { ...out, ok: false, code: 'NO_IMAGE', message: '이미지가 없습니다.' };
    if (r.sample == null || !request.crop) return fail('CROP_VERSION','Expected a cropped region.');
    if (r.sample != null) {
      const p = r.sample;
      if (!request.crop || !Array.isArray(p) || p.length !== 6 ||
          !p.every(Number.isSafeInteger) || !request.crop.every((v,i)=>v===p[i+2]))
        return fail('CROP_VERSION','미리 보기 범위를 확인할 수 없습니다.');
      out.sample = p;
    }
    if (r.method === 'ClientMargins.v1') out.message = r.message;
    out.png = Buffer.from(r.image, 'base64');
    return out;
  }
  if (op !== 'list' && op !== 'inspect') return out;
  const isList = op === 'list';
  const limit = Math.min(60, requested), q = (args.q ?? '').toLowerCase();
  const values = args.values === true, actionsOnly = args.actionsOnly === true;
  let source = isList ? r.windows : r.items;
  if (mode) {
    const needle = mode[2].trim().toLowerCase();
    if (mode[1].toLowerCase() === 'after') {
      const which = source.map((row, i) => row.label.toLowerCase().startsWith(needle) ? i : -1).filter(i => i >= 0);
      if (which.length !== 1 || r.truncated) return fail(r.truncated ? 'TEXT_TRUNCATED' : which.length ? 'AMBIGUOUS' : 'NO_MATCH','고유한 시작 문구를 다시 확인하세요.');
      source = source.slice(which[0] + 1);
    } else source = source.filter(row => row.label.toLowerCase().includes(needle));
  }
  const rows = source.filter(row => {
    if (mode) return true;
    if (address) return (values || row.kind==='Edit') && (!actionsOnly || !!row.actions.length);
    if (isList && args.title && !row.title.toLowerCase().includes(args.title.toLowerCase())) return false;
    if (!isList && actionsOnly && !row.actions.length) return false;
    if (!q) return true;
    const fields = isList ? [row.app, row.title, row.pid] :
      [row.kind, row.label, row.aid, ...row.actions, ...(values ? [row.value, row.state] : [])];
    if (multi) return fields.some(field => {
      const s=String(field ?? '').toLowerCase();
      return alternatives.some(term=>s.includes(term));
    });
    return fields.some(field => String(field ?? '').toLowerCase().includes(q));
  });
  out.total = rows.length;
  out.offset = offset;
  if (offset + limit < rows.length) out.next = offset + limit;
  if (r.truncated) out.truncated = true;
  const page = rows.slice(offset, offset + limit);
  if (!isList && typeof r.targetForeground === 'boolean' &&
      page.some(row=>row.kind==='Edit' && row.aid==='view_1017')) out.targetForeground=r.targetForeground;
  if (isList) {
    out.windows = page.map(({ token, app, pid, title, owner }) => ({ token, app, pid, title, ...(owner?{owner}:{}) }));
  } else {
    out.items = page.map(row => {
      if (documentMode) return {kind:row.kind,label:row.label,actions:[]};
      const item = { id: row.id, kind: row.kind, actions: row.actions };
      if (row.label) item.label = row.label;
      if (row.aid) item.aid = row.aid;
      if (row.busy) item.busy=row.busy;
      if (row.enabled === false) item.enabled = false;
      if (values && row.value) item.value = row.value;
      if ((values || address) && row.state) item.state = row.state;
      return item;
    });
    if (documentMode) out.items.forEach((item,i)=>{item.id=page[i].id;});
    comparePage(out, hash([request.target, q, offset, limit, actionsOnly, values]), args.diff === true);
    if (documentMode) {
      for (const item of out.items) { delete item.id; delete item.actions; }
      if (out.removed) out.removed = out.removed.length;
      if (out.order) {delete out.order;out.reordered=true;}
    }
  }
  return out;
}

module.exports = { windows, closeReader: reader.close };
