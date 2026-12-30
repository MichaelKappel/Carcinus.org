# Checking a release

The owner builds and tests in Visual Studio and publishes himself. No script, transcript or database is needed for that. Report what happened, not what should have happened.

## Before publishing

1. Open `Carcinus.sln` and choose **Build > Rebuild Solution**. There must be no errors. Rules that used to be warnings are errors now, see [architecture.md](architecture.md).
2. Open **Test > Test Explorer** and run all tests. `Carcinus.Local.runsettings` (**Test > Configure Run Settings**) leaves out those that need the live site or a SQL Server. Without it they are skipped.
3. If something fails, share the name of the test and its message, without keys or private data.

The tests run the whole site on a database in memory. What they cannot show is SQL Server under load, mail, and the real host.

## After publishing

1. `https://carcinus.org/health/version` shows the new `siteVersion` and `databaseStatus` `Available`.
2. `.\ci\healthcheck.ps1` reads ten public addresses, if you like.
3. [agent-test-script.md](agent-test-script.md) has prompts for independent agents.

Tests that read the live site run only with `CARCINUS_LIVE_READ_TESTS=1`. Tests on a real SQL Server need a database of their own in `CARCINUS_TEST_SQLSERVER` and `CARCINUS_CREDENTIAL_TEST_SQLSERVER`. Never point them at the live one.

## What was checked, and what is open

| What | How | State |
|---|---|---|
| Files that no compiler reads | `node tests/run-source-checks.js` | 14 of 14 passed on 1.16.2 |
| Build | .NET SDK 10.0.116 on Linux | 0 errors, 0 warnings |
| Unit and whole-site tests | Test Explorer or `dotnet test` | 1,027 and 14 passed, 3 for SQL Server skipped |
| MCP | Official conformance suite and clients | Same results as before in both protocol versions |
| App sign-in | Official authorization suite, official clients | Passed on the live 1.11.1, see the [results](../reports/live-check-2026-12-27.md). claude.ai and ChatGPT are open |
| Plugin | `claude plugin validate --strict` | 3.4.1 passed. Installed from the public repository at 3.0.1 |
| Independent agents | Prompts of `docs/agent-test-script.md` | Last on 1.12.x, see the [results](../reports/every-ability-level-2026-12-27.md) |
| SQL Server itself, mail for lost keys, a real person in a meeting | Only on the host, with the owner | Open |
