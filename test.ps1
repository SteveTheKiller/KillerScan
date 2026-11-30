# test.ps1 - the test steps that used to run inside release.ps1, and nothing else.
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

Step "Testing the native speed-test engine and endpoint"
if (-not (Get-Command node -ErrorAction SilentlyContinue)) { Fail 'Node.js 22 or newer is required to test the speed-test endpoint' }
dotnet build tests\SpeedTest.Tests\SpeedTest.Tests.csproj -c Release -v:minimal
if ($LASTEXITCODE -ne 0) { Fail 'Speed-test test build failed' }
& .\tests\SpeedTest.Tests\bin\Release\net48\SpeedTest.Tests.exe --worker --internet
if ($LASTEXITCODE -ne 0) { Fail 'Speed-test regression tests failed' }
node --test server/speedtest/worker.test.mjs
if ($LASTEXITCODE -ne 0) { Fail 'Speed-test endpoint tests failed' }

# The real app's window suites start KillerScan through its own startup with --demo, so they run on a
# private desktop: nothing opens on the screen while they work (tests\Invoke-HiddenDesktop.ps1).
Step "Testing the real app's windows on a hidden desktop"
$suiteExe = Join-Path $PSScriptRoot 'tests\SpeedTest.Tests\bin\Release\net48\SpeedTest.Tests.exe'
$windowSuites = @(
    @{ Switch = '--title-tabs'; Seconds = 360; Name = 'Title bar tabs' },
    @{ Switch = '--trash-polka-surfaces'; Seconds = 360; Name = 'Trash Polka surfaces' },
    @{ Switch = '--release-ui'; Seconds = 600; Name = 'Release UI' },
    @{ Switch = '--scan-options-ui'; Seconds = 600; Name = 'Scan settings' },
    @{ Switch = '--topology'; Seconds = 1200; Name = 'Topology' }
)
foreach ($suite in $windowSuites) {
    Write-Host "--- $($suite.Name)"
    & (Join-Path $PSScriptRoot 'tests\Invoke-HiddenDesktop.ps1') -Exe $suiteExe -Arguments "$($suite.Switch) --demo" -TimeoutSeconds $suite.Seconds
    if ($LASTEXITCODE -ne 0) { Fail "$($suite.Name) window tests failed" }
}

Step "Testing KillerScan.Engine on both targets"
dotnet build tests\KillerScan.Engine.Tests\KillerScan.Engine.Tests.csproj -c Release -v:minimal
if ($LASTEXITCODE -ne 0) { Fail 'Engine test build failed' }
foreach ($tfm in 'net48', 'net10.0') {
    dotnet run --project tests\KillerScan.Engine.Tests\KillerScan.Engine.Tests.csproj -c Release -f $tfm --no-build
    if ($LASTEXITCODE -ne 0) { Fail "Engine regression tests failed on $tfm" }
}

Write-Host ""
Write-Host "GREEN: release.ps1 is clear to run." -ForegroundColor Green
exit 0
