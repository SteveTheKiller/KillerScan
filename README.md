<p align="center">
  <a href="https://killerscan.net"><picture>
    <source media="(prefers-color-scheme: light)" srcset="docs/wordmark-light.png">
    <img src="docs/wordmark.png" height="180" alt="KillerScan: Free Network Scanner for Field Techs on Windows and Linux">
  </picture></a>
</p>

KillerScan is a free, open-source network scanner for Windows and Linux. It's built for field techs who walk onto a network they've never seen and need to know what's on it.

<table>
<tr>
<td width="50%"><img src="scan-landing/screenshots/2.0-01-black-devices.png" alt="KillerScan's device list on Windows in the Black theme with an Orange accent and a printer selected"><br><sub>The device list on Windows in the Black theme, with a printer selected.</sub></td>
<td width="50%"><img src="scan-landing/screenshots/2.0-linux-01-delirium-topology.png" alt="KillerScan network topology on Linux in the Delirium theme"><br><sub>Topology on Linux in the Delirium theme, with larger boxes and the tabs along the bottom.</sub></td>
</tr>
</table>

## Features

- Find the devices on a network, including ones that ignore ping
- Scan several subnets, hosts, and ranges at once
- Tell routers, printers, cameras, NAS boxes, phones, and more apart
- Spot Chromecasts, Sonos, and AirPlay devices by what they announce
- Look up the maker of every device from the full IEEE lists, offline
- On Windows, see who is logged in on each Windows PC
- Read web page titles, SSH banners, certificates, NetBIOS, and SNMP
- Dig further into one device or all of them with Deep Scan
- Choose which checks a scan runs
- Save every scan from the first one on, and give each customer site its own Place for scans, speed tests, device names, and approvals
- Compare a scan with earlier ones and flag devices that are new
- See every open port on the network in one list
- Map the network and save it as a PNG, JPG, or HTML page
- Watch up to 16 devices with Keep Alive and see when they drop
- Diagnose a device with ping, traceroute, DNS, and port checks
- Work in a built-in terminal: PowerShell on Windows, bash on Linux
- Open SSH to a device from its right-click card
- Test your internet speed
- Save reports as HTML pages that open offline
- Use it from the command line, with JSON and exit codes for scripts and RMM
- Let an AI agent scan for you through KillerMCP
- Run it portable, or install it for yourself or everyone on the PC
- Put the tabs on top, at the bottom, or in the title bar
- Pick one of three sizes for the sidebar's icons, or hide them until the mouse comes near
- Hear its messages through a screen reader, on Windows and Linux
- Press F1 for a map of every keyboard shortcut
- 11 themes, 30 languages, and app sizes from 70% to 250%

## Install

**Windows 10 or 11:** get it from [killerscan.net](https://killerscan.net), the [Microsoft Store](https://apps.microsoft.com/detail/XPDCGDNQ2VX925), or a terminal:

```powershell
winget install killerscan
```

```powershell
choco install killerscan
```

**Linux:** install it with [KillerSetup](https://killertools.net/setup#linux), or download the .deb, .rpm, AppImage, or .tar.gz from the [latest release](https://github.com/SteveTheKiller/KillerScan/releases/latest).

The [user guide](https://killerscan.net/help) covers everything else. To build KillerScan or help out, start with [CONTRIBUTING.md](CONTRIBUTING.md).

## License

KillerScan is licensed under the [GPLv3](LICENSE), and its scanning engine under the [MPL 2.0](Engine/LICENSE). Here's the [source code of this release](https://github.com/SteveTheKiller/KillerScan/releases/download/v2.0.2/KillerScan-2.0.2-src.zip).
