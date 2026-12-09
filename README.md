<p align="center">
  <a href="https://killerscan.net"><img src="docs/wordmark.png" height="180" alt="KillerScan - Free Network Scanner"></a>
</p>

One-click, fast network scanner built for field techs. Single portable EXE, free and open source under GPLv3.

Part of [killertools.net](https://killertools.net).

## Features

- **Discovery:** ARP, a parallel ping sweep, mDNS and SSDP find Chromecasts, printers, Sonos, AirPlay and NAS boxes. The target box takes several subnets, hosts and ranges at once.
- **Fingerprinting:** ports, HTTP titles, SSH banners, TLS certificates, NetBIOS, SNMP and TTL feed a weighted classifier, with MAC vendors from the full IEEE registries. [Scan settings](docs/scan-options.md) pick which checks run.
- **Locations:** each customer site keeps its own scans, device names, approvals and history. [How Locations work](docs/locations.md).
- **Views:** Devices, Services, Topology, Keep Alive and Terminal sit in tabs on top, on the bottom or in the title bar. Topology exports as PNG, JPG or HTML with SVG, and Keep Alive watches up to 16 devices.
- **Deep Scan** rescans every host or the selection across ports 1-1024 and more.
- **Scan history** compares earlier scans of the same network, and known-device baselines flag anything new.
- **Tools:** built-in PowerShell, ping and SSH terminals, device diagnostics and a native speed test.
- **Command line** for scripts, RMM and KillerMCP, with JSON output and distinct exit codes.
- **Looks:** fourteen themes, 28 languages (Arabic, Hebrew, Persian and Urdu right to left) and app sizing from 70% to 250%. Press F1 for every shortcut.

The [help page](https://killerscan.net/help.html) covers every view, tool and shortcut.

## Screenshots

KillerScan 1.9.8.

<table>
<tr>
<td width="50%"><img src="scan-landing/screenshots/1.9.10-01-trash-polka-devices.png" alt="KillerScan's device list in the Trash Polka theme, with the view tabs in the title bar"><br><sub>The device list in Trash Polka, with the view tabs up in the title bar.</sub></td>
<td width="50%"><img src="scan-landing/screenshots/1.9.10-02-cyanotic-topology.png" alt="KillerScan network topology in the Cyanotic theme with curved links"><br><sub>Topology in the Cyanotic theme, with curved links that bend around the cards.</sub></td>
</tr>
</table>

## Install

Windows 10 or 11 (x64) with .NET Framework 4.8, which Windows 10 version 1903 and later already include.

```powershell
winget install --id SteveTheKiller.KillerScan --exact
```

```powershell
choco install killerscan
```

Or download [KillerScan.exe](https://github.com/SteveTheKiller/KillerScan/releases/latest/download/KillerScan.exe) and run it. It offers to install for you, for all users, or not at all. The GPL source for this release is [the release's source zip](https://github.com/SteveTheKiller/KillerScan/releases/download/v1.9.10/KillerScan-1.9.10-src.zip). For managed removal and exit codes, see [deployment](docs/deployment.md).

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
