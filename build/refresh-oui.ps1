# refresh-oui.ps1 - refreshes the MAC vendor list a KillerScan release ships.
#
#   .\build\refresh-oui.ps1
#
# Run it once per release, before the final test.ps1, so the list that ships is the one that was tested.
# It commits Resources\oui.txt and its changelog line on this PC and pushes nothing. Running it again
# after test.ps1 means the tests have to run again, because the app embeds the list.
# build\update-oui.ps1 does the download and never replaces the list with a shorter one.

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
Set-Location -Path $repo

function Fail([string]$Message) {
    Write-Host "ERROR: $Message" -ForegroundColor Red
    exit 1
}

# The vendor count in the changelog reads the same whatever region this PC uses; -f would follow
# its culture.
function Format-Invariant([string]$Format) {
    return [string]::Format([System.Globalization.CultureInfo]::InvariantCulture, $Format, [object[]]$args)
}

function Get-OuiChangelogText {
    param(
        [Parameter(Mandatory)][string]$Text,
        [Parameter(Mandatory)][string]$ReleaseVersion,
        [Parameter(Mandatory)][int]$EntryCount
    )

    $entry = Format-Invariant '- Refreshed the bundled MAC vendor database to {0:N0} assignments.' $EntryCount
    $nl = if ($Text.Contains("`r`n")) { "`r`n" } else { "`n" }
    $sectionPattern = '(?ms)(^## \[' + [regex]::Escape($ReleaseVersion) + '\][^\r\n]*\r?\n)(.*?)(?=^## \[|\z)'
    $sectionMatch = [regex]::Match($Text, $sectionPattern)
    if (-not $sectionMatch.Success) { Fail "CHANGELOG.md has no [$ReleaseVersion] section" }

    $body = $sectionMatch.Groups[2].Value
    $existingPattern = '(?m)^- Refreshed the bundled MAC vendor database[^\r\n]*$'
    if ($body -match $existingPattern) {
        $newBody = [regex]::Replace($body, $existingPattern, $entry, 1)
    } elseif ($body -match '(?m)^### Changed\r?$') {
        $newBody = [regex]::Replace($body, '(?m)^(### Changed\r?\n)', ('$1' + $entry + $nl), 1)
    } elseif ($body -match '(?m)^### Added\r?$') {
        $newBody = [regex]::Replace($body, '(?m)^### Added\r?$', ("### Changed$nl" + $entry + "$nl$nl### Added"), 1)
    } else {
        $newBody = $body.TrimEnd() + "$nl$nl### Changed$nl$entry$nl$nl"
    }

    return $Text.Substring(0, $sectionMatch.Groups[2].Index) + $newBody +
           $Text.Substring($sectionMatch.Groups[2].Index + $sectionMatch.Groups[2].Length)
}

$csproj = [System.IO.File]::ReadAllText((Join-Path $repo 'KillerScan.csproj'))
if ($csproj -notmatch '<Version>([0-9]+\.[0-9]+\.[0-9]+)</Version>') { Fail 'No <Version>x.y.z</Version> found in KillerScan.csproj' }
$Version = $Matches[1]
$Tag = "v$Version"

$released = git tag --list $Tag
if ($LASTEXITCODE -ne 0) { Fail 'Could not read the tags.' }
if ($released) { Fail "$Tag is already released. Open the next version first." }

# Both files are committed whole, so unfinished changes in them would go into this commit.
$unfinished = git status --porcelain -- Resources/oui.txt CHANGELOG.md
if ($LASTEXITCODE -ne 0) { Fail 'Could not read the working tree.' }
if ($unfinished) { Fail "Commit these first, because this commits both files whole:`n$($unfinished -join "`n")" }

$ouiPath = Join-Path $repo 'Resources\oui.txt'
$changelogPath = Join-Path $repo 'CHANGELOG.md'
$download = Join-Path ([System.IO.Path]::GetTempPath()) "KillerScan-$Version-oui-$PID.txt"
try {
    try { $result = & (Join-Path $PSScriptRoot 'update-oui.ps1') -OutputPath $download -BaselinePath $ouiPath -PassThru }
    catch { Fail "The vendor list was not refreshed: $($_.Exception.Message)" }
    if (-not $result) { Fail 'The vendor list was not refreshed.' }
    if (-not $result.Updated) {
        Write-Host 'The download was shorter than the list KillerScan already has, so nothing changed.' -ForegroundColor Yellow
        exit 0
    }

    $count = [int]$result.EntryCount
    $changelog = Get-OuiChangelogText -Text ([System.IO.File]::ReadAllText($changelogPath)) -ReleaseVersion $Version -EntryCount $count
    Copy-Item -LiteralPath $download -Destination $ouiPath -Force
    [System.IO.File]::WriteAllText($changelogPath, $changelog)
} finally {
    if (Test-Path -LiteralPath $download) { Remove-Item -LiteralPath $download -Force }
}

$changed = git status --porcelain -- Resources/oui.txt CHANGELOG.md
if ($LASTEXITCODE -ne 0) { Fail 'Could not read the working tree.' }
if (-not $changed) {
    Write-Host (Format-Invariant 'The list and the changelog already record {0:N0} assignments.' $count)
    exit 0
}
git commit --only Resources/oui.txt CHANGELOG.md -m "v${Version} - chore: refresh OUI vendor database" --quiet
if ($LASTEXITCODE -ne 0) { Fail 'The refreshed vendor list could not be committed.' }
Write-Host (Format-Invariant 'Committed {0:N0} assignments for v{1} on this PC. Nothing was pushed.' $count $Version) -ForegroundColor Green
exit 0
