// Structural checks; compile and execute on the authorized Windows machine.
const fs=require('node:fs'), path=require('node:path'), assert=require('node:assert/strict');
const root=path.resolve(__dirname,'..'), read=p=>fs.readFileSync(path.join(root,p),'utf8');
let count=0;function check(name,f){f();count++;console.log('[PASS] '+name);}
const dir='src/Carcinus.Cli/Commands', commands=fs.readdirSync(path.join(root,dir)).filter(n=>n.endsWith('.cs')).map(n=>read(dir+'/'+n)).join('\n');
const client=read('src/Carcinus.Cli/Services/CarcinusClient.cs');
check('all 13 command overrides accept cancellation',()=>{assert.equal([...commands.matchAll(/ExecuteAsync\(CommandContext context, Settings settings, CancellationToken cancellationToken\)/g)].length,13);assert.doesNotMatch(commands,/ExecuteAsync\(CommandContext context, Settings settings\)/);});
check('all command HTTP calls propagate cancellation',()=>{const calls=[...commands.matchAll(/await client\.\w+Async\([^;]*?\);/g)];assert.equal(calls.length,17);for(const call of calls)assert.match(call[0],/cancellationToken: cancellationToken/);});
check('HTTP transport and JSON reads propagate cancellation',()=>{for(const call of client.matchAll(/_http\.(?:SendAsync|GetAsync)\([^;]+\)/g))assert.match(call[0],/cancellationToken\)/);for(const call of client.matchAll(/ReadFromJsonAsync<[^\n]+?>\([^)]*\)/g))assert.match(call[0],/JsonOpts, cancellationToken\)/);assert.match(client,/PostAsync<T>\([^\n]*CancellationToken cancellationToken/);assert.match(client,/GetAsync<T>\([^\n]*CancellationToken cancellationToken/);});
check('directory uses non-directive variable',()=>{const s=read('src/Carcinus.Web/Views/Home/PublicDirectory.cshtml');assert.doesNotMatch(s,/@page\b/);assert.match(s,/@directoryPage\.Items\.Count/);});
check('known retired controllers absent and guarded by ordinary MSBuild',()=>{for(const p of ['src/Carcinus.Web/Controllers/Api/V2/MeetingsController.cs','src/Carcinus.Web/Controllers/RelationshipController.cs','src/Carcinus.SiteFactory.Api/Controllers/RelationshipController.cs']){assert.ok(!fs.existsSync(path.join(root,p)));assert.ok(read('src/Directory.Build.targets').includes(p.slice(4)));}});
console.log(`Build correction source validation: ${count}/${count} passed (not compilation)`);
