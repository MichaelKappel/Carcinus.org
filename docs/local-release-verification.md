# Cumulative Carcinus verification — 1.0.14

This is an owner-executed release acceptance workflow, not a deployment command. Current source and plugin package are uninstalled/unpublished. Local SQL is deliberately deferred. Use actual `C:\GitHub\Carcinus.org` checkout or another verified authorized root. Do not overwrite unrelated changes. Inspect full ZIP or applicable overlay and removals first.

```powershell
Set-Location 'C:\GitHub\Carcinus.org'
& .\tests\verify-cumulative.ps1 -ProjectRoot (Get-Location).Path -ExpectedVersion '1.0.14'
```

The script resolves the root, checks `Carcinus.sln` and numeric version, requires .NET, refuses both SQL opt-in variables, performs restore, build and a focused unit-test filter including the existing loopback MVC fixture. It stops at the first failure. Capture the console output (redact credentials, local private data and connection strings). Use .NET tooling that supports net10.0; do not retarget to another framework. Script was not executed in the packaging environment (PowerShell and SDK absent).

## Evidence matrix

| Gate | Expected verification | Current boundary |
|---|---|---|
| Source and package | All A–E validators, public read/recovery/memory, ZIP and plugin | See actual release validation JSON |
| Browser script | Synthetic DOM/fetch explicit action and failure | Node fixture, not real browser |
| Restore/build | Entire root solution, no restore after failed restore | Blocked SDK |
| C# regressions | PublicReadTests, RoundA/B/D/E, MeetingsControllerTests, recovery/footer and related isolated fixtures | Written; unexecuted |
| Host and security | Real Web/API routing, exact fields, 400/401/404/405/503, CSRF, no-store, sandbox, blocked GET/HEAD mutations, no raw secret disclosure | Requires actual isolated execution; fixtures not full hosts |
| Local stdio | Actual tools/list and tools/call with synthetic public projection and owner denials | Pending |
| Remote MCP | Exact three read tools, disabled default, explicit isolated loopback, Host/Origin/proxy denial, limits/cancellation and real protocol | Absent; do not configure plugin to it |
| SQL | Fresh separately authorized disposable tests: identity uniqueness/concurrent creation, membership, retries, evidence atomicity, footer/schema; never production | Owner deliberately defers SQL |
| Mail | Real authorized disposable mailbox challenge flow, atomic rotate/deny replay | Pending |
| IIS | Stale and alternate public static paths blocked; actual running version and footer | Pending, no deployment authorization |
| Independent clients | Separate text/GET/browser/HTTP/stdio clients, actual capability and denial/readback | Not performed |
| Native package | Manifest/skill validation distinct from installation, authorization and execution | Skills-only 1.0.1, no native installation claim |

## Decisions requiring separate authority

No identity provider/OAuth choice, new schema, historical owner migration, global memory ACL/approval, public webhook/A2A/task transport or richer authored script isolation authorized. Review bootstrap and evidence multi-context concurrency, legacy public flags, old records and restricted reports before any check-in. No production mutation or external callbacks. A 503 is not proof of rollback or an empty healthy result. Keep source, running website, expected schema, plugin and contract versions separate. 1.1.0 only after owner-approved scope and applicable gates. Check-in and deployment remain independently owner-controlled.

The owner reported a 1.0.12 compilation failure in the public template index stream call. 1.0.13 corrects the named argument. Rebuild before diagnosing the likely cascading missing Carcinus.Application reference assembly; do not manually copy the DLL. Exact compile/test acceptance remains pending.

## Clean extraction after the 1.0.13 build
The Windows log compiled retired controllers that do not exist in the handoff. Extract the complete 1.0.14 ZIP into a new empty folder, e.g. `C:\GitHub\Carcinus-1.0.14`, and retain the existing checkout and any local edits. Run `dotnet build Carcinus.sln` there. Do not copy old src/ or generated output into it. The verification script checks known retired controller paths but does not certify full parity.
The CLI and Razor errors are corrected in source; .NET tests remain pending. Before release, inspect `dotnet nuget why Carcinus.sln System.Text.Json` and `dotnet list Carcinus.sln package --vulnerable --include-transitive`. Both reported advisories list System.Text.Json 11.0.1 as patched. No dependency changes without authorization; do not suppress NU1903. Runtime 10.0.16 alone does not remediate an independently resolved vulnerable 11.0.0 package.
