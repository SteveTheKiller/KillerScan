<p align="center">
  <a href="https://killerscan.net"><img src="docs/wordmark.png" height="180" alt="KillerScan - Free Network Scanner"></a>
</p>

One-click, fast network scanner built for field techs, for Windows and Linux. A single portable EXE on Windows and a native .deb, .rpm or .tar.gz on Linux, free and open source under GPLv3.

Part of [killertools.net](https://killertools.net).

## Features

- **Discovery:** ARP, a parallel ping sweep, mDNS and SSDP find Chromecasts, printers, Sonos, AirPlay and NAS boxes. The target box takes several subnets, hosts and ranges at once.
- **Fingerprinting:** ports, HTTP titles, SSH banners, TLS certificates, NetBIOS, SNMP and TTL feed a weighted classifier, with MAC vendors from the full IEEE registries. [Scan settings](docs/scan-options.md) pick which checks run.
- **Locations:** each customer site keeps its own scans, device names, approvals and history. [How Locations work](docs/locations.md).
- **Views:** Devices, Services, Topology, Keep Alive and Terminal sit in tabs on top, on the bottom or in the title bar. Topology exports as PNG, JPG or HTML with SVG, and Keep Alive watches up to 16 devices.
- **Deep Scan** rescans every host or the selection across ports 1-1024 and more.
- **Scan history** compares earlier scans of the same network, and known-device baselines flag anything new.
- **Tools:** built-in terminals (PowerShell on Windows, bash on Linux) with ping and SSH, device diagnostics and a native speed test.
- **Command line** for scripts, RMM and KillerMCP, with JSON output and distinct exit codes.
- **Looks:** fourteen themes, 28 languages (Arabic, Hebrew, Persian and Urdu right to left) and app sizing from 70% to 250%. Press F1 for every shortcut.

The [help page](https://killerscan.net/help.html) covers every view, tool and shortcut.

## Screenshots

KillerScan 2.0.

<table>
<tr>
<td width="50%"><img src="scan-landing/screenshots/2.0-01-black-devices.png" alt="KillerScan's device list on Windows in the Black theme with an Orange accent and a printer selected"><br><sub>The device list on Windows in the Black theme, with a printer selected.</sub></td>
<td width="50%"><img src="scan-landing/screenshots/2.0-linux-01-delirium-topology.png" alt="KillerScan network topology on Linux in the Delirium theme"><br><sub>Topology on Linux in the Delirium theme, with larger boxes and the tabs along the bottom.</sub></td>
</tr>
</table>

## Install

### Windows

Windows 10 or 11 (x64) with .NET Framework 4.8, which Windows 10 version 1903 and later already include.

```powershell
winget install --id SteveTheKiller.KillerScan --exact
```

```powershell
choco install killerscan
```

Or download [KillerScan.exe](https://github.com/SteveTheKiller/KillerScan/releases/latest/download/KillerScan.exe) and run it. It offers to install for you, for all users, or not at all. The GPL source for this release is [the release's source zip](https://github.com/SteveTheKiller/KillerScan/releases/download/v1.9.10/KillerScan-1.9.10-src.zip). For managed removal and exit codes, see [deployment](docs/deployment.md).

### Linux

64-bit only. On Ubuntu 22.04, Debian 12 or newer, download [KillerScan-linux-amd64.deb](https://github.com/SteveTheKiller/KillerScan/releases/latest/download/KillerScan-linux-amd64.deb) and install it:

```bash
sudo apt install ./KillerScan-linux-amd64.deb
```

On Fedora or openSUSE, download [KillerScan-linux-x86_64.rpm](https://github.com/SteveTheKiller/KillerScan/releases/latest/download/KillerScan-linux-x86_64.rpm) and install it:

```bash
sudo dnf install ./KillerScan-linux-x86_64.rpm
```

Either package installs in `/opt/KillerScan`, adds the `killerscan` command and a menu entry, and needs no .NET install or root to scan. On any other distribution, unpack [KillerScan-linux-x86_64.tar.gz](https://github.com/SteveTheKiller/KillerScan/releases/latest/download/KillerScan-linux-x86_64.tar.gz) and run `KillerScan` from its folder.

There's no self-update on Linux: install a newer package the same way, or unpack a newer tarball over the old folder. Remove a package with `sudo apt remove killerscan` or `sudo dnf remove killerscan`.

## Build from source

```powershell
git clone https://github.com/SteveTheKiller/KillerScan.git
cd KillerScan
dotnet publish KillerScan.csproj -c Release
```

Needs the .NET 10 SDK or later. Output lands in `bin/Release/net48/publish/`. Speed-test internals and tests are in [docs/speed-test.md](docs/speed-test.md).

## Privacy

KillerScan has no analytics and never uploads scan results on its own. Vendor lookup and classification run locally. The app goes online for scans, diagnostics and device actions, vendor database downloads, speed tests, and update checks, and the startup update check can be turned off. HTML reports carry their own logo and work offline. Speed tests send generated data through `speed.killerscan.net`, so Cloudflare sees your public IP. The website has its own analytics; this covers the app. The [technical page](https://killerscan.net/technical.html#speedtest-network) has the details.

## More

- [CHANGELOG.md](CHANGELOG.md)
- [TRANSLATING.md](TRANSLATING.md) for adding or improving a language
- [How it works](https://killerscan.net/technical.html): the scan pipeline, vendor resolution and the classifier

## License

The KillerScan app is GPLv3; see [LICENSE](LICENSE). Forks and redistributions must stay GPLv3 with source available. KillerScan.Engine, the scanning engine under `Engine/`, is under the [Mozilla Public License 2.0](Engine/LICENSE).
