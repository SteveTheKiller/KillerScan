# Deployment and removal

KillerScan installs one application image. Per-user installations use %LOCALAPPDATA%\Programs\KillerScan; all-users installations use %ProgramFiles%\KillerScan. Cleanup removes only the owned image and KillerScan shortcuts. Unrelated files and nested folders are retained, and cleanup reports their directory. Linked installation paths are rejected. Settings remain available after removal or migration.

## Silent uninstall

Read QuietUninstallString from the installation's Software\Microsoft\Windows\CurrentVersion\Uninstall\KillerScan key in HKCU or HKLM. Execute that command as registered and wait for its process to exit. It is the installed exe itself, `"<folder>\KillerScan.exe" /uninstall-silent`, and it returns when the removal is finished. No PowerShell or script is involved. An all-users uninstall started without administrator rights asks for them, waits for the elevated copy and returns its exit code. A copy that isn't installed refuses `/uninstall-silent` and removes nothing.

Windows doesn't delete a program while it runs, so the exe moves itself out of the installation folder first. After a per-user uninstall it stays in `%LOCALAPPDATA%\Temp` as `KillerScan-uninstalled-<id>.exe` until the next per-user install or uninstall. After an all-users uninstall it stays in `%ProgramFiles%` as `.KillerScan-uninstall-<id>.exe` until Windows restarts. The move needs that place to be on the same drive as the installation. If `%LOCALAPPDATA%\Temp` is linked to another drive, the uninstall fails and changes nothing.

An installation that was updated from 2.0.0 or earlier keeps the PowerShell command that version registered, and it still works. Installing 2.0.1 or later again registers the new command.

A registered installation whose image is unavailable fails and requires repair. Missing files or denied registry access cannot be treated as proof of completed removal.

| Exit code | Meaning |
| --- | --- |
| 0 | KillerScan and its registration are gone. Unrelated files may remain. |
| 1 | Removal or completion failed. Inspect the reported error and retained paths. |
| 5 | Required file or registry access was denied. |
| 1223 | The user canceled confirmation or elevation. |
| 1618 | Another deployment or an open KillerScan blocks removal. Retry after it finishes. |
| 1625 | The trusted operation rejected an invalid security request. |

When owned-image removal or registration changes fail inside the removal transaction, the uninstall attempts to restore both the image and captured registration. Failed restoration reports the retained image paths. Do not delete those files until the installation has been recovered. A nonzero result never counts as completed removal.

The registered UninstallString, `/uninstall`, asks for confirmation before it asks for administrator rights, names an open KillerScan and says when the removal failed. Automation must use QuietUninstallString.

## Updates

The new version puts itself in place. KillerScan copies the checked download beside its own exe as `.update-<id>.exe` and starts it. That copy waits up to a minute for KillerScan to close, swaps the two files, records the new version and opens KillerScan again. No PowerShell, script or scheduled task is involved. The release must have a valid signature from KillerScan's publisher, the KillerScan product name and a newer version. A renewed certificate from that publisher is accepted.

An all-users installation asks for administrator rights once. The installed KillerScan, running as administrator, checks who owns its folder, the process that asked, the SHA-256 of the download, the signature and the version. It copies the download into Program Files, checks that copy again and starts it as the same administrator. A second copy at normal rights opens KillerScan afterward, so the app itself never opens as administrator. An unsigned installation, an untrusted folder or a portable copy in a folder its user cannot write uses the manual download instead.

`.update-<id>.status` says how far the update came, and `.update-<id>.txt` is its report if something went wrong. If the swap fails, the old version goes back in place, opens again, says that the update didn't go through and offers the report. The next start removes the copy and its status file. In Program Files, where the app cannot delete them, Windows does it at the next restart. The report stays until a later install or update finds it more than a day old, and an uninstall takes whatever is left. If the administrator prompt is declined or the update cannot start, the download stays until a later update sweeps downloads more than an hour old. Any other canceled or rejected update deletes it right away.

Updating from 2.0.0 or earlier still uses the PowerShell helper of the version that is installed.

## Constrained Language Mode

Where AppLocker or Windows Defender Application Control enforces script rules, or `__PSLockdownPolicy` is set, Windows PowerShell runs in Constrained Language Mode and refuses the .NET objects a script needs. From 2.0.1 on, installing, updating and uninstalling KillerScan happen in the signed exe, so a publisher rule for its signing certificate is enough.

2.0.0 and earlier used PowerShell for updates and for the registered uninstall, and both fail on such a machine. To update one of them, run the new release's `KillerScan.exe /silent` as administrator, which also registers the new uninstall command. To remove 2.0.0 or earlier by hand from an all-users installation:

1. Close KillerScan for every signed-in user.
2. Delete `%ProgramFiles%\KillerScan`.
3. Delete the registry keys `HKLM\Software\KillerScan` and `HKLM\Software\Microsoft\Windows\CurrentVersion\Uninstall\KillerScan`.
4. Delete the `KillerScan` folder from the all-users Start menu, `%ProgramData%\Microsoft\Windows\Start Menu\Programs`.
5. Remove `%ProgramFiles%\KillerScan` from the system `Path` if it is listed there.

## Validation boundary

Controlled filesystem, process-boundary and generated-command checks cover the implementation. Actual machine/user installation, UAC cancellation, another administrator account, denied registry access, read-only/disconnected storage, concurrent deployment and payload/input tampering require the coordinated disposable Windows VM. They are not established by a passing build or command parser.
