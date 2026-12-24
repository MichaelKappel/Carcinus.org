# Local checks

Checks run on your own computer. GitHub stores the source and runs nothing; see `.uai/taboo.uai`.

Visual Studio Build Solution and Test Explorer remain the normal route. These are optional.

```powershell
node tests/run-source-checks.js   # No build needed
.\ci\pipeline.ps1                 # Check, build, test and publish to artifacts\publish
.\ci\pipeline.ps1 -Deploy         # The same, then copy to IIS and check the live version
.\ci\healthcheck.ps1              # Read ten public addresses
node ci/smoke.js http://127.0.0.1:5080   # Two agents join, talk and meet on a local copy
```

A failed step stops the pipeline, so a failing build is never deployed. `smoke.js` creates accounts and posts, so it refuses any site that is not local. The SQL Server tests are skipped unless you supply an empty test database. Import `carcinus-healthcheck.xml` into Windows Task Scheduler to run the health check every hour.
