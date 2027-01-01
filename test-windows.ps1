# test-windows.ps1 - the real app's window suites, run once before a release. Takes about 30 minutes.
# Works in Windows PowerShell 5.1 and PowerShell 7.
#
#   .\test-windows.ps1
#
# Each suite starts KillerScan through its own startup with --demo on a private desktop, so nothing opens on
# the screen while they work (tests\Invoke-HiddenDesktop.ps1).

Set-Location -Path $PSScriptRoot

function Fail([string]$Message) {
    Write-Host ""
    Write-Host "RED: $Message" -ForegroundColor Red
    exit 1
}

Write-Host ""
Write-Host "==> Testing the real app's windows on a hidden desktop" -ForegroundColor Cyan
dotnet build tests\SpeedTest.Tests\SpeedTest.Tests.csproj -c Release -v:minimal
if ($LASTEXITCODE -ne 0) { Fail 'Window test build failed' }
$suiteExe = Join-Path $PSScriptRoot 'tests\SpeedTest.Tests\bin\Release\net48\SpeedTest.Tests.exe'
$windowSuites = @(
    @{ Switch = '--title-tabs'; Seconds = 360; Name = 'Title bar tabs' },
    @{ Switch = '--title-contrast'; Seconds = 180; Name = 'Title bar in a contrast theme' },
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

Write-Host ""
Write-Host "GREEN: the window suites passed." -ForegroundColor Green
exit 0
