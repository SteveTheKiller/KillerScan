#Requires -Version 7
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$source = Join-Path $repo 'release.ps1'
$tokens = $null
$errors = $null
$ast = [System.Management.Automation.Language.Parser]::ParseFile($source, [ref]$tokens, [ref]$errors)
if ($errors.Count) { throw ($errors | Out-String) }

# Runs release.ps1's own calls that check the switches, stop a rehearsal and publish. The shared steps behind them are
# real. git and gh only write down what they were asked.
$names = 'Assert-ReleaseOptions', 'Stop-Rehearsal', 'Publish-Commits', 'New-GitHubRelease', 'Update-TheKillerSite'
$statements = @($ast.EndBlock.Statements | Where-Object { ($_.Extent.Text -split '\s', 2)[0] -in $names })
if ((($statements | ForEach-Object { ($_.Extent.Text -split '\s', 2)[0] }) -join ' ') -ne ($names -join ' ')) {
    throw 'release.ps1 no longer checks its switches, stops a rehearsal and publishes in that order.'
}
$checks = @($ast.EndBlock.Statements | Where-Object { $_.Extent.Text -match '^Step 2\b' })[0]
if (-not $checks -or $statements[0].Extent.StartOffset -gt $checks.Extent.StartOffset) { throw 'The switches must be checked before any release work starts.' }
$direct = @($ast.FindAll({ param($node)
    $node -is [System.Management.Automation.Language.CommandAst] -and $node.GetCommandName() -in 'git', 'gh', 'git.exe', 'gh.exe'
}, $true))
if ($direct.Count) { throw "release.ps1 calls git or gh itself on line $($direct[0].Extent.StartLineNumber), where a rehearsal may not stop it." }
$assignments = @($ast.FindAll({ param($node)
    $node -is [System.Management.Automation.Language.AssignmentStatementAst] -and $node.Left.Extent.Text -in '$DryRun', '$SkipSign'
}, $true))
if ($assignments.Count) { throw 'release.ps1 must not change its own switches.' }

$folder = Join-Path $env:TEMP ('KillerScan-SkipSign-tests-' + [guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $folder
$driver = Join-Path $folder 'driver.ps1'
$prefix = @'
param([switch]$SkipSign, [switch]$DryRun, [string]$Log, [string]$Steps)
$ErrorActionPreference = 'Stop'
. $Steps
function git { Add-Content -LiteralPath $Log -Value ('git ' + ($args -join ' ')); $global:LASTEXITCODE = 0 }
function gh { Add-Content -LiteralPath $Log -Value ('gh ' + ($args -join ' ')); $global:LASTEXITCODE = 0 }
$Version = '1.8.0'
$repo = [pscustomobject]@{ Branch = 'main' }
$commit = '1' * 40
$assets = @($PSCommandPath)
$notesFile = 'notes.md'
'@
[System.IO.File]::WriteAllText($driver, $prefix + "`n" + (($statements | ForEach-Object { $_.Extent.Text }) -join "`n"))
$hostExe = (Get-Process -Id $PID).Path
$cases = @(
    @{ Name = 'SkipSign'; Args = @('-SkipSign'); Exit = 1; Publishes = $false },
    @{ Name = 'SkipSignWithDryRun'; Args = @('-SkipSign', '-DryRun'); Exit = 0; Publishes = $false },
    @{ Name = 'DryRun'; Args = @('-DryRun'); Exit = 0; Publishes = $false },
    @{ Name = 'NormalRelease'; Args = @(); Exit = 0; Publishes = $true }
)
foreach ($case in $cases) {
    $log = Join-Path $folder ($case.Name + '.log')
    $arguments = @('-NoProfile', '-File', $driver, '-Log', $log, '-Steps', (Join-Path $repo 'build\kit\ReleaseSteps.ps1')) + $case.Args
    $output = & $hostExe @arguments 2>&1 | Out-String
    if ($LASTEXITCODE -ne $case.Exit) { throw "$($case.Name) ended with exit code ${LASTEXITCODE}: $output" }
    if ($case.Exit -and $output -notmatch '-SkipSign needs -DryRun') { throw "$($case.Name) stopped for another reason: $output" }
    $calls = if (Test-Path -LiteralPath $log) { @(Get-Content -LiteralPath $log) } else { @() }
    if ($case.Publishes) {
        if ($calls.Count -ne 4 -or $calls[2] -notmatch '^gh release create v1\.8\.0 ') {
            throw ('Normal signed release path no longer reaches publication: ' + ($calls -join ', '))
        }
    } elseif ($calls.Count -ne 0) {
        throw ($case.Name + ' reached a publication command: ' + ($calls -join ', '))
    }
    Write-Output ('PASS: ' + $case.Name)
}
Remove-Item -LiteralPath $folder -Recurse -Force
