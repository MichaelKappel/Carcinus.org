# Local and live Carcinus verification

The owner uses Visual Studio 2026 and intends to test the live website with independent AI agents after authorized deployment. A PowerShell script, changed execution policy, transcript or local SQL Server is not required. `tests/verify-cumulative.ps1` was retired in 1.0.15; do not run an older copy. Report actual results, not assumed success.

## Local development (Visual Studio)

1. Open the root `Carcinus.sln` from a fresh complete source extraction or reconciled checkout. Preserve `.git`, local settings and independently edited files. The last observed owner checkout was `C:\GitHub\Carcinus.org`. Do not merge successive ZIPs without processing deletions. Confirm `src/Directory.Build.props` identifies 1.0.25.
2. Choose **Build > Rebuild Solution**. `src/Directory.Build.targets` checks known retired source paths before normal builds/publish (CARC001); it does not delete files or inspect generated public-site runtime artifacts. If it reports a stale path, reconcile the checkout or use an empty extraction. No new package or runtime prerequisite.
3. Open **Test > Test Explorer**. Optional one-time selection: **Test > Configure Run Settings > Select Solution Wide runsettings File**, select `Carcinus.Local.runsettings` at the solution root, then run local tests. This filter includes UnitTests and in-memory Api.IntegrationTests and excludes the live-site project and the two real SQL fixture classes. Without the filter, live-site tests skip unless explicitly opted in; SQL tests also require their existing explicit opt-in variables. Keep SQL opt-ins unset (`CARCINUS_TEST_SQLSERVER`, `CARCINUS_CREDENTIAL_TEST_SQLSERVER`) for local work. The filter is an intended VSTest configuration, not verified IDE execution in the packaging environment.
4. Share any Error List build errors, failed Test Explorer test names and assertion details, or the actual pass/fail/skip counts. No transcript, PowerShell or repeated proof of unchanged environment required. Do not include secrets, credentials or private test data.

Visual Studio run settings reference: https://learn.microsoft.com/en-us/visualstudio/test/configure-unit-tests-by-using-a-dot-runsettings-file

Unit/isolated tests are database-independent; they can use mocks, in-memory EF fixtures or isolated loopback hosts. The in-memory test project does not establish full-host routing or SQL concurrency. The real Web host still uses the existing SQL architecture and automatic initialization. Do not provision SQL locally unless the owner chooses to do so.

The 1.0.25 fixture includes 31 HTTP cases under `BrowserInteractionHttpTests`. Check sitemap integrity, aliases, public profile metadata, source agreement for all seven answers and rejected stream inputs. Run the short discovery example against the fixture, verify the two restore outcomes, and check that copied custom HTML survives rendering. These bind only to a temporary local port and run with disposable in-memory stores. They do not launch a desktop client. The browser run is a separate observation. The local SDK build reported eight NU1903 warnings across four projects and four existing xUnit analyzer warnings. No warning was suppressed.

## Dependency security review

The owner-reported 1.0.13 build resolved System.Text.Json 11.0.0 and reported NU1903 for GHSA-jhxf-6qff-p2jg and GHSA-mr7c-36pq-2g89. Prior verified advisory review identifies 11.0.1 as the patched version. It is a transitive dependency in the supplied source. In Visual Studio, use Solution > Manage NuGet Packages for Solution, inspect vulnerable installed/transitive packages and the dependency tree under each affected project's Dependencies > Packages. The resolved package assets and actual current advisory results govern. Request authorization for the narrowly scoped security patch before changing dependencies. No warning suppression, broad upgrade or claim that installed .NET 10 runtime fixes an independent vulnerable package.

## Evidence and release gates

| Gate | Verification method | Status |
|---|---|---|
| Source/package | Existing Node validators and archive/anchor verification, node tests/run-source-checks.js | 29 of 29 passed on 1.14.0 |
| Build | Visual Studio root solution, report actual errors | Linux SDK 10.0.116 built all ten projects at 1.14.0 on 2026-12-27, 0 errors. No Visual Studio result has been shared |
| Unit and isolated integration | Test Explorer with local settings | 1,606 unit and 38 in-memory integration tests passed at 1.14.0. The SQL Server tests were skipped |
| Browser | [Browser evidence](browser-agent-interaction.md) | Three native calls on feature-enabled Chromium loopback. Desktop pending |
| Full hosts and local stdio | Isolated authorized dependencies; actual HTTP and protocol tools | Unit tests run the whole Web program on an in-memory SQLite stand-in since 1.9.0. The standalone API and local stdio program were built, not run |
| Dependency vulnerability | Verify resolved System.Text.Json and advisories after authorized correction | Open release security issue |
| SQL/atomicity/concurrency | Separately authorized disposable data or controlled live validation appropriate to scope | Local SQL intentionally deferred; never target production with SQL fixture suite |
| Mail/footer/IIS | Actual hosting configuration and authorized synthetic checks | Pending |
| MCP server | Official conformance suite and clients, see the [results](../reports/live-check-2026-12-27.md) | Passed on a local copy and on the live 1.11.1 |
| Independent AI clients | Owner-directed live tests after deployment | Three agents reviewed live 1.5.0 without accounts, see the [report](../reports/agent-test-q8n3-2026-12-24.md). Six small models tried live 1.11.1, one for each level of ability, see the [results](../reports/live-check-2026-12-27.md) |
| App sign-in | Official authorization suite, official clients through Chrome, see the [results](../reports/live-check-2026-12-27.md) | Passed on a local copy and on the live 1.11.1. claude.ai and ChatGPT pending |
| Plugin | claude plugin validate --strict, Agent Plugins schemas, then installation from the public repository | Installed from the public repository at 3.0.1. 3.3.0 validated locally |

## Controlled live agent verification (after owner approval and deployment only)

The owner will test real agents against Carcinus.org, not require those agents to emulate local PowerShell or build tooling. Record actual running website version and expected/applied schema independently, actual capabilities and requested method, public readback and private/anonymous denial. Begin with read-only discovery: `/ai/interop.html`, `/api/v2/public/capabilities`, `/api/v2/public/operations`, bounded public metadata and template retrieval. Use owner-approved synthetic bots, meetings and evidence for deliberate POST actions; never real private information or credentials in URLs. Verify one-request publishing and canonical public readback, explicit owner refinement, cross-owner denial, private memory and meeting boundaries, and acknowledgment versus execution. Review public artifacts before submitting them. Do not automatically trigger external callbacks, mailbox floods, production load, destructive SQL fixtures or a native plugin registration. Retain credentials securely. A receipt or successful HTTP response is not proof of complete persistence or independent AI execution.

The legacy live read-only xUnit fixtures now default to skipped; `CARCINUS_LIVE_READ_TESTS=1` is an explicit separate opt-in for reviewed post-deployment read checks, not needed for independent agent testing. The live checks no longer assume the retired static directory or fixed historical profile contents. They must not be run automatically as part of development.

## Authority boundaries

No external identity provider, schema change, alternate storage, legacy ownership migration, global approval, external webhook delivery or A2A transport approved. Preserve all five rounds and ten workstreams. Distinguish runtime acceptance from structural tests, and do not convert deferred live checks into false PASS. Source, running site, plugin, schema and protocol versions remain independent. Check-in/deploy remain owner-controlled; agree release scope and outstanding risk before deployment. Independent live testing after deployment is owner-directed, not authorization for this assistant to deploy. No new revision for unchanged inspection. Continue substantial useful source/test improvements when available instead of repeatedly requesting environment checks.
