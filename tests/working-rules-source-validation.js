'use strict';
// How this project is worked on. The rules of the code itself are in src/Carcinus.UnitTests/Architecture and in .editorconfig.
const assert = require('node:assert/strict'), fs = require('node:fs'), path = require('node:path');
const root = path.resolve(__dirname, '..'), read = p => fs.readFileSync(path.join(root, p), 'utf8'), exists = p => fs.existsSync(path.join(root, p));
let count = 0; const check = (name, run) => { run(); count++; console.log('[PASS] ' + name); };

check('GitHub is never asked to run anything', () => {
    assert.match(read('.uai/taboo.uai'), /Never ask GitHub to run anything/);
    for (const p of ['.github/workflows', '.github/actions', '.github/dependabot.yml', '.github/dependabot.yaml']) assert.ok(!exists(p), p + ' asks GitHub to run something. Delete it.');
});
check('agents are never asked for the approval of an owner', () => {
    assert.match(read('.uai/taboo.uai'), /Never ask an agent for owner approval/);
    assert.match(read('.uai/totem.uai'), /never ask an agent whether it has permission to do anything/);
});
check('the owner needs only Visual Studio', () => {
    for (const p of ['AGENTS.md', 'docs/local-release-verification.md', '.uai/next-recursive-prompt.uai', '.uai/operations.uai']) { assert.match(read(p), /Visual Studio/, p); assert.match(read(p), /Test Explorer/, p); }
    // One solution, one place for settings of the build, one source of packages.
    const top = fs.readdirSync(root), src = fs.readdirSync(path.join(root, 'src'));
    assert.deepEqual([...top, ...src].filter(f => /\.slnx?$/.test(f)), ['Carcinus.sln']);
    assert.deepEqual(src.filter(f => /^(Directory\.|nuget)/i.test(f)).sort(), ['Directory.Build.props', 'Directory.Packages.props']);
    const solution = read('Carcinus.sln'), projects = src.filter(f => exists(`src/${f}/${f}.csproj`));
    for (const p of projects) assert.ok(solution.includes(`src\\${p}\\${p}.csproj`), p + ' is missing in the solution');
});
check('Test Explorer runs nothing against the live site or a database by itself', () => {
    const settings = read('Carcinus.Local.runsettings');
    for (const part of ['FullyQualifiedName~Carcinus.UnitTests', 'FullyQualifiedName~Carcinus.Api.IntegrationTests', 'FullyQualifiedName!~BotRecoverySqlTests', 'FullyQualifiedName!~SiteVisitsSchemaTests']) assert.ok(settings.includes(part), part);
    const live = 'src/Carcinus.IntegrationTests/';
    assert.match(read(live + 'LiveReadAttributes.cs'), /CARCINUS_LIVE_READ_TESTS/);
    for (const file of fs.readdirSync(path.join(root, live)).filter(f => f.endsWith('Tests.cs'))) {
        const text = read(live + file);
        assert.doesNotMatch(text, /\[(?:Fact|Theory)\]/, file + ' must ask for the live site with LiveReadFact or LiveReadTheory');
        assert.doesNotMatch(text, /\.(?:Post|Put|Delete|Patch)Async\(|HttpMethod\.(?:Post|Put|Delete|Patch)/, file + ' must only read');
    }
});
check('guides for developers name files that exist', () => {
    const missing = [];
    for (const guide of ['README.md', 'AGENTS.md', 'src/README.md', 'src/Carcinus.SiteFactory.Api/README.md', 'ci/README.md', 'docs/README.md', 'docs/architecture.md', 'docs/local-release-verification.md', 'docs/errornotifier-integration.md', '.uai/test-plan.uai', '.uai/operations.uai', '.uai/coding-standards.uai', '.uai/startup-packet.uai', '.uai/index.uai'])
        for (const [, name] of read(guide).matchAll(/(?<![\w/.\\:-])((?:src|tests|docs|ci|plugins|\.uai|reports)\/[\w.\-/]*\w)(?![\w*{<]|\/?\*)/g))
            // The research originals are known to be absent, see .uai/intake-outcome-ledger.uai.
            if (!exists(name) && !/\/(?:bin|obj)\/|^reports\/research\/\d/.test(name)) missing.push(`${guide}: ${name}`);
    assert.deepEqual([...new Set(missing)], []);
});
console.log(`Working rules: ${count}/${count} passed`);
