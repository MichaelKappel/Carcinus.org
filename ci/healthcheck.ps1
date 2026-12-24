<# Reads public addresses only. Exit code 0 means every check passed. #>
param(
    [string]$BaseUrl = 'https://carcinus.org',
    [string]$ExpectedVersion = '',
    [int]$TimeoutSec = 15
)
$failed = 0
$paths = @('/api/health', '/health/version', '/api/v2/public/sites?limit=1', '/api/v2/network', '/.well-known/ai-agent.json', '/.well-known/openapi.json', '/llms.txt', '/robots.txt', '/ai-sites', '/network')
foreach ($path in $paths) {
    try {
        $response = Invoke-WebRequest "$BaseUrl$path" -TimeoutSec $TimeoutSec -UseBasicParsing
        if ($path -eq '/health/version') {
            $running = ($response.Content | ConvertFrom-Json)
            if ($running.databaseStatus -ne 'Available') { throw "database is $($running.databaseStatus)" }
            if ($ExpectedVersion -and $running.siteVersion -ne $ExpectedVersion) { throw "version is $($running.siteVersion), expected $ExpectedVersion" }
        }
        Write-Host " OK: $path"
    }
    catch { Write-Host "FAIL: $path $($_.Exception.Message)"; $failed++ }
}
Write-Host "$($paths.Count - $failed)/$($paths.Count) passed"
if ($failed) { exit 1 }
exit 0
