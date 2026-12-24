<# Builds, tests and optionally deploys Carcinus.org. Any failed step stops the run, so a failing build is never deployed. #>
param(
    [switch]$Deploy,
    [string]$Target = 'E:\Sites\Carcinus.org\Carcinus.org'
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $repo 'src\Carcinus.VisualStudio.slnx'
$output = Join-Path $repo 'artifacts\publish'

function Invoke-Step([string]$Name, [scriptblock]$Work) {
    Write-Host "== $Name" -ForegroundColor Cyan
    $global:LASTEXITCODE = 0
    & $Work
    if ($LASTEXITCODE -ne 0) { throw "$Name failed with exit code $LASTEXITCODE." }
}

Invoke-Step 'Source checks' { node (Join-Path $repo 'tests\run-source-checks.js') }
Invoke-Step 'Restore' { dotnet restore $solution }
Invoke-Step 'Build' { dotnet build $solution -c Release --no-restore }
Invoke-Step 'Test' { dotnet test $solution -c Release --no-build }
Invoke-Step 'Publish' {
    if (Test-Path $output) { Remove-Item $output -Recurse -Force }
    dotnet publish (Join-Path $repo 'src\Carcinus.Web\Carcinus.Web.csproj') -c Release -o $output
}
if (-not $Deploy) { Write-Host "Ready in $output. Nothing was deployed." -ForegroundColor Green; exit 0 }

Invoke-Step 'Stop IIS' { iisreset /stop }
try {
    # robocopy uses exit codes below 8 for success.
    robocopy $output $Target /E /NJH /NJS /NFL /NDL /R:3 /W:2 /XF appsettings*.json web.config
    if ($LASTEXITCODE -ge 8) { throw "Copy failed with exit code $LASTEXITCODE." }
}
finally { iisreset /start }
[xml]$props = Get-Content (Join-Path $repo 'src\Directory.Build.props')
$version = [string]$props.SelectSingleNode('//CarcinusSiteVersion').InnerText
Start-Sleep -Seconds 10
& (Join-Path $PSScriptRoot 'healthcheck.ps1') -ExpectedVersion $version
if ($LASTEXITCODE -ne 0) { throw 'Deployed, but the health check failed.' }
Write-Host "Carcinus.org $version is live and healthy." -ForegroundColor Green
