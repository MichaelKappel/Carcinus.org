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
check('only reviewed public data is embedded, not internal changelog or memory',()=>{
 const csproj=read(web+'Carcinus.Web.csproj');assert.match(csproj,/EmbeddedResource Include="PublicReleaseHistory.json" LogicalName="Carcinus.Web.PublicReleaseHistory.json"/);
 assert.doesNotMatch(csproj,/EmbeddedResource[^>]*(?:CHANGELOG\.md|\.uai)/);
 assert.match(read(web+'PublicReleaseHistory.cs'),/GetManifestResourceStream\("Carcinus.Web.PublicReleaseHistory.json"\)/);
});
check('public changelog shows actual version and mismatch, not invented counts',()=>{
 const s=read(web+'Views/Home/Changelog.cshtml');assert.match(s,/@SiteRelease.Version/);assert.match(s,/PublicReleaseHistory.MatchesRunningVersion/);assert.match(s,/foreach \(var entry in PublicReleaseHistory.Entries\)/);assert.doesNotMatch(s,/1106|Html\.Raw|V1 pre-release/);
});
check('shared footer bottom shows assembly release independently of cached database status',()=>{
 const s=read(web+'Views/Shared/_Layout.cshtml');assert.equal((s.match(/id="site-version"/g)||[]).length,1);assert.ok(s.indexOf('id="site-version"')>s.indexOf('Who built this?'));assert.match(s,/SiteRelease.Version/);assert.match(s,/Database down/);assert.match(s,/CacheControl = "no-store"/);
});
check('diagnostic header and health route use same actual running version',()=>{
 const s=read(web+'Program.cs');assert.match(s,/app\.UseSiteReleaseHeader\(\)/);assert.match(read(web+'SiteRelease.cs'),/Headers\["X-Carcinus-Version"\] = SiteRelease.Version/);assert.match(s,/MapMethods\("\/health\/version", \[HttpMethods\.Get, HttpMethods\.Head\]/);assert.match(s,/siteVersion = SiteRelease.Version/);assert.match(s,/expectedDatabaseVersion = DatabaseSchemaVersion.CurrentVersion/);assert.match(read(web+'SiteRelease.cs'),/AssemblyInformationalVersionAttribute/);
});
console.log(`Release visibility source validation: ${n}/${n} passed (not runtime execution)`);
