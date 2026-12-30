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
const args = process.argv.slice(2);
const publicCheckout = args.includes('--public-checkout');
const option = name => {
  const matches = args.filter(a => a.startsWith(name + '='));
  assert(matches.length <= 1, `duplicate option ${name}`);
  return matches[0]?.slice(name.length + 1);
};
const previousVersion = option('--previous-version');
const archiveName = option('--archive-name');
const numericVersion = /^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$/;
const greaterVersion = (a,b) => {
  const x=a.split('.').map(BigInt), y=b.split('.').map(BigInt);
  for(let i=0;i<3;i++){ if(x[i]!==y[i]) return x[i]>y[i]; }
  return false;
};
const omittedResearch = new Set();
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
  assert(numericVersion.test(manifest.version),'expected numeric project memory handoff version');
});
test('website source and versioned handoff agree',()=>{
  const versions=[...read('src/Directory.Build.props').matchAll(/<CarcinusSiteVersion>([^<]+)<\/CarcinusSiteVersion>/g)];
  assert(versions.length===1,'expected exactly one CarcinusSiteVersion');
  const current=versions[0][1];
  assert(numericVersion.test(current),'website version must be major.minor.revision');
  assert(manifest.version===current,'project memory handoff version differs from website');
  assert(read('README.md').split(/\r?\n/)[0].endsWith('v'+current),'README release mismatch');
  assert(read('CHANGELOG.md').match(/^## v([^\s]+) /m)?.[1]===current,'latest changelog version mismatch');
  includes('.uai/short-term-memory.uai','Web release version: '+current+';');
  includes('.uai/exports/llms.txt','version: `'+current+'`');
  includes('.uai/exports/llms-full.txt','version: `'+current+'`');
  if(previousVersion!==undefined){
    assert(numericVersion.test(previousVersion),'invalid previous version');
    assert(greaterVersion(current,previousVersion),'changed handoff must advance website version');
  }
  if(archiveName!==undefined) assert(archiveName==='Carcinus.org-'+current+'.zip','archive name/version mismatch');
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
    for(const hit of s.matchAll(/(?:reports\/|\.uai\/archives\/|agent-file-handoff\/Archive\/)[\w./-]+\.(?:md|uai|png|json|docx)/g)) {
      if(publicCheckout && hit[0].startsWith('reports/research/') && !exists(hit[0])) { omittedResearch.add(hit[0]); continue; }
      assert(exists(hit[0]),`${p}: missing ${hit[0]}`);
    }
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
test('research originals are the ones that were read, and every reference points into them',()=>{
  const records=[...read('.uai/intake-outcome-ledger.uai').matchAll(/(reports\/research\/[^ ]+\.md) \| SHA-256 ([0-9a-f]{64})/g)];
  assert(records.length===9 && new Set(records.map(m=>m[1])).size===9,'expected nine research records');
  const references=files('.uai').filter(n=>/^\.uai\/[^/]+\.uai$/.test(n)).flatMap(n=>[...read(n).matchAll(/(reports\/research\/[^\s#]+\.md)#L(\d+)-L(\d+)/g)]);
  assert(references.length>=126,`only ${references.length} references`);
  for(const [,p] of references) assert(records.some(r=>r[1]===p),`unknown original ${p}`);
  for(const [,p,expected] of records) {
    if(publicCheckout && !exists(p)) { omittedResearch.add(p); continue; }
    const bytes=fs.readFileSync(path.join(root,p));
    assert(crypto.createHash('sha256').update(bytes).digest('hex')===expected,`changed original ${p}`);
    const lines=bytes.toString('utf8').split(/\r?\n/).length;
    for(const [,q,from,to] of references) if(q===p) assert(Number(from)>0 && Number(from)<=Number(to) && Number(to)<=lines,`${p}: no lines ${from} to ${to}`);
  }
});
if(omittedResearch.size) console.log(`[LIMITED] Public checkout: ${omittedResearch.size} restricted report paths absent; full evidence verification not performed.`);
console.log(`=== UAI MEMORY RESULTS: ${pass} passed, ${fail} failed ===`);
process.exitCode=fail?1:0;
