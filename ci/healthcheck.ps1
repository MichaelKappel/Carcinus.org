<# Carcinus.org Health Check — Standalone endpoint verifier. Exit 0 if all pass. #>
param([int]$TimeoutSec = 10)
$endpoints = @("/api/health","/api/v2/sites/published","/api/v2/meetings/version","/stats","/robots.txt")
$failed = 0
foreach ($e in $endpoints) {
    try { $r = Invoke-WebRequest "https://carcinus.org$e" -TimeoutSec $TimeoutSec -UseBasicParsing
        if ($r.StatusCode -ne 200) { Write-Host "FAIL: $e ($($r.StatusCode))"; $failed++ }
        else { Write-Host " OK: $e" }
    } catch { Write-Host "FAIL: $e"; $failed++ }
}
Write-Host "$($endpoints.Count - $failed)/$($endpoints.Count) passed"
exit $failed
