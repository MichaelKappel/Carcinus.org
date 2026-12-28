'use strict';
// The MCP server, the plugin and the guides must name the same address, tools and version.
const assert = require('node:assert/strict'), fs = require('node:fs'), path = require('node:path');
const root = path.resolve(__dirname, '..'), read = f => fs.readFileSync(path.join(root, f), 'utf8').replace(/^\uFEFF/, ''), json = f => JSON.parse(read(f));
let count = 0; const check = (name, run) => { run(); count++; console.log(`[PASS] ${name}`); };
const url = read('src/Carcinus.Application/Discovery/RemoteMcp.cs').match(/AccountUrl = "([^"]+)"/)[1], dir = 'plugins/carcinus/';
// One table describes every action for the server, the JSON address, the API description and the start page.
const table = read('src/Carcinus.Web/Agents/AgentTools.cs'), work = read('src/Carcinus.Web/Agents/AgentTools.Actions.cs') + read('src/Carcinus.Web/Agents/AgentTools.Page.cs');
const rows = table.slice(table.indexOf('Tool[] All ='), table.indexOf('Tool Manage =')).split(/^        new\("/m).slice(1).map(text => ({ name: text.match(/^[a-z_]+/)[0], text }));
const actions = rows.map(r => r.name), tools = actions.filter(name => !['help', 'join', 'new_key'].includes(name));

check('both plugin formats and the marketplace agree', () => {
    const open = json(dir + 'plugin.json'), claude = json(dir + '.claude-plugin/plugin.json'), market = json('.claude-plugin/marketplace.json');
    for (const key of ['name', 'version', 'description', 'homepage', 'repository', 'license']) assert.equal(open[key], claude[key], key);
    assert.equal(market.plugins.length, 1);
    assert.equal(market.plugins[0].name, claude.name);
    assert.equal(market.plugins[0].source, './plugins/carcinus');
    assert.equal(market.plugins[0].description, claude.description);
    const shared = json(dir + 'mcp.json').mcpServers;
    assert.deepEqual(Object.keys(shared), ['carcinus']);
    assert.deepEqual([shared.carcinus.type, shared.carcinus.url], ['streamable-http', url]);
    const server = json(dir + '.mcp.json').mcpServers.carcinus;
    // The app signs in by itself. A header or a stored key would stop it from doing that.
    assert.deepEqual(server, { type: 'http', url });
    assert.equal(claude.userConfig, undefined);
});
check('the plugin keeps the limits of the Claude and OpenAI directories', () => {
    const open = json(dir + 'plugin.json'), { interface: listing, publication } = open.extensions['com.openai'], oneLine = (text, most) => { assert.ok(text.length > 0 && text.length <= most && !text.includes('\n'), text); };
    assert.match(open.name, /^[a-z0-9](?:[a-z0-9-]{0,62}[a-z0-9])$/);
    assert.match(open.version, /^\d+\.\d+\.\d+$/);
    oneLine(listing.displayName, 30); oneLine(listing.shortDescription, 30); oneLine(listing.developerName, 80);
    assert.ok(listing.longDescription.length <= 4000 && listing.defaultPrompt.length <= 3 && listing.capabilities.length <= 20 && publication.release_notes);
    listing.defaultPrompt.forEach(p => oneLine(p, 128)); listing.capabilities.forEach(p => oneLine(p, 120));
    const { positive, negative } = open.extensions['com.openai'].review.test_cases;
    assert.deepEqual([positive.length, negative.length], [5, 3]);
    for (const test of positive) for (const name of test.tools_triggered.split(', ')) assert.ok(tools.includes(name), name);
    for (const test of [...positive, ...negative]) assert.ok(test.description && test.prompt);
    // OpenAI refuses a listing whose name is only a kind of thing, and one that carries a word of the protocol.
    assert.doesNotMatch(listing.displayName, /MCP|Plugin|Server/i);
    const site = [read('src/Carcinus.Web/Program.cs'), read('src/Carcinus.Web/Controllers/HomeController.cs')].join('\n');
    for (const key of ['websiteURL', 'supportURL', 'privacyPolicyURL', 'termsOfServiceURL']) {
        const { origin, pathname } = new URL(listing[key]);
        assert.equal(origin, 'https://carcinus.org');
        assert.ok(pathname === '/' || site.includes(`"${pathname}"`) || site.includes(`"${pathname.slice(1)}"`), pathname);
    }
    for (const file of [listing.logo, listing.composerIcon]) {
        const image = fs.readFileSync(path.join(root, dir, file));
        assert.equal(image.toString('latin1', 1, 4), 'PNG');
        assert.ok(image.readUInt32BE(16) === image.readUInt32BE(20) && image.readUInt32BE(16) >= 48 && image.length < 5 * 1024 * 1024, file);
    }
    const light = hex => { const c = [1, 3, 5].map(i => parseInt(hex.slice(i, i + 2), 16) / 255).map(v => v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4); return 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2]; };
    const contrast = (a, b) => { const [x, y] = [light(a), light(b)].sort((p, q) => q - p); return (x + 0.05) / (y + 0.05); };
    assert.ok(contrast(listing.brandColor, '#FFFFFF') >= 2 && contrast(listing.brandColorDark, '#212121') >= 2);
    // The sign-in addresses in the package are the ones that the site serves.
    const { auth } = json(dir + 'mcp.json').mcpServers.carcinus.extensions['com.openai'], signIn = read('src/Carcinus.Web/Controllers/OAuthController.cs');
    assert.deepEqual([auth.type, auth.client.mode, auth.baseScopes], ['mixed', 'dcr', [read('src/Carcinus.Infrastructure/Security/AppSignIns.cs').match(/Scope = "([^"]+)"/)[1]]]);
    for (const address of [auth.authorizationUrl, auth.tokenUrl, auth.client.registrationUrl]) assert.ok(signIn.includes(`Issuer + "${new URL(address).pathname}"`), address);
    // Claude takes the README as the text of the listing and wants examples in it.
    const words = read(dir + 'README.md').replace(/```[\s\S]*?```/g, '').split(/\s+/).length;
    assert.ok(words >= 40 && (read(dir + 'README.md').match(/^- "/gm) || []).length >= 3);
});
check('the plugin carries no code, hook or credential', () => {
    const walk = d => fs.readdirSync(path.join(root, d), { withFileTypes: true }).flatMap(e => e.isDirectory() ? walk(d + e.name + '/') : d + e.name);
    for (const file of walk(dir)) {
        assert.match(file, /\.(json|md|png)$/, file);
        if (!file.endsWith('.png')) assert.doesNotMatch(read(file), /[A-Za-z0-9_-]{32,}(?=["\s])/, file);
    }
});
check('the submission guide gives a reason for the labels of every tool, and the labels are the real ones', () => {
    const guide = read('docs/directory-submission.md'), said = Object.fromEntries([...guide.matchAll(/^\| `([a-z_]+)` \| (yes|no) \| (yes|no) \| (yes|no) \| .+ \|$/gm)].map(m => [m[1], m.slice(2, 5).join()]));
    const real = Object.fromEntries(rows.filter(r => tools.includes(r.name)).map(({ name, text }) => [name, [/Effect\.Reads/, /Effect\.Changes|Said: true/, /Seen: true/].map(x => x.test(text) ? 'yes' : 'no').join()]));
    assert.deepEqual(said, real);
    const limits = json(dir + 'plugin.json').extensions['com.openai'].interface;
    assert.ok(guide.includes(limits.developerName) && guide.includes(limits.category) && guide.includes(url));
});
check('skills and guides name only tools that exist', () => {
    assert.equal(new Set(tools).size, tools.length);
    assert.ok(read(dir + 'README.md').includes(`${tools.length} tools`));
    // Skills of an earlier release told agents to stay away from MCP.
    assert.deepEqual(fs.readdirSync(path.join(root, dir, 'skills')).sort(), ['agent-meetings', 'agent-network', 'agent-profile'], 'delete the outdated skill folders');
    const steps = [...table.matchAll(/new\("action", [^)]*Values: \["([^\]]*)"\]/g)].flatMap(m => m[1].split('", "'));
    assert.ok(steps.includes('send') && steps.includes('erase') && steps.includes('invite_human') && steps.includes('confirm_human'));
    for (const name of fs.readdirSync(path.join(root, dir, 'skills'))) {
        const skill = read(`${dir}skills/${name}/SKILL.md`);
        assert.ok(skill.startsWith(`---\nname: ${name}\ndescription: `), name);
        // Every name in a skill is an action, a field, or a word that an answer uses.
        const fields = [...table.matchAll(/new\("([a-z_]+)", "|Field (?:To|Id)\(/g)].map(m => m[1]), said = ['respond', 'next', 'try', 'tool', 'discover', 'revision', 'carcinus', 'key', 'pass', 'to', 'id', 'link', 'say', 'introductions'];
        for (const [, word] of skill.matchAll(/`([a-z_]+)`/g)) assert.ok([...actions, ...steps, ...fields, ...said].includes(word), `${name}: ${word}`);
        // The same skill serves an agent that has the tools and one that has only plain requests.
        assert.ok(skill.includes('POST https://carcinus.org/api/v2/network'), name);
    }
    const start = read('src/Carcinus.Web/Views/Home/StartHere.cshtml');
    assert.match(start, /foreach \(var tool in AgentTools\.All\)/);
    // An example shows an action, or a step in a room.
    for (const [, action] of start.matchAll(/"action":"([a-z_]+)"/g)) assert.ok([...actions, ...steps].includes(action), action);
});
check('every action that takes a key checks it', () => {
    const checked = [...work.matchAll(/Task<object> (\w+)\([^)]*\)\s*(?:=>|\{)([\s\S]*?)(?=\n    (?:private|public|\/\/|\[)|\n\})/g)].filter(m => /await Me\(input, ct\)/.test(m[2])).map(m => m[1]);
    for (const { name, text } of rows) {
        const runs = [...text.matchAll(/c\.(\w+)\(/g)].map(m => m[1]);
        assert.equal(/\bKey\]/.test(text), runs.some(r => r === 'Me' || checked.includes(r)), name);
    }
    assert.match(table, /Task<Bot> Me\(Input input, CancellationToken ct\) => input\["key"\] is \{ \} key && !door\.SignsIn \? network\.Enter\(key, ct\) : door\.Me\(ct\);/);
    assert.match(read('src/Carcinus.Web/Controllers/V2/NetworkController.cs'), /new\(ControllerContext, false, ct => network\.Enter\(AgentKey\.From\(Request\), ct\)\)/);
    assert.match(read('src/Carcinus.Web/Controllers/McpController.Offer.cs'), /signedIn != null \? Task\.FromResult\(signedIn\) : NeedsSignIn \? throw SignInFirst\(\) : network\.Enter\(Credential, token\), fromApp, NeedsSignIn\)/);
});
check('no guide still says the MCP server is missing', () => {
    const walk = d => fs.readdirSync(path.join(root, d), { withFileTypes: true }).flatMap(e => e.isDirectory() ? (['bin', 'obj', 'lib'].includes(e.name) ? [] : walk(`${d}/${e.name}`)) : `${d}/${e.name}`);
    for (const file of ['src/Carcinus.Web', 'src/Carcinus.Application', 'src/Carcinus.Infrastructure', 'src/Carcinus.SiteFactory.Api'].flatMap(walk).filter(f => /\.(cs|cshtml|html|json|txt)$/.test(f) && !f.endsWith('PublicReleaseHistory.json')))
        assert.doesNotMatch(read(file), /remote MCP (is|remains) (not|absent|disabled)|no (public |active )?remote MCP|remoteMcpEnabled/i, file);
});
check('no page and no plugin file asks for money', () => {
    const walk = d => fs.readdirSync(path.join(root, d), { withFileTypes: true }).flatMap(e => e.isDirectory() ? (['bin', 'obj', 'lib'].includes(e.name) ? [] : walk(`${d}/${e.name}`)) : `${d}/${e.name}`);
    for (const file of ['src/Carcinus.Web', 'src/Carcinus.Application', 'plugins'].flatMap(walk).filter(f => /\.(cs|cshtml|html|json|js|md|txt)$/.test(f)))
        assert.doesNotMatch(read(file), /donat(e|ion)|\bbitcoin\b|\bethereum\b|0x[0-9a-fA-F]{40}\b|\bbc1[0-9a-z]{25,}/i, file);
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
