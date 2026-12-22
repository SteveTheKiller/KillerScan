# release.ps1 - KillerScan release workflow
# Builds, signs (Certum via SimplySign, family convention), refreshes the landing page,
# tags, and publishes a GitHub release.
# Compatible with Windows PowerShell 5.1 and PowerShell 7.
#
# Usage:
#   .\release.ps1              # full release for the version in the csproj
#   .\release.ps1 -DryRun      # everything except the site push, tag push and gh release
#   .\release.ps1 -SkipSign    # unsigned dry run; never push, tag or publish
#
# Chocolatey is NOT pushed from here. .github/workflows/chocolatey-release.yml fires on
# "release: published", checks the exe against SHA256SUMS.txt and its signature, then packs and
# pushes; a second push from here would fail on the version it already published.
#
# winget is NOT submitted from here. .github/workflows/winget-release.yml fires on
# "release: published" and runs komac itself, so doing it here too would double-submit.
# KillerScan.Engine reaches NuGet the same way: .github/workflows/nuget-engine-release.yml
# packs and publishes it at this version when the release is published. Step 3 packs it here
# too, so a packaging error stops the release before anything is tagged.
#
# The site is NOT deployed from here either. killerscan.net is a manual Cloudflare Pages
# drop, so this script rewrites scan-landing/ with the real release facts and commits it;
# you drag the folder into Cloudflare when you are ready. Committing before the tag is what
# makes the tag match what the site claims.

[CmdletBinding()]
param(
    [switch]$DryRun,
    # SHA1 thumbprint of the code-signing cert (40 hex chars). Preferred over CertName.
    [string]$CertThumbprint = "",
    # Fallback: CN match in the Windows cert store, as in the other Killer release scripts.
    [string]$CertName = "Open Source Developer Stephen Riley",
    [switch]$SkipSign
)

$ErrorActionPreference = 'Stop'

# Unsigned builds always follow the dry-run path, including its no-write guards.
if ($SkipSign) {
    $DryRun = $true
}

Set-Location -Path $PSScriptRoot

function Fail([string]$Message) {
    Write-Host "ERROR: $Message" -ForegroundColor Red
    exit 1
}

function Step([string]$Message) {
    Write-Host ""
    Write-Host "==> $Message" -ForegroundColor Cyan
}

# Published numbers (the changelog's vendor count, the landing page's exe size) read the same
# whatever region the build machine uses; -f would follow the machine's culture.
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

# Landing-page find/replace that refuses to silently do nothing. If a page's markup changes,
# a plain -replace leaves the stale value behind and the release can still appear successful.
# Release facts use this helper so a stale site becomes a hard preflight failure instead.
function Edit-SiteFact {
    param(
        [Parameter(Mandatory)][AllowEmptyString()][string]$Text,
        [Parameter(Mandatory)][string]$Pattern,
        [Parameter(Mandatory)][AllowEmptyString()][string]$Replacement,
        [Parameter(Mandatory)][string]$What
    )
    if ($Text -notmatch $Pattern) {
        Fail "Landing page: could not find $What. The markup changed - update its pattern in release.ps1."
    }
    return ($Text -replace $Pattern, $Replacement)
}

# Resolve the repo's default branch instead of hardcoding it, so the same script works across
# the Killer family. origin/HEAD is the best hint but it can go stale - it keeps naming a
# branch that was renamed away - so a candidate is only accepted if it still exists on the
# remote. Order: whatever origin/HEAD claims, then main, then master.
function Get-DefaultBranch {
    $remoteHeads = @(git ls-remote --heads origin 2>$null) |
        ForEach-Object { ($_ -split '\s+')[-1] -replace '^refs/heads/', '' }
    if (-not $remoteHeads) { return $null }

    $candidates = @()
    $originHead = git symbolic-ref --quiet refs/remotes/origin/HEAD 2>$null
    if ($originHead) { $candidates += (($originHead -replace '^refs/remotes/origin/', '').Trim()) }
    foreach ($c in @('main', 'master')) { if ($candidates -notcontains $c) { $candidates += $c } }

    foreach ($c in $candidates) {
        if ($c -and $remoteHeads -contains $c) { return $c }
    }
    return $null
}

# --- 1. Read version from the csproj (single source of truth) ---
Step "Reading version from KillerScan.csproj"
$csproj = Get-Content -Path 'KillerScan.csproj' -Raw
if ($csproj -notmatch '<Version>([0-9]+\.[0-9]+\.[0-9]+)</Version>') {
    Fail 'No <Version>x.y.z</Version> found in KillerScan.csproj'
}
$Version = $Matches[1]
$Tag = "v$Version"
Write-Host "Version: $Version (tag $Tag)"

# --- 2. Preflight: clean tree, on the default branch, up to date, tag free ---
Step "Preflight checks"
$defaultBranch = Get-DefaultBranch
if (-not $defaultBranch) { Fail 'Could not determine the default branch from origin' }
Write-Host "Default branch: $defaultBranch"

$branch = (git rev-parse --abbrev-ref HEAD).Trim()
if ($branch -ne $defaultBranch) { Fail "On branch '$branch', expected $defaultBranch" }

$dirty = git status --porcelain
if ($dirty) { Fail "Working tree is not clean. Commit or stash first:`n$($dirty -join "`n")" }

git fetch origin $defaultBranch --quiet
if ($LASTEXITCODE -ne 0) { Fail 'Could not fetch the default branch from origin.' }
$local = (git rev-parse HEAD).Trim()
$remote = (git rev-parse "origin/$defaultBranch").Trim()
if ($local -ne $remote) { Fail "Local $defaultBranch and origin/$defaultBranch differ. Push or pull first." }

$existing = git tag --list $Tag
if ($existing) { Fail "Tag $Tag already exists" }

$remoteTag = git ls-remote --tags origin $Tag
if ($remoteTag) { Fail "Tag $Tag already exists on origin" }

# CHANGELOG must have a dated section for this version
$changelog = Get-Content -Path 'CHANGELOG.md' -Raw
if ($changelog -match [regex]::Escape("## [$Version] - Unreleased")) {
    Fail "CHANGELOG.md section [$Version] is still marked Unreleased"
}
if ($changelog -notmatch [regex]::Escape("## [$Version]")) {
    Fail "CHANGELOG.md has no [$Version] section"
}

# The About card shows <ReleaseDate> beside the version so users can tell how old their
# build is. It is a hand-edited csproj field, so it silently goes stale unless something
# checks it - that something is here. It must equal the date on this version's CHANGELOG
# section, which is the date the release actually goes out.
if ($csproj -notmatch '<ReleaseDate>([0-9]{4}-[0-9]{2}-[0-9]{2})</ReleaseDate>') {
    Fail 'No <ReleaseDate>yyyy-MM-dd</ReleaseDate> found in KillerScan.csproj'
}
$csprojReleaseDate = $Matches[1]
if ($changelog -notmatch ('## \[' + [regex]::Escape($Version) + '\] - ([0-9]{4}-[0-9]{2}-[0-9]{2})')) {
    Fail "CHANGELOG.md section [$Version] has no yyyy-MM-dd date"
}
$changelogDate = $Matches[1]
if ($csprojReleaseDate -ne $changelogDate) {
    Fail "csproj <ReleaseDate> is $csprojReleaseDate but CHANGELOG [$Version] is dated $changelogDate. Bump the csproj."
}
Write-Host "Release date: $csprojReleaseDate"

# Every release also ships the Linux package, so its inputs are checked here, before anything is
# built. The package reads its version from its own csproj, so a mismatch would ship the wrong number.
$linuxCsproj = Get-Content -Path 'Linux\KillerScan.Linux.csproj' -Raw
if ($linuxCsproj -notmatch '<Version>([0-9]+\.[0-9]+\.[0-9]+)</Version>') { Fail 'No <Version> in Linux\KillerScan.Linux.csproj' }
if ($Matches[1] -ne $Version) { Fail "Linux\KillerScan.Linux.csproj says $($Matches[1]) but KillerScan.csproj says $Version" }
if (-not (Get-Command wsl -ErrorAction SilentlyContinue)) { Fail 'WSL is needed to build the Linux package.' }
# The package repository is published after the release is public, so its login and signing key are
# checked here, where -DryRun sees them, instead of failing after the tag.
try { & (Join-Path (Split-Path $PSScriptRoot -Parent) 'killertools-apt\Test-PublishReady.ps1') }
catch { Fail "packages.killertools.net could not be published: $($_.Exception.Message)" }

Write-Host 'Preflight OK'

# The Microsoft Store listing installs the versioned installer the Cloudflare Worker serves from
# the GitHub release. Check the Store credentials and that no submission is in progress now, so a
# problem stops the release before anything is built or published.
$storeScript = Join-Path $PSScriptRoot 'store\Submit-StoreRelease.ps1'
$storeArgs = @{ ProductId = 'XPDCGDNQ2VX925'; PackageUrl = "https://killerscan.net/store/$Version/KillerScan.exe" }
& $storeScript @storeArgs -PreflightOnly

# --- 2b. OUI vendor database refresh ---
# This happens before the build and source bundle so both release artifacts contain the exact
# database recorded in the changelog. A real release commits and pushes these inputs first;
# DryRun downloads to a temporary path and reports the prospective change without touching git.
Step "Refreshing the OUI vendor database"
$ouiPath = Join-Path $PSScriptRoot 'Resources\oui.txt'
$ouiOutputPath = if ($DryRun) { Join-Path $env:TEMP "KillerScan-$Version-oui.txt" } else { $ouiPath }
try {
    $ouiResult = & (Join-Path $PSScriptRoot 'build\update-oui.ps1') `
        -OutputPath $ouiOutputPath -BaselinePath $ouiPath -PassThru
    if ($LASTEXITCODE -ne 0 -or -not $ouiResult) { Fail 'OUI vendor database refresh failed' }

    $ouiEntryCount = [int]$ouiResult.EntryCount
    $ouiChangelog = Get-OuiChangelogText -Text $changelog -ReleaseVersion $Version -EntryCount $ouiEntryCount
    if ($DryRun) {
        Write-Host (Format-Invariant 'DryRun: would record {0:N0} OUI assignments in CHANGELOG.md.' $ouiEntryCount) -ForegroundColor Yellow
        Write-Host 'DryRun: OUI download was written only to the temporary directory.' -ForegroundColor Yellow
    } else {
        if ($ouiChangelog -ne $changelog) {
            [System.IO.File]::WriteAllText((Join-Path $PSScriptRoot 'CHANGELOG.md'), $ouiChangelog)
        }
        $ouiDirty = git status --porcelain -- Resources/oui.txt CHANGELOG.md
        if ($ouiDirty) {
            git add -- Resources/oui.txt CHANGELOG.md
            if ($LASTEXITCODE -ne 0) { Fail 'Could not stage the OUI database refresh.' }
            git commit --only Resources/oui.txt CHANGELOG.md -m "v${Version} - chore: refresh OUI vendor database" --quiet
            if ($LASTEXITCODE -ne 0) { Fail 'OUI database release commit failed' }
            git push origin $defaultBranch --quiet
            if ($LASTEXITCODE -ne 0) { Fail 'OUI database release commit failed to push' }
            Write-Host (Format-Invariant 'Committed and pushed {0:N0} OUI assignments for v{1}.' $ouiEntryCount $Version)
        } else {
            Write-Host (Format-Invariant 'OUI database and changelog already record {0:N0} assignments.' $ouiEntryCount)
        }
    }
} finally {
    if ($DryRun -and (Test-Path $ouiOutputPath)) { Remove-Item -LiteralPath $ouiOutputPath -Force }
}

# --- 2c. Punctuation ---
# No en dashes or em dashes in anything we write, translations included - the KillerNotes rule.
# The one exclusion is the IEEE OUI registry, which is third-party vendor data refreshed above,
# not KillerScan text. The clean-tree preflight guarantees every other candidate is tracked, so
# git grep sees the complete set.
Step "Checking punctuation"
$dashMatches = @(git grep -n -I -P '[\x{2013}\x{2014}]' -- . ':(exclude)Resources/oui.txt' 2>$null)
$dashGrepExit = $LASTEXITCODE
if ($dashGrepExit -notin 0, 1) { Fail "Punctuation scan failed with exit code $dashGrepExit" }
if ($dashMatches.Count) {
    Write-Host ($dashMatches -join "`n")
    Fail "En/em dashes found in $($dashMatches.Count) place(s). Use a single hyphen."
}
Write-Host 'Punctuation OK'

# --- 3. Vulnerable package scan (required at every release) ---
Step "Scanning for vulnerable packages"
$auditDirectory = Join-Path (Get-Location).Path 'obj/release-validation'
$null = New-Item -ItemType Directory -Path $auditDirectory -Force
$priorErrorPreference = $ErrorActionPreference
try {
    $ErrorActionPreference = 'Continue'
    $restore = dotnet restore KillerScan.sln 2>&1 | Out-String
    $restoreExit = $LASTEXITCODE
} finally { $ErrorActionPreference = $priorErrorPreference }
[IO.File]::WriteAllText((Join-Path $auditDirectory 'restore.txt'), $restore)
if ($restoreExit -ne 0) { Fail "Dependency restore failed with exit $restoreExit. See $auditDirectory/restore.txt" }
try {
    $ErrorActionPreference = 'Continue'
    $scan = dotnet list KillerScan.sln package --vulnerable --include-transitive --format json 2>&1 | Out-String
    $auditExit = $LASTEXITCODE
} finally { $ErrorActionPreference = $priorErrorPreference }
[IO.File]::WriteAllText((Join-Path $auditDirectory 'dependency-audit.json'), $scan)
Write-Host $scan
if ($auditExit -ne 0) { Fail "Dependency audit failed with exit $auditExit. See $auditDirectory/dependency-audit.json" }
try { $audit = $scan | ConvertFrom-Json -ErrorAction Stop }
catch { Fail "Dependency audit returned malformed JSON. See $auditDirectory/dependency-audit.json" }
if ($audit.version -ne 1 -or -not $audit.projects -or -not $audit.sources -or $audit.problems) {
    Fail 'Dependency audit is incomplete or reports an audit problem. Resolve before releasing.'
}
$auditedProjects = @($audit.projects | ForEach-Object {
    if (-not $_.path) { Fail 'Dependency audit contains a project without a path.' }
    $projectPath = if ([IO.Path]::IsPathRooted($_.path)) { $_.path } else { Join-Path (Get-Location).Path $_.path }
    [IO.Path]::GetFullPath($projectPath)
})
foreach ($required in @('KillerScan.csproj', 'Engine/KillerScan.Engine.csproj')) {
    if ([IO.Path]::GetFullPath((Join-Path (Get-Location).Path $required)) -notin $auditedProjects) {
        Fail "Dependency audit omitted $required. Resolve before releasing."
    }
}
foreach ($project in $audit.projects) {
    foreach ($framework in $project.frameworks) {
        if (-not $framework.framework) { Fail 'Dependency audit contains an invalid target framework.' }
        $packages = @($framework.topLevelPackages) + @($framework.transitivePackages)
        foreach ($package in $packages) {
            if ($null -eq $package) { continue }
            if (-not $package.id -or -not $package.PSObject.Properties['vulnerabilities']) {
                Fail 'Dependency audit contains incomplete package data.'
            }
            if ($package.vulnerabilities) { Fail "Vulnerable package $($package.id) found. Resolve before releasing." }
        }
    }
}
Write-Host 'Dependency audit completed with no known vulnerable packages.'

# Tests are not run here. Run .\test.ps1 first: it runs every suite once,
# and a GREEN result means this script only has to build, sign and publish.
Step "Packing KillerScan.Engine for NuGet"
$enginePack = Join-Path $env:TEMP "KillerScan.Engine-$Version-pack"
if (Test-Path $enginePack) { Remove-Item $enginePack -Recurse -Force }
dotnet pack Engine\KillerScan.Engine.csproj -c Release -o $enginePack -v:minimal
if ($LASTEXITCODE -ne 0) { Fail 'Engine NuGet pack failed' }
foreach ($package in "KillerScan.Engine.$Version.nupkg", "KillerScan.Engine.$Version.snupkg") {
    if (-not (Test-Path (Join-Path $enginePack $package))) { Fail "Engine NuGet pack did not produce $package" }
}
Write-Host "Packed KillerScan.Engine $Version (published by nuget-engine-release.yml when the release goes out)"

# --- 4. Clean Release publish (FolderProfile1: net48, win-x64, Costura single exe) ---
Step "Building Release (publish)"
if (Test-Path 'bin\Release') { Remove-Item 'bin\Release' -Recurse -Force }

$msbuild = $null
$vsWhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
if (Test-Path $vsWhere) {
    $vsPath = & $vsWhere -latest -requires Microsoft.Component.MSBuild -property installationPath 2>$null
    if ($vsPath) {
        $candidate = Join-Path $vsPath "MSBuild\Current\Bin\MSBuild.exe"
        if (Test-Path $candidate) { $msbuild = $candidate }
    }
}
if ($msbuild) {
    & $msbuild 'KillerScan.csproj' /t:Publish /p:PublishProfile=FolderProfile1 /p:Configuration=Release /m /nologo /v:m
} else {
    & dotnet publish 'KillerScan.csproj' /p:PublishProfile=FolderProfile1 -c Release
}
if ($LASTEXITCODE -ne 0) { Fail 'Build failed' }

$publishDir = 'bin\Release\net48\publish'
$exe = Join-Path $publishDir 'KillerScan.exe'
if (-not (Test-Path $exe)) { Fail "Expected output not found: $exe" }

# Sanity check: built file version matches the csproj version
$fileVersion = (Get-Item $exe).VersionInfo.FileVersion
Write-Host "Built KillerScan.exe FileVersion $fileVersion"
if ($fileVersion -notlike "$Version*") {
    Fail "Built FileVersion $fileVersion does not match csproj version $Version"
}

# --- 5. Single-exe check ---
# Costura embeds every managed dependency, so the exe alone is the release asset
# (the site links to releases/latest/download/KillerScan.exe).
# NOTE: this is the PRE-signature size, used only for the Costura sanity check. The figure
# published on the landing page is recomputed after signing (step 7), because Authenticode
# adds ~10KB and the site would otherwise advertise a size the downloaded file does not have.
Step "Verifying single-exe packaging"
$exeSize = (Get-Item $exe).Length
$unsignedMB = Format-Invariant '{0:N2} MB' ($exeSize / 1MB)
if ($exeSize -lt 1.5MB) {
    Fail "KillerScan.exe is only $unsignedMB - Costura does not appear to have embedded the dependencies. Check Fody/FodyWeavers.xml."
}
Write-Host "KillerScan.exe is $unsignedMB (unsigned)"

# --- 6. Sign (Certum via SimplySign, same flow as the other Killer release scripts) ---
if ($SkipSign) {
    Write-Host ""
    Write-Host 'SkipSign: KillerScan.exe will be UNSIGNED - do not release this build' -ForegroundColor Red
} else {
    Step "Signing KillerScan.exe"
    $ssProc = Get-Process -Name 'SimplySignDesktop' -ErrorAction SilentlyContinue
    if (-not $ssProc) {
        Write-Warning 'SimplySign Desktop does not appear to be running.'
        Write-Host 'Start it and wait for Connected, then press Enter to continue (Ctrl+C aborts).'
        $null = Read-Host
    }

    # PATH first (covers shells where ProgramFiles(x86) is not in the environment), then the SDK kit dir.
    $signtool = (Get-Command signtool -ErrorAction SilentlyContinue).Source
    if (-not $signtool) {
        $kitBase = "${env:ProgramFiles(x86)}\Windows Kits\10\bin"
        if (-not (Test-Path $kitBase)) { $kitBase = 'C:\Program Files (x86)\Windows Kits\10\bin' }
        if (Test-Path $kitBase) {
            $signtool = Get-ChildItem "$kitBase\*\x64\signtool.exe" -Recurse -ErrorAction SilentlyContinue |
                        Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
        }
    }
    if (-not $signtool) { Fail 'signtool.exe not found. Install the Windows SDK.' }
    Write-Host "signtool: $signtool"

    $certArgs = if ($CertThumbprint) { @('/sha1', $CertThumbprint) } else { @('/n', $CertName) }

    # TSA endpoints - tried in order; first success wins.
    $tsaList = @(
        'http://timestamp.digicert.com',
        'http://timestamp.sectigo.com',
        'http://ts.ssl.com'
    )
    $signedOk = $false
    foreach ($tsa in $tsaList) {
        Write-Host "Trying TSA: $tsa"
        & $signtool sign /fd sha256 /tr $tsa /td sha256 @certArgs /d 'KillerScan' /du 'https://killerscan.net' /v $exe
        if ($LASTEXITCODE -eq 0) { $signedOk = $true; break }
        Write-Warning "TSA $tsa failed (exit $LASTEXITCODE). Trying next..."
        Start-Sleep -Seconds 3
    }
    if (-not $signedOk) { Fail 'Signing failed on all TSA endpoints. Is SimplySign Desktop connected?' }

    # Post-sign gate: abort if the chain does not validate to a trusted root.
    & $signtool verify /pa /v $exe
    if ($LASTEXITCODE -ne 0) { Fail 'signtool verify FAILED - the signed exe does not pass trust validation. DO NOT RELEASE.' }
    Write-Host 'Signed, timestamped, and chain-verified' -ForegroundColor Green
}

# --- 7. Signed exe facts ---
# Size and hash both come from the exe in its FINAL, signed state - this is the file people
# actually download, so it is what the landing page and SHA256SUMS.txt must describe.
Step "Measuring the signed exe"
$exeMB    = Format-Invariant '{0:N2} MB' ((Get-Item $exe).Length / 1MB)
Write-Host "Signed KillerScan.exe is $exeMB"
$exeHash  = (Get-FileHash $exe -Algorithm SHA256).Hash

# --- 7a. Linux package ---
# Built and checked before the landing page, which lists its checksum. The name carries no version,
# so the site's download link never goes stale.
Step "Building the Linux package"
try { & (Join-Path $PSScriptRoot 'build\package-linux.ps1') -Version $Version -OutputDir $publishDir }
catch { Fail $_.Exception.Message }
$deb = Join-Path $publishDir 'KillerScan-linux-amd64.deb'
$rpm = Join-Path $publishDir 'KillerScan-linux-x86_64.rpm'
$tgz = Join-Path $publishDir 'KillerScan-linux-x86_64.tar.gz'
$appImage = Join-Path $publishDir 'KillerScan-x86_64.AppImage'
foreach ($f in $deb, $rpm, $tgz, $appImage) { if (-not (Test-Path $f)) { Fail "Linux package not produced: $f" } }
$debMB   = Format-Invariant '{0:N2} MB' ((Get-Item $deb).Length / 1MB)
$debHash = (Get-FileHash $deb -Algorithm SHA256).Hash
$rpmMB   = Format-Invariant '{0:N2} MB' ((Get-Item $rpm).Length / 1MB)
$rpmHash = (Get-FileHash $rpm -Algorithm SHA256).Hash
$tgzMB   = Format-Invariant '{0:N2} MB' ((Get-Item $tgz).Length / 1MB)
$tgzHash = (Get-FileHash $tgz -Algorithm SHA256).Hash
$appImageMB   = Format-Invariant '{0:N2} MB' ((Get-Item $appImage).Length / 1MB)
$appImageHash = (Get-FileHash $appImage -Algorithm SHA256).Hash

# --- 7b. Landing page + README release info ---
# This comes before the source bundle: the README's corresponding-source link must already name
# this release when the bundle is made, or the zip would carry the previous release's README.
# killerscan.net is a MANUAL Cloudflare Pages drop, so nothing here deploys. The hero block
# (version, released, size, sha256), the verEgg footer on every page, and the README's GPL3
# source-zip link all carry release facts the script already knows, so they are rewritten and
# committed BEFORE the tag - the tag always matches what the site and README claim. Drag
# scan-landing/ into Cloudflare when you are ready.
# ReadAllText/WriteAllText keep the files BOM-less UTF-8 (PS 5.1 Set-Content -Encoding UTF8 adds a BOM).
Step "Updating scan-landing and README release info"
# One source of truth: preflight already proved this project date matches the CHANGELOG.
# Using today's clock date here could make the site disagree with the app when preparation
# and publication happen on different days.
$releaseDate = $csprojReleaseDate
$hashLower   = $exeHash.ToLower()
$siteDir     = Join-Path (Get-Location).Path 'scan-landing'

$indexPath = Join-Path $siteDir 'index.html'
$indexRaw  = [System.IO.File]::ReadAllText($indexPath)
$indexNew  = Edit-SiteFact $indexRaw '(<span class="k"[^>]*>version</span>&nbsp;<span class="v">)KillerScan v[0-9]+\.[0-9]+\.[0-9]+' ('${1}' + "KillerScan v$Version") 'the hero version'
$indexNew  = Edit-SiteFact $indexNew '(<span class="k"[^>]*>released</span>&nbsp;<span class="v">)[0-9]{4}-[0-9]{2}-[0-9]{2}' ('${1}' + $releaseDate) 'the hero released date'
# The checksums dialog lists every download. The block between its two markers is rewritten whole,
# so a file added or dropped here never leaves a stale row behind. A hash is two lines of 32. The
# source zip is made after this commit, so it is listed in SHA256SUMS.txt on the release instead.
function Format-SumRow([string]$File, [string]$Meta, [string]$Hash) {
    $h = $Hash.ToLower()
    return '<div class="sum"><span class="sum-file">' + $File + '</span><span class="sum-meta">' + $Meta +
        '</span><span class="v hash">' + $h.Substring(0, 32) + '<br>' + $h.Substring(32, 32) + '</span></div>'
}
$sumRows = @(
    (Format-SumRow 'KillerScan.exe' "Windows 10/11 x64, $exeMB" $exeHash),
    (Format-SumRow 'KillerScan-linux-amd64.deb' "Debian, Ubuntu x64, $debMB" $debHash),
    (Format-SumRow 'KillerScan-linux-x86_64.rpm' "Fedora, openSUSE Leap 16, Tumbleweed x64, $rpmMB" $rpmHash),
    (Format-SumRow 'KillerScan-linux-x86_64.tar.gz' "Any Linux x64, $tgzMB" $tgzHash),
    (Format-SumRow 'KillerScan-x86_64.AppImage' "Any Linux x64, no install, $appImageMB" $appImageHash)
) -join "`n"
$indexNew  = Edit-SiteFact $indexNew '(?s)(<!-- sums: release\.ps1 writes this list -->\r?\n).*?(\r?\n<!-- /sums -->)' ('${1}' + $sumRows.Replace('$', '$$') + '${2}') 'the checksums list'
$indexNew  = Edit-SiteFact $indexNew '(<p class="sums-ver">)KillerScan v[0-9]+\.[0-9]+\.[0-9]+' ('${1}' + "KillerScan v$Version") 'the checksums version'

# README: the GPL3 corresponding-source link must point at THIS release's zip.
$readmePath = Join-Path (Get-Location).Path 'README.md'
$readmeRaw  = [System.IO.File]::ReadAllText($readmePath)
$readmeNew  = Edit-SiteFact $readmeRaw '/releases/download/v[0-9]+\.[0-9]+\.[0-9]+/KillerScan-[0-9]+\.[0-9]+\.[0-9]+-src\.zip' "/releases/download/$Tag/KillerScan-$Version-src.zip" 'the README corresponding-source link'

# Validate every footer even during DryRun. That makes DryRun a real markup compatibility
# check without writing to the working tree.
$footerUpdates = @{}
foreach ($page in 'index.html', 'about.html', 'technical.html', 'help.html') {
    $p   = Join-Path $siteDir $page
    $raw = if ($page -eq 'index.html') { $indexNew } else { [System.IO.File]::ReadAllText($p) }
    $footerUpdates[$p] = Edit-SiteFact $raw '(id="verEgg"[^>]*>)v[0-9]+\.[0-9]+\.[0-9]+' ('${1}' + "v$Version") "the verEgg footer version in $page"
}

# DryRun must not touch the working tree. Writing here would leave the tree dirty, and the
# preflight on the NEXT (real) run would then fail on the very files this run modified.
if ($DryRun) {
    Write-Host "DryRun: would write these release facts and commit them:" -ForegroundColor Yellow
    Write-Host "  version  : KillerScan v$Version"
    Write-Host "  released : $releaseDate"
    Write-Host "  checksums: KillerScan.exe $exeMB, .deb $debMB, .rpm $rpmMB, .tar.gz $tgzMB, AppImage $appImageMB"
    Write-Host "  verEgg   : v$Version on index, about, technical, help"
    Write-Host "  README   : source zip link -> $Tag$(if ($readmeNew -eq $readmeRaw) { ' (already current)' })"
    Write-Host "DryRun: working tree left untouched." -ForegroundColor Yellow
} else {
    foreach ($p in $footerUpdates.Keys) {
        $raw = [System.IO.File]::ReadAllText($p)
        $new = $footerUpdates[$p]
        if ($new -ne $raw) { [System.IO.File]::WriteAllText($p, $new) }
    }

    if ($readmeNew -ne $readmeRaw) { [System.IO.File]::WriteAllText($readmePath, $readmeNew) }
}

# Claim checks for counts written by hand in prose. These are non-fatal documentation warnings,
# but they cover both number orders ("six themes" and "Themes - six") across the README, pages,
# and translated site copy, matching the newer KillerShell release workflow.
$numberWords = @{
    1 = 'one'; 2 = 'two'; 3 = 'three'; 4 = 'four'; 5 = 'five'; 6 = 'six'; 7 = 'seven'
    8 = 'eight'; 9 = 'nine'; 10 = 'ten'; 11 = 'eleven'; 12 = 'twelve'; 13 = 'thirteen'
    14 = 'fourteen'; 15 = 'fifteen'; 16 = 'sixteen'
}

function Test-CountClaim {
    param([string]$Label, [int]$Actual, [string]$Noun, [string[]]$Paths)

    $word = $numberWords[$Actual]
    foreach ($p in $Paths) {
        if (-not (Test-Path $p)) { continue }
        $text = [System.IO.File]::ReadAllText($p)
        $name = Split-Path $p -Leaf
        $num = '([0-9]+|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen)'
        $numAny = $num.Replace('(', '(?:')
        $patterns = @(
            "(?i)(?<!\b(?:on|across|of|in)\s+)\b$num\s+(?:killer\s+)?$Noun\b",
            "(?i)(?<!\b$numAny\s+)\b$Noun\b\s*(?:</b>)?\s*[-:,：]\s*$num\b"
        )
        foreach ($pat in $patterns) {
            foreach ($m in [regex]::Matches($text, $pat)) {
                $said = $m.Groups[1].Value
                $ok = if ($said -match '^[0-9]+$') { [int]$said -eq $Actual } else { $said.ToLower() -eq $word }
                if (-not $ok) {
                    Write-Warning "$name claims '$($m.Value.Trim())' but the repo ships $Actual ($Label). Fix it before releasing."
                }
            }
        }
    }
}

$siteFiles = @('index.html', 'about.html', 'technical.html', 'help.html', 'ks-i18n.js') |
             ForEach-Object { Join-Path $siteDir $_ }
$docFiles = @($readmePath) + $siteFiles

$localeCount = (Get-ChildItem (Join-Path $PSScriptRoot 'Strings') -Filter '*.xaml' -ErrorAction SilentlyContinue).Count
if ($localeCount -gt 0) { Test-CountClaim 'Strings\*.xaml' $localeCount 'languages' $docFiles }

$themeCount = (Get-ChildItem (Join-Path $PSScriptRoot 'Themes') -Filter '*.xaml' -ErrorAction SilentlyContinue |
               Where-Object { $_.BaseName -ne 'Defaults' }).Count
if ($themeCount -gt 0) { Test-CountClaim 'Themes\*.xaml' $themeCount 'themes' $docFiles }

if ($DryRun) {
    Write-Host "DryRun: would commit and push scan-landing + README for v$Version"
} else {
    $siteDirty = git status --porcelain scan-landing README.md
    if ($siteDirty) {
        git add -- @docFiles
        if ($LASTEXITCODE -ne 0) { Fail 'Could not stage the landing page and README release info.' }
        git commit --only @docFiles -m "v${Version} - docs: update site and README release info" --quiet
        if ($LASTEXITCODE -ne 0) { Fail 'Landing page / README release commit failed' }
        git push origin $defaultBranch --quiet
        if ($LASTEXITCODE -ne 0) { Fail 'Landing page / README commit failed to push' }
        Write-Host "scan-landing and README updated to v$Version and pushed"
        Write-Host 'Remember: killerscan.net does NOT auto-deploy. Drag scan-landing/ into Cloudflare Pages.' -ForegroundColor Yellow
    } else {
        Write-Host 'scan-landing and README already current'
    }
}

# --- 7c. Source bundle (GPL3 family convention) ---
# The Publish target bundled once already, before the README commit above. bundle-source.ps1
# replaces that zip, so the published bundle is built from the same tracked files the tag holds.
Step "Bundling source"
& (Join-Path $PSScriptRoot 'build\bundle-source.ps1') -ProjectDir $PSScriptRoot -Version $Version -AppName 'KillerScan' -PublishDir $publishDir
$srcZip = Join-Path $publishDir "KillerScan-$Version-src.zip"
if (-not (Test-Path $srcZip)) { Fail "Source bundle not produced: $srcZip (is git installed and is this a repo?)" }
$srcZipMB = Format-Invariant '{0:N2} MB' ((Get-Item $srcZip).Length / 1MB)
Write-Host "Source bundle: $srcZip ($srcZipMB)"

# --- 7d. Checksums (SHA256SUMS.txt) ---
# The in-app updater (Services/UpdateService.cs DownloadAsync) downloads this asset from the release,
# next to the exe, and verifies the download against it. WITHOUT it the Update button falls
# back to just opening the releases page. The updater matches the line starting with
# KillerScan.exe and takes the LAST whitespace token as the hash, so the padded columns
# below are fine. Upload it with the exe - gh release create does that in step 10.
Step "Writing SHA256SUMS.txt"
$srcHash  = (Get-FileHash $srcZip -Algorithm SHA256).Hash
$sumsFile = Join-Path $publishDir 'SHA256SUMS.txt'
# A Linux AppImage update takes only a signed list that names the release it is offered, so an older signed list can't
# take an app back a version (KillerUI Linux/Kit/LinuxUpdateRules.cs SignedReleaseIsNewer).
$sumsLines = @(
    "Version  $Version",
    ('{0,-26} {1}' -f 'KillerScan.exe', $exeHash),
    ('{0,-30} {1}' -f 'KillerScan-linux-amd64.deb', $debHash),
    ('{0,-30} {1}' -f 'KillerScan-linux-x86_64.rpm', $rpmHash),
    ('{0,-30} {1}' -f 'KillerScan-linux-x86_64.tar.gz', $tgzHash),
    ('{0,-30} {1}' -f 'KillerScan-x86_64.AppImage', $appImageHash),
    ('{0,-30} {1}' -f (Split-Path $srcZip -Leaf), $srcHash)
)
Set-Content -Path $sumsFile -Value $sumsLines -Encoding ascii
Write-Host ($sumsLines -join "`n")

# Sign SHA256SUMS.txt with the package key, the one that signs packages.killertools.net. A Linux AppImage update takes
# only a binary detached signature with SHA-512 (KillerUI Linux/Kit/ReleaseSignature.cs), so there is no --armor and the
# digest is named. The passphrase is the generic Credential Manager entry KillerTools.PackageSigningPassphrase and reaches
# WSL's gpg on stdin, never on a command line or in the environment. The helpers are copied from KillerPDF's release.ps1.
$packageKey = '4E56189FB92F45E209477D2434EB09426BAF83A0'
function ConvertTo-WslPath([string]$Path) {
    $full = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Path)
    '/mnt/' + $full.Substring(0, 1).ToLowerInvariant() + $full.Substring(2).Replace('\', '/')
}
# A good signature from any key in WSL's keyring is not enough: gpg's VALIDSIG line ends with the signing key's primary
# fingerprint, and that has to be the package key's.
function Assert-PackageSignature([string]$Signature, [string]$Data, [string]$Key, [string]$Failure) {
    $ErrorActionPreference = 'Continue'    # Windows PowerShell 5.1 would stop on gpg's normal stderr text
    $status = & wsl.exe --exec gpg --batch --status-fd 1 --verify (ConvertTo-WslPath $Signature) (ConvertTo-WslPath $Data) 2> $null
    $verified = $LASTEXITCODE -eq 0
    $signer = @($status | Where-Object { $_ -match '^\[GNUPG:\] VALIDSIG ' } | ForEach-Object { ($_ -split ' ')[-1] })
    if (-not $verified -or $signer.Count -ne 1 -or $signer[0] -ne $Key) { throw $Failure }
}
if (-not ('KillerTools.PackageSecret' -as [type])) {
    Add-Type -Namespace KillerTools -Name PackageSecret -MemberDefinition @'
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
private struct CREDENTIAL
{
    public int Flags; public int Type; public System.IntPtr TargetName; public System.IntPtr Comment;
    public long LastWritten; public int CredentialBlobSize; public System.IntPtr CredentialBlob;
    public int Persist; public int AttributeCount; public System.IntPtr Attributes;
    public System.IntPtr TargetAlias; public System.IntPtr UserName;
}
[System.Runtime.InteropServices.DllImport("advapi32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
private static extern bool CredReadW(string target, int type, int flags, out System.IntPtr credential);
[System.Runtime.InteropServices.DllImport("advapi32.dll")]
private static extern void CredFree(System.IntPtr credential);
public static string Read(string target)
{
    System.IntPtr handle;
    if (!CredReadW(target, 1, 0, out handle)) return null;
    try
    {
        var credential = (CREDENTIAL)System.Runtime.InteropServices.Marshal.PtrToStructure(handle, typeof(CREDENTIAL));
        var bytes = new byte[credential.CredentialBlobSize];
        System.Runtime.InteropServices.Marshal.Copy(credential.CredentialBlob, bytes, 0, bytes.Length);
        return System.Text.Encoding.Unicode.GetString(bytes);
    }
    finally { CredFree(handle); }
}
'@
}
$sigFile = "$sumsFile.sig"
if ($SkipSign) {
    Remove-Item -LiteralPath $sigFile -ErrorAction SilentlyContinue
    Write-Host "-SkipSign: SHA256SUMS.txt is not signed with the package key." -ForegroundColor Yellow
} else {
    $passphrase = [KillerTools.PackageSecret]::Read('KillerTools.PackageSigningPassphrase')
    if (-not $passphrase) { throw 'The package key''s passphrase is not in Credential Manager as KillerTools.PackageSigningPassphrase.' }
    Remove-Item -LiteralPath $sigFile -ErrorAction SilentlyContinue
    try {
        $passphrase | & wsl.exe --exec gpg --batch --yes --pinentry-mode loopback --passphrase-fd 0 --digest-algo SHA512 `
            --local-user $packageKey --detach-sign --output (ConvertTo-WslPath $sigFile) (ConvertTo-WslPath $sumsFile)
    } finally { $passphrase = $null }
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path $sigFile)) { throw 'Signing SHA256SUMS.txt with the package key failed.' }
    Assert-PackageSignature $sigFile $sumsFile $packageKey 'The new SHA256SUMS.txt.sig is not the package key''s signature.'
    Write-Host "SHA256SUMS.txt signed with the package key: $sigFile" -ForegroundColor Green
}

# --- 8. Release notes from the CHANGELOG section ---
Step "Extracting release notes from CHANGELOG.md"
$lines = Get-Content -Path 'CHANGELOG.md'
$notes = New-Object System.Collections.Generic.List[string]
$inSection = $false
foreach ($line in $lines) {
    if ($line -match "^## \[$([regex]::Escape($Version))\]") { $inSection = $true; continue }
    if ($inSection -and $line -match '^## \[') { break }
    if ($inSection) { $notes.Add($line) }
}
if ($notes.Count -eq 0) { Fail "Could not extract [$Version] notes from CHANGELOG.md" }
$notesFile = Join-Path $env:TEMP "KillerScan-$Version-notes.md"
$notes -join "`r`n" | Set-Content -Path $notesFile -Encoding UTF8
Write-Host "Notes written to $notesFile ($($notes.Count) lines)"

if ($DryRun) {
    Step "DryRun: stopping before tag and release"
    Write-Host "Would create tag $Tag, push it, and publish a release with:"
    Write-Host "  KillerScan.exe ($exeMB)"
    Write-Host "  KillerScan-linux-amd64.deb ($debMB)"
    Write-Host "  KillerScan-linux-x86_64.rpm ($rpmMB)"
    Write-Host "  KillerScan-linux-x86_64.tar.gz ($tgzMB)"
    Write-Host "  KillerScan-x86_64.AppImage ($appImageMB)"
    Write-Host "  $(Split-Path $srcZip -Leaf) ($srcZipMB)"
    Write-Host "  SHA256SUMS.txt"
    if (-not $SkipSign) { Write-Host "  SHA256SUMS.txt.sig" }
    exit 0
}

# --- 9. Tag and push ---
Step "Tagging $Tag"
git tag -a $Tag -m "KillerScan $Tag"
if ($LASTEXITCODE -ne 0) { Fail 'Tag creation failed. Nothing was pushed or published.' }
git push origin $Tag
if ($LASTEXITCODE -ne 0) { Fail 'Tag push failed' }

# --- 10. GitHub release ---
# Publishing this release is also what fires .github/workflows/winget-release.yml, which
# submits to winget-pkgs via komac. Do NOT add a komac call here - it would double-submit.
Step "Creating GitHub release"
gh release create $Tag $exe $deb $rpm $tgz $appImage $srcZip $sumsFile $sigFile --title "KillerScan $Tag" --notes-file $notesFile --verify-tag
if ($LASTEXITCODE -ne 0) { Fail 'gh release create failed' }

Step "Publishing the Linux packages to packages.killertools.net"
# The shared Killer Tools package repository. Like the Store step, a failure here is reported with
# the retry command, because the release is already public.
$packageRepo = Join-Path (Split-Path $PSScriptRoot -Parent) 'killertools-apt\Publish-Release.ps1'
try { & $packageRepo -Repo KillerScan -Tag $Tag -Deb $deb -Rpm $rpm }
catch {
    Write-Host "WARNING: packages.killertools.net was not updated: $($_.Exception.Message)" -ForegroundColor Yellow
    Write-Host "Retry only this step with:" -ForegroundColor Yellow
    Write-Host "  & '$packageRepo' -Repo KillerScan -Tag $Tag -Deb '$deb' -Rpm '$rpm'" -ForegroundColor Yellow
}

Step "Refreshing thekiller.net software page"
gh workflow run deploy.yml --repo SteveTheKiller/thekiller-site
if ($LASTEXITCODE -ne 0) {
    Write-Warning 'The release is published, but thekiller.net refresh could not be started. Run: gh workflow run deploy.yml --repo SteveTheKiller/thekiller-site'
}

Step "Submitting $Tag to the Microsoft Store"
# The GitHub release is already published, so a Store failure is reported with the exact retry
# command rather than failing the release.
try { & $storeScript @storeArgs }
catch {
    Write-Host "WARNING: The Microsoft Store submission did not finish: $($_.Exception.Message)" -ForegroundColor Yellow
    Write-Host "Retry only the Store step with:" -ForegroundColor Yellow
    Write-Host "  & '$storeScript' -ProductId $($storeArgs.ProductId) -PackageUrl $($storeArgs.PackageUrl)" -ForegroundColor Yellow
}

Step "Done"
Write-Host "Release $Tag published:"
gh release view $Tag --json url --jq '.url'
Write-Host ""
Write-Host "  winget: submitted automatically by .github/workflows/winget-release.yml" -ForegroundColor Yellow
Write-Host "  choco : pushed automatically by .github/workflows/chocolatey-release.yml" -ForegroundColor Yellow
Write-Host "  site  : scan-landing/ is committed and current - drag it into Cloudflare Pages to deploy." -ForegroundColor Yellow
