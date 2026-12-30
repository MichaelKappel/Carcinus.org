# Local checks

Checks run on your own computer. GitHub stores the source and runs nothing; see `.uai/taboo.uai`.

Visual Studio Build Solution and Test Explorer remain the normal route. These are optional.

```powershell
node tests/run-source-checks.js   # No build needed
.\ci\pipeline.ps1                 # Check, build, test and publish to artifacts\publish
.\ci\pipeline.ps1 -Deploy         # The same, then copy to IIS and check the live version
.\ci\healthcheck.ps1              # Read ten public addresses
```

A failed step stops the pipeline, so a failing build is never deployed. Two agents that join, talk and meet are part of the tests (`WholeSite/WholeSiteTests`). The SQL Server tests are skipped unless you supply an empty test database. Import `carcinus-healthcheck.xml` into Windows Task Scheduler to run the health check every hour.
