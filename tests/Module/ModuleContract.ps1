#Requires -Version 5.1
<#
    Contract checks for the bundled KillerScan PowerShell module. Run under both
    Windows PowerShell 5.1 and PowerShell 7:

        powershell -NoProfile -File tests\Module\ModuleContract.ps1 -Exe bin\Debug\net48\KillerScan.exe
        pwsh -NoProfile -File tests\Module\ModuleContract.ps1 -Exe bin\Debug\net48\KillerScan.exe

    The real executable covers success and usage errors with fabricated /demo data. A
    stand-in script covers runtime failures and exit codes the real app cannot produce
    on demand without touching a network.
#>
param([Parameter(Mandatory = $true)][string]$Exe)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$realExe = (Resolve-Path -LiteralPath $Exe).Path
$work = Join-Path ([System.IO.Path]::GetTempPath()) ('ks-module-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
$passed = 0

function Require([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw "FAIL: $Message" }
    $script:passed++
}

function Get-Failure([scriptblock]$Block) {
    try { & $Block | Out-Null; return $null } catch { return $_ }
}

# Writes a stand-in executable that prints fixed stdout and stderr and exits with a code.
function New-FakeExe([string]$Name, [string]$Stdout, [string]$Stderr, [int]$Code) {
    $path = Join-Path $work "$Name.cmd"
    $lines = @('@echo off')
    if ($Stdout) { $lines += "echo $Stdout" }
    if ($Stderr) { $lines += "echo $Stderr 1>&2" }
    $lines += "exit /b $Code"
    Set-Content -LiteralPath $path -Value $lines -Encoding Ascii
    $path
}

try {
    Import-Module (Join-Path $root 'Modules\KillerScan\KillerScan.psd1') -Force

    $env:KS_EXE = $realExe
    $devices = @(scan -Demo)
    Require ($devices.Count -gt 0) 'scan -Demo returns device objects from the real executable.'
    Require ($devices[0].PSObject.TypeNames[0] -eq 'KillerScan.Device') 'Devices carry the KillerScan.Device type.'
    Require (-not [string]::IsNullOrEmpty($devices[0].Ip)) 'Devices carry their IP address.'
    Require (-not [string]::IsNullOrEmpty($devices[0].Recognition.Confidence)) 'Devices carry their recognition evidence.'

    $env:KS_EXE = New-FakeExe 'evidence' '[{"IpAddress":"192.0.2.9","OpenPorts":[443],"Recognition":{"Type":"Printer","Confidence":"High"},"Access":[{"Protocol":"https","Port":443,"Evidence":"HttpResponse","HttpStatus":401,"Login":"Requested"}]},{"IpAddress":"192.0.2.10","OpenPorts":[]}]' '' 0
    $evidence = @(scan 192.0.2.0/30)
    Require ($evidence[0].Recognition.Confidence -eq 'High' -and $evidence[0].Access.Count -eq 1 -and $evidence[0].Access[0].Login -eq 'Requested') 'Devices carry their access endpoints.'
    Require ($evidence[1].Access.Count -eq 0 -and $null -eq $evidence[1].Recognition) 'A device without evidence has an empty Access list and no Recognition.'

    # Device text comes from the network. A page title, banner or name carrying ESC, OSC, C1 or
    # line breaks must not reach the console as control sequences (clear screen, title or
    # clipboard writes, bracketed paste on, spoofed rows).
    $env:KS_EXE = New-FakeExe 'hostile' '[{"IpAddress":"192.0.2.9","Hostname":"a\u001b[2Jb","HttpTitle":"t\u001b]52;c;QUFB\u0007z","SshBanner":"SSH-2.0\u009b31m\r\nfake 192.0.2.1","OpenPorts":[22],"Recognition":{"Type":"Linux","Confidence":"Low","Signals":[{"Source":"Http","Detail":"x\u001b[?2004hy","Weight":5}]},"Access":[{"Protocol":"https","Port":443,"AuthScheme":"Basic\u001b[8m"}]}]' '' 0
    $hostile = @(scan 192.0.2.0/30)[0]
    $controls = '[\x00-\x08\x0A-\x1F\x7F-\x9F]'
    Require ($hostile.Hostname -notmatch $controls -and $hostile.Http -notmatch $controls -and $hostile.Ssh -notmatch $controls) 'Device text fields carry no control characters.'
    Require ($hostile.Recognition.Signals[0].Detail -notmatch $controls -and $hostile.Access[0].AuthScheme -notmatch $controls) 'Nested evidence text carries no control characters.'
    Require (($hostile | Format-List * | Out-String) -notmatch "\x1b") 'The rendered device has no escape sequences.'
    Require ($hostile.Hostname -eq ('a' + [char]0xFFFD + '[2Jb') -and $hostile.Ports.Count -eq 1 -and $hostile.Ports[0] -eq 22) 'Each control character becomes U+FFFD and the rest of the value is kept.'
    $env:KS_EXE = $realExe

    $usage = Get-Failure { probe 'not-an-address' }
    Require ($null -ne $usage) 'A usage error from the real executable is a terminating error.'
    Require ($usage.Exception.Data['ExitCode'] -eq 2) 'Usage errors keep exit code 2.'
    Require ($usage.Exception.Message -match 'IPv4') 'Usage errors keep the diagnostic text.'

    $env:KS_EXE = New-FakeExe 'runtime' '' 'Error: Operation timed out after 5 seconds.' 1
    $runtime = Get-Failure { scan 192.0.2.0/30 }
    Require ($null -ne $runtime) 'A runtime failure (exit 1) is not reported as an empty result.'
    Require ($runtime.Exception.Data['ExitCode'] -eq 1) 'Runtime failures keep exit code 1.'
    Require ($runtime.Exception.Message -match 'timed out') 'Runtime failures keep the diagnostic text.'

    $env:KS_EXE = New-FakeExe 'empty' '[]' 'scanning 192.0.2.0/30...' 0
    $empty = Get-Failure { $script:emptyResult = @(scan 192.0.2.0/30) }
    Require ($null -eq $empty -and $script:emptyResult.Count -eq 0) 'A successful empty scan is an empty result, not an error.'

    # vendor asks for /json; an unknown maker is {"known":false} with exit 3, as the real app prints it.
    $env:KS_EXE = New-FakeExe 'unknown-vendor' '{"mac":"00:11:22:33:44:55","vendor":"","known":false}' '' 3
    Require ($null -eq (vendor 00:11:22:33:44:55)) 'Exit 3 from vendor is the unknown-vendor answer.'
    $env:KS_EXE = $realExe
    Require ((vendor 00:11:22:33:44:55) -eq 'CIMSYS Inc') 'The real app names a known maker.'
    Require ($null -eq (vendor 02:00:00:00:00:01)) 'The real app answers an unknown maker with $null.'

    $env:KS_EXE = New-FakeExe 'listed' '[{"id":"a1","name":"Acme Dental","customer":"Acme","lastTargets":"10.1.0.0/24","lastAdapter":""}]' '' 0
    $sites = @(locations)
    Require ($sites.Count -eq 1 -and $sites[0].Id -eq 'a1' -and $sites[0].Name -eq 'Acme Dental' -and $sites[0].LastTargets -eq '10.1.0.0/24') 'locations returns each Place as an object.'
    Require (@(places).Count -eq 1 -and @(places)[0].Id -eq 'a1') 'places returns the same list.'
    $env:KS_EXE = New-FakeExe 'unlisted' '[]' '' 0
    Require (@(locations).Count -eq 0) 'No Locations is an empty result, not an error.'
    $env:KS_EXE = New-FakeExe 'unreadable' '' 'Error: Locations are unavailable' 1
    $unavailable = Get-Failure { locations }
    Require ($null -ne $unavailable -and $unavailable.Exception.Data['ExitCode'] -eq 1) 'An unreadable catalog is an error, not an empty list.'
    $env:KS_EXE = $realExe
    Require ($null -eq (Get-Failure { locations })) 'The real app lists Locations.'

    $located = Join-Path $work 'located.cmd'
    Set-Content -LiteralPath $located -Encoding Ascii -Value @(
        '@echo off',
        'echo %* | findstr /C:"/location" >nul || (echo []& exit /b 0)',
        'echo %* | findstr /C:"Acme Dental" >nul || (echo Error: wrong Location 1>&2& exit /b 2)',
        'echo [{"IpAddress":"192.0.2.7","OpenPorts":[]}]')
    $env:KS_EXE = $located
    $site = @(scan 192.0.2.0/30 -Location 'Acme Dental')
    Require ($site.Count -eq 1 -and $site[0].Ip -eq '192.0.2.7') '-Location passes the Location name, spaces included, to the app.'
    Require (@(scan 192.0.2.0/30 -Place 'Acme Dental').Count -eq 1) '-Place does the same.'
    Require (@(scan 192.0.2.0/30).Count -eq 0) 'Without -Place no /location is passed.'

    $speed = '{"endpoint":"https://speed.cloudflare.com/","downloadMbps":91.4,"uploadMbps":40.2,"source":"KillerMCP"}'
    $env:KS_EXE = New-FakeExe 'runs' ('[{"number":1,"scannedAt":"2026-12-29T09:00:00.0000000-08:00","location":"Office","target":"192.0.2.0/30","name":"","devices":2,"completion":"Complete","adapter":"","kind":"scan","speed":null},{"number":2,"scannedAt":"2026-12-29T10:00:00.0000000-08:00","location":"Office","target":"speed.cloudflare.com","name":"","devices":0,"completion":"Complete","adapter":"","kind":"speedtest","speed":' + $speed + '}]') '' 0
    $runs = @(scanhistory)
    Require ($runs.Count -eq 2 -and $runs[0].Kind -eq 'scan' -and $null -eq $runs[0].Speed -and $runs[1].Kind -eq 'speedtest' -and $runs[1].Speed.downloadMbps -eq 91.4) 'scanhistory tells speed tests from scans and gives their figures.'
    Require ($runs[0].Place -eq 'Office' -and $runs[0].Location -eq 'Office') 'scanhistory names the Place, and keeps the earlier property.'
    $env:KS_EXE = New-FakeExe 'onetest' ('{"scannedAt":"2026-12-29T10:00:00.0000000-08:00","location":"Office","target":"speed.cloudflare.com","name":"","completion":"Complete","adapter":"","devices":[],"kind":"speedtest","speed":' + $speed + '}') '' 0
    Require ((scanhistory -Run 2).uploadMbps -eq 40.2) 'One speed test comes back with its figures.'

    $skipped = Join-Path $work 'skipped.cmd'
    Set-Content -LiteralPath $skipped -Encoding Ascii -Value @(
        '@echo off',
        'echo %* | findstr /C:"/skip dns,http" >nul || (echo Error: skip not passed 1>&2& exit /b 2)',
        'echo []')
    $env:KS_EXE = $skipped
    Require ($null -eq (Get-Failure { scan 192.0.2.0/30 -Skip dns, http })) '-Skip passes the checks to turn off as /skip.'
    Require ($null -eq (Get-Failure { probe 192.0.2.1 -Skip dns, http })) 'probe -Skip passes them too.'
    Require ($null -ne (Get-Failure { scan 192.0.2.0/30 -Skip bogus })) '-Skip refuses names Scan settings does not have.'
    $adapted = Join-Path $work 'adapted.cmd'
    Set-Content -LiteralPath $adapted -Encoding Ascii -Value @(
        '@echo off',
        'echo %* | findstr /C:"/adapter" >nul || (echo Error: adapter not passed 1>&2& exit /b 2)',
        'echo %* | findstr /C:"Ethernet 2" >nul || (echo Error: adapter name lost 1>&2& exit /b 2)',
        'echo []')
    $env:KS_EXE = $adapted
    Require ($null -eq (Get-Failure { scan 192.0.2.0/30 -Adapter 'Ethernet 2' })) '-Adapter passes the adapter name, spaces included.'
    Require ($null -eq (Get-Failure { probe 192.0.2.1 -Adapter 'Ethernet 2' })) 'probe -Adapter passes it too.'
    $env:KS_EXE = $realExe
    $demoAdapter = Get-Failure { scan -Demo -Adapter 'Ethernet' }
    Require ($null -ne $demoAdapter -and $demoAdapter.Exception.Data['ExitCode'] -eq 2) 'The real app refuses -Adapter with -Demo as a usage error.'

    # The real app with /demo sends nothing; an unknown /skip name is still a usage error.
    $real = Start-Process -FilePath $realExe -ArgumentList '/scan', '/demo', '/skip', 'bogus', '/json' -Wait -PassThru -WindowStyle Hidden
    Require ($real.ExitCode -eq 2) 'The real app refuses an unknown /skip name with exit code 2.'
    $env:KS_EXE = $realExe

    $env:KS_EXE = $realExe
    $demoLocation = Get-Failure { scan -Demo -Location 'Anywhere' }
    Require ($null -ne $demoLocation -and $demoLocation.Exception.Data['ExitCode'] -eq 2) 'The real app refuses -Location with -Demo as a usage error.'

    # Arguments survive the Windows command-line split exactly, trailing backslashes and quotes included.
    if (-not ('KsArgv' -as [type])) {
        Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class KsArgv {
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CommandLineToArgvW(string line, out int count);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
    public static string[] Split(string line) {
        int n; IntPtr a = CommandLineToArgvW(line, out n);
        try { var r = new string[n]; for (int i = 0; i < n; i++) r[i] = Marshal.PtrToStringUni(Marshal.ReadIntPtr(a, i * IntPtr.Size)); return r; }
        finally { LocalFree(a); }
    }
}
'@
    }
    $module = Get-Module KillerScan
    $samples = @('plain', 'two words', 'C:\some folder\', 'say "hi"', 'x\"y z', 'end\\', '')
    foreach ($sample in $samples) {
        $quoted = & $module { param($v) ConvertTo-KsArgument $v } $sample
        $split = [KsArgv]::Split('app.exe ' + $quoted)
        Require ($split.Count -eq 2 -and $split[1] -ceq $sample) "Argument quoting round-trips [$sample] as $quoted."
    }

    $env:KS_EXE = New-FakeExe 'noisy' '[{"IpAddress":"192.0.2.1","OpenPorts":[]}]' 'Progress: 100%%' 0
    $noisy = @(scan 192.0.2.1)
    Require ($noisy.Count -eq 1 -and $noisy[0].Ip -eq '192.0.2.1') 'Stderr status lines never mix into parsed stdout.'

    Write-Output "PASS: $passed module contract checks on PowerShell $($PSVersionTable.PSVersion)."
}
finally {
    Remove-Module KillerScan -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}
