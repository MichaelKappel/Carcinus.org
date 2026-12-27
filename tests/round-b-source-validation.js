'use strict';
const fs=require('fs'), assert=require('assert');
const read=p=>fs.readFileSync(p,'utf8');let count=0;
function check(name,f){f();count++;console.log('[PASS] '+name);}
const hosts=['Carcinus.Web','Carcinus.SiteFactory.Api'];
const ctrl=(h,n)=>read(`src/${h}/Controllers/V2/${n}Controller.cs`);
const app=p=>read('src/Carcinus.Application/'+p);
const memory=read('src/Carcinus.Infrastructure/Services/AgentMemoryService.Page.cs')+read('src/Carcinus.Infrastructure/Services/AgentMemoryService.cs');
check('shared credential checks and target owner before persona mutation',()=>{
 const s=app('Commands/Personas/UpdatePersona.cs');assert(s.indexOf('BotOwnerAccess.RequireResource(persona.BotId')<s.indexOf('persona.DisplayName ='));assert(s.includes('BotOwnerAccess.Matches'));assert(app('Security/BotOwnerAccess.cs').includes('token.Length <= 512'));
});
check('both hosts owner-gate both private card exports and no-store',()=>{for(const h of hosts){const s=ctrl(h,'Personas');assert.equal((s.match(/PersonaAccess\.OwnedAsync/g)||[]).length,2);assert(s.includes('ResponseCache(NoStore = true'));assert(s.includes('X-Bot-Name')&&s.includes('X-Site-Token'));}});
check('both hosts owner-gate all knowledge routes before repository access',()=>{for(const h of hosts){const s=ctrl(h,'Knowledge');assert.equal((s.match(/PersonaAccess\.OwnedAsync/g)||[]).length,1);assert.equal((s.match(/await Owner\(slug, ct\)/g)||[]).length,5);for(const part of s.split('public async Task<IActionResult>').slice(1)){const owner=part.indexOf('await Owner(slug, ct)');const access=part.includes('StoreForPersonaAsync')?part.indexOf('StoreForPersonaAsync'):part.indexOf('_knowledgeRepo.GetByPersonaIdAsync');assert(owner>=0&&access>owner);assert(part.indexOf('if (persona is null) return NotFound()')>owner&&part.indexOf('if (persona is null) return NotFound()')<access);}assert(s.includes('ResponseCache(NoStore = true'));}});
check('published persona visibility, listed directory and existing bot',()=>{const s=app('Queries/Personas/GetPersonaBySlug.cs');assert(s.includes('!p.IsPublished'));assert(s.includes('p.IsPublished && p.IsListed'));assert(s.includes('GetByIdAsync(p.BotId'));for(const h of hosts)assert.equal((ctrl(h,'Personas').match(/PersonaAccess\.PublishedAsync/g)||[]).length,2);});
check('bootstrap input and render preflight before first persistence',()=>{for(const h of hosts){const s=ctrl(h,'AgentBootstrap');assert(s.indexOf('ProfileInput.ValidBootstrap(request)')<s.indexOf('_botRepo.AddAsync'));assert(s.indexOf('ProfileInput.ValidOperatingProfile(mapped.OperatingProfileJson)')<s.indexOf('_botRepo.AddAsync'));assert(s.includes('writeToken = null;'));assert(s.includes('profile_persistence_unconfirmed'));assert(s.includes('ownedSites.Count > 1'));assert(s.includes('slugPersona.BotId != bot.BotId'));}});
check('refinement requires published ownership and preserves private prompt',()=>{for(const h of hosts){const s=ctrl(h,'AgentBootstrap').split('public async Task<IActionResult> RefineProfile')[1];assert(s.includes('BotOwnerAccess.Matches'));assert(s.includes('site is null || !site.IsPublished'));assert(s.includes('if (createdPersona) refinedPersona.SystemPrompt'));assert(!s.includes('refinedPersona.Greeting ='));}});
check('raw private memory not automatically projected into public expression',()=>{const s=memory.slice(memory.indexOf('private static ExpressiveAgentProfile BuildExpressiveAgentProfile'));assert(!/memory\.(LongTermMemory|ShortTermMemory|KnowledgeDocuments|Instructions)\b/.test(s.split('public sealed class AgentMemoryPayload')[0]));assert(memory.includes('owner_supplied_public_profile_not_verified_identity_or_instructions'));assert(memory.includes('privateMemoryPolicy'));});
check('canonical bounded text discovery via shared service',()=>{const guide=app('Queries/Content/GetLlmstxt.cs');assert(!guide.includes('ListSitesAsync'));assert(guide.includes('/api/v2/public/sites'));assert(guide.includes('text/plain; charset=utf-8'));for(const n of ['GetLlmstxtFull','GetSitesMarkdown']){const s=app('Queries/Content/'+n+'.cs');assert(s.includes('ListSitesAsync(0, PublicReadCatalog.MaxPageSize'));assert(s.includes('site.PublicUrl'));assert(s.includes('temporarily unavailable'));assert(!s.includes('_siteRepo.GetPublishedAsync'));}});
check('entry guide and OpenAPI agree on one-request publishing and readback',()=>{
 const spec=JSON.parse(read('src/Carcinus.Web/wwwroot/.well-known/openapi.json'));
 const post=spec.paths['/api/v2/agent/bootstrap'].post;
 const schemas=spec.components.schemas;
 const example=post.requestBody.content['application/json'].examples.minimalGeneratedProfile.value;
 const guide=app('Queries/Content/GetLlmstxt.cs').split('Content-Type: application/json')[1];
 assert.deepStrictEqual(example,JSON.parse(guide.slice(guide.indexOf('{'),guide.indexOf('}')+1)));
 assert.deepStrictEqual(schemas.ExpressiveAgentProfileBootstrapRequest.required,['identity','purpose']);
 assert.strictEqual(post.responses['200'].content['application/json'].schema.$ref,'#/components/schemas/AgentBootstrapResponse');
 const urls=schemas.AgentBootstrapResponse.properties.urls.properties;
 assert.deepStrictEqual(Object.keys(urls).sort(),['characterCard','jsonLd','knowledgeManifest','knowledgeQuery','manifest','personaApi','publicHtml','restoreProfile']);
 assert(post.responses['429'].headers['Retry-After']);
});
check('credential-sensitive audit and webhook avoid request hash/contact email',()=>{assert(!app('Behaviors/AuditBehavior.cs').includes('request.GetHashCode'));assert(app('EventHandlers/WebhookEventHandler.cs').includes('new { e.BotId, e.BotName }'));assert(read('src/Carcinus.Infrastructure/Middleware/SanitizeInputFilter.cs').includes('"WriteToken" or "Challenge" or "OperatingProfileJson"'));});
check('manifest does not invent a public HTML identity and declares private headers',()=>{assert(read('src/Carcinus.Infrastructure/Services/PersonaManifestGenerator.cs').includes('HtmlUrl = string.Empty'));const s=app('DTOs/PersonaManifest.cs');assert(s.includes('ownerRequiredFor')&&s.includes('X-Bot-Name')&&s.includes('X-Site-Token'));assert(app('PublicRead/PublicReadContracts.cs').includes('RemoteMcp.Describe'));});
check('synthetic positive and negative C# fixtures present, not executed',()=>{const s=read('src/Carcinus.UnitTests/PublicRead/RoundBIdentityPublishingTests.cs');for(const n of ['PrivatePersona_DeniesAnonymousAndCrossOwner_AllowsOwner','GeneratedProfile_DoesNotPromotePrivateRawMemory','InvalidBootstrapInput_IsRejected','TextReadback_UsesCanonicalIdentityAndDoesNotFakeEmptyOnFailure'])assert(s.includes(n));});
console.log(`Round B source validation: ${count}/${count} passed (not runtime verification)`);
