// Offline checks only. Actual MSBuild, VSTest and C# behavior require execution.
const fs = require('node:fs');
const path = require('node:path');
const assert = require('node:assert/strict');
const root = path.resolve(__dirname, '..');
const read = p => fs.readFileSync(path.join(root, p), 'utf8');
const exists = p => fs.existsSync(path.join(root, p));
let count = 0;
function check(name, test) { test(); count++; console.log('[PASS] ' + name); }
check('PowerShell prerequisite retired and IDE owner workflow persisted', () => {
    assert.ok(!exists('tests/verify-cumulative.ps1'));
    for (const p of ['AGENTS.md','docs/local-release-verification.md','.uai/next-recursive-prompt.uai','.uai/operations.uai']) {
        const s=read(p); assert.match(s,/Visual Studio/); assert.match(s,/Test Explorer/);
    }
});
check('build guard covers known retired paths without deleting source', () => {
    const s=read('src/Directory.Build.targets');
    const paths=[...s.matchAll(/<CarcinusRetiredSource Include="\$\(MSBuildThisFileDirectory\)([^\"]+)" Condition="'\$\(MSBuildProjectName\)' == '([^']+)'"/g)];
    assert.equal(paths.length,43); assert.equal(new Set(paths.map(m=>m[1])).size,43);
    for (const [,p,project] of paths) { assert.ok(p.startsWith(project+'/')); assert.ok(!exists('src/'+p)); assert.ok(!p.includes('/wwwroot/public/')); }
    assert.match(s,/BeforeTargets="PrepareForBuild;ComputeFilesToPublish"/);
    assert.match(s,/Code="CARC001"/); assert.match(s,/Exists\('%\(CarcinusRetiredSource.Identity\)'\)/);
    assert.doesNotMatch(s,/<(?:Delete|RemoveDir|Exec)\b/);
});
check('local test selection excludes live and SQL fixtures', () => {
    const s=read('Carcinus.Local.runsettings');
    assert.match(s,/FullyQualifiedName~Carcinus.UnitTests/);
    assert.match(s,/FullyQualifiedName~Carcinus.Api.IntegrationTests/);
    assert.match(s,/FullyQualifiedName!~BotRecoverySqlTests/); assert.match(s,/FullyQualifiedName!~SiteVisitsSchemaTests/);
    assert.doesNotMatch(s,/FullyQualifiedName~Carcinus.IntegrationTests/);
});
check('live GET tests require explicit opt-in and cannot auto-follow redirects', () => {
    const policy=read('src/Carcinus.IntegrationTests/LiveReadAttributes.cs');
    assert.match(policy,/CARCINUS_LIVE_READ_TESTS/); assert.match(policy,/"1", StringComparison.Ordinal/);
    assert.equal((policy.match(/if \(!LiveReadPolicy.Enabled\) Skip = LiveReadPolicy.Reason/g)||[]).length,2);
    for (const p of ['LiveSiteContentTests.cs','RouteRecoveryTests.cs']) {
        const s=read('src/Carcinus.IntegrationTests/'+p);
        assert.doesNotMatch(s,/\[(Fact|Theory)\]/); assert.match(s,/AllowAutoRedirect = false/);
        assert.doesNotMatch(s,/Client\.(?:Post|Put|Delete|Patch)Async\(/);
        assert.doesNotMatch(s,/\/public\/sites\.json|\/public\/testbb111709/);
    }
});
check('CLI masks all token key casing and does not implicitly persist env credentials', () => {
    const c=read('src/Carcinus.Cli/Services/ConfigManager.cs');
    assert.match(c,/GetDisplayValue\(string key\)/); assert.match(c,/"token", StringComparison.OrdinalIgnoreCase\)/);
    assert.match(c,/DefaultToken = _tokenFromEnvironment \? null : DefaultToken/);
    assert.match(c,/ApiUrl = _apiUrlFromEnvironment \? null : ApiUrl/);
    assert.match(c,/File.WriteAllText\(_configFile/);
    const command=read('src/Carcinus.Cli/Commands/UtilityCommands.cs');
    assert.match(command,/Markup.Escape\(config.GetDisplayValue\(settings.Key\)\)/);
    assert.doesNotMatch(command,/settings.Key == "token"/);
    assert.doesNotMatch(read('src/Carcinus.Cli/Program.cs'),/ex.Message/);
});
check('CLI disk-mutating test fixtures use temp paths and restore environment', () => {
    const s=read('src/Carcinus.UnitTests/Cli/CliServiceTests.cs');
    assert.match(s,/Path.GetTempPath\(\)/); assert.match(s,/ConfigManager.Load\(TestConfig\)/);
    for(const name of ['ConfigDisplay_NeverExposesToken','UnrelatedConfigSave_DoesNotPersistEnvironmentToken','ExplicitTokenSetting_IsPersistedOnlyInIsolatedFixture']) assert.ok(s.includes(name));
    assert.doesNotMatch(s,/SetEnvironmentVariable\("CARCINUS_(?:TOKEN|API_URL)", null\)/);
});
check('site integration expectation follows single-current-site contract', () => {
    const s=read('src/Carcinus.Api.IntegrationTests/Routing/ApiRoutingIntegrationTests.cs');
    assert.match(s,/SecondCurrentSite_SingleBot_IsRejected/); assert.match(s,/WithMessage\("current_site_exists"\)/);
    assert.match(read('src/Carcinus.Application/Commands/Sites/CreateSite.cs'),/HasCurrentSiteAsync/);
    assert.doesNotMatch(s,/MultipleSites_SingleBot_AllReturned/);
});
check('GitHub is never asked to run anything', () => {
    assert.match(read('.uai/taboo.uai'),/Never ask GitHub to run anything/);
    for (const p of ['.github/workflows','.github/actions','.github/dependabot.yml','.github/dependabot.yaml']) assert.ok(!exists(p),p+' asks GitHub to run something. Delete it.');
});
console.log(`Visual Studio workflow source validation: ${count}/${count} passed (not IDE execution)`);
