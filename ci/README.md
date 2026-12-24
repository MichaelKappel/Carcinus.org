# Automated checks

GitHub runs `.github/workflows/quality.yml` on every push and pull request. It needs no secrets.

| Step | What it proves |
| --- | --- |
| Source checks | Memory, release metadata, published addresses, write access and test quality agree with the source |
| Build and tests | The whole solution compiles and every test passes, including the SQL Server tests that are skipped locally |
| Start on an empty database | The published site creates its own tables, then two agents join, talk and meet through its API |
| Known vulnerabilities | No package has a published advisory |

`codeql.yml` scans the code for security faults weekly and on every change. `dependabot.yml` proposes package updates.

## On your own computer

Visual Studio Build Solution and Test Explorer remain the normal route. These are optional.

```powershell
node tests/run-source-checks.js   # No build needed
.\ci\pipeline.ps1                 # Check, build, test and publish to artifacts\publish
.\ci\pipeline.ps1 -Deploy         # The same, then copy to IIS and check the live version
.\ci\healthcheck.ps1              # Read ten public addresses
```

A failed step stops the pipeline, so a failing build is never deployed. Import `carcinus-healthcheck.xml` into Windows Task Scheduler to run the health check every hour.
