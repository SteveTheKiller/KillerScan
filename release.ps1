#Requires -Version 7
# release.ps1 - releases the KillerScan version named in KillerScan.csproj.
#
#   .\release.ps1                      # the release
#   .\release.ps1 -DryRun              # a rehearsal: everything up to step 9, signed
#   .\release.ps1 -DryRun -SkipSign    # the same without signing
#
# The steps, their messages, the signing and the publishing come from build\kit\ReleaseSteps.ps1, which is the same in
# every Killer app. This file holds what only KillerScan needs. Everything has to be committed and on origin first, and
# nothing leaves this PC before step 10.
#
# No tests run here. test.ps1 does that, and step 2 reads the result it saved. The MAC vendor list isn't refreshed here
# either. build\refresh-oui.ps1 does that before the final test.ps1, so the list that ships is the one that was tested.
#
# WinGet, Chocolatey and NuGet are left out on purpose. Their workflows in .github/workflows start by themselves when the
# release is published, so submitting here too would do it twice.

[CmdletBinding()]
param(
    [switch]$DryRun,
    # SHA1 thumbprint of the code-signing certificate (40 hex characters). Without it the certificate is found by name.
    [string]$CertThumbprint = '',
    [string]$CertName = 'Open Source Developer Stephen Riley',
    [switch]$SkipSign
)

$ErrorActionPreference = 'Stop'
Set-Location -Path $PSScriptRoot
. (Join-Path $PSScriptRoot 'build\kit\ReleaseSteps.ps1')

# The pages step 8 rewrites, as Git spells them. A rerun accepts an unpushed docs commit that touches only these.
$factFiles = 'README.md', 'scan-landing/index.html', 'scan-landing/about.html', 'scan-landing/technical.html', 'scan-landing/help.html'

# Published sizes read the same whatever region this PC uses. -f would follow the region.
function Format-Invariant([string]$Format) {
    return [string]::Format([System.Globalization.CultureInfo]::InvariantCulture, $Format, [object[]]$args)
}
function Get-Size([string]$Path) { Format-Invariant '{0:N2} MB' ((Get-Item -LiteralPath $Path).Length / 1MB) }

# ---------------------------------------------------------------------------------------------------------------------
Step 1    # Reading the version and options
Assert-ReleaseOptions -DryRun:$DryRun -SkipSign:$SkipSign
$csproj = Get-Content -Path 'KillerScan.csproj' -Raw
if ($csproj -notmatch '<Version>([0-9]+\.[0-9]+\.[0-9]+)</Version>') { Fail 'KillerScan.csproj has no <Version>x.y.z</Version>.' }
$Version = $Matches[1]
$Tag = "v$Version"
if ($csproj -notmatch '<ReleaseDate>([0-9]{4}-[0-9]{2}-[0-9]{2})</ReleaseDate>') { Fail 'KillerScan.csproj has no <ReleaseDate>yyyy-MM-dd</ReleaseDate>.' }
$projectDate = $Matches[1]
Write-Host "    KillerScan $Tag"

# ---------------------------------------------------------------------------------------------------------------------
Step 2    # Quick checks
$repo = Assert-ReleaseRepository -Version $Version -FactFiles $factFiles
Assert-TestPass -Repository $PSScriptRoot -Helper (Join-Path $PSScriptRoot 'build\docs-only-tests.ps1') -HowToTest 'Run .\test.ps1 first.'
if (-not $SkipSign) { Assert-SimplySign }

# The Linux packages read their version from their own project, so a mismatch would ship the wrong number.
$linuxCsproj = Get-Content -Path 'Linux\KillerScan.Linux.csproj' -Raw
if ($linuxCsproj -notmatch '<Version>([0-9]+\.[0-9]+\.[0-9]+)</Version>') { Fail 'Linux\KillerScan.Linux.csproj has no <Version>.' }
if ($Matches[1] -ne $Version) { Fail "Linux\KillerScan.Linux.csproj says $($Matches[1]), but KillerScan.csproj says $Version." }
if (-not (Get-Command wsl -ErrorAction SilentlyContinue)) { Fail 'WSL is needed to build the Linux packages.' }

# These two publish after the release is public, so their logins and keys are checked now.
$packageRepo = Join-Path (Split-Path $PSScriptRoot -Parent) 'killertools-apt'
try { & (Join-Path $packageRepo 'Test-PublishReady.ps1') }
catch { Fail "packages.killertools.net could not be published: $($_.Exception.Message)" }
$storeScript = Join-Path $PSScriptRoot 'store\Submit-StoreRelease.ps1'
$storeArgs = @{ ProductId = 'XPDCGDNQ2VX925'; PackageUrl = "https://killerscan.net/store/$Version/KillerScan.exe" }
try { & $storeScript @storeArgs -PreflightOnly }
catch { Fail "The Microsoft Store is not ready for a submission: $($_.Exception.Message)" }

# ---------------------------------------------------------------------------------------------------------------------
Step 3    # Text and package checks
$releaseDate = Assert-ReleaseDate -Version $Version -ReleaseDate $projectDate
$notesFile = Join-Path $env:TEMP "KillerScan-$Version-notes.md"
Save-ReleaseNotes -Version $Version -Path $notesFile
# The vendor list is someone else's data and has long dashes in it.
Assert-NoLongDashes -Exclude 'Resources/oui.txt'

# tests\Release.Tests\DependencyAudit.Tests.ps1 runs this function against made-up reports.
function Assert-NoVulnerablePackages {
    $evidence = Join-Path (Get-Location).Path 'obj/release-validation'
    New-Item -ItemType Directory -Path $evidence -Force | Out-Null
    $restore = dotnet restore KillerScan.sln 2>&1 | Out-String
    $restoreExit = $LASTEXITCODE
    [IO.File]::WriteAllText((Join-Path $evidence 'restore.txt'), $restore)
    if ($restoreExit -ne 0) { Fail "The package restore failed with exit $restoreExit. See $evidence/restore.txt" }

    $scan = dotnet list KillerScan.sln package --vulnerable --include-transitive --format json 2>&1 | Out-String
    $auditExit = $LASTEXITCODE
    [IO.File]::WriteAllText((Join-Path $evidence 'dependency-audit.json'), $scan)
    if ($auditExit -ne 0) { Fail "The vulnerability audit failed with exit $auditExit. See $evidence/dependency-audit.json" }
    try { $audit = $scan | ConvertFrom-Json -ErrorAction Stop }
    catch { Fail "The vulnerability audit returned malformed JSON. See $evidence/dependency-audit.json" }
    if ($audit.version -ne 1 -or -not $audit.projects -or -not $audit.sources -or $audit.problems) {
        Fail 'The vulnerability audit is incomplete or reports an audit problem.'
    }

    $audited = @(foreach ($project in $audit.projects) {
        if (-not $project.path) { Fail 'The vulnerability audit has a project without a path.' }
        [IO.Path]::GetFullPath($project.path, (Get-Location).Path)
    })
    foreach ($required in 'KillerScan.csproj', 'Engine/KillerScan.Engine.csproj') {
        if ([IO.Path]::GetFullPath($required, (Get-Location).Path) -notin $audited) { Fail "The vulnerability audit omitted $required." }
    }
    foreach ($framework in $audit.projects.frameworks) {
        if ($null -eq $framework) { continue }
        if (-not $framework.framework) { Fail 'The vulnerability audit has a target framework without a name.' }
        foreach ($package in @($framework.topLevelPackages) + @($framework.transitivePackages)) {
            if ($null -eq $package) { continue }
            if (-not $package.id -or -not $package.PSObject.Properties['vulnerabilities']) { Fail 'The vulnerability audit has incomplete package data.' }
            if ($package.vulnerabilities) { Fail "Vulnerable package $($package.id) found. Resolve it before releasing." }
        }
    }
    Write-Host '    Packages: none has a known vulnerability'
}
Assert-NoVulnerablePackages

# A page can say an old number of languages or themes, before the word ("fourteen themes") or after it ("Themes: 14").
# That is worth a warning, not a stop.
$numbers = @{}
$words = 'one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen' -split ' '
for ($i = 0; $i -lt $words.Count; $i++) { $numbers[$words[$i]] = $i + 1 }
foreach ($ten in @{ Word = 'twenty'; Value = 20 }, @{ Word = 'thirty'; Value = 30 }) {
    $numbers[$ten.Word] = $ten.Value
    for ($i = 0; $i -lt 9; $i++) { $numbers["$($ten.Word)-$($words[$i])"] = $ten.Value + $i + 1 }
}
$number = "(?:[0-9]+|$(($numbers.Keys | Sort-Object Length -Descending) -join '|'))"
foreach ($kind in @{ Noun = 'languages'; Folder = 'Strings' }, @{ Noun = 'themes'; Folder = 'Themes' }) {
    $count = @(Get-ChildItem $kind.Folder -Filter '*.xaml').Count
    $claim = "(?i)(?<!\b(?:on|across|of|in)\s+)(?<![\w-])(?<said>$number)\s+(?:killer\s+)?$($kind.Noun)\b" +
        "|(?<!\b$number\s+)\b$($kind.Noun)\b\s*(?:</b>)?\s*[-:,\uFF1A\uFF0C]\s*(?<said>$number)\b"
    foreach ($page in $factFiles + 'scan-landing/ks-i18n.js') {
        foreach ($match in [regex]::Matches((Get-Content -LiteralPath $page -Raw), $claim)) {
            $said = $match.Groups['said'].Value.ToLowerInvariant()
            $claimed = if ($numbers.ContainsKey($said)) { $numbers[$said] } else { [int]$said }
            if ($claimed -ne $count) { Write-Host "WARNING: $page says '$($match.Value.Trim())', but $count $($kind.Noun) ship." -ForegroundColor Yellow }
        }
    }
}

# ---------------------------------------------------------------------------------------------------------------------
Step 4    # Building the Windows app
if (Test-Path 'bin\Release') { Remove-Item 'bin\Release' -Recurse -Force }
$msbuild = $null
$vsWhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
if (Test-Path $vsWhere) {
    $vsPath = & $vsWhere -latest -requires Microsoft.Component.MSBuild -property installationPath 2>$null
    if ($vsPath -and (Test-Path "$vsPath\MSBuild\Current\Bin\MSBuild.exe")) { $msbuild = "$vsPath\MSBuild\Current\Bin\MSBuild.exe" }
}
# Built with the publish profile but not published, because publishing also zips the source, and step 7 does that. A
# publish only copies this same exe.
$buildArgs = 'KillerScan.csproj', '/t:Build', '/p:PublishProfile=FolderProfile1', '/p:Configuration=Release'
if ($msbuild) { & $msbuild @buildArgs /m /nologo /v:m }
else { dotnet build @buildArgs }
if ($LASTEXITCODE -ne 0) { Fail 'The build failed.' }
$built = Join-Path $PSScriptRoot 'bin\Release\net48\win-x64\KillerScan.exe'
if (-not (Test-Path $built)) { Fail "The build made no $built." }
$fileVersion = (Get-Item $built).VersionInfo.FileVersion
if ($fileVersion -notlike "$Version*") { Fail "KillerScan.exe says it is version $fileVersion, not $Version." }
# Costura puts every managed library inside the exe, so the exe is the whole download. A small one means that did not happen.
if ((Get-Item $built).Length -lt 1.5MB) { Fail "KillerScan.exe is only $(Get-Size $built), so its libraries are not inside it. Check FodyWeavers.xml." }
Write-Host "    KillerScan.exe $fileVersion, $(Get-Size $built) before signing"

$outDir = Join-Path $PSScriptRoot 'bin\Release\net48\publish'
New-Item -ItemType Directory -Force $outDir | Out-Null
$exe = Join-Path $outDir 'KillerScan.exe'
Copy-Item -LiteralPath $built -Destination $exe

# ---------------------------------------------------------------------------------------------------------------------
Step 5    # Signing and verifying
if ($SkipSign) { Write-Host '    -SkipSign: KillerScan.exe is NOT signed. Do not release this build.' -ForegroundColor Red }
else { Invoke-CodeSign -Path $exe -Description 'KillerScan' -Url 'https://killerscan.net' -CertThumbprint $CertThumbprint -CertName $CertName }

# ---------------------------------------------------------------------------------------------------------------------
Step 6    # Building the other packages
# Their names carry no version, so the links on the site never go stale.
Substep 'Linux'
try { & (Join-Path $PSScriptRoot 'build\package-linux.ps1') -Version $Version -OutputDir $outDir }
catch { Fail $_.Exception.Message }
$deb = Join-Path $outDir 'KillerScan-linux-amd64.deb'
$rpm = Join-Path $outDir 'KillerScan-linux-x86_64.rpm'
$tgz = Join-Path $outDir 'KillerScan-linux-x86_64.tar.gz'
$appImage = Join-Path $outDir 'KillerScan-x86_64.AppImage'
foreach ($file in $deb, $rpm, $tgz, $appImage) { if (-not (Test-Path $file)) { Fail "This package was not made: $file" } }

# nuget-engine-release.yml packs and publishes the engine once the release is out. This shows now that it can be packed.
Substep 'KillerScan.Engine for NuGet'
$enginePack = Join-Path $env:TEMP "KillerScan.Engine-$Version-pack"
if (Test-Path $enginePack) { Remove-Item $enginePack -Recurse -Force }
dotnet pack Engine\KillerScan.Engine.csproj -c Release -o $enginePack -v:minimal
if ($LASTEXITCODE -ne 0) { Fail 'Packing KillerScan.Engine for NuGet failed.' }
foreach ($package in "KillerScan.Engine.$Version.nupkg", "KillerScan.Engine.$Version.snupkg") {
    if (-not (Test-Path (Join-Path $enginePack $package))) { Fail "Packing KillerScan.Engine made no $package." }
}

# ---------------------------------------------------------------------------------------------------------------------
Step 7    # Source zip and checksums
# The landing site is left out: it isn't app source, and the exe's own hash on it can't be right inside the source the
# exe is built from.
$srcZip = Join-Path $outDir "KillerScan-$Version-src.zip"
Save-SourceZip -Name 'KillerScan' -Version $Version -Commit $repo.Commit -Path $srcZip -Exclude 'scan-landing'
$downloads = @($exe, $deb, $rpm, $tgz, $appImage, $srcZip)
# The update button in the app (Services/UpdateService.cs) checks its download against the line that starts with
# KillerScan.exe and takes the last word as the hash. The first line names the release, so an older signed list can't
# take an AppImage back a version (Linux/Kit/LinuxUpdateRules.cs, SignedReleaseIsNewer).
$sumsLines = @("Version  $Version") + @(foreach ($file in $downloads) {
    $name = Split-Path $file -Leaf
    "$($name.PadRight($file -eq $exe ? 26 : 30)) $((Get-FileHash $file -Algorithm SHA256).Hash)"
})
$sumsFile = Join-Path $outDir 'SHA256SUMS.txt'
Set-Content -Path $sumsFile -Encoding ascii -Value ($sumsLines -join "`r`n")
Write-Host "    $($sumsLines -join "`n    ")"
$assets = $downloads + @(Save-SumsSignature $sumsFile -SkipSign:$SkipSign)

# ---------------------------------------------------------------------------------------------------------------------
Step 8    # README and landing page facts
$pages = [ordered]@{}
foreach ($page in $factFiles) { $pages[$page] = [IO.File]::ReadAllText((Join-Path $PSScriptRoot $page)) }
$readme, $index = $factFiles[0, 1]
$pages[$readme] = Edit-SiteFact $pages[$readme] '/releases/download/v[0-9]+\.[0-9]+\.[0-9]+/KillerScan-[0-9]+\.[0-9]+\.[0-9]+-src\.zip' `
    "/releases/download/$Tag/KillerScan-$Version-src.zip" 'the source link in README.md'
$pages[$index] = Edit-SiteFact $pages[$index] '(<span class="k"[^>]*>version</span>&nbsp;<span class="v">)KillerScan v[0-9]+\.[0-9]+\.[0-9]+' ('${1}' + "KillerScan $Tag") 'the version in index.html'
$pages[$index] = Edit-SiteFact $pages[$index] '(<span class="k"[^>]*>released</span>&nbsp;<span class="v">)[0-9]{4}-[0-9]{2}-[0-9]{2}' ('${1}' + $releaseDate) 'the release date in index.html'

# The list between the two markers is written whole, so a download that comes or goes never leaves an old row behind.
function Get-SumRow([string]$Path, [string]$Label) {
    $hash = (Get-FileHash $Path -Algorithm SHA256).Hash.ToLowerInvariant()
    '<div class="sum"><span class="sum-file">' + (Split-Path $Path -Leaf) + '</span><span class="sum-meta">' + $Label + ', ' + (Get-Size $Path) +
        '</span><span class="v hash">' + $hash.Substring(0, 32) + '<br>' + $hash.Substring(32, 32) + '</span></div>'
}
$sumRows = @(
    Get-SumRow $exe 'Windows 10/11 x64'
    Get-SumRow $deb 'Debian, Ubuntu x64'
    Get-SumRow $rpm 'Fedora, openSUSE Leap 16, Tumbleweed x64'
    Get-SumRow $tgz 'Any Linux x64'
    Get-SumRow $appImage 'Any Linux x64, no install'
) -join "`n"
$pages[$index] = Edit-SiteFact $pages[$index] '(?s)(<!-- sums: release\.ps1 writes this list -->\r?\n).*?(\r?\n<!-- /sums -->)' ('${1}' + $sumRows.Replace('$', '$$') + '${2}') 'the checksums list in index.html'
$pages[$index] = Edit-SiteFact $pages[$index] '(<p class="sums-ver">)KillerScan v[0-9]+\.[0-9]+\.[0-9]+' ('${1}' + "KillerScan $Tag") 'the checksums version in index.html'

foreach ($page in $factFiles -like '*.html') {
    $pages[$page] = Edit-SiteFact $pages[$page] '(id="verEgg"[^>]*>)v[0-9]+\.[0-9]+\.[0-9]+' ('${1}' + $Tag) "the footer version in $page"
}
$commit = Save-ReleaseFacts -Version $Version -Commit $repo.Commit -Pages $pages -DryRun:$DryRun

# ---------------------------------------------------------------------------------------------------------------------
Step 9    # Last stop before publishing
Stop-Rehearsal -Name 'KillerScan' -Version $Version -Assets $assets -DryRun:$DryRun

# ---------------------------------------------------------------------------------------------------------------------
Step 10    # Pushing the commits and the tag
Publish-Commits -Name 'KillerScan' -Version $Version -Branch $repo.Branch -Commit $commit

# ---------------------------------------------------------------------------------------------------------------------
Step 11    # Creating the GitHub release
New-GitHubRelease -Name 'KillerScan' -Version $Version -NotesFile $notesFile -Assets $assets

# ---------------------------------------------------------------------------------------------------------------------
Step 12    # Adding the Linux packages to packages.killertools.net
$publishPackages = Join-Path $packageRepo 'Publish-Release.ps1'
Invoke-AfterRelease -What 'packages.killertools.net' -Retry "& '$publishPackages' -Repo KillerScan -Tag $Tag -Deb '$deb' -Rpm '$rpm'" -Action {
    & $publishPackages -Repo KillerScan -Tag $Tag -Deb $deb -Rpm $rpm
}

# ---------------------------------------------------------------------------------------------------------------------
Step 13    # Refreshing thekiller.net
Update-TheKillerSite

# ---------------------------------------------------------------------------------------------------------------------
Step 14    # Submitting to the Microsoft Store
# The Store downloads the installer from killerscan.net/store, which serves it from the GitHub release.
Invoke-AfterRelease -What 'The Microsoft Store submission' -Retry "& '$storeScript' -ProductId $($storeArgs.ProductId) -PackageUrl $($storeArgs.PackageUrl)" -Action {
    & $storeScript @storeArgs
}

# ---------------------------------------------------------------------------------------------------------------------
Step 15    # What is live, and what is left
Show-ReleaseResult -Name 'KillerScan' -Version $Version -Url "https://github.com/SteveTheKiller/KillerScan/releases/tag/$Tag" `
    -Live 'WinGet, Chocolatey and NuGet started by themselves on GitHub. A failure shows on the Actions tab.' `
    -ByHand "Upload the landing page to Cloudflare Pages:  $PSScriptRoot\scan-landing"
