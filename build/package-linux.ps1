# package-linux.ps1 - builds KillerScan's Linux package in WSL and checks it.
# release.ps1 calls it; run it alone to try the Linux step without a release.
#
#   .\build\package-linux.ps1 -Version 2.0.0 -OutputDir bin\Release\net48\publish
#
# It packs the committed tree (git archive HEAD) into a folder in the WSL home and builds there, so
# nothing is written into this checkout and the package is built from exactly what gets tagged.
# WSL needs the .NET 10 SDK, clang, binutils, python3 and dpkg-deb; build-deb.sh names them.
# The result is KillerScan-linux-amd64.deb. The name carries no version, so the landing page can link
# to releases/latest/download/KillerScan-linux-amd64.deb and never go stale.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$OutputDir
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$assetName = 'KillerScan-linux-amd64.deb'

function Fail([string]$Message) { throw "Linux package: $Message" }

if (-not (Get-Command wsl -ErrorAction SilentlyContinue)) { Fail 'WSL is not installed.' }
$missing = wsl -e bash -lc 'for t in clang objdump python3 dpkg-deb; do command -v $t >/dev/null || echo $t; done; [ -x "$(command -v dotnet || echo ~/.dotnet/dotnet)" ] || echo dotnet' 2>$null
if ($LASTEXITCODE -ne 0) { Fail 'WSL did not start.' }
$missing = @($missing | Where-Object { $_ })
if ($missing.Count) { Fail "WSL is missing $($missing -join ', '). Install them in WSL first." }

$linuxProject = [System.IO.File]::ReadAllText((Join-Path $repo 'Linux\KillerScan.Linux.csproj'))
if ($linuxProject -notmatch '<Version>([0-9]+\.[0-9]+\.[0-9]+)</Version>') { Fail 'Linux\KillerScan.Linux.csproj has no <Version>.' }
if ($Matches[1] -ne $Version) { Fail "Linux\KillerScan.Linux.csproj says $($Matches[1]), but the release is $Version." }

$archive = Join-Path $env:TEMP "killerscan-$Version-linux-src.tar"
Push-Location $repo
try {
    git archive --format=tar -o $archive HEAD
    if ($LASTEXITCODE -ne 0) { Fail 'git archive failed.' }
} finally { Pop-Location }

$archiveWsl = (wsl -e wslpath -a ($archive -replace '\\', '/')).Trim()
$work = "~/killerscan-release-$Version"
$script = @"
set -euo pipefail
rm -rf $work && mkdir -p $work/src $work/out
tar -xf '$archiveWsl' -C $work/src
bash $work/src/Linux/Package/build-deb.sh $work/out < /dev/null
bash $work/src/Linux/Package/test-deb.sh $work/out/killerscan_${Version}_amd64.deb $Version < /dev/null
"@
# The steps run from a script file, not from stdin: piped into a WSL attached to the console, dotnet
# in build-deb.sh read the lines after it and the test step ran with half its arguments.
$scriptFile = Join-Path $env:TEMP "killerscan-$Version-linux-build.sh"
[System.IO.File]::WriteAllText($scriptFile, ($script -replace "`r", ''))
$scriptWsl = (wsl -e wslpath -a ($scriptFile -replace '\\', '/')).Trim()
try {
    Write-Host "Building the Linux package in WSL"
    wsl -e bash -l $scriptWsl
    if ($LASTEXITCODE -ne 0) { Fail 'build-deb.sh or test-deb.sh failed. Their output is above.' }

    $outWin = (wsl -e bash -lc "wslpath -w $work/out/killerscan_${Version}_amd64.deb").Trim()
    if (-not (Test-Path $outWin)) { Fail "the built package was not found at $outWin." }
    New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
    $target = Join-Path $OutputDir $assetName
    Copy-Item $outWin $target -Force
    if ((Get-FileHash $outWin).Hash -ne (Get-FileHash $target).Hash) { Fail 'the copied package does not match the built one.' }
    Write-Host "Linux package: $target ($('{0:N2} MB' -f ((Get-Item $target).Length / 1MB)))"
} finally {
    Remove-Item $archive, $scriptFile -Force -ErrorAction SilentlyContinue
    wsl -e bash -lc "rm -rf $work" 2>$null
}
