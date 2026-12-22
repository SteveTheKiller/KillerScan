# Lets test.ps1 keep its last green run when only docs changed since the commit it tested.
# The tested commit is recorded in the .git folder, so it never shows up as a change.
# Anything unclear, such as a missing record, an unknown commit or a copy without Git, runs the tests.
# Works in Windows PowerShell 5.1 and PowerShell 7.

function Test-DocsOnlyPath([string]$Path, [string]$Docs) {
    return $Path -cmatch $Docs -and $Path -notmatch '\.(cs|xaml|csproj|props|targets|resx|ps1)$'
}

# Every path that differs between a commit and the files on disk, committed or not.
function Get-ChangeSince([string]$Repository, [string]$Commit) {
    $ErrorActionPreference = 'Continue'
    $changed = @(& git -C $Repository diff --name-only --no-renames --ignore-submodules=none $Commit -- 2>$null)
    if ($LASTEXITCODE -ne 0) { throw 'Git could not compare the files.' }
    $changed += @(& git -C $Repository ls-files --others --exclude-standard 2>$null)
    if ($LASTEXITCODE -ne 0) { throw 'Git could not list the new files.' }
    return $changed
}

function Get-HeadCommit([string]$Repository) {
    $ErrorActionPreference = 'Continue'
    $head = [string](& git -C $Repository rev-parse --verify HEAD 2>$null)
    if ($LASTEXITCODE -ne 0) { throw 'Git could not read the current commit.' }
    return $head.Trim()
}

# Call before the tests. Kept is true when the last green run still covers these files.
# Full runs the tests even when only docs changed.
function Start-TestPass([string]$Repository, [string]$Docs, [switch]$Full) {
    $pass = [pscustomobject]@{ Repository = $Repository; Docs = $Docs; Record = ''; Commit = ''; Kept = $false }
    try {
        $ErrorActionPreference = 'Continue'
        $inside = [string](& git -C $Repository rev-parse --show-prefix 2>$null)
        if ($LASTEXITCODE -ne 0 -or $inside) { return $pass }
        $record = [string](& git -C $Repository rev-parse --git-path killer-test-pass 2>$null)
        if ($LASTEXITCODE -ne 0) { return $pass }
        $pass.Record = [IO.Path]::GetFullPath([IO.Path]::Combine($Repository, $record))
        $pass.Commit = Get-HeadCommit $Repository
        if ([IO.File]::Exists($pass.Record)) {
            $tested = [IO.File]::ReadAllText($pass.Record).Trim()
            if (-not $Full -and $tested -cmatch '^[0-9a-f]{40}$') {
                & git -C $Repository merge-base --is-ancestor $tested $pass.Commit 2>$null | Out-Null
                if ($LASTEXITCODE -eq 0) {
                    $changed = @(Get-ChangeSince $Repository $tested)
                    $code = @($changed | Where-Object { -not (Test-DocsOnlyPath $_ $Docs) })
                    if ($changed.Count -and -not $code.Count) {
                        $pass.Kept = $true
                        Write-Host "GREEN: only docs changed since $($tested.Substring(0, 7)) passed, so no tests ran." -ForegroundColor Green
                        Write-Host "To run them anyway, delete $($pass.Record)"
                    }
                }
            }
            if (-not $pass.Kept) { [IO.File]::Delete($pass.Record) }
        }
    } catch {
        $pass.Kept = $false
        $pass.Commit = ''
    }
    return $pass
}

# Call after the last test passes. Records the run only if it tested exactly what the commit holds.
function Save-TestPass($Pass) {
    if (-not $Pass.Commit) { return }
    try {
        $code = @(Get-ChangeSince $Pass.Repository $Pass.Commit | Where-Object { -not (Test-DocsOnlyPath $_ $Pass.Docs) })
        if ($code.Count -or (Get-HeadCommit $Pass.Repository) -cne $Pass.Commit) {
            Write-Host 'This run is not kept for later docs changes, because it tested uncommitted code.'
            return
        }
        [IO.File]::WriteAllText($Pass.Record, $Pass.Commit)
    } catch { Write-Host "This run is not kept for later docs changes: $($_.Exception.Message)" }
}
