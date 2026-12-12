// Validate current local memory integrity without requiring obsolete historical artifacts.
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const root = path.resolve(__dirname, '..');
const read = p => fs.readFileSync(path.join(root, p), 'utf8');
const exists = p => fs.existsSync(path.join(root,p));
const assert = (ok,msg) => { if (!ok) throw Error(msg); };
const includes = (p,s) => assert(read(p).includes(s), `${p}: missing ${s}`);
const files = p => fs.readdirSync(path.join(root,p), {withFileTypes:true}).flatMap(e => e.isDirectory() ? files(`${p}/${e.name}`) : [`${p}/${e.name}`]);
let pass=0, fail=0;
function test(name,fn){try{fn();pass++;console.log(`[PASS] ${name}`);}catch(e){fail++;console.error(`[FAIL] ${name}: ${e.message}`);}}
const manifest=JSON.parse(read('.uai/exports/manifest.json'));
const graph=JSON.parse(read('.uai/exports/knowledge-graph.jsonld'));
test('current state and bounded continuation',()=>{
  for (const s of ['CURRENT STATE','Active project memory lives in `.uai/`.','NEXT:','PERMANENT RULES']) includes('.uai/short-term-memory.uai',s);
  for(const s of ['Feature/improvement focus','Code/source changes','Automated tests/checks']) includes('.uai/next-recursive-prompt.uai',s);
  includes('.uai/startup-packet.uai','do not execute the next task during pickup');
});
test('manifest points to existing current owners',()=>{
  for(const [k,p] of Object.entries(manifest.files)) assert(exists(p),`${k}: missing ${p}`);
  for(const k of ['totem','taboo','talismanRouting','startupPacket','configurationOwner','continuation','testPlan','progress']) assert(manifest.files[k],`missing owner ${k}`);
  assert(manifest.version==='1.0.0-pre','unexpected package version');
});
test('graph paths resolve; historical fallback claims qualified',()=>{
  for(const n of graph['@graph']) for(const [k,v] of Object.entries(n)) {
    if(typeof v==='string' && /^(?:\.uai\/|docs\/|reports\/|agent-file-handoff\/|src\/)/.test(v)) assert(exists(v),`missing graph path ${v}`);
    if(k==='uai:fallbackPackage' && !exists(v)) assert(n['uai:fallbackStatus']?.includes('not present'),'unqualified missing fallback');
  }
});
test('required startup pointers and protected anchor records resolve',()=>{
  for(const p of ['.uai/totem.uai','.uai/taboo.uai','.uai/talisman-ecosystem-routing.uai','.uai/index.uai','.uai/constraints.uai','.uai/long-term-memory.uai','.uai/short-term-memory.uai']) { assert(exists(p),`missing ${p}`); includes('.uai/startup-packet.uai',p); }
  includes('AGENTS.md','.uai/startup-packet.uai');
});
test('active file handoff and accurate intake count',()=>{
  includes('.uai/file-handoff.uai','Agent File Handoff is active for Carcinus.org');
  includes('.uai/file-handoff.uai','A `.uai` refresh is incomplete while active intake files lack disposition');
  const n=['agent-file-handoff/Content','agent-file-handoff/Improvement'].flatMap(files).filter(p=>!p.endsWith('/.gitkeep')).length;
  assert(n===manifest.fileHandoff.activeIntakeOpenFiles,`stale intake count ${n}`);
});
test('current docs and safety contracts retained',()=>{
  for(const p of ['docs/release-notes-v1.2.0.md','docs/teleodynamic-ai-carcinus.md','docs/teleodynamic-ai-carcinus-claim-boundaries.md','docs/governed-ai-memory-backup-public-agent-profile-surface.md']) assert(exists(p),`missing ${p}`);
  includes('docs/governed-ai-memory-backup-public-agent-profile-surface.md','This Carcinus page stores only human-reviewed, sanitized project-memory summaries.');
  includes('docs/governed-ai-memory-backup-public-agent-profile-surface.md','Carcinus write tokens remain server-side only.');
  includes('.uai/exports/llms-full.txt','Meeting Hub is not the durable assistant-memory backup surface');
  includes('.uai/memory.uai','operatingProfileJson');
});
test('no stale report paths in current memory or index',()=>{
  const paths=[...files('.uai'),'AGENTS.md','docs/README.md','reports/README.md'];
  for(const p of paths) if(/\.(uai|md|txt|json|jsonld)$/.test(p)) {
    const s=read(p);
    for(const hit of s.matchAll(/(?:reports\/|\.uai\/archives\/|agent-file-handoff\/Archive\/)[\w./-]+\.(?:md|uai|png|json|docx)/g)) assert(exists(hit[0]),`${p}: missing ${hit[0]}`);
    assert(!s.includes('COMPLETED UAIX WIZARD MEMORY SWEEP 2026-06-10'),`${p}: obsolete historical startup marker`);
    assert(!s.includes('DECISION 006: Clean Architecture Scaffold'),`${p}: retired decision`);
  }
});
test('evidence retention and non-authoritative research routing',()=>{
  includes('.uai/file-handoff.uai','do not archive by default');
  includes('.uai/startup-packet.uai','Do not load full reports or research evidence on startup');
  includes('docs/README.md','Research provenance (not default pickup)');
  includes('.uai/intake-outcome-ledger.uai','non-authoritative');
  includes('reports/README.md','defined continuing');
});
test('current memory has no exact duplicate nonempty files',()=>{
  const seen=new Map();
  for(const p of [...files('.uai'),...files('docs'),...files('reports')]){
    const b=fs.readFileSync(path.join(root,p));if(!b.length)continue;
    const h=crypto.createHash('sha256').update(b).digest('hex');
    assert(!seen.has(h),`duplicate ${p} and ${seen.get(h)}`);seen.set(h,p);
  }
});
console.log(`=== UAI MEMORY RESULTS: ${pass} passed, ${fail} failed ===`);
process.exitCode=fail?1:0;
