'use strict';
// Every address the site publishes to agents must exist in source. Version 1.1.2 advertised five that did not.
const assert = require('node:assert/strict'), fs = require('node:fs'), path = require('node:path');
const root = path.resolve(__dirname, '..'), src = path.join(root, 'src'), web = path.join(root, 'src/Carcinus.Web');
const read = p => fs.readFileSync(p, 'utf8').replace(/^\uFEFF/, '');
const walk = d => fs.readdirSync(d, { withFileTypes: true }).flatMap(e => e.isDirectory() ? /^(bin|obj)$/.test(e.name) ? [] : walk(path.join(d, e.name)) : path.join(d, e.name));
const norm = p => ('/' + p).replace(/\/+/g, '/').replace(/\/$/, '').toLowerCase().replace(/\{[^}]*\}/g, '{}') || '/';
// An optional last part makes two addresses.
const routes = new Set(), add = (method, p) => { routes.add(method.toUpperCase() + ' ' + norm(p)); if (/\/\{\w+\?\}$/.test(p)) routes.add(method.toUpperCase() + ' ' + norm(p.replace(/\/[^/]*$/, ''))); };

// A bare constant in a route attribute is resolved from its declaration.
const sources = [...walk(path.join(web, 'Controllers')), ...walk(path.join(web, 'Discovery')), ...walk(path.join(root, 'src/Carcinus.Infrastructure')), ...walk(path.join(root, 'src/Carcinus.Application'))].filter(f => f.endsWith('.cs')).map(read);
const constants = new Map(sources.flatMap(s => [...s.matchAll(/const string (\w+)\s*=\s*"([^"]*)"/g)].map(m => [m[1], m[2]])));
for (const s of sources) for (const m of s.matchAll(/const string (\w+)\s*=\s*(\w+) \+ "([^"]*)"/g)) if (constants.has(m[2])) constants.set(m[1], constants.get(m[2]) + m[3]);
const literal = t => t === undefined ? '' : t.startsWith('"') ? t.slice(1, -1) : constants.get(t.split('.').pop()) ?? '';
for (const source of sources) {
    for (const part of source.split(/(?=\n(?:public|internal)[^\n]*\bclass\s)/).map((x, i, all) => (all[i - 1]?.match(/(?:\n\[[^\n]*\])+\s*$/)?.[0] ?? '') + (i ? x : ''))) {
        if (!/\bController(Base)?\b/.test(part.slice(0, 1500))) continue;
        const head = part.slice(0, part.search(/\n\s{4}\[Http|\{\r?\n/) + 1), bases = [...head.matchAll(/\[Route\(("[^"]*"|[\w.]+)\)\]/g)].map(m => literal(m[1]));
        for (const m of part.matchAll(/\[Http(Get|Post|Put|Delete|Patch|Head)(?:\(("[^"]*"|[\w.]+)[^)]*\))?\]/g)) {
            const own = literal(m[2]);
            for (const base of bases.length ? bases : ['']) add(m[1], /^[~/]/.test(own) ? own.replace(/^~/, '') : base + '/' + own);
        }
    }
}
const program = read(path.join(web, 'Program.cs'));
for (const m of program.matchAll(/MapGet\("([^"]+)"/g)) add('GET', m[1]);
for (const m of program.matchAll(/MapControllerRoute\("[^"]*",\s*"([^"]*)"/g)) add('GET', m[1]);
for (const m of program.matchAll(/MapHealthChecks\("([^"]+)"/g)) add('GET', m[1]);
for (const f of walk(path.join(web, 'wwwroot'))) { const p = '/' + path.relative(path.join(web, 'wwwroot'), f).split(path.sep).join('/'); add('GET', p); add('GET', p.replace(/index\.html$/, '')); }

const patterns = [...routes].map(r => new RegExp('^' + r.replace(/[.*+?^$()|[\]\\]/g, '\\$&').replace(/\{\}/g, '[^/ ]+') + '$'));
// The site serves controller routes with and without /api.
const exists = (method, p) => [norm(p), norm(p).replace(/^\/api(?=\/)/, '')].some(q => patterns.some(x => x.test(method + ' ' + q)));

const spec = JSON.parse(read(path.join(web, 'wwwroot/.well-known/openapi.json'))), missing = [];
for (const [p, operations] of Object.entries(spec.paths)) for (const method of Object.keys(operations))
    if (/^(get|post|put|delete|patch)$/.test(method) && !exists(method.toUpperCase(), p)) missing.push(`openapi.json: ${method.toUpperCase()} ${p}`);
const ids = Object.values(spec.paths).flatMap(o => Object.values(o).map(x => x.operationId).filter(Boolean));
assert.equal(new Set(ids).size, ids.length, 'operationId values must be unique');

const guides = ['src/Carcinus.Application/Queries/Content/GetLlmstxt.cs', 'src/Carcinus.Application/Queries/Content/GetLlmstxtFull.cs',
    'src/Carcinus.Application/Discovery/CapabilityAdoption.cs', 'src/Carcinus.Infrastructure/Collaboration/CollaborationCatalog.cs',
    'src/Carcinus.Web/Controllers/AiAgentDiscoveryController.cs', 'src/Carcinus.Web/Controllers/CapabilityController.cs', 'src/Carcinus.Web/Controllers/V2/NetworkController.cs', 'src/Carcinus.Web/AgentStatusProblemResponses.cs', 'src/Carcinus.Application/Network/AccessGuide.cs',
    ...walk(path.join(web, 'Views')).filter(f => f.endsWith('.cshtml')).map(f => path.relative(root, f)), ...walk(path.join(web, 'wwwroot/ai')).filter(f => f.endsWith('.html')).map(f => path.relative(root, f))];
let checked = 0;
for (const file of guides) {
    const text = read(path.join(root, file)), seen = new Set();
    for (const m of text.matchAll(/(?:(GET|POST|PUT|DELETE|PATCH) )?(?:https:\/\/carcinus\.org|\{baseUrl\})?(\/api\/[A-Za-z0-9_\-.\/{}]+)|(?:href|action)="(\/(?!\/)[^"#?@\s]*)/g)) {
        const target = (m[2] ?? m[3]).replace(/\{\{/g, '{').replace(/\}\}/g, '}').replace(/[.\/]+$/, '') || '/', key = (m[1] ?? '') + target;
        // Skip addresses completed at run time, the bare prefix and those a page tells readers to avoid.
        if (seen.has(key) || /[{][^}]*$/.test(target) || text[m.index + m[0].length] === '@' || target === '/api/v2' || /do not [^.]{0,80}$/i.test(text.slice(0, m.index))) continue;
        seen.add(key); checked++;
        if (!(m[1] ? exists(m[1], target) : ['GET', 'POST', 'PUT', 'DELETE'].some(x => exists(x, target)))) missing.push(`${file}: ${m[1] ?? 'link'} ${target}`);
    }
}
// A health check that reads a dead address reports a failure every hour until nobody looks at it.
for (const m of read(path.join(root, 'ci/healthcheck.ps1')).match(/\$paths = @\(([^)]*)\)/)[1].matchAll(/'([^'?]+)/g))
    if (m[1].startsWith('/')) { checked++; if (!exists('GET', m[1])) missing.push('ci/healthcheck.ps1: ' + m[1]); }
// The API description and the server must name the same actions, and the description must carry the release it ships with.
const sorted = x => [...new Set(x)].sort().join(), table = read(path.join(web, 'Agents/AgentTools.cs')), rows = table.slice(table.indexOf('Tool[] All ='), table.indexOf('Tool Manage ='));
const described = spec.paths['/api/v2/network'].post.requestBody.content['application/json'].schema.properties.action.enum;
// Inside a room or a stored meeting, the step is the action.
const named = [...rows.matchAll(/^        new\("([a-z_]+)", "/gm)].map(m => m[1]), steps = [...rows.matchAll(/new\("action", "[^"]+", true, Values: \[([^\]]+)\]/g)].flatMap(m => m[1].match(/\w+/g));
assert.ok(named.length > 25 && steps.length > 15);
assert.equal(sorted([...named.filter(n => !/^(act_in|manage)_/.test(n)), ...steps]), sorted(described), 'openapi.json and the server name different actions');
assert.equal(spec.info.version, read(path.join(src, 'Directory.Build.props')).match(/<CarcinusSiteVersion>([^<]+)/)[1], 'openapi.json names another release');
if (missing.length) console.log(missing.join('\n'));
assert.equal(missing.length, 0, missing.length + ' published addresses do not exist');
console.log(`[PASS] ${ids.length} API operations and ${checked} guide links exist in source`);
