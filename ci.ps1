<#
.SYNOPSIS Carcinus.org CI/CD Pipeline
.DESCRIPTION Build, test, verify, package — one command
#>
param([switch]$SkipTests, [switch]$SkipPackage)

$ErrorActionPreference = "Stop"
$proj = "$PSScriptRoot\src\Carcinus.Web\Carcinus.Web.csproj"
$testProj = "$PSScriptRoot\src\Carcinus.UnitTests\Carcinus.UnitTests.csproj"
$out = "$env:TEMP\opencode\carcinus-build\prod-final"
$logDir = "$env:TEMP\opencode\carcinus-build\logs"

New-Item -ItemType Directory -Path $out -Force | Out-Null
New-Item -ItemType Directory -Path $logDir -Force | Out-Null

Write-Host "`n=== CI BUILD ===" -F Cyan
$sw = [System.Diagnostics.Stopwatch]::StartNew()
dotnet restore "$PSScriptRoot\src\Carcinus.slnx" --verbosity q 2>&1 | Out-Null
$result = dotnet publish $proj -c Release -o $out --verbosity normal 2>&1
$result | Out-File "$logDir\build.log"
$sw.Stop()

$errors = ($result | Select-String "error CS").Count
$dll = Get-Item "$out\Carcinus.Web.dll" -ErrorAction SilentlyContinue
if (-not $dll) { Write-Host "BUILD FAILED ($($sw.ElapsedMilliseconds)ms)" -F Red; exit 1 }
Write-Host "Build: $([math]::Round($dll.Length/1024)) KB, $errors errors, $($sw.ElapsedMilliseconds)ms" -F Green

if (-not $SkipTests) {
    Write-Host "`n=== UNIT TESTS ===" -F Cyan
    $sw2 = [System.Diagnostics.Stopwatch]::StartNew()
    dotnet test $testProj --verbosity normal 2>&1 | Tee-Object -FilePath "$logDir\tests.log" | Select-String "Failed|Passed|Total tests"
    $sw2.Stop()
    if ($LASTEXITCODE -ne 0) { Write-Host "TESTS FAILED" -F Red } else { Write-Host "Tests passed ($($sw2.ElapsedMilliseconds)ms)" -F Green }
}

Write-Host "`n=== ROUTE VERIFICATION ===" -F Cyan
$routes = @(
    "/","/sites","/dashboard","/templates/","/start-here","/about-mike","/changelog",
    "/instructions","/api-reference","/docs","/docs/agents","/docs/cli","/starter-template",
    "/why-seo","/terms","/status","/site-map","/sitemap.xml","/robots.txt","/llms.txt",
    "/api/health","/api/v2/sites/published","/.well-known/ai-agent.json","/.well-known/openapi.json",
    "/public/carcinus/"
)
$routeOk = 0
foreach ($r in $routes) {
    try { $resp = Invoke-WebRequest "https://carcinus.org$r" -TimeoutSec 8 -UseBasicParsing
        Write-Host "  [$($resp.StatusCode)] $r"
        if ($resp.StatusCode -eq 200) { $routeOk++ }
    } catch { Write-Host "  [FAIL] $r" -F Red }
}
Write-Host "Routes: $routeOk/$($routes.Count) OK"

if (-not $SkipPackage) {
    Write-Host "`n=== PACKAGING ===" -F Cyan
    $zipPath = "$env:TEMP\carcinus-ci-$((Get-Date).ToString('yyyyMMdd-HHmmss')).zip"
    Compress-Archive -Path "$out\*" -DestinationPath $zipPath -Force
    $zipSize = [math]::Round((Get-Item $zipPath).Length/1MB, 1)
    Write-Host "Package: $zipPath ($zipSize MB)" -F Green
}

Write-Host "`n=== COMPLETE ===" -F Cyan
Write-Host "Build log: $logDir\build.log"
Write-Host "Test log: $logDir\tests.log"
Write-Host "Deploy: iisreset /stop; robocopy $out E:\Sites\Carcinus.org\Carcinus.org /E /NJH /NJS /NFL /NDL /XF appsettings*.json web.config; iisreset /start" -F Yellow
