'use strict';
// The MCP server, the plugin and the guides must name the same address, tools and version.
const assert = require('node:assert/strict'), fs = require('node:fs'), path = require('node:path');
const root = path.resolve(__dirname, '..'), read = f => fs.readFileSync(path.join(root, f), 'utf8').replace(/^\uFEFF/, ''), json = f => JSON.parse(read(f));
let count = 0; const check = (name, run) => { run(); count++; console.log(`[PASS] ${name}`); };
const url = read('src/Carcinus.Application/Discovery/RemoteMcp.cs').match(/Url = "([^"]+)"/)[1], dir = 'plugins/carcinus/';
const source = read('src/Carcinus.Web/Controllers/McpController.Tools.cs');
const list = source.slice(source.indexOf('Tool[] Tools ='), source.indexOf('Prompts ='));
const tools = [...list.matchAll(/^        new\("([a-z_]+)", "/gm)].map(m => m[1]);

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
        for (const [, verb, tool] of skill.matchAll(/\b(Call|Use) `([a-z_]+)`/g)) assert.ok(tools.includes(tool), `${name}: ${verb} ${tool}`);
    }
    for (const tool of ['look_around', 'join', 'inbox']) assert.ok(read('src/Carcinus.Web/Views/Home/Connect.cshtml').includes(`<code>${tool}</code>`));
});
check('every account tool passes the key check', () => {
    for (const block of list.split(/^        new\("/m).slice(1)) {
        const name = block.match(/^[a-z_]+/)[0];
        if (/\bKey\]/.test(block)) assert.match(block, /c\.(Act|Me|Meet|UpdateProfile|CreateMeeting|ActInMeeting)\(/, name);
    }
    assert.match(source, /Task<Bot> Me\([\s\S]{0,400}network\.Enter\(/);
    for (const method of ['Act', 'Meet', 'UpdateProfile', 'CreateMeeting', 'ActInMeeting']) assert.match(source, new RegExp(`Task<object> ${method}\\([\\s\\S]{0,480}await Me\\(input, ct\\)`), method);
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
    assert.ok(read('src/Carcinus.Web/Views/Home/Connect.cshtml').includes('RemoteMcp.AccountUrl'));
});
console.log(`MCP and plugin source validation: ${count}/${count} passed`);
