[CmdletBinding()]
param()

# A release publishes numbers: the vendor count build\refresh-oui.ps1 commits to CHANGELOG.md and the
# exe size release.ps1 writes to the landing page. They must read the same whatever region the build
# machine uses.
$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent

# Checks that a script formats no number with -f, which follows the current culture, and returns the
# source of its named helpers.
function Get-Helpers([string]$Script, [string[]]$Names) {
    $tokens = $null
    $errors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseFile((Join-Path $repo $Script), [ref]$tokens, [ref]$errors)
    if ($errors.Count) { throw ($errors | Out-String) }
    $cultureFormats = @($ast.FindAll({ param($node)
        $node -is [System.Management.Automation.Language.BinaryExpressionAst] -and
        $node.Operator -eq 'Format' -and
        $node.Left.Extent.Text -match '\{\d+(,-?\d+)?:[NnFfDd]'
    }, $true))
    if ($cultureFormats.Count) {
        throw ("$Script formats numbers with the build machine's culture: " +
            (($cultureFormats | ForEach-Object { 'line ' + $_.Extent.StartLineNumber }) -join ', '))
    }
    $functions = @($ast.FindAll({ param($node)
        $node -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -in $Names
    }, $false))
    if ($functions.Count -ne $Names.Count) { throw "$Script is missing one of $($Names -join ', ')." }
    return ($functions | ForEach-Object { $_.Extent.Text }) -join "`n"
}
$release = Get-Helpers 'release.ps1' @('Format-Invariant')
$refresh = Get-Helpers 'build\refresh-oui.ps1' @('Fail', 'Format-Invariant', 'Get-OuiChangelogText')
Write-Output 'PASS: release.ps1 and refresh-oui.ps1 format no number with -f.'

# Run the scripts' own helpers under a German culture, where 1,234.56 would print as 1.234,56.
$culture = [System.Threading.Thread]::CurrentThread.CurrentCulture
try {
    [System.Threading.Thread]::CurrentThread.CurrentCulture = [System.Globalization.CultureInfo]::GetCultureInfo('de-DE')
    . ([scriptblock]::Create($release))
    $size = Format-Invariant '{0:N2} MB' (1234.567)
    if ($size -ne '1,234.57 MB') { throw "A size formats as '$size' under de-DE." }
    . ([scriptblock]::Create($refresh))
    $log = "## [9.9.9] - Unreleased`n`n### Changed`n`n- Something.`n"
    $text = Get-OuiChangelogText -Text $log -ReleaseVersion '9.9.9' -EntryCount 39123
    if ($text -notmatch '(?m)^- Refreshed the bundled MAC vendor database to 39,123 assignments\.$') {
        throw "The vendor count line reads differently under de-DE:`n$text"
    }
} finally {
    [System.Threading.Thread]::CurrentThread.CurrentCulture = $culture
}
Write-Output 'PASS: sizes and the vendor count read the same under de-DE.'
