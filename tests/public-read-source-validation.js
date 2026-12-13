// Offline structural checks only; the C# regression suite is the behavioral gate.
const fs=require('fs'), path=require('path'), assert=require('node:assert/strict');
const root=path.resolve(__dirname,'..'), read=p=>fs.readFileSync(path.join(root,p),'utf8');
const app='src/Carcinus.Application/PublicRead/', infra='src/Carcinus.Infrastructure/PublicRead/';
const contract=read(app+'PublicReadContracts.cs'), service=read(app+'PublicReadService.cs'), repo=read(infra+'EfPublicSiteReadRepository.cs'), controller=read(infra+'PublicReadController.cs'), tools=read('src/Carcinus.McpServer/Tools/PublicReadTools.cs');
let pass=0,fail=0; function test(name,fn){try{fn();pass++;console.log('[PASS] '+name)}catch(e){fail++;console.error('[FAIL] '+name+': '+e.message)}}
const includes=(s,x)=>assert.ok(s.includes(x),x);
test('exact three public operation identifiers and tool bindings',()=>{
  assert.deepEqual([...contract.matchAll(/public const string (ListSites|GetSite|ListTemplates) = "([^"]+)"/g)].map(m=>m[2]),['list_public_sites','get_public_site','list_templates']);
  assert.deepEqual([...tools.matchAll(/McpServerTool\(Name = PublicReadCatalog\.(\w+), ReadOnly = true, Destructive = false\)/g)].map(m=>m[1]),['ListSites','GetSite','ListTemplates']);
  includes(read('src/Carcinus.McpServer/Program.cs'),'.WithTools<PublicReadTools>()');
});
test('narrow projection contains no IDs, content bodies, contact or credential fields',()=>{
  const p=contract.match(/record PublicSiteMetadata\(([^)]+)\)/)[1];
  assert.deepEqual(p.split(', ').map(s=>s.split(' ').at(-1)),['Slug','Title','Description','PublicUrl','UpdatedUtc']);
  assert.doesNotMatch(repo.slice(repo.indexOf("private async Task<IReadOnlyList<PublicSiteCandidate>> ReadAsync")),/HtmlTemplate|MarkdownContent|ContactEmail|WriteToken|GetAllAsync|FromSqlRaw/);
  assert.doesNotMatch(repo,/ContactEmail|WriteToken|GetAllAsync|FromSqlRaw/);
  includes(repo,'query.Select(s => new PublicSiteCandidate(s.Bot!.BotName, s.Title, s.Description, s.UpdatedUtc, s.IsPublished))');
});
test('publication filters and bounded database query',()=>{
  includes(repo,'s.IsPublished && s.Bot != null'); includes(repo,'other.SiteId != s.SiteId));'); assert.doesNotMatch(repo,/other\.IsPublished/);
  includes(repo,'.AsNoTracking()');includes(repo,'.OrderBy(s => s.Bot!.BotName).ThenBy(s => s.SiteId).Skip(offset).Take(count)');
  includes(repo,'.Where(s => s.Bot!.BotName == slug).Take(2)'); includes(service,'candidate.IsPublished && IsValidSlug');
  includes(service,'candidates.Count != 1'); includes(service,'StringComparison.Ordinal');
});
test('bounded input, result and canonical public origin',()=>{
  for(const s of ['MaxPageSize = 50','MaxOffset = 10000','DefaultPageSize = 20'])includes(contract,s);
  for(const s of ['offset > PublicReadCatalog.MaxOffset','limit > PublicReadCatalog.MaxPageSize','sites.ListAsync(offset, limit + 1','candidates.Take(limit)','uri.UserInfo.Length != 0','uri.AbsolutePath != "/"','uri.Query.Length != 0','new Uri(origin.Value, $"/public/{candidate.Slug}/")','Bound(candidate.Title, 512)','Bound(candidate.Description, 2048)'])includes(service,s);
  assert.doesNotMatch(service,/Request\.Host|HttpClient|GetByIdAsync/);
});
test('template index uses existing source and fixed embedded resource',()=>{
  const p='src/Carcinus.Web/wwwroot/templates/index.json';const entries=JSON.parse(read(p)).templates;
  assert.ok(entries.length>0&&entries.length<=64); assert.ok(Buffer.byteLength(read(p))<=65536);
  const keys=new Set();for(const t of entries){assert.match(t.key,/^[a-z0-9]+(?:-[a-z0-9]+)*$/);assert.ok(t.key.length>=3&&t.key.length<=60&&!keys.has(t.key));keys.add(t.key);assert.ok(fs.existsSync(path.join(root,`src/Carcinus.Web/wwwroot/templates/${t.key}.html`)));for(const [k,max] of [['displayName',128],['description',512],['agentType',64],['version',32]])assert.ok(typeof t[k]==='string'&&t[k].trim()&&t[k].length<=max)}
  includes(read('src/Carcinus.Infrastructure/Carcinus.Infrastructure.csproj'),'..\\Carcinus.Web\\wwwroot\\templates\\index.json');
  includes(read(infra+'EmbeddedPublicTemplateIndex.cs'),'GetManifestResourceStream("Carcinus.PublicTemplates.index.json")');
  includes(service,'!IsValidSlug(key) || !keys.Add(key)');includes(service,'MaxIndexBytes');assert.doesNotMatch(service,/File\.Open|Path\.Combine/);
});
test('template stream uses the documented .NET ReadAtLeastAsync parameter and byte-limit regression',()=>{
  includes(service,'ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken: ct)');
  assert.doesNotMatch(service,/throwIfEndOfStream\s*:/);
  includes(service,'new byte[MaxIndexBytes + 1]');
  includes(service,'if (length > MaxIndexBytes)');
  const t=read('src/Carcinus.UnitTests/PublicRead/PublicReadTests.cs');
  for(const s of ['TemplateIndex_EnforcesByteLimit','InlineData(65536, "retrieved")','InlineData(65537, "unavailable")'])includes(t,s);
});
test('shared HTTP and stdio service, explicit no-store and status semantics',()=>{
  for(const h of ['Carcinus.Web','Carcinus.SiteFactory.Api'])includes(read(`src/${h}/Program.cs`),'AddApplicationPart(typeof(Carcinus.Infrastructure.PublicRead.PublicReadController).Assembly)');
  for(const op of ['ListSitesAsync','GetSiteAsync','ListTemplatesAsync']){includes(controller,'service.'+op);includes(tools,'service.'+op)}
  for(const s of ['NoStore = true','"retrieved" => 200','"invalid_input" => 400','"not_found" => 404','"unavailable" => 503'])includes(controller,s);
  assert.equal((controller.match(/\[HttpGet\(/g)||[]).length,6);assert.equal((controller.match(/\[HttpHead\(/g)||[]).length,6);assert.doesNotMatch(controller,/HttpPost|HttpPut|HttpDelete|HttpPatch/);
  includes(tools,'IsError = result.Code != "retrieved"');includes(tools,'StructuredContent = JsonSerializer.SerializeToElement');
});
test('failures and cancellation do not claim empty healthy data',()=>{
  includes(repo,'throw new PublicReadUnavailableException()'); includes(repo,'ct.ThrowIfCancellationRequested()');
  for(const type of ['PublicSitePage','PublicSiteMetadata','PublicTemplateMetadata[]'])includes(service,`PublicReadResult<${type}>.Failure("unavailable")`);
  includes(service,'ct.ThrowIfCancellationRequested()');assert.doesNotMatch(repo,/SaveChanges|ExecuteUpdate|ExecuteDelete/);assert.doesNotMatch(service,/SaveChanges|PublishAsync|SendAsync/);
});
test('remote MCP remains unimplemented and discovery is explicitly descriptive',()=>{
  includes(contract,'remoteMcp = new { enabled = false, implemented = false }');
  const web=read('src/Carcinus.Web/Program.cs');assert.doesNotMatch(web,/MapMcp|WithHttpTransport/);
  assert.doesNotMatch(read('src/Carcinus.Web/Carcinus.Web.csproj'),/ModelContextProtocol.AspNetCore/);
  includes(read('src/Carcinus.Web/Controllers/DiscoveryController.cs'),'kind = "descriptive_catalog"');
  includes(read('src/Carcinus.Web/wwwroot/ai/public-read.html'),'Remote MCP is not implemented or enabled.');
  includes(read('src/Carcinus.Web/Controllers/AiAgentDiscoveryController.cs'),'operations = "/api/v2/public/operations"');
});
test('synthetic C# test cases present (not executed by this script)',()=>{
 const t=read('src/Carcinus.UnitTests/PublicRead/PublicReadTests.cs');for(const n of ['List_IsBoundedAndFiltersDraftsAndInvalidSlugs','InvalidPagination_DoesNotQueryRepository','DraftMissingAndAmbiguous_AreIndistinguishable','Unavailable_IsNotEmptyAndHttpAndMcpAgree','EmbeddedTemplates_ArePublicAndDoNotReadSql','Repository_FiltersPublicationAndAmbiguousSites_WithoutWritesOrRawContent','Cancellation_Propagates','InvalidIndex_FailsClosed','Origin_RejectsNonOriginValues'])includes(t,n);
});
test('mixed published/draft ambiguity and isolated MVC fixtures are covered in source',()=>{
 const t=read('src/Carcinus.UnitTests/PublicRead/PublicReadTests.cs'); includes(t,'Make("mixed-agent", false, mixed.Bot)'); includes(t,'GetSiteAsync("mixed-agent", default)).Code');
 const h=read('src/Carcinus.UnitTests/PublicRead/PublicReadTestsHttpPipeline.cs'); for(const x of ['IPAddress.Loopback, 0','InlineData(true)','InlineData(false)','HttpStatusCode.ServiceUnavailable','HttpStatusCode.MethodNotAllowed','HttpMethod.Head','limit=not-an-integer','CacheControl?.NoStore','DidNotReceiveWithAnyArgs()'])includes(h,x);
 assert.doesNotMatch(h,/AddInfrastructure|AddHangfire|Database\.Migrate|https:\/\/carcinus\.org/);
});
console.log(`Public-read source validation: ${pass}/${pass+fail} passed (not runtime verification)`);process.exitCode=fail?1:0;
