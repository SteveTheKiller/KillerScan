[CmdletBinding()]
param()

# The MAC vendor list is refreshed by build\refresh-oui.ps1 before the final test run, so the list that
# ships is the one that was tested. This runs that script in a throwaway repository with its own origin
# and a stand-in for the download. Nothing here reaches the network or this checkout.
$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent

# release.ps1 must not change what was tested.
$tokens = $null
$errors = $null
$ast = [System.Management.Automation.Language.Parser]::ParseFile((Join-Path $repo 'release.ps1'), [ref]$tokens, [ref]$errors)
if ($errors.Count) { throw ($errors | Out-String) }
$refreshes = @($ast.FindAll({ param($node)
    $node -is [System.Management.Automation.Language.StringConstantExpressionAst] -and $node.Value -match '(update|refresh)-oui\.ps1$'
}, $true))
if ($refreshes.Count) { throw "release.ps1 refreshes the vendor list on line $($refreshes[0].Extent.StartLineNumber)." }
Write-Output 'PASS: release.ps1 leaves the vendor list alone.'

$folder = Join-Path ([System.IO.Path]::GetTempPath()) ('KillerScan-VendorRefresh-' + [guid]::NewGuid().ToString('N'))
$app = Join-Path $folder 'app'
$origin = Join-Path $folder 'origin.git'
$hostExe = (Get-Process -Id $PID).Path

function Invoke-Git {
    $output = & git.exe -C $app @args 2>&1
    if ($LASTEXITCODE -ne 0) { throw "git $($args -join ' ') failed: $output" }
    return $output
}
function Write-File([string]$Path, [string]$Text) { [System.IO.File]::WriteAllText((Join-Path $app $Path), $Text) }
function Read-File([string]$Path) { [System.IO.File]::ReadAllText((Join-Path $app $Path)) }
function Get-Head { [string](Invoke-Git rev-parse HEAD) }
function Get-CountLines { @([regex]::Matches((Read-File 'CHANGELOG.md'), '(?m)^- Refreshed the bundled MAC vendor database.*?\r?$') | ForEach-Object { $_.Value.Trim() }) }
function Assert([bool]$Condition, [string]$Failure) { if (-not $Condition) { throw $Failure } }
function Invoke-Refresh([string]$Download) {
    $env:KILLERSCAN_TEST_DOWNLOAD = $Download
    try { $script:output = & $hostExe -NoProfile -File (Join-Path $app 'build\refresh-oui.ps1') 2>&1 | Out-String }
    finally { $env:KILLERSCAN_TEST_DOWNLOAD = $null }
    return $LASTEXITCODE
}

try {
    foreach ($path in 'app\build', 'app\Resources', 'hooks') { $null = New-Item -ItemType Directory -Force -Path (Join-Path $folder $path) }
    & git.exe init --quiet --bare $origin
    & git.exe init --quiet --initial-branch=main $app
    foreach ($setting in @('user.name', 'Release Test'), @('user.email', 'release@example.test'), @('core.hooksPath', (Join-Path $folder 'hooks')), @('core.autocrlf', 'false'), @('commit.gpgsign', 'false')) {
        Invoke-Git config $setting[0] $setting[1] | Out-Null
    }
    Invoke-Git remote add origin $origin | Out-Null
    Copy-Item (Join-Path $repo 'build\refresh-oui.ps1') (Join-Path $app 'build')
    # Stands in for the download: writes the asked number of entries, comes up short, or fails.
    Write-File 'build\update-oui.ps1' @'
param([string]$OutputPath, [string]$BaselinePath, [switch]$PassThru)
if ($env:KILLERSCAN_TEST_DOWNLOAD -eq 'fail') { throw 'every source was blocked' }
if ($env:KILLERSCAN_TEST_DOWNLOAD -eq 'short') { return [pscustomobject]@{ EntryCount = 2; Updated = $false } }
$count = [int]$env:KILLERSCAN_TEST_DOWNLOAD
[System.IO.File]::WriteAllText($OutputPath, ((1..$count | ForEach-Object { "{0:X6}`tVendor $_" -f $_ }) -join "`n"))
[pscustomobject]@{ EntryCount = $count; Updated = $true }
'@
    Write-File 'KillerScan.csproj' '<Project><PropertyGroup><Version>9.9.9</Version></PropertyGroup></Project>'
    Write-File 'Resources\oui.txt' "000001`tVendor 1`n000002`tVendor 2"
    Write-File 'CHANGELOG.md' "# Changelog`n`n## [9.9.9] - Unreleased`n`n### Changed`n- Something.`n`n## [9.9.8] - 2026-01-01`n`n### Changed`n- Refreshed the bundled MAC vendor database to 2 assignments.`n"
    Invoke-Git add . | Out-Null
    Invoke-Git commit --quiet -m start | Out-Null
    Invoke-Git push --quiet origin main | Out-Null
    $pushed = Get-Head

    Assert ((Invoke-Refresh '1500') -eq 0) "A refresh failed: $output"
    Assert ([int](Invoke-Git rev-list --count "$pushed..HEAD") -eq 1) 'A refresh is one commit.'
    Assert ((@(Invoke-Git show --name-only --format= HEAD | Sort-Object) -join ' ') -eq 'CHANGELOG.md Resources/oui.txt') 'The commit holds only the list and the changelog.'
    Assert ([string](Invoke-Git log -1 --format=%s) -eq 'v9.9.9 - chore: refresh OUI vendor database') 'The commit message changed.'
    Assert (@((Read-File 'Resources\oui.txt') -split "`n").Count -eq 1500) 'The new list was not kept.'
    Assert ((Get-CountLines) -join '|' -eq '- Refreshed the bundled MAC vendor database to 1,500 assignments.|- Refreshed the bundled MAC vendor database to 2 assignments.') "The changelog reads: $((Get-CountLines) -join ' | ')"
    Assert ([string](& git.exe -C $origin rev-parse main) -eq $pushed) 'The refresh pushed.'
    Assert (-not (Invoke-Git status --porcelain)) 'The refresh left uncommitted files.'
    Write-Output 'PASS: a refresh is one local commit of the list and its changelog line.'

    $before = Get-Head
    Assert ((Invoke-Refresh '1500') -eq 0) "A second refresh failed: $output"
    Assert ((Get-Head) -eq $before) 'The same list was committed twice.'
    Write-Output 'PASS: the same list again changes nothing.'

    Write-File 'CHANGELOG.md' (Read-File 'CHANGELOG.md').Replace('## [9.9.9] - Unreleased', '## [9.9.9] - 2026-02-02')
    Invoke-Git commit --quiet -am dated | Out-Null
    Assert ((Invoke-Refresh '1600') -eq 0) "A refresh of a dated version failed: $output"
    Assert ((Get-CountLines)[0] -eq '- Refreshed the bundled MAC vendor database to 1,600 assignments.' -and (Get-CountLines).Count -eq 2) "The changelog reads: $((Get-CountLines) -join ' | ')"
    Write-Output 'PASS: a newer list replaces the line in a dated section.'

    $before = Get-Head
    $list = Read-File 'Resources\oui.txt'
    Assert ((Invoke-Refresh 'short') -eq 0) "A short download failed: $output"
    Assert ((Get-Head) -eq $before -and (Read-File 'Resources\oui.txt') -eq $list) 'A short download changed something.'
    Assert ((Invoke-Refresh 'fail') -ne 0) 'A failed download passed.'
    Assert ($output -match 'every source was blocked') "A failed download does not say why: $output"
    Assert ((Get-Head) -eq $before -and -not (Invoke-Git status --porcelain)) 'A failed download changed something.'
    Write-Output 'PASS: a short or failed download changes nothing.'

    Write-File 'CHANGELOG.md' ((Read-File 'CHANGELOG.md') + "- Someone's unfinished entry.`n")
    Assert ((Invoke-Refresh '1700') -ne 0) 'A refresh ran over unfinished changelog work.'
    Assert ((Get-Head) -eq $before -and (Read-File 'Resources\oui.txt') -eq $list) 'A refused refresh changed something.'
    Invoke-Git commit --quiet -am entry | Out-Null
    Invoke-Git tag v9.9.9 | Out-Null
    $before = Get-Head
    Assert ((Invoke-Refresh '1700') -ne 0) 'A released version took a new list.'
    Assert ((Get-Head) -eq $before -and -not (Invoke-Git status --porcelain)) 'A refused refresh changed something.'
    Write-Output 'PASS: unfinished changelog work and a released version are refused.'
} finally {
    if (Test-Path -LiteralPath $folder) { Remove-Item -LiteralPath $folder -Recurse -Force }
}
