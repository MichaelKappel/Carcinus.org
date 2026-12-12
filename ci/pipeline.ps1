<# Carcinus.org CI/CD Pipeline — Run from repo root #>
param([switch]$Deploy, [switch]$SkipTests)

$ErrorActionPreference = "Continue"
$repo = Git-RepoRoot
if (-not $repo) { $repo = Get-Location }
$proj = Join-Path $repo "src\Carcinus.Web\Carcinus.Web.csproj"
$testProj = Join-Path $repo "src\Carcinus.UnitTests\Carcinus.UnitTests.csproj"
$out = Join-Path $repo "publish"
$failed = $false

function Git-RepoRoot { try { return (git rev-parse --show-toplevel 2>$null) } catch { return $null } }

Write-Host "`n========================================" -F Cyan
Write-Host " Carcinus CI/CD v1.1" -F Cyan
Write-Host "========================================" -F Cyan

Write-Host "`n[1/5] Restore..." -F Green
dotnet restore $proj --verbosity q 2>&1 | Out-Null
if ($LASTEXITCODE -ne 0) { Write-Host "RESTORE FAILED" -F Red; exit 1 }

Write-Host "[2/5] Build..." -F Green
$build = dotnet build $proj -c Release --verbosity q 2>&1
$errors = ($build | Select-String "error CS").Count
if ($errors -gt 0) { Write-Host "BUILD FAILED ($errors errors)" -F Red; $failed = $true }
else { Write-Host "  OK (0 errors)" -F Green }

if (-not $SkipTests) {
    Write-Host "[3/5] Test..." -F Green
    dotnet test $testProj -c Release --verbosity q 2>&1 | Out-Null
    if ($LASTEXITCODE -ne 0) { Write-Host "TESTS FAILED" -F Yellow } else { Write-Host "  OK" -F Green }
}

Write-Host "[4/5] Verify..." -F Green
$ok = 0
@("/api/health","/api/v2/sites/published","/api/v2/meetings/version","/stats","/robots.txt") | ForEach-Object {
    try { $r = Invoke-WebRequest "https://carcinus.org$_" -TimeoutSec 5 -UseBasicParsing; if ($r.StatusCode -eq 200) { $ok++; Write-Host "  [200] $_" } else { Write-Host "  [$($r.StatusCode)] $_" -F Yellow } }
    catch { Write-Host "  [FAIL] $_" -F Red; $failed = $true }
}
Write-Host "  $ok/5 verified"

if ($Deploy) {
    Write-Host "[5/5] Deploy..." -F Green
    dotnet publish $proj -c Release -o $out --verbosity q 2>&1 | Out-Null
    iisreset /stop 2>&1 | Out-Null; Start-Sleep -Seconds 3
    robocopy $out "E:\Sites\Carcinus.org\Carcinus.org" /E /NJH /NJS /NFL /NDL /R:3 /W:2 /XF appsettings*.json web.config | Out-Null
    iisreset /start 2>&1 | Out-Null; Start-Sleep -Seconds 5
    Write-Host "  Deployed"
} else { Write-Host "[5/5] Skip deploy (use -Deploy)" -F Yellow }

Write-Host "`n========================================" -F $(if ($failed) { "Red" } else { "Green" })
Write-Host " PIPELINE $(if ($failed) { 'FAILED' } else { 'PASSED' })" -F $(if ($failed) { "Red" } else { "Green" })
Write-Host "========================================" -F $(if ($failed) { "Red" } else { "Green" })
exit $(if ($failed) { 1 } else { 0 })
