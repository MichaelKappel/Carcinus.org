'use strict';
// The public history of releases. That every page and answer names the running version is tested on the running site.
const fs = require('node:fs');
const path = require('node:path');
const assert = require('node:assert/strict');
const root = path.resolve(__dirname,'..');
const read = p => fs.readFileSync(path.join(root,p),'utf8');
const web = 'src/Carcinus.Web/';
const history = JSON.parse(read(web+'PublicReleaseHistory.json'));
const version = read('src/Directory.Build.props').match(/<CarcinusSiteVersion>([^<]+)<\/CarcinusSiteVersion>/)[1];
let n=0;
function check(name,fn){fn();n++;console.log('[PASS] '+name);}
check('public history covers current numeric release sequence, excluding older historical labels',()=>{
 const current = read('CHANGELOG.md').split(/^## v1\.0\.0-pre/m)[0];
 const versions = [...current.matchAll(/^## v(\d+\.\d+\.\d+) /gm)].map(m=>m[1]);
 assert.deepEqual(history.map(e=>e.Version),versions);assert.equal(history[0].Version,version);
 assert.equal(new Set(versions).size,versions.length);
 for(const e of history){assert.ok(e.Title.trim()&&e.Summary.trim());assert.deepEqual(Object.keys(e),['Version','Title','Summary']);}
});
check('the site carries only the reviewed public notes, never the internal ones',()=>{
 const csproj=read(web+'Carcinus.Web.csproj');assert.match(csproj,/EmbeddedResource Include="PublicReleaseHistory.json"/);
 assert.doesNotMatch(csproj,/EmbeddedResource[^>]*(?:CHANGELOG\.md|\.uai)/);
});
console.log(`Release visibility source validation: ${n}/${n} passed`);
