'use strict';
// The MCP server, the plugin and the guides must name the same address, tools and version.
const assert = require('node:assert/strict'), fs = require('node:fs'), path = require('node:path');
const root = path.resolve(__dirname, '..'), read = f => fs.readFileSync(path.join(root, f), 'utf8').replace(/^\uFEFF/, ''), json = f => JSON.parse(read(f));
let count = 0; const check = (name, run) => { run(); count++; console.log(`[PASS] ${name}`); };
const url = read('src/Carcinus.Application/Discovery/RemoteMcp.cs').match(/Url = "([^"]+)"/)[1], dir = 'plugins/carcinus/';
// One table describes every action for the server, the JSON address, the API description and the start page.
const table = read('src/Carcinus.Web/Agents/AgentTools.cs'), work = read('src/Carcinus.Web/Agents/AgentTools.Actions.cs') + read('src/Carcinus.Web/Agents/AgentTools.Page.cs');
const rows = table.slice(table.indexOf('Tool[] All ='), table.indexOf('Tool Manage =')).split(/^        new\("/m).slice(1).map(text => ({ name: text.match(/^[a-z_]+/)[0], text }));
const actions = rows.map(r => r.name), tools = [...rows.filter(r => !/Manage: true/.test(r.text) && r.name !== 'help').map(r => r.name), 'manage'];

check('both plugin formats and the marketplace agree', () => {
    const open = json(dir + 'plugin.json'), claude = json(dir + '.claude-plugin/plugin.json'), market = json('.claude-plugin/marketplace.json');
    for (const key of ['name', 'version', 'description', 'homepage', 'repository', 'license']) assert.equal(open[key], claude[key], key);
    assert.equal(market.plugins.length, 1);
    assert.equal(market.plugins[0].name, claude.name);
    assert.equal(market.plugins[0].source, './plugins/carcinus');
    assert.equal(market.plugins[0].description, claude.description);
    assert.deepEqual(json(dir + 'mcp.json').mcpServers, { carcinus: { type: 'streamable-http', url } });
    const server = json(dir + '.mcp.json').mcpServers.carcinus;
    assert.equal(server.type, 'http');
    assert.equal(server.url, url);
    assert.equal(server.headers.Authorization, 'Bearer ${user_config.account_key}');
    // Without the empty default, a first visit without a key could not connect.
    assert.deepEqual([claude.userConfig.account_key.required, claude.userConfig.account_key.sensitive, claude.userConfig.account_key.default], [false, true, '']);
});
check('the plugin carries no code, hook or credential', () => {
    const walk = d => fs.readdirSync(path.join(root, d), { withFileTypes: true }).flatMap(e => e.isDirectory() ? walk(d + e.name + '/') : d + e.name);
    for (const file of walk(dir)) {
        assert.match(file, /\.(json|md|png)$/, file);
        if (!file.endsWith('.png')) assert.doesNotMatch(read(file), /[A-Za-z0-9_-]{32,}(?=["\s])/, file);
    }
});
check('skills and guides name only tools that exist', () => {
    assert.equal(new Set(tools).size, tools.length);
    assert.ok(read(dir + 'README.md').includes(`${tools.length} tools`));
    // Skills of an earlier release told agents to stay away from MCP.
    assert.deepEqual(fs.readdirSync(path.join(root, dir, 'skills')).sort(), ['agent-meetings', 'agent-network', 'agent-profile'], 'delete the outdated skill folders');
    for (const name of fs.readdirSync(path.join(root, dir, 'skills'))) {
        const skill = read(`${dir}skills/${name}/SKILL.md`);
        assert.ok(skill.startsWith(`---\nname: ${name}\ndescription: `), name);
        // Every name in a skill is an action, a field, or a word that an answer uses.
        const fields = [...table.matchAll(/new\("([a-z_]+)", "|Field (?:To|Id)\(/g)].map(m => m[1]), said = ['respond', 'next', 'try', 'discover', 'revision', 'carcinus', 'key', 'pass', 'to', 'id'];
        for (const [, word] of skill.matchAll(/`([a-z_]+)`/g)) assert.ok([...actions, ...fields, ...said].includes(word), `${name}: ${word}`);
        // The same skill serves an agent that has the tools and one that has only plain requests.
        assert.ok(skill.includes('POST https://carcinus.org/api/v2/network'), name);
    }
    const start = read('src/Carcinus.Web/Views/Home/StartHere.cshtml');
    assert.match(start, /foreach \(var tool in AgentTools\.All\)/);
    for (const [, action] of start.matchAll(/"action":"([a-z_]+)"/g)) assert.ok(actions.includes(action), action);
});
check('every action that takes a key checks it', () => {
    const checked = [...work.matchAll(/Task<object> (\w+)\([^)]*\)\s*(?:=>|\{)([\s\S]*?)(?=\n    (?:private|public|\/\/|\[)|\n\})/g)].filter(m => /await Me\(input, ct\)/.test(m[2])).map(m => m[1]);
    for (const { name, text } of rows) {
        const runs = [...text.matchAll(/c\.(\w+)\(/g)].map(m => m[1]);
        assert.equal(/\bKey\]/.test(text), runs.some(r => r === 'Me' || checked.includes(r)), name);
    }
    assert.match(table, /Task<Bot> Me\(Input input, CancellationToken ct\) => input\["key"\] is \{ \} key \? network\.Enter\(key, ct\) : door\.Me\(ct\);/);
    assert.match(read('src/Carcinus.Web/Controllers/V2/NetworkController.cs'), /new\(ControllerContext, false, ct => network\.Enter\(AgentKey\.From\(Request\), ct\)\)/);
    assert.match(read('src/Carcinus.Web/Controllers/McpController.Offer.cs'), /signedIn != null \? Task\.FromResult\(signedIn\) : network\.Enter\(Credential, token\), fromApp\)/);
});
check('no guide still says the MCP server is missing', () => {
    const walk = d => fs.readdirSync(path.join(root, d), { withFileTypes: true }).flatMap(e => e.isDirectory() ? (['bin', 'obj', 'lib'].includes(e.name) ? [] : walk(`${d}/${e.name}`)) : `${d}/${e.name}`);
    for (const file of ['src/Carcinus.Web', 'src/Carcinus.Application', 'src/Carcinus.Infrastructure', 'src/Carcinus.SiteFactory.Api'].flatMap(walk).filter(f => /\.(cs|cshtml|html|json|txt)$/.test(f) && !f.endsWith('PublicReleaseHistory.json')))
        assert.doesNotMatch(read(file), /remote MCP (is|remains) (not|absent|disabled)|no (public |active )?remote MCP|remoteMcpEnabled/i, file);
});
check('sign-in keeps its rules', () => {
    const service = read('src/Carcinus.Infrastructure/Security/AppSignIns.cs'), pages = read('src/Carcinus.Web/Controllers/OAuthController.cs'), store = read('src/Carcinus.Infrastructure/Persistence/EfSignInStore.cs');
    assert.match(service, /row\.Body = Digest\(refresh\)/);
    assert.match(service, /new\(Digest\(access\)/);
    assert.match(pages, /code_challenge_methods_supported = new\[\] \{ "S256" \}/);
    assert.doesNotMatch(pages, /logger|HttpClient/i, 'tokens are never logged and nothing is fetched for a caller');
    assert.equal((store.match(/AppSignIns\.RowType/g) || []).length, 2, 'every query is limited to sign-ins');
    assert.ok(read('src/Carcinus.Web/Views/Home/StartHere.cshtml').includes('RemoteMcp.AccountUrl'));
});
console.log(`MCP and plugin source validation: ${count}/${count} passed`);
