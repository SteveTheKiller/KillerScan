# Invoke-HiddenDesktop.ps1 - runs one test exe on a private Windows desktop, so the real app's window never
# reaches the screen. test-windows.ps1 uses it for the window suites (RealAppHost refuses the visible desktop).
#
#   .\tests\Invoke-HiddenDesktop.ps1 -Exe <path> -Arguments '--release-ui --demo' -TimeoutSeconds 600
#
# Prints the run's output when it ends and exits with the run's exit code, or 1 when it runs past the timeout.

param(
    [Parameter(Mandatory = $true)][string]$Exe,
    [string]$Arguments = '',
    [int]$TimeoutSeconds = 600
)

Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class KillerScanHiddenDesktop {
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
  public struct STARTUPINFO { public int cb; public string lpReserved; public string lpDesktop; public string lpTitle;
    public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags; public short wShowWindow, cbReserved2;
    public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError; }
  [StructLayout(LayoutKind.Sequential)]
  public struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }
  [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
  public static extern IntPtr CreateDesktopW(string name, IntPtr device, IntPtr devmode, int flags, uint access, IntPtr sa);
  [DllImport("user32.dll", SetLastError = true)] public static extern bool CloseDesktop(IntPtr desk);
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
  public static extern bool CreateProcessW(string app, string cmd, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env, string dir, ref STARTUPINFO si, out PROCESS_INFORMATION pi);
  [DllImport("kernel32.dll")] public static extern uint WaitForSingleObject(IntPtr h, uint ms);
  [DllImport("kernel32.dll")] public static extern bool GetExitCodeProcess(IntPtr h, out uint code);
  [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
}
"@

$Exe = (Resolve-Path -LiteralPath $Exe).Path
$log = Join-Path ([IO.Path]::GetTempPath()) ("KillerScan-hidden-" + [guid]::NewGuid().ToString('N') + '.log')
$name = 'KillerScanTests' + [guid]::NewGuid().ToString('N').Substring(0, 8)
# GENERIC_ALL on a desktop that is never switched to, so nothing it draws is ever shown.
$desk = [KillerScanHiddenDesktop]::CreateDesktopW($name, [IntPtr]::Zero, [IntPtr]::Zero, 0, 0x10000000, [IntPtr]::Zero)
if ($desk -eq [IntPtr]::Zero) { Write-Host "Could not create a hidden desktop: $([Runtime.InteropServices.Marshal]::GetLastWin32Error())"; exit 1 }
$code = 1
try {
    $si = New-Object KillerScanHiddenDesktop+STARTUPINFO
    $si.cb = [Runtime.InteropServices.Marshal]::SizeOf($si)
    $si.lpDesktop = $name
    $pi = New-Object KillerScanHiddenDesktop+PROCESS_INFORMATION
    $cmd = Join-Path $env:SystemRoot 'System32\cmd.exe'
    # cmd writes the run's output to the log; CREATE_NO_WINDOW keeps it from opening a console.
    $line = "`"$cmd`" /c `"`"$Exe`" $Arguments > `"$log`" 2>&1`""
    if (-not [KillerScanHiddenDesktop]::CreateProcessW($cmd, $line, [IntPtr]::Zero, [IntPtr]::Zero, $false, 0x08000000, [IntPtr]::Zero, (Get-Location).Path, [ref]$si, [ref]$pi)) {
        Write-Host "Could not start the run: $([Runtime.InteropServices.Marshal]::GetLastWin32Error())"
        exit 1
    }
    try {
        if ([KillerScanHiddenDesktop]::WaitForSingleObject($pi.hProcess, [uint32]($TimeoutSeconds * 1000)) -ne 0) {
            # Ends cmd and the test exe under it, so a hung run never outlives the script.
            & taskkill.exe /PID $pi.dwProcessId /T /F | Out-Null
            Write-Host "TIMEOUT: $Arguments ran past $TimeoutSeconds seconds."
            $code = 1
        }
        else {
            [uint32]$exit = 0
            [KillerScanHiddenDesktop]::GetExitCodeProcess($pi.hProcess, [ref]$exit) | Out-Null
            $code = [int]$exit
        }
    }
    finally {
        [KillerScanHiddenDesktop]::CloseHandle($pi.hProcess) | Out-Null
        [KillerScanHiddenDesktop]::CloseHandle($pi.hThread) | Out-Null
    }
}
finally {
    [KillerScanHiddenDesktop]::CloseDesktop($desk) | Out-Null
    if (Test-Path -LiteralPath $log) {
        Get-Content -LiteralPath $log
        Remove-Item -LiteralPath $log -Force
    }
}
exit $code
