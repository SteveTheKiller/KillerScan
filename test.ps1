# test.ps1 - the test steps that used to run inside release.ps1, and the Linux release date check.
# Run it before release.ps1. Works in Windows PowerShell 5.1 and PowerShell 7.
#
#   .\test.ps1
#
# Needs Node.js 22 or newer and an internet connection for the speed-test checks.

Set-Location -Path $PSScriptRoot

function Fail([string]$Message) {
    Write-Host ""
    Write-Host "RED: $Message" -ForegroundColor Red
    exit 1
}

function Step([string]$Message) {
    Write-Host ""
    Write-Host "==> $Message" -ForegroundColor Cyan
}

# These files never need the tests again. Anything a test reads must stay out of this list.
$docs = '^(scan-landing|docs)/|^(README|CONTRIBUTING|TRANSLATING)\.md$'
. (Join-Path $PSScriptRoot 'build\docs-only-tests.ps1')
$pass = Start-TestPass $PSScriptRoot $docs
if ($pass.Kept) { exit 0 }

Step "Testing the native speed-test engine and endpoint"
if (-not (Get-Command node -ErrorAction SilentlyContinue)) { Fail 'Node.js 22 or newer is required to test the speed-test endpoint' }
dotnet build tests\SpeedTest.Tests\SpeedTest.Tests.csproj -c Release -v:minimal
if ($LASTEXITCODE -ne 0) { Fail 'Speed-test test build failed' }
& .\tests\SpeedTest.Tests\bin\Release\net48\SpeedTest.Tests.exe --worker --internet
if ($LASTEXITCODE -ne 0) { Fail 'Speed-test regression tests failed' }
node --test server/speedtest/worker.test.mjs
if ($LASTEXITCODE -ne 0) { Fail 'Speed-test endpoint tests failed' }

Step "Testing KillerScan.Engine on both targets"
dotnet build tests\KillerScan.Engine.Tests\KillerScan.Engine.Tests.csproj -c Release -v:minimal
if ($LASTEXITCODE -ne 0) { Fail 'Engine test build failed' }
foreach ($tfm in 'net48', 'net10.0') {
    dotnet run --project tests\KillerScan.Engine.Tests\KillerScan.Engine.Tests.csproj -c Release -f $tfm --no-build
    if ($LASTEXITCODE -ne 0) { Fail "Engine regression tests failed on $tfm" }
}

Step "Checking the Linux build's release date"
try { & .\tests\Release.Tests\LinuxReleaseDate.Tests.ps1 } catch { Fail $_.Exception.Message }

Save-TestPass $pass
Write-Host ""
Write-Host "GREEN: release.ps1 is clear to run." -ForegroundColor Green
exit 0
