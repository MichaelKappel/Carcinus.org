param([string]$ProjectRoot = (Join-Path $PSScriptRoot ".."), [string]$ExpectedVersion = "1.0.14")
$ErrorActionPreference = "Stop"
$root = (Resolve-Path $ProjectRoot).Path
Push-Location $root
try {
    if (!(Test-Path "Carcinus.sln") -or !(Test-Path "src/Directory.Build.props")) { throw "Expected root solution and version props are missing." }
    [xml]$props = Get-Content "src/Directory.Build.props" -Raw
    $actual = $props.Project.PropertyGroup.CarcinusSiteVersion
    if ($actual -ne $ExpectedVersion) { throw "Expected $ExpectedVersion, found $actual." }
    $retired = @('src/Carcinus.Web/Controllers/Api/V2/MeetingsController.cs','src/Carcinus.Web/Controllers/RelationshipController.cs','src/Carcinus.SiteFactory.Api/Controllers/RelationshipController.cs')
    foreach ($path in $retired) { if (Test-Path $path) { throw "Retired source present: $path. Extract full ZIP into a new empty directory; preserve local work." } }
    if (!(Get-Command dotnet -ErrorAction SilentlyContinue)) { throw "dotnet SDK unavailable." }
    if ($env:CARCINUS_TEST_SQLSERVER -or $env:CARCINUS_CREDENTIAL_TEST_SQLSERVER) { throw "SQL test opt-ins must be unset for this database-independent suite." }
    function Invoke-CheckedDotnet { param([string[]]$Arguments)
        & dotnet @Arguments
        if ($LASTEXITCODE -ne 0) { throw "dotnet $($Arguments[0]) failed (exit $LASTEXITCODE)." }
    }
    Write-Host "Carcinus $actual — source root $root"
    Invoke-CheckedDotnet -Arguments @('--info')
    Invoke-CheckedDotnet -Arguments @('restore','Carcinus.sln')
    Invoke-CheckedDotnet -Arguments @('build','Carcinus.sln','--no-restore')
    $filter = 'FullyQualifiedName~PublicReadTests|FullyQualifiedName~RoundAPublicPublishingTests|FullyQualifiedName~RoundBIdentityPublishingTests|FullyQualifiedName~MeetingsControllerTests|FullyQualifiedName~RoundDGovernedEvidenceTests|FullyQualifiedName~ResetBotToken|FullyQualifiedName~BotRecovery|FullyQualifiedName~FooterStatisticsTests|FullyQualifiedName~RoundECapabilityAdoptionTests|FullyQualifiedName~AgentReportControllerTests|FullyQualifiedName~AuditMiddlewareTests|FullyQualifiedName~CarcinusClientTests|FullyQualifiedName~CreateSiteHandlerTests'
    Invoke-CheckedDotnet -Arguments @('test','src/Carcinus.UnitTests/Carcinus.UnitTests.csproj','--no-build','--no-restore','--filter',$filter,'--logger','console;verbosity=normal')
    Write-Host "Focused local verification complete. Full hosts, SQL, mail, IIS, actual stdio/MCP and independent clients are separate gates."
} finally { Pop-Location }
