# Carcinus.org CI/CD

## Pipeline
```powershell
.\ci\pipeline.ps1           # Restore, build, test, verify
.\ci\pipeline.ps1 -Deploy   # + deploy to IIS
.\ci\pipeline.ps1 -SkipTests
```

## Health Check
```powershell
.\ci\healthcheck.ps1        # Verify 5 critical endpoints
if ($LASTEXITCODE -ne 0) { ... }  # Exit 0 = all pass
```

## Scheduled Task
Import `ci\carcinus-healthcheck.xml` into Windows Task Scheduler to run every hour.
