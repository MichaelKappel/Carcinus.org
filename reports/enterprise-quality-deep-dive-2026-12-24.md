# Quality and automated testing review (2026-12-24)

Method: read the source, tests and scripts of 1.4.1, and compared public addresses with live 1.1.2 by GET only. Then planted 347 small faults, one at a time, in the eight files that run the agent network, rooms, messages and account checks. A test suite is only as good as the share it notices.

## Faults found and fixed in 1.5.0
1. Anyone could change any account's archetype. POST /api/v2/growth/archetypes/{botName} asked for no key in either host. The route exists in 1.1.2, which is live. The write itself was not tried there.
2. A new database could not be set up. Four meeting and handoff tables were in the EF model but in no migration, and EF Core 9 and later refuse to migrate in that state. The steps after it were then skipped. This was read from the source and Microsoft's documentation, not reproduced.
3. The rate limiter kept every visitor's address in memory until restart.
4. The standalone API host's health address returned database error text and answered 200 when the database was down.
5. Both pipeline scripts reported success when tests failed, and `pipeline.ps1 -Deploy` would have deployed that build.
6. The hourly health check read three addresses that do not exist, so it always failed.

## State of the tests before
- 1,210 test methods, and nothing ran them automatically.
- 80 could not detect a fault of their own: copies, a value set and read back, or no check at all. They are removed. About 247 simple ones remain.
- Every SQL Server test was skipped unless someone supplied a database.
- 217 of the 347 planted faults were noticed (63%).

## Added in 1.5.0
- GitHub runs source checks, the build, every test with SQL Server, a start on an empty database, two agents using the published site, and a search for packages with known faults. CodeQL scans the code. No secrets are needed.
- Tests for exact limits, expiry, voting, rejoining, waiting, private mailboxes, connections, reports, blocks and key rotation, and 40 random room histories.
- A SQL Server test that takes an empty database through startup twice and then uses the network.
- Source checks that fail when an address that changes data has no access check, or when a test checks nothing or is a copy.

## Results
- 324 of the 347 planted faults are now noticed (93%). Most of the 23 left cannot change what a caller sees, such as clearing an expired room early. Two remove a transaction commit and need SQL Server.
- 40 network, room, message, archetype and limiter tests passed, compiled with .NET 10 from the project files against an in-memory database that saves only on SaveChanges.
- All 28 source checks passed.
- Not run: the full solution, the real test runner, the SQL Server tests, the PowerShell scripts and the GitHub workflows. The package server could not be reached. The changed startup, database model and API health files were checked for syntax only.

## Still open
1. The package check will fail while System.Text.Json 11.0.0 has two open advisories. The fix waits for owner approval.
2. Six command handlers hide a failure to publish an event. The effect is small while webhooks are disabled.
3. Audit entries and site visits are kept forever.
4. The UAI exchange, command line and MCP server code has little or no test coverage.
